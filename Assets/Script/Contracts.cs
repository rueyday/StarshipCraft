using System.Collections.Generic;
using UnityEngine;

// Guild contracts: generated jobs for Free Flight, run on the campaign's own
// objective engine (Campaign.StartContract) and paid into the profile. Three
// sit on the board in the shipyard; finishing one rolls a new one into its
// slot. Pure data and a seeded System.Random, so the validator can roll a
// few hundred boards without Unity and check every one the way it checks
// the story.
//
// Anchors must be names Campaign.ResolveAnchor knows: CARRIER, the three
// deep-field POIs in upper case, and planet names as PlanetDefs spell them.
// Surface offsets stay inside a quarter of the smallest loop (Vessa, 4 km).
public static class Contracts
{
    public const int Slots = 3;
    const string KeySeed = "contract_seed";

    public static readonly string[] Pois = { "SHATTER FIELD", "THE SPINDLE", "THE GRAVEYARD" };
    public static readonly string[] Planets = { "Korrath", "Vessa", "Titanhold", "Emberfall", "Lumen Vash", "Umbra Vash" };

    public static readonly List<Mission> Board = new List<Mission>();
    static int seed = -1;

    // Fill empty slots. Called when the shipyard opens.
    public static void Ensure(int level)
    {
        if (seed < 0) seed = PlayerPrefs.GetInt(KeySeed, 1);
        while (Board.Count < Slots) Board.Add(Roll(level));
        PlayerPrefs.SetInt(KeySeed, seed);
    }

    // A contract is made from two numbers, which is all a friend needs to see it too.
    static readonly Dictionary<Mission, Vector2Int> made = new Dictionary<Mission, Vector2Int>();

    static Mission Roll(int level)
    {
        var from = new Vector2Int(seed++, level);
        var m = Generate(from.x, from.y);
        made[m] = from;
        return m;
    }

    public static bool MadeFrom(Mission m, out int seed, out int level)
    {
        Vector2Int from = Vector2Int.zero;
        bool known = m != null && made.TryGetValue(m, out from);
        seed = from.x;
        level = from.y;
        return known;
    }

    // A contract was finished (or abandoned): roll a fresh one into its slot.
    public static void Replace(Mission m, int level)
    {
        int i = Board.IndexOf(m);
        if (i < 0) return;
        Board[i] = Roll(level);
        PlayerPrefs.SetInt(KeySeed, seed);
    }

    enum Kind { Bounty, Salvage, Courier, Patrol, Escort, Hunt }

    public static Mission Generate(int seed, int level)
    {
        var rng = new System.Random(seed * 7919 + 13);
        level = Mathf.Clamp(level, 1, Progression.MaxLevel);
        // Hunts (a capital hull for a big purse) only once you can hurt one.
        int kinds = level >= 6 ? 6 : 5;
        var kind = (Kind)rng.Next(kinds);
        int n = 2 + level / 3;                 // kills / rocks
        int live = Mathf.Clamp(1 + level / 3, 1, 5);
        bool heavy = level >= 6 && rng.Next(3) == 0;
        string poi = Pois[rng.Next(Pois.Length)];
        string planet = Planets[rng.Next(Planets.Length)];
        // Titanhold's ring eats hulls; the Guild doesn't send rookies there.
        if (planet == "Titanhold" && level < 5) planet = "Korrath";
        string code = "C-" + (seed % 900 + 100);
        var m = new Mission { code = code, intro = null, outro = null };
        var objs = new List<Objective>();

        switch (kind)
        {
            case Kind.Bounty:
                m.title = "BOUNTY: " + n + " RAIDERS AT " + poi;
                m.brief = "The Guild pays per hull. Raiders are holed up at " + Title(poi) + ".";
                m.minutes = 6 + n;
                m.intro = new[] { "BODE|Bounty board says " + n + " raiders at " + Title(poi) + ". Bring back nothing but the receipt." };
                objs.Add(new Objective { kind = ObjKind.Goto, text = "Reach " + Title(poi), anchor = poi, radius = 700f });
                objs.Add(new Objective { kind = ObjKind.Kill, text = "Destroy " + n + " raiders", count = n, enemies = live, heavyWaves = heavy, anchor = poi });
                m.outro = new[] { "BODE|Receipt's in. Pay's on your slate." };
                break;

            case Kind.Salvage:
                m.title = "SALVAGE: " + (n + 2) + " ROCKS AT " + poi;
                m.brief = "Nickel-iron out at " + Title(poi) + ". Break it, bring the dust home.";
                m.minutes = 6 + n;
                m.intro = new[] { "MAB|Rocks at " + Title(poi) + ". Break " + (n + 2) + " and get home under twenty kilometres an hour. You know the drill." };
                objs.Add(new Objective { kind = ObjKind.Goto, text = "Reach " + Title(poi), anchor = poi, radius = 700f });
                objs.Add(new Objective { kind = ObjKind.Mine, text = "Break up " + (n + 2) + " asteroids", count = n + 2, enemies = Mathf.Max(0, live - 1), anchor = poi });
                objs.Add(new Objective { kind = ObjKind.Land, text = "Set down on the carrier's pad" });
                m.outro = new[] { "MAB|That's money. Don't spend it on paint." };
                break;

            case Kind.Courier:
            {
                m.title = "COURIER RUN: " + planet.ToUpper();
                m.brief = "A sealed crate for a ground station on " + planet + ". Land, hand it over, come home.";
                m.minutes = 9;
                float ang = (float)(rng.NextDouble() * Mathf.PI * 2f);
                float r = 500f + (float)rng.NextDouble() * 350f; // inside Vessa's quarter loop
                var drop = new Vector3(Mathf.Cos(ang) * r, 60f, Mathf.Sin(ang) * r);
                m.intro = new[] { "BODE|Crate's aboard. Ground station on " + planet + " wants it by hand. Through the clouds, find the beacon, set down." };
                objs.Add(new Objective { kind = ObjKind.Goto, text = "Fly into " + planet + "'s cloud shell", anchor = planet, radius = 300f });
                objs.Add(new Objective { kind = ObjKind.Goto, text = "Find the ground station", zone = planet, anchor = planet, offset = drop, radius = 320f, enemies = Mathf.Max(0, live - 1) });
                objs.Add(new Objective { kind = ObjKind.Land, text = "Set down at the station", zone = planet, anchor = planet, offset = drop });
                // You pop out at the cloud shell + 150 m; Titanhold's shell is
                // the widest (~5.3 km), so the radius must clear that.
                objs.Add(new Objective { kind = ObjKind.Goto, text = "Climb out to open space", anchor = planet, radius = 6000f });
                objs.Add(new Objective { kind = ObjKind.Land, text = "Recover to the carrier" });
                m.outro = new[] { "BODE|Signed for. Whatever it was." };
                break;
            }

            case Kind.Patrol:
            {
                float hold = 60f + level * 10f;
                m.title = "PATROL: HOLD " + poi;
                m.brief = "Hold station at " + Title(poi) + " for " + Mathf.RoundToInt(hold) + " seconds while the Guild's surveyors work.";
                m.minutes = 7;
                m.intro = new[] { "MAB|Surveyors need " + Mathf.RoundToInt(hold) + " seconds of quiet at " + Title(poi) + ". Give it to them." };
                objs.Add(new Objective { kind = ObjKind.Goto, text = "Reach " + Title(poi), anchor = poi, radius = 700f });
                objs.Add(new Objective { kind = ObjKind.Defend, text = "Hold station over the surveyors", time = hold, enemies = live, heavyWaves = heavy, anchor = poi, radius = 500f });
                m.outro = new[] { "MAB|Survey's done. They say thank you, in the way surveyors do." };
                break;
            }

            case Kind.Escort:
                m.title = "ESCORT: HAULER TO " + poi;
                m.brief = "An ore hauler with no guns needs walking out to " + Title(poi) + ".";
                m.minutes = 8;
                m.intro = new[] { "MAB|Hauler's slow, fat and loud. Keep anything with a gun away from it until it reaches " + Title(poi) + "." };
                objs.Add(new Objective { kind = ObjKind.Goto, text = "Meet the hauler off the carrier", anchor = "CARRIER", offset = new Vector3(0f, 0f, 900f), radius = 320f });
                objs.Add(new Objective { kind = ObjKind.Escort, text = "Escort the hauler to " + Title(poi), escortName = "Hauler", anchor = poi, radius = 320f, enemies = live });
                m.outro = new[] { "GRINDSTONE|Made it. Didn't think we would. Thanks, pilot." };
                break;

            default: // Hunt
                m.title = "HUNT: FOUNDRY BATTERY AT " + poi;
                m.brief = "A Foundry capital hull is parked at " + Title(poi) + ". The Guild wants it gone and will pay like it.";
                m.minutes = 12;
                m.bonusCredits = 300;
                m.intro = new[] { "BODE|Capital hull at " + Title(poi) + ". Engines first, then shields, then the guns. Don't be brave about the order." };
                objs.Add(new Objective { kind = ObjKind.Goto, text = "Reach " + Title(poi), anchor = poi, radius = 700f });
                objs.Add(new Objective { kind = ObjKind.Kill, text = "Destroy the Foundry battery", count = 1, boss = "FOUNDRY", enemies = live, heavyWaves = true, anchor = poi });
                m.outro = new[] { "BODE|That's a hull the Foundry won't be issuing. Big purse on this one." };
                break;
        }

        m.bonusCredits += 40 + level * 25;
        m.objectives = objs.ToArray();
        return m;
    }

    static string Title(string poi)
    {
        // "THE GRAVEYARD" → "the Graveyard", "SHATTER FIELD" → "the Shatter Field"
        string[] w = poi.ToLower().Split(' ');
        for (int i = 0; i < w.Length; i++)
            if (w[i] != "the") w[i] = char.ToUpper(w[i][0]) + w[i].Substring(1);
        string s = string.Join(" ", w);
        return s.StartsWith("the ") ? s : "the " + s;
    }
}
