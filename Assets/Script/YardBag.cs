using System.Collections.Generic;
using UnityEngine;

// The shipyard's inventory: every part, material and shape, and the bench where
// new materials are made. What is clicked goes into the slot in hand.
//
// PARTS runs off BlockType, so a new part turns up here by itself; give it a line
// in `about` if it needs one.
public static class YardBag
{
    public enum Tab { Parts, Materials, Shapes, Bench }

    public static bool Open { get; private set; }
    public static bool Typing { get; private set; } // letters belong to the search box

    static readonly string[] tabNames = { "PARTS", "MATERIALS", "SHAPES", "BENCH" };
    static readonly string[] familyNames = { "ALL", "METAL", "STONE", "WOOD", "GLASS", "GLOW", "PAINT", "EXOTIC", "MINE" };
    const int Mine = 8; // the last filter: only what this pilot can already use

    // One line each. Anything not here still shows, with a plain one.
    static readonly Dictionary<string, string> about = new Dictionary<string, string>
    {
        { "Hull", "What a ship is built of. Better marks are lighter and take more hits. Can be any material and shape." },
        { "Armor", "Heavy plate that soaks hits. Mk III blows up in the face of whoever breaks it. Can be shaped, and look like any material." },
        { "Thruster", "Pushes the ship from where it sits. Big ships need several. Mk III can BLINK: a short jump ahead." },
        { "Steering", "Turns the ship. The further from the middle, the harder it turns. Mk II sidesteps, Mk III FLIPS the ship round." },
        { "Gun", "Fires ahead. More guns, faster fire. Mk III holds a CHARGED shot." },
        { "Cannon", "Slow and heavy: one bolt worth 2, 3 or 4 hits, fired along with your guns." },
        { "Shield", "A bubble that soaks 3, 5 or 8 hits before the hull does. Comes back when you are left alone." },
        { "Reactor", "Longer turbo, and 12, 25 or 40% more push from every engine." },
        { "Missile", "Homing missiles, hard enough to level buildings. Each launcher loads itself again." },
        { "Laser", "TOOL. A held beam: cuts towers down, bursts missiles, sets webbed raiders alight." },
        { "Web", "TOOL. Wraps a raider or a rock, or hangs as a trap. Two webbed things near each other smash together." },
        { "Tether", "TOOL. Carry something and throw it, swing on it, or haul down a wall." },
        { "Pulse", "TOOL. Shoves everything away and turns bolts and missiles round." },
        { "Heat", "Mirrors against the sun, which other shields let through. The best mark aboard is the one that counts." },
        { "Landing", "Every ship needs it. Switched on, it holds the ship up against a planet's pull and sets it down softly." },
        { "Turret", "Aims and fires by itself, so a big ship is never without cover." },
        { "Hangar", "Small fighters of your own live here and fly out to help." },
        { "Drive", "A capital ship's engine: the push of many thrusters in one block." },
    };

    static Tab tab;
    static int family;
    static string search = "";
    static bool leaveSearch;

    // What every ship needs comes first, the rest as they are numbered.
    static readonly string[] first = { "Hull", "Armor", "Thruster", "Steering", "Landing", "Gun" };
    static readonly BlockType[] parts = Parts();
    static BlockType[] Parts()
    {
        var o = new List<BlockType>();
        foreach (string s in first) if (System.Enum.IsDefined(typeof(BlockType), s)) o.Add((BlockType)System.Enum.Parse(typeof(BlockType), s));
        foreach (BlockType t in System.Enum.GetValues(typeof(BlockType))) if (t != BlockType.Core && !o.Contains(t)) o.Add(t);
        return o.ToArray();
    }

    public static void Show(Tab t)
    {
        Open = true;
        Shipyard.Hush();
        Go(t);
    }

    static void Go(Tab t)
    {
        tab = t;
        roll.at = rawRoll.at = 0f;
        picked = -1;
        over = -1;
        uses = -1;
        leaveSearch = true;
        stale = true;
        Fill();
        if (t == Tab.Bench && list.Count > 0) picked = list[0]; // the nearest to made
        else if (t == Tab.Materials) picked = Hotbar.Hand.mat;
        else if (t == Tab.Shapes) picked = (int)Hotbar.Hand.shape;
        else if (t == Tab.Parts && !Hotbar.Empty(Hotbar.Hand)) picked = PartId((BlockType)Hotbar.Hand.type, Hotbar.Hand.mk);
    }

    public static void Close() { Open = Typing = false; }

    // Esc: out of the search box, then out of the bag.
    public static void Back()
    {
        if (Typing) { Typing = false; leaveSearch = true; }
        else Close();
    }

    // ── What is in it, worked out when something changes ─────────────────────

    static bool stale = true;
    static int craftSeen = -1, barSeen = -1, creditsSeen, detailSeen = -2, detailTab = -1;
    static readonly List<int> list = new List<int>();   // materials or recipes, in the order shown
    static readonly string[] rawCounts = new string[Mats.Raws.Length];
    static readonly List<int> raws = new List<int>();   // what is carried first
    static readonly string[][] needs = new string[Mats.Count][];
    static readonly bool[] ready = new bool[Mats.Count];
    static readonly string[] partLocks = new string[(BlockDef.MaxType + 1) * 4];
    static string benchLine = "", emptyLine = "";
    static string dName = "", dLine = "", dStats = "", dState = "", dButton = "";
    static Color dColor;
    static int picked = -1, over = -1;  // chosen, and under the pointer
    static int uses = -1;               // the bench shows only what this raw thing goes into
    static float flash;                 // just made
    static int flashed = -1;

    const int RawId = 1000;             // a raw thing's number, on the bench

    static string Press => TouchControls.Enabled ? "Tap" : "Click";

    static int PartId(BlockType t, int mk) => (int)t * 4 + mk;

    public static void Tick()
    {
        if (flash > 0f) flash -= Time.unscaledDeltaTime;
        if (stale || craftSeen != Crafting.Version || barSeen != Hotbar.Version || creditsSeen != Progression.Credits)
        {
            stale = false;
            craftSeen = Crafting.Version; barSeen = Hotbar.Version; creditsSeen = Progression.Credits;
            detailSeen = -2;
            Fill();
        }
        int show = over >= 0 && !TouchControls.Enabled ? over : picked;
        if (show != detailSeen || detailTab != (int)tab) { detailSeen = show; detailTab = (int)tab; Describe(show); }
    }

    static void Fill()
    {
        list.Clear();
        for (int i = 0; i < partLocks.Length; i++)
        {
            int mk = i % 4;
            partLocks[i] = mk == 0 || i / 4 == 0 || Progression.Unlocked((BlockType)(i / 4), mk) ? ""
                         : Progression.Level < Progression.LevelOf((BlockType)(i / 4), mk) ? "Lv " + Progression.LevelOf((BlockType)(i / 4), mk) : "story";
        }
        if (tab == Tab.Materials)
        {
            string want = search.Trim().ToLower();
            for (int i = 0; i < Mats.Count; i++)
            {
                var m = Mats.Of(i);
                if (family == Mine ? !Crafting.Known(i) : family > 0 && (int)m.family != family - 1) continue;
                if (want.Length > 0 && !m.name.ToLower().Contains(want) && !m.family.ToString().ToLower().Contains(want)) continue;
                list.Add(i);
            }
            emptyLine = "Nothing is called that. Try another word, or ALL.";
        }
        else if (tab == Tab.Bench) FillBench();
    }

    static readonly float[] nearly = new float[Mats.Count];

    static void FillBench()
    {
        int carried = 0, mine = 0;
        raws.Clear();
        for (int i = 0; i < Mats.Raws.Length; i++)
        {
            int n = Crafting.Have(i);
            carried += n;
            rawCounts[i] = n.ToString();
            if (n > 0) raws.Add(i);
        }
        for (int i = 0; i < Mats.Raws.Length; i++) if (Crafting.Have(i) == 0) raws.Add(i);

        for (int i = 1; i < Mats.Count; i++)
        {
            var m = Mats.Of(i);
            if (m.Free) { mine++; continue; }
            if (needs[i] == null) needs[i] = new string[m.raw.Length];
            bool known = Crafting.Known(i);
            float have = 0f, all = 0f;
            bool used = uses < 0;
            for (int k = 0; k < m.raw.Length; k++)
            {
                int h = Crafting.Have(m.raw[k]);
                needs[i][k] = h + "/" + m.need[k];
                have += Mathf.Min(h, m.need[k]);
                all += m.need[k];
                used |= m.raw[k] == uses;
            }
            ready[i] = !known && Crafting.CanMake(m);
            nearly[i] = known ? -1f : ready[i] ? 2f : have / all;
            if (used) list.Add(i);
        }
        list.Sort((a, b) => nearly[a] != nearly[b] ? nearly[b].CompareTo(nearly[a]) : a.CompareTo(b)); // ready, then nearest to it, made ones last
        benchLine = uses >= 0 ? "Made with " + Mats.Raws[uses].name.ToLower() + ". " + Press + " it again for everything."
                  : carried == 0 ? "Your bag is empty. Mine an asteroid, shoot a raider down or blast some ground: what falls out comes here."
                  : "Make a material once and it is yours for good. Ones you can make now come first.";
        if (Crafting.KnownCount == mine && uses < 0) benchLine += " " + (mine + 1) + " are free from the start: see MATERIALS.";
        emptyLine = "";
    }

    static void Describe(int id)
    {
        dName = dLine = dStats = dState = dButton = "";
        dColor = Shipyard.Soft;
        if (id < 0) return;
        BlockDef d;
        switch (tab)
        {
            case Tab.Parts:
                d = new BlockDef((BlockType)(id / 4), id % 4);
                dName = ShipBlueprint.TypeName(d.type) + "  " + ShipBlueprint.MarkName(d.mk);
                if (!about.TryGetValue(d.type.ToString(), out dLine)) dLine = "A part for your ship.";
                dStats = Shipyard.StatsOf(d);
                dState = YardEdit.Locked(d);
                if (dState.Length > 0) dColor = HudSkin.Amber;
                else dState = Press + " to put it in slot " + (Hotbar.At + 1) + ".";
                break;
            case Tab.Shapes:
                d = Worn((Shape)id);
                dName = Shapes.Of(d.shape).name;
                dLine = Shapes.Of(d.shape).use;
                dStats = Shipyard.StatsOf(d);
                dState = "For hull and armor. Smaller shapes weigh less. " + Keys.Name(Key.TurnBlock, "TURN") + " turns it.";
                break;
            default:
                if (id >= RawId)
                {
                    var r = Mats.Raws[id - RawId];
                    dName = r.name;
                    dLine = "Where to look: " + r.where + ".";
                    dStats = Crafting.Have(id - RawId) + " in your bag";
                    dState = uses == id - RawId ? Press + " again for every recipe." : Press + " for what it goes into.";
                    break;
                }
                var m = Mats.Of(id);
                bool known = Crafting.Known(id);
                d = new BlockDef(BlockType.Hull, 1, id, Shape.Cube, 0);
                dName = m.name;
                dLine = m.line;
                dStats = Shipyard.StatsOf(d);
                if (tab == Tab.Bench)
                {
                    dState = known ? "You know how to make this. Place as much as you like." : ready[id] ? "You have everything it takes." : Missing(m);
                    dColor = known || ready[id] ? HudSkin.Good : HudSkin.Amber;
                    dButton = known ? "USE IT" : "MAKE IT";
                }
                else if (known) dState = Press + " to use it on the block in hand.";
                else { dState = "Not made yet. " + Press + " to see how at the bench."; dColor = HudSkin.Amber; }
                break;
        }
    }

    // What to go and look for, and where.
    static string Missing(Mat m)
    {
        string s = "";
        for (int k = 0; k < m.raw.Length; k++)
        {
            int n = m.need[k] - Crafting.Have(m.raw[k]);
            if (n > 0) s += (s.Length > 0 ? "\n" : "") + n + " more " + Mats.Raws[m.raw[k]].name.ToLower() + ": " + Mats.Raws[m.raw[k]].where;
        }
        return s;
    }

    // The block in hand wearing that shape.
    static BlockDef Worn(Shape s)
    {
        var h = Hotbar.Hand;
        return Shapes.Fits(h.type) ? new BlockDef(h.type, h.mk, h.mat, s, 0) : new BlockDef(BlockType.Hull, 1, 0, s, 0);
    }

    // ── Choosing ─────────────────────────────────────────────────────────────

    static void Choose(int id)
    {
        picked = id;
        switch (tab)
        {
            case Tab.Parts:
                var d = new BlockDef((BlockType)(id / 4), id % 4);
                if (Shapes.Fits(d.type) && Hotbar.Hand.type == d.type) d = Hotbar.Hand.With(d.mk); // another mark, same looks
                string no = YardEdit.Locked(d);
                if (no.Length > 0) { Shipyard.Say(no, true); return; }
                Hotbar.Put(d);
                break;
            case Tab.Materials:
                if (!Crafting.Known(id)) { SFX.Ui(SFX.Id.Click, 0.6f); Go(Tab.Bench); picked = id; return; }
                Hotbar.Wear(id, null);
                break;
            case Tab.Shapes: Hotbar.Wear(-1, (Shape)id); break;
            case Tab.Bench: SFX.Ui(SFX.Id.Click, 0.5f); return;
        }
        Shipyard.HandChanged();
        SFX.Ui(SFX.Id.Click, 0.7f, 1.2f);
    }

    static void Craft(int id)
    {
        if (Crafting.Known(id))
        {
            Hotbar.Wear(id, null);
            Shipyard.HandChanged();
            Close();
            SFX.Ui(SFX.Id.Click, 0.7f);
            return;
        }
        var m = Mats.Of(id);
        if (!Crafting.Make(m)) { Shipyard.Say("Not enough to make it yet", true); return; }
        Hotbar.Wear(id, null);
        Shipyard.HandChanged();
        flash = 1f;
        flashed = id;
        SFX.Ui(SFX.Id.Clank, 0.7f, 0.8f);
        SFX.Ui(SFX.Id.Level, 0.8f);
        Shipyard.Say(m.name + " made. It is in slot " + (Hotbar.At + 1) + ", and yours for good");
    }

    // ── A list that scrolls: wheel, drag or thumb ────────────────────────────

    class Roll
    {
        public float at;
        bool down, moved;
        float from, seen;
        public void Begin(Rect view, float content)
        {
            var e = Event.current;
            seen = view.height;
            float most = Mathf.Max(0f, content - view.height);
            bool inside = view.Contains(e.mousePosition);
            if (e.type == EventType.ScrollWheel && inside) { at += e.delta.y * 24f; e.Use(); }
            else if (e.type == EventType.MouseDown && e.button == 0) { down = inside; moved = false; from = e.mousePosition.y; }
            else if (e.type == EventType.MouseDrag && down)
            {
                if (!moved && Mathf.Abs(e.mousePosition.y - from) > 8f) moved = true;
                if (moved) at -= e.delta.y;
            }
            at = Mathf.Clamp(at, 0f, most);
            if (most > 0f && e.type == EventType.Repaint)
            {
                float h = Mathf.Max(24f, view.height * view.height / content);
                Shipyard.Plate(new Rect(view.xMax - 5f, view.y, 4f, view.height), new Color(1f, 1f, 1f, 0.07f));
                Shipyard.Plate(new Rect(view.xMax - 5f, view.y + (view.height - h) * at / most, 4f, h), new Color(HudSkin.Cyan.r, HudSkin.Cyan.g, HudSkin.Cyan.b, 0.6f));
            }
            GUI.BeginGroup(view);
        }
        public void End()
        {
            GUI.EndGroup();
            if (Event.current.rawType == EventType.MouseUp) down = false;
        }
        public bool Seen(Rect r) => r.yMax > 0f && r.y < seen;
        // Let go over it, and it wasn't the end of a scroll.
        public bool Click(Rect r)
        {
            var e = Event.current;
            return down && !moved && e.type == EventType.MouseUp && e.button == 0 && r.Contains(e.mousePosition);
        }
    }

    static readonly Roll roll = new Roll(), rawRoll = new Roll();

    // ── Drawing ──────────────────────────────────────────────────────────────

    static GUIStyle sName, sLine, sTiny, sMid, sBtn, sBig;

    static void Styles()
    {
        if (sName != null) return;
        sName = Shipyard.Text(HudSkin.Heading, 17, Color.white);
        sName.wordWrap = true;
        sBig = Shipyard.Text(HudSkin.Heading, 14, Color.white);
        sBig.wordWrap = false;
        sLine = Shipyard.Text(HudSkin.Small, 13, Shipyard.Soft);
        sTiny = Shipyard.Text(HudSkin.Small, 11, Shipyard.Soft);
        sTiny.alignment = TextAnchor.UpperCenter;
        sMid = Shipyard.Text(HudSkin.Label, 12, Color.white);
        sMid.alignment = TextAnchor.MiddleCenter;
        sBtn = new GUIStyle(HudSkin.Button) { fontSize = 14, padding = new RectOffset(4, 4, 2, 2) };
    }

    static bool Pill(Rect r, string label, bool on)
    {
        bool hit = GUI.Button(r, label, sBtn);
        if (on) { Shipyard.Plate(r, new Color(HudSkin.Amber.r, HudSkin.Amber.g, HudSkin.Amber.b, 0.18f)); Shipyard.Plate(r, HudSkin.Amber, 2f); }
        if (hit) SFX.Ui(SFX.Id.Click, 0.6f);
        return hit;
    }

    // The box behind a picture. True on a click.
    static bool Tile(Roll in_, Rect r, int id, bool on, bool dim)
    {
        bool hot = r.Contains(Event.current.mousePosition) && !TouchControls.Enabled;
        if (hot && Event.current.type == EventType.Repaint) hovered = id;
        Shipyard.Plate(r, hot ? new Color(0.12f, 0.3f, 0.42f, 0.95f) : new Color(0.08f, 0.17f, 0.24f, dim ? 0.6f : 0.95f));
        if (on) Shipyard.Plate(r, HudSkin.Amber, 2f);
        return in_.Click(r);
    }
    static int hovered;

    static void Picture(Rect r, Texture2D t, bool dim)
    {
        GUI.color = new Color(1f, 1f, 1f, dim ? 0.42f : 1f);
        GUI.DrawTexture(r, t, ScaleMode.ScaleToFit);
        GUI.color = Color.white;
    }

    public static void Draw(Rect screen, bool small)
    {
        Styles();
        // While a text box has the keyboard, Input doesn't hear Esc: only the event does.
        if (Typing && Event.current.type == EventType.KeyDown && Event.current.keyCode == KeyCode.Escape) { Event.current.Use(); Back(); }
        if (leaveSearch) { leaveSearch = false; GUIUtility.keyboardControl = 0; }
        if (Event.current.type == EventType.Repaint) hovered = -1;
        GUI.color = new Color(0f, 0.01f, 0.03f, 0.5f);
        GUI.DrawTexture(new Rect(screen.x, screen.y, screen.width, screen.height + 100f), Texture2D.whiteTexture);
        GUI.color = Color.white;

        float w = Mathf.Min(screen.width - 16f, 1180f), h = Mathf.Min(screen.height - 12f, 720f);
        var p = new Rect((screen.width - w) * 0.5f, (screen.height - h) * 0.5f, w, h);
        HudSkin.DrawPanel(p);
        float tw = small ? 104f : 128f;
        for (int i = 0; i < tabNames.Length; i++)
            if (Pill(new Rect(p.x + 10f + i * (tw + 6f), p.y + 8f, tw, 34f), tabNames[i], (int)tab == i) && (int)tab != i) { Go((Tab)i); return; }
        if (Pill(new Rect(p.xMax - 100f, p.y + 8f, 90f, 34f), "CLOSE", false)) { Close(); return; }

        float dw = Mathf.Clamp(w * 0.26f, 190f, 290f);
        var side = new Rect(p.xMax - dw - 10f, p.y + 50f, dw, h - 60f);
        var body = new Rect(p.x + 10f, p.y + 50f, w - dw - 28f, h - 60f);
        switch (tab)
        {
            case Tab.Parts: DrawParts(body, small); break;
            case Tab.Materials: DrawMaterials(body, small); break;
            case Tab.Shapes: DrawShapes(body, small); break;
            default: DrawBench(body, small); break;
        }
        if (Event.current.type == EventType.Repaint) over = hovered;
        DrawDetail(side, small);
    }

    static void DrawDetail(Rect r, bool small)
    {
        Shipyard.Plate(r, new Color(0f, 0f, 0f, 0.28f));
        int id = detailSeen;
        if (id < 0 || detailTab != (int)tab)
        {
            GUI.Label(new Rect(r.x + 12f, r.y + 12f, r.width - 24f, 60f), TouchControls.Enabled ? "Tap something to see what it is." : "Point at something to see what it is.", sLine);
            return;
        }
        float pic = small ? 96f : 150f, x = r.x + 12f, w = r.width - 24f, y = r.y + 8f;
        bool raw = tab == Tab.Bench && id >= RawId;
        BlockDef d = raw ? default(BlockDef) : tab == Tab.Parts ? new BlockDef((BlockType)(id / 4), id % 4) : tab == Tab.Shapes ? Worn((Shape)id) : new BlockDef(BlockType.Hull, 1, id, Shape.Cube, 0);
        var at = new Rect(r.center.x - pic * 0.5f, y, pic, pic);
        Shipyard.Plate(at, new Color(0.09f, 0.19f, 0.27f, 0.8f));
        Picture(at, raw ? ShipPicture.Raw(id - RawId) : ShipPicture.Block(d), false);
        if (flash > 0f && flashed == id)
        {
            float k = 1f - flash, grow = 1f + k * 0.8f;
            Shipyard.Plate(new Rect(at.center.x - pic * grow * 0.5f, at.center.y - pic * grow * 0.5f, pic * grow, pic * grow), new Color(1f, 0.85f, 0.4f, flash * 0.9f), 4f);
            Shipyard.Plate(at, new Color(1f, 0.95f, 0.8f, flash * flash * 0.8f));
        }
        y += pic + 6f;
        float tall = sName.CalcHeight(Said(dName), w);
        GUI.Label(new Rect(x, y, w, tall), dName, sName);
        y += tall + 4f;
        tall = sLine.CalcHeight(Said(dLine), w);
        GUI.Label(new Rect(x, y, w, tall), dLine, sLine);
        y += tall + 6f;
        Colour(sLine, HudSkin.Cyan);
        tall = sLine.CalcHeight(Said(dStats), w);
        GUI.Label(new Rect(x, y, w, tall), dStats, sLine);
        y += tall + 6f;
        Colour(sLine, dColor);
        GUI.Label(new Rect(x, y, w, r.yMax - y - (dButton.Length > 0 ? 56f : 4f)), dState, sLine);
        Colour(sLine, Shipyard.Soft);
        if (dButton.Length == 0) return;
        GUI.enabled = Crafting.Known(id) || ready[id];
        var b = new Rect(x, r.yMax - 52f, w, 42f);
        if (ready[id] && !Crafting.Known(id)) Shipyard.Plate(new Rect(b.x - 3f, b.y - 3f, b.width + 6f, b.height + 6f), new Color(1f, 0.8f, 0.35f, 0.35f + 0.25f * Mathf.Sin(Time.unscaledTime * 4f)), 3f);
        if (GUI.Button(b, dButton, sBtn)) Craft(id);
        GUI.enabled = true;
    }

    static readonly GUIContent said = new GUIContent();
    static GUIContent Said(string s) { said.text = s; return said; }
    static void Colour(GUIStyle s, Color c) { s.normal.textColor = c; }

    static void DrawParts(Rect r, bool small)
    {
        int cols = Mathf.Max(2, Mathf.FloorToInt(r.width / 196f)), rows = (parts.Length + cols - 1) / cols;
        const float gap = 7f;
        float cw = (r.width - 8f - gap * cols) / cols, ch = Mathf.Clamp((r.height - gap * rows) / rows, small ? 92f : 100f, 118f);
        roll.Begin(r, rows * (ch + gap));
        int hit = -1;
        for (int i = 0; i < parts.Length; i++)
        {
            var c = new Rect(i % cols * (cw + gap), i / cols * (ch + gap) - roll.at, cw, ch);
            if (!roll.Seen(c)) continue;
            Shipyard.Plate(c, new Color(0f, 0f, 0f, 0.28f));
            GUI.Label(new Rect(c.x + 8f, c.y + 5f, cw - 12f, 20f), typeNames[(int)parts[i]], sBig);
            float s = Mathf.Min((cw - 20f) / 3f, ch - 32f);
            for (int mk = 1; mk <= BlockDef.MaxMk; mk++)
            {
                int id = PartId(parts[i], mk);
                bool locked = partLocks[id].Length > 0;
                var t = new Rect(c.x + 6f + (mk - 1) * ((cw - 8f) / 3f), c.y + 26f, s, s);
                if (Tile(roll, t, id, id == picked, locked)) hit = id;
                Picture(new Rect(t.x + 3f, t.y + 3f, s - 6f, s - 6f), ShipPicture.Block(new BlockDef(parts[i], mk)), locked);
                sMid.alignment = TextAnchor.LowerRight;
                Colour(sMid, locked ? HudSkin.Amber : Color.white);
                GUI.Label(new Rect(t.x, t.y, s - 4f, s - 2f), locked ? partLocks[id] : marks[mk], sMid);
                Colour(sMid, Color.white);
                sMid.alignment = TextAnchor.MiddleCenter;
            }
        }
        roll.End();
        if (hit >= 0) Choose(hit);
    }
    static readonly string[] marks = { "", "I", "II", "III" };
    static readonly string[] typeNames = TypeNames();
    static string[] TypeNames()
    {
        var o = new string[BlockDef.MaxType + 1];
        for (int i = 0; i < o.Length; i++) o[i] = ShipBlueprint.TypeName((BlockType)i).ToUpper();
        return o;
    }

    static void DrawMaterials(Rect r, bool small)
    {
        // Find one: by kind, or by name.
        float fw = Mathf.Min(74f, (r.width - (small ? 0f : 170f)) / familyNames.Length - 4f), y = r.y;
        for (int i = 0; i < familyNames.Length; i++)
        {
            var b = new Rect(r.x + i * (fw + 4f), y, fw, 30f);
            sBtn.fontSize = 11;
            bool hit = Pill(b, familyNames[i], family == i);
            sBtn.fontSize = 14;
            if (hit && family != i) { family = i; roll.at = 0f; stale = true; }
        }
        if (!TouchControls.Enabled)
        {
            float x = r.x + familyNames.Length * (fw + 4f) + 4f;
            if (small) { y += 34f; x = r.x; }
            GUI.SetNextControlName("yardsearch");
            string s = GUI.TextField(new Rect(x, y, small ? 200f : r.xMax - x - 8f, 30f), search, 20, Box());
            if (s != search) { search = s; roll.at = 0f; stale = true; }
            Typing = GUI.GetNameOfFocusedControl() == "yardsearch";
            if (search.Length == 0 && !Typing) { Colour(sLine, HudSkin.Dim); GUI.Label(new Rect(x + 10f, y + 7f, 120f, 18f), "Search...", sLine); Colour(sLine, Shipyard.Soft); }
        }
        y += 38f;

        // The ones used last, always to hand.
        var recent = Hotbar.Recent;
        const float rs = 38f;
        int used = -1;
        if (recent.Count > 0)
        {
            GUI.Label(new Rect(r.x + 2f, y + 11f, 70f, 18f), "RECENT", sLine);
            for (int i = 0; i < recent.Count; i++)
            {
                var b = new Rect(r.x + 66f + i * (rs + 5f), y, rs, rs);
                if (b.Contains(Event.current.mousePosition) && Event.current.type == EventType.Repaint) hovered = recent[i];
                Shipyard.Plate(b, new Color(0.03f, 0.09f, 0.14f, 0.9f));
                Picture(b, ShipPicture.Block(new BlockDef(BlockType.Hull, 1, recent[i], Shape.Cube, 0)), false);
                if (GUI.Button(b, GUIContent.none, GUIStyle.none)) used = recent[i];
            }
            y += rs + 8f;
        }

        var v = new Rect(r.x, y, r.width, r.yMax - y);
        int hitAt = Grid(v, list, small ? 74f : 84f, small ? 82f : 94f, small);
        if (list.Count == 0) GUI.Label(new Rect(v.x + 8f, v.y + 12f, v.width, 40f), emptyLine, sLine);
        if (used >= 0) hitAt = used;
        if (hitAt >= 0) Choose(hitAt);
    }

    static GUIStyle box;
    static GUIStyle Box()
    {
        if (box == null) box = new GUIStyle(HudSkin.Field) { fontSize = 14, padding = new RectOffset(10, 8, 5, 5) };
        return box;
    }

    static int Grid(Rect v, List<int> ids, float cw, float ch, bool small)
    {
        const float gap = 5f;
        int cols = Mathf.Max(1, Mathf.FloorToInt((v.width - 8f) / (cw + gap))), hit = -1;
        cw = (v.width - 8f) / cols - gap;
        roll.Begin(v, (ids.Count + cols - 1) / cols * (ch + gap));
        for (int i = 0; i < ids.Count; i++)
        {
            var c = new Rect(i % cols * (cw + gap), i / cols * (ch + gap) - roll.at, cw, ch);
            if (!roll.Seen(c)) continue;
            int id = ids[i];
            bool locked = !Crafting.Known(id);
            if (Tile(roll, c, id, id == picked, locked)) hit = id;
            float s = ch - 32f;
            Picture(new Rect(c.center.x - s * 0.5f, c.y + 2f, s, s), ShipPicture.Block(new BlockDef(BlockType.Hull, 1, id, Shape.Cube, 0)), locked);
            Colour(sTiny, locked ? new Color(0.8f, 0.9f, 1f, 0.55f) : Shipyard.Soft);
            GUI.Label(new Rect(c.x + 2f, c.yMax - 29f, cw - 4f, 28f), Mats.Of(id).name, sTiny);
            Colour(sTiny, Shipyard.Soft);
        }
        roll.End();
        return hit;
    }

    static void DrawShapes(Rect r, bool small)
    {
        const float gap = 6f;
        int cols = Mathf.Max(3, Mathf.FloorToInt(r.width / (small ? 96f : 118f))), rows = (Shapes.Count + cols - 1) / cols, hit = -1;
        float cw = (r.width - 8f) / cols - gap, ch = small ? 92f : Mathf.Clamp(r.height / rows - gap, 104f, 150f);
        roll.Begin(r, rows * (ch + gap));
        for (int i = 0; i < Shapes.Count; i++)
        {
            var c = new Rect(i % cols * (cw + gap), i / cols * (ch + gap) - roll.at, cw, ch);
            if (!roll.Seen(c)) continue;
            if (Tile(roll, c, i, i == picked, false)) hit = i;
            float s = Mathf.Min(cw, ch - 24f);
            Picture(new Rect(c.center.x - s * 0.5f, c.y + 3f, s, s), ShipPicture.Block(Worn((Shape)i)), false);
            GUI.Label(new Rect(c.x + 2f, c.yMax - 19f, cw - 4f, 16f), Shapes.Of((Shape)i).name, sTiny);
        }
        roll.End();
        if (hit >= 0) Choose(hit);
    }

    static void DrawBench(Rect r, bool small)
    {
        GUI.Label(new Rect(r.x + 2f, r.y, r.width - 4f, 36f), benchLine, sLine);
        float top = r.y + 38f, rw = Mathf.Clamp(r.width * 0.36f, 170f, 300f);

        // Left: what is in the bag.
        const float gap = 5f;
        var bag = new Rect(r.x, top, rw, r.yMax - top);
        int cols = Mathf.Max(2, Mathf.FloorToInt((rw - 8f) / (small ? 58f : 70f))), hit = -1;
        float cw = (rw - 8f) / cols - gap, ch = small ? 72f : 82f;
        rawRoll.Begin(bag, (raws.Count + cols - 1) / cols * (ch + gap));
        for (int i = 0; i < raws.Count; i++)
        {
            var c = new Rect(i % cols * (cw + gap), i / cols * (ch + gap) - rawRoll.at, cw, ch);
            if (!rawRoll.Seen(c)) continue;
            int id = raws[i];
            bool none = Crafting.Have(id) == 0;
            if (Tile(rawRoll, c, RawId + id, uses == id, none)) hit = id;
            float s = ch - 32f;
            Picture(new Rect(c.center.x - s * 0.5f, c.y + 3f, s, s), ShipPicture.Raw(id), none);
            GUI.Label(new Rect(c.x + 1f, c.yMax - 28f, cw - 2f, 28f), Mats.Raws[id].name, sTiny);
            if (none) continue;
            sMid.alignment = TextAnchor.UpperRight;
            Colour(sMid, HudSkin.Amber);
            GUI.Label(new Rect(c.x, c.y + 3f, cw - 5f, 16f), rawCounts[id], sMid);
            Colour(sMid, Color.white);
            sMid.alignment = TextAnchor.MiddleCenter;
        }
        rawRoll.End();
        if (hit >= 0)
        {
            uses = uses == hit ? -1 : hit;
            picked = RawId + hit;
            roll.at = 0f;
            stale = true;
            SFX.Ui(SFX.Id.Click, 0.5f);
        }

        // Right: what can be made of it.
        var v = new Rect(r.x + rw + 8f, top, r.width - rw - 8f, r.yMax - top);
        const float row = 50f;
        int make = -1;
        roll.Begin(v, list.Count * (row + gap));
        for (int i = 0; i < list.Count; i++)
        {
            var c = new Rect(0f, i * (row + gap) - roll.at, v.width - 10f, row);
            if (!roll.Seen(c)) continue;
            int id = list[i];
            bool known = Crafting.Known(id);
            if (Tile(roll, c, id, id == picked, known)) make = id;
            Picture(new Rect(c.x + 4f, c.y + 3f, row - 6f, row - 6f), ShipPicture.Block(new BlockDef(BlockType.Hull, 1, id, Shape.Cube, 0)), false);
            GUI.Label(new Rect(c.x + row + 6f, c.y + 6f, c.width - row - 90f, 20f), Mats.Of(id).name, sBig);
            sMid.alignment = TextAnchor.UpperRight;
            Colour(sMid, known ? HudSkin.Good : HudSkin.Amber);
            if (known || ready[id]) GUI.Label(new Rect(c.x, c.y + 7f, c.width - 10f, 18f), known ? "MADE" : "READY", sMid);
            sMid.alignment = TextAnchor.MiddleLeft;
            var m = Mats.Of(id);
            float nx = c.x + row + 6f, nw = (c.width - row - 12f) / 2f;
            for (int k = 0; k < m.raw.Length; k++, nx += nw)
            {
                Picture(new Rect(nx, c.y + 25f, 21f, 21f), ShipPicture.Raw(m.raw[k]), false);
                Colour(sMid, known || Crafting.Have(m.raw[k]) >= m.need[k] ? HudSkin.Good : HudSkin.Warn);
                GUI.Label(new Rect(nx + 25f, c.y + 26f, 44f, 20f), known ? "" : needs[id][k], sMid);
                Colour(sMid, new Color(0.8f, 0.9f, 1f, 0.7f));
                if (nw > 130f || known) GUI.Label(new Rect(nx + (known ? 25f : 66f), c.y + 26f, nw - (known ? 26f : 68f), 20f), Mats.Raws[m.raw[k]].name, sMid);
            }
            Colour(sMid, Color.white);
            sMid.alignment = TextAnchor.MiddleCenter;
        }
        roll.End();
        if (make >= 0) Choose(make);
    }
}
