using System;
using System.Linq;
using BepInEx.Configuration;

namespace DrifterCrest;

/// <summary>
/// Takes the crest away again, to be able to find it in its chapel with a save file that already
/// has it.
/// </summary>
internal static class CrestReset
{
    internal const string LocketName = "Crest Socket Unlocker";

    private static ConfigEntry<bool> _requested = null!;

    internal static void Init(ConfigFile config) => _requested = config.Bind(
        "Testing", "LockCrestOnNextLoad", false,
        "Locks the Drifter crest again in the next save file that's loaded, so that it can be "
        + "found in the Chapel of the Drifter again, plain. Memory lockets used on it are given back, "
        + "and the Seamstress will talk about it again, taking back the lockets she gave. Turns "
        + "itself off afterwards.");

    internal static void RunIfRequested()
    {
        if (!_requested.Value)
            return;
        _requested.Value = false;
        try
        {
            Run();
            SeamstressTalk.Forget();
        }
        catch (Exception e)
        {
            DrifterCrestPlugin.Log.LogError($"Couldn't lock the crest again: {e}");
        }
    }

    /// <summary>Both versions of the crest.</summary>
    private static readonly string[] Names = [DrifterCrestPlugin.CrestName, DrifterCrestPlugin.EvolvedName];

    private static void Run()
    {
        PlayerData save = PlayerData.instance;
        ToolCrestsData.Data plain = save.ToolEquips.GetData(DrifterCrestPlugin.CrestName);
        if (!plain.IsUnlocked)
            return;

        if (Names.Contains(save.CurrentCrestID))
            ToolItemManager.SetEquippedCrest(OtherCrest(save));
        if (Names.Contains(save.PreviousCrestID))
            save.PreviousCrestID = save.CurrentCrestID;

        // The evolved crest has the slots now, if it has evolved.
        ToolCrestsData.Data evolved = save.ToolEquips.GetData(DrifterCrestPlugin.EvolvedName);
        ToolCrestsData.Data crest = evolved.IsUnlocked ? evolved : plain;

        // Data of the crest itself, which knows the slots that started out locked.
        ToolCrest? definition = DrifterCrestPlugin.Crest.ToolCrest;
        int usedLockets = definition && crest.Slots != null
            ? definition!.Slots.Zip(crest.Slots, (slot, saved) => slot.IsLocked && saved.IsUnlocked).Count(used => used)
            : 0;
        if (usedLockets > 0)
        {
            CollectableItemsData.Data lockets = save.Collectables.GetData(LocketName);
            lockets.Amount += usedLockets;
            save.Collectables.SetData(LocketName, lockets);
        }

        foreach (string name in Names)
            save.ToolEquips.SetData(name, default);
        DrifterCrestPlugin.Log.LogInfo($"Locked the crest again and gave back {usedLockets} memory lockets.");
    }

    private static string OtherCrest(PlayerData save)
    {
        string previous = save.PreviousCrestID;
        if (!string.IsNullOrEmpty(previous) && !Names.Contains(previous)
            && save.ToolEquips.GetData(previous).IsUnlocked)
            return previous;
        return ToolItemManager.GetAllCrests()
            .FirstOrDefault(crest => !Names.Contains(crest.name) && crest.IsVisible)?.name ?? "Hunter";
    }
}
