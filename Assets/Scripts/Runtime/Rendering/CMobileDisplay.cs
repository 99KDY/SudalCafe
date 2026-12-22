using UnityEngine;
using UnityEngine.Rendering;

public sealed class CMobileDisplay : MonoBehaviour
{
    private const int _TARGET_FRAME_RATE = 60;
    private const int _MAX_PIXELS = 1600 * 900;
    private const string _LIGHTWEIGHT_3D_PREF = "SudalCafe.Graphics.Lightweight3D";
    private const float _LIGHTWEIGHT_3D_SCALE = .85f;

    private Vector2Int _displaySize;

    public static bool SupportsLightweight3D => Application.isMobilePlatform &&
        (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Vulkan ||
         SystemInfo.graphicsDeviceType == GraphicsDeviceType.Metal);

    public static bool Lightweight3DEnabled { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Apply()
    {
        Lightweight3DEnabled = false;
        if (!Application.isMobilePlatform) return;

        Application.targetFrameRate = _TARGET_FRAME_RATE;
        if (SupportsLightweight3D) ApplyLightweight3D(PlayerPrefs.GetInt(_LIGHTWEIGHT_3D_PREF, 0) != 0);
        var watcher = new GameObject(nameof(CMobileDisplay)).AddComponent<CMobileDisplay>();
        DontDestroyOnLoad(watcher.gameObject);
        watcher.Update();
    }

    private void Update()
    {
        // Use the native display size, not Screen.width/height, which can be scaled already.
        Display display = Display.main;
        int width = display.systemWidth;
        int height = display.systemHeight;
        if (width <= 0 || height <= 0) return;

        if (_displaySize.x == width && _displaySize.y == height) return;
        _displaySize = new Vector2Int(width, height);

        if (Application.platform == RuntimePlatform.Android)
            Screen.orientation = ScreenOrientation.AutoRotation;

        Vector2Int resolution = GetTargetResolution(width, height);
        if (Screen.width == resolution.x && Screen.height == resolution.y) return;

        Screen.SetResolution(resolution.x, resolution.y, Screen.fullScreen);
    }

    private static Vector2Int GetTargetResolution(int width, int height)
    {
        long pixels = (long)width * height;
        if (pixels <= _MAX_PIXELS) return new Vector2Int(width, height);

        float scale = Mathf.Sqrt((float)_MAX_PIXELS / pixels);
        return new Vector2Int(Mathf.Max(1, Mathf.RoundToInt(width * scale)),
            Mathf.Max(1, Mathf.RoundToInt(height * scale)));
    }

    public static void SetLightweight3DEnabled(bool enabled)
    {
        if (!SupportsLightweight3D) return;
        ApplyLightweight3D(enabled);
        PlayerPrefs.SetInt(_LIGHTWEIGHT_3D_PREF, enabled ? 1 : 0);
        PlayerPrefs.Save();
    }

    private static void ApplyLightweight3D(bool enabled)
    {
        Lightweight3DEnabled = enabled;
        float scale = enabled ? _LIGHTWEIGHT_3D_SCALE : 1f;
        ScalableBufferManager.ResizeBuffers(scale, scale);
    }
}
