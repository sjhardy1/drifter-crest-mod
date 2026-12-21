using System;
using HutongGames.PlayMaker;
using Needleforge.Attacks;
using Silksong.FsmUtil;
using UnityEngine;

namespace DrifterCrest;

/// <summary>
/// The follow-up: after the wind lifts Hornet off something her thrust, dash attack or needle
/// strike hit, her next needle attack is a dive diagonally down the way she's facing instead.
/// </summary>
/// <remarks>
/// Made the way the game makes Wanderer's dash attack combo. Lifting her opens a window, like
/// <c>HeroController.StartWandererDashComboWindow</c>; an attack in it sends the sprint FSM an
/// event instead of attacking, like <c>HeroController.Attack</c> does for Wanderer; and the dive
/// runs as a state of that FSM, so being hurt or leaving the room ends it cleanly. The dive itself
/// is Hunter's down attack: its frames, its hitbox and its numbers.
/// </remarks>
internal static class FollowUp
{
    internal const string StateName = "Drifter Follow Up", EventName = "DRIFTER FOLLOW UP";

    private const string IdleState = "Idle", AfterState = "Regain Control Normal";

    /// <summary>The sprint FSM that the follow-up's state was added to.</summary>
    private static PlayMakerFSM? _addedTo;

    private static float _openUntil = -1f;

    internal static bool IsOpen => Time.time < _openUntil;

    /// <summary>Lets the next attack be the follow-up, until Hornet lands or the window runs out.</summary>
    internal static void Open(HeroController hc)
    {
        if (!hc.TryGetComponent(out FollowUpWindow _))
            hc.gameObject.AddComponent<FollowUpWindow>();
        _openUntil = Time.time + Settings.FollowUpWindow.Value;
    }

    internal static void Close() => _openUntil = -1f;

    /// <summary>
    /// Whether this attack is the follow-up, which it starts. The sprint FSM only listens for it
    /// while it's idle, as it does for Wanderer's.
    /// </summary>
    internal static bool TryStart(HeroController hc)
    {
        if (!IsOpen || !DrifterCrestPlugin.IsEquipped || hc.controlReqlinquished)
            return false;
        // Holding down asks for the down attack instead, and gives up the follow-up. The game
        // checks up before down, so holding both is an up attack, which is still the follow-up.
        HeroActions input = InputHandler.Instance.inputActions;
        if (input.Down.IsPressed && !input.Up.IsPressed)
        {
            Close();
            return false;
        }
        PlayMakerFSM sprint = hc.sprintFSM;
        if (sprint != _addedTo || sprint.ActiveStateName != IdleState)
            return false;
        Close();
        sprint.SendEvent(EventName);
        return true;
    }

    /// <summary>Adds the follow-up's state to the sprint FSM, before Hornet starts.</summary>
    internal static void AddState(HeroController hc)
    {
        PlayMakerFSM sprint = hc.sprintFSM;
        if (sprint == _addedTo)
            return;
        if (!sprint.Fsm.preprocessed)
            sprint.Preprocess();
        FsmState? idle = sprint.GetState(IdleState);
        if (idle == null || sprint.GetState(AfterState) == null)
        {
            DrifterCrestPlugin.Log.LogWarning("Couldn't find the sprint FSM's states; there won't be a follow-up attack.");
            return;
        }
        FsmState dive = sprint.AddState(StateName);
        dive.AddAction(new FollowUpDive());
        dive.AddTransition(FsmEvent.Finished.Name, AfterState);
        idle.AddTransition(EventName, StateName);
        _addedTo = sprint;
    }
}

/// <summary>Closes the follow-up window once Hornet lands or clings to a wall.</summary>
internal sealed class FollowUpWindow : MonoBehaviour
{
    private HeroController _hc = null!;

    private void Awake() => _hc = GetComponent<HeroController>();

    private void Update()
    {
        if (FollowUp.IsOpen && (_hc.cState.onGround || _hc.cState.wallSliding))
            FollowUp.Close();
    }
}

/// <summary>Hunter's down attack: how long its wind-up and its dive take, and how fast it dives.</summary>
internal readonly struct HunterDive
{
    internal readonly float AnticTime, DiveTime, Speed;

    private HunterDive(float anticTime, float diveTime, float speed)
    {
        AnticTime = anticTime;
        DiveTime = diveTime;
        Speed = speed;
    }

    /// <summary>The game's own, as they were when this was written, in case Hunter's can't be found.</summary>
    private static readonly HunterDive Fallback = new(0.1f, 0.1f, 26f);

    /// <summary>Hunter's, with this crest's settings applied.</summary>
    internal static HunterDive Current
    {
        get
        {
            HunterDive hunter = Fallback;
            if (ToolItemManager.GetCrestByName("Hunter") is { } crest && crest && crest.HeroConfig is { } config && config)
                hunter = new HunterDive(config.DownSpikeAnticTime, config.DownSpikeTime, config.DownspikeSpeed);
            return new HunterDive(hunter.AnticTime, hunter.DiveTime * Settings.FollowUpTime.Value, hunter.Speed * Settings.FollowUpSpeed.Value);
        }
    }
}

/// <summary>
/// The dive, as a state of the sprint FSM: a short wind-up hanging in the air, then a dive
/// diagonally down the way Hornet faces, bouncing her off whatever it hits, like Hunter's.
/// </summary>
internal sealed class FollowUpDive : GuardedAction
{
    private enum Phase { Antic, Dive }

    private HeroController _hc = null!;
    private Attack? _attack;
    private FollowUpHit? _hit;
    private HunterDive _dive;
    private Phase _phase;
    private float _timer;

    protected override void Begin()
    {
        _hc = HeroController.instance;
        _attack = DrifterMoveset.Current?.FollowUpAttack;
        _hit = _attack?.GameObject ? _attack.GameObject!.GetComponent<FollowUpHit>() : null;
        if (_attack == null || !_hit)
        {
            Finish();
            return;
        }

        _hc.RelinquishControlNotVelocity();
        _hc.StopAnimationControl();
        // Turning to whichever way is held, as Wanderer's does.
        InputHandler input = InputHandler.Instance;
        if (input.inputActions.Left.IsPressed)
            _hc.FaceLeft();
        else if (input.inputActions.Right.IsPressed)
            _hc.FaceRight();

        // Hunter's wind-up: hanging in the air, slowing down.
        _dive = HunterDive.Current;
        _hc.AffectedByGravity(false);
        Vector2 v = _hc.rb2d.linearVelocity;
        v.y = Mathf.Clamp(v.y, _hc.DOWNSPIKE_ANTIC_CLAMP_VEL_Y.Start, _hc.DOWNSPIKE_ANTIC_CLAMP_VEL_Y.End);
        _hc.rb2d.linearVelocity = v;
        _phase = Phase.Antic;
        _timer = 0f;
        PlayPose(DrifterAnimations.FollowUpAntic);
    }

    protected override void Step()
    {
        _timer += Time.deltaTime;
        if (_phase == Phase.Antic)
        {
            // The game slows it down by this much every physics step.
            _hc.rb2d.linearVelocity *= Mathf.Pow(_hc.DOWNSPIKE_ANTIC_DECELERATION, Time.deltaTime / Time.fixedDeltaTime);
            if (_timer >= _dive.AnticTime)
                StartDive();
            return;
        }

        if (_hit!.Hit)
        {
            Bounce();
            return;
        }
        if (_timer >= _dive.DiveTime || (_timer > 0.03f && _hc.CheckTouchingGround()))
        {
            Finish();
            return;
        }
        _hc.rb2d.linearVelocity = new Vector2(Forward * _dive.Speed, -_dive.Speed);
    }

    protected override void End()
    {
        _hc.AffectedByGravity(true);
        _attack?.EndAttack();
    }

    /// <summary>-1 facing left, 1 facing right. Hornet faces left at a scale of 1.</summary>
    private float Forward => _hc.transform.localScale.x > 0f ? -1f : 1f;

    private void StartDive()
    {
        _phase = Phase.Dive;
        _timer = 0f;
        PlayPose(DrifterAnimations.FollowUpDive);
        // The burst of air Hunter's dive starts with.
        GameObject burst = _hc.downspikeBurstPrefab;
        if (burst)
        {
            burst.SetActive(false);
            burst.SetActive(true);
        }
        _attack!.StartAttack();

        // Wind rushing along with her.
        Vector2 direction = new(Forward, -1f);
        Vector2 centre = _hc.transform.position;
        float reach = _dive.Speed * _dive.DiveTime * Mathf.Sqrt(2f) * Longclaw.Size;
        WindColumn.Play(centre, direction, 1.2f * Longclaw.Size, reach + 1f, _dive.DiveTime + 0.2f, flow: 28f,
            alpha: 0.9f, shoot: 0.05f, rings: 2, core: 0.5f, wisps: true);
        WindFx.Gust(centre, direction, 6, 24f, 0.5f);
    }

    /// <summary>A pogo off what the dive hit, once the FSM gives back control, like Wanderer's.</summary>
    private void Bounce()
    {
        _attack!.EndAttack();
        _hc.rb2d.linearVelocity = Vector2.zero;
        PogoHeight.Clear();
        // As long as the game's crest down attacks keep her safe while she bounces.
        _hc.StartDownspikeInvulnerabilityLong();
        _hc.SetStartWithDownSpikeBounce();
        Finish();
    }

    private void PlayPose(string clip) =>
        _hc.AnimCtrl.animator.Play(DrifterAnimations.Hornet.GetClipByName(clip));
}

/// <summary>Notices what the dive hits or touches that Hornet can bounce off.</summary>
internal sealed class FollowUpHit : MonoBehaviour
{
    private NailAttackBase _attack = null!;

    internal bool Hit { get; private set; }

    internal void Setup(NailAttackBase attack)
    {
        _attack = attack;
        attack.AttackStarting += () => Hit = false;
        attack.EnemyDamager.HitResponded += OnHit;
    }

    private void OnHit(DamageEnemies.HitResponse hit)
    {
        if (PogoRules.BouncesOffHit(hit))
            Bounce();
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (!Hit && PogoRules.BouncesOffTouch(_attack, other))
            Bounce();
    }

    /// <summary>
    /// Keeps what was hit from hurting Hornet before she's bounced away, straight away, as the
    /// game's own down attacks do: the dive only bounces her once its state next updates.
    /// </summary>
    private void Bounce()
    {
        Hit = true;
        HeroController.instance.StartDownspikeInvulnerabilityLong();
    }
}

/// <summary>An attack while the window is open is the follow-up instead.</summary>
[HarmonyLib.HarmonyPatch(typeof(HeroController), "Attack")]
internal static class FollowUpAttackPatch
{
    private static bool Prefix(HeroController __instance)
    {
        // On an error, the attack goes ahead as usual.
        bool started = false;
        Guarded.Run(() => started = FollowUp.TryStart(__instance), "starting the follow-up attack");
        return !started;
    }
}

[HarmonyLib.HarmonyPatch(typeof(HeroController), "Start")]
internal static class FollowUpStatePatch
{
    private static void Prefix(HeroController __instance)
    {
        try
        {
            FollowUp.AddState(__instance);
        }
        catch (Exception e)
        {
            DrifterCrestPlugin.Log.LogError($"Couldn't add the follow-up attack: {e}");
        }
    }
}
