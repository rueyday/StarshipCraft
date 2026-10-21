using UnityEngine;

// The inside of a planet — its own scene, No Man's Sky-style. The ground is
// FLAT (no giant spheres to render), the weather owns the sky, and the world
// LOOPS: fly straight for the world's loop length on X or Z and you're back
// where you started, which is how a flat map plays "round". Loop length comes
// from PlanetDef — bigger worlds are genuinely longer laps. Only one exists
// at a time; GameManager.EnterPlanet/ExitPlanet swap it in and out.
public class SurfaceWorld : MonoBehaviour
{
    public const float CloudTop = 650f; // climb above this to return to space

    public Vector3 Center { get; private set; }
    public float Loop { get; private set; } // wrap period on X and Z

    public static SurfaceWorld Create(PlanetDef def, Vector3 center)
    {
        var go = new GameObject(def.name + " Surface");
        go.transform.position = center;
        var w = go.AddComponent<SurfaceWorld>();
        w.Center = center;
        w.Loop = Mathf.Max(2000f, def.loopSize);

        // Ground slab: twice the loop span, so the edge is never visible from
        // inside the wrap zone (weather fog shortens sightlines well below
        // that anyway). 700 m thick — reads as bedrock, not a tile.
        // Rock grain tiled every 220 m: at a low pass the untextured slab read
        // as a painted floor, and on Umbra Vash there is no fog to hide it.
        var ground = new GameObject("Ground");
        ground.transform.SetParent(go.transform, false);
        ground.transform.localPosition = Vector3.down * 350f;
        Vector3 slab = new Vector3(w.Loop * 2f, 700f, w.Loop * 2f);
        ground.transform.localScale = slab;
        ground.AddComponent<MeshFilter>().mesh = WorldArt.Box(slab, 220f);
        ground.AddComponent<MeshRenderer>().material =
            WorldArt.Surface(WorldArt.RockTex(), def.ground, Color.black, 0.05f, 0.25f);
        ground.AddComponent<BoxCollider>();

        w.Decorate(def);

        GravityField.Sources.Add(new GravityField.Source
        {
            name = def.name,
            center = center,
            flat = true,
            groundY = center.y,
            regionRadius = w.Loop * 2f,
            g = def.gravity,
            bandInverts = def.invertBand,
            cloudBottom = 350f,
            cloudTop = CloudTop,
            radarColor = def.radarColor,
            weather = def.weather,
        });
        return w;
    }

    // Low-profile ground dressing per world — nothing tall enough to be an
    // obstacle, just enough that the surface reads as a real place scrolling
    // beneath you. Counts scale with the loop length so bigger worlds stay
    // as dense as small ones.
    //
    // Every world gets the same three-scale recipe, because that is what makes
    // a flat plane read as terrain: broad swells (hundreds of metres wide, a
    // dozen tall) for the horizon, mid forms (dunes/shelves/ridges) for the
    // middle distance, and scatter (boulders, veins, patches) for the pass.
    void Decorate(PlanetDef def)
    {
        float k = Mathf.Clamp(Loop / 3000f, 0.7f, 3f);
        Texture2D rock = WorldArt.RockTex();
        switch (def.weather)
        {
            case WeatherKind.Dust: // Titanhold: a wind-carved dune sea
            {
                Material dune  = WorldArt.Surface(rock, new Color(0.7f, 0.54f, 0.31f), Color.black, 0.05f, 0.3f);
                Material swell = WorldArt.Surface(rock, new Color(0.62f, 0.48f, 0.29f), Color.black, 0.05f, 0.28f);
                Material scour = WorldArt.Surface(rock, new Color(0.4f, 0.28f, 0.15f), Color.black, 0.05f, 0.25f);
                Material stone = WorldArt.Surface(rock, new Color(0.48f, 0.37f, 0.24f), Color.black, 0.1f, 0.35f);
                // Dunes march with the wind, so they share a yaw: parallel
                // crests are what make a dune sea read as one weather system.
                float wind = Random.Range(0f, 360f);
                for (int i = 0; i < 6 * k; i++)
                    Dome(RandPos(), Random.Range(500f, 950f), Random.Range(9f, 18f), swell);
                for (int i = 0; i < 16 * k; i++)
                    Ridge(RandPos(), Random.Range(200f, 460f), Random.Range(70f, 150f),
                          Random.Range(7f, 15f), wind + Random.Range(-14f, 14f), dune);
                for (int i = 0; i < 12 * k; i++)
                    Streak(RandPos(), Random.Range(180f, 420f), Random.Range(14f, 40f),
                           wind + Random.Range(-8f, 8f), scour);
                for (int i = 0; i < 8 * k; i++)
                    Shelf(RandPos(), Random.Range(45f, 110f), Random.Range(7f, 13f), stone);
                for (int i = 0; i < 4 * k; i++)
                    Stones(RandPos(), 60f, 3, Random.Range(5f, 12f), stone);
                break;
            }
            case WeatherKind.Snow: // Vessa: ice mounds, pressure ridges, frozen lakes
            {
                Material mound = WorldArt.Surface(rock, new Color(0.92f, 0.94f, 0.98f), Color.black, 0.05f, 0.6f);
                Material drift = WorldArt.Surface(rock, new Color(0.86f, 0.9f, 0.96f), Color.black, 0.05f, 0.5f);
                Material ice   = WorldArt.Surface(rock, new Color(0.65f, 0.8f, 0.95f),
                    new Color(0.1f, 0.18f, 0.28f), 0.1f, 0.97f);
                Material crag  = WorldArt.Surface(rock, new Color(0.45f, 0.52f, 0.6f), Color.black, 0.15f, 0.45f);
                float flow = Random.Range(0f, 360f);
                for (int i = 0; i < 6 * k; i++)
                    Dome(RandPos(), Random.Range(450f, 900f), Random.Range(8f, 16f), drift);
                for (int i = 0; i < 14 * k; i++)
                    Dome(RandPos(), Random.Range(40f, 95f), Random.Range(5f, 11f), mound);
                // Pressure ridges: ice sheets shove up along one axis.
                for (int i = 0; i < 10 * k; i++)
                    Ridge(RandPos(), Random.Range(160f, 380f), Random.Range(25f, 55f),
                          Random.Range(6f, 13f), flow + Random.Range(-18f, 18f), mound);
                for (int i = 0; i < 8 * k; i++)
                    Patch(RandPos(), Random.Range(90f, 210f), 0.3f, ice);
                for (int i = 0; i < 6 * k; i++)
                    Stones(RandPos(), 50f, 3, Random.Range(4f, 9f), crag);
                break;
            }
            case WeatherKind.Cloud: // Korrath: moss, ponds, worn slabs, old stone rings
            {
                Material moss  = WorldArt.Surface(rock, new Color(0.2f, 0.28f, 0.18f), Color.black, 0.05f, 0.3f);
                Material turf  = WorldArt.Surface(rock, new Color(0.26f, 0.32f, 0.2f), Color.black, 0.05f, 0.3f);
                Material slab  = WorldArt.Surface(rock, new Color(0.3f, 0.26f, 0.2f), Color.black, 0.1f, 0.35f);
                Material water = WorldArt.Surface(rock, new Color(0.1f, 0.3f, 0.55f),
                    new Color(0.02f, 0.08f, 0.16f), 0.1f, 0.95f);
                for (int i = 0; i < 6 * k; i++)
                    Dome(RandPos(), Random.Range(450f, 850f), Random.Range(8f, 15f), turf);
                for (int i = 0; i < 16 * k; i++)
                    Patch(RandPos(), Random.Range(60f, 150f), 0.35f, moss);
                for (int i = 0; i < 10 * k; i++)
                    Shelf(RandPos(), Random.Range(30f, 70f), Random.Range(4f, 9f), slab);
                for (int i = 0; i < 8 * k; i++)
                    Patch(RandPos(), Random.Range(70f, 180f), 0.3f, water);
                for (int i = 0; i < 6 * k; i++)
                    Stones(RandPos(), 45f, 3, Random.Range(4f, 8f), slab);
                // Somebody stood these stones up a long time ago: five stubs
                // in a circle, knee-high to a gunship, but unmistakably placed.
                for (int i = 0; i < 2 * k; i++)
                    StoneRing(RandPos(), Random.Range(40f, 70f), 5, slab);
                break;
            }
            case WeatherKind.Aurora: // Lumen Vash: glass shelves and resonance pools
            {
                Material glass = WorldArt.Surface(rock, new Color(0.24f, 0.36f, 0.4f),
                    new Color(0.2f, 0.7f, 0.6f) * 0.5f, 0.3f, 0.9f);
                Material bloom = WorldArt.Surface(rock, new Color(0.16f, 0.3f, 0.34f),
                    new Color(0.35f, 1f, 0.8f) * 1.3f, 0.1f, 0.85f);
                Material stone = WorldArt.Surface(rock, new Color(0.22f, 0.26f, 0.3f), Color.black, 0.15f, 0.4f);
                Material shard = WorldArt.Surface(rock, new Color(0.3f, 0.45f, 0.5f),
                    new Color(0.4f, 1f, 0.85f) * 0.8f, 0.4f, 0.95f);
                for (int i = 0; i < 6 * k; i++)
                    Dome(RandPos(), Random.Range(450f, 850f), Random.Range(8f, 16f), stone);
                for (int i = 0; i < 16 * k; i++)
                    Patch(RandPos(), Random.Range(70f, 160f), 0.4f, glass);
                for (int i = 0; i < 10 * k; i++)
                    Patch(RandPos(), Random.Range(40f, 95f), 0.6f, bloom);
                for (int i = 0; i < 14 * k; i++)
                    Dome(RandPos(), Random.Range(30f, 80f), Random.Range(4f, 11f), stone);
                // The world sings through its crystal: leaning shards, always
                // shorter than a ship's wingspan so they never block a run.
                for (int i = 0; i < 7 * k; i++)
                    Shards(RandPos(), 55f, 3, Random.Range(7f, 12f), shard);
                for (int i = 0; i < 8 * k; i++)
                    Streak(RandPos(), Random.Range(120f, 300f), Random.Range(6f, 14f),
                           Random.Range(0f, 360f), bloom);
                break;
            }
            case WeatherKind.Quiet: // Umbra Vash: nothing is happening here
            {
                // No fog, no particles, no glow — the absence is the set piece.
                // So the ground has to carry it alone: cratered, fractured,
                // colourless, and lit by nothing but a distant star.
                Material dead  = WorldArt.Surface(rock, new Color(0.13f, 0.13f, 0.15f), Color.black, 0.1f, 0.2f);
                Material pale  = WorldArt.Surface(rock, new Color(0.2f, 0.2f, 0.22f), Color.black, 0.05f, 0.15f);
                Material ash   = WorldArt.Surface(rock, new Color(0.1f, 0.1f, 0.11f), Color.black, 0.05f, 0.12f);
                Material bone  = WorldArt.Surface(rock, new Color(0.26f, 0.25f, 0.26f), Color.black, 0.15f, 0.3f);
                float fault = Random.Range(0f, 360f);
                for (int i = 0; i < 6 * k; i++)
                    Dome(RandPos(), Random.Range(500f, 900f), Random.Range(7f, 14f), dead);
                for (int i = 0; i < 14 * k; i++)
                    Dome(RandPos(), Random.Range(45f, 130f), Random.Range(5f, 14f), dead);
                // Impact craters: a dark floor inside a ring of thrown rubble.
                // Six pieces each, so the count stays honest.
                for (int i = 0; i < 4 * k; i++)
                    Crater(RandPos(), Random.Range(70f, 150f), ash, bone);
                // Fault lines, all on one shear axis — a crust that cracked
                // once and then never moved again.
                for (int i = 0; i < 10 * k; i++)
                    Streak(RandPos(), Random.Range(250f, 550f), Random.Range(8f, 22f),
                           fault + Random.Range(-10f, 10f), ash);
                for (int i = 0; i < 8 * k; i++)
                    Patch(RandPos(), Random.Range(60f, 150f), 0.3f, pale);
                for (int i = 0; i < 5 * k; i++)
                    Shelf(RandPos(), Random.Range(40f, 90f), Random.Range(6f, 12f), bone);
                for (int i = 0; i < 4 * k; i++)
                    Stones(RandPos(), 70f, 3, Random.Range(4f, 10f), bone);
                break;
            }
            case WeatherKind.Ember: // Emberfall: cinder heaps and glowing lava
            {
                Material cinder = WorldArt.Surface(rock, new Color(0.16f, 0.12f, 0.11f), Color.black, 0.1f, 0.25f);
                Material basalt = WorldArt.Surface(rock, new Color(0.12f, 0.1f, 0.1f), Color.black, 0.15f, 0.4f);
                Material lava   = WorldArt.Surface(rock, new Color(0.25f, 0.08f, 0.03f),
                    new Color(1f, 0.38f, 0.08f) * 1.8f, 0f, 0.85f);
                Material crust  = WorldArt.Surface(rock, new Color(0.3f, 0.16f, 0.1f),
                    new Color(1f, 0.3f, 0.05f) * 0.25f, 0.05f, 0.3f);
                Material vein   = WorldArt.Surface(rock, new Color(0.2f, 0.07f, 0.03f),
                    new Color(1f, 0.45f, 0.12f) * 1.2f, 0f, 0.7f);
                for (int i = 0; i < 6 * k; i++)
                    Dome(RandPos(), Random.Range(450f, 850f), Random.Range(9f, 17f), basalt);
                for (int i = 0; i < 18 * k; i++)
                    Dome(RandPos(), Random.Range(40f, 100f), Random.Range(5f, 12f), cinder);
                for (int i = 0; i < 9 * k; i++)
                    Patch(RandPos(), Random.Range(60f, 150f), 0.35f, lava);
                for (int i = 0; i < 10 * k; i++)
                    Patch(RandPos(), Random.Range(40f, 90f), 0.5f, crust);
                // Cooling cracks: glowing veins fanning out of the flow fields.
                for (int i = 0; i < 12 * k; i++)
                    Streak(RandPos(), Random.Range(140f, 340f), Random.Range(4f, 11f),
                           Random.Range(0f, 360f), vein);
                for (int i = 0; i < 6 * k; i++)
                    Shelf(RandPos(), Random.Range(40f, 85f), Random.Range(6f, 12f), basalt);
                for (int i = 0; i < 5 * k; i++)
                    Stones(RandPos(), 55f, 3, Random.Range(4f, 9f), basalt);
                break;
            }
        }
    }

    Vector3 RandPos() => Center + new Vector3(
        Random.Range(-0.95f, 0.95f) * Loop, 0f, Random.Range(-0.95f, 0.95f) * Loop);

    // ── Dressing primitives. All parented to the surface root, so the
    //    toroidal wrap in FixedUpdate keeps hiding the seam. ────────────────

    GameObject Piece(string pieceName, Mesh mesh, Vector3 pos, Vector3 scale, float yaw, Material mat)
    {
        var d = new GameObject(pieceName);
        d.transform.SetParent(transform, true);
        d.transform.position = pos;
        d.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        d.transform.localScale = scale;
        d.AddComponent<MeshFilter>().mesh = mesh;
        d.AddComponent<MeshRenderer>().material = mat;
        return d;
    }

    // Rounded rise sitting ON the ground (the hemisphere's base is its pivot),
    // so nothing is half-buried and nothing pokes through the slab.
    void Dome(Vector3 pos, float width, float height, Material mat)
        => Piece("Dome", WorldArt.Hemi(), pos,
                 new Vector3(width * 0.5f, height, width * 0.5f * Random.Range(0.7f, 1.3f)),
                 Random.Range(0f, 360f), mat);

    // Long crest — dunes, pressure ridges, spoil banks.
    void Ridge(Vector3 pos, float length, float width, float height, float yaw, Material mat)
        => Piece("Ridge", WorldArt.Hemi(), pos,
                 new Vector3(width * 0.5f, height, length * 0.5f), yaw, mat);

    // Flat-topped bedrock shelf, deliberately shorter than a ship is long.
    void Shelf(Vector3 pos, float width, float height, Material mat)
        => Piece("Shelf", WorldArt.BoxQ(new Vector3(width, height, width), 26f),
                 pos + Vector3.up * height * 0.45f,
                 new Vector3(width, height, width * Random.Range(0.6f, 1.4f)),
                 Random.Range(0f, 360f), mat);

    // Ground-hugging colour change: scour, moss, ice, lava.
    void Patch(Vector3 pos, float width, float height, Material mat)
        => Piece("Patch", WorldArt.BoxQ(new Vector3(width, height, width), 24f),
                 pos + Vector3.up * height * 0.5f,
                 new Vector3(width, height, width * Random.Range(0.6f, 1.4f)),
                 Random.Range(0f, 360f), mat);

    // Directional smear — wind streaks, fault lines, cooling cracks.
    void Streak(Vector3 pos, float length, float width, float yaw, Material mat)
        => Piece("Streak", WorldArt.BoxQ(new Vector3(width, 0.4f, length), 24f),
                 pos + Vector3.up * 0.2f, new Vector3(width, 0.4f, length), yaw, mat);

    // A handful of boulders. Six shared rock meshes cover every scatter in
    // the game; only the transforms differ.
    void Stones(Vector3 pos, float spread, int count, float size, Material mat)
    {
        for (int i = 0; i < count; i++)
        {
            Vector3 p = pos + new Vector3(Random.Range(-spread, spread), 0f, Random.Range(-spread, spread));
            float s = size * Random.Range(0.6f, 1.4f);
            var g = Piece("Stone", WorldArt.Stone(i + (int)(pos.x + pos.z)), p,
                          new Vector3(s, s * Random.Range(0.5f, 0.9f), s * Random.Range(0.8f, 1.2f)),
                          Random.Range(0f, 360f), mat);
            g.transform.position = p + Vector3.up * s * 0.25f; // seated, not floating
        }
    }

    // Leaning crystal slabs (Lumen Vash). Tilt is the whole point, so these
    // get a full rotation instead of a yaw.
    void Shards(Vector3 pos, float spread, int count, float height, Material mat)
    {
        for (int i = 0; i < count; i++)
        {
            Vector3 p = pos + new Vector3(Random.Range(-spread, spread), 0f, Random.Range(-spread, spread));
            Vector3 size = new Vector3(Random.Range(3f, 7f), height * Random.Range(0.7f, 1.2f),
                                       Random.Range(3f, 7f));
            var g = Piece("Shard", WorldArt.BoxQ(size, 8f), p + Vector3.up * size.y * 0.4f,
                          size, Random.Range(0f, 360f), mat);
            g.transform.rotation = Quaternion.Euler(Random.Range(-22f, 22f), Random.Range(0f, 360f),
                                                    Random.Range(-22f, 22f));
        }
    }

    // Impact scar: a dark floor ringed by thrown rubble. Six rim mounds is
    // enough to read as a circle from the air.
    void Crater(Vector3 pos, float radius, Material floorMat, Material rimMat)
    {
        Patch(pos, radius * 1.6f, 0.3f, floorMat);
        int n = 6;
        for (int i = 0; i < n; i++)
        {
            float a = (i + Random.Range(-0.2f, 0.2f)) / n * Mathf.PI * 2f;
            Vector3 p = pos + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * radius * 0.85f;
            Dome(p, radius * Random.Range(0.5f, 0.8f), Random.Range(6f, 13f), rimMat);
        }
    }

    // Standing stones — the only thing on Korrath that somebody built.
    void StoneRing(Vector3 pos, float radius, int count, Material mat)
    {
        for (int i = 0; i < count; i++)
        {
            float a = i / (float)count * Mathf.PI * 2f;
            Vector3 p = pos + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * radius;
            Vector3 size = new Vector3(Random.Range(5f, 8f), Random.Range(9f, 14f), Random.Range(4f, 7f));
            Piece("Standing", WorldArt.BoxQ(size, 10f), p + Vector3.up * size.y * 0.45f,
                  size, Random.Range(0f, 360f), mat);
        }
    }

    // How far a position sits outside the wrap zone, as the teleport shift
    // that brings it back in on the far side (zero when inside).
    public Vector3 WrapDelta(Vector3 pos)
    {
        Vector3 d = pos - Center;
        Vector3 shift = Vector3.zero;
        if (d.x >  Loop * 0.5f) shift.x = -Loop;
        if (d.x < -Loop * 0.5f) shift.x =  Loop;
        if (d.z >  Loop * 0.5f) shift.z = -Loop;
        if (d.z < -Loop * 0.5f) shift.z =  Loop;
        return shift;
    }

    void FixedUpdate()
    {
        var gm = GameManager.Instance;
        if (gm == null) return;
        foreach (var ship in gm.Ships)
        {
            if (ship == null) continue;
            Vector3 shift = WrapDelta(ship.transform.position);
            if (shift == Vector3.zero) continue;
            ship.transform.position += shift;
            if (ship.Body != null && !ship.Body.isKinematic) ship.Body.position += shift;
            // Shift the camera too so the player never sees the seam.
            if (ship == gm.PlayerShip && Camera.main != null)
                Camera.main.transform.position += shift;
        }
    }
}
