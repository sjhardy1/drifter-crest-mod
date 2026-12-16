using System.Collections.Generic;
using HarmonyLib;
using HutongGames.PlayMaker.Actions;
using Bounds = UnityEngine.Bounds;
using UnityEngine;

namespace DrifterCrest;

/// <summary>
/// The wind that comes with a silk skill cast for free by the Drifter's blessing. Silk Spear
/// becomes a long gust of wind; the others keep their own look, with wind added to it. Pale
/// Nails' needles are made bigger too, and Rune Rage's blasts reach farther, as the other
/// skills are by <see cref="WindBlessing"/>; Sharpdart goes farther (see <see cref="AirSpeed"/>).
/// </summary>
internal sealed class BlessedSkills : MonoBehaviour
{
    internal enum Skill { None, SilkSpear, ThreadStorm, CrossStitch, Sharpdart, RuneRage, PaleNails }

    /// <summary>The longest a cast's wind lasts, in case its state machine never settles.</summary>
    private const float LongestCast = 6f;

    private const string Specials = "Special Attacks/";

    private static BlessedSkills? _instance;

    private HeroController _hc = null!;
    private Skill _skill;
    private float _startedAt, _next;
    private bool _seenStance, _seenCounter, _seenCharge;

    // Silk Spear: the parts that are hidden, the needle's hitbox and the gust that replaces it.
    private readonly List<Renderer> _spearParts = [];
    private Transform? _spearHitbox;
    private WindColumn? _gust;
    private Vector2 _gustOrigin, _gustDir;
    private float _gustUntil, _gustLength;

    private Transform? _ball, _stanceFlash, _counter, _charge;

    /// <summary>The blessed skill being cast right now, if any.</summary>
    internal static Skill Current => _instance ? _instance!._skill : Skill.None;

    /// <summary>Whether Hornet is in the middle of a blessed Sharpdart's dash, which goes farther.</summary>
    internal static bool Charging =>
        Current == Skill.Sharpdart && _instance!._hc.silkSpecialFSM && _instance._hc.silkSpecialFSM.ActiveStateName == "Silk Charge";

    /// <summary>Starts the wind of a skill that the blessing makes free. From <see cref="WindBlessing"/>.</summary>
    internal static void Begin(ToolItem tool)
    {
        if (!_instance)
            return;
        Skill skill = tool.name switch
        {
            "Silk Spear" => Skill.SilkSpear,
            "Thread Sphere" => Skill.ThreadStorm,
            "Parry" => Skill.CrossStitch,
            "Silk Charge" => Skill.Sharpdart,
            "Silk Bomb" => Skill.RuneRage,
            "Silk Boss Needle" => Skill.PaleNails,
            _ => Skill.None,
        };
        _instance!.BeginCast(skill);
    }

    private void Awake()
    {
        _instance = this;
        _hc = GetComponent<HeroController>();
        Transform? spear = transform.Find(Specials + "Needle Throw/needle_throw_simple");
        if (spear)
        {
            foreach (string part in new[] { "needle", "thread", "thread/zap thread", "burst", "glow", "core_rune" })
            {
                if (spear!.Find(part) is Transform t && t.TryGetComponent(out Renderer r))
                    _spearParts.Add(r);
            }
            _spearHitbox = spear!.Find("needle/Needle Damage");
        }
        _ball = transform.Find(Specials + "Sphere Ball/Ball");
        _stanceFlash = transform.Find(Specials + "Parry Stance Flash");
        _counter = transform.Find(Specials + "ParryDash Dmg");
        _charge = transform.Find(Specials + "Silk Charge Damager");
    }

    private void OnDestroy()
    {
        ShowSpear(true);
        if (_instance == this)
            _instance = null;
    }

    private void BeginCast(Skill skill)
    {
        End();
        _skill = skill;
        _startedAt = Time.time;
        _next = 0f;
        _seenStance = _seenCounter = _seenCharge = false;
        _gust = null;
    }

    private void End()
    {
        if (_skill == Skill.SilkSpear)
            ShowSpear(true);
        _skill = Skill.None;
    }

    private bool Finished
    {
        get
        {
            if (Time.time - _startedAt > LongestCast || !DrifterCrestPlugin.Crest.IsEquipped)
                return true;
            if (Time.time - _startedAt < 0.15f || !_hc.silkSpecialFSM)
                return false;
            string state = _hc.silkSpecialFSM.ActiveStateName;
            // Holding Rune Rage on casts it again, which the blessing doesn't pay for.
            return state == "Idle" || (_skill == Skill.RuneRage && state == "Silk Bomb Restart");
        }
    }

    private void Update()
    {
        if (_skill == Skill.None)
            return;
        // The spear's gust outlasts the cast, as it fades.
        if (Finished && !(_skill == Skill.SilkSpear && Time.time < _gustUntil))
        {
            End();
            return;
        }
        switch (_skill)
        {
            case Skill.SilkSpear:
                SilkSpear();
                break;
            case Skill.ThreadStorm:
                ThreadStorm();
                break;
            case Skill.CrossStitch:
                CrossStitch();
                break;
            case Skill.Sharpdart:
                Sharpdart();
                break;
        }
    }

    private void LateUpdate()
    {
        // The spear's own animation turns its parts back on.
        if (_skill == Skill.SilkSpear)
            ShowSpear(false);
    }

    private void ShowSpear(bool show)
    {
        foreach (Renderer part in _spearParts)
            if (part)
                part.forceRenderingOff = !show;
    }

    private float Size => Settings.BlessingHitbox.Value;

    /// <summary>A long gust that blows out as far as the spear goes, in place of the spear.</summary>
    private void SilkSpear()
    {
        if (!_spearHitbox || !_spearHitbox!.gameObject.activeInHierarchy)
            return;
        Vector2 tip = _spearHitbox.position;
        if (_gust == null)
        {
            _gustDir = tip.x >= _hc.transform.position.x ? Vector2.right : Vector2.left;
            _gustOrigin = new Vector2(_hc.transform.position.x, tip.y) - _gustDir * 0.4f;
            _gustLength = 1f;
            const float duration = 0.8f;
            _gustUntil = Time.time + duration;
            _gust = WindColumn.Play(_gustOrigin, _gustDir, 1.3f * Size, _gustLength, duration, flow: 34f,
                alpha: 1.3f, shoot: 0f, follow: _hc.transform, rings: 3, core: 0.8f, wisps: true);
            WindFx.Gust(_gustOrigin + _gustDir * 1.5f, _gustDir, 10, 30f, 0.4f * Size, 1.2f);
            WindSounds.Play(Settings.GustSound, 1.1f, pitch: 1.15f);
        }
        if (Time.time >= _gustUntil || !_gust)
            return;
        // Out as far as the needle has reached, and a little past its middle.
        Vector2 origin = _gustOrigin;
        float reach = Vector2.Dot(tip - origin, _gustDir) + 0.9f * Size;
        if (reach > _gustLength)
        {
            _gustLength = reach;
            _gust!.Length = reach;
        }
    }

    /// <summary>Clouds of air spinning round the ball, and streaks whirling with them.</summary>
    private void ThreadStorm()
    {
        if (!_ball || !_ball!.gameObject.activeInHierarchy || Time.time < _next)
            return;
        _next = Time.time + 0.14f;
        float radius = 1.6f;
        if (_ball.TryGetComponent(out CircleCollider2D circle))
            radius = circle.radius * Mathf.Abs(_ball.lossyScale.x);
        Vector2 centre = _ball.position;
        int turn = Random.value < 0.5f ? 1 : -1;
        WindRing.Play(centre, radius * 0.85f, radius * 1.2f, radius * 0.45f, 0.4f, spin: turn * 2.5f, alpha: 0.9f, follow: _ball);
        WindSwirl.Play(centre, radius * 1.05f, 3, radius * 9f, turn, 0.8f, lifetime: 0.3f, follow: _ball);
    }

    /// <summary>Wind gathering round Hornet in her stance, and a gust along her counter.</summary>
    private void CrossStitch()
    {
        if (!_seenStance && _stanceFlash && _stanceFlash!.gameObject.activeInHierarchy)
        {
            _seenStance = true;
            WindRing.Play(_hc.transform.position, 2.4f, 0.9f, 0.7f, 0.4f, spin: 2f, alpha: 0.9f, follow: _hc.transform);
            WindSwirl.Play(_hc.transform.position, 1.4f, 8, 10f, -1, 0.7f, lifetime: 0.3f, follow: _hc.transform);
        }
        if (_seenCounter || !_counter || !_counter!.gameObject.activeInHierarchy)
            return;
        _seenCounter = true;
        Vector2 dir = _hc.cState.facingRight ? Vector2.right : Vector2.left;
        Bounds box = _counter.TryGetComponent(out BoxCollider2D collider) ? collider.bounds : new Bounds(_hc.transform.position, new Vector3(6f, 1.5f));
        float length = Mathf.Max(box.size.x, 3f);
        float width = Mathf.Clamp(box.size.y, 1f, 3f);
        Vector2 start = (Vector2)box.center - dir * (length / 2f);
        WindColumn.Play(start, dir, width, length, 0.5f, flow: 30f, alpha: 1.2f, shoot: 0.08f, rings: 2, core: 0.8f, wisps: true);
        WindFx.Gust(box.center, dir, 12, 28f, width * 0.4f, 1.1f);
        WindSprites.Play(WindSprites.Kind.Puff, box.center, 0f, width * 1.6f, 1.5f, 0.35f);
    }

    /// <summary>
    /// Sharpdart's look is mostly Hornet herself, so this makes it bigger with air: a trail of
    /// wind behind her as wide as its hitbox, and air rushing past all round her.
    /// </summary>
    private void Sharpdart()
    {
        if (!_charge || !_charge!.gameObject.activeInHierarchy || !_charge.TryGetComponent(out Collider2D hitbox) || !hitbox.enabled)
            return;
        Vector2 dir = _hc.cState.facingRight ? Vector2.right : Vector2.left;
        Bounds box = hitbox.bounds;
        if (!_seenCharge)
        {
            _seenCharge = true;
            WindColumn.Play((Vector2)_hc.transform.position + dir * 0.6f, -dir, Mathf.Clamp(box.size.y * 1.3f, 1f, 3f), 4f, 0.55f,
                flow: 34f, alpha: 1.2f, shoot: 0.1f, follow: _hc.transform, rings: 2, core: 0.6f, wisps: true);
            WindSprites.Play(WindSprites.Kind.Ring, _hc.transform.position, 0f, box.size.y * 2f, 1.6f, 0.3f);
        }
        if (Time.time < _next)
            return;
        _next = Time.time + 0.025f;
        for (int i = 0; i < 2; i++)
        {
            Vector2 at = new(Random.Range(box.min.x, box.max.x), Random.Range(box.min.y, box.max.y));
            WindFx.Emit(at, -dir * Random.Range(18f, 26f), Random.Range(1f, 1.5f) * Size, 0.18f, Random.Range(0.6f, 0.9f));
        }
    }

    /// <summary>Whether a state machine action is Hornet's, in the given state.</summary>
    private static bool IsHeroState(HutongGames.PlayMaker.FsmStateAction action, string state)
    {
        HeroController hc = HeroController.instance;
        return hc && action.Fsm != null && action.Fsm.GameObject == hc.gameObject && action.State != null && action.State.Name == state;
    }

    [HarmonyPatch(typeof(SpawnRandomObjectsRadialRandom), nameof(SpawnRandomObjectsRadialRandom.OnEnter))]
    private static class RuneRagePatch
    {
        private static void Postfix(SpawnRandomObjectsRadialRandom __instance, List<GameObject> ___spawnedObjs)
        {
            if (Current != Skill.RuneRage || !IsHeroState(__instance, "Random Blasts"))
                return;
            foreach (GameObject cluster in ___spawnedObjs)
                if (cluster && cluster.activeInHierarchy)
                    BlessedCluster.Mark(cluster);
        }
    }

    /// <summary>
    /// Pale Nails' needles; Rune Rage's clusters when it aims them at enemies; and the blasts a
    /// blessed cluster sets off, which it does a moment after it's spawned, on its own.
    /// </summary>
    [HarmonyPatch(typeof(SpawnObjectFromGlobalPool), nameof(SpawnObjectFromGlobalPool.OnEnter))]
    private static class SpawnPatch
    {
        private static void Postfix(SpawnObjectFromGlobalPool __instance)
        {
            if (__instance.storeObject?.Value is not GameObject spawned || !spawned)
                return;
            if (__instance.Fsm?.GameObject is GameObject owner && owner && owner.TryGetComponent(out BlessedCluster cluster))
            {
                if (cluster.Blessed)
                    BlessedRune.Apply(spawned);
                return;
            }
            if (Current == Skill.PaleNails && IsHeroState(__instance, "BossNeedle Cast"))
                BlessedNail.Apply(spawned);
            else if (Current == Skill.RuneRage && IsHeroState(__instance, "Blast Enemy"))
                BlessedCluster.Mark(spawned);
        }
    }
}

/// <summary>
/// A Pale Nails needle that the blessing made bigger, with wind going round it for as long as
/// it's out, until it goes back to the pool and is put back as it was.
/// </summary>
internal sealed class BlessedNail : MonoBehaviour
{
    private const float Turns = 9f;

    private Vector3 _scale;
    private bool _blessed;
    private float _since, _angle;
    private Renderer? _sprite;
    private WindOrbit? _orbit;

    internal static void Apply(GameObject nail)
    {
        if (!nail.TryGetComponent(out BlessedNail blessed))
            blessed = nail.AddComponent<BlessedNail>();
        if (blessed._blessed)
            return;
        float size = Settings.BlessingHitbox.Value;
        Transform t = nail.transform;
        blessed._scale = t.localScale;
        t.localScale = Vector3.Scale(t.localScale, new Vector3(size, size, 1f));
        blessed._blessed = true;
        blessed._since = Time.time;
        blessed._angle = Random.Range(0f, Mathf.PI * 2f);
    }

    private void Awake()
    {
        Transform? sprite = transform.Find("Sprite");
        _sprite = sprite ? sprite!.GetComponent<Renderer>() : GetComponentInChildren<MeshRenderer>(includeInactive: true);
        _orbit = new WindOrbit("Drifter Nail Wind", rings: 3, streaks: 2, segments: 7);
        if (_sprite)
            _orbit.DrawOver(_sprite!);
    }

    private void LateUpdate()
    {
        if (!_blessed || _orbit == null)
            return;
        if (!_sprite || !_sprite!.enabled || !_sprite.gameObject.activeInHierarchy)
        {
            _orbit.Hide();
            return;
        }
        _angle += Turns * Time.deltaTime;
        // The needle lies along its sprite's x.
        Transform t = _sprite.transform;
        Bounds local = _sprite.localBounds;
        Vector2 centre = t.TransformPoint(local.center);
        Vector2 axis = t.TransformVector(Vector3.right);
        float half = local.extents.x * Mathf.Abs(t.lossyScale.x);
        float thick = local.extents.y * Mathf.Abs(t.lossyScale.y);
        float across = Mathf.Clamp(thick * 1.3f, 0.3f, 0.9f);
        float alpha = Mathf.Clamp01((Time.time - _since) / 0.2f) * 0.95f;
        _orbit.Draw(centre, axis, half * 0.55f, across, across * 0.3f, _angle, 1, across * 0.22f, hideBack: true, alpha, t.position.z - 0.01f);
    }

    private void OnDisable()
    {
        if (_blessed)
            transform.localScale = _scale;
        _blessed = false;
        _orbit?.Hide();
    }

    private void OnDestroy() => _orbit?.Destroy();
}

/// <summary>
/// One of Rune Rage's clusters, cast for free by the blessing. Its blasts are blessed when it
/// sets them off. See <see cref="BlessedRune"/>.
/// </summary>
internal sealed class BlessedCluster : MonoBehaviour
{
    internal bool Blessed { get; private set; }

    internal static void Mark(GameObject cluster)
    {
        if (!cluster.TryGetComponent(out BlessedCluster blessed))
            blessed = cluster.AddComponent<BlessedCluster>();
        blessed.Blessed = true;
    }

    private void OnDisable() => Blessed = false;
}

/// <summary>
/// A Rune Rage blast from a blessed cluster. It looks the same, but its hitbox is bigger, and a
/// ring of wind goes round the rune as far as the hitbox reaches, then bursts out as it blasts.
/// </summary>
internal sealed class BlessedRune : MonoBehaviour
{
    private const float Turns = 3.5f;

    private CircleCollider2D? _hitbox;
    private float _radius, _since, _blastAt, _angle;
    private bool _blessed, _blasted;
    private int _turn;
    private WindOrbit? _orbit;

    internal static void Apply(GameObject blast)
    {
        if (!blast.TryGetComponent(out BlessedRune blessed))
            blessed = blast.AddComponent<BlessedRune>();
        if (blessed._blessed || !blessed._hitbox)
            return;
        blessed._radius = blessed._hitbox!.radius;
        blessed._hitbox.radius *= Settings.BlessingHitbox.Value;
        blessed._blessed = true;
        blessed._blasted = false;
        blessed._since = Time.time;
        blessed._angle = Random.Range(0f, Mathf.PI * 2f);
        blessed._turn = Random.value < 0.5f ? 1 : -1;
    }

    private void Awake()
    {
        foreach (DamageEnemies damager in GetComponentsInChildren<DamageEnemies>(includeInactive: true))
        {
            if (damager.TryGetComponent(out CircleCollider2D circle))
            {
                _hitbox = circle;
                break;
            }
        }
        _orbit = new WindOrbit("Drifter Rune Wind", rings: 1, streaks: 5, segments: 8);
        foreach (SpriteRenderer sprite in GetComponentsInChildren<SpriteRenderer>(includeInactive: true))
        {
            if (sprite.name.StartsWith("focus_ring"))
            {
                _orbit.DrawOver(sprite);
                break;
            }
        }
    }

    private void LateUpdate()
    {
        if (!_blessed || _orbit == null || !_hitbox)
            return;
        Transform t = _hitbox!.transform;
        Vector2 centre = t.TransformPoint(_hitbox.offset);
        float radius = _hitbox.radius * Mathf.Max(Mathf.Abs(t.lossyScale.x), Mathf.Abs(t.lossyScale.y));
        if (!_blasted && _hitbox.enabled)
        {
            _blasted = true;
            _blastAt = Time.time;
            WindRing.Play(centre, radius * 0.75f, radius * 1.3f, radius * 0.35f, 0.4f, spin: _turn * 2f, alpha: 1f);
            WindFx.Burst(centre, WindFx.Scaled(6), radius * 7f, radius * 0.45f);
        }
        float alpha = Mathf.Clamp01((Time.time - _since) / 0.3f);
        if (_blasted)
            alpha *= Mathf.Clamp01(1f - (Time.time - _blastAt) / 0.25f);
        if (alpha <= 0f)
        {
            _orbit.Hide();
            return;
        }
        _angle += _turn * Turns * Time.deltaTime;
        _orbit.Draw(centre, Vector2.right, 0f, radius, radius, _angle, _turn, radius * 0.09f, hideBack: false, alpha * 0.9f, t.position.z - 0.01f);
    }

    private void OnDisable()
    {
        if (_blessed && _hitbox)
            _hitbox!.radius = _radius;
        _blessed = false;
        _orbit?.Hide();
    }

    private void OnDestroy() => _orbit?.Destroy();
}
