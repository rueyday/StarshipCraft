using UnityEngine;

// Jump gates. One hangs outside every world, one beside every capital city and
// one off the carrier's bow. Fly through any of them, either way, and pick
// where to come out (GameManager.CheckGates / GuiGate / BeginJump).
//
// No colliders: clipping the ring is not a way to lose a wing.
public class Gate : MonoBehaviour
{
    public static readonly Color Tint = new Color(0.72f, 0.5f, 1f);

    public float Radius { get; private set; }

    // Where a ship comes out, already clear of the ring and flying away from it.
    public Vector3 Exit => transform.position + transform.forward * 30f;

    public static Gate Create(Transform parent, Vector3 pos, Quaternion rot, float radius)
    {
        var go = new GameObject("Gate");
        go.transform.SetParent(parent, false);
        go.transform.SetPositionAndRotation(pos, rot);
        var g = go.AddComponent<Gate>();
        g.Radius = radius;

        var plate = WorldArt.PlateTex();
        g.Part("Ring", RingMesh(), WorldArt.Surface(plate, new Color(0.34f, 0.36f, 0.4f), Color.black, 0.8f, 0.5f),
               Vector3.zero, Quaternion.identity, Vector3.one * radius);
        g.Part("Film", DiscMesh(), FilmMat(), Vector3.zero, Quaternion.identity, Vector3.one * radius);

        // Clamps round the rim, every other one a lamp.
        var dark = WorldArt.Surface(plate, new Color(0.17f, 0.18f, 0.21f), Color.black, 0.75f, 0.45f);
        var lamp = FX.Standard(Color.black, Tint * 1.4f, 0f, 0f);
        for (int i = 0; i < 12; i++)
        {
            var turn = Quaternion.Euler(0f, 0f, i * 30f);
            bool lit = i % 2 == 0;
            g.Part(lit ? "Lamp" : "Clamp", MeshFactory.CubeMesh(), lit ? lamp : dark,
                   turn * Vector3.up * radius * 1.07f, turn,
                   (lit ? new Vector3(0.07f, 0.06f, 0.24f) : new Vector3(0.2f, 0.17f, 0.3f)) * radius);
        }
        return g;
    }

    void Part(string partName, Mesh mesh, Material mat, Vector3 at, Quaternion rot, Vector3 size)
    {
        var go = new GameObject(partName);
        go.transform.SetParent(transform, false);
        go.transform.localPosition = at;
        go.transform.localRotation = rot;
        go.transform.localScale = size;
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        go.AddComponent<MeshRenderer>().sharedMaterial = mat;
    }

    // Did something that moved from a to b this frame go through the film?
    // Swept, because turbo covers several metres a frame.
    public bool Crossed(Vector3 a, Vector3 b)
    {
        Vector3 from = transform.InverseTransformPoint(a), to = transform.InverseTransformPoint(b);
        if (from.z > 0f == to.z > 0f) return false;
        Vector3 at = Vector3.Lerp(from, to, from.z / (from.z - to.z));
        return new Vector2(at.x, at.y).magnitude < Radius;
    }

    static Mesh ring, disc;
    static Material film;

    static Material FilmMat()
    {
        if (film != null) return film;
        film = new Material(Shader.Find("StarshipCraft/Gate"));
        film.renderQueue = 3200; // over a planet's rings, which sort by their far-off centre
        film.SetTexture("_Noise", WorldArt.CloudTex());
        film.SetColor("_Deep", new Color(0.13f, 0.05f, 0.38f));
        film.SetColor("_Bright", new Color(0.8f, 0.68f, 1f));
        return film;
    }

    // A flat-sided hoop just outside a unit circle.
    static Mesh RingMesh()
    {
        if (ring != null) return ring;
        const int around = 64, sides = 8;
        var v = new Vector3[(around + 1) * (sides + 1)];
        var n = new Vector3[v.Length];
        var uv = new Vector2[v.Length];
        for (int i = 0; i <= around; i++)
            for (int j = 0; j <= sides; j++)
            {
                float a = i * Mathf.PI * 2f / around, b = (j + 0.5f) * Mathf.PI * 2f / sides;
                var outward = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f);
                int k = i * (sides + 1) + j;
                n[k] = outward * Mathf.Cos(b) + Vector3.forward * Mathf.Sin(b);
                v[k] = outward * (1.07f + 0.075f * Mathf.Cos(b)) + Vector3.forward * 0.11f * Mathf.Sin(b);
                uv[k] = new Vector2(i * 16f / around, j / (float)sides);
            }
        var t = new int[around * sides * 6];
        int m = 0;
        for (int i = 0; i < around; i++)
            for (int j = 0; j < sides; j++)
            {
                int a = i * (sides + 1) + j, b = a + sides + 1;
                t[m++] = a; t[m++] = b; t[m++] = a + 1;
                t[m++] = a + 1; t[m++] = b; t[m++] = b + 1;
            }
        ring = new Mesh { name = "Gate ring", vertices = v, normals = n, uv = uv, triangles = t };
        ring.RecalculateTangents();
        return ring;
    }

    static Mesh DiscMesh()
    {
        if (disc != null) return disc;
        const int around = 64;
        var v = new Vector3[around + 1];
        var t = new int[around * 3];
        for (int i = 0; i < around; i++)
        {
            float a = i * Mathf.PI * 2f / around;
            v[i + 1] = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f);
            t[i * 3] = 0; t[i * 3 + 1] = i + 1; t[i * 3 + 2] = (i + 1) % around + 1;
        }
        disc = new Mesh { name = "Gate film", vertices = v, triangles = t };
        disc.RecalculateNormals();
        return disc;
    }
}
