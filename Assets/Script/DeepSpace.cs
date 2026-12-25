using System.Collections.Generic;
using UnityEngine;

// What there is to see between the worlds: the sky itself (a baked river of
// stars and gas, one draw) and the one great thing in each asteroid field.
//
// Gameplay contract: the story meets people at the middle of a field, scans
// the wreck from there and leads escorts home to the carrier, so everything
// solid here stays more than Clear metres from the middle, and on the far
// side of it from the carrier. Laid out from fixed seeds: friends flying
// together must find the same wreck in the same place.
public static class DeepSpace
{
    public const float Clear = 110f;

    static readonly Color Amber = new Color(1f, 0.55f, 0.18f);

    static float Next(System.Random r, float a, float b) => a + (b - a) * (float)r.NextDouble();
    static Vector3 Point(System.Random r)
    {
        Vector3 p;
        do p = new Vector3(Next(r, -1f, 1f), Next(r, -1f, 1f), Next(r, -1f, 1f)); while (p.sqrMagnitude > 1f);
        return p;
    }

    public static Material Rock(float kind) =>
        kind < 0.6f  ? WorldArt.Surface(WorldArt.RockTex(), new Color(0.62f, 0.54f, 0.49f), Color.black, 0.05f, 0.25f, 2f, 1f)
      : kind < 0.85f ? WorldArt.Surface(WorldArt.RockTex(), new Color(0.8f, 0.92f, 1f), Color.black, 0.15f, 0.75f, 2f, 1f)
                     : WorldArt.Surface(WorldArt.RockTex(), new Color(0.6f, 0.52f, 0.44f), Color.black, 0.85f, 0.6f, 2f, 1f);

    // Builds the field's landmark and says where a loose rock may go.
    public static void Landmark(string field, Transform root)
    {
        if (field == "Shatter Field") Planetoid(root);
        else if (field == "The Spindle") Spindle(root);
        else Dreadnought(root);
    }

    // Rocks gather round the landmark instead of filling a ball evenly.
    public static Vector3 RockAt(string field, int i, float radius)
    {
        for (int tries = 0; ; tries++)
        {
            Vector3 p = Random.insideUnitSphere * radius;
            if (field == "Shatter Field" && i % 2 == 0) // thrown out of the break
            {
                Vector3 d = Random.insideUnitSphere; d.x *= 0.35f;
                p = Broken + Quaternion.Euler(0f, 24f, 18f) * d * 420f;
            }
            else if (field == "The Spindle" && i % 3 != 0) // a slow screw round the needle
            {
                float t = i / 30f, a = t * 15f;
                p = Needle + Tilt * new Vector3(Mathf.Cos(a) * (120f + 50f * t), (t - 0.5f) * 640f, Mathf.Sin(a) * (120f + 50f * t))
                  + Random.insideUnitSphere * 22f;
            }
            if (tries > 30 || (p.magnitude > 70f && Free(field, p))) return p;
        }
    }

    static bool Free(string field, Vector3 p)
    {
        if (field == "Shatter Field") return (p - Broken).magnitude > 200f || Mathf.Abs((Quaternion.Inverse(Quaternion.Euler(0f, 24f, 18f)) * (p - Broken)).x) < 26f;
        if (field == "The Spindle") { Vector3 q = Quaternion.Inverse(Tilt) * (p - Needle); return new Vector2(q.x, q.z).magnitude > 85f || Mathf.Abs(q.y) > 360f; }
        return Mathf.Abs(p.x - Grave.x) > 95f || Mathf.Abs(p.y - Grave.y) > 85f || Mathf.Abs(p.z) > 380f;
    }

    static GameObject Child(string name, Transform root, Vector3 at, Quaternion q)
    {
        var g = new GameObject(name);
        g.transform.SetParent(root, false);
        g.transform.localPosition = at;
        g.transform.localRotation = q;
        return g;
    }

    static void Show(GameObject g, Mesh m, params Material[] mats)
    {
        g.AddComponent<MeshFilter>().sharedMesh = m;
        g.AddComponent<MeshRenderer>().sharedMaterials = mats;
    }

    // ── Shatter Field: the world that didn't finish ──────────────────────────

    static readonly Vector3 Broken = new Vector3(60f, -340f, 120f);

    // A planetoid split clean through, its iron heart still bright.
    static void Planetoid(Transform root)
    {
        var at = Child("Planetoid", root, Broken, Quaternion.Euler(0f, 24f, 18f));
        var skin = WorldArt.Surface(WorldArt.RockTex(), new Color(0.58f, 0.5f, 0.45f), Color.black, 0.05f, 0.2f, 6f, 3f);
        var iron = WorldArt.Surface(WorldArt.RockTex(), new Color(0.95f, 0.72f, 0.5f), new Color(0.16f, 0.055f, 0.015f), 0.75f, 0.6f, 9f, 5f);
        for (int s = -1; s <= 1; s += 2)
        {
            var half = Child(s < 0 ? "Half" : "OtherHalf", at.transform, new Vector3(s * 34f, s * 12f, 0f), Quaternion.Euler(s * 5f, 0f, s * 9f));
            Show(half, MeshFactory.CreateHalfRock(77, 165f, s, 5), skin, iron);
            var hit = half.AddComponent<MeshCollider>();
            hit.sharedMesh = MeshFactory.CreateHalfRock(77, 160f, s, 1);
            hit.convex = true;
        }
        Crumbs(at.transform, skin, new System.Random(311), 90, p => new Vector3(p.x * 40f, p.y * 240f, p.z * 240f), 1.5f, 9f);
    }

    // ── The Spindle: a needle of ice and stone, turned by nobody knows what ──

    static readonly Vector3 Needle = new Vector3(-230f, 0f, 170f);
    static readonly Quaternion Tilt = Quaternion.Euler(9f, 0f, 14f);

    static void Spindle(Transform root)
    {
        var at = Child("Needle", root, Needle, Tilt);
        const float tall = 700f;
        const int rows = 110, cols = 40;
        var v = new Vector3[(rows + 1) * (cols + 1)];
        var uv = new Vector2[v.Length];
        var stone = new List<int>(); var ice = new List<int>();
        for (int j = 0; j <= rows; j++)
        {
            float t = j / (float)rows, y = (t - 0.5f) * tall;
            float body = Mathf.Pow(Mathf.Sin(Mathf.PI * Mathf.Clamp(t, 0.004f, 0.996f)), 0.8f);
            for (int i = 0; i <= cols; i++)
            {
                float a = i % cols * Mathf.PI * 2f / cols, u = i % cols / (float)cols;
                float flute = Mathf.Abs(Mathf.Sin(a * 2.5f + t * 13f));             // five grooves, screwed upward
                float r = body * (34f + 17f * flute + 16f * (WorldArt.Fbm(u, t, 5, 91, 4) - 0.5f) + 5f * Mathf.Sin(t * 70f));
                v[j * (cols + 1) + i] = new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r);
                uv[j * (cols + 1) + i] = new Vector2(i / (float)cols * 4f, t * 9f);
                if (i == cols || j == rows) continue;
                int k = j * (cols + 1) + i, up = k + cols + 1;
                (flute < 0.36f ? ice : stone).AddRange(new[] { k, up, k + 1, k + 1, up, up + 1 });
            }
        }
        var m = new Mesh { name = "Needle", subMeshCount = 2 };
        m.vertices = v; m.uv = uv; m.SetTriangles(stone, 0); m.SetTriangles(ice, 1);
        m.RecalculateNormals();
        var n = m.normals; // one skin across the seam
        for (int j = 0; j <= rows; j++) { int a = j * (cols + 1), b = a + cols; n[a] = n[b] = (n[a] + n[b]).normalized; }
        m.normals = n; m.RecalculateBounds();
        Show(at, m, WorldArt.Surface(WorldArt.RockTex(), new Color(0.5f, 0.49f, 0.53f), Color.black, 0.1f, 0.3f),
                    WorldArt.Surface(WorldArt.RockTex(), new Color(0.62f, 0.86f, 1f), new Color(0.03f, 0.13f, 0.2f), 0.2f, 0.85f));
        for (int i = -1; i <= 1; i++) { var c = at.AddComponent<CapsuleCollider>(); c.center = new Vector3(0f, i * 170f, 0f); c.radius = i == 0 ? 50f : 39f; c.height = i == 0 ? 400f : 300f; }
        Crumbs(at.transform, Rock(0f), new System.Random(77), 120, p =>
        {
            float a = p.y * 7.5f, r = 105f + 40f * p.x;
            return new Vector3(Mathf.Cos(a) * r, p.y * 380f + p.z * 14f, Mathf.Sin(a) * r);
        }, 0.8f, 4.5f);
    }

    // Small stuff, all one mesh: nothing you could hit hard enough to notice.
    static void Crumbs(Transform parent, Material mat, System.Random rng, int count, System.Func<Vector3, Vector3> where, float small, float big)
    {
        var bits = new CombineInstance[count];
        for (int i = 0; i < count; i++)
        {
            float size = Mathf.Lerp(small, big, Mathf.Pow((float)rng.NextDouble(), 3f));
            bits[i].mesh = WorldArt.Stone(i % 6);
            bits[i].transform = Matrix4x4.TRS(where(Point(rng)), Quaternion.Euler(Next(rng, 0f, 360f), Next(rng, 0f, 360f), 0f),
                                              new Vector3(size, size * Next(rng, 0.5f, 0.9f), size * Next(rng, 0.7f, 1.3f)));
        }
        var m = new Mesh { name = "Crumbs", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
        m.CombineMeshes(bits, true, true);
        Show(Child("Crumbs", parent, Vector3.zero, Quaternion.identity), m, mat);
    }

    // ── The Graveyard: a dreadnought, in three pieces ────────────────────────

    static readonly Vector3 Grave = new Vector3(-30f, -205f, 0f);

    struct Rib { public float z, w, h; public Rib(float z, float w, float h) { this.z = z; this.w = w; this.h = h; } }

    // Six corners round a hull section, from the port deck edge clockwise.
    static Vector3 Corner(Rib r, int i)
    {
        switch ((i % 6 + 6) % 6)
        {
            case 0: return new Vector3(-r.w * 0.55f, r.h, r.z);
            case 1: return new Vector3(r.w * 0.55f, r.h, r.z);
            case 2: return new Vector3(r.w, r.h * 0.1f, r.z);
            case 3: return new Vector3(r.w * 0.4f, -r.h, r.z);
            case 4: return new Vector3(-r.w * 0.4f, -r.h, r.z);
            default: return new Vector3(-r.w, r.h * 0.1f, r.z);
        }
    }

    class Hulk
    {
        public Carrier.Skin plate, dark, bone, burnt, ember;
        public GameObject at;
        public System.Random rng;

        public Hulk(Transform root, string name, Vector3 pos, Quaternion q, int seed)
        {
            rng = new System.Random(seed);
            at = Child(name, root, pos, q);
            var tex = WorldArt.PlateTex();
            plate = new Carrier.Skin("Plate", WorldArt.Surface(tex, new Color(0.36f, 0.35f, 0.36f), Color.black, 0.55f, 0.35f), 18f);
            dark  = new Carrier.Skin("Dark",  WorldArt.Surface(tex, new Color(0.13f, 0.13f, 0.15f), Color.black, 0.6f, 0.3f), 10f);
            bone  = new Carrier.Skin("Bone",  WorldArt.Surface(tex, new Color(0.5f, 0.46f, 0.42f), Color.black, 0.7f, 0.4f), 7f);
            burnt = new Carrier.Skin("Burnt", WorldArt.Surface(tex, new Color(0.3f, 0.19f, 0.14f), Color.black, 0.4f, 0.2f), 12f);
            ember = new Carrier.Skin("Ember", FX.Standard(Color.black, Amber * 0.9f, 0f, 0.4f), 4f);
        }

        public void Solid(Vector3 c, Vector3 size) { var b = at.AddComponent<BoxCollider>(); b.center = c; b.size = size; }

        public void Finish() { foreach (var s in new[] { plate, dark, bone, burnt, ember }) s.Finish(at.transform); }

        // Hull between frames. tornFore/tornAft: the end where she broke, all
        // ribs and hanging decks; an end that isn't torn is plated over.
        public void Hull(Rib[] f, bool tornAft, bool tornFore)
        {
            for (int k = 0; k + 1 < f.Length; k++)
            {
                Rib a = f[k], b = f[k + 1];
                Vector3 mid = new Vector3(0f, 0f, (a.z + b.z) * 0.5f);
                bool end = tornAft && k == 0 || tornFore && k == f.Length - 2;
                for (int i = 0; i < 6; i++)
                {
                    Vector3 p = Corner(a, i), q = Corner(a, i + 1), r = Corner(b, i + 1), s = Corner(b, i);
                    bone.Beam(p, s, 1.6f, 1.6f);                        // longerons run on across the holes
                    if (rng.NextDouble() < (end ? 0.6 : 0.1)) continue; // the plate is gone
                    Carrier.Skin c = rng.NextDouble() < (end ? 0.7 : 0.14) ? burnt : i == 3 ? dark : plate;
                    c.Quad(p, q, r, s, mid);
                    Vector3 away = (p + q + r + s) * 0.25f - mid;
                    dark.Quad(p - away * 0.03f, q - away * 0.03f, r - away * 0.03f, s - away * 0.03f, mid + away * 3f); // its inside
                    Plates(p, q, r, s, away.normalized, i == 1 || i == 4);
                }
                // Decks you can see into from the breaks.
                for (int d = -1; d <= 1; d++)
                {
                    float y = d * a.h * 0.42f, w = Mathf.Min(a.w, b.w) * (d < 0 ? 0.62f : 0.8f), len = (b.z - a.z) * (end ? Next(rng, 0.4f, 0.8f) : 1f);
                    dark.Box(new Vector3(0f, y, tornAft && k == 0 ? b.z - len * 0.5f : a.z + len * 0.5f), new Vector3(w * 1.7f, 0.8f, len));
                }
            }
            foreach (var r in f)
                for (int i = 0; i < 6; i++) bone.Beam(Corner(r, i), Corner(r, i + 1), 2.2f, 2.6f);
            if (tornFore) Tear(f[f.Length - 1], 1f); else Close(f[f.Length - 1]);
            if (tornAft) Tear(f[0], -1f); else Close(f[0]);
        }

        void Close(Rib r)
        {
            Vector3 mid = new Vector3(0f, 0f, r.z > 0f ? r.z - 50f : r.z + 50f);
            plate.Quad(Corner(r, 0), Corner(r, 1), Corner(r, 2), Corner(r, 5), mid);
            dark.Quad(Corner(r, 5), Corner(r, 2), Corner(r, 3), Corner(r, 4), mid);
        }

        // Bent longerons, cut pipes, sheets hanging by an edge, and her spine.
        void Tear(Rib r, float dir)
        {
            for (int i = 0; i < 18; i++)
            {
                Vector3 p = Vector3.Lerp(Corner(r, i / 3), Corner(r, i / 3 + 1), i % 3 / 3f);
                Vector3 one = p + new Vector3(p.x * Next(rng, -0.05f, 0.1f), p.y * Next(rng, -0.05f, 0.12f), dir * Next(rng, 5f, 13f));
                bone.Beam(p, one, 1.2f, 1.2f);
                bone.Beam(one, one + new Vector3(Next(rng, -5f, 5f), Next(rng, -5f, 5f), dir * Next(rng, 3f, 12f)), 0.9f, 0.9f);
                if (i % 4 == 0) burnt.Box(one, new Vector3(Next(rng, 5f, 10f), 0.6f, Next(rng, 6f, 12f)), Quaternion.Euler(Next(rng, -50f, 50f), Next(rng, -40f, 40f), Next(rng, 0f, 180f)));
            }
            for (int i = 0; i < 12; i++)
            {
                Vector3 p = new Vector3(Next(rng, -0.6f, 0.6f) * r.w, Next(rng, -0.7f, 0.8f) * r.h, r.z);
                (i % 2 == 0 ? bone : dark).Tube(p - Vector3.forward * dir * 24f, p + new Vector3(Next(rng, -3f, 3f), Next(rng, -4f, 1f), dir * Next(rng, 3f, 16f)), 0.8f, 0.7f, 6);
            }
        }

        void Plates(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 n, bool ports)
        {
            Vector3 face = Vector3.Cross(b - a, d - a).normalized;
            if (Vector3.Dot(face, n) < 0f) face = -face;
            Quaternion q = Quaternion.LookRotation((d - a + c - b).normalized, face);
            int cols = Mathf.Max(1, Mathf.RoundToInt((d - a).magnitude / 11f)), rows = Mathf.Max(1, Mathf.RoundToInt((b - a).magnitude / 9f));
            for (int i = 0; i < cols; i++)
                for (int j = 0; j < rows; j++)
                {
                    float u = (i + 0.5f) / cols, w = (j + 0.5f) / rows;
                    Vector3 at = Vector3.Lerp(Vector3.Lerp(a, d, u), Vector3.Lerp(b, c, u), w);
                    float l = (d - a).magnitude / cols, t = Vector3.Distance(Vector3.Lerp(a, d, u), Vector3.Lerp(b, c, u)) / rows;
                    double roll = rng.NextDouble();
                    if (roll < 0.36) (roll < 0.25 ? plate : burnt).Box(at, new Vector3(t * 0.86f, Next(rng, 0.6f, 1.5f), l * Next(rng, 0.6f, 0.92f)), q, 0.95f);
                    else if (roll < 0.46) { dark.Box(at, new Vector3(t * 0.7f, 0.8f, l * 0.6f), q); for (int k = -2; k <= 2; k++) bone.Box(at + q * new Vector3(0f, 0.5f, k * l * 0.11f), new Vector3(t * 0.6f, 0.4f, 0.5f), q); }
                    else if (roll < 0.54) bone.Tube(at + q * new Vector3(t * 0.2f, 0.7f, -l * 0.5f), at + q * new Vector3(t * 0.2f, 0.7f, l * 0.5f), 0.6f, 0.6f, 6);
                    else if (roll < 0.6) // where she was hit
                        for (int k = 0; k < 5; k++)
                            burnt.Box(at + q * new Vector3(Next(rng, -0.3f, 0.3f) * t, 0.3f, Next(rng, -0.3f, 0.3f) * l), new Vector3(3.4f, 1.2f, 2.4f), q * Quaternion.Euler(Next(rng, -35f, 35f), Next(rng, 0f, 180f), Next(rng, -35f, 35f)));
                    if (ports) for (int k = 0; k < 5; k++) dark.Box(at + q * new Vector3(t * 0.44f, 0.1f, (k - 2f) * l * 0.19f), new Vector3(0.7f, 0.5f, 1.1f), q);
                }
        }

        public void Turret(Vector3 p, float yaw, float pitch, bool lost)
        {
            dark.Tube(p, p + Vector3.up * 3f, 11f, 10f, 16);
            if (lost) { burnt.Tube(p + Vector3.up * 3f, p + Vector3.up * 3.2f, 8f, 8f, 16); return; }
            Quaternion q = Quaternion.Euler(0f, yaw, 0f);
            plate.Box(p + Vector3.up * 6.5f, new Vector3(17f, 7.5f, 20f), q, 0.78f);
            bone.Box(p + Vector3.up * 10.6f + q * new Vector3(0f, 0f, -3f), new Vector3(8f, 1.2f, 6f), q);
            for (int s = -1; s <= 1; s++)
            {
                Vector3 g = p + Vector3.up * 6.4f + q * new Vector3(s * 4.6f, 0f, 8f), dir = q * Quaternion.Euler(pitch + s * 3f, 0f, 0f) * Vector3.forward;
                dark.Tube(g, g + dir * 9f, 1.7f, 1.5f, 10);
                bone.Tube(g + dir * 9f, g + dir * (s == 1 && pitch > 0f ? 13f : 27f), 1f, 0.9f, 10);
            }
            Solid(p + Vector3.up * 6f, new Vector3(17f, 9f, 19f));
        }
    }

    static void Dreadnought(Transform root)
    {
        // Stern: engines, and most of her citadel.
        var h = new Hulk(root, "Stern", Grave + new Vector3(0f, -6f, -205f), Quaternion.Euler(-7f, 5f, 11f), 41);
        h.Hull(new[] { new Rib(-88f, 33f, 24f), new Rib(-60f, 41f, 30f), new Rib(-24f, 44f, 33f), new Rib(14f, 44f, 34f), new Rib(50f, 43f, 34f), new Rib(78f, 42f, 33f) }, false, true);
        for (int i = 0; i < 5; i++) // five bells, one torn off
        {
            Vector3 e = new Vector3(i == 4 ? 0f : (i % 2 * 2 - 1) * 17f, i == 4 ? 0f : (i / 2 * 2 - 1) * 10f, -88f);
            h.bone.Pipe(e, e + Vector3.back * 6f, 6f, 7f, 18);
            if (i == 1) { h.burnt.Tube(e, e + Vector3.back * 7f, 5f, 2f, 9); continue; }
            h.dark.Pipe(e + Vector3.back * 6f, e + Vector3.back * 24f, 6.4f, 10.5f, 20);
            h.burnt.Funnel(e + Vector3.back * 6f, e + Vector3.back * 24f, 5.6f, 10.1f, 20);
            for (int k = 0; k < 3; k++) h.bone.Pipe(e + Vector3.back * (9f + k * 5f), e + Vector3.back * (10.4f + k * 5f), 7.9f + k * 1.15f, 8.2f + k * 1.15f, 20);
        }
        // The citadel: a slab, a conning tower set off to port, a gutted funnel.
        Quaternion lean = Quaternion.Euler(0f, 0f, -3f);
        h.plate.Box(new Vector3(0f, 39f, -20f), new Vector3(36f, 12f, 72f), Quaternion.identity, 0.86f);
        h.dark.Box(new Vector3(0f, 41f, -20f), new Vector3(34.6f, 2f, 69f), Quaternion.identity);
        h.plate.Box(new Vector3(-6f, 57f, -2f), new Vector3(15f, 26f, 20f), lean, 0.8f);
        h.burnt.Box(new Vector3(-0.6f, 55f, -4f), new Vector3(6f, 15f, 9f), lean * Quaternion.Euler(12f, 20f, 8f));
        h.plate.Box(new Vector3(-5f, 73f, 2f), new Vector3(30f, 6f, 15f), lean, 1.08f);             // the bridge, wider than what holds it
        h.dark.Box(new Vector3(-5f, 73.6f, 2.6f), new Vector3(30.6f, 2.2f, 15.4f), lean, 1.08f);
        for (int k = -3; k <= 3; k++) h.bone.Box(new Vector3(-5f + k * 4.2f, 73.4f - k * 0.2f, 10.4f), new Vector3(0.6f, 3.4f, 0.8f), lean);
        h.dark.Tube(new Vector3(3f, 44f, -36f), new Vector3(5f, 64f, -43f), 8f, 6.6f, 14);
        h.burnt.Funnel(new Vector3(4.4f, 58f, -41f), new Vector3(5.05f, 64.4f, -43.2f), 5f, 6.2f, 14);
        for (int k = 0; k < 3; k++) h.bone.Pipe(new Vector3(3.4f + k * 0.5f, 48f + k * 5f, -37.4f - k * 1.75f), new Vector3(3.5f + k * 0.5f, 49f + k * 5f, -37.75f - k * 1.75f), 8.2f - k * 0.3f, 8.2f - k * 0.3f, 14);
        h.Solid(new Vector3(0f, 39f, -20f), new Vector3(34f, 12f, 70f));
        h.Solid(new Vector3(-6f, 61f, 0f), new Vector3(19f, 32f, 18f));
        h.Solid(new Vector3(4f, 54f, -40f), new Vector3(13f, 19f, 13f));
        h.bone.Tube(new Vector3(-6f, 76f, 0f), new Vector3(-3f, 99f, 0f), 1.2f, 0.6f, 7);
        h.bone.Tube(new Vector3(-3f, 99f, 0f), new Vector3(14f, 95f, 5f), 0.6f, 0.3f, 6);
        h.bone.Box(new Vector3(-4.4f, 89f, 0f), new Vector3(17f, 0.8f, 0.8f), Quaternion.Euler(0f, 0f, -9f));
        h.Turret(new Vector3(0f, 33f, 44f), 34f, 6f, false);
        h.Solid(new Vector3(0f, 0f, -4f), new Vector3(66f, 62f, 164f));
        var lamp = Child("DistressBeacon", h.at.transform, new Vector3(-3f, 102f, 0f), Quaternion.identity);
        var l = lamp.AddComponent<Light>();
        l.type = LightType.Point; l.color = new Color(1f, 0.3f, 0.25f); l.range = 160f;
        lamp.AddComponent<Carrier.BlinkLight>().phase = 0.3f;
        h.ember.Box(new Vector3(-3f, 100f, 0f), Vector3.one * 1.6f);
        h.Finish();

        // Amidships: open at both ends, with the warm core Mab wants read.
        h = new Hulk(root, "Amidships", Grave + new Vector3(4f, 0f, -14f), Quaternion.Euler(4f, -6f, -8f), 97);
        h.Hull(new[] { new Rib(-72f, 43f, 34f), new Rib(-42f, 44f, 35f), new Rib(-10f, 45f, 35f), new Rib(24f, 44f, 34f), new Rib(56f, 42f, 33f), new Rib(82f, 40f, 32f) }, true, true);
        h.dark.Tube(new Vector3(0f, 6f, -84f), new Vector3(0f, 6f, 92f), 5f, 5f, 12);
        for (int z = -78; z <= 86; z += 12) { h.bone.Pipe(new Vector3(0f, 6f, z), new Vector3(0f, 6f, z + 3f), 6.4f, 6.4f, 12); if (z % 24 == 6 || z < -60 || z > 60) h.ember.Pipe(new Vector3(0f, 6f, z + 5f), new Vector3(0f, 6f, z + 6.4f), 5.3f, 5.3f, 12); }
        h.Turret(new Vector3(0f, 35f, -30f), -18f, -14f, false);
        h.Turret(new Vector3(0f, 34f, 40f), 152f, 9f, true);
        for (int s = -1; s <= 1; s += 2) // broadsides, a deck of them
            for (int i = 0; i < 6; i++)
            {
                Vector3 g = new Vector3(s * 41f, 7f, -48f + i * 20f);
                h.dark.Box(g, new Vector3(9f, 8f, 11f), Quaternion.Euler(0f, 0f, s * -20f));
                if ((i * 5 + s) % 4 != 0) h.bone.Tube(g, g + new Vector3(s * Next(h.rng, 13f, 20f), Next(h.rng, -4f, 4f), Next(h.rng, -5f, 5f)), 1.3f, 1f, 9);
            }
        h.Solid(new Vector3(0f, 0f, 5f), new Vector3(68f, 64f, 146f));
        h.Finish();

        // Bow: a ram as long as a frigate, still pointing where she was going.
        h = new Hulk(root, "Bow", Grave + new Vector3(-20f, -16f, 195f), Quaternion.Euler(13f, -17f, 21f), 153);
        h.Hull(new[] { new Rib(-76f, 40f, 32f), new Rib(-46f, 37f, 31f), new Rib(-12f, 31f, 29f), new Rib(26f, 22f, 25f), new Rib(64f, 12f, 19f), new Rib(98f, 4f, 11f) }, true, false);
        h.plate.Box(new Vector3(0f, -12f, 76f), new Vector3(7f, 16f, 74f), Quaternion.Euler(-9f, 0f, 0f), 0.6f);
        h.bone.Beam(new Vector3(0f, -17f, 44f), new Vector3(0f, -12f, 122f), 4f, 5f);
        h.Turret(new Vector3(0f, 31f, -38f), 9f, -4f, false);
        for (int s = -1; s <= 1; s += 2)
        {
            h.dark.Tube(new Vector3(s * 24f, 4f, 24f), new Vector3(s * 15f, 4f, 60f), 5f, 4f, 12); // torpedo tubes
            h.burnt.Funnel(new Vector3(s * 16f, 4f, 56f), new Vector3(s * 14.9f, 4f, 60.4f), 2.4f, 3.4f, 12);
        }
        h.Solid(new Vector3(0f, 0f, -34f), new Vector3(58f, 58f, 84f));
        h.Solid(new Vector3(0f, 0f, 34f), new Vector3(34f, 46f, 60f));
        h.Solid(new Vector3(0f, -4f, 84f), new Vector3(12f, 30f, 60f));
        h.Finish();

        // Everything that came off her.
        h = new Hulk(root, "Flotsam", Grave, Quaternion.identity, 7);
        for (int i = 0; i < 170; i++)
        {
            Vector3 p = Point(h.rng);
            p = new Vector3(p.x * 150f, p.y * 90f, (i % 2 == 0 ? -110f : 90f) + p.z * (i % 5 == 0 ? 300f : 60f));
            Quaternion q = Quaternion.Euler(Next(h.rng, 0f, 360f), Next(h.rng, 0f, 360f), Next(h.rng, 0f, 360f));
            float size = Mathf.Lerp(1.2f, 9f, Mathf.Pow((float)h.rng.NextDouble(), 2.5f));
            if (i % 4 == 0) h.bone.Beam(p, p + q * Vector3.forward * size * 3f, 0.8f, 0.8f);
            else if (i % 4 == 1) h.dark.Tube(p, p + q * Vector3.forward * size * 1.6f, size * 0.24f, size * 0.24f, 8);
            else (i % 4 == 2 ? h.burnt : h.plate).Box(p, new Vector3(size, 0.5f, size * Next(h.rng, 0.6f, 1.6f)), q);
        }
        h.Finish();
    }

    // ── The sky ──────────────────────────────────────────────────────────────

    // The Reach seen edge-on: a tilted river of stars with dark lanes, a bright
    // heart, and three clouds of its own. Baked once; the dome is one draw,
    // outside every planet and carried with the camera by StarfieldRoot.
    public static void Sky(Transform parent)
    {
        var dome = Child("River", parent, Vector3.zero, River);
        dome.transform.localScale = Vector3.one * 45000f;
        Show(dome, MeshFactory.CreateSphereMesh(), WorldArt.Glow(SkyTex(), Color.white, 3000));
        dome.GetComponent<MeshRenderer>().sortingOrder = -22; // behind the stars, which are behind the weather

        // The river's own stars: too many for particles, so three still meshes.
        var rng = new System.Random(1977);
        Color[] tint = { new Color(0.7f, 0.82f, 1f), new Color(1f, 0.97f, 0.9f), new Color(1f, 0.76f, 0.52f) };
        for (int c = 0; c < 3; c++)
        {
            const int n = 900;
            var v = new Vector3[n * 4]; var uv = new Vector2[n * 4]; var t = new int[n * 6];
            for (int i = 0; i < n; i++)
            {
                float lon = Next(rng, 0f, Mathf.PI * 2f), lat = (Next(rng, -1f, 1f) + Next(rng, -1f, 1f) + Next(rng, -1f, 1f)) * 0.13f;
                Vector3 d = new Vector3(Mathf.Cos(lon) * Mathf.Cos(lat), Mathf.Sin(lat), Mathf.Sin(lon) * Mathf.Cos(lat));
                Vector3 x = Vector3.Cross(d, Vector3.up).normalized, y = Vector3.Cross(x, d);
                float s = Mathf.Lerp(75f, 260f, Mathf.Pow((float)rng.NextDouble(), 5f));
                for (int k = 0; k < 4; k++)
                {
                    float a = k == 0 || k == 3 ? -1f : 1f, b = k < 2 ? -1f : 1f;
                    v[i * 4 + k] = d * 42000f + (x * a + y * b) * s;
                    uv[i * 4 + k] = new Vector2(a * 0.5f + 0.5f, b * 0.5f + 0.5f);
                }
                int q = i * 4, o = i * 6;
                t[o] = q; t[o + 1] = q + 1; t[o + 2] = q + 2; t[o + 3] = q; t[o + 4] = q + 2; t[o + 5] = q + 3;
            }
            var m = new Mesh { name = "RiverStars" };
            m.vertices = v; m.uv = uv; m.triangles = t; m.RecalculateBounds();
            var g = Child("RiverStars", parent, Vector3.zero, River);
            Show(g, m, WorldArt.Glow(FX.Sprite(FX.SprStar), tint[c], 3000));
            g.GetComponent<MeshRenderer>().sortingOrder = -21;
        }
    }

    static readonly Quaternion River = Quaternion.Euler(28f, 40f, 34f);

    static Texture2D skyTex, coronaTex;
    static Texture2D SkyTex()
    {
        if (skyTex != null) return skyTex;
        const int W = 512, H = 256;
        var px = new Color32[W * H];
        for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
            {
                float u = (x + 0.5f) / W, v = (y + 0.5f) / H, lat = v - 0.5f;
                Color c = Color.black;
                float heart = Mathf.Exp(-Around(u, 0.3f) * Around(u, 0.3f) / 0.012f);
                float wide = 0.055f + 0.05f * heart, wave = lat + 0.02f * Mathf.Sin(u * Mathf.PI * 4f);
                float band = Mathf.Exp(-wave * wave / (wide * wide));
                if (band > 0.004f)
                {
                    float soft = WorldArt.Fbm(u, v, 6, 211, 4), lane = 1f - Mathf.Abs(WorldArt.Fbm(u, v, 5, 223, 4) * 2f - 1f);
                    float dust = Mathf.Clamp01((lane - 0.8f) * 6f) * Mathf.Exp(-wave * wave / 0.0016f);
                    float glow = band * (0.25f + 1.1f * soft * soft) * (0.55f + 0.9f * heart) * (1f - 0.8f * dust);
                    c += Color.Lerp(new Color(0.34f, 0.42f, 0.72f), new Color(0.95f, 0.74f, 0.5f), heart * 0.8f + soft * 0.2f) * glow * 0.46f;
                }
                c += Cloud(u, v, 0.62f, 0.6f, 0.1f, 0.075f, 307, new Color(0.75f, 0.2f, 0.4f), new Color(0.3f, 0.3f, 0.95f));
                c += Cloud(u, v, 0.86f, 0.4f, 0.075f, 0.09f, 331, new Color(0.1f, 0.6f, 0.62f), new Color(0.2f, 0.32f, 0.9f));
                c += Cloud(u, v, 0.1f, 0.63f, 0.09f, 0.06f, 353, new Color(0.9f, 0.45f, 0.18f), new Color(0.6f, 0.16f, 0.3f));
                // Full-strength colour with the light in alpha keeps 8 bits smooth down in the dark.
                float peak = Mathf.Max(c.r, Mathf.Max(c.g, c.b));
                if (peak > 0f) c /= peak;
                c.a = Mathf.Clamp01(peak); // nothing there must mean no light, not black at full strength
                px[y * W + x] = c;
            }
        skyTex = new Texture2D(W, H, TextureFormat.RGBA32, false) { name = "sky", wrapModeU = TextureWrapMode.Repeat, wrapModeV = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
        skyTex.SetPixels32(px);
        skyTex.Apply(false, true);
        return skyTex;
    }

    static float Around(float u, float at) { float d = Mathf.Abs(u - at); return d > 0.5f ? 1f - d : d; }

    static Color Cloud(float u, float v, float cu, float cv, float ru, float rv, int seed, Color inner, Color outer)
    {
        float x = Around(u, cu) / ru, y = (v - cv) / rv, d = x * x + y * y;
        if (d > 5f) return Color.clear;
        float n = WorldArt.Fbm(u, v, 9, seed, 5), wisp = 1f - Mathf.Abs(WorldArt.Fbm(u, v, 12, seed + 5, 4) * 2f - 1f);
        float a = Mathf.Exp(-d * (0.9f + 1.4f * (1f - n))) * Mathf.Clamp01(n * 2.2f - 0.55f) * (0.35f + 0.9f * wisp * wisp);
        return Color.Lerp(inner, outer, Mathf.Clamp01(d * 0.7f)) * a * 0.42f;
    }

    // The star's own glare: a corona with uneven rays, always face-on because
    // the star is carried with the camera.
    public static void Corona(Transform star, Vector3 sunDir)
    {
        if (coronaTex == null)
        {
            const int S = 256;
            var px = new Color32[S * S];
            for (int y = 0; y < S; y++)
                for (int x = 0; x < S; x++)
                {
                    float nx = (x + 0.5f) / S * 2f - 1f, ny = (y + 0.5f) / S * 2f - 1f, r = Mathf.Sqrt(nx * nx + ny * ny);
                    float a = Mathf.Atan2(ny, nx) / (Mathf.PI * 2f) + 0.5f;
                    float ray = WorldArt.Fbm(a, 0.5f, 14, 401, 3), edge = Mathf.Clamp01(1f - r);
                    float g = 0.95f * Mathf.Exp(-r * r * 60f) + 0.42f * Mathf.Exp(-r * 7f) + 0.5f * Mathf.Pow(ray, 3f) * Mathf.Exp(-r * 4.5f);
                    px[y * S + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(g * Mathf.Min(1f, edge * 3f)));
                }
            coronaTex = new Texture2D(S, S, TextureFormat.RGBA32, true) { name = "corona", wrapMode = TextureWrapMode.Clamp };
            coronaTex.SetPixels32(px);
            coronaTex.Apply(true, true);
        }
        var g2 = Child("Corona", star, Vector3.zero, Quaternion.LookRotation(sunDir));
        g2.transform.localScale = Vector3.one * 15f;
        Show(g2, WorldArt.Quad(), WorldArt.Glow(coronaTex, new Color(1f, 0.86f, 0.62f), 3000));
        g2.GetComponent<MeshRenderer>().sortingOrder = -19;
    }
}
