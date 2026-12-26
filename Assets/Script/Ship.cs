using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public enum Faction { Player, Ally, Enemy }

// A flyable block-built ship. Physics model:
//  - Mass and center of mass are the mass-weighted sum of the blocks.
//  - The collider is the convex hull of all blocks (PhysX cooks the combined
//    cube mesh into a convex hull — dynamic MeshColliders must be convex).
//    A capital ship (Big) is boxes instead (HullBoxes), so its decks are decks,
//    and is drawn in chunks (HullSkin) rather than block by block.
//  - Each Thruster block pushes along ship-forward AT ITS OWN POSITION via
//    AddForceAtPosition, so engines mounted off the center-of-mass line
//    genuinely torque the ship — and more thrusters mean more total force.
//  - Steering torque comes from RCS blocks; authority grows with every pod
//    and with its lever arm from the center of mass.
//  - Blocks have hit points (Armor soaks several hits). The Core is
//    indestructible: the player never dies, but a ship with no thrusters
//    left is stranded.
public class Ship : MonoBehaviour
{
    public Faction faction;

    // Inputs, written every frame by PlayerController or NPCController.
    [HideInInspector] public float   ThrustInput;  // -1..1 (reverse at half power)
    [HideInInspector] public Vector3 TorqueInput;  // pitch, yaw, roll, each -1..1
    [HideInInspector] public bool    Boost;
    [HideInInspector] public bool    Brake;
    [HideInInspector] public bool    Turbo;        // hold to burn heat for raw speed
    [HideInInspector] public string  missionTag = ""; // set by Campaign; exempt from scene-swap despawn
    [HideInInspector] public int     scoreValue = 500; // bounty paid when destroyed
    [HideInInspector] public bool    Invulnerable;     // story cast: sparks, never breaks, never a target
    // Play with friends (Crew): somebody else flies or runs this one. It takes no
    // damage here, only reports it; Drift is how it moves, for aim and effects.
    [HideInInspector] public bool    Remote;
    [HideInInspector] public Vector3 Drift;
    [HideInInspector] public int     NetId;       // of an NPC run here, once told to the others
    [HideInInspector] public int     HitBy = -1;  // the friend whose shot landed last
    [HideInInspector] public float   PlayerHitTime = -99f; // when the local player's bolt last landed (streaks)

    public float LastHitTime { get; private set; } = -99f; // any hit: the AI jinks off it
    public float BoltSpeed { get; private set; } = 90f;    // fastest weapon aboard, for lead math

    public ShipBlueprint Blueprint => bp;              // the LIVE hull, blocks lost and all

    const float ThrustPerBlock = 220f;
    const float BoostMult      = 1.9f;
    const float TorqueScale    = 26f;
    public const float MaxSpeed   = 55f;
    public const float TurboSpeed = 450f; // long hops across a wide system
    const float TurboAccel   = 300f, BigTurbo = 110f; // m/s2
    const float SpoolTime    = 2.2f; // seconds for a drive to reach full thrust
    const float FireInterval = 0.24f;

    // ── Mk III active abilities ──────────────────────────────────────────────
    // Tiers are not just stat bumps: Mk III hardware unlocks a manoeuvre.
    const float BlinkDistance = 70f,  BlinkCooldown = 7f;
    const float FlipCooldown  = 4f;
    public const float DodgeKick = 36f; // m/s sideways: enough to slip a missile 40 to 70 m off
    const float DodgeCooldown = 3.5f;
    const float ChargeTime    = 1.1f; // hold alt-fire this long for a heavy bolt
    const int   ChargeDamage  = 3;
    const float ReactiveRange = 24f;

    public bool HasBlink { get; private set; }   // Thruster Mk III
    public bool HasFlip  { get; private set; }   // RCS Mk III
    public bool HasCharge { get; private set; }  // Gun Mk III
    public bool HasDodge { get; private set; }   // RCS Mk II
    public float BlinkReady01 => BlinkCooldown <= 0f ? 1f : 1f - blinkT / BlinkCooldown;
    public float FlipReady01  => FlipCooldown  <= 0f ? 1f : 1f - flipT / FlipCooldown;
    public float DodgeReady01 => 1f - dodgeT / DodgeCooldown;
    public float Charge01 => Mathf.Clamp01(chargeT / ChargeTime);
    float blinkT, flipT, dodgeT, chargeT;
    bool chargeHeld;

    public Rigidbody Body { get; private set; }
    public int BlockCount => bp.Blocks.Count;

    // ── Capital ships ────────────────────────────────────────────────────────
    // Decided by the design, so a ship shot down to the ribs is still one.
    public bool Big { get; private set; }
    HullBoxes boxes;
    HullSkin skin;
    Turrets turrets;
    public Turrets Turrets => turrets;
    public Wing Wing { get; private set; }        // its hangars; null without any
    [HideInInspector] public bool FromHangar;     // one of those fighters
    Vector3 gyro;                                 // most torque about each axis
    float spool;                                  // where the drives have got to, -1..1
    public HullSkin Skin => skin;
    public int BoxCount => boxes != null ? boxes.All.Count : 1;

    // ── Landing gear (LandingGear.cs) ────────────────────────────────────────
    LandingGear landing;                                 // null until there is any aboard
    public bool HasLanding => landing != null && landing.Any;
    public bool LandingOn { get; private set; } = true;  // the switch
    public bool LandingDown => landing != null && landing.Down; // and whether it is working
    public float LandingShare(float g) => HasLanding ? landing.Share(g) : 0f;
    public float Stance => LandingDown ? landing.Stance : Belly; // how high its middle is when parked

    public void SetLanding(bool on)
    {
        LandingOn = on;
        if (landing != null) landing.Refit(bp);
    }

    void Legs(Vector3Int pos, BlockDef def, Transform block)
    {
        if (landing == null)
        {
            landing = new LandingGear(this);
            LandingOn = faction == Faction.Player && !Remote && GameSettings.LandingGear;
        }
        landing.Add(pos, def, block);
    }

    // Metres down from the ship's middle, or from `aside` of it, to whatever is there, and how it lies.
    public float Below(float far, out Vector3 lie, Vector3 aside = default(Vector3))
    {
        lie = Vector3.up;
        var world = GameManager.Instance != null ? GameManager.Instance.Surface : null;
        if (world == null) return float.MaxValue;
        Vector3 pos = transform.position + transform.rotation * aside;
        float down = pos.y - world.Center.y - world.HeightAt(pos);
        RaycastHit hit;
        if (!Cast(pos, Vector3.down, out hit, far, ~(1 << 2)) || hit.distance > down + 0.5f) return down;
        if (hit.normal.y > 0.9f) lie = hit.normal; // any steeper and it stands level
        return Mathf.Min(down, hit.distance);
    }

    // For cameras: 1 for anything a chase camera was made for, more for bigger.
    public float Scale => Big ? Mathf.Max(1f, HullSize.magnitude / 14f) : 1f;
    // How far the hull goes from its middle; 0 on ordinary ships, which are as good as a point.
    public float Bulk => Big ? HullSize.magnitude * 0.33f : 0f;
    public float Reach => HullSize.magnitude * 0.5f;

    // Everything the hull is solid with. Go through these, not hullCol.
    readonly List<Collider> shell = new List<Collider>();
    public List<Collider> Shell => boxes != null ? boxes.All : shell;
    public bool IsSolid { get; private set; } = true;

    public void Solid(bool on)
    {
        if (on == IsSolid) return;
        IsSolid = on;
        if (boxes != null) boxes.On(on);
        else if (hullCol != null) hullCol.enabled = on;
    }

    public void Pass(Collider c, bool through)
    {
        if (c == null || !c.enabled) return;
        foreach (var mine in Shell) if (mine != null && mine.enabled) Physics.IgnoreCollision(mine, c, through);
    }

    // A ray that sees through this ship itself. An ordinary hull is one convex
    // piece and a ray from inside it never meets it; a big one is many.
    static readonly RaycastHit[] rayHits = new RaycastHit[24];
    bool Cast(Vector3 from, Vector3 way, out RaycastHit best, float far, int mask = Physics.DefaultRaycastLayers)
    {
        if (!Big) return Physics.Raycast(from, way, out best, far, mask);
        best = default(RaycastHit);
        bool any = false;
        for (int i = Physics.RaycastNonAlloc(from, way, rayHits, far, mask) - 1; i >= 0; i--)
            if (rayHits[i].rigidbody != Body && (!any || rayHits[i].distance < best.distance)) { best = rayHits[i]; any = true; }
        return any;
    }

    // Where its pilot can stand on top of it, in ship space.
    public bool HasDeck { get; private set; }
    public Vector3 Deck { get; private set; }

    // Metres across, up and along, for framing the ship on camera.
    public Vector3 HullSize { get; private set; } = Vector3.one;
    // From the pivot down to the lowest plate: how high it sits when parked level.
    public float Belly { get; private set; } = 0.5f;

    int deckFor = -1;
    void Measure()
    {
        var b = new Bounds(Vector3.zero, Vector3.one);
        float low = 0f;
        foreach (var cell in bp.Blocks.Keys)
        {
            Vector3 at = bp.At(cell);
            b.Encapsulate(new Bounds(at, Vector3.one));
            low = Mathf.Min(low, at.y);
        }
        HullSize = b.size;
        Belly = 0.5f - low;
        if (!Big || faction == Faction.Enemy || Remote || deckFor == bp.Version) return;
        deckFor = bp.Version;
        Vector3 at_;
        HasDeck = HullBoxes.Deck(bp, out at_);
        Deck = at_;
    }
    public int ThrusterCount => thrusters.Count;

    // ── The heavy parts (see ShipBlueprint) ──────────────────────────────────
    // The sun shield block, best one aboard (0: none), and what boost gives (m/s2):
    // between them, how low over the sun this ship can go and come back (Sun.cs).
    public int SunMark { get; private set; }
    public float BoostAccel { get; private set; }
    public int HitsLeft { get { int n = 0; foreach (var kv in hp) if (kv.Key != Vector3Int.zero) n += kv.Value; return n; } }

    // Shield: a pool of hits the bubble soaks before the hull takes any,
    // recharging one hit every ShieldRegen seconds once left alone.
    public float ShieldMax { get; private set; }
    public float Shield01 => ShieldMax > 0f ? shield / ShieldMax : 0f;
    float shield, shieldQuietT, bubbleAlpha;

    // The basic shield under it: the player's ships only, no block needed, and
    // it takes over when the projectors are drained (Progression.FieldLevel).
    public float FieldMax { get; private set; }
    public float Field01 => FieldMax > 0f ? field / FieldMax : 0f;
    float field, fieldQuietT;
    const float FieldRegen = 4.5f, FieldQuiet = 4f;

    // The core's dome (Progression.CoreMark): up while the ship is anchored, it
    // stops hostile fire crossing in from outside, over anyone sheltering there.
    public static Ship Dome { get; private set; } // the player's, while it holds
    public float DomeMax { get; private set; }
    public float DomeRadius { get; private set; }
    public float Dome01 => DomeMax > 0f ? dome / DomeMax : 0f;
    float dome, domeQuietT, domeAlpha, pace = 1f;
    const float DomeRegen = 2.5f, DomeQuiet = 5f;
    Renderer domeRend;
    Material domeMat;

    // A better shield or core has just been fitted.
    public void FitField()
    {
        FitCore();
        FieldMax = faction == Faction.Player ? Progression.FieldHits(Progression.FieldLevel) : 0f;
        field = FieldMax;
        if (bubble != null) bubble.gameObject.SetActive(ShieldMax > 0f || FieldMax > 0f);
    }
    const float ShieldRegen = 3f, ShieldQuiet = 2.5f;
    Renderer bubble;
    Material bubbleMat;
    // Reactors: extra thrust for every engine aboard (capped at +100%).
    float reactorBonus;
    // Cannons: their own slow cycle, interleaved with the guns.
    readonly List<Mount> cannons = new List<Mount>();
    float cannonNext;
    // Launchers, each with its own reload; and flares, which every ship carries.
    readonly List<Mount> launchers = new List<Mount>();
    readonly Dictionary<Vector3Int, float> loadedAt = new Dictionary<Vector3Int, float>();
    public const int FlareMax = 3;
    const float FlareReload = 9f;
    float flares = FlareMax, flareGap;
    public int Flares => Mathf.FloorToInt(flares + 0.001f);
    public bool HasMissiles => launchers.Count > 0;
    public int LauncherCount => launchers.Count;
    public int MissilesReady { get { int n = 0; foreach (var l in launchers) if (Loaded(l)) n++; return n; } }
    bool Loaded(Mount l) { float t; return !loadedAt.TryGetValue(l.pos, out t) || Time.time >= t; }
    int cannonIndex;

    // Turbo endurance: each engine adds seconds to the heat pool — Mk I 4 s,
    // Mk II 10 s. Regenerates at half rate when not burning.
    public bool  TurboActive { get; private set; }
    public float Heat01 => heatCapacity > 0f ? heat / heatCapacity : 0f;
    float heat = -1f, heatCapacity;
    float turboCut; // brief no-fire window after dropping out of turbo

    // Anchor lock: the ship becomes kinematic — parked dead still against
    // gravity, weapon impulses, everything. Guns still answer (turret mode).
    public bool Anchored { get; private set; }

    // Armor mode: while raised, every hit is redirected to the nearest Armor
    // block — a shield that holds until your plating is shot away.
    public bool ArmorMode { get; private set; }

    public void SetAnchored(bool on)
    {
        if (Body == null || on == Anchored) return;
        Anchored = on;
        Body.isKinematic = on;
        if (rising > 0f) { rising = 0f; Solid(true); }
        spool = 0f;
        berth = on ? Under() : null;
        if (berth != null) { berthAt = berth.InverseTransformPoint(transform.position); berthTurn = Quaternion.Inverse(berth.rotation) * transform.rotation; }
        if (!on) Body.WakeUp();
        FX.Flash(transform.position, FX.Accent(faction), 2.5f, 0.25f);
        SFX.Ui(SFX.Id.Clank, 0.8f, on ? 1f : 1.3f);
        if (on && dome >= 1f) { domeAlpha = 0.8f; SFX.Ui(SFX.Id.ShieldUp, 0.6f, 0.7f); }
    }

    // Set down on a friend's big ship and anchored: it carries us along.
    Transform berth;
    Vector3 berthAt;
    Quaternion berthTurn;
    Ship leaning;           // whose hull we are touching

    Transform Under() => !Remote && !Big && leaning != null && leaning.Big && Time.time - touchTime < 1f ? leaning.transform : null;

    void Ride()
    {
        if (berth == null || !Anchored) return;
        transform.SetPositionAndRotation(berth.TransformPoint(berthAt), berth.rotation * berthTurn);
        Body.position = transform.position;
        Body.rotation = transform.rotation;
    }

    int MarkOfCore => faction == Faction.Player ? Progression.CoreMark : 1;

    void FitCore()
    {
        int mark = MarkOfCore;
        pace = Progression.CorePace(mark);
        DomeRadius = Big ? Mathf.Max(Progression.DomeRadius(mark), Reach + 6f) : Progression.DomeRadius(mark);
        dome = DomeMax = Progression.DomeHits(mark);
        if (domeRend != null) domeRend.transform.localScale = Vector3.one * DomeRadius;
        GameObject core;
        if (!blockObjs.TryGetValue(Vector3Int.zero, out core) || coreMark == mark) return;
        if (coreMark > 0) // bought with the ship out here: swap the block for the new one
        {
            foreach (Transform part in core.transform) Destroy(part.gameObject);
            coreRend = bodyRends[Vector3Int.zero] = BlockVisuals.Attach(core.transform, new BlockDef(BlockType.Core, mark), faction, Vector3Int.zero);
        }
        coreMark = mark;
    }
    int coreMark; // what the block looks like now

    void TickDome(float dt)
    {
        if (domeQuietT > 0f) domeQuietT -= dt;
        else if (dome < DomeMax) dome = Mathf.Min(DomeMax, dome + dt / DomeRegen);
        bool up = Anchored && dome >= 1f;
        if (up) Dome = this;
        else if (Dome == this) Dome = null;

        // Bright as it goes up or is struck, then faint.
        domeAlpha = Mathf.MoveTowards(domeAlpha, up ? 0.16f : 0f, dt * 0.8f);
        if (domeRend == null)
        {
            if (domeAlpha <= 0f) return;
            var go = new GameObject("Dome");
            go.transform.SetParent(transform, false);
            go.transform.localScale = Vector3.one * DomeRadius;
            go.AddComponent<MeshFilter>().sharedMesh = MeshFactory.DomeMesh();
            domeMat = new Material(Shader.Find("StarshipCraft/Glow")) { color = FX.Accent(faction) };
            domeRend = go.AddComponent<MeshRenderer>();
            domeRend.sharedMaterial = domeMat;
            domeRend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
        domeRend.enabled = domeAlpha > 0f;
        var c = domeMat.color;
        c.a = domeAlpha;
        domeMat.color = c;
    }

    // Something of theirs went from `was` to `now` this frame: did the dome stop
    // it on the way in? Whatever is already inside carries on.
    public static bool Sheltered(Vector3 was, Vector3 now, int hits)
    {
        var d = Dome;
        if (d == null) return false;
        Vector3 mid = d.transform.position;
        float r = d.DomeRadius * d.DomeRadius;
        if ((now - mid).sqrMagnitude > r || (was - mid).sqrMagnitude <= r) return false;
        d.SoakDome(mid + (was - mid).normalized * d.DomeRadius, hits);
        return true;
    }

    void SoakDome(Vector3 at, int hits)
    {
        if (hits > 0) domeQuietT = DomeQuiet;
        dome = Mathf.Max(0f, dome - hits);
        domeAlpha = Mathf.Max(domeAlpha, 0.6f);
        FX.Impact(at, Color.Lerp(FX.Accent(faction), Color.white, 0.5f));
        FX.Flash(at, FX.Accent(faction), 4f, 0.2f);
        SFX.Play(SFX.Id.Zap, at, 0.9f, 0.8f);
        if (dome >= 1f) return;
        Dome = null;
        SFX.Ui(SFX.Id.ShieldDown, 0.8f, 0.8f);
        if (GameManager.Instance != null) GameManager.Instance.AnnounceMsg("DOME DOWN");
    }

    public void SetArmorMode(bool on)
    {
        if (on == ArmorMode) return;
        if (on && !HasArmor()) return; // no plating, no shield
        ArmorMode = on;
        RefreshArmorGlow();
        SFX.Ui(SFX.Id.Click, 0.8f, on ? 1.25f : 0.8f);
    }

    int plates; // armour blocks left
    bool HasArmor() => plates > 0;

    void RefreshArmorGlow()
    {
        if (skin != null) { skin.Light(ArmorMode); return; }
        foreach (var kv in bp.Blocks)
        {
            if (kv.Value.type != BlockType.Armor) continue;
            if (bodyRends.TryGetValue(kv.Key, out var r) && r != null)
            {
                var mpb = new MaterialPropertyBlock();
                if (ArmorMode) mpb.SetColor("_EmissionColor", FX.Accent(faction) * 1.3f);
                r.SetPropertyBlock(mpb);
            }
        }
    }

    // A fleet's paint on the hull and plating. Damage scorches it off.
    public void Paint(Color coat)
    {
        if (skin != null) { skin.Paint(coat); return; }
        var mpb = new MaterialPropertyBlock();
        mpb.SetColor("_Color", coat);
        Renderer r;
        foreach (var kv in bp.Blocks)
            if ((kv.Value.type == BlockType.Hull || kv.Value.type == BlockType.Armor) && bodyRends.TryGetValue(kv.Key, out r) && r != null) r.SetPropertyBlock(mpb);
    }

    struct Mount
    {
        public Vector3Int pos;
        public Vector3 at;  // on the flying ship
        public Vector3 push; // an engine's own way
        public float power; // thrust multiplier, or gun mark
        public bool drive;  // follows the spool, not the stick
    }

    ShipBlueprint bp;
    Vector3 balance; // torque per newton of thrust that cancels the designed hull's own
    readonly Dictionary<Vector3Int, GameObject> blockObjs = new Dictionary<Vector3Int, GameObject>();
    readonly Dictionary<Vector3Int, Renderer> bodyRends = new Dictionary<Vector3Int, Renderer>();
    readonly Dictionary<Vector3Int, int> hp = new Dictionary<Vector3Int, int>();
    readonly List<Mount> thrusters = new List<Mount>();
    readonly List<Mount> guns      = new List<Mount>();
    readonly List<ParticleSystem> flames  = new List<ParticleSystem>();
    readonly List<ParticleSystem> rcsJets = new List<ParticleSystem>();
    float steerAuthority;
    MeshCollider hullCol;
    Light engineLight;
    Renderer coreRend;
    MaterialPropertyBlock coreMpb;
    float nextFire;
    int gunIndex;
    float pulseT;
    AudioSource hum, roar; // the reactor, and what turbo adds
    bool wasTurbo;
    float lastBurn = -1f, lastTurn = -1f; // last emission rates written
    static MaterialPropertyBlock scorchMpb; // shared: a hit sets, applies, done

    // ── Construction ─────────────────────────────────────────────────────────

    Mount MountAt(Vector3Int cell, float power, int tilt = 0) => new Mount { pos = cell, at = bp.At(cell), push = Tilt.Push(tilt), power = power };

    Vector3 Lopsided() => bp.Weigh().twist;

    // How hard the engines drag the nose round, as a lever arm in metres.
    public float Veer => (Lopsided() + balance).magnitude;

    public void Init(ShipBlueprint blueprint, Faction f)
    {
        faction = f;
        bp = blueprint.Clone();

        Body = gameObject.AddComponent<Rigidbody>();
        Body.useGravity    = false;
        Body.drag          = 0.4f;
        Body.angularDrag   = 2.2f;
        Body.interpolation = RigidbodyInterpolation.Interpolate;

        Big = bp.Big;
        foreach (var kv in bp.Blocks) hp[kv.Key] = HpAt(kv.Key, kv.Value);
        if (Big)
        {
            Body.angularDrag = SlowTurn;
            boxes = new HullBoxes(transform, bp);
            skin = new HullSkin(transform, bp, faction, MarkOfCore);
            coreMark = MarkOfCore;
            Fit();
            if (!Remote || !Application.isPlaying) skin.Finish(); // a friend's comes together over a few frames instead
        }
        else
        {
            hullCol = gameObject.AddComponent<MeshCollider>();
            hullCol.convex = true;
            shell.Add(hullCol);
            foreach (var kv in bp.Blocks) CreateBlockObj(kv.Key, kv.Value);
        }
        RebuildPhysics();
        // Seven centimetres of lopsidedness is more than an autopilot can hold
        // against, so its hull is balanced as designed. Lose an engine and it veers.
        // Pilots balance their own: that is what the shipyard's markers are for. The
        // jets hold what the yard calls straight, and only what is over that veers.
        var hull = bp.Weigh();
        balance = -(faction == Faction.Player ? Vector3.ClampMagnitude(hull.twist, Balance.Slack * hull.push) : hull.twist);

        if (faction == Faction.Player) { hum = SFX.Loop(transform); roar = SFX.Loop(transform, SFX.Id.Rush); }

        // One shield bubble per hull, sized to the design, invisible until it
        // soaks a hit. Off on a hull with neither projector nor basic shield.
        {
            float extent = 1f;
            foreach (var kv in bp.Blocks) extent = Mathf.Max(extent, ((Vector3)kv.Key).magnitude);
            var bgo = new GameObject("ShieldBubble");
            bgo.transform.SetParent(transform, false);
            bgo.transform.localScale = Big ? HullSize * 1.25f + Vector3.one * 3f : Vector3.one * (extent * 2f + 2.6f); // a ball round a long hull would be mostly air
            bgo.AddComponent<MeshFilter>().mesh = MeshFactory.CreateSphereMesh();
            bubbleMat = FX.Ghost(new Color(FX.Accent(faction).r, FX.Accent(faction).g, FX.Accent(faction).b, 0f));
            bubble = bgo.AddComponent<MeshRenderer>();
            bubble.material = bubbleMat;
            bubble.enabled = false; // drawn only while it flares
            shield = ShieldMax; // launch with it full
            FitField();
        }

        var lgo = new GameObject("EngineLight");
        lgo.transform.SetParent(transform, false);
        lgo.transform.localPosition = Big ? bp.At(bp.Weigh().engineBuilt) + Vector3.back * 4f : Vector3.back * 1.5f;
        engineLight = lgo.AddComponent<Light>();
        engineLight.type = LightType.Point;
        engineLight.color = new Color(1f, 0.55f, 0.15f);
        engineLight.range = 9f * Mathf.Min(Scale, 4f);
        engineLight.intensity = 0f;

        StartCoroutine(WarpIn());
    }

    // Scale-up "warp in" spawn animation with a slight overshoot.
    IEnumerator WarpIn()
    {
        FX.Flash(transform.position, FX.Accent(faction), 5f, 0.4f);
        float t = 0f;
        while (t < 0.45f)
        {
            t += Time.deltaTime;
            float k = Mathf.Clamp(t / 0.45f, 0.02f, 1f); // no size at all (made in a frame of no length) and physics loses the ship
            transform.localScale = Vector3.one * (1f + 0.25f * Mathf.Sin(k * Mathf.PI)) * k;
            yield return null;
        }
        transform.localScale = Vector3.one;
    }

    void CreateBlockObj(Vector3Int pos, BlockDef def)
    {
        var go = new GameObject(def.type.ToString());
        go.transform.SetParent(transform, false);
        go.transform.localPosition = bp.At(pos);
        // The hull lies the way it was built; whatever points, points where the ship goes.
        go.transform.localRotation = Shapes.Fits(def.type) ? HullBoxes.Skew(bp) : HullSkin.Stand(bp, pos, def);
        blockObjs[pos] = go;

        if (def.type == BlockType.Core) def.mk = MarkOfCore;
        var rend = BlockVisuals.Attach(go.transform, def, faction, pos);
        bodyRends[pos] = rend;
        if (def.type == BlockType.Core) coreRend = rend;
        else Works(pos, def, go.transform);
    }

    // The part of a block that moves, burns or puffs.
    void Works(Vector3Int pos, BlockDef def, Transform on)
    {
        switch (def.type)
        {
            case BlockType.Drive: Plume(on, def); break;
            case BlockType.Turret: Turret(pos, def, on); break;
            case BlockType.Landing: Legs(pos, def, on); break;
            case BlockType.Steering: rcsJets.Add(FX.RcsPuff(on, FX.Accent(faction))); break;
            // Mk II engines burn blue-hot; Mk I keep the faction tint.
            case BlockType.Thruster: flames.Add(FX.EngineFlame(on, Vector3.back * 0.95f, def.mk == 2 ? new Color(0.45f, 0.8f, 1f) : FX.Accent(faction))); break;
        }
    }

    void Turret(Vector3Int pos, BlockDef def, Transform mount)
    {
        if (turrets == null) turrets = new Turrets(this);
        turrets.Add(pos, def, mount);
    }

    void Plume(Transform on, BlockDef def)
    {
        var f = FX.EngineFlame(on, Vector3.back * 1.45f, def.mk >= 3 ? new Color(0.75f, 0.5f, 1f) : def.mk == 2 ? new Color(0.45f, 0.8f, 1f) : new Color(1f, 0.6f, 0.25f));
        f.transform.localScale = Vector3.one * 2.7f;
        plumes.Add(f);
    }
    readonly List<ParticleSystem> plumes = new List<ParticleSystem>(); // the drives'

    // A big ship's moving parts. Its hull is the skin's; only so many engines get
    // a flame and so many pods a puff, or a hundred of each would be burning.
    const int MostFlames = 12, MostJets = 8;
    void Fit()
    {
        int engines = 0, pods = 0, e = 0, j = 0;
        foreach (var d in bp.Blocks.Values) { if (d.type == BlockType.Thruster) engines++; if (d.type == BlockType.Steering) pods++; }
        foreach (var kv in bp.Blocks)
        {
            var t = kv.Value.type;
            bool take = t == BlockType.Drive || t == BlockType.Turret || t == BlockType.Landing
                     || t == BlockType.Thruster && e++ * MostFlames / engines != e * MostFlames / engines
                     || t == BlockType.Steering && j++ * MostJets / pods != j * MostJets / pods;
            if (take) Mounted(kv.Key, kv.Value);
        }
    }

    void Mounted(Vector3Int pos, BlockDef def)
    {
        var go = new GameObject(def.type.ToString());
        go.transform.SetParent(transform, false);
        go.transform.localPosition = bp.At(pos);
        go.transform.localRotation = HullSkin.Stand(bp, pos, def);
        blockObjs[pos] = go;
        Works(pos, def, go.transform);
    }

    void RebuildPhysics()
    {
        Measure();
        var weight = bp.Weigh();
        float mass = weight.mass;
        Vector3 com = weight.centre;
        thrusters.Clear(); guns.Clear(); cannons.Clear(); launchers.Clear();

        heatCapacity = 0f;
        float shieldMax = 0f, bonus = 0f, push = 0f;
        SunMark = plates = 0;
        HasBlink = HasFlip = HasDodge = HasCharge = false;
        bool hangar = false;
        foreach (var kv in bp.Blocks)
        {
            // Which Mk III manoeuvres this hull can still perform — recomputed on
            // every rebuild, so shooting the coils off takes the ability with them.
            int mk = kv.Value.mk;
            switch (kv.Value.type)
            {
                case BlockType.Armor: plates++; break;
                case BlockType.Hangar: hangar = true; break;
                case BlockType.Thruster: HasBlink |= mk >= 3; break;
                case BlockType.Steering: HasFlip |= mk >= 3; HasDodge |= mk >= 2; break;
                case BlockType.Gun: HasCharge |= mk >= 3; break;
            }
            heatCapacity += ShipBlueprint.HeatOf(kv.Value);
            shieldMax += ShipBlueprint.ShieldOf(kv.Value);
            bonus += ShipBlueprint.ReactorBonus(kv.Value);
            if (ShipBlueprint.Pushes(kv.Value.type))
            {
                var m = MountAt(kv.Key, ShipBlueprint.ThrustMult(kv.Value), kv.Value.turn);
                m.drive = kv.Value.type == BlockType.Drive;
                thrusters.Add(m);
                push += ShipBlueprint.ThrustMult(kv.Value);
            }
            if (kv.Value.type == BlockType.Heat) SunMark = Mathf.Max(SunMark, kv.Value.mk);
            if (kv.Value.type == BlockType.Gun)
                guns.Add(MountAt(kv.Key, kv.Value.mk));
            if (kv.Value.type == BlockType.Cannon)
                cannons.Add(MountAt(kv.Key, kv.Value.mk));
            if (kv.Value.type == BlockType.Missile)
                launchers.Add(MountAt(kv.Key, kv.Value.mk));
        }
        stranded &= thrusters.Count == 0;
        engines = push;
        whole = Mathf.Max(whole, push);
        limping &= Limps;
        if (faction == Faction.Player && !Remote)
        {
            if (Gear == null) Gear = gameObject.AddComponent<Gear>();
            Gear.Refit(this, bp);
        }

        // Shooting the projector off drops the bubble; the pool just shrinks
        // to fit if you still have some.
        float bolt = 0f;
        foreach (var g in guns) bolt = Mathf.Max(bolt, ShipBlueprint.BoltSpeedOf(GunDef(g)));
        if (bolt <= 0f)
            foreach (var c in cannons)
                bolt = Mathf.Max(bolt, ShipBlueprint.CannonSpeed(new BlockDef(BlockType.Cannon, (int)c.power)));
        BoltSpeed = bolt > 0f ? bolt : 90f;

        ShieldMax = shieldMax;
        shield = Mathf.Min(shield, ShieldMax);
        reactorBonus = Mathf.Min(1f, bonus);
        BoostAccel = push * ThrustPerBlock * BoostMult * (1f + reactorBonus) / mass;
        if (bubble != null) bubble.gameObject.SetActive(ShieldMax > 0f || FieldMax > 0f);

        float steer = bp.Steer(com);

        Body.mass = mass;
        Body.centerOfMass = com;
        if (landing != null)
        {
            bool stood = landing.Any;
            landing.Refit(bp);
            if (stood && !landing.Any && faction == Faction.Player && !Remote && GameManager.Instance != null) GameManager.Instance.AnnounceMsg("LANDING GEAR SHOT OFF");
        }
        steerAuthority = steer;
        heat = heat < 0f ? heatCapacity : Mathf.Clamp(heat, 0f, heatCapacity);

        if (hangar && Wing == null && faction == Faction.Player && !Remote) Wing = new Wing(this);
        if (Wing != null) Wing.Refit(bp);
        if (!HasCharge) { chargeT = 0f; chargeHeld = false; }

        if (Big) { Gyros(mass, com, steer); return; }

        // A new mesh for every block lost: nobody else would ever free the old one.
        var old = hullCol.sharedMesh;
        hullCol.sharedMesh = MeshFactory.BuildHullMesh(bp);
        OwnMesh.Free(old);
    }

    // Sixty metres of steel answers no jet you could fit to it, so a capital ship
    // turns by its core's gyros, and its jets decide how well (ShipBlueprint.SureTurn).
    const float SlowTurn = 1.1f; // angular drag: a second to get going, a second to stop
    void Gyros(float mass, Vector3 com, float steer)
    {
        Vector3 i = Vector3.zero;
        foreach (var kv in bp.Blocks)
        {
            float m = ShipBlueprint.MassOf(kv.Value);
            Vector3 d = bp.At(kv.Key) - com;
            i += new Vector3(d.y * d.y + d.z * d.z + 0.17f, d.x * d.x + d.z * d.z + 0.17f, d.x * d.x + d.y * d.y + 0.17f) * m;
        }
        Body.inertiaTensor = i;
        Body.inertiaTensorRotation = Quaternion.identity;
        gyro = i * (ShipBlueprint.SureTurn(steer, mass) * Mathf.Deg2Rad * SlowTurn);
    }

    void OnDestroy()
    {
        if (skin != null) skin.Free();
        if (hullCol != null) OwnMesh.Free(hullCol.sharedMesh);
        OwnMesh.Free(bubbleMat);
        OwnMesh.Free(domeMat);
        if (Dome == this) Dome = null;
    }

    // ── Flight physics ───────────────────────────────────────────────────────

    void FixedUpdate()
    {
        if (Body == null || Remote) return;

        blinkT = Mathf.Max(0f, blinkT - Time.fixedDeltaTime);
        flipT  = Mathf.Max(0f, flipT  - Time.fixedDeltaTime);
        dodgeT = Mathf.Max(0f, dodgeT - Time.fixedDeltaTime);

        if (Anchored) // dead stop — but the reactor still cools
        {
            TurboActive = false;
            heat = Mathf.Min(heatCapacity, heat + Time.fixedDeltaTime * 0.5f);
            turboCut = Mathf.Max(0f, turboCut - Time.fixedDeltaTime);
            return;
        }

        // Turbo: burn the heat pool for raw straight-line speed. Wide turns,
        // no combat; dropping out leaves a short vulnerable spool-down.
        Snared = Mathf.Max(0f, Snared - Time.fixedDeltaTime);
        spool = Mathf.MoveTowards(spool, ThrustInput < 0f ? ThrustInput * 0.5f : ThrustInput, Time.fixedDeltaTime / SpoolTime);
        TurboActive = Turbo && heat > 0.05f && thrusters.Count > 0 && Snared <= 0f;
        if (TurboActive)
        {
            heat = Mathf.Max(0f, heat - Time.fixedDeltaTime);
            turboCut = 1f;
            Body.AddForce(transform.forward * (Big ? BigTurbo : TurboAccel), ForceMode.Acceleration);
        }
        else
        {
            heat = Mathf.Min(heatCapacity, heat + Time.fixedDeltaTime * 0.5f);
            turboCut = Mathf.Max(0f, turboCut - Time.fixedDeltaTime);

            float input = ThrustInput < 0f ? ThrustInput * 0.5f : ThrustInput;
            float scale = (Boost ? BoostMult : 1f) * ThrustPerBlock * (1f + reactorBonus);
            if (Snared > 0f) scale *= 0.12f;
            if (NoseIn(input)) scale *= 0.1f; // don't let the engines hold us there
            float given = 0f, full = 0f; // the drives are still spooling up when the rest are at it
            foreach (var t in thrusters)
            {
                float by = t.drive ? spool : input;
                given += by * t.power;
                full += t.power;
                Body.AddForceAtPosition(transform.TransformDirection(t.push) * by * scale * t.power,
                                        transform.TransformPoint(t.at));
            }
            if (full > 0f) Body.AddRelativeTorque(balance * (given / full) * scale);

            if (Brake && Body.velocity.sqrMagnitude > 0.5f)
            {
                float grip = 0f;
                foreach (var t in thrusters) grip += t.drive ? t.power : 1f;
                Body.AddForce(-Body.velocity.normalized * grip * ThrustPerBlock * 0.35f);
            }
        }

        float cap = TurboActive ? TurboSpeed : Gear != null && Gear.Swinging ? MaxSpeed * 1.6f : MaxSpeed;
        if (LandingDown) cap *= LandingGear.Slow;
        if (Body.velocity.magnitude > cap)
            Body.velocity = TurboActive
                ? Body.velocity.normalized * cap
                : Vector3.Lerp(Body.velocity, Body.velocity.normalized * cap,
                               Time.fixedDeltaTime * 2f); // smooth spool-down

        float agility = Snared > 0f ? 0.15f : TurboActive ? 0.3f : 1f;
        Vector3 torque = Big ? Vector3.Scale(TorqueInput, gyro) * agility
            : Vector3.ClampMagnitude(TorqueInput, 1.5f) * TorqueScale * steerAuthority * agility;
        Body.AddRelativeTorque(torque);

        // Cloud-layer gravity — mass cancels out, weak engines don't.
        Vector3 pull = GravityField.Sample(transform.position);
        float weight = -pull.y;
        // No engine lifts a thousand tons straight up: a capital ship floats on its
        // own repulsors while it has power, and sinks slowly when nobody asks for any.
        if (Big && thrusters.Count > 0) pull *= Mathf.Abs(ThrustInput) > 0.05f || TurboActive ? 0f : 0.06f;
        Body.AddForce(pull, ForceMode.Acceleration);
        float lift = LiftAt(pull);
        if (lift > 0f)
        {
            Body.AddForce(Vector3.up * lift, ForceMode.Acceleration);
            if (Touching) PushOff();
        }
        if (HasLanding && faction == Faction.Player) landing.Press(weight, -pull.y, lift);
        ComeLoose();
    }

    // Jammed between two walls, or up under a gantry, with the throttle open and
    // getting nowhere: nothing the pilot can do works, so rise out through it.
    float jammed, rising;
    Vector3 jamAt;

    void ComeLoose()
    {
        float dt = Time.fixedDeltaTime;
        if (rising > 0f)
        {
            rising -= dt;
            Body.velocity = Vector3.up * 14f;
            Body.angularVelocity *= 0.9f;
            bool clear = rising < 3.6f && !Physics.CheckSphere(transform.position, Mathf.Max(5f, Bulk), ~0, QueryTriggerInteraction.Ignore);
            if (clear || rising <= 0f) { rising = 0f; Solid(true); }
            return;
        }
        // By how far it has got, not how fast it is going: a pinned hull shivers.
        bool stuck = Time.time - touchTime < 0.5f && !Body.isKinematic
                  && (Mathf.Abs(ThrustInput) > 0.3f || TurboActive) && (Body.position - jamAt).sqrMagnitude < 9f;
        if (!stuck) jamAt = Body.position;
        jammed = stuck ? jammed + dt : 0f;
        if (jammed < 3f) return;
        jammed = 0f;
        rising = 4f;
        Solid(false); // back on as soon as there is room round it
    }

    // Repulsors for take-off. Every engine points aft and the RCS can't turn a
    // hull that is lying on its belly, so a ship that settled on the ground
    // used to be stuck there (worst on Umbra Vash, at twice the gravity).
    // Throttle up near the ground and it rises a few metres, free to turn;
    // throttle off and it settles again, so landing is unchanged.
    const float LiftHeight = 9f;

    // Metres down to whatever is really underneath: dirt, street or rooftop.
    // SurfaceWorld.FloorAt can't answer this one, because over a town it means
    // "above every roof" even when you are down between the buildings.
    public float GroundGap()
    {
        var world = GameManager.Instance != null ? GameManager.Instance.Surface : null;
        if (world == null) return float.MaxValue;
        Vector3 pos = transform.position;
        float y = pos.y - world.Center.y;
        float under = Big ? Belly - 0.5f : 0f; // measured from the keel, not from the bridge
        if (y - world.FloorAt(pos) > LiftHeight + under && !Touching) return float.MaxValue;
        float gap = y - world.HeightAt(pos);
        RaycastHit hit; // starts inside our own hull, so it never hits us
        if (Cast(pos, Vector3.down, out hit, LiftHeight + under)) gap = Mathf.Min(gap, hit.distance);
        gap -= under;
        if (Touching) gap = Mathf.Min(gap, 1.5f);
        return gap;
    }

    // Resting on scenery. A hull hung up on a mast or a roof edge has nothing
    // under its middle for the ray to find, but it is just as stuck.
    float touchTime = -1f;
    Vector3 touchNormal = Vector3.up; // out of the scenery, toward us

    bool Touching => Time.time - touchTime < 0.1f;

    void OnCollisionStay(Collision col)
    {
        var rb = col.collider.attachedRigidbody;
        leaning = rb != null ? rb.GetComponent<Ship>() : null;
        if (rb != null && !rb.isKinematic) return; // a giant's back is as good as ground
        // Dirt under us and a wall ahead both count: blend this step's contacts.
        Vector3 n = col.GetContact(0).normal;
        touchNormal = Touching ? (touchNormal + n).normalized : n;
        touchTime = Time.time;
    }

    // Throttled up with the thrust driving into what we are resting on.
    bool NoseIn(float input)
    {
        return Touching && !TurboActive && GameManager.Instance != null && GameManager.Instance.Surface != null
            && Vector3.Dot(transform.forward * Mathf.Sign(input), touchNormal) < -0.15f;
    }

    // Standing on its nose or parked against a wall, a hull needs more than
    // lift: ease it off the surface and bring the nose up and round.
    void PushOff()
    {
        Vector3 away = Vector3.ProjectOnPlane(touchNormal, Vector3.up);
        Body.AddForce(away * 12f, ForceMode.Acceleration);

        Vector3 flat = Vector3.ProjectOnPlane(transform.forward, Vector3.up);
        if (flat.magnitude < 0.3f) // vertical: roll over onto the belly or back
            flat = Vector3.ProjectOnPlane(transform.up, Vector3.up) * -Mathf.Sign(transform.forward.y);
        if (away.magnitude > 0.3f) flat = flat.normalized + away.normalized * 0.8f;
        Vector3 want = (flat.normalized + Vector3.up * 0.35f).normalized;
        Body.AddTorque(Vector3.Cross(transform.forward, want) * 8f - Body.angularVelocity * 1.5f,
                       ForceMode.Acceleration);
    }

    // Upward acceleration the repulsors give right now.
    public float LiftAt(Vector3 pull)
    {
        if (thrusters.Count == 0 || pull.y > -0.01f) return 0f;
        if (Mathf.Abs(ThrustInput) < 0.05f && !TurboActive) return 0f;
        float h = GroundGap();
        if (h > LiftHeight) return 0f;
        float k = Mathf.Clamp01((LiftHeight - h) / 4f);
        float rise = Mathf.Clamp((5f - Body.velocity.y) * 2f, -4f, 12f);
        return Mathf.Max(0f, k * (-pull.y + rise));
    }

    // Crash physics: hard impacts smash blocks off; gentle contact (landing,
    // scraping along the surface) just kicks up dust. Asteroids run their own
    // collision damage, so they are skipped here.
    void OnCollisionEnter(Collision col)
    {
        if (Remote || col.collider.GetComponent<Asteroid>() != null) return;
        // A bolt is not a crash: Bullet deals its own damage. Counted here too it
        // cost three hits, and even a friendly one hurt.
        if (col.collider.GetComponent<Bullet>() != null) return;

        // How hard it was driven in, not how fast it slid past: sliding down the
        // deck on take-off used to cost a new ship its shield and five blocks.
        float speed = Mathf.Abs(Vector3.Dot(col.relativeVelocity, col.GetContact(0).normal));
        Vector3 point = col.GetContact(0).point;
        if (speed > 14f)
        {
            var rb = col.collider.attachedRigidbody;
            var other = rb != null ? rb.GetComponent<Ship>() : null;
            if ((Big || other != null && other.Big) && SameCrash()) return;
            TakeHit(point);
            if (speed > 30f) TakeHit(point); // brutal impacts cost two blocks
            FX.Explosion(point, new Color(1f, 0.7f, 0.3f), 0.6f);
        }
        else if (speed > 3f && col.collider.attachedRigidbody == null)
        {
            FX.Impact(point, new Color(0.65f, 0.55f, 0.4f)); // touchdown dust
        }
    }

    // A hull of a hundred boxes is told of a crash once a box, and again for every
    // box made anew where a block went: one raider scraping by used to take ninety.
    float crashEnds = -1f;
    public bool SameCrash()
    {
        if (Time.time < crashEnds) return true;
        crashEnds = Time.time + 0.4f;
        return false;
    }

    // What a big ship does every frame, and any ship with turrets or a hangar.
    void Work(float dt)
    {
        if (stale) { stale = false; weighed = Time.frameCount; RebuildPhysics(); Engineless(); }
        if (skin != null) skin.Tick();
        if (turrets != null) turrets.Tick(dt);
        if (landing != null) landing.Tick(dt);
        if (Wing != null) Wing.Tick(GameManager.Instance, dt);
        if (berth != null) Ride();
        if (plumes.Count == 0) return;
        float roar = Remote ? Mathf.Abs(ThrustInput) : Mathf.Abs(spool);
        if (TurboActive) roar = 1.6f;
        if (Mathf.Abs(roar - lastPlume) < 0.02f) return;
        lastPlume = roar;
        foreach (var f in plumes)
        {
            if (f == null) continue;
            var em = f.emission;
            em.rateOverTime = roar * 90f;
        }
    }
    float lastPlume = -1f;

    void Update()
    {
        Work(Time.deltaTime);
        // Engine plume + light track the throttle (flat out during turbo).
        float burn = TurboActive ? 2.2f
                   : Mathf.Clamp01(Mathf.Abs(ThrustInput)) * (Boost ? 1.6f : 1f);
        // Emission writes are native calls per system per frame, and a fleet
        // carries a hundred systems; only touch them when the value moved.
        if (Mathf.Abs(burn - lastBurn) > 0.02f)
        {
            lastBurn = burn;
            foreach (var f in flames)
            {
                if (f == null) continue;
                var em = f.emission;
                em.rateOverTime = burn * 70f;
            }
        }
        if (engineLight != null)
            engineLight.intensity = Mathf.Lerp(engineLight.intensity, burn * 2.4f, Time.deltaTime * 8f);

        // Engine audio: hum tracks the burn, turbo howls, engagement whooshes.
        if (hum != null)
        {
            hum.volume = (0.06f + burn * 0.28f) * GameSettings.volume;
            hum.pitch = Mathf.Lerp(hum.pitch, TurboActive ? 1.7f : 1f + burn * 0.15f, Time.deltaTime * 7f);
        }
        if (roar != null)
        {
            roar.volume = Mathf.MoveTowards(roar.volume, (TurboActive ? 0.55f : burn * 0.12f) * GameSettings.volume, Time.deltaTime * 1.6f);
            roar.pitch = Mathf.Lerp(roar.pitch, TurboActive ? 1.15f : 0.6f, Time.deltaTime * 5f);
        }
        if (TurboActive && !wasTurbo) SFX.Ui(SFX.Id.Warp, 0.45f, 0.8f);
        wasTurbo = TurboActive;

        // Shield: recharge once left alone; the bubble fades after a flare.
        if (FieldMax > 0f)
        {
            if (fieldQuietT > 0f) fieldQuietT -= Time.deltaTime;
            else if (field < FieldMax)
            {
                field = Mathf.Min(FieldMax, field + Time.deltaTime * pace / FieldRegen);
                if (field >= FieldMax) SFX.Ui(SFX.Id.ShieldUp, 0.5f);
            }
        }
        if (ShieldMax > 0f || FieldMax > 0f)
        {
            if (shieldQuietT > 0f) shieldQuietT -= Time.deltaTime;
            else if (shield < ShieldMax) shield = Mathf.Min(ShieldMax, shield + Time.deltaTime / ShieldRegen);
            if (bubbleMat != null && (bubbleAlpha > 0f || bubbleMat.color.a > 0f))
            {
                bubbleAlpha = Mathf.Max(0f, bubbleAlpha - Time.deltaTime * 1.6f);
                var c = bubbleMat.color;
                c.a = bubbleAlpha;
                bubbleMat.color = c;
                bubble.enabled = bubbleAlpha > 0f; // an invisible sphere is still a draw call
            }
        }

        if (DomeMax > 0f) TickDome(Time.deltaTime);
        if (flares < FlareMax) flares = Mathf.Min(FlareMax, flares + Time.deltaTime / FlareReload);

        // RCS pods puff while the ship is turning.
        float turn = Mathf.Clamp01(TorqueInput.magnitude);
        if (Mathf.Abs(turn - lastTurn) > 0.03f)
        {
            lastTurn = turn;
            foreach (var j in rcsJets)
            {
                if (j == null) continue;
                var em = j.emission;
                em.rateOverTime = turn * 35f;
            }
        }

        // Core heartbeat pulse — races while the Mk III capacitors wind up.
        // Driven through a reused MaterialPropertyBlock, NOT `.material`:
        // touching .material clones the (now textured) shared block material
        // once per ship, which costs memory and breaks FX's material cache.
        if (coreRend != null)
        {
            float chargeK = Charge01;
            pulseT += Time.deltaTime * (1f + chargeK * 6f);
            // x1.5 against the pre-texture values: the core's emission is now
            // masked to the reactor rings and hub rather than covering the whole
            // cube, so the same multiplier read much dimmer at range.
            float p = (1.6f + Mathf.Sin(pulseT * 3.5f) * 0.9f + chargeK * 2.5f) * 1.5f;
            if (coreMpb == null) coreMpb = new MaterialPropertyBlock();
            coreMpb.SetColor("_EmissionColor",
                Color.Lerp(FX.Accent(faction), new Color(1f, 0.72f, 0.25f), chargeK * 0.7f) * p);
            coreRend.SetPropertyBlock(coreMpb);
        }
    }

    // ── Weapons ──────────────────────────────────────────────────────────────

    public void TryFire()
    {
        if (TurboActive || turboCut > 0f) return; // no turbo-sniping; 1 s spool-down
        if (chargeHeld) return;                   // the capacitors have the power
        TryFireCannons();
        if (guns.Count == 0 || Time.time < nextFire) return;

        float rate = 0f;
        foreach (var g in guns) rate += ShipBlueprint.FireRateOf(GunDef(g));
        nextFire = Time.time + FireInterval / rate;

        gunIndex = (gunIndex + 1) % guns.Count;
        var gun = guns[gunIndex];
        FireBolt(gun, ShipBlueprint.BoltSpeedOf(GunDef(gun)), 1, 1f, GunDef(gun).mk >= 3 ? Grade.Solid : Grade.Light);
    }

    // Cannons cycle on their own slow clock whenever the trigger is held, so
    // a mixed battery keeps up a gun chatter with a heavy thump underneath.
    void TryFireCannons()
    {
        if (cannons.Count == 0 || Time.time < cannonNext) return;
        cannonIndex = (cannonIndex + 1) % cannons.Count;
        var c = cannons[cannonIndex];
        var def = new BlockDef(BlockType.Cannon, (int)c.power);
        cannonNext = Time.time + ShipBlueprint.CannonInterval(def) / Mathf.Max(1, cannons.Count);
        FireBolt(c, ShipBlueprint.CannonSpeed(def), ShipBlueprint.CannonDamage(def), 1.9f, (Grade)Mathf.Clamp(def.mk, 1, 3));
        if (faction == Faction.Player && GameManager.Instance != null) GameManager.Instance.CameraShake(0.2f);
    }

    // ── The ship's tools, and being on the wrong end of them ─────────────────

    public Gear Gear { get; private set; } // the player's ship only
    public float Snared { get; private set; } // seconds left in a web
    float snareFree;
    public bool Loose => Time.time >= snareFree;
    public bool Heavyweight => missionTag.StartsWith("BOSS:") || Body != null && Body.mass > 90f; // too big to carry off

    // Webbed: engines and jets barely answer. Returns how long it will hold;
    // it can't be caught again straight away, or one web launcher wins every fight.
    public float Snare(float seconds)
    {
        if (Invulnerable || !Loose || Body == null) return 0f;
        if (Heavyweight) seconds *= 0.5f;
        snareFree = Time.time + seconds + 5f;
        if (Remote) { Crew.Shoved(this, Vector3.zero, seconds); return seconds; }
        return Snared = seconds;
    }

    public void Hold(float seconds) { Snared = Mathf.Max(Snared, seconds); }

    // Knocked bodily: metres a second added.
    public void Shove(Vector3 by)
    {
        if (Remote) { Crew.Shoved(this, by, 0f); return; }
        if (Body == null || Body.isKinematic || Invulnerable) return;
        Body.velocity += by;
        Body.angularVelocity += Random.insideUnitSphere * by.magnitude * 0.05f;
    }

    public Ship Locked; // auto-aim's target; only the player's pilot sets it

    static BlockDef GunDef(Mount g) { return new BlockDef(BlockType.Gun, (int)g.power); }

    void FireBolt(Mount gun, float speed, int damage, float scale, Grade force)
    {
        Vector3 muzzle = transform.TransformPoint(gun.at + Vector3.forward * 1.55f);
        // Nose against a wall, the muzzle is inside it: fire from its face instead.
        RaycastHit face;
        Vector3 breech = transform.TransformPoint(gun.at);
        if (faction == Faction.Player && Physics.Linecast(breech, muzzle + transform.forward * 0.4f, out face, ~0, QueryTriggerInteraction.Ignore)
            && face.rigidbody != Body) muzzle = face.point - transform.forward * 0.4f;
        FX.MuzzleFlash(muzzle, damage > 1 ? Color.Lerp(FX.Accent(faction), Color.white, 0.5f)
                                          : FX.Accent(faction));
        SFX.Play(damage > 1 ? SFX.Id.Cannon : SFX.Id.Laser, muzzle, faction == Faction.Player ? 0.7f : 0.5f,
                 faction == Faction.Player ? 1f : 0.88f); // theirs sit a little lower than yours
        Vector3 vel = Targeting.Aim(this, muzzle, speed, Locked) * speed + Body.velocity;
        Bullet.Spawn(muzzle, vel, faction, this, damage, scale, force);
        Crew.Fired(this, muzzle, vel, damage);
    }

    // No target: it flies where the nose points, which is how you hit a building.
    public bool TryMissile(Ship at)
    {
        if (TurboActive || turboCut > 0f || Body == null) return false;
        foreach (var l in launchers)
        {
            if (!Loaded(l)) continue;
            int mk = (int)l.power;
            loadedAt[l.pos] = Time.time + ShipBlueprint.ReloadOf(new BlockDef(BlockType.Missile, mk));
            Vector3 from = transform.TransformPoint(l.at + Vector3.forward * 1.4f);
            Missile.Launch(from, transform.forward, Body.velocity, mk, faction, at, this);
            Crew.Launched(this, from, transform.forward, Body.velocity, mk, at);
            FX.MuzzleFlash(from, new Color(1f, 0.75f, 0.4f));
            SFX.Play(SFX.Id.Missile, from, 0.9f);
            if (faction == Faction.Player && GameManager.Instance != null) GameManager.Instance.CameraShake(0.25f);
            return true;
        }
        return false;
    }

    public bool DropFlares()
    {
        if (Flares < 1 || Time.time < flareGap || Body == null) return false;
        flares -= 1f;
        flareGap = Time.time + 0.5f;
        int fooled = Missile.Lure(this, Flare.Fan(transform, Body.velocity));
        Crew.Flared(this);
        SFX.Play(SFX.Id.Flare, transform.position, 0.8f);
        if (faction == Faction.Player)
        {
            Campaign.Did("FLARE");
            if (fooled > 0 && GameManager.Instance != null) GameManager.Instance.AnnounceMsg("MISSILE FOOLED");
        }
        return true;
    }

    // ── Mk III abilities ─────────────────────────────────────────────────────

    // Gun Mk III: hold alt-fire to wind the capacitors up, release to throw a
    // single bolt worth three hits. Normal fire is suppressed while charging,
    // so the heavy shot costs you your rate of fire — that's the trade.
    public void SetChargeHeld(bool held)
    {
        if (!HasCharge) { chargeHeld = false; chargeT = 0f; return; }

        if (held && !TurboActive && turboCut <= 0f)
        {
            chargeHeld = true;
            chargeT += Time.deltaTime;
            if (faction == Faction.Player && chargeT >= ChargeTime &&
                chargeT - Time.deltaTime < ChargeTime)
                SFX.Ui(SFX.Id.Lock, 0.7f, 0.75f);
            return;
        }

        if (chargeHeld)
        {
            chargeHeld = false;
            if (chargeT >= ChargeTime && guns.Count > 0)
            {
                // Fire from the heaviest gun on the hull.
                Mount best = guns[0];
                foreach (var g in guns) if (g.power > best.power) best = g;
                FireBolt(best, ShipBlueprint.BoltSpeedOf(GunDef(best)) * 1.25f,
                         ChargeDamage, 2.4f, Grade.Giant);
                nextFire = Time.time + FireInterval * 2f;
                if (faction == Faction.Player && GameManager.Instance != null)
                    GameManager.Instance.CameraShake(0.35f);
            }
            chargeT = 0f;
        }
    }

    // Thruster Mk III: a short micro-jump straight ahead. Raycast first so we
    // never blink into a carrier deck or a planet's bedrock.
    public bool TryBlink()
    {
        if (!HasBlink || blinkT > 0f || Snared > 0f || Anchored || Body == null || Body.isKinematic) return false;

        float dist = BlinkDistance;
        Vector3 origin = transform.position + transform.forward * (Big ? HullSize.z * 0.5f + 1f : 3f);
        RaycastHit hit;
        if (Cast(origin, transform.forward, out hit, dist))
            dist = hit.distance - 4f;
        if (dist < 8f) return false; // nowhere to go

        Vector3 from = transform.position;
        Vector3 to = from + transform.forward * dist;
        Body.position = to;
        transform.position = to;
        Body.velocity += transform.forward * 10f;
        blinkT = BlinkCooldown;

        Color c = Color.Lerp(FX.Accent(faction), new Color(0.78f, 0.45f, 1f), 0.6f);
        FX.Flash(from, c, 5f, 0.3f);
        FX.Flash(to, c, 5f, 0.3f);
        FX.Impact(from, c);
        // Your own blink is a cockpit sound; anyone else's happens out there.
        if (faction == Faction.Player) SFX.Ui(SFX.Id.Blink, 0.8f);
        else SFX.Play(SFX.Id.Blink, to, 0.7f);
        if (faction == Faction.Player && GameManager.Instance != null)
            GameManager.Instance.SnapCameraToShip();
        return true;
    }

    // RCS Mk III: snap the nose 180 degrees and keep every bit of your
    // velocity — the flip-and-burn that turns a fleeing ship into a shooter.
    public bool TryFlip()
    {
        if (!HasFlip || flipT > 0f || Body == null || Body.isKinematic) return false;

        transform.rotation = Quaternion.LookRotation(-transform.forward, transform.up);
        Body.angularVelocity = Vector3.zero;
        flipT = FlipCooldown;

        foreach (var j in rcsJets) if (j != null) j.Emit(24);
        if (faction == Faction.Player) SFX.Ui(SFX.Id.Clank, 0.7f, 1.6f);
        else SFX.Play(SFX.Id.Clank, transform.position, 0.6f, 1.6f);
        if (faction == Faction.Player && GameManager.Instance != null)
            GameManager.Instance.SnapCameraToShip();
        return true;
    }

    // RCS Mk II: every jet on one side at once. A sidestep: the nose stays put.
    public bool TryDodge(int side)
    {
        if (!HasDodge || dodgeT > 0f || TurboActive || Anchored || Body == null || Body.isKinematic) return false;
        Body.velocity += transform.right * (side < 0 ? -DodgeKick : DodgeKick);
        dodgeT = DodgeCooldown;
        foreach (var j in rcsJets) if (j != null) j.Emit(30);
        if (faction != Faction.Player) { SFX.Play(SFX.Id.Dodge, transform.position, 0.7f); return true; }
        SFX.Ui(SFX.Id.Dodge, 0.8f);
        if (GameManager.Instance != null) GameManager.Instance.CameraShake(0.15f);
        return true;
    }

    // The garage's other half of the job: every block still on is made whole.
    public void Mend()
    {
        if (bp == null) return;
        if (skin != null) skin.Mend();
        foreach (var kv in bp.Blocks)
        {
            hp[kv.Key] = HpAt(kv.Key, kv.Value);
            Renderer r;
            if (bodyRends.TryGetValue(kv.Key, out r) && r != null) r.SetPropertyBlock(null);
        }
        if (ArmorMode) RefreshArmorGlow();
    }

    // Field repair (salvage pickups): bolt one lost block of the original
    // design back on. With no engines left an engine goes first — that is
    // the rescue the "never die, only stranded" rule always promised — and
    // otherwise the missing cell nearest the core. Only cells that touch
    // surviving hull can go back, so a wreck regrows outward from what's left.
    public bool TryRepair(ShipBlueprint design)
    {
        if (design == null || bp == null || Body == null) return false;
        bool found = false;
        Vector3Int best = Vector3Int.zero;
        BlockDef bestDef = default(BlockDef);
        float bestScore = float.MaxValue;
        bool needEngine = thrusters.Count == 0, needLegs = !HasLanding;
        foreach (var kv in design.Blocks)
        {
            if (kv.Value.type == BlockType.Core) continue;
            if (bp.Blocks.ContainsKey(kv.Key) || !bp.Touches(kv.Key)) continue;
            float score = ((Vector3)kv.Key).sqrMagnitude;
            if (needEngine && ShipBlueprint.Pushes(kv.Value.type)) score -= 100000f;
            if (needLegs && kv.Value.type == BlockType.Landing) score -= 50000f;
            if (score < bestScore) { bestScore = score; best = kv.Key; bestDef = kv.Value; found = true; }
        }
        if (!found || !bp.AddRaw(best, bestDef)) return false;

        if (Big)
        {
            boxes.Add(best);
            skin.Add(best);
            if (ShipBlueprint.Pushes(bestDef.type) || bestDef.type == BlockType.Turret || bestDef.type == BlockType.Landing) Mounted(best, bestDef);
        }
        else CreateBlockObj(best, bestDef);
        hp[best] = HpAt(best, bestDef);
        RebuildPhysics();
        lastBurn = lastTurn = -1f;          // the new flame/jets need their rates written
        if (ArmorMode) RefreshArmorGlow();

        Vector3 at = transform.TransformPoint(bp.At(best));
        FX.Flash(at, FX.Accent(faction), 3f, 0.3f);
        FX.Impact(at, Color.Lerp(FX.Accent(faction), Color.white, 0.5f));
        return true;
    }

    // Armor Mk III: the plate detonates as it dies, hitting everyone hostile
    // close enough to have been the one that broke it.
    void ReactiveBlast(Vector3 worldPos)
    {
        if (!Application.isPlaying) return;
        Color c = new Color(1f, 0.72f, 0.25f);
        FX.Explosion(worldPos, c, 1.5f);
        SFX.Play(SFX.Id.BigBoom, worldPos, 0.85f, 1.15f);
        if (GameManager.Instance != null) GameManager.Instance.CameraShake(0.6f);

        var ships = GameManager.Instance != null ? GameManager.Instance.Ships : null;
        if (ships == null) return;
        for (int i = ships.Count - 1; i >= 0; i--)
        {
            var s = ships[i];
            if (s == null || s == this || s.faction == faction) continue;
            Vector3 to = s.transform.position - worldPos;
            if (to.magnitude > ReactiveRange) continue;
            if (s.Body != null && !s.Body.isKinematic)
                s.Body.AddExplosionForce(2400f, worldPos, ReactiveRange * 1.5f);
            s.TakeHit(s.transform.position - to.normalized * 1.2f);
        }
    }

    // ── Damage ───────────────────────────────────────────────────────────────

    // Damages the block closest to the world-space hit point. Armor soaks
    // several hits; the Core shrugs everything off (the hard rule: no death).
    // Which block a hit at this local point lands on.
    Vector3Int StruckCell(Vector3 local)
    {
        Vector3Int nearest = Vector3Int.zero;
        float best = float.MaxValue;
        bool shielded = ArmorMode && HasArmor();
        // Only the player's core shrugs hits off. On anyone else the shot
        // carries through to the nearest breakable block: a hull with its
        // engines behind its core could otherwise soak head-on fire forever,
        // and a Kill objective would never finish.
        bool coreHolds = faction == Faction.Player || bp.Blocks.Count < 2;
        // On a big hull whatever was hit is within a block or two of where it was hit.
        if (Big && !shielded)
        {
            Vector3 b = bp.Built(local);
            Vector3Int mid = Vector3Int.RoundToInt(b);
            for (int reach = 1; reach <= 2; reach++)
            {
                for (int x = -reach; x <= reach; x++)
                    for (int y = -reach; y <= reach; y++)
                        for (int z = -reach; z <= reach; z++)
                        {
                            var c = mid + new Vector3Int(x, y, z);
                            if (!coreHolds && c == Vector3Int.zero || !bp.Blocks.ContainsKey(c)) continue;
                            float d = (b - (Vector3)c).sqrMagnitude;
                            if (d < best) { best = d; nearest = c; }
                        }
                if (best < float.MaxValue) return nearest;
            }
        }
        foreach (var kv in bp.Blocks)
        {
            if (shielded && kv.Value.type != BlockType.Armor) continue; // plating soaks it
            if (!coreHolds && kv.Key == Vector3Int.zero) continue;
            float d = (local - bp.At(kv.Key)).sqrMagnitude;
            if (d < best) { best = d; nearest = kv.Key; }
        }
        return nearest;
    }

    public void TakeHit(Vector3 worldPoint) { TakeHit(worldPoint, 1); }

    public void TakeHit(Vector3 worldPoint, int hits)
    {
        if (hits < 1) hits = 1;
        if (bp == null || Body == null) return;
        if (Invulnerable) // the story cast sparks but never breaks
        {
            FX.Impact(worldPoint, FX.Accent(faction));
            return;
        }
        if (Remote)
        {
            FX.Impact(worldPoint, new Color(1f, 0.75f, 0.4f));
            SFX.Play(SFX.Id.Hit, worldPoint, 0.7f, 1.1f);
            Crew.Struck(this, worldPoint, hits);
            return;
        }
        // A friend's computer judged this one, without knowing about the dome.
        if (Dome == this && Crew.Applying) { SoakDome(worldPoint, hits); return; }
        LastHitTime = Time.time;

        // The bubble soaks first. It flares where it was struck, the hull
        // behind it stays clean, and the recharge clock restarts.
        if (ShieldMax > 0f || FieldMax > 0f)
        {
            shieldQuietT = ShieldQuiet;
            fieldQuietT = FieldQuiet;
            if (shield >= 1f || field >= 1f)
            {
                int soaked = Mathf.Min(hits, Mathf.FloorToInt(shield));
                shield -= soaked;
                hits -= soaked;
                bubbleAlpha = soaked > 0 ? 0.45f : 0.26f; // the basic one is thin, and looks it
                int thin = Mathf.Min(hits, Mathf.FloorToInt(field));
                field -= thin;
                hits -= thin;
                if (thin > 0 && field < 1f && GameManager.Instance != null)
                {
                    SFX.Ui(SFX.Id.ShieldDown, 0.8f);
                    GameManager.Instance.AnnounceMsg("SHIELD DOWN");
                }
                FX.Impact(worldPoint, Color.Lerp(FX.Accent(faction), Color.white, 0.5f));
                SFX.Play(SFX.Id.Zap, worldPoint, 0.75f);
                if (faction == Faction.Player && GameManager.Instance != null)
                    GameManager.Instance.CameraShake(0.12f);
                if (hits <= 0) return;
            }
        }

        Vector3 local = transform.InverseTransformPoint(worldPoint);
        Vector3Int nearest = StruckCell(local);

        if (nearest == Vector3Int.zero)
        {
            // Core shield flare — takes the hit, never breaks.
            FX.Impact(worldPoint, FX.Accent(faction));
            FX.Flash(worldPoint, FX.Accent(faction), 3.5f, 0.25f);
            return;
        }
        Strike(nearest, hits, worldPoint);
    }

    // This block takes it, whatever would have stood in the way.
    // Nothing aimed at a capital ship misses and it can't dodge, so its frame gives:
    // a hit more for every block, and most of all round the core, where three bolts
    // down one hole used to part the whole ship from its middle.
    int HpAt(Vector3Int cell, BlockDef d) => ShipBlueprint.HpOf(d) + (!Big ? 0 : cell.sqrMagnitude <= 3 ? 6 : 1);

    void Strike(Vector3Int nearest, int hits, Vector3 worldPoint)
    {
        var def = bp.Blocks[nearest];
        hp[nearest] -= hits;
        if (hp[nearest] > 0)
        {
            // Damaged but holding: sparks + progressively scorched body, and
            // the wound keeps leaking sparks and smoke until the block dies.
            FX.Impact(worldPoint, new Color(1f, 0.75f, 0.4f));
            SFX.Play(SFX.Id.Hit, worldPoint, 0.7f, 1.1f);
            if (faction == Faction.Player) SFX.Ui(SFX.Id.Hurt, 0.55f, 1.2f);
            if (bodyRends.TryGetValue(nearest, out var rend) && rend != null)
            {
                float frac = (float)hp[nearest] / HpAt(nearest, def);
                if (scorchMpb == null) scorchMpb = new MaterialPropertyBlock();
                scorchMpb.Clear();
                scorchMpb.SetColor("_Color", rend.sharedMaterial.color * Mathf.Lerp(0.3f, 1f, frac));
                rend.SetPropertyBlock(scorchMpb);
            }
            if (skin != null) skin.Scorch(nearest, (float)hp[nearest] / HpAt(nearest, def));
            if (skin != null && sparks.Count < MostSparks && !sparks.ContainsKey(nearest))
            {
                var w = new GameObject("Wound");
                w.transform.SetParent(transform, false);
                w.transform.localPosition = bp.At(nearest);
                FX.DamageSparks(w.transform);
                sparks[nearest] = w;
            }
            if (blockObjs.TryGetValue(nearest, out var wounded) && skin == null && wounded != null &&
                wounded.transform.Find("DamageSparks") == null)
                FX.DamageSparks(wounded.transform);
            if (faction == Faction.Player && GameManager.Instance != null)
                GameManager.Instance.CameraShake(0.25f);
            return;
        }

        bool reactive = def.type == BlockType.Armor && def.mk >= 3;
        Vector3 blastAt = transform.TransformPoint(bp.At(nearest));

        Shed(bp.Remove(nearest), Big ? FX.BlockMat(faction, def) : null); // includes blocks orphaned from the core
        if (Big && Application.isPlaying && weighed == Time.frameCount) stale = true; // the rest of this salvo is weighed together
        else { weighed = Time.frameCount; RebuildPhysics(); }
        if (ArmorMode && !HasArmor()) { ArmorMode = false; } // shield broken
        if (reactive) ReactiveBlast(blastAt);

        SFX.Play(SFX.Id.Hit, worldPoint, 1f, 0.85f);
        if (faction == Faction.Player)
        {
            SFX.Ui(SFX.Id.Hurt, 0.85f);
            if (GameManager.Instance != null) GameManager.Instance.CameraShake(0.5f);
            if (Campaign.Instance != null) Campaign.Instance.OnEvent("BLOCKLOST");
        }

        if (!stale) Engineless();
    }

    int weighed = -1; // the frame a big hull was last weighed in
    bool stale, stranded, limping;
    float engines, whole; // what is left of its engines, and what there was

    // Half its engines gone: it may still move, but in circles, and not up.
    public bool Limps => thrusters.Count > 0 && engines <= whole * 0.5f;

    void Engineless()
    {
        // Out of engines: the player is stranded (no death — maybe they get
        // rescued by a clever plan); NPC hulks just blow up.
        if (thrusters.Count == 0)
        {
            if (faction == Faction.Player)
            {
                if (!stranded && GameManager.Instance != null) GameManager.Instance.OnPlayerStranded();
                stranded = true; // said once, not for every block shot off after it
            }
            else if (missionTag.StartsWith("BOSS:")) Disable();
            else Die();
        }
        else if (Limps && !limping && faction == Faction.Player && !Remote && GameManager.Instance != null)
        {
            limping = true;
            GameManager.Instance.AnnounceMsg("ENGINES SHOT AWAY — PAUSE, BACK TO SHIPYARD MENDS IT");
        }
    }

    // Where a big hull is leaking; the rest of its wounds only show as scorching.
    const int MostSparks = 8;
    readonly Dictionary<Vector3Int, GameObject> sparks = new Dictionary<Vector3Int, GameObject>();

    // The sun takes the block furthest out; no shield or plating is in its way.
    // False when it has nothing left to take.
    public bool Scorch()
    {
        Vector3Int cell;
        if (Invulnerable || Remote || !Outermost(out cell) || faction != Faction.Player && thrusters.Count == 0) return false;
        Strike(cell, 1, transform.TransformPoint(bp.At(cell)));
        return true;
    }

    // Taken apart at the surface (SunHeat.Consume): nobody is told, it is already lost.
    public bool Unmake()
    {
        Vector3Int cell;
        if (!Outermost(out cell)) return false;
        Shed(bp.Remove(cell), FX.Standard(Color.black, new Color(1f, 0.55f, 0.16f) * 1.2f, 0f, 0f)); // white hot
        RebuildPhysics();
        return true;
    }

    bool Outermost(out Vector3Int cell)
    {
        cell = Vector3Int.zero;
        foreach (var at in bp.Blocks.Keys) if (at.sqrMagnitude > cell.sqrMagnitude) cell = at;
        return cell != Vector3Int.zero;
    }

    // Pieces look like what they came off: gold flies as gold. A big hull is one
    // skin, so its pieces are plain unless the caller knows better.
    Material MadeOf(Vector3Int cell)
    {
        Renderer r;
        return bodyRends.TryGetValue(cell, out r) && r != null ? r.sharedMaterial : FX.BlockMat(faction, new BlockDef(BlockType.Hull));
    }

    void Shed(IEnumerable<Vector3Int> cells, Material chunk = null)
    {
        int seen = 0;
        foreach (var cell in cells)
        {
            if (Big)
            {
                boxes.Remove(cell);
                skin.Remove(cell);
                GameObject wound;
                if (sparks.TryGetValue(cell, out wound)) { Destroy(wound); sparks.Remove(cell); }
                if (seen++ < 18) // half a wing coming off is a cloud of it, not every last block
                {
                    Vector3 p = transform.TransformPoint(bp.At(cell));
                    FX.Impact(p, FX.Accent(faction));
                    FX.Debris(p, transform.rotation, chunk != null ? chunk : MadeOf(cell), Remote ? Drift : Body.velocity);
                }
                GameObject part;
                if (blockObjs.TryGetValue(cell, out part) && part != null) Destroy(part);
            }
            else
            if (blockObjs.TryGetValue(cell, out var go) && go != null)
            {
                FX.Impact(go.transform.position, FX.Accent(faction));
                FX.Debris(go.transform.position, go.transform.rotation, chunk != null ? chunk : MadeOf(cell), Remote ? Drift : Body.velocity);
                Destroy(go);
            }
            if (turrets != null) turrets.Remove(cell);
            blockObjs.Remove(cell);
            bodyRends.Remove(cell);
            hp.Remove(cell);
        }
    }

    // A friend's hull, as last heard. True if only blocks were lost (they fly
    // off); false if it is a different ship and must be built again.
    public bool Match(ShipBlueprint now)
    {
        if (now.Ballast != bp.Ballast || now.Yaw != bp.Yaw || now.Pitch != bp.Pitch) return false;
        foreach (var kv in now.Blocks)
        {
            BlockDef had;
            if (!bp.Blocks.TryGetValue(kv.Key, out had) || !had.Same(kv.Value)) return false;
        }
        var lost = new List<Vector3Int>();
        foreach (var cell in bp.Blocks.Keys) if (!now.Blocks.ContainsKey(cell)) lost.Add(cell);
        if (lost.Count == 0) return true;
        foreach (var cell in lost) if (cell != Vector3Int.zero) bp.Remove(cell);
        Shed(lost);
        RebuildPhysics();
        SFX.Play(SFX.Id.Hit, transform.position, 1f, 0.85f);
        return true;
    }

    // A capital hull with no engines left is DISABLED, not destroyed: the
    // kill is counted and paid (OnShipDestroyed), then the hulk stays in the
    // world — drifting, dark, unshootable — so a dead battery is something you
    // fly past, not something that vanished.
    void Disable()
    {
        FX.Explosion(transform.position, FX.Accent(faction), 1.2f);
        SFX.Play(SFX.Id.BigBoom, transform.position, 0.8f, 0.8f);
        var gm = GameManager.Instance;
        if (gm != null) gm.OnShipDestroyed(this); // score, kill count, boss bar
        Invulnerable = true;
        missionTag = "";                           // an ordinary wreck from here on
        var ai = GetComponent<NPCController>();
        if (ai != null) Destroy(ai);
        ThrustInput = 0f; TorqueInput = Vector3.zero; Boost = Brake = Turbo = false;
        if (Body != null) { Body.drag = 1.2f; Body.angularDrag = 3f; }
        if (engineLight != null) engineLight.intensity = 0f;
        // Back on the ship list so scene teardown and radar still know it.
        if (gm != null && !gm.Ships.Contains(this)) gm.Ships.Add(this);
    }

    public void Die()
    {
        FX.Explosion(transform.position, FX.Accent(faction), 1.6f);
        SFX.Play(SFX.Id.BigBoom, transform.position);
        if (Wing != null && GameManager.Instance != null) Wing.Recall(GameManager.Instance);
        int debris = 0;
        foreach (var kv in blockObjs)
        {
            var go = kv.Value;
            if (go == null || ++debris > 14) break;
            FX.Debris(go.transform.position, go.transform.rotation, MadeOf(kv.Key), Body.velocity + Random.insideUnitSphere * 6f);
        }
        if (GameManager.Instance != null) GameManager.Instance.OnShipDestroyed(this);
        Destroy(gameObject);
    }
}
