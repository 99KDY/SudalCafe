using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class CCustomerOrderManager : MonoBehaviour
{
    private const int MaxOrders = 3;
    private const int NormalOrdersPerCycle = 3;
    private const float OrderDelay = 3f;
    private const float CardGap = 16f;

    [SerializeField] private CCustomerSO[] _customerCatalog;
    [Tooltip("이 플래그 조합으로 설치하거나 강화할 수 있는 기계의 재료만 새 주문에 사용합니다.")]
    [SerializeField] private EMachineAvailable _orderMachineAvailability = EMachineAvailable.None;
    [SerializeField] private Image _orderBackground;
    [SerializeField] private Text _orderLabel;
    [SerializeField] private Color _highlightColor = new Color(0.46f, 0.25f, 0.07f, 1f);

    private readonly CCustomer[] _orders = new CCustomer[MaxOrders];
    private readonly List<CCustomer> _customers = new List<CCustomer>();
    private readonly Image[] _orderCards = new Image[MaxOrders];
    private readonly Text[] _orderLabels = new Text[MaxOrders];
    private readonly HashSet<CIngredientSO> _availableIngredients = new HashSet<CIngredientSO>();
    private Color _normalColor;
    private int _highlightedIndex = -1;
    private float _orderTimer;
    private int _ordersIssuedInCycle;
    private int _nextNormalCustomer;
    private int _nextSpecialCustomer;

    private void Start()
    {
        if (_orderBackground == null || _orderLabel == null)
        {
            if (_orderBackground != null) _orderBackground.gameObject.SetActive(false);
            enabled = false;
            return;
        }

        _normalColor = _orderBackground.color;
        _orderCards[0] = _orderBackground;
        _orderLabels[0] = _orderLabel;

        // 카드는 처음에 세 개 만들어두고 주문이 들어오면 하나씩 켬
        RectTransform firstCard = _orderBackground.rectTransform;
        float spacing = firstCard.rect.height + CardGap;
        for (int i = 1; i < MaxOrders; i++)
        {
            Image card = Instantiate(_orderBackground, firstCard.parent, false);
            card.rectTransform.anchoredPosition = firstCard.anchoredPosition + Vector2.down * (spacing * i);
            _orderCards[i] = card;
            _orderLabels[i] = card.GetComponentInChildren<Text>(true);
        }

        for (int i = 0; i < MaxOrders; i++)
        {
            _orderCards[i].gameObject.SetActive(false);
        }

        // 손님 모델은 아직 띄우지 않고, 주문 상태를 들고 있을 오브젝트만 만듦
        var catalog = _customerCatalog != null && _customerCatalog.Length > 0
            ? _customerCatalog : Resources.LoadAll<CCustomerSO>("SODatas/CustomerSO");
        // ID를 안 넣었거나 이미 같은 번호의 손님이 있으면 건너뜀
        var customerIds = new HashSet<int>();
        foreach (CCustomerSO data in catalog)
        {
            if (data == null || data.CustomerID <= 0 || !customerIds.Add(data.CustomerID))
                continue;

            var customerObject = new GameObject(data.CustomerName);
            customerObject.transform.SetParent(transform, false);
            CCustomer customer = customerObject.AddComponent<CCustomer>();
            customer.Initialize(data);
            _customers.Add(customer);
        }

        _customers.Sort((left, right) => left.CustomerData.CustomerID.CompareTo(right.CustomerData.CustomerID));
    }

    private void OnEnable()
    {
        foreach (CCustomer customer in _customers) customer.BeginBusinessDay();
    }

    private void Update()
    {
        CGameManager manager = CGameManager.Instance;
        if (manager != null && manager.BusinessState != EBusinessState.Open) return;

        int emptyIndex = System.Array.IndexOf(_orders, null);
        if (emptyIndex < 0)
        {
            return;
        }

        if (manager != null)
        {
            // 마지막 잔을 넘겨서 주문이 더 들어오지 않게, 이미 떠 있는 주문도 같이 셈
            int totalOrders = manager.ServedOrders;
            for (int i = 0; i < MaxOrders; i++)
            {
                if (_orders[i] != null) totalOrders++;
            }
            if (totalOrders >= CGameManager.OrderGoal) return;
        }

        // 빈칸이 있을 때만 시간을 재고 3초 지나면 위쪽 빈칸부터 채움
        _orderTimer += Time.deltaTime;
        if (_orderTimer < OrderDelay)
        {
            return;
        }

        _orderTimer = 0f;
        bool specialTurn = _ordersIssuedInCycle == NormalOrdersPerCycle;
        if (!TryPickOrder(specialTurn, out CCustomer customer, out int orderIndex, out bool hasCraftableOrder))
        {
            // Fall back only if no special recipe can be made, not if the special customer is busy.
            if (!specialTurn || hasCraftableOrder
                || !TryPickOrder(false, out customer, out orderIndex, out _)) return;
        }

        if (!customer.TryStartOrder(orderIndex)) return;
        CustomerDialogueData order = customer.CurrentOrder;
        _ordersIssuedInCycle = (_ordersIssuedInCycle + 1) % (NormalOrdersPerCycle + 1);
        int nextCustomer = (_customers.IndexOf(customer) + 1) % _customers.Count;
        if (customer.CustomerData.IsSpecialCustomer) _nextSpecialCustomer = nextCustomer;
        else _nextNormalCustomer = nextCustomer;

        _orders[emptyIndex] = customer;
        _orderLabels[emptyIndex].text = customer.CustomerData.CustomerName + "\n" + customer.CustomerData.GetOrderSpeech(order);
        _orderCards[emptyIndex].gameObject.SetActive(true);
        CSoundManager.Instance?.PlaySE(EEffectSound.OrderAppear);
    }

    private bool TryPickOrder(bool special, out CCustomer customer, out int orderIndex,
        out bool hasCraftableOrder)
    {
        customer = null;
        orderIndex = -1;
        hasCraftableOrder = false;
        CMachineSO.CollectAvailableOutputs(_orderMachineAvailability, _availableIngredients);

        int start = special ? _nextSpecialCustomer : _nextNormalCustomer;
        for (int offset = 0; offset < _customers.Count; offset++)
        {
            CCustomer candidate = _customers[(start + offset) % _customers.Count];
            if (candidate.CustomerData.IsSpecialCustomer != special) continue;

            var menus = candidate.CustomerData.Orders;
            for (int menuOffset = 0; menuOffset < menus.Count; menuOffset++)
            {
                int menuIndex = (candidate.NextOrderIndex + menuOffset) % menus.Count;
                CDrinkSO drink = menus[menuIndex]?.CustomerOrder;
                if (drink == null) continue;

                int ingredientCount = (drink.Ingredients?.Length ?? 0) + (drink.FinishingIngredients?.Length ?? 0);
                if (ingredientCount == 0 || !CanMakeWithAvailableIngredients(drink.Ingredients)
                    || !CanMakeWithAvailableIngredients(drink.FinishingIngredients)) continue;

                hasCraftableOrder = true;
                if (candidate.CurrentOrder != null) break;

                customer = candidate;
                orderIndex = menuIndex;
                return true;
            }
        }

        return false;
    }

    private bool CanMakeWithAvailableIngredients(CIngredientSO[] ingredients)
    {
        if (ingredients == null) return true;

        foreach (CIngredientSO ingredient in ingredients)
        {
            if (ingredient == null || !_availableIngredients.Contains(ingredient)) return false;
        }

        return true;
    }

    public bool UpdateOrderHighlight(Vector2 screenPosition)
    {
        // Overlay Canvas라 카메라 없이 마우스 화면 위치로 검사
        for (int i = 0; i < MaxOrders; i++)
        {
            if (_orders[i] != null && _orderCards[i].isActiveAndEnabled
                && RectTransformUtility.RectangleContainsScreenPoint(_orderCards[i].rectTransform, screenPosition))
            {
                SetHighlighted(i);
                return true;
            }
        }

        ClearHighlight();
        return false;
    }

    public bool TryServeOrder(CDrinkSO drink)
    {
        CGameManager manager = CGameManager.Instance;
        if (_highlightedIndex < 0 || (manager != null && manager.BusinessState != EBusinessState.Open))
        {
            return false;
        }

        int servedIndex = _highlightedIndex;
        CCustomer customer = _orders[servedIndex];
        if (customer == null || customer.CurrentOrder == null || drink == null) return false;
        if (!customer.TryServe(drink))
        {
            CSoundManager.Instance?.PlaySE(EEffectSound.ServeRejected);
            return false;
        }

        ClearHighlight();
        _orders[servedIndex] = null;
        _orderCards[servedIndex].gameObject.SetActive(false);
        CSoundManager.Instance?.PlaySE(EEffectSound.ServeSuccess);
        if (manager != null) manager.RecordServedOrder(drink.SellPrice);
        return true;
    }

    private void OnDisable()
    {
        ClearHighlight();
        _orderTimer = 0f;
        _ordersIssuedInCycle = 0;
        for (int i = 0; i < MaxOrders; i++)
        {
            if (_orders[i] != null) _orders[i].CancelOrder();
            _orders[i] = null;
            if (_orderCards[i] != null) _orderCards[i].gameObject.SetActive(false);
        }
    }

    public void ClearHighlight() => SetHighlighted(-1);

    private void SetHighlighted(int index)
    {
        // 카드 안에 계속 있는 동안에는 색을 다시 바꿀 필요 없음
        if (_highlightedIndex == index)
        {
            return;
        }

        if (_highlightedIndex >= 0) _orderCards[_highlightedIndex].color = _normalColor;
        _highlightedIndex = index;
        if (_highlightedIndex >= 0) _orderCards[_highlightedIndex].color = _highlightColor;
    }
}
