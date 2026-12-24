using UnityEngine;

// No Man's Sky-style atmosphere transitions: cross a world's cloud top and
// you enter a different scene — its weather, thickening all the way down.
//   Titanhold : a giant sand-gold dust storm
//   Korrath   : drifting white cloud banks (with lightning down deep)
//   Vessa     : a blue-white snow storm
//   Emberfall : ash murk full of rising embers
//   Lumen Vash: slow aurora curtains rising off a singing floor
//   Umbra Vash: THE QUIET — no fog, no particles, a black sky at noon. The
//               absence is the set piece; do not "improve" it with weather.
// Driven entirely by GravityField sources; one instance lives in the scene.
public class Weather : MonoBehaviour
{
    static readonly Color SpaceBg = new Color(0.01f, 0.015f, 0.045f);

    ParticleSystem dust, clouds, snow, embers, aurora;
    float lightningT = 6f;

    // The colour of the inside of a world's clouds: the entry whiteout.
    public static Color CloudColor(WeatherKind k)
    {
        switch (k)
        {
            case WeatherKind.Dust:   return new Color(0.72f, 0.56f, 0.35f);
            case WeatherKind.Snow:   return new Color(0.85f, 0.9f, 0.96f);
            case WeatherKind.Ember:  return new Color(0.26f, 0.13f, 0.09f);
            case WeatherKind.Aurora: return new Color(0.5f, 0.84f, 0.77f);
            case WeatherKind.Quiet:  return new Color(0.02f, 0.02f, 0.025f);
            default:                 return new Color(0.86f, 0.89f, 0.93f);
        }
    }

    void Update()
    {
        var gm = GameManager.Instance;
        var ship = gm != null ? gm.PlayerShip : null;
        if (ship == null) { Apply(WeatherKind.None, 0f, Vector3.down, Vector3.zero); return; }

        Vector3 pos = ship.transform.position;
        WeatherKind kind = WeatherKind.None;
        float k = 0f;
        Vector3 down = Vector3.down;

        foreach (var s in GravityField.Sources)
        {
            if (s.weather == WeatherKind.None) continue;
            float alt;
            Vector3 d;
            if (s.flat)
            {
                Vector3 f = pos - s.center; f.y = 0f;
                if (f.magnitude > s.regionRadius) continue;
                alt = pos.y - s.groundY;
                d = Vector3.down;
            }
            else
            {
                Vector3 f = pos - s.center;
                alt = f.magnitude - s.surfaceRadius;
                d = f.sqrMagnitude > 0.001f ? -f.normalized : Vector3.down;
            }
            if (alt > s.cloudTop || alt < -100f) continue;
            kind = s.weather;
            k = Mathf.Clamp01(1f - alt / s.cloudTop); // 0 at cloud top → 1 at the ground
            down = d;
            break;
        }
        Apply(kind, k, down, pos);
    }

    void Apply(WeatherKind kind, float k, Vector3 down, Vector3 pos)
    {
        Color skyTarget = SpaceBg;
        // From the map's altitude fog would just paint over the world.
        bool map = GameManager.Instance != null && GameManager.Instance.MapOpen;
        RenderSettings.fog = kind != WeatherKind.None && k > 0.01f && !map;
        if (RenderSettings.fog)
        {
            RenderSettings.fogMode = FogMode.Exponential;
            switch (kind)
            {
                case WeatherKind.Dust:
                    RenderSettings.fogColor = new Color(0.6f, 0.46f, 0.28f);
                    RenderSettings.fogDensity = 0.0006f + k * 0.0016f;
                    skyTarget = Color.Lerp(SpaceBg, new Color(0.42f, 0.3f, 0.15f), k);
                    break;
                case WeatherKind.Cloud:
                    RenderSettings.fogColor = new Color(0.75f, 0.78f, 0.82f);
                    RenderSettings.fogDensity = 0.0005f + k * 0.0011f;
                    skyTarget = Color.Lerp(SpaceBg, new Color(0.45f, 0.5f, 0.58f), k);
                    break;
                case WeatherKind.Snow:
                    RenderSettings.fogColor = new Color(0.7f, 0.78f, 0.88f);
                    RenderSettings.fogDensity = 0.0005f + k * 0.0014f;
                    skyTarget = Color.Lerp(SpaceBg, new Color(0.52f, 0.62f, 0.74f), k);
                    break;
                case WeatherKind.Ember:
                    RenderSettings.fogColor = new Color(0.3f, 0.13f, 0.07f);
                    RenderSettings.fogDensity = 0.0006f + k * 0.0017f;
                    skyTarget = Color.Lerp(SpaceBg, new Color(0.24f, 0.08f, 0.04f), k);
                    break;
                case WeatherKind.Aurora:
                    RenderSettings.fogColor = new Color(0.25f, 0.6f, 0.55f);
                    RenderSettings.fogDensity = 0.0004f + k * 0.0007f; // clear-ish: you can see it sing
                    skyTarget = Color.Lerp(SpaceBg, new Color(0.08f, 0.3f, 0.3f), k);
                    break;
                case WeatherKind.Quiet:
                    // No fog. Nothing in the air. Just a sky that stays black
                    // all the way to the ground.
                    RenderSettings.fog = false;
                    skyTarget = Color.Lerp(SpaceBg, new Color(0.012f, 0.012f, 0.016f), k);
                    break;
            }
        }

        // The sky itself changes world: brown murk, gray overcast, pale ice.
        var cam = Camera.main;
        if (cam != null)
            cam.backgroundColor = Color.Lerp(cam.backgroundColor, skyTarget, Time.deltaTime * 1.5f);

        DrawSky(RenderSettings.fog, k, skyTarget);

        // Lightning deep inside Korrath's cloud banks.
        if (kind == WeatherKind.Cloud && k > 0.3f)
        {
            lightningT -= Time.deltaTime;
            if (lightningT <= 0f)
            {
                lightningT = Random.Range(4f, 11f);
                Vector3 strike = pos + new Vector3(
                    Random.Range(-300f, 300f), Random.Range(80f, 250f), Random.Range(-300f, 300f));
                FX.Flash(strike, new Color(0.85f, 0.9f, 1f), 12f, 0.4f);
                if (GameManager.Instance != null) GameManager.Instance.CameraShake(0.2f);
            }
        }

        // Dust: wind-blown grit racing sideways past the ship.
        if (kind == WeatherKind.Dust && dust == null) dust = FX.DustStorm();
        Drive(dust, kind == WeatherKind.Dust ? k * 160f : 0f, pos + new Vector3(20f, 5f, 0f));

        // Clouds: huge soft banks drifting around you.
        if (kind == WeatherKind.Cloud && clouds == null) clouds = FX.CloudPuffs();
        Drive(clouds, kind == WeatherKind.Cloud ? k * 40f : 0f, pos);

        // Snow: flakes streaming down toward the planet.
        if (kind == WeatherKind.Snow && snow == null) snow = FX.SnowStorm();
        if (snow != null)
        {
            snow.transform.rotation = Quaternion.LookRotation(down);
            Drive(snow, kind == WeatherKind.Snow ? k * 320f : 0f, pos - down * 60f);
        }

        // Aurora: curtains climbing past the ship, away from the ground.
        if (kind == WeatherKind.Aurora && aurora == null) aurora = FX.AuroraStorm();
        if (aurora != null)
        {
            aurora.transform.rotation = Quaternion.LookRotation(-down);
            Drive(aurora, kind == WeatherKind.Aurora ? k * 90f : 0f, pos + down * 120f);
        }

        // Embers: sparks boiling up from below, ash murk all around.
        if (kind == WeatherKind.Ember && embers == null) embers = FX.EmberStorm();
        if (embers != null)
        {
            embers.transform.rotation = Quaternion.LookRotation(-down);
            Drive(embers, kind == WeatherKind.Ember ? k * 260f : 0f, pos + down * 50f);
        }
    }

    // ── Sky dome ─────────────────────────────────────────────────────────────
    // Fog fades the ground to one colour; the sky has to BE that colour at the
    // horizon or the world ends in a hard line. Haze at the bottom, open sky
    // overhead, stars showing through until you're well down.

    const int SkySegs = 24;
    static readonly float[] SkyRows = { -90f, -12f, 0f, 4f, 9f, 17f, 30f, 50f, 90f };
    Transform dome;
    Mesh domeMesh;
    Color[] domeCols;
    Color lastHaze, lastSky;

    void DrawSky(bool on, float k, Color sky)
    {
        if (dome == null)
        {
            if (!on) return;
            BuildDome();
        }
        if (dome.gameObject.activeSelf != on) dome.gameObject.SetActive(on);
        if (!on) return;

        Color haze = RenderSettings.fogColor;
        haze.a = Mathf.Clamp01(k * 6f);
        sky.a = Mathf.Clamp01(k * 1.3f);
        if (Near(haze, lastHaze) && Near(sky, lastSky)) return;
        lastHaze = haze; lastSky = sky;
        for (int j = 0; j < SkyRows.Length; j++)
        {
            Color c = Color.Lerp(haze, sky, Mathf.Pow(Mathf.Clamp01(SkyRows[j] / 50f), 0.6f));
            for (int i = 0; i <= SkySegs; i++) domeCols[j * (SkySegs + 1) + i] = c;
        }
        domeMesh.colors = domeCols;
    }

    static bool Near(Color a, Color b)
        => Mathf.Abs(a.r - b.r) + Mathf.Abs(a.g - b.g) + Mathf.Abs(a.b - b.b) + Mathf.Abs(a.a - b.a) < 0.01f;

    void BuildDome()
    {
        int w = SkySegs + 1;
        var v = new Vector3[w * SkyRows.Length];
        domeCols = new Color[v.Length];
        for (int j = 0; j < SkyRows.Length; j++)
            for (int i = 0; i < w; i++)
                v[j * w + i] = Quaternion.Euler(-SkyRows[j], i * 360f / SkySegs, 0f) * Vector3.forward * 30000f;
        var t = new int[SkySegs * (SkyRows.Length - 1) * 6];
        int n = 0;
        for (int j = 0; j < SkyRows.Length - 1; j++)
            for (int i = 0; i < SkySegs; i++)
            {
                int a = j * w + i;
                t[n++] = a; t[n++] = a + w; t[n++] = a + 1;
                t[n++] = a + 1; t[n++] = a + w; t[n++] = a + w + 1;
            }
        domeMesh = new Mesh { name = "Sky", vertices = v, triangles = t };
        domeMesh.RecalculateBounds();
        var go = new GameObject("Sky");
        go.AddComponent<MeshFilter>().sharedMesh = domeMesh;
        var r = go.AddComponent<MeshRenderer>();
        // Unlit, vertex-coloured, two-sided, no fog, no depth write.
        r.sharedMaterial = new Material(Shader.Find("Sprites/Default"));
        r.sortingOrder = -10; // over the stars, under every other particle
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
        dome = go.transform;
    }

    void LateUpdate()
    {
        var cam = Camera.main;
        if (dome != null && cam != null) dome.position = cam.transform.position;
    }

    static void Drive(ParticleSystem ps, float rate, Vector3 pos)
    {
        if (ps == null) return;
        ps.transform.position = pos;
        var em = ps.emission;
        em.rateOverTime = rate;
    }
}
