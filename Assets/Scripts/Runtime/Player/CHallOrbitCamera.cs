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
    private TouchControl _orbitTouch;
    private int _orbitTouchId;
    private double _orbitTouchStart;
    private readonly Dictionary<TouchControl, double> _seenTouchStarts = new Dictionary<TouchControl, double>();
    private Vector2 _lastTouchPosition;
    private EventSystem _touchEventSystem;
    private PointerEventData _touchPointer;
    private readonly List<RaycastResult> _touchHits = new List<RaycastResult>();
    private Vector3 _focus;
    private float _viewDistance;
    private float _maxCameraHeight = float.PositiveInfinity;
    private Vector3 _lastDirection;
    private Vector2 _pendingOrbit;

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

                Orbit(drag, mouse.scroll.ReadValue().y, true);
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
        Vector2 delta = Vector2.zero;
        if (screen == null)
        {
            _orbitTouch = null;
            _seenTouchStarts.Clear();
            return delta;
        }

        if (_orbitTouch != null)
        {
            if (allowOrbit && _orbitTouch.device == screen && _orbitTouch.press.isPressed
                && _orbitTouch.touchId.ReadValue() == _orbitTouchId
                && _orbitTouch.startTime.ReadValue() == _orbitTouchStart)
            {
                Vector2 position = _orbitTouch.position.ReadValue();
                delta = position - _lastTouchPosition;
                _lastTouchPosition = position;
            }
            else
            {
                _orbitTouch = null;
            }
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

            // A touch that starts on UI or while orbit is blocked never takes over mid-gesture.
            if (!allowOrbit || _orbitTouch != null
                || IsOverUI(touch.touchId.ReadValue(), touch.startPosition.ReadValue())) continue;

            _orbitTouch = touch;
            _orbitTouchId = touch.touchId.ReadValue();
            _orbitTouchStart = began;
            _lastTouchPosition = touch.position.ReadValue();
        }

        return delta * (_touchOrbitDegreesPerScreen / Mathf.Max(1, Screen.height));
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
        {
            distance *= Mathf.Exp(-scroll * _zoomSensitivity);
            _offset = _offset.normalized * Mathf.Clamp(distance, _distanceRange.x, _distanceRange.y);
        }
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
