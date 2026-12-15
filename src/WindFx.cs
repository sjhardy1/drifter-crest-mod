using System.Collections.Generic;
using UnityEngine;

namespace DrifterCrest;

/// <summary>
/// One shared, world-space particle system that draws most streaks of wind in the mod. Each
/// particle is a streak turned to face the way it moves, which rushes off and fades quickly.
/// </summary>
internal static class WindFx
{
    private static ParticleSystem? _system;

    private static ParticleSystem Streaks => _system ? _system! : _system = Create("Drifter Wind");

    /// <param name="length">How long the streak is. It's a fifth as thick.</param>
    internal static void Emit(Vector2 position, Vector2 velocity, float length, float lifetime, float alpha = 1f) =>
        Emit(Streaks, position, velocity, length, lifetime, alpha);

    internal static void Emit(ParticleSystem system, Vector2 position, Vector2 velocity, float length, float lifetime, float alpha)
    {
        float size = length * Random.Range(0.8f, 1.2f);
        system.Emit(
            new ParticleSystem.EmitParams
            {
                position = new Vector3(position.x, position.y, -0.02f),
                velocity = velocity,
                startSize3D = new Vector3(size, size * 0.22f, 1f),
                startLifetime = lifetime * Random.Range(0.8f, 1.2f),
                rotation = Facing(velocity),
                startColor = new Color(1f, 1f, 1f, alpha),
            },
            count: 1);
    }

    /// <summary>The particle rotation that turns a streak to face along <paramref name="velocity"/>.</summary>
    /// <remarks>Particle rotation turns the other way round from the angle of the velocity.</remarks>
    internal static float Facing(Vector2 velocity) => -Mathf.Atan2(velocity.y, velocity.x) * Mathf.Rad2Deg;

    /// <summary>Streaks rushing along <paramref name="direction"/> from around a point.</summary>
    internal static void Gust(Vector2 from, Vector2 direction, int count, float speed, float spread, float length = 0.9f)
    {
        count = Scaled(count);
        Vector2 dir = direction.normalized;
        Vector2 side = new(-dir.y, dir.x);
        for (int i = 0; i < count; i++)
        {
            Vector2 pos = from + side * Random.Range(-spread, spread) + dir * Random.Range(-0.3f, 0.3f);
            Vector2 vel = (dir + side * Random.Range(-0.12f, 0.12f)) * speed * Random.Range(0.8f, 1.2f);
            Emit(pos, vel, length * 1.4f, 0.2f, Random.Range(0.75f, 1f));
        }
    }

    /// <summary>Streaks flying outwards in every direction.</summary>
    internal static void Burst(Vector2 centre, int count, float speed, float length = 0.8f)
    {
        count = Scaled(count);
        for (int i = 0; i < count; i++)
        {
            Vector2 dir = Random.insideUnitCircle.normalized;
            Emit(centre + dir * 0.3f, dir * speed * Random.Range(0.8f, 1.25f), length * 1.3f, 0.2f, Random.Range(0.7f, 1f));
        }
    }

    /// <summary>Streaks rushing in towards a point from around it.</summary>
    internal static void Gather(Vector2 centre, float radius, int count)
    {
        count = Scaled(count);
        for (int i = 0; i < count; i++)
        {
            Vector2 dir = Random.insideUnitCircle.normalized;
            float lifetime = 0.16f;
            Emit(centre + dir * radius, -dir * (radius / lifetime) * 0.9f, 1f, lifetime, Random.Range(0.6f, 0.95f));
        }
    }

    /// <summary>Every effect asks for a number of streaks at WindAmount 1, which this doubles.</summary>
    internal static int Scaled(int count) => Mathf.RoundToInt(count * 2f * Settings.WindAmount.Value);

    /// <summary>A particle system for streaks, which only ever come from Emit.</summary>
    internal static ParticleSystem Create(string name)
    {
        GameObject go = new(name);
        Object.DontDestroyOnLoad(go);

        ParticleSystem ps = go.AddComponent<ParticleSystem>();
        ps.Stop(withChildren: true, ParticleSystemStopBehavior.StopEmittingAndClear);

        ParticleSystem.MainModule main = ps.main;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.playOnAwake = false;
        main.loop = true;
        main.startSpeed = 0;
        main.startSize3D = true;
        main.maxParticles = 1500;

        ParticleSystem.EmissionModule emission = ps.emission;
        emission.enabled = false;
        ParticleSystem.ShapeModule shape = ps.shape;
        shape.enabled = false;
        // Nothing slows them: they keep rushing until they fade.
        ParticleSystem.LimitVelocityOverLifetimeModule limit = ps.limitVelocityOverLifetime;
        limit.enabled = false;

        // In at once, and out quickly.
        Gradient fade = new();
        fade.SetKeys(
            [new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(0.85f, 0.93f, 1f), 1f)],
            [new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.1f), new GradientAlphaKey(0.5f, 0.5f), new GradientAlphaKey(0f, 1f)]);
        ParticleSystem.ColorOverLifetimeModule colour = ps.colorOverLifetime;
        colour.enabled = true;
        colour.color = fade;

        ParticleSystemRenderer renderer = ps.GetComponent<ParticleSystemRenderer>();
        renderer.renderMode = ParticleSystemRenderMode.Billboard;
        renderer.material = new Material(Shader.Find("Sprites/Default")) { mainTexture = Art.LoadTexture("wind_streak") };

        // Drawn just in front of Hornet.
        if (HeroController.instance && HeroController.instance.TryGetComponent(out MeshRenderer hero))
        {
            renderer.sortingLayerID = hero.sortingLayerID;
            renderer.sortingOrder = hero.sortingOrder + 1;
        }

        ps.Play();
        return ps;
    }
}

/// <summary>
/// Streaks of air whirling round a point, which can follow something as it moves. Each frame
/// it turns every streak to keep circling, so they go round the ring rather than flying off it.
/// </summary>
internal sealed class WindSwirl : MonoBehaviour
{
    private static readonly List<WindSwirl> _pool = [];

    private ParticleSystem.Particle[] _particles = new ParticleSystem.Particle[64];
    private ParticleSystem _system = null!;
    private Transform? _follow;
    private Vector2 _centre, _offset;
    private float _radius, _speed;
    private int _turn;

    /// <param name="speed">How fast the streaks go round, in units a second.</param>
    /// <param name="turn">1 for anticlockwise, -1 for clockwise.</param>
    /// <param name="follow">Keeps the swirl centred where it is from this, if given.</param>
    internal static void Play(Vector2 centre, float radius, int count, float speed, int turn, float length = 0.9f,
        float lifetime = 0.3f, Transform? follow = null)
    {
        WindSwirl swirl = Get();
        swirl._follow = follow;
        swirl._offset = follow ? centre - (Vector2)follow!.position : Vector2.zero;
        swirl._centre = centre;
        swirl._radius = radius;
        swirl._speed = speed;
        swirl._turn = turn >= 0 ? 1 : -1;
        // Its particle system keeps running; only the steering is turned off between swirls.
        swirl.enabled = true;
        count = WindFx.Scaled(count);
        for (int i = 0; i < count; i++)
        {
            float a = Random.Range(0f, Mathf.PI * 2f);
            Vector2 offset = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radius * Random.Range(0.8f, 1.05f);
            WindFx.Emit(swirl._system, centre + offset, swirl.Tangent(offset) * speed, length * 1.3f, lifetime, Random.Range(0.75f, 1f));
        }
    }

    private static WindSwirl Get()
    {
        _pool.RemoveAll(s => !s);
        foreach (WindSwirl s in _pool)
            if (!s.enabled)
                return s;
        ParticleSystem system = WindFx.Create("Drifter Wind Swirl");
        WindSwirl created = system.gameObject.AddComponent<WindSwirl>();
        created._system = system;
        _pool.Add(created);
        return created;
    }

    private Vector2 Tangent(Vector2 offset) => new Vector2(-offset.y, offset.x).normalized * _turn;

    private void LateUpdate()
    {
        Vector2 moved = Vector2.zero;
        if (_follow)
        {
            Vector2 centre = (Vector2)_follow!.position + _offset;
            moved = centre - _centre;
            _centre = centre;
        }
        int count = _system.particleCount;
        if (count == 0)
        {
            enabled = false;
            return;
        }
        if (_particles.Length < count)
            _particles = new ParticleSystem.Particle[count * 2];
        _system.GetParticles(_particles, count);
        for (int i = 0; i < count; i++)
        {
            Vector2 position = (Vector2)_particles[i].position + moved;
            Vector2 offset = position - _centre;
            // Kept to the ring, and sent on round it.
            float distance = Mathf.Max(offset.magnitude, 0.01f);
            position = _centre + offset / distance * Mathf.Lerp(distance, _radius, 0.15f);
            Vector2 velocity = Tangent(offset) * _speed;
            _particles[i].position = new Vector3(position.x, position.y, -0.02f);
            _particles[i].velocity = velocity;
            _particles[i].rotation = WindFx.Facing(velocity);
        }
        _system.SetParticles(_particles, count);
    }
}
