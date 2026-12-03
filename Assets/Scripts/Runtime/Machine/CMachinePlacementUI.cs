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
    private Text _toggleLabel;
    private bool _panelOpen;
    private float _openProgress;

    public bool IsDragging => _draggedMachine != null;

    private void Awake()
    {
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
        return RectTransformUtility.RectangleContainsScreenPoint(_toggle, screenPosition)
            || (_panel.gameObject.activeSelf
                && RectTransformUtility.RectangleContainsScreenPoint(_panel, screenPosition));
    }

    public void BeginPlacement(EMachineType type, Vector2 screenPosition, int pointerId, Texture icon = null)
    {
        if (!_panelOpen || IsDragging || !_shootingManager.CanPlaceMachine)
        {
            return;
        }

        CMachineSO machine = GetMachine(type);
        if (machine == null || machine.BasicModeling == null)
        {
            return;
        }

        _draggedMachine = machine;
        _pointerId = pointerId;
        _previewName.text = machine.BasicName;
        if (_previewIcon != null)
        {
            _previewIcon.texture = icon;
            _previewIcon.gameObject.SetActive(icon != null);
        }
        _preview.gameObject.SetActive(true);
        UpdatePlacement(screenPosition, pointerId);
    }

    public void UpdatePlacement(Vector2 screenPosition, int pointerId)
    {
        if (!IsDragging || pointerId != _pointerId)
        {
            return;
        }

        MovePreview(_preview, screenPosition);
        _selectedSlot = IsOverMenu(screenPosition) ? null : _shootingManager.FindPlacementSlot(screenPosition);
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
        PlaceMachine(_draggedMachine);
        CancelPlacement();
    }

    public void PlaceMachine(EMachineType type)
    {
        PlaceMachine(GetMachine(type));
    }

    public void PlaceMachine(CMachineSO machine)
    {
        if (_selectedSlot != null && machine != null && _shootingManager.CanPlaceMachine)
        {
            _selectedSlot.TryInstall(machine.BasicModeling, machine);
        }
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
        _selectedSlot = null;
        _draggedMachine = null;
        _preview.gameObject.SetActive(false);
        _slotHighlight.gameObject.SetActive(false);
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
