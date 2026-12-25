using System.Collections.Generic;
using UnityEngine;

// How each world builds. One class per culture, all in ArchKorrath.cs and its
// neighbours: palette, houses, works, downtown giants, a great hall, and what
// stands along the street. Settlement.cs decides where things go; this decides
// what they are. The test for any new form: grey, at 800 m, whose is it?
public abstract class Architecture
{
    public delegate void Draw(Pen p);

    public class Form
    {
        public string name;
        public Grade grade;
        public Draw draw;
    }

    protected static Form F(string name, Grade grade, Draw draw) => new Form { name = name, grade = grade, draw = draw };

    public Color[] walls;
    public Color trim, plaza, lit, dark = RGB(0.05f, 0.05f, 0.06f), accent, paving, kerb;
    public Form hall;
    public Form[] crown; // the skyline: see ArchCrowns.cs
    public Form[] core, edge, village; // repeats weight the draw
    public Color[] cloths, neon; // awnings; signs
    public bool ruined;
    public string[] names;

    static readonly Dictionary<WeatherKind, Architecture> all = new Dictionary<WeatherKind, Architecture>();

    public static Architecture Of(WeatherKind k)
    {
        Architecture a;
        if (all.TryGetValue(k, out a)) return a;
        switch (k)
        {
            case WeatherKind.Dust:   a = new ArchTitanhold(); break;
            case WeatherKind.Snow:   a = new ArchVessa(); break;
            case WeatherKind.Cloud:  a = new ArchKorrath(); break;
            case WeatherKind.Aurora: a = new ArchLumen(); break;
            case WeatherKind.Ember:  a = new ArchEmberfall(); break;
            default:                 a = new ArchUmbra(); break;
        }
        all[k] = a;
        return a;
    }

    protected static Color RGB(float r, float g, float b) => new Color(r, g, b, 1f);
    protected static Color Lit(float r, float g, float b, float amount = 1f) => KitMesh.Glow(new Color(r, g, b), amount);

    // This world's walls, no two quite the same.
    protected Color Wall(Pen p) => Tone(walls[p.rng.Next(walls.Length)], p.R(0.9f, 1.08f));
    public static Color Tone(Color c, float k) => new Color(c.r * k, c.g * k, c.b * k, c.a);

    // ── The street ───────────────────────────────────────────────────────────

    public abstract void Lamp(Pen p);              // stands at the pen, its road side is -z
    public abstract void Stall(Pen p, Color cloth);
    public abstract void Planter(Pen p);
    public abstract void Bench(Pen p);
    public abstract void Edge(Pen p, float len, int i); // one length of whatever rings a capital
    public virtual void Paving(Pen p, float half, float len, bool village) { }
    public virtual void SignPost(Pen p, bool tall)
    {
        p.Box(0f, 0f, 0f, 0.7f, 0.5f, 0.7f, trim, 0.8f);
        p.Box(0f, 0.5f, 0f, 0.16f, tall ? 1.4f : 2.4f, 0.16f, trim);
    }
    public virtual void Plaza(Pen p, float r) { }

    // The two doors you can walk up to. The shell is the culture's; the vault
    // door, the lift and the lettering are the same everywhere you go.
    public abstract void BankShell(Pen p, Color stone, Color gold);
    public abstract void GarageShell(Pen p, Color wall);
    public virtual float BankSignY => 15.2f;
    public virtual float BankSignZ => -3.2f;

    // What they fly: about 6 m, nose along +z.
    public virtual void Craft(Pen p) { }

    // What is left of a lot in a silenced city.
    public virtual void Rubble(Pen p, bool all) { }
}

// A KitMesh that remembers its lofts. Those come with a sliver of texture round
// them however wide they are; Wrap() gives a town's walls the grain at its true size.
public class TownKit : KitMesh
{
    struct Run { public int v0, v1, n; public float round; }
    readonly List<Run> runs = new List<Run>();
    readonly float grain;

    public TownKit(float texel) : base(texel) { grain = texel; }

    public void Note(Vector2[] rad, int n)
    {
        float r = 0f;
        foreach (var q in rad) r = Mathf.Max(r, (q.x + q.y) * 0.5f);
        runs.Add(new Run { v0 = VertexCount, v1 = VertexCount + rad.Length * (n + 1), n = n, round = 2f * Mathf.PI * r / grain });
    }

    public void Wrap(Mesh m)
    {
        var uv = new List<Vector2>();
        m.GetUVs(0, uv);
        foreach (var r in runs)
            for (int i = r.v0; i < r.v1; i++) uv[i] = new Vector2((i - r.v0) % (r.n + 1) / (float)r.n * r.round, uv[i].y);
        m.SetUVs(0, uv);
    }
}

// Draws one building in its own frame: x across the front, y up, z away from
// the street, all scaled by s. Round things go through Loft, which costs a
// fifth of what a stack of Cyl and Dome does.
public class Pen
{
    public readonly KitMesh k;
    public readonly System.Random rng;
    public readonly float yaw, s;
    readonly Vector3 at;
    readonly Quaternion q;

    public Pen(KitMesh k, Vector3 at, float yaw, float s, System.Random rng)
    {
        this.k = k; this.at = at; this.yaw = yaw; this.s = s; this.rng = rng;
        q = Quaternion.Euler(0f, yaw, 0f);
    }

    // The same lot seen from a corner of it.
    public Pen On(float x, float y, float z, float turn = 0f, float scale = 1f) => new Pen(k, P(x, y, z), yaw + turn, s * scale, rng);

    public Vector3 P(float x, float y, float z) => at + q * new Vector3(x, y, z) * s;
    public float R(float a, float b) => a + (b - a) * (float)rng.NextDouble();
    public int N(int a, int b) => rng.Next(a, b + 1);
    public bool Odds(double chance) => rng.NextDouble() < chance;

    public void Box(float x, float y, float z, float w, float h, float d, Color c, float taper = 1f, float turn = 0f)
        => k.Box(P(x, y, z), new Vector3(w, h, d) * s, yaw + turn, c, taper);

    // A box you can see the underside of.
    public void Beam(float x, float y, float z, float w, float h, float d, Color c, float taper = 1f, float turn = 0f)
        => Slab(x, y + h * 0.5f, z, 0f, turn, 0f, w, h, d, c, taper);

    // A box whose top has slid by (lx, lz).
    public void Push(float x, float y, float z, float w, float h, float d, float lx, float lz, Color c, float taper = 1f, float turn = 0f)
        => k.Box(P(x, y, z), new Vector3(w, h, d) * s, yaw + turn, c, taper, q * Quaternion.Euler(0f, turn, 0f) * new Vector3(lx, 0f, lz) * s);

    // About its own middle, at any angle.
    public void Slab(float x, float y, float z, float ax, float ay, float az, float w, float h, float d, Color c, float taper = 1f)
        => k.Slab(P(x, y, z), q * Quaternion.Euler(0f, ay, 0f) * Quaternion.Euler(ax, 0f, az), new Vector3(w, h, d) * s, c, taper);

    // Asks for `n` sides and gets what its girth is worth: nobody counts the
    // facets on a lamp post, and a capital has hundreds of them.
    void Loft(Vector3 o, Quaternion rot, Vector3[] mid, Vector2[] rad, int n, Color c)
    {
        float girth = 0f;
        foreach (var r in rad) girth = Mathf.Max(girth, r.x, r.y);
        n = Mathf.Min(n, 5 + (int)(girth * 1.7f));
        var town = k as TownKit;
        if (town != null) town.Note(rad, n);
        k.Loft(o, rot, mid, rad, n, c);
    }

    // Hard-edged prism, up to six sides.
    public void Ngon(float x, float y, float z, float r0, float r1, float h, int n, Color c, float turn = 0f)
        => k.Cyl(P(x, y, z), r0 * s, r1 * s, h * s, n, c, turn - yaw);

    // Lathe work. yr: height, radius, height, radius... `Turned` keeps every
    // edge crisp, `Smooth` runs them together.
    public void Turned(float x, float y, float z, int n, Color c, params float[] yr) => Lathe(Quaternion.identity, x, y, z, n, c, true, yr);
    public void Smooth(float x, float y, float z, int n, Color c, params float[] yr) => Lathe(Quaternion.identity, x, y, z, n, c, false, yr);

    public void Lathe(Quaternion tilt, float x, float y, float z, int n, Color c, bool crisp, float[] yr)
    {
        int points = yr.Length / 2, rings = crisp ? points * 2 - 2 : points;
        var mid = new Vector3[rings];
        var rad = new Vector2[rings];
        for (int i = 0; i < rings; i++)
        {
            int j = crisp ? (i + 1) / 2 : i;
            mid[i] = Vector3.up * yr[j * 2] * s;
            rad[i] = Vector2.one * Mathf.Max(0.01f, yr[j * 2 + 1] * s);
        }
        Loft(P(x, y, z), q * tilt, mid, rad, n, c);
    }

    public void Dome(float x, float y, float z, float r, float h, int n, Color c)
        => Smooth(x, y, z, n, c, 0f, r, h * 0.38f, r * 0.925f, h * 0.71f, r * 0.7f, h * 0.92f, r * 0.38f, h, 0.02f);

    // Flat hoop lying level: a floating ring, a balcony.
    public void Ring(float x, float y, float z, float r, float thick, float tall, int n, Color c)
        => Turned(x, y, z, n, c, 0f, r - thick, 0f, r, tall, r, tall, r - thick, 0f, r - thick);

    // The same tilted, and round enough not to need the corners.
    public void Ring(Quaternion tilt, float x, float y, float z, float r, float thick, float tall, int n, Color c)
        => Lathe(tilt, x, y, z, n, c, false, new[] { tall * 0.5f, r - thick, 0f, r - thick * 0.5f, tall * 0.5f, r, tall, r - thick * 0.5f, tall * 0.5f, r - thick });

    // A strap round something, bevelled; there is nothing behind it.
    public void Band(float x, float y, float z, float r, float thick, float tall, int n, Color c)
        => Smooth(x, y, z, n, c, 0f, r - thick, tall * 0.4f, r, tall * 0.6f, r, tall, r - thick);

    // A round pane facing out of the wall; turn 0 looks at the street.
    public void Disc(float x, float y, float z, float turn, float r, Color c, int n = 8)
        => Lathe(Quaternion.Euler(0f, turn, 0f) * Quaternion.Euler(-90f, 0f, 0f), x, y, z, n, c, false, new[] { 0f, r, 0.06f, 0.01f });

    public void Port(float x, float y, float z, float turn, float r, Color rim, Color glass)
    {
        Lathe(Quaternion.Euler(0f, turn, 0f) * Quaternion.Euler(-90f, 0f, 0f), x, y, z, 7, rim, false, new[] { -0.1f, r * 1.4f, 0.24f, r * 1.1f });
        Vector3 o = Quaternion.Euler(0f, turn, 0f) * Vector3.back * 0.16f;
        Disc(x + o.x * 1.3f, y + o.y, z + o.z * 1.3f, turn, r * 0.98f, glass, 7);
    }

    // A long rounded body lying down, bow along its own +z.
    // Per station: along, half width, half height, rise of the middle.
    public void Hull(float x, float y, float z, float turn, int n, Color c, params float[] st)
    {
        int rings = st.Length / 4;
        var mid = new Vector3[rings];
        var rad = new Vector2[rings];
        for (int i = 0; i < rings; i++)
        {
            mid[i] = new Vector3(0f, st[i * 4], -st[i * 4 + 3]) * s;
            rad[i] = new Vector2(Mathf.Max(0.02f, st[i * 4 + 1]), Mathf.Max(0.02f, st[i * 4 + 2])) * s;
        }
        Loft(P(x, y, z), q * Quaternion.Euler(0f, turn, 0f) * Quaternion.Euler(90f, 0f, 0f), mid, rad, n, c);
    }

    // A blade or leaf growing from the ground: `out0`..`out2` say how far it
    // leans off its foot at the bottom, the belly and the tip.
    public void Petal(float x, float y, float z, float turn, float h, float w, float thick, float belly, float tip, Color c, int rings = 6, int n = 6, float blunt = 0f)
    {
        var mid = new Vector3[rings];
        var rad = new Vector2[rings];
        for (int i = 0; i < rings; i++)
        {
            float t = i / (float)(rings - 1), u = 1f - t;
            float swell = Mathf.Lerp(Mathf.Pow(Mathf.Max(0f, Mathf.Sin(Mathf.PI * (0.16f + 0.84f * t))), 0.75f), 1f, blunt * u);
            mid[i] = new Vector3(0f, h * t, 2f * u * t * belly * 2f + t * t * tip) * s;
            rad[i] = new Vector2(w * swell + 0.02f, thick * (0.25f + 0.75f * u) * swell + 0.02f) * s;
        }
        Loft(P(x, y, z), q * Quaternion.Euler(0f, turn, 0f), mid, rad, n, c);
    }

    // The same stood on its end: height, half width, half depth, slide in z.
    public void Upright(float x, float y, float z, float turn, int n, Color c, params float[] st)
    {
        int rings = st.Length / 4;
        var mid = new Vector3[rings];
        var rad = new Vector2[rings];
        for (int i = 0; i < rings; i++)
        {
            mid[i] = new Vector3(0f, st[i * 4], st[i * 4 + 3]) * s;
            rad[i] = new Vector2(Mathf.Max(0.02f, st[i * 4 + 1]), Mathf.Max(0.02f, st[i * 4 + 2])) * s;
        }
        Loft(P(x, y, z), q * Quaternion.Euler(0f, turn, 0f), mid, rad, n, c);
    }

    public void Tube(float x0, float y0, float z0, float x1, float y1, float z1, float r0, float r1, Color c, int n = 5)
    {
        Vector3 a = P(x0, y0, z0), d = P(x1, y1, z1) - a;
        Loft(a, Quaternion.FromToRotation(Vector3.up, d), new[] { Vector3.zero, Vector3.up * d.magnitude }, new[] { Vector2.one * r0 * s, Vector2.one * r1 * s }, n, c);
    }

    // An egg. One that would run underground is cut off flat there instead:
    // Breakage takes a building's lowest corner for the street.
    public void Blob(float x, float y, float z, float rx, float ry, float rz, Color c, int n = 7, int rows = 4)
    {
        Vector3 o = P(x, y, z);
        var mid = new Vector3[rows + 1];
        var rad = new Vector2[rows + 1];
        for (int j = 0; j <= rows; j++)
        {
            float a = (j / (float)rows - 0.5f) * Mathf.PI;
            mid[j] = Vector3.up * Mathf.Max(Mathf.Sin(a) * ry * s, -0.2f - o.y);
            rad[j] = new Vector2(rx, rz) * Mathf.Max(0.001f, Mathf.Cos(a)) * s;
        }
        Loft(o, q, mid, rad, n, c);
    }

    // Part of a hoop standing on edge, of round bar. Degrees from +x over the top.
    public void Hoop(float x, float y, float z, float turn, float r, float bar, int n, Color c, float from = 0f, float to = 180f)
    {
        Vector3 along = Quaternion.Euler(0f, turn, 0f) * Vector3.right;
        float lap = bar * 0.5f / r; // so the outside of the bend stays shut
        for (int i = 0; i < n; i++)
        {
            float a = Mathf.Lerp(from, to, i / (float)n) * Mathf.Deg2Rad, b = Mathf.Lerp(from, to, (i + 1f) / n) * Mathf.Deg2Rad;
            float ax = Mathf.Cos(a) * r, ay = Mathf.Sin(a) * r, bx = Mathf.Cos(b) * r, by = Mathf.Sin(b) * r, dx = (bx - ax) * lap, dy = (by - ay) * lap;
            ax -= dx; ay -= dy; bx += dx; by += dy;
            Tube(x + along.x * ax, y + ay, z + along.z * ax, x + along.x * bx, y + by, z + along.z * bx, bar, bar, c, 8);
        }
    }

    // The same in cut stone.
    public void Arch(float x, float y, float z, float turn, float r, float thick, float deep, int n, Color c, float from = 0f, float to = 180f)
    {
        float step = (to - from) / n, len = 2f * r * Mathf.Sin(step * 0.5f * Mathf.Deg2Rad) * 1.12f;
        Vector3 along = Quaternion.Euler(0f, turn, 0f) * Vector3.right;
        for (int i = 0; i < n; i++)
        {
            float a = from + step * (i + 0.5f), ca = Mathf.Cos(a * Mathf.Deg2Rad) * r;
            Slab(x + along.x * ca, y + Mathf.Sin(a * Mathf.Deg2Rad) * r, z + along.z * ca, 0f, turn, a, thick, len, deep, c);
        }
    }

    // Lit panes on the walls of a Box with these same numbers.
    public void Panes(float x, float y, float z, float w, float h, float d, int rows, int cols, Color lit, Color dark, float chance, float turn = 0f)
        => k.Windows(P(x, y, z), new Vector3(w, h, d) * s, yaw + turn, rows, cols, lit, dark, chance, rng);

    public void PaneRing(float x, float y, float z, float r, int n, float w, float h, Color lit, Color dark, float chance)
        => k.WindowRing(P(x, 0f, z), r * s, y * s, n, w * s, h * s, lit, dark, chance, rng);

    // Four posts and their bracing, from y0 up.
    public void Lattice(float x, float y, float z, float w0, float w1, float h, int bays, float bar, Color c, float turn = 0f)
    {
        var o = On(x, y, z, turn);
        for (int i = 0; i < 4; i++)
        {
            float a = i * 90f * Mathf.Deg2Rad + Mathf.PI * 0.25f, b = a + Mathf.PI * 0.5f;
            float ax = Mathf.Cos(a) * 0.7071f, az = Mathf.Sin(a) * 0.7071f, bx = Mathf.Cos(b) * 0.7071f, bz = Mathf.Sin(b) * 0.7071f;
            o.Tube(ax * w0, 0f, az * w0, ax * w1, h, az * w1, bar, bar, c, 4);
            for (int j = 0; j < bays; j++)
            {
                float t0 = j / (float)bays, t1 = (j + 1f) / bays, r0 = Mathf.Lerp(w0, w1, t0), r1 = Mathf.Lerp(w0, w1, t1);
                if ((i + j) % 2 == 0) o.Tube(ax * r0, h * t0, az * r0, bx * r1, h * t1, bz * r1, bar * 0.55f, bar * 0.55f, c, 3);
                else o.Tube(bx * r0, h * t0, bz * r0, ax * r1, h * t1, az * r1, bar * 0.55f, bar * 0.55f, c, 3);
            }
        }
    }

    // A collider. Walls must be honest, so every form lists its own.
    public void Solid(float x, float y, float z, float w, float h, float d, float turn = 0f)
        => k.Solidify(P(x, y, z), new Vector3(w, h, d) * s, yaw + turn);

    // Something that leans from one foot to one head, in `n` steps.
    public void SolidLean(float x0, float y0, float z0, float x1, float y1, float z1, float w, float d, int n, float turn = 0f)
    {
        for (int i = 0; i < n; i++)
        {
            float t = (i + 0.5f) / n;
            Solid(Mathf.Lerp(x0, x1, t), Mathf.Lerp(y0, y1, i / (float)n), Mathf.Lerp(z0, z1, t), w, (y1 - y0) / n + 0.05f, d, turn);
        }
    }

    // A person-sized door in real metres, whatever the building's scale.
    public void Door(float z, Color frame, Color hole, Color light, float width = 3f, float x = 0f, float y = 0f)
    {
        Vector3 o = P(x, y, z);
        k.Box(o, new Vector3(width + 0.9f, 3.5f, 0.7f), yaw, frame, 0.96f);
        k.Box(o + q * (Vector3.back * 0.34f), new Vector3(width, 2.9f, 0.1f), yaw, hole);
        k.Box(o + q * new Vector3(0f, 3f, -0.5f), new Vector3(width + 1.2f, 0.28f, 1.3f), yaw, light);
    }

    // Somebody's freighter, in for the day. Sits on a deck at height y.
    public void Freighter(float y, float size, Color body, Color wing, Color glass, float turn = 0f)
    {
        var o = On(0f, y, 0f, turn, size);
        o.Hull(0f, 2.4f, 0f, 0f, 8, body, -6.5f, 1.6f, 1.2f, 0.2f, -5.5f, 3f, 1.6f, 0f, 1f, 3.2f, 1.7f, 0f, 5f, 1.8f, 1f, -0.2f, 7.5f, 0.4f, 0.3f, -0.5f);
        o.Box(0f, 2f, -2.5f, 16f, 0.7f, 5f, wing, 0.8f);
        o.Hull(0f, 3.6f, 1.6f, 0f, 6, glass, -1.6f, 0.4f, 0.2f, 0f, 0f, 1.2f, 0.9f, 0f, 2.6f, 0.3f, 0.2f, -0.3f);
        for (int i = -1; i <= 1; i += 2)
        {
            o.Hull(i * 5.6f, 2.2f, -3f, 0f, 6, wing, -3f, 0.7f, 0.7f, 0f, 2.4f, 1.1f, 1.1f, 0f, 3.4f, 0.6f, 0.6f, 0f);
            o.Box(i * 2.4f, 0f, 2f, 0.4f, 1.6f, 0.4f, wing);
        }
        o.Box(0f, 0f, -4.6f, 0.4f, 1.6f, 0.4f, wing);
        o.Solid(0f, 0f, 0f, 8f, 4.6f, 14f);
    }
}
