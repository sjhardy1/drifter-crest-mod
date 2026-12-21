using GlobalEnums;
using UnityEngine;

namespace DrifterCrest;

/// <summary>
/// The Longclaw tool, which makes needle attacks bigger. The game scales each attack's hitbox and
/// sprite itself as it starts; the wind that this crest draws has to be scaled to match.
/// </summary>
internal static class Longclaw
{
    /// <summary>How many times bigger attacks are right now. The game's is 1.25 both ways.</summary>
    internal static float Size =>
        GlobalSettings.Gameplay.LongNeedleTool is { } tool && tool && tool.IsEquipped
            ? GlobalSettings.Gameplay.LongNeedleMultiplier.x
            : 1f;

    /// <summary>
    /// Needleforge puts each crest's attacks under an object named after it, and the steps of
    /// attacks that have them a level further down.
    /// </summary>
    internal static bool IsDrifters(Transform attack)
    {
        for (Transform? parent = attack.parent; parent; parent = parent!.parent)
        {
            if (parent!.name is DrifterCrestPlugin.CrestName or DrifterCrestPlugin.EvolvedName)
                return true;
        }
        return false;
    }
}

/// <summary>
/// Needleforge gives every attack a travel component, even one that doesn't travel, and that
/// tells the game the attack handles Longclaw itself, which only travelling attacks do: the game
/// then leaves it the size it had when it was made. This gives this crest's attacks back to the
/// game, which makes them bigger as they start, like its own.
/// </summary>
[HarmonyLib.HarmonyPatch(typeof(NailSlashTravel), "Awake")]
internal static class LongclawPatch
{
    private static readonly HarmonyLib.AccessTools.FieldRef<NailAttackBase, bool> Handled =
        HarmonyLib.AccessTools.FieldRefAccess<NailAttackBase, bool>("overrideLongNeedleScale");

    private static void Postfix(NailSlashTravel __instance)
    {
        if (!__instance.enabled && Longclaw.IsDrifters(__instance.transform) && __instance.TryGetComponent(out NailAttackBase attack))
            Handled(attack) = false;
    }
}

/// <summary>
/// For attacks that draw themselves: their own sprite only times the hitbox, so it's never shown.
/// </summary>
internal sealed class HiddenSprite : MonoBehaviour
{
    private MeshRenderer? _renderer;

    private void Awake() => _renderer = GetComponent<MeshRenderer>();

    // The attack turns its renderer on whenever it starts.
    private void LateUpdate()
    {
        if (_renderer)
            _renderer!.forceRenderingOff = true;
    }
}

/// <summary>The whoosh that comes with a thrust.</summary>
internal sealed class AttackWind : MonoBehaviour
{
    private NailAttackBase _attack = null!;
    private float _volume;

    internal void Setup(NailAttackBase attack, float volume = 1.2f)
    {
        _attack = attack;
        _volume = volume;
        attack.AttackStarting += Blow;
    }

    private void Blow()
    {
        if (!DrifterCrestPlugin.IsEquipped)
            return;
        WindSounds.Play(Settings.AttackSound, _volume, pitch: 1.2f, pitchVariance: 0.1f);
    }

    private void OnDestroy()
    {
        if (_attack)
            _attack.AttackStarting -= Blow;
    }
}

/// <summary>
/// Makes Hornet bounce up off what the attack hits or touches while she's in the air: anything a
/// down attack bounces off, enemies and objects alike. She bounces higher than a pogo, since she
/// isn't already above it, with a gust of wind under her.
/// </summary>
internal sealed class WindPogo : MonoBehaviour
{
    private NailAttackBase _attack = null!;
    private HeroController _hc = null!;
    private bool _hitInAir, _bounceAtEnd;

    internal void Setup(HeroController hc, NailAttackBase attack)
    {
        _hc = hc;
        _attack = attack;
        attack.AttackStarting += () => _hitInAir = _bounceAtEnd = false;
        attack.EnemyDamager.HitResponded += OnHit;
        attack.EndedDamage += OnEndedDamage;
    }

    private void OnHit(DamageEnemies.HitResponse hit)
    {
        if (PogoRules.BouncesOffHit(hit))
            BounceOff(hit.Target);
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (!_hitInAir && InAir() && PogoRules.BouncesOffTouch(_attack, other))
            BounceOff(other.gameObject);
    }

    private bool InAir() => !_hc.cState.onGround && !_hc.CheckTouchingGround();

    private void BounceOff(GameObject what)
    {
        if (_hitInAir || !DrifterCrestPlugin.IsEquipped || !_attack.IsDamagerActive)
            return;
        if (!InAir() || !_hc.CanCustomRecoil())
            return;

        _hitInAir = true;
        Vector2 target = what.transform.position;
        WindSprites.Play(WindSprites.Kind.Puff, target, 0f, 3f, 1.5f, 0.35f);

        // Moves that take control of Hornet bounce her once they give it back, the same way
        // vanilla dash attacks do, and the wind lifts her then. Anything else bounces when the
        // attack stops dealing damage, which for those moves is often after she's bounced.
        if (_hc.controlReqlinquished)
        {
            _hc.SetStartWithDownSpikeBounce();
            PogoHeight.Queue(Settings.PogoHeight.Value, weighable: true);
            PogoLift.WaitForControl(_hc);
            // The dash attack waits for a frame of its animation that the spin doesn't have
            // before it tells the sprint FSM it hit, so it would only bounce at the end of the
            // spin, and objects never tell it. Telling it now ends the dash in a bounce at once.
            if (_attack is DashStabNailAttack)
                _hc.sprintFSM.SendEvent("DASH HIT");
            else
                EndNeedleArt();
        }
        // The dash attack's FSM has already bounced her off an enemy and given back control, at
        // a pogo's height: this bounces her higher, now.
        else if (_attack is DashStabNailAttack)
        {
            BounceNow();
        }
        else
        {
            _bounceAtEnd = true;
        }
    }

    private void OnEndedDamage(bool didHit)
    {
        if (!_bounceAtEnd || _hc.controlReqlinquished)
            return;
        _bounceAtEnd = false;
        BounceNow();
    }

    private void BounceNow()
    {
        _hc.AffectedByGravity(true);
        PogoHeight.Queue(Settings.PogoHeight.Value, weighable: true);
        _hc.DownspikeBounce(false);
        Lift(_hc);
    }

    /// <summary>The wind that carries Hornet up, after which her next attack can be the follow-up.</summary>
    internal static void Lift(HeroController hc)
    {
        Updraft.Play(hc);
        FollowUp.Open(hc);
    }

    /// <summary>The states of the "Nail Arts" FSM while the needle strike is going.</summary>
    private static readonly string[] Striking = ["Do Slash", "Do Spin", "Do Lunge", "Lunge Decel", "Set Finished", "Regain Partial Control"];

    private PlayMakerFSM? _nailArts;

    /// <summary>
    /// The needle strike only gives back control once Hornet's animation has finished, so she'd
    /// bounce late. This gives it back now, as the dash attack's FSM does when it hits, so she
    /// bounces at once while the spin plays out around her.
    /// </summary>
    private void EndNeedleArt()
    {
        if (!_nailArts)
            _nailArts = System.Array.Find(_hc.GetComponents<PlayMakerFSM>(), fsm => fsm.FsmName == "Nail Arts");
        if (!_nailArts || System.Array.IndexOf(Striking, _nailArts!.ActiveStateName) < 0)
            return;
        _hc.AffectedByGravity(true);
        _nailArts.SetState("Regain Full Control");
    }
}

/// <summary>
/// Waits on Hornet for a move to give back control, to lift her with wind as she bounces. It
/// lives on Hornet because the attack is often switched off before then.
/// </summary>
internal sealed class PogoLift : MonoBehaviour
{
    private HeroController _hc = null!;
    private bool _waiting;

    internal static void WaitForControl(HeroController hc)
    {
        if (!hc.TryGetComponent(out PogoLift lift))
            lift = hc.gameObject.AddComponent<PogoLift>();
        lift._hc = hc;
        lift._waiting = true;
    }

    private void Update()
    {
        if (!_waiting)
            return;
        if (!_hc.controlReqlinquished)
        {
            _waiting = false;
            WindPogo.Lift(_hc);
        }
        // Landing first would turn the bounce into a hop off the floor.
        else if (_hc.CheckTouchingGround())
        {
            _hc.CancelQueuedBounces();
            _waiting = false;
        }
    }
}

/// <summary>
/// The sound and the ring of clouds of a spinning attack, once for each turn. The ring spins with
/// the attack, a little outside it, and spreads out further as it fades.
/// </summary>
internal sealed class AttackSpin : MonoBehaviour
{
    private NailAttackBase _attack = null!;
    private BepInEx.Configuration.ConfigEntry<string> _sound = null!;
    private BepInEx.Configuration.ConfigEntry<string>? _impact;
    private int _spins, _done;
    private float _time, _radius, _size = 1f, _timer = -1f;

    /// <param name="time">How long all the turns take together.</param>
    /// <param name="radius">How far from Hornet the attack reaches.</param>
    /// <param name="impact">A heavier sound under the first turn.</param>
    internal void Setup(NailAttackBase attack, BepInEx.Configuration.ConfigEntry<string> sound, int spins, float time, float radius,
        BepInEx.Configuration.ConfigEntry<string>? impact = null)
    {
        _attack = attack;
        _sound = sound;
        _impact = impact;
        _spins = spins;
        _time = time;
        _radius = radius;
        attack.AttackStarting += Begin;
    }

    private void Begin()
    {
        if (!DrifterCrestPlugin.IsEquipped)
            return;
        _timer = 0f;
        _done = 0;
        _size = Longclaw.Size;
    }

    private void Update()
    {
        if (_timer < 0f)
            return;
        if (_timer >= _done * _time / _spins)
        {
            _done++;
            WindSounds.Play(_sound, 1.4f, pitch: 1f + 0.1f * _done);
            if (_done == 1 && _impact != null)
                WindSounds.Play(_impact, 1.3f, pitchVariance: 0.03f);
            Vector2 centre = transform.position;
            // Hornet's facing flips the attack, and the way the swirl turns with it.
            int turn = transform.lossyScale.x > 0f ? 1 : -1;
            // Its inside overlaps the edge of the spin, so there's no gap between them.
            float turnTime = _time / _spins;
            float reach = _radius * _size;
            float radius = reach * Settings.SpinCloudRadius.Value;
            WindRing.Play(centre, radius, radius * 1.2f, reach * 0.45f, turnTime + 0.3f,
                spin: turn * 0.8f / turnTime, alpha: 1.2f, follow: transform);
            WindSprites.Play(WindSprites.Kind.Ring, centre, 0f, reach * 2f, 1.3f, 0.3f, 0.85f);
            WindSprites.Play(WindSprites.Kind.Puff, centre, 0f, reach * 1.8f, 1.4f, 0.3f, 0.7f);
        }
        _timer += Time.deltaTime;
        if (_done >= _spins)
            _timer = -1f;
    }

    private void OnDestroy()
    {
        if (_attack)
            _attack.AttackStarting -= Begin;
    }
}
