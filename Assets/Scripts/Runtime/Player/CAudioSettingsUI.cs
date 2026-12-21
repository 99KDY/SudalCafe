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
    [SerializeField] private Button[] _bandButtons = System.Array.Empty<Button>();

    [SerializeField] private Toggle _bloomToggle;
    [SerializeField] private RectTransform _bloomSwitchKnob;
    [SerializeField] private TextMeshProUGUI _bloomSwitchState;
    [SerializeField] private Toggle _shadowToggle;
    [SerializeField] private RectTransform _shadowSwitchKnob;
    [SerializeField] private TextMeshProUGUI _shadowSwitchState;
    [SerializeField] private RectTransform _shadowRow;
    [SerializeField] private RectTransform _resolutionRow;
    [SerializeField] private Toggle _resolutionToggle;
    [SerializeField] private RectTransform _resolutionSwitchKnob;
    [SerializeField] private TextMeshProUGUI _resolutionSwitchState;

    private static readonly EBandInstrument[] BandInstruments =
    {
        EBandInstrument.Piano, EBandInstrument.Bass, EBandInstrument.Violin, EBandInstrument.Saxophone,
    };
    private static readonly string[] BandNames = { "피아노", "베이스", "바이올린", "색소폰" };
    private readonly TextMeshProUGUI[] _bandLabels = new TextMeshProUGUI[BandNames.Length];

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
        RefreshGraphicsSwitches();
        if (_bloomToggle != null) _bloomToggle.onValueChanged.AddListener(SetBloom);
        if (_shadowToggle != null) _shadowToggle.onValueChanged.AddListener(SetShadows);
        if (_shadowRow != null) _shadowRow.gameObject.SetActive(UnityEngine.Device.Application.isMobilePlatform);
        if (_resolutionToggle != null) _resolutionToggle.onValueChanged.AddListener(SetResolution);
        if (_resolutionRow != null) _resolutionRow.gameObject.SetActive(CMobileDisplay.SupportsLightweight3D);
        for (int i = 0; i < Mathf.Min(_bandButtons.Length, BandInstruments.Length); i++)
        {
            Button button = _bandButtons[i];
            if (button == null) continue;
            _bandLabels[i] = button.GetComponentInChildren<TextMeshProUGUI>(true);
            int index = i;
            button.onClick.AddListener(() => ToggleBandInstrument(index));
        }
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
        RefreshBandButtons();
    }

    public void SetEntryVisible(bool visible) => _openButton.gameObject.SetActive(visible);

    private void Open()
    {
        if (_soundManager == null || _modal.activeSelf) return;

        if (_shooting != null) _shooting.CancelGameplayInput();
        RefreshPercentages();
        RefreshBandButtons();
        RefreshGraphicsSwitches();
        _openButton.gameObject.SetActive(false);
        _modal.SetActive(true);
        if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(_bgmSlider.gameObject);
    }

    private void SetBloom(bool enabled)
    {
        CScreenFinish.SetBloomEnabled(enabled);
        RefreshSwitch(_bloomToggle, _bloomSwitchKnob, _bloomSwitchState, enabled);
    }

    private void SetShadows(bool enabled)
    {
        CRoomLighting.SetLightweightShadowsEnabled(enabled);
        RefreshSwitch(_shadowToggle, _shadowSwitchKnob, _shadowSwitchState, enabled);
    }

    private void SetResolution(bool enabled)
    {
        CMobileDisplay.SetLightweight3DEnabled(enabled);
        RefreshSwitch(_resolutionToggle, _resolutionSwitchKnob, _resolutionSwitchState, CMobileDisplay.Lightweight3DEnabled);
    }

    private void RefreshGraphicsSwitches()
    {
        RefreshSwitch(_bloomToggle, _bloomSwitchKnob, _bloomSwitchState, CScreenFinish.BloomEnabled);
        RefreshSwitch(_shadowToggle, _shadowSwitchKnob, _shadowSwitchState, CRoomLighting.LightweightShadowsEnabled);
        RefreshSwitch(_resolutionToggle, _resolutionSwitchKnob, _resolutionSwitchState, CMobileDisplay.Lightweight3DEnabled);
    }

    private static void RefreshSwitch(Toggle toggle, RectTransform knob, TextMeshProUGUI state, bool enabled)
    {
        if (toggle == null) return;
        toggle.SetIsOnWithoutNotify(enabled);
        if (toggle.image != null)
            toggle.image.color = enabled ? new Color32(83, 129, 105, 255) : new Color32(148, 128, 110, 255);
        if (knob != null)
            knob.anchoredPosition = new Vector2(enabled ? 38f : -38f, 0f);
        if (state != null)
        {
            state.text = enabled ? "켬" : "끔";
            state.rectTransform.anchoredPosition = new Vector2(enabled ? -14f : 14f, 0f);
        }
    }

    private void ToggleBandInstrument(int index)
    {
        if (_soundManager == null) return;
        EBandInstrument instrument = BandInstruments[index];
        _soundManager.SetBandInstrumentEnabled(instrument, !_soundManager.IsBandInstrumentEnabled(instrument));
        RefreshBandButtons();
    }

    private void RefreshBandButtons()
    {
        for (int i = 0; i < Mathf.Min(_bandButtons.Length, BandInstruments.Length); i++)
        {
            Button button = _bandButtons[i];
            if (button == null) continue;
            bool enabled = _soundManager?.IsBandInstrumentEnabled(BandInstruments[i]) == true;
            if (_bandLabels[i] != null) _bandLabels[i].text = BandNames[i] + (enabled ? " 켬" : " 끔");
            if (button.image != null)
                button.image.color = enabled ? new Color32(205, 238, 210, 255) : Color.white;
        }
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
