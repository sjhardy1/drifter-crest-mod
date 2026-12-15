using System.IO;
using System.Reflection;
using UnityEngine;

namespace DrifterCrest;

/// <summary>Loads the PNGs and WAVs in Assets/, which are embedded in the DLL.</summary>
internal static class Art
{
    /// <param name="mipmaps">
    /// For images drawn at less than about half their size, which would otherwise look jagged.
    /// </param>
    internal static Texture2D LoadTexture(string name, bool mipmaps = false)
    {
        using Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream($"{name}.png")
            ?? throw new FileNotFoundException($"Embedded image {name}.png is missing.");
        using MemoryStream bytes = new();
        stream.CopyTo(bytes);

        Texture2D tex = new(2, 2, TextureFormat.RGBA32, mipmaps)
        {
            name = name,
            wrapMode = TextureWrapMode.Clamp,
        };
        if (mipmaps)
        {
            tex.filterMode = FilterMode.Trilinear;
            tex.mipMapBias = -0.5f; // Without this they're blurrier than the game's own sprites.
            tex.ignoreMipmapLimit = true;
        }
        tex.LoadImage(bytes.ToArray());
        return tex;
    }

    internal static Sprite LoadSprite(string name, float pixelsPerUnit, bool mipmaps = false)
    {
        Texture2D tex = LoadTexture(name, mipmaps);
        Sprite sprite = Sprite.Create(
            tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), pixelsPerUnit);
        sprite.name = name;
        return sprite;
    }

    /// <summary>A sound from a 16-bit PCM WAV, or null if there's no such sound.</summary>
    internal static AudioClip? LoadSound(string name)
    {
        using Stream? stream = Assembly.GetExecutingAssembly().GetManifestResourceStream($"{name}.wav");
        if (stream == null)
            return null;
        using BinaryReader reader = new(stream);
        reader.ReadBytes(12); // "RIFF", size, "WAVE"
        int channels = 1, rate = 44100;
        while (stream.Position < stream.Length)
        {
            string chunk = new(reader.ReadChars(4));
            int size = reader.ReadInt32();
            if (chunk == "fmt ")
            {
                reader.ReadInt16(); // PCM
                channels = reader.ReadInt16();
                rate = reader.ReadInt32();
                reader.ReadBytes(size - 8);
            }
            else if (chunk == "data")
            {
                float[] samples = new float[size / 2];
                for (int i = 0; i < samples.Length; i++)
                    samples[i] = reader.ReadInt16() / 32768f;
                AudioClip clip = AudioClip.Create(name, samples.Length / channels, channels, rate, false);
                clip.SetData(samples, 0);
                return clip;
            }
            else
            {
                reader.ReadBytes(size);
            }
        }
        return null;
    }
}
