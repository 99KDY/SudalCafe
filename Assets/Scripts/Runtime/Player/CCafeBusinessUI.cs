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
    [SerializeField] private Image[] _cupIcons;
    [SerializeField] private GameObject _keyboardKeycap;
    [SerializeField] private RectTransform _mobileSafeArea;
    [SerializeField] private GameObject _hallSticks;
    [SerializeField] private OnScreenStick _moveStick;
    [SerializeField] private Button _resetCupButton;
    [SerializeField] private Button _debugCloseButton;

    private static readonly Color FilledCup = new Color32(255, 205, 118, 255);
    private static readonly Color EmptyCup = new Color32(221, 213, 189, 104);

    public CCafeMenuUI Menu { get; private set; }

    private TextMeshProUGUI _balanceText;
    private int _displayedBalance = -1;
    private int _displayedCount = -1;
    private EBusinessState _displayedState;
    private bool _displayedMobile;

    public Vector2 MoveStick => ReadStick(_moveStick);

    public void Bind(CCafeOtter otter, CShootingManager shooting)
    {
        EnsureBalanceDisplay();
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
        if (_balanceText != null && _displayedBalance != manager.Balance)
        {
            _displayedBalance = manager.Balance;
            _balanceText.text = _displayedBalance.ToString("N0", System.Globalization.CultureInfo.InvariantCulture) + " G";
        }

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
        _progressText.text = _displayedCount + " / " + CGameManager.OrderGoal;
        for (int i = 0; i < _cupIcons.Length; i++)
        {
            _cupIcons[i].color = i < _displayedCount ? FilledCup : EmptyCup;
        }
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
