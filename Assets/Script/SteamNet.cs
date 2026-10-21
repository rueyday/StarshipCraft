using System;
using System.Collections.Generic;
using UnityEngine;

// Steam integration: lobbies, friend invites, and relayed P2P transport for
// internet co-op. Everything here is behind STEAMWORKS_NET, which the
// Steamworks.NET package defines automatically for STANDALONE build targets
// (Windows / macOS / Linux). Without the package — or on a phone build — the
// stub at the bottom keeps the rest of the game compiling and LAN co-op
// keeps working; the menu just says Steam is unavailable.
//
// Setup is in README → Multiplayer / Steam. The one thing to change here is
// AppId: 480 is Valve's public test app ("Spacewar"), which lets anyone with
// the Steam client running test lobbies and P2P TODAY. Replace it with your
// own App ID before you ship.
#if STEAMWORKS_NET
using Steamworks;

public static class SteamNet
{
    public const uint AppId = 480; // ← your App ID from partner.steamgames.com
    const string LobbyGameKey = "game", LobbyGameValue = "starshipcraft";

    public static bool Available { get; private set; }
    public static string Status { get; private set; } = "";
    public static string PersonaName { get; private set; } = "";
    public static ulong LocalSteamId { get; private set; }

    // The lobby we're in (0 = none) and who owns it.
    public static ulong LobbyId { get; private set; }
    public static bool IsLobbyOwner =>
        LobbyId != 0 && SteamMatchmaking.GetLobbyOwner(new CSteamID(LobbyId)).m_SteamID == LocalSteamId;

    public class LobbyInfo { public ulong id; public string name; public int members, max; }
    public static readonly List<LobbyInfo> Lobbies = new List<LobbyInfo>();
    public static bool Browsing { get; private set; }

    // A friend accepted an invite / clicked "Join Game" in the overlay.
    public static Action<ulong> OnJoinRequested;

    static Callback<GameLobbyJoinRequested_t> cbJoinRequested;
    static Callback<LobbyChatUpdate_t> cbChatUpdate;
    static Callback<SteamNetworkingMessagesSessionRequest_t> cbSessionRequest;
    static CallResult<LobbyCreated_t> crCreated;
    static CallResult<LobbyEnter_t> crEntered;
    static CallResult<LobbyMatchList_t> crList;
    static SteamTransport transport; // the live transport, fed by the callbacks
    static bool initialised;

    public static void Init()
    {
        if (initialised) return;
        initialised = true;
        try
        {
            // Launched outside Steam with a real App ID → relaunch through
            // Steam so the overlay/ownership work. Never for the test id,
            // never in the editor.
            if (!Application.isEditor && AppId != 480 &&
                SteamAPI.RestartAppIfNecessary(new AppId_t(AppId)))
            {
                Application.Quit();
                return;
            }
            string err;
            var res = SteamAPI.InitEx(out err);
            if (res != ESteamAPIInitResult.k_ESteamAPIInitResultOK)
            {
                Status = "Steam not running (" + res + "): " + err;
                return;
            }
            Available = true;
            PersonaName = SteamFriends.GetPersonaName();
            LocalSteamId = SteamUser.GetSteamID().m_SteamID;
            SteamNetworkingUtils.InitRelayNetworkAccess();

            cbJoinRequested = Callback<GameLobbyJoinRequested_t>.Create(OnGameLobbyJoinRequested);
            cbChatUpdate = Callback<LobbyChatUpdate_t>.Create(OnLobbyChatUpdate);
            cbSessionRequest = Callback<SteamNetworkingMessagesSessionRequest_t>.Create(OnSessionRequest);
            crCreated = CallResult<LobbyCreated_t>.Create(OnLobbyCreated);
            crEntered = CallResult<LobbyEnter_t>.Create(OnLobbyEntered);
            crList = CallResult<LobbyMatchList_t>.Create(OnLobbyList);
            Status = "Steam: " + PersonaName;
        }
        catch (Exception e)
        {
            Available = false;
            Status = "Steam init failed: " + e.Message;
        }
    }

    // Exactly one place pumps Steam callbacks: NetLink.Update.
    public static void RunCallbacks() { if (Available) SteamAPI.RunCallbacks(); }

    public static void Shutdown()
    {
        initialised = false; // a later Init (Play again without domain reload) starts clean
        if (!Available) return;
        LeaveLobby();
        if (cbJoinRequested != null) cbJoinRequested.Dispose();
        if (cbChatUpdate != null) cbChatUpdate.Dispose();
        if (cbSessionRequest != null) cbSessionRequest.Dispose();
        cbJoinRequested = null; cbChatUpdate = null; cbSessionRequest = null;
        crCreated = null; crEntered = null; crList = null;
        transport = null;
        SteamAPI.Shutdown();
        Available = false;
    }

    public static INetTransport CreateTransport()
    {
        if (!Available) return null;
        transport = new SteamTransport();
        return transport;
    }

    // "+connect_lobby <id>" is how Steam launches the game from an invite
    // when it wasn't already running.
    public static ulong LaunchLobbyArg()
    {
        string[] args = Environment.GetCommandLineArgs();
        for (int i = 0; i + 1 < args.Length; i++)
        {
            ulong id;
            if (args[i] == "+connect_lobby" && ulong.TryParse(args[i + 1], out id)) return id;
        }
        return 0;
    }

    public static void InviteFriends()
    {
        if (LobbyId != 0) SteamFriends.ActivateGameOverlayInviteDialog(new CSteamID(LobbyId));
    }

    public static void RefreshLobbies()
    {
        if (!Available || Browsing) return;
        Browsing = true;
        SteamMatchmaking.AddRequestLobbyListStringFilter(LobbyGameKey, LobbyGameValue,
            ELobbyComparison.k_ELobbyComparisonEqual);
        SteamMatchmaking.AddRequestLobbyListDistanceFilter(ELobbyDistanceFilter.k_ELobbyDistanceFilterWorldwide);
        crList.Set(SteamMatchmaking.RequestLobbyList());
    }

    // ── Lobby lifecycle (driven by SteamTransport) ───────────────────────────

    internal static bool CreateLobby(bool isPublic)
    {
        if (!Available || LobbyId != 0) return false;
        var type = isPublic ? ELobbyType.k_ELobbyTypePublic : ELobbyType.k_ELobbyTypeFriendsOnly;
        crCreated.Set(SteamMatchmaking.CreateLobby(type, NetSession.MaxPlayers));
        Status = "Creating lobby…";
        return true;
    }

    internal static bool JoinLobby(ulong id)
    {
        if (!Available || id == 0) return false;
        LeaveLobby();
        crEntered.Set(SteamMatchmaking.JoinLobby(new CSteamID(id)));
        Status = "Joining lobby…";
        return true;
    }

    internal static void LeaveLobby()
    {
        if (LobbyId == 0) return;
        SteamMatchmaking.LeaveLobby(new CSteamID(LobbyId));
        LobbyId = 0;
        SteamFriends.SetRichPresence("connect", "");
    }

    internal static bool IsLobbyMember(ulong steamId)
    {
        if (LobbyId == 0) return false;
        var lobby = new CSteamID(LobbyId);
        int n = SteamMatchmaking.GetNumLobbyMembers(lobby);
        for (int i = 0; i < n; i++)
            if (SteamMatchmaking.GetLobbyMemberByIndex(lobby, i).m_SteamID == steamId) return true;
        return false;
    }

    internal static ulong LobbyOwner() =>
        LobbyId == 0 ? 0 : SteamMatchmaking.GetLobbyOwner(new CSteamID(LobbyId)).m_SteamID;

    static void OnLobbyCreated(LobbyCreated_t r, bool ioFail)
    {
        if (ioFail || r.m_eResult != EResult.k_EResultOK)
        {
            Status = "Lobby failed: " + r.m_eResult;
            if (transport != null) transport.Failed(Status);
            return;
        }
        LobbyId = r.m_ulSteamIDLobby;
        var lobby = new CSteamID(LobbyId);
        SteamMatchmaking.SetLobbyData(lobby, LobbyGameKey, LobbyGameValue);
        SteamMatchmaking.SetLobbyData(lobby, "name", PersonaName + "'s crew");
        SteamMatchmaking.SetLobbyData(lobby, "ver", Application.version);
        SteamMatchmaking.SetLobbyJoinable(lobby, true);
        SteamFriends.SetRichPresence("connect", "+connect_lobby " + LobbyId);
        Status = "Hosting — invite friends from the overlay";
        if (transport != null) transport.LobbyReady(true);
    }

    static void OnLobbyEntered(LobbyEnter_t r, bool ioFail)
    {
        const uint Success = 1; // k_EChatRoomEnterResponseSuccess
        if (ioFail || r.m_EChatRoomEnterResponse != Success)
        {
            Status = "Couldn't join that lobby (" + r.m_EChatRoomEnterResponse + ")";
            if (transport != null) transport.Failed(Status);
            return;
        }
        LobbyId = r.m_ulSteamIDLobby;
        SteamFriends.SetRichPresence("connect", "+connect_lobby " + LobbyId);
        Status = "In lobby — connecting to host";
        if (transport != null) transport.LobbyReady(false);
    }

    static void OnLobbyChatUpdate(LobbyChatUpdate_t r)
    {
        if (r.m_ulSteamIDLobby != LobbyId || transport == null) return;
        const uint Entered = 1; // k_EChatMemberStateChangeEntered; 2|4|8|16 are the ways to leave
        ulong who = r.m_ulSteamIDUserChanged;
        if (who == LocalSteamId) return;
        if ((r.m_rgfChatMemberStateChange & Entered) != 0) transport.MemberEntered(who);
        else transport.MemberLeft(who);
    }

    static void OnGameLobbyJoinRequested(GameLobbyJoinRequested_t r)
    {
        if (OnJoinRequested != null) OnJoinRequested(r.m_steamIDLobby.m_SteamID);
    }

    // The first message from a new peer opens a P2P session; only crew in
    // our lobby get through.
    static void OnSessionRequest(SteamNetworkingMessagesSessionRequest_t r)
    {
        var id = r.m_identityRemote;
        if (!IsLobbyMember(id.GetSteamID().m_SteamID)) return;
        SteamNetworkingMessages.AcceptSessionWithUser(ref id);
    }

    static void OnLobbyList(LobbyMatchList_t r, bool ioFail)
    {
        Browsing = false;
        Lobbies.Clear();
        if (ioFail) return;
        for (int i = 0; i < (int)r.m_nLobbiesMatching; i++)
        {
            var id = SteamMatchmaking.GetLobbyByIndex(i);
            Lobbies.Add(new LobbyInfo
            {
                id = id.m_SteamID,
                name = SteamMatchmaking.GetLobbyData(id, "name"),
                members = SteamMatchmaking.GetNumLobbyMembers(id),
                max = SteamMatchmaking.GetLobbyMemberLimit(id),
            });
        }
    }
}

// Peers are keyed by SteamID64. Messages ride ISteamNetworkingMessages on
// channel 0, which goes through Valve's relay network when a direct route
// fails — so it works through home routers with no port forwarding.
public class SteamTransport : INetTransport
{
    const int Channel = 0;
    const int MaxBatch = 32;

    public string Status { get; private set; } = "";

    bool hosting;
    bool ready;        // lobby created / entered
    string failure = "";
    readonly HashSet<ulong> known = new HashSet<ulong>();
    readonly List<NetEvent> pending = new List<NetEvent>();
    readonly IntPtr[] batch = new IntPtr[MaxBatch];

    public bool StartHost(string arg)
    {
        hosting = true;
        if (!SteamNet.CreateLobby(arg != "friends")) { Status = SteamNet.Status; return false; }
        Status = SteamNet.Status;
        return true;
    }

    public bool Connect(string address)
    {
        ulong lobby;
        if (!ulong.TryParse(address, out lobby) || !SteamNet.JoinLobby(lobby))
        {
            Status = "That isn't a lobby";
            return false;
        }
        hosting = false;
        Status = SteamNet.Status;
        return true;
    }

    public void Close()
    {
        foreach (var id in known)
        {
            var ident = Identity(id);
            SteamNetworkingMessages.CloseSessionWithUser(ref ident);
        }
        known.Clear();
        pending.Clear();
        SteamNet.LeaveLobby();
        ready = false;
        Status = "";
    }

    // ── Fed by SteamNet's callbacks ──────────────────────────────────────────

    internal void LobbyReady(bool asHost)
    {
        ready = true;
        Status = SteamNet.Status;
        if (asHost)
        {
            // Anyone already in (shouldn't be, but harmless).
            return;
        }
        ulong owner = SteamNet.LobbyOwner();
        if (owner != 0) Add(owner);
    }

    internal void Failed(string why)
    {
        failure = why;
        Status = why;
    }

    internal void MemberEntered(ulong who)
    {
        if (hosting) Add(who);
    }

    internal void MemberLeft(ulong who)
    {
        if (!known.Contains(who)) return;
        known.Remove(who);
        var ident = Identity(who);
        SteamNetworkingMessages.CloseSessionWithUser(ref ident);
        pending.Add(new NetEvent { kind = NetEventKind.Disconnected, peer = who.ToString() });
    }

    void Add(ulong who)
    {
        if (known.Contains(who)) return;
        known.Add(who);
        pending.Add(new NetEvent { kind = NetEventKind.Connected, peer = who.ToString() });
    }

    static SteamNetworkingIdentity Identity(ulong steamId)
    {
        var ident = new SteamNetworkingIdentity();
        ident.SetSteamID(new CSteamID(steamId));
        return ident;
    }

    // ── Pump ─────────────────────────────────────────────────────────────────

    public void Poll(double now, List<NetEvent> events)
    {
        if (pending.Count > 0) { events.AddRange(pending); pending.Clear(); }
        if (failure.Length > 0)
        {
            // Lobby creation/join failed: the session shuts down with the reason.
            events.Add(new NetEvent { kind = NetEventKind.Failed, msg = failure });
            known.Clear();
            failure = "";
            return;
        }
        if (!ready) return;

        int n;
        while ((n = SteamNetworkingMessages.ReceiveMessagesOnChannel(Channel, batch, MaxBatch)) > 0)
        {
            for (int i = 0; i < n; i++)
            {
                var m = SteamNetworkingMessage_t.FromIntPtr(batch[i]);
                ulong from = m.m_identityPeer.GetSteamID().m_SteamID;
                if (m.m_cbSize > 0 && (known.Contains(from) || SteamNet.IsLobbyMember(from)))
                {
                    Add(from); // a message can beat the lobby's member notice
                    byte[] data = new byte[m.m_cbSize];
                    System.Runtime.InteropServices.Marshal.Copy(m.m_pData, data, 0, m.m_cbSize);
                    events.Add(new NetEvent
                    {
                        kind = NetEventKind.Message,
                        peer = from.ToString(),
                        msg = System.Text.Encoding.UTF8.GetString(data),
                    });
                }
                SteamNetworkingMessage_t.Release(batch[i]);
            }
            if (n < MaxBatch) break;
        }
    }

    public void Send(string peer, string msg, bool reliable)
    {
        ulong id;
        if (!ulong.TryParse(peer, out id)) return;
        byte[] body = System.Text.Encoding.UTF8.GetBytes(msg);
        IntPtr buf = System.Runtime.InteropServices.Marshal.AllocHGlobal(body.Length);
        try
        {
            System.Runtime.InteropServices.Marshal.Copy(body, 0, buf, body.Length);
            var ident = Identity(id);
            int flags = reliable ? Constants.k_nSteamNetworkingSend_ReliableNoNagle
                                 : Constants.k_nSteamNetworkingSend_UnreliableNoNagle;
            SteamNetworkingMessages.SendMessageToUser(ref ident, buf, (uint)body.Length, flags, Channel);
        }
        finally { System.Runtime.InteropServices.Marshal.FreeHGlobal(buf); }
    }
}

#else

// No Steamworks.NET in this build (phone target, package not installed, or
// the editor's build target isn't Standalone). LAN co-op still works.
public static class SteamNet
{
    public const uint AppId = 480;
    public static bool Available => false;
    public static string Status => "Steam unavailable — install Steamworks.NET (see README)";
    public static string PersonaName => "";
    public static ulong LobbyId => 0;
    public static bool IsLobbyOwner => false;
    public class LobbyInfo { public ulong id; public string name; public int members, max; }
    public static readonly List<LobbyInfo> Lobbies = new List<LobbyInfo>();
    public static bool Browsing => false;
    public static Action<ulong> OnJoinRequested;

    public static void Init() { }
    public static void RunCallbacks() { }
    public static void Shutdown() { }
    public static INetTransport CreateTransport() => null;
    public static ulong LaunchLobbyArg() => 0;
    public static void InviteFriends() { }
    public static void RefreshLobbies() { }
}

#endif
