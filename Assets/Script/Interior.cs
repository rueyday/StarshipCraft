using System.Collections.Generic;
using UnityEngine;

// The decks of a ship, for walking: a docking bay at the stern, corridors, an
// engine room and cabins either side of a junction, a hall, a stair and the
// bridge. Everything comes from the two tables below. +Z is the bow, the lower
// deck is y = 0. Walls are single sheets that face into their room, so a door
// can slide away behind them and no two surfaces ever share a plane.
//
// OnFoot walks it (Floor, Hit, Use); Boarding decides when there is one and
// keeps what must outlast it: which couplings are thrown, which guards are down.
public class Interior : MonoBehaviour
{
    public const int Layer = 30; // the sun leaves this layer alone: it would shine through the walls

    public enum Room { Dock, Aft, Junction, Engines, Cabins, Fore, Hall, Stair, Bridge }

    public struct Space
    {
        public string name;
        public Vector3 min, max;
        public Vector3 Mid => (min + max) * 0.5f;
        public bool Holds(Vector3 p, float room = 0f) => p.x > min.x - room && p.x < max.x + room && p.z > min.z - room && p.z < max.z + room;
    }

    static Space S(string name, float x0, float x1, float y0, float y1, float z0, float z1)
        => new Space { name = name, min = new Vector3(x0, y0, z0), max = new Vector3(x1, y1, z1) };

    public const float Upper = 2.4f, Gap = 0.5f; // the bridge deck; the hollow between two rooms

    // In the order of Room. Neighbours stand Gap apart.
    public static readonly Space[] Rooms =
    {
        S("DOCKING BAY", -20f, 20f, 0f, 14f, -50f, 0f),
        S("AFT CORRIDOR", -2f, 2f, 0f, 3.4f, 0.5f, 24f),
        S("JUNCTION", -6f, 6f, 0f, 4.6f, 24.5f, 36f),
        S("ENGINE ROOM", -24f, -6.5f, 0f, 7f, 22f, 38.5f),
        S("CREW CABINS", 6.5f, 20f, 0f, 3.6f, 22f, 38.5f),
        S("FORWARD CORRIDOR", -2f, 2f, 0f, 3.4f, 36.5f, 50f),
        S("THE LONG HALL", -11f, 11f, 0f, 9f, 50.5f, 80f),
        S("BRIDGE STAIR", -3f, 3f, 0f, 6.4f, 80.5f, 90f),
        S("BRIDGE", -12f, 12f, Upper, 8.4f, 90.5f, 112f),
    };

    public struct Way
    {
        public Room a, b;
        public Vector3 at;      // middle of the threshold
        public float wide, high;
        public bool across;     // it lies across the ship: you go through it along Z
    }

    static Way W(Room a, Room b, float x, float y, float z, float wide, float high, bool across = true)
        => new Way { a = a, b = b, at = new Vector3(x, y, z), wide = wide, high = high, across = across };

    public static readonly Way[] Ways =
    {
        W(Room.Dock, Room.Aft, 0f, 0f, 0.25f, 2.8f, 2.8f),
        W(Room.Aft, Room.Junction, 0f, 0f, 24.25f, 2.6f, 2.8f),
        W(Room.Junction, Room.Engines, -6.25f, 0f, 30f, 2.4f, 2.7f, false),
        W(Room.Junction, Room.Cabins, 6.25f, 0f, 30f, 2.4f, 2.7f, false),
        W(Room.Junction, Room.Fore, 0f, 0f, 36.25f, 2.8f, 2.8f),
        W(Room.Fore, Room.Hall, 0f, 0f, 50.25f, 2.8f, 2.8f),
        W(Room.Hall, Room.Stair, 0f, 0f, 80.25f, 3.6f, 3.4f),
        W(Room.Stair, Room.Bridge, 0f, Upper, 90.25f, 3f, 2.9f),
    };
    public const int Bulkhead = 4; // the way that stays shut until both couplings are thrown

    // Where you stand to throw each coupling, and who waits at the end of it all.
    public static readonly Vector3[] Couplings = { new Vector3(-21.6f, 0f, 30f), new Vector3(17.8f, 0f, 30f) };
    public static readonly Vector3 Captain = new Vector3(0f, Upper, 107f);
    const float Reach = 2.4f;

    // Steps up to the bridge deck; underfoot they are one slope.
    const float StairFrom = 81.275f, StairTo = 88.475f;

    // How high the deck is under a local point.
    public static float Deck(Vector3 p)
        => p.z >= StairTo ? Upper : p.z <= StairFrom ? 0f : Upper * Mathf.InverseLerp(StairFrom, StairTo, p.z);

    public Vector3 Local(Vector3 world) => world - transform.position; // she lies level and square to the world
    public Vector3 At(Vector3 local) => transform.position + local;
    public float Floor(Vector3 world) => transform.position.y + Deck(Local(world));

    public static Room RoomAt(Vector3 p)
    {
        for (int i = Rooms.Length - 1; i >= 0; i--) if (Rooms[i].Holds(p, Gap * 0.5f)) return (Room)i;
        return Room.Dock;
    }

    public Room Here { get; private set; }

    // ── Building it, a slice at a time ───────────────────────────────────────

    static readonly Color Wall = new Color(0.46f, 0.5f, 0.56f), Steel = new Color(0.27f, 0.29f, 0.33f), Dark = new Color(0.1f, 0.11f, 0.13f),
        Blue = new Color(0.13f, 0.27f, 0.42f), Wine = new Color(0.3f, 0.07f, 0.07f), Deckplate = new Color(0.22f, 0.24f, 0.28f), Rust = new Color(0.42f, 0.27f, 0.13f), Cloth = new Color(0.09f, 0.12f, 0.2f);
    static readonly Color Lit = KitMesh.Glow(new Color(0.55f, 0.66f, 0.76f)), Cool = KitMesh.Glow(new Color(0.18f, 0.5f, 0.78f)), Warm = KitMesh.Glow(new Color(0.8f, 0.36f, 0.08f)),
        Red = KitMesh.Glow(new Color(0.8f, 0.1f, 0.06f)), Green = KitMesh.Glow(new Color(0.12f, 0.75f, 0.28f)), Screen = KitMesh.Glow(new Color(0.08f, 0.36f, 0.55f));
    // Each room's own walls and the band along their foot, in the order of Room.
    static readonly Color[] Walls =
    {
        new Color(0.54f, 0.53f, 0.5f), Wall, Wall, new Color(0.4f, 0.37f, 0.36f), new Color(0.6f, 0.52f, 0.42f), Wall,
        new Color(0.52f, 0.52f, 0.54f), new Color(0.52f, 0.52f, 0.54f), new Color(0.3f, 0.35f, 0.42f),
    };
    static readonly Color[] Bands = { Rust, Blue, Blue, Rust, new Color(0.25f, 0.17f, 0.11f), Blue, Wine, Wine, Blue };

    class Door { public Transform left, right; public float open; }

    readonly GameObject[] shown = new GameObject[Rooms.Length];
    readonly Door[] doors = new Door[Ways.Length];
    readonly GameObject[] redLamp = new GameObject[3], greenLamp = new GameObject[3]; // two couplings and the bulkhead
    IEnumerator<bool> work;
    public bool Ready { get; private set; }

    public static Interior Begin(Vector3 at)
    {
        var go = new GameObject("Decks");
        go.transform.position = at;
        var d = go.AddComponent<Interior>();
        d.work = d.Build();
        go.SetActive(false); // out of sight until the pilot is in (Boarding.Enter)
        return d;
    }

    // One room; false once there is nothing left to build.
    public bool Step()
    {
        if (Ready) return false;
        if (!work.MoveNext()) Ready = true;
        return !Ready;
    }

    IEnumerator<bool> Build()
    {
        for (int i = 0; i < Rooms.Length; i++)
        {
            var k = new KitMesh(9f);
            Shell(k, (Room)i);
            Furnish(k, (Room)i);
            shown[i] = Draw(k, Rooms[i].name, transform);
            foreach (var s in k.Solids) Solid(s.center, s.size, Quaternion.Euler(0f, s.yaw, 0f));
            Lamps((Room)i, shown[i].transform);
            yield return true;
        }
        // The slope under the stair, and the mouth of the bay: a field, solid to boots.
        float rise = Mathf.Atan2(Upper, StairTo - StairFrom) * Mathf.Rad2Deg, reach = new Vector2(Upper, StairTo - StairFrom).magnitude;
        var tilt = Quaternion.Euler(-rise, 0f, 0f);
        Solid(new Vector3(0f, Upper * 0.5f, (StairFrom + StairTo) * 0.5f) - tilt * Vector3.up * 0.5f, new Vector3(6f, 1f, reach), tilt);
        Solid(new Vector3(0f, 7f, -50.5f), new Vector3(42f, 15f, 1f), Quaternion.identity);
        for (int i = 0; i < Ways.Length; i++) doors[i] = Hang(Ways[i]);
        for (int i = 0; i < 2; i++) Lamp(i, Couplings[i] + new Vector3(i == 0 ? -1.3f : 1.3f, 1.95f, 0f), new Vector3(0.12f, 0.16f, 1.3f));
        Lamp(2, Ways[Bulkhead].at + new Vector3(0f, 3.1f, -Gap * 0.5f), new Vector3(1.8f, 0.16f, 0.1f));
        yield return true;
        People();
        Relight();
        Show(Room.Dock);
    }

    static GameObject Draw(KitMesh k, string name, Transform parent)
    {
        var go = new GameObject(name) { layer = Layer };
        go.transform.SetParent(parent, false);
        go.AddComponent<MeshFilter>().sharedMesh = k.Build(name);
        go.AddComponent<OwnMesh>();
        go.AddComponent<MeshRenderer>().sharedMaterial = SurfaceWorld.Plated;
        return go;
    }

    void Solid(Vector3 center, Vector3 size, Quaternion turn)
    {
        var go = new GameObject("Solid");
        go.transform.SetParent(transform, false);
        go.transform.localPosition = center;
        go.transform.localRotation = turn;
        go.AddComponent<BoxCollider>().size = size;
    }

    // An opening in a wall: along it from a0 to a1, and up from y0 to y1.
    struct Hole { public float a0, a1, y0, y1; public bool Any => a1 > a0; }

    // side: 0 = -X, 1 = +X, 2 = -Z, 3 = +Z.
    static Hole HoleIn(Room room, int side)
    {
        var s = Rooms[(int)room];
        float plane = side == 0 ? s.min.x : side == 1 ? s.max.x : side == 2 ? s.min.z : s.max.z;
        foreach (var w in Ways)
        {
            if (w.a != room && w.b != room || w.across != side >= 2) continue;
            if (Mathf.Abs((w.across ? w.at.z : w.at.x) - plane) > Gap) continue;
            float a = w.across ? w.at.x : w.at.z;
            return new Hole { a0 = a - w.wide * 0.5f, a1 = a + w.wide * 0.5f, y0 = w.at.y, y1 = w.at.y + w.high };
        }
        if (room == Room.Dock && side == 2) return new Hole { a0 = s.min.x, a1 = s.max.x, y0 = s.min.y, y1 = s.max.y };
        if (room == Room.Bridge && side == 3) return new Hole { a0 = -10.5f, a1 = 10.5f, y0 = Upper + 1.1f, y1 = Upper + 4.9f };
        return new Hole();
    }

    void Shell(KitMesh k, Room room)
    {
        var s = Rooms[(int)room];
        Vector3 size = s.max - s.min, mid = s.Mid;
        k.Pane(new Vector3(mid.x, s.min.y, mid.z), Vector3.right * size.x * 0.5f, Vector3.forward * size.z * 0.5f, Vector3.up, Deckplate);
        k.Pane(new Vector3(mid.x, s.max.y, mid.z), Vector3.right * size.x * 0.5f, Vector3.forward * size.z * 0.5f, Vector3.down, Steel);
        Solid(new Vector3(mid.x, s.min.y - 0.5f, mid.z), new Vector3(size.x + 1f, 1f, size.z + 1f), Quaternion.identity);
        Solid(new Vector3(mid.x, s.max.y + 0.5f, mid.z), new Vector3(size.x + 1f, 1f, size.z + 1f), Quaternion.identity);
        for (int side = 0; side < 4; side++) Side(k, room, side);

        // The threshold belongs to the room before it.
        foreach (var w in Ways)
        {
            if (w.a != room) continue;
            Vector3 along = w.across ? Vector3.forward : Vector3.right, over = w.across ? Vector3.right : Vector3.forward;
            Vector3 half = over * w.wide * 0.5f, deep = along * Gap * 0.5f, up = Vector3.up * w.high * 0.5f;
            k.Pane(w.at, half, deep, Vector3.up, Dark);
            k.Pane(w.at + up * 2f, half, deep, Vector3.down, Dark);
            k.Pane(w.at - half + up, up, deep, over, Dark);
            k.Pane(w.at + half + up, up, deep, -over, Dark);
        }
    }

    // One wall: a sheet with its hole left out, a dark band at the foot, ribs, and a line of light.
    void Side(KitMesh k, Room room, int side)
    {
        var s = Rooms[(int)room];
        var hole = HoleIn(room, side);
        bool across = side >= 2;
        Vector3 inward = side == 0 ? Vector3.right : side == 1 ? Vector3.left : side == 2 ? Vector3.forward : Vector3.back;
        Vector3 along = across ? Vector3.right : Vector3.forward;
        Vector3 origin = side == 0 || side == 2 ? s.min : across ? new Vector3(0f, s.min.y, s.max.z) : new Vector3(s.max.x, s.min.y, 0f);
        origin = across ? new Vector3(0f, 0f, origin.z) : new Vector3(origin.x, 0f, 0f);
        float from = across ? s.min.x : s.min.z, to = across ? s.max.x : s.max.z, y0 = s.min.y, y1 = s.max.y;

        System.Action<float, float, float, float> sheet = (a, b, lo, hi) =>
        {
            if (b - a < 0.01f || hi - lo < 0.01f) return;
            Vector3 at = origin + along * (a + b) * 0.5f + Vector3.up * (lo + hi) * 0.5f;
            k.Pane(at, along * (b - a) * 0.5f, Vector3.up * (hi - lo) * 0.5f, inward, Walls[(int)room]);
            Solid(at - inward * 0.25f, along * (b - a) + Vector3.up * (hi - lo) + new Vector3(Mathf.Abs(inward.x), 0f, Mathf.Abs(inward.z)) * 0.5f, Quaternion.identity);
        };
        if (!hole.Any) sheet(from, to, y0, y1);
        else
        {
            sheet(from, hole.a0, y0, y1);
            sheet(hole.a1, to, y0, y1);
            sheet(hole.a0, hole.a1, y0, hole.y0);
            sheet(hole.a0, hole.a1, hole.y1, y1);
        }
        if (room == Room.Dock && side == 2) return;

        // A box standing out of the wall by `deep`, `wide` along it.
        System.Action<float, float, float, float, float, Color> stud = (a, y, wide, high, deep, col) =>
            k.Slab(origin + along * a + Vector3.up * (y + high * 0.5f) + inward * deep * 0.5f, Quaternion.identity,
                   across ? new Vector3(wide, high, deep) : new Vector3(deep, high, wide), col);
        float tall = y1 - y0, strip = y0 + (tall > 5f ? 3.6f : 2.45f);
        bool window = hole.Any && hole.y0 > y0 + 0.1f;
        for (int part = 0; part < 2; part++) // either side of the hole
        {
            float a = part == 0 ? from : hole.a1, b = !hole.Any ? to : part == 0 ? hole.a0 : to;
            if (part == 1 && !hole.Any || b - a < 0.5f) continue;
            float mid = (a + b) * 0.5f, len = b - a;
            stud(mid, y0, len, 0.85f, 0.07f, Bands[(int)room]);
            stud(mid, y0 + 0.85f, len, 0.06f, 0.1f, Dark);
            if (!window) stud(mid, strip, len, 0.05f, 0.05f, room == Room.Engines ? Warm : Cool);
            int bays = Mathf.Max(1, Mathf.RoundToInt(len / (tall > 5f ? 4.6f : 3f)));
            for (int i = 0; i <= bays; i++)
            {
                if (len < 2.5f && i > 0) break;
                float wide = tall > 5f ? 0.6f : 0.32f, at = Mathf.Lerp(a + wide * 0.5f, b - wide * 0.5f, i / (float)bays);
                stud(at, y0, wide, tall, tall > 5f ? 0.34f : 0.16f, Steel);
            }
        }
        if (hole.Any && !window) // the door's frame
            for (int e = -1; e <= 1; e += 2)
                stud(e < 0 ? hole.a0 - 0.16f : hole.a1 + 0.16f, y0, 0.32f, hole.y1 - y0 + 0.3f, 0.2f, Dark);
        if (hole.Any && !window) stud((hole.a0 + hole.a1) * 0.5f, hole.y1, hole.a1 - hole.a0, 0.3f, 0.22f, Dark);
    }

    // Beams and lamp panels overhead, and a runner down the middle of the deck.
    static void Overhead(KitMesh k, Space s, float every, Color lit, float panel)
    {
        int n = Mathf.Max(1, Mathf.RoundToInt((s.max.z - s.min.z) / every));
        float step = (s.max.z - s.min.z) / n, beam = s.max.y - s.min.y > 5f ? 0.6f : 0.2f;
        for (int i = 0; i < n; i++)
        {
            float z = s.min.z + step * i;
            if (i > 0) k.Slab(new Vector3(s.Mid.x, s.max.y - beam * 0.5f, z), Quaternion.identity, new Vector3(s.max.x - s.min.x, beam, beam * 0.8f), Dark);
            k.Slab(new Vector3(s.Mid.x, s.max.y - 0.04f, z + step * 0.5f), Quaternion.identity, new Vector3(panel, 0.08f, 0.34f), lit);
        }
    }

    static void Runner(KitMesh k, float x, float z0, float z1, float y, float wide)
    {
        k.Slab(new Vector3(x, y + 0.005f, (z0 + z1) * 0.5f), Quaternion.identity, new Vector3(wide, 0.03f, z1 - z0), Dark);
        for (int s = -1; s <= 1; s += 2)
            k.Slab(new Vector3(x + s * (wide * 0.5f + 0.05f), y + 0.01f, (z0 + z1) * 0.5f), Quaternion.identity, new Vector3(0.05f, 0.04f, z1 - z0), Cool);
    }

    static void Crate(KitMesh k, float x, float y, float z, float size, float yaw, Color col, bool solid = true)
    {
        var at = new Vector3(x, y, z);
        k.Box(at, new Vector3(size, size, size * 1.3f), yaw, col);
        k.Box(at + Vector3.up * size * 0.42f, new Vector3(size * 1.04f, size * 0.14f, size * 1.34f), yaw, Dark);
        k.Box(at + Vector3.up * size * 0.1f, new Vector3(size * 0.3f, size * 0.1f, size * 1.33f), yaw, Warm);
        if (solid) k.Solidify(at, new Vector3(size, size, size * 1.3f), yaw);
    }

    // A slanted console with a lit face, seen from its `yaw` backward side.
    static void Console(KitMesh k, Vector3 at, float yaw, float wide, Color face)
    {
        var q = Quaternion.Euler(0f, yaw, 0f);
        k.Box(at, new Vector3(wide, 0.86f, 0.62f), yaw, Steel);
        k.Slab(at + q * new Vector3(0f, 0.98f, 0.02f), q * Quaternion.Euler(-24f, 0f, 0f), new Vector3(wide * 1.02f, 0.07f, 0.74f), Dark);
        k.Slab(at + q * new Vector3(0f, 1.03f, 0f), q * Quaternion.Euler(-24f, 0f, 0f), new Vector3(wide * 0.86f, 0.04f, 0.5f), face);
        k.Solidify(at, new Vector3(wide, 1.05f, 0.7f), yaw);
    }

    void Furnish(KitMesh k, Room room)
    {
        var s = Rooms[(int)room];
        var rng = new System.Random(40 + (int)room);
        switch (room)
        {
            case Room.Dock:
                Overhead(k, s, 10f, Lit, 9f);
                Runner(k, 0f, -9.5f, -0.6f, 0f, 2.6f);
                for (int i = -1; i <= 1; i += 2)
                {
                    // The pad: a lit edge and hazard plates.
                    k.Slab(new Vector3(i * 11f, 0.02f, -28f), Quaternion.identity, new Vector3(0.22f, 0.06f, 34f), Warm);
                    for (int j = 0; j < 8; j++) k.Slab(new Vector3(i * 12f, 0.015f, -43f + j * 4.3f), Quaternion.Euler(0f, 45f, 0f), new Vector3(0.5f, 0.04f, 1.9f), Rust);
                    // Gantry rails, fuel tanks, a frame of light round the mouth.
                    k.Slab(new Vector3(i * 14f, 11.6f, -25f), Quaternion.identity, new Vector3(0.7f, 0.9f, 49f), Rust);
                    k.Slab(new Vector3(i * 19.85f, 7f, -49.7f), Quaternion.identity, new Vector3(0.3f, 14f, 0.5f), Cool);
                    for (int j = 0; j < 3; j++)
                    {
                        var at = new Vector3(i * 17.4f, 0f, -44f + j * 4.4f);
                        k.Cyl(at, 1.25f, 1.25f, 3.6f, 14, j == 1 ? Blue : Steel);
                        k.Dome(at + Vector3.up * 3.6f, 1.25f, 0.6f, 14, Steel);
                        k.Cyl(at + Vector3.up * 2.4f, 1.31f, 1.31f, 0.2f, 14, Warm);
                        k.Solidify(at, new Vector3(2.4f, 4f, 2.4f));
                    }
                }
                k.Slab(new Vector3(0f, 13.85f, -49.7f), Quaternion.identity, new Vector3(39.3f, 0.3f, 0.5f), Cool);
                k.Slab(new Vector3(3f, 11.9f, -20f), Quaternion.identity, new Vector3(28.6f, 0.8f, 1.6f), Rust); // the crane
                k.Slab(new Vector3(6f, 11f, -20f), Quaternion.identity, new Vector3(2f, 1f, 2.2f), Dark);
                k.Tube(new Vector3(6f, 10.5f, -20f), new Vector3(6f, 8.4f, -20f), 0.09f, 0.09f, Dark, 6);
                k.Tube(new Vector3(6f, 8.4f, -20f), new Vector3(6f, 7.9f, -20f), 0.3f, 0.16f, Steel, 8);
                // Stores against the forward wall and down the starboard side.
                Crate(k, 8f, 0f, -2.4f, 1.8f, 4f, Steel); Crate(k, 10.4f, 0f, -2.2f, 1.8f, -3f, Blue); Crate(k, 9.1f, 1.8f, -2.3f, 1.5f, 12f, Steel);
                Crate(k, 17.6f, 0f, -8f, 2.2f, 90f, Rust); Crate(k, 17.8f, 0f, -12f, 1.7f, 84f, Steel); Crate(k, 17.4f, 0f, -26f, 2f, 95f, Blue);
                Crate(k, -6.6f, 0f, -1.8f, 1.2f, 0f, Rust);
                Console(k, new Vector3(-3.4f, 0f, -1.4f), 0f, 1.6f, Screen);
                k.Word(new Vector3(0f, 6.2f, -0.05f), 0f, "ARDENT", 3.2f, Cool);
                k.Word(new Vector3(0f, 3.25f, -0.24f), 0f, "DECKS", 0.32f, Cool);
                break;

            case Room.Aft:
            case Room.Fore:
                Overhead(k, s, 3.9f, room == Room.Aft ? Lit : Warm, 1.5f);
                Runner(k, 0f, s.min.z + 0.1f, s.max.z - 0.1f, 0f, 1.7f);
                for (int i = 0; i < 3; i++) // pipes under the ceiling
                    k.Tube(new Vector3(-1.72f + i * 0.2f, 3.05f - i * 0.02f, s.min.z), new Vector3(-1.72f + i * 0.2f, 3.05f - i * 0.02f, s.max.z), 0.07f, 0.07f, i == 1 ? Rust : Steel, 8);
                break;

            case Room.Junction:
                Overhead(k, s, 3.8f, Lit, 4f);
                Runner(k, 0f, s.min.z + 0.1f, s.max.z - 0.1f, 0f, 2.2f);
                Crate(k, -4.6f, 0f, 25.8f, 1.1f, 8f, Steel); Crate(k, 4.7f, 0f, 34.6f, 1.2f, -6f, Blue);
                k.Word(new Vector3(0f, 3.6f, 35.95f), 0f, "BRIDGE", 0.36f, Red);
                k.Word(new Vector3(-5.95f, 3.3f, 30f), -90f, "ENGINES", 0.34f, Warm);
                k.Word(new Vector3(5.95f, 3.3f, 30f), 90f, "CABINS", 0.34f, Cool);
                break;

            case Room.Engines:
                Overhead(k, s, 4f, Warm, 2.4f);
                // The core, still warm, in its cage.
                var core = new Vector3(-15.4f, 0f, 30f);
                k.Cyl(core, 2.5f, 2.3f, 0.7f, 20, Dark);
                k.Cyl(core + Vector3.up * 0.7f, 1.25f, 1.25f, 5.2f, 18, KitMesh.Glow(new Color(0.75f, 0.3f, 0.1f)));
                k.Cyl(core + Vector3.up * 5.9f, 2.3f, 2.5f, 1.1f, 20, Dark);
                for (int i = 0; i < 3; i++) k.Cyl(core + Vector3.up * (1.7f + i * 1.4f), 1.75f, 1.75f, 0.45f, 18, Steel);
                for (int i = 0; i < 6; i++)
                {
                    float a = (i + 0.5f) / 6f * Mathf.PI * 2f;
                    var p = core + new Vector3(Mathf.Cos(a) * 2f, 0.6f, Mathf.Sin(a) * 2f);
                    k.Tube(p, p + Vector3.up * 5.4f, 0.11f, 0.11f, Steel, 6);
                }
                k.Solidify(core, new Vector3(4.2f, 7f, 4.2f));
                for (int i = -1; i <= 1; i += 2)
                {
                    k.Tube(core + new Vector3(0f, 6.2f, i * 1.8f), new Vector3(core.x, 6.2f, i < 0 ? s.min.z : s.max.z), 0.45f, 0.45f, Rust, 12);
                    for (int j = 0; j < 3; j++) // coil banks along the ends
                    {
                        var at = new Vector3(-20.5f + j * 5f, 0f, i < 0 ? 23.2f : 37.3f);
                        k.Box(at, new Vector3(3.4f, 2.6f, 1.5f), 0f, Steel);
                        k.Box(at + Vector3.up * 2.6f, new Vector3(3f, 0.25f, 1.1f), 0f, Dark);
                        for (int q = 0; q < 4; q++) k.Box(at + new Vector3(-1.2f + q * 0.8f, 0.5f, 0f), new Vector3(0.12f, 1.6f, 1.56f), 0f, q == (j + 1) % 4 ? Red : Warm);
                        k.Solidify(at, new Vector3(3.4f, 2.85f, 1.5f));
                    }
                }
                Coupling(k, 0);
                break;

            case Room.Cabins:
                Overhead(k, s, 4f, Lit, 1.6f);
                for (int i = 0; i < 4; i++) // two-tier bunks down both ends
                    for (int e = 0; e < 2; e++)
                    {
                        if (i == 0 && e == 1) continue;
                        var at = new Vector3(8.6f + i * 2.9f, 0f, e == 0 ? 23.2f : 37.3f);
                        for (int t = 0; t < 2; t++)
                        {
                            k.Slab(at + Vector3.up * (0.42f + t * 1.25f), Quaternion.identity, new Vector3(2.2f, 0.14f, 1.1f), Dark);
                            k.Slab(at + Vector3.up * (0.58f + t * 1.25f), Quaternion.identity, new Vector3(2.05f, 0.18f, 0.95f), rng.Next(3) == 0 ? Rust : Cloth);
                            k.Slab(at + new Vector3(-0.8f, 0.72f + t * 1.25f, 0f), Quaternion.identity, new Vector3(0.36f, 0.12f, 0.6f), Wall);
                            k.Slab(at + new Vector3(0.9f, 0.98f + t * 1.25f, e == 0 ? -0.48f : 0.48f), Quaternion.identity, new Vector3(0.2f, 0.06f, 0.06f), Warm);
                        }
                        for (int c = -1; c <= 1; c += 2) k.Box(at + new Vector3(c * 1.16f, 0f, 0f), new Vector3(0.1f, 2.6f, 1.1f), 0f, Steel);
                        k.Solidify(at, new Vector3(2.4f, 2.6f, 1.1f));
                    }
                k.Box(new Vector3(12.4f, 0.72f, 30f), new Vector3(2.6f, 0.08f, 1.2f), 0f, Steel); // a table nobody cleared
                k.Box(new Vector3(12.4f, 0f, 30f), new Vector3(0.4f, 0.72f, 0.5f), 0f, Dark);
                k.Cyl(new Vector3(11.7f, 0.8f, 29.8f), 0.06f, 0.07f, 0.14f, 8, Wall); k.Cyl(new Vector3(13f, 0.8f, 30.3f), 0.06f, 0.07f, 0.14f, 8, Rust);
                k.Slab(new Vector3(12.5f, 0.82f, 30.1f), Quaternion.Euler(0f, 24f, 0f), new Vector3(0.34f, 0.03f, 0.24f), Screen);
                for (int i = 0; i < 4; i++) k.Cyl(new Vector3(11.6f + i % 2 * 1.6f, 0f, i < 2 ? 28.8f : 31.2f), 0.24f, 0.2f, 0.46f, 10, Dark);
                k.Solidify(new Vector3(12.4f, 0f, 30f), new Vector3(2.6f, 0.8f, 1.2f));
                for (int i = 0; i < 3; i++) // lockers by the door
                {
                    var at = new Vector3(6.85f, 0f, 24.6f + i * 0.95f);
                    k.Box(at, new Vector3(0.6f, 2.1f, 0.86f), 0f, i == 1 ? Blue : Steel);
                    k.Box(at + new Vector3(0.31f, 1.5f, 0f), new Vector3(0.03f, 0.3f, 0.5f), 0f, Dark);
                    k.Solidify(at, new Vector3(0.6f, 2.1f, 0.86f));
                }
                Coupling(k, 1);
                break;

            case Room.Hall:
                Overhead(k, s, 5.9f, Lit, 5f);
                Runner(k, 0f, 50.6f, 79.9f, 0f, 2.6f);
                for (int i = -1; i <= 1; i += 2)
                {
                    for (int j = 0; j < 4; j++)
                    {
                        var at = new Vector3(i * 7f, 0f, 54.5f + j * 7f);
                        k.Box(at, new Vector3(1.3f, 0.7f, 1.3f), 0f, Dark);
                        k.Cyl(at + Vector3.up * 0.7f, 0.46f, 0.4f, 7.5f, 12, Steel);
                        k.Cyl(at + Vector3.up * 8.2f, 0.5f, 0.95f, 0.8f, 12, Dark);
                        k.Cyl(at + Vector3.up * 2.6f, 0.52f, 0.52f, 0.1f, 12, Cool);
                        k.Solidify(at, new Vector3(1.1f, 9f, 1.1f));
                        if (j == 3) continue;
                        // Her colours, one for each ship she lost.
                        var b = new Vector3(i * 10.55f, 4.4f, 58f + j * 7f);
                        k.Slab(b + Vector3.up * 2f, Quaternion.identity, new Vector3(0.12f, 0.12f, 2.3f), Steel);
                        k.Slab(b, Quaternion.identity, new Vector3(0.05f, 3.9f, 1.9f), j == 1 ? new Color(0.34f, 0.07f, 0.06f) : Blue);
                        k.Slab(b + Vector3.up * 0.6f, Quaternion.Euler(45f, 0f, 0f), new Vector3(0.09f, 0.75f, 0.75f), Wall);
                        k.Slab(b + Vector3.down * 1.2f, Quaternion.identity, new Vector3(0.08f, 0.1f, 1.3f), Wall);
                    }
                    for (int j = 0; j < 2; j++) // mess tables, good to duck behind
                    {
                        var at = new Vector3(i * 4.2f, 0f, 61.5f + j * 10.5f);
                        k.Box(at + Vector3.up * 0.76f, new Vector3(1.5f, 0.1f, 6f), 0f, Wall);
                        k.Box(at, new Vector3(0.5f, 0.76f, 5.2f), 0f, Dark);
                        for (int c = -1; c <= 1; c += 2) k.Box(at + new Vector3(c * 1.15f, 0.36f, 0f), new Vector3(0.42f, 0.09f, 5.8f), 0f, Steel);
                        for (int c = -1; c <= 1; c += 2) k.Box(at + new Vector3(c * 1.15f, 0f, 0f), new Vector3(0.14f, 0.36f, 4.8f), 0f, Dark);
                        k.Solidify(at, new Vector3(1.5f, 0.86f, 6f));
                    }
                    // The roll: a line of light for every name.
                    k.Slab(new Vector3(i * 6f, 3.1f, 79.93f), Quaternion.identity, new Vector3(5.2f, 3.6f, 0.14f), Dark);
                    for (int r = 0; r < 13; r++)
                        for (int c = 0; c < 4; c++)
                        {
                            float w = 0.45f + 0.6f * (float)rng.NextDouble();
                            k.Slab(new Vector3(i * 6f - 1.86f + c * 1.24f, 1.6f + r * 0.25f, 79.85f), Quaternion.identity, new Vector3(w, 0.06f, 0.04f), rng.Next(9) == 0 ? Warm : Cool);
                        }
                }
                break;

            case Room.Stair:
                Overhead(k, s, 4.8f, Warm, 2.4f);
                for (int i = 0; i < 16; i++)
                {
                    float z = 81.05f + i * 0.45f, y = 0.15f * (i + 1);
                    k.Slab(new Vector3(0f, y * 0.5f, z + 0.225f), Quaternion.identity, new Vector3(5.96f, y, 0.45f), i % 2 == 0 ? Deckplate : Steel);
                    for (int e = -1; e <= 1; e += 2) k.Slab(new Vector3(e * 2.2f, y - 0.03f, z - 0.005f), Quaternion.identity, new Vector3(0.7f, 0.03f, 0.03f), Cool);
                }
                k.Slab(new Vector3(0f, Upper * 0.5f, 89.125f), Quaternion.identity, new Vector3(5.98f, Upper, 1.75f), Deckplate); // the landing
                k.Solidify(new Vector3(0f, 0f, 89.35f), new Vector3(6f, Upper, 1.8f));
                for (int i = -1; i <= 1; i += 2)
                {
                    k.Tube(new Vector3(i * 2.7f, 0.95f, 81.1f), new Vector3(i * 2.7f, 3.35f, 88.3f), 0.05f, 0.05f, Wall, 8);
                    for (int j = 0; j < 5; j++)
                    {
                        float z = 81.3f + j * 1.7f;
                        k.Tube(new Vector3(i * 2.7f, Deck(new Vector3(0f, 0f, z)), z), new Vector3(i * 2.7f, 0.95f + (z - 81.1f) / 3f, z), 0.035f, 0.035f, Steel, 6);
                    }
                }
                break;

            case Room.Bridge:
                Overhead(k, s, 5.4f, Lit, 3.4f);
                Runner(k, 0f, 90.6f, 97f, Upper, 2.2f);
                // The great window: a sill, a lintel, and mullions with nothing between them.
                for (int i = -3; i <= 3; i++)
                    k.Slab(new Vector3(i * 3.5f, Upper + 3f, 112.1f), Quaternion.Euler(0f, 0f, 0f), new Vector3(0.24f, 3.9f, 0.5f), Dark);
                for (int i = -1; i <= 1; i += 2)
                    k.Slab(new Vector3(0f, i < 0 ? Upper + 1.05f : Upper + 4.95f, 112f), Quaternion.identity, new Vector3(21.4f, 0.2f, 0.7f), Steel);
                Solid(new Vector3(0f, Upper + 3f, 112.5f), new Vector3(24f, 6f, 1f), Quaternion.identity);
                for (int i = -1; i <= 1; i += 2)
                {
                    Console(k, new Vector3(i * 3.4f, Upper, 110f), 0f, 3f, Screen);
                    Console(k, new Vector3(i * 7.4f, Upper, 109.4f), i * 14f, 3f, i < 0 ? Red : Screen);
                    Console(k, new Vector3(i * 5.6f, Upper, 102.2f), 0f, 3.2f, Screen);
                    for (int j = 0; j < 3; j++) // wall stations
                    {
                        Console(k, new Vector3(i * 11.3f, Upper, 94f + j * 4.2f), i * 90f, 2.6f, j == 1 ? Warm : Screen);
                        k.Slab(new Vector3(i * 11.7f, Upper + 2.1f, 94f + j * 4.2f), Quaternion.identity, new Vector3(0.16f, 1.1f, 2.4f), Dark);
                        for (int r = 0; r < 5; r++)
                            k.Slab(new Vector3(i * 11.6f, Upper + 1.75f + r * 0.18f, 94f + j * 4.2f - 0.3f + 0.6f * (float)rng.NextDouble()), Quaternion.identity,
                                   new Vector3(0.05f, 0.05f, 0.6f + (float)rng.NextDouble()), r == 2 ? Warm : Screen);
                    }
                }
                // The chair, on its step.
                k.Cyl(new Vector3(0f, Upper, 101f), 1.7f, 1.5f, 0.24f, 20, Dark);
                k.Box(new Vector3(0f, Upper + 0.24f, 101f), new Vector3(0.5f, 0.35f, 0.5f), 0f, Steel);
                k.Box(new Vector3(0f, Upper + 0.59f, 101.05f), new Vector3(0.85f, 0.16f, 0.8f), 0f, Cloth);
                k.Slab(new Vector3(0f, Upper + 1.25f, 100.62f), Quaternion.Euler(-8f, 0f, 0f), new Vector3(0.8f, 1.3f, 0.16f), Cloth);
                for (int i = -1; i <= 1; i += 2) k.Box(new Vector3(i * 0.52f, Upper + 0.62f, 101.05f), new Vector3(0.16f, 0.34f, 0.7f), 0f, Steel);
                k.Solidify(new Vector3(0f, Upper, 101f), new Vector3(2f, 1.6f, 2f));
                Prow();
                break;
        }
    }

    // The deck outside the bridge window. Out there the sun does shine.
    void Prow()
    {
        var k = new KitMesh(9f);
        Color hull = new Color(0.6f, 0.62f, 0.65f), trim = new Color(0.16f, 0.36f, 0.55f);
        k.Slab(new Vector3(0f, -1.4f, 140f), Quaternion.Euler(3f, 0f, 0f), new Vector3(40f, 4f, 54f), hull, 0.96f);
        k.Slab(new Vector3(0f, 1.3f, 138f), Quaternion.Euler(3f, 0f, 0f), new Vector3(9f, 2f, 44f), trim, 0.8f);
        for (int i = -1; i <= 1; i += 2)
        {
            k.Slab(new Vector3(i * 14f, 1f, 134f), Quaternion.Euler(3f, 0f, 0f), new Vector3(3f, 2.4f, 34f), hull * 0.7f, 0.85f);
            k.Slab(new Vector3(i * 8.4f, 1f, 150f), Quaternion.Euler(3f, i * 5f, 0f), new Vector3(0.5f, 0.5f, 20f), Cool);
        }
        Draw(k, "Prow", shown[0].transform.parent).layer = 0;
    }

    // Where a coupling is thrown: a tall switchboard against the outer wall.
    static void Coupling(KitMesh k, int i)
    {
        float s = i == 0 ? -1f : 1f;
        var at = Couplings[i] + new Vector3(s * 1.7f, 0f, 0f);
        k.Box(at, new Vector3(0.7f, 2.3f, 2.6f), 0f, Dark);
        k.Box(at + new Vector3(-s * 0.3f, 0.5f, 0f), new Vector3(0.3f, 1.1f, 1.9f), 0f, Steel);
        for (int j = -1; j <= 1; j++) k.Box(at + new Vector3(-s * 0.44f, 0.75f, j * 0.55f), new Vector3(0.16f, 0.6f, 0.2f), 0f, j == 0 ? Rust : Warm);
        k.Tube(at + new Vector3(0f, 2.3f, 0.6f), new Vector3(at.x, Rooms[i == 0 ? (int)Room.Engines : (int)Room.Cabins].max.y, 30.6f), 0.16f, 0.16f, Steel, 8);
        k.Solidify(at, new Vector3(0.9f, 2.3f, 2.6f));
    }

    void Lamp(int i, Vector3 at, Vector3 size)
    {
        for (int on = 0; on < 2; on++)
        {
            var k = new KitMesh(1f);
            k.Slab(at, Quaternion.identity, size, on == 1 ? Green : Red);
            var go = Draw(k, on == 1 ? "Green" : "Red", transform);
            if (on == 1) greenLamp[i] = go; else redLamp[i] = go;
        }
    }

    // Two leaves that part into the hollow walls.
    Door Hang(Way w)
    {
        var d = new Door();
        for (int s = -1; s <= 1; s += 2)
        {
            var k = new KitMesh(4f);
            float half = w.wide * 0.5f;
            var q = w.across ? Quaternion.identity : Quaternion.Euler(0f, 90f, 0f);
            k.Slab(q * new Vector3(0f, w.high * 0.5f, 0f), q, new Vector3(half, w.high, 0.14f), Steel);
            k.Slab(q * new Vector3(0f, w.high * 0.5f, 0f), q, new Vector3(half * 0.72f, w.high * 0.8f, 0.2f), Blue);
            k.Slab(q * new Vector3(-s * (half * 0.5f - 0.07f), w.high * 0.5f, 0f), q, new Vector3(0.05f, w.high * 0.9f, 0.18f), Cool);
            var leaf = new GameObject("Leaf").transform;
            leaf.SetParent(transform, false);
            var box = leaf.gameObject.AddComponent<BoxCollider>();
            box.center = Vector3.up * w.high * 0.5f;
            box.size = w.across ? new Vector3(half, w.high, 0.2f) : new Vector3(0.2f, w.high, half);
            Draw(k, "Leaf", leaf);
            if (s < 0) d.left = leaf; else d.right = leaf;
        }
        Set(d, w);
        return d;
    }

    static void Set(Door d, Way w)
    {
        Vector3 over = w.across ? Vector3.right : Vector3.back; // the leaves were turned with the doorway
        float off = w.wide * (0.25f + 0.5f * Mathf.SmoothStep(0f, 1f, d.open));
        d.left.localPosition = w.at - over * off;
        d.right.localPosition = w.at + over * off;
    }

    // ── Light ────────────────────────────────────────────────────────────────

    static void Bulb(Transform room, Vector3 at, Color col, float range, float power, bool shadows)
    {
        var l = new GameObject("Lamp").AddComponent<Light>();
        l.transform.SetParent(room, false);
        l.transform.localPosition = at;
        l.color = col;
        l.range = range;
        l.intensity = power;
        l.renderMode = LightRenderMode.ForcePixel;
        l.shadows = shadows && !TouchControls.Enabled ? LightShadows.Soft : LightShadows.None;
        l.shadowStrength = 0.75f;
    }

    static void Lamps(Room room, Transform at)
    {
        Color cool = new Color(0.72f, 0.86f, 1f), warm = new Color(1f, 0.62f, 0.32f);
        switch (room)
        {
            case Room.Dock:
                Bulb(at, new Vector3(-9f, 10.5f, -9f), cool, 34f, 2.25f, true);
                Bulb(at, new Vector3(9f, 10.5f, -34f), cool, 34f, 1.95f, false);
                break;
            case Room.Aft: Bulb(at, new Vector3(0f, 2.9f, 12f), cool, 17f, 1.65f, false); break;
            case Room.Junction: Bulb(at, new Vector3(0f, 3.8f, 30f), cool, 13f, 1.95f, true); break;
            case Room.Engines:
                Bulb(at, new Vector3(-12f, 5.6f, 26f), warm, 17f, 2.1f, true);
                Bulb(at, new Vector3(-19f, 4.6f, 34.5f), new Color(1f, 0.42f, 0.2f), 15f, 1.95f, false);
                break;
            case Room.Cabins: Bulb(at, new Vector3(13f, 3f, 29f), new Color(0.95f, 0.86f, 0.74f), 15f, 1.8f, true); break;
            case Room.Fore: Bulb(at, new Vector3(0f, 2.9f, 43f), warm, 13f, 1.65f, false); break;
            case Room.Hall:
                Bulb(at, new Vector3(0f, 7.6f, 57f), cool, 22f, 2.1f, false);
                Bulb(at, new Vector3(0f, 7.6f, 72f), cool, 22f, 2.1f, true);
                break;
            case Room.Stair: Bulb(at, new Vector3(0f, 5.4f, 84.5f), warm, 12f, 1.8f, false); break;
            default:
                Bulb(at, new Vector3(0f, 7.2f, 97f), cool, 18f, 1.65f, true);
                Bulb(at, new Vector3(0f, 6.4f, 107f), new Color(0.6f, 0.75f, 1f), 15f, 1.65f, false);
                break;
        }
    }

    // Only the room you are in and the ones through its doors are drawn and lit.
    void Show(Room here)
    {
        Here = here;
        for (int i = 0; i < shown.Length; i++)
        {
            bool on = i == (int)here;
            foreach (var w in Ways) on |= w.a == here && (int)w.b == i || w.b == here && (int)w.a == i;
            shown[i].SetActive(on);
        }
    }

    // ── People ───────────────────────────────────────────────────────────────

    class Guard
    {
        public Transform t;
        public FigureRig rig;
        public Room room;
        public CapsuleCollider body;
        public Vector3 to;
        public int hits;
        public float seen, next, move, fall; // fall: 0 up, 1 flat on their back
        public bool down;
    }

    struct Bolt { public Transform t; public float left; }

    readonly List<Guard> guards = new List<Guard>();
    readonly List<Bolt> bolts = new List<Bolt>();
    FigureRig captain, helm, watch;
    float bruise, calm;
    bool met;
    public float Suit01 => 1f - Mathf.Clamp01(bruise / Tough);
    const float Tough = 5f, BoltSpeed = 30f;

    // Room and post. The last two walked off if Vyrn told the wing the truth.
    public static readonly KeyValuePair<Room, Vector3>[] Posts =
    {
        P(Room.Junction, 2.6f, 33.4f), P(Room.Engines, -10.5f, 25.6f), P(Room.Engines, -20f, 34.6f), P(Room.Cabins, 15.4f, 33.4f),
        P(Room.Hall, -1.6f, 63f), P(Room.Hall, 8.9f, 69f), P(Room.Hall, -8.9f, 72f), P(Room.Hall, 1.6f, 77.4f),
    };
    static KeyValuePair<Room, Vector3> P(Room r, float x, float z) => new KeyValuePair<Room, Vector3>(r, new Vector3(x, 0f, z));

    FigureRig Person(Figure.Look look, int palette, Vector3 at, float yaw)
    {
        var f = new FigureRig(look, palette, transform);
        f.root.localPosition = at;
        f.root.localRotation = Quaternion.Euler(0f, yaw, 0f);
        f.skin.gameObject.layer = Layer;
        return f;
    }

    void People()
    {
        int n = Campaign.HasFlag("REFUSED_OPENLY") ? Posts.Length - 2 : Posts.Length;
        for (int i = 0; i < n; i++)
        {
            var g = new Guard { room = Posts[i].Key, to = Posts[i].Value, next = 0.8f + i % 3 * 0.4f };
            g.rig = Person(Figure.Look.Guard, 1 + i % 2 * 2, g.to, 180f);
            g.t = g.rig.root;
            g.t.gameObject.layer = 2; // the camera and the bolts look past the collider
            g.body = g.t.gameObject.AddComponent<CapsuleCollider>();
            g.body.center = Vector3.up * 0.95f;
            g.body.height = 1.9f;
            g.body.radius = 0.34f;
            g.down = Boarding.Felled(i);
            g.fall = g.down ? 1f : 0f;
            g.body.enabled = !g.down;
            g.rig.skin.gameObject.layer = Layer;
            Lie(g);
            guards.Add(g);
        }
        captain = Person(Figure.Look.Settler, 0, Captain, 0f); // looking out
        helm = Person(Figure.Look.Settler, 4, new Vector3(-3.4f, Upper, 109.1f), 0f);
        watch = Person(Figure.Look.Settler, 2, new Vector3(5.6f, Upper, 101.3f), 0f);
    }

    static void Lie(Guard g)
    {
        float k = g.fall * g.fall;
        float yaw = g.t.localEulerAngles.y;
        g.t.localRotation = Quaternion.Euler(-88f * k, yaw, 0f);
        g.t.localPosition = new Vector3(g.t.localPosition.x, 0.16f * k, g.t.localPosition.z);
    }

    // Once a frame, from OnFoot.Tick. hunting: the pilot is in play, not at the map.
    public void Tick(GameManager gm, OnFoot foot, bool hunting, float dt)
    {
        Vector3 me = Local(foot.transform.position);
        var here = RoomAt(me);
        if (here != Here) Show(here);

        for (int i = 0; i < doors.Length; i++)
        {
            bool near = (me - Ways[i].at).sqrMagnitude < 36f && (i != Bulkhead || Boarding.Powered);
            float was = doors[i].open;
            doors[i].open = Mathf.MoveTowards(was, near ? 1f : 0f, dt * 2.2f);
            if (doors[i].open == was) continue;
            Set(doors[i], Ways[i]);
            if (was == 0f || was == 1f) SFX.Play(SFX.Id.Clank, At(Ways[i].at), 0.45f, near ? 1.35f : 1.1f);
        }

        calm += dt;
        if (calm > 3f) bruise = Mathf.Max(0f, bruise - dt);
        for (int i = 0; i < guards.Count; i++) Tick(guards[i], gm, foot, me, hunting, dt);
        Fly(gm, foot, dt);

        if (here == Room.Bridge || here == Room.Stair)
        {
            bool close = (me - Captain).sqrMagnitude < 64f;
            Vector3 to = me - Captain;
            float want = close ? Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg : 0f;
            captain.root.localRotation = Quaternion.RotateTowards(captain.root.localRotation, Quaternion.Euler(0f, want, 0f), dt * 140f);
            captain.Tick(close && Campaign.Instance.Talking("VYRN") ? FigureRig.Act.Talk : FigureRig.Act.Stand, 0f, dt);
            helm.Tick(FigureRig.Act.Stand, 0f, dt);
            watch.Tick(FigureRig.Act.Stand, 0f, dt);
            if (here == Room.Bridge && !met)
            {
                met = true;
                Campaign.Instance.Hear("VYRN|No one on this deck will shoot. I gave that order twice, so they would believe it.");
            }
        }
    }

    // See the pilot, turn, fire, run somewhere else in the room, fire again.
    void Tick(Guard g, GameManager gm, OnFoot foot, Vector3 me, bool hunting, float dt)
    {
        if (!shown[(int)g.room].activeSelf) return;
        if (g.down)
        {
            if (g.fall >= 1f) return;
            g.fall = Mathf.Min(1f, g.fall + dt * 2.4f);
            Lie(g);
            return;
        }
        Vector3 at = g.t.localPosition, gap = me - at, eye = At(at) + Vector3.up * 1.6f, look = foot.transform.position + Vector3.up * 1.2f - eye;
        bool sees = hunting && look.sqrMagnitude < 26f * 26f && !Physics.Raycast(eye, look, look.magnitude, 1, QueryTriggerInteraction.Ignore);
        g.seen = Mathf.Clamp(g.seen + (sees ? dt : -dt * 0.3f), 0f, 1.2f);

        float speed = 0f, yaw = g.t.localEulerAngles.y;
        Vector3 way = g.to - at;
        way.y = 0f;
        if (way.sqrMagnitude > 0.09f && !Physics.Raycast(eye + Vector3.down, way, 0.8f, 1, QueryTriggerInteraction.Ignore))
        {
            speed = 3.4f;
            g.t.localPosition = at + way.normalized * Mathf.Min(speed * dt, way.magnitude);
            yaw = Mathf.MoveTowardsAngle(yaw, Mathf.Atan2(way.x, way.z) * Mathf.Rad2Deg, dt * 520f);
        }
        else
        {
            g.to = at;
            if (g.seen > 0.3f) yaw = Mathf.MoveTowardsAngle(yaw, Mathf.Atan2(gap.x, gap.z) * Mathf.Rad2Deg, dt * 420f);
            g.move -= g.seen > 0.5f ? dt : 0f;
            if (g.move <= 0f && g.seen > 0.5f)
            {
                g.move = Random.Range(1.8f, 3.2f);
                Vector3 to = at + Quaternion.Euler(0f, Random.Range(0f, 360f), 0f) * Vector3.forward * Random.Range(2f, 4.5f);
                if (Rooms[(int)g.room].Holds(to, -1f) && (to - me).sqrMagnitude > 9f) g.to = to;
            }
        }
        g.t.localRotation = Quaternion.Euler(0f, yaw, 0f);
        g.rig.Tick(speed == 0f && g.seen > 0.5f ? FigureRig.Act.Talk : FigureRig.Act.Stand, speed, dt); // one arm up: the pistol hand

        g.next -= dt;
        if (!sees || g.seen < 0.7f || g.next > 0f || speed > 0f) return;
        g.next = Random.Range(1.3f, 2.1f) / Mathf.Clamp(gm.NpcSkill, 0.6f, 1.5f);
        Vector3 hand = At(at) + Quaternion.Euler(0f, yaw, 0f) * new Vector3(0.25f, 1.35f, 0.45f);
        Vector3 aim = foot.transform.position + Vector3.up - hand;
        aim += foot.Drift * (aim.magnitude / BoltSpeed) * 0.5f; // half a lead: keep moving and it misses
        Fire(hand, Quaternion.LookRotation(aim) * Quaternion.Euler(Random.Range(-1.5f, 1.5f), Random.Range(-1.5f, 1.5f), 0f));
    }

    void Fire(Vector3 from, Quaternion way)
    {
        int i = 0;
        while (i < bolts.Count && bolts[i].left > 0f) i++;
        if (i == bolts.Count)
        {
            var go = new GameObject("Guard's bolt");
            go.transform.SetParent(transform, true);
            go.AddComponent<MeshFilter>().sharedMesh = CityLife.BoltMesh();
            go.AddComponent<MeshRenderer>().sharedMaterial = SurfaceWorld.Plain;
            bolts.Add(new Bolt { t = go.transform });
        }
        var b = bolts[i];
        b.left = 40f;
        b.t.SetPositionAndRotation(from, way);
        b.t.gameObject.SetActive(true);
        bolts[i] = b;
        SFX.Play(SFX.Id.Laser, from, 0.5f, 1.05f);
    }

    void Fly(GameManager gm, OnFoot foot, float dt)
    {
        for (int i = 0; i < bolts.Count; i++)
        {
            var b = bolts[i];
            if (b.left <= 0f) continue;
            float step = BoltSpeed * dt;
            Vector3 at = b.t.position, dir = b.t.forward, chest = foot.transform.position + Vector3.up;
            float along = Mathf.Clamp(Vector3.Dot(chest - at, dir), 0f, step);
            Vector3 miss = at + dir * along - chest;
            RaycastHit wall;
            bool struck = Mathf.Abs(miss.y) < 0.95f && new Vector2(miss.x, miss.z).sqrMagnitude < 0.16f;
            if (struck)
            {
                calm = 0f;
                bruise += 1f;
                foot.Stun(gm, -dir);
            }
            else if (Physics.Raycast(at, dir, out wall, step, 1, QueryTriggerInteraction.Ignore)) FX.Impact(wall.point, new Color(0.45f, 0.8f, 1f));
            else
            {
                b.left -= step;
                b.t.position = at + dir * step;
                b.t.gameObject.SetActive(b.left > 0f);
                bolts[i] = b;
                continue;
            }
            b.left = 0f;
            b.t.gameObject.SetActive(false);
            bolts[i] = b;
        }
        if (bruise < Tough) return;
        // Out cold; they carry you back to your ship.
        bruise = 0f;
        for (int i = 0; i < bolts.Count; i++) { var b = bolts[i]; b.left = 0f; b.t.gameObject.SetActive(false); bolts[i] = b; }
        foreach (var g in guards) g.seen = 0f;
        foot.SentHome(gm);
        Boarding.Blink();
        gm.AnnounceMsg("STUNNED — THEY LEFT YOU BESIDE YOUR SHIP");
    }

    // The pilot's stunner. Two to put a guard down.
    public bool Hit(Vector3 from, Vector3 dir, float reach)
    {
        int best = -1;
        for (int i = 0; i < guards.Count; i++)
        {
            var g = guards[i];
            if (g.down || !shown[(int)g.room].activeSelf) continue;
            Vector3 to = At(g.t.localPosition) + Vector3.up - from;
            float along = Vector3.Dot(to, dir);
            Vector3 miss = dir * along - to;
            if (along < 0f || along > reach + 0.5f || Mathf.Abs(miss.y) > 1.05f || new Vector2(miss.x, miss.z).magnitude > 0.5f + along * 0.01f) continue;
            reach = along;
            best = i;
        }
        if (best < 0) return false;
        var hit = guards[best];
        FX.Impact(At(hit.t.localPosition) + Vector3.up * 1.2f, new Color(0.45f, 0.8f, 1f));
        hit.seen = 1.2f;
        hit.next = Mathf.Max(hit.next, 0.7f); // it rocks them
        if (++hit.hits < 2) return true;
        hit.down = true;
        hit.body.enabled = false;
        Boarding.Fell(best);
        SFX.Play(SFX.Id.Step, At(hit.t.localPosition), 0.8f, 0.6f);
        return true;
    }

    // ── What E does ──────────────────────────────────────────────────────────

    int CouplingBy(Vector3 me)
    {
        for (int i = 0; i < 2; i++) if (!Boarding.Thrown(i) && (me - Couplings[i]).sqrMagnitude < Reach * Reach) return i;
        return -1;
    }
    static bool ByCaptain(Vector3 me) => (me - Captain).sqrMagnitude < 3.2f * 3.2f;

    public string Prompt(Vector3 world)
    {
        Vector3 me = Local(world);
        return CouplingBy(me) >= 0 ? Keys.Prompt(Key.Use, "THROW THE COUPLING")
             : ByCaptain(me) && Campaign.Asks("BRIDGE") ? Keys.Prompt(Key.Use, "TAKE HIS SURRENDER")
             : !Boarding.Powered && (me - Ways[Bulkhead].at).sqrMagnitude < 12f ? "THE BULKHEAD HAS NO POWER" : "";
    }

    // False when there was nothing here to use.
    public bool Use(GameManager gm, OnFoot foot)
    {
        Vector3 me = Local(foot.transform.position);
        int i = CouplingBy(me);
        if (i >= 0)
        {
            Boarding.Throw(i);
            Relight();
            SFX.Play(SFX.Id.ShieldUp, At(Couplings[i]), 0.9f, 0.8f);
            FX.Flash(At(Couplings[i] + Vector3.up * 1.6f), new Color(0.4f, 1f, 0.6f), 4f, 0.5f);
            gm.AnnounceMsg(Boarding.Powered ? "POWER RESTORED — THE BULKHEAD IS OPEN" : "COUPLING THROWN — ONE TO GO");
            return true;
        }
        if (!ByCaptain(me) || !Campaign.Asks("BRIDGE")) return false;
        Campaign.Did("BRIDGE");
        return true;
    }

    // Red until thrown.
    public void Relight()
    {
        for (int i = 0; i < 3; i++)
        {
            bool on = i < 2 ? Boarding.Thrown(i) || Boarding.Powered : Boarding.Powered;
            redLamp[i].SetActive(!on);
            greenLamp[i].SetActive(on);
        }
    }

    // What the mission wants next, for its marker.
    public Vector3 Goal(Vector3 from)
    {
        if (Boarding.Powered) return At(Captain + Vector3.up * 2.4f);
        int i = Boarding.Thrown(0) ? 1 : Boarding.Thrown(1) ? 0 : (Local(from) - Couplings[0]).sqrMagnitude < (Local(from) - Couplings[1]).sqrMagnitude ? 0 : 1;
        return At(Couplings[i] + Vector3.up * 1.5f);
    }
}
