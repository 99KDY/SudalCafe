using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

[ExecuteAlways]
[DefaultExecutionOrder(200)]
public class CRoomLighting : MonoBehaviour
{
    private const string _SHADOW_GATHER = "ROOM_SHADOW_GATHER";
    private const string _SHADOW_LITE = "ROOM_SHADOW_LITE";
    private const string _SHADOW_LITE_PREF = "SudalCafe.Graphics.LightweightShadows";
    private const int _MAX_WINDOWS = 8;
    private const int _MAX_SUN_POOLS = 8;
    private const int _MAX_LAMPS = 14;

    private struct SWorkShadow
    {
        public MeshFilter Filter;
        public Mesh Mesh;
        public Matrix4x4 Matrix;
    }

#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
    private const int _SUN_DEPTH_SIZE = 1536;
#else
    private const int _SUN_DEPTH_SIZE = 2048;
#endif
    private const int _FLOOR_LIGHT_SIZE = 512;
    private const int _FLOOR_LIGHT_PASS = 1;
    private const float _SUN_MOVE_THRESHOLD = 0.9999f;
    private const float _MOVER_REFRESH_SECONDS = 0.5f;

    private static readonly int _CENTER_ID = Shader.PropertyToID("_RoomCenter");
    private static readonly int _EVENING_ID = Shader.PropertyToID("_RoomEvening");
    private static readonly int _EVENING_FLOOR_ID = Shader.PropertyToID("_RoomEveningFloor");
    private static readonly int _FLOOR_LIGHT_ID = Shader.PropertyToID("_RoomFloorLight");
    private static readonly int _FLOOR_BOUNDS_ID = Shader.PropertyToID("_RoomFloorBounds");
    private static readonly int _SUN_DIR_ID = Shader.PropertyToID("_RoomSunDir");
    private static readonly int _CEILING_HEIGHT_ID = Shader.PropertyToID("_RoomCeilingHeight");
    private static readonly int _SUN_COLOR_ID = Shader.PropertyToID("_RoomSunColor");
    private static readonly int _SKY_COLOR_ID = Shader.PropertyToID("_RoomSkyColor");
    private static readonly int _AMB_TOP_ID = Shader.PropertyToID("_RoomAmbTop");
    private static readonly int _AMB_BOTTOM_ID = Shader.PropertyToID("_RoomAmbBottom");
    private static readonly int _PATCH_COLOR_ID = Shader.PropertyToID("_RoomPatchColor");
    private static readonly int _ENV_LOW_ID = Shader.PropertyToID("_RoomEnvLow");
    private static readonly int _ENV_MID_ID = Shader.PropertyToID("_RoomEnvMid");
    private static readonly int _ENV_HIGH_ID = Shader.PropertyToID("_RoomEnvHigh");
    private static readonly int _WINDOWS_ID = Shader.PropertyToID("_RoomWindows");
    private static readonly int _WINDOW_NORMALS_ID = Shader.PropertyToID("_RoomWindowNormals");
    private static readonly int _PATCHES_ID = Shader.PropertyToID("_RoomPatches");
    private static readonly int _LAMPS_ID = Shader.PropertyToID("_RoomLamps");
    private static readonly int _LAMP_COLORS_ID = Shader.PropertyToID("_RoomLampColors");
    private static readonly int _WINDOW_COUNT_ID = Shader.PropertyToID("_RoomWindowCount");
    private static readonly int _PATCH_COUNT_ID = Shader.PropertyToID("_RoomPatchCount");
    private static readonly int _LAMP_COUNT_ID = Shader.PropertyToID("_RoomLampCount");
    private static readonly int _POOL_ID = Shader.PropertyToID("_RoomPool");
    private static readonly int _POOL_SHAPE_ID = Shader.PropertyToID("_RoomPoolShape");
    private static readonly int _BAND_ID = Shader.PropertyToID("_RoomBand");
    private static readonly int _SHADOW_COOL_ID = Shader.PropertyToID("_RoomShadowCool");
    private static readonly int _UNIT_ID = Shader.PropertyToID("_RoomUnit");
    private static readonly int _CUT_ID = Shader.PropertyToID("_RoomCut");
    private static readonly int _SUN_DEPTH_ID = Shader.PropertyToID("_RoomSunDepth");
    private static readonly int _SUN_DEPTH_SIZE_ID = Shader.PropertyToID("_RoomSunDepthSize");
    private static readonly int _SUN_MATRIX_ID = Shader.PropertyToID("_RoomSunMatrix");
    private static readonly int _SUN_DEPTH_READY_ID = Shader.PropertyToID("_RoomSunDepthReady");
    private static readonly int _ACTIVE_ID = Shader.PropertyToID("_RoomLightActive");
    private static readonly int _CAPTURE_SCALE_ID = Shader.PropertyToID("_SunCaptureScale");
    private static readonly int _MOVER_UV_ID = Shader.PropertyToID("_RoomMoverUV");
    private static readonly int _MOVER_BOUNDS_ID = Shader.PropertyToID("_RoomMoverBounds");
    private static readonly int _MOVER_DEPTH_ID = Shader.PropertyToID("_RoomMoverDepth");
    private static readonly int _MOVER_READY_ID = Shader.PropertyToID("_RoomMoverReady");
    private static readonly int _SUN_CAPTURE_ID = Shader.PropertyToID("_SunCaptureMatrix");

    [Header("햇빛")]
    [Tooltip("실내 그림자의 방향을 결정하는 광원")]
    [SerializeField] private Light _sun;
    [Tooltip("창으로 들어오는 햇빛의 위쪽 경계를 정할 천장")]
    [SerializeField] private Renderer _ceiling;
    [SerializeField, ColorUsage(false, true)] private Color _sunColor = new Color(1.85f, 1.4738f, 1.0428f);
    [Tooltip("창으로 들어오는 하늘빛")]
    [SerializeField, ColorUsage(false, true)] private Color _skyColor = new Color(2.4746f, 3.0741f, 3.4893f);
    [Tooltip("위쪽을 향한 면의 환경광")]
    [SerializeField, ColorUsage(false, true)] private Color _ambientTop = new Color(0.9019f, 0.8427f, 0.6842f);
    [Tooltip("아래쪽을 향한 면의 환경광")]
    [SerializeField, ColorUsage(false, true)] private Color _ambientBottom = new Color(0.2997f, 0.1581f, 0.0811f);
    [Tooltip("햇빛이 닿는 바닥의 반사광")]
    [SerializeField, ColorUsage(false, true)] private Color _sunPoolColor = new Color(1.5377f, 0.8945f, 0.3736f);

    [Header("창과 실내 조명")]
    [Tooltip("XYZ = 창 중심, W = 면적")]
    [SerializeField] private Vector4[] _windows = new Vector4[0];
    [Tooltip("XYZ = 창에서 실내를 향하는 방향, W = 밝기")]
    [SerializeField] private Vector4[] _windowFacings = new Vector4[0];
    [Tooltip("XYZ = 바닥에 비친 햇빛의 중심, W = 면적")]
    [SerializeField] private Vector4[] _sunPools = new Vector4[0];
    [Tooltip("XYZ = 조명 위치, W = 강도")]
    [SerializeField] private Vector4[] _lamps = new Vector4[0];
    [Tooltip("RGB = 조명 색상, W = 아래쪽으로 빛을 집중하는 비율")]
    [SerializeField] private Vector4[] _lampColors = new Vector4[0];

    [Header("환경 반사")]
    [Tooltip("바닥 반사색")]
    [SerializeField, ColorUsage(false, true)] private Color _reflectLow = new Color(0.127f, 0.0526f, 0.0225f);
    [Tooltip("벽 반사색")]
    [SerializeField, ColorUsage(false, true)] private Color _reflectMiddle = new Color(0.6023f, 0.4707f, 0.2789f);
    [Tooltip("천장 반사색")]
    [SerializeField, ColorUsage(false, true)] private Color _reflectHigh = new Color(0.8843f, 0.8308f, 0.7013f);

    [Header("명암")]
    [Tooltip("명암 단계의 선명도")]
    [SerializeField, Range(0f, 1f)] private float _band = 1f;
    [Tooltip("그림자에 푸른색을 더하는 강도")]
    [SerializeField, Range(0f, 1f)] private float _shadowCool = 1f;

    [Header("수조 굴절광")]
    [Tooltip("XYZ = 조명 좌표계의 수면 중심, W = 굴절광 강도")]
    [SerializeField] private Vector4 _poolCenter;
    [Tooltip("XY = 수조의 긴 축 방향, ZW = 조명 좌표계에서 각 축 길이의 절반")]
    [SerializeField] private Vector4 _poolShape = new Vector4(0f, -1f, 2f, 2f);

    [Header("공간")]
    [Tooltip("월드 좌표를 조명 계산 좌표로 변환하는 배율")]
    [SerializeField, Min(0.01f)] private float _roomUnit = 0.9368f;
    [Tooltip("빛줄기와 안개를 계산할 월드 공간 범위")]
    [SerializeField] private Bounds _interior =
        new Bounds(new Vector3(-6.2f, 2.9f, -0.47f), new Vector3(19f, 5.8f, 13.2f));

    [Header("실내 그림자 맵")]
    [SerializeField] private Shader _sunDepthShader;
    [Tooltip("기본 목록 외에 그림자 맵에 포함할 렌더러")]
    [SerializeField] private Renderer[] _extraSunBlockers = new Renderer[0];
    [Tooltip("그림자 맵의 경계 여백(m)")]
    [SerializeField, Min(0f)] private float _sunDepthPadding = 0.1f;

    private readonly Vector4[] _windowBuffer = new Vector4[_MAX_WINDOWS];
    private readonly Vector4[] _windowFacingBuffer = new Vector4[_MAX_WINDOWS];
    private readonly Vector4[] _sunPoolBuffer = new Vector4[_MAX_SUN_POOLS];
    private readonly Vector4[] _lampBuffer = new Vector4[_MAX_LAMPS];
    private readonly Vector4[] _lampColorBuffer = new Vector4[_MAX_LAMPS];
    private readonly List<Material> _sharedMaterials = new List<Material>();
    private readonly List<Renderer> _sunBlockers = new List<Renderer>();
    private readonly List<MeshRenderer> _childRenderers = new List<MeshRenderer>();
    private RenderTexture _sunDepth;
    private RenderTexture _floorLight;
    private RenderTexture _eveningFloor;
    private int _lampCount;
    private bool _hasEvening;
    private Material _sunDepthMaterial;
    private bool _blendDepth;
    private bool _combineDepth;
    private bool _gatherShadows;
    private Vector4 _restoreBounds;
    private CommandBuffer _sunCommands;
    private Vector3 _sunForward;
    private readonly Dictionary<Renderer, SWorkShadow> _workShadows = new Dictionary<Renderer, SWorkShadow>();
    private CCafeOtter _otter;
    private CMachineSlot[] _machineSlots;
    private CMachine[] _installedMachines;
    private readonly List<Renderer> _movers = new List<Renderer>();
    private RenderTexture _moverDepth;
    private CommandBuffer _moverCommands;
    private Matrix4x4 _sunCapture;
    private Bounds _sunBounds;
    private bool _sunCaptureReady;
    private float _nextMoverRefresh;
    private Transform _customerRoot;
    private int _customerChildCount;
    private readonly List<GameObject> _sceneRoots = new List<GameObject>();
    private readonly List<Renderer> _rootRenderers = new List<Renderer>();
    private readonly List<Renderer> _sceneRenderers = new List<Renderer>();
    private readonly List<Material> _materials = new List<Material>();
    private readonly List<Material> _previousMaterials = new List<Material>();
    private Renderer[] _renderers;
    private bool _lightingDirty;

    internal bool IsWorking => _otter != null && _otter.IsWorking;
    internal int ShadowVersion { get; private set; }
    internal Vector4 MovingShadowBounds { get; private set; }
    internal float Evening { get; private set; }

    public Bounds Interior => _interior;

    public static bool LightweightShadowsEnabled { get; private set; } = true;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void LoadShadowPreference()
        => ApplyShadowPreference(PlayerPrefs.GetInt(_SHADOW_LITE_PREF, 1) != 0);

    public static void SetLightweightShadowsEnabled(bool enabled)
    {
        ApplyShadowPreference(enabled);
        PlayerPrefs.SetInt(_SHADOW_LITE_PREF, enabled ? 1 : 0);
        PlayerPrefs.Save();
    }

    private static void ApplyShadowPreference(bool enabled)
    {
        LightweightShadowsEnabled = enabled;
        if (enabled) Shader.EnableKeyword(_SHADOW_LITE);
        else Shader.DisableKeyword(_SHADOW_LITE);
    }

    public float RoomUnit => _roomUnit;

    internal Renderer[] Renderers => _renderers;

    private void OnEnable()
    {
        bool playing = Application.IsPlaying(gameObject);
        _hasEvening = playing && TryGetComponent(out CCafeEvening _);
        CCustomerFloor floor = playing ? FindAnyObjectByType<CCustomerFloor>() : null;
        _customerRoot = floor != null ? floor.transform : null;
        _otter = playing ? FindAnyObjectByType<CCafeOtter>() : null;

        if (playing)
        {
            _machineSlots = FindObjectsByType<CMachineSlot>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            _installedMachines = new CMachine[_machineSlots.Length];
        }

        _lightingDirty = true;
        PushGlobals();
        RenderSunDepth();
    }

    private void OnValidate()
    {
        _lightingDirty = true;
    }

    private void Update()
    {
        PushGlobals();

        bool sunMoved = _sun != null && Vector3.Dot(_sun.transform.forward, _sunForward) < _SUN_MOVE_THRESHOLD;

        if (sunMoved || (_sunDepth != null && !_sunDepth.IsCreated())) RenderSunDepth();
    }

    private void LateUpdate()
    {
        if (CFeverIntro.IsViewCovered(gameObject)) return;
#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
        if (CScreenFinish.HasMenuBackground(gameObject)) return;
#endif

        RenderMoverDepth();
    }

    private void OnDisable()
    {
        if (_gatherShadows) Shader.DisableKeyword(_SHADOW_GATHER);

        Shader.SetGlobalFloat(_CEILING_HEIGHT_ID, 0f);
        Evening = 0f;
        Shader.SetGlobalFloat(_EVENING_ID, 0f);
        Shader.SetGlobalFloat(_ACTIVE_ID, 0f);
        Shader.SetGlobalFloat(_MOVER_READY_ID, 0f);
        _sunCaptureReady = false;
        _workShadows.Clear();
        ShadowVersion++;
        _renderers = null;

        if (_moverCommands != null)
        {
            _moverCommands.Release();
            _moverCommands = null;
        }

        if (_moverDepth != null)
        {
            _moverDepth.Release();
            ReleaseObject(_moverDepth);
            _moverDepth = null;
        }

        Shader.SetGlobalFloat(_SUN_DEPTH_READY_ID, 0f);

        if (_sunCommands != null)
        {
            _sunCommands.Release();
            _sunCommands = null;
        }

        Shader.SetGlobalVector(_FLOOR_BOUNDS_ID, Vector4.zero);

        if (_eveningFloor != null)
        {
            Shader.SetGlobalTexture(_EVENING_FLOOR_ID, null);
            _eveningFloor.Release();
            ReleaseObject(_eveningFloor);
            _eveningFloor = null;
        }

        if (_floorLight != null)
        {
            _floorLight.Release();
            ReleaseObject(_floorLight);
            _floorLight = null;
        }

        if (_sunDepth != null)
        {
            _sunDepth.Release();
            ReleaseObject(_sunDepth);
            _sunDepth = null;
        }

        if (_sunDepthMaterial != null)
        {
            ReleaseObject(_sunDepthMaterial);
            _sunDepthMaterial = null;
        }
    }

    private void PushGlobals()
    {
        Vector3 toSun = _sun != null ? -_sun.transform.forward : Vector3.up;
        Shader.SetGlobalVector(_SUN_DIR_ID, toSun);

        if (!_lightingDirty)
        {
            if ((_floorLight != null && !_floorLight.IsCreated()) ||
                (_eveningFloor != null && !_eveningFloor.IsCreated()))
            {
                RenderFloorLight();
            }

            return;
        }

        _lightingDirty = false;
        Shader.SetGlobalFloat(_CEILING_HEIGHT_ID, _ceiling != null ? _ceiling.bounds.min.y : 0f);
        int windowCount = Mathf.Min(CopyPadded(_windows, _windowBuffer),
            CopyPadded(_windowFacings, _windowFacingBuffer));
        int poolCount = CopyPadded(_sunPools, _sunPoolBuffer);
        _lampCount = Mathf.Min(CopyPadded(_lamps, _lampBuffer), CopyPadded(_lampColors, _lampColorBuffer));

        Shader.SetGlobalVectorArray(_WINDOWS_ID, _windowBuffer);
        Shader.SetGlobalVectorArray(_WINDOW_NORMALS_ID, _windowFacingBuffer);
        Shader.SetGlobalVectorArray(_PATCHES_ID, _sunPoolBuffer);
        Shader.SetGlobalVectorArray(_LAMPS_ID, _lampBuffer);
        Shader.SetGlobalFloat(_WINDOW_COUNT_ID, windowCount);
        Shader.SetGlobalFloat(_PATCH_COUNT_ID, poolCount);
        Shader.SetGlobalFloat(_LAMP_COUNT_ID, _lampCount);

        Vector3 center = _interior.center * _roomUnit;
        Shader.SetGlobalVector(_CENTER_ID, new Vector4(center.x, center.z, 0f, 0f));
        Shader.SetGlobalVector(_POOL_ID, _poolCenter);
        Shader.SetGlobalVector(_POOL_SHAPE_ID, _poolShape);
        Shader.SetGlobalFloat(_SHADOW_COOL_ID, _shadowCool);
        Shader.SetGlobalFloat(_UNIT_ID, _roomUnit);
        Shader.SetGlobalFloat(_ACTIVE_ID, 1f);
        ApplyLight(Evening);
        RenderFloorLight();

        Shader.SetGlobalVector(_CUT_ID, Vector4.zero);
    }

    internal void SetEvening(float amount)
    {
        Evening = amount;
        ApplyLight(amount);
    }

    private void ApplyLight(float amount)
    {
        Shader.SetGlobalFloat(_EVENING_ID, amount);
        Shader.SetGlobalVector(_SUN_COLOR_ID, Color.Lerp(_sunColor, new Color(.058f, .133f, .314f), amount));
        Shader.SetGlobalVector(_SKY_COLOR_ID, Color.Lerp(_skyColor, new Color(.113f, .362f, .908f), amount));
        Shader.SetGlobalVector(_AMB_TOP_ID, Color.Lerp(_ambientTop, new Color(.357f, .257f, .245f), amount));
        Shader.SetGlobalVector(_AMB_BOTTOM_ID, Color.Lerp(_ambientBottom, new Color(.287f, .186f, .141f), amount));
        Shader.SetGlobalVector(_PATCH_COLOR_ID, Color.Lerp(_sunPoolColor, new Color(.018f, .034f, .075f), amount));
        Shader.SetGlobalVector(_ENV_LOW_ID, Color.Lerp(_reflectLow, new Color(.31f, .159f, .083f), amount));
        Shader.SetGlobalVector(_ENV_MID_ID, Color.Lerp(_reflectMiddle, new Color(.72f, .423f, .219f), amount));
        Shader.SetGlobalVector(_ENV_HIGH_ID, Color.Lerp(_reflectHigh, new Color(.418f, .298f, .284f), amount));
        Shader.SetGlobalFloat(_BAND_ID, Mathf.Lerp(_band, .67f, amount));

        for (int i = 0; i < _lampCount; i++)
        {
            Vector4 lamp = _lampBuffer[i];
            Vector4 color = _lampColors[i];
            Vector3 morning = (Vector3)color * lamp.w;
            Vector3 evening = color.w > .5f
                ? new Vector3(1f, .639f, .344f) * PendantPower(lamp.x)
                : new Vector3(1f, .249f, .048f) * 3.19f;
            Vector3 light = Vector3.Lerp(morning, evening, amount);
            _lampColorBuffer[i] = new Vector4(light.x, light.y, light.z, color.w);
        }

        Shader.SetGlobalVectorArray(_LAMP_COLORS_ID, _lampColorBuffer);
    }

    private float PendantPower(float x)
    {
        float offset = x - _interior.center.x * _roomUnit;

        if (offset > 5f) return 4.32f;

        return offset > 0f ? 6.38f : 6.86f;
    }

    private void RenderFloorLight()
    {
        Shader.SetGlobalVector(_FLOOR_BOUNDS_ID, Vector4.zero);

        if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null ||
            !SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.ARGBHalf)) return;

        Material material = GetSunDepthMaterial();
        Vector3 size = _interior.size;

        if (material == null || material.passCount <= _FLOOR_LIGHT_PASS || size.x <= 0f || size.z <= 0f) return;

        if (_floorLight == null)
        {
            _floorLight = new RenderTexture(_FLOOR_LIGHT_SIZE, _FLOOR_LIGHT_SIZE, 0,
                RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear)
            {
                name = "Room Floor Light",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.HideAndDontSave
            };
        }

        Vector3 min = _interior.min;
        Vector4 bounds = new Vector4(min.x, min.z, size.x, size.z);
        Shader.SetGlobalVector(_FLOOR_BOUNDS_ID, bounds);
        RenderTexture previous = RenderTexture.active;

        if (_hasEvening)
        {
            if (_eveningFloor == null)
            {
                _eveningFloor = new RenderTexture(_FLOOR_LIGHT_SIZE / 2, _FLOOR_LIGHT_SIZE / 2, 0,
                    RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear)
                {
                    name = "Evening Floor Light",
                    wrapMode = TextureWrapMode.Clamp,
                    filterMode = FilterMode.Bilinear,
                    hideFlags = HideFlags.HideAndDontSave
                };
            }

            ApplyLight(1f);
            Graphics.Blit(null, _eveningFloor, material, _FLOOR_LIGHT_PASS);
            Shader.SetGlobalTexture(_EVENING_FLOOR_ID, _eveningFloor);
            ApplyLight(0f);
        }

        Graphics.Blit(null, _floorLight, material, _FLOOR_LIGHT_PASS);

        if (Evening > 0f) ApplyLight(Evening);

        RenderTexture.active = previous;
        Shader.SetGlobalTexture(_FLOOR_LIGHT_ID, _floorLight);
    }

    private static int CopyPadded(Vector4[] source, Vector4[] target)
    {
        int count = source != null ? Mathf.Min(source.Length, target.Length) : 0;

        for (int i = 0; i < target.Length; i++)
        {
            target[i] = i < count ? source[i] : new Vector4(0f, 0f, 0f, 1f);
        }

        return count;
    }

    private void RenderSunDepth()
    {
        Shader.SetGlobalFloat(_SUN_DEPTH_READY_ID, 0f);

        if (_sun == null || SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) return;

        _sunForward = _sun.transform.forward;
        Material material = GetSunDepthMaterial();

        if (material == null) return;

        CollectSunBlockers();

        if (_sunBlockers.Count == 0) return;

        Bounds bounds = _sunBlockers[0].bounds;

        foreach (Renderer blocker in _sunBlockers)
        {
            bounds.Encapsulate(blocker.bounds);
        }

        bounds.Expand(_sunDepthPadding);
        Matrix4x4 capture = BuildSunMatrix(bounds, _sunForward);
        EnsureSunDepthTarget();

        _sunCommands ??= new CommandBuffer { name = "Room Sun Depth" };
        _sunCommands.Clear();
        _sunCommands.SetRenderTarget(_sunDepth);
        _sunCommands.ClearRenderTarget(true, true, Color.white);
        _sunCommands.SetGlobalMatrix(_SUN_CAPTURE_ID, capture);
        _sunCommands.SetGlobalFloat(_CAPTURE_SCALE_ID, 1f);

        foreach (Renderer blocker in _sunBlockers)
        {
            int submeshCount = GetSubmeshCount(blocker);

            for (int submesh = 0; submesh < submeshCount; submesh++)
            {
                _sunCommands.DrawRenderer(blocker, material, submesh, 0);
            }
        }

        Graphics.ExecuteCommandBuffer(_sunCommands);
        Shader.SetGlobalTexture(_SUN_DEPTH_ID, _sunDepth);
        Shader.SetGlobalFloat(_SUN_DEPTH_SIZE_ID, _sunDepth.width);
        Shader.SetGlobalMatrix(_SUN_MATRIX_ID, capture);
        Shader.SetGlobalFloat(_SUN_DEPTH_READY_ID, 1f);
        _restoreBounds = new Vector4(0f, 0f, 1f, 1f);
        _sunCapture = capture;
        _sunBounds = bounds;
        _sunCaptureReady = true;
        _workShadows.Clear();
        ShadowVersion++;
        _nextMoverRefresh = 0f;
    }

    private void RenderMoverDepth()
    {
        Material material = _sunCaptureReady ? GetSunDepthMaterial() : null;

        if (material == null)
        {
            _renderers = null;
            Shader.SetGlobalFloat(_MOVER_READY_ID, 0f);

            return;
        }

        _moverCommands ??= new CommandBuffer { name = "Room Mover Depth" };
        _moverCommands.Clear();

        bool resetShadows = _workShadows.Count > 0 && WorkShadowsChanged();

        if (resetShadows)
        {
#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
            Graphics.ExecuteCommandBuffer(_sunCommands);
#endif
            _workShadows.Clear();
            ShadowVersion++;
            _nextMoverRefresh = 0f;
        }

        int childCount = _customerRoot != null ? _customerRoot.childCount : 0;
        bool machinesChanged = IsWorking && RefreshInstalledMachines();
        bool refresh = machinesChanged || childCount != _customerChildCount
            || Time.realtimeSinceStartup >= _nextMoverRefresh;

        if (refresh)
        {
            _customerChildCount = childCount;
            CollectMovers();
            _nextMoverRefresh = Time.realtimeSinceStartup + _MOVER_REFRESH_SECONDS;

            if (IsWorking && !resetShadows) CacheWorkShadows(material);
        }

        MovingShadowBounds = GetMovingShadowBounds();
        int size = GetMoverDepthSize(refresh);
        float scale = (float)_SUN_DEPTH_SIZE / size;
        _moverDepth = EnsureDepthTarget(_moverDepth, "Room Mover Depth", size);

        if (_combineDepth) RestoreSunDepth();

        _moverCommands.SetRenderTarget(_moverDepth);

        if (!_combineDepth) _moverCommands.ClearRenderTarget(true, true, Color.white);

        _moverCommands.SetGlobalMatrix(_SUN_CAPTURE_ID, _sunCapture);
        _moverCommands.SetGlobalFloat(_CAPTURE_SCALE_ID, scale);

        foreach (Renderer mover in _movers)
        {
            if (mover == null || !CastsSunShadow(mover)) continue;

            if (_combineDepth) IncludeShadow(ref _restoreBounds, mover.bounds);

            DrawMover(mover, material);
        }

        Shader.SetGlobalVector(_MOVER_UV_ID, new Vector4(scale, (1f - scale) * 0.5f, 0f, 0f));

        Graphics.ExecuteCommandBuffer(_moverCommands);
        Shader.SetGlobalTexture(_MOVER_DEPTH_ID, _moverDepth);
        Shader.SetGlobalFloat(_MOVER_READY_ID, 1f);
    }

    private void DrawMover(Renderer target, Material material)
    {
        int count = GetSubmeshCount(target);

        for (int submesh = 0; submesh < count; submesh++)
        {
            _moverCommands.DrawRenderer(target, material, submesh, 0);
        }
    }

    private bool RefreshInstalledMachines()
    {
        bool changed = false;

        for (int i = 0; i < _machineSlots.Length; i++)
        {
            CMachine machine = _machineSlots[i] != null ? _machineSlots[i].InstalledMachine : null;

            if (ReferenceEquals(machine, _installedMachines[i])) continue;

            _installedMachines[i] = machine;
            changed = true;
        }

        return changed;
    }

    private bool WorkShadowsChanged()
    {
        if (!IsWorking) return true;

        foreach (KeyValuePair<Renderer, SWorkShadow> pair in _workShadows)
        {
            Renderer target = pair.Key;
            SWorkShadow shadow = pair.Value;

            if (target == null || !CastsSunShadow(target) || shadow.Filter == null
                || shadow.Filter.sharedMesh != shadow.Mesh || target.localToWorldMatrix != shadow.Matrix)
            {
                return true;
            }
        }

        return false;
    }

    private void CacheWorkShadows(Material material)
    {
        bool added = false;

        for (int i = _movers.Count - 1; i >= 0; i--)
        {
            Renderer target = _movers[i];

            if (_workShadows.ContainsKey(target))
            {
#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
                _movers.RemoveAt(i);
#endif
                continue;
            }

            if (target is not MeshRenderer || target.transform.IsChildOf(_otter.transform)
                || (_customerRoot != null && target.transform.IsChildOf(_customerRoot))
                || target.GetComponentInParent<Animator>() != null
                || !target.TryGetComponent(out MeshFilter filter) || filter.sharedMesh == null) continue;

            if (!added)
            {
#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
                _moverCommands.SetRenderTarget(_sunDepth);
                _moverCommands.SetGlobalMatrix(_SUN_CAPTURE_ID, _sunCapture);
                _moverCommands.SetGlobalFloat(_CAPTURE_SCALE_ID, 1f);
#endif
                ShadowVersion++;
                added = true;
            }

            _workShadows.Add(target, new SWorkShadow
            {
                Filter = filter,
                Mesh = filter.sharedMesh,
                Matrix = target.localToWorldMatrix
            });

#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
            _movers.RemoveAt(i);
            DrawMover(target, material);
#endif
        }
    }

    private Vector4 GetMovingShadowBounds()
    {
        Vector4 rect = new Vector4(1f, 1f, 0f, 0f);

        if (!Application.isMobilePlatform && !IsWorking) return rect;

        foreach (Renderer mover in _movers)
        {
            if (mover == null || !CastsSunShadow(mover) || _workShadows.ContainsKey(mover)) continue;

            IncludeShadow(ref rect, mover.bounds);
        }

        return rect;
    }

    private int GetMoverDepthSize(bool refresh)
    {
#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
        Vector4 rect = MovingShadowBounds;

        Shader.SetGlobalVector(_MOVER_BOUNDS_ID, rect);

        if (_moverDepth != null && _moverDepth.width == _SUN_DEPTH_SIZE
            && (!refresh || _workShadows.Count == 0)) return _SUN_DEPTH_SIZE;

        const float margin = 0.25f + 2f / _SUN_DEPTH_SIZE;

        if (rect.x >= margin && rect.y >= margin && rect.z <= 1f - margin && rect.w <= 1f - margin)
        {
            return _SUN_DEPTH_SIZE / 2;
        }
#endif

        return _SUN_DEPTH_SIZE;
    }

    private void IncludeShadow(ref Vector4 rect, Bounds bounds)
    {
        Vector3 center = _sunCapture.MultiplyPoint3x4(bounds.center);

        for (int axis = 0; axis < 2; axis++)
        {
            Vector3 offset = Vector3.Scale(_sunCapture.GetRow(axis), bounds.extents);
            float radius = Mathf.Abs(offset.x) + Mathf.Abs(offset.y) + Mathf.Abs(offset.z);
            rect[axis] = Mathf.Min(rect[axis], center[axis] - radius);
            rect[axis + 2] = Mathf.Max(rect[axis + 2], center[axis] + radius);
        }
    }

    private void RestoreSunDepth()
    {
        Vector4 pixels = _restoreBounds * _SUN_DEPTH_SIZE;
        _restoreBounds = new Vector4(1f, 1f, 0f, 0f);
        int x = Mathf.Max(0, Mathf.FloorToInt(pixels.x) - 1);
        int y = Mathf.Max(0, Mathf.FloorToInt(pixels.y) - 1);
        int width = Mathf.Min(_SUN_DEPTH_SIZE, Mathf.CeilToInt(pixels.z) + 1) - x;
        int height = Mathf.Min(_SUN_DEPTH_SIZE, Mathf.CeilToInt(pixels.w) + 1) - y;

        if (!_moverDepth.IsCreated() || (width == _SUN_DEPTH_SIZE && height == _SUN_DEPTH_SIZE))
        {
            _moverCommands.CopyTexture(_sunDepth, _moverDepth);
        }

        else if (width > 0 && height > 0)
        {
            _moverCommands.CopyTexture(_sunDepth, 0, 0, x, y, width, height, _moverDepth, 0, 0, x, y);
        }
    }

    private void CollectRenderers()
    {
        _sceneRenderers.Clear();

        for (int i = 0; i < SceneManager.sceneCount; i++)
        {
            Scene scene = SceneManager.GetSceneAt(i);

            if (!scene.isLoaded) continue;

            scene.GetRootGameObjects(_sceneRoots);

            foreach (GameObject root in _sceneRoots)
            {
                root.GetComponentsInChildren(true, _rootRenderers);
                _sceneRenderers.AddRange(_rootRenderers);
            }
        }

        _materials.Clear();
        bool changed = _renderers == null || _renderers.Length != _sceneRenderers.Count;

        for (int i = 0; i < _sceneRenderers.Count; i++)
        {
            Renderer target = _sceneRenderers[i];

            if (!changed && _renderers[i] != target) changed = true;

            target.GetSharedMaterials(_sharedMaterials);
            _materials.AddRange(_sharedMaterials);
            _materials.Add(null); // 렌더러별 재질 슬롯 경계
        }

        if (!changed && _previousMaterials.Count == _materials.Count)
        {
            int i = 0;

            while (i < _materials.Count && _previousMaterials[i] == _materials[i]) i++;

            if (i == _materials.Count) return;
        }

        _previousMaterials.Clear();
        _previousMaterials.AddRange(_materials);
        _renderers = _sceneRenderers.ToArray();
    }

    private void CollectMovers()
    {
        _movers.Clear();
        CollectRenderers();

        foreach (Renderer candidate in _renderers)
        {
            bool mesh = candidate is MeshRenderer || candidate is SkinnedMeshRenderer;

            if (!mesh || candidate.transform.IsChildOf(transform) || !CastsSunShadow(candidate)) continue;

            if (System.Array.IndexOf(_extraSunBlockers, candidate) >= 0) continue;

            if (candidate.bounds.Intersects(_sunBounds)) _movers.Add(candidate);
        }
    }

    private void CollectSunBlockers()
    {
        _sunBlockers.Clear();
        GetComponentsInChildren(false, _childRenderers);

        foreach (MeshRenderer child in _childRenderers)
        {
            if (CastsSunShadow(child) && GetSubmeshCount(child) > 0) _sunBlockers.Add(child);
        }

        foreach (Renderer extra in _extraSunBlockers)
        {
            if (extra == null || !CastsSunShadow(extra) || GetSubmeshCount(extra) == 0) continue;

            _sunBlockers.Add(extra);
        }
    }

    private static bool CastsSunShadow(Renderer renderer)
    {
        return renderer.enabled && renderer.gameObject.activeInHierarchy
            && renderer.shadowCastingMode != ShadowCastingMode.Off;
    }

    private int GetSubmeshCount(Renderer renderer)
    {
        if (renderer is SkinnedMeshRenderer skinned)
        {
            return skinned.sharedMesh != null ? skinned.sharedMesh.subMeshCount : 0;
        }

        if (renderer.TryGetComponent(out MeshFilter filter) && filter.sharedMesh != null)
        {
            int count = filter.sharedMesh.subMeshCount;

            if (!renderer.isPartOfStaticBatch) return count;

            renderer.GetSharedMaterials(_sharedMaterials);

            return Mathf.Min(count, _sharedMaterials.Count);
        }

        return 0;
    }

    private static Matrix4x4 BuildSunMatrix(Bounds bounds, Vector3 sunForward)
    {
        Vector3 up = Mathf.Abs(sunForward.y) > 0.99f ? Vector3.forward : Vector3.up;
        Matrix4x4 toSun = Matrix4x4.Rotate(Quaternion.Inverse(Quaternion.LookRotation(sunForward, up)));
        Vector3 min = Vector3.positiveInfinity;
        Vector3 max = Vector3.negativeInfinity;

        for (int i = 0; i < 8; i++)
        {
            Vector3 corner = bounds.center + Vector3.Scale(bounds.extents,
                new Vector3((i & 1) == 0 ? -1f : 1f, (i & 2) == 0 ? -1f : 1f, (i & 4) == 0 ? -1f : 1f));
            Vector3 local = toSun.MultiplyPoint3x4(corner);
            min = Vector3.Min(min, local);
            max = Vector3.Max(max, local);
        }

        Vector3 size = Vector3.Max(max - min, Vector3.one * 0.001f);
        Vector3 scale = new Vector3(1f / size.x, 1f / size.y, 1f / size.z);
        Matrix4x4 fit = Matrix4x4.TRS(Vector3.Scale(-min, scale), Quaternion.identity, scale);

        return fit * toSun;
    }

    private void EnsureSunDepthTarget()
    {
        _sunDepth = EnsureDepthTarget(_sunDepth, "Room Sun Depth", _SUN_DEPTH_SIZE);
    }

    private RenderTexture EnsureDepthTarget(RenderTexture target, string targetName, int size)
    {
        if (target != null)
        {
            if (target.width == size) return target;

            target.Release();
            ReleaseObject(target);
        }

        RenderTextureFormat format = SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.RFloat)
            ? RenderTextureFormat.RFloat
            : RenderTextureFormat.RHalf;
        int depthBits = _blendDepth ? 0 : 24;
        target = new RenderTexture(size, size, depthBits, format, RenderTextureReadWrite.Linear)
        {
            name = targetName,
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Clamp,
            hideFlags = HideFlags.HideAndDontSave
        };
        target.Create();

        return target;
    }

    private Material GetSunDepthMaterial()
    {
        if (_sunDepthMaterial != null) return _sunDepthMaterial;

        Shader shader = _sunDepthShader != null
            ? _sunDepthShader
            : Shader.Find("Hidden/SudalCafe/RoastHouse/Sun Depth");

        if (shader == null) return null;

        _sunDepthMaterial = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
        _sunDepthMaterial.SetFloat("_Cull", (float)CullMode.Off);
        _blendDepth = SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.RFloat)
            && SystemInfo.SupportsBlendingOnRenderTextureFormat(RenderTextureFormat.RFloat);

        if (_blendDepth)
        {
            _sunDepthMaterial.SetInt("_DepthOp", (int)BlendOp.Min);
            _sunDepthMaterial.SetInt("_DstBlend", (int)BlendMode.One);
        }

        GraphicsDeviceType device = SystemInfo.graphicsDeviceType;
        bool canGather = SystemInfo.graphicsShaderLevel >= 45;
        _combineDepth = _blendDepth && device == GraphicsDeviceType.Direct3D11 && canGather
            && (SystemInfo.copyTextureSupport & CopyTextureSupport.Basic) != 0;
        bool mobileVulkan = Application.isMobilePlatform && device == GraphicsDeviceType.Vulkan;
        _gatherShadows = _combineDepth || (mobileVulkan && canGather);

        if (_gatherShadows) Shader.EnableKeyword(_SHADOW_GATHER);

        return _sunDepthMaterial;
    }

    private static void ReleaseObject(Object target)
    {
        if (Application.isPlaying) Destroy(target);

        else DestroyImmediate(target);
    }
}
