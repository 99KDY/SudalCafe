using UnityEngine;
using UnityEngine.InputSystem;

public class CCafeOtter : MonoBehaviour
{
    private enum EMode
    {
        Hall,
        Approach,
        Turn,
        Work
    }

    [SerializeField] private CharacterController _controller;
    [SerializeField] private Animation _motion;
    [SerializeField] private Camera _hallCamera;
    [SerializeField] private Camera _workCamera;
    [SerializeField] private GameObject _workUI;
    [SerializeField] private bool _useBusinessCycle;
    [SerializeField] private Transform _standAnchor;
    [SerializeField] private BoxCollider _entryArea;
    [SerializeField] private Transform _cup;
    [SerializeField] private CShootingManager _shooting;
    [SerializeField] private AnimationClip _idle;
    [SerializeField] private AnimationClip _walk;
    [SerializeField] private AnimationClip _run;
    [SerializeField] private AnimationClip _stand;
    [SerializeField] private AnimationClip _stepLeft;
    [SerializeField] private AnimationClip _stepRight;
    [SerializeField] private AnimationClip _aim;
    [SerializeField] private AnimationClip _throw;
    [SerializeField] private float _walkSpeed = 0.78f;
    [SerializeField] private float _runSpeed = 2.11f;
    [SerializeField] private float _turnSpeed = 540f;
    [SerializeField] private float _alignSpeed = 2.1f;
    [SerializeField] private float _railSpeed = 10f;
    [SerializeField] private float _blend = 0.12f;
    [SerializeField] private float _handContactTime = 0.1f;
    [SerializeField] private float _maxAimTurn = 7f;
    [SerializeField, Range(0f, 1f)] private float _aimTurnScale = 0.3f;
    [SerializeField, Range(0f, 1f)] private float _throwSkipRatio = 0.6f;

    private EMode _mode;
    private AnimationClip _currentClip;
    private float _floorY;
    private float _remainingThrowTime;
    private Vector3 _station;
    private float _cupOrigin;
    private CCafeBusinessUI _businessUI;

    private void Start()
    {
        _floorY = transform.position.y;
        _cupOrigin = Vector3.Dot(_cup.position, _standAnchor.right);
        _shooting.Launched += OnLaunch;
        SetWorkView(false);
        Play(_idle);

        if (_useBusinessCycle)
        {
            if (CGameManager.Instance != null) CGameManager.Instance.CloseBusiness();
            CCafeBusinessUI uiPrefab = Resources.Load<CCafeBusinessUI>("Prefabs/UI/CafeBusinessUI");
            if (uiPrefab != null)
            {
                _businessUI = Instantiate(uiPrefab);
                _businessUI.Bind(this, _shooting);
                _hallCamera.GetComponent<CHallCamera>().BindMobileControls(_businessUI);
            }
        }
    }

    private void OnDestroy()
    {
        if (_shooting != null) _shooting.Launched -= OnLaunch;
    }

    private void Update()
    {
        if (_useBusinessCycle && _mode == EMode.Work && CGameManager.Instance != null
            && CGameManager.Instance.BusinessState == EBusinessState.Closed)
        {
            ReturnToHall();
            return;
        }

        bool mobile = UnityEngine.Device.Application.isMobilePlatform;
        Keyboard keys = mobile ? null : Keyboard.current;
        bool pressedF = keys != null && keys.fKey.wasPressedThisFrame;

        if (_mode == EMode.Hall)
        {
            if (_useBusinessCycle && pressedF)
            {
                TryStartBusiness();
                return;
            }

            if (pressedF && _entryArea.bounds.Contains(transform.position + Vector3.up * 0.1f))
            {
                _controller.enabled = false;
                _station = GetStandPosition();
                transform.position = new Vector3(transform.position.x, _station.y, transform.position.z);
                _mode = EMode.Approach;

                return;
            }

            if (mobile && _businessUI != null)
            {
                Vector2 move = _businessUI.MoveStick;
                MoveInHall(move, move.sqrMagnitude >= 0.85f * 0.85f);
            }
            else if (keys != null)
            {
                MoveInHall(keys);
            }

            return;
        }

        if (!_useBusinessCycle && _mode == EMode.Work && pressedF && !_shooting.IsBusy)
        {
            ReturnToHall();
            return;
        }

        MoveAtStation();
    }

    public void TryStartBusiness()
    {
        if (!_useBusinessCycle || _mode != EMode.Hall || CGameManager.Instance == null
            || !CGameManager.Instance.TryOpenBusiness())
        {
            return;
        }

        // 홀 어디서 영업을 시작해도 가구를 통과하지 않게 작업 위치로 바로 이동
        _controller.enabled = false;
        _station = GetStandPosition();
        transform.SetPositionAndRotation(_station, _standAnchor.rotation);
        _mode = EMode.Work;
        SetWorkView(true);
        Play(_stand);
    }

    private void ReturnToHall()
    {
        Vector3 position = transform.position;
        position.y = _floorY;
        transform.position = position;
        _remainingThrowTime = 0f;
        _controller.enabled = true;
        _mode = EMode.Hall;
        SetWorkView(false);
        Play(_idle);
    }

    private void MoveInHall(Keyboard keys)
    {
        float x = (keys.dKey.isPressed || keys.rightArrowKey.isPressed ? 1 : 0)
            - (keys.aKey.isPressed || keys.leftArrowKey.isPressed ? 1 : 0);
        float z = (keys.wKey.isPressed || keys.upArrowKey.isPressed ? 1 : 0)
            - (keys.sKey.isPressed || keys.downArrowKey.isPressed ? 1 : 0);
        bool run = keys.leftShiftKey.isPressed || keys.rightShiftKey.isPressed;
        MoveInHall(new Vector2(x, z), run);
    }

    private void MoveInHall(Vector2 move, bool run)
    {
        Vector3 forward = Vector3.ProjectOnPlane(_hallCamera.transform.forward, Vector3.up).normalized;
        Vector3 direction = Vector3.ClampMagnitude(forward * move.y + Vector3.Cross(Vector3.up, forward) * move.x, 1f);
        Vector3 before = transform.position;
        _controller.Move(direction * ((run ? _runSpeed : _walkSpeed) * Time.deltaTime));

        if (direction.sqrMagnitude > 0f) TurnTowards(Quaternion.LookRotation(direction));

        bool moving = Vector3.Distance(transform.position, before) > 0.01f * Time.deltaTime;
        AnimationClip movement = run ? _run : _walk;
        Play(moving ? movement : _idle);
    }

    private Vector3 GetStandPosition()
    {
        Vector3 axis = _standAnchor.right;

        return _standAnchor.position + axis * (Vector3.Dot(_cup.position, axis) - _cupOrigin);
    }

    private void MoveAtStation()
    {
        if (_mode == EMode.Approach)
        {
            Vector3 delta = Vector3.ProjectOnPlane(_station - transform.position, Vector3.up);

            if (delta.sqrMagnitude > 0.0025f) TurnTowards(Quaternion.LookRotation(delta));

            transform.position = Vector3.MoveTowards(transform.position, _station, _alignSpeed * Time.deltaTime);
            Play(_walk);

            if (transform.position == _station) _mode = EMode.Turn;

            return;
        }

        if (_mode == EMode.Turn)
        {
            TurnTowards(_standAnchor.rotation);
            Play(_stand);

            if (Quaternion.Angle(transform.rotation, _standAnchor.rotation) < 1f)
            {
                _mode = EMode.Work;
                SetWorkView(true);
            }

            return;
        }

        if (_remainingThrowTime > 0f)
        {
            _remainingThrowTime -= Time.deltaTime;

            return;
        }

        if (!_shooting.InFlight) _station = GetStandPosition();

        float side = Vector3.Dot(_station - transform.position, _standAnchor.right);
        transform.position = Vector3.MoveTowards(transform.position, _station, _railSpeed * Time.deltaTime);

        if (_shooting.IsAiming)
        {
            Vector3 aim = _shooting.AimDirection;
            float yaw = Vector3.SignedAngle(_standAnchor.forward, aim, Vector3.up);
            float aimTurn = Mathf.Clamp(yaw * _aimTurnScale, -_maxAimTurn, _maxAimTurn);
            TurnTowards(_standAnchor.rotation * Quaternion.Euler(0f, aimTurn, 0f));
            Play(_aim);
            _motion[_aim.name].speed = 0f;
            _motion[_aim.name].normalizedTime = Mathf.Clamp(_shooting.Charge, 0f, 0.999f);
        }

        else
        {
            TurnTowards(_standAnchor.rotation);
            AnimationClip step = side > 0f ? _stepRight : _stepLeft;
            Play(Mathf.Abs(side) < 0.008f ? _stand : step);
        }
    }

    private void TurnTowards(Quaternion rotation)
    {
        transform.rotation = Quaternion.RotateTowards(transform.rotation, rotation, _turnSpeed * Time.deltaTime);
    }

    private void OnLaunch()
    {
        Play(_throw);
        float skip = _handContactTime * _throwSkipRatio * (1f - _shooting.Charge);
        _motion[_throw.name].time = skip;
        _remainingThrowTime = _throw.length - skip;
        _shooting.DelayLaunch(_handContactTime - skip);
    }

    private void SetWorkView(bool working)
    {
        _shooting.enabled = working;
        _workUI.SetActive(working);
        _workCamera.gameObject.SetActive(working);
        _hallCamera.gameObject.SetActive(!working);
    }

    private void Play(AnimationClip clip)
    {
        if (_currentClip == clip) return;

        _currentClip = clip;
        _motion.CrossFade(clip.name, _blend);
    }
}
