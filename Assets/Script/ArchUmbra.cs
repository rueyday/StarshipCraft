using UnityEngine;

// Umbra Vash, Lumen's twin, and nobody knows whose. Everything is plain, thick
// and low, because here weight is the only law: slabs, cubes, circles cut
// clean through. No doors to speak of. No marks. Nothing lit, nothing moving.
public partial class ArchUmbra : Architecture
{
    static readonly Color bone = RGB(0.47f, 0.47f, 0.5f), slate = RGB(0.29f, 0.29f, 0.33f), coal = RGB(0.12f, 0.12f, 0.14f), dust = RGB(0.35f, 0.34f, 0.36f), hole = RGB(0.025f, 0.025f, 0.03f);

    public ArchUmbra()
    {
        walls = new[] { bone, RGB(0.38f, 0.38f, 0.42f), slate };
        trim = coal; plaza = RGB(0.2f, 0.2f, 0.21f); lit = accent = dark = hole;
        paving = RGB(0.24f, 0.24f, 0.26f); kerb = RGB(0.24f, 0.24f, 0.26f);
        ruined = true;
        cloths = new[] { slate }; neon = new[] { hole };
        names = new[] { "THE TWIN", "NOTHING LEFT", "UNNAMED", "STOPPED CLOCK", "NO ANSWER", "PALE STREETS", "THE GAP", "AFTER", "SOMEWHERE ONCE", "THE LAST STREET", "UNLIT", "FORMERLY", "THE LONG PAUSE", "SHUTTERED", "WITHOUT", "THE REMAINDER" };

        Form cube = F("Blank", Grade.Solid, Blank), lean = F("Leaning slabs", Grade.Solid, Leaning), funnel = F("Point down", Grade.Heavy, PointDown),
             eye = F("Eye wall", Grade.Heavy, EyeWall), table = F("Table", Grade.Heavy, Table), wheel = F("Wheel", Grade.Solid, Wheel), cage = F("Cage", Grade.Heavy, Cage),
             mono = F("Monolith", Grade.Giant, Monolith), inverted = F("Inverted steps", Grade.Giant, InvertedSteps), pierced = F("Pierced slab", Grade.Giant, PiercedSlab), stackup = F("Offset", Grade.Giant, Offset);
        crown = new[] { F("Held cube", Grade.Giant, HeldCube), F("Almost shut", Grade.Giant, AlmostShut) };
        hall = F("The Twin's hall", Grade.Giant, TwinHall);
        edge = new[] { cube, cube, cube, lean, lean, funnel, eye, table, wheel, cage };
        core = new[] { mono, inverted, pierced, stackup, mono, inverted, eye };
        village = new[] { cube, cube, cube, lean, wheel, table, cube };
    }

    // A hair of shadow: where one block meets the next.
    static void Seam(Pen p, float x, float y, float z, float w, float h, float d) => p.Box(x, y, z, w, h, d, hole);

    static void Skirt(Pen p, float x, float z, float w, float d) => p.Box(x, 0f, z, w + 3.4f, 0.9f, d + 3.4f, dust, 0.86f);

    static void Chips(Pen p, float x, float z, float reach, int n, Color c)
    {
        for (int i = 0; i < n; i++) p.Slab(x + p.R(-reach, reach), p.R(0.1f, 0.5f), z + p.R(-reach, reach), p.R(-30f, 30f), p.R(0f, 180f), p.R(-30f, 30f), p.R(0.8f, 2.6f), p.R(0.5f, 1.3f), p.R(0.8f, 1.9f), c);
    }

    // A round hole through a wall: four blocks round a square, and a collar.
    static void Pierced(Pen p, float x, float y, float z, float w, float h, float d, float r, float cx, float cy, Color c, bool solid = true)
    {
        float left = w * 0.5f + cx - r, right = w * 0.5f - cx - r, below = cy - r, above = h - cy - r;
        p.Box(x - w * 0.5f + left * 0.5f, y, z, left, h, d, c);
        p.Box(x + w * 0.5f - right * 0.5f, y, z, right, h, d, c);
        p.Box(x + cx, y, z, r * 2f, below, d, c);
        p.Slab(x + cx, y + h - above * 0.5f, z, 0f, 0f, 0f, r * 2f, above, d, c);
        p.Lathe(Quaternion.Euler(-90f, 0f, 0f), x + cx, y + cy, z, 24, Tone(c, 0.86f), true, new[] { -d * 0.5f - 0.35f, r, -d * 0.5f - 0.35f, r * 1.44f, d * 0.5f + 0.35f, r * 1.44f, d * 0.5f + 0.35f, r, -d * 0.5f - 0.35f, r });
        if (!solid) return;
        p.Solid(x - w * 0.5f + left * 0.5f, y, z, left, h, d);
        p.Solid(x + w * 0.5f - right * 0.5f, y, z, right, h, d);
        p.Solid(x + cx, y, z, r * 2f, below, d);
        p.Solid(x + cx, y + h - above, z, r * 2f, above, d);
    }

    public override void Rubble(Pen p, bool all)
    {
        if (!all) { if (p.Odds(0.5)) Chips(p, p.R(-8f, 8f), p.R(-8f, 8f), 5f, 2, slate); return; }
        // Not smashed: set down flat, in pieces, in a row.
        for (int i = 0; i < 4; i++) p.Slab((i - 1.5f) * 5.6f, 0.9f + i * 0.12f, p.R(-2f, 2f), p.R(-3f, 3f), p.R(-6f, 6f), i * 3f, 5f, 1.6f, 12f, walls[i % 3]);
        p.Solid(0f, 0f, 0f, 21f, 1.7f, 11f);
        Chips(p, 0f, 0f, 11f, 5, slate);
    }

    // ── Dwellings, perhaps ───────────────────────────────────────────────────

    void Blank(Pen p)
    {
        Color c = Wall(p);
        float w = p.R(9f, 13f), h = p.R(6f, 9.5f), d = p.R(9f, 13f), sink = p.Odds(0.35) ? p.R(3f, 8f) : 0f;
        Skirt(p, 0f, 0f, w, d);
        p.Slab(0f, h * 0.5f - (sink > 0f ? 0.6f : 0f), 0f, sink, 0f, sink * 0.6f, w, h, d, c);
        if (sink <= 0f)
        {
            Seam(p, 0f, h * 0.62f, 0f, w + 0.06f, 0.16f, d + 0.06f);
            p.Box(w * p.R(-0.25f, 0.25f), 0f, -d * 0.5f, 1.3f, h * 0.86f, 0.3f, hole); // one slot, full height
        }
        else p.Slab(w * 0.2f, h * 0.45f - 0.6f, 0f, sink, 0f, sink * 0.6f, 1.2f, h * 0.7f, d + 0.3f, hole);
        p.Solid(0f, 0f, 0f, w, h, d);
        if (p.Odds(0.6)) // a smaller one, exactly like it
        {
            float s = p.R(0.35f, 0.5f), x = (p.Odds(0.5) ? 1f : -1f) * (w * 0.5f + w * s * 0.5f + 1.2f);
            p.Box(x, 0f, p.R(-3f, 3f), w * s, h * s, d * s, Tone(c, 0.86f));
            p.Solid(x, 0f, 0f, w * s, h * s, d * s);
        }
        Chips(p, 0f, -d * 0.5f, 5f, 2, c);
    }

    // Two slabs that would both be down but for each other.
    void Leaning(Pen p)
    {
        Color c = Wall(p);
        float h = p.R(14f, 20f), t = p.R(22f, 32f), d = p.R(9f, 15f), run = Mathf.Sin(t * Mathf.Deg2Rad) * h, rise = Mathf.Cos(t * Mathf.Deg2Rad) * h;
        for (int s = -1; s <= 1; s += 2)
        {
            p.Slab(s * run * 0.5f, rise * 0.5f, s * 0.8f, 0f, 0f, s * t, 1.7f, h * 1.05f, d, s < 0 ? c : Tone(c, 0.8f));
            p.SolidLean(s * run, 0f, s * 0.8f, s * 0.6f, rise, s * 0.8f, 2.6f, d, 4);
        }
        if (p.Odds(0.6))
        {
            float x = run + 3.4f;
            p.Slab(x, rise * 0.32f, 0f, 0f, 0f, t + 14f, 1.5f, h * 0.8f, d * 0.8f, Tone(c, 0.9f));
            p.SolidLean(x + h * 0.26f, 0f, 0f, x - h * 0.24f, rise * 0.66f, 0f, 3f, d * 0.8f, 3);
        }
        Skirt(p, 0f, 0f, run * 2f, d);
        p.Box(0f, 0f, 0f, 3.2f, 3.2f, 3.2f, coal);
        p.Solid(0f, 0f, 0f, 3.2f, 3.2f, 3.2f);
    }

    // A pyramid the wrong way up. In this gravity. On purpose.
    void PointDown(Pen p)
    {
        Color c = Wall(p);
        float w = p.R(20f, 25f), h = p.R(13f, 18f);
        p.Box(0f, 0f, 0f, 9f, 2.4f, 9f, coal, 0.94f);
        p.Box(0f, 2.4f, 0f, w * 0.17f, h, w * 0.17f, c, 1f / 0.17f);
        p.Box(0f, 2.4f + h, 0f, w, 2.6f, w, Tone(c, 0.9f));
        Seam(p, 0f, 2.4f + h - 0.1f, 0f, w + 0.08f, 0.22f, w + 0.08f);
        p.Box(0f, 5f + h, 0f, w * 0.5f, 0.05f, w * 0.5f, hole);
        for (int s = -1; s <= 1; s += 2) p.Box(s * w * 0.5f, 2.4f + h + 0.8f, 0f, 0.2f, 1.1f, w * 0.4f, hole);
        Chips(p, 0f, 0f, w * 0.5f, 3, c);
        p.Solid(0f, 0f, 0f, 9f, 2.4f, 9f);
        p.Solid(0f, 2.4f, 0f, w * 0.34f, h * 0.35f, w * 0.34f);
        p.Solid(0f, 2.4f + h * 0.35f, 0f, w * 0.6f, h * 0.3f, w * 0.6f);
        p.Solid(0f, 2.4f + h * 0.65f, 0f, w * 0.9f, h * 0.35f + 2.6f, w * 0.9f);
    }

    void EyeWall(Pen p)
    {
        Color c = Wall(p);
        float w = p.R(22f, 27f), h = p.R(15f, 21f), r = h * p.R(0.26f, 0.32f);
        Pierced(p, 0f, 0f, 0f, w, h, 4.6f, r, p.R(-0.16f, 0.16f) * w, h * 0.52f, c);
        Seam(p, -w * 0.36f, 0f, 0f, 0.18f, h + 0.05f, 4.7f);
        Seam(p, w * 0.36f, 0f, 0f, 0.18f, h + 0.05f, 4.7f);
        p.Box(w * 0.3f, 0f, 6.6f, 9f, h * 0.45f, 7f, Tone(c, 0.8f)); // what it was the wall of
        p.Solid(w * 0.3f, 0f, 6.6f, 9f, h * 0.45f, 7f);
        Skirt(p, 0f, 0f, w, 4.6f);
        Chips(p, 0f, -4f, 8f, 2, c);
    }

    void Table(Pen p)
    {
        Color c = Wall(p);
        float w = p.R(22f, 27f), h = p.R(6f, 9f), d = p.R(15f, 19f), t = p.R(3f, 5f);
        for (int i = 0; i < 3; i++)
        {
            float x = (i == 0 ? -0.34f : i == 1 ? 0.36f : 0.1f) * w, z = (i == 2 ? 0.3f : -0.2f) * d;
            p.Box(x, 0f, z, 4.6f, h, 4.6f, i == 1 ? coal : Tone(c, 0.8f));
            p.Solid(x, 0f, z, 4.6f, h, 4.6f);
        }
        p.Slab(0f, h + t * 0.5f, 0f, 0f, 0f, 0f, w, t, d, c);
        Seam(p, 0f, h + t * 0.36f, 0f, w + 0.06f, 0.2f, d + 0.06f);
        p.Solid(0f, h, 0f, w, t, d);
        float s = p.R(4f, 6f);
        p.Box(w * 0.24f, h + t, d * 0.1f, s, s, s, coal);
        p.Solid(w * 0.24f, h + t, d * 0.1f, s, s, s);
        Skirt(p, 0f, 0f, w * 0.8f, d * 0.7f);
    }

    // A disc on edge, a third of it under the street.
    void Wheel(Pen p)
    {
        Color c = Wall(p);
        float r = p.R(8f, 11f), t = 3.2f, y = r * 0.42f;
        float cut = Mathf.Sqrt(r * r - y * y); // half width where it meets the ground
        const int n = 9; // upright strips, so nothing runs down into the ground
        for (int i = 0; i < n; i++)
        {
            float x = ((i + 0.5f) / n * 2f - 1f) * r, hh = Mathf.Sqrt(r * r - x * x), low = Mathf.Max(0f, y - hh);
            p.Box(x, low, 0f, r * 2f / n, y + hh - low - 0.5f, t, c);
        }
        p.Arch(0f, y, 0f, 0f, r - 0.4f, 1.8f, t + 0.9f, 18, Tone(c, 0.8f), -Mathf.Asin(y / r) * 57.3f + 6f, 180f + Mathf.Asin(y / r) * 57.3f - 6f);
        p.Disc(0f, y, -t * 0.5f - 0.1f, 0f, r * 0.3f, hole, 20);
        p.Disc(0f, y, t * 0.5f + 0.1f, 180f, r * 0.3f, hole, 20);
        Skirt(p, 0f, 0f, cut * 2f, t);
        p.Solid(0f, 0f, 0f, r * 1.9f, y + r * 0.42f, t + 0.6f);
        p.Solid(0f, y + r * 0.42f, 0f, r * 1.4f, r * 0.5f, t + 0.6f);
        if (p.Odds(0.5)) { p.Slab(r * 0.6f, 0.7f, -6f, 4f, 20f, 3f, 7f, 1.4f, 4.6f, slate); p.Solid(r * 0.6f, 0f, -6f, 7f, 1.4f, 4.6f, 20f); }
    }

    // Twelve beams and a block that was carried in and never carried out.
    void Cage(Pen p)
    {
        Color c = Wall(p);
        float w = p.R(16f, 20f), h = p.R(13f, 17f), b = 2.4f;
        for (int i = 0; i < 4; i++)
        {
            float x = (i % 2 * 2 - 1) * (w - b) * 0.5f, z = (i / 2 * 2 - 1) * (w - b) * 0.5f;
            p.Box(x, 0f, z, b, h, b, c);
            p.Solid(x, 0f, z, b, h, b);
        }
        for (int s = -1; s <= 1; s += 2)
        {
            p.Slab(0f, h - b * 0.5f, s * (w - b) * 0.5f, 0f, 0f, 0f, w - b * 2f, b, b, c);
            p.Slab(s * (w - b) * 0.5f, h - b * 0.5f, 0f, 0f, 0f, 0f, b, b, w - b * 2f, Tone(c, 0.92f));
            p.Solid(0f, h - b, s * (w - b) * 0.5f, w - b * 2f, b, b);
            p.Solid(s * (w - b) * 0.5f, h - b, 0f, b, b, w - b * 2f);
        }
        float m = w * p.R(0.36f, 0.48f), off = p.R(-1.5f, 1.5f);
        p.Box(off, 0f, 0f, m, m, m, coal, 1f, p.Odds(0.4) ? 45f : 0f);
        p.Solid(off, 0f, 0f, m, m, m);
        Skirt(p, 0f, 0f, w, w);
    }

    // ── The middle of town ───────────────────────────────────────────────────

    void Monolith(Pen p)
    {
        Color c = Wall(p);
        float w = p.R(14f, 19f), h = p.R(34f, 46f), d = p.R(6f, 8.5f);
        bool notched = p.Odds(0.5);
        Skirt(p, 0f, 0f, w, d);
        p.Box(0f, 0f, 0f, w + 4f, 2.2f, d + 4f, coal, 0.96f);
        if (notched) // one bite out of it, dead square
        {
            float cut = h * p.R(0.5f, 0.66f), cw = w * 0.42f, ch = h * 0.16f;
            p.Box(0f, 0f, 0f, w, cut, d, c);
            p.Box(-w * 0.5f + (w - cw) * 0.5f, cut, 0f, w - cw, ch, d, c);
            p.Slab(0f, (cut + ch + h) * 0.5f, 0f, 0f, 0f, 0f, w, h - cut - ch, d, c);
            p.Solid(0f, 0f, 0f, w, cut, d);
            p.Solid(-w * 0.5f + (w - cw) * 0.5f, cut, 0f, w - cw, ch, d);
            p.Solid(0f, cut + ch, 0f, w, h - cut - ch, d);
        }
        else
        {
            p.Box(0f, 0f, 0f, w, h, d, c);
            p.Box(p.R(-0.2f, 0.2f) * w, h * 0.12f, 0f, 0.7f, h * 0.76f, d + 0.12f, hole); // slit, right through
            p.Solid(0f, 0f, 0f, w, h, d);
        }
        for (int i = 1; i < (notched ? 3 : 4); i++) Seam(p, 0f, h * i * 0.24f, 0f, w + 0.05f, 0.18f, d + 0.05f);
        // Its shadow, in stone, laid out behind.
        p.Slab(w * 0.5f + 3.6f, 1.1f, 2f, 0f, 12f, 0f, 4.4f, 2.2f, 17f, slate);
        p.Solid(w * 0.5f + 3.6f, 0f, 2f, 4.4f, 2.2f, 17f, 12f);
        Chips(p, 0f, -d, 7f, 3, c);
    }

    void InvertedSteps(Pen p)
    {
        Color c = Wall(p);
        int n = 4 + p.rng.Next(2);
        float w = 9f, y = 0f, h = p.R(6.4f, 8f);
        p.Box(0f, 0f, 0f, 15f, 1.6f, 15f, coal, 0.96f);
        for (int i = 0; i < n; i++)
        {
            p.Slab(0f, y + h * 0.5f, 0f, 0f, 0f, 0f, w, h, w, i % 2 == 0 ? c : Tone(c, 0.84f));
            p.Solid(0f, y, 0f, w, h, w);
            y += h;
            if (i < n - 1) { Seam(p, 0f, y - 0.12f, 0f, w + 0.4f, 0.24f, w + 0.4f); w += 4.9f; }
        }
        p.Box(0f, y, 0f, w * 0.62f, 0.06f, w * 0.62f, hole);
        for (int s = 0; s < 4; s++) { var o = p.On(0f, 0f, 0f, s * 90f); o.Box(0f, y - h * 0.7f, -w * 0.5f, w * 0.5f, h * 0.34f, 0.2f, hole); }
        Skirt(p, 0f, 0f, 15f, 15f);
        Chips(p, 0f, 0f, 13f, 4, c);
    }

    // The hole is wide enough to fly. Nobody says what it frames.
    void PiercedSlab(Pen p)
    {
        Color c = Wall(p);
        float w = 28f, h = p.R(31f, 38f), r = p.R(8f, 9f);
        Pierced(p, 0f, 0f, 0f, w, h, 6.5f, r, 0f, h - r * 1.44f - 2.2f, c);
        p.Box(0f, 0f, 0f, w + 3f, 2.4f, 10f, coal, 0.97f);
        Seam(p, 0f, h * 0.24f, 0f, w + 0.05f, 0.2f, 6.55f);
        for (int s = -1; s <= 1; s += 2)
        {
            p.Push(s * 9f, 0f, 6f, 3f, h * 0.42f, 7f, 0f, -3f, Tone(c, 0.8f), 0.6f);
            p.Solid(s * 9f, 0f, 5f, 3f, h * 0.3f, 5f);
        }
        Skirt(p, 0f, 0f, w, 10f);
    }

    // Three blocks, each as far off the last as it can go and not fall.
    void Offset(Pen p)
    {
        Color c = Wall(p);
        float w = p.R(13f, 16f), y = 0f, x = 0f, z = 0f, m = p.Odds(0.5) ? 1f : -1f;
        int n = 4;
        Skirt(p, 0f, 0f, w, w);
        for (int i = 0; i < n; i++)
        {
            float h = p.R(8f, 12f), k = 1f + 0.12f * (i % 2);
            p.Slab(x, y + h * 0.5f, z, 0f, 0f, 0f, w * k, h, w * k, i == 1 ? coal : i % 2 == 0 ? c : Tone(c, 0.82f));
            p.Solid(x, y, z, w * k, h, w * k);
            if (i == 2) p.Box(x, y + h * 0.3f, z - w * k * 0.5f, w * 0.34f, w * 0.34f, 0.2f, hole);
            y += h;
            if (i % 2 == 0) x += m * w * 0.3f; else { z += w * 0.26f; x -= m * w * 0.34f; }
        }
        Chips(p, 0f, 0f, 10f, 3, c);
    }

    // Lumen's hall, room for room: the same ring, the same steps, the same
    // round thing in the middle. Only flat, and black, and down.
    void TwinHall(Pen p)
    {
        for (int i = 0; i < 2; i++) p.Turned(0f, i * 0.6f, 0f, 28, i == 0 ? slate : coal, 0f, 19.5f - i * 1.6f, 0.6f, 19.5f - i * 1.6f, 0.6f, 5f);
        for (int i = 0; i < 8; i++)
        {
            float a = i * 45f + 22.5f, h = i % 2 == 0 ? 31f : 25f;
            var o = p.On(0f, 0f, 0f, a);
            if (i == 5) // this one went
            {
                o.Slab(0f, 2f, 20f, 86f, 0f, 3f, 8.4f, 22f, 2.4f, bone);
                o.Solid(0f, 0f, 20f, 8.4f, 3.2f, 22f);
                o.Box(0f, 0f, 14f, 8.6f, 5f, 2.4f, bone, 0.94f);
                continue;
            }
            o.Slab(0f, h * 0.48f, 11.6f, -17f, 0f, 0f, 8.6f, h, 2.4f, i % 2 == 0 ? bone : walls[1]);
            o.Slab(0f, h * 0.48f, 10.3f, -17f, 0f, 0f, 0.6f, h * 0.8f, 0.3f, hole); // the rib that used to carry the light
            o.SolidLean(0f, 0f, 15.6f, 0f, h * 0.94f, 7.4f, 8.4f, 3.4f, 5);
        }
        p.Blob(0f, 3f, 0f, 6.4f, 6.4f, 6.4f, hole, 20, 12); // the note, on the floor
        p.Solid(0f, 0f, 0f, 9f, 8f, 9f);
        // And over it, held up by nothing anyone can find, the weight.
        p.Box(0f, 25f, 0f, 2.6f, 11f, 2.6f, bone, 8.6f);
        p.Box(0f, 36f, 0f, 22.4f, 3f, 22.4f, walls[1]);
        Seam(p, 0f, 35.9f, 0f, 22.5f, 0.3f, 22.5f);
        for (int i = 0; i < 4; i++) { var o = p.On(0f, 0f, 0f, i * 90f + 45f); o.Tube(0f, 27f, 7.4f, 0f, 35f, 6.4f, 0.9f, 0.9f, coal, 6); }
        p.Solid(0f, 28f, 0f, 9f, 5f, 9f);
        p.Solid(0f, 32f, 0f, 20f, 7f, 20f);
    }

    // ── The street ───────────────────────────────────────────────────────────

    public override void Lamp(Pen p) // a post with a hole through it. Lamps, or not
    {
        p.Box(0f, 0f, 0f, 1f, 4.6f, 0.6f, slate);
        p.Ring(Quaternion.Euler(-90f, 0f, 0f), 0f, 5.4f, 0.3f, 1.05f, 0.4f, 0.6f, 12, bone);
    }

    public override void Stall(Pen p, Color cloth) { p.Box(0f, 0f, 0f, 3f, 1f, 1.2f, slate); p.Solid(0f, 0f, 0f, 3f, 1f, 1.2f); }

    public override void Planter(Pen p) { p.Box(0f, 0f, 0f, 1.8f, 1.8f, 1.8f, coal, 1f, 45f); p.Solid(0f, 0f, 0f, 2.2f, 1.8f, 2.2f); }

    public override void Bench(Pen p) => p.Box(0f, 0f, 0f, 3f, 0.55f, 1f, bone);

    // All the same, evenly spaced, facing in.
    public override void Edge(Pen p, float len, int i)
    {
        float w = len * 0.56f;
        p.Box(0f, 0f, 0f, w, 9f, 4f, bone);
        p.Box(0f, 0f, -2f, 1f, 7.4f, 0.12f, hole);
        p.Box(0f, 0f, 0f, w + 1.6f, 0.8f, 5.6f, dust, 0.9f);
        p.Solid(0f, 0f, 0f, w, 9f, 4f);
    }

    public override void Paving(Pen p, float half, float len, bool village) // one black line down the middle, never broken
    {
        p.Box(0f, 0f, 0f, 0.5f, 0.12f, len, hole);
    }

    public override void Plaza(Pen p, float r) => p.Ring(0f, 0f, 0f, r * 0.9f, 0.5f, 0.12f, 36, hole);

    public override void BankShell(Pen p, Color stoneDark, Color gold)
    {
        p.Box(0f, 1f, 2f, 23f, 13f, 14f, bone);
        Seam(p, 0f, 9.8f, 2f, 23.1f, 0.2f, 14.1f);
        for (int i = -1; i <= 1; i += 2) { p.Box(i * 9.4f, 1f, -5.1f, 1.2f, 11f, 0.3f, hole); p.Box(i * 13.4f, 0f, 2f, 2.4f, 16.6f, 11f, slate); }
        p.Box(0f, 1f, -5f, 8.8f, 8.8f, 0.6f, coal);
        p.Box(0f, 14f, -2.4f, 17f, 5.6f, 1.2f, coal);
    }

    public override float BankSignY => 15.3f;
    public override float BankSignZ => -3.1f;

    public override void GarageShell(Pen p, Color wall)
    {
        for (int i = -1; i <= 1; i += 2) p.Box(i * 9.2f, 0f, 0f, 2.4f, 7f, 15f, slate);
        p.Box(0f, 0f, 7f, 18f, 7f, 1.6f, slate);
        p.Slab(0f, 9f, 0.6f, 0f, 0f, 0f, 24f, 4f, 16.4f, bone);
        Seam(p, 0f, 7.8f, 0.6f, 24.1f, 0.2f, 16.5f);
    }

    public override void SignPost(Pen p, bool tall) { }
}
