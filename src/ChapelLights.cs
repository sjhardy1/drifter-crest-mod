using System.Linq;
using System.Reflection;
using HarmonyLib;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace DrifterCrest;

/// <summary>
/// The altar's room is lit like the Chapel of the Forgemaster: dark, but for round Hornet and the
/// candles. Once the crest has been taken the candles go out for good and it's darker still.
/// </summary>
internal static class ChapelLights
{
    // The Chapel of the Forgemaster's lighting, in place of the Far Fields' that Shakra's room has.
    private static readonly Color Ambient = new(0.713f, 0.713f, 0.713f);
    private const float Intensity = 0.84f;
    private const float Saturation = 0.78f;
    private static readonly Color HeroLight = new(0.824f, 0.79f, 0.769f, 0.559f);

    private static readonly Keyframe[] RedCurve =
        [new(0.0009f, -0.0061f, 0.5535f, 0.5535f), new(0.1611f, 0.1142f, 0.9948f, 0.9948f),
         new(0.722f, 0.8088f, 0.9317f, 0.9317f), new(1f, 0.9939f, 0.6657f, 0.6657f)];

    private static readonly Keyframe[] GreenCurve = [new(0f, 0f, 1f, 1f), new(1f, 1f, 1f, 1f)];

    private static readonly Keyframe[] BlueCurve =
        [new(0.0028f, -0.0061f, 2.9619f, 2.9619f), new(0.2156f, 0.2202f, 1.0359f, 1.0359f),
         new(0.7553f, 0.7644f, 0.9039f, 0.9039f), new(1f, 0.9939f, 0.5557f, 0.5557f)];

    /// <summary>The room's light once the candles are out.</summary>
    private const float DarkIntensity = 0.6f;

    /// <summary>How much of its brightness the scenery keeps once the candles are out.</summary>
    private const float Dimmed = 0.42f;

    // Shakra's room shows through the darkness round Hornet in two big patches: all the middle of
    // it, and the light that comes down from above it.
    private const string RoomCutout = "Vignette Cutout (2)";
    private const string BeamCutout = "Vignette Cutout (1)";

    /// <summary>
    /// The candles' light, in place of the patch over the middle of the room: a soft oval round
    /// the bier, from the floor under it. Its sprite is 3.75 across, unscaled.
    /// </summary>
    private static readonly Vector3 CandleLightScale = new(4.6f, 2.4f, 1f);

    private const float CandleLightHeight = 1.4f;

    /// <summary>Sprites that give off light, which go out with the candles.</summary>
    private static readonly string[] Lights =
        ["light_effect_v02", "candle_flame0000", "break_candle_glow", "white_light"];

    private static readonly FieldInfo OverridesColours =
        AccessTools.Field(typeof(CustomSceneManager), "overrideColorSettings");

    /// <summary>Before the room has started.</summary>
    internal static void Darken(Scene scene, Vector2 altarFloor)
    {
        if (Manager(scene) is { } manager)
        {
            // Otherwise the Far Fields' colours replace these when it starts.
            OverridesColours.SetValue(manager, true);
            manager.defaultColor = Ambient;
            manager.defaultIntensity = Intensity;
            manager.saturation = Saturation;
            manager.heroLightColor = HeroLight;
            manager.redChannel = new AnimationCurve(RedCurve);
            manager.greenChannel = new AnimationCurve(GreenCurve);
            manager.blueChannel = new AnimationCurve(BlueCurve);
        }

        // It would brighten the room again round the light from above.
        foreach (SceneAppearanceRegion region in Chapel.InScene<SceneAppearanceRegion>(scene))
            Object.DestroyImmediate(region);

        foreach (SpriteRenderer cutout in Chapel.InScene<SpriteRenderer>(scene))
        {
            if (cutout.name == BeamCutout)
            {
                Object.DestroyImmediate(cutout.gameObject);
            }
            else if (cutout.name == RoomCutout)
            {
                cutout.transform.position = new Vector3(altarFloor.x, altarFloor.y + CandleLightHeight,
                    cutout.transform.position.z);
                cutout.transform.localScale = CandleLightScale;
            }
        }
    }

    /// <summary>Once the crest has been taken.</summary>
    internal static void PutOut(Scene scene)
    {
        if (Manager(scene) is { } manager)
        {
            manager.defaultIntensity = DarkIntensity;
            manager.UpdateScene();
        }

        foreach (SpriteRenderer renderer in Chapel.InScene<SpriteRenderer>(scene).ToList())
        {
            if (renderer.name == RoomCutout)
            {
                Object.Destroy(renderer.gameObject);
                continue;
            }

            // The other layers have the patches that show through the darkness round Hornet.
            if (!renderer.sprite || renderer.gameObject.layer != 0)
                continue;

            if (Lights.Contains(renderer.sprite.name))
            {
                renderer.enabled = false;
            }
            else
            {
                Color colour = renderer.color * Dimmed;
                colour.a = renderer.color.a;
                renderer.color = colour;
            }
        }

        if (ChapelShrine.Figure is { } figure)
        {
            Color colour = ChapelShrine.FigureTint * Dimmed;
            colour.a = 1f;
            figure.color = colour;
        }
    }

    private static CustomSceneManager? Manager(Scene scene) =>
        Chapel.InScene<CustomSceneManager>(scene).FirstOrDefault() is { } manager && manager ? manager : null;
}
