using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// One line round the world: out of the capital, past every great city and home
// again, up on pylons so nothing on the ground has to stop for it. It goes
// round towns, over canyons, and up and down no faster than a train can climb,
// which is why some of the viaducts are a hundred metres tall. Built in
// stretches that stand up and come down with everything else (Stream).
// On the silenced worlds spans are missing and no train is coming.
public class Railway : MonoBehaviour
{
    const float Step = 60f, Clear = 14f, Climb = 0.1f, Speed = 92f;
    const int Spans = 10; // to a stretch

    SurfaceWorld world;
    System.Random rng;
    bool dead;
    Material mat;
    Color wall, trim, accent, lit;
    static readonly Color dark = new Color(0.05f, 0.05f, 0.06f, 1f);

    Vector2[] at;          // the line, unrolled: it may run right round the map
    float[] y, along;      // deck height above Center.y; metres from the start
    bool[] stop;
    public const float StationOut = 720f; // from the middle of a city: SurfaceMap finds the platforms by it
    Vector2 lap;           // from the last point back to the first copy of the start
    public float Length { get; private set; }
    public int Points => at.Length;
    public readonly List<Stretch> Stretches = new List<Stretch>();

    internal struct Wall { public int part; public Vector3 mid, size; public Quaternion rot; }
    // What has been shot down, by span. Trains find out the hard way.
    bool[] cut, felled;
    int cuts;
    public bool Cut(int i) => cut != null && cut[Wrap(i)];

    public class Stretch
    {
        public Transform transform;
        public Vector2 Home;
        public bool Raised;
        internal Railway line;
        internal int first;
        internal Mesh mesh;
        internal readonly List<Wall> walls = new List<Wall>();
        internal int[] pylon, span, platform; // which part of the mesh each is
        internal Breakage breaks;
        public IEnumerator Raise() => line.Build(this);
        public void Lower() => line.Scrap(this);
    }

    public static Railway Create(SurfaceWorld world, WeatherKind kind, int seed)
    {
        var go = new GameObject("Railway");
        go.transform.SetParent(world.transform, false);
        var r = go.AddComponent<Railway>();
        r.world = world;
        r.rng = new System.Random(seed);
        r.dead = Settlement.Ruined(kind);
        r.mat = SurfaceWorld.Plain;
        Color plaza = Settlement.Plaza(kind);
        r.wall = Color.Lerp(plaza, new Color(0.62f, 0.64f, 0.67f), 0.55f);
        r.trim = Color.Lerp(plaza, new Color(0.14f, 0.15f, 0.18f), 0.72f);
        r.wall.a = r.trim.a = 1f;
        r.accent = r.dead ? dark : KitMesh.Glow(kind == WeatherKind.Dust ? new Color(1f, 0.45f, 0.15f) : kind == WeatherKind.Aurora ? new Color(0.4f, 1f, 0.8f) : new Color(0.35f, 0.78f, 1f));
        r.lit = r.dead ? dark : KitMesh.Glow(new Color(1f, 0.8f, 0.5f));
        return r;
    }

    struct Ring { public Vector2 home; public float r; }

    // Where it goes. A rubber band through the cities, pushed off whatever is in the way.
    public IEnumerable Survey()
    {
        var left = new List<Settlement>();
        var rings = new List<Ring> { new Ring { home = Vector2.zero, r = 950f } };
        foreach (var t in world.Towns)
        {
            bool great = t.Size == Settlement.Rank.Capital || t.Size == Settlement.Rank.City;
            if (t.Size == Settlement.Rank.City) left.Add(t);
            if (t.Size != Settlement.Rank.District) rings.Add(new Ring { home = t.Home, r = great ? 690f : t.Radius + 75f });
        }
        foreach (var s in world.Sites) rings.Add(new Ring { home = s.Home, r = s.Radius + 60f });

        // Nearest next, from the capital and back to it.
        var tour = new List<Settlement> { world.Capital };
        while (left.Count > 0)
        {
            Settlement best = null;
            float gap = float.MaxValue;
            foreach (var t in left)
            {
                float d = world.Flat(t.Home - tour[tour.Count - 1].Home).magnitude;
                if (d < gap) { gap = d; best = t; }
            }
            tour.Add(best);
            left.Remove(best);
        }

        var line = new List<Vector2>();
        var stops = new List<int>();
        var home = new Vector2[tour.Count + 1];
        for (int i = 0; i < home.Length; i++)
            home[i] = i == 0 ? tour[0].Home : home[i - 1] + world.Flat(tour[i % tour.Count].Home - tour[i - 1].Home);
        lap = home[tour.Count] - home[0];
        var calls = new Vector2[tour.Count + 1];
        for (int i = 0; i < tour.Count; i++)
        {
            Vector2 before = i > 0 ? home[i - 1] : home[tour.Count - 1] - lap, side = home[i + 1] - before;
            side = i == 0 ? tour[0].Home.normalized : new Vector2(-side.y, side.x).normalized; // the capital's far side
            if (side.sqrMagnitude < 0.5f) side = Vector2.up;
            calls[i] = home[i] + side * StationOut;
        }
        calls[tour.Count] = calls[0] + lap;
        for (int i = 0; i < tour.Count; i++)
        {
            int n = Mathf.Max(8, Mathf.RoundToInt((calls[i + 1] - calls[i]).magnitude / Step));
            stops.Add(line.Count);
            for (int j = 0; j < n; j++) line.Add(Vector2.Lerp(calls[i], calls[i + 1], j / (float)n));
        }
        yield return null;

        at = line.ToArray();
        int count = at.Length;
        stop = new bool[count];
        foreach (int i in stops) stop[i] = true;
        var close = new List<int>[count]; // the rings worth asking about, looked up now and then
        for (int i = 0; i < count; i++) close[i] = new List<int>();
        for (int pass = 0; pass < 260; pass++)
        {
            if (pass % 20 == 0)
            {
                for (int i = 0; i < count; i++)
                {
                    close[i].Clear();
                    for (int c = 0; c < rings.Count; c++)
                    {
                        Vector2 d = world.Flat(at[i] - rings[c].home);
                        float r = rings[c].r + 420f;
                        if (d.sqrMagnitude < r * r) close[i].Add(c);
                    }
                }
                yield return null;
            }
            for (int i = 0; i < count; i++)
            {
                if (stop[i]) continue;
                Vector2 p = Vector2.Lerp(at[i], (At(i - 1) + At(i + 1)) * 0.5f, 0.7f);
                // Settling needs every pass; pushing off things can wait its turn.
                if (pass % 3 == 0 || pass > 240)
                    foreach (int c in close[i])
                    {
                        Vector2 d = world.Flat(p - rings[c].home);
                        float m = d.sqrMagnitude, r = rings[c].r;
                        if (m >= r * r) continue;
                        m = Mathf.Sqrt(m);
                        p += (m < 1f ? Vector2.up : d / m) * (r - m);
                    }
                at[i] = p;
            }
            if (pass % 6 == 5) yield return null;
        }

        // Then how high: clear of the ground, and no steeper than a train can climb.
        y = new float[count];
        along = new float[count + 1];
        for (int i = 0; i < count; i++)
        {
            Vector2 next = At(i + 1);
            float g = 0f;
            for (int j = 0; j < 4; j++) g = Mathf.Max(g, world.Land(Vector2.Lerp(at[i], next, j / 4f)));
            g = Mathf.Max(g, world.Land(Vector2.Lerp(at[i], At(i - 1), 0.5f)));
            y[i] = g + Clear;
            along[i + 1] = along[i] + (next - at[i]).magnitude;
        }
        Length = along[count];
        yield return null;
        var least = (float[])y.Clone();
        for (int turn = 0; turn < 2; turn++)
        {
            for (int i = 0; i < count; i++) y[i] = Mathf.Max(y[i], y[Wrap(i - 1)] - Climb * (at[i] - At(i - 1)).magnitude);
            for (int i = count - 1; i >= 0; i--) y[i] = Mathf.Max(y[i], y[Wrap(i + 1)] - Climb * (at[i] - At(i + 1)).magnitude);
        }
        for (int pass = 0; pass < 14; pass++)
            for (int i = 0; i < count; i++) y[i] = Mathf.Max(least[i], (y[Wrap(i - 1)] + y[i] * 2f + y[Wrap(i + 1)]) * 0.25f);

        for (int first = 0; first < count; first += Spans)
        {
            var go = new GameObject("Line");
            go.transform.SetParent(transform, false);
            Stretches.Add(new Stretch { line = this, first = first, transform = go.transform, Home = world.Flat(at[first]) });
        }
    }

    int Wrap(int i) { i %= at.Length; return i < 0 ? i + at.Length : i; }

    // Any point of the endless line, laps included.
    Vector2 At(int i)
    {
        int n = at.Length, laps = i >= 0 ? i / n : -((n - 1 - i) / n);
        return at[i - laps * n] + lap * laps;
    }

    // Tells the map what ground the line takes up, and to what height.
    public void Claim(System.Action<Vector2, float> mark)
    {
        for (int i = 0; i < at.Length; i++)
        {
            float top = Mathf.Max(y[i], y[Wrap(i + 1)]) + 12f;
            for (int j = 0; j < 3; j++) mark(Vector2.Lerp(at[i], At(i + 1), j / 3f), top);
        }
    }

    // For checks and the map: canonical position and height of a point.
    public Vector3 Point(int i) { Vector2 p = world.Flat(at[Wrap(i)]); return new Vector3(p.x, y[Wrap(i)], p.y); }
    public bool Missing(int i) => dead && !stop[Wrap(i)] && !stop[Wrap(i + 1)] && (Wrap(i) * 2654435761L >> 7) % 4 == 0;

    // ── Building it ──────────────────────────────────────────────────────────

    IEnumerator Build(Stretch s)
    {
        if (s.Raised) yield break;
        Scrap(s);
        var k = new KitMesh(12f);
        int end = Mathf.Min(s.first + Spans, at.Length);
        Vector2 origin = at[s.first];
        if (cut == null) { cut = new bool[at.Length]; felled = new bool[at.Length]; }
        s.walls.Clear();
        s.pylon = new int[Spans]; s.span = new int[Spans]; s.platform = new int[Spans];
        var fallen = new HashSet<int>();
        for (int i = s.first; i < end; i++)
        {
            Vector2 a2 = at[i] - origin, b2 = At(i + 1) - origin;
            Vector3 a = new Vector3(a2.x, y[i], a2.y), b = new Vector3(b2.x, y[Wrap(i + 1)], b2.y);
            float ground = world.Land(at[i]);
            int n = i - s.first;
            s.pylon[n] = k.Part(Grade.Heavy);
            Pylon(k, s, a, b, ground);
            if (felled[i]) fallen.Add(s.pylon[n]);
            s.span[n] = k.Part(Grade.Heavy, true);
            if (cut[i]) fallen.Add(s.span[n]);
            if (!Missing(i)) Span(k, s, a, b);
            else // the end of it hangs down
                k.Slab(Vector3.Lerp(a, b, 0.14f) + Vector3.down * 5f, Quaternion.LookRotation(b - a) * Quaternion.Euler(38f, 0f, 6f), new Vector3(9f, 1.4f, 15f), trim);
            s.platform[n] = -1;
            if (stop[i] || stop[Wrap(i + 1)])
            {
                s.platform[n] = k.Part(Grade.Heavy, true);
                if (cut[i]) fallen.Add(s.platform[n]);
                Platform(k, s, a, b);
            }
            if (i % 2 == 1) yield return null;
        }
        yield return null;
        s.mesh = new Mesh { name = "Line" };
        foreach (var _ in k.Into(s.mesh)) yield return null;
        s.transform.gameObject.AddComponent<MeshFilter>().sharedMesh = s.mesh;
        s.transform.gameObject.AddComponent<MeshRenderer>().sharedMaterial = mat;
        s.breaks = Breakage.On(s.transform.gameObject, s.mesh, mat, k, fallen);
        foreach (var w in s.walls) s.breaks.AddWall(w.part, s.transform, w.mid, w.rot, w.size);
        var again = s.breaks.Restore();
        while (again.MoveNext()) yield return null;
        s.breaks.Fell = (part, where, size) => Broke(s, part);
        s.Raised = true;
    }

    // A pylon takes the spans either side with it; a span goes alone.
    void Broke(Stretch s, int part)
    {
        for (int n = 0; n < Spans && s.first + n < at.Length; n++)
        {
            int i = s.first + n;
            if (part == s.pylon[n])
            {
                felled[i] = true;
                Sever(i);
                Sever(Wrap(i - 1));
            }
            else if (part == s.span[n] || part == s.platform[n]) Sever(i);
        }
    }

    void Sever(int i)
    {
        if (cut[i]) return;
        cut[i] = true;
        cuts++;
        Campaign.Did("CUT");
        foreach (var s in Stretches)
        {
            int n = i - s.first;
            if (n < 0 || n >= Spans || !s.Raised || s.breaks == null) continue;
            s.breaks.Topple(s.span[n], Vector3.zero);
            if (s.platform[n] >= 0) s.breaks.Topple(s.platform[n], Vector3.zero);
        }
    }

    // The same piece on a friend's copy of the line: twice the point's number,
    // plus one for the deck rather than the pylon.
    public int CodeOf(Breakage b, int part)
    {
        foreach (var s in Stretches)
        {
            if (s.breaks != b || !s.Raised) continue;
            for (int n = 0; n < Spans && s.first + n < at.Length; n++)
                if (part == s.pylon[n]) return (s.first + n) * 2;
                else if (part == s.span[n] || part == s.platform[n]) return (s.first + n) * 2 + 1;
        }
        return -1;
    }

    public void Fell(int code, Vector3 way)
    {
        int i = code / 2;
        if (code < 0 || i >= at.Length) return;
        if (cut == null) { cut = new bool[at.Length]; felled = new bool[at.Length]; }
        if (code % 2 == 0)
        {
            foreach (var s in Stretches)
                if (s.Raised && i >= s.first && i < s.first + Spans) { s.breaks.Topple(s.pylon[i - s.first], way); return; } // takes the decks with it
            felled[i] = true;
            Sever(Wrap(i - 1));
        }
        Sever(i);
    }

    // The top of the nearest pylon still standing.
    public Vector3 Closest(Vector3 me)
    {
        var p = new Vector2(me.x - world.Center.x, me.z - world.Center.z);
        int best = 0;
        float near = float.MaxValue;
        for (int i = 0; i < at.Length; i++)
        {
            float d = Cut(i) ? float.MaxValue : world.Flat(at[i] - p).sqrMagnitude;
            if (d < near) { near = d; best = i; }
        }
        return world.Nearest(world.Center + new Vector3(at[best].x, y[best] - 6f, at[best].y), me);
    }

    // For checks: the stretch a span belongs to, and its part numbers.
    public bool Shoot(int i)
    {
        foreach (var s in Stretches)
            if (s.Raised && i >= s.first && i < s.first + Spans) { s.breaks.Topple(s.pylon[i - s.first], Vector3.forward); return true; }
        return false;
    }

    void Scrap(Stretch s)
    {
        s.Raised = false;
        for (int i = s.transform.childCount - 1; i >= 0; i--) DestroyImmediate(s.transform.GetChild(i).gameObject);
        var r = s.transform.GetComponent<MeshRenderer>();
        if (r != null) DestroyImmediate(r);
        var f = s.transform.GetComponent<MeshFilter>();
        if (f != null) DestroyImmediate(f);
        if (s.mesh != null) DestroyImmediate(s.mesh);
        s.mesh = null;
    }

    static void Solid(KitMesh k, Stretch s, Vector3 mid, Quaternion q, Vector3 size)
        => s.walls.Add(new Wall { part = k.Parts - 1, mid = mid, rot = q, size = size });

    // Two tracks on one deck, light down the middle, a rail either side.
    void Span(KitMesh k, Stretch parent, Vector3 a, Vector3 b)
    {
        var q = Quaternion.LookRotation(b - a);
        Vector3 mid = (a + b) * 0.5f;
        float len = (b - a).magnitude + 0.9f;
        k.Slab(mid - q * Vector3.up * 0.7f, q, new Vector3(10f, 1.4f, len), wall);
        k.Slab(mid - q * Vector3.up * 2f, q, new Vector3(3.4f, 1.6f, len), trim);
        k.Slab(mid + q * Vector3.up * 0.06f, q, new Vector3(0.35f, 0.16f, len), accent);
        for (int s = -1; s <= 1; s += 2)
        {
            k.Slab(mid + q * new Vector3(s * 4.9f, 0.4f, 0f), q, new Vector3(0.35f, 1f, len), trim);
            k.Slab(mid + q * new Vector3(s * 2.4f, 0.15f, 0f), q, new Vector3(1.3f, 0.36f, len), trim);
        }
        Solid(k, parent, mid - q * Vector3.up * 1.1f, q, new Vector3(10f, 2.4f, len));
    }

    void Pylon(KitMesh k, Stretch parent, Vector3 a, Vector3 b, float ground)
    {
        float yaw = Mathf.Atan2(b.x - a.x, b.z - a.z) * Mathf.Rad2Deg, tall = a.y - ground;
        Vector3 foot = new Vector3(a.x, ground, a.z);
        float spread = 3.2f + tall * 0.085f, thick = 0.9f + tall * 0.011f;
        for (int s = -1; s <= 1; s += 2)
        {
            Vector3 low = foot + KitMesh.Turn(yaw, Vector3.right * s * spread) - Vector3.up * 5f;
            k.Tube(low, a + KitMesh.Turn(yaw, new Vector3(s * 2.6f, -2f, 0f)), thick * 1.25f, thick * 0.8f, wall, 8);
            k.Cyl(low + Vector3.up * 4f, thick * 2.4f, thick * 1.8f, 2.4f, 8, trim);
        }
        for (float up = 22f; up < tall - 12f; up += 26f)
        {
            float wide = Mathf.Lerp(spread, 2.6f, up / tall) * 2f;
            k.Slab(foot + Vector3.up * up, Quaternion.Euler(0f, yaw, 0f), new Vector3(wide, 1.6f, 1.4f), trim);
        }
        k.Box(a + Vector3.down * 3.4f, new Vector3(9f, 2f, 3f), yaw, trim);
        k.Box(a + KitMesh.Turn(yaw, new Vector3(0f, -3.6f, 0f)), new Vector3(1.2f, 0.4f, 3.2f), yaw, accent);
        Solid(k, parent, foot + Vector3.up * (tall * 0.5f - 1f), Quaternion.Euler(0f, yaw, 0f), new Vector3(spread * 1.6f + 1f, tall, 2.4f));
    }

    // Somewhere to get on: decks either side under one long roof.
    void Platform(KitMesh k, Stretch parent, Vector3 a, Vector3 b)
    {
        var q = Quaternion.LookRotation(b - a);
        Vector3 mid = (a + b) * 0.5f;
        float len = (b - a).magnitude;
        for (int s = -1; s <= 1; s += 2)
        {
            Vector3 deck = mid + q * new Vector3(s * 9.4f, 0.5f, 0f);
            k.Slab(deck, q, new Vector3(8f, 1.6f, len), wall);
            k.Slab(deck + q * new Vector3(-s * 3.7f, 0.85f, 0f), q, new Vector3(0.4f, 0.14f, len), accent);
            k.Slab(deck + q * new Vector3(s * 3.7f, 1.6f, 0f), q, new Vector3(0.3f, 1.6f, len), trim);
            k.Slab(mid + q * new Vector3(s * 7.4f, 9.6f, 0f), q * Quaternion.Euler(0f, 0f, s * 11f), new Vector3(15f, 0.7f, len), trim);
            k.Slab(mid + q * new Vector3(s * 7.6f, 8.9f, 0f), q, new Vector3(1f, 0.3f, len * 0.92f), lit);
            for (int i = -2; i <= 2; i++) k.Tube(deck + q * new Vector3(s * 1.5f, 0f, i * len * 0.21f), mid + q * new Vector3(s * 7f, 9.4f, i * len * 0.21f), 0.4f, 0.3f, trim, 6);
            k.Tube(deck + Vector3.down * 0.5f, new Vector3(deck.x, deck.y - 12f, deck.z), 2.6f, 2.2f, trim, 8);
            Solid(k, parent, deck, q, new Vector3(8f, 1.6f, len));
        }
    }

    // ── Trains ───────────────────────────────────────────────────────────────

    const int Cars = 7;
    const float CarLength = 21f;
    class Train { public float s, way; public Transform[] car; public bool shown, lost; }
    Train[] trains;
    Mesh nose, coach;

    void MakeTrains()
    {
        nose = Car(true);
        coach = Car(false);
        trains = new Train[Mathf.Clamp(Mathf.RoundToInt(Length / 7000f), 4, 16)];
        for (int i = 0; i < trains.Length; i++)
        {
            var t = trains[i] = new Train { s = Length * i / trains.Length, way = i % 2 == 0 ? 1f : -1f, car = new Transform[Cars] };
            for (int c = 0; c < Cars; c++)
            {
                var go = new GameObject("Train");
                go.transform.SetParent(transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = c == 0 || c == Cars - 1 ? nose : coach;
                go.AddComponent<MeshRenderer>().sharedMaterial = mat;
                go.SetActive(false);
                t.car[c] = go.transform;
            }
        }
    }

    Mesh Car(bool front)
    {
        var k = new KitMesh(8f);
        var q = Quaternion.Euler(90f, 0f, 0f);
        float h = CarLength * 0.5f - 0.4f;
        Color shell = Color.Lerp(wall, Color.white, 0.35f);
        k.Loft(new Vector3(0f, 2.3f, -h), q, front
                ? new[] { Vector3.zero, Vector3.up * 0.1f, Vector3.up * h, Vector3.up * h * 1.5f, new Vector3(0f, h * 1.85f, 0.7f), new Vector3(0f, h * 2f, 1.2f) }
                : new[] { Vector3.zero, Vector3.up * 0.1f, Vector3.up * (h * 2f - 0.1f), Vector3.up * h * 2f },
               front ? new[] { new Vector2(0.1f, 0.1f), new Vector2(1.7f, 1.8f), new Vector2(1.7f, 1.8f), new Vector2(1.5f, 1.4f), new Vector2(0.9f, 0.7f), new Vector2(0.05f, 0.05f) }
                     : new[] { new Vector2(0.1f, 0.1f), new Vector2(1.7f, 1.8f), new Vector2(1.7f, 1.8f), new Vector2(0.1f, 0.1f) }, 14, shell);
        for (int s = -1; s <= 1; s += 2)
        {
            for (int i = 0; i < (front ? 4 : 7); i++) k.Slab(new Vector3(s * 1.66f, 2.7f, -h + 2f + i * 2.7f), Quaternion.identity, new Vector3(0.12f, 0.8f, 1.9f), lit);
            k.Slab(new Vector3(s * 1.62f, 1.6f, front ? -h * 0.25f : 0f), Quaternion.identity, new Vector3(0.12f, 0.2f, h * (front ? 1.4f : 1.9f)), accent);
        }
        k.Slab(new Vector3(0f, 0.75f, front ? -h * 0.2f : 0f), Quaternion.identity, new Vector3(2.6f, 0.7f, h * (front ? 1.5f : 1.9f)), dark);
        if (front) k.Slab(new Vector3(0f, 2.9f, h * 0.62f), Quaternion.Euler(24f, 0f, 0f), new Vector3(1.9f, 0.3f, 2.2f), dark);
        if (front) for (int s = -1; s <= 1; s += 2) k.Blob(new Vector3(s * 0.75f, 1.6f, h * 0.84f), new Vector3(0.22f, 0.14f, 0.3f), Quaternion.identity, lit, 8, 5);
        return k.Build("Train car");
    }

    int Index(float s)
    {
        int i = System.Array.BinarySearch(along, s);
        if (i < 0) i = ~i - 1;
        return Mathf.Clamp(i, 0, at.Length - 1);
    }

    // On the deck `s` metres round, on canonical ground coordinates.
    Vector3 Deck(float s, out Vector3 dir)
    {
        s = Mathf.Repeat(s, Length);
        int i = Index(s);
        Vector2 a = at[i], b = At(i + 1);
        float t = (s - along[i]) / Mathf.Max(0.01f, along[i + 1] - along[i]);
        dir = new Vector3(b.x - a.x, y[Wrap(i + 1)] - y[i], b.y - a.y).normalized;
        Vector2 p = Vector2.Lerp(a, b, t);
        return new Vector3(p.x, Mathf.Lerp(y[i], y[Wrap(i + 1)], t), p.y);
    }

    void Update()
    {
        var gm = GameManager.Instance;
        if (dead || at == null || gm == null || gm.Surface != world || gm.Focus == null) return;
        if (trains == null) MakeTrains();
        Vector3 me = gm.Focus.position;
        foreach (var t in trains)
        {
            if (t.lost) continue;
            t.s = Mathf.Repeat(t.s + t.way * Speed * Time.deltaTime, Length);
            Vector3 dir, head = world.Nearest(world.Center + Deck(t.s, out dir), me);
            bool show = (head - me).sqrMagnitude < 3600f * 3600f;
            if (show != t.shown)
            {
                t.shown = show;
                foreach (var c in t.car) c.gameObject.SetActive(show);
            }
            if (cuts > 0 && Cut(Index(t.s))) { Derail(t); continue; }
            if (!show) continue;
            for (int c = 0; c < Cars; c++)
            {
                // Each car sits on the chord between its two ends, so bends look right.
                float s = t.s - t.way * c * CarLength;
                Vector3 d, a = Deck(s - CarLength * 0.4f, out d), b = world.Nearest(Deck(s + CarLength * 0.4f, out d), a);
                Vector3 way = (b - a) * (c == Cars - 1 ? -t.way : t.way);
                var q = Quaternion.LookRotation(way);
                Vector3 side = Quaternion.LookRotation(b - a) * Vector3.right * 2.4f * t.way;
                t.car[c].SetPositionAndRotation(world.Nearest(world.Center + (a + b) * 0.5f + side + Vector3.up * 0.3f, me), q);
            }
        }
    }

    // Off the end of the broken line, car after car. No more trains on this one.
    void Derail(Train t)
    {
        t.lost = true;
        foreach (var c in t.car)
        {
            if (t.shown)
            {
                Blaze.Fireball(c.position, 7f);
                FX.Debris(c.position, Random.rotation, mat, c.forward * 30f);
            }
            c.gameObject.SetActive(false);
        }
        if (!t.shown) return;
        SFX.Play(SFX.Id.BigBoom, t.car[0].position, 1f, 0.7f);
        t.shown = false;
    }

    void OnDestroy()
    {
        foreach (var s in Stretches) if (s.mesh != null) Destroy(s.mesh);
        if (nose != null) Destroy(nose);
        if (coach != null) Destroy(coach);
    }
}
