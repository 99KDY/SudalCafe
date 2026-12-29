using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;

public class CCremaWave : MonoBehaviour
{
    [SerializeField] private CCafeOtter _otter;
    [SerializeField] private CShootingManager _shooting;
    [SerializeField] private Transform _cup;
    [SerializeField] private Transform _head;
    [SerializeField] private MeshRenderer _surface;
    [SerializeField] private MeshRenderer _wave;
    [SerializeField] private Texture2D _grain;
    [SerializeField] private Shader _currentShader;
    [SerializeField] private Shader _sprayShader;
    [SerializeField] private bool _showCupWake;

    private const string _CUP_KEYWORD = "SUDAL_CUP_WAKE";
    private const string _KEYWORD = "SUDAL_CREMA_WAVE";
    private const float _REFERENCE_HALF_WIDTH = 1.475f;
    private const float _FADE_OUT = 0.38f;
    private const float _WAKE_TIME = 1.22f;
    private const float _CUP_WAKE_TIME = 0.56f;
    private const float _CUP_SPLASH_TIME = 0.44f;
    private const int _SEGMENTS = 4;
    private const int _FIELD_SIZE = 512;
    private const int _MOBILE_FIELD_SIZE = 320;

    private static readonly int _GRAIN_ID = Shader.PropertyToID("_CremaGrain");
    private static readonly int _FIELD_ID = Shader.PropertyToID("_CremaField");
    private static readonly int _LIGHT_ID = Shader.PropertyToID("_CremaLight");
    private static readonly int _CLOCK_ID = Shader.PropertyToID("_CremaClock");
    private static readonly int _HEAD_ID = Shader.PropertyToID("_CremaHead");
    private static readonly int _CUP_ID = Shader.PropertyToID("_CremaCup");
    private static readonly int _WAKE_ID = Shader.PropertyToID("_CupWake");
    private static readonly int _RUNS_ID = Shader.PropertyToID("_CremaRuns");
    private static readonly int _TIMES_ID = Shader.PropertyToID("_CremaTimes");
    private static readonly int _DROP_ID = Shader.PropertyToID("_CremaDrop");
    private static readonly int _POOL_ID = Shader.PropertyToID("_CremaPool");
    private static readonly int _CAUSTICS_ID = Shader.PropertyToID("_Caustics");

    private readonly Vector4[] _runs = new Vector4[_SEGMENTS];
    private readonly Vector4[] _times = new Vector4[_SEGMENTS];
    private MaterialPropertyBlock _properties;
    private Material _current;
    private Material _spray;
    private RenderTexture _field;
    private Mesh _ribbons;
    private SubMeshDescriptor[] _sprayRanges;
    private int _sprayCount = -1;
    private MeshRenderer _sprayRenderer;
    private double _startTime;
    private float _travel;
    private float _charge;
    private float _scale;
    private Vector2 _previous;
    private Vector2 _direction;
    private Rect _bounds;
    private float _previousTime;
    private int _count;
    private int _bounce;
    private bool _fever;
    private bool _moving;
    private bool _waitingForCatch;
    private bool _fieldCleared;
    private bool _warmingUp;
    private bool _cupWarmedUp;
    private bool _feverWarmedUp;

    private static bool FeverUnlocked => CGameManager.Instance != null && CGameManager.Instance.IsFeverUnlocked;

    public bool NeedsWarmUp => isActiveAndEnabled && !_warmingUp && _field == null
        && ((_showCupWake && !_cupWarmedUp) || (!_feverWarmedUp && FeverUnlocked));

    public IEnumerator WarmUp()
    {
        if (!NeedsWarmUp) yield break;

        _warmingUp = true;

        try
        {
            Vector3 local = _cup.position - _surface.transform.position;
            Vector2 offset = new Vector2(local.x, -local.z);

            if (_showCupWake && !_cupWarmedUp && TryBegin(offset, false))
            {
                RenderWarmUp();
                yield return null;

                if (_field == null) yield break;

                _cupWarmedUp = true;
                StopWave();
            }

            if (_feverWarmedUp || !FeverUnlocked || !TryBegin(offset, true)) yield break;

            RenderWarmUp();
            yield return null;
            _feverWarmedUp = _field != null;
        }
        finally
        {
            StopWave();
            _warmingUp = false;
        }
    }

    private void RenderWarmUp()
    {
        const float duration = 0.1f;
        Vector2 halfRun = Vector2.right * (_bounds.width * 0.1f);
        _previous = _bounds.center - halfRun;
        Track(_bounds.center + halfRun, true, duration);
        RenderWave(_previous, duration, 1f);
    }

    private void OnEnable()
    {
        _waitingForCatch = false;

        if (_showCupWake && _shooting != null) _shooting.Launched += OnLaunch;
    }

    private void OnDisable()
    {
        if (_shooting != null) _shooting.Launched -= OnLaunch;

        StopWave();
    }

    private void OnLaunch()
    {
        _waitingForCatch = false;
        _charge = _shooting.Charge;
    }

    private void OnDestroy()
    {
        if (_current != null) Destroy(_current);

        if (_spray != null) Destroy(_spray);

        if (_sprayRenderer != null) Destroy(_sprayRenderer.gameObject);

        if (_ribbons != null) Destroy(_ribbons);
    }

    private void LateUpdate()
    {
        if (_warmingUp) return;

        CGameManager game = CGameManager.Instance;

        if (!_otter.IsWorking || game == null)
        {
            StopWave();

            return;
        }

        bool fever = game.IsFeverActive;
        bool flight = _shooting.InFlight;

        if (_field != null && fever != _fever) StopWave();

        if (!fever && (!_showCupWake || _waitingForCatch || (!flight && _field == null))) return;

        Vector3 local = _cup.position - _surface.transform.position;
        Vector2 offset = new Vector2(local.x, -local.z);

        if (_field == null || (fever && _startTime != game.FeverStartedAt))
        {
            if (!TryBegin(offset, fever)) return;

            _startTime = fever ? game.FeverStartedAt : Time.timeAsDouble;
        }

        else if (Time.deltaTime == 0f) return;

        Vector2 position = offset / _scale;
        float elapsed = (float)(Time.timeAsDouble - _startTime);
        Track(position, flight, elapsed);

        if (!fever && _count == 0)
        {
            if (flight && _sprayRenderer.enabled)
            {
                _waitingForCatch = _shooting.TryGetCatchPoint(out _, out float secondsLeft) && secondsLeft <= 0f;

                if (!_waitingForCatch)
                {
                    Shader.DisableKeyword(_CUP_KEYWORD);
                    _sprayRenderer.enabled = false;
                }
            }

            if (!flight || _waitingForCatch) StopWave();

            return;
        }

        float strength = fever ? Mathf.SmoothStep(0f, 1f, game.FeverTimeLeft / _FADE_OUT) : 1f;
        RenderWave(position, elapsed, strength);
    }

    private bool TryBegin(Vector2 offset, bool fever)
    {
        _properties ??= new MaterialPropertyBlock();
        _surface.GetPropertyBlock(_properties);
        Texture caustics = _properties.GetTexture(_CAUSTICS_ID);
        _properties.Clear();

        if (caustics == null || !_shooting.TryGetCupCenterBounds(out Rect bounds, out _)) return false;

        if (_current == null)
        {
            _current = new Material(_currentShader);
            _spray = new Material(_sprayShader);
            CCremaSpray.SetDrops(_spray);
            _ribbons = CCremaSpray.BuildMesh(_SEGMENTS, out _sprayRanges);
            GameObject spray = new GameObject("Crema Spray");
            spray.layer = _surface.gameObject.layer;
            spray.transform.SetParent(transform, false);
            spray.AddComponent<MeshFilter>().sharedMesh = _ribbons;
            _sprayRenderer = spray.AddComponent<MeshRenderer>();
            _sprayRenderer.sharedMaterial = _spray;
            _sprayRenderer.shadowCastingMode = ShadowCastingMode.Off;
            _sprayRenderer.receiveShadows = false;
            _sprayRenderer.lightProbeUsage = LightProbeUsage.Off;
            _sprayRenderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
        }

        if (_field == null)
        {
            int size = Application.isMobilePlatform ? _MOBILE_FIELD_SIZE : _FIELD_SIZE;
            _field = RenderTexture.GetTemporary(size, size, 0, RenderTextureFormat.ARGBHalf,
                RenderTextureReadWrite.Linear);
            _field.filterMode = FilterMode.Bilinear;
            _field.wrapMode = TextureWrapMode.Clamp;
        }

        _scale = _surface.bounds.extents.x / _REFERENCE_HALF_WIDTH;
        _fieldCleared = false;
        _fever = fever;
        _travel = 0f;
        _previous = offset / _scale;
        _previousTime = 0f;
        _count = 0;
        _moving = false;
        Vector3 center = _surface.transform.position;
        _bounds = Rect.MinMaxRect((bounds.xMin - center.x) / _scale, (center.z - bounds.yMax) / _scale,
            (bounds.xMax - center.x) / _scale, (center.z - bounds.yMin) / _scale);
        Shader.SetGlobalVector(_POOL_ID, new Vector4(center.x, center.z, _scale, _REFERENCE_HALF_WIDTH));
        Shader.SetGlobalVector(_DROP_ID, _previous);
        Shader.SetGlobalTexture(_GRAIN_ID, _grain);
        Shader.SetGlobalTexture(_LIGHT_ID, caustics);
        Shader.SetGlobalTexture(_FIELD_ID, _field);

        if (fever) Shader.EnableKeyword(_KEYWORD);

        _sprayRenderer.transform.SetPositionAndRotation(center, Quaternion.identity);
        _sprayRenderer.transform.localScale = Vector3.one * _scale;
        _sprayRenderer.enabled = fever;
        _wave.enabled = fever;

        return true;
    }

    private void StopWave()
    {
        if (_field == null) return;

        if (_sprayRenderer != null) _sprayRenderer.enabled = false;

        if (_wave != null) _wave.enabled = false;

        Shader.DisableKeyword(_fever ? _KEYWORD : _CUP_KEYWORD);
        Shader.SetGlobalVector(_CLOCK_ID, Vector4.zero);
        Shader.SetGlobalTexture(_FIELD_ID, null);
        Shader.SetGlobalTexture(_LIGHT_ID, null);
        Shader.SetGlobalTexture(_GRAIN_ID, null);
        RenderTexture.ReleaseTemporary(_field);
        _field = null;
        _count = 0;
        _moving = false;
    }

    private void AddRun(Vector2 from, float time)
    {
        _travel = _bounce == 0 ? 0f : _travel + _times[0].z;
        _count = Mathf.Min(_count + 1, _SEGMENTS);

        for (int i = _count - 1; i > 0; i--)
        {
            _runs[i] = _runs[i - 1];
            _times[i] = _times[i - 1];
        }

        _runs[0] = new Vector4(from.x, from.y, from.x, from.y);
        _times[0] = new Vector4(time, time, 0f, _bounce);
    }

    private void ExtendRun(Vector2 to, float time)
    {
        _runs[0].z = to.x;
        _runs[0].w = to.y;
        _times[0].y = time;
        _times[0].z = Vector2.Distance(_runs[0], to);
    }

    private void Reflect(Vector2 position, float time)
    {
        Vector2 contact = _previous;
        double distance = double.PositiveInfinity;
        CPoolReflection.Wall wall = CPoolReflection.AdvanceToContact(_bounds, ref contact, _direction, ref distance);

        if (wall == CPoolReflection.Wall.None) return;

        float before = Vector2.Distance(_previous, contact);
        float after = Vector2.Distance(contact, position);

        if (!_fever)
        {
            float duration = _times[0].y - _times[0].x;
            float speed = _times[0].z / Mathf.Max(0.001f, duration);
            float reach = speed * (time - _previousTime);

            if (before + after > reach * 2f)
            {
                _moving = false;

                return;
            }
        }

        float hitTime = Mathf.Lerp(_previousTime, time, before / Mathf.Max(0.0001f, before + after));
        ExtendRun(contact, hitTime);
        _direction = CPoolReflection.Reflect(_direction, wall);
        _bounce++;
        AddRun(contact, hitTime);
    }

    private void Track(Vector2 position, bool flight, float time)
    {
        Vector2 delta = position - _previous;

        if (!flight || (!_fever && delta.sqrMagnitude <= 0.000001f))
        {
            _moving = false;
        }

        else if (delta.sqrMagnitude > 0.000001f)
        {
            Vector2 direction = delta.normalized;

            if (!_moving || _count == 0)
            {
                _moving = true;
                _bounce = 0;
                _direction = direction;
                AddRun(_previous, _previousTime);
            }

            else if (Vector2.Dot(_direction, direction) < 0.99995f)
            {
                Reflect(position, time);
            }

            if (_moving) ExtendRun(position, time);
        }

        _previous = position;
        _previousTime = time;

        float lifetime = _fever ? _WAKE_TIME : _CUP_WAKE_TIME;

        while (_count > 0 && time - _times[_count - 1].y > lifetime) _count--;
    }

    private void RenderWave(Vector2 position, float time, float strength)
    {
        if (_sprayCount != _count)
        {
            _ribbons.SetSubMesh(0, _sprayRanges[_count], MeshUpdateFlags.DontRecalculateBounds);
            _sprayCount = _count;
        }

        float flight = _moving ? 1f : 0f;
        float beat = _count > 0 ? Mathf.Clamp01(1f - (time - _times[0].x) / 0.18f) : 0f;

        if (_fever)
        {
            Shader.SetGlobalVector(_HEAD_ID, (_head.position - _surface.transform.position) / _scale);
        }

        else
        {
            if (!_sprayRenderer.enabled)
            {
                Shader.EnableKeyword(_CUP_KEYWORD);
                _sprayRenderer.enabled = true;
            }

            beat = Mathf.SmoothStep(0f, _bounce == 0 ? 0.7f : 0.45f, beat);
            Shader.SetGlobalVector(_WAKE_ID, new Vector4(_travel, _charge, _CUP_SPLASH_TIME, 0f));
        }

        Shader.SetGlobalVector(_CLOCK_ID, new Vector4(time, strength, _count, beat));
        Shader.SetGlobalVector(_CUP_ID, new Vector4(position.x, position.y, flight, 1f - flight));

        if (_count > 0 && _moving)
        {
            Shader.SetGlobalVectorArray(_RUNS_ID, _runs);
            Shader.SetGlobalVectorArray(_TIMES_ID, _times);
        }

        bool cleared = !_fever && _count > 0 && time - _times[0].y >= _CUP_SPLASH_TIME;

        if (cleared && _fieldCleared) return;

        RenderTexture previous = RenderTexture.active;
        Graphics.Blit(null, _field, _current);
        RenderTexture.active = previous;
        _fieldCleared = cleared;
    }
}
