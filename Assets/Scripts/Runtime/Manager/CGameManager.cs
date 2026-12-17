using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public enum EBusinessState
{
    Closed,
    Open,
    Preparing,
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
    public const float OpeningPreparationDuration = 10f;
    private double _preparationDeadline;

    public const int FeverGoal = 3;
    public const int OpeningEspressoId = 1;
    public const int OpeningAmericanoId = 3;
    public const int OpeningLatteId = 4;
    public const int OpeningConPannaId = 8;
    public const int WhippedCreamUnlockNight = 4;
    public const int OpeningTutorialLastDay = 5;
    public const int TeaAndShopUnlockNight = 5;
    public const int ChocolateUnlockNight = 6;
    public const int MatchaAndSteamUnlockNight = 7;
    public const int SparklingModeUnlockNight = 8;
    public const int SparklingMachineUnlockNight = 9;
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

    private IReadOnlyList<CMachineSlot> _saveSlots;
    private string _savePath;
    private bool _canSave;
    private int? _startedSceneHandle;
    public bool SupportsSaveSlots => _useOpeningTutorial;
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
    public int AcknowledgedUnlockDay { get; private set; }
    public bool IsOpeningNight => _useOpeningTutorial && CurrentDay == 0 && BusinessState == EBusinessState.Closed;
    public bool IsOpeningDay => _useOpeningTutorial && CurrentDay == 1 && BusinessState != EBusinessState.Closed;
    public bool IsPreparingSecondDay => _useOpeningTutorial && CurrentDay == 1 && BusinessState == EBusinessState.Closed;
    public bool NeedsOpeningWaterSetup => IsPreparingSecondDay && !_openingWaterPlaced;
    public bool IsPreparingThirdDay => _useOpeningTutorial && CurrentDay == 2 && BusinessState == EBusinessState.Closed;
    public bool NeedsOpeningMilkSetup => IsPreparingThirdDay && !_openingMilkPlaced;
    public bool IsSecondDay => _useOpeningTutorial && CurrentDay == 2 && BusinessState != EBusinessState.Closed;
    public bool IsThirdDay => _useOpeningTutorial && CurrentDay == 3 && BusinessState != EBusinessState.Closed;
    public bool IsPreparingFifthDay => _useOpeningTutorial && CurrentDay == WhippedCreamUnlockNight
        && BusinessState == EBusinessState.Closed;
    public bool IsFifthDay => _useOpeningTutorial && CurrentDay == OpeningTutorialLastDay
        && BusinessState != EBusinessState.Closed;
    public bool IsWaitingForTutorialServe => TutorialDrinkId >= 0;
    public bool UsesStoryProgression => _useOpeningTutorial;
    public int CompletedStoryDays => Mathf.Max(0, CurrentDay - (BusinessState == EBusinessState.Closed ? 0 : 1));
    public bool AreUpgradesUnlocked => !_useOpeningTutorial || CompletedStoryDays >= TeaAndShopUnlockNight;
    public bool IsWhippedCreamUnlocked => !_useOpeningTutorial || CompletedStoryDays >= WhippedCreamUnlockNight;
    public EMachineAvailable AvailableMachines => GetAvailableMachines(CompletedStoryDays);
    private EMachineAvailable GetAvailableMachines(int days)
    {
        if (!_useOpeningTutorial) return _availableMachine & ~EMachineAvailable.WhippedCream;

        EMachineAvailable available = EMachineAvailable.Coffee;
        if (days >= 1) available |= EMachineAvailable.Water;
        if (days >= 2) available |= EMachineAvailable.Milk;
        if (days >= TeaAndShopUnlockNight) available |= EMachineAvailable.Tea;
        if (days >= ChocolateUnlockNight) available |= EMachineAvailable.Chocolate;
        if (days >= MatchaAndSteamUnlockNight) available |= EMachineAvailable.Matcha | EMachineAvailable.SteamedMilk;
        if (days >= SparklingModeUnlockNight) available |= EMachineAvailable.SparklingWater;
        if (days >= SparklingMachineUnlockNight) available |= EMachineAvailable.SparklingWaterMachine;
        return available;
    }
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

    public float PreparationTimeLeft => BusinessState == EBusinessState.Preparing ? TimeLeft(_preparationDeadline) : 0f;

    public bool IsTakingOrders => BusinessState == EBusinessState.Open && (IsWaitingForTutorialServe || Time.timeAsDouble < _orderDeadline);
    public bool CanServeOrders => BusinessState == EBusinessState.Open && (IsWaitingForTutorialServe || Time.timeAsDouble < _closeDeadline);
    public bool CanMakeDrinks => BusinessState == EBusinessState.Preparing || CanServeOrders;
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
            | EMachineAvailable.Chocolate | EMachineAvailable.Matcha
            | EMachineAvailable.Tea | EMachineAvailable.Syrup
            | EMachineAvailable.SparklingWater | EMachineAvailable.SteamedMilk | EMachineAvailable.SparklingWaterMachine;
    }

    public bool TryReadSlot(int slot, IReadOnlyList<CMachineSlot> slots, out CSaveData data)
    {
        data = null;
        return CSaveManager.IsValidSlot(slot)
            && CSaveManager.TryLoad(CSaveManager.GetSavePath(slot), out data, false)
            && (data == null || ValidateCheckpoint(data, slots, out _));
    }

    public enum SlotStartResult
    {
        Started,
        Unavailable,
        ReadFailed,
        InitialWriteFailed,
    }

    public SlotStartResult TryStartSlot(int slot, IReadOnlyList<CMachineSlot> slots, int sceneHandle)
    {
        // 슬롯 이동은 타이틀에서 새로 열린 씬에서만 한다.
        if (!SupportsSaveSlots || _startedSceneHandle == sceneHandle || !CSaveManager.IsValidSlot(slot)) return SlotStartResult.Unavailable;

        var slotIds = new HashSet<string>();
        foreach (CMachineSlot machineSlot in slots)
        {
            if (machineSlot == null || string.IsNullOrEmpty(machineSlot.SlotId) || !slotIds.Add(machineSlot.SlotId))
                return SlotStartResult.Unavailable;
        }

        SlotStartResult result = StartSlotFromPath(CSaveManager.GetSavePath(slot), slots, sceneHandle);
        if (result == SlotStartResult.Started) CSaveManager.RememberStartedSlot(slot);
        return result;
    }

    private SlotStartResult StartSlotFromPath(string path, IReadOnlyList<CMachineSlot> slots, int sceneHandle)
    {
        if (!CSaveManager.TryLoad(path, out CSaveData data)) return SlotStartResult.ReadFailed;
        Dictionary<string, MachineSaveData> machines = null;
        if (data != null && !ValidateCheckpoint(data, slots, out machines)) return SlotStartResult.ReadFailed;
        if (data == null)
        {
            data = new CSaveData
            {
                version = CSaveManager.Version,
                balance = StartingBalance,
                upgrades = new Dictionary<ECafeUpgrade, int>(),
                machines = new List<MachineSaveData>(),
                customers = new List<CustomerSaveData>()
            };
            for (int i = 0; i < _upgradeLevels.Length; i++) data.upgrades.Add((ECafeUpgrade)i, 0);
            foreach (CMachineSlot machineSlot in slots) data.machines.Add(machineSlot.Capture());
            if (!CSaveManager.TrySave(path, data, replaceExisting: false)) return SlotStartResult.InitialWriteFailed;
        }

        _canSave = false;
        BusinessState = EBusinessState.Closed;
        _dailyMenu = null;
        ServedOrders = 0;
        DailyRevenue = 0;
        _orderDeadline = _closeDeadline = _feverDeadline = FeverStartedAt = 0d;
        _feverServed = 0;
        ResetFeverChain();
        ApplyCheckpoint(data, slots, machines);
        _savePath = path;
        _saveSlots = slots;
        _startedSceneHandle = sceneHandle;
        _canSave = true;
        CheckpointSaveFailed = false;
        return SlotStartResult.Started;
    }

    private bool ValidateCheckpoint(CSaveData data, IReadOnlyList<CMachineSlot> slots,
        out Dictionary<string, MachineSaveData> bySlot)
    {
        bySlot = null;
        if (data.completedDays < 0 || data.completedDays == int.MaxValue || data.balance < 0
            || data.acknowledgedUnlockDay < 0 || data.acknowledgedUnlockDay > Mathf.Min(SparklingMachineUnlockNight, data.completedDays)
            || data.upgrades == null || data.machines == null || data.customers == null
            || data.upgrades.Count != _upgradeLevels.Length || data.machines.Count != slots.Count)
            return false;

        // 최초 설치 후 팔았을 수 있으니 수조에 남은 기계와 설치 이력은 따로 확인한다.
        if (data.waterPlaced && data.completedDays < 1 || !data.waterPlaced && data.completedDays >= 2) return false;
        if (data.milkPlaced && data.completedDays < 2 || !data.milkPlaced && data.completedDays >= 3) return false;

        for (int i = 0; i < _upgradeLevels.Length; i++)
        {
            ECafeUpgrade kind = (ECafeUpgrade)i;
            if (!data.upgrades.TryGetValue(kind, out int level) || level < 0
                || (data.completedDays < 3 && level > 0)
                || level > (GetUpgradeDefinition(kind)?.MaxLevel ?? 0)) return false;
        }

        var customerIds = new HashSet<int>();
        foreach (CustomerSaveData customer in data.customers)
        {
            if (customer == null || customer.customerId <= 0 || customer.affinity < 0
                || !customerIds.Add(customer.customerId)) return false;
        }

        bySlot = new Dictionary<string, MachineSaveData>();
        foreach (MachineSaveData machine in data.machines)
        {
            if (machine == null || string.IsNullOrEmpty(machine.slotId)
                || !bySlot.TryAdd(machine.slotId, machine)) return false;
        }

        // 이전 빌드에서 3일차 마감 뒤 설치한 기계와 강화도 불러오되, 실제 출력은 현재 해금 규칙을 따른다.
        EMachineAvailable available = data.completedDays >= 3
            ? _availableMachine | EMachineAvailable.WhippedCream
            : GetAvailableMachines(data.completedDays);
        foreach (CMachineSlot slot in slots)
        {
            if (slot == null || string.IsNullOrEmpty(slot.SlotId)
                || !bySlot.TryGetValue(slot.SlotId, out MachineSaveData saved) || !slot.CanRestore(saved, available))
                return false;
        }

        if (data.completedDays == 0 && !data.machines.Exists(machine =>
            machine.machineId > 0 && CMachineSO.FindById(machine.machineId).InstallationCondition == EMachineAvailable.Coffee))
            return false;

        return true;
    }

    private void ApplyCheckpoint(CSaveData data, IReadOnlyList<CMachineSlot> slots,
        Dictionary<string, MachineSaveData> machines)
    {
        if (machines != null)
        {
            foreach (CMachineSlot slot in slots) slot.Restore(machines[slot.SlotId]);
        }
        CurrentDay = data.completedDays;
        Balance = data.balance;
        _openingWaterPlaced = data.waterPlaced;
        _openingMilkPlaced = data.milkPlaced;
        AcknowledgedUnlockDay = data.acknowledgedUnlockDay;
        foreach (var entry in data.upgrades) _upgradeLevels[(int)entry.Key] = entry.Value;
        CCustomerProgressStore.Restore(data.customers);
    }

    public bool CheckpointSaveFailed { get; private set; }

    public void SaveCheckpoint()
    {
        // 영업 중에는 직전 준비 상태를 유지하고, 마감된 뒤에만 매출과 호감도를 반영한다.
        if (!_canSave || BusinessState != EBusinessState.Closed
            || _startedSceneHandle != UnityEngine.SceneManagement.SceneManager.GetActiveScene().handle) return;

        var data = new CSaveData
        {
            version = CSaveManager.Version,
            completedDays = CompletedStoryDays,
            balance = Balance,
            waterPlaced = _openingWaterPlaced,
            milkPlaced = _openingMilkPlaced,
            acknowledgedUnlockDay = AcknowledgedUnlockDay,
            upgrades = new Dictionary<ECafeUpgrade, int>(),
            machines = new List<MachineSaveData>(),
            customers = CCustomerProgressStore.Capture()
        };
        for (int i = 0; i < _upgradeLevels.Length; i++)
            data.upgrades.Add((ECafeUpgrade)i, _upgradeLevels[i]);

        foreach (CMachineSlot slot in _saveSlots) data.machines.Add(slot.Capture());
        CheckpointSaveFailed = !CSaveManager.TrySave(_savePath, data);
    }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
    internal bool CanSkipTutorialForDebug =>
        UsesStoryProgression && BusinessState == EBusinessState.Closed && CurrentDay < SparklingMachineUnlockNight;

    internal bool TrySkipTutorialForDebug()
    {
        if (!CanSkipTutorialForDebug) return false;

        // 건너뛴 진행은 이번 실행에서만 사용한다.
        _canSave = false;
        CheckpointSaveFailed = false;
        CurrentDay = SparklingMachineUnlockNight;
        AcknowledgedUnlockDay = CurrentDay;
        _openingWaterPlaced = true;
        _openingMilkPlaced = true;
        return true;
    }
#endif

    public static bool IsTutorialUnlockNight(int day)
        => day == 1 || day == 2 || day == WhippedCreamUnlockNight
            || day == TeaAndShopUnlockNight || day == ChocolateUnlockNight || day == MatchaAndSteamUnlockNight
            || day == SparklingModeUnlockNight || day == SparklingMachineUnlockNight;

    public void AcknowledgeUnlock(int day)
    {
        if (day != CompletedStoryDays || day <= AcknowledgedUnlockDay || !IsTutorialUnlockNight(day)) return;
        AcknowledgedUnlockDay = day;
        SaveCheckpoint();
    }

    public bool IsMachineAvailable(EMachineAvailable machine)
    {
        return (AvailableMachines & machine) == machine;
    }

    public int GetUpgradeLevel(ECafeUpgrade type)
    {
        int index = (int)type;
        return AreUpgradesUnlocked && index >= 0 && index < _upgradeLevels.Length ? _upgradeLevels[index] : 0;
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
        SaveCheckpoint();
        return true;
    }

    public static bool IsOpeningDrink(CDrinkSO drink)
        => drink != null && (drink.Id == OpeningEspressoId || drink.Id == OpeningAmericanoId);

    public bool IsDrinkOnDailyMenu(CDrinkSO drink) => _dailyMenu == null || _dailyMenu.Contains(drink);

    public int TutorialDrinkId => IsOpeningDay && ServedOrders == 0 ? OpeningEspressoId
        : IsSecondDay && ServedOrders == 0 ? OpeningAmericanoId
        : IsThirdDay && ServedOrders == 0 ? OpeningLatteId
        : IsThirdDay && ServedOrders == 1 ? OpeningAmericanoId
        : IsFifthDay && ServedOrders == 0 ? OpeningConPannaId : -1;

    public void CompleteOpeningWaterPlacement()
    {
        if (NeedsOpeningWaterSetup) _openingWaterPlaced = true;
    }

    public void CompleteOpeningMilkPlacement()
    {
        if (NeedsOpeningMilkSetup) _openingMilkPlaced = true;
    }

    internal bool TryPrepareBusiness(IReadOnlyCollection<CDrinkSO> menu, bool openingRecipesReady,
        bool thirdDayRecipesReady, out HashSet<CDrinkSO> nextMenu)
    {
        nextMenu = null;
        if (BusinessState != EBusinessState.Closed || (IsPreparingThirdDay && (NeedsOpeningMilkSetup || !thirdDayRecipesReady)))
            return false;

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

        SaveCheckpoint();
        return !CheckpointSaveFailed;
    }

    internal bool StartBusinessPreparation(HashSet<CDrinkSO> nextMenu)
    {
        if (BusinessState != EBusinessState.Closed) return false;
        _dailyMenu = nextMenu;
        CurrentDay++;

        ServedOrders = 0;
        DailyRevenue = 0;
        ResetFeverChain();
        _feverDeadline = 0d;
        _feverServed = 0;
        _preparationDeadline = Time.timeAsDouble + OpeningPreparationDuration;
        BusinessState = EBusinessState.Preparing;
        return true;
    }

    private void StartBusinessClock()
    {
        _orderDeadline = Time.timeAsDouble + ActiveBusinessDuration;
        _closeDeadline = _orderDeadline + Mathf.Max(0f, _closingDuration);
    }

    private void Update()
    {
        if (BusinessState == EBusinessState.Preparing && Time.timeAsDouble >= _preparationDeadline)
        {
            BusinessState = EBusinessState.Open;
            if (!IsWaitingForTutorialServe) StartBusinessClock();
        }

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
        bool tutorialServe = IsWaitingForTutorialServe;

        // 세 번째 잔은 피버를 켜는 잔이라, 팁은 다음 잔부터 붙음
        bool feverActive = IsFeverUnlocked && FeverTimeLeft > 0f;
        int reward = GetEffectiveSellPrice(sellPrice) + (feverActive ? FeverTip : 0);
        DailyRevenue += reward;
        Balance += reward;
        ServedOrders++;
        if (tutorialServe && !IsWaitingForTutorialServe) StartBusinessClock();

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
        _preparationDeadline = 0d;
        _orderDeadline = 0d;
        _closeDeadline = 0d;
        _feverDeadline = 0d;
        _feverServed = 0;
        ResetFeverChain();
        SaveCheckpoint();
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
        }
    }
}
