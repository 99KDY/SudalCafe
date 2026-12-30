using System;
using UnityEngine;

// [25일 추가] 배치마다 만들어지는 인스턴스입니다. SO에는 남은 횟수나 시간을 쓰지 않습니다.
public sealed class CTrickCafeField : CTrickCafeGimmick
{
    public enum Mode { Statue, Ice, Bomb, FogJar }

    [SerializeField] private Mode _kind;
    [SerializeField] private Vector2 _sizeXZ = new Vector2(0.20f, 0.20f);
    [SerializeField] private TextMesh _counter;
    // 기믹별 밸런스 설정 (프리팹에서 조정)
    [Header("동상")]
    [SerializeField, Range(0.01f, 1f)] private float _slow = 0.55f;
    [SerializeField, Min(0.01f)] private float _reach = 0.80f;
    [Header("빙판")]
    [SerializeField, Min(1f)] private float _glide = 1.10f;
    [SerializeField, Range(0.01f, 1f)] private float _iceReflectionRetention = 0.995f;
    [Header("안개 항아리")]
    [SerializeField, Min(0.14f)] private float _fogLimit = 0.72f;
    [SerializeField, Min(0.1f)] private float _fogSeconds = 12f;

    public float Slow => _slow;
    public float Reach => _reach;
    public float Glide => _glide;
    public float IceReflectionRetention => _iceReflectionRetention;
    public float FogLimit => _fogLimit;

    // 폭탄의 당일 상태 (출현 규칙은 배치 SO에서 가져옴)
    public float FuseSeconds { get; private set; }
    private float _respawnSeconds;
    public double Deadline { get; private set; }
    public double NextSpawnTime { get; private set; }
    public Mode Kind => _kind;
    public override Vector2 SizeXZ => _sizeXZ;
    public bool IsBomb => _kind == Mode.Bomb;
    public bool HasBoundary => _kind != Mode.FogJar;
    public bool Solid => _kind == Mode.Statue || _kind == Mode.FogJar;

    private Vector2 _origin, _right, _front;
    private float _age;
    private int _shown = -1;
    private Transform _surface;
    private Mesh _mesh;
    private Material _material;
    public float FogRadius => Mathf.Lerp(0.14f, FogLimit, Mathf.Clamp01(_age / _fogSeconds));

    public bool Valid(int life)
    {
        if (!HasValidSize || (_kind != Mode.Bomb && _counter == null)) return false;
        switch (_kind)
        {
            case Mode.Statue: return life == 3;
            case Mode.Ice: return life >= 1 && life <= 3;
            case Mode.Bomb: return life == 1;
            case Mode.FogJar: return life == 1;
            default: return false;
        }
    }

    public override void Initialize(TrickCafePlacement p)
    {
        _age = 0;
        _shown = -1;
        Deadline = 0;
        NextSpawnTime = 0;
        base.Initialize(p);
        if (IsBomb)
        {
            FuseSeconds = p.BombFuseSeconds;
            _respawnSeconds = p.BombRespawnSeconds;
        }
        Vector3 x = transform.TransformVector(Vector3.right);
        Vector3 z = transform.TransformVector(Vector3.forward);
        if (Mathf.Abs(x.y) + Mathf.Abs(z.y) > 0.0001f ||
            Mathf.Abs(x.sqrMagnitude - 1f) + Mathf.Abs(z.sqrMagnitude - 1f) > 0.0001f ||
            Mathf.Abs(Vector3.Dot(x, z)) > 0.0001f)
            throw new InvalidOperationException("영역 루트와 Pool Root의 Scale은 1, 회전은 Y축만 사용하세요.");
        _origin = new Vector2(transform.position.x, transform.position.z);
        _right = new Vector2(x.x, x.z);
        _front = new Vector2(z.x, z.z);
        if (!IsBomb) MakeSurface();
    }

    // 표시 영역 전체를 예약합니다. 출구, 발사선, 다른 기믹과의 겹침도 방지합니다.
    public Rect Reserve(Rect body)
    {
        if (_kind == Mode.FogJar)
        {
            return Rect.MinMaxRect(Mathf.Min(body.xMin, _origin.x - FogLimit), Mathf.Min(body.yMin, _origin.y - FogLimit),
               Mathf.Max(body.xMax, _origin.x + FogLimit), Mathf.Max(body.yMax, _origin.y + FogLimit));
        }

        if (_kind != Mode.Statue) return body;
        Vector2 c = _origin + _front * (_sizeXZ.y * 0.5f + Reach * 0.5f);
        float hx = Mathf.Abs(_right.x) * Reach * 0.707107f + Mathf.Abs(_front.x) * Reach * 0.5f;
        float hz = Mathf.Abs(_right.y) * Reach * 0.707107f + Mathf.Abs(_front.y) * Reach * 0.5f;
        return Rect.MinMaxRect(Mathf.Min(body.xMin, c.x - hx), Mathf.Min(body.yMin, c.y - hz),
            Mathf.Max(body.xMax, c.x + hx), Mathf.Max(body.yMax, c.y + hz));
    }

    public bool IsRear(Vector2 normal) => Vector2.Dot(normal, _front) < -0.7071f;
    public bool Cut(Vector2 start, Vector2 dir, float r, out float enter, out float leave)
    {
        Vector2 p = start - _origin;
        if (IsBomb)
            return TrickCafeAreaMath.CutDisk(p, dir, Mathf.Min(SizeXZ.x, SizeXZ.y) * 0.5f + r, out enter, out leave);
        return TrickCafeAreaMath.Cut(new Vector2(Vector2.Dot(p, _right), Vector2.Dot(p, _front)),
            new Vector2(Vector2.Dot(dir, _right), Vector2.Dot(dir, _front)), _sizeXZ * 0.5f,
            r, _kind == Mode.Statue ? Reach : 0f, out enter, out leave);
    }

    // 영업 중인 매니저만 호출합니다. 항아리를 깬 뒤에는 더 자라지 않습니다.
    public void Grow(float seconds)
    {
        if (_kind != Mode.FogJar || !IsActive || seconds <= 0 || _age >= _fogSeconds) return;
        _age = Mathf.Min(_fogSeconds, _age + seconds);

        if (_surface != null) _surface.localScale = new Vector3(FogRadius, 1, FogRadius);
        RefreshVisual();
    }

    protected override void RefreshVisual()
    {
        if (_counter == null || IsBomb) return;
        if (_kind == Mode.FogJar)
        {
            int sec = Mathf.CeilToInt(_fogSeconds - _age);
            if (_shown == sec) return;
            _shown = sec;
            _counter.text = sec > 0 ? "1 / " + sec + "s" : "1 / MAX";
        }
        else _counter.text = RemainingDurability.ToString();
    }

    // 폭탄의 제한시간만 기록합니다. 게이지는 폭탄이 붙은 컵에서 표시합니다.
    public void Arm(double contactTime)
    {
        if (!IsBomb || IsActive || Deadline > 0) return;
        Deadline = contactTime + FuseSeconds;
    }

    public void FinishFuse()
    {
        if (Deadline <= 0) return;
        NextSpawnTime = Time.timeAsDouble + _respawnSeconds;
        Deadline = 0;
    }

    public bool CanRespawn(double now) => IsBomb && !IsActive && Deadline <= 0 && now >= NextSpawnTime;

    public void DeferRespawn(double nextAttempt) => NextSpawnTime = nextAttempt;

    // 단순 색상 표시용 메시입니다. 충돌 판정에는 Collider를 사용하지 않습니다.
    private void MakeSurface()
    {
        Shader shader = Shader.Find("Sprites/Default");
        if (shader == null) throw new InvalidOperationException("Sprites/Default 셰이더가 필요합니다.");
        GameObject go = new GameObject("Trick area");
        go.layer = gameObject.layer;
        _surface = go.transform;
        _surface.SetParent(transform, false);
        bool fan = _kind == Mode.Statue;
        _surface.localPosition = new Vector3(0, _kind == Mode.FogJar ? 0.22f : 0.012f, fan ? SizeXZ.y * 0.5f : 0);
        _mesh = new Mesh { name = "Trick area" };
        if (_kind == Mode.Ice)
        {
            float a = SizeXZ.x * 0.5f, b = SizeXZ.y * 0.5f;
            _mesh.vertices = new[] {new Vector3(-a,0,-b),new Vector3(-a,0,b),
                new Vector3(a,0,b),new Vector3(a,0,-b)};
            _mesh.triangles = new[] { 0, 1, 2, 0, 2, 3 };
        }
        else
        {
            const int count = 48;
            var vertices = new Vector3[count + 2];
            var indices = new int[count * 3];
            for (int i = 0; i <= count; i++)
            {
                float a = (fan ? -45f + 90f * i / count : 360f * i / count) * Mathf.Deg2Rad;
                vertices[i + 1] = new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a)) * (fan ? Reach : 1f);
                if (i == count) continue;
                indices[i * 3 + 1] = i + 1;
                indices[i * 3 + 2] = i + 2;
            }
            _mesh.vertices = vertices;
            _mesh.triangles = indices;
            if (!fan) _surface.localScale = new Vector3(FogRadius, 1, FogRadius);
        }
        _mesh.RecalculateBounds();
        go.AddComponent<MeshFilter>().sharedMesh = _mesh;
        _material = new Material(shader) { renderQueue = 3000 };
        _material.color = fan ? new Color(1f, 0.63f, 0.1f, 0.28f) :
            _kind == Mode.Ice ? new Color(0.15f, 0.83f, 1f, 0.34f) : new Color(0.72f, 0.77f, 0.85f, 0.36f);
        go.AddComponent<MeshRenderer>().sharedMaterial = _material;
    }

    public override void Cleanup()
    {
        _age = 0;
        Deadline = 0;
        NextSpawnTime = 0;
        base.Cleanup();
    }

    private void OnDestroy()
    {
        if (_mesh != null) Destroy(_mesh);
        if (_material != null) Destroy(_material);
    }
}
