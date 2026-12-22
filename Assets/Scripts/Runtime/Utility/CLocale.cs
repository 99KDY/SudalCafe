using System;
using System.Collections.Generic;
using Newtonsoft.Json;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Loads one pair of editable locale files once. The Korean table is also the fallback.
/// Game IDs and save data are independent of the language.
/// </summary>
public static class CLocale
{
    private const string Preference = "SudalCafe.Locale";
    private const string Korean = "ko";
    private const string English = "en";
    private static Dictionary<string, string> _ko, _en;
    private static Dictionary<string, string> _koKeys, _enKeys;
    private static string _language;

    public static event Action Changed;
    public static string Language
    {
        get { EnsureLoaded(); return _language; }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Reset()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        Changed = null;
        _ko = _en = _koKeys = _enKeys = null;
        _language = null;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Initialize()
    {
        EnsureLoaded();
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    public static string Get(string key, string koreanFallback)
    {
        EnsureLoaded();
        if (string.IsNullOrEmpty(key)) return koreanFallback ?? string.Empty;
        if (_language == English && _en.TryGetValue(key, out string translated) && !string.IsNullOrEmpty(translated))
            return translated;
        if (_ko.TryGetValue(key, out string source) && !string.IsNullOrEmpty(source))
            return source;
        return koreanFallback ?? string.Empty;
    }

    // For existing authored labels and serialized dialogue. New strings should use stable keys.
    public static string Translate(string koreanSource)
    {
        if (string.IsNullOrEmpty(koreanSource)) return koreanSource;
        EnsureLoaded();
        if (_language == Korean) return koreanSource;
        return _koKeys.TryGetValue(koreanSource, out string key) ? Get(key, koreanSource) : koreanSource;
    }

    public static void SetLanguage(string code)
    {
        EnsureLoaded();
        if (code != Korean && code != English) return;
        if (code == _language) return;
        string previous = _language;
        _language = code;
        PlayerPrefs.SetString(Preference, code);
        PlayerPrefs.Save();

        // Change labels already on screen. Runtime controls with formatted/numeric
        // values subscribe to Changed so their presentation is recomputed.
        for (int i = 0; i < SceneManager.sceneCount; i++)
            RefreshScene(SceneManager.GetSceneAt(i), previous);
        Changed?.Invoke();
        Canvas.ForceUpdateCanvases();
    }

    private static void EnsureLoaded()
    {
        if (_ko != null) return;
        _language = PlayerPrefs.GetString(Preference, Korean) == English ? English : Korean;
        _ko = Load(Korean);
        _en = Load(English);
        _koKeys = BuildReverse(_ko);
        _enKeys = BuildReverse(_en);
    }

    private static Dictionary<string, string> Load(string code)
    {
        TextAsset file = Resources.Load<TextAsset>("Locales/" + code);
        if (file == null)
        {
            Debug.LogWarning("Locale file missing: " + code);
            return new Dictionary<string, string>(StringComparer.Ordinal);
        }
        try
        {
            var table = JsonConvert.DeserializeObject<Dictionary<string, string>>(file.text);
            return table ?? new Dictionary<string, string>(StringComparer.Ordinal);
        }
        catch (JsonException exception)
        {
            Debug.LogError("Could not read locale " + code + ": " + exception.Message);
            return new Dictionary<string, string>(StringComparer.Ordinal);
        }
    }

    private static Dictionary<string, string> BuildReverse(Dictionary<string, string> table)
    {
        var result = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (KeyValuePair<string, string> entry in table)
        {
            if (string.IsNullOrEmpty(entry.Value)) continue;
            if (!result.TryGetValue(entry.Value, out string current) ||
                ReversePriority(entry.Key) > ReversePriority(current))
                result[entry.Value] = entry.Key;
        }
        return result;
    }

    // Prefer semantic data/UI keys over artwork captions containing PC-only key hints.
    private static int ReversePriority(string key)
    {
        if (key.StartsWith("ui.art.", StringComparison.Ordinal)) return 0;
        if (key.StartsWith("ui.authored.", StringComparison.Ordinal)) return 1;
        return key.StartsWith("ui.", StringComparison.Ordinal) ? 2 : 3;
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (Language == English) RefreshScene(scene, Korean);
    }

    private static void RefreshScene(Scene scene, string previous)
    {
        if (!scene.IsValid() || !scene.isLoaded) return;
        Dictionary<string, string> sourceKeys = previous == English ? _enKeys : _koKeys;
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            foreach (TMP_Text text in root.GetComponentsInChildren<TMP_Text>(true))
            {
                if (string.IsNullOrEmpty(text.text) || !sourceKeys.TryGetValue(text.text, out string key)) continue;
                string next = Get(key, text.text);
                if (text.text != next) text.text = next;
            }
        }
    }
}
