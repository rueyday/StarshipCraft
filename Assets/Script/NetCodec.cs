using System.Collections.Generic;
using System.Text;
using UnityEngine;

// Blueprint ↔ "ship code": a compact shareable string ("SC1:x.y.z.type.mk;…").
// A block that is shaped, tilted or made of something says so with three more
// numbers (".mat.shape.turn"); a ship that is trimmed ends "T.x.y.z.yaw.pitch;".
// A capital ship would run to tens of thousands of characters like that, so it has
// a tighter form of its own ("SC2:", see Pack): 2 to 5 thousand, never over 16.
// Used for clipboard sharing (C/V in the shipyard) and for saving your design
// between sessions.
public static class NetCodec
{
    public const string Prefix = "SC1:", BigPrefix = "SC2:";

    public static string Encode(ShipBlueprint bp)
    {
        if (bp.Big && Packs(bp)) return Pack(bp);
        var sb = new StringBuilder(Prefix);
        foreach (var kv in bp.Blocks)
        {
            if (kv.Key == Vector3Int.zero) continue; // the core is implicit
            sb.Append(kv.Key.x).Append('.').Append(kv.Key.y).Append('.').Append(kv.Key.z)
              .Append('.').Append((int)kv.Value.type).Append('.').Append(kv.Value.mk);
            if (!kv.Value.Plain) sb.Append('.').Append(kv.Value.mat).Append('.').Append((int)kv.Value.shape).Append('.').Append(kv.Value.turn);
            sb.Append(';');
        }
        if (bp.Trimmed)
            sb.Append("T.").Append(bp.Ballast.x).Append('.').Append(bp.Ballast.y).Append('.').Append(bp.Ballast.z)
              .Append('.').Append(bp.Yaw).Append('.').Append(bp.Pitch).Append(';');
        return sb.ToString();
    }

    // Returns null when the string isn't a valid ship code. Blocks that don't
    // connect back to the core are pruned rather than rejected.
    public static ShipBlueprint Decode(string code)
    {
        if (string.IsNullOrEmpty(code)) return null;
        if (code.StartsWith(BigPrefix, System.StringComparison.Ordinal)) return Unpack(code);
        if (!code.StartsWith(Prefix)) return null;
        var bp = new ShipBlueprint();
        string[] parts = code.Substring(Prefix.Length).Split(';');
        foreach (var part in parts)
        {
            if (part.Length == 0) continue;
            string[] f = part.Split('.');
            if (f[0] == "T")
            {
                int bx, by, bz, yaw, pitch;
                if (f.Length != 6 || !int.TryParse(f[1], out bx) || !int.TryParse(f[2], out by) || !int.TryParse(f[3], out bz) ||
                    !int.TryParse(f[4], out yaw) || !int.TryParse(f[5], out pitch)) return null;
                bp.SetTrim(new Vector3Int(bx, by, bz), yaw, pitch);
                continue;
            }
            if (f.Length != 5 && f.Length != 8) return null;
            int x, y, z, t, m;
            if (!int.TryParse(f[0], out x) || !int.TryParse(f[1], out y) ||
                !int.TryParse(f[2], out z) || !int.TryParse(f[3], out t) ||
                !int.TryParse(f[4], out m)) return null;
            if (t <= (int)BlockType.Core || t > BlockDef.MaxType ||
                m < 1 || m > BlockDef.MaxMk) return null;
            int mat = 0, shape = 0, turn = 0;
            if (f.Length == 8 && (!int.TryParse(f[5], out mat) || !int.TryParse(f[6], out shape) || !int.TryParse(f[7], out turn))) return null;
            bp.AddRaw(new Vector3Int(x, y, z), new BlockDef((BlockType)t, m, mat, (Shape)shape, turn));
        }
        bp.PruneDisconnected();
        return bp;
    }

    // ── Big ships ────────────────────────────────────────────────────────────
    // "SC2:kinds.runs.trim". Every number is base 64, one or two digits:
    //   kinds — each different block once: type, mark, material (2), shape, turn (2)
    //   runs  — blocks alike in a row toward the nose: x, y, z (each + MaxReach), how many, which kind (2)
    //   trim  — ballast x, y, z, yaw, pitch (2 each, + 2048), or nothing

    const string Digits = "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789-_";
    const int KindSize = 7, RunSize = 6, Middle = 2048;

    static void One(StringBuilder sb, int v) { sb.Append(Digits[v & 63]); }
    static void Two(StringBuilder sb, int v) { sb.Append(Digits[v >> 6 & 63]).Append(Digits[v & 63]); }

    // One digit a coordinate: a ship from before there was a limit may be too long for it.
    static bool Packs(ShipBlueprint bp)
    {
        foreach (var c in bp.Blocks.Keys) if (!ShipBlueprint.Within(c, ShipBlueprint.MaxReach)) return false;
        return true;
    }

    static string Pack(ShipBlueprint bp)
    {
        var cells = new List<Vector3Int>(bp.Blocks.Keys);
        cells.Sort((a, b) => a.y != b.y ? a.y - b.y : a.x != b.x ? a.x - b.x : a.z - b.z);
        var kinds = new List<BlockDef>();
        StringBuilder head = new StringBuilder(BigPrefix), runs = new StringBuilder();
        for (int i = 0; i < cells.Count;)
        {
            Vector3Int c = cells[i];
            BlockDef d = bp.Blocks[c];
            int n = 1;
            if (c == Vector3Int.zero) { i++; continue; } // implicit, as ever
            while (i + n < cells.Count && cells[i + n] == c + new Vector3Int(0, 0, n) && cells[i + n] != Vector3Int.zero && bp.Blocks[cells[i + n]].Same(d)) n++;
            int kind = kinds.FindIndex(k => k.Same(d));
            if (kind < 0)
            {
                kind = kinds.Count;
                kinds.Add(d);
                One(head, (int)d.type); One(head, d.mk); Two(head, d.mat); One(head, (int)d.shape); Two(head, d.turn);
            }
            One(runs, c.x + ShipBlueprint.MaxReach); One(runs, c.y + ShipBlueprint.MaxReach); One(runs, c.z + ShipBlueprint.MaxReach);
            One(runs, n); Two(runs, kind);
            i += n;
        }
        head.Append('.').Append(runs).Append('.');
        if (bp.Trimmed)
            foreach (int v in new[] { bp.Ballast.x, bp.Ballast.y, bp.Ballast.z, bp.Yaw, bp.Pitch }) Two(head, v + Middle);
        return head.ToString();
    }

    static ShipBlueprint Unpack(string code)
    {
        string[] f = code.Substring(BigPrefix.Length).Split('.');
        if (f.Length != 3 || f[0].Length % KindSize != 0 || f[1].Length % RunSize != 0 || f[2].Length != 0 && f[2].Length != 10) return null;
        foreach (string part in f) foreach (char ch in part) if (Digits.IndexOf(ch) < 0) return null;
        var kinds = new List<BlockDef>();
        for (int i = 0; i < f[0].Length; i += KindSize)
        {
            int type = At(f[0], i), mk = At(f[0], i + 1);
            if (type <= (int)BlockType.Core || type > BlockDef.MaxType || mk < 1 || mk > BlockDef.MaxMk) return null;
            kinds.Add(new BlockDef((BlockType)type, mk, Pair(f[0], i + 2), (Shape)At(f[0], i + 4), Pair(f[0], i + 5)));
        }
        var bp = new ShipBlueprint();
        for (int i = 0; i < f[1].Length; i += RunSize)
        {
            int kind = Pair(f[1], i + 4);
            if (kind >= kinds.Count) return null;
            var c = new Vector3Int(At(f[1], i) - ShipBlueprint.MaxReach, At(f[1], i + 1) - ShipBlueprint.MaxReach, At(f[1], i + 2) - ShipBlueprint.MaxReach);
            for (int n = At(f[1], i + 3); n > 0; n--, c.z++)
                if (!bp.AddRaw(c, kinds[kind]) && bp.Blocks.Count >= ShipBlueprint.MaxBlocks) return null; // no yard made this
        }
        if (f[2].Length > 0)
            bp.SetTrim(new Vector3Int(Pair(f[2], 0) - Middle, Pair(f[2], 2) - Middle, Pair(f[2], 4) - Middle), Pair(f[2], 6) - Middle, Pair(f[2], 8) - Middle);
        bp.PruneDisconnected();
        return bp;
    }

    static int At(string s, int i) { return Digits.IndexOf(s[i]); }
    static int Pair(string s, int i) { return At(s, i) * 64 + At(s, i + 1); }
}
