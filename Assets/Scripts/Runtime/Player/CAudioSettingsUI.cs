using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

[DefaultExecutionOrder(-100)]
public class CAudioSettingsUI : MonoBehaviour
{
    [SerializeField] private Button _openButton;
    [SerializeField] private Button _closeButton;
    [SerializeField] private GameObject _modal;
    [SerializeField] private CanvasGroup _settingsGroup;
    [SerializeField] private Button _quitButton, _quitCancelButton, _quitConfirmButton;
    [SerializeField] private GameObject _quitConfirmation;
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
    private System.Func<bool> _tryGoBackInCafe;
    private int _closedFrame = -1;
    private GameObject _selectionBeforeQuit;
    private bool IsQuitConfirmationOpen => _quitConfirmation != null && _quitConfirmation.activeInHierarchy;

    public static bool BlocksGameplayInput => _current != null
        && (_current._modal.activeInHierarchy || _current.IsQuitConfirmationOpen
            || _current._closedFrame == Time.frameCount);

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
        if (_quitButton != null) _quitButton.onClick.AddListener(OpenQuitConfirmation);
        if (_quitCancelButton != null) _quitCancelButton.onClick.AddListener(CancelQuit);
        if (_quitConfirmButton != null) _quitConfirmButton.onClick.AddListener(ConfirmQuit);
#if UNITY_ANDROID && !UNITY_EDITOR && ENABLE_LEGACY_INPUT_MANAGER
        Input.backButtonLeavesApp = false;
#endif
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

    private void Update()
    {
        bool escapePressed = Keyboard.current?.escapeKey.wasPressedThisFrame == true;
#if UNITY_ANDROID && !UNITY_EDITOR
#if ENABLE_LEGACY_INPUT_MANAGER
        escapePressed |= Input.GetKeyDown(KeyCode.Escape);
#endif
        if (escapePressed) HandleBack(true);
#else
        if (escapePressed) HandleBack(false);
#endif
    }

    private void HandleBack(bool androidBack)
    {
        if (IsQuitConfirmationOpen)
        {
            CancelQuit();
            return;
        }

        if (!androidBack || _closedFrame == Time.frameCount) return;
        if (_modal.activeSelf)
        {
            Close();
            return;
        }

        if (_tryGoBackInCafe?.Invoke() == true)
        {
            _closedFrame = Time.frameCount;
            return;
        }

        OpenQuitConfirmation();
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

    public void Bind(CShootingManager shooting, System.Func<bool> tryGoBackInCafe)
    {
        _shooting = shooting;
        _tryGoBackInCafe = tryGoBackInCafe;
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

    private void OpenQuitConfirmation()
    {
        if (_quitConfirmation == null || IsQuitConfirmationOpen) return;

        _shooting?.CancelGameplayInput();
        _selectionBeforeQuit = EventSystem.current?.currentSelectedGameObject;
        _settingsGroup.interactable = false;
        _settingsGroup.blocksRaycasts = false;
        _quitConfirmation.SetActive(true);
        if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(_quitCancelButton.gameObject);
    }

    private void CancelQuit()
    {
        if (!IsQuitConfirmationOpen) return;

        _closedFrame = Time.frameCount;
        _quitConfirmation.SetActive(false);
        _settingsGroup.interactable = true;
        _settingsGroup.blocksRaycasts = true;
        if (EventSystem.current != null)
            EventSystem.current.SetSelectedGameObject(_selectionBeforeQuit != null && _selectionBeforeQuit.activeInHierarchy
                ? _selectionBeforeQuit : null);
        _selectionBeforeQuit = null;
    }

    private void ConfirmQuit()
    {
        if (!IsQuitConfirmationOpen) return;

        _soundManager?.SaveVolumePreferences();
        PlayerPrefs.Save();
        Application.Quit();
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
        if (!_soundManager.IsBandInstrumentUnlocked(instrument)) return;
        _soundManager.SetBandInstrumentEnabled(instrument, !_soundManager.IsBandInstrumentEnabled(instrument));
        RefreshBandButtons();
    }

    private void RefreshBandButtons()
    {
        for (int i = 0; i < Mathf.Min(_bandButtons.Length, BandInstruments.Length); i++)
        {
            Button button = _bandButtons[i];
            if (button == null) continue;
            bool unlocked = _soundManager?.IsBandInstrumentUnlocked(BandInstruments[i]) == true;
            bool enabled = _soundManager?.IsBandInstrumentEnabled(BandInstruments[i]) == true;
            button.interactable = unlocked;
            if (_bandLabels[i] != null) _bandLabels[i].text = BandNames[i] + (!unlocked ? " 미해금" : enabled ? " 켬" : " 끔");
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
        if (!_modal.activeSelf || IsQuitConfirmationOpen) return;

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
