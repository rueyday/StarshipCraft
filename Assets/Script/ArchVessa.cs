using UnityEngine;

// Vessa, ice-bound shipyards. Nobody here builds a house: they stand a hull on
// legs and move in. Nothing touches the snow that can help it, every roof is a
// prow, windows are ports, and there is always a crane.
public partial class ArchVessa : Architecture
{
    static readonly Color primer = RGB(0.47f, 0.155f, 0.11f), steel = RGB(0.3f, 0.35f, 0.41f), navy = RGB(0.13f, 0.2f, 0.31f),
                          hazard = RGB(0.76f, 0.52f, 0.12f), snow = RGB(0.93f, 0.96f, 1f), foil = RGB(0.72f, 0.66f, 0.5f),
                          lamp = Lit(1f, 0.76f, 0.42f), ice = Lit(0.35f, 0.8f, 1f), hot = Lit(1f, 0.38f, 0.14f);

    public ArchVessa()
    {
        walls = new[] { RGB(0.66f, 0.71f, 0.77f), RGB(0.5f, 0.57f, 0.65f), RGB(0.76f, 0.79f, 0.8f), RGB(0.3f, 0.42f, 0.52f) };
        trim = steel; plaza = RGB(0.6f, 0.65f, 0.72f); lit = lamp; accent = ice;
        paving = RGB(0.29f, 0.32f, 0.37f); kerb = RGB(0.84f, 0.88f, 0.93f);
        cloths = new[] { hazard, primer, navy }; neon = new[] { Lit(0.35f, 0.8f, 1f, 0.8f), Lit(1f, 0.4f, 0.3f, 0.8f) };
        names = new[] { "SLIPWAY ONE", "COLDHARBOR", "RIME DOCK", "KEEL STATION", "WHITE BERTH", "THE LEE", "FROSTLINE", "SPAR", "ICEBOUND", "HAWSER", "BALLAST", "NORTH SLIP", "LANTERN BAY", "WINDLASS", "DEEPWATER", "CAPSTAN" };

        Form pod = F("Pod", Grade.Solid, Pod), keel = F("Keel house", Grade.Solid, KeelHouse), crane = F("Gantry", Grade.Solid, Gantry),
             slip = F("Slipway", Grade.Heavy, Slipway), shed = F("Prow shed", Grade.Heavy, ProwShed), heat = F("Heat works", Grade.Solid, HeatWorks),
             stack = F("Module stack", Grade.Heavy, ModuleStack), bridge = F("Bridge tower", Grade.Giant, BridgeTower),
             standing = F("Standing hull", Grade.Giant, StandingHull), rig = F("Rig", Grade.Giant, Rig);
        crown = new[] { F("Standing cruiser", Grade.Giant, StandingCruiser), F("Grand crane", Grade.Giant, GrandCrane) };
        hall = F("Great berth", Grade.Giant, GreatBerth);
        edge = new[] { pod, pod, keel, keel, crane, slip, shed, heat, stack };
        core = new[] { bridge, standing, standing, rig, stack, stack, bridge };
        village = new[] { pod, pod, keel, keel, keel, heat, crane, pod };
    }

    // A splayed leg with a foot on it, from the body at height h.
    static void Leg(Pen p, float x, float z, float h, float splay, float w = 0.7f)
    {
        float fx = x + Mathf.Sign(x) * splay, fz = z + Mathf.Sign(z) * splay * 0.6f;
        p.Tube(fx, 0f, fz, x, h, z, w * 0.55f, w * 0.75f, steel, 6);
        p.Box(fx, 0f, fz, w * 2.6f, 0.4f, w * 2.6f, steel, 0.7f);
        p.Solid(fx - Mathf.Sign(x) * splay * 0.4f, 0f, fz - Mathf.Sign(z) * splay * 0.2f, w * 1.6f, h, w * 1.6f);
    }

    static void Stair(Pen p, float x, float z, float h, float run) // up to a floor at height h, from the street
    {
        p.Slab(x, h * 0.5f, z - run * 0.5f, -Mathf.Atan2(h, run) * Mathf.Rad2Deg, 0f, 0f, 1.8f, 0.25f, Mathf.Sqrt(h * h + run * run), steel);
        for (int i = -1; i <= 1; i += 2) p.Tube(x + i * 0.9f, 1f, z - run, x + i * 0.9f, h + 1f, z, 0.07f, 0.07f, hazard, 3);
        p.Box(x, h - 0.2f, z + 0.6f, 3.4f, 0.25f, 1.8f, steel);
    }

    // Snow lying along the back of a hull.
    static void Drift(Pen p, float x, float y, float z, float turn, float len, float w, float h)
        => p.Hull(x, y, z, turn, 8, snow, -len * 0.5f, 0.1f, 0.05f, -h * 0.4f, -len * 0.36f, w * 0.75f, h * 0.8f, -h * 0.1f, 0f, w, h, 0f, len * 0.36f, w * 0.75f, h * 0.8f, -h * 0.1f, len * 0.5f, 0.1f, 0.05f, -h * 0.4f);

    static void Funnel(Pen p, float x, float y, float z, float r, float h, Color c)
    {
        p.Tube(x, y, z, x, y + h, z + h * 0.16f, r, r * 0.92f, c, 9);
        p.Tube(x, y + h * 0.62f, z + h * 0.1f, x, y + h * 0.8f, z + h * 0.128f, r * 1.05f, r * 1.05f, snow, 9);
        p.Smooth(x, y + h - 0.3f, z + h * 0.16f, 9, steel, 0f, r * 1.12f, 0.6f, r * 1.12f, 0.6f, r * 0.7f, 0.1f, 0.05f);
    }

    static void RadarMast(Pen p, float x, float y, float z, float h)
    {
        p.Tube(x, y, z, x, y + h, z, 0.35f, 0.14f, steel, 5);
        for (int i = 0; i < 3; i++) p.Box(x, y + h * (0.4f + i * 0.2f), z, (4.6f - i * 1.2f), 0.22f, 0.3f, steel, 1f, i * 35f);
        p.Slab(x, y + h * 0.72f, z - 0.7f, 20f, p.R(-60f, 60f), 0f, 3.6f, 1.2f, 0.25f, walls0);
        p.Box(x, y + h, z, 0.6f, 0.6f, 0.6f, hot);
    }
    static readonly Color walls0 = RGB(0.7f, 0.74f, 0.79f);

    // ── Houses ───────────────────────────────────────────────────────────────

    // An insulated capsule on four legs: rubber boots at the bottom of the stair.
    void Pod(Pen p)
    {
        Color wall = p.Odds(0.25) ? primer : Wall(p);
        int n = p.Odds(0.5) ? 2 : 1;
        for (int i = 0; i < n; i++)
        {
            float x = n == 1 ? 0f : (i * 2 - 1) * 5.6f, len = p.R(11f, 14f), w = 4f, h = 3.3f, y = p.R(3.8f, 5f) + h * 0.8f;
            p.Hull(x, y, 0f, 0f, 12, wall, -len * 0.5f, 0.2f, 0.2f, 0f, -len * 0.47f, w * 0.62f, h * 0.62f, 0f, -len * 0.36f, w * 0.94f, h * 0.94f, 0f, 0f, w, h, 0f, len * 0.36f, w * 0.94f, h * 0.94f, 0f, len * 0.47f, w * 0.62f, h * 0.62f, 0f, len * 0.5f, 0.2f, 0.2f, 0f);
            for (int j = -1; j <= 1; j++) p.Lathe(Quaternion.Euler(90f, 0f, 0f), x, y, j * len * 0.24f - 0.3f, 10, steel, false, new[] { 0f, w * 0.94f, 0.1f, w * 1.04f, 0.5f, w * 1.04f, 0.6f, w * 0.94f });
            Drift(p, x, y + h * 0.5f, 0f, 0f, len * 0.86f, w * 0.82f, h * 0.62f);
            p.Port(x, y + 0.4f, -len * 0.485f, 0f, 1.25f, hazard, lamp);
            for (int s = -1; s <= 1; s += 2)
            {
                p.Port(x + s * w * 0.985f, y + 0.3f, 0f, -s * 90f, 0.85f, steel, p.Odds(0.75) ? lamp : dark);
                Leg(p, x + s * w * 0.55f, -len * 0.26f, y - h * 0.7f, 1.2f, 0.6f);
                Leg(p, x + s * w * 0.55f, len * 0.26f, y - h * 0.7f, 1.2f, 0.6f);
            }
            p.Solid(x, y - h, 0f, w * 1.8f, h * 2f, len);
            if (i == 0) Stair(p, x, -len * 0.5f - 0.6f, y - h * 0.55f, 5f);
            p.Tube(x + 1.4f, y + h * 0.7f, len * 0.2f, x + 1.4f, y + h + 2.6f, len * 0.2f, 0.4f, 0.4f, steel, 6);
            p.Smooth(x + 1.4f, y + h + 2.6f, len * 0.2f, 6, steel, 0f, 0.7f, 0.5f, 0.05f);
        }
        if (n == 2) p.Tube(-3f, 7.2f, 2f, 3f, 7.2f, 2f, 1.3f, 1.3f, foil, 8);
    }

    // Last year's trawler, turned turtle and lived in.
    void KeelHouse(Pen p)
    {
        Color hullc = p.Odds(0.45) ? primer : p.Odds(0.5) ? navy : Wall(p);
        float len = p.R(17f, 22f), w = p.R(4.8f, 5.8f), y = 3.4f, h = p.R(6.5f, 8f);
        p.Beam(0f, y - 0.5f, 0f, w * 2.1f, 0.7f, len * 0.86f, steel);
        for (int s = -1; s <= 1; s += 2)
            for (int j = -1; j <= 1; j++) Leg(p, s * w * 0.72f, j * len * 0.3f + 0.01f, y - 0.4f, 0.7f, 0.6f);
        // Keel along the ridge, a stem at either end, planks lapped down the sides.
        p.Hull(0f, y, 0f, 0f, 14, hullc, -len * 0.55f, 0.1f, h * 0.3f, 0f, -len * 0.47f, w * 0.36f, h * 0.66f, 0f, -len * 0.3f, w * 0.84f, h * 0.93f, 0f, 0f, w, h, 0f, len * 0.3f, w * 0.84f, h * 0.93f, 0f, len * 0.47f, w * 0.36f, h * 0.66f, 0f, len * 0.55f, 0.1f, h * 0.3f, 0f);
        p.Hull(0f, y, 0f, 0f, 14, Tone(hullc, 0.7f), -len * 0.51f, 0.3f, h * 0.2f, 0f, -len * 0.3f, w * 0.99f, h * 0.44f, 0f, 0f, w * 1.13f, h * 0.48f, 0f, len * 0.3f, w * 0.99f, h * 0.44f, 0f, len * 0.51f, 0.3f, h * 0.2f, 0f);
        p.Box(0f, y + h - 0.5f, 0f, 0.8f, 1.5f, len * 0.6f, Tone(hullc, 0.55f), 0.94f);
        for (int s = -1; s <= 1; s += 2)
        {
            p.Tube(0f, y + h * 0.95f, s * len * 0.28f, 0f, y + h * 0.66f, s * len * 0.48f, 0.55f, 0.5f, Tone(hullc, 0.55f), 5);
            p.Tube(0f, y + h * 0.66f, s * len * 0.48f, 0f, y - 1.6f, s * len * 0.6f, 0.5f, 0.42f, Tone(hullc, 0.55f), 5);
        }
        p.Lathe(Quaternion.Euler(90f, 0f, 0f), 0f, y, -0.8f, 14, hazard, true, new[] { 0f, w * 0.8f, 0f, w * 1.02f, 0.5f, w * 1.02f, 0.5f, w * 0.8f });
        for (int s = -1; s <= 1; s += 2)
            for (int j = -1; j <= 1; j++) p.Port(s * w * (0.93f - 0.06f * j * j), y + 1.9f, j * len * 0.19f, -s * 90f, 0.7f, steel, p.Odds(0.7) ? lamp : dark);
        // Front door: a bulkhead let into the bow.
        p.Box(0f, y, -len * 0.36f, 4.4f, 4.2f, 3.4f, walls[2], 0.85f);
        p.Box(0f, y + 0.2f, -len * 0.36f - 1.72f, 1.6f, 2.8f, 0.12f, lamp);
        Stair(p, 0f, -len * 0.36f - 2f, y, 4.4f);
        p.Solid(0f, y - 0.5f, 0f, w * 1.7f, h * 0.8f, len * 0.8f);
        p.Solid(0f, y + h * 0.6f, 0f, w * 0.9f, h * 0.45f, len * 0.74f);
        Funnel(p, 0f, y + h * 0.8f, len * 0.16f, 0.9f, 4.4f, primer);
        for (int s = -1; s <= 1; s += 2) p.Smooth(s * (w * 0.8f + 1f), 0f, p.R(-4f, 4f), 8, snow, 0f, 2.8f, 0.7f, 1.6f, 1.1f, 0.05f);
    }

    // ── Yards ────────────────────────────────────────────────────────────────

    // Goliath crane, with somebody's bow section on the hook.
    void Gantry(Pen p)
    {
        float h = p.R(27f, 36f), w = 23f;
        Color c = p.Odds(0.6) ? hazard : primer;
        for (int s = -1; s <= 1; s += 2)
        {
            for (int j = -1; j <= 1; j += 2)
            {
                p.Push(s * w * 0.5f, 0.8f, j * 6f, 1.7f, h, 1.7f, 0f, -j * 4.4f, c, 0.8f);
                p.SolidLean(s * w * 0.5f, 0f, j * 6f, s * w * 0.5f, h, j * 1.6f, 1.8f, 2f, 3);
                p.Box(s * w * 0.5f, 0f, j * 6f, 2.4f, 1f, 3.4f, steel);
            }
            p.Box(s * w * 0.5f, h * 0.3f, 0f, 1.1f, 1.1f, 9f, c);
            p.Box(s * w * 0.5f, h * 0.62f, 0f, 0.9f, 0.9f, 5.4f, c);
        }
        p.Beam(0f, h, 0f, w * 1.5f, 2.6f, 2.8f, c);
        p.Box(0f, h + 2.6f, 0f, w * 1.5f, 0.35f, 2.2f, snow);
        for (int i = 0; i < 8; i++) p.Slab((i - 3.5f) * w * 0.18f, h + 1.3f, -1.45f, 0f, 0f, i % 2 == 0 ? 40f : -40f, 0.35f, 3f, 0.14f, steel);
        float tx = p.R(-5f, 5f);
        p.Beam(tx, h - 1.8f, 0f, 3.6f, 1.8f, 3.6f, walls[1]);
        p.Panes(tx, h - 1.8f, 0f, 3.6f, 1.8f, 3.6f, 1, 2, lamp, dark, 1f);
        float drop = p.R(0.35f, 0.6f) * h;
        for (int s = -1; s <= 1; s += 2) p.Tube(tx + s * 1f, drop + 3f, 0f, tx + s * 1f, h - 1.6f, 0f, 0.1f, 0.1f, steel, 3);
        p.Hull(tx, drop, 0f, 90f, 12, p.Odds(0.5) ? primer : walls[1], -5f, 3f, 2.6f, 0f, -1f, 3.4f, 3f, 0f, 3f, 2.2f, 2.4f, 0.6f, 6f, 0.2f, 1f, 1.8f);
        p.Disc(tx - 4.98f, drop, 0f, 90f, 2.9f, dark, 12);
        p.Solid(0f, h - 1f, 0f, w * 1.5f, 3.8f, 3.4f);
        p.Solid(tx, drop - 3f, 0f, 9f, 6f, 5.6f);
        p.Box(w * 0.66f, h + 3f, 0f, 0.7f, 0.7f, 0.7f, hot);
    }

    // Half a ship: keel and ribs, plated as far as the money went.
    void Slipway(Pen p)
    {
        float len = 27f, w = 6.2f, h = 6.6f, y = 3.2f;
        p.Box(0f, 0f, 0f, 9f, 1.2f, len + 2f, steel, 0.96f);
        for (int j = 0; j < 5; j++) p.Box(0f, 1.2f, (j - 2f) * len * 0.21f, 6.4f - j * 0.3f, 2f, 1.3f, RGB(0.42f, 0.3f, 0.2f), 0.7f);
        p.Box(0f, y - 0.2f, 0f, 1.1f, 1f, len, primer);
        float plated = p.R(0.35f, 0.62f);
        for (int j = 0; j < 9; j++)
        {
            float t = j / 8f, z = (t - 0.5f) * len, r = Mathf.Sin(Mathf.PI * (0.16f + 0.74f * t));
            if (t < plated) continue; // behind the plates
            p.Hoop(0f, y + h * 0.98f, z, 0f, w * r, 0.28f, 5, primer, 180f, 360f);
            for (int s = -1; s <= 1; s += 2) p.Tube(s * w * r, y + h * 0.98f, z, s * w * r * 1.04f, y + h * 1.45f, z, 0.26f, 0.2f, primer, 4);
        }
        // Plating, from the bow back.
        float z0 = -len * 0.5f, z1 = z0 + len * plated;
        p.Hull(0f, y + h * 0.98f, 0f, 0f, 14, Wall(p), z0 - 2f, 0.2f, 1f, 1f, z0 + 0.5f, w * 0.52f, w * 0.6f, 0.4f, z0 + len * 0.2f, w * 0.88f, w * 0.9f, 0f, z1, w * 1.02f, w * 1.02f, 0f);
        p.Disc(0f, y + h * 0.98f, z1 - 0.1f, 180f, w, dark, 14);
        p.Box(0f, y + h * 1.3f, z0 + len * 0.2f, w * 0.9f, 2.6f, 5f, walls[2], 0.8f);
        p.Panes(0f, y + h * 1.6f, z0 + len * 0.2f, w * 0.86f, 2f, 4.7f, 1, 5, lamp, dark, 1f);
        for (int s = -1; s <= 1; s += 2) // staging either side, and a jib
        {
            p.Lattice(s * 10f, 0f, 2f, 3f, 3f, 16f, 2, 0.2f, hazard);
            p.Beam(s * 9.6f, 7f, 2f, 3.6f, 0.25f, len * 0.55f, steel);
            p.Beam(s * 9.6f, 12f, 2f, 3.6f, 0.25f, len * 0.4f, steel);
            p.Solid(s * 10f, 0f, 2f, 3f, 16f, 3f);
        }
        p.Tube(10f, 16f, 2f, 10f, 23f, 2f, 0.5f, 0.4f, hazard, 5);
        p.Tube(13f, 21f, 4f, -2f, 25f, -6f, 0.35f, 0.25f, hazard, 4);
        p.Box(4f, 17.2f, -2f, 0.7f, 0.7f, 0.7f, Lit(0.7f, 0.9f, 1f)); // the welder's still at it
        p.Solid(0f, 0f, 0f, 8f, y, len);
        p.Solid(0f, y, z0 + len * plated * 0.5f, w * 1.9f, h * 1.5f, len * plated);
        p.Solid(0f, y, z1 + len * (1f - plated) * 0.5f, w * 1.7f, h * 0.7f, len * (1f - plated));
    }

    // Covered yard: two roof plates meeting like a bow, so nothing settles on it.
    void ProwShed(Pen p)
    {
        Color wall = Wall(p);
        float w = 21f, len = 25f, y = 3.4f, h = p.R(15f, 19f), slant = Mathf.Atan2(w * 0.5f + 1.4f, h) * Mathf.Rad2Deg, plate = Mathf.Sqrt(h * h + (w * 0.5f + 1.4f) * (w * 0.5f + 1.4f));
        for (int s = -1; s <= 1; s += 2)
            for (int j = -1; j <= 1; j++) Leg(p, s * w * 0.4f, j * len * 0.36f + 0.01f, y, 0.4f, 0.9f);
        p.Beam(0f, y - 0.4f, 0f, w, 1f, len, steel);
        for (int s = -1; s <= 1; s += 2)
        {
            p.Slab(s * (w * 0.25f + 0.2f), y + h * 0.5f, 0f, 0f, 0f, s * slant, 0.7f, plate * 1.05f, len + 3f, wall);
            for (int j = 0; j < 5; j++) p.Slab(s * (w * 0.25f + 0.65f), y + h * 0.5f, (j - 2f) * len * 0.26f, 0f, 0f, s * slant, 0.7f, plate * 1.06f, 0.6f, steel);
            p.Slab(s * (w * 0.4f), y + h * 0.17f, 0f, 0f, 0f, s * slant, 0.8f, plate * 0.12f, len * 0.9f, lamp);
        }
        p.Box(0f, y + h - 0.6f, 0f, 1.4f, 1.6f, len + 4f, steel);
        // Gables: tapering bulkheads, the front one half open on the work inside.
        for (int e = -1; e <= 1; e += 2)
            for (int i = 0; i < 4; i++)
                p.Box(0f, y + 0.6f + i * h * 0.23f, e * len * 0.46f, w * (1f - i * 0.23f) * 0.97f, h * 0.23f, 0.7f, i % 2 == 0 ? walls[1] : walls[3], (0.77f - i * 0.23f) / (1f - i * 0.23f));
        p.Box(0f, y + 0.6f, -len * 0.46f - 0.3f, 8f, 7f, 0.3f, dark, 0.8f);
        p.Box(0f, y + 0.6f, -len * 0.46f - 0.4f, 5f, 0.3f, 0.4f, lamp);
        p.Slab(0f, y * 0.5f, -len * 0.5f - 4f, -21f, 0f, 0f, 7f, 0.3f, 9.4f, steel);
        p.Port(0f, y + h * 0.66f, -len * 0.46f - 0.4f, 0f, 1.5f, hazard, lamp);
        p.Solid(0f, y - 0.4f, 0f, w, h * 0.4f, len);
        p.Solid(0f, y + h * 0.4f, 0f, w * 0.62f, h * 0.35f, len);
        p.Solid(0f, y + h * 0.75f, 0f, w * 0.26f, h * 0.25f, len);
        Funnel(p, w * 0.24f, y + h * 0.45f, len * 0.2f, 1.1f, h * 0.7f, primer);
    }

    // The town's boiler: spheres, loops of lagged pipe, red stacks.
    void HeatWorks(Pen p)
    {
        for (int i = 0; i < 2; i++)
        {
            float x = i == 0 ? -6f : 5.4f, z = i == 0 ? 2f : 4f, r = i == 0 ? 5.6f : 4.4f, y = r + 3.2f;
            Color c = i == 0 ? walls[2] : foil;
            p.Blob(x, y, z, r, r, r, c, 14, 8);
            p.Band(x, y - 0.5f, z, r * 1.08f, 0.5f, 1f, 14, steel);
            p.Blob(x, y + r * 0.42f, z, r * 0.86f, r * 0.62f, r * 0.86f, snow, 10, 4);
            for (int j = 0; j < 4; j++) { float a = (j * 90f + 45f) * Mathf.Deg2Rad; Leg(p, x + Mathf.Cos(a) * r * 0.7f, z + Mathf.Sin(a) * r * 0.7f, y - r * 0.4f, 0.8f, 0.6f); }
            p.Solid(x, y - r, z, r * 1.6f, r * 2f, r * 1.6f);
        }
        for (int i = 0; i < 3; i++)
        {
            float h = 17f + i * 4.5f;
            p.Box(-3f + i * 4f, 0f, 9.4f, 2.8f, 1.6f, 2.8f, steel);
            Funnel(p, -3f + i * 4f, 1.4f, 9f, 1.1f, h, primer);
            p.Solid(-3f + i * 4f, 0f, 10f, 2.4f, h, 3f);
        }
        for (int i = 0; i < 2; i++) // expansion loops out to the street
        {
            float x = -3f + i * 3f, y = 3.6f + i * 1.2f;
            p.Tube(x, y, 6f, x, y, -9f, 0.55f, 0.55f, foil, 7);
            p.Tube(x, y, -4f, x, y + 5f, -4f, 0.55f, 0.55f, foil, 7);
            p.Tube(x, y, -7f, x, y + 5f, -7f, 0.55f, 0.55f, foil, 7);
            p.Tube(x, y + 5f, -3.6f, x, y + 5f, -7.4f, 0.55f, 0.55f, foil, 7);
        }
        p.Box(-1.5f, 0f, -9f, 6f, 6.4f, 4f, walls[1]);
        p.Panes(-1.5f, 1f, -9f, 6f, 5f, 4f, 1, 3, hot, dark, 1f);
        p.Box(-1.5f, 6.4f, -9f, 6.4f, 0.5f, 4.4f, snow, 0.9f);
        p.Solid(-1.5f, 0f, -9f, 6f, 6.4f, 4f);
    }

    // ── Town blocks ──────────────────────────────────────────────────────────

    // Hull sections racked in a frame like crates, slid in and out as families do.
    void ModuleStack(Pen p)
    {
        int cols = 2 + p.rng.Next(2), floors = 4 + p.rng.Next(3);
        float cw = 8.4f, fh = 5.4f, d = 13f, y0 = 4.4f, w = cols * cw;
        for (int i = 0; i <= cols; i++)
            for (int j = -1; j <= 1; j += 2)
            {
                float x = (i - cols * 0.5f) * cw;
                p.Box(x, 0f, j * d * 0.42f, 0.8f, y0 + floors * fh + 1f, 0.8f, steel);
                p.Box(x, 0f, j * d * 0.42f, 2f, 0.7f, 2f, steel, 0.6f);
                p.Solid(x, 0f, j * d * 0.42f, 1.2f, y0, 1.2f);
            }
        for (int f = 0; f < floors; f++)
        {
            float y = y0 + f * fh;
            p.Beam(0f, y - 0.5f, 0f, w + 0.8f, 0.5f, d * 0.9f, steel);
            for (int c = 0; c < cols; c++)
            {
                if (f == floors - 1 && c == 0 && p.Odds(0.6)) continue; // an empty berth
                float x = (c - (cols - 1) * 0.5f) * cw, z = p.R(-1.8f, 1.8f), hw = cw * 0.45f, hh = fh * 0.45f;
                Color col = p.Odds(0.16) ? primer : p.Odds(0.12) ? hazard : Wall(p);
                p.Hull(x, y + hh, z, 0f, 8, col, -d * 0.56f, hw * 0.62f, hh * 0.62f, 0f, -d * 0.5f, hw * 1.04f, hh * 1.04f, 0f, d * 0.5f, hw * 1.04f, hh * 1.04f, 0f, d * 0.56f, hw * 0.62f, hh * 0.62f, 0f);
                p.Disc(x, y + hh, z + d * 0.56f, 180f, hw * 0.63f, steel, 8);
                p.Disc(x, y + hh, z - d * 0.56f, 0f, hw * 0.63f, steel, 8);
                p.Disc(x, y + hh, z - d * 0.57f, 0f, hw * 0.44f, p.Odds(0.7) ? lamp : dark, 6);
                if (c == 0 || c == cols - 1) for (int j = -1; j <= 1; j += 2) p.Disc(x + (c == 0 ? -hw : hw) * 1.05f, y + hh, z + j * 2.6f, c == 0 ? 90f : -90f, 0.8f, p.Odds(0.6) ? lamp : dark, 6);
            }
        }
        float top = y0 + floors * fh;
        p.Box(0f, top, 0f, w + 1.4f, 0.6f, d, snow, 0.96f);
        for (int f = 0; f < floors; f++) // the stair, switching back up one side
            p.Slab(w * 0.5f + 1.3f, y0 + (f - 0.5f) * fh, 0f, f % 2 == 0 ? 32f : -32f, 0f, 0f, 1.5f, 0.25f, 9f, hazard);
        p.Tube(-w * 0.5f - 0.9f, 0f, 2f, -w * 0.5f - 0.9f, top + 2f, 2f, 0.6f, 0.6f, foil, 7);
        RadarMast(p, w * 0.25f, top + 0.5f, 0f, p.R(7f, 11f));
        p.Solid(0f, y0 - 0.5f, 0f, w + 0.8f, floors * fh + 1f, d);
        p.Box(0f, y0 + 1.2f, -d * 0.6f, 0.8f, 0.4f, 0.8f, ice);
    }

    // ── Downtown ─────────────────────────────────────────────────────────────

    // A ship's castle with no ship: decks wider than the tower that carries
    // them, windows raked forward, funnels behind.
    void BridgeTower(Pen p)
    {
        Color wall = Wall(p);
        float h = p.R(26f, 36f), w = 11f, d = 9f, y = 5f;
        for (int s = -1; s <= 1; s += 2)
            for (int j = -1; j <= 1; j += 2) { Leg(p, s * w * 0.42f, j * d * 0.42f, 6f, 3f, 1.4f); }
        p.Hull(0f, y + 1.4f, 0f, 0f, 10, primer, -11f, 0.3f, 0.4f, 1.6f, -8f, 4f, 1.6f, 0.6f, 0f, 7f, 2.2f, 0f, 8f, 5f, 2f, 0f, 10f, 3f, 1.4f, 0.3f);
        p.Box(0f, y + 1f, 0f, w, h, d, wall, 0.86f);
        p.Panes(0f, y + 3f, 0f, w, h - 2f, d * 0.98f, Mathf.RoundToInt(h / 4.6f), 4, lamp, dark, 0.65f);
        p.Solid(0f, y - 1f, 0f, w, h + 2f, d);
        for (int s = -1; s <= 1; s += 2) p.Push(s * w * 0.52f, y + 1f, 0f, 0.9f, h, 3f, -s * w * 0.07f, 0f, navy, 0.8f);
        y += h + 1f;
        int decks = 3;
        for (int i = 0; i < decks; i++)
        {
            float dw = (24f - i * 5f), dd = 12f - i * 1.6f, z = -1.6f + i * 0.9f;
            p.Beam(0f, y, z, dw * 0.86f, 1.1f, dd * 0.8f, steel, 1.16f);
            p.Push(0f, y + 1.1f, z, dw * 0.94f, 3.4f, dd * 0.86f, 0f, -0.5f, i == 1 ? walls[2] : wall, 1.05f);
            p.Panes(0f, y + 1.9f, z - 0.42f, dw * 0.98f, 2.4f, dd * 0.92f, 1, 11 - i * 2, i == 0 ? lamp : ice, dark, 0.92f);
            p.Box(0f, y + 4.5f, z - 0.4f, dw, 0.5f, dd, snow, 0.97f);
            p.Solid(0f, y, z, dw * 0.96f, 5f, dd);
            for (int s = -1; s <= 1; s += 2) { p.Box(s * dw * 0.47f, y + 5f, z - dd * 0.3f, 0.5f, 1f, 0.5f, s < 0 ? hot : Lit(0.3f, 1f, 0.5f)); }
            y += 5f;
        }
        Funnel(p, -2.6f, y - 5f, 3.6f, 1.7f, 9f, primer);
        Funnel(p, 2.6f, y - 5f, 3.6f, 1.7f, 9f, primer);
        RadarMast(p, 0f, y, -1f, p.R(10f, 15f));
        p.Solid(0f, y - 5f, 4f, 9f, 9f, 4f);
        Stair(p, 0f, -d * 0.5f - 1.2f, 5f, 6f);
    }

    // A freighter stood on her stern to save the ground: keel up one side,
    // castle up the other, clamped in the staging that built her.
    void StandingHull(Pen p)
    {
        Color wall = p.Odds(0.25) ? navy : Wall(p), belly = p.Odds(0.7) ? primer : steel;
        float h = p.R(44f, 56f), w = 6.2f, d = 8.2f, y = 6f;
        // Stern frame: four raked legs and the shafts.
        for (int i = 0; i < 4; i++)
        {
            float sx = i % 2 * 2 - 1, sz = i / 2 * 2 - 1;
            p.Push(sx * 8.2f, 0f, sz * 9f, 2.6f, y + 5f, 2.6f, -sx * 3.6f, -sz * 3.4f, steel, 0.7f);
            p.Box(sx * 8.2f, 0f, sz * 9f, 4f, 0.8f, 4f, navy, 0.85f);
            p.SolidLean(sx * 8.2f, 0f, sz * 9f, sx * 5f, y + 4f, sz * 6f, 2.6f, 2.6f, 2);
        }
        for (int s = -1; s <= 1; s += 2) p.Smooth(s * 2.6f, 1.6f, 0f, 9, steel, 0f, 2.2f, 2.4f, 1.5f, y, 1.7f);
        p.Upright(0f, y, 0f, 0f, 14, wall, -0.6f, w * 0.2f, d * 0.2f, 0f, 0f, w * 0.86f, d * 0.8f, 0f, h * 0.12f, w, d * 0.96f, 0f, h * 0.5f, w * 1.02f, d, 0f, h * 0.72f, w * 0.84f, d * 0.92f, 0.5f, h * 0.88f, w * 0.44f, d * 0.72f, 1.8f, h * 0.97f, w * 0.12f, d * 0.42f, 3.4f, h, 0.1f, 0.8f, 4.6f);
        p.Upright(0f, y, 1.5f, 0f, 14, belly, 0f, w * 0.7f, d * 0.7f, 0f, h * 0.12f, w * 0.87f, d * 0.92f, 0f, h * 0.5f, w * 0.89f, d * 0.94f, 0f, h * 0.72f, w * 0.72f, d * 0.88f, 0.5f, h * 0.9f, w * 0.3f, d * 0.6f, 2f, h * 0.99f, 0.1f, 0.8f, 4.2f);
        p.Push(0f, y + 1f, d + 1f, 0.8f, h * 0.7f, 1.8f, 0f, 0f, Tone(belly, 0.6f), 0.8f); // keel
        for (int f = 0; f < 8; f++)
            for (int s = -1; s <= 1; s += 2) // decks run across her now
                p.Box(s * w * (f < 6 ? 0.95f : 0.84f), y + h * (0.12f + f * 0.082f), -2.4f, 0.5f, 1f, f % 3 == 2 ? 6.4f : 4.4f, f % 4 == 1 ? dark : lamp);
        // The castle, on its back, with its windows looking at the sky and the street.
        float cy = y + h * 0.36f;
        for (int i = 0; i < 3; i++)
        {
            p.Beam(0f, cy + i * 1.6f, -d - 0.6f - i * 1.9f, 8.6f - i * 1.6f, h * 0.24f - i * 3.2f, 2.4f, i % 2 == 0 ? walls[2] : walls[0]);
            p.Panes(0f, cy + i * 1.6f, -d - 0.6f - i * 1.9f, 8.6f - i * 1.6f, h * 0.24f - i * 3.2f, 2.4f, 3 - i, 5 - i, lamp, dark, 0.85f);
        }
        p.Box(0f, cy + h * 0.24f, -d - 1.6f, 9.2f, 0.5f, 5f, snow, 0.9f);
        p.Solid(0f, cy, -d - 1.8f, 8f, h * 0.24f, 5f);
        // Staging, arms still out.
        float sg = p.Odds(0.5) ? 1f : -1f, sx2 = sg * 12f;
        p.Lattice(sx2, 0f, 3f, 4.4f, 4f, h * 0.9f, 4, 0.34f, hazard);
        p.Beam(sx2, h * 0.9f, 3f, 5.4f, 3f, 5.4f, walls[1]);
        p.Panes(sx2, h * 0.9f, 3f, 5.4f, 3f, 5.4f, 1, 3, lamp, dark, 1f);
        p.Box(sx2, h * 0.9f + 3f, 3f, 5.8f, 0.5f, 5.8f, snow, 0.8f);
        foreach (float t in new[] { 0.36f, 0.66f }) { p.Beam(sx2 - sg * 3.8f, h * t, 2f, 5.4f, 2.2f, 2.4f, steel); p.Solid(sx2 - sg * 3.8f, h * t, 2f, 5.4f, 2.4f, 2.4f); }
        p.Tube(sx2 + sg * 4f, h * 0.9f + 4f, 3f, sx2 - sg * 14f, h * 0.9f + 9f, 1f, 0.5f, 0.3f, hazard, 4);
        p.Solid(sx2, 0f, 3f, 4.4f, h * 0.95f, 4.4f);
        p.Solid(0f, 0f, 0f, 7f, y, 4f);
        p.Solid(0f, y, 0f, w * 1.8f, h * 0.7f, d * 1.8f);
        p.Solid(0f, y + h * 0.7f, 1.4f, w * 1.1f, h * 0.22f, d * 1.4f);
    }

    // An ice rig that walked ashore: a deck of cabins on four trussed legs.
    void Rig(Pen p)
    {
        float h = p.R(24f, 32f), w = 9f;
        for (int i = 0; i < 4; i++)
        {
            float sx = i % 2 * 2 - 1, sz = i / 2 * 2 - 1;
            p.Lattice(sx * w, 0f, sz * w, 4f, 3.2f, h + 9f, 4, 0.34f, i % 2 == 0 ? hazard : primer);
            p.Turned(sx * w, 0f, sz * w, 8, steel, 0f, 3.6f, 1.4f, 3f, 1.4f, 0.2f);
            p.Solid(sx * w, 0f, sz * w, 3.4f, h + 9f, 3.4f);
        }
        for (int i = 0; i < 2; i++)
        {
            float y = h * (0.5f + 0.5f * i), hh = i == 0 ? 4.4f : 6f, ww = i == 0 ? 15f : 23f;
            p.Beam(0f, y - 1.2f, 0f, ww * 0.8f, 1.2f, ww * 0.7f, steel, 1.25f);
            p.Box(0f, y, 0f, ww, hh, ww * 0.88f, i == 0 ? walls[3] : Wall(p));
            p.Panes(0f, y, 0f, ww, hh, ww * 0.88f, i + 1, 6, lamp, dark, 0.75f);
            p.Box(0f, y + hh, 0f, ww + 1f, 0.6f, ww * 0.88f + 1f, i == 0 ? steel : snow);
            p.Solid(0f, y - 1f, 0f, ww, hh + 1.6f, ww * 0.88f);
        }
        float t = h + 6.6f;
        for (int i = -1; i <= 1; i += 2) // cabins and a pad on the roof
        {
            p.Hull(i * 4f, t + 2f, 3.4f, 0f, 9, i < 0 ? primer : walls[2], -6f, 1.4f, 1.4f, 0f, -5f, 2.6f, 2.4f, 0f, 5f, 2.6f, 2.4f, 0f, 6f, 1.4f, 1.4f, 0f);
            p.Disc(i * 4f, t + 2f, -2.6f, 0f, 1.4f, lamp);
        }
        p.Turned(0f, t, -10f, 12, steel, 2f, 0.6f, 3.4f, 6f, 4f, 6f, 4f, 0.1f);
        p.Ring(0f, t + 4f, -10f, 4.6f, 0.5f, 0.12f, 12, ice);
        p.Tube(9f, t + 3f, 9f, 9f, t + 12f, 9f, 0.7f, 0.5f, hazard, 5);
        p.Tube(13f, t + 9f, 13f, -8f, t + 19f, -6f, 0.5f, 0.25f, hazard, 4);
        p.Tube(9f, t + 12f, 9f, -8f, t + 19f, -6f, 0.1f, 0.1f, steel, 3);
        p.Tube(-8f, t + 19f, -6f, -8f, t + 7f, -6f, 0.08f, 0.08f, steel, 3);
        Funnel(p, -9f, t, 8f, 1.2f, 11f, primer);
        p.Tube(0f, 0f, 0f, 0f, h * 0.5f, 0f, 2f, 2f, foil, 9); // the lift
        p.Solid(0f, 0f, 0f, 3.6f, h * 0.5f, 3.6f);
        p.Solid(0f, t, 3.4f, 13f, 5f, 12f);
    }

    // The first hull laid down here, never launched: it is the town hall now.
    void GreatBerth(Pen p)
    {
        float y = 14f;
        for (int j = 0; j < 4; j++) // cradle
            for (int s = -1; s <= 1; s += 2)
            {
                float z = (j - 1.5f) * 9.4f;
                p.Push(s * 11f, 0f, z, 2.4f, y, 3.2f, -s * 5f, 0f, steel, 0.75f);
                p.Box(s * 11f, 0f, z, 4f, 1f, 4.4f, navy, 0.85f);
                p.SolidLean(s * 11f, 0f, z, s * 6f, y, z, 2.6f, 3.2f, 3);
                p.Box(s * 6.4f, y - 1f, z, 1f, 7f, 2.4f, hazard, 0.7f);
            }
        for (int j = 0; j < 4; j++) p.Beam(0f, 6f, (j - 1.5f) * 9.4f, 17f, 1f, 1.2f, steel);
        // Red below the waterline, grey above, bow over the avenue.
        p.Hull(0f, y + 5f, 0f, 180f, 18, primer, -19f, 0.8f, 1f, 3.4f, -17f, 4.6f, 4f, 2f, -10f, 7f, 6.4f, 0f, 2f, 7.2f, 6.6f, 0f, 11f, 5.2f, 5.6f, 0.8f, 17f, 2.4f, 4.4f, 2.4f, 21f, 0.2f, 2.4f, 5.4f);
        p.Hull(0f, y + 8f, 0f, 180f, 18, walls[0], -20f, 3f, 1.6f, 1.4f, -18f, 6f, 3.4f, 0.4f, -10f, 7.7f, 4.4f, 0f, 2f, 7.9f, 4.5f, 0f, 12f, 5.4f, 4f, 0.8f, 19f, 2f, 3f, 2.4f, 23.5f, 0.1f, 1f, 5f);
        for (int s = -1; s <= 1; s += 2)
            for (int j = 0; j < 9; j++) p.Port(s * (7.7f - Mathf.Abs(j - 4.6f) * 0.12f), y + 8.6f, (j - 4f) * 2.7f, -s * 90f, 0.62f, steel, lamp);
        p.Box(0f, y + 11.6f, 1f, 11f, 1f, 27f, snow, 0.95f);
        float t = y + 12.4f; // castle
        for (int i = 0; i < 4; i++)
        {
            float w = 13.6f - i * 2.2f, d = 11f - i * 1.7f;
            p.Push(0f, t, 4f + i * 0.4f, w, 3.6f, d, 0f, -0.4f, i % 2 == 0 ? walls[2] : walls[0], 1.03f);
            p.Panes(0f, t + 0.6f, 3.7f + i * 0.4f, w + 0.4f, 2.6f, d + 0.3f, 1, 9 - i, i == 3 ? ice : lamp, dark, 0.95f);
            p.Box(0f, t + 3.6f, 3.6f + i * 0.4f, w + 1.4f, 0.4f, d + 1.2f, i == 3 ? snow : steel);
            t += 4f;
        }
        Funnel(p, 0f, y + 12f, 11.4f, 2.6f, 15f, primer);
        Funnel(p, 0f, y + 12f, 16f, 2f, 11f, primer);
        RadarMast(p, 0f, t, 4f, 13f);
        for (int s = -1; s <= 1; s += 2) // hammerheads either side
        {
            p.Lattice(s * 17f, 0f, 4f, 4.4f, 3.4f, 33f, 5, 0.34f, hazard);
            p.Beam(s * 14f, 33f, 4f, 21f, 2.2f, 2.6f, hazard);
            p.Beam(s * 22f, 30.6f, 4f, 3.6f, 3f, 3.4f, steel);
            p.Box(s * 17f, 35.2f, 4f, 3f, 3f, 3f, walls[1]);
            p.Tube(s * 6f, 33f, 4f, s * 6f, 30f, 4f, 0.12f, 0.12f, steel, 3);
            p.Solid(s * 17f, 0f, 4f, 4.2f, 33f, 4.2f);
            p.Solid(s * 14f, 33f, 4f, 21f, 3f, 3f);
        }
        p.Slab(0f, y * 0.5f + 1.5f, 12f, -48f, 180f, 0f, 3f, 0.4f, 22f, steel); // gangway up the stern
        p.Solid(0f, y - 1f, 0f, 13.6f, 13.4f, 36f);
        p.Solid(0f, y + 12.4f, 4f, 12f, 16f, 11f);
        p.Solid(0f, y + 12f, 13.6f, 5f, 14f, 9f);
    }

    // ── The street ───────────────────────────────────────────────────────────

    public override void Lamp(Pen p) // a bulkhead light on bent pipe, over a snow stake
    {
        p.Tube(0f, 0f, 0f, 0f, 5.6f, 0f, 0.2f, 0.2f, steel, 6);
        p.Tube(0f, 5.6f, 0f, 0f, 6.3f, -1.6f, 0.2f, 0.18f, steel, 6);
        p.Smooth(0f, 5.6f, -1.7f, 7, hazard, 0.35f, 0.8f, 1.1f, 0.05f);
        p.Smooth(0f, 5.4f, -1.7f, 7, lamp, 0f, 0.1f, 0.6f, 0.6f);
        p.Box(0f, 1.2f, 0f, 0.46f, 0.7f, 0.46f, hazard);
        p.Smooth(0f, 0f, 0.3f, 6, snow, 0f, 1.2f, 0.7f, 0.05f);
    }

    public override void Stall(Pen p, Color cloth) // half an escape pod, hatch up
    {
        p.Hull(0f, 1.1f, 0.2f, 90f, 10, p.Odds(0.5) ? hazard : primer, -2f, 0.3f, 0.3f, 0f, -1.7f, 0.9f, 0.9f, 0f, 1.7f, 0.9f, 0.9f, 0f, 2f, 0.3f, 0.3f, 0f);
        p.Box(0f, 1f, -0.6f, 3f, 0.14f, 1.2f, steel);
        p.Slab(0f, 2.5f, -0.6f, -18f, 0f, 0f, 3.6f, 0.16f, 1.8f, cloth);
        for (int i = -1; i <= 1; i += 2) { p.Tube(i * 1.6f, 1.2f, -0.2f, i * 1.6f, 2.5f, -0.8f, 0.06f, 0.06f, steel, 3); p.Box(i * 1.2f, 0f, 0.2f, 0.3f, 0.5f, 1.4f, steel); }
        for (int i = 0; i < 3; i++) p.Box(-1f + i, 1.14f, -0.6f, 0.45f, 0.4f, 0.45f, i == 1 ? lamp : walls[i], 0.8f);
        p.Solid(0f, 0f, 0f, 3.6f, 2.5f, 1.8f);
    }

    public override void Planter(Pen p) // a street heater, with people's gloves on it
    {
        p.Turned(0f, 0f, 0f, 9, steel, 0f, 1.1f, 0.4f, 1.1f, 0.4f, 0.8f);
        p.Smooth(0f, 0.4f, 0f, 9, hot, 0f, 0.7f, 1.2f, 0.7f);
        for (int i = 0; i < 2; i++) p.Band(0f, 0.6f + i * 0.45f, 0f, 0.95f, 0.2f, 0.2f, 7, steel);
        p.Smooth(0f, 1.6f, 0f, 9, primer, 0f, 1.05f, 0.5f, 0.7f, 0.9f, 0.25f, 3.2f, 0.25f, 3.4f, 0.05f);
        p.Solid(0f, 0f, 0f, 2f, 2.4f, 2f);
    }

    public override void Bench(Pen p) // a girder, swept clear
    {
        p.Box(0f, 0.42f, 0f, 2.6f, 0.16f, 0.8f, primer);
        p.Box(0f, 0.12f, 0f, 2.4f, 0.32f, 0.16f, primer);
        p.Box(0f, 0f, 0f, 2.6f, 0.14f, 0.7f, primer);
        p.Smooth(2.4f, 0f, 0.3f, 7, snow, 0f, 1.1f, 0.6f, 0.6f, 0.8f, 0.05f);
    }

    // The heat main goes right round town on trestles.
    public override void Edge(Pen p, float len, int i)
    {
        float y = 7f;
        p.Push(-1.6f, 0f, 0f, 0.7f, y, 0.7f, 1f, 0f, steel);
        p.Push(1.6f, 0f, 0f, 0.7f, y, 0.7f, -1f, 0f, steel);
        p.Box(0f, y - 0.4f, 0f, 3.2f, 0.6f, 5f, steel);
        p.Solid(0f, 0f, 0f, 3.6f, y, 1f);
        bool loop = i % 3 == 0;
        for (int j = -1; j <= 1; j += 2)
        {
            Color c = j < 0 ? foil : primer;
            float r = j < 0 ? 1.1f : 0.8f, z = j * 1.4f, g = len * 0.2f, up = 6f;
            if (!loop) { p.Tube(-len * 0.5f, y + 1.2f, z, len * 0.5f, y + 1.2f, z, r, r, c, 8); continue; }
            p.Tube(-len * 0.5f, y + 1.2f, z, -g, y + 1.2f, z, r, r, c, 8);
            p.Tube(g, y + 1.2f, z, len * 0.5f, y + 1.2f, z, r, r, c, 8);
            for (int s = -1; s <= 1; s += 2) p.Tube(s * g, y + 1.2f - r, z, s * g, y + 1.2f + up + r, z, r, r, c, 8);
            p.Tube(-g, y + 1.2f + up, z, g, y + 1.2f + up, z, r, r, c, 8);
        }
        p.Solid(0f, y, 0f, len, 2.4f, 4.6f);
        p.Box(0f, y + 2.2f, -1.4f, len * 0.7f, 0.25f, 1.2f, snow);
    }

    public override void Paving(Pen p, float half, float len, bool village) // duckboards, and what the plough left
    {
        if (!village) for (int i = 0; i < 4; i++) p.Box(0f, 0f, (i - 1.5f) * len * 0.25f, half * 1.5f, 0.11f, 0.5f, steel);
        for (int i = -1; i <= 1; i += 2) p.Box(i * (half + 0.7f), 0f, p.R(-3f, 3f), 1.5f, p.R(0.4f, 0.9f), len * p.R(0.4f, 0.8f), snow, 0.5f);
    }

    public override void BankShell(Pen p, Color stoneDark, Color gold)
    {
        p.Hull(0f, 7.4f, 2f, 90f, 16, walls[1], -13f, 1f, 1f, 0f, -12.4f, 5f, 4.6f, 0f, -11f, 7f, 6.5f, 0f, 11f, 7f, 6.5f, 0f, 12.4f, 5f, 4.6f, 0f, 13f, 1f, 1f, 0f);
        for (int i = -2; i <= 2; i++)
            if (i != 0) { p.Lathe(Quaternion.Euler(0f, 0f, 90f), i * 4.9f + 0.5f, 7.4f, 2f, 16, primer, true, new[] { 0f, 6.6f, 0f, 7.3f, 1f, 7.3f, 1f, 6.6f }); if (i != -1 && i != 1) p.Port(i * 3.8f, 8f, -5f, 0f, 0.9f, gold, lamp); }
        for (int i = -1; i <= 1; i += 2) { p.Box(i * 9f, 0f, 2f, 3f, 4f, 11f, steel, 0.8f); p.Box(i * 5f, 0f, -4.6f, 1f, 8f, 1f, steel); }
        p.Box(0f, 1f, -4.4f, 8.6f, 8.6f, 1.4f, stoneDark, 0.92f);
        p.Box(0f, 13.6f, 2f, 20f, 0.6f, 5f, snow, 0.8f);
        p.Box(0f, 14f, -1.6f, 16f, 5.2f, 0.6f, navy);
        for (int i = -1; i <= 1; i += 2) p.Tube(i * 7f, 12f, 0f, i * 7f, 19f, -1f, 0.25f, 0.25f, steel, 4);
    }

    public override float BankSignY => 14.8f;
    public override float BankSignZ => -2f;

    public override void GarageShell(Pen p, Color wall)
    {
        // The stern half of a hauler, doors off.
        for (int i = -1; i <= 1; i += 2) { p.Box(i * 8.5f, 0f, 0f, 1f, 6f, 15f, walls[3]); p.Push(i * 10f, 0f, -5f, 1.2f, 8f, 1.6f, -i * 1.2f, 0f, hazard, 0.8f); p.Push(i * 10f, 0f, 5f, 1.2f, 8f, 1.6f, -i * 1.2f, 0f, hazard, 0.8f); }
        p.Box(0f, 0f, 7f, 18f, 7f, 1f, walls[3]);
        p.Box(0f, 6.6f, 0f, 17.6f, 0.5f, 15f, steel);
        p.Box(0f, 7f, 0.4f, 18.8f, 2.6f, 15.4f, walls[0], 0.88f);
        p.Box(0f, 6.8f, -7.1f, 17.8f, 6.4f, 0.9f, navy, 0.86f);
        p.Box(0f, 9.6f, 0.4f, 16.5f, 1.9f, 13.5f, snow, 0.72f);
    }

    public override void SignPost(Pen p, bool tall)
    {
        p.Smooth(0f, 0f, 0f, 7, snow, 0f, 1.1f, 0.4f, 0.6f, 0.6f, 0.05f);
        p.Tube(0f, 0f, 0f, 0f, tall ? 2f : 3f, 0f, 0.22f, 0.22f, steel, 6);
        p.Box(0f, tall ? 6.3f : 4.9f, 0f, tall ? 1.2f : 3.7f, 0.25f, 0.6f, snow, 0.8f);
        p.Box(0f, tall ? 1.6f : 2.6f, 0f, tall ? 1.3f : 3.8f, 0.3f, 0.5f, hazard);
    }

    // A yard tug: all engine and fender.
    public override void Craft(Pen p)
    {
        p.Hull(0f, 0.9f, 0f, 0f, 9, primer, -2.6f, 0.9f, 0.8f, 0f, -2.2f, 1.3f, 1f, 0f, 1f, 1.4f, 1.1f, 0f, 2.6f, 0.9f, 0.8f, 0.1f, 3.3f, 0.2f, 0.3f, 0.2f);
        p.Box(0f, 1.6f, 0.6f, 1.6f, 1.1f, 1.6f, walls[2], 0.85f);
        p.Box(0f, 1.9f, 0.62f, 1.62f, 0.45f, 1.62f, ice, 0.95f);
        for (int i = -1; i <= 1; i += 2) { p.Hull(i * 1.9f, 0.7f, -0.6f, 0f, 7, hazard, -2.4f, 0.4f, 0.4f, 0f, -2f, 0.7f, 0.7f, 0f, 1.4f, 0.6f, 0.6f, 0f, 2f, 0.2f, 0.2f, 0f); p.Disc(i * 1.9f, 0.7f, -3f, 0f, 0.45f, ice, 7); }
    }
}
