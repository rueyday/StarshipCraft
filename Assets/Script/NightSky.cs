using System.Collections.Generic;
using UnityEngine;

// The sky between the worlds: the Milky Way with its dust and its bright heart,
// other galaxies, nebulae, a globular cluster, and five thousand stars. Three
// draws, carried with the camera (StarfieldRoot) and sorted behind everything.
//
// The gas and the galaxies are painted once by the graphics card
// (Resources/SkyBake.shader), a strip a frame while the menu is up: no frozen
// start in a browser, and far finer than anything worth baking on the processor.
public class NightSky : MonoBehaviour
{
    const float Dome = 45000f, Stars = 42000f;
    const int Strips = 16, Cells = 8;

    // The galaxy's own frame: +X its heart, +Y its north. The heart stands high
    // off the carrier's bow, the river falling away across the view.
    static readonly Vector3 Heart = new Vector3(-0.35f, 0.42f, 0.84f);
    public static Quaternion River
    {
        get
        {
            Vector3 x = Heart.normalized, north = Quaternion.AngleAxis(-38f, x) * Vector3.ProjectOnPlane(Vector3.up, x).normalized;
            return Quaternion.LookRotation(Vector3.Cross(x, north), north);
        }
    }

    struct Thing
    {
        public int cell;          // on the sheet, counted from 1 as in SkyBake
        public float lon, lat, half, roll, gain;
        public Thing(int cell, float lon, float lat, float half, float roll, float gain)
        { this.cell = cell; this.lon = lon; this.lat = lat; this.half = half; this.roll = roll; this.gain = gain; }
    }

    // Degrees, in the galaxy's frame. Galaxies keep out of the dust, as they do.
    static readonly Thing[] things =
    {
        new Thing(1, 38f, 40f, 8.5f, 25f, 1f),     new Thing(2, -58f, 34f, 6.5f, -10f, 1f),   new Thing(3, 74f, -10f, 8.5f, 0f, 0.8f),
        new Thing(4, -26f, -31f, 7f, 32f, 1f),     new Thing(5, 96f, 27f, 2.6f, 60f, 0.9f),   new Thing(6, 24f, -23f, 2.4f, 0f, 0.9f),
        new Thing(7, -84f, -14f, 9f, 40f, 0.85f),  new Thing(8, 152f, -24f, 7f, 15f, 0.8f),
        // Further off.
        new Thing(1, 124f, 47f, 1.7f, 80f, 0.7f),  new Thing(4, -138f, 38f, 1.6f, -50f, 0.7f), new Thing(5, -122f, -44f, 1f, 0f, 0.7f),
        new Thing(1, -158f, -29f, 2.3f, 160f, 0.75f), new Thing(2, 8f, 61f, 1.6f, 100f, 0.7f), new Thing(6, -42f, 21f, 1.3f, 0f, 0.7f),
        new Thing(4, 52f, -46f, 1.3f, 75f, 0.65f), new Thing(5, 41f, 53f, 0.6f, 20f, 0.7f),   new Thing(1, -96f, 58f, 1f, 10f, 0.6f),
    };

    // Where each cell lies on the sheet, as shares of it.
    static readonly Rect[] cells =
    {
        new Rect(0f, 0f, 1f / 3f, 0.5f), new Rect(1f / 3f, 0f, 1f / 3f, 0.5f), new Rect(0f, 0.5f, 1f / 3f, 0.5f),
        new Rect(1f / 3f, 0.5f, 1f / 3f, 0.25f), new Rect(1f / 3f, 0.75f, 1f / 6f, 0.25f), new Rect(0.5f, 0.75f, 1f / 6f, 0.25f),
        new Rect(2f / 3f, 0f, 1f / 3f, 0.5f), new Rect(2f / 3f, 0.5f, 1f / 3f, 0.5f),
    };

    static Texture3D noise;

    // Random bytes in a cube; the card's own filtering turns them into value noise.
    public static Texture3D Noise
    {
        get
        {
            if (noise != null) return noise;
            const int N = 64;
            var raw = new byte[N * N * N * 4];
            new System.Random(1609).NextBytes(raw);
            var px = new Color32[N * N * N];
            for (int i = 0; i < px.Length; i++) px[i] = new Color32(raw[i * 4], raw[i * 4 + 1], raw[i * 4 + 2], raw[i * 4 + 3]);
            noise = new Texture3D(N, N, N, TextureFormat.RGBA32, false) { name = "noise", wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear };
            noise.SetPixels32(px);
            noise.Apply(false, true);
            return noise;
        }
    }

    public static Material Lit(string shader, int queue)
    {
        var m = new Material(Shader.Find("StarshipCraft/" + shader)) { renderQueue = queue };
        if (m.HasProperty("_Noise3")) m.SetTexture("_Noise3", Noise);
        return m;
    }

    RenderTexture band, sheet;
    Material brush, domeMat, sheetMat;
    int painted;
    float shown;
    public bool Ready => painted >= Strips + Cells;

    public static Vector3 Toward(int thing) => River * Around(things[thing].lon, things[thing].lat);
    public static int Things => things.Length;

    static Vector3 Around(float lon, float lat)
    {
        lon *= Mathf.Deg2Rad; lat *= Mathf.Deg2Rad;
        return new Vector3(Mathf.Cos(lon) * Mathf.Cos(lat), Mathf.Sin(lat), Mathf.Sin(lon) * Mathf.Cos(lat));
    }

    public static NightSky Create(Transform parent)
    {
        var sky = parent.gameObject.AddComponent<NightSky>();
        int small = Application.isMobilePlatform ? 2 : 1;
        sky.band = Canvas_("band", 4096 / small, 768 / small, false);
        sky.sheet = Canvas_("sheet", 1536 / small, 1024 / small, true);
        sky.brush = Lit("SkyBake", 3000);

        sky.domeMat = Lit("Sky", 3000);
        sky.domeMat.mainTexture = sky.band;
        sky.domeMat.SetFloat("_Dome", 1f);
        var dome = Part("River", parent, MeshFactory.CreateSphereMesh(), sky.domeMat, -22);
        dome.localRotation = River;
        dome.localScale = Vector3.one * Dome;

        sky.sheetMat = Lit("Sky", 3000);
        sky.sheetMat.mainTexture = sky.sheet;
        Part("Galaxies", parent, SheetMesh(), sky.sheetMat, -21).localRotation = River;
        Part("Stars", parent, StarMesh(Application.isMobilePlatform ? 3000 : 5200), Lit("Stars", 3000), -20).localRotation = River;
        sky.comet = Part("Comet", parent, WorldArt.Quad(), WorldArt.Glow(CometTex(), new Color(0.85f, 0.93f, 1f), 3000), -19);
        sky.comet.gameObject.SetActive(false);
        sky.Show(0f);
        return sky;
    }

    static RenderTexture Canvas_(string called, int w, int h, bool mips)
    {
        var rt = new RenderTexture(w, h, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear)
        { name = called, wrapModeU = TextureWrapMode.Repeat, wrapModeV = TextureWrapMode.Clamp, filterMode = mips ? FilterMode.Trilinear : FilterMode.Bilinear, useMipMap = mips, autoGenerateMips = false };
        rt.Create();
        return rt;
    }

    static Transform Part(string called, Transform parent, Mesh mesh, Material mat, int order)
    {
        var g = new GameObject(called);
        g.transform.SetParent(parent, false);
        g.AddComponent<MeshFilter>().sharedMesh = mesh;
        var r = g.AddComponent<MeshRenderer>();
        r.sharedMaterial = mat;
        r.sortingOrder = order; // behind the weather's own sky
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
        return g.transform;
    }

    void Show(float k)
    {
        domeMat.SetFloat("_Gain", k * 0.92f);
        sheetMat.SetFloat("_Gain", k * 0.62f);
    }

    void Update()
    {
        if (painted > 0 && !band.IsCreated()) painted = 0; // the card forgot (a lost device): paint it again
        if (!Ready) Paint();
        else if (shown < 1f) { shown = Mathf.Min(1f, shown + Time.unscaledDeltaTime * 0.8f); Show(shown * shown * (3f - 2f * shown)); }
        TickComet(Time.deltaTime);
    }

    // One strip of the band, or one thing on the sheet.
    public void Paint()
    {
        if (painted < Strips)
        {
            var strip = new Rect(painted / (float)Strips, 0f, 1f / Strips, 1f);
            Stroke(band, strip, strip, 0);
        }
        else Stroke(sheet, cells[painted - Strips], new Rect(0f, 0f, 1f, 1f), painted - Strips + 1);
        if (++painted == Strips + Cells) sheet.GenerateMips();
    }

    void Stroke(RenderTexture on, Rect at, Rect uv, int piece)
    {
        var was = RenderTexture.active;
        RenderTexture.active = on;
        if (piece == 0 && at.x == 0f) GL.Clear(false, true, Color.black);
        if (piece == 1) GL.Clear(false, true, Color.black);
        brush.SetFloat("_Piece", piece);
        brush.SetPass(0);
        GL.PushMatrix();
        GL.LoadOrtho();
        GL.Begin(GL.QUADS);
        GL.TexCoord2(uv.xMin, uv.yMin); GL.Vertex3(at.xMin, at.yMin, 0f);
        GL.TexCoord2(uv.xMin, uv.yMax); GL.Vertex3(at.xMin, at.yMax, 0f);
        GL.TexCoord2(uv.xMax, uv.yMax); GL.Vertex3(at.xMax, at.yMax, 0f);
        GL.TexCoord2(uv.xMax, uv.yMin); GL.Vertex3(at.xMax, at.yMin, 0f);
        GL.End();
        GL.PopMatrix();
        RenderTexture.active = was;
    }

    static Mesh SheetMesh()
    {
        int n = things.Length;
        var v = new Vector3[n * 4]; var uv = new Vector2[n * 4]; var c = new Color[n * 4]; var t = new int[n * 6];
        for (int i = 0; i < n; i++)
        {
            Thing g = things[i];
            Rect cell = cells[g.cell - 1];
            Vector3 d = Around(g.lon, g.lat);
            Quaternion q = Quaternion.LookRotation(d, Vector3.up) * Quaternion.Euler(0f, 0f, g.roll);
            float half = Mathf.Tan(g.half * Mathf.Deg2Rad) * (Dome - 1500f), tall = g.cell == 4 ? half * 0.5f : half;
            for (int k = 0; k < 4; k++)
            {
                float x = k == 1 || k == 2 ? 1f : 0f, y = k >= 2 ? 1f : 0f;
                v[i * 4 + k] = d * (Dome - 1500f) + q * new Vector3((x * 2f - 1f) * half, (y * 2f - 1f) * tall, 0f);
                uv[i * 4 + k] = new Vector2(cell.x + cell.width * x, cell.y + cell.height * y);
                c[i * 4 + k] = new Color(1f, 1f, 1f, g.gain);
            }
            Square(t, i);
        }
        var m = new Mesh { name = "Galaxies", vertices = v, uv = uv, colors = c, triangles = t };
        m.RecalculateBounds();
        return m;
    }

    static void Square(int[] t, int i)
    {
        int q = i * 4, o = i * 6;
        t[o] = q; t[o + 1] = q + 1; t[o + 2] = q + 2; t[o + 3] = q; t[o + 4] = q + 2; t[o + 5] = q + 3;
    }

    // Hot blue to cool red, as stars come.
    static readonly Color[] heat =
    {
        new Color(0.62f, 0.74f, 1f), new Color(0.78f, 0.86f, 1f), new Color(1f, 0.98f, 0.94f),
        new Color(1f, 0.9f, 0.72f), new Color(1f, 0.76f, 0.52f), new Color(1f, 0.6f, 0.42f),
    };

    static Mesh StarMesh(int n)
    {
        var rng = new System.Random(1977);
        var v = new List<Vector3>(n * 4); var c = new List<Color>(n * 4); var uv = new List<Vector2>(n * 4); var how = new List<Vector2>(n * 4);
        var t = new int[n * 6];
        for (int i = 0; i < n; i++)
        {
            bool great = i < 26, plane = i % 9 < 5 && !great;
            float lon = (float)rng.NextDouble() * 360f - 180f, lat;
            if (plane)
            {
                if (rng.NextDouble() < 0.4) lon *= 0.4f; // thicker toward the heart
                lat = ((float)(rng.NextDouble() + rng.NextDouble() + rng.NextDouble()) - 1.5f) * 15f;
            }
            else lat = Mathf.Asin((float)rng.NextDouble() * 2f - 1f) * Mathf.Rad2Deg;
            float roll = (float)rng.NextDouble();
            float bright = great ? 1.25f + 1.1f * roll * roll : 0.13f + 0.95f * Mathf.Pow(roll, 7f);
            float k = Mathf.Pow((float)rng.NextDouble(), 0.8f) * (heat.Length - 1.001f);
            Color col = Color.Lerp(heat[(int)k], heat[(int)k + 1], k - (int)k);
            Vector3 at = Around(lon, lat) * Stars;
            for (int q = 0; q < 4; q++)
            {
                v.Add(at);
                c.Add(col);
                uv.Add(new Vector2(q == 1 || q == 2 ? 1f : -1f, q >= 2 ? 1f : -1f));
                how.Add(new Vector2(bright, great ? 0.55f + 0.45f * roll : 0f));
            }
            Square(t, i);
        }
        var m = new Mesh { name = "Stars" };
        m.SetVertices(v); m.SetColors(c); m.SetUVs(0, uv); m.SetUVs(1, how); m.triangles = t;
        m.RecalculateBounds();
        return m;
    }

    // ── Now and then, a comet ────────────────────────────────────────────────

    Transform comet;
    Vector3 cometFrom, cometAxis;
    float cometT, cometWait = 25f;
    const float CometLasts = 3.4f, CometArc = 34f;

    void TickComet(float dt)
    {
        if (!comet.gameObject.activeSelf)
        {
            cometWait -= dt;
            if (cometWait > 0f) return;
            var cam = Camera.main;
            if (cam == null) return;
            cometWait = Random.Range(50f, 130f);
            // Somewhere the pilot is looking, or nobody would ever see one.
            cometFrom = (cam.transform.rotation * Quaternion.Euler(Random.Range(-22f, -4f), Random.Range(-28f, 28f), 0f)) * Vector3.forward;
            cometAxis = Vector3.Cross(cometFrom, Random.onUnitSphere).normalized;
            cometT = 0f;
            comet.gameObject.SetActive(true);
        }
        cometT += dt / CometLasts;
        if (cometT >= 1f) { comet.gameObject.SetActive(false); return; }
        Vector3 at = Quaternion.AngleAxis(cometT * CometArc, cometAxis) * cometFrom, way = Vector3.Cross(cometAxis, at);
        float grow = Mathf.Sin(cometT * Mathf.PI);
        comet.localPosition = at * 41000f;
        comet.localRotation = Quaternion.LookRotation(at, Vector3.Cross(at, way));
        comet.localScale = new Vector3(6500f * grow + 10f, 330f * (0.4f + 0.6f * grow), 1f);
    }

    static Texture2D CometTex()
    {
        const int W = 128, H = 32;
        var px = new Color32[W * H];
        for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
            {
                float u = (x + 0.5f) / W, v = Mathf.Abs((y + 0.5f) / H * 2f - 1f), wide = 0.12f + 0.5f * (1f - u);
                float tail = Mathf.Pow(u, 2.6f) * Mathf.Exp(-v * v / (wide * wide)) * 0.55f * Mathf.Clamp01((0.985f - u) * 40f);
                float dx = (u - 0.955f) * 20f, head = Mathf.Exp(-(dx * dx * 6f + v * v * 9f));
                px[y * W + x] = new Color(1f, 1f, 1f, Mathf.Clamp01((tail + head) * Mathf.Clamp01((1f - v) * 4f)));
            }
        var t = new Texture2D(W, H, TextureFormat.RGBA32, true) { name = "comet", wrapMode = TextureWrapMode.Clamp };
        t.SetPixels32(px);
        t.Apply(true, true);
        return t;
    }

    void OnDestroy()
    {
        if (band != null) band.Release();
        if (sheet != null) sheet.Release();
    }
}
