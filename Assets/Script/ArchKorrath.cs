using UnityEngine;

// Korrath, the Concord's breadbasket: a wet green world that votes on things.
// Stone feet, timber frames, and over everything the great dished copper roofs
// that throw the rain clear. Whatever is flat has something growing on it.
public partial class ArchKorrath : Architecture
{
    static readonly Color copper = RGB(0.2f, 0.4f, 0.33f), old = RGB(0.36f, 0.5f, 0.39f), timber = RGB(0.36f, 0.22f, 0.13f),
                          stone = RGB(0.5f, 0.48f, 0.43f), brick = RGB(0.6f, 0.33f, 0.21f), rope = RGB(0.7f, 0.58f, 0.36f),
                          leaf = RGB(0.2f, 0.36f, 0.13f), moss = RGB(0.33f, 0.45f, 0.17f), bloom = RGB(0.8f, 0.42f, 0.4f),
                          lantern = Lit(1f, 0.74f, 0.36f), glass = Lit(0.62f, 0.86f, 0.6f, 0.35f);

    public ArchKorrath()
    {
        walls = new[] { RGB(0.86f, 0.79f, 0.63f), RGB(0.76f, 0.64f, 0.46f), RGB(0.82f, 0.82f, 0.72f), RGB(0.68f, 0.44f, 0.3f) };
        trim = timber; plaza = RGB(0.44f, 0.41f, 0.33f); lit = lantern; accent = lantern;
        paving = RGB(0.36f, 0.31f, 0.26f); kerb = RGB(0.52f, 0.49f, 0.42f);
        cloths = new[] { RGB(0.72f, 0.3f, 0.18f), rope, moss, RGB(0.2f, 0.36f, 0.46f) }; neon = new[] { Lit(1f, 0.7f, 0.3f, 0.8f), Lit(0.6f, 0.9f, 0.4f, 0.7f) };
        names = new[] { "GRANARY", "MILLRACE", "LONG ACRE", "TERN HOLLOW", "HARROWGATE", "SEVEN PONDS", "STONE RING", "FALLOW", "WETHERBY", "CORN MARKET", "THRESHER'S GREEN", "APPLEYARD", "LOWMEAD", "OXBOW", "BARLEY CROSS", "SHEPHERD'S WAIT" };

        Form cottage = F("Cottage", Grade.Solid, Cottage), market = F("Market", Grade.Solid, Market), granary = F("Granary", Grade.Solid, Granary),
             tank = F("Water tower", Grade.Solid, WaterTower), terrace = F("Terrace", Grade.Heavy, Terrace), glasshouse = F("Glasshouse", Grade.Solid, Glasshouse),
             garden = F("Garden tower", Grade.Giant, GardenTower), canopy = F("Canopy towers", Grade.Giant, CanopyTowers), belfry = F("Belfry", Grade.Giant, Belfry);
        crown = new[] { F("Nine roofs", Grade.Giant, NineRoofs), F("The orchard", Grade.Giant, Orchard) };
        hall = F("Moot hall", Grade.Giant, MootHall);
        edge = new[] { cottage, cottage, cottage, granary, tank, terrace, terrace, glasshouse, market };
        core = new[] { garden, garden, canopy, belfry, terrace, terrace };
        village = new[] { cottage, cottage, cottage, cottage, granary, tank, glasshouse, market };
    }

    // ── Roofs ────────────────────────────────────────────────────────────────

    // Four-sided and dished: shallow at the eaves, steep at the ridge.
    static void Sweep(Pen p, float x, float y, float z, float w, float d, float over, float h, Color c, float turn = 0f)
    {
        float k = (w + over * 2f) / w, W = w * k, D = d * k;
        p.Box(x, y - 0.5f, z, w, 0.9f, d, timber, k, turn);
        p.Box(x, y + 0.4f, z, W, 0.35f, D, Tone(c, 0.7f), 1.01f, turn);
        p.Box(x, y + 0.75f, z, W, h * 0.2f, D, c, 0.72f, turn);
        p.Box(x, y + 0.75f + h * 0.2f, z, W * 0.72f, h * 0.3f, D * 0.72f, c, 0.62f, turn);
        p.Box(x, y + 0.75f + h * 0.5f, z, W * 0.446f, h * 0.5f, D * 0.446f, c, 0.3f, turn);
        p.Box(x, y + 0.6f + h, z, W * 0.16f, 0.5f, D * 0.16f, timber, 1f, turn);
    }

    // The round one: a great hat on a ring of rafters.
    static void Hat(Pen p, float x, float y, float z, float r, float h, Color c, int n = 14, bool open = false)
    {
        if (open) p.Smooth(x, y - r * 0.13f, z, n, timber, 0f, 0.05f, r * 0.01f, r * 0.62f, r * 0.13f, r); // you can stand under it
        else p.Smooth(x, y - r * 0.12f, z, n, timber, 0f, r * 0.62f, r * 0.12f, r);
        p.Turned(x, y, z, n, Tone(c, 0.7f), 0f, r, 0.5f, r * 1.01f);
        p.Smooth(x, y + 0.5f, z, n, c, 0f, r * 1.01f, h * 0.1f, r * 0.8f, h * 0.26f, r * 0.55f, h * 0.5f, r * 0.31f, h * 0.78f, r * 0.13f, h, 0.05f);
        p.Smooth(x, y + h * 0.86f, z, 6, rope, 0f, r * 0.07f, h * 0.1f, r * 0.13f, h * 0.2f, r * 0.05f, h * 0.45f, 0.03f);
    }

    static void Bush(Pen p, float x, float y, float z, float r) => p.Blob(x, y + r * 0.45f, z, r, r * 0.8f, r, p.Odds(0.5) ? leaf : moss, 6, 3);

    static void Tree(Pen p, float x, float y, float z, float h)
    {
        p.Tube(x, y, z, x + h * 0.05f, y + h * 0.6f, z, h * 0.05f, h * 0.03f, timber);
        p.Blob(x, y + h * 0.72f, z, h * 0.3f, h * 0.24f, h * 0.3f, leaf, 7, 4);
        p.Blob(x + h * 0.16f, y + h * 0.56f, z + h * 0.08f, h * 0.2f, h * 0.15f, h * 0.2f, moss, 6, 3);
    }

    // Green spilling over the lip of a round terrace.
    static void Spill(Pen p, float x, float y, float z, float r, int n, float size)
    {
        float a0 = p.R(0f, 6f);
        for (int i = 0; i < n; i++)
        {
            float a = a0 + i * 6.283f / n + p.R(-0.2f, 0.2f), g = size * p.R(0.7f, 1.3f);
            p.Blob(x + Mathf.Cos(a) * r, y - g * 0.15f, z + Mathf.Sin(a) * r, g, g * p.R(0.7f, 1.15f), g, i % 3 == 0 ? moss : leaf, 6, 3);
        }
    }

    // ── Houses and yards ─────────────────────────────────────────────────────

    void Cottage(Pen p)
    {
        float w = p.R(10f, 13f), d = p.R(8f, 10f), h = p.R(4.6f, 6.4f);
        Color wall = Wall(p), roof = p.Odds(0.75) ? copper : brick;
        House(p, w, d, h, p.R(5f, 7f), wall, roof);
        if (p.Odds(0.55)) // a wing, lower and turned
        {
            var o = p.On((p.Odds(0.5) ? -1f : 1f) * w * 0.55f, 0f, d * 0.35f, 90f);
            o.Box(0f, 0f, 0f, 7.5f, h * 0.75f + 0.8f, 6f, wall);
            o.Panes(0f, 0.8f, 0f, 7.5f, h * 0.7f, 6f, 1, 2, lit, dark, 0.6f);
            Sweep(o, 0f, h * 0.75f + 0.9f, 0f, 7.5f, 6f, 1.3f, 3.8f, roof);
            o.Solid(0f, 0f, 0f, 7.5f, h + 1f, 6f);
        }
        // Porch, chimney, and a garden either side of the path.
        p.Push(0f, 3.7f, -d * 0.5f - 1.6f, 4.4f, 0.3f, 3.6f, 0f, 0f, roof);
        for (int i = -1; i <= 1; i += 2)
        {
            p.Box(i * 1.9f, 0f, -d * 0.5f - 3f, 0.35f, 3.7f, 0.35f, timber);
            p.Box(i * w * 0.36f, 0f, -d * 0.5f - 2.6f, w * 0.28f, 0.9f, 1f, leaf, 0.9f);
            if (p.Odds(0.6)) Bush(p, i * (w * 0.5f + 1.3f), 0f, p.R(-3f, 2f), p.R(0.9f, 1.5f));
        }
        p.Box(w * 0.24f, h, d * 0.2f, 1.3f, 6.2f, 1.3f, brick, 0.85f);
        p.Box(0f, 3.1f, -d * 0.5f - 1.6f, 0.4f, 0.5f, 0.4f, lantern);
        if (p.Odds(0.4)) Tree(p, -w * 0.5f - 2.4f, 0f, -d * 0.4f, p.R(7f, 10f));
    }

    void House(Pen p, float w, float d, float h, float roofH, Color wall, Color roof)
    {
        p.Box(0f, 0f, 0f, w + 1.2f, 0.8f, d + 1.2f, stone, 0.97f);
        p.Box(0f, 0.8f, 0f, w, h, d, wall);
        for (int i = 0; i < 4; i++) p.Box((i % 2 * 2 - 1) * w * 0.5f, 0.8f, (i / 2 * 2 - 1) * d * 0.5f, 0.55f, h, 0.55f, timber);
        p.Box(0f, h * 0.36f, 0f, w + 0.2f, 0.35f, d + 0.2f, timber);
        p.Panes(0f, h * 0.36f, 0f, w, h * 0.72f, d, 1, 3, lit, dark, 0.75f);
        p.Box(0f, 0.8f, -d * 0.5f, 1.7f, 2.7f, 0.3f, timber);
        Sweep(p, 0f, h + 0.9f, 0f, w, d, 1.9f, roofH, roof);
        p.Solid(0f, 0f, 0f, w, h + 0.8f, d);
        p.Solid(0f, h + 0.8f, 0f, w * 0.75f, roofH * 0.6f, d * 0.75f);
    }

    // Long roof on posts, open underneath, sacks and barrows on the flags.
    void Market(Pen p)
    {
        float w = 24f, d = 11f, h = p.R(5f, 6.2f);
        p.Box(0f, 0f, 0f, w + 1f, 0.5f, d + 1f, stone);
        for (int i = 0; i < 5; i++)
            for (int j = -1; j <= 1; j += 2)
            {
                float x = (i - 2) * w * 0.235f;
                p.Box(x, 0.5f, j * d * 0.42f, 0.6f, h, 0.6f, timber);
                p.Slab(x, h - 0.4f, j * d * 0.3f, j * -45f, 0f, 0f, 0.3f, 3.4f, 0.3f, timber);
                p.Solid(x, 0f, j * d * 0.42f, 0.8f, h, 0.8f);
            }
        p.Beam(0f, h + 0.3f, 0f, w, 0.3f, d, timber);
        Sweep(p, 0f, h + 0.9f, 0f, w, d, 1.6f, 3.4f, copper);
        p.Box(0f, h + 2.2f, 0f, w * 0.52f, 2.4f, d * 0.4f, walls[0]);
        p.Panes(0f, h + 2.2f, 0f, w * 0.52f, 2.6f, d * 0.4f, 1, 8, lit, dark, 0.9f);
        Sweep(p, 0f, h + 4.9f, 0f, w * 0.52f, d * 0.42f, 1.4f, 3.6f, copper);
        p.Solid(0f, h, 0f, w, 4f, d);
        for (int i = 0; i < 6; i++)
        {
            float x = p.R(-10f, 10f), z = p.R(-3f, 3f);
            if (i % 2 == 0) p.Smooth(x, 0.5f, z, 7, rope, 0f, 0.7f, 0.6f, 0.95f, 1.1f, 0.7f, 1.5f, 0.2f);
            else { p.Box(x, 0.5f, z, 1.6f, 1f, 1.2f, timber); p.Blob(x, 1.5f, z, 0.7f, 0.45f, 0.5f, i == 3 ? bloom : moss, 6, 3); }
        }
        for (int i = -1; i <= 1; i++) p.Box(i * 6f, h - 0.9f, 0f, 0.5f, 0.7f, 0.5f, lantern);
    }

    // Beehive domes on a staddle floor, laced with a hoist gallery.
    void Granary(Pen p)
    {
        Color wall = Wall(p);
        int n = 2 + p.rng.Next(3);
        for (int i = 0; i < n; i++)
        {
            float a = (i * 360f / n + 45f) * Mathf.Deg2Rad, x = Mathf.Cos(a) * (n == 2 ? 6f : 6.8f), z = Mathf.Sin(a) * (n == 2 ? 3f : 6.8f), h = p.R(15f, 22f), r = p.R(4.8f, 5.6f);
            p.Turned(x, 0f, z, 12, stone, 0f, r * 0.8f, 1.4f, r * 0.8f, 1.6f, r * 1.1f, 2.4f, r * 1.1f, 2.4f, r * 0.9f);
            p.Smooth(x, 2.3f, z, 12, wall, 0f, r, h * 0.45f, r * 1.02f, h * 0.66f, r * 0.92f, h * 0.82f, r * 0.68f, h * 0.94f, r * 0.34f, h, 0.1f);
            for (int j = 0; j < 3; j++) p.Band(x, 3.5f + h * 0.17f * j, z, r * 1.06f, 0.3f, 0.45f, 12, timber);
            Hat(p, x, h * 0.9f + 1.2f, z, r * 0.62f, 3.6f, copper, 10);
            p.Box(x, h * 0.7f, z - r * 0.93f, 1.5f, 2f, 0.6f, timber);
            p.Box(x, h * 0.7f + 2f, z - r * 0.95f - 0.7f, 0.35f, 0.35f, 2.2f, timber);
            p.Tube(x, h * 0.7f + 2f, z - r * 0.95f - 1.6f, x, h * 0.32f, z - r * 0.95f - 1.6f, 0.07f, 0.07f, rope, 3);
            p.Solid(x, 0f, z, r * 1.7f, h * 0.92f, r * 1.7f);
        }
        p.Box(0f, 0f, 0f, 7f, 7f, 6f, wall);
        p.Panes(0f, 1f, 0f, 7f, 6f, 6f, 1, 2, lit, dark, 0.8f);
        Sweep(p, 0f, 7f, 0f, 7f, 6f, 1.5f, 3.5f, copper);
        p.Solid(0f, 0f, 0f, 7f, 9f, 6f);
    }

    void WaterTower(Pen p)
    {
        float h = p.R(15f, 23f), r = p.R(4.6f, 5.8f);
        p.Turned(0f, 0f, 0f, 8, stone, 0f, r * 1.1f, 0.8f, r * 1.05f, 0.8f, 0.2f);
        p.Lattice(0f, 0.8f, 0f, r * 2.1f, r * 1.35f, h, 3, 0.42f, timber, p.R(0f, 90f));
        p.Tube(0f, 0.8f, 0f, 0f, h, 0f, 0.7f, 0.7f, copper, 7);
        p.Turned(0f, h, 0f, 14, timber, 0f, r * 0.4f, 0.8f, r * 1.25f, 1.3f, r * 1.25f, 1.3f, r);
        p.Smooth(0f, h + 1.3f, 0f, 14, Tone(walls[1], 0.85f), 0f, r * 0.98f, 3.4f, r * 1.08f, 6.8f, r * 0.98f);
        for (int i = 0; i < 3; i++) p.Band(0f, h + 2f + i * 2.3f, 0f, r * 1.12f, 0.3f, 0.35f, 14, copper);
        for (int i = 0; i < 8; i++) { float a = i * 0.785f; p.Box(Mathf.Cos(a) * r * 1.2f, h + 1.3f, Mathf.Sin(a) * r * 1.2f, 0.15f, 1.1f, 0.15f, timber); }
        p.Ring(Quaternion.identity, 0f, h + 2.3f, 0f, r * 1.24f, 0.12f, 0.16f, 14, timber);
        Hat(p, 0f, h + 8.3f, 0f, r * 1.35f, 5.5f, copper);
        p.Box(0f, h - 1.4f, 0f, 0.6f, 0.8f, 0.6f, lantern);
        for (int i = 0; i < 4; i++) { float a = (i * 90f + 45f) * Mathf.Deg2Rad; p.Solid(Mathf.Cos(a) * r * 0.95f, 0f, Mathf.Sin(a) * r * 0.95f, 1.6f, h, 1.6f); }
        p.Solid(0f, h, 0f, r * 1.9f, 12f, r * 1.9f);
        if (p.Odds(0.5)) Tree(p, r + 3f, 0f, 2f, 9f);
    }

    // Rows of vaulted glass, lit from inside, with the vegetables showing.
    void Glasshouse(Pen p)
    {
        int rows = 2 + p.rng.Next(2);
        float len = p.R(18f, 24f), r = 4.2f;
        for (int i = 0; i < rows; i++)
        {
            float x = (i - (rows - 1) * 0.5f) * 9f;
            p.Box(x, 0f, 0f, r * 2f + 0.6f, 1.6f, len + 0.8f, brick);
            p.Hull(x, 1.6f, 0f, 0f, 12, glass, -len * 0.5f, 0.1f, 0.1f, 0f, -len * 0.495f, r, r * 0.99f, 0f, len * 0.495f, r, r * 0.99f, 0f, len * 0.5f, 0.1f, 0.1f, 0f);
            for (int j = 0; j <= 4; j++) p.Hoop(x, 1.6f, len * (j / 4f - 0.5f), 0f, r * 1.02f, 0.16f, 6, old);
            p.Box(x, 1.5f + r, 0f, 1.1f, 0.7f, len, old, 0.7f);
            p.Box(x, 1.6f, -len * 0.5f, 1.8f, 2.6f, 0.4f, timber);
            for (int j = 0; j < 3; j++) Bush(p, x, 1.7f, len * (j / 3f - 0.33f), 1.8f);
            p.Solid(x, 0f, 0f, r * 1.9f, r + 0.9f, len);
        }
        p.Tube(-rows * 4.5f - 0.6f, 0f, len * 0.3f, -rows * 4.5f - 0.6f, 6f, len * 0.3f, 1.3f, 1.3f, timber, 8);
        Hat(p, -rows * 4.5f - 0.6f, 6f, len * 0.3f, 2f, 1.8f, copper, 8);
    }

    // ── Town houses ──────────────────────────────────────────────────────────

    // Steps back floor by floor like a hillside, every step a garden, with a
    // shady arcade along the street.
    void Terrace(Pen p)
    {
        Color wall = Wall(p);
        int floors = 4 + p.rng.Next(3);
        float w = p.R(20f, 25f), d = 17f, y = 0f, side = p.Odds(0.5) ? 1f : -1f, x = 0f, z = 0f;
        p.Box(0f, 0f, 0f, w + 1f, 0.6f, d + 1f, stone);
        for (int i = 0; i < floors; i++)
        {
            float h = i == 0 ? 6f : 4.8f;
            if (i == 0)
            {
                p.Box(x, 0.6f, 1.6f, w, h - 0.6f, d - 3.2f, wall);
                p.Panes(x, 1f, 1.6f, w, h - 1.4f, d - 3.2f, 1, 5, lit, dark, 0.8f);
                for (int j = 0; j < 6; j++) p.Box((j - 2.5f) * w * 0.186f, 0.6f, -d * 0.5f + 0.7f, 0.9f, h - 0.6f, 0.9f, stone, 0.85f);
                for (int j = 0; j < 5; j++) p.Arch((j - 2f) * w * 0.186f, h - 2.4f, -d * 0.5f + 0.7f, 0f, w * 0.085f, 0.5f, 0.9f, 3, stone);
                p.Door(-d * 0.5f + 3.2f, timber, dark, lantern);
            }
            else
            {
                p.Box(x, y, z, w, h, d, wall);
                p.Panes(x, y, z, w, h, d, 1, Mathf.Max(3, (int)(w / 3.6f)), lit, dark, 0.65f);
                for (int j = -1; j <= 1; j += 2) p.Box(x + j * w * 0.5f, y, z - d * 0.5f, 0.6f, h, 0.6f, timber);
            }
            p.Solid(x, y, z, w, h + 0.9f, d);
            y += h;
            p.Box(x, y, z, w + 1.8f, 0.6f, d + 1.8f, timber);
            // The next floor stands back from the front and one side.
            float w1 = w * p.R(0.76f, 0.86f), d1 = d * 0.86f, x1 = x + side * (w - w1) * 0.5f, z1 = z + (d - d1) * 0.5f;
            if (i < floors - 1)
            {
                p.Box(x, y + 0.6f, z - d * 0.5f - 0.3f, w + 1.2f, 0.8f, 1f, leaf, 0.92f);
                p.Box(x - side * (w * 0.5f + 0.3f), y + 0.6f, z, 1f, 0.8f, d + 1.2f, moss, 0.92f);
                for (int j = 0; j < 2; j++) Bush(p, x + (j - p.R(0f, 1f)) * w * 0.5f, y - 0.2f, z - d * 0.5f - 0.6f, p.R(1f, 1.7f));
                if (i % 2 == 0) Tree(p, x - side * (w * 0.5f - 1.6f), y + 0.6f, z - d * 0.25f, p.R(4.5f, 6.5f));
            }
            y += 0.6f;
            if (i == floors - 1) { Sweep(p, x, y + 0.2f, z, w, d, 2.2f, p.R(4.5f, 6.5f), copper); p.Solid(x, y, z, w * 0.8f, 3.5f, d * 0.8f); }
            w = w1; d = d1; x = x1; z = z1;
        }
    }

    // ── Downtown ─────────────────────────────────────────────────────────────

    // Round floors turning about a trunk of glass, each one an orchard.
    void GardenTower(Pen p)
    {
        Color wall = Wall(p);
        int floors = 6 + p.rng.Next(3);
        float y = 5.5f, r = 12.5f, turn = p.R(0f, 6f);
        p.Turned(0f, 0f, 0f, 14, stone, 0f, r * 1.05f, 1.2f, r, 1.2f, r * 0.7f);
        p.Smooth(0f, 1f, 0f, 14, wall, 0f, r * 0.72f, y, r * 0.78f);
        p.PaneRing(0f, 3.4f, 0f, r * 0.76f, 14, 2.2f, 3f, lit, dark, 0.9f);
        for (int i = 0; i < 8; i++) { float a = i * 0.785f; p.Tube(Mathf.Cos(a) * r * 0.92f, 1f, Mathf.Sin(a) * r * 0.92f, Mathf.Cos(a) * r * 0.86f, y, Mathf.Sin(a) * r * 0.86f, 0.5f, 0.9f, timber); }
        p.Solid(0f, 0f, 0f, r * 1.5f, y, r * 1.5f);
        p.Solid(0f, 0f, 0f, r * 1.5f, y, r * 1.5f, 45f);
        for (int i = 0; i < floors; i++)
        {
            float h = i == floors - 1 ? 6.5f : p.R(6.4f, 7.4f), off = i == 0 ? 0f : r * 0.13f, x = Mathf.Cos(turn) * off, z = Mathf.Sin(turn) * off;
            p.Smooth(x, y - 0.9f, z, 14, timber, 0f, r * 0.62f, 1f, r);
            p.Turned(x, y, z, 14, walls[0], 0.1f, r, 1f, r * 1.03f, 1f, r * 0.7f);
            Spill(p, x, y + 1.1f, z, r * 0.93f, 4, r * 0.19f);
            if (i % 2 == 1) Tree(p, x + Mathf.Cos(turn) * r * 0.82f, y + 1f, z + Mathf.Sin(turn) * r * 0.82f, 5.5f);
            p.Smooth(0f, y + 1f, 0f, 14, wall, 0f, r * 0.68f, h - 1f, r * 0.64f);
            p.PaneRing(0f, y + h * 0.42f, 0f, r * 0.675f, 14, r * 0.17f, 2f, lit, dark, 0.7f);
            p.PaneRing(0f, y + h * 0.78f, 0f, r * 0.655f, 14, r * 0.17f, 1.3f, lit, dark, 0.7f);
            p.Solid(x, y, z, r * 1.7f, 1.6f, r * 1.7f);
            p.Solid(0f, y, 0f, r * 1.2f, h, r * 1.2f);
            y += h;
            r *= 0.9f;
            turn += 2.1f;
        }
        Hat(p, 0f, y, 0f, r * 1.25f, r * 1.5f, copper, 16);
        p.Solid(0f, y, 0f, r * 1.4f, r * 0.6f, r * 1.4f);
    }

    // Two or three trunks under broad leaf roofs, laced by planted bridges.
    void CanopyTowers(Pen p)
    {
        Color wall = Wall(p);
        int n = 2 + p.rng.Next(2);
        var hs = new float[n]; var xs = new float[n]; var zs = new float[n];
        for (int i = 0; i < n; i++)
        {
            float a = (n == 2 ? i * 180f : i * 120f + 90f) * Mathf.Deg2Rad;
            xs[i] = Mathf.Cos(a) * 8.6f; zs[i] = Mathf.Sin(a) * 8.6f; hs[i] = p.R(30f, 40f) + i * 7f;
            float x = xs[i], z = zs[i], h = hs[i], r = 4.4f;
            p.Smooth(x, 0f, z, 12, stone, 0f, r * 1.7f, 2f, r * 1.25f, 5f, r);
            p.Smooth(x, 5f, z, 12, wall, 0f, r, h * 0.5f, r * 0.86f, h - 5f, r * 1.02f);
            for (float y = 7.5f; y < h - 4f; y += 5f) p.PaneRing(x, y, z, r * 0.98f, 8, 1.3f, 2.6f, lit, dark, 0.7f);
            for (int j = 0; j < 6; j++) { float b = j * 1.047f; p.Tube(x + Mathf.Cos(b) * r, h - 7f, z + Mathf.Sin(b) * r, x + Mathf.Cos(b) * r * 2.1f, h + 0.8f, z + Mathf.Sin(b) * r * 2.1f, 0.4f, 0.25f, timber, 4); }
            Hat(p, x, h + 1f, z, r * 2.35f, r * 1.5f, i % 2 == 0 ? copper : old, 16);
            p.Ring(x, h * 0.62f, z, r * 1.5f, r * 0.7f, 0.8f, 12, timber);
            Spill(p, x, h * 0.62f + 0.9f, z, r * 1.4f, 5, 1.1f);
            p.Solid(x, 0f, z, r * 2.3f, 4f, r * 2.3f);
            p.Solid(x, 4f, z, r * 1.75f, h - 4f, r * 1.75f);
            p.Solid(x, h, z, r * 3.3f, r * 0.8f, r * 3.3f);
        }
        for (int i = 0; i < (n == 2 ? 1 : 3); i++) // the bridges, at two heights
            for (int j = 0; j < 2; j++)
            {
                int o = (i + 1) % n;
                float y = Mathf.Min(hs[i], hs[o]) * (0.36f + 0.34f * j), mx = (xs[i] + xs[o]) * 0.5f, mz = (zs[i] + zs[o]) * 0.5f, dx = xs[o] - xs[i], dz = zs[o] - zs[i];
                float len = Mathf.Sqrt(dx * dx + dz * dz) - 7.4f, turn = -Mathf.Atan2(dz, dx) * Mathf.Rad2Deg;
                var b = p.On(mx, y, mz, turn);
                b.Box(0f, 0f, 0f, len, 0.6f, 3.4f, timber);
                b.Slab(0f, -0.3f, 0f, 0f, 0f, 0f, len * 0.7f, 0.7f, 1.4f, timber);
                b.Box(0f, 0.6f, -1.4f, len, 1f, 0.5f, leaf);
                b.Box(0f, 0.6f, 1.4f, len, 1f, 0.5f, moss);
                b.Box(0f, 3.4f, 0f, len, 0.3f, 3.8f, copper, 0.8f);
                b.Solid(0f, 0f, 0f, len, 3.8f, 3.6f);
            }
        p.Door(-8.6f * (n == 3 ? 0.5f : 0f) - 5.6f, timber, dark, lantern, 2.2f, n == 2 ? xs[0] : xs[1]);
    }

    // The ward tower: oak and glass with a deck hung off each side in turn, one
    // skirt of copper to keep the rain off the market, and the bell on top.
    void Belfry(Pen p)
    {
        Color wall = Wall(p);
        float w = 13.5f, h = p.R(36f, 46f), y = 7f;
        p.Box(0f, 0f, 0f, w + 6f, 0.9f, w + 6f, stone, 0.96f);
        p.Box(0f, 0.9f, 0f, w + 0.6f, y, w + 0.6f, stone);
        for (int i = 0; i < 4; i++)
        {
            var o = p.On(0f, 0f, 0f, i * 90f);
            for (int j = -1; j <= 1; j++) o.Tube(j * 6.4f, 0.9f, -w * 0.5f - 2.3f, j * 6.4f, y, -w * 0.5f - 2.3f, 0.5f, 0.42f, timber, 6);
            o.Box(0f, 1.2f, -w * 0.5f - 0.3f, 6f, 4.6f, 0.4f, i == 0 ? timber : lantern);
        }
        p.Door(-w * 0.5f - 0.6f, timber, dark, lantern);
        Sweep(p, 0f, y + 0.9f, 0f, w, w, 4.4f, 6.5f, copper);
        p.Solid(0f, 0f, 0f, w, y + 3f, w);
        p.Solid(0f, y, 0f, w + 6f, 2.4f, w + 6f);
        // The shaft: posts, rails, and light between them.
        float w1 = w * 0.74f;
        p.Box(0f, y, 0f, w1, h, w1, wall, 0.9f);
        int bays = Mathf.RoundToInt((h - 5f) / 6.6f);
        p.Panes(0f, y + 4.6f, 0f, w1 * 0.97f, h - 5f, w1 * 0.97f, bays * 2, 4, lit, dark, 0.72f);
        for (int i = 0; i < 4; i++)
        {
            float sx = i % 2 * 2 - 1, sz = i / 2 * 2 - 1;
            p.Push(sx * w1 * 0.5f, y, sz * w1 * 0.5f, 1.2f, h, 1.2f, -sx * w1 * 0.05f, -sz * w1 * 0.05f, timber);
        }
        float turn = p.N(0, 3) * 90f;
        for (int i = 0; i < bays; i++)
        {
            float yy = y + 5f + i * 6.6f;
            p.Box(0f, yy, 0f, w1 + 0.5f, 0.5f, w1 + 0.5f, timber);
            if (i == 0) continue;
            var o = p.On(0f, yy, 0f, turn + i * 90f); // a deck, and what grows on it
            o.Slab(0f, 0f, -w1 * 0.5f - 2f, 0f, 0f, 0f, w1 * 0.94f, 0.6f, 4.6f, timber);
            for (int j = -1; j <= 1; j += 2) o.Tube(j * w1 * 0.36f, -3f, -w1 * 0.5f, j * w1 * 0.36f, -0.2f, -w1 * 0.5f - 3.4f, 0.3f, 0.3f, timber, 4);
            o.Box(0f, 0.3f, -w1 * 0.5f - 3.9f, w1 * 0.9f, 0.9f, 0.8f, leaf, 0.92f);
            Bush(o, w1 * 0.36f, 0.3f, -w1 * 0.5f - 2.4f, 1.5f);
            Bush(o, -w1 * 0.3f, -0.2f, -w1 * 0.5f - 4f, 1.2f);
            o.Solid(0f, -0.3f, -w1 * 0.5f - 2f, w1 * 0.94f, 1.6f, 4.6f);
        }
        y += h;
        p.Solid(0f, 0f, 0f, w1, y, w1);
        p.Box(0f, y, 0f, w1 * 0.9f, 0.9f, w1 * 0.9f, timber, 1.35f);
        for (int j = 0; j < 4; j++) p.Tube((j % 2 * 2 - 1) * w1 * 0.5f, y + 0.9f, (j / 2 * 2 - 1) * w1 * 0.5f, (j % 2 * 2 - 1) * w1 * 0.42f, y + 8f, (j / 2 * 2 - 1) * w1 * 0.42f, 0.45f, 0.4f, timber);
        p.Smooth(0f, y + 2.6f, 0f, 12, rope, 0f, 2.4f, 0.6f, 1.95f, 2.6f, 1.4f, 3.9f, 0.7f, 4.4f, 0.05f);
        Hat(p, 0f, y + 8.4f, 0f, w1 * 0.98f, 10f, copper, 16, true);
        p.Solid(0f, y, 0f, w1 * 1.2f, 10f, w1 * 1.2f);
    }

    // Where the Concord meets: anyone may walk in under the eaves. A ring of
    // oaks for pillars, two great hats, and the lantern that says it is sitting.
    void MootHall(Pen p)
    {
        for (int i = 0; i < 3; i++) p.Turned(0f, i * 0.55f, 0f, 24, stone, 0f, 19.5f - i, 0.55f, 19.5f - i, 0.55f, 10f);
        p.Smooth(0f, 1.6f, 0f, 20, walls[0], 0f, 12.2f, 8.4f, 12.2f);
        p.PaneRing(0f, 5.2f, 0f, 12.2f, 20, 2.2f, 5f, lit, dark, 0.95f);
        for (int i = 0; i < 16; i++)
        {
            float a = i * 0.3927f, c = Mathf.Cos(a), n = Mathf.Sin(a);
            p.Tube(c * 15.6f, 1.6f, n * 15.6f, c * 15.4f, 8f, n * 15.4f, 0.55f, 0.42f, timber, 6);
            p.Tube(c * 15.4f, 6.6f, n * 15.4f, c * 18.6f, 9.6f, n * 18.6f, 0.28f, 0.28f, timber, 4);
        }
        Hat(p, 0f, 9.8f, 0f, 20f, 9f, copper, 24);
        p.Smooth(0f, 12f, 0f, 18, walls[0], 0f, 9.4f, 5f, 9f);
        p.PaneRing(0f, 15.2f, 0f, 9.15f, 18, 1.9f, 2.4f, lit, dark, 0.95f);
        Spill(p, 0f, 13f, 0f, 11.6f, 12, 1.2f);
        Hat(p, 0f, 17.6f, 0f, 13.6f, 9.5f, old, 20);
        // The lantern.
        p.Smooth(0f, 19f, 0f, 12, walls[1], 0f, 4.6f, 12f, 3.6f);
        for (int i = 0; i < 6; i++) { float a = i * 1.047f; p.Tube(Mathf.Cos(a) * 3.7f, 30f, Mathf.Sin(a) * 3.7f, Mathf.Cos(a) * 3.4f, 36f, Mathf.Sin(a) * 3.4f, 0.3f, 0.3f, timber); }
        p.Smooth(0f, 31f, 0f, 10, lantern, 0f, 0.4f, 1.2f, 2f, 3f, 2.1f, 4.4f, 0.4f);
        p.Ring(0f, 30f, 0f, 5f, 1.8f, 0.7f, 12, timber);
        Hat(p, 0f, 36f, 0f, 6.4f, 8f, copper, 14, true);
        for (int i = 0; i < 4; i++) // porches down the four avenues
        {
            var o = p.On(0f, 0f, 0f, i * 90f - p.yaw);
            for (int j = -1; j <= 1; j += 2) o.Box(j * 3.2f, 0f, -21f, 1f, 7.4f, 1f, timber);
            o.Beam(0f, 7.2f, -19.4f, 7f, 0.3f, 6f, timber);
            Sweep(o, 0f, 7.8f, -19.4f, 7f, 6f, 1.4f, 4f, old);
            o.Box(0f, 6f, -21f, 0.9f, 1.2f, 0.9f, lantern);
        }
        p.Solid(0f, 0f, 0f, 22f, 10f, 22f);
        p.Solid(0f, 0f, 0f, 22f, 10f, 22f, 45f);
        p.Solid(0f, 9.4f, 0f, 27f, 2.5f, 27f);
        p.Solid(0f, 11f, 0f, 17f, 13f, 17f);
        p.Solid(0f, 24f, 0f, 7f, 17f, 7f);
    }

    // ── The street ───────────────────────────────────────────────────────────

    public override void Lamp(Pen p) // a crook with a paper lantern on it
    {
        p.Tube(0f, 0f, 0f, 0f, 5f, 0f, 0.22f, 0.14f, timber);
        p.Tube(0f, 5f, 0f, 0f, 6.1f, -0.9f, 0.13f, 0.1f, timber, 4);
        p.Tube(0f, 6.1f, -0.9f, 0f, 6f, -1.9f, 0.1f, 0.08f, timber, 4);
        p.Smooth(0f, 4.5f, -1.8f, 8, lantern, 0f, 0.2f, 0.35f, 0.55f, 0.9f, 0.55f, 1.25f, 0.15f);
        p.Smooth(0f, 5.65f, -1.8f, 8, copper, 0f, 0.85f, 0.45f, 0.06f);
    }

    public override void Stall(Pen p, Color cloth)
    {
        p.Box(0f, 0f, 0f, 3f, 0.95f, 1.1f, timber, 0.96f);
        for (int i = -1; i <= 1; i += 2) p.Box(i * 1.5f, 0f, 0.5f, 0.14f, 2.6f, 0.14f, timber);
        p.Slab(0f, 2.75f, -0.2f, 14f, 0f, 0f, 3.9f, 0.12f, 2.6f, cloth);
        for (int i = 0; i < 4; i++) p.Blob(-1.1f + i * 0.74f, 1.1f, 0f, 0.34f, 0.26f, 0.4f, i == 1 ? bloom : i == 2 ? rope : moss, 6, 3);
        p.Box(1.2f, 2f, -1.1f, 0.3f, 0.4f, 0.3f, lantern);
        p.Solid(0f, 0f, 0f, 3.2f, 2.5f, 1.6f);
    }

    public override void Planter(Pen p)
    {
        p.Turned(0f, 0f, 0f, 8, stone, 0f, 1.15f, 0.7f, 1.35f, 0.7f, 0.2f);
        Tree(p, 0f, 0.5f, 0f, p.R(5f, 7f));
        p.Solid(0f, 0f, 0f, 2f, 3f, 2f);
    }

    public override void Bench(Pen p)
    {
        p.Box(0f, 0.42f, 0f, 2.8f, 0.14f, 0.7f, walls[1]);
        p.Slab(0f, 0.95f, 0.4f, -12f, 0f, 0f, 2.8f, 0.5f, 0.1f, walls[1]);
        for (int i = -1; i <= 1; i += 2) { p.Box(i * 1.1f, 0f, 0f, 0.18f, 0.42f, 0.6f, timber); p.Box(i * 2.1f, 0f, 0f, 0.9f, 0.8f, 0.9f, leaf, 0.9f); }
    }

    // The old aqueduct still waters the market gardens.
    public override void Edge(Pen p, float len, int i)
    {
        for (int j = -1; j <= 1; j += 2)
        {
            p.Box(j * len * 0.25f, 0f, 0f, 1.9f, 10.5f, 2.6f, stone, 0.78f);
            p.Solid(j * len * 0.25f, 0f, 0f, 1.7f, 10f, 2.4f);
        }
        p.Arch(0f, 10f, 0f, 0f, len * 0.25f, 1f, 2.2f, 5, stone);
        p.Beam(0f, 10f + len * 0.25f, 0f, len, 1.5f, 3f, walls[2]);
        p.Box(0f, 11.5f + len * 0.25f, 0f, len, 0.2f, 2f, Lit(0.3f, 0.5f, 0.55f, 0.15f));
        if (i % 2 == 0) Bush(p, len * 0.25f, 10.6f + len * 0.25f, -1.2f, 1.7f);
        p.Solid(0f, 10f + len * 0.2f, 0f, len, 3f, 3f);
    }

    public override void Paving(Pen p, float half, float len, bool village)
    {
        if (village) return;
        for (int i = -1; i <= 1; i += 2) p.Box(i * half * 0.62f, 0f, 0f, 0.7f, 0.12f, len, kerb); // cart stones
        for (int i = 0; i < 3; i++) p.Box(0f, 0f, (i - 1) * len / 3f, 1.1f, 0.13f, 1.1f, i == 1 ? copper : brick, 1f, 45f);
    }

    public override void BankShell(Pen p, Color stoneDark, Color gold)
    {
        p.Box(0f, 1f, 2f, 22f, 11f, 14f, walls[0]);
        p.Panes(0f, 3f, 2.2f, 22f, 9f, 14f, 1, 6, lit, dark, 0.8f);
        for (int i = -2; i <= 2; i++)
            if (i != 0) { p.Tube(i * 5f, 1f, -6.2f, i * 5f, 11f, -6.2f, 0.9f, 0.7f, timber, 8); p.Ring(i * 5f, 9.6f, -6.2f, 1.2f, 0.6f, 0.6f, 8, gold); }
        p.Box(0f, 1f, -5f, 8f, 8.4f, 0.4f, stoneDark);
        Sweep(p, 0f, 12.6f, 2f, 22f, 14f, 2.4f, 7f, copper);
        p.Box(0f, 14f, -4.4f, 15.5f, 5f, 0.6f, timber);
    }

    public override float BankSignY => 14.7f;
    public override float BankSignZ => -4.8f;

    public override void GarageShell(Pen p, Color wall)
    {
        for (int i = -1; i <= 1; i += 2)
        {
            p.Box(i * 8.5f, 0f, 0f, 1f, 7f, 15f, walls[1]);
            p.Box(i * 8.5f, 0f, -7.2f, 1.4f, 7.2f, 1.2f, timber);
            p.Box(i * 10.4f, 0f, 1f, 1.6f, 1.4f, 8f, leaf, 0.85f);
        }
        p.Box(0f, 0f, 7f, 18f, 7f, 1f, walls[1]);
        p.Box(0f, 6.4f, 0f, 17f, 0.4f, 14f, timber);
        Sweep(p, 0f, 7.6f, 0f, 18f, 15f, 1.8f, 5.5f, copper);
    }

    public override void SignPost(Pen p, bool tall)
    {
        p.Box(0f, 0f, 0f, 0.8f, 0.5f, 0.8f, stone, 0.8f);
        for (int i = -1; i <= 1; i += 2) p.Box(i * (tall ? 0.6f : 1.8f), 0.4f, 0f, 0.18f, tall ? 6.2f : 4.8f, 0.18f, timber);
        p.Box(0f, tall ? 6.5f : 5f, 0f, tall ? 2f : 4.6f, 0.5f, 1.2f, copper, 0.7f);
    }

    // A grain barge: tubby, open-topped, with an awning.
    public override void Craft(Pen p)
    {
        p.Hull(0f, 0.8f, 0f, 0f, 8, walls[1], -3.4f, 1.2f, 0.7f, 0.2f, -2.8f, 1.7f, 1f, 0f, 1.4f, 1.6f, 0.95f, 0f, 3.4f, 0.4f, 0.4f, 0.5f);
        p.Box(0f, 1.3f, -0.8f, 2.6f, 0.7f, 3.4f, rope, 0.8f);
        p.Box(0f, 2.3f, 0.9f, 2.6f, 0.3f, 2.4f, copper, 0.7f);
        for (int i = -1; i <= 1; i += 2) { p.Smooth(i * 2.2f, 0.2f, -1.6f, 8, copper, 0f, 0.9f, 0.5f, 1f, 0.7f, 0.5f); p.Box(i * 2.2f, 0f, -1.6f, 0.8f, 0.25f, 0.8f, lantern); }
    }
}
