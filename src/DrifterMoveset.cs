using System;
using Needleforge.Data;

namespace DrifterCrest;

/// <summary>
/// Defines the crest's attacks. Until they're designed, every attack falls back to Hunter's.
/// In hitboxes, negative X is in front of Hornet; rotation and scale are applied to the hitbox
/// as well as the sprite.
/// </summary>
internal static class DrifterMoveset
{
    internal static void Setup(CrestData crest)
    {
        MovesetData moveset = crest.Moveset;

        // When the attacks are made: moveset.HeroConfig has to be set first, then
        // Slash, AltSlash, WallSlash, UpSlash, DownSlash, DashSlash and ChargedSlash.

        ApplySettings(moveset);
        moveset.OnInitialized += () => OnInitialized(moveset);
    }

    /// <summary>Also changes attacks that have already been created.</summary>
    private static void ApplySettings(MovesetData moveset)
    {
    }

    /// <summary>Runs every time a save is loaded, once Hornet and the attack objects exist.</summary>
    private static void OnInitialized(MovesetData moveset)
    {
        try
        {
            Settings.Reload();
            ApplySettings(moveset);

            DrifterAnimations.Fill(
                hunter: VanillaReferences.GetLibraryForCrestType(VanillaCrest.HUNTER)!,
                shaman: VanillaReferences.GetLibraryForCrestType(VanillaCrest.SHAMAN)!,
                wanderer: VanillaReferences.GetLibraryForCrestType(VanillaCrest.WANDERER)!);
        }
        catch (Exception e)
        {
            // An exception here would stop every other modded crest from initializing too.
            DrifterCrestPlugin.Log.LogError($"Couldn't set up the Drifter moveset: {e}");
        }
    }
}
