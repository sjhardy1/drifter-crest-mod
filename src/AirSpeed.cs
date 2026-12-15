using HarmonyLib;

namespace DrifterCrest;

/// <summary>The crest's passive: Hornet moves faster while she's in the air.</summary>
[HarmonyPatch(typeof(HeroController), nameof(HeroController.Move))]
internal static class AirSpeedPatch
{
    private static void Postfix(HeroController __instance, float moveDirection, bool useInput)
    {
        HeroController hc = __instance;
        // The same cases where Move sets the speed from the input.
        if (!useInput || hc.cState.wallSliding || hc.cState.onGround || !DrifterCrestPlugin.Crest.IsEquipped)
            return;
        float extra = Settings.AirSpeed.Value - 1f;
        if (extra <= 0f)
            return;
        hc.rb2d.linearVelocity += new UnityEngine.Vector2(moveDirection * hc.GetRunSpeed() * extra, 0f);
    }
}
