using System;
using System.Collections;
using System.Linq;
using HutongGames.PlayMaker;
using HutongGames.PlayMaker.Actions;
using Silksong.FsmUtil;
using TeamCherry.Localization;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace DrifterCrest;

/// <summary>
/// The altar that Hornet binds the crest from. The game only has it inside of its own chapels,
/// so it's taken out of one of them.
/// </summary>
internal static class ChapelShrine
{
    /// <summary>The Chapel of the Reaper. Its altar is the one that needs the fewest changes.</summary>
    private const string DonorScene = "Greymoor_20c";

    private const string ShrineName = "Crest Get Shrine";

    /// <summary>
    /// High enough for the body to lie on the bier that <see cref="ChapelDecor.Room"/> puts
    /// under it.
    /// </summary>
    private static readonly Vector2 Position = Chapel.AltarFloor + new Vector2(0f, 1.9f);

    /// <summary>The body that Hornet stabs: the shrouded pilgrim of the Chapel of the Wanderer.</summary>
    private const string FigureClip = "Wanderer Figure Stab";

    /// <summary>
    /// How far behind the altar the body is: behind Hornet and the cloth on the bier, so that it
    /// lies in the cloth, but still in front of the candles and stones round it.
    /// </summary>
    private const float FigureDepth = 0.22f;

    /// <summary>
    /// Darkens the body's colours a little towards the room's, since it's lit like the Chapel of
    /// the Wanderer's.
    /// </summary>
    internal static readonly Color FigureTint = new(0.8f, 0.77f, 0.74f);

    private static GameObject? _shrine;

    private static readonly SceneDonor Donor = new(DonorScene);

    internal static bool IsNeeded => DrifterCrestPlugin.Crest.ToolCrest is { } crest && crest && !crest.IsUnlocked;

    internal static bool IsCrestTaken => DrifterCrestPlugin.Crest.ToolCrest is { } crest && crest && crest.IsUnlocked;

    internal static bool IsLoaded => _shrine;

    /// <summary>Logs and gives up on failure. The chapel is still usable, just without its altar.</summary>
    internal static IEnumerator Load()
    {
        Release();
        yield return Donor.Load(TakeShrine);
        if (!_shrine)
            DrifterCrestPlugin.Log.LogError("Couldn't find the altar.");
    }

    private static void TakeShrine(Scene scene)
    {
        _shrine = Chapel.InScene<Transform>(scene).FirstOrDefault(t => t.name == ShrineName)?.gameObject;
        if (!_shrine)
            return;

        // It tries to move these out of itself while it's being turned on, which isn't
        // possible. The marker is for waking up inside of the chapel.
        foreach (string unused in (string[])["Active After Crest Get", "Death Respawn Marker"])
        {
            if (_shrine!.transform.Find(unused) is { } child && child)
                Object.DestroyImmediate(child.gameObject);
        }
        SceneDonor.Keep(_shrine!);
        ChapelDecor.Borrow(scene);
    }

    internal static void Place(Scene scene)
    {
        if (!_shrine)
            return;
        GameObject shrine = _shrine!;
        SceneDonor.Move(shrine, scene);
        shrine.transform.position = new Vector3(Position.x, Position.y, shrine.transform.position.z);
        try
        {
            MakeDrifter(shrine);
        }
        catch (Exception e)
        {
            // Better without it than handing out the wrong crest or getting stuck.
            DrifterCrestPlugin.Log.LogError($"Couldn't change the altar's crest: {e}");
            Object.Destroy(shrine);
            return;
        }
        shrine.SetActive(true);
        ShowFigure(shrine);
    }

    /// <summary>Shows the body's first frame, which it would otherwise only change to once stabbed.</summary>
    private static void ShowFigure(GameObject shrine)
    {
        if (shrine.transform.Find("Crest Figure") is not { } body || !body)
            return;
        if (body.TryGetComponent(out tk2dSpriteAnimator figure) && figure.Library)
        {
            figure.Play(FigureClip);
            figure.Stop();
        }
        Vector3 position = body.localPosition;
        body.localPosition = new Vector3(position.x, position.y, FigureDepth);
        if (body.TryGetComponent(out tk2dSprite sprite))
            sprite.color = FigureTint;
    }

    /// <summary>The body, while the altar is in a room.</summary>
    internal static tk2dSprite? Figure =>
        _shrine && _shrine!.transform.Find("Crest Figure") is { } body && body
        && body.TryGetComponent(out tk2dSprite sprite) ? sprite : null;

    /// <summary>For when the chapel it's in has been unloaded.</summary>
    internal static void Release()
    {
        if (_shrine)
            Object.Destroy(_shrine);
        _shrine = null;
        ChapelDecor.ForgetBorrowed();
        Donor.Release();
    }

    private static void MakeDrifter(GameObject shrine)
    {
        ToolCrest crest = DrifterCrestPlugin.Crest.ToolCrest!;
        crest.itemNamePrefix = new LocalisedString("Tools", "UI_MSG_TITLE_CREST");
        crest.getPromptDesc = new LocalisedString($"Mods.{DrifterCrestPlugin.Id}", "CREST_DESC_PLAIN");
        crest.equipText = new LocalisedString("Tools", "UI_MSG_EQUIP_CREST");

        // What it says about the Reaper when playing the Needolin.
        if (shrine.TryGetComponent(out NeedolinTextOwner song))
            Object.DestroyImmediate(song);

        foreach (SpriteRenderer renderer in shrine.GetComponentsInChildren<SpriteRenderer>(includeInactive: true))
        {
            if (renderer.sprite && renderer.name.StartsWith("Crest__0004_reaper", StringComparison.Ordinal))
                ReplaceRune(renderer);
        }

        // The body that Hornet stabs. The sequence only ever shows frames of the animation that it
        // has, so this one is the Wanderer's instead of the Reaper's.
        if (shrine.transform.Find("Crest Figure") is { } body && body
            && body.TryGetComponent(out tk2dSpriteAnimator figure) && figure.Library)
        {
            int clip = figure.Library.GetClipIdByName(FigureClip);
            if (clip < 0)
                throw new InvalidOperationException($"The figure has no {FigureClip} animation.");
            figure.DefaultClipId = clip;
        }

        PlayMakerFSM fsm = shrine.GetComponents<PlayMakerFSM>().First(fsm => fsm.FsmName == "Control");

        FsmState setCrest = fsm.MustGetState("Reaper");
        SetObjectValue crestObject = setCrest.Actions.OfType<SetObjectValue>().First();
        crestObject.objectValue.Value = crest;

        // It's normally finished by leaving for the crest's memory and coming back, which there
        // isn't one of. The screen is black at this point, so it just goes on with the ending.
        if (!fsm.ChangeTransition("State", "FINISHED", "Set Return"))
            throw new InvalidOperationException("The end of its sequence isn't where it's expected.");
        fsm.MustGetState("Take Control").RemoveActionsOfType<SetPlayerDataVariable>();

        // The doors are going to shut for good, so she has to wake up on the other side of them.
        fsm.MustGetState("Set Return").RemoveActionsOfType<SetDeathRespawnMarker>();

        // Hornet reappears where she is, which would've been the middle.
        fsm.MustGetState("Set Return").InsertMethod(0, _ => Guarded.Run(() =>
        {
            Transform hero = HeroController.instance.transform;
            hero.position = new Vector3(shrine.transform.position.x, hero.position.y, hero.position.z);
            Chapel.RespawnOutside();
            ChapelLights.PutOut(shrine.scene);
        }, "returning from taking the crest"));

        // This is what the autosave would be called.
        foreach (SetEnumValue autoSave in fsm.MustGetState("Reaper 2").Actions.OfType<SetEnumValue>())
            autoSave.enumValue.Value = AutoSaveName.NONE;

        // Entering a room normally turns this back off.
        fsm.MustGetState("End 2").InsertMethod(0, _ => PlayerData.instance.isInvincible = false);
    }

    private static void ReplaceRune(SpriteRenderer renderer)
    {
        float height = renderer.sprite.bounds.size.y;
        Sprite rune = DrifterCrestPlugin.Crest.RealSprite!;
        renderer.sprite = rune;
        renderer.transform.localScale *= height / rune.bounds.size.y;
    }
}
