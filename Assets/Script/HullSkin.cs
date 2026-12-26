using System.Collections.Generic;
using UnityEngine;

// How a capital ship is drawn (Ship.Big). A thousand blocks as thousands of
// objects is more than a browser can draw, so they are merged: one mesh for each
// material in each chunk of hull. What nobody can see is left out: a block walled
// in on all sides, and any face pressed against another block.
//
// It works on whatever BlockVisuals.Attach returns, so it never needs to know how
// a block is drawn. A hit moves one block to a darker mesh or takes it out, and
// only the chunks it touches are made again, one a frame.
public class HullSkin
{
    const int Side = 7, Burns = 3; // cells along a chunk; how many stages of scorching

    // One material's worth of a block as Attach drew it, in the block's own space.
    class Piece
    {
        public Vector3[] at, normal;
        public Vector4[] tangent;
        public Vector2[] uv;
        public int[] tris;
        public Material mat;
        public bool body;
    }

    class Draw { public Renderer rend; public int burn; public bool body, armor; public Color color; }
    class Chunk
    {
        public Transform t;
        public readonly List<Vector3Int> cells = new List<Vector3Int>();
        public readonly List<Draw> draws = new List<Draw>();
        public bool stale;
    }

    readonly ShipBlueprint bp;
    readonly Faction faction;
    readonly Transform root;
    readonly Quaternion point; // guns and engines point where the ship goes, not where it was built
    readonly Dictionary<Vector3Int, Chunk> chunks = new Dictionary<Vector3Int, Chunk>();
    readonly Dictionary<Vector3Int, int> burnt = new Dictionary<Vector3Int, int>();
    readonly Queue<Chunk> todo = new Queue<Chunk>();
    readonly int coreMark;
    Color? coat;
    bool lit;

    public int Draws { get { int n = 0; foreach (var c in chunks.Values) n += c.draws.Count; return n; } }
    public int Vertices { get; private set; }
    public bool Busy => todo.Count > 0;

    // Nothing is drawn until Tick or Finish.
    public HullSkin(Transform ship, ShipBlueprint blueprint, Faction f, int markOfCore)
    {
        bp = blueprint;
        faction = f;
        coreMark = markOfCore;
        root = new GameObject("Skin").transform;
        root.SetParent(ship, false);
        root.localRotation = HullBoxes.Skew(bp);
        point = Quaternion.Inverse(root.localRotation);
        foreach (var c in bp.Blocks.Keys) Of(c).cells.Add(c);
        foreach (var c in chunks.Values) Redo(c);
    }

    public void Free() { foreach (var c in chunks.Values) Wipe(c); }

    static int Down(int v) => (v + 700) / Side; // rounds the same way either side of the core
    Chunk Of(Vector3Int cell)
    {
        var key = new Vector3Int(Down(cell.x), Down(cell.y), Down(cell.z));
        Chunk c;
        if (chunks.TryGetValue(key, out c)) return c;
        c = new Chunk { t = new GameObject("Chunk").transform };
        c.t.SetParent(root, false);
        return chunks[key] = c;
    }

    void Redo(Chunk c)
    {
        if (c.stale) return;
        c.stale = true;
        todo.Enqueue(c);
    }

    // ── What happens to a block ──────────────────────────────────────────────

    public void Add(Vector3Int cell) { Of(cell).cells.Add(cell); Around(cell); }
    public void Remove(Vector3Int cell) { Of(cell).cells.Remove(cell); burnt.Remove(cell); Around(cell); }

    // Its neighbours have a face to show now, or to hide.
    void Around(Vector3Int cell)
    {
        Redo(Of(cell));
        for (int k = 0; k < 6; k++) if (bp.Blocks.ContainsKey(cell + Ways[k])) Redo(Of(cell + Ways[k]));
    }

    public void Scorch(Vector3Int cell, float left01)
    {
        int stage = Mathf.Clamp(Mathf.CeilToInt((1f - left01) * Burns), 0, Burns), was;
        burnt.TryGetValue(cell, out was);
        if (stage == was) return;
        if (stage == 0) burnt.Remove(cell); else burnt[cell] = stage;
        Redo(Of(cell));
    }

    public void Mend()
    {
        foreach (var cell in burnt.Keys) Redo(Of(cell));
        burnt.Clear();
    }

    public void Light(bool on) { lit = on; foreach (var c in chunks.Values) foreach (var d in c.draws) Tone(d); }
    public void Paint(Color c) { coat = c; foreach (var k in chunks.Values) foreach (var d in k.draws) Tone(d); }

    static MaterialPropertyBlock mpb;
    void Tone(Draw d)
    {
        if (!d.body) return;
        if (mpb == null) mpb = new MaterialPropertyBlock();
        mpb.Clear();
        bool any = false;
        if (d.burn > 0) { mpb.SetColor("_Color", d.color * Mathf.Lerp(1f, 0.3f, d.burn / (float)Burns)); any = true; }
        else if (coat != null) { mpb.SetColor("_Color", coat.Value); any = true; }
        if (lit && d.armor) { mpb.SetColor("_EmissionColor", FX.Accent(faction) * 1.3f); any = true; }
        d.rend.SetPropertyBlock(any ? mpb : null);
    }

    // ── Drawing ──────────────────────────────────────────────────────────────

    public void Tick() { if (todo.Count > 0) Make(todo.Dequeue()); }
    public void Finish() { while (todo.Count > 0) Make(todo.Dequeue()); }

    static readonly Vector3Int[] Ways = { new Vector3Int(1, 0, 0), new Vector3Int(-1, 0, 0), new Vector3Int(0, 1, 0), new Vector3Int(0, -1, 0), new Vector3Int(0, 0, 1), new Vector3Int(0, 0, -1) };

    // Solid plate to the edges of its cell: nothing behind it shows.
    static bool Hides(BlockDef d) => Shapes.Fits(d.type) && d.shape == Shape.Cube && Mats.Of(d.mat).alpha >= 1f;

    int Covered(Vector3Int cell)
    {
        int mask = 0;
        BlockDef d;
        for (int k = 0; k < 6; k++) if (bp.Blocks.TryGetValue(cell + Ways[k], out d) && Hides(d)) mask |= 1 << k;
        return mask;
    }

    class Batch
    {
        public Material mat;
        public int burn;
        public bool body, armor;
        public readonly List<Vector3> at = new List<Vector3>(), normal = new List<Vector3>();
        public readonly List<Vector4> tangent = new List<Vector4>();
        public readonly List<Vector2> uv = new List<Vector2>();
        public readonly List<int> tris = new List<int>();
        public void Clear() { at.Clear(); normal.Clear(); tangent.Clear(); uv.Clear(); tris.Clear(); }
    }
    static readonly List<Batch> batches = new List<Batch>(); // reused: they grow to a chunk's size and stay
    static int used;

    static Batch BatchFor(Piece p, int burn, bool armor)
    {
        if (!p.body) { burn = 0; armor = false; }
        for (int i = 0; i < used; i++)
        {
            var b = batches[i];
            if (b.mat == p.mat && b.burn == burn && b.body == p.body && b.armor == armor) return b;
        }
        if (used == batches.Count) batches.Add(new Batch());
        var n = batches[used++];
        n.Clear();
        n.mat = p.mat; n.burn = burn; n.body = p.body; n.armor = armor;
        return n;
    }

    void Wipe(Chunk c)
    {
        foreach (var d in c.draws)
        {
            var mesh = d.rend.GetComponent<MeshFilter>().sharedMesh;
            Vertices -= mesh.vertexCount;
            OwnMesh.Free(mesh);
            OwnMesh.Free(d.rend.gameObject);
        }
        c.draws.Clear();
    }

    void Make(Chunk c)
    {
        c.stale = false;
        used = 0;
        foreach (var cell in c.cells)
        {
            BlockDef def;
            if (!bp.Blocks.TryGetValue(cell, out def)) continue;
            int mask = Covered(cell), burn;
            if (mask == 63) continue; // walled in
            burnt.TryGetValue(cell, out burn);
            if (def.type == BlockType.Core) def.mk = coreMark;
            bool laid = Shapes.Fits(def.type);
            Quaternion turn = laid ? Quaternion.identity : point * Stand(bp, cell, def);
            if (!laid) mask = 0; // it may be turned any way in there
            foreach (var p in Template(def, faction, cell, mask)) Stamp(BatchFor(p, burn, def.type == BlockType.Armor), p, cell, turn);
        }
        Wipe(c);
        for (int i = 0; i < used; i++)
        {
            var b = batches[i];
            if (b.tris.Count == 0) continue;
            var mesh = new Mesh { name = "Skin" };
            if (b.at.Count > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(b.at);
            mesh.SetNormals(b.normal);
            mesh.SetTangents(b.tangent);
            mesh.SetUVs(0, b.uv);
            mesh.SetTriangles(b.tris, 0);
            var go = new GameObject(b.body ? "Body" : "Detail") { layer = root.gameObject.layer };
            go.transform.SetParent(c.t, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = b.mat;
            var d = new Draw { rend = r, burn = b.burn, body = b.body, armor = b.armor, color = b.mat.color };
            Tone(d);
            c.draws.Add(d);
            Vertices += mesh.vertexCount;
        }
    }

    // How a block that isn't plating stands on its ship: an engine on its mount, a
    // turret on whichever side is free, a hangar with its mouth to the open.
    public static Quaternion Stand(ShipBlueprint bp, Vector3Int cell, BlockDef def)
    {
        if (ShipBlueprint.Pushes(def.type)) return def.turn == 0 ? Quaternion.identity : Quaternion.LookRotation(Tilt.Push(def.turn));
        if (def.type != BlockType.Turret && def.type != BlockType.Hangar) return Quaternion.identity;
        Vector3 way = HullBoxes.Skew(bp) * (Vector3)bp.Outward(cell, def.type);
        if (way.sqrMagnitude < 0.5f) return Quaternion.identity;
        if (def.type == BlockType.Hangar) return Quaternion.LookRotation(way, Mathf.Abs(way.y) > 0.9f ? Vector3.forward : Vector3.up);
        return Quaternion.LookRotation(Mathf.Abs(way.z) > 0.9f ? Vector3.down * way.z : Vector3.ProjectOnPlane(Vector3.forward, way), way);
    }

    static void Stamp(Batch b, Piece p, Vector3Int cell, Quaternion turn)
    {
        int first = b.at.Count;
        Vector3 o = cell;
        if (turn == Quaternion.identity)
        {
            for (int i = 0; i < p.at.Length; i++) b.at.Add(p.at[i] + o);
            b.normal.AddRange(p.normal);
            b.tangent.AddRange(p.tangent);
        }
        else
            for (int i = 0; i < p.at.Length; i++)
            {
                b.at.Add(turn * p.at[i] + o);
                b.normal.Add(turn * p.normal[i]);
                Vector4 t = p.tangent[i];
                Vector3 v = turn * (Vector3)t;
                b.tangent.Add(new Vector4(v.x, v.y, v.z, t.w));
            }
        b.uv.AddRange(p.uv);
        for (int i = 0; i < p.tris.Length; i++) b.tris.Add(p.tris[i] + first);
    }

    // ── One block, taken apart ───────────────────────────────────────────────

    static readonly Dictionary<long, Piece[]> templates = new Dictionary<long, Piece[]>();
    const int MostTemplates = 3000; // far more than one fleet needs: a long evening in the yard

    // Keyed by everything Attach goes by, and which faces are hidden.
    static Piece[] Template(BlockDef d, Faction f, Vector3Int cell, int mask)
    {
        long key = (int)d.type;
        key = key * 4 + d.mk;
        key = key * 256 + d.mat;
        key = key * 64 + (int)d.shape;
        key = key * 128 + (Shapes.Fits(d.type) ? d.turn : 0);
        key = key * 4 + (int)f;
        key = key * BlockVisuals.Looks + BlockVisuals.LookOf(d, cell);
        key = key * 64 + mask;
        Piece[] made;
        if (templates.TryGetValue(key, out made) && (made.Length == 0 || made[0].mat != null)) return made;

        var go = new GameObject("Template");
        var body = BlockVisuals.Attach(go.transform, d, f, cell);
        var list = new List<Piece>();
        foreach (var mf in go.GetComponentsInChildren<MeshFilter>())
        {
            if (Moves(mf.transform, go.transform)) continue; // a turret's guns turn and legs fold: those are drawn apart
            var r = mf.GetComponent<MeshRenderer>();
            var mesh = mf.sharedMesh;
            var to = go.transform.worldToLocalMatrix * mf.transform.localToWorldMatrix;
            var mats = r.sharedMaterials;
            for (int s = 0; s < mesh.subMeshCount && s < mats.Length; s++)
            {
                var p = Take(mesh, s, to, mask);
                if (p == null) continue;
                p.mat = mats[s];
                p.body = r == body;
                list.Add(p);
            }
        }
        OwnMesh.Free(go);
        if (templates.Count >= MostTemplates) templates.Clear();
        return templates[key] = list.ToArray();
    }

    static bool Moves(Transform t, Transform top)
    {
        for (; t != null && t != top; t = t.parent) if (t.name == BlockVisuals.HeadName || t.name == BlockVisuals.LegsName) return true;
        return false;
    }

    // Everything at or beyond this, on a side that is up against another block, is out of sight.
    const float Edge = 0.425f;

    static Piece Take(Mesh mesh, int sub, Matrix4x4 to, int mask)
    {
        Vector3[] v = mesh.vertices, n = mesh.normals;
        Vector4[] t = mesh.tangents;
        Vector2[] uv = mesh.uv;
        int[] src = mesh.GetTriangles(sub);
        bool flip = to.determinant < 0f;
        var turn = to.inverse.transpose;
        for (int i = 0; i < v.Length; i++) v[i] = to.MultiplyPoint3x4(v[i]);
        var map = new int[v.Length];
        List<Vector3> at = new List<Vector3>(), normal = new List<Vector3>();
        var tangent = new List<Vector4>();
        var uvs = new List<Vector2>();
        var tris = new List<int>();
        for (int i = 0; i + 2 < src.Length; i += 3)
        {
            bool hidden = false;
            for (int k = 0; k < 6 && !hidden; k++)
                if ((mask & 1 << k) != 0)
                {
                    Vector3 w = Ways[k];
                    hidden = Vector3.Dot(v[src[i]], w) > Edge && Vector3.Dot(v[src[i + 1]], w) > Edge && Vector3.Dot(v[src[i + 2]], w) > Edge;
                }
            if (hidden) continue;
            for (int q = 0; q < 3; q++)
            {
                int a = src[i + (flip ? 2 - q : q)];
                if (map[a] == 0)
                {
                    at.Add(v[a]);
                    normal.Add(n.Length > 0 ? turn.MultiplyVector(n[a]).normalized : Vector3.up);
                    Vector3 along = t.Length > 0 ? to.MultiplyVector(t[a]).normalized : Vector3.right;
                    tangent.Add(new Vector4(along.x, along.y, along.z, t.Length > 0 ? t[a].w : -1f));
                    uvs.Add(uv.Length > 0 ? uv[a] : Vector2.zero);
                    map[a] = at.Count;
                }
                tris.Add(map[a] - 1);
            }
        }
        if (tris.Count == 0) return null;
        return new Piece { at = at.ToArray(), normal = normal.ToArray(), tangent = tangent.ToArray(), uv = uvs.ToArray(), tris = tris.ToArray() };
    }
}
