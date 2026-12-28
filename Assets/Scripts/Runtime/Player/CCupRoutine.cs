using UnityEngine;

[DefaultExecutionOrder(100)]
public class CCupRoutine : MonoBehaviour
{
    private enum EPhase
    {
        Idle,
        Aim,
        Flight,
        Serve,
        Return
    }

    private const int _TAIL_SWING_INDEX = 0;
    private const int _SPIN_SERVE_INDEX = 2;
    private const float _TRAIL_START = -0.087f;
    private const float _TRAIL_END = 0.096f;
    private const float _TRAIL_DURATION = 0.073f;

    [SerializeField] private CShootingManager _shooting;
    [SerializeField] private Transform _cup;
    [SerializeField] private SkinnedMeshRenderer _face;
    [SerializeField] private CCupMotionSet _normal;
    [SerializeField] private CCupMotionSet _fever;
    [SerializeField, Min(0.01f)] private float _aimTime = 0.26f;
    [SerializeField, Min(0.01f)] private float _returnTime = 0.23f;
    [SerializeField, HideInInspector] private Transform[] _bones;

    private static readonly int _TRAIL_TEXTURE_ID = Shader.PropertyToID("_MainTex_ST");
    private static readonly int _TRAIL_TINT_ID = Shader.PropertyToID("_TintColor");

    private CCafeOtter _otter;
    private CFinishedDrinkTray _tray;
    private CCupMotionSet _set;
    private CCupMotionSet.CShot _shot;
    private CCupMotionSet.CClip _approach;
    private CCupMotionSet.CClip _shortApproach;
    private CCupMotionSet.CClip _serve;
    private float _stride;
    private double _contactAt;
    private double _caughtAt;
    private MaterialPropertyBlock _trailProperties;
    private EPhase _phase;
    private int _shotIndex = -1;
    private int _serveIndex = -1;
    private int[] _serveOrder;
    private int[] _remainingShots;
    private int _remainingCount;
    private int _serveShift;
    private double _feverStart = -1d;
    private float _time;
    private float _flightTime;
    private float _waitTime;
    private float _waterHeight;
    private Pose _home;
    private Vector3 _origin;
    private Vector3 _travel;
    private Vector3 _slotOffset;
    private Transform _drink;
    private Vector3 _bottom;
    private Quaternion _cupRotation;
    private float _cupOffset;
    private bool _committed;
    private bool _spinCup;
    private Pose _returnStart;
    private Quaternion[] _returnPose;
    private Vector3 _returnHips;

    internal bool IsBusy => _phase == EPhase.Serve || (_phase == EPhase.Return && _committed);
    internal bool IsInFlight => _phase == EPhase.Flight;

    internal void Bind(CCafeOtter otter, CFinishedDrinkTray tray)
    {
        _otter = otter;
        _tray = tray;

        int count = Mathf.Max(_normal.Shots.Length, _fever.Shots.Length);
        _serveOrder = new int[count];
        _remainingShots = new int[count];
        _returnPose = new Quaternion[_bones.Length];
        _trailProperties = new MaterialPropertyBlock();
    }

    private void OnDisable()
    {
        if (_phase != EPhase.Idle) StopRoutine();
    }

    private void SelectShot()
    {
        CGameManager game = CGameManager.Instance;
        bool fever = game != null && game.IsFeverActive;
        CCupMotionSet set = fever ? _fever : _normal;
        bool firstFeverShot = fever && _feverStart != game.FeverStartedAt;

        if (_set == set && !firstFeverShot && _shot != null) return;

        if (_phase == EPhase.Aim) _time = 0f;

        if (_set != set || firstFeverShot)
        {
            _set = set;
            _serveShift = 0;
            _remainingCount = 0;
            _shotIndex = -1;
            _serveIndex = -1;
        }

        if (fever) _feverStart = game.FeverStartedAt;

        if (_remainingCount == 0) ShuffleShots();

        int selected = 0;
        int choices = 0;

        for (int i = 0; i < _remainingCount; i++)
        {
            int shot = _remainingShots[i];
            int serve = _serveOrder[(shot + _serveShift) % _set.Serves.Length];

            if (firstFeverShot && shot != _TAIL_SWING_INDEX) continue;

            if (shot == _shotIndex || serve == _serveIndex) continue;

            choices++;

            if (Random.Range(0, choices) == 0) selected = i;
        }

        _shotIndex = _remainingShots[selected];
        _serveIndex = _serveOrder[(_shotIndex + _serveShift) % _set.Serves.Length];
        _shot = set.Shots[_shotIndex];
        _serve = set.Serves[_serveIndex];

        _remainingCount--;
        _remainingShots[selected] = _remainingShots[_remainingCount];

        if (_remainingCount == 0) _serveShift = (_serveShift + 1) % _set.Serves.Length;
    }

    private void ShuffleShots()
    {
        _remainingCount = _set.Shots.Length;

        for (int i = 0; i < _remainingCount; i++)
        {
            _remainingShots[i] = i;

            if (_serveShift != 0) continue;

            int index = Random.Range(0, i + 1);
            _serveOrder[i] = _serveOrder[index];
            _serveOrder[index] = i;
        }
    }

    private void BeginAim()
    {
        _time = 0f;
        _phase = EPhase.Aim;
    }

    private void ReadOrigin()
    {
        _home = _otter.GetWorkPose();
        _origin = _cup.position;

        if (_shooting.TryGetCupCenterBounds(out _, out Vector3 surface)) _waterHeight = surface.y;

        _origin.y = _waterHeight;
    }

    internal void Launch()
    {
        if (_phase != EPhase.Aim) _time = 0f;

        SelectShot();
        ReadOrigin();
        _phase = EPhase.Flight;
        _committed = true;

        float delay = _shot.contact - _shot.windup + Mathf.Max(0f, _aimTime - _time);
        _contactAt = Time.timeAsDouble + delay;
        _shooting.DelayLaunch(delay);

        _approach = null;
        _waitTime = 0f;
        _travel = Vector3.zero;

        if (!_shooting.TryGetCatchPoint(out Vector3 end, out float remaining)) return;

        _flightTime = Mathf.Max(remaining - delay, 0.001f);
        Vector3 right = _home.rotation * Vector3.right;
        float distance = Vector3.Dot(end - _origin, right);
        _travel = Vector3.ProjectOnPlane(end - _origin, Vector3.up);
        _travel += _home.rotation * Vector3.forward * _set.RailInset;
        _stride = Mathf.SmoothStep(0f, 1f, Mathf.Abs(distance) / _set.StrideDistance);

        CCupMotionSet.SApproach route = _shot.approaches[_serveIndex];
        float recovery = _shot.strike.duration - _shot.contact;
        CCupMotionSet.SApproach late = _set.LateApproaches[_serveIndex];

        if (_flightTime >= recovery + late.left.duration)
        {
            route = late;
            _waitTime = _flightTime - route.left.duration;
        }

        _approach = distance < 0f ? route.left : route.right;
        _shortApproach = distance < 0f ? route.nearLeft : route.nearRight;
    }

    internal void Catch(Transform drink, Vector3 slot, float offset)
    {
        _time = 0f;
        _caughtAt = Time.timeAsDouble;
        _phase = EPhase.Serve;
        _drink = drink;
        _cupOffset = offset;
        _cupRotation = _cup.rotation;
        _bottom = drink.position;
        _bottom.y = _waterHeight;

        Vector3 end = _serve.frames[_serve.frames.Length - 1].cup;
        _slotOffset = slot - (_bottom + _home.rotation * end);
        _spinCup = _set == _normal && _serveIndex == _SPIN_SERVE_INDEX;
    }

    private void LateUpdate()
    {
        if (!_otter.IsWorking || !_shooting.isActiveAndEnabled || !_tray.isActiveAndEnabled)
        {
            if (_phase != EPhase.Idle) StopRoutine();

            return;
        }

        if (_phase == EPhase.Flight)
        {
            PlayShot();

            return;
        }

        if (_phase == EPhase.Serve)
        {
            PlayServe();

            return;
        }

        if (_phase == EPhase.Return && !_shooting.IsAiming)
        {
            ReturnToStand();

            return;
        }

        if (_shooting.IsAiming)
        {
            if (_phase != EPhase.Aim) BeginAim();

            SelectShot();
            ReadOrigin();
            _time = Mathf.Min(_aimTime, _time + Time.deltaTime);

            float weight = _time / _aimTime;
            Apply(_shot.strike, _shot.windup * weight, Mathf.SmoothStep(0f, 1f, weight * 3f));
        }

        else if (_phase == EPhase.Aim)
        {
            BeginReturn();
        }
    }

    private void PlayShot()
    {
        if (!_shooting.InFlight)
        {
            BeginReturn();

            return;
        }

        float elapsed = (float)(Time.timeAsDouble - _contactAt);

        if (_approach != null && _shooting.TryGetCatchPoint(out _, out float remaining))
        {
            elapsed = _flightTime - remaining;
        }

        if (_face != null) _face.SetBlendShapeWeight(0, _shot.blink.Evaluate(elapsed));

        if (_shot.trail != null) DrawTrail(elapsed);

        if (_approach != null && elapsed >= 0f)
        {
            if (_waitTime > 0f)
            {
                float approachTime = elapsed - _waitTime;

                if (approachTime >= 0f) Apply(_approach, approachTime, 1f);

                else PlayRecovery(elapsed);

                return;
            }

            float lead = Mathf.Min(0.16f, 0.25f * Mathf.Min(_flightTime, _approach.duration));
            float progress = Mathf.InverseLerp(lead, _flightTime - lead, elapsed);
            float time = elapsed + progress * (_approach.duration - _flightTime);
            Apply(_approach, time, 1f);

            return;
        }

        if (elapsed >= 0f)
        {
            PlayRecovery(elapsed);

            return;
        }

        float strike = _shot.contact + elapsed;
        float windup = Mathf.Clamp01(1f + (strike - _shot.windup) / _aimTime);

        if (strike < _shot.windup) strike = _shot.windup * windup;

        Apply(_shot.strike, strike, Mathf.SmoothStep(0f, 1f, windup * 3f));
    }

    private void PlayRecovery(float elapsed)
    {
        float time = _shot.contact + elapsed;
        float idle = time - _shot.strike.duration;

        if (idle < 0f) Apply(_shot.strike, time, 1f);

        else Apply(_set.Wait, idle % _set.Wait.duration, 1f);
    }

    private void DrawTrail(float elapsed)
    {
        if (elapsed <= _TRAIL_START || elapsed >= _TRAIL_END) return;

        float opacity = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(_TRAIL_START, -0.026f, elapsed));
        opacity *= Mathf.SmoothStep(1f, 0f, Mathf.InverseLerp(0.006f, 0.092f, elapsed));
        _trailProperties.SetVector(_TRAIL_TEXTURE_ID, new Vector4(1f, 1f, 1f - elapsed / _TRAIL_DURATION, 0f));
        _trailProperties.SetColor(_TRAIL_TINT_ID, new Color(0.5f, 0.5f, 0.5f, opacity * 0.5f));
        Graphics.DrawMesh(_shot.trail, _origin, _home.rotation, _set.TrailMaterial, gameObject.layer,
            null, 0, _trailProperties, false, false);
    }

    private CCupMotionSet.SFrame Apply(CCupMotionSet.CClip clip, float time, float weight)
    {
        CCupMotionSet.SFrame frame;

        if (clip == _approach && _stride < 1f)
        {
            CCupMotionSet.SFrame near = _shortApproach.Sample(time, _bones);
            frame = clip.Sample(time, _bones, _stride);
            frame.position = Vector3.Lerp(near.position, frame.position, _stride);
            frame.rotation = Quaternion.Slerp(near.rotation, frame.rotation, _stride);
        }

        else
        {
            frame = clip.Sample(time, _bones, weight);
        }

        Vector3 position = _origin + _home.rotation * frame.position + _travel * frame.travel;
        position += _slotOffset * frame.turn;
        Quaternion rotation = _home.rotation * frame.rotation;

        if (_phase == EPhase.Serve)
        {
            Vector3 rest = _origin + _home.rotation * _shot.strike.frames[0].position;
            position += (_home.position - rest) * (1f - frame.travel);
        }

        else
        {
            position = Vector3.Lerp(_home.position, position, weight);
            rotation = Quaternion.Slerp(_home.rotation, rotation, weight);
            _returnStart = new Pose(position, rotation);
            _returnHips = _bones[0].localPosition;

            for (int i = 0; i < _bones.Length; i++)
            {
                _returnPose[i] = _bones[i].localRotation;
            }
        }

        _otter.transform.SetPositionAndRotation(position, rotation);

        return frame;
    }

    private void PlayServe()
    {
        _time = Mathf.Min((float)(Time.timeAsDouble - _caughtAt), _serve.duration);
        float back = Mathf.InverseLerp(_set.PlaceTime, _serve.duration, _time);
        float weight = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.7f, 1f, back));
        CCupMotionSet.SFrame frame = Apply(_serve, _time, weight);

        if (_drink != null)
        {
            Vector3 cup = _bottom + _home.rotation * frame.cup + _slotOffset * frame.transfer;
            float turn = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.04f, _set.PlaceTime, _time));
            float yaw = (Mathf.PI - 0.88f) * Mathf.Rad2Deg * turn;

            if (_spinCup) yaw += 360f * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.105f, 0.497f, _time));

            _drink.SetPositionAndRotation(cup + Vector3.up * _cupOffset, _cupRotation * Quaternion.Euler(0f, yaw, 0f));

            if (_time >= _set.PlaceTime) SettleCup();
        }

        if (_time >= _serve.duration) StopRoutine();
    }

    private void SettleCup()
    {
        if (_drink == null) return;

        _drink = null;
        _tray.FinishHandStore();
    }

    private void BeginReturn()
    {
        if (_face != null) _face.SetBlendShapeWeight(0, 0f);
        _time = 0f;
        _phase = EPhase.Return;
        ReturnToStand();
    }

    private void ReturnToStand()
    {
        _time += Time.deltaTime;
        float blend = Mathf.SmoothStep(0f, 1f, _time / _returnTime);
        Vector3 position = Vector3.Lerp(_returnStart.position, _home.position, blend);
        Quaternion turn = Quaternion.Slerp(_returnStart.rotation, _home.rotation, blend);
        _otter.transform.SetPositionAndRotation(position, turn);
        _bones[0].localPosition = Vector3.Lerp(_returnHips, _bones[0].localPosition, blend);

        for (int i = 0; i < _bones.Length; i++)
        {
            Transform bone = _bones[i];
            bone.localRotation = Quaternion.Slerp(_returnPose[i], bone.localRotation, blend);
        }

        if (_time >= _returnTime) StopRoutine();
    }

    private void StopRoutine()
    {
        SettleCup();

        if (_face != null) _face.SetBlendShapeWeight(0, 0f);

        _phase = EPhase.Idle;

        if (_committed) _shot = null;

        _committed = false;
        _travel = Vector3.zero;
        _slotOffset = Vector3.zero;
    }
}
