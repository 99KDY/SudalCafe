using System;
using UnityEngine;

public static class CPoolReflection
{
    [Flags]
    public enum Wall
    {
        None = 0,
        MinX = 1 << 0,
        MaxX = 1 << 1,
        MinZ = 1 << 2,
        MaxZ = 1 << 3,
    }

    private const double CornerTolerance = 0.000001d;

    public static Vector2 ClampPosition(Rect centerBounds, Vector2 position)
    {
        return new Vector2(
            Mathf.Clamp(position.x, centerBounds.xMin, centerBounds.xMax),
            Mathf.Clamp(position.y, centerBounds.yMin, centerBounds.yMax));
    }

    // 2차원이라서 Y축이 Z축!! 햇깔리면 안됨!!!
    // 경계는 컵 반지름만큼 안쪽으로 줄이고 방향은 정규화함
    // 남은 거리를 소진하거나, 처음 닿는 벽에서 멈추고 아직 이동할 수 있는 거리를 반환
    public static Wall AdvanceToContact(Rect centerBounds, ref Vector2 position, Vector2 direction,
        ref double remainingDistance)
    {
        position = ClampPosition(centerBounds, position);
        if (remainingDistance <= 0d || direction == Vector2.zero)
        {
            remainingDistance = 0d;
            return Wall.None;
        }

        double wallX = direction.x > 0f ? centerBounds.xMax : centerBounds.xMin;
        double wallZ = direction.y > 0f ? centerBounds.yMax : centerBounds.yMin;
        double distanceX = direction.x != 0f ? (wallX - position.x) / direction.x : double.PositiveInfinity;
        double distanceZ = direction.y != 0f ? (wallZ - position.y) / direction.y : double.PositiveInfinity;
        double contactDistance = Math.Min(distanceX, distanceZ);

        if (contactDistance > remainingDistance)
        {
            position = ClampPosition(centerBounds, position + direction * (float)remainingDistance);
            remainingDistance = 0d;
            return Wall.None;
        }

        bool hitX = distanceX - contactDistance <= CornerTolerance;
        bool hitZ = distanceZ - contactDistance <= CornerTolerance;
        double x = hitX ? wallX : position.x + direction.x * contactDistance;
        double z = hitZ ? wallZ : position.y + direction.y * contactDistance;
        position = ClampPosition(centerBounds, new Vector2((float)x, (float)z));
        remainingDistance -= contactDistance;

        Wall contact = Wall.None;
        if (hitX) contact |= direction.x > 0f ? Wall.MaxX : Wall.MinX;
        if (hitZ) contact |= direction.y > 0f ? Wall.MaxZ : Wall.MinZ;
        return contact;
    }

    public static Vector2 Reflect(Vector2 direction, Wall contact)
    {
        if ((contact & (Wall.MinX | Wall.MaxX)) != 0) direction.x = -direction.x;
        if ((contact & (Wall.MinZ | Wall.MaxZ)) != 0) direction.y = -direction.y;
        return direction;
    }
}
