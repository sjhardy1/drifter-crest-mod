using System;
using BepInEx.Configuration;

namespace DrifterCrest;

/// <summary>
/// Everything that can be changed in BepInEx/config/io.github.sjhardy1.driftercrest.cfg.
/// The names of sections and settings are how the file refers to them, so renaming one resets
/// it for everybody who has changed it.
/// </summary>
internal static class Settings
{
    private static ConfigFile _file = null!;

    internal static void Init(ConfigFile file)
    {
        _file = file;
        bool saves = file.SaveOnConfigSet;
        file.SaveOnConfigSet = false; // otherwise it's written again for every single setting

        // Settings are added here as the crest's features are made, one section per attack or tool.

        file.Save();
        file.SaveOnConfigSet = saves;
    }

    /// <summary>Picks up changes that were made to the file while the game was running.</summary>
    internal static void Reload()
    {
        try
        {
            _file.Reload();
        }
        catch (Exception e)
        {
            DrifterCrestPlugin.Log.LogWarning($"Couldn't read the settings again: {e.Message}");
        }
    }

    internal static ConfigEntry<float> Damage(string section, string key, float value) => Number(
        section, key, value, 0f, 20f, "Damage, as a multiple of the needle's.");

    internal static ConfigEntry<float> Size(string section, string key, string what) => Number(
        section, key, 1f, 0.25f, 4f, $"Makes {what} this many times bigger than usual.");

    internal static ConfigEntry<float> Number(
        string section, string key, float value, float min, float max, string description) =>
        _file.Bind(section, key, value, new ConfigDescription(description, new AcceptableValueRange<float>(min, max)));

    internal static ConfigEntry<int> Whole(
        string section, string key, int value, int min, int max, string description) =>
        _file.Bind(section, key, value, new ConfigDescription(description, new AcceptableValueRange<int>(min, max)));
}
