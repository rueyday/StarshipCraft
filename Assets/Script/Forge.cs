using System.Collections.Generic;
using UnityEngine;

// Heavy plate for the colossi (Walker, Leviathan), on top of KitMesh: hulls
// between frames, layered panels, drums, bolts and struts. Everything ends up
// as one mesh per moving piece, drawn with the World shader.
public class Forge
{
    public readonly KitMesh k = new KitMesh(14f);
    public readonly System.Random rng;
    public Color plate = new Color(0.2f, 0.19f, 0.2f, 1f), dark = new Color(0.07f, 0.07f, 0.08f, 1f),
                 trim = new Color(0.36f, 0.06f, 0.045f, 1f), bone = new Color(0.4f, 0.36f, 0.32f, 1f);

    public Forge(int seed) { rng = new System.Random(seed); }

    public float Next(float a, float b) => a + (b - a) * (float)rng.NextDouble();
    static Color Shade(Color c, float by) => new Color(c.r * by, c.g * by, c.b * by, c.a);

    // One frame of a hull: half width and half height at z, about height y.
    public struct Rib
    {
        public float z, y, w, h;
        public Rib(float z, float y, float w, float h) { this.z = z; this.y = y; this.w = w; this.h = h; }
    }

    // Eight corners, flat on the deck and the keel, widest just above the middle.
    static Vector3 Corner(Rib r, int i)
    {
        switch ((i % 8 + 8) % 8)
        {
            case 0: return new Vector3(-r.w * 0.5f, r.y + r.h, r.z);
            case 1: return new Vector3(r.w * 0.5f, r.y + r.h, r.z);
            case 2: return new Vector3(r.w, r.y + r.h * 0.45f, r.z);
            case 3: return new Vector3(r.w * 0.96f, r.y - r.h * 0.25f, r.z);
            case 4: return new Vector3(r.w * 0.5f, r.y - r.h, r.z);
            case 5: return new Vector3(-r.w * 0.5f, r.y - r.h, r.z);
            case 6: return new Vector3(-r.w * 0.96f, r.y - r.h * 0.25f, r.z);
            default: return new Vector3(-r.w, r.y + r.h * 0.45f, r.z);
        }
    }

    public void Hull(Rib[] f, float panel, float thick)
    {
        for (int j = 0; j + 1 < f.Length; j++)
        {
            Rib a = f[j], b = f[j + 1];
            Vector3 mid = new Vector3(0f, (a.y + b.y) * 0.5f, (a.z + b.z) * 0.5f);
            for (int i = 0; i < 8; i++)
            {
                Vector3 p = Corner(a, i), q = Corner(a, i + 1), r = Corner(b, i + 1), s = Corner(b, i);
                k.Quad(p, q, r, s, mid, i >= 3 && i <= 5 ? dark : Shade(plate, 0.7f), Vector3.zero);
                Panels(p, q, r, s, ((p + q + r + s) * 0.25f - mid).normalized, panel, thick);
            }
        }
        Close(f[0], -1f);
        Close(f[f.Length - 1], 1f);
        foreach (var r in f)
            for (int i = 0; i < 8; i++) Beam(Corner(r, i), Corner(r, i + 1), thick * 1.3f, thick * 1.6f, dark);
    }

    void Close(Rib r, float way)
    {
        Vector3 mid = new Vector3(0f, r.y, r.z - way * 50f), c = new Vector3(0f, r.y, r.z);
        for (int i = 0; i < 8; i++) k.Quad(c, Corner(r, i), Corner(r, i + 1), c, mid, dark, Vector3.zero);
    }

    // Armour laid over a face in courses: mostly plate, some of it scarred,
    // some grilles, a pipe now and then, and gaps that show the dark behind.
    public void Panels(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 n, float size, float thick)
    {
        Vector3 face = Vector3.Cross(b - a, d - a).normalized;
        if (face == Vector3.zero) return;
        if (Vector3.Dot(face, n) < 0f) face = -face;
        Quaternion q = Quaternion.LookRotation((d - a + c - b).normalized, face);
        int cols = Mathf.Max(1, Mathf.RoundToInt((d - a + c - b).magnitude * 0.5f / size)), rows = Mathf.Max(1, Mathf.RoundToInt((b - a + c - d).magnitude * 0.5f / size));
        for (int i = 0; i < cols; i++)
            for (int j = 0; j < rows; j++)
            {
                float u = (i + 0.5f) / cols, w = (j + 0.5f) / rows;
                Vector3 l0 = Vector3.Lerp(a, d, u), l1 = Vector3.Lerp(b, c, u), at = Vector3.Lerp(l0, l1, w);
                float l = (d - a + c - b).magnitude * 0.5f / cols, t = Vector3.Distance(l0, l1) / rows;
                double roll = rng.NextDouble();
                if (roll < 0.62)
                {
                    Color col = roll < 0.05 ? trim : Shade(plate, Next(0.72f, 1.25f));
                    float up = thick * Next(0.7f, 1.6f);
                    k.Slab(at + face * up * 0.4f, q, new Vector3(t * 0.93f, up, l * 0.95f), col, 0.93f);
                    if (rng.NextDouble() < 0.4) k.Slab(at + face * (up * 0.9f + 0.2f), q, new Vector3(t * Next(0.3f, 0.6f), 0.8f, l * Next(0.3f, 0.7f)), Shade(col, 0.8f), 0.9f);
                    if (l > 4f && t > 4f)
                        for (int s = 0; s < 4; s++) // bolts at the corners
                            k.Slab(at + face * up * 0.95f + q * new Vector3((s % 2 * 2 - 1) * t * 0.39f, 0f, (s / 2 * 2 - 1) * l * 0.4f), q, new Vector3(0.7f, 0.5f, 0.7f), bone, 0.7f);
                }
                else if (roll < 0.76)
                {
                    k.Slab(at, q, new Vector3(t * 0.8f, thick, l * 0.8f), dark, 0.96f);
                    int bars = Mathf.Clamp((int)(l / 1.6f), 3, 7);
                    for (int s = 0; s < bars; s++) k.Slab(at + face * thick * 0.6f + q * Vector3.forward * ((s + 0.5f) / bars - 0.5f) * l * 0.72f, q * Quaternion.Euler(28f, 0f, 0f), new Vector3(t * 0.72f, thick * 0.3f, l * 0.55f / bars), bone);
                }
                else if (roll < 0.86)
                    for (int s = -1; s <= 1; s += 2)
                        Strut(at + face * thick * 0.8f + q * new Vector3(s * t * 0.16f, 0f, -l * 0.5f), at + face * thick * 0.8f + q * new Vector3(s * t * 0.16f, 0f, l * 0.5f), thick * 0.45f, thick * 0.45f, bone, 6);
            }
    }

    // A block of armour: core, a course of panels on every side.
    public void Block(Vector3 mid, Quaternion q, Vector3 size, float taper, float panel, float thick)
    {
        k.Slab(mid, q, size, Shade(plate, 0.65f), taper);
        Vector3 x = q * Vector3.right * size.x * 0.5f, y = q * Vector3.up * size.y * 0.5f, z = q * Vector3.forward * size.z * 0.5f;
        Vector3[] lo = { mid - y - x - z, mid - y + x - z, mid - y + x + z, mid - y - x + z };
        Vector3[] hi = { mid + y - (x + z) * taper, mid + y + (x - z) * taper, mid + y + (x + z) * taper, mid + y - (x - z) * taper };
        for (int i = 0; i < 4; i++)
        {
            int j = (i + 1) % 4;
            Panels(lo[i], lo[j], hi[j], hi[i], ((lo[i] + lo[j] + hi[i] + hi[j]) * 0.25f - mid).normalized, panel, thick);
            Beam(lo[i], hi[i], thick * 1.4f, thick * 1.4f, dark);
        }
        Panels(hi[0], hi[1], hi[2], hi[3], q * Vector3.up, panel, thick);
    }

    public void Beam(Vector3 a, Vector3 b, float wide, float tall, Color col, float taper = 1f)
    {
        Vector3 d = b - a;
        if (d.sqrMagnitude < 1e-4f) return;
        Quaternion q = Quaternion.LookRotation(Mathf.Abs(d.normalized.y) > 0.98f ? Vector3.forward : Vector3.ProjectOnPlane(Vector3.up, d), d);
        k.Slab((a + b) * 0.5f, q, new Vector3(wide, d.magnitude, tall), col, taper);
    }

    // Round bar, closed at both ends.
    public void Strut(Vector3 a, Vector3 b, float ra, float rb, Color col, int segs)
    {
        k.Tube(a, b, ra, rb, col, segs);
        Disc(a, a - b, ra, segs, col);
        Disc(b, b - a, rb, segs, col);
    }

    public void Disc(Vector3 at, Vector3 n, float r, int segs, Color col)
    {
        Quaternion q = Quaternion.FromToRotation(Vector3.up, n);
        for (int i = 0; i < segs; i++)
        {
            float a = i * Mathf.PI * 2f / segs, b = (i + 1) * Mathf.PI * 2f / segs;
            k.Quad(at, at + q * new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * r, at + q * new Vector3(Mathf.Cos(b), 0f, Mathf.Sin(b)) * r, at, at - n, col, Vector3.zero);
        }
    }

    // A joint: a drum on its axle with a hub, bolts and a band.
    public void Drum(Vector3 mid, Vector3 axis, float r, float wide, Color col)
    {
        axis.Normalize();
        Strut(mid - axis * wide * 0.5f, mid + axis * wide * 0.5f, r, r, Shade(plate, 0.8f), 18);
        Quaternion q = Quaternion.FromToRotation(Vector3.up, axis);
        for (int s = -1; s <= 1; s += 2)
        {
            Vector3 end = mid + axis * wide * 0.5f * s;
            Strut(end, end + axis * s * r * 0.16f, r * 0.8f, r * 0.72f, dark, 16);
            Strut(end + axis * s * r * 0.1f, end + axis * s * r * 0.34f, r * 0.42f, r * 0.34f, col, 10);
            for (int i = 0; i < 8; i++)
                k.Slab(end + axis * s * r * 0.17f + q * Quaternion.Euler(0f, i * 45f, 0f) * Vector3.forward * r * 0.6f, q, new Vector3(r * 0.13f, r * 0.12f, r * 0.13f), bone, 0.8f);
        }
    }

    // The shader sinks far geometry over the horizon: the bounds have to know.
    public Mesh Mesh(string name)
    {
        var m = k.Build(name);
        var b = m.bounds;
        b.Expand(700f);
        m.bounds = b;
        return m;
    }
}
