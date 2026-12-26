using System.Collections.Generic;
using System.Text;
using UnityEngine;

// What the pilot carries and what they know how to make. Kept in PlayerPrefs as
// "id:count,id:count|known,known" and carried by save codes and the browser's
// second save (SaveGame), like the ship shelf.
//
// A recipe is paid for once, then the material is known for good, so building,
// rebuilding and repairs never run dry.
public static class Crafting
{
    public const string Key = "crafting";
    public const int Most = 999; // of any one thing

    static int[] have;
    static bool[] known;
    static bool dirty;
    public static int Version { get; private set; } // bumped by every change, for screens that cache
    public static int Loads { get; private set; }   // and by every pilot this has been read for

    static void Load()
    {
        if (have != null) return;
        Parse(PlayerPrefs.GetString(Key, ""), out have, out known);
        Loads++;
    }

    public static void Parse(string s, out int[] counts, out bool[] knows)
    {
        counts = new int[Mats.Raws.Length];
        knows = new bool[Mats.Count];
        string[] half = (s ?? "").Split('|');
        foreach (string one in half[0].Split(','))
        {
            string[] f = one.Split(':');
            int id, n;
            if (f.Length == 2 && int.TryParse(f[0], out id) && int.TryParse(f[1], out n) && id >= 0 && id < counts.Length)
                counts[id] = Mathf.Clamp(n, 0, Most);
        }
        if (half.Length < 2) return;
        foreach (string one in half[1].Split(','))
        {
            int id;
            if (int.TryParse(one, out id) && id > 0 && id < knows.Length) knows[id] = true;
        }
    }

    public static string Write(int[] counts, bool[] knows)
    {
        var sb = new StringBuilder();
        for (int i = 0; i < counts.Length; i++)
            if (counts[i] > 0) { if (sb.Length > 0) sb.Append(','); sb.Append(i).Append(':').Append(counts[i]); }
        sb.Append('|');
        bool first = true;
        for (int i = 0; i < knows.Length; i++)
            if (knows[i]) { if (!first) sb.Append(','); first = false; sb.Append(i); }
        return sb.Length > 1 ? sb.ToString() : ""; // nothing at all is nothing
    }

    // Asked for every second by the browser's second save, so kept until it changes.
    static string text;
    static int textAt = -1;
    public static string Text
    {
        get
        {
            Load();
            if (textAt != Version) { textAt = Version; text = Write(have, known); }
            return text;
        }
    }

    static void Changed() { Version++; dirty = true; }

    // Once in a while, not on every rock: a disk write can be felt.
    public static void Flush()
    {
        if (!dirty) return;
        dirty = false;
        PlayerPrefs.SetString(Key, Text);
        PlayerPrefs.Save();
    }

    // PlayerPrefs was rewritten underneath us (SaveGame).
    public static void Reload() { have = null; dirty = false; Version++; }
    public static void Reset() { PlayerPrefs.DeleteKey(Key); Reload(); }

    // Ever had one: it is in the hold, or it went into something we can make.
    public static bool Found(int raw)
    {
        Load();
        if (have[raw] > 0) return true;
        for (int m = 1; m < known.Length; m++)
            if (known[m]) foreach (int r in Mats.Of(m).raw) if (r == raw) return true;
        return false;
    }

    // Something of the pilot's own making, not one the yard already had.
    public static bool MadeAny { get { Load(); for (int i = 1; i < known.Length; i++) if (known[i]) return true; return false; } }

    // The story asks for a first plate: never let it ask for what isn't there.
    public static void Lend(int mat)
    {
        Load();
        var m = Mats.Of(mat);
        for (int i = 0; i < m.raw.Length; i++) if (have[m.raw[i]] < m.need[i]) Add(m.raw[i], m.need[i] - have[m.raw[i]]);
    }

    public static int Have(int raw) { Load(); return have[raw]; }
    public static bool Known(int mat) { Load(); return mat <= 0 || mat < known.Length && (known[mat] || Mats.Of(mat).Free); }

    // How many went in: a full pocket takes no more.
    public static int Add(int raw, int n)
    {
        Load();
        int was = have[raw];
        have[raw] = Mathf.Clamp(was + n, 0, Most);
        if (have[raw] != was) Changed();
        return have[raw] - was;
    }

    public static bool CanMake(Mat m)
    {
        Load();
        for (int i = 0; i < m.raw.Length; i++) if (have[m.raw[i]] < m.need[i]) return false;
        return true;
    }

    public static bool Make(Mat m)
    {
        if (Known(m.id) || !CanMake(m)) return false;
        for (int i = 0; i < m.raw.Length; i++) have[m.raw[i]] -= m.need[i];
        known[m.id] = true;
        Changed();
        Flush();
        Campaign.Did("CRAFT");
        return true;
    }

    public static int KnownCount { get { int n = 0; for (int i = 1; i < Mats.Count; i++) if (Known(i)) n++; return n; } }
}
