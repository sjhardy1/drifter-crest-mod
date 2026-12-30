using System;
using System.Collections.Generic;
using System.Linq;
using HutongGames.PlayMaker;
using Needleforge.Attacks;
using Needleforge.Data;
using Silksong.FsmUtil;
using UnityEngine;

namespace DrifterCrest;

/// <summary>
/// Defines the crest's attacks, which each version of the crest has its own copy of. In
/// hitboxes, negative X is in front of Hornet and (0, 0) is the middle of her idle sprite;
/// rotation and scale are applied to the hitbox as well as the sprite.
/// </summary>
internal sealed class DrifterMoveset
{
    /// <summary>A pale blue, so the borrowed sprites look like air.</summary>
    private static readonly Color WindColour = new(0.82f, 0.94f, 1f, 0.9f);

    /// <summary>Outline of the Hunter dash stab sprite that the thrust is made from.</summary>
    private static readonly Vector2[] LanceHitbox =
    [
        new(-3.95f, 0f), new(-3.0f, 0.28f), new(0f, 0.42f), new(0.4f, 0f),
        new(0f, -0.42f), new(-3.0f, -0.28f),
    ];

    /// <summary>Only the tip clinks against walls.</summary>
    private static readonly Vector2[] LanceTinkerHitbox =
        [new(-3.95f, 0f), new(-3.4f, 0.25f), new(-3.0f, 0f), new(-3.4f, -0.25f)];

    /// <summary>Hunter's down attack's hitbox: a streak down and forwards from her needle.</summary>
    private static readonly Vector2[] FollowUpHitbox =
    [
        new(-0.087f, 0.147f), new(-0.012f, -0.509f), new(-1.024f, -1.399f), new(-1.903f, -1.949f),
        new(-1.533f, -1.011f), new(-0.969f, 0.056f),
    ];

    /// <summary>Where Hunter's down attack sits on Hornet, and how big it is.</summary>
    private static readonly Vector2 FollowUpPosition = new(0.69f, -0.37f);
    private const float FollowUpScale = 1.2f;

    /// <summary>The full circle drawn by Beast's spinning slash.</summary>
    private static readonly Vector2[] SpinHitbox = Circle(new Vector2(0f, -0.15f), 1.7f, 16);

    /// <summary>The tornado's funnel, from its bottom.</summary>
    private static readonly Vector2[] TornadoHitbox =
    [
        new(-Tornado.BottomWidth / 2f, 0f), new(-Tornado.Width / 2f, Tornado.Height),
        new(Tornado.Width / 2f, Tornado.Height), new(Tornado.BottomWidth / 2f, 0f),
    ];

    /// <summary>How far below the middle of Hornet her feet are. Measured once she exists.</summary>
    private static float _feetDepth = 1f;

    /// <summary>The sprint FSM that the dash attack fix was added to.</summary>
    private static PlayMakerFSM? _fixedSprint;

    /// <summary>The Hornet that what all versions share was last set up for.</summary>
    private static HeroController? _sharedSetupFor;

    private static readonly List<DrifterMoveset> All = [];

    /// <summary>The attacks of the version of the crest that's equipped, if one is.</summary>
    internal static DrifterMoveset? Current => All.FirstOrDefault(set => set.Crest.IsEquipped);

    internal readonly CrestData Crest;
    private readonly MovesetData _moveset;

    /// <summary>Along Hornet's needle, which is level and low in the frames the thrust plays over.</summary>
    private static readonly Vector2 SidePosition = new(0.3f, -0.52f);

    /// <summary>The wall slash uses the game's own pose, with the needle higher.</summary>
    private static readonly Vector2 WallSidePosition = new(0.3f, -0.3f);

    private static readonly Vector2 TornadoPosition = new(0f, 0.5f);

    /// <summary>The tap down attack: a short blast of air.</summary>
    internal readonly DownAttack Gust;

    /// <summary>The charged down attack: a much bigger blast.</summary>
    internal readonly DownAttack Gale;

    private readonly ChargedAttack.Step Strike;

    /// <summary>The dive after an updraft. It isn't in a slot of the moveset, so it's made by hand.</summary>
    internal readonly Attack FollowUpAttack;

    internal static void Setup(CrestData crest) => All.Add(new DrifterMoveset(crest));

    private DrifterMoveset(CrestData crest)
    {
        Crest = crest;
        MovesetData moveset = crest.Moveset;
        _moveset = moveset;

        // The down attacks read their type from the config, so this has to come first.
        moveset.HeroConfig = CreateHeroConfig();

        moveset.Slash = CreateThrust("Drifter Slash");
        moveset.AltSlash = CreateThrust("Drifter Slash Alt");
        moveset.WallSlash = CreateThrust("Drifter Wall Slash");
        moveset.WallSlash.Position = WallSidePosition;

        moveset.UpSlash = new Attack
        {
            Name = "Drifter Tornado",
            AnimLibrary = DrifterAnimations.Effects,
            AnimName = DrifterAnimations.Tornado,
            Hitbox = TornadoHitbox,
            Position = TornadoPosition,
            KnockbackMult = 0.25f,
        };

        // The blasts start from Hornet's middle and reach down past her feet.
        Gust = new DownAttack
        {
            Name = "Drifter Gust",
            AnimLibrary = DrifterAnimations.Effects,
            AnimName = DrifterAnimations.Gust,
            Hitbox = Box(1f, 1f),
            KnockbackMult = 0.75f,
        };
        Gale = new DownAttack
        {
            Name = "Drifter Gale",
            AnimLibrary = DrifterAnimations.Effects,
            AnimName = DrifterAnimations.Gale,
            Hitbox = Box(1f, 1f),
            KnockbackMult = 1.5f,
            StunDamage = 1.5f,
        };
        moveset.DownSlash = Gust;
        moveset.AltDownSlash = Gale;

        // Beast's leap. Needleforge replaces the dash attack with its own copy of Beast's, which
        // ApplySettings turns into two spins of wind once it exists.
        moveset.UseVanillaDashSlash = VanillaCrest.BEAST;

        Strike = new ChargedAttack.Step
        {
            Name = "Drifter Strike",
            AnimLibrary = DrifterAnimations.Effects,
            AnimName = DrifterAnimations.Spin,
            Color = WindColour,
            Hitbox = SpinHitbox,
            UseVanillaSound = VanillaCrest.BEAST,
            KnockbackMult = 1.2f,
            StunDamage = 1.5f,
            SpecialDamageTypes = HeavyStrike.SpecialTypes,
        };
        moveset.ChargedSlash = new ChargedAttack
        {
            Name = "Drifter Needle Strike",
            Steps = [Strike],
        };

        FollowUpAttack = new Attack
        {
            Name = "Drifter Follow Up",
            AnimLibrary = DrifterAnimations.Effects,
            AnimName = DrifterAnimations.FollowUp,
            Color = Color.white,
            Hitbox = FollowUpHitbox,
            Position = FollowUpPosition,
            KnockbackMult = 0.8f,
        };

        ApplySettings();
        moveset.OnInitialized += OnInitialized;
    }

    /// <summary>Also changes attacks that have already been created.</summary>
    private void ApplySettings()
    {
        MovesetData moveset = _moveset;
        // Hunter's values.
        ((HeroConfigNeedleforge)moveset.HeroConfig!).SetAttackFields(
            time: 0.35f, recovery: 0.15f, cooldown: Settings.AttackCooldown.Value,
            quickSpeedMult: 1.5f, quickCooldown: Settings.QuickAttackCooldown.Value);

        foreach (Attack side in new[] { moveset.Slash!, moveset.AltSlash!, moveset.WallSlash! })
        {
            side.DamageMult = Settings.SideDamage.Value;
            side.Scale = new Vector2(Settings.SideLength.Value, Settings.SideThickness.Value);
        }

        Attack tornado = moveset.UpSlash!;
        int hits = Settings.TornadoHits.Value;
        tornado.MultiHitMultipliers = [.. Enumerable.Repeat(Settings.TornadoDamage.Value, hits)];
        tornado.FramesBetweenMultiHits = PhysicsFrames(Settings.TornadoDuration.Value / hits);
        tornado.Scale = Vector2.one * Settings.TornadoSize.Value;

        Gust.DamageMult = Settings.GustDamage.Value;
        Gust.Hitbox = Box(Settings.GustWidth.Value, Settings.GustHeight.Value);
        Gust.TinkerHitbox = Box(Settings.GustWidth.Value, Settings.GustHeight.Value);
        Gale.DamageMult = Settings.GaleDamage.Value;
        Gale.Hitbox = Box(Settings.GaleWidth.Value, Settings.GaleHeight.Value);
        Gale.TinkerHitbox = Box(Settings.GaleWidth.Value, Settings.GaleHeight.Value);

        if (moveset.DashSlash?.Steps.FirstOrDefault() is DashAttack.Step dash)
        {
            // Both spins are one step, which hits each enemy twice. The first enemy it hits
            // bounces Hornet, as Beast's does.
            dash.UseVanillaAnimLibrary = null;
            dash.AnimLibrary = DrifterAnimations.Effects;
            dash.AnimName = DrifterAnimations.DashSpin;
            dash.Color = WindColour;
            dash.Hitbox = SpinHitbox;
            dash.TinkerHitbox = null;
            dash.Position = Vector3.zero;
            dash.KnockbackMult = 0.5f;
            dash.MultiHitMultipliers = [Settings.DashDamage.Value, Settings.DashDamage.Value];
            dash.FramesBetweenMultiHits = PhysicsFrames(DrifterAnimations.DashSpinTime / 2f);
            dash.Scale = Vector2.one * Settings.DashSize.Value;
        }

        Strike.DamageMult = Settings.StrikeDamage.Value;
        Strike.Scale = Vector2.one * Settings.StrikeSize.Value;

        FollowUpAttack.DamageMult = Settings.FollowUpDamage.Value;
        FollowUpAttack.Scale = Vector2.one * (FollowUpScale * Settings.FollowUpSize.Value);
    }

    private HeroConfigNeedleforge CreateHeroConfig()
    {
        HeroConfigNeedleforge config = ScriptableObject.CreateInstance<HeroConfigNeedleforge>();
        config.name = Crest.name;
        config.heroAnimOverrideLib = DrifterAnimations.Hornet;
        config.canBind = true;
        config.SetCanUseAbilities(true);
        config.wallSlashSlowdown = true;

        // Each version needs its own event, or both would start the same one's states.
        config.SetCustomDownslash(Crest.name.ToUpperInvariant() + " DOWNSLASH", Edit);

        // Hunter's values.
        config.SetDashStabFields(time: 0.14f, speed: -40f, bounceJumpSpeed: 18.6f);

        // A hop into the spin, without being pushed back.
        config.SetChargedSlashFields(recoils: false, doesKickoff: true);
        return config;
    }

    private static Attack CreateThrust(string name) => new()
    {
        Name = name,
        AnimLibrary = DrifterAnimations.Effects,
        AnimName = DrifterAnimations.Pierce,
        // A plain needle thrust: the wind blows around it, not on it.
        Color = Color.white,
        UseVanillaSound = VanillaCrest.HUNTER,
        Hitbox = LanceHitbox,
        TinkerHitbox = LanceTinkerHitbox,
        Position = SidePosition,
        KnockbackMult = 0.6f,
    };

    /// <summary>The down attack's states. See <c>HeroConfigNeedleforge.FsmEdit</c>.</summary>
    private void Edit(PlayMakerFSM fsm, FsmState start, out FsmState[] endStates) =>
        DownGust.Edit(this, fsm, start, out endStates);

    /// <summary>Runs every time a save is loaded, once Hornet and the attack objects exist.</summary>
    private void OnInitialized()
    {
        try
        {
            HeroController hc = HeroController.instance;
            if (_sharedSetupFor != hc)
            {
                SetupShared(hc);
                _sharedSetupFor = hc;
            }
            ApplySettings();
            MovesetData moveset = _moveset;

            // The thrusts: a whoosh, and a bounce off enemies hit in the air.
            foreach (Attack side in new[] { moveset.Slash!, moveset.AltSlash!, moveset.WallSlash! })
            {
                NailAttackBase thrust = Nail(side);
                side.GameObject!.AddComponent<AttackWind>().Setup(thrust);
                side.GameObject!.AddComponent<WindPogo>().Setup(hc, thrust);
            }

            // The tornado draws itself and stays out for its whole duration.
            NailSlash tornado = (NailSlash)Nail(moveset.UpSlash!);
            tornado.dontAddRecoiler = true;
            if (tornado.TryGetComponent(out NailSlashRecoil recoil))
            {
                tornado.EnemyDamager.HitResponded -= recoil.HitResponse;
                UnityEngine.Object.Destroy(recoil);
            }
            tornado.EnemyDamager.direction = 90f;
            tornado.gameObject.AddComponent<HiddenSprite>();
            // It clinks off walls like any attack, but it's out for long after Hornet attacked,
            // so it doesn't push her back.
            foreach (NailSlashTerrainThunk thunk in tornado.GetComponentsInChildren<NailSlashTerrainThunk>(true))
                thunk.doRecoil = false;
            tornado.gameObject.AddComponent<Tornado>().Setup(tornado);

            // The blasts draw themselves too, and push enemies down.
            foreach (DownAttack blast in new[] { Gust, Gale })
                blast.GameObject!.AddComponent<HiddenSprite>();

            // The needle strike: a swirl of wind all around, and a bounce off enemies.
            NailAttackBase strike = Nail(Strike);
            HeavyStrike.Apply(strike.EnemyDamager);
            SpinOutwards(strike);
            strike.gameObject.AddComponent<AttackSpin>().Setup(strike, Settings.StrikeSound, spins: 1, time: 0.3f, radius: 1.7f * Settings.StrikeSize.Value,
                impact: Settings.StrikeImpactSound);
            strike.gameObject.AddComponent<WindPogo>().Setup(hc, strike);

            // The dash attack: the same, twice over and smaller.
            DashAttack.Step dashStep = moveset.DashSlash!.Steps[0];
            NailAttackBase dash = Nail(dashStep);
            // Needleforge's copy of Beast's dash attack doesn't find Beast's slash sound, and
            // plays nothing, so it gets the strike's, which is the same one. Set on the audio
            // source itself: clearing UseVanillaSound makes Needleforge look for a crest named "".
            AudioSource strikeAudio = Strike.GameObject!.GetComponent<AudioSource>();
            AudioSource dashAudio = dash.GetComponent<AudioSource>();
            if (strikeAudio && strikeAudio.clip && dashAudio)
                dashAudio.clip = strikeAudio.clip;
            else
                DrifterCrestPlugin.Log.LogWarning("Couldn't find a sound for the dash attack.");
            SpinOutwards(dash);
            dash.gameObject.AddComponent<AttackSpin>().Setup(dash, Settings.DashSound, spins: 2, time: DrifterAnimations.DashSpinTime, radius: 1.7f * Settings.DashSize.Value);
            dash.gameObject.AddComponent<WindPogo>().Setup(hc, dash);
            // Curled up spinning, she doesn't get hurt running into enemies.
            dash.AttackStarting += () =>
            {
                if (Crest.IsEquipped)
                    hc.parryInvulnTimer = Mathf.Max(hc.parryInvulnTimer, DrifterAnimations.DashSpinTime + 0.05f);
            };

            AddFollowUp(hc, moveset.Slash!.GameObject!.transform.parent);
        }
        catch (Exception e)
        {
            // An exception here would stop every other modded crest from initializing too.
            DrifterCrestPlugin.Log.LogError($"Couldn't set up the {Crest.name} moveset: {e}");
        }
    }

    /// <summary>What every version of the crest uses, set up once for each Hornet.</summary>
    private static void SetupShared(HeroController hc)
    {
        _feetDepth = hc.transform.position.y - hc.col2d.bounds.min.y;
        Settings.Reload();

        DrifterAnimations.Fill(
            hunter: VanillaReferences.GetLibraryForCrestType(VanillaCrest.HUNTER)!,
            beast: VanillaReferences.GetLibraryForCrestType(VanillaCrest.BEAST)!,
            shaman: VanillaReferences.GetLibraryForCrestType(VanillaCrest.SHAMAN)!);
        WindSprites.Find(hc);
        WindSounds.Setup(hc);
        Updraft.Find(hc);
        Tornado.ClearCopies();
        if (!hc.GetComponent<WindBlessing>())
            hc.gameObject.AddComponent<WindBlessing>();
        if (!hc.GetComponent<BlessedSkills>())
            hc.gameObject.AddComponent<BlessedSkills>();
        if (!hc.GetComponent<AirSpeed>())
            hc.gameObject.AddComponent<AirSpeed>();
        if (!hc.GetComponent<GustLiftReset>())
            hc.gameObject.AddComponent<GustLiftReset>();
    }

    /// <summary>Makes the follow-up's attack, which the moveset doesn't make itself.</summary>
    private void AddFollowUp(HeroController hc, Transform parent)
    {
        // Everything has to be set up before the attack's components wake up.
        GameObject holder = new("Drifter Follow Up Holder");
        holder.SetActive(false);
        holder.transform.SetParent(parent, worldPositionStays: false);
        GameObject dive = FollowUpAttack.CreateGameObject(holder, hc);

        NailSlash slash = dive.GetComponent<NailSlash>();
        // It bounces Hornet off what it hits instead of pushing her back, and knocks enemies down.
        slash.dontAddRecoiler = true;
        slash.EnemyDamager.direction = 270f;
        foreach (NailSlashTerrainThunk thunk in dive.GetComponentsInChildren<NailSlashTerrainThunk>(true))
            thunk.doRecoil = false;
        // Hunter's down attack's sound.
        AudioSource audio = dive.GetComponent<AudioSource>();
        Transform? hunter = hc.transform.Find("Attacks/Default/DownSlash");
        if (hunter && hunter!.TryGetComponent(out AudioSource hunterAudio) && hunterAudio.clip)
            audio.clip = hunterAudio.clip;
        else
            DrifterCrestPlugin.Log.LogWarning("Couldn't find Hunter's down attack sound for the follow-up.");
        dive.AddComponent<AttackWind>().Setup(slash);
        dive.AddComponent<FollowUpHit>().Setup(slash);
        holder.SetActive(true);
    }

    private static NailAttackBase Nail(AttackBase attack) => attack.GameObject!.GetComponent<NailAttackBase>();

    /// <summary>Knocks enemies away from Hornet, whichever side of her they're on.</summary>
    private static void SpinOutwards(NailAttackBase attack) =>
        attack.EnemyDamager.directionSourceOverride = DamageEnemies.DirectionSourceOverrides.CircleDirection;

    /// <summary>How many physics steps make up <paramref name="seconds"/>.</summary>
    private static int PhysicsFrames(float seconds) => Mathf.Max(1, Mathf.RoundToInt(seconds / Time.fixedDeltaTime));

    /// <summary>
    /// A box from Hornet's lower half down, as wide as <paramref name="width"/>, reaching
    /// <paramref name="height"/> past her feet.
    /// </summary>
    private static Vector2[] Box(float width, float height)
    {
        float w = width / 2f, top = -_feetDepth * 0.4f, bottom = -_feetDepth - height;
        return [new(-w, top), new(-w, bottom), new(w, bottom), new(w, top)];
    }

    /// <summary>
    /// Needleforge points Beast's dash attack at the crest's own attack only when the crest's
    /// down attack is Beast's too, so with any other down attack the leap spins without
    /// attacking. This points it at the crest's attack as the slash starts. The FSM is only
    /// ready to change once Hornet has started.
    /// </summary>
    internal static void FixDashAttack(HeroController hc)
    {
        PlayMakerFSM sprint = hc.sprintFSM;
        if (sprint == _fixedSprint)
            return;
        FsmState? slash = sprint.GetState("Warrior Slash");
        if (slash == null)
        {
            DrifterCrestPlugin.Log.LogWarning("Couldn't find the sprint FSM's Warrior Slash; the dash attack won't hit.");
            return;
        }
        FsmGameObject current = sprint.GetGameObjectVariable("Current Attack");
        slash.InsertMethod(0, () => Guarded.Run(() =>
        {
            if (Current?._moveset.DashSlash?.Steps[0].GameObject is GameObject spin && spin)
                current.Value = spin;
        }, "starting the dash attack"));
        _fixedSprint = sprint;
    }

    private static Vector2[] Circle(Vector2 centre, float radius, int points)
    {
        Vector2[] circle = new Vector2[points];
        for (int i = 0; i < points; i++)
        {
            float angle = i * Mathf.PI * 2f / points;
            circle[i] = centre + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius;
        }
        return circle;
    }
}

[HarmonyLib.HarmonyPatch(typeof(HeroController), "Start")]
internal static class FixDashAttackPatch
{
    private static void Postfix(HeroController __instance)
    {
        try
        {
            DrifterMoveset.FixDashAttack(__instance);
        }
        catch (Exception e)
        {
            DrifterCrestPlugin.Log.LogError($"Couldn't fix the dash attack: {e}");
        }
    }
}
