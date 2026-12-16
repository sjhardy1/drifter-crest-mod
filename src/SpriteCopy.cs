using System;
using UnityEngine;

namespace DrifterCrest;

/// <summary>Makes new sprites out of the game's own.</summary>
internal static class SpriteCopy
{
    /// <summary>A sprite's pixels, from its bottom left, a row at a time.</summary>
    /// <returns>Null if they can't be copied.</returns>
    internal static Color32[]? Pixels(Sprite sprite)
    {
        Rect source;
        try
        {
            source = sprite.textureRect;
        }
        catch (Exception e)
        {
            DrifterCrestPlugin.Log.LogWarning($"Couldn't copy {sprite.name}: {e.Message}");
            return null;
        }

        // Its texture can't be read from directly, so it's drawn to one that can.
        Texture texture = sprite.texture;
        int sourceWidth = Mathf.RoundToInt(source.width), sourceHeight = Mathf.RoundToInt(source.height);
        RenderTexture drawn = RenderTexture.GetTemporary(sourceWidth, sourceHeight, 0, RenderTextureFormat.ARGB32);
        Graphics.Blit(texture, drawn,
            new Vector2(source.width / texture.width, source.height / texture.height),
            new Vector2(source.x / texture.width, source.y / texture.height));

        // Sprites can be cut down to what isn't see-through, which is put back where it was.
        int width = Mathf.RoundToInt(sprite.rect.width), height = Mathf.RoundToInt(sprite.rect.height);
        Texture2D whole = new(width, height, TextureFormat.RGBA32, mipChain: false);
        whole.SetPixels32(new Color32[width * height]);
        RenderTexture previous = RenderTexture.active;
        RenderTexture.active = drawn;
        whole.ReadPixels(new Rect(0, 0, sourceWidth, sourceHeight),
            Mathf.RoundToInt(sprite.textureRectOffset.x), Mathf.RoundToInt(sprite.textureRectOffset.y));
        RenderTexture.active = previous;
        RenderTexture.ReleaseTemporary(drawn);

        Color32[] pixels = whole.GetPixels32();
        UnityEngine.Object.Destroy(whole);
        return pixels;
    }

    /// <summary>A sprite the same size as another, with the same pivot, made of other pixels.</summary>
    internal static Sprite Like(Sprite sprite, Color32[] pixels, string name)
    {
        int width = Mathf.RoundToInt(sprite.rect.width), height = Mathf.RoundToInt(sprite.rect.height);
        Texture2D texture = new(width, height, TextureFormat.RGBA32, mipChain: false)
        {
            name = name,
            wrapMode = TextureWrapMode.Clamp,
            filterMode = sprite.texture.filterMode,
        };
        texture.SetPixels32(pixels);
        texture.Apply(updateMipmaps: false, makeNoLongerReadable: true);
        Sprite made = Sprite.Create(texture, new Rect(0, 0, width, height),
            new Vector2(sprite.pivot.x / width, sprite.pivot.y / height), sprite.pixelsPerUnit);
        made.name = name;
        return made;
    }
}
