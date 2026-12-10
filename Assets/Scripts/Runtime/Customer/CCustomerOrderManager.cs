using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class CCustomerOrderManager : MonoBehaviour
{
    private const int MaxOrders = 3;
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
    private readonly List<(CCustomer Customer, CustomerDialogueData Order)> _availableOrders =
        new List<(CCustomer Customer, CustomerDialogueData Order)>();
    private Color _normalColor;
    private int _highlightedIndex = -1;
    private float _orderTimer;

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
        if (!TryPickOrder(out CCustomer customer, out CustomerDialogueData order)
            || !customer.TryStartOrder(order)) return;

        _orders[emptyIndex] = customer;
        _orderLabels[emptyIndex].text = customer.CustomerData.CustomerName + "\n" + customer.CurrentOrder.CustomerDialogue;
        _orderCards[emptyIndex].gameObject.SetActive(true);
        CSoundManager.Instance?.PlaySE(EEffectSound.OrderAppear);
    }

    private bool TryPickOrder(out CCustomer customer, out CustomerDialogueData order)
    {
        customer = null;
        order = null;
        CMachineSO.CollectAvailableOutputs(_orderMachineAvailability, _availableIngredients);
        _availableOrders.Clear();

        foreach (CCustomer candidate in _customers)
        {
            if (candidate.CurrentOrder != null) continue;

            foreach (CustomerDialogueData candidateOrder in candidate.CustomerData.Orders)
            {
                CDrinkSO drink = candidateOrder?.CustomerOrder;
                if (drink == null || string.IsNullOrWhiteSpace(candidateOrder.CustomerDialogue)) continue;

                int ingredientCount = (drink.Ingredients?.Length ?? 0) + (drink.FinishingIngredients?.Length ?? 0);
                if (ingredientCount > 0 && CanMakeWithAvailableIngredients(drink.Ingredients)
                    && CanMakeWithAvailableIngredients(drink.FinishingIngredients))
                {
                    _availableOrders.Add((candidate, candidateOrder));
                }
            }
        }

        if (_availableOrders.Count == 0) return false;

        var selected = _availableOrders[Random.Range(0, _availableOrders.Count)];
        customer = selected.Customer;
        order = selected.Order;
        return true;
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
        if (manager != null) manager.RecordServedOrder();
        return true;
    }

    private void OnDisable()
    {
        ClearHighlight();
        _orderTimer = 0f;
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
