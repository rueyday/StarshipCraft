using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// Things people built out in the country, between the towns: the reason to turn
// aside. Like a town, a site is a record from the start and stands up when you
// come near (SurfaceWorld.Stream); it is one mesh, box colliders, and a few
// parts that move. Everything is local to the pad: y = 0 is level ground.
// On the silenced worlds nothing is lit and nothing turns.
public class Site : MonoBehaviour
{
    public enum Kind { Windfarm, Solar, Mine, Wreck, Dishes, Colossus, Temple, Tether, Farm, Walker, Stones }

    public string Name;
    public Kind Form;
    public Vector2 Home;           // canonical position, metres from surface centre
    public float Radius, Ground, Top;
    public bool Raised { get; private set; }

    WeatherKind world;
    int seed;
    Material mat;
    bool dead;
    Color wall, dark, trim, lit, accent;

    struct Part { public Transform t; public Vector3 axis; public float speed; public float climb; }
    readonly List<Part> parts = new List<Part>();
    readonly List<Mesh> meshes = new List<Mesh>();

    // Footprint, and how high it stands.
    public static float Size(Kind k)
    {
        switch (k)
        {
            case Kind.Windfarm: return 175f;
            case Kind.Solar:    return 125f;
            case Kind.Mine:     return 130f;
            case Kind.Wreck:    return 150f;
            case Kind.Dishes:   return 120f;
            case Kind.Colossus: return 60f;
            case Kind.Temple:   return 92f;
            case Kind.Tether:   return 95f;
            case Kind.Farm:     return 105f;
            case Kind.Walker:   return 62f;
            default:            return 70f;
        }
    }

    static float Height(Kind k)
    {
        switch (k)
        {
            case Kind.Windfarm: return 112f;
            case Kind.Solar:    return 95f;
            case Kind.Mine:     return 78f;
            case Kind.Wreck:    return 82f;
            case Kind.Dishes:   return 58f;
            case Kind.Colossus: return 128f;
            case Kind.Temple:   return 105f;
            case Kind.Tether:   return 640f;
            case Kind.Farm:     return 36f;
            case Kind.Walker:   return 78f;
            default:            return 46f;
        }
    }

    // What each world has, repeats weighting the draw.
    public static Kind[] On(WeatherKind w)
    {
        switch (w)
        {
            case WeatherKind.Dust:   return new[] { Kind.Mine, Kind.Wreck, Kind.Walker, Kind.Solar, Kind.Colossus, Kind.Windfarm, Kind.Wreck, Kind.Mine, Kind.Temple };
            case WeatherKind.Snow:   return new[] { Kind.Walker, Kind.Dishes, Kind.Wreck, Kind.Mine, Kind.Windfarm, Kind.Colossus };
            case WeatherKind.Ember:  return new[] { Kind.Temple, Kind.Wreck, Kind.Colossus, Kind.Mine, Kind.Stones, Kind.Walker };
            case WeatherKind.Aurora: return new[] { Kind.Temple, Kind.Stones, Kind.Colossus, Kind.Dishes, Kind.Farm, Kind.Stones };
            case WeatherKind.Quiet:  return new[] { Kind.Stones, Kind.Colossus, Kind.Wreck, Kind.Temple, Kind.Dishes };
            default:                 return new[] { Kind.Farm, Kind.Windfarm, Kind.Dishes, Kind.Colossus, Kind.Solar, Kind.Farm, Kind.Wreck, Kind.Stones };
        }
    }

    public static Site Create(Transform parent, WeatherKind world, Kind form, int index, Vector2 home, float ground, int seed, Material mat)
    {
        var go = new GameObject("Site");
        go.transform.SetParent(parent, false);
        go.transform.localPosition = new Vector3(home.x, ground, home.y);
        var s = go.AddComponent<Site>();
        s.world = world;
        s.Form = form;
        s.Home = home;
        s.Ground = ground;
        s.Radius = Size(form);
        s.Top = Height(form);
        s.seed = seed;
        s.mat = mat;
        s.dead = Settlement.Ruined(world);
        s.Name = NameOf(world, form, index);
        go.name = "Site " + s.Name;
        s.Paints();
        return s;
    }

    public static string NameOf(WeatherKind w, Kind form, int index)
    {
        if (form == Kind.Tether) return "THE TETHER";
        var words = Biomes.Words(w);
        string word = words[(index * 7 + (int)form * 3) % words.Length];
        string[] what;
        switch (form)
        {
            case Kind.Windfarm: what = new[] { "WINDFARM", "SAILS", "TURBINES" }; break;
            case Kind.Solar:    what = new[] { "SUN MILL", "MIRRORFIELD", "HELIOSTAT" }; break;
            case Kind.Mine:     what = Settlement.Ruined(w) ? new[] { "DEAD WORKS", "LAST SHIFT", "COLD PIT" } : new[] { "DIGGINGS", "REFINERY", "DEEP WORKS" }; break;
            case Kind.Dishes:   what = Settlement.Ruined(w) ? new[] { "DEAF ARRAY", "UNHEARD", "LISTENERS" } : new[] { "ARRAY", "LISTENING POST", "SKY EARS" }; break;
            case Kind.Colossus: what = new[] { "WARDEN", "SENTINEL", "OLD KING", "KEEPER" }; break;
            case Kind.Temple:   what = new[] { "TEMPLE", "STAIR", "SANCTUM" }; break;
            case Kind.Farm:     what = w == WeatherKind.Aurora ? new[] { "LIGHT GARDENS", "TERRARIUM" } : new[] { "GLASSHOUSES", "GROWERS", "ACRES" }; break;
            case Kind.Walker:   what = new[] { "WALKER", "STRIDER", "IRON BEAST" }; break;
            case Kind.Stones:   what = new[] { "STONES", "CIRCLE", "ELDERS" }; break;
            default: // ships keep their own names
                string[] ships = { "GRACE OF CALLUM", "PATIENT HAND", "ORRERY", "SECOND DAWN", "IRON PSALM", "NIGHT HARVEST", "LONG WAY HOME",
                                   "SAINT VERITY", "UNBROKEN", "FAIR WARNING", "MERIDIAN", "BRIGHT COMPANY", "LAST ARGUMENT", "HOLLOW CROWN",
                                   "PILGRIM STAR", "HONEST TRADE", "BURNING GLASS", "COLD COMFORT", "MARIGOLD", "STEADFAST", "WINTER QUEEN", "ANY PORT",
                                   "CROWN OF VASH", "TENTH FOUNDRY", "NO REGRETS", "EVENTIDE", "SWIFT JUSTICE" };
                return "WRECK OF THE " + ships[(index * 5 + (int)w * 3) % ships.Length];
        }
        return "THE " + word + " " + what[(index / 2) % what.Length];
    }

    static Color C(float r, float g, float b) => new Color(r, g, b, 1f);

    void Paints()
    {
        var warm = KitMesh.Glow(C(1f, 0.72f, 0.35f));
        switch (world)
        {
            case WeatherKind.Dust:   wall = C(0.62f, 0.5f, 0.36f); trim = C(0.34f, 0.27f, 0.2f); accent = KitMesh.Glow(C(1f, 0.4f, 0.12f)); break;
            case WeatherKind.Snow:   wall = C(0.58f, 0.63f, 0.7f); trim = C(0.24f, 0.29f, 0.35f); accent = KitMesh.Glow(C(0.35f, 0.8f, 1f)); break;
            case WeatherKind.Ember:  wall = C(0.24f, 0.21f, 0.2f); trim = C(0.12f, 0.11f, 0.11f); break;
            case WeatherKind.Aurora: wall = C(0.5f, 0.62f, 0.64f); trim = C(0.2f, 0.32f, 0.34f); accent = KitMesh.Glow(C(0.4f, 1f, 0.8f)); break;
            case WeatherKind.Quiet:  wall = C(0.3f, 0.3f, 0.32f); trim = C(0.15f, 0.15f, 0.17f); break;
            default:                 wall = C(0.66f, 0.64f, 0.56f); trim = C(0.28f, 0.33f, 0.26f); accent = KitMesh.Glow(C(0.4f, 0.75f, 1f)); break;
        }
        dark = C(0.05f, 0.05f, 0.06f);
        lit = dead ? dark : warm;
        if (dead) accent = dark;
    }

    // ── Up and down ──────────────────────────────────────────────────────────

    public Breakage Walls { get; private set; }
    readonly HashSet<int> fallen = new HashSet<int>();
    public void Fell(int part, Vector3 way) { if (part < 0) return; if (Raised && part < Walls.Count && !Crew.Replaying) Walls.Topple(part, way); else fallen.Add(part); }
    // Blades, dishes and wheels, and the part of the place that holds them up.
    readonly List<KeyValuePair<Transform, int>> riders = new List<KeyValuePair<Transform, int>>();

    Transform On(int part, Transform moving) { riders.Add(new KeyValuePair<Transform, int>(moving, part)); return moving; }

    public IEnumerator Raise()
    {
        if (Raised) yield break;
        Lower();
        var rng = new System.Random(seed);
        var k = new KitMesh(12f);
        foreach (var _ in Draw(k, rng)) yield return null;
        var mesh = Keep(k.Build(name));
        gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
        gameObject.AddComponent<MeshRenderer>().sharedMaterial = mat;
        yield return null;
        Walls = Breakage.On(gameObject, mesh, mat, k, fallen);
        foreach (var r in riders) Walls.Carries(r.Value, r.Key);
        riders.Clear();
        var job = Walls.Harden(k);
        while (job.MoveNext()) yield return null;
        Raised = true;
    }

    public void Lower()
    {
        Raised = false;
        parts.Clear();
        riders.Clear();
        for (int i = transform.childCount - 1; i >= 0; i--) DestroyImmediate(transform.GetChild(i).gameObject);
        var r = GetComponent<MeshRenderer>();
        if (r != null) DestroyImmediate(r);
        var f = GetComponent<MeshFilter>();
        if (f != null) DestroyImmediate(f);
        foreach (var m in meshes) if (m != null) DestroyImmediate(m);
        meshes.Clear();
    }

    void OnDestroy() { foreach (var m in meshes) if (m != null) Destroy(m); }

    Mesh Keep(Mesh m) { meshes.Add(m); return m; }

    Transform Moving(string what, Mesh mesh, Vector3 at, Quaternion rot, Vector3 axis, float speed, float climb = 0f)
    {
        var go = new GameObject(what);
        go.transform.SetParent(transform, false);
        go.transform.localPosition = at;
        go.transform.localRotation = rot;
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        go.AddComponent<MeshRenderer>().sharedMaterial = mat;
        if (!dead) parts.Add(new Part { t = go.transform, axis = axis, speed = speed, climb = climb });
        return go.transform;
    }

    void Update()
    {
        if (!Raised) return;
        for (int i = 0; i < parts.Count; i++)
        {
            var p = parts[i];
            if (p.t == null) continue; // shot down
            if (p.climb > 0f) // up and down a cable
            {
                float y = Mathf.PingPong(Time.time * p.speed + i * 210f, p.climb);
                p.t.localPosition = new Vector3(p.t.localPosition.x, 22f + y, p.t.localPosition.z);
            }
            else p.t.Rotate(p.axis, p.speed * Time.deltaTime, Space.Self);
        }
    }

    static float R(System.Random rng, float a, float b) => a + (b - a) * (float)rng.NextDouble();
    static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);

    IEnumerable Draw(KitMesh k, System.Random rng)
    {
        switch (Form)
        {
            case Kind.Windfarm: return Windfarm(k, rng);
            case Kind.Solar:    return Solar(k, rng);
            case Kind.Mine:     return Mine(k, rng);
            case Kind.Wreck:    return Wreck(k, rng);
            case Kind.Dishes:   return Dishes(k, rng);
            case Kind.Colossus: return Colossus(k, rng);
            case Kind.Temple:   return Temple(k, rng);
            case Kind.Tether:   return Tether(k, rng);
            case Kind.Farm:     return Farm(k, rng);
            case Kind.Walker:   return Walker(k, rng);
            default:            return Stones(k, rng);
        }
    }

    // A hut with its lights on, so there is somebody to have built the thing.
    void Hut(KitMesh k, Vector3 at, float yaw, System.Random rng)
    {
        k.Part(Grade.Solid);
        var size = V(9f, 4.6f, 7f);
        k.Box(at, size, yaw, wall, 0.95f);
        k.Box(at + Vector3.up * 4.6f, V(10f, 0.6f, 8f), yaw, trim);
        k.Windows(at, size, yaw, 1, 3, lit, dark, 0.8f, rng);
        k.Box(at + KitMesh.Turn(yaw, V(3f, 5.2f, 2f)), V(2f, 1.4f, 2f), yaw, trim);
        k.Cyl(at + KitMesh.Turn(yaw, V(-3f, 5.2f, 2f)), 0.15f, 0.06f, 6f, 5, trim);
        k.Solidify(at, size, yaw);
    }

    // ── The things themselves ────────────────────────────────────────────────

    IEnumerable Windfarm(KitMesh k, System.Random rng)
    {
        var b = new KitMesh(12f);
        for (int i = 0; i < 3; i++) // three blades, thin at the tip, pitched into the wind
        {
            var q = Quaternion.Euler(0f, 0f, i * 120f);
            b.Slab(q * V(0f, 19f, 0f), q * Quaternion.Euler(0f, 22f, 0f), V(3.4f, 34f, 0.5f), wall * 1.15f, 0.3f);
        }
        b.Blob(Vector3.zero, V(2.2f, 2.2f, 3f), Quaternion.identity, trim);
        var blades = Keep(b.Build("Rotor"));
        float wind = R(rng, 0f, 360f);
        for (int i = 0; i < 9; i++)
        {
            float a = i * 137.5f, r = 24f + 135f * Mathf.Sqrt(i / 9f);
            Vector3 at = KitMesh.Turn(a, Vector3.forward * r);
            float h = R(rng, 58f, 72f);
            int part = k.Part(Grade.Solid);
            k.Cyl(at, 6f, 5f, 1.4f, 14, trim);
            k.Cyl(at, 2.8f, 1.3f, h, 14, wall);
            for (int j = 1; j < 4; j++) k.Cyl(at + Vector3.up * h * j * 0.24f, 2.75f - j * 0.3f, 2.75f - j * 0.3f, 0.5f, 14, trim);
            k.Slab(at + V(0f, h + 1.2f, 0f), Quaternion.Euler(0f, wind, 0f), V(4f, 3.8f, 11f), wall);
            k.Box(at + V(0f, h + 3f, 0f), V(0.7f, 1f, 0.7f), 0f, dead ? dark : KitMesh.Glow(C(1f, 0.2f, 0.15f)));
            k.Box(at + KitMesh.Turn(wind, V(0f, 0f, -2.6f)), V(1.6f, 3f, 0.4f), wind, dark);
            k.Solidify(at, V(4.6f, h, 4.6f));
            var hub = Quaternion.Euler(0f, wind, 0f) * Quaternion.Euler(0f, 0f, R(rng, 0f, 120f));
            On(part, Moving("Rotor", blades, at + V(0f, h + 1.2f, 0f) + KitMesh.Turn(wind, Vector3.forward * 7.6f), hub, Vector3.forward, R(rng, 38f, 62f)));
            if (i % 3 == 2) yield return null;
        }
        Hut(k, V(34f, 0f, -30f), wind, rng);
    }

    IEnumerable Solar(KitMesh k, System.Random rng)
    {
        // Mirrors in rings, every one throwing its light at the top of the tower.
        const float H = 74f;
        for (int ring = 0; ring < 6; ring++)
        {
            float r = 38f + ring * 15f;
            int n = Mathf.RoundToInt(r * 0.42f);
            for (int i = 0; i < n; i++)
            {
                float deg = (i + ring * 0.5f) * 360f / n;
                if (Mathf.Abs(Mathf.DeltaAngle(deg, 0f)) < 7f) continue; // the way in
                Vector3 at = KitMesh.Turn(deg, Vector3.forward * r);
                Vector3 toTower = (V(0f, H, 0f) - at).normalized, half = (toTower + V(0.35f, 0.9f, 0.2f).normalized).normalized;
                k.Part(Grade.Light);
                k.Cyl(at, 0.35f, 0.3f, 4.6f, 6, trim);
                k.Slab(at + Vector3.up * 5f, Quaternion.FromToRotation(Vector3.up, half), V(8.6f, 0.3f, 7f), dead ? dark : C(0.5f, 0.66f, 0.86f));
                k.Solidify(at, V(1f, 5f, 1f));
            }
            yield return null;
        }
        k.Part(Grade.Heavy);
        k.Cyl(Vector3.zero, 11f, 8f, 5f, 16, trim);
        k.Cyl(Vector3.zero, 5f, 3.4f, H, 16, wall);
        for (int i = 0; i < 4; i++) k.Box(KitMesh.Turn(i * 90f, Vector3.forward * 8f), V(1.4f, H * 0.8f, 5f), i * 90f, trim, 0.4f, KitMesh.Turn(i * 90f, Vector3.back * 4f));
        k.Cyl(V(0f, H - 4f, 0f), 6f, 7f, 3f, 16, trim);
        k.Cyl(V(0f, H - 1f, 0f), 5.4f, 5.4f, 10f, 16, dead ? dark : KitMesh.Glow(C(1f, 0.93f, 0.7f)));
        k.Dome(V(0f, H + 9f, 0f), 6f, 4f, 16, trim);
        k.Solidify(Vector3.zero, V(11f, H + 10f, 11f));
        Hut(k, V(9f, 0f, 24f), 0f, rng);
    }

    IEnumerable Mine(KitMesh k, System.Random rng)
    {
        // Spoil heaps round the edge, the big wheel in the middle of them.
        for (int i = 0; i < 9; i++)
        {
            float deg = i * 40f + R(rng, -8f, 8f);
            if (i == 0) continue; // the road in
            Vector3 at = KitMesh.Turn(deg, Vector3.forward * R(rng, 96f, 112f));
            float r = R(rng, 13f, 22f);
            k.Part(Grade.Heavy);
            k.Cyl(at - Vector3.up, r, r * 0.12f, r * 0.78f, 11, Color.Lerp(trim, wall, R(rng, 0f, 0.6f)), deg);
            k.Solidify(at, V(r * 1.1f, r * 0.42f, r * 1.1f), deg);
        }
        yield return null;
        // Bucket-wheel digger: tracks, a turntable, a long boom and its counterweight.
        float yaw = R(rng, 0f, 360f);
        int digger = k.Part(Grade.Heavy);
        System.Func<float, float, float, Vector3> P = (x, y, z) => V(-34f, 0f, -14f) + KitMesh.Turn(yaw, V(x, y, z));
        for (int s = -1; s <= 1; s += 2)
        {
            k.Box(P(s * 9f, 0f, 0f), V(5f, 4.4f, 30f), yaw, dark, 0.92f);
            for (int i = 0; i < 6; i++) k.Slab(P(s * 11.6f, 2.2f, -11f + i * 4.4f), Quaternion.Euler(0f, yaw, 0f) * Quaternion.Euler(0f, 0f, 90f), V(3f, 0.4f, 3f), trim);
            k.Solidify(P(s * 9f, 0f, 0f), V(5.4f, 4.4f, 30f), yaw);
        }
        k.Cyl(P(0f, 4.4f, 0f), 9f, 8f, 3f, 18, trim);
        k.Box(P(0f, 7.4f, -2f), V(13f, 11f, 17f), yaw, wall, 0.88f);
        k.Windows(P(0f, 7.4f, -2f), V(13f, 11f, 17f), yaw, 2, 5, lit, dark, 0.7f, rng);
        k.Box(P(0f, 18f, 0f), V(3f, 24f, 3f), yaw, trim, 0.6f);
        k.Solidify(P(0f, 4.4f, -2f), V(14f, 15f, 18f), yaw);
        for (int s = -1; s <= 1; s += 2)
        {
            k.Tube(P(s * 3f, 14f, 6f), P(s * 1.6f, 11f, 50f), 0.9f, 0.7f, wall);
            k.Tube(P(s * 3f, 19f, 6f), P(s * 1.6f, 14f, 50f), 0.6f, 0.5f, wall);
            k.Tube(P(0f, 41f, 0f), P(s * 1.6f, 14f, 46f), 0.25f, 0.25f, trim, 5);
            k.Tube(P(0f, 41f, 0f), P(s * 3f, 14f, -30f), 0.25f, 0.25f, trim, 5);
            for (int i = 0; i < 9; i++) k.Tube(P(s * 2.8f, 13.7f - i * 0.3f, 9f + i * 4.6f), P(s * 2.6f, 17.8f - i * 0.5f, 11.3f + i * 4.6f), 0.3f, 0.3f, trim, 5);
        }
        k.Box(P(0f, 10f, -30f), V(10f, 7f, 8f), yaw, trim); // counterweight
        k.Tube(P(0f, 13f, -10f), P(0f, 14f, -28f), 1.4f, 1.2f, wall);
        yield return null;
        var w = new KitMesh(12f);
        w.Cyl(V(0f, -1.5f, 0f), 9f, 9f, 3f, 20, wall);
        for (int i = 0; i < 12; i++) w.Slab(KitMesh.Turn(i * 30f, Vector3.forward * 10.4f), Quaternion.Euler(0f, i * 30f, 0f) * Quaternion.Euler(0f, 28f, 0f), V(3.4f, 4f, 3.6f), trim, 0.8f);
        w.Cyl(V(0f, -2.2f, 0f), 2.4f, 2.4f, 4.4f, 12, accent);
        On(digger, Moving("Digging wheel", Keep(w.Build("Digging wheel")), P(0f, 12.4f, 55f), Quaternion.Euler(0f, yaw, 0f) * Quaternion.Euler(0f, 0f, 90f), Vector3.up, 26f));
        k.Solidify(P(0f, 0f, 55f), V(6f, 24f, 22f), yaw);
        // The works: columns, tanks, a flare stack and the pipes between them.
        Vector3 last = V(30f, 5f, 22f);
        for (int i = 0; i < 7; i++)
        {
            Vector3 at = V(26f + (i % 3) * 19f, 0f, 14f + (i / 3) * 21f);
            bool tank = i % 2 == 0;
            k.Part(Grade.Solid);
            float r = tank ? 7.4f : 3.2f, h = tank ? 11f : R(rng, 26f, 42f);
            k.Cyl(at, r, r, h, 16, tank ? wall : trim);
            k.Dome(at + Vector3.up * h, r, r * 0.4f, 16, trim);
            for (float y = 5f; y < h; y += 6f) k.Cyl(at + Vector3.up * y, r * 1.08f, r * 1.08f, 0.5f, 16, tank ? trim : wall);
            if (!tank) k.WindowRing(at, r * 1.06f, h * 0.72f, 5, 1f, 1f, lit, dark, 0.8f, rng);
            k.Solidify(at, V(r * 1.7f, h, r * 1.7f));
            k.Tube(last, at + Vector3.up * 5f, 0.6f, 0.6f, wall, 6);
            k.Tube(last + Vector3.up * 1.6f, at + Vector3.up * 6.6f, 0.35f, 0.35f, accent, 6);
            last = at + Vector3.up * 5f;
        }
        Vector3 flare = V(66f, 0f, 60f);
        k.Part(Grade.Solid);
        k.Cyl(flare, 2.4f, 1.1f, 60f, 10, trim);
        k.Cyl(flare + Vector3.up * 60f, 1.8f, 0.1f, dead ? 0.5f : 11f, 8, dead ? dark : KitMesh.Glow(C(1f, 0.5f, 0.12f)));
        k.Solidify(flare, V(4f, 60f, 4f));
        k.Part(Grade.Solid);
        k.Slab(V(2f, 9f, 22f), Quaternion.LookRotation(V(56f, 14f, 6f)), V(4f, 0.8f, 58f), trim); // conveyor
        for (int i = 0; i < 4; i++) k.Cyl(V(-18f + i * 13f, 0f, 20f + i * 1.4f), 0.5f, 0.5f, 4f + i * 3.2f, 6, trim);
        yield return null;
        Hut(k, V(16f, 0f, -44f), 20f, rng);
        Hut(k, V(36f, 0f, -52f), -15f, rng);
    }

    // A capital ship that came down nose first and broke its back.
    IEnumerable Wreck(KitMesh k, System.Random rng)
    {
        float yaw = R(rng, 0f, 360f);
        Color hull = Color.Lerp(wall, C(0.36f, 0.37f, 0.4f), 0.72f), burnt = Color.Lerp(trim, dark, 0.45f);
        // Stern half: engines in the air. Fore half: sheared off, on its side.
        var stern = Quaternion.Euler(0f, yaw, 0f) * Quaternion.Euler(-68f, 0f, 9f); // up axis runs aft along the ship
        var bow = Quaternion.Euler(0f, yaw + 24f, 0f) * Quaternion.Euler(84f, 0f, -22f);
        Vector3 brk = KitMesh.Turn(yaw, V(0f, 6f, -14f)), nose = KitMesh.Turn(yaw, V(6f, 5f, 24f));
        k.Loft(brk, stern, new[] { V(0f, -14f, 0f), V(0f, 0f, 0f), V(0f, 26f, 1f), V(0f, 62f, 1f), V(0f, 92f, 0f), V(0f, 100f, 0f) },
               new[] { V2(13f, 9f), V2(17f, 12f), V2(20f, 14f), V2(21f, 13f), V2(18f, 12f), V2(15f, 10f) }, 14, hull);
        k.Loft(nose, bow, new[] { V(0f, 0f, 0f), V(0f, 20f, 0f), V(0f, 52f, 0f), V(0f, 82f, 2f), V(0f, 96f, 4f) },
               new[] { V2(16f, 11f), V2(17f, 11f), V2(13f, 9f), V2(7f, 5f), V2(0.5f, 0.5f) }, 14, hull);
        yield return null;
        // Bare frames in the gap, and bulkheads closing the broken ends.
        for (int half = 0; half < 2; half++)
        {
            var q = half == 0 ? stern : bow;
            Vector3 at = half == 0 ? brk : nose;
            k.Slab(at + q * Vector3.up * 2f, q, V(half == 0 ? 25f : 23f, 0.6f, half == 0 ? 17f : 15f), dark);
            for (int i = 0; i < 7; i++)
            {
                float a = i / 7f * 360f + 12f;
                Vector3 edge = q * (Quaternion.Euler(0f, a, 0f) * V(0f, 0f, half == 0 ? 13f : 12f));
                k.Slab(at + edge - q * Vector3.up * R(rng, 2f, 7f), q * Quaternion.Euler(R(rng, -14f, 14f), a, R(rng, -14f, 14f)), V(1.1f, R(rng, 9f, 19f), 0.9f), burnt, 0.5f);
            }
        }
        // Armour belts, a bridge tower, gun decks, and the engine block.
        for (int i = 0; i < 5; i++)
            for (int s = -1; s <= 1; s += 2)
                k.Slab(brk + stern * V(s * 20f, 16f + i * 15f, 0f), stern, V(3.4f, 12.5f, 15f), i % 2 == 0 ? wall : hull, 0.9f);
        k.Slab(brk + stern * V(0f, 66f, 17f), stern, V(12f, 20f, 10f), hull, 0.8f);
        k.Slab(brk + stern * V(0f, 70f, 25f), stern, V(17f, 9f, 6f), wall, 0.8f);
        for (int i = 0; i < 7; i++) k.Slab(brk + stern * V(-7f + i * 2.4f, 65.6f, 25f), stern, V(1.4f, 0.3f, 3f), dark);
        for (int i = 0; i < 4; i++)
        {
            Vector3 deck = brk + stern * V(i % 2 == 0 ? -9f : 9f, 20f + (i / 2) * 22f, 14f);
            k.Blob(deck, V(4f, 4f, 3f), stern, trim);
            for (int s = -1; s <= 1; s += 2) k.Tube(deck + stern * V(s * 1.2f, 0f, 1.6f), deck + stern * V(s * 1.2f, -13f, 4f + i), 0.55f, 0.4f, trim, 7);
        }
        yield return null;
        for (int i = 0; i < 5; i++)
        {
            Vector3 bell = brk + stern * V(i == 4 ? 0f : i % 2 == 0 ? -9f : 9f, 99f, i == 4 ? 0f : i < 2 ? -5f : 5f);
            k.Bowl(bell, stern, i == 4 ? 5.4f : 4f, i == 4 ? 9f : 7f, 14, trim, burnt);
        }
        // Plate seams, blown-off skin with the frames showing, and gutted decks in the break.
        for (int half = 0; half < 2; half++)
        {
            var q = half == 0 ? stern : bow;
            Vector3 at = half == 0 ? brk : nose;
            float len = half == 0 ? 94f : 78f, w0 = half == 0 ? 20.6f : 16.6f, d0 = half == 0 ? 13.4f : 10.8f;
            for (int i = 0; i < 9; i++)
            {
                float y = 5f + i * len / 9f, thin = half == 0 ? 1f : Mathf.Lerp(1f, 0.42f, Mathf.Clamp01((i - 3f) / 6f));
                if (i == 3 || i == 6) // the skin is gone here
                {
                    for (int r = 0; r < 12; r++)
                    {
                        float a = r * 30f * Mathf.Deg2Rad;
                        Vector3 rib = V(Mathf.Cos(a) * w0 * thin * 1.02f, y, Mathf.Sin(a) * d0 * thin * 1.02f);
                        if (rib.z > -d0 * 0.3f) k.Slab(at + q * rib, q * Quaternion.Euler(0f, 90f - r * 30f, 0f), V(6.6f, 7.4f, 0.5f), dark);
                        k.Slab(at + q * (rib * 1.02f), q * Quaternion.Euler(0f, 90f - r * 30f, 0f), V(0.9f, 9.4f, 1.2f), burnt);
                    }
                    continue;
                }
                k.Loft(at + q * V(0f, y, half == 0 ? 0.8f : 0f), q, new[] { Vector3.zero, Vector3.up * 1.1f }, new[] { V2(w0 * thin * 1.03f, d0 * thin * 1.05f), V2(w0 * thin * 1.03f, d0 * thin * 1.05f) }, 14, i % 2 == 0 ? burnt : wall);
                for (int g = 0; g < 4; g++) // hatches, vents, stubs of aerials
                {
                    float a = R(rng, 20f, 160f) * Mathf.Deg2Rad;
                    k.Slab(at + q * V(Mathf.Cos(a) * w0 * thin, y + R(rng, 2f, 7f), Mathf.Sin(a) * d0 * thin), q * Quaternion.Euler(0f, 90f - a * Mathf.Rad2Deg, 0f), V(R(rng, 1f, 4f), R(rng, 1.4f, 5f), R(rng, 0.8f, 2.6f)), g % 2 == 0 ? trim : burnt, 0.8f);
                }
            }
            for (int i = 0; i < 4; i++) // decks, bent where she tore
                k.Slab(at + q * V(0f, -3f - (i % 2) * 3f, -7.5f + i * 5f), q * Quaternion.Euler(R(rng, -22f, 10f), 0f, R(rng, -6f, 6f)), V(24f - Mathf.Abs(i - 1.5f) * 6f, R(rng, 9f, 15f), 0.6f), i % 2 == 0 ? trim : burnt, 0.8f);
        }
        // Down one flank, the hole that did it, still ticking as it cools.
        k.Blob(brk + stern * V(-20.5f, 38f, 3f), V(3f, 11f, 7f), stern, dark, 9, 6);
        if (!dead) for (int i = 0; i < 6; i++) k.Slab(brk + stern * V(-22.6f, 30f + i * 3.2f, 1f + (i * 5) % 6), stern * Quaternion.Euler(R(rng, -40f, 40f), 0f, 0f), V(0.5f, 3f, 0.4f), KitMesh.Glow(C(1f, 0.42f, 0.1f), 0.8f));
        // The furrow it ploughed, and what fell off on the way.
        for (int i = 0; i < 26; i++)
        {
            Vector3 at = KitMesh.Turn(yaw + R(rng, -40f, 40f) + (i % 2 == 0 ? 0f : 180f), Vector3.forward * R(rng, 40f, 138f));
            float s = R(rng, 1.5f, 6f);
            if (i % 3 == 0) k.Rock(at, s, rng, burnt);
            else k.Slab(at + Vector3.up * s * 0.3f, Quaternion.Euler(R(rng, -45f, 45f), R(rng, 0f, 360f), R(rng, -30f, 30f)), V(s * 2f, 0.5f, s), i % 3 == 1 ? hull : wall);
        }
        // Boxes up the inside of each half.
        for (int i = 0; i < 6; i++)
        {
            Vector3 mid = brk + stern * V(0f, 6f + i * 17f, 0f);
            float h = Mathf.Min(26f, mid.y + 13f);
            k.Solidify(V(mid.x, Mathf.Max(0f, mid.y - 13f), mid.z), V(36f, h, 19f), yaw);
        }
        for (int i = 0; i < 5; i++)
        {
            Vector3 mid = nose + bow * V(0f, 8f + i * 18f, 0f);
            k.Solidify(V(mid.x, 0f, mid.z), V(30f - i * 5f, Mathf.Max(5f, 15f - i * 2f), 18f), yaw + 24f);
        }
    }

    static Vector2 V2(float x, float y) => new Vector2(x, y);

    IEnumerable Dishes(KitMesh k, System.Random rng)
    {
        var d = new KitMesh(12f);
        d.Bowl(Vector3.zero, Quaternion.Euler(48f, 0f, 0f), 17f, 5.4f, 28, trim, wall * 1.1f);
        Vector3 focus = Quaternion.Euler(48f, 0f, 0f) * Vector3.up * 15f;
        for (int i = 0; i < 3; i++) d.Tube(Quaternion.Euler(48f, 0f, 0f) * (KitMesh.Turn(i * 120f, Vector3.forward * 13f) + Vector3.up * 3.4f), focus, 0.25f, 0.2f, trim, 5);
        d.Blob(focus, V(1.4f, 1.4f, 1.4f), Quaternion.identity, accent);
        d.Slab(V(0f, -3f, 0f), Quaternion.identity, V(9f, 5f, 6f), trim);
        var dish = Keep(d.Build("Dish"));
        float look = R(rng, 0f, 360f);
        for (int i = 0; i < 7; i++)
        {
            Vector3 at = i == 0 ? Vector3.zero : KitMesh.Turn(i * 60f, Vector3.forward * 80f);
            float h = i == 0 ? 25f : 17f, s = i == 0 ? 1.5f : 1f;
            int part = k.Part(i == 0 ? Grade.Heavy : Grade.Solid);
            k.Cyl(at, 8f * s, 6f * s, 3f, 14, trim);
            k.Cyl(at, 4f * s, 3f * s, h, 14, wall);
            k.WindowRing(at, 3.6f * s, h * 0.45f, 6, 1.2f, 1.2f, lit, dark, 0.7f, rng);
            k.Solidify(at, V(8f, h + 6f, 8f) * 1f);
            var t = On(part, Moving("Dish", dish, at + Vector3.up * (h + 5f * s), Quaternion.Euler(0f, dead ? R(rng, 0f, 360f) : look, 0f), Vector3.up, 3.2f));
            t.localScale = Vector3.one * s;
            k.Part(Grade.Fixed);
            if (i > 0) k.Slab(at * 0.5f + Vector3.up * 0.1f, Quaternion.LookRotation(at), V(1.4f, 0.3f, 70f), trim); // cable run
        }
        yield return null;
        Hut(k, V(28f, 0f, 14f), 60f, rng);
        Hut(k, V(-26f, 0f, 20f), -40f, rng);
    }

    // Somebody's guardian, hooded, both hands on a sword: a hundred and twenty metres.
    IEnumerable Colossus(KitMesh k, System.Random rng)
    {
        float yaw = R(rng, 0f, 360f);
        var q = Quaternion.Euler(0f, yaw, 0f);
        Color stone = Color.Lerp(wall, C(0.42f, 0.41f, 0.4f), 0.45f), worn = Color.Lerp(stone, trim, 0.5f), eyes = accent;
        System.Func<float, float, float, Vector3> P = (x, y, z) => q * V(x, y, z);
        k.Box(Vector3.zero, V(58f, 5f, 50f), yaw, worn, 0.94f);
        k.Box(V(0f, 5f, 0f), V(48f, 5f, 40f), yaw, stone, 0.94f);
        k.Solidify(Vector3.zero, V(56f, 5f, 48f), yaw);
        k.Solidify(V(0f, 5f, 0f), V(46f, 5f, 38f), yaw);
        k.Part(Grade.Giant);
        // Robe: heavy at the hem, belted, broad at the shoulder; folds down the front.
        k.Loft(P(0f, 10f, 0f), q, new[] { V(0f, 0f, 0f), V(0f, 14f, 0f), V(0f, 40f, 0f), V(0f, 47f, 0f), V(0f, 62f, 0f), V(0f, 74f, -1f), V(0f, 81f, -1f), V(0f, 85f, -1f) },
               new[] { V2(18f, 13f), V2(16f, 11.5f), V2(11.5f, 8.6f), V2(11f, 8.2f), V2(14f, 9.4f), V2(16.5f, 9.6f), V2(12f, 8f), V2(5f, 5f) }, 20, stone);
        for (int i = -4; i <= 4; i++)
        {
            float x = i * 3.4f, z = Mathf.Sqrt(Mathf.Max(0f, 1f - x * x / 300f)) * 12.4f;
            k.Tube(P(x, 10f, z), P(x * 0.62f, 50f, z * 0.66f), 1.3f, 0.5f, i % 2 == 0 ? worn : stone, 6);
            k.Tube(P(x, 10f, -z), P(x * 0.62f, 50f, -z * 0.66f), 1.3f, 0.5f, i % 2 == 0 ? worn : stone, 6);
        }
        k.Loft(P(0f, 56f, 0f), q, new[] { Vector3.zero, Vector3.up * 3.4f }, new[] { V2(11.9f, 9f), V2(12.3f, 9.2f) }, 20, worn);
        yield return null;
        for (int s = -1; s <= 1; s += 2)
        {
            // Pauldrons: five long plates lapped like slates, a ridge along the top.
            for (int i = 0; i < 5; i++)
                k.Slab(P(s * (13.4f + i * 2.1f), 88.6f - i * 3.1f, -0.6f), q * Quaternion.Euler(0f, 0f, s * -(16f + i * 11f)), V(8.6f - i * 0.5f, 1.9f, 17f - i * 1.7f), i % 2 == 0 ? worn : stone, 0.86f);
            k.Slab(P(s * 13f, 91f, -0.6f), q * Quaternion.Euler(0f, 0f, s * -14f), V(2f, 3.4f, 13f), worn, 0.4f);
            k.Tube(P(s * 17f, 82f, 0f), P(s * 17.6f, 62f, 6f), 4.6f, 3.8f, stone, 12);
            k.Blob(P(s * 17.6f, 62f, 6f), Vector3.one * 4f, q, worn, 10, 6);
            k.Tube(P(s * 17.6f, 62f, 6f), P(s * 3.4f, 58f, 16f), 3.9f, 5f, stone, 12); // the sleeve falls open
            k.Blob(P(s * 1.9f, 58.6f, 17.4f), V(2f, 2.6f, 2.6f), q, worn, 9, 6);
        }
        // Hood: a deep cowl drawn to a point, with only shadow in it, and two eyes.
        k.Loft(P(0f, 88f, -1f), q * Quaternion.Euler(6f, 0f, 0f), new[] { V(0f, 0f, 0f), V(0f, 5f, 0.4f), V(0f, 11f, 0.6f), V(0f, 17f, -0.6f), V(0f, 22f, -3.4f), V(0f, 26f, -7f) },
               new[] { V2(10.5f, 9f), V2(7.2f, 7.6f), V2(7.8f, 8.8f), V2(6.6f, 7.8f), V2(3.8f, 4.8f), V2(0.4f, 0.6f) }, 16, stone);
        k.Slab(P(0f, 101.5f, 6.6f), q * Quaternion.Euler(-4f, 0f, 0f), V(9.4f, 13.5f, 4.6f), dark, 0.5f);
        for (int s = -1; s <= 1; s += 2)
        {
            k.Slab(P(s * 5.1f, 101f, 7.4f), q * Quaternion.Euler(-5f, 0f, s * 13f), V(2f, 17f, 5f), worn, 0.62f); // the cowl's edge
            k.Slab(P(s * 1.75f, 102.4f, 9f), q * Quaternion.Euler(0f, s * 14f, s * 12f), V(2.1f, 0.55f, 0.4f), eyes);
            k.Slab(P(s * 7.4f, 91.5f, 3.4f), q * Quaternion.Euler(0f, 0f, s * 34f), V(3f, 11f, 9f), stone, 0.7f); // collar
        }
        // A cloak off the shoulders, hanging in heavy folds to the plinth.
        for (int i = -5; i <= 5; i++)
        {
            float x = i * 3f, sweep = Mathf.Abs(i) * 0.7f;
            Vector3 hi = P(x * 0.86f, 86f - Mathf.Abs(i) * 0.9f, -9.2f + sweep * 0.5f), lo = P(x * 1.42f, 11f + (i * i * 5) % 4, -19f + sweep);
            k.Slab((hi + lo) * 0.5f, Quaternion.LookRotation(q * Vector3.back, hi - lo), V(i % 2 == 0 ? 5f : 4f, (hi - lo).magnitude, i % 2 == 0 ? 3.4f : 2f), i % 2 == 0 ? stone : worn, 0.66f);
        }
        // The sword, point down between the feet.
        bool broken = dead && rng.Next(2) == 0;
        float tip = broken ? 34f : 10f;
        k.Slab(P(0f, (58f + tip) * 0.5f, 18f), q, V(4.2f, 58f - tip, 1.2f), trim);
        k.Slab(P(0f, (56f + tip) * 0.5f, 18.7f), q, V(0.7f, 50f - tip, 0.3f), accent);
        k.Slab(P(0f, 55f, 18f), q, V(17f, 2.2f, 2.6f), worn);
        k.Blob(P(0f, 64f, 18f), Vector3.one * 2f, q, accent, 10, 6);
        if (broken) k.Slab(P(24f, 6f, 26f), q * Quaternion.Euler(0f, 30f, 82f), V(4.2f, 26f, 1.2f), trim, 0.2f);
        k.Solidify(V(0f, 10f, 0f), V(26f, 48f, 19f), yaw);
        k.Solidify(V(0f, 58f, 0f), V(38f, 32f, 17f), yaw);
        k.Solidify(V(0f, 90f, 0f), V(15f, 24f, 17f), yaw);
        k.Solidify(P(0f, 10f, 18f), V(5f, 50f, 3f), yaw);
        for (int i = 0; i < 4; i++) // braziers at the corners
        {
            Vector3 at = P(i % 2 == 0 ? -34f : 34f, 0f, i < 2 ? -30f : 30f);
            k.Part(Grade.Light);
            k.Cyl(at, 1.6f, 1f, 6f, 8, worn);
            k.Cyl(at + Vector3.up * 6f, 1.2f, 2.6f, 1.6f, 10, stone);
            k.Cyl(at + Vector3.up * 7.5f, 2f, 0.1f, dead ? 0.3f : 3f, 8, dead ? dark : KitMesh.Glow(C(1f, 0.6f, 0.2f)));
            k.Solidify(at, V(3f, 8f, 3f));
        }
    }

    IEnumerable Temple(KitMesh k, System.Random rng)
    {
        float yaw = R(rng, 0f, 360f), y = 0f, half = 62f;
        Color stone = Color.Lerp(wall, trim, 0.2f);
        const int tiers = 6;
        for (int i = 0; i < tiers; i++)
        {
            float h = 9f - i * 0.5f;
            k.Box(V(0f, y, 0f), V(half * 2f, h, half * 2f), yaw, i % 2 == 0 ? stone : wall, 0.95f);
            k.Box(V(0f, y + h - 1f, 0f), V(half * 1.93f, 1.3f, half * 1.93f), yaw, trim);
            k.Solidify(V(0f, y, 0f), V(half * 1.96f, h, half * 1.96f), yaw);
            for (int s = 0; s < 4; s++) // glyphs let into each face
                for (int g = -4; g <= 4; g++)
                {
                    if (g > -2 && g < 2) continue;
                    k.Slab(KitMesh.Turn(yaw + s * 90f, V(g * half * 0.19f, y + h * 0.5f, half * 0.985f)), Quaternion.Euler(-3f, yaw + s * 90f, (g * 31 + i * 17) % 2 * 90f), V(0.7f, h * 0.45f, 0.4f), accent);
                }
            y += h;
            half -= 8.4f;
            yield return null;
        }
        // A stair up each side: wide steps you can really climb.
        for (int s = 0; s < 4; s++)
        {
            float deg = yaw + s * 90f, z = 71f;
            const int steps = 26;
            for (int i = 0; i < steps; i++)
            {
                float top = y * (i + 1f) / steps, at = Mathf.Lerp(z, 16f, (i + 0.5f) / steps);
                var size = V(11f, top, (z - 16f) / steps + 0.1f);
                k.Box(KitMesh.Turn(deg, Vector3.forward * at), size, deg, i % 2 == 0 ? wall : stone);
                k.Solidify(KitMesh.Turn(deg, Vector3.forward * at), size, deg);
            }
            for (int e = -1; e <= 1; e += 2) // balustrades
            {
                Vector3 a = KitMesh.Turn(deg, V(e * 6.4f, 1.4f, z)), b = KitMesh.Turn(deg, V(e * 6.4f, y + 1.4f, 16f));
                k.Slab((a + b) * 0.5f, Quaternion.LookRotation(b - a), V(1.6f, 2.6f, (b - a).magnitude), trim);
            }
            yield return null;
        }
        // On top: a ring of pillars round a light that was here before the pillars.
        for (int i = 0; i < 8; i++)
        {
            float deg = yaw + 22.5f + i * 45f;
            if (dead && rng.Next(3) == 0) continue;
            Vector3 at = KitMesh.Turn(deg, Vector3.forward * 10.5f) + Vector3.up * y;
            float h = dead ? R(rng, 4f, 15f) : 15f;
            k.Part(Grade.Solid);
            k.Cyl(at, 1.5f, 1.2f, h, 10, wall);
            k.Cyl(at, 2f, 1.8f, 1f, 10, trim);
            if (h > 14f) k.Slab(KitMesh.Turn(deg, Vector3.forward * 9.8f) + Vector3.up * (y + 16f), Quaternion.Euler(0f, deg, 0f), V(9.4f, 2f, 3f), trim);
            k.Solidify(at, V(2.6f, h, 2.6f), deg);
        }
        k.Part(Grade.Heavy);
        k.Cyl(V(0f, y, 0f), 4.6f, 3.6f, 2f, 12, trim);
        k.Loft(V(0f, y + 4f, 0f), Quaternion.identity, new[] { Vector3.zero, V(0f, 6f, 0f), V(0f, 12f, 0f), V(0f, 28f, 0f) }, new[] { V2(0.1f, 0.1f), V2(2.8f, 2.8f), V2(2.2f, 2.2f), V2(0.05f, 0.05f) }, 6, accent);
        // A processional way in from one side.
        for (int i = 0; i < 5; i++)
            for (int e = -1; e <= 1; e += 2)
            {
                Vector3 at = KitMesh.Turn(yaw, V(e * 11f, 0f, 74f + i * 4f));
                k.Part(Grade.Solid);
                k.Box(at, V(2f, 7f + i, 2f), yaw, stone, 0.6f);
                k.Box(at + Vector3.up * (7f + i), V(1f, 1f, 1f), yaw, accent);
            }
    }

    // The cable to orbit. Nothing on the surface is taller; you can find the
    // capital by it from the other side of the country.
    IEnumerable Tether(KitMesh k, System.Random rng)
    {
        k.Cyl(Vector3.zero, 52f, 48f, 5f, 32, trim);
        k.Cyl(Vector3.up * 5f, 40f, 36f, 9f, 32, wall);
        for (float y = 7f; y < 13f; y += 3f) k.WindowRing(Vector3.zero, 38.5f, y, 40, 3f, 1.4f, lit, dark, 0.8f, rng);
        k.Cyl(Vector3.up * 14f, 37f, 28f, 3f, 32, trim);
        k.Solidify(Vector3.zero, V(74f, 5f, 74f));
        k.Solidify(Vector3.zero, V(74f, 5f, 74f), 45f);
        k.Solidify(Vector3.up * 5f, V(56f, 11f, 56f));
        k.Solidify(Vector3.up * 5f, V(56f, 11f, 56f), 45f);
        yield return null;
        // Six buttresses sweep in to the shaft.
        for (int i = 0; i < 6; i++)
        {
            Vector3 way = KitMesh.Turn(i * 60f, Vector3.forward), was = way * 60f;
            k.Cyl(way * 60f, 8f, 6f, 6f, 8, trim, i * 60f);
            k.Solidify(way * 60f, V(12f, 8f, 12f), i * 60f);
            for (int j = 1; j <= 9; j++)
            {
                float t = j / 9f;
                Vector3 now = way * Mathf.Lerp(60f, 6.5f, 1f - (1f - t) * (1f - t)) + Vector3.up * 150f * t * t;
                k.Tube(was, now, Mathf.Lerp(4.6f, 2f, (j - 1f) / 9f), Mathf.Lerp(4.6f, 2f, t), wall, 10);
                Vector3 mid = (was + now) * 0.5f;
                k.Slab(mid + way * 4.4f * (1f - t * 0.55f), Quaternion.LookRotation(now - was), V(0.6f, 0.6f, (now - was).magnitude * 0.7f), accent);
                k.Solidify(mid - Vector3.up * 4f, V(8f, Mathf.Max(8f, now.y - was.y), 9f), i * 60f);
                was = now;
            }
            if (i % 2 == 1) yield return null;
        }
        // The shaft, in lengths, with a ring of light at every joint.
        for (int i = 0; i < 16; i++)
        {
            float y0 = 14f + i * 39f, r0 = Mathf.Lerp(7f, 2.6f, i / 16f), r1 = Mathf.Lerp(7f, 2.6f, (i + 1) / 16f);
            k.Cyl(V(0f, y0, 0f), r0, r1, 39f, 10, i % 2 == 0 ? wall : trim);
            k.Cyl(V(0f, y0 + 36f, 0f), r1 * 1.5f, r1 * 1.5f, 2f, 16, trim);
            k.Cyl(V(0f, y0 + 38f, 0f), r1 * 1.42f, r1 * 1.42f, 0.8f, 16, accent);
            k.Solidify(V(0f, y0, 0f), V(r0 * 2f, 39f, r0 * 2f));
        }
        yield return null;
        // Climbers: one on each side, always passing halfway.
        var c = new KitMesh(12f);
        c.Cyl(V(0f, -6f, 0f), 2f, 4f, 3f, 10, trim);
        c.Cyl(V(0f, -3f, 0f), 4f, 4f, 8f, 10, wall);
        c.WindowRing(Vector3.zero, 4f, 0f, 10, 1.6f, 1.6f, lit, dark, 1f, rng);
        c.WindowRing(Vector3.zero, 4f, 3f, 10, 1.6f, 1.6f, lit, dark, 1f, rng);
        c.Cyl(V(0f, 5f, 0f), 4f, 2f, 3f, 10, trim);
        c.Cyl(V(0f, -6.6f, 0f), 1.7f, 1.7f, 0.6f, 10, accent);
        var car = Keep(c.Build("Climber"));
        for (int i = 0; i < 2; i++) Moving("Climber", car, V(i == 0 ? 12f : -12f, 22f, 0f), Quaternion.identity, Vector3.up, 24f, 590f);
        for (int i = 0; i < 6; i++) // freight yards in the gaps
        {
            float deg = 30f + i * 60f;
            for (int j = 0; j < 5; j++)
            {
                Vector3 at = KitMesh.Turn(deg, V(-14f + j * 7f, 0f, 74f + (j % 2) * 7f));
                k.Part(Grade.Solid);
                k.Box(at, V(5.6f, 3.4f + (j * 3) % 4, 11f), deg, j % 3 == 0 ? wall : j % 3 == 1 ? trim : Color.Lerp(trim, C(0.6f, 0.25f, 0.12f), 0.6f));
                k.Solidify(at, V(5.6f, 5f, 11f), deg);
            }
        }
    }

    IEnumerable Farm(KitMesh k, System.Random rng)
    {
        float yaw = R(rng, 0f, 360f);
        Color glass = world == WeatherKind.Aurora ? KitMesh.Glow(C(0.45f, 0.95f, 0.8f), 0.35f) : KitMesh.Glow(C(0.75f, 0.95f, 0.72f), 0.28f);
        System.Func<float, float, float, Vector3> P = (x, y, z) => KitMesh.Turn(yaw, V(x, y, z));
        for (int i = 0; i < 6; i++) // long vaulted houses, ribbed
        {
            float x = -62f + i * 21f;
            k.Part(Grade.Solid);
            var along = Quaternion.Euler(0f, yaw, 0f) * Quaternion.Euler(90f, 0f, 0f);
            k.Loft(P(x, 0f, -8f), along, new[] { Vector3.zero, Vector3.up * 0.1f, Vector3.up * 64f, Vector3.up * 64.1f }, new[] { V2(0.1f, 0.1f), V2(8f, 8.4f), V2(8f, 8.4f), V2(0.1f, 0.1f) }, 18, glass);
            for (int r = 0; r <= 8; r++)
                k.Loft(P(x, 0f, -8.3f + r * 8f), along, new[] { Vector3.zero, Vector3.up * 0.7f }, new[] { V2(8.3f, 8.7f), V2(8.3f, 8.7f) }, 18, trim);
            k.Box(P(x, 0f, -10f), V(5f, 4.4f, 4f), yaw, wall);
            k.Box(P(x, 0.4f, -12.1f), V(2.4f, 3f, 0.2f), yaw, lit);
            k.Solidify(P(x, 0f, 24f), V(14f, 7f, 68f), yaw);
            if (i % 2 == 1) yield return null;
        }
        // Rows of something green, and the machine that minds them.
        Color crop = world == WeatherKind.Aurora ? KitMesh.Glow(C(0.3f, 0.7f, 0.9f), 0.4f) : C(0.42f, 0.5f, 0.14f);
        k.Part(Grade.Fixed);
        for (int i = 0; i < 22; i++) k.Box(P(-64f + i * 5.6f, 0f, -46f), V(2.2f, 1.1f, 48f), yaw, i % 4 == 3 ? Color.Lerp(crop, C(0.7f, 0.6f, 0.2f), 0.6f) : crop, 0.8f);
        k.Part(Grade.Solid);
        k.Box(P(-10f, 3.4f, -40f), V(40f, 1.6f, 3f), yaw, wall);
        for (int s = -1; s <= 1; s += 2) { k.Box(P(-10f + s * 20f, 0f, -40f), V(1.6f, 4f, 5f), yaw, trim); k.Solidify(P(-10f + s * 20f, 0f, -40f), V(2f, 5f, 5f), yaw); }
        k.Box(P(-10f, 5f, -40f), V(5f, 3f, 4f), yaw, trim);
        k.Box(P(-10f, 3.2f, -40f), V(38f, 0.2f, 0.5f), yaw, accent);
        for (int i = 0; i < 3; i++)
        {
            Vector3 at = P(72f, 0f, -18f + i * 15f);
            k.Part(Grade.Solid);
            k.Cyl(at, 6f, 6f, 20f, 14, wall);
            k.Dome(at + Vector3.up * 20f, 6f, 4f, 14, trim);
            k.Cyl(at + Vector3.up * 10f, 6.3f, 6.3f, 1f, 14, trim);
            k.Solidify(at, V(10.5f, 22f, 10.5f), yaw);
        }
        yield return null;
        Hut(k, P(74f, 0f, -40f), yaw + 90f, rng);
    }

    // A war machine on four legs that stopped walking a long time ago.
    IEnumerable Walker(KitMesh k, System.Random rng)
    {
        float yaw = R(rng, 0f, 360f);
        var q = Quaternion.Euler(0f, yaw, 0f) * Quaternion.Euler(5f, 0f, dead ? 9f : 4f);
        Color plate = Color.Lerp(wall, C(0.33f, 0.34f, 0.37f), 0.65f), joint = Color.Lerp(trim, dark, 0.3f);
        Vector3 mid = Vector3.up * 47f;
        System.Func<float, float, float, Vector3> P = (x, y, z) => mid + q * V(x, y, z);
        k.Part(Grade.Giant);
        // Hull: a long armoured box, chamfered, with skirts and a spine of vents.
        k.Slab(P(0f, 0f, 0f), q, V(20f, 13f, 40f), plate, 0.82f);
        k.Slab(P(0f, -8f, 0f), q * Quaternion.Euler(180f, 0f, 0f), V(18f, 5f, 36f), joint, 0.7f);
        for (int s = -1; s <= 1; s += 2)
            for (int i = 0; i < 3; i++)
                k.Slab(P(s * 10.6f, -1.6f, -12.6f + i * 12.6f), q * Quaternion.Euler(0f, 0f, s * 7f), V(1.6f, 12f, 11.8f), i == 1 ? wall : plate, 0.9f);
        for (int i = 0; i < 6; i++) k.Slab(P(0f, 7.6f, -15f + i * 5f), q, V(8f, 2f, 3.4f), i % 2 == 0 ? joint : plate, 0.8f);
        k.Slab(P(0f, 2f, -22f), q, V(13f, 8f, 5f), joint, 0.8f);
        for (int s = -1; s <= 1; s += 2) k.Bowl(P(s * 3.6f, 2f, -24f), q * Quaternion.Euler(-90f, 0f, 0f), 2.6f, 3f, 12, trim, dark);
        yield return null;
        // Neck and head, chin guns, a slit of light where the crew sat.
        k.Tube(P(0f, 0f, 19f), P(0f, -1f, 30f), 3.6f, 2.8f, joint, 12);
        k.Loft(P(0f, -1f, 19.5f), q * Quaternion.Euler(90f, 0f, 0f), new[] { Vector3.zero, Vector3.up * 1.4f, Vector3.up * 5f, Vector3.up * 6.4f }, new[] { V2(4.6f, 4.6f), V2(4.6f, 4.6f), V2(3.9f, 3.9f), V2(3.9f, 3.9f) }, 12, trim);
        k.Slab(P(0f, -1f, 37f), q * Quaternion.Euler(6f, 0f, 0f), V(12f, 9f, 14f), plate, 0.76f);
        k.Slab(P(0f, 0.8f, 44f), q * Quaternion.Euler(6f, 0f, 0f), V(8.4f, 1.1f, 0.8f), dead ? dark : KitMesh.Glow(C(1f, 0.25f, 0.12f)));
        for (int s = -1; s <= 1; s += 2)
        {
            k.Slab(P(s * 6.6f, -2f, 36f), q, V(1.6f, 6f, 9f), wall, 0.8f);
            k.Tube(P(s * 2.6f, -6f, 38f), P(s * 2.6f, -7.6f, 53f), 0.9f, 0.55f, trim, 8);
            k.Cyl(P(s * 8f, 6f, 10f), 2f, 1.7f, 3f, 10, joint);
            k.Tube(P(s * 8f, 8f, 10f), P(s * 8f, 10f, 22f), 0.8f, 0.5f, trim, 8);
        }
        k.Solidify(mid - Vector3.up * 10f, V(21f, 18f, 42f), yaw);
        k.Solidify(P(0f, 0f, 36f) - Vector3.up * 6f, V(13f, 11f, 16f), yaw);
        // Four legs, each solved from hip to foot with the knee out sideways.
        for (int i = 0; i < 4; i++)
        {
            float s = i % 2 == 0 ? -1f : 1f, f = i < 2 ? 1f : -1f;
            Vector3 hip = P(s * 9f, -6f, f * 13f), foot = KitMesh.Turn(yaw, V(s * R(rng, 19f, 24f), 0f, f * R(rng, 14f, 28f)));
            Vector3 knee = Vector3.Lerp(hip, foot, 0.46f) + KitMesh.Turn(yaw, V(s * 7f, 6f, 0f));
            k.Blob(hip, Vector3.one * 4f, q, joint, 12, 7);
            Limb(k, hip, knee, 3f, 2.4f, plate, joint);
            k.Blob(knee, Vector3.one * 3.2f, q, trim, 12, 7);
            Vector3 ankle = foot + Vector3.up * 4.6f;
            Limb(k, knee, ankle, 2.4f, 1.9f, plate, joint);
            for (int e = -1; e <= 1; e += 2) k.Tube(hip + KitMesh.Turn(yaw, V(0f, -2f, e * 2.6f)), Vector3.Lerp(knee, ankle, 0.22f) + KitMesh.Turn(yaw, V(0f, 0f, e * 1.8f)), 0.6f, 0.5f, trim, 7); // rams
            k.Cyl(foot, 7f, 5f, 2.6f, 10, joint, yaw);
            k.Cyl(foot + Vector3.up * 2.6f, 4.4f, 2.4f, 2.6f, 10, plate, yaw);
            for (int t = 0; t < 3; t++) k.Box(foot + KitMesh.Turn(yaw + (t - 1) * 50f, Vector3.forward * f * 6.6f), V(2.6f, 1.6f, 5f), yaw + (t - 1) * 50f, trim, 0.7f);
            k.Solidify(foot, V(12f, 5f, 12f), yaw);
            for (int j = 0; j < 4; j++)
            {
                Vector3 p = j < 2 ? Vector3.Lerp(ankle, knee, (j + 0.5f) / 2f) : Vector3.Lerp(knee, hip, (j - 1.5f) / 2f);
                k.Solidify(p - Vector3.up * 5f, V(6f, 10f, 6f), yaw);
            }
            yield return null;
        }
        for (int i = 0; i < 8; i++) k.Rock(KitMesh.Turn(i * 45f, Vector3.forward * R(rng, 26f, 52f)), R(rng, 1.5f, 4f), rng, joint);
    }

    // Armoured leg segment: a pin of bare metal with a plated shell over most of it.
    static void Limb(KitMesh k, Vector3 a, Vector3 b, float ra, float rb, Color plate, Color joint)
    {
        k.Tube(a, b, ra * 0.62f, rb * 0.62f, joint, 10);
        Vector3 d = b - a;
        k.Loft(a + d * 0.14f, Quaternion.FromToRotation(Vector3.up, d), new[] { Vector3.zero, Vector3.up * d.magnitude * 0.05f, Vector3.up * d.magnitude * 0.6f, Vector3.up * d.magnitude * 0.7f },
               new[] { Vector2.one * ra * 0.7f, new Vector2(ra * 1.2f, ra), new Vector2(rb * 1.1f, rb), Vector2.one * rb * 0.66f }, 10, plate);
    }

    IEnumerable Stones(KitMesh k, System.Random rng)
    {
        Color stone = Color.Lerp(wall, C(0.3f, 0.31f, 0.33f), 0.6f);
        const int n = 14;
        for (int i = 0; i < n; i++)
        {
            float deg = i * 360f / n, h = R(rng, 20f, 29f);
            if (dead && rng.Next(4) == 0) // gone over
            {
                k.Slab(KitMesh.Turn(deg, Vector3.forward * 56f) + Vector3.up * 1.6f, Quaternion.Euler(86f, deg + 20f, 0f), V(7f, h, 3.6f), stone, 0.8f);
                continue;
            }
            Vector3 at = KitMesh.Turn(deg, Vector3.forward * 46f);
            k.Part(Grade.Heavy);
            k.Box(at - Vector3.up, V(7.6f, h, 3.8f), deg, stone, 0.8f, KitMesh.Turn(deg, Vector3.back * R(rng, 0f, 2.4f)));
            for (int g = 0; g < 4; g++) // cut letters on the inner face
                k.Slab(at + KitMesh.Turn(deg, V(0f, h * (0.3f + g * 0.14f), -2f - g * 0.05f)), Quaternion.Euler(0f, deg, g % 2 * 45f), V(2.6f - g * 0.3f, 0.45f, 0.5f), accent);
            k.Solidify(at, V(7f, h, 4.4f), deg);
            if (i % 2 == 0 && !dead) k.Slab(KitMesh.Turn(deg + 360f / n * 0.5f, Vector3.forward * 45f) + Vector3.up * 24f, Quaternion.Euler(0f, deg + 360f / n * 0.5f, 0f), V(24f, 3f, 4f), stone);
        }
        yield return null;
        k.Part(Grade.Fixed);
        for (int ring = 0; ring < 3; ring++) // paving, and a lit channel in it
        {
            k.Cyl(Vector3.zero, 34f - ring * 9f, 33.4f - ring * 9f, 0.3f + ring * 0.35f, 36, ring % 2 == 0 ? trim : stone);
            for (int i = 0; i < 24; i++) k.Box(KitMesh.Turn(i * 15f, Vector3.forward * (30f - ring * 9f)) + Vector3.up * (0.3f + ring * 0.35f), V(3f, 0.1f, 0.4f), i * 15f, accent);
        }
        // The one in the middle doesn't touch the ground.
        var m = new KitMesh(12f);
        m.Loft(Vector3.zero, Quaternion.identity, new[] { V(0f, -11f, 0f), V(0f, -4f, 0f), V(0f, 6f, 0f), V(0f, 15f, 0f) }, new[] { V2(0.1f, 0.1f), V2(4.4f, 4.4f), V2(3.8f, 3.8f), V2(0.1f, 0.1f) }, 4, C(0.05f, 0.05f, 0.07f));
        for (int i = 0; i < 3; i++) m.Cyl(V(0f, -3f + i * 3.4f, 0f), 4.5f - i * 0.1f, 4.5f - i * 0.1f, 0.35f, 4, accent, 0f);
        Moving("The middle one", Keep(m.Build("Monolith")), V(0f, dead ? 9f : 18f, 0f), Quaternion.Euler(dead ? 24f : 0f, 0f, 0f), Vector3.up, 9f);
        k.Solidify(V(0f, dead ? 0f : 8f, 0f), V(7f, 25f, 7f));
    }
}
