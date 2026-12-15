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

/// <summary>The whoosh and the streaks of wind that come with a needle attack.</summary>
internal sealed class AttackWind : MonoBehaviour
{
    private NailAttackBase _attack = null!;
    private Vector2 _direction;
    private float _reach, _volume;

    /// <param name="direction">Which way the wind blows, in the attack's own space: negative X is forwards.</param>
    /// <param name="reach">How far along that the streaks start, in the attack's own space.</param>
    internal void Setup(NailAttackBase attack, Vector2 direction, float reach, float volume = 1.2f)
    {
        _attack = attack;
        _direction = direction;
        _reach = reach;
        _volume = volume;
        attack.AttackStarting += Blow;
    }

    private void Blow()
    {
        if (!DrifterCrestPlugin.Crest.IsEquipped)
            return;
        WindSounds.Play(Settings.AttackSound, _volume, pitch: 1.2f, pitchVariance: 0.1f);
        Vector2 dir = transform.TransformDirection(_direction).normalized;
        Vector2 side = new(-dir.y, dir.x);
        Vector2 start = HeroController.instance.transform.position;
        // How far the attack reaches in the world, with its scale.
        float reach = ((Vector2)transform.TransformVector(_direction.normalized * _reach)).magnitude;
        // Streaks of air rushing out from Hornet alongside the thrust, all parallel to it, at
        // different heights, and gone by about the time they reach its tip.
        int count = WindFx.Scaled(8);
        for (int i = 0; i < count; i++)
        {
            float height = Random.Range(0.15f, 0.75f) * (i % 2 == 0 ? 1 : -1);
            float speed = Random.Range(32f, 48f);
            float lifetime = reach / speed * Random.Range(0.6f, 1f);
            WindFx.Emit(start + side * height + dir * Random.Range(0f, 0.4f), dir * speed,
                Random.Range(1.1f, 1.8f), lifetime, Random.Range(0.65f, 1f));
        }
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
    private bool _hitInAir, _waitingForControl;

    internal void Setup(HeroController hc, NailAttackBase attack)
    {
        _hc = hc;
        _attack = attack;
        attack.AttackStarting += () => _hitInAir = false;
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
        WindSprites.Play(WindSprites.Kind.Puff, hit.Target.transform.position, 0f, 3f, 1.5f, 0.35f);
        WindFx.Burst(hit.Target.transform.position, 10, 16f);

        // Moves that take control of Hornet bounce her once they give it back, the same way
        // vanilla dash attacks do. Anything else bounces when the attack stops dealing damage.
        if (_hc.controlReqlinquished)
        {
            _hc.SetStartWithDownSpikeBounce();
            _waitingForControl = true;
            Lift();
        }
    }

    private void OnEndedDamage(bool didHit)
    {
        if (!_hitInAir || _hc.controlReqlinquished)
            return;
        _hitInAir = false;
        _hc.AffectedByGravity(true);
        _hc.DownspikeBounce(false);
        Lift();
    }

    private void Update()
    {
        if (!_waitingForControl)
            return;
        if (!_hc.controlReqlinquished)
            _waitingForControl = false;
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

/// <summary>The sound and the swirl of wind of a spinning attack, once for each turn.</summary>
internal sealed class AttackSpin : MonoBehaviour
{
    private NailAttackBase _attack = null!;
    private BepInEx.Configuration.ConfigEntry<string> _sound = null!;
    private int _spins, _done;
    private float _time, _radius, _timer = -1f;

    /// <param name="time">How long all the turns take together.</param>
    /// <param name="radius">How far from Hornet the wind swirls.</param>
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
            WindSwirl.Play(centre, _radius * 0.85f, 12, 16f, turn, 1.1f, lifetime: 0.3f, follow: transform);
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
