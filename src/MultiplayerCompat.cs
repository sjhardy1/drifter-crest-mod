using System;
using System.Linq;
using System.Reflection;

namespace DrifterCrest;

/// <summary>
/// Silksong Multiplayer (SSMP) tells the other players which crest Hornet wears, but it only knows
/// the game's own crests and throws an error for any other, in the middle of whatever changed the
/// crest or played Hornet's attack. With this crest, that stopped its dash attack and froze the
/// game when the crest evolved. To SSMP, both versions of this crest are the Hunter crest, the one
/// Hornet starts with, so other players see Hunter's attacks.
/// </summary>
[HarmonyLib.HarmonyPatch]
internal static class MultiplayerCrestPatch
{
    /// <summary>SSMP's plugin id, which this plugin loads after, if it's there.</summary>
    internal const string PluginId = "ssmp";

    private const string StandIn = "Hunter";

#pragma warning disable HARMONIZE004
    // SSMP is found at runtime, if it's there at all.
    private static MethodBase? TargetMethod() =>
        AppDomain.CurrentDomain.GetAssemblies()
            .FirstOrDefault(assembly => assembly.GetName().Name == "SSMP")
            ?.GetType("SSMP.Internals.CrestTypeExt", throwOnError: false)
            ?.GetMethod("FromInternal", BindingFlags.Public | BindingFlags.Static, null, [typeof(string)], null);

    /// <summary>Only with SSMP installed.</summary>
    private static bool Prepare() => TargetMethod() != null;

    /// <param name="__0">The crest's internal name.</param>
    private static void Prefix(ref string __0)
    {
        if (__0 is DrifterCrestPlugin.CrestName or DrifterCrestPlugin.EvolvedName)
            __0 = StandIn;
    }
#pragma warning restore HARMONIZE004
}
