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
    private SMachineCard[] _machineCards;
    private string _drawerLanguage;
    private float _drawerProgress;
    private CWhippedCreamExperiment _topping;

    private struct SMachineCard
    {
        public RectTransform Panel;
        public RawImage Artwork;
        public Texture Icon;
        public TMP_Text Count;
        public string Stock;
    }

    private void RegisterMachineCards(Image drawer)
    {
        _drawer = drawer;
        _drawerLanguage = null;
        var cards = drawer.GetComponentsInChildren<CMachinePlacementCard>(true);
        _machineCards = new SMachineCard[cards.Length];

        for (int i = 0; i < cards.Length; i++)
        {
            _machineCards[i].Panel = (RectTransform)cards[i].transform;
        }
    }

    private void UpdateWorkControls()
    {
        if (_whippedCream != null && _whippedCream.isActiveAndEnabled)
        {
            var root = (RectTransform)_whippedCream.transform.parent;
            bool english = CLocale.Language == "en";
            Fit(root, 23, 75, english ? 126 : 113, 58, TextAnchor.UpperLeft);
            SetRect(_whippedCream.rectTransform, 0, 0, root.rect.width, root.rect.height);

            if (_topping == null)
                _topping = root.GetComponent<CWhippedCreamExperiment>();

            bool dragging = _topping != null && _topping.IsDragging;
            string creamArt = dragging ? "CreamLit" : "CreamBase";
            Rect creamCaption = default;
            Material creamMaterial = english ? LocalePaperMaterial(creamArt, out creamCaption) : null;
            var sprite = LoadSprite(CLocale.Language == "en" && creamMaterial == null ? (dragging ? "Gold" : "Button") : creamArt);
            if (_whippedCream.material != creamMaterial && (creamMaterial != null || _whippedCream.material != _whippedCream.defaultMaterial))
                _whippedCream.material = creamMaterial;

            if (sprite != null && _whippedCream.texture != sprite.texture)
                _whippedCream.texture = sprite.texture;

            _whippedCream.color = Color.white;
            if (CLocale.Language == "en")
            {
                // Use the English-specific caption rectangle from the same artwork
                // mapping; keep the control's hit area and original whipped-cream icon.
                Rect captionArea = creamMaterial != null ? creamCaption : new Rect(.08f, .15f, .84f, .70f);
                float x = (captionArea.center.x - .5f) * root.rect.width;
                float y = (captionArea.center.y - .5f) * root.rect.height;
                // Fit() stretches this original RawImage holder non-uniformly.
                // Counter-scale the caption, so a 22 point font is not flattened.
                Vector3 scale = root.lossyScale;
                float ratio = Mathf.Max(.1f, scale.y / Mathf.Max(.001f, scale.x));
                float width = captionArea.width * root.rect.width / ratio;
                float height = captionArea.height * root.rect.height;
                var captionRect = root.Find("Whipped Cream Label") as RectTransform;
                TMP_Text caption;
                if (captionRect == null)
                    caption = LayoutLabel(root, "Whipped Cream Label", x, y, width, height,
                        22 / ratio, _INK, TextAlignmentOptions.Center, ratio);
                else
                {
                    SetRect(captionRect, x, y, width, height, ratio);
                    caption = captionRect.GetComponent<TMP_Text>();
                }
                if (!caption.enableAutoSizing) caption.enableAutoSizing = true;
                if (caption.color != _INK) caption.color = _INK;
                if (caption.alignment != TextAlignmentOptions.Center) caption.alignment = TextAlignmentOptions.Center;
                if (caption.enableWordWrapping) caption.enableWordWrapping = false;
                if (caption.fontSizeMin != 16 / ratio) caption.fontSizeMin = 16 / ratio;
                if (caption.fontSizeMax != 22 / ratio) caption.fontSizeMax = 22 / ratio;
                if (caption.fontStyle != FontStyles.Bold) caption.fontStyle = FontStyles.Bold;
                string text = CLocale.Get("ui.art.whip_action", "휘핑");
                if (caption.text != text) caption.text = text;
                if (caption.maxVisibleCharacters != int.MaxValue) caption.maxVisibleCharacters = int.MaxValue;
            }
            else HideText(root, "Whipped Cream Label");
        }

        if (_drawerButton == null || !_drawerButton.isActiveAndEnabled)
            return;

        var drawerTab = _drawerButton.rectTransform;
        bool opened = _drawer != null && _drawer.isActiveAndEnabled;
        _drawerProgress = Mathf.MoveTowards(_drawerProgress, opened ? 1 : 0, Time.unscaledDeltaTime * 8);
        float move = 285 * (1 - Mathf.SmoothStep(0, 1, _drawerProgress));

        if (!opened)
        {
            _drawerLanguage = null;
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
        bool refresh = _drawerLanguage != CLocale.Language;

        if (refresh)
        {
            _drawerLanguage = CLocale.Language;
            HideText(panel, "Title/Label");
            LayoutDecoration(panel, "Equipment", "DrawerTop", 0, 56f - drawerHeight * 0.5f, 246, 62);
        }

        for (int i = 0; i < _machineCards.Length; i++)
        {
            SMachineCard view = _machineCards[i];
            RectTransform card = view.Panel;

            if (card == null) continue;

            if (!refresh && view.Count != null && view.Artwork != null)
            {
                string stock = view.Count.isActiveAndEnabled ? view.Count.text : null;

                if (stock == view.Stock && view.Icon == view.Artwork.texture) continue;
            }

            float cardCenter = firstCardCenter + i / columns * rowStride;
            SetRect(card, -52.5f + i % columns * 105, cardCenter - drawerHeight * 0.5f, 105, cardHeight);
            SetBackground(card, "MachineBase");
            var art = LayoutChild(card, "Artwork", -0.5f, -10.5f, 65, 60);

            if (art != null && art.TryGetComponent(out view.Artwork))
            {
                FitThumbnail(art, 65, 60);
                view.Icon = view.Artwork.texture;
            }

            var badge = LayoutChild(card, "Machine Stock Badge", 30.5f, -32, 38, 23);
            view.Stock = null;

            if (badge != null)
            {
                view.Count = LayoutLabel(badge, "Count", 0, 0, 34, 19, 14, _MILK);

                if (view.Count != null && view.Count.isActiveAndEnabled) view.Stock = view.Count.text;
            }

            bool stocked = view.Stock != null && view.Stock != "×0";

            if (view.Stock != null) SetBackground(badge, stocked ? "PriceLit" : "PriceBase");

            LayoutLabel(card, "Label", 0, 29.5f, 94, 21, 14.5f, stocked ? _INK : _HINT);
            _machineCards[i] = view;
        }
    }

    private static bool TryGetGuestColor(string name, out Color color)
    {
        if (_guestColors.Count == 0)
        {
            foreach (var profile in Resources.LoadAll<CCustomerSO>("SODatas/CustomerSO"))
            {
                _guestColors[profile.CustomerName] = profile.MainColor;
                _guestColors[profile.KoreanName] = profile.MainColor;
            }
        }

        return _guestColors.TryGetValue(name, out color);
    }

    private static void LayoutOrder(Image image)
    {
        var panel = image.rectTransform;
        bool flipped = panel.localScale.x < 0;
        ApplySprite(image, flipped ? "TicketLeft" : "Ticket", false);
        var text = panel.Find("Customer Name");

        if (text == null)
            return;

        float direction = flipped ? -1 : 1;
        // The order manager varies the card width with the guest's screen position.
        // Anchor the text and badge to the visual left edge, not to a fixed center offset.
        const float leftPadding = 16f;
        const float rightPadding = 25f;
        float width = panel.rect.width;
        float badgeWidth = Mathf.Clamp(width - leftPadding - rightPadding, 1f, 90f);
        float badgeX = (-width * .5f + leftPadding + badgeWidth * .5f) * direction;
        var label = LayoutLabel(panel, "Customer Name", badgeX, -27, Mathf.Max(1f, badgeWidth - 9f),
            23, 17, _INK, scaleX: direction);
        var tag = LayoutDecoration(panel, "Badge", "Tag", badgeX, -27, badgeWidth, 28, true);
        tag.color = TryGetGuestColor(label.text, out var color) ? color : new Color32(249, 190, 108, 255);
        float bodyWidth = Mathf.Clamp(width - leftPadding - rightPadding, 1f, 253f);
        float bodyX = (-width * .5f + leftPadding + bodyWidth * .5f) * direction;
        LayoutLabel(panel, "Order Body", bodyX, 17, bodyWidth, 52, 18, _COFFEE,
            TextAlignmentOptions.Left, direction);
    }

    private static void LayoutDrinkSlot(Image image)
    {
        var panel = image.rectTransform;
        var label = panel.Find("Label").GetComponent<TMP_Text>();
        bool empty = IsLocaleText(label.text, "빈자리");
        var manager = CGameManager.Instance;
        bool tutorial = manager != null && (manager.TutorialCheck(1, isDay: true)
            || manager.TutorialCheck(2, isDay: true) || manager.TutorialCheck(3, isDay: true));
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
