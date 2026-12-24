using System.Collections.Generic;
using UnityEngine;

// Single entry point. Drop this on one empty GameObject in an empty scene.
// Flow: Menu → (Settings / Story) → Build → Playing → Build again. Esc (or the
// MENU button) opens the pause menu in Build and Playing, which leads anywhere.
public class GameManager : MonoBehaviour
{
    public static GameManager Instance { get; private set; }

    enum State { Menu, Settings, Story, Build, Playing }
    State state = State.Menu;

    // Hard rule: the player never dies. With every engine gone the ship is
    // stranded — respawn on offer (score carries), but guns/RCS still work.
    bool PlayerStranded => PlayerShip != null && PlayerShip.ThrusterCount == 0;

    // World population, driven by GameSettings.
    const float AsteroidSpawnRadius = 120f;
    const float NPCSpawnRadius      = 160f;
    const float DespawnRadius       = 400f;

    public Ship PlayerShip { get; private set; }
    public readonly List<Ship> Ships = new List<Ship>();
    readonly List<Asteroid> asteroids = new List<Asteroid>();

    ShipBlueprint blueprint;
    ShipBuilder builder;
    Camera cam;
    Transform starfieldRoot;

    // Scene swapping: null currentPlanet = space; otherwise we're inside that
    // planet's looping SurfaceWorld and the space content sleeps.
    PlanetDef[] planetDefs;
    Transform spaceRoot;
    SurfaceWorld surface;
    PlanetDef currentPlanet;
    Vector3 entryDir = Vector3.forward;
    Vector3 sunDir = Vector3.down;
    Transform star;
    const float StarDistance = 40000f;

    // Deep-space landmarks (asteroid fields, the wreck) for radar and map.
    struct Poi { public string name; public Vector3 pos; }
    readonly List<Poi> pois = new List<Poi>();

    // A drifting cluster of destructible rocks. wreck=true also scatters the
    // hull of a broken capital ship through the middle, beacon still blinking.
    void CreateAsteroidField(string fieldName, Vector3 center, float radius, int count, bool wreck)
    {
        var root = new GameObject(fieldName);
        root.transform.SetParent(spaceRoot, false);
        root.transform.position = center;

        for (int i = 0; i < count; i++)
        {
            float size = Random.Range(3f, 14f);
            float kind = Random.value;
            var rock = new GameObject("FieldRock");
            rock.transform.SetParent(root.transform, false);
            rock.transform.localPosition = Random.insideUnitSphere * radius;
            rock.transform.localRotation = Random.rotation;
            rock.AddComponent<MeshFilter>().mesh =
                MeshFactory.CreateAsteroidMesh(Random.Range(0, 9999), size);
            rock.AddComponent<MeshRenderer>().material =
                kind < 0.6f  ? FX.Standard(new Color(0.45f, 0.4f, 0.38f), Color.black, 0.1f, 0.35f)
              : kind < 0.85f ? FX.Standard(new Color(0.68f, 0.76f, 0.84f), Color.black, 0.15f, 0.8f)
                             : FX.Standard(new Color(0.35f, 0.32f, 0.3f), Color.black, 0.95f, 0.75f);
            rock.AddComponent<SphereCollider>().radius = size * 0.85f;
            rock.AddComponent<Asteroid>().Size = Asteroid.AsteroidSize.Large;
        }

        if (wreck)
        {
            Material scrap = FX.Standard(new Color(0.2f, 0.21f, 0.24f), Color.black, 0.8f, 0.4f);
            for (int i = 0; i < 9; i++)
            {
                var piece = new GameObject("WreckPiece");
                piece.transform.SetParent(root.transform, false);
                piece.transform.localPosition = Random.insideUnitSphere * 90f;
                piece.transform.localRotation = Random.rotation;
                piece.transform.localScale = new Vector3(
                    Random.Range(3f, 9f), Random.Range(1.5f, 4f), Random.Range(6f, 26f));
                piece.AddComponent<MeshFilter>().mesh = MeshFactory.CubeMesh();
                piece.AddComponent<MeshRenderer>().material = scrap;
                piece.AddComponent<BoxCollider>();
            }
            var beacon = new GameObject("DistressBeacon");
            beacon.transform.SetParent(root.transform, false);
            var l = beacon.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = new Color(1f, 0.3f, 0.25f);
            l.range = 120f;
            beacon.AddComponent<Carrier.BlinkLight>().phase = 0.3f;
        }

        pois.Add(new Poi { name = fieldName.ToUpper(), pos = center });
    }

    // Big fading title cards ("ENTERING KORRATH — CLOUD BANKS").
    string announceText = "";
    float announceT;
    float menuAngle;

    void Announce(string msg) { announceText = msg; announceT = 4f; }

    // Kill streak: kills you had a hand in, chained inside StreakWindow,
    // multiply the SCORE (x2 … x5) and tip a few credits. XP is never
    // multiplied — the progression curve is validated against mission pay.
    const float StreakWindow = 10f, StreakAssist = 6f;
    const int StreakMax = 5, SalvageCredits = 15;
    int streak;
    float streakT;
    string hudStreak = "";
    public int StreakMult => streakT > 0f ? Mathf.Clamp(streak, 1, StreakMax) : 1;

    // Returns the points to award for a kill worth baseValue, advancing the
    // streak when the local player earned it.
    int ScoreKill(int baseValue, bool mine)
    {
        if (!mine) return baseValue * StreakMult;       // an ally's kill rides your multiplier, doesn't build it
        int before = StreakMult;
        streak = streakT > 0f ? streak + 1 : 1;
        streakT = StreakWindow;
        int mult = StreakMult;
        if (mult > before)
        {
            hudStreak = "STREAK  x" + mult;
            Announce("STREAK x" + mult);
            SFX.Ui(SFX.Id.Confirm, 0.7f, 1f + 0.12f * mult);
        }
        if (mult > 1) Progression.Refund((mult - 1) * 5);
        return baseValue * mult;
    }

    // Salvage pickup feedback: a short line under the crosshair.
    string pickupText = "";
    float pickupT;

    // A destroyed hostile leaves pods behind: fighters usually one, gunships
    // one or two, a capital hull five.
    public void DropSalvage(Vector3 pos, Vector3 vel, int scoreValue)
    {
        int n = scoreValue >= 3000 ? 5 : scoreValue >= 900 ? (Random.value < 0.5f ? 2 : 1)
              : Random.value < 0.6f ? 1 : 0;
        if (n > 0) Salvage.Drop(pos, vel, n);
    }

    // Salvage.Update: the player flew through a pod.
    public void OnSalvageCollected(Vector3 at)
    {
        if (PlayerShip == null) return;
        bool wasStranded = PlayerStranded;
        if (PlayerShip.TryRepair(blueprint))
        {
            pickupText = "HULL REPAIRED  +1 BLOCK";
            SFX.Ui(SFX.Id.Place, 0.8f, 1.1f);
            if (wasStranded && !PlayerStranded)
            {
                Announce("ENGINE RESTORED — BACK IN THE FIGHT");
                SFX.Ui(SFX.Id.Warp, 0.7f, 1.3f);
            }
        }
        else
        {
            Progression.Refund(SalvageCredits);
            pickupText = "SALVAGE  +" + SalvageCredits + " CR";
            SFX.Ui(SFX.Id.Confirm, 0.5f, 1.4f);
        }
        pickupT = 1.6f;
    }

    // Combat-feel feedback + shipyard toast.
    const float HitMark = 0.22f, HitMarkBig = 0.45f; // a hit, and a hit that broke something
    float hitMarkT, dmgT;
    Vector3 dmgDir = Vector3.forward;
    string builderToast = "";
    float toastT;

    // Which slice of the universe the player occupies (for crew zone-matching).
    public string ZoneName => currentPlanet == null ? "SPACE" : currentPlanet.name;

    // ── Campaign surface ─────────────────────────────────────────────────────
    // Story mode lives in Campaign.cs / StoryData.cs; these are the only holes
    // it reaches through, so the sandbox game keeps working untouched.

    public PlanetDef[] PlanetDefs => planetDefs;
    public SurfaceWorld Surface => surface;
    public ShipBlueprint PlayerBlueprint => blueprint;

    public void AnnounceMsg(string msg) => Announce(msg);
    public void SnapCameraToShip() { if (PlayerShip != null) SnapCamera(); }

    public bool TryGetPoi(string poiName, out Vector3 pos)
    {
        foreach (var poi in pois)
            if (poi.name == poiName.ToUpper()) { pos = poi.pos; return true; }
        pos = Vector3.zero;
        return false;
    }

    // Scripted missions own their sky: while an override is set, population
    // control keeps exactly these counts instead of the difficulty sliders.
    int ovrEnemies = -1, ovrAllies = -1, ovrAsteroids = -1;
    bool ovrHeavy;

    public void SetPopulationOverride(int enemies, int allies, int rocks, bool heavy)
    {
        ovrEnemies = enemies; ovrAllies = allies; ovrAsteroids = rocks; ovrHeavy = heavy;
    }

    public void ClearPopulationOverride()
    {
        ovrEnemies = ovrAllies = ovrAsteroids = -1;
        ovrHeavy = false;
    }

    int WantEnemies => ovrEnemies >= 0 ? ovrEnemies : GameSettings.enemyCount;
    int WantAllies => ovrAllies >= 0 ? ovrAllies : GameSettings.allyCount;
    int WantAsteroids => ovrAsteroids >= 0 ? ovrAsteroids : GameSettings.asteroidCount;

    // A named, tagged ship the campaign owns — exempt from the scene-swap
    // cull so an escort survives a trip through a cloud shell.
    public Ship SpawnMissionShip(ShipBlueprint bp, Faction f, Vector3 pos,
                                 Quaternion rot, string tag)
    {
        var ship = SpawnShip(bp, f, ClampToScene(pos), rot);
        ship.missionTag = tag;
        return ship;
    }

    // The campaign finished a mission and wants the player back at the menu.
    public void OnMissionFinished(bool contract = false)
    {
        if (contract) { EnterBuild(false); return; } // back to the yard, score kept
        ClearWorld();
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        state = State.Story;
    }

    public void OnPlayerHitConfirm()
    {
        hitMarkT = Mathf.Max(hitMarkT, HitMark);
        SFX.Ui(SFX.Id.Confirm, 0.45f);
    }

    public void OnPlayerDamaged(Vector3 towardAttacker)
    {
        if (towardAttacker.sqrMagnitude < 0.01f) return;
        dmgDir = towardAttacker.normalized;
        dmgT = 1.2f;
    }

    public void BuilderToast(string msg) { builderToast = msg; toastT = 2.5f; }

    static string WeatherLabel(WeatherKind k) =>
        k == WeatherKind.Dust ? "GIANT DUST STORM"
        : k == WeatherKind.Snow ? "SNOW STORM"
        : k == WeatherKind.Cloud ? "CLOUD BANKS"
        : k == WeatherKind.Ember ? "ASH & EMBER STORM"
        : k == WeatherKind.Aurora ? "THE AURORA SINGS"
        : k == WeatherKind.Quiet ? "THE QUIET — NO WEATHER AT ALL" : "";
    int score;
    float playTime;
    float asteroidTimer, enemyTimer, allyTimer;
    float shake;
    float fov = 60f;

    // ── Lifecycle ────────────────────────────────────────────────────────────

    void Awake()
    {
        if (Instance != null) { Destroy(gameObject); return; }
        Instance = this;
    }

    void OnApplicationQuit()
    {
        Progression.Flush();
    }

    void Start()
    {
        // Phones default to 30. A browser paces itself, and better, if left alone.
        Application.targetFrameRate = Web.Active ? -1 : 60;

        cam = Camera.main;
        if (cam == null)
        {
            var g = new GameObject("Main Camera") { tag = "MainCamera" };
            cam = g.AddComponent<Camera>();
            g.AddComponent<AudioListener>();
        }
        cam.clearFlags      = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.01f, 0.015f, 0.045f);
        cam.farClipPlane    = 48000f; // the whole widened system stays visible

        RenderSettings.ambientMode  = UnityEngine.Rendering.AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.18f, 0.2f, 0.28f);
        var sun = new GameObject("Sun").AddComponent<Light>();
        sun.type = LightType.Directional;
        sun.intensity = 0.9f;
        sun.color = new Color(0.85f, 0.9f, 1f);
        sun.transform.rotation = Quaternion.Euler(35f, -60f, 0f);
        sunDir = sun.transform.rotation * Vector3.forward;
        RenderSettings.defaultReflectionMode = UnityEngine.Rendering.DefaultReflectionMode.Custom;
        RenderSettings.customReflection = FX.Reflections(-sunDir);
        if (!Application.isMobilePlatform) QualitySettings.antiAliasing = 4; // block hulls are all edges

        // Starfield follows the camera's position (not rotation) so the stars
        // read as infinitely distant no matter how far the player flies.
        starfieldRoot = new GameObject("StarfieldRoot").transform;
        FX.Starfield(starfieldRoot);

        // The space scene: carrier + every planet's globe, all visible at once.
        // Fly into a globe's cloud shell and you enter that planet's own flat,
        // looping surface scene (see EnterPlanet / SurfaceWorld).
        GravityField.Clear();
        spaceRoot = new GameObject("SpaceWorld").transform;
        Carrier.Create(Vector3.zero).transform.SetParent(spaceRoot, true);

        planetDefs = new PlanetDef[]
        {
            new PlanetDef
            {
                name = "Korrath", spacePos = new Vector3(0f, -1600f, 5200f), radius = 1400f,
                land = new Color(0.4f, 0.34f, 0.26f), ocean = new Color(0.08f, 0.28f, 0.5f),
                ground = new Color(0.35f, 0.3f, 0.23f), hasOcean = true, hasBelt = true,
                weather = WeatherKind.Cloud, radarColor = new Color(0.45f, 0.65f, 1f),
                loopSize = 6000f,
            },
            new PlanetDef
            {
                name = "Vessa", spacePos = new Vector3(-8500f, 1600f, -6000f), radius = 650f,
                land = new Color(0.75f, 0.8f, 0.85f), ocean = new Color(0.5f, 0.65f, 0.8f),
                ground = new Color(0.72f, 0.78f, 0.85f), hasOcean = true,
                weather = WeatherKind.Snow, radarColor = new Color(0.6f, 0.8f, 1f),
                loopSize = 4000f,
            },
            new PlanetDef
            {
                name = "Titanhold", spacePos = new Vector3(20000f, -1500f, 3000f), radius = 3500f,
                land = new Color(0.62f, 0.45f, 0.22f),
                // The Ninth Foundry: no ocean, but the most industrialised world
                // in the Reach, so it burns with light on its night side.
                ground = new Color(0.55f, 0.4f, 0.22f), hasRing = true, inhabited = true,
                weather = WeatherKind.Dust, radarColor = new Color(1f, 0.75f, 0.3f),
                loopSize = 9000f,
            },
            new PlanetDef
            {
                name = "Emberfall", spacePos = new Vector3(-15000f, -2600f, 10500f), radius = 1000f,
                land = new Color(0.3f, 0.14f, 0.1f),
                ground = new Color(0.13f, 0.1f, 0.09f),
                weather = WeatherKind.Ember, radarColor = new Color(1f, 0.45f, 0.25f),
                loopSize = 5000f,
            },
            // The Choir's living world. Its cloud band INVERTS: the upper half
            // throws you up instead of letting go (GravityField.bandInverts).
            new PlanetDef
            {
                name = "Lumen Vash", spacePos = new Vector3(6000f, 3200f, -14000f), radius = 900f,
                land = new Color(0.22f, 0.4f, 0.38f), ocean = new Color(0.1f, 0.42f, 0.44f),
                ground = new Color(0.18f, 0.3f, 0.32f), hasOcean = true,
                weather = WeatherKind.Aurora, radarColor = new Color(0.45f, 1f, 0.8f),
                loopSize = 5500f, gravity = 9f, invertBand = true,
            },
            // The Quiet. Heavy, dead, and deliberately weatherless — the
            // absence is the set piece, so do not give this one a storm.
            new PlanetDef
            {
                name = "Umbra Vash", spacePos = new Vector3(-19000f, 2800f, -12000f), radius = 900f,
                land = new Color(0.14f, 0.14f, 0.16f),
                ground = new Color(0.12f, 0.12f, 0.14f),
                weather = WeatherKind.Quiet, radarColor = new Color(0.55f, 0.55f, 0.62f),
                loopSize = 7000f, gravity = 19f,
            },
        };
        foreach (var def in planetDefs)
            SpacePlanet.Create(def).transform.SetParent(spaceRoot, true);

        // Deep-space points of interest — landmarks (and cover) on the long
        // hauls between worlds. The Graveyard hides a wrecked capital ship.
        CreateAsteroidField("Shatter Field", new Vector3(7500f, 600f, -2500f), 700f, 42, false);
        CreateAsteroidField("The Spindle", new Vector3(-4500f, -900f, 8500f), 550f, 30, false);
        CreateAsteroidField("The Graveyard", new Vector3(9500f, -2200f, 9500f), 850f, 48, true);

        // The star itself: a blazing disc with a soft halo, hung where the
        // directional light actually comes from.
        // Beyond every planet and carried with the camera (see Update), so you
        // can't fly past it and it never hangs in front of a world.
        star = new GameObject("Star").transform;
        star.SetParent(spaceRoot, false);
        star.position = -sunDir * StarDistance;
        star.localScale = Vector3.one * StarDistance * 0.055f;
        star.gameObject.AddComponent<MeshFilter>().mesh = MeshFactory.CreateSphereMesh();
        star.gameObject.AddComponent<MeshRenderer>().material =
            FX.Standard(Color.black, new Color(1f, 0.95f, 0.8f), 0f, 0f);
        var halo = new GameObject("Halo");
        halo.transform.SetParent(star, false);
        halo.transform.localScale = Vector3.one * 3.2f;
        halo.AddComponent<MeshFilter>().mesh = MeshFactory.CreateSphereMesh();
        halo.AddComponent<MeshRenderer>().material = FX.Ghost(new Color(1f, 0.9f, 0.6f, 0.06f));

        new GameObject("Weather").AddComponent<Weather>();

        mapCenter = Vector3.zero;
        foreach (var def in planetDefs) mapCenter += def.spacePos;
        mapCenter /= planetDefs.Length + 1; // + carrier at origin

        new GameObject("Campaign").AddComponent<Campaign>();

        // Bake every block material (and so every procedural texture) up front,
        // while the menu is the only thing on screen. They are cached for the
        // whole session, but the bake is lazy per texture set — left alone, the
        // cost lands the first time a new block type appears, which can be
        // mid-firefight. Paying it here turns a hitch into startup time.
        for (int mk = 1; mk <= BlockDef.MaxMk; mk++)
            foreach (BlockType t in System.Enum.GetValues(typeof(BlockType)))
                FX.BlockMat(Faction.Player, new BlockDef(t, mk));

        // Your last design survives between sessions (same codec the network
        // and clipboard sharing use).
        string savedCode = PlayerPrefs.GetString("ship", "");
        var saved = NetCodec.Decode(savedCode);
        // A design from an older session may carry parts this profile hasn't
        // unlocked (or the catalogue changed): clamp it, never charge for it.
        // The original code is kept under "ship_backup" so nothing is lost —
        // paste it back (V) once the parts are yours.
        if (saved != null && Progression.Sanitize(saved) > 0)
        {
            PlayerPrefs.SetString("ship_backup", savedCode);
            PlayerPrefs.Save();
        }
        blueprint = saved != null && saved.Count(BlockType.Thruster) > 0 ? saved : DefaultPlayerBlueprint();
    }

    void Update()
    {
        if (starfieldRoot != null) starfieldRoot.position = cam.transform.position;
        if (star != null) star.position = cam.transform.position - sunDir * StarDistance;
        if (announceT > 0f) announceT -= Time.deltaTime;
        if (hitMarkT > 0f) hitMarkT -= Time.deltaTime;
        if (dmgT > 0f) dmgT -= Time.deltaTime;
        if (toastT > 0f) toastT -= Time.deltaTime;
        if (pickupT > 0f) pickupT -= Time.deltaTime;
        if (streakT > 0f && state == State.Playing) streakT -= Time.deltaTime;

        Web.Ready();
        if (Web.LostMouse(state == State.Playing && !paused && !mapView)) SetPaused(true);
        else if (Input.GetKeyDown(KeyCode.Escape) && !Web.SwallowEsc) Back();
        if (paused) return; // the world is frozen; OnGUI draws the pause menu

        TouchControls.ShipyardMode = state == State.Build;
        TouchControls.Poll();
        if (TouchControls.MapTap)
        {
            TouchControls.MapTap = false;
            if (state == State.Playing && !InTransit) ToggleMap();
        }

        switch (state)
        {
            case State.Menu:
            case State.Settings:
            case State.Story:
                // Cinematic drift around the carrier while the menus are up.
                menuAngle += Time.deltaTime * 4f;
                var mrot = Quaternion.Euler(10f, menuAngle, 0f);
                cam.transform.position = mrot * new Vector3(0f, 32f, -150f);
                cam.transform.LookAt(new Vector3(0f, 8f, 0f));
                break;

            case State.Build:
                if (blueprint.Version != buildStatsVersion) RefreshBuildStats();
                if (Input.GetKeyDown(KeyCode.Return) && ReadyToLaunch()) Launch();
                break;

            case State.Playing:
                playTime += Time.deltaTime;
                hudRefreshT -= Time.deltaTime;
                if (hudRefreshT <= 0f) { hudRefreshT = 0.1f; RefreshHudText(); }
                if (Input.GetKeyDown(KeyCode.H)) showHelp = !showHelp;
                if (Input.GetKeyDown(KeyCode.M) && !InTransit) ToggleMap();
                if (!mapView && !InTransit)
                {
                    if (Input.GetKeyDown(KeyCode.Alpha1)) camMode = 1;
                    if (Input.GetKeyDown(KeyCode.Alpha2)) camMode = 2;
                    if (Input.GetKeyDown(KeyCode.Alpha3)) camMode = 3;
                }
                if (PlayerStranded && Input.GetKeyDown(KeyCode.R)) EnterBuild(false);
                if (Carrier.Instance != null && Carrier.Instance.CanRefit(PlayerShip) &&
                    Input.GetKeyDown(KeyCode.E)) EnterBuild(false);
                if (InTransit) TickTransit();
                else CheckSceneTransitions();
                if (Campaign.Instance != null) Campaign.Instance.Tick();
                MaintainPopulation();
                if (mapView) MapCamera();
                else FollowCamera();
                break;
        }
    }

    // ── Navigation ───────────────────────────────────────────────────────────
    // One rule: Esc always goes one step back. In the shipyard and in flight
    // that step is the pause menu, and the pause menu reaches every screen.

    bool paused, pausedSettings;
    public bool Paused => paused;

    void Back()
    {
        if (pausedSettings) { pausedSettings = false; return; }
        if (paused) { SetPaused(false); return; }
        switch (state)
        {
            case State.Settings:
            case State.Story:
                state = State.Menu;
                break;
            case State.Playing:
                if (mapView) ToggleMap();
                else SetPaused(true);
                break;
            case State.Build:
                SetPaused(true);
                break;
        }
    }

    void SetPaused(bool on)
    {
        paused = on;
        pausedSettings = false;
        Time.timeScale = on ? 0f : 1f;
        AudioListener.pause = on; // UI clicks opt out (SFX.Fire)
        if (builder != null) builder.enabled = !on;
        bool free = on || state != State.Playing || mapView;
        Cursor.lockState = free ? CursorLockMode.None : CursorLockMode.Locked;
        Cursor.visible = free;
    }

    void OnDestroy()
    {
        if (Instance != this) return;
        Time.timeScale = 1f;
        AudioListener.pause = false;
    }

    // Walk away from the shipyard or a flight to one of the menu screens.
    // Whatever mission was running ends; ship, credits and level are kept.
    void LeaveTo(State screen)
    {
        if (Campaign.Instance != null) Campaign.Instance.Stop();
        if (builder != null) { Destroy(builder.gameObject); builder = null; }
        ClearWorld();
        SaveDesign(); // parts bought but not flown yet are already paid for
        Progression.Flush();
        if (screen == State.Story) SnapStoryAct();
        state = screen;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    void SaveDesign()
    {
        if (blueprint == null || blueprint.Count(BlockType.Thruster) == 0) return;
        PlayerPrefs.SetString("ship", NetCodec.Encode(blueprint));
        PlayerPrefs.Save();
    }

    void ToggleFullScreen()
    {
        SFX.Ui(SFX.Id.Click);
        Web.ToggleFullScreen();
    }

    void GuiPause(float sw, float sh)
    {
        GUI.color = new Color(0f, 0.01f, 0.03f, 0.55f);
        GUI.DrawTexture(new Rect(0f, 0f, sw, sh), Texture2D.whiteTexture);
        GUI.color = Color.white;
        if (pausedSettings) { GuiSettings(sw, sh); return; }

        var camp = Campaign.Instance;
        bool mission = camp != null && camp.Active;
        bool story = mission && !camp.IsContract;
        bool flying = state == State.Playing;

        int rows = 4 + (flying ? 1 : 0) + (story ? 1 : 0) + (Web.CanFullScreen ? 1 : 0);
        float h = 128f + rows * 50f, x = sw / 2 - 150f, y = sh / 2 - h / 2;
        Panel(new Rect(sw / 2 - 230, y, 460, h));
        GUI.Label(new Rect(sw / 2 - 220, y + 8, 440, 50), "PAUSED", sTitle);
        y += 68f;

        if (PauseButton(x, ref y, "RESUME")) { SetPaused(false); return; }
        if (flying && PauseButton(x, ref y, "BACK TO SHIPYARD")) { EnterBuild(false); return; }
        if (PauseButton(x, ref y, story ? "MISSION SELECT" : "STORY MODE")) { LeaveTo(State.Story); return; }
        if (story && PauseButton(x, ref y, "FREE FLIGHT"))
        { LeaveTo(State.Menu); EnterBuild(true); return; }
        if (PauseButton(x, ref y, "SETTINGS")) { pausedSettings = true; return; }
        if (Web.CanFullScreen && PauseButton(x, ref y, Web.FullScreen ? "WINDOWED" : "FULL SCREEN"))
        { ToggleFullScreen(); return; }
        if (PauseButton(x, ref y, "MAIN MENU")) { LeaveTo(State.Menu); return; }

        HudSkin.Label.alignment = TextAnchor.UpperCenter;
        GUI.Label(new Rect(sw / 2 - 220, y + 6, 440, 40), mission
            ? "Leaving ends this mission; it starts over next time.\nYour ship, credits and level are kept."
            : "Your ship, credits and level are kept.", HudSkin.Label);
        HudSkin.Label.alignment = TextAnchor.UpperLeft;
    }

    bool PauseButton(float x, ref float y, string label)
    {
        bool hit = GUI.Button(new Rect(x, y, 300, 44), label, sBtn);
        y += 50f;
        if (hit) SFX.Ui(SFX.Id.Click);
        return hit;
    }

    // ── State transitions ────────────────────────────────────────────────────

    // fresh=true starts a new scoring run (from the menu); fresh=false is a
    // respawn after being stranded — score and clock carry over.
    void EnterBuild(bool fresh)
    {
        if (fresh) { score = 0; playTime = 0f; }
        ClearWorld();
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        Progression.Flush();
        buildStatsVersion = -1; // level, credits and the mission's recommendation may have moved
        Contracts.Ensure(Progression.Level);

        var go = new GameObject("Builder");
        builder = go.AddComponent<ShipBuilder>();
        builder.Init(blueprint, cam);
        state = State.Build;
        if (!fresh && Campaign.Instance != null) Campaign.Instance.OnPlayerRebuild();
    }

    // Needs an engine — and, when a mission asks for a specific hull shape
    // (the Choir's resonance run), it needs to pass that gate too.
    bool ReadyToLaunch()
    {
        if (blueprint.Count(BlockType.Thruster) == 0) { launchBlock = "Add at least one Thruster to launch"; return false; }
        if (Campaign.Instance != null && Campaign.Instance.Active)
        {
            string why;
            if (!Campaign.Instance.HullGateOk(blueprint, out why)) { launchBlock = why; return false; }
        }
        launchBlock = "";
        return true;
    }

    string launchBlock = "";

    // Shipyard engineering readout, cached against ShipBlueprint.Version.
    int buildStatsVersion = -1;
    string bMass = "", bAccel = "", bTurn = "", bWallet = "", bBlocks = "", bPower = "";
    bool bHasThrust, bBalanced, bRecOk = true;

    void RefreshBuildStats()
    {
        buildStatsVersion = blueprint.Version;
        float mass = 0f, thrustN = 0f, heat = 0f;
        Vector3 com = Vector3.zero, tc = Vector3.zero;
        foreach (var kv in blueprint.Blocks)
        {
            float m = ShipBlueprint.MassOf(kv.Value);
            mass += m;
            com += (Vector3)kv.Key * m;
            if (kv.Value.type == BlockType.Thruster)
            {
                float t = 220f * ShipBlueprint.ThrustMult(kv.Value);
                thrustN += t;
                tc += (Vector3)kv.Key * t;
                heat += ShipBlueprint.HeatOf(kv.Value);
            }
        }
        if (mass > 0f) com /= mass;
        float steer = 0.35f;
        foreach (var kv in blueprint.Blocks)
            if (kv.Value.type == BlockType.Steering)
                steer += (0.7f + 0.5f * ((Vector3)kv.Key - com).magnitude)
                       * ShipBlueprint.SteerMult(kv.Value);

        // Profile and price lines for the shipyard panels.
        bWallet = "LEVEL " + Progression.Level + "  ·  " + Progression.Credits + " cr";
        bBlocks = "Blocks " + blueprint.Blocks.Count + "   Thrusters " + blueprint.Count(BlockType.Thruster) +
                  "   RCS " + blueprint.Count(BlockType.Steering) + "   Guns " + blueprint.Count(BlockType.Gun) +
                  "   Armor " + blueprint.Count(BlockType.Armor) + "   Heavy " +
                  (blueprint.Count(BlockType.Cannon) + blueprint.Count(BlockType.Shield) + blueprint.Count(BlockType.Reactor));
        int power = blueprint.Power, shipCost = Progression.CostOf(blueprint);
        int rec = Campaign.Instance != null && Campaign.Instance.Active && !Campaign.Instance.IsContract
                ? StoryData.RecommendedPower(Campaign.Instance.MissionIndex) : 0;
        bRecOk = rec == 0 || power >= rec * 0.8f;
        bPower = "Power " + power + (rec > 0 ? "   (mission recommends " + rec + ")" : "") +
                 "   ·   Ship value " + shipCost + " cr";

        bMass = mass.ToString("0.0");
        bAccel = (mass > 0f ? thrustN / mass : 0f).ToString("0.0") + " m/s²";
        bTurn = steer.ToString("0.0") + "  ·  " + heat.ToString("0") + " s";
        bHasThrust = thrustN > 0f;
        if (bHasThrust)
        {
            Vector2 off = new Vector2(tc.x / thrustN - com.x, tc.y / thrustN - com.y);
            bBalanced = off.magnitude < 0.25f;
        }
    }

    void Launch()
    {
        Destroy(builder.gameObject);
        builder = null;

        Vector3 spawn = Carrier.Instance != null ? Carrier.Instance.RespawnPoint : Vector3.zero;
        PlayerShip = SpawnShip(blueprint, Faction.Player, spawn, Quaternion.identity);
        PlayerShip.gameObject.AddComponent<PlayerController>();

        for (int i = 0; i < GameSettings.allyCount; i++) SpawnAlly();
        for (int i = 0; i < GameSettings.enemyCount; i++) SpawnEnemy();
        for (int i = 0; i < GameSettings.asteroidCount; i++) SpawnAsteroidNearPlayer();

        cam.transform.position = PlayerShip.transform.position - Vector3.forward * 18f + Vector3.up * 6f;
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
        state = State.Playing;
        Announce("ALL SYSTEMS ONLINE — GOOD HUNTING");
        SFX.Ui(SFX.Id.Warp, 0.8f);
        if (Campaign.Instance != null) Campaign.Instance.OnLaunch();

        SaveDesign();
    }

    void ClearWorld()
    {
        // Leave no flight state behind for whichever screen comes next.
        EndTransit();
        SetPaused(false);
        mapView = false;
        camMode = 1;
        fov = 60f;
        shake = 0f;
        if (cam != null) cam.fieldOfView = fov;
        if (streaks != null && streakRate != 0f)
        {
            streakRate = 0f;
            var em = streaks.emission;
            em.rateOverTime = 0f;
        }

        foreach (var s in Ships) if (s != null) Destroy(s.gameObject);
        Ships.Clear();
        PlayerShip = null;
        foreach (var a in asteroids) if (a != null) Destroy(a.gameObject);
        asteroids.Clear();
        Bullet.DespawnAll();
        Salvage.DespawnAll();
        streak = 0; streakT = 0f;

        // Always rebuild from space — tear down any surface scene.
        if (surface != null) { Destroy(surface.gameObject); surface = null; }
        currentPlanet = null;
        GravityField.Clear();
        if (spaceRoot != null) spaceRoot.gameObject.SetActive(true);
    }

    // ── Scene swapping (No Man's Sky-style) ──────────────────────────────────

    void CheckSceneTransitions()
    {
        if (PlayerShip == null) return;
        if (currentPlanet == null)
        {
            foreach (var def in planetDefs)
                if ((PlayerShip.transform.position - def.spacePos).magnitude < def.EntryRadius)
                {
                    BeginTransit(def);
                    break;
                }
        }
        else if (PlayerShip.transform.position.y - surface.Center.y > SurfaceWorld.CloudTop + 60f)
        {
            BeginTransit(null);
        }
    }

    // ── The way down (and up) ────────────────────────────────────────────────
    // Entry is flown for you: the nose drops onto the planet, the hull heats,
    // cloud closes in; under cover of the whiteout the scene swaps, and you
    // break out the bottom still diving, straight at the city. Leaving is the
    // same trick, shorter, pointing at the stars.

    enum Transit { None, Approach, Breakout }
    Transit transit;
    bool transitDown;
    PlanetDef transitDef;
    float transitT;            // 0..1 through the current half
    Quaternion transitFrom;
    float veil, heat;          // screen cover and re-entry glow, 0..1
    const float DiveSpeed = 80f;

    public bool InTransit => transit != Transit.None;

    void BeginTransit(PlanetDef into)
    {
        transitDown = into != null;
        transitDef = into ?? currentPlanet;
        transit = Transit.Approach;
        transitT = 0f;
        transitFrom = PlayerShip.transform.rotation;
        if (PlayerShip.Anchored) PlayerShip.SetAnchored(false);
        if (mapView) ToggleMap();
        camMode = 1;
        SFX.Ui(SFX.Id.Warp, 0.8f, 0.6f);
    }

    void EndTransit()
    {
        transit = Transit.None;
        veil = heat = 0f;
    }

    void TickTransit()
    {
        if (PlayerShip == null || PlayerShip.Body == null) { EndTransit(); return; }
        bool approach = transit == Transit.Approach;
        transitT += Time.deltaTime / (approach ? (transitDown ? 1.6f : 0.8f) : (transitDown ? 2.4f : 1.2f));
        float k = Mathf.SmoothStep(0f, 1f, transitT);
        var body = PlayerShip.Body;
        body.angularVelocity = Vector3.zero;

        if (approach)
        {
            Vector3 way = transitDown ? (transitDef.spacePos - PlayerShip.transform.position).normalized : Vector3.up;
            Vector3 up = Mathf.Abs(Vector3.Dot(way, PlayerShip.transform.up)) > 0.98f
                ? -PlayerShip.transform.forward : PlayerShip.transform.up;
            PlayerShip.transform.rotation = Quaternion.Slerp(transitFrom, Quaternion.LookRotation(way, up),
                                                             Mathf.Clamp01(k * 1.6f));
            // Slow enough to stay in the cloud layer until the screen is covered.
            float speed = transitDown ? transitDef.radius * 0.04f : DiveSpeed;
            body.velocity = Vector3.Lerp(body.velocity, way * speed, Time.deltaTime * 5f);
            heat = transitDown ? k : 0f;
            veil = Mathf.SmoothStep(0f, 1f, (transitT - 0.35f) / 0.6f);
            CameraShake(0.35f * k);
            if (transitT < 1f) return;
            if (transitDown) EnterPlanet(transitDef); else ExitPlanet();
            transit = Transit.Breakout;
            transitT = 0f;
            veil = 1f;
            return;
        }

        body.velocity = PlayerShip.transform.forward * DiveSpeed;
        veil = 1f - Mathf.SmoothStep(0f, 1f, transitT / 0.8f);
        heat = transitDown ? Mathf.Clamp01(0.9f - transitT) : 0f;
        CameraShake(0.3f * (1f - k));
        if (transitT >= 1f) EndTransit();
    }

    void GuiTransit(float sw, float sh)
    {
        // Plasma creeping in from the edges, then cloud over everything.
        GUI.color = new Color(1f, 0.42f, 0.12f, heat * 0.85f);
        GUI.DrawTexture(new Rect(0f, 0f, sw, sh), HudSkin.Vignette);
        Color c = Weather.CloudColor(transitDef.weather);
        c.a = veil;
        GUI.color = c;
        GUI.DrawTexture(new Rect(0f, 0f, sw, sh), Texture2D.whiteTexture);
        GUI.color = Color.white;
    }

    // Punch through the cloud shell → the planet's own flat, looping scene.
    void EnterPlanet(PlanetDef def)
    {
        currentPlanet = def;
        entryDir = (PlayerShip.transform.position - def.spacePos).normalized;
        DespawnTransient();
        spaceRoot.gameObject.SetActive(false);
        GravityField.Clear();
        surface = SurfaceWorld.Create(def, new Vector3(0f, -60000f, 0f));

        // Out of the clouds nose down, the city dead ahead and far below.
        Vector3 city = surface.Capital != null
            ? new Vector3(surface.Capital.Home.x, surface.Capital.Ground, surface.Capital.Home.y)
            : Vector3.forward * 400f;
        Vector3 flat = new Vector3(city.x, 0f, city.z);
        Vector3 start = flat - flat.normalized * 330f + Vector3.up * (SurfaceWorld.CloudTop - 10f);
        PlayerShip.transform.SetPositionAndRotation(surface.Center + start,
            Quaternion.LookRotation(city - start, flat.normalized));
        if (!PlayerShip.Body.isKinematic)
            PlayerShip.Body.velocity = PlayerShip.transform.forward * DiveSpeed;

        SnapCamera();
        FX.Flash(PlayerShip.transform.position, Color.white, 5f, 0.5f);
        SFX.Ui(SFX.Id.Warp, 1f, 1.1f);
        Announce($"ENTERING {def.name.ToUpper()} — {WeatherLabel(def.weather)}");
        if (Campaign.Instance != null)
        {
            Campaign.Instance.OnZoneChanged();
            Campaign.Instance.OnEvent("ENTER:" + def.name);
        }
    }

    // Climb out of the clouds → back to space, just off the globe's shell.
    void ExitPlanet()
    {
        var def = currentPlanet;
        currentPlanet = null;
        DespawnTransient();
        Destroy(surface.gameObject);
        surface = null;
        GravityField.Clear();
        spaceRoot.gameObject.SetActive(true);

        float speed = PlayerShip.Body.velocity.magnitude;
        PlayerShip.transform.position = def.spacePos + entryDir * (def.EntryRadius + 150f);
        PlayerShip.transform.rotation = Quaternion.LookRotation(entryDir);
        if (!PlayerShip.Body.isKinematic)
            PlayerShip.Body.velocity = entryDir * Mathf.Max(speed, 25f);

        SnapCamera();
        FX.Flash(PlayerShip.transform.position, Color.white, 5f, 0.5f);
        SFX.Ui(SFX.Id.Warp, 1f, 0.9f);
        Announce($"LEAVING {def.name.ToUpper()} — OPEN SPACE");
        if (Campaign.Instance != null)
        {
            Campaign.Instance.OnZoneChanged();
            Campaign.Instance.OnEvent("EXIT");
        }
    }

    // NPCs, rocks and bolts stay behind when the scene changes; population
    // control refills the new scene within seconds.
    void DespawnTransient()
    {
        for (int i = Ships.Count - 1; i >= 0; i--)
            if (Ships[i] != null && Ships[i] != PlayerShip &&
                Ships[i].missionTag.Length == 0) // escorts come with us
            {
                Destroy(Ships[i].gameObject);
                Ships.RemoveAt(i);
            }
        foreach (var a in asteroids) if (a != null) Destroy(a.gameObject);
        asteroids.Clear();
        Bullet.DespawnAll();
        Salvage.DespawnAll();
    }

    void SnapCamera()
    {
        var t = PlayerShip.transform;
        cam.transform.position = t.position - t.forward * 16f + t.up * 5f;
        cam.transform.LookAt(t.position + t.forward * 6f, t.up);
    }

    // ── Spawning ─────────────────────────────────────────────────────────────

    Ship SpawnShip(ShipBlueprint bp, Faction f, Vector3 pos, Quaternion rot)
    {
        var go = new GameObject(f + "Ship");
        go.transform.SetPositionAndRotation(pos, rot);
        var ship = go.AddComponent<Ship>();
        ship.Init(bp, f);
        Ships.Add(ship);
        return ship;
    }

    // Inside a surface scene, keep spawns above the ground and below the clouds.
    Vector3 ClampToScene(Vector3 pos)
    {
        if (surface != null)
            pos.y = Mathf.Clamp(pos.y, surface.Center.y + surface.FloorAt(pos) + 40f,
                                surface.Center.y + SurfaceWorld.CloudTop - 60f);
        return pos;
    }

    void SpawnEnemy()
    {
        if (PlayerShip == null) return;
        Vector3 pos = ClampToScene(PlayerShip.transform.position + Random.onUnitSphere * NPCSpawnRadius);
        // Scripted heavy waves lean on gunships; the sandbox keeps 1-in-5.
        bool heavy = Random.value < (ovrHeavy ? 0.6f : 0.22f);
        int tier = NpcTier();
        // From Act II the raiders are the Foundry's batches: identical hulls.
        bool legion = Campaign.Instance != null && Campaign.Instance.LegionSky;
        var bp = legion ? (heavy ? NpcData.LegionHeavyBlueprint(tier) : NpcData.LegionBlueprint(tier))
                        : (heavy ? HeavyBlueprint(tier) : NPCBlueprint(tier));
        var s = SpawnShip(bp, Faction.Enemy, pos,
            Quaternion.LookRotation(PlayerShip.transform.position - pos));
        s.scoreValue = heavy ? 900 : 500;
        s.gameObject.AddComponent<NPCController>();
    }

    void SpawnAlly()
    {
        if (PlayerShip == null) return;
        Vector3 pos = ClampToScene(PlayerShip.transform.position
                    + PlayerShip.transform.right * Random.Range(-20f, 20f)
                    + PlayerShip.transform.up * 8f - PlayerShip.transform.forward * 10f);
        var s = SpawnShip(NPCBlueprint(NpcTier()), Faction.Ally, pos, PlayerShip.transform.rotation);
        s.gameObject.AddComponent<NPCController>();
    }

    void SpawnAsteroidNearPlayer()
    {
        if (PlayerShip == null) return;
        Vector3 pos;
        int tries = 0;
        do
        {
            pos = PlayerShip.transform.position + Random.onUnitSphere * Random.Range(50f, AsteroidSpawnRadius);
            tries++;
        } while (tries < 20 && (pos - PlayerShip.transform.position).magnitude < 40f);
        SpawnAsteroid(pos, Asteroid.AsteroidSize.Large);
    }

    public void SpawnAsteroid(Vector3 pos, Asteroid.AsteroidSize size)
    {
        float radius = size == Asteroid.AsteroidSize.Large ? 3.5f
                     : size == Asteroid.AsteroidSize.Medium ? 2.0f : 1.0f;
        float speed = GameSettings.asteroidSpeed *
                      (size == Asteroid.AsteroidSize.Large ? 1f
                     : size == Asteroid.AsteroidSize.Medium ? 1.6f : 2.4f);

        var go = new GameObject("Asteroid");
        var mf = go.AddComponent<MeshFilter>();
        mf.mesh = MeshFactory.CreateAsteroidMesh(Random.Range(0, 9999), radius);
        // Rock, ice or nickel-iron — a little mineral variety in the belt.
        float kind = Random.value;
        go.AddComponent<MeshRenderer>().material =
            kind < 0.6f  ? FX.Standard(new Color(0.45f, 0.4f, 0.38f), Color.black, 0.1f, 0.35f)
          : kind < 0.85f ? FX.Standard(new Color(0.68f, 0.76f, 0.84f), Color.black, 0.15f, 0.8f)
                         : FX.Standard(new Color(0.35f, 0.32f, 0.3f), Color.black, 0.95f, 0.75f);

        var rb = go.AddComponent<Rigidbody>();
        rb.useGravity = false;
        rb.mass = radius * radius;
        rb.velocity = Random.onUnitSphere * speed;
        rb.angularVelocity = Random.onUnitSphere * 1.5f;

        go.AddComponent<SphereCollider>().radius = radius * 0.85f;

        go.transform.position = pos;
        var ast = go.AddComponent<Asteroid>();
        ast.Size = size;
        asteroids.Add(ast);
    }

    // Keeps asteroid / NPC counts topped up to the settings, culls far strays.
    void MaintainPopulation()
    {
        asteroids.RemoveAll(a => a == null);
        Ships.RemoveAll(s => s == null);

        // No asteroid rain under a gravity field — canyon flying stays clean.
        bool inGravity = PlayerShip != null &&
            GravityField.Sample(PlayerShip.transform.position).sqrMagnitude > 0.01f;

        asteroidTimer -= Time.deltaTime;
        if (!inGravity && asteroids.Count < WantAsteroids && asteroidTimer <= 0f)
        {
            SpawnAsteroidNearPlayer();
            asteroidTimer = 1.2f;
        }

        enemyTimer -= Time.deltaTime;
        if (CountFaction(Faction.Enemy) < WantEnemies && enemyTimer <= 0f)
        {
            SpawnEnemy();
            enemyTimer = 4f;
        }

        allyTimer -= Time.deltaTime;
        if (CountFaction(Faction.Ally) < WantAllies && allyTimer <= 0f)
        {
            SpawnAlly();
            allyTimer = 12f;
        }

        if (PlayerShip != null)
            foreach (var a in asteroids)
                if (a != null &&
                    (a.transform.position - PlayerShip.transform.position).magnitude > DespawnRadius)
                {
                    asteroids.Remove(a);
                    Destroy(a.gameObject);
                    break; // one per frame is plenty
                }
    }

    int CountFaction(Faction f)
    {
        int n = 0;
        foreach (var s in Ships) if (s != null && s.faction == f) n++;
        return n;
    }

    // ── Score / events ───────────────────────────────────────────────────────

    public void OnAsteroidDestroyed(Asteroid ast, bool scored)
    {
        // Rocks in the named fields and belts aren't in the drifting list: they
        // pay out like any other, they just don't split.
        bool drifting = asteroids.Remove(ast);

        if (scored)
        {
            int pts = ast.Size == Asteroid.AsteroidSize.Large ? 100
                    : ast.Size == Asteroid.AsteroidSize.Medium ? 50 : 25;
            score += pts;
            hitMarkT = HitMarkBig;
            pickupText = "ROCK SHATTERED  +" + pts;
            pickupT = 1.2f;
            OnLevelUp(Progression.OnMine(pts));
            if (Campaign.Instance != null) Campaign.Instance.OnAsteroidMined();
        }

        if (!drifting) return;
        Vector3 p = ast.transform.position;
        if (ast.Size == Asteroid.AsteroidSize.Large)
        {
            SpawnAsteroid(p + Random.insideUnitSphere * 2f, Asteroid.AsteroidSize.Medium);
            SpawnAsteroid(p + Random.insideUnitSphere * 2f, Asteroid.AsteroidSize.Medium);
        }
        else if (ast.Size == Asteroid.AsteroidSize.Medium)
        {
            SpawnAsteroid(p + Random.insideUnitSphere * 1.5f, Asteroid.AsteroidSize.Small);
            SpawnAsteroid(p + Random.insideUnitSphere * 1.5f, Asteroid.AsteroidSize.Small);
        }
    }

    public void OnShipDestroyed(Ship ship)
    {
        Ships.Remove(ship);
        if (ship.faction == Faction.Enemy)
        {
            bool mine = Time.time - ship.PlayerHitTime < StreakAssist; // your kill, or your assist
            score += ScoreKill(ship.scoreValue, mine);
            OnLevelUp(Progression.OnKill(ship.scoreValue));
        }
        if (ship.faction == Faction.Enemy && ship.Body != null)
            DropSalvage(ship.transform.position, ship.Body.isKinematic ? Vector3.zero : ship.Body.velocity,
                        ship.scoreValue);
        if (Campaign.Instance != null)
        {
            if (ship.faction == Faction.Enemy) Campaign.Instance.OnEnemyKilled(ship);
            if (ship.missionTag.Length > 0) Campaign.Instance.OnMissionShipLost(ship);
        }
    }

    // Called the moment the last engine dies. Play stays live — the stranded
    // banner and respawn key are handled in Update/GuiPlaying.
    public void OnPlayerStranded()
    {
        CameraShake(1.5f);
        SFX.Ui(SFX.Id.Hurt, 1f, 0.65f);
        Announce("STRANDED — ALL ENGINES LOST");
        streak = 0; streakT = 0f;
        if (Campaign.Instance != null) Campaign.Instance.OnEvent("STRANDED");
    }

    public void CameraShake(float amount) => shake = Mathf.Max(shake, amount);

    // ── Camera ───────────────────────────────────────────────────────────────

    void FollowCamera()
    {
        if (PlayerShip == null) return;
        if (camMode == 3) { FreeCamera(); return; }

        var t = PlayerShip.transform;
        bool rear = camMode == 2;
        Vector3 target = t.position + t.forward * (rear ? 16f : -16f) + t.up * 5f;
        cam.transform.position = Vector3.Lerp(cam.transform.position, target, Time.deltaTime * 5f);

        shake = Mathf.Lerp(shake, 0f, Time.deltaTime * 4f);
        cam.transform.position += Random.insideUnitSphere * shake * 0.4f;
        cam.transform.LookAt(t.position + t.forward * (rear ? -6f : 6f), t.up);

        // FOV kick while boosting sells the speed; turbo stretches it further.
        float targetFov = PlayerShip.TurboActive || InTransit ? 84f
            : PlayerShip.Boost && Mathf.Abs(PlayerShip.ThrustInput) > 0.1f ? 72f : 60f;
        fov = Mathf.Lerp(fov, targetFov, Time.deltaTime * 5f);
        cam.fieldOfView = fov;

        // Speed streaks rush past under turbo (emission written only on change).
        if (streaks == null) streaks = FX.SpeedStreaks(cam.transform);
        float rate = PlayerShip.TurboActive || InTransit ? 240f : 0f;
        if (rate != streakRate)
        {
            streakRate = rate;
            var em = streaks.emission;
            em.rateOverTime = rate;
        }
    }

    // Spectator cam: mouse looks, WASD flies, Q/E down/up, Shift is fast.
    // The ship drifts untouched while you frame the shot.
    void FreeCamera()
    {
        if (streaks != null && streakRate != 0f)
        {
            streakRate = 0f;
            var em = streaks.emission;
            em.rateOverTime = 0f;
        }
        var e = cam.transform.eulerAngles;
        float pitch = e.x > 180f ? e.x - 360f : e.x;
        pitch = Mathf.Clamp(pitch - Input.GetAxis("Mouse Y") * 2f, -89f, 89f);
        cam.transform.rotation = Quaternion.Euler(pitch, e.y + Input.GetAxis("Mouse X") * 2f, 0f);

        Vector3 move = cam.transform.rotation * new Vector3(
            Input.GetAxis("Horizontal"), 0f, Input.GetAxis("Vertical"));
        move.y += (Input.GetKey(KeyCode.E) ? 1f : 0f) - (Input.GetKey(KeyCode.Q) ? 1f : 0f);
        float speed = Input.GetKey(KeyCode.LeftShift) ? 200f : 50f;
        cam.transform.position += move * speed * Time.deltaTime;
        cam.fieldOfView = 60f;
    }

    void ToggleMap()
    {
        mapView = !mapView;
        Cursor.lockState = mapView ? CursorLockMode.None : CursorLockMode.Locked;
        Cursor.visible = mapView;
    }

    // Orbit the real scene from high above — the world is its own map.
    void MapCamera()
    {
        if (Input.GetMouseButton(0))
        {
            mapYaw += Input.GetAxis("Mouse X") * 3f;
            mapPitch = Mathf.Clamp(mapPitch - Input.GetAxis("Mouse Y") * 3f, 10f, 85f);
        }
        mapDist = Mathf.Clamp(mapDist - Input.GetAxis("Mouse ScrollWheel") * 5000f, 2500f, 45000f);
        var rot = Quaternion.Euler(mapPitch, mapYaw, 0f);
        Vector3 center = currentPlanet == null || surface == null
            ? mapCenter
            : surface.Center + Vector3.up * 300f;
        float dist = currentPlanet == null ? mapDist : Mathf.Min(mapDist, 5000f);
        cam.transform.position = center + rot * new Vector3(0f, 0f, -dist);
        cam.transform.rotation = rot;
        cam.fieldOfView = 60f;
    }

    // ── Blueprints ───────────────────────────────────────────────────────────

    static ShipBlueprint DefaultPlayerBlueprint()
    {
        var bp = new ShipBlueprint();
        bp.TryAdd(new Vector3Int(0, 0, 1),  new BlockDef(BlockType.Hull));
        bp.TryAdd(new Vector3Int(0, 0, 2),  new BlockDef(BlockType.Gun));
        bp.TryAdd(new Vector3Int(-1, 0, 0), new BlockDef(BlockType.Hull));
        bp.TryAdd(new Vector3Int(1, 0, 0),  new BlockDef(BlockType.Hull));
        bp.TryAdd(new Vector3Int(-1, 0, -1), new BlockDef(BlockType.Thruster));
        bp.TryAdd(new Vector3Int(1, 0, -1), new BlockDef(BlockType.Thruster));
        bp.TryAdd(new Vector3Int(0, 1, 0),  new BlockDef(BlockType.Steering));
        bp.TryAdd(new Vector3Int(0, -1, 0), new BlockDef(BlockType.Steering));
        return bp;
    }

    // The sky scales with you. In the story the act sets the enemy's hardware
    // tier; in Free Flight your level does; the skill slider can only raise it,
    // so Hard never gets easier. Tier 2 brings shields, tier 3 cannons and
    // reactors — the parts you had to earn, pointed back at you.
    public int NpcTier()
    {
        int tier = Campaign.Instance != null && Campaign.Instance.Active
                 ? Campaign.Instance.EnemyTier
                 : Progression.Level >= 8 ? 3 : Progression.Level >= 4 ? 2 : 1;
        if (GameSettings.npcSkill > 1.3f) tier = Mathf.Max(tier, 2);
        if (GameSettings.npcSkill > 1.8f) tier = 3;
        return Mathf.Clamp(tier, 1, BlockDef.MaxMk);
    }

    static ShipBlueprint NPCBlueprint(int mk)
    {
        var bp = new ShipBlueprint();
        bp.TryAdd(new Vector3Int(0, 0, 1),  new BlockDef(BlockType.Hull, mk));
        bp.TryAdd(new Vector3Int(0, 0, 2),  new BlockDef(BlockType.Gun, mk));
        bp.TryAdd(new Vector3Int(-1, 0, 0), new BlockDef(BlockType.Hull, mk));
        bp.TryAdd(new Vector3Int(1, 0, 0),  new BlockDef(BlockType.Hull, mk));
        bp.TryAdd(new Vector3Int(-1, 0, -1), new BlockDef(BlockType.Thruster, mk));
        bp.TryAdd(new Vector3Int(1, 0, -1), new BlockDef(BlockType.Thruster, mk));
        bp.TryAdd(new Vector3Int(0, 1, 0),  new BlockDef(BlockType.Steering, mk));
        bp.TryAdd(new Vector3Int(0, -1, 0), new BlockDef(BlockType.Steering, mk));
        if (Random.value > 0.5f)
        {
            bp.TryAdd(new Vector3Int(-1, 0, 1), new BlockDef(BlockType.Gun));
            bp.TryAdd(new Vector3Int(1, 0, 1),  new BlockDef(BlockType.Gun));
        }
        if (mk >= 2) bp.TryAdd(new Vector3Int(0, 1, 1), new BlockDef(BlockType.Shield, mk - 1));
        if (mk >= 3) bp.TryAdd(new Vector3Int(0, -1, -1), new BlockDef(BlockType.Reactor, 1));
        return bp;
    }

    // Armored gunship: an armor prow, four engines, triple guns. Slower to
    // turn, hard to crack, pays a 900-point bounty. Higher tiers bolt on a
    // cannon, a shield and a reactor.
    static ShipBlueprint HeavyBlueprint(int mk)
    {
        var bp = new ShipBlueprint();
        bp.TryAdd(new Vector3Int(1, 0, 0),  new BlockDef(BlockType.Hull, mk));
        bp.TryAdd(new Vector3Int(-1, 0, 0), new BlockDef(BlockType.Hull, mk));
        bp.TryAdd(new Vector3Int(0, 1, 0),  new BlockDef(BlockType.Hull, mk));
        bp.TryAdd(new Vector3Int(0, -1, 0), new BlockDef(BlockType.Hull, mk));
        bp.TryAdd(new Vector3Int(0, 0, 1),  new BlockDef(BlockType.Hull, mk));
        bp.TryAdd(new Vector3Int(0, 0, -1), new BlockDef(BlockType.Hull, mk));
        bp.TryAdd(new Vector3Int(1, 0, 1),  new BlockDef(BlockType.Armor, mk));
        bp.TryAdd(new Vector3Int(-1, 0, 1), new BlockDef(BlockType.Armor, mk));
        bp.TryAdd(new Vector3Int(0, 0, 2),  new BlockDef(BlockType.Gun, mk));
        bp.TryAdd(new Vector3Int(1, 1, 0),  new BlockDef(BlockType.Gun));
        bp.TryAdd(new Vector3Int(-1, 1, 0), new BlockDef(BlockType.Gun));
        bp.TryAdd(new Vector3Int(1, 0, -1), new BlockDef(BlockType.Thruster, mk));
        bp.TryAdd(new Vector3Int(-1, 0, -1), new BlockDef(BlockType.Thruster, mk));
        bp.TryAdd(new Vector3Int(0, 1, -1), new BlockDef(BlockType.Thruster, mk));
        bp.TryAdd(new Vector3Int(0, -1, -1), new BlockDef(BlockType.Thruster, mk));
        bp.TryAdd(new Vector3Int(1, -1, 0), new BlockDef(BlockType.Steering, mk));
        bp.TryAdd(new Vector3Int(-1, -1, 0), new BlockDef(BlockType.Steering, mk));
        if (mk >= 2)
        {
            bp.TryAdd(new Vector3Int(0, 1, 1),  new BlockDef(BlockType.Cannon, mk - 1));
            bp.TryAdd(new Vector3Int(0, -1, 1), new BlockDef(BlockType.Shield, mk - 1));
        }
        if (mk >= 3) bp.TryAdd(new Vector3Int(0, 0, -2), new BlockDef(BlockType.Reactor, 2));
        return bp;
    }

    // ── HUD ──────────────────────────────────────────────────────────────────

    GUIStyle sTitle, sMed, sSmall, sBtn;
    Texture2D radarTex;
    ParticleSystem streaks;    // turbo speed streaks on the camera
    float streakRate = -1f;
    bool stylesBuilt;
    bool showHelp;
    float titlePulse;
    Rect radarRect;

    // Camera modes: 1 chase, 2 rear view, 3 free spectator cam.
    int camMode = 1;

    // 3D system map (M or click the radar): orbits the real scene from afar.
    bool mapView;
    float mapYaw = 30f, mapPitch = 55f, mapDist = 16000f;
    Vector3 mapCenter;

    // Free cam and the map both steal WASD/mouse from the ship.
    public bool ShipInputSuspended => paused || mapView || camMode == 3 || InTransit;
    public bool MapOpen => mapView;

    void BuildStyles()
    {
        if (stylesBuilt) return;
        stylesBuilt = true;

        // One skin, built once, shared by every screen (HudSkin.cs).
        HudSkin.Build();
        sTitle = HudSkin.Title;
        sMed   = HudSkin.Body;
        sSmall = HudSkin.Small;
        sBtn   = HudSkin.Button;

        radarTex = MakeRadarTex(256);
    }

    void Panel(Rect r) => HudSkin.DrawPanel(r);

    // Two-tone stat row: dim label on the left, bright value on the right.
    void StatRow(float x, float y, float w, string label, string value)
    {
        GUI.Label(new Rect(x, y, w * 0.5f, 24f), label, HudSkin.Label);
        HudSkin.Value.alignment = TextAnchor.UpperRight;
        GUI.Label(new Rect(x, y, w, 24f), value, HudSkin.Value);
        HudSkin.Value.alignment = TextAnchor.UpperLeft;
    }

    float uiScale = 1f;

    // HUD strings are built in Update at 10 Hz (RefreshHudText), never in
    // OnGUI: IMGUI runs twice a frame and every interpolation there is garbage.
    string hudScore = "0", hudTime = "0s", hudBlocks = "0", hudSpeed = "0 m/s", hudAlt = "";
    string hudHostiles = "0", hudAllies = "0", hudNav = "";
    string hudLevel = "1", hudCredits = "0";
    float hudRefreshT;

    // Between worlds, distance reads in astronomical units (a tenth of one per
    // game kilometre: Korrath is half an AU out, Titanhold two). Dogfighting
    // range and everything under a sky stay in metres.
    public string DistanceText(float metres)
    {
        if (metres < 1000f) return metres.ToString("0") + " m";
        return currentPlanet == null ? (metres / 10000f).ToString("0.00") + " AU"
                                     : (metres / 1000f).ToString("0.0") + " km";
    }

    void RefreshHudText()
    {
        hudScore = score.ToString();
        hudTime = playTime.ToString("0") + "s";
        hudBlocks = (PlayerShip != null ? PlayerShip.BlockCount : 0).ToString();
        float spd = PlayerShip != null && PlayerShip.Body != null && !PlayerShip.Body.isKinematic
            ? PlayerShip.Body.velocity.magnitude : 0f;
        hudSpeed = spd.ToString("0") + " m/s";
        hudAlt = currentPlanet != null && surface != null && PlayerShip != null
            ? Mathf.Max(0f, PlayerShip.transform.position.y - surface.Center.y
                            - surface.HeightAt(PlayerShip.transform.position)).ToString("0") + " m" : "";
        hudHostiles = CountFaction(Faction.Enemy).ToString();
        hudAllies = CountFaction(Faction.Ally).ToString();
        hudLevel = Progression.Level + (Progression.Level < Progression.MaxLevel
                 ? "  ·  " + Mathf.RoundToInt(Progression.Level01 * 100f) + "%" : "  ·  MAX");
        hudCredits = Progression.Credits.ToString();

        if (PlayerShip == null) { hudNav = ""; return; }
        if (currentPlanet == null)
        {
            string best = "";
            float bestD = float.MaxValue;
            foreach (var def in planetDefs)
            {
                float d = (def.spacePos - PlayerShip.transform.position).magnitude - def.EntryRadius;
                if (d < bestD) { bestD = d; best = def.name.ToUpper(); }
            }
            float dc = Carrier.Instance != null
                ? (Carrier.Instance.transform.position - PlayerShip.transform.position).magnitude
                : float.MaxValue;
            if (dc < bestD) { bestD = dc; best = "CARRIER"; }
            hudNav = best + "  " + DistanceText(Mathf.Max(0f, bestD));
        }
        else
        {
            float climb = surface.Center.y + SurfaceWorld.CloudTop + 60f - PlayerShip.transform.position.y;
            hudNav = climb > 0f ? "EXIT: CLIMB " + climb.ToString("0") + " m" : "EXITING…";
        }
    }

    void OnGUI()
    {
        BuildStyles();
        GUI.skin = HudSkin.Skin; // default-styled widgets (choice card, sliders) use ours
        // One scale factor keeps the HUD legible on 4K monitors and phones;
        // GUI.matrix also remaps IMGUI event coordinates, so buttons still work.
        uiScale = TouchControls.Enabled
            ? Mathf.Max(1f, Mathf.Min(Screen.width, Screen.height) / 480f)
            : Web.Active ? Mathf.Max(0.6f, Screen.height / 800f) // windows, frames and retina: same layout in all
            : Mathf.Max(1f, Screen.height / 1400f);
        GUI.matrix = Matrix4x4.Scale(new Vector3(uiScale, uiScale, 1f));
        float sw = Screen.width / uiScale, sh = Screen.height / uiScale;

        // Paused: the menu replaces the HUD, so nothing under it takes a click.
        if (paused) { GuiPause(sw, sh); return; }

        switch (state)
        {
            case State.Menu:        GuiMenu(sw, sh); break;
            case State.Settings:    GuiSettings(sw, sh); break;
            case State.Story:       GuiStory(sw, sh); break;
            case State.Build:       GuiBuild(sw, sh); break;
            case State.Playing:
                if (InTransit) GuiTransit(sw, sh); else GuiPlaying(sw, sh);
                break;
        }

        if (state == State.Playing || state == State.Build)
            TouchControls.Draw(uiScale, state == State.Playing && !mapView && !InTransit);

        // A way out that needs no keyboard. In flight the cursor is locked on
        // desktop, so there the button is for touch and Esc does the job.
        if (state == State.Build && GUI.Button(new Rect(390, 10, 100, 36), "MENU", sBtn) ||
            state == State.Playing && TouchControls.Enabled && !mapView &&
            GUI.Button(new Rect(sw - 340, 10, 80, 36), "MENU", sBtn))
        { SFX.Ui(SFX.Id.Click); SetPaused(true); return; }

        // Title card: fades in the last second of its life.
        if (state == State.Playing && announceT > 0f && announceText.Length > 0)
        {
            float a = Mathf.Clamp01(announceT);
            sMed.fontSize = 30;
            sMed.normal.textColor = new Color(0.75f, 0.95f, 1f, a);
            GUI.Label(new Rect(sw / 2 - 520, sh * 0.2f - 20f, 1040, 84), announceText, sMed);
            sMed.fontSize = 24;
            sMed.normal.textColor = Color.white;
        }
    }

    void GuiMenu(float sw, float sh)
    {
        titlePulse += Time.deltaTime;
        sTitle.normal.textColor = Color.Lerp(new Color(0.45f, 0.95f, 1f),
            new Color(0.8f, 0.5f, 1f), 0.5f + 0.5f * Mathf.Sin(titlePulse * 1.4f));

        Panel(new Rect(sw / 2 - 320, sh / 2 - 200, 640, 420));
        GUI.Label(new Rect(sw / 2 - 300, sh / 2 - 186, 600, 80), "STARSHIP CRAFT", sTitle);
        // Accent rule under the title, then the one-line pitch.
        GUI.color = new Color(0.45f, 0.95f, 1f, 0.35f);
        GUI.DrawTexture(new Rect(sw / 2 - 120, sh / 2 - 108, 240, 1), Texture2D.whiteTexture);
        GUI.color = Color.white;
        sMed.fontSize = 20;
        GUI.Label(new Rect(sw / 2 - 300, sh / 2 - 100, 600, 60),
            "Build a block ship. Balance your engines. Fly the war.", sMed);
        sMed.fontSize = 24;
        HudSkin.Label.alignment = TextAnchor.LowerRight;
        GUI.Label(new Rect(sw / 2 - 300, sh / 2 + 184, 600, 24),
            "v" + Application.version + "  ·  story  ·  free flight", HudSkin.Label);
        HudSkin.Label.alignment = TextAnchor.UpperLeft;

        if (GUI.Button(new Rect(sw / 2 - 110, sh / 2 - 32, 220, 46), "STORY MODE", sBtn))
        { SFX.Ui(SFX.Id.Click); storyAct = Mathf.Clamp(StoryData.ActCount - 1, 0, 99); SnapStoryAct(); state = State.Story; }
        if (GUI.Button(new Rect(sw / 2 - 110, sh / 2 + 20, 220, 46), "FREE FLIGHT", sBtn))
        { SFX.Ui(SFX.Id.Click); if (Campaign.Instance != null) Campaign.Instance.Stop(); EnterBuild(true); }
        if (GUI.Button(new Rect(sw / 2 - 110, sh / 2 + 72, 220, 46), "SETTINGS", sBtn))
        { SFX.Ui(SFX.Id.Click); state = State.Settings; }
        // Phones and browsers close apps their own way.
        var last = new Rect(sw / 2 - 110, sh / 2 + 124, 220, 46);
        if (Web.Active)
        {
            if (Web.CanFullScreen && GUI.Button(last, Web.FullScreen ? "WINDOWED" : "FULL SCREEN", sBtn)) ToggleFullScreen();
        }
        else if (!TouchControls.Enabled && GUI.Button(last, "QUIT", sBtn))
        { SaveDesign(); Application.Quit(); }
    }

    // Progression reached a new level: say so, and what it put on sale.
    public void OnLevelUp(int level)
    {
        if (level <= 0) return;
        string unlocks = Progression.UnlocksAt(level);
        Announce("LEVEL " + level + (unlocks.Length > 0 ? "  —  " + unlocks + " UNLOCKED" : ""));
        SFX.Ui(SFX.Id.Confirm, 0.9f, 1.1f);
    }

    // ── Story mode: act on the left, its missions on the right ───────────────

    int storyAct;

    // Open on the act the player is actually up to.
    void SnapStoryAct()
    {
        int unlocked = Campaign.Unlocked;
        for (int a = StoryData.ActCount - 1; a >= 0; a--)
            if (StoryData.FirstIndexOfAct(a) <= unlocked) { storyAct = a; return; }
        storyAct = 0;
    }

    void GuiStory(float sw, float sh)
    {
        int unlocked = Campaign.Unlocked;
        Panel(new Rect(sw / 2 - 470, sh / 2 - 290, 940, 600));
        GUI.Label(new Rect(sw / 2 - 450, sh / 2 - 276, 900, 50), "THE RESONANT WAR", sTitle);

        sSmall.alignment = TextAnchor.UpperCenter;
        sSmall.normal.textColor = new Color(0.45f, 0.95f, 1f, 0.7f);
        GUI.Label(new Rect(sw / 2 - 450, sh / 2 - 212, 900, 24),
            $"{StoryData.MissionCount} missions · {StoryData.ActCount} acts · " +
            $"about {StoryData.TotalMinutes / 60} hours · progress {unlocked} / {StoryData.MissionCount}",
            sSmall);
        sSmall.normal.textColor = new Color(0.45f, 0.95f, 1f);
        sSmall.alignment = TextAnchor.UpperLeft;

        // Acts.
        float ay = sh / 2 - 172f;
        for (int a = 0; a < StoryData.ActCount; a++)
        {
            var act = StoryData.Acts[a];
            bool locked = StoryData.FirstIndexOfAct(a) > unlocked;
            var r = new Rect(sw / 2 - 450, ay, 300, 44);
            GUI.enabled = !locked;
            if (GUI.Button(r, (a == storyAct ? "► " : "   ") + Roman(a + 1) + "  " + act.name, sBtn))
            { SFX.Ui(SFX.Id.Click, 0.6f); storyAct = a; }
            GUI.enabled = true;
            if (locked)
            {
                sSmall.normal.textColor = new Color(1f, 0.6f, 0.3f, 0.8f);
                sSmall.fontSize = 12;
                GUI.Label(new Rect(r.xMax - 62, r.y + 1, 62, 20), "LOCKED", sSmall);
                sSmall.fontSize = 17;
                sSmall.normal.textColor = new Color(0.45f, 0.95f, 1f);
            }
            ay += 50f;
        }

        var chosen = StoryData.Acts[Mathf.Clamp(storyAct, 0, StoryData.ActCount - 1)];
        sSmall.normal.textColor = new Color(0.8f, 0.9f, 1f, 0.85f);
        GUI.Label(new Rect(sw / 2 - 450, ay + 8, 300, 90), chosen.tagline, sSmall);
        sSmall.normal.textColor = new Color(0.45f, 0.95f, 1f);

        // Missions of the chosen act.
        int baseIdx = StoryData.FirstIndexOfAct(storyAct);
        float my = sh / 2 - 172f;
        for (int i = 0; i < chosen.missions.Length; i++)
        {
            var m = chosen.missions[i];
            int idx = baseIdx + i;
            bool locked = idx > unlocked;
            bool done = idx < unlocked;

            GUI.enabled = !locked;
            var row = new Rect(sw / 2 - 120, my, 560, 40);
            if (GUI.Button(row, "", sBtn))
            {
                SFX.Ui(SFX.Id.Click);
                if (Campaign.Instance != null) Campaign.Instance.Select(idx);
                EnterBuild(true);
                return;
            }
            GUI.enabled = true;

            sSmall.normal.textColor = locked ? new Color(0.5f, 0.55f, 0.6f)
                                   : done ? new Color(0.4f, 1f, 0.6f)
                                          : new Color(0.55f, 0.95f, 1f);
            GUI.Label(new Rect(row.x + 12, row.y + 8, 90, 24), m.code, sSmall);
            GUI.Label(new Rect(row.x + 76, row.y + 8, 360, 24), m.title, sSmall);
            GUI.Label(new Rect(row.x + 452, row.y + 8, 100, 24),
                done ? "CLEARED" : locked ? "—" : m.minutes + " min", sSmall);
            sSmall.normal.textColor = new Color(0.45f, 0.95f, 1f);
            my += 46f;
        }

        // Brief for the next playable mission in this act.
        int nextIdx = Mathf.Clamp(unlocked, baseIdx, baseIdx + chosen.missions.Length - 1);
        var nextM = StoryData.At(nextIdx);
        if (nextM != null)
        {
            sSmall.normal.textColor = new Color(0.8f, 0.9f, 1f, 0.9f);
            GUI.Label(new Rect(sw / 2 - 108, my + 6, 560, 60), nextM.brief, sSmall);
            int rec = StoryData.RecommendedPower(nextIdx);
            int mine = blueprint != null ? blueprint.Power : 0;
            sSmall.normal.textColor = mine >= rec * 0.8f ? HudSkin.Good : HudSkin.Warn;
            GUI.Label(new Rect(sw / 2 - 108, my + 66, 560, 24),
                "Recommended power " + rec + "  (yours " + mine + ")   ·   reward " +
                Progression.MissionXp(nextM.minutes) + " xp, " + Progression.MissionCredits(nextM.minutes) + " cr",
                sSmall);
            sSmall.normal.textColor = new Color(0.45f, 0.95f, 1f);
        }

        // Finished the war: which ending you chose stays on the card.
        string ending = unlocked >= StoryData.MissionCount ? StoryData.EndingName(Campaign.HasFlag) : "";
        if (ending.Length > 0)
        {
            sSmall.normal.textColor = new Color(1f, 0.85f, 0.5f);
            GUI.Label(new Rect(sw / 2 - 108, my + 88, 560, 26), "ENDING — " + ending, sSmall);
            sSmall.normal.textColor = new Color(0.45f, 0.95f, 1f);
        }

        if (GUI.Button(new Rect(sw / 2 - 450, sh / 2 + 262, 190, 44), "BACK", sBtn))
        { SFX.Ui(SFX.Id.Click); state = State.Menu; }
        if (GUI.Button(new Rect(sw / 2 + 250, sh / 2 + 262, 190, 44), "RESET STORY", sBtn))
        { SFX.Ui(SFX.Id.Click, 0.6f); Campaign.ResetProgress(); storyAct = 0; }
    }

    static string Roman(int n)
    {
        switch (n)
        {
            case 1: return "I";
            case 2: return "II";
            case 3: return "III";
            case 4: return "IV";
            case 5: return "V";
            case 6: return "VI";
            default: return n.ToString();
        }
    }

    void GuiSettings(float sw, float sh)
    {
        Panel(new Rect(sw / 2 - 320, sh / 2 - 280, 640, 580));
        GUI.Label(new Rect(sw / 2 - 300, sh / 2 - 265, 600, 50), "SETTINGS", sTitle);

        float y = sh / 2 - 195;
        GameSettings.asteroidCount = SliderRow(sw, ref y, "Asteroids", GameSettings.asteroidCount, 0, 30);
        GameSettings.asteroidSpeed = SliderRowF(sw, ref y, "Asteroid speed", GameSettings.asteroidSpeed, 1f, 20f);
        GameSettings.enemyCount    = SliderRow(sw, ref y, "Enemy ships", GameSettings.enemyCount, 0, 8);
        GameSettings.allyCount     = SliderRow(sw, ref y, "Allied ships", GameSettings.allyCount, 0, 4);
        GameSettings.npcSkill      = SliderRowF(sw, ref y, "NPC speed / skill", GameSettings.npcSkill, 0.5f, 2f);
        GameSettings.mouseSens     = SliderRowF(sw, ref y, "Mouse sensitivity", GameSettings.mouseSens, 0.2f, 1.5f);
        GameSettings.volume        = SliderRowF(sw, ref y, "Sound volume", GameSettings.volume, 0f, 1f);
        GameSettings.invertY = GUI.Toggle(new Rect(sw / 2 - 20, y, 260, 26),
            GameSettings.invertY, "  Invert mouse Y");
        y += 36;

        y += 8;
        if (GUI.Button(new Rect(sw / 2 - 280, y, 170, 40), "EASY", sBtn))   GameSettings.ApplyEasy();
        if (GUI.Button(new Rect(sw / 2 - 85,  y, 170, 40), "NORMAL", sBtn)) GameSettings.ApplyNormal();
        if (GUI.Button(new Rect(sw / 2 + 110, y, 170, 40), "HARD", sBtn))   GameSettings.ApplyHard();

        if (GUI.Button(new Rect(sw / 2 - 280, y + 55, 170, 44), "BACK", sBtn))
        { SFX.Ui(SFX.Id.Click); Back(); }
        sSmall.normal.textColor = HudSkin.Dim;
        GUI.Label(new Rect(sw / 2 - 90, y + 62, 200, 30),
            "Level " + Progression.Level + "  ·  " + Progression.Credits + " cr", sSmall);
        sSmall.normal.textColor = HudSkin.Cyan;
        // Not from the pause menu: it would strip parts off a ship in use.
        if (!paused && GUI.Button(new Rect(sw / 2 + 90, y + 55, 190, 44), "RESET PROFILE", sBtn))
        {
            SFX.Ui(SFX.Id.Click, 0.6f);
            Progression.Reset();
            // The live design can't keep parts a level-1 profile hasn't earned.
            Progression.Sanitize(blueprint);
            if (blueprint.Count(BlockType.Thruster) == 0) blueprint = DefaultPlayerBlueprint();
        }
    }

    int SliderRow(float sw, ref float y, string label, int val, int min, int max)
        => Mathf.RoundToInt(SliderRowF(sw, ref y, label, val, min, max));

    float SliderRowF(float sw, ref float y, string label, float val, float min, float max)
    {
        GUI.Label(new Rect(sw / 2 - 280, y, 240, 26), label, sSmall);
        float v = GUI.HorizontalSlider(new Rect(sw / 2 - 20, y + 7, 240, 20), val, min, max);
        GUI.Label(new Rect(sw / 2 + 235, y, 60, 26), v.ToString("0.#"), sSmall);
        y += 42;
        return v;
    }

    void GuiBuild(float sw, float sh)
    {
        // Phones have their own controls and a short screen: no help block.
        bool compact = TouchControls.Enabled;
        Panel(new Rect(10, 10, 370, compact ? 330 : 436));
        GUI.Label(new Rect(22, 14, 200, 22), "SHIPYARD", HudSkin.Heading);
        HudSkin.Label.alignment = TextAnchor.UpperRight;
        GUI.Label(new Rect(22, 14, 344, 22), bWallet, HudSkin.Label);
        HudSkin.Label.alignment = TextAnchor.UpperLeft;
        string[] names =
        {
            "1  Hull", "2  Thruster", "3  RCS jets", "4  Gun", "5  Armor",
            "6  Cannon", "7  Shield", "8  Reactor",
        };
        string[] descs =
        {
            "Structure. Mk II: lighter alloy, 2 hits. Mk III: lattice alloy, 3 hits.",
            "Pushes forward from where it sits; big ships need banks of them. Mk II 1.8×, Mk III 2.8× + BLINK (C).",
            "Turning jets; every pod turns you faster, more so far from the centre of mass. Mk III adds FLIP (Z).",
            "Forward cannon; more guns, faster combined fire. Mk III holds a CHARGED shot (hold RMB).",
            "Plating that soaks 3 / 5 / 8 hits. Mk III detonates when it breaks. Raise ARMOR MODE (F) to tank.",
            "Slow heavy mount: one bolt worth 2 / 3 / 4 hits every second or two, alongside your guns.",
            "Projects a bubble that soaks 3 / 5 / 8 hits before your hull does, recharging when left alone.",
            "More turbo pool (+15 / 30 / 50 s) and +12 / 25 / 40 % thrust for every engine aboard. Heavy.",
        };
        BlockType[] types =
        {
            BlockType.Hull, BlockType.Thruster, BlockType.Steering, BlockType.Gun, BlockType.Armor,
            BlockType.Cannon, BlockType.Shield, BlockType.Reactor,
        };
        int selIdx = 0;
        for (int i = 0; i < types.Length; i++)
        {
            bool sel = builder != null && builder.Selected.type == types[i];
            if (sel) selIdx = i;
            int best = Progression.BestMk(types[i]);
            var row = new Rect(22, 42 + i * 24, 344, 24);
            string tail;
            if (best == 0)
                tail = "locked · Lv " + Progression.LevelOf(types[i], 1);
            else if (sel)
            {
                int cost = Progression.CostOf(builder.Selected);
                tail = ShipBlueprint.MarkName(builder.Selected.mk) + (cost > 0 ? " · " + cost + " cr" : " · free");
            }
            else tail = "";
            sSmall.normal.textColor = best == 0 ? new Color(0.45f, 0.95f, 1f, 0.35f)
                                    : sel ? Color.white : new Color(0.45f, 0.95f, 1f, 0.75f);
            GUI.Label(row, (sel ? "► " : "   ") + names[i], sSmall);
            HudSkin.Label.alignment = TextAnchor.UpperRight;
            HudSkin.Label.normal.textColor = best == 0 ? new Color(0.45f, 0.95f, 1f, 0.35f)
                                           : sel ? HudSkin.Amber : HudSkin.Dim;
            GUI.Label(row, tail, HudSkin.Label);
            HudSkin.Label.normal.textColor = HudSkin.Dim;
            HudSkin.Label.alignment = TextAnchor.UpperLeft;
            // Rows are tappable/clickable too (again on the selected row = tier step).
            if (builder != null && GUI.Button(row, "", GUIStyle.none))
            { SFX.Ui(SFX.Id.Click, 0.5f); builder.SelectFromUi(types[i]); }
        }
        sSmall.normal.textColor = new Color(0.8f, 0.9f, 1f, 0.9f);
        GUI.Label(new Rect(22, 238, 344, 90), descs[selIdx], sSmall);
        sSmall.normal.textColor = new Color(0.45f, 0.95f, 1f);
        if (!compact)
            GUI.Label(new Rect(22, 326, 350, 116),
                "Same number / Tab — next tier\nLMB place  ·  RMB remove (refunds)\nWASD orbit  ·  Scroll zoom  ·  Esc menu\nC — copy ship code  ·  V — paste\nMk I is free; levels unlock the rest", sSmall);

        if (toastT > 0f)
        {
            sMed.normal.textColor = new Color(0.4f, 1f, 0.7f, Mathf.Clamp01(toastT));
            GUI.Label(new Rect(sw / 2 - 300, sh - 140, 600, 34), builderToast, sMed);
            sMed.normal.textColor = Color.white;
        }

        // Engineering readout: live stats + a balance verdict, so builders can
        // see what the physics will do before they launch. The numbers are
        // recomputed in Update only when the blueprint's Version changes.
        Panel(new Rect(sw - 340, 10, 330, 150));
        GUI.Label(new Rect(sw - 328, 14, 310, 22), "ENGINEERING", HudSkin.Heading);
        StatRow(sw - 328, 38, 306, "MASS", bMass);
        StatRow(sw - 328, 62, 306, "ACCEL", bAccel);
        StatRow(sw - 328, 86, 306, "TURN · TURBO", bTurn);
        if (bHasThrust)
        {
            sSmall.normal.textColor = bBalanced ? HudSkin.Good : HudSkin.Warn;
            GUI.Label(new Rect(sw - 328, 112, 310, 44), bBalanced
                ? "Thrust balanced — flies straight"
                : "Thrust off-centre — ship will veer (align the markers)", sSmall);
            sSmall.normal.textColor = HudSkin.Cyan;
        }

        // Guild contract board (Free Flight only): three jobs, take one and
        // launch. A running contract shows here with an ABANDON button.
        var camp = Campaign.Instance;
        bool story = camp != null && camp.Active && !camp.IsContract;
        if (!story)
        {
            float rowStep = compact ? 46f : 56f; // phones: fit above the bottom panel
            Panel(new Rect(sw - 340, 170, 330, compact ? 182 : 212));
            GUI.Label(new Rect(sw - 328, 174, 310, 22), "GUILD CONTRACTS", HudSkin.Heading);
            if (camp != null && camp.Active && camp.IsContract)
            {
                sSmall.normal.textColor = HudSkin.Amber;
                GUI.Label(new Rect(sw - 328, 198, 310, 48), "ACTIVE:  " + camp.Current.title, sSmall);
                sSmall.normal.textColor = HudSkin.Cyan;
                GUI.Label(new Rect(sw - 328, 246, 310, 60), camp.Current.brief, HudSkin.Label);
                float ay = compact ? 306f : 326f;
                if (GUI.Button(new Rect(sw - 328, ay, 150, 36), "ABANDON", sBtn))
                { SFX.Ui(SFX.Id.Click, 0.6f); Contracts.Replace(camp.Current, Progression.Level); camp.Stop(); }
                GUI.Label(new Rect(sw - 170, ay + 6f, 150, 24), "Enter — launch", HudSkin.Label);
            }
            else
            {
                float ry = 198;
                for (int i = 0; i < Contracts.Board.Count && i < Contracts.Slots; i++)
                {
                    var c = Contracts.Board[i];
                    sSmall.normal.textColor = Color.white;
                    sSmall.fontSize = 14; // the longest place names still fit on one line
                    GUI.Label(new Rect(sw - 328, ry + 2, 312, 24), c.title, sSmall);
                    sSmall.fontSize = 17;
                    GUI.Label(new Rect(sw - 328, ry + 21, 230, 26),
                        (Progression.MissionCredits(c.minutes) + c.bonusCredits) + " cr  ·  " +
                        Progression.MissionXp(c.minutes) + " xp  ·  ~" + c.minutes + " min", HudSkin.Label);
                    sSmall.normal.textColor = HudSkin.Cyan;
                    if (camp != null && GUI.Button(new Rect(sw - 96, ry + 21, 80, compact ? 24 : 30), "TAKE", sBtn))
                    { SFX.Ui(SFX.Id.Confirm, 0.7f); camp.StartContract(c); buildStatsVersion = -1; }
                    ry += rowStep;
                }
            }
        }

        Panel(new Rect(10, sh - 120, 560, 110));
        GUI.Label(new Rect(22, sh - 112, 540, 26), bBlocks, sSmall);
        sSmall.normal.textColor = bRecOk ? HudSkin.Good : HudSkin.Warn;
        GUI.Label(new Rect(22, sh - 88, 540, 26), bPower, sSmall);
        sSmall.normal.textColor = new Color(0.45f, 0.95f, 1f);
        sSmall.normal.textColor = ReadyToLaunch() ? new Color(0.4f, 1f, 0.6f) : new Color(1f, 0.6f, 0.3f);
        GUI.Label(new Rect(22, sh - 60, 540, 26),
            ReadyToLaunch() ? "Press ENTER to launch" : launchBlock, sSmall);
        sSmall.normal.textColor = new Color(0.45f, 0.95f, 1f);
        GUI.Label(new Rect(22, sh - 36, 540, 24),
            "Tip: keep thrust symmetric around the center of mass", sSmall);

        GUI.enabled = ReadyToLaunch();
        if (GUI.Button(new Rect(sw - 200, sh - 80, 186, 56), "LAUNCH ►", sBtn))
        { SFX.Ui(SFX.Id.Click); Launch(); }
        GUI.enabled = true;
    }

    void GuiPlaying(float sw, float sh)
    {
        if (mapView) { GuiMap(sw, sh); return; }

        // Vignette under everything: a quiet frame normally, red when hit,
        // deeper and cooler under turbo. dmgT/TurboActive are read only.
        {
            bool turbo = PlayerShip != null && PlayerShip.TurboActive;
            float hurt = Mathf.Clamp01(dmgT / 0.6f);
            Color v = Color.Lerp(new Color(0f, 0.01f, 0.03f, turbo ? 0.62f : 0.42f),
                                 new Color(0.6f, 0.02f, 0.02f, 0.7f), hurt);
            GUI.color = v;
            GUI.DrawTexture(new Rect(0f, 0f, sw, sh), HudSkin.Vignette);
            GUI.color = Color.white;
        }

        bool inWorld = currentPlanet != null && hudAlt.Length > 0;
        Panel(new Rect(10, 10, 250, inWorld ? 214 : 190));
        GUI.Label(new Rect(22, 14, 230, 22), "FLIGHT", HudSkin.Heading);
        StatRow(22, 36, 226, "SCORE", hudScore);
        StatRow(22, 60, 226, "TIME", hudTime);
        StatRow(22, 84, 226, "BLOCKS", hudBlocks);
        StatRow(22, 108, 226, "SPEED", hudSpeed);
        float py = 132;
        if (inWorld) { StatRow(22, 132, 226, "ALT", hudAlt); py = 156; }
        StatRow(22, py, 226, "LEVEL", hudLevel);
        StatRow(22, py + 24, 226, "CREDITS", hudCredits);
        if (PlayerShip != null && (PlayerShip.Anchored || PlayerShip.ArmorMode))
        {
            // Mode chips sit beside the panel, clear of the objective card below it.
            float chipX = 272;
            if (PlayerShip.Anchored) Chip(ref chipX, 16, "ANCHORED  G", HudSkin.Amber);
            if (PlayerShip.ArmorMode) Chip(ref chipX, 16, "ARMOR UP  F", HudSkin.Good);
        }

        Panel(new Rect(sw - 250, 10, 240, 88));
        GUI.Label(new Rect(sw - 238, 14, 220, 22), "CONTACTS", HudSkin.Heading);
        HudSkin.Value.normal.textColor = new Color(1f, 0.45f, 0.4f);
        StatRow(sw - 238, 36, 216, "HOSTILES", hudHostiles);
        HudSkin.Value.normal.textColor = HudSkin.Good;
        StatRow(sw - 238, 60, 216, "ALLIES", hudAllies);
        HudSkin.Value.normal.textColor = Color.white;

        // Kill streak: multiplier and the time left to extend it.
        if (streakT > 0f && streak >= 2)
        {
            const float sy = 106f;
            var st = HudSkin.Value;
            st.alignment = TextAnchor.UpperRight;
            st.normal.textColor = HudSkin.Amber;
            GUI.Label(new Rect(sw - 250, sy, 228, 24), hudStreak, st);
            st.normal.textColor = Color.white;
            st.alignment = TextAnchor.UpperLeft;
            HudSkin.DrawBar(new Rect(sw - 250, sy + 26f, 240, 8f), streakT / StreakWindow, HudSkin.Amber);
        }

        // Crosshair: a thin ring with four ticks, faded so the world shows through.
        float cx = sw / 2f, cy = sh / 2f;
        GUI.color = new Color(0.45f, 0.95f, 1f, 0.75f);
        GUI.DrawTexture(new Rect(cx - 16, cy - 16, 32, 32), HudSkin.Ring);
        GUI.DrawTexture(new Rect(cx - 24, cy - 1, 7, 2), Texture2D.whiteTexture);
        GUI.DrawTexture(new Rect(cx + 17, cy - 1, 7, 2), Texture2D.whiteTexture);
        GUI.DrawTexture(new Rect(cx - 1, cy - 24, 2, 7), Texture2D.whiteTexture);
        GUI.DrawTexture(new Rect(cx - 1, cy + 17, 2, 7), Texture2D.whiteTexture);
        GUI.color = new Color(1f, 1f, 1f, 0.9f);
        GUI.DrawTexture(new Rect(cx - 1.5f, cy - 1.5f, 3, 3), HudSkin.Dot);
        GUI.color = Color.white;

        // Salvage pickup: one fading line under the crosshair.
        if (pickupT > 0f)
        {
            var st = HudSkin.Value;
            st.alignment = TextAnchor.UpperCenter;
            st.normal.textColor = new Color(1f, 0.72f, 0.25f, Mathf.Clamp01(pickupT));
            GUI.Label(new Rect(cx - 200, cy + 42, 400, 24), pickupText, st);
            st.normal.textColor = Color.white;
            st.alignment = TextAnchor.UpperLeft;
        }

        // Hit marker: an X flare on the crosshair when your shot lands.
        if (hitMarkT > 0f)
        {
            var m = GUI.matrix;
            GUIUtility.RotateAroundPivot(45f, new Vector2(cx, cy));
            // Breaking something flares wider and brighter than a plain hit.
            float big = Mathf.Clamp01((hitMarkT - HitMark) / (HitMarkBig - HitMark));
            float len = 10f + 10f * big, gap = 6f + 5f * big;
            GUI.color = Color.Lerp(new Color(1f, 0.55f, 0.3f, Mathf.Clamp01(hitMarkT / HitMark)),
                                   new Color(1f, 0.95f, 0.7f, 1f), big);
            GUI.DrawTexture(new Rect(cx - gap - len, cy - 1.5f, len, 3), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(cx + gap, cy - 1.5f, len, 3), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(cx - 1.5f, cy - gap - len, 3, len), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(cx - 1.5f, cy + gap, 3, len), Texture2D.whiteTexture);
            GUI.matrix = m;
            GUI.color = Color.white;
        }

        // Damage direction: a red bar orbiting the crosshair, pointing at
        // whoever just hit you.
        if (dmgT > 0f && PlayerShip != null)
        {
            Vector3 local = cam.transform.InverseTransformDirection(dmgDir);
            float aDeg = Mathf.Atan2(local.x, local.y) * Mathf.Rad2Deg;
            var m = GUI.matrix;
            GUIUtility.RotateAroundPivot(aDeg, new Vector2(cx, cy));
            GUI.color = new Color(1f, 0.3f, 0.25f, Mathf.Clamp01(dmgT / 1.2f));
            GUI.DrawTexture(new Rect(cx - 16, cy - 92, 32, 7), Texture2D.whiteTexture);
            GUI.matrix = m;
            GUI.color = Color.white;
        }

        DrawLeadReticle(sw, sh);

        DrawTurboBar(sw, sh);
        DrawAbilityBar(sw, sh);
        if (Carrier.Instance != null && Carrier.Instance.CanRefit(PlayerShip))
        {
            if (GUI.Button(new Rect(sw / 2 - 160, sh / 2 + 60, 320, 44),
                TouchControls.Enabled ? "REFIT AT THE HANGAR" : "E  —  REFIT AT THE HANGAR", sBtn))
            { SFX.Ui(SFX.Id.Click); EnterBuild(false); }
        }

        if (Campaign.Instance != null)
            Campaign.Instance.DrawHud(sw, sh, sSmall, sMed, Panel, uiScale, cam);

        DrawRadar(sw, sh);
        DrawHelp(sh);
        if (PlayerStranded) GuiStranded(sw, sh);
        if (Web.NeedsClick)
        {
            Panel(new Rect(sw / 2 - 150, sh / 2 + 70, 300, 44));
            GUI.Label(new Rect(sw / 2 - 150, sh / 2 + 70, 300, 44), "CLICK TO STEER", sMed);
        }
    }

    // Lead reticle: for the nearest hostile roughly ahead, mark where a bolt
    // fired NOW would meet them — put the crosshair on the diamond, not the ship.
    void DrawLeadReticle(float sw, float sh)
    {
        if (PlayerShip == null || PlayerShip.Body == null) return;
        Vector3 myPos = PlayerShip.transform.position;
        Vector3 myVel = PlayerShip.Body.isKinematic ? Vector3.zero : PlayerShip.Body.velocity;

        Ship best = null;
        float bestAngle = 32f;
        foreach (var s in Ships)
        {
            if (s == null || s.faction != Faction.Enemy || s.Body == null) continue;
            Vector3 to = s.transform.position - myPos;
            if (to.sqrMagnitude > 300f * 300f) continue;
            float ang = Vector3.Angle(PlayerShip.transform.forward, to);
            if (ang < bestAngle) { bestAngle = ang; best = s; }
        }
        if (best == null) return;

        Vector3 relPos = best.transform.position - myPos;
        Vector3 relVel = (best.Body.isKinematic ? Vector3.zero : best.Body.velocity) - myVel;
        float t;
        if (!Targeting.Lead(relPos, relVel, 90f, out t) || t > 5f) return;

        Vector3 aim = best.transform.position + relVel * t;
        Vector3 sp = cam.WorldToScreenPoint(aim);
        if (sp.z < 0f) return;
        float x = sp.x / uiScale, y = sh - sp.y / uiScale;

        var m = GUI.matrix;
        GUIUtility.RotateAroundPivot(45f, new Vector2(x, y));
        GUI.color = new Color(1f, 0.4f, 0.3f, 0.9f);
        GUI.DrawTexture(new Rect(x - 9, y - 9, 18, 2), Texture2D.whiteTexture);
        GUI.DrawTexture(new Rect(x - 9, y + 7, 18, 2), Texture2D.whiteTexture);
        GUI.DrawTexture(new Rect(x - 9, y - 9, 2, 18), Texture2D.whiteTexture);
        GUI.DrawTexture(new Rect(x + 7, y - 9, 2, 18), Texture2D.whiteTexture);
        GUI.matrix = m;
        GUI.color = Color.white;
    }

    // A small rounded status chip (mode indicators under the flight panel).
    void Chip(ref float x, float y, string text, Color col)
    {
        float w = 150f, h = 26f;
        GUI.color = new Color(col.r, col.g, col.b, 0.18f);
        GUI.DrawTexture(new Rect(x, y, w, h), HudSkin.Bar, ScaleMode.StretchToFill, true, 0f,
                        GUI.color, Vector4.zero, Vector4.one * 6f);
        GUI.color = Color.white;
        var st = HudSkin.Value;
        st.alignment = TextAnchor.MiddleCenter;
        st.normal.textColor = col;
        GUI.Label(new Rect(x, y, w, h), text, st);
        st.normal.textColor = Color.white;
        st.alignment = TextAnchor.UpperLeft;
        x += w + 8f;
    }

    // Turbo heat pool — drained by turbo, refilled while cruising.
    void DrawTurboBar(float sw, float sh)
    {
        if (PlayerShip == null) return;
        float w = 220f, h = 12f, x = sw / 2f - w / 2f, y = sh - 36f;
        float f = PlayerShip.Heat01;
        Color fill = PlayerShip.TurboActive ? new Color(1f, 0.55f, 0.15f)
                   : Color.Lerp(new Color(1f, 0.4f, 0.3f), new Color(0.35f, 0.9f, 1f), f);
        HudSkin.DrawBar(new Rect(x, y, w, h), f, fill);
        var st = HudSkin.Label;
        st.alignment = TextAnchor.UpperCenter;
        st.normal.textColor = PlayerShip.TurboActive ? fill : HudSkin.Dim;
        GUI.Label(new Rect(x, y - 24, w, 22), PlayerShip.TurboActive ? "TURBO" : "TURBO  T", st);
        // Shield pool, when a projector is aboard: left of the turbo bar.
        if (PlayerShip.ShieldMax > 0f)
        {
            float sw2 = 120f, sx = x - sw2 - 16f;
            float sf = PlayerShip.Shield01;
            Color sc = Color.Lerp(new Color(1f, 0.5f, 0.3f), new Color(0.5f, 0.85f, 1f), sf);
            HudSkin.DrawBar(new Rect(sx, y, sw2, h), sf, sc);
            st.normal.textColor = HudSkin.Dim;
            GUI.Label(new Rect(sx, y - 24, sw2, 22), "SHIELD", st);
        }
        st.normal.textColor = HudSkin.Dim;
        st.alignment = TextAnchor.UpperLeft;
    }

    // Mk III readiness: only shows the abilities this hull actually carries,
    // so a Mk I ship's HUD stays exactly as clean as it was.
    void DrawAbilityBar(float sw, float sh)
    {
        var ship = PlayerShip;
        if (ship == null) return;
        if (!ship.HasBlink && !ship.HasFlip && !ship.HasCharge) return;

        float x = sw / 2f + 128f, y = sh - 34f;
        if (ship.HasBlink) { AbilityPip(ref x, y, "C", ship.BlinkReady01, new Color(0.78f, 0.45f, 1f)); }
        if (ship.HasFlip)  { AbilityPip(ref x, y, "Z", ship.FlipReady01, new Color(1f, 0.72f, 0.25f)); }
        if (ship.HasCharge)
        {
            float c = ship.Charge01;
            AbilityPip(ref x, y, "V", c, c >= 1f ? Color.white : new Color(1f, 0.55f, 0.2f));
        }
    }

    void AbilityPip(ref float x, float y, string key, float fill, Color col)
    {
        const float w = 38f, h = 12f;
        HudSkin.DrawBar(new Rect(x, y, w, h), fill, fill >= 1f ? col : col * 0.5f);
        var st = HudSkin.Value;
        st.alignment = TextAnchor.UpperCenter;
        st.normal.textColor = fill >= 1f ? col : HudSkin.Dim;
        GUI.Label(new Rect(x, y - 23f, w, 20f), key, st);
        st.normal.textColor = Color.white;
        st.alignment = TextAnchor.UpperLeft;
        x += w + 8f;
    }

    // ── Radar ────────────────────────────────────────────────────────────────
    // Top of the radar = the direction your nose points. Blips at the rim are
    // out of range — fly toward them.

    void DrawRadar(float sw, float sh)
    {
        if (PlayerShip == null) return;
        const float R = 112f, range = 260f;
        // On touch the right corner belongs to the fire and ability buttons.
        Vector2 c = new Vector2(TouchControls.Enabled ? 142f : sw - 142f, sh - 142f);

        radarRect = new Rect(c.x - R - 10, c.y - R - 10, (R + 10) * 2, (R + 10) * 2);
        GUI.DrawTexture(radarRect, radarTex);
        if (!TouchControls.Enabled && Event.current.type == EventType.MouseDown && // touch has a MAP button
            radarRect.Contains(Event.current.mousePosition)) ToggleMap();

        // Sweep: one rotated line with a faint trailing wedge. Time is read,
        // never written, so this stays a pure draw.
        {
            float ang = Mathf.Repeat(Time.time * 110f, 360f);
            var m = GUI.matrix;
            for (int i = 3; i >= 0; i--)
            {
                GUI.matrix = m;
                GUIUtility.RotateAroundPivot(ang - i * 7f, c);
                GUI.color = new Color(0.45f, 0.95f, 1f, i == 0 ? 0.55f : 0.08f);
                GUI.DrawTexture(new Rect(c.x - 1f, c.y - R * 0.94f, 2f, R * 0.94f), Texture2D.whiteTexture);
            }
            GUI.matrix = m;
            GUI.color = Color.white;
        }

        foreach (var s in Ships)
        {
            if (s == null || s == PlayerShip) continue;
            Color col = s.faction == Faction.Enemy
                ? new Color(1f, 0.3f, 0.25f) : new Color(0.35f, 1f, 0.55f);
            Blip(c, RadarPoint(s.transform.position, range, R, out bool far), col, far ? 7f : 9f, far ? 0.55f : 1f);
        }
        foreach (var a in asteroids)
        {
            if (a == null) continue;
            Vector2 p = RadarPoint(a.transform.position, range, R, out bool far);
            if (!far) Blip(c, p, new Color(0.75f, 0.7f, 0.6f), 4f, 0.6f);
        }
        foreach (var pod in Salvage.Live) // amber: salvage worth flying through
        {
            if (pod == null) continue;
            Vector2 p = RadarPoint(pod.transform.position, range, R, out bool far);
            if (!far) Blip(c, p, new Color(1f, 0.72f, 0.25f), 5f, 0.95f);
        }

        // Nav blips (space only): every planet plus the carrier — rim-pinned
        // when far, so they double as compass needles. Inside a surface scene
        // the sky is the only exit, so there is nothing to point at.
        if (currentPlanet == null)
        {
            foreach (var def in planetDefs)
            {
                Vector2 sp = RadarPoint(def.spacePos, range, R, out bool srcFar);
                Blip(c, sp, def.radarColor, 13f, srcFar ? 0.85f : 1f);
            }
            foreach (var poi in pois) // faint gray: asteroid fields, the wreck
            {
                Vector2 pp = RadarPoint(poi.pos, range, R, out bool poiFar);
                Blip(c, pp, new Color(0.7f, 0.75f, 0.8f), poiFar ? 6f : 8f, 0.5f);
            }
            if (Carrier.Instance != null)
            {
                Vector2 cp = RadarPoint(Carrier.Instance.transform.position, range, R, out bool carFar);
                Blip(c, cp, new Color(0.3f, 0.9f, 1f), carFar ? 8f : 11f, 0.95f);
            }
        }

        // Towns: warm squares, the capital larger and always on the rim.
        if (surface != null)
            foreach (var t in surface.Towns)
            {
                bool capital = t == surface.Capital;
                Vector2 tp = RadarPoint(t.transform.position, range, R, out bool townFar);
                if (!townFar || capital)
                    Blip(c, tp, new Color(1f, 0.85f, 0.55f), capital ? 11f : 8f, townFar ? 0.6f : 0.9f);
            }

        // Objective marker: the campaign's current waypoint, rim-pinned when far.
        if (Campaign.Instance != null)
        {
            Vector3 objPos;
            if (Campaign.Instance.RadarMarker(out objPos))
            {
                bool objFar;
                Vector2 op = RadarPoint(objPos, range, R, out objFar);
                Blip(c, op, new Color(0.4f, 1f, 0.7f), objFar ? 9f : 12f, 1f);
            }
        }

        // Player marker + forward tick.
        Blip(c, Vector2.zero, new Color(0.45f, 0.95f, 1f), 9f, 1f);
        Blip(c, new Vector2(0f, -13f), new Color(0.45f, 0.95f, 1f), 4f, 0.8f);

        // Nav readout (built in RefreshHudText): nearest destination in
        // space, escape altitude in-world.
        sSmall.alignment = TextAnchor.UpperCenter;
        sSmall.normal.textColor = new Color(0.45f, 0.95f, 1f, 0.9f);
        GUI.Label(new Rect(c.x - 130, c.y - R - 38, 260, 26), hudNav, sSmall);
        sSmall.normal.textColor = new Color(0.45f, 0.95f, 1f, 0.6f);
        if (!TouchControls.Enabled) GUI.Label(new Rect(c.x - 80, c.y + R - 40, 160, 26), "M — map", sSmall);
        sSmall.normal.textColor = new Color(0.45f, 0.95f, 1f);
        sSmall.alignment = TextAnchor.UpperLeft;
    }

    Vector2 RadarPoint(Vector3 world, float range, float radius, out bool clamped)
    {
        Vector3 local = PlayerShip.transform.InverseTransformPoint(world);
        Vector2 p = new Vector2(local.x, local.z) / range;
        clamped = p.magnitude > 1f;
        if (clamped) p = p.normalized;
        return new Vector2(p.x, -p.y) * radius;
    }

    static void Blip(Vector2 center, Vector2 offset, Color col, float size, float alpha)
    {
        GUI.color = new Color(col.r, col.g, col.b, alpha);
        GUI.DrawTexture(new Rect(center.x + offset.x - size / 2f,
                                 center.y + offset.y - size / 2f, size, size),
                        Texture2D.whiteTexture);
        GUI.color = Color.white;
    }

    Texture2D MakeRadarTex(int s)
    {
        var tx = new Texture2D(s, s, TextureFormat.RGBA32, false);
        float half = (s - 1) * 0.5f;
        for (int y = 0; y < s; y++)
            for (int x = 0; x < s; x++)
            {
                float d = Vector2.Distance(new Vector2(x, y), new Vector2(half, half)) / half;
                Color col = Color.clear;
                if (d <= 1f)
                {
                    col = new Color(0.02f, 0.07f, 0.11f, 0.8f);
                    bool cross = Mathf.Abs(x - half) < 0.7f || Mathf.Abs(y - half) < 0.7f;
                    bool ring  = Mathf.Abs(d - 0.5f) < 0.012f;
                    if (d > 0.94f)          col = new Color(0.45f, 0.95f, 1f, 0.85f);
                    else if (cross || ring) col = new Color(0.45f, 0.95f, 1f, 0.16f);
                }
                tx.SetPixel(x, y, col);
            }
        tx.Apply();
        return tx;
    }

    // ── System map overlay ───────────────────────────────────────────────────
    // The world is its own map: the camera orbits the real scene from afar,
    // and these labels pin names onto the actual bodies.

    void GuiMap(float sw, float sh)
    {
        Panel(new Rect(10, 10, 360, 66));
        GUI.Label(new Rect(22, 16, 340, 26), "SYSTEM MAP", sSmall);
        GUI.Label(new Rect(22, 40, 340, 26), "Drag — orbit · Scroll — zoom · M — close", sSmall);

        if (currentPlanet == null)
        {
            foreach (var def in planetDefs)
                MapLabel(def.spacePos, def.name, def.radarColor);
            foreach (var poi in pois)
                MapLabel(poi.pos, poi.name, new Color(0.7f, 0.75f, 0.8f));
            if (Carrier.Instance != null)
                MapLabel(Carrier.Instance.transform.position, "CARRIER", new Color(0.3f, 0.9f, 1f));
        }
        else if (surface != null)
        {
            foreach (var t in surface.Towns)
                MapLabel(t.transform.position + Vector3.up * Settlement.Roof, t.Name, currentPlanet.radarColor);
        }
        if (PlayerShip != null)
            MapLabel(PlayerShip.transform.position, "YOU", Color.white, -32f); // above, clear of the place you're at
    }

    void MapLabel(Vector3 world, string label, Color col, float drop = 10f)
    {
        Vector3 sp = cam.WorldToScreenPoint(world);
        if (sp.z < 0f) return;
        float x = sp.x / uiScale;
        float y = (Screen.height - sp.y) / uiScale;
        Blip(new Vector2(x, y), Vector2.zero, col, 11f, 1f);
        sSmall.alignment = TextAnchor.UpperCenter;
        sSmall.normal.textColor = col;
        GUI.Label(new Rect(x - 90, y + drop, 180, 24), label, sSmall);
        sSmall.normal.textColor = new Color(0.45f, 0.95f, 1f);
        sSmall.alignment = TextAnchor.UpperLeft;
    }

    // ── Help overlay ─────────────────────────────────────────────────────────

    void DrawHelp(float sh)
    {
        if (TouchControls.Enabled) return; // it lists keys
        Panel(new Rect(10, sh - 42, 220, 32));
        GUI.Label(new Rect(22, sh - 37, 210, 26),
            showHelp ? "H  —  hide controls" : "H  —  show controls", sSmall);

        if (!showHelp) return;
        Panel(new Rect(10, sh - 618, 320, 568));
        GUI.Label(new Rect(22, sh - 608, 300, 552),
            "W / S — throttle\n" +
            "Mouse or A / D — turn\n" +
            "Q / E — roll\n" +
            "Shift — boost      X — brake\n" +
            "T — turbo (drains the heat bar;\n" +
            "     better engines last longer)\n" +
            "G — anchor: lock dead still\n" +
            "F — armor mode: plating soaks\n" +
            "     all hits until it breaks\n" +
            "Space / LMB — fire\n" +
            "RMB / V — hold: charged shot\n" +
            "     (needs a Gun Mk III)\n" +
            "C — blink jump (Thruster Mk III)\n" +
            "Z — 180 flip (RCS Mk III)\n" +
            "1 / 2 / 3 — chase / rear / free cam\n" +
            "M — 3D system map\n" +
            "Esc — pause menu: every screen\n" +
            "Tab — hail a nearby ship or post\n" +
            "Y / N — answer when asked\n" +
            "Amber pods — fly through: repairs\n" +
            "     a lost block, or pays credits\n\n" +
            "Radar: top = your nose. Rim blips =\n" +
            "far away. Colored dots = planets,\n" +
            "cyan = carrier, gray = rock fields.\n" +
            "Fly into a planet's cloud shell to\n" +
            "enter its world; climb back above\n" +
            "the clouds to leave. Surfaces loop\n" +
            "around. Land at under 14 m/s.", sSmall);
    }

    void GuiStranded(float sw, float sh)
    {
        Panel(new Rect(sw / 2 - 330, sh - 250, 660, 182));
        sMed.fontSize = 20;
        sMed.normal.textColor = new Color(1f, 0.55f, 0.25f);
        GUI.Label(new Rect(sw / 2 - 320, sh - 242, 640, 40), "STRANDED — ALL ENGINES DESTROYED", sMed);
        sMed.normal.textColor = Color.white;
        GUI.Label(new Rect(sw / 2 - 320, sh - 204, 640, 76),
            "You can't die out here. Guns and RCS still answer — fight on, or respawn: " +
            "the core gets towed back to the shipyard and your score carries over.", sMed);
        sMed.fontSize = 24;
        if (GUI.Button(new Rect(sw / 2 - 105, sh - 122, 210, 44), "RESPAWN  (R)", sBtn))
        { SFX.Ui(SFX.Id.Click); EnterBuild(false); }
    }
}
