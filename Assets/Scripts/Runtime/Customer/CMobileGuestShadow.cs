using UnityEngine;
using UnityEngine.Rendering;

internal static class CMobileGuestShadow
{
    private static Mesh _mesh;
    private static Material _material;

    public static void Install(Transform guest)
    {
        if (_material == null)
        {
            Shader shader = Resources.Load<Shader>("Shaders/MobileGuestFootShadow");
            if (shader == null || !shader.isSupported) return;
            _material = new Material(shader) { name = "Mobile guest foot shadow" };
        }

        Renderer[] guestRenderers = guest.GetComponentsInChildren<Renderer>(true);
        var shadow = new GameObject("Mobile Foot Shadow");
        shadow.layer = guest.gameObject.layer;
        shadow.transform.SetParent(guest, false);
        shadow.transform.localPosition = new Vector3(0f, 0.016f, 0f);
        shadow.AddComponent<MeshFilter>().sharedMesh = GetMesh();
        var blob = shadow.AddComponent<MeshRenderer>();
        blob.sharedMaterial = _material;
        blob.shadowCastingMode = ShadowCastingMode.Off;
        blob.receiveShadows = false;
        blob.lightProbeUsage = LightProbeUsage.Off;
        blob.reflectionProbeUsage = ReflectionProbeUsage.Off;

        foreach (Renderer renderer in guestRenderers)
        {
            if (renderer.shadowCastingMode != ShadowCastingMode.ShadowsOnly)
                renderer.shadowCastingMode = ShadowCastingMode.Off;
        }
    }

    private static Mesh GetMesh()
    {
        if (_mesh != null) return _mesh;
        _mesh = new Mesh
        {
            name = "Mobile guest shadow quad",
            vertices = new[]
            {
                new Vector3(-0.48f, 0f, -0.38f), new Vector3(0.48f, 0f, -0.38f),
                new Vector3(-0.48f, 0f, 0.38f), new Vector3(0.48f, 0f, 0.38f)
            },
            uv = new[] { Vector2.zero, Vector2.right, Vector2.up, Vector2.one },
            triangles = new[] { 0, 2, 1, 1, 2, 3 }
        };
        _mesh.UploadMeshData(true);
        return _mesh;
    }
}
