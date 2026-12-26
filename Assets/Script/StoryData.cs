using UnityEngine;

// The story mode, as data. This file is docs/STORY.md compiled into tables:
// six acts, forty-two missions, every objective and every comms line the
// campaign speaks. Campaign.cs is the runtime that plays it; nothing in here
// knows about GameObjects, so the whole script can be validated in a smoke
// test without entering play mode.
//
// Anchors are resolved by NAME, not by coordinates (see Campaign.Resolve), so
// moving a planet in GameManager.Start never silently breaks a mission:
//   "CARRIER" · "SHATTER FIELD" · "THE SPINDLE" · "THE GRAVEYARD"
//   a planet's name (in space: its globe; inside it: the surface center)
//   "" · the player's own position
//   "GATE" (space) · "RAIL" "TOWN" "GARAGE" "BANK" (a world: its line, its capital)
// Raze brings down a StoryRig; Do is one thing done by hand, each a feature of
// the game met where the story needs it (Acts lists them, Campaign.Doing checks).
// Surface offsets stay inside a quarter of the world's loop so an objective
// marker can never end up across the toroidal seam from the player.

public enum ObjKind { Goto, Kill, Survive, Escort, Land, Scan, Defend, Mine, Retrieve, Raze, Do }

// A decision the player makes by ACTING, never by speaking — Wrench is mute.
// Y and N are the two things you can do with a channel: open it, or not.
// Silence (the timer running out) counts as N, which is in character.
// Each branch sets a flag that later missions read (see Objective.IfFlag and
// the "?FLAG:" / "!FLAG:" line prefixes), so a choice always changes play.
public class Choice
{
    public string prompt;            // what's on the table
    public string yes, no;           // the two actions, as HUD button labels
    public string yesFlag, noFlag;   // set on answer ("" = none)
    public string[] yesLines, noLines; // comms reply per branch
}

// A per-objective adjustment keyed to a flag: "+2 allies if TOLD_FLEET",
// "-4 kills if REFUSED_OPENLY". A leading '!' means "if NOT set".
public class FlagMod
{
    public string flag;
    public int enemies, allies, count;
}

public class Objective
{
    public ObjKind kind;
    public string text;              // the HUD objective line
    public string zone = "SPACE";    // "SPACE", or a planet name for surface work
    public string anchor = "";       // named world anchor the marker hangs off
    public Vector3 offset;           // added to the anchor (surface: from the center)
    public float radius = 300f;      // how close counts as "there"
    public int count;                // Kill / Mine target
    public float time;               // Survive / Defend / Scan seconds
    public int enemies;              // hostiles kept alive while this stage runs
    public int allies;               // friendly NPCs kept alive
    public bool heavyWaves;          // spawn armored gunships instead of fighters
    public string escortName = "";   // Escort: the hull you have to keep alive
    public string boss = "";         // Kill: a capital hull (NpcData.BossBlueprint key) — count is 1
    public int capital = -1;         // the boss is a Warship of this class (0-2), named by `boss`
    public string consort = "";      // the friendly one that trades fire with her and mends the pilot
    public int consortSize;
    public float heading;            // which way both of them point
    public float concord;            // the share of hostiles that are Concord, not Legion
    public string only = "";         // a step for one side of a choice: "FLAG" or "!FLAG"
    public string rig = "";          // a StoryRig that stands at the marker; Raze: what to break
    public string act = "";          // Do: which thing (StoryData.Deeds)
    public string[] lines;           // comms that fire when the stage begins
    public Choice choice;            // asked once the stage's lines have played
    public System.Collections.Generic.List<FlagMod> mods; // choice consequences

    public Objective In(string z) { zone = z; return this; }
    public Objective Boss(string key) { boss = key; count = 1; return this; }
    public Objective Capital(string name, int size, string friend, int friendSize, float facing)
    { boss = name; count = 1; capital = size; consort = friend; consortSize = friendSize; heading = facing; return this; }
    public Objective Concord(float share) { concord = share; return this; }
    public Objective Only(string flag) { only = flag; return this; }
    public Objective Ask(Choice c) { choice = c; return this; }
    public Objective IfFlag(string flag, int dEnemies, int dAllies, int dCount)
    {
        if (mods == null) mods = new System.Collections.Generic.List<FlagMod>();
        mods.Add(new FlagMod { flag = flag, enemies = dEnemies, allies = dAllies, count = dCount });
        return this;
    }
    public Objective With(int live, int friends) { enemies = live; allies = friends; return this; }
    public Objective Rig(string r) { rig = r; return this; }
    public Objective Heavy() { heavyWaves = true; return this; }
    public Objective Near(string a, float x, float y, float z)
    { anchor = a; offset = new Vector3(x, y, z); return this; }
    public Objective Wide(float r) { radius = r; return this; }
    public Objective Says(params string[] l) { lines = l; return this; }
}

public class Mission
{
    public string code;              // "I-3"
    public string title;
    public string brief;             // shown on the mission-select card
    public int minutes;              // design estimate, shown on the card
    public Objective[] objectives;
    public string[] intro;           // comms on launch
    public string[] outro;           // comms on completion
    public Choice endChoice;         // asked after the outro, before the menu
    public int bonusCredits;         // paid on top of the length-based reward
    public bool unlockMk3;           // III-5 retools the line
    public bool requireResonantHull; // IV-4: the Choir wants a shape, not a ship
}

public class Act
{
    public string name;
    public string tagline;
    public Mission[] missions;
}

public static class StoryData
{
    // ── Objective builders ───────────────────────────────────────────────────

    static Objective Kill(string t, int n, int live)
        => new Objective { kind = ObjKind.Kill, text = t, count = n, enemies = live };

    static Objective Mine(string t, int n)
        => new Objective { kind = ObjKind.Mine, text = t, count = n };

    static Objective Survive(string t, float sec, int live)
        => new Objective { kind = ObjKind.Survive, text = t, time = sec, enemies = live };

    static Objective Goto(string t) => new Objective { kind = ObjKind.Goto, text = t };

    static Objective Scan(string t, float sec)
        => new Objective { kind = ObjKind.Scan, text = t, time = sec };

    static Objective Land(string t) => new Objective { kind = ObjKind.Land, text = t };

    static Objective Defend(string t, float sec, int live)
        => new Objective { kind = ObjKind.Defend, text = t, time = sec, enemies = live };

    static Objective Escort(string t, string who)
        => new Objective { kind = ObjKind.Escort, text = t, escortName = who };

    static Objective Retrieve(string t, float sec)
        => new Objective { kind = ObjKind.Retrieve, text = t, time = sec };

    static Objective Raze(string t, int n, string what)
        => new Objective { kind = ObjKind.Raze, text = t, count = n, rig = what };

    static Objective Do(string t, string act)
        => new Objective { kind = ObjKind.Do, text = t, act = act };

    // Everything a Do can ask for. The validator checks the story uses them all.
    public static readonly string[] Deeds = { "MAP", "GATE", "OUT", "WALK", "BIKE", "JET", "BOARD", "TALK", "GARAGE", "ROB", "CUT", "DIG", "FLARE", "GEAR", "DOCK", "POWER", "BRIDGE", "LANDING", "CRAFT" };
    public const int FirstPlate = 2; // riveted steel: iron and nothing else

    static Choice Decide(string prompt, string yes, string yesFlag, string no, string noFlag,
                         string[] yesLines, string[] noLines)
        => new Choice { prompt = prompt, yes = yes, yesFlag = yesFlag, no = no, noFlag = noFlag,
                        yesLines = yesLines, noLines = noLines };

    // Flags a choice can set. Every one is read somewhere later — a flag
    // nothing reads is a choice that changed nothing, and that's the thing
    // players smell fastest.
    public const string ToldFleet     = "TOLD_FLEET";      // II-6: put the vat recording on the fleet channel
    public const string AnsweredNine  = "ANSWERED_NINE";   // III-2: answered 4109 in the clear
    public const string RefusedOpenly = "REFUSED_OPENLY";  // IV-7: told Vyrn no, to his face
    public const string FlewEscort    = "FLEW_ESCORT";     // IV-7: held the sky while they silenced it
    public const string IrethTrusted  = "IRETH_TRUSTED";   // V-6: gave Ireth the bridge
    public const string IrethConfined = "IRETH_CONFINED";  // V-6: kept her in the shipyard
    public const string KeptInstrument = "KEPT_INSTRUMENT"; // VI-6: handed it to the Choir
    public const string BrokeInstrument = "BROKE_INSTRUMENT"; // VI-6: broke it for good

    // How much of what hunts you in a step is the Concord's. VI-3 is Vyrn's own wing.
    public static float ConcordShare(Mission m, Objective o) => o == null ? 0f : o.concord > 0f ? o.concord : m.code == "VI-3" ? 1f : 0f;

    // The two endings, as the story menu names them once VI-7 is cleared.
    public static string EndingName(System.Func<string, bool> has)
    {
        if (has(KeptInstrument)) return "THE TUNING FORK — Emberfall will sing again";
        if (has(BrokeInstrument)) return "THE LONG WEATHER — a century, the slow way";
        return "";
    }

    // Shorthand for the worlds, so the data reads like the script does.
    const string Space = "SPACE";
    const string Korrath = "Korrath", Vessa = "Vessa", Titanhold = "Titanhold";
    const string Emberfall = "Emberfall", Lumen = "Lumen Vash", Umbra = "Umbra Vash";

    // ── The campaign ─────────────────────────────────────────────────────────

    public static readonly Act[] Acts =
    {
        new Act
        {
            name = "SALVAGE RIGHTS",
            tagline = "You are a civilian. The war takes your yard and your name.",
            missions = new[]
            {
                new Mission
                {
                    code = "I-1", title = "CUT LINE", minutes = 25,
                    brief = "Six rocks' worth of nickel-iron out at the Shatter Field, " +
                            "then bring the hull home slowly. Mab is watching the pad.",
                    intro = new[]
                    {
                        "MAB|Hull's yours, Wrench. Take it out to the Shatter Field and bring me back six rocks.",
                        "MAB|And balance the engines this time. Last one you built flew like a dropped hammer.",
                    },
                    objectives = new[]
                    {
                        Do("Look at the chart", "MAP")
                            .Says("MAB|Chart first. Know where the rocks are before you're in them."),
                        Goto("Fly out to the Shatter Field").Near("SHATTER FIELD", 0f, 0f, 0f).Wide(650f),
                        Mine("Break up 6 asteroids", 6)
                            .Says("MAB|There. That's money. Five more and we eat this month."),
                        Land("Set down on the carrier's refit pad")
                            .Says("MAB|Deck's clear, bring it in. Under twenty kilometres an hour or you buy the pad."),
                        Do("Make a new plate at the shipyard bench", "CRAFT").Near("CARRIER", 0f, 0f, 0f)
                            .Says("MAB|That dust in your hold is iron. There's a bench in the yard. Put it in and riveted steel comes out.",
                                  "MAB|Make a thing once and you know it for good. Everything out there is good for something, Wrench. Bring me one of each."),
                    },
                    outro = new[] { "MAB|Clean run. Don't let it go to your head." },
                },
                new Mission
                {
                    code = "I-2", title = "THE GRAVEYARD SHIFT", minutes = 30,
                    brief = "The Guild sold you cutting rights on a dead dreadnought. " +
                            "Get close enough to read its spine.",
                    intro = new[]
                    {
                        "MAB|There's a dreadnought out in the Graveyard that's been dead longer than you've been alive.",
                        "MAB|Fly out, read its spine, tell me if there's a data core still warm in there.",
                    },
                    objectives = new[]
                    {
                        Goto("Reach The Graveyard").Near("THE GRAVEYARD", 0f, 0f, 0f).Wide(800f),
                        Scan("Hold position and read the capital wreck", 12f)
                            .Near("THE GRAVEYARD", 0f, 0f, 0f).Wide(320f),
                        Land("Bring the core home to the carrier"),
                    },
                    outro = new[]
                    {
                        "MAB|That's warm. That's very warm.",
                        "MAB|That core has been powered for four years in a ship with no crew.",
                    },
                },
                new Mission
                {
                    code = "I-3", title = "BEACON DISCIPLINE", minutes = 25,
                    brief = "The wreck's beacon isn't a distress call. It's a position " +
                            "report — yours — every ninety seconds, for four years.",
                    intro = new[]
                    {
                        "MAB|I pulled the beacon log. It isn't transmitting a distress pattern.",
                        "MAB|It's transmitting a position. Ours. Every ninety seconds. For four years.",
                    },
                    objectives = new[]
                    {
                        Survive("Survive the response", 180f, 3)
                            .Near("THE GRAVEYARD", 0f, 0f, 0f)
                            .Says("MAB|Company. Foundry colours, no markings, no hail.",
                                  "MAB|Fight in the rocks. Let the rocks do the work.",
                                  "MAB|Your guns will swing onto whatever's near your nose. Hate it, and K turns it off.",
                                  "MAB|And there's a shield on that hull now. Thin. Stop getting hit for a few seconds and it comes back."),
                        Kill("Clear the remaining hostiles", 5, 3),
                    },
                    outro = new[]
                    {
                        "MAB|They weren't here for salvage.",
                        "MAB|They were here for whoever finally came to read that core.",
                    },
                },
                new Mission
                {
                    code = "I-4", title = "SALVOR'S RIGHTS", minutes = 30,
                    brief = "Everything you own is on the tug Patience. She has no guns " +
                            "and the manoeuvrability of a church.",
                    intro = new[]
                    {
                        "MAB|Tug's loaded. Everything we own that isn't welded down is on the Patience.",
                        "MAB|So you're the escort. Anything comes at her, you be somewhere else than where I am.",
                    },
                    objectives = new[]
                    {
                        // The tug loads at the yard: without this leg the escort
                        // would spawn already inside its destination radius.
                        Goto("Meet the Patience at The Graveyard")
                            .Near("THE GRAVEYARD", 0f, 0f, 0f).Wide(800f),
                        Escort("Escort the Patience to the carrier", "Patience")
                            .Near("CARRIER", 0f, 40f, 0f).With(3, 0).Wide(260f)
                            .Says("MAB|Two contacts closing from the belt line. Work."),
                    },
                    outro = new[]
                    {
                        "MAB|She's docked. Nothing lost.",
                        "MAB|You're better at this than at welding, and I've seen your welds.",
                    },
                },
                new Mission
                {
                    code = "I-5", title = "KORRATH RUN", minutes = 30,
                    brief = "One person in the Reach will look at that core: a Choir " +
                            "listener, on Korrath, in the weather.",
                    intro = new[]
                    {
                        "MAB|The core's encrypted in something the Guild's never seen. I found one person willing to look.",
                        "MAB|Fly into Korrath's cloud shell and it'll put you on the surface. Watch your altitude.",
                    },
                    objectives = new[]
                    {
                        Goto("Fly into Korrath's cloud shell").Near(Korrath, 0f, 0f, 0f).Wide(2100f),
                        Do("Try the landing gear", "LANDING").In(Korrath)
                            .Says("MAB|Gear's down. It'll hold you up with the engines off, and it'll catch you if you drop.",
                                  "MAB|Fold it when you want to go fast. Put it back before you want to stop."),
                        Goto("Find the listening array").In(Korrath).Near(Korrath, 700f, 60f, -500f).Wide(320f).Rig("HARP")
                            .Says("MAB|Feel that? That's weight. Down there, if you stop flying, you land."),
                        Do("Set down by the array and step out", "OUT").In(Korrath).Near(Korrath, 700f, 60f, -500f)
                            .Says("ASH|You brought it inside the cloud deck. Do you know what that sounds like from the ground?",
                                  "ASH|Like a hammer in a chapel. Set it down. Walk the rest."),
                        Do("Carry the core to the array on foot", "WALK")
                            .In(Korrath).Near(Korrath, 700f, 60f, -500f).Wide(16f).Rig("HARP")
                            .Says("MAB|You've got legs, Wrench. I've seen them. Use them."),
                        Do("Walk back and climb aboard", "BOARD").In(Korrath)
                            .Says("ASH|I'm Seven-of-Ash. Ash is fine. It's warm. Why is it warm?"),
                    },
                    outro = new[]
                    {
                        "ASH|Go carefully. I'll have something for you by morning.",
                        "MAB|People down there pay for odd jobs, by the way. When you're between mine.",
                    },
                },
                new Mission
                {
                    code = "I-6", title = "THE LISTENER", minutes = 30,
                    brief = "The core is a flight recorder. It recorded a world going " +
                            "quiet. Keep the array alive long enough to finish reading it.",
                    intro = new[]
                    {
                        "ASH|The core is a flight recorder. It recorded Emberfall going quiet, from forty kilometres up.",
                        "ASH|Nine minutes long, and at the end of it there is nothing to hear at all.",
                    },
                    objectives = new[]
                    {
                        Defend("Hold station over the array", 180f, 3)
                            .In(Korrath).Near(Korrath, 700f, 60f, -500f).Wide(420f).Rig("HARP")
                            .Says("ASH|They followed the core. Keep them off the array — it's a harp, not a gun."),
                        Raze("Knock down the raiders' jamming masts", 3, "JAMMER")
                            .In(Korrath).Near(Korrath, 250f, 60f, -850f).With(2, 0)
                            .Says("ASH|They have put up masts. Three. They are shouting over my harp.",
                                  "MAB|Then take them down. Things fall over if you shoot them enough, Wrench. It's most of what I know."),
                        Kill("Finish the raiders", 6, 3).In(Korrath),
                    },
                    outro = new[]
                    {
                        "ASH|The recording exists in three places now, whatever happens to me.",
                        "ASH|And Wrench — that hull of yours rang. Badly, but it rang. Remember someone told you that.",
                    },
                },
                new Mission
                {
                    code = "I-7", title = "CONSCRIPTION NOTICE", minutes = 35,
                    brief = "There is a Concord carrier sitting on your berth and a " +
                            "commander on your deck reading Mab a requisition order.",
                    intro = new[]
                    {
                        "MAB|Wrench. Get back to the boat. Now. The Concord's here. Not asking.",
                        "VYRN|Salvager, Commander Hale Vyrn, Concord carrier Ardent. Eight Foundry raiders in your sky and one of you.",
                    },
                    objectives = new[]
                    {
                        Kill("Clear the raiders over Korrath", 8, 4).In(Korrath)
                            .Says("VYRN|Clear them and we'll talk about what I'm taking.",
                                  "VYRN|Yes. Taking. I'd rather lie to you after you've landed."),
                        Do("Get patched up at the town garage", "GARAGE").In(Korrath).Near("GARAGE", 0f, 0f, 0f)
                            .Says("MAB|He can wait. There's a garage in town and they mend hulls for nothing. Go and be mended.",
                                  "MAB|They'll sell you a better shield too, if you're flush."),
                        Do("Back aboard", "BOARD").In(Korrath),
                        Goto("Climb out to open space").Near(Korrath, 0f, 0f, 0f).Wide(3000f),
                        Land("Land on the Ardent's deck"),
                    },
                    outro = new[]
                    {
                        "VYRN|Your yard is nationalised, your hull is Concord property, and you are a Concord pilot.",
                        "MAB|Say nothing, Wrench. There's nothing to say to a man holding your ship.",
                        "VYRN|Welcome to the war. I'm sorry it's the only thing I have to offer.",
                    },
                },
            },
        },

        new Act
        {
            name = "THE ARDENT",
            tagline = "You are a Concord pilot. You learn the fleet, and find the vats.",
            missions = new[]
            {
                new Mission
                {
                    code = "II-1", title = "DECK OFFICER", minutes = 25,
                    brief = "Deckmaster Bode has three rules and has just added a fourth.",
                    intro = new[]
                    {
                        "BODE|Deckmaster Bode. Three rules: under twenty kilometres an hour, nose to the chevrons, and when I say abort you abort.",
                        "BODE|Refit pad's the lit one. Put it down and I'll tell you what your ship is allowed to be.",
                    },
                    objectives = new[]
                    {
                        Land("Land on the refit pad"),
                        Kill("Destroy 5 target drones", 5, 2)
                            .Says("BODE|Five drones off the bow. And pilot — you build your own hull here. Make something that doesn't embarrass me."),
                        Do("Drop a set of flares", "FLARE")
                            .Says("BODE|Now flares. One day a red light comes on and something's behind you that doesn't miss.",
                                  "BODE|Drop them early, or turn hard across it late. Do neither and I'll be hosing out your cockpit."),
                        Land("Recover to the deck"),
                    },
                    outro = new[] { "BODE|Better. You'll do." },
                },
                new Mission
                {
                    code = "II-2", title = "WOLFPACK", minutes = 30,
                    brief = "First fleet action. You fly with two of Vyrn's, and they " +
                            "are better than you, and they will say so.",
                    intro = new[]
                    {
                        "VYRN|You'll fly with two of mine. They're better than you and they'll say so.",
                        "VYRN|Foundry pushes in packs and they don't break off. You'll never see one run. Note that.",
                    },
                    objectives = new[]
                    {
                        Kill("Destroy 12 hostiles with the wing", 12, 4).With(4, 2)
                            .Says("MAB|Your starboard engine's running eleven percent hot. Fly like you've got one less than you've got."),
                    },
                    outro = new[] { "VYRN|Acceptable. Rearm and stay near the deck." },
                },
                new Mission
                {
                    code = "II-3", title = "THE SPINDLE AMBUSH", minutes = 30,
                    brief = "The Foundry uses the Spindle as a shot trap. Rocks kill " +
                            "more Concord pilots than guns do. So take the trap. Fit a " +
                            "web or a tether first, if you have one.",
                    intro = new[]
                    {
                        "VYRN|They're using the Spindle as a shot trap. Rocks kill more of my pilots than guns do.",
                        "VYRN|So we take the trap. In close, where their numbers become a collision risk.",
                    },
                    objectives = new[]
                    {
                        Goto("Enter The Spindle").Near("THE SPINDLE", 0f, 0f, 0f).Wide(600f),
                        Do("Try a ship tool on the rocks", "GEAR")
                            .Says("MAB|I put tools on the parts list. Beam, web, tether, pulse. Grab a rock and throw it, if you want to know what I was thinking.",
                                  "MAB|If you left the yard without one, that's a lesson too. Fly on."),
                        Kill("Destroy 10 hostiles inside the cluster", 10, 4).With(4, 1),
                    },
                    outro = new[] { "MAB|Sixteen hulls in those rocks now and eleven of them were theirs. I counted." },
                },
                new Mission
                {
                    code = "II-4", title = "COLD YARD", minutes = 30,
                    brief = "Vessa builds the Concord's hulls. Vessa's output is down " +
                            "forty percent and nobody can say why.",
                    intro = new[]
                    {
                        "BODE|Vessa's output is down forty percent, so you're going to go and look with your own eyes.",
                        "BODE|Snow storm all the way down. Fly on instruments and don't trust the horizon.",
                    },
                    objectives = new[]
                    {
                        Do("Take the jump gate off the bow to Vessa", "GATE").Near("GATE", 0f, 0f, 0f)
                            .Says("BODE|Violet ring off the bow. Fly into it, tell it Vessa. Beats an hour of looking at nothing."),
                        Goto("Descend into Vessa").Near(Vessa, 0f, 0f, 0f).Wide(975f),
                        Do("Ask someone in town what they've heard", "TALK").In(Vessa).Near("TOWN", 0f, 0f, 0f)
                            .Says("BODE|Yard managers lie to me. Get out and talk to somebody who carries things for a living."),
                        Do("Back aboard", "BOARD").In(Vessa)
                            .Says("MAB|Knocking, under the lake, at night. That's what they're all saying. Go and look."),
                        Scan("Read the cut under the frozen lake", 12f)
                            .In(Vessa).Near(Vessa, -500f, 50f, 600f).Wide(300f)
                            .Says("MAB|That's not subsidence. That's a cut. Somebody's been under the ice with charges."),
                        Kill("Destroy 8 saboteurs", 8, 4).In(Vessa)
                            .Says("MAB|They're under you, using the storm. Get low."),
                    },
                    outro = new[] { "BODE|Forty percent explained. I hate being right about sabotage." },
                },
                new Mission
                {
                    code = "II-5", title = "ICE RUN", minutes = 30,
                    brief = "Ore hauler Grindstone, full load, no escort until you.",
                    intro = new[]
                    {
                        "BODE|Get the Grindstone out of the storm belt.",
                        "MAB|Slow, fat and loud. Reminds me of the Patience. Try to keep this one too.",
                    },
                    objectives = new[]
                    {
                        Goto("Descend into Vessa").Near(Vessa, 0f, 0f, 0f).Wide(975f),
                        Do("Set down and step out", "OUT").In(Vessa).Near(Vessa, 250f, 60f, 250f)
                            .Says("GRINDSTONE|Our beacon's iced over. Somebody has to go and kick it. There's no room to land by it."),
                        Do("Ride the speeder out to the beacon", "BIKE").In(Vessa).Near(Vessa, 550f, 60f, 550f).Wide(30f).Rig("SPIRE")
                            .Says("MAB|There's a speeder folded in your hold. I built it. It pulls left."),
                        Do("Call the ship and climb aboard", "BOARD").In(Vessa)
                            .Says("GRINDSTONE|Beacon's lit. We see it. Coming to you, pilot."),
                        Escort("Escort the Grindstone clear of the storm belt", "Grindstone")
                            .In(Vessa).Near(Vessa, 800f, 250f, 800f).With(3, 1).Wide(280f),
                        Survive("Cover her climb", 180f, 3).In(Vessa),
                    },
                    outro = new[] { "BODE|Hauler's away. Good." },
                },
                new Mission
                {
                    code = "II-6", title = "SERIAL NUMBERS", minutes = 30,
                    brief = "A Foundry flight went down intact enough to read. Vyrn wants " +
                            "you to go and read it.",
                    intro = new[] { "VYRN|A Foundry flight went down intact enough to read. Go and read it." },
                    objectives = new[]
                    {
                        Kill("Bring down 6 hostiles", 6, 4).With(4, 1),
                        Scan("Read the wreckage", 14f).Wide(280f),
                    },
                    outro = new[]
                    {
                        "VYRN|…Pilot. Say nothing on an open channel. Come home.",
                        "MAB|I'll say it since he won't. There were bodies in those cockpits and they were the same body.",
                        "MAB|Twelve of them. Same face, same hands, different wear on the gloves. They're growing pilots.",
                    },
                    // The first hinge. Vyrn asked for silence; the recording
                    // is sitting in your hull. Telling the fleet buys you
                    // pilots in III-2 and costs you Vyrn's ease.
                    endChoice = Decide(
                        "The wreck recording is in your hull. Vyrn wants it kept off the fleet channel.",
                        "Put it on the fleet channel", ToldFleet,
                        "Keep Vyrn's silence", "",
                        new[]
                        {
                            "VYRN|…That's every cockpit in the fleet, pilot. Every one of them just heard what we're fighting.",
                            "VYRN|I'd have court-martialled anyone else. I'm going to need you too badly.",
                            "MAB|Four pilots have asked to fly with you by name. I said you'd think about it.",
                        },
                        new[]
                        {
                            "VYRN|Thank you. I know what it costs to leave a thing like that alone.",
                            "MAB|He'll remember you kept it. Whether that's good depends on who he turns into.",
                        }),
                },
                new Mission
                {
                    code = "II-7", title = "RING OF GOLD", minutes = 35,
                    brief = "The Ninth Foundry sits behind four hundred kilometres of " +
                            "spinning gold. A fleet can't get in. One pilot can.",
                    intro = new[]
                    {
                        "VYRN|Titanhold. We can't get a fleet in. We can get one pilot in.",
                        "VYRN|Cross the band fast, plant the post, cross back out. Longer than a few seconds inside the ring and you come home in pieces.",
                    },
                    objectives = new[]
                    {
                        Goto("Cross Titanhold's ring and plant the post")
                            .Near(Titanhold, 0f, 0f, 9000f).Wide(700f)
                            .Says("BODE|You're in the band. Ship's shedding blocks. Go, go, go."),
                        Survive("Hold while the post calibrates", 120f, 4),
                        Goto("Withdraw to the carrier").Near("CARRIER", 0f, 0f, 0f).Wide(900f),
                    },
                    outro = new[]
                    {
                        "VYRN|Post is live. We can hear the Foundry now.",
                        "VYRN|What we're hearing is a production schedule. Hulls and crews on the same line, same lead time.",
                        "VYRN|They're not recruiting and they're not going to stop. Get some sleep.",
                    },
                },
            },
        },

        new Act
        {
            name = "THE VAT LEGION",
            tagline = "Industrial war. You steal the future.",
            missions = new[]
            {
                new Mission
                {
                    code = "III-1", title = "FOUNDRY LIGHT", minutes = 30,
                    brief = "Under the ring, in the storm, the Foundry runs its surface " +
                            "line. The dust is the only reason a strike is possible.",
                    intro = new[]
                    {
                        "VYRN|The dust is the only reason a strike is possible. They can't see you either.",
                        "BODE|Sand'll scour your emitters. Come back with something to fix and I'll fix it.",
                    },
                    objectives = new[]
                    {
                        Goto("Descend into Titanhold").Near(Titanhold, 0f, 0f, 0f).Wide(5250f),
                        Do("Cut the supply railway", "CUT").In(Titanhold).Near("RAIL", 0f, 0f, 0f)
                            .Says("VYRN|Everything they build goes out by rail. Drop a pylon and the span goes with it.",
                                  "MAB|I've loaded you breaching rounds. Any gun you've got will do it.",
                                  "BODE|And they carry missiles down here. You'll hear the lock. Flares, then turn."),
                        Raze("Burn the fuel depot", 5, "DEPOT").In(Titanhold).Near(Titanhold, 650f, 60f, 650f).With(3, 1)
                            .Says("BODE|Five tanks. Don't be close to the fifth."),
                        Kill("Destroy 10 supply hulls", 10, 4).In(Titanhold).With(4, 1),
                    },
                    outro = new[] { "BODE|Line's down for a week. That's a week of hulls they don't have." },
                },
                new Mission
                {
                    code = "III-2", title = "BATCH 41", minutes = 30,
                    brief = "Korrath is the breadbasket. If Korrath burns, the Reach " +
                            "starves by winter. They have sent a full batch.",
                    intro = new[]
                    {
                        "VYRN|If Korrath burns, the Reach starves by winter. This is the one we do not lose.",
                        "VYRN|Fourteen hulls, one batch number. Batch 41. They will not break off. It's what they're for.",
                    },
                    objectives = new[]
                    {
                        Survive("Hold Korrath orbit", 240f, 5).Near(Korrath, 0f, 2600f, 0f).With(5, 2)
                            .IfFlag(ToldFleet, 0, 2, 0)
                            .Says("?TOLD_FLEET:VYRN|The four who asked for you are on your wing. They heard the recording. They know what they're shooting."),
                        Kill("Destroy the batch", 14, 5).With(5, 2)
                            .IfFlag(ToldFleet, 0, 2, 0)
                            .Says("MAB|One of them's broadcasting in the clear. Just a number, over and over. Four-one-zero-nine.",
                                  "MAB|I don't think he's calling for help. I think that's all he's got to say.")
                            // Second hinge. Nothing changes in this fight —
                            // he keeps shooting. It changes who shows up in V-1.
                            .Ask(Decide(
                                "Legion-4109 is broadcasting his number in the clear, on a channel you can open.",
                                "Open the channel and answer him", AnsweredNine,
                                "Stay dark", "",
                                new[]
                                {
                                    "MAB|…He stopped counting.",
                                    "MAB|He's still shooting at us. But he stopped counting.",
                                },
                                new[] { "MAB|Right. Dark. He'll run out of numbers eventually." })),
                    },
                    outro = new[] { "VYRN|Korrath holds. Fourteen for nine of mine. I'm told that's good." },
                },
                new Mission
                {
                    code = "III-3", title = "THE QUIET CONTRACT", minutes = 30,
                    brief = "Ash wants you to fly low over Emberfall's ash and listen — " +
                            "not with instruments. With the hull.",
                    intro = new[]
                    {
                        "ASH|Go to Emberfall. Fly low over the ash and listen. Not with instruments. With the hull.",
                        "ASH|If your ship rings anywhere down there, I'm wrong about everything and we can all go home.",
                    },
                    objectives = new[]
                    {
                        Goto("Descend into Emberfall").Near(Emberfall, 0f, 0f, 0f).Wide(1500f),
                        Scan("Listen at the first ash site", 10f)
                            .In(Emberfall).Near(Emberfall, -600f, 60f, 400f).Wide(280f),
                        Scan("Listen at the second ash site", 10f)
                            .In(Emberfall).Near(Emberfall, 500f, 60f, 700f).Wide(280f),
                        Scan("Listen at the third ash site", 10f)
                            .In(Emberfall).Near(Emberfall, 300f, 60f, -800f).Wide(280f)
                            .With(2, 0),
                        Survive("Get clear of the ash belt", 180f, 3).In(Emberfall),
                    },
                    outro = new[]
                    {
                        "ASH|Nothing. Three sites, not one harmonic.",
                        "ASH|Burned worlds still sing. Emberfall used to have a voice and now there is a hole where it was.",
                        "ASH|Holes do not occur naturally. Somebody played this world until it stopped.",
                    },
                },
                new Mission
                {
                    code = "III-4", title = "ASHFALL", minutes = 30,
                    brief = "A listener wouldn't leave. Four years in a shrine with an " +
                            "oxygen plant and a harp. Go and get him.",
                    intro = new[]
                    {
                        "ASH|Sixth of Cinder wouldn't leave. Four years down there with an oxygen plant and a harp.",
                        "ASH|I'm flying in with you. Don't argue, my hull is worse than yours and I'm going anyway.",
                    },
                    objectives = new[]
                    {
                        Goto("Descend into Emberfall").Near(Emberfall, 0f, 0f, 0f).Wide(1500f),
                        Goto("Reach the last shrine").In(Emberfall).Near(Emberfall, -800f, 60f, -550f).Wide(300f).Rig("SHRINE"),
                        Do("Land, step out and try the jetpack", "JET").In(Emberfall).Near(Emberfall, -800f, 60f, -550f)
                            .Says("ASH|The ground here burns through boots. There's a pack on your suit. Go over it, not across it."),
                        Do("Go into the shrine and find him", "WALK")
                            .In(Emberfall).Near(Emberfall, -800f, 60f, -550f).Wide(14f).Rig("SHRINE"),
                        Do("Bring him back to the ship", "BOARD").In(Emberfall)
                            .Says("ASH|He's been transcribing the silence. Four years of notation and every page is empty staves, dated."),
                        Escort("Escort Ash above the cloud top", "Ash")
                            .In(Emberfall).Near(Emberfall, 0f, 700f, 0f).With(3, 0).Wide(300f)
                            .Says("ASH|Get us up. Both of us. Please."),
                    },
                    outro = new[] { "ASH|He's aboard. He hasn't spoken. I don't think he expected to be found." },
                },
                new Mission
                {
                    code = "III-5", title = "THE COIL YARDS", minutes = 35,
                    brief = "The Foundry ships third-generation drive coils on unarmoured " +
                            "pallets. Mab has had an idea, and it is a theft.",
                    unlockMk3 = true,
                    intro = new[]
                    {
                        "MAB|My turn to have an idea, and it's a theft.",
                        "MAB|Third-generation coils, Wrench. The stuff they put in the hulls that keep beating us.",
                        "MAB|You take the escorts off, I'll cut the pallet loose, and tonight I retool our whole line.",
                    },
                    objectives = new[]
                    {
                        Goto("Intercept the convoy off Titanhold").Near(Titanhold, -6000f, 400f, -4000f).Wide(700f),
                        Kill("Destroy 8 escorts", 8, 4).Heavy().With(4, 1),
                        Retrieve("Cut the coil pallet loose", 10f)
                            .Near(Titanhold, -6000f, 400f, -4000f).Wide(300f)
                            .Says("MAB|Got it — Bode, clear me a bay, I'm going to be unbearable for about six hours."),
                        Land("Bring the coils home"),
                    },
                    outro = new[]
                    {
                        "MAB|Listen carefully, because this is the good part. Mark three isn't a bigger number. It's different hardware.",
                        "MAB|Third-gen engines have blink coils — jump the hull seventy metres forward, instantly, out of a gun line.",
                        "MAB|Third-gen jets have a crossed gyro: flip the nose one-eighty and keep every bit of your velocity.",
                        "MAB|Third-gen guns hold a charge — sit on the trigger and throw one bolt worth three.",
                        "MAB|Third-gen plate detonates when it breaks, and takes whoever broke it with it.",
                        "MAB|It's all in the shipyard now. Go build something frightening.",
                    },
                },
                new Mission
                {
                    code = "III-6", title = "BLINK TRIALS", minutes = 25,
                    brief = "Nobody flies new hardware into a war without breaking it in " +
                            "on Bode's range first. That's rule four.",
                    intro = new[]
                    {
                        "BODE|Nobody flies new hardware into a war without breaking it in on my range. That's rule four.",
                        "BODE|Blink the gaps instead of turning into them. And pilot: a blink puts you where your nose was pointing.",
                        "BODE|Point it somewhere survivable.",
                    },
                    objectives = new[]
                    {
                        Goto("Fly the first gate").Near("SHATTER FIELD", 300f, 100f, -300f).Wide(220f),
                        Goto("Fly the second gate").Near("SHATTER FIELD", -350f, -80f, 250f).Wide(220f),
                        Goto("Fly the third gate").Near("SHATTER FIELD", 200f, 180f, 400f).Wide(220f),
                        Kill("Destroy 8 drones", 8, 3).With(3, 0),
                    },
                    outro = new[] { "BODE|Huh. You're going to live longer than I thought." },
                },
                new Mission
                {
                    code = "III-7", title = "NINTH FOUNDRY", minutes = 40,
                    brief = "Everything the Concord has, one hole in the band, one pass. " +
                            "Admiral Kast is on an open channel and he is not worried.",
                    intro = new[]
                    {
                        "VYRN|Everything we have, one hole in the band, one pass.",
                        "KAST|Concord hulls in my ring. Admiral Domine Kast. You have brought forty ships to a factory, which is a category error.",
                        "KAST|I will replace every unit you destroy inside a fortnight. Can you say the same about your pilots?",
                    },
                    objectives = new[]
                    {
                        Goto("Cross the ring").Near(Titanhold, 0f, 0f, 9000f).Wide(700f),
                        Kill("Break the ring guard", 12, 5).Heavy().With(5, 3),
                        Kill("Break the ring cruiser", 1, 2).Near(Titanhold, 1500f, 700f, 9600f)
                            .Capital("TITHE", 1, "STEADFAST", 0, 0f).With(2, 2)
                            .Says("VYRN|That cruiser holds the hole shut. Steadfast is alongside her and losing. Two generators first, then her back opens up.",
                                  "VYRN|You take hits, tuck in under Steadfast. Her crews will patch you. Go."),
                        Goto("Descend to the installation").Near(Titanhold, 0f, 0f, 0f).Wide(5250f),
                        // The installation is one hull: a surface battery you
                        // take apart subsystem by subsystem under its guard.
                        Kill("Destroy the Foundry battery", 1, 4).In(Titanhold).Boss("FOUNDRY").Heavy().With(4, 2)
                            .Says("BODE|That's not a gun line, that's a ship that forgot to leave. Engines first, then the plate, then the battery."),
                        Raze("Bring down the Foundry's stacks", 4, "STACKS").In(Titanhold).Near(Titanhold, 0f, 60f, 850f).With(4, 2)
                            .Says("VYRN|The guns are out. Now the furnaces. Four stacks. Put them on the ground."),
                    },
                    bonusCredits = 400,
                    outro = new[]
                    {
                        "VYRN|Installation's gone. Nineteen of ours didn't come back.",
                        "VYRN|And he's right, that's the thing. He's right. We can't out-build them.",
                        "VYRN|So the Concord is going to stop trying and start looking for something else. Remember I told you it made me sick.",
                    },
                },
            },
        },

        new Act
        {
            name = "THE HOLLOW CHOIR",
            tagline = "Mysticism. You build a hull that sings, then you are given an order.",
            missions = new[]
            {
                new Mission
                {
                    code = "IV-1", title = "A SOUND LIKE WEATHER", minutes = 30,
                    brief = "Lumen Vash. When you hit the cloud band your hull will stop " +
                            "falling. Don't fight it — fighting it is how the Choir loses pilots.",
                    intro = new[]
                    {
                        "ASH|There's one world the Choir still has, and I'm going to break every oath I have and take you into it.",
                        "ASH|Lumen Vash. When you hit the band, your hull will stop falling. Don't fight it.",
                    },
                    objectives = new[]
                    {
                        Goto("Reach Lumen Vash").Near(Lumen, 0f, 0f, 0f).Wide(1350f),
                        Goto("Descend through the aurora band").In(Lumen).Near(Lumen, 0f, 200f, 0f).Wide(500f)
                            .Says("ASH|Below the deck it pulls you down like any honest planet. Inside the deck it pushes you up.",
                                  "ASH|Four hundred years of instruments and the best paper on it is titled 'Observations'."),
                    },
                    outro = new[] { "ASH|That is what the sacred actually looks like: a thing that is definitely happening and nobody can tell you why." },
                },
                new Mission
                {
                    code = "IV-2", title = "THE SINGING FLOOR", minutes = 30,
                    brief = "Four resonance nodes, in order, slowly. You are not " +
                            "collecting data — the floor is reading your ship.",
                    intro = new[]
                    {
                        "ORRIN|I am Orrin Kell, First Voice. You are the salvager with the loud hull.",
                        "ORRIN|Fly my floor. Four nodes, in order. Slowly. The floor is reading your ship.",
                    },
                    objectives = new[]
                    {
                        Goto("Descend into Lumen Vash").Near(Lumen, 0f, 0f, 0f).Wide(1350f),
                        Scan("Sound the first node", 9f).In(Lumen).Near(Lumen, 600f, 70f, 500f).Wide(240f),
                        Scan("Sound the second node", 9f).In(Lumen).Near(Lumen, -700f, 70f, 400f).Wide(240f),
                        Scan("Sound the third node", 9f).In(Lumen).Near(Lumen, -500f, 70f, -650f).Wide(240f),
                        Scan("Sound the fourth node", 9f).In(Lumen).Near(Lumen, 750f, 70f, -550f).Wide(240f),
                        Do("Land, and stand on the floor yourself", "OUT").In(Lumen).Near(Lumen, 750f, 70f, -550f)
                            .Says("ORRIN|Now without the ship. Put your feet on it. It will not mind the boots."),
                    },
                    outro = new[]
                    {
                        "ORRIN|Your hull is honest. Badly balanced, thrust off the mass line, and honest.",
                        "ORRIN|The floor heard a shipwright, not a soldier. Good. A soldier would be no use to me at all.",
                    },
                },
                new Mission
                {
                    code = "IV-3", title = "WHAT THE CHOIR WANTS", minutes = 30,
                    brief = "There are Concord ships in Orrin's sky, carrying survey " +
                            "instruments he helped design forty years ago.",
                    intro = new[]
                    {
                        "ORRIN|There are Concord inspectors in my sky, carrying instruments I helped design forty years ago for a peaceful purpose.",
                        "ORRIN|They are measuring my world's fundamental. There is one reason to measure a fundamental you do not intend to play.",
                        "ASH|Your own fleet. I know. Decide fast.",
                    },
                    objectives = new[]
                    {
                        Goto("Descend into Lumen Vash").Near(Lumen, 0f, 0f, 0f).Wide(1350f),
                        Defend("Hold the sky over the tuning array", 240f, 4)
                            .In(Lumen).Near(Lumen, 0f, 120f, 0f).Wide(600f).With(4, 1),
                    },
                    outro = new[] { "VYRN|Pilot, I'm going to log that as a navigation error and you're going to let me. Once." },
                },
                new Mission
                {
                    code = "IV-4", title = "THE SHAPE OF A SHIP", minutes = 30,
                    brief = "Orrin needs a hull built to a shape: three pieces of " +
                            "third-generation hardware, and the thrust line ON the mass line.",
                    requireResonantHull = true,
                    intro = new[]
                    {
                        "ORRIN|Now I ask for the thing I cannot do. I need a hull built to a shape.",
                        "ORRIN|Third-generation hardware, at least three pieces. Thrust centroid on the mass line — on it, not near it.",
                        "MAB|He's describing a ship that flies straight, which is what I've been telling you to build since you were nineteen.",
                    },
                    objectives = new[]
                    {
                        Goto("Descend into Lumen Vash").Near(Lumen, 0f, 0f, 0f).Wide(1350f),
                        Scan("Fly the resonance run", 16f).In(Lumen).Near(Lumen, 0f, 90f, 800f).Wide(320f)
                            .Says("ORRIN|Listen — that's the world answering a shape. Not you. Never you.",
                                  "ORRIN|This is not a gift for the worthy. It is an interface, and you have finally built a plug that fits it."),
                        Survive("Hold the resonance", 180f, 3).In(Lumen),
                    },
                    outro = new[] { "ORRIN|It is done. Whatever else happens, a hull in this Reach has rung true once." },
                },
                new Mission
                {
                    code = "IV-5", title = "VEL TIDE", minutes = 30,
                    brief = "When the fundamental peaks, the band stops being polite " +
                            "about which way is up. Stay under the deck or above it.",
                    intro = new[]
                    {
                        "ORRIN|Tide's coming. When the fundamental peaks, the band stops being polite about which way is up.",
                        "ORRIN|Stay under the deck or above it. In the middle you are a coin in a jar.",
                    },
                    objectives = new[]
                    {
                        Goto("Descend into Lumen Vash").Near(Lumen, 0f, 0f, 0f).Wide(1350f),
                        Survive("Ride out the tide", 240f, 4).In(Lumen).With(4, 1),
                        Goto("Climb above the band").Near(Lumen, 0f, 0f, 0f).Wide(3000f),
                    },
                    outro = new[] { "ORRIN|You are still in one piece, which the tide does not guarantee." },
                },
                new Mission
                {
                    code = "IV-6", title = "THE SECOND VOICE", minutes = 35,
                    brief = "Lumen Vash has a twin. It has been Quiet since before the " +
                            "Choir had a name, and Orrin has stopped assuming that was natural.",
                    intro = new[]
                    {
                        "ORRIN|Lumen Vash has a twin. Umbra Vash. Same mass, same crust, same fundamental — and Quiet since before the Choir had a name.",
                        "ORRIN|We assumed it was born that way. Since Ash played me Emberfall, I have stopped assuming.",
                    },
                    objectives = new[]
                    {
                        Goto("Cross to Umbra Vash").Near(Umbra, 0f, 0f, 2200f).Wide(900f),
                        Scan("Read the Quiet from orbit", 18f).Near(Umbra, 0f, 0f, 2200f).Wide(600f)
                            .With(3, 0),
                        Goto("Return to Lumen Vash").Near(Lumen, 0f, 0f, 0f).Wide(2000f),
                    },
                    outro = new[]
                    {
                        "ASH|Confirmed. Umbra Vash reads exactly like Emberfall. Identical hole, four hundred years older.",
                        "ORRIN|Then someone did this before. And the Dominion did not invent the Instrument. They found it.",
                    },
                },
                new Mission
                {
                    code = "IV-7", title = "SILENCE DOCTRINE", minutes = 35,
                    brief = "The Concord has authorised a demonstration: silence the " +
                            "Choir's world, once, to show Kast it can be done to his.",
                    intro = new[]
                    {
                        "VYRN|Orders, and I'm going to read them to you myself because you deserve to hear them in a voice you know.",
                        "VYRN|We are going to silence the Choir's world. Once. To show Kast we can do it to his.",
                        "VYRN|You're assigned to the escort. I need you to say yes so that I can stop thinking about it.",
                    },
                    objectives = new[]
                    {
                        // A real order, and a real yes. Fly it and a quarter of
                        // Lumen Vash goes quiet for good, with your name on the
                        // log; the Concord hunts you either way. Refuse, and how
                        // you do it is what Vyrn's wing remembers.
                        Goto("Descend into Lumen Vash").Near(Lumen, 0f, 0f, 0f).Wide(1350f)
                            .Ask(Decide(
                                "The silencing flight is forming up over Lumen Vash. Vyrn needs you on its wing.",
                                "Fly the escort", FlewEscort,
                                "Break off. Not this one.", "",
                                new[]
                                {
                                    "VYRN|…Thank you. I wanted you to say no. I want that on a record somewhere.",
                                    "ASH|Wrench? You're on the wrong side of them. Wrench, you're flying the wrong way.",
                                },
                                new[]
                                {
                                    "MAB|That's not the heading they gave you. Good.",
                                })),

                        // ── Flew it ──
                        Defend("Hold the sky while the Instrument plays", 75f, 4).In(Lumen)
                            .Near(Lumen, 0f, 170f, 0f).Wide(650f).With(4, 3).Only(FlewEscort)
                            .Says("KAST|You have built one of mine. I should like it back, Commander.",
                                  "ORRIN|Shipwright. I can hear your engine from the floor. Everyone down here knows whose it is."),
                        Survive("Listen", 30f, 0).In(Lumen).With(0, 1).Only(FlewEscort)
                            .Says("ORRIN|…The south floor has stopped.",
                                  "VYRN|Cut it. That's enough. All stations, cut it, I can hear it from here. CUT IT."),

                        // ── Refused ──
                        Goto("Get between them and the Choir").In(Lumen).Near(Lumen, 900f, 170f, -700f).Wide(420f).Only("!" + FlewEscort)
                            .Ask(Decide(
                                "Vyrn is calling you back to the escort. He can see you turning.",
                                "Tell him no, on his own channel", RefusedOpenly,
                                "Say nothing. Go dark.", "",
                                new[]
                                {
                                    "VYRN|…No. Right. No.",
                                    "VYRN|Then I'm going to do my job, pilot, and I'd like you to be very good at yours.",
                                    "MAB|He heard you. Whatever happens next, he heard you say it.",
                                },
                                new[]
                                {
                                    "VYRN|Nothing? …Fine. I'll take nothing. Nothing means yes on a warship.",
                                    "MAB|You're going to break his heart from the inside. I'd have done the same. Doesn't make it kind.",
                                })),
                        Kill("Break the silencing flight", 10, 5).In(Lumen).Heavy().With(5, 1).Concord(1f).Only("!" + FlewEscort)
                            .Says("VYRN|…Ah.",
                                  "VYRN|All stations, the salvager has gone rogue over Lumen Vash. Engage.",
                                  "VYRN|I hope you're faster than my wing. I trained them badly on purpose."),
                        Goto("Escape to open space").Near(Lumen, 0f, 0f, 0f).Wide(3000f),
                    },
                    outro = new[]
                    {
                        "?FLEW_ESCORT:VYRN|Ninety seconds. A quarter of a world. Command wants a name on the log and it won't be a commander's. It's yours. I signed it.",
                        "?FLEW_ESCORT:VYRN|They'll be coming for the salvager who did it. So will Kast. Run, Wrench. That's the only decent order I've given you.",
                        "!FLEW_ESCORT:VYRN|Don't come back here, Wrench.",
                        "MAB|I'm off the Ardent with two crates and your spare coils. Bode looked the other way so hard he sprained something.",
                        "MAB|Where are we going?",
                    },
                },
            },
        },

        new Act
        {
            name = "THE QUIET",
            tagline = "Hunted by both fleets. You walk on a dead world.",
            missions = new[]
            {
                new Mission
                {
                    code = "V-1", title = "DESERTER", minutes = 30,
                    brief = "Two fleets want you and neither will take a prisoner, " +
                            "which at least simplifies the day.",
                    intro = new[]
                    {
                        "MAB|Two fleets want us and neither one will take a prisoner. At least that simplifies the day.",
                        "MAB|Run for the Graveyard. It's the only sky in the Reach where I know every rock by name.",
                    },
                    objectives = new[]
                    {
                        Survive("Shake the Ardent's wing", 240f, 5).Heavy().With(5, 0).Concord(1f)
                            // Refused to his face: his wing hangs back. Went
                            // dark, or did as you were told: one more of them.
                            .IfFlag("!" + RefusedOpenly, 1, 0, 0)
                            // Answered Nine over Korrath: two Legion hulls
                            // turn up on your side, months before V-4.
                            .IfFlag(AnsweredNine, 0, 2, 0)
                            .Says("?REFUSED_OPENLY:MAB|Vyrn's wing is behind us and they are not closing as fast as they could be.",
                                  "?REFUSED_OPENLY:MAB|I'm going to remember that about him. It won't be enough.",
                                  "!REFUSED_OPENLY:MAB|Vyrn's wing is behind us and they are closing like they mean it.",
                                  "!REFUSED_OPENLY:!FLEW_ESCORT:MAB|You went dark on him. He's taken it to heart. I'd have liked the other version.",
                                  "?FLEW_ESCORT:MAB|You did what he asked and he's still behind us. Next time somebody tells you an order will keep you safe, remember the view.",
                                  "?ANSWERED_NINE:NINE|This is four-one-zero-nine. I am not supposed to be here. Two of us are not supposed to be here.",
                                  "?ANSWERED_NINE:MAB|…The one that was counting. He remembered the channel."),
                        Goto("Reach The Graveyard").Near("THE GRAVEYARD", 0f, 0f, 0f).Wide(800f),
                    },
                    outro = new[] { "MAB|Home. Such as it is." },
                },
                new Mission
                {
                    code = "V-2", title = "UMBRA VASH", minutes = 30,
                    brief = "Nearly twice Lumen's pull, and no weather. Understand what " +
                            "that means: weather is a world doing something.",
                    intro = new[]
                    {
                        "ORRIN|You will feel it before your instruments say anything. Umbra Vash is heavy, and it has no weather.",
                        "?FLEW_ESCORT:ORRIN|You held the sky while a quarter of my world stopped. I am speaking to you because you are the only ship I have. Go and stand in the rest of it.",
                        "ORRIN|Weather is a world doing something. Down there nothing is being done.",
                        "ORRIN|The sky is black at noon, the air does not move, and your hull will be the loudest object on the planet.",
                    },
                    objectives = new[]
                    {
                        Goto("Descend into Umbra Vash").Near(Umbra, 0f, 0f, 0f).Wide(1350f),
                        Goto("Reach the first marker").In(Umbra).Near(Umbra, 600f, 60f, 600f).Wide(320f)
                            .Says("MAB|…Wrench, say something. Anything. Key the mic so I know the channel's live.",
                                  "MAB|Right. Right. It's just quiet. It's just a quiet planet."),
                        Land("Set down on the dead flats").In(Umbra),
                        Do("Walk to the standing stone", "WALK").In(Umbra).Near(Umbra, 600f, 60f, 600f).Wide(16f).Rig("SPIRE")
                            .Says("ORRIN|Out of the ship. There is a stone. Every First Voice has walked to it, and none of us has said a word there."),
                        Do("Back aboard", "BOARD").In(Umbra)
                            .Says("MAB|I could hear your boots. That's all there was. Just your boots."),
                    },
                    outro = new[] { "ORRIN|Now you have stood on it. Nobody who has stood on it argues with me again." },
                },
                new Mission
                {
                    code = "V-3", title = "THE INSTRUMENT", minutes = 35,
                    brief = "It will not look like a weapon. It will look like an " +
                            "instrument, because that is what it is.",
                    intro = new[]
                    {
                        "ORRIN|Find it. It will not look like a weapon. It will look like an instrument, because that is what it is.",
                        "ORRIN|The Dominion only supplied the power.",
                    },
                    objectives = new[]
                    {
                        Goto("Descend into Umbra Vash").Near(Umbra, 0f, 0f, 0f).Wide(1350f),
                        Scan("Survey the first site", 11f).In(Umbra).Near(Umbra, -800f, 70f, 500f).Wide(280f),
                        Scan("Survey the second site", 11f).In(Umbra).Near(Umbra, 400f, 70f, -900f).Wide(280f),
                        Scan("Survey the third site", 11f).In(Umbra).Near(Umbra, 900f, 70f, 300f).Wide(280f)
                            .With(3, 0)
                            .Says("ORRIN|There. That is not Dominion work. That is not anyone's work that I have a word for.",
                                  "ORRIN|It has been on this world for four hundred years, and it is still playing.",
                                  "ORRIN|That is why Umbra Vash never came back. It was never switched off."),
                        Do("Blast it out of the ground", "DIG").In(Umbra).Near(Umbra, 900f, 70f, 300f)
                            .Says("MAB|Most of it's buried. You've got guns. Dig."),
                        Kill("Break the site guard", 8, 4).In(Umbra).With(4, 0),
                        Goto("Withdraw above the sky").Near(Umbra, 0f, 0f, 0f).Wide(3000f),
                    },
                    outro = new[] { "ASH|Four hundred years. We had a word for that silence and the word was 'natural'." },
                },
                new Mission
                {
                    code = "V-4", title = "GROWN, NOT BORN", minutes = 30,
                    brief = "You put a world on an open channel over Lumen Vash. " +
                            "Fourteen of them heard it in their cockpits.",
                    intro = new[]
                    {
                        "NINE|This is Legion four-one-zero-nine. Batch forty-one. I am transmitting in the clear because I do not know how to do it any other way.",
                        "?ANSWERED_NINE:NINE|You answered me over Korrath. I have thought about it for seven months, which is the longest I have thought about anything.",
                        "NINE|You put a world on an open channel. Fourteen of us heard it and eleven of us are still flying and we are leaving.",
                        "!ANSWERED_NINE:MAB|Four-one-zero-nine. That's the one that was counting.",
                        "?ANSWERED_NINE:MAB|Four-one-zero-nine. He came back for the Graveyard run and I never said thank you. Tell him. No — you can't. I'll tell him.",
                    },
                    objectives = new[]
                    {
                        Goto("Make the defectors' rendezvous at The Spindle")
                            .Near("THE SPINDLE", 0f, 0f, 0f).Wide(600f),
                        Escort("Escort the defector flight home", "Nine")
                            .Near("CARRIER", 0f, 60f, 0f).With(4, 0).Wide(280f)
                            .Says("NINE|They are shooting at us now. I did not know they would do that.",
                                  "NINE|I assumed we would simply be recalled."),
                        Kill("Break off the pursuit", 8, 4).Heavy(),
                    },
                    outro = new[]
                    {
                        "NINE|Six of us. Six out of fourteen.",
                        "NINE|I have never had to decide anything before and my first decision cost eight lives.",
                        "MAB|Yeah. Welcome to it, kid. That's the whole job.",
                    },
                },
                new Mission
                {
                    code = "V-5", title = "OLD WRENCH", minutes = 30,
                    brief = "If you're building a fleet out of scrap, Mab needs her own " +
                            "tools — and they're on a hull with a beacon.",
                    intro = new[]
                    {
                        "MAB|If we're going to build a fleet out of scrap, I need my own tools.",
                        "MAB|And my tools are in a locker on a dreadnought with a beacon that's been telling the Foundry where we are for four years.",
                        "MAB|So this is going to be loud.",
                        "MAB|One stop first. The Concord froze the yard's account. The money's in a vault on Korrath, and it's ours.",
                    },
                    objectives = new[]
                    {
                        Goto("Fly into Korrath's cloud shell").Near(Korrath, 0f, 0f, 0f).Wide(2100f),
                        Do("Take the yard's money back from the bank", "ROB").In(Korrath).Near("BANK", 0f, 0f, 0f)
                            .Says("MAB|Walk in, crack it, walk out. Then lose whoever comes. I never thought I'd say that to you."),
                        Do("Back aboard", "BOARD").In(Korrath)
                            .Says("MAB|Thirty years of invoices, paid. Don't tell Ash."),
                        Goto("Climb out to open space").Near(Korrath, 0f, 0f, 0f).Wide(3000f),
                        Goto("Reach The Graveyard").Near("THE GRAVEYARD", 0f, 0f, 0f).Wide(800f),
                        Retrieve("Cut the yard locker free", 9f).Near("THE GRAVEYARD", 0f, 0f, 0f).Wide(300f),
                        Survive("Hold the wreck while Mab loads", 180f, 4).Heavy().With(4, 1),
                        Goto("Run for the carrier").Near("CARRIER", 0f, 0f, 0f).Wide(900f),
                    },
                    outro = new[] { "MAB|Thirty years of my hands, in one crate. Right. Now we build." },
                },
                new Mission
                {
                    code = "V-6", title = "THE FOUNDRY'S DAUGHTER", minutes = 35,
                    brief = "The engineer who designed the Instrument is transmitting on " +
                            "a Choir frequency, because she has nobody else left to call.",
                    intro = new[]
                    {
                        "IRETH|My name is Savan Ireth. I am the chief engineer of the Instrument programme.",
                        "IRETH|I was told it was a deterrent. I wrote the power curves. I ended a war two years early and I have the citation.",
                        "IRETH|Last month I read the Emberfall survey. Their children are being born into a silence I calculated.",
                        "IRETH|Kast has ordered the Instrument moved to Lumen Vash. I can tell you how to break it. Come and get me.",
                    },
                    objectives = new[]
                    {
                        Goto("Make the rendezvous off Titanhold").Near(Titanhold, -7000f, 800f, 2000f).Wide(600f),
                        Escort("Get Ireth clear of the Foundry", "Ireth")
                            .Near("CARRIER", 0f, 60f, 0f).With(5, 1).Wide(280f),
                        Kill("Break the pursuit", 10, 5).Heavy().With(5, 1),
                    },
                    outro = new[]
                    {
                        "ASH|You built the thing that killed Emberfall.",
                        "IRETH|Yes.",
                        "ASH|…Sit down, engineer. There's tea. We're going to be very polite to each other and it's going to be unbearable, and then we're going to work.",
                    },
                    // Fourth hinge. Trust her with the bridge and she pulls
                    // two anchors off the Instrument before VI-5 starts.
                    endChoice = Decide(
                        "Ireth knows the Instrument. Ash wants her nowhere near the Choir's work.",
                        "Give Ireth the bridge", IrethTrusted,
                        "Keep her in the shipyard, under Mab", IrethConfined,
                        new[]
                        {
                            "ASH|…Fine. Fine. If she lies to us I'll know, and I'll be unbearable about it.",
                            "IRETH|I won't lie. I'm too tired to be clever any more. Give me the anchor telemetry.",
                        },
                        new[]
                        {
                            "IRETH|The shipyard. Yes. That's fair. I'd have put me somewhere with fewer tools.",
                            "MAB|She can hold a welder, I'll say that. Doesn't talk. Suits me.",
                        }),
                },
                new Mission
                {
                    code = "V-7", title = "TWO FLEETS, ONE SKY", minutes = 40,
                    brief = "Concord from the star side, Foundry off the belt line, and " +
                            "one rusted deck in the middle with everything you own on it.",
                    intro = new[]
                    {
                        "MAB|Both of them. At once. Concord from the star side, Foundry off the belt line.",
                        "KAST|Shipwright. You have my engineer and a Concord warrant, and I am going to solve both problems with the same ordnance.",
                        "VYRN|Kast, this is Ardent. Stand off. That deck is mine to burn.",
                        "KAST|Then we agree on something at last, Commander, which is that it burns.",
                    },
                    objectives = new[]
                    {
                        Survive("Hold the deck", 300f, 6).Near("CARRIER", 0f, 0f, 0f).Heavy().With(6, 2).Concord(0.5f)
                            .Says("MAB|They're shooting at each other. They're actually shooting at each other. Wrench — fly."),
                        Kill("Break both fleets off", 12, 6).Heavy().With(6, 2).Concord(0.5f),
                        // The two big ships have been at each other since you
                        // launched. The Foundry's is the one that won't leave.
                        Kill("Break the Foundry cruiser", 1, 3).Near("CARRIER", -1500f, 420f, 1300f)
                            .Capital("VERDICT", 1, "CONSTANCY", 1, 200f).With(3, 2)
                            .Says("MAB|The Concord's pulling its fighters. That Foundry cruiser isn't pulling anything. Generators, then the reactor.",
                                  "BODE|This is Bode, on Constancy. I've got a deck and a welder. I don't have opinions. Fly slow alongside and you'll get fixed."),
                        Land("Recover to the deck"),
                    },
                    outro = new[]
                    {
                        "NINE|Both fleets are withdrawing. I did not know ships could be told to stop.",
                        "ORRIN|They have stopped because they have both worked out where the Instrument is going.",
                        "ORRIN|Neither of them intends to be second to it. We have about a week. Build, shipwright.",
                    },
                },
            },
        },

        new Act
        {
            name = "RESONANCE",
            tagline = "The Instrument, the two fleets, and one world that still sings.",
            missions = new[]
            {
                new Mission
                {
                    code = "VI-1", title = "THE CHORUS FLEET", minutes = 35,
                    brief = "Nine hulls, built in eleven days out of a dreadnought's " +
                            "bones, stolen coils and a monk's geometry.",
                    intro = new[]
                    {
                        "MAB|Nine hulls. Built in eleven days out of a dreadnought's bones, my tools, stolen coils and a monk's geometry.",
                        "MAB|They're the ugliest ships in the Reach and every one of them rings.",
                        "IRETH|They will also all fail structurally within forty flight hours. I want that on the record.",
                        "?IRETH_CONFINED:MAB|She welded four of them herself. Doesn't talk. Best hands I've had in the bay since mine.",
                        "MAB|Noted, engineer. Get in one.",
                    },
                    objectives = new[]
                    {
                        Escort("Walk the chorus hulls out", "Chorus")
                            .Near("SHATTER FIELD", 0f, 0f, 0f).With(5, 3).Wide(320f),
                        Kill("Cover the formation", 12, 5).Heavy().With(5, 3),
                    },
                    outro = new[] { "MAB|Nine out, nine home. I'll take that as vindication and I'll take it loudly." },
                },
                new Mission
                {
                    code = "VI-2", title = "TITANHOLD FALLS", minutes = 40,
                    brief = "The vats are on the surface line, under the storm. Destroy " +
                            "the line and there are no more batches. Ever.",
                    intro = new[]
                    {
                        "IRETH|The vats are on the surface line, under the storm. Destroy the line and there are no more batches.",
                        "NINE|There are eleven thousand in the tanks. None of them have been woken. None have been named.",
                        "IRETH|Yes.",
                        "NINE|Then do it while they are still nothing. Do not make them choose anything. I would not wish the choosing on them.",
                        "NINE|I am flying the strike. I have thought about it for the whole approach, which is longer than anyone thought about making me.",
                    },
                    objectives = new[]
                    {
                        Goto("Cross the ring").Near(Titanhold, 0f, 0f, 9000f).Wide(700f),
                        Kill("Break the ring guard", 15, 6).Heavy().With(6, 3),
                        Goto("Descend to the vat line").Near(Titanhold, 0f, 0f, 0f).Wide(5250f),
                        Raze("Bring down the vat line", 8, "VATS").In(Titanhold).Near(Titanhold, 0f, 60f, 850f).Heavy().With(5, 3)
                            .Says("NINE|That is where I am from. Eight tanks. Please be quick."),
                    },
                    outro = new[]
                    {
                        "NINE|The line is down.",
                        "NINE|I would like the channel for a moment. I am not going to say anything. I would just like it.",
                    },
                },
                new Mission
                {
                    code = "VI-3", title = "ARDENT", minutes = 40,
                    brief = "You're coming for Vyrn's ship. Of course you are. He took " +
                            "yours.",
                    intro = new[]
                    {
                        "VYRN|You're coming for my ship. Of course you are. I took yours.",
                        "VYRN|I ran the numbers eleven ways and the war is lost in all of them unless the Reach stops out-building each other's dead.",
                        "VYRN|Come aboard. I'll be on the bridge. My wing will fight you and they will mean it — they're good people and I lied to them.",
                    },
                    objectives = new[]
                    {
                        // Refused openly in IV-7: four of his wing stand down.
                        Kill("Break the Ardent's escorts", 14, 6).Heavy().With(6, 3)
                            .IfFlag(RefusedOpenly, 0, 0, -4)
                            .Says("?REFUSED_OPENLY:VYRN|Four of my wing have stood down. I told them what you told me over Lumen Vash.",
                                  "?REFUSED_OPENLY:VYRN|They believed you before they believed me. I'm not sure what that makes me.",
                                  "!REFUSED_OPENLY:!FLEW_ESCORT:VYRN|My whole wing is up. I told them you went dark on me, and they took it personally.",
                                  "?FLEW_ESCORT:VYRN|My whole wing is up. They think you silenced a quarter of Lumen Vash. I signed the paper that says so.",
                                  "!REFUSED_OPENLY:!FLEW_ESCORT:VYRN|So did I. For about a week. Then I ran the numbers again."),
                        // The carrier herself: shoot her engines out and her
                        // battery silent. The decks have to survive: you walk them next.
                        Kill("Disable the Ardent", 1, 3).Boss("ARDENT").With(3, 3).Near("ARDENT", 0f, 0f, 0f)
                            .Says("VYRN|She's coming about. Take the engines, shipwright. I'd rather she drifted than burned.",
                                  "MAB|Shield generators, two of them, one each flank. Pop those and the engines are just engines."),
                        // Aboard, on foot (Boarding, Interior). Needs its own three steps in this order.
                        Do("Dock with the Ardent", "DOCK").Near("ARDENT", 0f, 0f, 0f)
                            .Says("VYRN|My bay is open. Follow the lights. I have sent the deck crew home.",
                                  "MAB|You're walking in there? Fine. Stunner only. They're Concord, not batch."),
                        Do("Throw both couplings", "POWER").Near("ARDENT", 0f, 0f, 0f)
                            .Says("VYRN|I told my marines to stand down. Some of them think you are making me say it.",
                                  "MAB|Forward bulkhead's dead without power. Two couplings, engine room and cabins, either side of the junction."),
                        Do("Reach the bridge", "BRIDGE").Near("ARDENT", 0f, 0f, 0f)
                            .Says("MAB|That's the bulkhead. Straight on, through the hall, up the stair.",
                                  "?REFUSED_OPENLY:VYRN|Half the hall guard has walked off post. They heard about Lumen Vash too.",
                                  "!REFUSED_OPENLY:VYRN|The hall guard is still at its post. I trained them. I'm sorry."),
                    },
                    bonusCredits = 600,
                    outro = new[]
                    {
                        "VYRN|You came in on foot. Good. I would have hated to say this to a hull.",
                        "VYRN|Deck's yours. The Ardent is yours, technically, since I'm under arrest by my own hand.",
                        "VYRN|One condition, and it isn't binding: when you break that Instrument, break it in a way that can't be rebuilt.",
                        "VYRN|Not for the Choir. For the next commander who gets handed the same arithmetic I was.",
                    },
                },
                new Mission
                {
                    code = "VI-4", title = "THE LONG DESCENT", minutes = 35,
                    brief = "At full power the Instrument is loud in every register your " +
                            "hull can feel. Your blocks will resonate. Some will fail.",
                    intro = new[]
                    {
                        "IRETH|At full power the Instrument is loud in every register your hull can feel. Some of your blocks will fail.",
                        "ORRIN|Fly it anyway. Four hundred years of a world screaming at a frequency nobody could hear.",
                        "ORRIN|We were wrong for four centuries. Today is the correction.",
                    },
                    objectives = new[]
                    {
                        Goto("Descend into Umbra Vash under fire").Near(Umbra, 0f, 0f, 0f).Wide(1350f),
                        Goto("Reach the Instrument").In(Umbra).Near(Umbra, 0f, 80f, 900f).Wide(320f).Rig("INSTRUMENT")
                            .With(5, 2),
                        Survive("Hold in the resonance", 240f, 5).In(Umbra).Heavy().With(5, 2),
                    },
                    outro = new[] { "IRETH|You're inside its field and your ship is still a ship. Good. Now the hard part." },
                },
                new Mission
                {
                    code = "VI-5", title = "THE QUIET MADE LOUD", minutes = 40,
                    brief = "Break the anchors and the Instrument holds its own note by " +
                            "force. Then hit it.",
                    intro = new[]
                    {
                        "KAST|Shipwright. I am on the surface. I do not usually come down.",
                        "KAST|You have cost me a foundry, a fleet and eleven thousand units, and I am not angry, because anger is for people who have run out of inventory.",
                        "KAST|I have one instrument left. It will silence this world's twin before you can stop it.",
                    },
                    objectives = new[]
                    {
                        Goto("Descend to the Instrument").Near(Umbra, 0f, 0f, 0f).Wide(1350f),
                        // Trusted Ireth with the bridge in V-6: she has
                        // already pulled two anchors' load off the spine.
                        Raze("Break the anchors", 6, "ANCHORS").In(Umbra).Near(Umbra, 0f, 80f, 900f).Heavy().With(4, 2)
                            .IfFlag(IrethTrusted, 0, 0, -2)
                            .Says("?IRETH_TRUSTED:IRETH|I pulled two anchors' worth of load off its spine last night, from the bridge. Four left. I said I'd be useful.",
                                  "!IRETH_TRUSTED:IRETH|Six anchors. I could have told you where to cut two of them from the bridge. You put me in a shipyard. Six."),
                        Kill("Break Kast's guard", 8, 5).In(Umbra).Heavy().With(5, 2)
                            .Says("IRETH|Anchors are down — the Instrument is unsupported, it's holding its own note by force.",
                                  "IRETH|Hit it now and it tears itself apart.",
                                  "IRETH|And for the record: I built the power curve. You're about to destroy the only copy. Thank you."),
                        // Kast came down. His flagship is between you and it.
                        Kill("Bring down Kast's flagship", 1, 3).In(Umbra).Near(Umbra, -700f, 0f, 250f)
                            .Capital("INVENTORY", 2, "CHORUS THREE", 0, 180f).With(3, 2)
                            .Says("KAST|My flagship, shipwright. The Inventory. Three generators, one reactor, and a crew I will not have to replace.",
                                  "NINE|He is wrong about the crew. I have seen the manifest. Take the generators and the reactor has nothing over it.",
                                  "MAB|Chorus Three's holding beside her. She's mostly weld. Tuck in close and they'll weld you too."),
                        Raze("Bring the Instrument down", 1, "INSTRUMENT")
                            .In(Umbra).Near(Umbra, 0f, 80f, 900f).With(2, 2)
                            .Says("ORRIN|There it stands. Four hundred years. Shipwright, if you would."),
                    },
                    bonusCredits = 800,
                    outro = new[]
                    {
                        "ORRIN|…Listen. That's Umbra Vash. That's a fundamental where there was a hole.",
                        "ORRIN|Two notes, badly out of tune, and the first sound this world has made since before my order existed.",
                        "ASH|It's going to take a century to come back properly. Weather first, then the tide.",
                        "ASH|I'll be dead. That's fine. That's the point — you don't listen to a world for your own lifetime.",
                    },
                },
                new Mission
                {
                    code = "VI-6", title = "ONE WORLD SINGS", minutes = 40,
                    brief = "The Choir is going to re-tune a world while it is being " +
                            "silenced. They need six minutes of sky.",
                    intro = new[]
                    {
                        "ORRIN|Kast's last instrument is over Lumen Vash and it is already playing.",
                        "ORRIN|The Choir is going to try to re-tune a world while it is being silenced, which has never been attempted because it is obviously insane.",
                        "ORRIN|Give me a sky for six minutes, shipwright.",
                        "NINE|Four-one-zero-nine, forming on your wing. I have decided this one too.",
                        "MAB|Everything we ever built is up here. Fly it like the whole thing depends on your engine placement. Because it does.",
                    },
                    objectives = new[]
                    {
                        Goto("Descend into Lumen Vash").Near(Lumen, 0f, 0f, 0f).Wide(1350f),
                        Defend("Hold the sky over the Choir", 360f, 6)
                            .In(Lumen).Near(Lumen, 0f, 150f, 0f).Wide(700f).Heavy().With(6, 4)
                            // Flew the escort in IV-7: a quarter of the floor
                            // is quiet, and the hulls it would have sent.
                            .IfFlag(FlewEscort, 0, -2, 0)
                            .Says("?FLEW_ESCORT:ORRIN|Two hulls fewer than I promised. Their crews were from the south floor. You will understand if I do not explain it to you."),
                        Kill("Break the silencing fleet", 14, 6).In(Lumen).Heavy().With(6, 4),
                        // The last hinge, and the ending. Kast's Instrument
                        // is intact in the band. Ireth can make it heal;
                        // Vyrn asked you to make it unrepeatable.
                        Survive("Ride out the re-tuning", 120f, 3).In(Lumen).With(3, 4)
                            .Ask(Decide(
                                "Kast's last Instrument is intact in the band. Ireth says the Choir could play it to heal a world. Vyrn asked you to break it for good.",
                                "Keep it. Give it to the Choir.", KeptInstrument,
                                "Break it so it can't be rebuilt.", BrokeInstrument,
                                new[]
                                {
                                    "ORRIN|…You are handing a monastery a weapon. I want you to understand that I understand that.",
                                    "IRETH|It's not a weapon in the band. In the band it's a tuning fork the size of a city. Emberfall first. Then the twin.",
                                    "VYRN|Noted, shipwright. I asked. You decided. That's the right order.",
                                },
                                new[]
                                {
                                    "IRETH|…All right. All right. There's a power curve in my head and nowhere left to put it. Good.",
                                    "ORRIN|A century of weather, then. The slow way. The Choir has always been good at slow.",
                                    "VYRN|Thank you. The next commander will never know what you did for him. That's how you'll know it worked.",
                                })),
                    },
                    outro = new[]
                    {
                        "ORRIN|Tide's holding. Tide's holding.",
                        "ORRIN|The world is answering with a voice that is not its own and it does not appear to mind.",
                        "ORRIN|Stand down, shipwright. Lumen Vash sings.",
                    },
                },
                new Mission
                {
                    code = "VI-7", title = "SHIPWRIGHT", minutes = 20,
                    brief = "No contacts. Anywhere. Come home slowly.",
                    intro = new[]
                    {
                        "MAB|No contacts. Anywhere. I've had the scope on full for an hour and there is nothing in this sky that wants to kill us.",
                        "MAB|I don't know what to do with my hands.",
                    },
                    objectives = new[]
                    {
                        // You launch from the carrier, so "fly home" needs
                        // somewhere to fly home FROM.
                        Goto("Take one last look at the yard")
                            .Near("THE GRAVEYARD", 0f, 0f, 0f).Wide(800f)
                            .Says("MAB|Swing past the Graveyard first. I want to see it with nobody shooting at it."),
                        Goto("Fly home").Near("CARRIER", 0f, 0f, 0f).Wide(1200f)
                            .Says("?KEPT_INSTRUMENT:ASH|Emberfall's first cloud came up this morning. Nobody's told the ash it isn't weather yet.",
                                  "?KEPT_INSTRUMENT:ORRIN|The Choir has an Instrument and a rule about it, written last night, in a hand that was shaking. The rule is one word. 'Never.'",
                                  "?BROKE_INSTRUMENT:ASH|Emberfall's still quiet. It'll be quiet when I die. I've put that in writing so the next listener doesn't have to make peace with it alone.",
                                  "?BROKE_INSTRUMENT:VYRN|The arithmetic's different now, shipwright. Nobody can silence a world. They'll have to out-build each other the old way, and they'll hate it.",
                                  "?FLEW_ESCORT:ORRIN|The south floor came back last night, a semitone flat. We are leaving it that way. So that it is remembered.",
                                  "?ANSWERED_NINE:NINE|Mab has offered me a bunk at the yard. I asked what a bunk was for and she said sleeping, and I said I knew that, and she said then why ask.",
                                  "!ANSWERED_NINE:NINE|I am going back to the Spindle. Five of us. We are going to find out what a batch does when nobody is shooting at it."),
                        Land("Set down on the deck. Slowly.")
                            .Says("MAB|Under twenty an hour. Same as the first day."),
                    },
                    outro = new[]
                    {
                        "MAB|Then we're going to open the yard back up, and this time it's going to have both our names on it, spelled right.",
                        "?KEPT_INSTRUMENT:MAB|And a third line under them, small, for the day Emberfall rains. Ash says a century. I say the sign can wait.",
                        "?IRETH_TRUSTED:IRETH|I'm staying. If that's allowed. I'd like to build something that doesn't do anything to anyone.",
                        "MAB|What do you want to build?",
                    },
                },
            },
        },
    };

    // ── Lookup helpers (also used by the smoke test to validate the tables) ──

    public static int ActCount { get { return Acts.Length; } }

    public static int MissionCount
    {
        get
        {
            int n = 0;
            foreach (var a in Acts) n += a.missions.Length;
            return n;
        }
    }

    // Flat mission index -> (act, mission). The campaign saves a flat index so
    // inserting a mission mid-act only shifts later missions, never the acts.
    public static Mission At(int flatIndex)
    {
        int i = flatIndex;
        foreach (var a in Acts)
        {
            if (i < a.missions.Length) return a.missions[i];
            i -= a.missions.Length;
        }
        return null;
    }

    public static int ActIndexOf(int flatIndex)
    {
        int i = flatIndex;
        for (int a = 0; a < Acts.Length; a++)
        {
            if (i < Acts[a].missions.Length) return a;
            i -= Acts[a].missions.Length;
        }
        return Acts.Length - 1;
    }

    // The hull strength a mission expects (ShipBlueprint.Power): a soft
    // warning in the shipyard and on the card, never a gate. Computed from
    // the act and position so the curve is one line, not 42 hand numbers.
    // The validator checks every value is reachable with the parts the
    // profile has unlocked by then.
    public static int RecommendedPower(int flatIndex)
    {
        int act = ActIndexOf(flatIndex);
        int pos = flatIndex - FirstIndexOfAct(act);
        int[] baseP = { 40, 70, 110, 160, 220, 280 };
        int[] step  = { 4, 6, 8, 10, 10, 10 };
        return baseP[Mathf.Clamp(act, 0, 5)] + pos * step[Mathf.Clamp(act, 0, 5)];
    }

    public static int FirstIndexOfAct(int actIndex)
    {
        int n = 0;
        for (int i = 0; i < actIndex && i < Acts.Length; i++) n += Acts[i].missions.Length;
        return n;
    }

    // Total design estimate, shown on the story menu.
    public static int TotalMinutes
    {
        get
        {
            int n = 0;
            foreach (var a in Acts) foreach (var m in a.missions) n += m.minutes;
            return n;
        }
    }

    // The mission that first hands the player Mk III hardware; everything from
    // that index on is flown with the third tier unlocked.
    public static bool Mk3UnlockedBy(int flatIndex)
    {
        int i = 0;
        foreach (var a in Acts)
            foreach (var m in a.missions)
            {
                if (m.unlockMk3 && i < flatIndex) return true;
                i++;
            }
        return false;
    }
}
