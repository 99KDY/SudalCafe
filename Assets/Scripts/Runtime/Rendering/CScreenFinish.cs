using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

[ExecuteAlways]
[RequireComponent(typeof(Camera))]
public class CScreenFinish : MonoBehaviour
{
    private struct SInkDraw
    {
        public Renderer Renderer;
        public int Submesh;
        public float InkClass;
        public int Cull;
    }

    private const int _CONTACT_SHADE_PASS = 0;
    private const int _BLUR_PASS = 1;
    private const int _SHAFT_PASS = 2;
    private const int _GLOW_PICK_PASS = 3;
    private const int _GLOW_DOWN_PASS = 4;
    private const int _GLOW_UP_PASS = 5;
    private const int _FINAL_PASS = 6;
    private const int _GLOW_LEVELS = 6;
    private const int _UI_LAYER = 5;
    private const float _OTTER_INK_CLASS = 2f;
    private const float _RENDERER_REFRESH_INTERVAL = 0.5f;

    private static readonly int _INK_NORMALS_ID = Shader.PropertyToID("_InkNormals");
    private static readonly int _INK_DEPTH_ID = Shader.PropertyToID("_InkDepth");
    private static readonly int _INK_PROJ_INV_ID = Shader.PropertyToID("_InkProjInv");
    private static readonly int _INK_CAM_TO_WORLD_ID = Shader.PropertyToID("_InkCamToWorld");
    private static readonly int _INK_CAM_POS_ID = Shader.PropertyToID("_InkCamPos");
    private static readonly int _INK_RES_ID = Shader.PropertyToID("_InkRes");
    private static readonly int _INK_ORTHO_ID = Shader.PropertyToID("_InkOrtho");
    private static readonly int _INK_CLASS_DRAW_ID = Shader.PropertyToID("_InkClassDraw");
    private static readonly int _PROJ_SCALE_ID = Shader.PropertyToID("_ProjScale");
    private static readonly int _AO_OTTER_ID = Shader.PropertyToID("_AOOtter");
    private static readonly int _BLUR_DIRECTION_ID = Shader.PropertyToID("_BlurDirection");
    private static readonly int _ROOM_MIN_ID = Shader.PropertyToID("_RoomMin");
    private static readonly int _ROOM_MAX_ID = Shader.PropertyToID("_RoomMax");
    private static readonly int _HAZE_ID = Shader.PropertyToID("_Haze");
    private static readonly int _SHAFT_DENSITY_ID = Shader.PropertyToID("_ShaftDensity");
    private static readonly int _SHAFT_FORWARD_ID = Shader.PropertyToID("_ShaftForward");
    private static readonly int _SHAFT_BIAS_ID = Shader.PropertyToID("_ShaftBias");
    private static readonly int _THRESHOLD_ID = Shader.PropertyToID("_Threshold");
    private static readonly int _BASE_TEX_ID = Shader.PropertyToID("_BaseTex");
    private static readonly int _SHADE_TEX_ID = Shader.PropertyToID("_ShadeTex");
    private static readonly int _FOG_TEX_ID = Shader.PropertyToID("_FogTex");
    private static readonly int _GLOW_TEX_ID = Shader.PropertyToID("_GlowTex");
    private static readonly int _LINE_WIDTH_ID = Shader.PropertyToID("_LineWidth");
    private static readonly int _LINES_ID = Shader.PropertyToID("_Lines");
    private static readonly int _AO_STRENGTH_ID = Shader.PropertyToID("_AOStrength");
    private static readonly int _EXPOSURE_ID = Shader.PropertyToID("_Exposure");
    private static readonly int _GLOW_ID = Shader.PropertyToID("_Glow");
    private static readonly int _SATURATION_ID = Shader.PropertyToID("_Saturation");
    private static readonly int _KNEE_ID = Shader.PropertyToID("_Knee");
    private static readonly int _VIGNETTE_ID = Shader.PropertyToID("_Vignette");
    private static readonly int _OTTER_CLEAN_ID = Shader.PropertyToID("_OtterClean");
    private static readonly int _OTTER_TINT_ID = Shader.PropertyToID("_OtterTint");
    private static readonly int _LINE_TONE_ID = Shader.PropertyToID("_LineTone");
    private static readonly int _SHADOW_TINT_ID = Shader.PropertyToID("_ShadowTint");
    private static readonly int _LIFT_TINT_ID = Shader.PropertyToID("_LiftTint");
    private static readonly int _GAIN_TINT_ID = Shader.PropertyToID("_GainTint");
    private static readonly int _AO_TINT_ID = Shader.PropertyToID("_AOTint");
    private static readonly int _BACKDROP_ID = Shader.PropertyToID("_Backdrop");
    private static readonly int _MESH_INK_OFF_ID = Shader.PropertyToID("_HeyseongDepthInkActive");
    private static readonly int _ROOM_CUT_ID = Shader.PropertyToID("_RoomCut");
    private static readonly int _ROOM_UNIT_ID = Shader.PropertyToID("_RoomUnit");
    private static readonly int _MATERIAL_CULL_ID = Shader.PropertyToID("_Cull");
    private static readonly int _MATERIAL_INK_CLASS_ID = Shader.PropertyToID("_InkClass");

    [SerializeField] private Shader _finishShader;
    [SerializeField] private Shader _normalsShader;
    [Tooltip("실내 공간 크기와 빛 좌표 배율을 가진 방")]
    [SerializeField] private CRoomLighting _room;
    [Tooltip("수달 몸은 외곽선을 따로 다루고 접촉 그늘 세기도 따로 정함")]
    [SerializeField] private Transform _otterRoot;
    [Tooltip("화면 외곽선 처리에서 제외할 셰이더")]
    [SerializeField] private Shader[] _skipShaders = new Shader[0];

    [Header("탑뷰")]
    [Tooltip("작업대를 위에서 내려다볼 때 천장과 들보를 지움")]
    [SerializeField] private bool _cutAboveHeight;
    [Tooltip("이 높이(월드) 위는 그리지 않음")]
    [SerializeField] private float _cutHeight = 2.135f;

    [Header("외곽선")]
    [Tooltip("선 굵기(픽셀)")]
    [SerializeField, Min(0f)] private float _lineWidth = 1.1019f;
    [SerializeField, Range(0f, 2f)] private float _lineStrength = 1f;
    [SerializeField, ColorUsage(false, true)] private Color _lineTone = new Color(0.0104f, 0.0042f, 0.005f);

    [Header("접촉 그늘")]
    [SerializeField, Range(0f, 1f)] private float _contactShade = 1f;
    [Tooltip("수달 몸에 화면 접촉 그늘을 얼마나 얹을지(수달 셰이더가 제 그늘을 그림)")]
    [SerializeField, Range(0f, 1f)] private float _contactShadeOnOtter = 1f;
    [SerializeField, ColorUsage(false, true)] private Color _contactShadeTint = new Color(0.0526f, 0.0275f, 0.0435f);

    [Header("햇빛 줄기 · 실내 공기")]
    [Tooltip("빛 좌표 1 단위를 지날 때 더해지는 실내 공기 색")]
    [SerializeField, ColorUsage(false, true)] private Color _haze = new Color(0.0033f, 0.0024f, 0.0018f);
    [Tooltip("햇빛 줄기 강도")]
    [SerializeField, Min(0f)] private float _shaftDensity = 0.005f;
    [Tooltip("해를 마주 볼 때 줄기가 밝아지는 정도")]
    [SerializeField, Range(0f, 0.95f)] private float _shaftForward = 0.3f;
    [Tooltip("햇빛 그림자 지도 깊이 비교 여유(0~1 깊이 단위)")]
    [SerializeField, Min(0f)] private float _shaftBias = 0.0006f;

    [Header("번짐")]
    [Tooltip("이 밝기를 넘는 부분만 번짐")]
    [SerializeField, Min(0f)] private float _glowThreshold = 1.15f;
    [SerializeField, Min(0f)] private float _glow = 0.22f;

    [Header("색")]
    [SerializeField, Min(0f)] private float _exposure = 1.13f;
    [SerializeField, Min(0f)] private float _saturation = 1.12f;
    [Tooltip("이 밝기부터 부드럽게 눌러 하얗게 날아가지 않게 함")]
    [SerializeField, Range(0.1f, 0.99f)] private float _knee = 0.72f;
    [SerializeField, Range(0f, 1f)] private float _vignette = 0.1f;
    [Tooltip("어두운 부분에 곱하는 색")]
    [SerializeField, ColorUsage(false, true)] private Color _shadowTint = new Color(0.3472f, 0.2789f, 0.5154f);
    [Tooltip("어두울수록 더해지는 색")]
    [SerializeField, ColorUsage(false, true)] private Color _liftTint = new Color(0.0002f, 0.0001f, 0.0004f);
    [Tooltip("전체에 곱하는 색")]
    [SerializeField, ColorUsage(false, true)] private Color _gainTint = new Color(1f, 0.9028f, 0.7637f);
    [Tooltip("수달 몸에서 색 보정을 덜어내는 정도")]
    [SerializeField, Range(0f, 1f)] private float _otterClean;
    [SerializeField, ColorUsage(false, true)] private Color _otterTint = Color.white;
    [Tooltip("아무것도 그려지지 않은 배경 색")]
    [SerializeField, ColorUsage(false, true)] private Color _backdrop = new Color(0.3003f, 0.24f, 0.1668f);

    private readonly List<SInkDraw> _inkDraws = new List<SInkDraw>();
    private readonly Material[] _normalMaterials = new Material[3];
    private readonly RenderTexture[] _glowDown = new RenderTexture[_GLOW_LEVELS];
    private readonly List<Material> _sharedMaterials = new List<Material>();
    private Camera _camera;
    private Material _finish;
    private CommandBuffer _inkCommands;
    private float _nextRendererRefresh;

    private void OnEnable()
    {
        _camera = GetComponent<Camera>();
        _inkCommands = new CommandBuffer { name = "Ink Normals" };
        _nextRendererRefresh = 0f;
    }

    private void OnDisable()
    {
        Shader.SetGlobalVector(_ROOM_CUT_ID, Vector4.zero);
            Shader.SetGlobalFloat(_MESH_INK_OFF_ID, 0f);

        if (_inkCommands != null)
        {
            _inkCommands.Release();
            _inkCommands = null;
        }

        if (_finish != null) ReleaseObject(_finish);

        for (int i = 0; i < _normalMaterials.Length; i++)
        {
            if (_normalMaterials[i] != null) ReleaseObject(_normalMaterials[i]);
        }

        _inkDraws.Clear();
    }

    private void OnPreCull()
    {
        Vector4 cut = _cutAboveHeight ? new Vector4(1f, _cutHeight, 0f, 0f) : Vector4.zero;
        Shader.SetGlobalVector(_ROOM_CUT_ID, cut);

        // 작업대 기계 셰이더는 이 값이 켜지면 자기 메시 외곽선을 접는다. 화면 외곽선과 겹치지 않게 한다.
        Shader.SetGlobalFloat(_MESH_INK_OFF_ID, 1f);
    }

    /// <summary>씬에 새로 생기거나 재질이 바뀐 물체를 외곽선·접촉 그늘 대상에 다시 모은다.</summary>
    private void RefreshRenderers()
    {
        _inkDraws.Clear();
        AddInkDraws(FindObjectsOfType<MeshRenderer>(true));
        AddInkDraws(FindObjectsOfType<SkinnedMeshRenderer>(true));
        _nextRendererRefresh = Time.realtimeSinceStartup + _RENDERER_REFRESH_INTERVAL;
    }

    private void OnRenderImage(RenderTexture source, RenderTexture destination)
    {
        if (!EnsureMaterials())
        {
            Graphics.Blit(source, destination);
            Shader.SetGlobalVector(_ROOM_CUT_ID, Vector4.zero);
            Shader.SetGlobalFloat(_MESH_INK_OFF_ID, 0f);

            return;
        }

        // 런타임에 생기는 컵 복사본·기계도 외곽선을 받게 주기적으로 다시 모은다.
        if (Time.realtimeSinceStartup >= _nextRendererRefresh) RefreshRenderers();

        int width = source.width;
        int height = source.height;
        int halfWidth = Mathf.Max(1, width / 2);
        int halfHeight = Mathf.Max(1, height / 2);

        RenderTexture inkColor = RenderTexture.GetTemporary(width, height, 0, RenderTextureFormat.ARGBHalf);
        RenderTexture inkDepth = RenderTexture.GetTemporary(width, height, 24, RenderTextureFormat.Depth);
        inkColor.filterMode = FilterMode.Point;
        inkDepth.filterMode = FilterMode.Point;
        DrawInk(inkColor, inkDepth);
        SetFrameValues(width, height, inkColor, inkDepth);

        // 카메라 원본을 한 번 옮겨 두면 이후 모든 패스가 같은 방향의 uv 를 쓴다.
        RenderTexture scene = RenderTexture.GetTemporary(width, height, 0, RenderTextureFormat.ARGBHalf);
        Graphics.Blit(source, scene);

        RenderTexture shade = RenderContactShade(inkColor, halfWidth, halfHeight);
        RenderTexture fog = RenderTexture.GetTemporary(halfWidth, halfHeight, 0, RenderTextureFormat.ARGBHalf);
        fog.filterMode = FilterMode.Bilinear;
        Graphics.Blit(inkColor, fog, _finish, _SHAFT_PASS);
        RenderTexture glow = RenderGlow(scene, halfWidth, halfHeight);

        _finish.SetTexture(_SHADE_TEX_ID, shade);
        _finish.SetTexture(_FOG_TEX_ID, fog);
        _finish.SetTexture(_GLOW_TEX_ID, glow);
        Graphics.Blit(scene, destination, _finish, _FINAL_PASS);

        RenderTexture.ReleaseTemporary(glow);
        RenderTexture.ReleaseTemporary(fog);
        RenderTexture.ReleaseTemporary(shade);
        RenderTexture.ReleaseTemporary(scene);
        RenderTexture.ReleaseTemporary(inkDepth);
        RenderTexture.ReleaseTemporary(inkColor);
        Shader.SetGlobalVector(_ROOM_CUT_ID, Vector4.zero);
            Shader.SetGlobalFloat(_MESH_INK_OFF_ID, 0f);
    }

    private void DrawInk(RenderTexture inkColor, RenderTexture inkDepth)
    {
        _inkCommands.Clear();
        _inkCommands.SetRenderTarget(inkColor, inkDepth);
        _inkCommands.ClearRenderTarget(true, true, Color.clear);
        _inkCommands.SetViewProjectionMatrices(_camera.worldToCameraMatrix, _camera.projectionMatrix);
        int cullingMask = _camera.cullingMask;

        foreach (SInkDraw draw in _inkDraws)
        {
            Renderer target = draw.Renderer;

            if (target == null || !target.enabled || !target.gameObject.activeInHierarchy) continue;

            if ((cullingMask & (1 << target.gameObject.layer)) == 0) continue;

            _inkCommands.SetGlobalFloat(_INK_CLASS_DRAW_ID, draw.InkClass);
            _inkCommands.DrawRenderer(target, _normalMaterials[draw.Cull], draw.Submesh, 0);
        }

        Graphics.ExecuteCommandBuffer(_inkCommands);
    }

    private void SetFrameValues(int width, int height, RenderTexture inkColor, RenderTexture inkDepth)
    {
        Matrix4x4 projection = _camera.projectionMatrix;
        bool orthographic = _camera.orthographic;
        float roomUnit = Shader.GetGlobalFloat(_ROOM_UNIT_ID);

        if (roomUnit <= 0f) roomUnit = 1f;

        // 접촉 그늘 반경을 화면 높이 비율로 바꾸는 값. 직교 카메라는 거리와 무관하다.
        float projScale = orthographic ? 0.5f * projection.m11 / roomUnit : 0.5f * projection.m11;

        // 잉크 버퍼는 uv 가 화면과 같은 방향으로 읽히므로 y 를 뒤집지 않은 GPU 투영의 역행렬을 쓴다.
        Matrix4x4 gpuProjection = GL.GetGPUProjectionMatrix(projection, false);

        _finish.SetTexture(_INK_NORMALS_ID, inkColor);
        _finish.SetTexture(_INK_DEPTH_ID, inkDepth);
        _finish.SetMatrix(_INK_PROJ_INV_ID, gpuProjection.inverse);
        _finish.SetMatrix(_INK_CAM_TO_WORLD_ID, _camera.cameraToWorldMatrix);
        _finish.SetVector(_INK_CAM_POS_ID, _camera.transform.position);
        _finish.SetVector(_INK_RES_ID, new Vector4(width, height, 1f / width, 1f / height));
        _finish.SetFloat(_INK_ORTHO_ID, orthographic ? 1f : 0f);
        _finish.SetFloat(_PROJ_SCALE_ID, projScale);
        _finish.SetFloat(_AO_OTTER_ID, _contactShadeOnOtter);

        Bounds interior = _room != null ? _room.Interior : new Bounds();
        _finish.SetVector(_ROOM_MIN_ID, interior.min);
        _finish.SetVector(_ROOM_MAX_ID, interior.max);
        _finish.SetVector(_HAZE_ID, (Vector4)_haze);
        _finish.SetFloat(_SHAFT_DENSITY_ID, _shaftDensity);
        _finish.SetFloat(_SHAFT_FORWARD_ID, _shaftForward);
        _finish.SetFloat(_SHAFT_BIAS_ID, _shaftBias);
        _finish.SetFloat(_THRESHOLD_ID, _glowThreshold);

        _finish.SetFloat(_LINE_WIDTH_ID, _lineWidth);
        _finish.SetFloat(_LINES_ID, _lineStrength);
        _finish.SetFloat(_AO_STRENGTH_ID, _contactShade);
        _finish.SetFloat(_EXPOSURE_ID, _exposure);
        _finish.SetFloat(_GLOW_ID, _glow);
        _finish.SetFloat(_SATURATION_ID, _saturation);
        _finish.SetFloat(_KNEE_ID, _knee);
        _finish.SetFloat(_VIGNETTE_ID, _vignette);
        _finish.SetFloat(_OTTER_CLEAN_ID, _otterClean);

        // 색 값은 선형 값 그대로 넘긴다(SetColor 는 감마 → 선형 변환을 한 번 더 함).
        _finish.SetVector(_OTTER_TINT_ID, (Vector4)_otterTint);
        _finish.SetVector(_LINE_TONE_ID, (Vector4)_lineTone);
        _finish.SetVector(_SHADOW_TINT_ID, (Vector4)_shadowTint);
        _finish.SetVector(_LIFT_TINT_ID, (Vector4)_liftTint);
        _finish.SetVector(_GAIN_TINT_ID, (Vector4)_gainTint);
        _finish.SetVector(_AO_TINT_ID, (Vector4)_contactShadeTint);
        _finish.SetVector(_BACKDROP_ID, (Vector4)_backdrop);
    }

    private RenderTexture RenderContactShade(RenderTexture inkColor, int width, int height)
    {
        RenderTexture shade = RenderTexture.GetTemporary(width, height, 0, RenderTextureFormat.RHalf);
        RenderTexture blur = RenderTexture.GetTemporary(width, height, 0, RenderTextureFormat.RHalf);
        shade.filterMode = FilterMode.Bilinear;
        blur.filterMode = FilterMode.Bilinear;
        Graphics.Blit(inkColor, shade, _finish, _CONTACT_SHADE_PASS);

        _finish.SetVector(_BLUR_DIRECTION_ID, new Vector4(1f / width, 0f, 0f, 0f));
        Graphics.Blit(shade, blur, _finish, _BLUR_PASS);
        _finish.SetVector(_BLUR_DIRECTION_ID, new Vector4(0f, 1f / height, 0f, 0f));
        Graphics.Blit(blur, shade, _finish, _BLUR_PASS);
        RenderTexture.ReleaseTemporary(blur);

        return shade;
    }

    // 밝은 부분을 반 해상도에서 뽑아 여섯 단계로 줄였다가, 한 단계씩 키우며 더한다.
    private RenderTexture RenderGlow(RenderTexture scene, int width, int height)
    {
        for (int i = 0; i < _GLOW_LEVELS; i++)
        {
            _glowDown[i] = RenderTexture.GetTemporary(width, height, 0, RenderTextureFormat.ARGBHalf);
            _glowDown[i].filterMode = FilterMode.Bilinear;
            Graphics.Blit(i == 0 ? scene : _glowDown[i - 1], _glowDown[i], _finish,
                i == 0 ? _GLOW_PICK_PASS : _GLOW_DOWN_PASS);
            width = Mathf.Max(1, width / 2);
            height = Mathf.Max(1, height / 2);
        }

        RenderTexture current = _glowDown[_GLOW_LEVELS - 1];

        for (int i = _GLOW_LEVELS - 2; i >= 0; i--)
        {
            RenderTexture finer = _glowDown[i];
            RenderTexture up = RenderTexture.GetTemporary(finer.width, finer.height, 0, RenderTextureFormat.ARGBHalf);
            up.filterMode = FilterMode.Bilinear;
            _finish.SetTexture(_BASE_TEX_ID, finer);
            Graphics.Blit(current, up, _finish, _GLOW_UP_PASS);
            RenderTexture.ReleaseTemporary(current);
            current = up;
        }

        for (int i = 0; i < _GLOW_LEVELS - 1; i++)
        {
            RenderTexture.ReleaseTemporary(_glowDown[i]);
            _glowDown[i] = null;
        }

        _glowDown[_GLOW_LEVELS - 1] = null;

        return current;
    }

    private void AddInkDraws(Renderer[] renderers)
    {
        foreach (Renderer target in renderers)
        {
            if (target.gameObject.layer == _UI_LAYER || target.shadowCastingMode == ShadowCastingMode.ShadowsOnly)
            {
                continue;
            }

            bool otter = _otterRoot != null && target.transform.IsChildOf(_otterRoot);
            int submeshCount = GetSubmeshCount(target);
            target.GetSharedMaterials(_sharedMaterials);

            for (int submesh = 0; submesh < submeshCount; submesh++)
            {
                Material material = _sharedMaterials.Count > 0
                    ? _sharedMaterials[Mathf.Min(submesh, _sharedMaterials.Count - 1)]
                    : null;

                // 비치는 재질은 깊이를 남기지 않고, 외곽선 끈 재질(-1)도 뺀다.
                if (material == null || material.renderQueue >= (int)RenderQueue.GeometryLast) continue;

                if (System.Array.IndexOf(_skipShaders, material.shader) >= 0) continue;

                float inkClass = material.HasProperty(_MATERIAL_INK_CLASS_ID)
                    ? material.GetFloat(_MATERIAL_INK_CLASS_ID)
                    : 1f;

                if (inkClass < 0f) continue;

                int cull = material.HasProperty(_MATERIAL_CULL_ID)
                    ? Mathf.Clamp(Mathf.RoundToInt(material.GetFloat(_MATERIAL_CULL_ID)), 0, 2)
                    : (int)CullMode.Back;

                _inkDraws.Add(new SInkDraw
                {
                    Renderer = target,
                    Submesh = submesh,
                    InkClass = otter ? _OTTER_INK_CLASS : inkClass,
                    Cull = cull
                });
            }
        }
    }

    private static int GetSubmeshCount(Renderer target)
    {
        if (target is SkinnedMeshRenderer skinned)
        {
            return skinned.sharedMesh != null ? skinned.sharedMesh.subMeshCount : 0;
        }

        if (target.TryGetComponent(out MeshFilter filter) && filter.sharedMesh != null)
        {
            return filter.sharedMesh.subMeshCount;
        }

        return 0;
    }

    private bool EnsureMaterials()
    {
        if (_finish != null && _normalMaterials[0] != null) return true;

        Shader finishShader = _finishShader != null
            ? _finishShader
            : Shader.Find("Hidden/SudalCafe/RoastHouse/Screen Finish");
        Shader normalsShader = _normalsShader != null
            ? _normalsShader
            : Shader.Find("Hidden/SudalCafe/RoastHouse/Screen Normals");

        if (finishShader == null || normalsShader == null || _inkCommands == null) return false;

        _finish = new Material(finishShader) { hideFlags = HideFlags.HideAndDontSave };

        for (int i = 0; i < _normalMaterials.Length; i++)
        {
            _normalMaterials[i] = new Material(normalsShader) { hideFlags = HideFlags.HideAndDontSave };
            _normalMaterials[i].SetFloat(_MATERIAL_CULL_ID, i);
        }

        return true;
    }

    private static void ReleaseObject(Object target)
    {
        if (Application.isPlaying) Destroy(target);
        else DestroyImmediate(target);
    }
}
