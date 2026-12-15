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
        WindSounds.Play(Settings.PogoSound, 0.45f * Mathf.Sqrt(strength), pitch: 1.1f - 0.1f * strength);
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
            // It keeps to where it was made, every time it's turned on, unless it's told to
            // keep to wherever it is then.
            if (fx.TryGetComponent(out DeactivateAfterDelay deactivate))
                deactivate.getPositionOnEnable = true;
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
/// Wind rushing up across the whole screen for a moment: sparse columns of clouds of air rising
/// everywhere that isn't inside terrain, like a field of the Far Fields' updrafts, drawn over
/// everything else.
/// </summary>
/// <remarks>
/// The clouds come in columns, the way the texture is drawn, on places half a column apart, and
/// only some of those places have one. Each fades out towards its sides, so neighbours blend
/// together. The columns stay put in the world, and each has its own timing so that they don't
/// line up.
/// </remarks>
internal sealed class ScreenWind : MonoBehaviour
{
    private const float ColumnWidth = 3.2f, RowHeight = 0.9f, Margin = 1.5f;
    private const int ColumnSteps = 4;

    /// <summary>How strong the clouds are, before CloudOpacity: much fainter than a column of them.</summary>
    private const float Alpha = 0.09f;

    private static ScreenWind? _instance;

    private readonly List<bool> _inside = [];
    private WindMesh _mesh = null!;
    private float _start, _duration, _strength, _blown;

    internal static void Blow(float duration, float strength)
    {
        if (!_instance)
        {
            GameObject go = new("Drifter Screen Wind");
            DontDestroyOnLoad(go);
            _instance = go.AddComponent<ScreenWind>();
            _instance._mesh = new WindMesh("Drifter Screen Wind Picture", overAll: true);
        }
        ScreenWind wind = _instance!;
        // A bounce while it's still blowing carries on from where it is.
        if (!wind._mesh.GameObject.activeSelf)
            wind._blown = Random.Range(0f, 50f);
        wind._start = Time.time;
        wind._duration = Mathf.Max(duration, 0.1f);
        wind._strength = strength;
        wind._mesh.Show(true);
    }

    private void LateUpdate()
    {
        if (!_mesh.GameObject.activeSelf)
            return;
        float t = (Time.time - _start) / _duration;
        if (t >= 1f)
        {
            _mesh.Show(false);
            return;
        }
        _blown += Time.deltaTime * 14f * (0.8f + 0.25f * _strength) * Settings.CloudSpeed.Value;
        Draw(t);
    }

    private void OnDestroy() => _mesh?.Destroy();

    private void Draw(float t)
    {
        Camera? cam = GameCameras.instance ? GameCameras.instance.mainCamera : Camera.main;
        HeroController hc = HeroController.instance;
        _mesh.Clear();
        if (!cam || !hc)
        {
            _mesh.Apply();
            return;
        }
        float depth = hc.transform.position.z - cam!.transform.position.z;
        Vector2 low = cam.ViewportToWorldPoint(new Vector3(0f, 0f, depth));
        Vector2 high = cam.ViewportToWorldPoint(new Vector3(1f, 1f, depth));
        low -= Vector2.one * Margin;
        high += Vector2.one * Margin;

        // Quickly in, then slowly out.
        float fade = Mathf.Clamp01(t / 0.12f) * Mathf.SmoothStep(0f, 1f, (1f - t) / 0.6f)
            * Alpha * Mathf.Sqrt(_strength) * Settings.CloudOpacity.Value;
        float half = ColumnWidth / 2f;
        int firstColumn = Mathf.FloorToInt(low.x / half) - 1, lastColumn = Mathf.CeilToInt(high.x / half) + 1;
        float bottom = Mathf.Floor(low.y / RowHeight) * RowHeight;
        int rows = Mathf.CeilToInt((high.y - bottom) / RowHeight);

        for (int column = firstColumn; column <= lastColumn; column++)
        {
            float middle = column * half;
            // Its own strength, speed and clouds, the same every frame.
            float strength = Mathf.Lerp(0.55f, 1f, Hash(column, 1));
            float speed = Mathf.Lerp(0.8f, 1.2f, Hash(column, 2));
            float offset = Hash(column, 3) * 7f;

            // Which of its points are inside terrain, worked out once for both layers.
            _inside.Clear();
            for (int r = 0; r <= rows; r++)
                for (int c = 0; c <= ColumnSteps; c++)
                    _inside.Add(Walls.Inside(new Vector2(middle + (-1f + 2f * c / ColumnSteps) * half, bottom + r * RowHeight)));

            for (int layer = 0; layer < WindCloud.Layers.Length; layer++)
            {
                int first = -1;
                for (int r = 0; r <= rows; r++)
                {
                    float y = bottom + r * RowHeight;
                    for (int c = 0; c <= ColumnSteps; c++)
                    {
                        float s = -1f + 2f * c / ColumnSteps;
                        // Fading to nothing at its sides, so that it and its neighbours add up evenly.
                        float across = Mathf.Cos(s * Mathf.PI / 2f);
                        float alpha = _inside[r * (ColumnSteps + 1) + c] ? 0f : fade * strength * across * across * WindCloud.Layers[layer].Alpha;
                        // Along the clouds is up the world, so they rise through it.
                        Vector2 uv = new(WindCloud.U(s * 0.9f, layer), WindCloud.V(-y, -_blown * speed, layer) + offset);
                        int index = _mesh.Vertex(new Vector2(middle + s * half, y), uv, new Color(1f, 1f, 1f, alpha));
                        if (first < 0)
                            first = index;
                    }
                }
                _mesh.Grid(first, rows + 1, ColumnSteps + 1);
            }
        }
        _mesh.Apply();
    }

    /// <summary>A number from 0 to 1 that's always the same for the same column.</summary>
    private static float Hash(int column, int salt)
    {
        uint h = (uint)column * 374761393u + (uint)salt * 668265263u;
        h = (h ^ (h >> 13)) * 1274126177u;
        return (h ^ (h >> 16)) / (float)uint.MaxValue;
    }
}
