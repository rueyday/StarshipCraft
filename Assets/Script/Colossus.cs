using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// One enormous thing roaming a world: Titanhold's siege walker (Walker), the
// wyrm under Vessa's snow (Leviathan). Seen from far off, left alone if you
// like, or brought down: its glowing weak points come in stages, each opening
// the next. Free flight, alone, only; the silenced world has none.
//
// This class owns what they share: the route, where it is on the looping map,
// weak points, the marked blasts it throws, the HUD and the pay. Everything is
// kept in canonical metres from the surface's centre and hung on one root that
// sits at its copy nearest the player, so the wrap never shows.
public abstract class Colossus : MonoBehaviour
{
    public class Part : MonoBehaviour
    {
        public Colossus owner;
        public int stage;
        public float hp, max, size;
        public Renderer lit;
        public Vector3 center, spot, pace;  // spot: canonical, last frame; pace: m/s
        public bool Dead => hp <= 0f;
        public Vector3 Middle => transform.TransformPoint(center);
    }

    public static Colossus Live { get; private set; }

    public SurfaceWorld World { get; protected set; }
    public ColossusRoute Route { get; protected set; }
    public readonly List<Part> Parts = new List<Part>();
    public int Stage { get; protected set; }
    public bool Down { get; protected set; }
    public bool Fighting { get; private set; }
    protected Vector3 at;               // canonical: x, z metres from the centre, y above Center.y
    protected float downT;

    public abstract string Called { get; }
    protected abstract string Kind { get; }
    protected abstract string[] Goals { get; }     // one a stage
    protected abstract float Room { get; }
    protected abstract float Climb { get; }
    protected abstract float Notice { get; }       // comes after you inside this
    protected abstract IEnumerator Assemble();     // one mesh a step
    protected abstract void Move(float dt, GameManager gm);
    protected abstract void OnStage(GameManager gm);
    protected abstract void OnPart(Part p, GameManager gm);
    protected abstract void Fall(GameManager gm);
    public abstract Vector3 Heart { get; }         // what a waypoint points at

    // ── Coming and going ─────────────────────────────────────────────────────

    const float Away = 900f;            // s before a beaten one is back
    static readonly Dictionary<string, float> beaten = new Dictionary<string, float>();
    static bool manned;
    static SurfaceWorld barren;         // asked, and has no room for one
    IEnumerator work;
    float saidAt = -99f, calm;

    public static bool Haunts(WeatherKind k) => k == WeatherKind.Dust || k == WeatherKind.Snow;

    public static Colossus Create(SurfaceWorld world)
    {
        var go = new GameObject("Colossus");
        go.transform.SetParent(world.transform, false);
        var c = world.Kind == WeatherKind.Dust ? (Colossus)go.AddComponent<Walker>() : go.AddComponent<Leviathan>();
        c.World = world;
        var rb = go.AddComponent<Rigidbody>();
        rb.isKinematic = true;
        rb.useGravity = false;
        c.work = c.Begin();
        go.transform.position = world.Center + Vector3.down * 3000f;
        return c;
    }

    IEnumerator Begin()
    {
        Route = new ColossusRoute(World, Room, Climb);
        var cap = World.Capital;
        var plan = Route.Plan(cap != null ? cap.Home : Vector2.zero, World.Kind.GetHashCode() * 31 + 7);
        while (plan.MoveNext()) yield return null;
        if (!Route.Ready) yield break;
        var build = Assemble();
        while (build.MoveNext()) yield return null;
    }

    // One slice of the building. False once it stands (or there's no room).
    public bool Step()
    {
        if (work != null && !work.MoveNext()) work = null;
        return work != null;
    }

    public static void Clear()
    {
        if (Live != null) { if (Application.isPlaying) Destroy(Live.gameObject); else DestroyImmediate(Live.gameObject); }
        Live = null;
        barren = null;
        Release();
    }

    static void Release()
    {
        // A mission or a race that has begun meanwhile set numbers of its own.
        if (manned && GameManager.Instance != null && !GameManager.Instance.Scripted && !Race.On) GameManager.Instance.ClearPopulationOverride();
        manned = false;
    }

    // Once a frame while flying or walking (GameManager.Update).
    public static void Tick(GameManager gm)
    {
        bool on = gm.Surface != null && Haunts(gm.Surface.Kind) && !gm.Scripted && !Crew.On;
        if (Live != null && (!on || Live.World != gm.Surface)) Clear();
        if (!on) { if (manned) Release(); return; }
        if (Live == null)
        {
            if (manned) Release(); // gated here from another one's world, mid-fight
            float when;
            if (gm.InTransit || gm.Surface == barren || beaten.TryGetValue(gm.Surface.name, out when) && Time.time - when < Away) return;
            Live = Create(gm.Surface);
        }
        if (Live.work != null)
        {
            if (Live.Step()) return;
            if (!Live.Route.Ready) { Clear(); barren = gm.Surface; return; }
        }
        Live.Run(gm, Time.deltaTime);
        if (Live.Down && Live.downT > Away && gm.Focus != null && (Live.Heart - gm.Focus.position).magnitude > 2500f) Clear(); // another walks
    }

    void Run(GameManager gm, float dt)
    {
        if (gm.Focus == null || dt <= 0f) return;
        Vector3 me = gm.Focus.position;
        if (Down) downT += dt;
        Move(dt, gm);
        Settle(me);
        foreach (var p in Parts)
        {
            Vector3 now = Canon(p.Middle), v = (now - p.spot) / dt;
            if (v.sqrMagnitude < 200f * 200f) p.pace = Vector3.Lerp(p.pace, v, 0.3f);
            p.spot = now;
        }
        Lights();
        TickBlasts(gm, dt);

        // Whoever is racing or on a job has enough to do.
        bool busy = Race.On || World.Jobs != null && World.Jobs.Active != null;
        if (busy && Fighting) { Fighting = false; Release(); }
        float far = (Heart - me).magnitude;
        if (!busy && !Down && !Fighting && far < Notice && gm.PlayerShip != null && !gm.PlayerShip.Invulnerable)
        {
            Fighting = true;
            calm = 0f;
            // Its own fight: the raiders keep their distance from it too.
            if (!manned) { manned = true; gm.SetPopulationOverride(0, GameSettings.allyCount, 0, false); }
            gm.AnnounceMsg(Called + " HAS SEEN YOU");
            SFX.Ui(SFX.Id.BigBoom, 0.8f, 0.4f);
            Words(gm);
        }
        else if (Fighting)
        {
            calm = far > Notice * 1.7f ? calm + dt : 0f;
            if (calm > 6f || Down && downT > 12f) { Fighting = false; Release(); }
        }
    }

    // The root goes to its copy nearest whoever the player is.
    public void Settle(Vector3 me)
    {
        Vector3 home = World.Center + new Vector3(at.x, 0f, at.z);
        transform.position = World.Nearest(home, me);
    }

    void OnDestroy()
    {
        if (Live == this) Live = null;
        foreach (var m in made) if (m != null) { if (Application.isPlaying) Destroy(m); else DestroyImmediate(m); }
    }

    // ── For the two of them to build and move with ───────────────────────────

    readonly List<Object> made = new List<Object>(); // ours to destroy

    protected Transform Bone(string name, Transform parent, Forge f, Material mat = null)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        if (f == null) return go.transform;
        var m = f.Mesh(name);
        made.Add(m);
        return Wear(go.transform, m, mat);
    }

    protected Transform Wear(Transform t, Mesh m, Material mat = null)
    {
        t.gameObject.AddComponent<MeshFilter>().sharedMesh = m;
        t.gameObject.AddComponent<MeshRenderer>().sharedMaterial = mat != null ? mat : Plate;
        return t;
    }

    static Material plate;
    static Material Plate => plate != null ? plate : plate = new Material(Shader.Find("StarshipCraft/Giant")) { mainTexture = WorldArt.PlateTex() };

    protected Mesh Keep(Mesh m) { made.Add(m); return m; }

    protected static void Solid(Transform t, Vector3 center, Vector3 size)
    {
        var b = t.gameObject.AddComponent<BoxCollider>();
        b.center = center;
        b.size = size;
    }

    // A weak point: a glowing thing in a cage, with its own box.
    protected Part Weak(string name, Transform parent, Vector3 local, Quaternion turn, int stage, float hp, float size, Forge glow)
    {
        var t = Bone(name, parent, glow);
        t.localPosition = local;
        t.localRotation = turn;
        var p = t.gameObject.AddComponent<Part>();
        p.owner = this;
        p.stage = stage;
        p.hp = p.max = hp * Toughness;
        p.size = size;
        p.lit = t.GetComponent<Renderer>();
        Solid(t, Vector3.zero, Vector3.one * size);
        Parts.Add(p);
        return p;
    }

    // A light that burns through the haze: never smaller than a spark on the
    // glass, so from kilometres off you see its lamps before you see it.
    class Lamp { public Transform on, quad; public Vector3 local; public float size, blink; }
    readonly List<Lamp> lamps = new List<Lamp>();

    protected void Shine(Transform on, Vector3 local, Color c, float size, float blink = 0f)
    {
        var m = GlowMat(c);
        m.mainTexture = FX.Sprite(FX.SprHaze);
        made.Add(m);
        var quad = GameObject.CreatePrimitive(PrimitiveType.Quad).transform;
        DestroyImmediate(quad.GetComponent<Collider>());
        quad.SetParent(transform, false);
        var r = quad.GetComponent<Renderer>();
        r.sharedMaterial = m;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        lamps.Add(new Lamp { on = on, quad = quad, local = local, size = size, blink = blink });
    }

    void Lights()
    {
        var cam = Camera.main;
        if (cam == null) return;
        Vector3 eye = cam.transform.position;
        foreach (var l in lamps)
        {
            Vector3 p = l.on.TransformPoint(l.local), to = p - eye;
            float far = to.magnitude;
            bool on = !Down && (l.blink == 0f || Mathf.Repeat(Time.time, l.blink) < l.blink * 0.4f);
            if (l.quad.gameObject.activeSelf != on) l.quad.gameObject.SetActive(on);
            if (!on) continue;
            l.quad.position = p + SurfaceWorld.Dip(to);
            l.quad.rotation = cam.transform.rotation;
            l.quad.localScale = Vector3.one * Mathf.Max(l.size, far * 0.03f);
        }
    }

    protected Vector3 Canon(Vector3 world) => world - transform.position + new Vector3(at.x, 0f, at.z);
    protected Vector3 InWorld(Vector3 canon) => transform.position + canon - new Vector3(at.x, 0f, at.z);
    protected Vector3 Local(Vector3 canon) => canon - new Vector3(at.x, 0f, at.z);
    protected float Ground(float x, float z) => World.HeightAt(World.Center + new Vector3(x, 0f, z));
    protected static float Ease(float t) { t = Mathf.Clamp01(t); return t * t * (3f - 2f * t); }

    protected static void Shake(GameManager gm, Vector3 from, float most, float reach)
    {
        if (gm.Focus == null) return;
        float k = 1f - (gm.Focus.position - from).magnitude / reach;
        if (k > 0f) gm.CameraShake(most * k);
    }

    // ── Weak points ──────────────────────────────────────────────────────────

    public int Left(int stage) { int n = 0; foreach (var p in Parts) if (p.stage == stage && !p.Dead) n++; return n; }
    // A starter's guns do a third of what a finished ship's do, or less.
    static float Toughness => Mathf.Lerp(0.25f, 0.9f, (Progression.Level - 1) / 11f);
    // How many of a stage must go: not always all of them.
    protected virtual int Need(int stage) { int n = 0; foreach (var p in Parts) if (p.stage == stage) n++; return n; }
    public virtual bool Open(Part p) => !Down && !p.Dead && p.stage == Stage;

    // Bookkeeping alone, so it can be checked without a scene. True: it died.
    public bool Wound(Part p, float worth)
    {
        if (!Open(p)) return false;
        p.hp -= worth;
        return p.hp <= 0f;
    }

    // Is this stage's work done?
    public bool StageDone { get { int all = 0, left = 0; foreach (var p in Parts) if (p.stage == Stage) { all++; if (!p.Dead) left++; } return all > 0 && all - left >= Need(Stage); } }

    // Is it up out of the ground, where it can be hit?
    bool Out(Part p) => p.Middle.y > World.Center.y + World.HeightAt(p.Middle);

    // Auto-aim with no ship locked: the open weak point nearest the nose, led.
    public static Vector3 Aim(Ship me, Vector3 muzzle, float speed, Vector3 nose)
    {
        if (Live == null || Live.work != null || Live.Down || me.faction != Faction.Player || me.Remote || !GameSettings.AutoAim) return nose;
        Vector3 best = nose;
        float least = Targeting.Swing;
        foreach (var p in Live.Parts)
        {
            Vector3 to = p.Middle - muzzle, drift = p.pace - Targeting.Moving(me);
            float t;
            if (to.sqrMagnitude > Targeting.LockRange * Targeting.LockRange || !Live.Open(p) || !Live.Out(p) || !Targeting.Lead(to, drift, speed, out t) || t > 3f) continue;
            Vector3 dir = (to + drift * t).normalized;
            float off = Vector3.Angle(nose, dir);
            if (off < least) { least = off; best = dir; }
        }
        return best;
    }

    public static float Worth(int damage, Grade force) => damage + (force < Grade.Solid ? 0f : (int)force * 1.5f);

    // Bullet and Missile ask this about anything they hit on a surface. False
    // when it isn't part of a colossus.
    public static bool Struck(Collider hit, Vector3 at, Faction from, float worth, bool ghost)
    {
        if (Live == null || hit == null) return false;
        var c = hit.GetComponentInParent<Colossus>();
        if (c == null) return false;
        if (from != Faction.Player || ghost) { FX.Impact(at, new Color(1f, 0.75f, 0.45f)); return true; }
        var gm = GameManager.Instance;
        var p = hit.GetComponent<Part>();
        if (p == null || p.Dead || c.Down) // plate
        {
            FX.Impact(at, new Color(1f, 0.8f, 0.55f));
            SFX.Play(SFX.Id.Clank, at, 0.6f, 0.6f);
            return true;
        }
        if (!c.Open(p))
        {
            FX.Impact(at, new Color(0.7f, 0.75f, 0.8f));
            if (p.stage > c.Stage && Time.time - c.saidAt > 6f) { c.saidAt = Time.time; gm.AnnounceMsg("ARMOURED FOR NOW — GO FOR WHAT IS GLOWING"); }
            return true;
        }
        gm.OnPlayerHitConfirm();
        if (c.Wound(p, worth)) c.Lose(p, gm);
        else
        {
            Blaze.Fireball(at, 2f + 0.35f * worth);
            SFX.Play(SFX.Id.Hit, at, 0.8f, 0.6f);
        }
        return true;
    }

    public void Lose(Part p, GameManager gm)
    {
        p.hp = 0f;
        Vector3 pos = p.Middle;
        for (int i = 0; i < 4; i++) Blaze.Fireball(pos + Random.insideUnitSphere * p.size * 0.4f, p.size * 0.8f);
        Blaze.Sparks(pos, 40, 36f);
        FX.Flash(pos, new Color(1f, 0.75f, 0.45f), 9f, 0.8f);
        SFX.Play(SFX.Id.BigBoom, pos, 1f, 0.6f);
        if (p.lit != null) p.lit.enabled = false;
        gm.CameraShake(0.9f);
        gm.OnLevelUp(Progression.OnJob(8, 15));
        Salvage.Drop(pos + Vector3.up * p.size, Vector3.up * 8f, 2); // something to patch the ship with
        Gather.Take(Loot.Giant(World.Kind), pos);
        OnPart(p, gm);
        if (StageDone)
        {
            foreach (var q in Parts) if (q.stage == Stage && q.lit != null && q.Dead) q.lit.enabled = false;
            Stage++;
            if (Stage >= Goals.Length) Kill(gm);
            else { gm.AnnounceMsg(Goals[Stage].ToUpper()); OnStage(gm); }
        }
        Words(gm);
    }

    void Kill(GameManager gm)
    {
        Down = true;
        downT = 0f;
        blasts.Clear();
        foreach (var m in marks) if (m != null) m.gameObject.SetActive(false);
        beaten[World.name] = Time.time;
        // Worth a mission or so the first time, half that afterwards.
        string flag = "SLAIN:" + World.name;
        bool first = !Campaign.HasFlag(flag);
        if (first) Campaign.SwapFlag(flag, "");
        gm.AnnounceMsg(Called + " IS COMING DOWN — GET CLEAR");
        gm.OnLevelUp(Progression.OnJob(first ? 120 : 60, first ? 320 : 160));
        gm.DropSalvage(InWorld(at) + Vector3.up * 20f, Vector3.up * 14f, 5000);
        for (int i = 0; i < Loot.GiantWhole; i++) Gather.Take(Loot.Giant(World.Kind), InWorld(at) + Vector3.up * 20f);
        Fall(gm);
    }

    // ── What it throws ───────────────────────────────────────────────────────
    // Every blast is marked where it will land well before it does: the ring
    // closes, then it goes off. Fly out of the ring and you are clear.

    protected class Bang { public Vector3 from, to; public float t, delay, radius; public int hits; public bool cold; public Transform mark, shell; }
    readonly List<Bang> blasts = new List<Bang>();
    readonly List<Transform> marks = new List<Transform>();

    static Material ringHot, ringCold, white;
    static Mesh ring, ball;

    protected static Material GlowMat(Color c)
    {
        var m = new Material(Shader.Find("StarshipCraft/Glow")) { color = c };
        return m;
    }

    static Mesh Ring()
    {
        if (ring != null) return ring;
        // Three hoops about one middle, thin enough to see through.
        var v = new List<Vector3>(); var t = new List<int>();
        const int Segs = 48;
        for (int h = 0; h < 3; h++)
        {
            Quaternion q = h == 0 ? Quaternion.identity : Quaternion.Euler(90f, h == 1 ? 0f : 90f, 0f);
            for (int i = 0; i <= Segs; i++)
            {
                float a = i * Mathf.PI * 2f / Segs;
                Vector3 d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                v.Add(q * d); v.Add(q * d * 0.97f);
                if (i == Segs) continue;
                int b = h * (Segs + 1) * 2 + i * 2;
                t.AddRange(new[] { b, b + 2, b + 1, b + 1, b + 2, b + 3 });
            }
        }
        ring = new Mesh { name = "Mark" };
        ring.SetVertices(v);
        ring.SetTriangles(t, 0);
        ring.RecalculateBounds();
        return ring;
    }

    Transform Mark(bool shell, bool cold)
    {
        if (ringHot == null) { ringHot = GlowMat(new Color(1f, 0.24f, 0.1f, 0.85f)); ringCold = GlowMat(new Color(0.35f, 0.8f, 1f, 0.85f)); }
        if (ball == null) ball = MeshFactory.CreateSphereMesh();
        var go = new GameObject(shell ? "Shell" : "Mark");
        go.transform.SetParent(transform, false);
        go.AddComponent<MeshFilter>().sharedMesh = shell ? ball : Ring();
        var r = go.AddComponent<MeshRenderer>();
        r.sharedMaterial = cold ? ringCold : ringHot;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        marks.Add(go.transform);
        return go.transform;
    }

    // The ring alone, for a mover that keeps its own time.
    protected Transform Marking(bool cold) => Mark(false, cold);

    protected void Throw(Vector3 from, Vector3 to, float delay, float radius, int hits, bool cold)
        => blasts.Add(new Bang { from = Canon(from), to = Canon(to), delay = delay, radius = radius, hits = hits, cold = cold, mark = Mark(false, cold), shell = Mark(true, cold) });

    void TickBlasts(GameManager gm, float dt)
    {
        for (int i = blasts.Count - 1; i >= 0; i--)
        {
            var b = blasts[i];
            b.t += dt;
            float k = b.t / b.delay;
            Vector3 to = InWorld(b.to), from = InWorld(b.from);
            b.mark.position = to;
            b.mark.localScale = Vector3.one * b.radius * (1f + 0.6f * (1f - Mathf.Clamp01(k)));
            b.mark.Rotate(0f, 80f * dt, 0f, Space.World);
            Vector3 pos = Vector3.Lerp(from, to, k) + Vector3.up * Mathf.Sin(Mathf.Clamp01(k) * Mathf.PI) * (to - from).magnitude * 0.16f;
            // A dome stops the shell on its way in, as it does any bolt.
            if (b.t > dt && Ship.Sheltered(b.shell.position, pos, b.hits * 2)) { Drop(b.mark); Drop(b.shell); blasts.RemoveAt(i); Blaze.Fireball(pos, b.radius * 0.3f); continue; }
            b.shell.position = pos;
            b.shell.localScale = Vector3.one * 3.2f;
            if (Random.value < dt * 30f) Blaze.Smoke(pos, 1, 2.4f, 0.5f, b.cold ? 2f : 0.12f, 0.4f, 0.1f);
            if (k < 1f) continue;
            Drop(b.mark); Drop(b.shell);
            blasts.RemoveAt(i);
            Blaze.Fireball(to, b.radius * 0.45f);
            if (b.cold) { Blaze.Smoke(to, 8, b.radius * 0.6f, 12f, 2f, 1f); FX.Impact(to, new Color(0.5f, 0.85f, 1f)); }
            SFX.Play(SFX.Id.Boom, to, 1f, 0.8f);
            Hurt(gm, to, b.radius, b.hits);
        }
    }

    void Drop(Transform t) { marks.Remove(t); Destroy(t.gameObject); }

    // Hits whoever the player is, if they are inside it.
    protected static bool Hurt(GameManager gm, Vector3 at, float radius, int hits)
    {
        if (gm.Focus == null) return false;
        Vector3 to = gm.Focus.position - at;
        if (to.magnitude > radius) return false;
        if (gm.Foot != null) { gm.Foot.Stun(gm, -to.normalized); return true; }
        var s = gm.PlayerShip;
        if (s == null || s.Body == null) return false;
        gm.OnPlayerDamaged(-to.normalized);
        gm.CameraShake(1f);
        if (Progression.Level < 4) hits = Mathf.Max(1, hits - 1); // a new pilot gets to learn it
        for (int i = 0; i < hits && s.Body != null; i++) s.TakeHit(s.transform.position + Random.insideUnitSphere * 1.6f, 1);
        if (s.Body != null && !s.Body.isKinematic) s.Body.velocity += (to.normalized + Vector3.up * 0.3f) * 12f;
        return true;
    }

    // Where the player will be in t seconds, if they do nothing about it.
    protected static Vector3 Ahead(GameManager gm, float t)
    {
        if (gm.Foot != null || gm.PlayerShip == null || gm.PlayerShip.Body == null || gm.PlayerShip.Body.isKinematic) return gm.Focus.position;
        return gm.Focus.position + Vector3.ClampMagnitude(gm.PlayerShip.Body.velocity, 90f) * t;
    }

    // A slow bolt that turrets and mouths spit.
    protected static void Spit(GameManager gm, Vector3 from, float speed, float loose, float scale)
    {
        Vector3 to = Ahead(gm, 0f) - from, drift = gm.PlayerShip != null && gm.Foot == null ? Targeting.Moving(gm.PlayerShip) : Vector3.zero;
        float t;
        if (Targeting.Lead(to, drift, speed, out t)) to += drift * Mathf.Min(t, 3f);
        Bullet.Spawn(from, Quaternion.Euler(Random.insideUnitSphere * loose) * to.normalized * speed, Faction.Enemy, null, 1, scale);
        SFX.Play(SFX.Id.Laser, from, 0.8f, 0.5f);
    }

    // ── On the glass ─────────────────────────────────────────────────────────

    static string head = "", goal = "", range = "";
    static readonly Color Tint = new Color(1f, 0.45f, 0.2f);

    // Ten times a second, from RefreshHudText.
    public static void Words(GameManager gm)
    {
        var c = Live;
        if (c == null || c.work != null || gm.Focus == null) return;
        head = c.Kind + "  " + c.Called;
        int stage = Mathf.Min(c.Stage, c.Goals.Length - 1), need = c.Need(stage), all = 0, left = 0;
        foreach (var p in c.Parts) if (p.stage == stage) { all++; if (!p.Dead) left++; }
        goal = c.Down ? "It is finished" : c.Goals[stage] + (need > 1 ? "  " + (all - left) + "/" + need : "");
        range = c.Called + "  " + Units.Distance((c.Heart - gm.Focus.position).magnitude, false);
    }

    public static bool Marker(out Vector3 at)
    {
        bool on = Live != null && Live.work == null && !Live.Down;
        at = on ? Live.Heart : Vector3.zero;
        return on;
    }
    public static string Title => Live != null ? Live.Called : "";

    // All of its health as one bar: the stages still to come count too.
    public float Health01
    {
        get
        {
            float have = 0f, all = 0f;
            for (int s = 0; s < Goals.Length; s++)
            {
                float max = 0f, gone = 0f;
                int count = 0;
                foreach (var p in Parts) if (p.stage == s) { count++; max = p.max; gone += p.max - Mathf.Max(0f, p.hp); }
                float whole = max * Need(s);
                all += whole;
                have += s < Stage ? 0f : Mathf.Max(0f, whole - gone);
            }
            return all > 0f ? have / all : 0f;
        }
    }

    public static void Draw(float sw, float sh, float ui, Camera cam, System.Action<Rect> panel, System.Action<Vector3, string, Color, float> label)
    {
        var c = Live;
        if (c == null || c.work != null) return;
        if (!c.Fighting)
        {
            if (!c.Down) label(c.Heart, range, Tint, -30f);
            return;
        }
        float w = 380f, x = sw / 2f - w / 2f, y = 10f;
        panel(new Rect(x, y, w, 76f));
        HudSkin.Heading.alignment = TextAnchor.UpperCenter;
        GUI.Label(new Rect(x, y + 5f, w, 22f), head, HudSkin.Heading);
        HudSkin.Heading.alignment = TextAnchor.UpperLeft;
        HudSkin.Label.alignment = TextAnchor.UpperCenter;
        GUI.Label(new Rect(x, y + 27f, w, 28f), goal, HudSkin.Label);
        HudSkin.Label.alignment = TextAnchor.UpperLeft;
        HudSkin.DrawBar(new Rect(x + 16f, y + 58f, w - 32f, 9f), c.Health01, HudSkin.Warn);
        foreach (var p in c.Parts)
        {
            if (!c.Open(p)) continue;
            Vector3 at = cam.WorldToScreenPoint(p.Middle);
            if (at.z < 5f || !c.Out(p)) continue;
            float r = Mathf.Clamp(p.size * 0.62f / at.z * cam.pixelHeight / (2f * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad)) / ui, 11f, 120f);
            float px = at.x / ui, py = sh - at.y / ui;
            GameManager.Corners(px, py, r, new Color(1f, 0.72f, 0.3f, 0.95f));
            if (p.hp < p.max) HudSkin.DrawBar(new Rect(px - 22f, py + r + 5f, 44f, 5f), Mathf.Clamp01(p.hp / p.max), HudSkin.Warn);
        }
    }
}
