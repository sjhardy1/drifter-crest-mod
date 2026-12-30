using BepInEx;
using BepInEx.Logging;
using HarmonyLib;
using Needleforge;
using Needleforge.Data;
using TeamCherry.Localization;
using UnityEngine;

namespace DrifterCrest;

[BepInAutoPlugin(id: "io.github.sjhardy1.driftercrest")]
[BepInDependency("io.github.needleforge", "0.10.0")]
[BepInDependency("org.silksong-modding.fsmutil", "0.3.17")]
[BepInDependency("org.silksong-modding.prepatcher", "1.4.0")]
[BepInDependency("org.silksong-modding.i18n", "1.1.1")]
// Not needed, but loading after it lets this patch it if it's there: see MultiplayerCrestPatch.
[BepInDependency(MultiplayerCrestPatch.PluginId, BepInDependency.DependencyFlags.SoftDependency)]
[BepInDependency(CrestWheelCompat.PluginId, BepInDependency.DependencyFlags.SoftDependency)]
public partial class DrifterCrestPlugin : BaseUnityPlugin
{
    // Internal crest names. Written to save files, so don't change them after release.

    /// <summary>The crest as it's found: plain, without the bind's blessing.</summary>
    internal const string CrestName = "Drifter";

    /// <summary>
    /// The crest once it has evolved: a crest of its own that replaces the plain one, like the
    /// Hunter crest's upgrades.
    /// </summary>
    internal const string EvolvedName = "Drifter_v2";

    internal static CrestData Crest { get; private set; } = null!;

    internal static CrestData Evolved { get; private set; } = null!;

    /// <summary>Whether either version of the crest is equipped.</summary>
    internal static bool IsEquipped => Crest.IsEquipped || Evolved.IsEquipped;

    internal static ManualLogSource Log { get; private set; } = null!;

    private void Awake()
    {
        Log = Logger;

        Settings.Init(Config);

        // Needleforge requires crests to be registered during Awake. The plain crest has to come
        // first: it sets up what both versions share.
        Crest = AddCrest(CrestName, "_simple", "CREST_DESC_PLAIN");
        Evolved = AddCrest(EvolvedName, "", "CREST_DESC");

        // It's found in the Chapel of the Drifter.
        Crest.UnlockedAtStart = false;
        // The Seamstress's memories evolve it: see CrestEvolution.
        Evolved.UnlockedAtStart = false;

        // Needleforge hides crests from Eva otherwise. Her rewards need fixed numbers of slots, so
        // having more of them never puts one out of reach. Like the game's own upgrades, the
        // evolved crest counts through the plain one.
        Crest.slotsCountForEvaQuest = true;

        // Only the evolved crest's bind blesses the next silk skill, as well as healing as usual.
        Evolved.BindCompleteEvent += WindBlessing.Grant;

        Chapel.Init();
        SeamstressTalk.Init();

        Harmony harmony = new(Id);
        Guarded.PatchAll(harmony, typeof(DrifterCrestPlugin).Assembly);
        CrestWheelCompat.Register();

        Logger.LogInfo($"Plugin {Name} ({Id}) has loaded!");
    }

    /// <param name="suffix">Of the names of its images in Assets/.</param>
    /// <param name="description">Only the evolved crest's mentions binding.</param>
    private CrestData AddCrest(string name, string suffix, string description)
    {
        CrestData crest = NeedleforgePlugin.AddCrest(
            name: name,
            displayName: new LocalisedString($"Mods.{Id}", "CREST_NAME"),
            description: new LocalisedString($"Mods.{Id}", description),
            RealSprite: Art.LoadSprite("crest_line" + suffix, 100),
            Silhouette: Art.LoadSprite("crest_fill" + suffix, 100),
            CrestGlow: Art.LoadSprite("crest_glow" + suffix, 100)
        );
        AddToolSlots(crest);
        DrifterHudFrame.Setup(crest, suffix);
        DrifterMoveset.Setup(crest);
        return crest;
    }

    /// <summary>
    /// The positions match the crest's design, Assets/crest_line.png. Both versions have the same
    /// slots, as the evolved crest takes over the plain one's tools and unlocked slots.
    /// </summary>
    private static void AddToolSlots(CrestData crest)
    {
        // Saves refer to slots by their order, so after release only ever add new ones to the
        // end. Skills and red tools share their bindings, so each of those needs a different one.
        crest.AddSkillSlot(AttackToolBinding.Up, new Vector2(0f, 2.25f), isLocked: false);
        crest.AddBlueSlot(new Vector2(-1.7f, 1.1f), isLocked: false);
        crest.AddYellowSlot(new Vector2(1.7f, 1.1f), isLocked: false);
        crest.AddSkillSlot(AttackToolBinding.Neutral, new Vector2(0f, 0.2f), isLocked: false);

        // Unlocked with memory lockets.
        crest.AddRedSlot(AttackToolBinding.Down, new Vector2(0f, -2.4f), isLocked: true);
        crest.AddBlueSlot(new Vector2(-1.7f, -1.2f), isLocked: true);
        crest.AddYellowSlot(new Vector2(1.7f, -1.2f), isLocked: true);

        crest.ApplyAutoSlotNavigation(angleRange: 80f);
    }
}
