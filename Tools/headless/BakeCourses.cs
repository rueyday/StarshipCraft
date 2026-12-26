using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

// Finds each world's race course and prints it as the table in RaceCourse.cs.
// Only needed when the terrain generator changes (SmokeTest will say so): copy
// this next to SmokeTest.cs in a scratch project's Assets/Editor and run it with
// -executeMethod BakeCourses.Run, then paste the "BAKED" lines.
//
// A* over a coarse grid where low ground between high walls is cheap, round
// triangles of deep places near the capital; the best loop is smoothed, lifted
// clear of the ground, and checked against the raised rock.
public static class BakeCourses
{
    const float G = 48f;
    static SurfaceWorld w;
    static int n; static Vector2 mid;
    static float[] ground, cost, low;
    static bool[] arch;

    static readonly int[] why = new int[6]; // refused: built up, length, tight, steep, crosses itself, blocked

    static Vector2 P(int i) => mid + new Vector2(i % n - n / 2, i / n - n / 2) * G;
    static float H(Vector2 p) => w.HeightAt(w.Center + new Vector3(p.x, 0f, p.y));

    public static void Run()
    {
        try { Go(); } catch (Exception e) { Debug.LogError("BAKE " + e); }
        UnityEditor.EditorApplication.Exit(0);
    }

    static void Go()
    {
        var gm = new GameObject("GameManager").AddComponent<GameManager>();
        typeof(GameManager).GetMethod("Awake", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(gm, null);
        typeof(GameManager).GetMethod("Start", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(gm, null);
        int at = 0;
        foreach (var def in gm.PlanetDefs)
        {
            w = SurfaceWorld.Create(def, new Vector3(0f, 60000f * ++at, 0f));
            Fields();
            Search(def);
            UnityEngine.Object.DestroyImmediate(w.gameObject);
        }
    }

    static void Fields()
    {
        mid = w.Capital.Home;
        n = 170; // eight kilometres across
        ground = new float[n * n]; cost = new float[n * n]; low = new float[n * n]; arch = new bool[n * n];
        for (int i = 0; i < n * n; i++)
        {
            Vector2 p = P(i);
            Vector3 q = w.Center + new Vector3(p.x, 0f, p.y);
            float h = H(p), round = 0f, near = h;
            for (int k = 0; k < 8; k++)
            {
                var d = new Vector2(Mathf.Cos(k * Mathf.PI / 4f), Mathf.Sin(k * Mathf.PI / 4f));
                round += H(p + d * 230f) / 8f;
                near = Mathf.Max(near, H(p + d * 34f));
            }
            ground[i] = near;
            low[i] = round - h;
            float c = 1f - 0.78f * Mathf.Clamp01((round - near) / 55f) + Mathf.Max(0f, near - h) / 25f + h / 45f;
            if (w.TownAt(q, 45f) != null || w.SiteAt(q, 45f) != null) c += 40f;
            else if (w.TownAt(q, 170f) != null || w.SiteAt(q, 150f) != null) c += 3f;
            if (w.OnRail(q)) c += 3f;
            var l = w.LandmarkAt(q, 30f);
            if (l != null)
            {
                bool through = l.Form == Landmark.Shape.Arch && w.Flat(p - l.Home).magnitude < 60f;
                arch[i] = through;
                c = through ? 0.12f : l.Form == Landmark.Shape.Arch && low[i] > 40f ? c + 0.4f : c + 40f;
            }
            cost[i] = c;
        }
    }

    // Binary heap A*, every step costed by what it crosses; ground already used dear.
    static List<int> Path(int a, int b, HashSet<int> used)
    {
        var g = new float[n * n]; var from = new int[n * n]; var shut = new bool[n * n];
        for (int i = 0; i < g.Length; i++) g[i] = float.MaxValue;
        var heap = new SortedSet<KeyValuePair<float, int>>(Comparer<KeyValuePair<float, int>>.Create((x, y) => x.Key != y.Key ? x.Key.CompareTo(y.Key) : x.Value.CompareTo(y.Value)));
        g[a] = 0f; from[a] = -1;
        heap.Add(new KeyValuePair<float, int>(0f, a));
        while (heap.Count > 0)
        {
            var top = heap.Min; heap.Remove(top);
            int c = top.Value;
            if (shut[c]) continue;
            shut[c] = true;
            if (c == b) break;
            for (int dz = -1; dz <= 1; dz++)
                for (int dx = -1; dx <= 1; dx++)
                {
                    int x = c % n + dx, z = c / n + dz;
                    if (dx == 0 && dz == 0 || x < 0 || z < 0 || x >= n || z >= n) continue;
                    int o = z * n + x;
                    if (shut[o]) continue;
                    float s = g[c] + (dx != 0 && dz != 0 ? 1.414f : 1f) * (cost[o] + (used.Contains(o) ? 6f : 0f)) + Mathf.Abs(ground[o] - ground[c]) / 40f;
                    if (s >= g[o]) continue;
                    g[o] = s; from[o] = c;
                    heap.Add(new KeyValuePair<float, int>(s + Mathf.Sqrt((x - b % n) * (x - b % n) + (z - b / n) * (z - b / n)) * 0.12f, o));
                }
        }
        var way = new List<int>();
        if (from[b] == 0 && g[b] == float.MaxValue) return way;
        for (int c = b; c != -1; c = from[c]) way.Add(c);
        way.Reverse();
        return way;
    }

    static List<Vector2> Even(List<Vector2> p, float step)
    {
        float len = 0f;
        for (int i = 0; i < p.Count; i++) len += (p[(i + 1) % p.Count] - p[i]).magnitude;
        int many = Mathf.RoundToInt(len / step);
        float each = len / many, run = 0f, want = 0f;
        var o = new List<Vector2>();
        for (int i = 0; i < p.Count; i++)
        {
            Vector2 a = p[i], b = p[(i + 1) % p.Count];
            float d = (b - a).magnitude;
            while (o.Count < many && want <= run + d && d > 0f) { o.Add(Vector2.Lerp(a, b, (want - run) / d)); want += each; }
            run += d;
        }
        return o;
    }

    static void Search(PlanetDef def)
    {
        var rng = new System.Random(41 + def.name.Length * 7);
        // Deep places, and arches first of all.
        var deep = new List<int>();
        for (int i = 0; i < n * n; i++) if ((low[i] > 45f || arch[i]) && cost[i] < 1f) deep.Add(i);
        var any = new List<int>();
        for (int i = 0; i < n * n; i++) if (cost[i] < 1.3f) any.Add(i);
        Debug.Log("BAKE info " + def.name + ": " + deep.Count + " canyon cells, " + any.Count + " open");
        Array.Clear(why, 0, why.Length);
        float best = float.MinValue; int[] found = null; string about = "";
        int idle = 0;
        for (int tries = 0; tries < 150; tries++)
        {
            var from = deep.Count > 40 && tries % 5 != 4 ? deep : any;
            var pick = new int[3 + tries % 2];
            bool ok = true;
            for (int k = 0; k < pick.Length; k++) pick[k] = from[rng.Next(from.Count)];
            float round = 0f;
            for (int k = 0; k < pick.Length; k++)
            {
                float d = (P(pick[k]) - P(pick[(k + 1) % pick.Length])).magnitude;
                round += d;
                if (d < 750f) ok = false;
            }
            if (!ok || round < 2900f || round > 5200f) { tries--; if (++idle > 60000) break; continue; }
            var used = new HashSet<int>();
            var line = new List<Vector2>();
            for (int k = 0; k < pick.Length; k++)
            {
                var leg = Path(pick[k], pick[(k + 1) % pick.Length], used);
                for (int i = 0; i + 1 < leg.Count; i++) line.Add(P(leg[i]));
                for (int i = 0; i < leg.Count; i++)
                    if (i > 5 && i < leg.Count - 5)
                        for (int dz = -3; dz <= 3; dz++) for (int dx = -3; dx <= 3; dx++) used.Add(leg[i] + dz * n + dx);
            }
            if (line.Count < 40) continue;
            line = Even(line, 30f);
            if (line.Count < 60) continue;
            // Pull it smooth: toward the average of its neighbours, but sliding downhill in a canyon.
            for (int it = 0; it < 90; it++)
            {
                var next = new List<Vector2>(line);
                int c = line.Count;
                for (int i = 0; i < c; i++)
                {
                    Vector2 soft = (line[(i + c - 1) % c] + line[(i + 1) % c] + line[(i + c - 3) % c] + line[(i + 3) % c]) * 0.25f - line[i];
                    Vector2 slope = new Vector2(H(line[i] + Vector2.right * 45f) - H(line[i] + Vector2.left * 45f), H(line[i] + Vector2.up * 45f) - H(line[i] + Vector2.down * 45f)) / 90f;
                    next[i] = line[i] + soft * 0.5f - Vector2.ClampMagnitude(slope, 1f) * 5f;
                    // Dead centre under an arch.
                    var l = w.LandmarkAt(w.Center + new Vector3(line[i].x, 0f, line[i].y), 60f);
                    if (l != null && l.Form == Landmark.Shape.Arch) next[i] += Vector2.ClampMagnitude(w.Flat(l.Home - line[i]), 60f) * 0.12f;
                }
                line = Even(next, 30f);
                if (line.Count < 60) break;
            }
            if (line.Count < 60) continue;
            line = Ease(line);
            var score = Judge(def, line, out about, best, ref found);
            if (score > best) { best = score; Debug.Log("BAKE info " + def.name + " " + score.ToString("0.00") + " " + about); }
        }
        Debug.Log("BAKE info " + def.name + " refused " + string.Join(" ", Array.ConvertAll(why, x => x.ToString())));
        if (found == null) { Debug.LogError("BAKE no course on " + def.name); return; }
        var sb = new StringBuilder("BAKED        new Plan(\"" + def.name + "\", \"TITLE\", new[] { ");
        for (int i = 0; i < found.Length; i++) sb.Append(i > 0 ? ", " : "").Append(found[i]);
        Debug.Log(sb.Append(" }),").ToString());
    }

    // Round off whatever is still too tight to fly, and nothing else.
    static List<Vector2> Ease(List<Vector2> line)
    {
        for (int it = 0; it < 160; it++)
        {
            int c = line.Count;
            var soft = new float[c];
            bool any = false;
            for (int i = 0; i < c; i++)
            {
                Vector2 a = line[i] - line[(i + c - 3) % c], b = line[(i + 3) % c] - line[i];
                if (Mathf.Abs(Vector2.SignedAngle(a, b)) * Mathf.Deg2Rad / 90f < 1f / 215f) continue;
                any = true;
                for (int k = -6; k <= 6; k++) soft[(i + k + c) % c] = Mathf.Max(soft[(i + k + c) % c], 1f - Mathf.Abs(k) / 7f);
            }
            if (!any) break;
            var next = new List<Vector2>(line);
            for (int i = 0; i < c; i++)
                if (soft[i] > 0f) next[i] = Vector2.Lerp(line[i], (line[(i + c - 2) % c] + line[(i + 2) % c] + line[(i + c - 4) % c] + line[(i + 4) % c]) * 0.25f, 0.6f * soft[i]);
            line = Even(next, 30f);
            if (line.Count < 60) break;
        }
        return line;
    }

    static float Judge(PlanetDef def, List<Vector2> line, out string about, float best, ref int[] found)
    {
        about = "";
        int c = line.Count;
        // Heights: clear of the ground a wing's width round, then eased.
        var need = new float[c]; var y = new float[c]; var cap = new float[c];
        float canyon = 0f;
        for (int i = 0; i < c; i++)
        {
            var q = w.Center + new Vector3(line[i].x, 0f, line[i].y);
            var rock = w.LandmarkAt(q, 25f);
            bool arch = rock != null && rock.Form == Landmark.Shape.Arch;
            if (w.TownAt(q, 30f) != null || w.SiteAt(q, 30f) != null || rock != null && !arch || Mathf.Abs(line[i].x - mid.x) > 4000f || Mathf.Abs(line[i].y - mid.y) > 4000f) { why[0]++; return float.MinValue; }
            float h = H(line[i]), rim = 0f;
            float top = h;
            for (int k = 0; k < 8; k++)
            {
                var d = new Vector2(Mathf.Cos(k * Mathf.PI / 4f), Mathf.Sin(k * Mathf.PI / 4f));
                top = Mathf.Max(top, Mathf.Max(H(line[i] + d * 30f), H(line[i] + d * 16f)));
                rim += H(line[i] + d * 230f) / 8f;
            }
            need[i] = top + 28f;
            if (w.OnRail(q)) need[i] = Mathf.Max(need[i], w.FloorAt(q) + 32f);
            if (rim - h > 40f) canyon++;
            y[i] = need[i];
            // Low enough to pass under the span, which is open to two fifths of the canyon's depth.
            cap[i] = arch && w.Flat(line[i] - rock.Home).magnitude < 75f ? Mathf.Max(need[i], rock.Ground + 30f) : 9999f;
        }
        for (int it = 0; it < 60; it++)
        {
            var o = new float[c];
            for (int i = 0; i < c; i++) o[i] = Mathf.Min(cap[i], Mathf.Max(need[i], (y[(i + c - 1) % c] + y[(i + 1) % c] + y[(i + 2) % c] + y[(i + c - 2) % c]) * 0.25f));
            y = o;
        }
        // Start where it is straight, and nearest the capital.
        int start = 0; float least = float.MaxValue;
        for (int i = 0; i < c; i++)
        {
            float turn = 0f;
            for (int k = -4; k < 7; k++) turn += Mathf.Abs(Vector2.SignedAngle(line[(i + k + c) % c] - line[(i + k - 1 + c) % c], line[(i + k + 1 + c) % c] - line[(i + k + c) % c]));
            float s = (line[i] - mid).magnitude + turn * 60f;
            if (s < least) { least = s; start = i; }
        }
        int every = 3;
        int many = c / every;
        var nodes = new int[many * 3];
        for (int i = 0; i < many; i++)
        {
            int k = (start + Mathf.RoundToInt(i * c / (float)many)) % c;
            nodes[i * 3] = Mathf.RoundToInt(line[k].x); nodes[i * 3 + 1] = Mathf.CeilToInt(y[k]); nodes[i * 3 + 2] = Mathf.RoundToInt(line[k].y);
        }
        var r = new RaceCourse(def.name, "", nodes);
        if (r.Length < 4500f || r.Length > 7600f) { why[1]++; return float.MinValue; }
        float high = 0f;
        foreach (var p in r.At) high += (p.y - H(new Vector2(p.x, p.z))) / r.At.Length;
        float tight = 0f, steep = 0f, turned = 0f, floor = float.MaxValue;
        for (int i = 0; i < r.At.Length; i++)
        {
            tight = Mathf.Max(tight, Mathf.Abs(r.Bend[i]));
            turned += Mathf.Abs(r.Bend[i]) * RaceCourse.Step * Mathf.Rad2Deg;
            steep = Mathf.Max(steep, Mathf.Abs(r.Way[i].y));
            floor = Mathf.Min(floor, r.At[i].y - H(new Vector2(r.At[i].x, r.At[i].z)));
        }
        if (tight > 1f / 170f) { why[2]++; return float.MinValue; }
        if (steep > 0.4f || floor < 22f) { why[3]++; return float.MinValue; }
        // Crossing or shaving itself is confusing.
        for (int i = 0; i < r.At.Length; i += 3)
            for (int j = i + 40; j < r.At.Length - 40 + Mathf.Min(i, 40); j += 3)
                if (j - i > 40 && r.At.Length - (j - i) > 40 && (r.At[i] - r.At[j]).sqrMagnitude < 110f * 110f) { why[4]++; return float.MinValue; }
        int arches = 0; Landmark last = null;
        foreach (var p in r.At)
        {
            var l = w.LandmarkAt(w.Center + p, -90f);
            if (l != null && l != last && l.Form == Landmark.Shape.Arch) { arches++; last = l; }
        }
        float off = (new Vector2(r.At[0].x, r.At[0].z) - mid).magnitude;
        float score = 3f * canyon / c + 0.7f * Mathf.Min(arches, 3) + Mathf.Clamp(turned / 700f, 0f, 1.2f) - off / 3500f - tight * 60f - high / 45f;
        if (score <= best) return score;
        // Only a leader is worth raising the rock for.
        Raise(r);
        float d0;
        string hit = Blocked(r, out d0);
        if (hit.Length > 0) { why[5]++; Debug.Log("BAKE info " + def.name + " " + score.ToString("0.00") + " blocked by " + hit); return float.MinValue; }
        found = nodes;
        about = "length " + r.Length.ToString("0") + ", canyon " + (canyon / c).ToString("0.00") + ", arches " + arches + ", turn " + turned.ToString("0") + ", tightest " + (1f / tight).ToString("0") + " m, start " + off.ToString("0") + " m from the capital, gates " + r.Gates.Length + ", low " + floor.ToString("0") + ", average clearance " + high.ToString("0");
        return score;
    }

    static void Raise(RaceCourse r)
    {
        foreach (var p in r.At)
        {
            Vector3 q = w.Center + p;
            var l = w.LandmarkAt(q, 60f);
            if (l != null && !l.Raised) { var j = l.Raise(); while (j.MoveNext()) { } }
            var t = w.TownAt(q, 60f);
            if (t != null && !t.Raised) { var j = t.Raise(); while (j.MoveNext()) { } }
        }
        foreach (var s in w.Rail.Stretches)
        {
            bool near = false;
            foreach (var p in r.At) if (w.Flat(new Vector2(p.x, p.z) - s.Home).magnitude < 700f) { near = true; break; }
            if (near && !s.Raised) { var j = s.Raise(); while (j.MoveNext()) { } }
        }
        Physics.SyncTransforms();
    }

    static string Blocked(RaceCourse r, out float at)
    {
        at = 0f;
        for (int i = 0; i < r.At.Length; i++)
        {
            Vector3 a = w.Center + r.At[i], b = w.Center + r.At[(i + 1) % r.At.Length];
            a = w.Nearest(a, w.Center); b = w.Nearest(b, a);
            var near = Physics.OverlapCapsule(a, b, 17f, 1, QueryTriggerInteraction.Ignore);
            foreach (var c in near)
                if (c.name != "Bedrock" && c.name != "Solid ground") { at = i; return c.name + " under " + c.transform.parent.name + " at " + i; }
        }
        return "";
    }
}
