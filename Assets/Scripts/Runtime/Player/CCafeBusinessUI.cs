using TMPro;
using UnityEngine;
using UnityEngine.InputSystem.OnScreen;
using UnityEngine.UI;

public class CCafeBusinessUI : MonoBehaviour
{
    [SerializeField] private GameObject _openPanel;
    [SerializeField] private GameObject _closedPanel;
    [SerializeField] private Button _startButton;
    [SerializeField] private TextMeshProUGUI _progressText;
    [SerializeField] private TextMeshProUGUI _clockText;
    [SerializeField] private GameObject _keyboardKeycap;
    [SerializeField] private RectTransform _mobileSafeArea;
    [SerializeField] private GameObject _hallSticks;
    [SerializeField] private OnScreenStick _moveStick;
    [SerializeField] private Button _resetCupButton;
    [SerializeField] private Button _debugCloseButton;

    private const float HudScale = 1.33f;
    private static readonly Color HUDInk = new Color32(77, 46, 30, 255);
    [SerializeField] private float _clockCardGap = 10f;
    [SerializeField] private float _stackClocksBelowWidth = 1180f;
    [SerializeField] private Color _clockReadyColor = new Color32(26, 105, 89, 255);
    [SerializeField] private Color _clockActiveColor = new Color32(141, 66, 21, 255);
    [SerializeField] private Color _feverSparkColor = new Color32(255, 205, 118, 255);

    public CCafeMenuUI Menu { get; private set; }
    public CCafeUpgradeUI Upgrades { get; private set; }
    public CCafeRecipeBookUI RecipeBook { get; private set; }
    internal CCafeFriendNotebookUI FriendNotebook { get; private set; }
    internal CCafeAchievementBoardUI AchievementBoard { get; private set; }
    internal CCafeFurniturePlacement Furniture { get; private set; }
    [SerializeField] private CCafeGuestDialogueUI _guestDialogue;
    internal CCafeGuestDialogueUI GuestDialogue { get; private set; }

    private Button _upgradeButton;
    private Button _recipeBookButton;
    private Button _friendNotebookButton;
    private Button _achievementBoardButton;
    private CCafeOpeningTutorialUI _openingTutorial;
    private CCafeOtter _otter;
    private CFloatingMoveStick _floatingMoveStick;
    private TextMeshProUGUI _startLabel;
    private string _nightStartLabel;
    private Transform _startCafeIcon;
    private Sprite _startButtonSprite;
    private ColorBlock _startButtonColors;
    private bool _usesWalkButtonStyle;
    private CShootingManager _shooting;
    private CCustomerOrderManager _orders;
    private CCafeTutorialPointerUI _tutorialPointer;
    private Button _installationButton;
    private TextMeshProUGUI _installationLabel;
    private bool _displayedMachineSetup;
    private bool _displayedWaitingForTutorialServe;
    private int _displayedClosingSecond = -1;
    [SerializeField] private TextMeshProUGUI _dayLabel;
    private int _displayedDay = -1;
    private EBusinessState? _displayedDayState;

    [SerializeField] private TextMeshProUGUI _balanceText;
    [SerializeField] private TextMeshProUGUI _feverText;
    [SerializeField] private RectTransform _businessClockCard;
    [SerializeField] private RectTransform _feverClockCard;
    [SerializeField] private CClockGauge _businessClock;
    [SerializeField] private CClockGauge _feverClock;
    private readonly Image[] _feverSparks = new Image[6];
    private const float FeverBurstDuration = 0.55f;
    private const float FurnitureShopHintDuration = 6f;
    private float _furnitureShopHintUntil;
    private bool? _displayedClosing;
    private Button _feverButton;
    private Image _feverButtonBackground;
    private Color _feverBackgroundColor;
    private int _displayedFeverState = -1;
    private int _displayedFeverValue = -1;
    private int _displayedBalance = -1;
    private int _displayedCount = -1;
    private EBusinessState _displayedState;
    private bool _displayedMobile;

    private bool CanUseHallStick => UnityEngine.Device.Application.isMobilePlatform
        && isActiveAndEnabled && _otter != null && _otter.CanControlHallCamera
        && _hallSticks != null && _hallSticks.activeInHierarchy;

    public Vector2 MoveStick => _floatingMoveStick?.Read(CanUseHallStick) ?? Vector2.zero;

    // The camera must reserve the entire movement half, even while the stick is hidden.
    internal bool IsOverMoveStick(Vector2 position)
        => CanUseHallStick && _floatingMoveStick?.IsMoveArea(position) == true;
    public bool IsStoryUnlockPending => _openingTutorial?.IsStoryUnlockPending == true;

    public void Bind(CCafeOtter otter, CShootingManager shooting, CCustomerOrderManager orders)
    {
        _otter = otter;
        _shooting = shooting;
        _orders = orders;
        _orders?.BindShooting(shooting);
        ReadHudLayout();
        CreateFeverSparks();
        BindFeverButton();
        Menu = new CCafeMenuUI(_mobileSafeArea != null ? _mobileSafeArea : (RectTransform)transform,
            _progressText.font, () =>
            {
                PlayClick();
                otter.ConfirmStartBusiness();
            }, () =>
            {
                PlayClick();
                otter.CancelBusinessMenu();
            });
        RectTransform overlayRoot = _mobileSafeArea != null ? _mobileSafeArea : (RectTransform)transform;
        Upgrades = new CCafeUpgradeUI(overlayRoot, _progressText.font, otter.CloseUpgradeMenu);
        RecipeBook = new CCafeRecipeBookUI(overlayRoot, _progressText.font, otter.CloseRecipeBook);
        CreateRecipeBookButton(overlayRoot, otter);
        CreateFriendNotebookButton(overlayRoot, otter);
        CreateAchievementBoardButton(overlayRoot, otter);
        if (otter.SupportsFurnitureAndDialogue)
        {
            Furniture = new CCafeFurniturePlacement(otter, otter.FurnitureHallCamera, overlayRoot, _progressText.font);
            GuestDialogue = _guestDialogue;
            GuestDialogue?.Bind(otter.TryTalkToGuest);
        }
        _openingTutorial = new CCafeOpeningTutorialUI(overlayRoot, _progressText.font,
            () => _furnitureShopHintUntil = Time.unscaledTime + FurnitureShopHintDuration);
        _tutorialPointer = new CCafeTutorialPointerUI(overlayRoot, _progressText.font, orders);
        CreateInstallationButton(overlayRoot, otter);
        CreateSaveRetryButton(overlayRoot);
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        CreateDebugDayTwelveButton(overlayRoot);
#endif
        if (_mobileSafeArea != null)
        {
            ((RectTransform)_startButton.transform).SetParent(overlayRoot, false);
            if (_hallSticks != null) ((RectTransform)_hallSticks.transform).SetParent(overlayRoot, false);
        }
        if (_moveStick != null && _hallSticks != null)
            _floatingMoveStick = new CFloatingMoveStick(_moveStick, (RectTransform)_hallSticks.transform);
        _upgradeButton = CCafeUpgradeUI.CreateEntry(overlayRoot, _progressText.font, otter.TryOpenUpgradeMenu);

        StyleStartButton();
        _startButton.onClick.AddListener(PlayClick);
        _startLabel = _startButton.transform.Find("Start Label")?.GetComponent<TextMeshProUGUI>();
        _nightStartLabel = "영업 시작";
        _startButton.onClick.AddListener(() =>
        {
            var manager = CGameManager.Instance;
            if (manager?.BusinessState == EBusinessState.Closed) otter.TryStartBusiness();
            else if (otter.IsWorking) otter.TryWalkDuringBusiness();
            else otter.TryStartManufacturing();
        });
        _resetCupButton.onClick.AddListener(PlayClick);
        _resetCupButton.onClick.AddListener(shooting.ResetFromUI);
        if (_debugCloseButton != null)
        {
            _debugCloseButton.transform.SetParent(overlayRoot, false);
            _debugCloseButton.onClick.AddListener(PlayClick);
            _debugCloseButton.onClick.AddListener(() => DebugCloseBusiness(shooting));
        }
        Refresh();
    }

    public void OpenMenu()
    {
        if (_hallSticks != null && _hallSticks.activeSelf) ResetHallSticks();
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        if (CGameManager.Instance?.IsDebugDayTwelveMode == true)
        {
            Menu?.BeginDebugSelection(_orders);
            return;
        }
#endif
        Menu?.BeginConfirmation();
    }

    public void OpenUpgrades()
    {
        if (_hallSticks.activeSelf) ResetHallSticks();
        PlayClick();
        Upgrades?.Open();
    }

    public void OpenRecipeBook(bool duringBusiness)
    {
        if (_hallSticks != null && _hallSticks.activeSelf) ResetHallSticks();
        PlayClick();
        RecipeBook?.Open(_orders, duringBusiness);
    }

    public void OpenFriendNotebook(bool duringBusiness)
    {
        if (_hallSticks != null && _hallSticks.activeSelf) ResetHallSticks();
        PlayClick();
        if (FriendNotebook == null)
        {
            RectTransform root = _mobileSafeArea != null ? _mobileSafeArea : (RectTransform)transform;
            FriendNotebook = new CCafeFriendNotebookUI(root, _progressText.font, _otter.CloseFriendNotebook);
        }
        FriendNotebook.Open(duringBusiness);
    }

    public void OpenAchievementBoard(bool duringBusiness)
    {
        if (_hallSticks != null && _hallSticks.activeSelf) ResetHallSticks();
        PlayClick();
        if (AchievementBoard == null)
        {
            RectTransform root = _mobileSafeArea != null ? _mobileSafeArea : (RectTransform)transform;
            AchievementBoard = new CCafeAchievementBoardUI(root, _progressText.font, _otter.CloseAchievementBoard);
        }
        AchievementBoard.Open(duringBusiness);
    }

    private void OnDestroy() => Furniture?.Dispose();

    private void OnEnable()
    {
        CLocale.Changed += InvalidateLocale;
        InvalidateLocale();
    }

    private void InvalidateLocale()
    {
        _displayedDay = -1;
        _displayedDayState = null;
        _displayedCount = -1;
        _displayedClosing = null;
        _displayedFeverState = -1;
        _displayedFeverValue = -1;
        AchievementBoard?.InvalidateLocale();
        RecipeBook?.RefreshLocale();
        FriendNotebook?.RefreshLocale();
    }

    private void OnDisable()
    {
        CLocale.Changed -= InvalidateLocale;
        if (Furniture?.IsOpen == true) Furniture.Close();
        ResetHallSticks();
        RecipeBook?.Close();
        FriendNotebook?.Close();
        AchievementBoard?.Close();
    }

    private void CreateRecipeBookButton(RectTransform parent, CCafeOtter otter)
    {
        var background = new GameObject("Open Recipe Book", typeof(Image)).GetComponent<Image>();
        RectTransform rect = background.rectTransform;
        rect.SetParent(parent, false);
        rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.one;
        rect.sizeDelta = CCafeSecondaryButton.Size;
        CCafeSecondaryButton.ApplySurface(background);
        _recipeBookButton = background.gameObject.AddComponent<Button>();
        _recipeBookButton.targetGraphic = background;
        _recipeBookButton.onClick.AddListener(otter.TryOpenRecipeBook);
        var label = new GameObject("Label", typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
        label.rectTransform.SetParent(rect, false);
        label.rectTransform.anchorMin = Vector2.zero;
        label.rectTransform.anchorMax = Vector2.one;
        label.rectTransform.offsetMin = label.rectTransform.offsetMax = Vector2.zero;
        label.font = _progressText.font;
        label.text = CLocale.Get("ui.business.recipe_book", "레시피 북");
        label.raycastTarget = false;
        CCafeSecondaryButton.ApplyLabel(label);
    }

    private void CreateFriendNotebookButton(RectTransform parent, CCafeOtter otter)
    {
        var background = new GameObject("Open Friend Notebook", typeof(Image)).GetComponent<Image>();
        RectTransform rect = background.rectTransform;
        rect.SetParent(parent, false);
        rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.one;
        rect.sizeDelta = CCafeSecondaryButton.Size;
        background.sprite = Resources.Load<Sprite>("Images/CafeUI/Button");
        background.color = Color.white;
        _friendNotebookButton = background.gameObject.AddComponent<Button>();
        _friendNotebookButton.targetGraphic = background;
        _friendNotebookButton.onClick.AddListener(otter.TryOpenFriendNotebook);
        var label = new GameObject("Friend Notebook Entry Label", typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
        label.rectTransform.SetParent(rect, false);
        label.rectTransform.anchorMin = Vector2.zero;
        label.rectTransform.anchorMax = Vector2.one;
        label.rectTransform.offsetMin = label.rectTransform.offsetMax = Vector2.zero;
        label.font = _progressText.font;
        label.text = CLocale.Get("ui.business.friend_notebook", "친구 노트");
        label.raycastTarget = false;
        CCafeSecondaryButton.ApplyLabel(label);
        background.gameObject.SetActive(false);
    }

    private void CreateAchievementBoardButton(RectTransform parent, CCafeOtter otter)
    {
        var background = new GameObject("Open Achievement Board", typeof(Image)).GetComponent<Image>();
        RectTransform rect = background.rectTransform;
        rect.SetParent(parent, false);
        rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.one;
        rect.sizeDelta = CCafeSecondaryButton.Size;
        background.sprite = Resources.Load<Sprite>("Images/CafeUI/Button");
        background.color = Color.white;
        _achievementBoardButton = background.gameObject.AddComponent<Button>();
        _achievementBoardButton.targetGraphic = background;
        _achievementBoardButton.onClick.AddListener(otter.TryOpenAchievementBoard);
        var label = new GameObject("Achievement Board Entry Label", typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
        label.rectTransform.SetParent(rect, false);
        label.rectTransform.anchorMin = Vector2.zero;
        label.rectTransform.anchorMax = Vector2.one;
        label.rectTransform.offsetMin = label.rectTransform.offsetMax = Vector2.zero;
        label.font = _progressText.font;
        label.text = CLocale.Get("ui.business.caf_stamp_board", "카페 도장판");
        label.raycastTarget = false;
        CCafeSecondaryButton.ApplyLabel(label);
        background.gameObject.SetActive(false);
    }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
    private Button _debugDayTwelveButton;

    private void CreateDebugDayTwelveButton(RectTransform parent)
    {
        var image = new GameObject("Debug Day Twelve", typeof(Image)).GetComponent<Image>();
        image.gameObject.layer = parent.gameObject.layer;
        RectTransform rect = image.rectTransform;
        rect.SetParent(parent, false);
        rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.one;
        rect.sizeDelta = new Vector2(228f, 62f);
        CCafeSecondaryButton.ApplySurface(image);

        _debugDayTwelveButton = image.gameObject.AddComponent<Button>();
        _debugDayTwelveButton.targetGraphic = image;
        _debugDayTwelveButton.onClick.AddListener(PlayClick);
        _debugDayTwelveButton.onClick.AddListener(_otter.StartDayTwelveForDebug);

        var label = new GameObject("Label", typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
        label.rectTransform.SetParent(rect, false);
        label.rectTransform.anchorMin = Vector2.zero;
        label.rectTransform.anchorMax = Vector2.one;
        label.rectTransform.offsetMin = label.rectTransform.offsetMax = Vector2.zero;
        label.font = _progressText.font;
        CCafeSecondaryButton.ApplyLabel(label);
        label.fontSize = 21f;
        label.alignment = TextAlignmentOptions.Center;
        label.text = CLocale.Get("ui.business.debug_day_twelve", "12일차 테스트\n저장 안 함");
        label.raycastTarget = false;
        image.gameObject.SetActive(false);
    }
#endif

    private static void PlayClick() => CSoundManager.Instance?.PlaySE(EEffectSound.UIClick);

    private void DebugCloseBusiness(CShootingManager shooting)
    {
        CGameManager manager = CGameManager.Instance;
        if (!Debug.isDebugBuild || manager == null || manager.BusinessState != EBusinessState.Open
            || CCafeRecipeBookUI.BlocksGameplayInput || CCafeFriendNotebookUI.BlocksGameplayInput || CCafeAchievementBoardUI.BlocksGameplayInput) return;

        // 디버그로 영업을 끝낼 때 날아가는 컵과 담긴 재료를 초기화
        shooting.ResetFromUI();
        manager.CloseBusiness(countTrickClear: false);
        Refresh();
    }

    private void Update() => Refresh();

    private void LateUpdate()
    {
        Furniture?.RefreshGramophonePrompt();
        _openingTutorial?.PlaceHallDialogue(_otter, (RectTransform)_startButton.transform);
        if (_tutorialPointer == null) return;
        var manager = CGameManager.Instance;
        bool clear = !_otter.IsHallModalOpen && !CAudioSettingsUI.BlocksGameplayInput;
        RectTransform furnitureShop = clear && Time.unscaledTime < _furnitureShopHintUntil
            ? Furniture?.ShopHintTarget : null;
        if (_tutorialPointer.TryShowFurnitureShopHint(furnitureShop)) return;

        if (clear && manager?.IsOpeningNight == true && _otter.CanControlHallCamera)
        {
            bool mobile = UnityEngine.Device.Application.isMobilePlatform;
            bool hasCharacter = _otter.TryGetHallCharacterScreenPoint(out Vector2 characterScreen);
            if (mobile || hasCharacter)
            {
                _tutorialPointer.ShowHallControls(mobile, hasCharacter ? characterScreen : (Vector2?)null);
                return;
            }
        }

        RectTransform buttonHint = null;
        if (clear && IsShowingFirstPoolGuide(manager))
        {
            if (_startButton.isActiveAndEnabled && _otter.CanStartManufacturing)
                buttonHint = (RectTransform)_startButton.transform;
            else if (_otter.TryGetWorkEntryScreenPoint(out Vector2 entry))
            {
                _tutorialPointer.ShowWorkEntry(entry);
                return;
            }
        }
        if (buttonHint == null && manager != null && clear && _openingTutorial.IsDialogueVisible)
        {
            if (_otter.CanInstallMachines && (manager.NeedsOpeningWaterSetup || manager.NeedsOpeningMilkSetup)
                && _installationButton.isActiveAndEnabled)
                buttonHint = (RectTransform)_installationButton.transform;
            else if ((manager.IsOpeningNight || manager.IsPreparingSecondDay || manager.IsPreparingThirdDay)
                && _startButton.isActiveAndEnabled && _startButton.interactable)
                buttonHint = (RectTransform)_startButton.transform;
        }

        _tutorialPointer.Refresh(manager, _shooting, _otter.IsWorking && clear,
            _otter.IsPreparingWater, buttonHint, _otter.IsPreparingMilk);
    }

    private bool IsShowingFirstPoolGuide(CGameManager manager)
        => manager != null && manager.IsOpeningDay && manager.IsWaitingForTutorialServe
            && _otter != null && _otter.IsWalkingDuringBusiness;

    private void Refresh()
    {
        CGameManager manager = CGameManager.Instance;
        if (manager == null) return;

        bool mobile = UnityEngine.Device.Application.isMobilePlatform;
        if (mobile && _mobileSafeArea != null)
        {
            FitMobileSafeArea(UnityEngine.Device.Screen.safeArea,
                new Vector2(UnityEngine.Device.Screen.width, UnityEngine.Device.Screen.height));
        }
        Menu?.RefreshLayout();
        Upgrades?.RefreshLayout();
        RecipeBook?.RefreshLayout();
        FriendNotebook?.RefreshLayout();
        AchievementBoard?.RefreshLayout();
        Furniture?.Refresh(_otter != null && _otter.CanOpenFurniture);
        bool hallModal = Menu?.IsOpen == true || Upgrades?.IsOpen == true || RecipeBook?.IsOpen == true
            || Furniture?.IsOpen == true || FriendNotebook?.IsOpen == true || AchievementBoard?.IsOpen == true;
        _openingTutorial?.RefreshStoryUnlock(_otter != null && _otter.CanInstallMachines,
            hallModal || CAudioSettingsUI.BlocksGameplayInput, _progressText.font);
        hallModal |= IsStoryUnlockPending;
        if (_retrySaveButton != null)
        {
            bool showRetry = manager.CheckpointSaveFailed && manager.BusinessState == EBusinessState.Closed
                && !CAudioSettingsUI.BlocksGameplayInput && !IsStoryUnlockPending && RecipeBook?.IsOpen != true;
            if (_retrySaveButton.gameObject.activeSelf != showRetry)
            {
                _retrySaveButton.gameObject.SetActive(showRetry);
                if (showRetry) _retrySaveButton.transform.SetAsLastSibling();
            }
        }
        if (_recipeBookButton != null)
        {
            bool show = _otter != null && _otter.CanShowRecipeBook;
            if (_recipeBookButton.gameObject.activeSelf != show) _recipeBookButton.gameObject.SetActive(show);
            _recipeBookButton.interactable = show && _otter.CanOpenRecipeBook;
        }
        if (_friendNotebookButton != null)
        {
            bool show = _otter != null && _otter.CanShowFriendNotebook;
            if (_friendNotebookButton.gameObject.activeSelf != show) _friendNotebookButton.gameObject.SetActive(show);
            _friendNotebookButton.interactable = show && _otter.CanOpenFriendNotebook;
        }
        if (_achievementBoardButton != null)
        {
            bool show = _otter != null && _otter.CanShowAchievementBoard;
            if (_achievementBoardButton.gameObject.activeSelf != show) _achievementBoardButton.gameObject.SetActive(show);
            _achievementBoardButton.interactable = show && _otter.CanOpenAchievementBoard;
        }
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        if (_debugDayTwelveButton != null)
        {
            bool showDayTwelve = _otter != null && _otter.CanStartDayTwelveForDebug;
            if (_debugDayTwelveButton.gameObject.activeSelf != showDayTwelve)
                _debugDayTwelveButton.gameObject.SetActive(showDayTwelve);
        }
#endif
        bool installing = _otter != null && _otter.IsInstallingMachines;
        bool preparingWater = _otter != null && _otter.IsPreparingWater;
        bool preparingMilk = _otter != null && _otter.IsPreparingMilk;
        RefreshInstallationButton(manager, installing, hallModal);
        LayoutHud(mobile, installing);
        LayoutClockCards();
        _openingTutorial?.Refresh(manager, hallModal || (installing && !preparingWater && !preparingMilk)
            || CAudioSettingsUI.BlocksGameplayInput, preparingWater, _otter != null && _otter.CanStartSecondDay,
            mobile, preparingMilk, preparingMilk && _shooting.GetOpeningMilkSlot() != null,
            _otter != null && _otter.CanStartThirdDay, _otter != null && _otter.CanStartFifthDay,
            IsShowingFirstPoolGuide(manager), _otter != null && _otter.IsWorking);
        if (_dayLabel != null && (_displayedDay != manager.CurrentDay || _displayedDayState != manager.BusinessState))
        {
            _displayedDay = manager.CurrentDay;
            _displayedDayState = manager.BusinessState;
            _dayLabel.text = string.Format(CLocale.Get("ui.business.day_0_1", "{0}일차 {1}"), manager.CurrentDay, manager.BusinessState == EBusinessState.Closed ? CLocale.Get("ui.business.night", "밤") : CLocale.Get("ui.business.day", "낮"));
        }
        if (_upgradeButton != null)
        {
            bool show = manager.AreUpgradesUnlocked && manager.BusinessState == EBusinessState.Closed
                && !hallModal && !installing;
            if (_upgradeButton.gameObject.activeSelf != show) _upgradeButton.gameObject.SetActive(show);
        }
        if (_balanceText != null && _displayedBalance != manager.Balance)
        {
            _displayedBalance = manager.Balance;
            _balanceText.text = _displayedBalance.ToString("N0", System.Globalization.CultureInfo.InvariantCulture) + " G";
        }

        bool open = manager.BusinessState == EBusinessState.Open;
        bool preparing = manager.BusinessState == EBusinessState.Preparing;
        bool closed = manager.BusinessState == EBusinessState.Closed;
        if (preparing)
        {
            _clockText.SetText(CLocale.Get("ui.business.opening_in_0_s", "영업 준비 {0}초"), Mathf.CeilToInt(manager.PreparationTimeLeft));
            _businessClock.SetValue(manager.PreparationTimeLeft / CGameManager.OpeningPreparationDuration, _clockReadyColor);
            SetFeverButtonReady(false);
            _feverClockCard.gameObject.SetActive(false);
            _displayedFeverState = -1;
            _displayedClosing = null;
        }
        else if (open) RefreshBusinessClock(manager);
        else
        {
            SetFeverButtonReady(false);
            _displayedFeverState = -1;
        }

        bool working = _otter != null && _otter.IsWorking;
        bool canManufacture = _otter != null && _otter.CanStartManufacturing;
        bool showDayButton = (open || preparing) && !hallModal && !CAudioSettingsUI.BlocksGameplayInput
            && (canManufacture || (_otter != null && _otter.ShowWalkDuringBusiness));
        bool showNightButton = closed && !installing && !hallModal && !CAudioSettingsUI.BlocksGameplayInput;
        bool showStart = (showNightButton || showDayButton) && GuestDialogue?.IsPromptVisible != true && GuestDialogue?.IsOpen != true;
        if (_startButton.gameObject.activeSelf != showStart) _startButton.gameObject.SetActive(showStart);
        if (showDayButton) _startButton.interactable = !working || _otter.CanWalkDuringBusiness;
        SetWalkButtonStyle(working);
        string startText = closed ? CLocale.Translate(_nightStartLabel) : working ? CLocale.Get("ui.business.explore_caf", "카페 둘러보기") : CLocale.Get("ui.business.start_crafting", "제조 시작");
        if (_startLabel != null && _startLabel.text != startText) _startLabel.text = startText;
        if (_startCafeIcon != null && _startCafeIcon.gameObject.activeSelf == working)
            _startCafeIcon.gameObject.SetActive(!working);
        if (_startLabel != null)
        {
            RectTransform labelRect = _startLabel.rectTransform;
            Vector2 labelSize = new Vector2(working ? (mobile ? 210f : 190f) : 152f, 52f);
            Vector2 labelPosition = working && !mobile ? new Vector2(13f, 0f) : Vector2.zero;
            if (labelRect.sizeDelta != labelSize) labelRect.sizeDelta = labelSize;
            if (labelRect.anchoredPosition != labelPosition) labelRect.anchoredPosition = labelPosition;
        }

        _resetCupButton.gameObject.SetActive(mobile && (open || preparing) && working);
        bool showHallSticks = mobile && _otter != null && _otter.CanControlHallCamera;
        if (_hallSticks.activeSelf != showHallSticks)
        {
            if (!showHallSticks) ResetHallSticks();
            _hallSticks.SetActive(showHallSticks);
        }

        _floatingMoveStick?.Read(CanUseHallStick);

        if (_displayedCount == manager.ServedOrders && _displayedState == manager.BusinessState
            && _displayedMobile == mobile && _displayedMachineSetup == installing) return;

        _displayedState = manager.BusinessState;
        _displayedCount = manager.ServedOrders;
        _displayedMobile = mobile;
        _displayedMachineSetup = installing;
        _openPanel.SetActive(open || preparing);
        _closedPanel.SetActive(closed && !installing);
        _keyboardKeycap.SetActive(!mobile);
        if (_debugCloseButton != null) _debugCloseButton.gameObject.SetActive(Debug.isDebugBuild && open);
        _progressText.SetText(CLocale.Get("ui.business.served_0", "서빙 {0}잔"), _displayedCount);
    }

    private Button _retrySaveButton;

    private void CreateSaveRetryButton(RectTransform parent)
    {
        var background = new GameObject("Retry Checkpoint Save", typeof(Image)).GetComponent<Image>();
        background.gameObject.layer = parent.gameObject.layer;
        var rect = background.rectTransform;
        rect.SetParent(parent, false);
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 1f);
        rect.pivot = new Vector2(0.5f, 1f);
        rect.anchoredPosition = new Vector2(0f, -12f);
        rect.sizeDelta = new Vector2(260f, 54f);
        CCafeSecondaryButton.ApplySurface(background);

        _retrySaveButton = background.gameObject.AddComponent<Button>();
        _retrySaveButton.targetGraphic = background;
        _retrySaveButton.onClick.AddListener(() => CGameManager.Instance?.SaveCheckpoint());

        var label = new GameObject("Label", typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
        label.rectTransform.SetParent(rect, false);
        label.rectTransform.anchorMin = Vector2.zero;
        label.rectTransform.anchorMax = Vector2.one;
        label.rectTransform.offsetMin = label.rectTransform.offsetMax = Vector2.zero;
        label.font = _progressText.font;
        CCafeSecondaryButton.ApplyLabel(label);
        label.fontSize = 23f;
        label.alignment = TextAlignmentOptions.Center;
        label.raycastTarget = false;
        label.text = CLocale.Get("ui.business.save_failed_retry", "저장 실패 · 다시 저장");
        background.gameObject.SetActive(false);
    }

    private void CreateInstallationButton(RectTransform parent, CCafeOtter otter)
    {
        var background = new GameObject("Install Machines", typeof(Image)).GetComponent<Image>();
        RectTransform rect = background.rectTransform;
        rect.SetParent(parent, false);
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0f);
        rect.pivot = new Vector2(0.5f, 0f);
        rect.sizeDelta = CCafeSecondaryButton.Size;
        CCafeSecondaryButton.ApplySurface(background);

        _installationButton = background.gameObject.AddComponent<Button>();
        _installationButton.targetGraphic = background;
        _installationButton.onClick.AddListener(PlayClick);
        _installationButton.onClick.AddListener(otter.ToggleMachineInstallation);

        _installationLabel = new GameObject("Label", typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
        RectTransform label = _installationLabel.rectTransform;
        label.SetParent(rect, false);
        label.anchorMin = Vector2.zero;
        label.anchorMax = Vector2.one;
        label.offsetMin = label.offsetMax = Vector2.zero;
        _installationLabel.font = _progressText.font;
        CCafeSecondaryButton.ApplyLabel(_installationLabel);
        _installationLabel.raycastTarget = false;
    }

    private void RefreshInstallationButton(CGameManager manager, bool installing, bool hallModal)
    {
        if (_installationButton == null) return;

        bool visible = manager.BusinessState == EBusinessState.Closed && !hallModal
            && !CAudioSettingsUI.BlocksGameplayInput && (installing || _otter.CanInstallMachines);
        if (_installationButton.gameObject.activeSelf != visible) _installationButton.gameObject.SetActive(visible);
        if (visible)
        {

            string caption = installing ? CLocale.Get("ui.business.return_to_hall", "홀로 돌아가기") : CLocale.Get("ui.business.manage_machines", "기계 관리");
            if (_installationLabel.text != caption) _installationLabel.text = caption;
        }

        _startButton.interactable = (!manager.IsPreparingSecondDay || _otter.CanStartSecondDay)
            && (!manager.IsPreparingThirdDay || _otter.CanStartThirdDay)
            && (!manager.IsPreparingFifthDay || _otter.CanStartFifthDay);
    }

    private void StyleStartButton()
    {
        if (_startButton.targetGraphic is Image image)
        {
            Sprite sprite = Resources.Load<Sprite>("Images/Settings/ButtonBackground");
            if (sprite != null)
            {
                image.sprite = sprite;
                image.type = sprite.border != Vector4.zero ? Image.Type.Sliced : Image.Type.Simple;
                image.pixelsPerUnitMultiplier = 2.3f;
            }
            image.color = Color.white;
        }

        ColorBlock colors = _startButton.colors;
        colors.normalColor = new Color32(236, 190, 145, 255);
        colors.highlightedColor = new Color32(250, 207, 169, 255);
        colors.pressedColor = new Color32(211, 156, 113, 255);
        colors.selectedColor = colors.highlightedColor;
        colors.disabledColor = new Color32(190, 179, 165, 255);
        colors.colorMultiplier = 1f;
        _startButton.transition = Selectable.Transition.ColorTint;
        _startButton.colors = colors;
        _startButtonColors = colors;
        _startButtonSprite = (_startButton.targetGraphic as Image)?.sprite;
        foreach (TextMeshProUGUI label in _startButton.GetComponentsInChildren<TextMeshProUGUI>(true))
            label.color = HUDInk;

        if (_startButton.transform.Find("Start Label") is RectTransform labelRect
            && labelRect.TryGetComponent(out TextMeshProUGUI title))
        {
            title.fontSize *= 1.25f;
            title.enableAutoSizing = true;
            title.enableWordWrapping = false;
            title.fontSizeMax = title.fontSize;
            title.fontSizeMin = Mathf.Min(18f, title.fontSizeMax);
            title.alignment = TextAlignmentOptions.Midline;
            labelRect.anchorMin = labelRect.anchorMax = labelRect.pivot = Vector2.one * 0.5f;
            labelRect.anchoredPosition = Vector2.zero;
            labelRect.sizeDelta = new Vector2(152f, 52f);
        }

        if (_keyboardKeycap != null && _keyboardKeycap.transform is RectTransform keycap)
            keycap.anchoredPosition = new Vector2(-101f, 0f);
        _startCafeIcon = _startButton.transform.Find("Cafe Icon");
        if (_startCafeIcon is RectTransform cafeIcon)
            cafeIcon.anchoredPosition = new Vector2(101f, 0f);
    }

    private void SetWalkButtonStyle(bool walkingButton)
    {
        if (_usesWalkButtonStyle == walkingButton) return;
        _usesWalkButtonStyle = walkingButton;
        if (_startButton.targetGraphic is Image image)
        {
            if (walkingButton) CCafeSecondaryButton.ApplySurface(image);
            else
            {
                image.sprite = _startButtonSprite;
                image.type = image.sprite != null && image.sprite.border != Vector4.zero
                    ? Image.Type.Sliced : Image.Type.Simple;
                image.pixelsPerUnitMultiplier = 2.3f;
                image.color = Color.white;
            }
        }
        _startButton.colors = walkingButton ? ColorBlock.defaultColorBlock : _startButtonColors;
    }

    private void LayoutHud(bool mobile, bool installing)
    {
        RectTransform safe = _mobileSafeArea != null ? _mobileSafeArea : (RectTransform)transform;
        RectTransform start = (RectTransform)_startButton.transform;
        RectTransform install = (RectTransform)_installationButton.transform;
        RectTransform upgrade = (RectTransform)_upgradeButton.transform;
        float sideWidth = installing ? 0f : Mathf.Max(install.rect.width, upgrade.rect.width);
        float gap = mobile ? 24f : 20f;
        float scale = Mathf.Clamp((safe.rect.width - 52f - (installing ? 0f : 2f * gap))
            / Mathf.Max(1f, start.rect.width + 2f * sideWidth), 0.35f, HudScale);
        start.localScale = install.localScale = upgrade.localScale = Vector3.one * scale;
        float y = mobile ? 34f : 48f;
        float sideOffset = (start.rect.width + sideWidth) * scale * 0.5f + gap;
        start.anchoredPosition = new Vector2(0f, y);
        install.anchoredPosition = new Vector2(installing ? 0f : sideOffset,
            y + (installing ? 0f : (start.rect.height - install.rect.height) * scale * 0.5f));
        upgrade.anchorMin = upgrade.anchorMax = upgrade.pivot = new Vector2(0.5f, 0f);
        upgrade.anchoredPosition = new Vector2(-sideOffset,
            y + (start.rect.height - upgrade.rect.height) * scale * 0.5f);

        RectTransform balance = (RectTransform)_balanceText.transform.parent;
        RectTransform day = (RectTransform)_dayLabel.transform.parent;
        float edge = mobile ? 26f : 44f;
        float badgeFactor = Mathf.Clamp01((safe.rect.width * 0.33f + _balancePosition.x)
            / Mathf.Max(1f, balance.rect.width * _balanceScale.x));
        badgeFactor = Mathf.Max(0.45f, badgeFactor);
        SetHudScale(balance, _balanceScale, badgeFactor);
        SetHudScale(day, _dayScale, badgeFactor);
        Vector2 dayPosition = _dayPosition;
        dayPosition.y = Mathf.Lerp(_balancePosition.y, _dayPosition.y, badgeFactor);
        if (day.anchoredPosition != dayPosition) day.anchoredPosition = dayPosition;
        float badgeScale = day.localScale.x;
        RectTransform recipe = (RectTransform)_recipeBookButton.transform;
        recipe.localScale = Vector3.one * badgeScale;
        recipe.anchoredPosition = day.anchoredPosition - Vector2.up * (day.rect.height * day.localScale.y + 12f);
        RectTransform notebook = (RectTransform)_friendNotebookButton.transform;
        notebook.localScale = Vector3.one * badgeScale;
        notebook.anchoredPosition = recipe.anchoredPosition - Vector2.up * (recipe.rect.height * badgeScale + 12f);
        RectTransform board = (RectTransform)_achievementBoardButton.transform;
        board.localScale = Vector3.one * badgeScale;
        RectTransform aboveBoard = _friendNotebookButton.gameObject.activeSelf ? notebook : recipe;
        board.anchoredPosition = aboveBoard.anchoredPosition - Vector2.up * (aboveBoard.rect.height * badgeScale + 12f);

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        if (_debugDayTwelveButton != null)
        {
            RectTransform skip = (RectTransform)_debugDayTwelveButton.transform;
            skip.localScale = Vector3.one * badgeScale;
            RectTransform above = _achievementBoardButton.gameObject.activeSelf ? board : aboveBoard;
            skip.anchoredPosition = above.anchoredPosition - Vector2.up * (above.rect.height * badgeScale + 12f);
        }
#endif

        if (_resetCupButton != null)
        {
            RectTransform reset = (RectTransform)_resetCupButton.transform;
            reset.localScale = Vector3.one * scale;
            if (mobile) reset.anchoredPosition = new Vector2(-26f - reset.rect.width * scale * 0.5f,
                26f + reset.rect.height * scale * 0.5f);
        }

        if (_debugCloseButton != null)
        {
            RectTransform debug = (RectTransform)_debugCloseButton.transform;
            debug.anchorMin = debug.anchorMax = debug.pivot = new Vector2(1f, 0f);
            debug.localScale = Vector3.one * scale;
            float bottom = 26f;
            if (mobile && _resetCupButton != null)
                bottom += ((RectTransform)_resetCupButton.transform).rect.height * scale + 12f;
            debug.anchoredPosition = new Vector2(-edge, bottom);
        }
    }

    private void RefreshBusinessClock(CGameManager manager)
    {
        bool closing = manager.IsClosing;
        bool waiting = manager.IsWaitingForTutorialServe;
        int closingSecond = closing && (manager.IsOpeningDay || manager.IsSecondDay) ? Mathf.CeilToInt(manager.BusinessTimeLeft) : -1;
        bool closingChanged = _displayedClosing != closing;
        if (closingChanged || _displayedWaitingForTutorialServe != waiting || _displayedClosingSecond != closingSecond)
        {
            _displayedClosing = closing;
            _displayedWaitingForTutorialServe = waiting;
            _displayedClosingSecond = closingSecond;
            if (waiting) _clockText.text = (manager.IsThirdDay || manager.IsFifthDay) ? CLocale.Get("ui.business.waiting_for_tutorial_serving", "튜토리얼 서빙 대기") : CLocale.Get("ui.business.waiting_for_first_drink", "첫 서빙 대기");
            else if (closingSecond >= 0) _clockText.SetText(CLocale.Get("ui.business.closing_in_0_s", "정리 {0}초"), closingSecond);
            else _clockText.text = closing ? CLocale.Get("ui.business.closing_up", "마감 정리") : CLocale.Get("ui.business.open", "영업 중");
        }

        _businessClock.SetValue(manager.BusinessProgress, closing ? _clockActiveColor : _clockReadyColor);

        bool feverUnlocked = manager.IsFeverUnlocked;
        if (_feverClockCard.gameObject.activeSelf != feverUnlocked)
            _feverClockCard.gameObject.SetActive(feverUnlocked);
        bool active = manager.IsFeverActive;
        bool ready = manager.CanActivateFever;
        SetFeverButtonReady(ready && !_otter.IsHallModalOpen && !CAudioSettingsUI.BlocksGameplayInput);
        if (!feverUnlocked) return;

        int state = active ? 2 : ready ? 1 : closing ? 3 : 0;
        int value = active ? Mathf.CeilToInt(manager.FeverTimeLeft) : Mathf.RoundToInt(manager.FeverProgress * 10000f);
        if (_displayedFeverState != state || _displayedFeverValue != value)
        {
            _displayedFeverState = state;
            _displayedFeverValue = value;
            if (active) _feverText.SetText(CLocale.Get("ui.business.fever_0_s_n_1_g_per_drink", "피버 {0}초\n잔당 +{1} G"), value, manager.FeverTip);
            else if (ready) _feverText.text = CLocale.Get("ui.business.start_fever", "피버 시작!");
            else if (closing) _feverText.text = CLocale.Get("ui.business.no_new_orders", "신규 주문 마감");
            else _feverText.text = string.Format(CLocale.Get("ui.business.fever_0_0", "피버 {0:0.##}%"), value / 100f);

            _feverText.color = active ? _clockActiveColor : _feverIdleColor;
        }

        _feverClock.SetValue(manager.FeverProgress, active || ready ? _clockActiveColor : _clockReadyColor);
        RefreshFeverBurst(manager, active);
    }

    private void BindFeverButton()
    {
        _feverButtonBackground = _feverClockCard.GetComponent<Image>();
        if (_feverButtonBackground == null) return;
        _feverBackgroundColor = _feverButtonBackground.color;
        _feverButton = _feverClockCard.GetComponent<Button>();
        if (_feverButton == null) _feverButton = _feverClockCard.gameObject.AddComponent<Button>();
        _feverButton.targetGraphic = _feverButtonBackground;
        _feverButton.transition = Selectable.Transition.None;
        _feverButton.navigation = new Navigation { mode = Navigation.Mode.None };
        _feverButton.onClick.AddListener(() =>
        {
            if (!_otter.IsHallModalOpen && !CAudioSettingsUI.BlocksGameplayInput)
                CGameManager.Instance?.TryActivateFever();
        });
        SetFeverButtonReady(false);
    }

    private void SetFeverButtonReady(bool ready)
    {
        if (_feverButton == null || _feverButton.interactable == ready) return;
        _feverButton.interactable = ready;
        _feverButtonBackground.raycastTarget = ready;
        _feverButtonBackground.color = ready ? new Color32(255, 220, 151, 255) : _feverBackgroundColor;
    }

    private Vector2 _clockPosition;
    private Vector2 _feverPosition;
    private Vector2 _balancePosition;
    private Vector2 _dayPosition;
    private Vector3 _clockScale;
    private Vector3 _balanceScale;
    private Vector3 _dayScale;
    private Vector3 _feverGaugeScale;
    private Color _feverIdleColor;

    private void ReadHudLayout()
    {
        var clocks = (RectTransform)_openPanel.transform;
        var balance = (RectTransform)_balanceText.transform.parent;
        var day = (RectTransform)_dayLabel.transform.parent;
        _clockPosition = clocks.anchoredPosition;
        _clockScale = clocks.localScale;
        _feverPosition = _feverClockCard.anchoredPosition;
        _balancePosition = balance.anchoredPosition;
        _dayPosition = day.anchoredPosition;
        _balanceScale = balance.localScale;
        _dayScale = day.localScale;
        _feverGaugeScale = _feverClock.rectTransform.localScale;
        _feverIdleColor = _feverText.color;
    }

    private void LayoutClockCards()
    {
        var root = (RectTransform)_openPanel.transform;
        var safe = (RectTransform)root.parent;
        var balance = (RectTransform)_balanceText.transform.parent;
        float rightLimit = safe.rect.width + balance.anchoredPosition.x - balance.rect.width * balance.localScale.x;
        float businessRight = _businessClockCard.anchoredPosition.x + _businessClockCard.rect.width * _businessClockCard.localScale.x;
        float feverWidth = _feverClockCard.rect.width * _feverClockCard.localScale.x;
        float rowWidth = Mathf.Max(businessRight, _feverPosition.x + feverWidth) * _clockScale.x;
        bool stack = safe.rect.width < _stackClocksBelowWidth || safe.rect.width < safe.rect.height * 1.45f
            || _clockPosition.x + rowWidth + _clockCardGap > rightLimit;
        Vector2 position = _clockPosition;
        Vector2 feverPosition = _feverPosition;
        float width = rowWidth;

        if (stack)
        {
            feverPosition = _businessClockCard.anchoredPosition
                - Vector2.up * (_businessClockCard.rect.height * _businessClockCard.localScale.y + _clockCardGap);
            width = Mathf.Max(businessRight, feverPosition.x + feverWidth) * _clockScale.x;
            if (position.x + width + _clockCardGap > rightLimit)
            {
                // 설정 버튼 아래에서 카드와 배지가 사용할 가로 공간을 확보.
                position.x = 24f;
                position.y -= CCafeSecondaryButton.Size.y * HudScale + _clockCardGap;
            }
        }

        if (root.anchoredPosition != position) root.anchoredPosition = position;
        if (_feverClockCard.anchoredPosition != feverPosition) _feverClockCard.anchoredPosition = feverPosition;
        SetHudScale(root, _clockScale, Mathf.Clamp01((rightLimit - position.x - _clockCardGap)
            / Mathf.Max(1f, width)));
    }

    private static void SetHudScale(RectTransform rect, Vector3 original, float factor)
    {
        Vector3 scale = new Vector3(original.x * factor, original.y * factor, original.z);
        if (rect.localScale != scale) rect.localScale = scale;
    }

    private void CreateFeverSparks()
    {
        for (int i = 0; i < _feverSparks.Length; i++)
        {
            var spark = new GameObject("Fever Spark", typeof(Image)).GetComponent<Image>();
            spark.rectTransform.SetParent(_feverClock.rectTransform, false);
            spark.rectTransform.anchorMin = spark.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            spark.raycastTarget = false;
            spark.gameObject.SetActive(false);
            _feverSparks[i] = spark;
        }
    }

    private void RefreshFeverBurst(CGameManager manager, bool active)
    {
        float elapsed = (float)(Time.timeAsDouble - manager.FeverStartedAt);
        bool show = active && elapsed < FeverBurstDuration;
        float t = show ? Mathf.Clamp01(elapsed / FeverBurstDuration) : 1f;
        float fade = (1f - t) * (1f - t);
        float scale = 1f + 0.18f * fade;
        SetHudScale(_feverClock.rectTransform, _feverGaugeScale, scale);
        for (int i = 0; i < _feverSparks.Length; i++)
        {
            Image spark = _feverSparks[i];
            if (spark.gameObject.activeSelf != show) spark.gameObject.SetActive(show);
            if (!show) continue;

            float angle = (i + 0.5f) * (2f * Mathf.PI / _feverSparks.Length);
            Vector2 direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            spark.rectTransform.anchoredPosition = direction * Mathf.Lerp(29f, 50f, 1f - fade);
            spark.rectTransform.localEulerAngles = new Vector3(0f, 0f, 45f + 40f * t);
            spark.rectTransform.sizeDelta = Vector2.one * Mathf.Lerp(3f, 8f, fade);
            spark.color = new Color(_feverSparkColor.r, _feverSparkColor.g, _feverSparkColor.b, fade);
        }
    }

    private void OnApplicationFocus(bool hasFocus)
    {
        if (!hasFocus) ResetHallSticks();
    }

    private void OnApplicationPause(bool paused)
    {
        if (paused) ResetHallSticks();
    }

    private void ResetHallSticks() => _floatingMoveStick?.Cancel();

    private void FitMobileSafeArea(Rect safe, Vector2 size)
    {
        if (size.x <= 0f || size.y <= 0f || safe.width <= 0f) return;

        Vector2 min = safe.min / size;
        Vector2 max = safe.max / size;
        if (_mobileSafeArea.anchorMin != min) _mobileSafeArea.anchorMin = min;
        if (_mobileSafeArea.anchorMax != max) _mobileSafeArea.anchorMax = max;
    }

}

internal static class CCafeSecondaryButton
{
    public static readonly Vector2 Size = new Vector2(174f, 53f);
    public static readonly Color Ink = new Color32(77, 46, 30, 255);

    public static void ApplySurface(Image image)
    {
        if (image == null) return;
        Sprite sprite = Resources.Load<Sprite>("Images/Settings/Panel");
        if (sprite != null) image.sprite = sprite;
        image.type = image.sprite != null && image.sprite.border != Vector4.zero
            ? Image.Type.Sliced : Image.Type.Simple;
        image.pixelsPerUnitMultiplier = 1f;
        image.color = image.sprite != null ? Color.white : new Color32(255, 239, 207, 255);
    }

    public static void ApplyLabel(TextMeshProUGUI label)
    {
        if (label == null) return;
        label.enableAutoSizing = false;
        label.fontSize = 24f;
        label.alignment = TextAlignmentOptions.Midline;
        label.color = Ink;
    }
}
