using UnityEngine;
using UnityEngine.Rendering;

public static class CMobileDisplay
{
    private const int _TARGET_FRAME_RATE = 60;
    private const int _MAX_PIXELS = 1600 * 900;
    private const string _LIGHTWEIGHT_3D_PREF = "SudalCafe.Graphics.Lightweight3D";
    private const float _LIGHTWEIGHT_3D_SCALE = .85f;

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
        int width = Screen.width;
        int height = Screen.height;
        int pixels = width * height;

        if (pixels <= _MAX_PIXELS) return;

        float scale = Mathf.Sqrt((float)_MAX_PIXELS / pixels);
        Screen.SetResolution(Mathf.RoundToInt(width * scale), Mathf.RoundToInt(height * scale), Screen.fullScreen);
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
