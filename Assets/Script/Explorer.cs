using System.Collections.Generic;
using UnityEngine;

// Charting a world: every region, city, site and named rock you reach for the
// first time is announced, paid for, and stays on the map. What has been found
// is one campaign flag per world, "SEEN:<world>:<hex bits>", so saves and save
// codes carry it. A place's bit is its position in Finds: append, never reorder.
public class Explorer : MonoBehaviour
{
    public class Find
    {
        public string name;
        public Vector2 home;
        public float reach;    // metres; 0 = a region, entered rather than reached
        public Region region;
        public Site site;
        public Landmark mark;
        public bool seen;
        public int pay;
    }

    public readonly List<Find> Finds = new List<Find>();
    public int Seen { get; private set; }
    public string Tally { get; private set; } = "";
    public const int Bonus = 1000;

    SurfaceWorld world;
    string key;
    Region here;
    float lookT = 1.5f, quiet;

    public static Explorer Create(SurfaceWorld world, PlanetDef def)
    {
        var go = new GameObject("Explorer");
        go.transform.SetParent(world.transform, false);
        var e = go.AddComponent<Explorer>();
        e.world = world;
        e.key = "SEEN:" + def.name + ":";
        foreach (var r in world.Regions) e.Finds.Add(new Find { name = r.Name, home = r.Home, region = r, pay = 15 });
        foreach (var t in world.Towns)
            if (t.Size == Settlement.Rank.Capital || t.Size == Settlement.Rank.City) e.Finds.Add(new Find { name = t.Name, home = t.Home, reach = t.Radius + 260f, pay = 40 });
        foreach (var s in world.Sites) e.Finds.Add(new Find { name = s.Name, home = s.Home, reach = s.Radius + 130f, site = s, pay = 30 });
        foreach (var l in world.Landmarks)
            if (l.Form != Landmark.Shape.Arch) e.Finds.Add(new Find { name = l.Name, home = l.Home, reach = l.Radius + 100f, mark = l, pay = 20 });
        e.Load();
        return e;
    }

    public bool Known(Site s) { foreach (var f in Finds) if (f.site == s) return f.seen; return true; }
    public bool Known(Region r) { foreach (var f in Finds) if (f.region == r) return f.seen; return true; }

    void Load()
    {
        string bits = Campaign.FlagWith(key);
        for (int i = 0; i < Finds.Count; i++)
        {
            int at = i / 4;
            Finds[i].seen = at < bits.Length && (System.Convert.ToInt32(bits.Substring(at, 1), 16) >> (i % 4) & 1) == 1;
        }
        Count();
    }

    void Count()
    {
        Seen = 0;
        foreach (var f in Finds) if (f.seen) Seen++;
        Tally = "CHARTED " + Seen + " / " + Finds.Count;
    }

    void Save()
    {
        var text = new System.Text.StringBuilder();
        for (int i = 0; i < Finds.Count; i += 4)
        {
            int four = 0;
            for (int b = 0; b < 4 && i + b < Finds.Count; b++) if (Finds[i + b].seen) four |= 1 << b;
            text.Append(four.ToString("X"));
        }
        Campaign.SwapFlag(key, text.ToString());
    }

    void Update()
    {
        var gm = GameManager.Instance;
        if (gm == null || gm.Focus == null || gm.Surface != world || gm.InTransit) return;
        lookT -= Time.deltaTime;
        quiet -= Time.deltaTime;
        if (lookT > 0f) return;
        lookT = 0.35f;
        // Missions talk over this, and a job's own messages matter more.
        if (Campaign.Instance != null && Campaign.Instance.Active) return;
        Look(gm, gm.Focus.position);
    }

    public void Look(GameManager gm, Vector3 me)
    {
        var at = new Vector2(me.x - world.Center.x, me.z - world.Center.z);
        Find found = null;
        foreach (var f in Finds)
            if (!f.seen && f.reach > 0f && world.Flat(at - f.home).sqrMagnitude < f.reach * f.reach) { found = f; break; }
        var now = world.RegionAt(me);
        if (found == null && now != here)
            foreach (var f in Finds) if (f.region == now && !f.seen) { found = f; break; }
        if (found == null)
        {
            if (now == here) return;
            here = now;
            if (quiet > 0f) return;
            quiet = 25f; // crossing borders at full burn shouldn't read like a timetable
            gm.AnnounceMsg(now.Name);
            return;
        }
        if (found.region != null) here = now;
        found.seen = true;
        quiet = 12f;
        Count();
        int level = Progression.OnJob(found.pay / 5, found.pay);
        bool all = Seen == Finds.Count;
        gm.AnnounceMsg(all ? "WHOLE WORLD CHARTED  +" + Bonus : "DISCOVERED — " + found.name + "  +" + found.pay);
        if (all) level = Mathf.Max(level, Progression.OnJob(Bonus / 5, Bonus));
        SFX.Ui(SFX.Id.Confirm, 0.7f, all ? 0.8f : 1.25f);
        gm.OnLevelUp(level);
        Save();
    }
}
