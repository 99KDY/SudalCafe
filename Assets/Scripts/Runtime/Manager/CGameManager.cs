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
    Advertising,
}

public class CGameManager : MonoBehaviour
{
    public const float OpeningPreparationDuration = 10f;
    private double _preparationDeadline; // 누적 시간의 정밀도를 높이기 위해 double 사용

    public const float DefaultOrderInterval = 6f;

    // 피버 관련
    private const int FullFeverCharge = 10000;
    private const int ServeFeverCharge = 1000;
    private const int MinimumBounceCharge = 500;

    // 튜토리얼 관련
    public const int OpeningEspressoId = 1;
    public const int OpeningAmericanoId = 3;
    public const int OpeningLatteId = 4;
    public const int OpeningConPannaId = 8;
    private static CCafeProgressionSO _progression;
    private static CCafeProgressionSO Progression
    {
        get
        {
            if (_progression == null)
                _progression = Resources.Load<CCafeProgressionSO>(CCafeProgressionSO.ResourcePath);
            return _progression;
        }
    }

    public static int OpeningTutorialLastDay => Progression?.LastTutorialDay ?? int.MaxValue;
    private static int FurnitureUnlockNight => Progression?.NightOf(ECafeUnlock.Furniture) ?? int.MaxValue;

    // 디버그 관련
#if UNITY_EDITOR || DEVELOPMENT_BUILD
    private const int DebugDayTwelveNight = 12;
    private bool _debugUnlockAllMachines;
#endif

    public const int ExtraMachinePrice = 100; // 기계 구매비용
    public const int MachineUpgradePrice = 50; // 기계 강화비용
    public const int MachinePurchaseLimit = 2; // 기계 갯수제한
    public const int StartingBalance = 100; // 시작 자금

    // 씬별 초기 설정
    [SerializeField] private EMachineAvailable _availableMachine = EMachineAvailable.None;
    [SerializeField] private bool _useOpeningTutorial;
    [Header("영업 시간")]
    [SerializeField, Min(1f)] private List<float> _businessDurations = new List<float>
    {
        30f, 40f, 50f, 60f, 75f,
        90f, 105f, 120f, 150f, 180f
    };
    [SerializeField, Min(0f)] private float _closingDuration = 15f;

    // 업그레이드 설정 SO
    private CCafeUpgradeCatalogSO _upgradeCatalog;

    // 저장할 기계 슬롯
    private IReadOnlyList<CMachineSlot> _saveSlots;

    // 보유 가구와 업적 진행
    private readonly List<CFurnitureSaveData> _furniture = new List<CFurnitureSaveData>();
    public IReadOnlyList<CFurnitureSaveData> Furniture => _furniture;
    internal CAchievementStore Achievements { get; } = new CAchievementStore();

    // 단골에 따른 콘텐츠 해금
    private CCustomerSO[] _friendContentSources;
    private readonly HashSet<EFriendUnlockContent> _friendContents = new HashSet<EFriendUnlockContent>();
    internal CCustomerSO ServingFriend { get; private set; }
    public bool IsFriendNotebookUnlocked => IsFriendContentUnlocked(EFriendUnlockContent.FriendNotebook);
    public bool IsAchievementBoardUnlocked => IsFriendContentUnlocked(EFriendUnlockContent.AchievementBoard);
    public bool IsBgmChangeUnlocked => IsFriendContentUnlocked(EFriendUnlockContent.ChangeBgm);

    public bool IsFriendContentUnlocked(EFriendUnlockContent content)
        => content != EFriendUnlockContent.None && _friendContents.Contains(content);

    // 단골 첫 대화 완료 기록과 손님 SO를 기준으로 콘텐츠를 해금한다.
    // 이후 가구를 회수하더라도 이미 해금된 콘텐츠는 유지한다.
    internal void RefreshFriendContentUnlocks(bool resetInstruments = false)
    {
        if (_friendContentSources == null)
            _friendContentSources = Resources.LoadAll<CCustomerSO>("SODatas/CustomerSO");

        _friendContents.Clear();
        ServingFriend = null;
        foreach (CCustomerSO friend in _friendContentSources)
        {
            if (!friend.IsSpecialCustomer || friend.CustomerID <= 0 || friend.UnlockContent == EFriendUnlockContent.None
                || !CCustomerProgressStore.HasSeenRegularFirstDialogue(friend.CustomerID)) continue;

            _friendContents.Add(friend.UnlockContent);
            if (friend.RegularCustomerReward == ERegularCustomerReward.ServeRegularOrders)
                ServingFriend = friend;
        }

        CSoundManager.Instance?.RefreshFriendInstrumentUnlocks(resetInstruments);
    }

    // 가구 변경 상태 및 음악 선택 정보
    internal int FurnitureRevision { get; private set; }
    private string _cafeOpenTrackId, _cafeClosedTrackId;
    private readonly HashSet<string> _purchasedCafeTrackIds = new HashSet<string>();

    // 가구 해금 및 관리 조건
    internal bool AreFurnitureUnlocked => !UsesStoryProgression
        || CompletedStoryDays > FurnitureUnlockNight
        || (CompletedStoryDays == FurnitureUnlockNight && AcknowledgedUnlockDay >= FurnitureUnlockNight);
    internal bool CanManageFurniture => BusinessState == EBusinessState.Closed && AreFurnitureUnlocked;

    // 기계 보관함
    private readonly List<MachineSaveData> _storedMachines = new List<MachineSaveData>();

    // 저장 경로 및 저장 가능 조건
    private string _savePath;
    private bool _canSave;
    private int? _startedSceneHandle;
    public bool SupportsSaveSlots => _useOpeningTutorial;

    // 구매한 업그레이드 레벨
    private readonly int[] _upgradeLevels = new int[CCafeUpgradeCatalogSO.UpgradeCount];

    // 당일 영업 메뉴 및 묘기카페 상태
    private HashSet<CDrinkSO> _dailyMenu;
    private ITrickCafeIntegration _activeTrickCafe;

    private TrickCafeProgressData _trickCafeProgress = new(); // 묘기카페 진행 기록
    public ITrickCafeIntegration TrickCafe { get; private set; }
    public string ActiveTrickCafeStageId { get; private set; }

    // 묘기카페 조건 = 밤톨이 단골 + 튜토리얼 완료
    internal bool MeetsTrickCafeUnlockCondition
    {
        get
        {
            if (!UsesStoryProgression) return true;
            return CompletedStoryDays >= OpeningTutorialLastDay
                && IsFriendContentUnlocked(EFriendUnlockContent.TrickCafe);
        }
    }

    public bool IsTrickCafeUnlocked => MeetsTrickCafeUnlockCondition && TrickCafe?.IsUnlocked == true;

    // 씬에 묘기카페 등록하기
    public bool RegisterTrickCafe(ITrickCafeIntegration integration)
    {
        if (integration == null || (TrickCafe != null && !ReferenceEquals(TrickCafe, integration))) return false;
        TrickCafe = integration;
        GrantChallengeTrophy();
        return true;
    }

    public void UnregisterTrickCafe(ITrickCafeIntegration integration)
    {
        if (integration == null || !ReferenceEquals(TrickCafe, integration)) return;
        EndTrickCafeDay();
        TrickCafe = null;
    }

    // 특별손님 등장 여부
    public bool AllowsSpecialGuests => _activeTrickCafe == null
        || _activeTrickCafe.AllowsSpecialGuests(ActiveTrickCafeStageId);

    // 묘기카페 메뉴 제한
    internal bool TryGetStageMenuLimit(string stageId, out IReadOnlyList<CDrinkSO> allowed)
    {
        allowed = string.IsNullOrEmpty(stageId) ? null : TrickCafe?.GetAllowedStageDrinks(stageId);
        return allowed != null && allowed.Count > 0;
    }

    internal HashSet<CDrinkSO> RestrictTrickCafeMenu(string stageId, HashSet<CDrinkSO> menu)
    {
        if (!TryGetStageMenuLimit(stageId, out var allowed)) return menu;
        // 현재 일차에 해금된 메뉴와 스테이지의 허용 메뉴를 교집합으로 제한한다.
        var restricted = menu != null ? new HashSet<CDrinkSO>(menu) : new HashSet<CDrinkSO>(allowed);
        restricted.IntersectWith(allowed);
        restricted.RemoveWhere(drink => drink == null || drink.SellPrice <= 0);
        return restricted;
    }

    public bool CanSelectTrickCafeStage(string stageId) => stageId == null
        || (!string.IsNullOrEmpty(stageId) && IsTrickCafeUnlocked && TrickCafe.CanSelectStage(stageId));

    /// <summary>
    /// 저장된 묘기카페 클리어를 확인합니다.
    /// </summary>
    internal bool IsTrickStageCleared(string stageId)
    {
        return _trickCafeProgress != null
            && _trickCafeProgress.IsCleared(stageId);
    }

    /// <summary>
    /// 최초 클리어 스테이지를 현재 슬롯에 기록합니다.
    /// </summary>
    internal bool TryRecordTrickStageClear(string stageId)
    {
        _trickCafeProgress ??= new TrickCafeProgressData();

        if (!_trickCafeProgress.TryMarkCleared(stageId)) return false;
        GrantChallengeTrophy();
        return true;
    }

    private void EndTrickCafeDay()
    {
        ITrickCafeIntegration integration = _activeTrickCafe;
        _activeTrickCafe = null;
        ActiveTrickCafeStageId = null;
        if (integration == null) return;
        try { integration.EndDay(); }
        catch (System.Exception exception) { Debug.LogException(exception, this); }
    }

    // 영업 및 피버 종료 시각
    private double _orderDeadline;
    private double _closeDeadline;
    private double _feverDeadline;
    private int _feverCharge;

    // 튜토리얼 기계 설치 완료 기록
    private bool _openingWaterPlaced;
    private bool _openingMilkPlaced;

    // 싱글톤 및 현재 영업 진행 상태
    public static CGameManager Instance { get; private set; }
    public EBusinessState BusinessState { get; private set; }
    public int CurrentDay { get; private set; }
    public int AcknowledgedUnlockDay { get; private set; }

    // 튜토리얼 일차 및 기계 해금 조건
    public bool TutorialCheck(int day, bool isDay)
    {
        if (!_useOpeningTutorial || CurrentDay != day) return false;
        return (BusinessState != EBusinessState.Closed) == isDay;
    }

    internal bool IsUnlockNight(ECafeUnlock unlock)
        => _useOpeningTutorial && BusinessState == EBusinessState.Closed && UnlockFor(CurrentDay) == unlock;

    public bool NeedsOpeningWaterSetup => IsUnlockNight(ECafeUnlock.Water) && !_openingWaterPlaced;
    public bool NeedsOpeningMilkSetup => IsUnlockNight(ECafeUnlock.Milk) && !_openingMilkPlaced;
    public bool IsWaitingForTutorialServe => TutorialDrinkId >= 0;
    public bool UsesStoryProgression => _useOpeningTutorial;
    public int CompletedStoryDays => Mathf.Max(0, CurrentDay - (BusinessState == EBusinessState.Closed ? 0 : 1));
    public bool AreUpgradesUnlocked => !_useOpeningTutorial || CompletedStoryDays >= Progression?.NightOf(ECafeUnlock.Shop);
    public bool IsWhippedCreamUnlocked => !_useOpeningTutorial || CompletedStoryDays >= Progression?.NightOf(ECafeUnlock.WhippedCream);
    public EMachineAvailable AvailableMachines => GetAvailableMachines(CompletedStoryDays);
    private EMachineAvailable GetAvailableMachines(int days)
    {
        if (!_useOpeningTutorial) return _availableMachine & ~EMachineAvailable.WhippedCream;

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        if (_debugUnlockAllMachines) days = int.MaxValue;
#endif
        return Progression?.MachinesAfter(days) ?? EMachineAvailable.None;
    }

    // 일차별 영업시간 계산
    private float ActiveBusinessDuration
    {
        get
        {
            if (_businessDurations == null || _businessDurations.Count == 0) return 180f;

            int lastIndex = _businessDurations.Count - 1;
            // 0일차 또는 튜토리얼 영업이 아닌 1일차는 기본 영업시간을 사용한다.
            if (CurrentDay <= 0 || (CurrentDay == 1 && !TutorialCheck(1, isDay: true)))
                return Mathf.Max(1f, _businessDurations[lastIndex]);

            int dayIndex = Mathf.Min(CurrentDay - 1, lastIndex);
            return Mathf.Max(1f, _businessDurations[dayIndex]);
        }
    }

    // 오늘 영업 실적 및 보유 골드
    public int ServedOrders { get; private set; }
    public int DailyRevenue { get; private set; }
    public int Balance { get; private set; } = StartingBalance;

    // 업그레이드 효과 조회
    public int TrayCapacity => GetUpgradeValue(ECafeUpgrade.Tray, GetUpgradeLevel(ECafeUpgrade.Tray));
    public int CustomerCapacity => GetUpgradeValue(ECafeUpgrade.Customers, GetUpgradeLevel(ECafeUpgrade.Customers));
    public int PreviewBounces => GetUpgradeValue(ECafeUpgrade.PathGuide, GetUpgradeLevel(ECafeUpgrade.PathGuide));

    // 피버 설정 및 발동 조건
    public CCafeFeverSettings GetFeverSettings(int level)
        => GetUpgradeDefinition(ECafeUpgrade.Fever)?.FeverAtLevel(level) ?? default;

    private CCafeFeverSettings FeverSettings => GetFeverSettings(GetUpgradeLevel(ECafeUpgrade.Fever));
    public bool IsFeverUnlocked => FeverSettings.Duration > 0f;
    public bool IsFeverActive => BusinessState == EBusinessState.Open && Time.timeAsDouble < _feverDeadline;
    public bool CanActivateFever => IsFeverUnlocked && IsTakingOrders && !IsFeverActive
        && _feverCharge >= FullFeverCharge;

    // 광고 및 피버 단계에 따른 손님 방문 간격
    public float VisitInterval(int advertisingLevel, int feverLevel = 0)
    {
        float advertisingReduction = GetUpgradeValue(ECafeUpgrade.Advertising, advertisingLevel) * 0.5f;
        return Mathf.Max(0.1f, DefaultOrderInterval - advertisingReduction - GetFeverSettings(feverLevel).IntervalReduction);
    }

    public float CustomerOrderInterval => VisitInterval(GetUpgradeLevel(ECafeUpgrade.Advertising),
        IsFeverActive ? GetUpgradeLevel(ECafeUpgrade.Fever) : 0);

    // 피버 중에는 손님 주문 대기시간 절반으로 줄어들게 하는 용도
    internal double GetOrderPatienceDelta(double from, double to)
    {
        double elapsed = System.Math.Max(0d, to - from);
        double feverOverlap = System.Math.Max(0d,
            System.Math.Min(to, _feverDeadline) - System.Math.Max(from, FeverStartedAt));
        return elapsed - feverOverlap * 0.5d;
    }

    public float CupLaunchSpeedMultiplier => IsFeverActive ? 1f + FeverSettings.CupSpeedBonusPercent / 100f : 1f;

    // 영업 진행 상태 및 UI에 표시할 남은 시간
    public float PreparationTimeLeft => BusinessState == EBusinessState.Preparing ? TimeLeft(_preparationDeadline) : 0f;

    public bool IsTakingOrders => BusinessState == EBusinessState.Open && (IsWaitingForTutorialServe || Time.timeAsDouble < _orderDeadline);
    public bool CanServeOrders => BusinessState == EBusinessState.Open && (IsWaitingForTutorialServe || Time.timeAsDouble < _closeDeadline);
    public bool CanMakeDrinks => BusinessState == EBusinessState.Preparing || CanServeOrders;
    public bool IsClosing => BusinessState == EBusinessState.Open && !IsTakingOrders;
    public float BusinessTimeLeft => IsWaitingForTutorialServe ? ActiveBusinessDuration
        : TimeLeft(IsClosing ? _closeDeadline : _orderDeadline);
    public float FeverTimeLeft => TimeLeft(_feverDeadline);
    public double FeverStartedAt { get; private set; }
    public float BusinessProgress => Mathf.Clamp01(BusinessTimeLeft /
        (IsClosing ? Mathf.Max(0.01f, _closingDuration) : ActiveBusinessDuration));
    public float FeverProgress => IsFeverActive
        ? Mathf.Clamp01(FeverTimeLeft / FeverSettings.Duration)
        : _feverCharge / (float)FullFeverCharge;
    public int FeverTip => GetUpgradeValue(ECafeUpgrade.Fever, GetUpgradeLevel(ECafeUpgrade.Fever));

    private static float TimeLeft(double deadline) => Mathf.Max(0f, (float)(deadline - Time.timeAsDouble));

    // 게임매니저 초기화
    private void Awake()
    {
        if (Instance == null)
        {
            if (_useOpeningTutorial && Progression?.IsReady != true)
                Debug.LogError("카페 진행표 또는 필수 주문을 확인하세요.", this);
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
        // 테스트 씬에서 마음대로 쓸 수 있게 하는 용도 (일반 플레이 중일때는 덮어써짐)
        _availableMachine = EMachineAvailable.Coffee | EMachineAvailable.Water | EMachineAvailable.Milk
            | EMachineAvailable.Chocolate | EMachineAvailable.Matcha
            | EMachineAvailable.Tea | EMachineAvailable.Syrup
            | EMachineAvailable.SparklingWater | EMachineAvailable.SteamedMilk | EMachineAvailable.SparklingWaterMachine
            | EMachineAvailable.IcedTea | EMachineAvailable.FruitJuicer;
        RefreshFriendContentUnlocks(true);
    }

    // 세이브 슬롯 조회 및 새 게임/이어하기
    public bool TryReadSlot(int slot, IReadOnlyList<CMachineSlot> slots, out CSaveData data)
    {
        data = null;
        return (!_useOpeningTutorial || Progression?.IsReady == true) && CSaveManager.IsValidSlot(slot)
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
        // 슬롯 이동은 타이틀에서 새로 열린 씬에서만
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
        if (_useOpeningTutorial && Progression?.IsReady != true) return SlotStartResult.ReadFailed;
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
                storedMachines = new List<MachineSaveData>(),
                customers = new List<CustomerSaveData>()
            };
            for (int i = 0; i < _upgradeLevels.Length; i++) data.upgrades.Add((ECafeUpgrade)i, 0);
            foreach (CMachineSlot machineSlot in slots) data.machines.Add(machineSlot.Capture());
            if (!CSaveManager.TrySave(path, data, replaceExisting: false)) return SlotStartResult.InitialWriteFailed;
        }

        _canSave = false;
#if UNITY_EDITOR
        _debugNextDayVisitors.Clear();
#endif
        EndTrickCafeDay();
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        _debugUnlockAllMachines = false;
#endif
        BusinessState = EBusinessState.Closed;
        _dailyMenu = null;
        ServedOrders = 0;
        DailyRevenue = 0;
        _orderDeadline = _closeDeadline = 0d;
        ResetFever();
        ApplyCheckpoint(data, slots, machines);
        _savePath = path;
        _saveSlots = slots;
        _startedSceneHandle = sceneHandle;
        _canSave = true;
        CheckpointSaveFailed = false;
        CSoundManager.Instance?.TryRecordBandEnsemble();
        return SlotStartResult.Started;
    }

    // 저장 데이터 검증: 누락, 중복, 해금 조건 확인
    private bool ValidateCheckpoint(CSaveData data, IReadOnlyList<CMachineSlot> slots,
        out Dictionary<string, MachineSaveData> bySlot)
    {
        bySlot = null;
        // 기존 v1~v6 저장은 11일차까지의 해금 확인 기록을 허용한다.
        const int legacyUnlockLimit = 11;
        int unlockLimit = Mathf.Max(legacyUnlockLimit, Progression?.LastUnlockNight ?? 0);
        if (data.completedDays < 0 || data.completedDays == int.MaxValue || data.balance < 0
            || data.acknowledgedUnlockDay < 0 || data.acknowledgedUnlockDay > Mathf.Min(unlockLimit, data.completedDays)
            || data.upgrades == null || data.machines == null || data.customers == null
            || data.upgrades.Count != _upgradeLevels.Length || data.machines.Count != slots.Count
            || !CCafeFurnitureRules.Validate(data.furniture))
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
                || float.IsNaN(customer.affinity) || float.IsInfinity(customer.affinity)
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

        if (data.storedMachines != null)
        {
            foreach (MachineSaveData saved in data.storedMachines)
            {
                if (saved == null || saved.slotId != string.Empty) return false;
                CMachineSO machine = CMachineSO.FindById(saved.machineId);
                if (machine == null || machine.Id <= 0 || machine.BasicModeling == null || machine.BasicOutput == null
                    || machine.InstallationCondition == EMachineAvailable.WhippedCream
                    || !available.HasFlag(machine.InstallationCondition)
                    || !machine.IsValidOutputVariant(saved.outputVariant)
                    || (saved.enhancedOutput && !saved.upgraded)
                    || (saved.upgraded && (!machine.UpgradeAvailable || machine.EnhancedOutput == null))) return false;
            }
        }

        if (data.completedDays == 0 && (data.storedMachines?.Count ?? 0) == 0
            && !data.machines.Exists(machine => machine.machineId > 0
                && CMachineSO.FindById(machine.machineId).InstallationCondition == EMachineAvailable.Coffee)) return false;

        return true;
    }

    // 검증된 저장 데이터를 실제 게임 상태에 반영
    private void ApplyCheckpoint(CSaveData data, IReadOnlyList<CMachineSlot> slots,
        Dictionary<string, MachineSaveData> machines)
    {
        // 현재 저장 슬롯의 진행 기록을 복원
        // 구버전 세이브에 필드가 없다면 빈 진행 기록으로 처리
        _trickCafeProgress =
            data.trickCafeProgress ?? new TrickCafeProgressData();

        _trickCafeProgress.Normalize();     // null, 중복 및 빈 ID 정리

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
        _storedMachines.Clear();
        if (data.storedMachines != null) _storedMachines.AddRange(data.storedMachines);
        CCustomerProgressStore.Restore(data.customers);
        RefreshFriendContentUnlocks(true);
        _furniture.Clear();
        foreach (CFurnitureSaveData owned in data.furniture)
        {
            bool blocksEntrance = owned.placed && CCafeFurnitureRules.BlocksEntrance(CCafeFurnitureRules.Find(owned.id), owned);
            _furniture.Add(blocksEntrance ? new CFurnitureSaveData { id = owned.id } : owned);
        }
        RestoreGramophoneCollection(data);
        Achievements.Restore(data.achievements, CurrentDay, _furniture.Exists(item => item.placed));
        GrantAchievementRewards();
        GrantChallengeTrophy();
        FurnitureRevision++;
    }

    // 축음기 음악 복원, 구매 및 선택
    private void RestoreGramophoneCollection(CSaveData data)
    {
        _purchasedCafeTrackIds.Clear();
        if (data.purchasedCafeTrackIds != null)
            _purchasedCafeTrackIds.UnionWith(data.purchasedCafeTrackIds);

        CSoundManager audio = CSoundManager.Instance;
        _cafeOpenTrackId = OwnsCafeTrack(audio?.FindCafeTrack(data.cafeOpenTrackId)) ? data.cafeOpenTrackId : null;
        _cafeClosedTrackId = OwnsCafeTrack(audio?.FindCafeTrack(data.cafeClosedTrackId)) ? data.cafeClosedTrackId : null;
        audio?.RestoreCafeMusic(_cafeOpenTrackId, _cafeClosedTrackId);
    }

    internal bool OwnsCafeTrack(CBusinessTrack track)
        => track != null && track.IsValid && (track.Price == 0 || _purchasedCafeTrackIds.Contains(track.Id));

    internal bool TryBuyCafeTrack(string trackId)
    {
        CBusinessTrack track = CSoundManager.Instance?.FindCafeTrack(trackId);
        if (!IsBgmChangeUnlocked || FindFurniture(CCafeFurnitureRules.GramophoneId)?.placed != true || track == null
            || !track.IsValid || track.Price <= 0 || Balance < track.Price
            || !_purchasedCafeTrackIds.Add(track.Id)) return false;

        Balance -= track.Price;
        SaveCheckpoint();
        return true;
    }

    internal bool TrySelectGramophoneTrack(EBackgroundSound phase, string trackId)
    {
        CSoundManager audio = CSoundManager.Instance;
        if (!IsBgmChangeUnlocked || FindFurniture(CCafeFurnitureRules.GramophoneId)?.placed != true
            || !OwnsCafeTrack(audio?.FindCafeTrack(trackId))
            || audio?.TrySelectCafeTrack(phase, trackId) != true) return false;
        if (phase == EBackgroundSound.CafeOpen) _cafeOpenTrackId = trackId;
        else _cafeClosedTrackId = trackId;
        SaveCheckpoint(); // 영업 중 선택한 BGM은 마감할 때 저장한다.
        return true;
    }

    // 가구 구매, 배치 및 회수
    internal CFurnitureSaveData FindFurniture(string id) => _furniture.Find(item => item.id == id);

    internal bool TryBuyFurniture(CCafeFurnitureItem item)
    {
        if (!CanManageFurniture || item == null || item.RewardOnly || FindFurniture(item.Id) != null || Balance < item.Price)
            return false;
        _furniture.Add(new CFurnitureSaveData { id = item.Id });
        Balance -= item.Price;
        SaveFurnitureChange();
        return true;
    }

    internal bool TryPlaceFurniture(CCafeFurnitureItem item, CFurnitureSaveData placement)
    {
        if (!CanManageFurniture || item == null || placement?.id != item.Id || !placement.placed
            || !CCafeFurnitureRules.Fits(item, placement, _furniture)) return false;
        int index = _furniture.FindIndex(candidate => candidate.id == item.Id);
        if (index < 0) return false;
        _furniture[index] = placement;
        Achievements.RecordFurniture();
        GrantAchievementRewards();
        SaveFurnitureChange();
        return true;
    }

    internal bool TryStoreFurniture(string id)
    {
        CFurnitureSaveData owned = FindFurniture(id);
        if (!CanManageFurniture || owned == null || !owned.placed) return false;
        _furniture[_furniture.IndexOf(owned)] = new CFurnitureSaveData { id = id };
        SaveFurnitureChange();
        return true;
    }

    // 업적 진행 및 보상 가구 지급
    // 업적 보상 가구도 보유 가구 목록에 저장하여 중복 지급을 방지한다.
    private void GrantAchievementRewards()
    {
        if (Achievements.ManufactureComplete) GrantAchievementFurniture(CCafeFurnitureRules.GoldenCupId);
        if (Achievements.BusinessComplete) GrantAchievementFurniture(CCafeFurnitureRules.HonorSignId);
        if (Achievements.MemoriesComplete) GrantAchievementFurniture(CCafeFurnitureRules.FriendPhotoId);
    }

    // 기존 스테이지 클리어 기록으로 도전 도장과 보상을 판정한다.
    private void GrantChallengeTrophy()
    {
        int count = CAchievementStore.StampsPerCategory;
        if ((_trickCafeProgress?.clearedStageIds?.Count ?? 0) < count
            || FindFurniture(CCafeFurnitureRules.ChallengeTrophyId) != null) return;
        var stages = TrickCafe?.Stages;
        if (stages == null || stages.Count < count) return;
        for (int i = 0; i < count; i++)
            if (!IsTrickStageCleared(stages[i].Id)) return;
        GrantAchievementFurniture(CCafeFurnitureRules.ChallengeTrophyId);
    }

    internal bool GrantAchievementFurniture(string id)
    {
        if (CCafeFurnitureRules.Find(id)?.RewardOnly != true || FindFurniture(id) != null) return false;
        _furniture.Add(new CFurnitureSaveData { id = id });
        FurnitureRevision++;
        return true;
    }

    internal void RecordManufacturedDrink(CDrinkSO drink, int bounceCount, bool firstFinishOfShot)
    {
        if (!CanMakeDrinks) return;
        Achievements.RecordManufacture(drink, bounceCount, firstFinishOfShot);
        GrantAchievementRewards();
    }

    internal void RefreshFriendAchievements()
    {
        Achievements.RefreshFriends();
        GrantAchievementRewards();
    }

    // 친구 대화 완료 및 합주 업적
    private bool _completingGuestDialogue;

    internal void CompleteGuestDialogue(int customerId, EGuestDialogueCompletion completion, bool special)
    {
        // 해금과 합주 업적 갱신 중 발생하는 저장 요청은 대화 완료 후 함께 반영합니다.
        _completingGuestDialogue = true;
        try
        {
            CCustomerProgressStore.CompleteDialogue(customerId, completion);
            if (special) RecordFriendTalk();
        }
        finally
        {
            _completingGuestDialogue = false;
        }
        SaveCheckpoint();
    }

    private void RecordFriendTalk()
    {
        Achievements.RecordTalk();
        RefreshFriendAchievements();
    }

    internal void RecordBandEnsemble()
    {
        if (Achievements.EnsembleComplete) return;
        Achievements.RecordEnsemble();
        GrantAchievementRewards();
        SaveCheckpoint();
    }

    private void SaveFurnitureChange()
    {
        FurnitureRevision++;
        SaveCheckpoint();
    }

    // 영업 전후 체크포인트 저장
    public bool CheckpointSaveFailed { get; private set; }

    public void SaveCheckpoint()
    {
        // 영업 중에는 직전 준비 상태를 유지하고, 마감된 뒤에만 매출과 호감도를 반영한다.
        if (_completingGuestDialogue || !_canSave || BusinessState != EBusinessState.Closed
            || _startedSceneHandle != UnityEngine.SceneManagement.SceneManager.GetActiveScene().handle) return;

        var data = new CSaveData
        {
            version = CSaveManager.Version,
            completedDays = CompletedStoryDays,
            balance = Balance,
            trickCafeProgress = _trickCafeProgress, // [추가] 묘기카페 클리어 기록을 기존 세이브에 포함합니다.
            waterPlaced = _openingWaterPlaced,
            milkPlaced = _openingMilkPlaced,
            acknowledgedUnlockDay = AcknowledgedUnlockDay,
            upgrades = new Dictionary<ECafeUpgrade, int>(),
            machines = new List<MachineSaveData>(),
            storedMachines = new List<MachineSaveData>(_storedMachines),
            customers = CCustomerProgressStore.Capture(),
            furniture = new List<CFurnitureSaveData>(_furniture),
            achievements = Achievements.Capture(),
            cafeOpenTrackId = _cafeOpenTrackId,
            cafeClosedTrackId = _cafeClosedTrackId,
            purchasedCafeTrackIds = new List<string>(_purchasedCafeTrackIds)
        };
        for (int i = 0; i < _upgradeLevels.Length; i++)
            data.upgrades.Add((ECafeUpgrade)i, _upgradeLevels[i]);

        foreach (CMachineSlot slot in _saveSlots) data.machines.Add(slot.Capture());
        CheckpointSaveFailed = !CSaveManager.TrySave(_savePath, data);
    }

    // 디버그용 호감도 및 방문 설정
#if UNITY_EDITOR
    private readonly HashSet<int> _debugNextDayVisitors = new HashSet<int>();
    internal bool IsDebugVisitPending(int customerId) => _debugNextDayVisitors.Contains(customerId);
    internal void CompleteDebugVisit(int customerId) => _debugNextDayVisitors.Remove(customerId);

    public bool CanAdjustFriendAffinityForDebug => Application.isPlaying
        && (!SupportsSaveSlots || _startedSceneHandle.HasValue);

    public double GetFriendAffinityForDebug(int customerId)
        => CCustomerProgressStore.GetAffinity(customerId);

    public bool TryMaxFriendAffinityForDebug(CCustomerSO friend)
    {
        if (!CanAdjustFriendAffinityForDebug || friend == null || !friend.IsSpecialCustomer || friend.CustomerID <= 0)
            return false;

        double current = CCustomerProgressStore.GetAffinity(friend.CustomerID);
        _debugNextDayVisitors.Add(friend.CustomerID);

        // 디버그로 변경된 진행 상태는 실제 세이브에 저장하지 않는다.
        _canSave = false;
        CheckpointSaveFailed = false;
        CCustomerProgressStore.IncreaseAffinity(friend.CustomerID, friend.RequiredAffinity - current, friend.RequiredAffinity);
        RefreshFriendAchievements();
        return true;
    }
#endif

    // 디버그용 12일차 건너뛰기
#if UNITY_EDITOR || DEVELOPMENT_BUILD
    internal bool IsDebugDayTwelveMode => _debugUnlockAllMachines;
    internal bool CanSkipTutorialForDebug =>
        UsesStoryProgression && BusinessState == EBusinessState.Closed && CurrentDay < DebugDayTwelveNight;

    internal bool TrySkipTutorialForDebug()
    {
        if (!CanSkipTutorialForDebug) return false;

        // 건너뛴 진행은 이번 실행에서만 사용한다.
        _canSave = false;
        CheckpointSaveFailed = false;
        _debugUnlockAllMachines = true;
        CurrentDay = DebugDayTwelveNight;
        AcknowledgedUnlockDay = CurrentDay;
        _openingWaterPlaced = true;
        _openingMilkPlaced = true;
        return true;
    }
#endif

    // 일차별 해금 안내 및 확인
    internal static ECafeUnlock UnlockFor(int night) => Progression?.UnlockFor(night) ?? ECafeUnlock.None;

    public static bool IsTutorialUnlockNight(int day) => UnlockFor(day) != ECafeUnlock.None;

    public void AcknowledgeUnlock(int day)
    {
        if (day != CompletedStoryDays || day <= AcknowledgedUnlockDay || !IsTutorialUnlockNight(day)) return;
        AcknowledgedUnlockDay = day;
        SaveCheckpoint();
    }

    // 기계 보유, 설치 가능 여부 및 구매/강화/회수
    public bool IsMachineAvailable(EMachineAvailable machine)
    {
        return (AvailableMachines & machine) == machine;
    }

    public bool IsInstallableMachine(CMachineSO machine)
        => machine != null && machine.Id > 0 && machine.BasicModeling != null && machine.BasicOutput != null
            && machine.InstallationCondition != EMachineAvailable.WhippedCream
            && machine.InstallationCondition != EMachineAvailable.Tea
            && machine.InstallationCondition != EMachineAvailable.SparklingWaterMachine
            && IsMachineAvailable(machine.InstallationCondition);

    private int CountInstalledMachines(CMachineSO machine, IReadOnlyList<CMachineSlot> slots)
    {
        int count = 0;
        slots = slots ?? _saveSlots;
        if (slots != null)
            foreach (CMachineSlot slot in slots)
                if (slot != null && slot.HasMachine && slot.MachineData?.Id == machine.Id) count++;
        return count;
    }

    private int CountStoredMachines(CMachineSO machine, bool? upgraded = null)
    {
        int count = 0;
        foreach (MachineSaveData stored in _storedMachines)
            if (stored.machineId == machine.Id && (!upgraded.HasValue || stored.upgraded == upgraded.Value)) count++;
        return count;
    }

    public int GetAvailableMachineCount(CMachineSO machine, IReadOnlyList<CMachineSlot> slots = null,
        bool upgraded = false)
    {
        if (!IsInstallableMachine(machine)) return 0;
        int stored = CountStoredMachines(machine, upgraded);
        // 해당 기계를 아직 보유하지 않았다면 해금 시 기본형 1대를 무료로 제공한다.
        return !upgraded && stored == 0 && CountStoredMachines(machine, true) == 0
            && CountInstalledMachines(machine, slots) == 0 ? 1 : stored;
    }

    public int GetOwnedMachineCount(CMachineSO machine)
        => !IsInstallableMachine(machine) ? 0
            : Mathf.Max(1, CountInstalledMachines(machine, null) + CountStoredMachines(machine));

    public bool CanBuyMachine(CMachineSO machine)
        => BusinessState == EBusinessState.Closed && AreUpgradesUnlocked && IsInstallableMachine(machine)
            && Balance >= ExtraMachinePrice && GetOwnedMachineCount(machine) < MachinePurchaseLimit;

    public bool TryBuyMachine(CMachineSO machine)
    {
        if (!CanBuyMachine(machine)) return false;

        // 무료 기계를 아직 설치하지 않았다면 보관함에 무료분과 구매분을 모두 기록한다.
        if (CountInstalledMachines(machine, null) + CountStoredMachines(machine) == 0)
            _storedMachines.Add(new MachineSaveData { slotId = string.Empty, machineId = machine.Id });

        _storedMachines.Add(new MachineSaveData { slotId = string.Empty, machineId = machine.Id });
        Balance -= ExtraMachinePrice;
        SaveCheckpoint();
        return true;
    }

    public bool TryPlaceOwnedMachine(CMachineSO machine, CMachineSlot slot, CShootingManager shooting, bool upgraded = false)
    {
        if (slot == null || slot.HasMachine || shooting == null || !shooting.CanPlaceMachine
            || GetAvailableMachineCount(machine, shooting.MachineSlots, upgraded) == 0) return false;

        int storedIndex = _storedMachines.FindIndex(saved => saved.machineId == machine.Id && saved.upgraded == upgraded);
        if (storedIndex < 0) return slot.TryInstall(machine.BasicModeling, machine);

        MachineSaveData saved = _storedMachines[storedIndex];
        saved.slotId = slot.SlotId;
        if (!slot.CanRestore(saved, AvailableMachines))
        {
            saved.slotId = string.Empty;
            return false;
        }

        slot.Restore(saved, machine);
        _storedMachines.RemoveAt(storedIndex);
        return true;
    }

    public bool TryUpgradeMachine(CMachineSlot slot, CShootingManager shooting)
    {
        if (shooting == null || shooting.InFlight || slot == null || Balance < MachineUpgradePrice
            || !slot.TryUpgrade()) return false;

        Balance -= MachineUpgradePrice;
        SaveCheckpoint();
        return true;
    }

    public bool TryRecoverMachine(CMachineSlot slot, CShootingManager shooting)
    {
        if (shooting == null || shooting.InFlight || slot == null || !slot.HasMachine
            || slot.MachineData == null || slot.MachineData.Id <= 0
            || shooting.WouldRecoveryBreakOrder(slot)) return false;

        MachineSaveData saved = slot.Capture();
        saved.slotId = string.Empty;
        if (!slot.TryRemove()) return false;
        _storedMachines.Add(saved);
        SaveCheckpoint();
        return true;
    }

    // 업그레이드 레벨, 효과, 가격 및 구매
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

    // 튜토리얼 음료, 당일 메뉴 및 설치 진행
    public static bool IsOpeningDrink(CDrinkSO drink)
    {
        if (drink == null || Progression?.IsReady != true) return false;
        for (int day = 1; day <= 2; day++)
        {
            var orders = Progression.OrdersFor(day);
            for (int i = 0; i < orders.Count; i++)
                if (orders[i].Id == drink.Id) return true;
        }
        return false;
    }

    internal bool HasSeparateTutorialOrders => _useOpeningTutorial && BusinessState != EBusinessState.Closed
        && Progression?.HasSeparateOrders(CurrentDay) == true;

    public bool IsDrinkOnDailyMenu(CDrinkSO drink) => _dailyMenu == null || _dailyMenu.Contains(drink);

    internal IReadOnlyList<CDrinkSO> TutorialOrders =>
        _useOpeningTutorial && BusinessState != EBusinessState.Closed
            ? Progression?.OrdersFor(CurrentDay) ?? System.Array.Empty<CDrinkSO>()
            : System.Array.Empty<CDrinkSO>();

    public int TutorialDrinkId
    {
        get
        {
            var orders = TutorialOrders;
            return ServedOrders < orders.Count ? orders[ServedOrders].Id : -1;
        }
    }

    public void CompleteOpeningWaterPlacement()
    {
        if (NeedsOpeningWaterSetup) _openingWaterPlaced = true;
    }

    public void CompleteOpeningMilkPlacement()
    {
        if (NeedsOpeningMilkSetup) _openingMilkPlaced = true;
    }

    // 영업 시작 전 조건 확인 및 저장
    internal bool TryPrepareBusiness(IReadOnlyCollection<CDrinkSO> menu, bool openingRecipesReady,
        bool thirdDayRecipesReady, out HashSet<CDrinkSO> nextMenu)
    {
        nextMenu = null;
        if (BusinessState != EBusinessState.Closed) return false;
        if (_useOpeningTutorial && Progression?.IsReady != true) return false;
        if (IsUnlockNight(ECafeUnlock.Milk) && (!_openingMilkPlaced || !thirdDayRecipesReady)) return false;

        bool first = TutorialCheck(0, isDay: false);
        if (first || IsUnlockNight(ECafeUnlock.Water))
        {
            if (!first && (!_openingWaterPlaced || !openingRecipesReady)) return false;
            // 첫 두 영업은 그날까지 배운 음료만 판매한다.
            nextMenu = new HashSet<CDrinkSO>(Progression.OrdersFor(1));
            if (!first) nextMenu.UnionWith(Progression.OrdersFor(CurrentDay + 1));
            if (nextMenu.Count == 0) return false;
        }
        else
        {
            if (menu != null && menu.Count == 0) return false;
            nextMenu = menu != null ? new HashSet<CDrinkSO>(menu) : null;
        }

        SaveCheckpoint();
        return !CheckpointSaveFailed;
    }

    // 영업 준비 상태 진입 및 묘기카페 적용
    internal bool StartBusinessPreparation(HashSet<CDrinkSO> nextMenu, string stageId = null)
    {
        if (BusinessState != EBusinessState.Closed || !CanSelectTrickCafeStage(stageId)) return false;

        nextMenu = RestrictTrickCafeMenu(stageId, nextMenu);
        if (nextMenu != null && nextMenu.Count == 0) return false;
        HashSet<CDrinkSO> previousMenu = _dailyMenu;
        int previousOrders = ServedOrders;
        int previousRevenue = DailyRevenue;
        _dailyMenu = nextMenu;
        CurrentDay++;

        ServedOrders = 0;
        DailyRevenue = 0;
        ResetFever();
        _preparationDeadline = Time.timeAsDouble + OpeningPreparationDuration;
        BusinessState = EBusinessState.Preparing;

        // 전환과 기존 영업 준비가 모두 성공한 경우에만 선택한 도전을 적용합니다.
        if (stageId != null)
        {
            _activeTrickCafe = TrickCafe;
            ActiveTrickCafeStageId = stageId;
            try
            {
                _activeTrickCafe.BeginDay(stageId);
            }
            catch (System.Exception exception)
            {
                Debug.LogException(exception, this);
                EndTrickCafeDay();
                BusinessState = EBusinessState.Closed;
                _preparationDeadline = 0d;
                CurrentDay--;
                _dailyMenu = previousMenu;
                ServedOrders = previousOrders;
                DailyRevenue = previousRevenue;
                return false;
            }
        }
        return true;
    }

    // 영업 시간 및 마감 타이머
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

    // 판매가 및 서빙 보상 계산
    public int GetEffectiveSellPrice(int basePrice)
    {
        basePrice = Mathf.Max(0, basePrice);
        int increasePercent = GetUpgradeValue(ECafeUpgrade.DrinkPrice, GetUpgradeLevel(ECafeUpgrade.DrinkPrice));
        // 판매가는 정수 G라서, 소수점이 있는 경우 올림합니다.
        long increasedPrice = basePrice + ((long)basePrice * increasePercent + 99L) / 100L;
        return (int)System.Math.Min(int.MaxValue, increasedPrice);
    }

    public void RecordServedOrder(int sellPrice, int drinkId, bool minimumBounce = false)
        => RecordServedOrder(sellPrice, drinkId, minimumBounce, 100);

    internal void RecordServedOrder(int sellPrice, int drinkId, bool minimumBounce, int rewardPercent)
    {
        if (!CanServeOrders || (IsWaitingForTutorialServe && drinkId != TutorialDrinkId)) return;
        bool tutorialServe = IsWaitingForTutorialServe;
        bool feverActive = IsFeverActive;
        // 판매가 업그레이드를 적용한 뒤 대기시간 보정률을 적용한다. 피버 팁은 별도로 더한다.
        long adjustedPrice = ((long)GetEffectiveSellPrice(sellPrice) * (tutorialServe ? 100 : rewardPercent) + 99L) / 100L;
        int reward = (int)System.Math.Min(int.MaxValue, adjustedPrice + (feverActive ? FeverTip : 0));
        DailyRevenue += reward;
        Balance += reward;
        ServedOrders++;
        Achievements.RecordServe(reward, ServedOrders);
        GrantAchievementRewards();
        if (tutorialServe && !IsWaitingForTutorialServe) StartBusinessClock();

        if (!IsFeverUnlocked || feverActive || !IsTakingOrders) return;
        int charge = ServeFeverCharge + (minimumBounce ? MinimumBounceCharge : 0);
        charge = charge * (100 + FeverSettings.ChargeBonusPercent) / 100;
        _feverCharge = Mathf.Min(FullFeverCharge, _feverCharge + charge);
    }

    // 피버 발동 및 초기화
    public bool TryActivateFever()
    {
        if (!CanActivateFever) return false;
        _feverCharge = 0;
        FeverStartedAt = Time.timeAsDouble;
        _feverDeadline = FeverStartedAt + FeverSettings.Duration;
        Achievements.RecordFever();
        GrantAchievementRewards();
        CSoundManager.Instance?.PlaySE(EEffectSound.FeverStart);
        return true;
    }

    private void ResetFever()
    {
        _feverCharge = 0;
        _feverDeadline = FeverStartedAt = 0d;
    }

    // 영업 마감, 업적 및 묘기카페 결과 저장
    // [추가] 기존 정상 마감 호출 유지
    public void CloseBusiness()
    {
        CloseBusiness(true);
    }

    public void CloseBusiness(bool countTrickClear)
    {
        if (BusinessState == EBusinessState.Closed) return;

        bool wasOpen = BusinessState == EBusinessState.Open;        // [추가] 실제 영업 중이었는지 먼저 기억합니다.
        BusinessState = EBusinessState.Closed;
        _preparationDeadline = 0d;
        _orderDeadline = 0d;
        _closeDeadline = 0d;
        ResetFever();
        // [추가] 실제 정상 영업 마감에서만 클리어를 판정합니다.
        // EndTrickCafeDay 이전이어야 현재 StageSO가 유효합니다.
        if (countTrickClear && wasOpen && _activeTrickCafe is CTrickCafeManager trickCafe)
        {
            // 서빙 수를 전달하여 10잔 목표를 확인합니다.
            trickCafe.OnBusinessClosing(ServedOrders);
        }
        EndTrickCafeDay();
        _dailyMenu = null;
        Achievements.RecordDay(CompletedStoryDays);
        GrantAchievementRewards();
        SaveCheckpoint();
    }

    // 싱글톤 및 진행 중인 묘기카페 정리
    private void OnDestroy()
    {
        if (Instance == this)
        {
            EndTrickCafeDay();
            TrickCafe = null;
            Instance = null;
        }
    }
}
