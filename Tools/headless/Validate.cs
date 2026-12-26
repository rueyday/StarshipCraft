using System;
using System.Collections.Generic;
using System.IO;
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
        while (l.Length > 0 && (l[0] == '?' || l[0] == '!'))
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
        if (!string.IsNullOrEmpty(c.yesFlag) && c.yesFlag == c.noFlag) Fail(ctx + " both answers mean the same");
        if (!string.IsNullOrEmpty(c.yesFlag)) setBy.Add(c.yesFlag);
        if (!string.IsNullOrEmpty(c.noFlag)) setBy.Add(c.noFlag);
        if (string.IsNullOrEmpty(c.yesFlag) && string.IsNullOrEmpty(c.noFlag)) Fail(ctx + " choice sets no flag — a false choice");
        if (c.yesLines != null) foreach (var l in c.yesLines) ScanLine(ctx + " yes", l);
        if (c.noLines != null) foreach (var l in c.noLines) ScanLine(ctx + " no", l);
    }

    // Things to break and things to do: known by name, possible where they are
    // asked for, and between them every feature the game has to show.
    static readonly HashSet<string> deeds = new HashSet<string>(), broken = new HashSet<string>();
    static readonly string[] boarding = { "DOCK", "POWER", "BRIDGE" };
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
        // Boarding is three steps in one order, in space, and ends the mission:
        // what follows would find the pilot aboard with no way named to leave.
        int aboard = Array.IndexOf(boarding, o.act);
        if (aboard >= 0)
        {
            if (!space || o.anchor != "ARDENT" || o.enemies > 0) Fail(oc + " boards nothing");
            if (s + 1 - aboard < 2 || m.objectives[s - aboard - 1].boss != "ARDENT") Fail(oc + " boards a ship nobody disabled");
            else if (aboard > 0 && m.objectives[s - 1].act != boarding[aboard - 1]) Fail(oc + " is out of order");
            if (s - aboard + boarding.Length != m.objectives.Length) Fail(oc + " isn't the end of the mission");
        }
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

    // The plan of the decks: every door lies in a wall of both its rooms, clear of
    // the corners, and everyone and everything stands inside the room it belongs to.
    static void CheckDecks()
    {
        foreach (var w in Interior.Ways)
            foreach (var r in new[] { Interior.Rooms[(int)w.a], Interior.Rooms[(int)w.b] })
            {
                float gapX = Math.Max(r.min.x - w.at.x, w.at.x - r.max.x), gapZ = Math.Max(r.min.z - w.at.z, w.at.z - r.max.z);
                float through = w.across ? gapZ : gapX, over = w.across ? gapX : gapZ;
                if (Math.Abs(through - Interior.Gap * 0.5f) > 0.01f) Fail("deck door " + w.a + "-" + w.b + " isn't in the wall of " + r.name);
                if (over > -w.wide * 0.5f - 0.1f) Fail("deck door " + w.a + "-" + w.b + " runs past the corner of " + r.name);
                if (w.at.y < r.min.y - 0.01f || w.at.y + w.high > r.max.y - 0.1f) Fail("deck door " + w.a + "-" + w.b + " is too tall for " + r.name);
            }
        for (int i = 0; i < Interior.Rooms.Length; i++)
            for (int k = 0; k < i; k++)
            {
                var a = Interior.Rooms[i];
                var b = Interior.Rooms[k];
                if (a.min.x < b.max.x && b.min.x < a.max.x && a.min.z < b.max.z && b.min.z < a.max.z) Fail(a.name + " runs into " + b.name);
            }
        foreach (var p in Interior.Posts) if (!Interior.Rooms[(int)p.Key].Holds(p.Value, -0.5f)) Fail("a guard stands outside " + p.Key);
        if (Interior.RoomAt(Interior.Couplings[0]) != Interior.Room.Engines || Interior.RoomAt(Interior.Couplings[1]) != Interior.Room.Cabins
            || Interior.RoomAt(Interior.Captain) != Interior.Room.Bridge) Fail("the decks have something in the wrong room");
        Console.WriteLine("decks " + Interior.Rooms.Length + " rooms  " + Interior.Ways.Length + " doors");
    }

    static void CheckDeedsUsed()
    {
        foreach (var d in StoryData.Deeds) if (!deeds.Contains(d)) Fail("the story never asks for " + d);
        foreach (var n in StoryRig.Names) if (!StoryRig.Scenery(n) && !broken.Contains(n)) Fail("nothing ever breaks " + n);
        CheckDecks();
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

    static readonly HashSet<string> capitals = new HashSet<string>();

    // A step kept for one side of a choice: a flag this mission has already
    // asked about, and something left to do whichever way it went.
    static void CheckBranches(Mission m)
    {
        var asked = new HashSet<string>();
        var only = new HashSet<string>();
        foreach (var o in m.objectives)
        {
            if (o.only.Length > 0)
            {
                readBy.Add(o.only.TrimStart('!'));
                only.Add(o.only);
                if (!asked.Contains(o.only.TrimStart('!'))) Fail(m.code + " branches on " + o.only + " before asking");
            }
            if (o.choice != null) { asked.Add(o.choice.yesFlag); asked.Add(o.choice.noFlag); }
        }
        foreach (var f in only) if (!only.Contains(f[0] == '!' ? f.Substring(1) : "!" + f)) Fail(m.code + " has nothing to do without " + f);
        if (m.objectives[0].only.Length > 0 || m.objectives[m.objectives.Length - 1].only.Length > 0) Fail(m.code + " must begin and end the same for everyone");
    }

    static void CheckBoss(string oc, Objective o)
    {
        if (o.boss.Length == 0) return;
        if (o.kind != ObjKind.Kill || o.count != 1) Fail(oc + " boss stage must be Kill with count 1");
        if (o.capital >= 0) // a Warship: named, classed, with a friend to mend at, and somewhere to stand
        {
            if (o.capital >= Warship.Classes.Length || o.consort.Length == 0 || o.consortSize < 0 || o.consortSize > o.capital) Fail(oc + " capital ship is misbuilt");
            if (o.anchor.Length == 0 || o.lines == null) Fail(oc + " capital ship has nowhere to stand, or nobody mentions her");
            if (!capitals.Add(o.boss)) Fail(oc + " fights " + o.boss + " twice");
            return;
        }
        for (int mk = 1; mk <= BlockDef.MaxMk; mk++)
        {
            var bp = NpcData.BossBlueprint(o.boss, mk);
            if (bp.Big) Fail(o.boss + " has grown into a capital ship: it would fly by other rules");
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
                               mk3 = true, flags = string.Join("|", flags.ToArray()), ship = NetCodec.Encode(bp), craft = "0:12,5:999,24:3|2,4,63" };
        string code = d.Encode();
        var back = SaveData.Decode(code);
        if (back == null || !back.stocked || back.craft != d.craft) Fail("a save code loses what the pilot carries");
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
        evil = SaveData.Decode(new SaveData { craft = "0:123456789,3:-4,99:5,7:7|0,9999,-3,5" }.Encode());
        if (evil == null || evil.craft != "0:" + Crafting.Most + ",7:7|5") Fail("a hostile hold got through");
        if (new SaveData { craft = "1:2" }.SameProgress(new SaveData())) Fail("the mirror must notice what was gathered");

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

    // ── Gathering ────────────────────────────────────────────────────────────

    static readonly WeatherKind[] Skies = { WeatherKind.Cloud, WeatherKind.Snow, WeatherKind.Dust, WeatherKind.Ember, WeatherKind.Aurora, WeatherKind.Quiet };
    static float[] rate;         // of each raw, the most a pilot gets in a minute of going after it
    static string[] rateFrom;

    static void Pays(string from, float aMinute, params Loot.Yield[][] tables)
    {
        var sum = new float[Mats.Raws.Length];
        foreach (var t in tables)
            foreach (var y in t)
            {
                if (y.raw < 0 || y.raw >= sum.Length || y.lo < 1 || y.hi < y.lo || y.hi > 9 || y.chance <= 0f || y.chance > 1f) { Fail("loot table: " + from); continue; }
                sum[y.raw] += Loot.Mean(y) * aMinute;
            }
        for (int i = 0; i < sum.Length; i++) if (sum[i] > rate[i]) { rate[i] = sum[i]; rateFrom[i] = from; }
    }

    // Every raw material can be found, the first ones by accident, all of them in an
    // evening or three. The numbers a minute are a middling pilot's, flying included.
    static void CheckGather()
    {
        rate = new float[Mats.Raws.Length];
        rateFrom = new string[rate.Length];
        const float Rocks = 1.6f, Chips = 2.4f, Digs = 2.5f, Trees = 3f, Lodes = 0.45f, Walls = 3f, Raiders = 0.6f, Pods = 0.6f;
        Pays("open space", Rocks, Loot.Rock(true));
        for (int f = 0; f < Loot.Fields.Length; f++)
        {
            Pays(Loot.Fields[f], Rocks, Loot.Rock(true), Loot.Field(f));
            Pays(Loot.Fields[f] + " splinters", Chips * Loot.FieldShare(false), Loot.Field(f));
        }
        Pays("raiders", Raiders * Pods, Loot.Pod);
        Pays("Parasol", 1f / 7f, Loot.Shade);
        foreach (var w in Skies)
        {
            Pays("ground, " + w, Digs, Loot.Ground(w));
            Pays("boulders, " + w, Trees, Loot.Of(Loot.Crop.Rock, w));
            Pays("buildings, " + w, Walls, Loot.Building(w));
            Pays("jobs, " + w, 1f / 5f, Loot.Thanks(w));
            foreach (bool second in new[] { false, true }) Pays(Loot.Lodes[(int)Loot.LodeOn(w, second)].name, Lodes * Loot.Pieces, Loot.Lodes[(int)Loot.LodeOn(w, second)].piece);
        }
        // A giant is a long fight: two weak points and the whole of it in a dozen minutes.
        foreach (var w in new[] { WeatherKind.Snow, WeatherKind.Dust }) Pays("giant, " + w, (2f + Loot.GiantWhole) / 12f, Loot.Giant(w));
        Pays("trees", Trees, Loot.Of(Loot.Crop.Tree, WeatherKind.Cloud));
        Pays("reeds", Trees, Loot.Of(Loot.Crop.Reed, WeatherKind.Cloud));
        Pays("heath", Trees, Loot.Of(Loot.Crop.Heath, WeatherKind.Cloud));
        Pays("bones", Walls * 0.5f, Loot.Bones);
        Pays("shore", 1f, Loot.LavaShore);
        Pays("ash", 1f, Loot.PaleAsh);
        for (int c = (int)Loot.Crop.Rock; c <= (int)Loot.Crop.Vent; c++)
            foreach (var w in Skies) if (Loot.Of((Loot.Crop)c, w) == null) Fail("nothing comes of " + (Loot.Crop)c);

        var need = new int[rate.Length];
        for (int i = 0; i < Mats.Count; i++) for (int k = 0; k < Mats.Of(i).raw.Length; k++) need[Mats.Of(i).raw[k]] += Mats.Of(i).need[k];
        float all = 0f;
        for (int i = 0; i < rate.Length; i++)
        {
            if (rate[i] <= 0f) { Fail("no way to find " + Mats.Raws[i].name); continue; }
            float minutes = need[i] / rate[i];
            all += minutes;
            if (minutes > 60f) Fail(Mats.Raws[i].name + " is a grind: " + minutes.ToString("0") + " min for all it is needed for");
            Console.WriteLine("  " + Mats.Raws[i].name.PadRight(17) + need[i].ToString().PadLeft(4) + " needed  " + minutes.ToString("0").PadLeft(3) + " min  " + rateFrom[i]);
        }
        float hours = (all + 6f * 5f + 3f * 4f) / 60f; // and getting to each world and field
        if (hours < 2.5f || hours > 14f) Fail("everything takes " + hours.ToString("0.0") + " hours");

        // Ten minutes from the start, never looking for anything: rocks near the
        // carrier (no field), a raider now and then. A run of bad luck must do too.
        var rng = new System.Random(5);
        Func<float> dice = () => (float)rng.NextDouble();
        int worst = 99, sum10 = 0, runs = 300;
        for (int run = 0; run < runs; run++)
        {
            var have = new int[rate.Length];
            Action<Loot.Yield[]> take = t => { foreach (var y in t) have[y.raw] += Loot.Roll(y, dice); };
            for (int minute = 0; minute < 10; minute++)
            {
                if (minute % 5 != 0) take(Loot.Rock(true));
                for (int k = 0; k < 2; k++) take(Loot.Rock(false));
                if (minute % 2 == 1 && dice() < Pods) take(Loot.Pod);
            }
            int made = 0;
            for (int i = 1; i < Mats.Count; i++) // in the order of the table, paying for each
            {
                var m = Mats.Of(i);
                bool can = !m.Free;
                for (int k = 0; k < m.raw.Length; k++) if (have[m.raw[k]] < m.need[k]) can = false;
                if (!can) continue;
                for (int k = 0; k < m.raw.Length; k++) have[m.raw[k]] -= m.need[k];
                made++;
            }
            worst = Math.Min(worst, made);
            sum10 += made;
        }
        if (worst < 2 || sum10 < runs * 3) Fail("the first ten minutes make " + (sum10 / (float)runs).ToString("0.0") + " materials, at worst " + worst);
        // The story's first plate, from the six rocks it asks for.
        if (Mats.Of(StoryData.FirstPlate).Free || Mats.Of(StoryData.FirstPlate).raw.Length != 1 || Mats.Of(StoryData.FirstPlate).need[0] > 6) Fail("the first plate must be easy");
        Console.WriteLine("gathering: " + (sum10 / (float)runs).ToString("0.0") + " materials in the first ten minutes (at worst " + worst + "), all in about " + hours.ToString("0.0") + " hours");
    }

    // Materials, shapes, turning, tilt, ballast and heading, and the codes that carry them.
    static void CheckCraft()
    {
        // 24 facings, all different, all right-handed; four quarter turns come home.
        var seen = new HashSet<string>();
        for (int i = 0; i < Turn.Count; i++)
        {
            Vector3Int f = Turn.Nose(i), u = Turn.Top(i), r = Turn.Right(i);
            if (!seen.Add(f + "" + u) || Turn.Cross(r, u) != f || Turn.Find(f, u) != i) Fail("turn " + i);
            foreach (var axis in new[] { new Vector3Int(1, 0, 0), new Vector3Int(0, 1, 0), new Vector3Int(0, 0, 1) })
            {
                int t = i;
                for (int k = 0; k < 4; k++) t = Turn.Quarter(t, axis);
                if (t != i || Turn.Quarter(i, axis) == i) Fail("quarter turn of " + i);
            }
            for (int k = 0; k < Shapes.Count; k++)
                if (Turn.Mirror((Shape)k, Turn.Mirror((Shape)k, i)) != i) Fail("mirror of " + (Shape)k + " " + i);
        }
        if (Turn.Nose(0) != new Vector3Int(0, 0, 1) || Turn.Top(0) != new Vector3Int(0, 1, 0)) Fail("turn 0 must be as drawn");
        for (int i = 0; i < Shapes.Count; i++)
        {
            var o = Shapes.Of((Shape)i);
            if (string.IsNullOrEmpty(o.name) || string.IsNullOrEmpty(o.use) || o.fill <= 0f || o.fill > 1f) Fail("shape " + (Shape)i);
        }

        // Every material can be made, every raw thing is wanted.
        var names = new HashSet<string>();
        var wanted = new HashSet<int>();
        int free = 0;
        for (int i = 0; i < Mats.Count; i++)
        {
            var m = Mats.Of(i);
            if (!names.Add(m.name) || m.id != i || m.line.Length == 0 && i > 0 || m.mass <= 0f || m.hits < 1 || m.cost < 0 || m.alpha <= 0f || m.alpha > 1f) Fail("material " + m.name);
            if (m.Free) free++;
            var twice = new HashSet<int>();
            for (int k = 0; k < m.raw.Length; k++)
            {
                if (m.raw[k] < 0) Fail(m.name + " asks for something that doesn't exist");
                else wanted.Add(m.raw[k]);
                if (!twice.Add(m.raw[k]) || m.need[k] < 1 || m.need[k] > 20) Fail(m.name + " recipe");
            }
            // More hits must cost weight or credits, or armour is pointless.
            if (m.hits > 2 && m.mass < 1.5f && m.cost < 25) Fail(m.name + " is too good for its price");
        }
        for (int i = 0; i < Mats.Raws.Length; i++) if (!wanted.Contains(i)) Fail("nothing is made of " + Mats.Raws[i].name);
        Console.WriteLine("materials " + Mats.Count + " (" + free + " free)  raw " + Mats.Raws.Length + "  shapes " + Shapes.Count);

        int[] counts; bool[] knows;
        Crafting.Parse("0:5,3:99999,77:4,x:1,2:-3|4,999,-1,x,7", out counts, out knows);
        if (counts[0] != 5 || counts[3] != Crafting.Most || counts[2] != 0 || !knows[4] || !knows[7]) Fail("crafting text");
        string wrote = Crafting.Write(counts, knows);
        Crafting.Parse(wrote, out counts, out knows);
        if (wrote != "0:5,3:" + Crafting.Most + "|4,7" || Crafting.Write(counts, knows) != wrote) Fail("crafting text round trip: " + wrote);
        Crafting.Parse(null, out counts, out knows);

        // A block that can't be shaped isn't; the material decides what a hull block is.
        if (!new BlockDef(BlockType.Gun, 2, 5, Shape.Wedge, 3).Plain || !new BlockDef(BlockType.Hull, 3, 9999, (Shape)99, 99).Plain) Fail("nonsense blocks must come out plain");
        if (new BlockDef(BlockType.Hull, 3, 4, Shape.Cube, 0).mk != 1 || new BlockDef(BlockType.Armor, 3, 4, Shape.Cube, 0).mk != 3) Fail("marks and materials");
        if (Math.Abs(ShipBlueprint.MassOf(new BlockDef(BlockType.Hull, 1, 0, Shape.Wedge, 2)) - 0.5f) > 1e-4f) Fail("half a block weighs half");

        // Every tilt has its own number, and pushes within 20 degrees or so of ahead.
        var tilts = new HashSet<int>();
        for (int y = -Tilt.Most; y <= Tilt.Most; y++)
            for (int p = -Tilt.Most; p <= Tilt.Most; p++)
            {
                int c = Tilt.Code(y, p), y2, p2;
                Tilt.Read(c, out y2, out p2);
                if (!tilts.Add(c) || y2 != y || p2 != p || c < 0 || c >= Tilt.Count) Fail("tilt " + y + " " + p);
                Vector3 w = Tilt.Push(c);
                if (Math.Abs(w.magnitude - 1f) > 1e-4f || Math.Sign(w.x) != Math.Sign(y) || Math.Sign(w.y) != Math.Sign(p) || w.z < 0.85f) Fail("tilt push " + w);
            }
        if (Tilt.Code(0, 0) != 0) Fail("no tilt must be 0");

        // Engines low on a tall ship: it pitches, and either cure works.
        var ship = new ShipBlueprint();
        for (int z = 1; z <= 4; z++) ship.TryAdd(new Vector3Int(0, 0, -z), new BlockDef(BlockType.Hull));
        for (int y = 1; y <= 4; y++) ship.TryAdd(new Vector3Int(0, y, 0), new BlockDef(BlockType.Hull));
        ship.TryAdd(new Vector3Int(0, 0, -5), new BlockDef(BlockType.Thruster, 2));
        if (ship.Weigh().Straight) Fail("a lopsided ship must veer");
        var lined = ship.Clone();
        if (!lined.LineUp() || lined.Weigh().Veer > 0.03f || lined.Heading.y <= 0f) Fail("line up: " + lined.Weigh().Veer);
        var shifted = ship.Clone();
        if (!shifted.ShiftWeight() || shifted.Weigh().Veer > 0.08f || shifted.Yaw != 0 || shifted.Pitch != 0) Fail("shift weight: " + shifted.Weigh().Veer);
        // The weight never leaves the hull, whatever is asked.
        foreach (var far in new[] { new Vector3Int(300, 0, 0), new Vector3Int(-999, 999, 40), new Vector3Int(0, -300, 300) })
        {
            var odd = ship.Clone();
            odd.SetTrim(far, 9999, -9999);
            Vector3 c = odd.Weigh().centreBuilt;
            bool inside = false;
            foreach (var cell in odd.Blocks.Keys)
                if (Math.Abs(c.x - cell.x) < 0.501f && Math.Abs(c.y - cell.y) < 0.501f && Math.Abs(c.z - cell.z) < 0.501f) inside = true;
            if (!inside) Fail("the centre of mass left the ship: " + c);
            if (odd.Yaw != ShipBlueprint.MaxHeading || odd.Pitch != -ShipBlueprint.MaxHeading) Fail("heading limits");
            if (Math.Abs(odd.At(odd.Heading).z - 1f) > 1e-3f || Math.Abs(odd.At(new Vector3(3f, 4f, 0f)).magnitude - 5f) > 1e-3f) Fail("the flying ship's axes");
        }

        // Codes and saves carry all of it, and old codes still mean what they did.
        var bp = new ShipBlueprint();
        for (int i = 1; i < 140; i++)
            bp.TryAdd(new Vector3Int(i % 28, i / 28, 0), new BlockDef(i % 5 == 0 ? BlockType.Armor : i % 7 == 0 ? BlockType.Thruster : BlockType.Hull, 1 + i % 3, i % Mats.Count, (Shape)(i % Shapes.Count), i % Turn.Count));
        bp.SetTrim(new Vector3Int(-12, 3, 45), -150, 77);
        var back = NetCodec.Decode(NetCodec.Encode(bp));
        if (back == null || !ShipPresets.Same(back, bp)) Fail("ship code with materials, shapes and trim");
        var d = new SaveData { ship = NetCodec.Encode(bp), shelf = "A=" + NetCodec.Encode(bp) };
        var save = SaveData.Decode(d.Encode());
        if (save == null || NetCodec.Decode(save.ship) == null || !ShipPresets.Same(NetCodec.Decode(save.ship), bp) || save.shelf.Trim() != d.shelf) Fail("save code with materials, shapes and trim");
        var old = NetCodec.Decode("SC1:0.0.1.1.2;0.0.-1.3.3;");
        if (old == null || old.Blocks.Count != 3 || old.Trimmed || !old.Blocks[new Vector3Int(0, 0, 1)].Same(new BlockDef(BlockType.Hull, 2)) || NetCodec.Encode(old) != "SC1:0.0.1.1.2;0.0.-1.3.3;") Fail("old ship codes");
        foreach (var bad in new[] { "SC1:0.0.1.1.1.2;", "SC1:T.1.2;", "SC1:T.a.0.0.0.0;", "SC1:0.0.1.1.1.a.0.0;" }) if (NetCodec.Decode(bad) != null) Fail("accepted " + bad);
        var clone = bp.Clone();
        var copy = new ShipBlueprint();
        copy.CopyFrom(bp);
        if (!ShipPresets.Same(clone, bp) || !ShipPresets.Same(copy, bp)) Fail("a copy must be the same ship");
    }

    // The pilot's own ships: named, limited, carried whole by a save code, and never trusted.
    static void CheckShelf()
    {
        foreach (var t in new[] { new[] { "  my ship ", "MY SHIP" }, new[] { "a=b\nc|d", "ABCD" }, new[] { "<b>\u4f60", "B" }, new[] { null, "" }, new[] { "ABCDEFGHIJKLMNOPQRST", "ABCDEFGHIJKLMNOP" } })
            if (ShipShelf.Clean(t[0]) != t[1]) Fail("ship name " + t[0] + " became " + ShipShelf.Clean(t[0]));

        // Every slot taken, all under one long name, with every part there is.
        var ships = new List<ShipShelf.Saved>();
        for (int i = 0; i < ShipShelf.Most; i++)
        {
            var bp = new ShipBlueprint();
            for (int k = 1; k <= 40 + i; k++) bp.TryAdd(new Vector3Int(k % 2 == 0 ? k / 2 : 0, 0, k % 2 == 0 ? 0 : -(k + 1) / 2), new BlockDef((BlockType)(1 + k % BlockDef.MaxType), 1 + k % 3));
            ships.Add(new ShipShelf.Saved { name = ShipShelf.FreeName("THE LONGEST NAME", ships), code = NetCodec.Encode(bp), bp = bp });
        }
        var names = new HashSet<string>();
        foreach (var o in ships) if (!names.Add(o.name) || o.name.Length > ShipShelf.NameLength) Fail("shelf name " + o.name);
        string text = ShipShelf.Write(ships);
        if (ShipShelf.Write(ShipShelf.Parse(text)) != text) Fail("the shelf doesn't survive being stored");
        string code = new SaveData { xp = 50, shelf = text }.Encode();
        var back = SaveData.Decode(code);
        if (back == null || back.shelf != text) Fail("a save code loses saved ships");
        Console.WriteLine("full shelf: save code " + code.Length + " characters");

        // One more than fits, a ship too big, one of only a core, rubbish, and a name in use.
        if (ShipShelf.Parse(text + "\nEXTRA=" + ships[0].code).Count != ShipShelf.Most) Fail("the shelf grew past its limit");
        var huge = new ShipBlueprint();
        for (int k = 1; k <= ShipShelf.MostBlocks; k++) huge.Blocks[new Vector3Int(k % 25, k / 25 % 25, k / 625)] = new BlockDef(BlockType.Hull, 1); // past what TryAdd allows
        var mixed = ShipShelf.Parse("BIG=" + NetCodec.Encode(huge) + "\nCORE=SC1:\nA=SC1:9.9\nSC1:0.0.1.1.1;\n=\n\n<i>=" + ships[0].code + "\nI=" + ships[1].code + "\n==" + ships[2].code);
        if (mixed.Count != 2 || mixed[0].name != "I" || mixed[1].name != "I 2") Fail("shelf let rubbish in, or kept good ships out (" + mixed.Count + ")");
        if (ShipShelf.Parse(null).Count != 0) Fail("no shelf is an empty shelf");

        // Written before there was a shelf: the same fields and nothing after the ship.
        var old = SaveData.Decode("SCS1-AgfSCTgDAAEGQklLRToxAgAAAQ0HsHE2");
        if (old == null || old.stocked) Fail("an old code has no hold in it, so the pilot keeps theirs");
        if (old == null || old.shelf != "" || old.xp != 1234 || old.ship != "SC1:0.0.-1.3.1;" || old.flags != "BIKE:1") Fail("a save code from before the shelf must still load");
    }

    // Every block different from the one before it, so nothing packs: as long as a ship code gets.
    static ShipBlueprint Fullest()
    {
        var bp = new ShipBlueprint();
        for (int i = 1; bp.Blocks.Count < ShipBlueprint.MaxBlocks; i++)
            bp.TryAdd(new Vector3Int(i % 20 - 10, i / 400, i / 20 % 20), new BlockDef(i % 3 == 0 ? BlockType.Armor : BlockType.Hull, 1 + i % 3, i % Mats.Count, (Shape)(i % Shapes.Count), i * 7 % Turn.Count));
        bp.SetTrim(new Vector3Int(-3, 40, 7), -120, 55);
        return bp;
    }

    // Capital ships: the limits hold everywhere, and the biggest there is still fits every place a ship is kept.
    static void CheckBig()
    {
        var full = Fullest();
        if (!full.Big || full.Blocks.Count != ShipBlueprint.MaxBlocks) Fail("the fullest ship has " + full.Blocks.Count);
        if (full.TryAdd(new Vector3Int(0, -1, 0), new BlockDef(BlockType.Hull)) || full.Refuse(new Vector3Int(0, -1, 0), new BlockDef(BlockType.Hull)) == null) Fail("one block too many went in");
        var bp = new ShipBlueprint();
        int far = 0;
        for (int i = 1; i < 60; i++) if (bp.TryAdd(new Vector3Int(0, 0, i), new BlockDef(BlockType.Hull))) far = i;
        if (far != ShipBlueprint.MaxReach) Fail("a ship reached " + far);
        for (int i = 1; i <= 30; i++) { bp.TryAdd(new Vector3Int(1, 0, i), new BlockDef(BlockType.Turret, 1)); bp.TryAdd(new Vector3Int(-1, 0, i), new BlockDef(BlockType.Hangar, 1)); }
        if (bp.Count(BlockType.Turret) != ShipBlueprint.MaxTurrets || bp.Count(BlockType.Hangar) != ShipBlueprint.MaxHangars) Fail("turrets " + bp.Count(BlockType.Turret) + ", hangars " + bp.Count(BlockType.Hangar));

        string code = NetCodec.Encode(full);
        var back = NetCodec.Decode(code);
        if (back == null || !ShipPresets.Same(back, full)) Fail("the fullest ship doesn't survive its code");
        if (code.Length > 16000) Fail("a ship code of " + code.Length + " won't fit one message to a friend"); // WebRTC's safe size
        foreach (var bad in new[] { "SC2:", "SC2:..", "SC2:BBAAAAA", "SC2:BBAAAAA.eeeBAA", "SC2:BBAAAAA.eeeBAB.", "SC2:SBAAAAA.eeeBAA.", "SC2:BEAAAAA.eeeBAA.", "SC2:BBAAAAA.ee BAA.", "SC2:BBAAAAA.eeeBAA.AAA" })
        {
            var got = NetCodec.Decode(bad);
            if (got != null && got.Blocks.Count > 1) Fail("accepted " + bad);
        }
        var flood = new System.Text.StringBuilder("SC2:BBAAAAA."); // every run as long as they go, everywhere
        for (int i = 0; i < 4000; i++) flood.Append("ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghij"[i % 36]).Append("ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghij"[i / 36 % 36]).Append("A_AA");
        var most = NetCodec.Decode(flood.Append('.').ToString());
        if (most != null && most.Blocks.Count > ShipBlueprint.MaxBlocks) Fail("a pasted code built " + most.Blocks.Count + " blocks");

        // Ships from before there was a limit keep every block, however long or many; the yard adds no more out there.
        foreach (int side in new[] { 1, 4 })
        {
            var text = new System.Text.StringBuilder("SC1:0.0.-1.3.1;");
            for (int z = 2; z <= 70; z++) for (int x = 0; x < side; x++) text.Append(x).Append(".0.-").Append(z).Append(".1.2;");
            var old = NetCodec.Decode(text.ToString());
            if (old == null || old.Blocks.Count != 2 + 69 * side || NetCodec.Encode(old) != text.ToString()) { Fail("a long ship from before the limit lost blocks: " + (old == null ? 0 : old.Blocks.Count)); continue; }
            var saved = SaveData.Decode(new SaveData { ship = text.ToString(), shelf = "LONG=" + text }.Encode());
            if (saved == null || !ShipPresets.Same(NetCodec.Decode(saved.ship), old) || saved.shelf != "LONG=" + text) Fail("a save code cuts a long old ship");
            if (old.TryAdd(new Vector3Int(0, 0, -71), new BlockDef(BlockType.Hull))) Fail("the yard built past its reach");
        }
        foreach (var wild in new[] { "SC1:-2147483648.0.0.1.1;", "SC1:0.2147483647.0.1.1;0.0.-2147483648.1.1;" })
            if (NetCodec.Decode(wild) == null || NetCodec.Decode(wild).Blocks.Count != 1) Fail("a block out of the world");

        // Kept: as the ship being flown, on the shelf, and in a save code with everything else.
        var ships = new List<ShipShelf.Saved>();
        while (ships.Count < 4) ships.Add(new ShipShelf.Saved { name = "BIG " + ships.Count, code = code, bp = full });
        string shelf = ShipShelf.Write(ships);
        if (ShipShelf.Parse(shelf).Count != ships.Count) Fail("the shelf lost a big ship");
        string save = new SaveData { ship = code, shelf = shelf }.Encode();
        var read = SaveData.Decode(save);
        if (read == null || read.shelf != shelf || !ShipPresets.Same(NetCodec.Decode(read.ship), full)) Fail("a save code loses big ships");
        Console.WriteLine("biggest ship: code " + code.Length + " characters, save code with five of them " + save.Length);

        // The biggest ship reaches a friend whole, and nobody chokes on it.
        var wires = new[] { new Wire { me = "b0" }, new Wire { me = "b1" } };
        var s = new[] { new NetSession(wires[0]), new NetSession(wires[1]) };
        s[0].SetLocalShipCode(code); s[1].SetLocalShipCode("SC1:");
        s[0].StartHost(); s[1].Join("b0");
        double now = 1.0;
        for (int k = 0; k < 20; k++) { now += 0.05; foreach (var one in s) one.Pump(now, "SPACE", new float[] { 0f, 0f, 0f, 0f, 0f, 0f, 1f, 0f, 0f, 0f }, 0); }
        if (!s[1].Remotes.ContainsKey(0) || s[1].Remotes[0].shipCode != code) Fail("a friend never got the biggest ship");
        s[0].Shutdown(); s[1].Shutdown();

        // The new parts get better with every mark, and a wing has room to be launched from.
        for (int mk = 2; mk <= BlockDef.MaxMk; mk++)
        {
            if (ShipBlueprint.TurretReach(mk) <= ShipBlueprint.TurretReach(mk - 1) || ShipBlueprint.TurretPause(mk) >= ShipBlueprint.TurretPause(mk - 1)) Fail("turret Mk " + mk);
            if (ShipBlueprint.FightersOf(mk) <= ShipBlueprint.FightersOf(mk - 1) || ShipBlueprint.FighterWait(mk) >= ShipBlueprint.FighterWait(mk - 1)) Fail("hangar Mk " + mk);
            BlockDef c = new BlockDef(BlockType.Drive, mk - 1), d = new BlockDef(BlockType.Drive, mk);
            if (ShipBlueprint.ThrustMult(d) / ShipBlueprint.MassOf(d) <= ShipBlueprint.ThrustMult(c) / ShipBlueprint.MassOf(c)) Fail("drive Mk " + mk);
        }
        for (int mk = 1; mk <= BlockDef.MaxMk; mk++)
        {
            var f = Wing.Fighter(mk);
            if (f.Big || !f.Weigh().Straight || f.Clone().PruneDisconnected().Count > 0 || f.Engines != 2) Fail("fighter Mk " + mk);
        }
        var shut = new ShipBlueprint(); // a hangar with a wall right round it
        foreach (var f in new[] { new Vector3Int(0, 1, 0), new Vector3Int(1, 1, 0), new Vector3Int(-1, 1, 0), new Vector3Int(0, 1, 1), new Vector3Int(0, 1, -1), new Vector3Int(1, 2, 0), new Vector3Int(0, 3, 0) }) shut.Blocks[f] = new BlockDef(BlockType.Hull);
        shut.Blocks[new Vector3Int(0, 2, 0)] = new BlockDef(BlockType.Hangar, 3);
        if (Wing.CarriedBy(shut) != ShipBlueprint.FightersOf(3)) Fail("an open hangar carries its fighters");
        foreach (var f in new[] { new Vector3Int(-1, 2, 0), new Vector3Int(0, 2, 1), new Vector3Int(0, 2, -1) }) shut.Blocks[f] = new BlockDef(BlockType.Hull);
        if (Wing.CarriedBy(shut) != 0) Fail("a walled-in hangar launches nothing");
        // Weight slows a big ship's turn but never stops it.
        if (ShipBlueprint.SureTurn(0f, 3000f) < 5f || ShipBlueprint.SureTurn(500f, 200f) > 26f) Fail("a big ship's turn");
    }

    static void CheckCore()
    {
        for (int m = 1; m < Progression.MaxCore; m++)
            if (Progression.CoreCost(m) <= 0 || Progression.CoreLevel(m + 1) <= Progression.CoreLevel(m) || Progression.DomeHits(m + 1) <= Progression.DomeHits(m) ||
                Progression.DomeRadius(m + 1) <= Progression.DomeRadius(m) || Progression.CorePace(m + 1) <= Progression.CorePace(m)) Fail("core Mk " + (m + 1) + " must cost something and be better in every way");
            else if (Progression.CoreCost(m) > Progression.XpForLevel(Progression.CoreLevel(m + 1)) * 1.25f) Fail("core Mk " + (m + 1) + " costs more than a pilot of its level has earned");
        if (Progression.CoreLevel(1) != 1 || Progression.DomeHits(1) != 0 || Progression.CorePace(1) != 1f || Progression.CoreCost(Progression.MaxCore) != 0) Fail("core Mk I is what every ship has always had");
    }

    // Times of presses and releases, for one side or both: how many sidesteps come of it.
    static int Steps(params float[] presses) // side, down, up, side, down, up…
    {
        var tap = new SideTap();
        int sum = 0;
        for (int f = 0; f < 300; f++)
        {
            float now = 10f + f / 60f;
            bool l = false, r = false;
            for (int i = 0; i < presses.Length; i += 3)
                if (now >= 10f + presses[i + 1] && now < 10f + presses[i + 2]) { if (presses[i] < 0f) l = true; else r = true; }
            sum += tap.Feed(l, r, now);
        }
        return sum;
    }

    // Two quick taps the same way sidestep; nothing a pilot does to steer may.
    static void CheckSideTap()
    {
        Action<int, int, string> want = (got, ought, what) => { if (got != ought) Fail("sidestep: " + what + " gave " + got); };
        want(Steps(1, 0.5f, 0.58f, 1, 0.7f, 0.78f), 1, "two taps right");
        want(Steps(-1, 0.5f, 0.6f, -1, 0.75f, 2f), -1, "two taps left, the second held");
        want(Steps(1, 0.5f, 3f), 0, "holding");
        want(Steps(1, 0.5f, 1.2f, 1, 1.3f, 2f), 0, "a long turn, let go and resumed");
        want(Steps(1, 0.5f, 0.6f, 1, 1.0f, 1.1f, 1, 1.5f, 1.6f), 0, "slow nudges");
        want(Steps(1, 0.5f, 0.6f, -1, 0.7f, 0.8f, 1, 0.9f, 1f), 0, "correcting to and fro");
        want(Steps(-1, 0.5f, 2f, 1, 0.8f, 0.9f, 1, 1f, 1.1f), 0, "tapping one side while holding the other");
        want(Steps(1, 0.5f, 0.56f, 1, 0.62f, 0.68f, 1, 0.74f, 0.8f), 1, "three quick taps, one step");
    }

    // The website draws ships from their codes with its own copy of these.
    static void CheckGalleryPage(string page)
    {
        for (int t = 0; t <= BlockDef.MaxType; t++)
        {
            string row = "[\"" + (BlockType)t + "\"";
            for (int mk = 1; mk <= BlockDef.MaxMk; mk++)
            {
                var c = ShipPicture.Tint(new BlockDef((BlockType)t, mk));
                row += ", \"#" + Hex(c.r) + Hex(c.g) + Hex(c.b) + "\"";
            }
            if (page.IndexOf(row + "]", StringComparison.Ordinal) < 0) Fail("docs/index.html PARTS needs " + row + "],");
        }
        var mats = new List<string>();
        for (int i = 1; i < Mats.Count; i++)
        {
            var c = ShipPicture.Tint(new BlockDef(BlockType.Hull, 1, i, Shape.Cube, 0));
            float a = Mats.Of(i).alpha;
            mats.Add("#" + Hex(c.r) + Hex(c.g) + Hex(c.b) + (a < 1f ? Hex(a) : ""));
        }
        string all = "MATS = \"" + string.Join(" ", mats.ToArray()) + "\"";
        if (page.IndexOf(all, StringComparison.Ordinal) < 0) Fail("docs/index.html needs " + all);
        // Its drawings go by the shapes' numbers, so they must come in the same order.
        int from = page.IndexOf("var MAKE = {", StringComparison.Ordinal);
        for (int i = 0; i < Shapes.Count && from >= 0; i++)
        {
            from = page.IndexOf("\n      " + (Shape)i + ": function", from, StringComparison.Ordinal);
            if (from < 0) Fail("docs/index.html draws no " + (Shape)i + ", or out of order");
        }
        if (page.IndexOf("REACH = " + ShipBlueprint.MaxReach + ",", StringComparison.Ordinal) < 0) Fail("docs/index.html REACH");
        foreach (var p in ShipPresets.All)
        {
            string row = "[\"" + p.name + "\", \"" + p.line + "\", " + p.level + ", " + p.cost + ", \"" + NetCodec.Encode(p.Blueprint) + "\"]";
            if (page.IndexOf(row, StringComparison.Ordinal) < 0) Fail("docs/index.html READY needs " + row + ",");
        }
    }
    static string Hex(float v) => ((int)(v * 255f + 0.5f)).ToString("x2");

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

    // A race course a world, all distinct, with medals worth telling apart.
    static void CheckRaces()
    {
        var titles = new HashSet<string>();
        foreach (var name in new[] { "Korrath", "Vessa", "Titanhold", "Emberfall", "Lumen Vash", "Umbra Vash" })
        {
            var c = RaceCourse.For(name);
            if (c == null) { Fail("no race on " + name); continue; }
            if (!titles.Add(c.Title) || c.Title.Length < 5 || c.Title.Length > 26) Fail(name + " race title: " + c.Title);
            if (c.Gates.Length < 10 || c.Gates.Length > 16) Fail(name + " race has " + c.Gates.Length + " rings");
            if (c.Gold < 60f || c.Gold > 120f) Fail(name + " race gold is " + c.Gold + " s");
            if (!(c.Gold + 5f < c.Silver && c.Silver + 5f < c.Bronze)) Fail(name + " race medals are too close");
            if (c.Medal(c.Gold) != 3 || c.Medal(c.Silver) != 2 || c.Medal(c.Bronze) != 1 || c.Medal(c.Bronze + 1f) != 0 || c.Medal(0f) != 0) Fail(name + " race medals");
        }
        if (RaceCourse.Count != titles.Count) Fail("race courses for worlds that don't exist");
    }

    static void CheckCrew()
    {
        float odd, ox, oy, oz;
        if (NetSession.Number("NaN", out odd) || odd != 0f || NetSession.Number("Infinity", out odd) || NetSession.ParseVec("1,NaN,2", out ox, out oy, out oz) || !NetSession.Number("-2.5", out odd) || odd != -2.5f)
            Fail("a number off the wire must be a number");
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

        // Three who have only met in the yard: places at the launch go by who is here.
        var yard = new NetSession[3];
        for (int i = 0; i < 3; i++) yard[i] = new NetSession(new Wire { me = "y" + i });
        yard[0].StartHost(); yard[1].Join("y0"); yard[2].Join("y0");
        for (int k = 0; k < 6; k++) foreach (var y in yard) y.Pump(1.0 + k * 0.05, "", null);
        want(yard[1].Remotes.ContainsKey(2) && yard[2].Remotes.ContainsKey(1) && yard[2].Remotes[1].shipCode == "", "pilots know of each other before anybody flies");
        foreach (var y in yard) y.Shutdown();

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

        // Splitting up: who runs a sky's raiders goes by these zones.
        for (int k = 0; k < 4; k++) { now += 0.05; for (int i = 0; i < 3; i++) s[i].Pump(now, i == 1 ? "Korrath" : "SPACE", new float[] { 1f, 2f, 3f, 0f, 0f, 0f, 1f, 0f, 0f, 0f }, 0); }
        want(s[0].Remotes[1].zone == "Korrath" && s[2].Remotes[1].zone == "Korrath" && s[2].Remotes[0].zone == "SPACE", "everyone knows who went to which world");

        // A battle, a contract and a job, told and read back.
        var b = new BattleNews { from = 1, battle = 1001, term = 2, size = 1, legion = 3, free = 2, x = -1200.5f, y = 40f, z = 2100f, heading = 77f, hull = 0.634f, hp = new[] { 280, 0, 455 } };
        clear(); s[1].SendGame(b.Write()); run(3);
        want(heard[0].Count == 1 && heard[2].Count == 1, "the battle's news reaches everyone");
        if (heard[2].Count == 1)
        {
            var g = BattleNews.Read(heard[2][0].Split('|'));
            want(g != null && g.from == 1 && g.battle == 1001 && g.term == 2 && g.size == 1 && g.legion == 3 && g.free == 2 && Math.Abs(g.x + 1200.5f) < 0.01f &&
                 Math.Abs(g.heading - 77f) < 0.01f && Math.Abs(g.hull - 0.634f) < 0.002f && !g.over && g.hp.Length == 3 && g.hp[0] == 280 && g.hp[1] == 0 && g.hp[2] == 455, "and says the same at the far end");
        }
        clear(); s[2].SendGame("WH|2|P1|1001|0,15;2,30"); s[2].SendGame("JH|2|P1|JVessa:2|3"); run(3);
        want(heard[1].Count == 2 && heard[0].Count == 0, "hits on a warship and a helping hand go to the pilot who runs it");
        string was = s[0].Remotes[2].shipCode;
        clear(); s[2].SendGame("E|2|SPACE|1|0,0,0|9,0,0|2"); s[2].SendGame("DG|2|N" + (NetSession.NpcSpan + 4) + "|1,0,0|2"); run(3);
        want(heard[0].Count == 1 && heard[1].Count == 2 && s[0].Remotes[2].shipCode == was, "ship gear is seen by all and felt by whoever runs the raider");
        clear(); wires[1].Send("w0", "WB|2|9001|1|0|0|0|0,0,0|0|1000|0|1", true); wires[1].Send("w0", "CT|0|5|3|1|0|0", true); run(3);
        want(heard[0].Count == 0 && heard[2].Count == 0, "nobody else can speak for the battle or the contract");
        want(BattleNews.Beats(1001, 3, 2, 1001, 2, 0) && !BattleNews.Beats(1001, 2, 0, 1001, 3, 2), "a handover outranks the old runner's news");
        want(BattleNews.Beats(1001, 2, 0, 1001, 2, 1) && !BattleNews.Beats(1001, 2, 1, 1001, 2, 0) && BattleNews.Beats(1001, 2, 1, 1001, 2, 1), "two who took over at once settle on the lower number");
        want(BattleNews.Next(BattleNews.Top, 3) > BattleNews.Top, "the next battle's number never overflows");
        want(BattleNews.Next(1001, 0) == 2000 && BattleNews.Next(0, 2) == 1002 && BattleNews.Beats(2000, 1, 3, 1001, 9, 0), "a new battle outranks the last one");
        foreach (string bad in new[] { "WB|1", "WB|1|2000000000|1|1|0|0|0,0,0|0|1000|0|1", "WB|1|1|1|7|0|0|0,0,0|0|1000|0|1", "WB|1|1|1|0|0|0|NaN,0,0|0|1000|0|1", "WB|1|1|1|0|0|0|1e9,0,0|0|1000|0|1", "WB|1|1|1|0|-1|0|0,0,0|0|1000|0|1", "WB|1|1|1|0|0|0|0,0,0|0|1000|0|x",
                                       "WB|1|1|1|0|0|0|0,0,0|0|1000|0|" + string.Join(",", new string[99]), "WB|1|1|1|0|0|0|0,0,0|NaN|1000|0|1" })
            want(BattleNews.Read(bad.Split('|')) == null, "bad battle news is thrown away: " + bad.Substring(0, Math.Min(40, bad.Length)));
        foreach (string bad in new[] { "CT|1", "CT|1|-4|3|1|0|0", "CT|1|999999999|3|1|0|0", "CT|1|4|3|9|0|0", "CT|1|4|3|1|-1|0", "CT|1|4|0|1|0|0" }) want(ContractNews.Read(bad.Split('|')) == null, "bad contract news: " + bad);
        foreach (string bad in new[] { "JB|1|Vessa", "JB|1|Vessa|-1|1|0|0", "JB|1|Vessa|1|7|0|0", "JB|1|Vessa|1|1|-5|0", "JB|1|Vessa|x|1|0|0" }) want(JobNews.Read(bad.Split('|')) == null, "bad job news: " + bad);
        var c = ContractNews.Read(new ContractNews { from = 2, seed = 41, level = 7, state = 1, step = 2, tally = 3 }.Write().Split('|'));
        want(c != null && c.from == 2 && c.seed == 41 && c.level == 7 && c.state == 1 && c.step == 2 && c.tally == 3, "a contract's news reads back");
        var j = JobNews.Read(new JobNews { from = 1, zone = "Lumen Vash", index = 2, state = 2, tally = 4, done = 13 }.Write().Split('|'));
        want(j != null && j.zone == "Lumen Vash" && j.index == 2 && j.state == 2 && j.tally == 4 && j.done == 13, "a job's news reads back");
        for (int seed = 1; seed < 60; seed++) // both ends must make the same contract of the same two numbers
        {
            Mission p = Contracts.Generate(seed, 1 + seed % 12), q = Contracts.Generate(seed, 1 + seed % 12);
            bool same = p.title == q.title && p.minutes == q.minutes && p.bonusCredits == q.bonusCredits && p.objectives.Length == q.objectives.Length;
            for (int k = 0; same && k < p.objectives.Length; k++) same = p.objectives[k].text == q.objectives[k].text && p.objectives[k].anchor == q.objectives[k].anchor && p.objectives[k].offset == q.objectives[k].offset && p.objectives[k].count == q.objectives[k].count;
            want(same, "contract " + seed + " is the same for a friend");
        }

        // Going.
        s[1].Shutdown(); run(3);
        want(!s[0].Remotes.ContainsKey(1) && !s[2].Remotes.ContainsKey(1) && s[2].Active, "a guest who leaves is gone for all");
        wires[0].Send("w2", "S|1|99999999|SPACE|5,5,5|0,0,0,1|0,0,0|0", false); wires[0].Send("w2", "Q|1|Vessa|5,5,5|0|1|0", false); run(1);
        want(!s[2].Remotes.ContainsKey(1), "the last news of a pilot who left, come late, brings back no ghost");
        s[0].Shutdown(); run(2);
        want(!s[2].Active && s[2].Status == "The host has left", "the host leaving ends it");
        Console.WriteLine("crew protocol checked");
    }

    // Broken and hostile senders, thirty thousand times over: a guest at the host, then
    // a host at a guest. Whatever comes, nobody falls over, sees nonsense, or is told
    // that somebody else's ship was hit.
    static void CheckCrewRubbish()
    {
        string[] odd = { "", "0", "-1", "1", "2", "3", "99", "100001", "2147483647", "-2147483648", "99999999999", "NaN", "Infinity", "1e30", "-1e38", "P1", "P2", "N0", "N-1", "N200001", "x5", "-", "SPACE",
                         "0,0,0", "1,2", "NaN,0,0", "1e30,1,1", "9,9,9,9", "\u0000", "SC2:..", new string('z', 60), new string('9', 30000), "|", ",", "/", ";" };
        string[] sound = { "H|{0}|SC1:0.0.-1.3.1;", "S|{0}|{1}|SPACE|1,2,3|0,0,0,1|1,0,0|0", "Q|{0}|Vessa|1,2,3|90|3|1", "L|{0}|2", "W|{0}|SC1:", "NB|{0}|{0}00007|2|SC1:", "NX|{0}|{0}00007|1|100|SPACE|1,2,3",
                           "NS|{0}|{1}|SPACE|{0}00007/1,2,3/0,0,0,1/1,0,0", "D|{0}|P2|1|0,0,0", "D|{0}|N200007|1|0,0,0", "DG|{0}|N200004|1,0,0|2", "WB|{0}|1001|2|1|3|2|1,2,3|77|634|0|280,0,455", "CT|{0}|41|7|1|2|3", "JB|{0}|Vessa|2|1|4|13" };
        var rng = new System.Random(28);
        for (int from = 1; from >= 0; from--)
        {
            var wires = new Wire[3];
            var s = new NetSession[3];
            for (int i = 0; i < 3; i++) { wires[i] = new Wire { me = "f" + i }; s[i] = new NetSession(wires[i]); s[i].SetLocalShipCode("SC1:"); }
            double now = 1.0;
            var state = new float[] { 1f, 2f, 3f, 0f, 0f, 0f, 1f, 0f, 0f, 0f };
            Action pump = () => { now += 0.02; foreach (var one in s) one.Pump(now, "SPACE", state); };
            s[0].StartHost(); s[1].Join("f0"); pump(); pump(); s[2].Join("f0"); for (int i = 0; i < 6; i++) pump();
            for (int n = 0; n < 15000; n++)
            {
                string msg = string.Format(sound[rng.Next(sound.Length)], from, n);
                for (int k = rng.Next(4); k > 0; k--)
                {
                    string[] f = msg.Split('|');
                    if (rng.Next(5) == 0) msg = msg.Substring(0, rng.Next(msg.Length + 1));
                    else { f[rng.Next(f.Length)] = odd[rng.Next(odd.Length)]; msg = string.Join("|", f); }
                }
                wires[from].Send(from == 1 ? "f0" : "f2", msg, true);
                string about = " after " + (msg.Length > 90 ? msg.Substring(0, 90) + "…" : msg);
                try { pump(); } catch (Exception e) { Fail("crew: " + e.GetType().Name + about); return; }
                for (int i = 0; i < 3; i += 2)
                {
                    if (!s[i].Active || s[i].LocalId != i || s[i].Remotes.Count >= NetSession.MaxPlayers || s[i].Remotes.ContainsKey(i)) { Fail("crew: pilots are lost, too many or doubled" + about); return; }
                    foreach (var r in s[i].Remotes.Values)
                        if (!(Math.Abs(r.px) + Math.Abs(r.vx) + Math.Abs(r.wx) + Math.Abs(r.yaw) + Math.Abs(r.pace) < 3e6f) || Math.Abs(r.rx * r.rx + r.ry * r.ry + r.rz * r.rz + r.rw * r.rw - 1f) > 1f) { Fail("crew: nonsense reaches a pilot" + about); return; }
                    foreach (string m in s[i].Inbox)
                    {
                        string[] f = m.Split('|');
                        BattleNews.Read(f); ContractNews.Read(f); JobNews.Read(f);
                        int id;
                        if (m.Length > 24100 || (f[0] == "D" || f[0] == "DG") && !(int.TryParse(f[2].Substring(1), out id) && (f[2][0] == 'P' ? id : f[2][0] == 'N' ? id / NetSession.NpcSpan : -1) == i)) { Fail("crew: heard what was not for them" + about); return; }
                    }
                }
            }
            foreach (var one in s) one.Shutdown();
        }
        // The same for ship codes: a broken one is no ship, or a smaller one that still flies and saves.
        for (int n = 0; n < 4000; n++)
        {
            string code = NetCodec.Encode(ShipPresets.All[rng.Next(ShipPresets.All.Length)].Blueprint);
            for (int k = rng.Next(3); k >= 0; k--) { int at = rng.Next(code.Length + 1), cut = Math.Min(rng.Next(6), code.Length - at); code = code.Remove(at, cut).Insert(at, rng.Next(2) == 0 ? "" : odd[rng.Next(odd.Length)]); }
            try
            {
                var bp = NetCodec.Decode(code);
                if (bp != null && (bp.Blocks.Count > ShipBlueprint.MaxBlocks || !ShipPresets.Same(NetCodec.Decode(NetCodec.Encode(bp)), bp))) { Fail("a broken ship code made a broken ship: " + code.Substring(0, Math.Min(90, code.Length))); return; }
            }
            catch (Exception e) { Fail("a broken ship code: " + e.GetType().Name + " " + code.Substring(0, Math.Min(90, code.Length))); return; }
        }
    }

    // Landing gear: every ship can have it, free, and old ships are given it.
    static void CheckLanding()
    {
        for (int mk = 1; mk < BlockDef.MaxMk; mk++)
            if (ShipBlueprint.LandingLift(new BlockDef(BlockType.Landing, mk + 1)) <= ShipBlueprint.LandingLift(new BlockDef(BlockType.Landing, mk))) Fail("landing gear Mk " + (mk + 1) + " lifts no more");
        if (Progression.LevelOf(BlockType.Landing, 1) != 1 || Progression.CostOf(BlockType.Landing, 1) != 0) Fail("the first landing gear must be free at level 1: nobody launches without");
        foreach (var p in ShipPresets.All)
        {
            var now = p.Blueprint;
            float lift = 0f, mass = now.Weigh().mass;
            foreach (var d in now.Blocks.Values) lift += ShipBlueprint.LandingLift(d);
            if (lift < mass * 11f * 1.1f) Fail("preset " + p.name + " can't hold itself up: " + lift + " for " + mass * 11f);
            if (lift < mass * 19f * 0.7f) Fail("preset " + p.name + " drops on Umbra Vash: " + lift + " for " + mass * 19f);
            foreach (var kv in now.Blocks)
                if (kv.Value.type == BlockType.Landing)
                    for (int y = kv.Key.y - 1; y >= -ShipBlueprint.MaxReach; y--)
                        if (now.Blocks.ContainsKey(new Vector3Int(kv.Key.x, y, kv.Key.z))) { Fail("preset " + p.name + " legs come down on its own hull at " + kv.Key); break; }

            // As it was before: comes back as the ship on the card. Changed by a block: keeps the change.
            var old = now.Clone();
            foreach (var kv in now.Blocks) if (kv.Value.type == BlockType.Landing) old.Blocks.Remove(kv.Key);
            var own = old.Clone();
            bool given;
            if (!ShipPresets.GiveLanding(old, out given) || !given || !ShipPresets.Same(old, now)) Fail("an old " + p.name + " isn't brought up to date");
            if (!ShipPresets.GiveLanding(old, out given) || given) Fail(p.name + " is given landing gear twice");
            int was = own.Blocks.Count, cost = Progression.CostOf(own);
            bool straight = own.Weigh().Straight;
            if (!own.FitLanding() || own.Blocks.Count != was + 1 || Progression.CostOf(own) != cost) Fail("no free landing gear for " + p.name);
            if (straight && !own.Weigh().Straight) Fail(p.name + " veers once landing gear is fitted");
            if (own.Clone().PruneDisconnected().Count > 0) Fail(p.name + " has its landing gear on nothing");
        }
        // A new ship, one block and an engine; and a hull with not one place left.
        var bare = new ShipBlueprint();
        bare.TryAdd(new Vector3Int(0, 0, -1), new BlockDef(BlockType.Thruster));
        if (!bare.FitLanding() || !bare.HasLanding) Fail("a bare core can't take landing gear");
        BlockDef at;
        if (!bare.Blocks.TryGetValue(new Vector3Int(0, -1, 0), out at) || at.type != BlockType.Landing) Fail("landing gear on a bare core isn't under it");
        var full = new ShipBlueprint();
        for (int n = 1; full.Blocks.Count < ShipBlueprint.MaxBlocks; n++)
            for (int x = -n; x <= n; x++) for (int y = -n; y <= n; y++) for (int z = -n; z <= n; z++)
                if (full.Blocks.Count < ShipBlueprint.MaxBlocks) full.TryAdd(new Vector3Int(x, y, z), new BlockDef(BlockType.Hull));
        if (full.FitLanding() || full.HasLanding) Fail("a full ship was given landing gear anyway");
        Console.WriteLine("landing gear checked");
    }

    // The ready-made ships: buildable by hand, at the level and price on the card.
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
                              "  off-centre " + bp.Weigh().Veer.ToString("0.00"));
            if (!names.Add(p.name)) Fail(ctx + " name used twice");
            if (bp.Clone().PruneDisconnected().Count > 0) Fail(ctx + " has loose blocks");
            if (bp.Engines == 0) Fail(ctx + " has no engine");
            foreach (var t in new[] { BlockType.Steering, BlockType.Gun })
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
                if (ShipBlueprint.Pushes(d.type) && bp.Blocks.ContainsKey(c + new Vector3Int(0, 0, -1))) Fail(ctx + " engine blocked at " + c);
                if ((d.type == BlockType.Gun || d.type == BlockType.Cannon) && bp.Blocks.ContainsKey(c + new Vector3Int(0, 0, 1)))
                    Fail(ctx + " gun blocked at " + c);
            }
            if (bp.Big)
                foreach (var kv in bp.Blocks)
                {
                    if ((kv.Value.type == BlockType.Turret || kv.Value.type == BlockType.Hangar) && bp.Outward(kv.Key, kv.Value.type) == Vector3Int.zero) Fail(ctx + " " + kv.Value.type + " walled in at " + kv.Key);
                    if (!Mats.Of(kv.Value.mat).Free) Fail(ctx + " needs materials nobody starts with");
                }
            if (level != p.level) Fail(ctx + " says level " + p.level + " but its parts need " + level);
            if (Progression.CostOf(bp) != p.cost) Fail(ctx + " says " + p.cost + " cr but costs " + Progression.CostOf(bp));
            if (p.level < lastLevel) Fail(ctx + " out of level order");
            lastLevel = p.level;
            // Credits come in at 1 to 1.5 per xp, so a pilot who levelled up can pay for it.
            if (p.cost > Progression.XpForLevel(p.level) * 1.25f) Fail(ctx + " costs more than a level " + p.level + " pilot has earned");
            if (p.level == 1 && p.cost == 0) free++;

            if (!bp.Weigh().True) Fail(ctx + " would veer: thrust " + bp.Weigh().Veer + " off centre");
            if (bp.Big)
            {
                // Slow, but it goes where it is pointed, and Titanhold's pull never beats it.
                if (st.accel < 7f) Fail(ctx + " hardly moves: " + st.accel);
                if (st.turn < 10f || st.turn > 26f) Fail(ctx + " turns " + st.turn + " degrees a second");
            }
            else if (st.accel < 24f) Fail(ctx + " too weak for the heavy worlds: " + st.accel);
            if (!bp.Big && st.turn < 35f) Fail(ctx + " turns like a moon: " + st.turn);

            var back = NetCodec.Decode(NetCodec.Encode(bp));
            if (back == null || !ShipPresets.Same(back, bp)) Fail(ctx + " ship code round trip");
            if (ShipPresets.IndexOf(bp.Clone()) != names.Count - 1) Fail(ctx + " not recognised as itself");
        }
        if (free < 4) Fail("only " + free + " presets for a new pilot");
        if (ShipPresets.Default.level != 1 || ShipPresets.Default.cost != 0) Fail("the first ship must be free at level 1");
    }

    // Every place has its own music; every layer of it is in tune with itself,
    // loud enough, never clipped, and joins its own start without a click.
    static void CheckMusic()
    {
        foreach (var place in new List<string>(loops.Keys) { "MENU", "SPACE" })
            if (Score.Find(place).key != place) Fail("no music for " + place);
        if (Math.Abs(Score.AnthemBeats - 32f) > 0.01f) Fail("the anthem must fill eight bars, not " + Score.AnthemBeats + " beats");
        foreach (var t in Score.Themes)
        {
            if (t.silent != (t.key == "Umbra Vash")) Fail(t.key + ": only the Quiet is silent");
            foreach (int c in t.chords)
                if (Score.Note(t, c + 4) - Score.Note(t, c) != 7) Fail(t.key + " chord " + c + " has a sour fifth");
            for (int pass = 0; pass < 4; pass++) // the three layers, then the calm one with other notes
            {
                var l = pass == 3 ? Score.Layer.Calm : (Score.Layer)pass;
                if (l == Score.Layer.Calm && t.silent) continue;
                if (Score.Frames(t, Score.Layer.Calm) % Score.Frames(t, l) != 0) Fail(t.key + " " + l + " drifts against the calm layer");
                var mix = new float[Score.Frames(t, l) * 2];
                var bake = Score.Bake(t, l, mix, pass == 3 ? 1 : 0);
                while (bake.MoveNext()) { }
                double sum = 0.0; float peak = 0f, step = 0f;
                for (int i = 0; i < mix.Length; i++)
                {
                    sum += mix[i] * mix[i];
                    peak = Math.Max(peak, Math.Abs(mix[i]));
                    if (i > 1) step = Math.Max(step, Math.Abs(mix[i] - mix[i - 2]));
                }
                double loud = Math.Sqrt(sum / mix.Length);
                float seam = Math.Max(Math.Abs(mix[0] - mix[mix.Length - 2]), Math.Abs(mix[1] - mix[mix.Length - 1]));
                if (!(loud > 0.07 && loud < 0.2)) Fail(t.key + " " + l + " loudness " + loud.ToString("0.000"));
                if (!(peak < 0.96f)) Fail(t.key + " " + l + " clips at " + peak);
                if (!(seam <= step)) Fail(t.key + " " + l + " clicks where it loops");
            }
        }
        Console.WriteLine("music " + Score.Themes.Length + " themes checked");
    }

    // A mission can be taken up again at any step, and never at one that the
    // flight from the carrier would finish by itself.
    static void CheckCheckpoints()
    {
        for (int i = 0; i < StoryData.MissionCount; i++)
        {
            var m = StoryData.At(i);
            if (m.code.IndexOf(':') >= 0 || m.code.IndexOf('|') >= 0) Fail(m.code + " can't key a checkpoint");
            for (int s = 1; s < m.objectives.Length; s++)
            {
                int at = Campaign.StepBack(m, s.ToString());
                var o = m.objectives[at];
                if (at > s) Fail(m.code + " resumes ahead of itself");
                if (at > 0 && o.zone == "SPACE" && o.anchor == "CARRIER" && o.kind == ObjKind.Goto) Fail(m.code + "/" + s + " would finish as it starts");
            }
            foreach (var bad in new[] { "", "x", "-3", "0", "999" })
                if (Campaign.StepBack(m, bad) != 0) Fail(m.code + " took a bad checkpoint: " + bad);
        }
    }

    // Keys: nothing doubled up as shipped, a change swaps, and it all survives saving.
    static void CheckKeys()
    {
        string who;
        if (Keys.Clash(out who)) Fail("two actions share a key: " + who);
        if (Keys.Count != Enum.GetValues(typeof(Key)).Length) Fail("a key action has no entry");
        Keys.Read("Web:R:None;Nonsense:Q:Q;Map:Escape:None;Laser:Alpha1"); // hand-edited, partly rubbish
        if (Keys.Name(Key.Web) != "R" || Keys.Name(Key.Map) != "M") Fail("reading saved keys");
        string text = Keys.Write();
        Keys.Read(text);
        if (Keys.Write() != text) Fail("saved keys change when read back");
        Keys.Read("");
        // Changed in an older version, onto keys that new actions have as their usual ones: still nothing doubled up.
        foreach (var was in new[] { "Web:U:None", "Ahead:E:UpArrow;Left:B:LeftArrow", "Help:KeypadEnter:None", "Back:Alpha0:Home" })
        {
            Keys.Read(was);
            if (Keys.Clash(out who)) Fail("keys saved as " + was + " double up " + who);
        }
        Keys.Read("Web:U:None");
        if (Keys.Name(Key.Web) != "U" || Keys.Name(Key.Landing) != "2") Fail("a new action takes the key that was given up: " + Keys.Name(Key.Landing));
        // Every action given every key in turn, one after another: never a clash.
        var some = new[] { UnityEngine.KeyCode.W, UnityEngine.KeyCode.Space, UnityEngine.KeyCode.E, UnityEngine.KeyCode.Mouse0, UnityEngine.KeyCode.U, UnityEngine.KeyCode.M, UnityEngine.KeyCode.R, UnityEngine.KeyCode.LeftShift };
        for (int i = 0; i < Keys.Count * some.Length * 2; i++)
        {
            Keys.Put((Key)(i * 7 % Keys.Count), i % 3 == 0, some[i * 5 % some.Length]);
            if (Keys.Clash(out who)) { Fail("changing keys doubled one up: " + who + " at step " + i); break; }
        }
        Keys.Read("");
        if (Keys.Write() != "") Fail("the usual keys should save as nothing");
    }

    // A prompt with a key written into it tells a lie once the player changes that
    // key, and on a phone, which has none. Keys.Prompt and Keys.Name know better.
    static void CheckPrompts(string folder)
    {
        var fixedKey = new System.Text.RegularExpressions.Regex("\"[A-Z][A-Z ]+  [A-Z]\"|\\b[Pp]ress [A-Z]\\b|\\bwith [A-Z]\\b(?!-)");
        if (!fixedKey.IsMatch("\"ANCHORED  G\"") || !fixedKey.IsMatch("in the shipyard with V.")) Fail("the search for fixed keys finds nothing");
        // Under a finger a locked pointer kills every button: HoldMouse knows, so ask it.
        if (System.Text.RegularExpressions.Regex.Matches(File.ReadAllText(folder + "/GameManager.cs"), "CursorLockMode\\.Locked").Count != 1) Fail("the pointer is locked past GameManager.HoldMouse");
        // A browser may call a finger new twice, so only one place may ask (and it remembers the fingers).
        int news = 0;
        foreach (string file in Directory.GetFiles(folder, "*.cs")) news += System.Text.RegularExpressions.Regex.Matches(File.ReadAllText(file), "TouchPhase\\.Began").Count;
        if (news != 1) Fail("TouchPhase.Began is read past TouchControls.Poll's own 'began'");
        foreach (string file in Directory.GetFiles(folder, "*.cs"))
        {
            int n = 0;
            foreach (string line in File.ReadAllLines(file))
            {
                n++;
                if (line.IndexOf('"') >= 0 && !line.TrimStart().StartsWith("//") && fixedKey.IsMatch(line)) Fail("a fixed key in a prompt: " + Path.GetFileName(file) + ":" + n);
            }
        }
    }

    // Every effect can be made, is heard, never clips, and starts and stops
    // without a click; takes of one sound differ; loops meet themselves.
    static void CheckSounds()
    {
        int made = 0;
        foreach (SFX.Id id in Enum.GetValues(typeof(SFX.Id)))
        {
            float[] first = null;
            for (int t = 0; t < Sounds.Takes(id); t++)
            {
                var d = Sounds.Make(id, t);
                made++;
                double sum = 0.0; float peak = 0f, step = 0f;
                for (int i = 0; i < d.Length; i++)
                {
                    sum += d[i] * d[i];
                    peak = Math.Max(peak, Math.Abs(d[i]));
                    if (i > 0) step = Math.Max(step, Math.Abs(d[i] - d[i - 1]));
                }
                double loud = Math.Sqrt(sum / d.Length);
                if (!(loud > 0.05 && peak > 0.3f && peak <= 0.98f)) Fail("sound " + id + " loud " + loud.ToString("0.000") + " peak " + peak);
                if (Sounds.Loops(id)) { if (!(Math.Abs(d[0] - d[d.Length - 1]) <= step * 1.01f)) Fail("sound " + id + " clicks where it loops"); }
                else if (!(Math.Abs(d[0]) < 0.02f && Math.Abs(d[d.Length - 1]) < 0.02f)) Fail("sound " + id + " starts or stops with a click");
                if (first == null) first = d;
                else
                {
                    double off = 0.0;
                    for (int i = 0; i < d.Length; i++) off += Math.Abs(d[i] - first[i]);
                    if (off / d.Length < 0.005) Fail("sound " + id + " take " + t + " is the same as the first");
                }
            }
        }
        Console.WriteLine("sounds " + made + " takes of " + SFX.Count + " checked");
    }

    static int Main(string[] args)
    {
        CheckMusic();
        CheckKeys();
        CheckSounds();
        CheckCheckpoints();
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
            CheckBranches(m);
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
            foreach (bool heavy in new[] { false, true })
            {
                var c = NpcData.ConcordBlueprint(mk, heavy);
                if (c.Blocks.Count != (heavy ? 20 + (mk >= 2 ? 2 : 0) : mk >= 3 ? 14 : 13)) Fail("Concord mk" + mk + (heavy ? " heavy" : "") + " dropped blocks: " + c.Blocks.Count);
                foreach (var kv in c.Blocks)
                {
                    BlockDef twin;
                    if (!c.Blocks.TryGetValue(new Vector3Int(-kv.Key.x, kv.Key.y, kv.Key.z), out twin) || twin.type != kv.Value.type) Fail("Concord hull is lopsided at " + kv.Key);
                }
                if (c.Weigh().Veer > 0.15f) Fail("Concord mk" + mk + " pushes " + c.Weigh().Veer + " off centre");
            }
        }
        if (Campaign.HaulerBlueprint().Blocks.Count < 15) Fail("hauler blueprint dropped blocks");

        // ── Progression: the two Mk III gates agree; the curve is reachable ──
        {
            var types = new[] { BlockType.Hull, BlockType.Armor, BlockType.Thruster, BlockType.Steering,
                                BlockType.Gun, BlockType.Cannon, BlockType.Shield, BlockType.Reactor, BlockType.Missile,
                                BlockType.Laser, BlockType.Web, BlockType.Tether, BlockType.Pulse, BlockType.Heat, BlockType.Turret, BlockType.Hangar, BlockType.Drive, BlockType.Landing };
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
                        if (t <= BlockType.Gun && // the special parts come later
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
        CheckCraft();
        CheckGather();
        CheckShelf();
        CheckBig();
        CheckCore();
        CheckSideTap();
        CheckPresets();
        CheckLanding();
        CheckRaces();
        CheckPrompts(args[0] + "/Assets/Script");
        CheckGalleryPage(File.ReadAllText(args[0] + "/docs/index.html"));
        CheckCrew();
        CheckCrewRubbish();
        CheckJobs();

        Console.WriteLine("objectives " + objs + "  lines " + lines + "  choices " + choices +
                          "  flags set " + setBy.Count + "  topics " + NpcData.Topics.Length +
                          "  barks " + NpcData.Barks.Length + "  posts " + NpcData.Posts.Length);
        Console.WriteLine(fails == 0 ? "OK" : fails + " failures");
        return fails == 0 ? 0 : 1;
    }
}
