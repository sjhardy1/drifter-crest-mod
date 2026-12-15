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

    private const string Landed = "ATTACK LANDED", Tinked = "BOUNCE TINKED";

    /// <summary>How long a blast keeps pushing Hornet up.</summary>
    private const float PushTime = 0.12f;

    private HeroController _hc = null!;
    private Phase _phase;
    private float _timer, _push;
    private AudioSource? _chargeSound;

    /// <summary>
    /// A hit by the small blast while the button was still down, which bounces Hornet once it's
    /// let go, unless she charges instead.
    /// </summary>
    private string? _heldBounce;

    /// <summary>Set while this action sends a held bounce on, so that it doesn't hold it again.</summary>
    private bool _sendingBounce;

    public DownGust() => HandlesOnEvent = true;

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
        _heldBounce = null;
        _sendingBounce = false;
        HandlesOnEvent = true;
        PlayPose(DrifterAnimations.DownGust);
        Blast(DrifterMoveset.Gust, Settings.GustWidth.Value, Settings.GustHeight.Value, big: false);
        _push = GustLift.Begin(_hc, Settings.GustPush.Value);
    }

    /// <summary>
    /// Holds back the small blast's bounce while the button is held, so that hitting an enemy
    /// doesn't stop Hornet from charging. Returning true keeps the event from changing state.
    /// </summary>
    public override bool Event(FsmEvent fsmEvent)
    {
        if (_sendingBounce || _phase != Phase.Gust || fsmEvent == null || fsmEvent.Name is not (Landed or Tinked))
            return false;
        if (!AttackHeld || _hc.CheckTouchingGround())
            return false;
        _heldBounce ??= fsmEvent.Name;
        return true;
    }

    /// <summary>Lets a held bounce happen after all, because Hornet let go instead of charging.</summary>
    private void SendHeldBounce()
    {
        string name = _heldBounce!;
        _heldBounce = null;
        _sendingBounce = true;
        Fsm.Event(FsmEvent.GetFsmEvent(name));
        _sendingBounce = false;
    }

    public override void OnUpdate()
    {
        _timer += Time.deltaTime;
        switch (_phase)
        {
            case Phase.Gust:
                if (_timer < PushTime)
                    GustLift.Push(_hc, _push);
                // A tap that hit something bounces as soon as it's let go.
                if (_heldBounce != null && !AttackHeld)
                {
                    SendHeldBounce();
                    break;
                }
                if (_timer < Settings.HoldTime.Value)
                    break;
                if (AttackHeld && !_hc.CheckTouchingGround())
                    StartCharge();
                else if (_heldBounce != null)
                    SendHeldBounce();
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
                // A push up as it goes off, then floating still until it's done.
                _hc.rb2d.linearVelocity = _timer < PushTime ? new Vector2(0f, _push) : Vector2.zero;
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
        // Charging instead: what the small blast hit doesn't bounce her.
        _heldBounce = null;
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
        _push = GustLift.Begin(_hc, Settings.GalePush.Value);
        GlobalSettings.Camera.MainCameraShakeManager.DoShake(GlobalSettings.Camera.AverageShakeQuick, _hc, doFreeze: false);
    }

    /// <summary>The wind gathering around Hornet while she charges: rings of clouds closing in on her.</summary>
    private void Gather()
    {
        Vector2 centre = _hc.transform.position;
        float progress = _timer / Settings.ChargeTime.Value;
        if (Mathf.FloorToInt((_timer - Time.deltaTime) / 0.2f) != Mathf.FloorToInt(_timer / 0.2f))
        {
            WindRing.Play(centre, 2.8f, 1f, 0.7f, 0.4f, spin: 1.4f + progress, alpha: 0.7f + 0.3f * progress, follow: _hc.transform);
            WindSprites.Play(WindSprites.Kind.Ring, centre + Vector2.down * 0.6f, 0f, 3.2f, 0.35f, 0.22f, 0.7f);
        }
    }

    private void Blast(Needleforge.Attacks.DownAttack attack, float width, float height, bool big)
    {
        attack.StartAttack();
        Vector2 feet = new(_hc.transform.position.x, _hc.col2d.bounds.min.y);
        float time = big ? DrifterAnimations.GaleTime + 0.2f : DrifterAnimations.GustTime + 0.12f;
        // The blast itself: a cylinder of rushing air with rings of air carried down it, stopping
        // at whatever floor is below, and wisps of air drifting off its ends. It stays where it
        // was blown, even as Hornet moves on.
        WindColumn.Play(feet, Vector2.down, width, height, time, flow: big ? 30f : 24f,
            alpha: big ? 1.5f : 1.3f, shoot: big ? 0.08f : 0.05f, rings: big ? 4 : 3, wisps: true);
        WindSprites.Play(WindSprites.Kind.Puff, feet, 0f, width * (big ? 1.1f : 0.9f), 1.6f, big ? 0.4f : 0.28f);
        WindSprites.Play(WindSprites.Kind.Ring, feet + Vector2.down * 0.2f, 0f, width * 0.7f, 1.8f, 0.25f, 0.9f);

        // Where it hits the floor, the air spreads out along it.
        float floor = Walls.Cast(feet, Vector2.down, height);
        if (floor < height)
        {
            Vector2 impact = feet + Vector2.down * floor;
            WindSprites.Play(WindSprites.Kind.Ring, impact + Vector2.up * 0.15f, 0f, width * 1.1f, big ? 2.4f : 1.9f, big ? 0.45f : 0.3f);
            WindSprites.Play(WindSprites.Kind.Puff, impact + Vector2.up * 0.4f, 0f, width, 1.5f, 0.3f, 0.8f);
            foreach (Vector2 side in new[] { Vector2.left, Vector2.right })
            {
                WindColumn.Play(impact + Vector2.up * 0.35f, side, big ? 0.9f : 0.7f, width * (big ? 1f : 0.8f),
                    time * 0.8f, flow: 24f, alpha: 1.1f, shoot: 0.07f, wisps: true);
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

/// <summary>
/// The push back up from each blast of air, whether it hits anything or not: not enough to
/// bounce Hornet, but enough to feel. It gets weaker with each blast after the first until she
/// lands, clings to a wall or bounces off something, so it can't be used to hover. The same as
/// the Forgemaster Crest's down attack.
/// </summary>
internal static class GustLift
{
    private static float _strength = 1f;

    /// <summary>Starts a push of up to <paramref name="speed"/>, and returns how fast it pushes.</summary>
    internal static float Begin(HeroController hc, float speed)
    {
        Refresh(hc);
        float push = speed * _strength;
        _strength *= Settings.PushFalloff.Value;
        return push;
    }

    /// <summary>Has to be called in every frame of the push.</summary>
    internal static void Push(HeroController hc, float speed)
    {
        Rigidbody2D body = hc.rb2d;
        if (body.linearVelocity.y < speed)
            body.linearVelocity = new Vector2(body.linearVelocity.x, speed);
    }

    /// <summary>Called every frame, from <see cref="GustLiftReset"/>.</summary>
    internal static void Refresh(HeroController hc)
    {
        HeroControllerStates state = hc.cState;
        if (state.onGround || state.wallSliding || state.downSpikeBouncing)
            _strength = 1f;
    }
}

/// <summary>Restores the full push whenever Hornet lands, clings to a wall or bounces.</summary>
internal sealed class GustLiftReset : MonoBehaviour
{
    private HeroController _hc = null!;

    private void Awake() => _hc = GetComponent<HeroController>();

    private void Update() => GustLift.Refresh(_hc);
}
