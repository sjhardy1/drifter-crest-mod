using System.Collections.Generic;
using UnityEngine;

namespace DrifterCrest;

/// <summary>
/// The wind that carries Hornet up when she bounces: the game's own updraft effect, the one her
/// cloak makes when she jumps in an updraft, over a column of rising air.
/// </summary>
internal static class Updraft
{
    private const string EffectPath = "Effects/umbrella_updraftJump_fx";

    private static readonly List<GameObject> _pool = [];
    private static GameObject? _template;
    private static Vector3 _localPosition, _scale;

    /// <summary>Runs every time a save is loaded.</summary>
    internal static void Find(HeroController hc)
    {
        foreach (GameObject old in _pool)
            if (old)
                Object.Destroy(old);
        _pool.Clear();
        Transform? effect = hc.transform.Find(EffectPath);
        if (!effect)
        {
            _template = null;
            DrifterCrestPlugin.Log.LogWarning($"Couldn't find Hornet's {EffectPath}.");
            return;
        }
        _template = effect!.gameObject;
        _localPosition = effect.localPosition;
        _scale = effect.lossyScale;
        _scale.x = Mathf.Abs(_scale.x);
    }

    /// <param name="strength">1 for a pogo; bigger for a bigger bounce.</param>
    internal static void Play(HeroController hc, float strength = 1f)
    {
        Vector2 feet = new(hc.transform.position.x, hc.col2d.bounds.min.y);
        // Rising from a little below her, unless the floor is closer.
        float below = Walls.Cast(feet + Vector2.up * 0.1f, Vector2.down, 1.2f * strength + 0.1f) - 0.1f;
        Vector2 bottom = feet + Vector2.down * Mathf.Max(below, 0f);
        WindColumn.Play(bottom, Vector2.up, 1.3f * strength, 2.4f * strength, 3.6f * strength + below,
            duration: 0.45f + 0.15f * strength, flow: 16f * strength, alpha: 0.95f, shoot: 0.09f);
        WindColumn.Play(bottom, Vector2.up, 0.7f * strength, 1.4f * strength, 4.4f * strength + below,
            duration: 0.35f + 0.15f * strength, flow: 24f * strength, alpha: 0.7f, shoot: 0.07f);

        PlayVanilla(hc, strength);
        WindSprites.Play(WindSprites.Kind.Ring, feet, 0f, 2.2f * strength, 1.9f, 0.35f);
        WindSprites.Play(WindSprites.Kind.Ring, feet + Vector2.up * 1.2f, 0f, 1.6f * strength, 2.2f, 0.3f, 0.7f);
        WindFx.Gust(bottom, Vector2.up, Mathf.RoundToInt(18 * strength), 22f * strength, 0.9f * strength, 1.4f);
        WindSounds.Play(Settings.PogoSound, 1.3f * Mathf.Sqrt(strength), pitch: 1.15f - 0.1f * strength);
    }

    private static void PlayVanilla(HeroController hc, float strength)
    {
        if (!_template)
            return;
        GameObject? fx = null;
        _pool.RemoveAll(o => !o);
        foreach (GameObject o in _pool)
        {
            if (!o.activeSelf)
            {
                fx = o;
                break;
            }
        }
        if (!fx)
        {
            fx = Object.Instantiate(_template!);
            fx.name = "Drifter Updraft";
            Object.DontDestroyOnLoad(fx);
            _pool.Add(fx);
        }
        fx!.SetActive(false);
        fx.transform.position = hc.transform.TransformPoint(_localPosition);
        fx.transform.localScale = _scale * (1.25f * strength);
        // Turning it on starts its animation from the beginning; it turns itself off after.
        fx.SetActive(true);
    }
}
