using System.Collections.Generic;
using UnityEngine;

namespace DrifterCrest;

/// <summary>Where walls, floors and ceilings are, so that the wind stops at them.</summary>
internal static class Walls
{
    /// <summary>The terrain layers that the hero's own checks use.</summary>
    private const int TerrainMask = 8448;

    private static readonly RaycastHit2D[] _hits = new RaycastHit2D[1];

    private static readonly ContactFilter2D _filter = new()
    {
        useTriggers = false,
        useLayerMask = true,
        layerMask = TerrainMask,
    };

    /// <summary>How far from <paramref name="from"/> towards <paramref name="direction"/> the first wall is, up to <paramref name="distance"/>.</summary>
    internal static float Cast(Vector2 from, Vector2 direction, float distance)
    {
        if (distance <= 0f)
            return 0f;
        return Physics2D.Raycast(from, direction, _filter, _hits, distance) > 0 ? _hits[0].distance : distance;
    }

    private static readonly Collider2D[] _overlaps = new Collider2D[1];

    internal static bool Inside(Vector2 point) => Physics2D.OverlapPoint(point, _filter, _overlaps) > 0;
}

/// <summary>
/// A mesh painted with moving streaks of air, built again every frame. The wind's shapes are
/// drawn with these, so that they can be cut off where they meet terrain.
/// </summary>
internal sealed class WindMesh
{
    private static Material? _material;

    private readonly List<Vector3> _vertices = [];
    private readonly List<Vector2> _uvs = [];
    private readonly List<Color> _colours = [];
    private readonly List<int> _triangles = [];
    private readonly Mesh _mesh;
    private readonly MeshRenderer _renderer;

    internal GameObject GameObject { get; }

    internal WindMesh(string name)
    {
        GameObject = new GameObject(name);
        Object.DontDestroyOnLoad(GameObject);
        _mesh = new Mesh { name = name };
        _mesh.MarkDynamic();
        GameObject.AddComponent<MeshFilter>().sharedMesh = _mesh;
        _renderer = GameObject.AddComponent<MeshRenderer>();
        _renderer.sharedMaterial = Material;
        if (HeroController.instance && HeroController.instance.TryGetComponent(out MeshRenderer hero))
        {
            _renderer.sortingLayerID = hero.sortingLayerID;
            _renderer.sortingOrder = hero.sortingOrder + 1;
        }
    }

    private static Material Material
    {
        get
        {
            if (!_material)
            {
                Texture2D flow = Art.LoadTexture("wind_flow");
                flow.wrapMode = TextureWrapMode.Repeat;
                _material = new Material(Shader.Find("Sprites/Default")) { mainTexture = flow };
            }
            return _material!;
        }
    }

    internal void Clear()
    {
        _vertices.Clear();
        _uvs.Clear();
        _colours.Clear();
        _triangles.Clear();
    }

    internal int Vertex(Vector2 position, Vector2 uv, Color colour)
    {
        _vertices.Add(new Vector3(position.x, position.y, -0.02f));
        _uvs.Add(uv);
        _colours.Add(colour);
        return _vertices.Count - 1;
    }

    /// <summary>Joins a grid of vertices that were added row by row, <paramref name="columns"/> to a row.</summary>
    internal void Grid(int first, int rows, int columns)
    {
        for (int r = 0; r < rows - 1; r++)
        {
            for (int c = 0; c < columns - 1; c++)
            {
                int a = first + r * columns + c, b = a + 1, d = a + columns, e = d + 1;
                _triangles.Add(a); _triangles.Add(d); _triangles.Add(b);
                _triangles.Add(b); _triangles.Add(d); _triangles.Add(e);
            }
        }
    }

    internal void Apply()
    {
        _mesh.Clear();
        _mesh.SetVertices(_vertices);
        _mesh.SetUVs(0, _uvs);
        _mesh.SetColors(_colours);
        _mesh.SetTriangles(_triangles, 0);
        _mesh.RecalculateBounds();
    }

    internal void Show(bool visible) => GameObject.SetActive(visible);

    internal void Destroy() => Object.Destroy(GameObject);
}

/// <summary>
/// Flat rings of air, the picture Hornet's umbrella makes when it opens. Seen side on, they make
/// the round shapes of the wind's cylinders and funnels read as round.
/// </summary>
internal sealed class AirRings
{
    private readonly SpriteRenderer[] _rings;
    private readonly GameObject _root;

    internal AirRings(string name, int count)
    {
        _root = new GameObject(name);
        Object.DontDestroyOnLoad(_root);
        _rings = new SpriteRenderer[count];
        for (int i = 0; i < count; i++)
        {
            GameObject ring = new($"Ring {i}");
            ring.transform.SetParent(_root.transform, worldPositionStays: false);
            _rings[i] = ring.AddComponent<SpriteRenderer>();
        }
    }

    internal int Count => _rings.Length;

    /// <param name="angle">Which way the ring's axis points, in degrees: 90 for a ring round something upright.</param>
    /// <param name="width">How wide it is across that axis.</param>
    internal void Set(int index, Vector2 position, float angle, float width, float alpha)
    {
        SpriteRenderer ring = _rings[index];
        Sprite? sprite = WindSprites.Picture(WindSprites.Kind.Ring);
        if (!sprite || width <= 0.02f || alpha <= 0.005f)
        {
            ring.enabled = false;
            return;
        }
        ring.enabled = true;
        ring.sprite = sprite;
        ring.sortingLayerID = WindSprites.Layer;
        ring.sortingOrder = WindSprites.Order;
        ring.color = new Color(1f, 1f, 1f, alpha);
        Transform t = ring.transform;
        // Centred on its picture, whatever the sprite's own pivot is.
        float scale = width / Mathf.Max(sprite!.bounds.size.x, 0.01f);
        t.localScale = new Vector3(scale, scale, 1f);
        t.rotation = Quaternion.Euler(0f, 0f, angle - 90f);
        t.position = (Vector3)position - t.rotation * Vector3.Scale(sprite.bounds.center, t.localScale) + Vector3.forward * -0.025f;
    }

    internal void Hide()
    {
        foreach (SpriteRenderer ring in _rings)
            ring.enabled = false;
    }

    internal void Destroy() => Object.Destroy(_root);
}

/// <summary>
/// A rushing cylinder of air: a blast shooting down from Hornet or a gust spreading along the
/// floor. Each strip of it stops at the first terrain in its way, and rings of air travel along
/// it to show that it's round.
/// </summary>
internal sealed class WindColumn : MonoBehaviour
{
    private const int Columns = 16, Rows = 10, MaxRings = 4;

    private static readonly List<WindColumn> _pool = [];

    private readonly float[] _reach = new float[Columns + 1];
    private readonly Vector2[] _starts = new Vector2[Columns + 1];
    private readonly Vector2[] _alongs = new Vector2[Columns + 1];
    private WindMesh _mesh = null!;
    private AirRings _airRings = null!;
    private Transform? _follow;
    private Vector2 _origin, _offset, _dir;
    private float _timer, _duration, _length, _width, _flow, _alpha, _shoot, _seed;
    private int _rings;

    /// <param name="origin">The middle of the column's start.</param>
    /// <param name="direction">Which way the air rushes.</param>
    /// <param name="follow">Keeps the column's start where it is from this, if given.</param>
    /// <param name="flow">How fast the streaks move along it, in units a second.</param>
    /// <param name="shoot">Seconds that the column takes to reach its full length.</param>
    /// <param name="rings">How many rings of air travel along it, up to 4.</param>
    internal static WindColumn Play(Vector2 origin, Vector2 direction, float width, float length, float duration,
        float flow, float alpha = 1f, float shoot = 0.06f, Transform? follow = null, int rings = 0)
    {
        WindColumn column = Get();
        column._follow = follow;
        column._offset = follow ? origin - (Vector2)follow!.position : Vector2.zero;
        column._origin = origin;
        column._dir = direction.normalized;
        column._width = width;
        column._length = length;
        column._duration = Mathf.Max(duration, 0.02f);
        column._flow = flow;
        column._alpha = alpha;
        column._shoot = shoot;
        column._rings = Mathf.Min(rings, MaxRings);
        column._seed = Random.Range(0f, 100f);
        column._timer = 0f;
        column.gameObject.SetActive(true);
        column._mesh.Show(true);
        column.Draw();
        return column;
    }

    private static WindColumn Get()
    {
        _pool.RemoveAll(c => !c);
        foreach (WindColumn c in _pool)
            if (!c.gameObject.activeSelf)
                return c;
        GameObject go = new("Drifter Wind Column");
        DontDestroyOnLoad(go);
        WindColumn created = go.AddComponent<WindColumn>();
        created._mesh = new WindMesh("Drifter Wind Column Mesh");
        created._airRings = new AirRings("Drifter Wind Column Rings", MaxRings);
        _pool.Add(created);
        return created;
    }

    private void LateUpdate()
    {
        _timer += Time.deltaTime;
        if (_timer >= _duration)
        {
            _mesh.Show(false);
            _airRings.Hide();
            gameObject.SetActive(false);
            return;
        }
        Draw();
    }

    private void OnDestroy()
    {
        _mesh?.Destroy();
        _airRings?.Destroy();
    }

    private void Draw()
    {
        if (_follow)
            _origin = (Vector2)_follow!.position + _offset;
        float t = _timer / _duration;
        float grown = _shoot > 0f ? Mathf.Clamp01(_timer / _shoot) : 1f;
        float length = _length * (1f - (1f - grown) * (1f - grown));
        // In at once, out over the second half.
        float fade = _alpha * (t < 0.5f ? 1f : 1f - (t - 0.5f) / 0.5f);

        Vector2 side = new(-_dir.y, _dir.x);
        float half = _width / 2f;
        // The start is cut short by walls either side of it.
        float left = Walls.Cast(_origin, -side, half), right = Walls.Cast(_origin, side, half);
        float scroll = _timer * _flow;

        for (int c = 0; c <= Columns; c++)
        {
            float s = -1f + 2f * c / Columns;
            // Its sides waver a little.
            float wobble = 1f + 0.07f * (Mathf.PerlinNoise(_seed + s * 0.5f, _timer * 3f) - 0.5f) * 2f;
            Vector2 start = _origin + side * Mathf.Clamp(s * half * wobble, -left, right);
            Vector2 end = _origin + _dir * length + side * (s * half * wobble);
            float full = (end - start).magnitude;
            _starts[c] = start;
            _alongs[c] = full > 0f ? (end - start) / full : _dir;
            _reach[c] = full > 0f ? Walls.Cast(start, _alongs[c], full) : 0f;
        }

        _mesh.Clear();
        int first = -1;
        for (int r = 0; r <= Rows; r++)
        {
            float f = r / (float)Rows;
            for (int c = 0; c <= Columns; c++)
            {
                float s = -1f + 2f * c / Columns;
                float d = _reach[c] * f;
                bool cut = _reach[c] < length - 0.05f;
                // A soft rim along its edges so it reads as round, fading to nothing at the very
                // edge; patchy, so it isn't a solid sheet; and fading out at its end, unless it
                // hit something there.
                float a = Mathf.Abs(s);
                float rim = Mathf.Lerp(0.3f, 1f, a * a * a) * (1f - Mathf.SmoothStep(0f, 1f, (a - 0.8f) / 0.2f));
                float patch = Mathf.Lerp(0.45f, 1.2f, Mathf.PerlinNoise(_seed + c * 0.41f, _timer * 2.5f + f * 1.7f));
                float ends = Mathf.Clamp01(f / 0.2f) * (cut ? 1f : Mathf.Clamp01((1f - f) / 0.45f));
                Color colour = new(1f, 1f, 1f, fade * rim * patch * ends);
                // The texture's streaks run along u, heads first. Across, it wraps round the
                // cylinder, bunching up towards the edges.
                float around = Mathf.Asin(Mathf.Clamp(s, -1f, 1f)) / (Mathf.PI / 2f);
                Vector2 uv = new((d - scroll) / 3.2f + _seed, around * _width / 3f);
                int index = _mesh.Vertex(_starts[c] + _alongs[c] * d, uv, colour);
                if (first < 0)
                    first = index;
            }
        }
        _mesh.Grid(first, Rows + 1, Columns + 1);
        _mesh.Apply();

        DrawRings(fade, side);
    }

    /// <summary>Rings of air carried along the column at the speed of the wind, a little slower.</summary>
    private void DrawRings(float fade, Vector2 side)
    {
        float reach = _reach[Columns / 2];
        float angle = Mathf.Atan2(_dir.y, _dir.x) * Mathf.Rad2Deg;
        for (int i = 0; i < _airRings.Count; i++)
        {
            if (i >= _rings || reach <= 0.1f)
            {
                _airRings.Set(i, _origin, angle, 0f, 0f);
                continue;
            }
            float phase = Mathf.Repeat(i / (float)_rings + _timer * _flow * 0.5f / Mathf.Max(_length, 0.1f), 1f);
            float d = phase * reach;
            Vector2 centre = _origin + _dir * d;
            float half = _width / 2f * (1f + 0.05f * Mathf.Sin(_timer * 9f + i));
            // Narrowed to fit between walls.
            half = Mathf.Min(half, Walls.Cast(centre, side, half), Walls.Cast(centre, -side, half));
            float alpha = fade * 0.8f * Mathf.Sin(phase * Mathf.PI);
            _airRings.Set(i, centre, angle, half * 2f, alpha);
        }
    }
}
