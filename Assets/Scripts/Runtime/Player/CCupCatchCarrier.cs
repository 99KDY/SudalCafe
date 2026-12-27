using UnityEngine;

public class CCupCatchCarrier : MonoBehaviour
{
    private enum EPhase
    {
        None,
        Grab,
        Carry,
        Place,
        Return
    }

    private enum EMotion
    {
        WorkIdle = 3,
        CupCarryWalk = 8,
        CupPlace = 9,
        ReturnWalk = 10
    }

    private static readonly int _MOTION_HASH = Animator.StringToHash("Motion");
    private static readonly int _MOVE_RATE_HASH = Animator.StringToHash("MoveRate");

    [SerializeField] private CCafeOtter _otter;
    [SerializeField] private Animator _animator;
    [SerializeField] private CFinishedDrinkTray _tray;
    [Tooltip("연결 시 받기·들고 걷기·내려놓기에 모션 세트 사용")]
    [SerializeField] private CCupRoutine _routine;
    [Tooltip("오른손에 붙은 컵 바닥 자리")]
    [SerializeField] private Transform _cupGrip;
    [Tooltip("카운터 앞에서 컵을 내려놓는 동작. 손 떼는 시점은 클립의 ReleaseCup 이벤트")]
    [SerializeField] private AnimationClip _placeClip;

    [Header("받기")]
    [Tooltip("레일에 온 컵을 손으로 옮겨 쥐는 시간")]
    [SerializeField, Min(0.01f)] private float _grabDuration = 0.08f;

    [Header("들고 걷기")]
    [SerializeField, Min(0.1f)] private float _walkSpeed = 1.39f;
    [SerializeField, Min(0.1f)] private float _walkAcceleration = 5.3f;
    [Tooltip("회전 속도(rad/s)")]
    [SerializeField, Min(0.1f)] private float _turnSpeed = 10f;
    [SerializeField, Min(0.1f)] private float _turnAcceleration = 60f;
    [Tooltip("걷기 동작을 1배로 틀 때 발이 미끄러지지 않는 속도(m/s)")]
    [SerializeField, Min(0.1f)] private float _strideSpeed = 0.78f;

    [Header("내려놓기")]
    [Tooltip("손을 뗀 컵이 칸에 닿기까지 걸리는 시간")]
    [SerializeField, Min(0.01f)] private float _dropDuration = 0.05f;
    [Tooltip("내려놓기 동작 종료 전 복귀를 시작하는 시간(초)")]
    [SerializeField, Min(0f)] private float _returnOverlap = 0.1f;

    private EPhase _phase;
    private float _phaseTime;
    private Transform _body;
    private Transform _cupModel;
    private Vector3 _slotPosition;
    private float _cupBottomOffset;
    private Pose _grabStart;
    private Pose _stand;
    private bool _holding;
    private bool _dropping;
    private bool _placed;
    private Pose _dropStart;
    private float _dropTime;
    private float _speed;
    private float _turnRate;
    private float _moveRate;
    private float _releaseTime;
    private Vector3 _placeReach;

    /// <summary>컵을 받아 내려놓고 작업 자리로 돌아올 때까지 수달을 움직이는 중인지.</summary>
    public bool IsBusy => _routine != null ? _routine.IsBusy : _phase != EPhase.None;

    internal bool ControlsMovement => IsBusy || (_routine != null && _routine.IsInFlight);

    private void Start()
    {
        if (_routine != null)
        {
            _routine.Bind(_otter, _tray);

            return;
        }

        _body = _otter.transform;
        _releaseTime = FindReleaseTime();
        _placeReach = MeasurePlaceReach();
    }

    internal bool TryLaunch()
    {
        if (_routine == null || !_otter.IsWorking) return false;

        SetMotion(EMotion.WorkIdle);
        _routine.Launch();

        return true;
    }

    /// <summary>레일에 도착한 컵을 지금 받을 수 있는지 확인한다.</summary>
    public bool CanCatchAt(Vector3 cupPosition)
    {
        if (_routine != null) return _routine.IsInFlight && _otter.IsWorking;

        return !IsBusy && _otter.IsStandingFor(cupPosition);
    }

    /// <summary>완성 음료를 보관대 빈 칸에 등록하고, 복사 컵을 손에 쥐어 그 칸까지 옮기기 시작한다.</summary>
    public bool TryCatch(CDrinkSO drink, Transform sourceCup, int bounceCount, bool pendingHandFinish = false)
    {
        if (IsBusy || !_otter.IsWorking) return false;

        if (!_tray.TryStoreByHand(drink, sourceCup, out _cupModel, out _slotPosition,
            out _cupBottomOffset, bounceCount, pendingHandFinish))
        {
            return false;
        }

        if (_routine != null)
        {
            _routine.Catch(_cupModel, _slotPosition, _cupBottomOffset);

            return true;
        }

        _grabStart = new Pose(_cupModel.position, _cupModel.rotation);
        _holding = false;
        _dropping = false;
        _placed = false;
        _speed = 0f;
        _turnRate = 0f;
        _moveRate = -1f;
        StartPhase(EPhase.Grab);
        SetMotion(EMotion.WorkIdle);

        return true;
    }

    /// <summary>CupPlace 클립 이벤트: 손에서 컵을 떼어 칸으로 떨어뜨린다.</summary>
    public void ReleaseCup()
    {
        if (_phase != EPhase.Place || !_holding) return;

        _holding = false;
        _dropping = true;
        _dropTime = 0f;
        _dropStart = new Pose(_cupModel.position, _cupModel.rotation);
    }

    private void Update()
    {
        if (_phase == EPhase.None) return;

        if (!_otter.IsWorking || !_tray.isActiveAndEnabled)
        {
            Stop();

            return;
        }

        float deltaTime = Time.deltaTime;

        if (deltaTime <= 0f) return;

        _phaseTime += deltaTime;

        if (_phase == EPhase.Carry)
        {
            float distance = WalkTowards(_stand, deltaTime, out float yawLeft);

            // 거의 다 오면 내려놓는 동작을 먼저 섞기 시작하고, 남은 거리는 손을 떼기 전까지 맞춘다.
            if (distance > 0.027f || yawLeft > 0.2f) return;

            StartPhase(EPhase.Place);
            SetMotion(EMotion.CupPlace);
        }

        else if (_phase == EPhase.Place)
        {
            UpdatePlace(deltaTime);
        }

        else if (_phase == EPhase.Return)
        {
            Pose home = _otter.GetWorkPose();
            float distance = WalkTowards(home, deltaTime, out float yawLeft);

            if (distance > 0.001f || yawLeft > 0.005f) return;

            _body.SetPositionAndRotation(home.position, home.rotation);
            SetMotion(EMotion.WorkIdle);
            _phase = EPhase.None;
        }
    }

    private void LateUpdate()
    {
        if (_phase == EPhase.None || _placed) return;

        // 손 자세는 애니메이터가 이번 프레임 자세를 만든 뒤에 읽어야 한다.
        if (_phase == EPhase.Grab)
        {
            float amount = Mathf.SmoothStep(0f, 1f, Mathf.Min(1f, _phaseTime / _grabDuration));
            Pose grip = GetHeldPose();
            _cupModel.SetPositionAndRotation(Vector3.Lerp(_grabStart.position, grip.position, amount),
                Quaternion.Slerp(_grabStart.rotation, grip.rotation, amount));

            if (_phaseTime < _grabDuration) return;

            _holding = true;
            Quaternion face = _otter.GetWorkPose().rotation * Quaternion.Euler(0f, 180f, 0f);
            Vector3 stand = _slotPosition - face * new Vector3(_placeReach.x, 0f, _placeReach.z);
            stand.y = _body.position.y;
            _stand = new Pose(stand, face);
            StartPhase(EPhase.Carry);
            SetMotion(EMotion.CupCarryWalk);

            return;
        }

        if (_holding)
        {
            Pose grip = GetHeldPose();
            _cupModel.SetPositionAndRotation(grip.position, grip.rotation);

            return;
        }

        if (_dropping) AdvanceDrop(Time.deltaTime);
    }

    private void UpdatePlace(float deltaTime)
    {
        // 손을 떼기 전까지 설 자리와 방향으로 마저 다가가, 떼는 순간 딱 맞춘다.
        if (_holding)
        {
            Vector3 delta = _stand.position - _body.position;
            delta.y = 0f;
            float distance = delta.magnitude;
            float timeLeft = Mathf.Max(deltaTime, _releaseTime - _phaseTime);
            _speed = Mathf.Max(Mathf.Min(_speed, Mathf.Sqrt(2f * _walkAcceleration * distance)), distance / timeLeft);
            float move = distance < 1e-5f ? 1f : Mathf.Min(1f, _speed * deltaTime / distance);
            float turn = Mathf.Min(1f, deltaTime / timeLeft);
            _body.SetPositionAndRotation(_body.position + delta * move,
                Quaternion.Slerp(_body.rotation, _stand.rotation, turn));
        }

        if (_phaseTime < _placeClip.length - _returnOverlap) return;

        // 이벤트를 못 받았어도 컵이 손에 남지 않게 칸에 앉힌다.
        if (!_placed) SettleCup();

        StartPhase(EPhase.Return);
        _speed = 0f;
        _turnRate = 0f;
        _moveRate = -1f;
        SetMotion(EMotion.ReturnWalk);
    }

    private void AdvanceDrop(float deltaTime)
    {
        _dropTime += deltaTime;
        float progress = Mathf.Min(1f, _dropTime / _dropDuration);
        Vector3 rest = _slotPosition + Vector3.up * _cupBottomOffset;
        Vector3 position = Vector3.Lerp(_dropStart.position, rest, progress * progress);
        position.y += Mathf.Sin(progress * Mathf.PI) * 0.01f;
        _cupModel.SetPositionAndRotation(position, Quaternion.Slerp(_dropStart.rotation, GetUpright(), progress));

        if (progress >= 1f) SettleCup();
    }

    private void SettleCup()
    {
        _holding = false;
        _dropping = false;
        _placed = true;
        _cupModel.rotation = GetUpright();
        _tray.FinishHandStore();
    }

    private void Stop()
    {
        if (!_placed && _tray.isActiveAndEnabled) SettleCup();

        _phase = EPhase.None;
    }

    private void StartPhase(EPhase phase)
    {
        _phase = phase;
        _phaseTime = 0f;
    }

    // 손에 든 컵: 손잡이 자리는 컵 바닥이라 컵 원점은 그 위로 바닥 높이만큼.
    private Pose GetHeldPose()
    {
        return new Pose(_cupGrip.position + _cupGrip.up * _cupBottomOffset, _cupGrip.rotation);
    }

    private Quaternion GetUpright()
    {
        return Quaternion.Euler(0f, _cupModel.eulerAngles.y, 0f);
    }

    private float WalkTowards(Pose target, float deltaTime, out float yawLeft)
    {
        Vector3 position = _body.position;
        Vector3 delta = target.position - position;
        delta.y = 0f;
        float distance = delta.magnitude;
        float yaw = _body.eulerAngles.y * Mathf.Deg2Rad;
        float endYaw = target.rotation.eulerAngles.y * Mathf.Deg2Rad;
        float goYaw = Mathf.Atan2(delta.x, delta.z);

        // 멀면 가는 쪽을 보고, .35 m 안에서부터 마지막 방향으로 섞어 도착 전에 돌기 시작한다.
        float lookAhead = Mathf.Clamp01((distance - 0.05f) / 0.3f);
        float error = WrapAngle(endYaw + WrapAngle(goYaw - endYaw) * lookAhead - yaw);
        float wantedTurn = Mathf.Sign(error) * Mathf.Min(Mathf.Min(_turnSpeed,
            Mathf.Sqrt(2f * _turnAcceleration * Mathf.Abs(error))), Mathf.Max(14f * Mathf.Abs(error), 0.25f));
        bool braking = Mathf.Abs(wantedTurn) < Mathf.Abs(_turnRate) || wantedTurn * _turnRate < 0f;
        float turnStep = _turnAcceleration * deltaTime * (braking ? 2f : 1f);
        _turnRate += Mathf.Clamp(wantedTurn - _turnRate, -turnStep, turnStep);
        float turn = _turnRate * deltaTime;

        if (Mathf.Abs(turn) > Mathf.Abs(error))
        {
            turn = error;
            _turnRate = error / deltaTime;
        }

        yaw += turn;

        float offAngle = Mathf.Abs(WrapAngle(goYaw - yaw));
        float facing = distance > 0.05f ? Mathf.Max(0f, Mathf.Cos(Mathf.Min(offAngle * 1.1f, Mathf.PI * 0.5f))) : 1f;
        float wantedSpeed = Mathf.Min(Mathf.Min(_walkSpeed * facing, Mathf.Sqrt(2f * _walkAcceleration * distance)),
            Mathf.Max(12f * distance, 0.15f));
        _speed += Mathf.Clamp(wantedSpeed - _speed, -_walkAcceleration * 1.5f * deltaTime,
            _walkAcceleration * deltaTime);
        float step = Mathf.Min(distance, Mathf.Max(0f, _speed) * deltaTime);

        if (distance > 1e-5f) position += delta / distance * step;

        _body.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw * Mathf.Rad2Deg, 0f));

        float rate = Mathf.Max(step, Mathf.Abs(turn) * 0.085f) / deltaTime / _strideSpeed;
        _moveRate = _moveRate < 0f ? rate : Mathf.Lerp(_moveRate, rate, Mathf.Min(1f, deltaTime * 10f));
        _animator.SetFloat(_MOVE_RATE_HASH, Mathf.Max(_moveRate, 0.3f));
        yawLeft = Mathf.Abs(WrapAngle(endYaw - yaw));

        return distance - step;
    }

    private float FindReleaseTime()
    {
        foreach (AnimationEvent clipEvent in _placeClip.events)
        {
            if (clipEvent.functionName == nameof(ReleaseCup)) return clipEvent.time;
        }

        return 0f;
    }

    // 손 떼는 순간의 컵 바닥 위치(수달 기준)를 클립에서 한 번 재 둔다. 다음 프레임에 애니메이터가 자세를 덮어쓴다.
    private Vector3 MeasurePlaceReach()
    {
        _placeClip.SampleAnimation(_animator.gameObject, _releaseTime);

        return _body.InverseTransformPoint(_cupGrip.position);
    }

    private void SetMotion(EMotion motion)
    {
        _animator.SetInteger(_MOTION_HASH, (int)motion);
    }

    private static float WrapAngle(float radians)
    {
        return Mathf.Atan2(Mathf.Sin(radians), Mathf.Cos(radians));
    }
}
