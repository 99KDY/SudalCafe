using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

internal sealed class CCafeFriendNotebookUI
{
    private const float Width = 928f;
    private const float Height = 613f;
    private const int DrinkSlots = 5;
    private static readonly int[] FriendOrder = { 52, 51, 56, 57, 55, 58, 53, 54 };
    private static readonly Color Ink = new Color32(84, 52, 33, 255);
    private static readonly Color Muted = new Color32(137, 100, 72, 255);
    private static readonly Color Cream = new Color32(255, 248, 230, 255);
    private static CCafeFriendNotebookUI _openNotebook;

    private readonly TMP_FontAsset _font;
    private readonly Action _close;
    private readonly RectTransform _overlay, _panel, _list, _detail;
    private readonly CCustomerSO[] _friends;
    private readonly Dictionary<int, Texture2D> _portraits = new Dictionary<int, Texture2D>();
    private readonly Sprite _card, _button;
    private readonly Texture2D _heartFull, _heartEmpty;
    private readonly RawImage _portrait;
    private readonly TMP_Text _portraitMissing, _name, _species, _affinity, _furnitureName, _pageNumber;
    private readonly RawImage[] _hearts = new RawImage[5];
    private readonly RawImage _furniture;
    private readonly Button _previous, _next, _back;
    private readonly DrinkCard[] _drinks = new DrinkCard[DrinkSlots];
    private int _selected;
    private Vector2 _layoutSize;
    private float? _previousTimeScale;

    private sealed class DrinkCard
    {
        public Image Icon;
        public TMP_Text Name, Count, Unknown;
    }

    public bool IsOpen => _overlay != null && _overlay.gameObject.activeSelf;
    public static bool BlocksGameplayInput => _openNotebook?.IsOpen == true;

    public CCafeFriendNotebookUI(RectTransform parent, TMP_FontAsset font, Action close)
    {
        _font = font;
        _close = close;
        _card = Resources.Load<Sprite>("Images/CafeUI/Card");
        _button = Resources.Load<Sprite>("Images/CafeUI/Button");
        _heartFull = Resources.Load<Texture2D>("Images/FriendNotebook/HeartFull");
        _heartEmpty = Resources.Load<Texture2D>("Images/FriendNotebook/HeartEmpty");
        var friends = new List<CCustomerSO>();
        foreach (CCustomerSO friend in Resources.LoadAll<CCustomerSO>("SODatas/CustomerSO"))
            if (friend.IsSpecialCustomer && friend.CustomerID > 0) friends.Add(friend);
        friends.Sort((a, b) => SortKey(a.CustomerID).CompareTo(SortKey(b.CustomerID)));
        _friends = friends.ToArray();
        foreach (CCustomerSO friend in _friends)
            _portraits[friend.CustomerID] = Resources.Load<Texture2D>("Images/FriendNotebook/" + friend.CustomerID);

        _overlay = Rect("Friend Notebook Overlay", parent, 0, 0, 0, 0);
        _overlay.anchorMin = Vector2.zero;
        _overlay.anchorMax = Vector2.one;
        _overlay.offsetMin = _overlay.offsetMax = Vector2.zero;
        Surface(_overlay, null, new Color32(41, 28, 23, 140), true);
        _panel = Rect("Friend Notebook Panel", _overlay, 0, 0, Width, Height);
        _panel.anchorMin = _panel.anchorMax = _panel.pivot = new Vector2(.5f, .5f);
        _panel.anchoredPosition = Vector2.zero;
        Surface(_panel, Resources.Load<Sprite>("Images/CafeUI/SheetRead"), Color.white);
        Label(_panel, CLocale.Get("ui.friendnotebook.friend_notebook", "친구 노트"), 220, 52, 488, 44, 39);
        MakeButton(_panel, "Notebook Close", 839, 51, 47, 43, "×", () => _close?.Invoke(), 30);
        _back = MakeButton(_panel, "Notebook Back", 50, 51, 94, 43, CLocale.Get("ui.friendnotebook.list", "‹ 목록"), ShowList, 24);

        _list = Rect("Notebook Friend Selection", _panel, 0, 0, Width, Height);
        for (int i = 0; i < _friends.Length && i < 8; i++)
        {
            CCustomerSO friend = _friends[i];
            int index = i;
            float x = 61 + i % 4 * 205;
            float y = 124 + i / 4 * 219;
            var button = MakeButton(_list, "Notebook Friend " + friend.CustomerID, x, y, 190, 202, null,
                () => ShowFriend(index));
            var box = (RectTransform)button.transform;
            Surface(Rect("Notebook Portrait Surface", box, 8, 8, 174, 145), null, new Color32(235, 204, 171, 255));
            RawImage portrait = Picture(box, 8, 8, 174, 145, _portraits[friend.CustomerID],
                new Rect(85f / 800f, 1f - 588f / 1000f, 630f / 800f, 526f / 1000f));
            if (portrait.texture == null) Label(box, "?", 8, 22, 174, 112, 54, Muted);
            Surface(Rect("Notebook Name Strip", box, 8, 160, 174, 34), null, friend.MainColor);
            Label(box, friend.CustomerName, 8, 161, 174, 32, 25);
        }

        _detail = Rect("Notebook Friend Details", _panel, 0, 0, Width, Height);
        var photo = Rect("Notebook Portrait Frame", _detail, 80, 124, 254, 331);
        Surface(photo, _card, Color.white);
        Surface(Rect("Notebook Photo Background", photo, 10, 10, 234, 277), null, new Color32(235, 204, 171, 255));
        _portrait = Picture(photo, 10, 10, 234, 277, null,
            new Rect(110f / 800f, 1f - 802f / 1000f, 580f / 800f, 710f / 1000f));
        _portraitMissing = Label(photo, "?", 10, 60, 234, 160, 70, Muted);
        var tape = Rect("Notebook Photo Tape", _detail, 167, 114, 77, 24);
        tape.localEulerAngles = new Vector3(0f, 0f, 7f);
        Surface(tape, null, new Color32(243, 206, 157, 220));
        _name = Label(photo, "", 8, 286, 238, 40, 32);
        _species = Label(_detail, "", 80, 465, 254, 35, 22, Muted);
        Surface(Rect("Notebook Divider", _detail, 359, 132, 1.5f, 394), null, new Color32(205, 167, 129, 255));
        Label(_detail, CLocale.Get("ui.friendnotebook.favorite_drinks", "좋아하는 음료"), 398, 126, 454, 35, 28, Ink, TextAlignmentOptions.MidlineLeft);
        Surface(Rect("Notebook Drink Rule", _detail, 396, 163, 452, 1.5f), null, new Color32(213, 179, 143, 255));

        for (int i = 0; i < DrinkSlots; i++)
        {
            var box = Rect("Notebook Drink " + i, _detail, 390 + i * 94, 179, 86, 149);
            Surface(box, _card, Color.white);
            Surface(Rect("Notebook Drink Backing", box, 5, 5, 76, 77), null, new Color32(248, 234, 212, 255));
            var icon = Rect("Notebook Drink Icon", box, 8, 9, 70, 70).gameObject.AddComponent<Image>();
            icon.preserveAspect = true;
            icon.raycastTarget = false;
            _drinks[i] = new DrinkCard
            {
                Icon = icon,
                Name = Label(box, "", 3, 85, 80, 24, 19),
                Count = Label(box, "", 3, 114, 80, 29, 21, Muted),
                Unknown = Label(box, "?", 5, 14, 76, 64, 43, Muted)
            };
        }

        Label(_detail, CLocale.Get("ui.friendnotebook.affinity", "호감도"), 398, 342, 226, 30, 24, Ink, TextAlignmentOptions.MidlineLeft);
        Label(_detail, CLocale.Get("ui.friendnotebook.favorite_furniture", "좋아하는 가구"), 638, 342, 218, 30, 24, Ink, TextAlignmentOptions.MidlineLeft);
        var affection = Rect("Notebook Affection Card", _detail, 390, 379, 227, 137);
        var furniture = Rect("Notebook Furniture Card", _detail, 630, 379, 227, 137);
        Surface(affection, _card, Color.white);
        Surface(furniture, _card, Color.white);
        for (int i = 0; i < _hearts.Length; i++)
            _hearts[i] = Picture(affection, 10 + i * 43, 28, 34, 34, _heartEmpty, new Rect(0, 0, 1, 1));
        _affinity = Label(affection, "", 8, 72, 211, 42, 24, Muted);
        _furniture = Picture(furniture, 12, 10, 112, 117, null, new Rect(0, 0, 1, 1));
        _furnitureName = Label(furniture, "", 120, 11, 101, 116, 25);
        _furnitureName.enableWordWrapping = true;
        _furnitureName.fontSizeMin = 12f;
        Surface(Rect("Notebook Page Divider", _detail, 390, 534, 467, 1.5f), null, new Color32(205, 167, 129, 255));
        _previous = MakeButton(_detail, "Notebook Previous", 513, 544, 39, 32, "‹", () => ShowFriend(_selected - 1), 26);
        _pageNumber = Label(_detail, "", 567, 544, 112, 32, 22, Muted);
        _next = MakeButton(_detail, "Notebook Next", 694, 544, 39, 32, "›", () => ShowFriend(_selected + 1), 26);
        _overlay.gameObject.SetActive(false);
        _detail.gameObject.SetActive(false);
        _back.gameObject.SetActive(false);
    }

    private static int SortKey(int id)
    {
        int order = Array.IndexOf(FriendOrder, id);
        return order >= 0 ? order : 1000 + id;
    }

    public void Open(bool pauseBusiness)
    {
        if (IsOpen || BlocksGameplayInput || CGameManager.Instance?.IsFriendNotebookUnlocked != true) return;
        _openNotebook = this;
        _overlay.SetAsLastSibling();
        UnityEngine.EventSystems.EventSystem.current?.SetSelectedGameObject(null);
        _overlay.gameObject.SetActive(true);
        _layoutSize = Vector2.zero;
        RefreshLayout();
        ShowList();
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
        if (_openNotebook == this) _openNotebook = null;
        if (_overlay != null) _overlay.gameObject.SetActive(false);
    }

    public void GoBack()
    {
        if (!IsOpen) return;
        if (_detail.gameObject.activeSelf) ShowList();
        else _close?.Invoke();
    }

    public void RefreshLayout()
    {
        if (!IsOpen) return;
        Vector2 available = _overlay.rect.size;
        if (available == _layoutSize || available.x < 40f || available.y < 40f) return;
        _layoutSize = available;
        float scale = Mathf.Min(available.x / 1280f, available.y / 720f);
        _panel.localScale = Vector3.one * scale;
    }

    internal void RefreshLocale()
    {
        if (IsOpen && _detail.gameObject.activeSelf) ShowFriend(_selected);
    }

    private void ShowList()
    {
        _list.gameObject.SetActive(true);
        _detail.gameObject.SetActive(false);
        _back.gameObject.SetActive(false);
        UnityEngine.EventSystems.EventSystem.current?.SetSelectedGameObject(null);
    }

    private void ShowFriend(int index)
    {
        if (index < 0 || index >= _friends.Length) return;
        _selected = index;
        CCustomerSO friend = _friends[index];
        _list.gameObject.SetActive(false);
        _detail.gameObject.SetActive(true);
        _back.gameObject.SetActive(true);

        _name.text = friend.CustomerName;
        _species.text = friend.Species ?? "";
        _portrait.texture = _portraits[friend.CustomerID];
        _portrait.enabled = _portrait.texture != null;
        _portraitMissing.gameObject.SetActive(!_portrait.enabled);
        int slot = 0;
        var seen = new HashSet<int>();
        foreach (CustomerDialogueData order in friend.Orders)
        {
            CDrinkSO drink = order?.CustomerOrder;
            if (drink == null || !seen.Add(drink.Id)) continue;
            if (slot >= DrinkSlots) break;
            SetDrink(_drinks[slot++], friend.CustomerID, drink);
        }
        while (slot < DrinkSlots) SetDrink(_drinks[slot++], friend.CustomerID, null);

        double affinity = CCustomerProgressStore.GetAffinity(friend.CustomerID);
        float ratio = friend.RequiredAffinity <= 0 ? 1f : Mathf.Clamp01((float)(affinity / friend.RequiredAffinity));
        int filled = Mathf.FloorToInt(ratio * _hearts.Length);
        for (int i = 0; i < _hearts.Length; i++)
            _hearts[i].texture = i < filled ? _heartFull : _heartEmpty;
        _affinity.text = ratio >= 1f ? CLocale.Get("ui.friendnotebook.very_close", "아주 친해요") : ratio > 0f ? CLocale.Get("ui.friendnotebook.getting_closer", "친해지는 중") : CLocale.Get("ui.friendnotebook.still_strangers", "아직 낯설어요");

        CCafeFurnitureItem item = CCafeFurnitureRules.Find(friend.PreferredFurnitureId);
        _furniture.texture = item == null ? null : Resources.Load<Texture2D>("Furniture/Thumbnails/" + item.Asset);
        _furniture.enabled = _furniture.texture != null;
        _furnitureName.text = item?.DisplayName ?? CLocale.Get("ui.friendnotebook.unrecorded", "미기록");
        _pageNumber.text = (index + 1) + " / " + _friends.Length;
        _previous.interactable = index > 0;
        _next.interactable = index + 1 < _friends.Length;
        UnityEngine.EventSystems.EventSystem.current?.SetSelectedGameObject(null);
    }

    private static void SetDrink(DrinkCard card, int friendId, CDrinkSO drink)
    {
        card.Icon.sprite = drink?.Icon;
        card.Icon.enabled = card.Icon.sprite != null;
        card.Unknown.gameObject.SetActive(drink == null);
        card.Name.text = drink?.DisplayName ?? CLocale.Get("ui.friendnotebook.unrecorded", "미기록");
        card.Name.color = drink == null ? Muted : Ink;
        // English drink names need two lines in the same five-card layout.
        bool english = CLocale.Language == "en";
        card.Name.enableWordWrapping = english;
        card.Name.fontSizeMin = english ? 8f : 19f * .65f;
        card.Name.fontSizeMax = english ? 15f : 19f;
        card.Count.fontSizeMin = english ? 10f : 21f * .65f;
        card.Count.fontSizeMax = english ? 17f : 21f;
        card.Count.text = drink == null ? "" : string.Format(CLocale.Get("ui.friendnotebook.0_served", "{0}회"), CCustomerProgressStore.GetServedCount(friendId, drink.Id));
    }

    private Button MakeButton(RectTransform parent, string name, float x, float y, float width, float height,
        string caption, Action action, float labelSize = 24)
    {
        RectTransform rect = Rect(name, parent, x, y, width, height);
        Image surface = Surface(rect, caption == null ? _card : _button, Color.white, true);
        Button button = rect.gameObject.AddComponent<Button>();
        button.targetGraphic = surface;
        button.navigation = new Navigation { mode = Navigation.Mode.None };
        button.onClick.AddListener(() =>
        {
            if (!name.Equals("Notebook Close")) CSoundManager.Instance?.PlaySE(EEffectSound.UIClick);
            action?.Invoke();
        });
        if (caption != null) Label(rect, caption, 1, 0, width - 2, height, labelSize);
        return button;
    }

    private TMP_Text Label(RectTransform parent, string text, float x, float y, float width, float height,
        float size, Color? color = null, TextAlignmentOptions alignment = TextAlignmentOptions.Center)
    {
        var label = Rect("Notebook Text", parent, x, y, width, height).gameObject.AddComponent<TextMeshProUGUI>();
        label.font = _font;
        label.text = text;
        label.color = color ?? Ink;
        label.fontSize = size;
        label.enableAutoSizing = true;
        label.fontSizeMin = size * .65f;
        label.fontSizeMax = size;
        label.enableWordWrapping = false;
        label.alignment = alignment;
        label.raycastTarget = false;
        return label;
    }

    private static RawImage Picture(RectTransform parent, float x, float y, float width, float height, Texture texture, Rect uv)
    {
        RawImage image = Rect("Notebook Picture", parent, x, y, width, height).gameObject.AddComponent<RawImage>();
        image.texture = texture;
        image.uvRect = uv;
        image.raycastTarget = false;
        image.enabled = texture != null;
        return image;
    }

    private static Image Surface(RectTransform rect, Sprite sprite, Color color, bool raycast = false)
    {
        Image image = rect.gameObject.AddComponent<Image>();
        image.sprite = sprite;
        image.color = color;
        image.raycastTarget = raycast;
        image.type = Image.Type.Simple;
        return image;
    }

    private static RectTransform Rect(string name, Transform parent, float x, float y, float width, float height)
    {
        RectTransform rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0, 1);
        rect.anchoredPosition = new Vector2(x, -y);
        rect.sizeDelta = new Vector2(width, height);
        return rect;
    }
}
