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

    const int Quads = 32;      // quads along a chunk's side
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
    float sheetTile;           // and per repeat of the liquid, which the sheet moves by
    float[] h;                 // cells × cells, periodic
    Color32[] tint;            // ground colour on the same grid, worked out when first asked for
    byte[] worn8;              // how trodden it is, 0-255: streets and roads
    bool wet;                  // has a liquid sheet at height 0
    Color shore;               // the waterline's own colour
    float peak;                // how tall this world's ordinary hills are
    Biome[] biomes;
    public List<Region> Regions { get; private set; }
    public readonly List<Site> Sites = new List<Site>();
    public Railway Rail { get; private set; }
    public Lodes Lodes { get; internal set; } // outcrops to mine

    class Slot { public int x = int.MinValue, z; public GameObject go, props; public MeshFilter ground, dressing; }
    Slot[] slots;
    MeshCollider[] walls;      // the 3 × 3 chunks under the player are solid
    int wallX = int.MinValue, wallZ, wallsLeft;
    Mesh[] groundMesh, propMesh;
    Mesh sheetMesh;
    Transform sheet, bedrock;
    readonly Dictionary<Transform, Vector3> tracked = new Dictionary<Transform, Vector3>();
    readonly List<Transform> gone = new List<Transform>();

    public static SurfaceWorld Begin(PlanetDef def, Vector3 center)
    {
        var go = new GameObject(def.name + " Surface");
        go.transform.position = center;
        var w = go.AddComponent<SurfaceWorld>();
        w.Center = center;
        w.Loop = Mathf.Max(2000f, def.loopSize);
        w.kind = def.weather;
        w.def = def;
        w.building = w.Build(def);
        return w;
    }

    // A world is a third of a second of work. Begin + Step spreads it over the
    // descent so the ship on screen never freezes; Open puts it into play.
    // Create does the lot at once.
    public static SurfaceWorld Create(PlanetDef def, Vector3 center)
    {
        var w = Begin(def, center);
        w.Open();
        return w;
    }

    PlanetDef def;
    System.Collections.IEnumerator building;
    bool open;

    // Do one piece of the work; false when there is none left.
    public bool Step()
    {
        if (building != null && !building.MoveNext()) building = null;
        return building != null;
    }

    public void Open()
    {
        while (Step()) { }
        open = true;
        GravityField.Sources.Add(new GravityField.Source
        {
            name = def.name,
            center = Center,
            flat = true,
            groundY = Center.y,
            regionRadius = Loop * 2f,
            g = def.gravity,
            bandInverts = def.invertBand,
            cloudBottom = 350f,
            cloudTop = CloudTop,
            radarColor = def.radarColor,
            weather = def.weather,
        });

        // The jump gate hangs just outside the capital, off to one side of the
        // way down, looking across at the towers.
        Vector2 home = GateHome, out2 = (home - capitalAt).normalized;
        Vector3 at = new Vector3(home.x, 0f, home.y), aside = new Vector3(out2.x, 0f, out2.y);
        at.y = HeightAt(Center + at) + 85f;
        Gate = Gate.Create(transform, Center + at, Quaternion.LookRotation(Quaternion.Euler(0f, 36f, 0f) * -aside), 36f);
        Track(Gate.transform);
        if (!Settlement.Ruined(kind)) Folk = Townsfolk.Create(this, kind);
        Jobs = Jobs.Create(this, def);
        City = CityLife.Create(this, def);
        Fauna = Wildlife.Create(this, kind);
        Verge = Undergrowth.Create(this);
        Finds = Explorer.Create(this, def);
        Race = Race.Create(this, def);
    }

    public Wildlife Fauna { get; private set; } // null on the silenced worlds
    public Undergrowth Verge { get; private set; }
    public Explorer Finds { get; private set; }
    public Race Race { get; private set; }     // null on a world without a course

    public CityLife City { get; private set; }

    public Jobs Jobs { get; private set; }

    public Townsfolk Folk { get; private set; } // null on the silenced worlds
    public WeatherKind Kind => kind;

    public static Material Plated => Mat(WorldArt.PlateTex(), Color.white, Color.black, 0.4f); // ship decks (Interior)
    // Untextured, for people and bikes: the vertex colours do the work.
    public static Material Plain => Mat(Texture2D.whiteTexture, Color.white, Color.black, 0.52f);
    // The same for people: cloth and skin (second UV) dull, plate not.
    static Material worn;
    public static Material Worn
    {
        get
        {
            if (worn != null) return worn;
            worn = new Material(Plain) { name = "Worn" };
            worn.SetFloat("_Cloth", 0.68f);
            return worn;
        }
    }

    // Loose rock and crystal (Lodes): the grain of the ground, but it takes a shine.
    public static Material Outcrop => Mat(WorldArt.RockTex(), Color.white, Color.black, 0.4f);

    public Gate Gate { get; private set; }
    Vector2 GateHome => capitalAt + Turn(-capitalAt.normalized, 75f) * 420f;

    // Where ships come out of the clouds: nose down, the city dead ahead.
    public void Arrival(out Vector3 start, out Vector3 city)
    {
        city = Capital != null ? new Vector3(Capital.Home.x, Capital.Ground, Capital.Home.y) : Vector3.forward * 400f;
        Vector3 flat = new Vector3(city.x, 0f, city.z);
        start = flat - flat.normalized * 330f + Vector3.up * (CloudTop - 10f);
    }

    System.Collections.IEnumerator Build(PlanetDef def)
    {
        // Same planet, same place: the seed is the name, not the clock.
        seed = 17;
        foreach (char ch in def.name) seed = (seed * 31 + ch) & 0xFFFF;

        chunks = Mathf.Max(4, Mathf.RoundToInt(Loop / 1000f));
        cells = chunks * Quads;
        chunk = Loop / chunks;
        cell = Loop / cells;
        tile = Loop / Mathf.Round(Loop / 220f); // whole repeats per loop: no texture seam
        sheetTile = Flows ? Loop / Mathf.Round(Loop / 900f) : tile; // broad, so no pattern shows from the air
        wet = kind == WeatherKind.Cloud || kind == WeatherKind.Snow ||
              kind == WeatherKind.Ember || kind == WeatherKind.Aurora;
        biomes = Biomes.Of(kind, def.ground);
        Relief();
        groundMesh = new Mesh[chunks * chunks];
        propMesh = new Mesh[chunks * chunks];
        stem = new List<Vector4>[chunks * chunks];
        plants = new List<Plant>[chunks * chunks];
        felled = new List<Vector3>[chunks * chunks];

        var rng = new System.Random(seed);
        Material ground = Mat(WorldArt.RockTex(), Color.white, Color.black, 0.18f, kind == WeatherKind.Quiet ? 0.35f : 1f);
        ground.SetFloat("_Wash", kind == WeatherKind.Cloud || kind == WeatherKind.Aurora ? 1f : 0f);
        yield return null;
        WorldArt.PlateTex();
        yield return null;
        if (Flows) WorldArt.WaveTex();
        yield return null;
        float ang = (float)rng.NextDouble() * Mathf.PI * 2f;
        capitalAt = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * 1050f; // in sight of where you arrive
        Regions = Biomes.Lay(kind, def.ground, Loop, capitalAt, new System.Random(seed + 5));
        foreach (var _ in Rows(Survey(), cells / CoarseField.Stride, 2)) yield return null;
        foreach (var _ in Rows(Rivers(), cells, 8)) yield return null;
        foreach (var _ in Rows(ShapeLand(), cells, 4)) yield return null;
        fRiver = fWild = fBroad = fCrest = fRange = fWarp = fAmp = fLift = fRough = fFang = fSteps = null;
        if (kind == WeatherKind.Quiet) foreach (var _ in Craters(rng)) yield return null;
        LevelLanding();
        foreach (var _ in PlaceCities(rng)) yield return null;
        foreach (var _ in LayRails()) yield return null;
        foreach (var _ in PlaceVillages(rng)) yield return null;
        foreach (var _ in PlaceLandmarks(rng, ground)) yield return null;
        foreach (var _ in PlaceSites(rng)) yield return null;
        foreach (var _ in Lodes.Lay(this, kind, capitalAt, new System.Random(seed * 13 + 101))) yield return null;
        river = wild = null;
        Index();
        yield return null;
        tint = new Color32[cells * cells];
        worn8 = new byte[cells * cells];
        foreach (var _ in PaintRoads()) yield return null;
        BuildSheet(def);
        yield return null;
        Vector3 start, city;
        Arrival(out start, out city);
        int ax = Mathf.FloorToInt(start.x / chunk), az = Mathf.FloorToInt(start.z / chunk);
        for (int z = az - View; z <= az + View; z++)
            for (int x = ax - View; x <= ax + View; x++)
            {
                Ground(Wrap(x, chunks), Wrap(z, chunks));
                yield return null;
                if (Mathf.Abs(x - ax) > PropView || Mathf.Abs(z - az) > PropView) continue;
                Props(Wrap(x, chunks), Wrap(z, chunks));
                yield return null;
            }
        // Whatever the way down looks at; the rest goes up as you travel (Stream).
        foreach (var site in Sites)
        {
            if (Flat(site.Home - capitalAt).magnitude > 1900f) continue;
            var job = site.Raise();
            while (job.MoveNext()) yield return null;
        }
        foreach (var t in Towns)
        {
            if (Flat(t.Home - capitalAt).magnitude > 1900f) continue;
            var job = t.Raise();
            while (job.MoveNext()) yield return null;
        }

        if (!Settlement.Ruined(kind)) foreach (var _ in Townsfolk.Warm(kind)) yield return null;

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
        box.size = new Vector3(40000f, 400f, 40000f);
        box.center = Vector3.down * 200f;
        bedrock = bed.transform;

        yield return null;
        Follow(Center + start, Center + start);
    }

    static Material Mat(Texture2D tex, Color tint, Color emission, float smooth, float strata = 0f)
    {
        var shader = Shader.Find("StarshipCraft/World");
        if (shader == null) return WorldArt.Surface(tex, tint, emission, 0.05f, smooth);
        string key = tex.name + tint + emission + smooth + "/" + strata;
        Material m;
        if (mats.TryGetValue(key, out m) && m != null) return m;
        m = new Material(shader) { mainTexture = tex, color = tint };
        m.SetColor("_Emission", emission);
        m.SetFloat("_Glossiness", smooth);
        m.SetFloat("_Strata", strata);
        mats[key] = m;
        return m;
    }
    Material Liquid(Color tint, Color glow, float smooth)
    {
        string key = "liquid" + kind;
        Material m;
        if (mats.TryGetValue(key, out m) && m != null) return m;
        m = new Material(Shader.Find("StarshipCraft/Liquid")) { mainTexture = WorldArt.RockTex(), color = tint };
        m.SetTexture("_Waves", WorldArt.WaveTex());
        m.SetColor("_Emission", glow);
        m.SetFloat("_Glossiness", smooth);
        m.SetFloat("_Lava", kind == WeatherKind.Ember ? 1f : 0f);
        return mats[key] = m;
    }
    static readonly Dictionary<string, Material> mats = new Dictionary<string, Material>();

    static Color RGB(float r, float g, float b) => new Color(r, g, b, 1f);

    void Relief()
    {
        switch (kind)
        {
            case WeatherKind.Dust:   peak = 60f; shore = biomes[0].mid; break;
            case WeatherKind.Snow:   peak = 85f; shore = RGB(0.52f, 0.64f, 0.76f); break;
            case WeatherKind.Cloud:  peak = 70f; shore = RGB(0.52f, 0.46f, 0.32f); break;
            case WeatherKind.Aurora: peak = 75f; shore = KitMesh.Glow(RGB(0.25f, 0.8f, 0.66f), 0.35f); break;
            case WeatherKind.Ember:  peak = 85f; shore = KitMesh.Glow(RGB(0.9f, 0.26f, 0.05f), 0.4f); break;
            default:                 peak = 55f; shore = biomes[0].mid; break;
        }
    }

    // ── Shape ────────────────────────────────────────────────────────────────

    static int Wrap(int i, int n) { i %= n; return i < 0 ? i + n : i; }

    static float Smooth(float a, float b, float x)
    {
        x = Mathf.Clamp01((x - a) / (b - a));
        return x * x * (3f - 2f * x);
    }

    // One call per row, on every core: this is pure arithmetic on arrays.
    // Browsers have no threads, so there it goes `few` rows at a time.
    System.Collections.IEnumerable Rows(System.Action<int> row, int count, int few)
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        for (int z = 0; z < count; z++)
        {
            row(z);
            if (z % few == few - 1) yield return null;
        }
#else
        for (int z = 0; z < count; z += 48)
        {
            System.Threading.Tasks.Parallel.For(z, Mathf.Min(z + 48, count), row);
            yield return null;
        }
#endif
    }

    // Slopes from the periodic grid: no lighting crease between chunks.
    Vector3 Normal(int x, int z)
        => new Vector3(H(x - 1, z) - H(x + 1, z), 2f * cell, H(x, z - 1) - H(x, z + 1)).normalized;

    // Two fields drive the big country. `river` is zero along the line of every
    // canyon and `wild` says how much of a place is mesa: outside it the land
    // rolls, inside it the ground stands a hundred metres and more higher and the
    // rivers have cut it to the bone. Both are periodic like everything else, and
    // both are thrown away once the ground and its landmarks are placed.
    float[] river, wild;
    Vector2 capitalAt;

    // Everything about the land that changes slowly, at one sample in sixteen.
    CoarseField fRiver, fWild, fBroad, fCrest, fRange, fWarp, fAmp, fLift, fRough, fFang, fSteps;
    CoarseField[] share;       // how much of each biome a place is; kept, for painting and planting
    byte[] regionOf;           // index into Regions, on the coarse grid

    System.Action<int> Survey()
    {
        const int S = CoarseField.Stride;
        fRiver = new CoarseField(cells); fWild = new CoarseField(cells); fBroad = new CoarseField(cells);
        fCrest = new CoarseField(cells); fRange = new CoarseField(cells); fWarp = new CoarseField(cells);
        fAmp = new CoarseField(cells); fLift = new CoarseField(cells); fRough = new CoarseField(cells);
        fFang = new CoarseField(cells); fSteps = new CoarseField(cells);
        share = new CoarseField[Biomes.Count];
        for (int b = 0; b < share.Length; b++) share[b] = new CoarseField(cells);
        int n = fRiver.n;
        regionOf = new byte[n * n];

        int winding = Mathf.Max(3, Mathf.RoundToInt(Loop / 1150f)), wilds = Mathf.Max(2, Mathf.RoundToInt(Loop / 2600f));
        int broadL = Mathf.Max(3, Mathf.RoundToInt(Loop / 1000f)), rangeL = Mathf.Max(2, Mathf.RoundToInt(Loop / 3200f));
        int plots = Mathf.RoundToInt(Mathf.Sqrt(Regions.Count));
        float plot = Loop / plots;
        int border = Mathf.Max(3, Mathf.RoundToInt(Loop / 1700f));
        // Always some canyon in sight past the capital, as you come down.
        Vector2 sight = capitalAt + capitalAt.normalized * 1950f;
        return z =>
        {
            float[] riverN = Noise(0, z, n, winding, 61, 2), wildN = Noise(1, z, n, wilds, 77, 3), broadN = Noise(2, z, n, broadL, 0, 4);
            float[] crestN = Noise(3, z, n, broadL * 2, 151, 3), rangeN = Noise(4, z, n, rangeL, 131, 2);
            float[] eastN = Noise(5, z, n, border, 201, 3), northN = Noise(6, z, n, border, 233, 3);
            float[] warpN = kind == WeatherKind.Dust ? Noise(7, z, n, broadL * 2, 5, 2) : null;
            for (int x = 0; x < n; x++)
            {
                int i = z * n + x;
                var p = new Vector2(x, z) * (cell * S);
                fRiver.v[i] = riverN[x] - 0.5f;
                float w = Smooth(0.47f, 0.55f, wildN[x]);
                w = Mathf.Max(w, 1f - Smooth(700f, 1150f, Flat(p - sight).magnitude));
                w *= Smooth(800f, 1250f, Flat(p).magnitude) * Smooth(760f, 1050f, Flat(p - capitalAt).magnitude);
                fWild.v[i] = w;
                fBroad.v[i] = broadN[x];
                fCrest.v[i] = crestN[x];
                fRange.v[i] = Smooth(0.52f, 0.68f, rangeN[x]) *
                              Smooth(900f, 1700f, Flat(p).magnitude) * Smooth(900f, 1700f, Flat(p - capitalAt).magnitude);
                if (kind == WeatherKind.Dust) fWarp.v[i] = warpN[x];

                // Whose country this is: the nearest middle, with a wandering border.
                var q = p + new Vector2(eastN[x] - 0.5f, northN[x] - 0.5f) * 3400f;
                float d0 = 1e9f, d1 = 1e9f, d2 = 1e9f, d3 = 1e9f, least = 1e9f;
                // Regions sit on a jittered grid (Biomes.Lay): only the nine round here can win.
                int gx = Mathf.RoundToInt((q.x - capitalAt.x) / plot), gz = Mathf.RoundToInt((q.y - capitalAt.y) / plot);
                for (int near = 0; near < 9; near++)
                {
                    int r = Wrap(gz + near / 3 - 1, plots) * plots + Wrap(gx + near % 3 - 1, plots);
                    float d = Flat(q - Regions[r].Home).magnitude;
                    if (d < least) { least = d; regionOf[i] = (byte)r; }
                    switch (Regions[r].Kind)
                    {
                        case 0: d0 = Mathf.Min(d0, d); break;
                        case 1: d1 = Mathf.Min(d1, d); break;
                        case 2: d2 = Mathf.Min(d2, d); break;
                        default: d3 = Mathf.Min(d3, d); break;
                    }
                }
                d0 = Near(d0 - least); d1 = Near(d1 - least); d2 = Near(d2 - least); d3 = Near(d3 - least);
                float sum = d0 + d1 + d2 + d3;
                for (int b = 0; b < Biomes.Count; b++)
                {
                    float k = (b == 0 ? d0 : b == 1 ? d1 : b == 2 ? d2 : d3) / sum;
                    var o = biomes[b];
                    share[b].v[i] = k;
                    fAmp.v[i] += k * o.amp; fLift.v[i] += k * o.lift; fRough.v[i] += k * o.rough;
                    fFang.v[i] += k * o.fang; fSteps.v[i] += k * o.steps;
                }
            }
        };
    }

    // Biomes run into each other over a few hundred metres.
    static float Near(float behind) { float k = Mathf.Max(0f, 1f - behind / 520f); return k * k; }

    int CoarseAt(Vector2 at)
    {
        int n = share[0].n;
        float step = cell * CoarseField.Stride;
        return Wrap(Mathf.RoundToInt(at.y / step), n) * n + Wrap(Mathf.RoundToInt(at.x / step), n);
    }

    public Region RegionAt(Vector3 world)
        => Regions[regionOf[CoarseAt(new Vector2(world.x - Center.x, world.z - Center.z))]];

    // The kind of land at a spot; `roll` (0-1) picks among neighbours where two meet.
    public Biome BiomeAt(Vector3 world, float roll = 0.5f)
    {
        int i = CoarseAt(new Vector2(world.x - Center.x, world.z - Center.z));
        for (int b = 0; b < Biomes.Count; b++)
        {
            roll -= share[b].v[i];
            if (roll <= 0f) return biomes[b];
        }
        return biomes[0];
    }

    // Each core keeps its own scratch rows.
    [System.ThreadStatic] static float[][] lines;
    float[] Line(int i, CoarseField f, int z)
    {
        if (lines == null) lines = new float[12][];
        if (lines[i] == null || lines[i].Length != cells) lines[i] = new float[cells];
        f.Row(z, lines[i]);
        return lines[i];
    }

    // One row of noise into a scratch row of this core's own.
    [System.ThreadStatic] static float[][] noises;
    float[] Noise(int i, int z, int n, int lattice, int salt, int oct)
    {
        if (noises == null) noises = new float[9][];
        if (noises[i] == null || noises[i].Length < n) noises[i] = new float[n];
        WorldArt.FbmRow(z, n, 0, n, lattice, seed + salt, oct, noises[i]);
        return noises[i];
    }

    System.Action<int> Rivers()
    {
        river = new float[cells * cells];
        wild = new float[cells * cells];
        return z =>
        {
            float[] r = Line(0, fRiver, z), w = Line(1, fWild, z);
            for (int x = 0; x < cells; x++)
            {
                river[z * cells + x] = r[x];
                wild[z * cells + x] = Mathf.Clamp01(w[x]);
            }
        };
    }

    float River(int x, int z) => river[Wrap(z, cells) * cells + Wrap(x, cells)];

    // Which way is across the canyon here, as steepness per metre.
    Vector2 RiverSlope(int x, int z)
        => new Vector2(River(x + 1, z) - River(x - 1, z), River(x, z + 1) - River(x, z - 1)) / (2f * cell);

    // Metres to the middle of the nearest canyon. Dividing by the slope is what
    // keeps them all one width, however lazily the noise crosses zero.
    float RiverDistance(int x, int z) => Mathf.Abs(River(x, z)) / Mathf.Max(RiverSlope(x, z).magnitude, 0.00025f);

    // How far the mesas stand up, and how low the canyon floors lie: under the
    // waterline is a river, or on Emberfall a river of fire.
    void Country(out float mesa, out float floor, out float peaks)
    {
        switch (kind)
        {
            case WeatherKind.Dust:   mesa = 165f; floor = 4f;  peaks = 90f;  break;
            case WeatherKind.Snow:   mesa = 135f; floor = 6f;  peaks = 260f; break;
            case WeatherKind.Cloud:  mesa = 125f; floor = -7f; peaks = 210f; break;
            case WeatherKind.Ember:  mesa = 145f; floor = -6f; peaks = 230f; break;
            case WeatherKind.Aurora: mesa = 120f; floor = 5f;  peaks = 190f; break;
            default:                 mesa = 95f;  floor = 3f;  peaks = 70f;  break;
        }
    }

    System.Action<int> ShapeLand()
    {
        h = new float[cells * cells];
        int fine = Mathf.Max(3, Mathf.RoundToInt(Loop / 1000f)) * 5;
        // Whole waves per loop, so the dune field meets itself.
        int duneU = Mathf.RoundToInt(Loop / 300f), duneV = Mathf.RoundToInt(Loop / 700f);
        float mesa, floor, peaks;
        Country(out mesa, out floor, out peaks);
        return z =>
        {
            float[] broadR = Line(0, fBroad, z), crestR = Line(1, fCrest, z), rangeR = Line(2, fRange, z);
            float[] amp = Line(3, fAmp, z), lift = Line(4, fLift, z), lump = Line(5, fRough, z);
            float[] fang = Line(6, fFang, z), steps = Line(7, fSteps, z);
            float[] warp = kind == WeatherKind.Dust ? Line(8, fWarp, z) : null, roughR = Noise(8, z, cells, fine, 9, 3);
            for (int x = 0; x < cells; x++)
            {
                float u = x / (float)cells, v = z / (float)cells;
                float broad = broadR[x];
                float rough = roughR[x];
                float hills = Smooth(0.45f, 0.78f, broad), y;
                switch (kind)
                {
                    case WeatherKind.Dust: // long windward backs, short slip faces
                    {
                        float s = duneU * u + duneV * v + 1.6f * warp[x];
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
                        float bank = broad - 0.41f;
                        float ridge = 1f - Mathf.Abs(rough * 2f - 1f);
                        y = bank < 0f ? bank * 70f
                          : bank * 45f + hills * (peak * 0.45f + ridge * ridge * peak * 0.4f);
                        break;
                    }
                }
                // What this region makes of it.
                y = y * amp[x] + lift[x] + (rough - 0.5f) * 2f * lump[x];
                if (fang[x] > 0.1f)
                {
                    float blade = 1f - Mathf.Abs(rough * 2f - 1f);
                    blade *= blade;
                    y += fang[x] * blade * blade * blade * (0.4f + broad);
                }
                if (steps[x] > 0.01f)
                {
                    const float Step = 15f;
                    float t = y / Step, whole = Mathf.Floor(t);
                    y = Mathf.Lerp(y, (whole + Smooth(0.62f, 1f, t - whole)) * Step, steps[x]);
                }

                int i = z * cells + x;
                float w = wild[i];
                // Mountain ranges where it isn't canyon country: sharp crests, broad feet.
                float range = Mathf.Max(0f, rangeR[x]) * (1f - w);
                if (range > 0f)
                {
                    float crest = 1f - Mathf.Abs(crestR[x] * 2f - 1f);
                    y += range * peaks * (0.25f + crest * crest * crest) * 0.85f;
                }

                if (w > 0f)
                {
                    // Flat-topped, stepped once on the way down, level at the bottom.
                    float d = RiverDistance(x, z);
                    float top = mesa * (0.82f + 0.36f * rough) + Mathf.Max(0f, y) * 0.35f;
                    float wall = 0.62f * Smooth(58f, 112f, d) + 0.38f * Smooth(120f, 190f, d);
                    y = Mathf.Lerp(y, Mathf.Lerp(floor + rough * 4f, top, wall), w);
                }
                h[i] = wet ? y : Mathf.Max(0f, y);
            }
        };
    }

    System.Collections.IEnumerable Craters(System.Random rng)
    {
        int count = Mathf.RoundToInt(Loop * Loop / 900000f);
        for (int i = 0; i < count; i++)
        {
            if (i % 24 == 23) yield return null;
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

    float Wild(Vector2 at) => wild[Wrap(Mathf.RoundToInt(at.y / cell), cells) * cells + Wrap(Mathf.RoundToInt(at.x / cell), cells)];
    public float Land(Vector2 at) => HeightAt(Center + new Vector3(at.x, 0f, at.y));

    bool Clear(Vector2 at, float radius, float gap)
    {
        if (Flat(at).magnitude < 600f + radius) return false; // the landing ground
        foreach (var t in Towns)
            if (Flat(at - t.Home).magnitude < t.Radius + radius + gap) return false;
        foreach (var s in Sites)
            if (Flat(at - s.Home).magnitude < s.Radius + radius + 190f) return false; // its pad fades out over 170 m
        if (Rail != null) // the line and its pylons
            for (int i = 0; i < 9; i++)
                if (deck[CoarseAt(at + (i == 0 ? Vector2.zero : Turn(Vector2.up, i * 45f) * radius))] > 0f) return false;
        return true;
    }

    // Dry, open, and nowhere near a canyon or a mountainside.
    bool Open(Vector2 at, float radius, float highest)
    {
        if (Land(at) > highest) return false;
        for (int i = 0; i < 8; i++)
        {
            Vector2 p = at + Turn(Vector2.up, i * 45f) * radius;
            if (Wild(p) > 0.1f || Land(p) > highest + 25f) return false;
        }
        return Wild(at) <= 0.1f;
    }

    // The capital and the districts grown up round it, the other great cities a
    // long way off, then towns on the open ground.
    System.Collections.IEnumerable PlaceCities(System.Random rng)
    {
        float ground = Mathf.Clamp(Land(capitalAt), 5f, 24f);
        Level(capitalAt, 640f, 900f, ground, 1f);
        Found(Settlement.Rank.Capital, capitalAt, 230f, ground);
        yield return null;
        // One gap in the ring of districts: the jump gate stands in it (see Open).
        Vector2 aside = Turn(-capitalAt.normalized, 75f);
        for (int i = 1; i < 6; i++)
            Found(Settlement.Rank.District, capitalAt + Turn(aside, i * 60f) * (400f + 25f * (float)rng.NextDouble()),
                  132f + 22f * (float)rng.NextDouble(), ground);

        float area = Loop * Loop / 1000000f; // square kilometres
        if (!Settlement.Ruined(kind)) PlaceTether(rng);
        yield return null;
        int cities = Mathf.Clamp(Mathf.RoundToInt(area / 230f), 2, 6);
        float apart = Loop * (cities > 4 ? 0.27f : 0.33f);
        var homes = new List<Vector2> { capitalAt };
        for (int tries = 0; cities > 0 && tries < 6000; tries++)
        {
            if (tries % 60 == 59) { yield return null; apart *= 0.985f; }
            Vector2 at = Anywhere(rng);
            bool crowded = false;
            foreach (var home in homes) if (Flat(at - home).magnitude < apart) { crowded = true; break; }
            if (crowded || !Clear(at, 520f, 500f) || !Open(at, 420f, 60f)) continue;
            ground = Mathf.Clamp(Land(at), 6f, 34f);
            Level(at, 560f, 860f, ground, 1f);
            Found(Settlement.Rank.City, at, 190f + 25f * (float)rng.NextDouble(), ground);
            float turn = (float)rng.NextDouble() * 360f;
            int suburbs = 3 + rng.Next(3);
            for (int i = 0; i < suburbs; i++)
                Found(Settlement.Rank.District, at + Turn(Vector2.up, turn + i * 360f / suburbs) * (355f + 25f * (float)rng.NextDouble()),
                      112f + 24f * (float)rng.NextDouble(), ground);
            homes.Add(at);
            cities--;
            yield return null;
        }

        int towns = Mathf.Clamp(Mathf.RoundToInt(area / 26f), 12, 48);
        for (int tries = 0; towns > 0 && tries < 4000; tries++)
        {
            if (tries % 60 == 59) yield return null;
            Vector2 at = Anywhere(rng);
            float radius = 115f + 80f * (float)rng.NextDouble();
            if (Wild(at) > 0.1f || Land(at) > 60f || !Clear(at, radius, 420f)) continue;
            ground = Mathf.Clamp(Land(at), 5f, 30f);
            // Wide enough that whole grid cells are level under the outer wall.
            Level(at, radius + cell * 1.5f, radius + 240f, ground, 1f);
            Found(Settlement.Rank.Town, at, radius, ground);
            towns--;
            yield return null;
        }
    }

    // Anywhere at all: on the mesas, down in the canyons.
    System.Collections.IEnumerable PlaceVillages(System.Random rng)
    {
        float ground;
        int villages = Mathf.Clamp(Mathf.RoundToInt(Loop * Loop / 9000000f), 30, 150);
        for (int tries = 0; villages > 0 && tries < 4000; tries++)
        {
            if (tries % 60 == 59) yield return null;
            Vector2 at = Anywhere(rng);
            float radius = 52f + 24f * (float)rng.NextDouble();
            if (!Clear(at, radius, 340f)) continue;
            if (Wild(at) > 0.1f) // on the canyon floor or well back from the edge, never filling one in
            {
                float d = RiverDistance(Mathf.RoundToInt(at.x / cell), Mathf.RoundToInt(at.y / cell));
                if (d > 25f && d < 330f) continue;
            }
            ground = Mathf.Max(5f, Land(at));
            Level(at, radius + cell * 1.5f, radius + 130f, ground, 1f);
            Found(Settlement.Rank.Village, at, radius, ground);
            villages--;
            if (villages % 4 == 0) yield return null;
        }
    }

    Vector2 Anywhere(System.Random rng) => new Vector2((float)rng.NextDouble() - 0.5f, (float)rng.NextDouble() - 0.5f) * Loop;

    static Vector2 Turn(Vector2 v, float deg)
    {
        Vector3 t = Quaternion.Euler(0f, deg, 0f) * new Vector3(v.x, 0f, v.y);
        return new Vector2(t.x, t.z);
    }

    void Found(Settlement.Rank rank, Vector2 at, float radius, float ground)
    {
        at = Flat(at);
        bool named = rank != Settlement.Rank.District && rank != Settlement.Rank.Village;
        Towns.Add(Settlement.Create(transform, kind, rank, named ? namedTowns++ : 0, at, radius, ground, seed * 101 + Towns.Count,
                                    Mat(WorldArt.PlateTex(), Color.white, Color.black, 0.3f)));
    }

    int namedTowns;

    // ── The railway ──────────────────────────────────────────────────────────

    float[] deck; // height of the line where it passes, on the coarse grid; 0 elsewhere

    System.Collections.IEnumerable LayRails()
    {
        var plan = Railway.Create(this, kind, seed * 7 + 3);
        foreach (var _ in plan.Survey()) yield return null;
        deck = new float[share[0].v.Length];
        plan.Claim((at, y) =>
        {
            float step = cell * CoarseField.Stride;
            for (int dz = -1; dz <= 1; dz++)
                for (int dx = -1; dx <= 1; dx++)
                {
                    int i = CoarseAt(at + new Vector2(dx, dz) * step * 0.5f);
                    deck[i] = Mathf.Max(deck[i], y);
                }
        });
        Rail = plan;
        yield return null;
    }

    // Under or beside the line.
    public bool OnRail(Vector3 world) => Rail != null && deck[CoarseAt(new Vector2(world.x - Center.x, world.z - Center.z))] > 0f;

    // ── Sites ────────────────────────────────────────────────────────────────

    // One per living world, in sight of the capital: the cable to orbit.
    void PlaceTether(System.Random rng)
    {
        Vector2 best = Vector2.zero, way = capitalAt.normalized;
        float least = float.MaxValue;
        for (int i = 0; i <= 12; i++)
        {
            Vector2 at = capitalAt + Turn(way, (i % 2 == 0 ? 1f : -1f) * (70f + i * 5f)) * 1650f;
            float cost = Wild(at) * 100f + Mathf.Abs(Land(at) - 15f);
            if (cost < least) { least = cost; best = at; }
        }
        Raise(Site.Kind.Tether, best, rng);
    }

    readonly HashSet<string> siteNames = new HashSet<string>();

    System.Collections.IEnumerable PlaceSites(System.Random rng)
    {
        var kinds = Site.On(kind);
        int left = Mathf.Clamp(Mathf.RoundToInt(Loop * Loop / 21000000f), 18, 76), next = rng.Next(kinds.Length);
        for (int tries = 0; left > 0 && tries < 9000; tries++)
        {
            if (tries % 40 == 39) yield return null;
            var form = kinds[next % kinds.Length];
            Vector2 at = Anywhere(rng);
            // Every third one is somewhere you will pass early on.
            if (left % 3 == 0 && tries < 3000 && Flat(at - capitalAt).magnitude > 5200f) continue;
            float radius = Site.Size(form);
            if (!Roomy(at, radius + 40f, 420f) || !Open(at, radius, 70f)) continue;
            Raise(form, at, rng);
            next++;
            left--;
            yield return null;
        }
    }

    void Raise(Site.Kind form, Vector2 at, System.Random rng)
    {
        at = Flat(at);
        float radius = Site.Size(form), ground = Mathf.Max(5f, Land(at));
        Level(at, radius + cell * 1.5f, radius + 170f, ground, 1f);
        int name = Sites.Count;
        while (!siteNames.Add(Site.NameOf(kind, form, name))) name++;
        Sites.Add(Site.Create(transform, kind, form, name, at, ground, seed * 211 + Sites.Count,
                              Mat(WorldArt.PlateTex(), Color.white, Color.black, 0.3f)));
    }

    // Rock worth a detour: arches over the canyons, stone forests, needles, bones.
    // The Quiet keeps only a few: nothing there should invite you to play.
    public readonly List<Landmark> Landmarks = new List<Landmark>();

    System.Collections.IEnumerable PlaceLandmarks(System.Random rng, Material mat)
    {
        float area = Loop * Loop / 1000000f;
        bool quiet = kind == WeatherKind.Quiet;
        int arches = Mathf.Clamp(Mathf.RoundToInt(area / 12f), 16, 90), forests = Mathf.Clamp(Mathf.RoundToInt(area / 40f), 8, 30);
        int needles = Mathf.Clamp(Mathf.RoundToInt(area / 90f), 4, 14), bones = Mathf.Clamp(Mathf.RoundToInt(area / 100f), 4, 12);
        if (quiet) { arches /= 3; forests = 0; }

        for (int tries = 0; arches > 0 && tries < 24000; tries++)
        {
            if (tries % 200 == 199) yield return null;
            int x = rng.Next(cells), z = rng.Next(cells);
            // The first few go up near the capital, where they will be found.
            Vector2 at = Flat(new Vector2(x, z) * cell);
            if (tries < 12000 && arches % 4 == 0 && Flat(at - capitalAt).magnitude > 3200f) continue;
            if (wild[z * cells + x] < 0.9f || RiverDistance(x, z) > 14f) continue;
            Vector2 across = RiverSlope(x, z);
            if (across.magnitude < 0.00035f) continue; // a bend or a pool: no clean span
            across.Normalize();
            float floor = Land(at), rim = Mathf.Min(Land(at + across * 150f), Land(at - across * 150f));
            if (rim - floor < 70f || !Roomy(at, 160f, 420f)) continue;
            Mark(Landmark.Shape.Arch, at, floor, Mathf.Atan2(across.x, across.y) * Mathf.Rad2Deg, 270f, rim - floor, mat);
            arches--;
        }
        for (int s = 0; s < 3; s++)
        {
            var form = s == 0 ? Landmark.Shape.Pillars : s == 1 ? Landmark.Shape.Needle : Landmark.Shape.Bones;
            int left = s == 0 ? forests : s == 1 ? needles : bones;
            for (int tries = 0; left > 0 && tries < 3000; tries++)
            {
                if (tries % 100 == 99) yield return null;
                Vector2 at = Anywhere(rng);
                float land = Land(at);
                if (Wild(at) > 0.15f || land > 60f || land < 1f || !Roomy(at, 300f, 500f)) continue;
                Mark(form, at, land, (float)rng.NextDouble() * 360f, 0f, 0f, mat);
                left--;
                yield return null;
            }
        }
    }

    public bool Vacant(Vector2 at, float radius) => Roomy(at, radius, 60f);

    bool Roomy(Vector2 at, float radius, float gap)
    {
        if (!Clear(at, radius, 190f)) return false;
        if (Flat(at - GateHome).magnitude < radius + 200f) return false;
        foreach (var l in Landmarks) if (Flat(at - l.Home).magnitude < l.Radius + radius + gap * 0.5f) return false;
        return true;
    }

    void Mark(Landmark.Shape form, Vector2 at, float ground, float yaw, float span, float depth, Material mat)
    {
        int index = 0;
        foreach (var l in Landmarks) if (l.Form == form) index++;
        Landmarks.Add(Landmark.Create(transform, kind, form, index, at, ground, yaw, span, depth,
                                      seed * 53 + Landmarks.Count, mat, Land));
    }

    // ── Streaming ────────────────────────────────────────────────────────────
    // Cities and landmarks exist as records from the start (so the map, the
    // pilots and FloorAt all know them) but stand up only when you come near.

    const float RaiseWithin = 4300f, LowerBeyond = 5600f;
    System.Collections.IEnumerator raising;
    float streamT;
    Transform risingAt;            // whose turn it is, how far off, and how to call it off
    float risingR;
    System.Action abandon;

    void Stream(Vector3 body)
    {
        if (raising != null)
        {
            Vector3 off = risingAt.position - body; off.y = 0f;
            float gap = off.magnitude - risingR;
            if (gap > LowerBeyond) { abandon(); raising = null; return; } // you have gone elsewhere since
            // Hurry when it should already be in plain sight.
            float until = Time.realtimeSinceStartup + (gap < 1400f ? 0.007f : 0.0025f);
            while (raising != null && Time.realtimeSinceStartup < until)
                if (!raising.MoveNext()) { raising = null; streamT = 0f; }
            return;
        }
        streamT -= Time.deltaTime;
        if (streamT > 0f) return;
        streamT = 0.15f;
        var me = new Vector2(body.x - Center.x, body.z - Center.z);
        float best = RaiseWithin;
        Settlement town = null;
        Landmark rock = null;
        foreach (var t in Towns)
        {
            float d = Flat(t.Home - me).magnitude - t.Radius;
            if (t.Raised) { if (d > LowerBeyond) t.Lower(); }
            else if (d < best) { best = d; town = t; }
        }
        foreach (var l in Landmarks)
        {
            float d = Flat(l.Home - me).magnitude - l.Radius;
            if (l.Raised) { if (d > LowerBeyond) l.Lower(); }
            else if (d < best) { best = d; rock = l; }
        }
        Site site = null;
        foreach (var s in Sites)
        {
            float d = Flat(s.Home - me).magnitude - s.Radius;
            if (s.Raised) { if (d > LowerBeyond) s.Lower(); }
            else if (d < best) { best = d; site = s; }
        }
        Railway.Stretch line = null;
        foreach (var l in Rail.Stretches)
        {
            float d = Flat(l.Home - me).magnitude;
            if (l.Raised) { if (d > LowerBeyond) l.Lower(); }
            else if (d < best) { best = d; line = l; }
        }
        if (line != null) { raising = line.Raise(); risingAt = line.transform; risingR = 0f; abandon = line.Lower; }
        else if (site != null) { raising = site.Raise(); risingAt = site.transform; risingR = site.Radius; abandon = site.Lower; }
        else if (rock != null) { raising = rock.Raise(); risingAt = rock.transform; risingR = rock.Radius; abandon = rock.Lower; }
        else if (town != null) { raising = town.Raise(); risingAt = town.transform; risingR = town.Radius; abandon = town.Lower; }
    }

    // ── Queries ──────────────────────────────────────────────────────────────

    // Shortest way between two canonical spots on the looping map.
    public Vector2 Flat(Vector2 d)
    {
        float half = Loop * 0.5f; // nearly always within a lap already
        if (d.x > half || d.x < -half) d.x -= Loop * Mathf.Round(d.x / Loop);
        if (d.y > half || d.y < -half) d.y -= Loop * Mathf.Round(d.y / Loop);
        return d;
    }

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
        if (holes != null) y = Dug(new Vector2(world.x - Center.x, world.z - Center.z), y);
        return Mathf.Max(0f, y);
    }

    float H(int x, int z) => h[Wrap(z, cells) * cells + Wrap(x, cells)];

    // Everything that stands somewhere, by the chunk it touches: with hundreds
    // of places on a world, asking each one is too slow to do for every tree.
    const float Slack = 60f;
    List<Settlement>[] townsIn;
    List<Landmark>[] marksIn;
    List<Site>[] sitesIn;
    List<Lodes.Lode>[] lodesIn;

    void Index()
    {
        townsIn = new List<Settlement>[chunks * chunks];
        marksIn = new List<Landmark>[chunks * chunks];
        sitesIn = new List<Site>[chunks * chunks];
        lodesIn = new List<Lodes.Lode>[chunks * chunks];
        foreach (var t in Towns) File(townsIn, t, t.Home, t.Radius);
        foreach (var l in Landmarks) File(marksIn, l, l.Home, l.Radius);
        foreach (var s in Sites) File(sitesIn, s, s.Home, s.Radius);
        foreach (var l in Lodes.All) File(lodesIn, l, l.home, l.Reach);
    }

    void File<T>(List<T>[] into, T what, Vector2 home, float radius)
    {
        float r = radius + Slack;
        int x0 = Mathf.FloorToInt((home.x - r) / chunk), x1 = Mathf.FloorToInt((home.x + r) / chunk);
        int z0 = Mathf.FloorToInt((home.y - r) / chunk), z1 = Mathf.FloorToInt((home.y + r) / chunk);
        for (int z = z0; z <= z1; z++)
            for (int x = x0; x <= x1; x++)
            {
                int k = Wrap(z, chunks) * chunks + Wrap(x, chunks);
                if (into[k] == null) into[k] = new List<T>();
                into[k].Add(what);
            }
    }

    int ChunkOf(Vector2 p) => Wrap(Mathf.FloorToInt(p.y / chunk), chunks) * chunks + Wrap(Mathf.FloorToInt(p.x / chunk), chunks);

    // Height above Center.y that clears the ground, and the roofs over a town.
    public float FloorAt(Vector3 world)
    {
        float y = HeightAt(world);
        var t = TownAt(world, 40f);
        if (t != null) y = Mathf.Max(y, t.Ground + t.RoofAt(Flat(new Vector2(world.x - Center.x, world.z - Center.z) - t.Home)));
        var s = SiteAt(world, 30f);
        if (s != null) y = Mathf.Max(y, s.Ground + s.Top);
        if (Rail != null) y = Mathf.Max(y, deck[CoarseAt(new Vector2(world.x - Center.x, world.z - Center.z))]);
        var l = LandmarkAt(world, 30f);
        return l != null ? Mathf.Max(y, l.Ground + l.Top) : y;
    }

    public Landmark LandmarkAt(Vector3 world, float margin = 0f)
    {
        var p = new Vector2(world.x - Center.x, world.z - Center.z);
        var all = marksIn != null ? marksIn[ChunkOf(p)] : Landmarks;
        if (all != null)
            foreach (var l in all) if (Flat(p - l.Home).sqrMagnitude < (l.Radius + margin) * (l.Radius + margin)) return l;
        return null;
    }

    public Site SiteAt(Vector3 world, float margin = 0f)
    {
        var p = new Vector2(world.x - Center.x, world.z - Center.z);
        var all = sitesIn != null ? sitesIn[ChunkOf(p)] : Sites;
        if (all != null)
            foreach (var s in all) if (Flat(p - s.Home).sqrMagnitude < (s.Radius + margin) * (s.Radius + margin)) return s;
        return null;
    }

    public bool LodeAt(Vector3 world, float margin)
    {
        var p = new Vector2(world.x - Center.x, world.z - Center.z);
        var all = lodesIn != null ? lodesIn[ChunkOf(p)] : null;
        if (all != null)
            foreach (var l in all) if (Flat(p - l.home).sqrMagnitude < (l.Reach + margin) * (l.Reach + margin)) return true;
        return false;
    }

    // For the map screen: the height grid as drawn.
    public int Cells => cells;
    public bool Wet => wet;
    public float CellHeight(int x, int z) => H(x, z);
    public Color CellTint(int x, int z)
    {
        x = Wrap(x, cells);
        z = Wrap(z, cells);
        int i = z * cells + x;
        // Nothing painted is ever all zeroes: Tint keeps alpha above that.
        if (tint[i].a == 0) tint[i] = Tint(x, z, H(x, z), Normal(x, z).y, WorldArt.Fbm(x / (float)cells, z / (float)cells, chunks * 3, seed + 21, 3));
        return tint[i];
    }
    public Color LiquidColor { get; private set; }

    public Settlement TownAt(Vector3 world, float margin = 0f)
    {
        var p = new Vector2(world.x - Center.x, world.z - Center.z);
        var all = townsIn != null ? townsIn[ChunkOf(p)] : Towns;
        if (all != null)
            foreach (var t in all) if (Flat(p - t.Home).sqrMagnitude < (t.Radius + margin) * (t.Radius + margin)) return t;
        return null;
    }

    // Where a mission's surface offset really goes: up onto the terrain, and
    // out to the edge of town if it would have landed on someone's roof.
    public Vector3 Place(Vector3 offset)
    {
        Vector3 at = Center + offset;
        // Straight out from the middle of whatever is in the way, until nothing is:
        // the capital's districts mean one step may land in the next.
        Vector2 d = Vector2.zero;
        for (int i = 0; i < 60; i++)
        {
            var t = TownAt(at, 50f);
            var l = t == null ? LandmarkAt(at, 30f) : null;
            var s = SiteAt(at, 30f);
            if (t == null && l == null && s == null && !OnRail(at) && !LodeAt(at, 24f)) break;
            if (d == Vector2.zero)
            {
                Vector2 here = new Vector2(at.x - Center.x, at.z - Center.z);
                d = t != null ? Flat(here - t.Home) : l != null ? Flat(here - l.Home) : s != null ? Flat(here - s.Home) : Vector2.zero;
                d = d.sqrMagnitude < 1f ? Vector2.right : d.normalized;
            }
            at += new Vector3(d.x, 0f, d.y) * 30f;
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

    // Every chunk is worked out in the same few arrays: a mesh keeps its own copy.
    const int Corners = (Quads + 1) * (Quads + 1);
    static readonly Vector3[] gv = new Vector3[Corners], gn = new Vector3[Corners];
    static readonly Vector2[] gu = new Vector2[Corners];
    static readonly Color32[] gc = new Color32[Corners];
    static readonly float[] gp = new float[Quads + 1];
    static int[] gt;

    Mesh Ground(int cx, int cz)
    {
        int k = cz * chunks + cx;
        if (groundMesh[k] != null) return groundMesh[k];
        const int n = Quads + 1;
        if (holes != null && holes[k] != null) return groundMesh[k] = Pitted(cx, cz);
        var v = gv; var nor = gn; var uv = gu; var col = gc;
        for (int z = 0; z < n; z++)
        {
            int row = Wrap(cz * Quads + z, cells) * cells;
            WorldArt.FbmRow(row / cells, cells, cx * Quads, n, chunks * 3, seed + 21, 3, gp);
            for (int x = 0; x < n; x++)
            {
                int i = z * n + x, gx = cx * Quads + x, gz = cz * Quads + z;
                float y = H(gx, gz);
                v[i] = new Vector3(x * cell, y, z * cell);
                nor[i] = Normal(gx, gz);
                uv[i] = new Vector2(gx, gz) * cell / tile;
                int at = row + Wrap(gx, cells);
                if (tint[at].a == 0) tint[at] = Tint(at - row, row / cells, y, nor[i].y, gp[x]);
                col[i] = tint[at];
            }
        }
        var t = gt ?? (gt = new int[Quads * Quads * 6]);
        int j = 0;
        for (int z = 0; z < Quads; z++)
            for (int x = 0; x < Quads; x++)
            {
                int a = z * n + x;
                t[j++] = a; t[j++] = a + n; t[j++] = a + 1;
                t[j++] = a + 1; t[j++] = a + n; t[j++] = a + n + 1;
            }
        var m = new Mesh { name = "Ground" };
        m.vertices = v; m.normals = nor; m.uv = uv; m.colors32 = col; m.triangles = t;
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

    Color Tint(int gx, int gz, float y, float up, float patch)
    {
        float dry = Mathf.Max(0f, y);
        // Flattens out with height: hills and hundred-metre mesas share one palette.
        float t = Mathf.Clamp01(1.25f * dry / (dry + peak * 0.75f) + (patch - 0.5f) * 0.6f);
        Color c = new Color(0f, 0f, 0f, 0f), steep = c;
        float flat = 0f;
        for (int b = 0; b < biomes.Length; b++)
        {
            float k = share[b].Sample(gx, gz);
            if (k < 0.004f) continue;
            var o = biomes[b];
            c += k * (t < 0.4f ? Color.Lerp(o.low, o.mid, t / 0.4f) : Color.Lerp(o.mid, o.high, (t - 0.4f) / 0.6f));
            steep += k * o.steep;
            flat += k * o.amp;
        }
        c = Color.Lerp(c, steep, Smooth(0.96f, 0.8f, up));
        if (wet) c = Color.Lerp(shore, c, Smooth(0.5f, Mathf.Lerp(1.2f, 4f, flat), y)); // a thin edge round pools
        c = Color.Lerp(c, road, worn8[gz * cells + gx] / 255f);
        c.a = Mathf.Clamp(c.a, 0.02f, 1f);
        return c;
    }

    Color road;

    // Trodden ground: streets, and a track from each town to its nearest neighbour.
    System.Collections.IEnumerable PaintRoads()
    {
        road = Settlement.Plaza(kind);
        for (int n = 0; n < Towns.Count; n++)
        {
            var t = Towns[n];
            Wear(t.Home, t.Home, t.Radius, 50f, 1f);
            if (n == 0 || t.Size == Settlement.Rank.District) continue;
            Settlement near = null;
            for (int i = 0; i < n; i++)
                if (near == null || Flat(Towns[i].Home - t.Home).sqrMagnitude < Flat(near.Home - t.Home).sqrMagnitude) near = Towns[i];
            Wear(t.Home, t.Home + Flat(near.Home - t.Home), 9f, 26f, 0.7f);
            yield return null;
        }
        foreach (var s in Sites) Wear(s.Home, s.Home, s.Radius * 0.8f, 60f, 0.55f);
    }

    // Wear down a strip of ground from a to b, not up cliffs or under water.
    void Wear(Vector2 a, Vector2 b, float half, float fade, float strength)
    {
        float reach = half + fade;
        Vector2 lo = Vector2.Min(a, b) - Vector2.one * reach, hi = Vector2.Max(a, b) + Vector2.one * reach, ab = b - a;
        for (int z = Mathf.FloorToInt(lo.y / cell); z <= Mathf.CeilToInt(hi.y / cell); z++)
        {
            // Only as much of the row as the strip crosses: a long road is a thin
            // thing in a very big box.
            float x0 = lo.x, x1 = hi.x;
            if (Mathf.Abs(ab.y) > 1f)
            {
                float t0 = Mathf.Clamp01((z * cell - reach - a.y) / ab.y), t1 = Mathf.Clamp01((z * cell + reach - a.y) / ab.y);
                x0 = a.x + Mathf.Min(ab.x * t0, ab.x * t1) - reach;
                x1 = a.x + Mathf.Max(ab.x * t0, ab.x * t1) + reach;
            }
            for (int x = Mathf.FloorToInt(x0 / cell); x <= Mathf.CeilToInt(x1 / cell); x++)
            {
                Vector2 p = new Vector2(x, z) * cell - a;
                float along = ab.sqrMagnitude > 1f ? Mathf.Clamp01(Vector2.Dot(p, ab) / ab.sqrMagnitude) : 0f;
                float d = (p - ab * along).magnitude;
                if (d > reach || H(x, z) < 1f) continue;
                float wear = strength * (1f - Smooth(half, reach, d)) * Smooth(0.9f, 0.97f, Normal(x, z).y);
                int i = Wrap(z, cells) * cells + Wrap(x, cells);
                worn8[i] = (byte)Mathf.Max(worn8[i], Mathf.RoundToInt(wear * 255f));
            }
        }
    }

    // What grows here and lies about. Forests are thick, deserts nearly bare.
    Mesh Props(int cx, int cz)
    {
        int k = cz * chunks + cx;
        if (propMesh[k] != null) return propMesh[k];
        var rng = new System.Random(seed * 7919 + k);
        var kit = new KitMesh(9f);
        var stems = new List<Vector4>();
        var all = new List<Plant>();
        float most = 0f;
        foreach (var b in biomes) most = Mathf.Max(most, b.thick);
        // Three dozen looks at the chunk per unit of thickness; phones and browsers get two.
        int groups = Mathf.RoundToInt(most * (Web.Active || TouchControls.Enabled ? 8f : 13f));
        for (int g = 0; g < groups; g++)
        {
            float gx = (float)rng.NextDouble() * chunk, gz = (float)rng.NextDouble() * chunk;
            var land = BiomeAt(Center + new Vector3(cx * chunk + gx, 0f, cz * chunk + gz), (float)rng.NextDouble());
            int n = 3 + rng.Next(6);
            if (rng.NextDouble() * most > land.thick) continue;
            for (int i = 0; i < n; i++)
            {
                float x = gx + ((float)rng.NextDouble() - 0.5f) * 130f, z = gz + ((float)rng.NextDouble() - 0.5f) * 130f;
                Vector3 world = Center + new Vector3(cx * chunk + x, 0f, cz * chunk + z);
                float y = HeightAt(world);
                bool wades = land.growth == Growth.Reeds || land.growth == Growth.Lamps;
                if (wet && y < (wades ? 0.1f : 1.5f) || TownAt(world, 12f) != null || SiteAt(world, 0f) != null || Trodden(world) || LodeAt(world, 1.5f)) continue;
                int v0 = kit.VertexCount, t0 = kit.IndexCount;
                float thick = Flora.Plant(kit, land, new Vector3(x, y, z), rng);
                if (Felled(k, x, z)) { kit.Rewind(v0, t0); continue; }
                all.Add(new Plant { at = new Vector3(x, y, z), thick = thick, crop = Flora.Drew, v0 = v0, v1 = kit.VertexCount, t0 = t0, t1 = kit.IndexCount });
                if (thick > 0.3f) stems.Add(new Vector4(x, y, z, thick));
            }
        }
        var m = kit.Build("Growth");
        Sink(m);
        propMesh[k] = m;
        stem[k] = stems;
        plants[k] = all;
        return m;
    }

    List<Vector4>[] stem; // trunks to walk into: x, y, z in the chunk, and how thick

    // Nothing grows on a road.
    public bool Trodden(Vector3 world)
        => worn8[Wrap(Mathf.RoundToInt((world.z - Center.z) / cell), cells) * cells + Wrap(Mathf.RoundToInt((world.x - Center.x) / cell), cells)] > 90;

    // Trunks near a spot, as world position and thickness.
    public void StemsNear(Vector3 at, float reach, List<Vector4> into)
    {
        into.Clear();
        int bx = Mathf.FloorToInt((at.x - Center.x) / chunk), bz = Mathf.FloorToInt((at.z - Center.z) / chunk);
        for (int z = bz - 1; z <= bz + 1; z++)
            for (int x = bx - 1; x <= bx + 1; x++)
            {
                var list = stem[Wrap(z, chunks) * chunks + Wrap(x, chunks)];
                if (list == null) continue;
                Vector3 corner = Center + new Vector3(x * chunk, 0f, z * chunk);
                foreach (var s in list)
                {
                    float dx = corner.x + s.x - at.x, dz = corner.z + s.z - at.z;
                    if (dx * dx + dz * dz < reach * reach) into.Add(new Vector4(corner.x + s.x, corner.y + s.y, corner.z + s.z, s.w));
                }
            }
    }

    // One disc under the whole view: water, ice, lava, or (dry worlds) the
    // haze-coloured ground beyond the last chunk.
    bool Flows => kind == WeatherKind.Cloud || kind == WeatherKind.Ember || kind == WeatherKind.Aurora; // ice lies still
    void BuildSheet(PlanetDef def)
    {
        const int rings = 40, segs = 64;
        var v = new Vector3[(rings + 1) * segs];
        var uv = new Vector2[v.Length];
        var nor = new Vector3[v.Length];
        var tan = new Vector4[v.Length]; // the way the texture runs, for the ripples
        for (int j = 0; j <= rings; j++)
        {
            float r = 9000f * Mathf.Pow(j / (float)rings, 1.5f);
            for (int i = 0; i < segs; i++)
            {
                float a = i / (float)segs * Mathf.PI * 2f;
                int k = j * segs + i;
                v[k] = new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r);
                uv[k] = new Vector2(v[k].x, v[k].z) / sheetTile;
                nor[k] = Vector3.up;
                tan[k] = new Vector4(1f, 0f, 0f, -1f);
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
        sheetMesh = new Mesh { name = "Sheet", vertices = v, normals = nor, tangents = tan, uv = uv, triangles = t };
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
        LiquidColor = tint + glow * 0.4f;
        var go = new GameObject("Sheet");
        go.transform.SetParent(transform, false);
        go.AddComponent<MeshFilter>().sharedMesh = sheetMesh;
        var r2 = go.AddComponent<MeshRenderer>();
        r2.sharedMaterial = Flows ? Liquid(tint, glow, smooth) : Mat(WorldArt.RockTex(), tint, glow, smooth);
        r2.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        sheet = go.transform;
    }

    // ── Shot to pieces ───────────────────────────────────────────────────────

    class Plant { public Vector3 at; public float thick; public int v0, v1, t0, t1; public bool down, picked; public Loot.Crop crop; }
    List<Plant>[] plants;       // what stands in each grown chunk
    List<Vector3>[] felled;     // x, z in the chunk and a radius: nothing grows back here

    struct Hole { public Vector2 at; public float r, deep; }
    List<Hole>[] holes;         // by every chunk a crater touches; null until the first one
    readonly List<int> dirty = new List<int>();
    float digT;
    const float Rim = 1.55f, Deepest = 17f;
    const int MostHoles = 60;   // in one chunk
    public int Dents { get; private set; }

    static readonly float[] Reach = { 4f, 7f, 11f, 16f }; // how far each grade of bolt fells trees
    static readonly float[] Bowl = { 0f, 0f, 11f, 16f };  // and how wide a hole it digs

    public static float BowlOf(Grade g) => Bowl[Mathf.Clamp((int)g, 0, 3)];

    // What a wrecked thing is called on every pilot's copy of this world: the
    // lists are laid out from the world's name, so a place in one is the same place.
    public string NameOf(Breakage walls, ref int part)
    {
        for (int i = 0; i < Towns.Count; i++) if (Towns[i].Walls == walls) return "T" + i;
        for (int i = 0; i < Sites.Count; i++) if (Sites[i].Walls == walls) return "S" + i;
        for (int i = 0; i < Landmarks.Count; i++) if (Landmarks[i].Walls == walls) return "L" + i;
        int code = Rail != null ? Rail.CodeOf(walls, part) : -1;
        if (code < 0) return ""; // a mission's own set
        part = code;
        return "R";
    }

    // A friend brought this down.
    public void Fell(string what, int part, Vector3 way)
    {
        int i = -1;
        if (what.Length > 1 && !int.TryParse(what.Substring(1), out i) || what.Length == 0) return;
        char kind = what[0];
        if (kind == 'R' && Rail != null) Rail.Fell(part, way);
        else if (i < 0) return;
        else if (kind == 'T' && i < Towns.Count) Towns[i].Fell(part, way);
        else if (kind == 'S' && i < Sites.Count) Sites[i].Fell(part, way);
        else if (kind == 'L' && i < Landmarks.Count) Landmarks[i].Fell(part, way);
    }

    // It was all brought down before we came: what is standing already catches up.
    public void CatchUp()
    {
        foreach (var t in Towns) if (t.Raised) t.Walls.Catch();
        foreach (var s in Sites) if (s.Raised) s.Walls.Catch();
        foreach (var l in Landmarks) if (l.Raised) l.Walls.Catch();
    }

    // A shot from the player hit something that isn't a wall.
    public void Blast(Vector3 at, Vector3 way, Grade force)
    {
        int g = Mathf.Clamp((int)force, 0, 3);
        Crew.Blasted(at, way, g);
        if (Lodes.Struck(at, 1 << g)) return;
        Fell(at, way, Reach[g]);
        foreach (var r in reaped) Gather.Take(Loot.Of(r.Key, kind), r.Value);
        if (Bowl[g] > 0f && Mathf.Abs(at.y - Center.y - HeightAt(at)) < 6f && Dig(at, Bowl[g]))
        {
            Unearth(at);
            FX.Dust(at, 8, Bowl[g] * 0.7f, Bowl[g] * 0.7f);
            SFX.Play(SFX.Id.Boom, at, 0.7f, 0.7f);
            Campaign.Did("DIG");
        }
    }

    // What a hole turns up: the world's own rock, and what is under this part of it.
    void Unearth(Vector3 at)
    {
        Vector3 from = at + Vector3.up * 2f;
        Gather.Take(Loot.Ground(kind), from);
        if (kind == WeatherKind.Ember && Lava(at)) Gather.Take(Loot.LavaShore, from);
        if (kind == WeatherKind.Quiet && RegionAt(at).Kind == 3) Gather.Take(Loot.PaleAsh, from);
    }

    // Low ground with the melt close by.
    bool Lava(Vector3 at)
    {
        if (RegionAt(at).Kind == 1) return true; // the firepools
        for (int i = 0; i < 8; i++)
            if (HeightAt(at + Quaternion.Euler(0f, i * 45f, 0f) * Vector3.forward * 70f) <= 0f) return HeightAt(at) < Loot.ShoreHeight + 8f;
        return false;
    }

    // Not under anything that would be left hanging in the air.
    public bool Dig(Vector3 at, float r)
    {
        var p = new Vector2(at.x - Center.x, at.z - Center.z);
        if (TownAt(at, r * 2f) != null || SiteAt(at, 0f) != null || OnRail(at) || LandmarkAt(at, r) != null || LodeAt(at, r * Rim)) return false;
        if (holes == null) holes = new List<Hole>[chunks * chunks];
        p.x = Mathf.Repeat(p.x, Loop);
        p.y = Mathf.Repeat(p.y, Loop);
        var here = holes[ChunkOf(p)];
        var h = new Hole { at = p, r = r, deep = r * 0.36f };
        if (here != null)
        {
            if (here.Count >= MostHoles) return false;
            for (int i = 0; i < here.Count; i++) // again in the same place: a bigger one
                if (Flat(here[i].at - p).magnitude < here[i].r * 0.4f)
                {
                    h = here[i];
                    if (h.r > 34f) return false;
                    Hole was = h;
                    h.r *= 1.12f;
                    h.deep = Mathf.Min(h.deep * 1.18f, Deepest);
                    foreach (var list in holes) if (list != null) list.RemoveAll(o => o.at == was.at);
                    Dents--;
                    break;
                }
        }
        float reach = h.r * Rim + 1f;
        for (int z = Mathf.FloorToInt((h.at.y - reach) / chunk); z <= Mathf.FloorToInt((h.at.y + reach) / chunk); z++)
            for (int x = Mathf.FloorToInt((h.at.x - reach) / chunk); x <= Mathf.FloorToInt((h.at.x + reach) / chunk); x++)
            {
                int k = Wrap(z, chunks) * chunks + Wrap(x, chunks);
                if (holes[k] == null) holes[k] = new List<Hole>();
                holes[k].Add(h);
                if (felled[k] == null) felled[k] = new List<Vector3>();
                felled[k].Add(new Vector3(h.at.x - x * chunk, h.at.y - z * chunk, h.r)); // nor does anything grow in it
                if (!dirty.Contains(k)) dirty.Add(k);
            }
        Dents++;
        if (Verge != null) Verge.Clear(at, reach);
        return true;
    }

    // Ground height once the craters are out of it: a bowl with a raised lip.
    float Dug(Vector2 p, float y)
    {
        var list = holes[ChunkOf(p)];
        if (list == null) return y;
        float down = 0f, up = 0f;
        foreach (var o in list)
        {
            float d = Flat(p - o.at).magnitude / o.r;
            if (d >= Rim) continue;
            if (d < 1f) down += o.deep * (1f - d * d);
            float lip = 1f - Mathf.Abs(d - 1f) / (d < 1f ? 0.3f : Rim - 1f);
            if (lip > 0f) up = Mathf.Max(up, o.deep * 0.24f * lip * lip * (3f - 2f * lip));
        }
        return y - Mathf.Min(down, Deepest) + up;
    }

    // How burnt the ground is here, 0-1.
    public float Scorched(Vector3 world)
    {
        if (holes == null) return 0f;
        var p = new Vector2(world.x - Center.x, world.z - Center.z);
        var list = holes[ChunkOf(p)];
        float most = 0f;
        if (list != null) foreach (var o in list) most = Mathf.Max(most, 1f - Smooth(0.75f, Rim, Flat(p - o.at).magnitude / o.r));
        return most;
    }

    // A chunk with craters in it. The grid is far too coarse to show one, so the
    // squares they touch are cut finer. A crater fades to nothing inside its own
    // squares, which keeps the seams with the coarse ones shut.
    Mesh Pitted(int cx, int cz)
    {
        const int Fine = 9;
        int k = cz * chunks + cx;
        var v = new List<Vector3>();
        var nor = new List<Vector3>();
        var uv = new List<Vector2>();
        var col = new List<Color>();
        var t = new List<int>();
        var burnt = new Color(0.075f, 0.066f, 0.06f, 1f);
        const int n = Quads + 1;
        for (int z = 0; z < n; z++)
            for (int x = 0; x < n; x++)
            {
                int gx = cx * Quads + x, gz = cz * Quads + z;
                v.Add(new Vector3(x * cell, H(gx, gz), z * cell));
                nor.Add(Normal(gx, gz));
                uv.Add(new Vector2(gx, gz) * cell / tile);
                col.Add(CellTint(gx, gz));
            }
        for (int z = 0; z < Quads; z++)
            for (int x = 0; x < Quads; x++)
            {
                int a = z * n + x, b = a + 1, c = a + n, d = c + 1;
                var corner = new Vector2(cx * Quads + x, cz * Quads + z) * cell;
                if (!Pocked(k, corner))
                {
                    t.Add(a); t.Add(c); t.Add(b);
                    t.Add(b); t.Add(c); t.Add(d);
                    continue;
                }
                int first = v.Count;
                for (int j = 0; j <= Fine; j++)
                    for (int i = 0; i <= Fine; i++)
                    {
                        float fx = i / (float)Fine, fz = j / (float)Fine;
                        bool low = fx + fz <= 1f;
                        float wa = low ? 1f - fx - fz : 0f, wb = low ? fx : 1f - fz, wc = low ? fz : 1f - fx, wd = low ? 0f : fx + fz - 1f;
                        var p = corner + new Vector2(fx, fz) * cell;
                        float y = wa * v[a].y + wb * v[b].y + wc * v[c].y + wd * v[d].y;
                        const float e = 1.2f;
                        var dent = new Vector3(Dug(p + Vector2.left * e, 0f) - Dug(p + Vector2.right * e, 0f), 0f, Dug(p + Vector2.down * e, 0f) - Dug(p + Vector2.up * e, 0f)) / (2f * e);
                        v.Add(new Vector3((x + fx) * cell, Dug(p, y), (z + fz) * cell));
                        nor.Add((wa * nor[a] + wb * nor[b] + wc * nor[c] + wd * nor[d] + dent).normalized);
                        uv.Add(p / tile);
                        Color g = wa * col[a] + wb * col[b] + wc * col[c] + wd * col[d];
                        col.Add(Color.Lerp(g, burnt, 0.85f * Scorched(Center + new Vector3(p.x, 0f, p.y))));
                    }
                for (int j = 0; j < Fine; j++)
                    for (int i = 0; i < Fine; i++)
                    {
                        int q = first + j * (Fine + 1) + i;
                        t.Add(q); t.Add(q + Fine + 1); t.Add(q + 1);
                        t.Add(q + 1); t.Add(q + Fine + 1); t.Add(q + Fine + 2);
                    }
            }
        var m = new Mesh { name = "Ground" };
        if (v.Count > 65000) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
        m.SetVertices(v); m.SetNormals(nor); m.SetUVs(0, uv); m.SetColors(col); m.SetTriangles(t, 0);
        Sink(m);
        return m;
    }

    bool Pocked(int k, Vector2 corner)
    {
        foreach (var o in holes[k])
        {
            Vector2 d = Flat(o.at - (corner + Vector2.one * cell * 0.5f));
            float dx = Mathf.Max(0f, Mathf.Abs(d.x) - cell * 0.5f), dz = Mathf.Max(0f, Mathf.Abs(d.y) - cell * 0.5f), r = o.r * Rim;
            if (dx * dx + dz * dz < r * r) return true;
        }
        return false;
    }

    // Rebuild one dug-up chunk; several shots into it in the meantime cost nothing extra.
    void Redraw()
    {
        digT -= Time.deltaTime;
        if (dirty.Count == 0 || digT > 0f) return;
        digT = 0.06f;
        int k = dirty[0];
        dirty.RemoveAt(0);
        Regrade(k);
    }

    void Regrade(int k)
    {
        var old = groundMesh[k];
        if (old == null) return; // not in sight: it will be right when it is next built
        groundMesh[k] = null;
        var m = Ground(k % chunks, k / chunks);
        foreach (var s in slots) if (s.ground.sharedMesh == old) s.ground.sharedMesh = m;
        foreach (var w in walls) if (w.sharedMesh == old) w.sharedMesh = m;
        DestroyImmediate(old);
    }

    public void RedrawAll() { while (dirty.Count > 0) { Regrade(dirty[0]); dirty.RemoveAt(0); } }

    bool Felled(int k, float x, float z)
    {
        var list = felled[k];
        if (list == null) return false;
        foreach (var f in list) if ((f.x - x) * (f.x - x) + (f.y - z) * (f.y - z) < f.z * f.z) return true;
        return false;
    }

    static readonly List<Vector3> bent = new List<Vector3>();
    static readonly List<Color> hue = new List<Color>();

    // What the last Fell brought down that is worth having, and where.
    readonly List<KeyValuePair<Loot.Crop, Vector3>> reaped = new List<KeyValuePair<Loot.Crop, Vector3>>();
    const int MostReaped = 6; // a shot through a forest is still one shot

    // What somebody on foot could take from here, and what it is; None for nothing.
    public Loot.Crop Growing(Vector3 at)
    {
        int k; Plant p; Vector3 foot;
        return Beside(at, out k, out p, out foot) ? p.crop : Loot.Crop.None;
    }

    bool Beside(Vector3 at, out int chunkOf, out Plant best, out Vector3 foot)
    {
        best = null;
        chunkOf = 0;
        foot = at;
        float least = 1e9f;
        int bx = Mathf.FloorToInt((at.x - Center.x) / chunk), bz = Mathf.FloorToInt((at.z - Center.z) / chunk);
        for (int z = bz - 1; z <= bz + 1; z++)
            for (int x = bx - 1; x <= bx + 1; x++)
            {
                Vector3 corner = Center + new Vector3(x * chunk, 0f, z * chunk);
                // Growth hangs over the edge of its square, but not far.
                if (at.x < corner.x - 70f || at.x > corner.x + chunk + 70f || at.z < corner.z - 70f || at.z > corner.z + chunk + 70f) continue;
                int k = Wrap(z, chunks) * chunks + Wrap(x, chunks);
                if (plants[k] == null || propMesh[k] == null) continue;
                foreach (var p in plants[k])
                {
                    if (p.down || p.picked) continue;
                    float dx = corner.x + p.at.x - at.x, dz = corner.z + p.at.z - at.z, d = Mathf.Sqrt(dx * dx + dz * dz) - p.thick;
                    if (d > 2.4f || d >= least || Mathf.Abs(corner.y + p.at.y - at.y) > 3f) continue;
                    least = d;
                    best = p;
                    chunkOf = k;
                    foot = corner + p.at;
                }
            }
        return best != null;
    }

    // Taken by hand: a tree only gives up a branch or two, anything small comes away.
    public bool Pick(Vector3 at)
    {
        int k; Plant p; Vector3 foot;
        if (!Beside(at, out k, out p, out foot)) return false;
        p.picked = true;
        Gather.Take(Loot.Of(p.crop, kind), foot + Vector3.up * 1.2f, true);
        if (p.thick > 0.9f || p.crop == Loot.Crop.Tree) return true;
        p.down = true;
        if (felled[k] == null) felled[k] = new List<Vector3>();
        felled[k].Add(new Vector3(p.at.x, p.at.z, 0.05f));
        propMesh[k].GetVertices(bent);
        for (int i = p.v0; i < p.v1; i++) bent[i] = p.at;
        propMesh[k].SetVertices(bent);
        if (stem[k] != null) stem[k].RemoveAll(s => s.x == p.at.x && s.z == p.at.z);
        return true;
    }

    // Trees within `reach` of where the shot landed, or that it went through on the way.
    public int Fell(Vector3 at, Vector3 way, float reach)
    {
        int many = 0;
        reaped.Clear();
        Vector3 from = at - way * 80f;
        int x0 = Mathf.FloorToInt((Mathf.Min(at.x, from.x) - reach - 70f - Center.x) / chunk), x1 = Mathf.FloorToInt((Mathf.Max(at.x, from.x) + reach + 70f - Center.x) / chunk);
        int z0 = Mathf.FloorToInt((Mathf.Min(at.z, from.z) - reach - 70f - Center.z) / chunk), z1 = Mathf.FloorToInt((Mathf.Max(at.z, from.z) + reach + 70f - Center.z) / chunk);
        for (int z = z0; z <= z1; z++)
            for (int x = x0; x <= x1; x++)
            {
                int k = Wrap(z, chunks) * chunks + Wrap(x, chunks);
                var list = plants[k];
                if (list == null || propMesh[k] == null) continue;
                Vector3 corner = Center + new Vector3(x * chunk, 0f, z * chunk);
                bool read = false;
                foreach (var p in list)
                {
                    if (p.down) continue;
                    Vector3 foot = corner + p.at, d = foot - at;
                    d.y = 0f;
                    if (d.sqrMagnitude > reach * reach)
                    {
                        // Past it on the way in? Only if low enough to have touched it.
                        Vector3 back = foot - from; back.y = 0f;
                        Vector3 run = at - from; run.y = 0f;
                        float u = run.sqrMagnitude > 1f ? Vector3.Dot(back, run) / run.sqrMagnitude : 2f;
                        if (u < 0f || u > 1f || (back - run * u).magnitude > p.thick + 1.5f) continue;
                        float over = Mathf.Lerp(from.y, at.y, u) - foot.y;
                        if (over < -1f || over > 5f + p.thick * 9f) continue;
                    }
                    if (!read)
                    {
                        propMesh[k].GetVertices(bent);
                        propMesh[k].GetColors(hue);
                        read = true;
                    }
                    p.down = true;
                    if (!p.picked && reaped.Count < MostReaped) reaped.Add(new KeyValuePair<Loot.Crop, Vector3>(p.crop, foot + Vector3.up * 1.5f));
                    if (felled[k] == null) felled[k] = new List<Vector3>();
                    felled[k].Add(new Vector3(p.at.x, p.at.z, 0.05f));
                    float tall = 0f, wide = 1f;
                    for (int i = p.v0; i < p.v1; i++)
                    {
                        tall = Mathf.Max(tall, bent[i].y - p.at.y);
                        wide = Mathf.Max(wide, Mathf.Abs(bent[i].x - p.at.x));
                    }
                    if (many++ < 5 && Application.isPlaying)
                    {
                        var skin = slots[0].dressing.GetComponent<MeshRenderer>().sharedMaterial;
                        Falling.Drop(transform, Breakage.Cut(propMesh[k], bent, hue, p.v0, p.v1, p.t0, p.t1, p.at), skin,
                                     transform.InverseTransformPoint(foot), tall, Mathf.Min(wide, tall * 0.4f), way);
                        FX.Dust(foot + Vector3.up, 3, 3f, 3f);
                    }
                    for (int i = p.v0; i < p.v1; i++) bent[i] = p.at;
                    if (stem[k] != null) stem[k].RemoveAll(s => s.x == p.at.x && s.z == p.at.z);
                }
                if (read) propMesh[k].SetVertices(bent);
            }
        return many;
    }

    // ── Following the player ─────────────────────────────────────────────────

    // Draw around `eye`, be solid around `body`.
    void Follow(Vector3 eye, Vector3 body)
    {
        int ex = Mathf.FloorToInt((eye.x - Center.x) / chunk), ez = Mathf.FloorToInt((eye.z - Center.z) / chunk);
        int missing = 0;
        foreach (var s in slots) if (s.ground.sharedMesh == null || s.x < ex - View || s.x > ex + View || s.z < ez - View || s.z > ez + View) missing++;
        // Flying along, a row or two scrolls in five kilometres off: a few chunks a
        // frame is quick enough. Anything more is an arrival, and has to be whole.
        bool gently = open && missing <= Side * 2;
        int ground = gently ? 2 : int.MaxValue, growth = gently ? 1 : int.MaxValue;
        for (int z = ez - View; z <= ez + View; z++)
            for (int x = ex - View; x <= ex + View; x++)
            {
                // Toroidal slots: only the row that scrolled into view changes.
                var s = slots[Wrap(z, Side) * Side + Wrap(x, Side)];
                bool near = Mathf.Abs(x - ex) <= PropView && Mathf.Abs(z - ez) <= PropView;
                int k = Wrap(z, chunks) * chunks + Wrap(x, chunks);
                if (s.x != x || s.z != z)
                {
                    s.x = x; s.z = z;
                    s.go.transform.localPosition = new Vector3(x * chunk, 0f, z * chunk);
                    s.ground.sharedMesh = s.dressing.sharedMesh = null;
                }
                if (s.ground.sharedMesh == null && (groundMesh[k] != null || ground-- > 0))
                    s.ground.sharedMesh = Ground(Wrap(x, chunks), Wrap(z, chunks));
                if (near && s.dressing.sharedMesh == null && (propMesh[k] != null || growth-- > 0))
                    s.dressing.sharedMesh = Props(Wrap(x, chunks), Wrap(z, chunks));
                if (s.props.activeSelf != near) s.props.SetActive(near);
            }
        if (gently && missing > 0) Forget(ex, ez);

        int bx = Mathf.FloorToInt((body.x - Center.x) / chunk), bz = Mathf.FloorToInt((body.z - Center.z) / chunk);
        if (bx != wallX || bz != wallZ)
        {
            wallX = bx; wallZ = bz;
            wallsLeft = 9;
            bedrock.localPosition = new Vector3(bx * chunk, 0f, bz * chunk);
        }
        // Cooking a collider takes a while: the chunk underfoot first, then a neighbour a frame.
        for (int n = 0, cooked = 0; n < 9 && wallsLeft > 0; n++)
        {
            int at = (n + 4) % 9, x = bx + at % 3 - 1, z = bz + at / 3 - 1;
            var w = walls[Wrap(z, 3) * 3 + Wrap(x, 3)];
            var m = Ground(Wrap(x, chunks), Wrap(z, chunks));
            Vector3 stands = new Vector3(x * chunk, 0f, z * chunk);
            if (w.sharedMesh == m && w.transform.localPosition == stands) { if (n == 8) wallsLeft = 0; continue; }
            if (gently && cooked > 0) break;
            w.transform.localPosition = stands;
            if (w.sharedMesh != m) { w.sharedMesh = m; cooked++; }
            if (n == 8) wallsLeft = 0;
        }

        // Whole texture repeats at a time, so the water doesn't slide with you.
        sheet.localPosition = new Vector3(Mathf.Round((eye.x - Center.x) / sheetTile) * sheetTile, wet ? 0f : -4f,
                                          Mathf.Round((eye.z - Center.z) / sheetTile) * sheetTile);

        foreach (var t in Towns) Settle(t.transform, t.Home, t.Ground, body);
        foreach (var l in Landmarks) Settle(l.transform, l.Home, l.Ground, body);
        foreach (var s in Sites) Settle(s.transform, s.Home, s.Ground, body);
        if (Rail != null) foreach (var l in Rail.Stretches) Settle(l.transform, l.Home, 0f, body);
        foreach (var kv in tracked)
            if (kv.Key != null) kv.Key.position = Nearest(kv.Value, body);
            else gone.Add(kv.Key);
        foreach (var t in gone) tracked.Remove(t);
        gone.Clear();
    }

    // A lap of a big world is hundreds of megabytes of ground. Let go of what is
    // well behind; it is the same when it is built again.
    int forgetAt;
    void Forget(int ex, int ez)
    {
        for (int i = 0; i < chunks; i++, forgetAt = (forgetAt + 1) % (chunks * chunks))
        {
            int k = forgetAt;
            if (groundMesh[k] == null && propMesh[k] == null) continue;
            int dx = Wrap(k % chunks - ex, chunks), dz = Wrap(k / chunks - ez, chunks);
            int away = Mathf.Max(Mathf.Min(dx, chunks - dx), Mathf.Min(dz, chunks - dz));
            if (away > View + 2) { DestroyImmediate(groundMesh[k]); groundMesh[k] = null; }
            if (away > PropView + 2 && propMesh[k] != null) { DestroyImmediate(propMesh[k]); propMesh[k] = null; stem[k] = null; plants[k] = null; }
        }
    }

    void Settle(Transform t, Vector2 home, float ground, Vector3 body)
    {
        Vector3 at = Nearest(Center + new Vector3(home.x, ground, home.y), body);
        if (t.position != at) t.position = at;
    }

    void LateUpdate()
    {
        var gm = GameManager.Instance;
        var cam = Camera.main;
        if (!open || gm == null || cam == null) return;
        Vector3 body = gm.Focus != null ? gm.Focus.position : cam.transform.position;
        Follow(gm.MapOpen ? body : cam.transform.position, body);
        Redraw();
        Stream(body);
    }

    void FixedUpdate()
    {
        var gm = GameManager.Instance;
        if (!open || gm == null || gm.PlayerShip == null) return;
        // Everything goes round with whoever the player is: the ship, or the pilot out of it.
        var me = gm.Foot != null ? null : gm.PlayerShip;
        var focus = gm.Focus;

        Vector3 lap = WrapDelta(focus.position);
        if (lap != Vector3.zero)
        {
            ShiftAll(gm, lap);
            var cam = Camera.main;
            Follow(cam != null ? cam.transform.position : focus.position, focus.position);
        }

        foreach (var ship in gm.Ships)
        {
            if (ship == null) continue;
            // Everyone else flies at their copy nearest the player, so a chase
            // over the seam is just a chase.
            if (ship != me)
            {
                Vector3 shift = Nearest(ship.transform.position, focus.position) - ship.transform.position;
                if (shift != Vector3.zero)
                {
                    Move(ship, shift);
                    if (ship == gm.PlayerShip) gm.Foot.ShipMoved(shift);
                }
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

    // How far the World shader's horizon draws something down, that far from the eye.
    // For what isn't drawn with it but has to stay on what is.
    public static Vector3 Dip(Vector3 away)
    {
        float bend = Mathf.Max(0f, new Vector2(away.x, away.z).magnitude - 800f);
        return Vector3.down * (bend * bend * 0.000025f);
    }

    static ParticleSystem.Particle[] motes = new ParticleSystem.Particle[1024];

    // One lap, all at once: ships, bolts, pods, camera, even the snow in the air.
    void ShiftAll(GameManager gm, Vector3 shift)
    {
        foreach (var ship in gm.Ships) if (ship != null) Move(ship, shift);
        if (gm.Foot != null) gm.Foot.Shift(shift);
        foreach (var b in Bullet.Live) if (b != null) b.Shift(shift);
        foreach (var m in Missile.Live) if (m != null) m.Shift(shift);
        Flare.ShiftAll(shift);
        Net.ShiftAll(shift);
        foreach (var s in Salvage.Live) if (s != null) s.transform.position += shift;
        Gather.ShiftAll(shift);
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
        if (groundMesh == null) return; // dropped before the first step
        foreach (var m in groundMesh) if (m != null) Destroy(m);
        foreach (var m in propMesh) if (m != null) Destroy(m);
        if (sheetMesh != null) Destroy(sheetMesh);
    }
}
