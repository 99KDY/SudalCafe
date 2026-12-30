using UnityEngine;

/// <summary>
/// 기존 풀 벽과 반사거울의 접촉 계산을 담당합니다.
///
/// 이 클래스는 접촉 계산만 수행합니다.
/// 실제 내구도와 SO 원본은 변경하지 않습니다.
/// </summary>
public static class TrickCafePathSolver
{
    private const float Epsilon = 0.00001f;

    /// <summary>
    /// 기존 풀 벽까지의 접촉 후보를 계산합니다.
    /// 기존 AdvanceToContact가 position을 변경하므로
    /// 시작 위치의 복사본을 사용합니다.
    /// </summary>
    public static TrickCafeContact GetWallContact(
        Rect centerBounds,
        Vector2 origin,
        Vector2 direction)
    {
        Vector2 position = origin;

        double remainingDistance =
            double.PositiveInfinity;

        CPoolReflection.Wall wall =
            CPoolReflection.AdvanceToContact(
                centerBounds,
                ref position,
                direction,
                ref remainingDistance);

        if (wall == CPoolReflection.Wall.None)
            return default;

        return new TrickCafeContact
        {
            Type = TrickCafeContactType.PoolWall,
            Distance = Vector2.Distance(origin, position),
            Position = position,
            Wall = wall
        };
    }

    /// <summary>
    /// 두 접촉 후보 중 더 가까운 후보를 반환합니다.
    ///
    /// 동일 거리에서는 기존 후보를 우선합니다.
    /// 벽을 먼저 전달하면 벽이 우선됩니다.
    /// </summary>
    public static TrickCafeContact SelectNearest(
        TrickCafeContact first,
        TrickCafeContact second)
    {
        if (!first.HasContact)
            return second;

        if (!second.HasContact)
            return first;

        return second.Distance < first.Distance - Epsilon
            ? second
            : first;
    }

    /// <summary>
    /// 거울의 월드 XZ 방향과 실제 크기를 구합니다.
    ///
    /// 오늘 구현의 대상은 수평 풀 위에 고정된 거울입니다.
    /// 부모 스케일로 인해 기울거나 비직교 형태가 되면
    /// 잘못된 충돌 계산을 방지하기 위해 거부합니다.
    /// </summary>
    // [수정]
    // 거울과 장애물이 함께 사용하는 도형 계산 함수
    private static bool TryGetBlockGeometry(
        CTrickCafeGimmick block,
        out Vector2 center,
        out Vector2 axisX,
        out Vector2 axisZ,
        out Vector2 halfSize)
    {
        center = default;
        axisX = default;
        axisZ = default;
        halfSize = default;

        if (block == null || !block.HasValidSize) return false;

        Transform tr = block.transform;

        Vector3 right = tr.TransformVector(Vector3.right);
        Vector3 forward = tr.TransformVector(Vector3.forward);

        // XZ 평면에서 벗어나도록 기울어진 모델은 거부합니다.
        if (Mathf.Abs(right.y) > Epsilon || Mathf.Abs(forward.y) > Epsilon) return false;

        Vector2 x = new Vector2(right.x, right.z);
        Vector2 z = new Vector2(forward.x, forward.z);

        float scaleX = x.magnitude;
        float scaleZ = z.magnitude;

        if (scaleX <= Epsilon || scaleZ <= Epsilon) return false;

        axisX = x / scaleX;
        axisZ = z / scaleZ;

        // 두 축이 직각인지 확인합니다.
        if (Mathf.Abs(Vector2.Dot(axisX, axisZ)) > 0.001f) return false;

        center = new Vector2(tr.position.x, tr.position.z);

        halfSize = new Vector2(block.SizeXZ.x * scaleX * 0.5f, block.SizeXZ.y * scaleZ * 0.5f);

        return true;
    }

    /// <summary>
    /// 회전된 블록 전체를 포함하는 범위입니다.
    /// </summary>
    public static bool TryGetWorldBounds(CTrickCafeGimmick block, out Rect bounds)
    {
        bounds = default;

        // [수정] 거울과 장애물이 공통으로 사용
        if (!TryGetBlockGeometry
            (
                block,
                out Vector2 center,
                out Vector2 axisX,
                out Vector2 axisZ,
                out Vector2 half
            ))
        {
            return false;
        }

        float extentX = Mathf.Abs(axisX.x) * half.x + Mathf.Abs(axisZ.x) * half.y;

        float extentZ = Mathf.Abs(axisX.y) * half.x + Mathf.Abs(axisZ.y) * half.y;

        if (block is CTrickCafeField field && field.Kind == CTrickCafeField.Mode.Bomb)
            extentX = extentZ = Mathf.Min(half.x, half.y);

        bounds = Rect.MinMaxRect
            (
                center.x - extentX,
                center.y - extentZ,
                center.x + extentX,
                center.y + extentZ
            );

        return true;
    }

    /// <summary>
    /// 원형 컵과 직사각형 거울 사이의 첫 접촉을 계산합니다.
    /// 면 접촉과 모서리 접촉을 모두 검사합니다.
    /// </summary>
    public static bool TryGetBlockContact
        (
            Vector2 origin,
            Vector2 direction,
            float maxDistance,
            float cupRadius,
            CTrickCafeGimmick block,
            out TrickCafeContact contact
        )
    {
        contact = default;

        if (block == null || !block.IsActive) return false;

        if (maxDistance < 0f || cupRadius <= 0f || direction.sqrMagnitude <= Epsilon) return false;

        if (!TryGetBlockGeometry
            (
                block,
                out Vector2 center,
                out Vector2 axisX,
                out Vector2 axisZ,
                out Vector2 half
            ))
            return false;

        direction.Normalize();

        // 포탈은 회전과 관계없이 원형으로 접촉을 계산합니다.
        if (block is CTrickCafeObstacle obstacle && obstacle.IsPortal)
        {
            float radius = Mathf.Min(half.x, half.y) + cupRadius;
            TryGetPortalContact(origin, direction, maxDistance, radius, center,
                obstacle.ExitOffset, obstacle, out contact);

            // 양방향 포탈은 출구에서도 반대 방향으로 진입할 수 있습니다.
            if (obstacle.BidirectionalPortal && TryGetPortalContact(origin, direction, maxDistance,
                    radius, center + obstacle.ExitOffset, -obstacle.ExitOffset, obstacle, out TrickCafeContact reverse))
                contact = SelectNearest(contact, reverse);
            return contact.HasContact;
        }


        // 월드 좌표에서 거울 기준 좌표로 변환합니다.
        Vector2 offset = origin - center;

        Vector2 p = new Vector2(Vector2.Dot(offset, axisX), Vector2.Dot(offset, axisZ));

        Vector2 d = new Vector2(Vector2.Dot(direction, axisX), Vector2.Dot(direction, axisZ));

        float bestDistance = float.PositiveInfinity;
        Vector2 bestNormal = Vector2.zero;

        // 1. 왼쪽과 오른쪽 면 검사
        if (Mathf.Abs(d.x) > Epsilon)
        {
            for (int sign = -1; sign <= 1; sign += 2)
            {
                // 컵 반경까지 포함한 면의 위치입니다.
                float face = sign * (half.x + cupRadius);

                float distance = (face - p.x) / d.x;

                float hitZ = p.y + d.y * distance;

                if (Mathf.Abs(hitZ) > half.y + Epsilon) continue;

                ConsiderCandidate
                    (
                        distance,
                        new Vector2(sign, 0f),
                        d,
                        maxDistance,
                        ref bestDistance,
                        ref bestNormal
                    );
            }
        }

        // 2. 앞쪽과 뒤쪽 면 검사
        if (Mathf.Abs(d.y) > Epsilon)
        {
            for (int sign = -1; sign <= 1; sign += 2)
            {
                float face = sign * (half.y + cupRadius);

                float distance = (face - p.y) / d.y;

                float hitX = p.x + d.x * distance;

                if (Mathf.Abs(hitX) > half.x + Epsilon) continue;

                ConsiderCandidate
                    (
                        distance,
                        new Vector2(0f, sign),
                        d,
                        maxDistance,
                        ref bestDistance,
                        ref bestNormal
                    );
            }
        }

        // 3. 네 모서리 검사
        for (int sx = -1; sx <= 1; sx += 2)
        {
            for (int sz = -1; sz <= 1; sz += 2)
            {
                Vector2 corner = new Vector2(sx * half.x, sz * half.y);

                if (!TryCircleEntry(p - corner, d, cupRadius, maxDistance, 0f, out float distance))
                    continue;

                Vector2 hitPosition = p + d * distance;

                Vector2 radial = hitPosition - corner;

                // 모서리 바깥쪽의 원호만 검사합니다.
                if (radial.x * sx < -Epsilon || radial.y * sz < -Epsilon) continue;

                ConsiderCandidate
                    (
                        distance,
                        radial.normalized,
                        d,
                        maxDistance,
                        ref bestDistance,
                        ref bestNormal
                    );
            }
        }

        // 4. 최종 결과
        if (float.IsPositiveInfinity(bestDistance)) return false;

        // 거울 기준 법선을 월드 XZ 방향으로 복원합니다.
        Vector2 worldNormal = (axisX * bestNormal.x + axisZ * bestNormal.y).normalized;

        contact = new TrickCafeContact
        {
            Type = block is CTrickCafeMirror ? TrickCafeContactType.Mirror : TrickCafeContactType.Obstacle,

            Distance = bestDistance,

            Position = origin + direction * bestDistance,

            Normal = worldNormal,

            Gimmick = block
        };

        return true;
    }

    // 컵의 반지름을 더한 원과 이동 직선의 첫 교점을 구합니다.
    private static bool TryGetPortalContact(Vector2 origin, Vector2 direction,
        float maxDistance, float radius, Vector2 center, Vector2 portalOffset, CTrickCafeObstacle portal,
        out TrickCafeContact contact)
    {
        contact = default;
        Vector2 offset = origin - center;
        if (!TryCircleEntry(offset, direction, radius, maxDistance, Epsilon, out float distance))
            return false;
        Vector2 normal = (offset + direction * distance).normalized;
        if (Vector2.Dot(direction, normal) >= -Epsilon) return false;
        distance = Mathf.Max(0f, distance);

        contact = new TrickCafeContact
        {
            Type = TrickCafeContactType.Obstacle,
            Distance = distance,
            Position = origin + direction * distance,
            Normal = normal,
            PortalOffset = portalOffset,
            Gimmick = portal
        };
        return true;
    }

    // 포탈과 사각형 모서리가 공유하는 직선-원 교점 계산입니다.
    private static bool TryCircleEntry(Vector2 offset, Vector2 direction, float radius,
        float maxDistance, float tangentTolerance, out float distance)
    {
        distance = 0f;
        double a = (double)direction.x * direction.x + (double)direction.y * direction.y;
        double b = (double)offset.x * direction.x + (double)offset.y * direction.y;
        double cross = (double)offset.x * direction.y - (double)offset.y * direction.x;
        double discriminant = a * radius * radius - cross * cross;
        if (discriminant <= a * radius * tangentTolerance) return false;

        distance = (float)((-b - System.Math.Sqrt(discriminant)) / a);
        return distance >= -Epsilon && distance <= maxDistance + Epsilon;
    }

    /// <summary>
    /// 유효한 접촉 후보인지 확인하고,
    /// 이전 결과보다 가까우면 교체합니다.
    /// </summary>
    private static void ConsiderCandidate(float distance, Vector2 normal, Vector2 direction,
                                          float maxDistance, ref float bestDistance, ref Vector2 bestNormal)
    {
        if (float.IsNaN(distance) || float.IsInfinity(distance)) return;

        if (distance < -Epsilon || distance > maxDistance + Epsilon) return;

        if (normal.sqrMagnitude <= Epsilon) return;

        // 거울에서 멀어지는 방향은 접촉으로 인정하지 않습니다.
        // 반사 후 동일 면에서 반복 접촉하는 현상을 방지합니다.
        if (Vector2.Dot(direction, normal) >= -Epsilon) return;

        distance = Mathf.Max(0f, distance);

        if (distance >= bestDistance) return;

        bestDistance = distance;
        bestNormal = normal;
    }

    /// <summary>
    /// 제 거울 반사 방향은 들어온 방향의 반대로 설정
    /// </summary>
    public static Vector2 ReflectMirror(Vector2 direction)
    {
        return -direction.normalized;
    }
}