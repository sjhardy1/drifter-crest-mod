using System.Collections;
using System.Linq;
using UnityEngine;
using Camera = GlobalSettings.Camera;

namespace DrifterCrest;

/// <summary>
/// The chapel's doorway: the round stone in the middle of the relief round it is cut out, which
/// leaves a dark passage. Once the crest has been taken, the round stone slides back down into it
/// for good, behind the rest of the relief and in front of the passage, so that once shut the
/// relief looks whole again.
/// </summary>
internal sealed class ChapelGate : MonoBehaviour
{
    // Where the round stone is in the relief's sprite, in pixels from its bottom left.
    private static readonly Vector2 DoorCentre = new(206.3f, 195.4f);
    private static readonly Vector2 DoorRadii = new(112.1f, 100.6f);

    // Further back than the relief, which is at 1. The door is in front of the passage.
    private const float DoorDepth = 1.02f;
    private const float PassageDepth = 1.04f;

    private const string PassageColour = "#050304FF";

    /// <summary>How far above where it's shut it is while open: out of the doorway.</summary>
    private const float OpenHeight = 4f;

    /// <summary>After Hornet has finished walking out.</summary>
    private const float Pause = 0.35f;
    private const float CloseTime = 0.7f;

    // The first of these that the game has loaded is played.
    private static readonly string[] MoveSounds = ["bone_trapdoor_move_open", "misc_rumble_impact", "rumble_a"];
    private static readonly string[] SlamSounds =
        ["bone trapdoor_slam_loud", "bone_boulder_ground_impact", "stalactite_impact", "explode_wall_initial_hit"];

    private Transform? _door;
    private float _shutY;
    private SpriteRenderer[] _lights = [];

    // Made once, since the sprite they're cut from stays loaded.
    private static Sprite? _cutFrom, _holed, _round;

    /// <summary>Cuts the doorway out of the relief, with the door in it if it's shut.</summary>
    /// <param name="stone">The relief. It mustn't be rotated.</param>
    /// <param name="lights">The light that comes out of the doorway while it's open.</param>
    /// <returns>Null if the relief couldn't be cut, which leaves it whole.</returns>
    internal static ChapelGate? Make(SpriteRenderer stone, SpriteRenderer[] lights, bool isShut)
    {
        if (!Cut(stone.sprite))
            return null;

        Transform frame = stone.transform;
        stone.sprite = _holed;
        SpriteRenderer passage = AddPart(stone, "Chapel Passage", PassageDepth);
        if (ColorUtility.TryParseHtmlString(PassageColour, out Color dark))
            passage.color = dark;

        ChapelGate gate = frame.parent.gameObject.AddComponent<ChapelGate>();
        gate._lights = lights;
        if (isShut)
        {
            SpriteRenderer door = AddPart(stone, "Chapel Door", DoorDepth);
            door.maskInteraction = SpriteMaskInteraction.VisibleInsideMask;
            gate._door = door.transform;
            gate._shutY = door.transform.localPosition.y;

            // It's only seen through the doorway, while it slides down from inside the wall.
            GameObject mask = new("Chapel Doorway Mask");
            mask.transform.SetParent(frame.parent, worldPositionStays: false);
            mask.transform.localPosition = door.transform.localPosition;
            mask.transform.localScale = frame.localScale;
            mask.AddComponent<SpriteMask>().sprite = _round;
            gate.SetClosed(1f);
        }
        return gate;
    }

    /// <summary>Splits the relief into the round stone and the rest of it.</summary>
    private static bool Cut(Sprite stone)
    {
        if (_cutFrom == stone && _holed && _round)
            return true;
        _cutFrom = stone;
        _holed = _round = null;
        if (SpriteCopy.Pixels(stone) is not { } pixels)
            return false;

        int width = Mathf.RoundToInt(stone.rect.width), height = Mathf.RoundToInt(stone.rect.height);
        Color32[] holed = new Color32[pixels.Length], round = new Color32[pixels.Length];
        float edge = (DoorRadii.x + DoorRadii.y) / 2f;
        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                // How much of the pixel is in the round stone, smoothed over a pixel at its edge.
                float across = (x + 0.5f - DoorCentre.x) / DoorRadii.x, up = (y + 0.5f - DoorCentre.y) / DoorRadii.y;
                float inside = Mathf.Clamp01(0.5f + (1f - Mathf.Sqrt(across * across + up * up)) * edge);
                int i = y * width + x;
                Color32 pixel = pixels[i];
                round[i] = new Color32(pixel.r, pixel.g, pixel.b, (byte)Mathf.RoundToInt(pixel.a * inside));
                holed[i] = new Color32(pixel.r, pixel.g, pixel.b, (byte)Mathf.RoundToInt(pixel.a * (1f - inside)));
            }
        }
        _holed = SpriteCopy.Like(stone, holed, stone.name + " (doorway)");
        _round = SpriteCopy.Like(stone, round, stone.name + " (door)");
        return true;
    }

    /// <summary>The round stone's shape, where it is in the relief.</summary>
    private static SpriteRenderer AddPart(SpriteRenderer stone, string name, float depth)
    {
        Transform frame = stone.transform;
        GameObject part = new(name);
        part.transform.SetParent(frame.parent, worldPositionStays: false);
        part.transform.localPosition = new Vector3(frame.localPosition.x, frame.localPosition.y, depth);
        part.transform.localScale = frame.localScale;
        SpriteRenderer renderer = part.AddComponent<SpriteRenderer>();
        renderer.sprite = _round;
        renderer.sharedMaterial = stone.sharedMaterial;
        renderer.color = stone.color;
        return renderer;
    }

    /// <summary>For when Hornet is about to walk out of it.</summary>
    internal void CloseBehindHero()
    {
        SetClosed(0f);
        StartCoroutine(Close());
    }

    private IEnumerator Close()
    {
        bool entered = false;
        GameManager gm = GameManager.instance;
        gm.OnFinishedEnteringScene += OnEntered;
        yield return new WaitUntil(() => entered);
        gm.OnFinishedEnteringScene -= OnEntered;
        yield return new WaitForSeconds(Pause);

        Play(MoveSounds);
        for (float time = 0f; time < CloseTime; time += Time.deltaTime)
        {
            float progress = time / CloseTime;
            SetClosed(progress * progress);
            yield return null;
        }
        SetClosed(1f);
        if (!Play(SlamSounds))
            WindSounds.Play(Settings.GaleImpactSound, 1.2f, pitch: 0.7f);
        Camera.MainCameraShakeManager.DoShake(Camera.AverageShake, this);

        void OnEntered() => entered = true;
    }

    private void SetClosed(float amount)
    {
        if (_door)
        {
            Vector3 position = _door!.localPosition;
            _door.localPosition = new Vector3(position.x, _shutY + (1f - amount) * OpenHeight, position.z);
        }
        foreach (SpriteRenderer glow in _lights)
            glow.enabled = amount < 1f;
    }

    /// <summary>Plays the first of some sounds that something else in the game has loaded.</summary>
    /// <returns>Whether one was.</returns>
    private bool Play(string[] clipNames)
    {
        AudioClip[] loaded = Resources.FindObjectsOfTypeAll<AudioClip>();
        foreach (string name in clipNames)
        {
            AudioClip? clip = loaded.FirstOrDefault(clip => clip.name == name);
            if (!clip)
                continue;
            AudioEvent sound = AudioEvent.Default;
            sound.Clip = clip;
            sound.SpawnAndPlayOneShot(transform.position);
            return true;
        }
        return false;
    }
}
