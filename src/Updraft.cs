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
        PlayVanilla(hc, strength);
        if (Settings.ScreenWideUpdraft.Value)
        {
            ScreenWind.Blow(0.55f + 0.25f * strength, strength);
        }
        else
        {
            // Rising from a little below her, unless the floor is closer.
            float below = Walls.Cast(feet + Vector2.up * 0.1f, Vector2.down, 1.2f * strength + 0.1f) - 0.1f;
            Vector2 bottom = feet + Vector2.down * Mathf.Max(below, 0f);
            WindColumn.Play(bottom, Vector2.up, 1.9f * strength, 3.8f * strength + below,
                duration: 0.45f + 0.15f * strength, flow: 16f * strength, alpha: 0.6f, shoot: 0.09f, rings: 3);
            WindFx.Gust(bottom, Vector2.up, Mathf.RoundToInt(8 * strength), 22f * strength, 0.9f * strength, 1.4f);
        }
        WindSprites.Play(WindSprites.Kind.Ring, feet, 0f, 2.2f * strength, 1.9f, 0.35f);
        WindSounds.Play(Settings.PogoSound, 1.3f * Mathf.Sqrt(strength), pitch: 1.1f - 0.1f * strength);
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

/// <summary>
/// Wind rushing up across the whole screen for a moment, sparse streaks of it everywhere that
/// isn't inside terrain.
/// </summary>
internal sealed class ScreenWind : MonoBehaviour
{
    private static ScreenWind? _instance;

    private float _until, _strength, _owed;

    internal static void Blow(float duration, float strength)
    {
        if (!_instance)
        {
            GameObject go = new("Drifter Screen Wind");
            DontDestroyOnLoad(go);
            _instance = go.AddComponent<ScreenWind>();
        }
        _instance!._until = Mathf.Max(_instance._until, Time.time + duration);
        _instance._strength = strength;
        // A first gust all at once, then a steady stream.
        _instance.Emit(Mathf.RoundToInt(25 * strength * Settings.WindAmount.Value));
    }

    private void Update()
    {
        if (Time.time >= _until)
            return;
        _owed += Time.deltaTime * 70f * _strength * Settings.WindAmount.Value;
        int count = Mathf.FloorToInt(_owed);
        _owed -= count;
        Emit(count);
    }

    private void Emit(int count)
    {
        Camera? cam = GameCameras.instance ? GameCameras.instance.mainCamera : Camera.main;
        HeroController hc = HeroController.instance;
        if (!cam || !hc)
            return;
        float depth = hc.transform.position.z - cam!.transform.position.z;
        for (int i = 0; i < count; i++)
        {
            // Mostly starting low down, so they cross the screen on their way up.
            Vector3 viewport = new(Random.value, Mathf.Lerp(-0.1f, 1f, Random.value * Random.value), depth);
            Vector2 at = cam.ViewportToWorldPoint(viewport);
            if (Walls.Inside(at))
                continue;
            Vector2 velocity = new(Random.Range(-1.5f, 1.5f), Random.Range(18f, 30f) * (0.8f + 0.25f * _strength));
            WindFx.Emit(at, velocity, Random.Range(1.2f, 2.2f), Random.Range(0.35f, 0.6f), Random.Range(0.35f, 0.65f));
        }
    }
}
