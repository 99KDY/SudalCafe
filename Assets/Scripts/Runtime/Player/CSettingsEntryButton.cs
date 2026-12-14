using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class CSettingsEntryButton : Button
{
    [SerializeField] private RectTransform _visuals;
    [SerializeField] private Image _background;
    [SerializeField] private Image _gear;
    [SerializeField] private Graphic _label;

    private static readonly Color PressedTint = new Color(0.92f, 0.92f, 0.92f, 1f);
    private bool _pointerOutside;

    public override void OnPointerDown(PointerEventData eventData)
    {
        if (eventData.button == PointerEventData.InputButton.Left) _pointerOutside = false;
        base.OnPointerDown(eventData);
    }

    public override void OnPointerEnter(PointerEventData eventData)
    {
        _pointerOutside = false;
        base.OnPointerEnter(eventData);
    }

    public override void OnPointerExit(PointerEventData eventData)
    {
        _pointerOutside = true;
        base.OnPointerExit(eventData);
    }

    protected override void DoStateTransition(SelectionState state, bool instant)
    {
        if (Application.isPlaying)
            SetPressedVisual(state == SelectionState.Pressed && !_pointerOutside);
    }

    protected override void InstantClearState()
    {
        base.InstantClearState();
        _pointerOutside = false;
        if (Application.isPlaying) SetPressedVisual(false);
    }

    private void SetPressedVisual(bool pressed)
    {
        if (_visuals == null || _background == null || _gear == null || _label == null) return;

        // 레이캐스트 영역은 두고, 자식 그래픽만 화면에서 1px 내려감
        Canvas canvas = _background.canvas;
        float scale = canvas != null ? canvas.scaleFactor : 1f;
        _visuals.anchoredPosition = pressed ? Vector2.down / scale : Vector2.zero;
        Color tint = pressed ? PressedTint : Color.white;
        _background.CrossFadeColor(tint, 0f, true, true);
        _gear.CrossFadeColor(tint, 0f, true, true);
        _label.CrossFadeColor(tint, 0f, true, true);
    }
}
