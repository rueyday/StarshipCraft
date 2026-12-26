using System.Collections.Generic;
using UnityEngine;

// The pilot's profile: XP, level, credits, and what the shipyard will sell.
// One profile across Free Flight and the story — XP comes from battle
// (kills, mining) and from missions, and the gates apply everywhere.
//
// Cost model is a BUILD BUDGET, not a bill: placing a block spends credits,
// removing it refunds them, and repairs after being stranded are free
// (EnterBuild rebuilds the intact design). Mk I hull, engine, jets and gun
// cost nothing, so a flyable ship is always buildable with an empty wallet;
// credits bite where they should — on upgrades and the heavy parts.
//
// Two gates stack: this profile's level, and the campaign's plot tier
// (Campaign.MaxTier: Mk III is stolen in III-5). The validator checks that
// mission XP alone reaches the Mk III level before III-5, so the story and
// the shipyard never contradict each other.
public static class Progression
{
    const string KeyXp = "prog_xp", KeyCredits = "prog_credits";

    // Cumulative XP needed to BE each level (index = level - 1). Level 12 is
    // the cap; the last parts unlock there.
    static readonly int[] Thresholds =
        { 0, 200, 500, 900, 1400, 2000, 2800, 3800, 5000, 6500, 8300, 10500 };
    public static int MaxLevel => Thresholds.Length;

    // Cached in memory: the shipyard palette and the HUD read these many
    // times a frame, and a kill in a firefight must never touch the disk.
    // Writes go through PlayerPrefs immediately; the flush to disk waits for
    // Flush() (shipyard entry, mission clear, quit).
    static int xp, credits;
    static bool loaded, dirty;

    static void Load()
    {
        if (loaded) return;
        loaded = true;
        xp = PlayerPrefs.GetInt(KeyXp, 0);
        credits = PlayerPrefs.GetInt(KeyCredits, 0);
    }

    // PlayerPrefs was rewritten underneath us (SaveGame).
    public static void Reload() { loaded = dirty = false; }

    public static int Xp
    {
        get { Load(); return xp; }
        private set { Load(); xp = value; PlayerPrefs.SetInt(KeyXp, xp); dirty = true; }
    }

    public static int Credits
    {
        get { Load(); return credits; }
        private set { Load(); credits = Mathf.Max(0, value); PlayerPrefs.SetInt(KeyCredits, credits); dirty = true; }
    }

    public static void Flush()
    {
        Crafting.Flush(); // what they carry is worth keeping at the same moments
        if (!dirty) return;
        dirty = false;
        PlayerPrefs.Save();
    }

    public static int Level => LevelFor(Xp);

    public static int LevelFor(int xp)
    {
        int lvl = 1;
        for (int i = 1; i < Thresholds.Length; i++) if (xp >= Thresholds[i]) lvl = i + 1;
        return lvl;
    }

    public static int XpForLevel(int level) =>
        Thresholds[Mathf.Clamp(level, 1, Thresholds.Length) - 1];

    // 0..1 progress toward the next level (1 at the cap).
    public static float Level01
    {
        get
        {
            int lvl = Level;
            if (lvl >= MaxLevel) return 1f;
            int a = Thresholds[lvl - 1], b = Thresholds[lvl];
            return Mathf.Clamp01((Xp - a) / (float)(b - a));
        }
    }

    // ── Rewards ──────────────────────────────────────────────────────────────
    // Each returns the new level if one was reached, else 0.

    // THE tuning knob for how fast battle levels you: a fighter (500) pays
    // 50 XP, a gunship (900) 90 — so ten kills roughly equal one mission
    // clear, and the cap lands in the back half of the campaign.
    public static int OnKill(int scoreValue)   => Grant(scoreValue / 10, scoreValue / 10);
    public static int OnMine(int scoreValue)   => Grant(Mathf.Max(1, scoreValue / 20), Mathf.Max(1, scoreValue / 10));
    public static int OnMission(int minutes)   => Grant(MissionXp(minutes), MissionCredits(minutes));

    public static int OnJob(int xp, int credits) => Grant(xp, credits); // Jobs, on the ground

    // Tuned so mission pay alone reaches Mk III's level before III-5 hands it
    // over, and the cap lands in Act V — kills on top of that run ahead of it.
    public static int MissionXp(int minutes)      => minutes * 10;
    public static int MissionCredits(int minutes) => minutes * 15;

    static int Grant(int xp, int credits)
    {
        int before = Level;
        Xp = Xp + Mathf.Max(0, xp);
        Credits = Credits + Mathf.Max(0, credits);
        int after = Level;
        if (after > before) Flush(); // a level is worth a disk write; a kill isn't
        return after > before ? after : 0;
    }

    public static bool TrySpend(int credits)
    {
        if (credits <= 0) return true;
        if (Credits < credits) return false;
        Credits = Credits - credits;
        return true;
    }

    public static void Refund(int credits)
    {
        if (credits <= 0) return;
        Credits = Credits + credits;
    }

    public static void Reset()
    {
        PlayerPrefs.DeleteKey(KeyXp);
        PlayerPrefs.DeleteKey(KeyCredits);
        xp = 0; credits = 0; loaded = true; dirty = false;
        PlayerPrefs.Save();
    }

    // ── The basic shield ─────────────────────────────────────────────────────
    // Fitted to every ship the pilot flies, whatever it is built of: soaks a few
    // hits, then needs peace and quiet to come back. Shield blocks are the real
    // thing: a separate, bigger pool on top, that recovers sooner and faster.
    // The marks bought are campaign flags, like the speeder's.
    public const int MaxField = 4;
    static readonly int[] fieldHits = { 2, 3, 4, 6 };
    static readonly int[] fieldCost = { 120, 320, 700 };

    public static int FieldLevel
    {
        get
        {
            for (int n = MaxField; n > 1; n--) if (Campaign.HasFlag(fieldFlag[n - 1])) return n;
            return 1;
        }
    }
    static readonly string[] fieldFlag = { "", "FIELD:2", "FIELD:3", "FIELD:4" };

    public static int FieldHits(int level) => fieldHits[Mathf.Clamp(level, 1, MaxField) - 1];
    public static int FieldCost(int level) => level >= MaxField ? 0 : fieldCost[Mathf.Max(1, level) - 1]; // to the next one

    public static bool UpgradeField()
    {
        int now = FieldLevel;
        if (now >= MaxField || !TrySpend(FieldCost(now))) return false;
        Campaign.SetFlag(fieldFlag[now]);
        Flush();
        return true;
    }

    // ── The core ─────────────────────────────────────────────────────────────
    // The one block every ship has. A better one is fitted to whatever the pilot
    // flies, so ship codes never carry it. It hurries the basic shield back, and
    // an anchored ship throws a dome round itself that stops fire from outside.
    public const int MaxCore = 3;
    static readonly int[] coreCost = { 400, 1100 }, coreLevel = { 1, 4, 9 }, domeHits = { 0, 6, 12 };
    static readonly float[] domeRadius = { 0f, 16f, 28f }, corePace = { 1f, 1.4f, 2f };
    static readonly string[] coreFlag = { "", "CORE:2", "CORE:3" };

    public static int CoreMark => Campaign.HasFlag(coreFlag[2]) ? 3 : Campaign.HasFlag(coreFlag[1]) ? 2 : 1;

    static int Row(int mark) => Mathf.Clamp(mark, 1, MaxCore) - 1;
    public static int CoreCost(int mark) => mark >= MaxCore ? 0 : coreCost[Row(mark)];           // to the next one
    public static int CoreLevel(int mark) => coreLevel[Row(mark)];                              // that puts it on sale
    public static int DomeHits(int mark) => domeHits[Row(mark)];
    public static float DomeRadius(int mark) => domeRadius[Row(mark)];
    public static float CorePace(int mark) => corePace[Row(mark)];                              // the basic shield's recovery

    public static bool UpgradeCore()
    {
        int now = CoreMark;
        if (now >= MaxCore || Level < CoreLevel(now + 1) || !TrySpend(CoreCost(now))) return false;
        Campaign.SetFlag(coreFlag[now]);
        Flush();
        return true;
    }

    // ── The catalogue ────────────────────────────────────────────────────────

    // Level at which (type, mk) goes on sale. Mk I basics at level 1.
    public static int LevelOf(BlockType t, int mk)
    {
        switch (t)
        {
            case BlockType.Hull:     return mk >= 3 ? 7 : mk == 2 ? 3 : 1;
            case BlockType.Thruster: return mk >= 3 ? 6 : mk == 2 ? 2 : 1;
            case BlockType.Steering: return mk >= 3 ? 6 : mk == 2 ? 3 : 1;
            case BlockType.Gun:      return mk >= 3 ? 7 : mk == 2 ? 2 : 1;
            case BlockType.Armor:    return mk >= 3 ? 8 : mk == 2 ? 4 : 1;
            case BlockType.Cannon:   return mk >= 3 ? 11 : mk == 2 ? 8 : 4;
            case BlockType.Shield:   return mk >= 3 ? 12 : mk == 2 ? 9 : 5;
            case BlockType.Reactor:  return mk >= 3 ? 12 : mk == 2 ? 9 : 5;
            case BlockType.Missile:  return mk >= 3 ? 10 : mk == 2 ? 7 : 3;
            case BlockType.Web:      return mk >= 3 ? 10 : mk == 2 ? 6 : 2;
            case BlockType.Tether:   return mk >= 3 ? 10 : mk == 2 ? 7 : 3;
            case BlockType.Laser:    return mk >= 3 ? 11 : mk == 2 ? 8 : 4;
            case BlockType.Pulse:    return mk >= 3 ? 12 : mk == 2 ? 9 : 5;
            case BlockType.Heat:     return mk >= 3 ? 12 : mk == 2 ? 9 : 6;
            case BlockType.Turret:   return mk >= 3 ? 11 : mk == 2 ? 8 : 5;
            case BlockType.Hangar:   return mk >= 3 ? 12 : mk == 2 ? 9 : 6;
            case BlockType.Drive:    return mk >= 3 ? 10 : mk == 2 ? 7 : 5;
            case BlockType.Landing:  return mk >= 3 ? 7 : mk == 2 ? 3 : 1;
            default:                 return 1;
        }
    }

    // Credits to place one block.
    public static int CostOf(BlockType t, int mk)
    {
        switch (t)
        {
            case BlockType.Hull:     return mk >= 3 ? 120 : mk == 2 ? 40 : 0;
            case BlockType.Thruster: return mk >= 3 ? 180 : mk == 2 ? 60 : 0;
            case BlockType.Steering: return mk >= 3 ? 150 : mk == 2 ? 50 : 0;
            case BlockType.Gun:      return mk >= 3 ? 200 : mk == 2 ? 70 : 0;
            case BlockType.Armor:    return mk >= 3 ? 240 : mk == 2 ? 90 : 20;
            case BlockType.Cannon:   return mk >= 3 ? 500 : mk == 2 ? 300 : 150;
            case BlockType.Shield:   return mk >= 3 ? 600 : mk == 2 ? 380 : 200;
            case BlockType.Reactor:  return mk >= 3 ? 520 : mk == 2 ? 320 : 160;
            case BlockType.Missile:  return mk >= 3 ? 450 : mk == 2 ? 260 : 120;
            case BlockType.Web:
            case BlockType.Tether:   return mk >= 3 ? 400 : mk == 2 ? 220 : 90;
            case BlockType.Laser:    return mk >= 3 ? 520 : mk == 2 ? 300 : 140;
            case BlockType.Pulse:    return mk >= 3 ? 480 : mk == 2 ? 280 : 120;
            case BlockType.Heat:     return mk >= 3 ? 560 : mk == 2 ? 360 : 180;
            case BlockType.Turret:   return mk >= 3 ? 540 : mk == 2 ? 320 : 160;
            case BlockType.Hangar:   return mk >= 3 ? 1200 : mk == 2 ? 750 : 400;
            case BlockType.Drive:    return mk >= 3 ? 850 : mk == 2 ? 480 : 220;
            case BlockType.Landing:  return 0; // every mark: nobody may launch without it, so nobody pays for it
            default:                 return 0;
        }
    }

    public static int CostOf(BlockDef d) => d.type == BlockType.Hull && d.mat > 0 ? Mats.Of(d.mat).cost : CostOf(d.type, d.mk);

    // Both gates: the profile's level and the campaign's plot tier.
    public static bool Unlocked(BlockType t, int mk) =>
        Level >= LevelOf(t, mk) && mk <= Campaign.MaxTier;

    public static bool UnlockedAt(int level, BlockType t, int mk) => level >= LevelOf(t, mk);

    // Highest mark of a type the profile may use (0 = none).
    public static int BestMk(BlockType t)
    {
        int best = 0;
        for (int mk = 1; mk <= BlockDef.MaxMk; mk++) if (Unlocked(t, mk)) best = mk;
        return best;
    }

    public static int CostOf(ShipBlueprint bp)
    {
        int c = 0;
        foreach (var kv in bp.Blocks) c += CostOf(kv.Value);
        return c;
    }

    // Everything a level puts on sale — for the level-up banner.
    public static string UnlocksAt(int level)
    {
        var parts = new List<string>();
        foreach (BlockType t in System.Enum.GetValues(typeof(BlockType)))
        {
            if (t == BlockType.Core) continue;
            for (int mk = 1; mk <= BlockDef.MaxMk; mk++)
                if (LevelOf(t, mk) == level)
                    parts.Add((ShipBlueprint.TypeName(t) + " " + ShipBlueprint.MarkName(mk)).ToUpper());
        }
        return string.Join(" · ", parts.ToArray());
    }

    // A saved design may carry parts this profile can't use yet (built in an
    // earlier session, or pasted). Clamp each block to the best unlocked mark
    // of its type, drop types with nothing unlocked, and prune. Returns the
    // number of blocks changed or removed. Never charges: what you already
    // own is yours.
    public static int Sanitize(ShipBlueprint bp)
    {
        var fixes = new List<KeyValuePair<Vector3Int, BlockDef>>();
        var drops = new List<Vector3Int>();
        foreach (var kv in bp.Blocks)
        {
            if (kv.Value.type == BlockType.Core) continue;
            bool known = Crafting.Known(kv.Value.mat);
            if (known && Unlocked(kv.Value.type, kv.Value.mk)) continue;
            int best = BestMk(kv.Value.type);
            if (best == 0) drops.Add(kv.Key);
            else fixes.Add(new KeyValuePair<Vector3Int, BlockDef>(kv.Key, new BlockDef(kv.Value.type, Mathf.Min(best, kv.Value.mk), known ? kv.Value.mat : 0, kv.Value.shape, kv.Value.turn)));
        }
        foreach (var f in fixes) bp.Put(f.Key, f.Value);
        int n = fixes.Count;
        foreach (var d in drops) n += bp.Remove(d).Count; // the drop plus any orphans
        return n;
    }
}
