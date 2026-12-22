using UnityEngine;
using UnityEngine.UI;

// Draw only the unsafe strips, above the scene and every gameplay canvas.
// Keeping the game camera's projection intact preserves existing world/UI raycasts.
[DefaultExecutionOrder(-1000)]
internal sealed class CSafeAreaMask : MonoBehaviour
{
    private const string SafeAreaPref = "SudalCafe.Graphics.SafeArea";
    private static readonly Rect FullArea = new Rect(0f, 0f, 1f, 1f);
    private static CSafeAreaMask _instance;

    internal static bool Enabled { get; private set; } = true;
    private Rect _lastArea = new Rect(-1f, -1f, 0f, 0f);
    private Canvas _canvas;
    private RectTransform[] _bars;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Initialize()
    {
        Enabled = PlayerPrefs.GetInt(SafeAreaPref, 1) != 0;
        var root = new GameObject(nameof(CSafeAreaMask));
        DontDestroyOnLoad(root);
        root.AddComponent<CSafeAreaMask>();
    }

    internal static void SetEnabled(bool enabled)
    {
        if (!UnityEngine.Device.Application.isMobilePlatform || Enabled == enabled) return;
        Enabled = enabled;
        PlayerPrefs.SetInt(SafeAreaPref, enabled ? 1 : 0);
        PlayerPrefs.Save();
        if (_instance != null) _instance.Update();
    }

    // Device.Screen also describes the simulated device in the Unity Editor.
    private static Rect GetNormalizedArea()
    {
        if (!Enabled || !UnityEngine.Device.Application.isMobilePlatform)
            return FullArea;

        float width = UnityEngine.Device.Screen.width;
        float height = UnityEngine.Device.Screen.height;
        Rect safe = UnityEngine.Device.Screen.safeArea;
        if (width <= 0f || height <= 0f || safe.width <= 0f || safe.height <= 0f)
            return FullArea;

        return Rect.MinMaxRect(
            Mathf.Clamp01(safe.xMin / width), Mathf.Clamp01(safe.yMin / height),
            Mathf.Clamp01(safe.xMax / width), Mathf.Clamp01(safe.yMax / height));
    }

    // Input System positions use the real game-view pixel coordinates.
    internal static Rect GetScreenSafeArea()
    {
        Rect area = GetNormalizedArea();
        return Rect.MinMaxRect(area.xMin * Screen.width, area.yMin * Screen.height,
            area.xMax * Screen.width, area.yMax * Screen.height);
    }

    internal static bool Contains(Vector2 point)
        => !UnityEngine.Device.Application.isMobilePlatform || GetScreenSafeArea().Contains(point);

    private void Awake()
    {
        _instance = this;
        Update();
    }

    private void OnDestroy()
    {
        if (_instance == this) _instance = null;
    }

    private void Update()
    {
        Rect area = GetNormalizedArea();
        if (area == _lastArea) return;
        _lastArea = area;

        if (area == FullArea)
        {
            if (_canvas != null) _canvas.gameObject.SetActive(false);
            return;
        }

        if (_canvas == null) CreateCanvas();
        _canvas.gameObject.SetActive(true);

        // No overlaps: the side strips cover full height, top/bottom cover the middle.
        SetBar(_bars[0], 0f, 0f, area.xMin, 1f);
        SetBar(_bars[1], area.xMax, 0f, 1f, 1f);
        SetBar(_bars[2], area.xMin, 0f, area.xMax, area.yMin);
        SetBar(_bars[3], area.xMin, area.yMax, area.xMax, 1f);
    }

    private void CreateCanvas()
    {
        var overlay = new GameObject("Safe Area Blackout", typeof(RectTransform), typeof(Canvas),
            typeof(GraphicRaycaster));
        overlay.transform.SetParent(transform, false);
        _canvas = overlay.GetComponent<Canvas>();
        _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        _canvas.sortingOrder = short.MaxValue;

        _bars = new RectTransform[4];
        string[] names = { "Left", "Right", "Bottom", "Top" };
        for (int i = 0; i < _bars.Length; ++i)
        {
            var image = new GameObject(names[i], typeof(Image)).GetComponent<Image>();
            image.rectTransform.SetParent(overlay.transform, false);
            image.color = Color.black;
            // Masked strips are not interactive; block other GraphicRaycasters too.
            image.raycastTarget = true;
            _bars[i] = image.rectTransform;
        }
    }

    private static void SetBar(RectTransform bar, float xMin, float yMin, float xMax, float yMax)
    {
        bar.gameObject.SetActive(xMax > xMin && yMax > yMin);
        bar.anchorMin = new Vector2(xMin, yMin);
        bar.anchorMax = new Vector2(xMax, yMax);
        bar.offsetMin = bar.offsetMax = Vector2.zero;
    }
}
