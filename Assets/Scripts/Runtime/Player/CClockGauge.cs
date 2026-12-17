using UnityEngine;
using UnityEngine.UI;

// HUD의 남은 시간을 12시 방향에서 시작하는 원형 게이지로 표시.
[RequireComponent(typeof(CanvasRenderer))]
public sealed class CClockGauge : MaskableGraphic
{
    private const int Segments = 64;
    [SerializeField, Range(0f, 1f)] private float _previewFraction = 0.75f;
    [SerializeField] private Color32 _trackColor = new Color32(175, 137, 94, 255);
    private float _fraction;

    public void SetValue(float fraction, Color tint)
    {
        fraction = Mathf.Clamp01(fraction);
        if (color != tint) color = tint;
        if (Mathf.Approximately(_fraction, fraction)) return;
        _fraction = fraction;
        SetVerticesDirty();
    }

    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        Rect rect = rectTransform.rect;
        float radius = Mathf.Min(rect.width, rect.height) * 0.5f;
        AddArc(mesh, rect.center, radius, 1f, _trackColor);
        float fraction = Application.isPlaying ? _fraction : _previewFraction;
        if (fraction > 0f) AddArc(mesh, rect.center, radius, fraction, color);
    }

    private static void AddArc(VertexHelper mesh, Vector2 center, float radius, float fraction, Color32 tint)
    {
        int segments = Mathf.CeilToInt(Segments * fraction);
        int start = mesh.currentVertCount;
        for (int i = 0; i <= segments; i++)
        {
            float angle = Mathf.Min(i / (float)Segments, fraction) * (2f * Mathf.PI);
            Vector2 direction = new Vector2(Mathf.Sin(angle), Mathf.Cos(angle));
            mesh.AddVert(center + direction * radius, tint, Vector2.zero);
            mesh.AddVert(center + direction * radius * 0.72f, tint, Vector2.zero);
            if (i == 0) continue;

            int index = start + 2 * (i - 1);
            mesh.AddTriangle(index, index + 2, index + 1);
            mesh.AddTriangle(index + 2, index + 3, index + 1);
        }
    }
}
