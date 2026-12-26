using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// What it takes to bring something down. A bolt carries a Grade too: guns are
// Light (Mk III: Solid), cannons Solid / Heavy / Giant by mark, and a charged
// shot is Giant. Anything a grade above the bolt only gets scorched.
public enum Grade { Fixed = -1, Light, Solid, Heavy, Giant }

// Makes a town, a site or a stretch of line breakable. The owner still draws
// everything as ONE mesh; KitMesh.Part() notes which run of vertices is which
// building. When one falls, a copy of it topples or sinks while the original is
// crushed in place to a scorched, ragged stump, and its walls shrink to match.
// Nothing here is saved: people rebuild once you leave the world.
public class Breakage : MonoBehaviour
{
    public class Wall : MonoBehaviour { public Breakage owner; public int part; }

    class Piece
    {
        public KitMesh.Piece run;
        public float hurt;
        public bool down;
        public readonly List<BoxCollider> walls = new List<BoxCollider>();
        public readonly List<Burn> fires = new List<Burn>();
        public readonly List<Transform> moving = new List<Transform>(); // blades, dishes: they go with it
    }

    readonly List<Piece> pieces = new List<Piece>();
    HashSet<int> fallen;      // the owner's record: survives Lower and Raise
    Mesh mesh;
    Material mat;
    public System.Action<int, Vector3, Grade> Fell;

    static readonly List<Vector3> v = new List<Vector3>(), n = new List<Vector3>();
    static readonly List<Vector2> uv = new List<Vector2>();
    static readonly List<Color> c = new List<Color>();
    static readonly List<int> t = new List<int>();

    public bool Shut;         // not yet: the story still needs it standing
    public int Count => pieces.Count;
    public bool Down(int i) => pieces[i].down;
    public Grade GradeOf(int i) => pieces[i].run.grade;

    public static Breakage On(GameObject go, Mesh mesh, Material mat, KitMesh k, HashSet<int> fallen) => On(go, mesh, mat, k.Pieces(), fallen);

    public static Breakage On(GameObject go, Mesh mesh, Material mat, KitMesh.Piece[] runs, HashSet<int> fallen)
    {
        var b = go.GetComponent<Breakage>();
        if (b == null) b = go.AddComponent<Breakage>();
        b.pieces.Clear();
        b.mesh = mesh;
        b.mat = mat;
        b.fallen = fallen;
        b.Fell = null;
        foreach (var run in runs) b.pieces.Add(new Piece { run = run });
        return b;
    }

    // Box colliders, a dozen a step, then whatever was already knocked down.
    public IEnumerator Harden(KitMesh k)
    {
        int done = 0;
        for (int p = 0; p < pieces.Count; p++)
            for (int i = pieces[p].run.s0; i < pieces[p].run.s1; i++)
            {
                var s = k.Solids[i];
                AddWall(p, transform, s.center, Quaternion.Euler(0f, s.yaw, 0f), s.size);
                if (++done % 12 == 0) yield return null;
            }
        var again = Restore();
        while (again.MoveNext()) yield return null;
    }

    // Whatever was knocked down before we saw it: no fire, no noise, a few a step.
    // Reading and writing the mesh is most of the cost, so a step does it once.
    public IEnumerator Restore(int step = 8)
    {
        var due = new List<int>();
        foreach (int i in fallen) if (i < pieces.Count && !pieces[i].down) due.Add(i);
        for (int n = 0; n < due.Count; n += step)
        {
            Unpack();
            for (int i = n; i < due.Count && i < n + step; i++) Crush(due[i], false, Vector3.forward);
            Pack();
            yield return null;
        }
    }

    // All of it now: somebody has just arrived.
    public void Catch() { var all = Restore(Mathf.Max(1, pieces.Count)); while (all.MoveNext()) { } }

    void Unpack() { if (mesh != null) { mesh.GetVertices(v); mesh.GetColors(c); } }
    void Pack() { if (mesh != null) { mesh.SetVertices(v); mesh.SetColors(c); } }

    public void AddWall(int part, Transform parent, Vector3 mid, Quaternion rot, Vector3 size)
    {
        var go = new GameObject("Wall");
        go.transform.SetParent(parent, false);
        go.transform.localPosition = mid;
        go.transform.localRotation = rot;
        var box = go.AddComponent<BoxCollider>();
        box.size = size;
        Own(part, box);
    }

    public void Own(int part, BoxCollider box)
    {
        var w = box.GetComponent<Wall>();
        if (w == null) w = box.gameObject.AddComponent<Wall>();
        w.owner = this;
        w.part = part;
        pieces[part].walls.Add(box);
    }

    public void Carries(int part, Transform moving) { pieces[part].moving.Add(moving); }

    // ── Being shot at ────────────────────────────────────────────────────────

    static float saidAt = -99f;

    // True when it came down.
    public bool Hit(int part, Vector3 at, Vector3 way, Grade force, int damage)
    {
        var p = pieces[part];
        var gm = GameManager.Instance;
        if (p.down) return false;
        if (Shut || p.run.grade == Grade.Fixed || force < p.run.grade)
        {
            if (gm != null && Time.time - saidAt > 6f)
            {
                saidAt = Time.time;
                gm.AnnounceMsg(Shut || p.run.grade == Grade.Fixed ? "SHIELDED — NOTHING GETS THROUGH THAT" : Wants(p.run.grade));
            }
            return false;
        }
        p.hurt += damage;
        if (p.hurt < Toughness(p.run.grade))
        {
            Wound(p, at, damage);
            return false;
        }
        Topple(part, way);
        return true;
    }

    // It holds, but it is on fire: worse with every hit.
    void Wound(Piece p, Vector3 at, int damage)
    {
        bool rock = p.run.sits;
        Blaze.Smoke(at, 6, 4f + damage, 6f, rock ? 0.75f : 0.3f, 2f);
        if (rock) return;
        float worse = p.hurt / Toughness(p.run.grade);
        Blaze.Fireball(at, 2f + 0.8f * damage + 2f * worse);
        SFX.Play(SFX.Id.Boom, at, 0.6f, 1.2f);
        var b = Burn.Light(transform, transform.InverseTransformPoint(at), 1.6f + 2.4f * worse, 18f);
        if (b != null) p.fires.Add(b);
    }

    public static float Toughness(Grade g) => g == Grade.Light ? 1f : g == Grade.Solid ? 4f : g == Grade.Heavy ? 9f : 24f;

    public static string Wants(Grade g)
        => g == Grade.Solid ? "TOO SOLID FOR THESE GUNS — BRING A CANNON"
         : g == Grade.Heavy ? "TOO STRONG — A MK II CANNON WOULD BREAK IT"
                            : "TOO STRONG — A MK III CANNON OR A CHARGED SHOT WOULD BREAK IT";

    public void Topple(int part, Vector3 way)
    {
        if (pieces[part].down) return;
        fallen.Add(part);
        Crew.Felled(this, part, way);
        Unpack();
        Vector3 at = Crush(part, true, way);
        Pack();
        if (Application.isPlaying) Gather.Broke(this, pieces[part].run.grade, pieces[part].run.sits, at);
        if (Fell != null) Fell(part, at, pieces[part].run.grade);
    }

    // Between Unpack and Pack. Returns the middle of its footprint.
    Vector3 Crush(int part, bool show, Vector3 way)
    {
        var p = pieces[part];
        p.down = true;
        int v0 = p.run.v0, v1 = p.run.v1;
        if (mesh == null || v1 <= v0) return transform.position;
        Vector3 lo = v[v0], hi = lo;
        for (int i = v0; i < v1; i++) { lo = Vector3.Min(lo, v[i]); hi = Vector3.Max(hi, v[i]); }
        if (p.run.sits) lo.y = Mathf.Max(lo.y, Mathf.Min(p.run.low, hi.y));
        Vector3 mid = (lo + hi) * 0.5f, foot = new Vector3(mid.x, lo.y, mid.z);
        float tall = hi.y - lo.y, wide = Mathf.Max(hi.x - lo.x, hi.z - lo.z);

        if (show && Application.isPlaying)
        {
            foreach (var f in p.fires) if (f != null) Destroy(f.gameObject);
            p.fires.Clear();
            var whole = Copy(v0, v1, p.run.t0, p.run.t1, foot);
            Vector3 at = transform.TransformPoint(foot);
            bool rock = p.run.sits, mast = tall > wide * 2.2f && wide < 16f;
            Transform with = mast ? Falling.Drop(transform, whole, mat, foot, tall, wide, way).transform
                                  : Collapse.Start(transform, whole, mat, foot, tall, wide, way, rock).transform;
            // What it carried goes too: with a mast as it topples, blown off anything else.
            foreach (var m in p.moving)
                if (m == null) continue;
                else if (mast) m.SetParent(with, true);
                else { Blaze.Fireball(m.position, 7f); m.gameObject.SetActive(false); }
            if (!rock) Blaze.Fireball(at + Vector3.up * Mathf.Min(tall * 0.2f, 14f), Mathf.Clamp(wide * 0.35f, 2.5f, 13f));
            else Blaze.Wave(at, wide * 0.4f, 9f, Mathf.Clamp(wide * 0.3f, 3f, 14f), 0.75f);
            if (tall > 12f) SFX.Play(SFX.Id.Rubble, at, 0.9f, tall > 60f ? 0.75f : 1f);
            SFX.Play(tall > 24f ? SFX.Id.BigBoom : SFX.Id.Boom, at, 1f, tall > 60f ? 0.6f : 0.85f);
            // And then it burns for a while.
            if (!rock && !p.run.gone)
                for (int i = 0; i < (p.run.grade == Grade.Light ? 1 : wide > 22f ? 3 : 2); i++)
                    Burn.Light(transform, foot + new Vector3(Random.Range(-0.3f, 0.3f) * wide, Mathf.Clamp(tall * 0.09f, 0.4f, 7f), Random.Range(-0.3f, 0.3f) * wide),
                               Mathf.Clamp(wide * 0.16f, 1.2f, 6.5f), p.run.grade == Grade.Light ? 9f : Random.Range(26f, 45f));
        }
        else foreach (var m in p.moving) if (m != null) m.gameObject.SetActive(false);

        // Everything above a ragged line comes down to it and in toward the middle.
        float stump = p.run.gone ? 0f : Mathf.Clamp(tall * 0.16f, 0.5f, 13f);
        FindFeet(p, lo.y + stump * 0.5f);
        for (int i = v0; i < v1; i++)
        {
            Vector3 q = v[i];
            if (p.run.gone) { v[i] = foot; continue; }
            float line = lo.y + stump * (0.3f + 0.9f * Mathf.PerlinNoise(q.x * 0.21f + 40f, q.z * 0.21f + 40f));
            if (q.y > line)
            {
                // Bridges, brims and the span of an arch leave nothing behind.
                q.y = Stands(q) ? line : lo.y - 3f;
                q.x = Mathf.Lerp(mid.x, q.x, 0.82f);
                q.z = Mathf.Lerp(mid.z, q.z, 0.82f);
                v[i] = q;
            }
            Color k = Color.Lerp(c[i], new Color(0.07f, 0.065f, 0.06f), 0.62f);
            k.a = 1f; // the lights are out
            c[i] = k;
        }

        foreach (var w in p.walls)
        {
            if (w == null) continue;
            var tr = w.transform;
            if (p.run.sits) // carved rock: boxes at any angle, so start again from its footprint
            {
                w.enabled = false;
                continue;
            }
            float bottom = tr.localPosition.y - w.size.y * 0.5f;
            if (stump <= 1f || bottom > lo.y + stump * 0.5f) { w.enabled = false; continue; }
            float h = Mathf.Min(w.size.y, stump * 0.75f);
            w.size = new Vector3(w.size.x * 0.88f, h, w.size.z * 0.88f);
            tr.localPosition = new Vector3(tr.localPosition.x, bottom + h * 0.5f, tr.localPosition.z);
        }
        if (p.run.sits)
            foreach (var f in feet)
                AddWall(part, transform, new Vector3(f.x, lo.y, f.y), Quaternion.identity, new Vector3(f.z * 1.3f, stump, f.w * 1.3f));
        if (stump > 1f) Heap(part, foot, wide, c[v0]);
        return transform.TransformPoint(foot);
    }

    // Where the walls that reach the ground stand: middle and half size, squared
    // up to the owner's axes. None at all means the whole of it does.
    static readonly List<Vector4> feet = new List<Vector4>();

    void FindFeet(Piece p, float line)
    {
        feet.Clear();
        foreach (var w in p.walls)
        {
            if (w == null || !w.enabled) continue;
            Matrix4x4 m = transform.worldToLocalMatrix * w.transform.localToWorldMatrix;
            Vector3 mid = m.MultiplyPoint3x4(w.center), h = w.size * 0.5f;
            Vector3 x = m.MultiplyVector(new Vector3(h.x, 0f, 0f)), y = m.MultiplyVector(new Vector3(0f, h.y, 0f)), z = m.MultiplyVector(new Vector3(0f, 0f, h.z));
            if (mid.y - Mathf.Abs(x.y) - Mathf.Abs(y.y) - Mathf.Abs(z.y) > line) continue;
            feet.Add(new Vector4(mid.x, mid.z, Mathf.Abs(x.x) + Mathf.Abs(y.x) + Mathf.Abs(z.x), Mathf.Abs(x.z) + Mathf.Abs(y.z) + Mathf.Abs(z.z)));
        }
    }

    static bool Stands(Vector3 q)
    {
        if (feet.Count == 0) return true;
        foreach (var f in feet)
            if (Mathf.Abs(q.x - f.x) < f.z + 2.5f && Mathf.Abs(q.z - f.y) < f.w + 2.5f) return true;
        return false;
    }

    // Broken blocks lying round it.
    void Heap(int part, Vector3 foot, float wide, Color stone)
    {
        var rng = new System.Random(part * 7919 + 13);
        var k = new KitMesh(12f);
        float r = Mathf.Min(wide, 60f) * 0.5f;
        int many = Mathf.Clamp((int)(r * 1.1f), 5, 22);
        for (int i = 0; i < many; i++)
        {
            float a = (float)rng.NextDouble() * Mathf.PI * 2f, d = r * (0.35f + 0.85f * (float)rng.NextDouble()), s = 0.6f + r * 0.11f * (float)rng.NextDouble();
            Vector3 at = foot + new Vector3(Mathf.Cos(a) * d, 0f, Mathf.Sin(a) * d);
            Color col = stone * (0.8f + 0.7f * (float)rng.NextDouble());
            col.a = 1f;
            if (i % 3 == 0) k.Rock(at, s, rng, col);
            else k.Slab(at + Vector3.up * s * 0.35f, Quaternion.Euler(rng.Next(-40, 40), rng.Next(360), rng.Next(-30, 30)), new Vector3(s * 2.2f, s * 0.6f, s * 1.3f), col, 0.8f);
        }
        var go = new GameObject("Rubble");
        go.transform.SetParent(transform, false);
        go.AddComponent<MeshFilter>().sharedMesh = k.Build("Rubble");
        go.AddComponent<MeshRenderer>().sharedMaterial = mat;
        go.AddComponent<OwnMesh>();
    }

    Mesh Copy(int v0, int v1, int t0, int t1, Vector3 foot) => Cut(mesh, v, c, v0, v1, t0, t1, foot);

    // One run of a big mesh as a mesh of its own, standing on `foot`.
    public static Mesh Cut(Mesh from, List<Vector3> verts, List<Color> cols, int v0, int v1, int t0, int t1, Vector3 foot)
    {
        from.GetNormals(n);
        from.GetUVs(0, uv);
        from.GetTriangles(t, 0);
        int many = v1 - v0;
        var v2 = new Vector3[many];
        for (int i = 0; i < many; i++) v2[i] = verts[v0 + i] - foot;
        var t2 = new int[t1 - t0];
        for (int i = 0; i < t2.Length; i++) t2[i] = t[t0 + i] - v0;
        var m = new Mesh { name = "Falling" };
        if (many > 65000) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
        m.vertices = v2;
        m.normals = n.GetRange(v0, many).ToArray();
        m.uv = uv.GetRange(v0, many).ToArray();
        m.colors = cols.GetRange(v0, many).ToArray();
        m.triangles = t2;
        return m;
    }
}

// A mesh nobody else keeps a hold of: goes when its object does.
public class OwnMesh : MonoBehaviour
{
    void OnDestroy()
    {
        var f = GetComponent<MeshFilter>();
        if (f != null) Free(f.sharedMesh);
    }

    public static void Free(Object made)
    {
        if (made == null) return;
        if (Application.isPlaying) Destroy(made); else DestroyImmediate(made);
    }
}

// On its way down. Slender things go over like a tree; broad ones drop into
// their own dust.
public class Falling : MonoBehaviour
{
    Vector3 foot, axis;
    float tall, wide, age, time, lean;
    bool over;

    public static Falling Drop(Transform parent, Mesh mesh, Material mat, Vector3 foot, float tall, float wide, Vector3 way)
    {
        var go = new GameObject("Falling");
        go.transform.SetParent(parent, false);
        go.transform.localPosition = foot;
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        go.AddComponent<MeshRenderer>().sharedMaterial = mat;
        go.AddComponent<OwnMesh>();
        var f = go.AddComponent<Falling>();
        f.foot = foot;
        f.tall = tall;
        f.wide = wide;
        way.y = 0f;
        if (way.sqrMagnitude < 0.01f) way = Vector3.forward;
        f.axis = Vector3.Cross(Vector3.up, Quaternion.Euler(0f, Random.Range(-25f, 25f), 0f) * way.normalized);
        f.over = tall > wide * 2.2f;
        f.lean = f.over ? 88f : Random.Range(5f, 16f);
        f.time = Mathf.Clamp(Mathf.Sqrt(tall) * 0.38f, 0.8f, 4.2f);
        return f;
    }

    void Update()
    {
        age += Time.deltaTime;
        float k = Mathf.Clamp01(age / time), fall = k * k;
        transform.localRotation = Quaternion.AngleAxis(lean * (over ? fall * k : fall), axis);
        float sunk = over ? tall * 0.08f * Mathf.Clamp01((age - time) / 1.4f) + wide * Mathf.Clamp01((age - time - 1f) / 2f) : (tall + 2f) * fall;
        transform.localPosition = foot + Vector3.down * sunk;
        if (Random.value < Time.deltaTime * 20f && age < time * 1.15f)
        {
            Vector3 at = transform.parent.TransformPoint(foot);
            if (over && k > 0.85f) at += transform.up * tall * Random.value; // where it lands
            else at += new Vector3(Random.Range(-0.5f, 0.5f) * wide, 1f, Random.Range(-0.5f, 0.5f) * wide);
            FX.Dust(at, 5, Mathf.Clamp(wide * 0.7f, 3f, 24f), Mathf.Clamp(tall * 0.12f, 2f, 9f));
        }
        if (age > (over ? time + 3f : time)) Destroy(gameObject);
    }
}
