using System.Collections.Generic;
using UnityEngine;

// Ready-made ships: the designs, the numbers the shipyard quotes for them, and
// the SHIPS picker (ShipPicker, below).
//
// Hulls are drawn as text, one slice per height, seen from above with the nose
// at the top, so a silhouette can be judged right here. The digits follow the
// shipyard palette:
//
//            hull thruster rcs gun armor cannon shield reactor
//   Mk I      h      t      r   g    a      c      s       e
//   Mk II     H      T      R   G    A      C      S       E
//   Mk III    1      2      3   4    5      6      7       8      @ = the core
//
// Validate.cs holds every hull to the shipyard's own rules (in one piece,
// mirrored, thrust through the centre of mass, engines and guns not blocked)
// and to the level and price quoted here.
public class ShipPreset
{
    public readonly string name, line; // display name, one-line character
    public readonly int level, cost;   // level that unlocks every part; credits to place them all
    readonly Slice[] slices;
    ShipBlueprint built;
    ShipStats stats;

    public struct Slice
    {
        public int y, nose;      // height, and the z of the first row
        public string[] rows;    // odd width; the middle character is x = 0
    }

    public ShipPreset(string name, string line, int level, int cost, params Slice[] slices)
    {
        this.name = name; this.line = line; this.level = level; this.cost = cost;
        this.slices = slices;
    }

    // Shared: Clone() it before anything that edits.
    public ShipBlueprint Blueprint
    {
        get
        {
            if (built != null) return built;
            built = new ShipBlueprint();
            foreach (var s in slices)
                for (int r = 0; r < s.rows.Length; r++)
                    for (int c = 0; c < s.rows[r].Length; c++)
                    {
                        BlockDef def;
                        if (Parse(s.rows[r][c], out def))
                            built.AddRaw(new Vector3Int(c - s.rows[r].Length / 2, s.y, s.nose - r), def);
                    }
            return built;
        }
    }

    public ShipStats Stats => stats ?? (stats = new ShipStats(Blueprint));

    const string Mk1 = "htrgacsem", Mk2 = "HTRGACSEM", Mk3 = "123456789";
    static readonly BlockType[] Order =
    {
        BlockType.Hull, BlockType.Thruster, BlockType.Steering, BlockType.Gun,
        BlockType.Armor, BlockType.Cannon, BlockType.Shield, BlockType.Reactor, BlockType.Missile,
    };

    static bool Parse(char ch, out BlockDef def)
    {
        int mk = 1, i = Mk1.IndexOf(ch);
        if (i < 0) { mk = 2; i = Mk2.IndexOf(ch); }
        if (i < 0) { mk = 3; i = Mk3.IndexOf(ch); }
        def = i < 0 ? new BlockDef(BlockType.Core) : new BlockDef(Order[i], mk);
        return i >= 0; // '.' is empty and '@' is always there
    }
}

// What a design will fly like, from the same rules Ship.RebuildPhysics uses.
public class ShipStats
{
    public readonly float mass, accel, turn; // turn: steady degrees a second at full stick
    public readonly float offCentre;         // thrust line to centre of mass; the shipyard warns at 0.25
    public readonly Vector3 com;

    public ShipStats(ShipBlueprint bp)
    {
        float thrust = 0f, bonus = 0f;
        Vector3 tc = Vector3.zero;
        foreach (var kv in bp.Blocks)
        {
            float m = ShipBlueprint.MassOf(kv.Value);
            mass += m;
            com += (Vector3)kv.Key * m;
            bonus += ShipBlueprint.ReactorBonus(kv.Value);
            if (kv.Value.type != BlockType.Thruster) continue;
            float t = ShipBlueprint.ThrustMult(kv.Value);
            thrust += t;
            tc += (Vector3)kv.Key * t;
        }
        com /= mass;
        if (thrust > 0f) offCentre = new Vector2(tc.x / thrust - com.x, tc.y / thrust - com.y).magnitude;
        accel = 220f * thrust * (1f + Mathf.Min(1f, bonus)) / mass;

        float steer = 0.35f, pitch = 0f, yaw = 0f;
        foreach (var kv in bp.Blocks)
        {
            Vector3 d = (Vector3)kv.Key - com;
            float m = ShipBlueprint.MassOf(kv.Value);
            pitch += m * (d.y * d.y + d.z * d.z + 0.17f);
            yaw   += m * (d.x * d.x + d.z * d.z + 0.17f);
            if (kv.Value.type == BlockType.Steering)
                steer += (0.7f + 0.5f * d.magnitude) * ShipBlueprint.SteerMult(kv.Value);
        }
        // Ship.TorqueScale over the rigidbody's angular drag.
        turn = 26f * steer / 2.2f * Mathf.Rad2Deg * 2f / (pitch + yaw);
    }
}

public static class ShipPresets
{
    static ShipPreset.Slice At(int y, int nose, params string[] rows)
        => new ShipPreset.Slice { y = y, nose = nose, rows = rows };

    // The first one is what a new pilot is handed. Keep them in level order.
    public static readonly ShipPreset[] All =
    {
        new ShipPreset("KESTREL", "Arrowhead interceptor.", 1, 0,
            At(0, 3, "...g...",
                     "...h...",
                     "..rhr..",
                     "..h@h..",
                     ".ghhhg.",
                     "hhttthh",
                     "r.....r"),
            At(1, -1, "...h...",
                      ".h.t.h.",
                      ".h...h."),
            At(-1, 0, "...r...",
                      "...r...")),

        new ShipPreset("SALTIRE", "Four wings, five guns.", 1, 0,
            At(0, 3, "...g...",
                     "..rhr..",
                     "...h...",
                     "...@...",
                     "..hhh..",
                     "..t.t.."),
            At(1, -1, ".hhhhh.",
                      "..trt.."),
            At(-1, -1, ".hhhhh.",
                       "..trt.."),
            At(2, 0, "g.....g",
                     "hh...hh",
                     "r.....r"),
            At(-2, 0, "g.....g",
                      "hh...hh",
                      "r.....r")),

        new ShipPreset("STILETTO", "A needle built to race.", 1, 0,
            At(0, 5, "..g..",
                     "..h..",
                     "..h..",
                     ".rhr.",
                     "..h..",
                     "rh@hr",
                     "hhhhh",
                     "t.t.t"),
            At(1, 0, "..h..",
                     "..h..",
                     "..t.."),
            At(-1, 0, "..h..",
                      "..h..",
                      "..t.."),
            At(2, -1, "..h..",
                      "..r.."),
            At(-2, -1, "..h..",
                       "..r..")),

        new ShipPreset("UNDERTOW", "Manta with armed horns.", 1, 0,
            At(0, 2, "g.......g",
                     "hh.....hh",
                     ".hhh@hhh.",
                     ".hhhhhhh.",
                     "..tthtt..",
                     "....h....",
                     "....r...."),
            At(1, 1, "r.......r",
                     "...r.r...",
                     "....h...."),
            At(-1, 1, "r.......r")),

        new ShipPreset("OXBOW", "Twin-boom cargo hauler.", 2, 240,
            At(0, 3, ".g.....g.",
                     "rh..h..hr",
                     ".h.hhh.h.",
                     ".hhh@hhh.",
                     ".h.hhh.h.",
                     "rh.....hr",
                     ".T.....T."),
            At(1, -1, ".h.....h.",
                      ".h.....h.",
                      ".T.....T."),
            At(2, -2, ".hhhhhhh.",
                      ".r..r..r.")),

        new ShipPreset("LODESTAR", "A gun ring on a spindle.", 4, 1030,
            At(0, 3, "...c...",
                     "...h...",
                     "...h...",
                     "...@...",
                     "HhhhhhH",
                     "T.....T"),
            At(1, -1, "h..h..h"),
            At(-1, -1, "h..h..h"),
            At(2, 0, "G.....G",
                     "hh.h.hh",
                     "R.....R"),
            At(-2, 0, "G.....G",
                      "hh.h.hh",
                      "R.....R"),
            At(3, -1, ".hhHhh.",
                      "...T..."),
            At(-3, -1, ".hhHhh.",
                       "...T...")),

        new ShipPreset("MAUL", "Hammerhead gunship.", 5, 1150,
            At(0, 3, "c..g.g..c",
                     "aaahhhaaa",
                     "a..hhh..a",
                     "....@....",
                     "...hhh...",
                     "...hhh...",
                     "....R...."),
            At(1, 2, "R.......R",
                     "....s....",
                     ".........",
                     "...hhh...",
                     "...hhh...",
                     "...T.T..."),
            At(-1, 2, "R.......R",
                      ".........",
                      ".........",
                      "...hhh...",
                      "...hhh...",
                      "...T.T...")),

        new ShipPreset("BASTION", "A well-armed brick.", 6, 2440,
            At(0, 3, "..cgc..",
                     ".aAAAa.",
                     "3hhhhh3",
                     ".hh@hh.",
                     ".hhhhh.",
                     "3hhhhh3",
                     ".2T.T2."),
            At(1, 2, ".gAAAg.",
                     ".hhhhh.",
                     ".hhshh.",
                     "..heh..",
                     "..hhh..",
                     "...T..."),
            At(-1, 2, "..hhh..",
                      "..hhh..",
                      "..hhh..",
                      "..hhh..",
                      "...T...")),

        new ShipPreset("HERON", "Long-necked frigate.", 9, 4310,
            At(0, 2, "...H...",
                     "..HHH..",
                     ".HH@HH.",
                     ".HHHHH.",
                     "HHHEHHH",
                     "3.2H2.3"),
            At(1, 4, "...H...",
                     "...H...",
                     "...H...",
                     "..HHH..",
                     ".......",
                     "..RSR..",
                     "..2H2.."),
            At(-1, 0, "...H...",
                      "...A...",
                      "...R..."),
            At(2, 6, "..CGC..",
                     "..AHA..",
                     "..3H3..")),

        new ShipPreset("NIGHTSPAN", "One wing, edge to edge.", 11, 8260,
            At(0, 3, "......6......",
                     ".....111.....",
                     "...4111114...",
                     "...111@111...",
                     "..1111S1111..",
                     ".11155E55111.",
                     "3112.2.2.2113",
                     "31.........13"),
            At(1, 1, ".....3.3.....")),
    };

    public static ShipPreset Default => All[0];

    // The preset this design is an untouched copy of, or -1 for the pilot's own.
    public static int IndexOf(ShipBlueprint bp)
    {
        for (int i = 0; i < All.Length; i++) if (Same(All[i].Blueprint, bp)) return i;
        return -1;
    }

    public static bool Same(ShipBlueprint a, ShipBlueprint b)
    {
        if (a.Blocks.Count != b.Blocks.Count) return false;
        foreach (var kv in a.Blocks)
        {
            BlockDef d;
            if (!b.Blocks.TryGetValue(kv.Key, out d) || d.type != kv.Value.type || d.mk != kv.Value.mk) return false;
        }
        return true;
    }
}

// The SHIPS screen of the shipyard: one card per preset plus MY SHIP, the last
// design of the pilot's own. Everything on a card is worked out when the screen
// opens or a ship is loaded; Draw only draws.
public static class ShipPicker
{
    const string KeyCustom = "ship_custom"; // ship code of the last design that is not a preset
    const int Columns = 4;

    class Card
    {
        public string name, line, tag, blocks, status, why = "";
        public bool usable, current;
        public float accel01, turn01;
        public Texture2D picture;
        public ShipBlueprint bp; // null: nothing here yet
        public int clamped;
    }

    public static bool Open { get; private set; }

    static readonly List<Card> cards = new List<Card>();
    static readonly Dictionary<ShipPreset, Texture2D> pictures = new Dictionary<ShipPreset, Texture2D>();
    static Texture2D myPicture;
    static string wallet = "", message = "";
    static bool ownDesign;    // the ship in the yard is the pilot's own work
    static int confirm = -1;  // card waiting for its second click
    static GUIStyle sName, sTag, sLine, sStatus, sBlocks;

    public static void Show(ShipBlueprint inYard)
    {
        Open = true;
        Refresh(inYard);
    }

    public static void Close() { Open = false; confirm = -1; }

    static void Refresh(ShipBlueprint inYard)
    {
        confirm = -1;
        message = "Your parts are traded in at full price. Mk I is free.";
        wallet = "LEVEL " + Progression.Level + "  ·  " + Progression.Credits + " cr";

        int yard = ShipPresets.IndexOf(inYard);
        ownDesign = yard < 0 && inYard.Blocks.Count > 1;
        cards.Clear();

        string code = PlayerPrefs.GetString(KeyCustom, "");
        var own = ownDesign ? inYard.Clone() : NetCodec.Decode(code);
        int clamped = own != null && !ownDesign ? Progression.Sanitize(own) : 0;
        if (own != null && own.Blocks.Count < 2) own = null;
        if (myPicture != null) Object.Destroy(myPicture);
        myPicture = own != null ? Paint(own) : null;
        var mine = Make("MY SHIP", own != null ? "Your own last design." : "Your designs go here.",
                        own, LevelFor(own), inYard, ownDesign, own != null ? new ShipStats(own) : null, myPicture);
        mine.clamped = clamped;
        cards.Add(mine);

        for (int i = 0; i < ShipPresets.All.Length; i++)
        {
            var p = ShipPresets.All[i];
            Texture2D pic;
            if (!pictures.TryGetValue(p, out pic) || pic == null) pictures[p] = pic = Paint(p.Blueprint);
            cards.Add(Make(p.name, p.line, p.Blueprint, p.level, inYard, i == yard, p.Stats, pic));
        }
    }

    // The level that has every part of a design on sale.
    static int LevelFor(ShipBlueprint bp)
    {
        int level = 1;
        if (bp != null)
            foreach (var kv in bp.Blocks) level = Mathf.Max(level, Progression.LevelOf(kv.Value.type, kv.Value.mk));
        return level;
    }

    static Card Make(string name, string line, ShipBlueprint bp, int level, ShipBlueprint inYard,
                     bool current, ShipStats stats, Texture2D picture)
    {
        var c = new Card { name = name, line = line, bp = bp, current = current, picture = picture,
                           tag = "", blocks = "", status = "EMPTY" };
        if (bp == null) return c;

        int cost = Progression.CostOf(bp);
        c.tag = "Lv " + level + "  ·  " + (cost > 0 ? cost + " cr" : "free");
        c.blocks = bp.Blocks.Count + " blocks";
        c.accel01 = stats.accel / 60f;
        c.turn01 = stats.turn / 90f;

        bool parts = true;
        foreach (var kv in bp.Blocks)
            if (kv.Value.type != BlockType.Core && !Progression.Unlocked(kv.Value.type, kv.Value.mk)) parts = false;
        int shortBy = cost - Progression.Credits - Progression.CostOf(inYard);
        c.usable = parts && shortBy <= 0;
        c.status = current ? "IN YARD"
                 : Progression.Level < level ? "LEVEL " + level
                 : !parts ? "MK III LOCKED" // the campaign hands it over in III-5
                 : shortBy > 0 ? shortBy + " cr SHORT" : "LOAD";
        c.why = Progression.Level < level ? " needs level " + level + "."
              : !parts ? " needs Mk III parts, which the story hands over in Act III."
              : " costs " + shortBy + " cr more than you have, trade-in included.";
        return c;
    }

    static void KeepOwn(ShipBlueprint bp)
    {
        // A kept design flown with its locked parts held back is not a new one:
        // the full version stays on file until the pilot can have it.
        var kept = NetCodec.Decode(PlayerPrefs.GetString(KeyCustom, ""));
        if (kept != null && Progression.Sanitize(kept) > 0 && ShipPresets.Same(kept, bp)) return;
        PlayerPrefs.SetString(KeyCustom, NetCodec.Encode(bp));
    }

    static void Click(int i, GameManager gm)
    {
        var c = cards[i];
        if (c.current) { SFX.Ui(SFX.Id.Click); Close(); return; }
        if (c.bp == null || !c.usable)
        {
            SFX.Ui(SFX.Id.Click, 0.6f, 0.6f);
            confirm = -1;
            message = c.bp == null ? "Nothing of your own yet. Any ship you change is kept here."
                                   : c.name + c.why;
            return;
        }
        if (ownDesign && confirm != i)
        {
            SFX.Ui(SFX.Id.Click);
            confirm = i;
            message = "The design in the yard is saved as MY SHIP, in place of any before it. Click " + c.name + " again to swap.";
            return;
        }

        if (ownDesign) KeepOwn(gm.PlayerBlueprint);
        if (!gm.SwapDesign(c.bp))
        {
            Refresh(gm.PlayerBlueprint); // the wallet moved since the cards were made
            return;
        }
        SFX.Ui(SFX.Id.Warp, 0.5f, 1.3f);
        gm.BuilderToast(c.clamped > 0 ? c.name + " loaded, " + c.clamped + " part(s) held back until you unlock them"
                                      : c.name + " loaded");
        Close();
    }

    // ── Drawing ──────────────────────────────────────────────────────────────

    static void BuildStyles()
    {
        if (sName != null) return;
        sName   = new GUIStyle(HudSkin.Heading) { fontSize = 16, wordWrap = false };
        sTag    = new GUIStyle(HudSkin.Label) { fontSize = 13 };
        sLine   = new GUIStyle(HudSkin.Small) { fontSize = 13 };
        sStatus = new GUIStyle(HudSkin.Heading) { fontSize = 13, alignment = TextAnchor.LowerRight };
        sBlocks = new GUIStyle(HudSkin.Label) { fontSize = 12, alignment = TextAnchor.LowerLeft };
        sName.normal.textColor = Color.white;
        sTag.normal.textColor = HudSkin.Cyan;
        sLine.normal.textColor = new Color(0.8f, 0.9f, 1f, 0.9f);
        foreach (var s in new[] { sName, sTag, sLine, sStatus, sBlocks }) s.padding = new RectOffset(0, 0, 0, 0);
    }

    public static void Draw(float sw, float sh, GameManager gm)
    {
        BuildStyles();
        float w = Mathf.Min(sw - 20f, 1180f), h = Mathf.Min(sh - 20f, 680f);
        var panel = new Rect((sw - w) * 0.5f, (sh - h) * 0.5f, w, h);
        HudSkin.DrawPanel(panel);

        GUI.Label(new Rect(panel.x + 14f, panel.y + 12f, 200f, 24f), "SHIPS", HudSkin.Heading);
        GUI.Label(new Rect(panel.x + 90f, panel.y + 10f, 400f, 24f), wallet, HudSkin.Label);
        if (GUI.Button(new Rect(panel.xMax - 118f, panel.y + 8f, 108f, 32f), "CLOSE", HudSkin.Button))
        { SFX.Ui(SFX.Id.Click); Close(); return; }

        const float gap = 6f;
        int rows = (cards.Count + Columns - 1) / Columns;
        float cw = (w - 20f - gap * (Columns - 1)) / Columns;
        float ch = (h - 46f - 32f - gap * (rows - 1)) / rows;
        int clicked = -1;
        for (int i = 0; i < cards.Count; i++)
        {
            var r = new Rect(panel.x + 10f + i % Columns * (cw + gap), panel.y + 46f + i / Columns * (ch + gap), cw, ch);
            if (DrawCard(r, cards[i], confirm == i)) clicked = i;
        }
        sLine.normal.textColor = confirm >= 0 ? HudSkin.Amber : HudSkin.Cyan;
        GUI.Label(new Rect(panel.x + 14f, panel.yMax - 26f, w - 28f, 20f), message, sLine);
        sLine.normal.textColor = new Color(0.8f, 0.9f, 1f, 0.9f);
        if (clicked >= 0) Click(clicked, gm); // after the loop: it rebuilds the cards
    }

    static bool DrawCard(Rect r, Card c, bool confirming)
    {
        bool hit = GUI.Button(r, GUIContent.none, HudSkin.Button);
        float dim = c.usable || c.current ? 1f : 0.4f;

        float pw = Mathf.Min(92f, r.width * 0.36f);
        if (c.picture != null)
        {
            GUI.color = new Color(1f, 1f, 1f, dim);
            GUI.DrawTexture(new Rect(r.x + 8f, r.y + 8f, pw, r.height - 16f), c.picture, ScaleMode.ScaleToFit);
        }
        float x = r.x + pw + 16f, tw = r.xMax - 10f - x;
        GUI.color = new Color(1f, 1f, 1f, Mathf.Max(dim, 0.6f));
        GUI.Label(new Rect(x, r.y + 8f, tw, 20f), c.name, sName);
        GUI.Label(new Rect(x, r.y + 27f, tw, 18f), c.tag, sTag);
        GUI.color = new Color(1f, 1f, 1f, dim);
        GUI.Label(new Rect(x, r.y + 45f, tw, 30f), c.line, sLine);
        if (c.bp != null)
        {
            Gauge(new Rect(x, r.yMax - 45f, tw, 11f), "ACCEL", c.accel01, dim);
            Gauge(new Rect(x, r.yMax - 33f, tw, 11f), "TURN", c.turn01, dim);
        }
        GUI.color = Color.white;
        sStatus.normal.textColor = confirming ? HudSkin.Amber : c.current ? HudSkin.Good
                                 : c.usable ? Color.white : HudSkin.Warn;
        string status = confirming ? "CONFIRM" : c.status;
        if (tw > 58f + status.Length * 9f) GUI.Label(new Rect(x, r.yMax - 24f, tw, 16f), c.blocks, sBlocks);
        GUI.Label(new Rect(x, r.yMax - 24f, tw, 16f), status, sStatus);
        return hit;
    }

    static void Gauge(Rect r, string label, float v, float dim)
    {
        sBlocks.fontSize = 10;
        GUI.Label(new Rect(r.x, r.y - 2f, 40f, r.height + 2f), label, sBlocks);
        sBlocks.fontSize = 12;
        float x = r.x + 42f, w = r.xMax - x;
        GUI.color = new Color(1f, 1f, 1f, 0.12f * dim);
        GUI.DrawTexture(new Rect(x, r.y + 3f, w, 5f), Texture2D.whiteTexture);
        GUI.color = new Color(HudSkin.Cyan.r, HudSkin.Cyan.g, HudSkin.Cyan.b, 0.9f * dim);
        GUI.DrawTexture(new Rect(x, r.y + 3f, w * Mathf.Clamp01(v), 5f), Texture2D.whiteTexture);
        GUI.color = new Color(1f, 1f, 1f, dim);
    }

    // ── Pictures ─────────────────────────────────────────────────────────────

    // Seen from above (nose up), and under it from behind. One small texture.
    static Texture2D Paint(ShipBlueprint bp)
    {
        Vector3Int lo = Vector3Int.zero, hi = Vector3Int.zero;
        foreach (var p in bp.Blocks.Keys) { lo = Vector3Int.Min(lo, p); hi = Vector3Int.Max(hi, p); }
        const int Px = 8, Most = 32; // a pasted code can be any size
        int w = Mathf.Min(hi.x - lo.x + 1, Most), l = Mathf.Min(hi.z - lo.z + 1, Most), t = Mathf.Min(hi.y - lo.y + 1, Most);
        int W = w * Px, H = (l + 1 + t) * Px;
        var px = new Color32[W * H];
        var depth = new int[w * (l + 1 + t)];
        for (int i = 0; i < depth.Length; i++) depth[i] = int.MaxValue;

        foreach (var kv in bp.Blocks)
        {
            var p = kv.Key - lo;
            if (p.x >= w || p.y >= t || p.z >= l) continue;
            Cell(px, depth, w, p.x, p.z + t + 1, hi.y - kv.Key.y, kv.Value);
            Cell(px, depth, w, p.x, p.y, p.z, kv.Value);
        }
        var tex = new Texture2D(W, H, TextureFormat.RGBA32, false)
        { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
        tex.SetPixels32(px);
        tex.Apply(false, true);
        return tex;
    }

    // Nearest block wins, and further ones are darker.
    static void Cell(Color32[] px, int[] depth, int w, int cx, int cy, int away, BlockDef def)
    {
        if (away >= depth[cy * w + cx]) return;
        depth[cy * w + cx] = away;
        const int Px = 8;
        Color c = Tint(def) * Mathf.Max(0.5f, 1f - away * 0.09f);
        c.a = 1f;
        Color edge = c * 0.55f;
        edge.a = 1f;
        for (int y = 0; y < Px; y++)
            for (int x = 0; x < Px; x++)
                px[(cy * Px + y) * w * Px + cx * Px + x] = x == Px - 1 || y == 0 ? edge : c;
    }

    static Color Tint(BlockDef d)
    {
        switch (d.type)
        {
            case BlockType.Core:     return new Color(0.75f, 1f, 1f);
            case BlockType.Thruster: return d.mk == 3 ? new Color(0.75f, 0.45f, 1f) : d.mk == 2 ? new Color(0.35f, 0.7f, 1f) : new Color(1f, 0.55f, 0.18f);
            case BlockType.Steering: return new Color(0.2f, 0.8f, 0.75f);
            case BlockType.Gun:      return new Color(1f, 0.4f, 0.36f);
            case BlockType.Cannon:   return new Color(0.9f, 0.22f, 0.3f);
            case BlockType.Armor:    return d.mk == 3 ? new Color(0.85f, 0.65f, 0.3f) : d.mk == 2 ? new Color(0.62f, 0.55f, 0.36f) : new Color(0.45f, 0.43f, 0.36f);
            case BlockType.Shield:   return new Color(0.4f, 0.95f, 0.8f);
            case BlockType.Reactor:  return new Color(1f, 0.8f, 0.3f);
            case BlockType.Missile:  return new Color(0.95f, 0.95f, 0.98f);
            default:                 return d.mk == 3 ? new Color(0.78f, 0.76f, 0.95f) : d.mk == 2 ? new Color(0.62f, 0.76f, 0.9f) : new Color(0.46f, 0.54f, 0.66f);
        }
    }
}
