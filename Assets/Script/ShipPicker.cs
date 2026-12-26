using System.Collections.Generic;
using UnityEngine;

// The shipyard's ship screens: the ready-made ships, the pilot's own shelf
// (ShipShelf), and the two systems every ship has, the basic shield and the core.
// Everything on a card is worked out when something changes; Draw only draws.
// A ship of the pilot's own is never lost by loading another: it goes on the shelf.
public static class ShipPicker
{
    public enum Tab { Ready, Mine, Upgrades }

    class Card
    {
        public string name, line, tag = "", blocks = "", status = "EMPTY", why = "";
        public bool usable, current;
        public float accel01, turn01;
        public Texture2D picture;
        public ShipBlueprint bp; // as it can be flown now
        public string code;      // as it was designed
        public int held;         // parts held back until they unlock
    }

    public static bool Open { get; private set; }

    const string OldKey = "ship_custom"; // where the one ship of the pilot's own used to be kept
    static readonly string[] TabNames = { "READY-MADE", "MY SHIPS", "UPGRADES" };
    static readonly List<Card> cards = new List<Card>();
    static readonly Dictionary<string, Texture2D> pictures = new Dictionary<string, Texture2D>(); // by ship code
    const int MostPictures = 60;
    static Tab tab;
    static int page, chosen = -1;
    static string wallet = "", message = "", naming; // naming: what is typed so far, null when not
    static string ask = "";   // the button waiting for its second click
    static bool bad;
    static GUIStyle sName, sTag, sLine, sStatus, sBlocks, sSmallBtn;

    public static void Show(GameManager gm, Tab first)
    {
        Forget();
        Open = true;
        Adopt();
        Go(gm, first);
        // Straight to the pilot's own when that is what is in the yard.
        if (first == Tab.Ready && ShipShelf.IndexOf(gm.PlayerBlueprint) >= 0) Go(gm, Tab.Mine);
    }

    public static void Close() { Open = false; naming = null; ask = ""; }

    // A pilot saving one version after another leaves a picture of each.
    static void Forget()
    {
        if (pictures.Count <= MostPictures) return;
        foreach (var p in pictures.Values) Object.Destroy(p);
        pictures.Clear();
    }

    // Esc: out of what you are doing, then out of the screen.
    public static void Back()
    {
        if (naming != null) naming = null;
        else Close();
    }

    static void Adopt()
    {
        string old = PlayerPrefs.GetString(OldKey, "");
        if (old.Length == 0) return;
        var bp = NetCodec.Decode(old);
        if (bp != null && ShipShelf.IndexOf(bp) < 0 && !ShipShelf.Add("MY SHIP", bp) && ShipShelf.Full) return;
        PlayerPrefs.DeleteKey(OldKey);
    }

    static void Go(GameManager gm, Tab to)
    {
        tab = to;
        page = 0;
        chosen = -1;
        naming = null;
        Refresh(gm);
        for (int i = 0; i < cards.Count; i++) if (cards[i].current) chosen = i;
        if (tab == Tab.Mine && ShipShelf.Equipped > 0)
        {
            Say(ShipShelf.Equipped + (ShipShelf.Equipped == 1 ? " ship here has" : " ships here have") + " been given landing gear, free: planets pull now.");
            ShipShelf.Equipped = 0;
            return;
        }
        Say(tab == Tab.Mine && cards.Count == 0 ? "Nothing saved yet. Save the ship in the yard, or paste a friend's ship code."
          : tab == Tab.Upgrades ? "Fitted to every ship you fly, whatever it is built of."
          : "Your parts are traded in at full price. Mk I is free.");
    }

    static void Say(string words, bool wrong = false) { message = words; bad = wrong; ask = ""; }

    static void Refresh(GameManager gm)
    {
        wallet = "LEVEL " + Progression.Level + "  ·  " + Progression.Credits + " cr";
        cards.Clear();
        ask = "";
        var yard = gm.PlayerBlueprint;
        if (tab == Tab.Ready)
        {
            int at = ShipPresets.IndexOf(yard);
            for (int i = 0; i < ShipPresets.All.Length; i++)
            {
                var p = ShipPresets.All[i];
                cards.Add(Make(p.name, p.line, p.Blueprint, 0, p.level, yard, i == at, p.Stats));
            }
        }
        else if (tab == Tab.Mine)
        {
            int at = ShipShelf.IndexOf(yard);
            for (int i = 0; i < ShipShelf.All.Count; i++)
            {
                var s = ShipShelf.All[i];
                var fly = s.bp.Clone();
                int held = Progression.Sanitize(fly);
                cards.Add(Make(s.name, held > 0 ? held + " part(s) held back until you unlock them." : "Your own design.", fly, held,
                               LevelFor(s.bp), yard, i == at, new ShipStats(fly), s));
            }
        }
        else RefreshUpgrades();
        chosen = Mathf.Min(chosen, cards.Count - 1);
    }

    // The level that has every part of a design on sale.
    static int LevelFor(ShipBlueprint bp)
    {
        int level = 1;
        foreach (var kv in bp.Blocks)
            if (kv.Value.type != BlockType.Core) level = Mathf.Max(level, Progression.LevelOf(kv.Value.type, kv.Value.mk));
        return level;
    }

    static Card Make(string name, string line, ShipBlueprint bp, int held, int level, ShipBlueprint inYard,
                     bool current, ShipStats stats, ShipShelf.Saved whole = null)
    {
        int cost = Progression.CostOf(bp);
        var c = new Card { name = name, line = line, bp = bp, held = held, current = current,
                           code = whole != null ? whole.code : NetCodec.Encode(bp) };
        if (!pictures.TryGetValue(c.code, out c.picture) || c.picture == null)
            pictures[c.code] = c.picture = ShipPicture.Paint(whole != null ? whole.bp : bp);
        c.tag = "Lv " + level + "  ·  " + (cost > 0 ? cost + " cr" : "free");
        c.blocks = bp.Blocks.Count + " blocks";
        c.accel01 = stats.accel / 60f;
        c.turn01 = stats.turn / 90f;

        bool parts = true;
        foreach (var kv in bp.Blocks)
            if (kv.Value.type != BlockType.Core && !Progression.Unlocked(kv.Value.type, kv.Value.mk)) parts = false;
        int shortBy = cost - Progression.Credits - Progression.CostOf(inYard);
        c.usable = parts && shortBy <= 0;
        bool early = !parts && Progression.Level < level;
        c.status = current ? "IN YARD"
                 : early ? "LEVEL " + level
                 : !parts ? "MK III LOCKED" // the campaign hands it over in III-5
                 : shortBy > 0 ? shortBy + " cr SHORT" : "";
        c.why = early ? " needs level " + level + "."
              : !parts ? " needs Mk III parts, which the story hands over in Act III."
              : " costs " + shortBy + " cr more than you have, trade-in included.";
        return c;
    }

    // ── What the buttons do ──────────────────────────────────────────────────

    // True on the second click of the same button.
    static bool Sure(string what, string question)
    {
        if (ask == what) { ask = ""; return true; }
        Say(question);
        ask = what;
        return false;
    }

    public static bool Room(ShipBlueprint yard) => !ShipShelf.Full && yard.Blocks.Count <= ShipShelf.MostBlocks;
    public static bool Unsaved(ShipBlueprint yard) => yard.Blocks.Count > 1 && ShipPresets.IndexOf(yard) < 0 && ShipShelf.IndexOf(yard) < 0;

    static void Deny(string why) { SFX.Ui(SFX.Id.Deny, 0.8f); Say(why, true); }

    static void Load(GameManager gm, Card c)
    {
        if (c.current) { SFX.Ui(SFX.Id.Click); Close(); return; }
        if (!c.usable) { Deny(c.name + c.why); return; }
        var yard = gm.PlayerBlueprint;
        bool keep = Unsaved(yard);
        bool room = Room(yard);
        if (keep && !room && !Sure("LOAD", "No room on your shelf for the ship in the yard: it will be lost. Click LOAD again to swap."))
        { SFX.Ui(SFX.Id.Click); return; }

        var was = keep && room ? yard.Clone() : null;
        if (!gm.SwapDesign(c.bp)) { Refresh(gm); return; } // the wallet moved since the cards were made
        if (was != null) ShipShelf.Add("MY SHIP", was);
        SFX.Ui(SFX.Id.Warp, 0.5f, 1.3f);
        gm.BuilderToast(c.name + " loaded" + (c.held > 0 ? ", " + c.held + " part(s) held back until you unlock them" : "")
                        + (was != null ? ". Your last ship is in MY SHIPS" : ""));
        Close();
    }

    static void Put(GameManager gm, string name, ShipBlueprint bp, string done)
    {
        if (ShipShelf.Full) { Deny("Your shelf is full: " + ShipShelf.Most + " ships. Delete one first."); return; }
        if (!ShipShelf.Add(name, bp)) { Deny(bp.Blocks.Count < 2 ? "There is nothing to save yet." : "Too big to keep: " + ShipShelf.MostBlocks + " blocks at most."); return; }
        SFX.Ui(SFX.Id.Confirm, 0.7f);
        Go(gm, Tab.Mine);
        chosen = cards.Count - 1;
        page = int.MaxValue; // Draw brings it back to the last one
        Say(cards[chosen].name + done);
    }

    static void SaveYard(GameManager gm)
    {
        int at = ShipShelf.IndexOf(gm.PlayerBlueprint);
        if (at >= 0) { Deny("Already saved, as " + ShipShelf.All[at].name + "."); return; }
        Put(gm, "MY SHIP", gm.PlayerBlueprint, " saved. RENAME gives it a name of its own.");
    }

    static void PasteCode(GameManager gm)
    {
        var bp = NetCodec.Decode((Web.Paste() ?? "").Trim());
        if (bp == null) { Deny("That isn't a ship code. They begin with " + NetCodec.Prefix + " or " + NetCodec.BigPrefix); return; }
        bool given;
        ShipPresets.GiveLanding(bp, out given);
        int at = ShipShelf.IndexOf(bp);
        if (at >= 0) { Go(gm, Tab.Mine); chosen = at; Deny("You already have that one: " + ShipShelf.All[at].name + "."); return; }
        Put(gm, "PASTED SHIP", bp, given ? " added, with landing gear. Pick LOAD to fly it." : " added. Pick LOAD to fly it.");
    }

    static void StartNaming(GameManager gm)
    {
        SFX.Ui(SFX.Id.Click);
        Say("");
        // A phone's browser has no keyboard for the game, but it has one for a question.
        if (Web.Active && TouchControls.Enabled) { naming = Web.Paste("Name this ship:"); EndNaming(gm); }
        else naming = ShipShelf.All[chosen].name;
    }

    static void EndNaming(GameManager gm)
    {
        if (ShipShelf.Clean(naming).Length > 0)
        {
            ShipShelf.Rename(chosen, naming);
            SFX.Ui(SFX.Id.Confirm, 0.7f);
            Refresh(gm);
            Say("Now called " + ShipShelf.All[chosen].name + ".");
        }
        naming = null;
    }

    // ── The two upgrades ─────────────────────────────────────────────────────

    class Fitting
    {
        public string title, about, button;
        public string[] marks;
        public int have;
        public bool can;
    }
    static readonly Fitting shield = new Fitting { title = "BASIC SHIELD", marks = new string[Progression.MaxField],
        about = "Soaks a few hits, then comes back when you are left alone. Shield blocks go on top of it." };
    static readonly Fitting core = new Fitting { title = "SHIP CORE", marks = new string[Progression.MaxCore] };

    static void RefreshUpgrades()
    {
        int n = shield.have = Progression.FieldLevel, cost = Progression.FieldCost(n);
        for (int i = 0; i < shield.marks.Length; i++) shield.marks[i] = Roman(i + 1) + "   soaks " + Progression.FieldHits(i + 1) + " hits";
        shield.can = cost > 0 && Progression.Credits >= cost;
        shield.button = cost > 0 ? "BUY " + Roman(n + 1) + "  ·  " + cost + " cr" : "TOP MARK";

        core.about = "Hurries the basic shield back. Anchored (" + Keys.Name(Key.Anchor, "ANC") + "), it raises a dome that stops fire from outside, over you and anyone beside you.";
        n = core.have = Progression.CoreMark;
        cost = Progression.CoreCost(n);
        for (int i = 1; i <= core.marks.Length; i++)
            core.marks[i - 1] = Roman(i) + (i == 1 ? "   no dome" : "   " + Units.Distance(Progression.DomeRadius(i), false) + " dome, soaks " + Progression.DomeHits(i) +
                                            "  ·  shield back " + Mathf.RoundToInt((Progression.CorePace(i) - 1f) * 100f) + "% sooner");
        bool level = Progression.Level >= Progression.CoreLevel(n + 1);
        core.can = cost > 0 && level && Progression.Credits >= cost;
        core.button = cost == 0 ? "TOP MARK" : level ? "BUY " + Roman(n + 1) + "  ·  " + cost + " cr" : Roman(n + 1) + " AT LEVEL " + Progression.CoreLevel(n + 1);
    }

    static string Roman(int mark) => mark > 3 ? "Mk IV" : ShipBlueprint.MarkName(mark);

    static bool DrawFitting(Rect r, Fitting s)
    {
        HudSkin.DrawPanel(r);
        float x = r.x + 16f, w = r.width - 32f, y = r.y + 46f;
        GUI.Label(new Rect(x, r.y + 12f, w, 24f), s.title, sName);
        GUI.Label(new Rect(x, y, w, 60f), s.about, sLine);
        y += 64f;
        for (int i = 0; i < s.marks.Length; i++, y += 28f)
        {
            bool on = i < s.have;
            GUI.color = on ? HudSkin.Good : new Color(1f, 1f, 1f, 0.18f);
            GUI.DrawTexture(new Rect(x, y + 5f, 8f, 8f), Texture2D.whiteTexture);
            GUI.color = new Color(1f, 1f, 1f, on ? 1f : 0.6f);
            GUI.Label(new Rect(x + 18f, y, w - 18f, 20f), s.marks[i], sTag);
        }
        GUI.color = Color.white;
        GUI.enabled = s.can;
        bool hit = GUI.Button(new Rect(x, r.yMax - 52f, Mathf.Min(w, 230f), 38f), s.button, sSmallBtn);
        GUI.enabled = true;
        return hit;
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
        sSmallBtn = new GUIStyle(HudSkin.Button) { fontSize = 14 };
        sName.normal.textColor = Color.white;
        sTag.normal.textColor = HudSkin.Cyan;
        sLine.normal.textColor = new Color(0.8f, 0.9f, 1f, 0.9f);
        foreach (var s in new[] { sName, sTag, sLine, sStatus, sBlocks }) s.padding = new RectOffset(0, 0, 0, 0);
    }

    public static void Draw(float sw, float sh, GameManager gm)
    {
        BuildStyles();
        float w = Mathf.Min(sw - 20f, 1180f), h = Mathf.Min(sh - 20f, 700f);
        var panel = new Rect((sw - w) * 0.5f, (sh - h) * 0.5f, w, h);
        HudSkin.DrawPanel(panel);

        for (int i = 0; i < TabNames.Length; i++)
        {
            GUI.color = (int)tab == i ? Color.white : new Color(1f, 1f, 1f, 0.5f);
            if (GUI.Button(new Rect(panel.x + 10f + i * 128f, panel.y + 8f, 122f, 32f), TabNames[i], sSmallBtn) && (int)tab != i)
            { SFX.Ui(SFX.Id.Click); GUI.color = Color.white; Go(gm, (Tab)i); return; }
        }
        GUI.color = Color.white;
        GUI.Label(new Rect(panel.x + 404f, panel.y + 15f, 260f, 24f), wallet, HudSkin.Label);
        if (GUI.Button(new Rect(panel.xMax - 118f, panel.y + 8f, 108f, 32f), "CLOSE", sSmallBtn))
        { SFX.Ui(SFX.Id.Click); Close(); return; }

        var body = new Rect(panel.x + 10f, panel.y + 48f, w - 20f, h - 48f - 30f);
        if (tab == Tab.Upgrades)
        {
            float half = (body.width - 10f) * 0.5f, tall = Mathf.Min(body.height, 320f);
            bool a = DrawFitting(new Rect(body.x, body.y, half, tall), shield);
            bool b = DrawFitting(new Rect(body.x + half + 10f, body.y, half, tall), core);
            if (a) gm.FitShield();
            if (b) gm.FitCore();
            if (a || b) Refresh(gm);
        }
        else
        {
            var bar = new Rect(body.x, body.yMax - 40f, body.width, 36f);
            body.height -= 46f;
            DrawCards(body, panel, gm);
            if (Open) DrawActions(bar, gm);
        }

        sLine.normal.textColor = bad ? HudSkin.Warn : ask.Length > 0 ? HudSkin.Amber : HudSkin.Cyan;
        GUI.Label(new Rect(panel.x + 14f, panel.yMax - 26f, w - 28f, 20f), message, sLine);
        sLine.normal.textColor = new Color(0.8f, 0.9f, 1f, 0.9f);
    }

    static void DrawCards(Rect body, Rect panel, GameManager gm)
    {
        const float gap = 6f;
        int cols = body.width < 860f ? 3 : 4, rows = body.height < 420f ? 2 : 3, each = cols * rows;
        int pages = Mathf.Max(1, (cards.Count + each - 1) / each);
        page = Mathf.Clamp(page, 0, pages - 1);
        if (pages > 1)
        {
            if (GUI.Button(new Rect(panel.xMax - 236f, panel.y + 8f, 34f, 32f), "<", sSmallBtn)) { SFX.Ui(SFX.Id.Click); page = (page + pages - 1) % pages; }
            sStatus.normal.textColor = HudSkin.Cyan;
            GUI.Label(new Rect(panel.xMax - 200f, panel.y + 15f, 28f, 18f), Pages[page], sStatus);
            if (GUI.Button(new Rect(panel.xMax - 160f, panel.y + 8f, 34f, 32f), ">", sSmallBtn)) { SFX.Ui(SFX.Id.Click); page = (page + 1) % pages; }
        }
        float cw = (body.width - gap * (cols - 1)) / cols, ch = (body.height - gap * (rows - 1)) / rows;
        int clicked = -1;
        for (int i = page * each; i < cards.Count && i < (page + 1) * each; i++)
        {
            int k = i - page * each;
            if (DrawCard(new Rect(body.x + k % cols * (cw + gap), body.y + k / cols * (ch + gap), cw, ch), cards[i], i == chosen)) clicked = i;
        }
        if (clicked < 0 || naming != null) return;
        bool again = clicked == chosen && Time.unscaledTime - clickedAt < 0.4f; // twice in a row loads it
        clickedAt = Time.unscaledTime;
        chosen = clicked;
        if (again) { Load(gm, cards[clicked]); return; }
        SFX.Ui(SFX.Id.Click);
        var c = cards[clicked];
        Say(c.current ? c.name + " is in the yard." : c.usable ? c.name + ": " + c.line : c.name + c.why, !c.current && !c.usable);
    }
    static float clickedAt;
    static readonly string[] Pages = { "1", "2", "3", "4", "5", "6", "7", "8" }; // enough for a full shelf

    static void DrawActions(Rect bar, GameManager gm)
    {
        if (naming != null)
        {
            var e = Event.current;
            if (e.type == EventType.KeyDown && (e.keyCode == KeyCode.Return || e.keyCode == KeyCode.KeypadEnter)) { e.Use(); EndNaming(gm); return; }
            if (e.type == EventType.KeyDown && e.keyCode == KeyCode.Escape) { e.Use(); naming = null; return; }
            GUI.SetNextControlName("shipname");
            naming = GUI.TextField(new Rect(bar.x, bar.y, 260f, 36f), naming, ShipShelf.NameLength);
            GUI.FocusControl("shipname");
            if (GUI.Button(new Rect(bar.x + 268f, bar.y, 110f, 36f), "SAVE NAME", sSmallBtn)) EndNaming(gm);
            else if (GUI.Button(new Rect(bar.x + 384f, bar.y, 90f, 36f), "CANCEL", sSmallBtn)) { SFX.Ui(SFX.Id.Click); naming = null; }
            return;
        }
        // Saving and pasting on the left, whatever is chosen on the right.
        float w = Mathf.Min(140f, (bar.width - 36f) / 7f), x = bar.x;
        if (Btn(ref x, bar, w, "SAVE THIS SHIP")) { SaveYard(gm); return; }
        if (Btn(ref x, bar, w, "PASTE CODE")) { PasteCode(gm); return; }
        if (chosen < 0) return;
        var c = cards[chosen];
        int n = tab == Tab.Mine ? 5 : 2;
        x = bar.xMax - n * w - (n - 1) * 6f;
        if (tab == Tab.Mine)
        {
            if (Btn(ref x, bar, w, "RENAME")) { StartNaming(gm); return; }
            if (Btn(ref x, bar, w, "UPDATE"))
            {
                SFX.Ui(SFX.Id.Click);
                if (c.current) Say("The ship in the yard is " + c.name + " already.");
                else if (Sure("UPDATE", "Click UPDATE again to replace " + c.name + " with the ship in the yard."))
                {
                    if (!ShipShelf.Replace(chosen, gm.PlayerBlueprint)) { Deny(gm.PlayerBlueprint.Big ? "The shelf has no room for a ship that big. Delete another first." : "The ship in the yard can't be saved."); return; }
                    Refresh(gm);
                    Say(c.name + " updated.");
                }
                return;
            }
            if (Btn(ref x, bar, w, "DELETE"))
            {
                SFX.Ui(SFX.Id.Click);
                if (Sure("DELETE", "Click DELETE again to throw " + c.name + " away."))
                { ShipShelf.Remove(chosen); chosen = -1; Refresh(gm); Say(c.name + " deleted."); }
                return;
            }
        }
        if (Btn(ref x, bar, w, "COPY CODE"))
        {
            Web.Copy(c.code);
            SFX.Ui(SFX.Id.Confirm, 0.7f);
            Say(c.name + "'s ship code copied. Anyone can paste it into their shipyard.");
        }
        if (Btn(ref x, bar, w, c.current ? "IN YARD" : "LOAD")) Load(gm, c);
    }

    static bool Btn(ref float x, Rect bar, float w, string label)
    {
        var r = new Rect(x, bar.y, w, bar.height);
        x += w + 6f;
        return HudSkin.OneLineButton(r, label, sSmallBtn);
    }

    static bool DrawCard(Rect r, Card c, bool on)
    {
        bool hit = GUI.Button(r, GUIContent.none, HudSkin.Button);
        if (on)
        {
            GUI.color = HudSkin.Cyan;
            GUI.DrawTexture(new Rect(r.x, r.y, 3f, r.height), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(r.x, r.yMax - 3f, r.width, 3f), Texture2D.whiteTexture);
        }
        float dim = c.usable || c.current ? 1f : 0.4f;

        float pw = Mathf.Min(92f, r.width * 0.36f);
        GUI.color = new Color(1f, 1f, 1f, dim);
        GUI.DrawTexture(new Rect(r.x + 10f, r.y + 8f, pw, r.height - 16f), c.picture, ScaleMode.ScaleToFit);
        float x = r.x + pw + 18f, tw = r.xMax - 10f - x;
        GUI.color = new Color(1f, 1f, 1f, Mathf.Max(dim, 0.6f));
        GUI.Label(new Rect(x, r.y + 8f, tw, 20f), c.name, sName);
        GUI.Label(new Rect(x, r.y + 27f, tw, 18f), c.tag, sTag);
        GUI.color = new Color(1f, 1f, 1f, dim);
        GUI.Label(new Rect(x, r.y + 45f, tw, 34f), c.line, sLine);
        Gauge(new Rect(x, r.yMax - 45f, tw, 11f), "ACCEL", c.accel01, dim);
        Gauge(new Rect(x, r.yMax - 33f, tw, 11f), "TURN", c.turn01, dim);
        GUI.color = Color.white;
        sStatus.normal.textColor = c.current ? HudSkin.Good : HudSkin.Warn;
        if (tw > 58f + c.status.Length * 9f) GUI.Label(new Rect(x, r.yMax - 24f, tw, 16f), c.blocks, sBlocks);
        GUI.Label(new Rect(x, r.yMax - 24f, tw, 16f), c.status, sStatus);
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
}
