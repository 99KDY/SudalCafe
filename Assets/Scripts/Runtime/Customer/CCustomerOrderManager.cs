using TMPro;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class CCustomerOrderManager : MonoBehaviour
{
    internal const int MaxOrders = 6;
    private const int NormalOrdersPerCycle = 3;
    private const int FriendWeightMultiplier = 3;
    // 특별 손님 우선순위: 보리, 몽글, 호두, 밤톨, 소담, 노을, 구름, 늘봄
    private static readonly int[] PriorityFriendIds = { 52, 56, 53, 58, 51, 57, 54, 55 };
    private const float CardGap = 12f;
    private const float FaceSize = 82f;
    private const float FaceGap = 8f;
    private const float MinGuestCardWidth = 248f;
    private static readonly Vector2 GuestCardSize = new Vector2(310f, 102f);

    [SerializeField] private CCustomerSO[] _customerCatalog;
    [SerializeField] private CWhippedCreamExperiment _whippedCreamExperiment;
    [Tooltip("이 플래그 조합으로 설치하거나 강화할 수 있는 기계의 재료만 새 주문에 사용합니다.")]
    [SerializeField] private EMachineAvailable _orderMachineAvailability = EMachineAvailable.None;
    [SerializeField, Range(1, MaxOrders)] private int _activeOrderLimit = 3;
    [SerializeField] private Image _orderBackground;
    [SerializeField] private TextMeshProUGUI _customerNameLabel;
    [SerializeField] private TextMeshProUGUI _orderLabel;
    [SerializeField] private Color _highlightColor = new Color(0.46f, 0.25f, 0.07f, 1f);

    private readonly CCustomer[] _orders = new CCustomer[MaxOrders];
    private readonly List<CCustomer> _customers = new List<CCustomer>();
    private readonly Image[] _orderCards = new Image[MaxOrders];
    private readonly Image[] _customerFaces = new Image[MaxOrders];
    private readonly COrderPatienceGauge[] _patienceGauges = new COrderPatienceGauge[MaxOrders];
    private readonly double[] _orderPatienceUpdatedAt = new double[MaxOrders];
    private readonly double[] _orderPatienceElapsed = new double[MaxOrders];
    private readonly bool[] _tutorialOrders = new bool[MaxOrders];
    private readonly TextMeshProUGUI[] _customerNames = new TextMeshProUGUI[MaxOrders];
    private readonly TextMeshProUGUI[] _orderLabels = new TextMeshProUGUI[MaxOrders];
    private readonly HashSet<CIngredientSO> _availableIngredients = new HashSet<CIngredientSO>();
    private readonly HashSet<CIngredientSO> _recoveryIngredientsBefore = new HashSet<CIngredientSO>();
    private readonly HashSet<CIngredientSO> _recoveryIngredientsAfter = new HashSet<CIngredientSO>();
    private readonly List<(CCustomer Customer, int MenuStart, int MenuCount, int Weight)> _eligibleCustomers =
        new List<(CCustomer Customer, int MenuStart, int MenuCount, int Weight)>();
    private readonly List<int> _eligibleMenuIndices = new List<int>();
    private Color _normalColor;
    private CCustomer _server;
    private int _highlightedIndex = -1;
    private float _orderTimer;
    private int _ordersIssuedInCycle;
    private bool _customersLoaded;

    private CShootingManager _shooting;
    private CCustomerFloor _customerFloor;
    private Vector2 _orderCardSize;
    private readonly int[] _positionedOrders = new int[MaxOrders];
    private readonly Vector2[] _guestPoints = new Vector2[MaxOrders];

    public CCustomerActor TakeAfterHoursActor(CCustomer customer)
        => _customerFloor != null ? _customerFloor.TakeAfterHoursActor(customer) : null;

    public void CloseCustomerFloor() => _customerFloor?.CloseBusiness();
    internal CCustomer FindNearbyDialogueGuest(Vector3 position, float range) =>
        _customerFloor?.FindNearbyDialogueGuest(position, range);
    internal bool TryGetHallWaitingPose(CCustomer guest, out Pose pose)
    {
        pose = default;
        return _customerFloor != null && _customerFloor.TryGetHallWaitingPose(guest, out pose);
    }

    public void BindShooting(CShootingManager shooting)
    {
        _shooting = shooting;
        _shooting?.BindOrderManager(this);
    }

    // Avoid stranding an accepted order or mandatory tutorial recipe when a machine is recovered.
    internal bool WouldRecoveryBreakOrder(CMachineSlot slot)
    {
        CGameManager manager = CGameManager.Instance;
        if (_shooting == null || slot == null || manager == null || manager.BusinessState == EBusinessState.Closed)
            return false;

        _shooting.CollectInstalledIngredientOptions(_recoveryIngredientsBefore);
        _shooting.CollectInstalledIngredientOptions(_recoveryIngredientsAfter, slot);
        if (_recoveryIngredientsBefore.SetEquals(_recoveryIngredientsAfter)) return false;

        foreach (CCustomer customer in _orders)
            if (RecoveryBreaksRecipe(customer?.CurrentOrder?.CustomerOrder)) return true;

        // 아직 접수되지 않은 다음 필수 주문까지 보호한다.
        var orders = manager.TutorialOrders;
        for (int i = manager.ServedOrders; i < orders.Count; i++)
            if (RecoveryBreaksRecipe(orders[i])) return true;
        return false;
    }

    private bool RecoveryBreaksRecipe(CDrinkSO drink)
    {
        if (drink == null) return false;
        return LosesIngredient(drink.Ingredients) || LosesIngredient(drink.FinishingIngredients);
    }

    private bool LosesIngredient(CIngredientSO[] ingredients)
    {
        if (ingredients == null) return false;
        foreach (CIngredientSO ingredient in ingredients)
            if (ingredient != null && _recoveryIngredientsBefore.Contains(ingredient)
                && !_recoveryIngredientsAfter.Contains(ingredient)) return true;
        return false;
    }

    private void RefreshAvailableIngredients(CGameManager manager)
    {
        // Orders and recipes follow the day unlocks, not the machines currently on the counter.

        EMachineAvailable available = manager?.UsesStoryProgression == true
            ? manager.AvailableMachines : _orderMachineAvailability;
        CMachineSO.CollectAvailableOutputs(available, _availableIngredients);
        if (_whippedCreamExperiment != null && _whippedCreamExperiment.CanUseHandWhip)
            _availableIngredients.Add(_whippedCreamExperiment.HandWhipIngredient);
    }

    public HashSet<CDrinkSO> GetCraftableMenu(IEnumerable<CDrinkSO> drinks)
    {
        RefreshAvailableIngredients(CGameManager.Instance);
        var result = new HashSet<CDrinkSO>();
        foreach (CDrinkSO drink in drinks)
        {
            if (CanMakeDrink(drink)) result.Add(drink);
        }
        return result;
    }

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
        if (_customerNameLabel == null)
            _customerNameLabel = _orderBackground.transform.Find("Customer Name")?.GetComponent<TextMeshProUGUI>();
        _customerNames[0] = _customerNameLabel;
        _orderLabels[0] = _orderLabel;

        // 업그레이드로 주문 한도가 늘어나도 같은 카드 배치를 씀
        RectTransform firstCard = _orderBackground.rectTransform;
        _orderCardSize = firstCard.rect.size;
        float spacing = _orderCardSize.y + CardGap;
        int nameIndex = _customerNameLabel != null ? _customerNameLabel.transform.GetSiblingIndex() : -1;
        int labelIndex = _orderLabel.transform.GetSiblingIndex();
        for (int i = 1; i < MaxOrders; i++)
        {
            Image card = Instantiate(_orderBackground, firstCard.parent, false);
            card.rectTransform.anchoredPosition = firstCard.anchoredPosition + Vector2.down * (spacing * i);
            _orderCards[i] = card;
            if (nameIndex >= 0)
                _customerNames[i] = card.transform.GetChild(nameIndex).GetComponent<TextMeshProUGUI>();
            _orderLabels[i] = card.transform.GetChild(labelIndex).GetComponent<TextMeshProUGUI>();
        }

        Sprite ring = Resources.Load<Sprite>("Icon/Patience/Ring");
        Sprite[] expressions =
        {
            Resources.Load<Sprite>("Icon/Patience/Happy"),
            Resources.Load<Sprite>("Icon/Patience/Neutral"),
            Resources.Load<Sprite>("Icon/Patience/Upset")
        };
        for (int i = 0; i < MaxOrders; i++)
        {
            _patienceGauges[i] = new COrderPatienceGauge(_orderCards[i].rectTransform, ring, expressions);
            _orderPatienceUpdatedAt[i] = -1d;
            Image face = new GameObject("Customer Face", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            face.transform.SetParent(_orderCards[i].transform, false);
            face.preserveAspect = true;
            face.raycastTarget = false;
            _customerFaces[i] = face;
            LayoutFace(face, false);
            // Reserve an icon slot for scenes using the fixed card layout (no customer floor).
            RectTransform card = _orderCards[i].rectTransform;
            card.anchoredPosition += new Vector2(FaceSize + FaceGap, 0f);
            _orderCards[i].gameObject.SetActive(false);
        }

        EnsureCustomersLoaded();
    }

    private void EnsureCustomersLoaded()
    {
        if (_customersLoaded) return;
        _customersLoaded = true;

        // 손님별 주문 상태는 여기서 만들고, 낮 외형은 씬의 Customer Floor가 따로 관리한다.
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

    /// <summary>마감 시점에 홀에 남을 손님으로 결과 목록을 다시 채웁니다.</summary>
    /// <remarks>
    /// 같은 목록을 재사용하므로 이전 결과는 남기지 않습니다.
    /// 초기화된 손님과 기존 잔류 판정을 사용합니다. 결과 조회가 손님 상태를 바꾸면 안 됩니다.
    /// 각 손님의 RequiredAffinity를 사용합니다. 호출부는 재사용할 결과 목록을 전달합니다.
    /// </remarks>
    public void CollectAfterHoursGuests(List<CCustomer> result)
    {
        // TODO: 이번 마감에 남을 손님을 result에 담아 주세요.
        if (result == null) return;                 // 손님정보을 담을 리스트가 없으면 남을 손님 없음
        result.Clear();
        EnsureCustomersLoaded();                    // 손님 정보 목록(데이터) 확인

        foreach (CCustomer customer in _customers)  // 모든 손님을 확인
        {
            if (customer == null) continue;         // 손님 오브젝트가 없으면 건너뜀
            if (customer.CanStayAfterClosing())     // 이번 마감에 남을 수 있는 손님이면 결과 목록에 추가
            {
                result.Add(customer);
            }
        }
    }

    // The saved regular flag is permanent, even if a friend's furniture is later stored.
    private int GetRegularGuestUnlockLimit(CGameManager manager)
    {
        if (manager?.UsesStoryProgression != true) return int.MaxValue;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        if (manager.IsDebugDayTwelveMode) return int.MaxValue;
#endif
        int count = 0;
        foreach (CCustomer customer in _customers)
            if (customer.CustomerData.IsSpecialCustomer
                && CCustomerProgressStore.IsRegular(customer.CustomerData.CustomerID)) count++;
        return count;
    }

    public bool HasCraftableRegularOrder(HashSet<CDrinkSO> menu)
    {
        EnsureCustomersLoaded();
        CGameManager manager = CGameManager.Instance;
        RefreshAvailableIngredients(manager);
        int regularLimit = GetRegularGuestUnlockLimit(manager);

        // 영업 첫 주문은 일반 손님이라, 특별 손님 메뉴만 골랐으면 첫 주문이 들어오지 않음
        foreach (CCustomer customer in _customers)
        {
            if (customer.CustomerData.IsSpecialCustomer || customer.CustomerData.RequiredRegularCount > regularLimit) continue;
            foreach (CustomerDialogueData order in customer.CustomerData.Orders)
            {
                CDrinkSO drink = order?.CustomerOrder;
                if (menu.Contains(drink) && CanMakeDrink(drink)
                    && (manager?.TutorialCheck(0, isDay: false) != true || CGameManager.IsOpeningDrink(drink))) return true;
            }
        }

        return false;
    }

    public void BeginBusinessDay()
    {
        EnsureCustomersLoaded();
        _customerFloor = FindObjectOfType<CCustomerFloor>();
        if (_customerFloor != null && _customerFloor.gameObject.scene != gameObject.scene) _customerFloor = null;
        _customerFloor?.Clear();
        _server = null;
        foreach (CCustomer customer in _customers) customer.BeginBusinessDay();
    }

    internal void SpawnResidentGuests()
    {
        if (_customerFloor == null || CGameManager.Instance?.AllowsSpecialGuests == false) return;
#if UNITY_EDITOR
        CGameManager manager = CGameManager.Instance;
        foreach (CCustomer customer in _customers)
        {
            int id = customer.CustomerData.CustomerID;
            if (manager != null && manager.IsDebugVisitPending(id)
                && _customerFloor.TryStartResidentVisit(customer))
                manager.CompleteDebugVisit(id);
        }
#endif
        foreach (CCustomer customer in _customers)
            if (customer.CanVisitAsResident) _customerFloor.TryStartResidentVisit(customer);
    }

    private void Update()
    {
        if (_customerFloor != null)
        {
            for (int i = 0; i < _orders.Length; i++)
            {
                if (_orders[i] != null && !_orderCards[i].gameObject.activeSelf
                    && _customerFloor.IsAtOrderSpot(_orders[i])) ShowOrderCard(i);
            }
        }

        CGameManager manager = CGameManager.Instance;
        // 영업 준비 중이거나 낮에 단골 첫 대화를 마친 경우
        if (_server == null && _customerFloor != null && manager != null && manager.CanMakeDrinks
            && manager.ServingFriend != null && manager.AllowsSpecialGuests)
        {
            foreach (CCustomer friend in _customers)
            {
                if (friend.CustomerData != manager.ServingFriend) continue;
                if (_customerFloor.TryStartServing(friend)) _server = friend;
                break;
            }
        }

        if (manager == null || manager.CanServeOrders) UpdatePatience();
        if (manager != null && !manager.IsTakingOrders)
        {
            if (manager.IsClosing && System.Array.TrueForAll(_orders, order => order == null))
                manager.CloseBusiness();
            return;
        }

        int capacity = CGameManager.Instance != null ? CGameManager.Instance.CustomerCapacity : _activeOrderLimit;
        int emptyIndex = System.Array.IndexOf(_orders, null, 0, Mathf.Clamp(capacity, 1, MaxOrders));
        if (emptyIndex < 0) return;
        int tutorialDrinkId = manager?.TutorialDrinkId ?? -1;
        if (tutorialDrinkId >= 0 && System.Array.Exists(_orders, order => order != null)) return;

        // 빈칸이 있을 때만 일반 또는 피버 간격을 잰다.
        _orderTimer += Time.deltaTime;
        if (_orderTimer < (manager?.CustomerOrderInterval ?? CGameManager.DefaultOrderInterval))
        {
            return;
        }

        _orderTimer = 0f;
        bool specialTurn = _ordersIssuedInCycle == NormalOrdersPerCycle && manager?.AllowsSpecialGuests != false;
        CCustomer customer;
        int orderIndex;
        bool tutorialOrder = tutorialDrinkId >= 0;
        if (!TryPickOrder(specialTurn && !tutorialOrder, out customer, out orderIndex,
            out bool hasCraftableOrder, tutorialDrinkId))
        {
            if (tutorialOrder || !specialTurn || hasCraftableOrder
                || !TryPickOrder(false, out customer, out orderIndex, out _)) return;
        }

        if (!customer.TryStartOrder(orderIndex)) return;
        CustomerDialogueData order = customer.CurrentOrder;
        if (!tutorialOrder || manager?.HasSeparateTutorialOrders != true)
            _ordersIssuedInCycle = (_ordersIssuedInCycle + 1) % (NormalOrdersPerCycle + 1);

        _orders[emptyIndex] = customer;
        _tutorialOrders[emptyIndex] = tutorialOrder;
        _orderPatienceUpdatedAt[emptyIndex] = -1d;
        _orderPatienceElapsed[emptyIndex] = 0d;
        string customerName = customer.CustomerData.CustomerName;
        string speech = customer.CustomerData.GetOrderSpeech(order);
        TextMeshProUGUI nameLabel = _customerNames[emptyIndex];
        if (nameLabel != null)
        {
            nameLabel.text = customerName;
            _orderLabels[emptyIndex].text = speech;
        }
        else
        {
            _orderLabels[emptyIndex].text = customerName + "\n" + speech;
        }
        if (_customerFloor == null || !_customerFloor.StartOrder(customer, emptyIndex, capacity)) ShowOrderCard(emptyIndex);
    }

    private void LateUpdate()
    {
        if (_customerFloor == null) return;

        var parent = (RectTransform)_orderBackground.transform.parent;
        Rect safe = Screen.safeArea;
        RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, safe.min, null, out Vector2 min);
        RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, safe.max, null, out Vector2 max);
        const float edge = 12f;
        Vector2 whip = default;
        bool whipVisible = _whippedCreamExperiment != null && _whippedCreamExperiment.TryGetSourcePoint(out Vector2 whipScreen)
            && RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, whipScreen, null, out whip);
        float top = max.y - 128f;
        if (whipVisible) top = Mathf.Min(top, whip.y - 81f);
        float bottom = min.y + 64f;
        int count = 0;
        for (int i = 0; i < _orders.Length; i++)
        {
            if (_orders[i] == null || !_orderCards[i].gameObject.activeSelf
                || !_customerFloor.TryGetOrderScreenPoint(_orders[i], out Vector2 screen)) continue;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, screen, null, out _guestPoints[i]);
            _positionedOrders[count++] = i;
        }

        if (count == 0) return;
        float height = GuestCardSize.y;
        float half = height * 0.5f;
        float ceiling = top - half;
        for (int row = 0; row < count; row++)
        {
            int i = _positionedOrders[row];
            var rect = _orderCards[i].rectTransform;
            Vector2 point = _guestPoints[i];
            float roomForRemaining = bottom + half + (count - row - 1) * (height + CardGap);
            float y = Mathf.Clamp(point.y, roomForRemaining, ceiling);
            ceiling = y - height - CardGap;

            float faceSpan = _customerFaces[i].gameObject.activeSelf ? FaceSize + FaceGap : 0f;
            float targetRight = Mathf.Min(point.x - edge, max.x - edge);
            float width = Mathf.Clamp(targetRight - (min.x + edge + faceSpan), MinGuestCardWidth, GuestCardSize.x);
            width = Mathf.Min(width, Mathf.Max(1f, max.x - min.x - edge * 2f - faceSpan));
            float right = Mathf.Clamp(targetRight, min.x + edge + faceSpan + width, max.x - edge);

            rect.anchorMin = rect.anchorMax = parent.pivot;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = new Vector2(right - width * 0.5f, y);
            rect.sizeDelta = new Vector2(width, height);

            // 이미지의 꼬리만 오른쪽을 향하게 하고 글자는 원래 방향으로 보이게 한다.
            rect.localScale = new Vector3(-1f, 1f, 1f);
            if (_customerNames[i] != null) _customerNames[i].rectTransform.localScale = rect.localScale;
            _orderLabels[i].rectTransform.localScale = rect.localScale;
            _patienceGauges[i].SetMirrored(true);
            if (_customerFaces[i].rectTransform.localScale.x > 0f)
                LayoutFace(_customerFaces[i], true);
        }
    }

    private static void LayoutFace(Image face, bool mirrored)
    {
        RectTransform rect = face.rectTransform;
        rect.anchorMin = rect.anchorMax = new Vector2(mirrored ? 1f : 0f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = new Vector2(FaceSize, FaceSize);
        rect.anchoredPosition = new Vector2((mirrored ? 1f : -1f) * (FaceGap + FaceSize * 0.5f), 0f);
        rect.localScale = new Vector3(mirrored ? -1f : 1f, 1f, 1f);
    }

    private void ShowOrderCard(int index)
    {
        Image face = _customerFaces[index];
        face.sprite = _orders[index]?.CustomerData.FaceIcon;
        face.gameObject.SetActive(face.sprite != null);
        _orderCards[index].gameObject.SetActive(true);
        _orderPatienceUpdatedAt[index] = Time.timeAsDouble;
        _orderPatienceElapsed[index] = 0d;
        if (_tutorialOrders[index]) _patienceGauges[index].Hide();
        else _patienceGauges[index].Show();
        CSoundManager.Instance?.PlaySE(EEffectSound.OrderAppear);
    }

    private void UpdatePatience()
    {
        double now = Time.timeAsDouble;
        for (int i = 0; i < MaxOrders; i++)
        {
            if (_orders[i] == null || _tutorialOrders[i] || _orderPatienceUpdatedAt[i] < 0d) continue;
            double elapsed = AccumulatePatience(i, now);
            if (elapsed >= COrderPatienceGauge.TimeoutSeconds) ExpireOrder(i);
            else _patienceGauges[i].Update(elapsed);
        }
    }

    private double AccumulatePatience(int index, double now)
    {
        double previous = _orderPatienceUpdatedAt[index];
        if (!_tutorialOrders[index] && previous >= 0d)
        {
            CGameManager manager = CGameManager.Instance;
            _orderPatienceElapsed[index] += manager != null
                ? manager.GetOrderPatienceDelta(previous, now) : System.Math.Max(0d, now - previous);
        }
        _orderPatienceUpdatedAt[index] = now;
        return _orderPatienceElapsed[index];
    }

    private void ExpireOrder(int index)
    {
        CCustomer customer = _orders[index];
        if (customer == null) return;
        customer.CancelTimedOutOrder();
        if (_highlightedIndex == index) ClearHighlight();
        ClearOrderSlot(index);
        _customerFloor?.OrderTimedOut(customer);
    }

    private void ClearOrderSlot(int index)
    {
        _orders[index] = null;
        _orderPatienceUpdatedAt[index] = -1d;
        _orderPatienceElapsed[index] = 0d;
        _tutorialOrders[index] = false;
        _patienceGauges[index]?.Hide();
        if (_orderCards[index] != null) _orderCards[index].gameObject.SetActive(false);
    }

    private bool TryPickOrder(bool special, out CCustomer customer, out int orderIndex,
        out bool hasCraftableOrder, int preferredDrinkId = -1)
    {
        customer = null;
        orderIndex = -1;
        hasCraftableOrder = false;
        CGameManager manager = CGameManager.Instance;
        if (special && manager?.AllowsSpecialGuests == false) return false;
        RefreshAvailableIngredients(manager);

        _eligibleCustomers.Clear();
        _eligibleMenuIndices.Clear();
        int priorityFriendId = special ? FindPriorityFriendId() : -1;
        int regularLimit = special ? int.MaxValue : GetRegularGuestUnlockLimit(manager);
        int totalWeight = 0;
        foreach (CCustomer candidate in _customers)
        {
            if (candidate == _server || candidate.CustomerData.IsSpecialCustomer != special
                || (!special && candidate.CustomerData.RequiredRegularCount > regularLimit)) continue;

            // 카드에 올라간 손님은 주문 상태와 카드가 함께 정리될 때까지 기다림.
            bool hasActiveOrder = candidate.CurrentOrder != null || System.Array.IndexOf(_orders, candidate) >= 0;
            hasActiveOrder |= _customerFloor != null && !_customerFloor.CanOrder(candidate);
            int menuStart = _eligibleMenuIndices.Count;
            var menus = candidate.CustomerData.Orders;
            for (int menuIndex = 0; menuIndex < menus.Count; menuIndex++)
            {
                CDrinkSO drink = menus[menuIndex]?.CustomerOrder;
                bool onMenu = preferredDrinkId >= 0 ? drink?.Id == preferredDrinkId
                    : manager == null || manager.IsDrinkOnDailyMenu(drink);
                if (!onMenu || !CanMakeDrink(drink)) continue;

                // 주문 중이어도 만들 수 있는 메뉴가 있으면 이번 특별 손님 차례는 기다림
                hasCraftableOrder = true;
                if (hasActiveOrder) break;
                _eligibleMenuIndices.Add(menuIndex);
            }

            int menuCount = _eligibleMenuIndices.Count - menuStart;
            if (menuCount > 0)
            {
                int weight = GetCustomerWeight(candidate, priorityFriendId);
                _eligibleCustomers.Add((candidate, menuStart, menuCount, weight));
                totalWeight += weight;
            }
        }

        if (_eligibleCustomers.Count == 0) return false;

        // Weight the customer first, then choose one of their orderable drinks.
        int draw = Random.Range(0, totalWeight);
        int selectedIndex = 0;
        while (draw >= _eligibleCustomers[selectedIndex].Weight)
            draw -= _eligibleCustomers[selectedIndex++].Weight;
        var selected = _eligibleCustomers[selectedIndex];
        customer = selected.Customer;
        int menu = Random.Range(selected.MenuStart, selected.MenuStart + selected.MenuCount);
        orderIndex = _eligibleMenuIndices[menu];
        return true;
    }

    // Priority remains on the first unfinished friend; if they cannot order now,
    // their weight is not transferred to a later friend.
    private int FindPriorityFriendId()
    {
        foreach (int id in PriorityFriendIds)
            foreach (CCustomer friend in _customers)
                if (friend.CustomerData.CustomerID == id
                    && friend.CustomerData.IsSpecialCustomer && !friend.HasMaxAffinity)
                    return id;
        return -1;
    }

    private static int GetCustomerWeight(CCustomer customer, int priorityFriendId)
    {
        if (!customer.CustomerData.IsSpecialCustomer || customer.HasMaxAffinity) return 1;
        int weight = customer.HasInstalledFurniture ? FriendWeightMultiplier : 1;
        if (customer.CustomerData.CustomerID == priorityFriendId)
            weight *= FriendWeightMultiplier;
        return weight;
    }

    private bool CanMakeDrink(CDrinkSO drink) => CanMakeDrinkWith(drink, _availableIngredients);

    private bool CanMakeDrinkWith(CDrinkSO drink, HashSet<CIngredientSO> availableIngredients)
    {
        if (drink == null || (_whippedCreamExperiment != null
            && !_whippedCreamExperiment.CanFinishRecipe(drink))) return false;
        int ingredientCount = (drink.Ingredients?.Length ?? 0) + (drink.FinishingIngredients?.Length ?? 0);
        return ingredientCount > 0 && CanMakeWithAvailableIngredients(drink.Ingredients, availableIngredients)
            && CanMakeWithAvailableIngredients(drink.FinishingIngredients, availableIngredients);
    }

    private static bool CanMakeWithAvailableIngredients(CIngredientSO[] ingredients, HashSet<CIngredientSO> availableIngredients)
    {
        if (ingredients == null) return true;

        foreach (CIngredientSO ingredient in ingredients)
        {
            if (ingredient == null || !availableIngredients.Contains(ingredient)) return false;
        }

        return true;
    }

    public bool TryGetTutorialOrderPoint(int drinkId, out Vector2 point)
    {
        for (int i = 0; i < _orders.Length; i++)
        {
            if (_orders[i]?.CurrentOrder?.CustomerOrder?.Id != drinkId || !_orderCards[i].isActiveAndEnabled) continue;

            RectTransform card = _orderCards[i].rectTransform;
            point = RectTransformUtility.WorldToScreenPoint(null, card.TransformPoint(card.rect.center));
            return true;
        }

        point = default;
        return false;
    }

    public bool UpdateOrderHighlight(Vector2 screenPosition)
    {
        int index = FindOrderAt(screenPosition);
        SetHighlighted(index);
        return index >= 0;
    }

    public bool IsOverActiveOrder(Vector2 screenPosition) => FindOrderAt(screenPosition) >= 0;

    private int FindOrderAt(Vector2 screenPosition)
    {
        // Overlay Canvas라 카메라 없이 마우스 화면 위치로 검사
        for (int i = 0; i < MaxOrders; i++)
        {
            if (_orders[i] != null && _orderCards[i].isActiveAndEnabled
                && (RectTransformUtility.RectangleContainsScreenPoint(_orderCards[i].rectTransform, screenPosition)
                    || (_customerFaces[i].isActiveAndEnabled
                        && RectTransformUtility.RectangleContainsScreenPoint(_customerFaces[i].rectTransform, screenPosition))))
                return i;
        }

        CCustomer guest = _customerFloor != null ? _customerFloor.FindOrderGuestAt(screenPosition) : null;
        if (guest == null) return -1;

        int index = System.Array.IndexOf(_orders, guest);
        return index >= 0 && _orderCards[index].isActiveAndEnabled ? index : -1;
    }

    // 대기시간은 Update에서 피버와 만료를 반영했다. 같은 메뉴 중 가장 오래 기다린 일반 주문을 고른다.
    internal bool TryAutoServe(CDrinkSO drink, int bounceCount)
    {
        CGameManager manager = CGameManager.Instance;
        if (_server == null || !isActiveAndEnabled || manager == null || !manager.CanServeOrders
            || !manager.AllowsSpecialGuests || manager.ServingFriend != _server.CustomerData
            || manager.IsWaitingForTutorialServe || !manager.IsDrinkOnDailyMenu(drink)
            || _whippedCreamExperiment?.IsDragging == true) return false;

        int target = -1;
        for (int i = 0; i < MaxOrders; i++)
        {
            CCustomer customer = _orders[i];
            if (customer == null || customer.CustomerData.IsSpecialCustomer || _tutorialOrders[i]
                || customer.CurrentOrder?.CustomerOrder != drink || _orderPatienceUpdatedAt[i] < 0d
                || !_orderCards[i].isActiveAndEnabled) continue;
            if (target < 0 || _orderPatienceElapsed[i] > _orderPatienceElapsed[target]) target = i;
        }
        return TryServeAt(target, drink, bounceCount);
    }

    public bool TryServeOrder(CDrinkSO drink, int bounceCount = -1)
        => TryServeAt(_highlightedIndex, drink, bounceCount);

    private bool TryServeAt(int servedIndex, CDrinkSO drink, int bounceCount)
    {
        CGameManager manager = CGameManager.Instance;
        if (servedIndex < 0 || (manager != null && !manager.CanServeOrders)) return false;

        CCustomer customer = _orders[servedIndex];
        if (customer == null || customer.CurrentOrder == null || drink == null
            || _orderPatienceUpdatedAt[servedIndex] < 0d) return false;
        double elapsed = AccumulatePatience(servedIndex, Time.timeAsDouble);
        if (!_tutorialOrders[servedIndex] && elapsed >= COrderPatienceGauge.TimeoutSeconds)
        {
            ExpireOrder(servedIndex);
            return false;
        }
        int rewardPercent = _tutorialOrders[servedIndex] ? 100 : COrderPatienceGauge.RewardPercent(elapsed);
        if (!customer.TryServe(drink))
        {
            CSoundManager.Instance?.PlaySE(EEffectSound.ServeRejected);
            return false;
        }

        if (_highlightedIndex == servedIndex) ClearHighlight();
        ClearOrderSlot(servedIndex);
        CSoundManager.Instance?.PlaySE(EEffectSound.ServeSuccess);
        manager?.RecordServedOrder(drink.SellPrice, drink.Id, drink.IsMinimumBounce(bounceCount), rewardPercent);
        _customerFloor?.Served(customer, drink);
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
            ClearOrderSlot(i);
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
