using System.Collections.Generic;
using UnityEngine;

public sealed class CTrickCafeObstacle : CTrickCafeGimmick
{
    public enum Mode { Solid, Absorb, Rubber, Portal, Curtain }

    [SerializeField] private Mode _kind;
    [SerializeField] private Vector2 _sizeXZ = new Vector2(0.12f, 0.65f);
    [SerializeField] private TextMesh _durabilityLabel;
    [Tooltip("포탈 전용. 루트 바로 아래에 만든 Exit 오브젝트를 연결합니다.")]
    [SerializeField] private Transform _exitMarker;
    [Header("포탈 양방향 표시")]
    [SerializeField] private Renderer _portalEntranceRenderer;
    [SerializeField] private Renderer _portalExitRenderer;
    [SerializeField] private Material[] _twoWayMaterials;
    [SerializeField] private TextMesh _exitLabel;
    [Header("포탈 연결선")]
    [SerializeField] private Material _portalLinkMaterial;
    [SerializeField, Min(0.01f)] private float _portalLinkWidth = 0.028f;
    private Mesh _portalLinkMesh;
    private Material[] _entranceMaterials;
    private Material[] _exitMaterials;

    public bool BidirectionalPortal { get; private set; }

    [Header("고무벽")]
    [SerializeField, Min(1f)] private float _rubberSpeedMultiplier = 1.20f;
    public float RubberSpeedMultiplier => _rubberSpeedMultiplier;

    public Mode Kind => _kind;
    public override Vector2 SizeXZ => _sizeXZ;
    public bool IsPortal => _kind == Mode.Portal;
    public bool IsCurtain => _kind == Mode.Curtain;
    public bool HasExitMarker => _exitMarker != null && _exitMarker.parent == transform;
    public Vector2 ExitOffset { get; private set; }

    public override void Initialize(TrickCafePlacement placement)
    {
        BidirectionalPortal = IsPortal && placement != null && placement.BidirectionalPortal;
        base.Initialize(placement);
        if (!IsPortal) return;

        if (!HasExitMarker || transform.parent == null)             // 포탈 출구 또는 부모 오브젝트 연결 검사
        {
            throw new System.InvalidOperationException("포탈의 Exit와 Pool Root를 연결하세요.");
        }

        // 입구와 출구는 모두 풀 기준 좌표입니다. 입구 회전에 출구 위치가 끌려가지 않습니다.
        Vector2 xz = placement.ExitLocalXZ;
        Vector3 exit = transform.parent.TransformPoint(new Vector3(xz.x, 0f, xz.y));
        _exitMarker.position = exit;
        Vector3 delta = exit - transform.position;
        ExitOffset = new Vector2(delta.x, delta.z);
        RefreshPortalMaterials();
        BuildPortalLink();
    }

    private void BuildPortalLink()
    {
        if (_portalLinkMaterial == null) return;

        Vector3 start = transform.position + Vector3.up * 0.075f;
        Vector3 end = _exitMarker.position + Vector3.up * 0.075f;
        Vector3 direction = (end - start).normalized;
        Vector3 scale = transform.lossyScale;
        float radius = Mathf.Min(SizeXZ.x * Mathf.Abs(scale.x), SizeXZ.y * Mathf.Abs(scale.z)) * 0.5f;
        float inset = radius + _portalLinkWidth;
        float length = Vector3.Distance(start, end) - inset * 2f;
        if (length <= 0f)
        {
            _portalLinkMesh?.Clear();
            return;
        }

        start += direction * inset;
        end -= direction * inset;
        float width = Mathf.Min(_portalLinkWidth, length / 6f);
        float arrowLength = Mathf.Min(width * 3.5f, length / (BidirectionalPortal ? 3f : 2f));
        Vector3 side = Vector3.Cross(Vector3.up, direction) * (width * 0.5f);
        var vertices = new List<Vector3>();
        var triangles = new List<int>();

        // 입구에서 출구를 향해 일정 간격의 점선을 그립니다.
        float lineStart = BidirectionalPortal ? arrowLength : 0f;
        float lineEnd = length - arrowLength;
        float lineLength = lineEnd - lineStart;
        int count = Mathf.Max(1, Mathf.FloorToInt(lineLength / (width * 4f)));
        float period = lineLength / count;
        for (int i = 0; i < count; i++)
        {
            Vector3 a = start + direction * (lineStart + i * period);
            Vector3 b = a + direction * (period * 0.62f);
            int index = vertices.Count;
            vertices.Add(transform.InverseTransformPoint(a - side));
            vertices.Add(transform.InverseTransformPoint(b - side));
            vertices.Add(transform.InverseTransformPoint(b + side));
            vertices.Add(transform.InverseTransformPoint(a + side));
            triangles.AddRange(new[] { index, index + 1, index + 2, index, index + 2, index + 3 });
        }

        // 단방향은 출구, 양방향은 양쪽 포탈을 향한 화살촉입니다.
        AddPortalArrow(vertices, triangles, end, direction, side, arrowLength);
        if (BidirectionalPortal) AddPortalArrow(vertices, triangles, start, -direction, -side, arrowLength);

        if (_portalLinkMesh == null)
        {
            var link = new GameObject("Portal Connection");
            link.transform.SetParent(transform, false);
            link.layer = gameObject.layer;
            var filter = link.AddComponent<MeshFilter>();
            var renderer = link.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = _portalLinkMaterial;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            _portalLinkMesh = new Mesh { name = "Portal Connection" };
            filter.sharedMesh = _portalLinkMesh;
        }
        _portalLinkMesh.Clear();
        _portalLinkMesh.SetVertices(vertices);
        _portalLinkMesh.SetTriangles(triangles, 0);
    }

    private void AddPortalArrow(List<Vector3> vertices, List<int> triangles, Vector3 tip,
        Vector3 direction, Vector3 side, float length)
    {
        int index = vertices.Count;
        Vector3 back = tip - direction * length;
        vertices.Add(transform.InverseTransformPoint(back - side * 3.5f));
        vertices.Add(transform.InverseTransformPoint(tip));
        vertices.Add(transform.InverseTransformPoint(back + side * 3.5f));
        triangles.AddRange(new[] { index, index + 1, index + 2 });
    }

    private void OnDestroy()
    {
        if (_portalLinkMesh == null) return;
        if (Application.isPlaying) Destroy(_portalLinkMesh);
        else DestroyImmediate(_portalLinkMesh);
    }

    private void RefreshPortalMaterials()
    {
        if (_portalEntranceRenderer == null || _portalExitRenderer == null || _twoWayMaterials == null) return;
        if (_entranceMaterials == null) _entranceMaterials = _portalEntranceRenderer.sharedMaterials;
        if (_exitMaterials == null) _exitMaterials = _portalExitRenderer.sharedMaterials;
        if (_twoWayMaterials.Length != _entranceMaterials.Length || _twoWayMaterials.Length != _exitMaterials.Length) return;

        _portalEntranceRenderer.sharedMaterials = BidirectionalPortal ? _twoWayMaterials : _entranceMaterials;
        _portalExitRenderer.sharedMaterials = BidirectionalPortal ? _twoWayMaterials : _exitMaterials;
    }

    protected override void RefreshVisual()
    {
        string durability = InfiniteDurability ? "\u221E" : RemainingDurability.ToString();
        if (_durabilityLabel != null) _durabilityLabel.text = durability;
        if (_exitLabel != null && IsPortal) _exitLabel.text = BidirectionalPortal ? durability : string.Empty;
    }
}