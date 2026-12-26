using System;
using System.Collections.Generic;
using UnityEngine;

// Where the little pictures of things are taken: the thing itself, by its own
// lamp, on nothing. A picture is handed out blank and develops a moment later,
// a sheet of up to sixteen a frame, so a whole palette asked for at once doesn't stop the game.
// Ask through ShipPicture.
public class Studio : MonoBehaviour
{
    public const int Layer = 28; // nothing else is ever on it
    public const int Size = 96;
    const int Across = 4, Sheet = Across * Across;
    const float Room = 1.8f;      // metres of set each thing gets
    const long Budget = 5;       // milliseconds of setting up a frame

    struct Order { public Texture2D picture; public Action<Transform> set; public float fit; }
    static readonly Queue<Order> orders = new Queue<Order>();
    static Studio one;

    Camera lens;
    Light lamp, fill;

    // `set` puts the thing under the transform it is given, round its middle.
    // `fit`: if it reaches further than this from there, it is made smaller.
    public static Texture2D Take(string title, Action<Transform> set, float fit)
    {
        var t = new Texture2D(Size, Size, TextureFormat.RGBA32, false)
        { name = title, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.HideAndDontSave };
        t.SetPixels32(new Color32[Size * Size]);
        t.Apply(false, false);
        orders.Enqueue(new Order { picture = t, set = set, fit = fit });
        if (one == null && Application.isPlaying)
        {
            var go = new GameObject("Studio");
            DontDestroyOnLoad(go);
            one = go.AddComponent<Studio>();
        }
        return t;
    }

    public static int Waiting => orders.Count;

    void Awake()
    {
        lens = new GameObject("Lens").AddComponent<Camera>();
        lens.transform.SetParent(transform, false);
        lens.enabled = false;
        lens.orthographic = true;
        lens.orthographicSize = Room * Across * 0.5f;
        lens.aspect = 1f;
        lens.nearClipPlane = 0.1f;
        lens.farClipPlane = 40f;
        lens.clearFlags = CameraClearFlags.SolidColor;
        lens.backgroundColor = Color.clear;
        lens.cullingMask = 1 << Layer;
        lens.allowHDR = false;
        lens.useOcclusionCulling = false;
        // From over the right bow, so the nose comes toward you and slopes show their side.
        lens.transform.rotation = Quaternion.LookRotation(new Vector3(-1f, -0.72f, -0.62f));
        lamp = Lamp(new Vector3(-0.25f, -1f, -0.7f), 0.95f, new Color(1f, 0.96f, 0.9f));
        fill = Lamp(new Vector3(-0.9f, 0.1f, 0.5f), 0.4f, new Color(0.6f, 0.75f, 1f));
    }

    Light Lamp(Vector3 way, float bright, Color tint)
    {
        var l = new GameObject("Lamp").AddComponent<Light>();
        l.transform.SetParent(transform, false);
        l.transform.rotation = Quaternion.LookRotation(way);
        l.type = LightType.Directional;
        l.intensity = bright;
        l.color = tint;
        l.cullingMask = 1 << Layer;
        l.renderMode = LightRenderMode.ForcePixel;
        l.enabled = false;
        return l;
    }

    void Update()
    {
        if (orders.Count > 0) Develop();
    }

    void Develop()
    {
        var clock = System.Diagnostics.Stopwatch.StartNew();
        var root = new GameObject("Set").transform;
        var taken = new List<Order>();
        Vector3 right = lens.transform.right, up = lens.transform.up, back = lens.transform.forward;
        while (orders.Count > 0 && taken.Count < Sheet && (taken.Count == 0 || clock.ElapsedMilliseconds < Budget))
        {
            var o = orders.Dequeue();
            if (o.picture == null) continue; // its owner threw it away
            int i = taken.Count;
            var t = new GameObject("Item").transform;
            t.SetParent(root, false);
            o.set(t);
            Fit(t, o.fit);
            t.position += (right * (i % Across - 1.5f) + up * (i / Across - 1.5f)) * Room + back * 20f;
            taken.Add(o);
        }
        foreach (var t in root.GetComponentsInChildren<Transform>()) t.gameObject.layer = Layer;
        if (taken.Count > 0) Expose(taken);
        root.gameObject.SetActive(false); // gone from sight now, not at the end of the frame
        Destroy(root.gameObject);
    }

    static void Fit(Transform t, float fit)
    {
        var all = new Bounds();
        bool any = false;
        foreach (var r in t.GetComponentsInChildren<Renderer>()) { if (any) all.Encapsulate(r.bounds); else { all = r.bounds; any = true; } }
        float reach = all.extents.magnitude;
        if (!any || reach <= fit) return;
        float k = fit / reach;
        t.localScale *= k;
        t.position -= all.center * k;
    }

    void Expose(List<Order> taken)
    {
        // The world's own lights and haze are kept out of it.
        var others = new List<Light>();
        foreach (var l in FindObjectsOfType<Light>()) if (l.enabled && l.type == LightType.Directional) { l.enabled = false; others.Add(l); }
        bool haze = RenderSettings.fog;
        Color dim = RenderSettings.ambientLight;
        var mode = RenderSettings.ambientMode;
        RenderSettings.fog = false;
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.34f, 0.36f, 0.42f);
        lamp.enabled = fill.enabled = true;

        const int Wide = Size * Across;
        var film = RenderTexture.GetTemporary(Wide, Wide, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Default, 4);
        var was = RenderTexture.active;
        lens.targetTexture = film;
        lens.Render();
        lens.targetTexture = null;
        RenderTexture.active = film;
        var strip = new Texture2D(Wide, Wide, TextureFormat.RGBA32, false);
        int rows = (taken.Count + Across - 1) / Across * Size;
        strip.ReadPixels(new Rect(0f, 0f, Wide, rows), 0, 0, false);
        RenderTexture.active = was;
        RenderTexture.ReleaseTemporary(film);

        lamp.enabled = fill.enabled = false;
        foreach (var l in others) l.enabled = true;
        RenderSettings.fog = haze;
        RenderSettings.ambientMode = mode;
        RenderSettings.ambientLight = dim;

        var px = strip.GetPixels32();
        var cut = new Color32[Size * Size];
        for (int i = 0; i < taken.Count; i++)
        {
            int left = i % Across * Size, low = i / Across * Size;
            for (int y = 0; y < Size; y++)
                for (int x = 0; x < Size; x++) cut[y * Size + x] = Clear(px[(low + y) * Wide + left + x]);
            taken[i].picture.SetPixels32(cut);
            taken[i].picture.Apply(false, true);
        }
        Destroy(strip);
    }

    // Smoothed edges were mixed with the black behind them: take that out again.
    static Color32 Clear(Color32 c)
    {
        // Glass leaves no mark in the alpha: go by how bright it is.
        if (c.a == 0) c.a = (byte)Mathf.Min(255, Mathf.Max(c.r, Mathf.Max(c.g, c.b)) * 5 / 4);
        if (c.a == 0 || c.a == 255) return c;
        float k = 255f / c.a;
        return new Color32((byte)Mathf.Min(255f, c.r * k), (byte)Mathf.Min(255f, c.g * k), (byte)Mathf.Min(255f, c.b * k), c.a);
    }
}
