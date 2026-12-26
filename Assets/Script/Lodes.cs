using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// Outcrops worth turning aside for: a copper seam, a stand of blue ice, a
// clump of singing crystal. Two kinds a world (Loot.Lodes), laid out from the
// world's name alone, so friends find the same ones. Shoot one, or walk up and
// take it by hand: it comes away a piece at a time and grows back in a while.
//
// A lode is a record; the few you are near borrow an object from a small pool.
// Every stage of every shape is one little mesh, shared by all that look alike.
public class Lodes : MonoBehaviour
{
    public class Lode
    {
        public Vector2 home;           // canonical, metres from the world's centre
        public float ground, yaw, size, twinkle;
        public Loot.Lode form;
        public int shape;
        public State state;
        public GameObject go;
        public bool Bare => state.left <= 0;
        public float Reach => 3.3f * size;
    }

    // Outlives the world: leave and come back, and what you took is still gone.
    public class State { public int left = Loot.Pieces; public float hurt, backAt; public bool seen; }
    static readonly Dictionary<string, State[]> states = new Dictionary<string, State[]>();

    const float ShowWithin = 1700f, HideBeyond = 1900f, SeenWithin = 420f;
    const int Shapes = 3;

    public readonly List<Lode> All = new List<Lode>();
    public int Seen { get; private set; }
    public List<Lode> Shown => shown;
    // Dark things still have to show on a dark radar.
    public static Color Tint(Lode l) => tints[(int)l.form];
    static readonly Color[] tints = Tints();
    static Color[] Tints()
    {
        var all = new Color[Loot.Lodes.Length];
        for (int i = 0; i < all.Length; i++) all[i] = Color.Lerp(Mats.Raws[Loot.Lodes[i].raw].color, Color.white, 0.4f);
        return all;
    }
    public Lode Close { get; private set; }     // the nearest that has anything left, for the label and the radar
    public float CloseBy { get; private set; }

    SurfaceWorld world;
    readonly List<Lode> shown = new List<Lode>();
    readonly Stack<GameObject> pool = new Stack<GameObject>();
    float lookT;

    // ── Where they are ───────────────────────────────────────────────────────

    // A few at a time: the world is being built while the ship dives.
    public static IEnumerable Lay(SurfaceWorld world, WeatherKind kind, Vector2 capital, System.Random rng)
    {
        var go = new GameObject("Lodes");
        go.transform.SetParent(world.transform, false);
        var l = go.AddComponent<Lodes>();
        l.world = world;
        world.Lodes = l;
        float area = world.Loop * world.Loop / 1000000f;
        int want = Mathf.Clamp(Mathf.RoundToInt(area / 7f), 48, 130);
        int made = 0;
        for (int tries = 0; made < want && tries < 9000; tries++)
        {
            if (tries % 24 == 23) yield return null;
            // Two you can't miss, a third within a few minutes of town, the rest anywhere.
            float far = made < 2 ? 1800f : made % 3 == 0 ? 5200f : 0f;
            Vector2 at = far > 0f ? capital + new Vector2((float)rng.NextDouble() - 0.5f, (float)rng.NextDouble() - 0.5f) * far * 2f
                                  : new Vector2((float)rng.NextDouble() - 0.5f, (float)rng.NextDouble() - 0.5f) * world.Loop;
            var form = Loot.LodeOn(kind, made % 5 == 1 || made % 5 == 3);
            at = world.Flat(at);
            bool easy = tries > 6000;
            if (!Suits(world, form, at, easy) || !world.Vacant(at, 14f)) continue;
            bool crowded = false;
            foreach (var o in l.All) if (world.Flat(o.home - at).sqrMagnitude < 420f * 420f) { crowded = true; break; }
            if (crowded) continue;
            l.All.Add(new Lode
            {
                home = at, ground = world.Land(at), form = form, shape = rng.Next(Shapes), yaw = (float)rng.NextDouble() * 360f,
                size = 0.9f + 0.45f * (float)rng.NextDouble(), twinkle = (float)rng.NextDouble() * 7f,
            });
            made++;
        }
        State[] kept;
        if (!states.TryGetValue(world.name, out kept) || kept.Length != l.All.Count)
        {
            states[world.name] = kept = new State[l.All.Count];
            for (int i = 0; i < kept.Length; i++) kept[i] = new State();
        }
        for (int i = 0; i < kept.Length; i++) { l.All[i].state = kept[i]; if (kept[i].seen) l.Seen++; }
        for (int f = 0; f < 2; f++)
            for (int s = 0; s < Shapes; s++) { MeshOf(Loot.LodeOn(kind, f == 1), s, Loot.Pieces); yield return null; }
    }

    // Level enough to stand on, dry, and where such a thing would be.
    static bool Suits(SurfaceWorld w, Loot.Lode form, Vector2 at, bool easy)
    {
        float y = w.Land(at);
        if (w.Wet ? y < 1.4f : y < 0f) return false;
        float lo = y, hi = y;
        for (int i = 0; i < 4; i++)
        {
            float h = w.Land(at + new Vector2(i == 0 ? 7f : i == 1 ? -7f : 0f, i == 2 ? 7f : i == 3 ? -7f : 0f));
            lo = Mathf.Min(lo, h); hi = Mathf.Max(hi, h);
        }
        if (hi - lo > (easy ? 6f : 4f)) return false;
        if (easy) return true;
        var grows = w.BiomeAt(w.Center + new Vector3(at.x, 0f, at.y)).growth;
        switch (form)
        {
            case Loot.Lode.Obsidian: // on the shore, with the melt in sight
                if (y > Loot.ShoreHeight) return false;
                for (int i = 0; i < 8; i++)
                    if (w.Land(at + new Vector2(Mathf.Cos(i * 0.785f), Mathf.Sin(i * 0.785f)) * 60f) <= 0f) return true;
                return false;
            case Loot.Lode.Dyeflower: return y < 60f && grows != Growth.Forest;
            case Loot.Lode.Glowcaps: return grows == Growth.Glowcaps || grows == Growth.Lamps || grows == Growth.Chimes && y < 14f;
            case Loot.Lode.SlagHeap: return grows != Growth.Salt;
            case Loot.Lode.Copper: return y > 8f && grows != Growth.Forest;
            default: return grows != Growth.Pines;
        }
    }

    public Lode At(Vector3 p, float margin)
    {
        foreach (var l in shown)
        {
            Vector3 d = p - Place(l);
            if (d.y < -4f || d.y > 9f * l.size) continue;
            d.y = 0f;
            if (d.sqrMagnitude < (l.Reach + margin) * (l.Reach + margin)) return l;
        }
        return null;
    }

    public Vector3 Place(Lode l) => l.go != null ? l.go.transform.position : world.Center + new Vector3(l.home.x, l.ground, l.home.y);

    // Guns stand metres apart and an outcrop is narrow: with nothing to fight,
    // auto-aim brings the bolts together on the one under the nose.
    public static Vector3 Aim(Ship me, Vector3 muzzle, float speed, Vector3 nose)
    {
        var gm = GameManager.Instance;
        var w = gm != null ? gm.Surface : null;
        if (w == null || w.Lodes == null || me.faction != Faction.Player || me.Remote || !GameSettings.AutoAim) return nose;
        var l = w.Lodes.Close;
        if (l == null || l.go == null || l.Bare || w.Lodes.CloseBy > 260f) return nose;
        Vector3 mid = w.Lodes.Place(l) + Vector3.up * 1.8f * l.size;
        if (Vector3.Angle(nose, mid - me.transform.position) > 5f) return nose;
        float t;
        Vector3 drift = -Targeting.Moving(me);
        return Targeting.Lead(mid - muzzle, drift, speed, out t) ? (mid - muzzle + drift * t).normalized : nose;
    }

    // ── Taking from it ───────────────────────────────────────────────────────

    // A shot landed here. True if it was one of ours to deal with.
    public bool Struck(Vector3 at, float worth)
    {
        var l = At(at, 1.2f);
        if (l == null) return false;
        if (l.Bare) return true;
        l.state.hurt += worth;
        Blaze.Smoke(at, 2, 1.6f, 4f, 0.7f, 0.8f);
        while (l.state.hurt >= Loot.Toughness && !l.Bare) { l.state.hurt -= Loot.Toughness; Break(l, at); }
        return true;
    }

    public void Break(Lode l, Vector3 at)
    {
        var s = l.state;
        s.left--;
        if (s.left <= 0) { s.hurt = 0f; s.backAt = Time.time + Loot.Regrow; }
        Vector3 up = Place(l) + Vector3.up * 2.4f * l.size;
        var kind = Loot.Lodes[(int)l.form];
        if (Application.isPlaying)
        {
            if (GameManager.Instance.Foot == null) // ship-sized chips: too big to stand among
                for (int i = 0; i < 4; i++) FX.Debris(up + Random.insideUnitSphere * 2f, Random.rotation, Gather.Skin(kind.raw), Random.insideUnitSphere * 6f + Vector3.up * 4f);
            FX.Impact(at, Color.Lerp(Mats.Raws[kind.raw].color, Color.white, 0.4f));
            SFX.Play(SFX.Id.Rock, up, 0.8f, 1.3f);
        }
        if (l.go != null) l.go.GetComponent<MeshFilter>().sharedMesh = MeshOf(l.form, l.shape, s.left);
        Gather.Take(kind.piece, up);
    }

    // ── Up and down ──────────────────────────────────────────────────────────

    void LateUpdate()
    {
        var gm = GameManager.Instance;
        if (gm == null || gm.Focus == null || gm.Surface != world) return;
        Tick(gm.Focus.position, Time.deltaTime);
    }

    public void Tick(Vector3 me, float dt)
    {
        lookT -= dt;
        if (lookT <= 0f)
        {
            lookT = 0.25f;
            Look(me);
        }
        // Always at the copy nearest whoever the player is, like a town.
        for (int i = 0; i < shown.Count; i++)
        {
            var l = shown[i];
            Vector3 at = world.Nearest(world.Center + new Vector3(l.home.x, l.ground, l.home.y), me);
            if (l.go.transform.position != at) l.go.transform.position = at;
        }
        Glint();
    }

    void Look(Vector3 me)
    {
        var here = new Vector2(me.x - world.Center.x, me.z - world.Center.z);
        Close = null;
        CloseBy = float.MaxValue;
        foreach (var l in All)
        {
            float d = world.Flat(l.home - here).magnitude;
            if (l.Bare && Time.time > l.state.backAt && d > 90f) // never in front of anyone
            {
                l.state.left = Loot.Pieces;
                if (l.go != null) l.go.GetComponent<MeshFilter>().sharedMesh = MeshOf(l.form, l.shape, l.state.left);
            }
            if (l.go == null && d < ShowWithin) Show(l);
            else if (l.go != null && d > HideBeyond) Hide(l);
            if (d < SeenWithin && !l.state.seen) { l.state.seen = true; Seen++; }
            if (!l.Bare && d < CloseBy) { CloseBy = d; Close = l; }
        }
    }

    void Show(Lode l)
    {
        GameObject go = pool.Count > 0 ? pool.Pop() : null;
        if (go == null)
        {
            go = new GameObject("Lode");
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>();
            go.AddComponent<MeshRenderer>().sharedMaterial = SurfaceWorld.Outcrop;
            go.AddComponent<CapsuleCollider>();
        }
        go.SetActive(true);
        var m = MeshOf(l.form, l.shape, l.state.left);
        go.GetComponent<MeshFilter>().sharedMesh = m;
        go.transform.localRotation = Quaternion.Euler(0f, l.yaw, 0f);
        go.transform.localScale = Vector3.one * l.size;
        var c = go.GetComponent<CapsuleCollider>();
        c.radius = 2.5f;
        c.height = 7f;
        c.center = Vector3.up * 1.4f;
        l.go = go;
        shown.Add(l);
    }

    void Hide(Lode l)
    {
        l.go.SetActive(false);
        pool.Push(l.go);
        l.go = null;
        shown.Remove(l);
    }

    // ── The glint that catches your eye ──────────────────────────────────────
    // One soft star at a time over each, now and then, never smaller than a spark
    // on the glass. The Quiet has none.

    readonly List<Transform> stars = new List<Transform>();
    static readonly Dictionary<int, Material> starMats = new Dictionary<int, Material>();

    void Glint()
    {
        var cam = Camera.main;
        if (cam == null || world.Kind == WeatherKind.Quiet) return;
        int used = 0;
        for (int i = 0; i < shown.Count; i++)
        {
            var l = shown[i];
            if (l.Bare) continue;
            float beat = Mathf.Repeat(Time.time * 0.55f + l.twinkle, 1f);
            if (beat > 0.3f) continue;
            float k = Mathf.Sin(beat / 0.3f * Mathf.PI);
            Vector3 at = l.go.transform.position + new Vector3(Mathf.Sin(l.twinkle * 9f), 3.4f, Mathf.Cos(l.twinkle * 9f)) * l.size, to = at - cam.transform.position;
            float far = to.magnitude;
            if (far < 6f) continue;
            var t = Star(used++);
            t.GetComponent<MeshRenderer>().sharedMaterial = StarMat(l.form);
            t.position = at - to / far * 2.5f + SurfaceWorld.Dip(to);
            t.rotation = cam.transform.rotation * Quaternion.Euler(0f, 0f, 45f * beat);
            t.localScale = Vector3.one * Mathf.Max(1.5f, far * 0.022f) * k;
        }
        for (int i = used; i < stars.Count; i++) if (stars[i].gameObject.activeSelf) stars[i].gameObject.SetActive(false);
    }

    Transform Star(int i)
    {
        if (i == stars.Count)
        {
            var go = new GameObject("Glint");
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = StarMesh();
            go.AddComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            stars.Add(go.transform);
        }
        if (!stars[i].gameObject.activeSelf) stars[i].gameObject.SetActive(true);
        return stars[i];
    }

    static Material StarMat(Loot.Lode form)
    {
        Material m;
        if (starMats.TryGetValue((int)form, out m) && m != null) return m;
        Color c = Color.Lerp(Mats.Raws[Loot.Lodes[(int)form].raw].color, Color.white, 0.65f);
        c.a = 1f;
        return starMats[(int)form] = new Material(Shader.Find("StarshipCraft/Glow")) { color = c };
    }

    // Four thin points, facing the eye.
    static Mesh star;
    static Mesh StarMesh()
    {
        if (star != null) return star;
        const float W = 0.055f;
        star = new Mesh { name = "Glint" };
        star.vertices = new[] { new Vector3(-0.5f, 0f), new Vector3(0f, W), new Vector3(0.5f, 0f), new Vector3(0f, -W), new Vector3(0f, 0.5f), new Vector3(W, 0f), new Vector3(0f, -0.5f), new Vector3(-W, 0f) };
        star.uv = new Vector2[8];
        star.triangles = new[] { 0, 1, 2, 0, 2, 3, 4, 5, 6, 4, 6, 7 };
        star.RecalculateBounds();
        return star;
    }

    // ── What they look like ──────────────────────────────────────────────────

    static readonly Dictionary<int, Mesh> meshes = new Dictionary<int, Mesh>();

    // Shape `shape` of `form` with `left` of its pieces still on it.
    public static Mesh MeshOf(Loot.Lode form, int shape, int left)
    {
        int key = ((int)form * Shapes + shape) * (Loot.Pieces + 1) + left;
        Mesh m;
        if (meshes.TryGetValue(key, out m) && m != null) return m;
        var k = new KitMesh(5f);
        Foot(k, form, new System.Random((int)form * 977 + shape * 31));
        for (int i = 0; i < left; i++) Piece(k, form, i, new System.Random((int)form * 977 + shape * 31 + i * 7 + 5));
        return meshes[key] = k.Build("Lode");
    }

    static Color C(float r, float g, float b) => new Color(r, g, b, 1f);
    static float R(System.Random rng, float a, float b) => a + (b - a) * (float)rng.NextDouble();

    // What is left when everything worth having is gone.
    static void Foot(KitMesh k, Loot.Lode form, System.Random rng)
    {
        Color rock;
        switch (form)
        {
            case Loot.Lode.Copper:     rock = C(0.3f, 0.32f, 0.28f); break;
            case Loot.Lode.Dyeflower:  rock = C(0.2f, 0.26f, 0.13f); break;
            case Loot.Lode.BlueIce:    rock = C(0.5f, 0.68f, 0.8f); break;
            case Loot.Lode.Quartz:     rock = C(0.4f, 0.44f, 0.5f); break;
            case Loot.Lode.DesertRose: rock = C(0.6f, 0.42f, 0.26f); break;
            case Loot.Lode.SlagHeap:   rock = C(0.17f, 0.14f, 0.13f); break;
            case Loot.Lode.Obsidian:   rock = C(0.13f, 0.1f, 0.1f); break;
            case Loot.Lode.Basalt:     rock = C(0.17f, 0.16f, 0.17f); break;
            case Loot.Lode.Crystal:    rock = C(0.18f, 0.28f, 0.32f); break;
            case Loot.Lode.Glowcaps:   rock = C(0.2f, 0.16f, 0.26f); break;
            case Loot.Lode.Bone:       rock = C(0.3f, 0.3f, 0.31f); break;
            default:                   rock = C(0.11f, 0.11f, 0.13f); break;
        }
        if (form == Loot.Lode.Basalt) // broken steps
        {
            for (int i = 0; i < 13; i++)
            {
                Vector3 p = Hex(i);
                k.Cyl(p - Vector3.up * 2f, 0.86f, 0.86f, 2f + R(rng, 0.2f, 1.3f), 6, Shade(rock, rng), 30f);
            }
            return;
        }
        if (form == Loot.Lode.Bone) // the spine, half under
        {
            for (int i = 0; i < 8; i++)
            {
                Vector3 p = new Vector3(Mathf.Sin(i * 0.4f) * 0.5f, 0.35f - 0.02f * i * i * 0.4f, -3.6f + i * 1.05f);
                k.Blob(p, new Vector3(0.42f, 0.4f, 0.4f), Quaternion.identity, Shade(BoneCol, rng), 7, 4);
                k.Slab(p + Vector3.up * 0.55f, Quaternion.Euler(18f, 0f, 0f), new Vector3(0.14f, 0.7f, 0.3f), Shade(BoneCol, rng), 0.5f);
            }
            for (int i = 0; i < 3; i++) k.Rock(Round(i * 120f + 40f, 2.6f) - Vector3.up * 0.5f, R(rng, 0.7f, 1.2f), rng, Shade(rock, rng));
            return;
        }
        bool low = form == Loot.Lode.Dyeflower || form == Loot.Lode.Glowcaps || form == Loot.Lode.DesertRose || form == Loot.Lode.QuietStone;
        k.Rock(Vector3.down * 1.2f, low ? 3.2f : 3f, rng, Shade(rock, rng));
        for (int i = 0; i < 5; i++)
            k.Rock(Round(i * 72f + R(rng, -20f, 20f), R(rng, 1.9f, 3.1f)) - Vector3.up * 0.9f, R(rng, 1.1f, 2f) * (low ? 0.7f : 1f), rng, Shade(rock, rng));
        if (form == Loot.Lode.Obsidian) // still hot underneath
            for (int i = 0; i < 6; i++)
            {
                Vector3 a = Round(i * 60f + 20f, 1.2f) + Vector3.up * 0.35f, b = Round(i * 60f + R(rng, 0f, 40f), 3.6f) - Vector3.up * 0.25f;
                k.Tube(a, b, 0.16f, 0.05f, KitMesh.Glow(C(1f, 0.34f, 0.06f), 0.9f), 4);
            }
        if (form == Loot.Lode.Dyeflower || form == Loot.Lode.Glowcaps)
            for (int i = 0; i < 12; i++) // leaves about the foot
            {
                Vector3 p = Round(i * 30f + R(rng, -9f, 9f), R(rng, 1.4f, 3f));
                k.Slab(p + Vector3.up * 0.5f, Quaternion.Euler(0f, i * 30f, 0f) * Quaternion.Euler(R(rng, 30f, 62f), 0f, 0f), new Vector3(0.42f, 1.6f, 0.05f),
                       form == Loot.Lode.Glowcaps ? C(0.2f, 0.2f, 0.34f) : Shade(C(0.18f, 0.36f, 0.12f), rng), 0.2f);
            }
        if (form == Loot.Lode.SlagHeap)
            for (int i = 0; i < 7; i++)
                k.Slab(Round(i * 51f, R(rng, 1.6f, 3f)) + Vector3.up * 0.4f, Quaternion.Euler(R(rng, -40f, 40f), R(rng, 0f, 360f), R(rng, -40f, 40f)), new Vector3(1.6f, 0.12f, 1f), Shade(Rust, rng), 0.8f);
    }

    static readonly Color BoneCol = C(0.74f, 0.7f, 0.58f), Rust = C(0.42f, 0.23f, 0.12f);

    static Color Shade(Color c, System.Random rng) { float k = R(rng, 0.82f, 1.16f); return new Color(c.r * k, c.g * k, c.b * k, c.a); }
    static Vector3 Round(float deg, float r) => KitMesh.Turn(deg, Vector3.forward * r);

    // Middles of a honeycomb, from the centre outwards.
    static Vector3 Hex(int i)
    {
        if (i == 0) return Vector3.zero;
        if (i < 7) return Round(i * 60f, 1.52f);
        return Round((i - 7) * 60f + 30f, 2.64f);
    }

    static void Prism(KitMesh k, Vector3 at, Vector3 way, float len, float r, Color col, int sides = 6)
        => k.Loft(at, Quaternion.FromToRotation(Vector3.up, way.normalized), new[] { Vector3.zero, Vector3.up * len * 0.8f, Vector3.up * len },
                  new[] { Vector2.one * r * 0.82f, Vector2.one * r, Vector2.one * 0.03f }, sides, col);

    // The first stands tallest in the middle and goes last.
    static void Piece(KitMesh k, Loot.Lode form, int i, System.Random rng)
    {
        bool mid = i == 0;
        float deg = i * 90f + R(rng, -18f, 18f), tall = mid ? 1.35f : R(rng, 0.7f, 1.05f);
        Vector3 at = mid ? Vector3.zero : Round(deg, R(rng, 1.3f, 1.9f));
        Vector3 way = Vector3.up + (mid ? Round(deg, 0.12f) : Round(deg, R(rng, 0.3f, 0.6f)));
        switch (form)
        {
            case Loot.Lode.Copper: // bright metal bulging out of green-stained rock
            {
                Vector3 p = at + Vector3.up * (mid ? 1.7f : 0.7f);
                k.Rock(p, 1.45f * tall, rng, Shade(C(0.26f, 0.5f, 0.4f), rng));
                for (int j = 0; j < 4; j++)
                {
                    Vector3 o = Round(deg + j * 85f - 120f, 0.9f * tall) + Vector3.up * R(rng, 0.35f, 1.1f) * tall;
                    Prism(k, p + o * 0.55f, o + Vector3.up * 0.5f, R(rng, 1.1f, 1.9f) * tall, 0.42f * tall, KitMesh.Glow(C(1f, 0.5f, 0.24f), j == 0 ? 0.2f : 0.1f), 5);
                }
                break;
            }
            case Loot.Lode.Dyeflower:
            {
                float h = 3.6f * tall;
                Vector3 top = at + way.normalized * h;
                k.Tube(at - Vector3.up * 0.5f, top, 0.16f, 0.1f, C(0.2f, 0.36f, 0.13f), 5);
                Color petal = Color.Lerp(C(0.86f, 0.16f, 0.46f), C(0.62f, 0.2f, 0.72f), (float)rng.NextDouble());
                var face = Quaternion.FromToRotation(Vector3.up, (way + Round(deg, 0.5f)).normalized);
                for (int j = 0; j < 7; j++)
                {
                    var q = face * Quaternion.Euler(0f, j * 51.4f, 0f) * Quaternion.Euler(62f, 0f, 0f);
                    k.Slab(top + q * Vector3.up * 0.85f, q, new Vector3(0.72f, 1.5f, 0.07f), KitMesh.Glow(petal * R(rng, 0.88f, 1.1f), 0.12f), 0.55f);
                }
                k.Blob(top + face * Vector3.up * 0.16f, Vector3.one * 0.36f, Quaternion.identity, KitMesh.Glow(C(1f, 0.8f, 0.25f), 0.35f), 7, 4);
                break;
            }
            case Loot.Lode.BlueIce:
                Prism(k, at - Vector3.up * 0.8f, way, 6.6f * tall, 0.95f * tall, KitMesh.Glow(Color.Lerp(C(0.16f, 0.5f, 0.85f), C(0.5f, 0.82f, 0.98f), (float)rng.NextDouble()), 0.22f), 5);
                Prism(k, at + Round(deg + 70f, 0.7f) - Vector3.up * 0.6f, way + Round(deg + 70f, 0.4f), 3.4f * tall, 0.55f * tall, KitMesh.Glow(C(0.62f, 0.88f, 1f), 0.25f), 5);
                break;
            case Loot.Lode.Quartz:
                for (int j = 0; j < 4; j++)
                {
                    Vector3 o = Round(deg + j * 95f, 0.55f);
                    Prism(k, at + o + Vector3.up * 0.2f, way + o * 0.8f, R(rng, 2.2f, 4.2f) * tall, 0.42f * tall, KitMesh.Glow(j == 1 ? C(0.24f, 0.4f, 0.95f) : C(0.86f, 0.88f, 0.96f), j == 1 ? 0.35f : 0.12f), 6);
                }
                break;
            case Loot.Lode.DesertRose: // blades of sand grown through one another
            {
                Vector3 p = at + Vector3.up * (mid ? 1.7f : 0.8f);
                for (int j = 0; j < 7; j++)
                {
                    var q = Quaternion.Euler(R(rng, 25f, 85f), deg + j * 51f, R(rng, -14f, 14f));
                    k.Blob(p + q * Vector3.forward * 0.35f * tall, new Vector3(1.25f, 0.13f, 1.35f) * tall, q, Shade(Color.Lerp(C(0.8f, 0.42f, 0.24f), C(0.95f, 0.68f, 0.44f), j / 7f), rng), 9, 4);
                }
                break;
            }
            case Loot.Lode.SlagHeap:
            {
                var tip = Quaternion.FromToRotation(Vector3.up, way.normalized) * Quaternion.Euler(0f, deg, 0f);
                Vector3 p = at + Vector3.up * 0.2f;
                if (mid) // a drive bell somebody threw out
                {
                    k.Loft(p, tip, new[] { Vector3.zero, Vector3.up * 1.6f, Vector3.up * 2.2f, Vector3.up * 4.4f }, new[] { Vector2.one * 1.1f, Vector2.one * 0.9f, Vector2.one * 0.8f, Vector2.one * 1.7f }, 12, C(0.3f, 0.29f, 0.3f));
                    k.Loft(p, tip, new[] { Vector3.up * 1.55f, Vector3.up * 2.25f }, new[] { Vector2.one * 1.2f, Vector2.one * 1.2f }, 12, Rust);
                }
                else if (i % 2 == 0) // girder
                {
                    k.Slab(p + tip * Vector3.up * 2f * tall, tip, new Vector3(0.9f, 4.6f * tall, 0.12f), Shade(Rust, rng));
                    for (int s = -1; s < 2; s += 2) k.Slab(p + tip * new Vector3(s * 0.45f, 2f * tall, 0f), tip, new Vector3(0.12f, 4.6f * tall, 0.6f), Shade(Rust, rng));
                }
                else
                {
                    k.Loft(p, tip, new[] { Vector3.zero, Vector3.up * 3.6f * tall }, new[] { Vector2.one * 0.5f, Vector2.one * 0.5f }, 9, C(0.36f, 0.35f, 0.34f));
                    k.Slab(p + tip * new Vector3(0.7f, 1.2f, 0f), tip * Quaternion.Euler(0f, 0f, 24f), new Vector3(1.6f, 2.2f, 0.14f), Shade(C(0.5f, 0.42f, 0.2f), rng), 0.8f);
                }
                break;
            }
            case Loot.Lode.Obsidian:
                for (int j = 0; j < 2; j++)
                {
                    Vector3 o = Round(deg + 80f * j, 0.5f * j), up = way + Round(deg + 110f * j, 0.35f * j);
                    float len = (mid ? 5.6f : 4.4f) * tall * (j == 0 ? 1f : 0.62f);
                    Prism(k, at + o - Vector3.up * 0.6f, up, len, 0.75f * tall, Shade(C(0.07f, 0.055f, 0.09f), rng), 4);
                    // Light in the thin edge.
                    Vector3 foot = at + o + Round(deg, 0.55f * tall);
                    k.Tube(foot, foot + up.normalized * len * 0.62f, 0.07f, 0.02f, KitMesh.Glow(C(0.75f, 0.22f, 0.5f), 0.55f), 3);
                }
                break;
            case Loot.Lode.Basalt:
            {
                int[] at3 = mid ? new[] { 0, 1, 2 } : i == 1 ? new[] { 3, 4 } : i == 2 ? new[] { 5, 6 } : i == 3 ? new[] { 7, 8 } : new[] { 10, 11 };
                foreach (int h in at3)
                {
                    float up = (mid ? 6f : i < 3 ? 4.4f : 2.8f) * R(rng, 0.82f, 1.15f);
                    k.Cyl(Hex(h) - Vector3.up, 0.84f, 0.84f, up + 1f, 6, Shade(C(0.21f, 0.2f, 0.22f), rng), 30f);
                    k.Cyl(Hex(h) + Vector3.up * (up - 0.01f), 0.76f, 0.7f, 0.1f, 6, C(0.36f, 0.34f, 0.35f), 30f);
                }
                break;
            }
            case Loot.Lode.Crystal:
                Prism(k, at - Vector3.up * 0.6f, way, 7.6f * tall, 0.8f * tall, KitMesh.Glow(Color.Lerp(C(0.1f, 0.72f, 0.68f), C(0.4f, 0.95f, 0.8f), (float)rng.NextDouble()), 0.42f), 6);
                Prism(k, at + Round(deg - 60f, 0.7f) - Vector3.up * 0.4f, way + Round(deg - 60f, 0.5f), 3.6f * tall, 0.42f * tall, KitMesh.Glow(C(0.5f, 0.75f, 1f), 0.5f), 6);
                break;
            case Loot.Lode.Glowcaps:
                for (int j = 0; j < (i % 2 == 0 ? 2 : 1); j++) // a young one beside every other
                {
                    float h = (j == 0 ? 3.8f : 1.9f) * tall, r = h * (j == 0 ? 0.42f : 0.5f);
                    Vector3 p = at + Round(deg + 100f, 0.9f * j);
                    k.Cyl(p - Vector3.up * 0.4f, h * 0.09f, h * 0.06f, h * 0.9f, 5, C(0.66f, 0.7f, 0.68f));
                    k.Cyl(p + Vector3.up * h * 0.76f, r * 0.2f, r * 0.96f, h * 0.07f, 8, KitMesh.Glow(C(0.45f, 1f, 0.66f), 0.75f));
                    k.Dome(p + Vector3.up * h * 0.83f, r, h * 0.26f, 8, KitMesh.Glow(C(0.16f, 0.5f, 0.36f), 0.16f));
                }
                break;
            case Loot.Lode.Bone:
                if (mid) // the skull, looking at the sky
                {
                    var q = Quaternion.Euler(-24f, 8f, 5f);
                    Vector3 p = new Vector3(0.2f, 1.1f, 4.2f);
                    k.Blob(p, new Vector3(0.95f, 0.85f, 1.15f), q, BoneCol, 10, 6);
                    k.Slab(p + q * new Vector3(0f, -0.2f, 1.5f), q * Quaternion.Euler(90f, 0f, 0f), new Vector3(1.1f, 1.9f, 0.7f), BoneCol * 0.94f + new Color(0f, 0f, 0f, 0.06f), 0.55f);
                    for (int s = -1; s < 2; s += 2)
                    {
                        k.Blob(p + q * new Vector3(s * 0.55f, 0.22f, 0.78f), new Vector3(0.28f, 0.26f, 0.24f), q, C(0.05f, 0.05f, 0.05f), 7, 4);
                        k.Tube(p + q * new Vector3(s * 0.6f, 0.5f, -0.4f), p + q * new Vector3(s * 1.5f, 1.5f, -1.3f), 0.2f, 0.03f, BoneCol * 0.8f + new Color(0f, 0f, 0f, 0.2f), 6);
                    }
                }
                else // a pair of ribs
                {
                    float z = -3.6f + i * 1.5f, big = 1.25f - 0.12f * Mathf.Abs(i - 2);
                    for (int s = -1; s < 2; s += 2)
                    {
                        Vector3 last = new Vector3(s * 0.25f, 0.4f, z);
                        for (int j = 1; j <= 5; j++)
                        {
                            float a = j * 0.52f;
                            Vector3 next = new Vector3(s * (0.25f + Mathf.Sin(a) * 1.75f), 0.4f + (1f - Mathf.Cos(a)) * 1.9f, z + j * 0.1f) * 1f;
                            next.x *= big; next.y *= big;
                            k.Tube(last, next, 0.2f - j * 0.022f, 0.18f - j * 0.024f, Shade(BoneCol, rng), 6);
                            last = next;
                        }
                    }
                }
                break;
            default: // Quiet: plain slabs, standing, facing nothing
            {
                float h = 5.2f * tall;
                k.Box(at - Vector3.up * 0.8f, new Vector3(1.25f, h, 0.42f), deg + 90f, Shade(C(0.2f, 0.195f, 0.225f), rng), 0.88f, mid ? Vector3.zero : Round(deg, 0.35f));
                break;
            }
        }
    }
}
