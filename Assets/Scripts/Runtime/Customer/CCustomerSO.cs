using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Serialization;

// One content reward per special friend. Explicit values keep serialized SOs stable.
public enum EFriendUnlockContent
{
    None = 0,
    FriendNotebook = 1,
    AchievementBoard = 2,
    ChangeBgm = 3,
    Piano = 4,
    Violin = 5,
    Bass = 6,
    Saxophone = 7,
    TrickCafe = 8
}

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

    [Tooltip("비워 두면 음료와 관계없이 후보가 됩니다.")]
    [SerializeField] private CDrinkSO _requiredServedDrink;
    [Tooltip("이번 방문에 실제로 연주를 들은 이후에만 후보가 됩니다.")]
    [SerializeField] private bool _requiresHeardPerformance;

    public IReadOnlyList<string> Lines => _lines;
    public CDrinkSO RequiredServedDrink => _requiredServedDrink;
    public bool RequiresHeardPerformance => _requiresHeardPerformance;
}

[CreateAssetMenu(fileName = "CustomerSO", menuName = "Sudalcafe/CustomerSO")]
public class CCustomerSO : ScriptableObject
{
    [Header("손님 정보")]
    [Tooltip("양수는 출현, 음수는 출현 제외, 0은 미지정입니다. 비활성화할 때는 기존 ID의 부호만 바꾸세요.")]
    [SerializeField] private int _customerID;
    [SerializeField] private string _customerName;
    [SerializeField] private string _species;
    [Tooltip("대화 이름표에 사용하는 손님의 메인 컬러입니다.")]
    [ColorUsage(false)]
    [SerializeField] private Color _mainColor = new Color32(238, 217, 181, 255);
    [FormerlySerializedAs("_customerPrefab")]
    [SerializeField] private CCustomerActor _actorPrefab;
    [Tooltip("Local position correction when playing the seated drink animation on a dining chair.")]
    [SerializeField] private Vector3 _drinkSeatOffset;
    [SerializeField] private Sprite _faceIcon;
    [Tooltip("호감도를 채워 단골이 될 수 있는 특별 손님입니다.")]
    [SerializeField] private bool _isSpecialCustomer;
    [SerializeField, Min(0)] private int _requiredRegularCount;

    [Header("손님 대사와 메뉴 주문")]
    [SerializeField] private List<CustomerDialogueData> _customerLists = new List<CustomerDialogueData>();

    [Header("단골 설정")]
    [Min(0)] [SerializeField] private int _requiredAffinity = 2;
    [Tooltip("가구 목록에서 사용하는 ID입니다. 보유 여부가 아닌 설치 여부를 확인할 때 사용합니다.")]
    [SerializeField] private string _preferredFurnitureId;
    [Tooltip("단골이 된 특별 손님이 마감 뒤 처음 만났을 때 하는 대사입니다.")]
    [TextArea] [SerializeField] private string _firstAfterHoursDialogue;
    [Tooltip("첫 대화 이후에 하는 대사입니다. 비워둘 수 있습니다.")]
    [TextArea] [SerializeField] private string _repeatAfterHoursDialogue;
    [SerializeField] private ERegularCustomerReward _regularCustomerReward;
    [Tooltip("단골 첫 대화를 마치면 해금되는 콘텐츠")]
    [SerializeField] private EFriendUnlockContent _unlockContent;
    [Tooltip("악기 연주용 캐릭터 프리팹. 일반 손님 외형은 ActorPrefab을 유지합니다.")]
    [SerializeField] private CCustomerActor _performancePrefab;

    [Header("손님 대화")]
    [TextArea] [SerializeField] private List<string> _lingeringDialogue = new List<string>();
    [SerializeField] private List<CustomerDialogueSequence> _lingeringDialogueOptions = new List<CustomerDialogueSequence>();
    [TextArea] [SerializeField] private List<string> _affinityReachedDialogue = new List<string>();
    [TextArea] [SerializeField] private List<string> _regularFirstDialogue = new List<string>();
    [TextArea] [SerializeField] private List<string> _firstPerformanceDialogue = new List<string>();
    [Tooltip("항목 하나가 대사 후보입니다. 음료가 지정된 항목은 해당 음료를 서빙한 경우에만 사용합니다.")]
    [SerializeField] private List<CustomerDialogueSequence> _regularRepeatDialogue = new List<CustomerDialogueSequence>();

    public IReadOnlyList<string> LingeringDialogue => _lingeringDialogue;
    public IReadOnlyList<CustomerDialogueSequence> LingeringDialogueOptions => _lingeringDialogueOptions;
    public IReadOnlyList<string> AffinityReachedDialogue => _affinityReachedDialogue;
    public IReadOnlyList<string> RegularFirstDialogue => _regularFirstDialogue;
    public IReadOnlyList<string> FirstPerformanceDialogue => _firstPerformanceDialogue;
    public IReadOnlyList<CustomerDialogueSequence> RegularRepeatDialogue => _regularRepeatDialogue;

    public int CustomerID => _customerID;
    public string KoreanName => _customerName;
    public string CustomerName => CLocale.Get($"customer.{Math.Abs(_customerID)}.name", _customerName);
    public string Species => CLocale.Get($"customer.{Math.Abs(_customerID)}.species", _species);
    public Color MainColor => _mainColor;
    public CCustomerActor ActorPrefab => _actorPrefab;
    public Vector3 DrinkSeatOffset => _drinkSeatOffset;
    public CCustomerActor PerformancePrefab => _performancePrefab;
    public Sprite FaceIcon => _faceIcon;
    public bool IsSpecialCustomer => _isSpecialCustomer;
    public int RequiredRegularCount => Mathf.Max(0, _requiredRegularCount);
    public int RequiredAffinity => Mathf.Max(0, _requiredAffinity);
    public string PreferredFurnitureId => _preferredFurnitureId;
    public IReadOnlyList<CustomerDialogueData> Orders => _customerLists;
    public string FirstAfterHoursDialogue => CLocale.Translate(_firstAfterHoursDialogue);
    public string RepeatAfterHoursDialogue => CLocale.Translate(_repeatAfterHoursDialogue);
    public ERegularCustomerReward RegularCustomerReward => _regularCustomerReward;
    public EFriendUnlockContent UnlockContent => _unlockContent;

    public string GetOrderSpeech(CustomerDialogueData order)
    {
        CDrinkSO drink = order?.CustomerOrder;
        if (drink == null) return string.Empty;

        if (IsSpecialCustomer && !string.IsNullOrWhiteSpace(order.CustomerDialogue))
            return CLocale.Translate(order.CustomerDialogue);

        return string.Format(CLocale.Get("customer.order.generic", "{0} 한 잔 주세요."), drink.DisplayName);
    }
}
