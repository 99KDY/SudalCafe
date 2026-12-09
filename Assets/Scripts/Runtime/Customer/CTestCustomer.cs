using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.UI;

public class CTestCustomer : MonoBehaviour
{
    private const int MaxOrders = 3;
    private const float OrderDelay = 3f;
    private const float CardGap = 16f;

    [SerializeField] private CDrinkSO[] _possibleOrders;
    [Tooltip("이 플래그 조합으로 설치하거나 강화할 수 있는 기계의 재료만 새 주문에 사용합니다.")]
    [SerializeField] private EMachineAvailable _orderMachineAvailability = EMachineAvailable.None;
    [SerializeField] private Image _orderBackground;
    [SerializeField] private Text _orderLabel;
    [SerializeField] private Color _highlightColor = new Color(0.46f, 0.25f, 0.07f, 1f);

    private readonly CDrinkSO[] _orders = new CDrinkSO[MaxOrders];
    private readonly Image[] _orderCards = new Image[MaxOrders];
    private readonly Text[] _orderLabels = new Text[MaxOrders];
    private readonly Image[] _orderIcons = new Image[MaxOrders];
    private float _orderLabelLeftInset;
    private readonly HashSet<CIngredientSO> _availableIngredients = new HashSet<CIngredientSO>();
    private readonly List<CDrinkSO> _availableOrders = new List<CDrinkSO>();
    private Color _normalColor;
    private int _highlightedIndex = -1;
    private float _orderTimer;

    private void Start()
    {
        // 주문 후보나 UI가 안들어가있으면 카드 끄기
        if (_possibleOrders == null || _possibleOrders.Length == 0
            || _orderBackground == null || _orderLabel == null)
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

        _orderLabelLeftInset = _orderLabel.rectTransform.offsetMin.x;
        for (int i = 0; i < MaxOrders; i++)
        {
            Image icon = new GameObject("Order Drink Icon", typeof(Image)).GetComponent<Image>();
            RectTransform rect = icon.rectTransform;
            rect.SetParent(_orderCards[i].rectTransform, false);
            rect.anchorMin = rect.anchorMax = new Vector2(0f, 0.5f);
            rect.anchoredPosition = new Vector2(32f, 0f);
            rect.sizeDelta = new Vector2(48f, 48f);
            icon.preserveAspect = true;
            icon.raycastTarget = false;
            _orderIcons[i] = icon;
            _orderCards[i].gameObject.SetActive(false);
        }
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
        CDrinkSO drink = PickOrder(_orderMachineAvailability);
        if (drink == null) return;

        _orders[emptyIndex] = drink;
        _orderLabels[emptyIndex].text = MakeOrderText(drink);
        Image icon = _orderIcons[emptyIndex];
        icon.sprite = drink.Icon;
        icon.enabled = icon.sprite != null;
        RectTransform label = _orderLabels[emptyIndex].rectTransform;
        label.offsetMin = new Vector2(icon.enabled ? 60f : _orderLabelLeftInset, label.offsetMin.y);
        _orderCards[emptyIndex].gameObject.SetActive(true);
    }

    private CDrinkSO PickOrder(EMachineAvailable available)
    {
        // 새 주문을 뽑기 직전에 설치 가능한 기계와 강화 출력으로 후보를 다시 확인
        CMachineSO.CollectAvailableOutputs(available, _availableIngredients);
        _availableOrders.Clear();
        foreach (CDrinkSO drink in _possibleOrders)
        {
            if (drink == null) continue;

            int ingredientCount = (drink.Ingredients?.Length ?? 0) + (drink.FinishingIngredients?.Length ?? 0);
            if (ingredientCount > 0 && CanMakeWithAvailableIngredients(drink.Ingredients)
                && CanMakeWithAvailableIngredients(drink.FinishingIngredients))
            {
                _availableOrders.Add(drink);
            }
        }

        return _availableOrders.Count > 0 ? _availableOrders[Random.Range(0, _availableOrders.Count)] : null;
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

    private static string MakeOrderText(CDrinkSO drink)
    {
        var text = new StringBuilder("손님 주문\n<size=24>");
        text.Append(drink.Name).Append("</size>");

        int basicCount = drink.Ingredients?.Length ?? 0;
        int finishingCount = drink.FinishingIngredients?.Length ?? 0;
        if (basicCount + finishingCount == 0) return text.ToString();

        // 기본 재료는 +로 묶고, 순서대로 넣어야 하는 마무리 재료는 화살표로 이어줌
        text.Append("\n<size=16>");
        for (int i = 0; i < basicCount; i++)
        {
            if (i > 0) text.Append(" + ");
            text.Append(drink.Ingredients[i].Name);
        }
        for (int i = 0; i < finishingCount; i++)
        {
            if (basicCount > 0 || i > 0) text.Append(" → ");
            text.Append(drink.FinishingIngredients[i].Name);
        }

        return text.Append("</size>").ToString();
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
        // 주문이랑 같은 음료를 놓았을 때만 칸을 비움
        if (_highlightedIndex < 0 || drink == null || _orders[_highlightedIndex] != drink
            || (manager != null && manager.BusinessState != EBusinessState.Open))
        {
            return false;
        }

        int servedIndex = _highlightedIndex;
        ClearHighlight();
        _orders[servedIndex] = null;
        _orderCards[servedIndex].gameObject.SetActive(false);
        if (manager != null) manager.RecordServedOrder();
        return true;
    }

    private void OnDisable()
    {
        ClearHighlight();
        _orderTimer = 0f;
        for (int i = 0; i < MaxOrders; i++)
        {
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
