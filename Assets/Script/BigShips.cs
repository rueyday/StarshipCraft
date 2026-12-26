using System;
using System.Collections.Generic;
using UnityEngine;

// The ready-made capital ships (ShipPresets lists them). Too many blocks to draw
// as text, so they are laid the way a yard would: plating in layers by its
// outline, edges faired with slopes, then the fittings bolted on. Everything is
// placed on both sides at once. No Unity maths, so Validate.cs can build them.
public static class BigShips
{
    // All free, so a ready-made ship never waits for raw materials.
    static readonly int Steel = Named("Steel"), White = Named("White paint"), Black = Named("Black paint"), Red = Named("Red paint"),
                        Blue = Named("Blue paint"), Glass = Named("Glass"), Lamp = Named("White lamp");

    static int Named(string name)
    {
        for (int i = 0; i < Mats.Count; i++) if (Mats.Of(i).name == name) return i;
        return 0;
    }

    static ShipBlueprint bp;

    static readonly Vector3Int Up = new Vector3Int(0, 1, 0), Fore = new Vector3Int(0, 0, 1), Starboard = new Vector3Int(1, 0, 0);

    static BlockDef Hull(int mat = 0, Shape s = Shape.Cube, int turn = 0) => new BlockDef(BlockType.Hull, 1, mat, s, turn);

    // Both sides; what was there makes way.
    static void Put(int x, int y, int z, BlockDef d)
    {
        One(new Vector3Int(x, y, z), d);
        if (x == 0) return;
        if (Shapes.Fits(d.type)) d = new BlockDef(d.type, d.mk, d.mat, d.shape, Turn.Mirror(d.shape, d.turn));
        One(new Vector3Int(-x, y, z), d);
    }

    static void One(Vector3Int at, BlockDef d)
    {
        if (at == Vector3Int.zero) return;

        bp.Blocks[at] = d; // Validate.cs holds the result to the limits
    }

    static void Put(int x, int y, int z, BlockType t, int mk) { Put(x, y, z, new BlockDef(t, mk)); }
    static bool Has(int x, int y, int z) => bp.Blocks.ContainsKey(new Vector3Int(x, y, z));
    static void Clear(int x, int y, int z) { bp.Blocks.Remove(new Vector3Int(x, y, z)); bp.Blocks.Remove(new Vector3Int(-x, y, z)); }

    // The right-hand edge as it narrows: the slope lies on its side, thick end inboard.
    static BlockDef Cheek(int mat, Shape s, Vector3Int toward) => Hull(mat, s, Turn.Find(toward, Starboard));

    // One height of plating. `half` is how far it goes either side of the middle at
    // each z, or less than 0 for nothing; `skip` leaves cells out (hollow, covered).
    static void Layer(int y, int from, int to, Func<int, int> half, Func<int, int, int> mat, Func<int, int, bool> skip = null)
    {
        for (int z = from; z >= to; z--)
        {
            int w = half(z), ahead = z == from ? -1 : half(z + 1), astern = z == to ? -1 : half(z - 1);
            for (int x = 0; x <= w; x++)
            {
                if (skip != null && skip(x, z)) continue;
                int m = mat(x, z);
                if (x < w || w == 0) { Put(x, y, z, Hull(m)); continue; }
                if (ahead == w - 1 || ahead < 0 && w > 0) Put(x, y, z, Cheek(m, astern == w && ahead >= 0 ? Shape.SlopeLow : Shape.Wedge, Fore));
                else if (ahead == w && z + 2 <= from && half(z + 2) == w - 1 && astern >= w) Put(x, y, z, Cheek(m, Shape.SlopeHigh, Fore));
                else if (astern == w - 1) Put(x, y, z, Cheek(m, Shape.Wedge, Neg(Fore)));
                else Put(x, y, z, Hull(m));
            }
        }
    }
    static Vector3Int Neg(Vector3Int v) => new Vector3Int(-v.x, -v.y, -v.z);

    // A row of slopes along the outside of a straight side, falling outward.
    static void Chamfer(int x, int y, int z0, int z1, int mat, bool below = false)
    {
        for (int z = z0; z >= z1; z--) Put(x, y, z, Hull(mat, Shape.Wedge, Turn.Find(Starboard, below ? Neg(Up) : Up)));
    }

    // A row across, falling toward the nose (or the stern).
    static void Brow(int half, int y, int z, int mat, bool astern = false, bool below = false)
    {
        for (int x = 0; x <= half; x++) Put(x, y, z, Hull(mat, Shape.Wedge, Turn.Find(astern ? Neg(Fore) : Fore, below ? Neg(Up) : Up)));
    }

    static ShipBlueprint Done()
    {
        var made = bp;
        bp = null;
        made.PruneDisconnected();
        return made;
    }

    // ── A corvette: long and low, two pods, three turrets ────────────────────

    public static ShipBlueprint Corvette()
    {
        bp = new ShipBlueprint();
        Layer(0, 11, -7, z => z > 9 ? 0 : z > 7 ? 1 : 2, (x, z) => x == 2 && (z == 5 || z == 1) ? Lamp : z == 6 ? Blue : 0,
              (x, z) => x == 1 && z < 6 && z % 3 != 0);
        Layer(1, 7, -7, z => z > 5 ? 0 : 1, (x, z) => x == 0 ? Black : z == 3 || z == -4 ? Blue : 0);
        Layer(-1, 6, -6, z => z > 4 ? 0 : 1, (x, z) => Steel);
        Chamfer(2, 1, 5, -6, 0);
        Brow(0, 1, 8, 0);
        Brow(0, -1, 7, Steel, false, true);
        // The bridge, glass all round
        Brow(1, 2, 0, Glass);
        for (int x = 0; x <= 1; x++) Put(x, 2, -1, Hull(x == 1 ? Glass : 0));
        Brow(1, 2, -2, 0, true);
        Put(0, 3, -1, Hull(0, Shape.Fin, 0));
        // Engine pods out on short wings
        for (int z = -2; z >= -6; z--)
        {
            if (z > -6) Put(3, 0, z, z == -2 ? Cheek(0, Shape.Wedge, Fore) : z == -5 ? Cheek(0, Shape.Wedge, Neg(Fore)) : Hull(Black));
            Put(4, 0, z, Hull(z == -4 ? Blue : 0));
        }
        Put(4, 0, -1, Hull(0, Shape.Nose, 0));
        Put(4, 1, -3, BlockType.Steering, 2); Put(4, -1, -3, BlockType.Steering, 2);
        Put(4, 1, -5, Hull(0, Shape.Fin, 0));
        Put(4, 0, -7, BlockType.Drive, 1);
        Put(1, 0, -8, BlockType.Thruster, 1);
        Put(1, 0, 8, BlockType.Steering, 2);
        // Guns
        Put(0, 2, 3, BlockType.Turret, 1);
        Put(0, 2, -5, BlockType.Turret, 1);
        Put(0, -2, 0, BlockType.Turret, 1);
        Put(1, 0, 9, BlockType.Gun, 1);
        Put(0, 0, 12, BlockType.Cannon, 1);
        Put(1, -2, 3, BlockType.Landing, 2); Put(1, -2, -4, BlockType.Landing, 2);
        return Done();
    }

    // ── A pocket carrier: a deck to land on over three launch bays ───────────

    public static ShipBlueprint Carrier()
    {
        bp = new ShipBlueprint();
        Func<int, int> body = z => z > 15 ? 1 : z > 13 ? 2 : 3;
        // The deck: dark, a broken line down the middle, white edges, lamps
        Layer(2, 21, -17, z => z > 19 ? 2 : z > 17 ? 3 : z > 15 ? 4 : 5,
              (x, z) => x == 0 && (z + 60) % 5 < 2 ? White : x == 5 && (z + 60) % 6 == 0 ? Lamp : x == 4 && z < 15 ? White : Black);
        // Under it the hull, a shell with frames, so it doesn't weigh what it looks
        Func<int, int, bool> hollow = (x, z) => x > 0 && x < body(z) && (z + 63) % 9 != 0 && z > -16;
        Layer(1, 17, -16, body, (x, z) => (z + 60) % 4 == 0 ? Steel : 0, hollow);
        Layer(0, 16, -16, body, (x, z) => x == 3 && (z + 60) % 4 == 2 ? Lamp : 0, hollow);
        Layer(-1, 13, -15, z => z > 11 ? 1 : 2, (x, z) => x == 1 && z < 9 ? Red : Steel);
        Chamfer(3, -1, 10, -15, Steel, true);
        Brow(1, 1, 18, 0, false, true);
        Brow(1, -1, 14, Steel, false, true);
        // Brackets that carry the overhang
        for (int z = 12; z >= -16; z -= 4) Put(4, 1, z, Hull(Steel, Shape.Wedge, Turn.Find(Starboard, Neg(Up))));
        // Two slim towers, well apart: the way between them is the landing lane
        for (int z = -7; z >= -11; z--)
        {
            Put(5, 3, z, Hull(z == -9 ? Red : 0));
            Put(5, 4, z, z == -7 || z == -8 ? Hull(Glass) : Hull());
        }
        Put(5, 3, -6, Hull(0, Shape.Wedge, 0)); Put(5, 4, -6, Hull(Glass, Shape.Wedge, 0));
        Put(5, 3, -12, Hull(0, Shape.Wedge, Turn.Find(Neg(Fore), Up)));
        Put(5, 5, -9, Hull(0, Shape.Wedge, 0)); Put(5, 5, -10, Hull(Lamp)); Put(5, 5, -11, Hull());
        Put(5, 5, -8, Hull(0, Shape.Pole, 0)); Put(5, 6, -8, Hull(Red, Shape.Dome, 0));
        // Bays: one each side, one through the keel
        Put(4, 0, 6, BlockType.Hangar, 2);
        for (int z = 5; z <= 7; z += 2) Put(4, 0, z, Hull(Lamp, Shape.Slab, 0));
        One(new Vector3Int(0, -2, 0), new BlockDef(BlockType.Hangar, 1));
        // Engines on outriggers under the stern
        for (int z = -8; z >= -14; z--) { Put(4, 0, z, Hull(z % 3 == 0 ? Red : 0)); Put(5, 0, z, Hull(0, Shape.Wedge, Turn.Find(Starboard, Up))); }
        Put(4, 0, -7, Hull(0, Shape.Nose, 0));
        Put(4, 0, -15, BlockType.Drive, 1);
        Put(2, 1, -17, BlockType.Drive, 2);
        Put(0, 1, -17, BlockType.Thruster, 2); Put(1, 1, -17, BlockType.Thruster, 2); Put(3, 1, -17, BlockType.Thruster, 2);
        // Defence
        Put(5, 1, 9, BlockType.Turret, 2);
        Put(5, 6, -10, BlockType.Turret, 1); // over the deck, from the tower tops
        Put(2, -2, 5, BlockType.Turret, 1); Put(2, -2, -8, BlockType.Turret, 1);
        Put(1, 0, 17, BlockType.Gun, 2);
        Put(0, 0, 17, BlockType.Missile, 1);
        Put(3, 1, 14, BlockType.Steering, 1); Put(4, 1, -17, BlockType.Steering, 2); Put(4, 0, 12, BlockType.Steering, 2);
        Put(2, 1, 16, BlockType.Steering, 2); Put(3, 0, 14, BlockType.Steering, 2);
        Put(0, 1, -10, BlockType.Reactor, 1); Put(0, 1, 5, BlockType.Shield, 1);
        foreach (int z in new[] { 10, -13 }) Put(2, -2, z, BlockType.Landing, 3);
        return Done();
    }

    // ── A destroyer: one long blade, decks stepped back from the edge ────────

    // Half the beam: two rows of slope and two straight for every block wider.
    static int Blade(int z)
    {
        int back = 23 - z;
        return back < 0 ? 0 : z < -15 ? 24 + z : Mathf.Min(9, (back + 2) / 4);
    }

    public static ShipBlueprint Destroyer()
    {
        bp = new ShipBlueprint();
        Func<int, int> upper = z => z < -14 ? 7 : Blade(z + 4) - 1, ridge = z => z > 7 ? 0 : z > 2 ? 1 : 2;
        // The edge itself is all that shows of the middle layer
        Layer(0, 24, -18, Blade, (x, z) => x == Blade(z) && Blade(z + 1) == x && z % 6 == 0 && z < 21 ? Lamp : Black,
              (x, z) => z < 15 && x > 0 && x < Blade(z) - 1 && z % 11 != 0);
        Layer(1, 14, -17, upper, (x, z) => x == 3 && z < -2 ? Red : z % 7 == 0 ? Steel : 0, (x, z) => x > 0 && x < ridge(z) && z % 7 != 0);
        Layer(-1, 12, -17, upper, (x, z) => x == 1 ? Black : Steel);
        Brow(0, 1, 15, 0); Brow(0, -1, 13, Steel, false, true);
        // The ridge, and the tower at the end of it
        Layer(2, 9, -16, ridge, (x, z) => x == 0 ? Black : 0);
        Chamfer(3, 2, 1, -15, 0);
        Brow(0, 2, 10, 0);
        for (int z = -8; z >= -13; z--) for (int x = 0; x <= 1; x++) if (x == 1 || z % 3 == 0) Put(x, 3, z, Hull(z == -11 ? Steel : 0));
        Brow(1, 3, -7, 0); Brow(1, 3, -14, 0, true);
        Chamfer(2, 3, -8, -13, 0);
        for (int z = -10; z >= -12; z--) for (int x = 0; x <= 1; x++) Put(x, 4, z, Hull());
        Brow(1, 4, -9, 0); Brow(1, 4, -13, 0, true);
        for (int x = 0; x <= 4; x++) { Put(x, 5, -11, Hull(Glass)); Put(x, 5, -12, Hull(x == 2 ? Red : 0)); }
        for (int x = 0; x <= 3; x++) { Put(x, 6, -11, Hull(0, Shape.Wedge, 0)); Put(x, 6, -12, Hull(0, Shape.Wedge, Turn.Find(Neg(Fore), Up))); }
        Put(5, 5, -11, Cheek(0, Shape.Wedge, Fore)); Put(5, 5, -12, Cheek(0, Shape.Wedge, Neg(Fore)));
        Put(4, 6, -12, Hull()); Put(4, 7, -12, Hull(0, Shape.Dome, 0)); Put(4, 6, -11, Hull(0, Shape.Wedge, 0));
        Put(0, 6, -12, Hull()); Put(0, 7, -12, Hull(0, Shape.Pole, 0)); Put(0, 8, -12, Hull(Red, Shape.Pole, 0));
        // Engines across the stern
        Put(0, 1, -18, BlockType.Drive, 3); Put(3, 0, -19, BlockType.Drive, 2); Put(6, 0, -19, BlockType.Drive, 2);
        Put(1, 1, -18, BlockType.Thruster, 3); Put(5, 1, -18, BlockType.Thruster, 3);
        Put(3, 1, -18, BlockType.Thruster, 2); Put(4, -1, -18, BlockType.Thruster, 2);
        // Guns: three pairs up top, two below, and the long ones at the point
        foreach (int z in new[] { 0, -6, -12 }) Put(upper(z) - 1, 2, z, BlockType.Turret, 2);
        Put(0, 3, 5, BlockType.Turret, 3); Put(0, 3, -1, BlockType.Turret, 2);
        Put(3, -2, 0, BlockType.Turret, 1); Put(5, -2, -10, BlockType.Turret, 1);
        Put(1, 0, 22, BlockType.Gun, 3); Put(2, 0, 18, BlockType.Cannon, 2);
        Put(1, 1, 13, BlockType.Missile, 1);
        // A bay in the belly, a shield, and the thrusters that turn it all
        One(new Vector3Int(0, -2, -5), new BlockDef(BlockType.Hangar, 2));
        Put(0, 2, -6, BlockType.Shield, 1);
        Put(0, 2, -4, BlockType.Reactor, 2);
        Put(1, -1, 11, BlockType.Steering, 3); Put(2, 1, 10, BlockType.Steering, 3);
        Put(7, 1, -18, BlockType.Steering, 3); Put(7, -1, -18, BlockType.Steering, 3);
        Put(3, 1, 6, BlockType.Steering, 3);
        Put(1, -2, 7, BlockType.Landing, 3); Put(3, -2, -6, BlockType.Landing, 3); Put(5, -2, -15, BlockType.Landing, 3);
        return Done();
    }
}
