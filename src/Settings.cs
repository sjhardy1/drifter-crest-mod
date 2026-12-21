using System;
using BepInEx.Configuration;

namespace DrifterCrest;

/// <summary>
/// Everything that can be changed in BepInEx/config/io.github.sjhardy1.driftercrest.cfg.
/// The names of sections and settings are how the file refers to them, so renaming one resets
/// it for everybody who has changed it.
/// </summary>
internal static class Settings
{
    private const string Needle = "Needle", Side = "Side Slash", Down = "Down Slash", Up = "Tornado",
        Strike = "Needle Strike", Dash = "Dash Slash", FollowUpSection = "Follow Up", Bind = "Bind", Movement = "Movement",
        Tools = "Tools", Sounds = "Sounds";

    private static ConfigFile _file = null!;

    internal static ConfigEntry<float> AttackCooldown = null!;
    internal static ConfigEntry<float> QuickAttackCooldown = null!;
    internal static ConfigEntry<float> WindAmount = null!;
    internal static ConfigEntry<bool> ScreenWideUpdraft = null!;
    internal static ConfigEntry<float> PogoHeight = null!;
    internal static ConfigEntry<float> CloudOpacity = null!;
    internal static ConfigEntry<float> CloudSpeed = null!;
    internal static ConfigEntry<float> SpinCloudRadius = null!;

    internal static ConfigEntry<float> SideDamage = null!;
    internal static ConfigEntry<float> SideLength = null!;
    internal static ConfigEntry<float> SideThickness = null!;

    internal static ConfigEntry<float> GustDamage = null!;
    internal static ConfigEntry<float> GustWidth = null!;
    internal static ConfigEntry<float> GustHeight = null!;
    internal static ConfigEntry<float> HoldTime = null!;
    internal static ConfigEntry<float> ChargeTime = null!;
    internal static ConfigEntry<float> GaleDamage = null!;
    internal static ConfigEntry<float> GaleWidth = null!;
    internal static ConfigEntry<float> GaleHeight = null!;
    internal static ConfigEntry<float> GaleBounce = null!;
    internal static ConfigEntry<float> GustPush = null!;
    internal static ConfigEntry<float> GalePush = null!;
    internal static ConfigEntry<float> PushFalloff = null!;

    internal static ConfigEntry<float> TornadoDamage = null!;
    internal static ConfigEntry<int> TornadoHits = null!;
    internal static ConfigEntry<float> TornadoDuration = null!;
    internal static ConfigEntry<float> TornadoRise = null!;
    internal static ConfigEntry<float> TornadoSize = null!;

    internal static ConfigEntry<float> StrikeDamage = null!;
    internal static ConfigEntry<float> StrikeSize = null!;

    internal static ConfigEntry<float> DashDamage = null!;
    internal static ConfigEntry<float> DashSize = null!;

    internal static ConfigEntry<float> FollowUpDamage = null!;
    internal static ConfigEntry<float> FollowUpSize = null!;
    internal static ConfigEntry<float> FollowUpWindow = null!;
    internal static ConfigEntry<float> FollowUpSpeed = null!;
    internal static ConfigEntry<float> FollowUpTime = null!;

    internal static ConfigEntry<float> WeightedBeltRise = null!;

    internal static ConfigEntry<float> BlessingTime = null!;
    internal static ConfigEntry<float> BlessingHitbox = null!;

    internal static ConfigEntry<float> AirSpeed = null!;

    internal static ConfigEntry<string> AttackSound = null!;
    internal static ConfigEntry<string> PogoSound = null!;
    internal static ConfigEntry<string> GustSound = null!;
    internal static ConfigEntry<string> ChargeSound = null!;
    internal static ConfigEntry<string> GaleSound = null!;
    internal static ConfigEntry<string> GaleImpactSound = null!;
    internal static ConfigEntry<string> StrikeImpactSound = null!;
    internal static ConfigEntry<string> TornadoSound = null!;
    internal static ConfigEntry<string> StrikeSound = null!;
    internal static ConfigEntry<string> DashSound = null!;
    internal static ConfigEntry<string> BlessingSound = null!;
    internal static ConfigEntry<string> EvolveSound = null!;
    internal static ConfigEntry<string> EvolveFlashSound = null!;
    internal static ConfigEntry<string> EvolveEndSound = null!;
    internal static ConfigEntry<float> WindVolume = null!;

    internal static void Init(ConfigFile file)
    {
        _file = file;
        bool saves = file.SaveOnConfigSet;
        file.SaveOnConfigSet = false; // otherwise it's written again for every single setting

        AttackCooldown = Number(Needle, "AttackCooldown", 0.41f, 0.3f, 2f,
            "Seconds between attacks. Hunter's is the same, and Shaman's is 0.5.");
        QuickAttackCooldown = Number(Needle, "QuickAttackCooldown", 0.205f, 0.15f, 2f,
            "Seconds between attacks while Hornet attacks faster than usual, such as with Flea Brew.");
        WindAmount = Number(Needle, "WindAmount", 1f, 0f, 3f,
            "How many wind streaks the bind's wind and the column of rising air make. With 0 they make none.");
        ScreenWideUpdraft = file.Bind(Needle, "ScreenWideUpdraft", true,
            "When the side thrust, dash attack or needle strike bounces Hornet off something, wind rushes up across the whole screen. "
            + "Turned off, a column of rising air carries her up instead.");
        PogoHeight = Number(Needle, "PogoHeight", 1.4f, 1f, 3f,
            "How many times higher than a normal pogo the side thrust, needle strike and dash attack bounce Hornet "
            + "off what they hit, since she isn't already above it.");
        CloudOpacity = Number(Needle, "CloudOpacity", 1f, 0f, 3f,
            "How strong the clouds of air in the blasts of air, the tornado and the updrafts are. "
            + "They're drawn like the Far Fields' updrafts. With 0 they're invisible.");
        CloudSpeed = Number(Needle, "CloudSpeed", 1f, 0.1f, 4f,
            "How fast the clouds of air in the blasts of air, the tornado and the updrafts move.");
        SpinCloudRadius = Number(Needle, "SpinCloudRadius", 0.8f, 0.3f, 2f,
            "How far from Hornet the ring of clouds round the needle strike and the dash attack's spins starts, "
            + "as a multiple of how far the spin reaches. It spreads out a little further as it fades.");

        SideDamage = Damage(Side, "Damage", 1f);
        SideLength = Number(Side, "Length", 1.25f, 0.5f, 3f,
            "How long the thrust is, as a multiple of Hunter's dash attack, which reaches about 4 units. "
            + "Hornet is about 2.5 units tall.");
        SideThickness = Number(Side, "Thickness", 0.6f, 0.2f, 2f,
            "How thick the thrust is, as a multiple of Hunter's dash attack.");

        GustDamage = Damage(Down, "Damage", 1f);
        GustWidth = Number(Down, "Width", 2.6f, 0.5f, 8f, "How wide the blast of air is. Hornet is about 1 unit wide.");
        GustHeight = Number(Down, "Height", 3.8f, 0.5f, 8f, "How far below Hornet the blast of air reaches.");
        HoldTime = Number(Down, "HoldTime", 0.2f, 0.05f, 1f,
            "Seconds after the blast until it counts as holding the button, which starts the charge.");
        ChargeTime = Number(Down, "ChargeTime", 0.65f, 0.05f, 5f,
            "Seconds of charging, while Hornet floats in place, until the big blast goes off.");
        GaleDamage = Damage(Down, "ChargedDamage", 2f);
        GaleWidth = Number(Down, "ChargedWidth", 3.6f, 0.5f, 12f, "How wide the charged blast is.");
        GaleHeight = Number(Down, "ChargedHeight", 6.6f, 0.5f, 12f, "How far below Hornet the charged blast reaches.");
        GustPush = Number(Down, "Push", 5f, 0f, 30f,
            "How fast each blast pushes Hornet back up, whether it hits anything or not, in units per second. "
            + "She runs at 8.25, and a pogo bounces her at about 15.");
        GalePush = Number(Down, "ChargedPush", 7f, 0f, 30f, "How fast the charged blast pushes Hornet back up.");
        PushFalloff = Number(Down, "PushFalloff", 0.6f, 0f, 1f,
            "The push gets multiplied by this with every blast in a row, until Hornet lands, clings to a wall "
            + "or bounces off something. With 1 it never gets weaker.");
        GaleBounce = Number(Down, "ChargedBounce", 2.2f, 1f, 5f,
            "How much higher than a normal pogo Hornet bounces off something the charged blast hits.");

        TornadoDamage = Damage(Up, "DamagePerHit", 0.35f);
        TornadoHits = Whole(Up, "Hits", 3, 1, 20, "How many times the tornado hits each enemy inside it.");
        TornadoDuration = Number(Up, "Duration", 0.9f, 0.1f, 10f, "Seconds that the tornado lasts.");
        TornadoRise = Number(Up, "Rise", 1.2f, 0f, 10f, "How far the tornado rises while it lasts.");
        TornadoSize = Size(Up, "Size", "the tornado");

        StrikeDamage = Damage(Strike, "Damage", 2.5f);
        StrikeSize = Number(Strike, "Size", 2.2f, 0.25f, 4f,
            "How big the circle is. At 1 it reaches about 1.7 units from Hornet.");

        DashDamage = Damage(Dash, "DamagePerSpin", 1f);
        DashSize = Number(Dash, "Size", 1.3f, 0.25f, 4f,
            "How big the circles are. At 1 they reach about 1.7 units from Hornet.");

        FollowUpDamage = Damage(FollowUpSection, "Damage", 1f);
        FollowUpSize = Size(FollowUpSection, "Size", "the follow-up dive");
        FollowUpWindow = Number(FollowUpSection, "Window", 2f, 0.1f, 10f,
            "Seconds after the wind lifts Hornet during which her next attack is the follow-up dive. "
            + "It also ends when she lands or clings to a wall. Wanderer's dash attack combo allows 0.15.");
        FollowUpSpeed = Number(FollowUpSection, "Speed", 1f, 0.25f, 3f,
            "How fast the dive is, as a multiple of Hunter's down attack, which dives at 26 units a second.");
        FollowUpTime = Number(FollowUpSection, "Time", 1f, 0.25f, 5f,
            "How long the dive lasts, as a multiple of Hunter's down attack, which dives for 0.1 seconds.");

        WeightedBeltRise = Number(Tools, "WeightedBeltRise", 0.5f, 0f, 1f,
            "With the Weighted Belt, how much of the usual rise is left when the wind lifts Hornet off what the "
            + "side thrust, dash attack or needle strike hit. 0.5 is 50% less.");

        BlessingTime = Number(Bind, "FreeSkillTime", 5f, 0f, 60f,
            "Seconds after binding during which a silk skill costs no silk.");
        BlessingHitbox = Number(Bind, "FreeSkillHitbox", 1.5f, 1f, 3f,
            "How much bigger the free silk skill's hitbox is, and how much farther a free Sharpdart goes. 1.5 is 50% more.");

        AirSpeed = Number(Movement, "AirSpeed", 1.2f, 1f, 2f,
            "Hornet moves this many times faster in the air. 1.2 is 20% faster.");

        WindVolume = Number(Sounds, "Volume", 1f, 0f, 2f, "Volume of the crest's wind sounds. Above 1 makes them louder than the game's own sounds.");
        AttackSound = Sound("Attack", "hero_dash", "the whoosh of every needle attack");
        PogoSound = Sound("Pogo", "wind_whistle", "the side thrust, dash attack or needle strike bouncing Hornet off something");
        GustSound = Sound("Blast", "wind_gust", "the down attack's blast of air");
        ChargeSound = Sound("Charge", "hornet_superjump_pt_3_charge_ready", "charging the down attack");
        GaleSound = Sound("ChargedBlast", "hornet_superjump_pt_7_hornet_jump_big_2d", "the charged blast");
        GaleImpactSound = Sound("ChargedBlastImpact", "wind_boom", "the thump under the charged blast");
        TornadoSound = Sound("Tornado", "hero_nail_art_cyclone_slash_short", "the tornado");
        StrikeSound = Sound("NeedleStrike", "hornet_forward_spin_single", "the needle strike's spin");
        StrikeImpactSound = Sound("NeedleStrikeImpact", "hornet_reaper_needle_art", "the burst under the needle strike's spin");
        DashSound = Sound("DashSpin", "hornet_forward_spin_single", "each spin of the dash attack");
        BlessingSound = Sound("FreeSkill", "wind_whistle", "binding and using the free silk skill");
        EvolveSound = Sound("Evolve", "ui_eva_hunter_upgrade_shrine_white_build",
            "Hornet powering up as the crest evolves (Eva's, which lasts until the screen is black)");
        EvolveFlashSound = Sound("EvolveFlash", "", "the flash as the crest evolves");
        EvolveEndSound = Sound("EvolveEnd", "hornet_misc_foley_move_2", "Hornet standing up with the evolved crest");

        // These used to be the umbrella opening, which doesn't sound much like wind. Settings
        // still at that old default move to the new one.
        foreach (ConfigEntry<string> entry in new[] { PogoSound, GustSound, BlessingSound })
        {
            if (entry.Value == "hornet_umbrella_open")
                entry.Value = (string)entry.DefaultValue;
        }
        // The crest evolving used wind sounds before Eva's could be loaded.
        foreach ((ConfigEntry<string> entry, string old) in new[]
        {
            (EvolveSound, "hornet_superjump_pt_3_charge_ready"), (EvolveFlashSound, "wind_boom"), (EvolveEndSound, "wind_whistle"),
        })
        {
            if (entry.Value == old)
                entry.Value = (string)entry.DefaultValue;
        }
        // The needle strike's first heavier sound was too quiet to hear.
        if (StrikeImpactSound.Value == "hornet_needle_art_release_burst")
            StrikeImpactSound.Value = (string)StrikeImpactSound.DefaultValue;

        CrestReset.Init(file);
        file.Save();
        file.SaveOnConfigSet = saves;
    }

    /// <summary>Picks up changes that were made to the file while the game was running.</summary>
    internal static void Reload()
    {
        try
        {
            _file.Reload();
        }
        catch (Exception e)
        {
            DrifterCrestPlugin.Log.LogWarning($"Couldn't read the settings again: {e.Message}");
        }
    }

    internal static ConfigEntry<float> Damage(string section, string key, float value) => Number(
        section, key, value, 0f, 20f, "Damage, as a multiple of the needle's.");

    internal static ConfigEntry<float> Size(string section, string key, string what) => Number(
        section, key, 1f, 0.25f, 4f, $"Makes {what} this many times bigger than usual.");

    internal static ConfigEntry<float> Number(
        string section, string key, float value, float min, float max, string description) =>
        _file.Bind(section, key, value, new ConfigDescription(description, new AcceptableValueRange<float>(min, max)));

    internal static ConfigEntry<int> Whole(
        string section, string key, int value, int min, int max, string description) =>
        _file.Bind(section, key, value, new ConfigDescription(description, new AcceptableValueRange<int>(min, max)));

    private static ConfigEntry<string> Sound(string key, string value, string what) => _file.Bind(
        Sounds, key, value,
        $"The sound for {what}, by name. The mod's own are wind_whistle and wind_gust. Any of the "
        + "game's sounds that's loaded along with Hornet works too, such as hero_dash, "
        + "hornet_umbrella_open, hornet_jump, hornet_backdash_parry, hornet_silk_sprint_start_burst "
        + "or hero_nail_art_cyclone_slash_short. Empty for none.");
}
