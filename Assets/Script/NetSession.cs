using System;
using System.Collections.Generic;
using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Text;

// Player-hosted multiplayer: one player's machine IS the server (a listen
// server), everyone else connects to that player — no central servers.
//
// NetSession is the PROTOCOL and has zero Unity dependencies, so it can be
// smoke-tested headless over loopback. Bytes move through an INetTransport:
//   TcpTransport   — LAN: plain TCP, 4-byte length-prefixed UTF-8 frames
//   SteamTransport — internet: Steam lobbies + relayed P2P (SteamNet.cs)
// Both are pumped from the main thread (no threads, no surprises).
//
// Host id is 0; clients get ids from the host and only ever speak for
// themselves. The host relays. Message grammar is "TYPE|senderId|…":
//   W|id|hostShipCode                        welcome: your id (host → client)
//   H|id|shipCode                            a ship design (sent on launch and
//                                            whenever the hull loses blocks)
//   S|id|zone|px,py,pz|rx,ry,rz,rw|vx,vy,vz  flight state, 10 Hz, unreliable
// Shared combat — the HOST owns every NPC; clients see them as avatars:
//   NB|0|npcId|faction|shipCode              NPC hull (spawn / hull changed)
//   NS|0|npcId|zone|p|r|v                    NPC state, 10 Hz, unreliable
//   NX|0|npcId|killerId|score                NPC destroyed; killer scores
//   D|id|P<playerId>|hits|lx,ly,lz           "I hit your ship here" → owner
//   D|id|N<npcId>|hits|lx,ly,lz              "I hit that NPC here" → host
//   F|id|faction|zone|px,py,pz|vx,vy,vz|dmg|npcId
//                                            a shot fired (cosmetic bolt on
//                                            every other machine), unreliable;
//                                            npcId 0 = the player's own gun
// Damage is reported in the TARGET's local coordinates and applied by whoever
// owns the target, so a hit lands on the right block whatever the lag.
public enum NetEventKind { Connected, Disconnected, Message, Failed }

public struct NetEvent
{
    public NetEventKind kind;
    public string peer;   // transport's key for the remote: tcp index or SteamID64
    public string msg;
}

public interface INetTransport
{
    string Status { get; }
    bool StartHost(string arg);                       // tcp: port; steam: "public"/"friends"
    bool Connect(string address);                     // tcp: ip[:port]; steam: lobby id
    void Close();
    void Poll(double now, List<NetEvent> events);     // drain into events, in order
    void Send(string peer, string msg, bool reliable);
}

public class NetSession
{
    public const int Port = 7777;
    public const int MaxPlayers = 4;

    public class Remote
    {
        public int id;
        public string shipCode = "", zone = "";
        public float px, py, pz, rx, ry, rz, vx, vy, vz;
        public float rw = 1f;
        public bool hasState;
        public double lastRx;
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

    public int PeerCount => peers.Count;

    // The host's zone, as a client sees it — hostiles live where the host is.
    public string HostZone
    {
        get
        {
            Remote h;
            return Remotes.TryGetValue(0, out h) ? h.zone : "";
        }
    }

    // ── Lifecycle ────────────────────────────────────────────────────────────

    public bool StartHost(string arg = null)
    {
        if (!transport.StartHost(arg ?? Port.ToString()))
        {
            Status = transport.Status;
            return false;
        }
        IsHost = true;
        Active = true;
        LocalId = 0;
        Status = transport.Status.Length > 0 ? transport.Status : "Hosting — waiting for crew";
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
        return !(msg.StartsWith("S|") || msg.StartsWith("NS|") || msg.StartsWith("F|"));
    }

    // ── Main-thread pump ─────────────────────────────────────────────────────

    // state: px,py,pz, rx,ry,rz,rw, vx,vy,vz — or null while not flying.
    public void Pump(double now, string zone, float[] state)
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
                        // Steam can deliver a message a frame before the
                        // lobby says who sent it: treat it as a connect.
                        OnConnected(e.peer, now);
                        if (!peers.TryGetValue(e.peer, out from)) break;
                    }
                    Handle(e.msg, from, now);
                    break;
            }
        }

        if (state != null && LocalId >= 0 && now - lastStateSent > 0.1)
        {
            lastStateSent = now;
            var sb = new StringBuilder("S|").Append(LocalId).Append('|').Append(zone).Append('|');
            AppendState(sb, state);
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
        string[] pp = f[i].Split(',');
        string[] rr = f[i + 1].Split(',');
        string[] vv = f[i + 2].Split(',');
        if (pp.Length != 3 || rr.Length != 4 || vv.Length != 3) return false;
        float.TryParse(pp[0], NumberStyles.Float, Inv, out r.px);
        float.TryParse(pp[1], NumberStyles.Float, Inv, out r.py);
        float.TryParse(pp[2], NumberStyles.Float, Inv, out r.pz);
        float.TryParse(rr[0], NumberStyles.Float, Inv, out r.rx);
        float.TryParse(rr[1], NumberStyles.Float, Inv, out r.ry);
        float.TryParse(rr[2], NumberStyles.Float, Inv, out r.rz);
        float.TryParse(rr[3], NumberStyles.Float, Inv, out r.rw);
        float.TryParse(vv[0], NumberStyles.Float, Inv, out r.vx);
        float.TryParse(vv[1], NumberStyles.Float, Inv, out r.vy);
        float.TryParse(vv[2], NumberStyles.Float, Inv, out r.vz);
        r.hasState = true;
        return true;
    }

    public static bool ParseVec(string s, out float x, out float y, out float z)
    {
        x = y = z = 0f;
        string[] v = s.Split(',');
        return v.Length == 3 &&
               float.TryParse(v[0], NumberStyles.Float, Inv, out x) &&
               float.TryParse(v[1], NumberStyles.Float, Inv, out y) &&
               float.TryParse(v[2], NumberStyles.Float, Inv, out z);
    }

    public static string Vec(float x, float y, float z) =>
        x.ToString("F2", Inv) + "," + y.ToString("F2", Inv) + "," + z.ToString("F2", Inv);

    // ── Peers ────────────────────────────────────────────────────────────────

    void OnConnected(string key, double now)
    {
        if (peers.ContainsKey(key)) return;
        if (IsHost)
        {
            if (peers.Count >= MaxPlayers - 1) return; // full: ignore them
            var p = new Peer { key = key, id = nextId++ };
            peers[key] = p;
            Remotes[p.id] = new Remote { id = p.id, lastRx = now };
            transport.Send(key, "W|" + p.id + "|" + localShipCode, true);
            foreach (var kv in Remotes) // introduce the rest of the crew
                if (kv.Key != p.id && kv.Value.shipCode.Length > 0)
                    transport.Send(key, "H|" + kv.Key + "|" + kv.Value.shipCode, true);
            Joined.Add(p.id);
            Status = "Hosting — " + (peers.Count + 1) + " aboard";
        }
        else
        {
            if (peers.Count > 0) return; // a client only knows the host
            peers[key] = new Peer { key = key, id = 0 };
            Status = "Connected — waiting for welcome";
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
            Status = "Hosting — " + (peers.Count + 1) + " aboard";
        }
        else
        {
            Shutdown();
            Status = "Lost the host";
        }
    }

    void Handle(string msg, Peer from, double now)
    {
        string[] f = msg.Split('|');
        if (f.Length < 2) return;

        if (f[0] == "W" && !IsHost && f.Length >= 3)
        {
            int id;
            if (!int.TryParse(f[1], out id)) return;
            LocalId = id;
            Touch(0, now).shipCode = f[2];
            Status = "Aboard as player " + (id + 1);
            if (localShipCode.Length > 0)
                Broadcast("H|" + LocalId + "|" + localShipCode, null, true);
            return;
        }

        int senderId;
        if (!int.TryParse(f[1], out senderId)) return;
        if (IsHost && senderId != from.id) return; // clients only speak for themselves

        switch (f[0])
        {
            case "H":
                if (f.Length < 3) return;
                Touch(senderId, now).shipCode = f[2];
                if (IsHost) Broadcast(msg, from, true);
                break;

            case "S":
                if (f.Length < 6) return;
                var r = Touch(senderId, now);
                r.zone = f[2];
                ParseState(f, 3, r);
                if (IsHost) Broadcast(msg, from, false);
                break;

            case "NB": case "NS": case "NX":
                if (senderId != 0) return; // only the host owns NPCs
                Inbox.Add(msg);
                break;

            case "F":
                Inbox.Add(msg);
                if (IsHost) Broadcast(msg, from, false);
                break;

            case "D":
                Route(msg, from);
                break;
        }
    }

    // Host-side routing for game messages (also used for the host's own
    // outgoing ones). Damage goes to whoever owns the target; everything
    // else goes to everyone but the sender.
    void Route(string msg, Peer from)
    {
        if (msg.StartsWith("D|"))
        {
            string[] f = msg.Split('|');
            if (f.Length < 5) return;
            string target = f[2];
            if (target.Length < 2) return;
            if (target[0] == 'N')
            {
                if (IsHost) Inbox.Add(msg);                       // NPCs are mine
                return;
            }
            int owner;
            if (!int.TryParse(target.Substring(1), out owner)) return;
            if (owner == LocalId) { Inbox.Add(msg); return; }     // it was my ship
            foreach (var p in peers.Values)
                if (p.id == owner) { transport.Send(p.key, msg, true); return; }
            return;
        }
        Broadcast(msg, from, Reliable(msg));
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

// ── LAN transport: plain TCP, length-prefixed frames ─────────────────────────

public class TcpTransport : INetTransport
{
    class Conn
    {
        public TcpClient tcp;
        public NetworkStream stream;
        public byte[] buf = new byte[131072];
        public int have;
        public string key;
        public bool dead;
    }

    public string Status { get; private set; } = "";

    TcpListener listener;
    readonly Dictionary<string, Conn> conns = new Dictionary<string, Conn>();
    readonly List<string> dying = new List<string>();
    int nextKey = 1;

    public bool StartHost(string arg)
    {
        int port;
        if (!int.TryParse(arg, out port)) port = NetSession.Port;
        try
        {
            listener = new TcpListener(IPAddress.Any, port);
            listener.Start();
            Status = "Hosting on port " + port + " — waiting for crew";
            return true;
        }
        catch (Exception e) { Status = "Host failed: " + e.Message; return false; }
    }

    public bool Connect(string address)
    {
        string ip = address;
        int port = NetSession.Port;
        int colon = address.LastIndexOf(':');
        if (colon > 0 && int.TryParse(address.Substring(colon + 1), out port)) ip = address.Substring(0, colon);
        else port = NetSession.Port;
        try
        {
            var tcp = new TcpClient();
            var ar = tcp.BeginConnect(ip, port, null, null);
            if (!ar.AsyncWaitHandle.WaitOne(3000))
            {
                tcp.Close();
                Status = "No host answered at " + ip;
                return false;
            }
            tcp.EndConnect(ar);
            tcp.NoDelay = true;
            conns["host"] = new Conn { tcp = tcp, stream = tcp.GetStream(), key = "host" };
            Status = "Connected to " + ip;
            return true;
        }
        catch (Exception e) { Status = "Join failed: " + e.Message; return false; }
    }

    public void Close()
    {
        foreach (var c in conns.Values) { try { c.tcp.Close(); } catch { } }
        conns.Clear();
        try { if (listener != null) listener.Stop(); } catch { }
        listener = null;
        hostAnnounced = false;
        Status = "";
    }

    public void Poll(double now, List<NetEvent> events)
    {
        if (listener != null)
        {
            while (listener.Pending())
            {
                var tcp = listener.AcceptTcpClient();
                tcp.NoDelay = true;
                var c = new Conn { tcp = tcp, stream = tcp.GetStream(), key = (nextKey++).ToString() };
                conns[c.key] = c;
                events.Add(new NetEvent { kind = NetEventKind.Connected, peer = c.key });
            }
        }

        // The client side reports the host as connected on its first poll.
        if (listener == null && !hostAnnounced && conns.ContainsKey("host"))
        {
            hostAnnounced = true;
            events.Add(new NetEvent { kind = NetEventKind.Connected, peer = "host" });
        }

        foreach (var c in conns.Values) PumpConn(c, events);

        dying.Clear();
        foreach (var c in conns.Values) if (c.dead) dying.Add(c.key);
        foreach (var key in dying)
        {
            try { conns[key].tcp.Close(); } catch { }
            conns.Remove(key);
            events.Add(new NetEvent { kind = NetEventKind.Disconnected, peer = key });
        }
    }
    bool hostAnnounced;

    void PumpConn(Conn c, List<NetEvent> events)
    {
        if (c.dead) return;
        try
        {
            while (c.stream.DataAvailable && c.have < c.buf.Length)
            {
                int n = c.stream.Read(c.buf, c.have, c.buf.Length - c.have);
                if (n <= 0) { c.dead = true; return; }
                c.have += n;
            }
            // A closed socket is "readable" with nothing to read.
            var sock = c.tcp.Client;
            if (sock == null || (sock.Poll(0, SelectMode.SelectRead) && sock.Available == 0))
            { c.dead = true; return; }
        }
        catch { c.dead = true; return; }

        while (c.have >= 4)
        {
            int len = c.buf[0] | (c.buf[1] << 8) | (c.buf[2] << 16) | (c.buf[3] << 24);
            if (len < 1 || len > c.buf.Length - 4) { c.dead = true; return; }
            if (c.have < 4 + len) break;
            string msg = Encoding.UTF8.GetString(c.buf, 4, len);
            Buffer.BlockCopy(c.buf, 4 + len, c.buf, 0, c.have - 4 - len);
            c.have -= 4 + len;
            events.Add(new NetEvent { kind = NetEventKind.Message, peer = c.key, msg = msg });
        }
    }

    public void Send(string peer, string msg, bool reliable)
    {
        Conn c;
        if (!conns.TryGetValue(peer, out c) || c.dead) return;
        try
        {
            byte[] body = Encoding.UTF8.GetBytes(msg);
            byte[] frame = new byte[4 + body.Length];
            frame[0] = (byte)body.Length;
            frame[1] = (byte)(body.Length >> 8);
            frame[2] = (byte)(body.Length >> 16);
            frame[3] = (byte)(body.Length >> 24);
            Buffer.BlockCopy(body, 0, frame, 4, body.Length);
            c.stream.Write(frame, 0, frame.Length);
        }
        catch { c.dead = true; }
    }
}
