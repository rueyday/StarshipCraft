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
        {"Korrath",32000},{"Vessa",20000},{"Titanhold",44000},{"Emberfall",24000},{"Lumen Vash",26000},{"Umbra Vash",30000}};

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

    // Things to break and things to do: known by name, possible where they are
    // asked for, and between them every feature the game has to show.
    static readonly HashSet<string> deeds = new HashSet<string>(), broken = new HashSet<string>();
    static bool Afoot(string act) => act == "OUT" || act == "WALK" || act == "BIKE" || act == "JET" || act == "TALK" || act == "GARAGE" || act == "ROB";

    static void CheckDeed(string oc, Mission m, int s)
    {
        var o = m.objectives[s];
        bool space = o.zone == "SPACE";
        if (o.rig.Length > 0)
        {
            if (Array.IndexOf(StoryRig.Names, o.rig) < 0) Fail(oc + " unknown rig " + o.rig);
            if (space) Fail(oc + " rig in open space");
        }
        if (o.kind == ObjKind.Raze)
        {
            if (o.count < 1) Fail(oc + " razes nothing");
            if (o.rig.Length == 0 || StoryRig.Scenery(o.rig)) Fail(oc + " razes something unbreakable");
            broken.Add(o.rig);
            for (int i = 0; i < m.objectives.Length; i++)
                if (i != s && m.objectives[i].kind == ObjKind.Raze && m.objectives[i].rig == o.rig) Fail(oc + " razes the same thing twice");
        }
        bool world = o.anchor == "RAIL" || o.anchor == "TOWN" || o.anchor == "GARAGE" || o.anchor == "BANK";
        if (world && space || o.anchor == "GATE" && !space) Fail(oc + " anchor " + o.anchor + " isn't there");
        if (o.kind != ObjKind.Do) { if (o.act.Length > 0) Fail(oc + " act on a " + o.kind); return; }
        if (Array.IndexOf(StoryData.Deeds, o.act) < 0) Fail(oc + " unknown deed " + o.act);
        deeds.Add(o.act);
        if (Afoot(o.act) && space) Fail(oc + " on foot in space");
        if (Afoot(o.act) && o.enemies > 0) Fail(oc + " on foot under fire");
        if ((o.act == "WALK" || o.act == "BIKE" || Afoot(o.act)) && o.anchor.Length == 0) Fail(oc + " has nowhere to go");
        if (o.act == "WALK" && o.radius < 8f) Fail(oc + " mark too small to walk onto");
        if (o.act == "CUT" && (o.anchor != "RAIL" || o.zone == "Emberfall" || o.zone == "Umbra Vash")) Fail(oc + " no line to cut");
        // Still on foot afterwards, with somewhere to fly: say so first.
        if (Afoot(o.act) && s + 1 < m.objectives.Length)
        {
            var next = m.objectives[s + 1];
            if (next.kind != ObjKind.Do) Fail(oc + " leaves the pilot on foot for " + next.kind);
        }
    }

    static void CheckDeedsUsed()
    {
        foreach (var d in StoryData.Deeds) if (!deeds.Contains(d)) Fail("the story never asks for " + d);
        foreach (var n in StoryRig.Names) if (!StoryRig.Scenery(n) && !broken.Contains(n)) Fail("nothing ever breaks " + n);
        Console.WriteLine("deeds " + deeds.Count + "  things to break " + broken.Count);
    }

    // A boss stage must be Kill/count 1 and its hull must actually build at
    // every mark (TryAdd silently drops cells added before their neighbour).
    // Every world has its own full day's work, told in words that fit the card.
    static void CheckJobs()
    {
        var titles = new HashSet<string>();
        int jobs = 0, pay = 0;
        foreach (var world in new[] { "Korrath", "Vessa", "Titanhold", "Emberfall", "Lumen Vash", "Umbra Vash" })
        {
            var book = JobBook.For(world);
            var kinds = new HashSet<JobKind>();
            if (book.Length != JobBook.PerWorld) Fail("jobs on " + world + ": " + book.Length);
            foreach (var j in book)
            {
                string ctx = "job " + world + " / " + j.title;
                jobs++;
                pay += j.Pay;
                kinds.Add(j.kind);
                if (string.IsNullOrEmpty(j.title) || !titles.Add(j.title)) Fail(ctx + " title missing or used twice");
                if (string.IsNullOrEmpty(j.who) || string.IsNullOrEmpty(j.brief) || string.IsNullOrEmpty(j.done)) Fail(ctx + " is missing words");
                else if (j.brief.Length > 190 || j.done.Length > 120) Fail(ctx + " is too long for its card");
                if ((j.kind == JobKind.Courier || j.kind == JobKind.Gather || j.kind == JobKind.Repair) && j.thing == "") Fail(ctx + " has no thing");
                if (j.count < 1 || j.count > 8) Fail(ctx + " count " + j.count);
                if (j.kind == JobKind.Gather && j.count < 2) Fail(ctx + " gathers one thing");
                if (j.PayAgain * 3 > j.Pay || j.Xp > 100) Fail(ctx + " is worth farming");
            }
            if (kinds.Count < 4) Fail("jobs on " + world + " are all alike");
            if (!kinds.Contains(JobKind.Race)) Fail("no race on " + world);
        }
        if (JobBook.For("Nowhere").Length != 0) Fail("jobs on a world that isn't there");
        Console.WriteLine("jobs " + jobs + "  worth " + pay + " credits");
    }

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

    static string KeyOf(Type t, string field)
    {
        var f = t.GetField(field, System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
        return f == null ? "" : (string)f.GetRawConstantValue();
    }

    // Save codes: nothing lost on the way round, nothing broken or hostile let in.
    static void CheckSaves()
    {
        if (KeyOf(typeof(Progression), "KeyXp") != SaveGame.KeyXp ||
            KeyOf(typeof(Progression), "KeyCredits") != SaveGame.KeyCredits ||
            KeyOf(typeof(Campaign), "KeyProgress") != SaveGame.KeyMissions ||
            KeyOf(typeof(Campaign), "KeyMk3") != SaveGame.KeyMk3 ||
            KeyOf(typeof(Campaign), "KeyFlags") != SaveGame.KeyFlags) Fail("SaveGame's keys differ from the ones progress is saved under");

        // The fullest save there is: every choice, every topic, a ship going both ways from the core.
        var flags = new List<string>(setBy);
        var heard = new Dictionary<string, int>();
        foreach (var t in NpcData.Topics)
        {
            int k;
            heard.TryGetValue(t.who, out k);
            heard[t.who] = k + 1;
            flags.Add("H:" + t.who + ":" + k);
        }
        var bp = new ShipBlueprint();
        for (int i = 1; i <= 90; i++)
        {
            bp.TryAdd(new Vector3Int(0, 0, -i), new BlockDef((BlockType)(1 + i % BlockDef.MaxType), 1 + i % 3));
            bp.TryAdd(new Vector3Int(i, 0, 0), new BlockDef(BlockType.Hull, 1));
        }
        var d = new SaveData { epoch = 3, seq = 70000, xp = 10500, credits = 4321, missions = StoryData.MissionCount,
                               mk3 = true, flags = string.Join("|", flags.ToArray()), ship = NetCodec.Encode(bp) };
        string code = d.Encode();
        var back = SaveData.Decode(code);
        if (back == null || !back.SameProgress(d) || back.epoch != 3 || back.seq != 70000) Fail("save code round trip");
        Console.WriteLine("fullest save code " + code.Length + " characters");
        var fresh = SaveData.Decode(new SaveData().Encode());
        if (fresh == null || !fresh.SameProgress(new SaveData())) Fail("empty save round trip");
        if (SaveData.Decode("  " + code.Substring(0, 40) + "\r\n" + code.Substring(40) + " ") == null) Fail("a line-wrapped save code must still load");

        foreach (var bad in new[] { null, "", "hello", SaveData.Prefix, SaveData.Prefix + "!!!!", SaveData.Prefix + "AAAA", d.ship, code + "A", code + code })
            if (SaveData.Decode(bad) != null) Fail("accepted a bad save code: " + bad);
        for (int i = 0; i < code.Length; i++)
        {
            if (SaveData.Decode(code.Substring(0, i)) != null) Fail("accepted a save code cut at " + i);
            // The last character carries spare bits, so only its value matters there.
            if (i == code.Length - 1) continue;
            string swapped = code.Substring(0, i) + (code[i] == 'A' ? 'B' : 'A') + code.Substring(i + 1);
            if (SaveData.Decode(swapped) != null) Fail("accepted a save code damaged at " + i);
        }

        var evil = SaveData.Decode(new SaveData { epoch = -1, seq = int.MinValue, xp = int.MaxValue, credits = -500, missions = 9999,
                                                  flags = "OK||OK|" + new string('x', 500), ship = "SC1:nonsense" }.Encode());
        if (evil == null) Fail("a hostile save should be clamped, not refused");
        else if (evil.xp != SaveData.MaxXp || evil.credits != 0 || evil.missions != StoryData.MissionCount || evil.epoch != 0 ||
                 evil.seq != 0 || evil.flags != "OK" || evil.ship != "" || Progression.LevelFor(evil.xp) != Progression.MaxLevel)
            Fail("hostile save values got through");
        evil = SaveData.Decode(new SaveData { xp = -5, credits = int.MaxValue, missions = -1 }.Encode());
        if (evil == null || evil.xp != 0 || evil.credits != SaveData.MaxCredits || evil.missions != 0) Fail("hostile save values got through (2)");

        // Which copy wins at startup.
        var a = new SaveData { xp = 900, missions = 5, seq = 9 };
        if (!a.Beats(new SaveData())) Fail("a lost save must come back from the mirror");
        if (a.Beats(a)) Fail("a save must not replace itself");
        if (!a.Beats(new SaveData { xp = 800, missions = 5, seq = 20 })) Fail("more xp must win");
        if (!a.Beats(new SaveData { xp = 900, missions = 4, seq = 20 })) Fail("more missions must win");
        if (!a.Beats(new SaveData { xp = 900, missions = 5, seq = 8 })) Fail("the later save must win a tie");
        if (a.Beats(new SaveData { epoch = 1 })) Fail("the mirror would undo a reset");
        if (!new SaveData { xp = 900 }.WentBackFrom(a) || !new SaveData { missions = 5 }.WentBackFrom(a) || a.WentBackFrom(a) || a.WentBackFrom(null))
            Fail("reset detection");
    }

    // The ready-made ships: buildable by hand, at the level and price on the card.
    // ── Play with friends: the protocol, over a wire made of lists ───────────

    class Wire : INetTransport
    {
        public static Dictionary<string, Wire> Ends = new Dictionary<string, Wire>();
        public string me;
        public readonly List<NetEvent> inbox = new List<NetEvent>();
        public string Status { get { return ""; } }
        public bool StartHost(string arg) { Ends[me] = this; return true; }
        public bool Connect(string to)
        {
            Ends[me] = this;
            Ends[to].inbox.Add(new NetEvent { kind = NetEventKind.Connected, peer = me });
            inbox.Add(new NetEvent { kind = NetEventKind.Connected, peer = to });
            return true;
        }
        public void Close()
        {
            Ends.Remove(me);
            foreach (var e in Ends.Values) e.inbox.Add(new NetEvent { kind = NetEventKind.Disconnected, peer = me });
        }
        public void Poll(double now, List<NetEvent> events) { events.AddRange(inbox); inbox.Clear(); }
        public void Send(string peer, string msg, bool reliable)
        { if (Ends.ContainsKey(peer)) Ends[peer].inbox.Add(new NetEvent { kind = NetEventKind.Message, peer = me, msg = msg }); }
    }

    static void CheckCrew()
    {
        var wires = new Wire[3];
        var s = new NetSession[3];
        var heard = new List<string>[3];
        for (int i = 0; i < 3; i++) { wires[i] = new Wire { me = "w" + i }; s[i] = new NetSession(wires[i]); heard[i] = new List<string>(); }
        double now = 1.0;
        Action<int> run = n => { for (int k = 0; k < n; k++) { now += 0.05; for (int i = 0; i < 3; i++) { s[i].Pump(now, "SPACE", new float[] { i * 10f, 2f, 3f, 0f, 0f, 0f, 1f, 1f, 0f, 0f }, i); heard[i].AddRange(s[i].Inbox); } } };
        Action clear = () => { foreach (var h in heard) h.Clear(); };
        Action<bool, string> want = (ok, what) => { if (!ok) Fail("crew: " + what); };
        for (int i = 0; i < 3; i++) s[i].SetLocalShipCode("SC1:ship" + i);
        s[0].StartHost(); s[1].Join("w0"); run(3); s[2].Join("w0"); run(8);
        want(s[1].LocalId == 1 && s[2].LocalId == 2, "guests get ids 1 and 2");
        for (int i = 0; i < 3; i++) want(s[i].Remotes.Count == 2, "pilot " + i + " sees the other two");
        want(s[2].Remotes[1].shipCode == "SC1:ship1" && s[1].Remotes[2].shipCode == "SC1:ship2" && s[1].Remotes[0].shipCode == "SC1:ship0", "everyone has everyone's ship, whoever came first");
        want(s[1].Remotes[2].hasState && Math.Abs(s[1].Remotes[2].px - 20f) < 0.1f && s[1].Remotes[2].flags == 2 && s[1].Remotes[2].zone == "SPACE", "a guest's place reaches the other guest");

        // Hits go to whoever owns the target, and to nobody else.
        clear(); s[1].SendGame("D|1|P2|1|0,0,0"); s[1].SendGame("D|1|N" + (2 * NetSession.NpcSpan + 7) + "|1|0,0,0"); s[0].SendGame("D|0|P1|1|0,0,0"); s[2].SendGame("D|2|N5|3|0,0,0"); run(3);
        want(heard[2].Count == 2 && heard[1].Count == 1 && heard[0].Count == 1, "a hit goes to the target's owner only");
        clear(); s[1].SendGame("X|1|Vessa|T3|4|0,0,1"); run(3);
        want(heard[0].Count == 1 && heard[2].Count == 1 && heard[1].Count == 0, "wreckage reaches everyone else once");

        // Speaking for somebody else, old news and rubbish.
        clear(); wires[1].Send("w0", "H|2|SC1:stolen", true); wires[1].Send("w0", "NB|1|" + (2 * NetSession.NpcSpan + 1) + "|2|x", true); wires[1].Send("w0", "NX|1|5|1|900|SPACE|0,0,0", true); run(3);
        want(s[0].Remotes[2].shipCode == "SC1:ship2" && heard[0].Count == 0 && heard[2].Count == 0, "nobody speaks for anybody else");
        foreach (string bad in new[] { "", "|", "S", "S|1", "S|1|x|y", "S|1|99999999|SPACE|NaN,1,1|0,0,0,1|0,0,0|0", "S|1|99999999|SPACE|1e30,1,1|0,0,0,1|0,0,0|0", "D|1|", "D|1|P", "D|1|Px|1|0", "NB|1|1", "Q|1|a|b|c|d|e", "W|9|x", "L|1|2" })
            wires[1].Send("w0", bad, true);
        run(3);
        want(s[0].Active && s[0].LocalId == 0 && Math.Abs(s[0].Remotes[1].px) < 1e6f && s[0].Remotes.Count == 2, "rubbish does no harm");
        wires[0].Send("w2", "S|1|1|LATE|5,5,5|0,0,0,1|0,0,0|0", false); run(1);
        want(s[2].Remotes[1].zone == "SPACE", "news that arrives late is dropped");

        // Going.
        s[1].Shutdown(); run(3);
        want(!s[0].Remotes.ContainsKey(1) && !s[2].Remotes.ContainsKey(1) && s[2].Active, "a guest who leaves is gone for all");
        s[0].Shutdown(); run(2);
        want(!s[2].Active && s[2].Status == "The host has left", "the host leaving ends it");
        Console.WriteLine("crew protocol checked");
    }

    static void CheckPresets()
    {
        int free = 0, lastLevel = 0;
        var names = new HashSet<string>();
        foreach (var p in ShipPresets.All)
        {
            string ctx = "preset " + p.name;
            var bp = p.Blueprint;
            var st = p.Stats;
            Console.WriteLine("  " + p.name.PadRight(10) + " L" + p.level + "  " + Progression.CostOf(bp) + " cr  " + bp.Blocks.Count +
                              " blocks  power " + bp.Power + "  accel " + st.accel.ToString("0") + "  turn " + st.turn.ToString("0") +
                              "  off-centre " + st.offCentre.ToString("0.00"));
            if (!names.Add(p.name)) Fail(ctx + " name used twice");
            if (bp.Clone().PruneDisconnected().Count > 0) Fail(ctx + " has loose blocks");
            foreach (var t in new[] { BlockType.Thruster, BlockType.Steering, BlockType.Gun })
                if (bp.Count(t) == 0) Fail(ctx + " has no " + t);
            if (bp.Count(BlockType.Core) != 1 || bp.Blocks[Vector3Int.zero].type != BlockType.Core) Fail(ctx + " core");

            int level = 1;
            foreach (var kv in bp.Blocks)
            {
                var c = kv.Key;
                var d = kv.Value;
                level = Math.Max(level, Progression.LevelOf(d.type, d.mk));
                BlockDef twin;
                if (!bp.Blocks.TryGetValue(new Vector3Int(-c.x, c.y, c.z), out twin) || twin.type != d.type || twin.mk != d.mk)
                    Fail(ctx + " not mirrored at " + c);
                if (d.type == BlockType.Thruster && bp.Blocks.ContainsKey(c + new Vector3Int(0, 0, -1))) Fail(ctx + " engine blocked at " + c);
                if ((d.type == BlockType.Gun || d.type == BlockType.Cannon) && bp.Blocks.ContainsKey(c + new Vector3Int(0, 0, 1)))
                    Fail(ctx + " gun blocked at " + c);
            }
            if (level != p.level) Fail(ctx + " says level " + p.level + " but its parts need " + level);
            if (Progression.CostOf(bp) != p.cost) Fail(ctx + " says " + p.cost + " cr but costs " + Progression.CostOf(bp));
            if (p.level < lastLevel) Fail(ctx + " out of level order");
            lastLevel = p.level;
            // Credits come in at 1 to 1.5 per xp, so a pilot who levelled up can pay for it.
            if (p.cost > Progression.XpForLevel(p.level) * 1.25f) Fail(ctx + " costs more than a level " + p.level + " pilot has earned");
            if (p.level == 1 && p.cost == 0) free++;

            if (st.offCentre >= 0.25f) Fail(ctx + " would veer: thrust " + st.offCentre + " off centre"); // GameManager.RefreshBuildStats
            if (st.accel < 24f) Fail(ctx + " too weak for the heavy worlds: " + st.accel);
            if (st.turn < 35f) Fail(ctx + " turns like a moon: " + st.turn);

            var back = NetCodec.Decode(NetCodec.Encode(bp));
            if (back == null || !ShipPresets.Same(back, bp)) Fail(ctx + " ship code round trip");
            if (ShipPresets.IndexOf(bp.Clone()) != names.Count - 1) Fail(ctx + " not recognised as itself");
        }
        if (free < 4) Fail("only " + free + " presets for a new pilot");
        if (ShipPresets.Default.level != 1 || ShipPresets.Default.cost != 0) Fail("the first ship must be free at level 1");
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
                    if ((o.kind == ObjKind.Kill || o.kind == ObjKind.Mine || o.kind == ObjKind.Raze) && worstCount < 1) Fail(oc + " count can reach " + worstCount);
                    if (worstEn < 0 || worstAl < 0) Fail(oc + " population can go negative");
                    if (o.kind == ObjKind.Kill && worstEn == 0 && o.enemies > 0) Fail(oc + " kill stage with zero enemies");
                }
                if ((o.kind == ObjKind.Retrieve || o.kind == ObjKind.Scan || o.kind == ObjKind.Defend || o.kind == ObjKind.Survive) && o.time <= 0f)
                    Fail(oc + " timed objective with zero time");
                CheckBoss(oc, o);
                CheckDeed(oc, m, s);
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

        CheckDeedsUsed();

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
                                BlockType.Gun, BlockType.Cannon, BlockType.Shield, BlockType.Reactor, BlockType.Missile };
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
                        if (t != BlockType.Missile && t != BlockType.Cannon && t != BlockType.Shield && t != BlockType.Reactor &&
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
            foreach (var a in new[] { "GATE", "RAIL", "TOWN", "GARAGE", "BANK" }) anchors.Add(a);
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

        CheckSaves();
        CheckPresets();
        CheckCrew();
        CheckJobs();

        Console.WriteLine("objectives " + objs + "  lines " + lines + "  choices " + choices +
                          "  flags set " + setBy.Count + "  topics " + NpcData.Topics.Length +
                          "  barks " + NpcData.Barks.Length + "  posts " + NpcData.Posts.Length);
        Console.WriteLine(fails == 0 ? "OK" : fails + " failures");
        return fails == 0 ? 0 : 1;
    }
}
