using System.Collections.Generic;
using UnityEngine;

internal class CWindowCulling
{
    private readonly Renderer[] _exterior;
    private readonly Renderer _entrance;
    private readonly List<Renderer> _windows = new List<Renderer>();
    private readonly List<Renderer> _hidden = new List<Renderer>();
    private readonly List<Bounds> _visible = new List<Bounds>();
    private readonly Plane[] _planes = new Plane[6];
    private Vector3 _eye;

    internal CWindowCulling(Transform exterior, Transform room, Material glass,
        Material entrance, Renderer entranceFrame)
    {
        _exterior = exterior.GetComponentsInChildren<Renderer>(true);
        _entrance = entranceFrame;
        var materials = new List<Material>();

        foreach (MeshRenderer target in room.GetComponentsInChildren<MeshRenderer>(true))
        {
            target.GetSharedMaterials(materials);

            if (materials.Contains(glass)) _windows.Add(target);

            if (entranceFrame == null && entrance != null && materials.Contains(entrance)) _entrance = target;
        }
    }

    internal void Cull(Camera camera, Renderer water)
    {
        _visible.Clear();

        if (_windows.Count == 0) return;

        _eye = camera.transform.position;
        GeometryUtility.CalculateFrustumPlanes(camera, _planes);

        foreach (Renderer window in _windows)
        {
            if (window == null || !window.enabled || !window.gameObject.activeInHierarchy)
            {
                _visible.Clear();

                return;
            }

            Bounds bounds = window.bounds;
            bounds.Expand(.2f);

            if (GeometryUtility.TestPlanesAABB(_planes, bounds)) _visible.Add(bounds);
        }

        if (_entrance != null)
        {
            Bounds door = _entrance.bounds;
            door.Encapsulate(new Vector3(door.center.x, _entrance.transform.position.y, door.center.z));
            door.Expand(Vector3.one);

            if (GeometryUtility.TestPlanesAABB(_planes, door)) _visible.Add(door);
        }

        // 수면에 비치는 물체는 창의 직접 시야 밖에도 있을 수 있다.
        if (GeometryUtility.TestPlanesAABB(_planes, water.bounds) && InView(water.bounds)) return;

        foreach (Renderer target in _exterior)
        {
            if (target == null || target.forceRenderingOff || !target.enabled) continue;

            if (target != water && InView(target.bounds)) continue;

            target.forceRenderingOff = true;
            _hidden.Add(target);
        }
    }

    private bool InView(Bounds bounds)
    {
        Vector3 delta = bounds.center - _eye;
        Vector3 extent = bounds.extents;

        foreach (Bounds window in _visible)
        {
            Vector3 center = window.center - _eye;
            Vector3 size = window.extents;
            int axis = size.x < size.z ? 0 : 2;
            int side = 2 - axis;
            float distance = Mathf.Abs(center[axis]);
            float depth = Mathf.Sign(center[axis]) * delta[axis];
            float far = depth + extent[axis];

            if (distance <= size[axis]) return true;

            if (far < distance - size[axis]) continue;

            float near = Mathf.Max(distance - size[axis], depth - extent[axis]);
            float low = (distance - size[axis]) / far;
            float high = Mathf.Min(1f, (distance + size[axis]) / near);

            if (Overlaps(delta.y, extent.y, low, high, center.y, size.y)
                && Overlaps(delta[side], extent[side], low, high, center[side], size[side])) return true;
        }

        return false;
    }

    private static bool Overlaps(float center, float extent, float low, float high, float pane, float radius)
    {
        float min = center - extent;
        float max = center + extent;

        return min * (min < 0f ? high : low) <= pane + radius && max * (max > 0f ? high : low) >= pane - radius;
    }

    internal Matrix4x4 ReflectionCulling(Camera mirror, Camera source)
    {
        Matrix4x4 view = mirror.projectionMatrix * mirror.worldToCameraMatrix;

        if (_visible.Count == 0) return view;

        Vector2 min = Vector2.one;
        Vector2 max = Vector2.zero;

        foreach (Bounds window in _visible)
        {
            Vector3 size = window.extents;

            for (int i = 0; i < 8; i++)
            {
                Vector3 corner = window.center + new Vector3((i & 1) == 0 ? size.x : -size.x,
                    (i & 2) == 0 ? size.y : -size.y, (i & 4) == 0 ? size.z : -size.z);
                Vector3 point = source.WorldToViewportPoint(corner);

                if (point.z <= 0) return view;

                point.y = 1f - point.y;
                min = Vector2.Min(min, point);
                max = Vector2.Max(max, point);
            }
        }

        // 수면 셰이더의 반사 좌표 변위와 가장자리 필터링을 포함한다.
        Vector2 padding = new Vector2(.03f, .09f);
        min = Vector2.Max(Vector2.zero, min - padding);
        max = Vector2.Min(Vector2.one, max + padding);
        Vector2 span = max - min;

        if (span.x <= 0f || span.y <= 0f) return view;

        Matrix4x4 crop = Matrix4x4.identity;
        crop.m00 = 1f / span.x;
        crop.m11 = 1f / span.y;
        crop.m03 = (1f - min.x - max.x) / span.x;
        crop.m13 = (1f - min.y - max.y) / span.y;

        return crop * view;
    }

    internal void Restore()
    {
        foreach (Renderer target in _hidden)
        {
            if (target != null) target.forceRenderingOff = false;
        }

        _hidden.Clear();
    }
}
