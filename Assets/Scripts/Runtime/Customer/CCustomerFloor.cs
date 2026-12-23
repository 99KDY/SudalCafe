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
    [SerializeField] private Transform _aisle;
    [SerializeField] private Transform _firstOrderSpot;
    [SerializeField] private Transform _lastOrderSpot;
    [SerializeField] private Transform _sodamWaitingSpot;
    [SerializeField] private Transform _boriWaitingSpot;
    [SerializeField, Min(0.1f)] private float _walkSpeed = 2.8f;
    [SerializeField, Min(0f)] private float _lingerSeconds = 20f;
    [SerializeField, Min(1f)] private float _reorderSeconds = 24f;
    [SerializeField, Range(0f, 1f)] private float _leaveImmediatelyChance = 0.5f;

    private const float ScaleTransitionSeconds = 0.4f;
    private enum VisitState { ToOrder, Ordering, Lingering, Staying, Leaving }

    private sealed class Visit
    {
        public CCustomerActor Actor;
        public CCustomerActor Prefab;
        public Renderer[] Renderers;
        public Bounds OrderBounds;
        public VisitState State;
        public float NextAction;
        public Vector3 OrderSpot;
        public Vector3 RoamSpot;
        public Vector3 QueueScale;
        public Vector3 ScaleFrom;
        public Vector3 ScaleTo;
        public float ScaleElapsed = ScaleTransitionSeconds;
        public bool TowardsCounter;
        public readonly Queue<Vector3> Route = new Queue<Vector3>();
    }

    private readonly Dictionary<CCustomer, Visit> _visits = new Dictionary<CCustomer, Visit>();
    private readonly List<CCustomer> _departed = new List<CCustomer>();
    private Mesh _orderPoseMesh;

    public bool CanOrder(CCustomer customer)
        => !_visits.TryGetValue(customer, out Visit visit)
            || (visit.State == VisitState.Staying && !customer.IsTalking && Time.time >= visit.NextAction);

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
            visit.Actor.ClearCarriedCup();
            visit.Route.Clear();
            visit.Route.Enqueue(new Vector3(_aisle.position.x, visit.Actor.transform.position.y, visit.Actor.transform.position.z));
        }

        visit.QueueScale = visit.Prefab.transform.localScale * (capacity > 3 ? 0.62f : 0.78f);
        SetScaleTarget(visit, visit.Prefab.transform.localScale);
        visit.OrderSpot = Vector3.Lerp(_firstOrderSpot.position, _lastOrderSpot.position,
            (index + 0.5f) / capacity);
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

    private Bounds MeasureOrderPose(Visit visit)
    {
        // 리그의 스키닝 경계는 애니메이션 전체를 감싸므로 도착했을 때의 메시 크기를 한 번만 측정한다.
        var result = new Bounds(visit.Actor.transform.position, Vector3.zero);
        foreach (Renderer renderer in visit.Renderers)
        {
            if (renderer == null || !renderer.enabled || !renderer.gameObject.activeInHierarchy) continue;
            if (renderer is SkinnedMeshRenderer skinned && skinned.sharedMesh != null)
            {
                if (_orderPoseMesh == null) _orderPoseMesh = new Mesh();
                skinned.BakeMesh(_orderPoseMesh);
                _orderPoseMesh.RecalculateBounds();
                for (int i = 0; i < 8; i++)
                    result.Encapsulate(skinned.transform.TransformPoint(GetCorner(_orderPoseMesh.bounds, i)));
            }
            else
            {
                result.Encapsulate(renderer.bounds);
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

    public void Served(CCustomer customer, CDrinkSO drink)
    {
        if (!_visits.TryGetValue(customer, out Visit visit)) return;
        visit.Actor.CarryCup(drink != null && drink.Model != null ? drink.Model.gameObject : _cupVisual);
        SetScaleTarget(visit, visit.Prefab.transform.localScale);
        if (customer.CanStayAfterClosing())
        {
            visit.State = VisitState.Staying;
            visit.NextAction = Time.time + _reorderSeconds;
        }
        else if (!customer.CustomerData.IsSpecialCustomer
            || (!customer.NeedsPreferredFurniture && Random.value < _leaveImmediatelyChance))
        {
            StartLeaving(visit);
            return;
        }
        else
        {
            visit.State = VisitState.Lingering;
            visit.NextAction = Time.time + _lingerSeconds;
        }

        visit.Route.Enqueue(visit.RoamSpot);
        if (customer.TryGetPreferredFurniturePose(out Pose standing) || TryGetHallWaitingPose(customer, out standing))
        {
            Vector3 target = standing.position;
            visit.Route.Enqueue(new Vector3(visit.RoamSpot.x, target.y, target.z));
            visit.Route.Enqueue(target);
        }
        visit.TowardsCounter = false;
    }

    private void StartLeaving(Visit visit)
    {
        if (visit.State == VisitState.Leaving) return;
        Vector3 position = visit.Actor.transform.position;
        visit.State = VisitState.Leaving;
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
                visit.State = VisitState.Ordering;
                visit.Actor.transform.rotation = _firstOrderSpot.rotation;
                visit.OrderBounds = MeasureOrderPose(visit);
            }
            else if ((visit.State == VisitState.Lingering || visit.State == VisitState.Staying)
                && TryGetHallWaitingPose(entry.Key, out Pose waiting))
            {
                visit.Actor.transform.rotation = waiting.rotation;
            }
            else if (visit.State == VisitState.Staying && !entry.Key.IsTalking)
            {
                if (entry.Key.TryGetPreferredFurniturePose(out Pose furniture))
                {
                    visit.Actor.transform.rotation = furniture.rotation;
                    continue;
                }

                visit.TowardsCounter = !visit.TowardsCounter;
                Vector3 stroll = Vector3.Lerp(visit.RoamSpot, visit.OrderSpot, 0.55f);
                visit.Route.Enqueue(visit.TowardsCounter ? stroll : visit.RoamSpot);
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

        // 같은 모델은 그대로 두고, 다른 원래 모델이 있으면 같은 자리에서 교체한다.
        CCustomerActor original = customer.CustomerData.ActorPrefab;
        if (original != null && original != visit.Prefab)
        {
            CCustomerActor actor = Instantiate(original, visit.Actor.transform.position, visit.Actor.transform.rotation);
            visit.Actor.gameObject.SetActive(false);
            Destroy(visit.Actor.gameObject);
            return actor;
        }

        visit.Actor.transform.SetParent(null, true);
        visit.Actor.transform.localScale = visit.Prefab.transform.localScale;
        visit.Actor.SetWalking(false);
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

