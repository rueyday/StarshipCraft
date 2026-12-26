using UnityEngine;

// Dogfight AI shared by allies and enemies.
//  Enemies hunt the player (and the player's allies). Allies hunt enemies and
//  fall into formation near the player when nothing hostile is around.
//
//  A fighter flies attack RUNS, not a parking orbit: it leads its shots with
//  the same intercept math as the player's reticle, and when it gets too
//  close to turn inside its target it slashes past, extends, and comes back
//  around. Taking a hit makes it jink. Mk III hulls use their hardware: flip
//  when the target is behind, blink to close a long gap.
//  GameSettings.npcSkill scales turn sharpness, throttle, and how honest the
//  aim is (low skill = more scatter).
public class NPCController : MonoBehaviour
{
    Ship ship;
    Ship target;         // hostile ship being hunted (may be null)
    float retarget;
    float wanderSeed;

    // Wingman orders (hail an ally and answer Y/N): "form on me" keeps the
    // ship in its formation slot and only fires at hostiles that come close.
    [HideInInspector] public bool HoldFormation;
    [HideInInspector] public string Callsign = "";
    // Capital hulls don't joust: they hold range and keep the battery on you.
    [HideInInspector] public bool Capital;
    // A fighter called back to its hangar flies here and shoots at nothing (Wing).
    public Vector3? Home;
    const float HoldEngageRange = 70f;

    const float PreferredRange = 28f;
    const float BreakRange     = 20f;   // closer than this: slash past, don't park
    const float FireRange      = 75f;
    const float FireCone       = 10f;   // degrees

    // Missiles: hold you in the cone long enough and one comes. The player hears
    // the lock first. Never more than two after the same ship.
    const float MissileMin = 75f, MissileMax = 420f, LockTime = 1.6f;
    const float MissileCone = 45f; // wide: the nose is on the lead point for the guns, not on the target
    float lockT, missileT = 1f, flareCheck;
    static float lastAtPlayer;

    void Missiles(float dt, float dist)
    {
        missileT -= dt;
        flareCheck -= dt;
        float close;
        if (flareCheck <= 0f && Missile.After(ship, out close) != null && close < 130f)
        {
            flareCheck = 1.2f; // one chance per approach, better with skill
            if (Random.value < 0.3f * Skill) ship.DropFlares();
        }
        if (!ship.HasMissiles || missileT > 0f) return;
        bool held = dist > MissileMin && dist < MissileMax && Vector3.Angle(transform.forward, target.transform.position - transform.position) < MissileCone;
        lockT = held ? lockT + dt : 0f;
        if (!held) return;
        var gm = GameManager.Instance;
        bool atPlayer = gm != null && target == gm.PlayerShip;
        if (atPlayer && Time.time - lastAtPlayer < 9f) { lockT = 0f; return; } // one worry at a time
        if (atPlayer) gm.OnLocked();
        if (lockT < LockTime) return;
        lockT = 0f;
        int after = 0;
        foreach (var m in Missile.Live) if (m != null && m.Target == target && !m.Lured) after++;
        if (after >= 2 || !ship.TryMissile(target)) return;
        missileT = Random.Range(7f, 12f);
        if (atPlayer) lastAtPlayer = Time.time;
    }

    enum Mode { Attack, BreakOff }
    Mode mode;
    float modeT;          // BreakOff: time left. Attack: time before another break is allowed.
    Vector3 breakDir;
    bool opening;
    float jinkT, jinkSign;
    float errT;
    Vector3 aimErr;

    static float Skill => GameManager.Instance != null ? GameManager.Instance.NpcSkill : GameSettings.npcSkill;

    void Awake()
    {
        ship = GetComponent<Ship>();
        wanderSeed = Random.value * 100f;
    }

    void Update()
    {
        var gm = GameManager.Instance;
        if (gm == null || ship.Body == null) return;
        float dt = Time.deltaTime;

        if (Home.HasValue) { target = null; Steer(Home.Value, 0f, 0f, false, 0f); return; }
        retarget -= dt;
        if (retarget <= 0f) { AcquireTarget(gm); retarget = 1.5f; }
        if (target != null && target.Body == null) target = null;

        if (target == null)
        {
            mode = Mode.Attack;
            modeT = jinkT = 0f;
            Idle(gm);
            return;
        }
        Engage(dt);
    }

    void AcquireTarget(GameManager gm)
    {
        target = null;
        float best = float.MaxValue;
        foreach (var s in gm.Ships)
        {
            if (s == null || s == ship) continue;
            bool isHostile = ship.faction == Faction.Enemy
                ? s.faction != Faction.Enemy
                : s.faction == Faction.Enemy;
            if (!isHostile || s.Invulnerable) continue; // the story cast is not a fire magnet
            float d = (s.transform.position - transform.position).sqrMagnitude;
            if (HoldFormation && d > HoldEngageRange * HoldEngageRange) continue;
            if (d < best) { best = d; target = s; }
        }
    }

    // Nothing to shoot: wingmen hold a formation slot, everyone else patrols.
    void Idle(GameManager gm)
    {
        Vector3 aimPoint;
        if (ship.faction == Faction.Ally && gm.PlayerShip != null)
        {
            var p = gm.PlayerShip.transform;
            float bulk = gm.PlayerShip.Bulk, side = Mathf.Sin(Time.time * 0.3f + wanderSeed);
            aimPoint = p.position - p.forward * 10f + p.right * side * (12f + bulk * 1.2f) + p.up * bulk * 0.9f;
        }
        else
        {
            aimPoint = transform.position + Quaternion.Euler(0f,
                Mathf.PerlinNoise(Time.time * 0.05f, wanderSeed) * 360f, 0f) * Vector3.forward * 30f;
        }
        Steer(aimPoint, 14f, 7f, false, 0f);
    }

    void Engage(float dt)
    {
        float skill = Skill;
        Vector3 myPos = transform.position;
        Vector3 targetPos = target.transform.position;
        Vector3 relPos = targetPos - myPos;
        float dist = relPos.magnitude;
        Vector3 myVel = ship.Body.isKinematic ? Vector3.zero : ship.Body.velocity;
        Vector3 tVel = Targeting.Moving(target);
        Vector3 relVel = tVel - myVel;
        Missiles(dt, dist);
        float gap = dist - target.Bulk; // to its plates, for a ship big enough to matter

        // Where a bolt fired now would meet them: bolts inherit the shooter's
        // velocity, so only relative motion matters (same as the player's reticle).
        Vector3 aim = targetPos;
        float t;
        if (Targeting.Lead(relPos, relVel, ship.BoltSpeed, out t) && t < 3f) aim += relVel * t;

        // ...plus an honest amount of scatter, re-rolled about once a second.
        // Skill 1 misses a moving target fairly often; skill 2 rarely does.
        errT -= dt;
        if (errT <= 0f) { errT = 0.9f; aimErr = Random.insideUnitSphere; }
        aim += aimErr * dist * 0.06f * Mathf.Clamp(1.9f - skill, 0.15f, 1.5f);

        if (Capital)
        {
            Steer(aim, 110f, 60f, false, 0f);
            TryShoot(aim, myPos, dist, 170f, 14f);
            return;
        }

        modeT -= dt;
        if (mode == Mode.BreakOff)
        {
            if (opening && gap > MissileMin * 2f) modeT = 0f;
            if (modeT > 0f) { Steer(myPos + breakDir * 80f, 0f, 0f, true, 0f); return; }
            opening = false;
            mode = Mode.Attack;
            modeT = 1.5f; // at least this long on the attack before another break
        }
        // Closing fast needs more room than closing slowly: aimed true, an attack
        // run is a collision course.
        else if (modeT <= 0f && (gap < BreakRange || gap < MissileMin && ship.HasMissiles && missileT <= 0f)
              || gap < 90f && gap < -Vector3.Dot(relVel, relPos) / Mathf.Max(dist, 0.01f) * 0.8f)
        {
            // Too close to turn inside them: slash past to one side and extend.
            Vector3 to = relPos / Mathf.Max(dist, 0.01f);
            Vector3 side = Vector3.Cross(to, transform.up);
            if (side.sqrMagnitude < 0.01f) side = transform.right;
            side = side.normalized * (Random.value < 0.5f ? -1f : 1f);
            breakDir = (to * 0.5f + side + transform.up * Random.Range(-0.5f, 0.5f)).normalized;
            // Inside a world, never break into the dirt.
            var gm = GameManager.Instance;
            if (gm != null && gm.Surface != null &&
                myPos.y - gm.Surface.Center.y - gm.Surface.FloorAt(myPos) < 90f)
            {
                breakDir.y = Mathf.Abs(breakDir.y) + 0.5f;
                breakDir.Normalize();
            }
            mode = Mode.BreakOff;
            // A missile wants room: a loaded launcher runs further out before turning.
            opening = ship.HasMissiles && missileT < 2f;
            modeT = opening ? 4.5f : Random.Range(1.3f, 2.2f);
            Steer(myPos + breakDir * 80f, 0f, 0f, true, 0f);
            return;
        }

        // Mk III hardware: flip onto a target that got behind us, blink to
        // close a long gap. Both carry their own cooldowns in Ship.
        Vector3 local = transform.InverseTransformPoint(targetPos);
        float ahead = local.z / Mathf.Max(local.magnitude, 0.01f);
        if (ship.HasFlip && ahead < -0.6f && dist < 90f) ship.TryFlip();
        else if (ship.HasBlink && ahead > 0.96f && dist > 110f && dist < 400f) ship.TryBlink();

        // Just took a hit: jink off the line for a moment instead of trading.
        if (jinkT <= 0f && Time.time - ship.LastHitTime < 0.2f)
        {
            jinkT = 0.5f + 0.4f * Mathf.Clamp01(skill - 0.5f);
            jinkSign = Random.value < 0.5f ? -1f : 1f;
        }
        Vector3 steerAt = aim;
        float roll = 0f;
        if (jinkT > 0f)
        {
            jinkT -= dt;
            steerAt += (transform.right * jinkSign + transform.up * 0.5f) * Mathf.Min(dist, 40f) * 0.4f;
            roll = jinkSign;
        }

        Steer(steerAt, PreferredRange + target.Bulk, 10f, false, roll);
        ship.Boost = gap > 120f;
        TryShoot(aim, myPos, gap, FireRange, FireCone);
    }

    void TryShoot(Vector3 aim, Vector3 myPos, float dist, float range, float cone)
    {
        if (dist < range && Vector3.Angle(transform.forward, aim - myPos) < cone)
            ship.TryFire();
    }

    // Not through a pilot's capital ship either. One being hunted is flown at on purpose.
    Vector3 RoundBig(Vector3 aim)
    {
        var gm = GameManager.Instance;
        if (gm == null) return aim;
        foreach (var s in gm.Ships)
        {
            if (s == null || s.Bulk == 0f || s == ship || s == target) continue;
            Vector3 mid = s.transform.position, size = s.HullSize;
            float half = size.z * 0.5f, room = Mathf.Max(size.x, size.y) * 0.5f + 10f;
            aim = Warship.Round(transform.position, aim, mid, s.transform, half, room, 12f);
        }
        return aim;
    }

    // Torque toward a world point. hardBurn = full throttle and boost whatever
    // the heading (a break-off must keep its speed through the turn).
    void Steer(Vector3 worldAim, float thrustBeyond, float brakeWithin, bool hardBurn, float roll)
    {
        float skill = Skill;
        worldAim = Warship.Round(transform.position, worldAim);
        if (!Home.HasValue) worldAim = RoundBig(worldAim);
        // Hills and rooftops: low and close to one, aim over it first.
        var world = GameManager.Instance != null ? GameManager.Instance.Surface : null;
        if (world != null)
        {
            Vector3 pos = transform.position;
            Vector3 ahead = pos + (ship.Body.isKinematic ? transform.forward * 20f : ship.Body.velocity * 1.5f);
            float floor = world.Center.y + Mathf.Max(world.FloorAt(pos), world.FloorAt(ahead)) + 18f;
            if (Mathf.Min(pos.y, ahead.y) < floor) worldAim.y = Mathf.Max(worldAim.y, floor + 25f);
        }
        Vector3 local = transform.InverseTransformPoint(worldAim);
        float dist = local.magnitude;
        Vector3 dir = local / Mathf.Max(dist, 0.01f);

        // Damp roll so NPCs stay level-ish, unless a jink is rolling them.
        ship.TorqueInput = new Vector3(
            Mathf.Clamp(-dir.y * 2.5f * skill, -1f, 1f),
            Mathf.Clamp( dir.x * 2.5f * skill, -1f, 1f),
            Mathf.Abs(roll) > 0.01f ? roll
                : Mathf.Clamp(-ship.Body.angularVelocity.z * 0.4f, -1f, 1f));

        bool facing = dir.z > 0.6f;
        ship.ThrustInput = hardBurn ? 1f
            : facing && dist > thrustBeyond ? Mathf.Clamp01(0.4f + 0.6f * skill) : 0f;
        // Down on the ground: throttle up so the repulsors lift it clear
        // (Ship.LiftAt), or it lies there unable to turn.
        if (world != null && ship.GroundGap() < 5f)
            ship.ThrustInput = Mathf.Max(ship.ThrustInput, 0.4f);
        ship.Brake = !hardBurn && dist < brakeWithin;
        ship.Boost = hardBurn;
    }
}
