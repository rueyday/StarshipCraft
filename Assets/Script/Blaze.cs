using System.Collections.Generic;
using UnityEngine;

// Fire and smoke for things coming down. Three particle systems for the whole
// world, fed by Emit: a burning street costs three draws, not thirty.
public static class Blaze
{
    static ParticleSystem smoke, fire, embers;

    static ParticleSystem Make(string name, bool glows, int most, Gradient tint, float grow, float rise, float drag)
    {
        var go = new GameObject(name);
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop();
        go.GetComponent<ParticleSystemRenderer>().material = glows ? FX.ParticleMat(FX.SprPuff) : FX.SmokeMat();
        var main = ps.main;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = Web.Active || TouchControls.Enabled ? most / 2 : most;
        main.gravityModifier = -rise;
        main.playOnAwake = false;
        var em = ps.emission;
        em.enabled = false;
        var col = ps.colorOverLifetime;
        col.enabled = true;
        col.color = tint;
        var size = ps.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.4f, 1f, grow));
        var spin = ps.rotationOverLifetime;
        spin.enabled = true;
        spin.z = new ParticleSystem.MinMaxCurve(-0.4f, 0.4f);
        var slow = ps.limitVelocityOverLifetime;
        slow.enabled = drag > 0f;
        slow.limit = glows ? 2.5f : 5.5f;
        slow.dampen = drag;
        ps.Play();
        return ps;
    }

    static Gradient Ramp(Color a, Color b, Color c, float full, float peak)
    {
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(a, 0f), new GradientColorKey(b, 0.35f), new GradientColorKey(c, 1f) },
                  new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(peak, full), new GradientAlphaKey(peak * 0.6f, 0.55f), new GradientAlphaKey(0f, 1f) });
        return g;
    }

    static bool Ready()
    {
        if (!Application.isPlaying) return false;
        if (smoke != null) return true;
        smoke = Make("Smoke", false, 1100, Ramp(Color.white, Color.white, Color.white, 0.1f, 0.8f), 1.7f, 0.05f, 0.07f);
        fire = Make("Fire", true, 700, Ramp(new Color(1f, 0.9f, 0.6f), new Color(1f, 0.48f, 0.12f), new Color(0.5f, 0.08f, 0.02f), 0.06f, 1f), 1.15f, 0.12f, 0.1f);
        embers = Make("Embers", true, 400, Ramp(new Color(1f, 0.85f, 0.5f), new Color(1f, 0.5f, 0.15f), new Color(0.8f, 0.15f, 0.02f), 0.02f, 1f), 0.5f, -0.35f, 0f);
        return true;
    }

    static void Put(ParticleSystem ps, Vector3 at, Vector3 way, float size, float life, Color col)
        => ps.Emit(new ParticleSystem.EmitParams { position = at, velocity = way, startSize = size * (ps == embers ? 1f : 1.75f), startLifetime = life, startColor = col, rotation = Random.Range(0f, 360f) }, 1);

    // 0 soot, 1 pale dust, 2 snow.
    static Color Tone(float shade, float vary, float a)
    {
        float k = (shade < 1f ? Mathf.Lerp(0.05f, 0.52f, shade) : Mathf.Lerp(0.52f, 0.98f, shade - 1f)) * Random.Range(1f - vary, 1f + vary), cold = Mathf.Clamp01(shade - 1f);
        return new Color(k * (1f - 0.14f * cold), k * (0.96f - 0.01f * cold), k * (0.9f + 0.22f * cold), a);
    }

    public static void Smoke(Vector3 at, int count, float size, float speed, float shade, float rise = 3f, float spread = 0.3f)
    {
        if (!Ready()) return;
        for (int i = 0; i < count; i++)
        {
            Vector3 o = Random.insideUnitSphere;
            o.y = Mathf.Abs(o.y);
            Put(smoke, at + o * size * spread, o * speed + Vector3.up * rise * Random.Range(0.5f, 1.2f), size * Random.Range(0.6f, 1.3f),
                Random.Range(2.6f, 6.4f), Tone(shade, 0.25f, Random.Range(0.6f, 0.95f)));
        }
    }

    // Rolls out along the ground from something heavy landing.
    public static void Wave(Vector3 at, float radius, float speed, float size, float shade)
    {
        if (!Ready()) return;
        int n = Mathf.Clamp((int)(radius * 1.1f), 12, 34);
        for (int i = 0; i < n; i++)
        {
            Vector3 way = Quaternion.Euler(0f, (i + Random.value) * 360f / n, 0f) * Vector3.forward;
            Put(smoke, at + way * radius * Random.Range(0.5f, 0.9f) + Vector3.up * size * 0.25f, way * speed * Random.Range(1.2f, 3f) + Vector3.up * Random.Range(0.2f, 2f),
                size * Random.Range(0.7f, 1.3f), Random.Range(2.5f, 5f), Tone(shade, 0.2f, 0.85f));
        }
    }

    public static void Fireball(Vector3 at, float size, bool sparks = true)
    {
        if (!Ready()) return;
        for (int i = 0; i < 9; i++)
        {
            Vector3 o = Random.onUnitSphere;
            Put(fire, at + o * size * 0.25f, o * size * Random.Range(0.6f, 1.8f) + Vector3.up * size * 0.6f, size * Random.Range(0.6f, 1.2f), Random.Range(0.45f, 1.1f), Color.white);
        }
        Smoke(at, 4, size * 1.1f, size * 0.7f, 0.06f, size * 0.7f);
        if (sparks) Sparks(at, 8, size * 2.4f + 6f);
        FX.Flash(at, new Color(1f, 0.6f, 0.25f), Mathf.Clamp(size * 0.9f, 2f, 9f), 0.35f);
    }

    public static void Flames(Vector3 at, int count, float size)
    {
        if (!Ready()) return;
        for (int i = 0; i < count; i++)
        {
            Vector3 o = Random.insideUnitSphere * size * 0.5f;
            o.y = Mathf.Abs(o.y) * 0.4f;
            Put(fire, at + o, new Vector3(o.x * 0.3f, size * Random.Range(1f, 2.2f), o.z * 0.3f), size * Random.Range(0.5f, 1.1f), Random.Range(0.4f, 0.95f), Color.white);
        }
    }

    public static void Sparks(Vector3 at, int count, float speed)
    {
        if (!Ready()) return;
        for (int i = 0; i < count; i++)
        {
            Vector3 o = Random.onUnitSphere;
            o.y = Mathf.Abs(o.y) + 0.3f;
            Put(embers, at, o * speed * Random.Range(0.4f, 1f), Random.Range(0.3f, 0.9f), Random.Range(0.8f, 2f), Color.white);
        }
    }

    // One burst of dust and nothing else.
    public static void Dust(Vector3 at, int count, float size, float speed) => Smoke(at, count, size, speed, 0.8f, 1f);
}

// Something still on fire: a stump, or a wall that has been hit but holds.
public class Burn : MonoBehaviour
{
    static readonly List<Burn> all = new List<Burn>();
    const int Most = 16;
    float size, left, whole, due;

    public static Burn Light(Transform parent, Vector3 local, float size, float seconds)
    {
        if (!Application.isPlaying) return null;
        while (all.Count >= Most) { var old = all[0]; all.RemoveAt(0); if (old != null) Destroy(old.gameObject); }
        var go = new GameObject("Burning");
        go.transform.SetParent(parent, false);
        go.transform.localPosition = local;
        var b = go.AddComponent<Burn>();
        b.size = size;
        b.left = b.whole = seconds;
        all.Add(b);
        return b;
    }

    void Update()
    {
        left -= Time.deltaTime;
        if (left <= 0f) { Destroy(gameObject); return; }
        due -= Time.deltaTime;
        if (due > 0f) return;
        due = Random.Range(0.09f, 0.17f);
        var cam = Camera.main;
        if (cam == null || (cam.transform.position - transform.position).sqrMagnitude > 1500f * 1500f) return;
        // Flames die down first; the smoke goes on.
        float k = left / whole;
        if (k > 0.3f) Blaze.Flames(transform.position, k > 0.6f ? 2 : 1, size * Mathf.Lerp(0.5f, 1f, k));
        if (Random.value < 0.75f) Blaze.Smoke(transform.position + Vector3.up * size, 1, size * 1.9f, 1.2f, 0.05f, 7f + size * 1.1f);
        if (Random.value < 0.12f) Blaze.Sparks(transform.position, 2, 5f + size);
    }

    void OnDestroy() { all.Remove(this); }
}

// A building going down: charges run up it, it breaks across into sections, the
// lowest is crushed by what is above, the rest lean out and follow it into a
// wall of dust. Rock falls the same way without the fire.
public class Collapse : MonoBehaviour
{
    class Section { public Transform t; public float y0, tall, from, takes, lean; public Vector3 slip; public bool landed; }
    struct Chunk { public Transform t; public Vector3 v, spin; public bool hot, down; }

    readonly List<Section> parts = new List<Section>();
    readonly List<Chunk> chunks = new List<Chunk>();
    static Mesh block;
    Vector3 axis;
    float age, tall, wide, blastT, end;
    int blasts;
    bool rock;

    // `whole` stands on its own origin; it is used up.
    public static Collapse Start(Transform parent, Mesh whole, Material mat, Vector3 foot, float tall, float wide, Vector3 way, bool rock)
    {
        var go = new GameObject("Collapse");
        go.transform.SetParent(parent, false);
        go.transform.localPosition = foot;
        var c = go.AddComponent<Collapse>();
        c.tall = tall;
        c.wide = wide;
        c.rock = rock;
        way.y = 0f;
        way = way.sqrMagnitude < 0.01f ? Vector3.forward : way.normalized;
        way = Quaternion.Euler(0f, Random.Range(-30f, 30f), 0f) * way;
        c.axis = Vector3.Cross(Vector3.up, way);

        int n = tall < 13f ? 1 : tall < 38f ? 2 : tall < 90f ? 3 : 4;
        var cut = new Slicer(whole);
        float y = -4f, at = n > 1 ? 0.45f : 0.1f;
        for (int i = 0; i < n; i++)
        {
            float top = i == n - 1 ? tall + 1f : tall * (i + 1f) / n * Random.Range(0.86f, 1.06f);
            var mesh = n == 1 ? whole : cut.Between(y, top, i > 0, i < n - 1);
            var s = new GameObject("Section");
            s.transform.SetParent(go.transform, false);
            s.AddComponent<MeshFilter>().sharedMesh = mesh;
            s.AddComponent<MeshRenderer>().sharedMaterial = mat;
            s.AddComponent<OwnMesh>();
            float foot0 = Mathf.Max(0f, y), h = top - foot0;
            // Stand it on its own lower edge, so it can lean and be crushed about it.
            var pivot = new GameObject("Pivot").transform;
            pivot.SetParent(go.transform, false);
            pivot.localPosition = Vector3.up * foot0;
            s.transform.SetParent(pivot, false);
            s.transform.localPosition = Vector3.down * foot0;
            float takes = 0.55f + Mathf.Sqrt(h) * 0.17f;
            c.parts.Add(new Section { t = pivot, y0 = foot0, tall = h, from = at, takes = takes, lean = i == 0 ? Random.Range(2f, 6f) : Random.Range(9f, 17f) * i, slip = way * wide * 0.16f * i });
            at += takes * 0.62f;
            y = top;
        }
        if (n > 1) OwnMesh.Free(whole);
        c.end = at + 5f;
        c.blasts = rock ? 0 : Mathf.Clamp((int)(tall / 7f), 1, 12);
        c.Throw(mat, way);
        return c;
    }

    void Throw(Material mat, Vector3 way)
    {
        if (block == null)
        {
            var k = new KitMesh(6f);
            k.Slab(Vector3.zero, Quaternion.identity, new Vector3(1f, 0.7f, 1.4f), new Color(0.2f, 0.19f, 0.18f, 1f), 0.75f);
            block = k.Build("Chunk");
        }
        int n = Mathf.Clamp((int)(tall * 0.35f), 4, Web.Active ? 12 : 20);
        for (int i = 0; i < n; i++)
        {
            var go = new GameObject("Chunk");
            go.transform.SetParent(transform, false);
            go.transform.localPosition = new Vector3(Random.Range(-0.4f, 0.4f) * wide, Random.Range(0.15f, 0.95f) * tall, Random.Range(-0.4f, 0.4f) * wide);
            go.transform.localRotation = Random.rotation;
            go.transform.localScale = Vector3.one * Random.Range(0.7f, 1f + Mathf.Min(wide, 40f) * 0.09f);
            go.AddComponent<MeshFilter>().sharedMesh = block;
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            Vector3 o = Random.insideUnitSphere;
            chunks.Add(new Chunk { t = go.transform, v = new Vector3(o.x * 20f, Random.Range(4f, 17f), o.z * 20f) + way * 7f, spin = Random.insideUnitSphere * 320f, hot = !rock && i % 3 == 0 });
        }
    }

    void Update()
    {
        float dt = Time.deltaTime;
        age += dt;
        Vector3 foot = transform.position;

        // Charges, from the bottom up.
        blastT -= dt;
        if (blasts > 0 && blastT <= 0f)
        {
            blastT = Random.Range(0.07f, 0.17f);
            float k = 1f - blasts / Mathf.Clamp(tall / 7f, 1f, 12f);
            blasts--;
            float a = Random.value * Mathf.PI * 2f, r = wide * 0.36f;
            Vector3 at = foot + new Vector3(Mathf.Cos(a) * r, tall * (0.06f + 0.8f * k) * (age < 1f ? 1f : 0.5f), Mathf.Sin(a) * r);
            Blaze.Fireball(at, Mathf.Clamp(wide * 0.26f, 2f, 11f));
            SFX.Play(SFX.Id.Boom, at, 0.75f, Random.Range(0.75f, 1.05f));
        }

        // Each section rides on what is left of the ones below.
        float under = 0f;
        for (int i = 0; i < parts.Count; i++)
        {
            var s = parts[i];
            float k = Mathf.Clamp01((age - s.from) / s.takes), sink = k * k;
            float sway = Mathf.Clamp01((age - (i > 0 ? parts[0].from : s.from)) / (s.from + s.takes - parts[0].from + 0.01f));
            float left = 1f - 0.97f * sink;
            s.t.localPosition = new Vector3(s.slip.x * sway * sway, under, s.slip.z * sway * sway);
            s.t.localRotation = Quaternion.AngleAxis(s.lean * sway * sway, axis);
            s.t.localScale = new Vector3(1f + 0.12f * sink, left, 1f + 0.12f * sink);
            under += s.tall * left;
            if (k > 0.05f && k < 1f)
            {
                Vector3 seam = s.t.position + new Vector3(Random.Range(-0.5f, 0.5f) * wide, Random.value * s.tall * left * 0.4f, Random.Range(-0.5f, 0.5f) * wide);
                if (Random.value < dt * 26f) Blaze.Smoke(seam, 2, Mathf.Clamp(wide * 0.5f, 3f, 20f), wide * 0.3f, rock ? 0.75f : 0.4f, 2f);
                if (!rock && Random.value < dt * 9f) Blaze.Fireball(seam, Mathf.Clamp(wide * 0.17f, 1.5f, 7f), false);
            }
            if (k >= 1f && !s.landed)
            {
                s.landed = true;
                s.t.gameObject.SetActive(false);
                float r = wide * 0.5f + 2f;
                Blaze.Wave(foot + Vector3.up, r, Mathf.Clamp(s.tall * 0.5f, 5f, 16f), Mathf.Clamp(wide * 0.45f, 3f, 17f), 0.75f);
                Blaze.Smoke(foot + Vector3.up * 3f, 9, Mathf.Clamp(wide * 0.6f, 4f, 24f), 5f, rock ? 0.7f : 0.22f, 7f, 0.6f);
                if (!rock) Blaze.Fireball(foot + Vector3.up * 3f, Mathf.Clamp(wide * 0.3f, 2f, 13f));
                SFX.Play(SFX.Id.BigBoom, foot, 1f, Mathf.Lerp(0.9f, 0.5f, Mathf.Clamp01(tall / 90f)));
                var gm = GameManager.Instance;
                if (gm != null && gm.Focus != null)
                    gm.CameraShake(Mathf.Clamp(s.tall / 30f, 0.2f, 1.1f) * Mathf.Clamp01(1.3f - (gm.Focus.position - foot).magnitude / 420f));
            }
        }

        for (int i = 0; i < chunks.Count; i++)
        {
            var c = chunks[i];
            if (c.down) continue;
            c.v += Vector3.down * 17f * dt;
            c.t.localPosition += c.v * dt;
            c.t.Rotate(c.spin * dt, Space.Self);
            if (c.hot && Random.value < dt * 16f) Blaze.Smoke(c.t.position, 1, c.t.localScale.x * 1.5f, 0.5f, 0.08f, 0.5f);
            if (c.hot && Random.value < dt * 14f) Blaze.Flames(c.t.position, 1, c.t.localScale.x * 0.9f);
            if (c.t.localPosition.y < 0.3f && c.v.y < 0f)
            {
                Blaze.Dust(c.t.position, 2, 2f + c.t.localScale.x, 2f);
                if (c.v.y < -7f) { c.v = new Vector3(c.v.x * 0.45f, -c.v.y * 0.28f, c.v.z * 0.45f); c.spin *= 0.4f; }
                else c.down = true;
            }
            chunks[i] = c;
        }
        if (age > end) Destroy(gameObject);
    }
}

// Cuts a mesh across at given heights, with a dark floor over each open end.
class Slicer
{
    struct Vert { public Vector3 p, n; public Vector2 u; public Color c; }
    readonly Vector3[] v, n;
    readonly Vector2[] uv;
    readonly Color[] c;
    readonly int[] t;
    readonly List<Vert> poly = new List<Vert>(8), next = new List<Vert>(8);
    readonly List<Vector3> ov = new List<Vector3>(), on = new List<Vector3>();
    readonly List<Vector2> ou = new List<Vector2>();
    readonly List<Color> oc = new List<Color>();
    readonly List<int> ot = new List<int>();

    public Slicer(Mesh m)
    {
        v = m.vertices; n = m.normals; uv = m.uv; c = m.colors; t = m.triangles;
        for (int i = 0; i < c.Length; i++) // the power goes: most windows die, a few flicker on as fires
        {
            if (c[i].a > 0.95f) continue;
            bool lit = Mathf.PerlinNoise(v[i].x * 0.13f + 7f, v[i].y * 0.13f + v[i].z * 0.11f) > 0.62f;
            c[i] = lit ? new Color(1f, 0.42f, 0.1f, c[i].a) : new Color(0.05f, 0.05f, 0.06f, 1f);
        }
    }

    public Mesh Between(float lo, float hi, bool floor, bool roof)
    {
        ov.Clear(); on.Clear(); ou.Clear(); oc.Clear(); ot.Clear();
        Vector4 atLo = new Vector4(1e9f, 1e9f, -1e9f, -1e9f), atHi = atLo;
        for (int i = 0; i < t.Length; i += 3)
        {
            float a = v[t[i]].y, b = v[t[i + 1]].y, d = v[t[i + 2]].y;
            float least = Mathf.Min(a, Mathf.Min(b, d)), most = Mathf.Max(a, Mathf.Max(b, d));
            if (most <= lo || least >= hi) continue;
            poly.Clear();
            for (int j = 0; j < 3; j++) { int k = t[i + j]; poly.Add(new Vert { p = v[k], n = n[k], u = uv[k], c = c[k] }); }
            if (least < lo) Clip(lo, 1f, ref atLo);
            if (most > hi) Clip(hi, -1f, ref atHi);
            if (poly.Count < 3) continue;
            int first = ov.Count;
            foreach (var q in poly) { ov.Add(q.p); on.Add(q.n); ou.Add(q.u); oc.Add(q.c); }
            for (int j = 2; j < poly.Count; j++) { ot.Add(first); ot.Add(first + j - 1); ot.Add(first + j); }
        }
        if (floor) Cap(atLo, lo, false);
        if (roof) Cap(atHi, hi, true);
        var m = new Mesh { name = "Section" };
        if (ov.Count > 65000) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
        m.SetVertices(ov); m.SetNormals(on); m.SetUVs(0, ou); m.SetColors(oc); m.SetTriangles(ot, 0);
        return m;
    }

    // Keep what lies on `side` of a level; remember how far the cut reaches.
    void Clip(float level, float side, ref Vector4 reach)
    {
        next.Clear();
        for (int i = 0; i < poly.Count; i++)
        {
            var a = poly[i];
            var b = poly[(i + 1) % poly.Count];
            float da = (a.p.y - level) * side, db = (b.p.y - level) * side;
            if (da >= 0f) next.Add(a);
            if (da < 0f == db < 0f) continue;
            float k = da / (da - db);
            var m = new Vert { p = Vector3.Lerp(a.p, b.p, k), n = Vector3.Lerp(a.n, b.n, k), u = Vector2.Lerp(a.u, b.u, k), c = Color.Lerp(a.c, b.c, k) };
            next.Add(m);
            reach.x = Mathf.Min(reach.x, m.p.x); reach.y = Mathf.Min(reach.y, m.p.z);
            reach.z = Mathf.Max(reach.z, m.p.x); reach.w = Mathf.Max(reach.w, m.p.z);
        }
        poly.Clear();
        poly.AddRange(next);
    }

    void Cap(Vector4 r, float y, bool up)
    {
        if (r.x > r.z) return;
        Vector3 mid = new Vector3((r.x + r.z) * 0.5f, y, (r.y + r.w) * 0.5f);
        float x = (r.z - r.x) * 0.4f, z = (r.w - r.y) * 0.4f;
        const int segs = 10;
        int first = ov.Count;
        for (int i = 0; i < segs; i++)
        {
            float a = i * Mathf.PI * 2f / segs;
            ov.Add(mid + new Vector3(Mathf.Cos(a) * x, 0f, Mathf.Sin(a) * z));
            on.Add(up ? Vector3.up : Vector3.down);
            ou.Add(new Vector2(Mathf.Cos(a), Mathf.Sin(a)));
            oc.Add(new Color(0.09f, 0.075f, 0.065f, 1f));
        }
        for (int i = 2; i < segs; i++) { ot.Add(first); ot.Add(up ? first + i : first + i - 1); ot.Add(up ? first + i - 1 : first + i); }
    }
}
