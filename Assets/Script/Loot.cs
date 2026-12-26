using System;
using System.Collections.Generic;

// Where every raw material comes from: what one rock, one hole, one tree, one
// wreck gives. Data and dice only, no scene, so Validate.cs can play it through
// and prove that everything can be found. Gather.cs hands it to the pilot.
public static class Loot
{
    public struct Yield { public int raw, lo, hi; public float chance; }

    // What a plant or a stone standing about is good for (Flora says which it drew).
    public enum Crop { None, Rock, Tree, Bush, Heath, Reed, Ice, Salt, Sulphur, Crystal, Cap, Lamp, Scrap, Cone, Charred, Petrified, Vent }

    public const float FieldReach = 1.5f; // a rock this many field radii out still counts as the field's

    // "Iron ore 1-2, Carbon 1 50%": how many, and how often. Anything unknown is
    // left as -1 for Validate.cs to find.
    public static Yield[] Read(string s)
    {
        var all = new List<Yield>();
        foreach (string one in s.Split(','))
        {
            string t = one.Trim();
            var y = new Yield { chance = 1f };
            if (t.EndsWith("%"))
            {
                int gap = t.LastIndexOf(' ');
                y.chance = int.Parse(t.Substring(gap + 1, t.Length - gap - 2)) / 100f;
                t = t.Substring(0, gap);
            }
            int cut = t.LastIndexOf(' ');
            string[] n = t.Substring(cut + 1).Split('-');
            y.lo = int.Parse(n[0]);
            y.hi = n.Length > 1 ? int.Parse(n[1]) : y.lo;
            y.raw = Mats.Find(t.Substring(0, cut));
            all.Add(y);
        }
        return all.ToArray();
    }

    // How many of this one come up; `next` gives 0-1.
    public static int Roll(Yield y, Func<float> next)
        => next() < y.chance ? y.lo + Math.Min(y.hi - y.lo, (int)(next() * (y.hi - y.lo + 1))) : 0;

    public static float Mean(Yield y) => y.chance * (y.lo + y.hi) * 0.5f;

    // ── In space ─────────────────────────────────────────────────────────────

    public static readonly string[] Fields = { "SHATTER FIELD", "THE SPINDLE", "THE GRAVEYARD" };

    static readonly Yield[] rock = Read("Iron ore 1-2,Carbon 1 50%,Silica 1 50%"), chip = Read("Iron ore 1 60%,Carbon 1 30%,Silica 1 30%");
    static readonly Yield[][] field =
    {
        Read("Nickel 1-2 80%"), Read("Titanium 1-2 65%"), Read("Cobalt 1 70%,Gold 1 16%,Scrap 1 40%"),
    };
    const float ChipOf = 0.35f; // a splinter has the field's own metal this much less often

    public static Yield[] Rock(bool whole) => whole ? rock : chip;
    public static Yield[] Field(int i) => field[i];
    public static float FieldShare(bool whole) => whole ? 1f : ChipOf;

    // Out of a raider's hold, with every pod.
    public static readonly Yield[] Pod = Read("Circuitry 1,Circuitry 1 40%,Scrap 1 70%");

    // Handed over at Parasol, with the repairs.
    public static readonly Yield[] Shade = Read("Sunglass 2-3");

    // ── Under a sky ──────────────────────────────────────────────────────────

    // A hole blown in open ground.
    static readonly Yield[][] ground = ByWorld(
        "Stone 1-2,Copper 1-2 70%,Silica 1 40%",
        "Deep ice 1-2,Stone 1 50%,Silica 1 40%",
        "Rust sand 1-3,Stone 1 40%,Silica 1 40%",
        "Basalt 1-2,Stone 1 40%,Silica 1 30%",
        "Resonant crystal 1 45%,Stone 1 70%,Silica 1 40%",
        "Quiet stone 1-2,Stone 1 40%,Silica 1 30%");
    public static Yield[] Ground(WeatherKind w) => ground[At(w)];
    public static readonly Yield[] LavaShore = Read("Obsidian 1-2 80%"), PaleAsh = Read("Old bone 1 40%");
    public const float ShoreHeight = 9f; // metres over the lava that still count as its shore

    // A loose boulder.
    static readonly Yield[][] boulder = ByWorld("Stone 1 60%", "Stone 1 60%", "Stone 1 40%,Rust sand 1 40%", "Basalt 1 60%", "Stone 1 60%", "Quiet stone 1 40%");

    static readonly Yield[][] crops =
    {
        Read("Stone 1 1%"), null, // None is never asked for; Rock goes by world
        Read("Timber 1-2,Fibre 1 20%"), Read("Fibre 1"), Read("Fibre 1 60%,Pigment 1 50%"), Read("Fibre 1-2"),
        Read("Deep ice 1 60%"), Read("Silica 1-2"), Read("Pigment 1 60%"), Read("Resonant crystal 1 50%,Silica 1 40%"),
        Read("Glowcap 1,Pigment 1 30%"), Read("Fibre 1,Pigment 1 40%,Glowcap 1 25%"), Read("Scrap 1-2,Circuitry 1 8%"),
        Read("Basalt 1 70%,Obsidian 1 20%"), Read("Carbon 1 70%"), Read("Quiet stone 1 60%"), Read("Silica 1 60%"),
    };
    public static Yield[] Of(Crop c, WeatherKind w) => c == Crop.Rock ? boulder[At(w)] : crops[(int)c];

    // Something people built, brought down: once for each step of its grade.
    static readonly Yield[][] building = ByWorld(
        "Scrap 1,Timber 1 35%,Circuitry 1 20%", "Scrap 1,Iron ore 1 40%,Circuitry 1 20%", "Scrap 1,Iron ore 1 40%,Circuitry 1 30%",
        "Scrap 1 70%,Basalt 1 50%", "Scrap 1 60%,Silica 1 40%,Circuitry 1 30%", "Scrap 1 70%,Quiet stone 1 50%");
    public static Yield[] Building(WeatherKind w) => building[At(w)];
    public static int Worth(int grade) => grade <= 0 ? 1 : grade == 1 ? 2 : grade == 2 ? 4 : 8;
    public static readonly Yield[] Bones = Read("Old bone 1-2"); // the great ribs, a dozen steps long

    // One weak point of a giant, and the giant itself.
    public static Yield[] Giant(WeatherKind w) => w == WeatherKind.Dust ? walker : wyrm;
    static readonly Yield[] walker = Read("Walker plate 1"), wyrm = Read("Wyrm scale 1");
    public const int GiantWhole = 3; // that many again when it falls

    // With a job's pay.
    static readonly Yield[][] thanks = ByWorld("Copper 2,Timber 2", "Deep ice 2,Timber 2", "Scrap 2,Circuitry 2", "Basalt 2,Obsidian 1", "Glowcap 2,Resonant crystal 1", "Quiet stone 2,Old bone 1");
    public static Yield[] Thanks(WeatherKind w) => thanks[At(w)];

    // ── Lodes: the places worth flying to ────────────────────────────────────

    public enum Lode { Copper, Dyeflower, BlueIce, Quartz, DesertRose, SlagHeap, Obsidian, Basalt, Crystal, Glowcaps, Bone, QuietStone }
    public const int Pieces = 5;   // to break off one, five shots or so each
    public const float Toughness = 3f, Regrow = 420f; // hits a piece; s until a bare one has grown back

    public class LodeKind { public string name; public Yield[] piece; public int raw; }
    static LodeKind L(string name, string piece) { var y = Read(piece); return new LodeKind { name = name, piece = y, raw = y[0].raw }; }
    public static readonly LodeKind[] Lodes =
    {
        L("COPPER SEAM", "Copper 1-2,Stone 1 40%"), L("DYEFLOWERS", "Pigment 1,Fibre 1 60%"),
        L("BLUE ICE", "Deep ice 1-2"), L("ICE QUARTZ", "Silica 1-2,Cobalt 1 20%"),
        L("DESERT ROSE", "Rust sand 1-2,Silica 1 30%"), L("SLAG HEAP", "Scrap 1,Iron ore 1 60%,Nickel 1 40%"),
        L("OBSIDIAN", "Obsidian 1-2"), L("BASALT COLUMNS", "Basalt 1-2"),
        L("SINGING CRYSTAL", "Resonant crystal 1-2"), L("GLOWCAP RING", "Glowcap 1-2,Pigment 1 30%"),
        L("OLD BONES", "Old bone 1"), L("QUIET STONE", "Quiet stone 1-2"),
    };

    // Two kinds a world, in the order of Lode. The first is the commoner.
    public static Lode LodeOn(WeatherKind w, bool second) => (Lode)(At(w) * 2 + (second ? 1 : 0));

    static int At(WeatherKind w)
        => w == WeatherKind.Cloud ? 0 : w == WeatherKind.Snow ? 1 : w == WeatherKind.Dust ? 2 : w == WeatherKind.Ember ? 3 : w == WeatherKind.Aurora ? 4 : 5;

    static Yield[][] ByWorld(params string[] s)
    {
        var all = new Yield[s.Length][];
        for (int i = 0; i < s.Length; i++) all[i] = Read(s[i]);
        return all;
    }
}
