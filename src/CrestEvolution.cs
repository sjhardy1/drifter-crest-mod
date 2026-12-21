using System;
using System.Collections;
using System.Linq;
using HarmonyLib;
using HutongGames.PlayMaker;
using HutongGames.PlayMaker.Actions;
using UnityEngine;

namespace DrifterCrest;

/// <summary>
/// The crest is found plain, and evolves once the Seamstress has shared enough of her memories
/// of a Drifter. As with the Hunter crest's upgrades, the evolved crest is a crest of its own,
/// <see cref="DrifterCrestPlugin.EvolvedName"/>, set as the plain one's upgraded version: once
/// it's unlocked, it takes the plain one's place, along with its tools and unlocked slots.
/// </summary>
internal static class CrestEvolution
{
    /// <summary>The memory lockets that the Seamstress has to have given.</summary>
    internal const int LocketsToEvolve = 2;

    private static readonly AccessTools.FieldRef<ToolCrest, ToolCrest> PreviousVersion =
        AccessTools.FieldRefAccess<ToolCrest, ToolCrest>("previousVersion");
    private static readonly AccessTools.FieldRef<ToolCrest, ToolCrest> UpgradedVersion =
        AccessTools.FieldRefAccess<ToolCrest, ToolCrest>("upgradedVersion");

    private static ToolCrest? Plain => DrifterCrestPlugin.Crest.ToolCrest is { } crest && crest ? crest : null;

    internal static ToolCrest? Evolved =>
        DrifterCrestPlugin.Evolved.ToolCrest is { } crest && crest ? crest : null;

    /// <summary>Whether the crest has evolved in this save file.</summary>
    internal static bool IsEvolved => Evolved is { } crest && crest.IsUnlocked;

    /// <summary>Whether the crest should evolve now.</summary>
    internal static bool IsDue =>
        Plain is { IsUnlocked: true } && !IsEvolved && SeamstressTalk.LocketsGiven >= LocketsToEvolve;

    /// <summary>Makes the evolved crest the plain one's upgraded version, as the game's are.</summary>
    internal static void Link()
    {
        if (Plain is not { } plain || Evolved is not { } evolved)
            return;
        PreviousVersion(evolved) = plain;
        UpgradedVersion(plain) = evolved;
    }

    /// <summary>
    /// For save files in which the Seamstress gave the lockets without the crest evolving,
    /// such as when the game was closed partway through: it evolves without any show.
    /// </summary>
    internal static void CatchUp()
    {
        if (!IsDue)
            return;
        Unlock();
    }

    internal static void Unlock()
    {
        Link();
        if (Evolved is { } evolved && !evolved.IsUnlocked)
        {
            evolved.Unlock();
            DrifterCrestPlugin.Log.LogInfo("The crest evolved.");
        }
    }

    [HarmonyPatch(typeof(ToolItemManager), "Awake")]
    [HarmonyAfter("io.github.needleforge")]
    private static class LinkPatch
    {
        private static void Postfix() => Link();
    }

    /// <summary>
    /// Eva only counts the slots of crests that haven't been upgraded, as she does the upgrading
    /// of the game's own. For this crest, the evolved one's count instead, so that evolving it
    /// doesn't take away the slots counted already.
    /// </summary>
    [HarmonyPatch(typeof(CountCrestUnlockPoints), nameof(CountCrestUnlockPoints.OnEnter))]
    private static class EvaPatch
    {
        private static void Postfix(CountCrestUnlockPoints __instance)
        {
            if (__instance.CrestList.Value is not ToolCrestList list || Plain is not { } plain
                || Evolved is not { } evolved || !plain.IsUpgradedVersionUnlocked || !list.Any(crest => crest == plain))
                return;
            var saved = evolved.SaveData.Slots;
            int unlocked = evolved.Slots.Where((slot, i) =>
                !slot.IsLocked || (saved != null && i < saved.Count && saved[i].IsUnlocked)).Count();
            __instance.StoreCurrentPoints.Value += unlocked;
            __instance.StoreMaxPoints.Value += evolved.Slots.Length;
        }
    }
}

/// <summary>
/// The crest evolving, the same way Eva upgrades the Hunter crest: Hornet powers up, the screen
/// flashes white and fades to black, Eva's message shows the crest evolving, and Hornet is
/// revealed with the evolved crest, which appears on the HUD. The waits, fades, message and
/// sounds are Eva's (see <see cref="EvolveScreen"/>); the gale around Hornet is this crest's own.
/// </summary>
internal sealed class EvolveSequence : GuardedAction
{
    /// <summary>How long Hornet powers up for before the flash. Eva's takes as long as she does.</summary>
    private const float PowerUpTime = 2.5f;

    /// <summary>A moment to see the memory locket arrive first.</summary>
    private const float LocketTime = 1f;

    /// <summary>
    /// The longest the sequence ever waits in one go is a few seconds, so if it hasn't moved on in
    /// this long, it has stopped without saying so, and it ends instead of leaving Hornet stuck.
    /// </summary>
    private const float StallTime = 20f;

    private Coroutine? _running;
    private bool _unlocked, _done, _wasPauseDisabled;
    private float _lastStep;

    protected override void Begin()
    {
        _unlocked = _done = false;
        _wasPauseDisabled = PlayerData.instance.disablePause;
        PlayerData.instance.disablePause = true;
        _lastStep = Time.unscaledTime;
        _running = Fsm.Owner.StartCoroutine(Guarded.Routine(Run(), Fail, () => _lastStep = Time.unscaledTime));
    }

    protected override void Step()
    {
        if (!_done && Time.unscaledTime - _lastStep > StallTime)
            Fail(new TimeoutException($"The crest's evolution stopped for {StallTime} seconds."));
    }

    protected override void End()
    {
        if (_running != null && Fsm.Owner)
            Fsm.Owner.StopCoroutine(_running);
        _running = null;
        if (_done)
            return;

        // Cut short: the crest evolves anyway, and Hornet and the screen go back to normal. Each
        // of these on its own, so that one going wrong doesn't keep the others from happening.
        if (!_unlocked)
        {
            Guarded.Run(CrestEvolution.Unlock, "evolving the crest");
            // She'd be wearing a crest that's been replaced otherwise.
            if (DrifterCrestPlugin.Crest.IsEquipped)
                Guarded.Run(() => ToolItemManager.AutoEquip(CrestEvolution.Evolved, markTemp: false, removeTools: false),
                    "equipping the evolved crest");
        }
        Guarded.Run(() => ScreenFaderUtils.Fade(ScreenFaderUtils.GetColour(), Color.clear, 0.5f), "clearing the screen");
        Guarded.Run(HeroController.instance.StartAnimationControl, "giving Hornet's animations back");
        PlayerData.instance.disablePause = _wasPauseDisabled;
        Guarded.Run(EvolveScreen.Release, "letting go of Eva's message");
    }

    private IEnumerator Run()
    {
        HeroController hc = HeroController.instance;
        tk2dSpriteAnimator animator = hc.AnimCtrl.animator;
        yield return new WaitForSeconds(LocketTime);
        // Normally loaded on the way into the room already.
        if (!EvolveScreen.IsLoaded)
            yield return EvolveScreen.Load();

        hc.RelinquishControl();
        hc.StopAnimationControl();
        animator.Play("Crest Shrine Powerup Loop");
        // Eva's sound lasts through the flash and the fade to black.
        WindSounds.Play(Settings.EvolveSound, 1f, pitchVariance: 0f);
        float swirl = 0f, ring = 0f;
        for (float timer = 0f; timer < PowerUpTime; timer += Time.deltaTime)
        {
            // The wind gathering round her, faster and faster.
            float progress = timer / PowerUpTime;
            Vector2 centre = hc.transform.position;
            swirl -= Time.deltaTime;
            ring -= Time.deltaTime;
            if (swirl <= 0f)
            {
                swirl = Mathf.Lerp(0.14f, 0.05f, progress);
                WindSwirl.Play(centre, Mathf.Lerp(1.6f, 1.1f, progress), 2, Mathf.Lerp(8f, 14f, progress), 1, 0.8f,
                    lifetime: 0.35f, follow: hc.transform);
            }
            if (ring <= 0f)
            {
                ring = Mathf.Lerp(0.45f, 0.2f, progress);
                WindRing.Play(centre, 3f, 0.9f, 0.7f, 0.4f, spin: 1.4f + progress * 2f, alpha: 0.6f + 0.4f * progress,
                    follow: hc.transform);
            }
            yield return null;
        }

        Vector2 burst = hc.transform.position;
        WindSprites.Play(WindSprites.Kind.Ring, burst, 0f, 3f, 2.4f, 0.45f);
        WindFx.Burst(burst, 16, 16f);
        WindSounds.Play(Settings.EvolveFlashSound, 1.4f);
        ScreenFaderUtils.Fade(Color.black, Color.white, 0f);
        yield return new WaitForSeconds(1f);
        ScreenFaderUtils.Fade(Color.white, Color.black, 2f);
        yield return new WaitForSeconds(2f);

        _unlocked = true;
        CrestEvolution.Unlock();
        yield return EvolveScreen.Show(DrifterCrestPlugin.Crest, DrifterCrestPlugin.Evolved);

        // Revealed, holding a pose, as the crest changes on the HUD.
        hc.StopAnimationControl();
        tk2dSpriteAnimationClip? collect = animator.GetClipByName("Collect Normal 2");
        if (collect != null)
            animator.PlayFromFrame(collect, collect.frames.Length - 1);
        yield return new WaitForSeconds(0.5f);
        ScreenFaderUtils.Fade(Color.black, Color.clear, 1f);
        yield return new WaitForSeconds(1f);
        SendToHud("IN");
        yield return new WaitForSeconds(0.5f);
        SendToHud("CREST CHANGE ANTIC");
        yield return new WaitForSeconds(1.75f);
        ToolItemManager.AutoEquip(CrestEvolution.Evolved, markTemp: false, removeTools: false);
        yield return new WaitForSeconds(3f);

        WindSounds.Play(Settings.EvolveEndSound, 0.8f);
        tk2dSpriteAnimationClip? end = animator.GetClipByName("Collect Normal 3");
        if (end != null)
        {
            animator.Play(end);
            yield return new WaitForSeconds(end.frames.Length / end.fps);
        }
        hc.StartAnimationControl();
        PlayerData.instance.disablePause = _wasPauseDisabled;
        EvolveScreen.Release();
        _done = true;
        _running = null;
        Finish();
    }

    /// <summary>Eva's events to the HUD, which show it again and ready the crest change.</summary>
    private static void SendToHud(string eventName)
    {
        GameObject? hud = FsmVariables.GlobalVariables.FindFsmGameObject("HUD Canvas")?.Value;
        if (!hud && GameCameras.instance is { } cameras && cameras && cameras.hudCanvasSlideOut)
            hud = cameras.hudCanvasSlideOut.gameObject;
        if (hud)
            FSMUtility.SendEventToGameObject(hud!, eventName);
        else
            DrifterCrestPlugin.Log.LogWarning("Couldn't find the HUD.");
    }
}
