using System.Collections.Generic;
using UnityEngine;

// Every procedural mesh in the game. All of them carry UVs and tangents: the
// built-in Standard shader cannot map a texture without UVs, and lights a
// _BumpMap wrongly without tangents. The UV contract textures are authored
// against:
//   cube / hull  — a full 0..1 quad per face
//   cone / drum  — u wraps the circumference, v runs along the length
//   spheres      — longitude/latitude (u around Y, v south pole to north)
// Note for texture authors: CubeMesh is also the kilometres-wide ground plane
// in SurfaceWorld, so anything tiling must set mainTextureScale per use.
public static class MeshFactory
{
    static Mesh cube;

    // Unit cube with hard-edged normals (24 verts), shared by every block.
    public static Mesh CubeMesh()
    {
        if (cube != null) return cube;
        var v = new List<Vector3>();
        var uv = new List<Vector2>();
        var t = new List<int>();
        var normals = new[]
        {
            Vector3.up, Vector3.down, Vector3.left,
            Vector3.right, Vector3.forward, Vector3.back,
        };
        foreach (var n in normals)
        {
            Vector3 u = Vector3.Cross(n, Mathf.Abs(n.y) > 0.5f ? Vector3.forward : Vector3.up);
            Vector3 w = Vector3.Cross(n, u);
            int b = v.Count;
            v.Add((n - u - w) * 0.5f); v.Add((n - u + w) * 0.5f);
            v.Add((n + u + w) * 0.5f); v.Add((n + u - w) * 0.5f);
            // Texture u follows the face's u axis, v follows w — u x w = n on
            // every face, so no face comes out mirrored.
            uv.Add(new Vector2(0f, 0f)); uv.Add(new Vector2(0f, 1f));
            uv.Add(new Vector2(1f, 1f)); uv.Add(new Vector2(1f, 0f));
            t.AddRange(new[] { b, b + 2, b + 1, b, b + 3, b + 2 });
        }
        cube = Build("Cube", v.ToArray(), t.ToArray(), uv.ToArray());
        return cube;
    }

    static readonly Dictionary<float, Mesh> chamfers = new Dictionary<float, Mesh>();

    // Unit cube with its four Z-parallel edges cut back by c: a chamfered beam.
    // Hard-edged like CubeMesh and UV'd per face (0..1 on the four main flats
    // and both caps, narrower on the bevels to hold texel density), so the
    // block textures map as they do on a cube — which is why this
    // exists instead of an 8-segment drum, whose UV wraps the circumference and
    // would smear a panel map around the block. Max extent stays 0.5, so a
    // chamfered block still fits inside its grid cell; the cut edges leave
    // V-grooves between neighbours that read as panelled plating.
    public static Mesh ChamferMesh(float c = 0.14f)
    {
        Mesh hit;
        if (chamfers.TryGetValue(c, out hit) && hit != null) return hit;

        float e = 0.5f - Mathf.Clamp(c, 0.02f, 0.45f);
        var p = new[] // cross-section, counter-clockwise from the +X flat
        {
            new Vector2( 0.5f, -e), new Vector2( 0.5f,  e),
            new Vector2( e,  0.5f), new Vector2(-e,  0.5f),
            new Vector2(-0.5f,  e), new Vector2(-0.5f, -e),
            new Vector2(-e, -0.5f), new Vector2( e, -0.5f),
        };
        var v  = new List<Vector3>();
        var n  = new List<Vector3>();
        var uv = new List<Vector2>();
        var t  = new List<int>();

        for (int i = 0; i < 8; i++) // side faces: one quad each, u across, v along Z
        {
            Vector2 a = p[i], b = p[(i + 1) % 8];
            Vector2 d = b - a;
            var nrm = new Vector3(d.y, -d.x, 0f).normalized; // outward for CCW
            // The four main flats take a full 0..1; the narrow bevels take the
            // same texels per metre instead of squashing a whole tile into
            // 0.2 m, which would streak a rivet row down every cut edge.
            float u1 = d.magnitude / (e * 2f);
            int o = v.Count;
            v.Add(new Vector3(a.x, a.y, -0.5f)); v.Add(new Vector3(a.x, a.y, 0.5f));
            v.Add(new Vector3(b.x, b.y,  0.5f)); v.Add(new Vector3(b.x, b.y, -0.5f));
            for (int k = 0; k < 4; k++) n.Add(nrm);
            uv.Add(new Vector2(0f, 0f));  uv.Add(new Vector2(0f, 1f));
            uv.Add(new Vector2(u1, 1f)); uv.Add(new Vector2(u1, 0f));
            t.AddRange(new[] { o, o + 2, o + 1, o, o + 3, o + 2 });
        }
        for (int s = -1; s <= 1; s += 2) // the two octagonal end caps, box-mapped
        {
            float z = 0.5f * s;
            int c0 = v.Count;
            v.Add(new Vector3(0f, 0f, z)); n.Add(new Vector3(0f, 0f, s));
            uv.Add(new Vector2(0.5f, 0.5f));
            for (int i = 0; i < 8; i++)
            {
                v.Add(new Vector3(p[i].x, p[i].y, z)); n.Add(new Vector3(0f, 0f, s));
                uv.Add(new Vector2(0.5f + p[i].x * s, 0.5f + p[i].y)); // s: never mirrored
            }
            for (int i = 0; i < 8; i++)
            {
                int i0 = c0 + 1 + i, j0 = c0 + 1 + (i + 1) % 8;
                if (s > 0) t.AddRange(new[] { c0, i0, j0 });
                else       t.AddRange(new[] { c0, j0, i0 });
            }
        }
        var m = Build("Chamfer", v.ToArray(), t.ToArray(), uv.ToArray(), n.ToArray());
        chamfers[c] = m;
        return m;
    }

    // Cones are asked for by the same handful of shapes thousands of times a
    // session (every block on every ship), and each call used to allocate a
    // fresh mesh. Cache them — nothing mutates a returned cone.
    static readonly Dictionary<string, Mesh> cones = new Dictionary<string, Mesh>();

    // Capped truncated cone along +Z: radius r0 at z=0, r1 at z=height.
    // smooth=false gives flat-shaded facets, which is what makes a low-segment
    // drum read as a machined prism instead of a lumpy cylinder.
    public static Mesh CreateCone(float r0, float r1, float height, int segs = 16, bool smooth = true)
    {
        string key = $"{r0}|{r1}|{height}|{segs}|{smooth}";
        Mesh hit;
        if (cones.TryGetValue(key, out hit) && hit != null) return hit;

        var v  = new List<Vector3>();
        var n  = new List<Vector3>();
        var uv = new List<Vector2>();
        var t  = new List<int>();
        // Side normal of a truncated cone is (height*cos, height*sin, -dr):
        // setting it analytically beats RecalculateNormals, which would crease
        // the duplicated seam column and soften the cap rims.
        float nr = height, nz = r0 - r1;

        if (smooth)
        {
            // segs+1 columns — the last repeats the first at u=1 so the
            // texture does not run backwards across the seam.
            for (int i = 0; i <= segs; i++)
            {
                float a = i * Mathf.PI * 2f / segs;
                Ring(v, n, uv, a, r0, r1, height,
                     new Vector3(nr * Mathf.Cos(a), nr * Mathf.Sin(a), nz).normalized,
                     i / (float)segs);
            }
            for (int i = 0; i < segs; i++)
            {
                int i0 = i * 2;
                t.AddRange(new[] { i0, i0 + 2, i0 + 1, i0 + 2, i0 + 3, i0 + 1 });
            }
        }
        else
        {
            for (int i = 0; i < segs; i++)
            {
                float a0 = i * Mathf.PI * 2f / segs, a1 = (i + 1) * Mathf.PI * 2f / segs;
                float am = (a0 + a1) * 0.5f;
                var face = new Vector3(nr * Mathf.Cos(am), nr * Mathf.Sin(am), nz).normalized;
                int b = v.Count;
                Ring(v, n, uv, a0, r0, r1, height, face, i / (float)segs);
                Ring(v, n, uv, a1, r0, r1, height, face, (i + 1) / (float)segs);
                t.AddRange(new[] { b, b + 2, b + 1, b + 2, b + 3, b + 1 });
            }
        }
        Cap(v, n, uv, t, r0, 0f,      -1f, segs);
        Cap(v, n, uv, t, r1, height,   1f, segs);

        var m = Build("Cone", v.ToArray(), t.ToArray(), uv.ToArray(), n.ToArray());
        cones[key] = m;
        return m;
    }

    // An open bell along +Z: outer wall, rolled lip, and an inner wall you can
    // see down. Radius r0 at z=0, r1 at the mouth.
    public static Mesh CreateBell(float r0, float r1, float height, int segs = 16)
    {
        string key = $"bell|{r0}|{r1}|{height}|{segs}";
        Mesh hit;
        if (cones.TryGetValue(key, out hit) && hit != null) return hit;
        var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
        const float skin = 0.93f;
        for (int wall = 0; wall < 2; wall++)
        {
            float k = wall == 0 ? 1f : skin, side = wall == 0 ? 1f : -1f;
            int b = v.Count;
            for (int i = 0; i <= segs; i++)
            {
                float a = i * Mathf.PI * 2f / segs;
                Ring(v, n, uv, a, r0 * k, r1 * k, height,
                     new Vector3(height * Mathf.Cos(a), height * Mathf.Sin(a), r0 - r1).normalized * side, i / (float)segs);
            }
            for (int i = 0; i < segs; i++)
            {
                int o = b + i * 2;
                if (wall == 0) t.AddRange(new[] { o, o + 2, o + 1, o + 2, o + 3, o + 1 });
                else           t.AddRange(new[] { o, o + 1, o + 2, o + 2, o + 1, o + 3 });
            }
        }
        int lip = v.Count;
        for (int i = 0; i <= segs; i++)
        {
            float a = i * Mathf.PI * 2f / segs;
            for (int e = 0; e < 2; e++)
            {
                float rad = e == 0 ? r1 : r1 * skin;
                v.Add(new Vector3(Mathf.Cos(a) * rad, Mathf.Sin(a) * rad, height));
                n.Add(Vector3.forward); uv.Add(new Vector2(i / (float)segs, e));
            }
        }
        for (int i = 0; i < segs; i++)
        {
            int o = lip + i * 2;
            t.AddRange(new[] { o, o + 2, o + 1, o + 2, o + 3, o + 1 });
        }
        var m = Build("Bell", v.ToArray(), t.ToArray(), uv.ToArray(), n.ToArray());
        cones[key] = m;
        return m;
    }

    // One column of the side wall: base vertex (v=0) then top vertex (v=1).
    static void Ring(List<Vector3> v, List<Vector3> n, List<Vector2> uv,
                     float a, float r0, float r1, float height, Vector3 nrm, float u)
    {
        float c = Mathf.Cos(a), s = Mathf.Sin(a);
        v.Add(new Vector3(c * r0, s * r0, 0f));     n.Add(nrm); uv.Add(new Vector2(u, 0f));
        v.Add(new Vector3(c * r1, s * r1, height)); n.Add(nrm); uv.Add(new Vector2(u, 1f));
    }

    // End disc facing dz (-1 = base, +1 = top). Its own verts, so the rim
    // stays a crisp machined edge, with polar UVs so a texture reads as
    // concentric turning marks rather than a smear.
    static void Cap(List<Vector3> v, List<Vector3> n, List<Vector2> uv, List<int> t,
                    float r, float z, float dz, int segs)
    {
        if (r <= 0.0001f) return; // a pointed tip needs no cap
        var nrm = new Vector3(0f, 0f, dz);
        int c = v.Count;
        v.Add(new Vector3(0f, 0f, z)); n.Add(nrm); uv.Add(new Vector2(0.5f, 0.5f));
        for (int i = 0; i < segs; i++)
        {
            float a = i * Mathf.PI * 2f / segs;
            float cs = Mathf.Cos(a), sn = Mathf.Sin(a);
            v.Add(new Vector3(cs * r, sn * r, z)); n.Add(nrm);
            uv.Add(new Vector2(0.5f + 0.5f * cs, 0.5f + 0.5f * sn * dz)); // dz: never mirrored
        }
        for (int i = 0; i < segs; i++)
        {
            int i0 = c + 1 + i, j0 = c + 1 + (i + 1) % segs;
            if (dz < 0f) t.AddRange(new[] { c, j0, i0 });
            else         t.AddRange(new[] { c, i0, j0 });
        }
    }

    // One mesh containing a cube per occupied grid cell. Assigned to a convex
    // MeshCollider, PhysX cooks it down to the ship's convex hull.
    public static Mesh BuildHullMesh(ShipBlueprint bp)
    {
        var v = new List<Vector3>();
        var uv = new List<Vector2>();
        var t = new List<int>();
        foreach (var kv in bp.Blocks)
        {
            var src = ShapeMesh.Solid(kv.Value.shape, kv.Value.turn);
            int b = v.Count;
            foreach (var p in src.corners) { v.Add(bp.At(p + (Vector3)kv.Key)); uv.Add(Vector2.zero); }
            foreach (var i in src.tris) t.Add(b + i);
        }
        // collider = true: this mesh is never rendered and is rebuilt every
        // time a block dies, so skip the normal/tangent pass mid-firefight.
        return Build("Hull", v.ToArray(), t.ToArray(), uv.ToArray(), null, true);
    }

    // How far out a rock's skin is along n: lumps, a long axis, a few flat
    // faces where pieces came off, and a crater or two. Between 0.6 and 1.3.
    static float Rock(Vector3 n, Vector3[] cuts, float[] depth, Vector3 axis, int seed)
    {
        float r = 0.74f + 0.5f * Mathf.PerlinNoise(n.x * 1.8f + n.y * 0.9f + seed * 0.137f, n.z * 1.8f - n.y * 1.1f + seed * 0.093f)
                + 0.1f * (Mathf.PerlinNoise(n.x * 5f - n.y * 4f + seed * 0.31f, n.z * 5f + n.y * 3f + 60f) - 0.5f);
        r *= 0.86f + 0.2f * Mathf.Abs(Vector3.Dot(n, axis));
        for (int i = 0; i < cuts.Length; i++)
        {
            float d = Vector3.Dot(n, cuts[i]);
            if (i < 4) { if (d > 0f && r * d > depth[i]) r = depth[i] / d; } // a face
            else if (d > 0.86f) { float t = (d - 0.86f) / 0.14f; r -= 0.13f * Mathf.Sin(Mathf.Min(1f, t * 1.6f) * Mathf.PI * 0.5f) - 0.05f * Mathf.Clamp01(1f - t * 5f); }
        }
        return r;
    }

    static void RockPlan(int seed, out Vector3[] cuts, out float[] depth)
    {
        var rng = new System.Random(seed);
        cuts = new Vector3[7]; depth = new float[7];
        for (int i = 0; i < cuts.Length; i++)
        {
            float y = (float)rng.NextDouble() * 2f - 1f, a = (float)rng.NextDouble() * Mathf.PI * 2f, s = Mathf.Sqrt(1f - y * y);
            cuts[i] = new Vector3(Mathf.Cos(a) * s, y, Mathf.Sin(a) * s);
            depth[i] = 0.7f + 0.2f * (float)rng.NextDouble();
        }
    }

    // A chipped, cratered rock. Small enough for Unity to batch: keep it at 2.
    public static Mesh CreateAsteroidMesh(int seed, float radius = 1f)
    {
        var (verts, tris) = Icosphere(2);
        Vector3[] cuts; float[] depth;
        RockPlan(seed, out cuts, out depth);
        for (int i = 0; i < verts.Length; i++)
        {
            Vector3 n = verts[i].normalized;
            verts[i] = n * radius * Rock(n, cuts, depth, cuts[6], seed);
        }
        return BuildSphere("Asteroid", verts, tris);
    }

    // Half of a big one (side -1 or 1 along x), broken open. Submesh 0 is the
    // old skin, 1 the torn face.
    public static Mesh CreateHalfRock(int seed, float radius, int side, int subs)
    {
        var (verts, tris) = Icosphere(subs);
        Vector3[] cuts; float[] depth;
        RockPlan(seed, out cuts, out depth);
        var torn = new bool[verts.Length];
        for (int i = 0; i < verts.Length; i++)
        {
            Vector3 n = verts[i].normalized, p = n * radius * Rock(n, cuts, depth, cuts[6], seed);
            if (subs > 3) p += n * radius * 0.05f * (Mathf.PerlinNoise(n.x * 14f + n.y * 9f + 50f, n.z * 14f - n.y * 9f + 50f) - 0.5f);
            if (p.x * side < 0f)
            {
                torn[i] = true; // crags on the break, the same ones on both halves
                float crag = Mathf.PerlinNoise(p.y * 0.022f + 90f, p.z * 0.022f + 90f) - 0.5f + 0.45f * Mathf.Abs(Mathf.PerlinNoise(p.y * 0.07f + 90f, p.z * 0.07f + 90f) - 0.5f);
                p.x = crag * radius * 0.24f * Mathf.Clamp01(-p.x * side / (radius * 0.12f));
            }
            verts[i] = p;
        }
        var m = BuildSphere("HalfRock", verts, tris);
        var skin = new List<int>(); var face = new List<int>();
        var all = m.vertices; var normals = m.normals; var uv = m.uv; tris = m.triangles;
        for (int i = 0; i < tris.Length; i += 3)
        {
            // BuildSphere only adds copies at the end, so ask the point itself.
            bool open = tris[i] < torn.Length && tris[i + 1] < torn.Length && tris[i + 2] < torn.Length
                ? torn[tris[i]] && torn[tris[i + 1]] && torn[tris[i + 2]]
                : (normals[tris[i]] + normals[tris[i + 1]] + normals[tris[i + 2]]).x * side < -1.8f && Mathf.Abs(all[tris[i]].x) < radius * 0.12f;
            var to = open ? face : skin;
            to.Add(tris[i]); to.Add(tris[i + 1]); to.Add(tris[i + 2]);
        }
        m.subMeshCount = 2;
        m.SetTriangles(skin, 0); m.SetTriangles(face, 1);
        return m;
    }

    static Mesh unitSphere;

    // Smooth unit-radius sphere (used for oceans and atmospheres).
    public static Mesh CreateSphereMesh()
    {
        if (unitSphere != null) return unitSphere;
        var (v, t) = Icosphere(4);
        unitSphere = BuildSphere("Sphere", v, t);
        return unitSphere;
    }

    // Fine enough that the sun's edge is round from close to.
    public static Mesh FineSphere()
    {
        var (v, t) = Icosphere(5);
        return BuildSphere("Fine sphere", v, t);
    }

    // A net of radius 1. The camera sits inside it, where an even sheet of colour
    // would only tint the whole view.
    static Mesh dome;
    public static Mesh DomeMesh()
    {
        if (dome != null) return dome;
        var (v, t) = Icosphere(2);
        var verts = new List<Vector3>();
        var tris = new List<int>();
        for (int i = 0; i < t.Length; i++)
        {
            int p = t[i], q = t[i % 3 == 2 ? i - 2 : i + 1];
            if (p > q) continue; // every edge is met twice, once each way
            Vector3 side = Vector3.Cross(v[p], v[q]).normalized * 0.006f;
            int n = verts.Count;
            verts.Add(v[p] - side); verts.Add(v[p] + side); verts.Add(v[q] + side); verts.Add(v[q] - side);
            tris.AddRange(new[] { n, n + 1, n + 2, n, n + 2, n + 3 });
        }
        dome = new Mesh { name = "Dome" };
        dome.SetVertices(verts);
        dome.SetTriangles(tris, 0);
        dome.RecalculateBounds();
        return dome;
    }

    // Planet terrain: dense icosphere with layered Perlin mountains and
    // valleys. Valleys dip below the ocean sphere, forming continents.
    public static Mesh CreatePlanetMesh(int seed, float radius)
    {
        var (verts, tris) = Icosphere(6); // fine enough for a coastline that fills the screen
        for (int i = 0; i < verts.Length; i++)
        {
            Vector3 n = verts[i];
            float h = Mathf.PerlinNoise(n.x * 2.2f + seed * 0.13f, n.z * 2.2f + seed * 0.71f)
                    + 0.5f * Mathf.PerlinNoise(n.y * 4.5f + seed * 0.37f, n.x * 4.5f);
            h /= 1.5f;
            // Ragged coasts and broken ridges; small, so peaks stay under the clouds.
            h += 0.10f * (Mathf.PerlinNoise(n.x * 9f + n.y * 5f + seed, n.z * 9f - n.y * 5f + 40f) - 0.5f)
               + 0.05f * (Mathf.PerlinNoise(n.x * 23f - n.y * 13f + 80f, n.z * 23f + n.y * 13f + seed) - 0.5f);
            verts[i] = n * radius * (0.94f + h * 0.12f);
        }
        return BuildSphere("Planet", verts, tris);
    }

    // ── Icosphere ────────────────────────────────────────────────────────────

    static (Vector3[] v, int[] t) Icosphere(int subs)
    {
        float g = (1f + Mathf.Sqrt(5f)) * 0.5f;
        var v = new List<Vector3>
        {
            N(-1, g, 0), N( 1, g, 0), N(-1,-g, 0), N( 1,-g, 0),
            N( 0,-1, g), N( 0, 1, g), N( 0,-1,-g), N( 0, 1,-g),
            N( g, 0,-1), N( g, 0, 1), N(-g, 0,-1), N(-g, 0, 1),
        };
        var f = new List<int>
        {
             0,11, 5,  0, 5, 1,  0, 1, 7,  0, 7,10,  0,10,11,
             1, 5, 9,  5,11, 4, 11,10, 2, 10, 7, 6,  7, 1, 8,
             3, 9, 4,  3, 4, 2,  3, 2, 6,  3, 6, 8,  3, 8, 9,
             4, 9, 5,  2, 4,11,  6, 2,10,  8, 6, 7,  9, 8, 1,
        };
        for (int s = 0; s < subs; s++)
        {
            var cache = new Dictionary<long, int>();
            var nf = new List<int>();
            for (int i = 0; i < f.Count; i += 3)
            {
                int a = f[i], b = f[i+1], c = f[i+2];
                int ab = Mid(a, b, v, cache), bc = Mid(b, c, v, cache), ca = Mid(c, a, v, cache);
                nf.AddRange(new[]{ a,ab,ca, b,bc,ab, c,ca,bc, ab,bc,ca });
            }
            f = nf;
        }
        return (v.ToArray(), f.ToArray());
    }

    static Vector3 N(float x, float y, float z) => new Vector3(x, y, z).normalized;

    static int Mid(int a, int b, List<Vector3> v, Dictionary<long, int> c)
    {
        long key = (long)Mathf.Min(a,b) * 1000000 + Mathf.Max(a,b);
        if (c.TryGetValue(key, out int idx)) return idx;
        idx = v.Count;
        v.Add(((v[a] + v[b]) * 0.5f).normalized);
        c[key] = idx;
        return idx;
    }

    // Longitude/latitude UV of a direction: u around +Y, v from south (0) to
    // north (1). Icospheres have no vertex exactly on a pole, so no pinch.
    static Vector2 LatLon(Vector3 p)
    {
        Vector3 d = p.normalized;
        return new Vector2(0.5f + Mathf.Atan2(d.x, -d.z) / (Mathf.PI * 2f),
                           0.5f + Mathf.Asin(Mathf.Clamp(d.y, -1f, 1f)) / Mathf.PI);
    }

    // Shared tail of every sphere: lat/long UVs with a welded wrap seam.
    static Mesh BuildSphere(string name, Vector3[] verts, int[] tris)
    {
        var v  = new List<Vector3>(verts);
        var uv = new List<Vector2>(verts.Length);
        for (int i = 0; i < verts.Length; i++) uv.Add(LatLon(verts[i]));

        // A triangle straddling u=0 would run the texture backwards across one
        // column of faces, so give its low-u corners a copy at u+1.
        var dup = new Dictionary<int, int>();
        for (int i = 0; i < tris.Length; i += 3)
        {
            float lo = 2f, hi = -1f;
            for (int k = 0; k < 3; k++)
            {
                float u = uv[tris[i + k]].x;
                lo = Mathf.Min(lo, u); hi = Mathf.Max(hi, u);
            }
            if (hi - lo <= 0.5f) continue;
            for (int k = 0; k < 3; k++)
            {
                int idx = tris[i + k];
                if (uv[idx].x > 0.5f) continue;
                int d;
                if (!dup.TryGetValue(idx, out d))
                {
                    d = v.Count;
                    v.Add(v[idx]);
                    uv.Add(new Vector2(uv[idx].x + 1f, uv[idx].y));
                    dup[idx] = d;
                }
                tris[i + k] = d;
            }
        }

        var m = new Mesh { name = name };
        m.vertices  = v.ToArray();
        m.triangles = tris;
        m.uv        = uv.ToArray();
        m.RecalculateNormals();
        if (dup.Count > 0)
        {
            // RecalculateNormals averages per vertex INDEX, so the seam copies
            // end up one-sided and light as a hard crease down the globe.
            // Weld each pair back to a shared normal.
            var nrm = m.normals;
            foreach (var kv in dup)
            {
                Vector3 a = (nrm[kv.Key] + nrm[kv.Value]).normalized;
                nrm[kv.Key] = a; nrm[kv.Value] = a;
            }
            m.normals = nrm;
        }
        m.RecalculateTangents();
        m.RecalculateBounds();
        return m;
    }

    static Mesh Build(string name, Vector3[] verts, int[] tris, Vector2[] uv,
                      Vector3[] normals = null, bool collider = false)
    {
        var m = new Mesh { name = name };
        m.vertices  = verts;
        m.triangles = tris;
        if (uv != null) m.uv = uv;
        if (!collider)
        {
            if (normals != null) m.normals = normals;
            else m.RecalculateNormals();
            m.RecalculateTangents(); // Standard shader needs these for _BumpMap
        }
        m.RecalculateBounds();
        return m;
    }
}
