#if UNITY_EDITOR || DEVELOPMENT_BUILD
using TMPro;
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public sealed class CCafeDebugDrinkMenuUI
{
    private static readonly Color PanelColor = new Color32(48, 43, 34, 238);
    private static readonly Color TextColor = new Color32(255, 239, 207, 255);
    private static readonly Color SelectedColor = new Color32(255, 205, 118, 255);
    private const float SidePadding = 16f;
    private const float ListTop = 53f;
    private const float ListBottom = 112f;
    private const float CellHeight = 34f;
    private const float CellGap = 5f;

    private readonly HashSet<CDrinkSO> _selected = new HashSet<CDrinkSO>();
    private readonly Dictionary<CDrinkSO, Toggle> _toggles = new Dictionary<CDrinkSO, Toggle>();
    private readonly RectTransform _overlay;
    private readonly RectTransform _panel;
    private readonly TextMeshProUGUI _title, _notice, _message;
    private readonly ScrollRect _scroll;
    private readonly GridLayoutGroup _grid;
    private Vector2 _lastLayoutSize;
    private HashSet<CDrinkSO> _previousSelection;

    public bool IsOpen => _overlay.gameObject.activeInHierarchy;
    internal bool ConfirmationOnly { get; private set; }

    public CCafeDebugDrinkMenuUI(RectTransform parent, TMP_FontAsset font, Action confirm, Action cancel)
    {
        _overlay = CreateRect("Daily Menu Overlay", parent);
        Stretch(_overlay, Vector2.zero, Vector2.zero);
        _overlay.gameObject.AddComponent<Image>().color = new Color32(21, 16, 12, 128);

        _panel = CreateRect("Daily Menu", _overlay);
        _panel.anchorMin = _panel.anchorMax = new Vector2(0.5f, 0.5f);
        _panel.anchoredPosition = Vector2.zero;
        _panel.gameObject.AddComponent<Image>().color = PanelColor;

        _title = CreateText("Title", _panel, font, CLocale.Get("ui.menu.today_s_menu", "오늘의 메뉴"), 27);
        _title.fontStyle = FontStyles.Bold;
        _title.rectTransform.anchorMin = new Vector2(0f, 1f);
        _title.rectTransform.anchorMax = Vector2.one;
        _title.rectTransform.offsetMin = new Vector2(SidePadding, -45f);
        _title.rectTransform.offsetMax = new Vector2(-SidePadding, -8f);

        _message = CreateText("Menu Status", _panel, font, string.Empty, 18);
        _message.color = SelectedColor;
        _message.rectTransform.anchorMin = Vector2.zero;
        _message.rectTransform.anchorMax = Vector2.right;
        _message.rectTransform.offsetMin = new Vector2(SidePadding, 83f);
        _message.rectTransform.offsetMax = new Vector2(-SidePadding, 108f);
        _message.enableAutoSizing = true;
        _message.fontSizeMin = 12;
        _message.fontSizeMax = 18;

        _notice = CreateText("Test Menu Notice", _panel, font,
            CLocale.Get("ui.menu.the_menu_is_limited_for_testing_the_full_version_will_require_al", "테스트를 위해 메뉴를 한정합니다. 정식판은 해금된 모든 메뉴를 만들어야 합니다"), 16);
        _notice.alignment = TextAlignmentOptions.Center;
        _notice.color = new Color32(226, 210, 180, 255);
        _notice.enableAutoSizing = true;
        _notice.fontSizeMin = 11;
        _notice.fontSizeMax = 16;
        _notice.rectTransform.anchorMin = Vector2.zero;
        _notice.rectTransform.anchorMax = Vector2.right;
        _notice.rectTransform.offsetMin = new Vector2(SidePadding, 48f);
        _notice.rectTransform.offsetMax = new Vector2(-SidePadding, 82f);

        RectTransform viewport = CreateRect("Menu List", _panel);
        Stretch(viewport, new Vector2(SidePadding, ListBottom), new Vector2(-SidePadding, -ListTop));
        viewport.gameObject.AddComponent<RectMask2D>();
        viewport.gameObject.AddComponent<Image>().color = Color.clear;
        _scroll = viewport.gameObject.AddComponent<ScrollRect>();
        _scroll.viewport = viewport;
        _scroll.horizontal = false;
        _scroll.movementType = ScrollRect.MovementType.Clamped;
        _scroll.scrollSensitivity = 32f;

        RectTransform list = CreateRect("Drinks", viewport);
        list.anchorMin = new Vector2(0f, 1f);
        list.anchorMax = Vector2.one;
        list.pivot = new Vector2(0.5f, 1f);
        list.sizeDelta = Vector2.zero;
        _grid = list.gameObject.AddComponent<GridLayoutGroup>();
        _grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        _grid.spacing = new Vector2(8f, CellGap);
        _scroll.content = list;

        CDrinkSO[] drinks = Resources.LoadAll<CDrinkSO>("SODatas/DrinkSO");
        Array.Sort(drinks, (a, b) => a.Id.CompareTo(b.Id));
        foreach (CDrinkSO drink in drinks)
        {
            if (drink.SellPrice > 0) AddDrinkToggle(list, drink, font);
        }

        AddButton(_panel, font, "Cancel Menu", CLocale.Get("ui.menu.cancel", "취소"), false, cancel);
        AddButton(_panel, font, "Confirm Menu", CLocale.Get("ui.menu.open_caf", "영업 시작"), true, confirm);
        _overlay.gameObject.SetActive(false);
    }

    public HashSet<CDrinkSO> CopySelection() => new HashSet<CDrinkSO>(_selected);

    public void BeginConfirmation()
    {
        if (IsOpen) return;
        SetConfirmationMode(true);
        _previousSelection = null;
        _message.text = CLocale.Get("ui.menu.prepare_for_the_next_day", "다음 날 영업 준비를 시작해요.");
        Open();
    }

    public void BeginSelection(CCustomerOrderManager orders = null)
    {
        if (IsOpen) return;
        SetConfirmationMode(false);
        var manager = CGameManager.Instance;
        bool isOpeningNight = manager?.TutorialCheck(0, isDay: false) == true;
        HashSet<CDrinkSO> craftable = manager?.UsesStoryProgression == true && orders != null
            ? orders.GetCraftableMenu(_toggles.Keys) : null;
        foreach (var entry in _toggles)
        {
            bool visible = (!isOpeningNight || CGameManager.IsOpeningDrink(entry.Key))
                && (craftable == null || craftable.Contains(entry.Key));
            entry.Value.gameObject.SetActive(visible);
            if (visible) continue;

            _selected.Remove(entry.Key);
            entry.Value.SetIsOnWithoutNotify(false);
        }

        _previousSelection = CopySelection();
        Open();
        _scroll.verticalNormalizedPosition = 1f;
        ShowMessage(string.Empty);
    }

    private void SetConfirmationMode(bool confirmOnly)
    {
        ConfirmationOnly = confirmOnly;
        _title.text = confirmOnly ? CLocale.Get("ui.menu.open_the_caf", "영업을 시작할까요?") : CLocale.Get("ui.menu.today_s_menu", "오늘의 메뉴");
        _title.alignment = confirmOnly ? TextAlignmentOptions.Center : TextAlignmentOptions.Left;
        _message.alignment = confirmOnly ? TextAlignmentOptions.Center : TextAlignmentOptions.Left;
        _scroll.gameObject.SetActive(!confirmOnly);
        _notice.gameObject.SetActive(!confirmOnly);
    }

    private void Open()
    {
        _overlay.SetAsLastSibling();
        if (UnityEngine.EventSystems.EventSystem.current != null)
            UnityEngine.EventSystems.EventSystem.current.SetSelectedGameObject(null);
        _overlay.gameObject.SetActive(true);
        _lastLayoutSize = Vector2.zero;
        RefreshLayout();
    }

    public void RefreshLayout()
    {
        if (!IsOpen) return;

        Vector2 available = _overlay.rect.size;
        if (available.x <= 32f || available.y <= 32f || available == _lastLayoutSize) return;
        if (!ConfirmationOnly && available.y <= ListTop + ListBottom) return;
        _lastLayoutSize = available;
        if (ConfirmationOnly)
        {
            _panel.sizeDelta = new Vector2(440f, 176f);
            float scale = Mathf.Min(1f, (available.x - 24f) / 440f, (available.y - 24f) / 176f);
            _panel.localScale = Vector3.one * scale;
            return;
        }
        _panel.localScale = Vector3.one;

        // Canvas와 모바일 안전 영역 크기를 기준으로 열과 패널 크기를 정합니다.
        bool wide = available.x >= 610f && available.x >= available.y * 1.15f;
        int columns = wide ? 2 : 1;
        int visibleCount = 0;
        foreach (Toggle toggle in _toggles.Values)
            if (toggle.gameObject.activeSelf) visibleCount++;
        int rows = Mathf.CeilToInt((float)visibleCount / columns);
        float contentHeight = rows * CellHeight + Mathf.Max(0, rows - 1) * CellGap;
        float width = Mathf.Min(wide ? 578f : 350f, available.x - 32f);
        float heightLimit = Mathf.Min(wide ? 440f : 480f, available.y * (wide ? 0.72f : 0.82f));
        float height = Mathf.Min(contentHeight + ListTop + ListBottom, heightLimit);

        _panel.sizeDelta = new Vector2(width, height);
        _grid.constraintCount = columns;
        _grid.cellSize = new Vector2((width - SidePadding * 2f - _grid.spacing.x * (columns - 1)) / columns, CellHeight);
        _scroll.content.sizeDelta = new Vector2(0f, contentHeight);
        _scroll.vertical = contentHeight > height - ListTop - ListBottom + 0.5f;
        if (!_scroll.vertical)
        {
            _scroll.StopMovement();
            _scroll.content.anchoredPosition = Vector2.zero;
        }
    }

    public void FinishSelection(bool accepted)
    {
        if (!accepted && _previousSelection != null)
        {
            _selected.Clear();
            _selected.UnionWith(_previousSelection);
            foreach (var entry in _toggles)
                entry.Value.SetIsOnWithoutNotify(_selected.Contains(entry.Key));
        }

        _previousSelection = null;
        _overlay.gameObject.SetActive(false);
    }

    private static void AddButton(RectTransform panel, TMP_FontAsset font, string name, string caption, bool primary, Action click)
    {
        RectTransform rect = CreateRect(name, panel);
        rect.anchorMin = new Vector2(primary ? 0.5f : 0f, 0f);
        rect.anchorMax = new Vector2(primary ? 1f : 0.5f, 0f);
        rect.offsetMin = new Vector2(primary ? 4f : SidePadding, 10f);
        rect.offsetMax = new Vector2(primary ? -SidePadding : -4f, 44f);
        Image background = rect.gameObject.AddComponent<Image>();
        background.color = primary ? SelectedColor : new Color32(81, 66, 48, 255);
        Button button = rect.gameObject.AddComponent<Button>();
        button.targetGraphic = background;
        button.onClick.AddListener(() => click?.Invoke());
        TextMeshProUGUI label = CreateText("Label", rect, font, caption, 22);
        label.alignment = TextAlignmentOptions.Center;
        if (primary) label.color = PanelColor;
        Stretch(label.rectTransform, Vector2.zero, Vector2.zero);
    }

    public void ShowMessage(string message)
    {
        _message.text = string.IsNullOrEmpty(message) && _selected.Count == 0
            ? CLocale.Get("ui.menu.choose_drinks_to_sell", "판매할 음료를 선택해 주세요.")
            : message;
    }

    private void AddDrinkToggle(RectTransform list, CDrinkSO drink, TMP_FontAsset font)
    {
        RectTransform row = CreateRect(drink.name, list);
        Image background = row.gameObject.AddComponent<Image>();
        background.color = new Color32(81, 66, 48, 255);
        Toggle toggle = row.gameObject.AddComponent<Toggle>();
        toggle.targetGraphic = background;
        _toggles.Add(drink, toggle);

        RectTransform box = CreateRect("Checkbox", row);
        box.anchorMin = box.anchorMax = new Vector2(0f, 0.5f);
        box.anchoredPosition = new Vector2(23f, 0f);
        box.sizeDelta = new Vector2(20f, 20f);
        Image border = box.gameObject.AddComponent<Image>();
        border.color = TextColor;
        border.raycastTarget = false;

        RectTransform fill = CreateRect("Checked", box);
        Stretch(fill, new Vector2(3f, 3f), new Vector2(-3f, -3f));
        Image mark = fill.gameObject.AddComponent<Image>();
        mark.color = new Color32(112, 70, 39, 255);
        mark.raycastTarget = false;
        toggle.graphic = mark;

        TextMeshProUGUI label = CreateText("Drink Name", row, font, drink.DisplayName, 20);
        label.enableAutoSizing = true;
        label.fontSizeMin = 12;
        label.fontSizeMax = 20;
        Stretch(label.rectTransform, new Vector2(42f, 0f), new Vector2(-8f, 0f));

        // DrinkSO 1, 3, 4는 에스프레소, 아메리카노, 카페라떼
        bool selected = drink.Id == 1 || drink.Id == 3 || drink.Id == 4;
        toggle.SetIsOnWithoutNotify(selected);
        if (selected) _selected.Add(drink);
        toggle.onValueChanged.AddListener(isOn =>
        {
            if (isOn) _selected.Add(drink);
            else _selected.Remove(drink);
            ShowMessage(string.Empty);
        });
    }

    private static RectTransform CreateRect(string name, Transform parent)
    {
        var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
        rect.SetParent(parent, false);
        return rect;
    }

    private static TextMeshProUGUI CreateText(string name, RectTransform parent, TMP_FontAsset font, string value, int size)
    {
        TextMeshProUGUI text = CreateRect(name, parent).gameObject.AddComponent<TextMeshProUGUI>();
        text.font = font;
        text.text = value;
        text.fontSize = size;
        text.color = TextColor;
        text.alignment = TextAlignmentOptions.Left;
        text.raycastTarget = false;
        return text;
    }

    private static void Stretch(RectTransform rect, Vector2 min, Vector2 max)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = min;
        rect.offsetMax = max;
    }
}

#endif
