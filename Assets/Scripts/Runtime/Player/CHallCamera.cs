using UnityEngine;
using UnityEngine.InputSystem;

public class CHallCamera : MonoBehaviour
{
    [SerializeField] private Transform _target;
    [SerializeField] private Vector3 _offset = new Vector3(1.1f, 3.85f, 3.3f);
    [SerializeField] private float _eyeHeight = 1f;
    [SerializeField] private float _deadZone = 0.32f;
    [SerializeField] private float _followRate = 7f;
    [SerializeField] private float _orbitSensitivity = 0.22f;
    [SerializeField] private float _stickOrbitSpeed = 120f;
    [SerializeField] private Vector2 _distanceRange = new Vector2(1.35f, 6.5f);
    [SerializeField] private Vector2 _pitchRange = new Vector2(12f, 65f);
    [SerializeField] private float _zoomSensitivity = 0.001f;
    [SerializeField] private LayerMask _obstacles;
    [SerializeField, Min(0.001f)] private float _collisionRadius = 0.09f;
    [SerializeField, Min(0f)] private float _wallClearance = 0.05f;

    private Vector3 _focus;
    private CCafeBusinessUI _mobileControls;

    public void BindMobileControls(CCafeBusinessUI controls) => _mobileControls = controls;

    private void OnEnable()
    {
        GetComponent<Camera>().depthTextureMode |= DepthTextureMode.Depth;
        _focus = _target.position + Vector3.up * _eyeHeight;
        PlaceCamera();
    }

    private void LateUpdate()
    {
        if (UnityEngine.Device.Application.isMobilePlatform)
        {
            if (_mobileControls != null)
                Orbit(_mobileControls.CameraStick * (_stickOrbitSpeed * Time.unscaledDeltaTime), 0f);
        }
        else
        {
            Mouse mouse = Mouse.current;
            if (mouse != null)
            {
                Vector2 drag = mouse.leftButton.isPressed || mouse.rightButton.isPressed
                    ? mouse.delta.ReadValue() * _orbitSensitivity : Vector2.zero;
                Orbit(drag, mouse.scroll.ReadValue().y);
            }
        }

        Vector3 delta = _target.position + Vector3.up * _eyeHeight - _focus;
        _focus += (delta - Vector3.ClampMagnitude(delta, _deadZone)) * (1f - Mathf.Exp(-_followRate * Time.deltaTime));
        PlaceCamera();
    }

    private void Orbit(Vector2 drag, float scroll)
    {
        float yaw = Mathf.Atan2(_offset.x, _offset.z) * Mathf.Rad2Deg + drag.x;
        float pitch = Mathf.Asin(_offset.normalized.y) * Mathf.Rad2Deg - drag.y;
        pitch = Mathf.Clamp(pitch, _pitchRange.x, _pitchRange.y);
        float distance = _offset.magnitude * Mathf.Exp(-scroll * _zoomSensitivity);
        _offset = Quaternion.Euler(-pitch, yaw, 0f) * Vector3.forward
            * Mathf.Clamp(distance, _distanceRange.x, _distanceRange.y);
    }

    private void PlaceCamera()
    {
        Vector3 direction = _offset.normalized;
        float distance = _offset.magnitude;

        if (Physics.SphereCast(_focus, _collisionRadius, direction, out RaycastHit hit, distance, _obstacles,
            QueryTriggerInteraction.Ignore))
        {
            distance = Mathf.Max(0.15f, hit.distance - _wallClearance);
        }

        transform.position = _focus + direction * distance;
        transform.LookAt(_focus);
    }
}
