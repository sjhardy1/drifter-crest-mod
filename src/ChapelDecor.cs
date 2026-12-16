using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DrifterCrest;

/// <summary>
/// The scenery added to the Chapel of the Drifter and around its door. It's all made from
/// sprites that the room has somewhere already, or that the Chapel of the Reaper has: those are
/// taken along with its altar (see <see cref="Borrow"/>).
/// </summary>
internal static class ChapelDecor
{
    /// <param name="sprite">The name of a sprite, or "solid" for a 1x1 square.</param>
    /// <param name="z">Hornet is at 0. Higher is further back.</param>
    internal readonly struct Piece(
        string sprite, float x, float y, float z, float scaleX, float scaleY, float angle, string colour,
        Flicker.Kind flicker = Flicker.Kind.None)
    {
        internal readonly string Sprite = sprite;
        internal readonly Vector3 Position = new(x, y, z);
        internal readonly Vector3 Scale = new(scaleX, scaleY, 1f);
        internal readonly float Angle = angle;
        internal readonly string Colour = colour;
        internal readonly Flicker.Kind Flicker = flicker;
    }

    private const string Solid = "solid";

    /// <summary>Sprites of the Chapel of the Reaper's, with what they're drawn with.</summary>
    private static readonly Dictionary<string, (Sprite Sprite, Material Material)> Borrowed = [];

    /// <summary>The ones that <see cref="Room"/> uses.</summary>
    private static readonly HashSet<string> BorrowedNames =
    [
        "chapel_0003_1", "chapel_0008_1", "chapel_0013_1", "break_candles_0002_Layer-3",
        "break_candles_0008_Layer-1", "candle_flame0000", "break_candle_glow",
    ];

    /// <summary>
    /// The way into the chapel: an old stone relief, whose round stone in the middle
    /// <see cref="ChapelGate"/> cuts out for a passage. (0, 0) is the floor under the doorway.
    /// </summary>
    internal static readonly Piece Entrance =
        new("wilds_extra_green__0012_pilgrim_relief_round", 0.25f, 2.7f, 1.0f, 0.75f, 0.75f, 0f, "#FFFFFFFF");

    /// <summary>
    /// Pale light coming out of the passage, and onto the floor under it. Only there while the
    /// door is open.
    /// </summary>
    internal static readonly Piece[] EntranceLight =
    [
        new("light_effect_v02", 0.39f, 2.17f, 0.87f, 0.8f, 0.8f, 0f, "#B4E6FF90"),
        new("door_glow_belltown_ground", 0.39f, 0.15f, 0.85f, 0.7f, 0.8f, 0f, "#D2F0FFC0"),
    ];

    /// <summary>
    /// The altar's room, made like a funeral: the body lies on a stone bier on a cloth, under a
    /// pointed arch, with candles all round it. (0, 0) is the floor under the middle of the altar.
    /// </summary>
    internal static Piece[] Room => _room ??= BuildRoom();

    private static Piece[]? _room;

    /// <param name="height">The sprite's height, without scaling.</param>
    /// <param name="bottom">
    /// How far below its middle it stands on the floor, without scaling: where the wax ends, since
    /// some of these sprites have empty space under it.
    /// </param>
    /// <param name="wicks">Where its flames go: 0 to 1 across and up the sprite.</param>
    private readonly struct CandleSprite(string name, float width, float height, float bottom, params Vector2[] wicks)
    {
        internal readonly string Name = name;
        internal readonly float Width = width;
        internal readonly float Height = height;
        internal readonly float Bottom = bottom;
        internal readonly Vector2[] Wicks = wicks;
    }

    private static readonly CandleSprite ThreeCandles =
        new("chapel_0008_1", 2.766f, 2.375f, -1.1875f, new(0.29f, 0.67f), new(0.5f, 0.99f), new(0.76f, 0.83f));

    private static readonly CandleSprite StepCandles =
        new("chapel_0003_1", 2.766f, 2.266f, -0.648f, new(0.23f, 0.99f), new(0.49f, 0.72f), new(0.69f, 0.63f));

    private static readonly CandleSprite TallCandle =
        new("break_candles_0002_Layer-3", 0.797f, 3.766f, -1.616f, new Vector2(0.49f, 0.908f));

    private static readonly CandleSprite ThinCandle =
        new("break_candles_0008_Layer-1", 0.562f, 3.25f, -1.625f, new Vector2(0.44f, 0.99f));

    private static Piece[] BuildRoom()
    {
        List<Piece> room =
        [
            // Pale light behind the altar, and the arch it stands under.
            new("light_effect_v02", 0f, 4.4f, 2.6f, 1.4f, 1.6f, 0f, "#B4E6FF40"),
            new("chapel_0013_1", 0f, 3.45f, 2.2f, 1.05f, 1.05f, 0f, "#FFFFFFFF"),
            // The bier, with the cloth on it. The body lies in the cloth, 0.84 above the floor.
            new("Hornet_Core__0106_bell_tunnel_01_small_stone_type", 0f, 0.27f, 0.25f, 0.72f, 0.5f, 0f, "#FFFFFFFF"),
            new("Hornet_Core__0106_bell_tunnel_01_small_stone_type_larger", 0f, 0.52f, 0.2f, 0.72f, 0.4f, 0f, "#FFFFFFFF"),
            new("tent_rug", 0f, 0.95f, 0.1f, 0.5f, 0.5f, 0f, "#FFFFFFFF"),
            // The candles' warmth on the floor round the bier.
            new("light_effect_v02", 0f, 1.4f, 0.95f, 2.6f, 1.0f, 0f, "#FFB45A28"),
        ];
        foreach (int side in (int[])[-1, 1])
        {
            AddCandle(room, TallCandle, side * 2.55f, 0f, 0.6f, 0.72f, 0.3f, side);
            AddCandle(room, ThreeCandles, side * 3.7f, 0f, 0.5f, 0.85f, 0.22f, side);
            AddCandle(room, ThinCandle, side * 5.2f, 0f, 1.4f, 0.8f, 0.28f, side);
            AddCandle(room, StepCandles, side * 6.7f, 0f, 1.0f, 0.75f, 0.2f, side);
        }
        return [.. room];
    }

    /// <param name="side">-1 on the left, 1 on the right, where it's mirrored.</param>
    private static void AddCandle(
        List<Piece> room, CandleSprite candle, float x, float floor, float z, float scale, float flame, int side)
    {
        float scaleX = side > 0 ? -scale : scale;
        float y = floor - candle.Bottom * scale;
        room.Add(new Piece(candle.Name, x, y, z, scaleX, scale, 0f, "#FFFFFFFF"));
        foreach (Vector2 wick in candle.Wicks)
        {
            float wickX = x + (wick.x - 0.5f) * candle.Width * scaleX;
            float wickY = y + (wick.y - 0.5f) * candle.Height * scale;
            room.Add(new Piece("candle_flame0000", wickX, wickY + 0.72f * flame, z - 0.01f, flame, flame, 0f,
                "#FFFFFFFF", Flicker.Kind.Flame));
            float glow = 0.9f * flame + 0.1f;
            room.Add(new Piece("break_candle_glow", wickX, wickY + 0.4f * flame, z - 0.02f, glow, glow, 0f,
                "#FFC88270", Flicker.Kind.Glow));
        }
    }

    /// <summary>Keeps the sprites that <see cref="Room"/> needs from the Chapel of the Reaper, which is about to go.</summary>
    internal static void Borrow(Scene donor)
    {
        Borrowed.Clear();
        foreach (SpriteRenderer renderer in Chapel.InScene<SpriteRenderer>(donor))
        {
            if (renderer.sprite && BorrowedNames.Contains(renderer.sprite.name) && renderer.sortingLayerID == 0)
                Borrowed.TryAdd(renderer.sprite.name, (renderer.sprite, renderer.sharedMaterial));
        }
    }

    /// <summary>For when the sprites aren't loaded anymore.</summary>
    internal static void ForgetBorrowed() => Borrowed.Clear();

    private static Sprite? _solid;

    /// <summary>Adds scenery to a room, with positions relative to the origin.</summary>
    internal static SpriteRenderer[] Add(Scene scene, Vector2 origin, params Piece[] pieces)
    {
        Dictionary<string, (Sprite Sprite, Material Material)> sources = new(Borrowed);
        foreach (SpriteRenderer renderer in scene.GetRootGameObjects()
                     .SelectMany(root => root.GetComponentsInChildren<SpriteRenderer>(includeInactive: true)))
        {
            // Lights are also used to cut holes in the darkness around Hornet, with another layer.
            if (renderer.sprite && renderer.sortingLayerID == 0)
                sources.TryAdd(renderer.sprite.name, (renderer.sprite, renderer.sharedMaterial));
        }

        GameObject parent = new("Chapel of the Drifter Decor");
        SceneManager.MoveGameObjectToScene(parent, scene);
        parent.transform.position = origin;
        List<SpriteRenderer> added = [];
        foreach (Piece piece in pieces)
        {
            bool isSolid = piece.Sprite == Solid;
            string name = isSolid ? "black_fader_moon" : piece.Sprite;
            if (!sources.TryGetValue(name, out (Sprite Sprite, Material Material) source))
            {
                DrifterCrestPlugin.Log.LogWarning($"{scene.name} doesn't have the sprite {piece.Sprite}.");
                continue;
            }

            GameObject decor = new(piece.Sprite);
            decor.transform.SetParent(parent.transform, worldPositionStays: false);
            decor.transform.SetLocalPositionAndRotation(piece.Position, Quaternion.Euler(0f, 0f, piece.Angle));
            decor.transform.localScale = piece.Scale;
            SpriteRenderer renderer = decor.AddComponent<SpriteRenderer>();
            renderer.sprite = isSolid ? GetSolid() : source.Sprite;
            renderer.sharedMaterial = source.Material;
            if (ColorUtility.TryParseHtmlString(piece.Colour, out Color colour))
                renderer.color = colour;
            if (piece.Flicker != Flicker.Kind.None)
                decor.AddComponent<Flicker>().Init(piece.Flicker);
            added.Add(renderer);
        }
        return [.. added];
    }

    internal static Sprite GetSolid()
    {
        if (!_solid)
        {
            Texture2D white = Texture2D.whiteTexture;
            _solid = Sprite.Create(
                white, new Rect(0, 0, white.width, white.height), new Vector2(0.5f, 0.5f), white.width);
        }
        return _solid!;
    }
}
