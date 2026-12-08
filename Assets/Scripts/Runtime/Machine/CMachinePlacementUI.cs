using UnityEngine;
using UnityEngine.UI;

public class CMachinePlacementUI : MonoBehaviour
{
    [SerializeField] private Camera _viewCamera;
    [SerializeField] private CShootingManager _shootingManager;
    [SerializeField] private CMachineSO _coffeeMachine;
    [SerializeField] private CMachineSO _milkMachine;
    [SerializeField] private CMachineSO _waterMachine;

    [SerializeField] private RectTransform _toggle;
    [SerializeField] private RectTransform _panel;
    [SerializeField] private RectTransform _preview;
    [SerializeField] private Text _previewName;
    [SerializeField] private RawImage _previewIcon;
    [SerializeField] private RectTransform _slotHighlight;

    private CMachineSO _draggedMachine;
    private CMachineSlot _selectedSlot;
    private int _pointerId;
    private const float SlideDuration = 0.18f;
    private CanvasGroup _panelGroup;
    private float _panelAlpha;
    private bool _panelBlocksRaycasts;
    private Text _toggleLabel;
    private bool _panelOpen;
    private float _openProgress;

    public bool IsDragging => _draggedMachine != null;
    public bool IsOpen => _panelOpen;

    private void Awake()
    {
        if (_previewName != null) _previewName.enabled = false;

        _panelGroup = _panel.GetComponent<CanvasGroup>();
        if (_panelGroup == null) _panelGroup = _panel.gameObject.AddComponent<CanvasGroup>();
        _panelAlpha = _panelGroup.alpha;
        _panelBlocksRaycasts = _panelGroup.blocksRaycasts;

        _toggleLabel = _toggle.GetComponentInChildren<Text>();
        _toggleLabel.text = "◀";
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
        if (_panelOpen)
        {
            Close();
        }
        else
        {
            _panelOpen = true;
            _toggleLabel.text = "▶";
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

    public void BeginPlacement(EMachineType type, Vector2 screenPosition, int pointerId, Texture icon = null)
    {
        BeginPlacement(GetMachine(type), screenPosition, pointerId, icon);
    }

    public void BeginPlacement(CMachineSO machine, Vector2 screenPosition, int pointerId, Texture icon = null)
    {
        if (!_panelOpen || IsDragging || !_shootingManager.CanPlaceMachine)
        {
            return;
        }

        if (machine == null || machine.BasicModeling == null)
        {
            return;
        }

        _draggedMachine = machine;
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
        _selectedSlot = _shootingManager.FindPlacementSlot(screenPosition);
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
        if (TryPlaceMachine(_draggedMachine))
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

    public void PlaceMachine(EMachineType type)
    {
        PlaceMachine(GetMachine(type));
    }

    public void PlaceMachine(CMachineSO machine)
    {
        TryPlaceMachine(machine);
    }

    private bool TryPlaceMachine(CMachineSO machine)
    {
        return _selectedSlot != null && machine != null && _shootingManager.CanPlaceMachine
            && _selectedSlot.TryInstall(machine.BasicModeling, machine);
    }

    public void Close()
    {
        CancelPlacement();
        _panelOpen = false;
        _toggleLabel.text = "◀";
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

    private CMachineSO GetMachine(EMachineType type)
    {
        switch (type)
        {
            case EMachineType.CoffeeMachine: return _coffeeMachine;
            case EMachineType.MilkMachine: return _milkMachine;
            case EMachineType.WaterMachine: return _waterMachine;
            default: return null;
        }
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
