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
public partial class DrifterCrestPlugin : BaseUnityPlugin
{
    /// <summary>Internal crest name. Written to save files, so don't change it after release.</summary>
    internal const string CrestName = "Drifter";

    internal static CrestData Crest { get; private set; } = null!;

    internal static ManualLogSource Log { get; private set; } = null!;

    private void Awake()
    {
        Log = Logger;

        Settings.Init(Config);

        // Needleforge requires crests to be registered during Awake.
        // Anything not set here falls back to the Hunter crest.
        Crest = NeedleforgePlugin.AddCrest(
            name: CrestName,
            displayName: new LocalisedString($"Mods.{Id}", "CREST_NAME"),
            description: new LocalisedString($"Mods.{Id}", "CREST_DESC"),
            RealSprite: Art.LoadSprite("crest_line", 100),
            Silhouette: Art.LoadSprite("crest_fill", 100),
            CrestGlow: Art.LoadSprite("crest_glow", 100)
        );

        // It's found in the Chapel of the Drifter.
        Crest.UnlockedAtStart = false;

        // Needleforge hides crests from Eva otherwise. Her rewards need fixed numbers of slots, so
        // having more of them never puts one out of reach.
        Crest.slotsCountForEvaQuest = true;

        // Binding blesses the next silk skill, as well as healing as usual.
        Crest.BindCompleteEvent += WindBlessing.Grant;

        AddToolSlots();
        DrifterHudFrame.Setup(Crest);
        DrifterMoveset.Setup(Crest);

        Chapel.Init();
        SeamstressTalk.Init();

        Harmony harmony = new(Id);
        harmony.PatchAll(typeof(DrifterCrestPlugin).Assembly);

        Logger.LogInfo($"Plugin {Name} ({Id}) has loaded!");
    }

    /// <summary>The positions match the crest's design, Assets/crest_line.png.</summary>
    private static void AddToolSlots()
    {
        // Saves refer to slots by their order, so after release only ever add new ones to the
        // end. Skills and red tools share their bindings, so each of those needs a different one.
        Crest.AddSkillSlot(AttackToolBinding.Up, new Vector2(0f, 2.25f), isLocked: false);
        Crest.AddBlueSlot(new Vector2(-1.7f, 1.1f), isLocked: false);
        Crest.AddYellowSlot(new Vector2(1.7f, 1.1f), isLocked: false);
        Crest.AddSkillSlot(AttackToolBinding.Neutral, new Vector2(0f, 0.2f), isLocked: false);

        // Unlocked with memory lockets.
        Crest.AddRedSlot(AttackToolBinding.Down, new Vector2(0f, -2.4f), isLocked: true);
        Crest.AddBlueSlot(new Vector2(-1.7f, -1.2f), isLocked: true);
        Crest.AddYellowSlot(new Vector2(1.7f, -1.2f), isLocked: true);

        Crest.ApplyAutoSlotNavigation(angleRange: 80f);
    }
}
