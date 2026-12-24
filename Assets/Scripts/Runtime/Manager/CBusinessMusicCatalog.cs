using System;
using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(menuName = "Sudal Cafe/Business Music Catalog")]
public sealed class CBusinessMusicCatalog : ScriptableObject
{
    [SerializeField] private CBusinessTrack[] _tracks = Array.Empty<CBusinessTrack>();
    public IReadOnlyList<CBusinessTrack> Tracks => _tracks;

    public CBusinessTrack Find(string id)
    {
        foreach (CBusinessTrack track in _tracks)
            if (track != null && track.IsValid && string.Equals(track.Id, id, StringComparison.Ordinal))
                return track;
        return null;
    }
}

[Serializable]
public sealed class CBusinessTrack
{
    [SerializeField] private string _id;
    [SerializeField] private string _title;
    [SerializeField, Min(0)] private int _price;
    [SerializeField] private AudioClip _backing;
    [SerializeField, Min(1)] private int _barsPerLoop = 24;
    [SerializeField, Range(0f, 1f)] private float _volumeScale = 1f;
    [SerializeField] private CBandStem[] _stems = Array.Empty<CBandStem>();

    public string Id => _id;
    public string Title => CLocale.Get($"music.{_id}.title", _title);
    public int Price => Mathf.Max(0, _price);
    public AudioClip Backing => _backing;
    public int BarsPerLoop => _barsPerLoop;
    public float VolumeScale => _volumeScale;
    public IReadOnlyList<CBandStem> Stems => _stems;
    public bool IsValid => !string.IsNullOrWhiteSpace(_id) && _backing != null && _barsPerLoop > 0;
    internal bool IsReadyForPlayback(bool withStems)
    {
        if (_backing.loadState != AudioDataLoadState.Loaded) return false;
        if (withStems)
            foreach (CBandStem stem in _stems)
                if (MatchesBacking(stem) && stem.Clip.loadState == AudioDataLoadState.Loading)
                    return false;
        return true;
    }

    internal bool MatchesBacking(CBandStem stem) => stem != null && stem.Clip != null
        && stem.Clip.frequency == _backing.frequency && stem.Clip.samples == _backing.samples;

    internal void Prepare(bool withStems)
    {
        Load(_backing);
        if (withStems)
            foreach (CBandStem stem in _stems)
                if (MatchesBacking(stem)) Load(stem.Clip);
    }

    internal bool TryReleaseExcept(CBusinessTrack selected, CBusinessTrack playing, CBusinessTrack closed)
    {
        bool finished = Release(_backing);
        foreach (CBandStem stem in _stems) finished &= Release(stem?.Clip);
        return finished;

        bool Release(AudioClip clip)
        {
            if (clip == null || clip.preloadAudioData
                || (selected?.Uses(clip) ?? false) || (playing?.Uses(clip) ?? false) || (closed?.Uses(clip) ?? false))
                return true;
            if (clip.loadState == AudioDataLoadState.Loading) return false;
            if (clip.loadState == AudioDataLoadState.Loaded) clip.UnloadAudioData();
            return true;
        }
    }

    private bool Uses(AudioClip clip)
    {
        if (_backing == clip) return true;
        foreach (CBandStem stem in _stems)
            if (stem?.Clip == clip) return true;
        return false;
    }

    private static void Load(AudioClip clip)
    {
        if (clip.loadState == AudioDataLoadState.Unloaded) clip.LoadAudioData();
    }
}

[Serializable]
public sealed class CBandStem
{
    [SerializeField] private EBandInstrument _instrument;
    [SerializeField] private AudioClip _clip;
    [SerializeField, Range(0f, 1f)] private float _gain = 1f;
    public EBandInstrument Instrument => _instrument;
    public AudioClip Clip => _clip;
    public float Gain => _gain;
}
