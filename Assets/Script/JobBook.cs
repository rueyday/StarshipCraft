// The work each world has going: five jobs apiece, told in that world's own
// voice. Pure data (Validate.cs reads it); Jobs.cs runs them. Order matters:
// a job's place in its list is its id in the save, so append, never reorder.
public enum JobKind
{
    Courier,  // a parcel to another town, against the clock
    Fare,     // the same with a passenger, who has opinions
    Race,     // checkpoints out through the canyons, on the speeder
    Gather,   // `count` things lying about out there
    Repair,   // `count` machines to stand at until they work
    Chase,    // somebody else's speeder, faster than walking
    Raid,     // `count` hostiles over the town: get back in the ship
}

public class Job
{
    public JobKind kind;
    public string title, who, brief, done;
    public string thing = "";     // what is carried, gathered or mended
    public int count = 1;
    public Figure.Look look = Figure.Look.Settler;

    public int Pay
    {
        get
        {
            switch (kind)
            {
                case JobKind.Courier: return 90;
                case JobKind.Fare:    return 100;
                case JobKind.Race:    return 140;
                case JobKind.Gather:  return 50 + count * 12;
                case JobKind.Repair:  return 50 + count * 18;
                case JobKind.Chase:   return 150;
                default:              return 80 + count * 40;
            }
        }
    }
    public int Xp => Pay / 3;
    // A repeat pays enough to be worth the ride, not enough to farm.
    public int PayAgain => Pay / 4;
}

public static class JobBook
{
    public const int PerWorld = 5, WorldBonus = 500;

    static readonly Job[] korrath =
    {
        new Job { kind = JobKind.Courier, title = "SEED MONEY", who = "TESSEL, GRAIN BROKER", thing = "the seed case",
            brief = "Spring stock for the next town over. It has to be in the ground by dusk, and I'm told you're quick.",
            done = "Still cold. You'll eat for free here come harvest." },
        new Job { kind = JobKind.Gather, title = "STRAYS", who = "OLD HANNO", thing = "lost drone", count = 5,
            brief = "My crop drones flew off in the storm and sat down wherever they liked. Five of them. They blink when they're sorry.",
            done = "All five! That one's got a bird's nest in it. I'll leave it." },
        new Job { kind = JobKind.Race, title = "THE RIVER RUN", who = "PIM", 
            brief = "Everyone here learns to ride in the canyon. Nobody's beaten my time. Nobody from off-world has even finished.",
            done = "Okay. OKAY. Tell nobody. Best of three?" },
        new Job { kind = JobKind.Chase, title = "GRAIN THIEF", who = "TOWN GUARD ORSO", look = Figure.Look.Guard,
            brief = "That rider just left with a month's wages from the co-op. My speeder's in pieces. Yours isn't. Get alongside and stay there.",
            done = "Wages back in the box. The rider's washing dishes till winter." },
        new Job { kind = JobKind.Raid, title = "CROWS OVER THE FIELDS", who = "WARDEN ILSE", look = Figure.Look.Guard, count = 3,
            brief = "Raiders come over every harvest and take a tithe. Three ships this time. We farm. You fly.",
            done = "First quiet evening in a month. Listen to that. Nothing." },
    };

    static readonly Job[] vessa =
    {
        new Job { kind = JobKind.Repair, title = "KEEP THE HEAT ON", who = "FOREWOMAN SKADE", thing = "heat relay", count = 4,
            brief = "Four relays are down past the sheds. Stand at each one till it kicks over. Don't lick anything.",
            done = "Feel that? That's my toes coming back." },
        new Job { kind = JobKind.Fare, title = "LAST SHUTTLE", who = "DR. ANWIN",
            brief = "There's a birth in the next town and the ice road's closed. I don't care how you ride. I care how soon.",
            done = "Go warm up. If it's a girl they'll name her after your bike." },
        new Job { kind = JobKind.Gather, title = "BLACK ICE", who = "SCRAPPER JUN", thing = "hull core", count = 6,
            brief = "A freighter came down in pieces last night. Six cores still hot enough to melt their way under. Beat the ice to them.",
            done = "Six for six. The ice gets nothing today." },
        new Job { kind = JobKind.Race, title = "GLACIER LINE", who = "THE TWINS",
            brief = "Down the glacier, through every light, no walking. We'll be timing. We'll also be laughing.",
            done = "We've stopped laughing. Do it again so we can see how." },
        new Job { kind = JobKind.Raid, title = "SHIPBREAKERS", who = "DOCK WARDEN REY", look = Figure.Look.Guard, count = 4,
            brief = "Four hostiles circling the yard, waiting for a hull to steal. We have hulls. We don't have pilots.",
            done = "Bring those wrecks in when you like. We'll make something of them." },
    };

    static readonly Job[] titanhold =
    {
        new Job { kind = JobKind.Chase, title = "THE FOREMAN'S LEDGER", who = "CLERK VOSS",
            brief = "The night foreman's running with the real books. If that ledger reaches the flats, three shifts don't get paid.",
            done = "Here it is. Page after page. Oh, they are going to be so sorry." },
        new Job { kind = JobKind.Courier, title = "HOT METAL", who = "SMELTER BRANN", thing = "the live casting",
            brief = "This casting's still glowing. It has to be set before it cools or it's a very expensive paperweight. Next town. Go.",
            done = "Still orange! Set it down. Not there. THERE." },
        new Job { kind = JobKind.Gather, title = "WHAT THE STORM TOOK", who = "PILGRIM OSEI", look = Figure.Look.Robed, thing = "prayer bell", count = 7,
            brief = "The wind carried off seven bells from the shrine road. They still ring, if you go quietly.",
            done = "Seven. Hold this one. Hear that? It was asking after you." },
        new Job { kind = JobKind.Race, title = "THE ANVIL MILE", who = "KETTLE", look = Figure.Look.Droid,
            brief = "Unit has calculated the perfect canyon line. Unit has no legs suited to riding. Be Unit's legs.",
            done = "Within four percent of perfect. Unit is weeping. Unit is leaking." },
        new Job { kind = JobKind.Raid, title = "TOLL COLLECTORS", who = "CAPTAIN DURA", look = Figure.Look.Guard, count = 5,
            brief = "Five gunships charging a toll on our own sky. The Foundry says it's not in the budget. I say it's in yours.",
            done = "Toll's lifted. Drinks are on the Foundry. They don't know it yet." },
    };

    static readonly Job[] emberfall =
    {
        new Job { kind = JobKind.Gather, title = "NAMES IN THE ASH", who = "MEMORY POST", thing = "name plate", count = 6, look = Figure.Look.Droid,
            brief = "RECORDING: If anyone comes back, our door plates are out there in the ash. Six families on this street. Please pick us up.",
            done = "RECORDING: Six of six. Thank you for reading us." },
        new Job { kind = JobKind.Repair, title = "ONE LAMP", who = "MEMORY POST", thing = "street lamp", count = 3, look = Figure.Look.Droid,
            brief = "RECORDING: The grid can still light three lamps. It isn't much. Somebody should be able to see that this was a town.",
            done = "RECORDING: Grid at two percent. Good evening, Emberfall." },
        new Job { kind = JobKind.Race, title = "THE WAY OUT", who = "EVACUATION POST", look = Figure.Look.Droid,
            brief = "RECORDING: This is the evacuation route. Follow the lights. Keep out of the lava. Do not stop. Do not stop.",
            done = "RECORDING: Route clear in time. It could be done. It could have been done." },
        new Job { kind = JobKind.Courier, title = "UNDELIVERED", who = "MAIL POST", thing = "the last letter", look = Figure.Look.Droid,
            brief = "RECORDING: One item remains in this office. The address is in the next town. The post does not close until it is delivered.",
            done = "RECORDING: Signed for by no one. Delivered all the same. This office is closed." },
        new Job { kind = JobKind.Raid, title = "GRAVE ROBBERS", who = "DEFENCE POST", look = Figure.Look.Droid, count = 4,
            brief = "RECORDING: Unauthorised craft detected over the district. Four. No defenders on roster. Any pilot is authorised.",
            done = "RECORDING: Sky clear. Roster updated: one." },
    };

    static readonly Job[] lumen =
    {
        new Job { kind = JobKind.Repair, title = "OUT OF TUNE", who = "CANTOR LIEL", look = Figure.Look.Robed, thing = "resonator", count = 4,
            brief = "Four stones have slipped flat. Stand with each until it remembers its note. Humming helps. You needn't hum well.",
            done = "There. The sky just sighed. Did you feel it?" },
        new Job { kind = JobKind.Fare, title = "THE QUIET SINGER", who = "NOVICE EO", look = Figure.Look.Robed,
            brief = "I sing at the far hall tonight and I've lost my voice. If I walk I'll arrive with neither voice nor audience.",
            done = "It came back somewhere on the ridge. I think I screamed it back." },
        new Job { kind = JobKind.Gather, title = "FALLEN NOTES", who = "LISTENER VAE", look = Figure.Look.Tall, thing = "song shard", count = 7,
            brief = "When the aurora breaks, pieces land. Seven tonight. Bring them before they forget what they were.",
            done = "Seven notes. In that order? No. Oh, but keep it. Keep it like that." },
        new Job { kind = JobKind.Race, title = "THE LONG CHORD", who = "CHORISTER ANU", look = Figure.Look.Robed,
            brief = "Each light sounds as you pass it. Ride them all in time and it is music. Ride slowly and it is, well, percussion.",
            done = "They'll be singing your ride by morning. In a flattering key." },
        new Job { kind = JobKind.Chase, title = "THE STOLEN VERSE", who = "KEEPER SOL", look = Figure.Look.Tall,
            brief = "A collector has taken the ninth verse, the original crystal. Without it the song simply stops. Please. Follow.",
            done = "The ninth verse. You'll want to sit down for the tenth." },
    };

    static readonly Job[] umbra =
    {
        new Job { kind = JobKind.Repair, title = "STILL LISTENING", who = "DEAD TERMINAL", thing = "listening post", count = 4, look = Figure.Look.Droid,
            brief = "FOUR POSTS OFFLINE. LAST ENTRY: IT GOT QUIET IN THE SQUARE FIRST. RESTORE POSTS TO CONTINUE.",
            done = "FOUR POSTS ONLINE. NOTHING HEARD. NOTHING HEARD. NOTHING HEARD." },
        new Job { kind = JobKind.Gather, title = "THE LAST DAY", who = "DEAD TERMINAL", thing = "recorder", count = 6, look = Figure.Look.Droid,
            brief = "SIX RECORDERS WERE RUNNING WHEN IT STOPPED. THEY ARE STILL OUT THERE. THEY ARE STILL RUNNING.",
            done = "PLAYBACK: LAUGHTER. A DOOR. SOMEONE SAYING IT'S LATE. END OF TAPE." },
        new Job { kind = JobKind.Race, title = "SOMETHING BEHIND YOU", who = "DEAD TERMINAL", look = Figure.Look.Droid,
            brief = "ROUTE FOUND IN PILOT'S LOG. HE RODE IT EVERY NIGHT. NOTE IN MARGIN: DON'T LOOK BACK, THERE'S NOTHING THERE.",
            done = "ROUTE COMPLETE. NOTE IN MARGIN: TOLD YOU." },
        new Job { kind = JobKind.Courier, title = "CARRY THE LIGHT", who = "DEAD TERMINAL", thing = "the lantern", look = Figure.Look.Droid,
            brief = "ONE LANTERN STILL BURNS HERE. THE NEXT TOWN HAS BEEN DARK LONGER. IT WILL LAST ONLY SO LONG IN THE OPEN.",
            done = "LIGHT RECEIVED. FIRST ENTRY IN NINE YEARS." },
        new Job { kind = JobKind.Raid, title = "THE ONES WHO STAYED", who = "DEAD TERMINAL", look = Figure.Look.Droid, count = 5,
            brief = "FIVE CONTACTS. THEY CIRCLE THE CITY EVERY NIGHT. NOBODY TOLD THEM IT IS OVER. TELL THEM.",
            done = "NO CONTACTS. LOG CLOSED." },
    };

    public static Job[] For(string world)
    {
        switch (world)
        {
            case "Korrath":    return korrath;
            case "Vessa":      return vessa;
            case "Titanhold":  return titanhold;
            case "Emberfall":  return emberfall;
            case "Lumen Vash": return lumen;
            case "Umbra Vash": return umbra;
            default:           return new Job[0];
        }
    }

    public static string Flag(string world, int i) => "JOB:" + world + ":" + i;
}
