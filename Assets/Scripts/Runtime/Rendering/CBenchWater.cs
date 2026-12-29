using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

[ExecuteAlways]
public class CBenchWater : MonoBehaviour
{
    private const int _WAVE_COUNT = 24;
    private const int _WAVE_SEED = 5;
    private const float _WAVE_HEIGHT_PER_LENGTH = 0.0045f;
    private const float _WAVE_PHASE_STEP = 1.7f;
    private const float _GRAVITY = 9.8f;
    private const int _GRID_STRIP_WIDTH = 4;
    private const float _CAUSTIC_SHIFT = 1.6f;
    private const int _MOBILE_CAUSTIC_RESOLUTION = 512;
    private const int _MOBILE_CAUSTIC_GRID = 192;

    private static readonly int _WAVES_ID = Shader.PropertyToID("_Waves");
    private static readonly int _WAVE_AMP_ID = Shader.PropertyToID("_WaveAmp");
    private static readonly int _WATER_TIME_ID = Shader.PropertyToID("_WaterTime");
    private static readonly int _SUN_LOCAL_ID = Shader.PropertyToID("_SunLocal");
    private static readonly int _TANK_DEPTH_ID = Shader.PropertyToID("_TankDepth");
    private static readonly int _TANK_HALF_ID = Shader.PropertyToID("_TankHalf");
    private static readonly int _CAUSTIC_DENSITY_ID = Shader.PropertyToID("_CausticDensity");
    private static readonly int _CAUSTICS_ID = Shader.PropertyToID("_Caustics");
    private static readonly int _CAUSTIC_SHIFT_ID = Shader.PropertyToID("_CausticShift");
    private static readonly int _WATER_HALF_ID = Shader.PropertyToID("_WaterHalf");
    private static readonly int _DEEP_COLOR_ID = Shader.PropertyToID("_DeepColor");
    private static readonly int _CLARITY_ID = Shader.PropertyToID("_Clarity");
    private static readonly int _FLOOR_COLOR_ID = Shader.PropertyToID("_FloorColor");
    private static readonly int _CAUSTIC_COLOR_ID = Shader.PropertyToID("_CausticColor");
    private static readonly int _BRIGHT_ID = Shader.PropertyToID("_Bright");
    private static readonly int _MURK_ID = Shader.PropertyToID("_Murk");
    private static readonly int _CAUSTIC_GAIN_ID = Shader.PropertyToID("_CausticGain");
    private static readonly int _SCATTER_ID = Shader.PropertyToID("_Scatter");
    private static readonly int _ROOM_SUN_DIR_ID = Shader.PropertyToID("_RoomSunDir");

    [SerializeField] private MeshRenderer _surface;
    [SerializeField] private MeshRenderer _sides;
    [SerializeField] private Shader _causticShader;
    [Tooltip("x = 수조 안쪽 반 너비, y = 물 깊이, z = 반 길이 (수면 가운데 기준, m)")]
    [SerializeField] private Vector3 _tankHalf = new Vector3(1.575f, 0.879f, 1.58f);

    [Header("물빛")]
    [SerializeField] private Color _scatterColor = new Color32(0x40, 0xb4, 0xdc, 0xff);
    [Tooltip("물속을 1m 통과한 빛의 색상")]
    [SerializeField] private Color _clarityColor = new Color32(0x9f, 0xe2, 0xf4, 0xff);
    [SerializeField] private Color _floorColor = new Color32(0xd8, 0xd4, 0xc4, 0xff);
    [SerializeField] private Color _causticColor = Color.white;
    [SerializeField, Min(0f)] private float _brightness = 1f;
    [SerializeField, Min(0f)] private float _murk = 1f;
    [SerializeField, Min(0f)] private float _causticStrength = 1f;
    [SerializeField, Min(0f)] private float _shaftStrength = 0.2f;

    [Header("물결")]
    [SerializeField, Min(0f)] private float _waveHeight = 1f;
    [SerializeField, Min(0f)] private float _waveSpeed = 0.45f;
    [SerializeField, Min(0.01f)] private float _longestWave = 0.534f;
    [SerializeField, Min(0.01f)] private float _shortestWave = 0.0747f;

    [Header("바닥 빛 무늬")]
    [SerializeField] private int _causticResolution = 1024;
    [Tooltip("햇빛을 굴절시키는 수면 격자 칸 수")]
    [SerializeField, Range(32, 320)] private int _causticGrid = 256;

    private readonly Vector4[] _waves = new Vector4[_WAVE_COUNT];
    private readonly float[] _frequencies = new float[_WAVE_COUNT];
    private MaterialPropertyBlock _properties;
    private Material _causticMaterial;
    private RenderTexture _caustics;
    private CommandBuffer _causticCommands;
    private Mesh _surfaceMesh;
    private Mesh _sideMesh;
    private Mesh _causticMesh;

    private readonly Plane[] _frustum = new Plane[6];
    private float _lastTime = float.NegativeInfinity;
    private Vector3 _lastSun;

    private void OnEnable()
    {
        _properties ??= new MaterialPropertyBlock();
        BuildWaves();
        BuildMeshes();
        UpdateWater();
        Camera.onPreCull += PrepareWater;
    }

    private void PrepareWater(Camera camera)
    {
        if (_surface == null || _sides == null || camera.cameraType == CameraType.Reflection) return;

        int layers = (1 << _surface.gameObject.layer) | (1 << _sides.gameObject.layer);

        if ((camera.cullingMask & layers) == 0) return;

        GeometryUtility.CalculateFrustumPlanes(camera, _frustum);

        if (!GeometryUtility.TestPlanesAABB(_frustum, _surface.bounds)
            && !GeometryUtility.TestPlanesAABB(_frustum, _sides.bounds)) return;

        UpdateWater();
    }

    private void OnDisable()
    {
        Camera.onPreCull -= PrepareWater;
        _lastTime = float.NegativeInfinity;

        if (_causticCommands != null)
        {
            _causticCommands.Release();
            _causticCommands = null;
        }

        if (_caustics != null)
        {
            _caustics.Release();
            ReleaseObject(_caustics);
            _caustics = null;
        }

        ReleaseObject(_causticMaterial);
        ReleaseObject(_surfaceMesh);
        ReleaseObject(_sideMesh);
        ReleaseObject(_causticMesh);
    }

    private void BuildWaves()
    {
        long seed = _WAVE_SEED;

        for (int i = 0; i < _WAVE_COUNT; i++)
        {
            float length = _longestWave * Mathf.Pow(_shortestWave / _longestWave, i / (float)(_WAVE_COUNT - 1));
            seed = seed * 16807 % 2147483647;
            float angle = seed / 2147483647f * Mathf.PI * 2f;
            float waveNumber = 2f * Mathf.PI / length;
            _frequencies[i] = Mathf.Sqrt(_GRAVITY * waveNumber);
            _waves[i] = new Vector4(Mathf.Cos(angle) * waveNumber, Mathf.Sin(angle) * waveNumber,
                0f, _WAVE_HEIGHT_PER_LENGTH * length);
        }
    }

    private void BuildMeshes()
    {
        if (_surface == null || _sides == null)
        {
            Debug.LogWarning("수조의 수면 또는 옆면 렌더러가 연결되지 않았습니다.", this);

            return;
        }

        _surfaceMesh = BuildSurfaceMesh();
        _sideMesh = BuildSideMesh();
        _causticMesh = BuildCausticGrid();
        AssignMesh(_surface, _surfaceMesh);
        AssignMesh(_sides, _sideMesh);
    }

    private void UpdateWater()
    {
        if (_surface == null || _sides == null) return;

        float time = Application.isPlaying ? Time.time : Time.realtimeSinceStartup;
        Vector3 toSun = Shader.GetGlobalVector(_ROOM_SUN_DIR_ID);

        if (toSun.sqrMagnitude < 1e-4f) toSun = Vector3.up;

        Vector3 sunLocal = transform.InverseTransformDirection(toSun.normalized);

        if (_lastTime == time && sunLocal == _lastSun && _caustics != null && _caustics.IsCreated()) return;

        _lastTime = time;
        _lastSun = sunLocal;

        for (int i = 0; i < _WAVE_COUNT; i++)
        {
            _waves[i].z = i * _WAVE_PHASE_STEP - time * _frequencies[i] * _waveSpeed;
        }

        RenderCaustics(sunLocal);

        float flat = new Vector2(sunLocal.x, sunLocal.z).magnitude;

        if (flat < 1e-4f) flat = 1f;

        float shift = _CAUSTIC_SHIFT / _causticResolution;
        _properties.SetVector(_CAUSTIC_SHIFT_ID, new Vector4(sunLocal.x / flat * shift, sunLocal.z / flat * shift));
        _properties.SetVectorArray(_WAVES_ID, _waves);
        _properties.SetFloat(_WAVE_AMP_ID, _waveHeight);
        _properties.SetFloat(_WATER_TIME_ID, time);
        _properties.SetVector(_WATER_HALF_ID, _tankHalf);

        _properties.SetVector(_DEEP_COLOR_ID, _scatterColor.linear);
        _properties.SetVector(_CLARITY_ID, _clarityColor.linear);
        _properties.SetVector(_FLOOR_COLOR_ID, _floorColor.linear);
        _properties.SetVector(_CAUSTIC_COLOR_ID, _causticColor.linear);
        _properties.SetFloat(_BRIGHT_ID, _brightness);
        _properties.SetFloat(_MURK_ID, _murk);
        _properties.SetFloat(_CAUSTIC_GAIN_ID, _causticStrength);
        _properties.SetFloat(_SCATTER_ID, _shaftStrength);

        if (_caustics != null) _properties.SetTexture(_CAUSTICS_ID, _caustics);

        _surface.SetPropertyBlock(_properties);
        _sides.SetPropertyBlock(_properties);
    }

    private void RenderCaustics(Vector3 sunLocal)
    {
        if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null || _causticMesh == null) return;

        if (!EnsureCausticResources()) return;

        float texelsPerUnit = _caustics.width / (2f * _tankHalf.x);
        _causticMaterial.SetVectorArray(_WAVES_ID, _waves);
        _causticMaterial.SetFloat(_WAVE_AMP_ID, _waveHeight);
        _causticMaterial.SetVector(_SUN_LOCAL_ID, sunLocal);
        _causticMaterial.SetFloat(_TANK_DEPTH_ID, _tankHalf.y);
        _causticMaterial.SetFloat(_TANK_HALF_ID, _tankHalf.x);
        _causticMaterial.SetFloat(_CAUSTIC_DENSITY_ID, texelsPerUnit * texelsPerUnit);

        _causticCommands.Clear();
        _causticCommands.SetRenderTarget(_caustics);
        _causticCommands.ClearRenderTarget(false, true, Color.black);
        _causticCommands.DrawMesh(_causticMesh, Matrix4x4.identity, _causticMaterial, 0, 0);
        Graphics.ExecuteCommandBuffer(_causticCommands);
    }

    private bool EnsureCausticResources()
    {
        if (_causticMaterial == null)
        {
            Shader shader = _causticShader != null
                ? _causticShader
                : Shader.Find("Hidden/SudalCafe/RoastHouse/Bench Caustics");

            if (shader == null) return false;

            _causticMaterial = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
        }

        if (_caustics == null)
        {
            RenderTextureFormat format = SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.RHalf)
                ? RenderTextureFormat.RHalf
                : RenderTextureFormat.ARGBHalf;
            int size = Application.isMobilePlatform
                ? Mathf.Min(_causticResolution, _MOBILE_CAUSTIC_RESOLUTION)
                : _causticResolution;
            _caustics = new RenderTexture(size, size, 0, format, RenderTextureReadWrite.Linear)
            {
                name = "Bench Caustics",
                useMipMap = true,
                autoGenerateMips = true,
                filterMode = FilterMode.Trilinear,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.HideAndDontSave
            };
            _caustics.Create();
        }

        _causticCommands ??= new CommandBuffer { name = "Bench Caustics" };

        return true;
    }

    private Mesh BuildSurfaceMesh()
    {
        Vector3 half = _tankHalf;
        Mesh mesh = new Mesh { name = "Bench Water Surface", hideFlags = HideFlags.HideAndDontSave };
        mesh.vertices = new[]
        {
            new Vector3(-half.x, 0f, -half.z),
            new Vector3(-half.x, 0f, half.z),
            new Vector3(half.x, 0f, half.z),
            new Vector3(half.x, 0f, -half.z)
        };
        mesh.normals = new[] { Vector3.up, Vector3.up, Vector3.up, Vector3.up };
        mesh.triangles = new[] { 0, 1, 2, 0, 2, 3 };
        mesh.RecalculateBounds();

        return mesh;
    }

    private Mesh BuildSideMesh()
    {
        List<Vector3> vertices = new List<Vector3>();
        List<Vector3> normals = new List<Vector3>();
        List<int> triangles = new List<int>();
        AddWall(Vector3.right, vertices, normals, triangles);
        AddWall(Vector3.left, vertices, normals, triangles);
        AddWall(Vector3.forward, vertices, normals, triangles);
        AddWall(Vector3.back, vertices, normals, triangles);

        Mesh mesh = new Mesh { name = "Bench Water Sides", hideFlags = HideFlags.HideAndDontSave };
        mesh.SetVertices(vertices);
        mesh.SetNormals(normals);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateBounds();

        return mesh;
    }

    private void AddWall(Vector3 normal, List<Vector3> vertices, List<Vector3> normals, List<int> triangles)
    {
        bool alongZ = Mathf.Abs(normal.x) > 0.5f;
        float halfAlong = alongZ ? _tankHalf.z : _tankHalf.x;
        float offset = alongZ ? _tankHalf.x : _tankHalf.z;
        Vector3 along = Vector3.Cross(Vector3.up, normal) * halfAlong;
        Vector3 center = normal * offset;
        Vector3 down = Vector3.down * _tankHalf.y;
        Vector3 a = center - along;
        Vector3 b = center + along;
        int start = vertices.Count;
        vertices.Add(a);
        vertices.Add(b);
        vertices.Add(b + down);
        vertices.Add(a + down);

        for (int i = 0; i < 4; i++)
        {
            normals.Add(normal);
        }

        bool facesOut = Vector3.Dot(Vector3.Cross(b - a, b + down - a), normal) > 0f;

        if (facesOut)
        {
            triangles.AddRange(new[] { start, start + 1, start + 2, start, start + 2, start + 3 });
        }

        else
        {
            triangles.AddRange(new[] { start, start + 2, start + 1, start, start + 3, start + 2 });
        }
    }

    private Mesh BuildCausticGrid()
    {
        int cells = Application.isMobilePlatform ? Mathf.Min(_causticGrid, _MOBILE_CAUSTIC_GRID) : _causticGrid;
        int row = cells + 1;
        Vector3[] vertices = new Vector3[row * row];
        int[] indices = new int[cells * cells * 6];
        float half = _tankHalf.x;

        for (int z = 0; z < row; z++)
        {
            for (int x = 0; x < row; x++)
            {
                vertices[z * row + x] = new Vector3(Mathf.Lerp(-half, half, x / (float)cells), 0f,
                    Mathf.Lerp(-half, half, z / (float)cells));
            }
        }

        int index = 0;

        for (int start = 0; start < cells; start += _GRID_STRIP_WIDTH)
        {
            int end = Mathf.Min(start + _GRID_STRIP_WIDTH, cells);

            for (int z = 0; z < cells; z++)
            {
                for (int x = start; x < end; x++)
                {
                    int corner = z * row + x;
                    indices[index++] = corner;
                    indices[index++] = corner + row;
                    indices[index++] = corner + row + 1;
                    indices[index++] = corner;
                    indices[index++] = corner + row + 1;
                    indices[index++] = corner + 1;
                }
            }
        }

        Mesh mesh = new Mesh
        {
            name = "Bench Caustic Grid",
            hideFlags = HideFlags.HideAndDontSave,
            indexFormat = vertices.Length > ushort.MaxValue ? IndexFormat.UInt32 : IndexFormat.UInt16
        };
        mesh.vertices = vertices;
        mesh.triangles = indices;

        mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 1000f);
        mesh.UploadMeshData(true);

        return mesh;
    }

    private static void AssignMesh(MeshRenderer target, Mesh mesh)
    {
        if (target.TryGetComponent(out MeshFilter filter)) filter.sharedMesh = mesh;

        if (target.shadowCastingMode != ShadowCastingMode.Off) target.shadowCastingMode = ShadowCastingMode.Off;

        if (target.receiveShadows) target.receiveShadows = false;
    }

    private static void ReleaseObject(Object target)
    {
        if (target == null) return;

        if (Application.isPlaying) Destroy(target);

        else DestroyImmediate(target);
    }
}
