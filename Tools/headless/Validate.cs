using System;
using System.Collections.Generic;
using UnityEngine;

// Headless validator for the campaign, cast, progression and contract tables.
// Runs under mono against a dll of Assets/Script (see run.sh) — no editor, a
// few seconds. Every rule here exists because breaking it shipped a real bug
// or would produce one silently; the list is in docs/STORY.md §7.
static class Validate
{
    static int fails;
    static void Fail(string s) { fails++; Console.WriteLine("FAIL: " + s); }

    static readonly HashSet<string> setBy = new HashSet<string>();
    static readonly HashSet<string> readBy = new HashSet<string>();
    static readonly Dictionary<string, float> loops = new Dictionary<string, float> {
        {"Korrath",6000},{"Vessa",4000},{"Titanhold",9000},{"Emberfall",5000},{"Lumen Vash",5500},{"Umbra Vash",7000}};

    static void ScanLine(string ctx, string l)
    {
        if (l.Length == 0) { Fail(ctx + " empty line"); return; }
        if (l[0] == '?' || l[0] == '!')
        {
            int c = l.IndexOf(':');
            if (c < 2) { Fail(ctx + " bad prefix: " + l); return; }
            readBy.Add(l.Substring(1, c - 1));
            l = l.Substring(c + 1);
        }
        if (l.IndexOf('|') <= 0) Fail(ctx + " no speaker: " + l);
    }

    static void ScanChoice(string ctx, Choice c)
    {
        if (c == null) return;
        if (string.IsNullOrEmpty(c.prompt) || string.IsNullOrEmpty(c.yes) || string.IsNullOrEmpty(c.no)) Fail(ctx + " choice missing text");
        if (c.yesLines == null || c.yesLines.Length == 0) Fail(ctx + " choice has no yes lines");
        if (c.noLines == null || c.noLines.Length == 0) Fail(ctx + " choice has no no lines");
        if (!string.IsNullOrEmpty(c.yesFlag)) setBy.Add(c.yesFlag);
        if (!string.IsNullOrEmpty(c.noFlag)) setBy.Add(c.noFlag);
        if (string.IsNullOrEmpty(c.yesFlag) && string.IsNullOrEmpty(c.noFlag)) Fail(ctx + " choice sets no flag — a false choice");
        if (c.yesLines != null) foreach (var l in c.yesLines) ScanLine(ctx + " yes", l);
        if (c.noLines != null) foreach (var l in c.noLines) ScanLine(ctx + " no", l);
    }

    // A boss stage must be Kill/count 1 and its hull must actually build at
    // every mark (TryAdd silently drops cells added before their neighbour).
    static void CheckBoss(string oc, Objective o)
    {
        if (o.boss.Length == 0) return;
        if (o.kind != ObjKind.Kill || o.count != 1) Fail(oc + " boss stage must be Kill with count 1");
        for (int mk = 1; mk <= BlockDef.MaxMk; mk++)
        {
            var bp = NpcData.BossBlueprint(o.boss, mk);
            if (bp == null || bp.Blocks.Count < 38) Fail(oc + " boss " + o.boss + " mk" + mk + " built only " + (bp == null ? 0 : bp.Blocks.Count) + " blocks (TryAdd order?)");
            if (bp != null && bp.Count(BlockType.Thruster) < 3) Fail(oc + " boss has no engine bank");
            if (bp != null && bp.Count(BlockType.Shield) < 2) Fail(oc + " boss has no projectors to shoot off");
        }
        if (NpcData.BossName(o.boss) == o.boss) Fail(oc + " boss key has no display name: " + o.boss);
    }

    static int Main()
    {
        int n = StoryData.MissionCount;
        Console.WriteLine("missions " + n + " acts " + StoryData.ActCount);
        if (n != 42) Fail("expected 42 missions");
        int objs = 0, lines = 0, choices = 0;

        // ── The story ────────────────────────────────────────────────────────
        for (int i = 0; i < n; i++)
        {
            var m = StoryData.At(i);
            string ctx = m.code;
            if (m.intro != null) foreach (var l in m.intro) { lines++; ScanLine(ctx + " intro", l); }
            if (m.outro != null) foreach (var l in m.outro) { lines++; ScanLine(ctx + " outro", l); }
            if (m.endChoice != null) { choices++; ScanChoice(ctx + " end", m.endChoice); }
            for (int s = 0; s < m.objectives.Length; s++)
            {
                var o = m.objectives[s];
                objs++;
                string oc = ctx + "/" + s;
                if (o.lines != null) foreach (var l in o.lines) { lines++; ScanLine(oc, l); }
                if (o.choice != null) { choices++; ScanChoice(oc, o.choice); }
                // No combination of flags may drop a count to zero or a population negative.
                if (o.mods != null)
                {
                    int worstCount = o.count, worstEn = o.enemies, worstAl = o.allies;
                    foreach (var md in o.mods)
                    {
                        readBy.Add(md.flag.TrimStart('!'));
                        if (md.count < 0) worstCount += md.count;
                        if (md.enemies < 0) worstEn += md.enemies;
                        if (md.allies < 0) worstAl += md.allies;
                    }
                    if ((o.kind == ObjKind.Kill || o.kind == ObjKind.Mine) && worstCount < 1) Fail(oc + " count can reach " + worstCount);
                    if (worstEn < 0 || worstAl < 0) Fail(oc + " population can go negative");
                    if (o.kind == ObjKind.Kill && worstEn == 0 && o.enemies > 0) Fail(oc + " kill stage with zero enemies");
                }
                if ((o.kind == ObjKind.Retrieve || o.kind == ObjKind.Scan || o.kind == ObjKind.Defend || o.kind == ObjKind.Survive) && o.time <= 0f)
                    Fail(oc + " timed objective with zero time");
                CheckBoss(oc, o);
                if (o.zone != "SPACE" && loops.ContainsKey(o.zone))
                {
                    float q = loops[o.zone] / 4f;
                    if (Mathf.Abs(o.offset.x) > q || Mathf.Abs(o.offset.z) > q) Fail(oc + " surface marker beyond quarter loop");
                }
                // You launch AT the carrier: an opening "fly to the carrier" is already true.
                if (s == 0 && o.kind == ObjKind.Goto && o.anchor == "CARRIER" && o.zone == "SPACE" && o.offset.magnitude < o.radius)
                    Fail(oc + " opens with fly-to-carrier");
            }
        }

        // ── The cast ─────────────────────────────────────────────────────────
        foreach (var t in NpcData.Topics)
        {
            if (t.from > t.to || t.from < 0 || t.to >= n) Fail("topic range " + t.who + " " + t.from + "-" + t.to);
            foreach (var l in t.lines) { lines++; ScanLine("topic " + t.who, l); if (!l.Contains(t.who + "|")) Fail("topic speaker mismatch " + l); }
        }
        foreach (var b in NpcData.Barks)
        {
            if (b.from > b.to || b.from < 0 || b.to >= n) Fail("bark range " + b.evt);
            foreach (var l in b.lines) { lines++; ScanLine("bark " + b.evt, l); }
        }
        foreach (var p in NpcData.Posts)
        {
            if (p.from > p.to || p.from < 0 || p.to >= n) Fail("post range " + p.who);
            if (p.zone != "SPACE" && p.zone != "*" && loops.ContainsKey(p.zone))
            {
                float q = loops[p.zone] / 4f;
                if (Mathf.Abs(p.offset.x) > q || Mathf.Abs(p.offset.z) > q) Fail("post beyond quarter loop " + p.who);
            }
            if (p.zone == "SPACE" && string.IsNullOrEmpty(p.anchor)) Fail("space post without anchor " + p.who);
        }
        foreach (var who in new[] { "MAB", "BODE", "VYRN", "ASH", "ORRIN", "NINE", "IRETH", "GRINDSTONE" })
            if (!NpcData.Repeat(who).Contains("|")) Fail("repeat quip " + who);

        // Choices must have teeth: every flag read is settable, every flag set is read.
        foreach (var f in readBy) if (!setBy.Contains(f)) Fail("flag read but never set: " + f);
        foreach (var f in setBy) if (!readBy.Contains(f)) Fail("flag set but never read: " + f);

        // Blueprints actually build (TryAdd order).
        for (int mk = 1; mk <= BlockDef.MaxMk; mk++)
        {
            if (NpcData.LegionBlueprint(mk).Blocks.Count < 9) Fail("Legion mk" + mk + " dropped blocks");
            if (NpcData.LegionHeavyBlueprint(mk).Blocks.Count < 14) Fail("Legion heavy mk" + mk + " dropped blocks");
        }
        if (Campaign.HaulerBlueprint().Blocks.Count < 15) Fail("hauler blueprint dropped blocks");

        // ── Progression: the two Mk III gates agree; the curve is reachable ──
        {
            var types = new[] { BlockType.Hull, BlockType.Armor, BlockType.Thruster, BlockType.Steering,
                                BlockType.Gun, BlockType.Cannon, BlockType.Shield, BlockType.Reactor };
            foreach (var t in types)
                for (int mk = 2; mk <= BlockDef.MaxMk; mk++)
                {
                    if (Progression.LevelOf(t, mk) < Progression.LevelOf(t, mk - 1)) Fail("unlock level not monotonic: " + t);
                    if (Progression.CostOf(t, mk) < Progression.CostOf(t, mk - 1)) Fail("cost not monotonic: " + t);
                    if (Progression.LevelOf(t, mk) > Progression.MaxLevel) Fail("unlock beyond max level: " + t);
                }
            foreach (var t in new[] { BlockType.Hull, BlockType.Thruster, BlockType.Steering, BlockType.Gun })
                if (Progression.CostOf(t, 1) != 0 || Progression.LevelOf(t, 1) != 1) Fail("Mk I basics must be free at level 1: " + t);

            int xp = 0, mk3Index = -1;
            for (int i = 0; i < n; i++)
            {
                var m = StoryData.At(i);
                int level = Progression.LevelFor(xp); // going INTO mission i, from mission pay alone
                int rec = StoryData.RecommendedPower(i);
                int bestBlock = 0;
                foreach (var t in types)
                    for (int mk = 1; mk <= BlockDef.MaxMk; mk++)
                        if (Progression.UnlockedAt(level, t, mk) && mk <= (mk3Index >= 0 && i > mk3Index ? 3 : 2))
                            bestBlock = Math.Max(bestBlock, ShipBlueprint.PowerOf(new BlockDef(t, mk)));
                int reach = 5 + 23 * bestBlock; // core + 23 blocks of the best part on sale
                if (rec > reach * 0.75f) Fail(m.code + " recommends " + rec + " but level " + level + " can reach only ~" + reach);
                if (i > 0 && rec < StoryData.RecommendedPower(i - 1) && StoryData.ActIndexOf(i) == StoryData.ActIndexOf(i - 1))
                    Fail(m.code + " recommended power dips");
                xp += Progression.MissionXp(m.minutes);
                if (m.unlockMk3)
                {
                    mk3Index = i;
                    int lvlAfter = Progression.LevelFor(xp);
                    foreach (var t in types)
                        if (t != BlockType.Cannon && t != BlockType.Shield && t != BlockType.Reactor &&
                            !Progression.UnlockedAt(lvlAfter, t, 3))
                            Fail("Mk III " + t + " needs level " + Progression.LevelOf(t, 3) + " but mission pay reaches only " + lvlAfter + " by " + m.code);
                }
            }
            if (mk3Index < 0) Fail("no mission unlocks Mk III");
            int finalLevel = Progression.LevelFor(xp);
            Console.WriteLine("mission pay alone: level " + finalLevel + " by the end (" + xp + " xp)");
            if (finalLevel < Progression.MaxLevel - 1) Fail("mission pay should get close to the level cap by the finale (reached " + finalLevel + ")");

            // Ship codes carry every type and tier; field repair rebuilds a design.
            var full = new ShipBlueprint();
            int z = 1;
            foreach (var t in types)
                for (int mk = 1; mk <= BlockDef.MaxMk; mk++)
                    full.TryAdd(new Vector3Int(0, 0, z++), new BlockDef(t, mk));
            var back = NetCodec.Decode(NetCodec.Encode(full));
            if (back == null || back.Blocks.Count != full.Blocks.Count) Fail("ship code round-trip lost blocks");
            else foreach (var kv in full.Blocks)
                if (!back.Blocks.ContainsKey(kv.Key) || back.Blocks[kv.Key].type != kv.Value.type || back.Blocks[kv.Key].mk != kv.Value.mk)
                    Fail("ship code round-trip changed " + kv.Key);
            if (full.Power <= 0) Fail("power rating");
            if (!full.Touches(new Vector3Int(1, 0, 3)) || full.Touches(new Vector3Int(5, 5, 5))) Fail("ShipBlueprint.Touches");
        }

        // ── Contracts: roll boards at every level, hold them to the same rules ──
        {
            var anchors = new HashSet<string>(Contracts.Pois);
            foreach (var pl in Contracts.Planets) anchors.Add(pl);
            anchors.Add("CARRIER"); anchors.Add("");
            int rolled = 0;
            var kinds = new HashSet<string>();
            for (int level = 1; level <= Progression.MaxLevel; level++)
                for (int seed = 1; seed <= 40; seed++)
                {
                    var m = Contracts.Generate(seed, level);
                    rolled++;
                    string ctx = "contract L" + level + " #" + seed + " " + m.title;
                    if (string.IsNullOrEmpty(m.title) || m.objectives == null || m.objectives.Length == 0 || m.minutes <= 0) { Fail(ctx + " malformed"); continue; }
                    kinds.Add(m.title.Split(':')[0]);
                    if (m.intro != null) foreach (var l in m.intro) ScanLine(ctx, l);
                    if (m.outro != null) foreach (var l in m.outro) ScanLine(ctx, l);
                    for (int k = 0; k < m.objectives.Length; k++)
                    {
                        var o = m.objectives[k];
                        string oc = ctx + "/" + k;
                        if (!anchors.Contains(o.anchor)) Fail(oc + " unknown anchor " + o.anchor);
                        if (o.zone != "SPACE" && !loops.ContainsKey(o.zone)) Fail(oc + " unknown zone " + o.zone);
                        if (o.zone != "SPACE" && (Math.Abs(o.offset.x) > 1000f || Math.Abs(o.offset.z) > 1000f)) Fail(oc + " surface marker beyond the smallest quarter loop");
                        if ((o.kind == ObjKind.Kill || o.kind == ObjKind.Mine) && o.count < 1) Fail(oc + " count");
                        if ((o.kind == ObjKind.Defend || o.kind == ObjKind.Survive || o.kind == ObjKind.Scan || o.kind == ObjKind.Retrieve) && o.time <= 0f) Fail(oc + " time");
                        if (o.kind == ObjKind.Escort && string.IsNullOrEmpty(o.escortName)) Fail(oc + " escort name");
                        if (k == 0 && o.kind == ObjKind.Goto && o.anchor == "CARRIER" && o.offset.magnitude < o.radius) Fail(oc + " opens already complete");
                        if (k == 0 && o.kind == ObjKind.Land) Fail(oc + " opens on a landing (you launch from the pad)");
                        CheckBoss(oc, o);
                    }
                }
            Console.WriteLine("contracts rolled " + rolled + "  kinds " + kinds.Count);
            if (kinds.Count < 5) Fail("contract generator produced fewer than 5 kinds");
        }

        Console.WriteLine("objectives " + objs + "  lines " + lines + "  choices " + choices +
                          "  flags set " + setBy.Count + "  topics " + NpcData.Topics.Length +
                          "  barks " + NpcData.Barks.Length + "  posts " + NpcData.Posts.Length);
        Console.WriteLine(fails == 0 ? "OK" : fails + " failures");
        return fails == 0 ? 0 : 1;
    }
}
