using System.Collections.Generic;
using System.Text;
using UnityEngine;

// Scene bridge for NetSession. Pumps the transport each frame, streams the
// player's flight state, and materializes the rest of the crew as friendly
// avatar ships. With shared combat the HOST also owns the sky: it streams
// every NPC it spawns, and crewmates in the host's zone see them as enemy
// avatars they can shoot. Damage is reported to whoever owns the target
// (the host for NPCs, each pilot for their own hull), so hits land on real
// blocks and the "never die, only stranded" rule still holds per pilot.
//
// What stays local: asteroids (belt dressing and mining), story mode, and
// hostiles in any zone the host is NOT in — fly off alone and your machine
// spawns its own sky again, the way the beta did.
public class NetLink : MonoBehaviour
{
    public static NetLink Instance { get; private set; }
    public NetSession Session { get; private set; } = new NetSession(new TcpTransport());

    public bool Active => Session.Active;
    public bool IsHost => Session.Active && Session.IsHost;
    public int CrewCount => Session.Active ? Session.Remotes.Count + 1 : 1;
    public string HostZone => Session.Active && !Session.IsHost ? Session.HostZone : "";
    public bool ViaSteam { get; private set; }

    // A client standing in the host's sky: NPCs come from the host, not here.
    public bool ClientInHostZone(string zone) =>
        Session.Active && !Session.IsHost && Session.HostZone == zone;

    // Crew avatars (by player id) and NPC avatars (by host NPC id).
    readonly Dictionary<int, Ship> avatars = new Dictionary<int, Ship>();
    readonly Dictionary<int, string> avatarCodes = new Dictionary<int, string>();
    readonly Dictionary<int, Ship> npcAvatars = new Dictionary<int, Ship>();
    readonly Dictionary<int, string> npcAvatarCodes = new Dictionary<int, string>();
    readonly Dictionary<int, NetSession.Remote> npcs = new Dictionary<int, NetSession.Remote>();
    readonly Dictionary<int, Faction> npcFactions = new Dictionary<int, Faction>();
    readonly Dictionary<Ship, string> avatarTargets = new Dictionary<Ship, string>(); // "P1" / "N7"
    readonly List<int> scratch = new List<int>();
    readonly float[] state = new float[10];

    // Host: what we last told the crew about each NPC's hull.
    readonly Dictionary<int, int> npcSentBlocks = new Dictionary<int, int>();
    float npcStreamT;
    int lastOwnBlocks = -1;
    bool wasActive;

    const float NpcStale = 1.5f; // seconds without state → the host lost it

    void Awake()
    {
        Instance = this;
        SteamNet.OnJoinRequested = id => JoinSteam(id);
    }

    void Start()
    {
        // Launched from a Steam invite while the game wasn't running.
        ulong lobby = SteamNet.LaunchLobbyArg();
        if (lobby != 0 && SteamNet.Available) JoinSteam(lobby);
    }

    void OnDestroy() => Session.Shutdown();

    // ── Session control (the menu calls these) ──────────────────────────────

    public bool HostLan()
    {
        Session.Shutdown();
        Session = new NetSession(new TcpTransport());
        ViaSteam = false;
        return Session.StartHost();
    }

    public bool JoinLan(string ip)
    {
        Session.Shutdown();
        Session = new NetSession(new TcpTransport());
        ViaSteam = false;
        return Session.Join(ip);
    }

    public bool HostSteam(bool isPublic)
    {
        var t = SteamNet.CreateTransport();
        if (t == null) return false;
        Session.Shutdown();
        Session = new NetSession(t);
        ViaSteam = true;
        return Session.StartHost(isPublic ? "public" : "friends");
    }

    public bool JoinSteam(ulong lobby)
    {
        var t = SteamNet.CreateTransport();
        if (t == null) return false;
        Session.Shutdown();
        Session = new NetSession(t);
        ViaSteam = true;
        if (!Session.Join(lobby.ToString())) return false;
        if (GameManager.Instance != null) GameManager.Instance.OnNetJoined();
        return true;
    }

    public void Disconnect() => Session.Shutdown();

    // ── Per frame ────────────────────────────────────────────────────────────

    void Update()
    {
        SteamNet.RunCallbacks();
        var gm = GameManager.Instance;
        if (gm == null) return;

        if (!Session.Active)
        {
            if (wasActive) Cleanup(gm); // host left / we disconnected: no ghosts
            wasActive = false;
            return;
        }
        wasActive = true;

        float[] outState = null;
        var me = gm.PlayerShip;
        if (me != null && me.Body != null)
        {
            var t = me.transform;
            Vector3 v = me.Body.isKinematic ? Vector3.zero : me.Body.velocity;
            state[0] = t.position.x; state[1] = t.position.y; state[2] = t.position.z;
            state[3] = t.rotation.x; state[4] = t.rotation.y;
            state[5] = t.rotation.z; state[6] = t.rotation.w;
            state[7] = v.x; state[8] = v.y; state[9] = v.z;
            outState = state;

            // Lost a block? Tell the crew what the hull looks like now.
            if (me.BlockCount != lastOwnBlocks)
            {
                lastOwnBlocks = me.BlockCount;
                Session.SetLocalShipCode(NetCodec.Encode(me.Blueprint));
            }
        }
        else lastOwnBlocks = -1;

        Session.Pump(Time.realtimeSinceStartupAsDouble, gm.ZoneName, outState);
        if (!Session.Active) { Cleanup(gm); wasActive = false; return; }

        if (Session.IsHost) StreamNpcs(gm);
        foreach (var msg in Session.Inbox) HandleGame(gm, msg);
        SyncAvatars(gm);
        SyncNpcAvatars(gm);
    }

    void Cleanup(GameManager gm)
    {
        foreach (var kv in avatars) DropShip(gm, kv.Value);
        foreach (var kv in npcAvatars) DropShip(gm, kv.Value);
        avatars.Clear(); avatarCodes.Clear();
        npcAvatars.Clear(); npcAvatarCodes.Clear();
        npcs.Clear(); npcFactions.Clear(); avatarTargets.Clear();
        npcSentBlocks.Clear();
        lastOwnBlocks = -1;
    }

    void DropShip(GameManager gm, Ship s)
    {
        if (s == null) return;
        avatarTargets.Remove(s);
        gm.Ships.Remove(s);
        Destroy(s.gameObject);
    }

    // ── Host: stream the sky ─────────────────────────────────────────────────

    void StreamNpcs(GameManager gm)
    {
        // A late joiner needs every hull we've already announced.
        if (Session.Joined.Count > 0) npcSentBlocks.Clear();

        npcStreamT -= Time.deltaTime;
        bool tick = npcStreamT <= 0f;
        if (tick) npcStreamT = 0.1f;

        foreach (var s in gm.Ships)
        {
            if (s == null || s.NetId <= 0 || s.RemoteAvatar) continue;
            int sent;
            if (!npcSentBlocks.TryGetValue(s.NetId, out sent) || sent != s.BlockCount)
            {
                npcSentBlocks[s.NetId] = s.BlockCount;
                Session.SendGame("NB|0|" + s.NetId + "|" + (int)s.faction + "|" + NetCodec.Encode(s.Blueprint));
            }
            if (!tick || s.Body == null) continue;
            var t = s.transform;
            Vector3 v = s.Body.isKinematic ? Vector3.zero : s.Body.velocity;
            state[0] = t.position.x; state[1] = t.position.y; state[2] = t.position.z;
            state[3] = t.rotation.x; state[4] = t.rotation.y;
            state[5] = t.rotation.z; state[6] = t.rotation.w;
            state[7] = v.x; state[8] = v.y; state[9] = v.z;
            var sb = new StringBuilder("NS|0|").Append(s.NetId).Append('|').Append(gm.ZoneName).Append('|');
            NetSession.AppendState(sb, state);
            Session.SendGame(sb.ToString());
        }
    }

    // GameManager.OnShipDestroyed, host only: the kill, and who gets paid.
    public void OnNpcDestroyed(Ship s)
    {
        if (!IsHost || s.NetId <= 0) return;
        npcSentBlocks.Remove(s.NetId);
        int score = s.faction == Faction.Enemy ? s.scoreValue : 0;
        Session.SendGame("NX|0|" + s.NetId + "|" + s.LastHitBy + "|" + score);
    }

    // ── Everyone: report what you did to someone else's ship ─────────────────

    // Bullet hit an avatar: tell its owner where, in the avatar's own frame.
    public void ReportHit(Ship avatar, Vector3 worldPoint, int hits)
    {
        string target;
        if (!Session.Active || !avatarTargets.TryGetValue(avatar, out target)) return;
        Vector3 l = avatar.transform.InverseTransformPoint(worldPoint);
        Session.SendGame("D|" + Session.LocalId + "|" + target + "|" + hits + "|" + NetSession.Vec(l.x, l.y, l.z));
    }

    // A shot left a real gun here; everyone else draws a cosmetic bolt.
    public void ReportFire(Ship shooter, Vector3 pos, Vector3 vel, int damage)
    {
        if (!Session.Active || Session.LocalId < 0 || shooter.RemoteAvatar) return;
        // Clients report only their own gun; the host reports its NPCs too.
        if (shooter.faction != Faction.Player && !Session.IsHost) return;
        var gm = GameManager.Instance;
        string zone = gm != null ? gm.ZoneName : "SPACE";
        // Trailing field: which NPC fired (0 = the player's own gun), so the
        // receiver can let the bolt leave that avatar instead of hitting it.
        Session.SendGame("F|" + Session.LocalId + "|" + (int)shooter.faction + "|" + zone + "|" +
                         NetSession.Vec(pos.x, pos.y, pos.z) + "|" + NetSession.Vec(vel.x, vel.y, vel.z) + "|" +
                         damage + "|" + shooter.NetId);
    }

    // ── Inbound game messages ────────────────────────────────────────────────

    void HandleGame(GameManager gm, string msg)
    {
        string[] f = msg.Split('|');
        if (f.Length < 3) return;
        int a, b;
        switch (f[0])
        {
            case "NB": // NB|0|npcId|faction|code
                if (f.Length < 5 || !int.TryParse(f[2], out a) || !int.TryParse(f[3], out b)) return;
                NpcState(a).shipCode = f[4];
                npcFactions[a] = (Faction)b;
                break;

            case "NS": // NS|0|npcId|zone|p|r|v
                if (f.Length < 7 || !int.TryParse(f[2], out a)) return;
                var r = NpcState(a);
                r.zone = f[3];
                r.lastRx = Time.realtimeSinceStartupAsDouble;
                NetSession.ParseState(f, 4, r);
                break;

            case "NX": // NX|0|npcId|killerId|score
                if (f.Length < 5 || !int.TryParse(f[2], out a) || !int.TryParse(f[3], out b)) return;
                {
                    Ship av;
                    if (npcAvatars.TryGetValue(a, out av) && av != null)
                        FX.Explosion(av.transform.position, FX.Accent(av.faction), 1.6f);
                    npcs.Remove(a);
                    int score;
                    if (b == Session.LocalId && int.TryParse(f[4], out score) && score > 0) gm.AddScore(score);
                }
                break;

            case "D": // D|sender|target|hits|lx,ly,lz
                if (f.Length < 5 || !int.TryParse(f[1], out a) || !int.TryParse(f[3], out b)) return;
                ApplyDamage(gm, a, f[2], b, f[4]);
                break;

            case "F": // F|sender|faction|zone|p|v|dmg
                if (f.Length < 7 || !int.TryParse(f[1], out a) || a == Session.LocalId) return;
                if (f[3] != gm.ZoneName) return;
                {
                    int fac, dmg;
                    float px, py, pz, vx, vy, vz;
                    if (!int.TryParse(f[2], out fac) || !NetSession.ParseVec(f[4], out px, out py, out pz) ||
                        !NetSession.ParseVec(f[5], out vx, out vy, out vz)) return;
                    if (!int.TryParse(f[6], out dmg)) dmg = 1;
                    // The bolt leaves the shooter's avatar here, which may sit a
                    // little off the true muzzle — ignore that hull so the shot
                    // doesn't die inside it.
                    int npcId = 0;
                    if (f.Length >= 8) int.TryParse(f[7], out npcId);
                    Ship shooter;
                    if (npcId > 0) npcAvatars.TryGetValue(npcId, out shooter);
                    else avatars.TryGetValue(a, out shooter);
                    Collider owner = shooter != null ? shooter.GetComponent<Collider>() : null;
                    Bullet.Spawn(new Vector3(px, py, pz), new Vector3(vx, vy, vz), (Faction)fac,
                                 owner, dmg, dmg > 1 ? 1.6f : 1f, true);
                }
                break;
        }
    }

    NetSession.Remote NpcState(int id)
    {
        NetSession.Remote r;
        if (!npcs.TryGetValue(id, out r)) { r = new NetSession.Remote { id = id }; npcs[id] = r; }
        return r;
    }

    void ApplyDamage(GameManager gm, int sender, string target, int hits, string local)
    {
        float lx, ly, lz;
        if (target.Length < 2 || !NetSession.ParseVec(local, out lx, out ly, out lz)) return;
        Vector3 l = new Vector3(lx, ly, lz);

        if (target[0] == 'P')
        {
            var me = gm.PlayerShip;
            if (me == null || me.Body == null) return;
            gm.OnPlayerDamaged(me.transform.TransformDirection(l).normalized);
            me.TakeHit(me.transform.TransformPoint(l), Mathf.Max(1, hits));
            return;
        }
        if (target[0] == 'N' && Session.IsHost)
        {
            int id;
            if (!int.TryParse(target.Substring(1), out id)) return;
            foreach (var s in gm.Ships)
            {
                if (s == null || s.NetId != id || s.RemoteAvatar) continue;
                s.LastHitBy = sender;
                s.TakeHit(s.transform.TransformPoint(l), Mathf.Max(1, hits));
                return;
            }
        }
    }

    // ── Avatars ──────────────────────────────────────────────────────────────

    void SyncAvatars(GameManager gm)
    {
        // Drop avatars whose pilot left, changed ship, or is in another zone.
        scratch.Clear();
        foreach (var kv in avatars)
        {
            NetSession.Remote r;
            bool keep = kv.Value != null &&
                Session.Remotes.TryGetValue(kv.Key, out r) &&
                r.zone == gm.ZoneName && r.shipCode == avatarCodes[kv.Key];
            if (!keep) scratch.Add(kv.Key);
        }
        foreach (int id in scratch)
        {
            DropShip(gm, avatars[id]);
            avatars.Remove(id);
            avatarCodes.Remove(id);
        }

        // Spawn avatars for crew who just arrived in our zone.
        foreach (var kv in Session.Remotes)
        {
            var r = kv.Value;
            if (avatars.ContainsKey(r.id) || !r.hasState ||
                r.zone != gm.ZoneName || r.shipCode.Length == 0) continue;
            var ship = SpawnAvatar(gm, "Crew" + (r.id + 1), r, Faction.Ally, "P" + r.id);
            if (ship == null) continue;
            avatars[r.id] = ship;
            avatarCodes[r.id] = r.shipCode;
        }
    }

    void SyncNpcAvatars(GameManager gm)
    {
        if (Session.IsHost) return;
        double now = Time.realtimeSinceStartupAsDouble;

        // Forget NPCs the host stopped talking about (despawned on a zone swap).
        scratch.Clear();
        foreach (var kv in npcs) if (kv.Value.hasState && now - kv.Value.lastRx > NpcStale) scratch.Add(kv.Key);
        foreach (int id in scratch) npcs.Remove(id);

        scratch.Clear();
        foreach (var kv in npcAvatars)
        {
            NetSession.Remote r;
            bool keep = kv.Value != null && npcs.TryGetValue(kv.Key, out r) &&
                        r.zone == gm.ZoneName && r.shipCode == npcAvatarCodes[kv.Key];
            if (!keep) scratch.Add(kv.Key);
        }
        foreach (int id in scratch)
        {
            DropShip(gm, npcAvatars[id]);
            npcAvatars.Remove(id);
            npcAvatarCodes.Remove(id);
        }

        foreach (var kv in npcs)
        {
            var r = kv.Value;
            if (npcAvatars.ContainsKey(r.id) || !r.hasState || r.zone != gm.ZoneName ||
                r.shipCode.Length == 0) continue;
            Faction fac;
            if (!npcFactions.TryGetValue(r.id, out fac)) fac = Faction.Enemy;
            var ship = SpawnAvatar(gm, (fac == Faction.Enemy ? "Hostile" : "Wing") + r.id, r, fac, "N" + r.id);
            if (ship == null) continue;
            npcAvatars[r.id] = ship;
            npcAvatarCodes[r.id] = r.shipCode;
        }
    }

    Ship SpawnAvatar(GameManager gm, string name, NetSession.Remote r, Faction fac, string target)
    {
        var bp = NetCodec.Decode(r.shipCode);
        if (bp == null) return null;
        var go = new GameObject(name);
        go.transform.position = new Vector3(r.px, r.py, r.pz);
        var ship = go.AddComponent<Ship>();
        ship.RemoteAvatar = true;
        ship.Init(bp, fac);
        ship.Body.isKinematic = true;
        go.AddComponent<RemotePilot>().Data = r;
        gm.Ships.Add(ship);
        avatarTargets[ship] = target;
        return ship;
    }
}

// Interpolates an avatar toward its last reported state, with a little
// velocity extrapolation so 10 Hz updates still read as smooth flight.
public class RemotePilot : MonoBehaviour
{
    public NetSession.Remote Data;
    Ship ship;

    void Awake() => ship = GetComponent<Ship>();

    void Update()
    {
        if (Data == null) return;
        Vector3 vel = new Vector3(Data.vx, Data.vy, Data.vz);
        Vector3 target = new Vector3(Data.px, Data.py, Data.pz) + vel * 0.1f;
        var rot = new Quaternion(Data.rx, Data.ry, Data.rz, Data.rw);

        if ((transform.position - target).sqrMagnitude > 3600f)
            transform.SetPositionAndRotation(target, rot); // too far — snap
        else
        {
            transform.position = Vector3.Lerp(transform.position, target, Time.deltaTime * 9f);
            transform.rotation = Quaternion.Slerp(transform.rotation, rot, Time.deltaTime * 9f);
        }

        if (ship != null) // engine plume mirrors their speed
            ship.ThrustInput = Mathf.Clamp01(vel.magnitude / 30f);
    }
}
