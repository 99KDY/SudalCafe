using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

internal sealed class CTitleSaveSlots
{
    private readonly Func<int, string> _describeSlot;
    private readonly Action<bool> _onVisibilityChanged;
    private readonly Button _start;
    private readonly Button _entry;
    private readonly TMP_FontAsset _font;
    private readonly RectTransform _overlay;
    private readonly TMP_Text[] _rows = new TMP_Text[CSaveManager.SlotCount];
    private readonly TMP_Text _entryLabel;
    private readonly TMP_Text _message;
    private int _candidate;

    public int SelectedSlot { get; private set; }
    public bool IsOpen => _overlay.gameObject.activeSelf;

    public CTitleSaveSlots(Button start, Func<int, string> describeSlot, Action<bool> onVisibilityChanged)
    {
        _start = start;
        _font = start.GetComponentInChildren<TMP_Text>().font;
        _describeSlot = describeSlot;
        _onVisibilityChanged = onVisibilityChanged;
        SelectedSlot = CSaveManager.LastStartedSlot;

        var parent = (RectTransform)start.transform.parent;
        var startRect = (RectTransform)start.transform;
        _entry = MakeButton("Save Slot Switch", parent, "", new Vector2(240f, 54f), Vector2.zero, () => Open());
        var entryRect = (RectTransform)_entry.transform;
        entryRect.anchorMin = startRect.anchorMin;
        entryRect.anchorMax = startRect.anchorMax;
        entryRect.anchoredPosition = startRect.anchoredPosition + Vector2.down * 78f;
        _entryLabel = _entry.GetComponentInChildren<TMP_Text>();
        RefreshEntry();

        Image shade = NewImage("Save Slot Dialog", parent);
        _overlay = shade.rectTransform;
        Stretch(_overlay);
        shade.color = new Color32(22, 15, 11, 160);
        var canvas = shade.gameObject.AddComponent<Canvas>();
        canvas.overrideSorting = true;
        canvas.sortingOrder = 300;
        shade.gameObject.AddComponent<GraphicRaycaster>();

        Image panel = NewImage("Save Slot Panel", _overlay);
        var panelRect = panel.rectTransform;
        panelRect.sizeDelta = new Vector2(506f, 438f);
        CCafeSecondaryButton.ApplySurface(panel);

        MakeLabel("Heading", panelRect, "세이브 전환", new Vector2(0f, 166f), 34f);
        for (int index = 0; index < _rows.Length; index++)
        {
            int slot = index + 1;
            var row = MakeButton($"Save Slot {slot}", panelRect, "", new Vector2(432f, 60f),
                new Vector2(0f, 94f - index * 72f), () => Select(slot));
            _rows[index] = row.GetComponentInChildren<TMP_Text>();
        }
        _message = MakeLabel("Save Slot Status", panelRect, "", new Vector2(0f, -112f), 22f);
        MakeButton("Cancel Save Slot", panelRect, "취소", new Vector2(162f, 55f),
            new Vector2(-94f, -169f), Cancel);
        MakeButton("Confirm Save Slot", panelRect, "선택", new Vector2(162f, 55f),
            new Vector2(94f, -169f), Confirm);
        _overlay.gameObject.SetActive(false);
    }

    public void Open(string message = "")
    {
        _candidate = SelectedSlot;
        _message.text = message;
        _overlay.SetAsLastSibling();
        _overlay.gameObject.SetActive(true);
        _start.interactable = false;
        _entry.interactable = false;
        UnityEngine.EventSystems.EventSystem.current?.SetSelectedGameObject(null);
        _onVisibilityChanged(true);
        RefreshRows();
    }

    public void Cancel() => Close();

    private void Select(int slot)
    {
        _candidate = slot;
        RefreshRows();
    }

    private void Confirm()
    {
        SelectedSlot = _candidate;
        RefreshEntry();
        Close();
    }

    private void RefreshEntry() => _entryLabel.text = $"세이브 전환 · {SelectedSlot}번";

    private void RefreshRows()
    {
        for (int index = 0; index < _rows.Length; index++)
        {
            int slot = index + 1;
            TMP_Text label = _rows[index];
            string current = slot == SelectedSlot ? " · 현재" : "";
            label.text = $"{slot}번   {_describeSlot(slot)}{current}";
            label.transform.parent.GetComponent<Image>().color = slot == _candidate
                ? new Color32(255, 216, 151, 255) : Color.white;
        }
    }

    private void Close()
    {
        _overlay.gameObject.SetActive(false);
        _start.interactable = true;
        _entry.interactable = true;
        _onVisibilityChanged(false);
    }

    private Button MakeButton(string name, RectTransform parent, string text, Vector2 size, Vector2 position, Action click)
    {
        Image image = NewImage(name, parent);
        image.rectTransform.sizeDelta = size;
        image.rectTransform.anchoredPosition = position;
        CCafeSecondaryButton.ApplySurface(image);
        TMP_Text label = MakeLabel("Label", image.rectTransform, text, Vector2.zero, 24f);
        Stretch(label.rectTransform);
        var button = image.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        button.navigation = new Navigation { mode = Navigation.Mode.None };
        button.onClick.AddListener(() =>
        {
            CSoundManager.Instance?.PlaySE(EEffectSound.UIClick);
            click();
        });
        return button;
    }

    private TMP_Text MakeLabel(string name, RectTransform parent, string text, Vector2 position, float size)
    {
        var label = new GameObject(name, typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
        label.gameObject.layer = parent.gameObject.layer;
        label.rectTransform.SetParent(parent, false);
        label.rectTransform.sizeDelta = new Vector2(470f, 50f);
        label.rectTransform.anchoredPosition = position;
        label.font = _font;
        CCafeSecondaryButton.ApplyLabel(label);
        label.fontSize = size;
        label.text = text;
        label.raycastTarget = false;
        return label;
    }

    private static Image NewImage(string name, RectTransform parent)
    {
        var image = new GameObject(name, typeof(Image)).GetComponent<Image>();
        image.gameObject.layer = parent.gameObject.layer;
        image.rectTransform.SetParent(parent, false);
        return image;
    }

    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
    }
}
