using System.Collections.Generic;
using UnityEngine;

// Story mode runtime. StoryData.cs holds the script; this plays it.
//
// One mission is a list of objectives run in order. Each objective is a tiny
// state machine ticked from GameManager.Update (never from OnGUI — IMGUI runs
// a Layout and a Repaint pass per frame, so timers there would double-tick).
// Progress is a single flat mission index in PlayerPrefs, so inserting a
// mission mid-act shifts later missions without invalidating a save.
public class Campaign : MonoBehaviour
{
    public static Campaign Instance { get; private set; }

    const string KeyProgress = "campaign";     // highest mission index unlocked
    const string KeyMk3      = "campaign_mk3"; // III-5 retooled the line
    const string KeyFlags    = "campaign_flags"; // choices made + topics heard, '|'-joined

    const float HailRange     = 170f; // story cast
    const float WingHailRange = 120f; // any allied NPC
    const float ChoiceTime    = 14f;  // then silence, which counts as N
    const float BarkCooldown  = 20f;
    const float StillTime     = 25f;  // motionless on Umbra Vash before Orrin notices

    // Hardware tier the shipyard is allowed to offer. Free flight gets
    // everything; inside the campaign the third tier is a plot unlock.
    public static int MaxTier = BlockDef.MaxMk;

    public bool Active { get; private set; }
    public int MissionIndex { get; private set; }
    public Mission Current { get; private set; }

    // Enemy hardware tier by act: I–II fly Mk I, III–IV Mk II (with shields),
    // V–VI Mk III (cannons, reactors). Later stages need the ship to match.
    public int EnemyTier
    {
        get
        {
            if (IsContract) return Progression.Level >= 8 ? 3 : Progression.Level >= 4 ? 2 : 1;
            int act = StoryData.ActIndexOf(MissionIndex);
            return act >= 4 ? 3 : act >= 2 ? 2 : 1;
        }
    }

    // A generated Guild contract (Contracts.cs) runs on this same engine but
    // is not a story mission: no save-file progress, free-flight hull rules,
    // and it hands you back to the shipyard when it's done.
    public bool IsContract { get; private set; }

    // From Act II the hostiles are Foundry batches: identical Legion hulls.
    public bool LegionSky => Active && !IsContract && StoryData.ActIndexOf(MissionIndex) >= 1;

    // Whose colours the next ship of this side flies. The Concord is the wing you
    // fly with from Act II until you leave it, and then what comes after you.
    public bool Concord(Faction side)
    {
        if (!Active || IsContract || Stage == null) return false;
        float share = StoryData.ConcordShare(Current, Stage);
        if (side == Faction.Enemy) return share > 0f && Random.value < share;
        int act = StoryData.ActIndexOf(MissionIndex);
        return act >= 1 && act <= 3 && share == 0f;
    }

    int stage;
    float stageTimer;      // Survive / Defend / Scan accumulator
    int killCount, mineCount;
    bool complete;
    float completeT;
    readonly List<Ship> missionShips = new List<Ship>();

    // Comms: one line at a time, queued, timed off the line's length.
    readonly Queue<string> comms = new Queue<string>();
    string commsLine = "";
    float commsT;
    bool launchedOnce;   // intro + stage-0 lines play once, not on every rebuild

    // ── Interactive NPCs ─────────────────────────────────────────────────────
    // Flags are the campaign's memory of what you did: choice outcomes
    // (StoryData.ToldFleet …) and "H:<who>:<n>" for hail topics already heard.
    static HashSet<string> flags;

    readonly List<Ship> companions = new List<Ship>(); // Nine, flying beside you
    Transform npcRoot;                                 // fixed hail points
    StoryNpc hailNpc;          // nearest story character in range this frame
    NPCController hailWing;    // or nearest ordinary wingman
    float hailCooldown;
    bool hailRequested;        // set by the HUD button, consumed in Tick
    int callsignN;

    Choice pendingChoice;      // queued; shown once the comms line is clear
    System.Action<bool> onAnswer;
    bool choiceShown;
    float choiceT;
    int answerRequested;       // HUD buttons: 1 = yes, 2 = no

    // The stage's capital hull, when it has one. Kept out of missionShips so
    // NextStage's clear never kills it early; it dies on its own terms.
    Ship bossShip;
    int bossBlocks0;
    public string BossName => Stage != null && Stage.boss.Length > 0 && (bossShip != null || Boarding.Fighting)
                            ? NpcData.BossName(Stage.boss) : "";
    public float Boss01 => Boarding.Fighting ? Boarding.Left01 : bossShip != null && bossBlocks0 > 0
                         ? Mathf.Clamp01((bossShip.BlockCount - 1f) / (bossBlocks0 - 1f)) : 0f;

    readonly HashSet<string> barksFired = new HashSet<string>(); // per mission
    float barkT;
    float stillT;
    int missionKills;

    // HUD strings, rebuilt in Tick at 10 Hz so DrawHud never formats.
    string hudCode = "", hudProgress = "", hudRange = "";
    float hudT;

    public bool ChoicePending => pendingChoice != null;
    public float Choice01 => choiceShown ? Mathf.Clamp01(choiceT / ChoiceTime) : 0f;
    public string HailLabel =>
        hailNpc != null ? hailNpc.label : hailWing != null ? hailWing.Callsign : "";

    public Objective Stage
    {
        get
        {
            if (Current == null || Current.objectives == null) return null;
            return stage >= 0 && stage < Current.objectives.Length
                ? Current.objectives[stage] : null;
        }
    }

    void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(this); return; }
        Instance = this;
    }

    // ── Progress / save ──────────────────────────────────────────────────────

    public static int Unlocked
    {
        // Clamps to MissionCount, not MissionCount-1: finishing the campaign
        // must be able to mark the final mission cleared too.
        get { return Mathf.Clamp(PlayerPrefs.GetInt(KeyProgress, 0), 0, StoryData.MissionCount); }
    }

    public static bool Mk3Unlocked
    {
        get { return PlayerPrefs.GetInt(KeyMk3, 0) != 0; }
    }

    static void SaveProgress(int reachedIndex, bool mk3)
    {
        if (reachedIndex > PlayerPrefs.GetInt(KeyProgress, 0))
            PlayerPrefs.SetInt(KeyProgress, reachedIndex);
        if (mk3) PlayerPrefs.SetInt(KeyMk3, 1);
        PlayerPrefs.Save();
    }

    public static void ResetProgress()
    {
        PlayerPrefs.DeleteKey(KeyProgress);
        PlayerPrefs.DeleteKey(KeyMk3);
        Flags.RemoveWhere(f => !OfPilot(f));
        SaveFlags();
    }

    // What the pilot bought, won and found, kept beside the story's own flags.
    static readonly string[] pilots = { "CORE:", "FIELD:", "RACE:", "BIKE:", "JET:", "BANK:", "JOB:", "SLAIN:", "SEEN:", "SUN:" };
    static bool OfPilot(string flag)
    {
        foreach (var p in pilots) if (flag.StartsWith(p, System.StringComparison.Ordinal)) return true;
        return false;
    }

    public static void ResetPilot() { Flags.RemoveWhere(OfPilot); SaveFlags(); Crafting.Reset(); FleetBattle.ForgetWins(); }

    // PlayerPrefs was rewritten underneath us (SaveGame).
    public static void Reload() { flags = null; }

    static HashSet<string> Flags
    {
        get
        {
            if (flags == null)
            {
                flags = new HashSet<string>();
                foreach (var f in PlayerPrefs.GetString(KeyFlags, "").Split('|'))
                    if (f.Length > 0) flags.Add(f);
            }
            return flags;
        }
    }

    public static bool HasFlag(string flag) => flag.Length > 0 && Flags.Contains(flag);

    public static void SetFlag(string flag)
    {
        if (flag.Length == 0 || Flags.Contains(flag)) return;
        Flags.Add(flag);
        SaveFlags();
    }

    // A flag that carries a value after its key ("SEEN:Korrath:" + "3F"): "" if unset.
    public static string FlagWith(string key)
    {
        foreach (var f in Flags) if (f.StartsWith(key, System.StringComparison.Ordinal)) return f.Substring(key.Length);
        return "";
    }

    public static void SwapFlag(string key, string value)
    {
        Flags.RemoveWhere(f => f.StartsWith(key, System.StringComparison.Ordinal));
        Flags.Add(key + value);
        SaveFlags();
    }

    // Replaying a mission can reverse a choice: the branch you didn't take
    // is cleared, so two mutually exclusive flags are never both set.
    public static void ClearFlag(string flag)
    {
        if (flag.Length == 0 || !Flags.Contains(flag)) return;
        Flags.Remove(flag);
        SaveFlags();
    }

    static void SaveFlags()
    {
        PlayerPrefs.SetString(KeyFlags, string.Join("|", new List<string>(Flags).ToArray()));
        PlayerPrefs.Save();
    }

    // "?FLAG:" plays only with the flag set, "!FLAG:" only without it.
    // Returns the bare "SPEAKER|text" line, or null when it shouldn't play.
    static string Conditional(string line)
    {
        if (line.Length == 0) return null;
        char c = line[0];
        if (c != '?' && c != '!') return line;
        int colon = line.IndexOf(':');
        if (colon < 2) return line;
        bool set = HasFlag(line.Substring(1, colon - 1));
        return (c == '?') == set ? Conditional(line.Substring(colon + 1)) : null; // there may be another
    }

    // Choice consequences on an objective's numbers. A leading '!' on the
    // mod's flag means "when NOT set".
    static int Mod(Objective o, System.Func<FlagMod, int> pick)
    {
        int d = 0;
        if (o.mods == null) return 0;
        foreach (var m in o.mods)
        {
            bool neg = m.flag.StartsWith("!");
            bool set = HasFlag(neg ? m.flag.Substring(1) : m.flag);
            if (set != neg) d += pick(m);
        }
        return d;
    }
    // A step for one side of a choice only; the other side never sees it.
    static bool Applies(Objective o)
    {
        if (o.only.Length == 0) return true;
        bool neg = o.only[0] == '!';
        return HasFlag(neg ? o.only.Substring(1) : o.only) != neg;
    }

    static int EffEnemies(Objective o) => Mathf.Max(0, o.enemies + Mod(o, m => m.enemies));
    static int EffAllies(Objective o)  => Mathf.Max(0, o.allies + Mod(o, m => m.allies));
    static int EffCount(Objective o)   => Mathf.Max(1, o.count + Mod(o, m => m.count));

    // ── Checkpoints ──────────────────────────────────────────────────────────
    // The step a mission had reached when the pilot left it, kept as a flag
    // ("AT:VI-2:3") so saves and save codes carry it. By code, not index: a
    // mission added later mustn't move it. Contracts have none.

    static string CheckKey(Mission m) => "AT:" + m.code + ":";

    public static int Checkpoint(int flatIndex)
    {
        var m = StoryData.At(flatIndex);
        return m == null ? 0 : StepBack(m, FlagWith(CheckKey(m)));
    }

    // Where a saved step can really start from. Every flight begins at the
    // carrier, so a step that ends there would finish itself: go one back.
    public static int StepBack(Mission m, string saved)
    {
        int s;
        if (!int.TryParse(saved, out s) || s < 1 || s >= m.objectives.Length) return 0;
        while (s > 0 && m.objectives[s].zone == "SPACE" && m.objectives[s].anchor == "CARRIER" &&
               (m.objectives[s].kind == ObjKind.Goto || m.objectives[s].kind == ObjKind.Land || m.objectives[s].kind == ObjKind.Escort)) s--;
        return s;
    }

    void SaveCheckpoint()
    {
        if (IsContract || Current == null || stage < 1) return;
        SwapFlag(CheckKey(Current), stage.ToString());
    }

    static void ClearCheckpoint(Mission m)
    {
        if (FlagWith(CheckKey(m)).Length > 0) DropFlag(CheckKey(m));
    }

    static void DropFlag(string key)
    {
        Flags.RemoveWhere(f => f.StartsWith(key, System.StringComparison.Ordinal));
        SaveFlags();
    }

    // ── Mission lifecycle ────────────────────────────────────────────────────

    // Selected from the story menu. The shipyard opens next; OnLaunch starts
    // the clock once the player actually flies.
    // It goes on from its checkpoint unless asked to start over.
    public void Select(int flatIndex, bool startOver = false)
    {
        int i = Mathf.Clamp(flatIndex, 0, StoryData.MissionCount - 1);
        if (startOver) ClearCheckpoint(StoryData.At(i));
        int from = Checkpoint(i);
        Begin(StoryData.At(i), i, false);
        stage = from;
        while (Stage != null && !Applies(Stage)) stage++;
    }

    // A Guild contract: same engine, free-flight rules, no story progress.
    public void StartContract(Mission m)
    {
        if (m == null) return;
        Begin(m, -1, true);
    }

    void Begin(Mission m, int index, bool contract)
    {
        MissionIndex = index;
        Current = m;
        IsContract = contract;
        Active = Current != null;
        stage = 0;
        stageTimer = 0f;
        killCount = mineCount = 0;
        deed = skipAsked = false;
        doT = 0f;
        ClearRigs();
        FleetBattle.Forget();
        complete = false;
        completeT = 0f;
        comms.Clear();
        commsLine = "";
        commsT = 0f;
        missionShips.Clear();
        launchedOnce = false;
        hudT = 0f;
        hudCode = hudProgress = hudRange = "";
        ClearNpcs();
        ClearChoice();
        barksFired.Clear();
        barkT = stillT = 0f;
        missionKills = 0;

        // Mk III is available from the mission AFTER the one that steals the
        // coils — not during it. CompleteMission raises the cap on the way out.
        // Contracts are free flight: the profile's level is the only gate.
        MaxTier = contract ? BlockDef.MaxMk
                : (Mk3Unlocked || StoryData.Mk3UnlockedBy(MissionIndex)) ? 3 : 2;
    }

    public void Stop()
    {
        Active = false;
        Current = null;
        IsContract = false;
        missionShips.Clear();
        comms.Clear();
        commsLine = "";
        ClearNpcs();
        ClearRigs();
        ClearChoice();
        if (bossShip != null) Destroy(bossShip.gameObject);
        bossShip = null;
        MaxTier = BlockDef.MaxMk;
        var gm = GameManager.Instance;
        if (gm != null) gm.ClearPopulationOverride();
    }

    // Called from GameManager.Launch — the player has left the shipyard.
    public void OnLaunch()
    {
        if (!Active || Current == null) return;
        if (!launchedOnce)
        {
            launchedOnce = true;
            if (stage > 0) Say("MAB|Picking up where you left off. Step " + (stage + 1) + ".");
            else if (Current.intro != null) Say(Current.intro);
            // The opening stage's own lines and choice play here, since NextStage
            // never runs for the opening objective.
            var o = Stage;
            if (o != null)
            {
                if (o.lines != null) Say(o.lines);
                if (o.choice != null) QueueChoice(o.choice, null);
            }
        }
        StartStage();
        SpawnNpcs();
    }

    // The shipyard gate for IV-4: the Choir asked for a shape, not a ship.
    public bool HullGateOk(ShipBlueprint bp, out string why)
    {
        why = "";
        if (!Active || Current == null) return true;

        // The shipyard only gates PLACING a block, so a design saved in Free
        // Flight (where every tier is open) would otherwise fly straight into
        // Act I with third-generation hardware the story hasn't handed over.
        foreach (var kv in bp.Blocks)
            if (kv.Value.mk > MaxTier)
            {
                why = ShipBlueprint.MarkName(kv.Value.mk) + " hardware isn't yours yet — " +
                      "rebuild with Mk " + (MaxTier == 2 ? "II" : "I") + " or lower";
                return false;
            }

        // A step that is flown into somebody's bay needs a ship that fits through the door.
        if (bp.Big && StepsTo("DOCK") >= 0 && StepsTo("DOCK") != Never)
        {
            why = "Too big for the bay in this mission — bring a ship under " + ShipBlueprint.BigFrom + " blocks";
            return false;
        }

        if (!Current.requireResonantHull) return true;

        int mk3 = 0;
        foreach (var kv in bp.Blocks) if (kv.Value.mk >= 3) mk3++;
        if (mk3 < 3)
        {
            why = "The Choir needs 3 Mk III blocks — you have " + mk3;
            return false;
        }
        var w = bp.Weigh();
        if (w.push <= 0f) { why = "The hull needs engines"; return false; }
        if (!w.Straight)
        {
            why = "Thrust line off the mass line by " + w.Veer.ToString("0.00") +
                  " — align the markers";
            return false;
        }
        return true;
    }

    // The player was stranded and rebuilt; resume the mission at this stage.
    public void OnPlayerRebuild()
    {
        if (!Active) return;
        stageTimer = 0f;
        ClearMissionShips();
        ClearNpcs(); // ClearWorld took the ships; take the points too
        bossShip = null; // respawns with full hull when the stage restarts
    }

    // ── Things to do and things to break ─────────────────────────────────────

    // A lesson (ObjKind.Do) finishes when the pilot does the thing. Some of it
    // can be seen (on foot, at the marker); the rest is reported through Did.
    bool deed, skipAsked;
    float doT;
    const float SkipAfter = 30f;

    public static void Did(string act) { if (Asks(act)) Instance.deed = true; }

    public static bool Asks(string act)
    {
        var o = Instance != null && Instance.Active && !Instance.complete ? Instance.Stage : null;
        return o != null && o.kind == ObjKind.Do && o.act == act;
    }

    // How many steps until this mission asks for `act`: 0 now, less than that done.
    public const int Never = 99;
    public static int StepsTo(string act)
    {
        if (Instance == null || !Instance.Active || Instance.Current == null) return Never;
        var all = Instance.Current.objectives;
        for (int i = 0; i < all.Length; i++) if (all[i].act == act) return i - Instance.stage;
        return Never;
    }

    // Any gun will bring down what this stage wants down.
    public static bool Breaching
    {
        get
        {
            var o = Instance != null && Instance.Active && !Instance.complete ? Instance.Stage : null;
            return o != null && (o.kind == ObjKind.Raze || o.kind == ObjKind.Do && o.act == "CUT");
        }
    }
    public static bool Digging => Asks("DIG");

    bool Doing(GameManager gm, Objective o, bool near)
    {
        var foot = gm.Foot;
        bool out_ = foot != null && foot.Outside;
        switch (o.act)
        {
            case "MAP":   return gm.MapShown;
            case "GATE":  return deed || gm.ZoneName != "SPACE"; // or flew it the long way
            case "OUT":   return out_;
            case "WALK":  return out_ && !foot.Riding && near;
            case "BIKE":  return out_ && foot.Riding && near;
            case "JET":   return out_ && !foot.Riding && foot.Height > 9f;
            case "BOARD": return foot == null;
            case "DOCK":  return Boarding.Decks != null && out_;
            case "POWER": return Boarding.Decks != null && Boarding.Powered;
            case "CRAFT": return deed || Crafting.MadeAny; // an old hand has nothing to prove
            default:      return deed;
        }
    }

    static string How(string act)
    {
        bool touch = TouchControls.Enabled;
        switch (act)
        {
            case "MAP":    return touch ? "Tap MAP" : Keys.Prompt(Key.Map, "open the map");
            case "GATE":   return "Fly into the ring, pick a world";
            case "OUT":    return touch ? "Fly low, tap LAND" : "Fly low, then " + Keys.Name(Key.Land) + " to land";
            case "WALK":   return touch ? "Land, then walk to the mark" : Keys.Name(Key.Land) + " to land, then walk to the mark";
            case "BIKE":   return touch ? "On foot: tap SPEEDER, ride there" : "On foot: " + Keys.Name(Key.Bike) + " for the speeder";
            case "JET":    return touch ? "On foot: hold JET" : "On foot: hold " + Keys.Name(Key.Jump) + " to fly";
            case "BOARD":  return touch ? "CALL SHIP, then BOARD" : Keys.Name(Key.Call) + " calls the ship, " + Keys.Name(Key.Use) + " boards";
            case "TALK":   return touch ? "Land, walk up, tap TALK" : "Land, walk up to someone, " + Keys.Name(Key.Use);
            case "GARAGE": return touch ? "Land, walk to the garage door" : "Walk to the garage door, press 1";
            case "ROB":    return touch ? "Walk to the bank, tap ROB" : "Walk to the bank, " + Keys.Name(Key.Use) + ", then get away";
            case "CUT":    return "Shoot a pylon until it falls";
            case "FLARE":  return touch ? "Tap FLR" : Keys.Prompt(Key.Flares, "drop flares");
            case "GEAR":   return "Laser, web, tether or pulse: fit one, use it";
            case "DIG":    return "Shoot the open ground";
            case "LANDING": return touch ? "Tap LEGS: up, then down again" : Keys.Name(Key.Landing) + " folds it, " + Keys.Name(Key.Landing) + " again brings it down";
            case "CRAFT":  return touch ? "On the pad: REFIT, then the bench" : "On the pad: " + Keys.Name(Key.Use) + ", then the bench";
            case "DOCK":
            case "POWER":
            case "BRIDGE": return Boarding.How(act, touch);
            default:       return "";
        }
    }

    // Everything this mission builds in the zone we are in, once each. Only the
    // piece the stage is about can be hurt.
    readonly Dictionary<string, StoryRig> rigs = new Dictionary<string, StoryRig>();

    void TickRigs(GameManager gm)
    {
        if (gm.Surface == null) return;
        var now = Stage;
        foreach (var o in Current.objectives)
        {
            if (o.rig.Length == 0 || o.zone != gm.ZoneName) continue;
            StoryRig r;
            if ((!rigs.TryGetValue(o.rig, out r) || r == null) && Razed(o.rig)) continue; // you brought it down before
            if (r == null)
                rigs[o.rig] = r = StoryRig.Raise(o.rig, RigParts(o.rig), gm.Surface, o.offset);
            r.Walls.Shut = now == null || now.kind != ObjKind.Raze || now.rig != o.rig;
        }
    }

    // Broken in an earlier step, and nothing still to come needs it standing.
    bool Razed(string rig)
    {
        bool down = false;
        for (int i = 0; i < Current.objectives.Length; i++)
            if (Current.objectives[i].rig == rig)
            {
                if (i >= stage) return false;
                down |= Current.objectives[i].kind == ObjKind.Raze;
            }
        return down;
    }

    int RigParts(string rig)
    {
        foreach (var o in Current.objectives) if (o.rig == rig && o.kind == ObjKind.Raze) return EffCount(o);
        return 1;
    }

    StoryRig RigOf(Objective o)
    {
        StoryRig r;
        return o.rig.Length > 0 && rigs.TryGetValue(o.rig, out r) ? r : null;
    }

    void ClearRigs()
    {
        foreach (var r in rigs.Values) if (r != null) Destroy(r.gameObject);
        rigs.Clear();
    }

    // ── Per-frame ────────────────────────────────────────────────────────────

    public void Tick()
    {
        var gm = GameManager.Instance;
        if (gm == null) return;
        PumpComms();

        // Hailing and choices run in Free Flight too (wingman orders).
        TickHail(gm);
        TickChoice();

        if (!Active || Current == null) return;

        hudT -= Time.deltaTime;
        if (hudT <= 0f) { hudT = 0.1f; RefreshHudText(gm); }

        if (complete)
        {
            // Let the outro, the end choice and its reply finish first.
            if (!ChoicePending && comms.Count == 0) completeT -= Time.deltaTime;
            if (completeT <= 0f) FinishMission();
            return;
        }

        if (gm.PlayerShip == null) return;
        TickStill(gm);

        var o = Stage;
        if (o == null) { CompleteMission(); return; }

        TickRigs(gm);
        TickCapital(gm);
        Vector3 me = gm.Focus.position;
        Vector3 marker;
        bool near = false, marked = TryMarker(o, out marker);
        if (marked)
        {
            Vector3 gap = me - marker;
            if (o.kind == ObjKind.Do) gap.y = 0f; // the mark hangs over your head
            near = gap.magnitude <= o.radius;
        }

        if (o.kind == ObjKind.Do)
        {
            bool here = InStageZone(o);
            if (here) doT += Time.deltaTime;
            bool skip = doT > SkipAfter && (skipAsked || Keys.Fixed(KeyCode.Backspace, Keys.Always));
            skipAsked = false;
            if (skip || (here || deed || o.act == "GATE") && !gm.InTransit && Doing(gm, o, near)) NextStage();
            return;
        }

        // Out of the objective's zone: nothing progresses. The HUD says where.
        if (!InStageZone(o))
        {
            // A "fly to planet X" objective issued in space is also satisfied by
            // already being inside X, in case the player dives through the cloud
            // shell before the marker check runs.
            //
            // But only when we came FROM space. "Climb out to open space" has the
            // identical signature — zone SPACE, anchor = the planet you are
            // standing on — and would otherwise complete the instant it began,
            // ending three missions while the player was still on the surface.
            bool cameFromSpace = stage == 0 || Current.objectives[stage - 1].zone == "SPACE";
            if (o.kind == ObjKind.Goto && cameFromSpace && o.anchor == gm.ZoneName) NextStage();
            return;
        }

        switch (o.kind)
        {
            case ObjKind.Goto:
                if (near) NextStage();
                break;

            case ObjKind.Kill:
                if (killCount >= EffCount(o)) NextStage();
                break;

            case ObjKind.Raze:
                var rig = RigOf(o);
                if (rig != null && rig.Down >= EffCount(o)) NextStage();
                break;

            case ObjKind.Mine:
                if (mineCount >= EffCount(o)) NextStage();
                break;

            case ObjKind.Survive:
                stageTimer += Time.deltaTime;
                if (stageTimer >= o.time) NextStage();
                break;

            case ObjKind.Defend:
                // The clock only runs while you are actually holding the point.
                if (near) stageTimer += Time.deltaTime;
                if (stageTimer >= o.time) NextStage();
                break;

            case ObjKind.Scan:
            case ObjKind.Retrieve:
                // Holds rather than resets if you drift out — forgiving, and it
                // keeps the surface wrap from ever cancelling a scan.
                if (near) stageTimer += Time.deltaTime;
                if (stageTimer >= Mathf.Max(1f, o.time)) NextStage();
                break;

            case ObjKind.Land:
                if (IsLanded(gm)) NextStage();
                break;

            case ObjKind.Escort:
                TickEscort(gm, o, marker);
                break;
        }
    }

    bool InStageZone(Objective o)
    {
        var gm = GameManager.Instance;
        return gm != null && gm.ZoneName == o.zone;
    }

    // Down and slow: on the carrier pad (or alongside) in space, or on the dirt inside a world.
    bool IsLanded(GameManager gm)
    {
        var ship = gm.PlayerShip;
        if (ship == null || ship.Body == null) return false;
        float speed = ship.Body.isKinematic ? 0f : ship.Body.velocity.magnitude;

        if (gm.Surface != null)
            return ship.transform.position.y - gm.Surface.Center.y
                 - gm.Surface.HeightAt(ship.transform.position) < 22f && speed < 12f;

        if (Carrier.Instance == null) return false;
        if (ship.Big) return Carrier.Instance.CanRefit(ship); // too big for the pad: alongside, where it refits
        Vector3 d = ship.transform.position - Carrier.Instance.PadCenter;
        return d.magnitude < 30f && speed < 8f;
    }

    void TickEscort(GameManager gm, Objective o, Vector3 goal)
    {
        stageTimer += Time.deltaTime;

        // Spawn the hull we are protecting the first time this stage runs.
        missionShips.RemoveAll(s => s == null);
        if (missionShips.Count == 0)
        {
            var ship = gm.SpawnMissionShip(HaulerBlueprint(), Faction.Ally,
                gm.PlayerShip.transform.position - gm.PlayerShip.transform.forward * 30f,
                gm.PlayerShip.transform.rotation, o.escortName);
            if (ship == null) return;
            var pilot = ship.gameObject.AddComponent<EscortPilot>();
            pilot.goal = goal;
            // There's a person in that hull. Hail the ship, you get them.
            string who = NpcData.EscortSpeaker(o.escortName);
            if (who.Length > 0) ship.gameObject.AddComponent<StoryNpc>().who = who;
            missionShips.Add(ship);
            return;
        }

        var escort = missionShips[0];
        if (escort == null) return;
        var p = escort.GetComponent<EscortPilot>();
        if (p != null) p.goal = goal;

        // The three-second floor is a guard, not pacing: an escort that spawns
        // already inside its own goal radius (a mission authored with the
        // rendezvous and the destination too close together) would otherwise
        // tick straight to complete on the first frame it existed.
        if (stageTimer >= 3f && (escort.transform.position - goal).magnitude <= o.radius)
            NextStage();
    }

    // The escort died: replay this stage rather than failing the whole mission.
    public void OnMissionShipLost(Ship ship)
    {
        if (!Active || !missionShips.Contains(ship)) return;
        missionShips.Remove(ship);
        var o = Stage;
        if (o == null || o.kind != ObjKind.Escort) return;
        stageTimer = 0f;
        Say(new[] { "MAB|We lost her. Go again — I'll get another hull out of the bay." });
        var gm = GameManager.Instance;
        if (gm != null) gm.AnnounceMsg("ESCORT LOST — REGROUPING");
    }

    // ── Stage transitions ────────────────────────────────────────────────────

    void NextStage()
    {
        if (pendingChoice != null && Stage != null && pendingChoice == Stage.choice) return; // what comes next may hang on it
        stage++;
        while (Stage != null && !Applies(Stage))
        {
            var c = Stage.choice; // never asked, so never answered
            if (c != null) { ClearFlag(c.yesFlag); ClearFlag(c.noFlag); }
            stage++;
        }
        stageTimer = doT = 0f;
        deed = skipAsked = false;
        killCount = mineCount = 0;
        ClearMissionShips();

        if (Stage == null) { CompleteMission(); return; }
        SaveCheckpoint();
        SFX.Ui(SFX.Id.Confirm, 0.6f);
        StartStage();
        var o = Stage;
        if (o != null && o.act == "CRAFT" && !Crafting.MadeAny) Crafting.Lend(StoryData.FirstPlate);
        if (o != null && o.lines != null) Say(o.lines);
        if (o != null && o.choice != null) QueueChoice(o.choice, null);
    }

    void AnnounceStage()
    {
        var gm = GameManager.Instance;
        var o = Stage;
        if (gm == null || o == null) return;
        gm.AnnounceMsg(o.text.ToUpper());
    }

    void ApplyStagePopulation()
    {
        var gm = GameManager.Instance;
        var o = Stage;
        if (gm == null || o == null) return;
        // Scripted missions own their own sky: the sandbox spawner is told
        // exactly what to keep alive, and asteroid rain is off unless mining.
        gm.SetPopulationOverride(EffEnemies(o), EffAllies(o),
            o.kind == ObjKind.Mine ? Mathf.Max(6, EffCount(o) + 2) : 0, o.heavyWaves);
    }

    void CompleteMission()
    {
        if (complete) return;
        complete = true;
        completeT = 6f;
        if (Current.outro != null) Say(Current.outro);
        if (Current.endChoice != null)
        {
            // Walking out before answering is silence too, and silence is no.
            if (!HasFlag(Current.endChoice.yesFlag)) SetFlag(Current.endChoice.noFlag);
            QueueChoice(Current.endChoice, null);
        }

        var gm = GameManager.Instance;
        // Mission pay: XP and credits by design length, once per clear.
        int lvl = Progression.OnMission(Current.minutes);
        if (Current.bonusCredits > 0) Progression.Refund(Current.bonusCredits);
        if (gm != null)
        {
            gm.AnnounceMsg("MISSION COMPLETE — " + Current.title + "   +" +
                           Progression.MissionXp(Current.minutes) + " XP  +" +
                           (Progression.MissionCredits(Current.minutes) + Current.bonusCredits) + " CR");
            gm.ClearPopulationOverride();
            if (lvl > 0) gm.OnLevelUp(lvl);
        }
        SFX.Ui(SFX.Id.Fanfare, 0.9f);
        Progression.Flush();
        if (IsContract) { Contracts.Replace(Current, Progression.Level); return; }
        ClearCheckpoint(Current);
        SaveProgress(MissionIndex + 1, Current.unlockMk3);
        if (Current.unlockMk3) MaxTier = 3;
    }

    void FinishMission()
    {
        var gm = GameManager.Instance;
        bool contract = IsContract;
        Stop();
        if (gm != null) gm.OnMissionFinished(contract);
    }

    void ClearMissionShips()
    {
        for (int i = missionShips.Count - 1; i >= 0; i--)
            if (missionShips[i] != null) Destroy(missionShips[i].gameObject);
        missionShips.Clear();
    }

    // Scene swaps leave mission ships behind in the old scene, so bring them
    // with the player instead of losing an escort to a cloud shell.
    public void OnZoneChanged()
    {
        var gm = GameManager.Instance;
        if (!Active || gm == null || gm.PlayerShip == null) return;
        var t = gm.PlayerShip.transform;
        for (int i = 0; i < missionShips.Count; i++)
        {
            var s = missionShips[i];
            if (s == null) continue;
            Vector3 pos = t.position - t.forward * 30f + t.right * (i * 14f - 7f);
            s.transform.SetPositionAndRotation(pos, t.rotation);
            if (s.Body != null && !s.Body.isKinematic) s.Body.velocity = t.forward * 20f;
        }
        stageTimer = 0f;
        SpawnNpcs(); // the cast of this zone, placed fresh
        // The stage's capital hull, if this is its zone. Never carried over from
        // the last one: it followed pilots to other worlds, out of everyone's reach.
        if (bossShip != null) Destroy(bossShip.gameObject);
        bossShip = null;
        SpawnBoss();
    }

    // ── Event hooks from GameManager ─────────────────────────────────────────

    public void OnEnemyKilled(Ship s)
    {
        if (!Active || complete) return;
        var o = Stage;
        bool isBoss = s != null && s.missionTag.StartsWith("BOSS:");
        // A boss stage counts only the boss; its guard is just weather.
        if (o == null || o.boss.Length == 0 || isBoss) killCount++;
        if (isBoss) bossShip = null;
        if (++missionKills == 5) OnEvent("KILLS");
    }

    // A ship of the line this mission meets in the zone we are in stands there
    // from the start, trading broadsides, and can be hurt once her step comes.
    void TickCapital(GameManager gm)
    {
        if (gm.InTransit) return;
        for (int i = stage; i < Current.objectives.Length; i++)
        {
            var o = Current.objectives[i];
            if (o.capital < 0 || o.zone != gm.ZoneName) continue;
            if (!FleetBattle.Staged(o.boss))
            {
                Vector3 at;
                if (gm.Surface != null) at = FleetBattle.Hover(gm.Surface, o.offset, o.capital, o.heading);
                else if (ResolveAnchor(o.anchor, out at)) at += o.offset;
                else return;
                FleetBattle.Stage(gm, o.boss, o.capital, o.consort, o.consortSize, at, o.heading);
            }
            FleetBattle.Enemy.Shut = i != stage;
            return;
        }
    }

    public void CapitalDown() { if (Active && !complete && Stage != null && Stage.boss.Length > 0) killCount = 1; }

    // Spawn the stage's capital hull once we are in its zone: near the
    // marker if the stage has one, else out ahead of the player.
    void SpawnBoss(bool announce = true)
    {
        var gm = GameManager.Instance;
        var o = Stage;
        if (gm == null || gm.PlayerShip == null || o == null || o.boss.Length == 0 || o.capital >= 0) return;
        if (bossShip != null || !InStageZone(o) || StepsTo("DOCK") != Never) return; // one we mean to board is Boarding's
        int mk = IsContract ? gm.NpcTier() : EnemyTier;
        var bp = NpcData.BossBlueprint(o.boss, mk);
        var me = gm.PlayerShip.transform;
        Vector3 at;
        if (!TryMarker(o, out at)) at = me.position + me.forward * 420f;
        else at += Vector3.up * 40f;
        var ship = gm.SpawnMissionShip(bp, Faction.Enemy, at,
            Quaternion.LookRotation(me.position - at), "BOSS:" + o.boss);
        if (ship == null) return;
        ship.scoreValue = 3000;
        ship.gameObject.AddComponent<NPCController>().Capital = true; // holds range, no jousting
        bossShip = ship;
        bossBlocks0 = ship.BlockCount;
        if (announce) gm.AnnounceMsg(NpcData.BossName(o.boss) + " — ENGAGING");
    }

    // Everything a stage does when it begins, shared by launch, resume,
    // NextStage and arriving in its zone.
    void StartStage()
    {
        ApplyStagePopulation();
        AnnounceStage(); // the objective names the boss; no second banner
        bossShip = null;
        // You are about to be on foot: whoever is left breaks off.
        if (Stage != null && Stage.kind == ObjKind.Do && EffEnemies(Stage) == 0) GameManager.Instance.SendHostilesHome();
        SpawnBoss(false);
    }
    public void OnAsteroidMined() { if (Active && !complete) mineCount++; }

    // How far along, for friends helping with a contract (Teamwork).
    public bool Finished => complete;
    public int Step => stage;
    public int Tally { get { var o = Stage; return o == null ? 0 : o.kind == ObjKind.Kill ? killCount : o.kind == ObjKind.Mine ? mineCount : o.time > 0f ? (int)stageTimer : 0; } }

    // Something the player just did that the cast might react to:
    // "STRANDED", "BLOCKLOST", "ENTER:<world>", "EXIT", "KILLS", "STILL".
    // Once per mission per event, with a cooldown so barks never pile up.
    public void OnEvent(string evt)
    {
        if (!Active || Current == null || complete) return;
        if (barksFired.Contains(evt) || barkT > 0f) return;
        foreach (var b in NpcData.Barks)
        {
            if (b.evt != evt || !NpcData.InRange(b.from, b.to, MissionIndex)) continue;
            barksFired.Add(evt);
            barkT = BarkCooldown;
            Say(b.lines);
            return;
        }
    }

    // Umbra Vash: sit still long enough and the one voice that insists on
    // the silence breaks it.
    void TickStill(GameManager gm)
    {
        if (barkT > 0f) barkT -= Time.deltaTime;
        var ship = gm.PlayerShip;
        // Not while anchored in turret mode, and not when the objective IS to
        // set down — then stillness is the point, not a lapse.
        var o = Stage;
        if (gm.ZoneName != "Umbra Vash" || ship == null || ship.Body == null ||
            ship.Anchored || (o != null && o.kind == ObjKind.Land)) { stillT = 0f; return; }
        float speed = ship.Body.isKinematic ? 0f : ship.Body.velocity.magnitude;
        stillT = speed < 2f ? stillT + Time.deltaTime : 0f;
        if (stillT >= StillTime) { stillT = 0f; OnEvent("STILL"); }
    }

    // ── Comms ────────────────────────────────────────────────────────────────

    void Say(string[] lines)
    {
        if (lines == null) return;
        foreach (var raw in lines)
        {
            string l = Conditional(raw);
            if (!string.IsNullOrEmpty(l)) comms.Enqueue(l);
        }
    }

    void Say(string line) { Say(new[] { line }); }
    public void Hear(string line) { Say(line); }
    public bool Talking(string who) => string.CompareOrdinal(commsLine, 0, who, 0, who.Length) == 0;

    // ── Hailing ──────────────────────────────────────────────────────────────

    void TickHail(GameManager gm)
    {
        if (hailCooldown > 0f) hailCooldown -= Time.deltaTime;
        hailNpc = null;
        hailWing = null;
        var me = gm.PlayerShip;
        if (me == null || choiceShown || gm.Foot != null) { hailRequested = false; return; }
        Vector3 p = me.transform.position;

        // The story cast first, then any ordinary wingman.
        float best = HailRange;
        foreach (var n in StoryNpc.All)
        {
            if (n == null) continue;
            float d = (n.transform.position - p).magnitude;
            if (d < best) { best = d; hailNpc = n; }
        }
        if (hailNpc == null)
        {
            best = WingHailRange;
            foreach (var s in gm.Ships)
            {
                if (s == null || s == me || s.faction != Faction.Ally) continue;
                float d = (s.transform.position - p).magnitude;
                if (d >= best) continue; // distance first: GetComponent only for candidates
                var npc = s.GetComponent<NPCController>();
                if (npc == null) continue;
                best = d; hailWing = npc;
            }
            if (hailWing != null) CallsignFor(hailWing); // assigned here, not from OnGUI
        }

        bool key = !TouchControls.Enabled && Keys.Down(Key.Hail) && !gm.ShipInputSuspended && !gm.Paused;
        if ((key || hailRequested) && hailCooldown <= 0f && comms.Count == 0 && !ChoicePending)
        {
            hailCooldown = 1.5f;
            if (hailNpc != null) Hail(hailNpc.who);
            else if (hailWing != null) HailWing(hailWing);
        }
        hailRequested = false;
    }


    // First unheard topic in range for this character; after that, a quip.
    void Hail(string who)
    {
        SFX.Ui(SFX.Id.Click, 0.5f, 1.2f);
        var sunside = Parasol.Talk(who); // not of the story: they talk whenever you are there
        if (sunside != null) { Say(sunside); return; }
        int mission = Active ? MissionIndex : -1;
        for (int i = 0; i < NpcData.Topics.Length; i++)
        {
            var t = NpcData.Topics[i];
            if (t.who != who || !NpcData.InRange(t.from, t.to, mission)) continue;
            string key = "H:" + who + ":" + i;
            if (HasFlag(key)) continue;
            // A topic whose every line is gated off by flags isn't available.
            bool any = false;
            foreach (var l in t.lines) if (Conditional(l) != null) { any = true; break; }
            if (!any) continue;
            SetFlag(key);
            Say(t.lines);
            return;
        }
        Say(NpcData.Repeat(who));
    }

    // Wingman orders through the same channel: engage at will, or form on me.
    void HailWing(NPCController wing)
    {
        SFX.Ui(SFX.Id.Click, 0.5f, 1.2f);
        string cs = CallsignFor(wing);
        Say(cs + "|" + (wing.HoldFormation ? "Holding on your wing. Orders?" : "Engaging on my own. Orders?"));
        var c = new Choice
        {
            prompt = cs + " is on the channel.",
            yes = "Engage at will", no = "Form on me", yesFlag = "", noFlag = "",
            yesLines = new[] { cs + "|Engaging. Try to keep up." },
            noLines  = new[] { cs + "|Forming on you. Say when." },
        };
        QueueChoice(c, yes => { if (wing != null) wing.HoldFormation = !yes; });
    }

    string CallsignFor(NPCController wing)
    {
        if (wing.Callsign.Length > 0) return wing.Callsign;
        string prefix = !Active ? "WING" : MissionIndex < 7 ? "GUILD" : MissionIndex < 28 && StoryData.ConcordShare(Current, Stage) == 0f ? "ARDENT" : "CHORUS";
        return wing.Callsign = prefix + " " + NumberWord(++callsignN);
    }

    static string NumberWord(int n)
    {
        string[] w = { "ONE", "TWO", "THREE", "FOUR", "FIVE", "SIX", "SEVEN", "EIGHT", "NINE", "TEN" };
        return n >= 1 && n <= w.Length ? w[n - 1] : n.ToString();
    }

    // ── Choices ──────────────────────────────────────────────────────────────

    void QueueChoice(Choice c, System.Action<bool> cb)
    {
        // The story's question comes before a wingman's: only orders carry a callback.
        if (c == null || pendingChoice != null && onAnswer == null) return;
        pendingChoice = c;
        onAnswer = cb;
        choiceShown = false;
        choiceT = ChoiceTime;
    }

    void ClearChoice()
    {
        pendingChoice = null;
        onAnswer = null;
        choiceShown = false;
        answerRequested = 0;
    }


    void TickChoice()
    {
        if (pendingChoice == null) { answerRequested = 0; return; }

        // Wait for the line that set it up to finish; then it's on the table.
        if (!choiceShown)
        {
            if (comms.Count == 0 && commsLine.Length == 0)
            {
                choiceShown = true;
                SFX.Ui(SFX.Id.Confirm, 0.5f, 0.9f);
            }
            answerRequested = 0;
            return;
        }

        choiceT -= Time.deltaTime;
        bool keys = !TouchControls.Enabled && !GameManager.Instance.Paused;
        if (answerRequested == 1 || (keys && Keys.Down(Key.Yes))) Answer(true);
        else if (answerRequested == 2 || (keys && Keys.Down(Key.No))) Answer(false);
        else if (choiceT <= 0f) Answer(false); // Wrench never speaks; silence is N
        answerRequested = 0;
    }

    void Answer(bool yes)
    {
        var c = pendingChoice;
        var cb = onAnswer;
        ClearChoice();
        if (c == null) return;
        SFX.Ui(SFX.Id.Click, 0.7f, yes ? 1.3f : 0.9f);
        ClearFlag(yes ? c.noFlag : c.yesFlag);
        SetFlag(yes ? c.yesFlag : c.noFlag);
        Say(yes ? c.yesLines : c.noLines);
        if (cb != null) cb(yes);
    }

    // ── The cast in the world ────────────────────────────────────────────────

    void ClearNpcs()
    {
        foreach (var s in companions) if (s != null) Destroy(s.gameObject);
        companions.Clear();
        if (npcRoot != null) Destroy(npcRoot.gameObject);
        npcRoot = null;
        hailNpc = null;
    }

    // Place every post for this mission that belongs in the current zone.
    // Called on launch and after every scene swap, so Nine follows you down
    // into a world and Orrin is only ever found on his floor.
    void SpawnNpcs()
    {
        ClearNpcs();
        var gm = GameManager.Instance;
        if (!Active || gm == null || gm.PlayerShip == null) return;
        npcRoot = new GameObject("StoryCast").transform;
        var pt = gm.PlayerShip.transform;

        foreach (var post in NpcData.Posts)
        {
            if (!NpcData.InRange(post.from, post.to, MissionIndex)) continue;
            if (post.zone != "*" && post.zone != gm.ZoneName) continue;

            if (post.flies)
            {
                Vector3 pos = pt.position + pt.rotation * post.offset;
                var ship = gm.SpawnMissionShip(NpcData.LegionBlueprint(), Faction.Ally,
                                               pos, pt.rotation, "NPC:" + post.who);
                if (ship == null) continue;
                ship.Invulnerable = true;
                var npc = ship.gameObject.AddComponent<NPCController>();
                npc.Callsign = post.who;
                ship.gameObject.AddComponent<StoryNpc>().who = post.who;
                companions.Add(ship);
                continue;
            }

            Vector3 at;
            if (gm.Surface != null) at = gm.Surface.Place(post.offset);
            else
            {
                Vector3 anchor;
                if (!ResolveAnchor(post.anchor, out anchor)) continue;
                at = anchor + post.offset;
            }
            var go = new GameObject("Hail " + post.who);
            go.transform.SetParent(npcRoot, false);
            go.transform.position = at;
            go.AddComponent<StoryNpc>().who = post.who;
            if (gm.Surface != null) gm.Surface.Track(go.transform);

            // A small lit beacon so a shrine or an array reads as a place.
            // The deck already reads as the deck, so the carrier gets none.
            if (post.anchor != "CARRIER")
            {
                var beacon = new GameObject("Beacon");
                beacon.transform.SetParent(go.transform, false);
                beacon.transform.localScale = Vector3.one * 4f;
                beacon.AddComponent<MeshFilter>().mesh = MeshFactory.CreateSphereMesh();
                beacon.AddComponent<MeshRenderer>().material =
                    FX.Standard(new Color(0.3f, 0.9f, 0.7f), new Color(0.3f, 1f, 0.7f) * 1.6f, 0.2f, 0.6f);
                var light = beacon.AddComponent<Light>();
                light.color = new Color(0.4f, 1f, 0.75f);
                light.range = 60f;
                light.intensity = 2.5f;
            }
        }
    }

    void PumpComms()
    {
        if (commsT > 0f) { commsT -= Time.deltaTime; return; }
        if (comms.Count == 0) { commsLine = ""; return; }
        commsLine = comms.Dequeue();
        // Long lines stay up longer; roughly a comfortable reading pace.
        commsT = 2.6f + Body(commsLine).Length * 0.035f;
        SFX.Ui(SFX.Id.Radio, 0.6f);
    }

    static string Speaker(string line)
    {
        int i = line.IndexOf('|');
        return i > 0 ? line.Substring(0, i) : "";
    }

    static string Body(string line)
    {
        int i = line.IndexOf('|');
        return i >= 0 ? line.Substring(i + 1) : line;
    }

    static Color SpeakerColor(string who)
    {
        switch (who)
        {
            case "MAB":   return new Color(1f, 0.82f, 0.45f);
            case "VYRN":  return new Color(0.55f, 0.8f, 1f);
            case "BODE":  return new Color(0.7f, 0.85f, 0.95f);
            case "ASH":   return new Color(0.6f, 1f, 0.8f);
            case "ORRIN": return new Color(0.75f, 1f, 0.85f);
            case "NINE":  return new Color(0.85f, 0.85f, 0.9f);
            case "IRETH": return new Color(1f, 0.7f, 0.8f);
            case "KAST":  return new Color(1f, 0.45f, 0.35f);
            case "GRINDSTONE": return new Color(0.8f, 0.75f, 0.6f);
            case "KEEPER OKE":
            case "WICK":  return Parasol.Tint;
            default:      return new Color(0.45f, 0.95f, 1f); // wingman callsigns
        }
    }

    // ── Marker resolution ────────────────────────────────────────────────────

    // Anchors are named, not hard-coded coordinates, so the world layout can
    // move without silently breaking a mission (see StoryData's header).
    public bool TryMarker(Objective o, out Vector3 pos)
    {
        pos = Vector3.zero;
        var gm = GameManager.Instance;
        if (gm == null || o == null) return false;

        // Meant for a world we are not on (shot down, or picking up where we left off): the way there.
        if (o.zone != "SPACE" && o.zone != gm.ZoneName) return gm.Surface == null && ResolveAnchor(o.zone, out pos);

        bool needsMarker = o.kind == ObjKind.Goto || o.kind == ObjKind.Scan ||
                           o.kind == ObjKind.Defend || o.kind == ObjKind.Retrieve ||
                           o.kind == ObjKind.Escort || o.kind == ObjKind.Raze;
        if (!needsMarker && o.anchor.Length == 0) return false;

        if (o.capital >= 0 && FleetBattle.Staged(o.boss)) { pos = FleetBattle.Enemy.transform.position; return true; }

        // Inside a world, every marker hangs off the surface centre, lifted onto
        // the terrain, at whichever copy of the loop is nearest the player.
        if (gm.Surface != null && o.zone != "SPACE")
        {
            Vector3 me = gm.Focus != null ? gm.Focus.position : gm.Surface.Center;
            var rig = RigOf(o);
            if (rig != null) { pos = rig.Target(me); return true; }
            if (o.anchor == "RAIL" && gm.Surface.Rail != null)
            {
                if (Time.time - railAt > 1f) { railAt = Time.time; rail = gm.Surface.Rail.Closest(me); }
                pos = rail;
                return true;
            }
            var town = gm.Surface.Capital;
            if (town != null && (o.anchor == "GARAGE" || o.anchor == "BANK" || o.anchor == "TOWN"))
            {
                pos = o.anchor == "GARAGE" && town.HasGarage ? town.GarageDoor : o.anchor == "BANK" && town.HasBank ? town.BankDoor : town.transform.position;
                pos = gm.Surface.Nearest(pos + Vector3.up * 3f, me);
                return true;
            }
            pos = gm.Surface.Nearest(gm.Surface.Place(o.offset), me);
            return true;
        }

        Vector3 anchor;
        if (!ResolveAnchor(o.anchor, out anchor)) return false;
        pos = anchor + o.offset;
        return true;
    }

    Vector3 rail;
    float railAt = -9f;

    bool ResolveAnchor(string name, out Vector3 pos)
    {
        pos = Vector3.zero;
        var gm = GameManager.Instance;
        if (gm == null) return false;

        if (name.Length == 0)
        {
            if (gm.PlayerShip == null) return false;
            pos = gm.PlayerShip.transform.position;
            return true;
        }
        if (name == "GATE")
        {
            var g = gm.PlayerShip != null ? gm.NearestGate(gm.PlayerShip.transform.position) : null;
            if (g == null) return false;
            pos = g.transform.position;
            return true;
        }
        if (name == "ARDENT") return Boarding.Marker(gm.Focus != null ? gm.Focus.position : Vector3.zero, out pos);
        if (name == "CARRIER")
        {
            if (Carrier.Instance == null) return false;
            pos = Carrier.Instance.transform.position;
            return true;
        }
        foreach (var def in gm.PlanetDefs)
            if (def.name == name) { pos = def.spacePos; return true; }

        return gm.TryGetPoi(name, out pos);
    }

    // ── HUD ──────────────────────────────────────────────────────────────────

    void RefreshHudText(GameManager gm)
    {
        Boarding.Words();
        hudCode = Current.code + "   " + Current.title;
        var o = Stage;
        hudProgress = o != null ? StageProgress(o) : "";
        Vector3 marker;
        if (o != null && gm.PlayerShip != null && TryMarker(o, out marker))
        {
            float range = (marker - gm.Focus.position).magnitude;
            hudRange = Boarding.Decks != null ? Units.Distance(range, false) : gm.DistanceText(range);
        }
        else hudRange = "";
    }

    // Drawn from GameManager.GuiPlaying. Read-only: no state changes here.
    public void DrawHud(float sw, float sh, GUIStyle small, GUIStyle med,
                        System.Action<Rect> panel, float uiScale, Camera cam)
    {
        DrawHailAndChoice(sw, sh, small, med, panel);
        if (!Active || Current == null) return;

        // Boss bar, top centre: the capital hull's remaining blocks.
        if (BossName.Length > 0)
        {
            float bw = 420f, bx = sw * 0.5f - bw * 0.5f, by = 54f;
            var st = HudSkin.Label;
            st.alignment = TextAnchor.UpperCenter;
            st.normal.textColor = new Color(1f, 0.45f, 0.4f);
            GUI.Label(new Rect(bx, by - 24f, bw, 22f), BossName, st);
            st.normal.textColor = HudSkin.Dim;
            st.alignment = TextAnchor.UpperLeft;
            HudSkin.DrawBar(new Rect(bx, by, bw, 12f), Boss01,
                Color.Lerp(new Color(1f, 0.3f, 0.25f), new Color(1f, 0.6f, 0.3f), 1f - Boss01));
        }

        // Objective card, under the flight panel on the left (which is up to
        // 214 px tall inside a world).
        var o = Stage;
        const float cy = 234f;
        panel(new Rect(10f, cy, 330f, 112f));
        GUI.Label(new Rect(22f, cy + 4f, 310f, 22f), "OBJECTIVE", HudSkin.Heading);
        small.normal.textColor = new Color(0.55f, 0.8f, 1f);
        GUI.Label(new Rect(22f, cy + 24f, 310f, 24f), hudCode, small);
        small.normal.textColor = new Color(0.45f, 0.95f, 1f);

        if (complete)
        {
            small.normal.textColor = new Color(0.4f, 1f, 0.6f);
            GUI.Label(new Rect(22f, cy + 50f, 310f, 24f), "MISSION COMPLETE", small);
            small.normal.textColor = new Color(0.45f, 0.95f, 1f);
        }
        else if (o != null)
        {
            small.normal.textColor = Color.white;
            GUI.Label(new Rect(22f, cy + 48f, 310f, 44f), o.text, small);
            small.normal.textColor = new Color(0.45f, 0.95f, 1f);
            GUI.Label(new Rect(22f, cy + 86f, 310f, 24f), hudProgress, HudSkin.Label);
            // Nobody gets stuck in a lesson.
            if (o.kind == ObjKind.Do && doT > SkipAfter)
            {
                if (TouchControls.Enabled) { if (GUI.Button(new Rect(350f, cy, 80f, 36f), "SKIP", GUI.skin.button)) skipAsked = true; }
                else { panel(new Rect(10f, cy + 116f, 330f, 30f)); GUI.Label(new Rect(22f, cy + 120f, 310f, 24f), "Backspace  —  skip this step", HudSkin.Label); }
            }
        }

        // Objective marker in the world, with range.
        Vector3 marker;
        if (!complete && o != null && cam != null && TryMarker(o, out marker))
        {
            Vector3 sp = cam.WorldToScreenPoint(marker);
            string label = hudRange;

            if (sp.z > 0f)
            {
                float x = sp.x / uiScale, y = sh - sp.y / uiScale;
                GUI.color = new Color(0.4f, 1f, 0.7f, 0.9f);
                GUI.DrawTexture(new Rect(x - 11f, y - 11f, 22f, 2f), Texture2D.whiteTexture);
                GUI.DrawTexture(new Rect(x - 11f, y + 9f, 22f, 2f), Texture2D.whiteTexture);
                GUI.DrawTexture(new Rect(x - 11f, y - 11f, 2f, 22f), Texture2D.whiteTexture);
                GUI.DrawTexture(new Rect(x + 9f, y - 11f, 2f, 22f), Texture2D.whiteTexture);
                GUI.color = Color.white;
                small.alignment = TextAnchor.UpperCenter;
                small.normal.textColor = new Color(0.4f, 1f, 0.7f);
                GUI.Label(new Rect(x - 70f, y + 14f, 140f, 22f), label, small);
                small.normal.textColor = new Color(0.45f, 0.95f, 1f);
                small.alignment = TextAnchor.UpperLeft;
            }
        }
    }

    const float CommsWidth = 730f;
    GUIContent commsContent;
    float commsH;

    // Measured once per line, not on every GUI pass.
    float CommsHeight(GUIStyle style, string body)
    {
        if (commsContent == null || commsContent.text != body)
        {
            commsContent = new GUIContent(body);
            commsH = style.CalcHeight(commsContent, CommsWidth);
        }
        return commsH;
    }

    // The channel: comms subtitle, the hail prompt (a button, so phones can
    // tap it) and the choice card. Drawn in Free Flight too, for wingman
    // orders. Buttons only SET flags that Tick consumes — no state changes
    // in OnGUI.
    void DrawHailAndChoice(float sw, float sh, GUIStyle small, GUIStyle med, System.Action<Rect> panel)
    {
        // Comms subtitle, above the turbo bar.
        if (commsLine.Length > 0)
        {
            string who = Speaker(commsLine), body = Body(commsLine);
            med.fontSize = 18;
            med.alignment = TextAnchor.UpperLeft;
            // Half the script runs to two lines: the panel grows upward to
            // fit, so its foot never drops onto the shield and turbo bars.
            float bodyH = CommsHeight(med, body), top = sh - 74f - 34f - bodyH;
            panel(new Rect(sw * 0.5f - 380f, top, 760f, bodyH + 34f));
            med.normal.textColor = SpeakerColor(who);
            GUI.Label(new Rect(sw * 0.5f - 366f, top + 5f, 700f, 24f), who, med);
            med.normal.textColor = Color.white;
            GUI.Label(new Rect(sw * 0.5f - 366f, top + 27f, CommsWidth, bodyH), body, med);
            med.fontSize = 24;
            med.alignment = TextAnchor.MiddleCenter;
        }

        if (choiceShown && pendingChoice != null)
        {
            var c = pendingChoice;
            panel(new Rect(sw * 0.5f - 380f, sh - 262f, 760f, 124f));
            med.fontSize = 18;
            med.alignment = TextAnchor.UpperLeft;
            med.normal.textColor = new Color(1f, 0.85f, 0.5f);
            GUI.Label(new Rect(sw * 0.5f - 366f, sh - 256f, 730f, 48f), c.prompt, med);
            med.fontSize = 24;
            med.alignment = TextAnchor.MiddleCenter;
            med.normal.textColor = Color.white;

            string y = Keys.Prompt(Key.Yes, c.yes);
            string n = Keys.Prompt(Key.No, c.no);
            if (GUI.Button(new Rect(sw * 0.5f - 366f, sh - 198f, 356f, 40f), y)) answerRequested = 1;
            if (GUI.Button(new Rect(sw * 0.5f + 10f, sh - 198f, 356f, 40f), n)) answerRequested = 2;

            // Time left before silence answers for you.
            GUI.color = new Color(1f, 0.85f, 0.5f, 0.8f);
            GUI.DrawTexture(new Rect(sw * 0.5f - 366f, sh - 150f, 732f * Choice01, 3f), Texture2D.whiteTexture);
            GUI.color = Color.white;
            return;
        }

        string target = HailLabel;
        if (target.Length == 0 || commsLine.Length > 0) return;
        string label = Keys.Prompt(Key.Hail, "HAIL  " + target);
        if (GUI.Button(new Rect(TouchControls.Beside(sw, 340f), sh - 180f, 340f, 36f), label)) hailRequested = true;
    }

    string StageProgress(Objective o)
    {
        if (!InStageZone(o)) return o.zone == "SPACE" ? "Climb out to open space" : "Travel to " + o.zone;
        switch (o.kind)
        {
            case ObjKind.Kill:
                if (o.capital >= 0) return FleetBattle.Goal;
                return o.boss.Length > 0
                    ? Boarding.Fighting ? Boarding.Goal : (bossShip != null ? "Hull  " + Mathf.RoundToInt(Boss01 * 100f) + "%" : "Closing")
                    : "Destroyed  " + killCount + " / " + EffCount(o);
            case ObjKind.Do:       return How(o.act);
            case ObjKind.Raze:
                var rig = RigOf(o);
                return rig == null ? "" : "Down  " + Mathf.Min(rig.Down, EffCount(o)) + " / " + EffCount(o);
            case ObjKind.Mine:     return "Broken  " + mineCount + " / " + EffCount(o);
            case ObjKind.Survive:  return "Hold  " + Mathf.Max(0f, o.time - stageTimer).ToString("0") + "s";
            case ObjKind.Defend:   return "On station  " + stageTimer.ToString("0") + " / " + o.time.ToString("0") + "s";
            case ObjKind.Scan:
            case ObjKind.Retrieve: return "Reading  " + Mathf.RoundToInt(Mathf.Clamp01(stageTimer / Mathf.Max(1f, o.time)) * 100f) + "%";
            case ObjKind.Land:     return LandHow();
            case ObjKind.Escort:   return missionShips.Count > 0 ? "Keep her alive" : "Forming up";
            default:               return "";
        }
    }

    static string LandHow()
    {
        var gm = GameManager.Instance;
        return gm.Surface != null ? "Low, under 40 km/h" : gm.PlayerShip != null && gm.PlayerShip.Big ? "Under 20 km/h alongside the carrier" : "Under 20 km/h on the pad";
    }

    // Where the radar should show the objective (GameManager.DrawRadar).
    public bool RadarMarker(out Vector3 pos)
    {
        pos = Vector3.zero;
        if (!Active || complete) return false;
        var o = Stage;
        return o != null && TryMarker(o, out pos);
    }

    // ── Blueprints ───────────────────────────────────────────────────────────

    // Slow, fat and unarmed — every escort in the campaign flies one of these.
    //
    // ORDER MATTERS: TryAdd refuses a cell with no face-adjacent neighbour, so
    // the spine has to grow outward from the core before anything hangs off it.
    // Building it outside-in silently drops most of the hull (and every engine).
    public static ShipBlueprint HaulerBlueprint()
    {
        var bp = new ShipBlueprint();
        var hull = new BlockDef(BlockType.Hull);

        // Spine, outward from the core in both directions.
        for (int z = 1; z <= 2; z++) bp.TryAdd(new Vector3Int(0, 0, z), hull);
        for (int z = -1; z >= -2; z--) bp.TryAdd(new Vector3Int(0, 0, z), hull);

        // Flanks, each cell now adjacent to the spine.
        for (int z = -2; z <= 2; z++)
        {
            bp.TryAdd(new Vector3Int(1, 0, z), hull);
            bp.TryAdd(new Vector3Int(-1, 0, z), hull);
        }

        // Cargo armour on the spine, engines off the stern, jets underneath.
        bp.TryAdd(new Vector3Int(0, 1, 0), new BlockDef(BlockType.Armor));
        bp.TryAdd(new Vector3Int(0, 1, -1), new BlockDef(BlockType.Armor));
        bp.TryAdd(new Vector3Int(0, 0, -3), new BlockDef(BlockType.Thruster, 2));
        bp.TryAdd(new Vector3Int(1, 0, -3), new BlockDef(BlockType.Thruster, 2));
        bp.TryAdd(new Vector3Int(-1, 0, -3), new BlockDef(BlockType.Thruster, 2));
        bp.TryAdd(new Vector3Int(0, -1, 0), new BlockDef(BlockType.Steering, 2));
        bp.TryAdd(new Vector3Int(0, -1, -2), new BlockDef(BlockType.Steering, 2));
        return bp;
    }
}

// Flies a mission ship to a point and ignores the war. Deliberately not
// NPCController: escorts must travel, not dogfight or fall into formation.
public class EscortPilot : MonoBehaviour
{
    public Vector3 goal;
    Ship ship;

    void Awake() { ship = GetComponent<Ship>(); }

    void Update()
    {
        if (ship == null || ship.Body == null || ship.Body.isKinematic) return;

        Vector3 local = transform.InverseTransformPoint(goal);
        float dist = local.magnitude;
        Vector3 dir = local / Mathf.Max(dist, 0.01f);

        ship.TorqueInput = new Vector3(
            Mathf.Clamp(-dir.y * 2f, -1f, 1f),
            Mathf.Clamp(dir.x * 2f, -1f, 1f),
            Mathf.Clamp(-ship.Body.angularVelocity.z * 0.4f, -1f, 1f));

        ship.ThrustInput = dir.z > 0.35f && dist > 45f ? 0.85f : 0f;
        ship.Brake = dist < 35f;
        ship.Boost = dist > 900f; // long hauls: don't make the player wait
    }
}
