using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.UI;
public enum EBackgroundSound
{
    None = 0,
    Title,
    CafeOpen,
    CafeClosed,
}

public enum EEffectSound
{
    CupLaunch,
    CupWallBounce,
    IngredientAdded,
    CupCatch,
    ShotFailed,
    OrderAppear,
    ServeSuccess,
    ServeRejected,
    DrinkDiscard,
    UIClick,
    FeverStart,
    DrinkComplete,
    DrinkPerfect,
}

[Serializable]
class CBackgroundSound
{
    public EBackgroundSound soundType;
    public AudioClip audioClip;
    [Range(0f, 1f)] public float volume = 1.0f;
    public bool loop = true;
}

[Serializable]
class CEffectSound
{
    public EEffectSound soundType;
    public AudioClip audioClip;
    [Range(0f, 1f)] public float volume = 1.0f;
}

[DisallowMultipleComponent]
public class CSoundManager : MonoBehaviour
{
    private const string BgmVolumeKey = "SudalCafe.Audio.BgmVolume";
    private const string SeVolumeKey = "SudalCafe.Audio.SeVolume";
    private const float DefaultVolume = 1f;
    private static readonly int[] WallPianoSemitones = { 0, 2, 4, 7, 9, 12, 14, 16, 19, 21, 24 };

    [SerializeField] private List<CBackgroundSound> _backgroundSounds = new List<CBackgroundSound>();
    [SerializeField] private List<CEffectSound> _effectSounds = new List<CEffectSound>();
    [SerializeField] private AudioSource _bgmSource;
    [SerializeField] private AudioSource _effectSource;
    [SerializeField] private AudioMixer _audioMixer;
    [SerializeField] private Slider _bgmSlider;
    [SerializeField] private Slider _seSlider;

    private readonly Dictionary<EBackgroundSound, CBackgroundSound> _bgmDict = new Dictionary<EBackgroundSound, CBackgroundSound>();
    private readonly Dictionary<EEffectSound, CEffectSound> _seDict = new Dictionary<EEffectSound, CEffectSound>();
    private readonly AudioClip[] _wallPianoNotes = new AudioClip[WallPianoSemitones.Length];
    private EBackgroundSound _lastBackGround = EBackgroundSound.None;
    private EBackgroundSound _currentBackGround = EBackgroundSound.None;

    private CBusinessBand _businessBand;
    private readonly bool[] _bandUnlocked = new bool[4];
    private CBusinessMusicCatalog _musicCatalog;
    internal const string DefaultOpenTrackId = "pongdang-order";
    internal const string DefaultClosedTrackId = "window-seat";
    private CBusinessTrack _selectedBusinessTrack;
    private CBusinessTrack _selectedClosedTrack;
    private CBusinessTrack _playingBusinessTrack;
    private readonly List<CBusinessTrack> _releaseWhenReady = new List<CBusinessTrack>();

    public IReadOnlyList<CBusinessTrack> BusinessTracks =>
        _musicCatalog != null ? _musicCatalog.Tracks : Array.Empty<CBusinessTrack>();
    private float _fadeFactor = 1.0f;

    private float _bgmLevel = DefaultVolume;
    private float _seLevel = DefaultVolume;
    private bool _volumePreferencesDirty;

    public static CSoundManager Instance { get; private set; }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            gameObject.SetActive(false);
            Destroy(gameObject);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);
        ResetDictionary();
        _musicCatalog = Resources.Load<CBusinessMusicCatalog>("Sound/Background/BusinessMusicCatalog");
        RestoreCafeMusic(null, null);
        if (!_seDict.TryGetValue(EEffectSound.FeverStart, out var fever) || fever.audioClip == null)
        {
            AudioClip chime = Resources.Load<AudioClip>("Sound/Effect/FeverStart");
            if (chime != null) _seDict[EEffectSound.FeverStart] = new CEffectSound
            {
                soundType = EEffectSound.FeverStart,
                audioClip = chime,
                volume = fever == null ? 0.8f : fever.volume,
            };
        }
        BuildWallPianoNotes();
        _bgmLevel = Mathf.Clamp01(PlayerPrefs.GetFloat(BgmVolumeKey, DefaultVolume));
        _seLevel = Mathf.Clamp01(PlayerPrefs.GetFloat(SeVolumeKey, DefaultVolume));
        BindVolumeSliders(_bgmSlider, _seSlider);
    }

    private void Start()
    {
        if (_bgmSource != null) _businessBand = new CBusinessBand(_bgmSource, _bgmSource.transform);
        RefreshFriendInstrumentUnlocks(true);
        SetVolume();
    }

    private void OnDestroy()
    {
        if (Instance != this) return;

        BindVolumeSliders(null, null);
        SaveVolumePreferences();
        // 0번은 Resources에서 불러온 원본이라 직접 파괴하지 않음.
        for (int i = 1; i < _wallPianoNotes.Length; i++)
            if (_wallPianoNotes[i] != null) Destroy(_wallPianoNotes[i]);
        Instance = null;
    }

    private void OnApplicationPause(bool paused)
    {
        if (paused) SaveVolumePreferences();
    }

    private void OnApplicationQuit() => SaveVolumePreferences();

    void Update()
    {
        CBusinessTrack requested = GetCafeTrack(_currentBackGround);
        if (_lastBackGround == EBackgroundSound.None && _currentBackGround != EBackgroundSound.None)
        {
            _fadeFactor = 1.0f;
            _lastBackGround = _currentBackGround;
            StartBackgroundTrack(_currentBackGround);
        }
        else if (_lastBackGround != _currentBackGround
            || (requested != _playingBusinessTrack
                && requested?.IsReadyForPlayback(true) == true))
        {
            if (_fadeFactor > 0.0f)
            {
                _fadeFactor -= Time.deltaTime * 4;
            }
            if (_fadeFactor <= 0.0f)
            {
                _fadeFactor = 0.0f;
                _lastBackGround = _currentBackGround;
                StartBackgroundTrack(_currentBackGround);
            }
        }
        else
        {
            if (_fadeFactor < 1.0f)
            {
                _fadeFactor += Time.deltaTime * 4;
            }
            if (_fadeFactor > 1.0f)
            {
                _fadeFactor = 1.0f;
            }
        }
        _businessBand?.Update();
        for (int i = _releaseWhenReady.Count - 1; i >= 0; i--)
            if (_releaseWhenReady[i].TryReleaseExcept(_selectedBusinessTrack, _playingBusinessTrack, _selectedClosedTrack))
                _releaseWhenReady.RemoveAt(i);
        SetVolume();
    }

    private void ResetDictionary()
    {
        foreach (var bgm in _backgroundSounds)
        {
            if (bgm == null || bgm.soundType == EBackgroundSound.None || bgm.audioClip == null) continue;

            if (!_bgmDict.ContainsKey(bgm.soundType))
            {
                _bgmDict.Add(bgm.soundType, bgm);
            }
            else
            {
                CLogger.Error($"중복된 사운드 있음 - {bgm.soundType}");
            }
        }
        foreach (var se in _effectSounds)
        {
            if (se == null) continue;

            if (!_seDict.ContainsKey(se.soundType))
            {
                _seDict.Add(se.soundType, se);
            }
            else
            {
                CLogger.Error($"중복된 사운드 있음 - {se.soundType}");
            }
        }
    }

    private void StartBackgroundTrack(EBackgroundSound soundType)
    {
        if (_bgmSource == null) return;

        _businessBand?.Stop();
        _bgmSource.Stop();
        CBusinessTrack previous = _playingBusinessTrack;
        _playingBusinessTrack = null;
        _bgmSource.clip = null;
        ReleaseBusinessTrack(previous);
        if (!_bgmDict.TryGetValue(soundType, out var bgm))
        {
            return;
        }

        bool withStems = soundType == EBackgroundSound.CafeOpen || soundType == EBackgroundSound.CafeClosed;
        CBusinessTrack requested = GetCafeTrack(soundType);
        CBusinessTrack track = bgm.loop && requested?.IsReadyForPlayback(withStems) == true ? requested : null;
        _playingBusinessTrack = track;
        _bgmSource.clip = track?.Backing ?? bgm.audioClip;
        _bgmSource.volume = Mathf.Clamp01(bgm.volume * (track?.VolumeScale ?? 1f));
        _bgmSource.loop = bgm.loop;
        if (track != null && withStems && track.Stems.Count > 0 && _businessBand != null)
            _businessBand.PlayAligned(_bgmSource, track);
        else
            _bgmSource.Play();
    }

    private void SetVolume()
    {
        if (_audioMixer == null) return;

        var (bgmLevel, seLevel) = GetVolume();
        float bgmVolume = bgmLevel * _fadeFactor;
        float seVolume = seLevel;

        if (bgmVolume <= 0.0001f)
        {
            _audioMixer.SetFloat("BGMLevel", -80f);
        }
        else
        {
            _audioMixer.SetFloat("BGMLevel", Mathf.Log10(bgmVolume) * 20);
        }

        if (seVolume <= 0.0001f)
        {
            _audioMixer.SetFloat("SELevel", -80f);
        }
        else
        {
            _audioMixer.SetFloat("SELevel", Mathf.Log10(seVolume) * 20);
        }
    }

    public void SetVolumeForce(float bgm, float se)
    {
        _bgmLevel = Mathf.Clamp01(bgm);
        _seLevel = Mathf.Clamp01(se);
        if (_bgmSlider != null) _bgmSlider.SetValueWithoutNotify(_bgmLevel);
        if (_seSlider != null) _seSlider.SetValueWithoutNotify(_seLevel);
        SetVolume();
    }

    public (float bgmLevel, float seLevel) GetVolume() => (_bgmLevel, _seLevel);

    public void BindVolumeSliders(Slider bgm, Slider se)
    {
        if (_bgmSlider != null) _bgmSlider.onValueChanged.RemoveListener(OnBgmSliderChanged);
        if (_seSlider != null) _seSlider.onValueChanged.RemoveListener(OnSeSliderChanged);
        _bgmSlider = bgm;
        _seSlider = se;

        if (_bgmSlider != null)
        {
            _bgmSlider.SetValueWithoutNotify(_bgmLevel);
            _bgmSlider.onValueChanged.AddListener(OnBgmSliderChanged);
        }
        if (_seSlider != null)
        {
            _seSlider.SetValueWithoutNotify(_seLevel);
            _seSlider.onValueChanged.AddListener(OnSeSliderChanged);
        }
    }

    public void UnbindVolumeSliders(Slider bgm, Slider se)
    {
        if (_bgmSlider == bgm && _seSlider == se) BindVolumeSliders(null, null);
    }

    private void OnBgmSliderChanged(float value)
    {
        SetVolumeForce(value, _seLevel);
        PlayerPrefs.SetFloat(BgmVolumeKey, _bgmLevel);
        _volumePreferencesDirty = true;
    }

    private void OnSeSliderChanged(float value)
    {
        SetVolumeForce(_bgmLevel, value);
        PlayerPrefs.SetFloat(SeVolumeKey, _seLevel);
        _volumePreferencesDirty = true;
    }

    public void SaveVolumePreferences()
    {
        if (!_volumePreferencesDirty) return;

        PlayerPrefs.Save();
        _volumePreferencesDirty = false;
    }

    private void BuildWallPianoNotes()
    {
        AudioClip source = Resources.Load<AudioClip>("Sound/Effect/CupWallPianoC3");
        if (source == null || source.channels != 1 || source.samples < 2) return;

        float[] original = new float[source.samples];
        if (!source.GetData(original, 0)) return;
        _wallPianoNotes[0] = source;

        // 원본 C3에서 음계별 클립을 한 번만 만듦. 공용 AudioSource의 pitch는 바꾸지 않음.
        for (int i = 1; i < WallPianoSemitones.Length; i++)
        {
            float pitch = Mathf.Pow(2f, WallPianoSemitones[i] / 12f);
            int sampleCount = Mathf.Max(1, Mathf.FloorToInt((original.Length - 1) / pitch));
            float[] note = new float[sampleCount];
            for (int sample = 0; sample < note.Length; sample++)
            {
                float sourceIndex = sample * pitch;
                int left = Mathf.FloorToInt(sourceIndex);
                note[sample] = Mathf.Lerp(original[left], original[left + 1], sourceIndex - left);
            }

            AudioClip clip = AudioClip.Create("Cup Wall Piano " + WallPianoSemitones[i],
                note.Length, 1, source.frequency, false);
            if (clip.SetData(note, 0)) _wallPianoNotes[i] = clip;
            else Destroy(clip);
        }
    }

    public bool TryPlayCupWallPiano(int bounceIndex)
    {
        AudioClip clip = _wallPianoNotes[Mathf.Clamp(bounceIndex, 0, _wallPianoNotes.Length - 1)];
        if (_effectSource == null || clip == null) return false;

        float volume = _seDict.TryGetValue(EEffectSound.CupWallBounce, out var effect) ? effect.volume : 0.55f;
        _effectSource.PlayOneShot(clip, volume);
        return true;
    }

    public void PlayDrinkCompletion(bool perfect)
    {
        EEffectSound soundType = perfect ? EEffectSound.DrinkPerfect : EEffectSound.DrinkComplete;
        if (!_seDict.TryGetValue(soundType, out var effect) || effect.audioClip == null)
            soundType = EEffectSound.CupCatch;

        PlaySE(soundType);
    }

    public void PlaySE(EEffectSound soundType)
    {
        if (_effectSource != null && _seDict.TryGetValue(soundType, out var effect) && effect.audioClip != null)
        {
            _effectSource.PlayOneShot(effect.audioClip, effect.volume);
        }
        else
        {
            CLogger.Error($"사운드 없음 - {soundType}");
        }
    }

    public void PlayBGM(EBackgroundSound soundType)
    {
        if (soundType == EBackgroundSound.None)
        {
            _currentBackGround = EBackgroundSound.None;
        }
        else if (_bgmSource != null && _bgmDict.ContainsKey(soundType))
        {
            _currentBackGround = soundType;
        }
        else
        {
            CLogger.Error($"사운드 없음 - {soundType}");
        }
    }

    internal CBusinessTrack FindCafeTrack(string id) => _musicCatalog?.Find(id);

    internal CBusinessTrack GetCafeTrack(EBackgroundSound phase) => phase switch
    {
        EBackgroundSound.CafeOpen => _selectedBusinessTrack,
        EBackgroundSound.CafeClosed => _selectedClosedTrack,
        _ => null
    };

    internal void RestoreCafeMusic(string openId, string closedId)
    {
        if (!TrySelectCafeTrack(EBackgroundSound.CafeOpen, openId)
            && !TrySelectCafeTrack(EBackgroundSound.CafeOpen, DefaultOpenTrackId))
            foreach (CBusinessTrack track in BusinessTracks)
                if (track != null && TrySelectCafeTrack(EBackgroundSound.CafeOpen, track.Id)) break;

        if (!TrySelectCafeTrack(EBackgroundSound.CafeClosed, closedId))
            TrySelectCafeTrack(EBackgroundSound.CafeClosed, DefaultClosedTrackId);
    }

    internal bool TrySelectCafeTrack(EBackgroundSound phase, string id)
    {
        if (phase != EBackgroundSound.CafeOpen && phase != EBackgroundSound.CafeClosed) return false;
        CBusinessTrack next = FindCafeTrack(id);
        if (next == null || next.Backing.loadState == AudioDataLoadState.Failed) return false;

        bool isOpen = phase == EBackgroundSound.CafeOpen;
        CBusinessTrack previous = GetCafeTrack(phase);
        if (previous == next) return true;
        if (isOpen) _selectedBusinessTrack = next;
        else _selectedClosedTrack = next;
        next.Prepare(true);
        ReleaseBusinessTrack(previous);
        return true;
    }

    private void ReleaseBusinessTrack(CBusinessTrack track)
    {
        if (track == null || track == _selectedBusinessTrack || track == _selectedClosedTrack || track == _playingBusinessTrack) return;
        if (!track.TryReleaseExcept(_selectedBusinessTrack, _playingBusinessTrack, _selectedClosedTrack) && !_releaseWhenReady.Contains(track))
            _releaseWhenReady.Add(track);
    }

    private static EFriendUnlockContent InstrumentContent(EBandInstrument instrument)
    {
        switch (instrument)
        {
            case EBandInstrument.Piano: return EFriendUnlockContent.Piano;
            case EBandInstrument.Bass: return EFriendUnlockContent.Bass;
            case EBandInstrument.Violin: return EFriendUnlockContent.Violin;
            case EBandInstrument.Saxophone: return EFriendUnlockContent.Saxophone;
            default: return EFriendUnlockContent.None;
        }
    }

    internal void RefreshFriendInstrumentUnlocks(bool reset = false)
    {
        for (int i = 0; i < _bandUnlocked.Length; i++)
        {
            var instrument = (EBandInstrument)i;
            bool unlocked = CGameManager.Instance?.IsFriendContentUnlocked(InstrumentContent(instrument)) == true;
            // Newly unlocked stems turn on. Rechecking another friend must not override
            // an instrument the player deliberately turned off.
            if (reset || unlocked != _bandUnlocked[i])
                _businessBand?.SetEnabled(instrument, unlocked);
            _bandUnlocked[i] = unlocked;
        }
        // A reset may run before the save's achievement data has been restored.
        if (!reset) TryRecordBandEnsemble();
    }

    internal void TryRecordBandEnsemble()
    {
        if (_businessBand == null) return;
        CGameManager manager = CGameManager.Instance;
        if (manager == null || manager.Achievements.EnsembleComplete) return;

        for (int i = 0; i < _bandUnlocked.Length; i++)
            if (!IsBandInstrumentEnabled((EBandInstrument)i)) return;

        manager.RecordBandEnsemble();
    }

    public bool IsBandInstrumentUnlocked(EBandInstrument instrument)
        => (int)instrument >= 0 && (int)instrument < _bandUnlocked.Length && _bandUnlocked[(int)instrument];

    public bool IsBandInstrumentEnabled(EBandInstrument instrument)
        => IsBandInstrumentUnlocked(instrument) && _businessBand?.IsEnabled(instrument) == true;

    public void SetBandInstrumentEnabled(EBandInstrument instrument, bool enabled)
    {
        if (!IsBandInstrumentUnlocked(instrument)) return;
        _businessBand?.SetEnabled(instrument, enabled);
        TryRecordBandEnsemble();
    }

    public void StopBGM()
    {
        _fadeFactor = 0.0f;
        _currentBackGround = EBackgroundSound.None;
        _lastBackGround = EBackgroundSound.None;
        StartBackgroundTrack(EBackgroundSound.None);
        SetVolume();
    }
}
