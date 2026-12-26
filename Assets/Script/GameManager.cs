using System.Collections.Generic;
using UnityEngine;

// Single entry point. Drop this on one empty GameObject in an empty scene.
// Flow: Menu → (Settings / Story) → Build → Playing → Build again. Esc (or the
// MENU button) opens the pause menu in Build and Playing, which leads anywhere.
public class GameManager : MonoBehaviour
{
    public static GameManager Instance { get; private set; }

    enum State { Menu, Settings, Story, Build, Playing, Crew }
    State state = State.Menu;

    // Hard rule: the player never dies. With every engine gone the ship is
    // stranded — respawn on offer (score carries), but guns/RCS still work.
    public bool PlayerStranded => PlayerShip != null && PlayerShip.ThrusterCount == 0;

    // World population, driven by GameSettings.
    const float AsteroidSpawnRadius = 120f;
    const float NPCSpawnRadius      = 160f;
    const float RaiderRadius        = 280f; // free flight: seen coming
    const float QuietStart          = 15f;  // s of flying before the first one
    const float DespawnRadius       = 400f;

    public Ship PlayerShip { get; private set; }
    public readonly List<Ship> Ships = new List<Ship>();
    readonly List<Asteroid> asteroids = new List<Asteroid>();
    public List<Asteroid> Rocks => asteroids;

    ShipBlueprint blueprint;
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

    // Deep-space landmarks (asteroid fields, the wreck) for radar and map.
    struct Poi { public string name; public Vector3 pos; public float radius; }
    readonly List<Poi> pois = new List<Poi>();

    // A drifting cluster of destructible rocks round its landmark (DeepSpace).
    void CreateAsteroidField(string fieldName, Vector3 center, float radius, int count)
    {
        var root = new GameObject(fieldName);
        root.transform.SetParent(spaceRoot, false);
        root.transform.position = center;

        for (int i = 0; i < count; i++)
        {
            float size = Random.Range(3f, 14f);
            var rock = new GameObject("FieldRock");
            rock.transform.SetParent(root.transform, false);
            rock.transform.localPosition = DeepSpace.RockAt(fieldName, i, radius);
            rock.transform.localRotation = Random.rotation;
            rock.AddComponent<MeshFilter>().mesh =
                MeshFactory.CreateAsteroidMesh(Random.Range(0, 9999), size);
            rock.AddComponent<MeshRenderer>().sharedMaterial = DeepSpace.Rock(Random.value);
            rock.AddComponent<SphereCollider>().radius = size * 0.85f;
            rock.AddComponent<Asteroid>().Size = Asteroid.AsteroidSize.Large;
        }

        DeepSpace.Landmark(fieldName, root.transform);

        pois.Add(new Poi { name = fieldName.ToUpper(), pos = center, radius = radius });
    }

    // Which of Loot.Fields a rock belongs to; -1 out in the open.
    public int FieldAt(Vector3 at)
    {
        foreach (var poi in pois)
            if ((at - poi.pos).sqrMagnitude < poi.radius * poi.radius * Loot.FieldReach * Loot.FieldReach) return System.Array.IndexOf(Loot.Fields, poi.name);
        return -1;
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
        if (PlayerShip == null || PatchHull()) return;
        Progression.Refund(SalvageCredits);
        pickupText = "SALVAGE  +" + SalvageCredits + " CR";
        SFX.Ui(SFX.Id.Coin, 0.7f);
        pickupT = 1.6f;
    }

    // One lost block back on the player's hull, engines first. False when it is whole.
    public bool PatchHull()
    {
        bool wasStranded = PlayerStranded;
        if (PlayerShip == null || !PlayerShip.TryRepair(blueprint)) return false;
        pickupText = "HULL REPAIRED  +1 BLOCK";
        pickupT = 1.6f;
        SFX.Ui(SFX.Id.Place, 0.8f, 1.1f);
        if (wasStranded && !PlayerStranded)
        {
            Announce("ENGINE RESTORED — BACK IN THE FIGHT");
            SFX.Ui(SFX.Id.Warp, 0.7f, 1.3f);
        }
        return true;
    }

    // Combat-feel feedback + shipyard toast.
    const float HitMark = 0.22f, HitMarkBig = 0.45f; // a hit, and a hit that broke something
    float hitMarkT, dmgT;
    Vector3 dmgDir = Vector3.forward;

    // Which slice of the universe the player occupies (for crew zone-matching).
    public string ZoneName => currentPlanet == null ? "SPACE" : currentPlanet.name;

    // Which theme should be playing (Score.Themes).
    public string MusicKey => state == State.Playing || state == State.Build ? ZoneName : "MENU";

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

    int WantEnemies => ovrEnemies >= 0 ? ovrEnemies : Rookie ? Mathf.Min(GameSettings.enemyCount, 1) : GameSettings.enemyCount;

    // Free flight at the default difficulty goes easy on a new pilot: one raider
    // at a time, slower on the turn. Asking for more in Settings gets more.
    bool Rookie => Progression.Level < 3 && GameSettings.enemyCount <= 2 && !Scripted;
    public bool Scripted => Campaign.Instance != null && Campaign.Instance.Active;
    public float NpcSkill => GameSettings.npcSkill * (Rookie ? 0.75f : 1f);
    // With friends aboard they are the wing, and a fight grows with them.
    int WantAllies => ovrAllies >= 0 ? ovrAllies : Crew.On ? 0 : GameSettings.allyCount;
    public bool Flying => state == State.Playing;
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
        SFX.Ui(SFX.Id.Mark, 0.8f);
    }

    public void OnPlayerDamaged(Vector3 towardAttacker)
    {
        if (towardAttacker.sqrMagnitude < 0.01f) return;
        dmgDir = towardAttacker.normalized;
        dmgT = 1.2f;
    }

    public void BuilderToast(string msg)
    {
        Shipyard.Say(gearGiven ? msg + ". Landing gear added, free" : msg);
        gearGiven = false;
    }
    bool gearGiven; // a ship from before landing gear has just been given some: said with the next toast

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
        panel = Panel;
        mapLabel = MapLabel;
        statRow = StatRow;
    }

    void OnApplicationQuit()
    {
        Gather.Settle();
        SaveDesign(); // what was bought for it is on record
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
        cam.allowHDR        = false; // no bloom to feed, and a lamp stored as 3x white can't be smoothed into its dark frame: lit edges crawled
        cam.farClipPlane    = 48000f; // the whole widened system stays visible

        RenderSettings.ambientMode  = UnityEngine.Rendering.AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.18f, 0.2f, 0.28f);
        var sun = new GameObject("Sunlight").AddComponent<Light>();
        sun.type = LightType.Directional;
        sun.intensity = 0.9f;
        sun.color = new Color(0.85f, 0.9f, 1f);
        sunDir = Sun.Light;
        sun.transform.rotation = Quaternion.LookRotation(sunDir);
        sun.cullingMask = ~(1 << Parasol.Layer | 1 << Interior.Layer); // where the sun doesn't reach
        RenderSettings.sun = sun;
        RenderSettings.defaultReflectionMode = UnityEngine.Rendering.DefaultReflectionMode.Custom;
        RenderSettings.customReflection = FX.Reflections(-sunDir);
        if (!Application.isMobilePlatform) QualitySettings.antiAliasing = 4; // block hulls are all edges. A browser takes it from its quality level (High) instead

        // Starfield follows the camera's position (not rotation) so the stars
        // read as infinitely distant no matter how far the player flies.
        starfieldRoot = new GameObject("StarfieldRoot").transform;
        NightSky.Create(starfieldRoot);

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
                loopSize = 32000f,
            },
            new PlanetDef
            {
                name = "Vessa", spacePos = new Vector3(-8500f, 1600f, -6000f), radius = 650f,
                land = new Color(0.75f, 0.8f, 0.85f), ocean = new Color(0.5f, 0.65f, 0.8f),
                ground = new Color(0.72f, 0.78f, 0.85f), hasOcean = true,
                weather = WeatherKind.Snow, radarColor = new Color(0.6f, 0.8f, 1f),
                loopSize = 20000f,
            },
            new PlanetDef
            {
                name = "Titanhold", spacePos = new Vector3(20000f, -1500f, 3000f), radius = 3500f,
                land = new Color(0.62f, 0.45f, 0.22f),
                // The Ninth Foundry: no ocean, but the most industrialised world
                // in the Reach, so it burns with light on its night side.
                ground = new Color(0.55f, 0.4f, 0.22f), hasRing = true, inhabited = true,
                weather = WeatherKind.Dust, radarColor = new Color(1f, 0.75f, 0.3f),
                loopSize = 44000f,
            },
            new PlanetDef
            {
                name = "Emberfall", spacePos = new Vector3(-15000f, -2600f, 10500f), radius = 1000f,
                land = new Color(0.3f, 0.14f, 0.1f),
                ground = new Color(0.13f, 0.1f, 0.09f),
                weather = WeatherKind.Ember, radarColor = new Color(1f, 0.45f, 0.25f),
                loopSize = 24000f,
            },
            // The Choir's living world. Its cloud band INVERTS: the upper half
            // throws you up instead of letting go (GravityField.bandInverts).
            new PlanetDef
            {
                name = "Lumen Vash", spacePos = new Vector3(6000f, 3200f, -14000f), radius = 900f,
                land = new Color(0.22f, 0.4f, 0.38f), ocean = new Color(0.1f, 0.42f, 0.44f),
                ground = new Color(0.18f, 0.3f, 0.32f), hasOcean = true,
                weather = WeatherKind.Aurora, radarColor = new Color(0.45f, 1f, 0.8f),
                loopSize = 26000f, gravity = 9f, invertBand = true,
            },
            // The Quiet. Heavy, dead, and deliberately weatherless — the
            // absence is the set piece, so do not give this one a storm.
            new PlanetDef
            {
                name = "Umbra Vash", spacePos = new Vector3(-19000f, 2800f, -12000f), radius = 900f,
                land = new Color(0.14f, 0.14f, 0.16f),
                ground = new Color(0.12f, 0.12f, 0.14f),
                weather = WeatherKind.Quiet, radarColor = new Color(0.55f, 0.55f, 0.62f),
                loopSize = 30000f, gravity = 19f,
            },
        };
        foreach (var def in planetDefs)
            SpacePlanet.Create(def).transform.SetParent(spaceRoot, true);

        // A jump gate off each world's sunny side, clear of rings and belts,
        // turned so that coming out of it puts the planet beside you, not ahead.
        gates = new Gate[planetDefs.Length + 2];
        for (int i = 0; i < planetDefs.Length; i++)
        {
            var def = planetDefs[i];
            Vector3 dir = (-sunDir + (-def.spacePos).normalized * 0.6f + Vector3.up * 0.45f).normalized;
            float off = def.EntryRadius + def.radius * 0.35f + 300f;
            Vector3 side = Vector3.Cross(dir, Vector3.up).normalized;
            gates[i] = Gate.Create(spaceRoot, def.spacePos + dir * off,
                                   Quaternion.LookRotation(Quaternion.AngleAxis(56f, Vector3.Cross(dir, side)) * -dir), 60f);
        }
        // And one off the carrier's bow, to starboard of the launch lane.
        Vector3 bow = new Vector3(190f, 50f, 360f);
        gates[planetDefs.Length] = Gate.Create(spaceRoot, bow, Quaternion.LookRotation(new Vector3(70f, 45f, 0f) - bow), 45f);

        // The last hangs clear of the sun's pull. You come out with it filling the
        // sky to one side and Parasol a speck in front of it.
        Vector3 off18 = Quaternion.AngleAxis(18f, Vector3.Cross(Sun.Light, Vector3.up)) * Sun.Light;
        gates[SunGate] = Gate.Create(spaceRoot, Sun.Centre + off18 * 9400f,
                                     Quaternion.LookRotation(Quaternion.AngleAxis(32f, Vector3.up) * -off18), 60f);

        // Deep-space points of interest — landmarks (and cover) on the long
        // hauls between worlds. The Graveyard hides a wrecked capital ship.
        CreateAsteroidField("Shatter Field", new Vector3(7500f, 600f, -2500f), 700f, 42);
        CreateAsteroidField("The Spindle", new Vector3(-4500f, -900f, 8500f), 550f, 30);
        CreateAsteroidField("The Graveyard", new Vector3(9500f, -2200f, 9500f), 850f, 48);

        // The sun, a real place at the end of a long haul (Sun.cs).
        Sun.Create(spaceRoot, sun);

        new GameObject("Weather").AddComponent<Weather>();

        mapCenter = Vector3.zero;
        foreach (var def in planetDefs) mapCenter += def.spacePos;
        mapCenter /= planetDefs.Length + 1; // + carrier at origin

        new GameObject("Campaign").AddComponent<Campaign>();
        new GameObject("Crew").AddComponent<Crew>();
        new GameObject("Gather").AddComponent<Gather>();
        new GameObject("Music").AddComponent<Music>();
        new GameObject("Ambience").AddComponent<Ambience>();

        // Bake every block material (and so every procedural texture) up front,
        // while the menu is the only thing on screen. They are cached for the
        // whole session, but the bake is lazy per texture set — left alone, the
        // cost lands the first time a new block type appears, which can be
        // mid-firefight. Paying it here turns a hitch into startup time.
        for (int mk = 1; mk <= BlockDef.MaxMk; mk++)
            foreach (BlockType t in System.Enum.GetValues(typeof(BlockType)))
                FX.BlockMat(Faction.Player, new BlockDef(t, mk));

        SaveGame.Boot(); // may bring progress back, so before the ship is read
        LoadDesign();

        string invited = WebTransport.Invited(); // opened from a friend's link
        if (invited.Length > 0) { state = State.Crew; Crew.Instance.Join(invited); }
    }

    // Your last design survives between sessions (same codec the network
    // and clipboard sharing use).
    void LoadDesign()
    {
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
        blueprint = saved != null && saved.Engines > 0 ? saved : DefaultPlayerBlueprint();
        if (ShipPresets.GiveLanding(blueprint, out gearGiven) && gearGiven) SaveDesign();
    }

    void Update()
    {
        if (starfieldRoot != null) starfieldRoot.position = cam.transform.position;
        if (announceT > 0f) announceT -= Time.deltaTime;
        if (hitMarkT > 0f) hitMarkT -= Time.deltaTime;
        if (dmgT > 0f) dmgT -= Time.deltaTime;
        if (pickupT > 0f) pickupT -= Time.deltaTime;
        if (streakT > 0f && state == State.Playing) streakT -= Time.deltaTime;

        Web.Ready();
        if (Web.LostMouse(state == State.Playing && !paused && !mapView)) SetPaused(true);
        else if (Keys.Listening) Keys.Listen();
        else if (Input.GetKeyDown(KeyCode.Escape) && !Web.SwallowEsc) Back();
        if (TouchControls.Upright && state == State.Playing && !paused) SetPaused(true);
        if (paused)
        {
            // Frozen, except when friends are in it: then only the pilot stops.
            if (Crew.On && state == State.Playing) TickBehindMenu();
            return;
        }

        TouchControls.Poll();
        if (TouchControls.MapTap)
        {
            TouchControls.MapTap = false;
            if (state == State.Playing && !InTransit && !mapView) ToggleMap(); // the open map has its own way out
        }

        switch (state)
        {
            case State.Menu:
            case State.Settings:
            case State.Story:
            case State.Crew:
                // Cinematic drift around the carrier while the menus are up.
                menuAngle += Time.deltaTime * 4f;
                var mrot = Quaternion.Euler(10f, menuAngle, 0f);
                cam.transform.position = mrot * new Vector3(0f, 32f, -150f);
                cam.transform.LookAt(new Vector3(0f, 8f, 0f));
                break;

            case State.Build:
                Shipyard.Tick();
                break;

            case State.Playing:
                playTime += Time.deltaTime;
                hudRefreshT -= Time.deltaTime;
                if (hudRefreshT <= 0f) { hudRefreshT = 0.1f; RefreshHudText(); }
                TickWarning(Time.deltaTime);
                if (Keys.Down(Key.Help)) showHelp = !showHelp;
                if (Keys.Down(Key.Map) && !InTransit) ToggleMap();
                if (!mapView && !InTransit && Foot == null && Keys.Down(Key.View)) camMode = camMode % 3 + 1; // chase, rear, free
                if (surface != null && surface.Jobs != null && !InTransit) surface.Jobs.Tick(this);
                if (surface != null && surface.City != null && !InTransit) surface.City.Tick(this);
                Colossus.Tick(this);
                if (surface != null && surface.Race != null && !InTransit) surface.Race.Tick(this);
                if (Foot != null) TickFoot();
                else if (landNote.Length > 0 && !ShipInputSuspended && Keys.Down(Key.Land)) StepOut();
                if (Foot == null && PlayerStranded && Keys.Down(Key.Call)) EnterBuild(false);
                if (Carrier.Instance != null && Carrier.Instance.CanRefit(PlayerShip) &&
                    Keys.Down(Key.Use)) EnterBuild(false);
                if (InTransit) TickTransit();
                else CheckSceneTransitions();
                if (Lost) { TickLost(); if (state != State.Playing) break; }
                if (Campaign.Instance != null) Campaign.Instance.Tick();
                MaintainPopulation();
                if (!InTransit) FleetBattle.Tick(this);
                Boarding.Tick(this);
                if (mapView) MapCamera();
                else FollowCamera();
                break;
        }
    }

    // ── Navigation ───────────────────────────────────────────────────────────
    // One rule: Esc always goes one step back. In the shipyard and in flight
    // that step is the pause menu, and the pause menu reaches every screen.

    bool paused, pausedSettings, pausedHold;
    bool pausedGate; // the pause is a gate asking where to
    public bool Paused => paused;

    void Back()
    {
        if (Keys.Open) { Keys.Close(); return; }
        if (pausedSettings) { pausedSettings = false; PlayerPrefs.Save(); return; }
        if (pausedHold) { pausedHold = false; return; }
        if (paused) { SetPaused(false); return; }
        switch (state)
        {
            case State.Settings:
                PlayerPrefs.Save();
                state = State.Menu;
                break;
            case State.Story:
                state = State.Menu;
                break;
            case State.Crew:
                Crew.Instance.Leave();
                state = State.Menu;
                break;
            case State.Playing:
                if (mapView) ToggleMap();
                else SetPaused(true);
                break;
            case State.Build:
                if (!Shipyard.Back()) SetPaused(true);
                break;
        }
    }

    void SetPaused(bool on)
    {
        paused = on;
        pausedSettings = pausedGate = pausedHold = false;
        if (Keys.Open) Keys.Close();
        bool freeze = on && !Crew.On; // friends play on
        Time.timeScale = freeze ? 0f : 1f;
        AudioListener.pause = freeze; // UI clicks opt out (SFX.Fire)
        if (on && !freeze && PlayerShip != null)
        {
            var pilot = PlayerShip.GetComponent<PlayerController>();
            if (pilot != null) pilot.Park(); // nobody shoots at a pilot reading a menu, for a while
        }
        Shipyard.Working = !on;
        bool free = on || state != State.Playing || mapView;
        HoldMouse(!free);
        if (!free) Web.Capture();
    }

    // Never on a phone: a browser that grants it sends every tap to the middle
    // of the screen, and then no button works.
    static void HoldMouse(bool on)
    {
        on &= !TouchControls.Enabled;
        Cursor.lockState = on ? CursorLockMode.Locked : CursorLockMode.None;
        Cursor.visible = !on;
    }

    void TickBehindMenu()
    {
        playTime += Time.deltaTime;
        hudRefreshT -= Time.deltaTime;
        if (hudRefreshT <= 0f) { hudRefreshT = 0.1f; RefreshHudText(); }
        // Stopped at a gate means stopped: don't drift out of its mouth.
        if (pausedGate && PlayerShip != null && PlayerShip.Body != null && !PlayerShip.Body.isKinematic) PlayerShip.Body.velocity = Vector3.zero;
        if (InTransit) TickTransit();
        else if (!pausedGate) CheckSceneTransitions();
        if (Lost) { TickLost(); if (state != State.Playing) return; }
        if (Campaign.Instance != null) { Campaign.Instance.Tick(); if (state != State.Playing) return; } // a contract's clock runs on too
        MaintainPopulation();
        if (!InTransit) FleetBattle.Tick(this);
        if (surface != null && surface.Jobs != null && !InTransit) surface.Jobs.Tick(this); // friends may be on it too
        if (mapView) MapCamera();
        else FollowCamera();
    }

    // ── Play with friends (Crew) ─────────────────────────────────────────────

    // In: off to the shipyard, then the same sky.
    public void CrewJoined()
    {
        if (state == State.Crew) StartCrew();
        SFX.Ui(SFX.Id.Confirm, 0.8f);
    }

    void StartCrew()
    {
        if (Campaign.Instance != null) Campaign.Instance.Stop();
        EnterBuild(true);
    }

    // The host left, or the connection did. The flight goes on alone.
    public void CrewLost(string why)
    {
        if (paused) SetPaused(true); // on your own a pause stops the clock again
        if (state == State.Playing || state == State.Build) { announceT = 0f; Announce(why.ToUpper() + " — FLYING SOLO"); }
    }

    public string HowFar(float metres) => DistanceText(metres);

    // ── What a fleet battle needs (FleetBattle, Warship) ─────────────────────

    public Transform Space => spaceRoot;
    public Vector3 Home => Carrier.Instance != null ? Carrier.Instance.transform.position : Vector3.zero;

    // Nothing big within `room` of here, and no world's clouds.
    public bool OpenSky(Vector3 at, float room)
    {
        foreach (var def in planetDefs) if ((at - def.spacePos).magnitude < def.EntryRadius + room) return false;
        foreach (var poi in pois) if ((at - poi.pos).magnitude < 700f + room) return false;
        foreach (var g in gates) if (g != null && (at - g.transform.position).magnitude < room) return false;
        return (at - Home).magnitude > room && (at - Sun.Centre).magnitude > Sun.Radius + Sun.Reach + room;
    }

    public void Bounty(Vector3 at, Vector3 drift, int value)
    {
        score += ScoreKill(value, true);
        OnLevelUp(Progression.OnKill(value));
        DropSalvage(at, drift, value);
    }

    // Something a friend's machine runs was shot down in this sky. Everyone who
    // was there is paid; whoever landed the last hit gets the streak.
    public void CrewKill(Vector3 at, Vector3 drift, Faction side, int value, bool mine)
    {
        FX.Explosion(at, FX.Accent(side), 1.6f);
        SFX.Play(SFX.Id.BigBoom, at, 0.8f, 1f);
        if (value <= 0) return;
        if (side == Faction.Enemy && Campaign.Instance != null) Campaign.Instance.OnEnemyKilled(null); // a contract counts it whoever ran it
        score += ScoreKill(value, mine);
        OnLevelUp(Progression.OnKill(value));
        DropSalvage(at, drift, value);
    }

    void GuiCrew(float sw, float sh)
    {
        var crew = Crew.Instance;
        bool hosting = crew.Session.Active && crew.Session.IsHost, joining = crew.Session.Active && !hosting;
        Panel(new Rect(sw / 2 - 320, sh / 2 - 210, 640, 446));
        sTitle.normal.textColor = HudSkin.Cyan;
        GUI.Label(new Rect(sw / 2 - 300, sh / 2 - 200, 600, 60), "PLAY WITH FRIENDS", sTitle);
        float y = sh / 2 - 130;
        sMed.fontSize = 20;
        if (hosting)
        {
            bool ready = crew.Code.Length > 0;
            GUI.Label(new Rect(sw / 2 - 300, y, 600, 30), ready ? "Give your friends this code:" : "Getting a code from the matchmaker", sMed);
            sTitle.normal.textColor = HudSkin.Amber;
            GUI.Label(new Rect(sw / 2 - 300, y + 30, 600, 66), ready ? crew.Code : "· · · · · ·", sTitle);
            sTitle.normal.textColor = HudSkin.Cyan;
            GUI.enabled = ready;
            if (GUI.Button(new Rect(sw / 2 - 230, y + 104, 220, 44), "COPY CODE", sBtn)) { SFX.Ui(SFX.Id.Click); Web.Copy(crew.Code, "Your code:"); }
            if (GUI.Button(new Rect(sw / 2 + 10, y + 104, 220, 44), "COPY LINK", sBtn)) { SFX.Ui(SFX.Id.Click); Web.Copy(WebTransport.Link(), "Your link:"); }
            GUI.enabled = true;
            GUI.Label(new Rect(sw / 2 - 300, y + 158, 600, 30), crew.Status, sMed);
            if (GUI.Button(new Rect(sw / 2 - 150, y + 196, 300, 48), "START FLYING", sBtn)) { SFX.Ui(SFX.Id.Click); sMed.fontSize = 24; StartCrew(); return; }
            HudSkin.Label.alignment = TextAnchor.UpperCenter;
            GUI.Label(new Rect(sw / 2 - 300, y + 252, 600, 56), "Friends can join at any time while you play.\nThe game ends for them when you leave, so keep this tab open.", HudSkin.Label);
            HudSkin.Label.alignment = TextAnchor.UpperLeft;
        }
        else if (joining)
        {
            GUI.Label(new Rect(sw / 2 - 300, y + 70, 600, 40), crew.Status, sMed);
        }
        else
        {
            GUI.Label(new Rect(sw / 2 - 300, y, 600, 56), "Up to four pilots in one sky: free flight, every world,\nand each other's wreckage.", sMed);
            if (GUI.Button(new Rect(sw / 2 - 150, y + 72, 300, 48), "HOST A GAME", sBtn)) { SFX.Ui(SFX.Id.Click); crew.Host(); }
            if (GUI.Button(new Rect(sw / 2 - 150, y + 128, 300, 48), "ENTER A CODE", sBtn))
            {
                SFX.Ui(SFX.Id.Click);
                string typed = Web.Paste("Your friend's code:");
                if (typed.Trim().Length > 0) crew.Join(typed);
            }
            sSmall.alignment = TextAnchor.UpperCenter;
            sSmall.normal.textColor = HudSkin.Amber;
            GUI.Label(new Rect(sw / 2 - 300, y + 190, 600, 28), crew.Status, sSmall);
            sSmall.alignment = TextAnchor.UpperLeft;
            sSmall.normal.textColor = HudSkin.Cyan;
            HudSkin.Label.alignment = TextAnchor.UpperCenter;
            GUI.Label(new Rect(sw / 2 - 300, y + 242, 600, 56), "Browsers connect straight to each other, so your friends' computers\ncan see your internet address. Share codes only with people you know.", HudSkin.Label);
            HudSkin.Label.alignment = TextAnchor.UpperLeft;
        }
        sMed.fontSize = 24;
        if (GUI.Button(new Rect(sw / 2 - 85, sh / 2 + 184, 170, 40), hosting || joining ? "CANCEL" : "BACK", sBtn)) { SFX.Ui(SFX.Id.Click); Back(); }
    }

    // Who is flying, and where. Drawn under the contacts.
    float GuiCrewList(float x, float y)
    {
        var crew = Crew.Instance;
        if (!Crew.On) return 0f;
        float h = 34f + Mathf.Max(1, crew.Lines.Count) * 22f;
        Panel(new Rect(x, y, 240, h));
        GUI.Label(new Rect(x + 12, y + 4, 220, 22), crew.Heading, HudSkin.Heading);
        if (crew.Lines.Count == 0) GUI.Label(new Rect(x + 12, y + 28, 220, 22), "Nobody else yet", HudSkin.Label);
        for (int i = 0; i < crew.Lines.Count; i++) GUI.Label(new Rect(x + 12, y + 28 + i * 22, 220, 22), crew.Lines[i], HudSkin.Label);
        if (Teamwork.Doing.Length > 0)
        {
            Panel(new Rect(x, y + h + 6f, 240, 72));
            GUI.Label(new Rect(x + 12, y + h + 10f, 220, 22), Teamwork.Title, HudSkin.Heading);
            GUI.Label(new Rect(x + 12, y + h + 33f, 220, 40), Teamwork.Doing, HudSkin.Label);
            h += 78f;
        }
        return h + 8f;
    }

    void DrawTag(Vector3 at, string label)
    {
        Vector3 p = cam.WorldToScreenPoint(at);
        if (p.z < 1f) return;
        float x = p.x / uiScale, y = (Screen.height - p.y) / uiScale;
        HudSkin.Label.alignment = TextAnchor.LowerCenter;
        HudSkin.Label.normal.textColor = HudSkin.Good;
        GUI.Label(new Rect(x - 120, y - 26, 240, 22), label, HudSkin.Label);
        HudSkin.Label.normal.textColor = labelColor;
        HudSkin.Label.alignment = TextAnchor.UpperLeft;
    }
    Color labelColor = Color.white;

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
        Crew.Instance.Leave();
        Shipyard.Close();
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
        if (blueprint == null || blueprint.Engines == 0) return;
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
        if (pausedGate) { GuiGate(sw, sh); return; }
        if (pausedHold) { if (Gather.DrawHold(sw, sh, panel)) pausedHold = false; return; }

        if (Crew.On) { GuiCrewPause(sw, sh); return; }
        var camp = Campaign.Instance;
        bool mission = camp != null && camp.Active;
        bool story = mission && !camp.IsContract;
        bool flying = state == State.Playing;

        int rows = 5 + (flying ? 1 : 0) + (story ? 1 : 0) + (Web.CanFullScreen ? 1 : 0);
        pauseStep = Mathf.Min(50f, (sh - 128f) / rows);
        float h = 128f + rows * pauseStep, x = sw / 2 - 150f, y = sh / 2 - h / 2;
        Panel(new Rect(sw / 2 - 230, y, 460, h));
        GUI.Label(new Rect(sw / 2 - 220, y + 8, 440, 50), "PAUSED", sTitle);
        y += 68f;

        if (PauseButton(x, ref y, "RESUME")) { SetPaused(false); return; }
        if (flying && PauseButton(x, ref y, "BACK TO SHIPYARD")) { EnterBuild(false); return; }
        if (PauseButton(x, ref y, "MATERIALS")) { pausedHold = true; return; }
        if (PauseButton(x, ref y, story ? "MISSION SELECT" : "STORY MODE")) { LeaveTo(State.Story); return; }
        if (story && PauseButton(x, ref y, "FREE FLIGHT"))
        { LeaveTo(State.Menu); EnterBuild(true); return; }
        if (PauseButton(x, ref y, "SETTINGS")) { pausedSettings = true; return; }
        if (Web.CanFullScreen && PauseButton(x, ref y, Web.FullScreen ? "WINDOWED" : "FULL SCREEN"))
        { ToggleFullScreen(); return; }
        if (PauseButton(x, ref y, "MAIN MENU")) { LeaveTo(State.Menu); return; }

        HudSkin.Label.alignment = TextAnchor.UpperCenter;
        GUI.Label(new Rect(sw / 2 - 220, y + 2, 440, 50), story
            ? "Next time the mission goes on from this step.\nYour ship, credits and level are kept."
            : mission
            ? "Leaving ends this mission; it starts over next time.\nYour ship, credits and level are kept."
            : "Your ship, credits and level are kept.", HudSkin.Label);
        HudSkin.Label.alignment = TextAnchor.UpperLeft;
    }

    void GuiCrewPause(float sw, float sh)
    {
        var crew = Crew.Instance;
        bool flying = state == State.Playing;
        int rows = 5 + (flying ? 1 : 0) + (Web.CanFullScreen ? 1 : 0);
        pauseStep = Mathf.Min(50f, (sh - 158f) / rows);
        float h = 158f + rows * pauseStep, x = sw / 2 - 150f, y = sh / 2 - h / 2;
        Panel(new Rect(sw / 2 - 230, y, 460, h));
        sTitle.normal.textColor = HudSkin.Cyan;
        GUI.Label(new Rect(sw / 2 - 220, y + 8, 440, 50), "MENU", sTitle);
        y += 68f;
        if (PauseButton(x, ref y, "RESUME")) { SetPaused(false); return; }
        if (flying && PauseButton(x, ref y, "BACK TO SHIPYARD")) { EnterBuild(false); return; }
        if (PauseButton(x, ref y, "MATERIALS")) { pausedHold = true; return; }
        if (PauseButton(x, ref y, "COPY LINK FOR FRIENDS")) { Web.Copy(WebTransport.Link(), "Your link:"); return; }
        if (PauseButton(x, ref y, "SETTINGS")) { pausedSettings = true; return; }
        if (Web.CanFullScreen && PauseButton(x, ref y, Web.FullScreen ? "WINDOWED" : "FULL SCREEN")) { ToggleFullScreen(); return; }
        if (PauseButton(x, ref y, "LEAVE THE GAME")) { LeaveTo(State.Menu); return; }
        HudSkin.Label.alignment = TextAnchor.UpperCenter;
        GUI.Label(new Rect(sw / 2 - 220, y + 4, 440, 72), crew.Heading + "\nYour friends play on while this is open." +
                  (crew.Session.IsHost ? "\nYou are the host: leaving ends the game for them." : ""), HudSkin.Label);
        HudSkin.Label.alignment = TextAnchor.UpperLeft;
    }

    float pauseStep = 50f; // closer together on a low screen
    bool PauseButton(float x, ref float y, string label)
    {
        bool hit = GUI.Button(new Rect(x, y, 300, pauseStep - 6f), label, sBtn);
        y += pauseStep;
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
        Contracts.Ensure(Progression.Level);

        Shipyard.Open(this);
        state = State.Build;
        if (gearGiven) BuilderToast("Your ship is ready");
        if (!fresh && Campaign.Instance != null) Campaign.Instance.OnPlayerRebuild();
    }

    // Trade the design in the yard for another at full price both ways, as
    // pasting a ship code does. False, with nothing changed, if it can't be paid.
    public bool SwapDesign(ShipBlueprint next)
    {
        bool given;
        next = next.Clone();
        ShipPresets.GiveLanding(next, out given);
        if (state != State.Build || !Shipyard.Swap(next)) return false;
        gearGiven = given;
        SaveDesign(); // the credits are already on record, so the ship must be too
        Progression.Flush();
        return true;
    }

    public Camera ViewCamera => cam;
    public void OpenPause() => SetPaused(true);

    public void Launch()
    {
        Shipyard.Close();
        TouchControls.ClearTaps();

        Vector3 spawn = Carrier.Instance == null ? Vector3.zero : blueprint.Big ? Carrier.Instance.SlipOf(Crew.Seat) : Carrier.Instance.RespawnOf(Crew.Seat);
        PlayerShip = SpawnShip(blueprint, Faction.Player, spawn, Quaternion.identity);
        PlayerShip.gameObject.AddComponent<PlayerController>();

        for (int i = 0; i < WantAllies; i++) SpawnAlly();
        // Free flight opens on a quiet sky: raiders that arrive while the pilot is
        // still reading the controls are on top of them by the time they move.
        if (Scripted) for (int i = 0; i < GameSettings.enemyCount; i++) SpawnEnemy();
        enemyTimer = Scripted ? 0f : QuietStart;
        for (int i = 0; i < GameSettings.asteroidCount; i++) SpawnAsteroidNearPlayer();

        cam.transform.position = PlayerShip.transform.position + (Vector3.back * 18f + Vector3.up * 6f) * PlayerShip.Scale;
        HoldMouse(true);
        state = State.Playing;
        Announce(PlayerShip.Big ? "COME BACK ALONGSIDE TO REFIT" : "ALL SYSTEMS ONLINE — GOOD HUNTING");
        SFX.Ui(SFX.Id.Warp, 0.8f);
        if (Campaign.Instance != null) Campaign.Instance.OnLaunch();

        SaveDesign();
    }

    // ── On foot ──────────────────────────────────────────────────────────────

    void StepOut()
    {
        string no = OnFoot.Refusal(this);
        if (no.Length > 0) { Announce(no); SFX.Ui(SFX.Id.Deny, 0.8f); return; }
        camMode = 1;
        Foot = surface != null ? OnFoot.Begin(PlayerShip, surface, cam) : PlayerShip.Big ? OnFoot.Topside(PlayerShip) : OnFoot.Dock(PlayerShip);
        if (Foot == null) { Announce("NO LEVEL GROUND HERE — TRY A LITTLE FURTHER ON"); return; }
        SendHostilesHome(); // nobody hunts a pilot on foot
        if (streaks != null && streakRate != 0f)
        {
            streakRate = 0f;
            var em = streaks.emission;
            em.rateOverTime = 0f;
        }
    }

    public void SendHostilesHome()
    {
        for (int i = Ships.Count - 1; i >= 0; i--)
        {
            var s = Ships[i];
            if (s == null || s.Remote || s.faction != Faction.Enemy || s.Invulnerable) continue;
            FX.Flash(s.transform.position, new Color(0.6f, 0.8f, 1f), 5f, 0.5f);
            Ships.RemoveAt(i);
            Destroy(s.gameObject);
        }
    }

    public Gate NearestGate(Vector3 me)
    {
        Gate best = null;
        foreach (var g in gates)
            if (g != null && (best == null || (g.transform.position - me).sqrMagnitude < (best.transform.position - me).sqrMagnitude)) best = g;
        return best;
    }

    void TickFoot()
    {
        if (Foot.Tick(this, !mapView)) return;
        Foot.Board();
        EndFoot();
        SnapCamera();
        Announce(surface != null ? "ABOARD — THROTTLE UP TO LIFT OFF" : "ABOARD — THROTTLE UP TO FLY");
        SFX.Ui(SFX.Id.Clank, 0.8f, 1.2f);
    }

    // The job in hand (or on offer), in the ship and out of it.
    void GuiJob(float sw, float sh)
    {
        GuiCity(sw, sh);
        var jobs = surface != null ? surface.Jobs : null;
        if (jobs == null) return;
        bool mission = Campaign.Instance != null && Campaign.Instance.Active;
        float top = Foot != null ? 130f : 232f;
        if (jobs.Active != null)
        {
            Panel(new Rect(10, top, 330, 100));
            GUI.Label(new Rect(22, top + 5, 300, 22), jobs.Title, HudSkin.Heading);
            GUI.Label(new Rect(22, top + 28, 306, 26), jobs.Task, sSmall);
            StatRow(22, top + 50, 306, "DISTANCE", jobs.Range);
            if (jobs.Clock.Length > 0)
            {
                HudSkin.Value.normal.textColor = jobs.Hurry ? new Color(1f, 0.45f, 0.4f) : Color.white;
                StatRow(22, top + 72, 306, "TIME LEFT", jobs.Clock);
                HudSkin.Value.normal.textColor = Color.white;
            }
            else if (!TouchControls.Enabled) GUI.Label(new Rect(22, top + 74, 306, 24), Keys.Prompt(Key.DropJob, "drop the job"), HudSkin.Label);
            if (TouchControls.Enabled && GUI.Button(new Rect(348, top, 80, 36), "DROP", sBtn)) jobs.AskDrop();
            if (jobs.Work01 > 0f && jobs.Work01 < 1f)
                HudSkin.DrawBar(new Rect(sw / 2 - 90, sh / 2 + 70, 180, 10f), jobs.Work01, HudSkin.Good);
            Vector3 at;
            if (jobs.Target(out at)) MapLabel(at + Vector3.up * 4f, jobs.Range, Jobs.Tint, -30f);
        }
        else if (!mission && Foot != null)
        {
            Panel(new Rect(10, top, 250, 30));
            GUI.Label(new Rect(22, top + 5, 230, 22), jobs.Tally, HudSkin.Label);
            if (jobs.Near != null)
            {
                float w = Mathf.Min(560f, sw - 40f), y = sh - 168f;
                Panel(new Rect(sw / 2 - w / 2, y, w, 150));
                GUI.Label(new Rect(sw / 2 - w / 2 + 16, y + 8, w - 32, 24), jobs.CardTitle, HudSkin.Heading);
                sSmall.wordWrap = true;
                GUI.Label(new Rect(sw / 2 - w / 2 + 16, y + 34, w - 32, 68), jobs.CardBrief, sSmall);
                sSmall.wordWrap = false;
                GUI.Label(new Rect(sw / 2 - w / 2 + 16, y + 116, w - 190, 24), jobs.CardPay, HudSkin.Label);
                if (GUI.Button(new Rect(sw / 2 + w / 2 - 170, y + 106, 156, 36), TouchControls.Enabled ? "TAKE THE JOB" : Keys.Prompt(Key.Use, "TAKE IT"), sBtn)) jobs.AskTake();
            }
        }
        if (jobs.SaidT > 0f && (Foot == null || Foot.SaidT <= 0f)) GuiSaid(sw, sh, jobs.Speaker, jobs.Said);
    }

    void GuiSaid(float sw, float sh, string speaker, string text)
    {
        bool line = speaker.Length > 0;
        float w = Mathf.Min(700f, sw - 40f);
        var r = new Rect(sw / 2 - w / 2, sh - (TouchControls.Enabled ? 250f : 170f), w, line ? 84f : 44f);
        Panel(r);
        if (line) GUI.Label(new Rect(r.x + 14, r.y + 6, w - 28, 22), speaker, HudSkin.Heading);
        sSmall.wordWrap = true;
        sSmall.alignment = TextAnchor.UpperCenter;
        GUI.Label(new Rect(r.x + 14, r.y + (line ? 28f : 10f), w - 28, 52), text, sSmall);
        sSmall.alignment = TextAnchor.UpperLeft;
        sSmall.wordWrap = false;
    }

    // One step of the garage's repair; false when there is nothing left to fix.
    public bool MendShip()
    {
        if (PlayerShip == null) return false;
        PlayerShip.Mend();
        return PlayerShip.TryRepair(blueprint);
    }

    void GuiCity(float sw, float sh)
    {
        var city = surface != null ? surface.City : null;
        if (city == null) return;
        if (city.Wanted > 0)
        {
            Panel(new Rect(sw / 2 - 130, 10, 260, city.Caught01 > 0f || city.Crack01 > 0f ? 80f : 62f));
            GUI.Label(new Rect(sw / 2 - 116, 14, 120, 22), "WANTED", HudSkin.Heading);
            bool flash = Mathf.Repeat(Time.time, 0.6f) < 0.3f;
            for (int i = 0; i < 3; i++)
            {
                Color lamp = i >= city.Wanted ? new Color(0.3f, 0.35f, 0.4f) : !city.Seen ? new Color(0.85f, 0.75f, 0.45f)
                           : (i % 2 == 0) == flash ? new Color(1f, 0.2f, 0.18f) : new Color(0.3f, 0.5f, 1f);
                Blip(new Vector2(sw / 2 + 50 + i * 26, 26), Vector2.zero, lamp, 16f, 1f);
            }
            GUI.Label(new Rect(sw / 2 - 116, 38, 236, 24), city.Status, sSmall);
            float bar = city.Crack01 > 0f ? city.Crack01 : city.Caught01;
            if (bar > 0f) HudSkin.DrawBar(new Rect(sw / 2 - 116, 70, 232, 8f), bar, city.Crack01 > 0f ? HudSkin.Amber : new Color(1f, 0.3f, 0.25f));
        }
        else if (Foot != null && city.Near == CityLife.Door.Garage)
        {
            float w = TouchControls.Enabled ? 336f : 380f, x = TouchControls.Beside(sw, w); // between a phone's radar and its buttons
            Panel(new Rect(x, sh - 256, w, 222));
            GUI.Label(new Rect(x + 14, sh - 250, w - 28, 22), "GARAGE", HudSkin.Heading);
            for (int i = 0; i < 4; i++)
                if (GUI.Button(new Rect(x + 14, sh - 224 + i * 46, w - 28, 40), keyed[i] + city.Menu[i], sBtn)) city.AskBuy(i);
        }
        if (Foot != null && TouchControls.Enabled && city.Near == CityLife.Door.Bank && city.Prompt.Length > 0 &&
            GUI.Button(new Rect(sw / 2 - 110, sh * 0.3f, 220, 42), "ROB THE BANK", sBtn)) city.AskUse();
    }
    static readonly string[] keyed = { "1  —  ", "2  —  ", "3  —  ", "4  —  " };

    void EndFoot()
    {
        if (Foot != null) Destroy(Foot.gameObject);
        Foot = null;
    }

    void GuiFoot(float sw, float sh)
    {
        Panel(new Rect(10, 10, 250, 112));
        GUI.Label(new Rect(22, 14, 230, 22), Foot.PlaceText, HudSkin.Heading);
        StatRow(22, 36, 226, "SPEED", Foot.SpeedText);
        StatRow(22, 60, 226, "SHIP", Foot.ShipText);
        HudSkin.Label.alignment = TextAnchor.UpperLeft;
        GUI.Label(new Rect(22, 86, 80, 22), Foot.Aboard ? "SUIT" : "JETPACK", HudSkin.Label);
        HudSkin.DrawBar(new Rect(134, 94, 112, 7f), Foot.Aboard ? Foot.Suit01 : Foot.Fuel01, Foot.Aboard && Foot.Suit01 < 0.45f ? HudSkin.Warn : HudSkin.Amber);

        if (Foot.SaidT > 0f) GuiSaid(sw, sh, Foot.Speaker, Foot.Said);
        if (!Foot.Outside) return;
        if (TouchControls.Enabled)
        {
            float x = Mathf.Max(sw / 2 - 215f, 268f), y = sh * 0.16f; // right of the foot panel
            if (GUI.Button(new Rect(x, y, 138, 42), Foot.Riding ? "GET OFF" : "SPEEDER", sBtn)) Foot.AskMount();
            if (GUI.Button(new Rect(x + 146, y, 138, 42), "CALL SHIP", sBtn)) Foot.AskCall();
            if (Foot.Prompt.Length > 0 && GUI.Button(new Rect(x + 292, y, 138, 42), Foot.CanTalk && Foot.Prompt.IndexOf("TALK") >= 0 ? "TALK" : Foot.CanBoard ? "BOARD" : "USE", sBtn)) Foot.AskUse();
        }
        else if (Foot.Prompt.Length > 0)
        {
            Panel(new Rect(sw / 2 - 190, sh - 230, 380, 40));
            GUI.Label(new Rect(sw / 2 - 190, sh - 230, 380, 40), Foot.Prompt, sMed);
        }
    }

    void ClearWorld()
    {
        Gather.Settle();
        Gather.ForgetText();
        EndFoot();
        // Leave no flight state behind for whichever screen comes next.
        EndTransit();
        SetPaused(false);
        lostT = -1f;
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
        Missile.DespawnAll();
        Net.DespawnAll();
        Salvage.DespawnAll();
        Colossus.Clear();
        Boarding.Clear();
        FleetBattle.Clear();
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
        if (PlayerShip == null || Foot != null || CheckGates()) return;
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

    // ── Lost to the sun ──────────────────────────────────────────────────────
    // The one way a ship is lost whole. Three seconds to watch it go, then the
    // same road home as a stranded pilot: design, credits and score kept.

    float lostT = -1f;
    public bool Lost => lostT >= 0f;

    public void LostToSun()
    {
        if (Lost || PlayerShip == null) return;
        lostT = 0f;
        streak = 0; streakT = 0f;
        announceT = 0f;
        if (mapView) ToggleMap();
        camMode = 1;
        CameraShake(1f);
        var heat = PlayerShip.GetComponent<SunHeat>();
        if (heat == null) heat = PlayerShip.gameObject.AddComponent<SunHeat>();
        heat.Consume();
        SFX.Ui(SFX.Id.Hurt, 1f, 0.5f);
    }

    void TickLost()
    {
        lostT += Time.deltaTime;
        if (lostT < 3.4f) return;
        EnterBuild(false); // clears it
        BuilderToast("The sun took the ship. Your design is safe.");
    }

    void GuiLost(float sw, float sh)
    {
        GUI.color = new Color(1f, 0.45f, 0.12f, 0.75f);
        GUI.DrawTexture(new Rect(0f, 0f, sw, sh), HudSkin.Vignette);
        // White as she goes, down to a glow to read by, and out white.
        float a = Mathf.Clamp01((lostT - 1.3f) / 0.15f) * Mathf.Lerp(0.95f, 0.12f, (lostT - 1.45f) / 0.9f) + Mathf.Clamp01((lostT - 2.9f) / 0.45f);
        GUI.color = new Color(1f, 0.96f, 0.88f, Mathf.Clamp01(a));
        GUI.DrawTexture(new Rect(0f, 0f, sw, sh), Texture2D.whiteTexture);
        GUI.color = Color.white;
        if (lostT < 1.9f) return;
        Panel(new Rect(sw / 2 - 230, sh / 2 - 40, 460, 80));
        sMed.normal.textColor = HudSkin.Amber;
        GUI.Label(new Rect(sw / 2 - 230, sh / 2 - 36, 460, 38), "LOST TO THE SUN", sMed);
        sMed.normal.textColor = Color.white;
        sSmall.alignment = TextAnchor.UpperCenter;
        GUI.Label(new Rect(sw / 2 - 230, sh / 2 + 4, 460, 26), "Nothing lands there. Back to the shipyard.", sSmall);
        sSmall.alignment = TextAnchor.UpperLeft;
    }

    // ── Jump gates ───────────────────────────────────────────────────────────

    Gate[] gates;          // one per planetDef, then the carrier's, then the sun's
    int SunGate => planetDefs.Length + 1;
    Vector3 gateWas;       // the player's position last frame
    Gate nearGate;         // for the HUD label

    // Flying through a gate stops the clock and asks where to.
    bool CheckGates()
    {
        Vector3 was = gateWas, now = PlayerShip.transform.position;
        gateWas = now;
        if ((now - was).sqrMagnitude > 100f * 100f) return false; // moved, not flown
        if (surface != null)
        {
            if (surface.Gate == null || !surface.Gate.Crossed(was, now)) return false;
            nearGate = surface.Gate;
        }
        else
        {
            Gate through = null;
            foreach (var g in gates) if (g.Crossed(was, now)) through = g;
            if (through == null) return false;
            nearGate = through;
        }
        SFX.Ui(SFX.Id.Warp, 0.7f, 1.3f);
        SetPaused(true);
        pausedGate = true;
        return true;
    }

    // Every world, above or below its clouds, and home.
    void GuiGate(float sw, float sh)
    {
        int n = planetDefs.Length;
        float step = Mathf.Min(46f, (sh - 164f) / (n + 2)), tall = step - 8f; // a phone is short
        float h = 148f + (n + 2) * step, w = 560f, x = sw / 2 - w / 2, y = Mathf.Max(8f, sh / 2 - h / 2);
        Panel(new Rect(x, y, w, h));
        sMed.alignment = TextAnchor.UpperCenter;
        sMed.normal.textColor = Gate.Tint;
        GUI.Label(new Rect(x, y + 14f, w, 34f), "JUMP GATE — WHERE TO?", sMed);
        sMed.normal.textColor = Color.white;
        y += 58f;
        for (int i = 0; i <= SunGate; i++, y += step)
        {
            bool home = i == n, sun = i == SunGate;
            sSmall.normal.textColor = home ? new Color(0.3f, 0.9f, 1f) : sun ? Sun.Tint : planetDefs[i].radarColor;
            GUI.Label(new Rect(x + 28f, y + tall * 0.5f - 11f, 180f, 26f), home ? "Carrier" : sun ? "The Sun" : planetDefs[i].name, sSmall);
            if (GateButton(new Rect(x + 212f, y, 154f, tall), home ? "FLIGHT DECK" : sun ? "HIGH ORBIT" : "ORBIT",
                           currentPlanet == null && nearGate == gates[i]))
            { SetPaused(false); BeginJump(i, false); return; }
            if (!home && !sun && GateButton(new Rect(x + 378f, y, 154f, tall), "SURFACE", currentPlanet == planetDefs[i]))
            { SetPaused(false); BeginJump(i, true); return; }
        }
        sSmall.normal.textColor = new Color(0.45f, 0.95f, 1f);
        if (GUI.Button(new Rect(sw / 2 - 110f, y + 10f, 220f, 42f), "STAY HERE", sBtn))
        { SFX.Ui(SFX.Id.Click); SetPaused(false); }
    }

    bool GateButton(Rect r, string label, bool here)
    {
        GUI.enabled = !here;
        bool hit = GUI.Button(r, here ? "HERE" : label, sBtn);
        GUI.enabled = true;
        return hit;
    }

    void BeginJump(int to, bool land)
    {
        jumping = true;
        Campaign.Did("GATE");
        lunge = -1f;
        jumpGate = gates[to];
        jumpDef = to < planetDefs.Length ? planetDefs[to] : null;
        jumpLand = land;
        StartTransit(false, jumpDef, null);
        if (land) nextSurface = SurfaceWorld.Begin(jumpDef, FreeOrigin());
    }

    // Inside the tunnel: leave wherever we are, arrive at the chosen gate.
    void FinishJump()
    {
        bool wasDown = currentPlanet != null;
        if (wasDown) CloseSurface();
        if (jumpLand)
        {
            EnterPlanet(jumpDef, jumpGate.transform.position);
            return;
        }
        if (!wasDown) DespawnTransient();
        PutShip(jumpGate);
        Announce(jumpGate == gates[SunGate] ? "THE SUN — KEEP YOUR DISTANCE" : jumpDef == null ? "CARRIER — WELCOME HOME" : jumpDef.name.ToUpper() + " — ORBIT");
        if (Campaign.Instance != null)
        {
            Campaign.Instance.OnZoneChanged();
            if (wasDown) Campaign.Instance.OnEvent("EXIT");
        }
    }

    void PutShip(Gate at)
    {
        PlayerShip.transform.SetPositionAndRotation(at.Exit, at.transform.rotation);
        if (!PlayerShip.Body.isKinematic) PlayerShip.Body.velocity = at.transform.forward * DiveSpeed;
        if (PlayerShip.Big) PlayerShip.transform.position += at.transform.forward * PlayerShip.HullSize.z * 0.5f; // stern clear of the ring
        gateWas = PlayerShip.transform.position;
        SFX.Ui(SFX.Id.Warp, 1f, 1.3f);
        FX.Flash(at.Exit, Gate.Tint, 5f, 0.5f);
    }

    // ── The way down (and up) ────────────────────────────────────────────────
    // Entry is flown for you, and the ship never leaves the shot: the nose drops
    // onto the planet, the hull burns, and the camera swings alongside as cloud
    // closes in behind it (EntryView). The scene swaps behind that cloud, and you
    // break out the bottom still diving, straight at the city, with the camera
    // back on your tail. Leaving is the same trick, shorter, toward the stars.

    enum Transit { None, Approach, Breakout }
    Transit transit;
    bool transitDown;
    PlanetDef transitDef;
    float transitT;            // 0..1 through the current half
    Quaternion transitFrom;
    float veil, heat;          // cloud behind the ship and re-entry glow, 0..1
    Vector3 transitCam;        // where the camera was when it began, in ship space
    EntryView entryView;
    SurfaceWorld nextSurface;  // the world being built while we dive at it
    bool jumping, jumpLand;    // this transit is a gate jump: to a surface, or to space
    PlanetDef jumpDef;         // null: the carrier, or the sun
    float lunge;               // seconds since the ship leapt ahead; negative before
    Gate jumpGate;             // the space gate at the destination

    // Worlds live far out of sight of space, and a gate can lead from one to
    // another, so the next is built where the current one isn't.
    Vector3 FreeOrigin() => new Vector3(0f, surface != null && surface.Center.y < 0f ? 60000f : -60000f, 0f);
    const float DiveSpeed = 80f;

    public bool InTransit => transit != Transit.None;

    void BeginTransit(PlanetDef into)
    {
        jumping = false;
        StartTransit(into != null, into ?? currentPlanet, Weather.CloudColor((into ?? currentPlanet).weather));
        if (transitDown) nextSurface = SurfaceWorld.Begin(transitDef, FreeOrigin());
    }

    void StartTransit(bool down, PlanetDef def, Color? cloud)
    {
        transitDown = down;
        transitDef = def;
        transit = Transit.Approach;
        transitT = 0f;
        transitFrom = PlayerShip.transform.rotation;
        if (PlayerShip.Anchored) PlayerShip.SetAnchored(false);
        if (mapView) ToggleMap();
        camMode = 1;
        transitCam = PlayerShip.transform.InverseTransformPoint(cam.transform.position);
        if (entryView == null) entryView = EntryView.Create(cam);
        entryView.Show(PlayerShip, cloud);
        SFX.Ui(SFX.Id.Jump, 0.8f);
    }

    void EndTransit()
    {
        transit = Transit.None;
        veil = heat = 0f;
        if (entryView != null) entryView.Hide();
        if (nextSurface != null) Destroy(nextSurface.gameObject); // never got there
        nextSurface = null;
    }

    void TickTransit()
    {
        if (PlayerShip == null || PlayerShip.Body == null) { EndTransit(); return; }
        bool approach = transit == Transit.Approach;
        transitT += Time.deltaTime / (approach ? (transitDown ? 2.4f : jumping ? 2.3f : 1.3f) : (transitDown ? 2.8f : 1.6f));
        float k = Mathf.SmoothStep(0f, 1f, transitT);
        var body = PlayerShip.Body;
        body.angularVelocity = Vector3.zero;

        if (approach)
        {
            Vector3 way = jumping ? transitFrom * Vector3.forward
                : transitDown ? (transitDef.spacePos - PlayerShip.transform.position).normalized : Vector3.up;
            Vector3 up = Mathf.Abs(Vector3.Dot(way, PlayerShip.transform.up)) > 0.98f
                ? -PlayerShip.transform.forward : PlayerShip.transform.up;
            PlayerShip.transform.rotation = Quaternion.Slerp(transitFrom, Quaternion.LookRotation(way, up),
                                                             Mathf.Clamp01(k * 1.6f));
            // Slow enough to stay in the cloud layer until the cloud has closed.
            float speed = transitDown ? transitDef.radius * 0.028f : DiveSpeed;
            body.velocity = Vector3.Lerp(body.velocity, way * speed, Time.deltaTime * 5f);
            // Burn first, then the cloud quenches it.
            veil = Mathf.SmoothStep(0f, 1f, jumping ? transitT / 0.6f : (transitT - 0.4f) / 0.5f);
            if (jumping && lunge < 0f && transitT > 0.3f) // the moment it bites
            {
                lunge = 0f;
                CameraShake(1.1f);
                SFX.Ui(SFX.Id.Warp, 1f, 1.7f);
            }
            heat = transitDown ? Mathf.SmoothStep(0f, 1f, transitT / 0.35f) * (1f - 0.75f * veil) : 0f;
            CameraShake(0.25f * k);
            // Build the world below in slices; if it isn't done, stay in the cloud.
            float until = Time.realtimeSinceStartup + 0.007f;
            bool more = nextSurface != null;
            while (more && Time.realtimeSinceStartup < until) more = nextSurface.Step();
            if (transitT < 1f || more) return;
            if (jumping) FinishJump(); else if (transitDown) EnterPlanet(transitDef); else ExitPlanet();
            transit = Transit.Breakout;
            transitT = 0f;
            veil = 1f;
            return;
        }

        body.velocity = PlayerShip.transform.forward * DiveSpeed;
        veil = 1f - Mathf.SmoothStep(0f, 1f, (transitT - 0.08f) / 0.6f);
        heat = transitDown ? 0.25f * veil : 0f;
        CameraShake(0.2f * (1f - k));
        if (transitT >= 1f) EndTransit();
    }

    void GuiTransit(float sw, float sh)
    {
        // Firelight at the edges of the canopy. EntryView draws the cloud.
        GUI.color = new Color(1f, 0.42f, 0.12f, heat * 0.32f);
        GUI.DrawTexture(new Rect(0f, 0f, sw, sh), HudSkin.Vignette);
        GUI.color = Color.white;
    }

    // Alongside the ship, close, then back onto its tail. Everything is in ship
    // space, so when the ship is moved to another scene the picture doesn't jump.
    void TransitCamera()
    {
        var t = PlayerShip.transform;
        bool approach = transit == Transit.Approach;
        float along = Mathf.Clamp01(transitT) * 0.5f + (approach ? 0f : 0.5f);
        float swing = Mathf.Sin(along * Mathf.PI);
        swing *= swing;
        float hull = PlayerShip.HullSize.magnitude;
        float far = 16.8f * PlayerShip.Scale;
        float dist = Mathf.Lerp(far, Mathf.Clamp(hull * 1.35f, 9f, far), swing);
        Vector3 at = Quaternion.Euler(Mathf.Lerp(17f, 13f, swing), swing * (jumping ? 14f : transitDown ? 48f : -40f), 0f)
                     * Vector3.back * dist;
        float wide = jumping ? 74f : 64f;
        if (jumping)
        {
            // The ship leaps away down the tunnel and the camera is hauled after it.
            if (lunge >= 0f) lunge += Time.deltaTime;
            float leap = lunge < 0f ? 0f : Mathf.SmoothStep(0f, 1f, lunge / 0.22f) * (1f - Mathf.SmoothStep(0f, 1f, (lunge - 0.22f) / 0.75f));
            at += at.normalized * leap * 26f * PlayerShip.Scale;
            wide += leap * 34f;
        }
        if (approach) at = Vector3.Lerp(transitCam, at, Mathf.SmoothStep(0f, 1f, transitT / 0.38f));

        shake = Mathf.Lerp(shake, 0f, Time.deltaTime * 4f);
        cam.transform.position = t.TransformPoint(at) + Random.insideUnitSphere * shake * 0.4f;
        cam.transform.LookAt(t.position + t.forward * Mathf.Lerp(6f, 1.5f, swing) * PlayerShip.Scale, t.up);
        fov = Mathf.Lerp(fov, wide, Time.deltaTime * (jumping ? 9f : 5f));
        cam.fieldOfView = fov;
        entryView.Set(veil, heat, !approach);
    }

    // Punch through the cloud shell → the planet's own flat, looping scene.
    // Through a gate instead: out of the one beside the city.
    void EnterPlanet(PlanetDef def, Vector3? gate = null)
    {
        currentPlanet = def;
        entryDir = ((gate ?? PlayerShip.transform.position) - def.spacePos).normalized;
        DespawnTransient();
        spaceRoot.gameObject.SetActive(false);
        GravityField.Clear();
        surface = nextSurface != null ? nextSurface : SurfaceWorld.Begin(def, FreeOrigin());
        nextSurface = null;
        surface.Open();
        SurfaceMap.For(surface, def); // the chart draws itself on the way, ready for the first M

        // Out of the clouds nose down, the city dead ahead and far below.
        Vector3 start, city;
        surface.Arrival(out start, out city);
        PlayerShip.transform.SetPositionAndRotation(surface.Center + start,
            Quaternion.LookRotation(city - start, new Vector3(city.x, 0f, city.z).normalized));
        if (!PlayerShip.Body.isKinematic)
            PlayerShip.Body.velocity = PlayerShip.transform.forward * DiveSpeed;
        if (gate != null) PutShip(surface.Gate);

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
        CloseSurface();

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

    void CloseSurface()
    {
        if (surface.City != null && surface.City.Wanted > 0) surface.City.GotAway(this, "CLEAN AWAY, OFF WORLD");
        currentPlanet = null;
        DespawnTransient();
        Destroy(surface.gameObject);
        surface = null;
        GravityField.Clear();
        spaceRoot.gameObject.SetActive(true);
    }

    // NPCs, rocks and bolts stay behind when the scene changes; population
    // control refills the new scene within seconds.
    void DespawnTransient()
    {
        if (PlayerShip != null && PlayerShip.Wing != null) PlayerShip.Wing.Recall(this);
        Gather.Settle();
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
        Missile.DespawnAll();
        Net.DespawnAll();
        Salvage.DespawnAll();
    }

    // Somewhere else, at rest, with the camera already there (the grid of a race).
    public void PutShipAt(Vector3 at, Quaternion face)
    {
        PlayerShip.SetAnchored(false);
        PlayerShip.transform.SetPositionAndRotation(at, face);
        PlayerShip.Body.position = at;
        PlayerShip.Body.rotation = face;
        PlayerShip.Body.velocity = PlayerShip.Body.angularVelocity = Vector3.zero;
        SnapCamera();
    }

    // The nearest thing the camera draws, as far out as what's round it allows:
    // depth is spent close to the eye, and at 0.3 m the far worlds and the
    // carrier shimmer where surfaces lie close (measured: five times worse).
    void LateUpdate()
    {
        if (cam == null) return;
        Vector3 eye = cam.transform.position;
        cam.nearClipPlane = !Physics.CheckSphere(eye, 5.5f, ~0, QueryTriggerInteraction.Ignore) ? 3f
                          : !Physics.CheckSphere(eye, 1.7f, ~0, QueryTriggerInteraction.Ignore) ? 0.9f : 0.2f;
    }

    void SnapCamera()
    {
        var t = PlayerShip.transform;
        float s = PlayerShip.Scale;
        cam.transform.position = t.position + (t.up * 5f - t.forward * 16f) * s;
        cam.transform.LookAt(t.position + t.forward * 6f * s, t.up);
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

    // Somewhere between near and far from `from` with nothing solid there: the
    // carrier and the wrecks are big enough to swallow whatever appears in them.
    Vector3 OpenSpot(Vector3 from, float near, float far, float room)
    {
        Vector3 pos = from;
        for (int tries = 0; tries < 24; tries++)
        {
            pos = ClampToScene(from + Random.onUnitSphere * Random.Range(near, far));
            if (!Physics.CheckSphere(pos, room)) break;
        }
        return pos;
    }

    // A fighter out of the player's own hangar (Wing); the story's paint is not theirs.
    public Ship Launched(ShipBlueprint bp, Vector3 at, Quaternion face) => SpawnShip(bp, Faction.Ally, at, face);

    void SpawnEnemy()
    {
        if (PlayerShip == null) return;
        float far = Scripted ? NPCSpawnRadius : RaiderRadius;
        Vector3 pos = OpenSpot(PlayerShip.transform.position, far, far, 9f);
        // Scripted heavy waves lean on gunships; the sandbox keeps 1-in-5.
        bool heavy = Random.value < (ovrHeavy ? 0.6f : 0.22f);
        int tier = NpcTier();
        // From Act II the raiders are the Foundry's batches: identical hulls.
        var story = Campaign.Instance;
        bool concord = story != null && story.Concord(Faction.Enemy), legion = story != null && story.LegionSky;
        var bp = concord ? NpcData.ConcordBlueprint(tier, heavy)
               : legion ? (heavy ? NpcData.LegionHeavyBlueprint(tier) : NpcData.LegionBlueprint(tier))
                        : (heavy ? HeavyBlueprint(tier) : NPCBlueprint(tier));
        var s = SpawnShip(bp, Faction.Enemy, pos,
            Quaternion.LookRotation(PlayerShip.transform.position - pos));
        s.scoreValue = heavy ? 900 : 500;
        if (concord) s.Paint(NpcData.ConcordGrey);
        s.gameObject.AddComponent<NPCController>();
    }

    void SpawnAlly()
    {
        if (PlayerShip == null) return;
        Vector3 pos = ClampToScene(PlayerShip.transform.position
                    + PlayerShip.transform.right * Random.Range(-20f, 20f)
                    + PlayerShip.transform.up * 8f - PlayerShip.transform.forward * 10f);
        bool concord = Campaign.Instance != null && Campaign.Instance.Concord(Faction.Ally);
        var s = SpawnShip(concord ? NpcData.ConcordBlueprint(NpcTier(), false) : NPCBlueprint(NpcTier()), Faction.Ally, pos, PlayerShip.transform.rotation);
        if (concord) s.Paint(NpcData.ConcordGrey);
        s.gameObject.AddComponent<NPCController>();
    }

    void SpawnAsteroidNearPlayer()
    {
        if (PlayerShip == null) return;
        SpawnAsteroid(OpenSpot(PlayerShip.transform.position, 50f, AsteroidSpawnRadius, 5f), Asteroid.AsteroidSize.Large);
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
        go.AddComponent<MeshRenderer>().sharedMaterial = DeepSpace.Rock(Random.value);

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
        bool sunside = PlayerShip != null && Sun.Near(PlayerShip.transform.position); // nor ships so near the sun
        bool inGravity = PlayerShip != null && (sunside ||
            GravityField.Sample(PlayerShip.transform.position).sqrMagnitude > 0.01f);

        asteroidTimer -= Time.deltaTime;
        if (!inGravity && asteroids.Count < WantAsteroids && asteroidTimer <= 0f)
        {
            SpawnAsteroidNearPlayer();
            asteroidTimer = 1.2f;
        }

        enemyTimer -= Time.deltaTime;
        if (!Scripted && PlayerShip != null && PlayerShip.Invulnerable) enemyTimer = Mathf.Max(enemyTimer, QuietStart); // still parked
        if (Foot == null && !sunside && !Crew.Led && CountFaction(Faction.Enemy) < WantEnemies + Crew.Company && enemyTimer <= 0f) // nobody hunts a pilot on foot
        {
            SpawnEnemy();
            enemyTimer = 4f;
        }

        allyTimer -= Time.deltaTime;
        if (!sunside && CountFaction(Faction.Ally) < WantAllies && allyTimer <= 0f)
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
        foreach (var s in Ships) if (s != null && s.faction == f && !s.FromHangar) n++;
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
            Gather.Rock(ast.transform.position, ast.Size == Asteroid.AsteroidSize.Large);
            if (Campaign.Instance != null) Campaign.Instance.OnAsteroidMined();
            if (Teamwork.Helping) Teamwork.Mined();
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
        Crew.Lost(ship);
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
        if (InTransit) { TransitCamera(); return; }
        if (Foot != null) { Foot.TickCamera(cam); return; }
        if (camMode == 3) { FreeCamera(); return; }

        var t = PlayerShip.transform;
        bool rear = camMode == 2;
        float s = PlayerShip.Scale; // stands back from a capital ship
        Vector3 target = t.position + (t.forward * (rear ? 16f : -16f) + t.up * 5f) * s;
        cam.transform.position = Vector3.Lerp(cam.transform.position, target, Time.deltaTime * 5f);

        shake = Mathf.Lerp(shake, 0f, Time.deltaTime * 4f);
        cam.transform.position += Random.insideUnitSphere * shake * 0.4f;
        cam.transform.LookAt(t.position + t.forward * (rear ? -6f : 6f) * s, t.up);

        // FOV kick while boosting sells the speed; turbo stretches it further.
        float targetFov = PlayerShip.TurboActive ? 84f
            : PlayerShip.Boost && Mathf.Abs(PlayerShip.ThrustInput) > 0.1f ? 72f : 60f;
        fov = Mathf.Lerp(fov, targetFov, Time.deltaTime * 5f);
        cam.fieldOfView = fov;

        // Speed streaks rush past under turbo (emission written only on change).
        if (streaks == null) streaks = FX.SpeedStreaks(cam.transform);
        float rate = PlayerShip.TurboActive ? 240f : 0f;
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
            Keys.Across, 0f, Keys.Along);
        move.y += (Keys.Held(Key.RollRight) ? 1f : 0f) - (Keys.Held(Key.RollLeft) ? 1f : 0f);
        float speed = Keys.Held(Key.Boost) ? 200f : 50f;
        cam.transform.position += move * speed * Time.deltaTime;
        cam.fieldOfView = 60f;
    }

    void ToggleMap()
    {
        mapView = !mapView;
        HoldMouse(!mapView);
        if (!mapView) Web.Capture();
        if (mapView && surface != null) SurfaceMap.For(surface, currentPlanet).Recentre(true);
    }

    // In space, orbit the real scene from high above: the system is its own
    // map. Inside a world the map is a picture (SurfaceMap) and the camera
    // stays with the ship.
    void MapCamera()
    {
        if (surface != null)
        {
            SurfaceMap.For(surface, currentPlanet).Tick(uiScale);
            if (camMode != 3) FollowCamera(); // the free cam would fly off with the mouse
            return;
        }
        if (Input.touchCount == 2)
        {
            Touch a = Input.GetTouch(0), b = Input.GetTouch(1);
            float was = ((a.position - a.deltaPosition) - (b.position - b.deltaPosition)).magnitude, now = (a.position - b.position).magnitude;
            if (was > 1f && now > 1f) mapDist *= was / now;
        }
        else if (Input.GetMouseButton(0))
        {
            mapYaw += Input.GetAxis("Mouse X") * 3f;
            mapPitch = Mathf.Clamp(mapPitch - Input.GetAxis("Mouse Y") * 3f, 10f, 85f);
        }
        mapDist = Mathf.Clamp(mapDist - Input.GetAxis("Mouse ScrollWheel") * 5000f, 2500f, 45000f);
        var rot = Quaternion.Euler(mapPitch, mapYaw, 0f);
        cam.transform.position = mapCenter + rot * new Vector3(0f, 0f, -mapDist);
        cam.transform.rotation = rot;
        cam.fieldOfView = 60f;
    }

    // ── Blueprints ───────────────────────────────────────────────────────────

    static ShipBlueprint DefaultPlayerBlueprint() => ShipPresets.Default.Blueprint.Clone();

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
        if (mk >= 2 && Random.value < 0.4f) bp.TryAdd(new Vector3Int(0, -1, 1), new BlockDef(BlockType.Missile, mk - 1));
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
            bp.TryAdd(new Vector3Int(0, -2, 0), new BlockDef(BlockType.Missile, mk - 1)); // on the centre line, or it flies crooked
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
    public bool ShipInputSuspended => paused || mapView || camMode == 3 || InTransit || Foot != null || Lost;

    // Out of the ship (OnFoot): null while flying.
    public OnFoot Foot { get; private set; }
    // Whoever the player is right now, for anything that follows them about.
    public Transform Focus => Foot != null ? Foot.transform : PlayerShip != null ? PlayerShip.transform : null;
    float RadarHeading => Foot != null && Foot.Outside ? Foot.Heading : 0f;
    string landNote = "";    // the landing prompt, or "" when there is nothing to offer
    public bool MapShown => mapView; // either map
    public ShipBlueprint RaiderBlueprint() => NPCBlueprint(NpcTier());
    public static string SurfaceDistance(float m) => Units.Distance(m, false);
    public bool MapOpen => mapView && surface == null; // the 3D one: a planet's map leaves the camera alone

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

    // Handed to everything that draws its own part of the HUD: made once, not every pass.
    System.Action<Rect> panel;
    System.Action<Vector3, string, Color, float> mapLabel;
    System.Action<float, float, float, string, string> statRow;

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
    string hudScore = "0", hudTime = "0s", hudBlocks = "0", hudSpeed = "", hudAlt = "";
    string hudHostiles = "0", hudAllies = "0", hudWing = "", hudNav = "";
    string hudLevel = "1", hudCredits = "0";
    float hudRefreshT;

    // AU between worlds, metres and kilometres under a sky: see Units.
    public string DistanceText(float metres)
    {
        return Units.Distance(metres, currentPlanet == null && !Docking);
    }

    // Close in on the carrier, or over the sun, it is all metres and km/h again, as under a sky.
    bool Docking => PlayerShip != null && (Sun.Near(PlayerShip.transform.position) || Carrier.Instance != null &&
                    (Carrier.Instance.transform.position - PlayerShip.transform.position).sqrMagnitude < 450f * 450f);

    const float GateReach = 4000f; // gates further off than this stay off the HUD
    string hudGate = "", hudSun = "", hudParasol = "";

    void RefreshHudText()
    {
        Colossus.Words(this);
        FleetBattle.Words(this);
        Sun.Words(PlayerShip);
        // Offered low and slow over a planet; the ship does the landing itself.
        landNote = surface != null && Foot == null && !Race.On && PlayerShip != null && PlayerShip.Body != null && !InTransit &&
                   PlayerShip.transform.position.y - surface.Center.y - surface.HeightAt(PlayerShip.transform.position) < 90f &&
                   (PlayerShip.Body.isKinematic || PlayerShip.Body.velocity.sqrMagnitude < 45f * 45f) && Time.time - PlayerShip.LastHitTime > 4f // nobody sets down under fire
            ? Keys.Prompt(Key.Land, "LAND AND STEP OUT") : surface != null ? "" : PlayerShip == null || !PlayerShip.Big ? Boarding.Offer(this) :
                PlayerShip.Anchored && PlayerShip.HasDeck && Foot == null && !InTransit ? Keys.Prompt(Key.Land, "WALK THE DECK") : "";
        hudScore = score.ToString();
        hudTime = playTime.ToString("0") + "s";
        hudBlocks = (PlayerShip != null ? PlayerShip.BlockCount : 0).ToString();
        float spd = PlayerShip != null && PlayerShip.Body != null && !PlayerShip.Body.isKinematic
            ? PlayerShip.Body.velocity.magnitude : 0f;
        hudSpeed = Units.Speed(spd, currentPlanet == null && !Docking);
        hudAlt = currentPlanet != null && surface != null && PlayerShip != null
            ? Mathf.Max(0f, PlayerShip.transform.position.y - surface.Center.y
                            - surface.HeightAt(PlayerShip.transform.position)).ToString("0") + " m" : "";
        WordLegs();
        hudHostiles = CountFaction(Faction.Enemy).ToString();
        hudAllies = CountFaction(Faction.Ally).ToString();
        if (PlayerShip != null && PlayerShip.Wing != null && PlayerShip.Wing.Any) hudWing = PlayerShip.Wing.Text;
        else hudWing = "";
        hudLevel = Progression.Level + (Progression.Level < Progression.MaxLevel
                 ? "  ·  " + Mathf.RoundToInt(Progression.Level01 * 100f) + "%" : "  ·  MAX");
        hudCredits = Progression.Credits.ToString();

        nearGate = null;
        if (PlayerShip == null) { hudNav = ""; return; }
        Vector3 here = Focus.position;
        if (surface != null) nearGate = surface.Gate;
        else
            foreach (var g in gates)
                if (nearGate == null || (g.transform.position - here).sqrMagnitude <
                                        (nearGate.transform.position - here).sqrMagnitude) nearGate = g;
        float toGate = nearGate != null ? (nearGate.transform.position - here).magnitude : float.MaxValue;
        if (toGate > GateReach) nearGate = null;
        hudGate = nearGate != null ? "JUMP GATE  " + DistanceText(toGate) : "";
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
            float ds = Sun.Height(here);
            hudSun = "THE SUN  " + DistanceText(Mathf.Max(0f, ds));
            hudParasol = "PARASOL  " + DistanceText((Parasol.At - here).magnitude);
            if (ds < bestD) { bestD = ds; best = "THE SUN"; }
            hudNav = best + "  " + DistanceText(Mathf.Max(0f, bestD));
        }
        else
        {
            float climb = surface.Center.y + SurfaceWorld.CloudTop + 60f - PlayerShip.transform.position.y;
            Vector3 pin;
            string pinName;
            hudNav = SurfaceMap.Waypoint(surface, out pin, out pinName)
                ? pinName + "  " + Units.Distance(Vector3.Distance(pin, Focus.position), false)
                : climb > 0f ? "EXIT: CLIMB " + climb.ToString("0") + " m" : "EXITING…";
        }
    }

    string hudLegs = ""; // the landing gear's chip; "" in space
    Color legsColor;

    void WordLegs()
    {
        hudLegs = "";
        if (surface == null || PlayerShip == null || PlayerShip.Body == null || InTransit || Race.On) return;
        float share = PlayerShip.LandingShare(currentPlanet.gravity);
        string key = TouchControls.Enabled ? "" : "  " + Keys.Name(Key.Landing);
        if (!PlayerShip.HasLanding) { hudLegs = "NO LANDING GEAR"; legsColor = HudSkin.Warn; }
        else if (!PlayerShip.LandingOn) { hudLegs = "LANDING GEAR OFF" + key; legsColor = HudSkin.Dim; }
        else if (share < 0.995f) { hudLegs = "GEAR ON  LIFT " + Mathf.FloorToInt(share * 100f) + "%" + key; legsColor = HudSkin.Amber; }
        else { hudLegs = "LANDING GEAR ON" + key; legsColor = HudSkin.Good; }

        // Said once, the first time it holds a pilot up, when nothing else is being said.
        if (!PlayerShip.LandingDown || announceT > 0f || Foot != null || PlayerPrefs.GetInt("landing_told", 0) == 1) return;
        PlayerPrefs.SetInt("landing_told", 1);
        Announce("LANDING GEAR DOWN: IT HOLDS YOU UP\n" + (TouchControls.Enabled ? "TAP LEGS" : Keys.Name(Key.Landing).ToUpper()) + " TO FOLD IT AND FLY FASTER");
    }

    void OnGUI()
    {
        BuildStyles();
        GUI.skin = HudSkin.Skin; // default-styled widgets (choice card, sliders) use ours
        // One scale factor keeps the HUD legible on 4K monitors and phones;
        // GUI.matrix also remaps IMGUI event coordinates, so buttons still work.
        uiScale = TouchControls.Enabled
            ? Mathf.Max(1f, Mathf.Min(Screen.width, Screen.height) / 480f)
            : Web.Active ? Mathf.Min(Mathf.Max(0.6f, Screen.height / 800f), Screen.width / 1000f) // windows, frames and retina: same layout in all, whole on a tall one too
            : Mathf.Max(1f, Screen.height / 1400f);
        GUI.matrix = Matrix4x4.Scale(new Vector3(uiScale, uiScale, 1f));
        float sw = Screen.width / uiScale, sh = Screen.height / uiScale;

        if (TouchControls.Upright)
        {
            Panel(new Rect(20f, sh / 2 - 80f, sw - 40f, 160f));
            GUI.Label(new Rect(40f, sh / 2 - 70f, sw - 80f, 140f), "TURN YOUR PHONE SIDEWAYS\n<size=17>If the picture doesn't turn with it, switch off the phone's rotation lock.</size>", sMed);
            return;
        }

        // Paused: the menu replaces the HUD, so nothing under it takes a click.
        if (paused) { GuiPause(sw, sh); return; }

        switch (state)
        {
            case State.Menu:        GuiMenu(sw, sh); break;
            case State.Settings:    GuiSettings(sw, sh); break;
            case State.Story:       GuiStory(sw, sh); break;
            case State.Crew:        GuiCrew(sw, sh); break;
            case State.Build:       Shipyard.Draw(sw, sh, uiScale); break;
            case State.Playing:
                if (InTransit) GuiTransit(sw, sh); else GuiPlaying(sw, sh);
                break;
        }

        if (state == State.Playing) TouchControls.Draw(uiScale, !mapView && !InTransit);

        // A way out that needs no keyboard. In flight the cursor is locked on
        // desktop, so there the button is for touch and Esc does the job.
        if (state == State.Playing && TouchControls.Enabled && !mapView &&
            GUI.Button(new Rect(sw - 340, 10, 80, 36), "MENU", sBtn))
        { SFX.Ui(SFX.Id.Click); SetPaused(true); return; }

        // Title card: fades in the last second of its life.
        if (state == State.Playing && announceT > 0f && announceText.Length > 0 && !(mapView && surface != null))
        {
            float a = Mathf.Clamp01(announceT);
            sMed.fontSize = 30;
            sMed.normal.textColor = new Color(0.75f, 0.95f, 1f, a);
            GUI.Label(new Rect(sw / 2 - 520, sh * 0.2f - 20f, 1040, 84), announceText, sMed);
            sMed.fontSize = 24;
            sMed.normal.textColor = Color.white;
        }
    }

    // A screen laid out round the middle: where it is too big to be seen whole
    // (a phone), all of it is drawn smaller.
    static void Whole(ref float sw, ref float sh, float wide, float tall)
    {
        float k = Mathf.Min(sw / wide, sh / tall);
        if (k >= 1f) return;
        GUI.matrix *= Matrix4x4.Scale(new Vector3(k, k, 1f));
        sw /= k;
        sh /= k;
    }

    void GuiMenu(float sw, float sh)
    {
        titlePulse += Time.deltaTime;
        sTitle.normal.textColor = Color.Lerp(new Color(0.45f, 0.95f, 1f),
            new Color(0.8f, 0.5f, 1f), 0.5f + 0.5f * Mathf.Sin(titlePulse * 1.4f));

        bool friends = WebTransport.Can;
        float more = friends ? 52f : 0f; // room for one more button
        sh -= 20f + more; // the panel in the middle, which on a phone just fits
        Panel(new Rect(sw / 2 - 320, sh / 2 - 200, 640, 420 + more));
        GUI.Label(new Rect(sw / 2 - 300, sh / 2 - 186, 600, 80), "STARSHIP CRAFT", sTitle);
        // Accent rule under the title, then the one-line pitch.
        // (Rounded, so the browser has that shader before the shipyard wants it.)
        GUI.DrawTexture(new Rect(sw / 2 - 120, sh / 2 - 108, 240, 1), Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, new Color(0.45f, 0.95f, 1f, 0.35f), 0f, 0.5f);
        sMed.fontSize = 20;
        GUI.Label(new Rect(sw / 2 - 300, sh / 2 - 100, 600, 60),
            "Build a block ship. Balance your engines. Fly the war.", sMed);
        sMed.fontSize = 24;
        HudSkin.Label.alignment = TextAnchor.LowerRight;
        GUI.Label(new Rect(sw / 2 - 300, sh / 2 + 184 + more, 600, 24),
            "v" + Application.version + "  ·  story  ·  free flight", HudSkin.Label);
        HudSkin.Label.alignment = TextAnchor.UpperLeft;

        if (GUI.Button(new Rect(sw / 2 - 125, sh / 2 - 32, 250, 46), "STORY MODE", sBtn))
        { SFX.Ui(SFX.Id.Click); storyAct = Mathf.Clamp(StoryData.ActCount - 1, 0, 99); SnapStoryAct(); state = State.Story; }
        if (GUI.Button(new Rect(sw / 2 - 125, sh / 2 + 20, 250, 46), "FREE FLIGHT", sBtn))
        { SFX.Ui(SFX.Id.Click); if (Campaign.Instance != null) Campaign.Instance.Stop(); EnterBuild(true); }
        if (friends && GUI.Button(new Rect(sw / 2 - 125, sh / 2 + 72, 250, 46), "PLAY WITH FRIENDS", sBtn))
        { SFX.Ui(SFX.Id.Click); state = State.Crew; }
        if (GUI.Button(new Rect(sw / 2 - 125, sh / 2 + 72 + more, 250, 46), "SETTINGS", sBtn))
        { SFX.Ui(SFX.Id.Click); state = State.Settings; }
        // Phones and browsers close apps their own way.
        var last = new Rect(sw / 2 - 125, sh / 2 + 124 + more, 250, 46);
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
        SFX.Ui(SFX.Id.Level, 0.9f);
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
        Whole(ref sw, ref sh, 950f, 620f);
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
            sBtn.alignment = TextAnchor.MiddleLeft; // the long names leave room for LOCKED
            sBtn.fontSize = 18;
            if (GUI.Button(r, (a == storyAct ? "► " : "") + Roman(a + 1) + "  " + act.name, sBtn))
            { SFX.Ui(SFX.Id.Click, 0.6f); storyAct = a; }
            sBtn.alignment = TextAnchor.MiddleCenter;
            sBtn.fontSize = 20;
            GUI.enabled = true;
            if (locked)
            {
                sSmall.normal.textColor = new Color(1f, 0.6f, 0.3f, 0.8f);
                sSmall.fontSize = 12;
                GUI.Label(new Rect(r.xMax - 62, r.y + 13, 62, 20), "LOCKED", sSmall);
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
            // Left half way through: the row goes on from there, and a button beside it starts over.
            int reached = locked ? 0 : Campaign.Checkpoint(idx);
            if (reached > 0)
            {
                row.width = 418;
                if (GUI.Button(new Rect(row.xMax + 8, my, 134, 40), "RESTART", sBtn))
                {
                    SFX.Ui(SFX.Id.Click);
                    if (Campaign.Instance != null) Campaign.Instance.Select(idx, true);
                    EnterBuild(true);
                    return;
                }
            }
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
            if (reached > 0) sSmall.normal.textColor = HudSkin.Amber;
            GUI.Label(new Rect(reached > 0 ? row.xMax - 112 : row.x + 452, row.y + 8, 108, 24),
                reached > 0 ? "STEP " + (reached + 1) + " / " + m.objectives.Length
                : done ? "CLEARED" : locked ? "—" : m.minutes + " min", sSmall);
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
        if (GUI.Button(new Rect(sw / 2 + 250, sh / 2 + 262, 190, 44), Asked(1) ? "SURE? CLICK AGAIN" : "RESET STORY", sBtn) && Sure(1))
        { SFX.Ui(SFX.Id.Click, 0.6f); Campaign.ResetProgress(); storyAct = 0; }
    }

    // Nothing is wiped on one click: the second has to come within a few seconds.
    int asked;
    float askedAt = -9f;
    bool Asked(int what) => asked == what && Time.unscaledTime - askedAt < 4f;
    bool Sure(int what)
    {
        if (Asked(what)) { asked = 0; return true; }
        asked = what;
        askedAt = Time.unscaledTime;
        SFX.Ui(SFX.Id.Click);
        return false;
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

    // The SAVE block's text, built when the screen opens or something changes.
    string setProfile = "", setNote = "", setWhere = "";
    bool setNoteBad;
    SaveData setIncoming;    // a pasted save, waiting for a yes
    int setFrame = -10;

    void RefreshSettingsText(string note, bool bad)
    {
        setProfile = "Level " + Progression.Level + "  ·  " + Progression.Credits + " cr";
        setNote = note;
        setNoteBad = bad;
        setWhere = Web.Active ? "Progress saves in this browser"
            : Application.isMobilePlatform ? "Progress saves on this device" : "Progress saves on this computer";
    }

    static string PilotText(int level, int missions) =>
        "level " + level + ", " + missions + (missions == 1 ? " mission" : " missions");

    void PasteSave()
    {
        string code = (Web.Paste("Paste a save code:") ?? "").Trim();
        setIncoming = SaveData.Decode(code);
        if (setIncoming != null)
            RefreshSettingsText("Replace " + PilotText(Progression.Level, Campaign.Unlocked) + " with " +
                PilotText(Progression.LevelFor(setIncoming.xp), setIncoming.missions) + "?", false);
        else if (code.Length == 0)
            RefreshSettingsText("Nothing to paste. Copy a save code first.", true);
        else if (NetCodec.Decode(code) != null)
            RefreshSettingsText("That's a ship code: paste it in the shipyard, under SHIPS.", true);
        else
            RefreshSettingsText("That isn't a whole save code. Nothing was changed.", true);
    }

    void ImportSave()
    {
        SaveGame.Import(setIncoming);
        setIncoming = null;
        LoadDesign();
        Contracts.Board.Clear(); // rolled for the other pilot's level
        RefreshSettingsText("Save loaded: " + PilotText(Progression.Level, Campaign.Unlocked) + ".", false);
    }

    void GuiSettings(float sw, float sh)
    {
        // Not drawn last frame: just opened, so drop any unanswered question.
        if (Time.frameCount - setFrame > 1) { setIncoming = null; RefreshSettingsText("", false); }
        setFrame = Time.frameCount;
        if (Keys.Open) { Keys.Draw(sw, sh, panel, sTitle, sSmall); return; }

        Whole(ref sw, ref sh, 650f, 496f);
        Panel(new Rect(sw / 2 - 320, sh / 2 - 246, 640, 492));
        GUI.Label(new Rect(sw / 2 - 300, sh / 2 - 243, 600, 50), "SETTINGS", sTitle);
        if (!TouchControls.Enabled && GUI.Button(new Rect(sw / 2 + 180, sh / 2 - 236, 120, 36), "KEYS", sBtn)) { SFX.Ui(SFX.Id.Click); Keys.Open = true; }

        float y = sh / 2 - 190;
        GameSettings.asteroidCount = SliderRow(sw, ref y, "Asteroids", GameSettings.asteroidCount, 0, 30);
        GameSettings.asteroidSpeed = SliderRowF(sw, ref y, "Asteroid speed", GameSettings.asteroidSpeed, 1f, 20f);
        GameSettings.enemyCount    = SliderRow(sw, ref y, "Enemy ships", GameSettings.enemyCount, 0, 8);
        GameSettings.allyCount     = SliderRow(sw, ref y, "Allied ships", GameSettings.allyCount, 0, 4);
        GameSettings.npcSkill      = SliderRowF(sw, ref y, "NPC speed / skill", GameSettings.npcSkill, 0.5f, 2f);
        GameSettings.mouseSens     = SliderRowF(sw, ref y, "Mouse sensitivity", GameSettings.mouseSens, 0.2f, 1.5f);
        // Two on one line: the screen has no height left on a phone.
        GUI.Label(new Rect(sw / 2 - 280, y, 80, 26), "Sound", sSmall);
        GameSettings.volume = GUI.HorizontalSlider(new Rect(sw / 2 - 205, y + 7, 175, 20), GameSettings.volume, 0f, 1f);
        GUI.Label(new Rect(sw / 2 - 5, y, 60, 26), "Music", sSmall);
        GameSettings.Music = GUI.HorizontalSlider(new Rect(sw / 2 + 65, y + 7, 155, 20), GameSettings.Music, 0f, 1f);
        GUI.Label(new Rect(sw / 2 + 235, y, 60, 26), GameSettings.Music < 0.01f ? "off" : GameSettings.Music.ToString("0.#"), sSmall);
        y += 32;
        GameSettings.invertY = HudSkin.Check(new Rect(sw / 2 - 20, y, 260, 26), GameSettings.invertY, "Invert mouse Y");
        GameSettings.AutoAim = HudSkin.Check(new Rect(sw / 2 - 280, y, 250, 26), GameSettings.AutoAim, "Auto-aim");
        y += 30;

        if (GUI.Button(new Rect(sw / 2 - 280, y, 170, 36), "EASY", sBtn))   GameSettings.ApplyEasy();
        if (GUI.Button(new Rect(sw / 2 - 85,  y, 170, 36), "NORMAL", sBtn)) GameSettings.ApplyNormal();
        if (GUI.Button(new Rect(sw / 2 + 110, y, 170, 36), "HARD", sBtn))   GameSettings.ApplyHard();
        y += 44;

        // Save: one line that is the note, the question or where progress lives.
        GUI.Label(new Rect(sw / 2 - 280, y, 60, 26), "SAVE", sSmall);
        sSmall.normal.textColor = setIncoming != null ? HudSkin.Amber
            : setNote.Length == 0 ? HudSkin.Dim : setNoteBad ? HudSkin.Warn : HudSkin.Good;
        GUI.Label(new Rect(sw / 2 - 220, y, 520, 26), setNote.Length > 0 ? setNote : setWhere, sSmall);
        sSmall.normal.textColor = HudSkin.Cyan;
        y += 28;
        var left = new Rect(sw / 2 - 280, y, 270, 36);
        var right = new Rect(sw / 2 + 10, y, 270, 36);
        if (setIncoming != null)
        {
            if (GUI.Button(left, "REPLACE MY SAVE", sBtn)) { SFX.Ui(SFX.Id.Confirm); ImportSave(); }
            else if (GUI.Button(right, "KEEP MINE", sBtn))
            { SFX.Ui(SFX.Id.Click); setIncoming = null; RefreshSettingsText("", false); }
        }
        else
        {
            if (GUI.Button(left, "COPY SAVE CODE", sBtn))
            {
                SFX.Ui(SFX.Id.Click);
                Web.Copy(SaveGame.Current().Encode(), "Your save code:");
                RefreshSettingsText("Save code copied. Paste it on another computer.", false);
            }
            // Not from the pause menu: a mission is running on the old pilot.
            if (!paused && GUI.Button(right, "PASTE SAVE CODE", sBtn)) { SFX.Ui(SFX.Id.Click); PasteSave(); }
        }
        y += 44;

        if (GUI.Button(new Rect(sw / 2 - 280, y, 170, 40), "BACK", sBtn))
        { SFX.Ui(SFX.Id.Click); Back(); }
        sSmall.normal.textColor = HudSkin.Dim;
        GUI.Label(new Rect(sw / 2 - 90, y + 7, 180, 30), setProfile, sSmall);
        sSmall.normal.textColor = HudSkin.Cyan;
        // Not from the pause menu: it would strip parts off a ship in use.
        if (!paused && GUI.Button(new Rect(sw / 2 + 90, y, 190, 40), Asked(2) ? "SURE? CLICK AGAIN" : "RESET PROFILE", sBtn) && Sure(2))
        {
            SFX.Ui(SFX.Id.Click, 0.6f);
            if (ShipPicker.Unsaved(blueprint)) ShipShelf.Add("MY SHIP", blueprint);
            Progression.Reset();
            Campaign.ResetPilot();
            // The live design can't keep parts a level-1 profile hasn't earned, or
            // any that could be taken off again for credits.
            Progression.Sanitize(blueprint);
            if (blueprint.Engines == 0 || Progression.CostOf(blueprint) > 0) blueprint = DefaultPlayerBlueprint();
            SaveDesign();
            setIncoming = null;
            RefreshSettingsText("", false);
        }
    }

    int SliderRow(float sw, ref float y, string label, int val, int min, int max)
        => Mathf.RoundToInt(SliderRowF(sw, ref y, label, val, min, max));

    float SliderRowF(float sw, ref float y, string label, float val, float min, float max)
    {
        GUI.Label(new Rect(sw / 2 - 280, y, 240, 26), label, sSmall);
        float v = GUI.HorizontalSlider(new Rect(sw / 2 - 20, y + 7, 240, 20), val, min, max);
        GUI.Label(new Rect(sw / 2 + 235, y, 60, 26), v.ToString("0.#"), sSmall);
        y += 32;
        return v;
    }

    public bool FitCore()
    {
        if (!Progression.UpgradeCore()) { SFX.Ui(SFX.Id.Deny, 0.8f); return false; }
        if (PlayerShip != null) PlayerShip.FitField();
        Shipyard.Stale(true); // the block on the stand is the new one
        SFX.Ui(SFX.Id.Confirm, 0.9f);
        return true;
    }

    // From the shipyard or a garage.
    public bool FitShield()
    {
        if (!Progression.UpgradeField()) { Announce("NOT ENOUGH CREDITS"); SFX.Ui(SFX.Id.Deny, 0.8f); return false; }
        if (PlayerShip != null) PlayerShip.FitField();
        Shipyard.Stale();
        SFX.Ui(SFX.Id.Confirm, 0.9f);
        return true;
    }

    void GuiPlaying(float sw, float sh)
    {
        if (Lost) { GuiLost(sw, sh); return; }
        if (mapView) { GuiMap(sw, sh); return; }
        Boarding.Shade(sw, sh);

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

        if (Foot != null)
        {
            GuiFoot(sw, sh);
            if (Campaign.Instance != null)
                Campaign.Instance.DrawHud(sw, sh, sSmall, sMed, panel, uiScale, cam);
            GuiJob(sw, sh);
            if (Foot.Outside && PlayerShip != null)
                MapLabel(PlayerShip.transform.position + Vector3.up * 5f, "SHIP", new Color(0.45f, 0.95f, 1f), -30f);
            DrawRadar(sw, sh);
            GuiLode();
            Gather.Draw(sw, sh, panel);
            DrawHelp(sh);
            GuiClickToSteer(sw, sh);
            return;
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
        if (PlayerShip != null && (PlayerShip.Anchored || PlayerShip.ArmorMode || hudLegs.Length > 0))
        {
            // Mode chips sit beside the panel, clear of the objective card below it.
            float chipX = 272;
            if (hudLegs.Length > 0) Chip(ref chipX, 16, hudLegs, legsColor, 206f);
            if (PlayerShip.Anchored)
            {
                if (PlayerShip.DomeMax > 0f) HudSkin.DrawBar(new Rect(chipX, 46f, 150f, 6f), PlayerShip.Dome01, new Color(0.7f, 0.95f, 1f));
                Chip(ref chipX, 16, Keys.Prompt(Key.Anchor, "ANCHORED", "  "), HudSkin.Amber);
            }
            if (PlayerShip.ArmorMode) Chip(ref chipX, 16, Keys.Prompt(Key.Armor, "ARMOR UP", "  "), HudSkin.Good);
        }

        float wingH = hudWing.Length > 0 ? 24f : 0f;
        Panel(new Rect(sw - 250, 10, 240, 88 + wingH));
        GUI.Label(new Rect(sw - 238, 14, 220, 22), "CONTACTS", HudSkin.Heading);
        HudSkin.Value.normal.textColor = new Color(1f, 0.45f, 0.4f);
        StatRow(sw - 238, 36, 216, "HOSTILES", hudHostiles);
        HudSkin.Value.normal.textColor = HudSkin.Good;
        StatRow(sw - 238, 60, 216, "ALLIES", hudAllies);
        if (wingH > 0f) StatRow(sw - 238, 84, 216, "HANGAR", hudWing);
        HudSkin.Value.normal.textColor = Color.white;
        float crewH = wingH + GuiCrewList(sw - 250, 106 + wingH);
        if (Crew.On) { labelColor = HudSkin.Label.normal.textColor; Crew.Instance.Tags(DrawTag); }

        // Kill streak: multiplier and the time left to extend it.
        if (streakT > 0f && streak >= 2)
        {
            float sy = 106f + crewH;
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
        Colossus.Draw(sw, sh, uiScale, cam, panel, mapLabel);
        FleetBattle.Draw(sw, sh, uiScale, cam, panel, mapLabel);
        if (currentPlanet == null)
        {
            Sun.Draw(sw, panel, statRow);
            if (Parasol.InSight(PlayerShip)) MapLabel(Parasol.Mark, hudParasol, Parasol.Tint, -30f);
            if (Parasol.Prompt.Length > 0)
            {
                if (TouchControls.Enabled) { if (GUI.Button(new Rect(sw / 2 - 160, sh / 2 + 60, 320, 44), "DOCK FOR REPAIRS", sBtn)) Parasol.AskDock(); }
                else
                {
                    Panel(new Rect(sw / 2 - 190, sh / 2 + 60, 380, 38));
                    GUI.Label(new Rect(sw / 2 - 190, sh / 2 + 60, 380, 38), Parasol.Prompt, sMed);
                }
            }
        }
        Boarding.Draw(sh, uiScale, cam);
        Vector3 job;
        if (Teamwork.Range.Length > 0 && Teamwork.Mark(out job)) MapLabel(job, Teamwork.Range, HudSkin.Amber);

        DrawTurboBar(TouchControls.Enabled ? Mathf.Max(sw, 960f) : sw, sh); // clear of the radar in a phone's left corner
        DrawAbilityBar(sw, sh);
        DrawMissileWarning(sw, sh);
        if (Carrier.Instance != null && Carrier.Instance.CanRefit(PlayerShip))
        {
            if (GUI.Button(new Rect(sw / 2 - 160, sh / 2 + 60, 320, 44),
                Keys.Prompt(Key.Use, "REFIT AT THE HANGAR"), sBtn))
            { SFX.Ui(SFX.Id.Click); EnterBuild(false); }
        }

        if (Campaign.Instance != null)
            Campaign.Instance.DrawHud(sw, sh, sSmall, sMed, panel, uiScale, cam);

        GuiJob(sw, sh);
        if (surface != null && surface.Race != null) surface.Race.Draw(sw, sh, uiScale, cam, panel, mapLabel);
        if (nearGate != null && !Race.On)
            MapLabel(nearGate.transform.position + cam.transform.up * nearGate.Radius * 1.2f, hudGate, Gate.Tint, -30f);
        DrawRadar(sw, sh);
        GuiLode();
        Gather.Draw(sw, sh, panel);
        DrawHelp(sh);
        if (PlayerStranded) GuiStranded(sw, sh);
        if (landNote.Length > 0 && !PlayerStranded)
        {
            if (TouchControls.Enabled)
            { if (GUI.Button(new Rect(sw / 2 - 110, sh * 0.16f, 220, 42), surface != null ? "LAND" : "DOCK", sBtn)) StepOut(); }
            else
            {
                sSmall.alignment = TextAnchor.UpperCenter;
                GUI.Label(new Rect(sw / 2 - 160, sh / 2 + 92, 320, 26), landNote, sSmall);
                sSmall.alignment = TextAnchor.UpperLeft;
            }
        }
        GuiClickToSteer(sw, sh);
    }

    // The outcrop you are nearly at, by name.
    void GuiLode()
    {
        var l = surface != null && surface.Lodes != null && !Race.On ? surface.Lodes.Close : null;
        if (l == null || l.go == null || surface.Lodes.CloseBy > 320f) return;
        var kind = Loot.Lodes[(int)l.form];
        MapLabel(l.go.transform.position + Vector3.up * 8f * l.size, kind.name, Lodes.Tint(l), -28f);
    }

    void GuiClickToSteer(float sw, float sh)
    {
        if (!Web.NeedsClick) return;
        Panel(new Rect(sw / 2 - 150, sh / 2 + 70, 300, 44));
        GUI.Label(new Rect(sw / 2 - 150, sh / 2 + 70, 300, 44), "CLICK TO STEER", sMed);
    }

    // Lead reticle: for the nearest hostile roughly ahead, mark where a bolt
    // fired NOW would meet them — put the crosshair on the diamond, not the ship.
    void DrawLeadReticle(float sw, float sh)
    {
        if (PlayerShip == null || PlayerShip.Body == null) return;
        Vector3 myPos = PlayerShip.transform.position;
        Ship best = PlayerShip.Locked;
        bool held = best != null;
        float bestAngle = 32f;
        if (!held) foreach (var s in Ships)
        {
            if (s == null || s.faction != Faction.Enemy || s.Body == null) continue;
            Vector3 to = s.transform.position - myPos;
            if (to.sqrMagnitude > 300f * 300f) continue;
            float ang = Vector3.Angle(PlayerShip.transform.forward, to);
            if (ang < bestAngle) { bestAngle = ang; best = s; }
        }
        if (best == null || best.Body == null) return;

        // Auto-aim has it: corners round the ship, bright once the guns can reach.
        if (held)
        {
            Vector3 at = cam.WorldToScreenPoint(best.transform.position);
            if (at.z > 0f)
            {
                float r = Mathf.Clamp(best.HullSize.magnitude * 0.75f / at.z * cam.pixelHeight / (2f * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad)) / uiScale, 16f, 130f);
                bool bears = Vector3.Angle(PlayerShip.transform.forward, best.transform.position - myPos) < Targeting.Swing;
                Corners(at.x / uiScale, sh - at.y / uiScale, r, bears ? new Color(1f, 0.35f, 0.25f, 0.95f) : new Color(1f, 0.75f, 0.4f, 0.6f));
            }
        }

        Vector3 relPos = best.transform.position - myPos;
        Vector3 relVel = Targeting.Moving(best) - Targeting.Moving(PlayerShip);
        float t;
        if (!Targeting.Lead(relPos, relVel, PlayerShip.BoltSpeed, out t) || t > 5f) return;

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

    // ── Missiles after you ───────────────────────────────────────────────────

    float lockedT, beepT;
    Missile chaser;
    float chaserFar;
    string warnText = "", missileText = "", flareText = "", dodgeText = "";
    int warnKey = -1, stockKey = -1;

    public void OnLocked() { lockedT = 0.3f; }

    // The tone speeds up as it closes. From Update.
    void TickWarning(float dt)
    {
        var ship = PlayerShip;
        lockedT -= dt;
        chaser = ship != null && Foot == null ? Missile.After(ship, out chaserFar) : null;
        if (ship == null) return;
        beepT -= dt;
        if (chaser != null && beepT <= 0f)
        {
            beepT = Mathf.Lerp(0.09f, 0.45f, chaserFar / 350f);
            SFX.Ui(SFX.Id.Alert, 0.8f);
        }
        else if (chaser == null && lockedT > 0f && beepT <= 0f) { beepT = 0.6f; SFX.Ui(SFX.Id.Alert, 0.4f, 0.67f); }

        int key = chaser != null ? 10 + Mathf.RoundToInt(chaserFar / 10f) : lockedT > 0f ? 1 : 0;
        if (key != warnKey)
        {
            warnKey = key;
            warnText = key >= 10 ? "MISSILE  " + (key - 10) * 10 + " m" : key == 1 ? "THEY ARE LOCKING ON" : "";
        }
        int stock = Keys.Version * 1000000 + ship.Flares * 10000 + ship.MissilesReady * 100 + ship.LauncherCount;
        if (stock != stockKey)
        {
            stockKey = stock;
            dodgeText = Keys.Name(Key.Flares, "FLR") + " for flares, or turn hard";
            flareText = "FLARES  " + Keys.Name(Key.Flares) + "   " + ship.Flares;
            missileText = "MISSILES  " + Keys.Name(Key.Missile) + "   " + ship.MissilesReady + " / " + ship.LauncherCount;
            TouchControls.Stock("FLR " + ship.Flares, ship.HasMissiles ? "MSL " + ship.MissilesReady : "MSL");
        }
    }

    void DrawMissileWarning(float sw, float sh)
    {
        if (PlayerShip == null) return;
        // What is left, beside the shields. On a phone the buttons themselves say.
        var st = HudSkin.Label;
        st.alignment = TextAnchor.UpperRight;
        float x = sw / 2f - 422f, y = sh - 42f;
        st.normal.textColor = PlayerShip.Flares > 0 ? HudSkin.Dim : HudSkin.Warn;
        if (!TouchControls.Enabled) GUI.Label(new Rect(x, y, 160f, 22f), flareText, st);
        if (PlayerShip.HasMissiles && !TouchControls.Enabled)
        {
            st.normal.textColor = PlayerShip.MissilesReady > 0 ? HudSkin.Good : HudSkin.Dim;
            GUI.Label(new Rect(x, y - 20f, 160f, 22f), missileText, st);
        }
        st.normal.textColor = HudSkin.Dim;
        st.alignment = TextAnchor.UpperLeft;
        if (warnText.Length == 0) return;

        bool real = chaser != null, blink = Time.unscaledTime % 0.3f < 0.2f;
        Color col = real ? new Color(1f, 0.25f, 0.2f) : HudSkin.Amber;
        float cx = sw / 2f, cy = sh / 2f;
        if (real)
        {
            // Red round the rim, and an arrow toward it.
            GUI.color = new Color(1f, 0.15f, 0.1f, blink ? 0.4f : 0.22f);
            GUI.DrawTexture(new Rect(0f, 0f, sw, 7f), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(0f, sh - 7f, sw, 7f), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(0f, 0f, 7f, sh), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(sw - 7f, 0f, 7f, sh), Texture2D.whiteTexture);
            Vector3 local = cam.transform.InverseTransformDirection(chaser.transform.position - PlayerShip.transform.position);
            var m = GUI.matrix;
            GUIUtility.RotateAroundPivot(Mathf.Atan2(local.x, local.y) * Mathf.Rad2Deg, new Vector2(cx, cy));
            GUI.color = col;
            for (int i = 0; i < 5; i++) GUI.DrawTexture(new Rect(cx - 3f - i * 3.5f, cy - 128f + i * 4f, 6f + i * 7f, 4f), Texture2D.whiteTexture);
            GUI.matrix = m;
            GUI.color = Color.white;
        }
        if (real && !blink) return;
        sMed.normal.textColor = col;
        GUI.Label(new Rect(cx - 220f, cy - 190f, 440f, 32f), warnText, sMed);
        sMed.normal.textColor = Color.white;
        if (!real) return;
        sSmall.alignment = TextAnchor.UpperCenter;
        GUI.Label(new Rect(cx - 220f, cy - 160f, 440f, 24f), PlayerShip.Flares > 0 ? (TouchControls.Enabled ? "FLR, or turn hard" : dodgeText) : "No flares: turn hard across it", sSmall);
        sSmall.alignment = TextAnchor.UpperLeft;
    }

    public static void Corners(float x, float y, float r, Color col)
    {
        GUI.color = col;
        float arm = r * 0.45f;
        for (int i = 0; i < 4; i++)
        {
            float sx = i % 2 == 0 ? -1f : 1f, sy = i < 2 ? -1f : 1f, cx = x + sx * r, cy = y + sy * r;
            GUI.DrawTexture(new Rect(sx < 0f ? cx : cx - arm, cy - 1f, arm, 2f), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(cx - 1f, sy < 0f ? cy : cy - arm, 2f, arm), Texture2D.whiteTexture);
        }
        GUI.color = Color.white;
    }

    // A small rounded status chip (mode indicators under the flight panel).
    void Chip(ref float x, float y, string text, Color col, float w = 150f)
    {
        const float h = 26f;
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
        GUI.Label(new Rect(x, y - 24, w, 22), PlayerShip.TurboActive ? "TURBO" : Keys.Prompt(Key.Turbo, "TURBO"), st);
        // Shields, left of the turbo bar: the basic one, and the projectors' pool
        // above it when there are any. They go from the top down.
        if (PlayerShip.FieldMax > 0f || PlayerShip.ShieldMax > 0f)
        {
            float sw2 = 120f, sx = x - sw2 - 16f, basic = PlayerShip.Field01;
            HudSkin.DrawBar(new Rect(sx, y, sw2, h), basic, Color.Lerp(new Color(1f, 0.5f, 0.3f), new Color(0.35f, 0.7f, 0.95f), basic));
            if (PlayerShip.ShieldMax > 0f)
                HudSkin.DrawBar(new Rect(sx, y - 11f, sw2, 8f), PlayerShip.Shield01, new Color(0.7f, 0.95f, 1f));
            st.normal.textColor = basic <= 0.02f ? HudSkin.Warn : HudSkin.Dim;
            GUI.Label(new Rect(sx, y - (PlayerShip.ShieldMax > 0f ? 34 : 24), sw2, 22), "SHIELD", st);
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
        if (ship.Gear != null && ship.Gear.Any) DrawGear(ship.Gear, sw, sh);
        if (!ship.HasBlink && !ship.HasFlip && !ship.HasCharge && !ship.HasDodge) return;

        float x = sw / 2f + 128f, y = sh - 34f;
        if (ship.HasBlink) { AbilityPip(ref x, y, Keys.Name(Key.Blink, "BLNK"), ship.BlinkReady01, new Color(0.78f, 0.45f, 1f)); }
        if (ship.HasDodge) { AbilityPip(ref x, y, TouchControls.Enabled ? "SIDE" : SideKeys(), ship.DodgeReady01, new Color(0.4f, 0.95f, 0.8f)); }
        if (ship.HasFlip)  { AbilityPip(ref x, y, Keys.Name(Key.Flip, "FLIP"), ship.FlipReady01, new Color(1f, 0.72f, 0.25f)); }
        if (ship.HasCharge)
        {
            float c = ship.Charge01;
            AbilityPip(ref x, y, Keys.Name(Key.Charge, "CHG"), c, c >= 1f ? Color.white : new Color(1f, 0.55f, 0.2f));
        }
    }

    // The tools aboard, in the middle just above the bars.
    void DrawGear(Gear g, float sw, float sh)
    {
        const float w = 92f, step = 100f;
        int n = 0;
        for (int i = 0; i < Gear.Kinds; i++) if (g.Has(i)) n++;
        float x = sw / 2f - (n * step - 8f) / 2f, y = sh - 74f;
        var st = HudSkin.Label;
        st.alignment = TextAnchor.UpperCenter;
        for (int i = 0; i < Gear.Kinds; i++)
        {
            if (!g.Has(i)) continue;
            float full = g.Ready01(i);
            Color c = Gear.Tint((Gear.Kind)i);
            HudSkin.DrawBar(new Rect(x, y, w, 7f), full, full >= 1f || g.Busy(i) ? c : c * 0.55f);
            st.normal.textColor = g.Busy(i) ? Color.white : full >= 1f ? c : HudSkin.Dim;
            GUI.Label(new Rect(x - 4f, y - 24f, w + 8f, 24f), Keys.Prompt(Key.Laser + i, Gear.Labels[i], "  "), st);
            x += step;
        }
        st.normal.textColor = HudSkin.Dim;
        st.alignment = TextAnchor.UpperLeft;
    }

    void AbilityPip(ref float x, float y, string key, float fill, Color col)
    {
        const float w = 38f, h = 12f;
        HudSkin.DrawBar(new Rect(x, y, w, h), fill, fill >= 1f ? col : col * 0.5f);
        var st = HudSkin.Value;
        st.alignment = TextAnchor.UpperCenter;
        st.normal.textColor = fill >= 1f ? col : HudSkin.Dim;
        HudSkin.OneLine(new Rect(x - 3f, y - 23f, w + 6f, 20f), key, st);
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
        const float range = 260f;
        float R = TouchControls.Enabled ? 96f : 112f; // a phone has the flight panel right above
        // On touch the right corner belongs to the fire and ability buttons.
        Vector2 c = new Vector2(TouchControls.Enabled ? R + 16f : sw - 142f, sh - R - (TouchControls.Enabled ? 16f : 30f));

        radarRect = new Rect(c.x - R - 10, c.y - R - 10, (R + 10) * 2, (R + 10) * 2);
        GUI.DrawTexture(radarRect, radarTex);
        if (!TouchControls.Enabled && Event.current.type == EventType.MouseDown && // touch has a MAP button
            radarRect.Contains(Event.current.mousePosition)) ToggleMap();

        foreach (var s in Ships)
        {
            if (s == null || s == PlayerShip && Foot == null) continue;
            Color col = s == PlayerShip ? new Color(0.45f, 0.95f, 1f) : s.faction == Faction.Enemy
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
            Vector2 up = RadarPoint(Sun.Centre, range, R, out bool sunFar);
            Blip(c, up, Sun.Tint, sunFar ? 11f : 14f, 1f);
            if (Parasol.InSight(PlayerShip))
                Blip(c, RadarPoint(Parasol.At, range, R, out bool homeFar), Parasol.Tint, homeFar ? 8f : 11f, 1f);
            if (Carrier.Instance != null)
            {
                Vector2 cp = RadarPoint(Carrier.Instance.transform.position, range, R, out bool carFar);
                Blip(c, cp, new Color(0.3f, 0.9f, 1f), carFar ? 8f : 11f, 0.95f);
            }
        }

        Vector3 fleetAt;
        if (currentPlanet == null && FleetBattle.Marker(out fleetAt))
            Blip(c, RadarPoint(fleetAt, range, R, out bool fleetFar), new Color(1f, 0.3f, 0.2f), fleetFar ? 10f : 14f, 1f);

        // Gates: violet, on the radar whenever one is in reach.
        if (nearGate != null)
        {
            Vector2 gp = RadarPoint(nearGate.transform.position, range, R, out bool gateFar);
            Blip(c, gp, Gate.Tint, gateFar ? 8f : 11f, 1f);
        }

        // Towns: warm squares, the capital larger and always on the rim.
        if (surface != null)
            foreach (var t in surface.Towns)
            {
                bool capital = t == surface.Capital;
                Vector2 tp = RadarPoint(t.transform.position, range, R, out bool townFar);
                if (!townFar || capital)
                    Blip(c, tp, new Color(1f, 0.85f, 0.55f), capital ? 11f : t.Minor ? 5f : 8f, townFar ? 0.6f : 0.9f);
            }
        if (surface != null)
            foreach (var l in surface.Landmarks)
            {
                Vector2 lp = RadarPoint(l.transform.position, range, R, out bool rockFar);
                if (!rockFar) Blip(c, lp, new Color(0.75f, 0.7f, 0.6f), 6f, 0.8f);
            }

        // Outcrops, in the colour of what is in them; the nearest pinned to the rim.
        if (surface != null && surface.Lodes != null)
            foreach (var l in surface.Lodes.Shown)
            {
                if (l.Bare) continue;
                Vector2 rp = RadarPoint(l.go.transform.position, range, R, out bool lodeFar);
                if (!lodeFar || l == surface.Lodes.Close) Blip(c, rp, Lodes.Tint(l), lodeFar ? 5f : 7f, lodeFar ? 0.7f : 1f);
            }

        Vector3 beast;
        if (Colossus.Marker(out beast))
            Blip(c, RadarPoint(beast, range, R, out bool beastFar), new Color(1f, 0.4f, 0.15f), beastFar ? 10f : 15f, 1f);
        if (surface != null && surface.Race != null)
            for (int i = 0; i < surface.Race.Blips; i++)
            {
                float size;
                Vector2 rp = RadarPoint(surface.Race.BlipAt(i, out size), range, R, out bool ringFar);
                Blip(c, rp, Race.Tint, size, ringFar ? 0.7f : 1f);
            }

        if (surface != null && surface.Jobs != null)
        {
            Vector3 work;
            if (surface.City != null)
                for (int i = 0; i < surface.City.RiderCount; i++)
                    Blip(c, RadarPoint(surface.City.RiderAt(i), range, R, out bool lawFar), new Color(1f, 0.25f, 0.2f), 9f, lawFar ? 0.5f : 1f);
            if (surface.Jobs.Target(out work)) Blip(c, RadarPoint(work, range, R, out bool workFar), Jobs.Tint, 12f, 1f);
            else if (Campaign.Instance == null || !Campaign.Instance.Active)
                foreach (var o in surface.Jobs.Offers)
                    if (o.placed && !o.Done)
                    {
                        Vector2 op = RadarPoint(surface.Jobs.Here(o.at), range, R, out bool offerFar);
                        Blip(c, op, Jobs.Tint, offerFar ? 6f : 10f, offerFar ? 0.5f : 1f);
                    }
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

        // The pin dropped on the planet map.
        Vector3 pinAt;
        string pinName;
        if (surface != null && SurfaceMap.Waypoint(surface, out pinAt, out pinName))
        {
            bool pinFar;
            Vector2 wp = RadarPoint(pinAt, range, R, out pinFar);
            Blip(c, wp, new Color(1f, 0.42f, 0.85f), pinFar ? 9f : 12f, 1f);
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
        if (!TouchControls.Enabled) GUI.Label(new Rect(c.x - 80, c.y + R - 40, 160, 26), Keys.Prompt(Key.Map, "map"), sSmall);
        sSmall.normal.textColor = new Color(0.45f, 0.95f, 1f);
        sSmall.alignment = TextAnchor.UpperLeft;
    }

    Vector2 RadarPoint(Vector3 world, float range, float radius, out bool clamped)
    {
        Vector3 local = Foot != null
            ? Quaternion.Euler(0f, -RadarHeading, 0f) * (world - Focus.position)
            : PlayerShip.transform.InverseTransformPoint(world);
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
        if (surface != null)
        {
            if (SurfaceMap.For(surface, currentPlanet).Draw(sw, sh)) ToggleMap();
            return;
        }
        Panel(new Rect(10, 10, 360, 66));
        GUI.Label(new Rect(22, 16, 340, 26), "SYSTEM MAP", sSmall);
        GUI.Label(new Rect(22, 40, 340, 26), TouchControls.Enabled ? "Drag — orbit  ·  Pinch — zoom" : "Drag — orbit · Scroll — zoom · Esc — close", sSmall);
        if (GUI.Button(new Rect(sw - 160, 10, 150, 40), "CLOSE", sBtn)) { SFX.Ui(SFX.Id.Click); ToggleMap(); return; }

        if (currentPlanet == null)
        {
            foreach (var def in planetDefs)
                MapLabel(def.spacePos, def.name, def.radarColor);
            foreach (var poi in pois)
                MapLabel(poi.pos, poi.name, new Color(0.7f, 0.75f, 0.8f));
            if (Carrier.Instance != null)
                MapLabel(Carrier.Instance.transform.position, "CARRIER", new Color(0.3f, 0.9f, 1f));
            MapLabel(Sun.Centre, hudSun, Sun.Tint);
            Vector3 fleetAt;
            if (FleetBattle.Marker(out fleetAt)) MapLabel(fleetAt, "LEGION WARSHIP", new Color(1f, 0.4f, 0.3f));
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
            showHelp ? Keys.Prompt(Key.Help, "hide controls") : Keys.Prompt(Key.Help, "show controls"), sSmall);

        if (!showHelp) return;
        WriteHelp(Foot != null);
        const float wide = 300f;
        float tall = Mathf.Max(helpTall.x, helpTall.y), top = sh - 60f - tall;
        Panel(new Rect(10, top - 10f, helpMore.Length > 0 ? wide * 2f + 34f : wide + 20f, tall + 20f));
        GUI.Label(new Rect(22, top, wide, tall), helpText, sSmall);
        if (helpMore.Length > 0) GUI.Label(new Rect(22 + wide + 12f, top, wide, tall), helpMore, sSmall);
    }

    string sideKeys;
    int sideVersion = -1;
    string SideKeys()
    {
        if (sideVersion != Keys.Version) { sideVersion = Keys.Version; sideKeys = Keys.Name(Key.Left) + "·" + Keys.Name(Key.Right); }
        return sideKeys;
    }

    string helpText = "", helpMore = ""; // two columns, or one on foot
    Vector2 helpTall;
    int helpKey = -1;

    // Written when the panel opens or the keys change, not every frame.
    void WriteHelp(bool walking)
    {
        int key = Keys.Version * 2 + (walking ? 1 : 0);
        if (key == helpKey) return;
        helpKey = key;
        System.Func<Key, string> k = Keys.Name;
        string move = k(Key.Ahead) + " " + k(Key.Left) + " " + k(Key.Back) + " " + k(Key.Right);
        helpText = walking
            ? move + " — walk      Mouse — look\n" +
              k(Key.Run) + " — run\n" +
              k(Key.Jump) + " — jump; hold: jetpack\n" +
              k(Key.Stun) + " — stunner\n" +
              k(Key.Bike) + " — speeder bike, on and off\n" +
              k(Key.Use) + " — talk, or board your ship\n" +
              k(Key.Call) + " — call the ship to you\n" +
              k(Key.Map) + " — map\n" +
              "Esc — pause menu"
            : k(Key.Ahead) + " / " + k(Key.Back) + " — throttle\n" +
              "Mouse or " + k(Key.Left) + " / " + k(Key.Right) + " — turn\n" +
              k(Key.RollLeft) + " / " + k(Key.RollRight) + " — roll\n" +
              k(Key.Boost) + " — boost      " + k(Key.Brake) + " — brake\n" +
              k(Key.Turbo) + " — turbo (drains the heat bar)\n" +
              k(Key.Anchor) + " — anchor: lock dead still, and\n" +
              "     raise the dome (Core Mk II)\n" +
              k(Key.Armor) + " — armor mode: plating soaks\n" +
              "     all hits until it breaks\n" +
              k(Key.Left) + " or " + k(Key.Right) + " twice — sidestep (RCS Mk II)\n" +
              k(Key.Blink) + " — blink jump (Thruster Mk III)\n" +
              k(Key.Flip) + " — 180 flip (RCS Mk III)\n" +
              k(Key.View) + " — chase / rear / free camera\n" +
              k(Key.Map) + " — map      Esc — pause menu\n" +
              k(Key.Land) + " — land and step out\n" +
              k(Key.Landing) + " — landing gear down / up\n" +
              "Change any key in Settings.";
        helpMore = walking ? "" :
              k(Key.Fire) + " — fire\n" +
              k(Key.AutoAim) + " — auto-aim on / off\n" +
              k(Key.Missile) + " — missile      " + k(Key.Flares) + " — flares\n" +
              k(Key.Laser) + " laser   " + k(Key.Web) + " web   " + k(Key.Tether) + " tether   " + k(Key.Pulse) + " pulse:\n" +
              "     tools, if you fitted them\n" +
              "     (tether again: let go, throw)\n" +
              k(Key.Charge) + " — hold: charged shot (Gun Mk III)\n" +
              k(Key.Hail) + " — hail a nearby ship or post\n" +
              k(Key.Yes) + " / " + k(Key.No) + " — answer when asked\n\n" +
              "Amber pods repair a lost block.\n" +
              "Radar: top = your nose; blips on\n" +
              "the rim are far away.\n" +
              "Violet rings are jump gates.\n" +
              "The sun pulls, burns, and keeps.\n" +
              "Fly into a planet's clouds to enter\n" +
              "it, climb above them to leave.";
        helpTall = new Vector2(sSmall.CalcHeight(new GUIContent(helpText), 300f),
                               helpMore.Length > 0 ? sSmall.CalcHeight(new GUIContent(helpMore), 300f) : 0f);
    }

    void GuiStranded(float sw, float sh)
    {
        Panel(new Rect(sw / 2 - 330, sh - 250, 660, 182));
        sMed.fontSize = 20;
        sMed.normal.textColor = new Color(1f, 0.55f, 0.25f);
        GUI.Label(new Rect(sw / 2 - 320, sh - 242, 640, 40), "STRANDED — ALL ENGINES DESTROYED", sMed);
        sMed.normal.textColor = Color.white;
        GUI.Label(new Rect(sw / 2 - 320, sh - 204, 640, 76),
            Sun.Near(PlayerShip.transform.position) ? "Nothing to climb out with, and the sun is pulling. Respawn: the core gets towed back to the shipyard and your score carries over." :
            "You can't die out here. Guns and RCS still answer — fight on, or respawn: " +
            "the core gets towed back to the shipyard and your score carries over.", sMed);
        sMed.fontSize = 24;
        if (GUI.Button(new Rect(sw / 2 - 105, sh - 122, 210, 44), Keys.Prompt(Key.Call, "RESPAWN"), sBtn))
        { SFX.Ui(SFX.Id.Click); EnterBuild(false); }
    }
}
