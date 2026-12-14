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

    private static readonly Color HUDInk = new Color32(77, 46, 30, 255);
    private static readonly Color FeverReadyColor = new Color32(52, 124, 109, 255);
    private static readonly Color FeverActiveColor = new Color32(177, 91, 31, 255);
    private static readonly Color FeverSparkColor = new Color32(255, 205, 118, 255);

    public CCafeMenuUI Menu { get; private set; }
    public CCafeUpgradeUI Upgrades { get; private set; }

    private Button _upgradeButton;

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

    public void Bind(CCafeOtter otter, CShootingManager shooting)
    {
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
        _upgradeButton = CCafeUpgradeUI.CreateEntry(overlayRoot, _progressText.font, otter.TryOpenUpgradeMenu);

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
        Menu?.BeginSelection();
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

    private void Refresh()
    {
        CGameManager manager = CGameManager.Instance;
        if (manager == null) return;

        bool mobile = UnityEngine.Device.Application.isMobilePlatform;
        if (mobile)
        {
            FitMobileSafeArea(UnityEngine.Device.Screen.safeArea,
                new Vector2(UnityEngine.Device.Screen.width, UnityEngine.Device.Screen.height));
        }
        Menu?.RefreshLayout();
        Upgrades?.RefreshLayout();
        if (_upgradeButton != null)
        {
            bool show = manager.BusinessState == EBusinessState.Closed && Menu?.IsOpen != true && Upgrades?.IsOpen != true;
            if (_upgradeButton.gameObject.activeSelf != show) _upgradeButton.gameObject.SetActive(show);
        }
        if (_balanceText != null && _displayedBalance != manager.Balance)
        {
            _displayedBalance = manager.Balance;
            _balanceText.text = _displayedBalance.ToString("N0", System.Globalization.CultureInfo.InvariantCulture) + " G";
        }

        if (manager.BusinessState == EBusinessState.Open) RefreshBusinessClock(manager);

        if (_displayedCount == manager.ServedOrders && _displayedState == manager.BusinessState
            && _displayedMobile == mobile) return;

        _displayedState = manager.BusinessState;
        _displayedCount = manager.ServedOrders;
        _displayedMobile = mobile;
        bool open = _displayedState == EBusinessState.Open;
        _openPanel.SetActive(open);
        _closedPanel.SetActive(!open);
        _keyboardKeycap.SetActive(!mobile);
        if (_hallSticks.activeSelf && (!mobile || open)) ResetMoveStick();
        _hallSticks.SetActive(mobile && !open);
        _resetCupButton.gameObject.SetActive(mobile && open);
        if (_debugCloseButton != null) _debugCloseButton.gameObject.SetActive(Debug.isDebugBuild && open);
        _progressText.SetText("서빙 {0}잔", _displayedCount);
    }

    private void RefreshBusinessClock(CGameManager manager)
    {
        bool closing = manager.IsClosing;
        bool closingChanged = _displayedClosing != closing;
        if (closingChanged)
        {
            _displayedClosing = closing;
            _clockText.text = closing ? "마감 정리" : "영업 중";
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
