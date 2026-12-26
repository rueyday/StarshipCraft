using System.Collections.Generic;
using UnityEngine;

// All visual effects, generated in code — no textures or prefabs on disk.
public static partial class FX
{
    // ── Faction accent colors ────────────────────────────────────────────────

    public static Color Accent(Faction f)
    {
        switch (f)
        {
            case Faction.Player: return new Color(0.25f, 0.9f, 1f);   // cyan
            case Faction.Ally:   return new Color(0.35f, 1f, 0.55f);  // green
            default:             return new Color(1f, 0.3f, 0.25f);   // red
        }
    }

    // ── Procedural texture library ───────────────────────────────────────────
    // No image files ship with the project, so every surface map is baked the
    // first time a material asks for it and then cached forever. Two rules keep
    // the hand-tuned palette intact: albedo maps are near-WHITE multipliers
    // (Standard does _MainTex * _Color, so a mid-grey map would halve every
    // tint), and emission maps are pure black/white MASKS, so "accent * 2" means
    // what it always did — just concentrated where the glow belongs.

    public const string TexPlate   = "plate";    // hull panels with rivet rows
    public const string TexPanel   = "panel";    // finer panel grid, no rivets
    public const string TexArmor   = "armor";    // bevelled slab, scratched
    public const string TexGrate   = "grate";    // diamond tread plate
    public const string TexVent    = "vent";     // louvered fins, hot gaps
    public const string TexCircuit = "circuit";  // substrate + emissive traces
    public const string TexHazard  = "hazard";   // chevron warning stripes
    public const string TexBrushed = "brushed";  // anisotropic machined metal
    public const string TexWeave   = "weave";    // woven composite (Mk III)
    public const string TexCore    = "core";     // radial reactor face

    const int TS = 128; // 128² is plenty — density comes from tiling, not pixels

    class TexSet { public Texture2D albedo, normal, emis; }

    static readonly Dictionary<string, TexSet> texCache = new Dictionary<string, TexSet>();

    static TexSet Set(string key)
    {
        if (string.IsNullOrEmpty(key)) return null;
        TexSet s;
        if (texCache.TryGetValue(key, out s)) return s;
        s = Build(key);
        texCache[key] = s;
        return s;
    }

    static TexSet Build(string key)
    {
        switch (key)
        {
            case TexPlate:   return Plating(3, true, 11);
            case TexPanel:   return Plating(6, false, 23);
            case TexArmor:   return Armor(31);
            case TexGrate:   return Tread(5, 43);
            case TexVent:    return Vent(9, 57);
            case TexCircuit: return Circuit(67);
            case TexHazard:  return Hazard(79);
            case TexBrushed: return Brushed(91);
            case TexWeave:   return Weave(8, 103);
            case TexCore:    return Reactor(113);
            default:         return null;
        }
    }

    // ── Noise + map plumbing ─────────────────────────────────────────────────
    // Value noise on a wrapped lattice rather than Mathf.PerlinNoise, because
    // every map has to tile seamlessly when a material repeats it.

    static float Hash(int x, int y, int seed)
    {
        uint n = (uint)(x * 374761393 + y * 668265263 + seed * 1274126177);
        n = (n ^ (n >> 13)) * 1274126177u;
        return ((n ^ (n >> 16)) & 0x7fffffffu) / 2147483647f;
    }

    static int Wrap(int v, int m) { v %= m; return v < 0 ? v + m : v; }
    static float Frac(float v) => v - Mathf.Floor(v);

    static float Noise(float x, float y, int px, int py, int seed)
    {
        int xi = Mathf.FloorToInt(x), yi = Mathf.FloorToInt(y);
        float fx = x - xi, fy = y - yi;
        fx = fx * fx * (3f - 2f * fx);
        fy = fy * fy * (3f - 2f * fy);
        int x0 = Wrap(xi, px), x1 = Wrap(xi + 1, px);
        int y0 = Wrap(yi, py), y1 = Wrap(yi + 1, py);
        return Mathf.Lerp(
            Mathf.Lerp(Hash(x0, y0, seed), Hash(x1, y0, seed), fx),
            Mathf.Lerp(Hash(x0, y1, seed), Hash(x1, y1, seed), fx), fy);
    }

    // u,v in 0..1; period is the lattice size of the first octave, so the
    // result repeats exactly once across the texture.
    static float Fbm(float u, float v, int period, int octaves, int seed)
    {
        float sum = 0f, amp = 0.5f, norm = 0f;
        int p = period;
        for (int i = 0; i < octaves; i++)
        {
            sum  += Noise(u * p, v * p, p, p, seed + i * 71) * amp;
            norm += amp;
            amp  *= 0.5f;
            p    *= 2;
        }
        return sum / norm;
    }

    // Every set wants some mottling on top of its pattern, and evaluating fbm
    // per set per pixel was most of the bake cost. Bake two tileable fields
    // once instead and let each set read them at its own offset — the shift
    // decorrelates the sets for free and the wrap keeps them seamless.
    static float[] fineField, coarseField;

    static float[] Field(int period, int octaves, int seed)
    {
        var f = new float[TS * TS];
        for (int y = 0; y < TS; y++)
            for (int x = 0; x < TS; x++)
                f[y * TS + x] = Fbm(x / (float)TS, y / (float)TS, period, octaves, seed);
        return f;
    }

    static float[] Fine   { get { if (fineField == null) fineField = Field(12, 3, 5); return fineField; } }
    static float[] Coarse { get { if (coarseField == null) coarseField = Field(4, 2, 9); return coarseField; } }

    static float Grain(float[] f, int x, int y, int o) => f[Wrap(y + o * 3, TS) * TS + Wrap(x + o, TS)];

    static byte B(float v) => (byte)(Mathf.Clamp01(v) * 255f);
    static Color32 Gray(float v) => new Color32(B(v), B(v), B(v), 255);
    static Color32 Gray(float v, float gloss) => new Color32(B(v), B(v), B(v), B(gloss)); // only MatOf's materials read the gloss

    static Texture2D MakeTex(Color32[] px, bool linear)
    {
        var t = new Texture2D(TS, TS, TextureFormat.RGBA32, true, linear);
        t.SetPixels32(px);
        t.wrapMode   = TextureWrapMode.Repeat;
        t.filterMode = FilterMode.Trilinear; // mips + trilinear or hull seams crawl
        t.Apply(true, true);                 // drop the CPU copy, phones care
        return t;
    }

    // Height field to tangent-space normal. Written as plain RGB with a = 1,
    // which decodes correctly on both the DXT5nm and the RGB unpack paths the
    // Standard shader picks between per platform.
    static Texture2D NormalMap(float[] h, float strength)
    {
        var px = new Color32[TS * TS];
        for (int y = 0; y < TS; y++)
            for (int x = 0; x < TS; x++)
            {
                float l = h[y * TS + Wrap(x - 1, TS)], r = h[y * TS + Wrap(x + 1, TS)];
                float d = h[Wrap(y - 1, TS) * TS + x], u = h[Wrap(y + 1, TS) * TS + x];
                var n = new Vector3((l - r) * strength, (d - u) * strength, 1f).normalized;
                px[y * TS + x] = new Color32(B(n.x * 0.5f + 0.5f), B(n.y * 0.5f + 0.5f),
                                             B(n.z * 0.5f + 0.5f), 255);
            }
        return MakeTex(px, true);
    }

    static TexSet Finish(Color32[] alb, float[] hgt, Color32[] em, float bump)
    {
        var s = new TexSet();
        s.albedo = MakeTex(alb, false);
        s.normal = NormalMap(hgt, bump);
        if (em != null) s.emis = MakeTex(em, false);
        return s;
    }

    // ── The maps themselves ──────────────────────────────────────────────────

    // Hull plating: panels at slightly different tones and heights, recessed
    // seams between them, rivet domes set just inside each seam.
    static TexSet Plating(int cells, bool rivets, int seed)
    {
        var alb = new Color32[TS * TS];
        var hgt = new float[TS * TS];
        for (int y = 0; y < TS; y++)
            for (int x = 0; x < TS; x++)
            {
                float tone, h, seam;
                Plate(x, y, cells, rivets, seed, out tone, out h, out seam);
                alb[y * TS + x] = Gray(Mathf.Lerp(tone, 0.58f, seam), 1.75f - (1f - tone) * 5f - seam * 0.5f);
                hgt[y * TS + x] = Mathf.Lerp(h, 0f, seam);
            }
        return Finish(alb, hgt, null, 3.2f);
    }

    static void Plate(int x, int y, int cells, bool rivets, int seed, out float tone, out float h, out float seam)
    {
        float cs = TS / (float)cells;
        int cx = (int)(x / cs), cy = (int)(y / cs);
        float lx = x - cx * cs, ly = y - cy * cs;
        float bx = Mathf.Min(lx, cs - lx), by = Mathf.Min(ly, cs - ly);
        seam = Mathf.Clamp01(1.7f - Mathf.Min(bx, by));
        float panel = Hash(cx, cy, seed);
        float grain = Grain(Fine, x, y, cells);
        float grime = Grain(Coarse, x, y, cells + 1);

        tone = 0.99f - panel * 0.11f + (grain - 0.5f) * 0.09f
             - Mathf.Max(0f, grime - 0.58f) * 0.4f;
        h = 0.62f + panel * 0.1f;
        if (!rivets) return;
        float rs = cs * 0.25f, inset = 3.4f;
        bool vert  = bx < by;
        float band = vert ? bx : by;
        float along = vert ? ly : lx;
        float t = Mathf.Abs(Frac(along / rs + 0.5f) - 0.5f) * rs;
        float riv = Mathf.Clamp01(1.9f - Mathf.Sqrt((band - inset) * (band - inset) + t * t));
        tone += riv * 0.1f;
        h    += riv * 0.28f;
    }

    // Heavy armour slab: chamfered plate edges, gouges and scratches. Reads as
    // beaten metal rather than the flat charcoal cube it used to be.
    static TexSet Armor(int seed)
    {
        var alb = new Color32[TS * TS];
        var hgt = new float[TS * TS];
        float[] cf = Coarse;
        float cs = TS * 0.5f;
        for (int y = 0; y < TS; y++)
            for (int x = 0; x < TS; x++)
            {
                float u = x / (float)TS, v = y / (float)TS;
                int cx = (int)(x / cs), cy = (int)(y / cs);
                float lx = x - cx * cs, ly = y - cy * cs;
                float edge = Mathf.Min(Mathf.Min(lx, cs - lx), Mathf.Min(ly, cs - ly));
                float bevel = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(edge / 7f));
                float dent  = Grain(cf, x, y, 3);
                // Scratches have to be STRETCHED to read as scratches — isotropic
                // ridged noise just looks like speckle from two metres away.
                float sa = Mathf.Pow(Mathf.Clamp01(1f - Mathf.Abs(
                    Noise(u * 56f, v * 7f, 56, 7, seed + 3) * 2f - 1f)), 14f);
                float sb = Mathf.Pow(Mathf.Clamp01(1f - Mathf.Abs(
                    Noise(u * 6f, v * 48f, 6, 48, seed + 5) * 2f - 1f)), 16f);
                float scratch = Mathf.Max(sa, sb * 0.7f);
                float plate = Hash(cx, cy, seed + 7);

                float h = bevel * (0.55f + plate * 0.12f) - (dent - 0.5f) * 0.14f + scratch * 0.05f;
                float tone = 0.95f - (1f - bevel) * 0.22f - Mathf.Max(0f, dent - 0.55f) * 0.3f
                           + scratch * 0.15f;
                alb[y * TS + x] = Gray(tone, 1.6f - Mathf.Max(0f, dent - 0.4f) * 2f - (1f - bevel) * 0.5f + scratch * 0.4f - 0.4f);
                hgt[y * TS + x] = h;
            }
        return Finish(alb, hgt, null, 2.6f);
    }

    // Diamond tread plate — raised lozenges on a lattice, the classic "walkable
    // industrial metal" cue.
    static TexSet Tread(int n, int seed)
    {
        var alb = new Color32[TS * TS];
        var hgt = new float[TS * TS];
        float[] gf = Fine;
        for (int y = 0; y < TS; y++)
            for (int x = 0; x < TS; x++)
            {
                float u = x / (float)TS, v = y / (float)TS;
                float a = Frac(u * n + v * n), b = Frac(u * n - v * n);
                float d = Mathf.Abs(a - 0.5f) + Mathf.Abs(b - 0.5f);
                // Keep flat metal between the lozenges — packed edge to edge they
                // stop reading as raised studs and turn into a checkerboard.
                float dia = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((0.36f - d) / 0.1f));
                float grain = Grain(gf, x, y, 11);
                alb[y * TS + x] = Gray(0.78f + dia * 0.2f + (grain - 0.5f) * 0.08f, 0.55f + dia * 0.45f);
                hgt[y * TS + x] = dia * 0.6f + grain * 0.06f;
            }
        return Finish(alb, hgt, null, 5f);
    }

    // Louvered engine housing: fins across v with recessed slots between them,
    // and an emission mask so only the slots glow with the exhaust colour.
    static TexSet Vent(int fins, int seed)
    {
        var alb = new Color32[TS * TS];
        var hgt = new float[TS * TS];
        var em  = new Color32[TS * TS];
        float[] gf = Fine;
        for (int y = 0; y < TS; y++)
            for (int x = 0; x < TS; x++)
            {
                float u = x / (float)TS, v = y / (float)TS;
                float f = Frac(v * fins);
                int fi = (int)(v * fins);
                float lip = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((f - 0.2f) / 0.2f));
                float gap = Mathf.Clamp01((0.15f - f) / 0.15f);
                float grain = Grain(gf, x, y, 23);
                float rail = Mathf.Clamp01((Mathf.Abs(u - 0.5f) - 0.41f) / 0.05f);

                float tone = 0.97f - gap * 0.6f + (grain - 0.5f) * 0.08f;
                float h    = 0.18f + lip * 0.55f - gap * 0.16f;
                alb[y * TS + x] = Gray(Mathf.Lerp(tone, 0.9f, rail));
                hgt[y * TS + x] = Mathf.Lerp(h, 0.78f, rail);
                em[y * TS + x]  = Gray(gap * (1f - rail) * (Hash(fi, 0, seed) > 0.3f ? 1f : 0.3f));
            }
        return Finish(alb, hgt, em, 3.4f);
    }

    // Circuit board: mottled substrate, broken orthogonal traces, solder pads.
    // The emission mask is the traces alone, so a modest accent tint reads as
    // live electronics instead of a glowing brick.
    static TexSet Circuit(int seed)
    {
        const int cells = 8;
        var alb = new Color32[TS * TS];
        var hgt = new float[TS * TS];
        var em  = new Color32[TS * TS];
        float[] gf = Fine;
        float cs = TS / (float)cells;
        for (int y = 0; y < TS; y++)
            for (int x = 0; x < TS; x++)
            {
                int cx = (int)(x / cs), cy = (int)(y / cs);
                float lx = x - cx * cs, ly = y - cy * cs;
                float trace = 0f;
                if (Hash(cx, cy, seed) > 0.45f)
                    trace = Mathf.Max(trace, Mathf.Clamp01(1.7f - Mathf.Abs(lx - cs * 0.5f)));
                if (Hash(cx, cy, seed + 1) > 0.5f)
                    trace = Mathf.Max(trace, Mathf.Clamp01(1.7f - Mathf.Abs(ly - cs * 0.5f)));
                if (Hash(cx, cy, seed + 2) > 0.72f)
                    trace = Mathf.Max(trace, Mathf.Clamp01(cs * 0.17f -
                        Vector2.Distance(new Vector2(lx, ly), Vector2.one * cs * 0.5f)));

                float grain = Grain(gf, x, y, 37);
                float tone  = 0.82f + (grain - 0.5f) * 0.12f;
                alb[y * TS + x] = Gray(Mathf.Lerp(tone, 1f, trace));
                hgt[y * TS + x] = trace * 0.45f + grain * 0.08f;
                em[y * TS + x]  = Gray(trace * (Hash(cx, cy, seed + 3) > 0.35f ? 1f : 0.1f));
            }
        return Finish(alb, hgt, em, 3f);
    }

    // Chevron hazard stripes over coarse plating, with a thin emissive lip on
    // each stripe edge — ordnance should look like it wants respect.
    static TexSet Hazard(int seed)
    {
        var alb = new Color32[TS * TS];
        var hgt = new float[TS * TS];
        var em  = new Color32[TS * TS];
        float[] gf = Fine, cf = Coarse;
        for (int y = 0; y < TS; y++)
            for (int x = 0; x < TS; x++)
            {
                float u = x / (float)TS, v = y / (float)TS;
                float s = Frac((u + v) * 4f);              // integer multiple keeps it tiling
                float stripe = s < 0.5f ? 1f : 0f;
                float lip = Mathf.Clamp01(1f - Mathf.Abs(s - 0.5f) * 24f)
                          + Mathf.Clamp01(1f - Mathf.Min(s, 1f - s) * 24f);
                float grain = Grain(gf, x, y, 41);
                float wear  = Mathf.Max(0f, Grain(cf, x, y, 17) - 0.55f) * 1.4f;

                float tone = (stripe > 0.5f ? 0.62f : 0.98f) + (grain - 0.5f) * 0.1f;
                tone = Mathf.Lerp(tone, 0.85f, wear);      // paint scuffed back to metal
                alb[y * TS + x] = Gray(tone);
                hgt[y * TS + x] = 0.3f + stripe * 0.06f + grain * 0.1f;
                em[y * TS + x]  = Gray(Mathf.Clamp01(lip) * (1f - wear));
            }
        return Finish(alb, hgt, em, 3f);
    }

    // Brushed metal: noise stretched hard along u, so highlights smear the way
    // they do on a machined barrel.
    static TexSet Brushed(int seed)
    {
        var alb = new Color32[TS * TS];
        var hgt = new float[TS * TS];
        for (int y = 0; y < TS; y++)
            for (int x = 0; x < TS; x++)
            {
                float u = x / (float)TS, v = y / (float)TS;
                float fine = Noise(u * 112f, v * 5f, 112, 5, seed);
                float mid  = Noise(u * 40f, v * 3f, 40, 3, seed + 11);
                float streak = fine * 0.65f + mid * 0.35f;
                float step = Mathf.Abs(Frac(v * 4f) - 0.5f) < 0.03f ? 1f : 0f; // turned rings
                float tone = 0.9f + (streak - 0.5f) * 0.22f - step * 0.15f;
                alb[y * TS + x] = Gray(tone);
                hgt[y * TS + x] = streak * 0.3f - step * 0.35f;
            }
        return Finish(alb, hgt, null, 2.6f);
    }

    // Woven composite for Mk III hardware: a basket weave of half-round
    // threads. The normal map does all the work here.
    static TexSet Weave(int n, int seed)
    {
        var alb = new Color32[TS * TS];
        var hgt = new float[TS * TS];
        float[] gf = Fine;
        for (int y = 0; y < TS; y++)
            for (int x = 0; x < TS; x++)
            {
                float u = x / (float)TS, v = y / (float)TS;
                int cu = (int)(u * n), cv = (int)(v * n);
                float tu = Frac(u * n), tv = Frac(v * n);
                bool warp = ((cu + cv) & 1) == 0;
                float dome = warp ? Mathf.Sin(tv * Mathf.PI) : Mathf.Sin(tu * Mathf.PI);
                float gap  = warp ? Mathf.Sin(tu * Mathf.PI) : Mathf.Sin(tv * Mathf.PI);
                float grain = Grain(gf, x, y, 53);
                alb[y * TS + x] = Gray(0.78f + dome * 0.2f + (grain - 0.5f) * 0.06f, 0.75f + dome * 0.25f);
                hgt[y * TS + x] = dome * 0.5f + gap * 0.12f;
            }
        return Finish(alb, hgt, null, 3.2f);
    }

    // Reactor face: a recessed window of concentric rings and spokes inside a
    // machined housing. Not tileable by design — cores are drawn at tile 1, so
    // each face gets exactly one reactor.
    static TexSet Reactor(int seed)
    {
        var alb = new Color32[TS * TS];
        var hgt = new float[TS * TS];
        var em  = new Color32[TS * TS];
        float[] gf = Fine;
        for (int y = 0; y < TS; y++)
            for (int x = 0; x < TS; x++)
            {
                float u = x / (float)TS, v = y / (float)TS;
                Vector2 p = new Vector2(u - 0.5f, v - 0.5f);
                float r = p.magnitude * 2f;
                float ang = Mathf.Atan2(p.y, p.x) / (Mathf.PI * 2f) + 0.5f;
                float window = Mathf.Clamp01((0.78f - r) / 0.07f);
                float ring = Mathf.Clamp01(1f - Mathf.Abs(Frac(r * 4f) - 0.5f) * 5f);
                float spoke = Mathf.Clamp01(1f - Mathf.Abs(Frac(ang * 8f) - 0.5f) * 7f);
                float hub = Mathf.Clamp01((0.16f - r) / 0.1f);
                float bolt = Mathf.Clamp01(1.8f - Mathf.Abs(r - 0.92f) * TS * 0.12f
                           - Mathf.Abs(Frac(ang * 8f + 0.5f) - 0.5f) * 20f);
                float grain = Grain(gf, x, y, 61);

                float glow = Mathf.Clamp01(Mathf.Max(hub, window * Mathf.Max(ring * 0.85f, spoke * 0.5f)));
                float tone = Mathf.Lerp(0.95f + (grain - 0.5f) * 0.08f, 0.35f, window);
                alb[y * TS + x] = Gray(Mathf.Clamp01(tone + glow * 0.65f + bolt * 0.12f));
                hgt[y * TS + x] = Mathf.Lerp(0.6f + bolt * 0.3f, 0.12f + ring * 0.1f, window);
                em[y * TS + x]  = Gray(glow);
            }
        return Finish(alb, hgt, em, 3f);
    }

    // ── Materials ────────────────────────────────────────────────────────────

    static readonly Dictionary<string, Material> matCache = new Dictionary<string, Material>();

    // No bloom or HDR here: a glow brighter than white just clips every channel
    // and loses its colour, so a violet exhaust and a cyan lamp both come out as
    // the same flat white disc. Cap it by its strongest channel instead.
    static Color Glowing(Color e, float cap)
    {
        float m = e.maxColorComponent;
        return m > cap ? e * (cap / m) : e;
    }

    // What the metal reflects. Hulls are nearly all metal, and metal with
    // nothing to mirror is black: the editor quietly bakes a sky for it, a
    // built game has none. So: a dim blue void, a bright patch where the star
    // is and a cool rim light opposite.
    public static Cubemap Reflections(Vector3 toStar)
    {
        const int N = 32;
        var cube = new Cubemap(N, TextureFormat.RGBA32, true) { name = "Reflections" };
        Vector3 rim = new Vector3(-toStar.x, 0.25f, -toStar.z).normalized;
        var px = new Color[N * N];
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
                    Color c = Color.Lerp(new Color(0.1f, 0.12f, 0.17f), new Color(0.42f, 0.5f, 0.64f), d.y * 0.5f + 0.5f);
                    c += new Color(1f, 0.94f, 0.82f) * (0.75f * Mathf.Pow(Mathf.Clamp01(Vector3.Dot(d, toStar)), 6f));
                    c += new Color(0.35f, 0.6f, 0.9f) * (0.35f * Mathf.Pow(Mathf.Clamp01(Vector3.Dot(d, rim)), 4f));
                    c.a = 1f;
                    px[y * N + x] = c;
                }
            cube.SetPixels(px, (CubemapFace)f);
        }
        cube.Apply(true);
        return cube;
    }

    public static Material Standard(Color color, Color emission, float metallic = 0.6f, float smooth = 0.65f)
    {
        emission = Glowing(emission, 1.1f);
        string key = $"{color}|{emission}|{metallic}|{smooth}";
        if (matCache.TryGetValue(key, out var m)) return m;

        m = new Material(Shader.Find("Standard"));
        m.color = color;
        m.SetFloat("_Metallic", metallic);
        m.SetFloat("_Glossiness", smooth);
        if (emission.maxColorComponent > 0f)
        {
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", emission);
        }
        matCache[key] = m;
        return m;
    }

    // Textured sibling of Standard — same tint/emission language, plus albedo,
    // normal and (where the set has one) emission maps from the library above.
    // tile repeats the maps across the mesh's 0..1-per-face UVs; Standard runs
    // bump and emission off _MainTex_ST, so one scale covers all three.
    public static Material Standard(Color color, Color emission, float metallic, float smooth,
                                    string texKey, float tile = 1f)
    {
        emission = Glowing(emission, 1.9f); // the mask dims most of it again
        string key = $"{color}|{emission}|{metallic}|{smooth}|{texKey}|{tile}";
        if (matCache.TryGetValue(key, out var m)) return m;

        var set = Set(texKey);
        if (set == null) return Standard(color, emission, metallic, smooth);

        m = new Material(Shader.Find("Standard"));
        m.color = color;
        m.SetFloat("_Metallic", metallic);
        m.SetFloat("_Glossiness", smooth);
        m.SetTexture("_MainTex", set.albedo);
        m.SetTextureScale("_MainTex", new Vector2(tile, tile));
        if (set.normal != null)
        {
            m.EnableKeyword("_NORMALMAP");
            m.SetTexture("_BumpMap", set.normal);
            m.SetFloat("_BumpScale", 1f);
        }
        if (set.emis != null) m.SetTexture("_EmissionMap", set.emis);
        if (emission.maxColorComponent > 0f)
        {
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", emission);
        }
        matCache[key] = m;
        return m;
    }

    // Mk III hardware reads as exotic: violet-gold trim over the faction tint,
    // so you can tell a veteran's ship from a rookie's at a glance.
    static readonly Color Mk3Trim = new Color(1f, 0.72f, 0.25f);

    public static Material BlockMat(Faction f, BlockDef d)
    {
        if (d.mat > 0) return MatOf(d.mat, d.type == BlockType.Armor);
        Color a = Accent(f);
        Color hi = Color.Lerp(a, Mk3Trim, 0.65f);
        bool mk2 = d.mk == 2;
        bool mk3 = d.mk >= 3;
        // Every tier gets its own SURFACE, not just its own tint: a Mk I plate
        // is scratched steel, a Mk III is woven composite. Where the texture
        // carries an emission mask the accent strength is scaled up, because the
        // glow now covers a slot or a trace instead of the whole cube.
        switch (d.type)
        {
            case BlockType.Core:
                return mk3 ? Standard(Color.Lerp(a, Color.white, 0.45f), hi * 3.4f, 0.25f, 0.92f, TexCore)
                     : mk2 ? Standard(Color.Lerp(a, Color.white, 0.36f), a * 3.1f, 0.22f, 0.9f, TexCore)
                           : Standard(Color.Lerp(a, Color.white, 0.3f), a * 2.7f, 0.2f, 0.9f, TexCore);
            case BlockType.Armor:
                return mk3 ? Standard(new Color(0.24f, 0.2f, 0.14f), hi * 0.3f, 0.95f, 0.65f, TexWeave, 1.5f)
                     : mk2 ? Standard(new Color(0.2f, 0.19f, 0.16f), a * 0.12f, 0.9f, 0.55f, TexGrate)
                           // Near-black, but NOT black: Standard only compiles the
                           // _EMISSION keyword when emission is non-zero, and
                           // Ship.RefreshArmorGlow drives _EmissionColor through a
                           // property block. A pure-black emission here made armor
                           // mode silently fail to glow on Mk I plates.
                           : Standard(new Color(0.15f, 0.15f, 0.15f),
                                      new Color(0.02f, 0.02f, 0.02f), 0.85f, 0.4f, TexArmor);
            case BlockType.Thruster:
                return mk3 ? Standard(new Color(0.24f, 0.22f, 0.3f), new Color(0.75f, 0.5f, 1f) * 2.4f, 0.85f, 0.85f, TexVent, 2f)
                     : mk2 ? Standard(new Color(0.22f, 0.23f, 0.28f), new Color(0.4f, 0.7f, 1f) * 1.6f, 0.8f, 0.8f, TexVent, 1.5f)
                           : Standard(new Color(0.16f, 0.16f, 0.19f), new Color(1f, 0.45f, 0.1f) * 1.2f, 0.6f, 0.65f, TexVent);
            case BlockType.Steering:
                return mk3 ? Standard(new Color(0.3f, 0.3f, 0.38f), hi * 3.2f, 0.75f, 0.85f, TexCircuit, 2f)
                     : mk2 ? Standard(new Color(0.26f, 0.28f, 0.34f), a * 2.6f, 0.7f, 0.8f, TexCircuit, 1.5f)
                           : Standard(new Color(0.2f, 0.22f, 0.26f), a * 1.8f, 0.6f, 0.65f, TexCircuit);
            case BlockType.Gun:
                return mk3 ? Standard(new Color(0.2f, 0.18f, 0.24f), hi * 0.85f, 0.95f, 0.9f, TexBrushed, 2f)
                     : mk2 ? Standard(new Color(0.18f, 0.17f, 0.22f), a * 0.6f, 0.9f, 0.85f, TexBrushed)
                           : Standard(new Color(0.14f, 0.14f, 0.17f), a * 1.1f, 0.8f, 0.75f, TexHazard);
            case BlockType.Cannon: // heavier, darker receiver than the gun
                return mk3 ? Standard(new Color(0.16f, 0.14f, 0.2f), hi * 0.9f, 0.95f, 0.85f, TexArmor, 1.5f)
                     : mk2 ? Standard(new Color(0.14f, 0.14f, 0.17f), a * 0.5f, 0.92f, 0.8f, TexArmor)
                           : Standard(new Color(0.12f, 0.12f, 0.14f), a * 0.9f, 0.85f, 0.7f, TexHazard);
            case BlockType.Shield: // lit traces: the bubble's emitter electronics
                return mk3 ? Standard(new Color(0.28f, 0.32f, 0.42f), hi * 3.4f, 0.7f, 0.9f, TexCircuit, 2f)
                     : mk2 ? Standard(new Color(0.24f, 0.28f, 0.36f), a * 2.8f, 0.65f, 0.85f, TexCircuit, 1.5f)
                           : Standard(new Color(0.2f, 0.24f, 0.3f), a * 2f, 0.6f, 0.75f, TexCircuit);
            case BlockType.Missile: // a pale pod, so it never reads as a gun
                return mk3 ? Standard(new Color(0.46f, 0.46f, 0.52f), hi * 0.5f, 0.6f, 0.75f, TexPanel, 1.5f)
                     : mk2 ? Standard(new Color(0.42f, 0.44f, 0.48f), a * 0.35f, 0.6f, 0.7f, TexPanel)
                           : Standard(new Color(0.36f, 0.37f, 0.4f), a * 0.25f, 0.55f, 0.6f, TexPlate);
            case BlockType.Laser: // dark housings lit in the tool's own colour
            case BlockType.Web:
            case BlockType.Tether:
            case BlockType.Pulse:
            {
                Color own = Gear.Tint((Gear.Kind)(d.type - BlockType.Laser));
                return mk3 ? Standard(new Color(0.24f, 0.24f, 0.3f), own * 1.1f, 0.85f, 0.85f, TexCircuit, 1.5f)
                     : mk2 ? Standard(new Color(0.2f, 0.21f, 0.25f), own * 0.8f, 0.8f, 0.78f, TexCircuit)
                           : Standard(new Color(0.16f, 0.17f, 0.2f), own * 0.5f, 0.7f, 0.68f, TexCircuit);
            }
            case BlockType.Heat: // gold leaf over ribs
                return mk3 ? Standard(new Color(0.85f, 0.58f, 0.2f), new Color(1f, 0.6f, 0.2f) * 0.12f, 0.95f, 0.86f, TexPanel, 2f)
                     : mk2 ? Standard(new Color(0.76f, 0.5f, 0.17f), new Color(1f, 0.55f, 0.15f) * 0.08f, 0.93f, 0.8f, TexPanel)
                           : Standard(new Color(0.62f, 0.4f, 0.15f), new Color(1f, 0.5f, 0.12f) * 0.05f, 0.9f, 0.7f, TexPanel);
            case BlockType.Reactor: // a second reactor face, run hot and amber
                return mk3 ? Standard(new Color(0.34f, 0.26f, 0.2f), new Color(1f, 0.6f, 0.2f) * 3.4f, 0.3f, 0.9f, TexCore)
                     : mk2 ? Standard(new Color(0.3f, 0.24f, 0.18f), new Color(1f, 0.55f, 0.15f) * 2.8f, 0.3f, 0.85f, TexCore)
                           : Standard(new Color(0.26f, 0.22f, 0.18f), new Color(1f, 0.5f, 0.12f) * 2.2f, 0.3f, 0.8f, TexCore);
            case BlockType.Turret: // gunmetal
                return mk3 ? Standard(new Color(0.34f, 0.32f, 0.38f), hi * 0.4f, 0.88f, 0.8f, TexArmor)
                     : mk2 ? Standard(new Color(0.3f, 0.3f, 0.34f), a * 0.2f, 0.85f, 0.72f, TexArmor)
                           : Standard(new Color(0.25f, 0.26f, 0.29f), a * 0.1f, 0.8f, 0.62f, TexPlate);
            case BlockType.Hangar:
                return Standard(new Color(0.27f, 0.31f, 0.38f), a * (0.08f + 0.05f * d.mk), 0.75f, 0.65f, TexPanel, mk3 ? 2f : 1f);
            case BlockType.Landing: // worn steel
                return mk3 ? Standard(new Color(0.33f, 0.32f, 0.38f), hi * 0.06f, 0.88f, 0.76f, TexArmor)
                     : mk2 ? Standard(new Color(0.33f, 0.36f, 0.41f), a * 0.12f, 0.84f, 0.68f, TexPanel)
                           : Standard(new Color(0.27f, 0.29f, 0.32f), a * 0.06f, 0.75f, 0.58f, TexPlate);
            case BlockType.Drive: // scorched, and glowing where it is hottest
                return mk3 ? Standard(new Color(0.3f, 0.26f, 0.36f), hi * 0.5f, 0.9f, 0.75f, TexVent)
                     : mk2 ? Standard(new Color(0.26f, 0.28f, 0.34f), a * 0.35f, 0.85f, 0.7f, TexVent)
                           : Standard(new Color(0.24f, 0.22f, 0.22f), new Color(1f, 0.45f, 0.12f) * 0.3f, 0.8f, 0.6f, TexVent);
            default: // Hull
                return mk3 ? Standard(new Color(0.5f, 0.52f, 0.62f), hi * 0.22f, 0.9f, 0.85f, TexPanel, 2f)
                     : mk2 ? Standard(new Color(0.42f, 0.46f, 0.55f), a * 0.15f, 0.85f, 0.8f, TexPanel)
                           : Standard(new Color(0.3f, 0.33f, 0.4f), a * 0.07f, 0.75f, 0.7f, TexPlate);
        }
    }

    public static Material Ghost(Color c)
    {
        var m = new Material(Shader.Find("Standard"));
        m.SetFloat("_Mode", 3f); // transparent
        m.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
        m.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        m.SetInt("_ZWrite", 0);
        m.DisableKeyword("_ALPHATEST_ON");
        m.EnableKeyword("_ALPHABLEND_ON");
        m.renderQueue = 3000;
        m.color = c;
        return m;
    }

    // A browser compiles a shader the first time something is drawn with it, and
    // the game stands still meanwhile: the first shots fired over a planet cost a
    // new pilot most of a second. Draw one of everything behind the loading page
    // instead, unseen. Drivers remember it, so later visits pay next to nothing.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void WarmUp()
    {
        if (!Web.Active) return;
        Rehearse();
        // The studio's lamps are a look of their own: one sheet of pictures for it.
        foreach (var part in new[] { BlockType.Hull, BlockType.Thruster, BlockType.Steering, BlockType.Gun }) ShipPicture.Block(new BlockDef(part, 1));
        for (int m = 1; m < Mats.Count; m += 6) ShipPicture.Block(new BlockDef(BlockType.Hull, 1, m, Shape.Cube, 0));
    }

    public static void Rehearse()
    {
        bool fog = RenderSettings.fog;
        var mode = RenderSettings.fogMode;
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Exponential; // as Weather sets it
        var root = new GameObject("Rehearsal").transform;
        var looks = new List<Material>(Resources.LoadAll<Material>("Variants"));
        int kept = looks.Count;
        foreach (var name in new[] { "World", "Liquid", "Giant", "Glow", "Gate", "SunFilm", "Mirror", "Glass", "Marker", "EntryCloud", "Warp" })
            looks.Add(new Material(Shader.Find("StarshipCraft/" + name)));
        // One row by daylight, one by the light of four shots: the nearest are
        // drawn as a pass each, the rest go in with the daylight.
        for (int i = 0; i < looks.Count * 2; i++)
        {
            var t = GameObject.CreatePrimitive(PrimitiveType.Cube).transform;
            t.SetParent(root, false);
            t.localPosition = new Vector3(i / 2 * 2f, i % 2 * 60f, 20f);
            t.GetComponent<Renderer>().sharedMaterial = looks[i / 2];
        }
        for (int i = 0; i < 5; i++)
        {
            var l = new GameObject("Light").AddComponent<Light>();
            l.transform.SetParent(root, false);
            l.transform.localPosition = new Vector3(i * 3f, 60f, 15f);
            l.type = i == 0 ? LightType.Directional : LightType.Point;
            if (i > 0) l.range = 40f;
        }
        var cam = new GameObject("Eye").AddComponent<Camera>();
        cam.transform.SetParent(root, false);
        cam.transform.localPosition = new Vector3(looks.Count, 30f, 0f);
        cam.orthographic = true;
        cam.orthographicSize = 50f;
        cam.depthTextureMode = DepthTextureMode.Depth;
        cam.targetTexture = RenderTexture.GetTemporary(64, 64, 24);
        cam.Render();
        RenderSettings.fog = false; // space and the shipyard's pictures have none, which is a shader of its own
        cam.Render();
        RenderTexture.ReleaseTemporary(cam.targetTexture);
        cam.targetTexture = null;
        Object.DestroyImmediate(root.gameObject);
        for (int i = kept; i < looks.Count; i++) Object.DestroyImmediate(looks[i]);
        RenderSettings.fog = fog;
        RenderSettings.fogMode = mode;
    }

    // Soft radial dot used by every particle system and trail.
    static Texture2D dotTex;
    static Texture2D DotTex()
    {
        if (dotTex != null) return dotTex;
        const int s = 64;
        dotTex = new Texture2D(s, s, TextureFormat.RGBA32, false);
        for (int y = 0; y < s; y++)
            for (int x = 0; x < s; x++)
            {
                float d = Vector2.Distance(new Vector2(x, y), Vector2.one * (s - 1) * 0.5f) / (s * 0.5f);
                float a = Mathf.Clamp01(1f - d);
                dotTex.SetPixel(x, y, new Color(1f, 1f, 1f, a * a));
            }
        dotTex.Apply();
        return dotTex;
    }

    static Material particleMat;
    public static Material ParticleMat()
    {
        if (particleMat != null) return particleMat;
        particleMat = new Material(Shader.Find("Particles/Standard Unlit"));
        particleMat.SetTexture("_MainTex", DotTex());
        particleMat.SetFloat("_Mode", 4f); // additive
        particleMat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
        particleMat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.One);
        particleMat.SetInt("_ZWrite", 0);
        particleMat.EnableKeyword("_ALPHABLEND_ON");
        particleMat.renderQueue = 3000;
        return particleMat;
    }

    // Same additive setup, one material per sprite variant. A hard radial dot
    // is right for sparks and embers but wrong for a 90 m cloud bank, which
    // wants a shape with some structure in it.
    static readonly Dictionary<string, Material> sprMatCache = new Dictionary<string, Material>();

    public static Material ParticleMat(string texKey)
    {
        Material m;
        if (sprMatCache.TryGetValue(texKey, out m)) return m;

        m = new Material(Shader.Find("Particles/Standard Unlit"));
        m.SetTexture("_MainTex", Sprite(texKey));
        m.SetFloat("_Mode", 4f); // additive
        m.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
        m.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.One);
        m.SetInt("_ZWrite", 0);
        m.EnableKeyword("_ALPHABLEND_ON");
        m.renderQueue = 3000;
        sprMatCache[texKey] = m;
        return m;
    }

    // Smoke hides what is behind it, so it blends instead of adding.
    static Material smokeMat;
    public static Material SmokeMat()
    {
        if (smokeMat != null) return smokeMat;
        smokeMat = new Material(ParticleMat(SprPuff)) { name = "Smoke" };
        smokeMat.SetFloat("_Mode", 2f);
        smokeMat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        smokeMat.renderQueue = 2990; // fire shines through it
        return smokeMat;
    }

    // Sprites for the particle variants. Alpha-only shapes (white RGB) so the
    // system's own start colour still decides the tint.
    public const string SprPuff = "puff";  // fluffy fbm blob — clouds, dust
    public const string SprHaze = "haze";  // wide soft falloff — nebula, aurora

    static readonly Dictionary<string, Texture2D> sprCache = new Dictionary<string, Texture2D>();

    public static Texture2D Sprite(string key)
    {
        Texture2D t;
        if (sprCache.TryGetValue(key, out t)) return t;

        const int s = 128;
        var px = new Color32[s * s];
        for (int y = 0; y < s; y++)
            for (int x = 0; x < s; x++)
            {
                float u = (x + 0.5f) / s, v = (y + 0.5f) / s;
                float d = Mathf.Clamp01(Vector2.Distance(new Vector2(u, v), Vector2.one * 0.5f) * 2f);
                float a;
                if (key == SprPuff)
                {
                    a = Mathf.Clamp01(1f - d);
                    a = a * a * (0.3f + 1.1f * Grain(Coarse, x, y, 5));
                }
                else // haze
                {
                    a = Mathf.Pow(1f - d, 2.5f) * (0.45f + 0.8f * Grain(Coarse, x, y, 29));
                }
                px[y * s + x] = new Color32(255, 255, 255, B(a));
            }

        t = new Texture2D(s, s, TextureFormat.RGBA32, true, false);
        t.SetPixels32(px);
        t.wrapMode   = TextureWrapMode.Clamp;
        t.filterMode = FilterMode.Trilinear;
        t.Apply(true, true);
        sprCache[key] = t;
        return t;
    }

    // ── Particle systems ─────────────────────────────────────────────────────

    static ParticleSystem NewSystem(string name, Transform parent, Vector3 localPos)
        => NewSystem(name, parent, localPos, ParticleMat());

    static ParticleSystem NewSystem(string name, Transform parent, Vector3 localPos, Material mat)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        var ps = go.AddComponent<ParticleSystem>();
        go.GetComponent<ParticleSystemRenderer>().material = mat;
        var em = ps.emission; em.enabled = false;
        return ps;
    }

    // Continuous engine plume behind a thruster block. Rate driven by Ship.
    // A light too bright to look at: a flare, or a missile's motor.
    public static ParticleSystem Burning(Transform parent, Vector3 localPos, Color tint, float size)
    {
        var ps = NewSystem("Burning", parent, localPos);
        var main = ps.main;
        main.startLifetime   = 0.09f;
        main.startSpeed      = 0f;
        main.startSize       = new ParticleSystem.MinMaxCurve(size * 0.6f, size * 1.4f); // it flickers
        main.startColor      = new ParticleSystem.MinMaxGradient(tint, Color.white);
        main.simulationSpace = ParticleSystemSimulationSpace.Local;
        main.maxParticles    = 12;
        var shape = ps.shape;
        shape.enabled = false;
        var em = ps.emission;
        em.enabled = true;
        em.rateOverTime = 45f;
        return ps;
    }

    public static ParticleSystem EngineFlame(Transform parent, Vector3 localPos, Color tint)
    {
        var ps = NewSystem("Flame", parent, localPos);
        ps.transform.localRotation = Quaternion.LookRotation(Vector3.back);

        var main = ps.main;
        main.startLifetime   = new ParticleSystem.MinMaxCurve(0.25f, 0.45f);
        main.startSpeed      = new ParticleSystem.MinMaxCurve(7f, 13f);
        main.startSize       = new ParticleSystem.MinMaxCurve(0.4f, 0.85f);
        main.startColor      = new ParticleSystem.MinMaxGradient(tint, new Color(1f, 0.55f, 0.1f));
        // Rides with the ship: left behind in the world, a plume at 60 m/s is
        // a scatter of loose dots, not a flame.
        main.simulationSpace = ParticleSystemSimulationSpace.Local;
        main.maxParticles    = 200;

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle     = 8f;
        shape.radius    = 0.12f;

        var col = ps.colorOverLifetime;
        col.enabled = true;
        var g = new Gradient();
        g.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(1f, 0.4f, 0.05f), 0.6f) },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
        col.color = g;

        var size = ps.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0.1f));

        var em = ps.emission;
        em.enabled = true;
        em.rateOverTime = 0f;
        return ps;
    }

    // Turbo speed streaks: stretched motes rushing past the camera. Lives on
    // the camera in local space, so the field turns with the view; the rate
    // is driven by GameManager (zero unless turbo is burning).
    public static ParticleSystem SpeedStreaks(Transform cam)
    {
        var ps = NewSystem("SpeedStreaks", cam, new Vector3(0f, 0f, 34f));
        var main = ps.main;
        main.startLifetime   = new ParticleSystem.MinMaxCurve(0.3f, 0.5f);
        main.startSpeed      = new ParticleSystem.MinMaxCurve(-140f, -190f); // toward the camera
        main.startSize       = new ParticleSystem.MinMaxCurve(0.05f, 0.12f);
        main.startColor      = new ParticleSystem.MinMaxGradient(
            new Color(0.75f, 0.95f, 1f, 0.55f), new Color(1f, 1f, 1f, 0.35f));
        main.simulationSpace = ParticleSystemSimulationSpace.Local;
        main.maxParticles    = 300;

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale     = new Vector3(44f, 28f, 20f);

        var col = ps.colorOverLifetime;
        col.enabled = true;
        var g = new Gradient();
        g.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.3f), new GradientAlphaKey(0f, 1f) });
        col.color = g;

        var r = ps.GetComponent<ParticleSystemRenderer>();
        r.renderMode    = ParticleSystemRenderMode.Stretch;
        r.velocityScale = 0.06f;
        r.lengthScale   = 1.5f;

        var em = ps.emission;
        em.enabled = true;
        em.rateOverTime = 0f;
        return ps;
    }

    // Re-entry fire: born in a ring ahead of the nose, licking back over the
    // hull. The rate is driven by EntryView.
    public static ParticleSystem EntryPlasma(Transform ship, Vector3 hull)
    {
        var ps = NewSystem("EntryPlasma", ship, new Vector3(0f, 0f, hull.z * 0.5f + 1.2f));
        ps.transform.localRotation = Quaternion.LookRotation(Vector3.back);
        var main = ps.main;
        main.startLifetime   = new ParticleSystem.MinMaxCurve(0.25f, 0.5f);
        main.startSpeed      = new ParticleSystem.MinMaxCurve(18f, 34f);
        main.startSize       = new ParticleSystem.MinMaxCurve(0.5f, 1.3f);
        main.startColor      = new ParticleSystem.MinMaxGradient(
            new Color(1f, 0.62f, 0.25f, 0.5f), new Color(1f, 0.3f, 0.08f, 0.35f));
        main.simulationSpace = ParticleSystemSimulationSpace.Local;
        main.maxParticles    = 260;

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle     = 16f;
        shape.radius    = Mathf.Max(hull.x, hull.y) * 0.5f;
        shape.radiusThickness = 0.7f;

        var col = ps.colorOverLifetime;
        col.enabled = true;
        var g = new Gradient();
        g.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(1f, 0.35f, 0.1f), 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(0f, 1f) });
        col.color = g;

        var r = ps.GetComponent<ParticleSystemRenderer>();
        r.renderMode    = ParticleSystemRenderMode.Stretch;
        r.velocityScale = 0.08f;
        r.lengthScale   = 1.2f;

        var em = ps.emission;
        em.enabled = true;
        em.rateOverTime = 0f;
        return ps;
    }

    // Cold-gas sparkle puffs around an RCS pod while the ship turns.
    public static ParticleSystem RcsPuff(Transform parent, Color tint)
    {
        var ps = NewSystem("RcsPuff", parent, Vector3.zero);

        var main = ps.main;
        main.startLifetime   = new ParticleSystem.MinMaxCurve(0.12f, 0.3f);
        main.startSpeed      = new ParticleSystem.MinMaxCurve(1.5f, 3f);
        main.startSize       = new ParticleSystem.MinMaxCurve(0.06f, 0.16f);
        main.startColor      = new ParticleSystem.MinMaxGradient(Color.white, tint);
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles    = 60;

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius    = 0.42f;

        var em = ps.emission;
        em.enabled = true;
        em.rateOverTime = 0f;
        return ps;
    }

    // ── One-shot effects ─────────────────────────────────────────────────────

    // One-shot bursts and flashes are pooled. An impact spark used to cost a
    // GameObject + ParticleSystem that lived half a second and died; in a
    // firefight that is dozens of allocations a second feeding the collector.
    static readonly Stack<ParticleSystem> burstPool = new Stack<ParticleSystem>();
    static readonly Stack<GameObject> flashPool = new Stack<GameObject>();

    internal static void RecycleBurst(ParticleSystem ps)
    {
        if (ps == null) return;
        ps.Clear(true);
        ps.gameObject.SetActive(false);
        burstPool.Push(ps);
    }

    internal static void RecycleFlash(GameObject go)
    {
        liveFlashes = Mathf.Max(0, liveFlashes - 1);
        if (go == null) return;
        go.SetActive(false);
        flashPool.Push(go);
    }

    static void Burst(Vector3 pos, Color c, int count, float speed, float size, float life)
    {
        ParticleSystem ps;
        if (burstPool.Count > 0)
        {
            ps = burstPool.Pop();
            ps.gameObject.SetActive(true);
        }
        else
        {
            ps = NewSystem("Burst", null, Vector3.zero);
            ps.gameObject.AddComponent<OneShotBurst>().ps = ps;
        }
        ps.transform.position = pos;

        var main = ps.main;
        main.startLifetime   = new ParticleSystem.MinMaxCurve(life * 0.4f, life);
        main.startSpeed      = new ParticleSystem.MinMaxCurve(speed * 0.3f, speed);
        main.startSize       = new ParticleSystem.MinMaxCurve(size * 0.4f, size);
        main.startColor      = new ParticleSystem.MinMaxGradient(Color.white, c);
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles    = Mathf.Max(count, 8);

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius    = 0.1f;

        var col = ps.colorOverLifetime;
        col.enabled = true;
        var g = new Gradient();
        g.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(c, 0.4f) },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
        col.color = g;

        ps.Emit(count);
        var recycler = ps.GetComponent<OneShotBurst>();
        if (recycler != null) recycler.Arm(life + 0.5f);
    }

    public static void Impact(Vector3 pos, Color c)  => Burst(pos, c, 18, 9f, 0.3f, 0.5f);

    public static void Explosion(Vector3 pos, Color c, float scale = 1f)
    {
        Burst(pos, c, (int)(50 * scale), 14f * scale, 0.7f * scale, 1.1f);
        Burst(pos, new Color(1f, 0.6f, 0.15f), (int)(30 * scale), 7f * scale, 1f * scale, 0.8f);
        Flash(pos, c, 6f * scale, 0.35f);
    }

    public static void MuzzleFlash(Vector3 pos, Color c)
    {
        Burst(pos, c, 8, 4f, 0.25f, 0.15f);
        Flash(pos, c, 2.5f, 0.08f);
    }

    // Brief point light that fades out (pooled — muzzle flashes are constant).
    // Real-time point lights are the one effect that scales with the number
    // of lit objects, not the number of flashes: a fleet fight could put
    // twenty on screen. Cap them; the eye can't count past a handful anyway.
    const int MaxLiveFlashes = 8;
    static int liveFlashes;

    public static void Flash(Vector3 pos, Color c, float intensity, float life)
    {
        if (liveFlashes >= MaxLiveFlashes) return;
        liveFlashes++;
        GameObject go;
        Light l;
        if (flashPool.Count > 0)
        {
            go = flashPool.Pop();
            go.SetActive(true);
            l = go.GetComponent<Light>();
        }
        else
        {
            go = new GameObject("Flash");
            l = go.AddComponent<Light>();
            l.type = LightType.Point;
            go.AddComponent<FadeLight>();
        }
        go.transform.position = pos;
        l.color = c;
        l.intensity = intensity;
        l.range = intensity * 5f;
        go.GetComponent<FadeLight>().Arm(life, intensity);
    }

    public static void Dust(Vector3 at, int count, float size, float speed) => Blaze.Dust(at, count, size, speed);

    // Tumbling block that flies off a damaged ship, glows, then fades away.
    // Pooled like bursts and flashes: a ship dying throws up to fourteen of
    // these, and each used to be a GameObject + Rigidbody built and destroyed.
    static readonly Stack<DebrisPiece> debrisPool = new Stack<DebrisPiece>();

    public static void Debris(Vector3 pos, Quaternion rot, Material mat, Vector3 vel)
    {
        DebrisPiece d = null;
        while (debrisPool.Count > 0 && d == null) d = debrisPool.Pop();
        if (d == null)
        {
            var go = new GameObject("Debris");
            go.AddComponent<MeshFilter>().mesh = MeshFactory.CubeMesh();
            d = go.AddComponent<DebrisPiece>();
            d.rend = go.AddComponent<MeshRenderer>();
            d.rb = go.AddComponent<Rigidbody>();
            d.rb.useGravity = false;
        }
        else d.gameObject.SetActive(true);

        d.transform.SetPositionAndRotation(pos, rot);
        d.transform.localScale = Vector3.one;
        d.rend.sharedMaterial = mat;
        d.rb.velocity = vel + Random.insideUnitSphere * 3f;
        d.rb.angularVelocity = Random.insideUnitSphere * 6f;
        d.Arm(3f);
    }

    internal static void RecycleDebris(DebrisPiece d)
    {
        if (d == null) return;
        d.gameObject.SetActive(false);
        debrisPool.Push(d);
    }

    // Sparkling dust torus for a planet's ring. Donut shape emits around the
    // local Z axis, so tip it 90° to lie in the belt's XZ plane.
    public static void RingDust(Transform parent, float ringRadius, float tubeRadius)
        => RingDust(parent, ringRadius, tubeRadius, 900, 1.8f,
            new Color(0.75f, 0.85f, 1f, 0.55f), new Color(1f, 0.9f, 0.7f, 0.35f));

    public static void RingDust(Transform parent, float ringRadius, float tubeRadius,
                                int count, float maxSize, Color colA, Color colB)
    {
        var ps = NewSystem("RingDust", parent, Vector3.zero);
        ps.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);

        var main = ps.main;
        main.startLifetime   = 1e6f;
        main.startSpeed      = 0f;
        main.startSize       = new ParticleSystem.MinMaxCurve(maxSize * 0.3f, maxSize);
        main.startColor      = new ParticleSystem.MinMaxGradient(colA, colB);
        main.simulationSpace = ParticleSystemSimulationSpace.Local;
        main.maxParticles    = 900;

        main.maxParticles = count;
        var shape = ps.shape;
        shape.shapeType   = ParticleSystemShapeType.Donut;
        shape.radius      = ringRadius;
        shape.donutRadius = tubeRadius;
        ps.Emit(count);
    }

    // Looping ground-level dust haze; the caller drives position + emission.
    public static ParticleSystem DustStorm()
    {
        var ps = NewSystem("DustStorm", null, Vector3.zero, ParticleMat(SprPuff));
        var main = ps.main;
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.startLifetime   = new ParticleSystem.MinMaxCurve(1.2f, 2.2f);
        main.startSpeed      = new ParticleSystem.MinMaxCurve(18f, 32f);
        main.startSize       = new ParticleSystem.MinMaxCurve(2.5f, 7f);
        main.startColor      = new ParticleSystem.MinMaxGradient(
            new Color(0.7f, 0.55f, 0.32f, 0.16f), new Color(0.85f, 0.7f, 0.45f, 0.1f));
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles    = 500;

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius    = 70f;

        var em = ps.emission;
        em.enabled = true;
        em.rateOverTime = 0f;
        return ps;
    }

    // Continuous sparks + smoke leaking from a damaged block.
    public static ParticleSystem DamageSparks(Transform parent)
    {
        var ps = NewSystem("DamageSparks", parent, Vector3.zero);
        var main = ps.main;
        main.startLifetime   = new ParticleSystem.MinMaxCurve(0.3f, 0.8f);
        main.startSpeed      = new ParticleSystem.MinMaxCurve(1f, 3f);
        main.startSize       = new ParticleSystem.MinMaxCurve(0.08f, 0.22f);
        main.startColor      = new ParticleSystem.MinMaxGradient(
            new Color(1f, 0.6f, 0.15f), new Color(0.5f, 0.5f, 0.5f, 0.5f));
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles    = 40;

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius    = 0.45f;

        var em = ps.emission;
        em.enabled = true;
        em.rateOverTime = 9f;
        return ps;
    }

    // Huge soft cloud banks drifting around the ship (Korrath's sky).
    public static ParticleSystem CloudPuffs()
    {
        var ps = NewSystem("CloudPuffs", null, Vector3.zero, ParticleMat(SprPuff));
        var main = ps.main;
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.startLifetime   = new ParticleSystem.MinMaxCurve(6f, 11f);
        main.startSpeed      = new ParticleSystem.MinMaxCurve(1f, 3f);
        main.startSize       = new ParticleSystem.MinMaxCurve(35f, 95f);
        main.startColor      = new ParticleSystem.MinMaxGradient(
            new Color(1f, 1f, 1f, 0.1f), new Color(0.85f, 0.9f, 0.95f, 0.06f));
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles    = 300;

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius    = 280f;
        shape.radiusThickness = 0.5f;

        var em = ps.emission;
        em.enabled = true;
        em.rateOverTime = 0f;
        return ps;
    }

    // Snow streaming down toward the planet (Vessa's sky). The caller aims
    // the system's +Z along local "down" each frame.
    public static ParticleSystem SnowStorm()
    {
        var ps = NewSystem("SnowStorm", null, Vector3.zero);
        var main = ps.main;
        main.startLifetime   = new ParticleSystem.MinMaxCurve(2.5f, 4f);
        main.startSpeed      = new ParticleSystem.MinMaxCurve(16f, 30f);
        main.startSize       = new ParticleSystem.MinMaxCurve(0.25f, 0.8f);
        main.startColor      = new ParticleSystem.MinMaxGradient(
            new Color(1f, 1f, 1f, 0.9f), new Color(0.85f, 0.92f, 1f, 0.6f));
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles    = 1200;

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle     = 22f;
        shape.radius    = 90f;

        var em = ps.emission;
        em.enabled = true;
        em.rateOverTime = 0f;
        return ps;
    }

    // Glowing embers rising off the ground with drifting ash (Emberfall's
    // sky). The caller aims the system's +Z along local "up" each frame.
    public static ParticleSystem EmberStorm()
    {
        var ps = NewSystem("EmberStorm", null, Vector3.zero);
        var main = ps.main;
        main.startLifetime   = new ParticleSystem.MinMaxCurve(1.6f, 3.2f);
        main.startSpeed      = new ParticleSystem.MinMaxCurve(4f, 10f);
        main.startSize       = new ParticleSystem.MinMaxCurve(0.12f, 0.45f);
        main.startColor      = new ParticleSystem.MinMaxGradient(
            new Color(1f, 0.55f, 0.1f), new Color(0.7f, 0.25f, 0.05f, 0.7f));
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles    = 900;

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle     = 32f;
        shape.radius    = 85f;

        var col = ps.colorOverLifetime;
        col.enabled = true;
        var g = new Gradient();
        g.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(0.9f, 0.35f, 0.05f), 0.5f) },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
        col.color = g;

        var em = ps.emission;
        em.enabled = true;
        em.rateOverTime = 0f;
        return ps;
    }

    // Lumen Vash: slow luminous curtains rising off the singing floor. Big,
    // soft, unhurried — the opposite of every other storm in the game.
    public static ParticleSystem AuroraStorm()
    {
        var ps = NewSystem("AuroraStorm", null, Vector3.zero, ParticleMat(SprHaze));
        var main = ps.main;
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.startLifetime   = new ParticleSystem.MinMaxCurve(3.5f, 7f);
        main.startSpeed      = new ParticleSystem.MinMaxCurve(1.5f, 5f);
        main.startSize       = new ParticleSystem.MinMaxCurve(1.5f, 7f);
        main.startColor      = new ParticleSystem.MinMaxGradient(
            new Color(0.35f, 1f, 0.75f, 0.5f), new Color(0.5f, 0.7f, 1f, 0.35f));
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles    = 700;

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle     = 18f;
        shape.radius    = 140f;

        var col = ps.colorOverLifetime;
        col.enabled = true;
        var g = new Gradient();
        g.SetKeys(
            new[]
            {
                new GradientColorKey(new Color(0.4f, 1f, 0.8f), 0f),
                new GradientColorKey(new Color(0.55f, 0.75f, 1f), 0.6f),
            },
            new[]
            {
                new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.7f, 0.25f),
                new GradientAlphaKey(0f, 1f),
            });
        col.color = g;

        var em = ps.emission;
        em.enabled = true;
        em.rateOverTime = 0f;
        return ps;
    }
}

// A tumbling chunk of hull: shrinks away over its last half second, then
// goes back to FX's pool.
public class DebrisPiece : MonoBehaviour
{
    public Renderer rend;
    public Rigidbody rb;
    float t;
    bool armed;

    public void Arm(float seconds) { t = seconds; armed = true; }

    void Update()
    {
        if (!armed) return;
        t -= Time.deltaTime;
        if (t < 0.5f) transform.localScale = Vector3.one * Mathf.Max(0f, t * 2f);
        if (t > 0f) return;
        armed = false;
        FX.RecycleDebris(this);
    }
}

// Fades a pooled Flash light out, then hands the GameObject back to FX.
public class FadeLight : MonoBehaviour
{
    public float life = 0.2f;
    float t;
    Light l;
    float startIntensity;
    bool armed;

    public void Arm(float lifeSeconds, float intensity)
    {
        if (l == null) l = GetComponent<Light>();
        life = Mathf.Max(0.01f, lifeSeconds);
        startIntensity = intensity;
        t = 0f;
        armed = true;
    }

    void Update()
    {
        if (!armed) return;
        if (l == null) l = GetComponent<Light>();
        t += Time.deltaTime;
        if (t >= life)
        {
            armed = false;
            l.intensity = 0f;
            FX.RecycleFlash(gameObject);
            return;
        }
        l.intensity = startIntensity * (1f - t / life);
    }
}

// Hands a finished one-shot burst back to the FX pool.
public class OneShotBurst : MonoBehaviour
{
    public ParticleSystem ps;
    float t;
    bool armed;

    public void Arm(float seconds)
    {
        t = Mathf.Max(0.05f, seconds);
        armed = true;
    }

    void Update()
    {
        if (!armed) return;
        t -= Time.deltaTime;
        if (t > 0f) return;
        armed = false;
        FX.RecycleBurst(ps != null ? ps : GetComponent<ParticleSystem>());
    }
}
