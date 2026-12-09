using UnityEngine;
using UnityEngine.Rendering;

[RequireComponent(typeof(Camera))]
public class CHallCamera : MonoBehaviour
{
    [SerializeField] private Transform _target;
    [SerializeField, Range(10f, 89f)] private float _pitch = 30f;
    [SerializeField, Min(0.1f)] private float _distance = 7f;
    [SerializeField, Min(0.1f)] private float _viewSize = 2.5f;
    [SerializeField] private float _focusHeight = 0.58f;
    [SerializeField] private float _deadZone = 0.32f;
    [SerializeField] private float _followRate = 7f;
    [SerializeField] private Renderer[] _occludingWalls = System.Array.Empty<Renderer>();
    [SerializeField, Range(0f, 1f)] private float _occludedWallOpacity = 0.14f;
    [SerializeField, Min(0.01f)] private float _wallFadeTime = 0.18f;
    [SerializeField, Min(0f)] private float _wallFadeMargin = 1.0f;

    private Camera _camera;
    private Vector3 _focus;
    private WallFade[] _walls;

    private void OnEnable()
    {
        _camera = GetComponent<Camera>();
        _camera.depthTextureMode |= DepthTextureMode.Depth;
        _camera.orthographic = true;
        _camera.orthographicSize = _viewSize;

        _focus = _target.position + Vector3.up * _focusHeight;
        transform.rotation = Quaternion.Euler(_pitch, 0f, 0f);
        transform.position = _focus - transform.forward * _distance;

        if (_walls == null)
        {
            _walls = new WallFade[_occludingWalls.Length];
            for (int i = 0; i < _walls.Length; i++)
            {
                if (_occludingWalls[i] != null) _walls[i] = new WallFade(_occludingWalls[i]);
            }
        }

        UpdateWallOpacity(1f);
    }

    private void LateUpdate()
    {
        Vector3 delta = _target.position - _focus;
        delta.y = 0f;
        _focus += (delta - Vector3.ClampMagnitude(delta, _deadZone)) * (1f - Mathf.Exp(-_followRate * Time.deltaTime));
        transform.position = _focus - transform.forward * _distance;
        UpdateWallOpacity(Time.deltaTime / _wallFadeTime);
    }

    private void UpdateWallOpacity(float fadeStep)
    {
        Vector3 feet = _target.position + Vector3.up * 0.08f;
        Vector3 body = _target.position + Vector3.up * _focusHeight;
        Vector3 head = body + Vector3.up * 0.4f;
        foreach (WallFade wall in _walls)
        {
            if (wall == null) continue;

            Bounds bounds = wall.Renderer.bounds;
            // Fade before the visible wall intersects the otter's silhouette.
            bounds.Expand(_wallFadeMargin * 2f);
            bool blocked = BlocksView(bounds, feet) || BlocksView(bounds, body) || BlocksView(bounds, head);
            float targetOpacity = blocked ? _occludedWallOpacity : 1f;
            wall.SetOpacity(Mathf.MoveTowards(wall.Opacity, targetOpacity, fadeStep));
        }
    }

    private bool BlocksView(Bounds wall, Vector3 point)
    {
        // 직교 카메라에서는 여울이의 위치에서 카메라 평면 쪽으로 평행하게 검사
        float distanceToCamera = Vector3.Dot(point - transform.position, transform.forward) - _camera.nearClipPlane;
        if (distanceToCamera <= 0f) return false;

        Vector3 nearPoint = point - transform.forward * distanceToCamera;
        return wall.Contains(nearPoint)
            || (wall.IntersectRay(new Ray(nearPoint, transform.forward), out float distance)
                && distance >= 0f && distance < distanceToCamera);
    }

    private void OnDisable()
    {
        if (_walls == null) return;
        foreach (WallFade wall in _walls) wall?.SetOpacity(1f);
    }

    private void OnDestroy()
    {
        if (_walls == null) return;
        foreach (WallFade wall in _walls) wall?.Release();
    }

    private sealed class WallFade
    {
        private static readonly int OpacityId = Shader.PropertyToID("_HallWallOpacity");
        private static readonly int SrcBlendId = Shader.PropertyToID("_HallWallSrcBlend");
        private static readonly int DstBlendId = Shader.PropertyToID("_HallWallDstBlend");
        private static readonly int ZWriteId = Shader.PropertyToID("_HallWallZWrite");
        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private readonly Material[] _originals;
        private Material[] _transparent;

        public Renderer Renderer { get; }
        public float Opacity { get; private set; } = 1f;

        public WallFade(Renderer renderer)
        {
            Renderer = renderer;
            _originals = renderer.sharedMaterials;
        }

        public void SetOpacity(float opacity)
        {
            if (Opacity == opacity) return;
            if (opacity >= 1f)
            {
                if (Renderer != null) Renderer.sharedMaterials = _originals;
            }
            else
            {
                if (_transparent == null) CreateTransparentMaterials();
                if (Opacity >= 1f) Renderer.sharedMaterials = _transparent;

                for (int i = 0; i < _transparent.Length; i++)
                {
                    Material material = _transparent[i];
                    if (material == null || material == _originals[i]) continue;

                    if (material.HasProperty(OpacityId))
                    {
                        material.SetFloat(OpacityId, opacity);
                    }
                    else
                    {
                        Color color = _originals[i].GetColor(ColorId);
                        color.a *= opacity;
                        material.SetColor(ColorId, color);
                    }
                }
            }

            Opacity = opacity;
        }

        private void CreateTransparentMaterials()
        {
            _transparent = new Material[_originals.Length];
            for (int i = 0; i < _originals.Length; i++)
            {
                Material original = _originals[i];
                _transparent[i] = original;
                if (original == null) continue;

                bool interior = original.HasProperty(OpacityId);
                // 실내 셰이더와 이미 투명한 유리만 복제해서 원본 재질을 보존
                if (!interior && (!original.HasProperty(ColorId) || original.renderQueue < (int)RenderQueue.Transparent))
                    continue;

                Material material = new Material(original);
                if (interior)
                {
                    material.SetInt(SrcBlendId, (int)BlendMode.SrcAlpha);
                    material.SetInt(DstBlendId, (int)BlendMode.OneMinusSrcAlpha);
                    material.SetInt(ZWriteId, 0);
                    material.SetOverrideTag("RenderType", "Transparent");
                    material.renderQueue = (int)RenderQueue.Transparent;
                }
                _transparent[i] = material;
            }
        }

        public void Release()
        {
            if (_transparent == null) return;
            for (int i = 0; i < _transparent.Length; i++)
            {
                if (_transparent[i] != _originals[i]) Object.Destroy(_transparent[i]);
            }
        }
    }
}
