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

    /// <param name="height">How many times as high as a normal pogo.</param>
    internal static void Queue(float height)
    {
        _height = height;
        _until = Time.time + 1f;
    }

    internal static void Clear() => _until = -1f;

    /// <summary>The queued bounce's config, if there is one, which also unqueues it.</summary>
    internal static HeroSlashBounceConfig? Take(HeroController hc)
    {
        if (Time.time > _until)
            return null;
        _until = -1f;
        return Config(hc, _height);
    }

    private static HeroSlashBounceConfig Config(HeroController hc, float height)
    {
        if (!_config)
            _config = ScriptableObject.CreateInstance<HeroSlashBounceConfig>();
        HeroSlashBounceConfig normal = HeroSlashBounceConfig.Default;
        // A pogo rises for the jump steps left after JumpSteps, so starting lower rises for longer.
        int rise = Mathf.Max(hc.JUMP_STEPS - normal.JumpSteps, 1);
        int higher = Mathf.RoundToInt(rise * height);
        _config!.jumpSteps = hc.JUMP_STEPS - higher;
        // Low enough that letting go of jump doesn't cut it short.
        _config.jumpedSteps = normal.JumpedSteps - higher;
        return _config;
    }
}

/// <summary>Swaps in the higher bounce when one is queued.</summary>
[HarmonyPatch(typeof(HeroController), nameof(HeroController.DownspikeBounce))]
internal static class PogoHeightPatch
{
    private static void Prefix(HeroController __instance, ref HeroSlashBounceConfig? bounceConfig)
    {
        HeroSlashBounceConfig? higher = PogoHeight.Take(__instance);
        if (higher && DrifterCrestPlugin.Crest.IsEquipped)
            bounceConfig = higher;
    }
}
