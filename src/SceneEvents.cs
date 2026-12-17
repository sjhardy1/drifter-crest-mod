using System;
using UnityEngine.SceneManagement;

namespace DrifterCrest;

/// <summary>
/// SceneManager's sceneLoaded and sceneUnloaded, but run before any other mod's handlers. Unity
/// calls those handlers one after another, so one that throws stops all of those after it, and
/// this mod's would come last.
/// </summary>
internal static class SceneEvents
{
    internal static event Action<Scene, LoadSceneMode>? Loaded;
    internal static event Action<Scene>? Unloaded;

    internal static void RaiseLoaded(Scene scene, LoadSceneMode mode)
    {
        if (Loaded == null)
            return;
        foreach (Action<Scene, LoadSceneMode> handler in Loaded.GetInvocationList())
        {
            try
            {
                handler(scene, mode);
            }
            catch (Exception e)
            {
                DrifterCrestPlugin.Log.LogError($"Error after loading {scene.name}: {e}");
            }
        }
    }

    internal static void RaiseUnloaded(Scene scene)
    {
        if (Unloaded == null)
            return;
        foreach (Action<Scene> handler in Unloaded.GetInvocationList())
        {
            try
            {
                handler(scene);
            }
            catch (Exception e)
            {
                DrifterCrestPlugin.Log.LogError($"Error after unloading {scene.name}: {e}");
            }
        }
    }
}

[HarmonyLib.HarmonyPatch(typeof(SceneManager), "Internal_SceneLoaded")]
internal static class SceneLoadedPatch
{
    private static void Prefix(Scene scene, LoadSceneMode mode) => SceneEvents.RaiseLoaded(scene, mode);
}

[HarmonyLib.HarmonyPatch(typeof(SceneManager), "Internal_SceneUnloaded")]
internal static class SceneUnloadedPatch
{
    private static void Prefix(Scene scene) => SceneEvents.RaiseUnloaded(scene);
}
