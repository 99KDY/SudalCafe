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
}

[Serializable]
class CBackgroundSound
{
    public EBackgroundSound soundType;
    public AudioSource audioClip;
    public float volume = 1.0f;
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
    [SerializeField] private List<CBackgroundSound> _backgroundSounds = new List<CBackgroundSound>();
    [SerializeField] private List<CEffectSound> _effectSounds = new List<CEffectSound>();
    [SerializeField] private AudioSource _effectSource;
    [SerializeField] private AudioMixer _audioMixer;
    [SerializeField] private Slider _bgmSlider;
    [SerializeField] private Slider _seSlider;

    private readonly Dictionary<EBackgroundSound, AudioSource> _bgmDict = new Dictionary<EBackgroundSound, AudioSource>();
    private readonly Dictionary<EEffectSound, CEffectSound> _seDict = new Dictionary<EEffectSound, CEffectSound>();
    private EBackgroundSound _lastBackGround = EBackgroundSound.None;
    private EBackgroundSound _currentBackGround = EBackgroundSound.None;

    private float _fadeFactor = 1.0f;

    private float _bgmLevel = 1f;
    private float _seLevel = 1f;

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
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    void Update()
    {
        if (_lastBackGround == EBackgroundSound.None && _currentBackGround != EBackgroundSound.None)
        {
            _fadeFactor = 1.0f;
            _lastBackGround = _currentBackGround;
            _bgmDict[_currentBackGround].Play();
        }
        else if (_lastBackGround != _currentBackGround)
        {
            if (_fadeFactor > 0.0f)
            {
                _fadeFactor -= Time.deltaTime * 4;
            }
            if (_fadeFactor <= 0.0f)
            {
                _fadeFactor = 0.0f;
                _lastBackGround = _currentBackGround;
                StopBGMInternal();
                if (_currentBackGround != EBackgroundSound.None) _bgmDict[_currentBackGround].Play();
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
        SetVolume();
    }

    private void ResetDictionary()
    {
        foreach (var bgm in _backgroundSounds)
        {
            if (bgm == null || bgm.audioClip == null) continue;

            if (!_bgmDict.ContainsKey(bgm.soundType))
            {
                _bgmDict.Add(bgm.soundType, bgm.audioClip);
                _bgmDict[bgm.soundType].volume = bgm.volume;
                _bgmDict[bgm.soundType].loop = bgm.loop;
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
        if (_bgmSlider != null) _bgmSlider.value = bgm;
        if (_seSlider != null) _seSlider.value = se;
    }

    public (float bgmLevel, float seLevel) GetVolume()
    {
        return (_bgmSlider != null ? _bgmSlider.value : _bgmLevel,
            _seSlider != null ? _seSlider.value : _seLevel);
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
        else if (_bgmDict.ContainsKey(soundType))
        {
            _currentBackGround = soundType;
        }
        else
        {
            CLogger.Error($"사운드 없음 - {soundType}");
        }
    }

    public void StopBGM()
    {
        _fadeFactor = 0.0f;
        _currentBackGround = EBackgroundSound.None;
        StopBGMInternal();
    }

    private void StopBGMInternal()
    {
        foreach (var audioSource in _bgmDict.Values)
        {
            audioSource.Stop();
        }
    }
}
