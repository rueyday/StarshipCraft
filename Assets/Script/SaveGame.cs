using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

// Everything a pilot has earned, as one string: the save code in Settings, and
// on the web a second copy in the page's localStorage.
//
// PlayerPrefs stays the real save. In a browser it is a file in IndexedDB,
// written a moment later than asked and filed under the page's address, so a
// closed tab or a moved page can lose it. The mirror is written at once and
// under a fixed name; at startup whichever copy is further along wins.
//
// A save that goes BACKWARD on purpose (a reset, or a pasted code) starts a new
// `epoch`, which outranks any amount of progress. Without it the mirror would
// undo every reset on the next load.
public class SaveData
{
    public const string Prefix = "SCS1-";
    public const int MaxXp = 999999, MaxCredits = 999999;
    const int MaxCounter = 1000000000, MaxCode = 250000, MaxFlag = 48;

    public int epoch, seq;        // which copy is newer; meaningless in a pasted code
    public int xp, credits, missions;
    public bool mk3;
    public string flags = "";     // '|'-joined, as Campaign keeps them
    public string ship = "";      // a NetCodec ship code, "" for none
    public bool shelved;          // the code had a shelf in it
    public string shelf = "";     // the pilot's saved ships, as ShipShelf writes them
    public bool stocked;          // the code had a hold in it
    public string craft = "";     // raw materials and what they can make, as Crafting writes them

    public bool SameProgress(SaveData o) => o != null && xp == o.xp && credits == o.credits &&
        missions == o.missions && mk3 == o.mk3 && flags == o.flags && ship == o.ship && shelf == o.shelf && craft == o.craft;

    // Neither ever falls in play, so if one did the player reset something.
    public bool WentBackFrom(SaveData o) => o != null && (xp < o.xp || missions < o.missions);

    public bool Beats(SaveData o)
    {
        if (epoch != o.epoch) return epoch > o.epoch;
        if (missions != o.missions) return missions > o.missions;
        if (xp != o.xp) return xp > o.xp;
        return seq > o.seq;       // same progress: the later purchases and design
    }

    // ── The string: prefix + base64url(fields, then a checksum of them) ───────

    public string Encode()
    {
        var b = new List<byte>();
        Put(b, epoch); Put(b, seq); Put(b, xp); Put(b, credits); Put(b, missions);
        Put(b, mk3 ? 1 : 0);

        string[] f = flags.Length > 0 ? flags.Split('|') : new string[0];
        Put(b, f.Length);
        foreach (var s in f) PutText(b, s);

        PutShip(b, NetCodec.Decode(ship));
        // Last, and only read if it is there: codes from before the shelf still load.
        var own = ShipShelf.Parse(shelf);
        Put(b, own.Count);
        foreach (var o in own) { PutText(b, o.name); PutShip(b, o.bp); }
        // And after that, by the same rule, the hold and the recipes known.
        int[] have; bool[] knows;
        Crafting.Parse(craft, out have, out knows);
        PutList(b, have.Length, i => have[i] > 0, i => { Put(b, i); Put(b, have[i]); });
        PutList(b, knows.Length, i => knows[i], i => Put(b, i));

        uint sum = Checksum(b, b.Count);
        for (int i = 0; i < 4; i++) b.Add((byte)(sum >> (8 * i)));
        return Prefix + Convert.ToBase64String(b.ToArray())
            .TrimEnd('=').Replace('+', '-').Replace('/', '_');
    }

    // Null for anything that isn't a whole, undamaged save code. Values are
    // clamped, never trusted: the checksum catches accidents, not cheats.
    public static SaveData Decode(string code)
    {
        if (string.IsNullOrEmpty(code) || code.Length > MaxCode) return null;
        var clean = new StringBuilder(code.Length); // mail and chat wrap long lines
        foreach (char c in code) if (!char.IsWhiteSpace(c)) clean.Append(c);
        code = clean.ToString();
        if (!code.StartsWith(Prefix, StringComparison.Ordinal)) return null;
        try
        {
            string t = code.Substring(Prefix.Length).Replace('-', '+').Replace('_', '/');
            byte[] b = Convert.FromBase64String(t.PadRight((t.Length + 3) / 4 * 4, '='));
            int end = b.Length - 4;
            if (end <= 0) return null;
            uint sum = 0;
            for (int i = 0; i < 4; i++) sum |= (uint)b[end + i] << (8 * i);
            if (sum != Checksum(b, end)) return null;

            int at = 0;
            var d = new SaveData();
            d.epoch    = Clamp(Get(b, ref at, end), MaxCounter);
            d.seq      = Clamp(Get(b, ref at, end), MaxCounter);
            d.xp       = Clamp(Get(b, ref at, end), MaxXp);
            d.credits  = Clamp(Get(b, ref at, end), MaxCredits);
            d.missions = Clamp(Get(b, ref at, end), StoryData.MissionCount);
            d.mk3      = Get(b, ref at, end) != 0;

            var keep = new List<string>();
            for (int n = Get(b, ref at, end); n > 0; n--)
            {
                string s = GetText(b, ref at, end);
                if (s.Length > 0 && s.Length <= MaxFlag && s.IndexOf('|') < 0 && !keep.Contains(s)) keep.Add(s);
            }
            d.flags = string.Join("|", keep.ToArray());

            d.ship = GetShip(b, ref at, end);
            if (at < end)
            {
                var sb = new StringBuilder();
                for (int n = Get(b, ref at, end); n > 0; n--)
                    sb.Append(GetText(b, ref at, end).Replace('\n', ' ').Replace('=', ' ')).Append('=').Append(GetShip(b, ref at, end)).Append('\n');
                d.shelved = true;
                d.shelf = ShipShelf.Write(ShipShelf.Parse(sb.ToString()));
            }
            if (at < end)
            {
                var sb = new StringBuilder();
                for (int n = Get(b, ref at, end); n > 0; n--) sb.Append(Get(b, ref at, end)).Append(':').Append(Get(b, ref at, end)).Append(',');
                sb.Append('|');
                for (int n = Get(b, ref at, end); n > 0; n--) sb.Append(Get(b, ref at, end)).Append(',');
                int[] have; bool[] knows; // through its own reader, which drops what doesn't exist and clamps the rest
                Crafting.Parse(sb.ToString(), out have, out knows);
                d.stocked = true;
                d.craft = Crafting.Write(have, knows);
            }
            return d;
        }
        catch (Exception) { return null; }
    }

    static void PutList(List<byte> b, int many, Func<int, bool> has, Action<int> put)
    {
        int n = 0;
        for (int i = 0; i < many; i++) if (has(i)) n++;
        Put(b, n);
        for (int i = 0; i < many; i++) if (has(i)) put(i);
    }

    static void PutText(List<byte> b, string s)
    {
        byte[] raw = Encoding.UTF8.GetBytes(s);
        Put(b, raw.Length);
        b.AddRange(raw);
    }

    static string GetText(byte[] b, ref int at, int end)
    {
        int len = Get(b, ref at, end);
        if (len < 0 || len > end - at) throw new FormatException();
        at += len;
        return Encoding.UTF8.GetString(b, at - len, len);
    }

    static void PutShip(List<byte> b, ShipBlueprint bp)
    {
        if (bp != null && bp.Big) { Put(b, Whole); PutText(b, NetCodec.Encode(bp)); return; } // already as tight as it gets
        Put(b, bp == null ? 0 : bp.Blocks.Count + (bp.Trimmed ? 1 : 0)); // the core counts, so 0 is "no design"
        if (bp == null) return;
        if (bp.Trimmed) // goes in as one more block
        {
            PutSigned(b, bp.Ballast.x); PutSigned(b, bp.Ballast.y); PutSigned(b, bp.Ballast.z);
            Put(b, TrimMark);
            PutSigned(b, bp.Yaw); PutSigned(b, bp.Pitch);
        }
        foreach (var kv in bp.Blocks)
        {
            if (kv.Key == Vector3Int.zero) continue;
            PutSigned(b, kv.Key.x); PutSigned(b, kv.Key.y); PutSigned(b, kv.Key.z);
            var d = kv.Value;
            Put(b, (int)d.type * 4 + d.mk + (d.Plain ? 0 : More));
            if (!d.Plain) { Put(b, d.mat); Put(b, (int)d.shape); Put(b, d.turn); }
        }
    }

    const int More = 1024, TrimMark = 2048, Whole = 1 << 20; // added to a block's number: three more follow; and not a block at all

    static string GetShip(byte[] b, ref int at, int end)
    {
        int blocks = Get(b, ref at, end);
        if (blocks <= 0) return "";
        if (blocks == Whole)
        {
            var big = NetCodec.Decode(GetText(b, ref at, end));
            return big == null ? "" : NetCodec.Encode(big);
        }
        var sb = new StringBuilder(NetCodec.Prefix);
        for (int i = 1; i < blocks; i++)
        {
            int x = GetSigned(b, ref at, end), y = GetSigned(b, ref at, end), z = GetSigned(b, ref at, end), def = Get(b, ref at, end);
            if (def == TrimMark) sb.Append("T.");
            sb.Append(x).Append('.').Append(y).Append('.').Append(z).Append('.');
            if (def == TrimMark) { sb.Append(GetSigned(b, ref at, end)).Append('.').Append(GetSigned(b, ref at, end)).Append(';'); continue; }
            bool more = def >= More;
            if (more) def -= More;
            sb.Append(def / 4).Append('.').Append(def % 4);
            if (more) sb.Append('.').Append(Get(b, ref at, end)).Append('.').Append(Get(b, ref at, end)).Append('.').Append(Get(b, ref at, end));
            sb.Append(';');
        }
        // Through the ship codec: it drops loose blocks and unknown parts.
        var bp = NetCodec.Decode(sb.ToString());
        return bp == null ? "" : NetCodec.Encode(bp);
    }

    static int Clamp(int v, int max) => v < 0 ? 0 : v > max ? max : v;

    static void Put(List<byte> b, int value)
    {
        uint v = (uint)value;
        while (v >= 128) { b.Add((byte)(v | 128)); v >>= 7; }
        b.Add((byte)v);
    }
    static void PutSigned(List<byte> b, int v) => Put(b, (v << 1) ^ (v >> 31)); // small either side of 0

    static int Get(byte[] b, ref int at, int end)
    {
        uint v = 0;
        for (int shift = 0; shift < 35; shift += 7)
        {
            if (at >= end) throw new FormatException();
            byte c = b[at++];
            v |= (uint)(c & 127) << shift;
            if (c < 128) return (int)v;
        }
        throw new FormatException();
    }
    static int GetSigned(byte[] b, ref int at, int end)
    {
        uint v = (uint)Get(b, ref at, end);
        return (int)(v >> 1) ^ -(int)(v & 1);
    }

    static uint Checksum(IList<byte> b, int count) // FNV-1a
    {
        uint h = 2166136261;
        for (int i = 0; i < count; i++) h = unchecked((h ^ b[i]) * 16777619);
        return h;
    }
}

public static class SaveGame
{
    // Progression's and Campaign's own keys (Validate.cs checks they still match).
    public const string KeyXp = "prog_xp", KeyCredits = "prog_credits", KeyMissions = "campaign",
                        KeyMk3 = "campaign_mk3", KeyFlags = "campaign_flags", KeyShip = "ship";
    const string KeyEpoch = "save_epoch", KeySeq = "save_seq";

    static SaveData last;   // what the mirror holds
    static float nextLook;

    // What the pilot has right now, bought but not yet flown parts included.
    public static SaveData Current()
    {
        var d = new SaveData
        {
            epoch = PlayerPrefs.GetInt(KeyEpoch, 0),
            seq = PlayerPrefs.GetInt(KeySeq, 0),
            xp = Progression.Xp,
            credits = Progression.Credits,
            missions = Campaign.Unlocked,
            mk3 = Campaign.Mk3Unlocked,
            flags = PlayerPrefs.GetString(KeyFlags, ""),
            shelf = ShipShelf.Text,
            craft = Crafting.Text,
        };
        var bp = GameManager.Instance != null ? GameManager.Instance.PlayerBlueprint : null;
        d.ship = bp != null && bp.Engines > 0 ? CodeOf(bp) : PlayerPrefs.GetString(KeyShip, "");
        return d;
    }

    // Asked for every second on the web, and a capital ship is a lot to write out.
    static ShipBlueprint written;
    static int writtenAt;
    static string writtenCode;
    static string CodeOf(ShipBlueprint bp)
    {
        if (bp == written && bp.Version == writtenAt) return writtenCode;
        written = bp;
        writtenAt = bp.Version;
        return writtenCode = NetCodec.Encode(bp);
    }

    // Call before anything reads the saved ship. Does nothing off the web.
    public static void Boot()
    {
        if (!Web.Active) return;
        last = null;
        var mine = Current();
        var mirror = SaveData.Decode(Web.LoadMirror());
        if (mirror != null && mirror.Beats(mine)) { Write(mirror); mine = mirror; }
        // Returning players only: Firefox asks the player, and a first visit is no time for it.
        if (mine.xp > 0 || mine.missions > 0) Web.KeepStorage();
        new GameObject("SaveMirror").AddComponent<SaveMirror>();
    }

    // Replace this pilot with a pasted one. The caller reloads the ship.
    public static void Import(SaveData d)
    {
        d.epoch = PlayerPrefs.GetInt(KeyEpoch, 0) + 1;
        d.seq = PlayerPrefs.GetInt(KeySeq, 0) + 1;
        if (!d.shelved) d.shelf = ShipShelf.Text; // an old code: keep the ships on this one
        if (!d.stocked) d.craft = Crafting.Text;  // and the hold
        Write(d);
        last = d;
        Web.SaveMirror(d.Encode());
    }

    static void Write(SaveData d)
    {
        PlayerPrefs.SetInt(KeyEpoch, d.epoch);
        PlayerPrefs.SetInt(KeySeq, d.seq);
        PlayerPrefs.SetInt(KeyXp, d.xp);
        PlayerPrefs.SetInt(KeyCredits, d.credits);
        PlayerPrefs.SetInt(KeyMissions, d.missions);
        PlayerPrefs.SetInt(KeyMk3, d.mk3 ? 1 : 0);
        PlayerPrefs.SetString(KeyFlags, d.flags);
        PlayerPrefs.SetString(KeyShip, d.ship);
        PlayerPrefs.SetString(ShipShelf.Key, d.shelf);
        PlayerPrefs.SetString(Crafting.Key, d.craft);
        PlayerPrefs.Save();
        ShipShelf.Reload();
        Crafting.Reload();
        Progression.Reload();
        Campaign.Reload();
    }

    // Every frame on the web, paused or not. The cheap numbers catch a reset, a
    // kill or a purchase at once; flags and the design are looked at each second.
    public static void Tick()
    {
        if (last != null && Time.unscaledTime < nextLook && Progression.Xp == last.xp &&
            Progression.Credits == last.credits && Campaign.Unlocked == last.missions) return;
        nextLook = Time.unscaledTime + 1f;

        var now = Current();
        if (now.SameProgress(last)) return;
        bool reset = now.WentBackFrom(last);
        if (reset) now.epoch++;
        now.seq++;
        // Keep PlayerPrefs in step, so whichever copy survives has the parts
        // along with the credits that paid for them.
        PlayerPrefs.SetInt(KeyEpoch, now.epoch);
        PlayerPrefs.SetInt(KeySeq, now.seq);
        PlayerPrefs.SetString(KeyShip, now.ship);
        PlayerPrefs.SetString(Crafting.Key, now.craft);
        if (reset) PlayerPrefs.Save();
        last = now;
        Web.SaveMirror(now.Encode());
    }
}

public class SaveMirror : MonoBehaviour
{
    void Update() { SaveGame.Tick(); }
}
