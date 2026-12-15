using GlobalEnums;
using UnityEngine;

namespace DrifterCrest;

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
        if (!DrifterCrestPlugin.Crest.IsEquipped)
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
/// Makes Hornet bounce up off an enemy that the attack hits while she's in the air, like a
/// down attack does, with a gust of wind under her.
/// </summary>
internal sealed class WindPogo : MonoBehaviour
{
    private NailAttackBase _attack = null!;
    private HeroController _hc = null!;
    private bool _hitInAir, _bounceAtEnd, _waitingForControl;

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
        if (_hitInAir || !DrifterCrestPlugin.Crest.IsEquipped || !_attack.IsDamagerActive || !CanBounceOff(hit))
            return;
        if (_hc.cState.onGround || _hc.CheckTouchingGround() || !_hc.CanCustomRecoil())
            return;

        _hitInAir = true;
        Vector2 target = hit.Target.transform.position;
        WindSprites.Play(WindSprites.Kind.Puff, target, 0f, 3f, 1.5f, 0.35f);
        WindRing.Play(target, 0.6f, 2f, 0.8f, 0.35f, spin: Random.value < 0.5f ? 1.5f : -1.5f);

        // Moves that take control of Hornet bounce her once they give it back, the same way
        // vanilla dash attacks do, and the wind lifts her then. The dash attack's own FSM asks
        // for that bounce too, and asking twice still bounces once. Anything else bounces when
        // the attack stops dealing damage, which for those moves is often after she's bounced.
        if (_hc.controlReqlinquished)
        {
            _hc.SetStartWithDownSpikeBounce();
            _waitingForControl = true;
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
        _hc.AffectedByGravity(true);
        _hc.DownspikeBounce(false);
        Lift();
    }

    private void Update()
    {
        if (!_waitingForControl)
            return;
        if (!_hc.controlReqlinquished)
        {
            _waitingForControl = false;
            Lift();
        }
        // Landing first would turn the bounce into a hop off the floor.
        else if (_hc.CheckTouchingGround())
        {
            _hc.CancelQueuedBounces();
            _waitingForControl = false;
        }
    }

    /// <summary>The wind that carries Hornet up.</summary>
    private void Lift() => Updraft.Play(_hc);

    /// <summary>The same things that down attacks don't bounce off.</summary>
    private static bool CanBounceOff(DamageEnemies.HitResponse hit)
    {
        if (hit.LayerOnHit is PhysLayers.TERRAIN or PhysLayers.SOFT_TERRAIN)
            return false;
        GameObject target = hit.Target;
        if (target.TryGetComponent(out NonBouncer nonBouncer) && nonBouncer.active)
            return false;
        // These bounce Hornet themselves.
        return !target.GetComponent<BounceBalloon>() && hit.Responder is not BouncePod;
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
    private int _spins, _done;
    private float _time, _radius, _timer = -1f;

    /// <param name="time">How long all the turns take together.</param>
    /// <param name="radius">How far from Hornet the attack reaches.</param>
    internal void Setup(NailAttackBase attack, BepInEx.Configuration.ConfigEntry<string> sound, int spins, float time, float radius)
    {
        _attack = attack;
        _sound = sound;
        _spins = spins;
        _time = time;
        _radius = radius;
        attack.AttackStarting += Begin;
    }

    private void Begin()
    {
        if (!DrifterCrestPlugin.Crest.IsEquipped)
            return;
        _timer = 0f;
        _done = 0;
    }

    private void Update()
    {
        if (_timer < 0f)
            return;
        if (_timer >= _done * _time / _spins)
        {
            _done++;
            WindSounds.Play(_sound, 1.4f, pitch: 1f + 0.1f * _done);
            Vector2 centre = transform.position;
            // Hornet's facing flips the attack, and the way the swirl turns with it.
            int turn = transform.lossyScale.x > 0f ? 1 : -1;
            // Its inside overlaps the edge of the spin, so there's no gap between them.
            float turnTime = _time / _spins;
            float radius = _radius * Settings.SpinCloudRadius.Value;
            WindRing.Play(centre, radius, radius * 1.2f, _radius * 0.45f, turnTime + 0.3f,
                spin: turn * 0.8f / turnTime, alpha: 1.2f, follow: transform);
            WindSprites.Play(WindSprites.Kind.Ring, centre, 0f, _radius * 2f, 1.3f, 0.3f, 0.85f);
            WindSprites.Play(WindSprites.Kind.Puff, centre, 0f, _radius * 1.8f, 1.4f, 0.3f, 0.7f);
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
