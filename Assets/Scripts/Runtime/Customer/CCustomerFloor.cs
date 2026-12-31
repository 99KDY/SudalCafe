using System.Collections.Generic;
using UnityEngine;

// 손님 이동과 외형만 관리한다. 주문과 보상은 기존 주문 매니저에서 처리한다.
public sealed class CCustomerFloor : MonoBehaviour
{
    [SerializeField] private CCustomerActor _regularPrefab;
    [SerializeField] private CCustomerActor _specialPrefab;
    [SerializeField] private GameObject _cupVisual;
    [SerializeField] private Camera _viewCamera;
    [SerializeField] private Transform _outside;
    [SerializeField] private Transform _door;
    [SerializeField] private Transform _entranceDoor;
    [SerializeField] private float _doorOpenAngle = -90f;
    [SerializeField, Min(1f)] private float _doorTurnSpeed = 200f;
    [SerializeField] private Transform _aisle;
    [SerializeField] private Transform _firstOrderSpot;
    [SerializeField] private Transform _lastOrderSpot;
    [SerializeField, Min(0f)] private float _orderCounterGap = 0.10f;
    // The countertop extends 4.8 cm beyond its collider. Measure from the visible edge.
    [SerializeField] private float _orderCounterFaceOffset = 0.332f;
    [SerializeField] private Transform _sodamWaitingSpot;
    [SerializeField] private Transform _boriWaitingSpot;
    [SerializeField] private Transform _serverSpot;
    [SerializeField, Min(0.1f)] private float _walkSpeed = 2.8f;
    [SerializeField, Min(0f)] private float _minimumSeatedDrinkSeconds = 30f;
    [SerializeField, Min(0f)] private float _lingerSeconds = 20f;
    [SerializeField, Min(1f)] private float _reorderSeconds = 24f;
    [SerializeField, Range(0f, 1f)] private float _leaveImmediatelyChance = 0.5f;

    private const float ScaleTransitionSeconds = 0.4f;
    private enum VisitState { ToOrder, Ordering, Drinking, Lingering, Staying, Leaving, Serving }
    private static readonly float[] DrinkDepthOffsets = { 0f, -0.9f, 0.9f, -1.8f, 1.8f };
    private static readonly float[] DrinkSideOffsets = { 0.55f, 1f, 1.45f };
    private const float DrinkClearance = 0.3f;
    // 실제 음용 자세를 기준으로 큰 손님의 몸과 꼬리까지 겹치지 않도록 간격 확보.
    private const float DrinkSpotSeparation = 2.1f;

    private sealed class Visit
    {
        public CCustomerActor Actor;
        public CCustomerActor Prefab;
        public Renderer[] Renderers;
        public Bounds OrderBounds;
        public float OrderCounterFaceX;
        public float OrderPoseReadyAt;
        public bool OrderPoseAdjusted;
        public VisitState State;
        public float NextAction;
        public Vector3 OrderSpot;
        public Vector3 RoamSpot;
        public Vector3 QueueScale;
        public Vector3 ScaleFrom;
        public Vector3 ScaleTo;
        public float ScaleElapsed = ScaleTransitionSeconds;
        public VisitState AfterDrink;
        public Pose DrinkPose;
        public bool HasDrinkPose;
        public bool DrinkStarted;
        public Pose? DrinkChair;
        public readonly Queue<Vector3> Route = new Queue<Vector3>();
    }

    private readonly Dictionary<CCustomer, Visit> _visits = new Dictionary<CCustomer, Visit>();
    private readonly List<CCustomer> _departed = new List<CCustomer>();
    private Mesh _orderPoseMesh;
    private readonly List<Vector3> _orderPoseVertices = new List<Vector3>();
    private BoxCollider[] _hallFurniture;
    private Quaternion _closedDoorRotation;

    private void Awake()
    {
        // The split entrance exists in both the release scene and the art test scene.
        if (_entranceDoor == null)
        {
            foreach (GameObject root in gameObject.scene.GetRootGameObjects())
            {
                if (root.name != "EntranceDoor") continue;
                _entranceDoor = root.transform;
                break;
            }
        }

        if (_entranceDoor != null) _closedDoorRotation = _entranceDoor.localRotation;
    }

    private void LateUpdate()
    {
        if (_entranceDoor == null) return;

        CGameManager manager = CGameManager.Instance;
        bool open = manager != null && (manager.BusinessState == EBusinessState.Open
            || (manager.BusinessState == EBusinessState.Closed && _visits.Count > 0));

        // After-hours guests are removed from _visits when their actors are transferred.
        // Departing guests stay in _visits until their outside route has finished.
        Quaternion target = open
            ? _closedDoorRotation * Quaternion.Euler(0f, _doorOpenAngle, 0f)
            : _closedDoorRotation;
        _entranceDoor.localRotation = Quaternion.RotateTowards(
            _entranceDoor.localRotation, target, _doorTurnSpeed * Time.deltaTime);
    }

    public bool CanOrder(CCustomer customer)
        => !_visits.TryGetValue(customer, out Visit visit)
            || (visit.State == VisitState.Staying && !customer.IsTalking && Time.time >= visit.NextAction);

    // Regular guests can visit without occupying an order slot.
    internal bool TryStartResidentVisit(CCustomer customer)
    {
        if (_visits.ContainsKey(customer)) return true;
        if (_aisle == null || _firstOrderSpot == null || _lastOrderSpot == null) return false;
        CCustomerActor prefab = customer.CustomerData.ActorPrefab ?? _specialPrefab;
        if (prefab == null) return false;

        var visit = new Visit
        {
            Prefab = prefab,
            State = VisitState.Staying,
            OrderSpot = (_firstOrderSpot.position + _lastOrderSpot.position) * 0.5f,
            RoamSpot = _aisle.position,
            NextAction = Time.time + _reorderSeconds
        };
        // Prefer an unoccupied furniture position; otherwise reserve a table or aisle spot.
        if (customer.TryGetPreferredFurniturePose(out Pose home, requireRegular: false)
            && (customer.CanPerform || IsGuestSpotFree(visit, home.position)))
            visit.DrinkPose = home;
        else if (!TryFindDrinkPose(visit, out visit.DrinkPose)
            && !TryFindFallbackDrinkPose(visit, out visit.DrinkPose))
        {
            // 홀에 빈자리가 없어도 근무할 친구는 마감 후 돌아올 위치만 정한다.
            if (_serverSpot == null || CGameManager.Instance?.ServingFriend != customer.CustomerData) return false;
            visit.DrinkPose = new Pose(_aisle.position, _firstOrderSpot.rotation);
        }

        visit.HasDrinkPose = true;
        visit.Actor = Instantiate(prefab, visit.DrinkPose.position, visit.DrinkPose.rotation, transform);
        visit.Renderers = visit.Actor.GetComponentsInChildren<Renderer>();
        visit.ScaleTo = visit.Actor.transform.localScale;
        _visits.Add(customer, visit);
        customer.BeginResidentVisit();
        return true;
    }

    // 낮에 해금해도 홀에 있는 단골을 그대로 알바 자리로 옮긴다.
    internal bool TryStartServing(CCustomer customer)
    {
        if (_serverSpot == null || customer.IsTalking || customer.CurrentOrder != null) return false;
        if (!TryStartResidentVisit(customer)) return false;

        Visit visit = _visits[customer];
        if (visit.State != VisitState.Staying && visit.State != VisitState.Lingering) return false;
        visit.State = VisitState.Serving;
        visit.Route.Clear();
        visit.Actor.SetWalking(false);
        visit.Actor.transform.SetPositionAndRotation(_serverSpot.position, _serverSpot.rotation);
        visit.Actor.transform.localScale = Vector3.Scale(visit.Prefab.transform.localScale, _serverSpot.localScale);
        return true;
    }

    public bool StartOrder(CCustomer customer, int index, int capacity)
    {
        if (_outside == null || _door == null || _aisle == null || _firstOrderSpot == null || _lastOrderSpot == null) return false;

        if (!_visits.TryGetValue(customer, out Visit visit))
        {
            customer.BeginVisit();
            CCustomerActor prefab = customer.CustomerData.ActorPrefab
                ?? (customer.CustomerData.IsSpecialCustomer ? _specialPrefab : _regularPrefab);
            if (prefab == null) return false;

            CCustomerActor actor = Instantiate(prefab, _outside.position, _outside.rotation, transform);
            visit = new Visit { Actor = actor, Prefab = prefab, Renderers = actor.GetComponentsInChildren<Renderer>(), ScaleTo = actor.transform.localScale };
            _visits.Add(customer, visit);
            visit.Route.Enqueue(_door.position);
            visit.Route.Enqueue(_aisle.position);
        }
        else
        {
            visit.Actor.StopPerformance();
            visit.Actor.SetDrinking(false);
            visit.Actor.ClearCarriedCup();
            visit.Route.Clear();
            visit.Route.Enqueue(new Vector3(_aisle.position.x, visit.Actor.transform.position.y, visit.Actor.transform.position.z));
        }

        visit.QueueScale = visit.Prefab.transform.localScale * (capacity > 3 ? 0.62f : 0.78f);
        SetScaleTarget(visit, visit.Prefab.transform.localScale);
        visit.OrderSpot = Vector3.Lerp(_firstOrderSpot.position, _lastOrderSpot.position,
            (index + 0.5f) / capacity);
        // Approach a safe point first, then align the actual idle mesh after scaling.
        visit.OrderCounterFaceX = visit.OrderSpot.x + _orderCounterFaceOffset;
        visit.OrderSpot.x = Mathf.MoveTowards(visit.OrderSpot.x, _aisle.position.x, 0.15f);
        visit.OrderPoseReadyAt = -1f;
        visit.OrderPoseAdjusted = false;
        visit.RoamSpot = new Vector3(_aisle.position.x, visit.OrderSpot.y, visit.OrderSpot.z);
        visit.Route.Enqueue(visit.RoamSpot);
        visit.Route.Enqueue(visit.OrderSpot);
        visit.State = VisitState.ToOrder;
        return true;
    }

    public bool IsAtOrderSpot(CCustomer customer)
        => !_visits.TryGetValue(customer, out Visit visit) || visit.State == VisitState.Ordering;

    internal bool TryGetHallWaitingPose(CCustomer customer, out Pose pose)
    {
        pose = default;
        if (!customer.IsMissingPreferredFurniture) return false;

        Transform spot = customer.CustomerData.CustomerID switch
        {
            51 => _sodamWaitingSpot,
            52 => _boriWaitingSpot,
            _ => null
        };
        if (spot == null) return false;
        pose = new Pose(spot.position, spot.rotation);
        return true;
    }

    public bool TryGetOrderScreenPoint(CCustomer customer, out Vector2 point)
    {
        point = default;
        if (_viewCamera == null || !_visits.TryGetValue(customer, out Visit visit)
            || visit.State != VisitState.Ordering) return false;

        if (!TryProjectOrderBounds(visit.OrderBounds, out Rect bounds)) return false;
        point = new Vector2(bounds.xMin, bounds.center.y);
        return true;
    }

    private bool TryProjectOrderBounds(Bounds bounds, out Rect rect)
    {
        Vector2 min = new Vector2(float.PositiveInfinity, float.PositiveInfinity);
        Vector2 max = new Vector2(float.NegativeInfinity, float.NegativeInfinity);
        bool visible = false;
        for (int i = 0; i < 8; i++)
        {
            Vector3 screen = _viewCamera.WorldToScreenPoint(GetCorner(bounds, i));
            if (screen.z <= 0f) continue;
            min = Vector2.Min(min, screen);
            max = Vector2.Max(max, screen);
            visible = true;
        }

        rect = visible ? Rect.MinMaxRect(min.x, min.y, max.x, max.y) : default;
        return visible;
    }

    private Bounds MeasureOrderPose(Visit visit, out float frontX)
    {
        // 리그의 스키닝 경계는 애니메이션 전체를 감싸므로 도착했을 때의 메시 크기를 한 번만 측정한다.
        var result = new Bounds(visit.Actor.transform.position, Vector3.zero);
        frontX = visit.Actor.transform.position.x;
        foreach (Renderer renderer in visit.Renderers)
        {
            if (renderer == null || !renderer.enabled || !renderer.gameObject.activeInHierarchy) continue;
            if (renderer is SkinnedMeshRenderer skinned && skinned.sharedMesh != null)
            {
                if (_orderPoseMesh == null) _orderPoseMesh = new Mesh();
                skinned.BakeMesh(_orderPoseMesh);
                _orderPoseMesh.RecalculateBounds();
                // Reuse the mesh already baked for order UI; calculate exact forward extent.
                _orderPoseMesh.GetVertices(_orderPoseVertices);
                Matrix4x4 matrix = skinned.transform.localToWorldMatrix;
                foreach (Vector3 vertex in _orderPoseVertices)
                    frontX = Mathf.Max(frontX, matrix.m00 * vertex.x + matrix.m01 * vertex.y
                        + matrix.m02 * vertex.z + matrix.m03);
                for (int i = 0; i < 8; i++)
                    result.Encapsulate(skinned.transform.TransformPoint(GetCorner(_orderPoseMesh.bounds, i)));
            }
            else
            {
                result.Encapsulate(renderer.bounds);
                if (renderer.name != "Mobile Foot Shadow")
                    frontX = Mathf.Max(frontX, renderer.bounds.max.x);
            }
        }

        return result;
    }

    private static Vector3 GetCorner(Bounds bounds, int index)
        => new Vector3(
            (index & 1) == 0 ? bounds.min.x : bounds.max.x,
            (index & 2) == 0 ? bounds.min.y : bounds.max.y,
            (index & 4) == 0 ? bounds.min.z : bounds.max.z);

    private void OnDestroy()
    {
        if (_orderPoseMesh != null) Destroy(_orderPoseMesh);
    }

    public CCustomer FindOrderGuestAt(Vector2 point)
    {
        if (_viewCamera == null || !_viewCamera.pixelRect.Contains(point)) return null;

        float closest = float.PositiveInfinity;
        CCustomer customer = null;
        foreach (var entry in _visits)
        {
            Visit visit = entry.Value;
            if (visit.State != VisitState.Ordering
                || !TryProjectOrderBounds(visit.OrderBounds, out Rect body) || !body.Contains(point)) continue;

            // 경계가 조금 겹치더라도 가리킨 위치에 더 가까운 손님의 주문을 선택한다.
            float distance = (body.center - point).sqrMagnitude;
            if (distance >= closest) continue;
            closest = distance;
            customer = entry.Key;
        }
        return customer;
    }

    internal void OrderTimedOut(CCustomer customer)
    {
        if (_visits.TryGetValue(customer, out Visit visit)) StartLeaving(visit);
    }

    public void Served(CCustomer customer, CDrinkSO drink)
    {
        if (!_visits.TryGetValue(customer, out Visit visit)) return;
        visit.Actor.CarryCup(drink != null && drink.Model != null ? drink.Model.gameObject : _cupVisual);
        SetScaleTarget(visit, visit.Prefab.transform.localScale);
        if (!customer.CustomerData.IsSpecialCustomer)
        {
            StartLeaving(visit);
            return;
        }

        // The existing departure chance applies after a special guest has finished drinking.
        visit.AfterDrink = customer.CanStayAfterClosing() ? VisitState.Staying
            : (!customer.NeedsPreferredFurniture && Random.value < _leaveImmediatelyChance)
                ? VisitState.Leaving : VisitState.Lingering;
        visit.State = VisitState.Drinking;
        visit.DrinkStarted = false;
        visit.Route.Clear();
        visit.Route.Enqueue(visit.RoamSpot);
        bool hadReservedPose = visit.HasDrinkPose;
        Pose reservedPose = visit.DrinkPose;
        visit.DrinkChair = null;
        // Special guests have seated drink animations. Reserve a real chair first.
        visit.HasDrinkPose = TryFindDrinkChair(visit, customer.CustomerData.DrinkSeatOffset, out visit.DrinkPose);
        if (!visit.HasDrinkPose)
            visit.HasDrinkPose = TryFindDrinkPose(visit, out visit.DrinkPose)
                || TryFindFallbackDrinkPose(visit, out visit.DrinkPose);
        if (!visit.HasDrinkPose && hadReservedPose)
        {
            visit.DrinkPose = reservedPose;
            visit.HasDrinkPose = true;
        }
        if (!visit.HasDrinkPose)
        {
            // 모든 자리가 막혀 있으면 기존 대기열 위에 겹쳐 서지 않고 퇴장한다.
            StartLeaving(visit);
            return;
        }

        Vector3 target = visit.DrinkPose.position;
        visit.Route.Enqueue(new Vector3(visit.RoamSpot.x, target.y, target.z));
        visit.Route.Enqueue(target);
    }

    private void CacheHallFurniture()
    {
        if (_hallFurniture != null) return;
        GameObject hall = GameObject.Find("Hall Collision");
        _hallFurniture = hall != null ? hall.GetComponentsInChildren<BoxCollider>() : System.Array.Empty<BoxCollider>();
    }

    private bool TryFindDrinkChair(Visit visit, Vector3 seatOffset, out Pose approachPose)
    {
        approachPose = default;
        CacheHallFurniture();
        float nearest = float.PositiveInfinity;
        foreach (BoxCollider collider in _hallFurniture)
        {
            if (collider == null || !collider.enabled || collider.name != "Furniture") continue;
            Bounds chair = collider.bounds;
            // Individual dining chairs have a square footprint and a high back.
            if (chair.center.x >= _aisle.position.x - 1f
                || chair.size.x < .4f || chair.size.x > .6f
                || chair.size.z < .4f || chair.size.z > .6f
                || chair.size.y < .95f || chair.size.y > 1.1f) continue;

            Vector3 seat = new Vector3(chair.center.x, visit.OrderSpot.y, chair.center.z);
            Vector3 approach = new Vector3(chair.max.x + DrinkClearance + .03f, seat.y, seat.z);
            float distance = (approach - visit.RoamSpot).sqrMagnitude;
            if (distance >= nearest || !IsGuestSpotFree(visit, seat)
                || !IsDrinkSpotFree(visit, approach)) continue;

            Quaternion rotation = Quaternion.Euler(0f, collider.transform.eulerAngles.y, 0f);
            visit.DrinkChair = new Pose(seat + rotation * seatOffset, rotation);
            approachPose = new Pose(approach, rotation);
            nearest = distance;
        }
        return visit.DrinkChair.HasValue;
    }

    private static void ReleaseDrinkChair(Visit visit)
    {
        if (!visit.DrinkChair.HasValue) return;
        if (visit.DrinkStarted)
            visit.Actor.SetDrinkChairPose(visit.DrinkPose, visit.DrinkPose.position.y, false);
        visit.DrinkChair = null;
    }

    private bool TryFindDrinkPose(Visit visit, out Pose pose)
    {
        pose = default;
        CacheHallFurniture();

        float nearest = float.PositiveInfinity;
        foreach (BoxCollider collider in _hallFurniture)
        {
            if (collider == null || !collider.enabled || collider.name != "Furniture") continue;
            Bounds table = collider.bounds;
            // The hall collision contains table tops as well as chairs, benches and shelves.
            if (table.center.x >= _aisle.position.x - 1f || table.size.x < 0.8f || table.size.z < 0.8f
                || table.size.x > 2f || table.size.z > 2f || table.size.y > 0.95f) continue;

            foreach (float depth in DrinkDepthOffsets)
            foreach (float side in DrinkSideOffsets)
            {
                // Approach from the open guest aisle so the path does not cross the table or its chairs.
                Vector3 target = new Vector3(table.max.x + side, visit.OrderSpot.y, table.center.z + depth);
                if (target.x >= _aisle.position.x) continue;
                float distance = (target - table.center).sqrMagnitude
                    + (target - visit.RoamSpot).sqrMagnitude * 0.1f;
                if (distance >= nearest || !IsDrinkSpotFree(visit, target)) continue;

                Vector3 forward = table.center - target;
                forward.y = 0f;
                pose = new Pose(target, Quaternion.LookRotation(forward));
                nearest = distance;
            }
        }
        return !float.IsPositiveInfinity(nearest);
    }

    // 가구로 테이블 주변이 가득 찼거나 테이블이 없는 테스트 씬에서는 통로 쪽 빈 자리를 예약한다.
    private bool TryFindFallbackDrinkPose(Visit visit, out Pose pose)
    {
        pose = default;
        float minZ = Mathf.Min(_firstOrderSpot.position.z, _lastOrderSpot.position.z) - DrinkSpotSeparation;
        float maxZ = Mathf.Max(_firstOrderSpot.position.z, _lastOrderSpot.position.z) + DrinkSpotSeparation;
        for (int i = 0; i <= 6; i++)
        {
            float z = visit.RoamSpot.z + ((i + 1) / 2) * DrinkSpotSeparation * (i % 2 == 0 ? 1f : -1f);
            if (z < minZ || z > maxZ) continue;
            Vector3 target = new Vector3(_aisle.position.x - 0.65f, visit.OrderSpot.y, z);
            if (!IsDrinkSpotFree(visit, target)) continue;
            pose = new Pose(target, _firstOrderSpot.rotation);
            return true;
        }
        return false;
    }

    private bool IsGuestSpotFree(Visit visit, Vector3 target)
    {
        foreach (Visit other in _visits.Values)
        {
            if (other == visit) continue;
            if (other.DrinkChair.HasValue && (other.DrinkChair.Value.position - target).sqrMagnitude < DrinkSpotSeparation * DrinkSpotSeparation)
                return false;
            if (other.HasDrinkPose && (other.DrinkPose.position - target).sqrMagnitude < DrinkSpotSeparation * DrinkSpotSeparation)
                return false;
            if (!other.HasDrinkPose && other.Actor != null
                && (other.State == VisitState.Staying || other.State == VisitState.Lingering)
                && (other.Actor.transform.position - target).sqrMagnitude < DrinkSpotSeparation * DrinkSpotSeparation)
                return false;
        }

        return true;
    }

    private bool IsDrinkSpotFree(Visit visit, Vector3 target)
    {
        if (!IsGuestSpotFree(visit, target)) return false;
        Vector3 end = target + Vector3.up * 0.45f;
        if (Physics.CheckSphere(end, DrinkClearance, ~0, QueryTriggerInteraction.Ignore)) return false;
        Vector3 approach = new Vector3(_aisle.position.x, end.y, end.z);
        Vector3 path = end - approach;
        return !Physics.SphereCast(approach, DrinkClearance, path.normalized, out _, path.magnitude,
            ~0, QueryTriggerInteraction.Ignore);
    }

    private void UpdateDrinking(CCustomer customer, Visit visit)
    {
        if (!visit.DrinkStarted)
        {
            visit.DrinkStarted = true;
            if (visit.DrinkChair.HasValue)
            {
                Pose chair = visit.DrinkChair.Value;
                visit.Actor.SetDrinkChairPose(chair, visit.DrinkPose.position.y, true);
            }
            else
            {
                visit.Actor.transform.rotation = visit.DrinkPose.rotation;
                // No free chair: wait standing with the cup, not seated in midair.
                visit.Actor.SetDrinking(false);
            }
            float drinkSeconds = visit.DrinkChair.HasValue
                ? Mathf.Max(_minimumSeatedDrinkSeconds, visit.Actor.DrinkTime)
                : visit.Actor.DrinkTime;
            visit.NextAction = Time.time + Mathf.Max(0.1f, drinkSeconds);
            return;
        }
        if (Time.time < visit.NextAction) return;

        visit.Actor.SetDrinking(false);
        ReleaseDrinkChair(visit);
        visit.Actor.ClearCarriedCup();
        if (visit.AfterDrink == VisitState.Leaving)
        {
            StartLeaving(visit);
            return;
        }

        visit.State = visit.AfterDrink;
        visit.NextAction = Time.time + (visit.State == VisitState.Staying ? _reorderSeconds : _lingerSeconds);
        // 비단골은 마신 자리에서 대기하고, 단골만 선호 가구로 이동한다.
        if (customer.TryGetPreferredFurniturePose(out Pose standing)
            && (customer.CanPerform || IsGuestSpotFree(visit, standing.position)))
        {
            visit.HasDrinkPose = true;
            visit.DrinkPose = standing;
            Vector3 position = visit.Actor.transform.position;
            visit.Route.Enqueue(new Vector3(_aisle.position.x, position.y, position.z));
            visit.Route.Enqueue(new Vector3(_aisle.position.x, standing.position.y, standing.position.z));
            visit.Route.Enqueue(standing.position);
        }
    }

    private void StartLeaving(Visit visit)
    {
        if (visit.State == VisitState.Leaving) return;
        visit.Actor.StopPerformance();
        ReleaseDrinkChair(visit);
        Vector3 position = visit.Actor.transform.position;
        if (visit.State == VisitState.Drinking)
            visit.Actor.ClearCarriedCup();
        visit.State = VisitState.Leaving;
        visit.Actor.SetDrinking(false);
        visit.HasDrinkPose = false;
        SetScaleTarget(visit, visit.Prefab.transform.localScale);
        visit.Route.Clear();
        visit.Route.Enqueue(new Vector3(_aisle.position.x, position.y, position.z));
        visit.Route.Enqueue(_aisle.position);
        visit.Route.Enqueue(_door.position);
        visit.Route.Enqueue(_outside.position);
    }

    private static void SetScaleTarget(Visit visit, Vector3 target)
    {
        if (visit.ScaleTo == target) return;
        visit.ScaleFrom = visit.Actor.transform.localScale;
        visit.ScaleTo = target;
        visit.ScaleElapsed = 0f;
    }

    private static void UpdateScale(Visit visit, float deltaTime)
    {
        if (visit.ScaleElapsed >= ScaleTransitionSeconds) return;
        visit.ScaleElapsed = Mathf.Min(ScaleTransitionSeconds, visit.ScaleElapsed + deltaTime);
        float t = Mathf.SmoothStep(0f, 1f, visit.ScaleElapsed / ScaleTransitionSeconds);
        visit.Actor.transform.localScale = Vector3.Lerp(visit.ScaleFrom, visit.ScaleTo, t);
    }

    private void Update()
    {
        _departed.Clear();
        foreach (var entry in _visits)
        {
            Visit visit = entry.Value;
            if (visit.State == VisitState.ToOrder && visit.Route.Count <= 2)
                SetScaleTarget(visit, visit.QueueScale);
            UpdateScale(visit, Time.deltaTime);
            if (visit.State == VisitState.Lingering && !entry.Key.IsTalking && Time.time >= visit.NextAction)
                StartLeaving(visit);

            if (visit.Route.Count > 0)
            {
                if (visit.Actor.WalkTo(visit.Route.Peek(), _walkSpeed * Time.deltaTime))
                    visit.Route.Dequeue();
                if (visit.Route.Count > 0) continue;
            }

            visit.Actor.SetWalking(false);
            if (visit.State == VisitState.ToOrder)
            {
                // Finish scaling before measuring the order hit area.
                if (visit.ScaleElapsed < ScaleTransitionSeconds || visit.ScaleTo != visit.QueueScale) continue;
                visit.Actor.transform.rotation = _firstOrderSpot.rotation;
                if (!visit.OrderPoseAdjusted)
                {
                    // Allow the walking-to-idle transition to finish before measuring the nose.
                    if (visit.OrderPoseReadyAt < 0f)
                    {
                        visit.OrderPoseReadyAt = Time.time + 0.25f;
                        continue;
                    }
                    if (Time.time < visit.OrderPoseReadyAt) continue;
                    Bounds bounds = MeasureOrderPose(visit, out float frontX);
                    float correction = visit.OrderCounterFaceX - _orderCounterGap - frontX;
                    visit.OrderSpot.x += correction;
                    bounds.center += Vector3.right * correction;
                    visit.OrderBounds = bounds;
                    visit.OrderPoseAdjusted = true;
                }
                // Finish the short correction facing the counter, rather than snapping the guest.
                visit.Actor.transform.position = Vector3.MoveTowards(visit.Actor.transform.position,
                    visit.OrderSpot, _walkSpeed * Time.deltaTime);
                if (visit.Actor.transform.position != visit.OrderSpot) continue;
                visit.State = VisitState.Ordering;
            }
            else if (visit.State == VisitState.Drinking)
            {
                UpdateDrinking(entry.Key, visit);
            }
            else if (visit.State == VisitState.Staying && visit.HasDrinkPose)
            {
                // A newly unlocked resident may still be waiting away from their instrument.
                // Walk there by the aisle after their conversation has finished.
                if (!entry.Key.IsTalking && entry.Key.CanPerform
                    && entry.Key.TryGetPreferredFurniturePose(out Pose home)
                    && (visit.Actor.transform.position - home.position).sqrMagnitude > .04f)
                {
                    visit.Actor.StopPerformance();
                    visit.DrinkPose = home;
                    Vector3 position = visit.Actor.transform.position;
                    visit.Route.Enqueue(new Vector3(_aisle.position.x, position.y, position.z));
                    visit.Route.Enqueue(new Vector3(_aisle.position.x, home.position.y, home.position.z));
                    visit.Route.Enqueue(home.position);
                    continue;
                }
                if (!entry.Key.IsTalking) visit.Actor.transform.rotation = visit.DrinkPose.rotation;
                entry.Key.RefreshPerformance(visit.Actor);
            }
            else if (visit.State == VisitState.Leaving)
            {
                Destroy(visit.Actor.gameObject);
                _departed.Add(entry.Key);
            }
        }

        foreach (CCustomer customer in _departed) _visits.Remove(customer);
    }

    public CCustomerActor TakeAfterHoursActor(CCustomer customer)
    {
        if (!_visits.TryGetValue(customer, out Visit visit)) return null;
        _visits.Remove(customer);
        ReleaseDrinkChair(visit);

        // 같은 모델은 그대로 두고, 다른 원래 모델이 있으면 같은 자리에서 교체한다.
        CCustomerActor original = customer.CustomerData.ActorPrefab;
        if (original != null && original != visit.Prefab)
        {
            CCustomerActor actor = Instantiate(original, visit.Actor.transform.position, visit.Actor.transform.rotation);
            visit.Actor.gameObject.SetActive(false);
            Destroy(visit.Actor.gameObject);
            return actor;
        }

        if (visit.State == VisitState.Serving)
            visit.Actor.transform.SetPositionAndRotation(visit.DrinkPose.position, visit.DrinkPose.rotation);
        visit.Actor.transform.SetParent(null, true);
        visit.Actor.transform.localScale = visit.Prefab.transform.localScale;
        visit.Actor.SetWalking(false);
        visit.Actor.SetDrinking(false);
        visit.Actor.ClearCarriedCup();
        return visit.Actor;
    }

    public void CloseBusiness()
    {
        foreach (Visit visit in _visits.Values) StartLeaving(visit);
    }

    internal CCustomer FindNearbyDialogueGuest(Vector3 position, float range)
    {
        float nearest = range * range;
        CCustomer result = null;
        foreach (var entry in _visits)
        {
            Visit visit = entry.Value;
            if ((visit.State != VisitState.Lingering && visit.State != VisitState.Staying)
                || !entry.Key.CanTalkDuringVisit) continue;
            Vector3 offset = visit.Actor.transform.position - position;
            offset.y = 0;
            if (offset.sqrMagnitude >= nearest) continue;
            nearest = offset.sqrMagnitude;
            result = entry.Key;
        }
        return result;
    }

    public void Clear()
    {
        foreach (Visit visit in _visits.Values)
        {
            visit.Actor.gameObject.SetActive(false);
            Destroy(visit.Actor.gameObject);
        }
        _visits.Clear();
    }
}

