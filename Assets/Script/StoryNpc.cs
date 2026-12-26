using System.Collections.Generic;
using UnityEngine;

// Interactive story NPCs: the cast as PRESENCES in the world, not just voices
// on the comms line.
//
// Three pieces, all data except the last:
//   NpcPost   — where a character physically is during which missions: a hail
//               point on the carrier deck, a shrine on a surface, or a ship
//               flying beside you (Nine). Campaign spawns these on launch and
//               on every zone change.
//   NpcTopic  — what a character says when you HAIL them (Tab, or the button
//               on phones). Optional lore, gated by mission range and flags,
//               heard once; a short "repeat" quip after that so a patient
//               NPC never turns into a vending machine.
//   NpcBark   — what a character volunteers in reaction to what you just did
//               (lost a block, got stranded, entered a world, went still on a
//               dead planet). Once per mission each, with a cooldown.
//
// Lines use the campaign's comms grammar: "SPEAKER|text", optionally prefixed
// "?FLAG:" (only if the flag is set) or "!FLAG:" (only if it is not).
//
// StoryNpc, at the bottom, is the only MonoBehaviour: a tag on a hail point
// or a ship that says who answers when the player keys the channel.

public class NpcPost
{
    public string who;          // speaker id ("MAB")
    public int from, to;        // flat mission index range, inclusive
    public string zone;         // "SPACE", a planet name, or "*" for anywhere
    public string anchor;       // Campaign.ResolveAnchor name (space only)
    public Vector3 offset;      // from the anchor, or from the surface center
    public bool flies;          // a ship that flies with you, not a fixed point

    public NpcPost(string w, int f, int t, string z, string a, float x, float y, float zz, bool fly = false)
    { who = w; from = f; to = t; zone = z; anchor = a; offset = new Vector3(x, y, zz); flies = fly; }
}

public class NpcTopic
{
    public string who;
    public int from, to;
    public string[] lines;
    public NpcTopic(string w, int f, int t, params string[] l) { who = w; from = f; to = t; lines = l; }
}

public class NpcBark
{
    public string evt;          // "STRANDED", "BLOCKLOST", "ENTER:Korrath", "EXIT", "KILLS", "STILL"
    public int from, to;
    public string[] lines;
    public NpcBark(string e, int f, int t, params string[] l) { evt = e; from = f; to = t; lines = l; }
}

public static class NpcData
{
    // Flat mission indexes, for readable ranges below:
    //   Act I 0–6 · Act II 7–13 · Act III 14–20 · Act IV 21–27 · Act V 28–34 · Act VI 35–41
    const int I1 = 0, I5 = 4, I6 = 5, I7 = 6, II1 = 7, II7 = 13, III1 = 14, III7 = 20,
              IV1 = 21, IV2 = 22, IV7 = 27, V1 = 28, V4 = 31, V5 = 32, V6 = 33, V7 = 34,
              VI1 = 35, VI7 = 41;

    // ── Where everyone is ────────────────────────────────────────────────────

    public static readonly NpcPost[] Posts =
    {
        // The deck. Mab never leaves it (except I-4, when she IS the Patience).
        new NpcPost("MAB",   I1,  VI7, "SPACE", "CARRIER", 0f, 26f, -30f),
        new NpcPost("BODE",  II1, IV7, "SPACE", "CARRIER", 0f, 26f, 30f),
        new NpcPost("VYRN",  II1, IV7, "SPACE", "CARRIER", 40f, 30f, 0f),
        new NpcPost("ASH",   II1, VI7, "SPACE", "CARRIER", -40f, 30f, 0f),
        new NpcPost("IRETH", V7,  VI7, "SPACE", "CARRIER", 0f, 34f, 60f),

        // Ash's listening array, down in Korrath's cloud banks.
        new NpcPost("ASH",   I5,  I6,  "Korrath", "", 700f, 80f, -500f),

        // Orrin's floor on Lumen Vash: he does not come up to meet anyone.
        new NpcPost("ORRIN", IV2, VI7, "Lumen Vash", "", 0f, 110f, 0f),

        // Nine, on your wing, from the day after he defects.
        new NpcPost("NINE",  V5,  VI7, "*", "", -14f, 4f, -16f, true),
    };

    // Escort hulls have a person inside. Hailing the ship hails them.
    public static string EscortSpeaker(string escortName)
    {
        switch (escortName)
        {
            case "Patience":   return "MAB";
            case "Grindstone": return "GRINDSTONE";
            case "Ash":        return "ASH";
            case "Nine":       return "NINE";
            case "Ireth":      return "IRETH";
            case "Chorus":     return "IRETH";
            default:           return "";
        }
    }

    public static string DisplayName(string who)
    {
        switch (who)
        {
            case "MAB":        return "MAB TORRENS";
            case "VYRN":       return "CMDR VYRN";
            case "BODE":       return "DECKMASTER BODE";
            case "ASH":        return "ASH";
            case "ORRIN":      return "FIRST VOICE ORRIN";
            case "NINE":       return "NINE";
            case "IRETH":      return "IRETH";
            case "GRINDSTONE": return "GRINDSTONE";
            default:           return who;
        }
    }

    // ── Hail topics ──────────────────────────────────────────────────────────
    // First matching unheard topic plays. Order within a character matters:
    // put the flag-conditional ones first so a choice you made is the thing
    // they bring up.

    public static readonly NpcTopic[] Topics =
    {
        // MAB — the constant voice. Her arc is the sign on the yard.
        new NpcTopic("MAB", I1, I7,
            "MAB|You want to know why your name's not on the yard sign? The painter charged by the letter and you weren't born yet.",
            "MAB|It'll go on. When you've built something that comes back the same shape it left."),
        new NpcTopic("MAB", II1, II7,
            "MAB|Thirty years of welds and I've never been on a ship this clean. I keep leaving handprints on things so the deck crew knows I was here."),
        new NpcTopic("MAB", III1, III7,
            "MAB|Every one of those coils has a Foundry serial burned in the housing. I ground them off last night.",
            "MAB|Didn't feel like theft until I did that."),
        new NpcTopic("MAB", IV1, IV7,
            "MAB|Monks. I've spent thirty years telling people the ship is the point, and a monk had to say it before you'd listen."),
        new NpcTopic("MAB", V1, V7,
            "MAB|It's not stolen, it's salvaged. Vyrn abandoned this deck the minute he put a warrant on us.",
            "MAB|I'm going to argue that in front of whoever's left to argue it to."),
        new NpcTopic("MAB", VI1, VI7,
            "MAB|When this is done I'm getting a sign painted. Two names.",
            "MAB|I've already paid the man for the letters, so don't you dare not come back."),

        // BODE — the deck is his whole politics.
        new NpcTopic("BODE", II1, IV7,
            "BODE|Rule one is six because the pad's rated for six. Rule two is the chevrons because the arrestor wires only run one way.",
            "BODE|Rule three is because I've scraped pilots off this deck who thought abort was a suggestion."),
        new NpcTopic("BODE", III1, IV7,
            "BODE|Rule four's new. I wrote it the day after I didn't have it. That's how all the rules got written."),
        new NpcTopic("BODE", IV1, IV7,
            "BODE|I don't have opinions on orders, pilot. I have a deck. Whoever lands on it slow enough gets fixed.",
            "BODE|That's the entire politics of me and I'd like it to stay that size."),

        // VYRN — the arithmetic.
        new NpcTopic("VYRN", III1, IV7,
            "?TOLD_FLEET:VYRN|Since the recording, my pilots say the Legion's batch numbers on the channel like they're names.",
            "?TOLD_FLEET:VYRN|I haven't corrected them. I can't think of the grounds."),
        new NpcTopic("VYRN", II1, II7,
            "VYRN|You're wondering why I took a salvager. Because you build your own hull, and my pilots fly what they're issued.",
            "VYRN|One of those habits survives a war. I'm betting on which."),
        new NpcTopic("VYRN", III1, III7,
            "VYRN|I ran the numbers on the Foundry's output again last night. I do it most nights.",
            "VYRN|It hasn't changed. I keep expecting it to, which is a kind of prayer, I suppose."),
        new NpcTopic("VYRN", IV1, IV7,
            "VYRN|The Concord is eleven worlds and a flag. If it loses, nobody gets to be a shipwright in the Reach.",
            "VYRN|That's the arithmetic. I didn't write it. I only have to read it out."),

        // ASH — the one who was in orbit.
        new NpcTopic("ASH", I5, I7,
            "ASH|I was in orbit when Emberfall went quiet. Forty kilometres up, listening to a world that had sung for nine hundred years.",
            "ASH|The last four seconds of the recording are the sound of me breathing. I've never cut them."),
        new NpcTopic("ASH", II1, III7,
            "ASH|The Choir doesn't recruit. You hear a world once and you either go home or you don't.",
            "ASH|I didn't. Most people do. I've stopped thinking that makes them wrong."),
        new NpcTopic("ASH", IV1, V7,
            "ASH|Orrin thinks I broke my oath bringing you to Lumen Vash.",
            "ASH|I think the oath was written for a Reach where nobody was building Instruments. One of us is right. We'll know in a month."),
        new NpcTopic("ASH", VI1, VI7,
            "ASH|When this is over I'm going back to Korrath. The array needs a listener and the listener needs weather."),

        // ORRIN — the world's side.
        new NpcTopic("ORRIN", IV2, IV7,
            "ORRIN|'Observations.' Four hundred years of study and that is the title of the best paper on the band.",
            "ORRIN|I wrote it. I was thirty-one and extremely pleased with myself."),
        new NpcTopic("ORRIN", V1, V7,
            "ORRIN|I am not interested in which fleet wins. I say this plainly because you will be tempted to think I am on your side.",
            "ORRIN|I am on the world's side. Today that happens to look the same."),
        new NpcTopic("ORRIN", VI1, VI7,
            "ORRIN|Umbra Vash made a sound last week. Two notes. I have been First Voice for fifty years and I had to sit down."),

        // NINE — choosing is tiring.
        new NpcTopic("NINE", V4, VI7,
            "?ANSWERED_NINE:NINE|Over Korrath you answered me. I had never been answered.",
            "?ANSWERED_NINE:NINE|I would like you to know it was the first thing that ever happened to me."),
        new NpcTopic("NINE", V4, V7,
            "NINE|Batch forty-one was twelve. I was the ninth decanted, which is the only reason I am nine. There was no choosing in it.",
            "NINE|There is a great deal of choosing now and I find it tiring."),
        new NpcTopic("NINE", VI1, VI7,
            "NINE|Mab gave me a name. She said Nine was a number and I should have a name.",
            "NINE|I asked what the difference was. She said that was the point. I am still working on it."),

        // IRETH — the citation.
        new NpcTopic("IRETH", V6, VI1,
            "IRETH|The citation is in a drawer on Titanhold. 'Ended the war two years early.' I used to read it when I couldn't sleep.",
            "IRETH|Then I read the Emberfall survey, and I haven't slept since, so."),
        new NpcTopic("IRETH", VI1, VI7,
            "IRETH|Kast never asked me what it did. He asked when it would be ready.",
            "IRETH|I'm not blaming him. I'm telling you what a Foundry is."),

        // Escort-only voices.
        new NpcTopic("GRINDSTONE", 0, VI7,
            "GRINDSTONE|Ore hauler Grindstone. Full load, no guns, and a pilot who'd like to see spring. Keep them off me."),
    };

    // After every topic is spent: one line, so the channel is never dead air.
    public static string Repeat(string who)
    {
        switch (who)
        {
            case "MAB":        return "MAB|I'm busy, Wrench. Go fly.";
            case "BODE":       return "BODE|Deck's busy. Fly.";
            case "VYRN":       return "VYRN|Not now, pilot.";
            case "ASH":        return "ASH|Later. I'm listening to something.";
            case "ORRIN":      return "ORRIN|Fly, shipwright. The floor is listening even when I am not.";
            case "NINE":       return "NINE|I am flying. It is the thing I am for. I am trying to decide if it is also the thing I want.";
            case "IRETH":      return "IRETH|I'm working. It's the only thing that helps.";
            case "GRINDSTONE": return "GRINDSTONE|Still here. Still slow.";
            default:           return who + "|Channel's open.";
        }
    }

    // ── Reactive barks ───────────────────────────────────────────────────────
    // Writing as feedback: these answer something the player just did.

    public static readonly NpcBark[] Barks =
    {
        new NpcBark("STRANDED", I1, IV7,
            "MAB|Engines gone. You're not dead, you're parked. Rebuild. I'm not going anywhere."),
        new NpcBark("STRANDED", V1, VI7,
            "MAB|Engines gone. Same rule as the first day: parked, not dead. Come back to the deck."),

        new NpcBark("BLOCKLOST", II1, IV7,
            "BODE|That was a block, pilot. I counted. Bring me the rest of them."),
        new NpcBark("BLOCKLOST", V5, VI7,
            "NINE|You are shedding hull. I had never seen anyone keep flying after that until you. Keep flying."),

        new NpcBark("ENTER:Korrath", I1, I7,
            "MAB|Korrath. Breadbasket of the Reach, and the only sky in it that still rains on a schedule."),
        new NpcBark("ENTER:Vessa", II1, III7,
            "BODE|Vessa. Snow and shipyards. Don't trust the horizon, it isn't one."),
        new NpcBark("ENTER:Titanhold", II1, IV7,
            "VYRN|Titanhold. Every hull that has ever shot at you was born under that dust."),
        new NpcBark("ENTER:Titanhold", VI1, VI7,
            "NINE|I was decanted under this dust. I have been trying to feel something about it for the entire descent."),
        new NpcBark("ENTER:Emberfall", III1, VI7,
            "ASH|Emberfall. Don't listen with the instruments. Listen with the hull."),
        new NpcBark("ENTER:Lumen Vash", IV2, VI7,
            "ORRIN|You are in a world that is paying attention. Fly accordingly."),
        new NpcBark("ENTER:Umbra Vash", V1, VI7,
            "MAB|…Nothing on the scope. Nothing on the weather band. Wrench, there's nothing."),
        new NpcBark("EXIT", I1, I7,
            "MAB|And there's the weightlessness. Told you. Clouds are the planet letting go."),

        // Sitting still on the dead world. The silence is the set piece, so
        // the only voice that answers is the one who insists on it.
        new NpcBark("STILL", V1, VI7,
            "ORRIN|You have stopped moving. On this world that is the same as not being there. Move, shipwright."),

        new NpcBark("KILLS", II1, IV7,
            "VYRN|Five. Keep that up and I'll have to pretend I didn't notice."),
        new NpcBark("KILLS", V5, VI7,
            "NINE|Five. You are very good at this. I have decided that is a compliment."),
    };

    // ── Lookups ──────────────────────────────────────────────────────────────

    public static bool InRange(int from, int to, int mission) => mission >= from && mission <= to;

    // The Legion flies identical hulls — they're batches. One shape, every
    // time, at whatever mark the Foundry is issuing that act. Nine's own
    // hull is the Mk II batch he was decanted into and stays that way.
    public static ShipBlueprint LegionBlueprint(int mk = 2)
    {
        mk = Mathf.Clamp(mk, 1, BlockDef.MaxMk);
        var bp = new ShipBlueprint();
        var hull = new BlockDef(BlockType.Hull, mk);
        bp.TryAdd(new Vector3Int(0, 0, 1),  hull);
        bp.TryAdd(new Vector3Int(0, 0, 2),  new BlockDef(BlockType.Gun, mk));
        bp.TryAdd(new Vector3Int(0, 0, -1), hull);
        bp.TryAdd(new Vector3Int(1, 0, 0),  new BlockDef(BlockType.Armor, Mathf.Max(1, mk - 1)));
        bp.TryAdd(new Vector3Int(-1, 0, 0), new BlockDef(BlockType.Armor, Mathf.Max(1, mk - 1)));
        bp.TryAdd(new Vector3Int(1, 0, -1), new BlockDef(BlockType.Thruster, mk));
        bp.TryAdd(new Vector3Int(-1, 0, -1), new BlockDef(BlockType.Thruster, mk));
        bp.TryAdd(new Vector3Int(0, 1, 0),  new BlockDef(BlockType.Steering, mk));
        bp.TryAdd(new Vector3Int(0, -1, 0), new BlockDef(BlockType.Steering, mk));
        if (mk >= 3) bp.TryAdd(new Vector3Int(0, 1, -1), new BlockDef(BlockType.Shield, 1));
        return bp;
    }

    // The batch's gunship: the same spine, plated and with a cannon up top.
    public static ShipBlueprint LegionHeavyBlueprint(int mk)
    {
        mk = Mathf.Clamp(mk, 1, BlockDef.MaxMk);
        var bp = LegionBlueprint(mk);
        bp.TryAdd(new Vector3Int(0, 0, -2), new BlockDef(BlockType.Thruster, mk));
        bp.TryAdd(new Vector3Int(1, 0, 1),  new BlockDef(BlockType.Armor, mk));
        bp.TryAdd(new Vector3Int(-1, 0, 1), new BlockDef(BlockType.Armor, mk));
        bp.TryAdd(new Vector3Int(0, 1, 1),  new BlockDef(BlockType.Cannon, Mathf.Max(1, mk - 1)));
        bp.TryAdd(new Vector3Int(1, 0, -2), new BlockDef(BlockType.Gun, mk));
        bp.TryAdd(new Vector3Int(-1, 0, -2), new BlockDef(BlockType.Gun, mk));
        if (mk >= 2) bp.TryAdd(new Vector3Int(0, -1, 1), new BlockDef(BlockType.Shield, mk - 1));
        if (mk >= 2) bp.TryAdd(new Vector3Int(0, -2, 0), new BlockDef(BlockType.Missile, mk - 1)); // on the centre line, or it flies crooked
        return bp;
    }

    // The Concord builds wide and clean where the Foundry stamps out a block:
    // a slim spine, a long straight wing, an engine and a gun at each end of it.
    public static readonly Color ConcordGrey = new Color(0.74f, 0.79f, 0.86f);

    public static ShipBlueprint ConcordBlueprint(int mk, bool heavy)
    {
        mk = Mathf.Clamp(mk, 1, BlockDef.MaxMk);
        int lo = Mathf.Max(1, mk - 1);
        var bp = new ShipBlueprint();
        BlockDef hull = new BlockDef(BlockType.Hull, mk), jets = new BlockDef(BlockType.Steering, mk), engine = new BlockDef(BlockType.Thruster, mk);
        bp.TryAdd(new Vector3Int(0, 0, 1), hull);
        bp.TryAdd(new Vector3Int(0, 0, 2), jets);
        bp.TryAdd(new Vector3Int(0, 0, -1), hull);
        bp.TryAdd(new Vector3Int(0, 0, -2), jets);
        for (int s = -1; s <= 1; s += 2)
        {
            bp.TryAdd(new Vector3Int(s, 0, 0), hull);
            bp.TryAdd(new Vector3Int(2 * s, 0, 0), hull);
            bp.TryAdd(new Vector3Int(2 * s, 0, 1), new BlockDef(BlockType.Gun, mk));
            bp.TryAdd(new Vector3Int(2 * s, 0, -1), engine);
            if (!heavy) continue;
            bp.TryAdd(new Vector3Int(3 * s, 0, 0), new BlockDef(BlockType.Armor, mk));
            bp.TryAdd(new Vector3Int(s, 0, 1), new BlockDef(BlockType.Armor, lo));
            bp.TryAdd(new Vector3Int(s, 0, -1), engine);
        }
        if (heavy) bp.TryAdd(new Vector3Int(0, 1, 1), new BlockDef(BlockType.Cannon, lo));
        if (mk >= (heavy ? 2 : 3)) bp.TryAdd(new Vector3Int(0, 1, 0), new BlockDef(BlockType.Shield, heavy ? lo : 1));
        if (heavy && mk >= 2) bp.TryAdd(new Vector3Int(0, -1, 0), new BlockDef(BlockType.Missile, lo));
        return bp;
    }

    // ── Capital hulls ────────────────────────────────────────────────────────
    // Two of the finales' bosses (the rest are Warships): forty-odd blocks, slow, and made of subsystems you
    // can actually shoot off — engines to pin it, shields to open it, guns
    // and cannons to silence it. Built outward from the core (TryAdd order).
    public static string BossName(string key)
    {
        switch (key)
        {
            case "FOUNDRY": return "FOUNDRY BATTERY";
            case "ARDENT":  return "CONCORD CARRIER ARDENT";
            default:        return key;
        }
    }

    public static ShipBlueprint BossBlueprint(string key, int mk)
    {
        mk = Mathf.Clamp(mk, 1, BlockDef.MaxMk);
        int lo = Mathf.Max(1, mk - 1);
        bool ardent = key == "ARDENT";
        var bp = new ShipBlueprint();
        var hull = new BlockDef(BlockType.Hull, mk);
        var plate = new BlockDef(BlockType.Armor, lo);

        // Spine, nose first, then stern.
        for (int z = 1; z <= 5; z++)  bp.TryAdd(new Vector3Int(0, 0, z), hull);
        for (int z = -1; z >= -4; z--) bp.TryAdd(new Vector3Int(0, 0, z), hull);
        // Armour belts along both flanks.
        for (int z = -2; z <= 4; z++)
        {
            bp.TryAdd(new Vector3Int(1, 0, z), plate);
            bp.TryAdd(new Vector3Int(-1, 0, z), plate);
        }
        // Engine bank off the stern.
        bp.TryAdd(new Vector3Int(0, 0, -5),  new BlockDef(BlockType.Thruster, mk));
        bp.TryAdd(new Vector3Int(1, 0, -5),  new BlockDef(BlockType.Thruster, mk));
        bp.TryAdd(new Vector3Int(-1, 0, -5), new BlockDef(BlockType.Thruster, mk));
        bp.TryAdd(new Vector3Int(0, 1, -5),  new BlockDef(BlockType.Thruster, lo));
        bp.TryAdd(new Vector3Int(0, -1, -5), new BlockDef(BlockType.Thruster, lo));
        // Battery: guns on the nose, cannons on the shoulders.
        bp.TryAdd(new Vector3Int(0, 0, 6),  new BlockDef(BlockType.Gun, mk));
        bp.TryAdd(new Vector3Int(1, 0, 5),  new BlockDef(ardent ? BlockType.Gun : BlockType.Cannon, mk));
        bp.TryAdd(new Vector3Int(-1, 0, 5), new BlockDef(ardent ? BlockType.Gun : BlockType.Cannon, mk));
        bp.TryAdd(new Vector3Int(1, 1, 2),  new BlockDef(BlockType.Gun, lo));
        bp.TryAdd(new Vector3Int(-1, 1, 2), new BlockDef(BlockType.Gun, lo));
        if (!ardent)
        {
            bp.TryAdd(new Vector3Int(1, 1, -1),  new BlockDef(BlockType.Cannon, lo));
            bp.TryAdd(new Vector3Int(-1, 1, -1), new BlockDef(BlockType.Cannon, lo));
        }
        bp.TryAdd(new Vector3Int(1, 1, 0),  new BlockDef(BlockType.Missile, lo));
        bp.TryAdd(new Vector3Int(-1, 1, 0), new BlockDef(BlockType.Missile, lo));
        // Shield projectors on the dorsal line; reactors below.
        bp.TryAdd(new Vector3Int(0, 1, 0),  new BlockDef(BlockType.Shield, mk));
        bp.TryAdd(new Vector3Int(0, 1, -3), new BlockDef(BlockType.Shield, lo));
        bp.TryAdd(new Vector3Int(0, -1, -1), new BlockDef(BlockType.Reactor, lo));
        if (ardent) bp.TryAdd(new Vector3Int(0, -1, 2), new BlockDef(BlockType.Reactor, lo));
        // Jets, so it can bring the battery to bear — slowly.
        bp.TryAdd(new Vector3Int(0, -1, 4),  new BlockDef(BlockType.Steering, mk));
        bp.TryAdd(new Vector3Int(0, -1, -3), new BlockDef(BlockType.Steering, mk));
        bp.TryAdd(new Vector3Int(0, 1, 4),   new BlockDef(BlockType.Steering, lo));
        bp.TryAdd(new Vector3Int(0, 1, -4),  new BlockDef(BlockType.Steering, lo));
        return bp;
    }
}

// A thing in the world you can hail. On a ship it rides along; on an empty
// GameObject it is a fixed point (the deck, a shrine, an array).
public class StoryNpc : MonoBehaviour
{
    public static readonly List<StoryNpc> All = new List<StoryNpc>();

    public string who = "";
    public string label => NpcData.DisplayName(who);

    void OnEnable()  { All.Add(this); }
    void OnDisable() { All.Remove(this); }
}
