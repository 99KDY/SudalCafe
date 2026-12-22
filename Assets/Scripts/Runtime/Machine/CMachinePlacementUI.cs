using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class CMachinePlacementUI : MonoBehaviour
{
    [SerializeField] private Camera _viewCamera;
    [SerializeField] private CShootingManager _shootingManager;

    [SerializeField] private RectTransform _toggle;
    [SerializeField] private RectTransform _panel;
    [SerializeField] private RectTransform _preview;
    [SerializeField] private TextMeshProUGUI _previewName;
    [SerializeField] private RawImage _previewIcon;
    [SerializeField] private RectTransform _slotHighlight;

    private CMachineSO _draggedMachine;
    private bool _draggedUpgraded;
    private CMachineSlot _selectedSlot;
    private bool IsOpeningWaterPlacement => _managingMachines && CGameManager.Instance?.NeedsOpeningWaterSetup == true;
    private bool IsOpeningMilkPlacement => _managingMachines && CGameManager.Instance?.NeedsOpeningMilkSetup == true;
    private bool _managingMachines;
    private int _pointerId;
    private const float SlideDuration = 0.18f;
    private CanvasGroup _panelGroup;
    private float _panelAlpha;
    private bool _panelBlocksRaycasts;
    private TextMeshProUGUI _toggleLabel;
    private bool _panelOpen;
    private float _openProgress;

    public bool IsDragging => _draggedMachine != null;
    public bool IsOpen => _panelOpen;

    public void BeginInstallation()
    {
        _managingMachines = true;
        if ((IsOpeningWaterPlacement || IsOpeningMilkPlacement) && !_panelOpen) TogglePanel();
    }

    public void EndInstallation()
    {
        Close();
        _managingMachines = false;
    }

    private void Awake()
    {
        if (_previewName != null) _previewName.enabled = false;

        foreach (CMachinePlacementCard card in _panel.GetComponentsInChildren<CMachinePlacementCard>(true))
            card.Bind(this);

        _panelGroup = _panel.GetComponent<CanvasGroup>();
        if (_panelGroup == null) _panelGroup = _panel.gameObject.AddComponent<CanvasGroup>();
        _panelAlpha = _panelGroup.alpha;
        _panelBlocksRaycasts = _panelGroup.blocksRaycasts;

        _toggleLabel = _toggle.GetComponentInChildren<TextMeshProUGUI>();
        _toggleLabel.text = "◄";
        _panel.gameObject.SetActive(false);
        UpdateDrawerPosition();
    }

    private void Update()
    {
        float target = _panelOpen ? 1f : 0f;
        if (_openProgress == target)
        {
            return;
        }

        _openProgress = Mathf.MoveTowards(_openProgress, target, Time.unscaledDeltaTime / SlideDuration);
        UpdateDrawerPosition();

        if (!_panelOpen && _openProgress == 0f)
        {
            _panel.gameObject.SetActive(false);
        }
    }

    public void TogglePanel()
    {
        CSoundManager.Instance?.PlaySE(EEffectSound.UIClick);
        if (_panelOpen)
        {
            Close();
        }
        else
        {
            _panelOpen = true;
            _toggleLabel.text = "►";
            _panel.gameObject.SetActive(true);
        }
    }

    private void UpdateDrawerPosition()
    {
        float width = _panel.rect.width;
        float progress = Mathf.SmoothStep(0f, 1f, _openProgress);
        float panelRight = Mathf.Lerp(width, 0f, progress);
        _panel.anchoredPosition = new Vector2(panelRight, _panel.anchoredPosition.y);
        _toggle.anchoredPosition = new Vector2(panelRight - width, _toggle.anchoredPosition.y);
    }

    public bool IsOverMenu(Vector2 screenPosition)
    {
        return !IsDragging && (RectTransformUtility.RectangleContainsScreenPoint(_toggle, screenPosition)
            || (_panel.gameObject.activeSelf
                && RectTransformUtility.RectangleContainsScreenPoint(_panel, screenPosition)));
    }

    public void BeginPlacement(CMachineSO machine, Vector2 screenPosition, int pointerId, Texture icon = null, bool upgraded = false)
    {
        if (!_panelOpen || IsDragging || !CanPlaceMachine(machine, upgraded))
        {
            return;
        }

        _draggedMachine = machine;
        _draggedUpgraded = upgraded;
        _pointerId = pointerId;
        if (_previewIcon != null)
        {
            _previewIcon.texture = icon;
            _previewIcon.gameObject.SetActive(icon != null);
        }
        _preview.gameObject.SetActive(true);
        SetMenuHiddenForDrag(true);
        UpdatePlacement(screenPosition, pointerId);
    }

    public void UpdatePlacement(Vector2 screenPosition, int pointerId)
    {
        if (!IsDragging || pointerId != _pointerId)
        {
            return;
        }

        MovePreview(_preview, screenPosition);
        _selectedSlot = CSafeAreaMask.Contains(screenPosition) ? _shootingManager.FindPlacementSlot(screenPosition, IsOpeningWaterPlacement,
            RequiredOpeningMilkSlot(_draggedMachine)) : null;
        _slotHighlight.gameObject.SetActive(_selectedSlot != null);

        if (_selectedSlot != null)
        {
            Renderer pad = _selectedSlot.GetComponent<Renderer>();
            Vector3 screenPoint = _viewCamera.WorldToScreenPoint(pad.bounds.center);
            MovePreview(_slotHighlight, screenPoint);
        }
    }

    public void EndPlacement(Vector2 screenPosition, int pointerId)
    {
        if (!IsDragging || pointerId != _pointerId)
        {
            return;
        }

        UpdatePlacement(screenPosition, pointerId);
        if (TryPlaceMachine(_draggedMachine, _draggedUpgraded))
        {
            // 이미 메뉴가 안 보이는 상태라 닫히는 애니메이션 없이 바로 접음
            _openProgress = 0f;
            UpdateDrawerPosition();
            Close();
        }
        else
        {
            CancelPlacement();
        }
    }

    public void PlaceMachine(CMachineSO machine)
    {
        TryPlaceMachine(machine);
    }

    private bool TryPlaceMachine(CMachineSO machine, bool upgraded = false)
    {
        bool openingWater = IsOpeningWaterPlacement;
        CMachineSlot milkSlot = RequiredOpeningMilkSlot(machine);
        if (_selectedSlot == null || !CanPlaceMachine(machine, upgraded)
            || (openingWater && !_shootingManager.IsOpeningWaterSlot(_selectedSlot))
            || (milkSlot != null && _selectedSlot != milkSlot)
            || !CGameManager.Instance.TryPlaceOwnedMachine(machine, _selectedSlot, _shootingManager, upgraded)) return false;

        if (openingWater) CGameManager.Instance.CompleteOpeningWaterPlacement();
        if (IsOpeningMilkPlacement && machine.InstallationCondition == EMachineAvailable.Milk)
            CGameManager.Instance.CompleteOpeningMilkPlacement();
        CGameManager.Instance.SaveCheckpoint();
        return true;
    }

    private CMachineSlot RequiredOpeningMilkSlot(CMachineSO machine)
        => IsOpeningMilkPlacement && machine?.InstallationCondition == EMachineAvailable.Milk
            ? _shootingManager.GetOpeningMilkSlot() : null;

    public bool CanInstallMachine(CMachineSO machine, bool upgraded = false)
        => GetAvailableCount(machine, upgraded) > 0
            && (!IsOpeningWaterPlacement || machine.InstallationCondition == EMachineAvailable.Water);

    public int GetAvailableCount(CMachineSO machine, bool upgraded = false)
        => CGameManager.Instance?.GetAvailableMachineCount(machine, _shootingManager.MachineSlots, upgraded) ?? 0;

    public bool IsUnlocked(CMachineSO machine, bool upgraded = false)
    {
        CGameManager manager = CGameManager.Instance;
        return manager?.IsInstallableMachine(machine) == true && (!upgraded
            || (machine.UpgradeAvailable && (manager.IsMachineAvailable(machine.EnhancedCondition)
                || GetAvailableCount(machine, true) > 0)));
    }

    private bool CanPlaceMachine(CMachineSO machine, bool upgraded)
        => _shootingManager.CanPlaceMachine && CanInstallMachine(machine, upgraded);

    public void Close()
    {
        CancelPlacement();
        _panelOpen = false;
        _toggleLabel.text = "◄";
        if (_openProgress == 0f)
        {
            _panel.gameObject.SetActive(false);
        }
    }

    public void CancelPlacement()
    {
        if (IsDragging) SetMenuHiddenForDrag(false);

        _selectedSlot = null;
        _draggedMachine = null;
        _preview.gameObject.SetActive(false);
        _slotHighlight.gameObject.SetActive(false);
    }

    private void OnDisable()
    {
        if (IsDragging) CancelPlacement();
    }

    private void SetMenuHiddenForDrag(bool hidden)
    {
        // 카드 오브젝트를 끄면 드래그를 끝내는 이벤트도 못 받으니 화면에서만 숨김
        _panelGroup.alpha = hidden ? 0f : _panelAlpha;
        _panelGroup.blocksRaycasts = !hidden && _panelBlocksRaycasts;
        _toggle.gameObject.SetActive(!hidden);
    }

    private static void MovePreview(RectTransform rect, Vector2 screenPosition)
    {
        RectTransform parent = (RectTransform)rect.parent;
        if (RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, screenPosition, null, out Vector2 localPoint))
        {
            rect.anchoredPosition = localPoint;
        }
    }
}
