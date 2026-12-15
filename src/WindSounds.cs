using System;
using System.Collections.Generic;
using System.Linq;
using BepInEx.Configuration;
using UnityEngine;
using UnityEngine.Audio;
using Object = UnityEngine.Object;
using Random = UnityEngine.Random;

namespace DrifterCrest;

/// <summary>
/// Plays sounds by name: the mod's own wind sounds, or the game's, such as the whoosh of a dash.
/// The game's come from what's already loaded along with Hornet.
/// </summary>
internal static class WindSounds
{
    private const int Voices = 12;

    private static readonly Dictionary<string, AudioClip?> _clips = [];
    private static readonly AudioSource[] _sources = new AudioSource[Voices];
    private static AudioMixerGroup? _mixer;
    private static int _next;

    /// <summary>Runs every time a save is loaded.</summary>
    internal static void Setup(HeroController hc)
    {
        if (hc.TryGetComponent(out AudioSource heroAudio))
            _mixer = heroAudio.outputAudioMixerGroup;
        foreach (AudioSource source in _sources)
            if (source)
                source.outputAudioMixerGroup = _mixer;
    }

    /// <summary>Plays a sound named by a setting, at Hornet's volume, slightly varied in pitch.</summary>
    /// <param name="volume">Above 1, the sound plays twice over at once, to be louder still.</param>
    internal static AudioSource? Play(ConfigEntry<string> sound, float volume = 1f, float pitch = 1f, float pitchVariance = 0.05f)
    {
        AudioClip? clip = Find(sound.Value);
        if (!clip)
            return null;
        float loudness = volume * Settings.WindVolume.Value;
        pitch += Random.Range(-pitchVariance, pitchVariance);
        AudioSource source = Voice(clip!, Mathf.Clamp01(loudness), pitch);
        if (loudness > 1f)
            Voice(clip!, Mathf.Clamp01(loudness - 1f), pitch);
        return source;
    }

    private static AudioSource Voice(AudioClip clip, float volume, float pitch)
    {
        AudioSource source = NextSource();
        source.Stop();
        source.clip = clip;
        source.volume = volume;
        source.pitch = pitch;
        source.Play();
        return source;
    }

    private static AudioClip? Find(string name)
    {
        name = name.Trim();
        if (name.Length == 0)
            return null;
        if (_clips.TryGetValue(name, out AudioClip? cached) && cached)
            return cached;

        // The mod's own sounds first, then the game's.
        AudioClip? clip = Art.LoadSound(name)
            ?? Resources.FindObjectsOfTypeAll<AudioClip>().FirstOrDefault(c => c.name == name)
            ?? FromLoadedBundles(name);
        if (!clip)
            DrifterCrestPlugin.Log.LogWarning($"Couldn't find the sound \"{name}\".");
        _clips[name] = clip;
        return clip;
    }

    /// <summary>
    /// Sounds that nothing has played yet aren't in memory, but the bundles they're in are
    /// loaded already, so they can be read from those.
    /// </summary>
    private static AudioClip? FromLoadedBundles(string name)
    {
        string suffix = "/" + name.ToLowerInvariant() + ".";
        foreach (AssetBundle bundle in AssetBundle.GetAllLoadedAssetBundles())
        {
            if (!bundle || bundle.isStreamedSceneAssetBundle)
                continue;
            string[] names;
            try
            {
                names = bundle.GetAllAssetNames();
            }
            catch (Exception)
            {
                continue;
            }
            string? path = Array.Find(names, n => n.Contains(suffix));
            if (path != null && bundle.LoadAsset<AudioClip>(path) is AudioClip clip && clip)
                return clip;
        }
        return null;
    }

    private static AudioSource NextSource()
    {
        _next = (_next + 1) % Voices;
        if (!_sources[_next])
        {
            GameObject go = new($"Drifter Sound {_next}");
            Object.DontDestroyOnLoad(go);
            AudioSource source = go.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0f;
            source.outputAudioMixerGroup = _mixer;
            _sources[_next] = source;
        }
        return _sources[_next];
    }
}
