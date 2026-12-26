using System.Collections.Generic;
using UnityEngine;

// The geometry of the block shapes (Shapes.cs): what is drawn, and the few
// corners that stand for it in the ship's collision hull.
//
// Both come from the same drawing, one with fewer steps round its curves. Shapes
// that are meant to meet share their edges exactly: every quarter round has Arc
// steps, every full round Round steps, always at the same angles.
//
// Texture: one tile a metre, laid along the SHIP, not the block, so a course of
// bricks runs on across a wall however each block in it was turned. That is why
// a turned block has a mesh of its own instead of a rotation.
public static class ShapeMesh
{
    public class Rough { public Vector3[] corners; public int[] tris; }

    const int Fine = 8, Coarse = 3;          // steps in a quarter round
    const int FineRound = 20, CoarseRound = 8; // and in a whole one

    static readonly Mesh[] meshes = new Mesh[Shapes.Count * Turn.Count];
    static readonly Rough[] solids = new Rough[Shapes.Count * Turn.Count];

    // Any turn of a cube is the same cube.
    static int Key(Shape s, int turn) => s == Shape.Cube || turn < 0 || turn >= Turn.Count ? (int)s * Turn.Count : (int)s * Turn.Count + turn;

    public static Mesh Of(Shape s) => Of(s, 0);

    // As drawn, already turned.
    public static Mesh Of(Shape s, int turn)
    {
        int key = Key(s, turn);
        if (meshes[key] != null) return meshes[key];
        Draw(s, key % Turn.Count, Fine, FineRound);
        var m = new Mesh { name = s.ToString() };
        m.SetVertices(verts);
        m.SetNormals(norms);
        m.SetUVs(0, uvs);
        m.SetTriangles(tris, 0);
        m.RecalculateTangents();
        m.RecalculateBounds();
        return meshes[key] = m;
    }

    // Turned already, for the collision hull: no Unity mesh, so it is cheap to add up.
    public static Rough Solid(Shape s, int turn)
    {
        int key = Key(s, turn);
        if (solids[key] != null) return solids[key];
        Draw(s, key % Turn.Count, Coarse, CoarseRound);
        // Only where the corners are matters here, so each is wanted once.
        var corners = new List<Vector3>();
        var index = new int[verts.Count];
        for (int i = 0; i < verts.Count; i++)
        {
            int at = 0;
            while (at < corners.Count && (corners[at] - verts[i]).sqrMagnitude > 1e-6f) at++;
            if (at == corners.Count) corners.Add(verts[i]);
            index[i] = at;
        }
        var faces = new List<int>();
        for (int i = 0; i < tris.Count; i += 3)
        {
            int a = index[tris[i]], b = index[tris[i + 1]], c = index[tris[i + 2]];
            if (a != b && b != c && a != c) { faces.Add(a); faces.Add(b); faces.Add(c); }
        }
        return solids[key] = new Rough { corners = corners.ToArray(), tris = faces.ToArray() };
    }

    // ── Drawing ──────────────────────────────────────────────────────────────

    static readonly List<Vector3> verts = new List<Vector3>(), norms = new List<Vector3>();
    static readonly List<Vector2> uvs = new List<Vector2>();
    static readonly List<int> tris = new List<int>();
    static Vector3 right, top, fore; // the turn being drawn

    static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);
    static Vector3 Turned(Vector3 p) => right * p.x + top * p.y + fore * p.z;

    const float H = 0.5f;

    static void Draw(Shape s, int turn, int arc, int round)
    {
        verts.Clear(); norms.Clear(); uvs.Clear(); tris.Clear();
        right = (Vector3)Turn.Right(turn); top = (Vector3)Turn.Top(turn); fore = (Vector3)Turn.Nose(turn);
        switch (s)
        {
            case Shape.Slab:      Box(0f); break;
            case Shape.Panel:     Box(-0.25f); break;
            case Shape.Wedge:     Beam(-H, H, -H, -H, H, -H); break;
            case Shape.SlopeLow:  Beam(-H, 0f, -H, -H, H, -H); break;
            case Shape.SlopeHigh: Beam(-H, H, -H, -H, H, -H, H, 0f); break;
            case Shape.Blade:     Beam(-H, H, -H, -H, H, 0f); break;

            case Shape.Corner: // a pyramid with its point over the back left corner
            {
                Vector3 p = V(-H, H, -H), a = V(-H, -H, -H), b = V(H, -H, -H), c = V(H, -H, H), d = V(-H, -H, H);
                Flat(Vector3.down, a, b, c, d);
                Flat(Vector3.back, a, b, p);
                Flat(Vector3.left, a, d, p);
                Flat(V(0f, 1f, 1f), d, c, p);
                Flat(V(1f, 1f, 0f), b, c, p);
                break;
            }
            case Shape.InnerCorner: // full height along the back and the left, down to nothing at the front right
            {
                Vector3 low = V(H, -H, H), a = V(-H, H, -H), b = V(H, H, -H), d = V(-H, H, H);
                Flat(Vector3.down, V(-H, -H, -H), V(H, -H, -H), low, V(-H, -H, H));
                Flat(Vector3.back, V(-H, -H, -H), V(H, -H, -H), b, a);
                Flat(Vector3.left, V(-H, -H, -H), V(-H, -H, H), d, a);
                Flat(Vector3.right, V(H, -H, -H), low, b);
                Flat(Vector3.forward, V(-H, -H, H), low, d);
                Flat(V(0f, 1f, 1f), a, b, low);
                Flat(V(1f, 1f, 0f), a, d, low);
                break;
            }
            case Shape.Tip:
            {
                Vector3 o = V(-H, -H, -H), x = V(H, -H, -H), y = V(-H, H, -H), z = V(-H, -H, H);
                Flat(Vector3.down, o, x, z);
                Flat(Vector3.back, o, x, y);
                Flat(Vector3.left, o, z, y);
                Flat(V(1f, 1f, 1f), x, y, z);
                break;
            }
            case Shape.Spike:
            {
                Vector3 p = V(0f, H, 0f), a = V(-H, -H, -H), b = V(H, -H, -H), c = V(H, -H, H), d = V(-H, -H, H);
                Flat(Vector3.down, a, b, c, d);
                Flat(V(0f, 1f, -2f), a, b, p);
                Flat(V(2f, 1f, 0f), b, c, p);
                Flat(V(0f, 1f, 2f), c, d, p);
                Flat(V(-2f, 1f, 0f), d, a, p);
                break;
            }

            case Shape.Round: Bow(arc, V(0f, -H, -H), true); break;
            case Shape.Cove:  Bow(arc, V(0f, H, H), false); break;
            case Shape.Arch:  Archway(arc); break;

            case Shape.Cylinder: Tube(H, round, 3, V(1f, 0f, 0f), V(0f, 1f, 0f), V(0f, 0f, 1f)); break;
            case Shape.Pole:     Tube(0.2f, Mathf.Min(12, round), 1, V(1f, 0f, 0f), V(0f, 0f, -1f), V(0f, 1f, 0f)); break;

            case Shape.Cone: Cone(round); break;
            case Shape.Dome: Cap(round, arc / 2 + 1, V(1f, 0f, 0f), V(0f, 0f, -1f), V(0f, 1f, 0f), H); break;
            case Shape.Nose: Cap(round, arc, V(1f, 0f, 0f), V(0f, 1f, 0f), V(0f, 0f, 1f), 1f); break;
            case Shape.RoundCorner: Ball(arc); break;
            case Shape.Fin:  Swept(); break;
            default:         Box(H); break;
        }
    }

    static int Put(Vector3 p, Vector3 n, Vector2 uv)
    {
        verts.Add(p); norms.Add(n); uvs.Add(uv);
        return verts.Count - 1;
    }

    static void Tri(int a, int b, int c) { tris.Add(a); tris.Add(b); tris.Add(c); }

    // A flat face, its corners in order either way round; `outward` says which side shows.
    static void Flat(Vector3 outward, params Vector3[] p)
    {
        int b = verts.Count;
        Vector3 n = Vector3.Cross(p[1] - p[0], p[2] - p[0]);
        bool turned = Vector3.Dot(n, outward) < 0f;
        n = Turned(turned ? -n : n).normalized;
        for (int i = 0; i < p.Length; i++) { Vector3 q = Turned(p[i]); Put(q, n, Lay(q, n)); }
        for (int i = 2; i < p.Length; i++) if (turned) Tri(b, b + i, b + i - 1); else Tri(b, b + i - 1, b + i);
    }

    // Seen square on from the axis it faces most. On a tie the wall wins over the
    // roof, so an even slope carries on the courses of the wall below it.
    static Vector2 Lay(Vector3 p, Vector3 n)
    {
        float x = Mathf.Abs(n.x), y = Mathf.Abs(n.y), z = Mathf.Abs(n.z);
        if (y > x + 0.01f && y > z + 0.01f) return new Vector2(p.z + H, p.x + H);
        return x > z - 0.01f ? new Vector2(p.z + H, p.y + H) : new Vector2(p.x + H, p.y + H);
    }

    // Round a curve `turn` is the way round it (whole numbers at its ends) and
    // `along` a distance; the grain still runs the ship's length, and stands up only on a post.
    static Vector2 Wind(Vector3 axis, Vector3 p, float turn)
    {
        axis = Turned(axis);
        return Mathf.Abs(axis.y) > 0.5f ? new Vector2(turn, p.y + H)
             : new Vector2((Mathf.Abs(axis.z) > 0.5f ? p.z : p.x) + H, turn);
    }

    static void Box(float lid)
    {
        Beam(-H, lid, -H, -H, H, -H, H, lid);
    }

    // The same outline all the way across (x): corners as z, y pairs, in order.
    static void Beam(params float[] zy)
    {
        int n = zy.Length / 2;
        var mid = Vector3.zero;
        var l = new Vector3[n]; var r = new Vector3[n];
        for (int i = 0; i < n; i++)
        {
            l[i] = V(-H, zy[i * 2 + 1], zy[i * 2]);
            r[i] = V(H, zy[i * 2 + 1], zy[i * 2]);
            mid += (l[i] + r[i]) / (2 * n);
        }
        Flat(Vector3.left, l);
        Flat(Vector3.right, r);
        for (int i = 0; i < n; i++)
        {
            int k = (i + 1) % n;
            Flat((l[i] + r[k]) * 0.5f - mid, l[i], r[i], r[k], l[k]);
        }
    }

    // A quarter round across the cell, falling from the back's top edge to the
    // front's bottom one: bulging from `hub`, or scooped out around it.
    static void Bow(int arc, Vector3 hub, bool bulge)
    {
        float way = bulge ? 1f : -1f;
        int b = verts.Count;
        for (int i = 0; i <= arc; i++)
        {
            float a = Mathf.PI * 0.5f * i / arc, s = Mathf.Sin(a), c = Mathf.Cos(a);
            Vector3 n = bulge ? V(0f, c, s) : V(0f, s, c), p = hub + n * way; // out from the hub
            for (int side = -1; side <= 1; side += 2)
            {
                Vector3 q = Turned(p + V(H * side, 0f, 0f));
                Put(q, Turned(n), Wind(Vector3.right, q, 2f * i / arc));
            }
            if (i > 0) { int o = b + i * 2; Tri(o - 2, o, o - 1); Tri(o - 1, o, o + 1); }
        }
        // The ends, fanned from the corner at the back's foot: it sees the whole curve.
        for (int side = -1; side <= 1; side += 2)
            for (int i = 0; i < arc; i++)
                Flat(V(side, 0f, 0f), V(H * side, -H, -H), Shift(b + i * 2, side), Shift(b + i * 2 + 2, side));
        Flat(Vector3.back, V(-H, -H, -H), V(H, -H, -H), V(H, H, -H), V(-H, H, -H));
        Flat(Vector3.down, V(-H, -H, -H), V(H, -H, -H), V(H, -H, H), V(-H, -H, H));
    }

    // A point already put down, back as drawn, moved to one side.
    static Vector3 Shift(int i, int side)
    {
        Vector3 p = verts[i];
        return V(H * side, Vector3.Dot(p, top), Vector3.Dot(p, fore));
    }

    static void Archway(int arc)
    {
        const float R = 0.4f;
        int steps = arc / 2 * 2 * 2; // the outline's corners need a step each
        if (steps < 4) steps = 4;
        int b = verts.Count;
        for (int i = 0; i <= steps; i++)
        {
            float a = Mathf.PI * i / steps;
            Vector3 n = V(Mathf.Cos(a), Mathf.Sin(a), 0f);
            for (int end = -1; end <= 1; end += 2)
            {
                Vector3 q = Turned(V(0f, -H, H * end) + n * R);
                Put(q, Turned(-n), Wind(Vector3.forward, q, 2f * i / steps));
            }
            if (i > 0) { int o = b + i * 2; Tri(o - 2, o - 1, o); Tri(o - 1, o + 1, o); }
        }
        for (int i = 0; i < steps; i++)
            for (int end = -1; end <= 1; end += 2)
            {
                Vector3 z = V(0f, 0f, H * end);
                Flat(z, Rim(i, steps) + z, Rim(i + 1, steps) + z, Inner(i + 1, steps, R) + z, Inner(i, steps, R) + z);
            }
        Flat(Vector3.up, V(-H, H, -H), V(H, H, -H), V(H, H, H), V(-H, H, H));
        for (int side = -1; side <= 1; side += 2)
        {
            Flat(V(side, 0f, 0f), V(H * side, -H, -H), V(H * side, H, -H), V(H * side, H, H), V(H * side, -H, H));
            Flat(Vector3.down, V(R * side, -H, -H), V(H * side, -H, -H), V(H * side, -H, H), V(R * side, -H, H));
        }
    }

    static Vector3 Inner(int i, int steps, float r) { float a = Mathf.PI * i / steps; return V(Mathf.Cos(a) * r, Mathf.Sin(a) * r - H, 0f); }

    // Up one side of the cell, over the top and down the other.
    static Vector3 Rim(int i, int steps)
    {
        float t = 4f * i / steps;
        return t <= 1f ? V(H, t - H, 0f) : t <= 3f ? V(H - (t - 1f) * 0.5f, H, 0f) : V(-H, H - (t - 3f), 0f);
    }

    // Round the axis, from end to end of the cell. x, y, axis are right-handed as Unity counts.
    static void Tube(float r, int round, int tiles, Vector3 x, Vector3 y, Vector3 axis)
    {
        int b = verts.Count;
        for (int i = 0; i <= round; i++)
        {
            Vector3 n = Ray(i, round, x, y);
            for (int end = -1; end <= 1; end += 2)
            {
                Vector3 q = Turned(n * r + axis * (H * end));
                Put(q, Turned(n), Wind(axis, q, tiles * i / (float)round));
            }
            if (i > 0) { int o = b + i * 2; Tri(o - 2, o, o - 1); Tri(o - 1, o, o + 1); }
        }
        Disc(r, round, x, y, axis * H, axis);
        Disc(r, round, x, y, -axis * H, -axis);
    }

    static Vector3 Ray(int i, int round, Vector3 x, Vector3 y)
    {
        float a = 2f * Mathf.PI * (i % round) / round;
        return x * Mathf.Cos(a) + y * Mathf.Sin(a);
    }

    static void Disc(float r, int round, Vector3 x, Vector3 y, Vector3 at, Vector3 outward)
    {
        var p = new Vector3[round];
        for (int i = 0; i < round; i++) p[i] = at + Ray(i, round, x, y) * r;
        Flat(outward, p);
    }

    // Unrolled flat, as a sheet would be cut: no pinch at the point, one seam at the back.
    static void Cone(int round)
    {
        Vector3 x = V(0f, 0f, -1f), y = V(-1f, 0f, 0f), axis = Vector3.up;
        float slant = Mathf.Sqrt(1f + H * H), wide = 2f * Mathf.PI * H / slant;
        for (int i = 0; i < round; i++)
        {
            float m = (i + 0.5f) / round;
            Vector3 a = Ray(i, round, x, y), c = Ray(i + 1, round, x, y), half = Ray(2 * i + 1, 2 * round, x, y);
            int o = Put(Turned(a * H - axis * H), Turned(a + axis * H).normalized, Sheet(i / (float)round, wide, slant));
            Put(Turned(c * H - axis * H), Turned(c + axis * H).normalized, Sheet((i + 1) / (float)round, wide, slant));
            Put(Turned(axis * H), Turned(half + axis * H).normalized, Sheet(m, wide, 0f));
            Tri(o, o + 1, o + 2);
        }
        Disc(H, round, x, y, -axis * H, -axis);
    }

    static Vector2 Sheet(float t, float wide, float far)
    {
        float a = (t - 0.5f) * wide;
        return new Vector2(H + Mathf.Sin(a) * far, H + Mathf.Cos(a) * far);
    }

    // Half a ball, or half an egg `tall` long: a flat round base and a smooth top.
    // The texture is laid over it from the top, so it has no seam.
    static void Cap(int round, int rings, Vector3 x, Vector3 y, Vector3 axis, float tall)
    {
        Vector3 foot = -axis * H;
        float reach = Mathf.PI * 0.25f * (H + tall); // about as far as the skin is from top to rim
        int tip = Put(Turned(foot + axis * tall), Turned(axis), new Vector2(H, H)), b = verts.Count;
        for (int k = 1; k <= rings; k++)
        {
            float a = Mathf.PI * 0.5f * k / rings, s = Mathf.Sin(a), c = Mathf.Cos(a);
            for (int i = 0; i < round; i++)
            {
                Vector3 o = Ray(i, round, x, y);
                float t = 2f * Mathf.PI * i / round, far = reach * k / rings;
                Put(Turned(foot + o * (H * s) + axis * (tall * c)), Turned(o * (s * tall) + axis * (c * H)).normalized,
                    new Vector2(H + Mathf.Cos(t) * far, H + Mathf.Sin(t) * far));
                int next = (i + 1) % round, now = b + (k - 1) * round;
                if (k == 1) Tri(tip, now + i, now + next);
                else { int up = now - round; Tri(up + i, now + i, up + next); Tri(up + next, now + i, now + next); }
            }
        }
        Disc(H, round, x, y, foot, -axis);
    }

    // An eighth of a ball round the back left corner's foot. Its edges are the
    // Curve's own steps, so the two meet without a gap.
    static void Ball(int arc)
    {
        Vector3 hub = V(-H, -H, -H);
        int b = verts.Count;
        for (int k = 0; k <= arc; k++) // from the top down; ring k has k steps
        {
            float a = Mathf.PI * 0.5f * k / arc, s = Mathf.Sin(a), c = Mathf.Cos(a);
            int row = b + k * (k + 1) / 2, up = b + k * (k - 1) / 2;
            for (int i = 0; i <= k; i++)
            {
                float t = k == 0 ? 0f : i / (float)k, o = Mathf.PI * 0.5f * t;
                Vector3 n = Turned(V(s * Mathf.Sin(o), c, s * Mathf.Cos(o)));
                Put(Turned(hub) + n, n, new Vector2(1f + (t - 0.5f) * 2f * s, 2f * k / arc));
                if (i > 0)
                {
                    Tri(up + i - 1, row + i - 1, row + i);
                    if (i < k) Tri(up + i - 1, row + i, up + i);
                }
            }
        }
        // The rim has a step each way at the bottom and up both sides.
        int foot = b + arc * (arc + 1) / 2;
        for (int k = 0; k < arc; k++)
        {
            int now = b + k * (k + 1) / 2, next = b + (k + 1) * (k + 2) / 2;
            Flat(Vector3.left, hub, Drawn(now), Drawn(next));
            Flat(Vector3.back, hub, Drawn(now + k), Drawn(next + k + 1));
            Flat(Vector3.down, hub, Drawn(foot + k), Drawn(foot + k + 1));
        }
    }

    static Vector3 Drawn(int i) { Vector3 p = verts[i]; return V(Vector3.Dot(p, right), Vector3.Dot(p, top), Vector3.Dot(p, fore)); }

    // A swept fin: thickest along the middle, sharp in front, narrowing to its tip.
    static void Swept()
    {
        const float Thick = 0.1f, Narrow = 0.65f; // half its thickness; how much of its length it loses on the way up
        float[] z = { 0f, 0.3f, 0.65f, 1f }, x = { 0.35f, 1f, 1f, 0.04f };
        var foot = new Vector3[8]; var tip = new Vector3[8];
        for (int i = 0; i < 8; i++) // round the section: up one side, back down the other
        {
            int k = i < 4 ? i : 7 - i;
            float side = i < 4 ? 1f : -1f;
            foot[i] = V(side * x[k] * Thick, -H, z[k] - H);
            tip[i] = V(side * x[k] * Thick * (1f - Narrow), H, z[k] * (1f - Narrow) - H);
        }
        Flat(Vector3.down, foot);
        Flat(Vector3.up, tip);
        for (int i = 0; i < 8; i++)
        {
            int k = (i + 1) % 8;
            Vector3 mid = (foot[i] + foot[k]) * 0.5f;
            Flat(V(mid.x, 0f, i == 3 ? 1f : i == 7 ? -1f : 0f), foot[i], foot[k], tip[k], tip[i]);
        }
    }
}
