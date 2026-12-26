using UnityEngine;

// A guild contract flown with friends. Whoever takes it runs it, on their own
// Campaign as always; the others see what it asks and where, and are paid the
// same if they had a hand in it. Kills need no message: whoever is there shares
// them already. Rocks are each pilot's own, so a helper's is reported.
public static class Teamwork
{
    const float Again = 2f, Silence = 8f, Company = 30f; // seconds; the last is how long alongside counts as helping

    static ContractNews sent;          // mine, as last told
    static float sendT;

    static ContractNews theirs;        // the friend's I'm helping with
    static Mission mission;
    static float heardAt, beside, since;
    static bool assisted;
    static int paidSeed;

    public static bool Helping => mission != null;
    public static string Title { get; private set; } = "";
    public static string Doing { get; private set; } = "";
    public static string Board { get; private set; } = "";  // the shipyard's version
    public static string Range { get; private set; } = "";
    static float textT;

    static Campaign Mine { get { var c = Campaign.Instance; return c != null && c.Active && c.IsContract ? c : null; } }

    // This pilot's contract or raid job decides what flies here, so they run the sky (Crew.FindLead).
    public static bool Busy
    {
        get
        {
            var c = Mine;
            if (c != null && !c.Finished) return true;
            var w = GameManager.Instance.Surface;
            return w != null && w.Jobs != null && w.Jobs.Raiding;
        }
    }

    public static void Reset()
    {
        sent = null;
        paidSeed = 0;
        Drop();
    }

    static void Drop()
    {
        theirs = null;
        mission = null;
        Title = Doing = Board = Range = "";
        assisted = false;
        beside = 0f;
    }

    public static void Tick(GameManager gm)
    {
        Tell();
        if (theirs == null) return;
        if (Time.unscaledTime - heardAt > Silence || Mine != null) { Drop(); return; }
        if (gm.Flying && Crew.With(theirs.from)) beside += Time.unscaledDeltaTime;
        if (Crew.HitAt > since) assisted = true;
        textT -= Time.unscaledDeltaTime;
        if (textT <= 0f) { textT = 0.25f; Describe(gm); }
    }

    static void Tell()
    {
        var c = Mine;
        int seed = 0, level = 0;
        if (c != null && !Contracts.MadeFrom(c.Current, out seed, out level)) c = null;
        if (c == null)
        {
            // Dropped; or paid already, and the last word said so.
            if (sent != null && sent.state == ContractNews.Flying) { sent.state = ContractNews.Dropped; Crew.Say(sent.Write()); }
            sent = null;
            return;
        }
        int state = c.Finished ? ContractNews.Paid : ContractNews.Flying, step = c.Step, tally = c.Tally;
        sendT -= Time.unscaledDeltaTime;
        if (sent != null && sent.seed == seed && sent.state == state && sent.step == step && sent.tally == tally && sendT > 0f) return;
        sendT = Again;
        sent = new ContractNews { from = Crew.Me, seed = seed, level = level, state = state, step = step, tally = tally };
        Crew.Say(sent.Write());
    }

    public static void Hear(GameManager gm, ContractNews n)
    {
        if (n == null || Mine != null) return;
        if (theirs != null && theirs.from != n.from) return; // one at a time
        if (n.state != ContractNews.Flying)
        {
            if (theirs == null || theirs.seed != n.seed) return;
            if (n.state == ContractNews.Paid) Pay(gm);
            else gm.AnnounceMsg(Crew.Pilot(n.from) + " GAVE UP THE CONTRACT");
            Drop();
            return;
        }
        if (theirs == null || theirs.seed != n.seed || theirs.level != n.level)
        {
            Drop();
            var m = Contracts.Generate(n.seed, n.level);
            mission = m;
            since = Time.time;
            gm.AnnounceMsg(Crew.Pilot(n.from) + " TOOK A CONTRACT — HELP OUT FOR THE SAME PAY");
        }
        theirs = n;
        heardAt = Time.unscaledTime;
    }

    static void Pay(GameManager gm)
    {
        if (paidSeed == theirs.seed) return;
        paidSeed = theirs.seed;
        if (!assisted && beside < Company) { gm.AnnounceMsg(Crew.Pilot(theirs.from) + " FINISHED THE CONTRACT"); return; }
        gm.OnLevelUp(Progression.OnMission(mission.minutes));
        Progression.Refund(mission.bonusCredits);
        Progression.Flush();
        gm.AnnounceMsg("CONTRACT DONE TOGETHER   +" + (Progression.MissionCredits(mission.minutes) + mission.bonusCredits) + " CR");
        SFX.Ui(SFX.Id.Fanfare, 0.8f);
    }

    static Objective Step => mission != null && theirs.step < mission.objectives.Length ? mission.objectives[theirs.step] : null;

    // A rock of this pilot's own: it counts for the friend who needs rocks.
    public static void Mined()
    {
        var o = Step;
        if (o == null || o.kind != ObjKind.Mine || GameManager.Instance.ZoneName != o.zone) return;
        assisted = true;
        Crew.Say("JH|" + Crew.Me + "|P" + theirs.from + "|C" + theirs.seed + "|0");
    }

    // A friend broke a rock for the contract flown here.
    public static void Helped(string key)
    {
        if (sent == null || key != "C" + sent.seed) return;
        var o = Mine != null ? Mine.Stage : null;
        if (o != null && o.kind == ObjKind.Mine) Mine.OnAsteroidMined();
    }

    static void Describe(GameManager gm)
    {
        var o = Step;
        Title = "WITH " + Crew.Pilot(theirs.from);
        Doing = o == null ? "" : o.kind == ObjKind.Kill || o.kind == ObjKind.Mine ? o.text + "  " + theirs.tally + "/" + o.count
              : o.time > 0f ? o.text + "  " + theirs.tally + "/" + Mathf.RoundToInt(o.time) + " s" : o.text;
        Board = Crew.Pilot(theirs.from) + " is flying " + mission.title + ".\nLaunch and help: you are paid the same.";
        Vector3 at;
        Range = gm.PlayerShip != null && Mark(out at) ? "CONTRACT  " + gm.HowFar((at - gm.Focus.position).magnitude) : "";
    }

    // Where the contract wants them, when it is in this pilot's own sky.
    public static bool Mark(out Vector3 at)
    {
        at = Vector3.zero;
        var o = Step;
        var c = Campaign.Instance;
        return o != null && c != null && o.anchor.Length > 0 && GameManager.Instance.ZoneName == o.zone && c.TryMarker(o, out at);
    }
}
