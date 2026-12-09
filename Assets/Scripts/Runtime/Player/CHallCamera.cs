using UnityEngine;
using UnityEngine.Rendering;

[RequireComponent(typeof(Camera))]
public class CHallCamera : MonoBehaviour
{
    [SerializeField] private Transform _target;
    [SerializeField, Range(10f, 89f)] private float _pitch = 30f;
    [SerializeField, Min(0.1f)] private float _distance = 7f;
    [SerializeField, Min(0.1f)] private float _viewSize = 2.5f;
    [SerializeField] private float _focusHeight = 0.58f;
    [SerializeField] private float _deadZone = 0.32f;
    [SerializeField] private float _followRate = 7f;
    [SerializeField] private float _orbitSensitivity = 0.22f;
    [SerializeField] private Vector2 _distanceRange = new Vector2(1.35f, 6.5f);
    [SerializeField] private Vector2 _pitchRange = new Vector2(12f, 65f);
    [SerializeField] private float _zoomSensitivity = 0.001f;
    [SerializeField] private LayerMask _obstacles;
    [SerializeField, Min(0.001f)] private float _collisionRadius = 0.09f;
    [SerializeField, Min(0f)] private float _wallClearance = 0.05f;
    [SerializeField, Min(0.01f)] private float _distanceRecoverySpeed = 5f;

    private Camera _camera;
    private Vector3 _focus;
    private float _viewDistance;
    private Vector3 _lastDirection;

    private void OnEnable()
    {
        GetComponent<Camera>().depthTextureMode |= DepthTextureMode.Depth;
        _viewDistance = _offset.magnitude;
        _lastDirection = _offset.normalized;
        _focus = _target.position + Vector3.up * _eyeHeight;
        PlaceCamera();
    }

    private void LateUpdate()
    {
        Vector3 delta = _target.position - _focus;
        delta.y = 0f;
        _focus += (delta - Vector3.ClampMagnitude(delta, _deadZone)) * (1f - Mathf.Exp(-_followRate * Time.deltaTime));
        transform.position = _focus - transform.forward * _distance;
        UpdateWallOpacity(Time.deltaTime / _wallFadeTime);
    }

    private void UpdateWallOpacity(float fadeStep)
    {
        Vector3 feet = _target.position + Vector3.up * 0.08f;
        Vector3 body = _target.position + Vector3.up * _focusHeight;
        Vector3 head = body + Vector3.up * 0.4f;
        foreach (WallFade wall in _walls)
        {
            Vector2 drag = mouse.leftButton.isPressed || mouse.rightButton.isPressed
                ? mouse.delta.ReadValue() * _orbitSensitivity : Vector2.zero;
            float zoom = _offset.magnitude;
            float scroll = mouse.scroll.ReadValue().y;

            if (drag.sqrMagnitude > 0f)
            {
                float yaw = Mathf.Atan2(_offset.x, _offset.z) * Mathf.Rad2Deg + drag.x;
                float pitch = Mathf.Asin(_offset.normalized.y) * Mathf.Rad2Deg - drag.y;
                _offset = Quaternion.Euler(-Mathf.Clamp(pitch, _pitchRange.x, _pitchRange.y), yaw, 0f)
                    * Vector3.forward * zoom;
            }

            if (scroll != 0f)
            {
                zoom *= Mathf.Exp(-scroll * _zoomSensitivity);
                _offset = _offset.normalized * Mathf.Clamp(zoom, _distanceRange.x, _distanceRange.y);
            }
        }
    }

    private bool BlocksView(Bounds wall, Vector3 point)
    {
        // 직교 카메라에서는 여울이의 위치에서 카메라 평면 쪽으로 평행하게 검사
        float distanceToCamera = Vector3.Dot(point - transform.position, transform.forward) - _camera.nearClipPlane;
        if (distanceToCamera <= 0f) return false;

        Vector3 nearPoint = point - transform.forward * distanceToCamera;
        return wall.Contains(nearPoint)
            || (wall.IntersectRay(new Ray(nearPoint, transform.forward), out float distance)
                && distance >= 0f && distance < distanceToCamera);
    }

    private void OnDisable()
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
        float distance = GetClearDistance(pivot, direction, _distanceRange.y);
        float minimum = Mathf.Min(zoom, _distanceRange.x) - 0.001f;
        float nextDistance = Mathf.MoveTowards(_viewDistance, zoom, _distanceRecoverySpeed * Time.deltaTime);
        Vector3 cameraPosition = pivot + direction * Mathf.Min(nextDistance, distance);

        if (distance < minimum ||
            Physics.Linecast(anchor, cameraPosition, _obstacles, QueryTriggerInteraction.Ignore))
        {
            pivot = anchor;
            distance = GetClearDistance(pivot, direction, _distanceRange.y);

            if (distance < minimum) FindOpenSide(pivot, _distanceRange.y, minimum, ref direction, ref distance);
        }

        _offset = direction * zoom;
        _lastDirection = direction;
        _viewDistance = Mathf.Min(nextDistance, distance);
        transform.position = pivot + direction * _viewDistance;
        transform.rotation = Quaternion.LookRotation(-direction, Vector3.up);
    }

    private void FindOpenSide(Vector3 pivot, float maxDistance, float minimum, ref Vector3 direction, ref float distance)
    {
        float pitch = Mathf.Asin(direction.y) * Mathf.Rad2Deg;
        float yaw = Mathf.Atan2(_lastDirection.x, _lastDirection.z) * Mathf.Rad2Deg;
        Vector3 previous = Quaternion.Euler(-pitch, yaw, 0f) * Vector3.forward;

        const int ANGLE_STEP = 10;

        for (int step = 0; step < 360 / ANGLE_STEP; step++)
        {
            int angle = ((step + 1) / 2) * ANGLE_STEP;
            Vector3 candidate = Quaternion.AngleAxis(step % 2 == 0 ? angle : -angle, Vector3.up) * previous;
            float clearance = GetClearDistance(pivot, candidate, maxDistance);

            if (clearance <= distance) continue;

            direction = candidate;
            distance = clearance;

            if (distance >= minimum) return;
        }
    }

    private float GetClearDistance(Vector3 origin, Vector3 direction, float distance)
    {
        if (Physics.SphereCast(origin, _collisionRadius, direction, out RaycastHit hit, distance + _wallClearance,
            _obstacles, QueryTriggerInteraction.Ignore))
        {
            return Mathf.Max(0f, hit.distance - _wallClearance);
        }

        return distance;
    }
}
