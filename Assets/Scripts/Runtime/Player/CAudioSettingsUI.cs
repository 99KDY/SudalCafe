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
    [SerializeField] private Button _businessTrackButton;
    [SerializeField] private Button[] _bandButtons = System.Array.Empty<Button>();

    private static readonly EBandInstrument[] BandInstruments =
    {
        EBandInstrument.Piano, EBandInstrument.Bass, EBandInstrument.Violin, EBandInstrument.Saxophone,
    };
    private static readonly string[] BandNames = { "피아노", "베이스", "바이올린", "색소폰" };
    private readonly TextMeshProUGUI[] _bandLabels = new TextMeshProUGUI[BandNames.Length];

    private TMP_Text _businessTrackLabel;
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
        if (_businessTrackButton != null)
        {
            _businessTrackLabel = _businessTrackButton.GetComponentInChildren<TMP_Text>(true);
            _businessTrackButton.onClick.AddListener(SelectNextBusinessTrack);
        }
        _bgmSlider.onValueChanged.AddListener(UpdateBgmPercent);
        _seSlider.onValueChanged.AddListener(UpdateSePercent);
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
        if (_modal.activeInHierarchy) RefreshBusinessTrackButton();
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
        RefreshBusinessTrackButton();
    }

    public void SetEntryVisible(bool visible) => _openButton.gameObject.SetActive(visible);

    private void Open()
    {
        if (_soundManager == null || _modal.activeSelf) return;

        if (_shooting != null) _shooting.CancelGameplayInput();
        RefreshPercentages();
        RefreshBandButtons();
        _openButton.gameObject.SetActive(false);
        _modal.SetActive(true);
        if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(_bgmSlider.gameObject);
    }

    private void SelectNextBusinessTrack()
    {
        if (_soundManager == null) return;
        var tracks = _soundManager.BusinessTracks;
        int index = -1;
        for (int i = 0; i < tracks.Count; i++)
            if (tracks[i] == _soundManager.SelectedBusinessTrack) { index = i; break; }
        for (int i = 1; i <= tracks.Count; i++)
        {
            CBusinessTrack track = tracks[(index + i) % tracks.Count];
            if (track != null && _soundManager.TrySelectBusinessTrack(track.Id)) break;
        }
        RefreshBusinessTrackButton();
    }

    private void RefreshBusinessTrackButton()
    {
        if (_businessTrackButton == null || _soundManager == null) return;
        CBusinessTrack track = _soundManager.SelectedBusinessTrack;
        _businessTrackButton.gameObject.SetActive(track != null);
        _businessTrackButton.interactable = _soundManager.BusinessTracks.Count > 1;
        if (_businessTrackLabel == null || track == null) return;
        string label = "영업곡: " + track.Title;
        if (_businessTrackLabel.text != label) _businessTrackLabel.text = label;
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
