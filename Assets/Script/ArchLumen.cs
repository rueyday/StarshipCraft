using UnityEngine;

// Lumen Vash, the Hollow Choir. They don't build so much as sing a thing up
// and wait: petals, shells, pipes, forks. Nothing is square, nothing is quite
// touching, and the light comes through the seams because nobody cut a window.
public partial class ArchLumen : Architecture
{
    static readonly Color pearl = RGB(0.78f, 0.76f, 0.84f), lilac = RGB(0.48f, 0.38f, 0.64f), deep = RGB(0.17f, 0.24f, 0.36f), rose = RGB(0.72f, 0.5f, 0.62f),
                          shell = RGB(0.62f, 0.74f, 0.76f),
                          mint = Lit(0.45f, 1f, 0.8f), violet = Lit(0.72f, 0.5f, 1f), glowPearl = Lit(0.8f, 0.95f, 1f, 0.55f);

    public ArchLumen()
    {
        walls = new[] { pearl, shell, lilac, rose };
        trim = deep; plaza = RGB(0.3f, 0.44f, 0.45f); lit = mint; accent = mint;
        paving = RGB(0.23f, 0.25f, 0.35f); kerb = RGB(0.56f, 0.6f, 0.68f);
        cloths = new[] { lilac, rose, Lit(0.45f, 1f, 0.8f, 0.4f) }; neon = new[] { mint, violet };
        names = new[] { "FIRST VOICE", "UNISON", "THE LOW CHOIR", "ANTIPHON", "DESCANT", "STILLWATER", "CADENCE", "REFRAIN", "HALF-LIGHT", "PSALTER", "THE BRIGHT STEPS", "OVERTONE", "LULLABY", "CANTICLE", "SOFT LANDING", "VESPER" };

        Form bud = F("Bud", Grade.Solid, Bud), nautilus = F("Nautilus", Grade.Solid, Nautilus), bloom = F("Crystal bloom", Grade.Solid, CrystalBloom),
             pipes = F("Pipes", Grade.Heavy, Pipes), lily = F("Lily", Grade.Solid, Lily), chimes = F("Chimes", Grade.Solid, Chimes), forks = F("Small forks", Grade.Heavy, Forks),
             calyx = F("Calyx", Grade.Giant, Calyx), fork = F("Tuning fork", Grade.Giant, TuningFork), organ = F("Great organ", Grade.Giant, GreatOrgan), spiral = F("Spiral", Grade.Giant, Spiral);
        crown = new[] { F("The long note", Grade.Giant, LongNote), F("The listeners", Grade.Giant, Listeners) };
        hall = F("Resonance hall", Grade.Giant, ResonanceHall);
        edge = new[] { bud, bud, bud, nautilus, nautilus, bloom, pipes, lily, chimes, forks };
        core = new[] { calyx, calyx, fork, organ, spiral, spiral, pipes };
        village = new[] { bud, bud, bud, nautilus, nautilus, chimes, lily, bloom };
    }

    static Color Glows(Pen p) => p.Odds(0.7) ? mint : violet;

    // n petals round a middle, all leaning the same way.
    static void Whorl(Pen p, float x, float y, float z, int n, float r, float h, float w, float thick, float belly, float tip, Color c, float turn, int rings = 6, float blunt = 0f)
    {
        for (int i = 0; i < n; i++)
        {
            float a = (turn + i * 360f / n) * Mathf.Deg2Rad;
            p.Petal(x + Mathf.Sin(a) * r, y, z + Mathf.Cos(a) * r, a * Mathf.Rad2Deg, h * (1f - 0.08f * (i % 3)), w, thick, belly, tip, i % 2 == 0 ? c : Tone(c, 0.88f), rings, 6, blunt);
        }
    }

    // One pipe: foot, body, and a lit mouth cut in it.
    static void Pipe(Pen p, float x, float y, float z, float r, float h, float face, Color c, Color voice)
    {
        p.Smooth(x, y, z, 7, c, 0f, r * 0.5f, r * 1.5f, r, h, r * 0.94f, h + 0.01f, r * 0.7f, h - r * 0.5f, 0.05f);
        Vector3 o = Quaternion.Euler(0f, face, 0f) * Vector3.back * r * 0.86f;
        p.Box(x + o.x, y + r * 1.9f, z + o.z, r * 1.1f, r * 1.1f, r * 0.5f, voice, 0.55f, face);
        p.Turned(x, y + h - r * 1.1f, z, 7, deep, 0f, r * 1.09f, r * 0.35f, r * 1.07f);
    }

    static void Halo(Pen p, float x, float y, float z, float r, float bar, Color c, Color light, float ax = 0f, float az = 0f)
    {
        var tilt = Quaternion.Euler(ax, 0f, az);
        p.Ring(tilt, x, y, z, r, bar, bar * 0.7f, 16, c);
        p.Lathe(tilt, x, y + bar * 0.78f, z, 16, light, false, new[] { 0f, r - bar * 0.3f, 0.01f, r - bar * 0.7f });
    }

    static void Crystal(Pen p, float x, float y, float z, float ax, float az, float w, float h, Color c)
    {
        var up = Quaternion.Euler(ax, 0f, az) * Vector3.up;
        Vector3 a = new Vector3(x, y, z) + up * h * 0.32f, b = new Vector3(x, y, z) + up * h * 0.82f;
        p.Slab(a.x, a.y, a.z, ax, 0f, az, w * 0.86f, h * 0.64f, w * 0.86f, c, 1.16f);
        p.Slab(b.x, b.y, b.z, ax, 0f, az, w, h * 0.36f, w, c, 0.05f);
    }

    // ── Houses ───────────────────────────────────────────────────────────────

    // Petals nearly shut round a lamp, with a gap left to come in by.
    void Bud(Pen p)
    {
        Color c = Wall(p), glow = Glows(p);
        int n = 1 + (p.Odds(0.5) ? 1 : 0) + (p.Odds(0.3) ? 1 : 0);
        for (int i = 0; i < n; i++)
        {
            float k = i == 0 ? 1f : p.R(0.55f, 0.75f), x = i == 0 ? 0f : i == 1 ? 8.6f : -7.4f, z = i == 0 ? 0f : i == 1 ? 3f : 5f, h = p.R(10f, 14f) * k, r = 4.6f * k;
            p.Smooth(x, 0f, z, 10, deep, 0f, r * 1.5f, 0.6f * k, r * 1.3f, 0.75f * k, 0.1f);
            p.Smooth(x, 0.5f * k, z, 10, glow, 0f, r * 0.8f, h * 0.24f, r * 1.0f, h * 0.5f, r * 0.72f, h * 0.72f, r * 0.24f, h * 0.8f, 0.05f);
            Whorl(p, x, 0.3f, z, 6, r * 0.78f, h, r * 0.62f, r * 0.2f, r * 0.42f, -r * 0.7f, c, 30f, 5);
            Whorl(p, x, 0.2f, z, 6, r * 1.05f, h * 0.5f, r * 0.5f, r * 0.16f, r * 0.34f, r * 0.5f, Tone(c, 0.72f), 0f, 4);
            p.Solid(x, 0f, z, r * 2f, h * 0.7f, r * 2f);
            if (i > 0) p.Tube(x * 0.35f, 1.6f, z * 0.35f, x * 0.75f, 1.4f, z * 0.75f, 1.3f, 1.1f, c, 9);
        }
        for (int i = 0; i < 3; i++) { float a = p.R(0f, 6f), d = p.R(8f, 11f); p.Blob(Mathf.Cos(a) * d, p.R(1.4f, 3f), Mathf.Sin(a) * d, 0.35f, 0.5f, 0.35f, glow, 5, 3); }
    }

    // A shell on edge, chamber on chamber, the newest one open to the street.
    void Nautilus(Pen p)
    {
        Color c = Wall(p), glow = Glows(p);
        const int n = 11;
        float s0 = p.R(0.9f, 1.15f), cy = 6.6f * s0, cz = 1.6f;
        for (int i = n - 1; i >= 0; i--)
        {
            float a = (-128f + i * 41f) * Mathf.Deg2Rad, k = Mathf.Pow(0.865f, i), r = 4.7f * s0 * k, d = 5.4f * s0 * k;
            float z = cz + Mathf.Cos(a) * d, y = cy + Mathf.Sin(a) * d;
            p.Blob(0f, Mathf.Max(y, r * 0.7f), z, r * 1.02f, r, r, i % 2 == 0 ? c : Tone(c, 0.72f), 11, 5);
            if (i > 1 && i < 8) for (int s = -1; s <= 1; s += 2) p.Blob(s * r * 0.98f, y, z, r * 0.1f, r * 0.17f, r * 0.17f, glow, 5, 3);
        }
        // The lip, and the light inside.
        var tilt = Quaternion.Euler(-78f, 0f, 0f);
        p.Lathe(tilt, 0f, 4.3f * s0, cz - 5.4f * s0, 14, pearl, false, new[] { -1f, 4f * s0, 1.6f, 4.5f * s0, 2.4f, 5f * s0, 2.5f, 4.4f * s0, 1.6f, 3.6f * s0 });
        p.Lathe(tilt, 0f, 4.3f * s0, cz - 5.4f * s0, 12, glow, false, new[] { 1.6f, 3.8f * s0, 1.7f, 0.05f });
        p.Petal(-6.4f, 0f, 3f, -70f, 9f, 1.5f, 0.4f, 0.8f, 2.6f, lilac);
        p.Petal(6.2f, 0f, 4.4f, 80f, 6.5f, 1.3f, 0.4f, 0.8f, 2.2f, Tone(c, 0.8f));
        p.Solid(0f, 0f, cz, 9f * s0, 11.6f * s0, 13f * s0);
    }

    // Grown where the ground hums. People hollow out the big ones.
    void CrystalBloom(Pen p)
    {
        Color c = p.Odds(0.5) ? lilac : shell;
        p.Smooth(0f, 0f, 0f, 12, deep, 0f, 9.4f, 1.2f, 7.6f, 2.2f, 4f, 2.4f, 0.05f);
        int n = 8 + p.rng.Next(4);
        for (int i = 0; i < n; i++)
        {
            float a = i * 360f / n + p.R(-10f, 10f), lean = p.R(14f, 48f), h = p.R(8f, 17f), r = p.R(1.6f, 4.4f);
            float sx = Mathf.Cos(a * Mathf.Deg2Rad), sz = Mathf.Sin(a * Mathf.Deg2Rad);
            Crystal(p, sx * r, 0.6f, sz * r, sz * lean, -sx * lean, p.R(1.6f, 2.8f), h, i % 4 == 0 ? glowPearl : i % 2 == 0 ? c : Tone(c, 0.76f));
        }
        float t = p.R(20f, 28f);
        Crystal(p, 0f, 0f, 0f, 3f, 4f, 4.8f, t, c);
        Crystal(p, 1.4f, 0f, 1.6f, -8f, -9f, 3.4f, t * 0.72f, Tone(c, 0.85f));
        p.Solid(0f, 0f, 0f, 6f, t * 0.75f, 6f);
        p.Solid(0f, 0f, 0f, 12f, 5.5f, 12f);
        Halo(p, 0f, t * 0.56f, 0f, 5.6f, 0.5f, pearl, mint, 12f, 6f);
    }

    // A rank of organ pipes over a shell sounding-board: a chapel, or a school.
    void Pipes(Pen p)
    {
        Color c = Wall(p), voice = Glows(p);
        int n = 11 + p.rng.Next(2) * 2;
        float peak = p.R(25f, 36f);
        for (int i = 0; i < 5; i++) p.Petal((i - 2f) * 4.6f, 0f, 5f + Mathf.Abs(i - 2f) * -0.9f, (i - 2f) * 16f, peak * (0.82f - 0.13f * Mathf.Abs(i - 2f)), 3.9f, 0.9f, 1.4f, 3.4f, Tone(lilac, i % 2 == 0 ? 1f : 0.82f), 7, 8, 0.7f);
        for (int i = 0; i < n; i++)
        {
            float u = (i / (float)(n - 1) - 0.5f) * 2f, a = u * 62f * Mathf.Deg2Rad;
            float h = peak * (1f - 0.66f * Mathf.Pow(Mathf.Abs(u), 1.3f)) * (i % 2 == 0 ? 1f : 0.86f), r = 1.05f + 0.35f * (1f - Mathf.Abs(u));
            Pipe(p, Mathf.Sin(a) * 11.5f, 1.8f, 7f - Mathf.Cos(a) * 9.4f + (i % 2) * 1.7f, r, h, -u * 40f, i % 3 == 0 ? pearl : c, voice);
        }
        p.Smooth(0f, 0f, 0f, 16, deep, 0f, 13f, 0.9f, 12.2f, 1.9f, 9f, 2.6f, 5f, 2.8f, 0.05f);
        for (int i = 0; i < 3; i++) p.Turned(0f, 0f, -8f + i * 1.3f, 14, kerb, 0f, 6.4f - i, 0.5f + i * 0.4f, 6.4f - i, 0.5f + i * 0.4f, 0.1f);
        p.Solid(0f, 0f, 1f, 17f, peak * 0.45f, 9f);
        p.Solid(0f, peak * 0.45f, 0f, 9f, peak * 0.4f, 6f);
        Halo(p, 0f, peak * 0.62f, -5f, 3.4f, 0.4f, pearl, voice, 74f, 0f);
    }

    // Somewhere soft to land.
    void Lily(Pen p)
    {
        Color c = Wall(p);
        float h = p.R(7f, 12f), r = 12.5f;
        p.Smooth(0f, 0f, 0f, 14, c, 0f, 5f, h * 0.12f, 2.6f, h * 0.45f, 1.8f, h * 0.75f, 3.6f, h * 0.92f, r * 0.72f, h, r);
        p.Turned(0f, h, 0f, 14, deep, 0f, r, 0.5f, r * 0.96f, 0.5f, 0.1f);
        p.Ring(0f, h + 0.5f, 0f, r * 0.6f, 0.35f, 0.1f, 18, mint);
        Whorl(p, 0f, h - 0.4f, 0f, 9, r * 0.92f, 3.6f, 3.2f, 0.5f, 0.7f, 2.4f, c, 20f, 5, 0.8f);
        p.Petal(-4f, 0f, 1.5f, 200f, h * 1.02f, 1.6f, 0.4f, 2.4f, 5f, lilac);
        p.Solid(0f, 0f, 0f, 4.2f, h, 4.2f);
        p.Solid(0f, h - 1.2f, 0f, r * 1.6f, 1.7f, r * 1.6f);
        for (int i = 0; i < 3; i++) { float a = i * 2.1f + 0.5f; p.Smooth(Mathf.Cos(a) * 8.5f, 0f, Mathf.Sin(a) * 8.5f, 12, Tone(c, 0.85f), 0f, 0.7f, 1.8f, 0.4f, 2.6f, 2.6f, 2.8f, 0.05f); }
        if (p.Odds(0.6)) p.Freighter(h + 0.5f, 0.62f, pearl, lilac, mint, p.R(0f, 360f));
    }

    // Two horns bowing to each other, and stones that hang in the note between.
    void Chimes(Pen p)
    {
        Color c = Wall(p), glow = Glows(p);
        float h = p.R(20f, 28f);
        for (int s = -1; s <= 1; s += 2)
        {
            p.Petal(s * 8.5f, 0f, 0f, s * 90f, h * (s > 0 ? 1f : 0.82f), 2f, 1.8f, 3.6f, -9f, c, 9, 9, 0.6f);
            p.Petal(s * 9.8f, 0f, 1.6f, s * 70f, h * 0.45f, 1.5f, 1f, 2f, 3f, Tone(lilac, 0.95f));
            p.Solid(s * 9.4f, 0f, 0f, 3.4f, h * 0.6f, 3f);
        }
        for (int i = 0; i < 6; i++) // the stones, longest in the middle
        {
            float x = (i - 2.5f) * 2.1f, l = 6.5f - Mathf.Abs(i - 2.5f) * 1.5f, y = h * 0.3f + Mathf.Abs(i - 2.5f) * 1.1f;
            p.Smooth(x, y, p.R(-0.6f, 0.6f), 7, i % 2 == 0 ? pearl : glow, 0f, 0.05f, l * 0.3f, 0.62f, l * 0.8f, 0.5f, l, 0.05f);
        }
        p.Turned(0f, 0f, 0f, 14, deep, 0f, 6f, 0.5f, 5.6f, 0.5f, 0.1f);
        p.Ring(0f, 0.5f, 0f, 4.4f, 0.4f, 0.1f, 14, glow);
        p.Solid(0f, h * 0.3f, 0f, 11f, 6f, 1.6f);
    }

    static void Fork(Pen p, float x, float z, float turn, float r, float h, Color c, Color glow)
    {
        var o = p.On(x, 0f, z, turn);
        float y = h * 0.3f;
        Whorl(o, 0f, 0f, 0f, 5, r * 0.7f, y * 0.8f, r * 0.62f, r * 0.2f, r * 0.24f, -r * 0.45f, Tone(c, 0.76f), 0f, 5, 0.4f);
        o.Smooth(0f, 0f, 0f, 10, c, 0f, r * 0.95f, y * 0.4f, r * 0.42f, y, r * 0.36f);
        o.Hoop(0f, y + r, 0f, 0f, r, r * 0.32f, 8, c, 180f, 360f);
        for (int s = -1; s <= 1; s += 2)
        {
            o.Petal(s * r, y + r - 0.2f, 0f, s * 90f, h - y - r, r * 0.42f, r * 0.36f, -r * 0.12f, r * 0.42f, c, 6, 8, 1f);
            o.Box(s * r * 0.7f, y + r, 0f, 0.4f, (h - y - r) * 0.72f, r * 0.2f, glow, 0.8f);
            o.Solid(s * r, y, 0f, r * 0.7f, (h - y) * 0.92f, r * 0.7f);
        }
        Halo(o, 0f, y + r + (h - y) * 0.2f, 0f, r * 0.52f, r * 0.12f, pearl, glow);
        o.Blob(0f, y + r + (h - y) * 0.42f, 0f, r * 0.24f, r * 0.42f, r * 0.24f, glow, 8, 5);
        o.Solid(0f, 0f, 0f, r * 1.5f, y, r * 1.5f);
    }

    void Forks(Pen p)
    {
        int n = 3;
        for (int i = 0; i < n; i++)
        {
            float a = (i * 120f + 90f) * Mathf.Deg2Rad;
            Fork(p, Mathf.Cos(a) * 8f, Mathf.Sin(a) * 7f, p.R(-30f, 30f) + i * 60f, 2.7f, p.R(16f, 26f) + (i == 0 ? 8f : 0f), Wall(p), Glows(p));
        }
        p.Turned(0f, 0f, 0f, 14, deep, 0f, 5f, 0.5f, 4.6f, 0.5f, 0.1f);
        p.Dome(0f, 0.4f, 0f, 3.4f, 2.8f, 12, glowPearl);
        p.Solid(0f, 0f, 0f, 5f, 2.6f, 5f);
    }

    // ── Downtown ─────────────────────────────────────────────────────────────

    // Flower out of flower out of flower.
    void Calyx(Pen p)
    {
        Color c = Wall(p), glow = Glows(p);
        float h = p.R(46f, 60f), y = 0f, r = 8f;
        p.Smooth(0f, 0f, 0f, 14, Tone(c, 0.8f), 0f, r * 1.2f, h * 0.05f, r * 0.75f, h * 0.2f, r * 0.62f, h * 0.45f, r * 0.55f, h * 0.7f, r * 0.34f, h * 0.9f, r * 0.12f, h, 0.05f);
        int whorls = 4;
        for (int i = 0; i < whorls; i++)
        {
            float k = 1f - i * 0.2f, hh = h * 0.3f * (1f - i * 0.08f);
            p.Smooth(0f, y + hh * 0.42f, 0f, 14, glow, 0f, r * 0.62f * k, hh * 0.1f, r * 0.84f * k, hh * 0.3f, r * 0.84f * k, hh * 0.44f, r * 0.5f * k);
            Whorl(p, 0f, y, 0f, 6, r * 0.62f * k, hh * 1.1f, r * 0.56f * k, r * 0.13f * k, r * 0.42f * k, i == whorls - 1 ? -r * 0.2f : r * p.R(0.35f, 0.6f) * k, i % 2 == 0 ? c : Tone(c, 0.9f), i * 30f, 7, 0.3f);
            p.Solid(0f, y, 0f, r * 1.9f * k, hh * 0.86f, r * 1.9f * k);
            y += h * 0.205f;
        }
        Halo(p, 0f, h * 0.66f, 0f, r * 1.25f, 0.8f, pearl, glow, 7f, -5f);
        Halo(p, 0f, h * 0.87f, 0f, r * 0.75f, 0.6f, pearl, glow, -9f, 4f);
        p.Blob(0f, h + 2.4f, 0f, 1f, 1.7f, 1f, glow, 8, 6);
        p.Solid(0f, y, 0f, r * 0.7f, h - y, r * 0.7f);
        for (int i = 0; i < 2; i++) p.Petal((i * 2 - 1) * 2.6f, 0f, -9f, (i * 2 - 1) * 80f, 6f, 1.6f, 0.5f, 0.6f, -2.4f, lilac, 6); // the porch
        p.Smooth(0f, 0f, -8f, 8, dark, 0f, 1.8f, 3f, 1.5f, 4f, 0.05f);
    }

    void TuningFork(Pen p)
    {
        Color c = Wall(p), glow = Glows(p);
        float h = p.R(52f, 66f);
        Fork(p, 0f, 0f, p.R(35f, 55f), 7.4f, h, c, glow); // cornerwise, so it is a fork from every street
        for (int i = 0; i < 6; i++) { float a = i * 1.047f + 0.5f; p.Petal(Mathf.Cos(a) * 8.6f, 0f, Mathf.Sin(a) * 8.6f, 90f - a * Mathf.Rad2Deg, 7f, 3f, 0.7f, 0.8f, 2.8f, i % 2 == 0 ? lilac : c, 6); }
        p.Turned(0f, 0f, 0f, 18, deep, 0f, 13f, 0.7f, 12.4f, 0.7f, 0.1f);
        Halo(p, 0f, h * 0.62f, 0f, 11.6f, 0.9f, c, glow, 6f, 8f);
        for (int i = 0; i < 3; i++) p.Blob(0f, h * (0.7f + i * 0.09f), 0f, 1.1f - i * 0.25f, 1.6f - i * 0.3f, 1.1f - i * 0.25f, i % 2 == 0 ? pearl : glow, 8, 5);
    }

    void GreatOrgan(Pen p)
    {
        Color c = Wall(p), voice = Glows(p);
        float peak = p.R(48f, 60f);
        p.Smooth(0f, 0f, 0f, 18, deep, 0f, 14.4f, 1.4f, 13.4f, 3f, 11.4f, 5f, 8f, 5.4f, 0.05f);
        for (int ring = 0; ring < 3; ring++)
        {
            int n = ring == 0 ? 1 : ring == 1 ? 6 : 11;
            float d = ring * 4.3f + (ring == 2 ? 1.4f : 0f);
            for (int i = 0; i < n; i++)
            {
                float a = (i + 0.5f * ring) * 6.283f / n, spiral = i / (float)n;
                float h = ring == 0 ? peak : ring == 1 ? peak * (0.58f + 0.3f * spiral) : peak * (0.2f + 0.4f * spiral);
                Pipe(p, Mathf.Sin(a) * d, ring == 2 ? 1.6f : 3f, Mathf.Cos(a) * d, ring == 0 ? 2.6f : ring == 1 ? 1.9f : 1.6f, h, 180f + a * Mathf.Rad2Deg, i % 3 == 0 ? pearl : i % 3 == 1 ? c : Tone(c, 0.82f), voice);
            }
        }
        Halo(p, 0f, peak * 0.72f, 0f, 9.4f, 0.8f, pearl, voice, 0f, 7f);
        Halo(p, 0f, peak * 0.9f, 0f, 6.4f, 0.6f, pearl, voice, 8f, 0f);
        p.Solid(0f, 0f, 0f, 21f, peak * 0.26f, 21f);
        p.Solid(0f, peak * 0.26f, 0f, 12f, peak * 0.46f, 12f);
        p.Solid(0f, peak * 0.72f, 0f, 5f, peak * 0.32f, 5f);
    }

    // A turret shell twisting up out of the street, lit along the thread.
    void Spiral(Pen p)
    {
        Color c = Wall(p), glow = Glows(p);
        const int n = 15;
        float h = p.R(46f, 62f), way = p.Odds(0.5) ? 1f : -1f, y = 0f, a = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)n, r = Mathf.Lerp(9.2f, 0.9f, Mathf.Pow(t, 0.8f)), off = r * 0.34f, x = Mathf.Cos(a) * off, z = Mathf.Sin(a) * off;
            p.Blob(x, y + r * 0.42f, z, r, r * 0.66f, r, i % 2 == 0 ? c : Tone(c, 0.86f), 13, 5);
            p.Blob(x + Mathf.Cos(a) * r * 0.93f, y + r * 0.42f, z + Mathf.Sin(a) * r * 0.93f, r * 0.14f, r * 0.2f, r * 0.14f, glow, 5, 3);
            if (i % 3 == 0) p.Solid(x * 0.5f, i == 0 ? 0f : y, z * 0.5f, r * 1.75f, h * 0.17f, r * 1.75f);
            y += Mathf.Lerp(1.55f, 0.5f, t) * h / n;
            a += way * 1.04f;
        }
        p.Smooth(0f, y - 1f, 0f, 7, glow, 0f, 0.6f, 5f, 0.05f);
        for (int i = 0; i < 5; i++) p.Petal(Mathf.Sin(i * 1.257f) * 9f, 0f, Mathf.Cos(i * 1.257f) * 9f, i * 72f, p.R(6f, 10f), 3f, 0.7f, 1f, 2.6f, i % 2 == 0 ? lilac : Tone(c, 0.8f), 6);
        Halo(p, 0f, h * 0.7f, 0f, 7.4f, 0.7f, pearl, glow, 10f, 0f);
    }

    // The First Voice's hall: sails of shell round one held note.
    void ResonanceHall(Pen p)
    {
        for (int i = 0; i < 3; i++) p.Turned(0f, i * 0.5f, 0f, 28, i == 1 ? deep : kerb, 0f, 19.5f - i * 1.2f, 0.5f, 19.5f - i * 1.2f, 0.5f, 8f);
        for (int i = 0; i < 8; i++)
        {
            float a = (i * 45f + 22.5f) * Mathf.Deg2Rad, s = Mathf.Sin(a), c = Mathf.Cos(a), h = i % 2 == 0 ? 33f : 27f;
            p.Petal(s * 12.5f, 1f, c * 12.5f, a * Mathf.Rad2Deg, h, 5.2f, 1f, 4.4f, -9.5f, i % 2 == 0 ? pearl : shell, 10, 10, 0.5f);
            p.Petal(s * 12.1f, 1.2f, c * 12.1f, a * Mathf.Rad2Deg, h * 0.86f, 0.5f, 1.1f, 3.6f, -8.2f, mint, 8, 6, 0.5f); // light down the rib, inside
            p.Petal(s * 15.4f, 0.8f, c * 15.4f, a * Mathf.Rad2Deg, h * 0.42f, 3.8f, 0.8f, 1.6f, 4.6f, lilac, 7, 8, 0.4f);
            p.Solid(s * 13.6f, 0f, c * 13.6f, 5f, h * 0.36f, 5f, a * Mathf.Rad2Deg);
            p.Solid(s * 14.4f, h * 0.36f, c * 14.4f, 4.4f, h * 0.36f, 4.4f, a * Mathf.Rad2Deg);
        }
        // The note.
        p.Smooth(0f, 1.4f, 0f, 14, deep, 0f, 6f, 1.6f, 3.4f, 5f, 1f, 6.4f, 0.05f);
        p.Blob(0f, 15f, 0f, 4.2f, 5f, 4.2f, Lit(0.62f, 1f, 0.9f), 16, 10);
        Halo(p, 0f, 15f, 0f, 7f, 0.7f, pearl, violet, 24f, 0f);
        Halo(p, 0f, 15f, 0f, 8.4f, 0.6f, pearl, violet, -18f, 22f);
        Halo(p, 0f, 31f, 0f, 9.5f, 1f, pearl, mint);
        Halo(p, 0f, 36.5f, 0f, 6.8f, 0.8f, pearl, mint, 4f, 3f);
        Halo(p, 0f, 41f, 0f, 4.4f, 0.6f, pearl, mint, -5f, 0f);
        p.Smooth(0f, 27f, 0f, 9, glowPearl, 0f, 0.05f, 5f, 1.4f, 9f, 0.9f, 22f, 0.05f);
        p.Solid(0f, 0f, 0f, 7f, 5f, 7f);
        p.Solid(0f, 10f, 0f, 8f, 10f, 8f);
    }

    // ── The street ───────────────────────────────────────────────────────────

    public override void Lamp(Pen p) // a bowed stem and a drop that isn't attached
    {
        p.Petal(0f, 0f, 0f, 180f, 6.4f, 0.32f, 0.3f, -0.4f, 2f, kerb, 6, 6, 1f);
        p.Smooth(0f, 4.6f, -1.9f, 7, mint, 0f, 0.05f, 0.4f, 0.42f, 0.8f, 0.36f, 1.4f, 0.05f);
        p.Ring(Quaternion.Euler(12f, 0f, 0f), 0f, 4.9f, -1.9f, 0.8f, 0.16f, 0.12f, 9, pearl);
    }

    public override void Stall(Pen p, Color cloth)
    {
        p.Smooth(0f, 0f, 0f, 10, shell, 0f, 0.7f, 0.5f, 0.5f, 0.9f, 1.5f, 1.05f, 1.6f, 1.05f, 0.05f);
        p.Petal(-1.5f, 0f, 0.8f, 180f, 3.4f, 1.5f, 0.12f, -0.2f, 1.9f, cloth, 6, 7, 0.5f);
        p.Petal(1.5f, 0f, 0.8f, 180f, 3f, 1.5f, 0.12f, -0.2f, 1.8f, lilac, 6, 7, 0.5f);
        for (int i = 0; i < 4; i++) p.Blob(Mathf.Cos(i * 1.57f) * 0.8f, 1.3f, Mathf.Sin(i * 1.57f) * 0.7f, 0.22f, 0.3f, 0.22f, i % 2 == 0 ? mint : rose, 6, 4);
        p.Solid(0f, 0f, 0f, 3f, 2.5f, 2f);
    }

    public override void Planter(Pen p)
    {
        p.Smooth(0f, 0f, 0f, 9, deep, 0f, 1.3f, 0.4f, 1.1f, 0.7f, 0.6f, 0.75f, 0.05f);
        for (int i = 0; i < 5; i++) { float a = i * 72f, r = a * Mathf.Deg2Rad; Crystal(p, Mathf.Cos(r) * 0.5f, 0.3f, Mathf.Sin(r) * 0.5f, Mathf.Sin(r) * 24f, -Mathf.Cos(r) * 24f, 0.5f, p.R(1.6f, 3.4f), i % 2 == 0 ? glowPearl : lilac); }
        p.Solid(0f, 0f, 0f, 2f, 1.8f, 2f);
    }

    public override void Bench(Pen p)
    {
        p.Blob(0f, 0.5f, 0f, 1.5f, 0.2f, 0.55f, pearl, 10, 4); // floats
        p.Blob(0f, 0.16f, 0f, 0.9f, 0.06f, 0.3f, mint, 8, 4);
    }

    // Standing horns round the city, each tuned a step from the last.
    public override void Edge(Pen p, float len, int i)
    {
        float h = 13f + 9f * Mathf.Abs(Mathf.Sin(i * 0.9f));
        p.Petal(0f, 0f, 0f, 0f, h, 1.5f, 1.2f, 2.4f, -5f, i % 2 == 0 ? pearl : shell, 8, 8, 0.6f);
        p.Petal(len * 0.32f, 0f, 1f, 20f, h * 0.5f, 1.2f, 0.7f, 1.4f, 2f, lilac, 6);
        p.Smooth(0f, h * 0.55f, -2.4f, 7, i % 2 == 0 ? mint : violet, 0f, 0.05f, 0.9f, 0.6f, 1.6f, 0.5f, 3f, 0.05f);
        p.Solid(0f, 0f, 0.8f, 2.6f, h * 0.7f, 2.6f);
    }

    public override void Paving(Pen p, float half, float len, bool village) // ripples
    {
        for (int i = -1; i <= 1; i++) p.Slab(i * half * 0.5f, 0.05f, (i & 1) * 2f, 0f, i * 9f, 0f, 0.18f, 0.14f, len * 0.42f, i == 0 ? violet : mint, 0.4f);
        if (!village) p.Ring(0f, 0f, 0f, 2.3f, 0.3f, 0.12f, 14, kerb);
    }

    public override void Plaza(Pen p, float r)
    {
        for (int i = 0; i < 2; i++) p.Ring(0f, 0f, 0f, r * (0.82f + 0.12f * i), 0.3f, 0.12f, 40, i == 0 ? mint : violet);
    }

    public override void BankShell(Pen p, Color stoneDark, Color gold)
    {
        p.Hull(0f, 6f, 2f, 90f, 16, pearl, -13f, 0.5f, 1.5f, -2f, -11f, 5f, 5f, -0.8f, -5f, 7.4f, 6.4f, 0f, 0f, 7.8f, 7f, 0.4f, 5f, 7.4f, 6.4f, 0f, 11f, 5f, 5f, -0.8f, 13f, 0.5f, 1.5f, -2f);
        for (int i = -3; i <= 3; i++)
            if (i != 0) p.Petal(i * 3.7f + (i < 0 ? -1.6f : 1.6f), 0.4f, -4.6f + Mathf.Abs(i) * 0.7f, 180f + i * -9f, 15.5f - Mathf.Abs(i) * 2.2f, 1.7f, 0.6f, 0.9f, -1.6f, Mathf.Abs(i) == 2 ? lilac : shell, 7, 8, 0.7f);
        p.Turned(0f, 1f, -0.6f, 16, stoneDark, 0f, 4.8f, 8.4f, 4.6f, 9.4f, 2f, 9.4f, 0.1f);
        for (int s = -1; s <= 1; s += 2) p.Smooth(s * 9.6f, 0.6f, -5f, 8, gold, 0f, 0.1f, 1.4f, 0.4f, 5f, 0.3f, 7f, 0.05f);
        p.Petal(0f, 10f, 3f, 180f, 11f, 9.8f, 0.8f, 1f, 1.4f, deep, 6, 12, 0.9f);
    }

    public override float BankSignY => 14.6f;
    public override float BankSignZ => -3.4f;

    public override void GarageShell(Pen p, Color wall)
    {
        for (int i = -1; i <= 1; i += 2)
        {
            p.Petal(i * 8.6f, 0f, 0f, i * 90f, 9.4f, 7.6f, 0.7f, 1.2f, -6f, i < 0 ? shell : pearl, 7, 12, 1f);
            p.Petal(i * 9.8f, 0f, -4f, i * 70f, 12f, 2.2f, 0.7f, 2f, 1.6f, lilac, 7);
        }
        p.Hull(0f, 8.5f, 0f, 0f, 16, shell, -8.4f, 8f, 0.9f, 0f, -7f, 9.6f, 1.5f, 0f, 0f, 10f, 1.7f, 0f, 6f, 8.4f, 1.4f, 0f, 9f, 0.5f, 0.3f, 0f);
        p.Box(0f, 0f, 7f, 17f, 7f, 0.8f, deep, 0.94f);
    }

    public override void SignPost(Pen p, bool tall) // nothing holds it up; it just agrees to stay
    {
        p.Smooth(0f, 0f, 0f, 9, deep, 0f, 0.8f, 0.3f, 0.6f, 0.5f, 0.05f);
        p.Blob(0f, 0.9f, 0f, 0.3f, 0.4f, 0.3f, mint, 6, 4);
        for (int i = -1; i <= 1; i += 2) p.Petal(i * (tall ? 0.8f : 2f), tall ? 1.4f : 2.2f, 0f, i * 90f, tall ? 5.6f : 3.4f, 0.4f, 0.16f, 0.3f, -0.3f, pearl, 6, 6);
    }

    // A seed: one drop, three fins, no engine you can point to.
    public override void Craft(Pen p)
    {
        p.Hull(0f, 0.9f, 0f, 0f, 10, pearl, -3.4f, 0.05f, 0.05f, 0.6f, -2f, 0.6f, 0.5f, 0.3f, 0.4f, 1.5f, 1f, 0f, 2f, 1.2f, 0.8f, 0f, 3f, 0.1f, 0.1f, 0f);
        p.Blob(0f, 1.6f, 0.9f, 0.8f, 0.55f, 1.2f, mint, 8, 5);
        for (int i = -1; i <= 1; i += 2) p.Hull(i * 1.9f, 0.9f, -0.8f, i * -24f, 7, lilac, -2.4f, 0.1f, 0.05f, 0.5f, -0.6f, 0.9f, 0.14f, 0.1f, 1.6f, 0.1f, 0.05f, 0f);
        p.Ring(0f, 0.7f, -1.2f, 2.4f, 0.2f, 0.14f, 14, mint);
    }
}
