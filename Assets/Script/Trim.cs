using UnityEngine;

// How a ship is set up to fly, kept with its design (ShipBlueprint) and carried
// by ship codes:
//   Ballast — moves the centre of mass, but only to somewhere inside the hull
//   Heading — which way is forward, up to MaxHeading off the way it was built.
//             Every engine and gun swings round to match
//   Tilt    — one engine on its mount, in 5 degree steps (BlockDef.turn)
// Whole numbers throughout and no Unity maths, so Validate.cs can prove it.
public static class Tilt
{
    public const int Step = 5, Most = 4, Count = (2 * Most + 1) * (2 * Most + 1); // 20 degrees each way
    const int Straight = Count / 2;

    // Steps right (yaw) and up (pitch) as one number; 0 is straight.
    public static int Code(int yaw, int pitch)
    {
        int i = (Mathf.Clamp(pitch, -Most, Most) + Most) * (2 * Most + 1) + Mathf.Clamp(yaw, -Most, Most) + Most;
        return i == Straight ? 0 : i < Straight ? i + 1 : i;
    }

    public static void Read(int code, out int yaw, out int pitch)
    {
        int i = code <= 0 || code >= Count ? Straight : code <= Straight ? code - 1 : code;
        yaw = i % (2 * Most + 1) - Most;
        pitch = i / (2 * Most + 1) - Most;
    }

    // Which way it pushes, on a ship that flies along +Z.
    public static Vector3 Push(int code)
    {
        if (code == 0) return new Vector3(0f, 0f, 1f);
        int yaw, pitch;
        Read(code, out yaw, out pitch);
        return Way(yaw * Step, pitch * Step);
    }

    public static Vector3 Way(float yaw, float pitch)
    {
        float y = yaw * Mathf.Deg2Rad, p = pitch * Mathf.Deg2Rad;
        return new Vector3(Mathf.Sin(y) * Mathf.Cos(p), Mathf.Sin(p), Mathf.Cos(y) * Mathf.Cos(p));
    }
}

// What a design weighs and where it pushes: the yard's readout, the markers and
// the ship in flight all go by this one sum. Directions and places are the
// flying ship's (ShipBlueprint.At), except the ones marked as built.
public struct Balance
{
    public float mass, push;      // push: in Mk I engines
    public Vector3 centre;        // of mass, ballast included
    public Vector3 centreBuilt, engineBuilt, freeBuilt; // on the grid: of mass, of thrust, and of mass before ballast
    public Vector3 along;         // the engines' pushes added up, for one unit of throttle
    public Vector3 twist;         // and what they turn the ship by

    // The lever arm the engines turn the nose with, in metres; 0 flies straight.
    public float Veer => push > 0f ? twist.magnitude / push : 0f;
    public bool Straight => Veer < Slack;
    public const float Slack = 0.25f; // what the steering jets hold by themselves (Ship.balance)

    // Tilted engines can push through the weight and still not along the nose: it
    // goes this many degrees off to the side of where it points.
    public float Slide => Mathf.Atan2(new Vector2(along.x, along.y).magnitude, along.z) * Mathf.Rad2Deg;
    public bool True => Straight && Slide < 2f;
}
