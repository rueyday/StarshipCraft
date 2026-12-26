using System.Collections.Generic;
using UnityEngine;

// What things are made of. Data only.
//
// Raw: what a pilot picks up out there. Material: what the bench makes of it,
// and what a hull block can then be built from (BlockDef.mat). Making one once
// is learning how: from then on it can be placed as often as you like. The ones
// without a recipe are known from the start.
//
// Ship codes and saves store the numbers, so new ones go on the END of each table.
public enum Family { Metal, Stone, Wood, Glass, Glow, Paint, Exotic }

// How the surface is drawn (FX makes one texture for each).
public enum Grain { Armor, Brick, Brushed, Checker, Circuit, Cloth, Crack, Crumple, Crystal, Grate, Hazard, Ice, Layered, Leather, Marble, Paint, Panel, Plate, Scale, Smooth, Stone, Weave, Wood }

public class Raw
{
    public string name, where;
    public Color color;
    public Raw(string n, Color c, string w) { name = n; color = c; where = w; }
}

public class Mat
{
    public int id;                  // its place in the table; 0 is the plain alloy
    public string name, line;
    public Family family;
    public Color color;
    public Grain grain;
    public float tile, metal, smooth, glow, alpha; // glow 0-3; alpha under 1 is seen through
    public float mass;              // a whole block of it
    public int hits, cost;          // what it takes to break one; credits to place one
    public int[] raw, need;         // the recipe, side by side
    public bool Free => raw.Length == 0;
}

public static class Mats
{
    static Color C(float r, float g, float b) => new Color(r, g, b);

    public static readonly Raw[] Raws =
    {
        new Raw("Iron ore", C(0.62f, 0.45f, 0.36f), "Any asteroid"),
        new Raw("Nickel", C(0.72f, 0.72f, 0.66f), "The Shatter Field, and slag on Titanhold"),
        new Raw("Carbon", C(0.2f, 0.2f, 0.23f), "Any asteroid"),
        new Raw("Silica", C(0.86f, 0.84f, 0.76f), "Any asteroid, and any ground you blast"),
        new Raw("Titanium", C(0.7f, 0.76f, 0.84f), "Asteroids at the Spindle"),
        new Raw("Copper", C(0.86f, 0.5f, 0.3f), "Copper seams on Korrath"),
        new Raw("Timber", C(0.55f, 0.37f, 0.2f), "Trees on Korrath and Vessa"),
        new Raw("Stone", C(0.55f, 0.55f, 0.53f), "The ground on any world"),
        new Raw("Basalt", C(0.22f, 0.21f, 0.22f), "Rock columns on Emberfall"),
        new Raw("Obsidian", C(0.12f, 0.09f, 0.16f), "Emberfall, by the lava"),
        new Raw("Deep ice", C(0.62f, 0.86f, 0.96f), "Blue ice on Vessa"),
        new Raw("Wyrm scale", C(0.24f, 0.42f, 0.52f), "The Hollow Tide, under Vessa's snow"),
        new Raw("Rust sand", C(0.72f, 0.42f, 0.22f), "Desert roses on Titanhold"),
        new Raw("Walker plate", C(0.38f, 0.14f, 0.12f), "The Indemnity, on Titanhold"),
        new Raw("Resonant crystal", C(0.5f, 0.9f, 0.85f), "Singing crystal on Lumen Vash"),
        new Raw("Glowcap", C(0.55f, 0.95f, 0.7f), "Glowing plants on Lumen Vash"),
        new Raw("Quiet stone", C(0.3f, 0.29f, 0.34f), "The ground on Umbra Vash"),
        new Raw("Old bone", C(0.85f, 0.8f, 0.68f), "Bones on Umbra Vash"),
        new Raw("Scrap", C(0.5f, 0.48f, 0.46f), "Wrecked ships and broken buildings"),
        new Raw("Circuitry", C(0.3f, 0.7f, 0.45f), "Raiders you shoot down, and city buildings"),
        new Raw("Gold", C(1f, 0.78f, 0.3f), "Asteroids in the Graveyard, now and then"),
        new Raw("Sunglass", C(1f, 0.72f, 0.35f), "Dock at Parasol, by the sun"),
        new Raw("Fibre", C(0.6f, 0.68f, 0.36f), "Plants on any living world"),
        new Raw("Pigment", C(0.85f, 0.3f, 0.55f), "Flowers on Korrath and Lumen Vash"),
        new Raw("Cobalt", C(0.25f, 0.4f, 0.85f), "The Graveyard, and ice quartz on Vessa"),
    };

    static readonly List<Mat> all = new List<Mat>();
    public static int Count => all.Count;      // the plain alloy included
    public static Mat Of(int id) => all[id > 0 && id < all.Count ? id : 0];

    static Mats()
    {
        // The hull as it always was: its marks decide what it weighs and takes.
        Add("Ship alloy", Family.Metal, C(0.46f, 0.54f, 0.66f), Grain.Plate, 1f, 0.75f, 0.7f, 0f, 1f, 1f, 1, 0, "", "The yard's own. Comes in three marks.");
        Add("Steel", Family.Metal, C(0.62f, 0.65f, 0.7f), Grain.Brushed, 1f, 0.9f, 0.7f, 0f, 1f, 1.1f, 1, 0, "", "Clean, plain and strong enough.");
        Add("Riveted steel", Family.Metal, C(0.5f, 0.53f, 0.58f), Grain.Plate, 1f, 0.8f, 0.55f, 0f, 1f, 1.2f, 1, 0, "Iron ore 4", "Rows of rivets, like a real yard.");
        Add("Tread plate", Family.Metal, C(0.42f, 0.43f, 0.46f), Grain.Grate, 1f, 0.85f, 0.5f, 0f, 1f, 1.2f, 1, 0, "Iron ore 3,Scrap 2", "Won't let your boots slip.");
        Add("Black iron", Family.Metal, C(0.12f, 0.12f, 0.13f), Grain.Armor, 1f, 0.75f, 0.4f, 0f, 1f, 1.7f, 2, 10, "Iron ore 8,Carbon 4", "Heavy, and takes a second hit.");
        Add("Gunmetal", Family.Metal, C(0.24f, 0.26f, 0.3f), Grain.Panel, 1f, 0.9f, 0.72f, 0f, 1f, 1.3f, 2, 20, "Iron ore 6,Nickel 4", "Dark, smooth and serious.");
        Add("Chrome", Family.Metal, C(0.92f, 0.94f, 0.96f), Grain.Smooth, 1f, 1f, 0.96f, 0f, 1f, 1.2f, 1, 0, "Nickel 8,Silica 2", "A mirror you can fly.");
        Add("Copper plate", Family.Metal, C(0.86f, 0.46f, 0.28f), Grain.Brushed, 1f, 0.95f, 0.75f, 0f, 1f, 1.2f, 1, 0, "Copper 5", "Warm and bright.");
        Add("Green copper", Family.Metal, C(0.36f, 0.62f, 0.52f), Grain.Plate, 1f, 0.45f, 0.35f, 0f, 1f, 1.2f, 1, 0, "Copper 5,Deep ice 2", "Copper left out in the weather.");
        Add("Brass", Family.Metal, C(0.84f, 0.65f, 0.3f), Grain.Brushed, 1f, 0.95f, 0.8f, 0f, 1f, 1.2f, 1, 0, "Copper 4,Nickel 2", "For ships with portholes.");
        Add("Gold leaf", Family.Metal, C(1f, 0.76f, 0.32f), Grain.Smooth, 1f, 1f, 0.88f, 0f, 1f, 1.6f, 1, 15, "Gold 3", "Nobody needs it. Everybody looks.");
        Add("Titanium", Family.Metal, C(0.7f, 0.74f, 0.8f), Grain.Panel, 1f, 0.92f, 0.78f, 0f, 1f, 0.7f, 2, 40, "Titanium 8", "Lighter than hull and twice as tough.");
        Add("Cobalt steel", Family.Metal, C(0.2f, 0.33f, 0.68f), Grain.Panel, 1f, 0.92f, 0.8f, 0f, 1f, 1.2f, 3, 60, "Cobalt 5,Iron ore 6", "Blue right through, and hard.");
        Add("Rust plate", Family.Metal, C(0.6f, 0.31f, 0.17f), Grain.Plate, 1f, 0.35f, 0.2f, 0f, 1f, 1.1f, 1, 0, "Rust sand 4,Scrap 2", "It has been places.");
        Add("Fieldstone", Family.Stone, C(0.56f, 0.55f, 0.52f), Grain.Stone, 1f, 0f, 0.18f, 0f, 1f, 1.8f, 2, 0, "Stone 6", "Why not? It's space.");
        Add("Stone brick", Family.Stone, C(0.62f, 0.6f, 0.57f), Grain.Brick, 1f, 0f, 0.2f, 0f, 1f, 1.8f, 2, 0, "Stone 8", "For flying castles.");
        Add("Red brick", Family.Stone, C(0.62f, 0.28f, 0.2f), Grain.Brick, 1f, 0f, 0.2f, 0f, 1f, 1.7f, 1, 0, "Stone 4,Rust sand 3", "Somebody's house, once.");
        Add("Concrete", Family.Stone, C(0.68f, 0.68f, 0.66f), Grain.Stone, 2f, 0f, 0.12f, 0f, 1f, 1.9f, 2, 0, "Stone 5,Silica 3", "Grey. Reliable. Grey.");
        Add("Sandstone", Family.Stone, C(0.82f, 0.65f, 0.42f), Grain.Layered, 1f, 0f, 0.15f, 0f, 1f, 1.6f, 1, 0, "Rust sand 5,Silica 2", "Cut from the mesas.");
        Add("Marble", Family.Stone, C(0.93f, 0.92f, 0.9f), Grain.Marble, 1f, 0.05f, 0.85f, 0f, 1f, 1.8f, 1, 0, "Stone 6,Silica 6", "White, with grey rivers in it.");
        Add("Basalt", Family.Stone, C(0.23f, 0.22f, 0.24f), Grain.Layered, 1f, 0.05f, 0.3f, 0f, 1f, 1.9f, 3, 20, "Basalt 8", "Columns from the lava coast.");
        Add("Obsidian", Family.Stone, C(0.07f, 0.05f, 0.1f), Grain.Smooth, 1f, 0.3f, 0.97f, 0f, 1f, 1.8f, 3, 30, "Obsidian 6", "Volcano glass, sharp and black.");
        Add("Quiet stone", Family.Stone, C(0.27f, 0.26f, 0.31f), Grain.Stone, 1f, 0f, 0.1f, 0f, 1f, 2.2f, 4, 45, "Quiet stone 8", "Umbra Vash. It seems to listen.");
        Add("Planks", Family.Wood, C(0.68f, 0.47f, 0.27f), Grain.Wood, 1f, 0f, 0.25f, 0f, 1f, 0.6f, 1, 0, "", "Light and warm.");
        Add("Dark timber", Family.Wood, C(0.32f, 0.19f, 0.11f), Grain.Wood, 1f, 0f, 0.32f, 0f, 1f, 0.7f, 1, 0, "Timber 5,Carbon 1", "Old ships smelled of this.");
        Add("Frost pine", Family.Wood, C(0.8f, 0.78f, 0.7f), Grain.Wood, 1f, 0f, 0.28f, 0f, 1f, 0.6f, 1, 0, "Timber 5,Deep ice 1", "Pale wood from Vessa.");
        Add("Red lacquer", Family.Wood, C(0.6f, 0.08f, 0.06f), Grain.Wood, 1f, 0.05f, 0.85f, 0f, 1f, 0.7f, 1, 0, "Timber 4,Pigment 2", "Many coats, much patience.");
        Add("Canvas", Family.Wood, C(0.85f, 0.8f, 0.68f), Grain.Cloth, 2f, 0f, 0.06f, 0f, 1f, 0.3f, 1, 0, "Fibre 6", "Sails and awnings. Nearly nothing to carry.");
        Add("Leather", Family.Wood, C(0.42f, 0.24f, 0.13f), Grain.Leather, 2f, 0f, 0.35f, 0f, 1f, 0.5f, 1, 0, "Fibre 5,Pigment 1", "For a comfortable bridge.");
        Add("Bone", Family.Wood, C(0.88f, 0.84f, 0.72f), Grain.Stone, 1f, 0f, 0.4f, 0f, 1f, 0.9f, 2, 15, "Old bone 5", "Something large left it.");
        Add("Wyrm scale", Family.Wood, C(0.18f, 0.4f, 0.52f), Grain.Scale, 1f, 0.55f, 0.8f, 0f, 1f, 0.9f, 4, 90, "Wyrm scale 4", "Light as wood, tougher than plate.");
        Add("Glass", Family.Glass, C(0.8f, 0.95f, 1f), Grain.Smooth, 1f, 0f, 0.96f, 0f, 0.24f, 0.6f, 1, 0, "", "See the stars through it.");
        Add("Smoked glass", Family.Glass, C(0.12f, 0.13f, 0.16f), Grain.Smooth, 1f, 0f, 0.96f, 0f, 0.62f, 0.6f, 1, 0, "Silica 5,Carbon 1", "Nobody sees in.");
        Add("Blue glass", Family.Glass, C(0.2f, 0.5f, 1f), Grain.Smooth, 1f, 0f, 0.96f, 0f, 0.4f, 0.6f, 1, 0, "Silica 5,Cobalt 1", "A piece of clear sky.");
        Add("Amber glass", Family.Glass, C(1f, 0.6f, 0.15f), Grain.Smooth, 1f, 0f, 0.96f, 0f, 0.45f, 0.6f, 1, 0, "Silica 5,Pigment 1", "Evening, all day.");
        Add("Rose glass", Family.Glass, C(1f, 0.42f, 0.6f), Grain.Smooth, 1f, 0f, 0.96f, 0f, 0.42f, 0.6f, 1, 0, "Silica 4,Pigment 2", "See the war through it.");
        Add("Green glass", Family.Glass, C(0.25f, 0.9f, 0.5f), Grain.Smooth, 1f, 0f, 0.96f, 0f, 0.42f, 0.6f, 1, 0, "Silica 5,Copper 1", "Bottle green.");
        Add("Ice", Family.Glass, C(0.66f, 0.88f, 0.98f), Grain.Ice, 1f, 0f, 0.92f, 0f, 0.66f, 0.7f, 1, 0, "Deep ice 4", "Keep it away from the sun.");
        Add("Resonant crystal", Family.Glass, C(0.35f, 0.95f, 0.88f), Grain.Crystal, 1f, 0.1f, 0.95f, 1f, 0.7f, 0.8f, 2, 35, "Resonant crystal 5", "It hums when you fly fast.");
        Add("Sunglass", Family.Glass, C(1f, 0.7f, 0.3f), Grain.Crystal, 1f, 0.2f, 0.95f, 1f, 0.75f, 0.8f, 3, 60, "Sunglass 4,Silica 4", "Poured in the light of the mirror.");
        Add("White lamp", Family.Glow, C(1f, 0.97f, 0.9f), Grain.Smooth, 1f, 0f, 0.6f, 3f, 1f, 0.6f, 1, 0, "", "A block of light.");
        Add("Amber lamp", Family.Glow, C(1f, 0.62f, 0.2f), Grain.Smooth, 1f, 0f, 0.6f, 3f, 1f, 0.6f, 1, 0, "Silica 3,Circuitry 1", "Like a window at night.");
        Add("Cyan lamp", Family.Glow, C(0.25f, 0.9f, 1f), Grain.Smooth, 1f, 0f, 0.6f, 3f, 1f, 0.6f, 1, 0, "Silica 3,Circuitry 1", "The Reach's own colour.");
        Add("Red lamp", Family.Glow, C(1f, 0.14f, 0.1f), Grain.Smooth, 1f, 0f, 0.6f, 3f, 1f, 0.6f, 1, 0, "Silica 3,Circuitry 1", "Port side, or a warning.");
        Add("Green lamp", Family.Glow, C(0.2f, 1f, 0.4f), Grain.Smooth, 1f, 0f, 0.6f, 3f, 1f, 0.6f, 1, 0, "Silica 3,Circuitry 1", "Starboard side.");
        Add("Violet lamp", Family.Glow, C(0.65f, 0.3f, 1f), Grain.Smooth, 1f, 0f, 0.6f, 3f, 1f, 0.6f, 1, 0, "Silica 3,Circuitry 1", "The colour of a gate.");
        Add("Glowcap", Family.Glow, C(0.4f, 0.95f, 0.65f), Grain.Leather, 1f, 0f, 0.5f, 2f, 1f, 0.4f, 1, 0, "Glowcap 4", "It is still growing, a little.");
        Add("Lava glass", Family.Glow, C(1f, 0.35f, 0.08f), Grain.Crack, 1f, 0.1f, 0.6f, 2f, 1f, 1.5f, 2, 20, "Obsidian 3,Basalt 4", "Cracked black, and hot inside.");
        Add("White paint", Family.Paint, C(0.92f, 0.92f, 0.92f), Grain.Paint, 1f, 0.1f, 0.72f, 0f, 1f, 1f, 1, 0, "", "A blank page.");
        Add("Black paint", Family.Paint, C(0.05f, 0.05f, 0.06f), Grain.Paint, 1f, 0.1f, 0.72f, 0f, 1f, 1f, 1, 0, "", "For flying quietly.");
        Add("Red paint", Family.Paint, C(0.78f, 0.08f, 0.07f), Grain.Paint, 1f, 0.1f, 0.72f, 0f, 1f, 1f, 1, 0, "", "Goes faster. Probably.");
        Add("Orange paint", Family.Paint, C(0.95f, 0.42f, 0.06f), Grain.Paint, 1f, 0.1f, 0.72f, 0f, 1f, 1f, 1, 0, "Pigment 1,Iron ore 1", "Easy to find in the dark.");
        Add("Yellow paint", Family.Paint, C(0.96f, 0.78f, 0.08f), Grain.Paint, 1f, 0.1f, 0.72f, 0f, 1f, 1f, 1, 0, "Pigment 1,Silica 1", "Digger yellow.");
        Add("Green paint", Family.Paint, C(0.12f, 0.5f, 0.2f), Grain.Paint, 1f, 0.1f, 0.72f, 0f, 1f, 1f, 1, 0, "Pigment 1,Copper 1", "Old cargo green.");
        Add("Teal paint", Family.Paint, C(0.06f, 0.52f, 0.54f), Grain.Paint, 1f, 0.1f, 0.72f, 0f, 1f, 1f, 1, 0, "Pigment 1,Copper 1", "Between a lake and the sky.");
        Add("Blue paint", Family.Paint, C(0.08f, 0.24f, 0.74f), Grain.Paint, 1f, 0.1f, 0.72f, 0f, 1f, 1f, 1, 0, "", "Concord blue.");
        Add("Purple paint", Family.Paint, C(0.38f, 0.12f, 0.62f), Grain.Paint, 1f, 0.1f, 0.72f, 0f, 1f, 1f, 1, 0, "Pigment 2", "Expensive, once.");
        Add("Pink paint", Family.Paint, C(0.95f, 0.4f, 0.62f), Grain.Paint, 1f, 0.1f, 0.72f, 0f, 1f, 1f, 1, 0, "Pigment 2,Silica 1", "Nobody expects it.");
        Add("Hazard stripes", Family.Paint, C(0.95f, 0.72f, 0.08f), Grain.Hazard, 1f, 0.3f, 0.5f, 0f, 1f, 1f, 1, 0, "Pigment 1,Carbon 1", "Mind the gap.");
        Add("Checkers", Family.Paint, C(0.95f, 0.95f, 0.95f), Grain.Checker, 1f, 0.1f, 0.7f, 0f, 1f, 1f, 1, 0, "Pigment 1,Silica 2", "For winners, and hopefuls.");
        Add("Carbon weave", Family.Exotic, C(0.14f, 0.15f, 0.17f), Grain.Weave, 2f, 0.5f, 0.82f, 0f, 1f, 0.45f, 2, 60, "Carbon 12,Fibre 6", "The lightest plate there is.");
        Add("Circuit board", Family.Exotic, C(0.07f, 0.24f, 0.16f), Grain.Circuit, 1f, 0.3f, 0.6f, 1f, 1f, 0.8f, 1, 0, "Circuitry 5,Copper 2", "Traces that blink at each other.");
        Add("Mirror foil", Family.Exotic, C(0.98f, 0.86f, 0.62f), Grain.Crumple, 1f, 1f, 0.95f, 0f, 1f, 0.3f, 1, 0, "Sunglass 2,Gold 1", "A scrap of Parasol's mirror.");
        Add("Walker armour", Family.Exotic, C(0.3f, 0.08f, 0.07f), Grain.Armor, 1f, 0.85f, 0.5f, 0f, 1f, 2.6f, 6, 130, "Walker plate 4", "Cut from the Indemnity. Nothing you own is tougher for its size.");
    }

    static void Add(string name, Family family, Color color, Grain grain, float tile, float metal, float smooth, float glow, float alpha,
                    float mass, int hits, int cost, string recipe, string line)
    {
        var m = new Mat
        {
            id = all.Count, name = name, family = family, color = color, grain = grain, tile = tile, metal = metal, smooth = smooth,
            glow = glow, alpha = alpha, mass = mass, hits = hits, cost = cost, line = line,
        };
        string[] parts = recipe.Length == 0 ? new string[0] : recipe.Split(',');
        m.raw = new int[parts.Length];
        m.need = new int[parts.Length];
        for (int i = 0; i < parts.Length; i++)
        {
            int cut = parts[i].LastIndexOf(' ');
            m.raw[i] = Find(parts[i].Substring(0, cut));
            m.need[i] = int.Parse(parts[i].Substring(cut + 1));
        }
        all.Add(m);
    }

    // -1 if there is none: Validate.cs won't have it.
    public static int Find(string raw)
    {
        for (int i = 0; i < Raws.Length; i++) if (Raws[i].name == raw) return i;
        return -1;
    }
}
