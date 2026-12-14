using TMPro;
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

    public void ApplyCafeStyle()
    {
        ((RectTransform)transform).sizeDelta = CCafeSecondaryButton.Size;
        CCafeSecondaryButton.ApplySurface(_background);
        CCafeSecondaryButton.ApplyLabel(_label as TextMeshProUGUI);
        if (_label != null) CenterGraphic(_label.rectTransform, new Vector2(13f, 0f), new Vector2(62f, 40f));
        if (_gear != null)
        {
            _gear.color = CCafeSecondaryButton.Ink;
            CenterGraphic(_gear.rectTransform, new Vector2(-29f, 0f), Vector2.one * 25f);
        }
    }

    private static void CenterGraphic(RectTransform rect, Vector2 position, Vector2 size)
    {
        rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.one * 0.5f;
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
    }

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
