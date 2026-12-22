using System;
using UnityEngine;

public enum EBandInstrument
{
    Piano,
    Bass,
    Violin,
    Saxophone,
}

internal sealed class CBusinessBand
{
    private const double ScheduleLead = 0.10;
    private const float FadeDuration = 0.16f;
    private readonly AudioSource[] _stems;
    private readonly bool[] _enabled;
    private readonly float[] _levels;
    private readonly float[] _gains;
    private readonly double[] _changeAt;
    private double _start;
    private double _barDuration;
    private float _baseVolume;
    private bool _playing;

    public CBusinessBand(AudioSource reference, Transform parent)
    {
        var instruments = (EBandInstrument[])Enum.GetValues(typeof(EBandInstrument));
        _stems = new AudioSource[instruments.Length];
        _enabled = new bool[instruments.Length];
        _levels = new float[instruments.Length];
        _gains = new float[instruments.Length];
        _changeAt = new double[instruments.Length];
        foreach (EBandInstrument instrument in instruments)
        {
            var source = new GameObject("Band - " + instrument).AddComponent<AudioSource>();
            source.transform.SetParent(parent, false);
            source.playOnAwake = false;
            source.outputAudioMixerGroup = reference.outputAudioMixerGroup;
            source.spatialBlend = 0f;
            source.priority = reference.priority;
            source.ignoreListenerPause = reference.ignoreListenerPause;
            source.loop = true;
            source.volume = 0f;
            _stems[(int)instrument] = source;
            _enabled[(int)instrument] = false;
        }
    }

    public bool IsEnabled(EBandInstrument instrument) => _enabled[(int)instrument];

    public void SetEnabled(EBandInstrument instrument, bool enabled)
    {
        int index = (int)instrument;
        if (_enabled[index] == enabled) return;
        _enabled[index] = enabled;
        if (!_playing) return;

        double now = AudioSettings.dspTime;
        _changeAt[index] = now < _start ? _start
            : _start + (Math.Floor((now - _start) / _barDuration) + 1) * _barDuration;
    }

    public void PlayAligned(AudioSource original, CBusinessTrack track)
    {
        AudioClip backing = original.clip;
        _barDuration = backing.samples / (double)backing.frequency / track.BarsPerLoop;
        _baseVolume = original.volume;
        _start = AudioSettings.dspTime + ScheduleLead;
        _playing = true;
        original.PlayScheduled(_start);

        foreach (CBandStem part in track.Stems)
        {
            if (part == null || part.Clip == null) continue;
            if (!track.MatchesBacking(part) || part.Clip.loadState != AudioDataLoadState.Loaded)
            {
                Debug.LogWarning($"Band stem '{part.Clip.name}' is not ready or does not match the BGM loop.");
                continue;
            }

            int i = (int)part.Instrument;
            if (i < 0 || i >= _stems.Length || _stems[i].clip != null) continue;
            AudioSource stem = _stems[i];
            stem.clip = part.Clip;
            _levels[i] = _enabled[i] ? 1f : 0f;
            _gains[i] = part.Gain;
            _changeAt[i] = _start;
            stem.volume = _baseVolume * _gains[i] * _levels[i];
            stem.PlayScheduled(_start);
        }
    }

    public void Update()
    {
        if (!_playing) return;
        double now = AudioSettings.dspTime;
        for (int i = 0; i < _stems.Length; i++)
        {
            AudioSource stem = _stems[i];
            if (stem.clip == null || now < _changeAt[i]) continue;
            float target = _enabled[i] ? 1f : 0f;
            if (_levels[i] == target) continue;
            _levels[i] = Mathf.MoveTowards(_levels[i], target, Time.unscaledDeltaTime / FadeDuration);
            stem.volume = _baseVolume * _gains[i] * _levels[i];
        }

        // The achievement refers to a real simultaneous stem mix, not enabled settings alone.
        CGameManager manager = CGameManager.Instance;
        if (manager != null && !manager.Achievements.EnsembleComplete && manager.CanMakeDrinks && now >= _start)
        {
            bool ensemble = _stems.Length == 4;
            for (int i = 0; i < _stems.Length && ensemble; i++)
                ensemble = _enabled[i] && _stems[i].clip != null && _stems[i].isPlaying && _levels[i] > .99f;
            if (ensemble) manager.RecordBandEnsemble();
        }
    }

    public void Stop()
    {
        if (!_playing) return;
        _playing = false;
        foreach (AudioSource stem in _stems)
        {
            stem.Stop();
            stem.clip = null;
            stem.volume = 0f;
        }
    }
}
