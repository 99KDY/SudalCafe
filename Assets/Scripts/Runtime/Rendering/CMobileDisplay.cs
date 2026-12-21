using UnityEngine;

public static class CMobileDisplay
{
    private const int _TARGET_FRAME_RATE = 60;
    private const int _MAX_PIXELS = 1600 * 900;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Apply()
    {
        if (!Application.isMobilePlatform) return;

        Application.targetFrameRate = _TARGET_FRAME_RATE;
        int width = Screen.width;
        int height = Screen.height;
        int pixels = width * height;

        if (pixels <= _MAX_PIXELS) return;

        float scale = Mathf.Sqrt((float)_MAX_PIXELS / pixels);
        Screen.SetResolution(Mathf.RoundToInt(width * scale), Mathf.RoundToInt(height * scale), Screen.fullScreen);
    }
}
