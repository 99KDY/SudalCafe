using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed partial class CCafeTheme
{
    private static Dictionary<string, CDrinkSO> _drinksByName;

    private static void LayoutDrinks(Image image, bool menu)
    {
        var panel = image.rectTransform;
        var view = (RectTransform)panel.Find(menu ? "Menu List" : "Recipe Book Viewport");

        if (menu)
            panel.parent.GetComponent<Image>().color = view.gameObject.activeSelf ? _PANEL_SHADE : _STORY_SHADE;

        if (menu && !view.gameObject.activeSelf)
        {
            var header = panel.Find("Sheet Title");

            if (header != null)
                header.GetComponent<Image>().enabled = false;

            LayoutConfirm(image);

            return;
        }

        var scroll = view.GetComponent<ScrollRect>();
        var list = scroll.content;
        int count = 0;

        foreach (Transform rect in list)
        {
            if (rect.gameObject.activeSelf)
                count++;
        }

        bool featured = count <= 2;
        int columns = featured ? Mathf.Max(count, 1) : count <= 6 ? 2 : 3;
        int rows = Mathf.Max(1, (count + columns - 1) / columns);
        float stride = featured ? (menu ? 147 : 250) : (menu ? 76 : 98);
        float width = featured ? 630 : 60 + 270 * columns;
        float height = featured ? (menu ? 395 : 414) : Mathf.Min(620, (menu ? 247 : 140) + rows * stride);
        string paper = featured ? (menu ? "SheetList" : "SheetRead") : "Paper";
        LayoutPanel(image, paper, menu ? "TabDaily" : "TabRecipes", width, height, menu ? null : "Close Recipe Book");
        HideText(panel, menu ? "Title" : "Recipe Book Title");

        if (!menu)
        {
            HideText(panel, "Close Label");
            LayoutLabel(panel, "Recipe Book Hint", 0, 81 - height / 2, width - 80, 30, 16, _HINT);
            LayoutDecoration(panel, "Binding", count == 2 ? "Ring" : null, 0, 27, 26, 223);
        }

        float top = featured ? (menu ? 77 : 113) : (menu ? 78 : 107);
        float visible = featured ? stride : height - top - (menu ? 166 : 29);
        float viewportHeight = visible + 8;
        float inset = featured ? 3 : 8;
        SetRect(view, 0, top - inset + (viewportHeight - height) / 2, width - 48, viewportHeight);
        var grid = list.GetComponent<GridLayoutGroup>();
        grid.constraintCount = columns;
        grid.cellSize = new Vector2(featured ? 273 : 260, stride - 4);
        grid.spacing = new Vector2(featured ? 13 : 10, 4);
        grid.childAlignment = TextAnchor.UpperCenter;
        list.sizeDelta = new Vector2(0, rows * stride);
        scroll.vertical = rows * stride - 4 > viewportHeight;

        if (!scroll.vertical && list.anchoredPosition != Vector2.zero)
            list.anchoredPosition = Vector2.zero;

        int picked = 0;

        foreach (RectTransform row in list)
        {
            if (!row.gameObject.activeSelf)
                continue;

            if (!menu)
            {
                SetBackground(row, featured ? "DrinkBase" : "GridBase");
                LayoutChild(row, "Drink Icon", featured ? 0 : -85, featured ? -63 : -2, featured ? 108 : 66, featured ?
                    98 : 60);
                LayoutDecoration(row, "Cup Shade", "CupShade", featured ? 0 : -85, featured ? -32 : 24, featured ? 84 :
                    56, featured ? 14 : 9, true);
                LayoutLabel(row, "Drink Name", featured ? 0 : 7, featured ? -1 : -20, featured ? 245 : 108, 30,
                    featured ? 22 : 18, _COFFEE, featured ? TextAlignmentOptions.Center : TextAlignmentOptions.Left);
                var details = LayoutLabel(row, "Recipe Ingredients", featured ? 0 : 34, featured ? 36 : 14, featured ?
                    249 : 162, 46, featured ? 16 : 14.5f, _HINT, featured ? TextAlignmentOptions.Center :
                    TextAlignmentOptions.Left);
                details.enableWordWrapping = true;
                LayoutDecoration(row, "Price Seal", "PriceLit", featured ? 0 : 90, featured ? 88 : -20, featured ? 89 :
                    57, 30, true);
                LayoutLabel(row, "Drink Price", featured ? 0 : 90, featured ? 88 : -20, featured ? 79 : 50, 25, 16.7f,
                    _MILK);
                continue;
            }

            var toggle = row.GetComponent<Toggle>();
            bool on = toggle.isOn;

            if (on)
                picked++;

            SetBackground(row, featured ? (on ? "PickLit" : "PickBase") : (on ? "SelectLit" : "SelectBase"));
            var box = LayoutChild(row, "Checkbox", featured ? -104.5f : -100, featured ? -40.5f : 0, 28, 28);
            SetBackground(box, on ? "ChoiceLit" : "ChoiceBase");
            box.Find("Checked").GetComponent<Image>().enabled = false;
            LayoutLabel(row, "Drink Name", featured ? 0 : 49.5f, featured ? 39.5f : 0, featured ? 248 : 133, 34,
                featured ? 22 : 18, _COFFEE, featured ? TextAlignmentOptions.Center : TextAlignmentOptions.Left);

            if (_drinksByName == null)
            {
                _drinksByName = new Dictionary<string, CDrinkSO>();

                foreach (var recipe in Resources.LoadAll<CDrinkSO>("SODatas/DrinkSO"))
                    _drinksByName[recipe.name] = recipe;
            }

            bool available = _drinksByName.TryGetValue(row.name, out CDrinkSO drink);

            if (available && drink.Icon != null)
            {
                var icon = LayoutDecoration(row, "Drink Icon", null, featured ? 0 : -51, featured ? -17.5f : 0,
                    featured ? 108 : 58, featured ? 85 : 51, keepVisible: true);
                icon.sprite = drink.Icon;
                icon.preserveAspect = true;
                icon.enabled = true;
            }

            bool show = featured && available;
            LayoutDecoration(row, "Seal", show ? "PriceLit" : null, 82.5f, -39.5f, 73, 30);

            if (show)
            {
                int price = drink.SellPrice;
                LayoutLabel(row, "Amount", 82.5f, -39.5f, 64, 25, 16.7f, _MILK).text =
                    (CGameManager.Instance?.GetEffectiveSellPrice(price) ?? price) + " G";
            }

            var amount = row.Find("Amount");

            if (amount != null)
                amount.GetComponent<TMP_Text>().enabled = show;
        }

        if (!menu)
            return;

        var state = LayoutLabel(panel, "Menu Status", 0, height / 2 - 150, width - 60, 30, 18, _RUST);

        if (state.text.Length == 0 || state.text.StartsWith("오늘 판매할 음료") || state.text.StartsWith("Today\'s menu") ||
            IsLocaleText(state.text, "판매할 음료를 선택해 주세요.") || IsLocaleText(state.text, "음료를 한 가지 이상 선택해 주세요."))
            state.text = picked > 0 ? string.Format(CLocale.Get("ui.theme.menu_selected", "오늘 판매할 음료  {0}종 선택"), picked) : CLocale.Get("ui.theme.menu_choose_one", "음료를 한 가지 이상 선택해 주세요.");

        LayoutLabel(panel, "Test Menu Notice", 0, height / 2 - 123, width - 55, 26, 15, _HINT).text =
            CLocale.Get("ui.theme.menu_notice", "현재 설치한 기계로 만들 수 있는 음료 중에서 선택할 수 있어요.");
        LayoutButton(panel, "Cancel Menu", "NoMenu", -157, height / 2 - 64.5f, 210, 53);
        LayoutButton(panel, "Confirm Menu", "ApplyMenu", 112.5f, height / 2 - 64.5f, 299, 53);
        panel.Find("Confirm Menu").GetComponent<Image>().color = picked == 0 ? new Color(1, 1, 1, 0.48f) : Color.white;
    }

    private static void LayoutConfirm(Image image)
    {
        RectTransform panel = image.rectTransform;
        HideText(panel, "Title");
        var status = panel.Find("Menu Status").GetComponent<TMP_Text>();
        var yes = panel.Find("Confirm Menu").GetComponent<Image>();
        var no = panel.Find("Cancel Menu").GetComponent<Image>();
        status.alignment = TextAlignmentOptions.Center;
        ApplySprite(image, "OpenConfirmation");
        panel.sizeDelta = new Vector2(536, 294);
        Fit(panel, 372, 204, 536, 294);
        LayoutChild(panel, "Menu Status", 0, -4, 445, 64);
        status.fontSizeMax = 21;
        status.color = _INK;
        LayoutChild(panel, "Cancel Menu", -119, 67, 202, 68);
        LayoutChild(panel, "Confirm Menu", 102, 67, 236, 68);
        SetLabelledButton(no, "ConfirmNo");
        SetLabelledButton(yes, "ConfirmYes");
    }
}
