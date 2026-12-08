using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

public class COtterOutlineImporter : AssetPostprocessor
{
    public override uint GetVersion() => 3;

    private void OnPostprocessModel(GameObject root)
    {
        if (assetImporter.userData != "OtterOutline") return;

        foreach (SkinnedMeshRenderer renderer in root.GetComponentsInChildren<SkinnedMeshRenderer>())
        {
            bool head = renderer.name.StartsWith("Otter_Head");

            if (!head && renderer.name != "Otter_Body") continue;

            Mesh mesh = renderer.sharedMesh;
            Vector3[] points = mesh.vertices;
            Vector3[] normals = mesh.normals;
            float scale = Mathf.Abs(renderer.transform.lossyScale.x);
            Vector3[] line = AverageNormals(points, normals, 0.02f / scale);
            Vector3[] wide = AverageNormals(points, normals, 0.09f / scale);
            Vector3 headCenter = root.transform.TransformPoint(new Vector3(0f, 1.5f, 0.015f));
            Vector3 center = renderer.transform.InverseTransformPoint(headCenter);
            var colors = new Color32[points.Length];
            var tangents = new Vector4[points.Length];
            var sphere = new Vector3[points.Length];
            var delta = new Vector3[points.Length];

            if (mesh.blendShapeCount > 0) mesh.GetBlendShapeFrameVertices(0, 0, delta, null, null);

            for (int i = 0; i < points.Length; i++)
            {
                Vector3 n = normals[i].normalized;
                Vector3 t = Vector3.Cross(Mathf.Abs(n.y) < 0.9f ? Vector3.up : Vector3.right, n).normalized;
                Vector3 b = Vector3.Cross(n, t);
                Vector3 ToFrame(Vector3 d) => new Vector3(Vector3.Dot(d, t), Vector3.Dot(d, b), Vector3.Dot(d, n));
                tangents[i] = new Vector4(t.x, t.y, t.z, 1f);
                Vector3 ink = ToFrame(line[i]) * 0.5f + Vector3.one * 0.5f;
                float lid = Mathf.InverseLerp(0.0005f, 0.004f, delta[i].magnitude * scale);
                colors[i] = new Color(ink.x, ink.y, ink.z, 1f - Mathf.SmoothStep(0f, 1f, lid));
                wide[i] = ToFrame(wide[i]);
                sphere[i] = ToFrame((points[i] - center).normalized);
            }

            mesh.tangents = tangents;
            mesh.colors32 = colors;
            mesh.SetUVs(2, wide);
            mesh.SetUVs(3, sphere);
        }
    }

    private static Vector3[] AverageNormals(Vector3[] points, Vector3[] normals, float radius)
    {
        var grid = new Dictionary<Vector3Int, List<int>>();

        for (int i = 0; i < points.Length; i++)
        {
            var key = Vector3Int.FloorToInt(points[i] / radius);

            if (!grid.TryGetValue(key, out var group))
            {
                group = new List<int>();
                grid.Add(key, group);
            }

            group.Add(i);
        }

        var result = new Vector3[points.Length];

        for (int i = 0; i < points.Length; i++)
        {
            Vector3 sum = Vector3.zero;
            var key = Vector3Int.FloorToInt(points[i] / radius);

            for (int x = -1; x <= 1; x++)
            for (int y = -1; y <= 1; y++)
            for (int z = -1; z <= 1; z++)
            {
                if (!grid.TryGetValue(key + new Vector3Int(x, y, z), out var group)) continue;

                foreach (int j in group)
                {
                    float w = 1f - (points[j] - points[i]).sqrMagnitude / (radius * radius);

                    if (w > 0f) sum += normals[j] * w;
                }
            }

            result[i] = sum.sqrMagnitude > 0f ? sum.normalized : normals[i];
        }

        return result;
    }
}
