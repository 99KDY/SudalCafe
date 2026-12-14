using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class CAudioSettingsUI : MonoBehaviour
{
    [SerializeField] private Button _openButton;
    [SerializeField] private Button _closeButton;
    [SerializeField] private GameObject _modal;
    [SerializeField] private Slider _bgmSlider;
    [SerializeField] private Slider _seSlider;
    [SerializeField] private TextMeshProUGUI _bgmPercent;
    [SerializeField] private TextMeshProUGUI _sePercent;

    private static CAudioSettingsUI _current;
    private CSoundManager _soundManager;
    private CShootingManager _shooting;
    private int _closedFrame = -1;

    public static bool BlocksGameplayInput => _current != null
        && (_current._modal.activeInHierarchy || _current._closedFrame == Time.frameCount);

    public static bool IsOverEntry(Vector2 screenPosition) => _current != null
        && _current._openButton.isActiveAndEnabled
        && RectTransformUtility.RectangleContainsScreenPoint((RectTransform)_current._openButton.transform, screenPosition);

    private void Awake()
    {
        _current = this;
        if (_openButton is CSettingsEntryButton entry) entry.ApplyCafeStyle();
        ((RectTransform)_openButton.transform).localScale *= 1.33f;
        ((RectTransform)_closeButton.transform).localScale *= 1.33f;
        _openButton.onClick.AddListener(Open);
        _closeButton.onClick.AddListener(Close);
        _bgmSlider.onValueChanged.AddListener(UpdateBgmPercent);
        _seSlider.onValueChanged.AddListener(UpdateSePercent);
    }

    private void LateUpdate()
    {
        if (!UnityEngine.Device.Application.isMobilePlatform) return;

        Rect safe = UnityEngine.Device.Screen.safeArea;
        float width = UnityEngine.Device.Screen.width;
        float height = UnityEngine.Device.Screen.height;
        if (width <= 0f || height <= 0f || safe.width <= 0f) return;

        var entry = (RectTransform)_openButton.transform;
        entry.anchorMin = entry.anchorMax = new Vector2(safe.xMin / width, safe.yMax / height);
        entry.anchoredPosition = new Vector2(26f, -26f);
    }

    public void Bind(CShootingManager shooting)
    {
        _shooting = shooting;
        _soundManager = CSoundManager.Instance;
        if (_soundManager != null) _soundManager.BindVolumeSliders(_bgmSlider, _seSlider);
        RefreshPercentages();
    }

    public void SetEntryVisible(bool visible) => _openButton.gameObject.SetActive(visible);

    private void Open()
    {
        if (_soundManager == null || _modal.activeSelf) return;

        if (_shooting != null) _shooting.CancelGameplayInput();
        RefreshPercentages();
        _openButton.gameObject.SetActive(false);
        _modal.SetActive(true);
        if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(_bgmSlider.gameObject);
    }

    private void RefreshPercentages()
    {
        UpdateBgmPercent(_bgmSlider.value);
        UpdateSePercent(_seSlider.value);
    }

    private void UpdateBgmPercent(float value) => SetPercent(_bgmPercent, value);
    private void UpdateSePercent(float value) => SetPercent(_sePercent, value);

    private static void SetPercent(TextMeshProUGUI label, float value)
    {
        if (label != null) label.text = Mathf.RoundToInt(value * 100f) + "%";
    }

    private void Close()
    {
        if (!_modal.activeSelf) return;

        _closedFrame = Time.frameCount;
        _modal.SetActive(false);
        _openButton.gameObject.SetActive(true);
        if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(_openButton.gameObject);
        if (_soundManager != null) _soundManager.SaveVolumePreferences();
    }

    private void OnDestroy()
    {
        if (_current == this) _current = null;
        if (_soundManager == null) return;

        _soundManager.UnbindVolumeSliders(_bgmSlider, _seSlider);
        _soundManager.SaveVolumePreferences();
    }
}
