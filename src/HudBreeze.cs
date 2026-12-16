using UnityEngine;

namespace DrifterCrest;

/// <summary>
/// Little streaks of wind circling a silk skill's icon in the HUD while the Drifter's blessing
/// makes it free. Added to the HUD's skill icons by <see cref="WindBlessing"/>.
/// </summary>
internal sealed class HudBreeze : MonoBehaviour
{
    private ToolHudIcon _icon = null!;
    private SpriteRenderer? _sprite;
    private ParticleSystem _system = null!;
    private ParticleSystem.Particle[] _particles = new ParticleSystem.Particle[32];
    private Vector2 _centre;
    private float _radius, _speed, _nextStreak;
    private int _turn;

    /// <summary>Gives every silk skill icon in the HUD its breeze, if it hasn't one yet.</summary>
    internal static void AddToHud()
    {
        foreach (ToolHudIcon icon in FindObjectsByType<ToolHudIcon>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (!icon.GetComponent<HudBreeze>())
                icon.gameObject.AddComponent<HudBreeze>();
        }
    }

    private void Awake()
    {
        _icon = GetComponent<ToolHudIcon>();
        _sprite = GetComponentInChildren<SpriteRenderer>(includeInactive: true);
        // Each icon's breeze turns its own way.
        _turn = (GetInstanceID() & 1) == 0 ? 1 : -1;

        _system = WindFx.Create("Drifter HUD Breeze");
        _system.transform.SetParent(transform, worldPositionStays: false);
        // Drawn by the HUD's camera, just in front of the icon.
        _system.gameObject.layer = gameObject.layer;
        // It goes on while the game is paused, like the rest of the HUD.
        ParticleSystem.MainModule main = _system.main;
        main.useUnscaledTime = true;
        ParticleSystemRenderer renderer = _system.GetComponent<ParticleSystemRenderer>();
        if (_sprite)
        {
            renderer.sortingLayerID = _sprite!.sortingLayerID;
            renderer.sortingOrder = _sprite.sortingOrder + 1;
        }
    }

    private void OnDestroy()
    {
        if (_system)
            Destroy(_system.gameObject);
    }

    private bool Showing =>
        WindBlessing.Active && _icon.CurrentTool && _icon.CurrentTool.Type == ToolItemType.Skill
        && _sprite && _sprite!.isVisible;

    private void Update()
    {
        if (!Showing || Time.unscaledTime < _nextStreak)
            return;
        _nextStreak = Time.unscaledTime + 0.09f;
        Bounds bounds = _sprite!.bounds;
        _centre = bounds.center;
        _radius = Mathf.Max(bounds.extents.x, bounds.extents.y) * 0.95f;
        _speed = _radius * 4.5f;
        float a = Random.Range(0f, Mathf.PI * 2f);
        Vector2 offset = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * _radius * Random.Range(0.9f, 1.1f);
        Vector2 velocity = Tangent(offset) * _speed;
        float length = _radius * Random.Range(0.7f, 1f);
        _system.Emit(
            new ParticleSystem.EmitParams
            {
                position = new Vector3(_centre.x + offset.x, _centre.y + offset.y, bounds.center.z - 0.01f),
                velocity = velocity,
                startSize3D = new Vector3(length, length * 0.22f, 1f),
                startLifetime = Random.Range(0.35f, 0.5f),
                rotation = WindFx.Facing(velocity),
                startColor = new Color(1f, 1f, 1f, Random.Range(0.6f, 0.85f)),
            },
            count: 1);
    }

    private Vector2 Tangent(Vector2 offset) => new Vector2(-offset.y, offset.x).normalized * _turn;

    /// <summary>Keeps every streak going round the icon, as <see cref="WindSwirl"/> does.</summary>
    private void LateUpdate()
    {
        int count = _system.particleCount;
        if (count == 0)
            return;
        if (_particles.Length < count)
            _particles = new ParticleSystem.Particle[count * 2];
        _system.GetParticles(_particles, count);
        for (int i = 0; i < count; i++)
        {
            Vector3 position = _particles[i].position;
            Vector2 offset = (Vector2)position - _centre;
            float distance = Mathf.Max(offset.magnitude, 0.001f);
            Vector2 onRing = _centre + offset / distance * Mathf.Lerp(distance, _radius, 0.15f);
            Vector2 velocity = Tangent(offset) * _speed;
            _particles[i].position = new Vector3(onRing.x, onRing.y, position.z);
            _particles[i].velocity = velocity;
            _particles[i].rotation = WindFx.Facing(velocity);
        }
        _system.SetParticles(_particles, count);
    }
}
