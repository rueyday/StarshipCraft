using System.Collections.Generic;
using System.Text;
using UnityEngine;

// The pilot's own ships, by name. Kept in PlayerPrefs, one a line as "NAME=ship
// code", and carried by save codes and the browser's second save (SaveGame).
// Whole designs are kept, locked parts and all: loading one holds those back.
public static class ShipShelf
{
    public const string Key = "ships";
    public const int Most = 24, MostBlocks = ShipBlueprint.MaxBlocks, NameLength = 16;
    const int MostText = 120000; // the whole shelf: what a save code and the browser can carry. Dozens of the biggest ships

    public class Saved
    {
        public string name, code;
        public ShipBlueprint bp;
    }

    static List<Saved> all;
    static string text;

    public static List<Saved> All { get { if (all == null) { Equipped = 0; Text = PlayerPrefs.GetString(Key, ""); if (Equipped > 0) Store(); } return all; } }
    public static bool Full => All.Count >= Most || text.Length > MostText;

    // The whole shelf, as it is stored. Setting it reads somebody else's: a save code's.
    public static string Text
    {
        get { return All == null ? "" : text; }
        set { all = Parse(value); Equip(); text = Write(all); }
    }

    // Ships from before landing gear are given some. How many, for ShipPicker to say once.
    public static int Equipped;
    static void Equip()
    {
        foreach (var s in all)
        {
            bool given;
            if (!ShipPresets.GiveLanding(s.bp, out given) || !given) continue;
            s.code = NetCodec.Encode(s.bp);
            Equipped++;
        }
    }

    public static void Reload() { all = null; }

    public static bool Add(string name, ShipBlueprint bp)
    {
        if (Full || bp.Blocks.Count > MostBlocks || bp.Blocks.Count < 2) return false;
        All.Add(new Saved { name = FreeName(name), code = NetCodec.Encode(bp), bp = bp.Clone() });
        Store();
        return true;
    }

    public static bool Replace(int i, ShipBlueprint bp)
    {
        if (bp.Blocks.Count > MostBlocks || bp.Blocks.Count < 2) return false;
        if (text.Length - All[i].code.Length > MostText) return false; // as Full: small ships can all be made big ones
        All[i].bp = bp.Clone();
        All[i].code = NetCodec.Encode(bp);
        Store();
        return true;
    }

    public static void Rename(int i, string name)
    {
        name = Clean(name);
        if (name.Length == 0 || name == All[i].name) return;
        All[i].name = "";
        All[i].name = FreeName(name);
        Store();
    }

    public static void Remove(int i) { All.RemoveAt(i); Store(); }

    // The one this design is, or is with its locked parts held back; -1 for neither.
    public static int IndexOf(ShipBlueprint bp)
    {
        for (int i = 0; i < All.Count; i++)
        {
            if (ShipPresets.Same(All[i].bp, bp)) return i;
            if (All[i].bp.Blocks.Count < bp.Blocks.Count) continue; // holding parts back adds none
            var held = All[i].bp.Clone();
            if (Progression.Sanitize(held) > 0 && ShipPresets.Same(held, bp)) return i;
        }
        return -1;
    }

    static void Store()
    {
        text = Write(all);
        PlayerPrefs.SetString(Key, text);
        PlayerPrefs.Save();
    }

    // ── Words and text, no Unity calls (Validate.cs) ─────────────────────────

    // Plain capitals, digits and a little punctuation: what fits a card and the file.
    public static string Clean(string name)
    {
        var sb = new StringBuilder();
        foreach (char ch in (name ?? "").Trim().ToUpperInvariant())
            if ((ch >= 'A' && ch <= 'Z' || ch >= '0' && ch <= '9' || ch == ' ' || ch == '-' || ch == '.' || ch == '\'') && sb.Length < NameLength) sb.Append(ch);
        return sb.ToString().Trim();
    }

    static string FreeName(string want) { return FreeName(want, All); }

    public static string FreeName(string want, List<Saved> taken)
    {
        want = Clean(want);
        if (want.Length == 0) want = "MY SHIP";
        string name = want;
        for (int n = 2; taken.Exists(s => s.name == name); n++)
        {
            string tail = " " + n;
            name = want.Substring(0, Mathf.Min(want.Length, NameLength - tail.Length)).TrimEnd() + tail;
        }
        return name;
    }

    public static string Write(List<Saved> ships)
    {
        var sb = new StringBuilder();
        foreach (var s in ships)
        {
            if (sb.Length > 0) sb.Append('\n');
            sb.Append(s.name).Append('=').Append(s.code);
        }
        return sb.ToString();
    }

    // Never trusted: anything that isn't a named, whole ship is left out.
    public static List<Saved> Parse(string text)
    {
        var list = new List<Saved>();
        foreach (string line in (text ?? "").Split('\n'))
        {
            int eq = line.IndexOf('=');
            if (eq < 0 || list.Count >= Most) continue;
            var bp = NetCodec.Decode(line.Substring(eq + 1).Trim());
            if (bp == null || bp.Blocks.Count < 2 || bp.Blocks.Count > MostBlocks) continue;
            list.Add(new Saved { name = FreeName(line.Substring(0, eq), list), code = NetCodec.Encode(bp), bp = bp });
        }
        return list;
    }
}
