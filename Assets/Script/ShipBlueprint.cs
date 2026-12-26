using System.Collections.Generic;
using System.Linq;
using UnityEngine;

// Order matters: ship codes store the integer, so new types go on the END.
//   Cannon  — slow heavy mount: one bolt worth 2/3/4 hits every ~1.5 s
//   Shield  — a bubble that soaks hits before the hull does, then recharges
//   Reactor — more turbo pool and a thrust bonus for every engine aboard
//   Missile — a launcher: one guided missile, then it reloads itself
//   Laser, Web, Tether, Pulse — the ship's tools: see Gear.cs (keep them together)
//   Heat    — the sun shield: how close to the sun a hull can go (Sun.HoldsTo). The best mark aboard counts
//   Turret  — turns by itself and shoots at raiders in reach (Turrets.cs)
//   Hangar  — launches wing fighters and takes them back in (Wing.cs)
//   Drive   — a capital engine: eight thrusters' push, slow to spool up
//   Landing — legs and repulsors that hold a ship up against a world's pull (LandingGear.cs)
public enum BlockType { Core, Hull, Armor, Thruster, Steering, Gun, Cannon, Shield, Reactor, Missile, Laser, Web, Tether, Pulse, Heat, Turret, Hangar, Drive, Landing }

// A block plus its mark (tier). Each mark is heavier but better, and Mk III
// hardware carries an ACTIVE ABILITY on top of the stat jump (see Ship):
//   Thruster Mk III — blink: a short micro-jump straight ahead
//   RCS Mk III      — flip: snap 180 degrees without losing your velocity
//   Gun Mk III      — hold fire to charge a heavy bolt worth three hits
//   Armor Mk III    — reactive plating: detonates when the plate finally breaks
public struct BlockDef
{
    public BlockType type;
    public int mk; // 1, 2 or 3
    // Hull and armour only (Shapes.Fits); all 0 on an ordinary block.
    public int mat;     // what it is made of (Mats); 0 is the yard's alloy
    public Shape shape;
    public int turn;    // how a shape faces (Turn), or an engine's tilt (Tilt)

    public const int MaxMk = 3;
    public const int MaxType = (int)BlockType.Landing; // NetCodec's upper bound

    public BlockDef(BlockType t, int m = 1)
    {
        type = t;
        mk = Mathf.Clamp(m, 1, MaxMk);
        mat = 0;
        shape = Shape.Cube;
        turn = 0;
    }

    // Anything a block of this type can't be is left out.
    public BlockDef(BlockType t, int m, int material, Shape s, int facing) : this(t, m)
    {
        if (Shapes.Fits(t))
        {
            mat = material > 0 && material < Mats.Count ? material : 0;
            shape = s > 0 && (int)s < Shapes.Count ? s : Shape.Cube;
            turn = shape != Shape.Cube && facing > 0 && facing < Turn.Count ? facing : 0;
            if (mat > 0 && t == BlockType.Hull) mk = 1; // the material decides, not the mark
        }
        else if (ShipBlueprint.Pushes(t)) turn = facing > 0 && facing < Tilt.Count ? facing : 0;
    }

    public BlockDef With(int mark) => new BlockDef(type, mark, mat, shape, turn);
    public bool Plain => mat == 0 && shape == Shape.Cube && turn == 0;
    public bool Same(BlockDef o) => type == o.type && mk == o.mk && mat == o.mat && shape == o.shape && turn == o.turn;
}

// A ship design on an integer grid. (0,0,0) is always the Core; +Z is the nose.
// Every block must stay face-adjacent-connected to the Core.
public class ShipBlueprint
{
    public readonly Dictionary<Vector3Int, BlockDef> Blocks = new Dictionary<Vector3Int, BlockDef>();

    static readonly Vector3Int[] Faces =
    {
        Vector3Int.right, Vector3Int.left, Vector3Int.up,
        Vector3Int.down,  new Vector3Int(0, 0, 1), new Vector3Int(0, 0, -1),
    };

    // ── How big a ship can get ───────────────────────────────────────────────
    // The one place that says so: the yard, ship codes and pasted designs all ask
    // Refuse. Reach is counted from the core, so 61 cells end to end.
    public const int MaxBlocks = 1200, MaxReach = 30, MaxTurrets = 16, MaxHangars = 4;
    // There was no limit once. A longer ship from then keeps every block it has
    // (AddRaw); the yard only won't add more out there.
    public const int OldReach = 99;
    // From here on a hull is a capital ship (Ship.Big): drawn in chunks, solid as
    // boxes you can land on, and it handles like one.
    public const int BigFrom = 150;
    public bool Big => Blocks.Count >= BigFrom;

    public static bool Within(Vector3Int p, int reach) => p.x >= -reach && p.x <= reach && p.y >= -reach && p.y <= reach && p.z >= -reach && p.z <= reach;

    // Why this can't go here, in the yard's words; null when it can.
    public string Refuse(Vector3Int pos, BlockDef def, int reach = MaxReach)
    {
        if (Blocks.Count >= MaxBlocks) return "That's the biggest ship there is: " + MaxBlocks + " blocks";
        if (!Within(pos, reach)) return "Too far from the core: " + MaxReach + " blocks at most";
        if (def.type == BlockType.Turret && Count(BlockType.Turret) >= MaxTurrets) return MaxTurrets + " turrets is all one core can aim";
        if (def.type == BlockType.Hangar && Count(BlockType.Hangar) >= MaxHangars) return MaxHangars + " hangars is all one ship can run";
        return null;
    }

    public static bool Pushes(BlockType t) => t == BlockType.Thruster || t == BlockType.Drive;
    public int Engines { get { int n = 0; foreach (var d in Blocks.Values) if (Pushes(d.type)) n++; return n; } }

    // Which way a turret stands or a hangar opens: whichever side has room, so
    // nobody has to turn them by hand. Zero when it is walled in.
    static readonly Vector3Int[] stands = { new Vector3Int(0, 1, 0), new Vector3Int(0, -1, 0), new Vector3Int(1, 0, 0), new Vector3Int(-1, 0, 0), new Vector3Int(0, 0, 1), new Vector3Int(0, 0, -1) };
    static readonly Vector3Int[] mouths = { new Vector3Int(0, 0, 1), new Vector3Int(0, -1, 0), new Vector3Int(1, 0, 0), new Vector3Int(-1, 0, 0), new Vector3Int(0, 0, -1), new Vector3Int(0, 1, 0) };
    public Vector3Int Outward(Vector3Int cell, BlockType t)
    {
        bool bay = t == BlockType.Hangar;
        foreach (var way in bay ? mouths : stands)
        {
            bool open = true;
            // A mouth must be clear all the way out of the ship.
            for (int k = 1; open && k <= (bay ? 2 * MaxReach : 1); k++) open = !Blocks.ContainsKey(cell + way * k);
            if (open) return way;
        }
        return Vector3Int.zero;
    }

    // Is the way out from here clear of the ship itself? Places and directions on the grid.
    public bool Clear(Vector3 from, Vector3 way, Vector3Int self)
    {
        for (float d = 0.9f; d < MaxReach * 3.5f; d += 0.45f)
        {
            Vector3 p = from + way * d;
            var c = new Vector3Int(Mathf.RoundToInt(p.x), Mathf.RoundToInt(p.y), Mathf.RoundToInt(p.z));
            if (!Within(c, MaxReach)) return true;
            if (c != self && Blocks.ContainsKey(c)) return false;
        }
        return true;
    }

    public ShipBlueprint()
    {
        Blocks[Vector3Int.zero] = new BlockDef(BlockType.Core);
    }

    public ShipBlueprint Clone()
    {
        var bp = new ShipBlueprint();
        foreach (var kv in Blocks) bp.Blocks[kv.Key] = kv.Value;
        bp.CopyTrim(this);
        return bp;
    }

    // ── How it is set up to fly (Trim.cs) ────────────────────────────────────

    public const int MaxHeading = 300, MaxBallast = 300; // tenths of a degree, tenths of a metre

    public Vector3Int Ballast { get; private set; }
    public int Yaw { get; private set; }    // tenths of a degree to the right
    public int Pitch { get; private set; }  // and up
    public bool Trimmed => Yaw != 0 || Pitch != 0 || Ballast != Vector3Int.zero;

    Vector3 right = new Vector3(1f, 0f, 0f), up = new Vector3(0f, 1f, 0f), fore = new Vector3(0f, 0f, 1f);

    public void SetTrim(Vector3Int ballast, int yaw, int pitch)
    {
        Ballast = new Vector3Int(Mathf.Clamp(ballast.x, -MaxBallast, MaxBallast), Mathf.Clamp(ballast.y, -MaxBallast, MaxBallast), Mathf.Clamp(ballast.z, -MaxBallast, MaxBallast));
        Yaw = Mathf.Clamp(yaw, -MaxHeading, MaxHeading);
        Pitch = Mathf.Clamp(pitch, -MaxHeading, MaxHeading);
        fore = Tilt.Way(Yaw * 0.1f, Pitch * 0.1f);
        right = Vector3.Cross(new Vector3(0f, 1f, 0f), fore).normalized;
        up = Vector3.Cross(fore, right);
        Version++;
    }

    void CopyTrim(ShipBlueprint o) { SetTrim(o.Ballast, o.Yaw, o.Pitch); }

    public Vector3 Heading => fore; // as built
    public Vector3 Top => up;

    // From the grid to the flying ship, whose nose is its heading.
    public Vector3 At(Vector3 built) => Yaw == 0 && Pitch == 0 ? built
        : new Vector3(Vector3.Dot(built, right), Vector3.Dot(built, up), Vector3.Dot(built, fore));

    // And back.
    public Vector3 Built(Vector3 flown) => Yaw == 0 && Pitch == 0 ? flown : right * flown.x + up * flown.y + fore * flown.z;

    public Balance Weigh()
    {
        var b = new Balance();
        Vector3 com = Vector3.zero, tc = Vector3.zero;
        foreach (var kv in Blocks)
        {
            float m = MassOf(kv.Value);
            b.mass += m;
            com += (Vector3)kv.Key * m;
            if (!Pushes(kv.Value.type)) continue;
            float t = ThrustMult(kv.Value);
            b.push += t;
            tc += (Vector3)kv.Key * t;
            Vector3 push = Tilt.Push(kv.Value.turn) * t;
            b.along += push;
            b.twist += Vector3.Cross(At(kv.Key), push);
        }
        b.freeBuilt = com / b.mass;
        b.centreBuilt = Ballast == Vector3Int.zero ? b.freeBuilt : Inside(b.freeBuilt + (Vector3)Ballast * 0.1f);
        b.centre = At(b.centreBuilt);
        if (b.push > 0f) b.engineBuilt = tc / b.push;
        b.twist -= Vector3.Cross(b.centre, b.along);
        return b;
    }

    // The nearest place to p that is in a block.
    Vector3 Inside(Vector3 p)
    {
        Vector3 best = Vector3.zero;
        float near = float.MaxValue;
        foreach (var c in Blocks.Keys)
        {
            var q = new Vector3(Mathf.Clamp(p.x, c.x - 0.5f, c.x + 0.5f), Mathf.Clamp(p.y, c.y - 0.5f, c.y + 0.5f), Mathf.Clamp(p.z, c.z - 0.5f, c.z + 0.5f));
            float d = (q - p).sqrMagnitude;
            if (d < near) { near = d; best = q; }
        }
        return best;
    }

    // What its jets can do about a centre of mass there: more the further out they sit.
    // A ship with none can still limp round.
    public float Steer(Vector3 centre)
    {
        float s = 0.35f;
        foreach (var kv in Blocks)
            if (kv.Value.type == BlockType.Steering) s += (0.7f + 0.5f * (At(kv.Key) - centre).magnitude) * SteerMult(kv.Value);
        return s;
    }

    // Points the ship along the line from its engines through its weight, so it
    // flies straight as it is. False (and nothing changed) if that is too far round.
    public bool LineUp()
    {
        var b = Weigh();
        Vector3 way = b.centreBuilt - b.engineBuilt;
        if (b.push <= 0f || way.z < 0.05f) return false;
        way = way.normalized;
        Vector3 along = b.along.normalized; // engines tilted off the nose push that much to one side of it
        int yaw = Mathf.RoundToInt((Mathf.Atan2(way.x, way.z) - Mathf.Atan2(along.x, along.z)) * Mathf.Rad2Deg * 10f);
        int pitch = Mathf.RoundToInt((Mathf.Asin(Mathf.Clamp(way.y, -1f, 1f)) - Mathf.Asin(Mathf.Clamp(along.y, -1f, 1f))) * Mathf.Rad2Deg * 10f);
        if (Mathf.Abs(yaw) > MaxHeading || Mathf.Abs(pitch) > MaxHeading) return false;
        return Try(Ballast, yaw, pitch);
    }

    // Moves the weight across onto the engines' line instead, keeping the nose
    // where it is. False (and nothing changed) if that line misses the hull.
    public bool ShiftWeight()
    {
        var b = Weigh();
        if (b.push <= 0f) return false;
        Vector3 off = b.engineBuilt - b.freeBuilt, way = Built(b.along.normalized);
        off -= way * Vector3.Dot(off, way);
        return Try(new Vector3Int(Mathf.RoundToInt(off.x * 10f), Mathf.RoundToInt(off.y * 10f), Mathf.RoundToInt(off.z * 10f)), Yaw, Pitch);
    }

    bool Try(Vector3Int ballast, int yaw, int pitch)
    {
        Vector3Int was = Ballast;
        int y = Yaw, p = Pitch;
        SetTrim(ballast, yaw, pitch);
        if (Weigh().Straight) return true;
        SetTrim(was, y, p);
        return false;
    }

    // ── Per-block stats ──────────────────────────────────────────────────────

    // Every tier table is indexed by mark, so adding a tier is one row.
    static float Tier(BlockDef d, float mk1, float mk2, float mk3)
        => d.mk >= 3 ? mk3 : d.mk == 2 ? mk2 : mk1;

    public static float MassOf(BlockDef d)
        => d.Plain ? PlainMass(d) : (d.type == BlockType.Hull && d.mat > 0 ? Mats.Of(d.mat).mass : PlainMass(d)) * Shapes.Fill(d.shape);

    static float PlainMass(BlockDef d)
    {
        switch (d.type)
        {
            case BlockType.Core:     return 2.0f;
            case BlockType.Armor:    return Tier(d, 2.2f, 3.0f, 3.8f);
            case BlockType.Thruster: return Tier(d, 1.4f, 1.8f, 2.3f);
            case BlockType.Steering: return Tier(d, 0.8f, 1.0f, 1.3f);
            case BlockType.Gun:      return Tier(d, 1.1f, 1.4f, 1.8f);
            case BlockType.Cannon:   return Tier(d, 2.4f, 2.9f, 3.4f);
            case BlockType.Shield:   return Tier(d, 1.6f, 2.0f, 2.4f);
            case BlockType.Reactor:  return Tier(d, 2.0f, 2.6f, 3.2f);
            case BlockType.Missile:  return Tier(d, 1.8f, 2.2f, 2.6f);
            case BlockType.Laser:
            case BlockType.Web:
            case BlockType.Tether:
            case BlockType.Pulse:    return Tier(d, 1.4f, 1.7f, 2.0f);
            case BlockType.Heat:     return Tier(d, 1.6f, 1.8f, 2.0f);
            case BlockType.Turret:   return Tier(d, 2.2f, 2.8f, 3.4f);
            case BlockType.Hangar:   return Tier(d, 6f, 7f, 8f);
            case BlockType.Drive:    return Tier(d, 10f, 12f, 14f);
            case BlockType.Landing:  return Tier(d, 0.5f, 0.7f, 0.9f);
            // Hull gets LIGHTER with each alloy generation, not heavier.
            default:                 return Tier(d, 1.0f, 0.8f, 0.7f);
        }
    }

    // Hits a block soaks before it is destroyed. The Core never dies.
    public static int HpOf(BlockDef d)
    {
        int hp = d.type == BlockType.Hull && d.mat > 0 ? Mats.Of(d.mat).hits : PlainHp(d);
        return d.shape == Shape.Cube ? hp : Mathf.Max(1, Mathf.RoundToInt(hp * (0.5f + 0.5f * Shapes.Fill(d.shape))));
    }

    static int PlainHp(BlockDef d)
    {
        switch (d.type)
        {
            case BlockType.Armor:   return (int)Tier(d, 3f, 5f, 8f);
            case BlockType.Hull:    return (int)Tier(d, 1f, 2f, 3f);
            case BlockType.Reactor: return 2;
            case BlockType.Cannon:  return 2;
            case BlockType.Missile: return 2;
            case BlockType.Laser:
            case BlockType.Web:
            case BlockType.Tether:
            case BlockType.Pulse:   return 2;
            case BlockType.Heat:    return (int)Tier(d, 2f, 3f, 4f);
            case BlockType.Turret:  return (int)Tier(d, 3f, 4f, 6f);
            case BlockType.Hangar:  return (int)Tier(d, 4f, 5f, 7f);
            case BlockType.Drive:   return (int)Tier(d, 5f, 7f, 9f);
            case BlockType.Landing: return (int)Tier(d, 2f, 3f, 4f);
            default:                return 1;
        }
    }

    public static float ThrustMult(BlockDef d) => d.type == BlockType.Drive ? Tier(d, 8f, 14f, 22f) : Tier(d, 1f, 1.8f, 2.8f);
    public static float SteerMult(BlockDef d)  => Tier(d, 1f, 1.9f, 3.0f);

    // Seconds of turbo this block adds to the heat pool (engines, reactors).
    public static float HeatOf(BlockDef d)
        => d.type == BlockType.Thruster ? Tier(d, 4f, 10f, 20f)
         : d.type == BlockType.Drive    ? Tier(d, 6f, 12f, 22f)
         : d.type == BlockType.Reactor  ? Tier(d, 15f, 30f, 50f) : 0f;

    // Combined fire rate contribution of one gun.
    public static float FireRateOf(BlockDef d) => Tier(d, 1f, 1.7f, 2.3f);

    // Muzzle velocity of one gun's bolts.
    public static float BoltSpeedOf(BlockDef d) => Tier(d, 90f, 125f, 150f);

    // ── The new parts ────────────────────────────────────────────────────────
    public static int   CannonDamage(BlockDef d)   => (int)Tier(d, 2f, 3f, 4f);
    public static float CannonSpeed(BlockDef d)    => Tier(d, 70f, 85f, 100f);
    public static float CannonInterval(BlockDef d) => Tier(d, 1.8f, 1.5f, 1.2f);
    public static float ReloadOf(BlockDef d)       => Tier(d, 9f, 7.5f, 6f); // seconds a launcher takes over its next missile
    public static float ShieldOf(BlockDef d)       => d.type == BlockType.Shield ? Tier(d, 3f, 5f, 8f) : 0f;
    public static float ReactorBonus(BlockDef d)   => d.type == BlockType.Reactor ? Tier(d, 0.12f, 0.25f, 0.4f) : 0f;

    // Turrets: reach in metres, seconds between bolts, what one does, degrees a second.
    public static float TurretReach(int mk) => mk >= 3 ? 240f : mk == 2 ? 210f : 180f;
    public static float TurretPause(int mk) => mk >= 3 ? 0.6f : mk == 2 ? 0.75f : 0.9f;
    public static int TurretHits(int mk) => mk >= 3 ? 2 : 1;
    public static float TurretTurn(int mk) => mk >= 3 ? 260f : mk == 2 ? 200f : 150f; // a raider crossing close by goes round at ninety
    // Hangars: fighters each, and seconds to replace one that is lost.
    public static int FightersOf(int mk) => Mathf.Clamp(mk, 1, 3);
    public static float FighterWait(int mk) => mk >= 3 ? 20f : mk == 2 ? 28f : 38f;

    // Landing gear: what one can hold up, in the units engines push in. A Mk I carries
    // a small ship on most worlds; Umbra Vash takes nearly twice as much.
    public static float LandingLift(BlockDef d) => d.type == BlockType.Landing ? Tier(d, 500f, 1200f, 3500f) : 0f;
    public bool HasLanding { get { foreach (var d in Blocks.Values) if (d.type == BlockType.Landing) return true; return false; } }

    // Every ship must have it, so a ship without is given one: a free Mk I in the best
    // open place under the hull. False only if there is truly no room for it.
    public bool FitLanding() => HasLanding || LandingGear.Fit(this);

    // How fast a capital ship turns, in degrees a second: never nothing, never
    // nimble. `steer` is the jets' authority, the same sum as any ship's.
    public static float SureTurn(float steer, float mass) => 5f + 21f * steer / (steer + mass * 0.22f);

    // A single number for "how strong is this hull": the mission cards quote
    // a recommended power and the shipyard shows yours against it.
    public static int PowerOf(BlockDef d)
    {
        switch (d.type)
        {
            case BlockType.Core:     return 5;
            case BlockType.Hull:     return d.mat > 0 || d.shape != Shape.Cube ? HpOf(d) * 2 : (int)Tier(d, 2f, 4f, 6f);
            case BlockType.Armor:    return (int)Tier(d, 4f, 7f, 10f);
            case BlockType.Thruster: return (int)Tier(d, 4f, 8f, 12f);
            case BlockType.Steering: return (int)Tier(d, 3f, 6f, 9f);
            case BlockType.Gun:      return (int)Tier(d, 5f, 9f, 13f);
            case BlockType.Cannon:   return (int)Tier(d, 10f, 15f, 20f);
            case BlockType.Shield:   return (int)Tier(d, 8f, 14f, 20f);
            case BlockType.Reactor:  return (int)Tier(d, 8f, 14f, 20f);
            case BlockType.Missile:  return (int)Tier(d, 9f, 14f, 20f);
            case BlockType.Laser:
            case BlockType.Web:
            case BlockType.Tether:
            case BlockType.Pulse:    return (int)Tier(d, 8f, 13f, 18f);
            case BlockType.Heat:     return (int)Tier(d, 6f, 11f, 16f);
            case BlockType.Turret:   return (int)Tier(d, 9f, 15f, 22f);
            case BlockType.Hangar:   return (int)Tier(d, 20f, 32f, 45f);
            case BlockType.Drive:    return (int)Tier(d, 20f, 34f, 50f);
            case BlockType.Landing:  return (int)Tier(d, 1f, 3f, 5f);
            default:                 return 0;
        }
    }

    public int Power
    {
        get { int p = 0; foreach (var kv in Blocks) p += PowerOf(kv.Value); return p; }
    }

    public static string TypeName(BlockType t)
    {
        switch (t)
        {
            case BlockType.Steering: return "RCS";
            case BlockType.Shield:   return "Shield";
            case BlockType.Reactor:  return "Reactor";
            case BlockType.Cannon:   return "Cannon";
            case BlockType.Missile:  return "Missile";
            case BlockType.Heat:     return "Sun shield";
            case BlockType.Landing:  return "Landing gear";
            default:                 return t.ToString();
        }
    }

    public static string MarkName(int mk) => mk >= 3 ? "Mk III" : mk == 2 ? "Mk II" : "Mk I";

    // ── Editing ──────────────────────────────────────────────────────────────

    // Codec/network path: place without adjacency checks — callers run
    // PruneDisconnected afterward, so stray blocks still can't survive.
    // Bumped by every edit, so readers (the shipyard's engineering readout)
    // can cache derived numbers and recompute only when the hull changed.
    public int Version { get; private set; }

    public bool AddRaw(Vector3Int pos, BlockDef def)
    {
        if (def.type == BlockType.Core || Blocks.ContainsKey(pos) || Refuse(pos, def, OldReach) != null) return false;
        Blocks[pos] = def;
        Version++;
        return true;
    }

    // Another block in the same place.
    public void Put(Vector3Int pos, BlockDef def) { Blocks[pos] = def; Version++; }

    // Replace this design with another (the core always survives).
    public void CopyFrom(ShipBlueprint other)
    {
        Blocks.Clear();
        foreach (var kv in other.Blocks) Blocks[kv.Key] = kv.Value;
        if (!Blocks.ContainsKey(Vector3Int.zero))
            Blocks[Vector3Int.zero] = new BlockDef(BlockType.Core);
        CopyTrim(other);
        Version++;
    }

    public bool TryAdd(Vector3Int pos, BlockDef def)
    {
        if (def.type == BlockType.Core || Blocks.ContainsKey(pos) || Refuse(pos, def) != null) return false;
        if (!Faces.Any(f => Blocks.ContainsKey(pos + f))) return false;
        Blocks[pos] = def;
        Version++;
        return true;
    }

    // True when a cell has a face-adjacent block — i.e. something could be
    // bolted on there (field repair regrows a hull outward from what's left).
    public bool Touches(Vector3Int pos)
    {
        foreach (var f in Faces) if (Blocks.ContainsKey(pos + f)) return true;
        return false;
    }

    // Removes a block (never the Core). Returns every cell that actually went away,
    // including blocks orphaned from the Core by the removal.
    public List<Vector3Int> Remove(Vector3Int pos)
    {
        var removed = new List<Vector3Int>();
        if (pos == Vector3Int.zero || !Blocks.Remove(pos)) return removed;
        Version++;
        removed.Add(pos);
        if (!StillJoined(pos)) removed.AddRange(PruneDisconnected());
        return removed;
    }

    // True when whatever touched this cell still hangs together round it, which is
    // nearly always: then nothing came loose and the whole ship needn't be walked.
    static readonly Queue<Vector3Int> near = new Queue<Vector3Int>();
    static readonly HashSet<Vector3Int> met = new HashSet<Vector3Int>();
    bool StillJoined(Vector3Int gap)
    {
        near.Clear();
        met.Clear();
        int beside = 0;
        foreach (var f in Faces)
        {
            if (!Blocks.ContainsKey(gap + f)) continue;
            if (beside++ == 0) { near.Enqueue(gap + f); met.Add(gap + f); }
        }
        while (near.Count > 0)
        {
            var p = near.Dequeue();
            if ((p - gap).sqrMagnitude == 1) beside--;
            foreach (var f in Faces)
            {
                var n = p + f;
                var off = n - gap;
                if (n != gap && Mathf.Abs(off.x) < 3 && Mathf.Abs(off.y) < 3 && Mathf.Abs(off.z) < 3 && Blocks.ContainsKey(n) && met.Add(n)) near.Enqueue(n);
            }
        }
        return beside <= 0;
    }

    // Flood-fills from the Core and drops anything unreachable.
    public List<Vector3Int> PruneDisconnected()
    {
        var seen  = new HashSet<Vector3Int> { Vector3Int.zero };
        var queue = new Queue<Vector3Int>();
        queue.Enqueue(Vector3Int.zero);
        while (queue.Count > 0)
        {
            var p = queue.Dequeue();
            foreach (var f in Faces)
            {
                var n = p + f;
                if (Blocks.ContainsKey(n) && seen.Add(n)) queue.Enqueue(n);
            }
        }

        var orphans = new List<Vector3Int>();
        foreach (var p in Blocks.Keys) if (!seen.Contains(p)) orphans.Add(p);
        foreach (var p in orphans) Blocks.Remove(p);
        if (orphans.Count > 0) Version++;
        return orphans;
    }

    public int Count(BlockType t) => Blocks.Values.Count(v => v.type == t);
}
