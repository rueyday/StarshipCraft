using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// Where a colossus goes: a closed walk a few kilometres round, over ground with
// room for it, clear of towns, sites, landmarks, the gate and the railway. Laid
// out a little per frame, since it has to ask the world about thousands of spots.
// All in canonical metres from the surface's centre, unwrapped.
public class ColossusRoute
{
    const int N = 72;
    public const float Step = 110f;

    readonly SurfaceWorld world;
    readonly float room, climb;
    Vector2 corner;
    byte[] open;                       // 0 not asked, 1 open, 2 blocked
    public readonly List<Vector2> Points = new List<Vector2>();
    readonly List<float> along = new List<float>();
    public float Length { get; private set; }
    public bool Ready { get; private set; }
    int asked;

    public ColossusRoute(SurfaceWorld world, float room, float climb) { this.world = world; this.room = room; this.climb = climb; }

    // Is there room for it to stand here?
    public static bool Free(SurfaceWorld world, Vector2 p, float room, float climb)
    {
        Vector3 at = world.Center + new Vector3(p.x, 0f, p.y);
        if (world.TownAt(at, room) != null || world.SiteAt(at, room) != null || world.LandmarkAt(at, room) != null) return false;
        if (world.Gate != null)
        {
            Vector3 g = world.Gate.transform.position - world.Center;
            if (world.Flat(p - new Vector2(g.x, g.z)).magnitude < room + 90f) return false;
        }
        float lo = float.MaxValue, hi = float.MinValue;
        for (int i = 0; i < 17; i++)
        {
            float r = i == 0 ? 0f : i <= 8 ? room * 0.5f : room;
            Vector3 q = at + Quaternion.Euler(0f, i * 45f, 0f) * Vector3.forward * r;
            if (world.OnRail(q)) return false;
            if (r > room * 0.6f) continue;
            float y = world.HeightAt(q);
            lo = Mathf.Min(lo, y);
            hi = Mathf.Max(hi, y);
        }
        return hi - lo < climb && !(world.Wet && lo < 0.4f);
    }

    Vector2 At(int c) => corner + new Vector2(c % N, c / N) * Step;

    bool Open(int c)
    {
        if (open[c] == 0) { asked++; open[c] = Free(world, At(c), room + 30f, climb) ? (byte)1 : (byte)2; }
        return open[c] == 1;
    }

    // One piece of work per step. Ready stays false if this world has no room.
    public IEnumerator Plan(Vector2 near, int seed)
    {
        var rng = new System.Random(seed);
        float first = (float)rng.NextDouble() * 360f;
        for (int tries = 0; tries < 24 && !Ready; tries++)
        {
            // Out from the capital, a bit further each time round.
            float a = (first + tries * 137.5f) * Mathf.Deg2Rad, d = 2300f + tries * 170f;
            Vector2 mid = near + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * d;
            corner = mid - Vector2.one * N * Step * 0.5f;
            open = new byte[N * N];
            var stops = new List<int>();
            for (int i = 0; i < 6; i++)
            {
                float b = i * 60f * Mathf.Deg2Rad, r = 1050f + 350f * (float)rng.NextDouble();
                int c = Snap(mid + new Vector2(Mathf.Cos(b), Mathf.Sin(b)) * r);
                if (c >= 0) stops.Add(c);
                yield return null;
            }
            if (stops.Count < 4) continue;
            var cells = new List<int>();
            bool whole = true;
            for (int i = 0; i < stops.Count && whole; i++)
            {
                var leg = Way(stops[i], stops[(i + 1) % stops.Count]);
                while (leg.MoveNext()) yield return null;
                whole = found != null;
                if (whole) cells.AddRange(found);
            }
            if (whole && cells.Count > 24) Smooth(cells);
        }
        open = null;
    }

    int Snap(Vector2 p)
    {
        Vector2 g = (p - corner) / Step;
        int x0 = Mathf.RoundToInt(g.x), z0 = Mathf.RoundToInt(g.y);
        for (int r = 0; r < 5; r++)
            for (int z = z0 - r; z <= z0 + r; z++)
                for (int x = x0 - r; x <= x0 + r; x++)
                {
                    if (Mathf.Max(Mathf.Abs(x - x0), Mathf.Abs(z - z0)) != r || x < 0 || z < 0 || x >= N || z >= N) continue;
                    if (Open(z * N + x)) return z * N + x;
                }
        return -1;
    }

    List<int> found;

    // A*, eight ways, a step at a time.
    IEnumerator Way(int from, int to)
    {
        found = null;
        var cost = new Dictionary<int, float> { { from, 0f } };
        var back = new Dictionary<int, int>();
        var edge = new List<int> { from };
        var rank = new List<float> { 0f };
        var done = new HashSet<int>();
        while (edge.Count > 0)
        {
            int best = 0;
            for (int i = 1; i < edge.Count; i++) if (rank[i] < rank[best]) best = i;
            int c = edge[best];
            edge.RemoveAt(best);
            rank.RemoveAt(best);
            if (!done.Add(c)) continue;
            if (c == to)
            {
                found = new List<int>();
                for (int p = to; p != from; p = back[p]) found.Add(p);
                found.Reverse(); // `from` is the end of the leg before
                yield break;
            }
            if (asked > 40) { asked = 0; yield return null; }
            for (int n = 0; n < 9; n++)
            {
                int x = c % N + n % 3 - 1, z = c / N + n / 3 - 1;
                if (n == 4 || x < 0 || z < 0 || x >= N || z >= N) continue;
                int o = z * N + x;
                if (done.Contains(o) || !Open(o)) continue;
                // No cutting a corner between two blocked squares.
                if (x != c % N && z != c / N && (!Open(z * N + c % N) || !Open(c / N * N + x))) continue;
                float g = cost[c] + (At(o) - At(c)).magnitude;
                float was;
                if (cost.TryGetValue(o, out was) && was <= g) continue;
                cost[o] = g;
                back[o] = c;
                edge.Add(o);
                rank.Add(g + (At(to) - At(o)).magnitude);
            }
        }
    }

    // Round the corners off, keep no doubling back.
    void Smooth(List<int> cells)
    {
        var p = new List<Vector2>();
        foreach (int c in cells)
        {
            if (p.Count > 1 && p[p.Count - 2] == At(c)) { p.RemoveAt(p.Count - 1); continue; } // out and back
            if (p.Count == 0 || p[p.Count - 1] != At(c)) p.Add(At(c));
        }
        if (p.Count > 1 && p[0] == p[p.Count - 1]) p.RemoveAt(p.Count - 1);
        if (p.Count < 20) return;
        for (int pass = 0; pass < 3; pass++)
        {
            var q = new List<Vector2>();
            for (int i = 0; i < p.Count; i++)
            {
                Vector2 a = p[i], b = p[(i + 1) % p.Count];
                q.Add(Vector2.Lerp(a, b, 0.25f));
                q.Add(Vector2.Lerp(a, b, 0.75f));
            }
            p = q;
        }
        Points.Clear();
        along.Clear();
        Points.AddRange(p);
        Length = 0f;
        for (int i = 0; i < p.Count; i++)
        {
            along.Add(Length);
            Length += (p[(i + 1) % p.Count] - p[i]).magnitude;
        }
        Ready = true;
    }

    // Where it is after s metres.
    public Vector2 At(float s)
    {
        s = Mathf.Repeat(s, Length);
        int lo = 0, hi = Points.Count - 1;
        while (lo < hi) { int m = (lo + hi + 1) / 2; if (along[m] <= s) lo = m; else hi = m - 1; }
        Vector2 a = Points[lo], b = Points[(lo + 1) % Points.Count];
        return Vector2.Lerp(a, b, (s - along[lo]) / Mathf.Max(0.01f, (b - a).magnitude));
    }

    // Which way it faces there: over a length of the road, not one kink of it.
    public Vector2 Heading(float s) => (At(s + 34f) - At(s - 34f)).normalized;

    public float Nearest(Vector2 p)
    {
        float best = 0f, least = float.MaxValue;
        for (int i = 0; i < Points.Count; i++)
        {
            float d = world.Flat(p - Points[i]).sqrMagnitude;
            if (d < least) { least = d; best = along[i]; }
        }
        return best;
    }
}
