using System.Collections.Generic;
using UnityEngine;

// The fleet carrier — the player's forward base, parked in open space.
// 420 m of faceted warship: a landable flight deck, two islands, an open
// hangar you can fly into, gun sponsons, seven engines, and a marked refit pad:
// settle onto the pad slowly and press E to open the shipyard without leaving
// the world. Launch and stranded respawns both put you back on the deck.
//
// Geometry contract, which gameplay depends on: the deck's top face is at
// local y=8 and stays FLAT and clear. Deck dressing above it is collider-free,
// so nothing can snag a landing; only the two islands are solid. RespawnPoint,
// PadCenter and CanRefit all measure against that plane. Keep clear: the lane
// |x| < 22, the story cast's posts (NpcData.Posts, "CARRIER"), and the menu
// camera's circle (142 m out, 58 m up).
//
// Everything static is drawn into one Skin per material: a dozen draws in all.
public class Carrier : MonoBehaviour
{
    public static Carrier Instance { get; private set; }

    public Vector3 RespawnPoint => transform.position + new Vector3(0f, 14f, -55f);
    static readonly Vector3[] abreast = { Vector3.zero, new Vector3(-15f, 0f, 0f), new Vector3(15f, 0f, 0f), new Vector3(0f, 14f, 0f) };
    public Vector3 RespawnOf(int pilot) => RespawnPoint + abreast[pilot % abreast.Length]; // friends too
    // Capital ships don't fit the deck, the pad or the yard: they lie alongside.
    public Vector3 Mooring => transform.position + new Vector3(150f, 40f, -20f);
    public Vector3 Slip => transform.position + new Vector3(150f, 40f, 140f); // and set out from here
    public Vector3 SlipOf(int pilot) => Slip + Vector3.up * (36f * pilot); // friends one above another, not one inside another
    public Vector3 PadCenter    => transform.position + new Vector3(0f, 10f, 45f);
    public Vector3 YardCenter   => transform.position + new Vector3(0f, 46f, 45f); // where ships are built

    const float Deck = 8f;

    // Hull cross-section at a station: deck edge, chine (the widest line), bilge.
    struct Frame
    {
        public float z, top, chine, chineY, bilge, bilgeY;
        public Frame(float z, float top, float chine, float chineY, float bilge, float bilgeY)
        { this.z = z; this.top = top; this.chine = chine; this.chineY = chineY; this.bilge = bilge; this.bilgeY = bilgeY; }
        public Vector3 Top(int s)   => new Vector3(top * s, 6f, z);
        public Vector3 Chine(int s) => new Vector3(chine * s, chineY, z);
        public Vector3 Bilge(int s) => new Vector3(bilge * s, bilgeY, z);
    }

    const float BayFrom = -62f, BayMid0 = -14f, BayMid1 = -6f, BayTo = 42f; // hangar mouths, port side

    static readonly Frame[] Frames =
    {
        new Frame(-196f, 21f, 24f,  -7f, 15f, -17f),
        new Frame(-170f, 26f, 31f,  -9f, 20f, -24f),
        new Frame(-110f, 28f, 34f, -10f, 22f, -28f),
        new Frame(BayFrom, 28f, 34f, -10f, 22f, -28f),
        new Frame(BayMid0, 28f, 34f, -10f, 22f, -28f),
        new Frame(BayMid1, 28f, 34f, -10f, 22f, -28f),
        new Frame(BayTo, 28f, 34f, -10f, 21f, -28f),
        new Frame( 100f, 26f, 31f, -10f, 17f, -25f),
        new Frame( 150f, 21f, 24f,  -8f, 11f, -19f),
        new Frame( 190f, 13f, 14f,  -5f,  6f, -11f),
        new Frame( 218f,  4f,  4f,  -1f,  2f,  -3f),
    };

    // Deck outline: port edge, starboard edge at each station.
    static readonly Vector3[] Outline =
    {
        new Vector3(-24f, 24f, -172f), new Vector3(-28f, 28f, -112f), new Vector3(-46f, 44f, -92f),
        new Vector3(-48f, 46f, 2f), new Vector3(-47f, 28f, 20f), new Vector3(-44f, 28f, 66f),
        new Vector3(-28f, 28f, 96f), new Vector3(-25f, 25f, 150f), new Vector3(-13f, 13f, 206f),
    };

    static readonly Color Cyan = new Color(0.3f, 0.9f, 1f);
    static readonly Color Warm = new Color(1f, 0.72f, 0.35f);

    Skin hull, dark, trim, plain, deck, track, paint, glass, warm, cyan, white, red, core;
    readonly List<Skin> skins = new List<Skin>();

    public static Carrier Create(Vector3 pos)
    {
        var go = new GameObject("Carrier");
        go.transform.position = pos;
        var c = go.AddComponent<Carrier>();
        Instance = c;

        Texture2D plate = WorldArt.PlateTex();
        c.hull  = c.Layer("Hull",  WorldArt.Surface(plate, new Color(0.4f, 0.42f, 0.46f), Color.black, 0.7f, 0.45f), 16f);
        c.plain = c.Layer("Plates", WorldArt.Surface(plate, new Color(0.31f, 0.33f, 0.37f), Color.black, 0.7f, 0.5f), 9f);
        c.dark  = c.Layer("Dark",  WorldArt.Surface(plate, new Color(0.17f, 0.18f, 0.21f), Color.black, 0.75f, 0.45f), 8f);
        c.trim  = c.Layer("Trim",  WorldArt.Surface(plate, new Color(0.52f, 0.53f, 0.56f), Color.black, 0.85f, 0.55f), 5f);
        c.deck  = c.Layer("Deck",  WorldArt.Surface(plate, new Color(0.2f, 0.21f, 0.23f), Color.black, 0.35f, 0.25f), 10f);
        c.track = c.Layer("Track", WorldArt.Surface(plate, new Color(0.09f, 0.1f, 0.11f), Color.black, 0.9f, 0.3f), 6f);
        c.paint = c.Layer("Paint", WorldArt.Surface(plate, new Color(0.8f, 0.42f, 0.13f), Color.black, 0.2f, 0.4f), 8f);
        c.glass = c.Layer("Glass", WorldArt.Surface(plate, new Color(0.06f, 0.08f, 0.1f), Cyan * 0.8f, 0.2f, 0.9f), 4f);
        c.warm  = c.Layer("Warm",  FX.Standard(Color.black, Warm * 1.2f, 0f, 0.5f), 4f);
        c.cyan  = c.Layer("Cyan",  FX.Standard(Color.black, Cyan * 1.4f, 0f, 0.5f), 4f);
        c.white = c.Layer("White", FX.Standard(Color.black, new Color(0.9f, 0.95f, 1f) * 0.5f, 0f, 0.5f), 4f);
        c.red   = c.Layer("Red",   FX.Standard(Color.black, new Color(1f, 0.4f, 0.15f) * 1.2f, 0f, 0.5f), 4f);
        c.core  = c.Layer("Core",  FX.Standard(Color.black, new Color(0.45f, 0.7f, 1f) * 2f, 0f, 0.5f), 4f);

        c.BuildHull();
        c.BuildHangar();
        c.BuildDeck();
        c.BuildIslands();
        c.BuildGuns();
        c.BuildEngines();
        c.BuildDock();
        foreach (var s in c.skins) s.Finish(go.transform);
        c.BuildLights();
        c.BuildTraffic();
        return c;
    }

    Skin Layer(string layer, Material mat, float texel)
    {
        var s = new Skin(layer, mat, texel);
        skins.Add(s);
        return s;
    }

    // ── Hull: a hard-chined shell, then the plating that gives it its size ──

    void BuildHull()
    {
        var rng = new System.Random(4207);
        for (int i = 0; i + 1 < Frames.Length; i++)
        {
            Frame a = Frames[i], b = Frames[i + 1];
            Vector3 mid = new Vector3(0f, -8f, (a.z + b.z) * 0.5f);
            for (int s = -1; s <= 1; s += 2)
            {
                bool mouth = s < 0 && (a.z == BayFrom || a.z == BayMid1);
                if (!mouth)
                {
                    hull.Quad(a.Top(s), b.Top(s), b.Chine(s), a.Chine(s), mid);
                    Plating(a.Top(s), b.Top(s), b.Chine(s), a.Chine(s), mid, rng, true);
                }
                plain.Quad(a.Chine(s), b.Chine(s), b.Bilge(s), a.Bilge(s), mid);
                Plating(a.Chine(s), b.Chine(s), b.Bilge(s), a.Bilge(s), mid, rng, false);
                // Chine rail: one bright line that draws the whole silhouette.
                trim.Beam(a.Chine(s), b.Chine(s), 1.5f, 1.1f);
                paint.Beam(a.Top(s) + Vector3.down * 1.2f, b.Top(s) + Vector3.down * 1.2f, 0.7f, 1.1f);
            }
            dark.Quad(a.Bilge(-1), b.Bilge(-1), b.Bilge(1), a.Bilge(1), mid);
            hull.Quad(a.Top(-1), b.Top(-1), b.Top(1), a.Top(1), mid);
        }
        Frame aft = Frames[0], fore = Frames[Frames.Length - 1];
        dark.Quad(aft.Top(-1), aft.Top(1), aft.Chine(1), aft.Chine(-1), Vector3.zero);
        dark.Quad(aft.Chine(-1), aft.Chine(1), aft.Bilge(1), aft.Bilge(-1), Vector3.zero);
        trim.Quad(fore.Top(-1), fore.Top(1), fore.Chine(1), fore.Chine(-1), Vector3.zero);
        trim.Quad(fore.Chine(-1), fore.Chine(1), fore.Bilge(1), fore.Bilge(-1), Vector3.zero);

        // Keel: a spine of machinery under the belly, with a sensor fin.
        dark.Box(new Vector3(0f, -30f, -40f), new Vector3(16f, 5f, 210f));
        for (int z = -136; z <= 56; z += 16)
        {
            plain.Box(new Vector3(0f, -31f, z), new Vector3(20f, 4f, 6f));
            trim.Box(new Vector3(0f, -33.4f, z), new Vector3(9f, 1.4f, 9f));
            cyan.Box(new Vector3(0f, -34.2f, z), new Vector3(1f, 0.3f, 6f));
        }
        hull.Box(new Vector3(0f, -38f, -112f), new Vector3(3f, 14f, 30f), Quaternion.identity, 0.6f);
        dark.Box(new Vector3(0f, -46f, -112f), new Vector3(8f, 2.5f, 22f));

        // Solid where it looks solid; the hangar bays are left open to fly into.
        Solid(new Vector3(0f, -8.5f, -129f), new Vector3(52f, 27f, 132f));
        Solid(new Vector3(9f, -10f, -10f), new Vector3(42f, 30f, 106f));
        Solid(new Vector3(-22.5f, -18.5f, -10f), new Vector3(21f, 15f, 106f));
        Solid(new Vector3(-22f, -3f, (BayMid0 + BayMid1) * 0.5f), new Vector3(20f, 16f, BayMid1 - BayMid0));
        Solid(new Vector3(0f, -8.5f, 74f), new Vector3(52f, 27f, 63f));
        Solid(new Vector3(0f, -6f, 128f), new Vector3(42f, 22f, 45f));
        Solid(new Vector3(0f, -3f, 170f), new Vector3(28f, 16f, 40f));
        Solid(new Vector3(0f, 1f, 203f), new Vector3(12f, 8f, 26f));
        Solid(new Vector3(0f, -30f, -40f), new Vector3(16f, 6f, 210f));
    }

    // Raised plates, vents and lit portholes over one flat of the hull.
    void Plating(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 middle, System.Random rng, bool lived)
    {
        Vector3 n = Vector3.Cross(b - a, d - a).normalized;
        if (Vector3.Dot(n, (a + c) * 0.5f - middle) < 0f) n = -n;
        float len = (b - a).magnitude, tall = (d - a).magnitude;
        int cols = Mathf.Max(1, Mathf.RoundToInt(len / 9f)), rows = Mathf.Max(1, Mathf.RoundToInt(tall / 5f));
        Quaternion q = Quaternion.LookRotation((b - a + c - d).normalized, n);
        for (int i = 0; i < cols; i++)
            for (int j = 0; j < rows; j++)
            {
                double roll = rng.NextDouble();
                float u = (i + 0.5f) / cols, w = (j + 0.5f) / rows;
                Vector3 at = Vector3.Lerp(Vector3.Lerp(a, b, u), Vector3.Lerp(d, c, u), w);
                float l = len / cols, t = Vector3.Distance(Vector3.Lerp(a, b, u), Vector3.Lerp(d, c, u)) / rows;
                float thick = 0.3f + 0.5f * (float)rng.NextDouble();
                if (roll < 0.42)
                    (roll < 0.2 ? hull : roll < 0.34 ? plain : trim).Box(at, new Vector3(t * 0.84f, thick, l * (0.6f + 0.3f * (float)rng.NextDouble())), q, 0.94f);
                else if (roll < 0.54) // a vent: dark tray, bright slats
                {
                    dark.Box(at, new Vector3(t * 0.7f, 0.5f, l * 0.6f), q);
                    for (int k = -2; k <= 2; k++)
                        trim.Box(at + q * new Vector3(0f, 0.3f, k * l * 0.11f), new Vector3(t * 0.6f, 0.3f, 0.35f), q);
                }
                else if (roll < 0.62) // pipe run
                {
                    trim.Tube(at + q * new Vector3(t * 0.2f, 0.4f, -l * 0.5f), at + q * new Vector3(t * 0.2f, 0.4f, l * 0.5f), 0.35f, 0.35f, 6);
                    dark.Tube(at + q * new Vector3(-t * 0.1f, 0.4f, -l * 0.5f), at + q * new Vector3(-t * 0.1f, 0.4f, l * 0.5f), 0.25f, 0.25f, 6);
                }
                if (!lived) continue;
                // Portholes: person-sized, so the eye can read how big she is.
                for (int k = 0; k < 4; k++)
                    if (rng.NextDouble() < 0.55)
                        (rng.NextDouble() < 0.85 ? warm : glass).Box(
                            at + q * new Vector3(t * 0.46f * (j % 2 == 0 ? 1f : -1f), 0.05f, (k - 1.5f) * l * 0.2f),
                            new Vector3(0.5f, 0.25f, 0.9f), q);
            }
    }

    // ── Hangar: two open bays through the port side, floor, ribs and craft ──

    void BuildHangar()
    {
        Bay(BayFrom, BayMid0);
        Bay(BayMid1, BayTo);
    }

    void Bay(float z0, float z1)
    {
        const float back = -12f, lip = -34f, floor = -10f, roof = 6f;
        float mid = (z0 + z1) * 0.5f;
        Vector3 room = new Vector3(-22f, -2f, mid);
        // Insides face the room: hand Quad a middle on the far side of each wall.
        dark.Quad(new Vector3(back, floor, z0), new Vector3(back, floor, z1), new Vector3(back, roof, z1), new Vector3(back, roof, z0), room + Vector3.right * 60f);
        deck.Quad(new Vector3(back, floor, z0), new Vector3(back, floor, z1), new Vector3(lip, floor, z1), new Vector3(lip, floor, z0), room + Vector3.down * 60f);
        dark.Quad(new Vector3(back, roof, z0), new Vector3(back, roof, z1), new Vector3(-28f, roof, z1), new Vector3(-28f, roof, z0), room + Vector3.up * 60f);
        for (int e = 0; e < 2; e++)
        {
            float z = e == 0 ? z0 : z1;
            plain.Quad(new Vector3(back, floor, z), new Vector3(lip, floor, z), new Vector3(-28f, roof, z), new Vector3(back, roof, z),
                       room + Vector3.forward * (e == 0 ? -80f : 80f));
            paint.Beam(new Vector3(-34.3f, floor, z), new Vector3(-28.3f, roof, z), 1.6f, 1.6f); // the door frame
        }
        paint.Beam(new Vector3(-34.4f, floor, z0), new Vector3(-34.4f, floor, z1), 1f, 0.7f);
        for (float z = z0 + 6f; z < z1 - 2f; z += 9f)
        {
            trim.Box(new Vector3(back - 0.4f, -2f, z), new Vector3(0.8f, 16f, 1f));       // ribs
            trim.Box(new Vector3(-20f, roof - 0.5f, z), new Vector3(16f, 0.9f, 0.9f));
            warm.Box(new Vector3(-20f, roof - 0.35f, z + 4.2f), new Vector3(11f, 0.3f, 0.7f)); // strip lights
            warm.Box(new Vector3(back - 0.25f, 2.6f, z + 4.4f), new Vector3(0.3f, 0.5f, 5f));
            glass.Box(new Vector3(back - 0.2f, -7.4f, z + 4.4f), new Vector3(0.3f, 2.2f, 1.3f)); // doors
        }
        for (float z = z0 + 10f; z < z1 - 6f; z += 14f)
        {
            Craft(new Vector3(-20f, floor + 1.6f, z), Quaternion.Euler(0f, -90f, 0f), 1f);
            white.Box(new Vector3(-29f, floor + 0.04f, z), new Vector3(8f, 0.06f, 0.35f));
            plain.Box(new Vector3(-14f, floor + 0.9f, z + 6f), new Vector3(2.4f, 1.8f, 2.8f)); // crates, carts
            paint.Box(new Vector3(-14.4f, floor + 0.6f, z + 8.6f), new Vector3(1.6f, 1.2f, 1.6f));
        }
        // Approach lamps along the sill, so the mouth reads from far off.
        for (float z = z0 + 2f; z < z1; z += 4f)
            cyan.Box(new Vector3(-34.6f, floor + 0.55f, z), new Vector3(0.4f, 0.3f, 1.2f));
    }

    // ── Flight deck ─────────────────────────────────────────────────────────

    void BuildDeck()
    {
        for (int i = 0; i + 1 < Outline.Length; i++)
        {
            Vector3 a = Outline[i], b = Outline[i + 1];
            Vector3 mid = new Vector3(0f, Deck - 1f, (a.z + b.z) * 0.5f);
            Vector3 pa = new Vector3(a.x, Deck, a.z), sa = new Vector3(a.y, Deck, a.z);
            Vector3 pb = new Vector3(b.x, Deck, b.z), sb = new Vector3(b.y, Deck, b.z);
            Vector3 thick = Vector3.down * 2f;
            deck.Quad(pa, pb, sb, sa, mid);
            dark.Quad(pa + thick, pb + thick, sb + thick, sa + thick, mid);
            trim.Quad(pa, pb, pb + thick, pa + thick, mid);
            trim.Quad(sa, sb, sb + thick, sa + thick, mid);
            // A glowing edge follows the whole outline; nets hang outboard of it.
            cyan.Beam(pa + new Vector3(0.9f, 0.05f, 0f), pb + new Vector3(0.9f, 0.05f, 0f), 0.4f, 0.16f);
            cyan.Beam(sa + new Vector3(-0.9f, 0.05f, 0f), sb + new Vector3(-0.9f, 0.05f, 0f), 0.4f, 0.16f);
            int n = Mathf.Max(1, (int)((b.z - a.z) / 7f));
            for (int k = 0; k < n; k++)
                for (int s = 0; s < 2; s++)
                {
                    Vector3 at = Vector3.Lerp(s == 0 ? pa : sa, s == 0 ? pb : sb, (k + 0.5f) / n);
                    track.Box(at + new Vector3(s == 0 ? -1f : 1f, -1.2f, 0f), new Vector3(2.2f, 0.2f, 5f));
                    dark.Box(at + new Vector3(s == 0 ? 2f : -2f, -3f, 0f), new Vector3(3f, 2.4f, 0.8f)); // knees under the overhang
                }
        }
        Vector3 tipP = new Vector3(-13f, Deck, 206f), tipS = new Vector3(13f, Deck, 206f), d2 = Vector3.down * 2f;
        trim.Quad(tipP, tipS, tipS + d2, tipP + d2, new Vector3(0f, 7f, 150f));
        Vector3 sternP = new Vector3(-24f, Deck, -172f), sternS = new Vector3(24f, Deck, -172f);
        trim.Quad(sternP, sternS, sternS + d2, sternP + d2, new Vector3(0f, 7f, -100f));

        Solid(new Vector3(0f, 7f, -8f), new Vector3(52f, 2f, 326f));
        Solid(new Vector3(-36f, 7f, -14f), new Vector3(20f, 2f, 160f));
        Solid(new Vector3(35f, 7f, -44f), new Vector3(20f, 2f, 100f));
        Solid(new Vector3(0f, 7f, 176f), new Vector3(30f, 2f, 56f));

        // Overhangs are carried by raked struts, not by hope.
        for (int z = -84; z <= 60; z += 12)
        {
            bool open = z > BayFrom - 2f && z < BayTo + 2f;
            if (!open) trim.Beam(new Vector3(-44f, 6f, z), new Vector3(-32f, -7f, z), 1.1f, 1.1f);
            if (z < 6) trim.Beam(new Vector3(42f, 6f, z), new Vector3(32f, -7f, z), 1.1f, 1.1f);
        }

        // Markings: launch lane, chevrons, the pad, big painted numbers.
        for (int s = -1; s <= 1; s += 2)
            cyan.Box(new Vector3(18f * s, 8.1f, 0f), new Vector3(0.9f, 0.3f, 300f));
        for (int z = -160; z <= 190; z += 10)
            if (z < 24 || z > 64) white.Box(new Vector3(0f, 8.04f, z), new Vector3(0.7f, 0.1f, 6f));
        for (int z = -70; z <= 10; z += 20)
            for (int s = -1; s <= 1; s += 2)
                cyan.Box(new Vector3(4.6f * s, 8.04f, z), new Vector3(9f, 0.1f, 0.9f), Quaternion.Euler(0f, 24f * s, 0f));
        for (int z = 80; z <= 196; z += 4) // bow: hazard ticks either side of the lane
            for (int s = -1; s <= 1; s += 2)
                paint.Box(new Vector3(Mathf.Min(17f, 17f - (z - 160) * 0.18f) * s * 0.92f, 8.03f, z), new Vector3(2.4f, 0.08f, 1.1f), Quaternion.Euler(0f, 30f * s, 0f));
        DeckNumber(new Vector3(-6.5f, 8.05f, 122f), 0);
        DeckNumber(new Vector3(6.5f, 8.05f, 122f), 7);

        track.Box(new Vector3(0f, 8.06f, 45f), new Vector3(24f, 0.14f, 30f));
        for (int sx = -1; sx <= 1; sx += 2)
            for (int sz = -1; sz <= 1; sz += 2)
            {
                cyan.Box(new Vector3(9.5f * sx, 8.16f, 45f + 14.4f * sz), new Vector3(5f, 0.1f, 0.7f));
                cyan.Box(new Vector3(11.6f * sx, 8.16f, 45f + 12f * sz), new Vector3(0.7f, 0.1f, 5f));
            }

        // Catapults, blast deflectors, arrestor gear.
        for (int s = -1; s <= 1; s += 2)
        {
            track.Box(new Vector3(8f * s, 8.05f, 126f), new Vector3(1.5f, 0.2f, 108f));
            for (int z = 76; z <= 176; z += 10) red.Box(new Vector3(8f * s, 8.17f, z), new Vector3(0.4f, 0.06f, 2f));
            trim.Box(new Vector3(8f * s, 8.22f, 76f), new Vector3(2.2f, 0.35f, 1.8f));
            trim.Box(new Vector3(8f * s, 8.6f, 67f), new Vector3(9f, 0.4f, 5f), Quaternion.Euler(-24f, 0f, 0f));
        }
        for (int z = -148; z <= -108; z += 8)
        {
            trim.Box(new Vector3(0f, 8.12f, z), new Vector3(40f, 0.14f, 0.28f));
            for (int s = -1; s <= 1; s += 2) dark.Box(new Vector3(20.5f * s, 8.3f, z), new Vector3(1.6f, 0.6f, 1.6f));
        }

        // Port apron: three lifts and the ready line. Starboard: carts and stores.
        for (int i = 0; i < 3; i++)
        {
            float z = -66f + i * 50f;
            plain.Box(new Vector3(-38f, 8.03f, z), new Vector3(14f, 0.1f, 16f));
            for (int s = -1; s <= 1; s += 2)
            {
                paint.Box(new Vector3(-38f, 8.1f, z + 8.2f * s), new Vector3(14.6f, 0.12f, 0.5f));
                paint.Box(new Vector3(-38f + 7.2f * s, 8.1f, z), new Vector3(0.5f, 0.12f, 16.4f));
            }
        }
        float[] ready = { -46f, -34f, 2f, 14f, 50f };
        foreach (float z in ready) Craft(new Vector3(-37f, 9.6f, z), Quaternion.Euler(0f, 62f, 0f), 1.1f);
        for (int i = 0; i < 7; i++)
        {
            float z = -8f + i * 1.9f;
            (i % 3 == 0 ? paint : i % 3 == 1 ? plain : trim).Box(new Vector3(36f + (i % 2) * 2.4f, 8.8f, z), new Vector3(2f, 1.6f, 1.6f));
        }
    }

    // Seven-segment numerals, read from astern.
    void DeckNumber(Vector3 at, int digit)
    {
        int[] on = { 63, 6, 91, 79, 102, 109, 125, 7, 127, 111 }; // bits a..g
        const float w = 7f, h = 6f, t = 1.4f;
        for (int b = 0; b < 7; b++)
        {
            if ((on[digit] >> b & 1) == 0) continue;
            bool flat = b == 0 || b == 3 || b == 6;
            float z = b == 0 ? h : b == 3 ? -h : b == 6 ? 0f : b == 1 || b == 5 ? h * 0.5f : -h * 0.5f;
            float x = flat ? 0f : (b == 1 || b == 2 ? 1f : -1f) * w * 0.5f;
            white.Box(at + new Vector3(x, 0f, z), flat ? new Vector3(w, 0.06f, t) : new Vector3(t, 0.06f, h));
        }
    }

    // ── Two islands: navigation forward, flight control aft ─────────────────

    void BuildIslands()
    {
        Island(-32f, 24f, 4);
        Island(-73f, 20f, 3);
        Solid(new Vector3(32f, 18f, -32f), new Vector3(13f, 20f, 23f));
        Solid(new Vector3(32f, 16f, -73f), new Vector3(13f, 16f, 19f));

        // Gantry between them.
        trim.Box(new Vector3(32f, 17f, -52f), new Vector3(3f, 0.5f, 24f));
        for (int s = -1; s <= 1; s += 2)
        {
            trim.Beam(new Vector3(32f + 1.4f * s, 19f, -64f), new Vector3(32f + 1.4f * s, 19f, -42f), 0.25f, 0.25f);
            for (int z = -62; z <= -43; z += 4) trim.Beam(new Vector3(32f + 1.4f * s, 17f, z), new Vector3(32f + 1.4f * s, 19f, z + 2), 0.2f, 0.2f);
        }

        // Fore island: bridge wings and the main mast.
        dark.Box(new Vector3(31f, 30.6f, -25f), new Vector3(17f, 4.2f, 12f), Quaternion.identity, 0.9f);
        glass.Box(new Vector3(31f, 31f, -25f), new Vector3(17.1f, 1.7f, 12.1f), Quaternion.identity, 0.97f);
        trim.Box(new Vector3(31f, 33f, -25f), new Vector3(16.6f, 0.5f, 11.8f));
        for (int k = -4; k <= 4; k++) dark.Box(new Vector3(31f + k * 1.9f, 31f, -18.9f), new Vector3(0.25f, 1.9f, 0.3f)); // mullions
        Mast(new Vector3(32f, 32f, -35f), 15f);
        var dish = Dish(new Vector3(32f, 36f, -40f), 5.5f);
        dish.AddComponent<Spinner>().degPerSec = 26f;

        // Aft island: control tower glass, twin stacks, a tracking dish.
        glass.Box(new Vector3(30f, 25.4f, -66f), new Vector3(11f, 2.2f, 7f), Quaternion.identity, 1.06f);
        dark.Box(new Vector3(30f, 27f, -66f), new Vector3(12.4f, 1f, 8.2f));
        for (int s = -1; s <= 1; s += 2)
        {
            dark.Box(new Vector3(32f + 2.8f * s, 28f, -78f), new Vector3(4f, 10f, 6f), Quaternion.Euler(-10f, 0f, 0f), 0.8f);
            red.Box(new Vector3(32f + 2.8f * s, 33f, -78.9f), new Vector3(2.6f, 0.4f, 4f), Quaternion.Euler(-10f, 0f, 0f));
        }
        Mast(new Vector3(35f, 26f, -68f), 9f);
        Dish(new Vector3(28f, 28.5f, -73f), 3f).AddComponent<Spinner>().degPerSec = -40f;
    }

    // Stepped tower: each storey a little smaller, windows on all four sides.
    void Island(float z, float len, int storeys)
    {
        var rng = new System.Random((int)(z * 31f));
        for (int i = 0; i < storeys; i++)
        {
            float w = 14f - i * 1.1f, l = len - i * 2.4f, y = Deck + i * 5.2f + 2.6f;
            (i % 2 == 0 ? hull : plain).Box(new Vector3(32f, y, z), new Vector3(w, 5.2f, l), Quaternion.identity, 0.96f);
            trim.Box(new Vector3(32f, y + 2.6f, z), new Vector3(w + 0.9f, 0.35f, l + 0.9f));   // walkway
            for (int s = -1; s <= 1; s += 2)
            {
                for (float k = -l * 0.5f + 1.4f; k < l * 0.5f - 1f; k += 1.7f)
                {
                    if (rng.NextDouble() < 0.72) (rng.NextDouble() < 0.7 ? warm : glass).Box(new Vector3(32f + s * w * 0.493f, y + 0.6f, z + k), new Vector3(0.3f, 0.8f, 0.9f));
                    if (rng.NextDouble() < 0.16) dark.Box(new Vector3(32f + s * w * 0.5f, y - 1.2f, z + k), new Vector3(0.8f, 1.6f, 1.4f));
                }
                for (float k = -w * 0.5f + 1.2f; k < w * 0.5f - 1f; k += 1.7f)
                    if (rng.NextDouble() < 0.6) warm.Box(new Vector3(32f + k, y + 0.6f, z + s * l * 0.493f), new Vector3(0.9f, 0.8f, 0.3f));
            }
        }
        // Phased-array faces, set at the corners of the second storey.
        for (int sx = -1; sx <= 1; sx += 2)
            for (int sz = -1; sz <= 1; sz += 2)
            {
                var q = Quaternion.Euler(0f, 45f * sx * sz, 0f);
                Vector3 at = new Vector3(32f + 5.9f * sx, Deck + 8f, z + sz * (len * 0.5f - 2.2f));
                plain.Box(at, new Vector3(4.6f, 4.8f, 4.6f), q);
                glass.Box(at + new Vector3(sx, 0f, sz).normalized * 2.32f, new Vector3(3.4f, 3.6f, 0.2f), Quaternion.LookRotation(new Vector3(sx, 0f, sz)));
            }
        paint.Box(new Vector3(32f, Deck + 0.5f, z), new Vector3(14.4f, 0.9f, len + 0.4f));
    }

    // Four-legged lattice with yards, whips and a lamp.
    void Mast(Vector3 foot, float tall)
    {
        for (int i = 0; i < 4; i++)
        {
            Vector3 leg = Quaternion.Euler(0f, 45f + 90f * i, 0f) * Vector3.forward, next = Quaternion.Euler(0f, 135f + 90f * i, 0f) * Vector3.forward;
            trim.Beam(foot + leg * 1.8f, foot + leg * 0.4f + Vector3.up * tall, 0.3f, 0.3f);
            for (int k = 0; k < 4; k++)
            {
                float k0 = k / 4f, k1 = (k + 1) / 4f;
                trim.Beam(foot + leg * Mathf.Lerp(1.8f, 0.4f, k0) + Vector3.up * tall * k0,
                          foot + next * Mathf.Lerp(1.8f, 0.4f, k1) + Vector3.up * tall * k1, 0.16f, 0.16f);
            }
        }
        for (int k = 0; k < 3; k++)
        {
            float y = tall * (0.55f + 0.2f * k), w = 8f - 2f * k;
            trim.Box(foot + Vector3.up * y, new Vector3(w, 0.3f, 0.3f));
            for (int s = -1; s <= 1; s += 2) trim.Box(foot + new Vector3(w * 0.5f * s, y + 1.2f, 0f), new Vector3(0.14f, 2.6f, 0.14f));
        }
        red.Box(foot + Vector3.up * (tall + 0.3f), Vector3.one * 0.6f);
    }

    GameObject Dish(Vector3 at, float radius)
    {
        dark.Tube(at + Vector3.down * 5f, at, 0.6f, 0.4f, 8);
        var g = new GameObject("Radar");
        g.transform.SetParent(transform, false);
        g.transform.localPosition = at;
        g.transform.localRotation = Quaternion.LookRotation(new Vector3(0f, 0.55f, 0.85f));
        var bowl = new Skin("Bowl", trim.Mat, 3f);
        // Both sides of a shallow cone, then a feed horn on three legs.
        for (int i = 0; i < 16; i++)
        {
            Vector3 p = Quaternion.Euler(0f, 0f, i * 22.5f) * Vector3.right, q = Quaternion.Euler(0f, 0f, i * 22.5f + 22.5f) * Vector3.right;
            Vector3 up = Vector3.forward * radius * 0.35f;
            for (int side = -1; side <= 1; side += 2)
                bowl.Quad(p * radius * 0.12f, q * radius * 0.12f, q * radius + up, p * radius + up, Vector3.forward * side * 90f);
        }
        for (int i = 0; i < 3; i++)
            bowl.Beam(Quaternion.Euler(0f, 0f, i * 120f) * Vector3.right * radius * 0.7f + Vector3.forward * radius * 0.25f, Vector3.forward * radius * 0.8f, 0.14f, 0.14f);
        bowl.Box(Vector3.forward * radius * 0.8f, Vector3.one * radius * 0.13f);
        bowl.Finish(g.transform);
        return g;
    }

    // ── Guns ────────────────────────────────────────────────────────────────

    void BuildGuns()
    {
        float[] along = { -148f, -104f, 74f, 108f, 138f };
        foreach (float z in along)
            for (int s = -1; s <= 1; s += 2)
            {
                float x = HalfWidth(z) + 3f;
                hull.Box(new Vector3((x - 3f) * s, -4f, z), new Vector3(12f, 4f, 15f), Quaternion.identity, 0.85f);
                paint.Box(new Vector3((x - 3f) * s, -2.6f, z), new Vector3(10.9f, 0.5f, 13.6f));
                Turret(new Vector3(x * s, -2f, z), Quaternion.Euler(0f, z > 0f ? 38f * s : 128f * s, 0f), 1f, 1f);
            }
        for (int z = -80; z <= 40; z += 60) Turret(new Vector3(13f, -28f, z), Quaternion.Euler(0f, 20f, 0f), 1.3f, -1f);
        // Close-in mounts tucked under the deck edge.
        for (int z = -150; z <= 150; z += 50)
            for (int s = -1; s <= 1; s += 2)
            {
                Vector3 at = new Vector3((HalfWidth(z) - 0.5f) * s, 1.5f, z);
                if (s < 0 && z > BayFrom - 3f && z < BayTo + 3f) continue;
                dark.Box(at, new Vector3(3f, 2f, 3f));
                trim.Beam(at + new Vector3(s, 0.4f, 0f), at + new Vector3(4.6f * s, 1.7f, 1.5f), 0.4f, 0.4f);
            }
    }

    void Turret(Vector3 at, Quaternion turn, float size, float up)
    {
        Quaternion q = up > 0f ? turn : turn * Quaternion.Euler(0f, 0f, 180f);
        Vector3 y = Vector3.up * up;
        dark.Tube(at, at + y * 1.2f * size, 3.6f * size, 3.3f * size, 14);
        plain.Box(at + y * 2.5f * size, new Vector3(5.6f, 2.8f, 6.4f) * size, q, 0.78f);
        trim.Box(at + y * 4f * size + q * new Vector3(0f, 0f, -1.2f * size), new Vector3(2f, 0.7f, 1.8f) * size, q);
        for (int s = -1; s <= 1; s += 2)
        {
            Vector3 root = at + y * 2.6f * size + q * new Vector3(1.3f * s, 0f, 2.6f) * size;
            Vector3 aim = q * new Vector3(0f, 0.16f, 1f).normalized;
            dark.Tube(root, root + aim * 3f * size, 0.62f * size, 0.55f * size, 8);
            trim.Tube(root + aim * 3f * size, root + aim * 9f * size, 0.36f * size, 0.3f * size, 8);
            dark.Tube(root + aim * 9f * size, root + aim * 9.9f * size, 0.5f * size, 0.5f * size, 8);
        }
    }

    // Half width of the hull at the chine.
    static float HalfWidth(float z)
    {
        for (int i = 0; i + 1 < Frames.Length; i++)
            if (z <= Frames[i + 1].z)
                return Mathf.Lerp(Frames[i].chine, Frames[i + 1].chine, Mathf.InverseLerp(Frames[i].z, Frames[i + 1].z, z));
        return 0f;
    }

    // ── Engines: three mains, four boosters ─────────────────────────────────

    void BuildEngines()
    {
        for (int i = -1; i <= 1; i++) Engine(new Vector3(i * 14.5f, -4f, -194f), 6.2f);
        for (int s = -1; s <= 1; s += 2)
        {
            Engine(new Vector3(7.4f * s, -13.6f, -194f), 3f);
            // Outrigger nacelles give the stern its shoulders.
            Vector3 n = new Vector3(38f * s, -6f, -150f);
            hull.Box(n, new Vector3(11f, 11f, 56f));
            trim.Box(n + new Vector3(0f, 5.8f, 0f), new Vector3(5f, 1f, 48f));
            dark.Box(n + new Vector3(0f, 0f, 31f), new Vector3(9f, 9f, 8f), Quaternion.Euler(90f, 0f, 0f), 0.6f);
            glass.Box(n + new Vector3(5.6f * s, 1f, 0f), new Vector3(0.3f, 1f, 40f));
            for (int k = -2; k <= 2; k++) paint.Box(n + new Vector3(0f, 0f, k * 11f), new Vector3(11.5f, 11.5f, 1f));
            Engine(n + new Vector3(0f, 0f, -26f), 4.6f);
            Solid(n, new Vector3(11f, 11f, 56f));
        }
    }

    void Engine(Vector3 at, float r)
    {
        Vector3 b = Vector3.back;
        dark.Tube(at, at + b * r * 0.7f, r * 0.75f, r * 0.8f, 20);
        trim.Tube(at + b * r * 0.7f, at + b * r * 0.9f, r * 0.92f, r * 0.92f, 20);
        // Open pipes from here back, so you can see down the bell.
        plain.Pipe(at + b * r * 0.9f, at + b * r * 2.1f, r * 0.8f, r, 20);
        trim.Pipe(at + b * r * 2.1f, at + b * r * 2.25f, r * 1.05f, r * 1.02f, 20);
        trim.Pipe(at + b * r * 2.25f, at + b * r * 2.27f, r * 1.02f, r * 0.94f, 20);
        dark.Funnel(at + b * r * 2.25f, at + b * r * 1.3f, r * 0.95f, r * 0.6f, 20);
        core.Tube(at + b * r * 1.2f, at + b * r * 1.35f, r * 0.62f, r * 0.62f, 20);
        for (int i = 0; i < 10; i++) // cooling fins down the bell
        {
            Vector3 o = Quaternion.Euler(0f, 0f, i * 36f) * Vector3.up;
            trim.Beam(at + b * r * 0.8f + o * r * 0.9f, at + b * r * 2.1f + o * r * 1.03f, r * 0.09f, r * 0.09f);
        }
    }

    // ── Starboard dock: boarding arms holding a supply tender ───────────────

    void BuildDock()
    {
        Vector3 t = new Vector3(58f, -4f, 78f);
        hull.Box(t, new Vector3(10f, 8f, 34f));
        dark.Box(t + new Vector3(0f, 0f, 20f), new Vector3(9f, 6f, 7f), Quaternion.Euler(90f, 0f, 0f), 0.55f);
        plain.Box(t + new Vector3(0f, 5f, 11f), new Vector3(6f, 3f, 7f), Quaternion.identity, 0.8f);
        glass.Box(t + new Vector3(0f, 5.4f, 11.2f), new Vector3(5.6f, 1f, 7f), Quaternion.identity, 0.95f);
        for (int i = 0; i < 3; i++)
            for (int s = -1; s <= 1; s += 2)
                ((i + s) % 2 == 0 ? paint : trim).Box(t + new Vector3(2.4f * s, 5f, -12f + i * 7f), new Vector3(4.2f, 3f, 6.2f));
        Engine(t + new Vector3(-2.7f, 0f, -17f), 2.2f);
        Engine(t + new Vector3(2.7f, 0f, -17f), 2.2f);
        Solid(t, new Vector3(10f, 9f, 40f));
        for (int i = -1; i <= 1; i += 2)
        {
            Vector3 a = new Vector3(29f, 1f, 78f + 11f * i), b = new Vector3(54f, 1f, 78f + 11f * i);
            trim.Beam(a, b, 2.2f, 1.6f);
            trim.Beam(new Vector3(30f, -8f, a.z), Vector3.Lerp(a, b, 0.6f), 0.7f, 0.7f);
            dark.Box(b, new Vector3(3f, 3.4f, 4f));
            warm.Box(b + Vector3.up * 2.2f, Vector3.one * 0.8f);
        }
    }

    // A parked interceptor, nose along rot's forward.
    void Craft(Vector3 at, Quaternion q, float k) => Craft(at, q, k, plain, dark, paint, glass, core);

    static void Craft(Vector3 at, Quaternion q, float k, Skin body, Skin dark, Skin stripe, Skin glass, Skin core)
    {
        body.Box(at + q * new Vector3(0f, 0f, 0.4f) * k, new Vector3(1.7f, 1.3f, 5.6f) * k, q, 0.8f);
        body.Box(at + q * new Vector3(0f, -0.05f, 4.4f) * k, new Vector3(1.4f, 2.8f, 1f) * k, q * Quaternion.Euler(90f, 0f, 0f), 0.35f);
        glass.Box(at + q * new Vector3(0f, 0.75f, 1.7f) * k, new Vector3(0.9f, 0.6f, 2f) * k, q, 0.7f);
        for (int s = -1; s <= 1; s += 2)
        {
            body.Box(at + q * new Vector3(2.4f * s, -0.1f, -0.8f) * k, new Vector3(3.6f, 0.25f, 2.6f) * k, q * Quaternion.Euler(0f, 22f * s, 0f));
            stripe.Box(at + q * new Vector3(4.1f * s, -0.1f, -1.5f) * k, new Vector3(0.35f, 0.6f, 3f) * k, q);
            dark.Box(at + q * new Vector3(1.15f * s, 0f, -1.6f) * k, new Vector3(1.1f, 1.1f, 3.4f) * k, q);
            core.Box(at + q * new Vector3(1.15f * s, 0f, -3.35f) * k, new Vector3(0.7f, 0.7f, 0.2f) * k, q);
            stripe.Box(at + q * new Vector3(0.9f * s, 1.1f, -2.2f) * k, new Vector3(0.16f, 1.6f, 1.4f) * k, q * Quaternion.Euler(0f, 0f, -18f * s));
        }
    }

    // ── Lamps, beacons, the pad's ring ──────────────────────────────────────

    void BuildLights()
    {
        // The pad's touchdown circle: one additive ring sheet, no geometry.
        var ring = new GameObject("PadRing");
        ring.transform.SetParent(transform, false);
        ring.transform.localPosition = new Vector3(0f, 8.25f, 45f);
        ring.transform.localScale = new Vector3(12f, 1f, 12f);
        ring.AddComponent<MeshFilter>().sharedMesh = WorldArt.RingMesh(0.88f);
        ring.AddComponent<MeshRenderer>().sharedMaterial =
            WorldArt.Glow(WorldArt.BandTex(), new Color(Cyan.r, Cyan.g, Cyan.b, 0.9f), 3002);

        Lamp("DeckLight", new Vector3(0f, 22f, 45f), Cyan, 70f, 1.6f);
        Lamp("BayLight", new Vector3(-22f, -1f, (BayFrom + BayMid0) * 0.5f), Warm, 36f, 1.5f);
        Lamp("BayLight", new Vector3(-22f, -1f, (BayMid1 + BayTo) * 0.5f), Warm, 36f, 1.5f);

        LightRow("LightsStbd", new Vector3(28.6f, 8.6f, 60f), new Vector3(0.2f, 0.2f, 70f), 18, new Color(0.3f, 1f, 0.45f, 0.9f), 1.3f);
        LightRow("LightsPort", new Vector3(-48f, 8.6f, -44f), new Vector3(0.2f, 0.2f, 92f), 24, new Color(1f, 0.35f, 0.3f, 0.9f), 1.3f);

        // Blinking navigation beacons: bow (green), stern (red), mast (cyan).
        Beacon(new Vector3(0f, 4f, 222f), new Color(0.3f, 1f, 0.4f), 0f);
        Beacon(new Vector3(0f, 10f, -200f), new Color(1f, 0.35f, 0.3f), 0.5f);
        Beacon(new Vector3(32f, 49f, -35f), Cyan, 0.25f);
    }

    void Lamp(string lampName, Vector3 at, Color color, float range, float power)
    {
        var l = new GameObject(lampName).AddComponent<Light>();
        l.transform.SetParent(transform, false);
        l.transform.localPosition = at;
        l.type = LightType.Point;
        l.color = color;
        l.range = range;
        l.intensity = power;
    }

    // A few craft always going about their business, well clear of the lane.
    void BuildTraffic()
    {
        for (int i = 0; i < 4; i++)
        {
            var g = new GameObject("Tender");
            g.transform.SetParent(transform, false);
            var own = new[] { new Skin("Body", plain.Mat, 5f), new Skin("Dark", dark.Mat, 5f), new Skin("Stripe", paint.Mat, 5f),
                              new Skin("Glass", glass.Mat, 5f), new Skin("Core", core.Mat, 5f) };
            Craft(Vector3.zero, Quaternion.identity, 1.2f, own[0], own[1], own[2], own[3], own[4]);
            foreach (var s in own) s.Finish(g.transform);
            var p = g.AddComponent<Patrol>();
            p.phase = i * 0.25f;
            p.Move(p.phase);
        }
    }

    // One lap: down the port side below the deck, under the stern and back.
    public class Patrol : MonoBehaviour
    {
        public float phase;
        static readonly Vector3[] Path =
        {
            new Vector3(-85f, -14f, 170f), new Vector3(-75f, -8f, 40f), new Vector3(-80f, -10f, -120f), new Vector3(-50f, -30f, -250f),
            new Vector3(40f, -44f, -250f), new Vector3(85f, -42f, -80f), new Vector3(80f, -44f, 90f), new Vector3(20f, -40f, 255f),
        };

        void Update() => Move(Mathf.Repeat(Time.time / 110f + phase, 1f));

        public void Move(float t)
        {
            Vector3 at = At(t), next = At(Mathf.Repeat(t + 0.004f, 1f));
            transform.localPosition = at;
            transform.localRotation = Quaternion.LookRotation(next - at);
        }

        static Vector3 At(float t)
        {
            float f = t * Path.Length;
            int i = (int)f % Path.Length, n = Path.Length;
            f -= (int)f;
            Vector3 a = Path[(i + n - 1) % n], b = Path[i], c = Path[(i + 1) % n], d = Path[(i + 2) % n];
            return 0.5f * (2f * b + (c - a) * f + (2f * a - 5f * b + 4f * c - d) * f * f + (3f * b - a - 3f * c + d) * f * f * f);
        }
    }

    void Solid(Vector3 center, Vector3 size)
    {
        var box = gameObject.AddComponent<BoxCollider>();
        box.center = center;
        box.size = size;
    }

    // One material's worth of flat-sided solids in one mesh. Faces turn away
    // from the middle they are given, so nobody has to think about winding.
    public class Skin
    {
        public readonly Material Mat;
        readonly string name;
        readonly float texel;
        readonly List<Vector3> v = new List<Vector3>(), n = new List<Vector3>();
        readonly List<Vector2> uv = new List<Vector2>();
        readonly List<int> t = new List<int>();

        public Skin(string name, Material mat, float texel) { this.name = name; Mat = mat; this.texel = texel; }

        public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 middle)
        {
            Vector3 face = Vector3.Cross(c - a, d - b);
            if (Vector3.Dot(face, (a + b + c + d) * 0.25f - middle) < 0f) { var x = b; b = d; d = x; face = -face; }
            face.Normalize();
            Add(a, b, c, d, face, face, face, face);
        }

        void Add(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 na, Vector3 nb, Vector3 nc, Vector3 nd)
        {
            Vector3 f = Vector3.Cross(c - a, d - b);
            float ax = Mathf.Abs(f.x), ay = Mathf.Abs(f.y), az = Mathf.Abs(f.z);
            int axis = ay >= ax && ay >= az ? 1 : ax >= az ? 0 : 2, i = v.Count;
            v.Add(a); v.Add(b); v.Add(c); v.Add(d);
            n.Add(na); n.Add(nb); n.Add(nc); n.Add(nd);
            for (int k = i; k < i + 4; k++)
                uv.Add((axis == 1 ? new Vector2(v[k].x, v[k].z) : axis == 0 ? new Vector2(v[k].z, v[k].y) : new Vector2(v[k].x, v[k].y)) / texel);
            t.Add(i); t.Add(i + 1); t.Add(i + 2);
            t.Add(i); t.Add(i + 2); t.Add(i + 3);
        }

        public void Box(Vector3 at, Vector3 size) => Box(at, size, Quaternion.identity);

        // taper scales the +Y end.
        public void Box(Vector3 at, Vector3 size, Quaternion q, float taper = 1f)
        {
            Vector3 x = q * Vector3.right * size.x * 0.5f, y = q * Vector3.up * size.y * 0.5f, z = q * Vector3.forward * size.z * 0.5f;
            Vector3 a = at - y - x - z, b = at - y - x + z, c = at - y + x + z, d = at - y + x - z;
            x *= taper; z *= taper;
            Vector3 a1 = at + y - x - z, b1 = at + y - x + z, c1 = at + y + x + z, d1 = at + y + x - z;
            Quad(a, b, b1, a1, at); Quad(b, c, c1, b1, at); Quad(c, d, d1, c1, at); Quad(d, a, a1, d1, at);
            Quad(a1, b1, c1, d1, at); Quad(a, b, c, d, at);
        }

        // Square bar from a to b.
        public void Beam(Vector3 a, Vector3 b, float wide, float tall)
        {
            Vector3 along = b - a;
            Box((a + b) * 0.5f, new Vector3(wide, tall, along.magnitude),
                Quaternion.LookRotation(along, Mathf.Abs(along.normalized.y) > 0.95f ? Vector3.forward : Vector3.up));
        }

        // Round bar or cone from a to b, capped at both ends.
        public void Tube(Vector3 a, Vector3 b, float ra, float rb, int segs)
        {
            Round(a, b, ra, rb, segs, 1f);
            Cap(a, b, ra, segs);
            Cap(b, a, rb, segs);
        }

        public void Pipe(Vector3 a, Vector3 b, float ra, float rb, int segs) => Round(a, b, ra, rb, segs, 1f);

        // The inside of a cone, for looking into: an engine bell.
        public void Funnel(Vector3 a, Vector3 b, float ra, float rb, int segs) => Round(a, b, ra, rb, segs, -1f);

        void Round(Vector3 a, Vector3 b, float ra, float rb, int segs, float side)
        {
            Quaternion q = Quaternion.LookRotation(b - a, Mathf.Abs((b - a).normalized.y) > 0.95f ? Vector3.forward : Vector3.up);
            for (int i = 0; i < segs; i++)
            {
                Vector3 p = q * Quaternion.Euler(0f, 0f, i * 360f / segs) * Vector3.right;
                Vector3 r = q * Quaternion.Euler(0f, 0f, (i + 1) * 360f / segs) * Vector3.right;
                Vector3 w = a + p * ra, x = b + p * rb, y = b + r * rb, z = a + r * ra;
                if (Vector3.Dot(Vector3.Cross(y - w, z - x), p + r) * side > 0f) Add(w, x, y, z, p * side, p * side, r * side, r * side);
                else Add(w, z, y, x, p * side, r * side, r * side, p * side);
            }
        }

        void Cap(Vector3 at, Vector3 other, float radius, int segs)
        {
            Quaternion q = Quaternion.LookRotation(at - other, Mathf.Abs((at - other).normalized.y) > 0.95f ? Vector3.forward : Vector3.up);
            for (int i = 0; i < segs; i += 2)
            {
                Vector3 p0 = q * Quaternion.Euler(0f, 0f, i * 360f / segs) * Vector3.right * radius;
                Vector3 p1 = q * Quaternion.Euler(0f, 0f, (i + 1) * 360f / segs) * Vector3.right * radius;
                Vector3 p2 = q * Quaternion.Euler(0f, 0f, (i + 2) * 360f / segs) * Vector3.right * radius;
                Quad(at, at + p0, at + p1, at + p2, other);
            }
        }

        public void Finish(Transform parent)
        {
            if (v.Count == 0) return;
            var m = new Mesh { name = "Carrier" + name };
            if (v.Count > 65000) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.SetTriangles(t, 0);
            m.RecalculateBounds();
            var g = new GameObject(name);
            g.transform.SetParent(parent, false);
            g.AddComponent<MeshFilter>().sharedMesh = m;
            g.AddComponent<OwnMesh>();
            g.AddComponent<MeshRenderer>().sharedMaterial = Mat;
        }
    }

    void Beacon(Vector3 localPos, Color color, float phase)
    {
        var b = new GameObject("Beacon");
        b.transform.SetParent(transform, false);
        b.transform.localPosition = localPos;
        var l = b.AddComponent<Light>();
        l.type = LightType.Point;
        l.color = color;
        l.range = 26f;
        var blink = b.AddComponent<BlinkLight>();
        blink.phase = phase;
    }

    // A row of stationary glowing dots (deck edge, hull side). Forward
    // rendering only lights a handful of real lights per object, so running
    // lights are additive particles, not Lights and not cubes.
    void LightRow(string rowName, Vector3 localPos, Vector3 extents, int count, Color tint, float size)
    {
        var go = new GameObject(rowName);
        go.transform.SetParent(transform, false);
        go.transform.localPosition = localPos;
        var ps = go.AddComponent<ParticleSystem>();
        go.GetComponent<ParticleSystemRenderer>().material = FX.ParticleMat();

        var main = ps.main;
        main.startLifetime   = 1e6f;
        main.startSpeed      = 0f;
        main.startSize       = new ParticleSystem.MinMaxCurve(size * 0.7f, size);
        main.startColor      = tint;
        main.simulationSpace = ParticleSystemSimulationSpace.Local;
        main.maxParticles    = count;
        var em = ps.emission; em.enabled = false;

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale     = extents;
        ps.Emit(count);
    }

    public class BlinkLight : MonoBehaviour
    {
        public float phase;
        Light l;
        void Awake() => l = GetComponent<Light>();
        void Update()
        {
            if (l != null)
                l.intensity = Mathf.Repeat(Time.time * 0.8f + phase, 1f) < 0.15f ? 2.2f : 0.05f;
        }
    }

    // Sweeping search radar. Rotating about WORLD up keeps the dish tilted
    // while it scans, which is what sells it as a live sensor.
    public class Spinner : MonoBehaviour
    {
        public float degPerSec = 20f;
        void Update() => transform.Rotate(Vector3.up * degPerSec * Time.deltaTime, Space.World);
    }

    // True when a ship is parked on the refit pad slowly enough to service.
    public bool CanRefit(Ship ship)
    {
        if (ship == null || ship.Body == null) return false;
        if (ship.Big) return (ship.transform.position - Mooring).sqrMagnitude < 70f * 70f && ship.Body.velocity.magnitude < 6f;
        Vector3 d = ship.transform.position - PadCenter;
        return Mathf.Abs(d.x) < 14f && Mathf.Abs(d.z) < 18f &&
               d.y > -4f && d.y < 14f &&
               ship.Body.velocity.magnitude < 6f;
    }
}
