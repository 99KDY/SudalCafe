using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

[ExecuteAlways]
[DefaultExecutionOrder(200)]
public class COtterFurLighting : MonoBehaviour
{
#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
    private const int _DEPTH_SIZE = 1024;
#else
    private const int _DEPTH_SIZE = 2048;
#endif

    private static readonly int _KEY_LIGHT_ID = Shader.PropertyToID("_KeyLight");
    private static readonly int _CAPTURE_ID = Shader.PropertyToID("_OtterKeyCapture");
    private static readonly int _DEPTH_ID = Shader.PropertyToID("_OtterKeyDepth");
    private static readonly int _MATRIX_ID = Shader.PropertyToID("_OtterKeyMatrix");
    private static readonly int _PARAMS_ID = Shader.PropertyToID("_OtterKeyParams");
    private static readonly int _VIEW_DEPTH_ID = Shader.PropertyToID("_OtterViewDepth");
    private static readonly int _VIEW_READY_ID = Shader.PropertyToID("_OtterViewReady");

    [SerializeField] private Shader _depthShader;
    [SerializeField, Min(0f)] private float _padding = 0.1f;
    [SerializeField, Min(0f)] private float _depthBias = 0.006f;

    private readonly List<SkinnedMeshRenderer> _children = new List<SkinnedMeshRenderer>();
    private readonly List<SkinnedMeshRenderer> _casters = new List<SkinnedMeshRenderer>();
    private readonly List<Mesh> _meshes = new List<Mesh>();
    private RenderTexture _depth;
    private Material _depthMaterial;
    private CommandBuffer _commands;
    private readonly HashSet<Camera> _viewCameras = new HashSet<Camera>();
    private CommandBuffer _viewCommands;

    private void OnEnable()
    {
        Camera.onPreCull += AttachViewDepth;
        RenderKeyDepth();
    }

    private void LateUpdate()
    {
        if (CFeverIntro.IsViewCovered(gameObject)) return;
#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
        if (CScreenFinish.HasMenuBackground(gameObject)) return;
#endif

        RenderKeyDepth();
    }

    private void OnDisable()
    {
        Shader.SetGlobalVector(_PARAMS_ID, Vector4.zero);
        Shader.SetGlobalFloat(_VIEW_READY_ID, 0f);
        Camera.onPreCull -= AttachViewDepth;

        foreach (Camera target in _viewCameras)
        {
            if (target != null) target.RemoveCommandBuffer(CameraEvent.BeforeForwardOpaque, _viewCommands);
        }

        _casters.Clear();
        _meshes.Clear();
        _viewCameras.Clear();
        _viewCommands?.Release();
        _viewCommands = null;

        if (_depth != null)
        {
            _depth.Release();
            ReleaseObject(_depth);
            _depth = null;
        }

        if (_depthMaterial != null)
        {
            ReleaseObject(_depthMaterial);
            _depthMaterial = null;
        }

        _commands?.Release();
        _commands = null;
    }

    private void RenderKeyDepth()
    {
        if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) return;

        Material material = GetDepthMaterial();

        if (material == null || !CollectCasters(out Vector3 toLight, out bool changed))
        {
            _casters.Clear();
            _meshes.Clear();
            _viewCommands?.Clear();
            Shader.SetGlobalVector(_PARAMS_ID, Vector4.zero);
            Shader.SetGlobalFloat(_VIEW_READY_ID, 0f);

            return;
        }

        Bounds bounds = _casters[0].bounds;

        foreach (Renderer caster in _casters)
        {
            bounds.Encapsulate(caster.bounds);
        }

        bounds.Expand(_padding);
        Matrix4x4 capture = BuildKeyMatrix(bounds, -toLight, out float depthRange);
        EnsureDepthTarget();

        if (changed || _commands == null) RecordDepth(material);

        Shader.SetGlobalMatrix(_CAPTURE_ID, capture);
        Graphics.ExecuteCommandBuffer(_commands);
        Shader.SetGlobalTexture(_DEPTH_ID, _depth);
        Shader.SetGlobalMatrix(_MATRIX_ID, capture);
        Shader.SetGlobalVector(_PARAMS_ID, new Vector4(1f, _depthBias / depthRange, 1f / _DEPTH_SIZE, 0f));
    }

    private void RecordDepth(Material material)
    {
        _commands ??= new CommandBuffer { name = "Otter Key Depth" };
        _commands.Clear();
        _commands.SetRenderTarget(_depth);
        _commands.ClearRenderTarget(true, false, Color.clear);

        _viewCommands ??= new CommandBuffer { name = "Otter View Depth" };
        _viewCommands.Clear();
        _viewCommands.GetTemporaryRT(_VIEW_DEPTH_ID, -1, -1, 24, FilterMode.Point, RenderTextureFormat.Depth);
        _viewCommands.SetRenderTarget(_VIEW_DEPTH_ID);
        _viewCommands.ClearRenderTarget(true, false, Color.clear);

        for (int i = 0; i < _casters.Count; i++)
        {
            SkinnedMeshRenderer caster = _casters[i];
            int count = _meshes[i].subMeshCount;

            for (int submesh = 0; submesh < count; submesh++)
            {
                _commands.DrawRenderer(caster, material, submesh, 0);
                _viewCommands.DrawRenderer(caster, material, submesh, 1);
            }
        }

        _viewCommands.SetRenderTarget(BuiltinRenderTextureType.CameraTarget);
        Shader.SetGlobalFloat(_VIEW_READY_ID, 1f);
    }

    private bool CanSkipViewDepth(Camera target)
    {
#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
        if (CScreenFinish.HasMenuBackground(target.gameObject)) return true;
#endif
        if (!target.orthographic || _casters.Count == 0 || _casters[0] == null) return false;

        return target.TryGetComponent(out CScreenFinish finish) && finish.TryShareOtterDepth(_casters[0].transform);
    }

    private void AttachViewDepth(Camera target)
    {
        if (_viewCommands == null) return;

        if (target.cameraType != CameraType.Game && target.cameraType != CameraType.SceneView) return;

        if (CanSkipViewDepth(target))
        {
            if (_viewCameras.Remove(target)) target.RemoveCommandBuffer(CameraEvent.BeforeForwardOpaque, _viewCommands);

            return;
        }

        if (_viewCameras.Contains(target)) return;

        target.AddCommandBuffer(CameraEvent.BeforeForwardOpaque, _viewCommands);
        _viewCameras.Add(target);
    }

    private bool CollectCasters(out Vector3 toLight, out bool changed)
    {
        toLight = Vector3.up;
        changed = false;
        GetComponentsInChildren(false, _children);
        int count = 0;

        foreach (SkinnedMeshRenderer child in _children)
        {
            Material shared = child.sharedMaterial;
            Mesh mesh = child.sharedMesh;

            if (shared == null || mesh == null || !shared.HasProperty(_KEY_LIGHT_ID)) continue;

            if (count == 0) toLight = ((Vector3)shared.GetVector(_KEY_LIGHT_ID)).normalized;

            if (count == _casters.Count)
            {
                _casters.Add(child);
                _meshes.Add(mesh);
                changed = true;
            }

            else if (_casters[count] != child || _meshes[count] != mesh)
            {
                _casters[count] = child;
                _meshes[count] = mesh;
                changed = true;
            }

            count++;
        }

        if (count < _casters.Count)
        {
            _casters.RemoveRange(count, _casters.Count - count);
            _meshes.RemoveRange(count, _meshes.Count - count);
            changed = true;
        }

        return count > 0 && toLight.sqrMagnitude > 0f;
    }

    private static Matrix4x4 BuildKeyMatrix(Bounds bounds, Vector3 lightForward, out float depthRange)
    {
        Vector3 up = Mathf.Abs(lightForward.y) > 0.99f ? Vector3.forward : Vector3.up;
        Matrix4x4 toLight = Matrix4x4.Rotate(Quaternion.Inverse(Quaternion.LookRotation(lightForward, up)));
        Vector3 min = Vector3.positiveInfinity;
        Vector3 max = Vector3.negativeInfinity;

        for (int i = 0; i < 8; i++)
        {
            Vector3 corner = bounds.center + Vector3.Scale(bounds.extents,
                new Vector3((i & 1) == 0 ? -1f : 1f, (i & 2) == 0 ? -1f : 1f, (i & 4) == 0 ? -1f : 1f));
            Vector3 local = toLight.MultiplyPoint3x4(corner);
            min = Vector3.Min(min, local);
            max = Vector3.Max(max, local);
        }

        Vector3 size = Vector3.Max(max - min, Vector3.one * 0.001f);
        Vector3 scale = new Vector3(1f / size.x, 1f / size.y, 1f / size.z);
        depthRange = size.z;

        return Matrix4x4.TRS(Vector3.Scale(-min, scale), Quaternion.identity, scale) * toLight;
    }

    private void EnsureDepthTarget()
    {
        if (_depth != null) return;

        _depth = new RenderTexture(_DEPTH_SIZE, _DEPTH_SIZE, 24, RenderTextureFormat.Depth)
        {
            name = "Otter Key Depth",
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Clamp,
            hideFlags = HideFlags.HideAndDontSave
        };
        _depth.Create();
    }

    private Material GetDepthMaterial()
    {
        if (_depthMaterial != null) return _depthMaterial;

        Shader shader = _depthShader != null ? _depthShader : Shader.Find("Hidden/SudalCafe/Otter Key Depth");

        if (shader == null) return null;

        _depthMaterial = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };

        return _depthMaterial;
    }

    private static void ReleaseObject(Object target)
    {
        if (Application.isPlaying) Destroy(target);

        else DestroyImmediate(target);
    }
}
