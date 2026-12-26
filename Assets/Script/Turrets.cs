using System.Collections.Generic;
using UnityEngine;

// The turrets aboard one ship: each picks the nearest raider it can see, leads it
// and fires, all round but never through its own hull (ShipBlueprint.Clear). They
// are for ships too big to point their nose at anything. Each pilot's computer
// runs its own ship's; on everyone else's screen a turret only turns to follow
// the bolts that come out of it (Follow).
public class Turrets
{
    class Gun
    {
        public Vector3Int cell;
        public Transform mount, head;
        public Vector3 pivot;          // on the grid
        public int mk;
        public float next, look, idle;
        public Ship target;
        public Vector3 miss;
        public Vector3 follow;         // a friend's turret: the way its last bolt went
    }

    readonly Ship ship;
    readonly List<Gun> guns = new List<Gun>();
    float clock;
    static float lastSound;
    const float Speed = 135f, Down = -0.12f; // bolts, m/s; how far below its own deck it can aim

    public int Count => guns.Count;
    public int Firing { get; private set; }  // have somebody in their sights
    public int Shots { get; private set; }

    public Turrets(Ship s) { ship = s; }

    public void Add(Vector3Int cell, BlockDef def, Transform mount)
    {
        var bp = ship.Blueprint;
        var head = mount.Find(BlockVisuals.HeadName);
        if (head == null) head = BlockVisuals.Head(mount, def, ship.faction);
        Vector3 up = bp.Outward(cell, BlockType.Turret);
        guns.Add(new Gun { cell = cell, mount = mount, head = head, mk = def.mk, pivot = cell + up * 0.33f, look = guns.Count * 0.07f, next = clock + guns.Count * 0.11f });
    }

    public void Remove(Vector3Int cell)
    {
        for (int i = guns.Count - 1; i >= 0; i--)
            if (guns[i].cell == cell)
            {
                if (guns[i].mount != null) Object.Destroy(guns[i].mount.gameObject);
                guns.RemoveAt(i);
            }
    }

    // Stay quiet: the ship is parked, running, or nobody is at the controls.
    bool Held => ship.Remote || ship.Invulnerable || ship.TurboActive || ship.ThrusterCount == 0 && ship.faction != Faction.Player;

    public void Tick(float dt)
    {
        Firing = 0;
        if (guns.Count == 0 || dt <= 0f) return;
        clock += dt;
        bool held = Held;
        var gm = GameManager.Instance;
        Vector3 drift = Targeting.Moving(ship);
        foreach (var g in guns)
        {
            if (g.head == null) continue;
            Vector3 from = g.head.position, up = g.mount.up, want = g.mount.forward;
            bool aimed = false;
            float slack = 3f;
            float reach = ShipBlueprint.TurretReach(g.mk);
            if (ship.Remote) { if (g.idle > 0f) { g.idle -= dt; want = g.follow; } }
            else if (!held && gm != null)
            {
                g.look -= dt;
                if (g.look <= 0f)
                {
                    g.look = 0.35f;
                    g.target = Pick(gm.Ships, g, from, up, reach);
                    g.miss = Random.insideUnitSphere * 0.022f;
                }
                if (g.target != null && g.target.Body != null && !g.target.Invulnerable)
                {
                    Vector3 to = g.target.transform.position - from, rel = Targeting.Moving(g.target) - drift;
                    float t;
                    if (Targeting.Lead(to, rel, Speed, out t) && t < 3f) to += rel * t;
                    want = to.normalized + g.miss;
                    aimed = to.sqrMagnitude < reach * reach * 1.3f;
                    slack = Mathf.Clamp(130f / to.magnitude, 2f, 7f); // within a couple of metres of it
                }
            }
            if (aimed) Firing++;
            // Never down through its own deck.
            float dip = Vector3.Dot(want, up);
            if (dip < Down) { want += up * (Down - dip); aimed = false; }
            var face = Quaternion.LookRotation(want, up);
            g.head.rotation = Quaternion.RotateTowards(g.head.rotation, face, ShipBlueprint.TurretTurn(g.mk) * dt);
            if (!aimed || clock < g.next || Quaternion.Angle(g.head.rotation, face) > slack) continue;
            if (!Open(g, g.head.forward)) { g.look = Mathf.Min(g.look, 0.1f); continue; }
            Fire(g, from, drift);
        }
    }

    bool Open(Gun g, Vector3 way) => ship.Blueprint.Clear(g.pivot, ship.Blueprint.Built(ship.transform.InverseTransformDirection(way)), g.cell);

    Ship Pick(List<Ship> all, Gun g, Vector3 from, Vector3 up, float reach)
    {
        Ship best = null;
        float near = reach;
        foreach (var s in all)
        {
            if (s == null || s.Body == null || s.Invulnerable || Bullet.Friends(s.faction, ship.faction)) continue;
            Vector3 to = s.transform.position - from;
            float far = to.magnitude;
            float worth = s == ship.Locked ? far * 0.5f : far; // whoever the pilot is after comes first
            if (far > reach || far < 2f || worth >= near || Vector3.Dot(to / far, up) < Down || !Open(g, to / far)) continue;
            RaycastHit hit; // not at somebody behind a hill
            Vector3 clear = from + to / far * Mathf.Min(far - 1f, ship.Reach);
            if (Physics.Raycast(clear, to / far, out hit, Mathf.Max(0.1f, far - ship.Reach - 4f), 1, QueryTriggerInteraction.Ignore) && hit.collider.GetComponentInParent<Ship>() == null) continue;
            near = worth;
            best = s;
        }
        return best;
    }

    void Fire(Gun g, Vector3 from, Vector3 drift)
    {
        g.next = clock + ShipBlueprint.TurretPause(g.mk) * Random.Range(0.92f, 1.08f);
        Shots++;
        Vector3 way = g.head.forward, muzzle = from + way * 1.5f + (g.mk > 1 ? g.head.right * ((Shots & 1) == 0 ? 0.14f : -0.14f) : Vector3.zero);
        Vector3 vel = way * Speed + drift;
        int hits = ShipBlueprint.TurretHits(g.mk);
        Bullet.Spawn(muzzle, vel, ship.faction, ship, hits, hits > 1 ? 1.4f : 1.1f);
        Crew.Fired(ship, muzzle, vel, hits);
        FX.MuzzleFlash(muzzle, FX.Accent(ship.faction));
        if (Time.time - lastSound < 0.06f) return; // a broadside is one roar, not sixteen
        lastSound = Time.time;
        SFX.Play(SFX.Id.Laser, muzzle, 0.42f, 0.8f);
    }

    // A friend's bolt left from here, going that way.
    public void Follow(Vector3 at, Vector3 way)
    {
        Gun near = null;
        float best = 9f;
        foreach (var g in guns)
        {
            if (g.head == null) continue;
            float d = (g.head.position - at).sqrMagnitude;
            if (d < best) { best = d; near = g; }
        }
        if (near == null) return;
        near.follow = way.normalized;
        near.idle = 1.5f;
    }
}
