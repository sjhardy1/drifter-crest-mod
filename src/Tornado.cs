using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DrifterCrest;

/// <summary>
/// The up attack: a tornado that appears above Hornet and stays there, rising slowly, and hits
/// whatever is inside it a few times. The attack itself only deals the damage; this keeps it in
/// place, makes it last, and draws it as a twisting funnel of air.
/// </summary>
/// <remarks>
/// Several can be out at once: attacking again while one is still spinning starts a copy of
/// the attack instead, with its own hitbox.
/// </remarks>
internal sealed class Tornado : MonoBehaviour
{
    /// <summary>At size 1, in the attack's own space, where X is across and Y is up.</summary>
    internal const float Width = 3.4f, Height = 3.4f, BottomWidth = 1.1f;

    /// <summary>How many copies there can be, besides the attack itself.</summary>
    private const int MaxCopies = 5;

    private const int Rows = 18, Columns = 16;

    private static readonly List<Tornado> _copies = [];

    private NailSlash _slash = null!;
    private WindMesh _mesh = null!;
    private Vector3 _start, _localPosition;
    private float _timer, _duration, _scale;
    private bool _ending;

    internal bool IsSpinning { get; private set; }

    /// <summary>Lets the tornado's own end cancel the attack, which nothing else may do.</summary>
    internal bool IsEnding => _ending;

    internal void Setup(NailSlash slash) => Setup(slash, transform.localPosition);

    private void Setup(NailSlash slash, Vector3 localPosition)
    {
        _slash = slash;
        _localPosition = localPosition;
        slash.AttackStarting += Begin;
        _mesh = new WindMesh("Drifter Tornado Picture");
        _mesh.Show(false);
        SceneManager.activeSceneChanged += OnSceneChanged;
    }

    /// <summary>Gets rid of the copies of the last save's attack. Runs every time a save is loaded.</summary>
    internal static void ClearCopies()
    {
        foreach (Tornado copy in _copies)
            if (copy)
                Destroy(copy.gameObject);
        _copies.Clear();
    }

    /// <summary>A copy of <paramref name="original"/> that isn't spinning, made if needed.</summary>
    private static Tornado? FreeCopy(Tornado original)
    {
        _copies.RemoveAll(c => !c);
        foreach (Tornado copy in _copies)
            if (!copy.IsSpinning)
                return copy;
        if (_copies.Count >= MaxCopies)
            return null;

        // Copied where it is under Hornet, so it finds her and its parts the same way.
        GameObject go = Instantiate(original.gameObject, original.transform.parent, false);
        go.name = $"{original.name} {_copies.Count + 1}";
        go.transform.localPosition = original._localPosition;
        Tornado created = go.GetComponent<Tornado>();
        created.Setup(go.GetComponent<NailSlash>(), original._localPosition);
        _copies.Add(created);
        return created;
    }

    private void Begin()
    {
        if (!DrifterCrestPlugin.Crest.IsEquipped)
            return;
        // Starts where the attack would be, then stays there instead of following Hornet.
        transform.localPosition = _localPosition;
        _start = transform.position;
        _duration = Settings.TornadoDuration.Value;
        _scale = Settings.TornadoSize.Value;
        _timer = 0f;
        _ending = false;
        IsSpinning = true;
        _mesh.Show(true);

        WindSounds.Play(Settings.TornadoSound, 1.4f);
        Vector2 bottom = _start;
        WindSprites.Play(WindSprites.Kind.Puff, bottom + Vector2.up * 0.6f * _scale, 0f, 3.2f * _scale, 1.5f, 0.35f);
        WindSprites.Play(WindSprites.Kind.Ring, bottom, 0f, 2.4f * _scale, 1.8f, 0.3f);
        WindFx.Burst(bottom, 10, 14f);
        Draw();
    }

    private void FixedUpdate() => Pin();

    private void Update()
    {
        if (!IsSpinning)
            return;
        _timer += Time.deltaTime;
        if (_timer >= _duration)
        {
            Stop();
            return;
        }
        Pin();
        Swirl();
    }

    private void LateUpdate()
    {
        Pin();
        Draw();
    }

    private void OnDisable()
    {
        if (IsSpinning)
            Stop();
    }

    private void OnSceneChanged(Scene from, Scene to)
    {
        if (IsSpinning)
            Stop();
    }

    private void Pin()
    {
        if (IsSpinning)
            transform.position = _start + Vector3.up * (Settings.TornadoRise.Value * Mathf.Clamp01(_timer / _duration));
    }

    private void Stop()
    {
        IsSpinning = false;
        _ending = true;
        _slash.CancelAttack();
        _ending = false;
        transform.localPosition = _localPosition;
        _mesh?.Show(false);
    }

    /// <summary>Streaks of air circling the funnel.</summary>
    private void Swirl()
    {
        for (int i = 0; i < 2; i++)
        {
            if (Random.value > 0.7f)
                continue;
            float h = Random.value;
            float halfWidth = Mathf.Lerp(BottomWidth, Width, h) * 0.5f * _scale;
            Vector2 at = (Vector2)transform.position + Vector2.up * (h * Height * _scale);
            if (Walls.Inside(at))
                continue;
            int side = Random.value < 0.5f ? -1 : 1;
            // Across the front one way, then round the back the other.
            float reach = Walls.Cast(at, side > 0 ? Vector2.right : Vector2.left, halfWidth);
            WindFx.Emit(at + Vector2.right * (side * reach), new Vector2(-side * 12f, 2f), 1f * _scale, 0.18f, 0.9f);
        }
    }

    /// <summary>
    /// The funnel: rings of air from its narrow foot to its wide top, each swaying on its own so
    /// that it twists, with the streaks on the front and back going round opposite ways. Each
    /// ring is cut short by walls, and the funnel by a ceiling.
    /// </summary>
    private void Draw()
    {
        if (!IsSpinning)
            return;
        float t = _timer / _duration;
        float fade = Mathf.Clamp01(t / 0.1f) * Mathf.Clamp01((1f - t) / 0.2f);
        Vector2 bottom = transform.position;
        float height = Height * _scale;
        float ceiling = Walls.Inside(bottom) ? 0f : Walls.Cast(bottom, Vector2.up, height);

        _mesh.Clear();
        for (int layer = 0; layer < 2; layer++)
        {
            bool front = layer == 1;
            int first = -1;
            for (int r = 0; r <= Rows; r++)
            {
                float h = r / (float)Rows;
                float y = Mathf.Min(h * height, ceiling);
                float phase = _timer * 7f + h * 2.6f;
                float half = Mathf.Lerp(BottomWidth, Width, Mathf.Pow(h, 0.8f)) * 0.5f * _scale * (1f + 0.05f * Mathf.Sin(phase * 1.7f));
                float axis = bottom.x + Mathf.Sin(phase) * 0.12f * half * (0.3f + h);
                Vector2 centre = new(axis, bottom.y + y);
                float left = 0f, right = 0f, rowAlpha = 0f;
                if (!Walls.Inside(centre))
                {
                    left = Walls.Cast(centre, Vector2.left, half);
                    right = Walls.Cast(centre, Vector2.right, half);
                    // Faint at its foot, and gone past a ceiling.
                    rowAlpha = Mathf.Lerp(0.3f, 1f, Mathf.Clamp01(h / 0.2f)) * (h * height > ceiling + 0.01f ? 0f : 1f);
                }
                for (int c = 0; c <= Columns; c++)
                {
                    // Round the front from left to right, or round the back.
                    float angle = front ? Mathf.PI - Mathf.PI * c / Columns : Mathf.PI + Mathf.PI * c / Columns;
                    float across = Mathf.Cos(angle);
                    float x = Mathf.Clamp(axis + across * half, axis - left, axis + right);
                    float edge = Mathf.Lerp(0.3f, 1f, Mathf.Pow(Mathf.Abs(across), 3f));
                    float a = fade * rowAlpha * edge * (front ? 0.95f : 0.45f);
                    Vector2 uv = new(angle / Mathf.PI + _timer * 2.4f + h * 0.7f, y / 2.6f + layer * 0.37f);
                    int index = _mesh.Vertex(new Vector2(x, centre.y), uv, new Color(1f, 1f, 1f, a));
                    if (first < 0)
                        first = index;
                }
            }
            _mesh.Grid(first, Rows + 1, Columns + 1);
        }
        _mesh.Apply();
    }

    private void OnDestroy()
    {
        SceneManager.activeSceneChanged -= OnSceneChanged;
        if (_slash)
            _slash.AttackStarting -= Begin;
        _mesh?.Destroy();
    }

    /// <summary>
    /// Attacking while the tornado is still out leaves it there and starts a copy, instead of
    /// moving it.
    /// </summary>
    [HarmonyPatch(typeof(NailSlash), nameof(NailSlash.StartSlash))]
    private static class StartSlashPatch
    {
        private static bool Prefix(NailSlash __instance)
        {
            Tornado? tornado = __instance.GetComponent<Tornado>();
            if (!tornado || !tornado!.IsSpinning)
                return true;
            Tornado? copy = FreeCopy(tornado);
            if (!copy)
                return true;
            copy!._slash.StartSlash();
            return false;
        }
    }
}

/// <summary>
/// Attacks normally end when Hornet is hit, dashes or attacks again, but the tornado is meant to
/// stay out for its whole duration once it's there.
/// </summary>
[HarmonyPatch(typeof(NailSlash), nameof(NailSlash.CancelAttack), typeof(bool))]
internal static class TornadoCancelPatch
{
    private static bool Prefix(NailSlash __instance)
    {
        Tornado? tornado = __instance.GetComponent<Tornado>();
        return !tornado || !tornado!.IsSpinning || tornado.IsEnding;
    }
}
