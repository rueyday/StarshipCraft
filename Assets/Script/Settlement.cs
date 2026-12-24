using System.Collections.Generic;
using UnityEngine;

// The people on each world. A settlement is one mesh of buildings on a level
// plate of ground, with box colliders you can crash into or hide behind, and a
// few craft going about their day. Who built it follows the story:
//   Titanhold  — the Ninth Foundry's desert cities: domes, docking bays, stacks
//   Korrath    — the Concord's breadbasket: farm towns, silos, landing pads
//   Vessa      — ice-bound shipyards: hangars, cranes, sunken domes
//   Lumen Vash — the Hollow Choir: glowing spires around a resonance hall
//   Emberfall, Umbra Vash — silenced worlds. Same cities, nobody home: broken
//                walls, no light in any window, nothing moving. Keep them dark.
public class Settlement : MonoBehaviour
{
    public string Name;
    public Vector2 Home;     // canonical position, metres from the surface centre
    public float Radius, Ground;
    public const float Roof = 85f; // clear this and you clear nearly every roof

    enum Piece { House, Block, Tower, Pad, Bay, Silo, Stack, Spire, Hangar, Mast, Arcology, RingTower, Twin }

    class Style
    {
        public Color[] walls;
        public Color trim, plaza, lit, dark, accent;
        public Piece[] pieces;   // repeats weight the draw
        public Piece[] core = { Piece.Arcology, Piece.RingTower, Piece.Twin, Piece.Twin, Piece.Tower, Piece.Block };
        public Piece landmark;
        public bool ruined, walled;
        public string[] names;
    }

    static Color RGB(float r, float g, float b) => new Color(r, g, b, 1f);

    static Style StyleOf(WeatherKind k)
    {
        var warm = KitMesh.Glow(RGB(1f, 0.72f, 0.35f));
        var hole = RGB(0.05f, 0.05f, 0.06f);
        switch (k)
        {
            case WeatherKind.Dust: return new Style
            {
                walls = new[] { RGB(0.78f, 0.64f, 0.44f), RGB(0.7f, 0.55f, 0.36f), RGB(0.84f, 0.72f, 0.54f) },
                trim = RGB(0.4f, 0.3f, 0.2f), plaza = RGB(0.62f, 0.49f, 0.32f), lit = warm, dark = hole,
                accent = KitMesh.Glow(RGB(1f, 0.4f, 0.12f)), walled = true, landmark = Piece.RingTower,
                pieces = new[] { Piece.House, Piece.House, Piece.House, Piece.House, Piece.Block, Piece.Tower,
                                 Piece.Bay, Piece.Mast, Piece.Mast, Piece.Stack },
                names = new[] { "NINTH FOUNDRY", "DRY ANCHORAGE", "TALLOW GATE", "SIXFOLD", "OXIDE", "HALE'S REST", "LOW KILN", "CINDERMARK" },
            };
            case WeatherKind.Snow: return new Style
            {
                walls = new[] { RGB(0.62f, 0.67f, 0.73f), RGB(0.5f, 0.55f, 0.62f), RGB(0.72f, 0.76f, 0.8f) },
                trim = RGB(0.25f, 0.3f, 0.36f), plaza = RGB(0.6f, 0.65f, 0.72f), lit = warm, dark = hole,
                accent = KitMesh.Glow(RGB(0.35f, 0.8f, 1f)), landmark = Piece.Arcology,
                pieces = new[] { Piece.Hangar, Piece.House, Piece.House, Piece.Block, Piece.Block, Piece.Pad,
                                 Piece.Mast, Piece.Tower },
                names = new[] { "SLIPWAY ONE", "COLDHARBOR", "RIME DOCK", "KEEL STATION", "WHITE BERTH", "THE LEE", "FROSTLINE", "SPAR" },
            };
            case WeatherKind.Cloud: return new Style
            {
                walls = new[] { RGB(0.74f, 0.7f, 0.6f), RGB(0.6f, 0.56f, 0.47f), RGB(0.66f, 0.7f, 0.66f) },
                trim = RGB(0.3f, 0.36f, 0.26f), plaza = RGB(0.44f, 0.41f, 0.33f), lit = warm, dark = hole,
                accent = KitMesh.Glow(RGB(0.4f, 0.75f, 1f)), landmark = Piece.Arcology,
                pieces = new[] { Piece.House, Piece.House, Piece.House, Piece.Silo, Piece.Silo, Piece.Block,
                                 Piece.Block, Piece.Pad, Piece.Tower },
                names = new[] { "GRANARY", "MILLRACE", "LONG ACRE", "TERN HOLLOW", "HARROWGATE", "SEVEN PONDS", "STONE RING", "FALLOW" },
            };
            case WeatherKind.Aurora: return new Style
            {
                walls = new[] { RGB(0.5f, 0.62f, 0.64f), RGB(0.38f, 0.5f, 0.54f), RGB(0.62f, 0.72f, 0.72f) },
                trim = RGB(0.2f, 0.32f, 0.34f), plaza = RGB(0.3f, 0.44f, 0.45f),
                lit = KitMesh.Glow(RGB(0.5f, 1f, 0.85f)), dark = hole,
                accent = KitMesh.Glow(RGB(0.4f, 1f, 0.8f)), landmark = Piece.Spire,
                core = new[] { Piece.Spire, Piece.RingTower, Piece.RingTower, Piece.Arcology, Piece.Tower },
                pieces = new[] { Piece.Spire, Piece.Spire, Piece.House, Piece.House, Piece.House, Piece.Tower, Piece.Pad },
                names = new[] { "FIRST VOICE", "UNISON", "THE LOW CHOIR", "ANTIPHON", "DESCANT", "STILLWATER", "CADENCE", "REFRAIN" },
            };
            case WeatherKind.Ember: return new Style
            {
                walls = new[] { RGB(0.24f, 0.2f, 0.19f), RGB(0.3f, 0.24f, 0.21f), RGB(0.18f, 0.16f, 0.16f) },
                trim = RGB(0.13f, 0.11f, 0.11f), plaza = RGB(0.16f, 0.13f, 0.12f), lit = hole, dark = hole,
                accent = hole, ruined = true, landmark = Piece.Spire,
                pieces = new[] { Piece.House, Piece.House, Piece.Block, Piece.Block, Piece.Tower, Piece.Spire },
                names = new[] { "SILENT CHOIR", "ASHFALL", "LAST NOTE", "HUSH", "THE EMPTY PEWS", "CHAR", "UNSUNG", "MUTE" },
            };
            default: return new Style // the Quiet
            {
                walls = new[] { RGB(0.3f, 0.3f, 0.32f), RGB(0.24f, 0.24f, 0.26f), RGB(0.36f, 0.35f, 0.36f) },
                trim = RGB(0.16f, 0.16f, 0.18f), plaza = RGB(0.2f, 0.2f, 0.21f), lit = hole, dark = hole,
                accent = hole, ruined = true, landmark = Piece.Spire,
                pieces = new[] { Piece.Spire, Piece.House, Piece.House, Piece.Block, Piece.Tower },
                names = new[] { "THE TWIN", "NOTHING LEFT", "UNNAMED", "STOPPED CLOCK", "NO ANSWER", "PALE STREETS", "THE GAP", "AFTER" },
            };
        }
    }

    public static Color Plaza(WeatherKind k) => StyleOf(k).plaza;
    public static bool Ruined(WeatherKind k) => StyleOf(k).ruined;

    // Builds the town around local (0,0,0); the owner places it on its plate.
    public static Settlement Create(Transform parent, WeatherKind kind, int index, Vector2 home,
                                    float radius, float ground, int seed, Material mat)
    {
        var st = StyleOf(kind);
        var go = new GameObject("Town " + st.names[index % st.names.Length]);
        go.transform.SetParent(parent, false);
        var s = go.AddComponent<Settlement>();
        s.Name = st.names[index % st.names.Length];
        s.Home = home;
        s.Radius = radius;
        s.Ground = ground;

        var rng = new System.Random(seed);
        var k = new KitMesh(14f);
        s.Layout(k, st, rng, index == 0);

        s.mesh = k.Build(go.name);
        go.AddComponent<MeshFilter>().sharedMesh = s.mesh;
        go.AddComponent<MeshRenderer>().sharedMaterial = mat;
        foreach (var solid in k.Solids)
        {
            var c = new GameObject("Wall");
            c.transform.SetParent(go.transform, false);
            c.transform.localPosition = solid.center;
            c.transform.localRotation = Quaternion.Euler(0f, solid.yaw, 0f);
            c.AddComponent<BoxCollider>().size = solid.size;
        }
        if (!st.ruined) s.AddTraffic(st, rng, mat, index == 0 ? 12 : 5);
        return s;
    }

    static float Range(System.Random rng, float a, float b) => a + (b - a) * (float)rng.NextDouble();

    // Streets: concentric rings cut by a cross of avenues, tallest in the middle.
    void Layout(KitMesh k, Style st, System.Random rng, bool capital)
    {
        Raise(k, st, st.landmark, Vector3.zero, 0f, capital ? 1.9f : 1.2f, rng);
        // Small towns pack tighter, or a handful of buildings sits on a bare lot.
        float lot = capital ? 34f : 27f, street = capital ? 13f : 9f;
        for (float r = capital ? 62f : 42f; r < Radius - (capital ? 22f : 12f); r += lot)
        {
            int n = Mathf.FloorToInt(2f * Mathf.PI * r / lot);
            for (int i = 0; i < n; i++)
            {
                float a = (i + Range(rng, -0.12f, 0.12f)) / n * Mathf.PI * 2f;
                float avenue = Mathf.Abs(Mathf.Sin(a * 2f)) * r * 0.5f; // metres off the nearest avenue
                if (avenue < street || rng.NextDouble() < 0.12) continue;
                Vector3 at = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * r;
                float scale = Mathf.Lerp(1.25f, 0.75f, r / Radius) * Range(rng, 0.85f, 1.15f);
                // Downtown is towers; it thins to houses and yards at the edge.
                bool downtown = rng.NextDouble() < Mathf.Lerp(capital ? 1.15f : 0.6f, 0f, r / (Radius * 0.75f));
                var from = downtown ? st.core : st.pieces;
                Raise(k, st, from[rng.Next(from.Length)], at, 90f - a * Mathf.Rad2Deg, scale, rng);
            }
        }
        // Street lamps down the avenues (dead posts in a silenced city).
        for (float r = 34f; r < Radius; r += 26f)
            for (int q = 0; q < 4; q++)
                for (int side = -1; side <= 1; side += 2)
                {
                    Vector3 at = KitMesh.Turn(q * 90f, new Vector3(side * 8f, 0f, r));
                    k.Cyl(at, 0.3f, 0.2f, 6f, 5, st.trim);
                    k.Box(at + Vector3.up * 6f, new Vector3(1.1f, 0.7f, 1.1f), 0f, st.lit);
                }
        if (st.walled && capital) CityWall(k, st);
    }

    void CityWall(KitMesh k, Style st)
    {
        const int n = 40;
        float r = Radius - 6f, len = 2f * Mathf.PI * r / n + 1f;
        for (int i = 0; i < n; i++)
        {
            float deg = (i + 0.5f) * 360f / n;
            if (Mathf.Abs(Mathf.DeltaAngle(deg * 4f, 0f)) < 40f) continue; // four gates
            Vector3 at = KitMesh.Turn(deg, Vector3.forward * r);
            var size = new Vector3(len, 11f, 5f);
            k.Box(at, size, deg, st.walls[1], 0.94f);
            k.Solidify(at, size, deg);
            if (i % 3 == 0) k.Box(at + Vector3.up * 11f, new Vector3(6f, 4f, 7f), deg, st.trim);
        }
    }

    void Raise(KitMesh k, Style st, Piece piece, Vector3 at, float yaw, float s, System.Random rng)
    {
        Color wall = st.walls[rng.Next(st.walls.Length)];
        wall *= Range(rng, 0.9f, 1.08f);
        wall.a = 1f;
        float lit = st.ruined ? 0f : 0.7f;
        if (st.ruined)
        {
            // What's left: some of it down to rubble, the rest cut short.
            for (int i = 0; i < 3; i++)
                k.Rock(at + new Vector3(Range(rng, -13f, 13f), 0f, Range(rng, -13f, 13f)), Range(rng, 1.5f, 4f), rng, wall);
            if (rng.NextDouble() < 0.25) return;
            s *= Range(rng, 0.55f, 1f);
        }

        switch (piece)
        {
            case Piece.House:
            {
                float r = 9f * s, h = 6f * s;
                k.Cyl(at, r * 1.05f, r, h, 12, wall);
                if (!st.ruined || rng.NextDouble() < 0.4) k.Dome(at + Vector3.up * h, r, r * 0.62f, 12, wall);
                k.WindowRing(at, r * 1.03f, h * 0.55f, 7, 1.6f, 1.5f, st.lit, st.dark, lit, rng);
                Vector3 porch = at + KitMesh.Turn(yaw, Vector3.back * r);
                k.Box(porch, new Vector3(5f, 4.6f, 5f) * s, yaw, st.trim, 0.9f);
                if (rng.NextDouble() < 0.5) // an annex, so no two read the same
                {
                    Vector3 side = at + KitMesh.Turn(yaw, Vector3.right * r * 1.15f);
                    k.Cyl(side, r * 0.55f, r * 0.5f, h * 0.7f, 10, wall);
                    if (!st.ruined) k.Dome(side + Vector3.up * h * 0.7f, r * 0.5f, r * 0.32f, 10, wall);
                }
                // Condensers, a power line and a dish: lived in, and wired up.
                k.Cyl(at, r * 1.12f, r * 1.12f, 0.8f, 12, st.trim);
                k.Box(at + KitMesh.Turn(yaw, new Vector3(r * 0.75f, 0f, -r * 0.85f)), new Vector3(2.2f, 2.6f, 1.8f), yaw, st.trim);
                k.Cyl(at + KitMesh.Turn(yaw, new Vector3(-r * 0.8f, 0f, r * 0.7f)), 0.7f, 0.7f, h + 3f, 6, st.trim);
                k.Box(at + KitMesh.Turn(yaw, new Vector3(-r * 0.8f, h + 3f, r * 0.7f)), Vector3.one * 0.7f, 0f, st.accent);
                k.Solidify(at, new Vector3(r * 1.7f, h + r * 0.5f, r * 1.7f), yaw);
                break;
            }
            case Piece.Block:
            {
                float w = Range(rng, 15f, 21f) * s, h = Range(rng, 16f, 40f) * s;
                Vector3 foot = at;
                int tiers = 1 + rng.Next(3);
                for (int i = 0; i < tiers; i++)
                {
                    var size = new Vector3(w, h, w * 0.85f);
                    k.Box(foot, size, yaw, wall);
                    k.Windows(foot, size, yaw, Mathf.Clamp(Mathf.RoundToInt(h / 5f), 1, 8), 4, st.lit, st.dark, lit * 0.7f, rng);
                    k.Box(foot + Vector3.up * h, new Vector3(w * 1.06f, 1f, w * 0.91f), yaw, st.trim);
                    k.Solidify(foot, size, yaw);
                    foot += Vector3.up * (h + 1f);
                    if (i == tiers - 1) break;
                    w *= 0.68f; h *= 0.5f;
                }
                Trim(k, st, at, w, yaw, foot, rng);
                if (!st.ruined)
                {
                    k.Cyl(foot, 0.4f, 0.15f, 9f, 5, st.trim);
                    k.Box(foot + Vector3.up * 9f, Vector3.one * 0.9f, 0f, st.accent);
                }
                break;
            }
            case Piece.Tower:
            {
                float r = 6f * s, h = Range(rng, 34f, 60f) * s;
                k.Cyl(at, r, r * 0.7f, h, 12, wall);
                for (float y = 7f; y < h - 6f; y += 7f)
                    k.WindowRing(at, Mathf.Lerp(r, r * 0.7f, y / h), y, 6, 1.4f, 2.2f, st.lit, st.dark, lit, rng);
                k.Cyl(at + Vector3.up * h * 0.62f, r * 1.4f, r * 1.4f, 2f, 12, st.trim);
                k.Solidify(at, new Vector3(r * 1.6f, h, r * 1.6f));
                if (st.ruined) break;
                k.Cyl(at + Vector3.up * h, r * 0.8f, r * 1.7f, 4f, 12, st.trim);        // control deck
                k.WindowRing(at + Vector3.up * h, r * 1.45f, 2.6f, 12, 2.2f, 1.6f, st.lit, st.dark, 1f, rng);
                k.Dome(at + Vector3.up * (h + 4f), r * 1.6f, r * 0.8f, 12, wall);
                k.Cyl(at + Vector3.up * (h + 4f + r * 0.7f), 0.4f, 0.1f, 12f, 5, st.trim);
                k.Solidify(at + Vector3.up * h, new Vector3(r * 2.8f, 6f, r * 2.8f));
                break;
            }
            case Piece.Arcology: // a city block standing on end: turning tiers, light in every joint
            {
                float r = 13f * s, y = 0f;
                int tiers = 4 + rng.Next(3);
                k.Cyl(at, r * 1.35f, r * 1.2f, 3f, 8, st.trim, yaw);
                for (int i = 0; i < tiers; i++)
                {
                    float hh = Range(rng, 11f, 17f) * s * (1f - i * 0.08f), top = r * 0.9f;
                    k.Cyl(at + Vector3.up * y, r, top, hh, 6, wall, yaw + i * 30f);
                    for (float w = 3f; w < hh - 2f; w += 3.6f) // storeys
                        k.WindowRing(at + Vector3.up * y, Mathf.Lerp(r, top, w / hh) * 0.93f, w, 18, 1.5f, 1.1f, st.lit, st.dark, lit, rng);
                    y += hh;
                    k.Cyl(at + Vector3.up * y, top * 0.86f, top * 0.86f, 1.6f, 6, st.accent, yaw + i * 30f);
                    y += 1.6f;
                    if (i % 2 == 1 && !st.ruined) // a garden deck hung off one side, with its own lamps
                    {
                        Vector3 deck = at + KitMesh.Turn(yaw + i * 70f, Vector3.forward * r * 1.15f) + Vector3.up * y;
                        k.Cyl(deck - Vector3.up * 3f, 1.5f, r * 0.6f, 3f, 10, st.trim);
                        k.WindowRing(deck - Vector3.up * 3f, r * 0.58f, 2.6f, 10, 1.4f, 0.7f, st.accent, st.dark, 1f, rng);
                    }
                    r *= 0.84f;
                }
                for (int i = 0; i < 3; i++) // buttress fins, a light strip up each spine
                {
                    float deg = yaw + 30f + i * 120f;
                    Vector3 dir = KitMesh.Turn(deg, Vector3.forward);
                    k.Box(at + dir * 16f * s, new Vector3(1.6f, y * 0.72f, 7f * s), deg, st.trim, 0.35f, -dir * 6f * s);
                    k.Box(at + dir * 19.7f * s, new Vector3(0.5f, y * 0.7f, 0.5f), deg, st.accent, 1f, -dir * 8.4f * s);
                }
                Crown(k, st, at + Vector3.up * y, r, rng);
                k.Solidify(at, new Vector3(22f * s, y * 0.5f, 22f * s), yaw);
                k.Solidify(at + Vector3.up * y * 0.5f, new Vector3(16f * s, y * 0.5f, 16f * s), yaw);
                break;
            }
            case Piece.RingTower: // slim core carrying wide lit rings on struts
            {
                float r = 5.5f * s, h = Range(rng, 46f, 66f) * s;
                k.Cyl(at, r * 2.2f, r * 1.3f, 6f * s, 12, st.trim);
                k.Cyl(at, r, r * 0.75f, h, 12, wall);
                for (float w = 8f * s; w < h - 5f; w += 4.5f)
                    k.WindowRing(at, Mathf.Lerp(r, r * 0.75f, w / h), w, 8, 1.2f, 1.8f, st.lit, st.dark, lit, rng);
                int rings = 2 + rng.Next(3);
                for (int i = 0; i < rings; i++)
                {
                    if (st.ruined && rng.NextDouble() < 0.5) continue;
                    float yy = h * (0.4f + 0.55f * i / rings), rr = r * Range(rng, 2f, 3f) * (1f - i * 0.12f);
                    Vector3 mid = at + Vector3.up * yy;
                    k.Cyl(mid, rr * 0.8f, rr, 1.6f, 20, st.trim);
                    k.Cyl(mid + Vector3.up * 1.6f, rr, rr, 2.6f, 20, wall);
                    k.WindowRing(mid, rr, 2.9f, 20, rr * 0.22f, 1.3f, st.lit, st.dark, st.ruined ? 0f : 0.9f, rng);
                    k.Cyl(mid + Vector3.up * 4.2f, rr * 0.97f, rr * 0.7f, 1.4f, 20, st.trim);
                    for (int j = 0; j < 4; j++)
                    {
                        Vector3 dir = KitMesh.Turn(yaw + j * 90f, Vector3.forward);
                        k.Box(at + dir * r * 0.8f + Vector3.up * (yy - 7f * s), new Vector3(0.9f, 7f * s, 0.9f), yaw + j * 90f, st.trim, 1f, dir * rr * 0.6f);
                    }
                    k.Solidify(mid, new Vector3(rr * 1.6f, 5f, rr * 1.6f), yaw);
                }
                Crown(k, st, at + Vector3.up * h, r * 0.9f, rng);
                k.Solidify(at, new Vector3(r * 1.7f, h, r * 1.7f), yaw);
                break;
            }
            case Piece.Twin: // paired slabs laced together by skybridges
            {
                float w = 9f * s, gap = 9f * s, h0 = Range(rng, 38f, 58f) * s, h1 = h0 * Range(rng, 0.7f, 0.92f);
                k.Box(at, new Vector3(gap * 2f + w * 1.4f, 4f, w * 2f), yaw, st.trim, 0.94f);
                for (int i = 0; i < 2; i++)
                {
                    float hh = i == 0 ? h0 : h1;
                    Vector3 foot = at + KitMesh.Turn(yaw, Vector3.right * (i == 0 ? -gap : gap));
                    var size = new Vector3(w, hh, w * 1.5f);
                    k.Box(foot, size, yaw, wall);
                    k.Windows(foot, size, yaw, Mathf.Clamp(Mathf.RoundToInt(hh / 4.5f), 2, 12), 4, st.lit, st.dark, lit * 0.8f, rng);
                    for (int c = -1; c <= 1; c += 2) // light strips up the outer corners
                        k.Box(foot + KitMesh.Turn(yaw, new Vector3((i == 0 ? -0.5f : 0.5f) * w, 0f, c * w * 0.75f)),
                              new Vector3(0.7f, hh, 0.7f), yaw, st.accent);
                    k.Box(foot + Vector3.up * hh, new Vector3(w * 1.12f, 1.4f, w * 1.62f), yaw, st.trim);
                    Trim(k, st, foot, w, yaw, foot + Vector3.up * (hh + 1.4f), rng);
                    k.Solidify(foot, size, yaw);
                }
                for (int i = 1; i <= 3; i++)
                {
                    if (st.ruined && i > 1) break;
                    Vector3 mid = at + Vector3.up * h1 * i * 0.27f;
                    var size = new Vector3(gap * 2f - w, 3.4f, 4.5f);
                    k.Box(mid, size, yaw, st.trim);
                    k.Windows(mid, size, yaw, 1, 5, st.lit, st.dark, st.ruined ? 0f : 1f, rng);
                    k.Solidify(mid, size, yaw);
                }
                break;
            }
            case Piece.Pad:
                Pad(k, st, at, 15f * s, yaw, rng, 0.6);
                break;
            case Piece.Bay: // open-topped docking bay sunk behind a round wall
            {
                float r = 16f * s;
                Pad(k, st, at, r * 0.75f, yaw, rng, 0.75);
                const int n = 14;
                for (int i = 0; i < n; i++)
                {
                    float deg = i * 360f / n;
                    if (i == 0) continue; // the way in
                    Vector3 p = at + KitMesh.Turn(yaw + deg, Vector3.back * r);
                    var size = new Vector3(2f * Mathf.PI * r / n + 0.8f, 8f * s, 3f);
                    k.Box(p, size, yaw + deg, wall, 0.95f);
                    k.Solidify(p, size, yaw + deg);
                }
                break;
            }
            case Piece.Silo:
                for (int i = 0; i < 3; i++)
                {
                    Vector3 p = at + KitMesh.Turn(yaw + i * 120f, Vector3.forward * 7.5f * s);
                    float h = Range(rng, 16f, 26f) * s;
                    k.Cyl(p, 5f * s, 5f * s, h, 12, wall);
                    k.Dome(p + Vector3.up * h, 5f * s, 3f * s, 12, st.trim);
                    k.Cyl(p + Vector3.up * h * 0.5f, 5.3f * s, 5.3f * s, 1f, 12, st.trim);
                    k.Solidify(p, new Vector3(8.5f * s, h + 2f, 8.5f * s));
                }
                k.Box(at, new Vector3(9f, 6f, 9f) * s, yaw, wall);
                k.Windows(at, new Vector3(9f, 6f, 9f) * s, yaw, 1, 3, st.lit, st.dark, lit, rng);
                break;
            case Piece.Stack: // foundry: a works with two burning chimneys
            {
                var size = new Vector3(24f, 13f, 17f) * s;
                k.Box(at, size, yaw, st.trim, 0.92f);
                k.Windows(at, size * 1.001f, yaw, 2, 5, st.accent, st.dark, lit, rng);
                k.Solidify(at, size, yaw);
                for (int i = -1; i <= 1; i += 2)
                {
                    Vector3 p = at + KitMesh.Turn(yaw, new Vector3(i * 7f * s, 0f, 0f));
                    float h = Range(rng, 34f, 52f) * s;
                    k.Cyl(p, 4f * s, 2.6f * s, h, 12, wall);
                    k.Cyl(p + Vector3.up * h, 3f * s, 3f * s, 1.4f, 12, st.accent);
                    k.Cyl(p + Vector3.up * h * 0.7f, 3.8f * s, 3.8f * s, 1.2f, 12, st.trim);
                    k.Solidify(p, new Vector3(6f * s, h, 6f * s));
                }
                break;
            }
            case Piece.Spire: // Choir work: a fluted needle with rings of light
            {
                float r = 6.5f * s, h = Range(rng, 40f, 62f) * s;
                k.Cyl(at, r * 1.7f, r * 1.4f, 3f, 8, st.trim);
                k.Cyl(at, r, st.ruined ? r * 0.55f : 0.3f, h, 6, wall, yaw);
                for (int i = 1; i <= 4; i++)
                {
                    float y = h * i / 5f, rr = Mathf.Lerp(r, st.ruined ? r * 0.55f : 0.3f, i / 5f) + 0.5f;
                    k.Cyl(at + Vector3.up * y, rr, rr, 0.9f, 6, st.accent, yaw);
                }
                for (int i = 0; i < 3; i++) // buttress fins leaning in
                {
                    Vector3 dir = KitMesh.Turn(yaw + i * 120f, Vector3.forward);
                    k.Box(at + dir * r * 1.7f, new Vector3(1.4f, h * 0.45f, 4f * s), yaw + i * 120f, wall, 0.3f, -dir * r * 0.9f);
                }
                k.Solidify(at, new Vector3(r * 1.5f, h * 0.8f, r * 1.5f), yaw);
                break;
            }
            case Piece.Hangar: // shipyard: long vaulted shed beside a gantry crane
            {
                var size = new Vector3(20f, 9f, 26f) * s;
                k.Box(at, size, yaw, wall);
                k.Box(at + Vector3.up * size.y, new Vector3(size.x, 5f * s, size.z), yaw, st.trim, 0.55f);
                k.Windows(at, size, yaw, 1, 6, st.lit, st.dark, lit, rng);
                k.Solidify(at, new Vector3(size.x, size.y + 4f * s, size.z), yaw);
                Vector3 crane = at + KitMesh.Turn(yaw, Vector3.right * 14.5f * s);
                k.Box(crane, new Vector3(2f, 26f * s, 2f), yaw, st.trim);
                k.Box(crane + Vector3.up * 26f * s, new Vector3(22f * s, 1.6f, 2f), yaw, st.trim);
                k.Box(crane + Vector3.up * (26f * s + 1.6f), Vector3.one * 1.2f, 0f, st.accent);
                k.Solidify(crane, new Vector3(2.4f, 26f * s, 2.4f), yaw);
                break;
            }
            case Piece.Mast: // moisture and comms masts between the houses
                for (int i = 0; i < 3; i++)
                {
                    Vector3 p = at + new Vector3(Range(rng, -11f, 11f), 0f, Range(rng, -11f, 11f));
                    float h = Range(rng, 9f, 17f);
                    k.Cyl(p, 1.5f, 0.5f, h, 7, st.trim);
                    for (int j = 1; j <= 3; j++) k.Cyl(p + Vector3.up * h * j * 0.24f, 1.5f, 1.5f, 0.6f, 7, wall);
                    k.Box(p + Vector3.up * h, new Vector3(0.7f, 0.7f, 0.7f), 0f, st.accent);
                }
                break;
        }
    }

    // Rooftop machinery: plant rooms, ducts, a dish. What makes a box a building.
    static void Trim(KitMesh k, Style st, Vector3 at, float w, float yaw, Vector3 roof, System.Random rng)
    {
        for (int i = 0; i < 4; i++)
        {
            Vector3 p = roof + KitMesh.Turn(yaw, new Vector3(Range(rng, -0.32f, 0.32f), 0f, Range(rng, -0.32f, 0.32f)) * w);
            var size = new Vector3(Range(rng, 1.2f, 0.3f * w), Range(rng, 1f, 3.6f), Range(rng, 1.2f, 0.3f * w));
            k.Box(p, size, yaw, i % 2 == 0 ? st.trim : st.walls[0], 0.92f);
        }
        if (rng.NextDouble() < 0.5)
        {
            Vector3 d = roof + KitMesh.Turn(yaw, new Vector3(0.3f, 0f, 0.3f) * w);
            k.Cyl(d, 0.4f, 0.4f, 3f, 6, st.trim);
            k.Cyl(d + Vector3.up * 3f, 0.3f, 2.4f, 1.3f, 10, st.walls[0]);
        }
    }

    // The top of a tall tower: stepped cap, mast cluster, beacon.
    static void Crown(KitMesh k, Style st, Vector3 top, float r, System.Random rng)
    {
        k.Cyl(top, r * 1.25f, r * 0.95f, 2.4f, 10, st.trim);
        if (st.ruined) return;
        k.Cyl(top + Vector3.up * 2.4f, r * 0.7f, r * 0.45f, 4f, 10, st.walls[0]);
        k.Cyl(top + Vector3.up * 6.4f, r * 0.5f, r * 0.5f, 0.8f, 10, st.accent);
        float mast = Range(rng, 12f, 22f);
        k.Cyl(top + Vector3.up * 7.2f, 0.7f, 0.12f, mast, 6, st.trim);
        k.Cyl(top + new Vector3(r * 0.25f, 7.2f, 0f), 0.3f, 0.1f, mast * 0.6f, 5, st.trim);
        k.Box(top + Vector3.up * (7.2f + mast), Vector3.one * 1.1f, 0f, st.accent);
    }

    static void Pad(KitMesh k, Style st, Vector3 at, float r, float yaw, System.Random rng, double shipChance)
    {
        k.Cyl(at, r * 1.06f, r, 2f, 16, st.trim);
        k.Solidify(at, new Vector3(r * 1.5f, 2f, r * 1.5f), yaw);
        for (int i = 0; i < 8; i++)
            k.Box(at + KitMesh.Turn(i * 45f, Vector3.forward * r * 0.9f) + Vector3.up * 2f,
                  new Vector3(0.8f, 0.6f, 0.8f), 0f, st.accent);
        if (st.ruined || rng.NextDouble() > shipChance) return;
        // Somebody's freighter, in for the day.
        Vector3 deck = at + Vector3.up * 3.2f;
        float s = r / 15f;
        k.Box(deck, new Vector3(7f, 3f, 13f) * s, yaw, st.walls[0], 0.75f);
        k.Box(deck + KitMesh.Turn(yaw, new Vector3(0f, 1f, -2f) * s), new Vector3(17f, 1f, 6f) * s, yaw, st.trim, 0.8f);
        k.Box(deck + KitMesh.Turn(yaw, new Vector3(0f, 2.8f, 3f) * s), new Vector3(3f, 1.6f, 4f) * s, yaw, st.lit, 0.6f);
        k.Solidify(at + Vector3.up * 2f, new Vector3(8f, 5f, 13f) * s, yaw);
    }

    // ── Traffic: skiffs on the ring roads, haulers above the roofs ───────────

    struct Craft { public Transform t; public float r, y, speed, phase; }
    Craft[] craft;
    Mesh mesh, craftMesh;

    void AddTraffic(Style st, System.Random rng, Material mat, int count)
    {
        var k = new KitMesh(6f);
        k.Box(Vector3.zero, new Vector3(2.4f, 1.2f, 6f), 0f, st.walls[2], 0.7f);
        k.Box(new Vector3(0f, 1.1f, 0.6f), new Vector3(1.4f, 0.8f, 2f), 0f, st.lit, 0.7f);
        k.Box(new Vector3(-1.7f, 0.1f, -1.8f), new Vector3(1f, 1f, 3f), 0f, st.trim);
        k.Box(new Vector3(1.7f, 0.1f, -1.8f), new Vector3(1f, 1f, 3f), 0f, st.trim);
        k.Box(new Vector3(-1.7f, 0.3f, -3.5f), new Vector3(0.7f, 0.6f, 0.5f), 0f, st.accent);
        k.Box(new Vector3(1.7f, 0.3f, -3.5f), new Vector3(0.7f, 0.6f, 0.5f), 0f, st.accent);
        craftMesh = k.Build("Skiff");

        craft = new Craft[count];
        for (int i = 0; i < count; i++)
        {
            var go = new GameObject("Skiff");
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = craftMesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            bool high = i % 2 == 0;
            go.transform.localScale = Vector3.one * (high ? 1.8f : 1f);
            craft[i] = new Craft
            {
                t = go.transform,
                r = high ? Range(rng, Radius * 0.5f, Radius * 1.25f) : Radius + Range(rng, 6f, 22f),
                y = high ? Range(rng, Roof + 5f, Roof + 45f) : 4f,
                speed = Range(rng, 14f, 32f) * (rng.Next(2) == 0 ? -1f : 1f),
                phase = Range(rng, 0f, Mathf.PI * 2f),
            };
        }
        MoveTraffic(0f);
    }

    void Update() { if (craft != null) MoveTraffic(Time.time); }

    void MoveTraffic(float time)
    {
        for (int i = 0; i < craft.Length; i++)
        {
            float a = craft[i].phase + time * craft[i].speed / craft[i].r;
            Vector3 p = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * craft[i].r;
            Vector3 dir = new Vector3(-p.z, 0f, p.x) * Mathf.Sign(craft[i].speed);
            craft[i].t.localPosition = p + Vector3.up * (craft[i].y + Mathf.Sin(time * 0.9f + i) * 0.6f);
            craft[i].t.localRotation = Quaternion.LookRotation(dir);
        }
    }

    void OnDestroy()
    {
        if (mesh != null) Destroy(mesh);
        if (craftMesh != null) Destroy(craftMesh);
    }
}
