using System.Collections.Generic;
using UnityEngine;

// The people on each world. A settlement is one mesh of buildings on a level
// plate of ground, with box colliders you can crash into or hide behind, and a
// few craft going about their day. This decides where things stand; what they
// look like is the culture's business (Architecture.cs, one class a world):
//   Titanhold  — the Ninth Foundry: battered fortress walls, stacks, fire
//   Korrath    — the Concord's breadbasket: copper eaves, timber, gardens
//   Vessa      — ice-bound shipyards: hulls on legs, cranes, portholes
//   Lumen Vash — the Hollow Choir: petals, pipes, forks, things that float
//   Emberfall, Umbra Vash — silenced worlds, nobody home: broken basalt and
//                bells; blank slabs. No light, nothing moving. Keep them dark.
public class Settlement : MonoBehaviour
{
    public string Name;
    public Vector2 Home;     // canonical position, metres from the surface centre
    public float Radius, Ground;
    public const float Roof = 85f; // clear this and you clear nearly every roof

    static Color RGB(float r, float g, float b) => new Color(r, g, b, 1f);

    public static Color Plaza(WeatherKind k) => Architecture.Of(k).plaza;
    public static bool Ruined(WeatherKind k) => Architecture.Of(k).ruined;

    public enum Rank { Capital, Town, District, Village, City }
    public Rank Size;
    public bool Minor => Size == Rank.District || Size == Rank.Village; // no name, no label

    // Just the record. The buildings go up when somebody comes near: see Raise.
    public static Settlement Create(Transform parent, WeatherKind kind, Rank size, int index, Vector2 home,
                                    float radius, float ground, int seed, Material mat)
    {
        var names = Architecture.Of(kind).names;
        var go = new GameObject("Settlement");
        go.transform.SetParent(parent, false);
        var s = go.AddComponent<Settlement>();
        s.Size = size;
        if (!s.Minor)
        {
            int n = index; // among the places with names; 0 is the capital
            string prefix = n < names.Length ? "" : n < names.Length * 2 ? "NEW " : n < names.Length * 3 ? "OUTER " : "FAR ";
            s.Name = prefix + names[n % names.Length];
            go.name = "Town " + s.Name;
        }
        else s.Name = "";
        s.Home = home;
        s.Radius = radius;
        s.Ground = ground;
        s.kind = kind;
        s.seed = seed;
        s.mat = mat;
        go.transform.localPosition = new Vector3(home.x, ground, home.y);
        return s;
    }

    WeatherKind kind;
    int seed;
    Material mat;
    public bool Raised { get; private set; }

    // Builds the town around local (0,0,0), a house or two per step.
    public System.Collections.IEnumerator Raise()
    {
        if (Raised) yield break;
        Lower(); // a half-built one starts again
        var st = Architecture.Of(kind);
        var rng = new System.Random(seed);
        var k = new TownKit(14f);
        foreach (var _ in Layout(k, st, rng)) yield return null;

        mesh = new Mesh { name = name };
        foreach (var _ in k.Into(mesh)) yield return null;
        yield return null;
        k.Wrap(mesh);
        gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
        gameObject.AddComponent<MeshRenderer>().sharedMaterial = mat;
        yield return null;
        MapStreets(k);
        yield return null;
        Walls = Breakage.On(gameObject, mesh, mat, k, fallen);
        var job = Walls.Harden(k);
        while (job.MoveNext()) yield return null;
        Walls.Fell = Outrage;
        if (!st.ruined && Size != Rank.Village) AddTraffic(st, rng, mat, Size == Rank.Capital ? 14 : Size == Rank.City ? 10 : 5);
        Raised = true;
    }

    public Breakage Walls { get; private set; }
    readonly HashSet<int> fallen = new HashSet<int>(); // buildings knocked down, by part
    public int Fallen => fallen.Count;
    // A friend brought it down.
    public void Fell(int part, Vector3 way) { if (part < 0) return; if (Raised && part < Walls.Count && !Crew.Replaying) Walls.Topple(part, way); else fallen.Add(part); }

    // Somebody lived there.
    void Outrage(int part, Vector3 at, Grade size)
    {
        var gm = GameManager.Instance;
        if (Crew.Applying) return; // not my doing
        if (gm != null && gm.Surface != null && gm.Surface.City != null && !Ruined(kind)) gm.Surface.City.Vandal(gm, at, size);
    }

    // Where people can walk: the town on a 2 m grid, less whatever stands on it.
    const float Pace = 2f, Kerb = 1.2f;
    bool[] built;
    int across;

    void MapStreets(KitMesh k)
    {
        across = Mathf.CeilToInt((Radius + 14f) * 2f / Pace);
        built = new bool[across * across];
        foreach (var s in k.Solids)
        {
            if (s.center.y - s.size.y * 0.5f > 3f) continue; // skybridges
            float reach = new Vector2(s.size.x, s.size.z).magnitude * 0.5f + Kerb;
            var back = Quaternion.Euler(0f, -s.yaw, 0f);
            int x0 = Cell(s.center.x - reach), x1 = Cell(s.center.x + reach), z0 = Cell(s.center.z - reach), z1 = Cell(s.center.z + reach);
            for (int z = Mathf.Max(0, z0); z <= Mathf.Min(across - 1, z1); z++)
                for (int x = Mathf.Max(0, x0); x <= Mathf.Min(across - 1, x1); x++)
                {
                    Vector3 p = back * new Vector3((x + 0.5f - across * 0.5f) * Pace - s.center.x, 0f, (z + 0.5f - across * 0.5f) * Pace - s.center.z);
                    if (Mathf.Abs(p.x) < s.size.x * 0.5f + Kerb && Mathf.Abs(p.z) < s.size.z * 0.5f + Kerb) built[z * across + x] = true;
                }
        }
    }

    int Cell(float metres) => Mathf.FloorToInt(metres / Pace + across * 0.5f);

    // `at` in metres from the middle of town.
    public bool Walkable(Vector3 at)
    {
        if (built == null || at.x * at.x + at.z * at.z > (Radius + 10f) * (Radius + 10f)) return false;
        int x = Cell(at.x), z = Cell(at.z);
        return x >= 0 && z >= 0 && x < across && z < across && !built[z * across + x];
    }

    // Takes the buildings down again; the record stays.
    public void Lower()
    {
        Raised = false;
        built = null;
        craft = null;
        for (int i = transform.childCount - 1; i >= 0; i--) Scrap(transform.GetChild(i).gameObject);
        Scrap(GetComponent<MeshRenderer>());
        Scrap(GetComponent<MeshFilter>());
        Scrap(mesh);
        Scrap(craftMesh);
        mesh = craftMesh = null;
    }

    static void Scrap(Object o)
    {
        if (o == null) return;
        // At once: Raise may put new ones on in this same frame.
        DestroyImmediate(o);
    }

    // The few that stand above Roof, and how high a pilot clears them all.
    readonly List<Vector2> giants = new List<Vector2>();
    public const float Spire = 150f;

    // How high the roofs may be at `at`, metres from the middle of town.
    public float RoofAt(Vector2 at)
    {
        foreach (var g in giants) if ((at - g).sqrMagnitude < 44f * 44f) return Spire;
        return Roof;
    }

    static float Range(System.Random rng, float a, float b) => a + (b - a) * (float)rng.NextDouble();

    // Streets: concentric rings cut by a cross of avenues, tallest in the middle.
    System.Collections.IEnumerable Layout(KitMesh k, Architecture st, System.Random rng)
    {
        bool capital = Size == Rank.Capital || Size == Rank.City, district = Size == Rank.District;
        // Only the places with names have the great hall in the middle.
        var edge = Size == Rank.Village ? st.village : st.edge;
        Raise(k, st, !Minor ? st.hall : district ? st.core[rng.Next(st.core.Length)] : edge[rng.Next(edge.Length)],
              Vector3.zero, 0f, capital ? 1.9f : district ? 1.25f : Minor ? 0.9f : 1.2f, rng);
        yield return null;
        // Small towns pack tighter, or a handful of buildings sits on a bare lot.
        HasBank = HasGarage = false;
        giants.Clear();
        bool corner = false;
        float lot = capital ? 36f : 28f, pitch = capital ? 39f : 31f, street = capital ? 13f : 9f, fit = capital ? 1f : 0.84f;
        int round = 0;
        for (float r = capital ? 62f : Size == Rank.Village ? 34f : 42f; r < Radius - (capital ? 22f : 12f); r += lot)
        {
            round++;
            int n = Mathf.FloorToInt(2f * Mathf.PI * r / pitch);
            for (int i = 0; i < n; i++)
            {
                float a = (i + Range(rng, -0.12f, 0.12f)) / n * Mathf.PI * 2f;
                float avenue = Mathf.Sin(a * 2f) * r * 0.5f; // metres off the nearest avenue, and which side
                if (Mathf.Abs(avenue) < street) { corner = true; continue; }
                Vector3 at = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * r;
                // The first corner lots belong to the places you can walk up to.
                if (corner && !Minor && r > (capital ? 80f : 50f) && (!HasGarage || capital && !HasBank))
                {
                    corner = false;
                    k.Part(Grade.Fixed); // these two can afford a shield
                    if (!HasGarage) { HasGarage = true; Garage(k, st, at, 90f - a * Mathf.Rad2Deg, rng, out garageDoor); }
                    else { HasBank = true; Bank(k, st, at, 90f - a * Mathf.Rad2Deg, rng, out bankDoor); }
                    yield return null;
                    continue;
                }
                corner = false;
                if (rng.NextDouble() < 0.12) continue;
                // A few giants among the inner lots; the capital has the most.
                bool giant = capital && (round == 1 ? i % 4 == 1 : round == 2 && i % (Size == Rank.Capital ? 5 : 8) == 2);
                float scale = giant ? Range(rng, 0.98f, 1.12f) : Mathf.Lerp(1.22f, 0.75f, r / Radius) * Range(rng, 0.88f, 1.12f) * fit;
                // Set back from the avenue: these are wider than the lot line.
                float clear = street * 0.62f + 13.5f * scale;
                if (Mathf.Abs(avenue) < clear && Size != Rank.Village)
                {
                    float turn = Mathf.Cos(a * 2f) > 0f ? 1f : -1f; // which way is away
                    a += turn * Mathf.Sign(avenue) * (clear - Mathf.Abs(avenue)) / r;
                    at = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * r;
                }
                // Downtown is towers; it thins to houses and yards at the edge.
                bool downtown = rng.NextDouble() < Mathf.Lerp(capital ? 1.15f : district ? 1.3f : Minor ? 0f : 0.7f, 0f, r / (Radius * (district ? 1.15f : 0.75f)));
                var from = giant ? st.crown : downtown ? st.core : edge;
                if (giant) giants.Add(new Vector2(at.x, at.z));
                Raise(k, st, giant ? from[giants.Count % from.Length] : from[rng.Next(from.Length)], at, 90f - a * Mathf.Rad2Deg, scale, rng);
                yield return null;
            }
        }
        // Street lamps down the avenues (dead posts in a silenced city).
        k.Part(Grade.Fixed);
        for (float r = 34f; r < Radius && Size != Rank.Village; r += 26f)
            for (int q = 0; q < 4; q++)
                for (int side = -1; side <= 1; side += 2)
                    st.Lamp(new Pen(k, KitMesh.Turn(q * 90f, new Vector3(side * 8f, 0f, r)), q * 90f + side * 90f, 1f, rng));
        yield return null;
        foreach (var _ in Streets(k, st, rng, street)) yield return null;
        if (!capital) yield break;
        const int lengths = 40;
        float ring = Radius - 6f, len = 2f * Mathf.PI * ring / lengths + 1f;
        for (int i = 0; i < lengths; i++)
        {
            float deg = (i + 0.5f) * 360f / lengths;
            if (Mathf.Abs(Mathf.DeltaAngle(deg * 4f, 0f)) < 40f) continue; // four gates
            k.Part(Grade.Heavy);
            st.Edge(new Pen(k, KitMesh.Turn(deg, Vector3.forward * ring), deg + 180f, 1f, rng), len, i);
            if (i % 8 == 7) yield return null;
        }
    }

    // What you see from the pavement: paved avenues with the local idea of a
    // centre line, a plaza, stalls, planters, benches and neon. In a silenced
    // city the paving is there and the lights aren't.
    System.Collections.IEnumerable Streets(KitMesh k, Architecture st, System.Random rng, float street)
    {
        bool village = Size == Rank.Village, capital = Size == Rank.Capital || Size == Rank.City;
        float half = village ? 3f : street * 0.62f, inner = village ? 16f : capital ? 46f : 29f, outer = Radius + 12f;
        k.Cyl(Vector3.zero, inner, inner, 0.05f, 28, st.paving);
        if (!village) st.Plaza(new Pen(k, Vector3.zero, 0f, 1f, rng), inner);
        for (int q = 0; q < 4; q++)
        {
            float yaw = q * 90f;
            for (float r = inner - 2f; r < outer; r += 24f) // in lengths, so the grain doesn't stretch
            {
                float len = Mathf.Min(24f, outer - r);
                Vector3 mid = KitMesh.Turn(yaw, Vector3.forward * (r + len * 0.5f));
                k.Box(mid, new Vector3(half * 2f, 0.08f, len), yaw, st.paving);
                st.Paving(new Pen(k, mid, yaw, 1f, rng), half, len, village);
                if (village) continue;
                for (int side = -1; side <= 1; side += 2)
                    k.Box(mid + KitMesh.Turn(yaw, Vector3.right * side * half), new Vector3(0.5f, 0.16f, len), yaw, st.kerb);
            }
        }
        if (village) yield break;
        yield return null;

        // Dressing along the kerb.
        for (int q = 0; q < 4; q++)
        {
            for (float r = inner + 5f; r < Radius - 8f; r += 15f)
                for (int side = -1; side <= 1; side += 2)
                {
                    float yaw = q * 90f, face = yaw - side * 90f; // looking at the road
                    Vector3 at = KitMesh.Turn(yaw, new Vector3(side * (half + 2.3f), 0f, r + Range(rng, -2f, 2f)));
                    if (Built(k, at, 1.6f) || Built(k, at + KitMesh.Turn(face, Vector3.forward * 2f), 0.4f)) continue;
                    double roll = rng.NextDouble() * (st.ruined ? 1.6 : 1.0);
                    if (st.ruined && roll > 0.68) continue;
                    k.Part(Grade.Light);
                    var p = new Pen(k, at, face, 1f, rng);
                    if (roll < 0.34) st.Stall(p, st.cloths[rng.Next(st.cloths.Length)]);
                    else if (roll < 0.52) st.Planter(p);
                    else if (roll < 0.68) st.Bench(p);
                    else if (roll < 0.84) Hologram(k, st, at, face, st.neon[rng.Next(st.neon.Length)], rng);
                    else // somebody's speeder
                    {
                        k.Box(at + Vector3.up * 0.45f, new Vector3(0.5f, 0.4f, 2.4f), yaw + 12f, st.walls[2 % st.walls.Length], 0.75f);
                        k.Box(at + Vector3.up * 0.35f + KitMesh.Turn(yaw + 12f, Vector3.back * 0.9f), new Vector3(1.1f, 0.35f, 0.9f), yaw + 12f, st.trim, 0.85f);
                        k.Box(at + Vector3.up * 0.3f, new Vector3(0.6f, 0.05f, 1.2f), yaw + 12f, st.accent);
                    }
                }
            yield return null;
        }
    }

    static bool Built(KitMesh k, Vector3 at, float room)
    {
        foreach (var s in k.Solids)
        {
            if (s.center.y - s.size.y * 0.5f > 3f) continue;
            float reach = (s.size.x + s.size.z) * 0.5f + room * 2f, dx = at.x - s.center.x, dz = at.z - s.center.z;
            if (dx * dx + dz * dz > reach * reach) continue; // nowhere near: most of the town
            Vector3 p = Quaternion.Euler(0f, -s.yaw, 0f) * (at - s.center);
            if (Mathf.Abs(p.x) < s.size.x * 0.5f + room && Mathf.Abs(p.z) < s.size.z * 0.5f + room) return true;
        }
        return false;
    }

    // ── Doors that open ──────────────────────────────────────────────────────

    public bool HasBank { get; private set; }
    public bool HasGarage { get; private set; }
    Vector3 bankDoor, garageDoor;
    public Vector3 BankDoor => transform.position + bankDoor;
    public Vector3 GarageDoor => transform.position + garageDoor;

    static readonly string[] shops = { "NOODLES", "BAR", "HOTEL", "ARCADE", "CLINIC", "PARTS", "TEA", "LOANS", "TATTOO", "REPAIRS", "CASINO", "DINER" };

    // Somewhere to stand: a lit ring of studs on the paving.
    static void Mat_(KitMesh k, Vector3 at, float r, Color col)
    {
        for (int i = 0; i < 16; i++) k.Box(at + KitMesh.Turn(i * 22.5f, Vector3.forward * r), new Vector3(0.7f, 0.2f, 0.16f), i * 22.5f, col);
    }

    // A strongroom. The house round it is local work; the step, the great round
    // door and the name over it are the bank's own, on every world.
    static void Bank(KitMesh k, Architecture st, Vector3 at, float yaw, System.Random rng, out Vector3 door)
    {
        Color stone = Color.Lerp(st.walls[0], new Color(0.2f, 0.21f, 0.24f), 0.6f), gold = st.ruined ? Architecture.Tone(st.kerb, 1.5f) : KitMesh.Glow(RGB(1f, 0.72f, 0.25f), 0.85f);
        stone.a = 1f;
        var p = new Pen(k, at, yaw, 1f, rng);
        p.Box(0f, 0f, 1f, 25f, 1f, 18f, st.trim, 0.98f);
        st.BankShell(p, stone, gold);
        // The vault door, seen end on: rings within rings.
        var facing = Quaternion.Euler(0f, yaw, 0f) * Quaternion.Euler(-90f, 0f, 0f);
        for (int i = 0; i < 4; i++)
        {
            float r = 3.3f - i * 0.75f;
            k.Loft(p.P(0f, 4.6f, -5.4f), facing, new[] { Vector3.zero, Vector3.up * (0.35f + i * 0.16f), Vector3.up * (0.4f + i * 0.16f) },
                   new[] { Vector2.one * r, Vector2.one * r * 0.97f, Vector2.one * 0.01f }, 24, i % 2 == 0 ? st.trim : i == 1 ? gold : stone);
        }
        k.Word(p.P(0f, st.BankSignY, st.BankSignZ), yaw, "BANK", 3.6f, gold);
        p.Solid(0f, 0f, 2f, 24f, 19f, 15f);
        door = p.P(0f, 0f, -9.5f);
        Mat_(k, door, 3f, gold);
    }

    // An open bay with the lights on and somebody's engine in pieces.
    static void Garage(KitMesh k, Architecture st, Vector3 at, float yaw, System.Random rng, out Vector3 door)
    {
        Color wall = Color.Lerp(st.walls[0], new Color(0.16f, 0.17f, 0.2f), 0.55f), sign = st.ruined ? Architecture.Tone(st.kerb, 1.5f) : KitMesh.Glow(RGB(0.3f, 0.95f, 1f), 0.9f);
        wall.a = 1f;
        var p = new Pen(k, at, yaw, 1f, rng);
        st.GarageShell(p, wall);
        p.Box(0f, 0f, 0f, 16f, 0.1f, 14f, new Color(wall.r * 0.6f, wall.g * 0.6f, wall.b * 0.6f, 1f));
        p.Slab(0f, 6.9f, 0f, 0f, 0f, 0f, 16.8f, 0.3f, 14.4f, wall);
        for (int i = -1; i <= 1; i++) p.Slab(i * 5f, 6.7f, 0f, 0f, 0f, 0f, 0.4f, 0.15f, 11f, st.lit);
        p.Box(0f, 7.1f, -8.4f, 18f, 0.25f, 0.2f, sign);
        p.Box(0f, 8.6f, -8.2f, 16f, 3.6f, 0.3f, RGB(0.05f, 0.06f, 0.08f));
        k.Word(p.P(0f, 9.2f, -8.5f), yaw, "GARAGE", 2.6f, sign);
        // Two arms over a stripped speeder, tool racks down the walls.
        p.Box(0f, 0.1f, 2f, 3f, 0.9f, 5f, st.trim, 0.85f);
        p.Blob(0f, 1.5f, 2f, 0.7f, 0.45f, 2.2f, st.walls[2 % st.walls.Length], 10, 6);
        for (int s = -1; s <= 1; s += 2)
        {
            p.Tube(s * 3.2f, 0f, 2.5f, s * 3f, 3.6f, 2.3f, 0.35f, 0.22f, st.trim, 8);
            p.Blob(s * 3f, 3.6f, 2.3f, 0.34f, 0.34f, 0.34f, st.accent, 8, 5);
            p.Tube(s * 3f, 3.6f, 2.3f, s * 1f, 2.3f, 1.8f, 0.2f, 0.1f, st.trim, 8);
            for (int i = 0; i < 4; i++) p.Box(s * 7.4f, 0f, -3f + i * 2.6f, 0.9f, 1.2f + (float)rng.NextDouble() * 1.8f, 1.7f, i % 2 == 0 ? st.trim : wall);
            p.Solid(s * 8.9f, 0f, 0f, 2f, 8f, 15f);
        }
        p.Solid(0f, 0f, 7f, 18f, 8f, 1.2f);
        p.Solid(0f, 7.4f, 0f, 18f, 3f, 15f);
        p.Solid(0f, 0f, 2f, 3f, 2f, 5f);
        door = p.P(0f, 0f, -5f);
        Mat_(k, door, 2.6f, sign);
    }

    // A screen on a post, or a tall neon blade.
    static void Hologram(KitMesh k, Architecture st, Vector3 at, float yaw, Color light, System.Random rng)
    {
        bool tall = rng.Next(2) == 0;
        st.SignPost(new Pen(k, at, yaw, 1f, rng), tall);
        Vector3 foot = at + Vector3.up * (tall ? 1.9f : 2.9f);
        var size = tall ? new Vector3(0.95f, 4.4f, 0.16f) : new Vector3(3.4f, 1.9f, 0.16f);
        k.Box(foot, size, yaw, RGB(0.05f, 0.06f, 0.08f));
        if (!tall)
        {
            string name = shops[rng.Next(shops.Length)];
            float h = Mathf.Min(1.1f, 3.1f / (name.Length * 4 - 1) * 5f);
            for (int face = 0; face < 2; face++)
                k.Word(foot + KitMesh.Turn(yaw + face * 180f, Vector3.back * 0.1f) + Vector3.up * (0.95f - h * 0.5f), yaw + face * 180f, name, h, light);
            k.Box(foot + Vector3.up * 1.9f, new Vector3(3.4f, 0.1f, 0.2f), yaw, light);
        }
        else for (int face = -1; face <= 1; face += 2)
            for (int i = 0; i < 5; i++) // bars of light: writing nobody from here can read
                k.Box(foot + KitMesh.Turn(yaw, new Vector3(0f, size.y * (0.08f + i * 0.18f), face * 0.09f)),
                      new Vector3(size.x * Range(rng, 0.35f, 0.85f), size.y * 0.11f, 0.04f), yaw, i == 2 ? st.lit : light);
        k.Solidify(at, new Vector3(0.7f, 5f, 0.7f), yaw);
    }

    void Raise(KitMesh k, Architecture st, Architecture.Form form, Vector3 at, float yaw, float s, System.Random rng)
    {
        k.Part(form.grade);
        var p = new Pen(k, at, yaw, s, rng);
        if (st.ruined)
        {
            // What's left: some of it down to rubble. Never the hall.
            bool gone = form != st.hall && System.Array.IndexOf(st.crown, form) < 0 && rng.NextDouble() < 0.22;
            st.Rubble(p, gone);
            if (gone) return;
        }
        form.draw(p);
    }

    // ── Traffic: skiffs on the ring roads, haulers above the roofs ───────────

    struct Craft { public Transform t; public float r, y, speed, phase; }
    Craft[] craft;
    Mesh mesh, craftMesh;

    void AddTraffic(Architecture st, System.Random rng, Material mat, int count)
    {
        var k = new KitMesh(6f);
        st.Craft(new Pen(k, Vector3.zero, 0f, 1f, rng));
        craftMesh = k.Build("Skiff");

        craft = new Craft[count];
        for (int i = 0; i < count; i++)
        {
            var go = new GameObject("Skiff");
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = craftMesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            bool high = i % 2 == 0;
            go.transform.localScale = Vector3.one * (high ? 1.8f : 1f);
            craft[i] = new Craft
            {
                t = go.transform,
                r = high ? Range(rng, Radius * 0.5f, Radius * 1.25f) : Radius + Range(rng, 6f, 22f),
                y = high ? Range(rng, Roof + 5f, Roof + 45f) : 4f,
                speed = Range(rng, 14f, 32f) * (rng.Next(2) == 0 ? -1f : 1f),
                phase = Range(rng, 0f, Mathf.PI * 2f),
            };
        }
        MoveTraffic(0f);
    }

    void Update()
    {
        var cam = Camera.main;
        if (craft == null || cam == null) return;
        if ((cam.transform.position - transform.position).sqrMagnitude < 2600f * 2600f) MoveTraffic(Time.time);
    }

    void MoveTraffic(float time)
    {
        for (int i = 0; i < craft.Length; i++)
        {
            float a = craft[i].phase + time * craft[i].speed / craft[i].r;
            Vector3 p = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * craft[i].r;
            Vector3 dir = new Vector3(-p.z, 0f, p.x) * Mathf.Sign(craft[i].speed);
            craft[i].t.localPosition = p + Vector3.up * (craft[i].y + Mathf.Sin(time * 0.9f + i) * 0.6f);
            craft[i].t.localRotation = Quaternion.LookRotation(dir);
        }
    }

    void OnDestroy()
    {
        if (mesh != null) Destroy(mesh);
        if (craftMesh != null) Destroy(craftMesh);
    }
}
