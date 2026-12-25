using System.Collections.Generic;
using System.Linq;
using UnityEngine;

// Order matters: ship codes store the integer, so new types go on the END.
//   Cannon  — slow heavy mount: one bolt worth 2/3/4 hits every ~1.5 s
//   Shield  — a bubble that soaks hits before the hull does, then recharges
//   Reactor — more turbo pool and a thrust bonus for every engine aboard
//   Missile — a launcher: one guided missile, then it reloads itself
public enum BlockType { Core, Hull, Armor, Thruster, Steering, Gun, Cannon, Shield, Reactor, Missile }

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

    public const int MaxMk = 3;
    public const int MaxType = (int)BlockType.Missile; // NetCodec's upper bound

    public BlockDef(BlockType t, int m = 1)
    {
        type = t;
        mk = Mathf.Clamp(m, 1, MaxMk);
    }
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

    public ShipBlueprint()
    {
        Blocks[Vector3Int.zero] = new BlockDef(BlockType.Core);
    }

    public ShipBlueprint Clone()
    {
        var bp = new ShipBlueprint();
        foreach (var kv in Blocks) bp.Blocks[kv.Key] = kv.Value;
        return bp;
    }

    // ── Per-block stats ──────────────────────────────────────────────────────

    // Every tier table is indexed by mark, so adding a tier is one row.
    static float Tier(BlockDef d, float mk1, float mk2, float mk3)
        => d.mk >= 3 ? mk3 : d.mk == 2 ? mk2 : mk1;

    public static float MassOf(BlockDef d)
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
            // Hull gets LIGHTER with each alloy generation, not heavier.
            default:                 return Tier(d, 1.0f, 0.8f, 0.7f);
        }
    }

    // Hits a block soaks before it is destroyed. The Core never dies.
    public static int HpOf(BlockDef d)
    {
        switch (d.type)
        {
            case BlockType.Armor:   return (int)Tier(d, 3f, 5f, 8f);
            case BlockType.Hull:    return (int)Tier(d, 1f, 2f, 3f);
            case BlockType.Reactor: return 2;
            case BlockType.Cannon:  return 2;
            case BlockType.Missile: return 2;
            default:                return 1;
        }
    }

    public static float ThrustMult(BlockDef d) => Tier(d, 1f, 1.8f, 2.8f);
    public static float SteerMult(BlockDef d)  => Tier(d, 1f, 1.9f, 3.0f);

    // Seconds of turbo this block adds to the heat pool (engines, reactors).
    public static float HeatOf(BlockDef d)
        => d.type == BlockType.Thruster ? Tier(d, 4f, 10f, 20f)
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

    // A single number for "how strong is this hull": the mission cards quote
    // a recommended power and the shipyard shows yours against it.
    public static int PowerOf(BlockDef d)
    {
        switch (d.type)
        {
            case BlockType.Core:     return 5;
            case BlockType.Hull:     return (int)Tier(d, 2f, 4f, 6f);
            case BlockType.Armor:    return (int)Tier(d, 4f, 7f, 10f);
            case BlockType.Thruster: return (int)Tier(d, 4f, 8f, 12f);
            case BlockType.Steering: return (int)Tier(d, 3f, 6f, 9f);
            case BlockType.Gun:      return (int)Tier(d, 5f, 9f, 13f);
            case BlockType.Cannon:   return (int)Tier(d, 10f, 15f, 20f);
            case BlockType.Shield:   return (int)Tier(d, 8f, 14f, 20f);
            case BlockType.Reactor:  return (int)Tier(d, 8f, 14f, 20f);
            case BlockType.Missile:  return (int)Tier(d, 9f, 14f, 20f);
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
            default:                 return t.ToString();
        }
    }

    public static string MarkName(int mk) => mk >= 3 ? "Mk III" : mk == 2 ? "Mk II" : "Mk I";

    // True when this design carries at least one block of that type at that
    // mark or better — the gate for every Mk III active ability.
    public bool HasTier(BlockType t, int minMk)
    {
        foreach (var kv in Blocks)
            if (kv.Value.type == t && kv.Value.mk >= minMk) return true;
        return false;
    }

    // ── Editing ──────────────────────────────────────────────────────────────

    // Codec/network path: place without adjacency checks — callers run
    // PruneDisconnected afterward, so stray blocks still can't survive.
    // Bumped by every edit, so readers (the shipyard's engineering readout)
    // can cache derived numbers and recompute only when the hull changed.
    public int Version { get; private set; }

    public bool AddRaw(Vector3Int pos, BlockDef def)
    {
        if (def.type == BlockType.Core || Blocks.ContainsKey(pos)) return false;
        Blocks[pos] = def;
        Version++;
        return true;
    }

    // Replace this design with another (the core always survives).
    public void CopyFrom(ShipBlueprint other)
    {
        Blocks.Clear();
        foreach (var kv in other.Blocks) Blocks[kv.Key] = kv.Value;
        if (!Blocks.ContainsKey(Vector3Int.zero))
            Blocks[Vector3Int.zero] = new BlockDef(BlockType.Core);
        Version++;
    }

    public bool TryAdd(Vector3Int pos, BlockDef def)
    {
        if (def.type == BlockType.Core || Blocks.ContainsKey(pos)) return false;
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
        removed.AddRange(PruneDisconnected());
        return removed;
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
