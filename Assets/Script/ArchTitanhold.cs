using UnityEngine;

// Titanhold, the Ninth Foundry. Walls lean in because they are holding
// something up or keeping something out. Slits for windows, a fire in the
// middle of everything, and chimneys counted like rank.
public partial class ArchTitanhold : Architecture
{
    static readonly Color iron = RGB(0.23f, 0.18f, 0.16f), rust = RGB(0.5f, 0.23f, 0.12f), pale = RGB(0.85f, 0.7f, 0.48f),
                          soot = RGB(0.15f, 0.12f, 0.11f), cloth = RGB(0.62f, 0.16f, 0.1f), teal = RGB(0.16f, 0.38f, 0.38f),
                          fire = Lit(1f, 0.27f, 0.04f, 0.85f), slit = Lit(1f, 0.55f, 0.2f, 0.75f);

    public ArchTitanhold()
    {
        walls = new[] { RGB(0.74f, 0.56f, 0.36f), RGB(0.64f, 0.44f, 0.27f), RGB(0.8f, 0.65f, 0.45f), RGB(0.56f, 0.36f, 0.23f) };
        trim = iron; plaza = RGB(0.62f, 0.49f, 0.32f); lit = slit; accent = fire;
        paving = RGB(0.33f, 0.26f, 0.2f); kerb = RGB(0.5f, 0.38f, 0.26f);
        cloths = new[] { cloth, teal, rust }; neon = new[] { Lit(1f, 0.45f, 0.12f, 0.8f), Lit(1f, 0.75f, 0.3f, 0.7f) };
        names = new[] { "NINTH FOUNDRY", "DRY ANCHORAGE", "TALLOW GATE", "SIXFOLD", "OXIDE", "HALE'S REST", "LOW KILN", "CINDERMARK", "BRASS LANTERN", "SCALDWELL", "HOPPER'S END", "TIN CATHEDRAL", "DUSTBOWL", "ANVIL ROW", "SUNDERLY", "FLINT CROSSING" };

        Form compound = F("Compound", Grade.Solid, Compound), dome = F("Sunk dome", Grade.Solid, SunkDome), catcher = F("Wind-catchers", Grade.Solid, WindCatchers),
             kilns = F("Kilns", Grade.Solid, Kilns), works = F("Works", Grade.Heavy, Works), block = F("Bastion block", Grade.Heavy, BastionBlock),
             bay = F("Dock", Grade.Heavy, Dock), zig = F("Ziggurat", Grade.Giant, Ziggurat), keep = F("Keep", Grade.Giant, Keep), gate = F("Gate", Grade.Giant, ColossalGate);
        crown = new[] { F("Nine stacks", Grade.Giant, NineStacks), F("The hammer", Grade.Giant, Hammer) };
        hall = F("Ninth Foundry", Grade.Giant, Foundry);
        edge = new[] { compound, compound, compound, dome, dome, catcher, kilns, works, block, bay };
        core = new[] { zig, zig, keep, keep, gate, works, block };
        village = new[] { compound, compound, compound, dome, dome, catcher, kilns, catcher };
    }

    // A wall that leans in, with a coping round the top. Returns the roof height.
    static float Batter(Pen p, float x, float y, float z, float w, float h, float d, Color c, float taper = 0.84f, float turn = 0f)
    {
        p.Box(x, y, z, w, h, d, c, taper, turn);
        p.Box(x, y + h * 0.985f, z, w * taper + 0.9f, 1.1f, d * taper + 0.9f, Tone(c, 0.72f), 0.96f, turn);
        p.Solid(x, y, z, w * (0.5f + taper * 0.5f), h + 1f, d * (0.5f + taper * 0.5f), turn);
        return y + h * 0.985f + 1.1f;
    }

    // Ribs standing against the front and back of a Batter with these numbers.
    static void Ribs(Pen p, float y, float w, float h, float d, float taper, int n, float wide, float deep, Color c)
    {
        for (int i = 0; i < n; i++)
            for (int s = -1; s <= 1; s += 2)
            {
                float x = ((i + 0.5f) / n - 0.5f) * w * 0.94f;
                p.Push(x, y, s * (d * 0.5f), wide, h * 0.94f, deep, -x * (1f - taper), -s * (d * 0.5f * (1f - taper) + deep * 0.22f), c, 0.6f);
            }
    }

    // A slot with a fire behind it.
    static void Slot(Pen p, float x, float y, float z, float w, float h, float turn = 0f)
    {
        var o = p.On(x, y, z, turn);
        o.Box(0f, -0.3f, 0f, w + 1.2f, h + 0.9f, 0.9f, iron, 0.85f);
        o.Box(0f, 0f, -0.16f, w, h, 0.8f, fire, 0.8f);
        o.Box(0f, h * 0.5f, -0.4f, w + 0.5f, 0.35f, 0.5f, iron);
    }

    static void Chimney(Pen p, float x, float y, float z, float r, float h, Color c, bool alight = true)
    {
        p.Turned(x, y, z, 12, c, 0f, r * 1.5f, h * 0.1f, r * 1.2f, h * 0.88f, r * 0.8f, h * 0.93f, r * 1.12f, h, r * 1.12f, h, r * 0.75f);
        p.Smooth(x, y + h - 0.1f, z, 12, alight ? fire : soot, 0f, r * 0.8f, 0.1f, 0.05f);
        for (int i = 0; i < 2; i++) p.Band(x, y + h * (0.4f + i * 0.26f), z, r * (1.12f - i * 0.12f), r * 0.3f, h * 0.035f, 12, iron);
        p.Solid(x, y, z, r * 1.9f, h, r * 1.9f);
    }

    static void Shade(Pen p, float x, float y, float z, float w, float d, float tilt, Color c)
    {
        p.Slab(x, y, z, tilt, 0f, 0f, w, 0.14f, d, c);
        for (int i = 0; i < 2; i++) p.Tube(x + (i * 2 - 1) * w * 0.46f, y - 3f, z - d * 0.45f, x + (i * 2 - 1) * w * 0.46f, y + 0.4f, z - d * 0.45f, 0.1f, 0.1f, iron, 4);
    }

    static void Catcher(Pen p, float x, float y, float z, float w, float h, Color c, float turn)
    {
        var o = p.On(x, y, z, turn);
        o.Box(0f, 0f, 0f, w, h, w, c, 0.78f);
        float t = w * 0.78f;
        o.Box(0f, h, 0f, t + 0.8f, 0.6f, t + 0.8f, Tone(c, 0.72f));
        o.Box(0f, h + 0.6f, 0f, t * 0.7f, h * 0.24f, t * 0.7f, soot);
        for (int i = 0; i < 4; i++)
        {
            o.Box((i % 2 * 2 - 1) * t * 0.42f, h + 0.6f, (i / 2 * 2 - 1) * t * 0.42f, t * 0.2f, h * 0.24f, t * 0.2f, c);
            var side = o.On(0f, h + 0.6f, 0f, i * 90f);
            for (int j = -1; j <= 1; j++) side.Box(j * t * 0.19f, 0f, -t * 0.42f, t * 0.06f, h * 0.24f, t * 0.16f, c);
        }
        o.Beam(0f, h * 1.24f + 0.6f, 0f, t + 1.4f, 0.8f, t + 1.4f, c, 0.86f);
        for (int j = 0; j < 3; j++) o.Box(0f, h * (0.35f + j * 0.18f), 0f, t * 1.6f, 0.3f, 0.3f, iron, 1f, j * 90f); // the scaffold poles they leave in
        o.Solid(0f, 0f, 0f, w * 0.9f, h * 1.24f + 1.4f, w * 0.9f);
    }

    // ── Houses ───────────────────────────────────────────────────────────────

    // Mud-cast boxes shouldered together round a yard.
    void Compound(Pen p)
    {
        Color wall = Wall(p);
        int n = 2 + p.rng.Next(3);
        float m = p.Odds(0.5) ? 1f : -1f;
        for (int i = 0; i < n; i++)
        {
            float w = p.R(7.5f, 11f), d = p.R(7f, 9.5f), h = i == 0 ? p.R(7f, 10.5f) : p.R(4.2f, 7f), x = m * (i == 0 ? -2.5f : i == 1 ? 6f : i == 2 ? 3f : -7.5f), z = i == 0 ? 1.5f : i == 1 ? 2.5f : i == 2 ? 8f : -3.5f;
            float top = Batter(p, x, 0f, z, w, h, d, i % 2 == 0 ? wall : Tone(wall, 1.1f), 0.86f);
            p.Panes(x, h * 0.3f, z, w * 0.96f, h * 0.62f, d * 0.96f, 1, 4, slit, dark, 0.6f);
            for (int j = 0; j < 4; j++) p.Box(x + (j - 1.5f) * w * 0.2f, h * 0.86f, z, 0.35f, 0.35f, d * 1.02f, iron); // roof beams poke through
            if (i == 0) { p.Box(x, 0f, z - d * 0.49f, 3.4f, 4.4f, 1.2f, Tone(wall, 0.75f), 0.82f); p.Box(x, 0f, z - d * 0.49f - 0.35f, 1.7f, 2.9f, 0.8f, dark, 0.9f); }
            if (i == 1) Shade(p, x, top + 2.6f, z, w * 0.8f, d * 0.8f, 9f, p.Odds(0.5) ? cloth : teal);
            if (i == 2) p.Dome(x, top - 0.4f, z, Mathf.Min(w, d) * 0.36f, 2.4f, 10, pale);
        }
        // The yard wall, jars, and a smoking oven.
        p.Box(m * 5f, 0f, -6.5f, 10f, 2.2f, 0.9f, Tone(wall, 0.85f), 0.95f);
        p.Solid(m * 5f, 0f, -6.5f, 10f, 2.2f, 0.9f);
        for (int i = 0; i < 3; i++) p.Smooth(m * (2f + i * 1.3f), 0f, -5f, 7, i == 1 ? teal : rust, 0f, 0.3f, 0.6f, 0.55f, 1.1f, 0.25f, 1.3f, 0.35f);
        p.Dome(m * 8.4f, 0f, -4f, 1.5f, 1.7f, 9, pale);
        p.Disc(m * 8.4f, 0.8f, -5.5f, 0f, 0.55f, fire, 7);
        if (p.Odds(0.45)) Catcher(p, -m * 9f, 0f, 5f, 3.4f, p.R(11f, 15f), wall, 0f);
    }

    // Most of it is under the sand, where it is cool.
    void SunkDome(Pen p)
    {
        Color wall = Wall(p);
        float r = p.R(8f, 10f), h = r * p.R(0.52f, 0.66f);
        p.Turned(0f, 0f, 0f, 16, Tone(walls[1], 0.9f), 0f, r * 1.42f, 1.5f, r * 1.1f, 1.5f, r * 0.9f);
        p.Dome(0f, 0.8f, 0f, r, h, 16, wall);
        for (int i = 0; i < 6; i++) // ribs over the shell
        {
            float a = i * 60f;
            var o = p.On(0f, 0.8f, 0f, a);
            o.Slab(0f, h * 0.34f, -r * 0.93f, 22f, 0f, 0f, 1.1f, h * 0.86f, 0.9f, iron, 0.8f);
        }
        p.Turned(0f, 0.8f + h * 0.94f, 0f, 10, iron, 0f, r * 0.34f, 1.4f, r * 0.28f, 1.4f, r * 0.2f, 0.9f, 0.05f);
        p.PaneRing(0f, h * 0.42f + 0.8f, 0f, r * 0.95f, 12, 0.5f, 1.6f, slit, dark, 0.8f);
        Batter(p, 0f, 0f, -r * 1.12f, 5.6f, 4.6f, 7f, wall, 0.8f);
        p.Box(0f, 0f, -r * 1.12f - 3.5f, 2.4f, 3.1f, 0.6f, dark, 0.8f);
        Slot(p, 0f, 3.5f, -r * 1.12f - 3.05f, 1.7f, 0.5f);
        p.Solid(0f, 0f, 0f, r * 1.7f, h * 0.7f + 0.8f, r * 1.7f);
        if (p.Odds(0.6)) { Catcher(p, r * 1.2f, 0f, r * 0.6f, 3.2f, p.R(9f, 13f), wall, 20f); }
        else for (int i = 0; i < 2; i++) { p.Dome(r * 1.1f, 0.3f, (i - 0.3f) * 6f, 3f, 2f, 9, pale); p.Solid(r * 1.1f, 0f, (i - 0.3f) * 6f, 4.6f, 1.8f, 4.6f); }
    }

    // Slotted towers that swallow the wind and send it down into the street.
    void WindCatchers(Pen p)
    {
        Color wall = Wall(p);
        int n = 2 + p.rng.Next(2);
        float top = Batter(p, 0f, 0f, 1f, 19f, 5f, 12f, Tone(wall, 0.92f), 0.9f);
        p.Panes(0f, 0.8f, 1f, 18.4f, 3.8f, 11.6f, 1, 9, slit, dark, 0.6f);
        for (int i = 0; i < n; i++) Catcher(p, (i - (n - 1) * 0.5f) * 6.6f, top - 1f, 1f + (i % 2) * 2f, 5.2f, p.R(12f, 20f), i % 2 == 0 ? wall : pale, 0f);
        Shade(p, 0f, 3.8f, -7.4f, 13f, 4.6f, -10f, cloth);
        p.Box(0f, 0f, -4.8f, 2.4f, 3f, 0.8f, dark, 0.9f);
    }

    // ── Works ────────────────────────────────────────────────────────────────

    // Bottle ovens on a firing floor.
    void Kilns(Pen p)
    {
        int n = 2 + p.rng.Next(2);
        p.Box(0f, 0f, 0f, 24f, 1.4f, 16f, iron, 0.94f);
        p.Solid(0f, 0f, 0f, 23f, 1.4f, 15.5f);
        for (int i = 0; i < n; i++)
        {
            float x = (i - (n - 1) * 0.5f) * (n == 2 ? 10.5f : 7.8f), z = i % 2 * 2.5f, h = p.R(15f, 21f), r = n == 2 ? 4.8f : 3.8f;
            p.Smooth(x, 1.3f, z, 12, i == 1 ? pale : Wall(p), 0f, r, h * 0.26f, r * 1.06f, h * 0.44f, r * 0.84f, h * 0.62f, r * 0.45f, h * 0.8f, r * 0.31f, h * 0.96f, r * 0.3f, h, r * 0.4f);
            for (int j = 0; j < 3; j++) p.Band(x, 2.6f + j * h * 0.11f, z, r * 1.1f, 0.5f, 0.5f, 12, iron);
            Slot(p, x, 1.6f, z - r * 1.02f, 1.9f, 2.6f);
            for (int j = -1; j <= 1; j += 2) p.Disc(x + j * r * 0.72f, 3f, z - r * 0.8f, -j * 42f, 0.5f, fire, 7);
            p.Smooth(x, 1.2f + h, z, 10, fire, 0f, r * 0.36f, 0.05f, 0.05f);
            p.Solid(x, 1.4f, z, r * 1.75f, h * 0.45f, r * 1.75f);
            p.Solid(x, 1.4f + h * 0.45f, z, r * 0.8f, h * 0.55f, r * 0.8f);
        }
        for (int i = 0; i < 3; i++) p.Box(p.R(-10f, 10f), 1.4f, -6.2f, 2f, p.R(0.8f, 1.8f), 1.5f, rust, 0.9f);
    }

    // A rolling mill: sawtooth roof, tap-holes glowing along the street.
    void Works(Pen p)
    {
        Color wall = Wall(p);
        float w = 25f, d = 16f, h = 11f;
        p.Box(0f, 0f, 0f, w, h, d, wall, 0.9f);
        Ribs(p, 0f, w, h, d, 0.9f, 5, 1.6f, 2.4f, Tone(wall, 0.8f));
        for (int i = -1; i <= 2; i++) Slot(p, (i - 0.5f) * w * 0.188f, 1.2f, -d * 0.49f, 2.2f, 4.2f);
        for (int i = 0; i < 4; i++) // sawteeth, glass to the north
        {
            float x = (i - 1.5f) * w * 0.215f;
            p.Push(x, h, 0f, w * 0.215f, 4.6f, d * 0.88f, w * 0.1f, 0f, iron, 0.06f);
            p.Slab(x + w * 0.105f, h + 1.7f, 0f, 0f, 0f, 2f, 0.3f, 2.6f, d * 0.7f, slit, 0.8f);
        }
        for (int i = 0; i < 3; i++) Chimney(p, (i - 1) * 7.6f, 0f, d * 0.5f + 1.6f, 1.9f, p.R(27f, 38f) - Mathf.Abs(i - 1) * 4f, i == 1 ? rust : wall);
        p.Tube(-w * 0.5f, 7f, d * 0.3f, -w * 0.5f - 3f, 7f, d * 0.3f, 1.2f, 1.2f, rust, 8);
        p.Tube(-w * 0.5f - 3f, 0f, d * 0.3f, -w * 0.5f - 3f, 8f, d * 0.3f, 1.2f, 1.2f, rust, 8);
        p.Solid(0f, 0f, 0f, w * 0.95f, h, d);
        p.Solid(0f, h, 0f, w * 0.84f, 3.4f, d * 0.7f);
    }

    // Flats, by the Foundry's lights: a fort with washing on it.
    void BastionBlock(Pen p)
    {
        Color wall = Wall(p);
        int tiers = 2 + p.rng.Next(2);
        float w = p.R(20f, 24f), d = 16f, y = 0f, tp = 0.88f;
        for (int i = 0; i < tiers; i++)
        {
            float h = p.R(10f, 13.5f) - i * 1.6f;
            Ribs(p, y, w, h, d, tp, i == 0 ? 4 : 3, 1.9f, 2.8f - i * 0.6f, Tone(wall, 0.82f));
            float t = Batter(p, 0f, y, 0f, w, h, d, i % 2 == 0 ? wall : Tone(wall, 1.1f), tp);
            p.Panes(0f, y + h * 0.16f, 0f, w * 0.96f, h * 0.7f, d * 0.96f, 2, 10, slit, dark, 0.5f);
            if (i == 0)
                for (int c = 0; c < 4; c++) // corner turrets
                {
                    float x = (c % 2 * 2 - 1) * w * 0.46f, z = (c / 2 * 2 - 1) * d * 0.46f;
                    p.Push(x, 0f, z, 5.2f, h + 3.4f, 5.2f, -Mathf.Sign(x) * 1f, -Mathf.Sign(z) * 1f, Tone(wall, 0.9f), 0.62f);
                    p.Push(x - Mathf.Sign(x), h + 3.4f, z - Mathf.Sign(z), 3.9f, 1.8f, 3.9f, 0f, 0f, iron, 0.5f);
                    p.Solid(x, 0f, z, 4.2f, h + 4.4f, 4.2f);
                }
            y = t - 0.2f;
            if (i > 0) for (int s = -1; s <= 1; s += 2) Shade(p, s * w * 0.2f, y - h * 0.32f, -d * 0.5f - 1.4f, w * 0.26f, 3.4f, -14f, s < 0 ? cloth : teal);
            w *= tp * 0.78f; d *= tp * 0.82f;
        }
        p.Box(0f, 0f, -8.6f, 5f, 5.6f, 2.4f, Tone(wall, 0.75f), 0.84f);
        p.Door(-9.8f, iron, dark, fire, 2.4f);
        p.Turned(w * 0.2f, y, 0f, 9, rust, 0f, 2f, 3.2f, 2f, 3.8f, 0.4f, 3.8f, 0.05f);
        p.Box(-w * 0.25f, y, 0f, 3f, 2.2f, 3f, iron, 0.9f);
    }

    // Open to the sky and nothing else.
    void Dock(Pen p)
    {
        Color wall = Wall(p);
        const int n = 12;
        float r = 14.6f;
        p.Turned(0f, 0f, 0f, 16, iron, 0f, r * 0.74f, 1.6f, r * 0.7f, 1.6f, 0.1f);
        p.Ring(0f, 1.6f, 0f, r * 0.6f, 0.4f, 0.12f, 16, fire);
        p.Solid(0f, 0f, 0f, r * 1.05f, 1.6f, r * 1.05f);
        for (int i = 1; i < n; i++)
        {
            float deg = i * 360f / n;
            var o = p.On(0f, 0f, 0f, deg);
            float len = 2f * Mathf.PI * r / n + 0.9f, h = i == 1 || i == n - 1 ? 12f : 8f;
            o.Push(0f, 0f, -r, len, h, 3.8f, 0f, 0.7f, i % 2 == 0 ? wall : Tone(wall, 0.9f), 0.9f);
            o.Box(0f, h, -r + 0.7f, len * 0.94f, 0.9f, 4f, Tone(wall, 0.7f));
            o.Push(-len * 0.5f, 0f, -r - 1.6f, 1.7f, h * 0.9f, 2.6f, 0f, 1.6f, Tone(wall, 0.78f), 0.6f);
            if (i % 2 == 0) Slot(o, 0f, 4f, -r - 1.5f, 0.5f, 2f);
            o.Solid(0f, 0f, -r, len, h + 0.8f, 3.4f);
        }
        if (p.Odds(0.8)) p.Freighter(1.6f, 0.82f, rust, iron, slit, p.R(-30f, 30f));
    }

    // ── Downtown ─────────────────────────────────────────────────────────────

    void Ziggurat(Pen p)
    {
        Color wall = Wall(p);
        int tiers = 4 + p.rng.Next(2);
        float w = 28f, y = 0f, tp = 0.86f;
        float stairTop = 0f;
        for (int i = 0; i < tiers; i++)
        {
            float h = 11.5f - i * 0.7f;
            Color c = i % 2 == 0 ? wall : Tone(wall, 0.84f);
            if (i < 3) Ribs(p, y, w, h, w, tp, 4, 1.8f, 2.6f, Tone(wall, 0.72f));
            float t = Batter(p, 0f, y, 0f, w, h, w, c, tp);
            p.Panes(0f, y + h * 0.2f, 0f, w * 0.95f, h * 0.6f, w * 0.95f, 1, 11, slit, dark, 0.55f);
            for (int s = 1; s < 4; s++) Slot(p, Mathf.Sin(s * 90f * Mathf.Deg2Rad) * -w * 0.47f, y + h * 0.18f, -Mathf.Cos(s * 90f * Mathf.Deg2Rad) * w * 0.47f, 2.4f, h * 0.5f, s * 90f);
            if (i < tiers - 1)
                for (int c4 = 0; c4 < 4; c4++) // horns on the corners
                    p.Push((c4 % 2 * 2 - 1) * w * tp * 0.45f, t - 0.2f, (c4 / 2 * 2 - 1) * w * tp * 0.45f, 2.6f, 5f, 2.6f, (c4 % 2 * 2 - 1) * 0.7f, (c4 / 2 * 2 - 1) * 0.7f, iron, 0.35f);
            y = t - 0.2f;
            if (i == 1) stairTop = y;
            w *= tp * 0.84f;
        }
        // One stair, straight up the front, and the fire at the top of it.
        float lean = Mathf.Atan2(9f, stairTop) * Mathf.Rad2Deg, run = Mathf.Sqrt(stairTop * stairTop + 81f);
        p.Slab(0f, stairTop * 0.5f, -13.6f, lean, 0f, 0f, 5.6f, run, 1.6f, pale);
        for (int s = -1; s <= 1; s += 2) p.Slab(s * 3.3f, stairTop * 0.5f, -13.9f, lean, 0f, 0f, 1f, run, 2.4f, iron);
        p.Box(0f, stairTop, -w * 1.1f, 6f, 5f, 3f, iron, 0.8f);
        Slot(p, 0f, stairTop + 0.6f, -w * 1.1f - 1.5f, 2.6f, 3f);
        for (int i = 0; i < 4; i++) p.Box((i % 2 * 2 - 1) * w * 0.36f, y, (i / 2 * 2 - 1) * w * 0.36f, 1.6f, 7f, 1.6f, iron, 0.8f);
        p.Turned(0f, y, 0f, 10, iron, 0f, 1.4f, 2f, 1.2f, 3.4f, w * 0.3f, 4f, w * 0.3f);
        p.Smooth(0f, y + 3.4f, 0f, 8, fire, 0f, w * 0.27f, 2.4f, w * 0.2f, 4.4f, w * 0.06f, 5.6f, 0.05f);
        p.Beam(0f, y + 7f, 0f, w * 1.05f, 1.6f, w * 1.05f, Tone(wall, 0.8f), 1.12f);
        p.Box(0f, y + 8.6f, 0f, w * 1.17f, 1.6f, w * 1.17f, iron, 0.8f);
        p.Solid(0f, y, 0f, w * 0.9f, 10f, w * 0.9f);
    }

    // Slab-sided, deep-ribbed, with a head that overhangs its own shoulders.
    void Keep(Pen p)
    {
        Color wall = Wall(p);
        float w = 18f, d = 14f, h = p.R(38f, 50f), tp = 0.7f, m = p.Odds(0.5) ? 1f : -1f;
        p.Box(0f, 0f, 0f, w, h, d, wall, tp);
        Ribs(p, 0f, w, h, d, tp, 4, 2.2f, 3.6f, Tone(wall, 0.8f));
        for (int s = -1; s <= 1; s += 2)
            for (int j = 0; j < 2; j++)
                p.Push(s * w * 0.5f, 0f, (j - 0.5f) * d * 0.5f, 3.4f, h * 0.7f, 2f, -s * (w * 0.5f * (1f - tp) * 0.7f + 0.8f), 0f, Tone(wall, 0.8f), 0.6f);
        // A seam of fire up the front, between the ribs.
        for (int i = 0; i < 5; i++)
        {
            float t = 0.1f + i * 0.165f;
            p.Box(0f, h * t, -d * 0.5f * Mathf.Lerp(1f, tp, t) + 0.25f, 1.5f, h * 0.125f, 1.4f, i % 2 == 0 ? fire : slit, 0.9f);
        }
        for (int i = 0; i < 5; i++) p.Panes(0f, h * (0.08f + i * 0.17f), 0f, w * Mathf.Lerp(1f, tp, 0.17f * i + 0.17f), h * 0.12f, d * Mathf.Lerp(1f, tp, 0.17f * i + 0.17f), 1, 8, slit, dark, 0.45f);
        // Lower half-tower on one shoulder.
        float t2 = Batter(p, m * w * 0.56f, 0f, d * 0.16f, 8f, h * 0.56f, 11f, Tone(wall, 0.92f), 0.76f);
        p.Turned(m * w * 0.54f, t2 - 0.3f, d * 0.16f, 10, rust, 0f, 2.6f, 3f, 2.6f, 4.4f, 1.2f, 4.4f, 0.05f);
        // The head.
        float hw = w * tp, hd = d * tp;
        p.Box(0f, h, 0f, hw, 3.4f, hd, iron, 1.42f);
        p.Box(0f, h + 3.4f, 0f, hw * 1.44f, 7.4f, hd * 1.46f, wall, 0.94f);
        p.Panes(0f, h + 4f, 0f, hw * 1.42f, 5.6f, hd * 1.44f, 1, 9, slit, dark, 0.9f);
        for (int i = -1; i <= 1; i++) // blast plates hung over the windows
            for (int s = -1; s <= 1; s += 2) p.Push(i * hw * 0.46f, h + 7.6f, s * hd * 0.8f, hw * 0.4f, 3.6f, 0.7f, 0f, -s * 1.3f, iron);
        p.Box(0f, h + 10.6f, 0f, hw * 0.8f, 3.4f, hd * 0.8f, iron, 0.7f);
        for (int s = -1; s <= 1; s += 2) Chimney(p, s * hw * 0.32f, h + 12.6f, 0f, 1.1f, 8.5f, rust);
        p.Door(-d * 0.5f - 1.6f, iron, dark, fire, 2.6f);
        p.Solid(0f, 0f, 0f, w, h * 0.5f, d);
        p.Solid(0f, h * 0.5f, 0f, w * 0.84f, h * 0.5f + 3f, d * 0.84f);
        p.Solid(0f, h + 2f, 0f, hw * 1.4f, 10f, hd * 1.42f);
    }

    // Two pylons and the weight across them. It leads nowhere now; the city moved.
    void ColossalGate(Pen p)
    {
        Color wall = Wall(p);
        float h = p.R(36f, 44f), tp = 0.72f;
        for (int s = -1; s <= 1; s += 2)
        {
            p.Box(s * 10f, 0f, 0f, 11f, h, 15f, wall, tp);
            p.Push(s * 15f, 0f, 0f, 4f, h * 0.55f, 7f, -s * 2.4f, 0f, Tone(wall, 0.8f), 0.5f);
            for (int e = -1; e <= 1; e += 2)
                for (int j = 0; j < 2; j++)
                    p.Push(s * 10f + (j * 2 - 1) * 3f, 0f, e * 7.7f, 1.8f, h * 0.9f, 2.4f, -(j * 2 - 1) * 0.8f, -e * 2.3f, Tone(wall, 0.8f), 0.6f);
            for (int j = 0; j < 4; j++)
            {
                float t = 0.12f + j * 0.2f;
                p.Panes(s * 10f, h * t, 0f, 11f * Mathf.Lerp(1f, tp, t + 0.1f), h * 0.12f, 15f * Mathf.Lerp(1f, tp, t + 0.1f), 1, 5, slit, dark, 0.6f);
            }
            float bh = h * 0.985f;
            p.Box(s * 10f, bh, 0f, 11f * tp + 1.8f, 2.4f, 15f * tp + 1.8f, iron, 1.08f);
            p.Box(s * 10f, bh + 2.4f, 0f, 7f, 4f, 9f, wall, 0.85f);
            Chimney(p, s * 10f, bh + 5f, 0f, 1.7f, 9f, rust);
            p.Solid(s * 10f, 0f, 0f, 10f, h * 0.55f, 14f);
            p.Solid(s * 10f, h * 0.55f, 0f, 9f, h * 0.45f + 6f, 12f);
        }
        // The lintel, its fire, and the portcullis they never lower.
        p.Box(0f, h * 0.62f, 0f, 14f, h * 0.24f, 9f, Tone(wall, 0.9f));
        p.Beam(0f, h * 0.62f - 1.2f, 0f, 14f, 1.2f, 10f, iron);
        p.Box(0f, h * 0.86f, 0f, 15f, 1.8f, 10.6f, iron, 1.05f);
        for (int s = -1; s <= 1; s += 2) p.Box(0f, h * 0.68f, s * 4.4f, 6f, h * 0.1f, 0.8f, fire, 0.8f);
        for (int i = 0; i < 5; i++) p.Box((i - 2f) * 1.9f, h * 0.38f, 0f, 0.5f, h * 0.23f, 0.5f, iron);
        for (int i = 0; i < 3; i++) p.Box(0f, h * (0.41f + i * 0.07f), 0f, 9.4f, 0.4f, 0.4f, iron);
        p.Solid(0f, h * 0.6f, 0f, 14f, h * 0.3f, 10f);
        p.Solid(0f, h * 0.38f, 0f, 9.4f, h * 0.23f, 0.8f);
    }

    // The Ninth Foundry itself. Nine stacks, one furnace, and a mouth you could
    // fly a frigate into, facing the avenue.
    void Foundry(Pen p)
    {
        Color wall = walls[1];
        float y = 0f;
        for (int i = 0; i < 2; i++)
        {
            float w = 35f - i * 8.5f, h = 10f;
            Ribs(p, y, w, h, w, 0.88f, 6 - i, 2.2f, 3f, Tone(wall, 0.75f));
            float t = Batter(p, 0f, y, 0f, w, h, w, i == 0 ? wall : walls[0], 0.88f);
            p.Panes(0f, y + 1.5f, 0f, w * 0.95f, 6.5f, w * 0.95f, 1, 14, slit, dark, 0.6f);
            for (int s = 1; s < 4; s++)
                for (int j = -1; j <= 1; j++)
                {
                    var o = p.On(0f, y, 0f, s * 90f);
                    Slot(o, j * w * 0.29f, 1.6f, -w * 0.475f, 2.6f, 4.6f);
                }
            y = t - 0.3f;
        }
        // Drum and stacks: eight round, the ninth in the middle over all of them.
        p.Turned(0f, y, 0f, 16, iron, 0f, 10f, 3f, 9.4f, 12f, 8.4f, 13.4f, 9.6f, 15f, 9.6f, 15f, 4f);
        p.PaneRing(0f, y + 5f, 0f, 9.4f, 16, 1.5f, 4f, fire, dark, 1f);
        p.PaneRing(0f, y + 14.2f, 0f, 9.62f, 24, 0.8f, 0.9f, slit, dark, 1f);
        for (int i = 0; i < 8; i++)
        {
            float a = (i + 0.5f) * 0.7854f;
            Chimney(p, Mathf.Cos(a) * 11.4f, y - 0.3f, Mathf.Sin(a) * 11.4f, 1.5f, 19f + (i % 2) * 3f, i % 2 == 0 ? rust : walls[3]);
        }
        Chimney(p, 0f, y + 14f, 0f, 3.6f, 20f, rust);
        // The mouth.
        p.Box(0f, 0f, -17.6f, 17f, 16.6f, 6f, iron, 0.84f);
        p.Box(0f, 1.6f, -20.5f, 8.4f, 6.6f, 1f, fire);
        p.Disc(0f, 8f, -20.95f, 0f, 4.2f, fire, 16);
        p.Arch(0f, 8f, -20.6f, 0f, 5.2f, 1.8f, 2.2f, 9, pale);
        for (int s = -1; s <= 1; s += 2)
        {
            p.Box(s * 5.2f, 1f, -20.6f, 1.9f, 7.4f, 2.2f, pale);
            p.Push(s * 9f, 0f, -20.4f, 4.4f, 20f, 5f, -s * 0.9f, 1.6f, walls[0], 0.7f);
            p.Turned(s * 8f, 19.6f, -18.8f, 8, iron, 0f, 0.8f, 1.6f, 2f, 2.2f, 2f);
            p.Smooth(s * 8f, 21.4f, -18.8f, 7, fire, 0f, 1.7f, 1.5f, 1f, 3f, 0.05f);
            p.Solid(s * 9f, 0f, -20f, 4.4f, 20f, 5f);
        }
        p.Slab(0f, 0.7f, -22.8f, -16f, 0f, 0f, 9f, 0.5f, 5f, rust);
        for (int i = 0; i < 4; i++) p.Box(0f, 1.8f + i * 2.4f, -21.2f, 8f, 0.35f, 0.35f, iron);
        p.Solid(0f, 0f, -17.6f, 15f, 16.6f, 6f);
        p.Solid(0f, y, 0f, 15f, 15f, 15f);
    }

    // ── The street ───────────────────────────────────────────────────────────

    public override void Lamp(Pen p) // a brazier on an iron post
    {
        p.Box(0f, 0f, 0f, 1.2f, 0.8f, 1.2f, walls[1], 0.8f);
        p.Box(0f, 0.8f, 0f, 0.42f, 4.4f, 0.42f, iron, 0.7f);
        p.Turned(0f, 5f, 0f, 8, iron, 0f, 0.25f, 0.6f, 0.85f, 1f, 0.85f);
        p.Smooth(0f, 5.8f, 0f, 7, fire, 0f, 0.75f, 0.5f, 0.55f, 1.3f, 0.05f);
        for (int i = 0; i < 2; i++) p.Box(0f, 5.3f, 0f, 0.1f, 1.4f, 1.9f, iron, 0.8f, i * 90f);
    }

    public override void Stall(Pen p, Color c) // a smith's tent: sheet pegged off the wall of an ammunition crate
    {
        p.Box(0f, 0f, 0.4f, 3.2f, 1.1f, 1.1f, iron, 0.92f);
        p.Slab(0f, 2.6f, -0.9f, -24f, 0f, 0f, 3.8f, 0.12f, 2.6f, c);
        p.Slab(0f, 2.6f, 1.2f, 24f, 0f, 0f, 3.8f, 0.12f, 2f, cloth);
        for (int i = -1; i <= 1; i += 2) { p.Box(i * 1.8f, 0f, 0.2f, 0.16f, 3.1f, 0.16f, rust); p.Box(i * 1.1f, 1.1f, 0.4f, 0.5f, 0.6f, 0.4f, i < 0 ? pale : teal, 0.7f); }
        p.Box(0f, 1.1f, 0.4f, 0.5f, 0.35f, 0.5f, fire, 0.7f);
        p.Solid(0f, 0f, 0f, 3.4f, 2.5f, 1.8f);
    }

    public override void Planter(Pen p) // nothing grows: a cistern with a tap
    {
        p.Turned(0f, 0f, 0f, 8, walls[3], 0f, 1.4f, 1.5f, 1.1f, 1.8f, 1.3f, 1.8f, 0.9f);
        p.Smooth(0f, 1.6f, 0f, 8, teal, 0f, 0.95f, 0.05f, 0.05f);
        p.Box(0f, 0.9f, -1.3f, 0.25f, 0.25f, 0.7f, iron);
        p.Box(0f, 0f, 1.1f, 0.9f, 3.4f, 0.5f, iron, 0.7f);
        p.Solid(0f, 0f, 0f, 2.3f, 1.8f, 2.3f);
    }

    public override void Bench(Pen p)
    {
        p.Box(0f, 0f, 0f, 2.8f, 0.55f, 0.9f, walls[1], 0.92f);
        p.Push(0f, 0.55f, 0.4f, 2.8f, 0.8f, 0.4f, 0f, 0.2f, walls[1], 0.94f);
    }

    public override void Edge(Pen p, float len, int i) // the wall: battered, buttressed, towered at the gates
    {
        Color wall = walls[1];
        bool gate = i % 10 == 4 || i % 10 == 5;
        p.Box(0f, 0f, 0f, len, 12f, 7f, i % 2 == 0 ? wall : Tone(wall, 0.92f), 0.8f);
        p.Box(0f, 0f, 0f, len, 11.8f, 4.6f, wall);
        p.Box(0f, 11.8f, 0f, len, 1f, 6.4f, Tone(wall, 0.72f));
        for (int j = -1; j <= 1; j++) p.Box(j * len * 0.33f, 12.8f, 2.7f, len * 0.17f, 1.6f, 0.9f, wall, 0.9f);
        p.Push(0f, 0f, 4.2f, 3f, 11f, 3.4f, 0f, -2.2f, Tone(wall, 0.8f), 0.6f);
        p.Solid(0f, 0f, 0f, len, 12.6f, 5.4f);
        if (i % 3 == 0)
        {
            p.Box(0f, 0f, 0f, 9f, 16f, 10f, walls[3], 0.8f);
            p.Box(0f, 16f, 0f, 7.4f, 1.4f, 8.2f, iron, 1.12f);
            p.Box(0f, 17.4f, 0f, 7f, 2.6f, 7.6f, walls[3], 0.9f);
            Slot(p, 0f, 9f, -4.5f, 0.8f, 3.4f);
            Slot(p, 0f, 9f, 4.5f, 0.8f, 3.4f, 180f);
            p.Solid(0f, 0f, 0f, 8f, 19f, 9f);
        }
        else if (gate) p.Panes(0f, 6f, 0f, len, 5f, 6f, 1, 7, slit, dark, 0.8f);
    }

    public override void Paving(Pen p, float half, float len, bool village) // ore rails let into the slabs
    {
        if (village) return;
        for (int i = -1; i <= 1; i += 2)
        {
            p.Box(i * half * 0.3f, 0f, 0f, 0.3f, 0.13f, len, iron);
            p.Box(i * half * 0.52f, 0f, 0f, 0.3f, 0.13f, len, iron);
            p.Box(i * (half - 0.1f), 0f, 0f, 1f, 0.9f, 1f, walls[3], 0.7f);
        }
    }

    public override void BankShell(Pen p, Color stoneDark, Color gold)
    {
        p.Box(0f, 1f, 2f, 25f, 12.6f, 16f, walls[1], 0.86f);
        p.Box(0f, 13.4f, 2f, 22.6f, 1.6f, 14.8f, iron, 1.04f);
        p.Box(0f, 15f, 2.6f, 17f, 5f, 10f, walls[1], 0.86f);
        for (int i = -2; i <= 2; i++)
            if (i != 0) { p.Push(i * 5.2f, 0.6f, -7f, 2.4f, 12.6f, 3.4f, -i * 0.3f, 1.6f, walls[0], 0.62f); p.Box(i * 5.2f + (i < 0 ? 2.4f : -2.4f), 2.6f, -5.7f, 0.5f, 6f, 0.5f, fire); }
        p.Box(0f, 1f, -4.6f, 9f, 9.4f, 1.6f, stoneDark, 0.8f);
        p.Box(0f, 15f, -5f, 17f, 5.6f, 1f, iron, 0.94f);
        for (int i = -1; i <= 1; i += 2) p.Push(i * 9.4f, 14.8f, 2f, 3f, 6f, 3f, i * 0.8f, 0f, iron, 0.4f);
    }

    public override float BankSignY => 15.8f;
    public override float BankSignZ => -5.7f;

    public override void GarageShell(Pen p, Color wall)
    {
        for (int i = -1; i <= 1; i += 2)
        {
            p.Push(i * 9f, 0f, 0f, 2.6f, 7.4f, 15.4f, -i * 0.5f, 0f, walls[1], 0.9f);
            for (int j = -1; j <= 1; j++) p.Push(i * 10.4f, 0f, j * 5f, 2.4f, 6.6f, 1.8f, -i * 1.4f, 0f, walls[3], 0.6f);
        }
        p.Box(0f, 0f, 7f, 18f, 7f, 1.4f, walls[1]);
        p.Box(0f, 7f, 0f, 20f, 2.2f, 16f, iron, 0.94f);
        p.Box(0f, 9.2f, 1f, 15f, 3f, 11f, walls[1], 0.8f);
        Chimney(p, 6f, 9f, 4f, 1.1f, 9f, rust);
        Slot(p, 0f, 1f, 6.1f, 3.4f, 3f);
    }

    public override void SignPost(Pen p, bool tall)
    {
        p.Box(0f, 0f, 0f, 1.4f, 1f, 1.2f, walls[3], 0.8f);
        for (int i = -1; i <= 1; i += 2) p.Push(i * (tall ? 0.75f : 1.95f), 0f, 0f, 0.4f, tall ? 6.8f : 5.4f, 0.7f, -i * 0.1f, 0f, iron, 0.7f);
    }

    // An ore sledge: armoured prow, open bed, one big stack.
    public override void Craft(Pen p)
    {
        p.Box(0f, 0.2f, -0.6f, 3f, 1.3f, 5f, walls[3], 0.86f);
        p.Slab(0f, 0.9f, 2.4f, 38f, 0f, 0f, 3f, 0.4f, 2.2f, iron);
        p.Box(0f, 1.4f, 0.7f, 1.8f, 0.9f, 1.4f, iron, 0.8f);
        p.Box(0f, 1.7f, 1.3f, 1.4f, 0.3f, 0.5f, slit);
        p.Box(0f, 1.3f, -1.8f, 2.2f, 0.5f, 2.2f, rust, 0.6f);
        for (int i = -1; i <= 1; i += 2) { p.Box(i * 1.7f, 0f, -0.9f, 0.8f, 0.8f, 5f, iron, 0.9f); p.Box(i * 1.7f, 0.2f, -3.5f, 0.6f, 0.5f, 0.3f, fire); }
        p.Turned(0f, 1.4f, -0.4f, 7, rust, 0f, 0.4f, 1.6f, 0.3f, 1.6f, 0.05f);
    }
}
