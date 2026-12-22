using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed partial class CCafeTheme
{
    private static readonly Dictionary<string, Color> _guestColors = new();
    private RawImage _whippedCream;
    private Image _drawer;
    private Image _drawerButton;
    private CMachinePlacementCard[] _machineCards;
    private float _drawerProgress;
    private CWhippedCreamExperiment _topping;

    private void UpdateWorkControls()
    {
        if (_whippedCream != null && _whippedCream.isActiveAndEnabled)
        {
            var root = (RectTransform)_whippedCream.transform.parent;
            Fit(root, 23, 75, 113, 58, TextAnchor.UpperLeft);
            SetRect(_whippedCream.rectTransform, 0, 0, root.rect.width, root.rect.height);

            if (_topping == null)
                _topping = root.GetComponent<CWhippedCreamExperiment>();

            var sprite = LoadSprite(_topping != null && _topping.IsDragging ? "CreamLit" : "CreamBase");

            if (sprite != null && _whippedCream.texture != sprite.texture)
                _whippedCream.texture = sprite.texture;

            _whippedCream.color = Color.white;
            HideText(root, "Whipped Cream Label");
        }

        if (_drawerButton == null || !_drawerButton.isActiveAndEnabled)
            return;

        var drawerTab = _drawerButton.rectTransform;
        bool opened = _drawer != null && _drawer.isActiveAndEnabled;
        _drawerProgress = Mathf.MoveTowards(_drawerProgress, opened ? 1 : 0, Time.unscaledDeltaTime * 8);
        float move = 285 * (1 - Mathf.SmoothStep(0, 1, _drawerProgress));

        if (!opened)
        {
            ApplySprite(_drawerButton, "DrawerButton");
            Fit(drawerTab, 1192, 309, 84, 101, TextAnchor.MiddleRight);

            return;
        }

        ApplySprite(_drawerButton, "Fold");
        Fit(drawerTab, 955 + move, 316, 61, 75, TextAnchor.MiddleRight);
        var panel = _drawer.rectTransform;
        ApplySprite(_drawer, "SheetDrawer");
        const int columns = 2;
        const float firstCardCenter = 130.5f;
        const float cardHeight = 95f;
        const float rowStride = 99f;
        const float bottomPadding = 34f;
        int rowCount = Mathf.Max(1, (_machineCards.Length + columns - 1) / columns);
        float drawerHeight = Mathf.Max(525f,
            firstCardCenter + (rowCount - 1) * rowStride + cardHeight * 0.5f + bottomPadding);
        panel.sizeDelta = new Vector2(282, drawerHeight);
        Fit(panel, 988 + move, 99, 282, drawerHeight, TextAnchor.MiddleRight);
        HideText(panel, "Title/Label");
        LayoutDecoration(panel, "Equipment", "DrawerTop", 0, 56f - drawerHeight * 0.5f, 246, 62);

        for (int i = 0; i < _machineCards.Length; i++)
        {
            if (_machineCards[i] == null)
                continue;

            var card = (RectTransform)_machineCards[i].transform;
            float cardCenter = firstCardCenter + i / columns * rowStride;
            SetRect(card, -52.5f + i % columns * 105, cardCenter - drawerHeight * 0.5f, 105, cardHeight);
            SetBackground(card, "MachineBase");
            var art = LayoutChild(card, "Artwork", -0.5f, -10.5f, 65, 60);

            if (art != null)
                FitThumbnail(art, 65, 60);

            var badge = LayoutChild(card, "Machine Stock Badge", 30.5f, -32, 38, 23);
            bool stocked = false;

            if (badge != null && badge.gameObject.activeSelf)
            {
                var count = LayoutLabel(badge, "Count", 0, 0, 34, 19, 14, _MILK);
                stocked = count.text != "×0";
                SetBackground(badge, stocked ? "PriceLit" : "PriceBase");
            }

            LayoutLabel(card, "Label", 0, 29.5f, 94, 21, 14.5f, stocked ? _INK : _HINT);
        }
    }

    private static void LayoutOrder(Image image)
    {
        var panel = image.rectTransform;
        bool flipped = panel.localScale.x < 0;
        ApplySprite(image, flipped ? "TicketLeft" : "Ticket", false);
        var text = panel.Find("Customer Name");

        if (text == null)
            return;

        if (_guestColors.Count == 0)
        {
            foreach (var profile in Resources.LoadAll<CCustomerSO>("SODatas/CustomerSO"))
                _guestColors[profile.CustomerName] = profile.MainColor;
        }

        float direction = flipped ? -1 : 1;
        var label = LayoutLabel(panel, "Customer Name", -96 * direction, -27, 81, 23, 17, _INK, scaleX: direction);
        var tag = LayoutDecoration(panel, "Badge", "Tag", -96 * direction, -27, 90, 28, true);
        tag.color = _guestColors.TryGetValue(label.text, out var color) ? color : new Color32(249, 190, 108, 255);
        LayoutLabel(panel, "Order Body", -9 * direction, 14, 253, 58, 18, _COFFEE,
            TextAlignmentOptions.Left, direction);
    }

    private static void LayoutDrinkSlot(Image image)
    {
        var panel = image.rectTransform;
        var label = panel.Find("Label").GetComponent<TMP_Text>();
        bool empty = label.text == "빈자리";
        var manager = CGameManager.Instance;
        bool tutorial = manager != null && (manager.IsOpeningDay || manager.IsSecondDay || manager.IsThirdDay);
        LayoutDecoration(panel, "Empty slot", empty ? (tutorial ? "CupSpace" : "TraySlot") : null, 0, 0, tutorial ?
            138 : 132, tutorial ? 93 : 81, true);
        label.maxVisibleCharacters = empty ? 0 : int.MaxValue;
        var cup = panel.Find("Cup").GetComponent<Image>();

        if (cup != null)
            cup.enabled = !empty;
    }

    private static void LayoutClock(Image image)
    {
        var panel = image.rectTransform;
        bool waitingForServe = CGameManager.Instance?.IsWaitingForTutorialServe == true;
        var size = waitingForServe ? new Vector2(229, 77) : new Vector2(206, 77);

        if (panel.sizeDelta != size)
            panel.sizeDelta = size;

        string clock = waitingForServe ? "LessonClock" : "WorkClock";
        DrawHud(image, clock, waitingForServe ? 140 : 139, waitingForServe ? 8 : 9, TextAnchor.UpperLeft);
        var gauge = LayoutChild(panel, "Business Gauge", waitingForServe ? -71.5f : -61, 0, 40, 40);

        if (gauge != null)
            gauge.GetComponent<Graphic>().color = _RUST;

        LayoutLabel(panel, "Progress", waitingForServe ? 25 : 26, -11.5f, 123, 19, 14, _HINT,
            TextAlignmentOptions.Left);
        LayoutLabel(panel, "Business Clock", waitingForServe ? 27 : 26, 9.5f, 123, 24, 17, _COFFEE,
            TextAlignmentOptions.Left);
    }

    private static void LayoutFurnitureBar(Image image)
    {
        image.color = Color.clear;
        var bar = (RectTransform)image.transform.Find("Furniture Actions");

        if (bar == null)
            return;

        bar.sizeDelta = new Vector2(800, 82);
        Fit(bar, 240, 605, 800, 82);
        LayoutButton(bar, "90도 회전", "TurnItem", -306, 1.5f, 162, 49);
        // This button's text changes with the selected view, so use the same blank paper art.
        var view = LayoutChild(bar, "3인칭 보기", -118, 1.5f, 178, 65);
        if (view != null)
        {
            SetBackground(view, "Button");
            var label = view.GetComponentInChildren<TMP_Text>(true);
            if (label != null)
            {
                SetRect(label.rectTransform, 0, 1.5f, 150, 41);
                label.maxVisibleCharacters = int.MaxValue;
                label.enableAutoSizing = true;
                label.fontSizeMin = 15;
                label.fontSizeMax = 19;
                label.fontStyle = FontStyles.Bold;
                label.color = _COFFEE;
                label.enableWordWrapping = false;
            }
        }
        LayoutButton(bar, "설치", "PlaceItem", 98, 0, 216, 62);
        LayoutButton(bar, "돌아가기", "BackItem", 309, 1.5f, 161, 49);
        var button = bar.Find("설치").GetComponent<Button>();
        button.transition = Selectable.Transition.None;
        button.image.canvasRenderer.SetColor(Color.white);
        button.image.color = button.interactable ? Color.white : new Color(1f, 1f, 1f, 0.55f);
    }

    private static void LayoutPlacementHint(Image image)
    {
        ApplySprite(image, "HintBar");
        var rect = image.rectTransform;
        rect.anchorMin = rect.anchorMax = Vector2.one * 0.5f;
        rect.sizeDelta = new Vector2(530, 60);
        Fit(rect, 375, 531, 530, 60);
        var text = LayoutLabel(rect, "Furniture placement hint", 0, 0, 508, 53, 17, _MILK);
        var outline = text.GetComponent<Outline>();

        if (outline != null)
            outline.enabled = false;
    }
}
