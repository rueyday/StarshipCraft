using System.Collections.Generic;
using UnityEngine;

// The ship's tools, each a block the pilot chooses to fit, each on its own key
// so they can be used together:
//   Laser  — a held beam that cuts buildings, pops missiles, lights webs
//   Web    — see Net.cs
//   Tether — grabs a raider or a rock to carry and throw; on anything too big
//              to carry it is a rope to swing from, or to pull a building down with
//   Pulse  — shoves everything away and turns bolts and missiles round
// On the player's ship only. The best mark aboard is the one that works.
public class Gear : MonoBehaviour
{
    public enum Kind { Laser, Web, Tether, Pulse }
    public const int Kinds = 4;
    public static readonly string[] Labels = { "LASER", "WEB", "TETHER", "PULSE" };

    public static BlockType BlockOf(int kind) => BlockType.Laser + kind;
    public static bool Is(BlockType t) => t >= BlockType.Laser && t <= BlockType.Pulse;
    public static Color Tint(Kind k) => k == Kind.Laser ? new Color(1f, 0.32f, 0.2f) : k == Kind.Web ? new Color(0.62f, 1f, 0.55f)
                                      : k == Kind.Tether ? new Color(1f, 0.74f, 0.28f) : new Color(0.72f, 0.5f, 1f);

    // By mark.
    static float By(int mk, float a, float b, float c) => mk >= 3 ? c : mk == 2 ? b : a;
    public static float ReachOf(Kind k, int mk) => k == Kind.Laser ? By(mk, 170f, 230f, 300f) : k == Kind.Tether ? By(mk, 130f, 180f, 240f)
                                                 : k == Kind.Pulse ? By(mk, 60f, 85f, 110f) : Net.SpanOf(mk);
    public static float BurnOf(int mk) => By(mk, 3f, 4.5f, 6f);      // seconds of beam in a full charge
    public static float ReadyIn(Kind k, int mk) => k == Kind.Laser ? 5f : k == Kind.Web ? By(mk, 6f, 5f, 4f)
                                                 : k == Kind.Tether ? 1.2f : By(mk, 9f, 7.5f, 6f);
    public static float CarryOf(int mk) => By(mk, 8f, 12f, 16f);     // seconds a catch can be held
    public static float ThrowOf(int mk) => By(mk, 55f, 70f, 90f);
    public static Grade GradeOf(int mk) => (Grade)Mathf.Clamp(mk, 1, 3); // what it can bring down

    readonly int[] mark = new int[Kinds];
    readonly Vector3[] mount = new Vector3[Kinds];
    readonly float[] charge = { 1f, 1f, 1f, 1f };
    Ship ship;

    public bool Has(int kind) => mark[kind] > 0;
    public bool Any => mark[0] + mark[1] + mark[2] + mark[3] > 0;
    public float Ready01(int kind) => kind == (int)Kind.Tether && Roped ? 1f : charge[kind];
    public bool Busy(int kind) => kind == 0 ? beaming : kind == 2 && Roped;

    // Ship.RebuildPhysics: what is still aboard.
    public void Refit(Ship s, ShipBlueprint bp)
    {
        ship = s;
        for (int i = 0; i < Kinds; i++) mark[i] = 0;
        foreach (var kv in bp.Blocks)
        {
            if (!Is(kv.Value.type)) continue;
            int k = kv.Value.type - BlockType.Laser;
            if (kv.Value.mk <= mark[k]) continue;
            mark[k] = kv.Value.mk;
            mount[k] = bp.At(kv.Key);
        }
        if (Roped && !Has((int)Kind.Tether)) Release(false);
    }

    Vector3 Muzzle(Kind k) => transform.TransformPoint(mount[(int)k] + Vector3.forward * 0.95f);
    Vector3 Way(Vector3 from, float speed) => Targeting.Aim(ship, from, speed, ship.Locked);

    // The pilot's key, every frame. True when it did something.
    public bool Use(int kind, bool down, bool held)
    {
        if (!Has(kind) || ship.Body == null || ship.Body.isKinematic && !ship.Anchored) return false;
        if (kind == (int)Kind.Laser)
        {
            if (!held || ship.TurboActive || charge[0] <= 0f || spent) return false;
            return trigger = true;
        }
        if (!down) return false;
        if (kind == (int)Kind.Tether && Roped) { Release(true); return true; }
        if (charge[kind] < 1f || ship.TurboActive || kind == (int)Kind.Tether && ship.Body.isKinematic) { SFX.Ui(SFX.Id.Deny, 0.6f); return false; }
        charge[kind] = 0f;
        if (kind == (int)Kind.Web) CastWeb();
        else if (kind == (int)Kind.Tether) CastRope();
        else Pulse();
        Campaign.Did("GEAR");
        return true;
    }

    void LateUpdate()
    {
        float dt = Time.deltaTime;
        if (ship == null || dt <= 0f) return;
        for (int i = 1; i < Kinds; i++)
            if (Has(i) && charge[i] < 1f && !(i == 2 && Roped)) charge[i] = Mathf.Min(1f, charge[i] + dt / ReadyIn((Kind)i, mark[i]));
        TickBeam(dt);
        DrawRope();
        if (letGo > 0f && (letGo -= dt) <= 0f) Bump(true);
    }

    void OnDestroy()
    {
        Release(false);
        if (beam != null) Destroy(beam.gameObject);
        if (rope != null) Destroy(rope.gameObject);
    }

    // One hit from the player on somebody else's ship.
    public static void Hurt(Ship s, Vector3 at, int damage)
    {
        if (s == null || s.Body == null || s.faction != Faction.Enemy) return;
        s.PlayerHitTime = Time.time;
        s.HitBy = -1;
        s.TakeHit(at, Bullet.Hits(s.faction, damage));
    }

    // ── Laser ────────────────────────────────────────────────────────────────

    const float Bite = 0.2f;
    LineRenderer beam, core;
    AudioSource whine;
    bool trigger, beaming, spent;
    float biteT;
    int bites, dwell;
    Asteroid rock;

    void TickBeam(float dt)
    {
        beaming = trigger;
        trigger = false;
        if (!beaming)
        {
            charge[0] = Mathf.Min(1f, charge[0] + dt / ReadyIn(Kind.Laser, 1));
            if (charge[0] > 0.35f) spent = false; // run dry, it needs a moment before it lights again
            if (beam != null && beam.enabled) { beam.enabled = core.enabled = false; }
            if (whine != null) whine.volume = Mathf.MoveTowards(whine.volume, 0f, dt * 5f);
            return;
        }
        int mk = mark[0];
        charge[0] -= dt / BurnOf(mk);
        if (charge[0] <= 0f) { charge[0] = 0f; spent = true; SFX.Ui(SFX.Id.ShieldDown, 0.4f, 1.6f); }

        Vector3 from = Muzzle(Kind.Laser), way = Way(from, 3000f), to = from + way * ReachOf(Kind.Laser, mk);
        RaycastHit hit;
        bool struck = Physics.Raycast(from, way, out hit, ReachOf(Kind.Laser, mk), 1, QueryTriggerInteraction.Ignore);
        if (struck) to = hit.point;

        if (beam == null)
        {
            beam = Line(Tint(Kind.Laser), 1.8f);
            core = Line(new Color(1f, 0.85f, 0.75f), 0.55f);
            core.transform.SetParent(beam.transform, false);
            whine = SFX.Loop(transform, SFX.Id.Beam);
        }
        beam.enabled = core.enabled = true;
        beam.widthMultiplier = 1.7f + 0.35f * Mathf.Sin(Time.time * 70f);
        Lay(beam, from, to);
        Lay(core, from, to);
        if (whine != null) whine.volume = 0.5f * GameSettings.volume;

        biteT -= dt;
        if (biteT > 0f) return;
        biteT = Bite;
        bites++;
        Campaign.Did("GEAR");
        Crew.Geared(0, from, to, mk);
        for (int i = Missile.Live.Count - 1; i >= 0; i--)
        {
            var m = Missile.Live[i];
            if (m != null && m.Side == Faction.Enemy && Off(m.transform.position, from, to) < 2.5f) m.Pop();
        }
        if (struck) Cut(hit, way, mk);
        else rock = null;
    }

    static float Off(Vector3 p, Vector3 a, Vector3 b)
    {
        Vector3 along = b - a;
        return (p - a - along * Mathf.Clamp01(Vector3.Dot(p - a, along) / Mathf.Max(0.01f, along.sqrMagnitude))).magnitude;
    }

    void Cut(RaycastHit hit, Vector3 way, int mk)
    {
        var gm = GameManager.Instance;
        Vector3 at = hit.point;
        FX.Impact(at, Tint(Kind.Laser));
        FX.Flash(at, Tint(Kind.Laser), 5f, 0.25f);
        var body = hit.collider.attachedRigidbody;
        var r = hit.collider.GetComponentInParent<Asteroid>();
        dwell = r != null && r == rock ? dwell + 1 : 0;
        rock = r;
        if (r != null) { if (dwell >= 4 - mk) r.Hit(true); return; }

        var s = body != null ? body.GetComponent<Ship>() : null;
        if (s != null)
        {
            if (s.faction != Faction.Enemy) return;
            Hurt(s, at, mk - 1);
            if (gm != null) gm.OnPlayerHitConfirm();
            Net.Light(s);
            return;
        }
        if (Colossus.Struck(hit.collider, at, Faction.Player, mk, false)) return;
        if (Warship.Struck(hit.collider, at, Faction.Player, mk, false)) return;
        if (gm == null || gm.Surface == null || bites % 2 != 0) return; // buildings: slower, deeper bites
        var wall = hit.collider.GetComponent<Breakage.Wall>();
        if (wall == null) gm.Surface.Blast(at, way, Grade.Light);
        else if (wall.owner.Hit(wall.part, at, way, Campaign.Breaching ? Grade.Giant : GradeOf(mk), 1 + mk)) gm.CameraShake(0.5f);
    }

    // ── Web ──────────────────────────────────────────────────────────────────

    void CastWeb()
    {
        Vector3 at = Muzzle(Kind.Web), way = Way(at, 130f);
        Net.Throw(at, way, ship.Body.velocity, mark[1], ship);
        Crew.Geared(1, at, at + way * 100f, mark[1]);
        SFX.Play(SFX.Id.Web, at, 0.9f, 1.25f);
    }

    // ── Tether ───────────────────────────────────────────────────────────────

    LineRenderer rope;
    Transform end;          // what it is fixed to, and where on it
    Vector3 onEnd;
    Collider endCol;
    Rigidbody catchBody;    // set when it is something we can carry
    Ship catchShip;
    float length, carried, strain, letGo, bulk;
    bool wide;              // the rope existed when last drawn

    public bool Roped => end != null;
    public bool Swinging => end != null && catchBody == null;

    void CastRope()
    {
        int mk = mark[2];
        Vector3 from = Muzzle(Kind.Tether), way = Way(from, 1000f);
        RaycastHit hit;
        float reach = ReachOf(Kind.Tether, mk);
        bool got = Physics.Raycast(from, way, out hit, reach, 1, QueryTriggerInteraction.Ignore)
                || Physics.SphereCast(from, 2.5f, way, out hit, reach, 1, QueryTriggerInteraction.Ignore);
        if (got && hit.rigidbody == ship.Body) got = false;
        Crew.Geared(2, from, got ? hit.point : from + way * reach, mk);
        SFX.Play(SFX.Id.Hook, from, 0.9f, got ? 1f : 1.3f);
        if (!got) { Flick(from, from + way * reach, Kind.Tether); return; }

        var body = hit.collider.attachedRigidbody;
        var s = body != null ? body.GetComponent<Ship>() : null;
        if (s != null && s.faction != Faction.Enemy || s != null && s.Invulnerable) { Flick(from, hit.point, Kind.Tether); return; }
        if (s != null && s.Remote) // a friend's raider: they fly it, so ask for one good yank
        {
            Flick(from, hit.point, Kind.Tether);
            s.Shove((transform.position - s.transform.position).normalized * 45f);
            return;
        }
        end = hit.collider.transform;
        endCol = hit.collider;
        onEnd = end.InverseTransformPoint(hit.point);
        length = hit.distance;
        strain = carried = 0f;
        if (letGo > 0f) { letGo = 0f; Bump(true); }
        bool light = body != null && !body.isKinematic && (s != null ? !s.Heavyweight : body.GetComponent<Asteroid>() != null);
        catchBody = light ? body : null;
        catchShip = light ? s : null;
        if (!light) return;
        var rend = body.GetComponent<Renderer>();
        bulk = s != null ? s.HullSize.magnitude * 0.5f : rend != null ? rend.bounds.extents.magnitude * 0.7f : 3f;
        released = hit.collider;
        Bump(false);
        SFX.Ui(SFX.Id.Lock, 0.6f);
    }

    Collider released; // our hull passes through a catch until it is well clear
    void Bump(bool on)
    {
        if (released != null && released.enabled) ship.Pass(released, !on);
        if (on) released = null;
    }

    void Release(bool thrown)
    {
        if (end == null) return;
        if (catchBody != null)
        {
            if (thrown)
            {
                Vector3 way = Way(catchBody.position, ThrowOf(mark[2]));
                catchBody.velocity = ship.Body.velocity + way * ThrowOf(mark[2]);
                catchBody.angularVelocity = Random.insideUnitSphere * 4f;
                Hurled.Make(catchBody, mark[2]);
                SFX.Play(SFX.Id.Hook, transform.position, 1f, 0.7f);
                var gm = GameManager.Instance;
                if (gm != null) gm.CameraShake(0.25f);
            }
            letGo = 0.7f;
        }
        else if (thrown && ship != null && ship.Body != null) ship.Body.velocity *= 1.15f; // let go at the bottom of the swing
        end = null;
        endCol = null;
        catchBody = null;
        catchShip = null;
        charge[2] = 0f;
    }

    void FixedUpdate()
    {
        if (ship == null || ship.Body == null || !wide && end == null) return;
        if (end == null || endCol == null || !endCol.enabled || ship.Body.isKinematic) { if (!ReferenceEquals(end, null)) Drop(); return; }
        float dt = Time.fixedDeltaTime;
        int mk = mark[2];
        var me = ship.Body;
        if (catchBody != null)
        {
            // Carried off the nose, where it also stops bolts.
            carried += dt;
            Vector3 spot = transform.position + transform.forward * (bulk + ship.HullSize.z * 0.5f + 3f), to = spot - catchBody.position;
            if (carried > CarryOf(mk) || to.magnitude > ReachOf(Kind.Tether, mk) * 1.4f) { Release(false); return; }
            catchBody.velocity = Vector3.MoveTowards(catchBody.velocity, me.velocity + Vector3.ClampMagnitude(to * 5f, 80f), 190f * dt);
            catchBody.angularVelocity *= 0.95f;
            if (catchShip != null) { catchShip.Hold(0.25f); catchShip.PlayerHitTime = Time.time; }
            return;
        }
        Vector3 at = end.TransformPoint(onEnd), line = at - me.position;
        float far = line.magnitude;
        if (far > ReachOf(Kind.Tether, mk) * 1.6f || far < 1f) { Release(false); return; }
        Vector3 dir = line / far;
        bool hauling = (ship.Boost || ship.TurboActive) && Vector3.Dot(transform.forward, dir) < 0.2f;
        if (!hauling) length = Mathf.Max(14f, Mathf.Min(length, far) - (ship.Boost ? 24f : 5f) * dt);
        if (far <= length) { strain = Mathf.Max(0f, strain - dt); return; }
        float away = -Vector3.Dot(me.velocity, dir);
        if (away > 0f) me.velocity += dir * away;
        me.AddForce(dir * Mathf.Min((far - length) * 8f, 60f), ForceMode.Acceleration);
        if (!hauling) return;
        strain += dt;
        if (strain < By(mk, 1.3f, 1f, 0.7f)) return;
        // Something gives. The wall comes toward us; a warship loses the part.
        strain = 0f;
        var gm = GameManager.Instance;
        var wall = endCol.GetComponent<Breakage.Wall>();
        bool gave = wall != null && wall.owner.Hit(wall.part, at, -dir, Campaign.Breaching ? Grade.Giant : GradeOf(mk), 99);
        if (!gave) gave = Colossus.Struck(endCol, at, Faction.Player, 14f * mk, false);
        if (!gave) gave = Warship.Struck(endCol, at, Faction.Player, 14f * mk, false);
        if (gave && gm != null) gm.CameraShake(0.7f);
        if (gave || wall != null) Release(false);
    }

    void Drop() { if (released != null) letGo = 0.7f; end = null; endCol = null; catchBody = null; catchShip = null; charge[2] = 0f; }

    void DrawRope()
    {
        wide = end != null;
        if (!wide) { if (rope != null) rope.enabled = false; return; }
        if (rope == null) rope = Line(Tint(Kind.Tether), 0.4f);
        rope.enabled = true;
        rope.widthMultiplier = 0.35f + 0.5f * strain;
        Lay(rope, Muzzle(Kind.Tether), catchBody != null ? catchBody.transform.position : end.TransformPoint(onEnd));
    }

    // ── Pulse ────────────────────────────────────────────────────────────────

    void Pulse()
    {
        var gm = GameManager.Instance;
        int mk = mark[3];
        float reach = ReachOf(Kind.Pulse, mk);
        Vector3 me = transform.position;
        Ring.Burst(me, reach);
        Crew.Geared(3, me, me, mk);
        SFX.Play(SFX.Id.Pulse, me, 1f);
        if (gm == null) return;
        gm.CameraShake(0.6f);
        if (Roped) Release(true);

        Ship near = null;
        float least = float.MaxValue;
        foreach (var s in gm.Ships)
        {
            if (s == null || s.Body == null || s.faction != Faction.Enemy) continue;
            Vector3 to = s.transform.position - me;
            float d = to.magnitude;
            if (d < least) { least = d; near = s; }
            if (d > reach || d < 0.1f || s.Invulnerable) continue;
            s.PlayerHitTime = Time.time;
            s.Shove(to / d * (62f - 30f * d / reach) * (s.Heavyweight ? 0.3f : 1f));
        }
        foreach (var a in gm.Rocks)
        {
            var body = a != null ? a.GetComponent<Rigidbody>() : null;
            if (body == null || body.isKinematic) continue;
            Vector3 to = body.position - me;
            if (to.magnitude > reach) continue;
            body.velocity += to.normalized * 45f;
            Hurled.Make(body, mk);
        }
        for (int i = Bullet.Live.Count - 1; i >= 0; i--)
        {
            var b = Bullet.Live[i];
            if (b != null && b.faction == Faction.Enemy && (b.transform.position - me).sqrMagnitude < reach * reach) b.Turn();
        }
        foreach (var m in Missile.Live)
            if (m != null && m.Side == Faction.Enemy && (m.transform.position - me).sqrMagnitude < reach * reach) m.Turn(near);

        // Close over the ground it flattens the bushes and kicks you up.
        RaycastHit floor;
        if (gm.Surface != null && Physics.Raycast(me, Vector3.down, out floor, 40f, 1, QueryTriggerInteraction.Ignore))
        {
            gm.Surface.Blast(floor.point, Vector3.down, Grade.Light);
            FX.Dust(floor.point, 14, 9f, 22f);
            if (!ship.Body.isKinematic) ship.Body.velocity += Vector3.up * 14f;
        }
    }

    // ── Lines of light ───────────────────────────────────────────────────────

    static LineRenderer Line(Color c, float wide)
    {
        var line = new GameObject("Beam").AddComponent<LineRenderer>();
        line.sharedMaterial = FX.ParticleMat();
        line.startColor = line.endColor = c;
        line.widthMultiplier = wide;
        line.positionCount = 2;
        line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return line;
    }

    static void Lay(LineRenderer line, Vector3 a, Vector3 b) { line.SetPosition(0, a); line.SetPosition(1, b); }

    // One that shows and is gone: a miss, or a friend's.
    public static void Flick(Vector3 a, Vector3 b, Kind k)
    {
        var line = Line(Tint(k), k == Kind.Laser ? 0.9f : 0.35f);
        Lay(line, a, b);
        Destroy(line.gameObject, 0.22f);
    }

    // What a friend did with theirs (Crew).
    public static void Show(int kind, Vector3 a, Vector3 b, int mk)
    {
        if (kind == (int)Kind.Pulse) { Ring.Burst(a, ReachOf(Kind.Pulse, mk)); SFX.Play(SFX.Id.Pulse, a, 0.8f); }
        else if (kind == (int)Kind.Web) Net.Throw(a, (b - a).normalized, Vector3.zero, mk, null).Ghost = true;
        else Flick(a, b, (Kind)kind);
    }
}

// Something thrown: it breaks what it hits, and itself.
public class Hurled : MonoBehaviour
{
    int mk;
    float until;

    public static void Make(Rigidbody body, int mk)
    {
        var h = body.GetComponent<Hurled>();
        if (h == null) h = body.gameObject.AddComponent<Hurled>();
        h.mk = mk;
        h.until = Time.time + 5f;
    }

    void Update() { if (Time.time > until) Destroy(this); }

    void OnCollisionEnter(Collision col)
    {
        if (Time.time > until || col.relativeVelocity.magnitude < 14f || col.collider.GetComponent<Bullet>() != null) return;
        var gm = GameManager.Instance;
        var body = col.collider.attachedRigidbody;
        var other = body != null ? body.GetComponent<Ship>() : null;
        if (other != null && other.faction != Faction.Enemy) return;
        until = 0f;
        Vector3 at = col.GetContact(0).point, way = -col.relativeVelocity.normalized;
        FX.Explosion(at, new Color(1f, 0.7f, 0.35f), 1.4f);
        SFX.Play(SFX.Id.Boom, at, 1f, 0.9f);
        for (int i = 0; i < 1 + mk && other != null; i++) Gear.Hurt(other, at + Random.insideUnitSphere * 2f, 1);
        Colossus.Struck(col.collider, at, Faction.Player, 12f * mk, false);
        Warship.Struck(col.collider, at, Faction.Player, 12f * mk, false);
        var wall = col.collider.GetComponent<Breakage.Wall>();
        if (wall != null && wall.owner.Hit(wall.part, at, way, Gear.GradeOf(mk), 6 * mk) && gm != null) gm.CameraShake(0.5f);
        var rock = GetComponent<Asteroid>();
        var me = GetComponent<Ship>();
        if (rock != null) rock.Hit(true);
        else for (int i = 0; i < 1 + mk && me != null; i++) Gear.Hurt(me, at + Random.insideUnitSphere * 2f, 1);
    }
}

// The pulse itself: a shell of light going out.
public class Ring : MonoBehaviour
{
    const float Lasts = 0.55f;
    Material mat;
    float age, reach;

    public static void Burst(Vector3 at, float reach)
    {
        FX.Flash(at, Gear.Tint(Gear.Kind.Pulse), 9f, 0.35f);
        var go = new GameObject("Pulse");
        go.transform.position = at;
        go.AddComponent<MeshFilter>().sharedMesh = MeshFactory.CreateSphereMesh();
        var r = go.AddComponent<Ring>();
        r.reach = reach;
        r.mat = FX.Ghost(Gear.Tint(Gear.Kind.Pulse));
        go.AddComponent<MeshRenderer>().sharedMaterial = r.mat;
        r.Update();
    }

    void Update()
    {
        age += Time.deltaTime;
        float k = Mathf.Clamp01(age / Lasts), out01 = 1f - (1f - k) * (1f - k);
        transform.localScale = Vector3.one * Mathf.Max(1f, reach * 2f * out01);
        Color c = Gear.Tint(Gear.Kind.Pulse);
        c.a = 0.4f * (1f - k);
        mat.color = c;
        if (age >= Lasts) Destroy(gameObject);
    }

    void OnDestroy() { Destroy(mat); }
}
