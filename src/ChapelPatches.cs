using System.Reflection;
using HarmonyLib;

namespace DrifterCrest;

/// <summary>Lets the game load the chapel as a room of its own. See <see cref="Chapel"/>.</summary>
[HarmonyPatch]
internal static class ChapelPatches
{
    [HarmonyPatch(typeof(GameManager), nameof(GameManager.BeginSceneTransition))]
    [HarmonyPrefix]
    private static bool BeginSceneTransition(GameManager __instance, GameManager.SceneLoadInfo info) =>
        Chapel.OnTransitionStarting(__instance, info);

    [HarmonyPatch(typeof(GameManager), nameof(GameManager.GetBaseSceneName))]
    [HarmonyPrefix]
    private static bool GetBaseSceneName(string fullSceneName, ref string __result)
    {
        if (Chapel.Current is not { } room || fullSceneName != room.Template)
            return true;
        __result = room.Name;
        return false;
    }

    /// <summary>This one looks for the room by the name that it was loaded with.</summary>
    [HarmonyPatch(typeof(GameManager), nameof(GameManager.RefreshTilemapInfo))]
    [HarmonyPrefix]
    private static void RefreshTilemapInfo(ref string targetScene)
    {
        if (Chapel.Find(targetScene) is { } room)
            targetScene = room.Template;
    }

    [HarmonyPatch(typeof(GameManager), nameof(GameManager.GetRespawnInfo))]
    [HarmonyPrefix]
    private static void GetRespawnInfo() => Chapel.RegisterRespawnPoint();

    [HarmonyPatch(typeof(GameMap), nameof(GameMap.PositionCompassAndCorpse))]
    [HarmonyPrefix]
    private static void PositionCompassAndCorpse() => Chapel.SendCocoonOutside();
}

/// <summary>The map shows Hornet at the chapel's door while she's inside.</summary>
[HarmonyPatch]
internal static class ChapelMapPatch
{
#pragma warning disable HARMONIZE004
    // It isn't in the version of the game that this is compiled against.
    private static bool Prepare() => TargetMethod() != null;

    private static MethodBase? TargetMethod() =>
        AccessTools.Method(typeof(GameMap), "GetSceneName", [typeof(string)]);
#pragma warning restore HARMONIZE004

    [HarmonyPrefix]
    private static void Prefix(ref string __0)
    {
        if (Chapel.Find(__0) != null)
            __0 = Chapel.EntranceScene;
    }
}
