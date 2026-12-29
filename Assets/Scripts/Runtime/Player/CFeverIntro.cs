using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Video;

public class CFeverIntro : MonoBehaviour
{
    [SerializeField] private VideoPlayer _video;
    [SerializeField] private CanvasGroup _overlay;
    [SerializeField] private RawImage _picture;
    [SerializeField] private CShootingManager _shooting;

    private const float _FADE_IN = 0.09f;
    private const float _FADE_OUT = 0.12f;
    private const float _LOAD_LIMIT = 2f;
    private const float _PREPARE_CHARGE = 0.7f;

    private static CFeverIntro _current;
    private Camera _coveredCamera;
    private double _lastStart = -1d;
    private double _stopAt;
    private float _previousScale;
    private bool _preparing;
    private bool _prepareNext;
    private bool _preparedOnCharge;

    public static bool IsPlaying => _current != null;
    public bool IsPreparing => _preparing && !_video.isPrepared;

    internal static bool IsViewCovered(GameObject target)
    {
        return _current != null && _current._coveredCamera != null && _current.gameObject.scene == target.scene
            && Camera.allCamerasCount == 0;
    }

    public void PrepareForFever()
    {
        if (!isActiveAndEnabled || !_video.isActiveAndEnabled || _video.clip == null
            || _video.isPrepared || IsPlaying || _preparing) return;
        _preparing = true;
        _video.Prepare();
    }

    public void CancelPreparation()
    {
        if (!IsPreparing) return;
        _preparing = false;
        _video.Stop();
    }

    private void PrepareNextFever(CGameManager game)
    {
        if (game == null || !game.IsTakingOrders)
        {
            _prepareNext = false;

            if (_preparedOnCharge) ReleaseNextFever();

            return;
        }

        if (_preparedOnCharge)
        {
            if (IsPreparing && Time.realtimeSinceStartupAsDouble >= _stopAt) ReleaseNextFever();

            return;
        }

        if (game.FeverProgress < _PREPARE_CHARGE) return;

        _prepareNext = false;
        _stopAt = Time.realtimeSinceStartupAsDouble + _LOAD_LIMIT;
        PrepareForFever();
        _preparedOnCharge = _preparing || _video.isPrepared;
    }

    private void ReleaseNextFever()
    {
        if (_preparedOnCharge && _video.isPrepared) _video.Stop();

        _preparedOnCharge = false;
        CancelPreparation();
    }

    private void OnVideoPrepared(VideoPlayer video) => _preparing = false;

    private void OnEnable()
    {
        _video.prepareCompleted += OnVideoPrepared;
        _video.errorReceived += OnVideoError;
        _video.loopPointReached += OnVideoEnd;
    }

    private void OnDisable()
    {
        if (_preparedOnCharge) _prepareNext = true;

        ReleaseNextFever();
        _video.prepareCompleted -= OnVideoPrepared;
        _video.errorReceived -= OnVideoError;
        _video.loopPointReached -= OnVideoEnd;
        Finish();
    }

    private void LateUpdate()
    {
        CGameManager game = CGameManager.Instance;
        bool active = game != null && game.IsFeverActive;

        if (_current == this)
        {
            if (!active) Finish();

            return;
        }

        if (!active)
        {
            if (_prepareNext || _preparedOnCharge) PrepareNextFever(game);

            return;
        }

        if (IsPlaying || _lastStart == game.FeverStartedAt || Time.timeScale <= 0f) return;

        _lastStart = game.FeverStartedAt;
        _preparedOnCharge = false;

        if (!_video.isActiveAndEnabled || _video.clip == null) return;

        if (_shooting.isActiveAndEnabled) _shooting.CancelGameplayInput();

        _previousScale = Time.timeScale;
        Time.timeScale = 0f;
        _current = this;
        _overlay.alpha = 0f;
        _overlay.gameObject.SetActive(true);
        _stopAt = Time.realtimeSinceStartupAsDouble + _LOAD_LIMIT;
        _video.Play();
    }

    private void Update()
    {
        if (_current == this) UpdatePicture();
    }

    private void UpdatePicture()
    {
        if (Time.realtimeSinceStartupAsDouble >= _stopAt || !_video.isActiveAndEnabled || _video.clip == null
            || !_overlay.isActiveAndEnabled || !_picture.isActiveAndEnabled)
        {
            Finish();

            return;
        }

        Texture frame = _video.isPrepared && _video.frame >= 0 ? _video.texture : null;

        if (frame == null)
        {
            RestoreCamera();

            return;
        }

        if (_picture.texture == null)
            _stopAt = Time.realtimeSinceStartupAsDouble + _video.clip.length + _LOAD_LIMIT;

        if (_picture.texture != frame) _picture.texture = frame;

        float time = (float)_video.time;
        float remaining = (float)_video.clip.length - time;
        _overlay.alpha = Mathf.SmoothStep(0f, 1f, Mathf.Min(time / _FADE_IN, remaining / _FADE_OUT));

        UpdateCamera();
    }

    private void UpdateCamera()
    {
        Canvas canvas = _picture.canvas;

        if (_overlay.alpha < 1f || canvas == null || !canvas.isActiveAndEnabled
            || canvas.renderMode != RenderMode.ScreenSpaceOverlay)
        {
            RestoreCamera();

            return;
        }

        if (_coveredCamera != null || Camera.allCamerasCount != 1) return;

        Camera camera = Camera.main;

        if (camera == null || camera.gameObject.scene != gameObject.scene || camera.targetTexture != null
            || camera.targetDisplay != canvas.targetDisplay || !camera.TryGetComponent(out CScreenFinish _)) return;

        _coveredCamera = camera;
        camera.enabled = false;
    }

    private void RestoreCamera()
    {
        if (_coveredCamera == null) return;

        _coveredCamera.enabled = true;
        _coveredCamera = null;
    }

    private void OnApplicationPause(bool paused)
    {
        if (paused) RestoreCamera();
    }

    private void OnVideoEnd(VideoPlayer video) => Finish();

    private void OnVideoError(VideoPlayer video, string message)
    {
        _preparing = false;
        _preparedOnCharge = false;
        Debug.LogWarning(message, this);
        Finish();
    }

    private void Finish()
    {
        if (_current != this) return;

        RestoreCamera();
        _current = null;
        _preparing = false;
        _prepareNext = true;

        if (Time.timeScale == 0f) Time.timeScale = _previousScale;

        _overlay.gameObject.SetActive(false);
        _picture.texture = null;
        _video.Stop();
    }
}
