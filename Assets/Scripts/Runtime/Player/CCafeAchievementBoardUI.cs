using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

internal sealed class CCafeAchievementBoardUI
{
    private const float Width = 928f, Height = 613f;
    private static readonly Color Ink = new Color32(84, 52, 33, 255);
    private static readonly Color Muted = new Color32(138, 106, 79, 255);
    private static readonly Color Rust = new Color32(173, 88, 59, 255);
    private static readonly Color Locked = new Color32(187, 168, 143, 255);
    private static readonly string[] Tabs = { "제조", "영업", "추억", "도전" };
    private static readonly string[] RewardIds =
    {
        CCafeFurnitureRules.GoldenCupId, CCafeFurnitureRules.HonorSignId, CCafeFurnitureRules.FriendPhotoId,
        CCafeFurnitureRules.ChallengeTrophyId
    };
    private static readonly string[,] Titles =
    {
        { "깔끔한 한 잔", "물길의 달인", "돌고 돌아 퐁당!", "구름 한 스푼", "메뉴 탐험가", "레시피 마스터" },
        { "첫 주문", "바쁜 하루", "신나는 영업", "쉰 잔의 정성", "두둑한 금고", "열 번째 마감" },
        { "반가운 인사", "나만의 카페", "우리 이제 단골", "취향을 기억해", "잔물결 앙상블", "모두의 단골 카페" }
    };
    private static readonly string[,] Conditions =
    {
        { "최소 반사로 제조 1회", "최소 반사로 제조 20회", "3회 이상 반사로 제조", "휘핑 음료 10잔 제조", "서로 다른 음료 10종 제조", "서로 다른 음료 27종 제조" },
        { "첫 음료 서빙", "하루에 음료 10잔 서빙", "피버타임 최초 발동", "누적 음료 50잔 서빙", "누적 매출 1,000 G", "10일차 영업 완료" },
        { "특별 친구와 첫 대화", "첫 가구 설치", "첫 친구 호감도 최대", "특별 친구 8명에게 선호 음료 서빙", "악기 4종 해금 및 활성화", "특별 친구 8명 호감도 최대" }
    };
    private sealed class Stamp
    {
        public Image Surface;
        public RawImage Icon;
        public TMP_Text Title, Condition, Progress;
        public RectTransform Bar;
        public Image Track;
    }
    private static CCafeAchievementBoardUI _openBoard;
    private readonly TMP_FontAsset _font;
    private readonly Action _close;
    private readonly RectTransform _overlay, _panel;
    private readonly Sprite _card, _button;
    private readonly Texture2D _atlas;
    private readonly Image[] _tabImages = new Image[Tabs.Length];
    private readonly Button[] _tabButtons = new Button[Tabs.Length];
    private readonly Stamp[] _stamps = new Stamp[CAchievementStore.StampsPerCategory];
    private readonly TMP_Text _count, _rewardTitle, _rewardStatus;
    private readonly RawImage _rewardImage;
    private int _selected, _revision = -1;
    private Vector2 _layoutSize;
    private float? _previousTimeScale;
    public bool IsOpen => _overlay != null && _overlay.gameObject.activeSelf;
    public static bool BlocksGameplayInput => _openBoard?.IsOpen == true;

    public CCafeAchievementBoardUI(RectTransform parent, TMP_FontAsset font, Action close)
    {
        _font = font; _close = close;
        _card = Resources.Load<Sprite>("Images/CafeUI/Card");
        _button = Resources.Load<Sprite>("Images/CafeUI/Button");
        _atlas = Resources.Load<Texture2D>("Images/AchievementBoard/StampAtlas");
        _overlay = Rect("Achievement Board Overlay", parent, 0, 0, 0, 0);
        _overlay.anchorMin = Vector2.zero; _overlay.anchorMax = Vector2.one;
        _overlay.offsetMin = _overlay.offsetMax = Vector2.zero;
        Surface(_overlay, null, new Color32(41, 28, 23, 140), true);
        _panel = Rect("Achievement Board Panel", _overlay, 0, 0, Width, Height);
        _panel.anchorMin = _panel.anchorMax = _panel.pivot = Vector2.one * .5f;
        _panel.anchoredPosition = Vector2.zero;
        Surface(_panel, Resources.Load<Sprite>("Images/CafeUI/SheetRead"), Color.white);
        Label(_panel, CLocale.Get("ui.achievementboard.caf_stamp_board", "카페 도장판"), 220, 48, 488, 46, 39);
        MakeButton(_panel, "Achievement Close", 839, 51, 47, 43, "×", _close, 30, out _);
        for (int i = 0; i < Tabs.Length; i++)
        {
            int index = i;
            _tabButtons[i] = MakeButton(_panel, "Achievement Tab " + i, 61 + i * 148, 108, 137, 43,
                CLocale.Translate(Tabs[i]), () => SelectTab(index), 26, out _tabImages[i]);
        }
        _count = Label(_panel, "", 654, 110, 197, 39, 24, Muted);
        Surface(Rect("Stamp Divider", _panel, 61, 159, 806, 2), null, new Color32(213, 179, 143, 255));
        for (int i = 0; i < _stamps.Length; i++)
        {
            float x = 61 + i % 3 * 272;
            float y = 170 + i / 3 * 173;
            RectTransform card = Rect("Achievement Card " + i, _panel, x, y, 260, 163);
            Image surface = Surface(card, _card, Color.white);
            var icon = Rect("Stamp Artwork", card, 93, 5, 74, 74).gameObject.AddComponent<RawImage>();
            icon.texture = _atlas; icon.raycastTarget = false;
            TMP_Text title = Label(card, "", 5, 79, 250, 31, 25);
            TMP_Text condition = Label(card, "", 7, 109, 246, 23, 18, Muted);
            Image track = Surface(Rect("Progress Track", card, 15, 139, 123, 8), null,
                new Color32(232, 215, 190, 255));
            RectTransform bar = Rect("Progress Fill", track.rectTransform, 0, 0, 0, 8);
            Surface(bar, null, new Color32(191, 143, 94, 255));
            _stamps[i] = new Stamp { Surface = surface, Icon = icon, Title = title, Condition = condition,
                Track = track, Bar = bar, Progress = Label(card, "", 139, 131, 111, 23, 17, Muted) };
        }
        RectTransform reward = Rect("Achievement Series Reward", _panel, 61, 521, 806, 65);
        Surface(reward, _card, new Color32(255, 244, 217, 255));
        _rewardImage = Rect("Reward Model", reward, 16, 3, 59, 59).gameObject.AddComponent<RawImage>();
        _rewardImage.raycastTarget = false;
        _rewardTitle = Label(reward, "", 82, 9, 370, 47, 25, Ink, TextAlignmentOptions.MidlineLeft);
        _rewardStatus = Label(reward, "", 456, 8, 332, 49, 22, Muted, TextAlignmentOptions.MidlineRight);
        _overlay.gameObject.SetActive(false);
    }

    public void Open(bool pauseBusiness)
    {
        if (IsOpen || BlocksGameplayInput || CGameManager.Instance?.IsAchievementBoardUnlocked != true) return;
        _openBoard = this;
        _overlay.SetAsLastSibling();
        UnityEngine.EventSystems.EventSystem.current?.SetSelectedGameObject(null);
        _overlay.gameObject.SetActive(true);
        _layoutSize = Vector2.zero; _revision = -1;
        RefreshLayout(); Refresh();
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
        if (_openBoard == this) _openBoard = null;
        if (_overlay != null) _overlay.gameObject.SetActive(false);
    }

    public void RefreshLayout()
    {
        if (!IsOpen) return;
        Vector2 available = _overlay.rect.size;
        if (available != _layoutSize && available.x >= 40f && available.y >= 40f)
        {
            _layoutSize = available;
            _panel.localScale = Vector3.one * Mathf.Min(available.x / 1280f, available.y / 720f);
        }
        Refresh();
    }

    internal void InvalidateLocale() => _revision = -1;

    private void SelectTab(int category)
    {
        _selected = category; _revision = -1;
        Refresh();
    }

    private void Refresh()
    {
        CGameManager manager = CGameManager.Instance;
        CAchievementStore store = manager?.Achievements;
        if (store == null || store.Revision == _revision) return;
        _revision = store.Revision;
        for (int i = 0; i < Tabs.Length; i++)
        {
            _tabImages[i].color = i == _selected ? new Color32(248, 208, 143, 255) : Color.white;
            _tabButtons[i].interactable = i != _selected;
        }
        bool challenge = _selected == Tabs.Length - 1;
        var stages = challenge ? manager.TrickCafe?.Stages : null;
        int completed = 0;
        for (int i = 0; i < _stamps.Length; i++)
        {
            Stamp stamp = _stamps[i];
            CTrickCafeStageView stage = stages != null && i < stages.Count ? stages[i] : null;
            bool done = challenge ? stage?.IsCleared == true : store.IsComplete(_selected, i);
            if (done) completed++;
            int target = challenge ? 1 : CAchievementStore.GetTarget(_selected, i);
            long count = challenge ? (done ? 1 : 0) : Math.Min(target, store.Progress(_selected, i));
            stamp.Title.text = challenge ? stage?.Name ?? "" : CLocale.Translate(Titles[_selected, i]);
            stamp.Condition.text = challenge ? CLocale.Get("ui.achievementboard.stage_clear", "스테이지 클리어") : CLocale.Translate(Conditions[_selected, i]);
            bool english = CLocale.Language == "en";
            stamp.Title.fontSizeMin = english ? 11f : 25f * .65f;
            stamp.Title.fontSizeMax = english ? 21f : 25f;
            stamp.Condition.fontSizeMin = english ? 10f : 18f * .65f;
            stamp.Condition.fontSizeMax = english ? 15f : 18f;
            if (challenge)
            {
                Sprite icon = stage?.Icon;
                stamp.Icon.texture = icon != null ? icon.texture : null;
                if (icon != null)
                {
                    Rect rect = icon.rect;
                    Texture2D texture = icon.texture;
                    stamp.Icon.uvRect = new Rect(rect.x / texture.width, rect.y / texture.height,
                        rect.width / texture.width, rect.height / texture.height);
                }
                stamp.Icon.color = done ? Color.white : new Color(0.6f, 0.53f, 0.46f, 0.45f);
            }
            else
            {
                stamp.Icon.texture = _atlas;
                stamp.Icon.uvRect = new Rect(i / 6f, (2 - _selected) / 3f, 1f / 6f, 1f / 3f);
                stamp.Icon.color = done ? Rust : Locked;
            }
            stamp.Icon.enabled = stamp.Icon.texture != null;
            stamp.Icon.rectTransform.localEulerAngles = new Vector3(0, 0, done ? (i % 2 == 0 ? -5 : 4) : 0);
            stamp.Surface.color = done ? new Color32(255, 239, 214, 255) : Color.white;
            stamp.Track.gameObject.SetActive(!done);
            stamp.Bar.sizeDelta = new Vector2((float)count / target * 123f, 8);
            stamp.Progress.text = done ? CLocale.Get("ui.achievementboard.complete", "달성") : $"{count:N0} / {target:N0}";
            stamp.Progress.color = done ? Rust : Muted;
            RectTransform label = (RectTransform)stamp.Progress.transform;
            label.anchoredPosition = done ? new Vector2(0, -131) : new Vector2(139, -131);
            label.sizeDelta = new Vector2(done ? 260 : 111, 23);
        }
        _count.text = string.Format(CLocale.Get("ui.achievementboard.stamps_0_6", "모은 도장 {0} / 6"), completed);
        CCafeFurnitureItem reward = CCafeFurnitureRules.Find(RewardIds[_selected]);
        _rewardTitle.text = CLocale.Get("ui.achievementboard.completion_reward", "완료 보상  ·  ") + reward.DisplayName;
        _rewardImage.texture = Resources.Load<Texture2D>("Furniture/Thumbnails/" + reward.Asset);
        _rewardImage.enabled = _rewardImage.texture != null;
        bool owned = manager.FindFurniture(reward.Id) != null;
        _rewardStatus.text = owned ? CLocale.Get("ui.achievementboard.delivered_to_storage", "보관함에 지급 완료") : CLocale.Get("ui.achievementboard.collect_all_6_stamps_to_earn", "도장 6개 모으면 지급");
        _rewardTitle.fontSizeMax = CLocale.Language == "en" ? 21f : 25f;
        _rewardStatus.fontSizeMax = CLocale.Language == "en" ? 19f : 22f;
        _rewardStatus.color = owned ? new Color32(48, 123, 89, 255) : Muted;
    }

    private Button MakeButton(RectTransform parent, string name, float x, float y, float w, float h,
        string title, Action action, float size, out Image image)
    {
        RectTransform rect = Rect(name, parent, x, y, w, h);
        image = Surface(rect, _button, Color.white, true);
        Button button = rect.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        button.navigation = new Navigation { mode = Navigation.Mode.None };
        ColorBlock colors = button.colors; colors.disabledColor = Color.white; button.colors = colors;
        button.onClick.AddListener(() =>
        {
            if (name != "Achievement Close") CSoundManager.Instance?.PlaySE(EEffectSound.UIClick);
            action?.Invoke();
        });
        Label(rect, title, 1, 0, w - 2, h, size);
        return button;
    }

    private TMP_Text Label(RectTransform parent, string text, float x, float y, float w, float h,
        float size, Color? color = null, TextAlignmentOptions alignment = TextAlignmentOptions.Center)
    {
        var label = Rect("Achievement Text", parent, x, y, w, h).gameObject.AddComponent<TextMeshProUGUI>();
        label.font = _font; label.text = text; label.color = color ?? Ink;
        label.fontSize = size; label.enableAutoSizing = true; label.fontSizeMin = size * .65f;
        label.fontSizeMax = size; label.enableWordWrapping = false; label.alignment = alignment;
        label.raycastTarget = false;
        return label;
    }

    private static Image Surface(RectTransform rect, Sprite sprite, Color color, bool raycast = false)
    {
        var image = rect.gameObject.AddComponent<Image>(); image.sprite = sprite;
        image.color = color; image.raycastTarget = raycast; image.type = Image.Type.Simple;
        return image;
    }

    private static RectTransform Rect(string name, Transform parent, float x, float y, float w, float h)
    {
        var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0, 1);
        rect.anchoredPosition = new Vector2(x, -y); rect.sizeDelta = new Vector2(w, h);
        return rect;
    }
}
