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
    internal static tk2dSpriteAnimation Effects { get; } = CreateLibrary("Drifter Effect Anims");

    /// <summary>Clips named like a vanilla one ("DownSlash") replace that pose on this crest.</summary>
    internal static tk2dSpriteAnimation Hornet { get; } = CreateLibrary("Drifter Hornet Anims");

    internal static void Fill(tk2dSpriteAnimation hunter, tk2dSpriteAnimation shaman, tk2dSpriteAnimation wanderer)
    {
        // Attack effect clips need two trigger frames, which turn the hitbox on and off. Dash
        // attacks are the exception: one trigger keeps it on until the attack ends.
        SetClips(Effects);
        SetClips(Hornet);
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
