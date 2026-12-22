using System;
using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class CCafeRecipeBookUI
{
    private static CCafeRecipeBookUI _openBook;
    private float? _previousTimeScale;

    public static bool BlocksGameplayInput => _openBook?.IsOpen == true;

    private const float CardHeight = 134f;
    private const float Gap = 10f;
    private static readonly Color Ink = CCafeSecondaryButton.Ink;
    private static readonly Color Muted = new Color32(121, 88, 70, 255);

    private readonly CDrinkSO[] _drinks;
    private readonly List<RecipeCard> _cards = new List<RecipeCard>();
    private readonly RectTransform _overlay;
    private readonly RectTransform _panel;
    private readonly ScrollRect _scroll;
    private readonly GridLayoutGroup _grid;
    private readonly TextMeshProUGUI _emptyLabel;
    private Vector2 _layoutSize;
    private int _visibleCardCount;

    private struct RecipeCard
    {
        public CDrinkSO Drink;
        public GameObject Root;
        public TextMeshProUGUI Price, Name, Ingredients;
    }

    public bool IsOpen => _overlay.gameObject.activeSelf;

    public CCafeRecipeBookUI(RectTransform parent, TMP_FontAsset font, Action close)
    {
        _overlay = Rect("Recipe Book Overlay", parent);
        Stretch(_overlay, Vector2.zero, Vector2.zero);
        _overlay.gameObject.AddComponent<Image>().color = new Color32(21, 16, 12, 156);

        _panel = Rect("Recipe Book", _overlay);
        _panel.anchorMin = _panel.anchorMax = new Vector2(0.5f, 0.5f);
        CCafeSecondaryButton.ApplySurface(_panel.gameObject.AddComponent<Image>());

        var title = Text("Recipe Book Title", _panel, font, CLocale.Get("ui.recipebook.recipe_book", "레시피 북"), 34, Ink);
        TopBand(title.rectTransform, 23f, 90f, 15f, 62f);
        var hint = Text("Recipe Book Hint", _panel, font,
            CLocale.Get("ui.recipebook.see_which_drinks_you_can_make_with_your_installed_machines", "지금 설치한 기계로 만들 수 있는 음료를 확인해요."), 21, Muted);
        TopBand(hint.rectTransform, 25f, 25f, 63f, 104f);

        var closeRect = Rect("Close Recipe Book", _panel);
        closeRect.anchorMin = closeRect.anchorMax = Vector2.one;
        closeRect.pivot = Vector2.one;
        closeRect.anchoredPosition = new Vector2(-19f, -17f);
        closeRect.sizeDelta = new Vector2(56f, 52f);
        var closeSurface = closeRect.gameObject.AddComponent<Image>();
        CCafeSecondaryButton.ApplySurface(closeSurface);
        var button = closeRect.gameObject.AddComponent<Button>();
        button.targetGraphic = closeSurface;
        button.onClick.AddListener(() => close?.Invoke());
        var cross = Text("Close Label", closeRect, font, CLocale.Get("ui.recipebook.close", "닫기"), 20, Ink);
        cross.alignment = TextAlignmentOptions.Center;
        Stretch(cross.rectTransform, Vector2.zero, Vector2.zero);

        var viewport = Rect("Recipe Book Viewport", _panel);
        Stretch(viewport, new Vector2(23f, 22f), new Vector2(-23f, -108f));
        viewport.gameObject.AddComponent<Image>().color = Color.clear;
        viewport.gameObject.AddComponent<RectMask2D>();
        _scroll = viewport.gameObject.AddComponent<ScrollRect>();
        _scroll.viewport = viewport;
        _scroll.horizontal = false;
        _scroll.movementType = ScrollRect.MovementType.Clamped;
        _scroll.scrollSensitivity = 48f;

        var list = Rect("Recipe Cards", viewport);
        list.anchorMin = new Vector2(0f, 1f);
        list.anchorMax = Vector2.one;
        list.pivot = new Vector2(0.5f, 1f);
        list.anchoredPosition = Vector2.zero;
        _scroll.content = list;
        _grid = list.gameObject.AddComponent<GridLayoutGroup>();
        _grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        _grid.spacing = new Vector2(Gap, Gap);

        _emptyLabel = Text("No Available Recipes", viewport, font,
            CLocale.Get("ui.recipebook.no_drinks_can_be_made_right_now", "지금 만들 수 있는 음료가 없어요."), 23, Muted);
        _emptyLabel.alignment = TextAlignmentOptions.Center;
        Stretch(_emptyLabel.rectTransform, new Vector2(12f, 10f), new Vector2(-12f, -10f));

        _drinks = Resources.LoadAll<CDrinkSO>("SODatas/DrinkSO");
        Array.Sort(_drinks, (a, b) => a.Id.CompareTo(b.Id));
        foreach (CDrinkSO drink in _drinks)
        {
            if (drink.SellPrice > 0) AddCard(list, font, drink);
        }
        _overlay.gameObject.SetActive(false);
    }

    public void Open(CCustomerOrderManager orders, bool pauseBusiness = false)
    {
        if (IsOpen || BlocksGameplayInput) return;
        RefreshLocale();
        var craftable = orders?.GetCraftableMenu(_drinks);
        var manager = CGameManager.Instance;
        _visibleCardCount = 0;
        foreach (RecipeCard card in _cards)
        {
            bool ready = craftable != null && craftable.Contains(card.Drink);
            card.Root.SetActive(ready);
            if (!ready) continue;

            _visibleCardCount++;
            card.Price.text = (manager?.GetEffectiveSellPrice(card.Drink.SellPrice) ?? card.Drink.SellPrice) + " G";
        }
        _emptyLabel.gameObject.SetActive(_visibleCardCount == 0);

        _overlay.SetAsLastSibling();
        UnityEngine.EventSystems.EventSystem.current?.SetSelectedGameObject(null);
        _overlay.gameObject.SetActive(true);
        _layoutSize = Vector2.zero;
        RefreshLayout();
        _scroll.StopMovement();
        _scroll.content.anchoredPosition = Vector2.zero;
        _scroll.verticalNormalizedPosition = 1f;
        _openBook = this;
        if (pauseBusiness)
        {
            _previousTimeScale = Time.timeScale;
            Time.timeScale = 0f;
        }
    }

    public void Close()
    {
        if (_previousTimeScale.HasValue)
        {
            Time.timeScale = _previousTimeScale.Value;
            _previousTimeScale = null;
        }
        if (_openBook == this) _openBook = null;
        if (_overlay != null) _overlay.gameObject.SetActive(false);
    }

    public void RefreshLayout()
    {
        if (!IsOpen) return;
        Vector2 available = _overlay.rect.size;
        if (available == _layoutSize || available.x < 40f || available.y < 40f) return;
        _layoutSize = available;
        int columns = available.x >= 820f ? 2 : 1;
        float width = Mathf.Min(columns == 2 ? 828f : 490f, available.x - 28f);
        float height = Mathf.Min(725f, available.y - 28f);
        _panel.sizeDelta = new Vector2(width, height);
        _grid.constraintCount = columns;
        _grid.cellSize = new Vector2(Mathf.Max(1f, (width - 46f - Gap * (columns - 1)) / columns), CardHeight);
        int rows = Mathf.CeilToInt(_visibleCardCount / (float)columns);
        _scroll.content.sizeDelta = new Vector2(0f, rows * CardHeight + Mathf.Max(0, rows - 1) * Gap);
        _scroll.vertical = _scroll.content.sizeDelta.y > height - 130f;
    }

    private void AddCard(RectTransform list, TMP_FontAsset font, CDrinkSO drink)
    {
        var row = Rect("Recipe " + drink.Id, list);
        row.gameObject.AddComponent<Image>().color = new Color32(255, 245, 223, 255);
        var iconRect = Rect("Drink Icon", row);
        iconRect.anchorMin = iconRect.anchorMax = new Vector2(0f, 0.5f);
        iconRect.anchoredPosition = new Vector2(44f, 6f);
        iconRect.sizeDelta = new Vector2(63f, 63f);
        var icon = iconRect.gameObject.AddComponent<Image>();
        icon.sprite = drink.Icon;
        icon.preserveAspect = true;
        icon.raycastTarget = false;
        icon.enabled = drink.Icon != null;
        float inset = drink.Icon != null ? 85f : 13f;

        var name = Text("Drink Name", row, font, drink.DisplayName, 26, Ink);
        TopBand(name.rectTransform, inset, 14f, 9f, 41f);
        var ingredients = Text("Recipe Ingredients", row, font, GetRecipeText(drink), 20, Ink);
        TopBand(ingredients.rectTransform, inset, 12f, 43f, 94f);

        var price = Text("Drink Price", row, font, string.Empty, 19, Ink);
        price.alignment = TextAlignmentOptions.MidlineRight;
        price.rectTransform.anchorMin = price.rectTransform.anchorMax = Vector2.one;
        price.rectTransform.pivot = Vector2.one;
        price.rectTransform.sizeDelta = new Vector2(64f, 26f);
        price.rectTransform.anchoredPosition = new Vector2(-12f, -100f);
        _cards.Add(new RecipeCard { Drink = drink, Root = row.gameObject, Price = price, Name = name, Ingredients = ingredients });
    }

    internal void RefreshLocale()
    {
        foreach (RecipeCard card in _cards)
        {
            card.Name.text = card.Drink.DisplayName;
            card.Ingredients.text = GetRecipeText(card.Drink);
        }
    }

    private static string GetRecipeText(CDrinkSO drink)
    {
        string ingredients = IngredientNames(drink.Ingredients, " + ");
        string toppings = IngredientNames(drink.FinishingIngredients, " → ");
        return toppings.Length > 0 ? string.Format(
            CLocale.Get("ui.recipebook.ingredients_with_toppings", "{0}\n마지막에: {1}"), ingredients, toppings)
            : ingredients;
    }

    private static string IngredientNames(CIngredientSO[] ingredients, string separator)
    {
        var names = new StringBuilder();
        if (ingredients != null)
        {
            foreach (var ingredient in ingredients)
            {
                if (ingredient == null) continue;
                if (names.Length > 0) names.Append(separator);
                names.Append(ingredient.Name);
            }
        }
        return names.ToString();
    }

    private static TextMeshProUGUI Text(string name, RectTransform parent, TMP_FontAsset font,
        string caption, float size, Color color)
    {
        var label = Rect(name, parent).gameObject.AddComponent<TextMeshProUGUI>();
        label.font = font;
        label.text = caption;
        label.alignment = TextAlignmentOptions.MidlineLeft;
        label.enableAutoSizing = true;
        label.fontSizeMin = 13f;
        label.fontSizeMax = size;
        label.fontSize = size;
        label.enableWordWrapping = true;
        label.color = color;
        label.raycastTarget = false;
        return label;
    }

    private static RectTransform Rect(string name, Transform parent)
    {
        var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        return rect;
    }

    private static void TopBand(RectTransform rect, float left, float right, float top, float bottom)
    {
        rect.anchorMin = Vector2.up;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = new Vector2(left, -bottom);
        rect.offsetMax = new Vector2(-right, -top);
    }

    private static void Stretch(RectTransform rect, Vector2 min, Vector2 max)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = min;
        rect.offsetMax = max;
    }
}
