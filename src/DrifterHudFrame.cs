using System;
using System.Linq;
using Needleforge.Data;
using UnityEngine;
using Object = UnityEngine.Object;

namespace DrifterCrest;

/// <summary>
/// The silver around the silk orb in the top left of the screen: wind curling round it and
/// streaming off to the right, plainer for the plain crest. Drawn by tools/generate_crest_art.py.
/// </summary>
internal static class DrifterHudFrame
{
    /// <summary>The frame of the Hunter crest, which every HUD has.</summary>
    private const string VanillaAnim = "HUD Frame Idle";

    // The image has the animation's frames below each other.
    private const int FrameCount = 6;
    private const float PixelsPerUnit = 96f;

    /// <summary>The middle of the disc in each frame of the image, from its top left corner.</summary>
    private static readonly Vector2 Disc = new(192f, 134.5f);

    /// <summary>Where the game has the middle of the disc.</summary>
    private static readonly Vector2 Position = new(-0.84f, 0.18f);

    /// <param name="suffix">Of the images' names, Assets/hud_frame{suffix}.png and hud_profile{suffix}.png.</param>
    internal static void Setup(CrestData crest, string suffix)
    {
        // Shown in the corner of save files.
        Sprite icon = Art.LoadSprite("hud_profile" + suffix, 100);
        crest.HudFrame.ProfileIcon = icon;
        crest.HudFrame.SteelProfileIcon = icon;

        crest.HudFrame.OnRootCreated += () =>
        {
            // After the first time, Needleforge adds the animations by itself.
            if (crest.HudFrame.Idle != null)
                return;
            try
            {
                Create(crest.HudFrame, "HUD Frame " + crest.name, "hud_frame" + suffix);
            }
            catch (Exception e)
            {
                DrifterCrestPlugin.Log.LogError($"Couldn't create the {crest.name} HUD frame: {e}");
            }
        };
    }

    /// <param name="prefix">Of the animations' names, which have to be different for each crest.</param>
    private static void Create(HudFrameData hud, string prefix, string image)
    {
        tk2dSpriteAnimation library =
            hud.Root!.GetComponentInParent<BindOrbHudFrame>(includeInactive: true).animator.Library;
        tk2dSpriteAnimationFrame vanilla = library.GetClipByName(VanillaAnim).frames[0];
        tk2dSpriteCollectionData sprites =
            CreateSprites(vanilla.spriteCollection.spriteDefinitions[vanilla.spriteId].material, prefix, image);

        tk2dSpriteAnimationClip appearFromNone = CreateClip(sprites, prefix + " Appear", 0, 1, 2, 3, 4, 5);
        tk2dSpriteAnimationClip appear = CreateClip(sprites, prefix, 2, 3, 4, 5);
        tk2dSpriteAnimationClip idle = CreateClip(sprites, prefix + " Idle", 5);
        tk2dSpriteAnimationClip disappear = CreateClip(sprites, prefix + " End", 4, 3, 2);

        // Needleforge only does this for HUDs that have finished waking up, which this one hasn't.
        library.clips = [.. library.clips, appearFromNone, appear, idle, disappear];
        library.isValid = false;
        library.ValidateLookup();

        hud.AppearFromNone = appearFromNone;
        hud.Appear = appear;
        hud.Disappear = disappear;
        hud.Idle = idle;
    }

    private static tk2dSpriteAnimationClip CreateClip(
        tk2dSpriteCollectionData sprites, string name, params int[] frames) => new()
    {
        name = name,
        fps = 15f,
        wrapMode = tk2dSpriteAnimationClip.WrapMode.Once,
        frames =
        [
            .. frames.Select(frame => new tk2dSpriteAnimationFrame { spriteCollection = sprites, spriteId = frame }),
        ],
    };

    /// <param name="vanilla">For the shader, which can also tint it blue for lifeblood.</param>
    private static tk2dSpriteCollectionData CreateSprites(Material vanilla, string prefix, string image)
    {
        Texture2D texture = Art.LoadTexture(image);
        Material material = new(vanilla) { name = prefix, mainTexture = texture };

        GameObject go = new(prefix + " Cln");
        Object.DontDestroyOnLoad(go);
        tk2dSpriteCollectionData sprites = go.AddComponent<tk2dSpriteCollectionData>();
        sprites.spriteCollectionName = go.name;
        sprites.version = 3;
        sprites.material = material;
        sprites.materials = [material];
        sprites.textures = [texture];
        sprites.materialIdsValid = true;
        sprites.spriteDefinitions = [.. Enumerable.Range(0, FrameCount).Select(Define)];
        return sprites;

        tk2dSpriteDefinition Define(int frame)
        {
            float width = texture.width / PixelsPerUnit;
            float height = (float)texture.height / FrameCount / PixelsPerUnit;
            float left = Position.x - Disc.x / PixelsPerUnit;
            float top = Position.y + Disc.y / PixelsPerUnit;
            float uvTop = 1f - (float)frame / FrameCount;
            float uvBottom = 1f - (float)(frame + 1) / FrameCount;
            Vector3[] bounds = [new(left + width / 2f, top - height / 2f), new(width, height)];
            return new tk2dSpriteDefinition
            {
                name = $"{prefix} {frame}",
                material = material,
                materialId = 0,
                texelSize = Vector2.one / PixelsPerUnit,
                positions =
                [
                    new(left, top - height), new(left + width, top - height),
                    new(left, top), new(left + width, top),
                ],
                uvs = [new(0f, uvBottom), new(1f, uvBottom), new(0f, uvTop), new(1f, uvTop)],
                indices = [0, 3, 1, 2, 3, 0],
                normals = [],
                tangents = [],
                boundsData = bounds,
                untrimmedBoundsData = [.. bounds],
                colliderType = tk2dSpriteDefinition.ColliderType.Unset,
            };
        }
    }
}
