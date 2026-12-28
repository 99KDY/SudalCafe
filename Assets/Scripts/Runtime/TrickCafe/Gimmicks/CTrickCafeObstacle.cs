using UnityEngine;

public sealed class CTrickCafeObstacle : CTrickCafeGimmick
{
    public enum Mode { Solid, Absorb, Rubber, Portal, Curtain }

    [SerializeField] private Mode _kind;
    [SerializeField] private Vector2 _sizeXZ = new Vector2(0.12f, 0.65f);
    [SerializeField] private TextMesh _durabilityLabel;
    [Tooltip("포탈 전용. 루트 바로 아래에 만든 Exit 오브젝트를 연결합니다.")]
    [SerializeField] private Transform _exitMarker;

    public Mode Kind => _kind;
    public override Vector2 SizeXZ => _sizeXZ;
    public bool IsPortal => _kind == Mode.Portal;
    public bool IsCurtain => _kind == Mode.Curtain;
    public bool HasExitMarker => _exitMarker != null && _exitMarker.parent == transform;
    public Vector2 ExitOffset { get; private set; }

    public override void Initialize(TrickCafePlacement placement)
    {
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
    }

    protected override void RefreshVisual()
    {
        if (_durabilityLabel != null)
            _durabilityLabel.text = InfiniteDurability ? "\u221E" : RemainingDurability.ToString();
    }
}