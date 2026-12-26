using System.Collections.Generic;
using System.Text;
using UnityEngine;

// The nine blocks a pilot has to hand in the shipyard, and the materials used
// lately. Remembered in PlayerPrefs as "type.mk.mat.shape,…|slot|mat,mat".
public static class Hotbar
{
    public const int Slots = 9, Recents = 8;
    const string Saved = "hotbar";

    static BlockDef[] slots; // a Core stands for an empty one
    static readonly List<int> recent = new List<int>();
    static int at;

    public static int Version { get; private set; }
    public static int At { get { Load(); return at; } }
    public static List<int> Recent { get { Load(); return recent; } }
    public static BlockDef Slot(int i) { Load(); return slots[i]; }
    public static BlockDef Hand => Slot(At);
    public static bool Empty(BlockDef d) => d.type == BlockType.Core;

    static void Load() { if (slots == null) Read(PlayerPrefs.GetString(Saved, "")); }

    // Starts with a bit of everything, so shapes and materials are found by using them.
    static BlockDef[] Usual() => new[]
    {
        new BlockDef(BlockType.Hull), new BlockDef(BlockType.Thruster), new BlockDef(BlockType.Steering), new BlockDef(BlockType.Gun), new BlockDef(BlockType.Armor),
        new BlockDef(BlockType.Hull, 1, 0, Shape.Wedge, 0), new BlockDef(BlockType.Hull, 1, Named("Steel"), Shape.Round, 0), new BlockDef(BlockType.Hull, 1, Named("Glass"), Shape.Cube, 0),
        new BlockDef(BlockType.Core),
    };

    static int Named(string mat) { for (int i = 0; i < Mats.Count; i++) if (Mats.Of(i).name == mat) return i; return 0; }

    public static void Read(string s)
    {
        slots = Usual();
        at = 0;
        recent.Clear();
        string[] part = (s ?? "").Split('|');
        if (part.Length != 3) return;
        string[] each = part[0].Split(',');
        for (int i = 0; i < Slots && i < each.Length; i++)
        {
            string[] f = each[i].Split('.');
            int t, mk, mat, shape;
            if (f.Length != 4 || !int.TryParse(f[0], out t) || !int.TryParse(f[1], out mk) || !int.TryParse(f[2], out mat) || !int.TryParse(f[3], out shape)) continue;
            if (t >= 0 && t <= BlockDef.MaxType) slots[i] = new BlockDef((BlockType)t, mk, mat, (Shape)shape, 0);
        }
        int n;
        if (int.TryParse(part[1], out n)) at = Mathf.Clamp(n, 0, Slots - 1);
        foreach (string one in part[2].Split(','))
            if (int.TryParse(one, out n) && n > 0 && n < Mats.Count && recent.Count < Recents && !recent.Contains(n)) recent.Add(n);
    }

    public static string Write()
    {
        Load();
        var sb = new StringBuilder();
        for (int i = 0; i < Slots; i++)
            sb.Append(i > 0 ? "," : "").Append((int)slots[i].type).Append('.').Append(slots[i].mk).Append('.').Append(slots[i].mat).Append('.').Append((int)slots[i].shape);
        sb.Append('|').Append(at).Append('|');
        for (int i = 0; i < recent.Count; i++) sb.Append(i > 0 ? "," : "").Append(recent[i]);
        return sb.ToString();
    }

    static void Changed() { Version++; PlayerPrefs.SetString(Saved, Write()); }

    public static void Choose(int i) { Load(); if (i != at) { at = i; Changed(); } }

    public static void Put(BlockDef d) { Load(); d.turn = 0; slots[at] = d; Changed(); }

    // Picked off the ship: the slot that has it already, or else into the hand.
    public static void Pick(BlockDef d)
    {
        Load();
        d.turn = 0;
        for (int i = 0; i < Slots; i++) if (slots[i].Same(d)) { Choose(i); return; }
        int free = Empty(slots[at]) ? at : System.Array.FindIndex(slots, Empty);
        if (free >= 0) at = free;
        Put(d);
    }

    // A material or a shape goes on the block in hand if that can wear it. If not,
    // onto a hull block in an empty slot, or in its place.
    public static void Wear(int mat, Shape? shape)
    {
        BlockDef d = Hand;
        if (Shapes.Fits(d.type)) { Put(new BlockDef(d.type, d.mk, mat >= 0 ? mat : d.mat, shape ?? d.shape, 0)); return; }
        Pick(new BlockDef(BlockType.Hull, 1, Mathf.Max(mat, 0), shape ?? Shape.Cube, 0));
    }

    public static void Used(int mat)
    {
        Load();
        if (mat <= 0 || recent.Count > 0 && recent[0] == mat) return;
        recent.Remove(mat);
        recent.Insert(0, mat);
        if (recent.Count > Recents) recent.RemoveAt(Recents);
        Changed();
    }
}
