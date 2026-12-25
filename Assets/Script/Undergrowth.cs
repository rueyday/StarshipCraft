using System.Collections.Generic;
using UnityEngine;

// The ground at walking height: grass, pebbles, ice splinters in small squares
// that follow whoever is on foot (or a ship close to the ground), and trunks
// that are really there when you walk into them. From the air it is all gone.
public class Undergrowth : MonoBehaviour
{
    const float Tile = 22f;
    int reach, side, tufts;

    class Patch { public int x = int.MinValue, z; public MeshFilter mesh; public GameObject go; }
    SurfaceWorld world;
    Patch[] patches;
    readonly List<CapsuleCollider> trunks = new List<CapsuleCollider>();
    readonly List<Vector4> stems = new List<Vector4>();
    float trunkT;
    bool shown;

    public static Undergrowth Create(SurfaceWorld world)
    {
        var go = new GameObject("Undergrowth");
        go.transform.SetParent(world.transform, false);
        var u = go.AddComponent<Undergrowth>();
        u.world = world;
        bool light = Web.Active || TouchControls.Enabled;
        u.reach = light ? 2 : 3;
        u.side = u.reach * 2 + 1;
        u.tufts = light ? 46 : 85;
        u.patches = new Patch[u.side * u.side];
        for (int i = 0; i < u.patches.Length; i++)
        {
            var p = u.patches[i] = new Patch { go = new GameObject("Verge") };
            p.go.transform.SetParent(go.transform, false);
            p.mesh = p.go.AddComponent<MeshFilter>();
            var r = p.go.AddComponent<MeshRenderer>();
            r.sharedMaterial = SurfaceWorld.Plain;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            p.go.SetActive(false);
        }
        for (int i = 0; i < 22; i++)
        {
            var t = new GameObject("Trunk");
            t.transform.SetParent(go.transform, false);
            var c = t.AddComponent<CapsuleCollider>();
            c.height = 9f;
            c.enabled = false;
            u.trunks.Add(c);
        }
        return u;
    }

    void LateUpdate()
    {
        var gm = GameManager.Instance;
        if (gm == null || gm.Focus == null || gm.Surface != world) return;
        Vector3 me = gm.Focus.position;
        float high = me.y - world.Center.y - world.HeightAt(me);
        Tick(me, high < 45f, 2);

        trunkT -= Time.deltaTime;
        if (trunkT > 0f) return;
        trunkT = 0.2f;
        // Solid to somebody walking; a rider or a pilot brushes past.
        bool walking = gm.Foot != null && gm.Foot.Outside && !gm.Foot.Riding;
        Trunks(me, walking, gm.PlayerShip != null ? gm.PlayerShip.transform.position : me + Vector3.up * 999f);
    }

    public void Trunks(Vector3 me, bool solid, Vector3 ship)
    {
        if (solid) world.StemsNear(me, 26f, stems); else stems.Clear();
        int used = 0;
        for (int i = 0; i < stems.Count && used < trunks.Count; i++)
        {
            var s = stems[i];
            Vector3 at = new Vector3(s.x, s.y, s.z), d = at - me, f = at - ship;
            d.y = f.y = 0f;
            if (d.magnitude < s.w + 0.6f || f.magnitude < 15f) continue; // never on top of anyone
            var c = trunks[used++];
            c.transform.position = at + Vector3.up * 3f;
            c.radius = Mathf.Clamp(s.w, 0.3f, 4f);
            c.enabled = true;
        }
        for (; used < trunks.Count; used++) trunks[used].enabled = false;
    }

    public void Tick(Vector3 me, bool show, int budget)
    {
        if (show != shown)
        {
            shown = show;
            foreach (var p in patches) { p.go.SetActive(show); if (!show) p.x = int.MinValue; }
        }
        if (!show) return;
        // Squares in the world's own coordinates, so a lap round it changes nothing.
        int cx = Mathf.FloorToInt((me.x - world.Center.x) / Tile), cz = Mathf.FloorToInt((me.z - world.Center.z) / Tile);
        for (int ring = 0; ring <= reach; ring++)
            for (int z = cz - ring; z <= cz + ring; z++)
                for (int x = cx - ring; x <= cx + ring; x++)
                {
                    if (Mathf.Max(Mathf.Abs(x - cx), Mathf.Abs(z - cz)) != ring) continue;
                    var p = patches[Mod(z) * side + Mod(x)];
                    if (p.x == x && p.z == z) continue;
                    if (budget-- <= 0) { p.go.SetActive(false); continue; }
                    p.x = x; p.z = z;
                    if (p.mesh.sharedMesh != null) DestroyImmediate(p.mesh.sharedMesh);
                    p.mesh.sharedMesh = Grow(x, z);
                    p.go.transform.position = world.Center + new Vector3(x * Tile, 0f, z * Tile);
                    p.go.SetActive(true);
                }
    }

    // The ground here has just changed: grow these squares again.
    public void Clear(Vector3 at, float r)
    {
        foreach (var p in patches)
        {
            if (p.x == int.MinValue) continue;
            Vector3 d = world.Center + new Vector3((p.x + 0.5f) * Tile, 0f, (p.z + 0.5f) * Tile) - at;
            if (Mathf.Abs(d.x) < r + Tile && Mathf.Abs(d.z) < r + Tile) p.x = int.MinValue;
        }
    }

    int Mod(int i) { i %= side; return i < 0 ? i + side : i; }

    static Color C(float r, float g, float b) => new Color(r, g, b, 1f);
    static float R(System.Random rng, float a, float b) => a + (b - a) * (float)rng.NextDouble();

    Mesh Grow(int tx, int tz)
    {
        var rng = new System.Random(tx * 73856093 ^ tz * 19349663);
        var k = new KitMesh(2f);
        Vector3 corner = world.Center + new Vector3(tx * Tile, 0f, tz * Tile);
        for (int i = 0; i < tufts; i++)
        {
            Vector3 p = new Vector3(R(rng, 0f, Tile), 0f, R(rng, 0f, Tile)), w = corner + p;
            float y = world.HeightAt(w);
            if (world.Wet && y < 0.4f || world.Trodden(w) || world.TownAt(w, 14f) != null || world.SiteAt(w, -12f) != null || world.Scorched(w) > 0.3f) continue;
            if (Mathf.Abs(world.HeightAt(w + Vector3.right * 2f) - y) > 1.6f) continue; // cliffs stay bare
            p.y = y;
            var land = world.BiomeAt(w, (float)rng.NextDouble());
            float roll = (float)rng.NextDouble();
            switch (land.growth)
            {
                case Growth.Grass:    Tuft(k, p, rng, Color.Lerp(land.low, C(0.55f, 0.55f, 0.24f), roll * 0.7f), 0.75f, roll < 0.06f ? C(0.95f, 0.8f, 0.3f) : (Color?)null); break;
                case Growth.Forest:   if (roll < 0.8f) Fern(k, p, rng, Color.Lerp(land.low, C(0.2f, 0.38f, 0.12f), roll)); else Pebble(k, p, rng, land); break;
                case Growth.Reeds:    Tuft(k, p, rng, Color.Lerp(land.mid, C(0.5f, 0.5f, 0.2f), roll), 1.25f, null); break;
                case Growth.Heath:    Tuft(k, p, rng, Color.Lerp(land.mid, C(0.5f, 0.24f, 0.44f), roll), 0.5f, roll < 0.3f ? C(0.7f, 0.36f, 0.62f) : (Color?)null); break;
                case Growth.Chimes:   Tuft(k, p, rng, Color.Lerp(land.mid, C(0.3f, 0.62f, 0.55f), roll), 0.8f, roll < 0.16f ? KitMesh.Glow(C(0.5f, 1f, 0.85f), 0.9f) : (Color?)null); break;
                case Growth.Glowcaps: if (roll < 0.4f) Button(k, p, rng); else Fern(k, p, rng, Color.Lerp(land.high, C(0.3f, 0.3f, 0.6f), roll)); break;
                case Growth.Lamps:    Tuft(k, p, rng, Color.Lerp(land.mid, C(0.7f, 0.86f, 0.6f), roll), 0.55f, roll < 0.2f ? KitMesh.Glow(C(1f, 0.92f, 0.6f), 0.9f) : (Color?)null); break;
                case Growth.Crystals: Shard(k, p, rng, KitMesh.Glow(C(0.4f, 0.75f, 1f), 0.4f)); break;
                case Growth.IceBlades: case Growth.Seracs: if (roll < 0.55f) Shard(k, p, rng, KitMesh.Glow(C(0.7f, 0.88f, 1f), 0.08f)); else Pebble(k, p, rng, land); break;
                case Growth.Cactus:   if (roll < 0.35f) Tuft(k, p, rng, C(0.5f, 0.42f, 0.22f), 0.45f, null); else Pebble(k, p, rng, land); break;
                case Growth.Dust: case Growth.Glass: if (roll < 0.3f) Pebble(k, p, rng, land); break;
                default: Pebble(k, p, rng, land); break;
            }
        }
        return k.Build("Verge");
    }

    // Three-sided blades: thin from every side, and only a dozen vertices.
    static void Tuft(KitMesh k, Vector3 at, System.Random rng, Color col, float tall, Color? flower)
    {
        col.a = 1f;
        for (int i = 0; i < 4; i++)
        {
            Vector3 foot = at + new Vector3(R(rng, -0.22f, 0.22f), -0.05f, R(rng, -0.22f, 0.22f)), tip = foot + new Vector3(R(rng, -0.3f, 0.3f), R(rng, 0.6f, 1.1f), R(rng, -0.3f, 0.3f)) * tall;
            k.Tube(foot, tip, 0.032f, 0.004f, col * R(rng, 0.82f, 1.12f) + new Color(0f, 0f, 0f, 1f), 3);
            if (i == 0 && flower.HasValue) k.Blob(tip, Vector3.one * 0.07f, Quaternion.identity, flower.Value, 5, 3);
        }
    }

    static void Fern(KitMesh k, Vector3 at, System.Random rng, Color col)
    {
        col.a = 1f;
        float yaw = R(rng, 0f, 360f), size = R(rng, 0.5f, 1.1f);
        for (int i = 0; i < 5; i++)
        {
            var q = Quaternion.Euler(0f, yaw + i * 72f, 0f) * Quaternion.Euler(52f, 0f, 0f);
            k.Slab(at + q * Vector3.up * size * 0.5f, q, new Vector3(size * 0.26f, size, 0.02f), col, 0.1f);
        }
    }

    static void Pebble(KitMesh k, Vector3 at, System.Random rng, Biome land)
    {
        Color c = Color.Lerp(land.steep, land.mid, (float)rng.NextDouble());
        c.a = 1f;
        k.Rock(at, 0.06f + 0.4f * Mathf.Pow((float)rng.NextDouble(), 3f), rng, c);
    }

    static void Shard(KitMesh k, Vector3 at, System.Random rng, Color col)
    {
        for (int i = 0; i < 2; i++)
            k.Tube(at + new Vector3(R(rng, -0.2f, 0.2f), -0.05f, R(rng, -0.2f, 0.2f)), at + new Vector3(R(rng, -0.25f, 0.25f), R(rng, 0.2f, 0.8f), R(rng, -0.25f, 0.25f)), 0.09f, 0.01f, col, 4);
    }

    static void Button(KitMesh k, Vector3 at, System.Random rng)
    {
        float tall = R(rng, 0.15f, 0.6f);
        k.Cyl(at, 0.04f, 0.03f, tall, 5, C(0.72f, 0.68f, 0.76f));
        k.Dome(at + Vector3.up * tall * 0.9f, tall * 0.45f, tall * 0.35f, 7, KitMesh.Glow(Color.Lerp(C(0.8f, 0.3f, 0.85f), C(0.35f, 0.65f, 1f), (float)rng.NextDouble()), 0.75f));
    }

    void OnDestroy()
    {
        if (patches != null) foreach (var p in patches) if (p.mesh != null && p.mesh.sharedMesh != null) Destroy(p.mesh.sharedMesh);
    }
}
