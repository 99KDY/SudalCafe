using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class CCafeOpeningTutorialUI
{
    private const float Height = 110f;
    private const float StoryScale = 1.5f;
    private readonly DialogueLines _lines;

    [System.Serializable]
    private sealed class DialogueLines
    {
        public string openingNight;
        public string waterUnlocked;
        public string placeWater;
        public string checkMachines;
        public string waterReady;
        public string firstPool;
        public string prepareEspresso;
        public string firstEspresso;
        public string firstAmericano;
        public string latteWaterBounce;
        public string americanoMilkBounce;
        public string milkUnlocked;
        public string placeMilk;
        public string placeMilkFree;
        public string milkReady;
        public string checkLatteMachines;
        public string whipReady;
        public string checkWhipCoffee;
        public string firstConPanna;
        public string moveCupStart;
    }
    private static readonly Color Ink = new Color32(77, 46, 30, 255);
    private readonly RectTransform _parent;
    private readonly System.Action _onFurnitureUnlocked;
    private readonly RectTransform _panel;
    private readonly TextMeshProUGUI _body;
    private bool _hallDialogue;
    private const float UnlockWidth = 360f;
    private const float UnlockHeight = 296f;
    private RectTransform _unlockOverlay;
    private RectTransform _unlockPanel;
    private int _visibleUnlockDay;
    private RawImage _unlockIcon;
    private TextMeshProUGUI _unlockCategory;
    private TextMeshProUGUI _unlockTitle;
    private TextMeshProUGUI _unlockDescription;
    private int _shownStep = -1;
    private float _moveCupHintUntil = -1f;

    private int PendingUnlockDay
    {
        get
        {
            var manager = CGameManager.Instance;
            if (manager?.UsesStoryProgression != true || manager.BusinessState != EBusinessState.Closed)
                return 0;

            int day = manager.CurrentDay;
            return day > manager.AcknowledgedUnlockDay && CGameManager.IsTutorialUnlockNight(day) ? day : 0;
        }
    }

    public bool IsStoryUnlockPending => PendingUnlockDay > 0;
    public bool IsDialogueVisible => _panel.gameObject.activeInHierarchy;

    public CCafeOpeningTutorialUI(RectTransform parent, TMP_FontAsset font, System.Action onFurnitureUnlocked)
    {
        _parent = parent;
        _onFurnitureUnlocked = onFurnitureUnlocked;
        TextAsset dialogue = Resources.Load<TextAsset>("Dialogue/YeoulOpening");
        _lines = dialogue != null ? JsonUtility.FromJson<DialogueLines>(dialogue.text) ?? new DialogueLines() : new DialogueLines();
        var background = new GameObject("Opening Tutorial Dialogue", typeof(Image)).GetComponent<Image>();
        background.gameObject.layer = parent.gameObject.layer;
        background.sprite = Resources.Load<Sprite>("Images/Settings/Panel");
        background.color = background.sprite != null ? Color.white : new Color32(255, 239, 207, 255);
        background.type = background.sprite != null && background.sprite.border != Vector4.zero
            ? Image.Type.Sliced : Image.Type.Simple;
        background.pixelsPerUnitMultiplier = 3.6f;
        background.raycastTarget = false;

        _panel = background.rectTransform;
        _panel.SetParent(parent, false);
        _panel.anchorMin = _panel.anchorMax = new Vector2(0.5f, 0f);
        _panel.pivot = new Vector2(0.5f, 0f);
        _panel.anchoredPosition = new Vector2(0f, 14f);
        _body = MakeText("Dialogue", font, 24, new Vector2(20f, 10f), new Vector2(-20f, -10f));
        _body.enableWordWrapping = true;
        _body.alignment = TextAlignmentOptions.Center;
        _panel.gameObject.SetActive(false);
    }

    public void RefreshStoryUnlock(bool inHall, bool anotherModalOpen, TMP_FontAsset font)
    {
        bool show = inHall && !anotherModalOpen && IsStoryUnlockPending;
        if (!show)
        {
            if (_unlockOverlay != null) _unlockOverlay.gameObject.SetActive(false);
            return;
        }

        if (_unlockOverlay == null) CreateStoryUnlock(font);
        int day = PendingUnlockDay;
        if (_visibleUnlockDay != day) SetUnlockContent(day);
        float scale = Mathf.Clamp(Mathf.Min((_parent.rect.width - 32f) / UnlockWidth,
            (_parent.rect.height - 32f) / UnlockHeight), 0.15f, StoryScale);
        _unlockPanel.localScale = Vector3.one * scale;
        if (!_unlockOverlay.gameObject.activeSelf)
        {
            _unlockOverlay.SetAsLastSibling();
            _unlockOverlay.gameObject.SetActive(true);
        }
    }

    private void CreateStoryUnlock(TMP_FontAsset font)
    {
        var shade = new GameObject("Story Unlock Overlay", typeof(Image)).GetComponent<Image>();
        shade.gameObject.layer = _parent.gameObject.layer;
        _unlockOverlay = shade.rectTransform;
        _unlockOverlay.SetParent(_parent, false);
        _unlockOverlay.anchorMin = Vector2.zero;
        _unlockOverlay.anchorMax = Vector2.one;
        _unlockOverlay.offsetMin = _unlockOverlay.offsetMax = Vector2.zero;
        shade.color = new Color32(21, 16, 12, 148);

        Image panel = UnlockImage("Story Unlock Panel", _unlockOverlay, "Images/Settings/Panel",
            Vector2.zero, new Vector2(UnlockWidth, UnlockHeight), new Color32(255, 239, 207, 255));
        _unlockPanel = panel.rectTransform;
        _unlockCategory = UnlockLabel("Category", _unlockPanel, font, "", 18f, new Vector2(0f, 113f), new Vector2(260f, 28f));
        _unlockCategory.color = new Color32(70, 105, 96, 255);
        _unlockTitle = UnlockLabel("Title", _unlockPanel, font, "", 27f,
            new Vector2(0f, 78f), new Vector2(312f, 42f));
        _unlockIcon = new GameObject("Unlocked Machine Icon", typeof(RawImage)).GetComponent<RawImage>();
        _unlockIcon.gameObject.layer = _parent.gameObject.layer;
        _unlockIcon.rectTransform.SetParent(_unlockPanel, false);
        _unlockIcon.rectTransform.anchoredPosition = new Vector2(0f, 10f);
        _unlockIcon.raycastTarget = false;
        _unlockDescription = UnlockLabel("Description", _unlockPanel, font, "", 18f,
            new Vector2(0f, -49f), new Vector2(300f, 42f));

        Image buttonImage = UnlockImage("Confirm Story Unlock", _unlockPanel, "Images/Settings/ButtonBackground",
            new Vector2(0f, -104f), new Vector2(132f, 44f), new Color32(239, 192, 123, 255));
        buttonImage.raycastTarget = true;
        var button = buttonImage.gameObject.AddComponent<Button>();
        button.targetGraphic = buttonImage;
        button.navigation = new Navigation { mode = Navigation.Mode.None };
        UnlockLabel("Label", buttonImage.rectTransform, font, CLocale.Get("ui.openingtutorial.ok", "확인"), 23f, Vector2.zero, new Vector2(120f, 34f));
        button.onClick.AddListener(() =>
        {
            var manager = CGameManager.Instance;
            bool furnitureWasLocked = !manager.AreFurnitureUnlocked;
            manager.AcknowledgeUnlock(_visibleUnlockDay);
            if (CGameManager.UnlockFor(_visibleUnlockDay) == ECafeUnlock.Furniture
                && furnitureWasLocked && manager.AreFurnitureUnlocked)
                _onFurnitureUnlocked?.Invoke();
            _unlockOverlay.gameObject.SetActive(false);
            CSoundManager.Instance?.PlaySE(EEffectSound.UIClick);
        });
        _unlockOverlay.gameObject.SetActive(false);
    }

    private void SetUnlockContent(int day)
    {
        _visibleUnlockDay = day;
        var unlock = CGameManager.UnlockFor(day);
        _unlockCategory.text = unlock == ECafeUnlock.Furniture
            ? CLocale.Get("ui.openingtutorial.new_feature_unlocked", "새 기능 해금")
            : CLocale.Get("ui.openingtutorial.new_machine_unlocked", "새 기계 해금");
        string icon;
        switch (unlock)
        {
            case ECafeUnlock.Water:
                _unlockTitle.text = CLocale.Get("ui.openingtutorial.water_dispenser", "정수기");
                _unlockDescription.text = CLocale.Get("ui.openingtutorial.you_can_now_install_a_water_dispenser", "이제 가게에 정수기를 설치할 수 있어요.");
                icon = "Icon/WaterDispenser";
                break;
            case ECafeUnlock.Milk:
                _unlockTitle.text = CLocale.Get("ui.openingtutorial.milk_dispenser", "우유 기계");
                _unlockDescription.text = CLocale.Get("ui.openingtutorial.you_can_now_install_a_milk_dispenser", "이제 가게에 우유 기계를 설치할 수 있어요.");
                icon = "Icon/MilkMachine";
                break;
            case ECafeUnlock.Furniture:
                _unlockTitle.text = CLocale.Get("ui.openingtutorial.cafe_decoration", "카페 꾸미기");
                _unlockDescription.text = CLocale.Get("ui.openingtutorial.cafe_decoration_description", "가구 상점에서 가구를 구매하고\n가구 배치에서 카페를 꾸며 보세요.");
                icon = "Furniture/Thumbnails/Bookshelf";
                break;
            case ECafeUnlock.WhippedCream:
                _unlockTitle.text = CLocale.Get("ui.openingtutorial.whipped_cream", "휘핑 크림");
                _unlockDescription.text = CLocale.Get("ui.openingtutorial.drag_whipped_cream_onto_espresso_to_make_con_panna", "완성된 에스프레소에 휘핑을 끌어다 얹어 콘파냐를 만들 수 있어요.");
                icon = "Icon/WhippedCreamMachine";
                break;
            case ECafeUnlock.Shop:
                _unlockTitle.text = CLocale.Get("ui.openingtutorial.caf_upgrades", "가게 업그레이드");
                _unlockDescription.text = CLocale.Get("ui.openingtutorial.you_can_now_upgrade_your_caf_or_buy_additional_machines", "이제 가게를 업그레이드하거나 기계를 추가로 구매할 수 있어요.");
                icon = "Icon/MachineUpgrade";
                break;
            case ECafeUnlock.Chocolate:
                _unlockTitle.text = CLocale.Get("ui.openingtutorial.chocolate_dispenser", "초콜릿 투입기");
                _unlockDescription.text = CLocale.Get("ui.openingtutorial.make_chocolate_milk_with_the_chocolate_dispenser_or_top_coffee_w", "초콜릿 투입기로 초코라떼를 만들고, 우유와 초코를 넣은 커피에 휘핑을 얹어 카페 모카를 완성해요.");
                icon = "Icon/ChocolateMachine";
                break;
            case ECafeUnlock.MatchaAndSteam:
                _unlockTitle.text = CLocale.Get("ui.openingtutorial.matcha_dispenser_and_steamed_milk", "말차 투입기와 스팀밀크");
                _unlockDescription.text = CLocale.Get("ui.openingtutorial.you_can_now_install_a_matcha_dispenser_upgrade_the_milk_dispense", "말차 투입기를 설치할 수 있어요. 우유 기계를 업그레이드하면 스팀밀크를 만들 수 있어요.");
                icon = "Icon/MatchaMachine";
                break;
            case ECafeUnlock.SparklingAndTea:
                _unlockTitle.text = CLocale.Get("ui.openingtutorial.black_tea_and_sparkling_water_modes", "홍차와 탄산수 모드");
                _unlockDescription.text = CLocale.Get("ui.openingtutorial.upgrade_the_matcha_and_water_dispensers_to_switch_to_black_tea_a", "말차 투입기와 정수기를 업그레이드하면 홍차 투입기와 탄산수 제조기 모드를 쓸 수 있어요. 기계를 짧게 눌러 모드를 바꿔요.");
                icon = "Icon/SparklingWater";
                break;
            case ECafeUnlock.IcedTea:
                _unlockTitle.text = CLocale.Get("ui.openingtutorial.iced_tea_machine", "아이스티 기계");
                _unlockDescription.text = CLocale.Get("ui.openingtutorial.you_can_now_install_an_iced_tea_machine_add_espresso_to_make_esp", "아이스티 기계를 설치할 수 있어요. 에스프레소를 더하면 아샷추도 만들 수 있어요.");
                icon = "Icon/IcedTeaMachine";
                break;
            case ECafeUnlock.FruitJuicer:
                _unlockTitle.text = CLocale.Get("ui.openingtutorial.fruit_juicer", "과일 착즙기");
                _unlockDescription.text = CLocale.Get("ui.openingtutorial.you_can_now_install_a_fruit_juicer_tap_to_switch_between_lemon_s", "과일 착즙기를 설치할 수 있어요. 짧게 누르면 레몬, 딸기, 바나나 모드로 바뀌어요.");
                icon = "Icon/FruitJuicer";
                break;
            default:
                _unlockTitle.text = CLocale.Get("ui.openingtutorial.story_update", "스토리 안내");
                _unlockDescription.text = CLocale.Get("ui.openingtutorial.you_ve_reached_the_end_of_the_current_story_nyou_can_keep_runnin", "현재 준비된 스토리는 여기까지입니다.\n이후에도 카페를 계속 운영할 수 있어요.");
                icon = "Icon/MachineUpgrade";
                break;
        }

        _unlockIcon.texture = Resources.Load<Texture2D>(icon) ?? Resources.Load<Sprite>(icon)?.texture
            ?? Resources.Load<Texture2D>("Icon/MachineUpgrade");
        _unlockIcon.enabled = _unlockIcon.texture != null;
        if (!_unlockIcon.enabled) return;
        float longestSide = Mathf.Max(_unlockIcon.texture.width, _unlockIcon.texture.height);
        _unlockIcon.rectTransform.sizeDelta =
            new Vector2(_unlockIcon.texture.width, _unlockIcon.texture.height) * (86f / longestSide);
    }

    private static Image UnlockImage(string name, RectTransform parent, string resource, Vector2 position,
        Vector2 size, Color fallback)
    {
        var image = new GameObject(name, typeof(Image)).GetComponent<Image>();
        image.gameObject.layer = parent.gameObject.layer;
        image.rectTransform.SetParent(parent, false);
        image.rectTransform.anchoredPosition = position;
        image.rectTransform.sizeDelta = size;
        image.sprite = Resources.Load<Sprite>(resource);
        image.color = image.sprite != null ? Color.white : fallback;
        if (image.sprite != null && image.sprite.border != Vector4.zero)
        {
            image.type = Image.Type.Sliced;
            image.pixelsPerUnitMultiplier = 2f;
        }
        image.raycastTarget = false;
        return image;
    }

    private static TextMeshProUGUI UnlockLabel(string name, RectTransform parent, TMP_FontAsset font,
        string text, float size, Vector2 position, Vector2 bounds)
    {
        var label = new GameObject(name, typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
        label.gameObject.layer = parent.gameObject.layer;
        label.rectTransform.SetParent(parent, false);
        label.rectTransform.anchoredPosition = position;
        label.rectTransform.sizeDelta = bounds;
        label.font = font;
        label.fontSize = size;
        label.alignment = TextAlignmentOptions.Center;
        label.color = Ink;
        label.raycastTarget = false;
        label.text = text;
        return label;
    }

    public void Refresh(CGameManager manager, bool modalOpen, bool preparingWater, bool americanoReady, bool mobile,
        bool preparingMilk, bool hasMilkTarget, bool thirdDayReady, bool fifthDayReady,
        bool firstPoolGuide, bool manufacturing)
    {
        const int WaterUnlocked = 100;
        const int PlaceWater = 101;
        const int WaterReady = 102;
        const int CheckMachines = 103;
        const int MilkUnlocked = 104;
        const int PlaceMilk = 105;
        const int MilkReady = 106;
        const int CheckLatteMachines = 108;
        const int PlaceMilkFree = 107;
        const int WhipReady = 109;
        const int CheckWhipCoffee = 110;
        const int FirstPool = 111;
        const int PrepareEspresso = 112;
        const int MoveCupStart = 113;
        const float MoveCupHintDuration = 5f;
        int step = -1;
        if (preparingMilk)
            step = hasMilkTarget ? PlaceMilk : PlaceMilkFree;
        else if (preparingWater)
            step = PlaceWater;
        else if (!modalOpen && manager.IsUnlockNight(ECafeUnlock.WhippedCream))
            step = fifthDayReady ? WhipReady : CheckWhipCoffee;
        else if (!modalOpen && manager.IsUnlockNight(ECafeUnlock.Milk))
            step = manager.NeedsOpeningMilkSetup ? MilkUnlocked : thirdDayReady ? MilkReady : CheckLatteMachines;
        else if (!modalOpen && manager.IsUnlockNight(ECafeUnlock.Water))
            step = manager.NeedsOpeningWaterSetup ? WaterUnlocked : americanoReady ? WaterReady : CheckMachines;
        else if (!modalOpen && manager.TutorialCheck(0, isDay: false))
            step = 0;
        else if (!modalOpen && firstPoolGuide)
            step = FirstPool;
        else if (!modalOpen && manufacturing && manager.TutorialCheck(1, isDay: true) && manager.BusinessState == EBusinessState.Preparing)
            step = PrepareEspresso;
        else if (!modalOpen && manufacturing && manager.TutorialCheck(4, isDay: true))
        {
            if (_moveCupHintUntil < 0f) _moveCupHintUntil = Time.unscaledTime + MoveCupHintDuration;
            if (Time.unscaledTime < _moveCupHintUntil) step = MoveCupStart;
        }
        else if (!modalOpen && manufacturing && manager.BusinessState == EBusinessState.Open)
            step = manager.TutorialDrinkId;

        bool stepChanged = _shownStep != step;
        _shownStep = step;
        if (step < 0)
        {
            _panel.gameObject.SetActive(false);
            return;
        }

        bool speech = step == 0;
        bool top = step >= WaterUnlocked && step < FirstPool;
        bool placing = step == PlaceWater || step == PlaceMilk || step == PlaceMilkFree;
        _hallDialogue = speech || (top && !placing);
        if (!_hallDialogue) _panel.gameObject.SetActive(true);
        // 기계 설치 중에는 위쪽 슬롯과 안내 표시가 가려지지 않게 왼쪽 여백을 씁니다.
        bool side = placing;
        float rootWidth = _parent.rect.width;
        float rootHeight = _parent.rect.height;
        float widthLimit = speech ? rootWidth - 32f
            : side ? rootWidth * 0.31f - 20f
            : top && mobile ? rootWidth * 0.66f - 24f : rootWidth * 0.78f - 24f;
        float height = speech ? 60f : _hallDialogue ? 84f : Height;
        float targetWidth = speech ? 320f : side ? 290f : 688f;
        float width = Mathf.Clamp(widthLimit / StoryScale, 1f, targetWidth);
        float scale = Mathf.Clamp(Mathf.Min(widthLimit / width, (rootHeight - 32f) / height),
            0.15f, StoryScale);
        _panel.localScale = Vector3.one * scale;
        _panel.sizeDelta = new Vector2(width, height);
        _panel.anchorMin = _panel.anchorMax = new Vector2(side ? 0f : 0.5f, _hallDialogue ? 0.5f : top ? 1f : 0f);
        if (!_hallDialogue)
        {
            float x = side ? 18f + width * scale * 0.5f : 0f;
            float y = step == FirstPool || step == MoveCupStart
                ? Mathf.Min(176f, Mathf.Max(18f, rootHeight - height * scale - 16f))
                : top ? -height * scale - 20f : (mobile ? 28f : 18f);
            _panel.anchoredPosition = new Vector2(x, y);
        }
        if (!stepChanged) return;

        switch (step)
        {
            case 0: _body.text = _lines.openingNight; break;
            case WaterUnlocked: _body.text = _lines.waterUnlocked; break;
            case PlaceWater: _body.text = _lines.placeWater; break;
            case CheckMachines: _body.text = _lines.checkMachines; break;
            case WaterReady: _body.text = _lines.waterReady; break;
            case CGameManager.OpeningLatteId: _body.text = _lines.latteWaterBounce; break;
            case CGameManager.OpeningAmericanoId: _body.text = manager.TutorialCheck(3, isDay: true)
                ? _lines.americanoMilkBounce : _lines.firstAmericano; break;
            case FirstPool: _body.text = _lines.firstPool; break;
            case PrepareEspresso: _body.text = _lines.prepareEspresso; break;
            case MoveCupStart: _body.text = _lines.moveCupStart; break;
            case CGameManager.OpeningEspressoId: _body.text = _lines.firstEspresso; break;
            case MilkUnlocked: _body.text = _lines.milkUnlocked; break;
            case PlaceMilk: _body.text = _lines.placeMilk; break;
            case PlaceMilkFree: _body.text = _lines.placeMilkFree; break;
            case CheckLatteMachines: _body.text = _lines.checkLatteMachines; break;
            case MilkReady: _body.text = _lines.milkReady; break;
            case WhipReady: _body.text = _lines.whipReady; break;
            case CheckWhipCoffee: _body.text = _lines.checkWhipCoffee; break;
            case CGameManager.OpeningConPannaId: _body.text = _lines.firstConPanna; break;
            default: _body.text = string.Empty; break;
        }
    }

    public void PlaceHallDialogue(CCafeOtter otter, RectTransform startButton)
    {
        if (!_hallDialogue || _shownStep < 0) return;

        if (otter == null || startButton == null || !startButton.gameObject.activeInHierarchy
            || !otter.TryGetHallCharacterScreenPoint(out Vector2 characterScreen)
            || !RectTransformUtility.ScreenPointToLocalPointInRectangle(_parent, characterScreen, null, out Vector2 character))
        {
            _panel.gameObject.SetActive(false);
            return;
        }

        Vector2 buttonCenter = _parent.InverseTransformPoint(startButton.TransformPoint(startButton.rect.center));
        Vector2 buttonTop = _parent.InverseTransformPoint(
            startButton.TransformPoint(new Vector2(startButton.rect.center.x, startButton.rect.yMax)));
        Vector2 idealCenter = Vector2.Lerp(character, buttonCenter, 0.5f);
        Rect bounds = _parent.rect;
        float halfWidth = _panel.sizeDelta.x * _panel.localScale.x * 0.5f;
        float height = _panel.sizeDelta.y * _panel.localScale.y;
        float minY = bounds.yMin + 12f;
        float maxY = Mathf.Max(minY, bounds.yMax - height - 12f);
        float x = Mathf.Clamp(idealCenter.x, bounds.xMin + halfWidth + 12f, bounds.xMax - halfWidth - 12f);
        float y = Mathf.Clamp(Mathf.Max(idealCenter.y - height * 0.5f, buttonTop.y + 12f), minY, maxY);
        _panel.anchoredPosition = new Vector2(x, y) - bounds.center;
        if (!_panel.gameObject.activeSelf) _panel.gameObject.SetActive(true);
    }

    private TextMeshProUGUI MakeText(string name, TMP_FontAsset font, int fontSize, Vector2 min, Vector2 max)
    {
        var label = new GameObject(name, typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
        label.gameObject.layer = _panel.gameObject.layer;
        label.rectTransform.SetParent(_panel, false);
        label.rectTransform.anchorMin = Vector2.zero;
        label.rectTransform.anchorMax = Vector2.one;
        label.rectTransform.offsetMin = min;
        label.rectTransform.offsetMax = max;
        label.font = font;
        label.enableAutoSizing = true;
        label.fontSizeMin = 13;
        label.fontSizeMax = fontSize;
        label.fontSize = fontSize;
        label.alignment = TextAlignmentOptions.TopLeft;
        label.color = Ink;
        label.raycastTarget = false;
        return label;
    }
}
