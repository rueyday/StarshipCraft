using System.Collections.Generic;
using UnityEngine;

// Parasol: the people who live by the sun, in the shade of one enormous mirror.
// Down is toward the star (its own pull keeps their feet on the decks), so the
// town stands on the back of the mirror like a mast on a raft, and everything
// they own hangs from it: lantern houses, lamps, the loom that spins sunlight.
//
// A sun shield gets you here (Sun.HoldsTo); behind the mirror there is neither
// heat nor pull. E at the dock mends the ship. Hail for a word with the Keeper.
// Built from constants: friends find the same one.
public class Parasol : MonoBehaviour
{
    public static readonly Color Tint = new Color(1f, 0.62f, 0.38f);
    public const float Height = 1700f;
    const float Mirror = 186f, MirrorAt = -84f;      // its rim's radius, and how far sunward of the town
    const float Calm = 350f, Wild = 700f;            // the loom holds everything still this near, and lets go by there
    public const int Layer = 29;                          // what the mirror shades: the sunlight leaves this layer out
    const int Reward = 800;

    public static readonly Vector3 At = Sun.Centre + Sun.Light * (Sun.Radius + Height);
    public static Vector3 Mark => At + Sun.Light * 135f; // the lamp on the mast, for its label

    // How much of the sun's pull is left here.
    public static float Loose(Vector3 at)
    {
        float far = (at - At).sqrMagnitude;
        if (far >= Wild * Wild) return 1f;
        float k = Mathf.Clamp01((Mathf.Sqrt(far) - Calm) / (Wild - Calm));
        return k * k * (3f - 2f * k);
    }

    // The sun is wide from here, so its shadow narrows to a point behind the mirror.
    public static bool Shade(Vector3 at)
    {
        Vector3 to = at - At;
        float up = Vector3.Dot(to, Sun.Light);
        if (up < MirrorAt - 1f || up > 240f) return false;
        float r = Mirror - 6f - (up - MirrorAt) * 0.55f;
        return r > 0f && (to - Sun.Light * up).sqrMagnitude < r * r;
    }

    public static bool InSight(Ship s) => s != null && (s.transform.position - At).sqrMagnitude < 9000f * 9000f;

    Transform town;
    readonly List<Walker> people = new List<Walker>();
    readonly List<Transform> skiffs = new List<Transform>();
    Transform loom;

    public static Parasol Create(Transform sun)
    {
        var go = new GameObject("Parasol");
        go.transform.SetParent(sun, false);
        go.transform.SetPositionAndRotation(At, Quaternion.FromToRotation(Vector3.up, Sun.Light));
        var p = go.AddComponent<Parasol>();
        p.town = new GameObject("Town").transform;
        p.town.SetParent(go.transform, false);
        p.Build();
        p.town.gameObject.SetActive(false);
        return p;
    }

    // ── Building it ──────────────────────────────────────────────────────────

    Carrier.Skin white, copper, dark, gold, back, window, glow, green;

    static Vector3 Round(float deg, float r, float y) => new Vector3(Mathf.Sin(deg * Mathf.Deg2Rad) * r, y, Mathf.Cos(deg * Mathf.Deg2Rad) * r);

    // Pots, bells and lanterns: a profile (radius, height) turned about the upright.
    static void Lathe(Carrier.Skin s, Vector3 foot, int segs, params float[] rh)
    {
        for (int i = 0; i + 3 < rh.Length; i += 2)
            s.Pipe(foot + Vector3.up * rh[i + 1], foot + Vector3.up * rh[i + 3], rh[i], rh[i + 2], segs);
    }

    // A hoop lying flat.
    static void Hoop(Carrier.Skin s, Vector3 mid, float r, float wide, float tall, int segs, float from = 0f, float sweep = 360f)
    {
        for (int i = 0; i < segs; i++)
        {
            float a = from + sweep * i / segs, b = from + sweep * (i + 1) / segs;
            Vector3[] p = new Vector3[8];
            for (int k = 0; k < 8; k++) p[k] = mid + Round(k < 4 ? a : b, r + ((k & 1) == 0 ? -wide : wide) * 0.5f, ((k & 2) == 0 ? -tall : tall) * 0.5f);
            Vector3 c = mid + Round((a + b) * 0.5f, r, 0f);
            s.Quad(p[0], p[1], p[5], p[4], c); s.Quad(p[2], p[3], p[7], p[6], c);
            s.Quad(p[0], p[2], p[6], p[4], c); s.Quad(p[1], p[3], p[7], p[5], c);
        }
    }

    // A flat round deck: top plate, rim, and a dished belly.
    void Deck(Vector3 mid, float r, int segs)
    {
        for (int i = 0; i < segs; i += 2)
        {
            float a = 360f / segs;
            white.Quad(mid, mid + Round(i * a, r, 0f), mid + Round((i + 1) * a, r, 0f), mid + Round((i + 2) * a, r, 0f), mid + Vector3.down);
        }
        Hoop(copper, mid + Vector3.down * 0.5f, r + 0.5f, 1.4f, 1.9f, segs);
        Hoop(glow, mid + Vector3.down * 0.5f, r + 1.35f, 0.3f, 0.35f, segs);
        copper.Pipe(mid + Vector3.down * 7f, mid + Vector3.down * 1f, r * 0.3f, r * 0.98f, segs);
        for (int i = 0; i < segs; i += 2) dark.Beam(mid + Round(i * 360f / segs, r * 0.3f, -7.2f), mid + Round(i * 360f / segs, r * 0.98f, -1.2f), 0.5f, 0.6f);
    }

    // A house hangs on a rod: ceramic cap, a drum of windows, a copper keel.
    void Lantern(Vector3 hook, float drop, float size, int segs)
    {
        Vector3 b = hook + Vector3.down * (drop + size * 2.6f);
        dark.Pipe(hook, b + Vector3.up * size * 2.6f, 0.14f, 0.14f, 5);
        Lathe(white, b, segs, 0.95f * size, 1.75f * size, 0.98f * size, 1.9f * size, 0.62f * size, 2.35f * size, 0.16f * size, 2.62f * size, 0.02f, 2.7f * size);
        Lathe(window, b, segs, 0.84f * size, 0.62f * size, 0.9f * size, 1.2f * size, 0.84f * size, 1.76f * size);
        Lathe(copper, b, segs, 0.03f, -0.1f * size, 0.34f * size, 0.12f * size, 0.86f * size, 0.52f * size, 0.95f * size, 0.64f * size, 0.84f * size, 0.68f * size);
        for (int i = 0; i < segs; i += 2) dark.Beam(b + Round(i * 360f / segs, 0.92f * size, 0.64f * size), b + Round(i * 360f / segs, 0.96f * size, 1.76f * size), 0.1f * size, 0.1f * size);
        Hoop(copper, b + Vector3.up * 1.2f * size, 0.95f * size, 0.08f * size, 0.1f * size, segs);
    }

    // Lamps on a slack line.
    void Garland(Vector3 a, Vector3 b, float sag, int lamps)
    {
        Vector3 was = a;
        for (int i = 1; i <= lamps + 1; i++)
        {
            float k = i / (lamps + 1f);
            Vector3 p = Vector3.Lerp(a, b, k) + Vector3.down * sag * 4f * k * (1f - k);
            dark.Beam(was, p, 0.08f, 0.08f);
            if (i <= lamps) Lathe(glow, p + Vector3.down * 0.75f, 6, 0.02f, 0f, 0.28f, 0.25f, 0.28f, 0.45f, 0.02f, 0.7f);
            was = p;
        }
    }

    void Build()
    {
        white  = new Carrier.Skin("Ceramic", FX.Standard(new Color(0.86f, 0.82f, 0.74f), new Color(0.02f, 0.02f, 0.02f), 0.08f, 0.62f, FX.TexPanel), 7f);
        copper = new Carrier.Skin("Copper", FX.Standard(new Color(0.86f, 0.44f, 0.24f), new Color(0.05f, 0.02f, 0.01f), 0.85f, 0.68f, FX.TexBrushed), 6f);
        dark   = new Carrier.Skin("Iron", FX.Standard(new Color(0.15f, 0.12f, 0.13f), Color.black, 0.7f, 0.4f), 4f);
        gold   = new Carrier.Skin("Foil", FX.Standard(new Color(1f, 0.72f, 0.3f), new Color(1f, 0.6f, 0.22f) * 0.55f, 0.95f, 0.88f, FX.TexPanel), 30f);
        back   = new Carrier.Skin("Foil back", FX.Standard(new Color(0.34f, 0.3f, 0.36f), new Color(0.03f, 0.02f, 0.03f), 0.75f, 0.62f, FX.TexPanel), 24f);
        window = new Carrier.Skin("Window", FX.Standard(new Color(0.2f, 0.1f, 0.04f), new Color(1f, 0.6f, 0.24f) * 0.95f, 0f, 0.6f), 4f);
        glow   = new Carrier.Skin("Glow", FX.Standard(Color.black, new Color(1f, 0.68f, 0.34f) * 1.1f, 0f, 0.3f), 4f);
        green  = new Carrier.Skin("Garden", FX.Standard(new Color(0.16f, 0.36f, 0.14f), new Color(0.01f, 0.03f, 0.01f), 0f, 0.25f), 3f);

        Sail();
        Mast();
        Terraces();
        foreach (var s in new[] { white, copper, dark, gold, back, window, glow, green }) s.Finish(town);
        foreach (var t in town.GetComponentsInChildren<Transform>()) t.gameObject.layer = t.name == "Foil" ? 0 : Layer; // the gold side is in the sun
        Loom();
        Lights();
        Solids();
        People();
        Skiffs();
    }

    // The mirror: twelve ribs and four rings of foil, dished, the panels not quite
    // meeting, so the day behind it shows as a net of bright threads.
    void Sail()
    {
        const int ribs = 12, rings = 4;
        System.Func<int, float, float, Vector3> P = (i, r, lift) => Round(i * 360f / ribs, r, MirrorAt + 22f * (1f - r * r / (Mirror * Mirror)) + lift);
        var rng = new System.Random(77);
        for (int i = 0; i < ribs; i++)
            for (int k = 0; k < rings; k++)
            {
                float r0 = 9f + (Mirror - 9f) * k / rings, r1 = 9f + (Mirror - 9f) * (k + 1) / rings;
                Vector3 a = P(i, r0, 0f), b = P(i, r1, 0f), c = P(i + 1, r1, 0f), d = P(i + 1, r0, 0f), m = (a + b + c + d) * 0.25f;
                float gap = 0.975f + 0.012f * (float)rng.NextDouble();
                Vector3 tip = Vector3.up * ((float)rng.NextDouble() - 0.5f) * 1.6f; // hung by hand
                a = m + (a - m) * gap + tip; b = m + (b - m) * gap; c = m + (c - m) * gap - tip; d = m + (d - m) * gap;
                gold.Quad(a, b, c, d, m + Vector3.up);
                Vector3 up = Vector3.up * 0.25f;
                back.Quad(a + up, b + up, c + up, d + up, m);
                // Sunlight round the edges.
                glow.Beam(P(i, r0, 0.4f), P(i, r1, 0.4f), 0.35f, 0.3f);
                glow.Beam(P(i, r1, 0.3f), P(i + 1, r1, 0.3f), 0.35f, 0.3f);
                dark.Beam(P(i, r0, 1.5f), P(i, r1, 1.5f), 1.3f, 1.9f);
                if (k % 2 == 1) dark.Beam(P(i, r1, 1.2f), P(i + 1, r1, 1.2f), 0.9f, 1.2f);
            }
        for (int i = 0; i < ribs; i++) // stays, from the rim and the middle up to the mast
        {
            bool decks = i <= 1 || i == 11 || i == 4 || i == 8; // no wire across the way in, or through a deck
            if (!decks) dark.Beam(P(i, Mirror * 0.98f, 1.5f), Round(i * 30f, 4f, 66f), 0.32f, 0.32f);
            if (i % 2 == 0) dark.Beam(P(i, Mirror * 0.5f, 1.5f), Round(i * 30f, 5f, 4f), 0.4f, 0.4f);
            Lathe(copper, P(i, Mirror * 0.985f, 0f), 8, 0.1f, -3f, 2.1f, -1.2f, 2.1f, 2.4f, 0.1f, 4.6f); // finials
        }
    }

    void Mast()
    {
        Lathe(white, Vector3.up * -64f, 12, 11f, 0f, 9f, 5f, 5.4f, 14f, 4.6f, 40f, 4.6f, 74f, 3.8f, 120f, 2.4f, 168f, 1.4f, 184f);
        for (int i = 0; i < 9; i++) Hoop(copper, Vector3.up * (-46f + i * 18f), 5.6f - i * 0.28f, 1.1f, 1.3f, 12);
        for (int i = 0; i < 26; i++) // a stair of lit portholes winding up
            window.Box(Round(i * 47f, 4.75f - i * 0.05f, -38f + i * 5.4f), new Vector3(0.9f, 1.5f, 0.5f), Quaternion.Euler(0f, i * 47f, 0f));
        // The lamp at the head of it: ribs round a bright bead, and two vanes.
        Vector3 top = Vector3.up * 120f;
        Lathe(glow, top, 10, 0.1f, 0f, 2.6f, 2.4f, 3.2f, 5f, 2.4f, 8f, 0.1f, 10.4f);
        for (int i = 0; i < 6; i++)
            for (int k = 0; k < 6; k++)
                copper.Beam(top + Round(i * 60f, 4.3f * Mathf.Sin(k * Mathf.PI / 6f) + 0.2f, 5.2f - 6.4f * Mathf.Cos(k * Mathf.PI / 6f)),
                            top + Round(i * 60f, 4.3f * Mathf.Sin((k + 1) * Mathf.PI / 6f) + 0.2f, 5.2f - 6.4f * Mathf.Cos((k + 1) * Mathf.PI / 6f)), 0.35f, 0.35f);
        Lathe(white, top + Vector3.up * 11f, 10, 0.1f, -0.4f, 3.4f, 0f, 2.6f, 1.2f, 0.4f, 3f, 0.05f, 13f);
        // Where the loom's light comes in: a crown of pipes from the ring to the mast.
        for (int i = 0; i < 6; i++)
        {
            Vector3 rim = Round(i * 60f + 15f, 57f, -30f), hub = Round(i * 60f + 15f, 5f, -14f), mid = Round(i * 60f + 15f, 32f, -13f);
            copper.Pipe(rim, mid, 1.5f, 1.5f, 8);
            copper.Pipe(mid, hub, 1.5f, 1.5f, 8);
            glow.Beam(rim + Vector3.up * 1.6f, mid + Vector3.up * 1.6f, 0.4f, 0.4f);
            Lathe(copper, mid + Vector3.down * 2.2f, 8, 0.1f, 0f, 2.2f, 1f, 2.2f, 3.4f, 0.1f, 4.4f);
        }
    }

    // Three decks climbing round the mast, each smaller and higher than the last,
    // because the shadow is.
    static readonly Vector3 Dock = Round(0f, 44f, 6f), Rows = Round(128f, 35f, 34f), Orchard = Round(244f, 29f, 62f);
    const float DockR = 31f, RowsR = 23f, OrchardR = 18f;

    void Terraces()
    {
        var rng = new System.Random(412);
        System.Func<float, float, float> R = (lo, hi) => lo + (hi - lo) * (float)rng.NextDouble();
        Vector3[] mids = { Dock, Rows, Orchard };
        float[] rs = { DockR, RowsR, OrchardR };
        for (int d = 0; d < 3; d++)
        {
            Vector3 c = mids[d], flat = new Vector3(c.x, 0f, c.z).normalized, side = Vector3.Cross(Vector3.up, flat);
            float out_ = new Vector2(c.x, c.z).magnitude;
            Deck(c, rs[d], 24);
            // An arch over the back carries it from the mast.
            for (int s = -1; s <= 1; s += 2)
                for (int k = 0; k < 8; k++)
                {
                    System.Func<float, Vector3> Arc = t => new Vector3(0f, c.y, 0f) + flat * Mathf.Lerp(3f, out_ + rs[d] * 0.1f, t) + side * s * (3f + rs[d] * 0.62f * Mathf.Sin(t * Mathf.PI * 0.5f)) + Vector3.up * (24f * (1f - t * t) - 1f);
                    copper.Beam(Arc(k / 8f), Arc((k + 1) / 8f), 0.9f, 1.1f);
                    if (k > 1) dark.Beam(Arc(k / 8f), c + (Arc(k / 8f) - c - Vector3.up * (Arc(k / 8f).y - c.y)) * 0.98f, 0.16f, 0.16f);
                }
            // Houses hung under the rim.
            int homes = d == 0 ? 11 : d == 1 ? 9 : 7;
            for (int i = 0; i < homes; i++)
            {
                Vector3 hook = c + Round(i * 360f / homes + 9f, rs[d] * 0.8f, -2.4f);
                Lantern(hook, R(2f, 11f), R(1.9f, 3.1f), 10);
            }
            // A rail, with a gap where ships come in.
            for (int i = 0; i < 40; i++)
            {
                float a = i * 9f;
                if (d == 0 && Mathf.Abs(Mathf.DeltaAngle(a, 0f)) < 40f) continue;
                dark.Beam(c + Round(a, rs[d] - 0.4f, 0f), c + Round(a, rs[d] - 0.4f, 1.15f), 0.1f, 0.1f);
                copper.Beam(c + Round(a, rs[d] - 0.4f, 1.15f), c + Round(a + 9f, rs[d] - 0.4f, 1.15f), 0.14f, 0.12f);
            }
        }

        // The dock: rings to aim at, bollards, a crane, stacked jars of light.
        Hoop(glow, Dock + Vector3.up * 0.06f, 12f, 0.5f, 0.12f, 36);
        Hoop(glow, Dock + Vector3.up * 0.06f, 7f, 0.25f, 0.12f, 30);
        Hoop(copper, Dock + Vector3.up * 0.05f, 13.4f, 1.1f, 0.1f, 36);
        for (int i = 0; i < 12; i++) dark.Box(Dock + Round(i * 30f, 9.5f, 0.05f), new Vector3(0.5f, 0.1f, 3f), Quaternion.Euler(0f, i * 30f, 0f));
        for (int i = 0; i < 8; i++) Lathe(copper, Dock + Round(i * 18f - 63f + (i > 3 ? 70f : -70f), DockR - 2.6f, 0f), 8, 0.5f, 0f, 0.36f, 0.5f, 0.6f, 0.9f, 0.05f, 1.2f);
        for (int i = 0; i < 9; i++)
        {
            Vector3 at = Dock + Round(148f + i % 5 * 5.2f, DockR - 5f - i / 5 * 2.4f, 0f);
            Lathe(copper, at, 8, 0.8f, 0f, 0.9f, 0.3f, 0.86f, 0.42f);
            Lathe(glow, at, 8, 0.74f, 0.42f, 0.74f, 1.55f);
            Lathe(white, at, 8, 0.9f, 1.55f, 0.9f, 1.75f, 0.4f, 2.05f, 0.04f, 2.1f);
        }
        Vector3 foot = Dock + Round(212f, DockR - 6f, 0f);
        Lathe(white, foot, 10, 2f, 0f, 1.6f, 1.4f, 0.9f, 3f, 0.75f, 15f);
        copper.Beam(foot + Vector3.up * 14f, foot + new Vector3(9f, 18f, 13f), 0.8f, 1f);
        dark.Beam(foot + new Vector3(8.6f, 17.6f, 12.4f), foot + new Vector3(8.6f, 9f, 12.4f), 0.12f, 0.12f);
        copper.Box(foot + new Vector3(8.6f, 8.6f, 12.4f), new Vector3(1.6f, 0.9f, 1.6f));

        // The rows: beehive workshops round a well of light.
        for (int i = 0; i < 7; i++)
        {
            float s = R(3f, 4.4f);
            Vector3 at = Rows + Round(i * 51.4f + 20f, 14.5f, 0f);
            Lathe(white, at, 12, s, 0f, s * 1.04f, s * 0.5f, s * 0.86f, s * 1.05f, s * 0.5f, s * 1.5f, s * 0.2f, s * 1.68f);
            Lathe(glow, at, 8, s * 0.2f, s * 1.68f, s * 0.24f, s * 1.9f, s * 0.05f, s * 2.05f);
            Hoop(copper, at + Vector3.up * s * 0.98f, s * 0.92f, 0.3f, 0.28f, 12);
            Quaternion face = Quaternion.LookRotation(new Vector3(Rows.x - at.x, 0f, Rows.z - at.z));
            window.Box(at + face * new Vector3(0f, 1.15f, s * 1.0f), new Vector3(1.2f, 2.3f, 0.5f), face);
            copper.Box(at + face * new Vector3(0f, 2.5f, s * 1.02f), new Vector3(1.8f, 0.3f, 0.9f), face);
            for (int e = -1; e <= 1; e += 2) window.Box(at + face * new Vector3(e * s * 0.62f, s * 0.62f, s * 0.8f), new Vector3(0.7f, 0.9f, 0.4f), face * Quaternion.Euler(0f, e * 38f, 0f));
        }
        Hoop(white, Rows + Vector3.up * 0.4f, 4f, 0.8f, 0.8f, 18);
        Hoop(glow, Rows + Vector3.up * 0.2f, 3.2f, 0.6f, 0.3f, 18);

        // The orchard: trees under a cage of glass ribs, the one green thing for a long way.
        for (int i = 0; i < 10; i++)
        {
            Vector3 at = Orchard + (i == 0 ? Vector3.zero : Round(i * 40f, i % 2 == 0 ? 11f : 7.5f, 0f));
            float s = R(1.5f, 2.3f);
            dark.Pipe(at, at + Vector3.up * s * 1.6f, 0.24f, 0.14f, 6);
            Lathe(green, at + Vector3.up * s * 1.1f, 9, 0.1f, 0f, s * 0.8f, s * 0.35f, s, s * 0.9f, s * 0.7f, s * 1.5f, 0.05f, s * 1.9f);
            Lathe(copper, at, 10, 1.3f, 0f, 1.4f, 0.5f, 1.15f, 0.5f);
        }
        for (int i = 0; i < 9; i++)
            for (int k = 0; k < 6; k++)
            {
                float a = k * 15f * Mathf.Deg2Rad, b = (k + 1) * 15f * Mathf.Deg2Rad;
                white.Beam(Orchard + Round(i * 40f, Mathf.Cos(a) * 16f, Mathf.Sin(a) * 13f), Orchard + Round(i * 40f, Mathf.Cos(b) * 16f, Mathf.Sin(b) * 13f), 0.28f, 0.28f);
            }
        Hoop(white, Orchard + Vector3.up * 6.5f, 13.9f, 0.3f, 0.3f, 27);
        Hoop(glow, Orchard + Vector3.up * 12.9f, 1.2f, 0.4f, 0.4f, 9);

        // Lamps strung from deck to deck.
        Garland(Dock + Round(200f, DockR, 1f), Rows + Round(330f, RowsR, 1f), 6f, 12);
        Garland(Rows + Round(210f, RowsR, 1f), Orchard + Round(80f, OrchardR, 1f), 6f, 10);
        Garland(Orchard + Round(330f, OrchardR, 1f), new Vector3(0f, 112f, 0f), 4f, 9);
        Garland(Dock + Round(90f, DockR, 1f), new Vector3(0f, 84f, 0f), 9f, 14);
        Garland(Rows + Round(60f, RowsR, 1f), new Vector3(0f, 100f, 0f), 7f, 11);
    }

    // The ring that spins what the mirror catches: it turns, slowly, for ever.
    void Loom()
    {
        loom = new GameObject("Loom").transform;
        loom.SetParent(town, false);
        loom.localPosition = Vector3.down * 30f;
        var rim = new Carrier.Skin("Rim", copper.Mat, 6f);
        var hot = new Carrier.Skin("Hot", FX.Standard(Color.black, new Color(1f, 0.6f, 0.24f) * 1.1f, 0f, 0.3f), 4f);
        var iron = new Carrier.Skin("Bobbins", dark.Mat, 4f);
        Hoop(rim, Vector3.up * 3f, 62f, 5f, 1f, 60);
        Hoop(rim, Vector3.down * 3f, 62f, 5f, 1f, 60);
        Hoop(hot, Vector3.zero, 62f, 2.6f, 3.2f, 60);
        for (int i = 0; i < 30; i++)
        {
            float a = i * 12f;
            iron.Box(Round(a, 62f, 0f), new Vector3(1.1f, 6.4f, 6.2f), Quaternion.Euler(0f, a, 0f));
            if (i % 5 == 0) Lathe(rim, Round(a, 67.5f, -4f), 8, 0.1f, -2f, 1.9f, 0f, 1.9f, 8f, 0.1f, 10f);
        }
        foreach (var s in new[] { rim, hot, iron }) s.Finish(loom);
        foreach (var t in loom.GetComponentsInChildren<Transform>()) t.gameObject.layer = Layer;
    }

    // No sun gets here, so the town brings its own light: warm from the loom under
    // the decks, a cool wash from the stars side, and lamps where people are.
    void Lights()
    {
        Shine("Loomlight", new Color(1f, 0.6f, 0.3f), 0.62f, Quaternion.LookRotation(new Vector3(0.45f, 0.8f, 0.3f)));
        Shine("Starlight", new Color(0.74f, 0.78f, 0.95f), 0.62f, Quaternion.LookRotation(new Vector3(-0.3f, -0.9f, -0.35f)));
        Lamp(Dock + new Vector3(0f, 9f, -10f), 48f, 1.5f);
        Lamp(Rows + Vector3.up * 8f, 36f, 1.4f);
        Lamp(Orchard + Vector3.up * 9f, 30f, 1.3f);
    }

    void Shine(string called, Color c, float power, Quaternion way)
    {
        var l = Child(called, Vector3.zero).AddComponent<Light>();
        l.transform.localRotation = way;
        l.type = LightType.Directional;
        l.color = c;
        l.intensity = power;
        l.cullingMask = 1 << Layer;
    }

    void Lamp(Vector3 at, float range, float power)
    {
        var l = Child("Lamp", at).AddComponent<Light>();
        l.color = new Color(1f, 0.72f, 0.42f);
        l.range = range;
        l.intensity = power;
    }

    GameObject Child(string called, Vector3 at)
    {
        var g = new GameObject(called);
        g.transform.SetParent(town, false);
        g.transform.localPosition = at;
        return g;
    }

    void Solids()
    {
        for (int i = 0; i < 6; i++) // six boxes across make a twelve-sided plate
            Box(Vector3.up * (MirrorAt + 8f), new Vector3(Mirror * 0.52f, 22f, Mirror * 1.93f), i * 30f);
        Vector3[] mids = { Dock, Rows, Orchard };
        float[] rs = { DockR, RowsR, OrchardR };
        for (int d = 0; d < 3; d++)
            for (int i = 0; i < 3; i++) Box(mids[d] + Vector3.down * 2.5f, new Vector3(rs[d] * 1.07f, 5f, rs[d] * 1.93f), i * 60f);
        var mast = town.gameObject.AddComponent<CapsuleCollider>();
        mast.center = Vector3.up * 30f; mast.radius = 5.4f; mast.height = 200f;
        for (int i = 0; i < 7; i++) Box(Rows + Round(i * 51.4f + 20f, 14.5f, 3f), new Vector3(6f, 6f, 6f), i * 51.4f + 20f);
        Box(Orchard + Vector3.up * 5f, new Vector3(22f, 10f, 22f), 0f);
    }

    void Box(Vector3 at, Vector3 size, float turn)
    {
        var g = Child("Solid", at);
        g.transform.localRotation = Quaternion.Euler(0f, turn, 0f);
        g.AddComponent<BoxCollider>().size = size;
    }

    // ── Whoever is about ─────────────────────────────────────────────────────

    class Walker { public FigureRig rig; public Vector3 a, b; public float t, speed; }

    void People()
    {
        System.Action<Figure.Look, int, Vector3, float, Vector3?> Add = (look, dress, at, facing, to) =>
        {
            var w = new Walker { rig = new FigureRig(look, dress, town, "Shadekeeper"), a = at, b = to ?? at, speed = to.HasValue ? 1.2f : 0f, t = people.Count * 7.3f };
            w.rig.root.localPosition = at;
            w.rig.root.localRotation = Quaternion.Euler(0f, facing, 0f);
            foreach (var t in w.rig.root.GetComponentsInChildren<Transform>()) t.gameObject.layer = Layer;
            people.Add(w);
        };
        Add(Figure.Look.Robed, 3, Dock + Round(172f, 17f, 0f), -8f, null);                                    // the Keeper, waiting
        Add(Figure.Look.Settler, 1, Dock + Round(166f, 17.4f, 0f), -60f, null);
        Add(Figure.Look.Tall, 4, Dock + Round(120f, 20f, 0f), 0f, Dock + Round(200f, 22f, 0f));
        Add(Figure.Look.Settler, 5, Dock + Round(238f, 24f, 0f), 0f, Dock + Round(300f, 24f, 0f));
        Add(Figure.Look.Droid, 2, Dock + Round(150f, 23f, 0f), 160f, null);
        Add(Figure.Look.Settler, 2, Rows + Round(80f, 7f, 0f), 200f, Rows + Round(290f, 7f, 0f));
        Add(Figure.Look.Robed, 0, Rows + Round(10f, 6.4f, 0f), 90f, null);
        Add(Figure.Look.Pilot, 4, Rows + Round(26f, 6.8f, 0f), 260f, null);

        Voice("KEEPER OKE", Dock + Round(172f, 17f, 1.6f), town);
    }

    static void Voice(string who, Vector3 at, Transform parent)
    {
        var g = new GameObject(who);
        g.transform.SetParent(parent, false);
        g.transform.localPosition = at;
        g.AddComponent<StoryNpc>().who = who;
    }

    // Skiffs: a pod, a keel engine and a little parasol of their own held sunward.
    void Skiffs()
    {
        var skins = new[] { new Carrier.Skin("Pod", white.Mat, 5f), new Carrier.Skin("Trim", copper.Mat, 5f), new Carrier.Skin("Frame", dark.Mat, 4f),
                            new Carrier.Skin("Sail", gold.Mat, 6f), new Carrier.Skin("Sail back", back.Mat, 6f), new Carrier.Skin("Panes", window.Mat, 4f), new Carrier.Skin("Jet", glow.Mat, 4f) };
        var one = new GameObject("Skiff");
        one.transform.SetParent(town, false);
        // The pod lies along +Z.
        float[] z = { -3.4f, -2.6f, -0.6f, 1.6f, 3.2f, 4.1f }, r = { 0.5f, 1.05f, 1.35f, 1.2f, 0.7f, 0.08f };
        for (int i = 0; i + 1 < z.Length; i++) skins[i == 3 ? 5 : 0].Pipe(Vector3.forward * z[i], Vector3.forward * z[i + 1], r[i], r[i + 1], 10);
        skins[1].Tube(Vector3.forward * -4.6f, Vector3.forward * -3.2f, 0.85f, 0.5f, 10);
        skins[6].Tube(Vector3.forward * -4.75f, Vector3.forward * -4.55f, 0.6f, 0.6f, 10);
        for (int s = -1; s <= 1; s += 2)
        {
            skins[2].Beam(new Vector3(s * 1f, -0.6f, 0.6f), new Vector3(s * 3f, -1.8f, -1.2f), 0.18f, 0.18f);
            skins[1].Tube(new Vector3(s * 3f, -1.8f, -2.6f), new Vector3(s * 3f, -1.8f, 0.4f), 0.4f, 0.3f, 8);
            skins[6].Tube(new Vector3(s * 3f, -1.8f, -2.75f), new Vector3(s * 3f, -1.8f, -2.6f), 0.28f, 0.28f, 8);
        }
        skins[2].Beam(Vector3.down * 1.2f, Vector3.down * 5f, 0.22f, 0.22f);
        for (int i = 0; i < 10; i++)
        {
            Vector3 a = Round(i * 36f, 6.4f, -6.2f), b = Round(i * 36f + 36f, 6.4f, -6.2f), hub = Vector3.down * 5f;
            Vector3 mid = (a + b) * 0.5f + Vector3.down * 0.3f;
            skins[3].Quad(hub, a, mid, b, hub);
            skins[4].Quad(hub + Vector3.up * 0.1f, a + Vector3.up * 0.1f, mid + Vector3.up * 0.1f, b + Vector3.up * 0.1f, Vector3.down * 9f);
            skins[2].Beam(hub + Vector3.up * 0.15f, a + Vector3.up * 0.15f, 0.12f, 0.12f);
        }
        foreach (var s in skins) s.Finish(one.transform);
        foreach (var t in one.GetComponentsInChildren<Transform>()) t.gameObject.layer = t.name == "Sail" ? 0 : Layer;
        skiffs.Add(one.transform);
        for (int i = 1; i < Laps.Length; i++) skiffs.Add(Instantiate(one, town).transform); // they share its meshes
        Voice("WICK", Vector3.zero, skiffs[1]);
    }

    // Their rounds: to the dock and out over the rim, about the mast, and one long
    // haul down past the mirror to the light and back. {height, radius, angle}
    static readonly float[][] Laps =
    {
        new[] { 14f, 50f, 30f,   30f, 86f, 60f,   60f, 118f, 95f,  90f, 90f, 150f,  64f, 74f, 185f,  34f, 74f, 190f,  40f, 100f, 300f,  22f, 70f, 345f },
        new[] { 90f, 40f, 0f,    84f, 46f, 90f,   92f, 40f, 180f,  98f, 44f, 270f },
        new[] { -10f, 84f, 100f, -46f, 130f, 80f, -70f, 214f, 70f, -120f, 250f, 40f, -70f, 214f, 10f, -30f, 120f, -10f, 0f, 90f, 30f },
        new[] { 130f, 26f, 40f,  180f, 60f, 100f, 240f, 160f, 120f, 210f, 220f, 160f, 150f, 150f, 200f, 116f, 60f, 260f, 110f, 30f, 330f },
        new[] { -22f, 104f, 0f,  -26f, 104f, 90f, -22f, 104f, 180f, -18f, 104f, 270f },
    };

    static Vector3 Stop(float[] lap, int k) { k = k * 3 % lap.Length; return Round(lap[k + 2], lap[k + 1], lap[k]); }

    static Vector3 On(float[] lap, float t)
    {
        int n = lap.Length / 3;
        float f = t * n;
        int i = (int)f % n;
        f -= (int)f;
        Vector3 a = Stop(lap, i - 1 + n), b = Stop(lap, i), c = Stop(lap, i + 1), d = Stop(lap, i + 2);
        return 0.5f * (2f * b + (c - a) * f + (2f * a - 5f * b + 4f * c - d) * f * f + (3f * b - a - 3f * c + d) * f * f * f);
    }

    // ── Living ───────────────────────────────────────────────────────────────

    public static string Prompt { get; private set; } = "";
    static bool asked;
    public static void AskDock() { asked = true; }

    bool mending, mended;
    float step, look;

    void Update()
    {
        var gm = GameManager.Instance;
        look -= Time.deltaTime;
        if (look <= 0f)
        {
            look = 0.5f;
            var cam = Camera.main;
            bool near = cam != null && (cam.transform.position - At).sqrMagnitude < 9500f * 9500f;
            if (town.gameObject.activeSelf != near) town.gameObject.SetActive(near);
        }
        if (!town.gameObject.activeSelf) { Rest(); return; }

        loom.localRotation = Quaternion.Euler(0f, Time.time * 4f, 0f);
        for (int i = 0; i < skiffs.Count; i++)
        {
            float lap = Mathf.Repeat(Time.time / (Laps[i].Length * 4.6f) + i * 0.37f, 1f);
            Vector3 at = On(Laps[i], lap), way = On(Laps[i], Mathf.Repeat(lap + 0.006f, 1f)) - at;
            skiffs[i].localPosition = at;
            // Level, always: the parasol stays between them and the sun.
            way.y *= 0.3f;
            if (way.sqrMagnitude > 1e-4f) skiffs[i].localRotation = Quaternion.Slerp(skiffs[i].localRotation, Quaternion.LookRotation(way), Time.deltaTime * 3f);
        }

        var me = gm != null && gm.Flying && !gm.InTransit ? gm.PlayerShip : null;
        if (me == null || me.Body == null || gm.Lost) { Rest(); return; }
        Vector3 here = transform.InverseTransformPoint(me.transform.position);
        if ((here - Dock).sqrMagnitude < 260f * 260f) Crowd(Time.deltaTime);
        if (gm.Paused) return;
        if (Shade(me.transform.position)) Welcome(gm);

        bool there = (here - Dock).sqrMagnitude < DockR * DockR && (me.Body.isKinematic || me.Body.velocity.sqrMagnitude < 18f * 18f);
        if (!there) { Rest(); return; }
        if (!mending && (asked || !gm.ShipInputSuspended && Keys.Down(Key.Use)))
        {
            mending = true;
            mended = false;
            step = 0f;
            Prompt = "";
            gm.AnnounceMsg("DOCKED — THE SHADEKEEPERS ARE ON YOUR HULL");
            SFX.Ui(SFX.Id.Clank, 0.8f);
        }
        asked = false;
        if (!mending) { if (Prompt.Length == 0) Prompt = Keys.Prompt(Key.Use, "DOCK FOR REPAIRS"); return; }
        step -= Time.deltaTime;
        if (step > 0f) return;
        step = 0.3f;
        if (gm.MendShip()) { mended = false; SFX.Ui(SFX.Id.Place, 0.7f, 1.1f); return; }
        step = 4f; // then look her over again while she stays
        if (mended) return;
        mended = true;
        if (Time.time > giftAt)
        {
            giftAt = Time.time + 200f;
            Gather.Take(Loot.Shade, At);
            gm.AnnounceMsg("REPAIRED — AND A LITTLE GLASS FOR THE ROAD");
        }
        else gm.AnnounceMsg("REPAIRED — FLY COOL");
        SFX.Ui(SFX.Id.Confirm, 0.8f);
    }

    static float giftAt = -1f; // they pour more while you're away

    void Rest() { mending = asked = false; if (Prompt.Length > 0) Prompt = ""; }

    void Crowd(float dt)
    {
        foreach (var w in people)
        {
            w.t += dt;
            if (w.speed <= 0f) { w.rig.Tick(Mathf.Repeat(w.t, 13f) < 6f ? FigureRig.Act.Talk : FigureRig.Act.Stand, 0f, dt); continue; }
            // There, a pause, and back.
            float len = (w.b - w.a).magnitude / w.speed, t = Mathf.Repeat(w.t, 2f * len + 8f);
            bool back = t > len + 4f;
            float k = Mathf.Clamp01((back ? t - len - 4f : t) / len);
            bool going = k < 1f;
            w.rig.root.localPosition = back ? Vector3.Lerp(w.b, w.a, k) : Vector3.Lerp(w.a, w.b, k);
            if (going) w.rig.root.localRotation = Quaternion.Slerp(w.rig.root.localRotation, Quaternion.LookRotation(back ? w.a - w.b : w.b - w.a), dt * 5f);
            w.rig.Tick(FigureRig.Act.Stand, going ? w.speed : 0f, dt);
        }
    }

    const string Found = "SUN:PARASOL";

    static void Welcome(GameManager gm)
    {
        if (Campaign.HasFlag(Found)) return;
        Campaign.SetFlag(Found);
        Progression.Refund(Reward);
        Progression.Flush();
        gm.AnnounceMsg("PARASOL — FEW COME THIS CLOSE   +" + Reward + " CR");
        SFX.Ui(SFX.Id.Coin, 0.9f);
    }

    // ── What they say ────────────────────────────────────────────────────────
    // Each once, in order (flags "SUN:OKE:n"), then the last for ever.

    static readonly string[][] Oke =
    {
        new[] { "KEEPER OKE|You came down with your paint still on. Good shield. Set her on the ring and we'll see to the rest.",
                "KEEPER OKE|This is Parasol. Two hundred of us, one mirror. Mind the edge of the shade. It isn't a line you cross twice." },
        new[] { "KEEPER OKE|People ask why we live here. The star gives away more in a minute than your whole system burns in a year. Somebody should be standing near it with a cup." },
        new[] { "KEEPER OKE|The ring under us is the loom. The mirror feeds it light and it spins that into jars. Every lamp you ever passed in the dark might be ours. We don't sign them." },
        new[] { "KEEPER OKE|Our children draw the sky black with one white hole in it. I tell them that from anywhere else it's the other way about. They think I'm being kind." },
        new[] { "KEEPER OKE|When one of us dies we take them past the rim and let go. It's the only grave I know that keeps other people warm." },
        new[] { "KEEPER OKE|Shade's yours as long as you want it, pilot." },
    };
    static readonly string[][] Wick =
    {
        new[] { "WICK|Ha! A block-ship! Does it fly like it looks? Mine's a teapot on an umbrella, so I'm asking as a friend." },
        new[] { "WICK|Trick of the trade: never dive at her. Go round, let her pull you round, and keep your engines for the climb. She takes the ones who point." },
        new[] { "WICK|I went down to eighty metres once. On a bet. You can hear it through the hull, like a crowd in another room. I won a hat." },
        new[] { "WICK|Umbrella down, pilot. That's what we say. It means be careful." },
    };

    // What this one says next; null if it isn't one of ours (Campaign.Hail).
    public static string[] Talk(string who)
    {
        var all = who == "KEEPER OKE" ? Oke : who == "WICK" ? Wick : null;
        if (all == null) return null;
        string key = who == "WICK" ? "SUN:WICK:" : "SUN:OKE:";
        int i = 0;
        while (i < all.Length - 1 && Campaign.HasFlag(key + i)) i++;
        if (i < all.Length - 1) Campaign.SetFlag(key + i);
        return all[i];
    }
}
