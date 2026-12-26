using System.Collections.Generic;
using UnityEngine;

// Work on the ground: each world's five jobs (JobBook), offered in person at
// a lit marker in its towns, one at a time. Lives on the SurfaceWorld and goes
// with it, so leaving a world drops the job. Runs from GameManager.Update via
// Tick; HUD buttons only set flags. Finished jobs are campaign flags, so the
// save, the browser mirror and the save code carry them for free.
//
// With friends about, finding things, mending things and clearing the sky are
// shared (Together): whoever took the job runs it, the rest have it as a job in
// hand too (`lead` is whose it is) and are paid if they did some of it. Errands,
// passengers, races and chases are one rider's own.
public class Jobs : MonoBehaviour
{
    public class Offer
    {
        public Job job;
        public int index;
        public Settlement town;
        public bool placed;       // standing at a real street corner, once the town is up
        public Vector3 at;        // canonical; ask Here() for the copy near you
        internal Transform body, sign;
        internal FigureRig rig;
        public bool Done => Campaign.HasFlag(JobBook.Flag(world, index));
        internal string world;
    }

    class Spot { public Vector3 at; public bool gone; public float work; public Transform body, sign; }

    const float Reach = 4.2f;

    SurfaceWorld world;
    PlanetDef def;
    public readonly List<Offer> Offers = new List<Offer>();

    // The job in hand
    public Offer Active { get; private set; }
    readonly List<Spot> spots = new List<Spot>();
    Vector3 goal;                 // where the waypoint points
    bool hasGoal;
    float clock, limit, caught, raidT;
    int doneCount, spawned;
    readonly List<Ship> raiders = new List<Ship>();
    Transform rider, riderBike, guest;
    FigureRig guestSuit, riderSuit;
    readonly List<Vector3> trail = new List<Vector3>();
    float trailYaw;
    Settlement destination;

    // HUD, refreshed at 10 Hz
    public string Title = "", Task = "", Clock = "", Range = "", CardTitle = "", CardBrief = "", CardPay = "", Tally = "";
    public Offer Near { get; private set; }
    public float Work01 { get; private set; }
    float textT;
    bool askTake, askDrop;

    public static readonly Color Tint = new Color(1f, 0.78f, 0.2f);

    public static Jobs Create(SurfaceWorld world, PlanetDef def)
    {
        var go = new GameObject("Jobs");
        go.transform.SetParent(world.transform, false);
        var j = go.AddComponent<Jobs>();
        j.world = world;
        j.def = def;
        var book = JobBook.For(def.name);
        // Two in the capital, the rest in the nearest towns with names.
        var towns = new List<Settlement>();
        foreach (var t in world.Towns) if (t.Size == Settlement.Rank.Town) towns.Add(t);
        towns.Sort((a, b) => j.Gap(a.Home, world.Capital.Home).CompareTo(j.Gap(b.Home, world.Capital.Home)));
        for (int i = 0; i < book.Length; i++)
        {
            var o = new Offer { job = book[i], index = i, world = def.name, town = i < 2 || towns.Count == 0 ? world.Capital : towns[(i - 2) % towns.Count] };
            o.at = world.Center + new Vector3(o.town.Home.x, o.town.Ground, o.town.Home.y);
            j.Offers.Add(o);
        }
        j.RefreshTally();
        return j;
    }

    float Gap(Vector2 a, Vector2 b)
    {
        Vector3 d = world.Nearest(new Vector3(a.x, 0f, a.y), new Vector3(b.x, 0f, b.y)) - new Vector3(b.x, 0f, b.y);
        return d.magnitude;
    }

    public Vector3 Here(Vector3 at)
    {
        var gm = GameManager.Instance;
        return gm != null && gm.Focus != null ? world.Nearest(at, gm.Focus.position) : at;
    }

    // ── Every frame ──────────────────────────────────────────────────────────

    public void Tick(GameManager gm)
    {
        if (gm.Focus == null) return;
        float dt = Time.deltaTime;
        Vector3 me = gm.Focus.position;
        bool free = Campaign.Instance == null || !Campaign.Instance.Active;
        bool walking = gm.Foot != null && gm.Foot.Outside;

        Near = null;
        foreach (var o in Offers)
        {
            if (!o.placed && o.town.Raised) Stand(o);
            bool show = o.placed && o.town.Raised && free && Active == null;
            if (o.body == null) continue;
            if (o.body.gameObject.activeSelf != show) { o.body.gameObject.SetActive(show); o.sign.gameObject.SetActive(show); }
            if (!show) continue;
            Vector3 at = Here(o.at);
            o.body.position = at;
            if (o.rig != null) o.rig.Tick(Near == o || (me - at).sqrMagnitude < 81f ? FigureRig.Act.Talk : FigureRig.Act.Stand, 0f, dt);
            Bob(o.sign, at);
            Vector3 to = me - at;
            if (to.sqrMagnitude < 30f * 30f) o.body.rotation = Quaternion.Euler(0f, Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg, 0f);
            if (walking && to.magnitude < Reach) Near = o;
        }

        bool drop = askDrop || Active != null && !TouchControls.Enabled && !gm.MapShown && !gm.Paused && Keys.Down(Key.DropJob);
        if (askTake && Near != null) Take(gm, Near);
        else if (drop && Active != null) { if (lead >= 0) notAgain = JobOf(lead, Active.index); End(gm, false, lead >= 0 ? "LEFT THEM TO IT" : "JOB DROPPED"); }
        askTake = askDrop = false;
        if (Active != null) Work(gm, me, walking, dt);
        if (Crew.On) Tell();
        else if (lead >= 0) End(gm, false, "YOUR FRIEND HAS GONE");

        textT -= dt;
        if (textT <= 0f) { textT = 0.1f; RefreshText(me); }
    }

    public void AskTake() { askTake = true; }
    public void AskDrop() { askDrop = true; }

    // Somewhere with elbow room, a third of the way out from the middle.
    void Stand(Offer o)
    {
        o.placed = true;
        Vector3 best = new Vector3(o.town.Radius + 8f, 0f, 0f);
        for (int i = 0; i < 160; i++)
        {
            float a = (o.index * 71 + i * 47) * Mathf.Deg2Rad, r = o.town.Radius * (0.38f + 0.5f * i / 160f);
            var at = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * r;
            bool room = true;
            for (int q = 0; q < 8 && room; q++) room = o.town.Walkable(at + Quaternion.Euler(0f, q * 45f, 0f) * Vector3.forward * 5f);
            if (!room || !o.town.Walkable(at)) continue;
            best = at;
            break;
        }
        o.at = world.Center + new Vector3(o.town.Home.x, o.town.Ground, o.town.Home.y) + best;
        bool post = Settlement.Ruined(world.Kind);
        if (post) o.body = Make("Job giver", PostMesh());
        else { o.rig = new FigureRig(o.job.look, (o.index * 2 + 1) % Figure.Palettes, transform, "Job giver"); o.body = o.rig.root; }
        o.sign = Make("Job sign", SignMesh());
    }

    static void Bob(Transform sign, Vector3 at)
    {
        sign.position = at;
        sign.rotation = Quaternion.Euler(0f, Time.time * 60f, 0f);
    }

    Transform Make(string name, Mesh mesh)
    {
        var go = new GameObject(name);
        go.transform.SetParent(transform, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        go.AddComponent<MeshRenderer>().sharedMaterial = SurfaceWorld.Plain;
        return go.transform;
    }

    static Mesh sign, post, crate, ring, machine;
    static Color Lamp(float r, float g, float b) => KitMesh.Glow(new Color(r, g, b, 1f));

    // A lit diamond over the head, a ring on the ground, a thread of light above
    // both that you can steer by from the edge of town.
    static Mesh SignMesh()
    {
        if (sign != null) return sign;
        var k = new KitMesh(4f);
        Color c = Lamp(Tint.r, Tint.g, Tint.b);
        k.Cyl(new Vector3(0f, 2.5f, 0f), 0.02f, 0.3f, 0.4f, 4, c);
        k.Cyl(new Vector3(0f, 2.9f, 0f), 0.3f, 0.02f, 0.4f, 4, c);
        for (int i = 0; i < 14; i++)
            k.Box(KitMesh.Turn(i * 360f / 14f, Vector3.forward * 1.5f), new Vector3(0.38f, 0.05f, 0.1f), i * 360f / 14f, c);
        k.Cyl(new Vector3(0f, 6f, 0f), 0.12f, 0.03f, 90f, 5, c);
        return sign = k.Build("Job sign");
    }

    static Mesh PostMesh()
    {
        if (post != null) return post;
        var k = new KitMesh(3f);
        var iron = new Color(0.24f, 0.23f, 0.24f, 1f);
        k.Box(Vector3.zero, new Vector3(0.9f, 0.25f, 0.7f), 0f, iron);
        k.Box(Vector3.up * 0.25f, new Vector3(0.55f, 1.2f, 0.4f), 0f, iron, 0.85f);
        k.Box(new Vector3(0f, 1.4f, 0f), new Vector3(0.75f, 0.5f, 0.3f), 0f, iron);
        k.Box(new Vector3(0f, 1.46f, 0.15f), new Vector3(0.62f, 0.38f, 0.03f), 0f, KitMesh.Glow(new Color(0.35f, 0.8f, 0.65f), 0.8f));
        k.Cyl(new Vector3(0.3f, 1.9f, 0f), 0.03f, 0.01f, 1.1f, 4, iron);
        return post = k.Build("Memory post");
    }

    static Mesh CrateMesh()
    {
        if (crate != null) return crate;
        var k = new KitMesh(3f);
        var shell = new Color(0.34f, 0.36f, 0.4f, 1f);
        k.Box(Vector3.up * 0.05f, new Vector3(0.8f, 0.5f, 0.6f), 0f, shell, 0.9f);
        k.Box(Vector3.up * 0.3f, new Vector3(0.84f, 0.08f, 0.64f), 0f, Lamp(0.4f, 1f, 0.7f));
        k.Cyl(new Vector3(0f, 1.2f, 0f), 0.06f, 0.02f, 34f, 4, Lamp(0.4f, 1f, 0.7f));
        return crate = k.Build("Lost thing");
    }

    static Mesh MachineMesh()
    {
        if (machine != null) return machine;
        var k = new KitMesh(3f);
        var shell = new Color(0.4f, 0.41f, 0.44f, 1f);
        k.Cyl(Vector3.zero, 0.9f, 0.75f, 0.4f, 8, shell);
        k.Cyl(Vector3.up * 0.4f, 0.28f, 0.2f, 3.2f, 8, shell);
        for (int i = 0; i < 3; i++) k.Box(KitMesh.Turn(i * 120f, Vector3.forward * 0.55f) + Vector3.up * 0.4f, new Vector3(0.12f, 1.8f, 0.3f), i * 120f, shell, 0.4f);
        k.Cyl(Vector3.up * 3.6f, 0.5f, 0.3f, 0.5f, 8, Lamp(1f, 0.45f, 0.25f));
        k.Cyl(new Vector3(0f, 5f, 0f), 0.06f, 0.02f, 34f, 4, Lamp(1f, 0.45f, 0.25f));
        return machine = k.Build("Machine");
    }

    static Mesh RingMesh()
    {
        if (ring != null) return ring;
        var k = new KitMesh(4f);
        const int n = 20;
        for (int i = 0; i < n; i++)
        {
            // An upright hoop: short bars round a circle, leaning into each other.
            float a = i * Mathf.PI * 2f / n, b = (i + 0.8f) * Mathf.PI * 2f / n;
            Vector3 p = new Vector3(Mathf.Cos(a) * 9f, 5f + Mathf.Sin(a) * 9f, 0f), q = new Vector3(Mathf.Cos(b) * 9f, 5f + Mathf.Sin(b) * 9f, 0f);
            if (p.y > q.y) { var t = p; p = q; q = t; }
            k.Box(p, new Vector3(0.5f, Mathf.Max(0.3f, q.y - p.y), 0.5f), 0f, Lamp(Tint.r, Tint.g, Tint.b), 1f, new Vector3(q.x - p.x, 0f, 0f));
        }
        return ring = k.Build("Checkpoint");
    }

    // ── Taking one ───────────────────────────────────────────────────────────

    void Take(GameManager gm, Offer o)
    {
        Active = o;
        doneCount = spawned = 0;
        clock = caught = raidT = 0f;
        limit = 0f;
        hasGoal = true;
        Near = null;
        Vector3 from = Here(o.at);
        switch (o.job.kind)
        {
            case JobKind.Courier:
            case JobKind.Fare:
                destination = PickTown(o);
                Vector3 mid = world.Center + new Vector3(destination.Home.x, destination.Ground, destination.Home.y);
                // Just outside the last houses on the near side: flat by design.
                Vector3 back = world.Nearest(from, mid) - mid; back.y = 0f;
                goal = mid + back.normalized * (destination.Radius + 6f);
                goal.y = world.Center.y + world.HeightAt(goal);
                limit = 45f + (Here(goal) - from).magnitude / 21f;
                AddSpot(goal, SignMesh(), null);
                if (o.job.kind == JobKind.Fare)
                {
                    guestSuit = new FigureRig(o.job.look, (o.index * 2 + 1) % Figure.Palettes, transform, "Passenger");
                    guest = guestSuit.root;
                    guest.position = from;
                }
                break;
            case JobKind.Race:
                Vector3 outward = from - Here(world.Center + new Vector3(o.town.Home.x, 0f, o.town.Home.y));
                float yaw = Mathf.Atan2(outward.x, outward.z) * Mathf.Rad2Deg;
                Vector3 at = from + Quaternion.Euler(0f, yaw, 0f) * Vector3.forward * (o.town.Radius * 0.6f + 60f);
                float length = 0f;
                Canyon(from, ref at, ref yaw);
                for (int i = 0; i < Lights; i++)
                {
                    var hoop = AddSpot(at, RingMesh(), null);
                    Vector3 next = Onward(at, ref yaw, 190f);
                    hoop.body.rotation = Quaternion.Euler(0f, yaw, 0f);
                    length += (next - at).magnitude;
                    at = next;
                }
                raceTime = 6f + length / 34f; // the clock starts at the first light
                limit = 0f;
                goal = spots[0].at;
                break;
            case JobKind.Gather:
            case JobKind.Repair:
                Scatter(o);
                limit = 0f; // these are a wander, not a race
                break;
            case JobKind.Chase:
                trailYaw = Mathf.Atan2(from.x - gm.Focus.position.x, from.z - gm.Focus.position.z) * Mathf.Rad2Deg;
                trail.Clear();
                Vector3 start = from + Quaternion.Euler(0f, trailYaw, 0f) * Vector3.forward * (o.town.Radius + 60f);
                Vector3 c = Here(world.Center + new Vector3(o.town.Home.x, 0f, o.town.Home.y));
                Vector3 away = start - c; away.y = 0f;
                start = c + away.normalized * (o.town.Radius + 60f);
                trailYaw = Mathf.Atan2(away.x, away.z) * Mathf.Rad2Deg;
                start.y = world.Center.y + world.HeightAt(start);
                trail.Add(start);
                riderSuit = new FigureRig(Figure.Look.Tall, 2, transform, "Runaway");
                rider = riderSuit.root;
                riderBike = Make("Runaway's bike", Figure.Bike());
                riderBike.SetParent(rider, false);
                rider.position = start;
                goal = start;
                limit = 150f;
                break;
            case JobKind.Raid:
                goal = world.Center + new Vector3(o.town.Home.x, o.town.Ground + 180f, o.town.Home.y);
                break;
        }
        gm.AnnounceMsg(o.job.title);
        SFX.Ui(SFX.Id.Confirm, 0.8f, 0.9f);
        textT = 0f;
    }

    const int Lights = 14;
    float raceTime;

    // Races start under the nearest canyon arch, looking down the valley.
    void Canyon(Vector3 from, ref Vector3 at, ref float yaw)
    {
        float best = 4500f;
        Landmark arch = null;
        foreach (var l in world.Landmarks)
        {
            if (l.Form != Landmark.Shape.Arch) continue;
            float d = Gap(l.Home, new Vector2(from.x - world.Center.x, from.z - world.Center.z));
            if (d < best) { best = d; arch = l; }
        }
        if (arch == null || world.Kind == WeatherKind.Ember && arch.Ground < 1f) return; // not down a river of lava
        at = world.Center + new Vector3(arch.Home.x, arch.Ground, arch.Home.y);
        float low = float.MaxValue;
        for (int i = 0; i < 24; i++)
        {
            Vector3 dir = Quaternion.Euler(0f, i * 15f, 0f) * Vector3.forward;
            float y = world.HeightAt(at + dir * 90f) + world.HeightAt(at + dir * 180f);
            if (y < low) { low = y; yaw = i * 15f; }
        }
    }

    // Somewhere else with a name, a couple of minutes off.
    Settlement PickTown(Offer o)
    {
        Settlement best = world.Capital;
        float want = float.MaxValue;
        foreach (var t in world.Towns)
        {
            if (t == o.town || t.Minor) continue;
            float off = Mathf.Abs(Gap(t.Home, o.town.Home) - (o.job.kind == JobKind.Fare ? 2300f : 2900f));
            if (off < want) { want = off; best = t; }
        }
        return best;
    }

    void Scatter(Offer o)
    {
        var rng = new System.Random(o.index * 97 + def.name.Length * 13 + 5);
        Vector3 c = world.Center + new Vector3(o.town.Home.x, 0f, o.town.Home.y);
        for (int tries = 0; spots.Count < o.job.count && tries < 600; tries++)
        {
            float a = (float)rng.NextDouble() * Mathf.PI * 2f, r = o.town.Radius + 40f + (260f + tries) * (float)rng.NextDouble();
            Vector3 at = c + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * r;
            float y = world.HeightAt(at);
            if (world.Wet && y < 1.5f || world.TownAt(at, 12f) != null || Steep(at) > 0.6f) continue;
            bool crowded = false;
            foreach (var s in spots) if ((s.at - at).sqrMagnitude < 90f * 90f) { crowded = true; break; }
            if (crowded) continue;
            at.y = world.Center.y + y;
            AddSpot(at, o.job.kind == JobKind.Gather ? CrateMesh() : MachineMesh(), null);
        }
    }

    float Steep(Vector3 at)
    {
        float x = world.HeightAt(at + Vector3.right * 4f) - world.HeightAt(at + Vector3.left * 4f);
        float z = world.HeightAt(at + Vector3.forward * 4f) - world.HeightAt(at + Vector3.back * 4f);
        return Mathf.Sqrt(x * x + z * z) / 8f;
    }

    Spot AddSpot(Vector3 at, Mesh mesh, Transform signpost)
    {
        at.y = world.Center.y + world.HeightAt(at);
        var s = new Spot { at = at, body = Make("Job spot", mesh), sign = signpost };
        s.body.position = Here(at);
        spots.Add(s);
        return s;
    }

    // The way a rider would go: along the low ground, round towns and lava,
    // not up cliffs. Following the valleys is what leads it into the canyons.
    Vector3 Onward(Vector3 from, ref float yaw, float step)
    {
        float best = float.MaxValue, turn = 0f;
        for (int k = -4; k <= 4; k++)
        {
            Vector3 dir = Quaternion.Euler(0f, yaw + k * 20f, 0f) * Vector3.forward;
            float was = world.HeightAt(from), cost = Mathf.Abs(k) * 5f;
            for (int i = 1; i <= 6; i++)
            {
                Vector3 p = from + dir * step * i / 6f;
                float y = world.HeightAt(p);
                cost += Mathf.Max(0f, y - was) * 2.2f + Mathf.Max(0f, was - y) * 0.4f + y * 0.08f;
                if (world.TownAt(p, 25f) != null) cost += 300f;
                if (world.LandmarkAt(p, 0f) != null) cost += 25f;
                if (world.Wet && y < 0.5f) cost += world.Kind == WeatherKind.Ember ? 600f : 12f;
                was = y;
            }
            if (cost < best) { best = cost; turn = k * 20f; }
        }
        yaw += turn;
        Vector3 at = from + Quaternion.Euler(0f, yaw, 0f) * Vector3.forward * step;
        at.y = world.Center.y + world.HeightAt(at);
        return at;
    }

    // ── Doing it ─────────────────────────────────────────────────────────────

    void Work(GameManager gm, Vector3 me, bool walking, float dt)
    {
        clock += dt;
        Work01 = 0f;
        var job = Active.job;
        foreach (var s in spots) if (!s.gone) s.body.position = Here(s.at);

        switch (job.kind)
        {
            case JobKind.Courier:
            case JobKind.Fare:
                spots[0].body.rotation = Quaternion.Euler(0f, Time.time * 60f, 0f);
                if (guest != null) Tag(gm, me, walking, dt);
                if (walking && Flat(Here(goal) - me) < 5f) { End(gm, true, job.done); return; }
                break;

            case JobKind.Race:
                Vector3 to = Here(goal) + Vector3.up * 5f - me;
                if (walking && Flat(to) < 11f && Mathf.Abs(to.y) < 18f)
                {
                    spots[doneCount].gone = true;
                    spots[doneCount].body.gameObject.SetActive(false);
                    doneCount++;
                    if (doneCount == 1) { clock = 0f; limit = raceTime; }
                    SFX.Ui(SFX.Id.Confirm, 0.7f, 0.9f + doneCount * 0.06f);
                    if (doneCount == spots.Count) { End(gm, true, job.done); return; }
                    goal = spots[doneCount].at;
                }
                break;

            case JobKind.Gather:
            case JobKind.Repair:
                float near = float.MaxValue;
                foreach (var s in spots)
                {
                    if (s.gone) continue;
                    float d = (Here(s.at) - me).magnitude;
                    if (d < near) { near = d; goal = s.at; }
                    if (!walking || d > (job.kind == JobKind.Gather ? 3.2f : 4f)) { s.work = 0f; continue; }
                    s.work += dt / (job.kind == JobKind.Gather ? 0.01f : 3f);
                    Work01 = Mathf.Clamp01(s.work);
                    if (s.work < 1f) continue;
                    if (lead >= 0) { assisted = true; Crew.Say("JH|" + Crew.Me + "|P" + lead + "|" + What(Active.index) + "|" + spots.IndexOf(s)); }
                    Finish(s);
                }
                if (lead >= 0) break; // theirs to call
                if (doneCount >= spots.Count) { End(gm, true, job.done); return; }
                break;

            case JobKind.Chase:
                Run(gm, me, walking, dt);
                if (Active == null) return;
                break;

            case JobKind.Raid:
                Fight(gm, me);
                if (Active == null) return;
                break;
        }
        if (limit > 0f && clock > limit) End(gm, false, job.kind == JobKind.Chase ? "THEY GOT AWAY" : "TOO LATE");
    }

    void Finish(Spot s)
    {
        s.gone = true;
        doneCount++;
        FX.Flash(Here(s.at) + Vector3.up * 2f, new Color(0.4f, 1f, 0.7f), 3f, 0.4f);
        SFX.Ui(SFX.Id.Confirm, 0.8f, 0.95f + doneCount * 0.07f);
        if (Active.job.kind == JobKind.Gather) s.body.gameObject.SetActive(false);
    }

    // ── With friends ─────────────────────────────────────────────────────────

    const float Again = 2f, Silence = 8f, ComeAlong = 1500f;
    int lead = -1;               // the friend whose job this is; -1, it's mine
    bool assisted;
    float heardAt, sinceT, tellT;
    int told = -1;               // what was last said, so a change goes out at once
    long notAgain = -1;          // the friend's job this pilot walked away from

    public static bool Together(JobKind k) => k == JobKind.Gather || k == JobKind.Repair || k == JobKind.Raid;
    public bool Raiding => Active != null && lead < 0 && Active.job.kind == JobKind.Raid;
    static long JobOf(int who, int index) => who * 100L + index;
    string What(int index) => "J" + def.name + ":" + index;

    int Done { get { int bits = 0; for (int i = 0; i < spots.Count && i < 31; i++) if (spots[i].gone) bits |= 1 << i; return bits; } }

    void Say(int index, int state)
    {
        Crew.Say(new JobNews { from = Crew.Me, zone = def.name, index = index, state = state, tally = doneCount, done = Done }.Write());
    }

    void Tell()
    {
        if (Active == null) return;
        if (lead >= 0)
        {
            if (Time.unscaledTime - heardAt > Silence) End(GameManager.Instance, false, "YOUR FRIEND HAS GONE");
            return;
        }
        if (!Together(Active.job.kind)) return;
        tellT -= Time.unscaledDeltaTime;
        if (tellT > 0f && told == doneCount) return;
        tellT = Again;
        told = doneCount;
        Say(Active.index, ContractNews.Flying);
    }

    // News of a friend's job on this world.
    public void Hear(GameManager gm, JobNews n)
    {
        if (n == null || n.zone != def.name || n.index >= Offers.Count || gm.Scripted || gm.Focus == null) return;
        var o = Offers[n.index];
        if (!Together(o.job.kind)) return;
        bool mine = Active == o && lead == n.from;
        if (n.state != ContractNews.Flying)
        {
            if (notAgain == JobOf(n.from, n.index)) notAgain = -1;
            if (!mine) return;
            Catch(n);
            if (o.job.kind == JobKind.Raid && Crew.HitAt > sinceT) assisted = true;
            if (n.state == ContractNews.Paid && assisted) End(gm, true, "");
            else End(gm, false, n.state == ContractNews.Paid ? Crew.Pilot(n.from) + " FINISHED THE JOB" : Crew.Pilot(n.from) + " DROPPED THE JOB");
            return;
        }
        if (!mine)
        {
            if (Active != null || notAgain == JobOf(n.from, n.index) || !o.placed) return;
            if (Flat(Here(o.at) - gm.Focus.position) > ComeAlong + o.town.Radius) return;
            Take(gm, o);
            lead = n.from;
            sinceT = Time.time;
            gm.AnnounceMsg("HELPING " + Crew.Pilot(lead) + " — " + o.job.title);
        }
        heardAt = Time.unscaledTime;
        Catch(n);
    }

    void Catch(JobNews n)
    {
        if (Active.job.kind == JobKind.Raid) { doneCount = Mathf.Min(n.tally, Active.job.count); return; }
        for (int i = 0; i < spots.Count && i < 31; i++) if (!spots[i].gone && (n.done & 1 << i) != 0) Finish(spots[i]);
    }

    // A friend did one of the things my job needs.
    public void Helped(GameManager gm, string what, int spot)
    {
        if (Active == null || lead >= 0 || what != What(Active.index) || spot < 0 || spot >= spots.Count || spots[spot].gone || !Together(Active.job.kind)) return;
        Finish(spots[spot]); // the next Work sees whether that was the last
    }

    static float Flat(Vector3 d) => new Vector2(d.x, d.z).magnitude;

    // The passenger: trots along behind, or rides pillion.
    void Tag(GameManager gm, Vector3 me, bool walking, float dt)
    {
        if (guest.gameObject.activeSelf != walking) { guest.gameObject.SetActive(walking); guest.position = me; }
        if (!walking) return;
        var act = FigureRig.Act.Stand;
        float going = 0f;
        if (gm.Foot.Riding)
        {
            guest.position = gm.Foot.Pillion;
            guest.rotation = gm.Foot.Facing;
            act = FigureRig.Act.Ride;
        }
        else
        {
            guest.position = world.Nearest(guest.position, me);
            Vector3 to = me - guest.position; to.y = 0f;
            if (to.magnitude > 60f) guest.position = me - to.normalized * 3f;
            if (to.magnitude > 2.2f)
            {
                float speed = Mathf.Min(11f, to.magnitude * 2f);
                guest.position += to.normalized * speed * dt;
                going = speed;
                guest.rotation = Quaternion.LookRotation(to);
            }
            var p = guest.position;
            p.y = Mathf.Abs(me.y - p.y) < 3f ? Mathf.Max(world.Center.y + world.HeightAt(p), me.y - 1f) : world.Center.y + world.HeightAt(p);
            guest.position = p;
        }
        guestSuit.Tick(act, going, dt);
    }

    // The runaway keeps to the low ground, quicker when you're on their tail.
    void Run(GameManager gm, Vector3 me, bool walking, float dt)
    {
        rider.position = Here(rider.position);
        while (trail.Count < 3)
        {
            Vector3 last = trail[trail.Count - 1];
            trail.Add(Onward(last, ref trailYaw, 150f));
        }
        Vector3 to = Here(trail[1]) - rider.position; to.y = 0f;
        if (to.magnitude < 14f) trail.RemoveAt(0);
        float gap = Flat(rider.position - me);
        // A head start, then a pace a good rider can just beat.
        float speed = clock < 4f ? 14f : Mathf.Lerp(38f, 30f, Mathf.InverseLerp(40f, 300f, gap));
        reeling -= dt;
        if (reeling > 0f) speed *= 0.55f;
        rider.rotation = Quaternion.RotateTowards(rider.rotation, Quaternion.LookRotation(to.sqrMagnitude > 0.1f ? to : Vector3.forward), dt * 95f);
        Vector3 p = rider.position + rider.forward * speed * dt;
        p.y = Mathf.Lerp(rider.position.y, world.Center.y + world.HeightAt(p) + 0.4f, 1f - Mathf.Exp(-dt * 12f));
        p.y = Mathf.Max(p.y, world.Center.y + world.HeightAt(p) + 0.2f);
        rider.position = p;
        riderSuit.Tick(FigureRig.Act.Ride, 0f, dt);
        goal = p;
        caught = walking && gap < 16f ? caught + dt : Mathf.Max(0f, caught - dt * 0.3f);
        Work01 = Mathf.Clamp01(caught / 1.6f);
        if (caught >= 1.6f) End(gm, true, Active.job.done);
        else if (gap > 1300f) End(gm, false, "THEY GOT AWAY");
    }

    float reeling;
    // Stunned from behind, a runaway wobbles and slows.
    public bool Hit(Vector3 from, Vector3 dir, float reach)
    {
        if (rider == null) return false;
        Vector3 to = rider.position + Vector3.up * 0.9f - from;
        float along = Vector3.Dot(to, dir);
        if (along < 0f || along > reach || (to - dir * along).magnitude > 1.2f + along * 0.012f) return false;
        reeling = 1.4f;
        FX.Impact(rider.position + Vector3.up, new Color(0.45f, 0.8f, 1f));
        return true;
    }

    // Raiders wait until the pilot is in the air; nobody is shot at on foot.
    void Fight(GameManager gm, Vector3 me)
    {
        if (gm.Foot != null || gm.PlayerShip == null) return;
        if (lead >= 0)
        {
            // Their raiders fly here as avatars: point at the nearest.
            float least = float.MaxValue;
            goal = world.Center + new Vector3(Active.town.Home.x, Active.town.Ground + 180f, Active.town.Home.y);
            foreach (var s in gm.Ships)
            {
                if (s == null || s.faction != Faction.Enemy || (s.transform.position - me).sqrMagnitude >= least) continue;
                least = (s.transform.position - me).sqrMagnitude;
                goal = s.transform.position;
            }
            return;
        }
        for (int i = raiders.Count - 1; i >= 0; i--)
            if (raiders[i] == null || !gm.Ships.Contains(raiders[i])) { raiders.RemoveAt(i); doneCount++; }
        if (doneCount >= Active.job.count) { End(gm, true, Active.job.done); return; }
        raidT -= Time.deltaTime;
        Vector3 c = Here(goal);
        if (spawned < Active.job.count && raiders.Count < 2 && raidT <= 0f && Flat(c - me) < 1500f && me.y - world.Center.y - world.HeightAt(me) > 25f)
        {
            raidT = 2.5f;
            Vector3 at = c + Quaternion.Euler(0f, spawned * 137f, 0f) * Vector3.forward * 420f;
            raiders.Add(gm.SpawnMissionShip(gm.RaiderBlueprint(), Faction.Enemy, at, Quaternion.LookRotation(me - at), ""));
            spawned++;
        }
        if (raiders.Count > 0) goal = raiders[0].transform.position;
    }

    void End(GameManager gm, bool won, string note)
    {
        var o = Active;
        if (Crew.On && lead < 0 && Together(o.job.kind)) Say(o.index, won ? ContractNews.Paid : ContractNews.Dropped);
        lead = told = -1;
        assisted = false;
        Active = null;
        foreach (var s in spots) if (s.body != null) Destroy(s.body.gameObject);
        spots.Clear();
        if (rider != null) Destroy(rider.gameObject);
        if (guest != null) Destroy(guest.gameObject);
        rider = guest = null;
        if (!won) foreach (var r in raiders) if (r != null) { gm.Ships.Remove(r); Destroy(r.gameObject); }
        raiders.Clear();
        hasGoal = false;
        Work01 = 0f;
        if (won)
        {
            bool first = !o.Done;
            gm.OnLevelUp(Progression.OnJob(first ? o.job.Xp : 0, first ? o.job.Pay : o.job.PayAgain));
            Campaign.SetFlag(JobBook.Flag(def.name, o.index));
            if (gm.Focus != null) Gather.Take(Loot.Thanks(def.weather), gm.Focus.position + Vector3.up * 2f);
            int left = Offers.Count - DoneCount;
            gm.AnnounceMsg("JOB DONE   +" + (first ? o.job.Pay : o.job.PayAgain) + " CREDITS");
            if (first && left == 0)
            {
                gm.OnLevelUp(Progression.OnJob(0, JobBook.WorldBonus));
                gm.AnnounceMsg("EVERY JOB ON " + def.name.ToUpper() + " DONE   +" + (o.job.Pay + JobBook.WorldBonus) + " CREDITS");
            }
            Progression.Flush();
            Quote(gm, o.job.who, o.job.done);
            SFX.Ui(SFX.Id.Fanfare, 0.6f, 1.19f);
        }
        else
        {
            gm.AnnounceMsg(note);
            SFX.Ui(SFX.Id.Hurt, 0.5f, 0.8f);
        }
        RefreshTally();
        textT = 0f;
    }

    // Said to you wherever you are, in the ship or out of it.
    public string Speaker = "", Said = "";
    public float SaidT;
    void Quote(GameManager gm, string who, string line) { Speaker = who; Said = line; SaidT = 7f; }

    public int DoneCount { get { int n = 0; foreach (var o in Offers) if (o.Done) n++; return n; } }

    void RefreshTally() { Tally = def.name.ToUpper() + " JOBS  " + DoneCount + " / " + Offers.Count; }

    // ── For the HUD, the radar and the map ───────────────────────────────────

    public bool Target(out Vector3 at)
    {
        at = hasGoal ? Here(goal) : Vector3.zero;
        return Active != null && hasGoal;
    }

    void Update() { if (SaidT > 0f) SaidT -= Time.deltaTime; }

    void RefreshText(Vector3 me)
    {
        if (Near != null)
        {
            CardTitle = Near.job.title + (Near.Done ? "  (AGAIN)" : "");
            CardBrief = Near.job.brief;
            CardPay = Near.job.who + "   ·   PAYS " + (Near.Done ? Near.job.PayAgain : Near.job.Pay);
        }
        if (Active == null) { Title = Task = Clock = Range = ""; return; }
        var j = Active.job;
        Title = j.title;
        int need = j.kind == JobKind.Raid ? j.count : spots.Count;
        switch (j.kind)
        {
            case JobKind.Courier: Task = "Take " + j.thing + " to " + destination.Name; break;
            case JobKind.Fare:    Task = "Get your passenger to " + destination.Name; break;
            case JobKind.Race:    Task = doneCount == 0 ? "Ride out to the first light" : "Ride through the lights  " + doneCount + " / " + need; break;
            case JobKind.Gather:  Task = "Find each " + j.thing + "  " + doneCount + " / " + need; break;
            case JobKind.Repair:  Task = "Stand by each " + j.thing + "  " + doneCount + " / " + need; break;
            case JobKind.Chase:   Task = "Catch the runaway: get close, stay close"; break;
            default:
                bool foot = GameManager.Instance != null && GameManager.Instance.Foot != null;
                Task = foot ? "Get back to your ship and take off" : "Clear the sky over " + Active.town.Name + "  " + doneCount + " / " + need;
                break;
        }
        float left = limit - clock;
        Clock = limit <= 0f ? "" : ((int)left / 60) + ":" + ((int)left % 60).ToString("00");
        Range = hasGoal ? GameManager.SurfaceDistance((Here(goal) - me).magnitude) : "";
    }
    public bool Hurry => limit > 0f && limit - clock < 15f;
}
