using UnityEngine;

// The fleet carrier — the player's forward base, parked in open space.
// A landable flight deck with glowing edge strips, a plated island with a
// working bridge, hangar bays, catapults and arrestor gear, and a marked
// refit pad: settle onto the pad slowly and press E to open the shipyard
// without leaving the world. Launch and stranded respawns both put you back
// on the deck.
//
// Geometry contract, which gameplay depends on: the deck's top face is at
// local y=8 and stays FLAT and clear — every piece of deck dressing above it
// is collider-free, so nothing can snag a landing. RespawnPoint, PadCenter
// and CanRefit all measure against that plane.
public class Carrier : MonoBehaviour
{
    public static Carrier Instance { get; private set; }

    public Vector3 RespawnPoint => transform.position + new Vector3(0f, 14f, -55f);
    public Vector3 PadCenter    => transform.position + new Vector3(0f, 10f, 45f);

    public static Carrier Create(Vector3 pos)
    {
        var go = new GameObject("Carrier");
        go.transform.position = pos;
        var c = go.AddComponent<Carrier>();
        Instance = c;

        Texture2D plate = WorldArt.PlateTex();
        Material hull  = WorldArt.Surface(plate, new Color(0.34f, 0.36f, 0.4f), Color.black, 0.8f, 0.5f);
        Material dark  = WorldArt.Surface(plate, new Color(0.17f, 0.18f, 0.21f), Color.black, 0.75f, 0.45f);
        Material trim  = WorldArt.Surface(plate, new Color(0.46f, 0.47f, 0.5f), Color.black, 0.9f, 0.6f);
        Material deckM = WorldArt.Surface(plate, new Color(0.2f, 0.21f, 0.23f), Color.black, 0.35f, 0.25f);
        Color cyan = new Color(0.3f, 0.9f, 1f);
        Color warm = new Color(1f, 0.72f, 0.35f);

        // ── Hull ────────────────────────────────────────────────────────────
        c.Box("Hull",   new Vector3(0f, 0f, 0f),     new Vector3(34f, 12f, 170f), hull, 8f);
        c.Box("Keel",   new Vector3(0f, -7.5f, -14f), new Vector3(26f, 5f, 130f), dark, 8f, false);
        c.Box("Bow",    new Vector3(0f, -2f, 92f),   new Vector3(20f, 8f, 16f),   hull, 6f);
        // Raked prow: one tilted slab does more for the silhouette than any
        // amount of detail on the flat faces.
        c.Slab("Prow", new Vector3(0f, -3.5f, 100f), new Vector3(15f, 5f, 15f),
               Quaternion.Euler(24f, 0f, 0f), hull, 6f, false);
        c.Box("Transom", new Vector3(0f, 0f, -86f),  new Vector3(30f, 11f, 5f),   dark, 6f, false);

        // Armour belt + frame ribs: the seams that make 170 m read as 170 m.
        for (int s = -1; s <= 1; s += 2)
        {
            c.Box("Belt", new Vector3(17.4f * s, 1.5f, -5f), new Vector3(0.9f, 4f, 150f), trim, 4f, false);
            for (int z = -70; z <= 70; z += 35)
                c.Box("Rib", new Vector3(17.5f * s, 0f, z), new Vector3(1f, 11f, 2.4f), trim, 3f, false);
        }

        // ── Flight deck (the landable surface: top face at y=8) ─────────────
        c.Box("Deck",     new Vector3(0f, 7f, 0f),    new Vector3(40f, 2f, 176f), deckM, 6f);
        c.Box("BowDeck",  new Vector3(0f, 7f, 94f),   new Vector3(24f, 2f, 14f),  deckM, 6f);
        c.Box("DeckPort", new Vector3(-24f, 7f, -25f), new Vector3(10f, 2f, 70f), deckM, 6f);
        c.Box("Elevator", new Vector3(-24f, 7.5f, 22f), new Vector3(11f, 1f, 15f), trim, 4f);
        // Deck coaming: a low lip outboard of the runway strips. No collider —
        // nothing on the deck is allowed to be an obstacle.
        for (int s = -1; s <= 1; s += 2)
            c.Box("Coaming", new Vector3(20.6f * s, 8.4f, 0f), new Vector3(0.8f, 0.9f, 176f),
                  trim, 3f, false);

        // ── Hangar bays: lit voids in the hull under the deck overhang ──────
        Material bayGlow = WorldArt.Surface(plate, new Color(0.25f, 0.2f, 0.15f), warm * 0.9f, 0.4f, 0.4f);
        for (int i = 0; i < 2; i++)
        {
            float z = i == 0 ? -12f : 30f;
            c.Box("BayMouth", new Vector3(-17.4f, 2.5f, z), new Vector3(1.4f, 6.5f, 24f), bayGlow, 4f, false);
            c.Box("BayFrame", new Vector3(-17.8f, 2.5f, z), new Vector3(0.8f, 8f, 26f),   dark, 3f, false);
        }
        c.Box("SternBay", new Vector3(0f, 2.5f, -89f), new Vector3(15f, 6f, 1.4f), bayGlow, 4f, false);

        // ── Sponsons + close-in defence mounts ──────────────────────────────
        Material gun = WorldArt.Surface(plate, new Color(0.22f, 0.23f, 0.26f), cyan * 0.15f, 0.9f, 0.7f);
        for (int sx = -1; sx <= 1; sx += 2)
            for (int sz = -1; sz <= 1; sz += 2)
            {
                float x = 19.5f * sx, z = 42f * sz;
                c.Box("Sponson", new Vector3(x, 1.5f, z), new Vector3(7f, 4f, 18f), hull, 5f, false);
                c.Box("Ciws",    new Vector3(x * 1.08f, 4.4f, z), new Vector3(2.6f, 1.6f, 2.6f), gun, 2f, false);
                c.Cone("CiwsBarrel", new Vector3(x * 1.08f, 4.6f, z), new Vector3(sx * 0.4f, 0.3f, sz).normalized,
                       0.45f, 0.3f, 4f, gun);
            }

        // ── Island: tower, bridge, sensors, stack ───────────────────────────
        Material glass = WorldArt.Surface(plate, new Color(0.06f, 0.08f, 0.1f), cyan * 0.9f, 0.2f, 0.9f);
        Material array = WorldArt.Surface(plate, new Color(0.14f, 0.16f, 0.2f),
                                          new Color(0.2f, 0.5f, 0.8f) * 0.3f, 0.7f, 0.8f);
        c.Box("Tower",    new Vector3(14f, 16f, -30f),   new Vector3(8f, 16f, 22f),    hull, 5f);
        c.Box("TowerMid", new Vector3(14f, 26f, -33f),   new Vector3(7.5f, 6f, 14f),   hull, 4f, false);
        c.Box("Bridge",   new Vector3(14f, 25.5f, -23f), new Vector3(11f, 3.6f, 13f),  dark, 4f, false);
        c.Box("BridgeGlass", new Vector3(14f, 25.9f, -23f), new Vector3(11.3f, 1.7f, 13.3f), glass, 4f, false);
        c.Box("FlagWindows", new Vector3(14f, 19f, -30f),  new Vector3(8.3f, 1.2f, 22.3f), glass, 4f, false);
        c.Box("Stack",    new Vector3(16.5f, 27f, -41f),  new Vector3(5f, 9f, 7f),      dark, 4f, false);
        c.Box("StackHeat", new Vector3(16.5f, 31.6f, -41f), new Vector3(4.2f, 0.4f, 6f),
              FX.Standard(Color.black, new Color(1f, 0.4f, 0.15f) * 1.2f, 0f, 0.5f), 4f, false);
        // Phased-array faces: flat, faintly lit panels flush to the tower.
        c.Box("ArrayPort", new Vector3(10.1f, 20f, -30f), new Vector3(0.5f, 7f, 9f),  array, 4f, false);
        c.Box("ArrayStbd", new Vector3(17.9f, 20f, -30f), new Vector3(0.5f, 7f, 9f),  array, 4f, false);
        c.Box("ArrayAft",  new Vector3(14f, 20f, -41.2f), new Vector3(7f, 7f, 0.5f),  array, 4f, false);

        // Two dishes: the big one sweeps (Spinner rotates about world up, so a
        // tilted dish scans the sky the way a real air-search radar does).
        var dish = c.Cone("Radar", new Vector3(14f, 34f, -33f),
                          new Vector3(0f, 0.9f, 0.45f).normalized, 0.5f, 6f, 3f, trim);
        dish.AddComponent<Spinner>().degPerSec = 26f;
        c.Cone("RadarSmall", new Vector3(10.5f, 30f, -22f),
               new Vector3(-0.4f, 0.85f, 0.3f).normalized, 0.4f, 3f, 1.8f, trim);

        c.Box("Mast1", new Vector3(14f, 32f, -34f), new Vector3(0.5f, 12f, 0.5f), trim, 2f, false);
        c.Box("Mast2", new Vector3(11f, 29f, -20f), new Vector3(0.4f, 7f, 0.4f),  trim, 2f, false);
        c.Box("Yardarm", new Vector3(14f, 36f, -34f), new Vector3(8f, 0.35f, 0.35f), trim, 2f, false);
        c.Box("Whip1", new Vector3(17.5f, 36f, -34f), new Vector3(0.18f, 6f, 0.18f), trim, 2f, false);
        c.Box("Whip2", new Vector3(10.5f, 36f, -34f), new Vector3(0.18f, 6f, 0.18f), trim, 2f, false);

        // ── Deck markings: glowing runway strips, chevrons, pad ─────────────
        Material strip = FX.Standard(Color.black, cyan * 1.6f, 0f, 0.5f);
        c.Box("StripL", new Vector3(-18f, 8.1f, 0f), new Vector3(1f, 0.3f, 176f), strip, 8f, false);
        c.Box("StripR", new Vector3(18f, 8.1f, 0f),  new Vector3(1f, 0.3f, 176f), strip, 8f, false);
        c.Box("Pad",    new Vector3(0f, 8.15f, 45f), new Vector3(24f, 0.2f, 30f),
              WorldArt.Surface(plate, new Color(0.1f, 0.12f, 0.14f), cyan * 0.35f, 0.3f, 0.6f), 4f, false);
        c.Box("Centerline", new Vector3(0f, 8.05f, 6f), new Vector3(0.7f, 0.12f, 150f),
              FX.Standard(Color.black, new Color(0.9f, 0.95f, 1f) * 0.5f, 0f, 0.5f), 8f, false);

        // Runway chevrons marching down the deck toward the refit pad.
        Material chevron = FX.Standard(Color.black, cyan * 0.7f, 0f, 0.5f);
        for (int z = -70; z <= 30; z += 20)
            c.Box("Chevron", new Vector3(0f, 8.05f, z), new Vector3(20f, 0.15f, 1.6f), chevron, 4f, false);

        // The pad's touchdown circle: one additive ring sheet, no geometry.
        var padRing = new GameObject("PadRing");
        padRing.transform.SetParent(go.transform, false);
        padRing.transform.localPosition = new Vector3(0f, 8.25f, 45f);
        padRing.transform.localScale = new Vector3(15f, 1f, 15f);
        padRing.AddComponent<MeshFilter>().mesh = WorldArt.RingMesh(0.88f);
        padRing.AddComponent<MeshRenderer>().material =
            WorldArt.Glow(WorldArt.BandTex(), new Color(cyan.r, cyan.g, cyan.b, 0.9f), 3002);

        // ── Catapults, deflectors, arrestor gear ────────────────────────────
        Material track = WorldArt.Surface(plate, new Color(0.1f, 0.11f, 0.12f), Color.black, 0.9f, 0.3f);
        Material wire  = WorldArt.Surface(plate, new Color(0.5f, 0.48f, 0.42f), Color.black, 0.95f, 0.5f);
        for (int s = -1; s <= 1; s += 2)
        {
            c.Box("Catapult", new Vector3(6.5f * s, 8.06f, 50f), new Vector3(1.5f, 0.22f, 80f), track, 6f, false);
            c.Box("Shuttle",  new Vector3(6.5f * s, 8.22f, 18f), new Vector3(2.2f, 0.35f, 1.8f), trim, 2f, false);
            // Jet blast deflector, raised and angled but collider-free.
            c.Slab("Deflector", new Vector3(6.5f * s, 8.8f, 4f), new Vector3(9f, 0.5f, 5f),
                   Quaternion.Euler(-35f, 0f, 0f), trim, 4f, false);
        }
        for (int z = -58; z <= -34; z += 8)
            c.Box("ArrestorWire", new Vector3(0f, 8.12f, z), new Vector3(36f, 0.14f, 0.28f), wire, 4f, false);

        // ── Docking arms on the port beam ───────────────────────────────────
        for (int i = 0; i < 2; i++)
        {
            float z = i == 0 ? -60f : 25f;
            c.Box("DockBoom",  new Vector3(-26f, 1f, z), new Vector3(17f, 1.8f, 2f), trim, 4f, false);
            c.Box("DockClamp", new Vector3(-34.5f, 1f, z), new Vector3(3f, 3.2f, 3.2f), dark, 2f, false);
            c.Slab("DockBrace", new Vector3(-23f, -2.5f, z), new Vector3(14f, 0.6f, 0.6f),
                   Quaternion.Euler(0f, 0f, 32f), trim, 3f, false);
            c.Box("DockLamp", new Vector3(-34.5f, 3.2f, z), new Vector3(0.7f, 0.7f, 0.7f),
                  FX.Standard(Color.black, warm * 2f, 0f, 0.5f), 1f, false);
        }

        // ── Running lights: three stationary dot rows, three GameObjects for
        //    what would otherwise be a hundred little emissive cubes.
        c.LightRow("LightsStbd", new Vector3(20.8f, 8.6f, 0f), new Vector3(0.2f, 0.2f, 172f),
                   46, new Color(0.3f, 1f, 0.45f, 0.9f), 1.3f);
        c.LightRow("LightsPort", new Vector3(-24.8f, 8.6f, -25f), new Vector3(0.2f, 0.2f, 66f),
                   20, new Color(1f, 0.35f, 0.3f, 0.9f), 1.3f);
        c.LightRow("HullLights", new Vector3(-17.8f, 4.5f, 0f), new Vector3(0.2f, 0.2f, 150f),
                   34, new Color(1f, 0.85f, 0.6f, 0.7f), 1f);

        var light = new GameObject("DeckLight").AddComponent<Light>();
        light.transform.SetParent(go.transform, false);
        light.transform.localPosition = new Vector3(0f, 22f, 45f);
        light.type = LightType.Point;
        light.color = cyan;
        light.range = 70f;
        light.intensity = 1.6f;

        // ── Engine cluster at the stern: bells, nozzle rings, glowing cores ──
        Material bell = WorldArt.Surface(plate, new Color(0.13f, 0.14f, 0.17f), Color.black, 0.85f, 0.5f, 6f, 2f);
        Material core = FX.Standard(Color.black, new Color(0.45f, 0.7f, 1f) * 2f, 0f, 0.5f);
        for (int i = -1; i <= 1; i++)
        {
            Vector3 basePos = new Vector3(i * 10f, 0f, -86f);
            c.Cone("EngineBell", basePos, Vector3.back, 3.2f, 4.6f, 7f, bell);
            c.Cone("EngineRing", basePos + new Vector3(0f, 0f, -6.6f), Vector3.back, 4.9f, 4.4f, 1.2f, trim);
            c.Cone("EngineCore", basePos + new Vector3(0f, 0f, -6.5f), Vector3.back, 3.6f, 3.6f, 0.5f, core);
        }
        for (int s = -1; s <= 1; s += 2)
        {
            c.Cone("Vernier", new Vector3(14f * s, 5f, -85f), Vector3.back, 1.2f, 1.7f, 3f, bell);
            c.Cone("VernierCore", new Vector3(14f * s, 5f, -88.2f), Vector3.back, 1.3f, 1.3f, 0.4f, core);
        }

        // Blinking navigation beacons: bow (green), stern (red), mast (cyan).
        c.Beacon(new Vector3(0f, 3f, 98f), new Color(0.3f, 1f, 0.4f), 0f);
        c.Beacon(new Vector3(0f, 2f, -88f), new Color(1f, 0.35f, 0.3f), 0.5f);
        c.Beacon(new Vector3(14f, 39f, -34f), cyan, 0.25f);
        return c;
    }

    GameObject Cone(string coneName, Vector3 localPos, Vector3 dir, float r0, float r1, float len, Material mat)
    {
        var g = new GameObject(coneName);
        g.transform.SetParent(transform, false);
        g.transform.localPosition = localPos;
        g.transform.localRotation = Quaternion.LookRotation(dir);
        g.AddComponent<MeshFilter>().mesh = MeshFactory.CreateCone(r0, r1, len, 14);
        g.AddComponent<MeshRenderer>().material = mat;
        return g;
    }

    void Beacon(Vector3 localPos, Color color, float phase)
    {
        var b = new GameObject("Beacon");
        b.transform.SetParent(transform, false);
        b.transform.localPosition = localPos;
        var l = b.AddComponent<Light>();
        l.type = LightType.Point;
        l.color = color;
        l.range = 26f;
        var blink = b.AddComponent<BlinkLight>();
        blink.phase = phase;
    }

    // A row of stationary glowing dots (deck edge, hull side). Forward
    // rendering only lights a handful of real lights per object, so running
    // lights are additive particles, not Lights and not cubes.
    void LightRow(string rowName, Vector3 localPos, Vector3 extents, int count, Color tint, float size)
    {
        var go = new GameObject(rowName);
        go.transform.SetParent(transform, false);
        go.transform.localPosition = localPos;
        var ps = go.AddComponent<ParticleSystem>();
        go.GetComponent<ParticleSystemRenderer>().material = FX.ParticleMat();

        var main = ps.main;
        main.startLifetime   = 1e6f;
        main.startSpeed      = 0f;
        main.startSize       = new ParticleSystem.MinMaxCurve(size * 0.7f, size);
        main.startColor      = tint;
        main.simulationSpace = ParticleSystemSimulationSpace.Local;
        main.maxParticles    = count;
        var em = ps.emission; em.enabled = false;

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale     = extents;
        ps.Emit(count);
    }

    // Every piece of the ship is a textured box. The mesh is a UNIT cube with
    // UVs pre-scaled for this size, so localScale, BoxColliders and the deck
    // plane all behave exactly as they did with a plain cube.
    void Box(string boxName, Vector3 localPos, Vector3 size, Material mat,
             float texel = 6f, bool collider = true)
    {
        var b = new GameObject(boxName);
        b.transform.SetParent(transform, false);
        b.transform.localPosition = localPos;
        b.transform.localScale = size;
        b.AddComponent<MeshFilter>().mesh = WorldArt.Box(size, texel);
        b.AddComponent<MeshRenderer>().material = mat;
        if (collider) b.AddComponent<BoxCollider>();
    }

    // Same, but tilted — rakes, braces and blast deflectors.
    void Slab(string slabName, Vector3 localPos, Vector3 size, Quaternion rot, Material mat,
              float texel = 6f, bool collider = true)
    {
        var b = new GameObject(slabName);
        b.transform.SetParent(transform, false);
        b.transform.localPosition = localPos;
        b.transform.localRotation = rot;
        b.transform.localScale = size;
        b.AddComponent<MeshFilter>().mesh = WorldArt.Box(size, texel);
        b.AddComponent<MeshRenderer>().material = mat;
        if (collider) b.AddComponent<BoxCollider>();
    }

    public class BlinkLight : MonoBehaviour
    {
        public float phase;
        Light l;
        void Awake() => l = GetComponent<Light>();
        void Update()
        {
            if (l != null)
                l.intensity = Mathf.Repeat(Time.time * 0.8f + phase, 1f) < 0.15f ? 2.2f : 0.05f;
        }
    }

    // Sweeping search radar. Rotating about WORLD up keeps the dish tilted
    // while it scans, which is what sells it as a live sensor.
    public class Spinner : MonoBehaviour
    {
        public float degPerSec = 20f;
        void Update() => transform.Rotate(Vector3.up * degPerSec * Time.deltaTime, Space.World);
    }

    // True when a ship is parked on the refit pad slowly enough to service.
    public bool CanRefit(Ship ship)
    {
        if (ship == null || ship.Body == null) return false;
        Vector3 d = ship.transform.position - PadCenter;
        return Mathf.Abs(d.x) < 14f && Mathf.Abs(d.z) < 18f &&
               d.y > -4f && d.y < 14f &&
               ship.Body.velocity.magnitude < 6f;
    }
}
