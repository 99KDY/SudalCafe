using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;

public class CCafeOtter : MonoBehaviour
{
    private enum EMode
    {
        Hall,
        Approach,
        Turn,
        Work,
        Title,
        EnteringBusiness
    }

    private enum EMotion
    {
        Idle = 0,
        MoveWalk = 1,
        MoveRun = 2,
        WorkIdle = 3,
        WorkStepL = 4,
        WorkStepR = 5,
        CupAim = 6,
        CupThrow = 7
    }

    private static readonly int _MOTION_HASH = Animator.StringToHash("Motion");
    private static readonly int _CHARGE_HASH = Animator.StringToHash("Charge");
    private static readonly int _THROW_STATE_HASH = Animator.StringToHash("Base Layer.CupThrow");

    [SerializeField] private CharacterController _controller;
    [SerializeField] private Animator _animator;
    [SerializeField] private Camera _hallCamera;
    [SerializeField] private Camera _workCamera;
    [SerializeField] private GameObject _workUI;
    [SerializeField] private bool _useBusinessCycle;
    [SerializeField] private Transform _standAnchor;
    [SerializeField] private BoxCollider _entryArea;
    [SerializeField] private Transform _cup;
    [SerializeField] private CShootingManager _shooting;
    [SerializeField] private float _walkSpeed = 0.78f;
    [SerializeField] private float _runSpeed = 2.11f;
    [SerializeField] private float _turnSpeed = 540f;
    [SerializeField] private float _alignSpeed = 2.1f;
    [SerializeField] private float _railSpeed = 10f;
    [SerializeField, Min(0f)] private float _throwBlendTime = 0.12f;
    [SerializeField] private float _handContactTime = 0.1f;
    [SerializeField] private float _maxAimTurn = 7f;
    [SerializeField, Range(0f, 1f)] private float _aimTurnScale = 0.3f;
    [SerializeField, Range(0f, 1f)] private float _throwSkipRatio = 0.6f;

    [Header("타이틀")]
    [SerializeField] private Canvas _titleUiPrefab;
    [SerializeField] private Vector3 _titleCameraOffset = new Vector3(4.5f, 2.4f, -2.1f);
    [SerializeField, Min(0.1f)] private float _titleCameraSize = 2.1f;
    [SerializeField, Min(0.1f)] private float _titleTransitionTime = 1.35f;

    private EMode _mode;
    private float _floorY;
    private Vector3 _station;
    private float _cupOrigin;
    private CCafeBusinessUI _businessUI;
    private Canvas _titleUI;
    private CAudioSettingsUI _audioSettings;
    private Pose _workCameraPose;
    private float _workCameraSize;

    private void Start()
    {
        _floorY = transform.position.y;
        _cupOrigin = Vector3.Dot(_cup.position, _standAnchor.right);
        _shooting.Launched += OnLaunch;
        SetWorkView(false);
        SetMotion(EMotion.Idle);

        if (_useBusinessCycle)
        {
            if (CGameManager.Instance != null) CGameManager.Instance.CloseBusiness();
            CCafeBusinessUI uiPrefab = Resources.Load<CCafeBusinessUI>("Prefabs/UI/CafeBusinessUI");
            if (uiPrefab != null)
            {
                _businessUI = Instantiate(uiPrefab);
                _businessUI.Bind(this, _shooting);
            }

            CAudioSettingsUI settingsPrefab = Resources.Load<CAudioSettingsUI>("Prefabs/UI/AudioSettingsUI");
            if (settingsPrefab != null)
            {
                _audioSettings = Instantiate(settingsPrefab);
                _audioSettings.Bind(_shooting);
            }

            if (_titleUiPrefab != null) ShowTitle();
        }
    }

    private void OnDestroy()
    {
        if (_shooting != null) _shooting.Launched -= OnLaunch;
        if (_audioSettings != null) Destroy(_audioSettings.gameObject);
    }

    private void Update()
    {
        if (_mode == EMode.Title || _mode == EMode.EnteringBusiness) return;

        if (_useBusinessCycle && _mode == EMode.Work && CGameManager.Instance != null
            && CGameManager.Instance.BusinessState == EBusinessState.Closed)
        {
            ReturnToHall();
            return;
        }

        if (CAudioSettingsUI.BlocksGameplayInput) return;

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

    private void ShowTitle()
    {
        _mode = EMode.Title;
        if (_businessUI != null) _businessUI.gameObject.SetActive(false);

        // 작업대에 있는 여울이를 낮은 각도로 보여줌. 영업용 카메라 위치는 따로 기억해둠.
        _controller.enabled = false;
        Vector3 station = GetStandPosition();
        transform.SetPositionAndRotation(station, _standAnchor.rotation);
        Vector3 focus = station + new Vector3(0.45f, 0.28f, 0.25f);
        Transform cameraTransform = _workCamera.transform;
        _workCameraPose = new Pose(cameraTransform.position, cameraTransform.rotation);
        _workCameraSize = _workCamera.orthographicSize;
        cameraTransform.SetPositionAndRotation(focus + _titleCameraOffset,
            Quaternion.LookRotation(-_titleCameraOffset));
        _workCamera.orthographicSize = _titleCameraSize;
        _hallCamera.gameObject.SetActive(false);
        _workCamera.gameObject.SetActive(true);

        _titleUI = Instantiate(_titleUiPrefab);
        _titleUI.GetComponentInChildren<Button>().onClick.AddListener(StartFromTitle);
    }

    private void StartFromTitle()
    {
        if (_mode != EMode.Title || CAudioSettingsUI.BlocksGameplayInput) return;

        _mode = EMode.EnteringBusiness;
        if (_audioSettings != null) _audioSettings.SetEntryVisible(false);
        _titleUI.gameObject.SetActive(false);
        Destroy(_titleUI.gameObject);
        StartCoroutine(EnterBusinessFromTitle());
    }

    private IEnumerator EnterBusinessFromTitle()
    {
        Transform cameraTransform = _workCamera.transform;
        Pose titlePose = new Pose(cameraTransform.position, cameraTransform.rotation);
        float duration = Mathf.Max(0.1f, _titleTransitionTime);
        float elapsed = 0f;
        while (elapsed < duration)
        {
            yield return null;
            elapsed += Time.unscaledDeltaTime;
            float amount = Mathf.SmoothStep(0f, 1f, elapsed / duration);
            cameraTransform.SetPositionAndRotation(
                Vector3.Lerp(titlePose.position, _workCameraPose.position, amount),
                Quaternion.Slerp(titlePose.rotation, _workCameraPose.rotation, amount));
            _workCamera.orthographicSize = Mathf.Lerp(_titleCameraSize, _workCameraSize, amount);
        }

        cameraTransform.SetPositionAndRotation(_workCameraPose.position, _workCameraPose.rotation);
        _workCamera.orthographicSize = _workCameraSize;
        // 카메라가 도착한 프레임에도 컵 입력은 꺼두고, 다음 프레임에 영업을 시작함.
        yield return null;
        _mode = EMode.Hall;
        TryStartBusiness();
        if (_mode == EMode.Hall)
        {
            _controller.enabled = true;
            SetWorkView(false);
        }
        if (_businessUI != null) _businessUI.gameObject.SetActive(true);
        if (_audioSettings != null) _audioSettings.SetEntryVisible(true);
    }

    public void TryStartBusiness()
    {
        if (!_useBusinessCycle || _mode != EMode.Hall || CAudioSettingsUI.BlocksGameplayInput
            || CGameManager.Instance == null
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
        SetMotion(EMotion.WorkIdle);
    }

    private void ReturnToHall()
    {
        Vector3 position = transform.position;
        position.y = _floorY;
        transform.position = position;
        _controller.enabled = true;
        _mode = EMode.Hall;
        SetWorkView(false);
        SetMotion(EMotion.Idle);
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
        // 카메라가 비스듬해도 화면의 위와 오른쪽을 기준으로 이동
        Vector3 forward = Vector3.ProjectOnPlane(_hallCamera.transform.forward, Vector3.up).normalized;
        Vector3 right = _hallCamera.transform.right;
        Vector3 direction = Vector3.ClampMagnitude(right * move.x + forward * move.y, 1f);
        Vector3 before = transform.position;
        _controller.Move(direction * ((run ? _runSpeed : _walkSpeed) * Time.deltaTime));

        if (direction.sqrMagnitude > 0f) TurnTowards(Quaternion.LookRotation(direction));

        bool moving = Vector3.Distance(transform.position, before) > 0.01f * Time.deltaTime;
        EMotion movement = run ? EMotion.MoveRun : EMotion.MoveWalk;
        SetMotion(moving ? movement : EMotion.Idle);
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
            SetMotion(EMotion.MoveWalk);

            if (transform.position == _station) _mode = EMode.Turn;

            return;
        }

        if (_mode == EMode.Turn)
        {
            TurnTowards(_standAnchor.rotation);
            SetMotion(EMotion.WorkIdle);

            if (Quaternion.Angle(transform.rotation, _standAnchor.rotation) < 1f)
            {
                _mode = EMode.Work;
                SetWorkView(true);
            }

            return;
        }

        if (_animator.GetInteger(_MOTION_HASH) == (int)EMotion.CupThrow)
        {
            AnimatorStateInfo state = _animator.GetCurrentAnimatorStateInfo(0);

            if (state.fullPathHash != _THROW_STATE_HASH || state.normalizedTime < 1f) return;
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
            SetMotion(EMotion.CupAim);
            _animator.SetFloat(_CHARGE_HASH, Mathf.Clamp(_shooting.Charge, 0f, 0.999f));
        }

        else
        {
            TurnTowards(_standAnchor.rotation);
            EMotion step = side > 0f ? EMotion.WorkStepR : EMotion.WorkStepL;
            SetMotion(Mathf.Abs(side) < 0.008f ? EMotion.WorkIdle : step);
        }
    }

    private void TurnTowards(Quaternion rotation)
    {
        transform.rotation = Quaternion.RotateTowards(transform.rotation, rotation, _turnSpeed * Time.deltaTime);
    }

    private void OnLaunch()
    {
        SetMotion(EMotion.CupThrow);
        float skip = _handContactTime * _throwSkipRatio * (1f - _shooting.Charge);
        _animator.CrossFadeInFixedTime(_THROW_STATE_HASH, _throwBlendTime, 0, skip);
        _shooting.DelayLaunch(_handContactTime - skip);
    }

    private void SetWorkView(bool working)
    {
        _shooting.enabled = working;
        _workUI.SetActive(working);
        _workCamera.gameObject.SetActive(working);
        _hallCamera.gameObject.SetActive(!working);
    }

    private void SetMotion(EMotion motion)
    {
        _animator.SetInteger(_MOTION_HASH, (int)motion);
    }
}
