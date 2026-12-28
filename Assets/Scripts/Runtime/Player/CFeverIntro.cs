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

    private static CFeverIntro _current;
    private double _lastStart = -1d;
    private double _stopAt;
    private float _previousScale;
    private bool _preparing;

    public static bool IsPlaying => _current != null;
    public bool IsPreparing => _preparing && !_video.isPrepared;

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

    private void OnVideoPrepared(VideoPlayer video) => _preparing = false;

    private void OnEnable()
    {
        _video.prepareCompleted += OnVideoPrepared;
        _video.errorReceived += OnVideoError;
        _video.loopPointReached += OnVideoEnd;
    }

    private void OnDisable()
    {
        CancelPreparation();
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
            if (active) UpdatePicture();

            else Finish();

            return;
        }

        if (!active || IsPlaying || _lastStart == game.FeverStartedAt || Time.timeScale <= 0f) return;

        _lastStart = game.FeverStartedAt;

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

    private void UpdatePicture()
    {
        if (Time.realtimeSinceStartupAsDouble >= _stopAt)
        {
            Finish();

            return;
        }

        if (!_video.isPrepared || _video.frame < 0 || _video.texture == null) return;

        if (_picture.texture == null)
        {
            _picture.texture = _video.texture;
            _stopAt = Time.realtimeSinceStartupAsDouble + _video.clip.length + _LOAD_LIMIT;
        }

        float time = (float)_video.time;
        float remaining = (float)_video.clip.length - time;
        _overlay.alpha = Mathf.SmoothStep(0f, 1f, Mathf.Min(time / _FADE_IN, remaining / _FADE_OUT));
    }

    private void OnVideoEnd(VideoPlayer video) => Finish();

    private void OnVideoError(VideoPlayer video, string message)
    {
        _preparing = false;
        Debug.LogWarning(message, this);
        Finish();
    }

    private void Finish()
    {
        if (_current != this) return;

        _current = null;
        _preparing = false;

        if (Time.timeScale == 0f) Time.timeScale = _previousScale;

        _overlay.gameObject.SetActive(false);
        _picture.texture = null;
        _video.Stop();
    }
}
