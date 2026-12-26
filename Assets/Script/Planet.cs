using System.Collections.Generic;
using UnityEngine;

// One world = a globe you see out in space + a flat looping surface scene you
// get teleported into when you fly through its cloud shell (see SurfaceWorld
// and GameManager.EnterPlanet). This file holds the definition data, the
// space-side visual, and WorldArt — the shared procedural art (textures, UV'd
// meshes, cached materials) used by the carrier, the globes and the surfaces.
public class PlanetDef
{
    public string  name;
    public Vector3 spacePos;
    public float   radius;          // visual globe radius
    public Color   land, ocean, ground;
    public bool    hasOcean, hasBelt, hasRing;
    public WeatherKind weather;
    public Color   radarColor;
    public float   loopSize = 3000f; // surface scene wrap period — bigger world, longer lap
    public float   gravity  = 11f;   // m/s² under the cloud deck
    public bool    invertBand;       // the band pushes UP in its upper half (Lumen Vash)
    public bool    inhabited;        // force night-side city lights on the globe

    // Fly inside this radius (the visible cloud shell) and you enter the world.
    public float EntryRadius => radius * 1.5f;

    // Liquid water reads as settled unless the author says otherwise; a Quiet
    // world is dead by definition, so it never lights up from orbit.
    public bool Inhabited => (inhabited || hasOcean) && weather != WeatherKind.Quiet;
}

// The globe out in space. Purely a landmark you fly into — no gravity, no
// terrain collider — except Titanhold's spinning ring, which really bites.
// Read from tens of kilometres away, so the budget goes into silhouette:
// limb glow, a broken cloud deck, city lights, banded rings.
public class SpacePlanet : MonoBehaviour
{
    public PlanetDef Def { get; private set; }

    const float RingHalfThick = 250f, RingSpinDeg = 8f;

    // Transparent shells all share one bounds centre, so the painter's-order
    // sort between them is undefined — each layer gets its own queue.
    const int QCloud = 3000, QHalo = 3002;

    // The ground nearly fills the entry sphere, with the clouds in the gap: you
    // fly down INTO a planet's weather, not through a bubble around it.
    // (Perlin mountains reach 1.06 x GlobeRadius, still under the clouds.)
    const float GlobeRadius = 1.36f, CloudRadius = 1.47f;

    Transform ringRoot, globe, clouds;
    float ringInner, ringOuter, ringTick, spinDeg;
    Quaternion ringTilt;

    public static SpacePlanet Create(PlanetDef def)
    {
        var go = new GameObject(def.name);
        go.transform.position = def.spacePos;
        var p = go.AddComponent<SpacePlanet>();
        p.Def = def;
        bool dead = def.weather == WeatherKind.Quiet;
        Color tint = AtmoTint(def.weather);

        // Terrain globe (Perlin mountains) on its own child so it can slowly
        // rotate; optional ocean poking through the valleys.
        var globe = new GameObject("Globe");
        globe.transform.SetParent(go.transform, false);
        globe.AddComponent<MeshFilter>().mesh =
            MeshFactory.CreatePlanetMesh(def.name.GetHashCode() & 0xFFF, def.radius * GlobeRadius);
        // Rock grain tiled over the lat/long UVs — from inside the cloud shell
        // the globe fills the screen, and a flat tint reads as a beach ball.
        globe.AddComponent<MeshRenderer>().material = WorldArt.Surface(
            WorldArt.RockTex(), def.land, Color.black, 0.05f, 0.3f, 16f, 8f);
        p.globe = globe.transform;
        p.spinDeg = Mathf.Clamp(1.5f * 700f / def.radius, 0.3f, 2f);
        if (def.hasOcean)
            p.AddSphere("Ocean", def.radius * GlobeRadius * 0.985f,
                FX.Standard(def.ocean, def.ocean * 0.25f, 0.1f, 0.95f));

        // Night-side city lights: one stationary dot system parented to the
        // terrain, so the constellations turn with the world.
        if (def.Inhabited)
            p.Shell("CityLights", globe.transform, def.radius * GlobeRadius * 1.004f,
                    def.radius * 0.011f, 320, new Color(1f, 0.78f, 0.42f, 0.55f),
                    new Color(1f, 0.55f, 0.3f, 0.35f));

        // The cloud deck IS the door: it sits just inside EntryRadius, so the
        // moment you touch the clouds is the moment the descent begins. A dead
        // world has no weather, only the faintest rim of dust.
        p.clouds = p.AddSphere("Clouds", def.radius * CloudRadius, CloudMat(def.weather, tint));

        // Limb glow. A camera-facing additive quad centred on the planet: the
        // globe's own depth carves out the disc, leaving exactly the rim. Its
        // bright edge is aimed at the star, which sells the terminator.
        var halo = new GameObject("Halo");
        halo.transform.SetParent(go.transform, false);
        halo.transform.localScale = Vector3.one * def.radius * GlobeRadius * 2.9f;
        halo.AddComponent<MeshFilter>().mesh = WorldArt.Quad();
        halo.AddComponent<MeshRenderer>().material = WorldArt.Glow(WorldArt.HaloTex(),
            new Color(tint.r, tint.g, tint.b, dead ? 0.1f : 0.55f), QHalo);
        halo.AddComponent<BillboardGlow>();

        if (def.hasBelt) p.BuildBelt();
        if (def.hasRing) p.BuildRing();
        return p;
    }

    static Material CloudMat(WeatherKind w, Color tint)
    {
        var shader = Shader.Find("StarshipCraft/Clouds");
        if (shader == null) return WorldArt.Glass(new Color(tint.r, tint.g, tint.b, 0.3f), QCloud);
        Color sunlit, shade;
        float cover, scale, bands;
        switch (w)
        {
            case WeatherKind.Dust: // storm belts wrapped right around the world
                sunlit = new Color(0.93f, 0.76f, 0.5f); shade = new Color(0.5f, 0.34f, 0.2f);
                cover = 0.72f; scale = 2f; bands = 4.5f; break;
            case WeatherKind.Snow:
                sunlit = new Color(0.96f, 0.98f, 1f); shade = new Color(0.55f, 0.65f, 0.78f);
                cover = 0.68f; scale = 2.6f; bands = 1.4f; break;
            case WeatherKind.Ember: // smoke, not vapour
                sunlit = new Color(0.42f, 0.3f, 0.26f); shade = new Color(0.16f, 0.09f, 0.08f);
                cover = 0.6f; scale = 2.8f; bands = 1.6f; break;
            case WeatherKind.Aurora:
                sunlit = new Color(0.78f, 0.97f, 0.92f); shade = new Color(0.22f, 0.5f, 0.5f);
                cover = 0.52f; scale = 2.4f; bands = 2.2f; break;
            case WeatherKind.Quiet:
                sunlit = shade = new Color(0.3f, 0.3f, 0.33f);
                cover = 0f; scale = 2f; bands = 1f; break;
            default:
                sunlit = Color.white; shade = new Color(0.46f, 0.53f, 0.64f);
                cover = 0.56f; scale = 2.4f; bands = 1.5f; break;
        }
        var m = new Material(shader) { renderQueue = QCloud };
        m.SetColor("_Color", sunlit);
        m.SetColor("_Shade", shade);
        m.SetColor("_Haze", new Color(tint.r, tint.g, tint.b, w == WeatherKind.Quiet ? 0.25f : 0.8f));
        m.SetFloat("_Cover", cover);
        m.SetFloat("_Scale", scale);
        m.SetFloat("_Bands", bands);
        return m;
    }

    // The colour the world's air scatters — drives haze, limb glow and rings.
    static Color AtmoTint(WeatherKind w)
    {
        switch (w)
        {
            case WeatherKind.Dust:   return new Color(1f, 0.78f, 0.5f);
            case WeatherKind.Snow:   return new Color(0.7f, 0.86f, 1f);
            case WeatherKind.Ember:  return new Color(1f, 0.42f, 0.22f);
            case WeatherKind.Aurora: return new Color(0.45f, 1f, 0.8f);
            case WeatherKind.Quiet:  return new Color(0.4f, 0.4f, 0.46f);
            default:                 return new Color(0.45f, 0.72f, 1f);
        }
    }

    Transform AddSphere(string sphereName, float radius, Material mat)
    {
        var s = new GameObject(sphereName);
        s.transform.SetParent(transform, false);
        s.transform.localScale = Vector3.one * radius;
        s.AddComponent<MeshFilter>().mesh = MeshFactory.CreateSphereMesh();
        s.AddComponent<MeshRenderer>().material = mat;
        return s.transform;
    }

    // A frozen cloud of additive dots on a sphere surface — one GameObject for
    // hundreds of city lights or cloud puffs, and it rides its parent.
    void Shell(string shellName, Transform parent, float radius, float size,
               int count, Color colA, Color colB)
    {
        var go = new GameObject(shellName);
        go.transform.SetParent(parent, false);
        var ps = go.AddComponent<ParticleSystem>();
        go.GetComponent<ParticleSystemRenderer>().material = FX.ParticleMat();

        var main = ps.main;
        main.startLifetime   = 1e6f;
        main.startSpeed      = 0f;
        main.startSize       = new ParticleSystem.MinMaxCurve(size * 0.45f, size);
        main.startColor      = new ParticleSystem.MinMaxGradient(colA, colB);
        main.simulationSpace = ParticleSystemSimulationSpace.Local;
        main.maxParticles    = count;
        var em = ps.emission; em.enabled = false;

        var shape = ps.shape;
        shape.shapeType       = ParticleSystemShapeType.Sphere;
        shape.radius          = radius;
        shape.radiusThickness = 0f; // surface only — no dots buried inside
        ps.Emit(count);
    }

    // Tilted ring of slow rocks + dust (Korrath). Sits outside the cloud
    // shell, so you can thread it without triggering entry.
    void BuildBelt()
    {
        var belt = new GameObject("Belt");
        belt.transform.SetParent(transform, false);
        belt.transform.localRotation = Quaternion.Euler(24f, 0f, 0f);
        var beltRb = belt.AddComponent<Rigidbody>();
        beltRb.isKinematic = true;

        // Banded sheet under the rocks: the belt reads as a structure, not a
        // handful of boulders, from a long way out.
        RingPlane(belt.transform, Def.radius * 1.62f, Def.radius * 2.25f,
                  new Color(0.8f, 0.82f, 0.9f), 0.3f);

        var rockMat = WorldArt.Surface(WorldArt.RockTex(),
            new Color(0.5f, 0.45f, 0.42f), Color.black, 0.1f, 0.35f);
        for (int i = 0; i < 70; i++)
        {
            float ang = Random.value * Mathf.PI * 2f;
            float r   = Def.radius * Random.Range(1.75f, 2.1f);
            float size = Random.Range(2.5f, 8f);
            var rock = new GameObject("BeltRock");
            rock.transform.SetParent(belt.transform, false);
            rock.transform.localPosition = new Vector3(
                Mathf.Cos(ang) * r, Def.radius * Random.Range(-0.05f, 0.05f), Mathf.Sin(ang) * r);
            rock.transform.localRotation = Random.rotation;
            rock.AddComponent<MeshFilter>().mesh =
                MeshFactory.CreateAsteroidMesh(Random.Range(0, 9999), size);
            rock.AddComponent<MeshRenderer>().material = rockMat;
            rock.AddComponent<SphereCollider>().radius = size * 0.85f;
            rock.AddComponent<Asteroid>().Size = Asteroid.AsteroidSize.Large;
        }
        FX.RingDust(belt.transform, Def.radius * 1.9f, Def.radius * 0.18f);
    }

    // The Saturn ring (Titanhold): a banded sheet, dust bands and racing
    // debris in the plane of the globe's equator, spinning. Inside = a block
    // of your hull per tick.
    void BuildRing()
    {
        ringInner = Def.radius * 2.6f;
        ringOuter = Def.radius * 3.4f;
        ringTilt  = Quaternion.Euler(10f, 0f, 0f);

        var ring = new GameObject("Ring");
        ring.transform.SetParent(transform, false);
        ring.transform.localRotation = ringTilt;
        ringRoot = ring.transform;

        // Two overlapping sheets at slightly different radii and opacities:
        // the overlap gives the banding depth a single sheet can't.
        RingPlane(ring.transform, Def.radius * 1.9f, Def.radius * 3.5f,
                  new Color(1f, 0.88f, 0.62f), 0.55f);
        RingPlane(ring.transform, Def.radius * 2.35f, Def.radius * 3.2f,
                  new Color(1f, 0.95f, 0.8f), 0.3f);

        float span = ringOuter - ringInner;
        Color[] a =
        {
            new Color(1f, 0.85f, 0.5f, 0.6f),  new Color(0.95f, 0.9f, 0.75f, 0.5f),
            new Color(0.9f, 0.7f, 0.4f, 0.55f), new Color(1f, 0.95f, 0.85f, 0.4f),
        };
        for (int i = 0; i < 4; i++)
        {
            float r = ringInner + span * (0.12f + 0.25f * i);
            FX.RingDust(ring.transform, r, span * 0.1f, 2200, 55f,
                a[i], new Color(a[i].r, a[i].g * 0.9f, a[i].b * 0.7f, a[i].a * 0.6f));
        }

        // Ring debris never breaks and never moves relative to the ring, so
        // sixty rocks become ONE mesh and one draw call under the ring root.
        var rockMatRing = WorldArt.Surface(WorldArt.RockTex(),
            new Color(0.85f, 0.7f, 0.45f), Color.black, 0.1f, 0.4f);
        var pieces = new CombineInstance[60];
        for (int i = 0; i < pieces.Length; i++)
        {
            float ang = Random.value * Mathf.PI * 2f;
            float r   = Mathf.Lerp(ringInner, ringOuter, Random.value);
            float size = Random.Range(18f, 55f);
            pieces[i].mesh = MeshFactory.CreateAsteroidMesh(Random.Range(0, 9999), size);
            pieces[i].transform = Matrix4x4.TRS(
                new Vector3(Mathf.Cos(ang) * r, Random.Range(-120f, 120f), Mathf.Sin(ang) * r),
                Random.rotation, Vector3.one);
        }
        var debris = new Mesh { name = "RingDebris" };
        debris.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
        debris.CombineMeshes(pieces, true, true);
        foreach (var p in pieces) OwnMesh.Free(p.mesh);
        var rocks = new GameObject("RingRocks");
        rocks.transform.SetParent(ring.transform, false);
        rocks.AddComponent<MeshFilter>().mesh = debris;
        rocks.AddComponent<MeshRenderer>().material = rockMatRing;
    }

    // One flat, radially banded, double-sided sheet lying in the parent's XZ
    // plane. Unlit additive, so it glows against black like real ring ice.
    void RingPlane(Transform parent, float inner, float outer, Color tint, float strength)
    {
        var g = new GameObject("RingPlane");
        g.transform.SetParent(parent, false);
        g.transform.localScale = new Vector3(outer, 1f, outer);
        g.AddComponent<MeshFilter>().mesh = WorldArt.RingMesh(inner / outer);
        g.AddComponent<MeshRenderer>().material = WorldArt.Glow(WorldArt.BandTex(),
            new Color(tint.r, tint.g, tint.b, strength), QHalo);
    }

    public bool InRing(Vector3 pos)
    {
        if (ringRoot == null) return false;
        Vector3 local = Quaternion.Inverse(ringTilt) * (pos - transform.position);
        float radial = new Vector2(local.x, local.z).magnitude;
        return radial > ringInner && radial < ringOuter && Mathf.Abs(local.y) < RingHalfThick;
    }

    void Update()
    {
        // Worlds are alive: terrain turns slowly and the clouds
        // drift against it.
        if (globe != null) globe.Rotate(Vector3.up * spinDeg * Time.deltaTime, Space.Self);
        if (clouds != null) clouds.Rotate(Vector3.up * -spinDeg * 0.35f * Time.deltaTime, Space.Self);

        if (ringRoot == null) return;
        ringRoot.Rotate(Vector3.up * RingSpinDeg * Time.deltaTime, Space.Self);

        var gm = GameManager.Instance;
        if (gm == null) return;
        ringTick -= Time.deltaTime;
        if (ringTick > 0f) return;
        ringTick = 0.45f;
        for (int i = gm.Ships.Count - 1; i >= 0; i--)
        {
            var s = gm.Ships[i];
            if (s == null || s.Remote || !InRing(s.transform.position)) continue;
            Vector3 hit = s.transform.position + Random.onUnitSphere * 2f;
            FX.Impact(hit, new Color(1f, 0.85f, 0.5f));
            s.TakeHit(hit);
        }
    }
}

// Keeps a glow quad facing the camera with its bright edge (+V in the texture)
// aimed at the star, so a planet's limb lights on the sunward side.
public class BillboardGlow : MonoBehaviour
{
    // It turns as the pilot flies round the sun (Sun.LateUpdate).
    static Vector3 SunTravel() => RenderSettings.sun != null ? RenderSettings.sun.transform.forward : Vector3.down;

    void LateUpdate()
    {
        var cam = Camera.main;
        if (cam == null) return;
        Vector3 toCam = cam.transform.position - transform.position;
        if (toCam.sqrMagnitude < 1e-4f) return;
        Vector3 up = Vector3.ProjectOnPlane(-SunTravel(), toCam);
        if (up.sqrMagnitude < 1e-4f) up = cam.transform.up;
        transform.rotation = Quaternion.LookRotation(toCam.normalized, up.normalized);
    }
}

// Shared procedural art for the world layer — the carrier, the globes and the
// surface scenes. FX and MeshFactory own the ship-side art; this owns textured
// hull plating, rock grain, glow sheets and the UV'd meshes they need (none of
// MeshFactory's shared meshes carry UVs). Everything is built once and cached:
// a surface scene is rebuilt every time the player flies into a planet.
public static class WorldArt
{
    // ── Periodic value noise ────────────────────────────────────────────────
    // Lattice-wrapped so every texture tiles seamlessly by construction.

    static float Hash(int x, int y, int seed)
    {
        int h = x * 374761393 + y * 668265263 + seed * 1442695041;
        h = (h ^ (h >> 13)) * 1274126177;
        return ((h ^ (h >> 16)) & 0xFFFF) / 65535f;
    }

    static float PN(float x, float y, int lattice, int seed)
    {
        // Plain casts: a world asks for this ten million times.
        int x0 = (int)x, y0 = (int)y;
        if (x0 > x) x0--;
        if (y0 > y) y0--;
        float fx = x - x0, fy = y - y0;
        fx = fx * fx * (3f - 2f * fx);
        fy = fy * fy * (3f - 2f * fy);
        int xa = ((x0 % lattice) + lattice) % lattice, xb = (xa + 1) % lattice;
        int ya = ((y0 % lattice) + lattice) % lattice, yb = (ya + 1) % lattice;
        float a = Hash(xa, ya, seed), b = Hash(xb, ya, seed), c = Hash(xa, yb, seed), d = Hash(xb, yb, seed);
        a += (b - a) * fx;
        c += (d - c) * fx;
        return a + (c - a) * fy;
    }

    public static float Fbm(float u, float v, int lattice, int seed, int oct)
    {
        float sum = 0f, amp = 0.5f, norm = 0f;
        int l = lattice;
        for (int i = 0; i < oct; i++)
        {
            sum += amp * PN(u * l, v * l, l, seed + i * 37);
            norm += amp;
            amp *= 0.5f;
            l *= 2;
        }
        return sum / norm;
    }

    // Fbm for a run of samples along one row of an n by n grid, starting at `from`
    // and going round the end. The same numbers as asking one at a time, but a
    // lattice corner is hashed once instead of for every sample beside it.
    public static void FbmRow(int z, int n, int from, int count, int lattice, int seed, int oct, float[] into)
    {
        for (int i = 0; i < count; i++) into[i] = 0f;
        float v = z / (float)n, amp = 0.5f, norm = 0f;
        int l = lattice;
        for (int o = 0; o < oct; o++)
        {
            float fy = v * l;
            int ya = (int)fy, s = seed + o * 37, was = -2;
            fy -= ya;
            fy = fy * fy * (3f - 2f * fy);
            ya %= l;
            int yb = (ya + 1) % l;
            float a = 0f, b = 0f, c = 0f, d = 0f;
            for (int i = 0; i < count; i++)
            {
                int x = from + i;
                if (x >= n) x -= n;
                float fx = x / (float)n * l;
                int xa = (int)fx;
                fx -= xa;
                if (xa != was)
                {
                    int xb = (xa + 1) % l;
                    if (xa == was + 1) { a = b; c = d; }
                    else { a = Hash(xa % l, ya, s); c = Hash(xa % l, yb, s); }
                    b = Hash(xb, ya, s);
                    d = Hash(xb, yb, s);
                    was = xa;
                }
                fx = fx * fx * (3f - 2f * fx);
                float p = a + (b - a) * fx, q = c + (d - c) * fx;
                into[i] += amp * (p + (q - p) * fy);
            }
            norm += amp;
            amp *= 0.5f;
            l *= 2;
        }
        for (int i = 0; i < count; i++) into[i] /= norm;
    }

    // ── Textures ────────────────────────────────────────────────────────────

    const int Res = 256;
    static Texture2D plateTex, rockTex, haloTex, bandTex, cloudTex, waveTex;

    // Grey-scale so one sheet serves every tint through the material's colour.
    static Texture2D Make(string texName, int w, int h, Color32[] px, bool tile)
    {
        var t = new Texture2D(w, h, TextureFormat.RGBA32, true);
        t.name = texName;
        t.wrapMode = tile ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
        t.filterMode = FilterMode.Trilinear;
        t.anisoLevel = 8; // mips + aniso: kilometres of ground at grazing angles
        t.SetPixels32(px);
        t.Apply(true);
        return t;
    }

    // Plain billows, stretched to the full range: the inside of a cloud bank.
    public static Texture2D CloudTex()
    {
        if (cloudTex != null) return cloudTex;
        const int n = 128;
        var px = new Color32[n * n];
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float g = Fbm(x / (float)n, y / (float)n, 4, 71, 4);
                byte c = (byte)(255f * Mathf.Clamp01((g - 0.5f) * 1.9f + 0.5f));
                px[y * n + x] = new Color32(c, c, c, 255);
            }
        cloudTex = Make("cloud", n, n, px, true);
        return cloudTex;
    }

    // Hull plating: panel grid, per-panel tone variation, rivets, weld grime.
    public static Texture2D PlateTex()
    {
        if (plateTex != null) return plateTex;
        var px = new Color32[Res * Res];
        for (int y = 0; y < Res; y++)
            for (int x = 0; x < Res; x++)
            {
                float u = x / (float)Res, v = y / (float)Res;
                float g = 0.9f + 0.16f * (Fbm(u, v, 8, 11, 3) - 0.4f);
                g += 0.05f * (Fbm(u, v, 64, 23, 2) - 0.5f);           // fine tooth
                int cx = x >> 6, cy = y >> 6;                          // 64 px panels
                g *= 0.9f + 0.18f * Hash(cx, cy, 5);                   // panel tone
                int ix = x & 63, iy = y & 63;
                bool split = (ix == 32 || ix == 33) && (cy % 2 == 0)
                          || (iy == 32 || iy == 33) && (cx % 2 == 1);  // sub-panels
                if (ix < 2 || iy < 2 || split) g *= 0.5f;              // seams
                int rx = ix < 32 ? ix : 63 - ix, ry = iy < 32 ? iy : 63 - iy;
                if (rx > 5 && rx < 9 && ry > 5 && ry < 9) g *= 1.22f;  // rivet heads
                byte c = (byte)Mathf.Clamp(g * 255f, 0f, 255f);
                px[y * Res + x] = new Color32(c, c, c, 255);
            }
        plateTex = Make("plate", Res, Res, px, true);
        return plateTex;
    }

    // Terrain / asteroid grain: lumpy fbm with thin ridged cracks and speckle.
    public static Texture2D RockTex()
    {
        if (rockTex != null) return rockTex;
        var px = new Color32[Res * Res];
        for (int y = 0; y < Res; y++)
            for (int x = 0; x < Res; x++)
            {
                float u = x / (float)Res, v = y / (float)Res;
                float g = 0.7f + 0.5f * Fbm(u, v, 4, 31, 5);
                float ridge = 1f - Mathf.Abs(Fbm(u, v, 8, 47, 3) * 2f - 1f);
                g *= 1f - 0.4f * Mathf.Pow(ridge, 7f);                 // cracks
                g += 0.07f * (Hash(x, y, 3) - 0.5f);                   // grit
                byte c = (byte)Mathf.Clamp(g * 255f, 0f, 255f);
                px[y * Res + x] = new Color32(c, c, c, 255);
            }
        rockTex = Make("rock", Res, Res, px, true);
        return rockTex;
    }

    // The face of open water, for Liquid.shader: slope in RG, height in B. Wave
    // trains running roughly downwind, each a whole number of crests across, so
    // it tiles; the sines come from one table because this is baked on arrival.
    public static Texture2D WaveTex()
    {
        if (waveTex != null) return waveTex;
        const int trains = 26;
        var rng = new System.Random(8);
        var sin = new float[Res];
        for (int i = 0; i < Res; i++) sin[i] = Mathf.Sin(i * 2f * Mathf.PI / Res);
        float[] high = new float[Res * Res], sx = new float[Res * Res], sy = new float[Res * Res];
        for (int n = 0; n < trains; n++)
        {
            float k = 2f * Mathf.Pow(1.115f, n), a = 0.6f + ((float)rng.NextDouble() - 0.5f) * 2.6f;
            int kx = Mathf.RoundToInt(k * Mathf.Cos(a)), ky = Mathf.RoundToInt(k * Mathf.Sin(a)), at = rng.Next(Res);
            float len = Mathf.Max(1f, Mathf.Sqrt(kx * kx + ky * ky)), amp = 1f / len;
            for (int y = 0; y < Res; y++)
                for (int x = 0; x < Res; x++)
                {
                    int p = kx * x + ky * y + at, i = y * Res + x;
                    float c = sin[(p + Res / 4) & (Res - 1)];
                    high[i] += amp * sin[p & (Res - 1)];
                    sx[i] += c * kx / len;
                    sy[i] += c * ky / len;
                }
        }
        var px = new Color32[Res * Res];
        for (int i = 0; i < px.Length; i++)
            px[i] = new Color32(Signed(sx[i] * 0.13f), Signed(sy[i] * 0.13f), Signed(high[i] * 0.75f), 255);
        waveTex = Make("waves", Res, Res, px, true);
        return waveTex;
    }
    static byte Signed(float v) => (byte)Mathf.Clamp(127.5f + 127.5f * v, 0f, 255f);

    // Limb glow for a planet-sized billboard: a soft ring that starts inside
    // the globe's lumpiest silhouette (so mountains can't punch a gap) and
    // fades out, brighter toward +V where the star is.
    public static Texture2D HaloTex()
    {
        if (haloTex != null) return haloTex;
        const int S = 128;
        var px = new Color32[S * S];
        for (int y = 0; y < S; y++)
            for (int x = 0; x < S; x++)
            {
                float nx = (x + 0.5f) / S * 2f - 1f, ny = (y + 0.5f) / S * 2f - 1f;
                float d = Mathf.Sqrt(nx * nx + ny * ny);
                float t = Mathf.InverseLerp(0.56f, 1f, d);
                float a = d < 0.56f ? 1f : Mathf.Pow(1f - t, 2.6f);
                float sun = 0.16f + 0.84f * Mathf.Pow(Mathf.Clamp01(0.5f + 0.55f * ny), 1.6f);
                byte al = (byte)Mathf.Clamp(a * sun * 255f, 0f, 255f);
                px[y * S + x] = new Color32(255, 255, 255, al);
            }
        haloTex = Make("halo", S, S, px, false);
        return haloTex;
    }

    // Ring banding: U is radial (clamped), V wraps around the ring.
    public static Texture2D BandTex()
    {
        if (bandTex != null) return bandTex;
        const int W = 256, H = 32;
        var px = new Color32[W * H];
        for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
            {
                float u = (x + 0.5f) / W, v = (y + 0.5f) / H;
                float band = 0.45f + 0.55f * Mathf.Abs(Mathf.Sin(u * 31f + 4f * PN(u * 8f, 0f, 8, 61)));
                band *= 0.6f + 0.6f * PN(u * 26f, v * 24f, 24, 71);    // clumping
                // Fade both rims. (Mathf.SmoothStep is an eased lerp, not the shader's
                // edge function: SmoothStep(0, 0.09, u) is just "almost zero".)
                band *= Mathf.SmoothStep(0f, 1f, u / 0.09f) * Mathf.SmoothStep(0f, 1f, (1f - u) / 0.12f);
                if (Mathf.Abs(u - 0.63f) < 0.03f) band *= 0.1f;        // Cassini gap
                if (Mathf.Abs(u - 0.29f) < 0.014f) band *= 0.25f;
                byte a = (byte)Mathf.Clamp(band * 255f, 0f, 255f);
                px[y * W + x] = new Color32(255, 255, 255, a);
            }
        var t = Make("band", W, H, px, true);
        t.wrapModeU = TextureWrapMode.Clamp;  // radial: never wrap the profile
        t.wrapModeV = TextureWrapMode.Repeat;
        bandTex = t;
        return bandTex;
    }

    // ── Materials (cached — every caller shares one instance) ───────────────

    static readonly Dictionary<string, Material> mats = new Dictionary<string, Material>();

    // Textured Standard surface. Keywords limited to _EMISSION, which FX
    // already uses, so runtime materials never hit a stripped variant.
    // tileU/tileV repeat the sheet for meshes whose UVs span 0..1 over the
    // whole surface (MeshFactory's spheres); meshes from WorldArt.Box bake
    // their own tiling into the UVs and leave these at 1.
    public static Material Surface(Texture2D tex, Color color, Color emission,
                                   float metallic = 0.6f, float smooth = 0.65f,
                                   float tileU = 1f, float tileV = 1f)
    {
        string key = "s|" + (tex == null ? "-" : tex.name) +
                     $"|{color}|{emission}|{metallic}|{smooth}|{tileU}|{tileV}";
        Material m;
        if (mats.TryGetValue(key, out m)) return m;
        m = new Material(Shader.Find("Standard"));
        m.mainTexture = tex;
        m.mainTextureScale = new Vector2(tileU, tileV);
        m.color = color;
        m.SetFloat("_Metallic", metallic);
        m.SetFloat("_Glossiness", smooth);
        if (emission.maxColorComponent > 0f)
        {
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", emission);
        }
        mats[key] = m;
        return m;
    }

    // Lit transparent shell with an explicit queue, so stacked atmosphere
    // layers keep a stable draw order instead of fighting over the sort.
    public static Material Glass(Color c, int queue)
    {
        string key = $"g|{c}|{queue}";
        Material m;
        if (mats.TryGetValue(key, out m)) return m;
        m = FX.Ghost(c);
        m.renderQueue = queue;
        mats[key] = m;
        return m;
    }

    // Unlit additive glow sheet (limb glow, ring bands, deck markings).
    public static Material Glow(Texture2D tex, Color tint, int queue)
    {
        string key = "w|" + (tex == null ? "-" : tex.name) + $"|{tint}|{queue}";
        Material m;
        if (mats.TryGetValue(key, out m)) return m;
        m = new Material(Shader.Find("StarshipCraft/Glow"));
        m.SetTexture("_MainTex", tex);
        m.SetColor("_Color", tint);
        m.renderQueue = queue;
        mats[key] = m;
        return m;
    }

    // ── Meshes (cached — keyed so repeated sizes share one mesh) ────────────

    static readonly Dictionary<string, Mesh> meshes = new Dictionary<string, Mesh>();
    static Mesh quad, hemi;
    static Mesh[] stones;

    static readonly Vector3[] FaceN =
    {
        Vector3.up, Vector3.down, Vector3.left,
        Vector3.right, Vector3.forward, Vector3.back,
    };

    // Unit cube whose UVs are pre-scaled for a box of this world size: the
    // caller still sets localScale = size, so BoxColliders and every existing
    // callsite keep working, but the plating tiles at a constant texel size.
    public static Mesh Box(Vector3 size, float texel)
    {
        Vector3 s = new Vector3(Mathf.Abs(size.x), Mathf.Abs(size.y), Mathf.Abs(size.z));
        string key = $"b|{Mathf.Round(s.x * 2f)}|{Mathf.Round(s.y * 2f)}|{Mathf.Round(s.z * 2f)}|{texel}";
        Mesh m;
        if (meshes.TryGetValue(key, out m)) return m;

        var v = new Vector3[24];
        var uv = new Vector2[24];
        var t = new int[36];
        for (int f = 0; f < 6; f++)
        {
            Vector3 n = FaceN[f];
            Vector3 u = Vector3.Cross(n, Mathf.Abs(n.y) > 0.5f ? Vector3.forward : Vector3.up);
            Vector3 w = Vector3.Cross(n, u);
            float su = Mathf.Max(0.02f, Vector3.Scale(u, s).magnitude) / texel;
            float sw = Mathf.Max(0.02f, Vector3.Scale(w, s).magnitude) / texel;
            int b = f * 4;
            v[b]     = (n - u - w) * 0.5f; uv[b]     = new Vector2(0f, 0f);
            v[b + 1] = (n - u + w) * 0.5f; uv[b + 1] = new Vector2(0f, sw);
            v[b + 2] = (n + u + w) * 0.5f; uv[b + 2] = new Vector2(su, sw);
            v[b + 3] = (n + u - w) * 0.5f; uv[b + 3] = new Vector2(su, 0f);
            int ti = f * 6;
            t[ti] = b; t[ti + 1] = b + 2; t[ti + 2] = b + 1;
            t[ti + 3] = b; t[ti + 4] = b + 3; t[ti + 5] = b + 2;
        }
        m = Build("PlateBox", v, t, uv);
        meshes[key] = m;
        return m;
    }

    // Unit XY quad facing +Z, UV 0..1 — the billboard for glow sheets.
    public static Mesh Quad()
    {
        if (quad != null) return quad;
        var v = new[]
        {
            new Vector3(-0.5f, -0.5f, 0f), new Vector3(-0.5f, 0.5f, 0f),
            new Vector3( 0.5f,  0.5f, 0f), new Vector3( 0.5f, -0.5f, 0f),
        };
        var uv = new[]
        {
            new Vector2(0f, 0f), new Vector2(0f, 1f),
            new Vector2(1f, 1f), new Vector2(1f, 0f),
        };
        quad = Build("GlowQuad", v, new[] { 0, 1, 2, 0, 2, 3 }, uv);
        return quad;
    }

    // UV'd hemisphere, unit radius, flat at y=0 — ground dressing shaped like
    // rock instead of a plastic ball (MeshFactory's sphere carries no UVs).
    public static Mesh Hemi()
    {
        if (hemi != null) return hemi;
        const int lon = 20, lat = 6;
        var v = new Vector3[(lon + 1) * (lat + 1)];
        var uv = new Vector2[v.Length];
        for (int j = 0; j <= lat; j++)
        {
            float pitch = j / (float)lat * Mathf.PI * 0.5f;
            float y = Mathf.Sin(pitch), r = Mathf.Cos(pitch);
            for (int i = 0; i <= lon; i++)
            {
                float a = i / (float)lon * Mathf.PI * 2f;
                int k = j * (lon + 1) + i;
                v[k] = new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r);
                uv[k] = new Vector2(i / (float)lon * 5f, j / (float)lat * 2.5f);
            }
        }
        var t = new int[lon * lat * 6];
        int n = 0;
        for (int j = 0; j < lat; j++)
            for (int i = 0; i < lon; i++)
            {
                int a = j * (lon + 1) + i, b = a + 1, c = a + lon + 1, d = c + 1;
                t[n++] = a; t[n++] = c; t[n++] = b;
                t[n++] = b; t[n++] = c; t[n++] = d;
            }
        hemi = Build("Hemi", v, t, uv);
        return hemi;
    }

    // Double-sided flat annulus in XZ, outer radius 1, U radial / V around.
    public static Mesh RingMesh(float inner01)
    {
        string key = $"r|{Mathf.Round(inner01 * 100f)}";
        Mesh m;
        if (meshes.TryGetValue(key, out m)) return m;

        const int segs = 96, rows = 3;
        int cols = segs + 1;
        var v = new Vector3[cols * (rows + 1)];
        var uv = new Vector2[v.Length];
        for (int j = 0; j <= rows; j++)
        {
            float f = j / (float)rows;
            float r = Mathf.Lerp(inner01, 1f, f);
            for (int i = 0; i < cols; i++)
            {
                float a = i / (float)segs * Mathf.PI * 2f;
                int k = j * cols + i;
                v[k] = new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r);
                uv[k] = new Vector2(f, i / (float)segs * 4f);
            }
        }
        var t = new int[segs * rows * 6]; // the glow shader draws both sides
        int n = 0;
        for (int j = 0; j < rows; j++)
            for (int i = 0; i < segs; i++)
            {
                int a = j * cols + i, b = a + 1, c = a + cols, d = c + 1;
                t[n++] = a; t[n++] = c; t[n++] = b;
                t[n++] = b; t[n++] = c; t[n++] = d;
            }
        m = Build("RingSheet", v, t, uv);
        meshes[key] = m;
        return m;
    }

    // A small pool of rock shapes: hundreds of boulders, six meshes.
    public static Mesh Stone(int i)
    {
        if (stones == null) stones = new Mesh[6];
        int k = ((i % 6) + 6) % 6;
        if (stones[k] == null) stones[k] = MeshFactory.CreateAsteroidMesh(k * 977 + 13, 1f);
        return stones[k];
    }

    static Mesh Build(string meshName, Vector3[] verts, int[] tris, Vector2[] uv)
    {
        var m = new Mesh { name = meshName };
        m.vertices  = verts;
        m.triangles = tris;
        m.uv        = uv;
        m.RecalculateNormals();
        m.RecalculateBounds();
        return m;
    }
}
