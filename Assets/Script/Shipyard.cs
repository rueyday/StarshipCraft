using System.Collections.Generic;
using UnityEngine;

// The shipyard's screen: the block in hand, the hotbar, the readout, balance and
// heading, the job board. YardBag is the inventory it opens, ShipBuilder the ship
// on the stand. GameManager calls Open, Tick, Draw and Back, and nothing else here
// knows how the yard was reached: from the menu, the refit pad or a crew.
//
// Everything written on screen is put together in Tick when it changes; Draw runs
// twice a frame and only draws.
public static class Shipyard
{
    static GameManager gm;
    static ShipBuilder builder;
    static ShipBlueprint Ship => builder.Blueprint;

    static bool helping, jobs, stale = true;
    static string note = "";
    static float noteT;
    static bool noteBad;
    static float ui = 1f;

    static bool Touch => TouchControls.Enabled;

    // ── What GameManager calls ───────────────────────────────────────────────

    public static void Open(GameManager game)
    {
        gm = game;
        ShipPicker.Close();
        YardBag.Close();
        helping = jobs = false;
        note = "";
        noteT = 0f;
        Build();
    }

    static void Build()
    {
        Close();
        var go = new GameObject("Builder");
        // In a cradle of empty sky over the refit pad: the hull is hollow, and the
        // camera must not dip into the deck (ShipBuilder.Room).
        go.transform.position = Carrier.Instance != null ? Carrier.Instance.YardCenter : Vector3.zero;
        builder = go.AddComponent<ShipBuilder>();
        builder.Init(gm.PlayerBlueprint, gm.ViewCamera);
        stale = true;
    }

    public static void Close()
    {
        if (builder == null) return;
        builder.enabled = false;
        OwnMesh.Free(builder.gameObject);
        builder = null;
    }

    public static bool Working { set { if (builder != null) builder.enabled = value; } }

    // Level, credits, the core or the mission may have moved.
    public static void Stale(bool core = false)
    {
        stale = true;
        if (core && builder != null) builder.Refit();
    }

    // Another design on the stand, paid for. It can be undone like anything else.
    public static bool Swap(ShipBlueprint next)
    {
        if (builder == null || !builder.Edit.Swap(next)) return false;
        builder.Frame();
        return true;
    }

    public static void Say(string words, bool bad = false)
    {
        if (string.IsNullOrEmpty(words)) return;
        note = words;
        noteBad = bad;
        noteT = 2.5f + words.Length * 0.03f; // long enough to read it
        if (bad) SFX.Ui(SFX.Id.Deny, 0.7f);
    }

    // What was said belongs to the screen it was said on.
    public static void Hush() => noteT = 0f;

    // Esc: out of what you are doing. False when there is nothing left to leave but the yard.
    public static bool Back()
    {
        if (ShipPicker.Open) ShipPicker.Back();
        else if (YardBag.Open) YardBag.Back();
        else if (builder != null && builder.Cancel()) { }
        else if (helping) helping = false;
        else if (builder != null && builder.Tilting) Balancing(false);
        else if (jobs) jobs = false;
        else return false;
        return true;
    }

    public static void Tick()
    {
        if (builder == null) return;
        if (noteT > 0f) noteT -= Time.deltaTime;
        builder.enabled = !ShipPicker.Open && !YardBag.Open && !helping;
        if (stale || Ship.Version != shipSeen || Hotbar.Version != barSeen || Keys.Version != keysSeen || Crafting.Version != craftSeen || Progression.Credits != creditsSeen || BoardMoved()) Refresh();
        if (ShipPicker.Open) return;
        if (YardBag.Open)
        {
            YardBag.Tick();
            if (YardBag.Typing) return;
            for (int i = 0; i < Hotbar.Slots; i++) if (Keys.Fixed(KeyCode.Alpha1 + i, Keys.Yard)) ChooseSlot(i);
            if (Keys.Down(Key.Bag)) YardBag.Close();
            return;
        }
        if (Keys.Down(Key.Help)) { helping = !helping; return; }
        if (helping && (Input.anyKeyDown && !Input.GetKeyDown(KeyCode.Escape))) { helping = false; return; }
        if (Keys.Down(Key.Bag)) { YardBag.Show(YardBag.Tab.Parts); return; }
        if (Keys.Down(Key.Balance)) Balancing(!builder.Tilting);
        if (Keys.Down(Key.CopyShip)) CopyShip();
        if (Keys.Down(Key.PasteShip)) PasteShip();
        if (Keys.Down(Key.Launch) && Ready) gm.Launch();
    }

    // ── The hand ─────────────────────────────────────────────────────────────

    public static void ChooseSlot(int i) { Hotbar.Choose(i); HandChanged(); SFX.Ui(SFX.Id.Click, 0.4f); }

    // A new block faces the way the yard thinks best until it is turned.
    public static void HandChanged() { stale = true; if (builder != null) builder.Facing = -1; }

    public static void Choose(ShipBuilder.Tool t)
    {
        builder.Using = t;
        if (builder.Tilting) Balancing(false);
        stale = true;
        SFX.Ui(SFX.Id.Click, 0.6f);
    }

    public static void ToggleMirror()
    {
        builder.Edit.Mirror = !builder.Edit.Mirror;
        Say(builder.Edit.Mirror ? "Mirror on: whatever you do on one side is done on the other" : "Mirror off");
        SFX.Ui(SFX.Id.Click, 0.6f);
    }

    // The next mark this pilot can fit: level AND campaign (Mk III is a plot reward).
    public static void NextMark()
    {
        var d = Hotbar.Hand;
        if (Hotbar.Empty(d)) return;
        if (d.type == BlockType.Hull && d.mat > 0) { Say("Only the ship alloy comes in marks", true); return; }
        for (int step = 1; step <= BlockDef.MaxMk; step++)
        {
            int mk = (d.mk - 1 + step) % BlockDef.MaxMk + 1;
            if (!Progression.Unlocked(d.type, mk)) continue;
            if (mk != d.mk) { Hotbar.Put(d.With(mk)); SFX.Ui(SFX.Id.Click, 0.6f); return; }
            break;
        }
        int next = Progression.BestMk(d.type) + 1;
        Say(next > BlockDef.MaxMk ? "" : YardEdit.Locked(new BlockDef(d.type, next)), true);
    }

    static void Balancing(bool on)
    {
        builder.Tilting = on;
        jobs = false;
        if (!on) builder.Engine = null;
        advice = "";
        Hush();
        SFX.Ui(SFX.Id.Click, 0.6f);
    }

    // ── Ship codes ───────────────────────────────────────────────────────────

    static string warned; // the code that would cost an unsaved ship: again to go ahead

    static void CopyShip()
    {
        Web.Copy(NetCodec.Encode(Ship));
        SFX.Ui(SFX.Id.Confirm, 0.7f);
        Say("Ship code copied. Send it to anyone who flies");
    }

    // Clamped to what is unlocked, then it has to fit the wallet with the ship in the yard traded in.
    static void PasteShip()
    {
        string code = (Web.Paste() ?? "").Trim();
        var bp = NetCodec.Decode(code);
        if (bp == null) { Say("That isn't a ship code", true); return; }
        int clamped = Progression.Sanitize(bp), cost = Progression.CostOf(bp), have = Progression.Credits + Progression.CostOf(Ship);
        if (cost > have) { Say("Can't afford that design: " + cost + " cr, you'd have " + have, true); return; }
        bool keep = ShipPicker.Unsaved(Ship), room = ShipPicker.Room(Ship);
        if (keep && !room && warned != code) { warned = code; Say("No room on your shelf: this ship will be lost. Paste again to swap", true); return; }
        warned = null;
        var was = keep && room ? Ship.Clone() : null;
        if (!gm.SwapDesign(bp)) return;
        if (was != null) ShipShelf.Add("MY SHIP", was);
        SFX.Ui(SFX.Id.Warp, 0.5f, 1.3f);
        gm.BuilderToast((clamped > 0 ? "Ship code loaded: " + clamped + " part(s) held back to what you have unlocked" : "Ship code loaded") + (was != null ? ". Your last ship is in MY SHIPS" : ""));
    }

    // ── What it all says ─────────────────────────────────────────────────────

    static int shipSeen, barSeen = -1, keysSeen, craftSeen, creditsSeen;
    static string wallet = "", handName = "", handLine = "", handNo = "", toolLine = "", hint = "", blocks = "", mass = "", accel = "", turn = "", power = "", value = "", verdict = "", launchNo = "", launchFix = "";
    static System.Func<string> fixLaunch; // what the button beside the reason does; "" back if it worked
    static readonly string[] markOf = new string[Hotbar.Slots];
    static readonly bool[] slotLocked = new bool[Hotbar.Slots];
    static bool straight, engines, strongEnough = true;
    static string missed = ""; // why it doesn't
    static bool Ready => launchNo.Length == 0;

    static void Refresh()
    {
        stale = false;
        shipSeen = Ship.Version; barSeen = Hotbar.Version; craftSeen = Crafting.Version; creditsSeen = Progression.Credits;
        wallet = "LEVEL " + Progression.Level + "  ·  " + Progression.Credits + " cr";
        if (keysSeen != Keys.Version) helpLeft = null;
        keysSeen = Keys.Version;

        var d = Hotbar.Hand;
        handName = NameOf(d);
        handLine = Hotbar.Empty(d) ? "Nothing in this slot." : StatsOf(d);
        handNo = Hotbar.Empty(d) ? "" : YardEdit.Locked(d);
        for (int i = 0; i < Hotbar.Slots; i++)
        {
            var s = Hotbar.Slot(i);
            markOf[i] = s.mk == 3 ? "III" : s.mk == 2 ? "II" : "";
            slotLocked[i] = !Hotbar.Empty(s) && YardEdit.Locked(s).Length > 0;
        }

        var w = Ship.Weigh();
        float heat = 0f, steer = Ship.Steer(w.centre);
        foreach (var part in Ship.Blocks.Values) heat += ShipBlueprint.HeatOf(part);
        var camp = Campaign.Instance;
        int might = Ship.Power, rec = camp != null && camp.Active && !camp.IsContract ? StoryData.RecommendedPower(camp.MissionIndex) : 0;
        strongEnough = rec == 0 || might >= rec * 0.8f;
        blocks = Ship.Blocks.Count.ToString();
        power = might + (rec > 0 ? "  (mission: " + rec + ")" : "");
        value = Progression.CostOf(Ship) + " cr";
        mass = w.mass.ToString("0.0") + " t";
        accel = Units.Thrust(w.mass > 0f ? w.push * 220f / w.mass : 0f);
        turn = steer.ToString("0.0") + "  ·  " + heat.ToString("0") + " s";
        engines = w.push > 0f;
        straight = engines && w.True;
        missed = w.Straight ? ": the engines push at a slant. Line up the nose." : ": the push misses the weight.";
        verdict = Verdict(w);

        // An engine at least, and whatever hull a mission asks for (the Choir's resonance run).
        launchNo = engines ? "" : "Add an engine to launch";
        launchFix = "";
        fixLaunch = null;
        string why;
        if (engines && !Ship.HasLanding) { launchNo = "Every ship needs landing gear"; launchFix = "FIT LANDING GEAR"; fixLaunch = builder.Edit.FitLanding; }
        else if (engines && camp != null && camp.Active && !camp.HullGateOk(Ship, out why)) launchNo = why;

        toolLine = Touch ? touchLines[(int)builder.Using] : toolLines[(int)builder.Using];
        hint = Touch ? "Tap to place  ·  drag to look  ·  hold, then drag for a plate  ·  two fingers move and zoom"
                     : "Drag for a row or a plate  ·  right-click takes away  ·  " + Keys.Name(Key.TurnBlock) + " turns  ·  " + Keys.Name(Key.Bag) + " all parts  ·  " + Keys.Name(Key.Help) + " help";
        ReadBoard();
        ReadTrim(w);
    }

    static readonly string[] toolLines =
    {
        "Click a face to put a block on it. Drag for more.", "Click a block to take it off, credits back.",
        "Changes only what a block is made of.", "Turns a block into the one in your hand.",
    };
    static readonly string[] touchLines =
    {
        "Tap a face to put a block on it.", "Tap a block to take it off.", "Tap: changes what it is made of.", "Tap: becomes the block in hand.",
    };

    public static string NameOf(BlockDef d)
    {
        if (Hotbar.Empty(d)) return "Empty";
        string mark = d.mk > 1 || Progression.BestMk(d.type) > 1 && d.mat == 0 ? " " + ShipBlueprint.MarkName(d.mk) : "";
        if (!Shapes.Fits(d.type)) return ShipBlueprint.TypeName(d.type) + mark;
        string s = d.type == BlockType.Armor ? "Armor" + mark : d.mat > 0 ? Mats.Of(d.mat).name : "Hull" + mark;
        if (d.type == BlockType.Armor && d.mat > 0) s += ", " + Mats.Of(d.mat).name.ToLower();
        return d.shape == Shape.Cube ? s : s + "  ·  " + Shapes.Of(d.shape).name.ToLower();
    }

    public static string StatsOf(BlockDef d)
    {
        int hits = ShipBlueprint.HpOf(d), cost = Progression.CostOf(d);
        return ShipBlueprint.MassOf(d).ToString("0.0#") + " t  ·  takes " + hits + (hits == 1 ? " hit  ·  " : " hits  ·  ") + (cost > 0 ? cost + " cr" : "free");
    }

    // Which way the engines will swing it, in words.
    static string Verdict(Balance w)
    {
        if (w.push <= 0f) return "No engines yet";
        if (w.True) return "Flies straight";
        if (w.Straight) return "Slides " + w.Slide.ToString("0") + "° " + (Mathf.Abs(w.along.x) > Mathf.Abs(w.along.y) ? w.along.x > 0f ? "right" : "left" : w.along.y > 0f ? "up" : "down");
        float x = w.twist.x, y = w.twist.y, most = Mathf.Max(Mathf.Abs(x), Mathf.Abs(y));
        if (most < 0.01f) return "Rolls as it flies";
        string side = Mathf.Abs(y) > most * 0.4f ? y > 0f ? "right" : "left" : "", tall = Mathf.Abs(x) > most * 0.4f ? x > 0f ? "down" : "up" : "";
        return "Veers " + side + (side.Length > 0 && tall.Length > 0 ? " and " : "") + tall;
    }

    // ── Drawing ──────────────────────────────────────────────────────────────

    static readonly List<Rect> zones = new List<Rect>(); // where a click belongs to the screen, not the ship
    static GUIStyle sName, sLine, sBtn, sSmallBtn, sTag, sCentre, sToast;
    public static readonly Color Soft = new Color(0.8f, 0.9f, 1f, 0.9f);

    public static bool Over(Vector2 mouse)
    {
        var m = new Vector2(mouse.x, Screen.height - mouse.y) / ui;
        for (int i = 0; i < zones.Count; i++) if (zones[i].Contains(m)) return true;
        return false;
    }

    static void Zone(Rect r) { if (Event.current.type == EventType.Repaint) zones.Add(r); }

    static void Styles()
    {
        if (sName != null) return;
        sName = Text(HudSkin.Heading, 16, Color.white);
        sLine = Text(HudSkin.Small, 13, Soft);
        sTag = Text(HudSkin.Label, 12, HudSkin.Cyan);
        sCentre = Text(HudSkin.Small, 13, Soft);
        sCentre.alignment = TextAnchor.MiddleCenter;
        sToast = new GUIStyle(sCentre) { fontSize = 17, fontStyle = FontStyle.Bold };
        sBtn = new GUIStyle(HudSkin.Button) { fontSize = 14, padding = new RectOffset(4, 4, 2, 2) };
        sSmallBtn = new GUIStyle(sBtn) { fontSize = 12 };
    }

    public static GUIStyle Text(GUIStyle from, int size, Color c)
    {
        var s = new GUIStyle(from) { fontSize = size, padding = new RectOffset(0, 0, 0, 0) };
        s.normal.textColor = c;
        return s;
    }

    static void Panel(Rect r) { HudSkin.DrawPanel(r); Zone(r); }

    static void Label(Rect r, string s, GUIStyle style, Color c)
    {
        Color was = style.normal.textColor;
        style.normal.textColor = c;
        GUI.Label(r, s, style);
        style.normal.textColor = was;
    }

    // A rounded plate in one colour, or just its rim.
    public static void Plate(Rect r, Color c, float rim = 0f)
        => GUI.DrawTexture(r, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, c, rim, 6f);

    static bool Button(Rect r, string label, bool on = false, bool can = true, bool small = false)
    {
        Zone(r);
        GUI.enabled = can;
        bool hit = GUI.Button(r, label, small ? sSmallBtn : sBtn);
        GUI.enabled = true;
        if (on) { Plate(r, new Color(HudSkin.Amber.r, HudSkin.Amber.g, HudSkin.Amber.b, 0.16f)); Plate(r, HudSkin.Amber, 2f); }
        return hit;
    }

    public static void Draw(float sw, float sh, float scale)
    {
        if (builder == null) return;
        ui = scale;
        Styles();
        if (Event.current.type == EventType.Repaint) zones.Clear();
        if (ShipPicker.Open) { ShipPicker.Draw(sw, sh, gm); return; }
        // There is a lot to read here, so a big screen gets bigger words, not more sky.
        float grow = Touch ? 1f : Mathf.Clamp(Mathf.Min(sw / 1280f, sh / 720f), 1f, 1.35f);
        var was = GUI.matrix;
        GUI.matrix = was * Matrix4x4.Scale(new Vector3(grow, grow, 1f));
        ui = scale * grow;
        DrawAll(sw / grow, sh / grow);
        GUI.matrix = was;
    }

    static void DrawAll(float sw, float sh)
    {
        bool small = Touch || sw < 1100f || sh < 640f;
        if (YardBag.Open)
        {
            Zone(new Rect(0f, 0f, sw, sh));
            float bar = small ? 66f : 86f;
            YardBag.Draw(new Rect(0f, 0f, sw, sh - bar), small);
            if (YardBag.Open) DrawHotbar(sw, sh, small);
            float bw = Mathf.Min(sw - 16f, 1180f), bx = (sw - bw) * 0.5f; // beside the tabs, where it covers nothing
            DrawNote(bx + (small ? 452f : 548f), bx + bw - 106f, Mathf.Max(0f, (sh - bar - 732f) * 0.5f) + 16f);
            return;
        }
        if (helping) { Zone(new Rect(0f, 0f, sw, sh)); DrawHelp(sw, sh); return; }
        DrawLabels();
        if (small) DrawSmall(sw, sh); else DrawWide(sw, sh);
        if (builder == null) return; // that was LAUNCH
        DrawHotbar(sw, sh, small);
        DrawNote(0f, small && builder.Tilting ? sw - 338f : sw, sh - (small ? 118f : 158f));
        if (builder.Count.Length > 0)
        {
            Vector2 m = new Vector2(Input.mousePosition.x, Screen.height - Input.mousePosition.y) / ui;
            float w = sLine.CalcSize(Said(builder.Count)).x + 20f;
            var r = new Rect(Mathf.Min(m.x + 18f, sw - w - 10f), Mathf.Max(4f, m.y + (Touch ? -70f : 14f)), w, 26f); // clear of the finger
            Plate(r, new Color(0.02f, 0.06f, 0.1f, 0.85f));
            Label(new Rect(r.x + 10f, r.y + 5f, w, 18f), builder.Count, sLine, Color.white);
        }
    }

    static readonly GUIContent said = new GUIContent();
    static GUIContent Said(string s) { said.text = s; return said; }

    // Between left and right; words too many for that are written smaller, then on two lines.
    static void DrawNote(float left, float right, float y)
    {
        if (noteT <= 0f || note.Length == 0) return;
        float most = right - left - 16f, a = Mathf.Clamp01(noteT * 2f);
        sToast.fontSize = 17;
        float w = sToast.CalcSize(Said(note)).x + 34f;
        if (w > most) { sToast.fontSize = 14; w = sToast.CalcSize(Said(note)).x + 34f; }
        bool two = w > most;
        w = Mathf.Min(w, most);
        var r = new Rect((left + right - w) * 0.5f, two ? y - 8f : y, w, two ? 42f : 30f);
        Plate(r, new Color(0.02f, 0.06f, 0.1f, 0.88f * a));
        Color c = noteBad ? HudSkin.Warn : HudSkin.Good;
        c.a = a;
        Label(r, note, sToast, c);
    }

    // The marks on the ship, named.
    static void DrawLabels()
    {
        Tag(builder.NoseTip, "NOSE", HudSkin.Cyan, true);
        if (!builder.Tilting) return;
        Tag(builder.WeightAt, "WEIGHT", new Color(1f, 0.9f, 0.3f), false);
        if (engines) Tag(builder.PushTip, "PUSH", straight ? HudSkin.Good : HudSkin.Amber, true);
    }

    // On the spot, or just to the right of it.
    static void Tag(Vector3 grid, string word, Color c, bool on)
    {
        Vector2 at;
        if (!builder.OnScreen(grid, out at)) return;
        float w = sTag.CalcSize(Said(word)).x + 8f, x = at.x / ui + (on ? -w * 0.5f : 24f), y = (Screen.height - at.y) / ui - 9f;
        Plate(new Rect(x, y, w, 18f), new Color(0.02f, 0.06f, 0.1f, 0.6f));
        Label(new Rect(x + 4f, y + 2f, w, 16f), word, sTag, c);
    }

    // ── A computer's screen ──────────────────────────────────────────────────

    static void DrawWide(float sw, float sh)
    {
        // Left: the hand and what it does.
        Panel(new Rect(10f, 10f, 304f, 288f));
        GUI.Label(new Rect(22f, 16f, 120f, 20f), "SHIPYARD", HudSkin.Heading);
        sTag.alignment = TextAnchor.UpperRight;
        GUI.Label(new Rect(120f, 18f, 182f, 18f), wallet, sTag);
        sTag.alignment = TextAnchor.UpperLeft;
        DrawHand(new Rect(22f, 42f, 280f, 72f));
        for (int i = 0; i < 4; i++)
            if (Button(new Rect(22f + i * 71f, 122f, 67f, 30f), toolNames[i], (int)builder.Using == i && !builder.Tilting, true, true)) Choose((ShipBuilder.Tool)i);
        GUI.Label(new Rect(22f, 157f, 282f, 18f), builder.Tilting ? "Click an engine to tilt it." : toolLine, sLine);
        bool turns = Turns;
        if (Button(new Rect(22f, 180f, 90f, 30f), "TURN", false, turns, true)) builder.TurnBlock(false);
        if (Button(new Rect(117f, 180f, 90f, 30f), "TIP OVER", false, turns, true)) builder.TurnBlock(true);
        if (Button(new Rect(212f, 180f, 90f, 30f), builder.Facing < 0 ? "FACES: AUTO" : "FACES: SET", builder.Facing >= 0, turns && builder.Facing >= 0, true)) HandChanged();
        if (Button(new Rect(22f, 215f, 280f, 30f), builder.Edit.Mirror ? "MIRROR: BOTH SIDES AT ONCE" : "MIRROR: OFF", builder.Edit.Mirror, true, true)) ToggleMirror();
        if (Button(new Rect(22f, 250f, 138f, 34f), "UNDO", false, builder.Edit.CanUndo)) builder.Undo();
        if (Button(new Rect(164f, 250f, 138f, 34f), "REDO", false, builder.Edit.CanRedo)) builder.Redo();

        // Beside it: the ways out.
        DrawDoors(322f, 10f, 100f, 34f, true);

        // Right: how it flies, then the job board or the balance panel.
        float x = sw - 340f;
        Panel(new Rect(x, 10f, 330f, 238f));
        GUI.Label(new Rect(x + 12f, 16f, 200f, 20f), "ENGINEERING", HudSkin.Heading);
        Row(x, 40f, "BLOCKS", blocks, Color.white);
        Row(x, 62f, "MASS", mass, Color.white);
        Row(x, 84f, "ACCEL", accel, Color.white);
        Row(x, 106f, "TURN · TURBO", turn, Color.white);
        Row(x, 128f, "POWER", power, strongEnough ? HudSkin.Good : HudSkin.Warn);
        Row(x, 150f, "SHIP VALUE", value, Color.white);
        Row(x, 172f, "BALANCE", verdict, straight ? HudSkin.Good : HudSkin.Warn);
        if (Button(new Rect(x + 12f, 202f, 306f, 36f), "BALANCE & HEADING", builder.Tilting)) Balancing(!builder.Tilting);
        if (builder.Tilting) DrawTrim(new Rect(x, 254f, 330f, TrimTall));
        else DrawJobs(new Rect(x, 256f, 330f, 222f));

        DrawLaunch(new Rect(sw - 210f, sh - 76f, 200f, 60f), new Rect(sw - 340f, sh - 100f, 330f, 20f));
        sTag.alignment = TextAnchor.UpperCenter;
        float hw = sTag.CalcSize(Said(hint)).x + 24f;
        Plate(new Rect((sw - hw) * 0.5f, sh - 102f, hw, 22f), new Color(0.02f, 0.06f, 0.1f, 0.7f));
        Label(new Rect(sw * 0.5f - 380f, sh - 98f, 760f, 18f), hint, sTag, Soft);
        sTag.alignment = TextAnchor.UpperLeft;
    }

    static readonly string[] toolNames = { "BUILD", "REMOVE", "PAINT", "SWAP" };
    static bool Turns { get { var d = Hotbar.Hand; return Shapes.Fits(d.type) && d.shape != Shape.Cube; } }

    static void Row(float x, float y, string label, string v, Color c)
    {
        GUI.Label(new Rect(x + 12f, y, 150f, 30f), label, HudSkin.Label);
        HudSkin.Value.alignment = TextAnchor.UpperRight;
        Label(new Rect(x + 12f, y, 306f, 30f), v, HudSkin.Value, c);
        HudSkin.Value.alignment = TextAnchor.UpperLeft;
    }

    static void DrawHand(Rect r)
    {
        var d = Hotbar.Hand;
        var pic = new Rect(r.x, r.y, r.height, r.height);
        Plate(pic, new Color(0.09f, 0.19f, 0.27f, 0.9f));
        if (!Hotbar.Empty(d)) GUI.DrawTexture(pic, ShipPicture.Block(d), ScaleMode.ScaleToFit);
        float x = pic.xMax + 10f, w = r.xMax - x;
        GUI.Label(new Rect(x, r.y + 2f, w, 38f), handName, sName);
        Label(new Rect(x, r.y + 40f, w, 34f), handNo.Length > 0 ? handNo : handLine, sLine, handNo.Length > 0 ? HudSkin.Amber : Soft);
    }

    static void DrawDoors(float x, float y, float w, float h, bool down)
    {
        for (int i = 0; i < 5; i++)
        {
            var r = down ? new Rect(x, y + i * (h + 5f), w, h) : new Rect(x + i * (w + 5f), y, w, h);
            if (!Button(r, i == 4 ? "HELP" : doors[i], false, true, true)) continue;
            SFX.Ui(SFX.Id.Click);
            if (i == 0) gm.OpenPause();
            else if (i == 1) ShipPicker.Show(gm, ShipPicker.Tab.Ready);
            else if (i == 2) ShipPicker.Show(gm, ShipPicker.Tab.Upgrades);
            else if (i == 3) YardBag.Show(YardBag.Tab.Bench);
            else helping = true;
        }
    }
    static readonly string[] doors = { "MENU", "SHIPS", "UPGRADES", "BENCH" };

    static void FixLaunch()
    {
        string no = fixLaunch();
        if (no.Length > 0) Say(no, true);
        else { SFX.Ui(SFX.Id.Place, 0.8f); Say("Fitted. " + Keys.Name(Key.Undo, "UNDO") + " takes it off again"); }
    }

    static void DrawLaunch(Rect r, Rect why)
    {
        if (!Ready)
        {
            if (launchFix.Length > 0) { if (Button(new Rect(r.x, why.y - 14f, r.width, 34f), launchFix, true)) FixLaunch(); why.y -= 38f; }
            sLine.alignment = TextAnchor.LowerRight;
            Label(new Rect(why.x, why.y - 20f, why.width, 40f), launchNo, sLine, HudSkin.Warn);
            sLine.alignment = TextAnchor.UpperLeft;
        }
        if (Button(r, "LAUNCH ►", false, Ready)) { SFX.Ui(SFX.Id.Click); gm.Launch(); }
    }

    // ── A phone's, or a small window ─────────────────────────────────────────
    // Big buttons down both sides, the bottom corners left free for thumbs.

    static void DrawSmall(float sw, float sh)
    {
        float notch = Touch ? Mathf.Max(Screen.safeArea.xMin, Screen.width - Screen.safeArea.xMax) / ui : 0f;
        float l = 8f + notch, r = sw - 8f - notch;
        DrawDoors(l, 8f, 83f, 38f, false);

        if (Button(new Rect(r - 112f, 8f, 112f, 44f), "LAUNCH ►", false, Ready)) { SFX.Ui(SFX.Id.Click); gm.Launch(); return; }
        if (Button(new Rect(r - 204f, 8f, 86f, 44f), "BALANCE", builder.Tilting, true, true)) Balancing(!builder.Tilting);
        if (launchFix.Length > 0 && !builder.Tilting && !jobs && Button(new Rect(r - 260f, 78f, 170f, 42f), launchFix, true, true, true)) FixLaunch();
        float jx = r - 270f;
        if (jx > l + 438f && !OnMission && Button(new Rect(jx, 8f, 60f, 44f), "JOBS", jobs, true, true)) { bool on = !jobs; if (builder.Tilting) Balancing(false); jobs = on; }
        sLine.alignment = TextAnchor.UpperRight;
        Label(new Rect(r - 420f, 56f, 420f, 18f), Ready ? verdict : launchNo, sLine, Ready && straight ? HudSkin.Good : HudSkin.Warn);
        sLine.alignment = TextAnchor.UpperLeft;
        GUI.Label(new Rect(l + 2f, 52f, 240f, 18f), wallet, sTag);

        const float step = 48f, tall = 42f, wide = 76f;
        for (int i = 0; i < 4; i++)
            if (Button(new Rect(l, 78f + i * step, wide, tall), toolNames[i], (int)builder.Using == i && !builder.Tilting, true, true)) Choose((ShipBuilder.Tool)i);
        if (Button(new Rect(l, 78f + 4 * step, wide, tall), "VIEW ALL", false, true, true)) builder.Frame();

        if (builder.Tilting) DrawTrim(new Rect(r - 330f, 78f, 330f, TrimTall));
        else if (jobs) DrawJobs(new Rect(r - 330f, 78f, 330f, 222f));
        else
        {
            float x = r - wide;
            if (Button(new Rect(x, 78f, wide, tall), "UNDO", false, builder.Edit.CanUndo, true)) builder.Undo();
            if (Button(new Rect(x, 78f + step, wide, tall), "REDO", false, builder.Edit.CanRedo, true)) builder.Redo();
            if (Button(new Rect(x, 78f + 2 * step, wide, tall), "MIRROR", builder.Edit.Mirror, true, true)) ToggleMirror();
            bool turns = Turns;
            if (Button(new Rect(x, 78f + 3 * step, wide, tall), "TURN", builder.Facing >= 0, turns, true)) builder.TurnBlock(false);
            if (Button(new Rect(x, 78f + 4 * step, wide, tall), "TIP OVER", false, turns, true)) builder.TurnBlock(true);
        }
        if (builder.Tilting) return;
        string held = handNo.Length > 0 ? handNo : handName;
        float hw = sCentre.CalcSize(Said(held)).x + 24f;
        var name = new Rect((sw - hw) * 0.5f, sh - 84f, hw, 22f);
        Plate(name, new Color(0.02f, 0.06f, 0.1f, 0.75f));
        Label(name, held, sCentre, handNo.Length > 0 ? HudSkin.Amber : Color.white);
    }

    // ── The hotbar ───────────────────────────────────────────────────────────

    static readonly string[] digits = { "1", "2", "3", "4", "5", "6", "7", "8", "9" };

    static void DrawHotbar(float sw, float sh, bool small)
    {
        float s = small ? 46f : 58f, gap = small ? 4f : 5f, bag = small ? 58f : 78f, w = Hotbar.Slots * (s + gap) + bag;
        if (small && builder.Tilting && !YardBag.Open) return; // the balance panel needs the room
        float x = (sw - w) * 0.5f, y = sh - s - (small ? 10f : 14f);
        Zone(new Rect(x - 6f, y - 6f, w + 12f, s + 12f));
        for (int i = 0; i < Hotbar.Slots; i++, x += s + gap)
        {
            var r = new Rect(x, y, s, s);
            var d = Hotbar.Slot(i);
            bool on = i == Hotbar.At;
            Plate(r, new Color(0.09f, 0.19f, 0.27f, on ? 0.95f : 0.85f));
            if (!Hotbar.Empty(d))
            {
                GUI.color = new Color(1f, 1f, 1f, slotLocked[i] ? 0.35f : 1f);
                GUI.DrawTexture(new Rect(r.x + 3f, r.y + 3f, s - 6f, s - 6f), ShipPicture.Block(d), ScaleMode.ScaleToFit);
                GUI.color = Color.white;
            }
            Plate(r, on ? HudSkin.Amber : new Color(HudSkin.Cyan.r, HudSkin.Cyan.g, HudSkin.Cyan.b, 0.35f), on ? 3f : 1f);
            if (!Touch) Label(new Rect(r.x + 5f, r.y + 3f, 14f, 16f), digits[i], sTag, on ? HudSkin.Amber : HudSkin.Cyan);
            sTag.alignment = TextAnchor.LowerRight;
            Label(new Rect(r.x, r.y, s - 5f, s - 3f), markOf[i], sTag, Color.white);
            sTag.alignment = TextAnchor.UpperLeft;
            if (GUI.Button(r, GUIContent.none, GUIStyle.none)) ChooseSlot(i);
        }
        if (Button(new Rect(x, y, bag, s), YardBag.Open ? "CLOSE" : "ALL\nPARTS", YardBag.Open, true, small))
        {
            SFX.Ui(SFX.Id.Click);
            if (YardBag.Open) YardBag.Close(); else YardBag.Show(YardBag.Tab.Parts);
        }
    }

    // ── Balance and heading ──────────────────────────────────────────────────

    static readonly string[] trimNames = { "NOSE  left / right", "NOSE  up / down", "WEIGHT  left / right", "WEIGHT  up / down", "WEIGHT  back / front" };
    static readonly string[] trimSays = new string[5];
    static string engineSays = "", advice = "";
    static bool adviceBad;
    static Vector3Int? engineSeen;

    static void ReadTrim(Balance w)
    {
        trimSays[0] = Way(Ship.Yaw * 0.1f, "°", " right", " left");
        trimSays[1] = Way(Ship.Pitch * 0.1f, "°", " up", " down");
        // Where it really is, which the hull may have had a say in.
        Vector3 moved = w.centreBuilt - w.freeBuilt;
        trimSays[2] = Way(moved.x, " m", " right", " left");
        trimSays[3] = Way(moved.y, " m", " up", " down");
        trimSays[4] = Way(moved.z, " m", " front", " back");
        ReadEngine();
    }

    static string Way(float v, string unit, string more, string less) => Mathf.Abs(v) < 0.05f ? "0" + unit : Mathf.Abs(v).ToString("0.0") + unit + (v > 0f ? more : less);

    static void ReadEngine()
    {
        engineSeen = builder.Engine;
        if (engineSeen == null) { engineSays = Touch ? "Tap an engine to tilt it." : "Click an engine to tilt it."; return; }
        int yaw, pitch;
        Tilt.Read(Ship.Blocks[engineSeen.Value].turn, out yaw, out pitch);
        engineSays = "ENGINE  " + (yaw == 0 && pitch == 0 ? "straight" : (yaw != 0 ? Way(yaw * Tilt.Step, "°", " right", " left") : "") + (yaw != 0 && pitch != 0 ? ", " : "") + (pitch != 0 ? Way(pitch * Tilt.Step, "°", " up", " down") : ""));
    }

    static void Advise(string no, string done)
    {
        adviceBad = no.Length > 0;
        advice = adviceBad ? no + "." : done;
        SFX.Ui(adviceBad ? SFX.Id.Deny : SFX.Id.Confirm, 0.7f);
    }

    const float TrimTall = 384f; // what fits over the launch button, and on a phone

    static void DrawTrim(Rect p)
    {
        Panel(p);
        if (engineSeen != builder.Engine) ReadEngine();
        var edit = builder.Edit;
        float x = p.x + 12f, w = p.width - 24f, y = p.y + 8f;
        GUI.Label(new Rect(x, y, 220f, 20f), "BALANCE & HEADING", HudSkin.Heading);
        if (Button(new Rect(p.xMax - 74f, p.y + 5f, 64f, 26f), "DONE", false, true, true)) { Balancing(false); return; }
        y += 25f;
        // The one line that matters, or why a button couldn't.
        Label(new Rect(x, y, w, 34f), advice.Length > 0 ? advice : straight ? "Flies straight: the push goes through the weight." : engines ? verdict + missed : "No engines yet. Nothing will move it.",
              sLine, advice.Length > 0 ? adviceBad ? HudSkin.Warn : HudSkin.Good : straight ? HudSkin.Good : HudSkin.Warn);
        y += 34f;
        float half = (w - 6f) * 0.5f;
        if (Button(new Rect(x, y, half, 34f), "LINE UP THE NOSE", false, engines, true)) Advise(edit.LineUp(), "The nose now points where the engines push it.");
        if (Button(new Rect(x + half + 6f, y, half, 34f), "SHIFT THE WEIGHT", false, engines, true)) Advise(edit.ShiftWeight(), "The weight now sits in front of the engines.");
        y += 38f;

        int yaw = Ship.Yaw, pitch = Ship.Pitch;
        Vector3Int b = Ship.Ballast;
        float reach = Mathf.Clamp(builder.Length * 5f, 20f, ShipBlueprint.MaxBallast);
        bool was = GUI.changed;
        GUI.changed = false;
        yaw = Slide(x, ref y, w, 0, yaw, ShipBlueprint.MaxHeading, 5);
        pitch = Slide(x, ref y, w, 1, pitch, ShipBlueprint.MaxHeading, 5);
        b.x = Slide(x, ref y, w, 2, b.x, reach, 1);
        b.y = Slide(x, ref y, w, 3, b.y, reach, 1);
        b.z = Slide(x, ref y, w, 4, b.z, reach, 1);
        if (GUI.changed && (yaw != Ship.Yaw || pitch != Ship.Pitch || b != Ship.Ballast)) { edit.Trim(b, yaw, pitch, true); advice = ""; }
        GUI.changed = was;
        if (GUIUtility.hotControl == 0 && Event.current.type == EventType.Repaint) edit.EndDrag();

        GUI.Label(new Rect(x, y + 1f, w, 18f), engineSays, sLine);
        y += 20f;
        bool one = builder.Engine != null;
        const float end = 92f;
        float bw = (w - end - 5f * 4f) / 4f;
        for (int i = 0; i < 5; i++)
            if (Button(new Rect(x + i * (bw + 5f), y, i == 4 ? end : bw, 32f), tilts[i], false, one, i == 4))
            {
                edit.TiltEngine(builder.Engine.Value, i == 0 ? -1 : i == 1 ? 1 : 0, i == 2 ? 1 : i == 3 ? -1 : 0);
                advice = "";
                SFX.Ui(SFX.Id.Click, 0.6f);
            }
        y += 37f;
        float third = (w - 10f) / 3f;
        if (Button(new Rect(x, y, third, 32f), "◄ TURN SHIP", false, true, true)) TurnShip(false);
        if (Button(new Rect(x + third + 5f, y, third, 32f), "TURN SHIP ►", false, true, true)) TurnShip(true);
        if (Button(new Rect(x + 2f * (third + 5f), y, third, 32f), "RESET", false, true, true)) { edit.Reset(); Advise("", "Back to how it was built."); }
    }

    static readonly string[] tilts = { "◄", "►", "▲", "▼", "STRAIGHT" };

    static void TurnShip(bool right)
    {
        builder.Edit.TurnShip(right);
        builder.Engine = null;
        builder.Frame();
        Advise("", "The hull is turned round. Engines still push ahead.");
    }

    static int Slide(float x, ref float y, float w, int i, int v, float most, int step)
    {
        GUI.Label(new Rect(x, y, 140f, 18f), trimNames[i], sTag);
        sTag.alignment = TextAnchor.UpperRight;
        Label(new Rect(x, y, w, 18f), trimSays[i], sTag, Color.white);
        sTag.alignment = TextAnchor.UpperLeft;
        float to = GUI.HorizontalSlider(new Rect(x, y + 18f, w, 16f), v, -most, most);
        y += 36f;
        if (Mathf.Abs(to - v) < step * 0.5f) return v;
        int n = Mathf.RoundToInt(to / step) * step;
        return Mathf.Abs(n) <= most * 0.03f ? 0 : n; // the middle is easy to find again
    }

    // ── The job board (free flight only) ─────────────────────────────────────

    static readonly Mission[] jobSeen = new Mission[Contracts.Slots];
    static readonly string[] jobPays = new string[Contracts.Slots];
    static Mission taken;
    static string takenTitle = "";

    static bool BoardMoved()
    {
        var camp = Campaign.Instance;
        if ((camp != null && camp.Active ? camp.Current : null) != taken) return true;
        for (int i = 0; i < Contracts.Slots; i++) if ((i < Contracts.Board.Count ? Contracts.Board[i] : null) != jobSeen[i]) return true;
        return false;
    }

    static void ReadBoard()
    {
        var camp = Campaign.Instance;
        taken = camp != null && camp.Active ? camp.Current : null;
        takenTitle = taken != null ? "ACTIVE:  " + taken.title : "";
        for (int i = 0; i < Contracts.Slots; i++)
        {
            var c = jobSeen[i] = i < Contracts.Board.Count ? Contracts.Board[i] : null;
            jobPays[i] = c == null ? "" : (Progression.MissionCredits(c.minutes) + c.bonusCredits) + " cr  ·  " + Progression.MissionXp(c.minutes) + " xp  ·  ~" + c.minutes + " min";
        }
    }

    static bool OnMission { get { var c = Campaign.Instance; return c != null && c.Active && !c.IsContract; } }

    static void DrawJobs(Rect p)
    {
        var camp = Campaign.Instance;
        if (camp == null || OnMission) return; // a story mission has its own orders
        Panel(p);
        float x = p.x + 12f, w = p.width - 24f, y = p.y + 34f;
        GUI.Label(new Rect(x, p.y + 6f, 250f, 20f), "GUILD CONTRACTS", HudSkin.Heading);
        if (taken != null)
        {
            Label(new Rect(x, y, w, 36f), takenTitle, sName, HudSkin.Amber);
            GUI.Label(new Rect(x, y + 42f, w, 90f), taken.brief, sLine);
            if (Button(new Rect(x, p.yMax - 44f, 130f, 34f), "ABANDON"))
            { SFX.Ui(SFX.Id.Click, 0.6f); Contracts.Replace(taken, Progression.Level); camp.Stop(); stale = true; }
            return;
        }
        if (Teamwork.Helping) { GUI.Label(new Rect(x, y, w, 80f), Teamwork.Board, sLine); return; }
        for (int i = 0; i < Contracts.Slots; i++, y += 61f)
        {
            if (jobSeen[i] == null) continue;
            HudSkin.OneLine(new Rect(x, y, w, 20f), jobSeen[i].title, sName);
            GUI.Label(new Rect(x, y + 25f, 220f, 18f), jobPays[i], sLine);
            if (Button(new Rect(p.xMax - 92f, y + 20f, 80f, 30f), "TAKE", false, true, true)) { SFX.Ui(SFX.Id.Confirm, 0.7f); camp.StartContract(jobSeen[i]); stale = true; }
        }
    }

    // ── Help ─────────────────────────────────────────────────────────────────

    static string[] helpLeft, helpRight; // what to press, what it does, turn about

    static void WriteHelp()
    {
        System.Func<Key, string> k = Keys.Name;
        if (Touch)
        {
            helpLeft = new[] { "Tap", "Use the tool in hand", "Hold, then drag", "A row or a plate at once", "Drag", "Look round the ship", "Two fingers", "Slide, and pinch to zoom", "MIRROR", "Both wings at once" };
            helpRight = new[] { "ALL PARTS", "Parts, materials, shapes, bench", "TURN, TIP OVER", "Which way a shape faces", "PAINT", "Change only what it's made of", "SWAP", "Becomes the block in hand", "BALANCE", "Make it fly straight" };
            return;
        }
        helpLeft = new[]
        {
            "Left click", "Place, or use the tool", "Drag", "A row or a plate at once", "Wheel while dragging", "Make it thicker", "Right click, drag", "Take blocks away",
            "Middle click, " + k(Key.Pick), "Pick up the block you point at", k(Key.TurnBlock) + ",  " + k(Key.TipBlock), "Turn the shape, tip it over", k(Key.Mirror), "Mirror: both wings at once",
            k(Key.Brush), "Build, paint or swap", k(Key.Undo) + ",  " + k(Key.Redo), "Undo, do it again (Ctrl or Cmd too)",
        };
        helpRight = new[]
        {
            "1 to 9, Shift + wheel", "Choose from the bar below", k(Key.Mark), "Next mark of a part", k(Key.Bag), "All parts, shapes, bench", k(Key.Balance), "Balance and heading",
            "Drag the sky, " + k(Key.Left) + " " + k(Key.Right), "Look round the ship", "Wheel", "Zoom", "Shift + drag the sky", "Slide the view", k(Key.Look) + ",  " + k(Key.Whole), "Look at a block, at all of it",
            k(Key.CopyShip) + ",  " + k(Key.PasteShip), "Copy and paste ship codes",
        };
    }

    static void DrawHelp(float sw, float sh)
    {
        if (helpLeft == null) WriteHelp();
        float w = Mathf.Min(sw - 16f, 960f), row = 30f, h = 128f + helpLeft.Length / 2 * row;
        var p = new Rect((sw - w) * 0.5f, (sh - h) * 0.5f, w, h);
        HudSkin.DrawPanel(p);
        GUI.Label(new Rect(p.x + 20f, p.y + 12f, 300f, 20f), "HOW THE SHIPYARD WORKS", HudSkin.Heading);
        for (int side = 0; side < 2; side++)
        {
            var t = side == 0 ? helpLeft : helpRight;
            float x = p.x + 20f + side * (w - 20f) * 0.5f, cut = Mathf.Min(170f, w * 0.18f);
            for (int i = 0; i < t.Length; i += 2)
            {
                float y = p.y + 44f + i / 2 * row;
                Label(new Rect(x, y, cut, row), t[i], sLine, HudSkin.Amber);
                GUI.Label(new Rect(x + cut + 6f, y, w * 0.5f - cut - 36f, row), t[i + 1], sLine);
            }
        }
        Label(new Rect(p.x + 20f, p.yMax - 76f, w - 180f, 60f), "Every block must be joined to the core. Mk I parts are free, and taking a block off gives back all it cost. The ship flies straight when its engines push through its weight: BALANCE does that for you.", sLine, HudSkin.Cyan);
        if (GUI.Button(new Rect(p.xMax - 140f, p.yMax - 56f, 120f, 40f), "GOT IT", sBtn)) { SFX.Ui(SFX.Id.Click); helping = false; }
    }
}
