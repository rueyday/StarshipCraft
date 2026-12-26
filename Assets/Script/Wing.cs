using System.Collections.Generic;
using UnityEngine;

// The fighters in a ship's hangars. They go out by themselves when raiders come
// near, fight and fly formation like any wingman (NPCController, and the same
// orders: hail one and tell it to form up and it stays out), come home when it is
// quiet, and are replaced a while after they are lost. In a crew they belong to
// the pilot whose ship they came from, whose computer runs them: Crew sends them
// on like its other NPCs, and nobody else ever launches or docks them.
public class Wing
{
    public const int Most = 6;       // out of one ship, whatever it is built of
    const float Alarm = 650f, Quiet = 12f, Between = 1.5f;

    class Bay { public Vector3Int cell; public Vector3 at, way; public int mk; }
    class Pilot { public Ship ship; public NPCController ai; public float ready; public bool away, home; public float late; public Bay bay; }

    readonly Ship ship;
    readonly List<Bay> bays = new List<Bay>();
    readonly List<Pilot> pilots = new List<Pilot>();
    float look, next, calm = Quiet, textT;
    bool raiders;
    int seq;

    public Wing(Ship s) { ship = s; }

    public bool Any => pilots.Count > 0;
    public int Total => pilots.Count;
    public int Out { get { int n = 0; foreach (var p in pilots) if (p.ship != null) n++; return n; } }
    public int Ready { get { int n = 0; foreach (var p in pilots) if (p.ship == null && Time.time >= p.ready) n++; return n; } }
    public string Text = "";         // for the HUD
    public int Lost { get; private set; }

    // How many a design carries; hangars with nowhere open to launch from carry none.
    public static int CarriedBy(ShipBlueprint bp)
    {
        int n = 0;
        foreach (var kv in bp.Blocks)
            if (kv.Value.type == BlockType.Hangar && bp.Outward(kv.Key, BlockType.Hangar) != Vector3Int.zero) n += ShipBlueprint.FightersOf(kv.Value.mk);
        return Mathf.Min(n, Most);
    }

    public void Refit(ShipBlueprint bp)
    {
        bays.Clear();
        foreach (var kv in bp.Blocks)
        {
            if (kv.Value.type != BlockType.Hangar) continue;
            Vector3 way = bp.Outward(kv.Key, BlockType.Hangar);
            if (way != Vector3.zero) bays.Add(new Bay { cell = kv.Key, at = bp.At(kv.Key), way = bp.At(way), mk = kv.Value.mk });
        }
        int want = CarriedBy(bp);
        while (pilots.Count < want) pilots.Add(new Pilot());
        for (int i = pilots.Count - 1; i >= 0 && pilots.Count > want; i--) if (pilots[i].ship == null) pilots.RemoveAt(i); // the rest fight on
        foreach (var p in pilots) if (p.bay != null) p.bay = bays.Find(b => b.cell == p.bay.cell);
    }

    public void Tick(GameManager gm, float dt)
    {
        if (pilots.Count == 0 || gm == null || ship.Remote) return;
        look -= dt;
        if (look <= 0f)
        {
            look = 0.5f;
            raiders = false;
            foreach (var s in gm.Ships)
                if (s != null && s.faction == Faction.Enemy && !s.Invulnerable && (s.transform.position - ship.transform.position).sqrMagnitude < Alarm * Alarm) { raiders = true; break; }
        }
        bool flying = gm.Foot == null && !ship.Invulnerable && !ship.TurboActive && !gm.InTransit;
        calm = raiders && flying ? 0f : calm + dt;
        next -= dt;
        for (int i = pilots.Count - 1; i >= 0; i--)
        {
            var p = pilots[i];
            if (p.away && p.ship == null) // shot down, and its NPCController with it
            {
                p.away = false;
                p.ai = null;
                p.ready = Time.time + ShipBlueprint.FighterWait(p.bay != null ? p.bay.mk : 1);
                p.home = false;
                Lost++;
                if (pilots.Count > CarriedBy(ship.Blueprint)) pilots.RemoveAt(i);
                continue;
            }
            if (p.ship != null) { Fly(gm, p); continue; }
            if (raiders && flying && bays.Count > 0 && next <= 0f && Time.time >= p.ready) { next = Between; Launch(gm, p); }
        }
        textT -= dt;
        if (textT > 0f) return;
        textT = 0.25f;
        int away = Out, ready = Ready;
        Text = away + " OUT  ·  " + ready + " IN";
    }

    void Launch(GameManager gm, Pilot p)
    {
        p.bay = bays[seq++ % bays.Count];
        Vector3 way = ship.transform.TransformDirection(p.bay.way), at = ship.transform.TransformPoint(p.bay.at + p.bay.way * 2.2f);
        var up = Mathf.Abs(Vector3.Dot(way, ship.transform.up)) > 0.9f ? ship.transform.forward : ship.transform.up;
        p.ship = gm.Launched(Fighter(p.bay.mk), at, Quaternion.LookRotation(way, up));
        p.ship.FromHangar = true;
        p.ship.scoreValue = 0;
        p.ship.Solid(false); // until it is clear of the bay it came out of
        p.ship.Body.velocity = Targeting.Moving(ship) + way * 26f;
        p.away = true;
        p.ai = p.ship.gameObject.AddComponent<NPCController>();
        p.ai.Callsign = "FIGHTER " + (1 + pilots.IndexOf(p));
        p.home = false;
        FX.Flash(at, FX.Accent(Faction.Ally), 3f, 0.3f);
        SFX.Play(SFX.Id.Missile, at, 0.6f, 0.7f);
    }

    void Fly(GameManager gm, Pilot p)
    {
        Vector3 off = p.ship.transform.position - ship.transform.position;
        float clear = ship.Reach + 5f;
        bool near = off.sqrMagnitude < clear * clear;
        if (!p.home)
        {
            if (!near) p.ship.Solid(true);
            if (calm > Quiet && !p.ai.HoldFormation || off.sqrMagnitude > 1500f * 1500f) { p.home = true; p.late = 0f; }
            else return;
        }
        if (raiders && calm < 1f && !near) { p.home = false; p.ai.Home = null; return; } // turn round, there's more
        if (p.bay == null) p.bay = bays.Count > 0 ? bays[0] : null;
        if (p.bay == null) { p.home = false; p.ai.Home = null; return; } // nowhere to go: fight on
        // In front of the mouth first, then straight in.
        Vector3 door = ship.transform.TransformPoint(p.bay.at + p.bay.way * 1.5f), out_ = ship.transform.TransformDirection(p.bay.way), from = p.ship.transform.position - door;
        float ahead = Vector3.Dot(from, out_), aside = (from - out_ * ahead).magnitude;
        bool lined = ahead > 0f && aside < 4f + ahead * 0.35f;
        p.ai.Home = lined ? door : door + out_ * 45f;
        p.ship.Solid(!near && !lined);
        // Fast ship, slow fighter: far behind or taking too long, it is simply home.
        p.late += Time.deltaTime;
        if (from.magnitude > (lined ? 7f : 3f) && off.sqrMagnitude < 1500f * 1500f && p.late < 25f) return;
        Dock(gm, p, true);
    }

    void Dock(GameManager gm, Pilot p, bool seen)
    {
        if (seen && p.ship != null)
        {
            FX.Flash(p.ship.transform.position, FX.Accent(Faction.Ally), 2.5f, 0.25f);
            SFX.Play(SFX.Id.Clank, p.ship.transform.position, 0.5f, 1.2f);
        }
        if (p.ship != null)
        {
            Crew.Docked(p.ship);
            gm.Ships.Remove(p.ship);
            Object.Destroy(p.ship.gameObject);
        }
        p.ship = null;
        p.ai = null;
        p.away = p.home = false;
        p.ready = Time.time + 4f; // fuel, and a word with the crew chief
    }

    // Everybody in, at once: the ship is about to be somewhere else.
    public void Recall(GameManager gm) { foreach (var p in pilots) if (p.ship != null) Dock(gm, p, false); }

    // What they fly: small, quick, and one of three marks. No Unity, so Validate.cs can weigh it.
    public static ShipBlueprint Fighter(int mk)
    {
        var bp = new ShipBlueprint();
        bp.TryAdd(new Vector3Int(0, 0, 1), new BlockDef(BlockType.Gun, mk));
        bp.TryAdd(new Vector3Int(-1, 0, 0), new BlockDef(BlockType.Hull, mk));
        bp.TryAdd(new Vector3Int(1, 0, 0), new BlockDef(BlockType.Hull, mk));
        bp.TryAdd(new Vector3Int(-1, 0, -1), new BlockDef(BlockType.Thruster, mk));
        bp.TryAdd(new Vector3Int(1, 0, -1), new BlockDef(BlockType.Thruster, mk));
        bp.TryAdd(new Vector3Int(0, 1, 0), new BlockDef(BlockType.Steering, mk));
        bp.TryAdd(new Vector3Int(0, -1, 0), new BlockDef(BlockType.Steering, mk));
        if (mk >= 2) bp.TryAdd(new Vector3Int(0, 0, -1), new BlockDef(BlockType.Shield, 1));
        return bp;
    }
}
