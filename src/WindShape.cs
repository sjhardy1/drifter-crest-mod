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
/// A rushing column of air: a blast shooting down from Hornet or an updraft carrying her up.
/// It widens along its length, and each strip of it stops at the first terrain in its way.
/// </summary>
internal sealed class WindColumn : MonoBehaviour
{
    private const int Columns = 14, Rows = 10;

    private static readonly List<WindColumn> _pool = [];

    private readonly float[] _reach = new float[Columns + 1];
    private WindMesh _mesh = null!;
    private Transform? _follow;
    private Vector2 _origin, _offset, _dir;
    private float _timer, _duration, _length, _startWidth, _endWidth, _flow, _alpha, _shoot;

    /// <summary>Where the middle strip met terrain, if it did, the last time it was drawn.</summary>
    internal Vector2? Impact { get; private set; }

    /// <param name="origin">The middle of the column's start.</param>
    /// <param name="direction">Which way the air rushes.</param>
    /// <param name="follow">Keeps the column's start where it is from this, if given.</param>
    /// <param name="flow">How fast the streaks move along it, in units a second.</param>
    /// <param name="shoot">Seconds that the column takes to reach its full length.</param>
    internal static WindColumn Play(Vector2 origin, Vector2 direction, float startWidth, float endWidth, float length,
        float duration, float flow, float alpha = 1f, float shoot = 0.06f, Transform? follow = null)
    {
        WindColumn column = Get();
        column._follow = follow;
        column._offset = follow ? origin - (Vector2)follow!.position : Vector2.zero;
        column._origin = origin;
        column._dir = direction.normalized;
        column._startWidth = startWidth;
        column._endWidth = endWidth;
        column._length = length;
        column._duration = Mathf.Max(duration, 0.02f);
        column._flow = flow;
        column._alpha = alpha;
        column._shoot = shoot;
        column._timer = 0f;
        column.gameObject.SetActive(true);
        column._mesh.Show(true);
        column.Draw();
        return column;
    }

    /// <summary>Stops it following whatever it followed, so it stays where it is.</summary>
    internal void Release() => _follow = null;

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
        _pool.Add(created);
        return created;
    }

    private void LateUpdate()
    {
        _timer += Time.deltaTime;
        if (_timer >= _duration)
        {
            Stop();
            return;
        }
        Draw();
    }

    private void Stop()
    {
        _mesh.Show(false);
        gameObject.SetActive(false);
    }

    private void OnDestroy() => _mesh?.Destroy();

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
        // The start is cut short by walls either side of it.
        float halfStart = _startWidth / 2f;
        float left = Walls.Cast(_origin, -side, halfStart), right = Walls.Cast(_origin, side, halfStart);

        _mesh.Clear();
        int first = -1;
        Impact = null;
        float scroll = _timer * _flow;
        for (int c = 0; c <= Columns; c++)
        {
            float s = -1f + 2f * c / Columns;
            Vector2 start = _origin + side * Mathf.Clamp(s * halfStart, -left, right);
            Vector2 end = _origin + _dir * length + side * (s * _endWidth / 2f);
            Vector2 along = end - start;
            float full = along.magnitude;
            _reach[c] = full > 0f ? Walls.Cast(start, along / full, full) : 0f;
            if (c == Columns / 2 && _reach[c] < full - 0.01f)
                Impact = start + along.normalized * _reach[c];
        }
        for (int r = 0; r <= Rows; r++)
        {
            float f = r / (float)Rows;
            for (int c = 0; c <= Columns; c++)
            {
                float s = -1f + 2f * c / Columns;
                Vector2 start = _origin + side * Mathf.Clamp(s * halfStart, -left, right);
                Vector2 end = _origin + _dir * length + side * (s * _endWidth / 2f);
                Vector2 along = (end - start).normalized;
                float d = _reach[c] * f;
                Vector2 p = start + along * d;
                bool cut = _reach[c] < (end - start).magnitude - 0.01f;
                // Brighter along its edges so its shape reads clearly, and fading out at its end
                // unless it hit something there.
                float edge = Mathf.Lerp(0.45f, 1f, s * s * s * s);
                float ends = Mathf.Clamp01(f / 0.15f) * (cut ? 1f : Mathf.Clamp01((1f - f) / 0.4f));
                Color colour = new(1f, 1f, 1f, fade * edge * Mathf.Lerp(0.35f, 1f, ends) * (r == Rows && !cut ? 0f : 1f));
                // The texture's streaks run along u, heads first.
                Vector2 uv = new(d / 3.2f - scroll / 3.2f, s * (_startWidth + _endWidth) / 6f);
                int index = _mesh.Vertex(p, uv, colour);
                if (first < 0)
                    first = index;
            }
        }
        _mesh.Grid(first, Rows + 1, Columns + 1);
        _mesh.Apply();
    }
}
