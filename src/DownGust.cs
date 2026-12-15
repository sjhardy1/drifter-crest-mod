using HarmonyLib;
using HutongGames.PlayMaker;
using Silksong.FsmUtil;
using UnityEngine;

namespace DrifterCrest;

/// <summary>
/// The down attack. A tap shoots a blast of air straight down. Holding the button keeps Hornet
/// floating in place while she gathers the wind, and then shoots a much bigger blast that
/// bounces her far higher off whatever it hits.
/// </summary>
/// <remarks>
/// Runs as states of the hero's "Crest Attacks" FSM, like Shaman's down attack, so taking damage
/// or leaving the room ends it cleanly. Hits are reported by the vanilla reaction FSM on each
/// blast, which sends "ATTACK LANDED".
/// </remarks>
internal sealed class DownGust : FsmStateAction
{
    internal const string EventName = "DRIFTER DOWNSLASH";

    private enum Phase { Gust, Charge, Gale }

    private static HeroSlashBounceConfig? _bigBounce;

    private HeroController _hc = null!;
    private Phase _phase;
    private float _timer;
    private AudioSource? _chargeSound;

    /// <summary>Until when the next bounce is the big one, because the charged blast hit.</summary>
    private static float _bigBounceUntil = -1f;

    /// <summary>Whether the last blast was the charged one.</summary>
    internal static bool LastWasGale { get; private set; }

    internal static void QueueBigBounce() => _bigBounceUntil = Time.time + 1f;

    internal static bool TakeBigBounce()
    {
        bool big = Time.time <= _bigBounceUntil;
        _bigBounceUntil = -1f;
        return big;
    }

    private static bool AttackHeld => InputHandler.Instance.inputActions.Attack.IsPressed;

    /// <summary>Adds the down attack's states to the FSM. See <c>HeroConfigNeedleforge.FsmEdit</c>.</summary>
    internal static void Edit(PlayMakerFSM fsm, FsmState start, out FsmState[] endStates)
    {
        start.AddAction(new DownGust());
        FsmState bounce = fsm.AddState("Drifter Down Bounce");
        bounce.AddAction(new DownGustBounce());

        // The same reactions as Shaman's down attack.
        start.AddTransition("ATTACK LANDED", bounce.Name);
        start.AddTransition("BOUNCE TINKED", bounce.Name);
        start.AddTransition("BOUNCE CANCEL", "End");
        start.AddTransition("LEAVING SCENE", "End");
        endStates = [start, bounce];
    }

    public override void OnEnter()
    {
        _hc = HeroController.instance;
        _bigBounceUntil = -1f;
        LastWasGale = false;
        SetFsmBool("In Crest Attack", true);
        SetFsmBool("Disabled Animation", true);
        _hc.RelinquishControlNotVelocity();
        _hc.StopAnimationControl();
        _hc.cState.downAttacking = true;
        // Falling doesn't stop for the small blast, but doesn't speed up either.
        Vector2 v = _hc.rb2d.linearVelocity;
        _hc.rb2d.linearVelocity = new Vector2(v.x * 0.6f, Mathf.Max(v.y, -8f));

        _phase = Phase.Gust;
        _timer = 0f;
        PlayPose(DrifterAnimations.DownGust);
        Blast(DrifterMoveset.Gust, Settings.GustWidth.Value, Settings.GustHeight.Value, big: false);
    }

    public override void OnUpdate()
    {
        _timer += Time.deltaTime;
        switch (_phase)
        {
            case Phase.Gust:
                if (_timer < Settings.HoldTime.Value)
                    break;
                if (AttackHeld && !_hc.CheckTouchingGround())
                    StartCharge();
                else if (_timer >= DrifterAnimations.GustTime)
                    Finish();
                break;

            case Phase.Charge:
                _hc.rb2d.linearVelocity = Vector2.zero;
                Gather();
                if (!AttackHeld)
                    Finish();
                else if (_timer >= Settings.ChargeTime.Value)
                    StartGale();
                break;

            case Phase.Gale:
                _hc.rb2d.linearVelocity = Vector2.zero;
                if (_timer >= DrifterAnimations.GaleTime)
                    Finish();
                break;
        }
    }

    public override void OnExit()
    {
        // The reaction FSM's "ATTACK LANDED" brings the bounce state next, which needs to know
        // which blast it was.
        LastWasGale = _phase == Phase.Gale;
        _hc.AffectedByGravity(true);
        if (_chargeSound)
            _chargeSound!.Stop();
        _chargeSound = null;
        DrifterMoveset.Gust.EndAttack();
        DrifterMoveset.Gale.EndAttack();
    }

    private new void Finish() => Fsm.Event(FsmEvent.Finished);

    private void StartCharge()
    {
        _phase = Phase.Charge;
        _timer = 0f;
        _hc.AffectedByGravity(false);
        _hc.rb2d.linearVelocity = Vector2.zero;
        DrifterMoveset.Gust.EndAttack();
        PlayPose(DrifterAnimations.Charge);
        _chargeSound = WindSounds.Play(Settings.ChargeSound, 1f, pitchVariance: 0f);
    }

    private void StartGale()
    {
        _phase = Phase.Gale;
        _timer = 0f;
        if (_chargeSound)
            _chargeSound!.Stop();
        PlayPose(DrifterAnimations.GaleDown);
        Blast(DrifterMoveset.Gale, Settings.GaleWidth.Value, Settings.GaleHeight.Value, big: true);
        GlobalSettings.Camera.MainCameraShakeManager.DoShake(GlobalSettings.Camera.AverageShakeQuick, _hc, doFreeze: false);
    }

    /// <summary>The wind gathering around Hornet while she charges, faster as it builds up.</summary>
    private void Gather()
    {
        Vector2 centre = _hc.transform.position;
        float progress = _timer / Settings.ChargeTime.Value;
        if (Random.value < 0.35f + progress * 0.5f)
            WindFx.Gather(centre, Random.Range(1.8f, 2.6f), 1);
        // A ring every so often, closing in on her.
        if (Mathf.FloorToInt((_timer - Time.deltaTime) / 0.18f) != Mathf.FloorToInt(_timer / 0.18f))
            WindSprites.Play(WindSprites.Kind.Ring, centre + Vector2.down * 0.6f, 0f, 3.2f, 0.35f, 0.22f, 0.7f);
    }

    private void Blast(Needleforge.Attacks.DownAttack attack, float width, float height, bool big)
    {
        attack.StartAttack();
        Vector2 feet = new(_hc.transform.position.x, _hc.col2d.bounds.min.y);
        float time = big ? DrifterAnimations.GaleTime + 0.2f : DrifterAnimations.GustTime + 0.12f;
        // The blast itself: a cone of rushing air, inside it a faster core, both stopping at
        // whatever floor is below. The small one follows Hornet as she falls.
        Transform? follow = big ? null : _hc.transform;
        WindColumn.Play(feet, Vector2.down, width * 0.5f, width, height, time, flow: big ? 34f : 26f,
            alpha: 1f, shoot: big ? 0.08f : 0.05f, follow: follow);
        WindColumn.Play(feet, Vector2.down, width * 0.25f, width * 0.55f, height, time * 0.85f, flow: big ? 48f : 38f,
            alpha: 0.8f, shoot: big ? 0.06f : 0.04f, follow: follow);
        WindSprites.Play(WindSprites.Kind.Puff, feet, 0f, width * (big ? 1.1f : 0.9f), 1.6f, big ? 0.4f : 0.28f);
        WindSprites.Play(WindSprites.Kind.Ring, feet + Vector2.down * 0.2f, 0f, width * 0.7f, 1.8f, 0.25f, 0.9f);
        WindFx.Gust(feet, Vector2.down, big ? 22 : 10, big ? 34f : 24f, width * 0.4f, big ? 1.6f : 1.2f);

        // Where it hits the floor, the air spreads out along it.
        float floor = Walls.Cast(feet, Vector2.down, height);
        if (floor < height)
        {
            Vector2 impact = feet + Vector2.down * floor;
            WindSprites.Play(WindSprites.Kind.Ring, impact + Vector2.up * 0.15f, 0f, width * 1.1f, big ? 2.4f : 1.9f, big ? 0.45f : 0.3f);
            WindSprites.Play(WindSprites.Kind.Puff, impact + Vector2.up * 0.4f, 0f, width, 1.5f, 0.3f, 0.8f);
            foreach (Vector2 side in new[] { Vector2.left, Vector2.right })
            {
                WindColumn.Play(impact + Vector2.up * 0.35f, side, 0.6f, big ? 1.1f : 0.8f, width * (big ? 1f : 0.8f),
                    time * 0.8f, flow: 24f, alpha: 0.75f, shoot: 0.07f);
                WindFx.Gust(impact + Vector2.up * 0.2f, side, big ? 9 : 5, big ? 26f : 18f, 0.2f, 1.1f);
            }
        }
        WindSounds.Play(big ? Settings.GaleSound : Settings.GustSound, big ? 1.8f : 1.4f);
    }

    private void PlayPose(string clip) =>
        _hc.AnimCtrl.animator.Play(DrifterAnimations.Hornet.GetClipByName(clip));

    private void SetFsmBool(string name, bool value)
    {
        FsmBool? variable = Fsm.Variables.FindFsmBool(name);
        if (variable != null)
            variable.Value = value;
    }

    /// <summary>How the charged blast bounces Hornet: like a pogo, but for longer.</summary>
    internal static HeroSlashBounceConfig BigBounce(HeroController hc)
    {
        if (!_bigBounce)
            _bigBounce = ScriptableObject.CreateInstance<HeroSlashBounceConfig>();
        HeroSlashBounceConfig normal = HeroSlashBounceConfig.Default;
        // A pogo rises for the jump steps left after JumpSteps, so starting lower rises for longer.
        int rise = Mathf.Max(hc.JUMP_STEPS - normal.JumpSteps, 1);
        int bigRise = Mathf.RoundToInt(rise * Settings.GaleBounce.Value);
        _bigBounce!.jumpSteps = hc.JUMP_STEPS - bigRise;
        // Low enough that letting go of jump doesn't cut it short.
        _bigBounce.jumpedSteps = normal.JumpedSteps - bigRise;
        return _bigBounce;
    }
}

/// <summary>Bounces Hornet off what a blast hit, then hands control back.</summary>
internal sealed class DownGustBounce : FsmStateAction
{
    public override void OnEnter()
    {
        HeroController hc = HeroController.instance;
        hc.rb2d.linearVelocity = Vector2.zero;
        // The bounce itself happens when the "End" state gives back control.
        hc.SetStartWithDownSpikeBounce();
        if (DownGust.LastWasGale)
            DownGust.QueueBigBounce();
        Updraft.Play(hc, DownGust.LastWasGale ? 1.7f : 1f);
        Finish();
    }
}

/// <summary>Swaps in the big bounce when it was the charged blast that hit.</summary>
[HarmonyPatch(typeof(HeroController), nameof(HeroController.DownspikeBounce))]
internal static class GaleBouncePatch
{
    private static void Prefix(HeroController __instance, ref HeroSlashBounceConfig? bounceConfig)
    {
        if (DownGust.TakeBigBounce() && DrifterCrestPlugin.Crest.IsEquipped)
            bounceConfig = DownGust.BigBounce(__instance);
    }
}
