using System.Collections.Generic;
using UnityEngine;

// A small picture of a design, for the ship screens. docs/index.html draws ships
// from their codes in these colours too, so keep the two in step (Validate.cs compares).
public static class ShipPicture
{
    // Seen from above (nose up), and under it from behind. One small texture.
    public static Texture2D Paint(ShipBlueprint bp)
    {
        Vector3Int lo = Vector3Int.zero, hi = Vector3Int.zero;
        foreach (var p in bp.Blocks.Keys) { lo = Vector3Int.Min(lo, p); hi = Vector3Int.Max(hi, p); }
        const int Most = 32; // a pasted code can be any size
        int w = Mathf.Min(hi.x - lo.x + 1, Most), l = Mathf.Min(hi.z - lo.z + 1, Most), t = Mathf.Min(hi.y - lo.y + 1, Most);
        int W = w * Px, H = (l + 1 + t) * Px;
        var px = new Color32[W * H];
        var depth = new int[W * H];
        for (int i = 0; i < depth.Length; i++) depth[i] = int.MaxValue;

        foreach (var kv in bp.Blocks)
        {
            var p = kv.Key - lo;
            if (p.x >= w || p.y >= t || p.z >= l) continue;
            Cell(px, depth, w, p.x, p.z + t + 1, hi.y - kv.Key.y, kv.Value, true);
            Cell(px, depth, w, p.x, p.y, p.z, kv.Value, false);
        }
        var tex = new Texture2D(W, H, TextureFormat.RGBA32, false)
        { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
        tex.SetPixels32(px);
        tex.Apply(false, true);
        return tex;
    }

    const int Px = 8; // to a cell

    // Nearest block wins, and further ones are darker.
    static void Cell(Color32[] px, int[] depth, int w, int cx, int cy, int away, BlockDef def, bool above)
    {
        Color c = Tint(def) * Mathf.Max(0.5f, 1f - away * 0.09f);
        byte[] cut = Shapes.Fits(def.type) && def.shape != Shape.Cube ? Cut(def.shape, def.turn, above) : null;
        for (int y = 0; y < Px; y++)
            for (int x = 0; x < Px; x++)
            {
                int i = (cy * Px + y) * w * Px + cx * Px + x;
                if (away >= depth[i]) continue;
                float lit = cut == null ? 1f : cut[y * Px + x] / 200f;
                if (lit <= 0f) continue;
                depth[i] = away;
                Color o = c * (x == Px - 1 || y == 0 ? 0.55f * lit : lit);
                o.a = 1f;
                px[i] = o;
            }
    }

    // A shape seen square on, from above or from behind: 0 where there is none of
    // it, else how much light it catches (200 is a face turned straight to us).
    static readonly byte[][] cuts = new byte[Shapes.Count * Turn.Count * 2][];
    static byte[] Cut(Shape s, int turn, bool above)
    {
        int key = ((int)s * Turn.Count + turn) * 2 + (above ? 1 : 0);
        if (cuts[key] != null) return cuts[key];
        var cut = new byte[Px * Px];
        var near = new float[Px * Px];
        for (int i = 0; i < near.Length; i++) near[i] = -9f;
        var hull = ShapeMesh.Solid(s, turn);
        // Up and to the left is where the light is, on the page.
        Vector3 light = new Vector3(-0.35f, 0.45f, 0.82f);
        for (int i = 0; i < hull.tris.Length; i += 3)
        {
            Vector3 a = Page(hull.corners[hull.tris[i]], above), b = Page(hull.corners[hull.tris[i + 1]], above), c = Page(hull.corners[hull.tris[i + 2]], above);
            float area = (b.x - a.x) * (c.y - a.y) - (b.y - a.y) * (c.x - a.x);
            if (Mathf.Abs(area) < 1e-5f) continue; // edge on
            Vector3 n = Vector3.Cross(b - a, c - a).normalized;
            if (n.z < 0f) n = -n;
            byte lit = (byte)Mathf.Clamp(200f * (0.3f + 0.7f * Mathf.Max(0f, Vector3.Dot(n, light)) / light.z), 40f, 250f);
            for (int y = 0; y < Px; y++)
                for (int x = 0; x < Px; x++)
                {
                    float u = (x + 0.5f) / Px - 0.5f, v = (y + 0.5f) / Px - 0.5f;
                    float q = ((u - a.x) * (c.y - a.y) - (v - a.y) * (c.x - a.x)) / area, r = ((b.x - a.x) * (v - a.y) - (b.y - a.y) * (u - a.x)) / area;
                    if (q < -1e-4f || r < -1e-4f || q + r > 1.0001f) continue;
                    float z = a.z + (b.z - a.z) * q + (c.z - a.z) * r;
                    if (z <= near[y * Px + x]) continue;
                    near[y * Px + x] = z;
                    cut[y * Px + x] = lit;
                }
        }
        return cuts[key] = cut;
    }

    // Across the page, up it, and out of it toward us.
    static Vector3 Page(Vector3 p, bool above) => above ? new Vector3(p.x, p.z, p.y) : new Vector3(p.x, p.y, -p.z);

    public static Color Tint(BlockDef d)
    {
        if (d.mat > 0)
        {
            var m = Mats.Of(d.mat).color;
            m = Color.Lerp(m, Color.white, 0.12f); // black paint must still show on a dark screen
            m.a = 1f;
            return d.type == BlockType.Armor ? m * 0.8f : m;
        }
        switch (d.type)
        {
            case BlockType.Core:     return new Color(0.75f, 1f, 1f);
            case BlockType.Thruster: return d.mk == 3 ? new Color(0.75f, 0.45f, 1f) : d.mk == 2 ? new Color(0.35f, 0.7f, 1f) : new Color(1f, 0.55f, 0.18f);
            case BlockType.Steering: return new Color(0.2f, 0.8f, 0.75f);
            case BlockType.Gun:      return new Color(1f, 0.4f, 0.36f);
            case BlockType.Cannon:   return new Color(0.9f, 0.22f, 0.3f);
            case BlockType.Armor:    return d.mk == 3 ? new Color(0.85f, 0.65f, 0.3f) : d.mk == 2 ? new Color(0.62f, 0.55f, 0.36f) : new Color(0.45f, 0.43f, 0.36f);
            case BlockType.Shield:   return new Color(0.4f, 0.95f, 0.8f);
            case BlockType.Reactor:  return new Color(1f, 0.8f, 0.3f);
            case BlockType.Missile:  return new Color(0.95f, 0.95f, 0.98f);
            case BlockType.Laser:
            case BlockType.Web:
            case BlockType.Tether:
            case BlockType.Pulse:    return Gear.Tint((Gear.Kind)(d.type - BlockType.Laser));
            case BlockType.Heat:     return new Color(1f, 0.7f, 0.12f);
            case BlockType.Turret:   return new Color(1f, 0.32f, 0.5f);
            case BlockType.Hangar:   return new Color(0.35f, 0.62f, 1f);
            case BlockType.Drive:    return new Color(1f, 0.42f, 0.1f);
            case BlockType.Landing:  return new Color(0.66f, 0.92f, 0.3f);
            default:                 return d.mk == 3 ? new Color(0.78f, 0.76f, 0.95f) : d.mk == 2 ? new Color(0.62f, 0.76f, 0.9f) : new Color(0.46f, 0.54f, 0.66f);
        }
    }

    // ── Pictures of one thing, for the shipyard's palette ────────────────────
    // The real block, seen from over the bow, on nothing. Yours to draw at once:
    // it is blank for a frame or two, then it isn't. Kept, so ask every frame if you like.

    static readonly Dictionary<int, Texture2D> blocks = new Dictionary<int, Texture2D>();
    static Texture2D[] raws;

    public static Texture2D Block(BlockDef d)
    {
        bool shaped = Shapes.Fits(d.type);
        int key = (((int)d.type * 4 + d.mk) * Shapes.Count + (int)d.shape) * Turn.Count + (shaped ? d.turn : 0);
        key = key * Mats.Count + d.mat;
        Texture2D t;
        if (blocks.TryGetValue(key, out t) && t != null) return t;
        // Shaped blocks all to one scale, so a panel looks thin; a gun is all shown.
        return blocks[key] = Studio.Take(d.type.ToString(), at => BlockVisuals.Attach(at, d, Faction.Player, Vector3Int.zero), shaped ? 9f : 0.9f);
    }

    public static Texture2D Raw(int raw)
    {
        if (raws == null) raws = new Texture2D[Mats.Raws.Length];
        raw = Mathf.Clamp(raw, 0, raws.Length - 1);
        if (raws[raw] == null) raws[raw] = Studio.Take(Mats.Raws[raw].name, at => RawModel.Build(at, raw), 0.86f);
        return raws[raw];
    }
}
