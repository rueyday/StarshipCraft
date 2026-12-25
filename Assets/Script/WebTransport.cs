using System.Collections.Generic;
#if UNITY_WEBGL && !UNITY_EDITOR
using System.Runtime.InteropServices;
#endif

// NetSession's bytes, carried by the page: WebRTC between two browsers that
// know the same code (WebGLTemplates/Starship/net.js). Not available anywhere
// but in a browser, where Can says so.
public class WebTransport : INetTransport
{
#if UNITY_WEBGL && !UNITY_EDITOR
    [DllImport("__Internal")] static extern int NetCan();
    [DllImport("__Internal")] static extern void NetHost();
    [DllImport("__Internal")] static extern void NetJoin(string code);
    [DllImport("__Internal")] static extern void NetStop();
    [DllImport("__Internal")] static extern void NetSend(string peer, string msg, int sure);
    [DllImport("__Internal")] static extern string NetPoll();
    [DllImport("__Internal")] static extern string NetCode();
    [DllImport("__Internal")] static extern string NetStatus();
    [DllImport("__Internal")] static extern string NetInvited();
    [DllImport("__Internal")] static extern string NetLink();
    public static bool Can => NetCan() != 0;
#else
    static void NetHost() { }
    static void NetJoin(string code) { }
    static void NetStop() { }
    static void NetSend(string peer, string msg, int sure) { }
    static string NetPoll() { return ""; }
    static string NetCode() { return ""; }
    static string NetStatus() { return ""; }
    static string NetInvited() { return ""; }
    static string NetLink() { return ""; }
    public static bool Can => false;
#endif

    // The code in the address the player opened, if a friend sent them a link.
    public static string Invited() { return Can ? NetInvited() : ""; }
    public static string Code() { return Can && NetStatus() == "ready" ? NetCode() : ""; }
    public static string Link() { return Can ? NetLink() : ""; }

    public string Status { get; private set; } = "";

    public bool StartHost(string arg) { NetHost(); return true; }
    public bool Connect(string code) { Status = "Connecting"; NetJoin(code); return true; }
    public void Close() { NetStop(); }
    public void Send(string peer, string msg, bool reliable) { NetSend(peer, msg, reliable ? 1 : 0); }

    // Events are separated by 0x1E and their fields by 0x1F, which nothing we send contains.
    public void Poll(double now, List<NetEvent> events)
    {
        string all = NetPoll();
        if (string.IsNullOrEmpty(all)) return;
        foreach (string one in all.Split('\x1e'))
        {
            string[] f = one.Split(new[] { '\x1f' }, 3);
            if (f.Length < 3) continue;
            events.Add(new NetEvent
            {
                kind = f[0] == "C" ? NetEventKind.Connected : f[0] == "D" ? NetEventKind.Disconnected
                     : f[0] == "F" ? NetEventKind.Failed : NetEventKind.Message,
                peer = f[1], msg = f[2],
            });
        }
    }
}
