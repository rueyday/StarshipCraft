using System.Collections.Generic;
using UnityEngine;

// The surfaces hull blocks can be made of (Mats.cs): one drawing for each Grain,
// and a drawing of its own for each material that tinting a shared one can't do
// justice to (a red brick has grey mortar, rust is not the colour of the plate
// under it).
//
// A drawing answers for one point at a time, so it can be made a few rows a
// frame: a browser has one thread, and 30 surfaces at once would be a second of
// nothing. Baker does that from the first frame on; anything wanted sooner is
// finished on the spot. In the maps' alpha is the gloss (or on glass, how much
// of it is there).
public static partial class FX
{
    // What a drawing says about a point: colour (times the material's own),
    // gloss 0-1, height, and how much of the glow comes out here.
    struct Spot
    {
        public float r, g, b, a, h, glow;
        public void Tone(float t) { r = g = b = t; }
        public void Paint(Color c) { r = c.r; g = c.g; b = c.b; }
        public void Mix(Color c, float t) { r += (c.r - r) * t; g += (c.g - g) * t; b += (c.b - b) * t; }
        public void Times(float t) { r *= t; g *= t; b *= t; }
    }
    delegate void Painter(int x, int y, float u, float v, ref Spot s);

    class Surface
    {
        public Painter paint;
        public float bump;
        public bool glows, own; // own: the colours are the drawing's, not the material's
        public TexSet done;
        public Color32[] alb, em;
        public float[] h;
        public int row;
    }

    static Surface[] surfaces; // one per material; those that share a drawing share the object
    static readonly Material[] madeOf = new Material[256], platedWith = new Material[256];

    static Surface S(Painter p, float bump, bool glows = false, bool own = false) => new Surface { paint = p, bump = bump, glows = glows, own = own };

    static Surface SurfaceOf(Mat m)
    {
        if (surfaces == null)
        {
            surfaces = new Surface[Mats.Count];
            var shared = new Dictionary<int, Surface>();
            for (int i = 0; i < surfaces.Length; i++)
            {
                var o = Mats.Of(i);
                surfaces[i] = OwnSurface(o);
                if (surfaces[i] != null) continue;
                int key = o.family == Family.Glow && o.grain == global::Grain.Smooth ? 100 : o.family == Family.Glass && o.grain == global::Grain.Smooth ? 101 : (int)o.grain;
                Surface s;
                if (!shared.TryGetValue(key, out s)) shared[key] = s = key == 100 ? S(Lamp, 1.5f, true) : key == 101 ? S(Pane, 1.2f) : SharedSurface(o.grain);
                surfaces[i] = s;
            }
        }
        return surfaces[m.id];
    }

    static Surface SharedSurface(Grain g)
    {
        switch (g)
        {
            case global::Grain.Plate:   return Known(TexPlate);
            case global::Grain.Panel:   return S(Milled, 2.4f);
            case global::Grain.Armor:   return Known(TexArmor);
            case global::Grain.Grate:   return Known(TexGrate);
            case global::Grain.Weave:   return Known(TexWeave);
            case global::Grain.Circuit: return Known(TexCircuit);
            case global::Grain.Brushed: return S(Rolled, 1.6f);
            case global::Grain.Hazard:  return S(Stripes, 2f);
            case global::Grain.Brick:   return S(StoneBrick, 3.4f);
            case global::Grain.Checker: return S(Checks, 1.6f);
            case global::Grain.Cloth:   return S(Canvas, 2.6f);
            case global::Grain.Crack:   return S(Lava, 3f, true, true);
            case global::Grain.Crumple: return S(Foil, 3f);
            case global::Grain.Crystal: return S(Crystal, 3.4f, true);
            case global::Grain.Ice:     return S(Ice, 2.2f);
            case global::Grain.Layered: return S(Strata, 3f);
            case global::Grain.Leather: return S(Hide, 2.4f);
            case global::Grain.Marble:  return S(Marble, 1.2f);
            case global::Grain.Paint:   return S(Painted, 1.4f);
            case global::Grain.Scale:   return S(Scales, 3.6f);
            case global::Grain.Stone:   return S(Rock, 3f);
            case global::Grain.Wood:    return S(Boards, 2.4f);
            default:                    return S(Polished, 1.2f);
        }
    }

    static Surface Known(string key) => new Surface { done = Set(key) };

    static Surface OwnSurface(Mat m)
    {
        switch (m.name)
        {
            case "Red brick":     return S(RedBrick, 3.4f, false, true);
            case "Fieldstone":    return S(Cobbles, 4f);
            case "Concrete":      return S(Concrete, 1.6f);
            case "Basalt":        return S(Columns, 3.4f);
            case "Quiet stone":   return S(Listening, 3f);
            case "Bone":          return S(Bone, 2.2f);
            case "Rust plate":    return S(Rusted, 3f, false, true);
            case "Green copper":  return S(Verdigris, 2.6f, false, true);
            case "Obsidian":      return S(Shells, 2.2f);
            case "Glowcap":       return S(Glowcap, 3f, true);
            case "Circuit board": return S(Board, 2.6f, true, true);
            default:              return null;
        }
    }

    // ── Baking, a few rows at a time ─────────────────────────────────────────

    // True when it is done.
    static bool Step(Surface s, int rows)
    {
        if (s.done != null) return true;
        if (s.alb == null)
        {
            s.alb = new Color32[TS * TS];
            s.h = new float[TS * TS];
            if (s.glows) s.em = new Color32[TS * TS];
        }
        var o = new Spot();
        for (int end = Mathf.Min(TS, s.row + rows); s.row < end; s.row++)
            for (int x = 0; x < TS; x++)
            {
                o.r = o.g = o.b = o.a = 1f; o.h = 0.5f; o.glow = 0f;
                s.paint(x, s.row, (x + 0.5f) / TS, (s.row + 0.5f) / TS, ref o);
                int i = s.row * TS + x;
                s.alb[i] = new Color32(B(o.r), B(o.g), B(o.b), B(o.a));
                s.h[i] = o.h;
                if (s.glows) s.em[i] = Gray(o.glow);
            }
        if (s.row < TS) return false;
        s.done = Finish(s.alb, s.h, s.em, s.bump);
        s.done.albedo.anisoLevel = s.done.normal.anisoLevel = 4; // decks are seen edge on
        s.alb = s.em = null;
        s.h = null;
        return true;
    }

    // The next few rows of whatever isn't made yet. False when everything is.
    static int warmed;
    public static bool Warm()
    {
        for (; warmed < Mats.Count; warmed++)
        {
            var s = SurfaceOf(Mats.Of(warmed));
            if (s.done == null) { Step(s, 16); return true; }
        }
        return false;
    }

    class Baker : MonoBehaviour
    {
        void Update() { if (!Warm()) Destroy(gameObject); }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void StartBaking()
    {
        var go = new GameObject("Baker");
        Object.DontDestroyOnLoad(go);
        go.AddComponent<Baker>();
    }

    // ── The materials ────────────────────────────────────────────────────────

    public static bool SeenThrough(int mat) => Mats.Of(mat).alpha < 1f;

    // One shared material for each. Armour is lit up through a property block
    // (Ship.RefreshArmorGlow), so plating always has its glow compiled in.
    public static Material MatOf(int id, bool armour)
    {
        var m = Mats.Of(id);
        var made = armour ? platedWith : madeOf;
        if (made[m.id] != null) return made[m.id];

        var s = SurfaceOf(m);
        while (!Step(s, TS)) { }
        // Anything you can see the world in gets our own shader and something to
        // see (Resources/Mirror.shader); the rest is Standard, as hulls are.
        bool clear = m.alpha < 1f, mirror = clear || m.metal >= 0.9f || m.smooth >= 0.8f;
        var o = new Material(Shader.Find(clear ? "StarshipCraft/Glass" : mirror ? "StarshipCraft/Mirror" : "Standard")) { name = m.name };
        Color c = s.own ? Color.white : m.color;
        if (m.glow > 2f) { c *= 0.3f; c.a = 1f; } // a lamp is lit from inside
        // Glass is clear in the middle with more of it at the edges: the drawing's alpha says where.
        if (clear) c.a = Mathf.Min(1f, m.alpha * 1.7f);
        o.color = c;
        o.SetFloat("_Metallic", m.metal);
        o.SetFloat("_GlossMapScale", m.glow > 2f ? m.smooth * 0.5f : m.smooth);
        o.SetTexture("_MainTex", s.done.albedo);
        o.SetTextureScale("_MainTex", new Vector2(m.tile, m.tile));
        o.SetTexture("_BumpMap", s.done.normal);
        if (mirror) o.SetTexture("_Room", Room());
        else
        {
            o.EnableKeyword("_NORMALMAP");
            o.EnableKeyword("_SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A");
            o.SetFloat("_SmoothnessTextureChannel", 1f);
        }
        Color glow = new Color(0.02f, 0.02f, 0.02f);
        if (m.glow > 0f)
        {
            // The full colour of it, never more than white: see Glowing.
            glow = m.color * (1f / m.color.maxColorComponent);
            glow *= m.glow > 2f ? 0.8f : m.glow > 1f ? 1f : m.alpha < 1f ? 0.5f : 0.9f;
            if (s.done.emis != null) o.SetTexture("_EmissionMap", s.done.emis);
        }
        if (armour || m.glow > 0f)
        {
            if (!mirror) o.EnableKeyword("_EMISSION");
            o.SetColor("_EmissionColor", glow);
        }
        return made[m.id] = o;
    }

    // What polished things reflect: a pale sky going deep overhead, a dark line
    // where the ground would be, two bright windows and a cool one behind.
    static Cubemap room;
    static Cubemap Room()
    {
        if (room != null) return room;
        const int N = 64;
        room = new Cubemap(N, TextureFormat.RGBA32, true) { name = "Room" };
        var px = new Color[N * N];
        Vector3 key = new Vector3(0.62f, 0.62f, 0.48f).normalized, cool = new Vector3(-0.8f, 0.2f, -0.5f).normalized;
        for (int f = 0; f < 6; f++)
        {
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float u = (x + 0.5f) / N * 2f - 1f, v = 1f - (y + 0.5f) / N * 2f;
                    Vector3 d = f == 0 ? new Vector3(1f, v, -u) : f == 1 ? new Vector3(-1f, v, u)
                              : f == 2 ? new Vector3(u, 1f, -v) : f == 3 ? new Vector3(u, -1f, v)
                              : f == 4 ? new Vector3(u, v, 1f)  : new Vector3(-u, v, -1f);
                    d.Normalize();
                    float h = d.y + 0.05f * Mathf.Sin(d.x * 5f + d.z * 3f); // the line isn't ruler-straight
                    Color c = h > 0f ? Color.Lerp(new Color(0.86f, 0.9f, 0.96f), new Color(0.3f, 0.37f, 0.5f), Mathf.Pow(h, 0.6f))
                                     : Color.Lerp(new Color(0.1f, 0.1f, 0.12f), new Color(0.44f, 0.42f, 0.41f), Mathf.Pow(-h, 0.7f));
                    c = Color.Lerp(c, new Color(1f, 0.98f, 0.93f), Ease(0.88f, 0.93f, Vector3.Dot(d, key)));
                    c = Color.Lerp(c, new Color(1f, 0.98f, 0.93f), Ease(0.965f, 0.98f, Vector3.Dot(d, new Vector3(-0.35f, 0.75f, 0.56f).normalized)));
                    c = Color.Lerp(c, new Color(0.66f, 0.86f, 1f), Ease(0.8f, 0.92f, Vector3.Dot(d, cool)) * 0.8f);
                    c.a = 1f;
                    px[y * N + x] = c;
                }
            room.SetPixels(px, (CubemapFace)f);
        }
        room.Apply(true, true);
        return room;
    }

    // ── Helpers for the drawings ─────────────────────────────────────────────

    static float Ease(float a, float b, float x) { x = Mathf.Clamp01((x - a) / (b - a)); return x * x * (3f - 2f * x); }
    static Color Rgb(float r, float g, float b) => new Color(r, g, b);

    // Distance in pixels to the nearest edge of a 1/n square, and which square.
    static float Square(int x, int y, int n, out int cx, out int cy)
    {
        float cs = TS / (float)n;
        cx = (int)(x / cs); cy = (int)(y / cs);
        float lx = x + 0.5f - cx * cs, ly = y + 0.5f - cy * cs;
        return Mathf.Min(Mathf.Min(lx, cs - lx), Mathf.Min(ly, cs - ly));
    }

    // Pebbles: n x n points thrown about, wrapping. How far the nearest is, how
    // much further the next, which one it was and where from it we are.
    static float Pebble(float u, float v, int n, int seed, out float gap, out int id, out float dx, out float dy)
    {
        float x = u * n, y = v * n, near = 9f, next = 9f;
        int xi = (int)x, yi = (int)y;
        id = 0; dx = dy = 0f;
        for (int j = -1; j <= 1; j++)
            for (int i = -1; i <= 1; i++)
            {
                int cx = Wrap(xi + i, n), cy = Wrap(yi + j, n);
                float px = xi + i + 0.15f + 0.7f * Hash(cx, cy, seed) - x, py = yi + j + 0.15f + 0.7f * Hash(cx, cy, seed + 9) - y;
                float d = px * px + py * py;
                if (d < near) { next = near; near = d; id = cy * n + cx; dx = -px; dy = -py; }
                else if (d < next) next = d;
            }
        near = Mathf.Sqrt(near);
        gap = Mathf.Sqrt(next) - near;
        return near;
    }

    // ── The drawings ─────────────────────────────────────────────────────────

    // Chrome, gold, volcano glass: next to nothing, but a joint and some fingermarks.
    static void Polished(int x, int y, float u, float v, ref Spot s)
    {
        float edge = Mathf.Min(Mathf.Min(x, TS - 1 - x), Mathf.Min(y, TS - 1 - y));
        float smear = Grain(Coarse, x, y, 21), joint = 1f - Ease(0.5f, 2f, edge);
        s.Tone(1f - joint * 0.3f - Mathf.Max(0f, smear - 0.5f) * 0.12f);
        s.a = 1f - Mathf.Max(0f, smear - 0.48f) * 0.35f - joint * 0.2f;
        s.h = Ease(0f, 5f, edge) * 0.7f + Grain(Coarse, x, y, 60) * 0.12f;
    }

    // Rolled sheet: fine lines along the ship, a joint a metre, a screw at each corner.
    static void Rolled(int x, int y, float u, float v, ref Spot s)
    {
        float fine = Noise(u * 3f, v * 128f, 3, 128, 91), mid = Noise(u * 2f, v * 64f, 2, 64, 102), smear = Grain(Coarse, x, y, 7);
        float line = fine * 0.7f + mid * 0.3f;
        int cx, cy;
        float joint = 1f - Ease(0.5f, 2f, Square(x, y, 1, out cx, out cy));
        s.Tone(0.96f + (line - 0.5f) * 0.12f - joint * 0.4f);
        s.a = 0.92f + (line - 0.5f) * 0.18f - Mathf.Max(0f, smear - 0.5f) * 0.4f - joint * 0.4f;
        s.h = 0.5f + line * 0.09f - joint * 0.4f;
        Screw(x, y, 8f, 8f, ref s); Screw(x, y, TS - 8f, 8f, ref s); Screw(x, y, 8f, TS - 8f, ref s); Screw(x, y, TS - 8f, TS - 8f, ref s);
    }

    static void Screw(int x, int y, float cx, float cy, ref Spot s)
    {
        float dx = x + 0.5f - cx, dy = y + 0.5f - cy, d = dx * dx + dy * dy;
        if (d > 30f) return;
        d = Mathf.Sqrt(d);
        float head = Ease(3.4f, 2.6f, d), slot = head * Ease(1.1f, 0.4f, Mathf.Abs(dx + dy) * 0.707f);
        s.h += head * 0.2f - slot * 0.25f;
        s.Times(1f - Ease(1.2f, 0f, Mathf.Abs(d - 3.7f)) * 0.4f - slot * 0.35f);
    }

    // Cut to fit: three plates of different sizes, and a hatch let into one.
    static void Milled(int x, int y, float u, float v, ref Spot s)
    {
        const float A = TS * 0.375f, C = TS * 0.625f;
        float px = x + 0.5f, py = y + 0.5f, edge = Mathf.Min(Mathf.Min(px, TS - px), Mathf.Min(Mathf.Min(py, TS - py), Mathf.Abs(py - A)));
        int plate = 0;
        if (py > A) { edge = Mathf.Min(edge, Mathf.Abs(px - C)); plate = px > C ? 2 : 1; }
        float hatch = Mathf.Max(Mathf.Abs(px - TS * 0.3f) - 21f, Mathf.Abs(py - TS * 0.7f) - 17f); // under 0 inside it
        float line = Noise(u * 4f, v * 96f, 4, 96, 111), smear = Grain(Coarse, x, y, 40), tone = Hash(plate, hatch < 0f ? 5 : 0, 112);
        float joint = Mathf.Max(1f - Ease(0.6f, 2.2f, edge), (1f - Ease(0.5f, 1.8f, Mathf.Abs(hatch))) * 0.8f);
        s.Tone(1f - tone * 0.14f + (line - 0.5f) * 0.07f - joint * 0.5f);
        s.a = 1f - tone * 0.14f - Mathf.Max(0f, smear - 0.48f) * 0.5f - joint * 0.45f;
        s.h = 0.5f + tone * 0.05f + line * 0.03f - joint * 0.42f;
        // A row of slots in the narrow plate.
        if (plate == 2)
        {
            float slot = Mathf.Max(Mathf.Abs(px - TS * 0.8125f) - 12f, Mathf.Abs(Mathf.Repeat(py - TS * 0.72f, 9f) - 4.5f) - 1.6f);
            if (py < TS * 0.72f || py > TS * 0.72f + 27f) slot = 9f;
            float cut = Ease(1f, -0.6f, slot);
            s.Times(1f - cut * 0.7f);
            s.h -= cut * 0.35f;
        }
        for (int k = 0; k < 4; k++)
        {
            Screw(x, y, k % 2 == 0 ? 7f : TS - 7f, k < 2 ? 7f : A - 7f, ref s);
            Screw(x, y, TS * 0.3f + (k % 2 == 0 ? -16f : 16f), TS * 0.7f + (k < 2 ? -12f : 12f), ref s);
        }
    }

    static void Stripes(int x, int y, float u, float v, ref Spot s)
    {
        float t = Frac((u + v) * 2f), fine = Grain(Fine, x, y, 41), wear = Ease(0.68f, 0.75f, Grain(Coarse, x, y, 17) + (fine - 0.5f) * 0.35f);
        float black = Ease(-0.012f, 0.012f, Mathf.Min(t, 0.5f - t));
        s.Tone(Mathf.Lerp(1f, 0.09f, black) + (fine - 0.5f) * 0.07f);
        s.Mix(Rgb(0.5f, 0.6f, 0.9f), wear * 0.8f); // scuffed to the metal
        s.a = 1f - wear * 0.45f - (fine - 0.5f) * 0.2f;
        s.h = 0.5f - wear * 0.14f + fine * 0.05f;
        Seam(x, y, 1, 0.45f, ref s);
    }

    static void Seam(int x, int y, int n, float deep, ref Spot s)
    {
        int cx, cy;
        float joint = 1f - Ease(0.5f, 1.9f, Square(x, y, n, out cx, out cy));
        s.Times(1f - joint * deep);
        s.h -= joint * 0.35f;
        s.a -= joint * 0.3f;
    }

    // Sprayed over plating: joints showing through, a little orange peel, chips
    // along the joints where the metal is coming through.
    static void Painted(int x, int y, float u, float v, ref Spot s)
    {
        int cx, cy;
        float edge = Square(x, y, 2, out cx, out cy), fine = Grain(Fine, x, y, 13), slow = Grain(Coarse, x, y, 3);
        float chip = Ease(0.78f, 0.82f, fine + slow * 0.36f - edge * 0.05f);
        float tone = Hash(cx, cy, 301);
        s.Tone(0.97f - tone * 0.07f - Mathf.Max(0f, slow - 0.5f) * 0.22f + (fine - 0.5f) * 0.04f);
        s.a = 0.97f - Mathf.Max(0f, slow - 0.45f) * 0.7f - tone * 0.1f;
        s.h = 0.55f + tone * 0.05f + fine * 0.05f;
        Seam(x, y, 2, 0.5f, ref s);
        s.Mix(Rgb(0.42f, 0.42f, 0.45f), chip * 0.85f);
        s.h -= chip * 0.16f;
        s.a -= chip * 0.35f;
    }

    static void Checks(int x, int y, float u, float v, ref Spot s)
    {
        int cx, cy;
        Square(x, y, 4, out cx, out cy);
        float fine = Grain(Fine, x, y, 29), slow = Grain(Coarse, x, y, 11), wear = Ease(0.66f, 0.72f, fine + slow * 0.2f);
        s.Tone(((cx + cy) % 2 == 0 ? 1f : 0.07f) + (fine - 0.5f) * 0.05f);
        s.Mix(Rgb(0.5f, 0.5f, 0.52f), wear * 0.6f);
        s.a = 0.95f - wear * 0.4f - Mathf.Max(0f, slow - 0.5f) * 0.4f;
        s.h = 0.5f + fine * 0.05f - wear * 0.1f;
        Seam(x, y, 1, 0.5f, ref s);
    }

    // Four courses to the metre, two bricks to a course.
    static float Brickwork(int x, int y, out float tone, out float fine)
    {
        int row = y * 4 / TS;
        float bx = (x + 0.5f) / TS * 2f + (row % 2) * 0.5f, by = (y + 0.5f) / TS * 4f;
        int col = (int)bx % 2;
        bx = Frac(bx); by = Frac(by);
        fine = Grain(Fine, x, y, 71);
        tone = Hash(col, row, 501);
        float d = Mathf.Min(Mathf.Min(bx, 1f - bx) * TS * 0.5f, Mathf.Min(by, 1f - by) * TS * 0.25f) + (fine - 0.5f) * 1.8f;
        return Ease(1.3f, 3.2f, d); // 1 on a brick, 0 in the mortar
    }

    static void StoneBrick(int x, int y, float u, float v, ref Spot s)
    {
        float tone, fine, brick = Brickwork(x, y, out tone, out fine), slow = Grain(Coarse, x, y, 33);
        s.Tone(1f - tone * 0.28f + (fine - 0.5f) * 0.3f - Mathf.Max(0f, slow - 0.5f) * 0.3f);
        s.Mix(Rgb(0.45f, 0.44f, 0.42f) * (0.8f + fine * 0.4f), 1f - brick);
        s.a = 0.6f + tone * 0.4f * brick;
        s.h = brick * (0.5f + tone * 0.16f) + fine * 0.16f;
    }

    static void RedBrick(int x, int y, float u, float v, ref Spot s)
    {
        float tone, fine, brick = Brickwork(x, y, out tone, out fine), slow = Grain(Coarse, x, y, 33);
        s.Paint(Color.Lerp(Rgb(0.68f, 0.31f, 0.2f), tone > 0.8f ? Rgb(0.3f, 0.17f, 0.16f) : Rgb(0.5f, 0.18f, 0.13f), tone));
        s.Times(0.85f + fine * 0.35f - Mathf.Max(0f, slow - 0.55f) * 0.5f);
        s.Mix(Rgb(0.6f, 0.57f, 0.52f) * (0.75f + fine * 0.4f), 1f - brick);
        s.a = 0.6f + tone * 0.4f * brick;
        s.h = brick * (0.5f + tone * 0.14f) + fine * 0.18f;
    }

    // Rough rock: pits, mottling and a crack or two.
    static void Rock(int x, int y, float u, float v, ref Spot s)
    {
        float fine = Grain(Fine, x, y, 19), slow = Grain(Coarse, x, y, 45), other = Grain(Coarse, x, y, 90);
        float crack = Ease(0.035f, 0f, Mathf.Abs(slow - 0.5f + (fine - 0.5f) * 0.12f)) * Ease(0.45f, 0.6f, other);
        float pit = Ease(0.34f, 0.24f, fine);
        s.Tone(0.9f + (slow - 0.5f) * 0.4f + (fine - 0.5f) * 0.34f - crack * 0.4f - pit * 0.2f);
        s.a = 0.7f + other * 0.5f - crack * 0.4f;
        s.h = slow * 0.7f + fine * 0.34f - crack * 0.4f - pit * 0.15f;
    }

    static void Cobbles(int x, int y, float u, float v, ref Spot s)
    {
        float gap, dx, dy, fine = Grain(Fine, x, y, 19);
        int id;
        float near = Pebble(u + (fine - 0.5f) * 0.02f, v, 4, 611, out gap, out id, out dx, out dy);
        float stone = Ease(0.05f, 0.2f, gap), tone = Hash(id, 3, 612), warm = Hash(id, 7, 613);
        s.Paint(Rgb(1f, 0.97f + warm * 0.03f, 0.9f + warm * 0.12f));
        s.Times(1.02f - tone * 0.42f + (fine - 0.5f) * 0.35f);
        s.Mix(Rgb(0.36f, 0.35f, 0.33f) * (0.7f + fine * 0.6f), 1f - stone);
        s.a = 0.5f + tone * 0.6f * stone;
        s.h = stone * (0.75f - near * 0.35f + tone * 0.15f) + fine * 0.14f;
    }

    // Cast: pores, a faint line where the boards met, four tie holes.
    static void Concrete(int x, int y, float u, float v, ref Spot s)
    {
        float fine = Grain(Fine, x, y, 83), slow = Grain(Coarse, x, y, 14), board = Hash(0, y * 4 / TS, 77);
        float pore = Ease(0.27f, 0.2f, fine), line = Ease(1.4f, 0.4f, Mathf.Abs((y + 0.5f) % (TS / 4f) - 0.5f));
        s.Tone(0.97f - Mathf.Abs(slow - 0.5f) * 0.4f - board * 0.07f + (fine - 0.5f) * 0.12f - pore * 0.22f - line * 0.1f);
        s.a = 0.9f + (slow - 0.5f) * 0.8f;
        s.h = 0.6f + fine * 0.1f - pore * 0.2f + line * 0.1f;
        float d = new Vector2(Mathf.Abs(u - 0.5f) - 0.28f, Mathf.Abs(v - 0.5f) - 0.28f).magnitude * TS;
        float hole = Ease(4.6f, 3.4f, d);
        s.Times(1f - hole * 0.5f);
        s.h -= hole * 0.45f;
    }

    // Laid down in a desert, a colour at a time.
    static void Strata(int x, int y, float u, float v, ref Spot s)
    {
        float slow = Grain(Coarse, x, y, 52), fine = Grain(Fine, x, y, 8);
        float w = v * 9f + (slow - 0.5f) * 1.1f;
        int band = Wrap(Mathf.FloorToInt(w), 9);
        float f = Frac(w), tone = Hash(band, 1, 701), lip = Ease(0.16f, 0f, Mathf.Min(f, 1f - f));
        s.Paint(Color.Lerp(Rgb(1f, 0.98f, 0.94f), Rgb(0.8f, 0.62f, 0.5f), tone));
        s.Times(1f + (fine - 0.5f) * 0.24f - lip * 0.22f + (Noise(u * 3f, v * 64f, 3, 64, 5) - 0.5f) * 0.14f);
        s.a = 0.8f + tone * 0.3f;
        s.h = 0.4f + tone * 0.35f + fine * 0.14f - lip * 0.2f;
    }

    // Basalt: six-sided columns standing side by side, snapped off here and there.
    static void Columns(int x, int y, float u, float v, ref Spot s)
    {
        const int N = 5;
        float fine = Grain(Fine, x, y, 27), f = Frac(u * N);
        int col = (int)(u * N);
        float across = (f - 0.5f) * 2f, tone = Hash(col, 0, 721), snap = Frac(v * 2f + tone);
        int drum = Wrap((int)(v * 2f + tone), 2);
        float groove = Ease(0.8f, 1f, Mathf.Abs(across)), cut = Ease(0.035f, 0.008f, Mathf.Min(snap, 1f - snap));
        float side = Mathf.Abs(across) < 0.36f ? 0f : Mathf.Abs(across) - 0.36f; // three of its six faces
        s.Tone(1f - Hash(col, drum, 722) * 0.3f + (fine - 0.5f) * 0.35f - side * 0.22f - groove * 0.45f - cut * 0.4f);
        s.a = 0.7f + fine * 0.5f - groove * 0.4f;
        s.h = 0.75f - side * 0.7f - groove * 0.3f - cut * 0.35f + fine * 0.12f;
    }

    // Umbra Vash: dark, and cut with rings, as if something had been dropped in it.
    static void Listening(int x, int y, float u, float v, ref Spot s)
    {
        Rock(x, y, u, v, ref s);
        float r = new Vector2(u - 0.5f, v - 0.5f).magnitude, ring = Ease(0.16f, 0.05f, Mathf.Abs(Frac(r * 11f) - 0.5f)) * Ease(0.52f, 0.44f, r) * Ease(0.05f, 0.09f, r);
        s.Times(1f - ring * 0.42f);
        s.h = s.h * 0.55f + 0.3f - ring * 0.32f;
        s.a = 0.9f + ring * 0.1f;
        Seam(x, y, 1, 0.35f, ref s);
    }

    static void Marble(int x, int y, float u, float v, ref Spot s)
    {
        float a = Grain(Coarse, x, y, 5), b = Grain(Coarse, x, y, 77), fine = Grain(Fine, x, y, 60);
        float river = Ease(0.055f, 0f, Mathf.Abs(a - 0.5f + (fine - 0.5f) * 0.16f)), thin = Ease(0.022f, 0f, Mathf.Abs(b - 0.46f + (fine - 0.5f) * 0.22f));
        float cloud = Ease(0.18f, 0f, Mathf.Abs(a - 0.5f));
        s.Tone(1f);
        s.Mix(Rgb(0.72f, 0.74f, 0.78f), cloud * 0.5f);
        s.Mix(Rgb(0.36f, 0.38f, 0.43f), river * 0.8f);
        s.Mix(Rgb(0.5f, 0.46f, 0.42f), thin * 0.6f);
        s.a = 1f - river * 0.12f;
        s.h = 0.5f;
        Seam(x, y, 1, 0.3f, ref s);
    }

    // Four boards to the metre, running the length of the ship.
    static void Boards(int x, int y, float u, float v, ref Spot s)
    {
        int board = y * 4 / TS;
        float by = Frac(v * 4f), shift = Hash(board, 2, 801), tone = Hash(board, 5, 802);
        float end = Frac(u + shift); // where one board stops and the next begins
        int half = end < 0.5f ? 0 : 1;
        tone = Mathf.Lerp(tone, Hash(board, half, 803), 0.5f);
        float slow = Grain(Coarse, x, y + board * 31, 40 + board * 17);
        // The grain bends round a knot in some of them.
        float kx = Frac(u - Hash(board, 9, 804) + 0.5f) - 0.5f, ky = by - 0.5f, k = Mathf.Sqrt(kx * kx * 60f + ky * ky * 7f), knot = shift > 0.4f ? Ease(1f, 0.1f, k) : 0f;
        float ring = Frac((by * 5f + slow * 2.2f + knot * 3f)), line = Ease(0f, 0.75f, ring) * Ease(1f, 0.8f, ring);
        float fibre = Noise(u * 6f, v * 128f, 6, 128, 805);
        float gap = Mathf.Max(Ease(2f, 0.6f, Mathf.Min(by, 1f - by) * TS * 0.25f), Ease(1.6f, 0.5f, Mathf.Min(Mathf.Min(end, 1f - end), 9f) * TS));
        s.Paint(Color.Lerp(Rgb(1f, 1f, 1f), Rgb(0.78f, 0.72f, 0.66f), tone));
        s.Times(1.02f - line * 0.2f + (fibre - 0.5f) * 0.24f - knot * 0.45f);
        s.Times(1f - gap * 0.72f);
        s.a = 0.95f - line * 0.25f - gap * 0.6f + (fibre - 0.5f) * 0.2f;
        s.h = 0.6f - line * 0.07f + fibre * 0.08f - gap * 0.5f - Mathf.Abs(by - 0.5f) * 0.1f;
        float nail = Ease(2.2f, 1.2f, new Vector2(Mathf.Min(end, 1f - end) * TS - 6f, (Mathf.Abs(by - 0.5f) - 0.25f) * TS * 0.25f).magnitude);
        s.Times(1f - nail * 0.65f);
        s.h -= nail * 0.1f;
    }

    static void Canvas(int x, int y, float u, float v, ref Spot s)
    {
        const int N = 32;
        int cu = (int)(u * N), cv = (int)(v * N);
        float tu = Frac(u * N) - 0.5f, tv = Frac(v * N) - 0.5f;
        bool over = (cu + cv) % 2 == 0;
        float round = 1f - 4f * (over ? tv * tv : tu * tu), slow = Grain(Coarse, x, y, 63), slub = Hash(over ? cv : cu, over ? 1 : 2, 821);
        s.Tone(0.76f + round * 0.18f + slub * 0.1f + (slow - 0.5f) * 0.22f);
        s.h = round * 0.24f + slow * 1.3f; // it hangs in soft folds
        int cx, cy;
        float edge = Square(x, y, 1, out cx, out cy), hem = Ease(1.6f, 0.4f, Mathf.Abs(edge - 9f)), stitch = hem * (Frac((x + y) / 8f) < 0.6f ? 1f : 0f);
        s.Times(1f - stitch * 0.4f - Ease(1.6f, 0.3f, edge) * 0.35f);
        s.h -= hem * 0.2f;
    }

    static void Hide(int x, int y, float u, float v, ref Spot s)
    {
        float gap, dx, dy, fine = Grain(Fine, x, y, 6), slow = Grain(Coarse, x, y, 25);
        int id;
        float near = Pebble(u + (slow - 0.5f) * 0.05f, v + (fine - 0.5f) * 0.02f, 15, 841, out gap, out id, out dx, out dy), grain = Ease(0.02f, 0.3f, gap);
        s.Tone(0.72f + grain * 0.2f + (slow - 0.5f) * 0.5f + Hash(id, 0, 842) * 0.06f);
        s.a = 0.6f + grain * 0.4f + (slow - 0.5f) * 0.6f;
        s.h = grain * (0.5f - near * 0.2f) + slow * 0.5f;
        int cx, cy;
        float edge = Square(x, y, 1, out cx, out cy), fold = Ease(3f, 0f, edge), stitch = Ease(1.8f, 0.7f, Mathf.Abs(edge - 7f)) * (Frac((x + y) / 9f) < 0.62f ? 1f : 0f);
        s.Times(1f - fold * 0.5f);
        s.Mix(Rgb(1f, 1f, 1f), stitch * 0.7f);
        s.h += stitch * 0.3f - fold * 0.5f;
    }

    static void Bone(int x, int y, float u, float v, ref Spot s)
    {
        float slow = Grain(Coarse, x, y, 66), fine = Grain(Fine, x, y, 35);
        float groove = Noise(u * 3f + slow * 0.6f, v * 26f, 3, 26, 861), crack = Ease(0.03f, 0f, Mathf.Abs(groove - 0.5f)) * Ease(0.5f, 0.66f, slow), pore = Ease(0.29f, 0.22f, fine);
        s.Paint(Color.Lerp(Rgb(1f, 1f, 1f), Rgb(0.8f, 0.68f, 0.5f), Ease(0.45f, 0.8f, slow)));
        s.Times(0.84f + groove * 0.14f - crack * 0.45f - pore * 0.3f);
        s.a = 1f - pore * 0.4f - Mathf.Max(0f, slow - 0.5f) * 0.6f;
        s.h = groove * 0.35f + slow * 0.4f - crack * 0.4f - pore * 0.3f;
    }

    // Rows of them, each over the two below.
    static void Scales(int x, int y, float u, float v, ref Spot s)
    {
        const int N = 6, Rows = 8;
        float best = -1f, dx = 0f, dy = 0f;
        int bc = 0, br = 0, row = (int)(v * Rows);
        for (int j = 2; j >= 0 && best < 0f; j--) // the nearest row that reaches here is on top
        {
            int r = row + j - 1;
            float su = u * N + (r & 1) * 0.5f, cx = Mathf.Floor(su) + 0.5f, px = (su - cx) * 2f, py = v * Rows - r - 1.05f; // hung from its top edge
            float d = px * px + py * py * 0.55f;
            if (d < 1f && py <= 0.05f) { best = 1f - d; dx = px; dy = py; bc = Wrap((int)cx, N); br = Wrap(r, Rows); }
        }
        if (best < 0f) best = 0f;
        float tone = Hash(bc, br, 881), rim = Ease(0.22f, 0f, best), rib = Ease(0.12f, 0f, Mathf.Abs(dx));
        // The colour turns as it goes down each one.
        s.Paint(Color.Lerp(Rgb(0.75f, 1f, 0.95f), Rgb(1f, 0.72f, 1f), Mathf.Clamp01(-dy * 0.55f + tone * 0.5f)));
        s.Times(1f - tone * 0.22f - rim * 0.5f + rib * 0.1f);
        s.a = 1f - rim * 0.4f;
        s.h = Mathf.Sqrt(best) * 0.75f + rib * 0.08f - dy * 0.12f;
    }

    // Crushed in a fist and smoothed out again: all folds, none of them breaks.
    static void Foil(int x, int y, float u, float v, ref Spot s)
    {
        float a = Fold(x, y, 5), b = Fold(x, y, 49), c = Fold(x * 2, y * 2, 83), fine = Grain(Fine, x, y, 20);
        s.Tone(1f - Ease(0.03f, 0f, Mathf.Min(a, b)) * 0.12f);
        s.a = 1f - fine * 0.06f;
        s.h = 0.2f + a * 1.7f + b * 1.3f + c * 0.6f + fine * 0.04f;
    }

    static float Fold(int x, int y, int o) => Mathf.Abs(Grain(Coarse, x, y, o) - 0.5f);

    // Volcano glass breaks in shallow shells, with ripples across them.
    static void Shells(int x, int y, float u, float v, ref Spot s)
    {
        float a = Fold(x, y, 34), b = Fold(x, y, 91), ripple = Mathf.Sin((a + b * 0.6f) * 90f);
        s.Tone(1f);
        s.h = 0.2f + (a + b) * 1.1f + ripple * 0.012f;
        s.a = 1f - Ease(0.02f, 0f, a) * 0.1f;
        Seam(x, y, 1, 0.3f, ref s);
    }

    // ── Things you see through: alpha is how much of it there is ─────────────

    static void Pane(int x, int y, float u, float v, ref Spot s)
    {
        float edge = Mathf.Min(Mathf.Min(x, TS - 1 - x), Mathf.Min(y, TS - 1 - y)), rim = Ease(8f, 1f, edge), smear = Grain(Coarse, x, y, 12);
        s.a = 0.5f + rim * 0.5f + smear * 0.1f;
        s.h = Ease(0f, 8f, edge) * 0.7f + smear * 0.06f;
        s.Tone(0.85f + rim * 0.15f);
    }

    static void Ice(int x, int y, float u, float v, ref Spot s)
    {
        float gap, dx, dy, fine = Grain(Fine, x, y, 44), slow = Grain(Coarse, x, y, 82);
        int id;
        Pebble(u + (slow - 0.5f) * 0.16f, v + (fine - 0.5f) * 0.05f, 3, 921, out gap, out id, out dx, out dy);
        float crack = Ease(0.05f, 0f, gap), veil = Ease(0.24f, 0f, gap) * 0.4f, frost = Ease(0.5f, 0.75f, slow + (fine - 0.5f) * 0.3f), edge = Mathf.Min(Mathf.Min(x, TS - 1 - x), Mathf.Min(y, TS - 1 - y));
        frost = Mathf.Max(frost, Ease(9f, 0f, edge) * 0.7f);
        s.Paint(Color.Lerp(Rgb(0.7f, 0.86f, 0.96f), Color.white, Mathf.Max(frost, Mathf.Max(crack, veil))));
        s.a = Mathf.Clamp01(0.52f + Hash(id, 0, 922) * 0.1f + crack * 0.45f + veil * 0.4f + frost * 0.4f);
        s.h = slow * 0.3f + frost * fine * 0.5f - crack * 0.35f;
    }

    // Broken faces inside, lit along the breaks.
    static void Crystal(int x, int y, float u, float v, ref Spot s)
    {
        float gap, dx, dy, gap2, dx2, dy2, slow = Grain(Coarse, x, y, 31);
        int id, id2;
        float near = Pebble(u, v, 4, 941, out gap, out id, out dx, out dy);
        Pebble(u + 0.37f + dx * 0.05f, v + dy * 0.05f, 6, 947, out gap2, out id2, out dx2, out dy2); // another layer, further in
        float edge = Ease(0.07f, 0f, gap), deep = Ease(0.1f, 0f, gap2), lit = Hash(id, 1, 942), far = Hash(id2, 1, 943);
        s.Tone(0.55f + lit * 0.4f + edge * 0.3f - far * 0.12f);
        s.a = Mathf.Clamp01(0.5f + lit * 0.22f + edge * 0.4f + deep * 0.14f);
        s.glow = Mathf.Clamp01(edge * 0.75f + deep * 0.3f + far * 0.22f + Mathf.Max(0f, 0.55f - near) * lit * 0.6f + (slow - 0.5f) * 0.2f);
        s.h = 0.5f + ((lit - 0.5f) * dx + (Hash(id, 2, 942) - 0.5f) * dy) * 1.1f;
    }

    // ── Things that shine ────────────────────────────────────────────────────

    // A ribbed cover in a dark frame, brightest in the middle.
    static void Lamp(int x, int y, float u, float v, ref Spot s)
    {
        float edge = Mathf.Min(Mathf.Min(x, TS - 1 - x), Mathf.Min(y, TS - 1 - y)) + 0.5f, frame = Ease(8.5f, 7f, edge), rib = 0.5f + 0.5f * Mathf.Cos(v * 16f * Mathf.PI * 2f);
        float mid = Mathf.Max(Mathf.Abs(u - 0.5f), Mathf.Abs(v - 0.5f)) * 2f, bright = 1f - mid * mid * 0.5f;
        s.Tone(Mathf.Lerp(0.95f, 0.26f, frame));
        s.glow = (bright * (0.84f + rib * 0.16f)) * (1f - frame) * Ease(7f, 13f, edge);
        s.glow = Mathf.Max(s.glow, (1f - frame) * 0.42f);
        s.a = frame > 0.5f ? 0.8f : 1f;
        s.h = frame * 0.7f + (1f - frame) * rib * 0.12f;
        float d = new Vector2(Mathf.Abs(u - 0.5f) * TS - 60f, Mathf.Abs(v - 0.5f) * TS - 60f).magnitude;
        s.h += Ease(2.6f, 1.6f, d) * 0.3f;
    }

    static void Glowcap(int x, int y, float u, float v, ref Spot s)
    {
        float gap, dx, dy, slow = Grain(Coarse, x, y, 71), fine = Grain(Fine, x, y, 50);
        int id;
        float near = Pebble(u, v, 6, 961, out gap, out id, out dx, out dy), size = 0.2f + 0.24f * Hash(id, 0, 962), spot = Ease(size, size * 0.55f, near), gill = Noise(u * 5f, v * 48f, 5, 48, 963);
        s.Tone(0.5f + gill * 0.2f + spot * 0.5f + (slow - 0.5f) * 0.3f);
        s.a = 0.7f + spot * 0.3f;
        s.glow = Mathf.Clamp01(spot * (0.55f + 0.45f * Hash(id, 1, 962)) + 0.1f + gill * 0.12f * slow);
        s.h = spot * 0.5f + gill * 0.12f + fine * 0.08f;
    }

    static void Lava(int x, int y, float u, float v, ref Spot s)
    {
        float gap, dx, dy, fine = Grain(Fine, x, y, 88), slow = Grain(Coarse, x, y, 37);
        int id;
        float near = Pebble(u + (fine - 0.5f) * 0.05f, v + (slow - 0.5f) * 0.08f, 4, 981, out gap, out id, out dx, out dy);
        float wide = 0.05f + 0.07f * slow, hot = Ease(wide, wide * 0.25f, gap), warm = Ease(0.34f, 0.04f, gap), tone = Hash(id, 0, 982);
        s.Paint(Rgb(0.1f, 0.085f, 0.09f));
        s.Times(0.7f + tone * 0.6f + (fine - 0.5f) * 0.6f);
        s.Mix(Rgb(0.32f, 0.07f, 0.03f), warm * 0.7f);
        s.a = 0.7f + tone * 0.6f - warm * 0.4f;
        s.glow = Mathf.Clamp01(hot * (0.75f + slow * 0.4f) + warm * warm * 0.22f);
        s.h = Ease(0.02f, 0.26f, gap) * (0.6f + tone * 0.2f) + fine * 0.14f - near * 0.1f;
    }

    static void Board(int x, int y, float u, float v, ref Spot s)
    {
        const int N = 8;
        float cs = TS / (float)N, lx = (x + 0.5f) % cs, ly = (y + 0.5f) % cs, fine = Grain(Fine, x, y, 37);
        int cx = (int)(x / cs), cy = (int)(y / cs);
        // Two tracks a cell each way, broken here and there, and a pad where they cross.
        float track = 0f;
        for (int k = 0; k < 2; k++)
        {
            float at = cs * (0.3f + k * 0.4f);
            if (Hash(cx / 2, cy * 2 + k, 1001) > 0.35f) track = Mathf.Max(track, Ease(1.5f, 0.6f, Mathf.Abs(ly - at)));
            if (Hash(cx * 2 + k, cy / 2, 1002) > 0.45f) track = Mathf.Max(track, Ease(1.5f, 0.6f, Mathf.Abs(lx - at)));
        }
        float d = new Vector2(lx - cs * 0.3f, ly - cs * 0.7f).magnitude, pad = Hash(cx, cy, 1003) > 0.5f ? Ease(3.6f, 2.6f, d) : 0f, hole = pad * Ease(1.7f, 0.9f, d);
        s.Paint(Rgb(0.05f, 0.22f, 0.13f));
        s.Times(0.85f + (fine - 0.5f) * 0.4f);
        s.Mix(Rgb(0.2f, 0.5f, 0.27f), track * 0.75f);
        s.Mix(Rgb(0.92f, 0.7f, 0.34f), pad);
        s.Times(1f - hole * 0.85f);
        s.h = 0.3f + track * 0.12f + pad * 0.16f - hole * 0.3f;
        s.a = 0.85f + pad * 0.15f;
        // Pulses in some of the tracks.
        s.glow = track * (1f - pad) * (Hash(cx, cy, 1004) > 0.62f ? 0.8f : 0.05f);
        // Three chips, on two rows of legs.
        for (int k = 0; k < 3; k++)
        {
            float mx = (k == 0 ? 0.28f : k == 1 ? 0.72f : 0.62f) * TS, my = (k == 0 ? 0.3f : k == 1 ? 0.66f : 0.18f) * TS, w = k == 2 ? 11f : 17f, t = k == 1 ? 17f : 9f;
            float ox = Mathf.Abs(x + 0.5f - mx) - w, oy = Mathf.Abs(y + 0.5f - my) - t, o = Mathf.Max(ox, oy);
            if (o > 4f) continue;
            float body = Ease(0.7f, -0.7f, o), leg = o > 0f && ox < -1f && Frac((x + 0.5f - mx) / 5f) < 0.45f ? 1f : 0f;
            s.Mix(Rgb(0.8f, 0.8f, 0.82f), leg);
            s.Mix(Rgb(0.035f, 0.035f, 0.042f), body);
            s.Mix(Rgb(0.5f, 0.5f, 0.5f), body * Ease(1.6f, 0.6f, new Vector2(x + 0.5f - mx + w - 4f, y + 0.5f - my + t - 4f).magnitude) * 0.7f);
            s.h = Mathf.Lerp(s.h + leg * 0.15f, 0.8f, body);
            s.glow *= 1f - Mathf.Max(body, leg);
            s.a = Mathf.Lerp(s.a, 0.6f, body);
        }
        Seam(x, y, 1, 0.5f, ref s);
    }

    // ── Plate that has been out in the weather ───────────────────────────────

    static void Rusted(int x, int y, float u, float v, ref Spot s)
    {
        float tone, h, seam, fine = Grain(Fine, x, y, 48), slow = Grain(Coarse, x, y, 58);
        Plate(x, y, 3, true, 11, out tone, out h, out seam);
        // It starts at the joints and runs down from them.
        float run = Noise(u * 40f, v * 3f, 40, 3, 1021), eaten = Ease(0.36f, 0.62f, slow * 0.62f + fine * 0.22f + run * 0.2f + seam * 0.12f), flake = Ease(0.58f, 0.66f, fine + slow * 0.12f) * eaten;
        s.Paint(Rgb(0.34f, 0.29f, 0.27f));
        s.Times(tone * (0.85f + fine * 0.3f));
        s.Mix(Color.Lerp(Rgb(0.42f, 0.18f, 0.08f), Rgb(0.72f, 0.36f, 0.15f), Mathf.Clamp01(fine * 1.5f - 0.3f + (run - 0.5f) * 0.6f)), eaten);
        s.Mix(Rgb(0.2f, 0.09f, 0.06f), flake * 0.75f);
        s.Times(1f - seam * 0.5f);
        s.a = 2.2f - eaten * 1.7f; // the bare steel still shines a little
        s.h = h + eaten * (fine * 0.3f - 0.08f) - flake * 0.2f;
    }

    static void Verdigris(int x, int y, float u, float v, ref Spot s)
    {
        float tone, h, seam, fine = Grain(Fine, x, y, 15), slow = Grain(Coarse, x, y, 96);
        Plate(x, y, 3, true, 11, out tone, out h, out seam);
        float run = Noise(u * 32f, v * 2f, 32, 2, 1041), green = Ease(0.34f, 0.56f, slow * 0.6f + fine * 0.2f + run * 0.3f);
        s.Paint(Rgb(0.5f, 0.3f, 0.2f));
        s.Times(tone * (0.8f + fine * 0.3f));
        s.Mix(Color.Lerp(Rgb(0.24f, 0.5f, 0.42f), Rgb(0.52f, 0.78f, 0.67f), Mathf.Clamp01(run * 0.8f + fine * 0.6f - 0.2f)), green);
        s.Times(1f - seam * 0.45f);
        s.a = 1.7f - green * 1.1f;
        s.h = h + green * fine * 0.14f;
    }
}
