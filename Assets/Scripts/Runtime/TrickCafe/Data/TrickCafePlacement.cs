using System;
using UnityEngine;

/// <summary>
/// 스테이지의 배치 원본입니다. 플레이 중에는 원본 값을 변경하지 않습니다.
/// </summary>
[Serializable]
public sealed class TrickCafePlacement
{
    // 공통 배치 정보 (풀 중심 기준 XZ 좌표)
    [SerializeField] private string _placementId;
    [SerializeField] private CTrickCafeGimmick _prefab;
    [SerializeField] private Vector2 _localXZ;
    [SerializeField] private float _rotationY;

    // 내구도 (포탈은 0이면 무한, 벽은 체크박스로 설정)
    [SerializeField, Min(0)] private int _durability = 1;
    [SerializeField] private bool _infiniteDurability;

    // 포탈 / 장막 설정
    [SerializeField] private Vector2 _exitLocalXZ;
    [SerializeField] private bool _bidirectionalPortal;
    [SerializeField] private string _curtainSlotId;

    // 폭탄 설정 (_localXZ는 출현 영역의 중심)
    public const int MaxBombCount = 8;
    public const float MinBombFuseSeconds = 0.1f;
    [SerializeField] private Vector2 _bombSpawnSizeXZ = new Vector2(1.6f, 1.6f);
    [SerializeField, Min(0f)] private float _bombRespawnSeconds = 5f;
    [SerializeField, Min(MinBombFuseSeconds)] private float _bombFuseSeconds = 3f;
    [SerializeField, Range(1, MaxBombCount)] private int _bombCount = 1;

    public Rect BombSpawnArea => new Rect(_localXZ - _bombSpawnSizeXZ * 0.5f, _bombSpawnSizeXZ);
    public float BombRespawnSeconds => _bombRespawnSeconds;
    public float BombFuseSeconds => _bombFuseSeconds;
    public int BombCount => _bombCount;

    public string PlacementId => _placementId;
    public CTrickCafeGimmick Prefab => _prefab;
    public Vector2 LocalXZ => _localXZ;
    public float RotationY => _rotationY;
    public bool BidirectionalPortal => _bidirectionalPortal;
    public Vector2 ExitLocalXZ => _exitLocalXZ;
    public string CurtainSlotId => _curtainSlotId;
    public int Durability => _durability;
    public bool InfiniteDurability => _prefab is CTrickCafeObstacle portal && portal.IsPortal
        ? _durability == 0 : _infiniteDurability;

    /// <summary>
    /// Inspector에서 설정한 값이 유효한지 검사
    /// </summary>
    public bool IsValid()
    {
        if (string.IsNullOrWhiteSpace(_placementId)
            || _placementId != _placementId.Trim()
            || _prefab == null
            || !_prefab.HasValidSize
            || _durability < 0
            || !IsFinite(_localXZ.x)
            || !IsFinite(_localXZ.y)
            || !IsFinite(_rotationY))
        {
            return false;
        }

        if (_prefab is CTrickCafeObstacle portal && portal.IsPortal)
            return portal.HasExitMarker && IsFinite(_exitLocalXZ.x)
                && IsFinite(_exitLocalXZ.y) && _exitLocalXZ != _localXZ;

        // 포탈을 제외한 기믹은 양수 내구도를 사용합니다.
        if (_durability == 0) return false;
        if (_infiniteDurability)
            return _prefab is CTrickCafeObstacle solid && solid.Kind == CTrickCafeObstacle.Mode.Solid;
        if (_prefab is CTrickCafeMirror) return true;

        // [25일 추가] 새 프리팹은 자체 규칙으로 검사합니다.
        if (_prefab is CTrickCafeField field)
        {
            if (!field.Valid(_durability)) return false;
            if (field.Kind != CTrickCafeField.Mode.Bomb) return true;
            return _bombCount >= 1 && _bombCount <= MaxBombCount
                && IsFinite(_bombRespawnSeconds) && _bombRespawnSeconds >= 0f
                && IsFinite(_bombFuseSeconds) && _bombFuseSeconds >= MinBombFuseSeconds
                && IsFinite(_bombSpawnSizeXZ.x) && IsFinite(_bombSpawnSizeXZ.y)
                && _bombSpawnSizeXZ.x >= field.SizeXZ.x && _bombSpawnSizeXZ.y >= field.SizeXZ.y;
        }

        // [추가] 지원하지 않는 기믹을 차단합니다.
        if (!(_prefab is CTrickCafeObstacle obstacle)) return false;

        // [추가] 장애물 종류별 설정 검사
        switch (obstacle.Kind)
        {
            // 장막 검사
            case CTrickCafeObstacle.Mode.Curtain:
                return _durability == 3
                    && !string.IsNullOrWhiteSpace(_curtainSlotId)
                    && _curtainSlotId == _curtainSlotId.Trim();

            // 단단한 벽, 흡수 벽, 고무 벽 검사
            case CTrickCafeObstacle.Mode.Solid:
            case CTrickCafeObstacle.Mode.Absorb:
            case CTrickCafeObstacle.Mode.Rubber:
                return _durability == 2 || _durability == 3;

            // 지원하지 않는 종류
            default:
                return false;
        }
    }

    // NaN과 무한대처럼 정상적인 위치로 사용할 수 없는 숫자 검사
    private static bool IsFinite(float value)
    {
        return !float.IsNaN(value)
            && !float.IsInfinity(value);
    }
}
