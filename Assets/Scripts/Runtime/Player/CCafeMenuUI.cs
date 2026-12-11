using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public sealed class CCafeMenuUI
{
    private static readonly Color PanelColor = new Color32(48, 43, 34, 238);
    private static readonly Color TextColor = new Color32(255, 239, 207, 255);
    private static readonly Color SelectedColor = new Color32(255, 205, 118, 255);

    private readonly HashSet<CDrinkSO> _selected = new HashSet<CDrinkSO>();
    private readonly RectTransform _panel;
    private readonly Text _message;

    public CCafeMenuUI(RectTransform parent, Font font)
    {
        _panel = CreateRect("Daily Menu", parent);
        _panel.anchorMin = new Vector2(0f, 0.14f);
        _panel.anchorMax = new Vector2(0f, 0.86f);
        _panel.pivot = new Vector2(0f, 0.5f);
        _panel.anchoredPosition = new Vector2(28f, 0f);
        _panel.sizeDelta = new Vector2(345f, 0f);
        _panel.gameObject.AddComponent<Image>().color = PanelColor;

        Text title = CreateText("Title", _panel, font, "오늘의 메뉴", 27);
        title.fontStyle = FontStyle.Bold;
        title.rectTransform.anchorMin = new Vector2(0f, 1f);
        title.rectTransform.anchorMax = Vector2.one;
        title.rectTransform.offsetMin = new Vector2(18f, -54f);
        title.rectTransform.offsetMax = new Vector2(-18f, -12f);

        _message = CreateText("Menu Status", _panel, font, string.Empty, 18);
        _message.color = SelectedColor;
        _message.rectTransform.anchorMin = Vector2.zero;
        _message.rectTransform.anchorMax = Vector2.right;
        _message.rectTransform.offsetMin = new Vector2(18f, 10f);
        _message.rectTransform.offsetMax = new Vector2(-18f, 66f);

        RectTransform viewport = CreateRect("Menu List", _panel);
        Stretch(viewport, new Vector2(14f, 72f), new Vector2(-14f, -62f));
        viewport.gameObject.AddComponent<RectMask2D>();
        var scroll = _panel.gameObject.AddComponent<ScrollRect>();
        scroll.viewport = viewport;
        scroll.horizontal = false;
        scroll.vertical = true;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.scrollSensitivity = 32f;

        RectTransform list = CreateRect("Drinks", viewport);
        list.anchorMin = new Vector2(0f, 1f);
        list.anchorMax = Vector2.one;
        list.pivot = new Vector2(0.5f, 1f);
        list.sizeDelta = Vector2.zero;
        var layout = list.gameObject.AddComponent<VerticalLayoutGroup>();
        layout.spacing = 4f;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;
        var fitter = list.gameObject.AddComponent<ContentSizeFitter>();
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        scroll.content = list;

        CDrinkSO[] drinks = Resources.LoadAll<CDrinkSO>("SODatas/DrinkSO");
        Array.Sort(drinks, (a, b) => a.Id.CompareTo(b.Id));
        foreach (CDrinkSO drink in drinks)
        {
            if (drink.SellPrice > 0) AddDrinkToggle(list, drink, font);
        }

        ShowMessage(string.Empty);
    }

    public HashSet<CDrinkSO> CopySelection() => new HashSet<CDrinkSO>(_selected);
    public void SetVisible(bool visible) => _panel.gameObject.SetActive(visible);

    public void ShowMessage(string message)
    {
        _message.text = string.IsNullOrEmpty(message) && _selected.Count == 0
            ? "판매할 음료를 선택해 주세요."
            : message;
    }

    private void AddDrinkToggle(RectTransform list, CDrinkSO drink, Font font)
    {
        RectTransform row = CreateRect(drink.name, list);
        row.gameObject.AddComponent<LayoutElement>().preferredHeight = 37f;
        Image background = row.gameObject.AddComponent<Image>();
        background.color = new Color32(81, 66, 48, 255);
        Toggle toggle = row.gameObject.AddComponent<Toggle>();
        toggle.targetGraphic = background;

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

        Text label = CreateText("Drink Name", row, font, drink.DisplayName, 21);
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

    private static Text CreateText(string name, RectTransform parent, Font font, string value, int size)
    {
        Text text = CreateRect(name, parent).gameObject.AddComponent<Text>();
        text.font = font;
        text.text = value;
        text.fontSize = size;
        text.color = TextColor;
        text.alignment = TextAnchor.MiddleLeft;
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
