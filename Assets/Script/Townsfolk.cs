using System.Collections.Generic;
using UnityEngine;

// Who is out on the street. One crowd per world, GTA style: a fixed handful of
// walkers kept near the player, handed on from corner to corner, so a town
// looks busy wherever you stand and costs the same everywhere. The silenced
// worlds get no crowd at all (SurfaceWorld.Open): nobody home is the point.
public class Townsfolk : MonoBehaviour
{
    public class Person
    {
        public Figure.Look look;
        public int palette;
        public Transform t;
        internal FigureRig rig;
        internal Settlement town;
        internal Vector3 at, goal;     // metres from the town's middle
        internal float yaw, pace, owed, wait, busy, scared;
        internal bool chatty;
        internal int line;
    }

    const float Near = 18f, Far = 125f, Lose = 175f; // where they turn up, where they're let go
    const float Ceiling = 170f;                     // from higher than this nobody can see them

    SurfaceWorld world;
    WeatherKind kind;
    Person[] people;
    readonly List<Settlement> close = new List<Settlement>();
    float lookT;
    int next;

    public int Out { get; private set; } // how many are on the street

    public static Townsfolk Create(SurfaceWorld world, WeatherKind kind)
    {
        var go = new GameObject("Townsfolk");
        go.transform.SetParent(world.transform, false);
        var f = go.AddComponent<Townsfolk>();
        f.world = world;
        f.kind = kind;
        f.people = new Person[Crowd];
        for (int i = 0; i < f.people.Length; i++)
        {
            var p = f.people[i] = new Person { look = LookFor(kind, i), palette = PaletteFor(i), line = i };
            p.rig = new FigureRig(p.look, p.palette, go.transform);
            p.t = p.rig.root;
            p.t.localScale = Vector3.one * (0.94f + 0.12f * ((i * 7) % 10) / 10f);
            p.t.gameObject.SetActive(false);
        }
        return f;
    }

    static int Crowd => Web.Active || TouchControls.Enabled ? 34 : 64;
    static int PaletteFor(int i) => (i * 5 + i / 6) % Figure.Palettes;

    // Sculpting the crowd is a tenth of a second: done a body at a time on the way down.
    public static System.Collections.IEnumerable Warm(WeatherKind kind)
    {
        for (int i = 0; i < Crowd; i++)
        {
            Figure.Get(LookFor(kind, i), PaletteFor(i));
            yield return null;
        }
    }

    // Each world has its own crowd: foundry droids, choir robes, farmhands.
    static Figure.Look LookFor(WeatherKind kind, int i)
    {
        int r = i % 10;
        switch (kind)
        {
            case WeatherKind.Dust:   return r < 3 ? Figure.Look.Robed : r < 5 ? Figure.Look.Droid : r < 7 ? Figure.Look.Settler : r < 9 ? Figure.Look.Tall : Figure.Look.Guard;
            case WeatherKind.Snow:   return r < 4 ? Figure.Look.Settler : r < 7 ? Figure.Look.Droid : r < 9 ? Figure.Look.Guard : Figure.Look.Tall;
            case WeatherKind.Aurora: return r < 5 ? Figure.Look.Robed : r < 9 ? Figure.Look.Tall : Figure.Look.Droid;
            default:                 return r < 6 ? Figure.Look.Settler : r < 7 ? Figure.Look.Tall : r < 8 ? Figure.Look.Robed : r < 9 ? Figure.Look.Droid : Figure.Look.Guard;
        }
    }

    void Update()
    {
        var gm = GameManager.Instance;
        if (gm == null || gm.Focus == null) return;
        Tick(gm.Focus.position, gm.Foot, Mathf.Min(Time.deltaTime, 0.05f));
    }

    public void Tick(Vector3 me, OnFoot foot, float dt)
    {
        lookT -= dt;
        if (lookT <= 0f)
        {
            lookT = 0.4f;
            close.Clear();
            foreach (var t in world.Towns)
            {
                Vector3 d = t.transform.position - me;
                float reach = t.Radius + Far;
                if (t.Raised && Mathf.Abs(d.y) < Ceiling && d.x * d.x + d.z * d.z < reach * reach) close.Add(t);
            }
        }

        // A few newcomers a frame, so arriving never costs a hitch.
        for (int i = 0; i < 4 && close.Count > 0; i++)
        {
            next = (next + 1) % people.Length;
            if (people[next].town == null) Appear(people[next], me);
        }

        Out = 0;
        for (int i = 0; i < people.Length; i++)
        {
            var p = people[i];
            if (p.town == null) continue;
            Vector3 off = p.t.position - me;
            if (!p.town.Raised || off.sqrMagnitude > Lose * Lose) { p.town = null; p.t.gameObject.SetActive(false); continue; }
            Out++;
            Live(p, off, foot, dt);
        }
    }

    void Appear(Person p, Vector3 me)
    {
        var town = close[Random.Range(0, close.Count)];
        for (int tries = 0; tries < 6; tries++)
        {
            Vector2 dir = Random.insideUnitCircle.normalized * Mathf.Lerp(Near, Far, Mathf.Pow(Random.value, 1.6f)); // thickest close by
            Vector3 at = me + new Vector3(dir.x, 0f, dir.y) - town.transform.position;
            at.y = 0f;
            if (!town.Walkable(at)) continue;
            // Not out of thin air in front of somebody standing in the street.
            var cam = Camera.main;
            if (cam != null && dir.magnitude < 70f && Vector3.Dot(cam.transform.forward, town.transform.position + at - cam.transform.position) > 0f) continue;
            p.town = town;
            p.at = p.goal = at;
            p.yaw = Random.value * 360f;
            p.pace = Random.Range(1.1f, 1.9f);
            p.wait = Random.Range(0f, 3f);
            p.busy = p.scared = 0f;
            p.t.gameObject.SetActive(true);
            Pose(p, FigureRig.Act.Stand, 0f, 0f, 0f);
            return;
        }
    }

    void Live(Person p, Vector3 off, OnFoot foot, float dt)
    {
        // Out of the way of anything big and fast.
        bool rushing = foot != null && foot.Riding && foot.Speed > 8f && off.sqrMagnitude < 14f * 14f;
        if (rushing && p.scared <= 0f)
        {
            p.scared = 2.5f;
            p.busy = p.wait = 0f;
            Head(p, new Vector3(off.x, 0f, off.z).normalized, 40f);
        }
        p.scared -= dt;

        var pose = FigureRig.Act.Stand;
        float going = 0f;
        if (p.busy > 0f) { p.busy -= dt; pose = FigureRig.Act.Talk; }
        else if (p.wait > 0f) { p.wait -= dt; if (p.chatty) pose = FigureRig.Act.Talk; }
        else
        {
            Vector3 to = p.goal - p.at;
            float speed = p.scared > 0f ? 5.5f : p.pace, step = speed * dt;
            if (to.magnitude <= step)
            {
                if (p.scared <= 0f && Random.value < 0.35f) { p.wait = Random.Range(2f, 7f); p.chatty = Random.value < 0.5f; }
                Head(p, Quaternion.Euler(0f, Random.Range(-70f, 70f), 0f) * Forward(p.yaw), Random.Range(12f, 45f));
            }
            else
            {
                p.at += to.normalized * step;
                going = speed;
                p.yaw = Mathf.MoveTowardsAngle(p.yaw, Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg, dt * (p.scared > 0f ? 420f : 170f));
            }
        }
        // Room for whoever is on foot.
        if (foot != null && !foot.Riding && off.x * off.x + off.z * off.z < 0.8f * 0.8f && Mathf.Abs(off.y) < 2f)
        {
            Vector3 aside = p.at + new Vector3(off.x, 0f, off.z).normalized * dt * 3f;
            if (p.town.Walkable(aside)) p.at = aside;
        }
        Pose(p, pose, going, dt, off.sqrMagnitude);
    }

    static Vector3 Forward(float yaw) => Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;

    // The furthest open point along `dir`, or whichever way does lead somewhere.
    void Head(Person p, Vector3 dir, float far)
    {
        p.goal = p.at;
        for (int turn = 0; turn < 8; turn++)
        {
            Vector3 d = Quaternion.Euler(0f, (turn % 2 == 0 ? 1f : -1f) * ((turn + 1) / 2) * 42f, 0f) * dir;
            float clear = 0f;
            while (clear < far && p.town.Walkable(p.at + d * (clear + 1.5f))) clear += 1.5f;
            if (clear < 4f) continue;
            p.goal = p.at + d * clear;
            return;
        }
    }

    void Pose(Person p, FigureRig.Act act, float speed, float dt, float far)
    {
        p.t.position = p.town.transform.position + p.at;
        p.t.rotation = Quaternion.Euler(0f, p.yaw, 0f);
        // Far off, every third frame is plenty.
        p.owed += dt;
        if (far > 55f * 55f && (Time.frameCount + p.line) % 3 != 0) return;
        p.rig.Tick(act, speed / p.t.localScale.y, p.owed);
        p.owed = 0f;
    }

    // Everybody out: away from `at`, screaming.
    public void Panic(Vector3 at, float radius)
    {
        foreach (var p in people)
        {
            if (p.town == null) continue;
            Vector3 off = p.t.position - at; off.y = 0f;
            if (off.magnitude > radius) continue;
            p.scared = 9f;
            p.busy = p.wait = 0f;
            Head(p, off.normalized, 60f);
        }
    }

    // ── Talking ──────────────────────────────────────────────────────────────

    public Person Closest(Vector3 from, float reach)
    {
        Person best = null;
        foreach (var p in people)
        {
            if (p.town == null || p.scared > 0f) continue;
            float d = (p.t.position - from).magnitude;
            if (d < reach) { reach = d; best = p; }
        }
        return best;
    }

    public string Talk(Person p, Vector3 from)
    {
        Vector3 to = from - p.t.position;
        p.yaw = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
        p.busy = 6f;
        var said = p.look == Figure.Look.Droid ? Droid : Lines(kind);
        return said[p.line++ % said.Length];
    }

    public static string Title(Figure.Look look, WeatherKind kind)
    {
        switch (look)
        {
            case Figure.Look.Droid: return "WORK DROID";
            case Figure.Look.Guard: return kind == WeatherKind.Snow ? "DOCK WARDEN" : "TOWN GUARD";
            case Figure.Look.Robed: return kind == WeatherKind.Aurora ? "CHORISTER" : "PILGRIM";
            case Figure.Look.Tall:  return "TRADER";
            default: return kind == WeatherKind.Dust ? "FOUNDRY HAND" : kind == WeatherKind.Snow ? "SHIPWRIGHT" : "FARMHAND";
        }
    }

    static readonly string[] Droid =
    {
        "Unit is on schedule. Unit is always on schedule.",
        "Your ship is leaking coolant. Statistically.",
        "I have carried this same crate for nine years. I am fond of it.",
        "Please do not park on the cargo lane.",
        "Query: is it true that space has no floor?",
    };

    public static string[] Lines(WeatherKind kind)
    {
        switch (kind)
        {
            case WeatherKind.Dust: return new[]
            {
                "Mind the storm. It took my neighbour's roof, and then it took my neighbour's other roof.",
                "Foundry's running three shifts. Somebody's buying a lot of armor plate.",
                "You flew the canyons to get here? On purpose?",
                "Water's dear, talk's cheap. Sit down.",
                "There are bones out in the flats bigger than your ship.",
                "Every bolt in that hull of yours, I bet I know who poured it.",
                "Follow the canyon and duck under the arches. The young ones race it.",
            };
            case WeatherKind.Snow: return new[]
            {
                "Ice is good this year. Only swallowed the one crane.",
                "We built half the fleet in these sheds. The half that still flies.",
                "Keep your engine warm or you'll be living here.",
                "Hear that groan? That's the glacier. Or lunch.",
                "Nice landing. I've seen worse. I've welded worse.",
                "The gate outside town hums before a storm. Nobody can tell me why.",
            };
            case WeatherKind.Aurora: return new[]
            {
                "Listen. The sky is in a minor key today.",
                "You are very loud, pilot. We forgive you.",
                "The spires do not hold the song up. The song holds up the spires.",
                "Once there was another world that sang back. It has been quiet for a long time.",
                "Walk softly on the crystal. It remembers.",
                "Do you hum when you fly? You should.",
            };
            default: return new[]
            {
                "Best harvest in years, if the raiders leave it be.",
                "That your ship? Looks like it was built out of blocks.",
                "Rain by noon. It's always rain by noon.",
                "My cousin went up in one of those. Sends postcards of nothing.",
                "Follow the river down the canyon. Prettiest flying there is.",
                "Don't scare the livestock with that jump pack.",
                "The city never sleeps. Us villagers do it for them.",
            };
        }
    }
}
