using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public enum EBusinessState
{
    Closed,
    Open,
}

public enum ECafeUpgrade
{
    Tray,
    Customers,
    Fever,
    PathGuide,
    DrinkPrice,
}

public class CGameManager : MonoBehaviour
{
    public const int FeverGoal = 3;
    public const int OpeningEspressoId = 1;
    public const int OpeningAmericanoId = 3;
    public const EMachineAvailable OpeningMachines = EMachineAvailable.Coffee | EMachineAvailable.Water;
    public const int StartingBalance = 10_000; // 테스트용 시작 자금

    [SerializeField] private EMachineAvailable _availableMachine = EMachineAvailable.None;
    [SerializeField] private bool _useOpeningTutorial;
    [Header("영업 시간")]
    [SerializeField, Min(1f)] private float _firstDayDuration = 60f;
    [SerializeField, Min(1f)] private float _secondDayDuration = 90f;
    [SerializeField, Min(1f)] private float _thirdDayDuration = 120f;
    [SerializeField, Min(1f)] private float _businessDuration = 180f;
    [SerializeField, Min(0f)] private float _closingDuration = 15f;

    [Header("피버")]
    [SerializeField, Min(1f)] private float _feverChargeGrace = 15f;
    [SerializeField, Min(1f)] private float _feverChargeDecayInterval = 5f;
    [SerializeField, Min(1f)] private float _initialFeverWindow = 20f;
    [SerializeField] private int[] _feverTips = { 3, 4, 5, 7, 9, 11, 15 };
    [SerializeField, Min(0.01f)] private float _feverDrainStep = 0.25f;
    [SerializeField, Min(1f)] private float _feverWindowFloor = 10f;

    private CCafeUpgradeCatalogSO _upgradeCatalog;

    // 현재 소지금과 같은 범위로 유지합니다. 영업일이 바뀌어도 유지되며 앱 재시작 시 초기화됩니다.
    private readonly int[] _upgradeLevels = new int[CCafeUpgradeCatalogSO.UpgradeCount];

    private HashSet<CDrinkSO> _dailyMenu;
    private double _orderDeadline;
    private double _closeDeadline;
    private double _feverFirstDecayAt;
    private double _feverDeadline;
    private int _feverStreak;
    private int _feverServed;
    private bool _openingWaterPlaced;
    private bool _openingMilkPlaced;

    public static CGameManager Instance { get; private set; }
    public EBusinessState BusinessState { get; private set; }
    public int CurrentDay { get; private set; }
    public bool IsOpeningNight => _useOpeningTutorial && CurrentDay == 0 && BusinessState == EBusinessState.Closed;
    public bool IsOpeningDay => _useOpeningTutorial && CurrentDay == 1 && BusinessState == EBusinessState.Open;
    public bool IsPreparingSecondDay => _useOpeningTutorial && CurrentDay == 1 && BusinessState == EBusinessState.Closed;
    public bool NeedsOpeningWaterSetup => IsPreparingSecondDay && !_openingWaterPlaced;
    public bool IsPreparingThirdDay => _useOpeningTutorial && CurrentDay == 2 && BusinessState == EBusinessState.Closed;
    public bool NeedsOpeningMilkSetup => IsPreparingThirdDay && !_openingMilkPlaced;
    public bool IsSecondDay => _useOpeningTutorial && CurrentDay == 2 && BusinessState == EBusinessState.Open;
    public bool IsWaitingForTutorialServe => TutorialDrinkId >= 0;
    public bool UsesStoryProgression => _useOpeningTutorial;
    public int CompletedStoryDays => Mathf.Max(0, CurrentDay - (BusinessState == EBusinessState.Open ? 1 : 0));
    public bool AreUpgradesUnlocked => !_useOpeningTutorial || CompletedStoryDays >= 3;
    public EMachineAvailable AvailableMachines => !_useOpeningTutorial || CompletedStoryDays >= 3
        ? _availableMachine
        : CompletedStoryDays switch
        {
            0 => EMachineAvailable.Coffee,
            1 => OpeningMachines,
            _ => OpeningMachines | EMachineAvailable.Milk
        };
    private float ActiveBusinessDuration => Mathf.Max(1f, CurrentDay switch
    {
        1 when IsOpeningDay => _firstDayDuration,
        2 => _secondDayDuration,
        3 => _thirdDayDuration,
        _ => _businessDuration
    });
    public int ServedOrders { get; private set; }
    public int DailyRevenue { get; private set; }
    public int Balance { get; private set; } = StartingBalance;

    public int TrayCapacity => GetUpgradeValue(ECafeUpgrade.Tray, GetUpgradeLevel(ECafeUpgrade.Tray));
    public int CustomerCapacity => GetUpgradeValue(ECafeUpgrade.Customers, GetUpgradeLevel(ECafeUpgrade.Customers));
    public int PreviewBounces => GetUpgradeValue(ECafeUpgrade.PathGuide, GetUpgradeLevel(ECafeUpgrade.PathGuide));
    public int FeverMaxTip => GetUpgradeValue(ECafeUpgrade.Fever, GetUpgradeLevel(ECafeUpgrade.Fever));
    public bool IsFeverUnlocked => FeverMaxTip > 0;

    public bool IsTakingOrders => BusinessState == EBusinessState.Open && (IsWaitingForTutorialServe || Time.timeAsDouble < _orderDeadline);
    public bool CanServeOrders => BusinessState == EBusinessState.Open && (IsWaitingForTutorialServe || Time.timeAsDouble < _closeDeadline);
    public bool IsClosing => BusinessState == EBusinessState.Open && !IsTakingOrders;
    public float BusinessTimeLeft => IsWaitingForTutorialServe ? ActiveBusinessDuration
        : TimeLeft(IsClosing ? _closeDeadline : _orderDeadline);
    public float FeverTimeLeft => TimeLeft(_feverDeadline);
    public double FeverStartedAt { get; private set; }
    public int FeverCombo => FeverTimeLeft > 0f ? FeverGoal + _feverServed : 0;
    public int FeverStreak => IsFeverUnlocked && IsTakingOrders ? GetFeverCharge(Time.timeAsDouble) : 0;
    public float BusinessProgress => Mathf.Clamp01(BusinessTimeLeft /
        (IsClosing ? Mathf.Max(0.01f, _closingDuration) : ActiveBusinessDuration));
    public float FeverProgress => FeverTimeLeft > 0f
        ? Mathf.Clamp01(FeverTimeLeft / FeverWindow)
        : FeverStreak / (float)FeverGoal;
    public int FeverTip => IsFeverUnlocked && _feverTips != null && _feverTips.Length > 0
        ? Mathf.Clamp(_feverTips[Mathf.Min(_feverServed, _feverTips.Length - 1)], 0, FeverMaxTip)
        : 0;

    // 같은 크기의 게이지를 더 빠르게 소모하도록, 리필할 때마다 실제 제한 시간을 줄임.
    private float FeverWindow
    {
        get
        {
            float duration = Mathf.Max(1f, _initialFeverWindow);
            float minimum = Mathf.Clamp(_feverWindowFloor, 1f, duration);
            return Mathf.Max(minimum, duration / (1f + _feverServed * Mathf.Max(0.01f, _feverDrainStep)));
        }
    }

    private static float TimeLeft(double deadline) => Mathf.Max(0f, (float)(deadline - Time.timeAsDouble));

    private void Awake()
    {
        if (Instance == null)
        {
            _upgradeCatalog = Resources.Load<CCafeUpgradeCatalogSO>(CCafeUpgradeCatalogSO.ResourcePath);
            if (_upgradeCatalog == null) Debug.LogError("업그레이드 설정을 찾을 수 없습니다.", this);
            Instance = this;
            DontDestroyOnLoad(gameObject);
        }
        else
        {
            Destroy(gameObject);
        }
    }
    private void Start()
    {
        // 업그레이드 상점이 붙기 전까지 기계와 강화 조건을 모두 열어둠.
        _availableMachine = EMachineAvailable.Coffee | EMachineAvailable.Water | EMachineAvailable.Milk
            | EMachineAvailable.Chocolate | EMachineAvailable.WhippedCream | EMachineAvailable.Matcha
            | EMachineAvailable.Tea | EMachineAvailable.Syrup
            | EMachineAvailable.SparklingWater | EMachineAvailable.SteamedMilk;
    }

    public bool IsMachineAvailable(EMachineAvailable machine)
    {
        return (AvailableMachines & machine) == machine;
    }

    public int GetUpgradeLevel(ECafeUpgrade type)
    {
        int index = (int)type;
        return index >= 0 && index < _upgradeLevels.Length ? _upgradeLevels[index] : 0;
    }

    public CCafeUpgradeDefinition GetUpgradeDefinition(ECafeUpgrade type)
        => _upgradeCatalog != null ? _upgradeCatalog.Find(type) : null;

    public int GetUpgradeValue(ECafeUpgrade type, int level)
    {
        CCafeUpgradeDefinition definition = GetUpgradeDefinition(type);
        int value = definition?.ValueAtLevel(level) ?? 0;
        switch (type)
        {
            case ECafeUpgrade.Tray: return Mathf.Clamp(definition == null ? 3 : value, 1, CFinishedDrinkTray.MaxSlots);
            case ECafeUpgrade.Customers: return Mathf.Clamp(definition == null ? 3 : value, 1, CCustomerOrderManager.MaxOrders);
            case ECafeUpgrade.PathGuide: return Mathf.Clamp(definition == null ? 1 : value, 0, CShootingManager.MaxWallContacts);
            case ECafeUpgrade.Fever: return level <= 0 ? 0 : value;
            default: return value;
        }
    }

    public int GetUpgradePrice(ECafeUpgrade type)
        => GetUpgradeDefinition(type)?.PriceForNextLevel(GetUpgradeLevel(type)) ?? 0;

    public bool TryBuyUpgrade(ECafeUpgrade type)
    {
        if (BusinessState != EBusinessState.Closed || !AreUpgradesUnlocked) return false;

        int price = GetUpgradePrice(type);
        if (price <= 0 || Balance < price) return false;

        Balance -= price;
        _upgradeLevels[(int)type]++;
        return true;
    }

    public static bool IsOpeningDrink(CDrinkSO drink)
        => drink != null && (drink.Id == OpeningEspressoId || drink.Id == OpeningAmericanoId);

    public bool IsDrinkOnDailyMenu(CDrinkSO drink) => _dailyMenu == null || _dailyMenu.Contains(drink);

    public int TutorialDrinkId => IsOpeningDay && ServedOrders == 0 ? OpeningEspressoId
        : IsSecondDay && ServedOrders == 0 ? OpeningAmericanoId : -1;

    public void CompleteOpeningWaterPlacement()
    {
        if (NeedsOpeningWaterSetup) _openingWaterPlaced = true;
    }

    public void CompleteOpeningMilkPlacement()
    {
        if (NeedsOpeningMilkSetup) _openingMilkPlaced = true;
    }

    public bool TryOpenBusiness(IReadOnlyCollection<CDrinkSO> menu = null, bool openingRecipesReady = false)
    {
        if (BusinessState == EBusinessState.Open || NeedsOpeningMilkSetup) return false;

        HashSet<CDrinkSO> nextMenu;
        if (IsOpeningNight || IsPreparingSecondDay)
        {
            bool first = IsOpeningNight;
            if (!first && (!_openingWaterPlaced || !openingRecipesReady)) return false;
            nextMenu = new HashSet<CDrinkSO>();
            foreach (CDrinkSO drink in Resources.LoadAll<CDrinkSO>("SODatas/DrinkSO"))
            {
                if (drink.Id == OpeningEspressoId || (!first && drink.Id == OpeningAmericanoId))
                    nextMenu.Add(drink);
            }
            if (nextMenu.Count != (first ? 1 : 2)) return false;
        }
        else
        {
            if (menu != null && menu.Count == 0) return false;
            nextMenu = menu != null ? new HashSet<CDrinkSO>(menu) : null;
        }

        _dailyMenu = nextMenu;
        CurrentDay++;

        ServedOrders = 0;
        DailyRevenue = 0;
        ResetFeverChain();
        _feverDeadline = 0d;
        _feverServed = 0;
        BusinessState = EBusinessState.Open;
        if (!IsWaitingForTutorialServe) StartBusinessClock();
        return true;
    }

    private void StartBusinessClock()
    {
        _orderDeadline = Time.timeAsDouble + ActiveBusinessDuration;
        _closeDeadline = _orderDeadline + Mathf.Max(0f, _closingDuration);
    }

    private void Update()
    {
        if (BusinessState == EBusinessState.Open && !CanServeOrders) CloseBusiness();
    }

    public int GetEffectiveSellPrice(int basePrice)
    {
        basePrice = Mathf.Max(0, basePrice);
        int increasePercent = GetUpgradeValue(ECafeUpgrade.DrinkPrice, GetUpgradeLevel(ECafeUpgrade.DrinkPrice));
        // 판매가는 정수 G라서, 소수점이 있는 경우 올림합니다.
        long increasedPrice = basePrice + ((long)basePrice * increasePercent + 99L) / 100L;
        return (int)System.Math.Min(int.MaxValue, increasedPrice);
    }

    public void RecordServedOrder(int sellPrice, int drinkId)
    {
        if (!CanServeOrders || (IsWaitingForTutorialServe && drinkId != TutorialDrinkId)) return;
        if (IsWaitingForTutorialServe) StartBusinessClock();

        // 세 번째 잔은 피버를 켜는 잔이라, 팁은 다음 잔부터 붙음
        bool feverActive = IsFeverUnlocked && FeverTimeLeft > 0f;
        int reward = GetEffectiveSellPrice(sellPrice) + (feverActive ? FeverTip : 0);
        DailyRevenue += reward;
        Balance += reward;
        ServedOrders++;

        double now = Time.timeAsDouble;
        if (feverActive)
        {
            _feverServed++;
            _feverDeadline = now + FeverWindow;
            return;
        }

        if (!IsFeverUnlocked || !IsTakingOrders) return;
        _feverStreak = GetFeverCharge(now) + 1;
        _feverFirstDecayAt = now + Mathf.Max(1f, _feverChargeGrace);
        if (_feverStreak < FeverGoal) return;

        _feverServed = 0;
        FeverStartedAt = now;
        _feverDeadline = now + FeverWindow;
        ResetFeverChain();
        CSoundManager.Instance?.PlaySE(EEffectSound.FeverStart);
    }

    private int GetFeverCharge(double now)
    {
        if (_feverStreak == 0 || now < _feverFirstDecayAt) return _feverStreak;

        // 첫 감소 시점부터 지났던 5초 구간을 더해, 화면과 서빙 판정이 같은 값을 사용.
        double elapsed = now - _feverFirstDecayAt;
        int lostCharges = 1 + (int)(elapsed / Mathf.Max(1f, _feverChargeDecayInterval));
        return Mathf.Max(0, _feverStreak - lostCharges);
    }

    public void RecordIncorrectServe()
    {
        if (!CanServeOrders) return;

        ResetFeverChain();
        double now = Time.timeAsDouble;
        if (now < _feverDeadline)
            _feverDeadline = System.Math.Max(now, _feverDeadline - FeverWindow * 0.5d);
    }

    private void ResetFeverChain()
    {
        _feverStreak = 0;
        _feverFirstDecayAt = 0d;
    }

    public void CloseBusiness()
    {
        if (BusinessState == EBusinessState.Closed) return;

        BusinessState = EBusinessState.Closed;
        _orderDeadline = 0d;
        _closeDeadline = 0d;
        _feverDeadline = 0d;
        _feverServed = 0;
        ResetFeverChain();
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
        }
    }
}
