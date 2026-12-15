using System.Collections.Generic;
using UnityEngine;

namespace DrifterCrest;

/// <summary>
/// Short-lived effects made of the game's own wind pictures, the ones Hornet's umbrella uses:
/// a flat ring of air and a puff. Each one grows and fades on its own, in the world.
/// </summary>
internal static class WindSprites
{
    internal enum Kind { Ring, Puff }

    private static readonly Dictionary<Kind, Sprite> _sprites = [];
    private static readonly List<WindSprite> _pool = [];
    private static Sprite? _fallback;
    private static int _layer, _order;

    /// <summary>Takes the pictures from Hornet. Runs every time a save is loaded.</summary>
    internal static void Find(HeroController hc)
    {
        Take(hc, Kind.Ring, "Effects/umbrella_inflate_effect/umbrella_float_fx_ring0001");
        Take(hc, Kind.Puff, "Effects/umbrella_inflate_effect/umbrella_float_fx_burst0002");
        // In front of Hornet, but behind what's in front of her. See WindLayer.
        WindLayer.Find(hc);
        _layer = WindLayer.Layer;
        _order = WindLayer.Order;
    }

    /// <summary>
    /// Plays one effect centred on <paramref name="position"/>.
    /// </summary>
    /// <param name="width">How wide it starts, in units. It grows to <paramref name="grow"/> times that.</param>
    /// <summary>The picture of one kind, if Hornet had it.</summary>
    internal static Sprite? Picture(Kind kind) => _sprites.TryGetValue(kind, out Sprite found) ? found : null;

    internal static int Layer => _layer;

    internal static int Order => _order;

    internal static void Play(Kind kind, Vector2 position, float angle, float width, float grow, float duration, float alpha = 1f, Vector2 drift = default)
    {
        WindSprite fx = Get();
        fx.Show(_sprites.TryGetValue(kind, out Sprite found) ? found : Fallback, _layer, _order, position, angle, width, grow, duration, alpha, drift);
    }

    private static void Take(HeroController hc, Kind kind, string path)
    {
        Transform child = hc.transform.Find(path);
        if (child && child.TryGetComponent(out SpriteRenderer renderer) && renderer.sprite)
            _sprites[kind] = renderer.sprite;
        else
            DrifterCrestPlugin.Log.LogWarning($"Couldn't find Hornet's {path}; using a plain streak instead.");
    }

    private static Sprite Fallback
    {
        get
        {
            if (!_fallback)
            {
                Texture2D tex = Art.LoadTexture("wind_streak");
                _fallback = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 64);
            }
            return _fallback!;
        }
    }

    private static WindSprite Get()
    {
        foreach (WindSprite fx in _pool)
            if (fx && !fx.gameObject.activeSelf)
                return fx;

        _pool.RemoveAll(fx => !fx);
        GameObject go = new("Drifter Wind Sprite");
        Object.DontDestroyOnLoad(go);
        WindSprite created = go.AddComponent<WindSprite>();
        _pool.Add(created);
        return created;
    }
}

/// <summary>One effect of <see cref="WindSprites"/>: grows, drifts and fades, then hides itself.</summary>
internal sealed class WindSprite : MonoBehaviour
{
    private SpriteRenderer _renderer = null!;
    private Transform _picture = null!;
    private float _timer, _duration, _alpha, _grow;
    private Vector3 _startScale;
    private Vector2 _drift;

    private void Awake()
    {
        GameObject picture = new("Picture");
        picture.transform.SetParent(transform, worldPositionStays: false);
        _picture = picture.transform;
        _renderer = picture.AddComponent<SpriteRenderer>();
    }

    /// <remarks>Uses the default sprite material, not the game's, so that fading it always works.</remarks>
    internal void Show(Sprite sprite, int layer, int order, Vector2 position, float angle,
        float width, float grow, float duration, float alpha, Vector2 drift)
    {
        _renderer.sprite = sprite;
        _renderer.sortingLayerID = layer;
        _renderer.sortingOrder = order;

        // Centred on its picture, whatever the sprite's own pivot is.
        _picture.localPosition = -sprite.bounds.center;
        float scale = width / Mathf.Max(sprite.bounds.size.x, 0.01f);
        _startScale = new Vector3(scale, scale, 1f);

        transform.SetPositionAndRotation(new Vector3(position.x, position.y, WindLayer.Z - 0.01f), Quaternion.Euler(0f, 0f, angle));
        transform.localScale = _startScale;
        _timer = 0f;
        _duration = Mathf.Max(duration, 0.01f);
        _alpha = alpha;
        _grow = grow;
        _drift = drift;
        SetAlpha(0f);
        gameObject.SetActive(true);
    }

    private void Update()
    {
        _timer += Time.deltaTime;
        float t = _timer / _duration;
        if (t >= 1f)
        {
            gameObject.SetActive(false);
            return;
        }
        float eased = 1f - (1f - t) * (1f - t);
        transform.localScale = _startScale * Mathf.Lerp(1f, _grow, eased);
        transform.position += (Vector3)(_drift * Time.deltaTime);
        // In quickly, then out slowly.
        SetAlpha(_alpha * (t < 0.15f ? t / 0.15f : 1f - (t - 0.15f) / 0.85f));
    }

    private void SetAlpha(float a)
    {
        Color c = _renderer.color;
        c.a = a;
        _renderer.color = c;
    }
}
