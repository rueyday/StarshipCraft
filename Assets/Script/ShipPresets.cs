using System.Collections.Generic;
using UnityEngine;

// Ready-made ships: the designs, the numbers the shipyard quotes for them, and
// what a design will fly like (ShipStats). ShipPicker shows them.
//
// Hulls are drawn as text, one slice per height, seen from above with the nose
// at the top, so a silhouette can be judged right here. The digits follow the
// shipyard palette:
//
//            hull thruster rcs gun armor cannon shield reactor landing gear
//   Mk I      h      t      r   g    a      c      s       e        v
//   Mk II     H      T      R   G    A      C      S       E        V
//   Mk III    1      2      3   4    5      6      7       8      @ = the core
//
// Validate.cs holds every hull to the shipyard's own rules (in one piece,
// mirrored, thrust through the centre of mass, engines and guns not blocked)
// and to the level and price quoted here.
public class ShipPreset
{
    public readonly string name, line; // display name, one-line character
    public readonly int level, cost;   // level that unlocks every part; credits to place them all
    readonly Slice[] slices;
    readonly System.Func<ShipBlueprint> laid; // or built by hand (BigShips)
    ShipBlueprint built;
    ShipStats stats;

    public struct Slice
    {
        public int y, nose;      // height, and the z of the first row
        public string[] rows;    // odd width; the middle character is x = 0
    }

    public ShipPreset(string name, string line, int level, int cost, params Slice[] slices)
    {
        this.name = name; this.line = line; this.level = level; this.cost = cost;
        this.slices = slices;
    }

    public ShipPreset(string name, string line, int level, int cost, System.Func<ShipBlueprint> laid)
    {
        this.name = name; this.line = line; this.level = level; this.cost = cost;
        this.laid = laid;
    }

    // Shared: Clone() it before anything that edits.
    public ShipBlueprint Blueprint
    {
        get
        {
            if (built != null) return built;
            if (laid != null) return built = laid();
            built = new ShipBlueprint();
            foreach (var s in slices)
                for (int r = 0; r < s.rows.Length; r++)
                    for (int c = 0; c < s.rows[r].Length; c++)
                    {
                        BlockDef def;
                        if (Parse(s.rows[r][c], out def))
                            built.AddRaw(new Vector3Int(c - s.rows[r].Length / 2, s.y, s.nose - r), def);
                    }
            return built;
        }
    }

    public ShipStats Stats => stats ?? (stats = new ShipStats(Blueprint));

    const string Mk1 = "htrgacsemlwkpzv", Mk2 = "HTRGACSEMLWKPZV", Mk3 = "123456789!$%&?^";
    static readonly BlockType[] Order =
    {
        BlockType.Hull, BlockType.Thruster, BlockType.Steering, BlockType.Gun,
        BlockType.Armor, BlockType.Cannon, BlockType.Shield, BlockType.Reactor, BlockType.Missile,
        BlockType.Laser, BlockType.Web, BlockType.Tether, BlockType.Pulse, BlockType.Heat,
        BlockType.Landing,
    };

    static bool Parse(char ch, out BlockDef def)
    {
        int mk = 1, i = Mk1.IndexOf(ch);
        if (i < 0) { mk = 2; i = Mk2.IndexOf(ch); }
        if (i < 0) { mk = 3; i = Mk3.IndexOf(ch); }
        def = i < 0 ? new BlockDef(BlockType.Core) : new BlockDef(Order[i], mk);
        return i >= 0; // '.' is empty and '@' is always there
    }
}

// What a design will fly like, from the same rules Ship.RebuildPhysics uses.
public class ShipStats
{
    public readonly float mass, accel, turn; // turn: steady degrees a second at full stick

    public ShipStats(ShipBlueprint bp)
    {
        var w = bp.Weigh();
        float bonus = 0f, pitch = 0f, yaw = 0f, steer = bp.Steer(w.centre);
        foreach (var kv in bp.Blocks)
        {
            bonus += ShipBlueprint.ReactorBonus(kv.Value);
            Vector3 d = bp.At(kv.Key) - w.centre;
            float m = ShipBlueprint.MassOf(kv.Value);
            pitch += m * (d.y * d.y + d.z * d.z + 0.17f);
            yaw   += m * (d.x * d.x + d.z * d.z + 0.17f);
        }
        mass = w.mass;
        accel = 220f * w.push * (1f + Mathf.Min(1f, bonus)) / mass;
        // Ship.TorqueScale over the rigidbody's angular drag.
        turn = bp.Big ? ShipBlueprint.SureTurn(steer, mass) : 26f * steer / 2.2f * Mathf.Rad2Deg * 2f / (pitch + yaw);
    }
}

public static class ShipPresets
{
    static ShipPreset.Slice At(int y, int nose, params string[] rows)
        => new ShipPreset.Slice { y = y, nose = nose, rows = rows };

    // The first one is what a new pilot is handed. Keep them in level order.
    public static readonly ShipPreset[] All =
    {
        new ShipPreset("KESTREL", "Arrowhead interceptor.", 1, 0,
            At(0, 3, "...g...",
                     "...h...",
                     "..rhr..",
                     "..h@h..",
                     ".ghhhg.",
                     "hhttthh",
                     "r.....r"),
            At(1, -1, "...h...",
                      ".h.t.h.",
                      ".h...h."),
            At(-1, 2, "...v...",
                      ".......",
                      "...r...",
                      "...r...",
                      "v.....v")),

        new ShipPreset("SALTIRE", "Four wings, five guns.", 1, 0,
            At(0, 3, "...g...",
                     "..rhr..",
                     "...h...",
                     "...@...",
                     "..hhh..",
                     "..t.t.."),
            At(1, -1, ".hhhhh.",
                      "..trt.."),
            At(-1, -1, ".hhhhh.",
                       "..trt.."),
            At(2, 0, "g.....g",
                     "hh...hh",
                     "r.....r"),
            At(-2, 0, "g.....g",
                      "hh...hh",
                      "r.....r"),
            At(-3, -1, "v.....v")),

        new ShipPreset("STILETTO", "A needle built to race.", 1, 0,
            At(0, 5, "..g..",
                     "..h..",
                     "..h..",
                     ".rhr.",
                     "..h..",
                     "rh@hr",
                     "hhhhh",
                     "t.t.t"),
            At(1, 0, "..h..",
                     "..h..",
                     "..t.."),
            At(-1, 0, "..h..",
                      "..h..",
                      "..t.."),
            At(2, -1, "..h..",
                      "..r.."),
            At(-2, 0, "..v..",
                      "..h..",
                      "..r..")),

        new ShipPreset("UNDERTOW", "Manta with armed horns.", 1, 0,
            At(0, 2, "g.......g",
                     "hh.....hh",
                     ".hhh@hhh.",
                     ".hhhhhhh.",
                     "..tthtt..",
                     "....h....",
                     "....r...."),
            At(1, 1, "r.......r",
                     "...r.r...",
                     "....h...."),
            At(-1, 1, "r.......r",
                      ".v.....v.")),

        new ShipPreset("OXBOW", "Twin-boom cargo hauler.", 2, 240,
            At(0, 3, ".g.....g.",
                     "rh..h..hr",
                     ".h.hhh.h.",
                     ".hhh@hhh.",
                     ".h.hhh.h.",
                     "rh.....hr",
                     ".T.....T."),
            At(1, -1, ".h.....h.",
                      ".h.....h.",
                      ".T.....T."),
            At(2, -2, ".hhhhhhh.",
                      ".r..r..r."),
            At(-1, 2, ".v.....v.",
                      ".........",
                      ".........",
                      ".........",
                      ".v.....v.")),

        new ShipPreset("LODESTAR", "A gun ring on a spindle.", 4, 1030,
            At(0, 3, "...c...",
                     "...h...",
                     "...h...",
                     "...@...",
                     "HhhhhhH",
                     "T.....T"),
            At(1, -1, "h..h..h"),
            At(-1, -1, "h..h..h"),
            At(2, 0, "G.....G",
                     "hh.h.hh",
                     "R.....R"),
            At(-2, 0, "G.....G",
                      "hh.h.hh",
                      "R.....R"),
            At(3, -1, ".hhHhh.",
                      "...T..."),
            At(-3, -1, ".hhHhh.",
                       "...T..."),
            At(-4, -1, ".v...v.")),

        new ShipPreset("MAUL", "Hammerhead gunship.", 5, 1150,
            At(0, 3, "c..g.g..c",
                     "aaahhhaaa",
                     "a..hhh..a",
                     "....@....",
                     "...hhh...",
                     "...hhh...",
                     "....R...."),
            At(1, 2, "R.......R",
                     "....s....",
                     ".........",
                     "...hhh...",
                     "...hhh...",
                     "...T.T..."),
            At(-1, 2, "R.......R",
                      ".........",
                      ".........",
                      "...hhh...",
                      "...hhh...",
                      "...T.T..."),
            At(-2, -1, "...v.v...")),

        // Capital ships are laid by BigShips: past ShipBlueprint.BigFrom blocks, so they
        // fly and are drawn as such.
        new ShipPreset("GREYLAG", "Corvette. Three turrets, long legs.", 5, 1370, BigShips.Corvette),

        new ShipPreset("BASTION", "A well-armed brick.", 6, 2440,
            At(0, 3, "..cgc..",
                     ".aAAAa.",
                     "3hhhhh3",
                     ".hh@hh.",
                     ".hhhhh.",
                     "3hhhhh3",
                     ".2T.T2."),
            At(1, 2, ".gAAAg.",
                     ".hhhhh.",
                     ".hhshh.",
                     "..heh..",
                     "..hhh..",
                     "...T..."),
            At(-1, 2, "..hhh..",
                      "..hhh..",
                      "..hhh..",
                      "..hhh..",
                      "...T..."),
            At(-2, 2, "..v.v..",
                      ".......",
                      ".......",
                      "..v.v..")),

        new ShipPreset("HERON", "Long-necked frigate.", 9, 4310,
            At(0, 2, "...H...",
                     "..HHH..",
                     ".HH@HH.",
                     ".HHHHH.",
                     "HHHEHHH",
                     "3.2H2.3"),
            At(1, 4, "...H...",
                     "...H...",
                     "...H...",
                     "..HHH..",
                     ".......",
                     "..RSR..",
                     "..2H2.."),
            At(-1, 2, "...v...",
                      ".......",
                      "...H...",
                      "...A...",
                      "v..R..v"),
            At(2, 6, "..CGC..",
                     "..AHA..",
                     "..3H3..")),

        new ShipPreset("LONGHALL", "Pocket carrier. Land on it.", 9, 6220, BigShips.Carrier),

        new ShipPreset("NIGHTSPAN", "One wing, edge to edge.", 11, 8260,
            At(0, 3, "......6......",
                     ".....111.....",
                     "...4111114...",
                     "...111@111...",
                     "..1111S1111..",
                     ".11155E55111.",
                     "3112.2.2.2113",
                     "31.........13"),
            At(1, 1, ".....3.3....."),
            At(-1, 2, "......v......",
                      ".............",
                      ".............",
                      ".............",
                      "..v.......v..")),

        new ShipPreset("MAULSTONE", "Destroyer. Mostly edge.", 11, 10200, BigShips.Destroyer),
    };

    public static ShipPreset Default => All[0];

    // The preset this design is an untouched copy of, or -1 for the pilot's own.
    public static int IndexOf(ShipBlueprint bp)
    {
        for (int i = 0; i < All.Length; i++) if (Same(All[i].Blueprint, bp)) return i;
        return -1;
    }

    // A design from before landing gear, brought up to date: `given` if it had none and
    // has some now. An untouched ready-made ship gets what that ship has today, so it is
    // still that ship. False when there is no room for any.
    public static bool GiveLanding(ShipBlueprint bp, out bool given)
    {
        given = false;
        if (bp.HasLanding) return true;
        foreach (var p in All)
        {
            var now = p.Blueprint;
            if (now.Blocks.Count - now.Count(BlockType.Landing) != bp.Blocks.Count) continue;
            var bare = now.Clone();
            foreach (var kv in now.Blocks) if (kv.Value.type == BlockType.Landing) bare.Blocks.Remove(kv.Key);
            if (!Same(bare, bp)) continue;
            bp.CopyFrom(now);
            return given = true;
        }
        return given = bp.FitLanding();
    }

    public static bool Same(ShipBlueprint a, ShipBlueprint b)
    {
        if (a.Blocks.Count != b.Blocks.Count || a.Ballast != b.Ballast || a.Yaw != b.Yaw || a.Pitch != b.Pitch) return false;
        foreach (var kv in a.Blocks)
        {
            BlockDef d;
            if (!b.Blocks.TryGetValue(kv.Key, out d) || !d.Same(kv.Value)) return false;
        }
        return true;
    }
}
