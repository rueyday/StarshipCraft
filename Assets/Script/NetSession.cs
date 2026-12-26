using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

// Play with friends: one player's browser hosts, everyone else connects to it.
//
// NetSession is the PROTOCOL and has no Unity in it, so the headless tests run
// it over a transport made of two lists. Bytes move through an INetTransport;
// the real one is WebTransport (Web.cs), over net.js.
//
// Host id is 0; guests get ids from the host and only ever speak for
// themselves. The host relays. Messages are "TYPE|senderId|...":
//   W|id|hostShipCode                    welcome: your id (host to guest)
//   H|id|shipCode                        a hull, on launch and whenever it changes
//   S|id|time|zone|p|r|v|flags           flight state, 15 Hz, may be lost
//   Q|id|zone|p|yaw|speed|act            a pilot on foot, may be lost
//   L|id|who                             host to guests: that pilot has gone
// Whoever was first in a patch of sky runs its NPCs (Crew.Led); the rest see
// them as avatars. An NPC's id says whose it is: owner * NpcSpan + n.
//   NB|id|npcId|faction|shipCode         NPC hull (spawned, or changed)
//   NS|id|time|zone|npcId/p/r/v;...      NPC states, may be lost
//   NX|id|npcId|killer|score|zone|p      NPC destroyed; everyone there is paid
//   D|id|P<player>|hits|p                "I hit your ship here", to its owner
//   D|id|N<npcId>|hits|p                 the same for an NPC
//   F|id|side|zone|p|v|damage|npcId      a shot, drawn but harmless elsewhere
//   M|id|side|zone|p|nose|v|mk|npcId|target   a missile
//   B|id|zone|npcId                      flares
//   X|id|zone|what|part|way              something came down
//   G|id|zone|p|way|grade                a shot into the ground
//   E|id|zone|kind|from|to|mk           ship gear going off
//   DG|id|N<npcId>|shove|web             "my gear caught her", to whoever runs her
//   WB|id|...                            the fleet battle, from its runner (BattleNews)
//   WH|id|P<runner>|battle|part,worth;.. "I hit her here", to its runner
//   CT|id|...   JB|id|...                a contract, a job (ContractNews, JobNews)
//   JH|id|P<taker>|what|n                a hand with it, to whoever took it
// Changing any of this? Change PREFIX in net.js too, so that a page somebody
// loaded last week can't half-join a game that speaks differently.
// Damage is in the TARGET's own coordinates and dealt by whoever owns it, so a
// hit lands on the right block whatever the lag. Places are the zone's own
// (Crew.Out/In): every browser keeps its worlds somewhere different.
public enum NetEventKind { Connected, Disconnected, Message, Failed }

public struct NetEvent
{
    public NetEventKind kind;
    public string peer;   // the transport's name for the other end
    public string msg;
}

public interface INetTransport
{
    string Status { get; }
    bool StartHost(string arg);
    bool Connect(string address);                     // a friend's code
    void Close();
    void Poll(double now, List<NetEvent> events);     // drain into events, in order
    void Send(string peer, string msg, bool reliable);
}

public class NetSession
{
    public const int MaxPlayers = 4;
    public const int NpcSpan = 100000;
    const int LongestShip = 24000; // characters; nobody's design comes close
    const int Longest = LongestShip + 100, LongestZone = 24; // of anything said, and of a world's name

    public class Remote
    {
        public int id;
        public string shipCode = "", zone = "";
        public float px, py, pz, rx, ry, rz, vx, vy, vz;
        public float rw = 1f;
        public bool hasState;
        public double lastRx;
        public int time = -1, flags;           // the sender's clock, to drop news that arrives late
        public string walkZone = "";
        public float wx, wy, wz, yaw, pace;
        public int act;
        public double lastWalk = -99;
    }

    class Peer
    {
        public string key;
        public int id;
    }

    public bool IsHost { get; private set; }
    public bool Active { get; private set; }
    public int LocalId { get; private set; } = -1;
    public string Status { get; private set; } = "";
    public readonly Dictionary<int, Remote> Remotes = new Dictionary<int, Remote>();

    // Game-level messages received this pump (NB/NS/NX/D/F), already routed.
    public readonly List<string> Inbox = new List<string>();
    // Ids of clients that connected this pump — the host re-announces its
    // NPC hulls to them (see NetLink).
    public readonly List<int> Joined = new List<int>();

    readonly INetTransport transport;
    readonly Dictionary<string, Peer> peers = new Dictionary<string, Peer>();
    readonly List<NetEvent> events = new List<NetEvent>();
    string localShipCode = "";
    int nextId = 1;
    double lastStateSent;
    static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    public NetSession(INetTransport t) { transport = t; }


    // ── Lifecycle ────────────────────────────────────────────────────────────

    public bool StartHost(string arg = null)
    {
        if (!transport.StartHost(arg ?? ""))
        {
            Status = transport.Status;
            return false;
        }
        IsHost = true;
        Active = true;
        LocalId = 0;
        Status = transport.Status.Length > 0 ? transport.Status : "Waiting for friends";
        return true;
    }

    public bool Join(string address)
    {
        if (!transport.Connect(address))
        {
            Status = transport.Status;
            return false;
        }
        IsHost = false;
        Active = true;
        LocalId = -1;
        Status = transport.Status.Length > 0 ? transport.Status : "Connecting…";
        return true;
    }

    public void Shutdown()
    {
        transport.Close();
        peers.Clear();
        Remotes.Clear();
        Inbox.Clear();
        Joined.Clear();
        Active = false;
        IsHost = false;
        LocalId = -1;
        Status = "Disconnected";
    }

    public void SetLocalShipCode(string code)
    {
        if (code == localShipCode) return;
        localShipCode = code ?? "";
        if (Active && LocalId >= 0)
            Broadcast("H|" + LocalId + "|" + localShipCode, null, true);
    }

    // Game messages: clients send to the host; the host routes (see Route).
    public void SendGame(string msg)
    {
        if (!Active || LocalId < 0) return;
        if (IsHost) Route(msg, null);
        else foreach (var p in peers.Values) transport.Send(p.key, msg, Reliable(msg));
    }

    static bool Reliable(string msg)
    {
        // Flight and NPC state repeat ten times a second; a shot is a flash.
        // Everything else must arrive.
        return !(msg.StartsWith("S|") || msg.StartsWith("NS|") || msg.StartsWith("F|") || msg.StartsWith("Q|"));
    }

    // ── Main-thread pump ─────────────────────────────────────────────────────

    public void SendTo(int id, string msg)
    {
        foreach (var p in peers.Values) if (p.id == id) transport.Send(p.key, msg, true);
    }

    // state: px,py,pz, rx,ry,rz,rw, vx,vy,vz — or null while not flying.
    public void Pump(double now, string zone, float[] state, int flags = 0)
    {
        if (!Active) return;
        Inbox.Clear();
        Joined.Clear();

        events.Clear();
        transport.Poll(now, events);
        foreach (var e in events)
        {
            if (!Active) return; // a lost host shut us down mid-batch
            switch (e.kind)
            {
                case NetEventKind.Connected:    OnConnected(e.peer, now); break;
                case NetEventKind.Disconnected: OnDisconnected(e.peer); break;
                case NetEventKind.Failed:       // the transport gave up (lobby refused, etc.)
                    Shutdown();
                    Status = e.msg ?? "Connection failed";
                    return;
                case NetEventKind.Message:
                    Peer from;
                    if (!peers.TryGetValue(e.peer, out from))
                    {
                        // News from someone we haven't met: treat it as a connect.
                        OnConnected(e.peer, now);
                        if (!peers.TryGetValue(e.peer, out from)) break;
                    }
                    Handle(e.msg, from, now);
                    break;
            }
        }

        if (state != null && LocalId >= 0 && now - lastStateSent > 0.066)
        {
            lastStateSent = now;
            var sb = new StringBuilder("S|").Append(LocalId).Append('|').Append((int)(now * 1000.0)).Append('|').Append(zone).Append('|');
            AppendState(sb, state);
            sb.Append('|').Append(flags);
            Broadcast(sb.ToString(), null, false);
        }
    }

    public static void AppendState(StringBuilder sb, float[] s)
    {
        sb.Append(s[0].ToString("F2", Inv)).Append(',')
          .Append(s[1].ToString("F2", Inv)).Append(',')
          .Append(s[2].ToString("F2", Inv)).Append('|');
        sb.Append(s[3].ToString("F4", Inv)).Append(',')
          .Append(s[4].ToString("F4", Inv)).Append(',')
          .Append(s[5].ToString("F4", Inv)).Append(',')
          .Append(s[6].ToString("F4", Inv)).Append('|');
        sb.Append(s[7].ToString("F2", Inv)).Append(',')
          .Append(s[8].ToString("F2", Inv)).Append(',')
          .Append(s[9].ToString("F2", Inv));
    }

    // Parses "p|r|v" at fields[i..i+2] into r. Returns false on bad input.
    public static bool ParseState(string[] f, int i, Remote r)
    {
        if (f.Length < i + 3) return false;
        string[] turn = f[i + 1].Split(',');
        float x, y, z, vx, vy, vz, a, b, c, d;
        // Nothing a hostile or broken sender says may reach a transform as nonsense,
        // so `r` keeps what it had until all of this is known to be sound.
        if (!ParseVec(f[i], out x, out y, out z) || !Within(1e6f, x, y, z) || !ParseVec(f[i + 2], out vx, out vy, out vz) || !Within(5e3f, vx, vy, vz) || turn.Length != 4 ||
            !Number(turn[0], out a) || !Number(turn[1], out b) || !Number(turn[2], out c) || !Number(turn[3], out d)) return false;
        r.px = x; r.py = y; r.pz = z;
        r.vx = vx; r.vy = vy; r.vz = vz;
        float n = a * a + b * b + c * c + d * d;
        bool level = !(n > 0.5f && n < 2f);
        r.rx = level ? 0f : a; r.ry = level ? 0f : b; r.rz = level ? 0f : c; r.rw = level ? 1f : d;
        r.hasState = true;
        return true;
    }

    static bool Within(float most, float x, float y, float z) => Math.Abs(x) < most && Math.Abs(y) < most && Math.Abs(z) < most;

    public static bool ParseVec(string s, out float x, out float y, out float z)
    {
        x = y = z = 0f;
        string[] v = s.Split(',');
        return v.Length == 3 &&
               Number(v[0], out x) &&
               Number(v[1], out y) &&
               Number(v[2], out z);
    }

    public static string Vec(float x, float y, float z) =>
        x.ToString("F2", Inv) + "," + y.ToString("F2", Inv) + "," + z.ToString("F2", Inv);

    // ── Peers ────────────────────────────────────────────────────────────────

    void OnConnected(string key, double now)
    {
        if (peers.ContainsKey(key)) return;
        if (IsHost)
        {
            if (peers.Count >= MaxPlayers - 1) return; // the transport turned them away already
            var p = new Peer { key = key, id = nextId++ };
            peers[key] = p;
            Remotes[p.id] = new Remote { id = p.id, lastRx = now };
            transport.Send(key, "W|" + p.id + "|" + localShipCode, true);
            foreach (var kv in Remotes) // everybody meets now, hull or none: places at the launch go by who is here
                if (kv.Key != p.id)
                    transport.Send(key, "H|" + kv.Key + "|" + kv.Value.shipCode, true);
            Broadcast("H|" + p.id + "|", p, true);
            Joined.Add(p.id);
            Status = peers.Count == 0 ? "Waiting for friends" : (peers.Count + 1) + " pilots in this game";
        }
        else
        {
            if (peers.Count > 0) return; // a client only knows the host
            peers[key] = new Peer { key = key, id = 0 };
            Status = "Connected";
        }
    }

    void OnDisconnected(string key)
    {
        Peer p;
        if (!peers.TryGetValue(key, out p)) return;
        peers.Remove(key);
        if (IsHost)
        {
            Remotes.Remove(p.id);
            Broadcast("L|0|" + p.id, null, true);
            Status = peers.Count == 0 ? "Waiting for friends" : (peers.Count + 1) + " pilots in this game";
        }
        else
        {
            Shutdown();
            Status = "The host has left";
        }
    }

    void Handle(string msg, Peer from, double now)
    {
        if (msg.Length > Longest) return;
        string[] f = msg.Split('|');
        if (f.Length < 2) return;

        if (f[0] == "W" && !IsHost && f.Length >= 3)
        {
            int id;
            if (LocalId >= 0 || !int.TryParse(f[1], out id) || id < 1 || id > int.MaxValue / NpcSpan - 1) return;
            LocalId = id;
            Touch(0, now).shipCode = Ship(f[2]);
            Status = "Connected as pilot " + (id + 1);
            if (localShipCode.Length > 0)
                Broadcast("H|" + LocalId + "|" + localShipCode, null, true);
            return;
        }

        int senderId;
        if (!int.TryParse(f[1], out senderId)) return;
        if (IsHost ? senderId != from.id : senderId == LocalId) return; // clients only speak for themselves
        // Only a hull makes somebody known. The fast lane may run late, and a last
        // "I am here" from a pilot who has already left would bring back their ghost.
        Remote r;
        bool known = Remotes.TryGetValue(senderId, out r);

        switch (f[0])
        {
            case "H":
                if (f.Length < 3 || !known && Remotes.Count >= MaxPlayers - 1) return;
                Touch(senderId, now).shipCode = Ship(f[2]);
                if (IsHost) Broadcast(msg, from, true);
                break;

            case "S":
                if (f.Length < 8 || !known || f[3].Length > LongestZone) return;
                r.lastRx = now;
                int time, flags;
                if (int.TryParse(f[2], out time) && int.TryParse(f[7], out flags) && time > r.time && ParseState(f, 4, r))
                {
                    r.time = time;
                    r.zone = f[3];
                    r.flags = flags;
                }
                if (IsHost) Broadcast(msg, from, false);
                break;

            case "Q":
                if (f.Length < 7 || !known || f[2].Length > LongestZone) return;
                r.lastRx = now;
                float x, y, z, yaw, pace;
                int act;
                if (ParseVec(f[3], out x, out y, out z) && Within(1e6f, x, y, z) && Number(f[4], out yaw) && Number(f[5], out pace) && Within(1e3f, yaw, pace, 0f) && int.TryParse(f[6], out act))
                {
                    r.wx = x; r.wy = y; r.wz = z;
                    r.yaw = yaw; r.pace = pace; r.act = act;
                    r.walkZone = f[2];
                    r.lastWalk = now;
                }
                if (IsHost) Broadcast(msg, from, false);
                break;

            case "L":
                int who;
                if (!IsHost && senderId == 0 && f.Length > 2 && int.TryParse(f[2], out who)) Remotes.Remove(who);
                break;

            case "NB": case "NX":
                int npc;
                if (f.Length < 5 || !int.TryParse(f[2], out npc) || npc / NpcSpan != senderId) return; // yours only
                Inbox.Add(msg);
                if (IsHost) Broadcast(msg, from, true);
                break;

            case "NS": case "F": case "M": case "B": case "X": case "G": case "E": case "WB": case "CT": case "JB":
                Inbox.Add(msg);
                if (IsHost) Broadcast(msg, from, Reliable(msg));
                break;

            case "D": case "DG": case "WH": case "JH":
                Route(msg, from);
                break;
        }
    }

    // Host-side routing for game messages (also used for the host's own
    // outgoing ones). Damage and help go to whoever owns the target; everything
    // else goes to everyone but the sender.
    void Route(string msg, Peer from)
    {
        if (msg.StartsWith("D|") || msg.StartsWith("DG|") || msg.StartsWith("WH|") || msg.StartsWith("JH|"))
        {
            string[] f = msg.Split('|');
            if (f.Length < 5) return;
            string target = f[2];
            if (target.Length < 2) return;
            int owner;
            if (!int.TryParse(target.Substring(1), out owner)) return;
            if (target[0] == 'N') owner = owner > 0 ? owner / NpcSpan : -1;
            else if (target[0] != 'P') return;
            if (owner == LocalId) { Inbox.Add(msg); return; }     // it was my ship
            foreach (var p in peers.Values)
                if (p.id == owner) { transport.Send(p.key, msg, true); return; }
            return;
        }
        Broadcast(msg, from, Reliable(msg));
    }

    public static string Num(float x) => x.ToString("F2", Inv);

    static string Ship(string code) => code.Length <= LongestShip ? code : "";

    // Never NaN or infinity, whatever the sender says.
    public static bool Number(string s, out float x)
    {
        if (float.TryParse(s, NumberStyles.Float, Inv, out x) && x - x == 0f) return true;
        x = 0f;
        return false;
    }

    Remote Touch(int id, double now)
    {
        Remote r;
        if (!Remotes.TryGetValue(id, out r))
        {
            r = new Remote { id = id };
            Remotes[id] = r;
        }
        r.lastRx = now;
        return r;
    }

    void Broadcast(string msg, Peer except, bool reliable)
    {
        foreach (var p in peers.Values)
            if (p != except) transport.Send(p.key, msg, reliable);
    }
}
