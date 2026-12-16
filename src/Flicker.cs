using UnityEngine;

namespace DrifterCrest;

/// <summary>A candle's flame or glow, which wavers a little on its own. See <see cref="ChapelDecor"/>.</summary>
internal sealed class Flicker : MonoBehaviour
{
    internal enum Kind { None, Flame, Glow }

    private Kind _kind;
    private SpriteRenderer _renderer = null!;
    private Vector3 _scale;
    private float _alpha, _seed;

    internal void Init(Kind kind)
    {
        _kind = kind;
        _renderer = GetComponent<SpriteRenderer>();
        _scale = transform.localScale;
        _alpha = _renderer.color.a;
        _seed = Random.Range(0f, 100f);
    }

    private void Update()
    {
        if (!_renderer)
            return;
        float wave = Mathf.PerlinNoise(_seed, Time.time * 3.5f) * 2f - 1f;
        Color colour = _renderer.color;
        if (_kind == Kind.Flame)
        {
            // Taller and thinner, then shorter and wider.
            transform.localScale = new Vector3(_scale.x * (1f - 0.06f * wave), _scale.y * (1f + 0.12f * wave), _scale.z);
            colour.a = _alpha * (0.9f + 0.1f * wave);
        }
        else
        {
            colour.a = _alpha * (0.8f + 0.2f * wave);
        }
        _renderer.color = colour;
    }
}
