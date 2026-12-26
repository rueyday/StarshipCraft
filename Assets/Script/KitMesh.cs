using System.Collections.Generic;
using UnityEngine;

// Accumulates simple solids into one mesh — a whole town, or a chunk's worth of
// boulders, in a single draw. Every face is flipped to point away from its own
// solid's middle, so callers never think about winding. Vertex alpha is the
// World shader's glow mask: use Glow() for anything that should light up.
public class KitMesh
{
    readonly List<Vector3> v = new List<Vector3>();
    readonly List<Vector3> n = new List<Vector3>();
    readonly List<Vector2> uv = new List<Vector2>();
    readonly List<Color> c = new List<Color>();
    readonly List<int> t = new List<int>();
    readonly float texel;

    public struct Solid { public Vector3 center, size; public float yaw; }
    public readonly List<Solid> Solids = new List<Solid>(); // box colliders the owner should add

    public KitMesh(float texel) { this.texel = texel; }

    // For skinned meshes: set Bone, then draw; each vertex follows one bone.
    public int Bone;
    List<int> bones;
    public void Rig() { bones = new List<int>(); }
    public BoneWeight[] Weights()
    {
        var w = new BoneWeight[bones.Count];
        for (int i = 0; i < w.Length; i++) { w[i].boneIndex0 = bones[i]; w[i].weight0 = 1f; }
        return w;
    }

    public int VertexCount => v.Count;
    public int IndexCount => t.Count;

    // Forget everything drawn since the mesh was this big.
    public void Rewind(int vertices, int indices)
    {
        v.RemoveRange(vertices, v.Count - vertices);
        n.RemoveRange(vertices, n.Count - vertices);
        uv.RemoveRange(vertices, uv.Count - vertices);
        c.RemoveRange(vertices, c.Count - vertices);
        t.RemoveRange(indices, t.Count - indices);
    }

    // Which run of the mesh is which building: everything drawn (and every wall
    // added) after Part() belongs to it, until the next one. See Breakage.
    public struct Piece { public int v0, v1, t0, t1, s0, s1; public Grade grade; public bool gone, sits; public float low; } // sits: ground is at low, not at the lowest vertex
    readonly List<Piece> runs = new List<Piece>();

    // gone: leaves nothing standing (a bridge span, not a house). Returns its number.
    public int Part(Grade grade, bool gone = false)
    {
        if (runs.Count == 0 && (v.Count > 0 || Solids.Count > 0)) runs.Add(new Piece { grade = Grade.Fixed });
        runs.Add(new Piece { v0 = v.Count, t0 = t.Count, s0 = Solids.Count, grade = grade, gone = gone });
        return runs.Count - 1;
    }

    public int Parts => runs.Count;

    public Piece[] Pieces()
    {
        if (runs.Count == 0) runs.Add(new Piece { grade = Grade.Fixed });
        var all = runs.ToArray();
        for (int i = 0; i < all.Length; i++)
        {
            bool last = i == all.Length - 1;
            all[i].v1 = last ? v.Count : all[i + 1].v0;
            all[i].t1 = last ? t.Count : all[i + 1].t0;
            all[i].s1 = last ? Solids.Count : all[i + 1].s0;
        }
        return all;
    }

    // Marks every vertex in one of these colours as cloth: the shader dulls it.
    public Vector2[] Cloth(List<Color> soft)
    {
        var w = new Vector2[c.Count];
        for (int i = 0; i < w.Length; i++)
            foreach (var s in soft)
                if (Mathf.Abs(c[i].r - s.r) + Mathf.Abs(c[i].g - s.g) + Mathf.Abs(c[i].b - s.b) < 0.004f) { w[i].x = 1f; break; }
        return w;
    }

    public static Color Glow(Color col, float amount = 1f)
        => new Color(col.r, col.g, col.b, 1f - Mathf.Clamp01(amount));

    public Mesh Build(string name)
    {
        var m = new Mesh { name = name };
        foreach (var _ in Into(m)) { }
        return m;
    }

    // The same a step at a time: a city in one go is a frame or two in a browser.
    public System.Collections.IEnumerable Into(Mesh m)
    {
        if (v.Count > 65000) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
        m.SetVertices(v);
        yield return null;
        m.SetNormals(n);
        m.SetUVs(0, uv);
        yield return null;
        m.SetColors(c);
        yield return null;
        m.SetTriangles(t, 0);
        m.RecalculateBounds();
    }

    // round: per-axis weights that turn "away from the middle" into a smooth
    // normal (1,0,1 for a cylinder wall, 1,1,1 for a dome); zero = flat face.
    public void Quad(Vector3 a, Vector3 b, Vector3 d, Vector3 e, Vector3 middle, Color col, Vector3 round)
    {
        Vector3 face = Vector3.Cross(d - a, e - b);
        if (Vector3.Dot(face, (a + b + d + e) * 0.25f - middle) < 0f)
        {
            var swap = b; b = e; e = swap;
            face = -face;
        }
        face.Normalize();
        int i = v.Count;
        Corner(a, face, middle, col, round);
        Corner(b, face, middle, col, round);
        Corner(d, face, middle, col, round);
        Corner(e, face, middle, col, round);
        t.Add(i); t.Add(i + 1); t.Add(i + 2);
        t.Add(i); t.Add(i + 2); t.Add(i + 3);
    }

    void Corner(Vector3 p, Vector3 face, Vector3 middle, Color col, Vector3 round)
    {
        Vector3 soft = Vector3.Scale(p - middle, round);
        v.Add(p);
        if (bones != null) bones.Add(Bone);
        n.Add(soft.sqrMagnitude > 1e-6f ? soft.normalized : face);
        c.Add(col);
        float ax = Mathf.Abs(face.x), ay = Mathf.Abs(face.y), az = Mathf.Abs(face.z);
        uv.Add((ay >= ax && ay >= az ? new Vector2(p.x, p.z)
              : ax >= az ? new Vector2(p.z, p.y) : new Vector2(p.x, p.y)) / texel);
    }

    public static Vector3 Turn(float yaw, Vector3 p) => Quaternion.Euler(0f, yaw, 0f) * p;

    // Box standing on `foot`. taper scales the top; lean slides it sideways.
    public void Box(Vector3 foot, Vector3 size, float yaw, Color col, float taper = 1f, Vector3 lean = default(Vector3))
    {
        var q = Quaternion.Euler(0f, yaw, 0f);
        Vector3 x = q * Vector3.right * size.x * 0.5f, z = q * Vector3.forward * size.z * 0.5f;
        Vector3 up = Vector3.up * size.y + lean;
        Vector3 a = foot - x - z, b = foot - x + z, d = foot + x + z, e = foot + x - z;
        Vector3 a1 = foot + up + (a - foot) * taper, b1 = foot + up + (b - foot) * taper;
        Vector3 d1 = foot + up + (d - foot) * taper, e1 = foot + up + (e - foot) * taper;
        Vector3 mid = foot + up * 0.5f, flat = Vector3.zero;
        Quad(a, b, b1, a1, mid, col, flat);
        Quad(b, d, d1, b1, mid, col, flat);
        Quad(d, e, e1, d1, mid, col, flat);
        Quad(e, a, a1, e1, mid, col, flat);
        Quad(a1, b1, d1, e1, mid, col, flat);
    }

    // A box about its own middle, turned any way. taper narrows its +Y end.
    public void Slab(Vector3 mid, Quaternion q, Vector3 size, Color col, float taper = 1f)
    {
        Vector3 x = q * Vector3.right * size.x * 0.5f, y = q * Vector3.up * size.y * 0.5f, z = q * Vector3.forward * size.z * 0.5f;
        Vector3 a = mid - y - x - z, b = mid - y - x + z, d = mid - y + x + z, e = mid - y + x - z;
        x *= taper; z *= taper;
        Vector3 a1 = mid + y - x - z, b1 = mid + y - x + z, d1 = mid + y + x + z, e1 = mid + y + x - z;
        Vector3 flat = Vector3.zero;
        Quad(a, b, b1, a1, mid, col, flat);
        Quad(b, d, d1, b1, mid, col, flat);
        Quad(d, e, e1, d1, mid, col, flat);
        Quad(e, a, a1, e1, mid, col, flat);
        Quad(a1, b1, d1, e1, mid, col, flat);
        Quad(a, b, d, e, mid, col, flat);
    }

    // A dish opening along rot's up: one skin outside, one inside.
    public void Bowl(Vector3 at, Quaternion rot, float radius, float depth, int segs, Color outside, Color inside)
    {
        const int rows = 4;
        Vector3 up = rot * Vector3.up, above = at + up * depth * 6f, below = at - up * depth * 6f;
        for (int j = 0; j < rows; j++)
        {
            float k0 = j / (float)rows, k1 = (j + 1) / (float)rows;
            Vector3 y0 = up * depth * k0 * k0, y1 = up * depth * k1 * k1;
            for (int i = 0; i < segs; i++)
            {
                Vector3 p = rot * Spoke(i, segs, 0f) * radius, q = rot * Spoke(i + 1, segs, 0f) * radius;
                Quad(at + y0 + p * k0, at + y0 + q * k0, at + y1 + q * k1, at + y1 + p * k1, above, outside, Vector3.zero);
                Quad(at + y0 + p * k0, at + y0 + q * k0, at + y1 + q * k1, at + y1 + p * k1, below, inside, Vector3.zero);
            }
        }
    }

    // Cylinder / cone / prism standing on `foot`, capped on top.
    public void Cyl(Vector3 foot, float r0, float r1, float height, int segs, Color col, float yaw = 0f)
    {
        Vector3 up = Vector3.up * height, mid = foot + up * 0.5f;
        Vector3 round = segs > 6 ? new Vector3(1f, 0f, 1f) : Vector3.zero;
        for (int i = 0; i < segs; i++)
        {
            Vector3 p = Spoke(i, segs, yaw), q = Spoke(i + 1, segs, yaw);
            Quad(foot + p * r0, foot + q * r0, foot + up + q * r1, foot + up + p * r1, mid, col, round);
            if (r1 > 0.05f) Quad(foot + up, foot + up + p * r1, foot + up + q * r1, foot + up, mid, col, Vector3.zero);
        }
    }

    public void Dome(Vector3 foot, float radius, float height, int segs, Color col)
    {
        const int rows = 4;
        for (int j = 0; j < rows; j++)
        {
            float p0 = j / (float)rows * Mathf.PI * 0.5f, p1 = (j + 1) / (float)rows * Mathf.PI * 0.5f;
            Vector3 y0 = Vector3.up * Mathf.Sin(p0) * height, y1 = Vector3.up * Mathf.Sin(p1) * height;
            float r0 = Mathf.Cos(p0) * radius, r1 = Mathf.Cos(p1) * radius;
            for (int i = 0; i < segs; i++)
            {
                Vector3 p = Spoke(i, segs, 0f), q = Spoke(i + 1, segs, 0f);
                Quad(foot + y0 + p * r0, foot + y0 + q * r0, foot + y1 + q * r1, foot + y1 + p * r1,
                     foot, col, Vector3.one);
            }
        }
    }

    // Low-poly boulder: a lumpy, squashed ball, seated a little into the ground.
    public void Rock(Vector3 at, float size, System.Random rng, Color col)
    {
        const int segs = 6, rows = 3;
        float squash = 0.55f + 0.4f * (float)rng.NextDouble();
        var r = new float[(rows + 1) * segs];
        for (int i = 0; i < r.Length; i++) r[i] = size * (0.7f + 0.5f * (float)rng.NextDouble());
        for (int j = 0; j < rows; j++)
            for (int i = 0; i < segs; i++)
                Quad(RockPoint(at, r, j, i, squash), RockPoint(at, r, j, i + 1, squash),
                     RockPoint(at, r, j + 1, i + 1, squash), RockPoint(at, r, j + 1, i, squash),
                     at, col, Vector3.zero);
    }

    static Vector3 RockPoint(Vector3 at, float[] r, int row, int seg, float squash)
    {
        const int segs = 6, rows = 3;
        seg %= segs;
        float pitch = Mathf.Lerp(-0.35f, Mathf.PI * 0.5f, row / (float)rows);
        float rad = r[row == rows ? row * segs : row * segs + seg]; // one shared peak
        return at + Spoke(seg, segs, 0f) * Mathf.Cos(pitch) * rad
                  + Vector3.up * Mathf.Sin(pitch) * rad * squash;
    }

    // Lit panes on the four walls of a box (same foot/size/yaw as Box).
    public void Windows(Vector3 foot, Vector3 size, float yaw, int rows, int cols, Color lit, Color dark,
                        float litChance, System.Random rng)
    {
        var q = Quaternion.Euler(0f, yaw, 0f);
        for (int side = 0; side < 4; side++)
        {
            Vector3 outw = q * Quaternion.Euler(0f, side * 90f, 0f) * Vector3.forward;
            Vector3 along = Vector3.Cross(Vector3.up, outw);
            float half = (side % 2 == 0 ? size.z : size.x) * 0.5f + 0.06f;
            float span = side % 2 == 0 ? size.x : size.z;
            float w = span / (cols * 2.2f), h = size.y / (rows * 2.4f);
            for (int r = 0; r < rows; r++)
                for (int k = 0; k < cols; k++)
                {
                    Vector3 at = foot + outw * half + along * ((k + 0.5f) / cols - 0.5f) * span * 0.9f
                               + Vector3.up * (r + 0.6f) / rows * size.y * 0.95f;
                    Color col = rng.NextDouble() < litChance ? lit : dark;
                    Pane(at, along * w * 0.5f, Vector3.up * h * 0.5f, outw, col);
                }
        }
    }

    // Panes around a cylinder at one height.
    public void WindowRing(Vector3 foot, float radius, float y, int count, float w, float h, Color lit, Color dark,
                           float litChance, System.Random rng)
    {
        for (int i = 0; i < count; i++)
        {
            Vector3 outw = Spoke(i, count, 0f);
            Pane(foot + outw * (radius + 0.12f) + Vector3.up * y, Vector3.Cross(Vector3.up, outw) * w * 0.5f,
                 Vector3.up * h * 0.5f, outw, rng.NextDouble() < litChance ? lit : dark);
        }
    }

    // One flat sheet, half extents x and y, seen from the `outw` side only.
    public void Pane(Vector3 at, Vector3 x, Vector3 y, Vector3 outw, Color col)
        => Quad(at - x - y, at - x + y, at + x + y, at + x - y, at - outw, col, Vector3.zero);

    // ── Rounded shapes: smooth skins stretched over a stack of oval rings ────

    // mid: ring centres along `rot`'s up axis (offsets from `at`); rad: half
    // width and half depth of each ring.
    public void Loft(Vector3 at, Quaternion rot, Vector3[] mid, Vector2[] rad, int segs, Color col)
    {
        int first = v.Count, rings = mid.Length;
        for (int j = 0; j < rings; j++)
        {
            int lo = Mathf.Max(0, j - 1), hi = Mathf.Min(rings - 1, j + 1);
            float rise = Mathf.Max(0.0001f, mid[hi].y - mid[lo].y);
            float slope = (rad[lo].x + rad[lo].y - rad[hi].x - rad[hi].y) * 0.5f / rise;
            for (int i = 0; i <= segs; i++)
            {
                Vector3 s = Spoke(i, segs, 0f);
                v.Add(at + rot * (mid[j] + new Vector3(s.x * rad[j].x, 0f, s.z * rad[j].y)));
                if (bones != null) bones.Add(Bone);
                n.Add(rot * new Vector3(s.x * (rad[j].y + 0.001f), slope * (rad[j].x + rad[j].y) * 0.5f, s.z * (rad[j].x + 0.001f)).normalized);
                c.Add(col);
                uv.Add(new Vector2(i / (float)segs, mid[j].y) / texel);
            }
        }
        for (int j = 0; j + 1 < rings; j++)
            for (int i = 0; i < segs; i++)
            {
                int a = first + j * (segs + 1) + i, b = a + segs + 1;
                t.Add(a); t.Add(b); t.Add(a + 1);
                t.Add(a + 1); t.Add(b); t.Add(b + 1);
            }
    }

    // A curved panel hugging part of a loft: armour. Angles run from +X (0)
    // through the front (90); `pinch` narrows its lower end. Bevelled all round.
    public void Shell(Vector3 at, Quaternion rot, Vector3[] mid, Vector2[] rad, float from, float to, float pinch, float lift, Color col, int segs = 6)
    {
        int first = v.Count, rings = mid.Length;
        var top = new Vector3[rings, segs + 1];
        var low = new Vector3[rings, segs + 1];
        float edge = lift * 0.7f;
        for (int j = 0; j < rings; j++)
        {
            float k = 1f - j / (float)(rings - 1), a0 = from + pinch * k, a1 = to - pinch * k;
            int lo = Mathf.Max(0, j - 1), hi = Mathf.Min(rings - 1, j + 1);
            float slope = (rad[lo].x + rad[lo].y - rad[hi].x - rad[hi].y) * 0.5f / Mathf.Max(0.0001f, mid[hi].y - mid[lo].y);
            float out1 = Mathf.Rad2Deg * edge / Mathf.Max(0.01f, (rad[j].x + rad[j].y) * 0.5f);
            for (int i = 0; i <= segs; i++)
            {
                float s = i / (float)segs, a = Mathf.Lerp(a0, a1, s) * Mathf.Deg2Rad, b = Mathf.Lerp(a0 - out1, a1 + out1, s) * Mathf.Deg2Rad;
                top[j, i] = at + rot * (mid[j] + new Vector3(Mathf.Cos(a) * (rad[j].x + lift), 0f, Mathf.Sin(a) * (rad[j].y + lift)));
                low[j, i] = at + rot * (mid[j] + new Vector3(Mathf.Cos(b) * (rad[j].x - 0.003f), j == 0 ? -edge : j == rings - 1 ? edge : 0f, Mathf.Sin(b) * (rad[j].y - 0.003f)));
                v.Add(top[j, i]);
                if (bones != null) bones.Add(Bone);
                n.Add(rot * new Vector3(Mathf.Cos(a) * (rad[j].y + lift), slope * (rad[j].x + rad[j].y) * 0.5f, Mathf.Sin(a) * (rad[j].x + lift)).normalized);
                c.Add(col);
                uv.Add(new Vector2(s * 0.3f, mid[j].y) / texel);
            }
        }
        for (int j = 0; j + 1 < rings; j++)
            for (int i = 0; i < segs; i++)
            {
                int a = first + j * (segs + 1) + i, b = a + segs + 1;
                t.Add(a); t.Add(b); t.Add(a + 1);
                t.Add(a + 1); t.Add(b); t.Add(b + 1);
            }
        Vector3 middle = at + rot * mid[rings / 2];
        for (int i = 0; i < segs; i++)
        {
            Rim(top[0, i], top[0, i + 1], low[0, i], low[0, i + 1], middle, col);
            Rim(top[rings - 1, i], top[rings - 1, i + 1], low[rings - 1, i], low[rings - 1, i + 1], middle, col);
        }
        for (int j = 0; j + 1 < rings; j++)
        {
            Rim(top[j, 0], top[j + 1, 0], low[j, 0], low[j + 1, 0], middle, col);
            Rim(top[j, segs], top[j + 1, segs], low[j, segs], low[j + 1, segs], middle, col);
        }
    }

    // One bevel: from the panel's edge (a, b) down to the body (a1, b1).
    void Rim(Vector3 a, Vector3 b, Vector3 a1, Vector3 b1, Vector3 middle, Color col)
    {
        Vector3 up = Vector3.Cross(b - a, a1 - a);
        bool flip = Vector3.Dot(up, (a + b) * 0.5f - middle) < 0f;
        if (flip) up = -up;
        int at = v.Count;
        v.Add(a); v.Add(b); v.Add(a1); v.Add(b1);
        for (int i = 0; i < 4; i++)
        {
            if (bones != null) bones.Add(Bone);
            n.Add(up.normalized);
            c.Add(col);
            uv.Add(new Vector2(i & 1, i >> 1) * 0.05f / texel);
        }
        if (flip) { t.Add(at); t.Add(at + 2); t.Add(at + 1); t.Add(at + 1); t.Add(at + 2); t.Add(at + 3); }
        else { t.Add(at); t.Add(at + 1); t.Add(at + 2); t.Add(at + 1); t.Add(at + 3); t.Add(at + 2); }
    }

    // Tapered limb from a to b. Ends are open: put a Blob on the joint.
    public void Tube(Vector3 a, Vector3 b, float ra, float rb, Color col, int segs = 8)
    {
        Vector3 d = b - a;
        Loft(a, Quaternion.FromToRotation(Vector3.up, d), new[] { Vector3.zero, Vector3.up * d.magnitude },
             new[] { Vector2.one * ra, Vector2.one * rb }, segs, col);
    }

    // Egg: r is the half size along each of rot's axes.
    public void Blob(Vector3 at, Vector3 r, Quaternion rot, Color col, int segs = 10, int rows = 6)
    {
        var mid = new Vector3[rows + 1];
        var rad = new Vector2[rows + 1];
        for (int j = 0; j <= rows; j++)
        {
            float a = (j / (float)rows - 0.5f) * Mathf.PI;
            mid[j] = Vector3.up * Mathf.Sin(a) * r.y;
            rad[j] = new Vector2(r.x, r.z) * Mathf.Max(0.001f, Mathf.Cos(a));
        }
        Loft(at, rot, mid, rad, segs, col);
    }

    // ── Lettering: a 3 x 5 pixel face, one pane per upright run ──────────────

    const string Letters = "ABCDEFGHIKLMNOPRSTUVY";
    static readonly int[] Glyphs = // rows top to bottom, three bits each
    {
        25755, 65656, 34443, 65556, 74647, 74644, 34553, 55755, 72227, 55655, 44447, 57755, 65555, 25552, 65644, 65655,
        34216, 72222, 55557, 55552, 55222,
    };

    // Faces `yaw`'s backward side, like a door; `at` is the middle of the bottom edge.
    public void Word(Vector3 at, float yaw, string text, float height, Color col)
    {
        float px = height / 5f, wide = (text.Length * 4 - 1) * px;
        var q = Quaternion.Euler(0f, yaw, 0f);
        Vector3 right = q * Vector3.right, outw = q * Vector3.back;
        for (int l = 0; l < text.Length; l++)
        {
            int g = Letters.IndexOf(text[l]);
            if (g < 0) continue;
            for (int x = 0; x < 3; x++)
            {
                int start = -1;
                for (int y = 0; y <= 5; y++) // y counts rows from the bottom
                {
                    bool on = y < 5 && (Digit(Glyphs[g], y) >> (2 - x) & 1) == 1;
                    if (on && start < 0) start = y;
                    if (on || start < 0) continue;
                    float h = (y - start) * px;
                    Pane(at + right * ((l * 4 + x + 0.5f) * px - wide * 0.5f) + Vector3.up * (start * px + h * 0.5f),
                         right * px * 0.46f, Vector3.up * h * 0.5f, outw, col);
                    start = -1;
                }
            }
        }
    }

    static int Digit(int number, int fromRight)
    {
        while (fromRight-- > 0) number /= 10;
        return number % 10;
    }

    static Vector3 Spoke(int i, int segs, float yaw)
    {
        float a = (i % segs) / (float)segs * Mathf.PI * 2f + yaw * Mathf.Deg2Rad;
        return new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
    }

    public void Solidify(Vector3 foot, Vector3 size, float yaw = 0f)
        => Solids.Add(new Solid { center = foot + Vector3.up * size.y * 0.5f, size = size, yaw = yaw });
}
