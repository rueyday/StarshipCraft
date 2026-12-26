using System.Collections.Generic;
using UnityEngine;

// The sun, as a place. It hangs well outside the system, on the side the light
// comes from, and three things happen on the way in, in this order: its pull
// takes hold (Reach), its heat (Hot), and the ground, if that is the word.
//
//   Pull   — part of GravityField.Sample, so ships, rocks and salvage all feel it.
//            It grows toward the surface; how low a ship can go and still climb
//            out on its engines depends on the engines (NoReturn).
//   Heat   — a hull with no sun shield block starts to burn at once; each mark
//            holds to a lower height (HoldsTo). Outermost blocks go first. The
//            ordinary shields do nothing against it.
//   Touch  — nothing survives. The pilot is back in the shipyard with the design,
//            the credits and the score they had (GameManager.LostToSun).
//
// In the mirror's shade at Parasol there is neither heat nor pull (Parasol.cs).
// Everything here is a constant: friends share one sun.
public class Sun : MonoBehaviour
{
    // Metres. Heights are above the surface.
    public const float Radius = 2600f, Distance = 34000f, Reach = 5200f, Hot = 4300f;
    public const float MaxPull = 95f; // at the surface, m/s2

    // The way its light travels at the carrier: Euler(35, -60, 0) forward.
    public static readonly Vector3 Light = new Vector3(-0.709406f, -0.573576f, 0.409576f);
    public static readonly Vector3 Centre = new Vector3(0.709406f * Distance, 0.573576f * Distance, -0.409576f * Distance);

    public static readonly Color Tint = new Color(1f, 0.78f, 0.25f);

    static readonly float[] holds = { Hot, 2300f, 1000f, 90f };
    public static float HoldsTo(int mark) => holds[Mathf.Clamp(mark, 0, 3)];

    public static float Height(Vector3 at) => (at - Centre).magnitude - Radius;
    public static bool Near(Vector3 at) => (at - Centre).sqrMagnitude < (Radius + Reach) * (Radius + Reach);

    // Metres a second squared, straight in. Zero beyond Reach and in Parasol's lee.
    public static Vector3 Pull(Vector3 at)
    {
        Vector3 out_ = at - Centre;
        float far = out_.sqrMagnitude;
        if (far >= (Radius + Reach) * (Radius + Reach) || far < 1f) return Vector3.zero;
        far = Mathf.Sqrt(far);
        return out_ * (-Strength(far - Radius) * Parasol.Loose(at) / far);
    }

    public static float Strength(float height)
    {
        float k = 1f - Mathf.Clamp01(height / Reach);
        return MaxPull * k * k;
    }

    // The height below which engines giving this much (m/s2) lose to the pull.
    public static float NoReturn(float accel) =>
        accel <= 0f ? Reach : accel >= MaxPull ? 0f : Reach * (1f - Mathf.Sqrt(accel / MaxPull));

    // How hot a hull is a moment later: 0 cold, 1 burning. A shield that is
    // holding warms and stops short of it.
    public static float Warm(float heat, float height, int mark, bool shade, float dt)
    {
        if (shade || height >= Hot) return Mathf.Max(0f, heat - dt * 0.3f);
        float limit = HoldsTo(mark);
        if (height >= limit) return Mathf.MoveTowards(heat, 0.65f * (Hot - height) / (Hot - limit), dt * 0.35f);
        float deep = Deep(height, mark);
        return Mathf.Min(1f, heat + dt / (mark == 0 ? Mathf.Lerp(3.2f, 0.6f, deep * 2.5f) : Mathf.Lerp(6f, 1.2f, deep * 1.5f)));
    }

    static float Deep(float height, int mark) { float l = HoldsTo(mark); return Mathf.Clamp01((l - height) / l); }

    // Seconds a hull lasts once it is alight, whatever its size.
    public static float Lasts(float height, int mark) => Mathf.Lerp(12f, 2.4f, Deep(height, mark) * 1.6f);

    // ── The thing itself ─────────────────────────────────────────────────────

    Material face, glow;
    Light lamp;
    Color lampWas;
    float brightWas;
    Transform star;

    public static Sun Create(Transform space, Light lamp)
    {
        var go = new GameObject("Sun");
        go.transform.SetParent(space, false);
        var s = go.AddComponent<Sun>();
        s.lamp = lamp;
        s.lampWas = lamp.color;
        s.brightWas = lamp.intensity;
        s.star = new GameObject("Star").transform;
        s.star.SetParent(go.transform, false);
        s.face = NightSky.Lit("Sun", 2000);
        s.glow = NightSky.Lit("SunGlow", 3000);
        s.glow.SetFloat("_Reach", 6f);
        s.Part("Face", MeshFactory.FineSphere(), s.face, 1f, 0);
        s.Part("Glow", MeshFactory.CreateSphereMesh(), s.glow, 6f * 1.02f, -18); // the round shell is flat-sided: a little over
        s.Part("Prominences", LoopMesh(), NightSky.Lit("SunLoop", 3000), 1f, -17);
        s.star.position = Centre;
        s.star.localScale = Vector3.one * Radius;
        Parasol.Create(go.transform);
        return s;
    }

    MeshRenderer Part(string called, Mesh mesh, Material mat, float size, int order)
    {
        var g = new GameObject(called);
        g.transform.SetParent(star, false);
        g.transform.localScale = Vector3.one * size;
        g.AddComponent<MeshFilter>().sharedMesh = mesh;
        var r = g.AddComponent<MeshRenderer>();
        r.sharedMaterial = mat;
        r.sortingOrder = order;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
        return r;
    }

    // Seven arches of threads, most of them round the limb as the carrier sees it.
    static Mesh LoopMesh()
    {
        const int threads = 12, steps = 34, sides = 5;
        var rng = new System.Random(5778);
        System.Func<float, float, float> R = (a, b) => a + (b - a) * (float)rng.NextDouble();
        Vector3 e1 = Vector3.Cross(Light, Vector3.up).normalized, e2 = Vector3.Cross(e1, Light);
        // Where on the limb (degrees), how far toward the carrier, half the span, how high.
        float[,] arch =
        {
            { 24f, 0.10f, 0.16f, 0.30f }, { 71f, 0.25f, 0.07f, 0.11f }, { 128f, -0.05f, 0.22f, 0.20f }, { 171f, 0.18f, 0.10f, 0.26f },
            { 215f, 0.32f, 0.08f, 0.12f }, { 262f, 0.05f, 0.13f, 0.17f }, { 318f, 0.22f, 0.19f, 0.40f },
        };
        var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var uv2 = new List<Vector2>(); var t = new List<int>();
        for (int g = 0; g < arch.GetLength(0); g++)
        {
            float a = arch[g, 0] * Mathf.Deg2Rad;
            Vector3 up = (e1 * Mathf.Cos(a) + e2 * Mathf.Sin(a) + Light * arch[g, 1]).normalized;
            Vector3 along = (Quaternion.AngleAxis(R(25f, 75f), up) * Vector3.ProjectOnPlane(Light, up)).normalized, across = Vector3.Cross(up, along);
            for (int k = 0; k < threads; k++)
            {
                float span = arch[g, 2] * R(0.72f, 1.15f), high = arch[g, 3] * R(0.55f, 1.05f), thick = R(0.0012f, 0.0042f);
                float side = R(-0.05f, 0.05f) * (1f + arch[g, 3] * 3f), twist = R(-0.05f, 0.05f), lean = R(-0.12f, 0.12f) * high, id = (g * threads + k) / 84f;
                System.Func<float, Vector3> At = s =>
                {
                    float w = Mathf.PI * s, rise = Mathf.Sin(w);
                    return up * (Mathf.Sqrt(1f - span * span) - 0.008f + high * rise) - along * (span * Mathf.Cos(w) * (1f - 0.12f * rise))
                         + across * (side * (1f - 0.55f * rise) + twist * Mathf.Cos(w) + lean * rise);
                };
                for (int i = 0; i <= steps; i++)
                {
                    float s = i / (float)steps;
                    Vector3 p = At(s), way = (At(s + 0.01f) - At(s - 0.01f)).normalized, x = Vector3.Cross(way, across).normalized, y = Vector3.Cross(way, x);
                    for (int j = 0; j < sides; j++)
                    {
                        float b = j * Mathf.PI * 2f / sides;
                        v.Add(p); n.Add(x * Mathf.Cos(b) + y * Mathf.Sin(b)); uv.Add(new Vector2(s, id)); uv2.Add(new Vector2(thick, 0f));
                        if (i == steps) continue;
                        int o = v.Count - 1, next = j == sides - 1 ? o - j : o + 1;
                        t.Add(o); t.Add(next); t.Add(o + sides);
                        t.Add(next); t.Add(next + sides); t.Add(o + sides);
                    }
                }
            }
        }
        var m = new Mesh { name = "Prominences" };
        m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.SetUVs(1, uv2); m.SetTriangles(t, 0);
        m.bounds = new Bounds(Vector3.zero, Vector3.one * 3.2f);
        return m;
    }

    // Beyond the far plane from the far worlds, so it is drawn nearer and smaller:
    // the same picture. And the light everything is lit by follows the pilot round it.
    void LateUpdate()
    {
        var cam = Camera.main;
        if (cam == null) return;
        Vector3 eye = cam.transform.position, to = Centre - eye;
        float far = to.magnitude, k = Mathf.Min(1f, 38000f / far);
        star.position = eye + to * k;
        star.localScale = Vector3.one * (Radius * k);
        float near = 1f - Mathf.SmoothStep(0f, 1f, (far - Radius - 4500f) / 14000f);
        face.SetFloat("_Near", near);
        glow.SetFloat("_Near", near);

        var gm = GameManager.Instance;
        Vector3 at = gm != null && gm.Focus != null ? gm.Focus.position : Vector3.zero;
        lamp.transform.rotation = Quaternion.LookRotation(at - Centre);
        float warm = Mathf.Clamp01(1f - Height(at) / 9000f);
        lamp.color = Color.Lerp(lampWas, new Color(1f, 0.83f, 0.6f), warm);
        lamp.intensity = Mathf.Lerp(brightWas, 1.45f, warm);
    }

    // Under another sky the light goes back to how that sky was drawn for it.
    void OnDisable()
    {
        if (lamp == null) return;
        lamp.transform.rotation = Quaternion.LookRotation(Light);
        lamp.color = lampWas;
        lamp.intensity = brightWas;
        inside = false;
        Heat01 = 0f;
    }

    // ── What it does to ships ────────────────────────────────────────────────

    static bool inside;               // the player is within Reach
    public static float Heat01 { get; private set; }  // the player's hull
    static bool shaded, burning;
    float slip;

    void Update()
    {
        var gm = GameManager.Instance;
        var me = gm != null && gm.Flying ? gm.PlayerShip : null;
        bool was = inside;
        inside = me != null && Near(me.transform.position);
        if (!inside) { Heat01 = 0f; burning = false; return; } // everything that could burn stays round the player
        if (!was) gm.AnnounceMsg("THE SUN'S PULL HAS YOU");

        for (int i = gm.Ships.Count - 1; i >= 0; i--)
        {
            var s = i < gm.Ships.Count ? gm.Ships[i] : null;
            if (s == null || s.Remote || s.Body == null) continue;
            float h = Height(s.transform.position);
            if (h < 5f) Touch(gm, s);
            else if (h < Hot && s.faction != Faction.Ally && s.GetComponent<SunHeat>() == null) s.gameObject.AddComponent<SunHeat>();
        }
        if (me == null) return;
        // Kinematic, she would hang here for ever.
        slip -= Time.deltaTime;
        if (me.Anchored && Pull(me.transform.position).magnitude > 3f)
        {
            me.SetAnchored(false);
            if (slip <= 0f) { slip = 3f; gm.AnnounceMsg("THE ANCHOR WON'T HOLD AGAINST THE SUN"); }
        }
        var hot = me.GetComponent<SunHeat>();
        Heat01 = hot != null ? hot.Heat : 0f;
        burning = Heat01 >= 1f && me.BlockCount > 1;
        shaded = Parasol.Shade(me.transform.position);
    }

    static void Touch(GameManager gm, Ship s)
    {
        if (gm.Lost && s == gm.PlayerShip) return;
        Vector3 up = (s.transform.position - Centre).normalized;
        if (s.Invulnerable) // the story's people, and a pilot reading a menu, are only thrown back
        {
            s.transform.position = Centre + up * (Radius + 8f);
            if (!s.Body.isKinematic) s.Body.velocity = up * 70f;
            return;
        }
        if (s == gm.PlayerShip) { gm.LostToSun(); return; }
        FX.Explosion(s.transform.position, new Color(1f, 0.6f, 0.2f), 2.4f);
        s.Die();
    }

    // ── What the pilot is told ───────────────────────────────────────────────

    static string surface = "", pull = "", back = "", state = "";
    static Color stateCol = Color.white;
    static bool tooLow;

    // Ten times a second (GameManager.RefreshHudText).
    public static void Words(Ship me)
    {
        if (!inside || me == null) return;
        Vector3 at = me.transform.position;
        float h = Mathf.Max(0f, Height(at)), edge = NoReturn(me.BoostAccel);
        surface = Units.Distance(h, false);
        pull = Units.Thrust(Pull(at).magnitude);
        tooLow = h < edge && !shaded;
        back = edge <= 0f ? "NONE" : Units.Distance(edge, false);
        int mark = me.SunMark;
        if (shaded) { state = "IN THE MIRROR'S SHADE — COOL"; stateCol = HudSkin.Good; }
        else if (h >= Hot) { state = mark > 0 ? Shield[mark] + " READY" : "NO SUN SHIELD — BURNS BELOW " + Units.Distance(Hot, false); stateCol = mark > 0 ? HudSkin.Good : HudSkin.Amber; }
        else if (mark == 0) { state = burning ? "BURNING UP — NO SUN SHIELD" : "NO SUN SHIELD — TURN BACK"; stateCol = HudSkin.Warn; }
        else if (h < HoldsTo(mark)) { state = burning ? "BURNING UP — TOO LOW FOR THIS SHIELD" : Shield[mark] + " IS FAILING — CLIMB"; stateCol = HudSkin.Warn; }
        else { state = Shield[mark] + " HOLDS TO " + Units.Distance(HoldsTo(mark), false); stateCol = HudSkin.Good; }
    }
    static readonly string[] Shield = { "", "SUN SHIELD Mk I", "SUN SHIELD Mk II", "SUN SHIELD Mk III" };

    public static void Draw(float sw, System.Action<Rect> panel, System.Action<float, float, float, string, string> row)
    {
        if (!inside) return;
        if (Heat01 > 0.02f)
        {
            float beat = burning ? 0.85f + 0.15f * Mathf.Sin(Time.unscaledTime * 9f) : 1f;
            GUI.color = new Color(1f, 0.36f, 0.06f, Heat01 * 0.62f * beat);
            GUI.DrawTexture(new Rect(0f, 0f, sw, sw * Screen.height / Screen.width), HudSkin.Vignette);
            GUI.color = Color.white;
        }
        float x = sw / 2f - 190f;
        panel(new Rect(x, 10f, 380f, 134f));
        GUI.Label(new Rect(x + 12f, 14f, 200f, 22f), "THE SUN", HudSkin.Heading);
        row(x + 12f, 36f, 356f, "SURFACE", surface);
        row(x + 12f, 58f, 356f, "PULL", pull);
        bool blink = tooLow && Time.unscaledTime % 0.5f < 0.25f;
        HudSkin.Value.normal.textColor = tooLow ? blink ? Color.white : HudSkin.Warn : Color.white;
        row(x + 12f, 80f, 356f, tooLow ? "TOO LOW: TURBO" : "NO RETURN BELOW", back);
        HudSkin.Value.normal.textColor = Color.white;
        HudSkin.DrawBar(new Rect(x + 12f, 108f, 356f, 7f), Heat01, Color.Lerp(HudSkin.Amber, HudSkin.Warn, Heat01));
        var st = HudSkin.Label;
        var was = st.normal.textColor;
        st.alignment = TextAnchor.UpperCenter;
        st.normal.textColor = stateCol;
        GUI.Label(new Rect(x, 118f, 380f, 22f), state, st);
        st.normal.textColor = was;
        st.alignment = TextAnchor.UpperLeft;
    }
}

// On a ship while it is in the heat: its temperature, the film or the fire round
// it, and the burning. Takes itself off again once the hull is cool.
public class SunHeat : MonoBehaviour
{
    public float Heat { get; private set; }

    Ship ship;
    Transform film;
    Material mat;
    ParticleSystem streams;
    Light shine;
    float owed, whole, hold, alarm, ending = -1f;
    int last;

    void Awake()
    {
        ship = GetComponent<Ship>();
        whole = ship.HitsLeft;
        Vector3 size = ship.HullSize;
        var g = new GameObject("Sun film");
        film = g.transform;
        film.SetParent(transform, false);
        film.localScale = new Vector3(size.x * 0.66f + 1.1f, size.y * 0.66f + 1.1f, size.z * 0.66f + 1.3f);
        g.AddComponent<MeshFilter>().sharedMesh = MeshFactory.CreateSphereMesh();
        var r = g.AddComponent<MeshRenderer>();
        r.sharedMaterial = mat = NightSky.Lit("SunFilm", 3005);
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        streams = FX.EntryPlasma(transform, size);
        shine = new GameObject("Sun shine").AddComponent<Light>();
        shine.transform.SetParent(transform, false);
        shine.color = new Color(1f, 0.45f, 0.14f);
        shine.range = 10f + size.magnitude;
        shine.intensity = 0f;
    }

    void Update()
    {
        if (ship == null || ship.Body == null) return;
        float dt = Time.deltaTime, h = Sun.Height(transform.position);
        int mark = ship.SunMark;
        bool shade = Parasol.Shade(transform.position);
        bool mine = GameManager.Instance != null && ship == GameManager.Instance.PlayerShip;
        Vector3 toSun = (Sun.Centre - transform.position).normalized;

        if (ending >= 0f) { End(dt); return; }
        Heat = Sun.Warm(Heat, h, mark, shade, dt);
        if (Heat >= 1f && !ship.Invulnerable)
        {
            owed += dt * whole / Sun.Lasts(h, mark);
            for (; owed >= 1f; owed -= 1f) if (!ship.Scorch()) { owed = 0f; break; }
            if (ship == null) return;
        }
        if (mine && Heat > 0.7f && h < Sun.HoldsTo(mark) && !shade)
        {
            alarm -= dt;
            if (alarm <= 0f) { alarm = Heat >= 1f ? 0.45f : 0.9f; SFX.Ui(SFX.Id.Alert, 0.6f, 0.8f); }
        }

        float want = mark == 0 || shade ? 0f : Mathf.Clamp01((Sun.Hot + 150f - h) / 700f) * (Heat >= 1f ? 0.35f : 1f);
        hold = Mathf.MoveTowards(hold, want, dt * 1.5f);
        float burn = mark == 0 ? Heat : Mathf.Clamp01((Heat - 0.66f) / 0.34f);
        Dress(toSun, burn);
        if (h > Sun.Hot + 200f && Heat <= 0f && hold <= 0f) Destroy(this);
    }

    void Dress(Vector3 toSun, float burn)
    {
        mat.SetFloat("_Hold", hold);
        mat.SetFloat("_Burn", burn);
        mat.SetVector("_Sun", toSun);
        float reach = ship.HullSize.magnitude * 0.4f + 1.5f;
        streams.transform.position = transform.position + toSun * reach;
        streams.transform.rotation = Quaternion.LookRotation(-toSun);
        int rate = Mathf.RoundToInt(Mathf.Max(burn * 230f, hold * 26f));
        if (Mathf.Abs(rate - last) > 5 || rate == 0 && last != 0) { last = rate; var em = streams.emission; em.rateOverTime = rate; }
        shine.transform.position = transform.position + toSun * (reach + 2f);
        shine.intensity = burn * 3.4f * (0.85f + 0.15f * Mathf.Sin(Time.time * 37f)) + hold * 0.7f;
    }

    // The last of her: every block that is left, outside in, in a second and a half.
    public void Consume() { if (ending < 0f) { ending = 0f; owed = 0f; Heat = 1f; whole = Mathf.Max(1, ship.BlockCount - 1); } }

    void End(float dt)
    {
        ending += dt;
        Vector3 up = (transform.position - Sun.Centre).normalized;
        if (!ship.Body.isKinematic) ship.Body.velocity = up * 5f; // held on the skin of it for the camera
        hold = 0f;
        Dress(-up, 1f);
        shine.intensity = 5f + ending * 4f;
        owed += dt * whole / 1.3f;
        for (; owed >= 1f; owed -= 1f)
        {
            Vector3 at = transform.position + Random.insideUnitSphere * ship.HullSize.magnitude * 0.4f;
            if (!ship.Unmake()) break;
            if (Random.value < 0.35f) { FX.Explosion(at, new Color(1f, 0.62f, 0.2f), 0.7f); SFX.Play(SFX.Id.Boom, at, 0.6f, 1.2f); }
        }
        if (ending < 1.45f || ending - dt >= 1.45f) return;
        FX.Explosion(transform.position, new Color(1f, 0.85f, 0.55f), 3.2f);
        FX.Explosion(transform.position + up * 3f, new Color(1f, 0.45f, 0.12f), 2.2f);
        SFX.Ui(SFX.Id.BigBoom, 1f, 0.7f);
        if (GameManager.Instance != null) GameManager.Instance.CameraShake(1.6f);
        foreach (var r in GetComponentsInChildren<MeshRenderer>()) r.enabled = false;
        var em = streams.emission;
        em.rateOverTime = 0f;
        last = 0;
    }

    void OnDestroy()
    {
        if (film != null) Destroy(film.gameObject);
        if (mat != null) Destroy(mat);
        if (streams != null) Destroy(streams.gameObject);
        if (shine != null) Destroy(shine.gameObject);
    }
}
