using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Object = UnityEngine.Object;
using Random = UnityEngine.Random;

namespace DrifterCrest;

/// <summary>
/// Where the wind is drawn: on Hornet's own layer and order, just in front of her. Things in the
/// scene on the same layer and order are drawn by how close they are, so anything in front of
/// Hornet, such as the frames of some doorways, is in front of her wind too.
/// </summary>
internal static class WindLayer
{
    internal static int Layer { get; private set; }

    internal static int Order { get; private set; }

    /// <summary>Takes the layer from Hornet. Runs every time a save is loaded.</summary>
    internal static void Find(HeroController hc)
    {
        if (hc.TryGetComponent(out MeshRenderer hero))
        {
            Layer = hero.sortingLayerID;
            Order = hero.sortingOrder;
        }
    }

    /// <summary>How far from the camera the wind is: a little in front of Hornet.</summary>
    internal static float Z => HeroController.instance ? HeroController.instance.transform.position.z - 0.01f : -0.02f;

    /// <summary>The layer drawn last of all, for wind that blows over everything.</summary>
    internal static int TopLayer
    {
        get
        {
            SortingLayer[] layers = SortingLayer.layers;
            int top = 0, value = int.MinValue;
            foreach (SortingLayer layer in layers)
            {
                if (layer.value > value)
                {
                    value = layer.value;
                    top = layer.id;
                }
            }
            return top;
        }
    }
}

/// <summary>Where walls, floors and ceilings are, so that the wind stops at them.</summary>
internal static class Walls
{
    /// <summary>The terrain layers that the hero's own checks use.</summary>
    internal const int TerrainMask = 8448;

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
/// The clouds of air that the game's updrafts in the Far Fields are drawn with: its own
/// "updraft_tiled" texture, a column of soft clouds down the middle of u that repeats along v.
/// The updrafts show it twice, the second time fainter, mirrored and moving slower, so that the
/// clouds' shapes keep changing as they rise. The mod's wind does the same.
/// </summary>
internal static class WindCloud
{
    private const string VanillaName = "updraft_tiled", FallbackName = "wind_cloud";

    /// <summary>How far from the middle of u the texture's clouds are drawn to, either side.</summary>
    private const float Spread = 0.25f;

    /// <summary>How much of the texture's length a unit of air covers. The updrafts use 0.05.</summary>
    internal const float PerUnit = 0.06f;

    /// <summary>The two layers: how strong each is, whether it's mirrored, how fast it moves, and where it starts.</summary>
    internal static readonly (float Alpha, float Mirror, float Speed, float Offset)[] Layers =
    [
        (1f, 1f, 1f, 0f),
        (0.45f, -1f, 0.4f, 0.37f),
    ];

    private static Texture2D? _texture;
    private static Material? _material;

    /// <summary>Where across the clouds <paramref name="across"/>, from -1 to 1, is for a layer.</summary>
    internal static float U(float across, int layer) => 0.5f + across * Spread * Layers[layer].Mirror;

    /// <summary>
    /// Where along the clouds a point <paramref name="along"/> units along the wind is, once the
    /// wind has blown <paramref name="blown"/> units.
    /// </summary>
    /// <param name="perUnit">How much of the texture's length a unit covers, if not <see cref="PerUnit"/>.</param>
    internal static float V(float along, float blown, int layer, float perUnit = PerUnit) =>
        (along - blown * Layers[layer].Speed) * perUnit + Layers[layer].Offset;

    internal static Material Material
    {
        get
        {
            if (!_texture)
            {
                _texture = FindTexture(VanillaName);
                if (!_texture)
                {
                    DrifterCrestPlugin.Log.LogWarning($"Couldn't find the game's {VanillaName} texture, so the wind uses the mod's own.");
                    _texture = Art.LoadTexture(FallbackName);
                    _texture.wrapModeU = TextureWrapMode.Clamp;
                    _texture.wrapModeV = TextureWrapMode.Repeat;
                }
            }
            if (!_material)
                _material = new Material(Shader.Find("Sprites/Default")) { name = "Drifter Wind Cloud" };
            if (_material!.mainTexture != _texture)
                _material.mainTexture = _texture;
            return _material;
        }
    }

    /// <summary>
    /// One of the game's textures, by name. The ones the wind uses are in bundles that the HUD
    /// or Hornet need, so they're always loaded, though the textures themselves are only in
    /// memory where something uses them, such as the Far Fields.
    /// </summary>
    internal static Texture2D? FindTexture(string name)
    {
        Texture2D? texture = Resources.FindObjectsOfTypeAll<Texture2D>().FirstOrDefault(t => t.name == name);
        if (texture)
            return texture;
        string suffix = "/" + name + ".png";
        foreach (AssetBundle bundle in AssetBundle.GetAllLoadedAssetBundles())
        {
            if (!bundle || bundle.isStreamedSceneAssetBundle)
                continue;
            string[] names;
            try
            {
                names = bundle.GetAllAssetNames();
            }
            catch (Exception)
            {
                continue;
            }
            string? path = Array.Find(names, n => n.EndsWith(suffix));
            if (path != null && bundle.LoadAsset<Texture2D>(path) is Texture2D found && found)
                return found;
        }
        return null;
    }
}

/// <summary>
/// A mesh painted with clouds of air, built again every frame. The wind's shapes are drawn with
/// these, so that they can be cut off where they meet terrain.
/// </summary>
internal sealed class WindMesh
{

    private readonly List<Vector3> _vertices = [];
    private readonly List<Vector2> _uvs = [];
    private readonly List<Color> _colours = [];
    private readonly List<int> _triangles = [];
    private readonly Mesh _mesh;
    private readonly MeshRenderer _renderer;
    private readonly bool _overAll;
    private float _z = -0.02f;

    internal GameObject GameObject { get; }

    /// <param name="overAll">Drawn over everything, instead of just in front of Hornet.</param>
    internal WindMesh(string name, bool overAll = false)
    {
        _overAll = overAll;
        GameObject = new GameObject(name);
        Object.DontDestroyOnLoad(GameObject);
        _mesh = new Mesh { name = name };
        _mesh.MarkDynamic();
        GameObject.AddComponent<MeshFilter>().sharedMesh = _mesh;
        _renderer = GameObject.AddComponent<MeshRenderer>();
        _renderer.sharedMaterial = WindCloud.Material;
        Layer();
    }

    private void Layer()
    {
        if (_overAll)
        {
            _renderer.sortingLayerID = WindLayer.TopLayer;
            _renderer.sortingOrder = 30000;
        }
        else
        {
            _renderer.sortingLayerID = WindLayer.Layer;
            _renderer.sortingOrder = WindLayer.Order;
        }
    }

    internal void Clear()
    {
        _z = _overAll ? -0.02f : WindLayer.Z;
        _vertices.Clear();
        _uvs.Clear();
        _colours.Clear();
        _triangles.Clear();
    }

    internal int Vertex(Vector2 position, Vector2 uv, Color colour)
    {
        _vertices.Add(new Vector3(position.x, position.y, _z));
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
        _renderer.sharedMaterial = WindCloud.Material;
        // Hornet's layer can change between saves.
        Layer();
    }

    internal void Show(bool visible)
    {
        // Already gone when the game shuts down.
        if (GameObject)
            GameObject.SetActive(visible);
    }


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
        Vector3 centred = (Vector3)position - t.rotation * Vector3.Scale(sprite.bounds.center, t.localScale);
        centred.z = WindLayer.Z - 0.005f;
        t.position = centred;
    }

    internal void Hide()
    {
        foreach (SpriteRenderer ring in _rings)
            ring.enabled = false;
    }

    internal void Destroy() => Object.Destroy(_root);
}

/// <summary>
/// A rushing cylinder of air: a blast shooting down from Hornet, a gust spreading along the floor
/// or an updraft. It's drawn like the game's updrafts, clouds of air rushing along it, with a
/// ragged end that keeps changing. Each strip of it stops at the first terrain in its way, and
/// rings of air travel along it to show that it's round.
/// </summary>
internal sealed class WindColumn : MonoBehaviour
{
    private const int Columns = 16, Rows = 16, MaxRings = 4;

    private static readonly List<WindColumn> _pool = [];

    /// <summary>How many strips across a side that's open to the air fades out over.</summary>
    private const float SoftStrips = 4f;

    private readonly float[] _reach = new float[Columns + 1];
    private readonly float[] _tops = new float[Columns + 1];
    private readonly float[] _ends = new float[Columns + 1];
    private readonly bool[] _cut = new bool[Columns + 1];
    private readonly Vector2[] _starts = new Vector2[Columns + 1];
    private readonly Vector2[] _alongs = new Vector2[Columns + 1];
    private WindMesh _mesh = null!;
    private AirRings _airRings = null!;
    private Transform? _follow;
    private Vector2 _origin, _offset, _dir;
    private float _timer, _duration, _length, _width, _flow, _alpha, _shoot, _core, _seed, _wispsOwed;
    private int _rings;
    private bool _wisps;

    /// <summary>How long it reaches, for one that grows as it goes, such as a gust following something.</summary>
    internal float Length
    {
        set => _length = value;
    }

    /// <summary>
    /// How much of the texture's length a unit of the column covers: more than the game's
    /// updrafts, which are much longer, so that even a short blast shows a few clouds.
    /// </summary>
    private const float PerUnit = 0.2f;

    /// <param name="origin">The middle of the column's start.</param>
    /// <param name="direction">Which way the air rushes.</param>
    /// <param name="follow">Keeps the column's start where it is from this, if given.</param>
    /// <param name="flow">How fast the clouds move along it, in units a second.</param>
    /// <param name="shoot">Seconds that the column takes to reach its full length.</param>
    /// <param name="rings">How many rings of air travel along it, up to 4.</param>
    /// <param name="core">How strong its middle is, compared with its sides. Low for air rushing round something.</param>
    /// <param name="wisps">Whether wisps of air drift off its ends, like off the ends of the game's updrafts.</param>
    internal static WindColumn Play(Vector2 origin, Vector2 direction, float width, float length, float duration,
        float flow, float alpha = 1f, float shoot = 0.06f, Transform? follow = null, int rings = 0, float core = 0.7f,
        bool wisps = false)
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
        column._core = core;
        column._wisps = wisps;
        column._wispsOwed = 0f;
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
        if (_wisps)
            Wisps();
    }

    private void OnDestroy()
    {
        _mesh?.Destroy();
        _airRings?.Destroy();
    }

    /// <summary>
    /// Wisps of air drifting off it while it blows: carried on out of its ragged far end, unless
    /// that's against something, trailing behind at its start, and all along it, so that as its
    /// clouds fade away they leave one trail of wisps behind rather than two separate groups.
    /// </summary>
    private void Wisps()
    {
        float t = _timer / _duration;
        if (t > 0.9f)
            return;
        _wispsOwed += Time.deltaTime * WindWisps.PerUnitWidth * _width;
        int count = Mathf.FloorToInt(_wispsOwed);
        _wispsOwed -= count;
        float length = Mathf.Min(_width * 1.1f, 3f);
        for (int i = 0; i < count; i++)
        {
            int c = Random.Range(Columns / 8, Columns - Columns / 8 + 1);
            Vector2 along = _alongs[c];
            // Along its length, carried with it, and more of them as its clouds fade.
            int body = t < 0.5f ? 1 : 2;
            for (int b = 0; b < body; b++)
            {
                int k = Random.Range(Columns / 8, Columns - Columns / 8 + 1);
                WindWisps.Emit(_starts[k] + _alongs[k] * (_ends[k] * Random.Range(0.15f, 0.65f)), _alongs[k],
                    _flow * 0.2f, _width * 0.55f, length * 0.9f, 0.8f);
            }
            if (t > 0.7f)
                continue;
            // The start, drifting slowly after the rest.
            WindWisps.Emit(_starts[c] + along * (_tops[c] + length * 0.2f), along, _flow * 0.08f, _width * 0.5f, length * 0.7f, 0.7f);
            if (!_cut[c])
                // From where the clouds start to fade out, which is 55-85% of the way along.
                WindWisps.Emit(_starts[c] + along * (_ends[c] * Random.Range(0.6f, 0.8f)), along, _flow * 0.3f, _width * 0.6f, length, 1f);
        }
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

        // Where each strip along it starts and which way it goes, and how far it gets before
        // the first terrain in its way.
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

        // Its corners are rounded: each strip starts a little later and ends a little sooner the
        // nearer it is to a side, on a curve. A strip that hits something stops flat against it.
        for (int c = 0; c <= Columns; c++)
        {
            float a = Mathf.Abs(-1f + 2f * c / Columns);
            float round = half * (1f - Mathf.Sqrt(Mathf.Max(0f, 1f - a * a)));
            _cut[c] = _reach[c] < length - 0.05f;
            _tops[c] = Mathf.Min(round * 0.45f, _reach[c]);
            _ends[c] = _cut[c] ? _reach[c] : Mathf.Max(_tops[c], Mathf.Min(_reach[c], length - Mathf.Min(round * 0.9f, length * 0.4f)));
        }

        float blown = _timer * _flow * Settings.CloudSpeed.Value;
        float opacity = fade * Settings.CloudOpacity.Value;

        _mesh.Clear();
        for (int layer = 0; layer < WindCloud.Layers.Length; layer++)
        {
            int first = -1;
            for (int r = 0; r <= Rows; r++)
            {
                float f = r / (float)Rows;
                for (int c = 0; c <= Columns; c++)
                {
                    float s = -1f + 2f * c / Columns;
                    float d = Mathf.Lerp(_tops[c], _ends[c], f);
                    // Soft at its sides, and a little stronger towards them, where there's more
                    // air to see through, so it reads as round.
                    float a = Mathf.Abs(s);
                    float sides = Mathf.Lerp(_core, 1f, a * a) * (1f - Mathf.SmoothStep(0f, 1f, (a - 0.7f) / 0.3f));
                    // Its end is ragged and changes all the time, unless it hit something there.
                    float ragged = 0.55f + 0.3f * Mathf.PerlinNoise(_seed + s * 1.6f, _timer * 2.4f);
                    float end = _cut[c] ? 1f : 1f - Mathf.SmoothStep(0f, 1f, (f - ragged) / (1.02f - ragged));
                    // Its start is soft and ragged too.
                    float soft = 0.1f + 0.15f * Mathf.PerlinNoise(_seed + 7f + s * 1.9f, _timer * 2.4f);
                    float start = Mathf.SmoothStep(0f, 1f, f / soft);
                    float alpha = opacity * WindCloud.Layers[layer].Alpha * sides * end * start * Open(c, d);
                    // Across, the clouds wrap round the cylinder, bunching up towards its edges.
                    float around = Mathf.Asin(Mathf.Clamp(s, -1f, 1f)) / (Mathf.PI / 2f);
                    Vector2 uv = new(WindCloud.U(around, layer), WindCloud.V(-d, -blown, layer, PerUnit) + _seed);
                    int index = _mesh.Vertex(_starts[c] + _alongs[c] * d, uv, new Color(1f, 1f, 1f, Mathf.Clamp01(alpha)));
                    if (first < 0)
                        first = index;
                }
            }
            _mesh.Grid(first, Rows + 1, Columns + 1);
        }
        _mesh.Apply();

        DrawRings(fade, side);
    }

    /// <summary>
    /// How much of a point <paramref name="d"/> along strip <paramref name="c"/> shows, by how
    /// near it is to a strip that has already stopped there. Where a floor cuts some strips
    /// short and the rest carry on past it, this softens the side that's left open, which would
    /// otherwise be a hard edge.
    /// </summary>
    private float Open(int c, float d)
    {
        float nearest = SoftStrips;
        for (int j = 0; j <= Columns; j++)
        {
            float apart = Mathf.Abs(j - c);
            if (apart < nearest && (d > _ends[j] + 0.02f || d < _tops[j] - 0.02f))
                nearest = apart;
        }
        return Mathf.SmoothStep(0f, 1f, (nearest - 0.5f) / (SoftStrips - 0.5f));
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

/// <summary>
/// A ring of clouds of air spinning round a point: the wind of a spinning attack, or the wind
/// gathering in. It grows or shrinks from one radius to another as it fades, and each part of it
/// stops at walls between it and its middle.
/// </summary>
internal sealed class WindRing : MonoBehaviour
{
    private const int Segments = 48, Bands = 4;

    private static readonly List<WindRing> _pool = [];

    private readonly float[] _walls = new float[Segments + 1];
    private WindMesh _mesh = null!;
    private Transform? _follow;
    private Vector2 _centre, _offset;
    private float _timer, _duration, _from, _to, _thickness, _spin, _alpha, _seed;

    /// <param name="from">Its radius at first.</param>
    /// <param name="to">Its radius once it's gone. It gets there mostly as it fades.</param>
    /// <param name="thickness">How thick the ring is, from its inside to its outside.</param>
    /// <param name="spin">Turns a second: positive anticlockwise, negative clockwise.</param>
    /// <param name="follow">Keeps its middle where it is from this, if given.</param>
    internal static WindRing Play(Vector2 centre, float from, float to, float thickness, float duration, float spin,
        float alpha = 1f, Transform? follow = null)
    {
        WindRing ring = Get();
        ring._follow = follow;
        ring._offset = follow ? centre - (Vector2)follow!.position : Vector2.zero;
        ring._centre = centre;
        ring._from = from;
        ring._to = to;
        ring._thickness = thickness;
        ring._duration = Mathf.Max(duration, 0.02f);
        ring._spin = spin;
        ring._alpha = alpha;
        ring._seed = Random.Range(0f, 100f);
        ring._timer = 0f;
        ring.gameObject.SetActive(true);
        ring._mesh.Show(true);
        ring.Draw();
        return ring;
    }

    private static WindRing Get()
    {
        _pool.RemoveAll(r => !r);
        foreach (WindRing r in _pool)
            if (!r.gameObject.activeSelf)
                return r;
        GameObject go = new("Drifter Wind Ring");
        DontDestroyOnLoad(go);
        WindRing created = go.AddComponent<WindRing>();
        created._mesh = new WindMesh("Drifter Wind Ring Mesh");
        _pool.Add(created);
        return created;
    }

    private void LateUpdate()
    {
        _timer += Time.deltaTime;
        if (_timer >= _duration)
        {
            _mesh.Show(false);
            gameObject.SetActive(false);
            return;
        }
        Draw();
    }

    private void OnDestroy() => _mesh?.Destroy();

    private void Draw()
    {
        if (_follow)
            _centre = (Vector2)_follow!.position + _offset;
        float t = _timer / _duration;
        float radius = Mathf.Lerp(_from, _to, Mathf.SmoothStep(0f, 1f, t));
        // Thicker as it spreads out and fades away.
        float thickness = _thickness * (1f + 0.6f * t);
        float fade = _alpha * Settings.CloudOpacity.Value
            * Mathf.Clamp01(t / 0.1f) * (1f - Mathf.SmoothStep(0f, 1f, (t - 0.3f) / 0.7f));
        float turned = _timer * _spin * Settings.CloudSpeed.Value;
        float outside = radius + thickness / 2f;

        bool inside = Walls.Inside(_centre);
        for (int s = 0; s <= Segments; s++)
        {
            float angle = 2f * Mathf.PI * s / Segments;
            _walls[s] = inside ? 0f : Walls.Cast(_centre, new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)), outside);
        }

        _mesh.Clear();
        for (int layer = 0; layer < WindCloud.Layers.Length; layer++)
        {
            int first = -1;
            for (int b = 0; b <= Bands; b++)
            {
                float k = b / (float)Bands;
                // Soft at its inside and outside edges.
                float profile = Mathf.Sin(Mathf.PI * k);
                for (int s = 0; s <= Segments; s++)
                {
                    float angle = 2f * Mathf.PI * s / Segments;
                    Vector2 dir = new(Mathf.Cos(angle), Mathf.Sin(angle));
                    // Lumpy and always changing, not a perfect circle. Uses the direction rather
                    // than the angle so that it joins up where it starts.
                    float lump = Mathf.PerlinNoise(_seed + dir.x * 1.3f + _timer * 1.5f, _seed + dir.y * 1.3f);
                    float r = radius + (k - 0.5f) * thickness + (lump - 0.5f) * thickness * 0.5f;
                    float alpha = fade * profile * Mathf.Lerp(0.55f, 1.15f, lump) * WindCloud.Layers[layer].Alpha;
                    if (r > _walls[s])
                    {
                        r = _walls[s];
                        alpha = 0f;
                    }
                    // Along the clouds is round the ring, one lap of the texture a lap of it, so
                    // that it meets itself without a seam.
                    Vector2 uv = new(WindCloud.U(k * 1.8f - 0.9f, layer),
                        s / (float)Segments - turned * WindCloud.Layers[layer].Speed + WindCloud.Layers[layer].Offset + _seed);
                    int index = _mesh.Vertex(_centre + dir * r, uv, new Color(1f, 1f, 1f, Mathf.Clamp01(alpha)));
                    if (first < 0)
                        first = index;
                }
            }
            _mesh.Grid(first, Bands + 1, Segments + 1);
        }
        _mesh.Apply();
    }
}

/// <summary>
/// Wisps of air, the ones that drift off the ends of the game's updrafts in the Far Fields: its
/// own wispy smoke, one of five shapes each, drawn out along the way they drift. One shared,
/// world-space particle system draws them all.
/// </summary>
internal static class WindWisps
{
    private const string TextureName = "wispy_smoke_particle_effect";
    private const int Frames = 5;

    /// <summary>How many wisps leave each end a second, for each unit wide the wind is.</summary>
    internal const float PerUnitWidth = 14f;

    private static ParticleSystem? _system;
    private static bool _missing;

    private static ParticleSystem? System
    {
        get
        {
            if (_system || _missing)
                return _system;
            Texture2D? texture = WindCloud.FindTexture(TextureName);
            if (!texture)
            {
                _missing = true;
                DrifterCrestPlugin.Log.LogWarning($"Couldn't find the game's {TextureName} texture, so the wind has no wisps.");
                return null;
            }
            _system = Create(texture!);
            return _system;
        }
    }

    /// <param name="direction">Which way it drifts. It's drawn out along that.</param>
    /// <param name="width">How wide it is, across the way it drifts.</param>
    /// <param name="length">How long it is, along the way it drifts.</param>
    internal static void Emit(Vector2 position, Vector2 direction, float speed, float width, float length, float alpha)
    {
        ParticleSystem? system = System;
        if (!system || Walls.Inside(position))
            return;
        Vector2 dir = direction.normalized;
        // The picture's shapes are wide, so lying along the way it drifts they're drawn out into
        // long tongues, as the game's are.
        float rotation = WindFx.Facing(dir) + Random.Range(-8f, 8f);
        system!.Emit(
            new ParticleSystem.EmitParams
            {
                position = new Vector3(position.x, position.y, WindLayer.Z),
                velocity = dir * speed * Random.Range(0.7f, 1.3f),
                startSize3D = new Vector3(length * Random.Range(0.8f, 1.3f), width * Random.Range(0.8f, 1.25f), 1f),
                startLifetime = Random.Range(0.35f, 0.6f),
                rotation = rotation,
                startColor = new Color(1f, 1f, 1f, Mathf.Clamp01(alpha * Settings.CloudOpacity.Value)),
            },
            count: 1);
    }

    private static ParticleSystem Create(Texture2D texture)
    {
        ParticleSystem ps = WindFx.Create("Drifter Wind Wisps", texture);

        // Each is one of the texture's shapes, picked at random, for its whole life.
        ParticleSystem.TextureSheetAnimationModule sheet = ps.textureSheetAnimation;
        sheet.enabled = true;
        sheet.mode = ParticleSystemAnimationMode.Grid;
        sheet.numTilesX = 1;
        sheet.numTilesY = Frames;
        sheet.animation = ParticleSystemAnimationType.WholeSheet;
        sheet.frameOverTime = new ParticleSystem.MinMaxCurve(0f, 0.999f);

        // Fading in and out softly, and spreading out as they go.
        Gradient fade = new();
        fade.SetKeys(
            [new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f)],
            [new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.25f), new GradientAlphaKey(0f, 1f)]);
        ParticleSystem.ColorOverLifetimeModule colour = ps.colorOverLifetime;
        colour.color = fade;
        ParticleSystem.SizeOverLifetimeModule size = ps.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.85f, 1f, 1.3f));

        // Gone as soon as they reach walls, floors or ceilings, which they'd otherwise be drawn
        // over. Their collision radius reaches out most of their length, so they go before
        // their ends get into the terrain.
        ParticleSystem.CollisionModule collision = ps.collision;
        collision.enabled = true;
        collision.type = ParticleSystemCollisionType.World;
        collision.mode = ParticleSystemCollisionMode.Collision2D;
        collision.collidesWith = Walls.TerrainMask;
        collision.quality = ParticleSystemCollisionQuality.High;
        collision.radiusScale = 0.35f;
        collision.lifetimeLoss = 1f;
        collision.bounce = 0f;
        collision.dampen = 1f;
        collision.enableDynamicColliders = false;
        return ps;
    }
}
