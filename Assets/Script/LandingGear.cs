using System.Collections.Generic;
using UnityEngine;

// Landing gear: legs with repulsor pads under a ship. Down, they push back against a
// world's pull, so the ship hangs where it is with its engines off; near the ground
// they catch it, level it and stand it on its feet. Up, the world pulls, and the ship
// is about 40% faster: that is the trade. Turbo and races fold them by themselves.
//
// How much they carry is a force (ShipBlueprint.LandingLift), so a heavy ship or a
// heavy world wants more or better ones; whatever they can't carry still falls, only
// slower. Every pilot's ship must have one to launch (GameManager.ReadyToLaunch).
// Raiders and wingmen have none and fly as they always did. With it shot off, Ship's
// own LiftAt, PushOff and ComeLoose still get a ship down and up again.
public class LandingGear
{
    public const float Near = 25f;     // metres over the ground where it starts to catch the ship
    public const float Slow = 0.7f;    // top speed with the legs in the wind
    public const float Foot = 1.23f;   // from the middle of the block to the ground it stands on
    const float Swing = 0.55f;         // seconds to come down or fold
    const float Stands = 0.4f;         // this close the legs themselves carry the ship

    class Set { public Vector3Int cell; public Transform[] legs; public int mk; }

    readonly Ship ship;
    readonly List<Set> sets = new List<Set>();
    float force, open, askT;
    bool was;              // down, as last heard
    int thud;              // 1: the feet have just met the ground; 2: they are on it

    public bool Any { get; private set; }
    public bool Down { get; private set; }   // working now, not just switched on
    public float Stance { get; private set; } // from the ship's middle to the ground, stood on its feet
    public float Open => open;

    public LandingGear(Ship s) { ship = s; }

    // Is there a world under us, and nothing that folds the legs by itself?
    static bool Over { get { var gm = GameManager.Instance; return gm != null && gm.Surface != null && !gm.InTransit && !Race.On; } }

    // ── Aboard ───────────────────────────────────────────────────────────────

    public void Add(Vector3Int cell, BlockDef def, Transform block)
    {
        var hinge = block.Find(BlockVisuals.LegsName);
        if (hinge == null) hinge = BlockVisuals.Legs(block, def, ship.faction);
        var legs = new Transform[hinge.childCount];
        for (int i = 0; i < legs.Length; i++) legs[i] = hinge.GetChild(i);
        var set = new Set { cell = cell, legs = legs, mk = def.mk };
        sets.Add(set);
        Pose(set, open);
    }

    // Ship.RebuildPhysics: what is still aboard.
    public void Refit(ShipBlueprint bp)
    {
        for (int i = sets.Count - 1; i >= 0; i--) if (!bp.Blocks.ContainsKey(sets[i].cell)) sets.RemoveAt(i);
        force = 0f;
        Any = false;
        Stance = ship.Belly;
        foreach (var kv in bp.Blocks)
        {
            if (kv.Value.type != BlockType.Landing) continue;
            Any = true;
            force += ShipBlueprint.LandingLift(kv.Value);
            if (Free(bp, kv.Key)) Stance = Mathf.Max(Stance, Foot - bp.At(kv.Key).y);
        }
        Look();
    }

    static bool Free(ShipBlueprint bp, Vector3Int cell) => !bp.Blocks.ContainsKey(cell + Vector3Int.down);

    void Look() { Down = ship.LandingOn && Any && !ship.TurboActive && Over; }

    // How much of the ship's weight it carries, 1 for all of it.
    public float Share(float g) => g < 0.01f ? 1f : Mathf.Min(1f, force / (ship.Body.mass * g));

    // ── Flight ───────────────────────────────────────────────────────────────

    // Every physics step. `weight` is the world's pull, `pull` what is left of it to
    // fight (a capital ship floats on its own), `lift` what take-off already gives.
    public void Press(float weight, float pull, float lift)
    {
        Look();
        if (!Down || weight < 0.01f) { thud = 0; return; } // where Lumen Vash throws you up, it throws you up
        var body = ship.Body;
        float share = Share(weight), up = pull * share, fall = body.velocity.y;
        bool idle = Mathf.Abs(ship.ThrustInput) < 0.05f;
        Vector3 lie;
        float gap = Gap(out lie);
        if (gap < Near)
        {
            bool stood = gap < Stands;
            float grip = stood ? 1f : share;
            if (stood) up = pull;
            // As fast as it can still be stopped; with the engines off, gently all the way down.
            float want = !idle ? Mathf.Max(fall, -0.8f - Mathf.Max(0f, gap) * 0.9f)
                       : gap > 0.15f ? -Mathf.Clamp(gap * 0.5f, 0.8f, 6f) : Mathf.Clamp(-gap * 5f, -0.5f, 2.5f);
            up += Mathf.Clamp((want - fall) * 5f, idle ? -6f : 0f, 40f) * grip;
            if (idle) Settle(body, gap, grip, stood, lie);
            if (stood && idle) { if (thud == 0) thud = 1; } else if (gap > 2f) thud = 0;
        }
        else if (idle)
        {
            up -= Mathf.Clamp(fall * 0.6f, -8f, 8f) * share; // hangs where it is
            if (ship.Big) Level(body, (1f - Mathf.Clamp01(ship.TorqueInput.magnitude)) * share * 0.3f, Vector3.up);
        }
        if (lift > 0f) up = Mathf.Max(0f, up - lift);
        body.AddForce(Vector3.up * up, ForceMode.Acceleration);
    }

    static readonly Vector3[] Parts = { new Vector3(0f, 0f, 1f), new Vector3(0f, 0f, -1f), new Vector3(1f, 0f, -0.5f), new Vector3(-1f, 0f, -0.5f) };

    // From the feet to the ground. A capital ship is longer than a street: it stops for
    // whatever is highest under any part of it, and stands level.
    float Gap(out Vector3 lie)
    {
        float far = Near + Stance, least = ship.Below(far, out lie);
        if (ship.Big)
        {
            Vector3 half = ship.HullSize * 0.42f, any;
            foreach (var part in Parts) least = Mathf.Min(least, ship.Below(far, out any, Vector3.Scale(half, part)));
            lie = Vector3.up;
        }
        return least - Stance;
    }

    // Level with the ground and not sliding along it. The stick still turns the ship
    // until it is low.
    void Settle(Rigidbody body, float gap, float grip, bool stood, Vector3 lie)
    {
        float low = stood ? 1f : 1f - gap / Near;
        Vector3 slide = body.velocity;
        slide.y = 0f;
        body.AddForce(-slide * (stood ? 4f : 1.2f * low) * grip, ForceMode.Acceleration);
        float hold = stood ? 1f : low * (1f - Mathf.Clamp01(ship.TorqueInput.magnitude)) * grip;
        Level(body, hold, lie);
    }

    void Level(Rigidbody body, float hold, Vector3 lie)
    {
        Vector3 top = ship.transform.up, over = Vector3.Dot(top, lie) < -0.9f ? ship.transform.forward : Vector3.Cross(top, lie);
        body.AddTorque(over * 7f * hold - body.angularVelocity * 2.2f * hold, ForceMode.Acceleration);
    }

    // ── What is seen and heard, every frame ──────────────────────────────────

    public void Tick(float dt)
    {
        if (ship.Remote) // nobody sends it: a friend low and slow over a world is landing
        {
            askT -= dt;
            if (askT <= 0f)
            {
                askT = 0.4f;
                Vector3 lie;
                Down = Any && Over && ship.Drift.sqrMagnitude < 45f * 45f && ship.Below(60f, out lie) < 60f;
            }
        }
        else Look();
        bool mine = ship.faction == Faction.Player && !ship.Remote;
        if (Down != was)
        {
            was = Down;
            if (mine) SFX.Ui(SFX.Id.Legs, 0.6f, Down ? 1f : 1.22f);
        }
        if (thud == 1)
        {
            thud = 2;
            if (mine)
            {
                SFX.Play(SFX.Id.Clank, ship.transform.position, 0.6f, 0.7f);
                FX.Impact(ship.transform.position - ship.transform.up * Stance, new Color(0.7f, 0.64f, 0.54f));
            }
        }
        float to = Down ? 1f : 0f;
        if (open == to) return;
        open = Mathf.MoveTowards(open, to, dt / Swing);
        foreach (var s in sets) Pose(s, open);
    }

    void Pose(Set s, float k)
    {
        if (!Free(ship.Blueprint, s.cell)) k = 0f; // something is built right under it
        foreach (var leg in s.legs) if (leg == null) return;
        BlockVisuals.PoseLegs(s.legs, s.mk, k);
    }

    // ── Where one goes on a ship that has none ───────────────────────────────

    static readonly Vector3Int[] Sides = { new Vector3Int(0, 1, 0), new Vector3Int(1, 0, 0), new Vector3Int(-1, 0, 0), new Vector3Int(0, 0, 1), new Vector3Int(0, 0, -1), new Vector3Int(0, -1, 0) };
    static readonly Vector3Int Ahead = new Vector3Int(0, 0, 1), Under = new Vector3Int(0, -1, 0);

    // A Mk I in the best open place under the hull: low, near the middle of its weight,
    // out of the way of guns and engines. If there is no such place, anywhere it can be
    // bolted on. False when there is truly no room. No Unity calls (Validate.cs).
    public static bool Fit(ShipBlueprint bp)
    {
        var def = new BlockDef(BlockType.Landing);
        var weight = bp.Weigh();
        Vector3 mid = weight.centreBuilt;
        int low = 0;
        foreach (var c in bp.Blocks.Keys) low = Mathf.Min(low, c.y);
        var spots = new List<KeyValuePair<float, Vector3Int>>();
        var seen = new HashSet<Vector3Int>();
        foreach (var c in bp.Blocks.Keys)
            foreach (var s in Sides)
            {
                Vector3Int at = c - s; // bolted to c, which is on its side s
                if (bp.Blocks.ContainsKey(at) || !seen.Add(at) || bp.Refuse(at, def) != null || InTheWay(bp, at)) continue;
                float score = Mathf.Abs(at.x - mid.x) * 2f + Mathf.Abs(at.z - mid.z) + (at.y - low + 1) * 3f;
                BlockDef over;
                if (!bp.Blocks.TryGetValue(at - Under, out over)) score += 60f;
                else if (over.type != BlockType.Core && !Shapes.Fits(over.type)) score += 4f; // plating holds it best
                for (int y = at.y - 1; y >= low; y--) if (bp.Blocks.ContainsKey(new Vector3Int(at.x, y, at.z))) { score += 200f; break; }
                spots.Add(new KeyValuePair<float, Vector3Int>(score, at));
            }
        if (spots.Count == 0) return false;
        spots.Sort((a, b) => a.Key != b.Key ? a.Key.CompareTo(b.Key) : a.Value.x != b.Value.x ? a.Value.x - b.Value.x : a.Value.y != b.Value.y ? a.Value.y - b.Value.y : a.Value.z - b.Value.z);
        // The first of them that leaves the ship flying straight and its turrets and bays open.
        int shut = Shut(bp);
        for (int i = 0; i < spots.Count && i < 16; i++)
        {
            bp.AddRaw(spots[i].Value, def);
            if (Shut(bp) <= shut && (!weight.Straight || bp.Weigh().Straight)) return true;
            bp.Remove(spots[i].Value);
        }
        return bp.AddRaw(spots[0].Value, def);
    }

    // In an engine's exhaust, or in front of something that fires.
    static bool InTheWay(ShipBlueprint bp, Vector3Int at)
    {
        BlockDef d;
        for (int k = 1; k <= 2; k++)
        {
            if (bp.Blocks.TryGetValue(at + Ahead * k, out d) && ShipBlueprint.Pushes(d.type)) return true;
            if (bp.Blocks.TryGetValue(at - Ahead * k, out d) && (d.type == BlockType.Gun || d.type == BlockType.Cannon || d.type == BlockType.Missile || Gear.Is(d.type))) return true;
        }
        return false;
    }

    static int Shut(ShipBlueprint bp)
    {
        int n = 0;
        foreach (var kv in bp.Blocks)
            if ((kv.Value.type == BlockType.Turret || kv.Value.type == BlockType.Hangar) && bp.Outward(kv.Key, kv.Value.type) == Vector3Int.zero) n++;
        return n;
    }
}
