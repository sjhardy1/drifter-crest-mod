using GlobalEnums;
using HarmonyLib;
using UnityEngine;

namespace DrifterCrest;

/// <summary>
/// What the crest's attacks can pogo off: the same things as the game's own down attacks, both
/// what they hit and things like spikes and bounce objects that they only touch. A copy of the
/// rules in <c>HeroDownAttack</c>.
/// </summary>
internal static class PogoRules
{
    /// <summary>Things that are never bounced off. Bounce balloons bounce Hornet themselves.</summary>
    internal static bool IsNonBounce(GameObject target) =>
        (target.TryGetComponent(out NonBouncer nonBouncer) && nonBouncer.active) || target.GetComponent<BounceBalloon>();

    /// <summary>Whether something the attack hit can be bounced off.</summary>
    internal static bool BouncesOffHit(DamageEnemies.HitResponse hit)
    {
        if (hit.LayerOnHit is PhysLayers.TERRAIN or PhysLayers.SOFT_TERRAIN)
            return false;
        // Bounce pods bounce Hornet themselves.
        return !IsNonBounce(hit.Target) && hit.Responder is not BouncePod;
    }

    /// <summary>
    /// Whether something the attack touched can be bounced off, as the game decides it for down
    /// attacks: bounce objects, spikes and other hazards. This hits it, as the game's does.
    /// </summary>
    internal static bool BouncesOffTouch(NailAttackBase attack, Collider2D other)
    {
        if (!attack || !attack.IsDamagerActive || !other)
            return false;
        GameObject target = other.gameObject;
        PhysLayers layer = (PhysLayers)target.layer;
        DamageEnemies damager = attack.EnemyDamager;
        bool manual = damager.manualTrigger && layer == PhysLayers.ENEMIES;
        if (manual && !attack.CanDamageEnemies)
            return false;
        // Anything the attack can hurt is bounced off when the hit lands instead.
        bool skipsDamage = !manual && layer != PhysLayers.INTERACTIVE_OBJECT && layer != PhysLayers.TERRAIN
            && !target.GetComponent<TinkEffect>() && !target.GetComponentInParent<ToolBoomerang>();
        if (!skipsDamage && damager.DoDamage(other))
            return false;
        if (!manual && layer != PhysLayers.INTERACTIVE_OBJECT && layer != PhysLayers.HERO_ATTACK)
            return false;
        if (IsNonBounce(target))
            return false;

        if (target.TryGetComponent(out DamageHero hazard))
        {
            if (!attack.CanHitSpikes && hazard.hazardType == HazardType.SPIKES)
                return false;
            if (hazard.hazardType <= HazardType.ENEMY && !hazard.noBounceCooldown && !hazard.GetComponent<HealthManager>())
                hazard.SetCooldown(0.5f);
            damager.TryDoDamage(other);
        }
        return true;
    }
}

/// <summary>
/// Bounces that go higher than a normal pogo: the charged down attack's, and the bounces off
/// attacks that aren't aimed down. Queued just before the bounce, which can come a little later,
/// once Hornet has control again.
/// </summary>
internal static class PogoHeight
{
    private static HeroSlashBounceConfig? _config;
    private static float _height = 1f, _until = -1f;
    private static bool _weighable;

    /// <param name="height">How many times as high as a normal pogo.</param>
    /// <param name="weighable">
    /// Whether the Weighted Belt keeps it lower: the wind lifting Hornet off what the side thrust,
    /// dash attack or needle strike hit.
    /// </param>
    internal static void Queue(float height, bool weighable = false)
    {
        _height = height;
        _weighable = weighable;
        _until = Time.time + 1f;
    }

    internal static void Clear() => _until = -1f;

    /// <summary>The queued bounce's config, if there is one, which also unqueues it.</summary>
    /// <param name="launch">How fast to send Hornet up as it starts, instead of its own rise, or -1.</param>
    internal static HeroSlashBounceConfig? Take(HeroController hc, out float launch)
    {
        launch = -1f;
        if (Time.time > _until)
            return null;
        _until = -1f;
        if (_weighable && WeightedBelt.IsEquipped)
            return Weighted(hc, _height, Settings.WeightedBeltRise.Value, out launch);
        return Config(hc, _height);
    }

    /// <summary>How many more physics steps than a normal pogo's a bounce rises at jump speed for.</summary>
    private static int Higher(HeroController hc, float height)
    {
        // A pogo rises for the jump steps left after JumpSteps, so starting lower rises for longer.
        int rise = Mathf.Max(hc.JUMP_STEPS - HeroSlashBounceConfig.Default.JumpSteps, 1);
        return Mathf.RoundToInt(rise * height);
    }

    private static HeroSlashBounceConfig Config(HeroController hc, float height)
    {
        int higher = Higher(hc, height);
        // Low enough that letting go of jump doesn't cut it short.
        return Steps(hc.JUMP_STEPS - higher, HeroSlashBounceConfig.Default.JumpedSteps - higher);
    }

    /// <summary>
    /// A bounce that rises only <paramref name="share"/> as high. A bounce rises at jump speed
    /// for some physics steps, then slows down under gravity on its own, so it has fewer of those
    /// steps; and when slowing down alone would take her too high, it has none, and starts slower.
    /// </summary>
    private static HeroSlashBounceConfig Weighted(HeroController hc, float height, float share, out float launch)
    {
        launch = -1f;
        float speed = hc.JUMP_SPEED, perStep = speed * Time.fixedDeltaTime;
        float gravity = Mathf.Max(-Physics2D.gravity.y * hc.DEFAULT_GRAVITY, 0.01f);
        float coast = speed * speed / (2f * gravity);
        // The steps from JumpSteps up to JUMP_STEPS, both included.
        int steps = Higher(hc, height) + 1;
        float target = (steps * perStep + coast) * share;
        int normalJumped = HeroSlashBounceConfig.Default.JumpedSteps;
        if (target >= coast + perStep)
        {
            int fewer = Mathf.Max(Mathf.RoundToInt((target - coast) / perStep), 1);
            return Steps(hc.JUMP_STEPS - fewer + 1, normalJumped - fewer);
        }
        // Starting past JUMP_STEPS, the game stops rising at jump speed at once.
        launch = Mathf.Sqrt(2f * gravity * target);
        return Steps(hc.JUMP_STEPS + 1, normalJumped);
    }

    private static HeroSlashBounceConfig Steps(int jumpSteps, int jumpedSteps)
    {
        if (!_config)
            _config = ScriptableObject.CreateInstance<HeroSlashBounceConfig>();
        _config!.jumpSteps = jumpSteps;
        _config.jumpedSteps = jumpedSteps;
        return _config;
    }
}

/// <summary>The Weighted Belt, which keeps Hornet lower when the wind lifts her.</summary>
internal static class WeightedBelt
{
    internal static bool IsEquipped =>
        GlobalSettings.Gameplay.WeightedAnkletTool is { } tool && tool && tool.IsEquipped;
}

/// <summary>Swaps in the higher bounce when one is queued.</summary>
[HarmonyPatch(typeof(HeroController), nameof(HeroController.DownspikeBounce))]
internal static class PogoHeightPatch
{
    private static void Prefix(HeroController __instance, ref HeroSlashBounceConfig? bounceConfig, out float __state)
    {
        __state = -1f;
        HeroSlashBounceConfig? higher = PogoHeight.Take(__instance, out float launch);
        if (higher && DrifterCrestPlugin.IsEquipped)
        {
            bounceConfig = higher;
            __state = launch;
        }
    }

    /// <summary>Starts a lower bounce at its own speed, since it doesn't rise at jump speed.</summary>
    private static void Postfix(HeroController __instance, float __state)
    {
        if (__state < 0f)
            return;
        Rigidbody2D body = __instance.rb2d;
        body.linearVelocity = new Vector2(body.linearVelocity.x, __state);
    }
}
