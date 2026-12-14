using TMPro;
using UnityEngine;
using UnityEngine.InputSystem.Controls;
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
    private static readonly Color FeverReadyColor = new Color32(52, 124, 109, 255);
    private static readonly Color FeverActiveColor = new Color32(177, 91, 31, 255);
    private static readonly Color FeverSparkColor = new Color32(255, 205, 118, 255);

    public CCafeMenuUI Menu { get; private set; }
    public CCafeUpgradeUI Upgrades { get; private set; }

    private Button _upgradeButton;
    private CCafeOpeningTutorialUI _openingTutorial;
    private CCafeOtter _otter;
    private CShootingManager _shooting;
    private CCustomerOrderManager _orders;
    private CCafeTutorialPointerUI _tutorialPointer;
    private Button _installationButton;
    private TextMeshProUGUI _installationLabel;
    private bool _displayedMachineSetup;
    private bool _displayedWaitingForTutorialServe;
    private int _displayedClosingSecond = -1;
    private TextMeshProUGUI _dayLabel;
    private int _displayedDay = -1;
    private EBusinessState? _displayedDayState;

    private TextMeshProUGUI _balanceText;
    private TextMeshProUGUI _feverText;
    private CClockGauge _businessClock;
    private CClockGauge _feverClock;
    private readonly Image[] _feverSparks = new Image[6];
    private const float FeverBurstDuration = 0.55f;
    private bool? _displayedClosing;
    private int _displayedFeverTip = -1;
    private int _displayedFeverCombo = -1;
    private int _displayedBalance = -1;
    private int _displayedCount = -1;
    private EBusinessState _displayedState;
    private bool _displayedMobile;

    public Vector2 MoveStick => ReadStick(_moveStick);
    public bool IsStoryUnlockPending => _openingTutorial?.IsStoryUnlockPending == true;

    public void Bind(CCafeOtter otter, CShootingManager shooting, CCustomerOrderManager orders)
    {
        _otter = otter;
        _shooting = shooting;
        _orders = orders;
        _orders?.BindShooting(shooting);
        EnsureBalanceDisplay();
        CreateClockDisplays();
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
        _openingTutorial = new CCafeOpeningTutorialUI(overlayRoot, _progressText.font);
        _tutorialPointer = new CCafeTutorialPointerUI(overlayRoot, _progressText.font, orders);
        CreateDayLabel(overlayRoot);
        CreateInstallationButton(overlayRoot, otter);
        if (_mobileSafeArea != null)
        {
            ((RectTransform)_startButton.transform).SetParent(overlayRoot, false);
            if (_hallSticks != null) ((RectTransform)_hallSticks.transform).SetParent(overlayRoot, false);
        }
        _upgradeButton = CCafeUpgradeUI.CreateEntry(overlayRoot, _progressText.font, otter.TryOpenUpgradeMenu);

        StyleStartButton();
        _startButton.onClick.AddListener(PlayClick);
        _startButton.onClick.AddListener(otter.TryStartBusiness);
        _resetCupButton.onClick.AddListener(PlayClick);
        _resetCupButton.onClick.AddListener(shooting.ResetFromUI);
        if (_debugCloseButton != null)
        {
            _debugCloseButton.onClick.AddListener(PlayClick);
            _debugCloseButton.onClick.AddListener(() => DebugCloseBusiness(shooting));
        }
        Refresh();
    }

    public void OpenMenu()
    {
        if (_hallSticks.activeSelf) ResetMoveStick();
        Menu?.BeginSelection(_orders);
    }

    public void OpenUpgrades()
    {
        if (_hallSticks.activeSelf) ResetMoveStick();
        PlayClick();
        Upgrades?.Open();
    }

    private static void PlayClick() => CSoundManager.Instance?.PlaySE(EEffectSound.UIClick);

    private void DebugCloseBusiness(CShootingManager shooting)
    {
        CGameManager manager = CGameManager.Instance;
        if (!Debug.isDebugBuild || manager == null || manager.BusinessState != EBusinessState.Open) return;

        // 디버그로 영업을 끝낼 때 날아가는 컵과 담긴 재료를 초기화
        shooting.ResetFromUI();
        manager.CloseBusiness();
        Refresh();
    }

    private void Update() => Refresh();

    private void LateUpdate()
    {
        _openingTutorial?.PlaceHallDialogue(_otter, (RectTransform)_startButton.transform);
        if (_tutorialPointer == null) return;
        var manager = CGameManager.Instance;
        bool clear = !_otter.IsHallModalOpen && !CAudioSettingsUI.BlocksGameplayInput;
        RectTransform buttonHint = null;
        if (manager != null && clear && _openingTutorial.IsDialogueVisible)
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
        bool hallModal = Menu?.IsOpen == true || Upgrades?.IsOpen == true;
        _openingTutorial?.RefreshStoryUnlock(_otter != null && _otter.CanInstallMachines,
            hallModal || CAudioSettingsUI.BlocksGameplayInput, _progressText.font);
        hallModal |= IsStoryUnlockPending;
        bool installing = _otter != null && _otter.IsInstallingMachines;
        bool preparingWater = _otter != null && _otter.IsPreparingWater;
        bool preparingMilk = _otter != null && _otter.IsPreparingMilk;
        RefreshInstallationButton(manager, installing, hallModal);
        LayoutHud(mobile, installing);
        _openingTutorial?.Refresh(manager, hallModal || (installing && !preparingWater && !preparingMilk)
            || CAudioSettingsUI.BlocksGameplayInput, preparingWater, _otter != null && _otter.CanStartSecondDay,
            mobile, preparingMilk, preparingMilk && _shooting.GetOpeningMilkSlot() != null);
        if (_dayLabel != null && (_displayedDay != manager.CurrentDay || _displayedDayState != manager.BusinessState))
        {
            _displayedDay = manager.CurrentDay;
            _displayedDayState = manager.BusinessState;
            _dayLabel.text = $"{manager.CurrentDay}일차 {(manager.BusinessState == EBusinessState.Open ? "낮" : "밤")}";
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

        if (manager.BusinessState == EBusinessState.Open) RefreshBusinessClock(manager);

        if (_displayedCount == manager.ServedOrders && _displayedState == manager.BusinessState
            && _displayedMobile == mobile && _displayedMachineSetup == installing) return;

        _displayedState = manager.BusinessState;
        _displayedCount = manager.ServedOrders;
        _displayedMobile = mobile;
        _displayedMachineSetup = installing;
        bool open = _displayedState == EBusinessState.Open;
        _openPanel.SetActive(open);
        _closedPanel.SetActive(!open && !installing);
        _keyboardKeycap.SetActive(!mobile);
        if (_hallSticks.activeSelf && (!mobile || open || installing)) ResetMoveStick();
        _hallSticks.SetActive(mobile && !open && !installing);
        _resetCupButton.gameObject.SetActive(mobile && open);
        if (_debugCloseButton != null) _debugCloseButton.gameObject.SetActive(Debug.isDebugBuild && open);
        _progressText.SetText("서빙 {0}잔", _displayedCount);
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

            string caption = installing ? "홀로 돌아가기" : "기계 관리";
            if (_installationLabel.text != caption) _installationLabel.text = caption;
        }

        _startButton.interactable = (!manager.IsPreparingSecondDay || _otter.CanStartSecondDay)
            && !manager.NeedsOpeningMilkSetup;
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
        foreach (TextMeshProUGUI label in _startButton.GetComponentsInChildren<TextMeshProUGUI>(true))
            label.color = HUDInk;

        if (_startButton.transform.Find("Start Label") is RectTransform labelRect
            && labelRect.TryGetComponent(out TextMeshProUGUI title))
        {
            title.fontSize *= 1.25f;
            title.alignment = TextAlignmentOptions.Midline;
            labelRect.anchorMin = labelRect.anchorMax = labelRect.pivot = Vector2.one * 0.5f;
            labelRect.anchoredPosition = Vector2.zero;
            labelRect.sizeDelta = new Vector2(152f, 52f);
        }

        if (_keyboardKeycap != null && _keyboardKeycap.transform is RectTransform keycap)
            keycap.anchoredPosition = new Vector2(-101f, 0f);
        if (_startButton.transform.Find("Cafe Icon") is RectTransform cafeIcon)
            cafeIcon.anchoredPosition = new Vector2(101f, 0f);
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
        float badgeScale = Mathf.Min(HudScale, Mathf.Max(0.6f, (safe.rect.width * 0.33f - edge) / balance.rect.width));
        balance.localScale = day.localScale = Vector3.one * badgeScale;
        balance.anchoredPosition = new Vector2(-edge, -26f);
        day.anchoredPosition = new Vector2(-edge, -36f - balance.rect.height * badgeScale);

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
            debug.localScale = Vector3.one * scale;
            debug.anchoredPosition = new Vector2(-edge, day.anchoredPosition.y - day.rect.height * badgeScale - 12f);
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
            if (waiting) _clockText.text = "첫 서빙 대기";
            else if (closingSecond >= 0) _clockText.SetText("정리 {0}초", closingSecond);
            else _clockText.text = closing ? "마감 정리" : "영업 중";
        }

        _businessClock.SetValue(manager.BusinessProgress, closing ? FeverActiveColor : FeverReadyColor);

        bool feverUnlocked = manager.IsFeverUnlocked;
        if (_feverClock.gameObject.activeSelf != feverUnlocked) _feverClock.gameObject.SetActive(feverUnlocked);
        if (_feverText.gameObject.activeSelf != feverUnlocked) _feverText.gameObject.SetActive(feverUnlocked);
        if (!feverUnlocked) return;

        int combo = manager.FeverCombo;
        int tip = combo > 0 ? manager.FeverTip : -1;
        if (closingChanged || _displayedFeverTip != tip || _displayedFeverCombo != combo)
        {
            _displayedFeverTip = tip;
            _displayedFeverCombo = combo;
            if (combo > 0) _feverText.SetText("피버! {0} 콤보\n다음 팁 +{1} G", combo, tip);
            else if (closing) _feverText.text = "신규 주문 마감";
            else _feverText.text = "피버 준비";

            _feverText.color = tip >= 0 ? FeverActiveColor : HUDInk;
        }

        _feverClock.SetValue(manager.FeverProgress, combo > 0 ? FeverActiveColor : FeverReadyColor);
        RefreshFeverBurst(manager, combo > 0);
    }

    private void CreateClockDisplays()
    {
        Image background = _openPanel.GetComponent<Image>();
        Sprite sprite = Resources.Load<Sprite>("Images/Settings/Panel");
        if (background != null && sprite != null)
        {
            background.sprite = sprite;
            background.type = sprite.border != Vector4.zero ? Image.Type.Sliced : Image.Type.Simple;
            background.pixelsPerUnitMultiplier = 2.8f;
            background.color = Color.white;
            background.raycastTarget = false;
            _clockText.color = HUDInk;
            _progressText.color = HUDInk;
        }

        _businessClock = CreateClock("Business Gauge", new Vector2(-238f, 0f));
        _feverClock = CreateClock("Fever Gauge", new Vector2(24f, 0f));
        CreateFeverSparks();

        PlaceFeverElement(_clockText.rectTransform, new Vector2(-124f, 17f), new Vector2(166f, 40f));
        PlaceFeverElement(_progressText.rectTransform, new Vector2(-124f, -20f), new Vector2(166f, 34f));

        _feverText = new GameObject("Fever Status", typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
        _feverText.font = _progressText.font;
        _feverText.fontSize = 25;
        _feverText.alignment = TextAlignmentOptions.Center;
        _feverText.raycastTarget = false;
        PlaceFeverElement(_feverText.rectTransform, new Vector2(166f, 0f), new Vector2(214f, 70f));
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
        _feverClock.rectTransform.localScale = new Vector3(scale, scale, 1f);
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
            spark.color = new Color(FeverSparkColor.r, FeverSparkColor.g, FeverSparkColor.b, fade);
        }
    }

    private CClockGauge CreateClock(string objectName, Vector2 position)
    {
        var gauge = new GameObject(objectName, typeof(CClockGauge)).GetComponent<CClockGauge>();
        gauge.raycastTarget = false;
        PlaceFeverElement(gauge.rectTransform, position, new Vector2(60f, 60f));
        return gauge;
    }

    private void PlaceFeverElement(RectTransform rect, Vector2 position, Vector2 size)
    {
        rect.SetParent(_openPanel.transform, false);
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
    }

    private void CreateDayLabel(RectTransform parent)
    {
        var badge = new GameObject("Current Day", typeof(Image)).GetComponent<Image>();
        badge.rectTransform.SetParent(parent, false);
        badge.rectTransform.anchorMin = badge.rectTransform.anchorMax = new Vector2(1f, 1f);
        badge.rectTransform.pivot = Vector2.one;
        badge.rectTransform.anchoredPosition = new Vector2(-80f, -176f);
        badge.rectTransform.sizeDelta = new Vector2(132f, 38f);
        badge.sprite = Resources.Load<Sprite>("Images/Balance/Badge");
        badge.type = badge.sprite != null && badge.sprite.border != Vector4.zero ? Image.Type.Sliced : Image.Type.Simple;
        badge.color = badge.sprite != null ? Color.white : new Color32(255, 239, 207, 255);
        badge.raycastTarget = false;

        _dayLabel = new GameObject("Day Label", typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
        _dayLabel.rectTransform.SetParent(badge.rectTransform, false);
        _dayLabel.rectTransform.anchorMin = Vector2.zero;
        _dayLabel.rectTransform.anchorMax = Vector2.one;
        _dayLabel.rectTransform.offsetMin = _dayLabel.rectTransform.offsetMax = Vector2.zero;
        _dayLabel.font = _progressText.font;
        _dayLabel.fontSize = 21f;
        _dayLabel.color = HUDInk;
        _dayLabel.alignment = TextAlignmentOptions.Center;
        _dayLabel.raycastTarget = false;
    }

    private void EnsureBalanceDisplay()
    {
        if (_balanceText != null) return;

        var badge = new GameObject("Balance Badge", typeof(RectTransform), typeof(Image));
        badge.layer = gameObject.layer;
        RectTransform badgeRect = (RectTransform)badge.transform;
        badgeRect.SetParent(_mobileSafeArea != null ? _mobileSafeArea : transform, false);
        badgeRect.anchorMin = badgeRect.anchorMax = badgeRect.pivot = Vector2.one;
        badgeRect.anchoredPosition = new Vector2(-80f, -120f);
        badgeRect.sizeDelta = new Vector2(184f, 54f);

        Image background = badge.GetComponent<Image>();
        background.sprite = Resources.Load<Sprite>("Images/Balance/Badge");
        if (background.sprite != null && background.sprite.border != Vector4.zero)
            background.type = Image.Type.Sliced;
        if (background.sprite == null)
            background.sprite = Resources.Load<Sprite>("Images/Title/StartButtonBlank");
        if (background.sprite == null)
            background.color = new Color32(255, 238, 204, 255);
        background.raycastTarget = false;

        Sprite coinSprite = Resources.Load<Sprite>("Images/Balance/Coin");
        if (coinSprite != null)
        {
            var coin = new GameObject("Coin", typeof(RectTransform), typeof(Image));
            coin.layer = badge.layer;
            RectTransform coinRect = (RectTransform)coin.transform;
            coinRect.SetParent(badgeRect, false);
            coinRect.anchorMin = coinRect.anchorMax = new Vector2(0f, 0.5f);
            coinRect.anchoredPosition = new Vector2(28f, 0f);
            coinRect.sizeDelta = new Vector2(32f, 32f);
            Image icon = coin.GetComponent<Image>();
            icon.sprite = coinSprite;
            icon.preserveAspect = true;
            icon.raycastTarget = false;
        }

        var label = new GameObject("Balance Amount", typeof(RectTransform), typeof(TextMeshProUGUI));
        label.layer = badge.layer;
        RectTransform labelRect = (RectTransform)label.transform;
        labelRect.SetParent(badgeRect, false);
        labelRect.anchorMin = Vector2.zero;
        labelRect.anchorMax = Vector2.one;
        labelRect.offsetMin = new Vector2(coinSprite != null ? 52f : 10f, 5f);
        labelRect.offsetMax = new Vector2(-12f, -5f);
        _balanceText = label.GetComponent<TextMeshProUGUI>();
        _balanceText.font = _progressText.font;
        _balanceText.fontSize = 26;
        _balanceText.fontStyle = FontStyles.Bold;
        _balanceText.enableAutoSizing = true;
        _balanceText.fontSizeMin = 16;
        _balanceText.fontSizeMax = 26;
        _balanceText.alignment = TextAlignmentOptions.Center;
        _balanceText.color = new Color32(77, 46, 30, 255);
        _balanceText.raycastTarget = false;
    }

    private void OnApplicationFocus(bool hasFocus)
    {
        if (!hasFocus && _hallSticks.activeSelf) ResetMoveStick();
    }

    private void OnApplicationPause(bool paused)
    {
        if (paused && _hallSticks.activeSelf) ResetMoveStick();
    }

    private void ResetMoveStick()
    {
        // 스틱을 잡은 채 작업대로 들어가거나 앱을 나가면 가운데로 되돌림
        _moveStick.OnPointerUp(null);
    }

    private void FitMobileSafeArea(Rect safe, Vector2 size)
    {
        if (size.x <= 0f || size.y <= 0f || safe.width <= 0f) return;

        Vector2 min = safe.min / size;
        Vector2 max = safe.max / size;
        if (_mobileSafeArea.anchorMin != min) _mobileSafeArea.anchorMin = min;
        if (_mobileSafeArea.anchorMax != max) _mobileSafeArea.anchorMax = max;
    }

    private static Vector2 ReadStick(OnScreenStick stick)
    {
        // Unity가 이 스틱에 연결해준 가상 게임패드의 축을 그대로 읽음
        return stick != null && stick.isActiveAndEnabled && stick.control is Vector2Control axis
            ? axis.ReadValue()
            : Vector2.zero;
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
