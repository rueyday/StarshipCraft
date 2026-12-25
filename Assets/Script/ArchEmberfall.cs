using UnityEngine;

// Emberfall before it was silenced: a world of smith-priests who took the
// columns the lava left them and hung bells between. Black basalt, six sides
// to everything, cold hearths. Four years dead: nothing here is lit or moves.
public partial class ArchEmberfall : Architecture
{
    static readonly Color basalt = RGB(0.2f, 0.185f, 0.2f), glassy = RGB(0.075f, 0.07f, 0.095f), ash = RGB(0.44f, 0.4f, 0.37f),
                          bronze = RGB(0.42f, 0.25f, 0.13f), green = RGB(0.24f, 0.34f, 0.29f), scorch = RGB(0.13f, 0.1f, 0.095f), clinker = RGB(0.34f, 0.17f, 0.12f);

    public ArchEmberfall()
    {
        walls = new[] { basalt, RGB(0.27f, 0.235f, 0.235f), RGB(0.16f, 0.15f, 0.17f), RGB(0.3f, 0.21f, 0.18f) };
        trim = scorch; plaza = RGB(0.16f, 0.13f, 0.12f); lit = accent = dark = RGB(0.045f, 0.04f, 0.045f);
        paving = RGB(0.12f, 0.105f, 0.11f); kerb = RGB(0.21f, 0.18f, 0.175f);
        ruined = true;
        cloths = new[] { clinker }; neon = new[] { dark };
        names = new[] { "SILENT CHOIR", "ASHFALL", "LAST NOTE", "HUSH", "THE EMPTY PEWS", "CHAR", "UNSUNG", "MUTE", "CINDER CHAPEL", "THE STOPPED BELL", "SOOTFALL", "DEAD AIR", "EMBERWAKE", "THE COLD ORGAN", "GREY HYMN", "NO ENCORE" };

        Form house = F("Column house", Grade.Solid, ColumnHouse), forge = F("Forge", Grade.Solid, Forge), frame = F("Bell frame", Grade.Solid, BellFrame),
             crucible = F("Crucible", Grade.Solid, Crucible), arches = F("Arches", Grade.Heavy, Arches), causeway = F("Causeway", Grade.Heavy, Causeway),
             shards = F("Shards", Grade.Solid, Shards), bundle = F("Column tower", Grade.Giant, ColumnTower), span = F("Chain gate", Grade.Giant, ChainGate),
             stack = F("Chapel stack", Grade.Giant, ChapelStack);
        crown = new[] { F("Cold organ", Grade.Giant, ColdOrgan), F("Split spire", Grade.Giant, SplitSpire) };
        hall = F("The stopped bell", Grade.Giant, StoppedBell);
        edge = new[] { house, house, house, forge, forge, frame, crucible, arches, causeway, shards };
        core = new[] { bundle, bundle, stack, span, causeway, arches };
        village = new[] { house, house, house, forge, frame, shards, crucible };
    }

    // One column. The joints show, and what falls off it leaves a flat top.
    static void Column(Pen p, float x, float y, float z, float r, float h, Color c, float turn = 0f, bool solid = false)
    {
        bool jointed = h > 14f && p.Odds(0.3);
        float j = jointed ? h * p.R(0.45f, 0.7f) : h;
        p.Ngon(x, y, z, r, r * 0.975f, j, 6, c, turn);
        if (jointed) p.Ngon(x, y + j, z, r * 0.94f, r * 0.92f, h - j, 6, Tone(c, 1.15f), turn);
        if (p.Odds(0.22)) Ash(p, x, y + h, z, r);
        if (solid) p.Solid(x, y, z, r * 1.7f, h, r * 1.7f);
    }

    static void Ash(Pen p, float x, float y, float z, float r) => p.Smooth(x, y, z, 7, ash, 0f, r * 0.84f, r * 0.12f, r * 0.62f, r * 0.17f, 0.05f);

    // Lying where it came down.
    static void Fallen(Pen p, float x, float z, float r, float len, float turn, Color c)
    {
        for (int i = 0; i < 3; i++)
        {
            float t = (i - 1) * len * 0.36f, a = turn * Mathf.Deg2Rad;
            p.Slab(x + Mathf.Sin(a) * t, r * 0.72f, z + Mathf.Cos(a) * t, 90f + p.R(-5f, 5f), turn + p.R(-7f, 7f), 0f, r * 1.7f, len * 0.33f, r * 1.5f, c, 0.97f);
        }
        p.Solid(x, 0f, z, r * 1.7f, r * 1.4f, len, turn);
    }

    static void Chain(Pen p, float x0, float y0, float z0, float x1, float y1, float z1, float size)
    {
        Vector3 a = new Vector3(x0, y0, z0), d = new Vector3(x1, y1, z1) - a;
        int n = Mathf.Clamp((int)(d.magnitude / (size * 2.6f)), 2, 12);
        for (int i = 0; i < n; i++)
        {
            Vector3 u = a + d * (i / (float)n), v = a + d * ((i + 0.82f) / n);
            float o = i % 2 == 0 ? size * 0.4f : 0f;
            p.Tube(u.x - o, u.y, u.z, v.x - o, v.y, v.z, size * 0.3f, size * 0.3f, scorch, 4);
            if (o > 0f) p.Tube(u.x + o, u.y, u.z, v.x + o, v.y, v.z, size * 0.3f, size * 0.3f, scorch, 4);
        }
    }

    // Mouth down at y, or on its side in the ash.
    static void Bell(Pen p, float x, float y, float z, float r, Color c, bool down = false)
    {
        var tilt = down ? Quaternion.Euler(64f, p.R(0f, 360f), 0f) : Quaternion.identity;
        if (down) y = r * 0.86f;
        p.Lathe(tilt, x, y, z, 14, c, false, new[] { 0f, r * 0.9f, 0f, r, r * 0.14f, r * 0.95f, r * 0.5f, r * 0.7f, r * 1.1f, r * 0.55f, r * 1.42f, r * 0.42f, r * 1.56f, 0.05f });
        p.Lathe(tilt, x, y, z, 14, scorch, false, new[] { 0.02f, r * 0.92f, r * 0.05f, 0.05f });
        p.Ring(tilt, x, y + (down ? 0f : r * 0.3f), z, r * (down ? 1.04f : 0.9f), r * 0.12f, r * 0.08f, 14, green);
    }

    static void Drift(Pen p, float x, float z, float r) => p.Smooth(x, 0f, z, 9, ash, 0f, r, r * 0.08f, r * 0.8f, r * 0.17f, r * 0.4f, r * 0.2f, 0.05f);

    public override void Rubble(Pen p, bool all)
    {
        int n = all ? 6 : 1, k = p.N(0, 1);
        for (int i = 0; i < n; i++)
        {
            float x = p.R(-12f, 12f), z = p.R(-12f, 12f);
            if ((i + k) % 2 == 0) p.Ngon(x, 0f, z, p.R(0.9f, 1.8f), p.R(0.8f, 1.6f), p.R(0.6f, all ? 5f : 2f), 6, walls[p.rng.Next(3)], p.R(0f, 60f));
            else p.k.Rock(p.P(x, 0f, z), p.R(1f, 2.4f), p.rng, walls[p.rng.Next(3)]);
        }
        if (!all) return;
        Fallen(p, 1f, 2f, 1.7f, 13f, p.R(0f, 180f), basalt);
        Drift(p, -3f, -4f, 7f);
    }

    // ── Houses ───────────────────────────────────────────────────────────────

    // Rooms were let into the foot of a stand of columns.
    void ColumnHouse(Pen p)
    {
        Color c = Wall(p);
        float r = p.R(2.5f, 3f), dx = r * 1.74f, dz = r * 1.5f, top = 0f;
        for (int row = 0; row < 3; row++)
            for (int i = 0; i < 3; i++)
            {
                if (row == 0 && i == 1) continue; // the door is where one was left out
                float x = (i - 1 + (row % 2) * 0.5f) * dx, z = (row - 1) * dz, h = p.R(4.5f, 8.5f) + row * p.R(0.5f, 3f);
                Column(p, x, 0f, z, r, h, i % 2 == 0 ? c : Tone(c, 0.82f), 30f);
                if (row == 0) p.Solid(x, 0f, z, r * 1.7f, h, r * 1.6f);
                top += row == 0 ? 0f : h / 6f;
            }
        p.Solid(dx * 0.25f, 0f, dz * 0.5f, dx * 3f, top, dz * 2f);
        p.Box(0f, 0f, -dz * 0.45f, 2.2f, 3.2f, 0.4f, dark);
        p.Slab(0f, 4.4f, -dz * 1.1f, p.R(4f, 16f), 0f, p.R(-9f, 9f), r * 3f, 0.8f, r * 2f, glassy);
        p.Box(dx * 0.4f, 5f, dz * 0.4f, 1.6f, p.R(7f, 11f), 1.6f, clinker, 0.75f);
        if (p.Odds(0.5)) Bell(p, -dx * 0.9f, 0f, -dz * 1.9f, 1.2f, bronze, true);
        else Fallen(p, dx * 1.5f, -dz * 0.7f, 1f, 7f, p.R(-30f, 60f), Tone(c, 0.9f));
        Drift(p, dx * 0.5f, dz * 1.2f, 5f);
    }

    // Hood, hearth, anvil, trough. The fire was the altar.
    void Forge(Pen p)
    {
        Color c = Wall(p);
        p.Ngon(0f, 0f, 0f, 11f, 10.6f, 1f, 6, scorch);
        p.Ngon(0f, 1f, 3f, 4.8f, 4.4f, 3.2f, 6, c);
        p.Ngon(0f, 4.2f, 3f, 4f, 3.8f, 0.3f, 6, ash);
        float h = p.R(13f, 21f);
        bool snapped = p.Odds(0.55);
        for (int i = 0; i < 6; i += 1) { float a = i * 1.047f; if (i == 4 || i == 5) continue; p.Tube(Mathf.Cos(a) * 4.6f, 1f, 3f + Mathf.Sin(a) * 4.6f, Mathf.Cos(a) * 4.2f, 9f, 3f + Mathf.Sin(a) * 4.2f, 0.8f, 0.7f, basalt, 5); }
        p.Ngon(0f, 8.6f, 3f, 5.6f, 2.2f, 5f, 6, c);
        p.Ngon(0f, 13.6f, 3f, 2.2f, 1.8f, snapped ? h * 0.2f : h * 0.8f, 6, Tone(c, 1.2f));
        for (int i = 0; i < 2; i++) p.Ngon(0f, 10f + i * 2f, 3f, 4.9f - i * 1.4f, 4.6f - i * 1.4f, 0.4f, 6, bronze);
        if (snapped) Fallen(p, 7.4f, -2f, 1.5f, h * 0.62f, 20f, Tone(c, 1.2f));
        // The anvil, and the hammer somebody put down.
        p.Ngon(-3.6f, 1f, -4.6f, 1.4f, 1.1f, 1.5f, 6, basalt);
        p.Box(-3.6f, 2.5f, -4.6f, 3.6f, 1f, 1.4f, glassy);
        p.Slab(-5.5f, 3f, -4.6f, 0f, 0f, 90f, 0.9f, 1.8f, 1.1f, glassy, 0.2f);
        p.Slab(-2.4f, 3.7f, -4.6f, 0f, 24f, 90f, 0.24f, 3f, 0.24f, clinker);
        p.Box(3.6f, 1f, -4.6f, 4.4f, 1.3f, 1.8f, basalt);
        p.Box(3.6f, 2.32f, -4.6f, 3.8f, 0.05f, 1.2f, dark);
        p.Solid(0f, 0f, 3f, 8.6f, 13f, 8.6f);
        p.Solid(0f, 13f, 3f, 3.8f, snapped ? 3f : h * 0.75f, 3.8f);
        p.Solid(0f, 0f, 0f, 17f, 1f, 17f);
        p.Solid(0f, 1f, -4.6f, 11f, 2f, 2f);
    }

    void BellFrame(Pen p)
    {
        Color c = Wall(p);
        float h = p.R(15f, 22f), w = 6.6f;
        bool whole = p.Odds(0.55);
        for (int s = -1; s <= 1; s += 2)
        {
            Column(p, s * w, 0f, 0f, 1.9f, s > 0 || whole ? h : h * 0.55f, c, 0f, true);
            Column(p, s * (w + 2.7f), 0f, 1.4f, 1.5f, h * p.R(0.3f, 0.6f), Tone(c, 0.8f), 0f, true);
            Column(p, s * (w + 1f), 0f, -2.8f, 1.2f, h * p.R(0.15f, 0.35f), Tone(c, 1.1f), 0f, true);
        }
        if (whole)
        {
            p.Beam(0f, h, 0f, w * 2f + 6f, 1.9f, 2.6f, glassy);
            p.Box(0f, h + 1.9f, 0f, w * 2f + 7.4f, 0.8f, 3.4f, basalt, 0.94f);
            Chain(p, 0f, h - 5f, 0f, 0f, h, 0f, 0.7f);
            Bell(p, 0f, h - 9.4f, 0f, 3f, bronze);
            p.Solid(0f, h, 0f, w * 2f + 6f, 2.6f, 3f);
            p.Solid(0f, h - 9.4f, 0f, 5f, 5f, 5f);
        }
        else
        {
            p.Slab(-1f, h * 0.76f, 0f, 0f, 0f, 90f - Mathf.Atan2(h * 0.45f, w * 2f) * -57.3f, 2.4f, w * 2.4f, 2.4f, glassy);
            Bell(p, -0.6f, 0f, -3.2f, 3.1f, green, true);
            Chain(p, w - 1.9f, h - 1f, -0.4f, w - 2.2f, h * 0.4f, -0.8f, 0.6f);
            p.Solid(-0.6f, 0f, -3.2f, 5f, 4f, 5f);
        }
        Drift(p, 0f, 2f, 6f);
    }

    // A pouring ladle the size of a house, in its tripod or out of it.
    void Crucible(Pen p)
    {
        float h = p.R(13f, 18f), r = 5.2f;
        bool tipped = p.Odds(0.5);
        for (int i = 0; i < 3; i++)
        {
            float a = (i * 120f + 30f) * Mathf.Deg2Rad, x = Mathf.Cos(a) * 9f, z = Mathf.Sin(a) * 9f;
            p.Tube(x, 0f, z, x * 0.16f, h + 3f, z * 0.16f, 0.95f, 0.7f, basalt, 6);
            p.Ngon(x, 0f, z, 2f, 1.6f, 1.6f, 6, scorch);
            p.SolidLean(x, 0f, z, x * 0.2f, h + 3f, z * 0.2f, 1.7f, 1.7f, 4);
        }
        p.Ngon(0f, h + 1.4f, 0f, 2.6f, 2f, 1.6f, 6, bronze);
        var tilt = tipped ? Quaternion.Euler(0f, 0f, 118f) : Quaternion.Euler(p.R(-14f, 14f), 0f, p.R(-12f, 12f));
        float y = tipped ? 4.2f : h * 0.3f;
        p.Lathe(tilt, tipped ? 2f : 0f, y, 0f, 16, bronze, false, new[] { 0f, 0.3f, 0.3f, r * 0.55f, r * 0.3f, r * 0.86f, r * 0.8f, r, r * 1.2f, r * 0.96f, r * 1.24f, r * 1.1f, r * 1.4f, r * 1.1f, r * 1.4f, r * 0.9f, r * 0.8f, r * 0.85f, r * 0.6f, 0.05f });
        p.Lathe(tilt, tipped ? 2f : 0f, y, 0f, 16, scorch, true, new[] { r * 0.72f, r * 0.9f, r * 0.72f, r * 1.07f, r * 0.86f, r * 1.07f, r * 0.86f, r * 0.9f });
        if (tipped) { p.Smooth(-6f, 0f, 0f, 9, glassy, 0f, 5f, 0.5f, 3.4f, 0.8f, 0.05f); Chain(p, 0f, h + 1.4f, 0f, 0.6f, h * 0.62f, 0f, 0.7f); }
        else for (int s = -1; s <= 1; s += 2) Chain(p, s * r * 0.9f, h * 0.3f + r * 1.2f, 0f, s * 0.6f, h + 1.4f, 0f, 0.7f);
        p.Solid(tipped ? 0f : 0f, tipped ? 0f : h * 0.3f, 0f, r * 1.9f, r * 1.5f, r * 1.8f);
    }

    // Three bays of a forge hall with the roof gone.
    void Arches(Pen p)
    {
        Color c = Wall(p);
        int n = 4;
        float r = 7f, y = p.R(6f, 9f);
        for (int i = 0; i < n; i++)
        {
            float z = (i - (n - 1) * 0.5f) * 6.6f;
            bool cracked = p.Odds(0.55);
            float left = cracked ? p.R(95f, 150f) : 180f, right = cracked ? p.R(50f, 80f) : 180f;
            if (cracked) { p.Arch(0f, y, z, 0f, r, 1.9f, 2.2f, 4, c, 0f, right); p.Arch(0f, y, z, 0f, r, 1.9f, 2.2f, 2, c, left + (180f - left) * 0.4f, 180f); }
            else { p.Arch(0f, y, z, 0f, r, 1.9f, 2.2f, 7, c); p.Slab(0f, y + r + 0.3f, z, 0f, 0f, 0f, 1.8f, 2.8f, 2.7f, glassy, 1.25f); p.Solid(0f, y + r * 0.72f, z, r * 1.4f, r * 0.45f, 2.2f); }
            for (int s = -1; s <= 1; s += 2)
            {
                Column(p, s * r, 0f, z, 1.7f, y + 0.4f, s > 0 ? c : Tone(c, 0.85f), 0f, true);
                if (i % 2 == 0) Column(p, s * (r + 2.9f), 0f, z, 1.5f, y * p.R(0.5f, 1.5f), Tone(c, 0.75f), 0f, true);
            }
        }
        for (int i = 0; i < 4; i++) p.Slab(p.R(-5f, 5f), 0.7f, p.R(-10f, 10f), p.R(-20f, 20f), p.R(0f, 180f), p.R(-20f, 20f), 1.9f, 1.4f, 2.4f, c);
        p.Ngon(0f, 0f, 9f, 2.6f, 2.2f, 2.4f, 6, glassy);
        Drift(p, 1f, -2f, 7f);
    }

    // The old quarter: streets cut into steps the lava made.
    void Causeway(Pen p)
    {
        Color c = Wall(p);
        float r = 3.3f, dx = r * 1.74f, dz = r * 1.5f, top = p.R(17f, 28f), lean = p.R(-0.4f, 0.4f);
        for (int row = 0; row < 4; row++)
            for (int i = 0; i < 5; i++)
            {
                if (row == 0 && (i == 0 || i == 4)) continue;
                float x = (i - 2 + (row % 2) * 0.5f - 0.25f) * dx, z = (row - 1.5f) * dz;
                float h = Mathf.Max(1.6f, top * (row + 1f) / 4f * (1f - 0.22f * Mathf.Abs(i - 2f + lean)) * p.R(0.8f, 1.12f));
                p.Ngon(x, 0f, z, r, r * 0.98f, h, 6, Tone(c, 0.78f + 0.12f * ((i * 2 + row) % 4)), 30f);
                if ((i + row) % 3 == 0) Ash(p, x, h, z, r);
                if (i == 2) p.Solid(0f, 0f, z, dx * (row == 0 ? 3f : 5f), h * 0.9f, r * 1.6f);
                if (row < 3 && i > 0 && i < 4 && (i + row) % 2 == 0) p.Box(x, h, z + r * 0.75f, 1.9f, 2.7f, 0.8f, dark); // doors at the back of each step
            }
        p.Box(dx, top * 0.8f, dz * 1.5f, 1.8f, 9f, 1.8f, clinker, 0.7f);
    }

    // Glass the mountain made, stood up round a stone. Nobody touches these.
    void Shards(Pen p)
    {
        int n = 6 + p.rng.Next(3);
        p.Ngon(0f, 0f, 0f, 9.5f, 9f, 0.8f, 6, basalt);
        p.Ngon(0f, 0.8f, 0f, 7f, 6.6f, 0.7f, 6, scorch);
        for (int i = 0; i < n; i++)
        {
            if (i == n - 1) continue;
            float a = (i * 360f / n - 90f + 180f / n) * Mathf.Deg2Rad, h = p.R(12f, 22f) * (0.7f + 0.3f * Mathf.Sin(i * 0.5f)), x = Mathf.Cos(a) * 7f, z = Mathf.Sin(a) * 7f, tilt = p.R(8f, 17f);
            p.Slab(x * 0.86f, h * 0.46f, z * 0.86f, -Mathf.Sin(a) * tilt, 0f, Mathf.Cos(a) * tilt, 2.6f, h, 2.6f, glassy, 0.12f);
            p.Slab(x * 0.92f, h * 0.27f, z * 0.92f, -Mathf.Sin(a) * tilt, 45f, Mathf.Cos(a) * tilt, 2.5f, h * 0.6f, 2.5f, Tone(glassy, 1.8f), 0.2f);
            p.Solid(x * 0.9f, 0f, z * 0.9f, 2.6f, h * 0.7f, 2.6f);
        }
        p.Ngon(0f, 1.5f, 0f, 1.9f, 1.6f, 1.8f, 6, basalt);
        p.Lathe(Quaternion.identity, 0f, 3.2f, 0f, 10, bronze, false, new[] { 0f, 0.4f, 0.4f, 1.2f, 1f, 1.7f, 1f, 1.5f, 0.6f, 0.05f });
        p.Solid(0f, 0f, 0f, 3f, 3.6f, 3f);
    }

    // ── Downtown ─────────────────────────────────────────────────────────────

    // The mountain's own organ. Broken off at every height.
    void ColumnTower(Pen p)
    {
        Color c = Wall(p);
        float peak = p.R(44f, 60f), r = 2.7f;
        for (int ring = 0; ring < 3; ring++)
        {
            int n = ring == 0 ? 1 : ring * 6;
            for (int i = 0; i < n; i++)
            {
                float a, d;
                if (ring == 2) { a = i * 30f; d = r * (i % 2 == 0 ? 3.46f : 3f); } else { a = i * 60f; d = ring * r * 1.74f; }
                float rad = (a + 30f) * Mathf.Deg2Rad, x = Mathf.Cos(rad) * d, z = Mathf.Sin(rad) * d;
                float side = 0.72f + 0.28f * Mathf.Sin(rad + peak), h = ring == 0 ? peak : ring == 1 ? peak * p.R(0.72f, 0.97f) : peak * p.R(0.3f, 0.86f) * side;
                if (ring == 2 && p.Odds(0.12)) h = p.R(3f, 8f);
                Column(p, x, 0f, z, r, h, Tone(c, 0.76f + 0.14f * (i % 4)), 0f);
                if (ring == 2 && i % 2 == 0) p.Solid(x * 0.92f, 0f, z * 0.92f, r * 2.6f, h * 0.9f, r * 2.6f);
            }
        }
        p.Solid(0f, 0f, 0f, r * 4.6f, peak * 0.86f, r * 4.6f);
        // Galleries bolted round it, most of the way.
        for (int i = 0; i < 2; i++)
        {
            float y = peak * (0.2f + 0.2f * i);
            for (int j = 0; j < 6; j++)
            {
                if (j == i * 2 + 1) continue;
                float a = j * 60f;
                var o = p.On(0f, y, 0f, a);
                o.Beam(0f, 0f, -r * 4.2f, r * 4.3f, 0.7f, 2.6f, bronze);
                o.Push(0f, -2.6f, -r * 3.7f, 0.8f, 2.6f, 0.8f, 0f, -1.5f, scorch);
            }
        }
        p.Box(0f, 0f, -r * 4.4f, 5f, 7f, 3f, glassy, 0.8f);
        p.Box(0f, 0f, -r * 4.4f - 1.5f, 2.4f, 4f, 0.4f, dark, 0.8f);
        p.Slab(r * 4.8f, 1.4f, -6f, 74f, 40f, 0f, r * 1.6f, 11f, r * 1.4f, c);
    }

    // Two stands of columns with a hammer slung between that took forty to swing.
    void ChainGate(Pen p)
    {
        Color c = Wall(p);
        float h = p.R(34f, 46f);
        bool snapped = p.Odds(0.5);
        for (int s = -1; s <= 1; s += 2)
        {
            float hh = s < 0 && snapped ? h * 0.62f : h;
            for (int i = 0; i < 7; i++)
            {
                float a = i * 1.047f, d = i == 6 ? 0f : 4f, k = i == 6 ? 1f : p.R(0.42f, 0.95f);
                Column(p, s * 10f + Mathf.Cos(a) * d, 0f, Mathf.Sin(a) * d, 2.3f, hh * k, Tone(c, 0.8f + 0.1f * (i % 4)), 30f);
            }
            p.Solid(s * 10f, 0f, 0f, 11f, hh * 0.6f, 11f);
            p.Solid(s * 10f, hh * 0.6f, 0f, 5f, hh * 0.4f, 5f);
        }
        if (!snapped)
        {
            p.Beam(0f, h, 0f, 27f, 2.8f, 4.4f, glassy);
            p.Box(0f, h + 2.8f, 0f, 29f, 1.2f, 5.4f, basalt, 0.92f);
            for (int s = -1; s <= 1; s += 2) p.Push(s * 13f, h + 4f, 0f, 2.6f, 7f, 3.6f, s * 2f, 0f, glassy, 0.25f);
            Chain(p, -2.4f, h * 0.52f, 0f, -2.4f, h, 0f, 1.1f);
            Chain(p, 2.4f, h * 0.52f, 0f, 2.4f, h, 0f, 1.1f);
            p.Box(0f, h * 0.52f - 5f, 0f, 9f, 5f, 5f, bronze, 1.08f);
            p.Beam(0f, h * 0.52f - 6f, 0f, 7.6f, 1f, 4.2f, scorch, 1.1f);
            p.Solid(0f, h, 0f, 28f, 4f, 5f);
            p.Solid(0f, h * 0.52f - 6f, 0f, 9f, 6f, 5f);
        }
        else
        {
            p.Slab(-1f, h * 0.5f + 1f, 0f, 0f, 0f, -90f + Mathf.Atan2(h * 0.5f, 17f) * 57.3f, 3f, 27f, 4.2f, glassy);
            p.Slab(3.4f, 2f, -5f, 10f, 24f, -12f, 9f, 5f, 5f, bronze);
            Chain(p, 9f, h * 0.9f, -4f, 7.6f, h * 0.36f, -5f, 1f);
            p.Solid(3.4f, 0f, -5f, 9f, 4.4f, 5f, 24f);
        }
    }

    // Chimney and steeple were the same word. Cracked from the lip down.
    void ChapelStack(Pen p)
    {
        Color c = Wall(p);
        float h = p.R(42f, 56f), r = 8.4f;
        bool split = p.Odds(0.55);
        float hh = split ? h * 0.6f : h;
        p.Ngon(0f, 0f, 0f, r * 1.4f, r * 1.3f, 2f, 6, scorch);
        int n = split ? 3 : 5;
        for (int i = 0; i < n; i++)
        {
            float t0 = i / (float)n, t1 = (i + 1f) / n, k = split ? 0.62f : 1f, r0 = r * (1f - 0.62f * t0 * k), r1 = r * (1f - 0.62f * t1 * k);
            p.Ngon(0f, 2f + (hh - 2f) * t0, 0f, r0, r1, (hh - 2f) / n, 6, i % 2 == 0 ? c : Tone(c, 0.82f));
            p.Ngon(0f, 2f + (hh - 2f) * t1 - 0.8f, 0f, r1 * 1.16f, r1 * 1.1f, 1.2f, 6, i % 2 == 0 ? bronze : glassy);
        }
        for (int i = 0; i < 6; i++) // buttress columns, and between them the dark
        {
            float a = i * 1.047f, x = Mathf.Cos(a), z = Mathf.Sin(a), bh = h * p.R(0.22f, 0.42f);
            Column(p, x * r * 1.22f, 0f, z * r * 1.22f, 1.7f, bh, Tone(c, 0.9f), 0f, true);
            var o = p.On(0f, 0f, 0f, i * 60f + 30f);
            o.Box(0f, 4f, -r * 0.83f, 2.6f, 8f, 1f, dark, 0.7f);
        }
        if (split)
        {
            // The top third, down across the lot; a rim of teeth where it was.
            for (int i = 0; i < 5; i++) { float a = i * 1.2f, q = r * 0.52f; p.Slab(Mathf.Cos(a) * q, hh + 1f, Mathf.Sin(a) * q, p.R(-12f, 12f), -a * 57.3f, p.R(-12f, 12f), 1.2f, p.R(4f, 9f), 3f, c, 0.3f); }
            p.Slab(r * 1.3f, 8f, -3f, 0f, 30f, -52f, 5f, h * 0.36f, 5f, c, 0.7f);
            p.Solid(r * 1.3f, 0f, -3f, 13f, 9f, 5f, 30f);
        }
        else
        {
            for (int i = 0; i < 6; i++) { float a = i * 1.047f; p.Slab(Mathf.Cos(a) * r * 0.42f, h + 2.4f, Mathf.Sin(a) * r * 0.42f, Mathf.Sin(a) * 12f, 0f, -Mathf.Cos(a) * 12f, 1.3f, i == 2 ? 2.4f : 6f, 1.3f, glassy, 0.3f); }
            p.Solid(0f, h * 0.55f, 0f, r * 1.05f, h * 0.5f, r * 1.05f);
        }
        p.Solid(0f, 0f, 0f, r * 1.6f, h * 0.55f, r * 1.6f);
    }

    // The bell that called the world to work, hung in a ring of columns. The
    // recording has it stopping between one stroke and the next.
    void StoppedBell(Pen p)
    {
        for (int i = 0; i < 3; i++) p.Ngon(0f, i * 0.9f, 0f, 19.5f - i * 1.8f, 19.2f - i * 1.8f, 0.9f, 6, i % 2 == 0 ? basalt : scorch);
        p.Solid(0f, 0f, 0f, 27f, 0.9f, 27f);
        float h = 32f;
        for (int i = 0; i < 6; i++)
        {
            float a = i * 60f, rad = a * Mathf.Deg2Rad, x = Mathf.Cos(rad), z = Mathf.Sin(rad), k = i == 4 ? 0.42f : i == 1 ? 0.8f : 1f;
            Column(p, x * 13f, 0f, z * 13f, 2.6f, h * k, basalt, 0f, true);
            for (int j = 0; j < 4; j++)
            {
                float b = rad + (j - 1.5f) * 0.24f, d = 16f - (j % 2) * 0.6f;
                Column(p, Mathf.Cos(b) * d, 0f, Mathf.Sin(b) * d, 1.8f, h * k * p.R(0.25f, 0.72f), walls[j % 3], 0f);
            }
            p.Solid(x * 15.4f, 0f, z * 15.4f, 5f, h * k * 0.45f, 5f);
            if (k < 0.6f) { Fallen(p, x * 20f, z * 20f, 2.2f, 14f, 90f - a + 70f, basalt); continue; }
            // Ribs to the crown.
            p.Tube(x * 13f, h * k, z * 13f, x * 7.6f, h + 7f, z * 7.6f, 1.5f, 1.3f, glassy, 6);
            if (k > 0.9f) p.Tube(x * 7.6f, h + 7f, z * 7.6f, 0f, h + 10f, 0f, 1.3f, 1.2f, glassy, 6);
            p.Push(x * 13f, h * k, z * 13f, 2f, 7f, 2f, x * 1.6f, z * 1.6f, glassy, 0.2f);
        }
        p.Ngon(0f, h + 8.8f, 0f, 3.4f, 2.6f, 2.4f, 6, basalt);
        p.Ngon(0f, h + 11.2f, 0f, 1.4f, 0.1f, 9f, 6, glassy);
        Chain(p, 0f, 26f, 0f, 0f, h + 9f, 0f, 1.6f);
        Bell(p, 0f, 12.6f, 0f, 9f, bronze);
        p.Tube(0f, 25f, 0f, 1.4f, 8.6f, 0.6f, 0.6f, 0.7f, scorch, 6);
        p.Blob(1.6f, 8f, 0.7f, 1.7f, 2f, 1.7f, scorch, 8, 5);
        p.Ngon(0f, 2.7f, 0f, 4.4f, 4f, 1f, 6, glassy);
        p.Solid(0f, 12.6f, 0f, 13f, 14f, 13f);
        p.Solid(0f, h + 5f, 0f, 9f, 8f, 9f);
    }

    // ── The street ───────────────────────────────────────────────────────────

    public override void Lamp(Pen p) // a hanging lamp with nothing in it; some are down
    {
        bool down = p.Odds(0.25);
        p.Box(0f, 0f, 0f, 1f, 1f, 1f, basalt, 0.85f);
        p.Box(0f, 1f, 0f, 0.5f, down ? 1.6f : 5f, 0.5f, scorch, 0.7f);
        if (down) { p.Slab(1.4f, 0.4f, -1f, 84f, 50f, 0f, 0.36f, 3.6f, 0.36f, scorch); return; }
        p.Box(0f, 5.7f, -0.8f, 0.24f, 0.3f, 2.2f, scorch);
        p.Smooth(0f, 4f, -1.7f, 6, bronze, 0f, 0.6f, 0.5f, 0.42f, 0.9f, 0.1f);
        p.Tube(0f, 4.8f, -1.7f, 0f, 5.8f, -1.7f, 0.06f, 0.06f, scorch, 3);
    }

    public override void Stall(Pen p, Color cloth)
    {
        p.Box(0f, 0f, 0f, 3f, 0.95f, 1f, scorch, 0.96f);
        p.Slab(0.4f, 1.3f, -0.4f, 20f, 8f, 14f, 3.2f, 0.12f, 2f, clinker);
        p.Box(-1.4f, 0f, 0.6f, 0.2f, 2.4f, 0.2f, basalt);
        p.Solid(0f, 0f, 0f, 3f, 1.4f, 1.6f);
    }

    public override void Planter(Pen p) // an offering bowl, full of ash
    {
        p.Ngon(0f, 0f, 0f, 1.1f, 0.7f, 1f, 6, basalt);
        p.Smooth(0f, 0.9f, 0f, 10, bronze, 0f, 0.4f, 0.3f, 1.1f, 0.7f, 1.5f, 0.7f, 1.3f);
        p.Smooth(0f, 1.4f, 0f, 10, ash, 0f, 1.3f, 0.3f, 0.05f);
        p.Solid(0f, 0f, 0f, 2f, 1.6f, 2f);
    }

    public override void Bench(Pen p)
    {
        for (int i = 0; i < 3; i++) p.Ngon((i - 1) * 1.1f, 0f, 0f, 0.62f, 0.6f, 0.5f + (i % 2) * 0.16f, 6, walls[i], 30f);
    }

    public override void Edge(Pen p, float len, int i)
    {
        if (i % 7 == 3) { p.k.Rock(p.P(0f, 0f, 0f), 2f, p.rng, basalt); return; }
        for (int j = 0; j < 4; j++)
        {
            float h = 5f + 9f * Mathf.PerlinNoise(i * 0.7f + j * 0.37f, 3.3f) * (j % 2 == 0 ? 1f : 0.7f), x = ((j + 0.5f) / 4f - 0.5f) * len, z = (j % 2) * 2.4f - 1.2f;
            p.Ngon(x, 0f, z, len * 0.13f, len * 0.128f, h, 6, walls[(i + j) % 3], 30f);
        }
        p.Solid(0f, 0f, 0f, len, 6f, 6f);
    }

    public override void Paving(Pen p, float half, float len, bool village) // hexes, some lifted
    {
        if (village) return;
        for (int i = 0; i < 2; i++) p.Ngon((i - 0.5f) * half * 0.9f, 0f, (i - 0.5f) * len * 0.5f + p.R(-2f, 2f), 2.1f, 2.05f, 0.12f, 6, i == 0 ? kerb : scorch, 30f);
        if (p.Odds(0.5)) p.Slab(p.R(-0.6f, 0.6f) * half, 0.2f, p.R(-8f, 8f), p.R(-9f, 9f), p.R(0f, 90f), p.R(-9f, 9f), 2.4f, 0.5f, 2.4f, kerb);
    }

    public override void BankShell(Pen p, Color stoneDark, Color gold)
    {
        for (int i = -3; i <= 3; i++)
            for (int j = 0; j < 2; j++)
            {
                float h = 14.5f - Mathf.Abs(i) * 0.9f + (j == 1 ? 3f : 0f);
                if (Mathf.Abs(i) <= 1 && j == 0) continue;
                p.Ngon(i * 3.6f, 0.9f, -3.4f + j * 6f, 2.4f, 2.3f, h, 6, walls[(i + 3 + j) % 3], 30f);
            }
        p.Box(0f, 1f, 2f, 22f, 11.6f, 12f, scorch);
        p.Box(0f, 1f, -4.2f, 9f, 9.6f, 1.6f, stoneDark, 0.86f);
        p.Box(0f, 12.4f, -3.4f, 14f, 1.8f, 3.6f, glassy);
        p.Box(0f, 14.2f, -2.8f, 15.6f, 5.2f, 0.8f, glassy);
        p.Ring(Quaternion.Euler(-90f, 0f, 0f), 0f, 4.6f, -5.1f, 4.2f, 0.7f, 0.4f, 6, bronze);
    }

    public override float BankSignY => 14.8f;
    public override float BankSignZ => -3.3f;

    public override void GarageShell(Pen p, Color wall)
    {
        for (int i = -1; i <= 1; i += 2)
            for (int j = 0; j < 4; j++) p.Ngon(i * 9.4f, 0f, -5.8f + j * 4f, 2.3f, 2.25f, 7f + ((j * 2 + i + 1) % 4) * 1.3f, 6, walls[j % 3], 30f);
        p.Box(0f, 0f, 7f, 18f, 7f, 1f, basalt);
        p.Slab(0f, 7.6f, 0f, -1.5f, 0f, 1.6f, 19f, 1.3f, 16f, glassy);
        p.Box(5f, 8f, 4f, 2.6f, 7f, 2.6f, clinker, 0.75f);
    }

    public override void SignPost(Pen p, bool tall) { }
}
