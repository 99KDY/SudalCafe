using System.Collections.Generic;
using UnityEngine;

internal enum EGuestDialogueCompletion { None, LegacyFirst, RegularFirst, FirstPerformance }

/// <summary>
/// 손님 한 명의 주문 상태와 서빙 결과를 관리합니다.
/// 현재 CCustomerOrderManager에서 주문을 선택하고 카드를 표시합니다.
/// 서빙에 성공하면 CCustomerOrderManager가 CGameManager에 완료를 알립니다.
/// </summary>
/// <remarks>
/// 손님 이름과 대사는 CustomerSO에 두고, 현재 주문과 오늘 방문 여부는 인스턴스에 보관합니다.
/// 호감도와 첫 대화 완료 여부는 CustomerID로 저장소에서 읽습니다. 같은 손님을 다시 생성할 때는 같은 ID를 사용해 주세요.
/// </remarks>
public class CCustomer : MonoBehaviour
{
    [SerializeField] private CCustomerSO _customerData;

    private CustomerDialogueData _currentOrder;
    private bool _visitedToday;
    private CDrinkSO _servedDrink;
    private bool _heardPerformance;

    public CCustomerSO CustomerData => _customerData;
    public CustomerDialogueData CurrentOrder => _currentOrder;
    public double Affinity => CCustomerProgressStore.GetAffinity(CustomerId);
    public bool VisitedToday => _visitedToday;
    public bool HasSeenFirstAfterHoursDialogue => _customerData != null
        && CCustomerProgressStore.HasSeenFirstAfterHoursDialogue(_customerData.CustomerID);
    private int CustomerId => _customerData != null ? _customerData.CustomerID : 0;
    private bool HasPreferredFurniture => _customerData != null && !string.IsNullOrWhiteSpace(_customerData.PreferredFurnitureId);
    internal bool HasInstalledFurniture => HasPreferredFurniture
        && CGameManager.Instance?.FindFurniture(_customerData.PreferredFurnitureId)?.placed == true;
    internal bool HasMaxAffinity => _customerData != null && Affinity >= _customerData.RequiredAffinity;
    internal bool CanVisitAsResident => _customerData != null && _customerData.IsSpecialCustomer
        && (HasMaxAffinity || IsRegular);
    internal bool NeedsPreferredFurniture => HasPreferredFurniture && HasMaxAffinity && !IsRegular;
    internal bool IsMissingPreferredFurniture => HasPreferredFurniture && !HasInstalledFurniture;
    internal bool CanTalkDuringVisit => _customerData != null && _customerData.IsSpecialCustomer
        && HasPreferredFurniture && _currentOrder == null && (_servedDrink != null || HasMaxAffinity);
    internal bool CanTalkAfterClosing => CanStayAfterClosing() && (HasPreferredFurniture
        || !string.IsNullOrWhiteSpace(HasSeenFirstAfterHoursDialogue
            ? _customerData.RepeatAfterHoursDialogue : _customerData.FirstAfterHoursDialogue));
    internal bool IsTalking { get; set; }
    internal bool IsRegular => _customerData != null && _customerData.IsSpecialCustomer
        && (HasPreferredFurniture
            ? HasInstalledFurniture && CCustomerProgressStore.IsRegular(CustomerId)
                && (HasMaxAffinity || CCustomerProgressStore.HasSeenRegularFirstDialogue(CustomerId))
            : HasMaxAffinity);

    internal bool TryGetPreferredFurniturePose(out Pose pose, bool requireRegular = true)
    {
        pose = default;
        if (!HasPreferredFurniture || (requireRegular && !IsRegular)) return false;

        CFurnitureSaveData placement = CGameManager.Instance?.FindFurniture(_customerData.PreferredFurnitureId);
        CCafeFurnitureItem item = CCafeFurnitureRules.Find(_customerData.PreferredFurnitureId);
        if (placement?.placed != true || item == null) return false;

        pose = CCafeFurnitureRules.FriendPose(item, placement);
        return true;
    }

    internal bool CanPerform => IsRegular && _customerData.PerformancePrefab != null
        && CGameManager.Instance?.IsFriendContentUnlocked(_customerData.UnlockContent) == true;

    // Portable instruments face the hall; the piano must stay at its installed pose.
    internal void RefreshPerformance(CCustomerActor actor, bool allowed = true)
    {
        if (actor == null) return;
        if (!allowed || !CanPerform || !TryGetPreferredFurniturePose(out Pose home)
            || (actor.transform.position - home.position).sqrMagnitude > .04f)
        {
            actor.StopPerformance();
            return;
        }

        if (!actor.TryStartPerformance(_customerData.PerformancePrefab, _customerData.PreferredFurnitureId)) return;
        if (_customerData.PreferredFurnitureId == "piano")
        {
            // Sodam's animated piano sits 0.75 m in front of the actor, rotated 180 degrees.
            // The furniture stand pose already places Sodam 0.75 m in front of its mount.
            // Facing the keys makes the animated piano coincide with the installed piano.
            actor.transform.SetPositionAndRotation(home.position, home.rotation);
        }
        else
        {
            actor.transform.rotation = home.rotation * Quaternion.Euler(0f, 180f, 0f);
        }
        if (actor.IsPerformanceLoop) ReportHeardPerformance();
    }

    /// <summary>손님을 생성한 직후에 호출해 주세요. 주문을 시작하기 전에 해당 손님의 SO를 연결합니다.</summary>
    public void Initialize(CCustomerSO data)
    {
        _customerData = data;
    }

    /// <summary>새 영업을 시작할 때 오늘 방문 여부와 남아 있는 주문을 초기화합니다.</summary>
    public void BeginBusinessDay()
    {
        _visitedToday = false;
        BeginVisit();
        CancelOrder();
    }

    internal void BeginResidentVisit()
    {
        BeginVisit();
        _visitedToday = true;
        RefreshRegularStatus();
    }

    internal void BeginVisit()
    {
        _servedDrink = null;
        _heardPerformance = false;
    }

    // 실제 연주 시스템에서 이 손님이 곡을 들었을 때 호출한다.
    public void ReportHeardPerformance()
    {
        if (_visitedToday) _heardPerformance = true;
    }

    /// <summary>호출부가 선택한 주문을 등록합니다. 성공하면 CurrentOrder에서 카드에 표시할 대사를 읽을 수 있습니다.</summary>
    /// <returns>정답 음료가 있고 진행 중인 주문이 없을 때만 true를 반환합니다.</returns>
    public bool TryStartOrder(int orderIndex)
    {
        if (_currentOrder != null || _customerData == null) return false;

        var orders = _customerData.Orders;
        if (orderIndex < 0 || orderIndex >= orders.Count) return false;
        CustomerDialogueData order = orders[orderIndex];
        if (order?.CustomerOrder == null) return false;

        _visitedToday = true;
        _currentOrder = order;
        RefreshRegularStatus();
        return true;
    }

    /// <summary>정답 음료를 받으면 주문을 비우고 특별 손님의 호감도를 올립니다.</summary>
    /// <remarks>true가 반환된 경우에만 주문 카드와 탁자 잔을 비우고 완료 횟수를 올려 주세요.</remarks>
    public bool TryServe(CDrinkSO drink)
    {
        if (_currentOrder == null || drink == null || _currentOrder.CustomerOrder != drink) return false;

        CancelOrder();
        _servedDrink = drink;
        if (_customerData.IsSpecialCustomer)
        {
            CCustomerProgressStore.RecordServedDrink(CustomerId, drink.Id);
            if (HasPreferredFurniture)
                CCustomerProgressStore.IncreaseAffinity(CustomerId, HasInstalledFurniture ? 2.5 : 1.0, _customerData.RequiredAffinity);
            else
                CCustomerProgressStore.IncreaseAffinity(CustomerId, 1.0);
            RefreshRegularStatus();
            CGameManager.Instance?.RefreshFriendAchievements();
        }
        return true;
    }

    private void RefreshRegularStatus()
    {
        if (_customerData == null || !_customerData.IsSpecialCustomer || IsRegular
            || !HasMaxAffinity || !HasInstalledFurniture) return;
        CCustomerProgressStore.MarkRegular(CustomerId);
    }

    /// <summary>마감 등으로 주문을 취소합니다. 마감 후 잔류 여부를 판단할 수 있도록 그날 방문 기록은 보존합니다.</summary>
    public void CancelOrder()
    {
        _currentOrder = null;
    }

    /// <summary>영업이 끝난 직후 홀에 남을 손님인지 판단합니다.</summary>
    internal void CancelTimedOutOrder()
    {
        CancelOrder();
        // This visit ended without service; the guest does not remain after closing.
        _visitedToday = false;
    }

    public bool CanStayAfterClosing()
    {
        return _visitedToday && CanVisitAsResident;
    }

    internal bool TryGetDialogue(bool afterHours, List<string> lines, out EGuestDialogueCompletion completion)
    {
        lines.Clear();
        completion = EGuestDialogueCompletion.None;
        if (afterHours ? !CanStayAfterClosing() : !CanTalkDuringVisit) return false;
        RefreshRegularStatus();

        if (!HasPreferredFurniture)
        {
            string legacy = HasSeenFirstAfterHoursDialogue
                ? _customerData.RepeatAfterHoursDialogue : _customerData.FirstAfterHoursDialogue;
            if (string.IsNullOrWhiteSpace(legacy)) return false;
            if (!HasSeenFirstAfterHoursDialogue) completion = EGuestDialogueCompletion.LegacyFirst;
            lines.Add(legacy);
            return true;
        }

        if (NeedsPreferredFurniture)
            return AddLines(_customerData.AffinityReachedDialogue, lines);

        if (!IsRegular)
        {
            if (AddRandomCandidate(_customerData.LingeringDialogueOptions, lines)) return true;
            string selected = null;
            int count = 0;
            foreach (string line in _customerData.LingeringDialogue)
                if (!string.IsNullOrWhiteSpace(line) && Random.Range(0, ++count) == 0) selected = line;
            if (selected == null) return false;
            lines.Add(CLocale.Translate(selected));
            return true;
        }

        if (!CCustomerProgressStore.HasSeenRegularFirstDialogue(CustomerId)
            && AddLines(_customerData.RegularFirstDialogue, lines))
        {
            completion = EGuestDialogueCompletion.RegularFirst;
            return true;
        }

        if (_heardPerformance && !CCustomerProgressStore.HasSeenFirstPerformanceDialogue(CustomerId)
            && AddLines(_customerData.FirstPerformanceDialogue, lines))
        {
            completion = EGuestDialogueCompletion.FirstPerformance;
            return true;
        }

        return AddRandomCandidate(_customerData.RegularRepeatDialogue, lines);
    }

    private bool AddRandomCandidate(IReadOnlyList<CustomerDialogueSequence> choices, List<string> lines)
    {
        CustomerDialogueSequence selected = null;
        int count = 0;
        foreach (CustomerDialogueSequence choice in choices)
        {
            if (choice == null || (choice.RequiresHeardPerformance && !_heardPerformance)
                || (choice.RequiredServedDrink != null && choice.RequiredServedDrink != _servedDrink)) continue;
            bool hasLine = false;
            foreach (string line in choice.Lines)
                if (!string.IsNullOrWhiteSpace(line)) { hasLine = true; break; }
            if (hasLine && Random.Range(0, ++count) == 0) selected = choice;
        }
        return selected != null && AddLines(selected.Lines, lines);
    }

    private static bool AddLines(IReadOnlyList<string> source, List<string> lines)
    {
        foreach (string line in source)
            if (!string.IsNullOrWhiteSpace(line)) lines.Add(CLocale.Translate(line));
        return lines.Count > 0;
    }

    internal void CompleteDialogue(EGuestDialogueCompletion completion)
    {
        CGameManager manager = CGameManager.Instance;
        if (manager != null)
            manager.CompleteGuestDialogue(CustomerId, completion, _customerData?.IsSpecialCustomer == true);
        else
            CCustomerProgressStore.CompleteDialogue(CustomerId, completion);
    }
}
