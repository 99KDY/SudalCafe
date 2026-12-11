using UnityEngine;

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

    public CCustomerSO CustomerData => _customerData;
    public CustomerDialogueData CurrentOrder => _currentOrder;
    public int Affinity => CCustomerProgressStore.GetAffinity(_customerData != null ? _customerData.CustomerID : 0);
    public bool VisitedToday => _visitedToday;
    public bool HasSeenFirstAfterHoursDialogue => _customerData != null
        && CCustomerProgressStore.HasSeenFirstAfterHoursDialogue(_customerData.CustomerID);

    /// <summary>손님을 생성한 직후에 호출해 주세요. 주문을 시작하기 전에 해당 손님의 SO를 연결합니다.</summary>
    public void Initialize(CCustomerSO data)
    {
        _customerData = data;
    }

    /// <summary>새 영업을 시작할 때 오늘 방문 여부와 남아 있는 주문을 초기화합니다.</summary>
    public void BeginBusinessDay()
    {
        _visitedToday = false;
        CancelOrder();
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
        return true;
    }

    /// <summary>정답 음료를 받으면 현재 주문을 비웁니다. 특별 손님의 호감도는 1 올려 저장합니다.</summary>
    /// <remarks>true가 반환된 경우에만 주문 카드와 탁자 잔을 비우고 완료 횟수를 올려 주세요.</remarks>
    public bool TryServe(CDrinkSO drink)
    {
        if (_currentOrder == null || drink == null || _currentOrder.CustomerOrder != drink) return false;

        CancelOrder();
        if (_customerData != null && _customerData.IsSpecialCustomer)
            CCustomerProgressStore.IncreaseAffinity(_customerData.CustomerID);
        return true;
    }

    /// <summary>마감 등으로 주문을 취소합니다. 마감 후 잔류 여부를 판단할 수 있도록 그날 방문 기록은 보존합니다.</summary>
    public void CancelOrder()
    {
        _currentOrder = null;
    }

    /// <summary>영업이 끝난 직후 홀에 남을 손님인지 판단합니다.</summary>
    public bool CanStayAfterClosing(CRegularCustomerSettingsSO settings)
    {
        // TODO: 손님 SO와 공통 설정이 있는지 확인해 주세요. 오늘 방문한 특별 손님의 Affinity가 RequiredAffinity(호감도 기준) 이상이면 true를 반환해 주세요.
        // 호출부에서는 마감할 때 이 결과를 사용하고, BeginBusinessDay는 다음 영업을 시작할 때 호출해 주세요.
        if (_customerData == null || settings == null) return false;    // 손님 SO나 공통 설정이 없으면 홀에 남을 수 없음
        if (!_customerData.IsSpecialCustomer || !_visitedToday) return false;   // 특별 손님이 아니거나 오늘 방문하지 않은 손님은 홀에 남을 수 없음

        return Affinity >= settings.RequiredAffinity;       // 호감도가 기준 이상이면 홀에 남을 수 있음
    }

    /// <summary>마감 후 손님과 상호작용할 때 보여 줄 대사를 선택합니다.</summary>
    public bool TryGetAfterHoursDialogue(CRegularCustomerSettingsSO settings, out string dialogue)
    {
        // TODO: 홀에 남은 손님인지 확인한 뒤, 첫 대화 완료 여부에 따라 SO의 첫 대사나 반복 대사를 골라 주세요.
        // 보여 줄 대사가 비어 있으면 false를 반환해 주세요. 대사를 조회할 때는 완료 여부를 변경하지 마세요.

        dialogue = null;
        if (!CanStayAfterClosing(settings)) return false;   // 홀에 남을 수 없는 손님이면 대사 없음

        string dialoguechoice;
        if (HasSeenFirstAfterHoursDialogue)
        {
            dialoguechoice = _customerData.RepeatAfterHoursDialogue;
        }
        else
        {
            dialoguechoice = _customerData.FirstAfterHoursDialogue;
        }
        
        if (string.IsNullOrWhiteSpace(dialoguechoice)) return false;

        dialogue = dialoguechoice;
        return true;
    }

    /// <summary>플레이어가 마감 후 첫 대화를 끝까지 봤을 때 대화 UI에서 호출해 주세요.</summary>
    public void CompleteAfterHoursDialogue()
    {
        if (_customerData == null) return;
        CCustomerProgressStore.MarkFirstAfterHoursDialogueSeen(_customerData.CustomerID);
    }
}
