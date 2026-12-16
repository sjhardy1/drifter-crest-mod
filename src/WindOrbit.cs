using UnityEngine;

namespace DrifterCrest;

/// <summary>
/// Streaks of wind going round and round something, drawn afresh every frame. They circle on
/// rings around an axis, seen a little from the side, so each ring looks like a thin ellipse;
/// the half of each ring behind what they circle can be hidden. With the two radii the same, a
/// ring is a flat circle facing the camera.
/// </summary>
/// <remarks>
/// Each streak is a row of short particles along its ring, brightest at its head, so it bends
/// with the ring. They never move or fade by themselves: every frame they're all put where
/// they should be.
/// </remarks>
internal sealed class WindOrbit
{
    /// <summary>How far round its ring a streak reaches from head to tail, in radians.</summary>
    private const float Span = 1.2f;

    private readonly ParticleSystem _system;
    private readonly int _rings, _streaks, _segments;
    private readonly float[] _jitter;
    private ParticleSystem.Particle[] _particles;
    private bool _shown;

    /// <param name="rings">How many rings, side by side along the axis.</param>
    /// <param name="streaks">How many streaks go round each ring.</param>
    /// <param name="segments">How many particles make up each streak.</param>
    internal WindOrbit(string name, int rings, int streaks, int segments)
    {
        _rings = rings;
        _streaks = streaks;
        _segments = segments;
        _system = WindFx.Create(name);
        // Their colour is set here, not by how old they are.
        ParticleSystem.ColorOverLifetimeModule colour = _system.colorOverLifetime;
        colour.enabled = false;
        _particles = new ParticleSystem.Particle[rings * streaks * segments];
        // Each streak's ring is a little bigger or smaller than the others, so they don't line up.
        _jitter = new float[rings * streaks];
        for (int i = 0; i < _jitter.Length; i++)
            _jitter[i] = Random.Range(0.88f, 1.12f);
    }

    /// <summary>Draws the streaks just in front of a renderer.</summary>
    internal void DrawOver(Renderer renderer)
    {
        ParticleSystemRenderer mine = _system.GetComponent<ParticleSystemRenderer>();
        mine.sortingLayerID = renderer.sortingLayerID;
        mine.sortingOrder = renderer.sortingOrder + 1;
    }

    /// <param name="centre">The middle of the middle ring.</param>
    /// <param name="axis">Which way the axis that the rings go round points.</param>
    /// <param name="spacing">How far apart the rings are along the axis.</param>
    /// <param name="across">Each ring's radius across the axis.</param>
    /// <param name="along">Each ring's radius along the axis: small for a ring seen from the side.</param>
    /// <param name="angle">How far round the streaks have gone, in radians. Count it up to turn them.</param>
    /// <param name="width">How thick a streak is.</param>
    /// <param name="turn">1 if the angle counts up, -1 if it counts down: the streaks trail behind.</param>
    /// <param name="hideBack">Hides each ring's far half, which is the half towards the axis' end.</param>
    internal void Draw(Vector2 centre, Vector2 axis, float spacing, float across, float along, float angle, int turn, float width,
        bool hideBack, float alpha, float z)
    {
        if (!_system)
            return;
        axis = axis.sqrMagnitude > 1e-6f ? axis.normalized : Vector2.right;
        Vector2 perp = new(-axis.y, axis.x);
        float step = turn * Span / _segments;
        int count = 0;
        for (int r = 0; r < _rings; r++)
        {
            Vector2 ringCentre = centre + axis * ((r - (_rings - 1) / 2f) * spacing);
            for (int s = 0; s < _streaks; s++)
            {
                float jitter = _jitter[r * _streaks + s];
                float head = angle + Mathf.PI * 2f * s / _streaks + r * 1.3f * turn;
                for (int k = 0; k < _segments; k++)
                {
                    float from = head - k * step, to = from - step, mid = from - step / 2f;
                    Vector2 a = ringCentre + Ring(from, perp, axis, across * jitter, along * jitter);
                    Vector2 b = ringCentre + Ring(to, perp, axis, across * jitter, along * jitter);
                    Vector2 middle = (a + b) / 2f;
                    float shown = alpha * Mathf.Pow(1f - (float)k / _segments, 1.3f);
                    // The far half is where the ring heads away from the camera.
                    if (hideBack)
                        shown *= Mathf.Clamp01((0.15f - Mathf.Sin(mid)) / 0.3f);
                    float length = Mathf.Max((a - b).magnitude * 1.8f, width * 1.2f);
                    _particles[count++] = new ParticleSystem.Particle
                    {
                        position = new Vector3(middle.x, middle.y, z),
                        velocity = Vector3.zero,
                        rotation = WindFx.Facing(a - b),
                        startSize3D = new Vector3(length, width, 1f),
                        startColor = new Color(0.93f, 0.97f, 1f, shown),
                        startLifetime = 100f,
                        remainingLifetime = 100f,
                    };
                }
            }
        }
        _system.SetParticles(_particles, count);
        _shown = true;
    }

    /// <summary>A point on a ring, seen from a little to the side: across the axis, and a bit along it.</summary>
    private static Vector2 Ring(float angle, Vector2 perp, Vector2 axis, float across, float along) =>
        perp * (across * Mathf.Cos(angle)) + axis * (along * Mathf.Sin(angle));

    internal void Hide()
    {
        if (!_shown || !_system)
            return;
        _system.Clear();
        _shown = false;
    }

    internal void Destroy()
    {
        if (_system)
            Object.Destroy(_system.gameObject);
    }
}
