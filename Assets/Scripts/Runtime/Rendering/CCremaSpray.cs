using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

internal static class CCremaSpray
{
    private const int _DROPS = 24;
    private const int _AMBIENT_DROPS = 12;

    internal static void SetDrops(Material material)
    {
        Vector4[] motion = new Vector4[_DROPS];
        Vector4[] shape = new Vector4[_DROPS];
        long seed = 137;

        for (int i = 0; i < _DROPS; i++)
        {
            motion[i] = new Vector4(Next() * 0.045f, 0.83f + Next() * 1.35f, Next() * 0.41f, 1.16f + Next() * 1.49f);
            bool fine = i % 3 != 0;
            float radius = fine ? 0.009f + Next() * 0.01f : 0.024f + Next() * 0.015f;
            float phase = Next() * Mathf.PI * 2f;
            float stretch = fine ? 1.2f + Next() * 2f : 0.54f + Next() * 0.69f;
            shape[i] = new Vector4(radius, phase, stretch, 0f);
        }

        material.SetVectorArray("_DropMotion", motion);
        material.SetVectorArray("_DropShape", shape);

        float Next()
        {
            seed = seed * 16807 % 2147483647;

            return seed / 2147483647f;
        }
    }

    internal static Mesh BuildMesh(int segments, out SubMeshDescriptor[] ranges)
    {
        List<Vector3> vertices = new List<Vector3>();
        List<Vector2> uv = new List<Vector2>();
        List<int> triangles = new List<int>();

        ranges = new SubMeshDescriptor[segments + 1];

        for (int i = segments - 1; i >= 0; i--)
        {
            ranges[i + 1] = new SubMeshDescriptor(triangles.Count, 0) { firstVertex = vertices.Count };

            for (int side = -1; side <= 1; side += 2)
            {
                AddStrip(i, 0, side, 44);
                AddStrip(i, 1, side, 34);
                AddStrip(i, 2, side, 24);
                AddStrip(i, 3, side, 20);
            }

            for (int j = 0; j < _DROPS; j++)
            {
                AddStrip(i, 4, j, 1);
            }
        }

        ranges[0] = new SubMeshDescriptor(triangles.Count, 0) { firstVertex = vertices.Count };

        for (int j = 0; j < _AMBIENT_DROPS; j++)
        {
            AddStrip(0, 5, j, 1);
        }

        Mesh mesh = new Mesh();
        mesh.SetVertices(vertices);
        mesh.SetUVs(0, uv);
        mesh.SetTriangles(triangles, 0, false);
        mesh.bounds = new Bounds(Vector3.zero, new Vector3(3.4f, 1.2f, 3.4f));

        for (int i = 0; i < ranges.Length; i++)
        {
            ranges[i].indexCount = triangles.Count - ranges[i].indexStart;
            ranges[i].vertexCount = vertices.Count - ranges[i].firstVertex;
            ranges[i].bounds = mesh.bounds;
        }

        return mesh;

        void AddStrip(int segment, int kind, int index, int length)
        {
            int width = kind >= 4 ? 1 : 4;
            Vector3 id = new Vector3(segment, kind, index);

            for (int x = 0; x <= length; x++)
            {
                for (int y = 0; y <= width; y++)
                {
                    int next = vertices.Count;
                    vertices.Add(id);
                    uv.Add(new Vector2((float)x / length, (float)y / width));

                    if (x == 0 || y == 0) continue;

                    triangles.Add(next - width - 2);
                    triangles.Add(next - 1);
                    triangles.Add(next);
                    triangles.Add(next - width - 2);
                    triangles.Add(next);
                    triangles.Add(next - width - 1);
                }
            }
        }
    }
}
