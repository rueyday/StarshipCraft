using System.Collections.Generic;
using UnityEngine;

// Canyon races: one course a world (RaceCourse), flown in the pilot's own ship
// against four rivals. Fly through the lit start ring to be put on the grid;
// thread every ring in order, back to the first. Best times are campaign flags
// ("RACE:<world>:<hundredths>"), so saves and save codes carry them.
//
// Free flight, solo. Lives on the SurfaceWorld and goes with it. Everything is
// kept in course coordinates and drawn at the copy nearest the pilot, so a
// course may run over the seam and nothing here needs Track or a lap shift.
public class Race : MonoBehaviour
{
    enum Phase { Idle, Grid, Run, Done }

    class Rival
    {
        public string name;
        public Ship ship;
        public float s, v, lane, off, pace, wave, slip, time;
    }

    public static readonly Color Tint = new Color(1f, 0.36f, 0.62f);
    static readonly string[] Names = { "JUNO", "BLACKJACK", "OSSIAN", "TEN PIN", "MARISOL", "HOOK", "SPARROW", "DUTCH" };
    static readonly int[] Hulls = { 1, 2, 3, 9 };                       // Saltire, Stiletto, Undertow, Heron
    static readonly float[] Paces = { 0.955f, 0.93f, 0.9f, 0.865f };    // of the pilot's own flat-out speed: a clean lap wins
    static readonly string[] Places = { "1ST", "2ND", "3RD", "4TH", "5TH" };
    // XP and credits the first time a medal is won: all three together are
    // less than a short mission.
    static readonly int[] PayXp = { 0, 10, 12, 18 }, PayCr = { 0, 25, 35, 60 };
    const float Behind = 34f; // the grid's front row, metres short of the line

    SurfaceWorld world;
    public RaceCourse Course { get; private set; }
    string key;
    Phase phase;
    Transform[] rings;
    MeshFilter[] looks;
    Mesh lit, dim;
    readonly List<Rival> rivals = new List<Rival>();
    int next, place;               // the ring to thread; where you lie, 0 first
    float clock, count, doneT, mine;
    Vector3 last;
    bool held, askQuit;
    bool armed = true; // the start is open; shut after a race until the pilot has left it

    // On the glass, made at 10 Hz
    string title = "", where = "", ring = "", time = "", target = "", range = "", result = "", result2 = "", quit = "";
    float textT;

    public bool Running => phase == Phase.Grid || phase == Phase.Run;
    public static bool On
    {
        get
        {
            var gm = GameManager.Instance;
            return gm != null && gm.Surface != null && gm.Surface.Race != null && gm.Surface.Race.Running;
        }
    }

    public static Race Create(SurfaceWorld world, PlanetDef def)
    {
        var course = RaceCourse.For(def.name);
        if (course == null) return null;
        var go = new GameObject("Race");
        go.transform.SetParent(world.transform, false);
        var r = go.AddComponent<Race>();
        r.world = world;
        r.Course = course;
        r.key = "RACE:" + def.name + ":";
        return r;
    }

    public float Best
    {
        get { int c; return int.TryParse(Campaign.FlagWith(key), out c) ? c / 100f : 0f; }
    }

    // The start ring, for the radar and the map; false while nobody can race.
    public bool Marker(out Vector3 at)
    {
        at = Here(0);
        return Open(GameManager.Instance);
    }

    bool Open(GameManager gm) => phase == Phase.Idle && armed && Free(gm);

    static bool Free(GameManager gm)
        => gm != null && !Crew.On && (Campaign.Instance == null || !Campaign.Instance.Active) &&
           (gm.Surface == null || gm.Surface.Jobs == null || gm.Surface.Jobs.Active == null) &&
           (gm.Surface == null || gm.Surface.City == null || gm.Surface.City.Wanted == 0);

    Vector3 Near(Vector3 at)
    {
        var gm = GameManager.Instance;
        at += world.Center;
        return gm != null && gm.Focus != null ? world.Nearest(at, gm.Focus.position) : at;
    }

    Vector3 Here(int gate) => Near(Course.At[Course.Gates[gate % Course.Gates.Length]]);

    // ── Every frame ──────────────────────────────────────────────────────────

    public void Tick(GameManager gm)
    {
        var ship = gm.PlayerShip;
        if (ship == null || ship.Body == null) return;
        if (rings == null) Build();
        float dt = Time.deltaTime;
        bool free = Free(gm) && gm.Foot == null;
        Vector3 me = ship.transform.position;

        if (Running && (!free || gm.PlayerStranded)) End(gm, "RACE OVER");
        if (Running && (askQuit || !TouchControls.Enabled && !gm.MapShown && Keys.Down(Key.DropJob))) End(gm, "OUT OF THE RACE");
        askQuit = false;

        switch (phase)
        {
            case Phase.Idle:
                if (!armed) armed = (Here(0) - me).sqrMagnitude > 130f * 130f;
                else if (free && Through(0, last, me))
                {
                    if (!ship.Big) Line(gm, ship);
                    else { armed = false; gm.AnnounceMsg("TOO BIG FOR THESE GATES — COME BACK IN A SMALLER SHIP"); }
                }
                break;
            case Phase.Grid:
                Hold(ship);
                int was = Mathf.CeilToInt(count);
                count -= dt;
                int now = Mathf.CeilToInt(count);
                if (now < was && now > 0) { gm.AnnounceMsg(Digits[now]); SFX.Ui(SFX.Id.Confirm, 0.8f, 0.7f); }
                if (count <= 0f)
                {
                    phase = Phase.Run;
                    gm.AnnounceMsg("GO");
                    SFX.Ui(SFX.Id.Confirm, 1f, 1.5f);
                }
                break;
            case Phase.Run:
                clock += dt;
                Fly(gm, me);
                break;
            case Phase.Done:
                doneT -= dt;
                if (doneT <= 0f) Clear();
                break;
        }
        if (phase != Phase.Idle) foreach (var r in rivals) Move(r, dt, me);
        last = ship.transform.position;
        Show(free);
        textT -= dt;
        if (textT <= 0f) { textT = 0.1f; Words(me); }
    }

    static readonly string[] Digits = { "", "1", "2", "3" };

    public void AskQuit() { askQuit = true; }

    // Swept, like a jump gate: a fast ship covers metres in a frame.
    bool Through(int gate, Vector3 a, Vector3 b)
    {
        if ((b - a).sqrMagnitude > 200f * 200f) return false; // put there, not flown
        int i = Course.Gates[gate % Course.Gates.Length];
        Vector3 at = Here(gate), way = Course.Way[i];
        float da = Vector3.Dot(a - at, way), db = Vector3.Dot(b - at, way);
        if (da > 0f == db > 0f) return false;
        return (Vector3.Lerp(a, b, da / (da - db)) - at).magnitude < RaceCourse.Radius + 3f; // clipping the rim counts
    }

    // ── The grid ─────────────────────────────────────────────────────────────

    void Line(GameManager gm, Ship ship)
    {
        phase = Phase.Grid;
        count = 3.6f;
        clock = 0f;
        next = 1;
        place = 0;
        gm.SetPopulationOverride(0, 0, 0, false); // nobody hunts anybody during a race
        held = true;
        gm.SendHostilesHome();
        Quaternion face;
        Vector3 at = Slot(out face);
        gm.PutShipAt(at, face);
        last = at;
        gm.AnnounceMsg(Course.Title);
        SFX.Ui(SFX.Id.Warp, 0.6f, 1.2f);

        float flat = FlatOut(ship.Blueprint);
        var rng = new System.Random(System.Environment.TickCount);
        int first = rng.Next(Names.Length);
        for (int i = 0; i < 4; i++)
        {
            var go = new GameObject("Racer");
            go.transform.SetParent(transform, false);
            var s = go.AddComponent<Ship>();
            s.Remote = true; // moved here, along the course: no engines, no crashes, no bolts
            s.Init(ShipPresets.All[Hulls[i]].Blueprint, Faction.Ally);
            s.Body.isKinematic = true;
            s.Body.interpolation = RigidbodyInterpolation.None;
            foreach (var c in go.GetComponentsInChildren<Collider>()) c.enabled = false;
            var r = new Rival { name = Names[(first + i * 3) % Names.Length], ship = s, pace = flat * Paces[i], wave = (float)rng.NextDouble() * 6f };
            int slot = i + 1;
            r.s = -Behind - slot / 3 * 26f;
            r.lane = r.off = (slot % 3 == 0 ? 0f : slot % 3 == 1 ? -13f : 13f);
            rivals.Add(r);
        }
    }

    Vector3 Slot(out Quaternion face)
    {
        Vector3 way;
        float bend;
        Vector3 at = Course.Point(-Behind, out way, out bend);
        face = Quaternion.LookRotation(way);
        return Near(at);
    }

    void Hold(Ship ship)
    {
        Quaternion face;
        Vector3 at = Slot(out face);
        ship.transform.SetPositionAndRotation(at, face);
        ship.Body.position = at;
        ship.Body.rotation = face;
        if (ship.Body.isKinematic) return;
        ship.Body.velocity = Vector3.zero;
        ship.Body.angularVelocity = Vector3.zero;
    }

    // What this hull settles at with the boost held: Ship's soft speed cap and
    // drag against its thrust. The rivals are entered to match the pilot's ship.
    public static float FlatOut(ShipBlueprint bp)
    {
        var w = bp.Weigh();
        return Mathf.Clamp((220f * 1.9f * w.push / Mathf.Max(1f, w.mass) + 2f * Ship.MaxSpeed) / 2.4f, 52f, 120f);
    }

    // ── Racing ───────────────────────────────────────────────────────────────

    void Fly(GameManager gm, Vector3 me)
    {
        int last1 = Course.Gates.Length;
        if (Through(next, last, me))
        {
            FX.Flash(Here(next), Tint, 6f, 0.4f);
            SFX.Ui(SFX.Id.Confirm, 0.7f, 1f + 0.035f * next);
            next++;
            if (next > last1) { Finish(gm); return; }
        }
        float gap = (Here(next) - me).magnitude;
        mine = Mathf.Max(Course.GateAt(next) - gap, Course.GateAt(next - 1) - 60f);
        place = 0;
        foreach (var r in rivals) if (r.s > mine) place++;
        float leg = Course.GateAt(next) - Course.GateAt(next - 1);
        if (gap > leg + 700f || clock > Course.Bronze * 2.5f) End(gm, "OFF THE COURSE");
    }

    void Finish(GameManager gm)
    {
        phase = Phase.Done;
        doneT = 9f;
        Release(gm);
        place = 0;
        foreach (var r in rivals) if (r.time > 0f) place++;
        float best = Best;
        int medal = Course.Medal(clock), had = Course.Medal(best);
        bool record = best <= 0f || clock < best;
        if (record) Campaign.SwapFlag(key, Mathf.CeilToInt(clock * 100f).ToString());
        int xp = 0, cr = 10;
        for (int m = had + 1; m <= medal; m++) { xp += PayXp[m]; cr += PayCr[m]; }
        gm.OnLevelUp(Progression.OnJob(xp, cr));
        result = Clock(clock) + (record ? "  ·  NEW BEST TIME" : "  ·  BEST  " + Clock(best));
        result2 = "+" + cr + " CREDITS" + (xp > 0 ? "  +" + xp + " XP" : "");
        gm.AnnounceMsg(medal > 0 ? RaceCourse.MedalName[medal] + " — " + Places[place] + " PLACE" : Places[place] + " PLACE");
        SFX.Ui(SFX.Id.Confirm, 1f, medal == 3 ? 1.6f : 1.1f);
    }

    void End(GameManager gm, string why)
    {
        Release(gm);
        Clear();
        gm.AnnounceMsg(why);
    }

    void Release(GameManager gm)
    {
        // Not when a mission has already set its own.
        if (held && gm != null && (Campaign.Instance == null || !Campaign.Instance.Active)) gm.ClearPopulationOverride();
        held = false;
    }

    void Clear()
    {
        foreach (var r in rivals) if (r.ship != null) Destroy(r.ship.gameObject);
        rivals.Clear();
        phase = Phase.Idle;
        armed = false;
        next = 0;
        result = "";
    }

    void OnDestroy() { Release(GameManager.Instance); }

    // A rival keeps its own line down the course: as fast as its hull goes, but
    // no faster round a bend than a ship can hold. Being close changes its mind
    // a little (seven per cent, either way), which is what makes it a race.
    void Move(Rival r, float dt, Vector3 me)
    {
        Vector3 way, up = Vector3.up, ahead;
        float bend, tight = 0f, b;
        if (phase != Phase.Grid)
        {
            for (float d = 0f; d <= 110f; d += 22f) { Course.Point(r.s + d, out ahead, out b); tight = Mathf.Max(tight, Mathf.Abs(b)); }
            float top = r.pace * (1f + 0.07f * (phase == Phase.Run ? Mathf.Clamp((mine - r.s) / 350f, -1f, 1f) : 0f));
            // Now and then one gets a bend wrong and loses a second.
            r.slip -= dt;
            if (r.slip < -14f && tight > 0.0022f) r.slip = Random.value < 0.22f ? 1.6f : 0f;
            if (r.slip > 0f) top *= 0.8f;
            top = Mathf.Min(top, Mathf.Sqrt(30f / Mathf.Max(tight, 0.0005f)));
            r.v = Mathf.MoveTowards(r.v, top, dt * (top > r.v ? 34f : 26f));
            r.s += r.v * dt;
            if (r.time <= 0f && r.s >= Course.Length) r.time = clock;
        }
        Vector3 at = Course.Point(r.s, out way, out bend);
        Vector3 side = Vector3.Cross(Vector3.up, way).normalized;
        at = Near(at);
        float want = Mathf.Clamp(r.lane * 0.75f + Mathf.Sin(r.s * 0.006f + r.wave) * 6f + Mathf.Clamp(bend * 1500f, -7f, 7f), -15f, 15f);
        // Give the pilot room rather than fly through them.
        Vector3 to = me - at;
        if (phase == Phase.Run && Mathf.Abs(Vector3.Dot(to, way)) < 24f && Mathf.Abs(to.y) < 14f)
        {
            float theirs = Vector3.Dot(to, side);
            if (Mathf.Abs(theirs - r.off) < 12f) want = Mathf.Clamp(theirs + (r.off >= theirs ? 14f : -14f), -20f, 20f);
        }
        float was = r.off;
        r.off = phase == Phase.Grid ? r.lane : Mathf.MoveTowards(r.off, want, 11f * dt);
        float drift = dt > 0f ? (r.off - was) / dt : 0f;
        at += side * r.off + up * Mathf.Sin(r.s * 0.011f + r.wave * 2f) * (phase == Phase.Grid ? 0f : 3f);
        float bank = Mathf.Clamp(r.v * r.v * bend / 0.6f + drift * 1.6f, -62f, 62f);
        var turn = Quaternion.LookRotation(way + side * drift * 0.012f) * Quaternion.Euler(0f, 0f, -bank);
        var t = r.ship.transform;
        t.SetPositionAndRotation(at, phase == Phase.Grid ? turn : Quaternion.Slerp(t.rotation, turn, 1f - Mathf.Exp(-6f * dt)));
        r.ship.Drift = way * r.v;
        r.ship.ThrustInput = phase == Phase.Grid ? 0.15f : 1f;
        r.ship.Boost = phase != Phase.Grid;
    }

    // ── The rings ────────────────────────────────────────────────────────────

    void Build()
    {
        lit = RingMesh(world.Kind, true);
        dim = RingMesh(world.Kind, false);
        rings = new Transform[Course.Gates.Length];
        looks = new MeshFilter[rings.Length];
        for (int i = 0; i < rings.Length; i++)
        {
            var go = new GameObject("Race ring");
            go.transform.SetParent(transform, false);
            go.transform.rotation = Quaternion.LookRotation(Course.Way[Course.Gates[i]]);
            looks[i] = go.AddComponent<MeshFilter>();
            looks[i].sharedMesh = i == 0 ? lit : dim;
            go.AddComponent<MeshRenderer>().sharedMaterial = SurfaceWorld.Plain;
            go.SetActive(false);
            rings[i] = go.transform;
        }
    }

    // Idle: only the start. Racing: the next one bright, the two after it dim.
    void Show(bool free)
    {
        int n = rings.Length;
        for (int i = 0; i < n; i++)
        {
            int lead = Running ? (i == 0 ? n : i) - next : i == 0 && phase == Phase.Idle && armed && free ? 0 : -1;
            if (phase == Phase.Grid && i == 0) lead = 0;
            bool on = lead >= 0 && lead < 3;
            var t = rings[i];
            if (t.gameObject.activeSelf != on) t.gameObject.SetActive(on);
            if (!on) continue;
            t.position = Here(i);
            var look = lead == 0 ? lit : dim;
            if (looks[i].sharedMesh != look) looks[i].sharedMesh = look;
            t.localScale = Vector3.one * (lead == 0 ? 1f + 0.03f * Mathf.Sin(Time.time * 5f) : 1f);
        }
    }

    static readonly Mesh[,] meshes = new Mesh[8, 2];

    // Every world hoops its own way. Drawn round +Z, clear inside Radius.
    public static Mesh RingMesh(WeatherKind kind, bool bright)
    {
        int slot = (int)kind % 8, b = bright ? 1 : 0;
        if (meshes[slot, b] != null) return meshes[slot, b];
        const float R = RaceCourse.Radius;
        var k = new KitMesh(6f);
        // Deeper than Tint: the shader brightens a glow, and this one must not go white.
        Color lamp = new Color(0.66f, 0.07f, 0.29f, 1f), body, glow = KitMesh.Glow(bright ? lamp : Color.Lerp(lamp, Color.black, 0.35f), bright ? 1f : 0.55f);
        switch (kind)
        {
            case WeatherKind.Dust: // Titanhold: a foundry octagon, sandstone and rusted horns
                body = new Color(0.64f, 0.44f, 0.27f, 1f);
                Hoop(k, 8, R + 3.2f, 5f, 5f, body, 0.92f);
                Hoop(k, 8, R + 0.4f, 1.2f, 6.4f, glow, 0.96f);
                for (int i = 0; i < 8; i++) Spoke(k, i * 45f, R + 5f, R + 12f, 3f, new Color(0.5f, 0.23f, 0.12f, 1f), 0.25f);
                break;
            case WeatherKind.Snow: // Vessa: six lengths of hull plate, red primer at the joints
                body = new Color(0.5f, 0.56f, 0.62f, 1f);
                Hoop(k, 6, R + 6f, 4.4f, 6f, body, 1f);
                Hoop(k, 6, R + 3.2f, 1.3f, 7f, glow, 0.8f);
                for (int i = 0; i < 6; i++) Spoke(k, i * 60f + 30f, R + 5f, R + 13f, 6f, new Color(0.47f, 0.155f, 0.11f, 1f), 0.8f);
                break;
            case WeatherKind.Ember: // Emberfall: what is left of a blast ring
                body = new Color(0.13f, 0.12f, 0.125f, 1f);
                for (int i = 0; i < 18; i++)
                {
                    if (i % 7 == 5) continue;
                    float a = i * 20f, w = 2.8f + 1.6f * Mathf.Abs(Mathf.Sin(i * 2.3f));
                    Bar(k, a, 20f, R + 3f + 0.6f * Mathf.Sin(i * 4.1f), w, 5f, body, i % 3 * 5f - 5f);
                    if (i % 2 == 0) Spoke(k, a, R + 3f, R + 7f + 3f * Mathf.Abs(Mathf.Sin(i * 1.7f)), 1.6f, body, 0.2f);
                }
                Hoop(k, 18, R + 0.6f, 0.9f, 3f, glow, 0.86f);
                break;
            case WeatherKind.Aurora: // Lumen Vash: shards standing round nothing
                body = new Color(0.32f, 0.62f, 0.66f, 1f);
                for (int i = 0; i < 24; i++) Spoke(k, i * 15f, R + 0.8f, R + (i % 2 == 0 ? 11f : 6f), i % 2 == 0 ? 2.6f : 1.8f, i % 2 == 0 ? glow : body, 0.08f);
                Hoop(k, 24, R + 1.2f, 0.8f, 1.4f, glow, 1f);
                break;
            case WeatherKind.Quiet: // Umbra Vash: a thin grey hoop and one line of light
                body = new Color(0.16f, 0.16f, 0.18f, 1f);
                Hoop(k, 40, R + 2.4f, 2f, 9f, body, 1f);
                Hoop(k, 40, R + 1f, 0.7f, 1f, glow, 1f);
                break;
            default: // Korrath: a harvest garland, two stems and a lit cord
                body = new Color(0.22f, 0.4f, 0.24f, 1f);
                for (int s = 0; s < 3; s++)
                    for (int i = 0; i < Weave; i++)
                    {
                        Vector3 a = Twine(i, s), c = Twine(i + 1, s);
                        k.Tube(a, c + (c - a) * 0.12f, 0.75f, 0.75f, s == 0 ? glow : body, 5);
                    }
                for (int i = 0; i < 12; i++) Spoke(k, i * 30f, R + 5f, R + 9f, 2.4f, i % 3 == 0 ? glow : new Color(0.35f, 0.55f, 0.25f, 1f), 0.15f);
                break;
        }
        return meshes[slot, b] = k.Build("Race ring");
    }

    const int Weave = 112; // pieces of each stem
    static Vector3 Twine(int i, int strand)
    {
        float a = i * Mathf.PI * 2f / Weave, w = a * 8f + strand * Mathf.PI * 2f / 3f, r = RaceCourse.Radius + 3f + 2f * Mathf.Cos(w);
        return new Vector3(Mathf.Sin(a) * r, Mathf.Cos(a) * r, 2f * Mathf.Sin(w));
    }

    static void Hoop(KitMesh k, int sides, float r, float thick, float deep, Color col, float fill)
    {
        for (int i = 0; i < sides; i++) Bar(k, i * 360f / sides, 360f / sides * fill, r, thick, deep, col, 0f);
    }

    // One straight side, centred `angle` degrees round, spanning `arc`.
    static void Bar(KitMesh k, float angle, float arc, float r, float thick, float deep, Color col, float skew)
    {
        var q = Quaternion.Euler(0f, 0f, -angle);
        k.Slab(q * Vector3.up * r, q * Quaternion.Euler(0f, 0f, skew), new Vector3(2f * r * Mathf.Tan(arc * 0.5f * Mathf.Deg2Rad), thick, deep), col);
    }

    static void Spoke(KitMesh k, float angle, float from, float to, float wide, Color col, float taper)
    {
        var q = Quaternion.Euler(0f, 0f, -angle);
        k.Slab(q * Vector3.up * (from + to) * 0.5f, q, new Vector3(wide, to - from, wide), col, taper);
    }

    // ── On the glass ─────────────────────────────────────────────────────────

    public static string Clock(float t)
    {
        int hundredths = Mathf.Max(0, Mathf.CeilToInt(t * 100f));
        return hundredths / 6000 + ":" + (hundredths / 100 % 60).ToString("00") + "." + (hundredths % 100).ToString("00");
    }

    void Words(Vector3 me)
    {
        float best = Best;
        title = Course.Title;
        quit = Keys.Prompt(Key.DropJob, "leave the race");
        range = Units.Distance((Here(Running ? next : 0) - me).magnitude, false);
        if (phase == Phase.Idle) { range = "RACE  " + range; return; }
        where = Places[place] + " / " + (rivals.Count + 1);
        ring = Mathf.Min(next, Course.Gates.Length) + " / " + Course.Gates.Length;
        time = Clock(clock);
        int going = clock <= Course.Gold ? 3 : clock <= Course.Silver ? 2 : clock <= Course.Bronze ? 1 : 0;
        target = going > 0 ? RaceCourse.MedalName[going] + "  " + Clock(going == 3 ? Course.Gold : going == 2 ? Course.Silver : Course.Bronze)
                           : best > 0f ? "BEST  " + Clock(best) : "";
    }

    // For the radar: the start, or the next ring and then the rivals.
    public int Blips => Running ? 1 + rivals.Count : Open(GameManager.Instance) ? 1 : 0;
    public Vector3 BlipAt(int i, out float size)
    {
        size = i > 0 ? 6f : 12f;
        return i > 0 ? rivals[i - 1].ship.transform.position : Here(Running ? next : 0);
    }

    public void Draw(float sw, float sh, float ui, Camera cam, System.Action<Rect> panel, System.Action<Vector3, string, Color, float> label)
    {
        if (rings == null) return;
        Vector3 at;
        if (Marker(out at))
        {
            if ((at - cam.transform.position).sqrMagnitude < 2500f * 2500f) label(at + Vector3.up * (RaceCourse.Radius + 8f), range, Tint, -30f);
            return;
        }
        if (phase == Phase.Idle) return;
        if (phase == Phase.Done)
        {
            float y0 = sh * 0.2f + 42f; // under the announcement
            panel(new Rect(sw / 2f - 200f, y0, 400f, 62f));
            HudSkin.Heading.alignment = HudSkin.Label.alignment = TextAnchor.UpperCenter;
            GUI.Label(new Rect(sw / 2f - 200f, y0 + 8f, 400f, 24f), result, HudSkin.Heading);
            GUI.Label(new Rect(sw / 2f - 200f, y0 + 33f, 400f, 24f), result2, HudSkin.Label);
            HudSkin.Heading.alignment = HudSkin.Label.alignment = TextAnchor.UpperLeft;
            return;
        }
        panel(new Rect(10f, 232f, 250f, 142f));
        GUI.Label(new Rect(22f, 237f, 230f, 22f), title, HudSkin.Heading);
        Row(259f, "PLACE", where);
        Row(282f, "RING", ring);
        Row(305f, "TIME", time);
        GUI.Label(new Rect(22f, 328f, 226f, 22f), target, HudSkin.Label);
        if (!TouchControls.Enabled) GUI.Label(new Rect(22f, 349f, 226f, 22f), quit, HudSkin.Label);
        else if (GUI.Button(new Rect(270f, 232f, 80f, 36f), "LEAVE")) AskQuit();

        // The next ring: named on it, or an arrow towards it, inside the panels.
        at = Here(next);
        Vector3 p = cam.WorldToScreenPoint(at);
        float x = p.x / ui, y = sh - p.y / ui;
        if (p.z > 1f && x > 60f && x < sw - 60f && y > 60f && y < sh - 60f) label(at + Vector3.up * (RaceCourse.Radius + 6f), range, Tint, -30f);
        else
        {
            Vector2 d = new Vector2(x - sw * 0.5f, y - sh * 0.5f) * (p.z > 0f ? 1f : -1f);
            if (d.sqrMagnitude < 1f) d = Vector2.up;
            d *= Mathf.Min((sw * 0.5f - 300f) / Mathf.Max(1f, Mathf.Abs(d.x)), (sh * 0.5f - 120f) / Mathf.Max(1f, Mathf.Abs(d.y)));
            Vector2 c = new Vector2(sw * 0.5f, sh * 0.5f) + d;
            var m = GUI.matrix;
            GUIUtility.RotateAroundPivot(Mathf.Atan2(d.x, -d.y) * Mathf.Rad2Deg, c);
            GUI.color = Tint;
            for (int i = 0; i < 7; i++) GUI.DrawTexture(new Rect(c.x - 2f - i * 2f, c.y - 14f + i * 3f, 4f + i * 4f, 3f), Texture2D.whiteTexture);
            GUI.color = Color.white;
            GUI.matrix = m;
        }
        // Who is who, close by.
        HudSkin.Label.alignment = TextAnchor.LowerCenter;
        foreach (var r in rivals)
        {
            if (r.ship == null) continue;
            Vector3 q = cam.WorldToScreenPoint(r.ship.transform.position + Vector3.up * 4f);
            if (q.z < 4f || q.z > 260f) continue;
            float nx = q.x / ui, ny = sh - q.y / ui;
            if (nx < 300f && ny < 400f) continue; // behind the panels
            GUI.Label(new Rect(nx - 80f, ny - 24f, 160f, 22f), r.name, HudSkin.Label);
        }
        HudSkin.Label.alignment = TextAnchor.UpperLeft;
    }

    static void Row(float y, string name, string value)
    {
        GUI.Label(new Rect(22f, y, 100f, 22f), name, HudSkin.Label);
        HudSkin.Value.alignment = TextAnchor.UpperRight;
        GUI.Label(new Rect(110f, y, 138f, 24f), value, HudSkin.Value);
        HudSkin.Value.alignment = TextAnchor.UpperLeft;
    }
}
