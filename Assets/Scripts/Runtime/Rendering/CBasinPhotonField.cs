using UnityEngine;
using UnityEngine.Rendering;

internal sealed class CBasinPhotonField
{
    private const float _BASIN_DEPTH = 0.823f;
    private const float _GRID_WIDTH = 3.23f;
    private const int _TEXTURE_SIZE = 384;
    private const int _GRID_CELLS = 128;
    private readonly Mesh _grid;
    private readonly Material _material;
    private readonly RenderTexture _field;
    private readonly RenderTexture _samples;
    private readonly CommandBuffer _commands;
    private static readonly int WaveClockId = Shader.PropertyToID("_WaveClock");

    internal CBasinPhotonField(Shader shader, Texture waves)
    {
        _material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
        _material.SetTexture("_SurfaceWaves", waves);
        _grid = BuildGrid();

        var desc = new RenderTextureDescriptor(_TEXTURE_SIZE, _TEXTURE_SIZE, RenderTextureFormat.ARGB32, 0);
        desc.sRGB = false;
        desc.msaaSamples = 2;
        desc.msaaSamples = SystemInfo.GetRenderTextureSupportedMSAASampleCount(desc);

        if (desc.msaaSamples > 1)
        {
            desc.bindMS = true;
            _samples = MakeTarget(desc);
        }

        desc.bindMS = false;
        desc.msaaSamples = 1;
        desc.useMipMap = true;
        desc.autoGenerateMips = false;
        _field = MakeTarget(desc);

        _commands = new CommandBuffer { name = "Basin refracted light" };
        _commands.SetRenderTarget(_samples ? _samples : _field);
        _commands.ClearRenderTarget(false, true, Color.clear);
        AddDepth(_BASIN_DEPTH, 1.331f, new Vector4(1, 0, 0, 0));
        AddDepth(_BASIN_DEPTH, 1.334f, new Vector4(0, 1, 0, 0));
        AddDepth(_BASIN_DEPTH, 1.338f, new Vector4(0, 0, 1, 0));
        AddDepth(_BASIN_DEPTH * 0.5f, 1.333f, new Vector4(0, 0, 0, 1));

        if (_samples) _commands.ResolveAntiAliasedSurface(_samples, _field);
        _commands.GenerateMips(_field);
    }

    private static RenderTexture MakeTarget(RenderTextureDescriptor desc)
    {
        var target = new RenderTexture(desc)
        {
            name = "Basin light",
            hideFlags = HideFlags.HideAndDontSave,
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Trilinear
        };

        target.Create();

        return target;
    }

    private void AddDepth(float depth, float refractiveIndex, Vector4 band)
    {
        var properties = new MaterialPropertyBlock();
        properties.SetFloat("_Depth", depth);
        properties.SetFloat("_IOR", refractiveIndex);
        properties.SetVector("_Band", band);
        _commands.DrawMesh(_grid, Matrix4x4.identity, _material, 0, 0, properties);
    }

    private static Mesh BuildGrid()
    {
        const int stride = _GRID_CELLS + 1;
        var vertices = new Vector3[stride * stride];
        var indices = new int[_GRID_CELLS * _GRID_CELLS * 6];
        const float sunY = 0.615821f;
        float reach = (_BASIN_DEPTH + 0.12f) / Mathf.Sqrt(1.333f * 1.333f - 1f + sunY * sunY);
        Vector2 shift = reach * new Vector2(-0.526847f, -0.585830f);
        Vector2 size = new Vector2(_GRID_WIDTH + Mathf.Abs(shift.x), _GRID_WIDTH + Mathf.Abs(shift.y));
        int index = 0;

        for (int y = 0; y <= _GRID_CELLS; ++y)
        {
            for (int x = 0; x <= _GRID_CELLS; ++x)
            {
                int a = y * stride + x;
                Vector2 uv = new Vector2((float)x / _GRID_CELLS - 0.5f, 0.5f - (float)y / _GRID_CELLS);
                vertices[a] = shift * 0.5f + Vector2.Scale(size, uv);

                if (x == _GRID_CELLS || y == _GRID_CELLS) continue;

                int b = a + stride;
                int c = b + 1;
                int d = a + 1;
                indices[index++] = a;
                indices[index++] = b;
                indices[index++] = d;
                indices[index++] = b;
                indices[index++] = c;
                indices[index++] = d;
            }
        }

        var grid = new Mesh { name = "Basin photon grid", hideFlags = HideFlags.HideAndDontSave };
        grid.vertices = vertices;
        grid.triangles = indices;
        grid.UploadMeshData(true);

        return grid;
    }

    internal RenderTexture Render(float clock)
    {
        _material.SetFloat(WaveClockId, clock);
        Graphics.ExecuteCommandBuffer(_commands);

        return _field;
    }

    internal void Dispose()
    {
        _commands.Release();
        DestroyResource(_material);
        DestroyResource(_grid);
        _field.Release();
        DestroyResource(_field);

        if (_samples)
        {
            _samples.Release();
            DestroyResource(_samples);
        }
    }

    private static void DestroyResource(Object resource)
    {
        if (Application.isPlaying) Object.Destroy(resource);
        else Object.DestroyImmediate(resource);
    }
}
