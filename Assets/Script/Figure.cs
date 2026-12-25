using System.Collections.Generic;
using UnityEngine;

// People: one skinned mesh per outfit, shared by everyone wearing it, on a
// fourteen-bone rig that FigureRig poses by the metre walked. Built facing +Z,
// feet at the origin, metres. Each vertex follows a single bone and the joints
// are balls, so nothing needs weighting. Get() is the same body standing still.
public static class Figure
{
    public enum Look { Pilot, Settler, Robed, Tall, Guard, Droid }
    public const int Palettes = 6;

    // The rig. Left is -X.
    public const int Hips = 0, Chest = 1, Head = 2, ThighL = 3, ShinL = 4, FootL = 5, ThighR = 6, ShinR = 7, FootR = 8,
                     ArmL = 9, ForeL = 10, ArmR = 11, ForeR = 12, Skirt = 13, Bones = 14;
    public static readonly int[] Parent = { -1, Hips, Chest, Hips, ThighL, ShinL, Hips, ThighR, ShinR, Chest, ArmL, Chest, ArmR, Hips };

    public class Kit
    {
        public Mesh mesh;
        public Vector3[] joint;   // where each bone pivots in the standing body
        public float thigh, shin;
        public bool armed, robe;
    }

    static readonly Dictionary<int, Kit> cache = new Dictionary<int, Kit>();

    public static Kit Get(Look look, int palette)
    {
        int key = (int)look * Palettes + palette;
        Kit kit;
        if (cache.TryGetValue(key, out kit) && kit.mesh != null) return kit;
        return cache[key] = Build(look, palette);
    }

    static Color RGB(float r, float g, float b) => new Color(r, g, b, 1f);
    static Color Neon(float r, float g, float b) => KitMesh.Glow(new Color(r, g, b, 1f), 0.9f);

    // Dark cloth, one hot colour each: a night city's wardrobe.
    static readonly Color[] cloth =
    {
        RGB(0.10f, 0.11f, 0.13f), RGB(0.17f, 0.10f, 0.09f), RGB(0.09f, 0.14f, 0.17f),
        RGB(0.20f, 0.17f, 0.13f), RGB(0.12f, 0.09f, 0.16f), RGB(0.15f, 0.17f, 0.14f),
    };
    static readonly Color[] neon =
    {
        Neon(0.25f, 0.9f, 1f), Neon(1f, 0.25f, 0.45f), Neon(1f, 0.65f, 0.2f),
        Neon(0.6f, 1f, 0.35f), Neon(0.75f, 0.4f, 1f), Neon(1f, 0.35f, 0.15f),
    };
    static readonly Color[] skin =
    {
        RGB(0.62f, 0.44f, 0.33f), RGB(0.33f, 0.21f, 0.15f), RGB(0.47f, 0.32f, 0.23f),
        RGB(0.72f, 0.55f, 0.45f), RGB(0.24f, 0.15f, 0.11f), RGB(0.55f, 0.39f, 0.29f),
    };
    static readonly Color[] alien =
    {
        RGB(0.16f, 0.34f, 0.38f), RGB(0.36f, 0.16f, 0.2f), RGB(0.3f, 0.33f, 0.2f),
        RGB(0.24f, 0.22f, 0.42f), RGB(0.42f, 0.42f, 0.45f), RGB(0.42f, 0.25f, 0.12f),
    };
    static readonly Color[] hair = { RGB(0.05f, 0.04f, 0.04f), RGB(0.55f, 0.55f, 0.58f), RGB(0.2f, 0.1f, 0.05f) };

    static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);
    static readonly Quaternion Straight = Quaternion.identity;

    // A bent limb with rounded joints. The bones are what the pose moves.
    static void Bone(KitMesh k, Vector3 a, Vector3 b, float ra, float rb, Color col)
    {
        k.Tube(a, b, ra, rb, col);
        k.Blob(b, Vector3.one * rb * 1.03f, Straight, col, 8, 4);
    }

    // Stacks of (height, half width, half depth, forward) as one skin.
    static void Skin(KitMesh k, Vector3 at, Color col, float scale, params float[] r)
    {
        int n = r.Length / 4;
        var mid = new Vector3[n];
        var rad = new Vector2[n];
        for (int i = 0; i < n; i++)
        {
            mid[i] = V(0f, r[i * 4], r[i * 4 + 3]);
            rad[i] = new Vector2(r[i * 4 + 1], r[i * 4 + 2]) * scale;
        }
        k.Loft(at, Straight, mid, rad, 14, col);
    }

    // ── Limbs with muscles in them ───────────────────────────────────────────
    // Rings of (height, half width, half depth, forward), bottom to top; for a
    // limb the height is a share of the bone, 0 at its far end.
    static readonly float[] thighForm = { -0.02f, 0.050f, 0.054f, 0f, 0.07f, 0.053f, 0.058f, 0.004f, 0.24f, 0.060f, 0.066f, 0.008f, 0.5f, 0.073f, 0.081f, 0.01f, 0.76f, 0.083f, 0.091f, 0.004f, 0.96f, 0.085f, 0.094f, -0.004f, 1.05f, 0.066f, 0.078f, -0.004f };
    static readonly float[] shinForm = { 0f, 0.033f, 0.040f, -0.006f, 0.13f, 0.033f, 0.041f, -0.007f, 0.32f, 0.042f, 0.050f, -0.014f, 0.55f, 0.053f, 0.061f, -0.02f, 0.73f, 0.056f, 0.064f, -0.018f, 0.9f, 0.050f, 0.056f, -0.006f, 1.02f, 0.049f, 0.053f, 0f };
    static readonly float[] armForm = { -0.02f, 0.036f, 0.039f, 0f, 0.16f, 0.039f, 0.043f, 0.001f, 0.42f, 0.046f, 0.055f, 0.005f, 0.68f, 0.049f, 0.057f, 0.003f, 0.86f, 0.054f, 0.059f, 0f, 1.0f, 0.052f, 0.056f, 0f };
    static readonly float[] foreForm = { 0f, 0.022f, 0.029f, 0f, 0.14f, 0.024f, 0.031f, 0f, 0.46f, 0.036f, 0.040f, 0f, 0.74f, 0.044f, 0.047f, 0f, 0.92f, 0.041f, 0.044f, 0f, 1.02f, 0.036f, 0.039f, 0f };

    // The rings between two heights, `n` steps of them.
    static float[] Cut(float[] r, float y0, float y1, int n)
    {
        var o = new float[(n + 1) * 4];
        for (int j = 0; j <= n; j++)
        {
            float y = Mathf.Lerp(y0, y1, j / (float)n);
            int i = 0;
            while (i + 8 < r.Length && r[i + 4] < y) i += 4;
            float s = Mathf.InverseLerp(r[i], r[i + 4], y);
            o[j * 4] = y;
            for (int c = 1; c < 4; c++) o[j * 4 + c] = Mathf.Lerp(r[i + c], r[i + 4 + c], s);
        }
        return o;
    }

    // A form set in place: a limb between two joints, or a trunk or a head.
    struct Form
    {
        public KitMesh k;
        public Vector3 at;
        public Quaternion rot;
        public float[] r;
        public float len, side;

        void Rings(float[] f, float grow, out Vector3[] mid, out Vector2[] rad)
        {
            mid = new Vector3[f.Length / 4];
            rad = new Vector2[mid.Length];
            for (int i = 0; i < mid.Length; i++)
            {
                mid[i] = V(0f, f[i * 4] * len, f[i * 4 + 3]);
                rad[i] = new Vector2(f[i * 4 + 1] + grow, f[i * 4 + 2] + grow);
            }
        }
        // All of it, or a sleeve of it standing `grow` proud.
        public void Skin(Color col, int segs = 12) { Vector3[] m; Vector2[] q; Rings(r, 0f, out m, out q); k.Loft(at, rot, m, q, segs, col); }
        public void Band(float y0, float y1, float grow, Color col, int n = 1)
        {
            Vector3[] m; Vector2[] q;
            Rings(Cut(r, y0, y1, n), grow, out m, out q);
            k.Loft(at, rot, m, q, 12, col);
        }
        // A panel. 0 is the outer side of the limb, 90 the front, 180 the inner side.
        public void Plate(float y0, float y1, float a0, float a1, float lift, Color col, float pinch = 0f, int n = 3, int segs = 5)
        {
            Vector3[] m; Vector2[] q;
            Rings(Cut(r, y0, y1, n), 0f, out m, out q);
            if (side < 0f) { float t = a0; a0 = 180f - a1; a1 = 180f - t; }
            k.Shell(at, rot, m, q, a0, a1, pinch, lift, col, segs);
        }
        // A point on the surface, for things bolted to it.
        public Vector3 On(float y, float angle, float lift)
        {
            var f = Cut(r, y, y + 0.001f, 1);
            float a = (side < 0f ? 180f - angle : angle) * Mathf.Deg2Rad;
            return at + rot * V(Mathf.Cos(a) * (f[1] + lift), y * len, Mathf.Sin(a) * (f[2] + lift) + f[3]);
        }
    }

    static Form Limb(KitMesh k, Vector3 low, Vector3 high, float[] form, float scale, float side)
    {
        var r = (float[])form.Clone();
        for (int i = 0; i < r.Length; i++) if (i % 4 != 0) r[i] *= scale;
        return new Form { k = k, at = low, rot = Quaternion.FromToRotation(Vector3.up, high - low), r = r, len = (high - low).magnitude, side = side };
    }
    static Form Solid(KitMesh k, Vector3 at, float scale, params float[] r)
    {
        for (int i = 0; i < r.Length; i++) if (i % 4 == 1 || i % 4 == 2) r[i] *= scale;
        return new Form { k = k, at = at, rot = Straight, r = r, len = 1f, side = 1f };
    }

    // A stack of rings with its two ends drawn shut.
    static Vector3[] Closed(Vector3[] m)
    {
        var o = new Vector3[m.Length + 2];
        m.CopyTo(o, 1);
        o[0] = m[0] + Vector3.down * 0.004f; o[o.Length - 1] = m[m.Length - 1] + Vector3.up * 0.004f;
        return o;
    }
    static Vector2[] Closed(Vector2[] r)
    {
        var o = new Vector2[r.Length + 2];
        r.CopyTo(o, 1);
        o[0] = o[o.Length - 1] = Vector2.one * 0.001f;
        return o;
    }

    // Boot: an ankle, a shaped foot, a tread with a heel to it. `at` is the ankle.
    static void Boot(KitMesh k, Vector3 at, float s, Color upper, Color cap, Color tread, bool hard)
    {
        var fwd = Quaternion.Euler(90f, 0f, 0f);
        const float floor = -0.075f;
        float[] z = { -0.074f, -0.062f, -0.02f, 0.03f, 0.085f, 0.13f, 0.165f, 0.178f }, w = { 0.018f, 0.033f, 0.037f, 0.037f, 0.044f, 0.045f, 0.032f, 0.012f },
                h = { 0.02f, 0.046f, 0.052f, 0.046f, 0.033f, 0.026f, 0.019f, 0.01f };
        var mid = new Vector3[z.Length]; var rad = new Vector2[z.Length];
        var solMid = new Vector3[z.Length]; var solRad = new Vector2[z.Length];
        for (int i = 0; i < z.Length; i++)
        {
            mid[i] = V(0f, z[i] * s, -(floor + 0.014f + h[i]));
            rad[i] = new Vector2(w[i] * s, h[i]);
            solMid[i] = V(0f, z[i] * s, -(floor + 0.011f));
            solRad[i] = new Vector2(w[i] * s + 0.005f, 0.011f);
        }
        k.Loft(at, fwd, Closed(mid), Closed(rad), 10, upper);
        k.Loft(at, fwd, Closed(solMid), Closed(solRad), 10, tread);
        k.Blob(at + V(0f, 0.004f, -0.006f), V(0.037f, 0.036f, 0.043f) * s, Straight, upper, 10, 4);
        if (!hard) return;
        // Toe cap, instep guard, heel block.
        k.Loft(at, fwd, new[] { mid[4] + V(0f, 0.014f, 0f), mid[5], mid[6], mid[7] + V(0f, 0.004f, 0f), mid[7] + V(0f, 0.007f, 0f) }, new[] { rad[4] + Vector2.one * 0.005f, rad[5] + Vector2.one * 0.006f, rad[6] + Vector2.one * 0.006f, rad[7] + Vector2.one * 0.004f, Vector2.one * 0.001f }, 10, cap);
        k.Box(at + V(0f, -0.022f, 0.052f * s), V(0.05f, 0.014f, 0.052f), 0f, cap, 0.75f, V(0f, 0f, -0.006f));
        k.Box(at + V(0f, floor + 0.02f, -0.07f * s), V(0.046f, 0.05f, 0.02f), 0f, cap, 0.8f);
    }

    // A relaxed hand hanging from the wrist, thumb forward, fingers curling in.
    static void Hand(KitMesh k, Vector3 wrist, float side, float s, Color glove, Color back, bool plated)
    {
        System.Func<float, float, float, Vector3> P = (x, y, z) => wrist + V(-side * x, -y, z) * s; // x toward the palm, y down
        k.Loft(P(0.004f, 0.088f, 0.002f), Straight, new[] { Vector3.zero, V(0f, 0.03f, 0f) * s, V(0f, 0.062f, 0f) * s, V(0f, 0.098f, 0f) * s },
               new[] { new Vector2(0.012f, 0.038f) * s, new Vector2(0.016f, 0.041f) * s, new Vector2(0.016f, 0.035f) * s, new Vector2(0.018f, 0.025f) * s }, 8, glove);
        for (int f = 0; f < 4; f++)
        {
            float z = 0.03f - f * 0.019f, len = f == 1 ? 1.08f : f == 3 ? 0.8f : 1f;
            Vector3 a = P(0.003f, 0.082f, z), b = P(0.009f, 0.082f + 0.04f * len, z * 0.98f), c = P(0.03f, 0.082f + 0.068f * len, z * 0.94f);
            k.Tube(a, b, 0.0098f * s, 0.0088f * s, glove, 5);
            k.Tube(b, c, 0.0088f * s, 0.0068f * s, glove, 5);
            k.Blob(c, Vector3.one * 0.0068f * s, Straight, glove, 5, 2);
            if (plated) k.Box(P(-0.0085f, 0.082f + 0.034f * len, z), V(0.006f, 0.026f, 0.014f) * s, 0f, back, 0.8f);
            else k.Blob(b, Vector3.one * 0.0092f * s, Straight, glove, 5, 2);
        }
        Vector3 t0 = P(0.008f, 0.03f, 0.028f), t1 = P(0.018f, 0.066f, 0.05f), t2 = P(0.026f, 0.096f, 0.05f);
        k.Tube(t0, t1, 0.013f * s, 0.0105f * s, glove, 6);
        k.Tube(t1, t2, 0.0105f * s, 0.0075f * s, glove, 6);
        k.Blob(t1, Vector3.one * 0.0106f * s, Straight, glove, 6, 2);
        k.Blob(t2, Vector3.one * 0.0076f * s, Straight, glove, 5, 2);
        if (plated) k.Box(P(-0.016f, 0.076f, 0.002f), V(0.008f, 0.05f, 0.058f) * s, 0f, back, 0.8f);
    }

    // A machine's limb: a spar, two rods that run alongside, a housing with a
    // seam of light, and a hub with bolts at the far joint.
    static void Strut(Form f, float r, Color bone, Color shell, Color rod, Color trim, bool heavy)
    {
        var k = f.k;
        Vector3 up = f.rot * Vector3.up * f.len;
        k.Tube(f.at, f.at + up, r * 0.62f, r * 0.75f, bone, 8);
        for (int i = -1; i <= 1; i += 2)
        {
            Vector3 off = f.rot * V(i * r * 0.95f, 0f, -r * 0.55f);
            k.Tube(f.at + up * 0.06f + off * 0.8f, f.at + up * 0.55f + off, r * 0.17f, r * 0.17f, rod, 6);
            k.Tube(f.at + up * 0.42f + off, f.at + up * 0.93f + off * 0.85f, r * 0.32f, r * 0.32f, bone, 6);
        }
        f.Band(0.46f, 0.9f, 0.002f, shell, 3);
        f.Plate(0.4f, 0.94f, 40f, 140f, 0.009f, shell * 1.25f, 14f);
        f.Plate(0.5f, 0.84f, 86f, 94f, 0.012f, trim, 0f, 1, 1);
        f.Band(0.12f, 0.16f, heavy ? -0.012f : -0.008f, shell);
        // Hub: a drum across the joint.
        var across = Quaternion.Euler(0f, 0f, 90f);
        float hub = r * 1.15f;
        k.Loft(f.at, across, new[] { V(0f, -r * 1.25f, 0f), V(0f, -r * 1.2f, 0f), V(0f, r * 1.2f, 0f), V(0f, r * 1.25f, 0f) },
               new[] { Vector2.one * hub * 0.45f, Vector2.one * hub, Vector2.one * hub, Vector2.one * hub * 0.45f }, 12, shell);
        for (int i = -1; i <= 1; i += 2) k.Blob(f.at + V(i * r * 1.25f, 0f, 0f), V(0.004f, hub * 0.4f, hub * 0.4f), Straight, trim, 8, 3);
    }

    static Kit Build(Look look, int palette)
    {
        var k = new KitMesh(2f);
        Color main = cloth[palette], trim = neon[palette], flesh = look == Look.Tall ? alien[palette] : skin[palette];
        Color black = RGB(0.045f, 0.045f, 0.055f), steel = RGB(0.3f, 0.32f, 0.35f), plate = RGB(0.2f, 0.21f, 0.24f);
        if (look == Look.Pilot) { main = RGB(0.075f, 0.08f, 0.09f); plate = RGB(0.16f, 0.175f, 0.19f); trim = Neon(0.25f, 0.9f, 1f); }
        if (look == Look.Guard) { main = RGB(0.07f, 0.075f, 0.09f); plate = RGB(0.15f, 0.16f, 0.19f); trim = Neon(1f, 0.12f, 0.1f); }
        if (look == Look.Droid) { main = steel; plate = Color.Lerp(steel, cloth[palette], 0.6f); }

        bool droid = look == Look.Droid, tallOne = look == Look.Tall, robe = look == Look.Robed, coat = look == Look.Settler;
        bool armed = look == Look.Guard;
        float tall = tallOne ? 1.13f : droid ? 0.97f : armed ? 1.05f : 1f;
        bool pilot = look == Look.Pilot, hard = pilot || armed;
        Color accent = RGB(0.5f, 0.17f, 0.04f), pale = RGB(0.42f, 0.41f, 0.38f); // the pilot's: burnt orange, bone
        float girth = armed ? 1.12f : tallOne ? 0.78f : droid ? 0.62f : look == Look.Pilot ? 1.04f : coat && palette % 2 == 1 ? 0.88f : 1f;
        float thigh = 0.47f * tall, shin = 0.46f * tall;

        // The body is drawn standing straight; the rig does the rest.
        const float lean = 0f, sway = 0f;
        var soft = new List<Color> { main, flesh }; // what isn't metal
        Vector3 hip = V(0f, thigh + shin + 0.075f, 0f), chest = hip + V(0f, 0.5f * tall, 0f);
        var joint = new Vector3[Bones];
        k.Rig();

        // ── Legs ──
        if (!robe)
            for (int i = 0; i < 2; i++)
            {
                float side = i == 0 ? -1f : 1f;
                Vector3 h = hip + V(side * 0.095f * girth, 0f, 0f);
                Vector3 kn = h + Vector3.down * thigh, ft = kn + Vector3.down * shin;
                int bone = i == 0 ? ThighL : ThighR;
                joint[bone] = h; joint[bone + 1] = kn; joint[bone + 2] = ft;
                k.Bone = bone;
                if (droid)
                {
                    Strut(Limb(k, kn, h, thighForm, 0.66f, side), 0.034f, steel, plate, pale, trim, true);
                    k.Bone = bone + 1;
                    Strut(Limb(k, ft, kn, shinForm, 0.74f, side), 0.028f, steel, plate, pale, trim, true);
                    k.Bone = bone + 2;
                    Boot(k, ft, 0.95f, steel, plate, black, true);
                    continue;
                }
                Color leg = tallOne ? main : Color.Lerp(main, black, 0.45f), boot = hard ? black : Color.Lerp(black, main, 0.35f);
                if (!hard) { soft.Add(leg); soft.Add(boot); }
                float m = Mathf.Lerp(1f, girth, tallOne ? 0.75f : 0.5f);
                var up = Limb(k, kn, h, thighForm, m, side);
                up.Skin(leg);
                k.Blob(kn, V(0.05f, 0.054f, 0.054f) * m, Straight, leg, 10, 5);
                k.Bone = bone + 1;
                var dn = Limb(k, ft, kn, shinForm, m, side);
                dn.Skin(hard ? main : boot);
                k.Bone = bone + 2;
                Boot(k, ft, tallOne ? 1.08f : 1f, boot, hard ? plate : Color.Lerp(steel, black, 0.6f), RGB(0.03f, 0.03f, 0.035f), hard || coat && palette % 2 == 0);

                if (hard)
                {
                    Color dark = Color.Lerp(plate, black, 0.55f), lead = pilot && i == 1 ? accent : plate;
                    k.Bone = bone;
                    for (int j = 0; j < 3; j++) up.Band(0.1f + j * 0.05f, 0.125f + j * 0.05f, 0.003f, black);   // ribbed over the knee
                    up.Plate(0.3f, 0.86f, 28f, 128f, 0.013f, plate, 12f, 4);                                    // quad plate
                    up.Plate(0.4f, 0.8f, -52f, 16f, 0.011f, dark, 8f);                                         // outer panel
                    up.Plate(0.48f, 0.56f, 40f, 112f, 0.016f, lead, 0f, 1);                                    // a stripe across it
                    up.Plate(0.34f, 0.7f, 236f, 300f, 0.008f, dark, 10f);                                      // hamstring
                    up.Plate(0.52f, 0.72f, -24f, -18f, 0.014f, trim, 0f, 1, 1);
                    if (pilot && i == 1) { k.Box(up.On(0.52f, 4f, 0.012f) + V(0.014f, -0.05f, 0f), V(0.036f, 0.13f, 0.075f), 0f, black, 0.92f); k.Box(up.On(0.52f, 4f, 0.03f) + V(0.012f, 0.045f, 0f), V(0.03f, 0.022f, 0.06f), 0f, accent); } // holster
                    k.Bone = bone + 1;
                    dn.Plate(0.9f, 1.04f, 36f, 144f, 0.02f, plate, 10f, 2);                                    // knee: cap over cop
                    dn.Plate(0.83f, 0.92f, 48f, 132f, 0.014f, dark, 6f, 1);
                    dn.Plate(0.2f, 0.82f, 34f, 146f, 0.013f, plate, 16f, 4);                                   // greave, keeled
                    dn.Plate(0.26f, 0.76f, 80f, 100f, 0.021f, lead, 5f, 3, 2);
                    dn.Plate(0.44f, 0.84f, 214f, 326f, 0.01f, dark, 22f, 3);                                   // calf
                    for (int j = 0; j < 3; j++) dn.Plate(0.54f + j * 0.075f, 0.575f + j * 0.075f, 250f, 290f, 0.014f, j == 1 ? trim : black, 0f, 1, 2);
                    dn.Band(0.06f, 0.15f, 0.006f, dark);                                                       // cuff
                    for (int j = -1; j <= 1; j += 2) k.Tube(ft + V(j * 0.02f, 0.03f, -0.052f), dn.On(0.42f, 270f + j * 14f, 0.004f), 0.0065f, 0.0065f, steel, 6); // ankle rams
                }
                else if (tallOne)
                {
                    k.Bone = bone + 1;
                    for (int j = 0; j < 6; j++) dn.Band(0.08f + j * 0.105f, 0.155f + j * 0.105f, 0.004f + (j & 1) * 0.003f, j % 2 == 0 ? boot : Color.Lerp(boot, steel, 0.35f)); // wrappings
                    dn.Plate(0.24f, 0.8f, 66f, 114f, 0.013f, steel, 9f, 3, 3);
                    k.Bone = bone;
                    up.Band(0.42f, 0.47f, 0.004f, black);
                    up.Plate(0.36f, 0.62f, -26f, 26f, 0.012f, Color.Lerp(steel, black, 0.4f), 4f, 2, 3);
                }
                else
                {
                    k.Bone = bone + 1;
                    dn.Band(0.02f, 0.8f, 0.007f, boot, 6);                                                     // tall boot
                    dn.Band(0.78f, 0.84f, 0.012f, Color.Lerp(boot, steel, 0.25f));
                    for (int j = 0; j < 3; j++) { dn.Band(0.2f + j * 0.19f, 0.235f + j * 0.19f, 0.011f, black); k.Box(dn.On(0.2f + j * 0.19f, 0f, 0.012f), V(0.008f, 0.02f, 0.024f), 0f, steel); } // straps
                    if (palette % 2 == 0) dn.Plate(0.3f, 0.76f, 62f, 118f, 0.016f, Color.Lerp(steel, black, 0.45f), 8f, 3, 3);
                    k.Bone = bone;
                    up.Band(0.05f, 0.09f, 0.005f, leg); up.Band(0.13f, 0.16f, 0.004f, leg);                    // cloth gathers at the knee
                    up.Plate(-0.02f, 0.2f, 48f, 132f, 0.009f, black, 6f, 2, 4);
                }
            }

        // ── Trunk ──
        float f = lean;
        k.Bone = Chest;
        if (robe)
        {
            // Hooded to the ground, wide at the shoulder, the hem dragging behind the step.
            k.Bone = Skirt;
            Skin(k, Vector3.zero, main, 1f, 0.02f, 0.27f, 0.25f, -0.05f, 0.4f, 0.22f, 0.2f, -0.02f, 0.95f, 0.175f, 0.14f, 0f, 1.05f, 0.175f, 0.135f, 0f);
            k.Box(V(0f, 0.1f, 0.235f), V(0.012f, 0.86f, 0.012f), 0f, trim, 1f, V(0f, 0f, -0.09f));
            k.Bone = Chest;
            Skin(k, Vector3.zero, main, 1f, 0.95f, 0.172f, 0.136f, 0f,
                 1.3f, 0.2f, 0.135f, 0.01f, 1.46f, 0.205f, 0.12f, 0.01f, 1.56f, 0.1f, 0.09f, 0.01f);
            chest = V(0f, 1.48f, 0.01f);
            Skin(k, Vector3.zero, Color.Lerp(main, black, 0.6f), 1f, 1.2f, 0.225f, 0.165f, 0f, 1.44f, 0.225f, 0.14f, 0f, 1.57f, 0.09f, 0.085f, 0.01f); // mantle
            k.Blob(V(0f, 1.28f, 0.15f), V(0.035f, 0.035f, 0.015f), Straight, trim, 8, 4);
        }
        else if (droid)
        {
            // Pelvis cradle, a spine of discs with rams beside it, a plated ribcage.
            Color dark = Color.Lerp(plate, black, 0.55f);
            var pelvis = Solid(k, hip, 1f, -0.07f, 0.055f, 0.05f, 0f, -0.03f, 0.115f, 0.072f, 0f, 0.03f, 0.118f, 0.074f, 0f, 0.065f, 0.06f, 0.055f, 0f);
            pelvis.Skin(dark);
            pelvis.Plate(-0.06f, 0.03f, 58f, 122f, 0.014f, plate, 14f, 2, 4);
            pelvis.Plate(-0.04f, 0.04f, 230f, 310f, 0.012f, plate, 6f, 2, 4);
            for (int j = 0; j < 5; j++) k.Loft(hip + V(0f, 0.06f + j * 0.034f, -0.012f), Straight, new[] { Vector3.zero, V(0f, 0.005f, 0f), V(0f, 0.02f, 0f), V(0f, 0.025f, 0f) }, new[] { Vector2.one * 0.024f, Vector2.one * 0.04f, Vector2.one * 0.04f, Vector2.one * 0.024f }, 10, steel);
            for (int s = -1; s <= 1; s += 2)
            {
                k.Tube(hip + V(s * 0.075f, 0.03f, 0.012f), hip + V(s * 0.08f, 0.25f, 0.01f), 0.009f, 0.009f, pale, 6);
                k.Tube(hip + V(s * 0.079f, 0.13f, 0.011f), hip + V(s * 0.082f, 0.26f, 0.01f), 0.016f, 0.016f, dark, 8);
                k.Tube(hip + V(s * 0.03f, 0.04f, 0.05f), hip + V(s * 0.045f, 0.27f, 0.06f), 0.006f, 0.006f, black, 5);
            }
            var rib = Solid(k, hip, 1f, 0.215f, 0.075f, 0.06f, 0f, 0.25f, 0.115f, 0.085f, 0f, 0.36f, 0.15f, 0.102f, 0.004f, 0.45f, 0.158f, 0.1f, 0f, 0.5f, 0.13f, 0.08f, -0.004f, 0.53f, 0.05f, 0.045f, -0.004f);
            rib.Skin(dark, 14);
            for (int s = -1; s <= 1; s += 2)
            {
                rib.side = s;
                rib.Plate(0.35f, 0.5f, 10f, 74f, 0.016f, plate, 8f, 3, 5);
                for (int j = 0; j < 3; j++) rib.Plate(0.245f + j * 0.034f, 0.268f + j * 0.034f, 14f, 70f - j * 3f, 0.01f, j == 1 ? plate : steel, 0f, 1, 4);
                rib.Plate(0.3f, 0.5f, 286f, 340f, 0.012f, plate, 6f, 3, 4);
                k.Tube(hip + V(s * 0.05f, 0.27f, -0.1f), hip + V(s * 0.04f, 0.47f, -0.115f), 0.02f, 0.02f, steel, 8);  // back cells
                k.Tube(hip + V(s * 0.047f, 0.33f, -0.106f), hip + V(s * 0.044f, 0.39f, -0.11f), 0.0215f, 0.0215f, trim, 8);
                k.Tube(hip + V(s * 0.13f, 0.47f, 0f), chest + V(s * 0.27f, -0.05f, 0f), 0.02f, 0.024f, steel, 8);       // collar spar
            }
            // The core, behind bars.
            k.Blob(hip + V(0f, 0.405f, 0.1f), V(0.022f, 0.045f, 0.014f), Straight, trim, 10, 6);
            for (int j = 0; j < 3; j++) k.Box(hip + V(0f, 0.372f + j * 0.028f, 0.115f), V(0.056f, 0.007f, 0.008f), 0f, dark);
        }
        else
        {
            Skin(k, hip, main, girth, -0.09f, 0.125f, 0.09f, 0f, 0f, 0.145f, 0.1f, 0f, 0.17f * tall, 0.125f, 0.09f, f * 0.35f, 0.34f * tall, 0.17f, 0.115f, f * 0.7f,
                 0.45f * tall, 0.185f, 0.105f, f * 0.95f, 0.52f * tall, 0.1f, 0.07f, f, 0.56f * tall, 0.055f, 0.055f, f);
            Skin(k, hip, black, girth, -0.01f, 0.152f, 0.108f, 0f, 0.045f, 0.15f, 0.107f, f * 0.1f); // belt
        }
        if (coat)
        {
            // A long coat, open collar, a line of light down one lapel.
            Color wool = Color.Lerp(main, black, palette % 2 == 0 ? 0f : 0.35f) * 1.25f; wool.a = 1f;
            soft.Add(wool);
            k.Bone = Skirt;
            Skin(k, hip, wool, girth, -0.52f, 0.225f, 0.195f, 0f, -0.28f, 0.206f, 0.17f, 0f, -0.08f, 0.196f, 0.148f, 0f, 0.05f, 0.174f, 0.128f, 0f, 0.17f, 0.148f, 0.112f, f * 0.35f);
            for (int s = -1; s <= 1; s += 2) k.Box(hip + V(s * 0.17f * girth, -0.1f, 0.085f), V(0.075f, 0.016f, 0.03f), s * 38f, black); // pocket flaps
            Solid(k, hip, girth, 0.085f, 0.172f, 0.127f, 0f, 0.125f, 0.166f, 0.123f, 0f).Skin(black);
            k.Box(hip + V(0f, 0.086f, 0.125f * girth), V(0.045f, 0.038f, 0.014f), 0f, steel);
            k.Bone = Chest;
            Skin(k, hip, wool, girth, 0.15f, 0.142f, 0.105f, f * 0.3f, 0.34f, 0.187f, 0.13f, f * 0.7f, 0.46f, 0.2f, 0.118f, f * 0.95f, 0.53f, 0.11f, 0.085f, f);
            Skin(k, hip, wool, 1f, 0.5f, 0.1f, 0.085f, f - 0.005f, 0.6f, 0.115f, 0.1f, f - 0.02f); // collar, stood up
            k.Box(hip + V(0.06f, 0.2f, 0.105f * girth + f * 0.4f), V(0.012f, 0.26f, 0.014f), 0f, trim, 1f, V(0.02f, 0f, 0.015f + f * 0.4f));
            if (palette % 3 == 1) k.Tube(hip + V(-0.19f, 0.46f, f + 0.03f), hip + V(0.17f, 0.02f, 0.1f), 0.018f, 0.018f, black, 6); // strap
        }
        if (tallOne)
        {
            k.Tube(chest + V(-0.13f, -0.03f, 0.05f), hip + V(0.1f, 0.05f, 0.08f), 0.014f, 0.014f, black, 6);
            k.Tube(chest + V(0.13f, -0.03f, 0.05f), hip + V(-0.1f, 0.05f, 0.08f), 0.014f, 0.014f, black, 6);
            k.Blob(Vector3.Lerp(chest, hip, 0.42f) + V(0f, 0f, 0.095f), V(0.03f, 0.03f, 0.018f), Straight, trim, 8, 4);
            k.Bone = Skirt;
            Skin(k, hip, main, 1f, -0.42f, 0.13f, 0.02f, 0.11f + sway * 0.03f, 0f, 0.09f, 0.03f, 0.075f); // loincloth panel
        }
        if (look == Look.Pilot || armed)
        {
            // Chest rig, pauldrons, spine plate.
            k.Bone = Chest;
            // Breastplates either side of a lit spine, ribs in bands below, a back plate.
            Color dark = Color.Lerp(plate, black, 0.55f);
            var trunk = Solid(k, chest, girth, -0.42f, 0.132f, 0.094f, 0f, -0.33f, 0.128f, 0.094f, 0.002f, -0.22f, 0.152f, 0.108f, 0.006f, -0.1f, 0.178f, 0.122f, 0.01f, -0.03f, 0.18f, 0.11f, 0.002f, 0.02f, 0.13f, 0.085f, -0.004f);
            trunk.Skin(main, 14);
            for (int s = -1; s <= 1; s += 2)
            {
                trunk.side = s;
                Color breast = pilot && s < 0 ? accent : plate;
                trunk.Plate(-0.19f, -0.015f, 12f, 83f, 0.018f, breast, 9f, 4, 6);
                trunk.Plate(-0.175f, -0.15f, 24f, 74f, 0.022f, dark, 0f, 1, 4);
                trunk.Plate(-0.25f, -0.2f, 20f, 82f, 0.011f, dark, 3f, 1, 5);
                trunk.Plate(-0.31f, -0.262f, 26f, 82f, 0.009f, plate, 3f, 1, 5);
                trunk.Plate(-0.37f, -0.322f, 30f, 82f, 0.008f, dark, 3f, 1, 5);
                trunk.Plate(-0.33f, -0.13f, -36f, 6f, 0.008f, dark, 6f, 3, 4);                                  // flank
                trunk.Plate(-0.24f, 0f, 276f, 330f, 0.013f, plate, 8f, 3, 4);                                  // shoulder blade
            }
            trunk.Plate(-0.17f, -0.05f, 87.5f, 92.5f, 0.014f, trim, 0f, 2, 1);
            // Gorget: the neck comes up out of something.
            Solid(k, chest, girth, -0.01f, 0.115f, 0.088f, 0f, 0.035f, 0.088f, 0.08f, 0.002f, 0.075f, 0.077f, 0.078f, 0.008f).Skin(black, 12);
            var gorget = Solid(k, chest, girth, 0f, 0.105f, 0.086f, 0f, 0.075f, 0.079f, 0.08f, 0.008f);
            gorget.Plate(0.015f, 0.07f, 200f, 340f, 0.008f, plate, 0f, 1, 6);
            // Belt with pouches.
            for (int j = 0; j < 5; j++)
            {
                float a = -32f + j * 61f;
                var turn = Quaternion.Euler(0f, 90f - a, 0f);
                k.Box(hip + turn * V(0f, -0.02f, 0f) + V(Mathf.Cos(a * Mathf.Deg2Rad) * 0.162f, 0f, Mathf.Sin(a * Mathf.Deg2Rad) * 0.118f) * girth, V(0.055f, 0.062f, 0.034f), 90f - a, j == 2 ? steel : dark, 0.9f);
            }
        }

        // ── Arms ──
        for (int i = 0; i < 2; i++)
        {
            float side = i == 0 ? -1f : 1f;
            Vector3 s = chest + V(side * (0.182f * girth + (droid ? 0.09f : 0f)), -0.05f, 0f);
            Vector3 e = s + V(side * 0.035f, -0.3f * tall, 0f), w = e + V(side * 0.006f, -0.27f * tall, 0f);
            int arm = i == 0 ? ArmL : ArmR;
            joint[arm] = s; joint[arm + 1] = e;
            k.Bone = arm;
            float t = 0.05f * Mathf.Lerp(1f, girth, 0.6f);
            Color sleeve = coat ? Color.Lerp(main * 1.25f, black, palette % 2 == 0 ? 0f : 0.35f) : main;
            sleeve.a = 1f;
            if (!droid) soft.Add(sleeve);
            bool metal = droid || coat && palette % 2 == 1 && i == 1; // plenty of people here have a bought arm
            Color dark = Color.Lerp(plate, black, 0.55f);
            var u = Limb(k, e, s, armForm, metal ? droid ? 0.66f : 0.86f : tallOne ? 0.84f : Mathf.Lerp(1f, girth, 0.7f), side);
            var l = Limb(k, w, e, foreForm, metal ? droid ? 0.72f : 0.9f : tallOne ? 0.86f : Mathf.Lerp(1f, girth, 0.7f), side);
            if (metal)
            {
                float thick = droid ? 0.025f : 0.03f;
                if (droid) { k.Blob(s, V(0.05f, 0.052f, 0.05f), Straight, plate, 12, 6); k.Blob(s + V(side * 0.045f, 0f, 0f), V(0.008f, 0.022f, 0.022f), Straight, trim, 8, 3); }
                else k.Blob(s, V(t * 1.28f, t * 1.35f, t * 1.25f), Straight, sleeve, 10, 6);
                Strut(u, thick, steel, droid ? plate : dark, pale, trim, false);
                if (!droid) u.Band(0.66f, 1f, 0.012f, sleeve, 2); // cut-off sleeve
                k.Bone = arm + 1;
                Strut(l, thick * 0.9f, steel, droid ? plate : dark, pale, trim, false);
                Hand(k, w, side, droid ? 1f : 1.02f, steel, dark, true);
                continue;
            }
            k.Blob(s, V(t * 1.22f, t * 1.3f, t * 1.22f), Straight, sleeve, 12, 6);                              // deltoid
            u.Skin(sleeve);
            k.Blob(e, V(0.037f, 0.039f, 0.04f) * (tallOne ? 0.86f : 1f), Straight, sleeve, 10, 5);
            k.Bone = arm + 1;
            if (robe)
            {
                k.Tube(e, w, t * 1.0f, t * 1.75f, sleeve, 12);
                k.Tube(e + (w - e) * 0.93f, w + (w - e) * 0.01f, t * 1.74f, t * 1.82f, Color.Lerp(main, trim, 0.25f), 12);
                Hand(k, w + (w - e).normalized * 0.01f, side, 0.95f, flesh, flesh, false);
                continue;
            }
            l.Skin(tallOne ? flesh : hard ? main : sleeve);
            Hand(k, w, side, tallOne ? 1.1f : 1f, hard || coat && palette % 2 == 0 ? black : flesh, plate, hard);
            if (hard)
            {
                bool big = !pilot || i == 0; // the pilot armours one shoulder and keeps the other free
                k.Bone = arm;
                var cap = Limb(k, e, s, armForm, 1.12f * girth, side);
                if (big)
                {
                    // Pauldron: three lames down the arm under a domed top.
                    k.Loft(s + V(side * 0.004f, 0.012f, 0f), Quaternion.Euler(0f, 0f, side * -30f), new[] { V(0f, 0f, 0f), V(0f, 0.03f, 0f), V(0f, 0.054f, 0f), V(0f, 0.066f, 0f) },
                           new[] { new Vector2(0.082f, 0.088f), new Vector2(0.074f, 0.08f), new Vector2(0.046f, 0.052f), new Vector2(0.001f, 0.001f) }, 14, pilot ? accent : plate);
                    cap.Plate(0.84f, 1.02f, -80f, 80f, 0.027f, pilot ? accent : plate, 4f, 2, 8);
                    cap.Plate(0.73f, 0.85f, -74f, 74f, 0.019f, dark, 5f, 1, 7);
                    cap.Plate(0.62f, 0.74f, -66f, 66f, 0.012f, plate, 6f, 1, 7);
                    cap.Plate(0.9f, 0.95f, -34f, 34f, 0.031f, pilot ? pale : trim, 0f, 1, 4);
                }
                else
                {
                    u.Band(0.8f, 0.84f, 0.006f, black);
                    u.Plate(0.6f, 0.95f, -40f, 40f, 0.01f, dark, 10f, 3);
                }
                u.Plate(0.24f, 0.54f, 236f, 330f, 0.009f, dark, 8f, 2);                                        // triceps
                for (int j = 0; j < 3; j++) u.Band(0.06f + j * 0.06f, 0.09f + j * 0.06f, 0.003f, black);
                k.Bone = arm + 1;
                l.Plate(0.9f, 1.06f, 224f, 316f, 0.014f, plate, 8f, 2, 4);                                     // elbow
                l.Plate(0.14f, 0.82f, -70f, 70f, 0.012f, plate, 10f, 4, 6);                                    // bracer, outer
                l.Plate(0.2f, 0.74f, 112f, 236f, 0.008f, dark, 8f, 3, 5);                                      // and inner
                l.Band(0.03f, 0.11f, 0.006f, dark);
                if (pilot && i == 0) { l.Plate(0.3f, 0.62f, -34f, 34f, 0.018f, black, 0f, 2, 4); l.Plate(0.34f, 0.58f, -24f, 24f, 0.021f, trim * 0.8f, 0f, 2, 4); } // wrist screen
                else l.Plate(0.24f, 0.7f, -4f, 4f, 0.016f, trim, 0f, 2, 1);
                if (pilot && i == 1) { k.Tube(l.On(0.2f, 0f, 0.02f), l.On(0.66f, 0f, 0.022f), 0.012f, 0.014f, steel, 8); k.Blob(l.On(0.18f, 0f, 0.02f), Vector3.one * 0.011f, Straight, trim, 8, 4); } // the stunner
            }
            else if (tallOne)
            {
                for (int j = 0; j < 4; j++) l.Band(0.1f + j * 0.12f, 0.18f + j * 0.12f, 0.004f + (j & 1) * 0.002f, j == 2 ? steel : black);
                k.Bone = arm;
                u.Band(0.56f, 0.62f, 0.005f, steel); u.Band(0.585f, 0.595f, 0.007f, trim);
            }
            else
            {
                l.Band(0f, 0.2f, 0.01f, sleeve, 2);                                                            // turned cuff
                l.Band(0.2f, 0.225f, 0.012f, black);
                if (palette % 3 == 0) l.Plate(0.34f, 0.7f, -34f, 34f, 0.011f, trim, 0f, 2, 4);                 // wrist screen
                k.Bone = arm;
                u.Band(0.5f, 0.54f, 0.004f, sleeve); u.Band(0.12f, 0.17f, 0.004f, sleeve);                     // folds
                u.Plate(0.7f, 0.96f, -48f, 48f, 0.012f, Color.Lerp(sleeve, steel, 0.35f), 8f, 2);
            }
        }
        k.Bone = Chest;
        if (armed) // slung across the back; both hands stay free for the bars
        {
            Vector3 grip = chest + V(0f, -0.16f, -0.18f);
            Vector3 aim = V(-0.85f, 0.55f, 0f).normalized;
            k.Tube(grip - aim * 0.26f, grip + aim * 0.2f, 0.034f, 0.028f, black, 6);
            k.Tube(grip + aim * 0.2f, grip + aim * 0.48f, 0.014f, 0.012f, steel, 6);
            k.Tube(grip + aim * 0.02f + V(0f, 0.045f, 0f), grip + aim * 0.16f + V(0f, 0.045f, 0f), 0.014f, 0.014f, trim, 6);
        }

        // ── Heads: who's who from across the street ──
        Vector3 head = chest + V(0f, 0.185f * tall, 0.02f);
        joint[Hips] = joint[Skirt] = hip;
        joint[Chest] = hip + V(0f, 0.1f, 0f);
        joint[Head] = chest + V(0f, 0.04f, 0f);
        if (joint[ThighL] == Vector3.zero) // robed: legs nobody will see
            for (int i = 0; i < 2; i++)
            {
                int bone = i == 0 ? ThighL : ThighR;
                joint[bone] = hip + V(i == 0 ? -0.09f : 0.09f, 0f, 0f);
                joint[bone + 1] = joint[bone] + Vector3.down * thigh;
                joint[bone + 2] = joint[bone + 1] + Vector3.down * shin;
            }
        k.Tube(chest + V(0f, 0.02f, 0f), head + V(0f, -0.05f, -0.01f), droid ? 0.025f : 0.052f * Mathf.Min(1f, girth), droid ? 0.025f : 0.046f, droid ? steel : robe ? black : flesh);
        k.Bone = Head;
        switch (look)
        {
            case Look.Pilot:
                // A flight helmet: brow, wraparound glass, a jaw guard with filters.
                var helm = Solid(k, head, 1f, -0.125f, 0.058f, 0.066f, 0.008f, -0.09f, 0.074f, 0.09f, 0.012f, -0.035f, 0.085f, 0.108f, 0.008f, 0.035f, 0.089f, 0.114f, 0f, 0.08f, 0.08f, 0.103f, -0.006f, 0.108f, 0.058f, 0.077f, -0.012f, 0.124f, 0.03f, 0.042f, -0.016f, 0.129f, 0.001f, 0.001f, -0.018f);
                Color grey = Color.Lerp(plate, black, 0.4f);
                helm.Skin(grey, 16);
                helm.Plate(-0.042f, 0.03f, 8f, 172f, 0.009f, RGB(0.015f, 0.02f, 0.025f), 3f, 3, 12);            // glass
                helm.Plate(-0.049f, -0.043f, 24f, 156f, 0.014f, trim, 0f, 1, 10);                               // light along its lower edge
                helm.Plate(0.034f, 0.104f, 26f, 154f, 0.015f, plate, -6f, 4, 10);                               // brow
                helm.Plate(0.036f, 0.11f, 112f, 126f, 0.018f, accent, 0f, 4, 2);                                // one stripe, off centre
                helm.Plate(-0.122f, -0.054f, 42f, 138f, 0.02f, plate, 14f, 2, 8);                               // jaw
                for (int s = -1; s <= 1; s += 2)
                {
                    helm.side = s;
                    helm.Plate(-0.1f, -0.066f, 50f, 72f, 0.026f, black, 0f, 1, 2);
                    helm.Plate(-0.07f, 0.09f, 282f, 338f, 0.012f, plate, 6f, 3, 4);                             // back quarters
                    k.Tube(head + V(s * 0.05f, -0.088f, 0.1f), head + V(s * 0.068f, -0.1f, 0.066f), 0.017f, 0.02f, steel, 10);
                    k.Blob(head + V(s * 0.05f, -0.088f, 0.1f), Vector3.one * 0.0165f, Straight, black, 10, 4);
                    var ear = Quaternion.Euler(0f, 0f, s * -90f);
                    k.Loft(head + V(s * 0.082f, -0.004f, -0.012f), ear, new[] { Vector3.zero, V(0f, 0.018f, 0f), V(0f, 0.025f, 0f), V(0f, 0.0255f, 0f) },
                           new[] { new Vector2(0.036f, 0.042f), new Vector2(0.034f, 0.04f), new Vector2(0.025f, 0.031f), new Vector2(0.001f, 0.001f) }, 10, black);
                    k.Blob(head + V(s * 0.107f, -0.004f, -0.012f), V(0.003f, 0.012f, 0.012f), Straight, trim, 8, 3);
                }
                k.Tube(head + V(-0.1f, 0.01f, -0.03f), head + V(-0.108f, 0.15f, -0.075f), 0.005f, 0.0025f, black, 5); // aerial
                k.Bone = Chest;
                k.Blob(chest + V(0f, -0.16f, -0.15f), V(0.125f, 0.19f, 0.075f), Straight, black, 10, 6);        // jump pack
                for (int i = -1; i <= 1; i += 2)
                {
                    k.Tube(chest + V(i * 0.085f, -0.38f, -0.2f), chest + V(i * 0.075f, -0.05f, -0.18f), 0.045f, 0.035f, plate);
                    k.Blob(chest + V(i * 0.075f, -0.05f, -0.18f), Vector3.one * 0.036f, Straight, plate, 8, 4);
                    k.Tube(chest + V(i * 0.085f, -0.385f, -0.2f), chest + V(i * 0.085f, -0.36f, -0.2f), 0.047f, 0.047f, trim);
                }
                k.Box(chest + V(0f, -0.2f, -0.228f), V(0.02f, 0.14f, 0.012f), 0f, trim);
                break;
            case Look.Settler:
                k.Blob(head, V(0.077f, 0.108f, 0.095f), Straight, flesh, 12, 8);
                k.Blob(head + V(0f, -0.055f, 0.025f), V(0.055f, 0.05f, 0.065f), Straight, flesh, 10, 5); // jaw
                Color mane = hair[palette % 3];
                if (palette % 3 == 0) // swept back
                    k.Blob(head + V(0f, 0.035f, -0.025f), V(0.086f, 0.092f, 0.1f), Quaternion.Euler(-18f, 0f, 0f), mane, 12, 6);
                else if (palette % 3 == 1) // shaved sides, a lit crest
                {
                    k.Blob(head + V(0f, 0.055f, -0.02f), V(0.03f, 0.085f, 0.1f), Straight, mane, 8, 6);
                    k.Tube(head + V(0f, 0.12f, 0.055f), head + V(0f, 0.12f, -0.09f), 0.008f, 0.008f, trim, 6);
                }
                else // hood
                {
                    k.Blob(head + V(0f, 0.012f, -0.035f), V(0.112f, 0.135f, 0.115f), Straight, main * 1.25f + new Color(0f, 0f, 0f, 1f), 12, 7);
                    k.Blob(head + V(0f, -0.005f, 0.035f), V(0.078f, 0.1f, 0.062f), Straight, black, 10, 6);
                }
                k.Box(head + V(0f, 0.008f, 0.092f), V(0.13f, 0.028f, 0.02f), 0f, black, 0.95f);                 // visor
                k.Box(head + V(0f, 0.016f, 0.1f), V(0.115f, 0.01f, 0.016f), 0f, trim);
                if (palette % 2 == 1) k.Blob(head + V(0f, -0.055f, 0.055f), V(0.05f, 0.036f, 0.05f), Straight, black, 8, 5); // rebreather
                break;
            case Look.Robed:
                k.Blob(head + V(0f, 0.01f, -0.025f), V(0.125f, 0.155f, 0.14f), Quaternion.Euler(12f, 0f, 0f), main, 14, 8);
                k.Blob(head + V(0f, -0.015f, 0.05f), V(0.083f, 0.115f, 0.075f), Straight, black, 12, 7);
                for (int i = -1; i <= 1; i += 2)
                    k.Box(head + V(i * 0.03f, 0.0f, 0.122f), V(0.026f, 0.007f, 0.01f), 0f, trim);
                break;
            case Look.Tall:
                k.Blob(head + V(0f, 0.035f, -0.035f), V(0.07f, 0.105f, 0.14f), Quaternion.Euler(-28f, 0f, 0f), flesh, 12, 8);
                k.Blob(head + V(0f, -0.04f, 0.045f), V(0.045f, 0.06f, 0.05f), Straight, flesh, 10, 5);
                for (int i = -1; i <= 1; i += 2)
                {
                    k.Blob(head + V(i * 0.04f, 0.0f, 0.075f), V(0.02f, 0.012f, 0.014f), Quaternion.Euler(0f, 0f, i * 24f), trim, 8, 4);
                    Vector3 a0 = head + V(i * 0.05f, 0.05f, -0.12f), a1 = a0 + V(i * 0.035f, -0.17f, -0.06f), a2 = a1 + V(-i * 0.01f, -0.24f, 0.02f - sway * 0.02f);
                    Bone(k, a0, a1, 0.04f, 0.034f, flesh);
                    Bone(k, a1, a2, 0.034f, 0.01f, flesh);
                    k.Tube(a1, a1 + (a2 - a1) * 0.08f, 0.038f, 0.037f, steel);
                }
                break;
            case Look.Guard:
                k.Blob(head, V(0.105f, 0.128f, 0.125f), Straight, main, 14, 8);
                k.Blob(head + V(0f, 0.035f, 0.01f), V(0.112f, 0.105f, 0.128f), Quaternion.Euler(-10f, 0f, 0f), plate, 14, 8);
                var hood = Solid(k, head, 1f, -0.12f, 0.07f, 0.08f, 0.006f, -0.04f, 0.102f, 0.121f, 0.004f, 0.05f, 0.108f, 0.128f, 0.004f, 0.11f, 0.07f, 0.09f, 0f);
                hood.Plate(-0.032f, -0.012f, 28f, 152f, 0.012f, trim, 0f, 1, 10);
                hood.Plate(0f, 0.09f, 34f, 146f, 0.012f, Color.Lerp(plate, black, 0.5f), 0f, 3, 8);
                hood.Plate(-0.115f, -0.045f, 44f, 136f, 0.014f, plate, 12f, 2, 7);
                for (int s = -1; s <= 1; s += 2) { hood.side = s; hood.Plate(-0.09f, 0.04f, -28f, 24f, 0.013f, Color.Lerp(plate, black, 0.5f), 6f, 2, 4); }
                k.Blob(head + V(0f, -0.075f, 0.07f), V(0.055f, 0.045f, 0.055f), Straight, black, 8, 5);
                break;
            case Look.Droid:
                {
                    // A narrow skull, a brow over one bar of light, a jaw with nothing to say.
                    var skull = Solid(k, head, 1f, -0.105f, 0.03f, 0.05f, 0.012f, -0.07f, 0.052f, 0.075f, 0.012f, -0.01f, 0.063f, 0.088f, 0.004f, 0.05f, 0.068f, 0.098f, -0.006f, 0.095f, 0.052f, 0.078f, -0.014f, 0.116f, 0.022f, 0.036f, -0.02f, 0.119f, 0.001f, 0.001f, -0.02f);
                    Color dark = Color.Lerp(plate, black, 0.55f);
                    skull.Skin(dark, 14);
                    skull.Plate(0.02f, 0.105f, 30f, 150f, 0.014f, plate, -4f, 3, 8);
                    skull.Plate(-0.016f, 0.008f, 34f, 146f, 0.006f, black, 0f, 1, 8);
                    skull.Plate(-0.009f, 0.002f, 44f, 136f, 0.009f, trim, 0f, 1, 7);
                    skull.Plate(-0.1f, -0.03f, 52f, 128f, 0.013f, plate, 10f, 2, 5);
                    for (int s = -1; s <= 1; s += 2)
                    {
                        skull.side = s;
                        skull.Plate(-0.05f, 0.07f, -40f, 16f, 0.01f, plate, 6f, 2, 4);
                        k.Tube(head + V(s * 0.03f, -0.14f, -0.02f), head + V(s * 0.035f, -0.06f, -0.055f), 0.006f, 0.006f, pale, 5);
                        k.Blob(head + V(s * 0.077f, 0.0f, 0.004f), V(0.006f, 0.017f, 0.017f), Straight, trim, 8, 3);
                    }
                }
                k.Tube(head + V(-0.07f, 0.02f, -0.03f), head + V(-0.08f, 0.24f, -0.05f), 0.007f, 0.004f, steel, 5);
                break;
        }
        var mesh = k.Build("Figure " + look);
        mesh.boneWeights = k.Weights();
        if (droid) soft.Clear();
        mesh.uv2 = k.Cloth(soft);
        var bind = new Matrix4x4[Bones];
        for (int i = 0; i < Bones; i++) bind[i] = Matrix4x4.Translate(-joint[i]);
        mesh.bindposes = bind;
        return new Kit { mesh = mesh, joint = joint, thigh = thigh, shin = shin, armed = armed, robe = robe };
    }

    // A one-seat hover bike, riding at the height the Ride pose sits. The law's
    // is black and carries lamps.
    static readonly Mesh[] bikes = new Mesh[2];
    public static Mesh Bike(bool law = false)
    {
        int which = law ? 1 : 0;
        if (bikes[which] != null) return bikes[which];
        var k = new KitMesh(3f);
        Color body = law ? RGB(0.07f, 0.08f, 0.1f) : RGB(0.42f, 0.13f, 0.05f), dark = RGB(0.05f, 0.05f, 0.06f), metal = RGB(0.28f, 0.3f, 0.33f);
        Color hot = Neon(1f, 0.55f, 0.2f), blue = law ? Neon(1f, 0.15f, 0.12f) : Neon(0.25f, 0.9f, 1f);
        var flat = Quaternion.Euler(90f, 0f, 0f);
        k.Loft(V(0f, 0.42f, 0f), flat, new[] { V(0f, -1.15f, 0f), V(0f, -0.9f, 0f), V(0f, -0.3f, 0.02f), V(0f, 0.45f, 0f), V(0f, 1.15f, 0.06f), V(0f, 1.75f, 0.1f), V(0f, 1.8f, 0.1f) },
               new[] { new Vector2(0.05f, 0.05f), new Vector2(0.17f, 0.13f), new Vector2(0.18f, 0.15f), new Vector2(0.2f, 0.19f), new Vector2(0.13f, 0.12f), new Vector2(0.05f, 0.05f), Vector2.one * 0.002f }, 12, body);
        k.Blob(V(0f, 0.6f, -0.32f), V(0.13f, 0.06f, 0.42f), Quaternion.Euler(6f, 0f, 0f), dark, 10, 5);
        for (int i = -1; i <= 1; i += 2)
        {
            k.Tube(V(i * 0.1f, 0.4f, 0.85f), V(i * 0.27f, 0.36f, 1.75f), 0.035f, 0.028f, metal, 6);
            k.Loft(V(i * 0.29f, 0.34f, 2.0f), flat, new[] { V(0f, -0.42f, 0f), V(0f, -0.1f, 0f), V(0f, 0.42f, 0f) },
                   new[] { new Vector2(0.02f, 0.08f), new Vector2(0.045f, 0.17f), new Vector2(0.01f, 0.03f) }, 10, body);
            k.Box(V(i * 0.34f, 0.32f, 1.95f), V(0.01f, 0.02f, 0.5f), 0f, blue);
            k.Loft(V(i * 0.3f, 0.36f, -0.85f), flat, new[] { V(0f, -0.6f, 0f), V(0f, -0.45f, 0f), V(0f, 0.2f, 0f), V(0f, 0.65f, 0f) },
                   new[] { Vector2.one * 0.1f, Vector2.one * 0.13f, Vector2.one * 0.15f, Vector2.one * 0.05f }, 12, metal);
            k.Blob(V(i * 0.3f, 0.36f, -1.44f), V(0.09f, 0.09f, 0.02f), Straight, hot, 10, 4);
            k.Tube(V(i * 0.05f, 0.55f, 0.75f), V(i * 0.29f, 0.93f, 0.5f), 0.022f, 0.018f, dark, 6);
            k.Box(V(i * 0.2f, 0.2f, 0.2f), V(0.04f, 0.025f, 1.3f), 0f, blue);
            if (law) k.Blob(V(i * 0.1f, 0.78f, -1.05f), V(0.06f, 0.05f, 0.06f), Straight, i < 0 ? Neon(1f, 0.1f, 0.1f) : Neon(0.15f, 0.35f, 1f), 8, 4);
        }
        k.Blob(V(0f, 0.44f, 1.62f), V(0.045f, 0.03f, 0.05f), Straight, KitMesh.Glow(RGB(1f, 0.95f, 0.8f)), 8, 4); // headlamp
        bikes[which] = k.Build(law ? "Law speeder" : "Speeder");
        return bikes[which];
    }
}
