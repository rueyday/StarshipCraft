using UnityEngine;

// What a hull or armour block can be shaped like. All of them stay inside their
// own cell. As drawn: base down, tall side at the back (-Z), slope falling
// toward the nose (+Z); Turn faces them any other way. Ship codes store the
// number, so new ones go on the END.
public enum Shape
{
    Cube, Slab, Panel,
    Wedge, SlopeLow, SlopeHigh, Blade, Corner, InnerCorner, Tip, Spike,
    Round, Cove, Cylinder, Cone, RoundCorner, Nose, Dome,
    Pole, Arch, Fin,
}

public static class Shapes
{
    public const int Count = (int)Shape.Fin + 1;

    // On the palette: name, what it is for, and how much of the cell it fills.
    public struct Info { public string name, use; public float fill; public Info(string n, float f, string u) { name = n; fill = f; use = u; } }
    static readonly Info[] info =
    {
        new Info("Block", 1f, "The whole cell."),
        new Info("Slab", 0.5f, "Half a block: decks and thin wings."),
        new Info("Panel", 0.25f, "A plate a quarter thick."),
        new Info("Wedge", 0.5f, "One even slope."),
        new Info("Long slope, low", 0.25f, "The front half of a slope two blocks long."),
        new Info("Long slope, high", 0.75f, "The back half of a slope two blocks long."),
        new Info("Blade", 0.5f, "A sharp edge, sloped above and below."),
        new Info("Corner", 0.3333f, "Where two slopes meet on the outside."),
        new Info("Inner corner", 0.6667f, "Where two slopes meet on the inside."),
        new Info("Corner tip", 0.1667f, "The last cut of a corner: three slopes to a point."),
        new Info("Spike", 0.3333f, "Four sides to a needle point."),
        new Info("Curve", 0.785f, "A quarter round, bulging out."),
        new Info("Hollow curve", 0.215f, "A quarter round, scooped in."),
        new Info("Tube", 0.785f, "Round all the way along."),
        new Info("Cone", 0.262f, "Round, to a point."),
        new Info("Round corner", 0.524f, "Where two curves meet."),
        new Info("Nose", 0.524f, "A smooth bullet nose."),
        new Info("Dome", 0.262f, "Half a ball."),
        new Info("Pole", 0.12f, "Masts, rails and struts."),
        new Info("Arch", 0.749f, "A block with a round way through it."),
        new Info("Fin", 0.072f, "A thin swept blade, standing up."),
    };

    public static Info Of(Shape s) => info[Mathf.Clamp((int)s, 0, Count - 1)];
    public static float Fill(Shape s) => Of(s).fill;

    // Only plain structure is shaped: an engine is always an engine.
    public static bool Fits(BlockType t) => t == BlockType.Hull || t == BlockType.Armor;
}

// The 24 ways a block can face, as one number: which way its nose points, then
// four spins about that. 0 is as drawn. Whole numbers only (no Unity maths), so
// Validate.cs can prove it.
public static class Turn
{
    public const int Count = 24;

    static readonly Vector3Int[] noses =
    {
        new Vector3Int(0, 0, 1), new Vector3Int(1, 0, 0), new Vector3Int(0, 0, -1),
        new Vector3Int(-1, 0, 0), new Vector3Int(0, 1, 0), new Vector3Int(0, -1, 0),
    };
    static readonly Vector3Int[] fore = new Vector3Int[Count], top = new Vector3Int[Count];

    static Turn()
    {
        for (int n = 0; n < 6; n++)
        {
            Vector3Int f = noses[n], u = n < 4 ? new Vector3Int(0, 1, 0) : new Vector3Int(0, 0, n == 4 ? -1 : 1);
            for (int k = 0; k < 4; k++) { fore[n * 4 + k] = f; top[n * 4 + k] = u; u = Cross(f, u); }
        }
    }

    public static Vector3Int Cross(Vector3Int a, Vector3Int b) => new Vector3Int(a.y * b.z - a.z * b.y, a.z * b.x - a.x * b.z, a.x * b.y - a.y * b.x);

    static int Safe(int turn) => turn < 0 || turn >= Count ? 0 : turn;
    public static Vector3Int Nose(int turn) => fore[Safe(turn)];
    public static Vector3Int Top(int turn) => top[Safe(turn)];
    public static Vector3Int Right(int turn) => Cross(Top(turn), Nose(turn));
    public static Quaternion Rotation(int turn) => Quaternion.LookRotation((Vector3)Nose(turn), (Vector3)Top(turn));

    public static int Find(Vector3Int nose, Vector3Int up)
    {
        for (int i = 0; i < Count; i++) if (fore[i] == nose && top[i] == up) return i;
        return 0;
    }

    // A quarter turn about one of the ship's own axes.
    public static int Quarter(int turn, Vector3Int axis) => Find(About(Nose(turn), axis), About(Top(turn), axis));

    static Vector3Int About(Vector3Int v, Vector3Int axis)
    {
        int along = v.x * axis.x + v.y * axis.y + v.z * axis.z;
        return along != 0 ? v : Cross(axis, v);
    }

    // How the same block faces on the other wing (x turned round).
    public static int Mirror(Shape s, int turn)
    {
        bool diagonal = s == Shape.Corner || s == Shape.InnerCorner || s == Shape.Tip || s == Shape.RoundCorner;
        Vector3Int nose = diagonal ? Right(turn) : Nose(turn), up = Top(turn);
        return Find(new Vector3Int(-nose.x, nose.y, nose.z), new Vector3Int(-up.x, up.y, up.z));
    }
}
