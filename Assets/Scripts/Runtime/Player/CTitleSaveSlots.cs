using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

internal sealed class CTitleSaveSlots
{
    private readonly Func<int, string> _describeSlot;
    private readonly Action<bool> _onVisibilityChanged;
    private readonly Func<int, bool> _hasSave;
    private readonly Func<int, bool> _deleteSave;
    private readonly Button _start;
    private readonly Button _entry;
    private readonly TMP_FontAsset _font;
    private readonly RectTransform _overlay;
    private readonly TMP_Text[] _rows = new TMP_Text[CSaveManager.SlotCount];
    private readonly TMP_Text _entryLabel;
    private readonly TMP_Text _message;
    private readonly RectTransform _slotPanel;
    private readonly RectTransform _deletePanel;
    private readonly Button _deleteButton;
    private readonly TMP_Text _deleteHeading;
    private int _candidate;
    private int _slotToDelete;

    public int SelectedSlot { get; private set; }
    public bool IsOpen => _overlay.gameObject.activeSelf;

    public CTitleSaveSlots(Button start, Func<int, string> describeSlot, Action<bool> onVisibilityChanged,
        Func<int, bool> hasSave = null, Func<int, bool> deleteSave = null)
    {
        _start = start;
        _font = start.GetComponentInChildren<TMP_Text>().font;
        _describeSlot = describeSlot;
        _onVisibilityChanged = onVisibilityChanged;
        _hasSave = hasSave ?? CSaveManager.HasSave;
        _deleteSave = deleteSave ?? CSaveManager.TryDeleteSlot;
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
        var panelRect = _slotPanel = panel.rectTransform;
        panelRect.sizeDelta = new Vector2(506f, 438f);
        CCafeSecondaryButton.ApplySurface(panel);

        MakeLabel("Heading", panelRect, CLocale.Get("ui.titlesaveslots.switch_save", "세이브 전환"), new Vector2(0f, 166f), 34f);
        for (int index = 0; index < _rows.Length; index++)
        {
            int slot = index + 1;
            var row = MakeButton($"Save Slot {slot}", panelRect, "", new Vector2(432f, 60f),
                new Vector2(0f, 94f - index * 72f), () => Select(slot));
            _rows[index] = row.GetComponentInChildren<TMP_Text>();
        }
        _message = MakeLabel("Save Slot Status", panelRect, "", new Vector2(0f, -112f), 22f);
        _deleteButton = MakeButton("Delete Selected Save", panelRect, CLocale.Get("ui.titlesaveslots.delete", "삭제"), new Vector2(132f, 55f),
            new Vector2(-150f, -169f), AskToDelete);
        MakeButton("Cancel Save Slot", panelRect, CLocale.Get("ui.titlesaveslots.cancel", "취소"), new Vector2(132f, 55f),
            new Vector2(0f, -169f), Cancel);
        MakeButton("Confirm Save Slot", panelRect, CLocale.Get("ui.titlesaveslots.select", "선택"), new Vector2(132f, 55f),
            new Vector2(150f, -169f), Confirm);

        Image deletePanel = NewImage("Delete Save Confirmation", _overlay);
        _deletePanel = deletePanel.rectTransform;
        _deletePanel.sizeDelta = new Vector2(506f, 260f);
        CCafeSecondaryButton.ApplySurface(deletePanel);
        _deleteHeading = MakeLabel("Delete Save Heading", _deletePanel, "", new Vector2(0f, 76f), 30f);
        MakeLabel("Delete Save Warning", _deletePanel, CLocale.Get("ui.titlesaveslots.deleted_progress_cannot_be_recovered", "삭제한 진행 기록은 되돌릴 수 없어요."), new Vector2(0f, 10f), 23f);
        MakeButton("Cancel Delete Save", _deletePanel, CLocale.Get("ui.titlesaveslots.cancel", "취소"), new Vector2(158f, 55f),
            new Vector2(-92f, -72f), Cancel);
        MakeButton("Confirm Delete Save", _deletePanel, CLocale.Get("ui.titlesaveslots.delete_save", "삭제하기"), new Vector2(158f, 55f),
            new Vector2(92f, -72f), ConfirmDelete);
        _deletePanel.gameObject.SetActive(false);
        _overlay.gameObject.SetActive(false);
    }

    public void Open(string message = "")
    {
        _candidate = SelectedSlot;
        ShowSlotList();
        _message.text = message;
        _overlay.SetAsLastSibling();
        _overlay.gameObject.SetActive(true);
        _start.interactable = false;
        _entry.interactable = false;
        UnityEngine.EventSystems.EventSystem.current?.SetSelectedGameObject(null);
        _onVisibilityChanged(true);
        RefreshRows();
    }

    public void Cancel()
    {
        if (_slotToDelete != 0)
        {
            ShowSlotList();
            RefreshRows();
            return;
        }

        Close();
    }

    private void AskToDelete()
    {
        if (!_hasSave(_candidate)) return;

        _slotToDelete = _candidate;
        _deleteHeading.text = string.Format(CLocale.Get("ui.titlesaveslots.delete_save_slot_0", "{0}번 세이브를 삭제할까요?"), _slotToDelete);
        _slotPanel.gameObject.SetActive(false);
        _deletePanel.gameObject.SetActive(true);
        UnityEngine.EventSystems.EventSystem.current?.SetSelectedGameObject(null);
    }

    private void ConfirmDelete()
    {
        int slot = _slotToDelete;
        if (slot == 0) return;

        bool deleted = _deleteSave(slot);
        ShowSlotList();
        _message.text = deleted ? string.Format(CLocale.Get("ui.titlesaveslots.save_slot_0_deleted", "{0}번 세이브를 삭제했어요."), slot) : CLocale.Get("ui.titlesaveslots.could_not_delete_please_try_again", "삭제하지 못했어요. 다시 시도해 주세요.");
        RefreshRows();
    }

    private void ShowSlotList()
    {
        _slotToDelete = 0;
        _deletePanel.gameObject.SetActive(false);
        _slotPanel.gameObject.SetActive(true);
        UnityEngine.EventSystems.EventSystem.current?.SetSelectedGameObject(null);
    }

    private void Select(int slot)
    {
        _candidate = slot;
        _message.text = string.Empty;
        RefreshRows();
    }

    private void Confirm()
    {
        SelectedSlot = _candidate;
        RefreshEntry();
        Close();
    }

    internal void RefreshLocale()
    {
        RefreshEntry();
        if (IsOpen) RefreshRows();
        if (_slotToDelete > 0) _deleteHeading.text = string.Format(CLocale.Get("ui.titlesaveslots.delete_save_slot_0", "{0}번 세이브를 삭제할까요?"), _slotToDelete);
    }

    private void RefreshEntry() => _entryLabel.text = string.Format(CLocale.Get("ui.titlesaveslots.switch_save_slot_0", "세이브 전환 · {0}번"), SelectedSlot);

    private void RefreshRows()
    {
        _deleteButton.interactable = _hasSave(_candidate);
        for (int index = 0; index < _rows.Length; index++)
        {
            int slot = index + 1;
            TMP_Text label = _rows[index];
            string current = slot == SelectedSlot ? CLocale.Get("ui.titlesaveslots.current", " · 현재") : "";
            label.text = string.Format(CLocale.Get("ui.titlesaveslots.slot_0_1_2", "{0}번   {1}{2}"), slot, _describeSlot(slot), current);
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
