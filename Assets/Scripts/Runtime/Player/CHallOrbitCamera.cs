using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.UI;

public class CHallOrbitCamera : MonoBehaviour
{
    [SerializeField] private Transform _target;
    [SerializeField] private Vector3 _offset = new Vector3(1.1f, 3.85f, 3.3f);
    [SerializeField] private float _eyeHeight = 1f;
    [SerializeField, Min(0f)] private float _minimumCameraHeight = 1.44f;
    [SerializeField] private float _deadZone = 0.32f;
    [SerializeField] private float _followRate = 7f;
    [SerializeField] private float _orbitSensitivity = 0.22f;
    [SerializeField, Min(0f)] private float _touchOrbitDegreesPerScreen = 170f;
    [Tooltip("값이 클수록 카메라가 드래그 방향으로 빠르게 회전")]
    [SerializeField, Min(1f)] private float _orbitRate = 24f;
    [SerializeField] private Vector2 _distanceRange = new Vector2(1.35f, 6.5f);
    [SerializeField] private Vector2 _pitchRange = new Vector2(12f, 65f);
    [SerializeField] private float _zoomSensitivity = 0.001f;
    [SerializeField] private LayerMask _obstacles;
    [SerializeField] private Renderer _ceiling;
    [SerializeField, Min(0.001f)] private float _collisionRadius = 0.09f;
    [SerializeField, Min(0f)] private float _wallClearance = 0.05f;
    [SerializeField, Min(0.01f)] private float _distanceRecoverySpeed = 5f;

    private CCafeOtter _otter;
    private struct HallTouch
    {
        public TouchControl Control;
        public int Id;
        public double StartTime;
        public double BeganAt;
        public Vector2 Start;
        public Vector2 Last;
        public bool CanTap;

        public bool IsSame(Touchscreen screen) => Control != null && Control.device == screen
            && Control.touchId.ReadValue() == Id && Control.startTime.ReadValue() == StartTime;

        public bool IsHeld(Touchscreen screen, Rect safe) => IsSame(screen) && Control.press.isPressed
            && safe.Contains(Control.position.ReadValue());
    }

    private const float TapDuration = 0.25f;
    private const float DoubleTapInterval = 0.30f;
    private const float TapTravelFraction = 0.015f;
    private const float DoubleTapGapFraction = 0.05f;

    private HallTouch _orbitTouch;
    private HallTouch _pinchTouch;
    private readonly Dictionary<TouchControl, double> _seenTouchStarts = new Dictionary<TouchControl, double>();
    private float _lastPinchDistance;
    private double _lastTapTime = double.NegativeInfinity;
    private Vector2 _lastTapPosition;
    private Rect _lastTouchSafeArea;
    private Vector2Int _lastTouchScreenSize;
    private ScreenOrientation _lastTouchOrientation;
    private bool _hasTouchLayout;
    private float _defaultZoomDistance;
    private EventSystem _touchEventSystem;
    private PointerEventData _touchPointer;
    private readonly List<RaycastResult> _touchHits = new List<RaycastResult>();
    private Vector3 _focus;
    private float _viewDistance;
    private float _maxCameraHeight = float.PositiveInfinity;
    private Vector3 _lastDirection;
    private Vector2 _pendingOrbit;

    private void Awake()
    {
        _defaultZoomDistance = Mathf.Clamp(_offset.magnitude, _distanceRange.x, _distanceRange.y);
    }

    private void OnEnable()
    {
        Camera camera = GetComponent<Camera>();
        camera.orthographic = false;
        camera.depthTextureMode |= DepthTextureMode.Depth;
        _maxCameraHeight = _ceiling != null
            ? _ceiling.bounds.min.y - Mathf.Max(_collisionRadius, camera.nearClipPlane) - _wallClearance
            : float.PositiveInfinity;
        _otter = _target.GetComponentInParent<CCafeOtter>();
        CancelMobileDrag();
        _pendingOrbit = Vector2.zero;
        _viewDistance = _offset.magnitude;
        _lastDirection = _offset.normalized;
        _focus = _target.position + Vector3.up * _eyeHeight;
        PlaceCamera();
    }

    private void LateUpdate()
    {
        if (_otter == null || _otter.CanControlHallCamera)
        {
            if (UnityEngine.Device.Application.isMobilePlatform)
            {
                Orbit(ReadMobileDrag(Touchscreen.current, true), 0f, false);
            }

            else if (Mouse.current is Mouse mouse)
            {
                Vector2 drag = mouse.rightButton.isPressed
                    ? mouse.delta.ReadValue() * _orbitSensitivity : Vector2.zero;

                float scroll = mouse.scroll.ReadValue().y;
                bool reset = mouse.middleButton.wasPressedThisFrame;
                if ((reset || scroll != 0f) && IsOverUI(-1, mouse.position.ReadValue()))
                {
                    reset = false;
                    scroll = 0f;
                }
                if (reset) ResetZoom();
                Orbit(drag, reset ? 0f : scroll, true);
            }
        }

        else
        {
            CancelMobileDrag();
            _pendingOrbit = Vector2.zero;
        }

        Vector3 delta = _target.position + Vector3.up * _eyeHeight - _focus;
        _focus += (delta - Vector3.ClampMagnitude(delta, _deadZone)) * (1f - Mathf.Exp(-_followRate * Time.deltaTime));
        PlaceCamera();
    }

    private Vector2 ReadMobileDrag(Touchscreen screen, bool allowOrbit)
    {
        if (screen == null)
        {
            ClearMobileGesture();
            _seenTouchStarts.Clear();
            _hasTouchLayout = false;
            return Vector2.zero;
        }

        // Same safe-area coordinates as the mask and floating movement zone. Screen
        // is the actual rendered surface, while Device.Screen may be a simulator.
        Rect safe = CSafeAreaMask.GetScreenSafeArea();
        Vector2Int size = new Vector2Int(Screen.width, Screen.height);
        ScreenOrientation orientation = UnityEngine.Device.Screen.orientation;
        bool resized = _hasTouchLayout && (safe != _lastTouchSafeArea || size != _lastTouchScreenSize
            || orientation != _lastTouchOrientation);
        _lastTouchSafeArea = safe;
        _lastTouchScreenSize = size;
        _lastTouchOrientation = orientation;
        _hasTouchLayout = true;

        allowOrbit &= !resized;
        if (!allowOrbit) ClearMobileGesture();

        bool wasPinching = _pinchTouch.Control != null;
        if (_orbitTouch.Control != null && !_orbitTouch.IsHeld(screen, safe))
        {
            if (!wasPinching && _orbitTouch.IsSame(screen)
                && _orbitTouch.Control.phase.ReadValue() == UnityEngine.InputSystem.TouchPhase.Ended)
                FinishTap(_orbitTouch, safe);
            else
                _lastTapTime = double.NegativeInfinity;
            _orbitTouch = default;
        }

        if (_pinchTouch.Control != null && !_pinchTouch.IsHeld(screen, safe))
            _pinchTouch = default;

        // Either finger can lift first. Rebase the remaining finger rather than
        // rotating by the distance between the two fingers on the handover frame.
        if (_orbitTouch.Control == null && _pinchTouch.Control != null)
        {
            _orbitTouch = _pinchTouch;
            _pinchTouch = default;
        }

        if (wasPinching && _pinchTouch.Control == null)
        {
            _lastPinchDistance = 0f;
            if (_orbitTouch.Control != null)
                _orbitTouch.Last = _orbitTouch.Control.position.ReadValue();
        }

        foreach (TouchControl touch in screen.touches)
        {
            if (!touch.press.isPressed)
            {
                _seenTouchStarts.Remove(touch);
                continue;
            }

            double began = touch.startTime.ReadValue();
            if (_seenTouchStarts.TryGetValue(touch, out double seen) && seen == began) continue;
            _seenTouchStarts[touch] = began;

            // Only right-side empty touches are camera gestures. A left-side
            // movement touch never becomes a camera finger, even if dragged across.
            Vector2 start = touch.startPosition.ReadValue();
            if (!allowOrbit || _pinchTouch.Control != null || !IsCameraArea(start, safe)
                || !safe.Contains(touch.position.ReadValue()) || IsOverUI(touch.touchId.ReadValue(), start))
                continue;

            var finger = new HallTouch
            {
                Control = touch,
                Id = touch.touchId.ReadValue(),
                StartTime = began,
                BeganAt = Time.unscaledTimeAsDouble,
                Start = start,
                Last = touch.position.ReadValue(),
                CanTap = true
            };

            if (_orbitTouch.Control == null)
                _orbitTouch = finger;
            else
            {
                _pinchTouch = finger;
                _orbitTouch.CanTap = _pinchTouch.CanTap = false;
                _lastTapTime = double.NegativeInfinity;
                _lastPinchDistance = 0f;
            }
        }

        if (_orbitTouch.Control == null) return Vector2.zero;

        Vector2 position = _orbitTouch.Control.position.ReadValue();
        if (_pinchTouch.Control != null)
        {
            float separation = Vector2.Distance(position, _pinchTouch.Control.position.ReadValue());
            float minSeparation = Mathf.Max(1f, safe.height * 0.015f);
            if (separation >= minSeparation && _lastPinchDistance >= minSeparation)
                ZoomByRatio(_lastPinchDistance / separation);
            _lastPinchDistance = separation;
            _orbitTouch.Last = position;
            return Vector2.zero;
        }

        Vector2 delta = position - _orbitTouch.Last;
        _orbitTouch.Last = position;
        if (_orbitTouch.CanTap)
        {
            float travel = safe.height * TapTravelFraction;
            if ((position - _orbitTouch.Start).sqrMagnitude <= travel * travel)
                return Vector2.zero;

            _orbitTouch.CanTap = false;
            _lastTapTime = double.NegativeInfinity;
        }

        return delta * (_touchOrbitDegreesPerScreen / Mathf.Max(1f, safe.height));
    }

    private static bool IsCameraArea(Vector2 position, Rect safe)
        => safe.Contains(position) && position.x >= safe.center.x;

    private void FinishTap(HallTouch touch, Rect safe)
    {
        Vector2 position = touch.Control.position.ReadValue();
        double now = Time.unscaledTimeAsDouble;
        float travel = safe.height * TapTravelFraction;
        if (!touch.CanTap || now - touch.BeganAt > TapDuration
            || (position - touch.Start).sqrMagnitude > travel * travel
            || !IsCameraArea(position, safe) || IsOverUI(touch.Id, position))
        {
            _lastTapTime = double.NegativeInfinity;
            return;
        }

        float gap = safe.height * DoubleTapGapFraction;
        if (now - _lastTapTime <= DoubleTapInterval
            && (position - _lastTapPosition).sqrMagnitude <= gap * gap)
        {
            ResetZoom();
            _lastTapTime = double.NegativeInfinity;
        }
        else
        {
            _lastTapTime = now;
            _lastTapPosition = position;
        }
    }

    private void ClearMobileGesture()
    {
        _orbitTouch = _pinchTouch = default;
        _lastPinchDistance = 0f;
        _lastTapTime = double.NegativeInfinity;
    }

    private bool IsOverUI(int touchId, Vector2 position)
    {
        if (_otter?.IsOverHallMoveStick(position) == true) return true;

        EventSystem events = EventSystem.current;
        if (events == null) return false;

        if (_touchEventSystem != events)
        {
            _touchEventSystem = events;
            _touchPointer = new PointerEventData(events);
        }

        _touchPointer.pointerId = touchId;
        _touchPointer.position = position;
        _touchHits.Clear();
        events.RaycastAll(_touchPointer, _touchHits);
        foreach (RaycastResult hit in _touchHits)
        {
            if (hit.module is GraphicRaycaster) return true;
        }

        return false;
    }

    private void CancelMobileDrag() => ReadMobileDrag(Touchscreen.current, false);

    private void OnDisable() => CancelMobileDrag();

    private void OnApplicationFocus(bool hasFocus) => CancelMobileDrag();

    private void OnApplicationPause(bool paused) => CancelMobileDrag();
    private void Orbit(Vector2 drag, float scroll, bool smooth)
    {
        _pendingOrbit = smooth ? _pendingOrbit + drag : drag;
        float distance = _offset.magnitude;

        if (_pendingOrbit.sqrMagnitude > 0f) RotateCamera(distance, smooth);

        if (scroll != 0f)
            ZoomByRatio(Mathf.Exp(-scroll * _zoomSensitivity));
    }

    private void ZoomByRatio(float ratio)
    {
        float distance = Mathf.Clamp(_offset.magnitude * ratio, _distanceRange.x, _distanceRange.y);
        _offset = _offset.normalized * distance;
    }

    private void ResetZoom()
    {
        _offset = _offset.normalized * _defaultZoomDistance;
    }

    private void RotateCamera(float distance, bool smooth)
    {
        float yaw = Mathf.Atan2(_offset.x, _offset.z) * Mathf.Rad2Deg;
        float pitch = Mathf.Asin(_offset.normalized.y) * Mathf.Rad2Deg;
        float targetPitch = Mathf.Clamp(pitch - _pendingOrbit.y, _pitchRange.x, _pitchRange.y);
        _pendingOrbit.y = pitch - targetPitch;

        float turnRatio = !smooth || _pendingOrbit.sqrMagnitude < 0.0001f
            ? 1f : 1f - Mathf.Exp(-_orbitRate * Time.deltaTime);
        Vector2 turn = _pendingOrbit * turnRatio;
        _pendingOrbit -= turn;
        _offset = Quaternion.Euler(turn.y - pitch, yaw + turn.x, 0f) * Vector3.forward * distance;
    }

    private void PlaceCamera()
    {
        Vector3 anchor = _target.position + Vector3.up * _eyeHeight;
        Vector3 pivot = _focus;
        Vector3 lag = pivot - anchor;

        if (lag.sqrMagnitude > 0f)
        {
            pivot = anchor + lag.normalized * GetClearDistance(anchor, lag.normalized, lag.magnitude);
        }

        float zoom = _offset.magnitude;
        Vector3 direction = _offset.normalized;
        float minimum = Mathf.Min(zoom, _distanceRange.x) - 0.001f;
        float lift = Mathf.Max(0f, _minimumCameraHeight - _eyeHeight - direction.y * minimum);
        pivot.y += lift;
        anchor.y += lift;

        float distance = GetClearDistance(pivot, direction, _distanceRange.y);
        float nextDistance = Mathf.MoveTowards(_viewDistance, zoom, _distanceRecoverySpeed * Time.deltaTime);
        Vector3 cameraPosition = pivot + direction * Mathf.Min(nextDistance, distance);

        if (distance < minimum ||
            Physics.Linecast(anchor, cameraPosition, _obstacles, QueryTriggerInteraction.Ignore))
        {
            if (pivot != anchor)
            {
                pivot = anchor;
                distance = GetClearDistance(pivot, direction, _distanceRange.y);
            }

            if (distance < minimum)
            {
                distance = Mathf.Max(distance, GetDistanceAboveObstacle(pivot, direction, minimum));
            }

            if (distance < minimum)
            {
                FindOpenSide(pivot, _distanceRange.y, minimum, ref direction, ref distance);
                _pendingOrbit.x = 0f;
            }
        }

        const float MIN_LOOK_AHEAD_ANGLE = 0.1f;
        const float LOOK_AHEAD_SCALE = 4f;
        const float MAX_LOOK_AHEAD_ANGLE = 18f;

        if (Mathf.Abs(_pendingOrbit.x) > MIN_LOOK_AHEAD_ANGLE && nextDistance > minimum)
        {
            float lookAheadAngle = Mathf.Clamp(_pendingOrbit.x * LOOK_AHEAD_SCALE,
                -MAX_LOOK_AHEAD_ANGLE, MAX_LOOK_AHEAD_ANGLE);
            Vector3 lookAheadDirection = Quaternion.AngleAxis(lookAheadAngle, Vector3.up) * direction;
            float clearDistance = Mathf.Max(minimum, GetClearDistance(pivot, lookAheadDirection, nextDistance));
            nextDistance = Mathf.Lerp(nextDistance, clearDistance,
                1f - Mathf.Exp(-_followRate * Time.deltaTime));
        }

        _offset = direction * zoom;
        _lastDirection = direction;
        _viewDistance = Mathf.Min(nextDistance, distance);
        transform.position = pivot + direction * _viewDistance;
        transform.rotation = Quaternion.LookRotation(-direction, Vector3.up);
    }

    private float GetDistanceAboveObstacle(Vector3 pivot, Vector3 direction, float minimum)
    {
        Vector3 nearest = pivot + direction * minimum;
        if (nearest.y > _maxCameraHeight) return 0f;

        Vector3 start = new Vector3(pivot.x, nearest.y, pivot.z);

        if (Physics.CheckCapsule(start, nearest, _collisionRadius, _obstacles, QueryTriggerInteraction.Ignore))
        {
            return 0f;
        }

        return minimum + GetClearDistance(nearest, direction, _distanceRange.y - minimum);
    }

    private void FindOpenSide(Vector3 pivot, float maxDistance, float minimum,
        ref Vector3 direction, ref float distance)
    {
        float pitch = Mathf.Asin(direction.y) * Mathf.Rad2Deg;
        float yaw = Mathf.Atan2(_lastDirection.x, _lastDirection.z) * Mathf.Rad2Deg;
        Vector3 previous = Quaternion.Euler(-pitch, yaw, 0f) * Vector3.forward;

        const int ANGLE_STEP = 10;
        const int NEAR_STEP = 2;
        const int NEAR_COUNT = ANGLE_STEP / NEAR_STEP;

        for (int step = 0; step < 360 / ANGLE_STEP + 2 * (NEAR_COUNT - 1); step++)
        {
            int index = (step + 1) / 2;
            int angle = index <= NEAR_COUNT ? index * NEAR_STEP : (index - NEAR_COUNT + 1) * ANGLE_STEP;
            Vector3 candidate = Quaternion.AngleAxis(step % 2 == 0 ? angle : -angle, Vector3.up) * previous;
            float clearance = GetClearDistance(pivot, candidate, maxDistance);

            if (step == 0 && clearance < minimum)
            {
                clearance = Mathf.Max(clearance, GetDistanceAboveObstacle(pivot, candidate, minimum));
            }

            if (clearance <= distance) continue;

            direction = candidate;
            distance = clearance;

            if (distance >= minimum) return;
        }
    }

    private float GetClearDistance(Vector3 origin, Vector3 direction, float distance)
    {
        if (direction.y > 0f)
        {
            // The ceiling is visual-only, so limit the positive climb before checking wall colliders.
            distance = Mathf.Min(distance, Mathf.Max(0f, (_maxCameraHeight - origin.y) / direction.y));
        }

        if (Physics.SphereCast(origin, _collisionRadius, direction, out RaycastHit hit, distance + _wallClearance,
            _obstacles, QueryTriggerInteraction.Ignore))
        {
            return Mathf.Min(distance, Mathf.Max(0f, hit.distance - _wallClearance));
        }

        return distance;
    }
}
