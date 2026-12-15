using UnityEngine;

namespace DrifterCrest;

/// <summary>
/// One shared, world-space particle system that draws every streak of wind in the mod. Each
/// particle is a streak turned to face the way it moves.
/// </summary>
internal static class WindFx
{
    private static ParticleSystem? _system;

    private static ParticleSystem Streaks => _system ? _system! : _system = Create();

    /// <param name="length">How long the streak is. It's a fifth as thick.</param>
    internal static void Emit(Vector2 position, Vector2 velocity, float length, float lifetime, float alpha = 1f)
    {
        float angle = Mathf.Atan2(velocity.y, velocity.x) * Mathf.Rad2Deg;
        float size = length * Random.Range(0.8f, 1.2f);
        Streaks.Emit(
            new ParticleSystem.EmitParams
            {
                position = new Vector3(position.x, position.y, -0.02f),
                velocity = velocity,
                startSize3D = new Vector3(size, size * 0.22f, 1f),
                startLifetime = lifetime * Random.Range(0.75f, 1.25f),
                // Particle rotation turns the other way round from the angle of the velocity.
                rotation = -angle,
                startColor = new Color(1f, 1f, 1f, alpha),
            },
            count: 1);
    }

    /// <summary>Streaks rushing along <paramref name="direction"/> from around a point.</summary>
    internal static void Gust(Vector2 from, Vector2 direction, int count, float speed, float spread, float length = 0.9f)
    {
        count = Scaled(count);
        Vector2 dir = direction.normalized;
        Vector2 side = new(-dir.y, dir.x);
        for (int i = 0; i < count; i++)
        {
            Vector2 pos = from + side * Random.Range(-spread, spread) + dir * Random.Range(-0.3f, 0.3f);
            Vector2 vel = (dir + side * Random.Range(-0.12f, 0.12f)) * speed * Random.Range(0.7f, 1.2f);
            Emit(pos, vel, length * 1.4f, 0.3f, Random.Range(0.75f, 1f));
        }
    }

    /// <summary>Streaks flying outwards in every direction.</summary>
    internal static void Burst(Vector2 centre, int count, float speed, float length = 0.8f)
    {
        count = Scaled(count);
        for (int i = 0; i < count; i++)
        {
            Vector2 dir = Random.insideUnitCircle.normalized;
            Emit(centre + dir * 0.3f, dir * speed * Random.Range(0.6f, 1.2f), length * 1.3f, 0.32f, Random.Range(0.7f, 1f));
        }
    }

    /// <summary>Streaks circling a point, as if the air were spinning around it.</summary>
    /// <param name="turn">1 for anticlockwise, -1 for clockwise.</param>
    internal static void Swirl(Vector2 centre, float radius, int count, float speed, int turn, float length = 0.8f)
    {
        count = Scaled(count);
        for (int i = 0; i < count; i++)
        {
            float a = Random.Range(0f, Mathf.PI * 2f);
            Vector2 offset = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radius * Random.Range(0.75f, 1.05f);
            Vector2 tangent = new Vector2(-offset.y, offset.x).normalized * turn;
            Emit(centre + offset, tangent * speed * Random.Range(0.8f, 1.2f), length * 1.3f, 0.24f, Random.Range(0.75f, 1f));
        }
    }

    /// <summary>Streaks rushing in towards a point from around it.</summary>
    internal static void Gather(Vector2 centre, float radius, int count)
    {
        count = Scaled(count);
        for (int i = 0; i < count; i++)
        {
            Vector2 dir = Random.insideUnitCircle.normalized;
            float lifetime = 0.2f;
            Emit(centre + dir * radius, -dir * (radius / lifetime) * 0.85f, 1f, lifetime, Random.Range(0.6f, 0.95f));
        }
    }

    /// <summary>Every effect asks for a number of streaks at WindAmount 1, which this doubles.</summary>
    private static int Scaled(int count) => Mathf.RoundToInt(count * 2f * Settings.WindAmount.Value);

    private static ParticleSystem Create()
    {
        GameObject go = new("Drifter Wind");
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

        // Particles only ever come from Emit().
        ParticleSystem.EmissionModule emission = ps.emission;
        emission.enabled = false;
        ParticleSystem.ShapeModule shape = ps.shape;
        shape.enabled = false;

        // Quick to appear, then fading and slowing as the gust dies down.
        Gradient fade = new();
        fade.SetKeys(
            [new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(0.85f, 0.93f, 1f), 1f)],
            [new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(0.6f, 0.55f), new GradientAlphaKey(0f, 1f)]);
        ParticleSystem.ColorOverLifetimeModule colour = ps.colorOverLifetime;
        colour.enabled = true;
        colour.color = fade;

        ParticleSystem.LimitVelocityOverLifetimeModule drag = ps.limitVelocityOverLifetime;
        drag.enabled = true;
        drag.drag = 4f;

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
