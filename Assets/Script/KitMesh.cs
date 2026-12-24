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

    public int VertexCount => v.Count;

    public static Color Glow(Color col, float amount = 1f)
        => new Color(col.r, col.g, col.b, 1f - Mathf.Clamp01(amount));

    public Mesh Build(string name)
    {
        var m = new Mesh { name = name };
        if (v.Count > 65000) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
        m.SetVertices(v);
        m.SetNormals(n);
        m.SetUVs(0, uv);
        m.SetColors(c);
        m.SetTriangles(t, 0);
        m.RecalculateBounds();
        return m;
    }

    // round: per-axis weights that turn "away from the middle" into a smooth
    // normal (1,0,1 for a cylinder wall, 1,1,1 for a dome); zero = flat face.
    void Quad(Vector3 a, Vector3 b, Vector3 d, Vector3 e, Vector3 middle, Color col, Vector3 round)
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

    void Pane(Vector3 at, Vector3 x, Vector3 y, Vector3 outw, Color col)
        => Quad(at - x - y, at - x + y, at + x + y, at + x - y, at - outw, col, Vector3.zero);

    static Vector3 Spoke(int i, int segs, float yaw)
    {
        float a = (i % segs) / (float)segs * Mathf.PI * 2f + yaw * Mathf.Deg2Rad;
        return new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
    }

    public void Solidify(Vector3 foot, Vector3 size, float yaw = 0f)
        => Solids.Add(new Solid { center = foot + Vector3.up * size.y * 0.5f, size = size, yaw = yaw });
}
