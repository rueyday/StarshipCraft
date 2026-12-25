using System.Collections.Generic;
using UnityEngine;

// What a mission puts on the ground: the harp you defend, the masts, tanks,
// chimneys and spires you bring down, and the Instrument itself. Stands at its
// objective's marker, clear of towns, and breaks like any other building
// (Breakage), but only while the story wants it broken.
public class StoryRig : MonoBehaviour
{
    public static readonly string[] Names = { "HARP", "SHRINE", "SPIRE", "JAMMER", "DEPOT", "STACKS", "VATS", "ANCHORS", "INSTRUMENT" };
    // Only looked at; the rest come down.
    public static bool Scenery(string name) => name == "HARP" || name == "SHRINE" || name == "SPIRE";

    public string Name { get; private set; }
    public Breakage Walls { get; private set; }
    public int Down { get; private set; }
    public int Count => Walls.Count;
    // Where to point the pilot: whatever is still standing, else the middle.
    readonly List<Vector3> feet = new List<Vector3>();
    Mesh mesh;

    static float Spread(string name)
    {
        switch (name)
        {
            case "JAMMER":  return 48f;
            case "DEPOT":   return 34f;
            case "STACKS":  return 46f;
            case "VATS":    return 58f;
            case "ANCHORS": return 135f;
            default:        return 0f;
        }
    }

    static float Room(string name) => name == "INSTRUMENT" ? Room("ANCHORS") : Spread(name) + 25f; // the anchors stand round it

    public static StoryRig Raise(string name, int count, SurfaceWorld world, Vector3 offset)
    {
        Vector3 at = Clear(world, world.Place(offset), Room(name));
        var go = new GameObject("Story " + name);
        go.transform.SetParent(world.transform, false);
        go.transform.position = at;
        var r = go.AddComponent<StoryRig>();
        r.Name = name;
        r.Draw(world, Mathf.Max(1, count));
        world.Track(go.transform);
        return r;
    }

    // Outward from the marker to the first open, dry ground with room for it.
    static Vector3 Clear(SurfaceWorld world, Vector3 from, float room)
    {
        for (int i = 0; i < 90; i++)
        {
            float a = i * 137.5f * Mathf.Deg2Rad, r = 42f * Mathf.Sqrt(i);
            Vector3 at = from + new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r);
            if (world.TownAt(at, room) != null || world.SiteAt(at, room) != null || world.LandmarkAt(at, room) != null) continue;
            float lo = float.MaxValue, hi = float.MinValue;
            bool rail = false;
            for (int q = 0; q < 9; q++)
            {
                Vector3 p = at + new Vector3(q % 3 - 1, 0f, q / 3 - 1) * room * 0.8f;
                float y = world.HeightAt(p);
                lo = Mathf.Min(lo, y);
                hi = Mathf.Max(hi, y);
                rail |= world.OnRail(p);
            }
            if (rail || world.Wet && lo < 1.5f || hi - lo > room * 0.55f + 6f) continue;
            at.y = world.Center.y + world.HeightAt(at);
            return at;
        }
        from.y = world.Center.y + world.HeightAt(from);
        return from;
    }

    public Vector3 Target(Vector3 me)
    {
        Vector3 best = transform.position + Vector3.up * 8f;
        if (Walls == null || Scenery(Name) || Walls.Shut) return best;
        float near = float.MaxValue;
        for (int i = 0; i < feet.Count; i++)
        {
            if (Walls.Down(i)) continue;
            Vector3 p = transform.TransformPoint(feet[i]) + Vector3.up * 12f;
            float d = (p - me).sqrMagnitude;
            if (d < near) { near = d; best = p; }
        }
        return best;
    }

    // ── Building ─────────────────────────────────────────────────────────────

    static Color C(float r, float g, float b) => new Color(r, g, b, 1f);
    static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);
    static readonly Color iron = C(0.2f, 0.21f, 0.23f), plate = C(0.42f, 0.42f, 0.44f), pale = C(0.66f, 0.63f, 0.57f), black = C(0.07f, 0.07f, 0.09f);

    void Draw(SurfaceWorld world, int count)
    {
        var k = new KitMesh(12f);
        float spread = Spread(Name);
        if (spread <= 0f) count = 1;
        for (int i = 0; i < count; i++)
        {
            float deg = i * 360f / count + 20f;
            Vector3 p = KitMesh.Turn(deg, Vector3.forward * (count == 1 ? 0f : spread));
            p.y = world.HeightAt(transform.position + p) - world.HeightAt(transform.position);
            feet.Add(p);
            One(k, p, deg, i);
        }
        mesh = k.Build(name);
        gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
        gameObject.AddComponent<MeshRenderer>().sharedMaterial = SurfaceWorld.Plain;
        Walls = Breakage.On(gameObject, mesh, SurfaceWorld.Plain, k, new HashSet<int>());
        Walls.Shut = true;
        var job = Walls.Harden(k);
        while (job.MoveNext()) { }
        Walls.Fell = (part, at, size) => Down++;
    }

    void OnDestroy() { if (mesh != null) { if (Application.isPlaying) Destroy(mesh); else DestroyImmediate(mesh); } }

    void One(KitMesh k, Vector3 p, float deg, int i)
    {
        Color red = KitMesh.Glow(C(1f, 0.25f, 0.15f)), teal = KitMesh.Glow(C(0.4f, 1f, 0.85f)), fire = KitMesh.Glow(C(1f, 0.5f, 0.15f)), vat = KitMesh.Glow(C(0.45f, 1f, 0.35f)), cold = KitMesh.Glow(C(0.6f, 0.7f, 1f));
        Vector3 deep = p + Vector3.down * 8f; // footings, so a slope never shows daylight
        switch (Name)
        {
            case "HARP": // a fan of strings, tallest in the middle, open in front
                k.Part(Grade.Fixed);
                for (int s = -5; s <= 5; s++)
                {
                    float h = 36f - Mathf.Abs(s) * 3.6f;
                    Vector3 at = p + KitMesh.Turn(s * 13f, Vector3.forward * 22f);
                    k.Cyl(at + Vector3.down * 8f, 1.1f, 0.9f, 10.5f, 8, pale);
                    k.Cyl(at, 0.34f, 0.12f, h, 6, iron);
                    k.Cyl(at + Vector3.up * h * 0.55f, 0.42f, 0.42f, 1.2f, 6, teal);
                    k.Solidify(at, V(2f, h, 2f));
                    if (s < 5)
                    {
                        Vector3 next = p + KitMesh.Turn((s + 1) * 13f, Vector3.forward * 22f);
                        k.Tube(at + Vector3.up * h * 0.92f, next + Vector3.up * (36f - Mathf.Abs(s + 1) * 3.6f) * 0.92f, 0.12f, 0.12f, plate, 5);
                    }
                }
                k.Cyl(deep, 3f, 2.6f, 8.5f, 12, pale);
                break;

            case "SHRINE":
                k.Part(Grade.Fixed);
                k.Cyl(deep, 13f, 12f, 8.4f, 20, pale * 0.6f);
                for (int s = 0; s < 6; s++)
                {
                    Vector3 at = p + KitMesh.Turn(s * 60f + 30f, Vector3.forward * 10f);
                    k.Cyl(at, 0.9f, 0.7f, 9f, 10, pale * 0.7f);
                    k.Box(at + Vector3.up * 9f, V(2.2f, 0.7f, 2.2f), s * 60f + 30f, iron);
                    k.Solidify(at, V(1.8f, 9f, 1.8f));
                }
                k.Dome(p + Vector3.up * 9.7f, 11f, 5f, 20, pale * 0.55f);
                k.Cyl(p + Vector3.up * 14f, 0.3f, 0.05f, 9f, 6, iron);
                break;

            case "SPIRE":
                k.Part(Grade.Fixed);
                k.Box(p + V(0f, -8f, 14f), V(9f, 62f, 4f), 6f, black, 0.55f, V(3f, 0f, 0f));
                k.Solidify(p + V(0f, 0f, 14f), V(8f, 50f, 4f), 6f);
                break;

            case "JAMMER":
                k.Part(Grade.Light);
                k.Box(deep, V(7f, 10f, 7f), deg, iron, 0.8f);
                for (int l = 0; l < 3; l++)
                {
                    Vector3 leg = KitMesh.Turn(deg + l * 120f, Vector3.forward * 2.4f);
                    k.Tube(p + leg + Vector3.up * 2f, p + leg * 0.2f + Vector3.up * 36f, 0.3f, 0.16f, plate, 6);
                }
                for (int l = 1; l < 6; l++) k.Cyl(p + Vector3.up * (2f + l * 5.6f), 2.2f - l * 0.3f, 2.2f - l * 0.3f, 0.3f, 8, iron);
                k.Bowl(p + KitMesh.Turn(deg, V(0f, 25f, 2f)), Quaternion.Euler(0f, deg, 0f), 3.4f, 1.2f, 14, plate, iron);
                k.Cyl(p + Vector3.up * 36f, 0.5f, 0.5f, 1.4f, 8, red);
                k.Solidify(p, V(6f, 36f, 6f), deg);
                break;

            case "DEPOT":
                k.Part(Grade.Solid);
                k.Cyl(deep, 9.6f, 9.6f, 9f, 20, iron);
                k.Cyl(p, 8.8f, 8.8f, 15f, 20, plate);
                k.Dome(p + Vector3.up * 15f, 8.8f, 3f, 20, pale);
                for (int l = 1; l < 4; l++) k.Cyl(p + Vector3.up * l * 4f, 9.1f, 9.1f, 0.5f, 20, l == 2 ? fire : iron);
                k.Tube(p + Vector3.up * 17f, p - KitMesh.Turn(deg, Vector3.forward * 16f) + Vector3.up * 3f, 0.7f, 0.7f, iron);
                k.Solidify(p, V(16f, 17f, 16f));
                break;

            case "STACKS":
                k.Part(Grade.Heavy);
                k.Box(deep, V(26f, 18f, 24f), deg, iron, 0.92f);
                k.Cyl(p + Vector3.up * 8f, 8.5f, 5.6f, 82f, 20, plate);
                for (int l = 1; l < 6; l++) k.Cyl(p + Vector3.up * (8f + l * 13f), 8.6f - l * 0.45f, 8.6f - l * 0.45f, 1f, 20, l % 2 == 1 ? iron : fire);
                k.Cyl(p + Vector3.up * 88f, 6.4f, 6.8f, 3f, 20, iron);
                k.Cyl(p + Vector3.up * 90.5f, 5f, 5f, 0.8f, 16, fire);
                k.Solidify(p, V(24f, 10f, 22f), deg);
                k.Solidify(p, V(13f, 90f, 13f), deg);
                break;

            case "VATS":
                k.Part(Grade.Heavy);
                k.Cyl(deep, 11.5f, 11f, 13f, 20, iron);
                k.Cyl(p + Vector3.up * 5f, 8f, 8f, 27f, 20, vat);
                for (int l = 0; l < 8; l++) k.Box(p + KitMesh.Turn(l * 45f, V(0f, 5f, 8.3f)), V(1.3f, 27f, 1f), l * 45f, plate);
                k.Cyl(p + Vector3.up * 18f, 8.9f, 8.9f, 1.4f, 20, plate);
                k.Cyl(p + Vector3.up * 32f, 9.6f, 9f, 3f, 20, iron);
                k.Dome(p + Vector3.up * 35f, 8f, 4f, 20, plate);
                k.Tube(p + Vector3.up * 34f, p - KitMesh.Turn(deg, Vector3.forward * 26f) + Vector3.up * 6f, 1.4f, 1.4f, iron);
                k.Solidify(p, V(18f, 38f, 18f));
                break;

            case "ANCHORS": // leaning in, holding something down
            {
                k.Part(Grade.Heavy);
                Vector3 lean = -KitMesh.Turn(deg, Vector3.forward * 16f);
                k.Cyl(deep, 11f, 9f, 11f, 8, black);
                k.Box(p + Vector3.up * 2f, V(9f, 92f, 7f), deg, iron, 0.3f, lean);
                k.Box(p + Vector3.up * 4f + KitMesh.Turn(deg, Vector3.forward * 3.4f), V(1f, 84f, 0.8f), deg, cold, 0.4f, lean);
                for (int l = 1; l < 4; l++) k.Box(p + Vector3.up * l * 22f + lean * l * 0.23f, V(12f - l * 2f, 2f, 10f - l * 2f), deg, black);
                k.Solidify(p, V(10f, 92f, 14f), deg);
                break;
            }

            default: // INSTRUMENT: a tuning fork the size of a city block
                k.Part(Grade.Giant);
                k.Cyl(deep, 30f, 26f, 14f, 24, black);
                k.Cyl(p + Vector3.up * 6f, 20f, 9f, 16f, 20, iron);
                k.Box(p + Vector3.up * 20f, V(48f, 12f, 13f), 0f, iron);
                for (int s = -1; s <= 1; s += 2)
                {
                    k.Box(p + V(s * 18f, 30f, 0f), V(11f, 128f, 12f), 0f, black, 0.72f);
                    k.Box(p + V(s * 12.3f, 34f, 0f), V(0.8f, 112f, 2f), 0f, cold);
                    k.Solidify(p + V(s * 18f, 0f, 0f), V(11f, 158f, 12f));
                }
                for (int s = 0; s < 6; s++) k.Tube(p + V(-13f, 42f + s * 18f, 0f), p + V(13f, 42f + s * 18f, 0f), 0.35f, 0.35f, cold, 6);
                k.Solidify(p, V(36f, 32f, 24f));
                break;
        }
    }
}
