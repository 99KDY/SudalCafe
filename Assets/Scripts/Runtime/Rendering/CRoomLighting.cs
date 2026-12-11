using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

[ExecuteAlways]
public class CRoomLighting : MonoBehaviour
{
    private const int _MAX_WINDOWS = 8;
    private const int _MAX_SUN_POOLS = 8;
    private const int _MAX_LAMPS = 14;
    private const int _SUN_DEPTH_SIZE = 2048;
    private const float _SUN_MOVE_THRESHOLD = 0.9999f;
    private const float _MOVER_REFRESH_SECONDS = 0.5f;

    private static readonly int _SUN_DIR_ID = Shader.PropertyToID("_RoomSunDir");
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
    private static readonly int _MOVER_DEPTH_ID = Shader.PropertyToID("_RoomMoverDepth");
    private static readonly int _MOVER_READY_ID = Shader.PropertyToID("_RoomMoverReady");
    private static readonly int _SUN_CAPTURE_ID = Shader.PropertyToID("_SunCaptureMatrix");

    [Header("햇빛")]
    [Tooltip("방 안 햇빛의 방향과 그림자를 정하는 해")]
    [SerializeField] private Light _sun;
    [SerializeField, ColorUsage(false, true)] private Color _sunColor = new Color(1.85f, 1.4738f, 1.0428f);
    [Tooltip("창으로 들어오는 하늘빛")]
    [SerializeField, ColorUsage(false, true)] private Color _skyColor = new Color(2.4746f, 3.0741f, 3.4893f);
    [Tooltip("위를 보는 면이 받는 은은한 빛")]
    [SerializeField, ColorUsage(false, true)] private Color _ambientTop = new Color(0.9019f, 0.8427f, 0.6842f);
    [Tooltip("아래를 보는 면이 받는 바닥 되비침")]
    [SerializeField, ColorUsage(false, true)] private Color _ambientBottom = new Color(0.2997f, 0.1581f, 0.0811f);
    [Tooltip("바닥에 떨어진 햇빛 자리가 되비추는 빛")]
    [SerializeField, ColorUsage(false, true)] private Color _sunPoolColor = new Color(1.5377f, 0.8945f, 0.3736f);

    [Header("창과 실내 조명")]
    [Tooltip("xyz = 창 가운데, w = 창 넓이")]
    [SerializeField] private Vector4[] _windows = new Vector4[0];
    [Tooltip("xyz = 창이 방 안쪽으로 향한 방향, w = 밝기")]
    [SerializeField] private Vector4[] _windowFacings = new Vector4[0];
    [Tooltip("xyz = 바닥에 떨어진 햇빛 자리 가운데, w = 넓이")]
    [SerializeField] private Vector4[] _sunPools = new Vector4[0];
    [Tooltip("xyz = 조명 위치, w = 세기")]
    [SerializeField] private Vector4[] _lamps = new Vector4[0];
    [Tooltip("rgb = 조명 색, w = 1이면 갓이 있어 아래쪽을 더 밝힘")]
    [SerializeField] private Vector4[] _lampColors = new Vector4[0];

    [Header("되비침")]
    [Tooltip("금속·유약이 아래쪽으로 비추는 바닥 색")]
    [SerializeField, ColorUsage(false, true)] private Color _reflectLow = new Color(0.127f, 0.0526f, 0.0225f);
    [Tooltip("금속·유약이 옆으로 비추는 벽 색")]
    [SerializeField, ColorUsage(false, true)] private Color _reflectMiddle = new Color(0.6023f, 0.4707f, 0.2789f);
    [Tooltip("금속·유약이 위쪽으로 비추는 천장 색")]
    [SerializeField, ColorUsage(false, true)] private Color _reflectHigh = new Color(0.8843f, 0.8308f, 0.7013f);

    [Header("명암")]
    [Tooltip("밝기를 계단처럼 나누는 정도")]
    [SerializeField, Range(0f, 1f)] private float _band = 1f;
    [Tooltip("그늘을 하늘빛으로 식히는 정도")]
    [SerializeField, Range(0f, 1f)] private float _shadowCool = 1f;

    [Header("작업대 물빛")]
    [Tooltip("xyz = 수면 가운데(빛 좌표), w = 위쪽 면에 일렁이는 물빛 세기")]
    [SerializeField] private Vector4 _poolCenter;
    [Tooltip("xy = 수조 긴 축 방향, zw = 수조 반 크기(빛 좌표)")]
    [SerializeField] private Vector4 _poolShape = new Vector4(0f, -1f, 2f, 2f);

    [Header("공간")]
    [Tooltip("월드 좌표를 조명 계산 좌표로 변환하는 배율")]
    [SerializeField, Min(0.01f)] private float _roomUnit = 0.9368f;
    [Tooltip("햇빛 줄기와 실내 공기를 그릴 실내 공간(월드)")]
    [SerializeField] private Bounds _interior =
        new Bounds(new Vector3(-6.2f, 2.9f, -0.47f), new Vector3(19f, 5.8f, 13.2f));

    [Header("햇빛 그림자 지도")]
    [SerializeField] private Shader _sunDepthShader;
    [Tooltip("방 밖에 있지만 햇빛을 가리는 물체(작업대 기계 등)")]
    [SerializeField] private Renderer[] _extraSunBlockers = new Renderer[0];
    [Tooltip("그림자 지도가 덮는 상자를 방 물체보다 넓히는 거리(m)")]
    [SerializeField, Min(0f)] private float _sunDepthPadding = 0.1f;

    private readonly Vector4[] _windowBuffer = new Vector4[_MAX_WINDOWS];
    private readonly Vector4[] _windowFacingBuffer = new Vector4[_MAX_WINDOWS];
    private readonly Vector4[] _sunPoolBuffer = new Vector4[_MAX_SUN_POOLS];
    private readonly Vector4[] _lampBuffer = new Vector4[_MAX_LAMPS];
    private readonly Vector4[] _lampColorBuffer = new Vector4[_MAX_LAMPS];
    private readonly List<Renderer> _sunBlockers = new List<Renderer>();
    private readonly List<MeshRenderer> _childRenderers = new List<MeshRenderer>();
    private RenderTexture _sunDepth;
    private Material _sunDepthMaterial;
    private CommandBuffer _sunCommands;
    private Vector3 _sunForward;
    private readonly List<Renderer> _movers = new List<Renderer>();
    private RenderTexture _moverDepth;
    private CommandBuffer _moverCommands;
    private Matrix4x4 _sunCapture;
    private Bounds _sunBounds;
    private bool _sunCaptureReady;
    private float _nextMoverRefresh;

    /// <summary>햇빛 줄기와 실내 공기를 그릴 실내 공간(월드).</summary>
    public Bounds Interior => _interior;

    /// <summary>빛 계산 좌표 배율(빛 좌표 = 월드 × 배율).</summary>
    public float RoomUnit => _roomUnit;

    private void OnEnable()
    {
        PushGlobals();
        RenderSunDepth();
    }

    private void Update()
    {
        PushGlobals();

        bool sunMoved = _sun != null && Vector3.Dot(_sun.transform.forward, _sunForward) < _SUN_MOVE_THRESHOLD;

        if (sunMoved) RenderSunDepth();
    }

    private void LateUpdate()
    {
        RenderMoverDepth();
    }

    private void OnDisable()
    {
        Shader.SetGlobalFloat(_ACTIVE_ID, 0f);
        Shader.SetGlobalFloat(_MOVER_READY_ID, 0f);
        _sunCaptureReady = false;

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
        Shader.SetGlobalVector(_SUN_COLOR_ID, (Vector4)_sunColor);
        Shader.SetGlobalVector(_SKY_COLOR_ID, (Vector4)_skyColor);
        Shader.SetGlobalVector(_AMB_TOP_ID, (Vector4)_ambientTop);
        Shader.SetGlobalVector(_AMB_BOTTOM_ID, (Vector4)_ambientBottom);
        Shader.SetGlobalVector(_PATCH_COLOR_ID, (Vector4)_sunPoolColor);
        Shader.SetGlobalVector(_ENV_LOW_ID, (Vector4)_reflectLow);
        Shader.SetGlobalVector(_ENV_MID_ID, (Vector4)_reflectMiddle);
        Shader.SetGlobalVector(_ENV_HIGH_ID, (Vector4)_reflectHigh);

        // 전역 배열은 처음 넣은 길이로 고정되므로 항상 셰이더 최대 길이로 채워 넣는다.
        int windowCount = Mathf.Min(CopyPadded(_windows, _windowBuffer),
            CopyPadded(_windowFacings, _windowFacingBuffer));
        int poolCount = CopyPadded(_sunPools, _sunPoolBuffer);
        int lampCount = Mathf.Min(CopyPadded(_lamps, _lampBuffer), CopyPadded(_lampColors, _lampColorBuffer));
        Shader.SetGlobalVectorArray(_WINDOWS_ID, _windowBuffer);
        Shader.SetGlobalVectorArray(_WINDOW_NORMALS_ID, _windowFacingBuffer);
        Shader.SetGlobalVectorArray(_PATCHES_ID, _sunPoolBuffer);
        Shader.SetGlobalVectorArray(_LAMPS_ID, _lampBuffer);
        Shader.SetGlobalVectorArray(_LAMP_COLORS_ID, _lampColorBuffer);
        Shader.SetGlobalFloat(_WINDOW_COUNT_ID, windowCount);
        Shader.SetGlobalFloat(_PATCH_COUNT_ID, poolCount);
        Shader.SetGlobalFloat(_LAMP_COUNT_ID, lampCount);

        Shader.SetGlobalVector(_POOL_ID, _poolCenter);
        Shader.SetGlobalVector(_POOL_SHAPE_ID, _poolShape);
        Shader.SetGlobalFloat(_BAND_ID, _band);
        Shader.SetGlobalFloat(_SHADOW_COOL_ID, _shadowCool);
        Shader.SetGlobalFloat(_UNIT_ID, _roomUnit);
        Shader.SetGlobalFloat(_ACTIVE_ID, 1f);

        // 위에서 보는 카메라만 그리는 동안 켠다(CScreenFinish).
        Shader.SetGlobalVector(_CUT_ID, Vector4.zero);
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
        _sunCapture = capture;
        _sunBounds = bounds;
        _sunCaptureReady = true;
        _nextMoverRefresh = 0f;
    }

    private void RenderMoverDepth()
    {
        Material material = _sunCaptureReady ? GetSunDepthMaterial() : null;

        if (material == null)
        {
            Shader.SetGlobalFloat(_MOVER_READY_ID, 0f);

            return;
        }

        if (Time.realtimeSinceStartup >= _nextMoverRefresh)
        {
            CollectMovers();
            _nextMoverRefresh = Time.realtimeSinceStartup + _MOVER_REFRESH_SECONDS;
        }

        _moverDepth = EnsureDepthTarget(_moverDepth, "Room Mover Depth");
        _moverCommands ??= new CommandBuffer { name = "Room Mover Depth" };
        _moverCommands.Clear();
        _moverCommands.SetRenderTarget(_moverDepth);
        _moverCommands.ClearRenderTarget(true, true, Color.white);
        _moverCommands.SetGlobalMatrix(_SUN_CAPTURE_ID, _sunCapture);

        foreach (Renderer mover in _movers)
        {
            if (mover == null || !CastsSunShadow(mover)) continue;

            int submeshCount = GetSubmeshCount(mover);

            for (int submesh = 0; submesh < submeshCount; submesh++)
            {
                _moverCommands.DrawRenderer(mover, material, submesh, 0);
            }
        }

        Graphics.ExecuteCommandBuffer(_moverCommands);
        Shader.SetGlobalTexture(_MOVER_DEPTH_ID, _moverDepth);
        Shader.SetGlobalFloat(_MOVER_READY_ID, 1f);
    }

    private void CollectMovers()
    {
        _movers.Clear();
        Renderer[] all = FindObjectsByType<Renderer>(FindObjectsSortMode.None);

        foreach (Renderer candidate in all)
        {
            bool mesh = candidate is MeshRenderer || candidate is SkinnedMeshRenderer;

            if (!mesh || candidate.transform.IsChildOf(transform) || !CastsSunShadow(candidate)) continue;

            if (System.Array.IndexOf(_extraSunBlockers, candidate) >= 0) continue;

            if (candidate.bounds.Intersects(_sunBounds)) _movers.Add(candidate);
        }
    }

    // 그림자를 드리우는 방 물체만 넣는다(창 유리·물처럼 그림자를 끈 것은 햇빛을 통과시킴).
    private void CollectSunBlockers()
    {
        _sunBlockers.Clear();
        GetComponentsInChildren(false, _childRenderers);

        foreach (MeshRenderer child in _childRenderers)
        {
            if (CastsSunShadow(child)) _sunBlockers.Add(child);
        }

        foreach (Renderer extra in _extraSunBlockers)
        {
            if (extra != null && CastsSunShadow(extra)) _sunBlockers.Add(extra);
        }
    }

    private static bool CastsSunShadow(Renderer renderer)
    {
        return renderer.enabled && renderer.gameObject.activeInHierarchy
            && renderer.shadowCastingMode != ShadowCastingMode.Off && GetSubmeshCount(renderer) > 0;
    }

    private static int GetSubmeshCount(Renderer renderer)
    {
        if (renderer is SkinnedMeshRenderer skinned)
        {
            return skinned.sharedMesh != null ? skinned.sharedMesh.subMeshCount : 0;
        }

        if (renderer.TryGetComponent(out MeshFilter filter) && filter.sharedMesh != null)
        {
            return filter.sharedMesh.subMeshCount;
        }

        return 0;
    }

    // 월드 → 해 쪽에서 본 상자: xy = 그림자 지도 uv, z = 해에서 멀어지는 깊이(0~1).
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
        _sunDepth = EnsureDepthTarget(_sunDepth, "Room Sun Depth");
    }

    private static RenderTexture EnsureDepthTarget(RenderTexture target, string targetName)
    {
        if (target != null) return target;

        RenderTextureFormat format = SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.RFloat)
            ? RenderTextureFormat.RFloat
            : RenderTextureFormat.RHalf;
        target = new RenderTexture(_SUN_DEPTH_SIZE, _SUN_DEPTH_SIZE, 24, format, RenderTextureReadWrite.Linear)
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

        return _sunDepthMaterial;
    }

    private static void ReleaseObject(Object target)
    {
        if (Application.isPlaying) Destroy(target);
        else DestroyImmediate(target);
    }
}
