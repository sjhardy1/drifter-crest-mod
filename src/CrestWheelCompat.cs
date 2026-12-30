using System;
using System.Linq;
using System.Reflection;

namespace DrifterCrest;

/// <summary>
/// The Crest Wheel mod only shows the crests on its own list, and won't open at all while Hornet
/// wears any other. From version 1.1.4 it lets other mods add a crest to that list, so this adds
/// the Drifter crest. Older versions can't take it: with them, the wheel opens only while Hornet
/// wears one of the game's crests, and this crest isn't on it.
/// </summary>
internal static class CrestWheelCompat
{
    /// <summary>Crest Wheel's plugin id, which this plugin loads after, if it's there.</summary>
    internal const string PluginId = "moriko.silksong.crestwheel";

    /// <summary>The wheel's main class, if Crest Wheel is installed.</summary>
    internal static Type? WheelType =>
        AppDomain.CurrentDomain.GetAssemblies()
            .FirstOrDefault(assembly => assembly.GetName().Name == "CrestWheel")
            ?.GetType("CrestWheel.CrestWheelPlugin", throwOnError: false);

    internal static void Register()
    {
        Type? wheel = WheelType;
        if (wheel == null)
            return;

        MethodInfo? register = wheel.GetMethod(
            "RegisterCrest", BindingFlags.Public | BindingFlags.Static, null, [typeof(string)], null);
        if (register == null)
        {
            DrifterCrestPlugin.Log.LogInfo(
                "This version of Crest Wheel can't show other mods' crests. Version 1.1.4 or later can.");
            return;
        }

        // Only the plain crest gets a place on the wheel: the evolved one shares it (see below).
        Guarded.Run(() => register.Invoke(null, [DrifterCrestPlugin.CrestName]),
            "adding the crest to Crest Wheel");
    }
}

/// <summary>
/// The wheel finds a crest's place by its name, and the evolved crest has a name of its own.
/// Without this it would have no place, so the wheel wouldn't open while Hornet wears it. This
/// gives it the plain crest's place, the way Crest Wheel does for the game's own Seafarer crest.
/// The wheel then shows whichever of the two Hornet can wear.
/// </summary>
[HarmonyLib.HarmonyPatch]
internal static class CrestWheelSlotPatch
{
#pragma warning disable HARMONIZE004
    // Crest Wheel is found at runtime, if it's there at all.
    private static MethodBase? TargetMethod() =>
        CrestWheelCompat.WheelType?.GetMethod(
            "GetFixedCrestSlotIndex", BindingFlags.NonPublic | BindingFlags.Static, null, [typeof(string)], null);

    /// <summary>Only with Crest Wheel installed.</summary>
    private static bool Prepare() => TargetMethod() != null;

    /// <param name="__0">The crest's internal name.</param>
    private static void Prefix(ref string __0)
    {
        if (__0 == DrifterCrestPlugin.EvolvedName)
            __0 = DrifterCrestPlugin.CrestName;
    }
#pragma warning restore HARMONIZE004
}
