using System;
using UnityEngine;

/// <summary>
/// 스테이지의 배치 원본입니다. 플레이 중에는 원본 값을 변경하지 않습니다.
/// </summary>
[Serializable]
public sealed class TrickCafePlacement
{
    [SerializeField] private string _placementId;               // 스테이지 내부에서 기믹을 구문(고유 ID)
    [SerializeField] private CTrickCafeGimmick _prefab;         // 영업 시작 시 생성할 기믹(프리펩)

    [SerializeField] private Vector2 _localXZ;                  // 풀 중심 기준으로 하는 로컬 X,Z 좌표(놓을 위치)
    [SerializeField] private float _rotationY;                  // Y축 기준으로 회전 각도

    [SerializeField] private Vector2 _exitLocalXZ;              // [추가] 포탈 출구 위치X는 가로 위치, Y 입력칸은 실제 Z 위치입니다.

    [SerializeField] private string _curtainSlotId;             // [추가] 장막으로 차단할 기계 슬롯 ID

    [SerializeField, Min(1)] private int _durability = 1;       // 기믹(거울) → 첫 생성 내구도 [일반(1), 강화(3)]

    public string PlacementId => _placementId;
    public CTrickCafeGimmick Prefab => _prefab;
    public Vector2 LocalXZ => _localXZ;
    public float RotationY => _rotationY;
    public Vector2 ExitLocalXZ => _exitLocalXZ;                 // [추가] 다른 스크립트가 출구 좌표를 읽도록 허용
    public string CurtainSlotId => _curtainSlotId;              // [추가] 장막 대상 기계 ID
    [SerializeField] private bool _infiniteDurability;
    public int Durability => _durability;
    public bool InfiniteDurability => _infiniteDurability;

    /// <summary>
    /// Inspector에서 설정한 값이 유효한지 검사
    /// </summary>
    public bool IsValid()
    {
        if (string.IsNullOrWhiteSpace(_placementId)
            || _placementId != _placementId.Trim()
            || _prefab == null
            || !_prefab.HasValidSize
            || _durability < 1
            || !IsFinite(_localXZ.x)
            || !IsFinite(_localXZ.y)
            || !IsFinite(_rotationY))
        {
            return false;
        }

        // [기존 유지] 반사거울은 기존 설정을 사용합니다.
        // Unlimited durability is a solid-wall option only.
        if (_infiniteDurability)
            return _prefab is CTrickCafeObstacle solid && solid.Kind == CTrickCafeObstacle.Mode.Solid;
        if (_prefab is CTrickCafeMirror) return true;

        // [25일 추가] 새 프리팹은 자체 규칙으로 검사합니다.
        if (_prefab is CTrickCafeField field) return field.Valid(_durability);

        // [추가] 지원하지 않는 기믹을 차단합니다.
        if (!(_prefab is CTrickCafeObstacle obstacle)) return false;

        // [추가] 장애물 종류별 설정 검사
        switch (obstacle.Kind)
        {
            // 포탈 검사
            case CTrickCafeObstacle.Mode.Portal:
                return _durability == 3
                    && obstacle.HasExitMarker
                    && IsFinite(_exitLocalXZ.x)
                    && IsFinite(_exitLocalXZ.y)
                    && _exitLocalXZ != _localXZ;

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
