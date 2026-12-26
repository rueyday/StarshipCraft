using System.Collections.Generic;
using System.Text;
using UnityEngine;

// Play with friends, the Unity half of NetSession: sends what this pilot does
// and draws what the others do. Friends are avatar ships (Ship.Remote) that
// steer themselves from the last news; so are the NPCs somebody else runs.
//
// Whoever is first in a patch of sky runs its hostiles (Led), so friends can
// split up across worlds and each still has a fight. What comes down or gets
// dug up is shared, kept per world and replayed for whoever arrives later.
// The fleet battle (FleetBattle), guild contracts (Teamwork) and some of the work
// on the ground (Jobs) are flown together. Rocks, townsfolk, the police and
// salvage stay each pilot's own, and the story is for one.
public class Crew : MonoBehaviour
{
    public static Crew Instance { get; private set; }
    public static bool On => Instance != null && Instance.Session.Active && Instance.Session.LocalId >= 0;
    // Set while someone else's doing is being played out here: don't send it back.
    public static bool Applying { get; private set; }
    public static bool Replaying { get; private set; } // and it happened before we came: nobody is paid for that

    public static System.Func<INetTransport> NewTransport = () => new WebTransport();

    public NetSession Session { get; private set; } = new NetSession(new WebTransport());

    // What a pilot's state says besides where it is.
    public const int Untouchable = 1, Walking = 2, Stranded = 4, Busy = 8;

    class Npc
    {
        public NetSession.Remote r = new NetSession.Remote();
        public Faction side = Faction.Enemy;
        public Ship ship;
        public string shown;
    }

    class Mate
    {
        public Ship ship;
        public string shown;
        public Transform walker;
        public FigureRig rig;
        public GameObject bike;
        public string label = "", where = "";
    }

    readonly Dictionary<int, Mate> mates = new Dictionary<int, Mate>();
    readonly Dictionary<int, Npc> npcs = new Dictionary<int, Npc>();
    readonly Dictionary<int, int> hullSent = new Dictionary<int, int>();
    readonly Dictionary<string, List<string>> wrecks = new Dictionary<string, List<string>>(); // by world
    readonly List<int> gone = new List<int>();
    readonly float[] state = new float[10];
    float npcT, walkT, textT;
    int npcSeq, blocksSent = -1;
    double hullNext;
    bool was, led;
    SurfaceWorld replayed;
    const double Stale = 3.0;   // seconds without news
    const float Patch = 1800f;  // metres: this close, one of you runs the hostiles
    const int MostWrecks = 2000; // remembered per world: a capital and its towns are 700 pieces, and then the craters
    const int MostNpcs = 200;   // of everybody's together: far more than any sky holds
    const int MostShots = 90;   // drawn a frame; more than that is a backlog, and old news
    const int MostBolts = 300, MostMissiles = 48; // in the air at once before friends' stop being added

    void Awake() { Instance = this; }
    void OnDestroy() { Session.Shutdown(); }

    static double Now => Time.realtimeSinceStartupAsDouble;

    // ── From the menu ────────────────────────────────────────────────────────

    public string Code { get; private set; } = "";
    public string Status { get; private set; } = "";
    public string Heading { get; private set; } = "";
    public readonly List<string> Lines = new List<string>(); // who is flying, and where
    public int Count => Session.Active ? Session.Remotes.Count + 1 : 1;

    public void Host() { Begin(); Session.StartHost(); }
    public void Join(string code) { Begin(); Session.Join(code); }

    void Begin()
    {
        Leave();
        Session = new NetSession(NewTransport());
        FleetBattle.Fresh();
        Teamwork.Reset();
        Status = "";
    }

    public void Leave()
    {
        Session.Shutdown();
        Forget(GameManager.Instance);
        Code = Status = "";
        was = false;
    }

    void Forget(GameManager gm)
    {
        foreach (var m in mates.Values) Drop(gm, m);
        foreach (var n in npcs.Values) Scrap(gm, n.ship);
        mates.Clear();
        npcs.Clear();
        hullSent.Clear();
        wrecks.Clear();
        Lines.Clear();
        Teamwork.Reset();
        Heading = "";
        blocksSent = -1;
        led = false;
        replayed = null;
        if (gm != null) foreach (var s in gm.Ships) if (s != null) s.NetId = 0;
    }

    static void Scrap(GameManager gm, Ship s)
    {
        if (s == null) return;
        if (gm != null) gm.Ships.Remove(s);
        Destroy(s.gameObject);
    }

    static void Drop(GameManager gm, Mate m)
    {
        Scrap(gm, m.ship);
        if (m.walker != null) Destroy(m.walker.gameObject);
        m.ship = null;
        m.walker = null;
    }

    // ── Where things are ─────────────────────────────────────────────────────
    // Worlds loop and are built wherever there is room, so places travel as
    // metres from the world's own middle and land on the copy nearest the player.

    public static Vector3 Out(Vector3 at)
    {
        var w = GameManager.Instance.Surface;
        return w == null ? at : w.Nearest(at, w.Center) - w.Center;
    }

    public static Vector3 In(Vector3 at)
    {
        var gm = GameManager.Instance;
        var w = gm.Surface;
        if (w == null) return at;
        at += w.Center;
        return gm.PlayerShip != null ? w.Nearest(at, gm.Focus.position) : at;
    }

    static string Text(Vector3 v) => NetSession.Vec(v.x, v.y, v.z);
    static bool Read(string s, out Vector3 v) { v = Vector3.zero; return NetSession.ParseVec(s, out v.x, out v.y, out v.z) && v.sqrMagnitude < 1e12f; }

    void Pack(Transform t, Vector3 v)
    {
        Vector3 p = Out(t.position);
        Quaternion q = t.rotation;
        state[0] = p.x; state[1] = p.y; state[2] = p.z;
        state[3] = q.x; state[4] = q.y; state[5] = q.z; state[6] = q.w;
        state[7] = v.x; state[8] = v.y; state[9] = v.z;
    }

    // ── Every frame ──────────────────────────────────────────────────────────

    void Update() { Tick(GameManager.Instance); }

    public void Tick(GameManager gm)
    {
        if (gm == null || !Session.Active && !was) return;
        var me = gm.Flying ? gm.PlayerShip : null;
        float[] mine = null;
        int flags = 0;
        if (me != null && me.Body != null)
        {
            Pack(me.transform, Targeting.Moving(me));
            mine = state;
            flags = (me.Invulnerable ? Untouchable : 0) | (gm.Foot != null ? Walking : 0) | (me.ThrusterCount == 0 ? Stranded : 0) | (Teamwork.Busy ? Busy : 0);
            // A capital ship's plan is long, and under fire it changes with every hit.
            if (me.BlockCount != blocksSent && (!me.Big || blocksSent < 0 || Now >= hullNext))
            {
                hullNext = Now + 0.5;
                blocksSent = me.BlockCount;
                Session.SetLocalShipCode(NetCodec.Encode(me.Blueprint));
            }
        }
        else blocksSent = -1;

        Session.Pump(Now, gm.ZoneName, mine, flags);
        if (!Session.Active)
        {
            string why = Session.Status;
            bool flying = was;
            Forget(gm);
            Status = why;
            was = false;
            if (flying) gm.CrewLost(why);
            return;
        }
        if (Session.LocalId < 0) { Status = "Connecting"; return; }
        if (!was)
        {
            was = true;
            if (!Session.IsHost) gm.CrewJoined();
        }
        if (Code.Length == 0) Code = WebTransport.Code();

        if (Session.IsHost)
            foreach (int id in Session.Joined)
            {
                hullSent.Clear();
                foreach (var list in wrecks.Values) foreach (string w in list) Session.SendTo(id, w);
                gm.AnnounceMsg(Pilot(id) + " HAS JOINED");
            }

        Replay(gm);
        int shots = 0;
        foreach (string msg in Session.Inbox)
        {
            if ((msg.StartsWith("F|") || msg.StartsWith("M|") || msg.StartsWith("B|") || msg.StartsWith("E|")) && ++shots > MostShots) continue;
            Applying = true;
            try { Hear(gm, msg.Split('|')); }
            finally { Applying = false; }
        }
        if (gm.Flying)
        {
            led = FindLead(gm);
            SendNpcs(gm);
            SendWalk(gm);
        }
        ShowMates(gm);
        ShowNpcs(gm);
        Teamwork.Tick(gm);

        textT -= Time.unscaledDeltaTime;
        if (textT <= 0f) { textT = 0.25f; Describe(gm); }
    }

    public static string Pilot(int id) => "PILOT " + (id + 1);

    // ── Who runs the hostiles ────────────────────────────────────────────────

    // Somebody who was here before me does it already.
    public static bool Led => On && Instance.led;

    bool FindLead(GameManager gm)
    {
        if (gm.PlayerShip == null) return false;
        Vector3 here = gm.Focus.position;
        int mine = Rank(Session.LocalId, Teamwork.Busy);
        foreach (var r in Session.Remotes.Values)
            if (Rank(r.id, (r.flags & Busy) != 0) < mine && Near(gm, r, here, led ? Patch * 1.4f : Patch) && (r.flags & Walking) == 0) return true;
        return false;
    }

    // A contract or a raid decides what flies around whoever took it, so they come first.
    static int Rank(int id, bool busy) => busy ? id - 100000 : id;

    // ── For what is done together ────────────────────────────────────────────

    public static int Me => On ? Instance.Session.LocalId : 0;
    // First, second, third or fourth of those here now; a pilot's number only grows with every return.
    public static int Seat
    {
        get
        {
            int n = 0;
            if (On) foreach (int id in Instance.Session.Remotes.Keys) if (id < Me) n++;
            return n;
        }
    }
    public static float HitAt { get; private set; } = -99f; // this pilot last hit something a friend runs
    public static void Say(string msg) { if (On) Instance.Session.SendGame(msg); }

    static bool Flying(NetSession.Remote r, string zone) => r.hasState && r.zone == zone && Now - r.lastRx < Stale;

    // How many pilots come before this one in open space: 0 runs what happens there.
    public static int Place
    {
        get
        {
            int n = 0;
            if (On) foreach (var r in Instance.Session.Remotes.Values) if (r.id < Me && (r.flags & Busy) == 0 && Flying(r, "SPACE")) n++;
            return n;
        }
    }

    public static bool Here(int id) => On && (id == Me || Instance.Session.Remotes.ContainsKey(id));

    // In the same sky and close.
    public static bool With(int id)
    {
        NetSession.Remote r;
        var gm = GameManager.Instance;
        return On && gm.PlayerShip != null && Instance.Session.Remotes.TryGetValue(id, out r) && Near(gm, r, gm.Focus.position, Patch);
    }

    public static bool Anyone(Vector3 near, float reach)
    {
        if (On) foreach (var r in Instance.Session.Remotes.Values) if (Near(GameManager.Instance, r, near, reach)) return true;
        return false;
    }

    static bool Near(GameManager gm, NetSession.Remote r, Vector3 here, float reach)
        => Flying(r, gm.ZoneName) && (In(new Vector3(r.px, r.py, r.pz)) - here).sqrMagnitude < reach * reach;

    // A sky with more pilots in it draws more trouble.
    public static int Company
    {
        get
        {
            if (!On) return 0;
            var gm = GameManager.Instance;
            int n = 0;
            if (gm.PlayerShip != null)
                foreach (var r in Instance.Session.Remotes.Values) if (Near(gm, r, gm.Focus.position, Patch)) n++;
            return n;
        }
    }

    // ── Sending ──────────────────────────────────────────────────────────────

    void SendNpcs(GameManager gm)
    {
        npcT -= Time.unscaledDeltaTime;
        bool tick = npcT <= 0f;
        if (tick) npcT = 0.066f;
        StringBuilder sb = null;
        int n = 0;
        foreach (var s in gm.Ships)
        {
            if (s == null || s.Remote || s == gm.PlayerShip || s.Body == null) continue;
            if (s.NetId == 0) s.NetId = Session.LocalId * NetSession.NpcSpan + ++npcSeq;
            int sent;
            if (!hullSent.TryGetValue(s.NetId, out sent) || sent != s.BlockCount)
            {
                hullSent[s.NetId] = s.BlockCount;
                Session.SendGame("NB|" + Session.LocalId + "|" + s.NetId + "|" + (int)Side(s.faction) + "|" + NetCodec.Encode(s.Blueprint));
            }
            if (!tick) continue;
            if (sb == null) sb = new StringBuilder("NS|").Append(Session.LocalId).Append('|').Append((int)(Now * 1000.0)).Append('|').Append(gm.ZoneName).Append('|');
            if (n > 0) sb.Append(';');
            Pack(s.transform, Targeting.Moving(s));
            var one = new StringBuilder();
            NetSession.AppendState(one, state);
            sb.Append(s.NetId).Append('/').Append(one.Replace('|', '/'));
            if (++n < 8) continue;
            Session.SendGame(sb.ToString()); // one packet's worth
            sb = null;
            n = 0;
        }
        if (sb != null) Session.SendGame(sb.ToString());
    }

    // To everyone else a pilot is a friend, not "the player".
    static Faction Side(Faction f) => f == Faction.Enemy ? Faction.Enemy : Faction.Ally;

    void SendWalk(GameManager gm)
    {
        if (gm.Foot == null || !gm.Foot.Outside || gm.Foot.Aboard) return;
        walkT -= Time.unscaledDeltaTime;
        if (walkT > 0f) return;
        walkT = 0.1f;
        var f = gm.Foot;
        Session.SendGame("Q|" + Session.LocalId + "|" + gm.ZoneName + "|" + Text(Out(f.transform.position)) + "|" + NetSession.Num(f.Facing.eulerAngles.y) + "|" +
                         NetSession.Num(f.Speed) + "|" + (int)f.Pose);
    }

    static bool Sending(Ship s) => On && !s.Remote && !Applying && GameManager.Instance != null && GameManager.Instance.Flying;

    static void Send(string type, string rest) { Instance.Session.SendGame(type + "|" + Instance.Session.LocalId + "|" + rest); }

    static int IdOf(Ship s) => s == GameManager.Instance.PlayerShip ? 0 : s.NetId;

    // A bolt or missile of mine struck a ship somebody else owns.
    public static void Struck(Ship avatar, Vector3 at, int hits)
    {
        if (!On) return;
        string who = Instance.Name(avatar);
        if (avatar.PlayerHitTime == Time.time) HitAt = Time.time; // mine, not a wingman's
        if (who != "-") Send("D", who + "|" + hits + "|" + Text(avatar.transform.InverseTransformPoint(at)));
    }

    string Name(Ship s)
    {
        if (s != null)
        {
            if (s == GameManager.Instance.PlayerShip) return "P" + Session.LocalId;
            if (!s.Remote) return s.NetId > 0 ? "N" + s.NetId : "-";
            foreach (var kv in mates) if (kv.Value.ship == s) return "P" + kv.Key;
            foreach (var kv in npcs) if (kv.Value.ship == s) return "N" + kv.Key;
        }
        return "-";
    }

    Ship Find(string who, out Ship mine)
    {
        mine = null;
        int id;
        if (who.Length < 2 || !int.TryParse(who.Substring(1), out id)) return null;
        var gm = GameManager.Instance;
        if (who[0] == 'P')
        {
            if (id == Session.LocalId) return mine = gm.PlayerShip;
            Mate m;
            return mates.TryGetValue(id, out m) ? m.ship : null;
        }
        if (id <= 0) return null; // nobody has been told of it yet, so nobody can mean it
        foreach (var s in gm.Ships) if (s != null && !s.Remote && s.NetId == id) return mine = s;
        Npc n;
        return npcs.TryGetValue(id, out n) ? n.ship : null;
    }

    public static void Fired(Ship from, Vector3 at, Vector3 vel, int damage)
    {
        if (!Sending(from)) return;
        Send("F", (int)Side(from.faction) + "|" + GameManager.Instance.ZoneName + "|" + Text(Out(at)) + "|" + Text(vel) + "|" + damage + "|" + IdOf(from));
    }

    // A warship's turret: seen by all, and dealt with here like any raider's shot.
    public static void Turret(Vector3 at, Vector3 vel)
    {
        if (On) Send("F", (int)Faction.Enemy + "|" + GameManager.Instance.ZoneName + "|" + Text(at) + "|" + Text(vel) + "|1|" + TurretShot);
    }
    const int TurretShot = -1;

    public static void Launched(Ship from, Vector3 at, Vector3 nose, Vector3 vel, int mk, Ship target)
    {
        if (!Sending(from)) return;
        Send("M", (int)Side(from.faction) + "|" + GameManager.Instance.ZoneName + "|" + Text(Out(at)) + "|" + Text(nose) + "|" + Text(vel) + "|" + mk + "|" + IdOf(from) + "|" + Instance.Name(target));
    }

    // The ship's tools: what the others see of mine, and a push or a web on a ship someone else flies.
    public static void Geared(int kind, Vector3 from, Vector3 to, int mk)
    {
        if (On && !Applying) Send("E", GameManager.Instance.ZoneName + "|" + kind + "|" + Text(Out(from)) + "|" + Text(Out(to)) + "|" + mk);
    }

    public static void Shoved(Ship avatar, Vector3 by, float web)
    {
        if (!On) return;
        string who = Instance.Name(avatar);
        if (who != "-") Send("DG", who + "|" + Text(by) + "|" + NetSession.Num(web));
    }

    public static void Flared(Ship from) { if (Sending(from)) Send("B", GameManager.Instance.ZoneName + "|" + IdOf(from)); }

    // One of mine is finished: tell everyone, and who finished it.
    public static void Lost(Ship s)
    {
        if (!On || s.Remote || s.NetId == 0) return;
        Instance.hullSent.Remove(s.NetId);
        Send("NX", s.NetId + "|" + (s.HitBy >= 0 ? s.HitBy : Instance.Session.LocalId) + "|" + (s.faction == Faction.Enemy ? s.scoreValue : 0) + "|" +
             GameManager.Instance.ZoneName + "|" + Text(Out(s.transform.position)));
    }

    // A fighter went back into its hangar: gone from the sky, with nobody to thank.
    public static void Docked(Ship s)
    {
        if (!On || s.Remote || s.NetId == 0) return;
        Instance.hullSent.Remove(s.NetId);
        Send("NX", s.NetId + "|-1|0|" + GameManager.Instance.ZoneName + "|" + Text(Out(s.transform.position)));
    }

    // A piece of a building came down.
    public static void Felled(Breakage walls, int part, Vector3 way)
    {
        var w = On && !Applying ? GameManager.Instance.Surface : null;
        if (w == null) return;
        string what = w.NameOf(walls, ref part);
        if (what.Length > 0) Instance.Share("X", what + "|" + part + "|" + Text(way), true);
    }

    public static void Blasted(Vector3 at, Vector3 way, int grade)
    {
        if (!On || Applying || GameManager.Instance.Surface == null) return;
        Instance.Share("G", Text(Out(at)) + "|" + Text(way) + "|" + grade, grade >= (int)Grade.Heavy);
    }

    void Share(string type, string rest, bool lasting)
    {
        string zone = GameManager.Instance.ZoneName, msg = type + "|" + Session.LocalId + "|" + zone + "|" + rest;
        Session.SendGame(msg);
        if (lasting) Remember(zone, msg);
    }

    void Remember(string zone, string msg)
    {
        if (!System.Array.Exists(GameManager.Instance.PlanetDefs, d => d.name == zone)) return;
        List<string> list;
        if (!wrecks.TryGetValue(zone, out list)) wrecks[zone] = list = new List<string>();
        if (list.Count < MostWrecks) list.Add(msg);
    }

    // Just arrived: this world as the others have left it.
    void Replay(GameManager gm)
    {
        var w = gm.Surface;
        if (w == replayed) return;
        replayed = w;
        List<string> list;
        if (w == null || !wrecks.TryGetValue(gm.ZoneName, out list)) return;
        Applying = Replaying = true;
        try { foreach (string msg in list) Alter(gm, w, msg.Split('|'), true); w.CatchUp(); }
        finally { Applying = Replaying = false; }
    }

    static void Alter(GameManager gm, SurfaceWorld w, string[] f, bool quiet)
    {
        Vector3 at, way;
        int n;
        if (f[0] == "X")
        {
            if (f.Length >= 6 && int.TryParse(f[4], out n) && Read(f[5], out way)) w.Fell(f[3], n, way);
        }
        else if (f.Length >= 6 && Read(f[3], out at) && Read(f[4], out way) && int.TryParse(f[5], out n) && n >= 0 && n <= 3)
        {
            if (quiet) w.Dig(In(at), SurfaceWorld.BowlOf((Grade)n));
            else w.Blast(In(at), way, (Grade)n);
        }
    }

    // ── Hearing ──────────────────────────────────────────────────────────────

    void Hear(GameManager gm, string[] f)
    {
        int from, a, b;
        Vector3 p, v, nose;
        if (f.Length < 4 || !int.TryParse(f[1], out from) || from == Session.LocalId) return;
        bool here;
        Ship ship, mine;
        switch (f[0])
        {
            case "NB":
                if (f.Length < 5 || !int.TryParse(f[2], out a) || !int.TryParse(f[3], out b)) return;
                Npc n;
                if (!npcs.TryGetValue(a, out n) && npcs.Count >= MostNpcs) return;
                if (n == null) npcs[a] = n = new Npc { r = { id = a, lastRx = Now } };
                n.side = b == (int)Faction.Enemy ? Faction.Enemy : Faction.Ally;
                n.r.shipCode = f[4];
                break;

            case "NS":
                if (f.Length < 5 || !int.TryParse(f[2], out b)) return;
                foreach (string one in f[4].Split(';'))
                {
                    string[] s = one.Split('/');
                    Npc one2;
                    if (s.Length < 4 || !int.TryParse(s[0], out a) || a / NetSession.NpcSpan != from || !npcs.TryGetValue(a, out one2) || b <= one2.r.time) continue;
                    one2.r.time = b;
                    one2.r.zone = f[3];
                    one2.r.lastRx = Now;
                    NetSession.ParseState(s, 1, one2.r);
                }
                break;

            case "NX":
                int pay;
                if (f.Length < 7 || !int.TryParse(f[2], out a) || !int.TryParse(f[3], out b) || !int.TryParse(f[4], out pay) || !Read(f[6], out p)) return;
                Npc dead;
                if (npcs.TryGetValue(a, out dead))
                {
                    npcs.Remove(a);
                    if (dead.ship != null) { v = dead.ship.Drift; Scrap(gm, dead.ship); } else v = Vector3.zero;
                    if (b >= 0 && dead.shown != null && f[5] == gm.ZoneName && gm.Flying) gm.CrewKill(In(p), v, dead.side, Mathf.Clamp(pay, 0, 3000), b == Session.LocalId);
                }
                break;

            case "D":
                if (f.Length < 5 || !int.TryParse(f[3], out a) || !Read(f[4], out p)) return;
                Find(f[2], out mine);
                if (mine == null || mine.Body == null || p.sqrMagnitude > 10000f) return;
                if (mine == gm.PlayerShip) gm.OnPlayerDamaged(mine.transform.TransformDirection(p).normalized);
                else mine.HitBy = from;
                mine.TakeHit(mine.transform.TransformPoint(p), Mathf.Clamp(a, 1, 12));
                break;

            case "E":
                if (f.Length < 7 || f[2] != gm.ZoneName || !int.TryParse(f[3], out a) || a < 0 || a >= Gear.Kinds || !Read(f[4], out p) || !Read(f[5], out v) || !int.TryParse(f[6], out b)) return;
                Gear.Show(a, In(p), In(v), Mathf.Clamp(b, 1, 3));
                break;

            case "DG":
                float web;
                if (f.Length < 5 || !Read(f[3], out v) || !NetSession.Number(f[4], out web)) return;
                Find(f[2], out mine);
                if (mine == null || mine == gm.PlayerShip || v.sqrMagnitude > 10000f) return; // raiders only: pilots are friends
                mine.PlayerHitTime = -99f;
                mine.HitBy = from;
                if (web > 0f) mine.Snare(Mathf.Min(web, 8f));
                else mine.Shove(v);
                break;

            case "F":
                if (f.Length < 8 || f[3] != gm.ZoneName || Bullet.Live.Count >= MostBolts || !Read(f[4], out p) || !Read(f[5], out v) || !int.TryParse(f[6], out a) || !int.TryParse(f[7], out b) || v.sqrMagnitude < 1f) return;
                ship = Shooter(from, b);
                if (ship != null && ship.Turrets != null) ship.Turrets.Follow(In(p), v);
                Bullet.Spawn(In(p), v, f[2] == "2" ? Faction.Enemy : Faction.Ally, ship, a, b == TurretShot ? Warship.BoltSize : a > 1 ? 1.6f : 1f).Ghost = true;
                break;

            case "M":
                if (f.Length < 10 || f[3] != gm.ZoneName || Missile.Live.Count >= MostMissiles || !Read(f[4], out p) || !Read(f[5], out nose) || !Read(f[6], out v) || !int.TryParse(f[7], out a) || !int.TryParse(f[8], out b) || nose.sqrMagnitude < 0.1f) return;
                ship = Shooter(from, b);
                Missile.Launch(In(p), nose, v, Mathf.Clamp(a, 1, 3), f[2] == "2" ? Faction.Enemy : Faction.Ally, Find(f[9], out mine),
                               ship).Ghost = true;
                break;

            case "B":
                if (f[2] != gm.ZoneName || !int.TryParse(f[3], out b)) return;
                ship = Shooter(from, b);
                if (ship != null) Missile.Lure(ship, Flare.Fan(ship.transform, ship.Drift));
                break;

            case "X": case "G":
                here = f[2] == gm.ZoneName && gm.Surface != null;
                if (here) Alter(gm, gm.Surface, f, false);
                if (f[0] == "X" || f.Length > 5 && f[5] != "0" && f[5] != "1") Remember(f[2], string.Join("|", f));
                break;

            case "WB": FleetBattle.Hear(BattleNews.Read(f)); break;
            case "WH": if (f.Length >= 5 && int.TryParse(f[3], out a)) FleetBattle.Hurt(a, f[4]); break;
            case "CT": Teamwork.Hear(gm, ContractNews.Read(f)); break;
            case "JB": if (gm.Surface != null && gm.Surface.Jobs != null) gm.Surface.Jobs.Hear(gm, JobNews.Read(f)); break;
            case "JH":
                if (f.Length < 5 || !int.TryParse(f[4], out a)) return;
                Teamwork.Helped(f[3]);
                if (gm.Surface != null && gm.Surface.Jobs != null) gm.Surface.Jobs.Helped(gm, f[3], a);
                break;
        }
    }

    Ship Shooter(int from, int npc)
    {
        if (npc < 0) return null;
        Ship mine;
        return Find(npc > 0 ? "N" + npc : "P" + from, out mine);
    }

    // ── Showing the others ───────────────────────────────────────────────────

    void ShowMates(GameManager gm)
    {
        gone.Clear();
        foreach (int id in mates.Keys) if (!Session.Remotes.ContainsKey(id)) gone.Add(id);
        foreach (int id in gone)
        {
            gm.AnnounceMsg(Pilot(id) + " HAS LEFT");
            Drop(gm, mates[id]);
            mates.Remove(id);
        }
        foreach (var r in Session.Remotes.Values)
        {
            Mate m;
            if (!mates.TryGetValue(r.id, out m)) { mates[r.id] = m = new Mate(); hullSent.Clear(); } // they have seen none of ours
            bool about = gm.Flying && r.hasState && r.zone == gm.ZoneName && Now - r.lastRx < Stale;
            m.ship = Show(gm, m.ship, ref m.shown, r, Faction.Ally, about, Pilot(r.id));
            if (m.ship != null) m.ship.Invulnerable = (r.flags & Untouchable) != 0;
            ShowWalker(gm, m, r);
        }
    }

    void ShowNpcs(GameManager gm)
    {
        gone.Clear();
        foreach (var kv in npcs)
        {
            var n = kv.Value;
            if (Now - n.r.lastRx > Stale)
            {
                // Its pilot moved on, or the line hiccuped: a hull is only sent once, so keep what it looks like a while.
                Scrap(gm, n.ship);
                n.ship = null;
                if (Now - n.r.lastRx > 120.0) gone.Add(kv.Key);
                continue;
            }
            n.ship = Show(gm, n.ship, ref n.shown, n.r, n.side, gm.Flying && n.r.hasState && n.r.zone == gm.ZoneName, "NPC");
        }
        foreach (int id in gone) npcs.Remove(id);
    }

    static Ship Show(GameManager gm, Ship ship, ref string shown, NetSession.Remote r, Faction side, bool about, string name)
    {
        if (!about || r.shipCode.Length == 0) { Scrap(gm, ship); return null; }
        Vector3 v = new Vector3(r.vx, r.vy, r.vz);
        // Where it is by now, not where it was when it said so.
        Vector3 at = In(new Vector3(r.px, r.py, r.pz)) + v * Mathf.Min((float)(Now - r.lastRx) + 0.05f, 0.35f);
        var turn = new Quaternion(r.rx, r.ry, r.rz, r.rw);
        if (ship == null || shown != r.shipCode)
        {
            var bp = NetCodec.Decode(r.shipCode);
            if (bp == null) { r.shipCode = ""; return ship; } // no ship at all: don't read it again every frame
            shown = r.shipCode;
            if (ship == null || !ship.Match(bp)) // lost blocks fly off; anything else is a new hull
            {
                bool again = ship != null;
                if (again) { at = ship.transform.position; turn = ship.transform.rotation; }
                Scrap(gm, ship);
                var go = new GameObject(name);
                go.transform.SetPositionAndRotation(at, turn);
                ship = go.AddComponent<Ship>();
                ship.Remote = true;
                ship.Init(bp, side);
                ship.Body.isKinematic = true;
                if (again) ship.StopAllCoroutines();
                go.transform.localScale = again ? Vector3.one : go.transform.localScale;
                gm.Ships.Add(ship);
            }
        }
        var t = ship.transform;
        float k = 1f - Mathf.Exp(-Time.deltaTime * 12f);
        if ((t.position - at).sqrMagnitude > 80f * 80f) t.SetPositionAndRotation(at, turn);
        else t.SetPositionAndRotation(Vector3.Lerp(t.position + v * Time.deltaTime, at, k), Quaternion.Slerp(t.rotation, turn, k));
        ship.Drift = v;
        ship.ThrustInput = (r.flags & Stranded) != 0 ? 0f : Mathf.Clamp01(v.magnitude / 30f);
        return ship;
    }

    void ShowWalker(GameManager gm, Mate m, NetSession.Remote r)
    {
        bool about = gm.Flying && r.walkZone == gm.ZoneName && (r.flags & Walking) != 0 && Now - r.lastWalk < 1.5;
        if (!about)
        {
            if (m.walker != null) Destroy(m.walker.gameObject);
            m.walker = null;
            return;
        }
        Vector3 at = In(new Vector3(r.wx, r.wy, r.wz));
        var turn = Quaternion.Euler(0f, r.yaw, 0f);
        if (m.walker == null)
        {
            m.walker = new GameObject(Pilot(r.id)).transform;
            m.walker.SetPositionAndRotation(at, turn);
            m.rig = new FigureRig(Figure.Look.Pilot, 1 + r.id % (Figure.Palettes - 1), m.walker);
            m.bike = new GameObject("Speeder");
            m.bike.transform.SetParent(m.walker, false);
            m.bike.AddComponent<MeshFilter>().sharedMesh = Figure.Bike();
            m.bike.AddComponent<MeshRenderer>().sharedMaterial = SurfaceWorld.Plain;
        }
        var act = (FigureRig.Act)Mathf.Clamp(r.act, 0, 3);
        float dt = Time.deltaTime, k = 1f - Mathf.Exp(-dt * 10f);
        at += turn * Vector3.forward * r.pace * Mathf.Min((float)(Now - r.lastWalk), 0.25f);
        if ((m.walker.position - at).sqrMagnitude > 40f * 40f) m.walker.position = at;
        Vector3 before = m.walker.position;
        m.walker.position = Vector3.Lerp(before, at, k);
        m.walker.rotation = Quaternion.Slerp(m.walker.rotation, turn, k);
        m.bike.SetActive(act == FigureRig.Act.Ride);
        // The legs go by the ground really covered, so the feet don't slide.
        Vector3 step = m.walker.position - before;
        step.y = 0f;
        m.rig.Tick(act, dt > 0f ? Mathf.Min(step.magnitude / dt, 12f) : 0f, dt);
    }

    // ── Words ────────────────────────────────────────────────────────────────

    void Describe(GameManager gm)
    {
        Status = Session.Status;
        Heading = "CREW  " + Code;
        Lines.Clear();
        foreach (var r in Session.Remotes.Values)
        {
            Mate m;
            bool up = r.hasState && Now - r.lastRx < Stale;
            string where = !up ? "SHIPYARD" : r.zone.ToUpper();
            Lines.Add(Pilot(r.id) + "  ·  " + where);
            if (!mates.TryGetValue(r.id, out m)) continue;
            Vector3 at;
            m.label = Seen(m, out at) && gm.PlayerShip != null
                ? Pilot(r.id) + "  " + gm.HowFar(Vector3.Distance(at, gm.Focus.position)) : "";
        }
    }

    static bool Seen(Mate m, out Vector3 at)
    {
        at = m.walker != null ? m.walker.position + Vector3.up * 2.4f : m.ship != null ? m.ship.transform.position + Vector3.up * 3f : Vector3.zero;
        return m.walker != null || m.ship != null;
    }

    // Names over the others, wherever they are in sight.
    public void Tags(System.Action<Vector3, string> draw)
    {
        foreach (var m in mates.Values)
        {
            Vector3 at;
            if (m.label.Length > 0 && Seen(m, out at)) draw(at, m.label);
        }
    }
}
