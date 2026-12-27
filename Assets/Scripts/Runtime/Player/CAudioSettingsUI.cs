using System.Collections.Generic;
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

    private readonly Dictionary<TMP_Text, (string key, string korean)> _localizedLabels = new();
    private readonly Dictionary<Toggle, TMP_Text> _localizedSwitches = new();
    private Toggle _safeAreaToggle;
    private TMP_Dropdown _languageDropdown;
    private Sprite _selectedArt, _unselectedArt;
    private static CAudioSettingsUI _current;
    private CSoundManager _soundManager;
    private CShootingManager _shooting;
    private System.Func<bool> _tryGoBackInCafe;
    private int _closedFrame = -1;
    private GameObject _selectionBeforeQuit;
    private bool IsQuitConfirmationOpen => _quitConfirmation != null && _quitConfirmation.activeInHierarchy;

    public static bool BlocksGameplayInput => CFeverIntro.IsPlaying || _current != null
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
        CreateRuntimeControls();
        CLocale.Changed += RefreshLocalizedSettings;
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

    private void CreateRuntimeControls()
    {
        var panel = (RectTransform)_quitButton.transform.parent;
        _selectedArt = Resources.Load<Sprite>("Images/CafeUI/Gold");
        _unselectedArt = Resources.Load<Sprite>("Images/CafeUI/Button");
        var safeRow = new GameObject("Safe Area", typeof(RectTransform));
        safeRow.transform.SetParent(panel, false);
        var safe = new GameObject("Safe Area Switch", typeof(RectTransform), typeof(Image), typeof(Toggle));
        safe.transform.SetParent(safeRow.transform, false);
        _safeAreaToggle = safe.GetComponent<Toggle>();
        var safeImage = safe.GetComponent<Image>();
        if (_bloomToggle != null && _bloomToggle.image != null)
        {
            safeImage.sprite = _bloomToggle.image.sprite;
            safeImage.type = _bloomToggle.image.type;
            safeImage.pixelsPerUnitMultiplier = _bloomToggle.image.pixelsPerUnitMultiplier;
            safeImage.preserveAspect = _bloomToggle.image.preserveAspect;
        }
        _safeAreaToggle.targetGraphic = safeImage;
        _safeAreaToggle.onValueChanged.AddListener(SetSafeArea);
        safeRow.SetActive(UnityEngine.Device.Application.isMobilePlatform);
        CreateLanguageDropdown(panel);
    }

    private void CreateLanguageDropdown(RectTransform panel)
    {
        // A genuine TMP dropdown provides keyboard, controller, touch and click-away behavior.
        var root = new GameObject("Language Dropdown", typeof(RectTransform), typeof(Image), typeof(TMP_Dropdown));
        root.transform.SetParent(panel, false);
        var rect = (RectTransform)root.transform;
        rect.sizeDelta = new Vector2(214f, 48f);
        _languageDropdown = root.GetComponent<TMP_Dropdown>();
        var surface = root.GetComponent<Image>();
        surface.sprite = _unselectedArt;
        _languageDropdown.targetGraphic = surface;
        _languageDropdown.transition = Selectable.Transition.ColorTint;
        _languageDropdown.captionText = MakeLanguageLabel(rect, "Language Caption", new Vector2(-12f, 0f), new Vector2(160f, 38f));
        var arrow = new GameObject("Language Chevron", typeof(RectTransform)).GetComponent<RectTransform>();
        arrow.SetParent(rect, false);
        arrow.anchoredPosition = new Vector2(83f, 0f);
        for (int i = 0; i < 2; i++)
        {
            var stroke = new GameObject("Chevron Stroke", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            stroke.rectTransform.SetParent(arrow, false);
            stroke.rectTransform.sizeDelta = new Vector2(10f, 3f);
            stroke.rectTransform.anchoredPosition = new Vector2(i == 0 ? -3.5f : 3.5f, 0f);
            stroke.rectTransform.localRotation = Quaternion.Euler(0f, 0f, i == 0 ? -38f : 38f);
            stroke.color = new Color32(76, 40, 24, 255);
            stroke.raycastTarget = false;
        }

        // Open upward: the control is near the bottom of the settings panel, and the full list
        // stays in the safe area even when the game runs on a short landscape display.
        var template = new GameObject("Language List Template", typeof(RectTransform), typeof(Image)).GetComponent<RectTransform>();
        template.SetParent(rect, false);
        template.anchorMin = new Vector2(0f, 1f);
        template.anchorMax = Vector2.one;
        template.pivot = new Vector2(.5f, 0f);
        template.anchoredPosition = new Vector2(0f, 4f);
        template.sizeDelta = new Vector2(0f, 100f);
        template.GetComponent<Image>().sprite = Resources.Load<Sprite>("Images/CafeUI/Card");
        var content = new GameObject("Language List Content", typeof(RectTransform)).GetComponent<RectTransform>();
        content.SetParent(template, false);
        content.anchorMin = new Vector2(0f, 1f);
        content.anchorMax = Vector2.one;
        content.pivot = new Vector2(.5f, 1f);
        content.anchoredPosition = Vector2.zero;
        content.sizeDelta = new Vector2(0f, 48f);
        var item = new GameObject("Language Option", typeof(RectTransform), typeof(Image), typeof(Toggle)).GetComponent<RectTransform>();
        item.SetParent(content, false);
        item.anchorMin = new Vector2(0f, 1f);
        item.anchorMax = Vector2.one;
        item.anchoredPosition = new Vector2(0f, -24f);
        item.sizeDelta = new Vector2(-8f, 44f);
        var itemImage = item.GetComponent<Image>();
        itemImage.sprite = _unselectedArt;
        var selected = new GameObject("Selected Option", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        selected.rectTransform.SetParent(item, false);
        selected.rectTransform.anchorMin = Vector2.zero;
        selected.rectTransform.anchorMax = Vector2.one;
        selected.rectTransform.offsetMin = selected.rectTransform.offsetMax = Vector2.zero;
        selected.sprite = _selectedArt;
        selected.raycastTarget = false;
        var toggle = item.GetComponent<Toggle>();
        toggle.targetGraphic = itemImage;
        toggle.graphic = selected;
        toggle.transition = Selectable.Transition.ColorTint;
        _languageDropdown.itemText = MakeLanguageLabel(item, "Language Option Caption", Vector2.zero, new Vector2(184f, 38f));
        _languageDropdown.template = template;
        _languageDropdown.AddOptions(new List<string> { "한국어", "English" });
        _languageDropdown.SetValueWithoutNotify(CLocale.Language == "en" ? 1 : 0);
        _languageDropdown.onValueChanged.AddListener(index => CLocale.SetLanguage(index == 1 ? "en" : "ko"));
        template.gameObject.SetActive(false);
    }

    private TextMeshProUGUI MakeLanguageLabel(RectTransform parent, string name, Vector2 position, Vector2 size)
    {
        var label = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
        label.rectTransform.SetParent(parent, false);
        label.rectTransform.anchorMin = label.rectTransform.anchorMax = label.rectTransform.pivot = new Vector2(.5f, .5f);
        label.rectTransform.anchoredPosition = position;
        label.rectTransform.sizeDelta = size;
        label.font = _bgmPercent.font;
        label.fontSize = 19f;
        label.enableAutoSizing = true;
        label.fontSizeMin = 15f;
        label.fontSizeMax = 19f;
        label.alignment = TextAlignmentOptions.Center;
        label.color = new Color32(76, 40, 24, 255);
        label.fontStyle = FontStyles.Bold;
        label.enableWordWrapping = false;
        label.raycastTarget = false;
        return label;
    }

    internal void RegisterLocalizedLabel(TMP_Text label, string key, string korean)
    {
        _localizedLabels[label] = (key, korean);
        label.text = CLocale.Get(key, korean);
    }

    internal void RegisterLocalizedSwitch(Toggle toggle, TMP_Text label)
    {
        _localizedSwitches[toggle] = label;
        RefreshLocalizedControls();
    }

    private void RefreshLocalizedSettings()
    {
        foreach (var pair in _localizedLabels)
            if (pair.Key != null) pair.Key.text = CLocale.Get(pair.Value.key, pair.Value.korean);
        RefreshBandButtons();
        RefreshGraphicsSwitches();
    }

    private void RefreshLocalizedControls()
    {
        foreach (var entry in _localizedSwitches)
        {
            if (entry.Key == null || entry.Value == null) continue;
            bool enabled = entry.Key.isOn;
            entry.Value.text = enabled ? CLocale.Get("settings.on", "켬") : CLocale.Get("settings.off", "끔");
            entry.Key.image.overrideSprite = enabled ? _selectedArt : _unselectedArt;
            entry.Key.image.color = Color.white;
        }
        if (_languageDropdown != null)
            _languageDropdown.SetValueWithoutNotify(CLocale.Language == "en" ? 1 : 0);
    }

    private void SetSafeArea(bool enabled)
    {
        CSafeAreaMask.SetEnabled(enabled);
        _safeAreaToggle.SetIsOnWithoutNotify(CSafeAreaMask.Enabled);
        RefreshLocalizedControls();
    }

    private void Update()
    {
        if (CFeverIntro.IsPlaying) return;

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
        if (_languageDropdown != null && _languageDropdown.IsExpanded)
        {
            _languageDropdown.Hide();
            return;
        }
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
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    private void SetBloom(bool enabled)
    {
        CScreenFinish.SetBloomEnabled(enabled);
        RefreshSwitch(_bloomToggle, _bloomSwitchKnob, _bloomSwitchState, enabled);
        RefreshLocalizedControls();
    }

    private void SetShadows(bool enabled)
    {
        CRoomLighting.SetLightweightShadowsEnabled(enabled);
        RefreshSwitch(_shadowToggle, _shadowSwitchKnob, _shadowSwitchState, enabled);
        RefreshLocalizedControls();
    }

    private void SetResolution(bool enabled)
    {
        CMobileDisplay.SetLightweight3DEnabled(enabled);
        RefreshSwitch(_resolutionToggle, _resolutionSwitchKnob, _resolutionSwitchState, CMobileDisplay.Lightweight3DEnabled);
        RefreshLocalizedControls();
    }

    private void RefreshGraphicsSwitches()
    {
        RefreshSwitch(_bloomToggle, _bloomSwitchKnob, _bloomSwitchState, CScreenFinish.BloomEnabled);
        RefreshSwitch(_shadowToggle, _shadowSwitchKnob, _shadowSwitchState, CRoomLighting.LightweightShadowsEnabled);
        RefreshSwitch(_resolutionToggle, _resolutionSwitchKnob, _resolutionSwitchState, CMobileDisplay.Lightweight3DEnabled);
        if (_safeAreaToggle != null) _safeAreaToggle.SetIsOnWithoutNotify(CSafeAreaMask.Enabled);
        RefreshLocalizedControls();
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
            state.text = enabled ? CLocale.Get("settings.on", "켬") : CLocale.Get("settings.off", "끔");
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
            if (_bandLabels[i] != null)
            {
                string instrument = CLocale.Get("settings.instrument." + BandInstruments[i].ToString().ToLowerInvariant(), BandNames[i]);
                string state = !unlocked ? CLocale.Get("settings.locked", "미해금")
                    : enabled ? CLocale.Get("settings.on", "켬") : CLocale.Get("settings.off", "끔");
                _bandLabels[i].text = instrument + "\n" + state;
            }
            if (button.image != null)
                button.image.color = !unlocked ? new Color32(222, 211, 194, 255)
                    : enabled ? new Color32(255, 224, 153, 255) : Color.white;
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
        CLocale.Changed -= RefreshLocalizedSettings;
        if (_soundManager == null) return;

        _soundManager.UnbindVolumeSliders(_bgmSlider, _seSlider);
        _soundManager.SaveVolumePreferences();
    }
}
