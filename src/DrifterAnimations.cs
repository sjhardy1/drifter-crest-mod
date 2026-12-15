using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using WrapMode = tk2dSpriteAnimationClip.WrapMode;

namespace DrifterCrest;

/// <summary>
/// Animations assembled out of frames from vanilla crests. The libraries have to exist when
/// the crest is registered, but the vanilla frames are only available once a save is loaded,
/// so <see cref="Fill"/> adds the clips later.
/// </summary>
internal static class DrifterAnimations
{
    // Attack effects. Except for dash attacks, Needleforge expects two trigger frames that
    // turn the hitbox on and off.
    internal const string Pierce = "Drifter Pierce";
    internal const string Gust = "Drifter Gust";
    internal const string Gale = "Drifter Gale";
    internal const string Tornado = "Drifter Tornado";
    internal const string Spin = "Drifter Spin";
    internal const string DashSpin = "Drifter Dash Spin";

    // Hornet's poses during the down attack, which controls her movement.
    internal const string DownGust = "Drifter DownGust";
    internal const string Charge = "Drifter Charge";
    internal const string GaleDown = "Drifter Gale Down";

    /// <summary>How long the dash attack's two spins take together.</summary>
    internal const float DashSpinTime = 0.38f;

    /// <summary>How long the down attack's blasts deal damage.</summary>
    internal const float GustTime = 0.2f, GaleTime = 0.3f;

    internal static tk2dSpriteAnimation Effects { get; } = CreateLibrary("Drifter Effect Anims");

    /// <summary>Clips named like a vanilla one ("Slash") replace that pose on this crest.</summary>
    internal static tk2dSpriteAnimation Hornet { get; } = CreateLibrary("Drifter Hornet Anims");

    internal static void Fill(tk2dSpriteAnimation hunter, tk2dSpriteAnimation beast, tk2dSpriteAnimation shaman)
    {
        SetClips(Effects,
            Clip(Pierce, 24, Frames(hunter, "DashStabEffect", 0, 1, 2, 3, 4), triggers: [0, 3]),
            // Never seen: the blasts and the tornado draw themselves. These only time the hitboxes,
            // a little longer than they deal damage.
            Timing(hunter, Gust, GustTime),
            Timing(hunter, Gale, GaleTime),
            Timing(hunter, Tornado, Settings.TornadoDuration.Value + 0.1f),
            // One full turn: the arc sweeping round into a full circle, then trailing away.
            Clip(Spin, 14, Frames(beast, "SpinBall Effect", 0, 1, 2, 3, 6), triggers: [1, 4]),
            // Two turns. Dash attacks deal damage for the whole clip.
            Clip(DashSpin, 11f / DashSpinTime, Frames(beast, "SpinBall Effect", 0, 1, 2, 3, 4, 5, 2, 3, 4, 5, 6)));

        SetClips(Hornet,
            // A forward thrust instead of a swing.
            Clip("Slash", 20, Frames(hunter, "Dash Attack", 0, 1, 2, 2, 2)),
            Clip("SlashAlt", 20, Frames(hunter, "Dash Attack", 0, 1, 2, 2, 2)),
            Clip(DownGust, 18, Frames(shaman, "DownSlash", 0, 1, 2, 3, 4, 5, 6)),
            Clip(Charge, 15, Frames(shaman, "BindCharge Air", 0, 1, 2, 3, 4, 5, 6), loopStart: 4),
            Clip(GaleDown, 18, Frames(shaman, "DownSlash", 2, 3, 4, 5, 6)),
            // The needle strike: Hunter's wind-up, then one slow turn curled into a ball, each
            // pose held twice. The first trigger starts the slash, the second gives back control.
            Clip("Slash_Charged", 22,
                Frames(hunter, "Slash_Charged", 0, 1, 2).Concat(Frames(beast, "SpinBall", 0, 0, 1, 1, 2, 2, 3, 3, 4)),
                triggers: [3, 11]),
            // The dash attack takes Beast's leap, with a spin instead of the slash at the end.
            Clip("Dash Attack Antic", 24, Frames(beast, "Dash Attack Antic", 0, 1)),
            Clip("Dash Attack Leap", 16, Frames(beast, "Dash Attack Leap", 0, 1)),
            Clip("Dash Attack Slash", 10f / DashSpinTime, Frames(beast, "SpinBall", 1, 2, 3, 2, 3, 2, 3, 2, 3, 4)));
    }

    private static tk2dSpriteAnimation CreateLibrary(string name)
    {
        GameObject go = new(name);
        Object.DontDestroyOnLoad(go);
        tk2dSpriteAnimation library = go.AddComponent<tk2dSpriteAnimation>();
        library.clips = [];
        return library;
    }

    private static void SetClips(tk2dSpriteAnimation library, params tk2dSpriteAnimationClip[] clips)
    {
        library.clips = clips;
        library.isValid = false;
        library.ValidateLookup();
    }

    /// <summary>A clip that's never shown, and turns the hitbox on for <paramref name="seconds"/>.</summary>
    private static tk2dSpriteAnimationClip Timing(tk2dSpriteAnimation hunter, string name, float seconds)
    {
        return Clip(name, 10f / seconds, Frames(hunter, "DashStabEffect", 0, 1, 2, 3, 4, 4, 4, 4, 4, 4, 4), triggers: [0, 10]);
    }

    internal static IEnumerable<tk2dSpriteAnimationFrame> Frames(tk2dSpriteAnimation library, string clip, params int[] indices)
    {
        tk2dSpriteAnimationFrame[] source = library.GetClipByName(clip).frames;
        return indices.Select(i => source[Mathf.Min(i, source.Length - 1)]);
    }

    internal static tk2dSpriteAnimationClip Clip(
        string name, float fps, IEnumerable<tk2dSpriteAnimationFrame> frames, int[]? triggers = null, int? loopStart = null)
    {
        return new tk2dSpriteAnimationClip
        {
            name = name,
            fps = fps,
            wrapMode = loopStart == null ? WrapMode.Once : WrapMode.LoopSection,
            loopStart = loopStart ?? 0,
            // Copies, so that the triggers on the vanilla frames aren't changed.
            frames = [.. frames.Select((frame, i) => new tk2dSpriteAnimationFrame
            {
                spriteCollection = frame.spriteCollection,
                spriteId = frame.spriteId,
                triggerEvent = triggers != null && triggers.Contains(i),
            })],
        };
    }
}
