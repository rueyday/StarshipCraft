using System.Collections.Generic;
using UnityEngine;

// The inside of a planet — its own scene, No Man's Sky-style: rolling ground,
// weather that owns the sky, and people (Settlement.cs).
//
// The map is a flat square that LOOPS on X and Z every PlanetDef.loopSize, and
// it has no edge to find:
//   - the height field is periodic, so its left side continues its right side
//   - ground is drawn as chunks in a grid that follows the camera, each slot
//     showing whichever chunk of the loop belongs there, so there are always
//     View chunks of world in every direction, wherever you stand
//   - the World shader curves the far ground down past the horizon
//   - things that exist once (towns, ships, beacons) are drawn at the copy
//     nearest the player: Nearest()
// Crossing the seam moves the player back one loop; everything in sight moves
// with them in the same step, so it can't be seen.
//
// Heights are metres above Center.y. 0 is the waterline (or lava, or ice) and
// also the lowest thing you can touch.
public class SurfaceWorld : MonoBehaviour
{
    public const float CloudTop = 650f; // climb above this to return to space

    const int Cells = 32;      // quads along a chunk's side
    const int View = 5;        // chunks drawn each way: ~5 km, just past the curved horizon
    const int PropView = 2;    // boulders are specks beyond this
    const int Side = View * 2 + 1;

    public Vector3 Center { get; private set; }
    public float Loop { get; private set; } // wrap period on X and Z
    public readonly List<Settlement> Towns = new List<Settlement>();
    public Settlement Capital => Towns.Count > 0 ? Towns[0] : null;

    WeatherKind kind;
    int seed, chunks, cells;   // chunks and cells per loop
    float chunk, cell, tile;   // metres per chunk, cell and texture repeat
    float[] h;                 // cells × cells, periodic
    Color[] tint;              // ground colour on the same grid
    bool wet;                  // has a liquid sheet at height 0
    Palette pal;

    struct Palette { public Color low, mid, high, steep, shore; public float peak; }

    class Slot { public int x = int.MinValue, z; public GameObject go, props; public MeshFilter ground, dressing; }
    Slot[] slots;
    MeshCollider[] walls;      // the 3 × 3 chunks under the player are solid
    int wallX = int.MinValue, wallZ;
    Mesh[] groundMesh, propMesh;
    Mesh sheetMesh;
    Transform sheet, bedrock;
    readonly Dictionary<Transform, Vector3> tracked = new Dictionary<Transform, Vector3>();
    readonly List<Transform> gone = new List<Transform>();

    public static SurfaceWorld Create(PlanetDef def, Vector3 center)
    {
        var go = new GameObject(def.name + " Surface");
        go.transform.position = center;
        var w = go.AddComponent<SurfaceWorld>();
        w.Center = center;
        w.Loop = Mathf.Max(2000f, def.loopSize);
        w.kind = def.weather;
        w.Build(def);

        GravityField.Sources.Add(new GravityField.Source
        {
            name = def.name,
            center = center,
            flat = true,
            groundY = center.y,
            regionRadius = w.Loop * 2f,
            g = def.gravity,
            bandInverts = def.invertBand,
            cloudBottom = 350f,
            cloudTop = CloudTop,
            radarColor = def.radarColor,
            weather = def.weather,
        });
        return w;
    }

    void Build(PlanetDef def)
    {
        // Same planet, same place: the seed is the name, not the clock.
        seed = 17;
        foreach (char ch in def.name) seed = (seed * 31 + ch) & 0xFFFF;

        chunks = Mathf.Max(4, Mathf.RoundToInt(Loop / 1000f));
        cells = chunks * Cells;
        chunk = Loop / chunks;
        cell = Loop / cells;
        tile = Loop / Mathf.Round(Loop / 220f); // whole repeats per loop: no texture seam
        wet = kind == WeatherKind.Cloud || kind == WeatherKind.Snow ||
              kind == WeatherKind.Ember || kind == WeatherKind.Aurora;
        pal = PaletteOf(def);
        groundMesh = new Mesh[chunks * chunks];
        propMesh = new Mesh[chunks * chunks];

        var rng = new System.Random(seed);
        ShapeLand();
        if (kind == WeatherKind.Quiet) Craters(rng);
        LevelLanding();
        PlaceTowns(rng);
        Paint();

        Material ground = Mat(WorldArt.RockTex(), Color.white, Color.black, 0.18f);
        BuildSheet(def);

        slots = new Slot[Side * Side];
        for (int i = 0; i < slots.Length; i++)
        {
            var s = slots[i] = new Slot { go = new GameObject("Ground"), props = new GameObject("Boulders") };
            s.go.transform.SetParent(transform, false);
            s.ground = s.go.AddComponent<MeshFilter>();
            var r = s.go.AddComponent<MeshRenderer>();
            r.sharedMaterial = ground;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            s.props.transform.SetParent(s.go.transform, false);
            s.dressing = s.props.AddComponent<MeshFilter>();
            s.props.AddComponent<MeshRenderer>().sharedMaterial = ground;
        }
        walls = new MeshCollider[9];
        for (int i = 0; i < walls.Length; i++)
        {
            var c = new GameObject("Solid ground");
            c.transform.SetParent(transform, false);
            walls[i] = c.AddComponent<MeshCollider>();
        }
        // Under everything: the liquid's surface, and a floor for ships too far
        // from the player to have real ground beneath them.
        var bed = new GameObject("Bedrock");
        bed.transform.SetParent(transform, false);
        var box = bed.AddComponent<BoxCollider>();
        box.size = new Vector3(Loop * 2f, 400f, Loop * 2f);
        box.center = Vector3.down * 200f;
        bedrock = bed.transform;

        Follow(Center, Center);
    }

    static Material Mat(Texture2D tex, Color tint, Color emission, float smooth)
    {
        var shader = Shader.Find("StarshipCraft/World");
        if (shader == null) return WorldArt.Surface(tex, tint, emission, 0.05f, smooth);
        string key = tex.name + tint + emission + smooth;
        Material m;
        if (mats.TryGetValue(key, out m) && m != null) return m;
        m = new Material(shader) { mainTexture = tex, color = tint };
        m.SetColor("_Emission", emission);
        m.SetFloat("_Glossiness", smooth);
        mats[key] = m;
        return m;
    }
    static readonly Dictionary<string, Material> mats = new Dictionary<string, Material>();

    static Color RGB(float r, float g, float b) => new Color(r, g, b, 1f);

    static Palette PaletteOf(PlanetDef def)
    {
        Color g = def.ground;
        switch (def.weather)
        {
            case WeatherKind.Dust: return new Palette { peak = 60f, low = RGB(0.5f, 0.36f, 0.2f), mid = g,
                high = RGB(0.8f, 0.63f, 0.38f), steep = RGB(0.42f, 0.28f, 0.16f), shore = g };
            case WeatherKind.Snow: return new Palette { peak = 85f, low = RGB(0.62f, 0.7f, 0.8f), mid = g,
                high = RGB(0.96f, 0.97f, 1f), steep = RGB(0.38f, 0.44f, 0.52f), shore = RGB(0.52f, 0.64f, 0.76f) };
            case WeatherKind.Cloud: return new Palette { peak = 70f, low = RGB(0.24f, 0.36f, 0.17f), mid = RGB(0.33f, 0.4f, 0.2f),
                high = RGB(0.5f, 0.47f, 0.36f), steep = RGB(0.34f, 0.29f, 0.23f), shore = RGB(0.52f, 0.46f, 0.32f) };
            case WeatherKind.Aurora: return new Palette { peak = 75f, low = RGB(0.12f, 0.3f, 0.3f), mid = g,
                high = RGB(0.4f, 0.55f, 0.56f), steep = RGB(0.2f, 0.25f, 0.3f),
                shore = KitMesh.Glow(RGB(0.25f, 0.8f, 0.66f), 0.35f) };
            case WeatherKind.Ember: return new Palette { peak = 85f, low = RGB(0.15f, 0.11f, 0.1f), mid = g,
                high = RGB(0.25f, 0.21f, 0.2f), steep = RGB(0.09f, 0.08f, 0.08f),
                shore = KitMesh.Glow(RGB(0.9f, 0.26f, 0.05f), 0.4f) };
            default: return new Palette { peak = 55f, low = RGB(0.09f, 0.09f, 0.1f), mid = g,
                high = RGB(0.24f, 0.23f, 0.25f), steep = RGB(0.17f, 0.17f, 0.19f), shore = g };
        }
    }

    // ── Shape ────────────────────────────────────────────────────────────────

    static int Wrap(int i, int n) { i %= n; return i < 0 ? i + n : i; }

    static float Smooth(float a, float b, float x)
    {
        x = Mathf.Clamp01((x - a) / (b - a));
        return x * x * (3f - 2f * x);
    }

    // One call per grid row, on every core: this is pure arithmetic on arrays,
    // and it all happens behind the entry whiteout. Browsers have no threads.
    void Rows(System.Action<int> row)
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        for (int z = 0; z < cells; z++) row(z);
#else
        System.Threading.Tasks.Parallel.For(0, cells, row);
#endif
    }

    // Ground colours for the whole loop, once the towns and roads are down.
    void Paint()
    {
        Color road = Settlement.Plaza(kind);
        tint = new Color[cells * cells];
        Rows(z =>
        {
            for (int x = 0; x < cells; x++) tint[z * cells + x] = Tint(x, z, H(x, z), Normal(x, z).y, road);
        });
    }

    // Slopes from the periodic grid: no lighting crease between chunks.
    Vector3 Normal(int x, int z)
        => new Vector3(H(x - 1, z) - H(x + 1, z), 2f * cell, H(x, z - 1) - H(x, z + 1)).normalized;

    void ShapeLand()
    {
        h = new float[cells * cells];
        int broadL = Mathf.Max(3, Mathf.RoundToInt(Loop / 1000f));
        // Whole waves per loop, so the dune field meets itself.
        int duneU = Mathf.RoundToInt(Loop / 300f), duneV = Mathf.RoundToInt(Loop / 700f);
        Rows(z =>
        {
            for (int x = 0; x < cells; x++)
            {
                float u = x / (float)cells, v = z / (float)cells;
                float broad = WorldArt.Fbm(u, v, broadL, seed, 4);
                float rough = WorldArt.Fbm(u, v, broadL * 5, seed + 9, 3);
                float hills = Smooth(0.45f, 0.78f, broad), y;
                switch (kind)
                {
                    case WeatherKind.Dust: // long windward backs, short slip faces
                    {
                        float s = duneU * u + duneV * v + 1.6f * WorldArt.Fbm(u, v, broadL * 2, seed + 5, 2);
                        s -= Mathf.Floor(s);
                        float crest = s < 0.7f ? Smooth(0f, 0.7f, s) : 1f - Smooth(0.7f, 1f, s);
                        y = 2f + hills * 40f + crest * 15f * (0.3f + rough);
                        break;
                    }
                    case WeatherKind.Quiet:
                        y = 16f + hills * 26f + rough * 6f;
                        break;
                    default: // land and basins either side of the waterline
                    {
                        float shore = broad - 0.41f;
                        float ridge = 1f - Mathf.Abs(rough * 2f - 1f);
                        y = shore < 0f ? shore * 70f
                          : shore * 45f + hills * (pal.peak * 0.45f + ridge * ridge * pal.peak * 0.4f);
                        break;
                    }
                }
                h[z * cells + x] = wet ? y : Mathf.Max(0f, y);
            }
        });
    }

    void Craters(System.Random rng)
    {
        int count = Mathf.RoundToInt(Loop * Loop / 900000f);
        for (int i = 0; i < count; i++)
        {
            float r = Mathf.Lerp(80f, 340f, Mathf.Pow((float)rng.NextDouble(), 2.2f));
            int cx = rng.Next(cells), cz = rng.Next(cells), reach = Mathf.CeilToInt(r * 1.8f / cell);
            for (int dz = -reach; dz <= reach; dz++)
                for (int dx = -reach; dx <= reach; dx++)
                {
                    float t = Mathf.Sqrt(dx * dx + dz * dz) * cell / r;
                    if (t > 1.8f) continue;
                    float lift = t < 1f ? t * t * 1.7f - 1f : 0.7f * (1f - Smooth(1f, 1.8f, t));
                    int k = Wrap(cz + dz, cells) * cells + Wrap(cx + dx, cells);
                    h[k] = Mathf.Max(0f, h[k] + lift * r * 0.09f);
                }
        }
    }

    // The middle of the map is where missions put things: gentle, and dry.
    void LevelLanding() => Level(Vector2.zero, 250f, 700f, 6f, 0.75f);

    void Level(Vector2 at, float inner, float outer, float height, float strength)
    {
        int reach = Mathf.CeilToInt(outer / cell);
        int cx = Mathf.RoundToInt(at.x / cell), cz = Mathf.RoundToInt(at.y / cell);
        for (int dz = -reach; dz <= reach; dz++)
            for (int dx = -reach; dx <= reach; dx++)
            {
                float d = (new Vector2(cx + dx, cz + dz) * cell - at).magnitude;
                float k = strength * (1f - Smooth(inner, outer, d));
                int i = Wrap(cz + dz, cells) * cells + Wrap(cx + dx, cells);
                h[i] = Mathf.Lerp(h[i], height, k);
            }
    }

    void PlaceTowns(System.Random rng)
    {
        Material mat = Mat(WorldArt.PlateTex(), Color.white, Color.black, 0.3f);
        int want = Mathf.Clamp(chunks, 4, 8);
        for (int tries = 0; Towns.Count < want && tries < 400; tries++)
        {
            bool capital = Towns.Count == 0;
            float radius = capital ? 230f : 95f + 50f * (float)rng.NextDouble();
            float ang = (float)rng.NextDouble() * Mathf.PI * 2f;
            Vector2 at = capital
                ? new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * 1050f // in sight of where you arrive
                : new Vector2((float)rng.NextDouble() - 0.5f, (float)rng.NextDouble() - 0.5f) * Loop;
            if (at.magnitude < 600f + radius) continue;
            bool clear = true;
            foreach (var t in Towns)
                if (Flat(at - t.Home).magnitude < t.Radius + radius + 450f) { clear = false; break; }
            if (!clear) continue;

            float ground = Mathf.Clamp(HeightAt(Center + new Vector3(at.x, 0f, at.y)), 5f, 24f);
            // Wide enough that whole grid cells are level under the outer wall.
            Level(at, radius + cell * 1.5f, radius + 240f, ground, 1f);
            Towns.Add(Settlement.Create(transform, kind, Towns.Count, at, radius, ground,
                                        seed * 101 + Towns.Count, mat));
        }
    }

    // ── Queries ──────────────────────────────────────────────────────────────

    // Shortest way between two canonical spots on the looping map.
    Vector2 Flat(Vector2 d) => new Vector2(d.x - Loop * Mathf.Round(d.x / Loop), d.y - Loop * Mathf.Round(d.y / Loop));

    // Ground (or liquid) height above Center.y under a world position.
    public float HeightAt(Vector3 world)
    {
        float fx = (world.x - Center.x) / cell, fz = (world.z - Center.z) / cell;
        int x = Mathf.FloorToInt(fx), z = Mathf.FloorToInt(fz);
        fx -= x; fz -= z;
        // Same diagonal split as the mesh, so this is exactly what you stand on.
        float a = H(x, z), b = H(x + 1, z), c = H(x, z + 1), d = H(x + 1, z + 1);
        float y = fx + fz <= 1f ? a + (b - a) * fx + (c - a) * fz
                                : d + (c - d) * (1f - fx) + (b - d) * (1f - fz);
        return Mathf.Max(0f, y);
    }

    float H(int x, int z) => h[Wrap(z, cells) * cells + Wrap(x, cells)];

    // Height above Center.y that clears the ground, and the roofs over a town.
    public float FloorAt(Vector3 world)
    {
        float y = HeightAt(world);
        var t = TownAt(world, 40f);
        return t != null ? Mathf.Max(y, t.Ground + Settlement.Roof) : y;
    }

    public Settlement TownAt(Vector3 world, float margin = 0f)
    {
        var p = new Vector2(world.x - Center.x, world.z - Center.z);
        foreach (var t in Towns) if (Flat(p - t.Home).magnitude < t.Radius + margin) return t;
        return null;
    }

    // Where a mission's surface offset really goes: up onto the terrain, and
    // out to the edge of town if it would have landed on someone's roof.
    public Vector3 Place(Vector3 offset)
    {
        Vector3 at = Center + offset;
        var t = TownAt(at, 50f);
        if (t != null)
        {
            Vector2 d = Flat(new Vector2(offset.x, offset.z) - t.Home);
            if (d.sqrMagnitude < 1f) d = Vector2.right;
            Vector2 edge = t.Home + d.normalized * (t.Radius + 60f);
            at = Center + new Vector3(edge.x, offset.y, edge.y);
        }
        at.y += HeightAt(at);
        return at;
    }

    // The copy of a looping position closest to `from`.
    public Vector3 Nearest(Vector3 p, Vector3 from)
    {
        p.x -= Loop * Mathf.Round((p.x - from.x) / Loop);
        p.z -= Loop * Mathf.Round((p.z - from.z) / Loop);
        return p;
    }

    // Keep a scene object (a beacon, a shrine) at its copy nearest the player.
    public void Track(Transform t) { if (t != null) tracked[t] = t.position; }

    // How far a position sits outside the wrap zone, as the shift that brings
    // it back in on the far side (zero when inside).
    public Vector3 WrapDelta(Vector3 pos) => Nearest(pos, Center) - pos;

    // ── Meshes, built the first time each chunk is seen ──────────────────────

    Mesh Ground(int cx, int cz)
    {
        int k = cz * chunks + cx;
        if (groundMesh[k] != null) return groundMesh[k];
        const int n = Cells + 1;
        var v = new Vector3[n * n];
        var nor = new Vector3[n * n];
        var uv = new Vector2[n * n];
        var col = new Color[n * n];
        for (int z = 0; z < n; z++)
            for (int x = 0; x < n; x++)
            {
                int i = z * n + x, gx = cx * Cells + x, gz = cz * Cells + z;
                float y = H(gx, gz);
                v[i] = new Vector3(x * cell, y, z * cell);
                nor[i] = Normal(gx, gz);
                uv[i] = new Vector2(gx, gz) * cell / tile;
                col[i] = tint[Wrap(gz, cells) * cells + Wrap(gx, cells)];
            }
        var t = new int[Cells * Cells * 6];
        int j = 0;
        for (int z = 0; z < Cells; z++)
            for (int x = 0; x < Cells; x++)
            {
                int a = z * n + x;
                t[j++] = a; t[j++] = a + n; t[j++] = a + 1;
                t[j++] = a + 1; t[j++] = a + n; t[j++] = a + n + 1;
            }
        var m = new Mesh { name = "Ground" };
        m.vertices = v; m.normals = nor; m.uv = uv; m.colors = col; m.triangles = t;
        Sink(m);
        groundMesh[k] = m;
        return m;
    }

    // The shader bends far geometry down; the culling bounds have to know.
    static void Sink(Mesh m)
    {
        m.RecalculateBounds();
        var b = m.bounds;
        b.Encapsulate(b.min + Vector3.down * 900f);
        m.bounds = b;
    }

    Color Tint(int gx, int gz, float y, float up, Color road)
    {
        float u = gx / (float)cells, v = gz / (float)cells;
        float patch = WorldArt.Fbm(u, v, chunks * 3, seed + 21, 3);
        float t = Mathf.Clamp01(y / pal.peak + (patch - 0.5f) * 0.7f);
        Color c = t < 0.4f ? Color.Lerp(pal.low, pal.mid, t / 0.4f) : Color.Lerp(pal.mid, pal.high, (t - 0.4f) / 0.6f);
        c = Color.Lerp(c, pal.steep, Smooth(0.975f, 0.9f, up));
        if (wet) c = Color.Lerp(pal.shore, c, Smooth(0.5f, 4f, y));

        // Trodden ground: the streets, and tracks from the capital outwards.
        if (Towns.Count == 0) return c;
        var p = new Vector2(gx, gz) * cell;
        float wear = 0f;
        for (int i = 0; i < Towns.Count; i++)
        {
            var town = Towns[i];
            float d = Flat(p - town.Home).magnitude;
            wear = Mathf.Max(wear, 1f - Smooth(town.Radius, town.Radius + 50f, d));
            if (i == 0 || y < 1f) continue;
            Vector2 a = Flat(p - Towns[0].Home), b = Flat(town.Home - Towns[0].Home);
            float along = Mathf.Clamp01(Vector2.Dot(a, b) / b.sqrMagnitude);
            wear = Mathf.Max(wear, 0.7f * (1f - Smooth(10f, 34f, (a - b * along).magnitude)));
        }
        return Color.Lerp(c, road, wear);
    }

    Mesh Props(int cx, int cz)
    {
        int k = cz * chunks + cx;
        if (propMesh[k] != null) return propMesh[k];
        var rng = new System.Random(seed * 7919 + k);
        var kit = new KitMesh(9f);
        int groups = 9;
        for (int g = 0; g < groups; g++)
        {
            float gx = (float)rng.NextDouble() * chunk, gz = (float)rng.NextDouble() * chunk;
            int n = 3 + rng.Next(6);
            for (int i = 0; i < n; i++)
            {
                float x = gx + ((float)rng.NextDouble() - 0.5f) * 130f, z = gz + ((float)rng.NextDouble() - 0.5f) * 130f;
                Vector3 world = Center + new Vector3(cx * chunk + x, 0f, cz * chunk + z);
                float y = HeightAt(world);
                if (wet && y < 1.5f || TownAt(world, 12f) != null) continue;
                Dress(kit, new Vector3(x, y, z), rng);
            }
        }
        var m = kit.Build("Boulders");
        Sink(m);
        propMesh[k] = m;
        return m;
    }

    // Nothing here is taller than a ship is long: dressing, not obstacles.
    void Dress(KitMesh kit, Vector3 at, System.Random rng)
    {
        float roll = (float)rng.NextDouble(), size = 1.5f + 6f * Mathf.Pow((float)rng.NextDouble(), 3f);
        float yaw = (float)rng.NextDouble() * 360f;
        var lean = new Vector3((float)rng.NextDouble() - 0.5f, 0f, (float)rng.NextDouble() - 0.5f) * size;
        Color stone = Color.Lerp(pal.steep, pal.mid, (float)rng.NextDouble() * 0.6f);
        stone.a = 1f;
        if (kind == WeatherKind.Snow && roll < 0.4f) // ice blades
            kit.Box(at, new Vector3(size * 0.5f, size * 1.7f, size * 0.4f), yaw,
                    KitMesh.Glow(RGB(0.6f, 0.82f, 0.97f), 0.12f), 0.15f, lean);
        else if (kind == WeatherKind.Cloud && roll < 0.65f) // scrub and low trees
        {
            Color leaf = Color.Lerp(RGB(0.14f, 0.27f, 0.11f), RGB(0.3f, 0.4f, 0.15f), (float)rng.NextDouble());
            float tall = 3f + size;
            kit.Cyl(at, 0.4f, 0.3f, tall * 0.4f, 5, RGB(0.25f, 0.18f, 0.12f));
            kit.Cyl(at + Vector3.up * tall * 0.3f, tall * 0.42f, 0.1f, tall, 6, leaf, yaw);
        }
        else if (kind == WeatherKind.Aurora && roll < 0.6f) // singing crystal
            kit.Cyl(at, size * 0.4f, size * 0.12f, size * 1.6f, 5, KitMesh.Glow(RGB(0.35f, 0.95f, 0.78f), 0.55f), yaw);
        else if (kind == WeatherKind.Ember && roll < 0.2f) // vents, still cooling
        {
            kit.Cyl(at, size, size * 0.55f, size * 0.7f, 7, stone, yaw);
            kit.Cyl(at + Vector3.up * size * 0.7f, size * 0.42f, size * 0.42f, 0.3f, 7,
                    KitMesh.Glow(RGB(1f, 0.35f, 0.07f), 0.9f), yaw);
        }
        else kit.Rock(at, size, rng, stone);
    }

    // One disc under the whole view: water, ice, lava, or (dry worlds) the
    // haze-coloured ground beyond the last chunk.
    void BuildSheet(PlanetDef def)
    {
        const int rings = 40, segs = 64;
        var v = new Vector3[(rings + 1) * segs];
        var uv = new Vector2[v.Length];
        var nor = new Vector3[v.Length];
        for (int j = 0; j <= rings; j++)
        {
            float r = 9000f * Mathf.Pow(j / (float)rings, 1.5f);
            for (int i = 0; i < segs; i++)
            {
                float a = i / (float)segs * Mathf.PI * 2f;
                int k = j * segs + i;
                v[k] = new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r);
                uv[k] = new Vector2(v[k].x, v[k].z) / tile;
                nor[k] = Vector3.up;
            }
        }
        var t = new int[rings * segs * 6];
        int n = 0;
        for (int j = 0; j < rings; j++)
            for (int i = 0; i < segs; i++)
            {
                int a = j * segs + i, b = j * segs + (i + 1) % segs, c = a + segs, d = b + segs;
                t[n++] = a; t[n++] = b; t[n++] = c;
                t[n++] = b; t[n++] = d; t[n++] = c;
            }
        sheetMesh = new Mesh { name = "Sheet", vertices = v, normals = nor, uv = uv, triangles = t };
        sheetMesh.bounds = new Bounds(Vector3.down * 900f, new Vector3(18000f, 2000f, 18000f));

        Color tint = def.ground, glow = Color.black;
        float smooth = 0.15f;
        switch (kind)
        {
            case WeatherKind.Cloud:  tint = RGB(0.1f, 0.3f, 0.45f);  glow = RGB(0.01f, 0.05f, 0.09f); smooth = 0.9f; break;
            case WeatherKind.Snow:   tint = RGB(0.62f, 0.78f, 0.92f); glow = RGB(0.05f, 0.1f, 0.15f); smooth = 0.93f; break;
            case WeatherKind.Ember:  tint = RGB(0.3f, 0.09f, 0.03f); glow = RGB(1.7f, 0.55f, 0.1f);   smooth = 0.6f; break;
            case WeatherKind.Aurora: tint = RGB(0.1f, 0.4f, 0.4f);   glow = RGB(0.12f, 0.5f, 0.42f);  smooth = 0.9f; break;
        }
        var go = new GameObject("Sheet");
        go.transform.SetParent(transform, false);
        go.AddComponent<MeshFilter>().sharedMesh = sheetMesh;
        var r2 = go.AddComponent<MeshRenderer>();
        r2.sharedMaterial = Mat(WorldArt.RockTex(), tint, glow, smooth);
        r2.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        sheet = go.transform;
    }

    // ── Following the player ─────────────────────────────────────────────────

    // Draw around `eye`, be solid around `body`.
    void Follow(Vector3 eye, Vector3 body)
    {
        int ex = Mathf.FloorToInt((eye.x - Center.x) / chunk), ez = Mathf.FloorToInt((eye.z - Center.z) / chunk);
        for (int z = ez - View; z <= ez + View; z++)
            for (int x = ex - View; x <= ex + View; x++)
            {
                // Toroidal slots: only the row that scrolled into view changes.
                var s = slots[Wrap(z, Side) * Side + Wrap(x, Side)];
                bool near = Mathf.Abs(x - ex) <= PropView && Mathf.Abs(z - ez) <= PropView;
                if (s.x != x || s.z != z)
                {
                    s.x = x; s.z = z;
                    s.go.transform.localPosition = new Vector3(x * chunk, 0f, z * chunk);
                    s.ground.sharedMesh = Ground(Wrap(x, chunks), Wrap(z, chunks));
                    s.dressing.sharedMesh = null;
                }
                if (near && s.dressing.sharedMesh == null)
                    s.dressing.sharedMesh = Props(Wrap(x, chunks), Wrap(z, chunks));
                if (s.props.activeSelf != near) s.props.SetActive(near);
            }

        int bx = Mathf.FloorToInt((body.x - Center.x) / chunk), bz = Mathf.FloorToInt((body.z - Center.z) / chunk);
        if (bx != wallX || bz != wallZ)
        {
            wallX = bx; wallZ = bz;
            for (int z = bz - 1; z <= bz + 1; z++)
                for (int x = bx - 1; x <= bx + 1; x++)
                {
                    var w = walls[Wrap(z, 3) * 3 + Wrap(x, 3)];
                    w.transform.localPosition = new Vector3(x * chunk, 0f, z * chunk);
                    var m = Ground(Wrap(x, chunks), Wrap(z, chunks));
                    if (w.sharedMesh != m) w.sharedMesh = m;
                }
            bedrock.localPosition = new Vector3(bx * chunk, 0f, bz * chunk);
        }

        // Whole texture repeats at a time, so the water doesn't slide with you.
        sheet.localPosition = new Vector3(Mathf.Round((eye.x - Center.x) / tile) * tile, wet ? 0f : -4f,
                                          Mathf.Round((eye.z - Center.z) / tile) * tile);

        foreach (var t in Towns)
            t.transform.position = Nearest(Center + new Vector3(t.Home.x, t.Ground, t.Home.y), body);
        foreach (var kv in tracked)
            if (kv.Key != null) kv.Key.position = Nearest(kv.Value, body);
            else gone.Add(kv.Key);
        foreach (var t in gone) tracked.Remove(t);
        gone.Clear();
    }

    void LateUpdate()
    {
        var gm = GameManager.Instance;
        var cam = Camera.main;
        if (gm == null || cam == null) return;
        Vector3 body = gm.PlayerShip != null ? gm.PlayerShip.transform.position : cam.transform.position;
        Follow(gm.MapOpen ? body : cam.transform.position, body);
    }

    void FixedUpdate()
    {
        var gm = GameManager.Instance;
        if (gm == null || gm.PlayerShip == null) return;
        var me = gm.PlayerShip;

        Vector3 lap = WrapDelta(me.transform.position);
        if (lap != Vector3.zero)
        {
            ShiftAll(gm, lap);
            var cam = Camera.main;
            Follow(cam != null ? cam.transform.position : me.transform.position, me.transform.position);
        }

        foreach (var ship in gm.Ships)
        {
            if (ship == null) continue;
            // Everyone else flies at their copy nearest the player, so a chase
            // over the seam is just a chase.
            if (ship != me)
            {
                Vector3 shift = Nearest(ship.transform.position, me.transform.position) - ship.transform.position;
                if (shift != Vector3.zero) Move(ship, shift);
            }
            // Turbo can outrun the collision step, and distant ships have only
            // bedrock below them: never leave anyone under the hill.
            if (ship.Body == null || ship.Body.isKinematic) continue;
            float under = Center.y + HeightAt(ship.transform.position) - ship.transform.position.y;
            if (under < 2f) continue;
            Move(ship, Vector3.up * (under + 2f));
            Vector3 vel = ship.Body.velocity;
            vel.y = Mathf.Max(0f, vel.y);
            ship.Body.velocity = vel;
        }
    }

    static void Move(Ship ship, Vector3 shift)
    {
        ship.transform.position += shift;
        if (ship.Body != null) ship.Body.position = ship.transform.position;
    }

    static ParticleSystem.Particle[] motes = new ParticleSystem.Particle[1024];

    // One lap, all at once: ships, bolts, pods, camera, even the snow in the air.
    void ShiftAll(GameManager gm, Vector3 shift)
    {
        foreach (var ship in gm.Ships) if (ship != null) Move(ship, shift);
        foreach (var b in Bullet.Live) if (b != null) b.Shift(shift);
        foreach (var s in Salvage.Live) if (s != null) s.transform.position += shift;
        if (Camera.main != null) Camera.main.transform.position += shift;
        foreach (var ps in FindObjectsOfType<ParticleSystem>())
        {
            if (ps.main.simulationSpace != ParticleSystemSimulationSpace.World) continue;
            int n = ps.particleCount;
            if (n == 0) continue;
            if (motes.Length < n) motes = new ParticleSystem.Particle[n * 2];
            n = ps.GetParticles(motes);
            for (int i = 0; i < n; i++) motes[i].position += shift;
            ps.SetParticles(motes, n);
        }
    }

    void OnDestroy()
    {
        foreach (var m in groundMesh) if (m != null) Destroy(m);
        foreach (var m in propMesh) if (m != null) Destroy(m);
        if (sheetMesh != null) Destroy(sheetMesh);
    }
}
