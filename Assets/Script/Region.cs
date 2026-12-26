using System.Collections.Generic;
using UnityEngine;

// The countries of a world. Every planet is a patchwork of a few kinds of land
// (Biome: its colours, its shape, what grows on it) laid out as named regions
// several kilometres across, so that somewhere else on the map looks like
// somewhere else. Biome 0 is the world's own ground, what it looks like from
// the capital; the other three are the reasons to leave it.
public enum Growth
{
    None, Scrub, Grass, Forest, Reeds, Heath, IceBlades, Pines, Seracs, Vents, Cactus, Salt, Spires, Scrap,
    Cinders, LavaVents, Charred, Sulphur, Chimes, Crystals, Glowcaps, Lamps, Dust, Glass, Petrified,
}

public class Biome
{
    public string nouns;              // what a region of it is called, '|'-joined
    public Growth growth;
    public Color low, mid, high, steep;
    public float amp = 1f;            // how much of the world's own relief is left
    public float lift;                // metres up or down
    public float rough;               // metres of close, lumpy ground
    public float fang;                // metres of sharp ridges
    public float steps;               // 0-1: worn into terraces
    public float thick = 1f;          // how densely it grows
}

public class Region
{
    public string Name;
    public Vector2 Home;
    public int Kind;                  // index into Biomes.Of
}

public static class Biomes
{
    public const int Count = 4;

    static Color C(float r, float g, float b) => new Color(r, g, b, 1f);

    public static Biome[] Of(WeatherKind k, Color g)
    {
        switch (k)
        {
            case WeatherKind.Dust: return new[]
            {
                new Biome { nouns = "DUNES|SANDS|REACH", growth = Growth.Cactus, thick = 0.7f,
                    low = C(0.5f, 0.36f, 0.2f), mid = g, high = C(0.8f, 0.63f, 0.38f), steep = C(0.42f, 0.28f, 0.16f) },
                new Biome { nouns = "SALT FLATS|PAN|WHITES", growth = Growth.Salt, amp = 0.1f, lift = 2f, rough = 1.5f, thick = 0.6f,
                    low = C(0.76f, 0.72f, 0.66f), mid = C(0.86f, 0.82f, 0.75f), high = C(0.93f, 0.9f, 0.85f), steep = C(0.62f, 0.52f, 0.44f) },
                new Biome { nouns = "BADLANDS|REDS|BREAKS", growth = Growth.Spires, amp = 1.1f, rough = 46f, steps = 0.85f,
                    low = C(0.44f, 0.18f, 0.1f), mid = C(0.6f, 0.26f, 0.14f), high = C(0.76f, 0.43f, 0.25f), steep = C(0.36f, 0.13f, 0.08f) },
                new Biome { nouns = "SCRAPLANDS|BREAKERS|RUST", growth = Growth.Scrap, amp = 0.5f, lift = 4f, rough = 9f, thick = 1.3f,
                    low = C(0.27f, 0.2f, 0.15f), mid = C(0.38f, 0.25f, 0.16f), high = C(0.5f, 0.34f, 0.2f), steep = C(0.24f, 0.16f, 0.11f) },
            };
            case WeatherKind.Snow: return new[]
            {
                new Biome { nouns = "SNOWFIELDS|DRIFTS|WHITE", growth = Growth.IceBlades, thick = 0.7f,
                    low = C(0.62f, 0.7f, 0.8f), mid = g, high = C(0.96f, 0.97f, 1f), steep = C(0.38f, 0.44f, 0.52f) },
                new Biome { nouns = "PINES|TAIGA|WOOD", growth = Growth.Pines, lift = 6f, rough = 14f, thick = 3.6f,
                    low = C(0.42f, 0.5f, 0.52f), mid = C(0.6f, 0.68f, 0.72f), high = C(0.86f, 0.9f, 0.94f), steep = C(0.28f, 0.32f, 0.34f) },
                new Biome { nouns = "SERACS|ICEFALL|GLACIER", growth = Growth.Seracs, lift = 8f, fang = 46f, thick = 1.4f,
                    low = C(0.24f, 0.5f, 0.72f), mid = C(0.42f, 0.68f, 0.86f), high = C(0.8f, 0.92f, 1f), steep = C(0.18f, 0.42f, 0.66f) },
                new Biome { nouns = "HOT SPRINGS|VENTS|BLACKS", growth = Growth.Vents, amp = 0.45f, lift = 0.5f, rough = 13f, thick = 1.1f,
                    low = C(0.17f, 0.18f, 0.2f), mid = C(0.26f, 0.27f, 0.29f), high = C(0.55f, 0.58f, 0.6f), steep = C(0.12f, 0.13f, 0.14f) },
            };
            case WeatherKind.Ember: return new[]
            {
                new Biome { nouns = "ASHLANDS|CINDERS|WASTE", growth = Growth.Cinders, thick = 0.9f,
                    low = C(0.15f, 0.11f, 0.1f), mid = g, high = C(0.25f, 0.21f, 0.2f), steep = C(0.09f, 0.08f, 0.08f) },
                new Biome { nouns = "FIREPOOLS|MELT|FURNACE", growth = Growth.LavaVents, amp = 0.3f, lift = -0.5f, rough = 15f,
                    low = C(0.2f, 0.09f, 0.06f), mid = C(0.13f, 0.08f, 0.07f), high = C(0.2f, 0.13f, 0.11f), steep = C(0.1f, 0.05f, 0.04f) },
                new Biome { nouns = "BURNT WOOD|GALLOWS|STUMPS", growth = Growth.Charred, lift = 5f, rough = 12f, thick = 3f,
                    low = C(0.2f, 0.19f, 0.19f), mid = C(0.28f, 0.27f, 0.26f), high = C(0.4f, 0.38f, 0.37f), steep = C(0.12f, 0.11f, 0.11f) },
                new Biome { nouns = "SULPHURS|YELLOWS|BRIMSTONE", growth = Growth.Sulphur, amp = 0.6f, lift = 3f, rough = 16f, steps = 0.6f,
                    low = C(0.42f, 0.33f, 0.08f), mid = C(0.5f, 0.42f, 0.13f), high = C(0.62f, 0.56f, 0.3f), steep = C(0.26f, 0.15f, 0.06f) },
            };
            case WeatherKind.Aurora: return new[]
            {
                new Biome { nouns = "MEADOWS|LEA|SINGING FIELDS", growth = Growth.Chimes, thick = 1.2f,
                    low = C(0.12f, 0.3f, 0.3f), mid = g, high = C(0.4f, 0.55f, 0.56f), steep = C(0.2f, 0.25f, 0.3f) },
                new Biome { nouns = "CRYSTALS|PRISMS|LATTICE", growth = Growth.Crystals, lift = 6f, rough = 10f, fang = 20f, thick = 1.6f,
                    low = C(0.1f, 0.22f, 0.38f), mid = C(0.16f, 0.3f, 0.48f), high = C(0.44f, 0.6f, 0.76f), steep = C(0.12f, 0.2f, 0.34f) },
                new Biome { nouns = "GLOWCAPS|UNDERWOOD|NIGHT GARDEN", growth = Growth.Glowcaps, lift = 4f, rough = 16f, thick = 1.7f,
                    low = C(0.2f, 0.11f, 0.3f), mid = C(0.29f, 0.16f, 0.38f), high = C(0.46f, 0.32f, 0.54f), steep = C(0.16f, 0.1f, 0.24f) },
                new Biome { nouns = "MIRRORS|SHALLOWS|STILLS", growth = Growth.Lamps, amp = 0.2f, lift = 0.6f, rough = 8f, thick = 1.3f,
                    low = C(0.34f, 0.56f, 0.5f), mid = C(0.5f, 0.7f, 0.62f), high = C(0.7f, 0.84f, 0.76f), steep = C(0.24f, 0.4f, 0.38f) },
            };
            case WeatherKind.Quiet: return new[] // four ways of nothing; do not liven it up
            {
                new Biome { nouns = "PLAIN|EMPTY|EXPANSE", growth = Growth.Dust, thick = 0.4f,
                    low = C(0.09f, 0.09f, 0.1f), mid = g, high = C(0.24f, 0.23f, 0.25f), steep = C(0.17f, 0.17f, 0.19f) },
                new Biome { nouns = "BLACK GLASS|POLISH|DARK", growth = Growth.Glass, amp = 0.35f, rough = 5f, thick = 0.5f,
                    low = C(0.03f, 0.03f, 0.04f), mid = C(0.05f, 0.05f, 0.06f), high = C(0.1f, 0.1f, 0.12f), steep = C(0.08f, 0.08f, 0.1f) },
                new Biome { nouns = "STONE WOOD|STANDING|STUMPS", growth = Growth.Petrified, rough = 8f, thick = 1.7f,
                    low = C(0.12f, 0.12f, 0.12f), mid = C(0.17f, 0.165f, 0.16f), high = C(0.27f, 0.26f, 0.25f), steep = C(0.14f, 0.13f, 0.13f) },
                new Biome { nouns = "WHITE ASH|PALE|BONE", growth = Growth.Dust, amp = 0.6f, lift = 4f, rough = 12f, thick = 0.4f,
                    low = C(0.27f, 0.27f, 0.28f), mid = C(0.36f, 0.36f, 0.37f), high = C(0.46f, 0.46f, 0.47f), steep = C(0.2f, 0.2f, 0.21f) },
            };
            default: return new[]
            {
                new Biome { nouns = "FARMLANDS|DOWNS|SHIRE", growth = Growth.Grass, thick = 1.1f,
                    low = C(0.24f, 0.36f, 0.17f), mid = C(0.33f, 0.4f, 0.2f), high = C(0.5f, 0.47f, 0.36f), steep = C(0.34f, 0.29f, 0.23f) },
                new Biome { nouns = "FOREST|WEALD|WOODS", growth = Growth.Forest, lift = 6f, rough = 18f, thick = 4.2f,
                    low = C(0.11f, 0.22f, 0.1f), mid = C(0.15f, 0.27f, 0.12f), high = C(0.3f, 0.34f, 0.2f), steep = C(0.24f, 0.22f, 0.16f) },
                new Biome { nouns = "FENS|MARSH|WETLANDS", growth = Growth.Reeds, amp = 0.2f, lift = 0.6f, rough = 9f, thick = 2.4f,
                    low = C(0.2f, 0.3f, 0.22f), mid = C(0.28f, 0.38f, 0.24f), high = C(0.42f, 0.46f, 0.28f), steep = C(0.24f, 0.24f, 0.17f) },
                new Biome { nouns = "MOOR|HEATH|FELLS", growth = Growth.Heath, amp = 1.3f, lift = 14f, rough = 26f, fang = 18f, thick = 1.5f,
                    low = C(0.32f, 0.22f, 0.25f), mid = C(0.42f, 0.27f, 0.31f), high = C(0.5f, 0.42f, 0.38f), steep = C(0.27f, 0.25f, 0.25f) },
            };
        }
    }

    // What places on this world get called. A region is one of these and a noun.
    public static string[] Words(WeatherKind k)
    {
        string all;
        switch (k)
        {
            case WeatherKind.Dust: all = "TALLOW|HALE'S|SIXFOLD|BRASS|WIDOW'S|LONG|KILN|THIRSTY|OLD FOUNDRY|SCOUR|HAMMER|TINKER'S|LOW|FARSUN|DRAY|IRON|COPPER|GRIT|SALLOW|NINEMILE"; break;
            case WeatherKind.Snow: all = "RIME|KEEL|HOLLOW|BLUE|PALE|SHIPWRIGHT'S|LONG|COLD|WHALER'S|LEE|SPAR|NORTHING|STILL|GLASS|SLIPWAY|WINTER|OLD BERTH|GULL|FATHOM|DEEP"; break;
            case WeatherKind.Ember: all = "SILENT|ASHEN|LAST|MUTE|UNSUNG|HYMNLESS|BLACK|HUSHED|CHAR|FALLEN|CHOIR'S|DIM|OLD|ORPHAN|SMOTHERED|DEAD|HOLLOW|WIDE|RED|BROKEN"; break;
            case WeatherKind.Aurora: all = "UNISON|LOW|HIGH|DESCANT|CADENCE|FIRST|SOFT|STILLWATER|CANTOR'S|GREEN|WANDERING|REFRAIN|ECHO|BRIGHT|DEEP|SLOW|MORNING|CHORAL|OPEN|TWICE-SUNG"; break;
            case WeatherKind.Quiet: all = "UNNAMED|FIRST|SECOND|THIRD|STOPPED|LOST|NEAR|FAR|WRONG|OTHER|LEFT|LATE|FORMER|UNFINISHED|SHUT|LONELY|MISSING|GREY|LEVEL|FINAL"; break;
            default: all = "TERN|HANNO'S|MILLER'S|LONG|ORSO'S|HARROW|SEVENFOLD|STONE|FALLOW|HERON|OLD|LOW|GREEN|RAINY|EAST|WICKER|SEEDSMAN'S|BRAMBLE|HIGH|MISTY"; break;
        }
        return all.Split('|');
    }

    // Regions on a jittered grid, so none is a sliver. The one round the capital
    // is always the world's own ground, and its neighbours never are.
    public static List<Region> Lay(WeatherKind kind, Color ground, float loop, Vector2 capital, System.Random rng)
    {
        var list = new List<Region>();
        var biomes = Of(kind, ground);
        var words = Words(kind);
        var used = new HashSet<string>();
        int side = Mathf.Max(3, Mathf.RoundToInt(loop / 6200f)), at = rng.Next(60);
        float size = loop / side;
        for (int z = 0; z < side; z++)
            for (int x = 0; x < side; x++)
            {
                // Built outwards from the capital, wrapping round.
                bool home = x == 0 && z == 0;
                var p = capital + new Vector2(x, z) * size;
                if (!home) p += new Vector2((float)rng.NextDouble() - 0.5f, (float)rng.NextDouble() - 0.5f) * size * 0.55f;
                bool beside = (x <= 1 || x == side - 1) && (z <= 1 || z == side - 1);
                int kindHere = home ? 0 : beside ? 1 + (x * 2 + z + at) % 3 : (x + z * 2 + at + rng.Next(2)) % Count;
                var nouns = biomes[kindHere].nouns.Split('|');
                string name = "";
                for (int tries = 0; tries < 80; tries++)
                {
                    string word = words[rng.Next(words.Length)];
                    name = "THE " + word + " " + nouns[rng.Next(nouns.Length)];
                    if (used.Add(name)) break;
                }
                list.Add(new Region { Name = name, Home = p, Kind = kindHere });
            }
        return list;
    }
}

// A periodic picture of the world at one sample every Stride cells. Broad noise
// has nothing to show between them, so it is worked out here and drawn up
// smoothly (Catmull-Rom) to the full grid: a sixteenth of the arithmetic.
public class CoarseField
{
    public const int Stride = 4;
    public readonly int n;
    public readonly float[] v;

    public CoarseField(int cells) { n = cells / Stride; v = new float[n * n]; }

    // One full-resolution row, `into` being cells long.
    public void Row(int z, float[] into)
    {
        int cz = z / Stride;
        float a, b, c, d;
        Weights((z % Stride) / (float)Stride, out a, out b, out c, out d);
        int r0 = Wrap(cz - 1) * n, r1 = Wrap(cz) * n, r2 = Wrap(cz + 1) * n, r3 = Wrap(cz + 2) * n;
        float p0 = At(r0, r1, r2, r3, n - 1, a, b, c, d), p1 = At(r0, r1, r2, r3, 0, a, b, c, d);
        float p2 = At(r0, r1, r2, r3, 1 % n, a, b, c, d);
        for (int x = 0; x < n; x++)
        {
            float p3 = At(r0, r1, r2, r3, (x + 2) % n, a, b, c, d);
            for (int i = 0; i < Stride; i++)
            {
                float e, f, g, h;
                Weights(i / (float)Stride, out e, out f, out g, out h);
                into[x * Stride + i] = p0 * e + p1 * f + p2 * g + p3 * h;
            }
            p0 = p1; p1 = p2; p2 = p3;
        }
    }

    float At(int r0, int r1, int r2, int r3, int x, float a, float b, float c, float d)
        => v[r0 + x] * a + v[r1 + x] * b + v[r2 + x] * c + v[r3 + x] * d;

    public static void Weights(float t, out float a, out float b, out float c, out float d)
    {
        float t2 = t * t, t3 = t2 * t;
        a = -0.5f * t3 + t2 - 0.5f * t;
        b = 1.5f * t3 - 2.5f * t2 + 1f;
        c = -1.5f * t3 + 2f * t2 + 0.5f * t;
        d = 0.5f * t3 - 0.5f * t2;
    }

    int Wrap(int i) { i %= n; return i < 0 ? i + n : i; }

    // Straight-line reading at a cell, for the odd lookup.
    public float Sample(int x, int z)
    {
        int cells = n * Stride;
        x = (x % cells + cells) % cells;
        z = (z % cells + cells) % cells;
        int cx = x / Stride, cz = z / Stride, nx = (cx + 1) % n, nz = (cz + 1) % n;
        float fx = (x % Stride) / (float)Stride, fz = (z % Stride) / (float)Stride;
        return Mathf.Lerp(Mathf.Lerp(v[cz * n + cx], v[cz * n + nx], fx), Mathf.Lerp(v[nz * n + cx], v[nz * n + nx], fx), fz);
    }
}
