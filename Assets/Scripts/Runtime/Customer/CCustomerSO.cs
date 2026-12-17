using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Serialization;

public enum ERegularCustomerReward
{
    None,
    MusicPerformance,
    ServeRegularOrders,
}

[Serializable]
public class CustomerDialogueData
{
    [TextArea]
    [SerializeField] private string _customerDialogue;

    [Header("손님 메뉴 주문 정답")]
    [SerializeField] private CDrinkSO _customerOrder;

    public string CustomerDialogue => _customerDialogue;
    public CDrinkSO CustomerOrder => _customerOrder;
}

[Serializable]
public class CustomerDialogueSequence
{
    [TextArea] [SerializeField] private List<string> _lines = new List<string>();

    public IReadOnlyList<string> Lines => _lines;
}

[CreateAssetMenu(fileName = "CustomerSO", menuName = "Sudalcafe/CustomerSO")]
public class CCustomerSO : ScriptableObject
{
    [Header("손님 정보")]
    [Tooltip("양수는 출현, 음수는 출현 제외, 0은 미지정입니다. 비활성화할 때는 기존 ID의 부호만 바꾸세요.")]
    [SerializeField] private int _customerID;
    [SerializeField] private string _customerName;
    [FormerlySerializedAs("_customerPrefab")]
    [SerializeField] private CCustomerActor _actorPrefab;
    [Tooltip("호감도를 채워 단골이 될 수 있는 특별 손님입니다.")]
    [SerializeField] private bool _isSpecialCustomer;

    [Header("손님 대사와 메뉴 주문")]
    [SerializeField] private List<CustomerDialogueData> _customerLists = new List<CustomerDialogueData>();

    [Header("단골 설정")]
    [Min(0)] [SerializeField] private int _requiredAffinity = 2;
    [Tooltip("단골이 된 특별 손님이 마감 뒤 처음 만났을 때 하는 대사입니다.")]
    [TextArea] [SerializeField] private string _firstAfterHoursDialogue;
    [Tooltip("첫 대화 이후에 하는 대사입니다. 비워둘 수 있습니다.")]
    [TextArea] [SerializeField] private string _repeatAfterHoursDialogue;
    [SerializeField] private ERegularCustomerReward _regularCustomerReward;

    [Header("손님 대화")]
    [TextArea] [SerializeField] private List<string> _lingeringDialogue = new List<string>();
    [TextArea] [SerializeField] private List<string> _affinityReachedDialogue = new List<string>();
    [TextArea] [SerializeField] private List<string> _regularFirstDialogue = new List<string>();
    [Tooltip("후보 하나를 선택하면 그 안의 대사를 순서대로 읽습니다.")]
    [SerializeField] private List<CustomerDialogueSequence> _regularRepeatDialogue = new List<CustomerDialogueSequence>();

    public IReadOnlyList<string> LingeringDialogue => _lingeringDialogue;
    public IReadOnlyList<string> AffinityReachedDialogue => _affinityReachedDialogue;
    public IReadOnlyList<string> RegularFirstDialogue => _regularFirstDialogue;
    public IReadOnlyList<CustomerDialogueSequence> RegularRepeatDialogue => _regularRepeatDialogue;

    public int CustomerID => _customerID;
    public string CustomerName => _customerName;
    public CCustomerActor ActorPrefab => _actorPrefab;
    public bool IsSpecialCustomer => _isSpecialCustomer;
    public int RequiredAffinity => Mathf.Max(0, _requiredAffinity);
    public IReadOnlyList<CustomerDialogueData> Orders => _customerLists;
    public string FirstAfterHoursDialogue => _firstAfterHoursDialogue;
    public string RepeatAfterHoursDialogue => _repeatAfterHoursDialogue;
    public ERegularCustomerReward RegularCustomerReward => _regularCustomerReward;

    public string GetOrderSpeech(CustomerDialogueData order)
    {
        CDrinkSO drink = order?.CustomerOrder;
        if (drink == null) return string.Empty;

        if (IsSpecialCustomer && !string.IsNullOrWhiteSpace(order.CustomerDialogue))
            return order.CustomerDialogue;

        return $"{drink.DisplayName} 한 잔 주세요.";
    }
}
