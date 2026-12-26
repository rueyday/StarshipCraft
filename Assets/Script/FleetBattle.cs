using System.Collections.Generic;
using UnityEngine;

// The battles between the worlds. In free flight, some way into a sortie, a
// Legion warship turns up with one of the Free Reach's own holding her off:
// fly out, strip her, blow the reactor. The defender loses hull for as long as
// the Legion's turrets live, so silencing guns buys her time. Each win brings
// something bigger, up to a battleship, sooner for a pilot of higher level.
//
// A crew shares one free-flight battle: whoever started it runs it (Mine),
// counting the damage and firing the turrets, and tells the rest once a second and
// whenever something changes. If the runner falls silent (left, went down to a
// world, took a contract) the next pilot out there picks it up where it was.
//
// Missions own the sky while they run. A story mission stages its own pair through
// Stage (Campaign.TickCapital): the same card, guns and repairs, but its friendly
// ship is never lost, nobody else is called in, and none of it is told to a crew.
public static class FleetBattle
{
    public static Warship Enemy { get; private set; }
    public static Warship Friend { get; private set; }
    public static bool On => Enemy != null && !Enemy.Broken && !Enemy.Shut;
    // To be seen from where the pilot is: space sleeps while they are inside a world.
    public static bool Here => On && Enemy.gameObject.activeInHierarchy;
    public static string Goal => goal;
    public static bool Near { get; private set; }
    public static float Hull { get; private set; }  // the defender's, 0..1

    public const float FirstWait = 40f, NextWait = 240f, Engage = 1100f, Lose = 2600f;
    const float Alongside = 170f, MendEvery = 3f;
    static float wait = FirstWait, after, mend;
    static bool lostFriend, manned, told;
    static bool helped;        // this pilot has hit her, so is paid
    static float[] kept;       // a story ship's damage, for a pilot who comes back in a new hull
    static string keptOf = "";
    static string goal = "", head = "", friendLine = "", range = "";
    static readonly string[] Legion = { "OBEDIENCE", "VERDICT", "IRON CENSUS", "LAST ORDER", "SILENT MAJORITY", "TITHE" };
    static readonly string[] Free = { "RESOLUTE", "LONG WAY HOME", "SECOND CHANCE", "OPEN HAND", "KITTIWAKE" };

    // ── Shared with friends ──────────────────────────────────────────────────

    const float Every = 1f, Soonest = 0.15f, Silence = 4f;
    static int battle, term, owner, last, legion, free; // `last`: the newest battle seen through to its end
    static float saidT, heardAt;
    static bool changed;
    static BattleNews news;             // heard, not yet looked at
    static float[] owed = new float[0]; // my hits, on their way to the runner
    static bool owes;

    // This machine decides what happens in the battle.
    public static bool Mine => !Crew.On || owner == Crew.Me || GameManager.Instance.Scripted; // a mission is each pilot's own

    // Another crew's numbers mean nothing in this one.
    public static void Fresh()
    {
        Clear();
        battle = term = owner = last = 0;
        news = null;
    }

    public static void Hear(BattleNews n)
    {
        if (n == null || news != null && !BattleNews.Beats(n.battle, n.term, n.from, news.battle, news.term, news.from)) return;
        news = n;
    }

    // A pilot's bolt found a part that can be hurt.
    public static void Hit(Warship w, Warship.Part p, float worth)
    {
        if (w != Enemy) return;
        helped = true;
        if (Mine) { changed = true; return; }
        owed[w.Parts.IndexOf(p)] += worth;
        owes = true;
    }

    // The same, from a friend: "part,tenths;part,tenths".
    public static void Hurt(int which, string hits)
    {
        if (which != battle || told || !Mine || !On || GameManager.Instance.Surface != null) return;
        foreach (string one in hits.Split(';'))
        {
            string[] h = one.Split(',');
            int part, worth;
            if (h.Length != 2 || !int.TryParse(h[0], out part) || !int.TryParse(h[1], out worth) || part < 0 || part >= Enemy.Parts.Count || worth <= 0) continue;
            changed = true;
            var p = Enemy.Parts[part];
            if (Enemy.Wound(p, Mathf.Min(worth, 1200) * 0.1f)) Enemy.Lose(p);
        }
    }

    static void Share(GameManager gm)
    {
        float dt = Time.unscaledDeltaTime;
        if (news != null) { var n = news; news = null; Follow(gm, n); }
        if (Enemy == null) return;
        saidT += dt;
        if (!Mine && !Enemy.Broken && Time.unscaledTime - heardAt > (Crew.Here(owner) ? Silence : 0f) + Crew.Place)
        {
            term++;
            owner = Crew.Me;
            changed = true;
        }
        if (Mine)
        {
            if (saidT < (changed ? Soonest : Every)) return;
            saidT = 0f;
            changed = false;
            Crew.Say(Now().Write());
        }
        else if (owes && saidT > Soonest)
        {
            saidT = 0f;
            owes = false;
            var sb = new System.Text.StringBuilder("WH|").Append(Crew.Me).Append("|P").Append(owner).Append('|').Append(battle).Append('|');
            for (int i = 0; i < owed.Length; i++)
            {
                if (owed[i] <= 0f) continue;
                if (sb[sb.Length - 1] != '|') sb.Append(';');
                sb.Append(i).Append(',').Append(Mathf.CeilToInt(owed[i] * 10f));
                owed[i] = 0f;
            }
            Crew.Say(sb.ToString());
        }
    }

    static BattleNews Now()
    {
        Vector3 at = Enemy.transform.position;
        var n = new BattleNews
        {
            from = Crew.Me, battle = battle, term = term, size = Enemy.Class, legion = legion, free = free, x = at.x, y = at.y, z = at.z,
            heading = Enemy.transform.eulerAngles.y, hull = Hull, over = Enemy.Broken, hp = new int[Enemy.Parts.Count],
        };
        for (int i = 0; i < n.hp.Length; i++) n.hp[i] = Mathf.CeilToInt(Mathf.Max(0f, Enemy.Parts[i].hp) * 10f);
        return n;
    }

    // Make this sky what the runner says it is.
    static void Follow(GameManager gm, BattleNews n)
    {
        if (n.battle <= last && (Enemy == null || n.battle != battle)) return; // over and done with
        bool same = Enemy != null && n.battle == battle;
        if (Enemy != null && !BattleNews.Beats(n.battle, n.term, n.from, battle, term, owner)) return;
        if (!same)
        {
            Clear();
            if (n.over) { last = n.battle; return; } // came too late to see it
            Sight(gm, n.size, new Vector3(n.x, n.y, n.z), n.heading, n.legion % Legion.Length, n.free % Free.Length);
            gm.AnnounceMsg("A FLEET BATTLE IS ON — " + Friend.Called + " NEEDS HELP");
        }
        battle = n.battle;
        term = n.term;
        owner = n.from;
        heardAt = Time.unscaledTime;
        if (n.hp.Length != Enemy.Parts.Count) return;
        Hull = n.hull;
        for (int i = 0; i < n.hp.Length; i++)
        {
            var p = Enemy.Parts[i];
            if (p.Dead || Enemy.Broken) continue;
            if (n.hp[i] > 0) p.hp = Mathf.Min(p.max, n.hp[i] * 0.1f);
            else if (n.over && p.kind != Warship.Kind.Reactor) Enemy.Darken(p); // went with her: nobody's kill
            else if (same) { p.hp = 0f; Enemy.Lose(p); }
            else Enemy.Darken(p);
        }
        if (!same && Hull <= 0f) { lostFriend = true; Friend.BreakUp(); }
        Words(gm);
    }

    static int Wins { get { return PlayerPrefs.GetInt("fleet_wins", 0); } set { PlayerPrefs.SetInt("fleet_wins", value); } }

    public static void ForgetWins() => PlayerPrefs.DeleteKey("fleet_wins"); // a new pilot starts with frigates again

    public static int ClassFor(int level, int wins) => Mathf.Clamp((level >= 9 ? 2 : level >= 5 ? 1 : 0) + (wins >= 6 ? 2 : wins >= 2 ? 1 : 0), 0, 2);
    public static int Score(int size) => size == 0 ? 1500 : size == 1 ? 3000 : 6000;
    // Seconds the defender lasts if nobody touches the turrets.
    public static float Stand(int size) => size == 0 ? 420f : size == 1 ? 480f : 600f;

    // Clear of the carrier, the worlds, the gates and the fields, and near
    // enough that the flight there is part of the fun.
    public static Vector3 Site(GameManager gm, Vector3 home, System.Random rng)
    {
        Vector3 best = home + new Vector3(-2600f, 500f, -1200f);
        for (int i = 0; i < 60; i++)
        {
            float a = (float)rng.NextDouble() * Mathf.PI * 2f, d = 2000f + 900f * (float)rng.NextDouble();
            Vector3 p = home + new Vector3(Mathf.Cos(a) * d, -150f + 700f * (float)rng.NextDouble(), Mathf.Sin(a) * d);
            if (gm.OpenSky(p, 900f)) return p;
        }
        return best;
    }

    public static void Clear()
    {
        Warship.Clear();
        Enemy = Friend = null;
        wait = FirstWait;
        after = 0f;
        told = helped = owes = false;
        Release();
    }

    // A new mission: whatever was shot off the last one's ship is whole again.
    public static void Forget() { kept = null; keptOf = ""; }

    static void Release()
    {
        if (manned && GameManager.Instance != null) GameManager.Instance.ClearPopulationOverride();
        manned = Near = false;
    }

    public static void Begin(GameManager gm, int size, Vector3 at, float heading)
    {
        Sight(gm, size, at, heading, Random.Range(0, Legion.Length), Random.Range(0, Free.Length));
        battle = BattleNews.Next(Mathf.Max(battle, last), Crew.Me);
        term = 1;
        owner = Crew.Me;
        changed = true;
        gm.AnnounceMsg("LEGION " + Warship.Classes[size] + " SIGHTED — " + Friend.Called + " IS HOLDING HER");
        SFX.Ui(SFX.Id.Radio, 0.8f);
    }

    static void Sight(GameManager gm, int size, Vector3 at, float heading, int legionName, int freeName)
    {
        legion = legionName;
        free = freeName;
        Pair(gm.Space, Legion[legion], size, Free[free], Mathf.Max(0, size - 1), at, heading, Tough(size));
        Words(gm);
    }

    static void Pair(Transform root, string enemy, int size, string friend, int ours, Vector3 at, float heading, float tough)
    {
        Warship.Clear();
        var face = Quaternion.Euler(0f, heading, 0f);
        Enemy = Warship.Create(root, enemy, size, Faction.Enemy, at, face, tough);
        owed = new float[Enemy.Parts.Count];
        // Abreast of her, a little below, going the same way.
        Friend = Warship.Create(root, friend, ours, Faction.Ally, at + face * Abeam(size), face * Quaternion.Euler(0f, -4f, 0f));
        Enemy.Foe = Friend;
        Friend.Foe = Enemy;
        Hull = 1f;
        lostFriend = helped = owes = false;
    }

    // How much more a free-flight ship takes than her class does as drawn; her guns
    // are quicker and straighter with it (Warship.Aim). The
    // story's own are always 1, which is what Bite allows for.
    static float Tough(int size) => size == 0 ? 1f : size == 1 ? 1.25f : 2.4f;

    public static Vector3 Abeam(int size) => new Vector3(330f + 90f * size, -50f, -40f);

    // ── In a story mission ───────────────────────────────────────────────────

    // What one hit on her counts for. The story lends a small gun Mab's breaching
    // rounds, as it does on a rig: any ship can finish, a better one sooner.
    public static float Bite(float worth) => told || Boarding.Fighting ? Mathf.Max(worth, 4f) : worth;

    public static bool Staged(string name) => told && Enemy != null && Enemy.Called == name;

    // Both ships, in this zone, with the damage she had if the pilot was here before.
    public static void Stage(GameManager gm, string enemy, int size, string friend, int ours, Vector3 at, float heading)
    {
        var world = gm.Surface;
        Pair(world != null ? world.transform : gm.Space, enemy, size, friend, ours, at, heading, 1f);
        if (world != null) { world.Track(Enemy.transform); world.Track(Friend.transform); }
        if (keptOf == enemy) Enemy.Restore(kept);
        else { keptOf = enemy; kept = new float[Enemy.Parts.Count]; }
        told = true;
        Near = false;
        Words(gm);
    }

    // High enough to hang over the ground under both hulls, below the clouds.
    public static Vector3 Hover(SurfaceWorld world, Vector3 offset, int size, float heading)
    {
        Vector3 at = world.Center + offset, side = Quaternion.Euler(0f, heading, 0f) * Abeam(size), along = Quaternion.Euler(0f, heading, 0f) * Vector3.forward;
        float top = 0f;
        for (int i = -4; i <= 4; i++)
            for (int k = 0; k < 2; k++) top = Mathf.Max(top, world.FloorAt(at + along * (i * 50f) + side * k));
        at.y = world.Center.y + Mathf.Min(top + 170f, SurfaceWorld.CloudTop - 200f);
        return at;
    }

    static void TickTold(GameManager gm, Ship me)
    {
        if (!Here) { Near = false; return; }
        bool was = Near;
        Near = (me.transform.position - Enemy.transform.position).sqrMagnitude < (was ? Lose * Lose : Engage * Engage);
        if (Near && !was) SFX.Ui(SFX.Id.Klaxon, 0.7f);
        if (Near) Mend(gm, me, Time.deltaTime);
    }

    // ── Free flight ──────────────────────────────────────────────────────────

    // Once a frame while flying (GameManager.Update).
    public static void Tick(GameManager gm)
    {
        if (gm.Scripted != told) { if (Enemy != null || manned) Clear(); told = false; news = null; return; }
        var me = gm.PlayerShip;
        if (told) { news = null; if (me != null && me.Body != null) TickTold(gm, me); return; }
        if (gm.Surface != null) { if (manned) Release(); return; } // the sky waits
        if (me == null || me.Body == null) return;
        float dt = Time.deltaTime;
        if (Crew.On) Share(gm);

        if (Enemy == null)
        {
            if (me.Invulnerable || Crew.Place > 0) return; // still parked, or a friend's to start
            wait -= dt;
            if (wait <= 0f)
            {
                var rng = new System.Random(System.Environment.TickCount);
                Begin(gm, ClassFor(Progression.Level, Wins), Site(gm, gm.Home, rng), rng.Next(360));
            }
            return;
        }

        float far = (me.transform.position - Enemy.transform.position).magnitude;
        if (Enemy.Broken)
        {
            last = battle;
            after += dt;
            if (after > 8f && manned) Release();
            // The wreck stays while anyone is there to look at it.
            if (after > 90f && far > 1500f || after > 300f && far > 700f) { Warship.Clear(); Enemy = Friend = null; wait = NextWait; after = 0f; }
            return;
        }

        if (!Near && far < Engage)
        {
            Near = true;
            if (!manned)
            {
                manned = true;
                bool rookie = Progression.Level < 3;
                gm.SetPopulationOverride(rookie ? 0 : 1 + Enemy.Class, Crew.On ? 0 : 2 + Enemy.Class, 4, false); // friends are the wing
            }
            SFX.Ui(SFX.Id.Klaxon, 0.7f);
            gm.AnnounceMsg("ALL SHIPS, WEAPONS FREE — KILL HER SHIELD GENERATORS");
        }
        else if (Near && far > Lose) Release();

        if (Near) Mend(gm, me, dt);

        // The duel only counts while a pilot is in it.
        if (Friend != null && !Friend.Broken)
        {
            float guns = Enemy.Total(Warship.Kind.Turret) > 0 ? Enemy.Up(Warship.Kind.Turret) / (float)Enemy.Total(Warship.Kind.Turret) : 0f;
            if (Mine && (Near || Crew.Anyone(Enemy.transform.position, Lose))) Hull = Mathf.Max(0f, Hull - dt * guns / Stand(Enemy.Class));
            if (Hull <= 0f && !lostFriend)
            {
                lostFriend = true;
                gm.AnnounceMsg(Friend.Called + " IS LOST — FINISH IT");
                Friend.BreakUp();
            }
        }
    }

    // The friendly ship patches the pilot up: a block at a time alongside her,
    // or one engine, wherever they are, when they are left without any.
    static void Mend(GameManager gm, Ship me, float dt)
    {
        if (Friend == null || Friend.Broken) return;
        bool adrift = gm.PlayerStranded;
        Vector3 off = Friend.transform.InverseTransformPoint(me.transform.position);
        off.z -= Mathf.Clamp(off.z, -200f, 200f);
        bool beside = off.magnitude * Friend.transform.localScale.x < Alongside;
        if (!adrift && !beside) { mend = MendEvery; return; }
        mend -= dt;
        if (mend > 0f) return;
        mend = MendEvery;
        gm.PatchHull();
    }

    // A part went (Warship.Lose): pay for it, say what it changes.
    public static void PartLost(Warship w, Warship.Part p)
    {
        var gm = GameManager.Instance;
        if (w != Enemy || gm == null) return;
        int left = w.Up(p.kind);
        System.Action<int> pay = worth => { if (helped) gm.Bounty(p.Middle, Vector3.zero, worth); };
        switch (p.kind)
        {
            case Warship.Kind.Shield:
                pay(700);
                gm.AnnounceMsg(left > 0 ? "GENERATOR DOWN — " + left + " TO GO" : "SHIELDS DOWN — HIT THE REACTOR ON HER BACK");
                break;
            case Warship.Kind.Turret:
                pay(300);
                if (left == 0) gm.AnnounceMsg("HER GUNS ARE SILENT");
                break;
            case Warship.Kind.Engine:
                pay(300);
                if (left == 0) gm.AnnounceMsg("ENGINES OUT — HER GUNS ARE ON RESERVE POWER");
                break;
            default:
                if (told)
                {
                    pay(3000);
                    gm.AnnounceMsg(w.Called + " IS BREAKING UP — GET CLEAR");
                    Campaign.Instance.CapitalDown();
                    break;
                }
                bool saved = Friend != null && !Friend.Broken;
                pay(saved ? Score(w.Class) : Score(w.Class) / 2);
                if (helped) Wins = Wins + 1;
                after = 0f;
                gm.AnnounceMsg(saved ? w.Called + " IS BREAKING UP — " + Friend.Called + " SENDS THANKS" : w.Called + " IS BREAKING UP — GET CLEAR");
                break;
        }
        Words(gm);
    }

    // ── On the glass ─────────────────────────────────────────────────────────

    // Ten times a second, from RefreshHudText: OnGUI only draws these.
    public static void Words(GameManager gm)
    {
        if (told && Enemy != null) for (int i = 0; i < kept.Length; i++) kept[i] = Enemy.Parts[i].hp;
        if (!On) return;
        head = "LEGION " + Warship.Classes[Enemy.Class] + "  " + Enemy.Called;
        int s = Enemy.Up(Warship.Kind.Shield);
        goal = s > 0 ? "Destroy the shield generators  " + (Enemy.Total(Warship.Kind.Shield) - s) + "/" + Enemy.Total(Warship.Kind.Shield)
                     : "Destroy the reactor on her back";
        friendLine = Friend == null ? "" : Friend.Broken ? Friend.Called + "  LOST" : Friend.Called + "  " + (told ? "" : Mathf.CeilToInt(Hull * 100f) + "%  ·  ") + "fly close for repairs";
        if (gm.PlayerShip != null) range = "LEGION WARSHIP  " + Units.Distance((Enemy.transform.position - gm.PlayerShip.transform.position).magnitude, true);
    }

    public static bool Marker(out Vector3 at)
    {
        at = On ? Enemy.transform.position : Vector3.zero;
        return On;
    }

    public static void Draw(float sw, float sh, float ui, Camera cam, System.Action<Rect> panel, System.Action<Vector3, string, Color, float> label)
    {
        if (!Here) return;
        if (!Near)
        {
            if (!told) label(Enemy.transform.position, range, HudSkin.Warn, 10f);
            return;
        }
        // Her card, top middle: name, what to do, reactor or shields, the ally.
        float w = 380f, x = sw / 2f - w / 2f, y = 10f;
        panel(new Rect(x, y, w, 104f));
        HudSkin.Heading.alignment = TextAnchor.UpperCenter;
        GUI.Label(new Rect(x, y + 5f, w, 22f), head, HudSkin.Heading);
        HudSkin.Heading.alignment = TextAnchor.UpperLeft;
        HudSkin.Label.alignment = TextAnchor.UpperCenter;
        GUI.Label(new Rect(x, y + 27f, w, 22f), goal, HudSkin.Label);
        float left = 0f, all = 0f;
        bool shields = Enemy.Shielded;
        foreach (var p in Enemy.Parts)
            if (p.kind == (shields ? Warship.Kind.Shield : Warship.Kind.Reactor)) { left += Mathf.Max(0f, p.hp); all += p.max; }
        HudSkin.DrawBar(new Rect(x + 16f, y + 52f, w - 32f, 9f), all > 0f ? left / all : 0f, shields ? new Color(0.3f, 0.8f, 1f) : HudSkin.Amber);
        GUI.Label(new Rect(x, y + 64f, w, 22f), friendLine, HudSkin.Label);
        HudSkin.Label.alignment = TextAnchor.UpperLeft;
        HudSkin.DrawBar(new Rect(x + 16f, y + 89f, w - 32f, 6f), Hull, HudSkin.Good);

        Brackets(Enemy, sh, ui, cam);
    }

    // Brackets on what can be hurt now; turrets only from close to.
    public static void Brackets(Warship ship, float sh, float ui, Camera cam)
    {
        foreach (var p in ship.Parts)
        {
            if (!ship.Open(p)) continue;
            bool main = p.kind == Warship.Kind.Shield || p.kind == Warship.Kind.Reactor;
            Vector3 at = cam.WorldToScreenPoint(p.Middle);
            if (at.z < 5f || !main && at.z > 420f) continue;
            float r = Mathf.Clamp(11f * ship.transform.localScale.x / at.z * cam.pixelHeight / (2f * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad)) / ui, main ? 13f : 9f, 120f);
            float px = at.x / ui, py = sh - at.y / ui;
            Color c = p.kind == Warship.Kind.Shield ? new Color(0.35f, 0.85f, 1f, 0.95f) : p.kind == Warship.Kind.Reactor ? new Color(1f, 0.7f, 0.25f, 0.95f) : new Color(1f, 0.4f, 0.3f, 0.6f);
            GameManager.Corners(px, py, r, c);
            if (p.Left01 < 1f) HudSkin.DrawBar(new Rect(px - 22f, py + r + 5f, 44f, 5f), p.Left01, c);
        }
    }
}
