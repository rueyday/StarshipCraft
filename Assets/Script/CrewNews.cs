using System;
using System.Globalization;
using System.Text;

// What the crew tells each other about the things they do together, as text and
// back, with the rules for whose word counts. No Unity in it: Validate.CheckCrew
// plays these over a fake wire. Everything read here may come from a broken or
// hostile sender, so nothing gets out of a Read that hasn't been checked.

// One moment of the fleet battle, from whoever runs it (FleetBattle).
//   WB|id|battle|term|size|legion|free|p|heading|hull|over|hp,hp,...
// `term` goes up each time somebody takes the battle over, so a pilot who comes
// back from another world with old news knows it is old.
public class BattleNews
{
    public const int MostParts = 40, Top = 1000000000; // no number so high that the next one overflows
    public int from, battle, term, size, legion, free;
    public float x, y, z, heading, hull;
    public bool over;
    public int[] hp;    // tenths, by part

    static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    public string Write()
    {
        var sb = new StringBuilder("WB|").Append(from).Append('|').Append(battle).Append('|').Append(term).Append('|').Append(size).Append('|')
            .Append(legion).Append('|').Append(free).Append('|').Append(NetSession.Vec(x, y, z)).Append('|').Append(NetSession.Num(heading)).Append('|')
            .Append(((int)(hull * 1000f)).ToString(Inv)).Append('|').Append(over ? 1 : 0).Append('|');
        for (int i = 0; i < hp.Length; i++) { if (i > 0) sb.Append(','); sb.Append(hp[i]); }
        return sb.ToString();
    }

    public static BattleNews Read(string[] f)
    {
        var n = new BattleNews();
        int hull, over;
        if (f.Length < 12 || !int.TryParse(f[1], out n.from) || !int.TryParse(f[2], out n.battle) || !int.TryParse(f[3], out n.term) ||
            !int.TryParse(f[4], out n.size) || !int.TryParse(f[5], out n.legion) || !int.TryParse(f[6], out n.free) ||
            !NetSession.ParseVec(f[7], out n.x, out n.y, out n.z) || !NetSession.Number(f[8], out n.heading) ||
            !int.TryParse(f[9], out hull) || !int.TryParse(f[10], out over)) return null;
        if (n.battle < 1 || n.battle > Top || n.term < 1 || n.term > Top || n.size < 0 || n.size > 2 || n.legion < 0 || n.free < 0) return null;
        if (!(Math.Abs(n.x) < 1e5f && Math.Abs(n.y) < 1e5f && Math.Abs(n.z) < 1e5f && Math.Abs(n.heading) < 1e4f)) return null;
        n.hull = Math.Max(0, Math.Min(1000, hull)) / 1000f;
        n.over = over != 0;
        string[] hp = f[11].Split(',');
        if (hp.Length > MostParts) return null;
        n.hp = new int[hp.Length];
        for (int i = 0; i < hp.Length; i++) if (!int.TryParse(hp[i], out n.hp[i])) return null;
        return n;
    }

    // Two pilots may each think they run it: the newer battle wins, then the
    // later handover, then the lower number.
    public static bool Beats(int battle, int term, int from, int hadBattle, int hadTerm, int hadFrom)
        => battle != hadBattle ? battle > hadBattle : term != hadTerm ? term > hadTerm : from <= hadFrom;

    // The next battle's number: later than every other, and never two alike.
    public static int Next(int last, int pilot) => (last / 1000 + 1) * 1000 + Math.Max(0, pilot) % 1000;
}

// A friend's guild contract. It is made from two numbers (Contracts.Generate),
// so those are all that travel.
//   CT|id|seed|level|state|step|tally
public class ContractNews
{
    public const int Dropped = 0, Flying = 1, Paid = 2;
    public int from, seed, level, state, step, tally;

    public string Write() => "CT|" + from + "|" + seed + "|" + level + "|" + state + "|" + step + "|" + tally;

    public static ContractNews Read(string[] f)
    {
        var n = new ContractNews();
        return f.Length >= 7 && int.TryParse(f[1], out n.from) && int.TryParse(f[2], out n.seed) && int.TryParse(f[3], out n.level) &&
               int.TryParse(f[4], out n.state) && int.TryParse(f[5], out n.step) && int.TryParse(f[6], out n.tally) &&
               n.seed > 0 && n.seed < 200000 && n.level >= 1 && n.level <= 99 && n.state >= Dropped && n.state <= Paid && n.step >= 0 && n.tally >= 0 ? n : null;
    }
}

// A friend's job on a world (Jobs).
//   JB|id|zone|index|state|tally|done bits
public class JobNews
{
    public int from, index, state, tally, done;   // state as a contract's
    public string zone;

    public string Write() => "JB|" + from + "|" + zone + "|" + index + "|" + state + "|" + tally + "|" + done;

    public static JobNews Read(string[] f)
    {
        var n = new JobNews();
        if (f.Length < 7 || !int.TryParse(f[1], out n.from) || !int.TryParse(f[3], out n.index) || !int.TryParse(f[4], out n.state) ||
            !int.TryParse(f[5], out n.tally) || !int.TryParse(f[6], out n.done)) return null;
        n.zone = f[2];
        return n.index >= 0 && n.state >= ContractNews.Dropped && n.state <= ContractNews.Paid && n.tally >= 0 ? n : null;
    }
}
