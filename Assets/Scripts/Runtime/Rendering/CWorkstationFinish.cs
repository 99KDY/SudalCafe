using UnityEngine;
using UnityEngine.Rendering;

[ExecuteAlways]
public class CWorkstationFinish : MonoBehaviour
{
    private const float _WAVE_RATE = 0.54f;
    private const float _WAVE_PERIOD = 8f;
    private const float _INITIAL_TIME = 1.4f;

    private static readonly int EyeToWorldId = Shader.PropertyToID("_EyeToWorld");
    private static readonly int ViewHalfSizeId = Shader.PropertyToID("_ViewHalfSize");
    private static readonly int SurfaceId = Shader.PropertyToID("_Surface");
    private static readonly int HalfWaterId = Shader.PropertyToID("_HalfWater");
    private static readonly int LivePhotonsId = Shader.PropertyToID("_LivePhotons");
    private static readonly int PhotonFieldId = Shader.PropertyToID("_PhotonField");
    private static readonly int DepthInkActiveId = Shader.PropertyToID("_HeyseongDepthInkActive");
    private static readonly int CupCenterId = Shader.PropertyToID("_CupCenter");
    private static readonly int WaveClockId = Shader.PropertyToID("_WaveClock");

    [SerializeField] private Camera _viewCamera;
    [SerializeField] private Renderer _water;
    [SerializeField] private Transform _cup;
    [SerializeField] private Shader _inkShader;
    [SerializeField] private Shader _photonShader;

    private readonly Plane[] _frustumPlanes = new Plane[6];
    private CBasinPhotonField _photons;
    private Material _ink;
    private CommandBuffer _beginInk;
    private CommandBuffer _pass;
    private MaterialPropertyBlock _waterProperties;

    internal static float CurrentWaveClock
    {
        get
        {
            double time = Application.isPlaying ? Time.unscaledTimeAsDouble : Time.realtimeSinceStartupAsDouble;

            return (float)(((time + _INITIAL_TIME) * _WAVE_RATE) % _WAVE_PERIOD);
        }
    }

    private void OnEnable()
    {
        if (!_viewCamera || !_water || !_cup || !_inkShader || !_inkShader.isSupported) return;

        _ink = new Material(_inkShader) { hideFlags = HideFlags.HideAndDontSave };
        _waterProperties = new MaterialPropertyBlock();

        Material waterMaterial = _water.sharedMaterial;

        if (_photonShader && _photonShader.isSupported && waterMaterial && waterMaterial.HasProperty("_SurfaceWaves"))
        {
            _photons = new CBasinPhotonField(_photonShader, waterMaterial.GetTexture("_SurfaceWaves"));
        }

        _viewCamera.depthTextureMode |= DepthTextureMode.Depth;
        _beginInk = new CommandBuffer { name = "Begin workstation ink" };
        _beginInk.SetGlobalFloat(DepthInkActiveId, 1f);
        _viewCamera.AddCommandBuffer(CameraEvent.BeforeForwardOpaque, _beginInk);

        _pass = new CommandBuffer { name = "Workstation ink" };
        _pass.DrawProcedural(Matrix4x4.identity, _ink, 0, MeshTopology.Triangles, 3);
        _pass.SetGlobalFloat(DepthInkActiveId, 0f);
        _viewCamera.AddCommandBuffer(CameraEvent.BeforeForwardAlpha, _pass);
        Camera.onPreCull += UpdateView;
    }

    private void UpdateView(Camera camera)
    {
        if (camera != _viewCamera && (camera.cameraType != CameraType.Game || !camera.CompareTag("MainCamera"))) return;

        Bounds water = _water.bounds;
        GeometryUtility.CalculateFrustumPlanes(camera, _frustumPlanes);

        if (_water.enabled && GeometryUtility.TestPlanesAABB(_frustumPlanes, water))
        {
            Vector3 offset = _cup.position - water.center;
            Vector4 cupCenter = new Vector4(offset.x / water.size.x, offset.z / water.size.z, 1f, 0f);
            _water.GetPropertyBlock(_waterProperties);
            _waterProperties.SetVector(CupCenterId, cupCenter);
            SetWaveTime(CurrentWaveClock);
        }

        if (camera != _viewCamera) return;

        float halfHeight = camera.orthographicSize;
        _ink.SetMatrix(EyeToWorldId, camera.cameraToWorldMatrix);
        _ink.SetVector(ViewHalfSizeId, new Vector4(halfHeight * camera.aspect, halfHeight, 0f, 0f));
        _ink.SetVector(SurfaceId, new Vector4(water.center.x, water.max.y, water.center.z, 0f));
        _ink.SetVector(HalfWaterId, water.extents);
    }

    private void SetWaveTime(float clock)
    {
        _waterProperties.SetFloat(WaveClockId, clock);
        _waterProperties.SetFloat(LivePhotonsId, _photons != null ? 1f : 0f);

        if (_photons != null) _waterProperties.SetTexture(PhotonFieldId, _photons.Render(clock));
        _water.SetPropertyBlock(_waterProperties);
    }

    private void OnDisable()
    {
        Camera.onPreCull -= UpdateView;

        if (_viewCamera && _beginInk != null)
        {
            _viewCamera.RemoveCommandBuffer(CameraEvent.BeforeForwardOpaque, _beginInk);
        }

        _beginInk?.Release();
        _beginInk = null;

        if (_viewCamera && _pass != null)
        {
            _viewCamera.RemoveCommandBuffer(CameraEvent.BeforeForwardAlpha, _pass);
        }

        _pass?.Release();
        _pass = null;

        if (_water && _waterProperties != null)
        {
            _water.GetPropertyBlock(_waterProperties);
            _waterProperties.SetVector(CupCenterId, Vector4.zero);
            _waterProperties.SetFloat(LivePhotonsId, 0f);
            _water.SetPropertyBlock(_waterProperties);
        }

        _photons?.Dispose();
        _photons = null;

        if (Application.isPlaying) Destroy(_ink);
        else DestroyImmediate(_ink);
    }
}
