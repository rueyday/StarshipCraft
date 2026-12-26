using System.Collections.Generic;
using UnityEngine;

// What a capital ship is solid as: boxes, not one skin stretched over the lot
// (Ship.Big). A convex hull closes over every deck and bay; you couldn't land on
// it. Blocks in a row are merged into one box, and losing a block only cuts up
// the box it was in.
public class HullBoxes
{
    class Box { public BoxCollider col; public readonly List<Vector3Int> cells = new List<Vector3Int>(); }

    readonly ShipBlueprint bp;
    readonly GameObject root;
    readonly Dictionary<Vector3Int, Box> at = new Dictionary<Vector3Int, Box>();
    readonly List<Collider> solid = new List<Collider>();
    bool on = true;

    public List<Collider> All => solid;

    public HullBoxes(Transform ship, ShipBlueprint blueprint)
    {
        bp = blueprint;
        root = new GameObject("Hull");
        root.transform.SetParent(ship, false);
        root.transform.localRotation = Skew(bp);
        Fill(new List<Vector3Int>(bp.Blocks.Keys));
    }

    // From the grid to the flying ship (ShipBlueprint.At), as a rotation.
    public static Quaternion Skew(ShipBlueprint bp) => bp.Yaw == 0 && bp.Pitch == 0 ? Quaternion.identity : Quaternion.Inverse(Quaternion.LookRotation(bp.Heading, bp.Top));

    public void On(bool yes)
    {
        on = yes;
        foreach (var c in solid) c.enabled = yes;
    }

    public void Add(Vector3Int cell) { Fill(new List<Vector3Int> { cell }); }

    public void Remove(Vector3Int cell)
    {
        Box b;
        if (!at.TryGetValue(cell, out b)) return;
        b.cells.Remove(cell);
        foreach (var c in b.cells) at.Remove(c);
        at.Remove(cell);
        solid.Remove(b.col);
        OwnMesh.Free(b.col);
        b.cells.RemoveAll(c => !bp.Blocks.ContainsKey(c)); // a wing coming off takes several out of one box
        Fill(b.cells);
    }

    // ── Merging ──────────────────────────────────────────────────────────────

    // How much of its cell a block takes up. Alike blocks that reach both sides of
    // the cell can be joined that way: slabs into a deck, blocks into a hull.
    static readonly Dictionary<int, Bounds> extents = new Dictionary<int, Bounds>();
    static Bounds Extent(BlockDef d)
    {
        int key = (int)d.shape * Turn.Count + (Shapes.Fits(d.type) ? d.turn : 0);
        if (d.shape == Shape.Cube) key = 0;
        Bounds b;
        if (extents.TryGetValue(key, out b)) return b;
        b = new Bounds(Vector3.zero, Vector3.one);
        if (key != 0)
        {
            var corners = ShapeMesh.Solid(d.shape, d.turn).corners;
            Vector3 lo = corners[0], hi = corners[0];
            foreach (var p in corners) { lo = Vector3.Min(lo, p); hi = Vector3.Max(hi, p); }
            b.SetMinMax(lo, hi);
        }
        return extents[key] = b;
    }

    // ── Decks ────────────────────────────────────────────────────────────────

    // Is this block's top a floor, corner to corner, and how high in its cell?
    static bool Floor(BlockDef d, out float top)
    {
        top = 0.5f;
        if (d.shape == Shape.Cube || !Shapes.Fits(d.type)) return Shapes.Fits(d.type);
        top = Extent(d).max.y;
        int found = 0;
        foreach (var p in ShapeMesh.Solid(d.shape, d.turn).corners)
            if (p.y > top - 0.01f && Mathf.Abs(p.x) > 0.49f && Mathf.Abs(p.z) > 0.49f) found |= 1 << ((p.x > 0f ? 1 : 0) + (p.z > 0f ? 2 : 0));
        return found == 15;
    }

    // The best place to stand on top of a design, in ship space: level plating with
    // headroom, three blocks square at least, the wider the better. False if none.
    public static bool Deck(ShipBlueprint bp, out Vector3 stand)
    {
        stand = Vector3.zero;
        if (Vector3.Angle(bp.At(Vector3.up), Vector3.up) > 6f) return false;
        var floors = new Dictionary<Vector3Int, float>();
        foreach (var kv in bp.Blocks)
        {
            float top;
            if (Floor(kv.Value, out top) && !bp.Blocks.ContainsKey(kv.Key + Vector3Int.up) && !bp.Blocks.ContainsKey(kv.Key + Vector3Int.up * 2)) floors[kv.Key] = top;
        }
        float best = -1f;
        foreach (var f in floors)
        {
            int near = 0, wide = 0;
            for (int x = -3; x <= 3; x++)
                for (int z = -3; z <= 3; z++)
                {
                    float top;
                    if (!floors.TryGetValue(f.Key + new Vector3Int(x, 0, z), out top) || Mathf.Abs(top - f.Value) > 0.01f) continue;
                    wide++;
                    if (Mathf.Abs(x) <= 1 && Mathf.Abs(z) <= 1) near++;
                }
            float score = wide - ((Vector3)f.Key).magnitude * 0.3f + 100f;
            if (near < 9 || score <= best) continue;
            best = score;
            stand = bp.At((Vector3)f.Key + Vector3.up * f.Value);
        }
        return best >= 0f;
    }

    static readonly HashSet<Vector3Int> left = new HashSet<Vector3Int>();

    void Fill(List<Vector3Int> cells)
    {
        cells.Sort((a, b) => a.y != b.y ? a.y - b.y : a.z != b.z ? a.z - b.z : a.x - b.x);
        left.Clear();
        foreach (var c in cells) left.Add(c);
        foreach (var c in cells)
        {
            if (!left.Contains(c)) continue;
            Bounds e = Extent(bp.Blocks[c]);
            Vector3Int best = Vector3Int.one;
            int most = 0;
            for (int order = 0; order < 3; order++) // whichever way round makes the bigger box
            {
                var size = Vector3Int.one;
                for (int k = 0; k < 3; k++) Grow(c, ref size, (order + k) % 3, e);
                int n = size.x * size.y * size.z;
                if (n > most) { most = n; best = size; }
            }
            var box = new Box { col = root.AddComponent<BoxCollider>() };
            for (int x = 0; x < best.x; x++)
                for (int y = 0; y < best.y; y++)
                    for (int z = 0; z < best.z; z++)
                    {
                        var p = c + new Vector3Int(x, y, z);
                        left.Remove(p);
                        at[p] = box;
                        box.cells.Add(p);
                    }
            Vector3 lo = (Vector3)c + e.min, hi = (Vector3)(c + best - Vector3Int.one) + e.max;
            box.col.center = (lo + hi) * 0.5f;
            box.col.size = hi - lo;
            box.col.enabled = on;
            solid.Add(box.col);
        }
    }

    void Grow(Vector3Int from, ref Vector3Int size, int axis, Bounds e)
    {
        if (e.min[axis] > -0.49f || e.max[axis] < 0.49f) return;
        int u = (axis + 1) % 3, v = (axis + 2) % 3;
        while (true)
        {
            var p = from;
            p[axis] += size[axis];
            for (int i = 0; i < size[u]; i++)
                for (int j = 0; j < size[v]; j++)
                {
                    var q = p;
                    q[u] += i;
                    q[v] += j;
                    if (!left.Contains(q)) return;
                    Bounds o = Extent(bp.Blocks[q]);
                    if (o.min != e.min || o.max != e.max) return;
                }
            size[axis]++;
        }
    }
}
