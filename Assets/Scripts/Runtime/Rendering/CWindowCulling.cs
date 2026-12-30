using System.Collections.Generic;
using UnityEngine;

internal class CWindowCulling
{
    private readonly Transform _exteriorRoot;
    private readonly Renderer[] _exterior;
    private readonly Renderer _entrance;
    private readonly Bounds[] _panes;
    private readonly List<Renderer> _windows = new List<Renderer>();
    private readonly List<Renderer> _hidden = new List<Renderer>();
    private readonly List<Bounds> _visible = new List<Bounds>();
    private readonly Plane[] _planes = new Plane[6];
    private Vector3 _eye;
    private Rect _viewport;

    internal CWindowCulling(Transform exterior, Transform room, Material glass,
        Material entrance, Renderer entranceFrame, Bounds[] panes)
    {
        _exteriorRoot = exterior;
        _exterior = exterior.GetComponentsInChildren<Renderer>(true);
        _entrance = entranceFrame;
        _panes = panes;
        var materials = new List<Material>();

        foreach (MeshRenderer target in room.GetComponentsInChildren<MeshRenderer>(true))
        {
            target.GetSharedMaterials(materials);

            if (materials.Contains(glass)) _windows.Add(target);

            if (entranceFrame == null && entrance != null && materials.Contains(entrance)) _entrance = target;
        }
    }

    internal void Cull(Camera camera)
    {
        _visible.Clear();
        _viewport = default;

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

            if (_panes == null || _panes.Length == 0) AddWindow(window.bounds);
        }

        if (_panes != null)
        {
            foreach (Bounds pane in _panes) AddWindow(pane);
        }

        if (_entrance != null)
        {
            Bounds door = _entrance.bounds;
            door.Encapsulate(new Vector3(door.center.x, _entrance.transform.position.y, door.center.z));
            door.Expand(Vector3.one);

            if (GeometryUtility.TestPlanesAABB(_planes, door)) _visible.Add(door);
        }

        _viewport = GetViewport(camera);

        foreach (Renderer target in _exterior)
        {
            if (target == null || target.forceRenderingOff || !target.enabled) continue;

            Bounds bounds = target.bounds;

            if (!GeometryUtility.TestPlanesAABB(_planes, bounds) || InView(bounds)) continue;

            target.forceRenderingOff = true;
            _hidden.Add(target);
        }
    }

    private void AddWindow(Bounds bounds)
    {
        bounds.Expand(.2f);

        if (GeometryUtility.TestPlanesAABB(_planes, bounds)) _visible.Add(bounds);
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

    private Rect GetViewport(Camera source)
    {
        if (_visible.Count == 0) return default;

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

                if (point.z <= source.nearClipPlane) return default;

                min = Vector2.Min(min, point);
                max = Vector2.Max(max, point);
            }
        }

        return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
    }

    internal bool IsExterior(Renderer target) => target.transform.IsChildOf(_exteriorRoot);

    internal Rect GetPixelRect(int width, int height)
    {
        if (_viewport.width <= 0f || _viewport.height <= 0f) return default;

        const int PADDING = 4;
        float left = Mathf.Max(0, Mathf.Floor(_viewport.xMin * width) - PADDING);
        float right = Mathf.Min(width, Mathf.Ceil(_viewport.xMax * width) + PADDING);
        float top = Mathf.Min(height, Mathf.Ceil(_viewport.yMax * height) + PADDING);

        return Rect.MinMaxRect(left, 0f, right, top);
    }

    internal Matrix4x4 ReflectionCulling(Camera mirror)
    {
        Matrix4x4 view = mirror.projectionMatrix * mirror.worldToCameraMatrix;

        if (_viewport.width <= 0f || _viewport.height <= 0f) return view;

        Vector2 min = new Vector2(_viewport.xMin, 1f - _viewport.yMax);
        Vector2 max = new Vector2(_viewport.xMax, 1f - _viewport.yMin);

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

    internal void SetHidden(bool hidden)
    {
        foreach (Renderer target in _hidden)
        {
            if (target != null) target.forceRenderingOff = hidden;
        }
    }

    internal void Restore()
    {
        SetHidden(false);
        _hidden.Clear();
    }
}
