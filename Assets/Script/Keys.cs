using System.Collections.Generic;
using UnityEngine;

// What each key does, and the screen that changes it (Settings, KEYS). Every
// action has a key and a spare; code asks for the action, never for the key, and
// prompts take the key's name from here so they always tell the truth.
public enum Key
{
    Ahead, Back, Left, Right,
    RollLeft, RollRight, Boost, Brake, Turbo, Anchor, Blink, Flip,
    Fire, Charge, Missile, Flares, AutoAim, Armor, Laser, Web, Tether, Pulse,
    View, Land, Landing, Hail,
    Run, Jump, Stun, Use, Bike, Call,
    Map, Help, Yes, No, DropJob,
    // The shipyard's own.
    Bag, Mark, TurnBlock, TipBlock, Mirror, Brush, Pick, Undo, Redo, Look, Whole, Balance, CopyShip, PasteShip, Launch
}

public static class Keys
{
    public const int Flying = 1, Walking = 2, Always = 3, Yard = 4, Everywhere = 7; // where an action counts
    const string Saved = "keys";

    class Bind
    {
        public string says;
        public int when;
        public KeyCode key, spare, key0, spare0;
        public Bind(string s, int w, KeyCode k, KeyCode alt = KeyCode.None) { says = s; when = w; key = key0 = k; spare = spare0 = alt; }
    }

    // In the order of Key.
    static readonly Bind[] all =
    {
        new Bind("Faster / forward", Everywhere, KeyCode.W, KeyCode.UpArrow), new Bind("Slower / back", Everywhere, KeyCode.S, KeyCode.DownArrow),
        new Bind("Turn / step left", Everywhere, KeyCode.A, KeyCode.LeftArrow), new Bind("Turn / step right", Everywhere, KeyCode.D, KeyCode.RightArrow),
        new Bind("Roll left", Flying, KeyCode.Q), new Bind("Roll right", Flying, KeyCode.E),
        new Bind("Boost", Flying, KeyCode.LeftShift), new Bind("Brake", Flying, KeyCode.X),
        new Bind("Turbo", Flying, KeyCode.T), new Bind("Anchor", Flying, KeyCode.G),
        new Bind("Blink jump", Flying, KeyCode.C), new Bind("Flip round", Flying, KeyCode.Z),
        new Bind("Fire", Flying, KeyCode.Space, KeyCode.Mouse0), new Bind("Charged shot", Flying, KeyCode.V, KeyCode.Mouse1),
        new Bind("Missile", Flying, KeyCode.R, KeyCode.Mouse2), new Bind("Flares", Flying, KeyCode.B),
        new Bind("Auto-aim on / off", Flying, KeyCode.K), new Bind("Armor mode", Flying, KeyCode.F),
        new Bind("Laser", Flying, KeyCode.Alpha1), new Bind("Web", Flying, KeyCode.Alpha2),
        new Bind("Tether", Flying, KeyCode.Alpha3), new Bind("Pulse", Flying, KeyCode.Alpha4),
        new Bind("Change view", Flying, KeyCode.P), new Bind("Land, step out", Flying, KeyCode.L),
        new Bind("Landing gear", Flying, KeyCode.U),
        new Bind("Hail", Flying, KeyCode.Tab),
        new Bind("Run", Walking, KeyCode.LeftShift), new Bind("Jump, jetpack", Walking, KeyCode.Space),
        new Bind("Stunner", Walking, KeyCode.Mouse0), new Bind("Talk, board, refit", Walking, KeyCode.E),
        new Bind("Speeder bike", Walking, KeyCode.F), new Bind("Call the ship", Walking, KeyCode.R),
        new Bind("Map", Always, KeyCode.M), new Bind("Show controls", Everywhere, KeyCode.H),
        new Bind("Answer yes", Always, KeyCode.Y), new Bind("Answer no", Always, KeyCode.N),
        new Bind("Drop a job or race", Always, KeyCode.J),
        new Bind("All parts", Yard, KeyCode.E), new Bind("Next mark", Yard, KeyCode.Tab),
        new Bind("Turn the block", Yard, KeyCode.R), new Bind("Tip it over", Yard, KeyCode.T),
        new Bind("Mirror on / off", Yard, KeyCode.M), new Bind("Build, paint, swap", Yard, KeyCode.B),
        new Bind("Pick up a block", Yard, KeyCode.Q), new Bind("Undo", Yard, KeyCode.Z),
        new Bind("Do it again", Yard, KeyCode.Y), new Bind("Look at this block", Yard, KeyCode.F),
        new Bind("Whole ship in view", Yard, KeyCode.Alpha0, KeyCode.Home), new Bind("Balance, heading", Yard, KeyCode.G),
        new Bind("Copy ship code", Yard, KeyCode.C), new Bind("Paste ship code", Yard, KeyCode.V),
        new Bind("Launch", Yard, KeyCode.Return, KeyCode.KeypadEnter),
    };
    public static int Count => all.Length;

    // Changes with every edit, so whoever keeps a finished string knows it is old.
    public static int Version { get; private set; }
    static bool loaded;

    static Bind Of(Key a)
    {
        if (!loaded) { loaded = true; Read(PlayerPrefs.GetString(Saved, "")); }
        return all[(int)a];
    }

    public static bool Down(Key a) { var b = Of(a); return Input.GetKeyDown(b.key) || Input.GetKeyDown(b.spare); }
    public static bool Held(Key a) { var b = Of(a); return Input.GetKey(b.key) || Input.GetKey(b.spare); }

    // A key that isn't an action's (the yard's slots, a garage's list): it does that
    // unless the pilot has given it another job there.
    public static bool Fixed(KeyCode k, int where)
    {
        if (!Input.GetKeyDown(k)) return false;
        Of(0); // so what was saved has been read
        foreach (var b in all) if ((b.when & where) != 0 && (b.key == k || b.spare == k)) return false;
        return true;
    }

    static float along, across;
    public static float Along => Axis(ref along, Key.Back, Key.Ahead, "Vertical");
    public static float Across => Axis(ref across, Key.Left, Key.Right, "Horizontal");

    // Unity's own axis while the keys are the usual ones (a gamepad works through
    // it too); the same feel by hand when they are not.
    static float Axis(ref float now, Key less, Key more, string usual)
    {
        if (Usual(Of(less)) && Usual(Of(more))) return Input.GetAxis(usual);
        float want = (Held(more) ? 1f : 0f) - (Held(less) ? 1f : 0f);
        if (want * now < 0f) now = 0f;
        return now = Mathf.MoveTowards(now, want, Time.unscaledDeltaTime * 3f);
    }

    static bool Usual(Bind b) => b.key == b.key0 && b.spare == b.spare0;

    // ── Names, for prompts ───────────────────────────────────────────────────

    public static string Name(Key a) { var b = Of(a); return Name(b.key != KeyCode.None ? b.key : b.spare); }

    // What to press: the key, or on a phone the button that does it.
    public static string Name(Key a, string button) => TouchControls.Enabled ? button : Name(a);

    public static string Name(KeyCode k)
    {
        if (k >= KeyCode.Alpha0 && k <= KeyCode.Alpha9) return ((int)(k - KeyCode.Alpha0)).ToString();
        if (k >= KeyCode.Keypad0 && k <= KeyCode.Keypad9) return "Num " + (int)(k - KeyCode.Keypad0);
        if (k > KeyCode.Keypad9 && k < KeyCode.KeypadEnter) return "Num " + "./*-+"[k - KeyCode.KeypadPeriod];
        switch (k)
        {
            case KeyCode.None: return "—";
            case KeyCode.Mouse0: return "LMB";
            case KeyCode.Mouse1: return "RMB";
            case KeyCode.Mouse2: return "MMB";
            case KeyCode.LeftShift: return "Shift";
            case KeyCode.RightShift: return "R Shift";
            case KeyCode.LeftAlt: return "Alt";
            case KeyCode.RightAlt: return "R Alt";
            case KeyCode.LeftControl: return "Ctrl";
            case KeyCode.RightControl: return "R Ctrl";
            case KeyCode.LeftCommand: return "Cmd";
            case KeyCode.RightCommand: return "R Cmd";
            case KeyCode.UpArrow: return "Up";
            case KeyCode.DownArrow: return "Down";
            case KeyCode.LeftArrow: return "Left";
            case KeyCode.RightArrow: return "Right";
            case KeyCode.Return: return "Enter";
            case KeyCode.CapsLock: return "Caps";
            case KeyCode.Backspace: return "Bksp";
            case KeyCode.KeypadEnter: return "Num Ent";
            case KeyCode.PageUp: return "PgUp";
            case KeyCode.PageDown: return "PgDn";
            case KeyCode.BackQuote: return "`";
            case KeyCode.Minus: return "-";
            case KeyCode.Equals: return "=";
            case KeyCode.LeftBracket: return "[";
            case KeyCode.RightBracket: return "]";
            case KeyCode.Backslash: return "\\";
            case KeyCode.Semicolon: return ";";
            case KeyCode.Quote: return "'";
            case KeyCode.Comma: return ",";
            case KeyCode.Period: return ".";
            case KeyCode.Slash: return "/";
            default: return k.ToString();
        }
    }

    // "E  —  BOARD YOUR SHIP", made once and kept: OnGUI asks twice a frame. A phone
    // has no keys, so there it is only what happens.
    static readonly Dictionary<string, string> prompts = new Dictionary<string, string>();
    public static string Prompt(Key a, string what, string gap = "  —  ")
    {
        string s;
        if (!prompts.TryGetValue(what, out s))
        {
            if (prompts.Count > 200) prompts.Clear();
            prompts[what] = s = TouchControls.Enabled ? what : Name(a).ToUpper() + gap + what;
        }
        return s;
    }

    // ── Changing them ────────────────────────────────────────────────────────

    // Esc is always the way out, and Ctrl or Cmd with a letter belongs to the browser.
    public static bool Allowed(KeyCode k) => k > KeyCode.None && k != KeyCode.Escape && k < KeyCode.Mouse6 &&
        k != KeyCode.LeftControl && k != KeyCode.RightControl && k != KeyCode.LeftCommand && k != KeyCode.RightCommand &&
        k != KeyCode.LeftWindows && k != KeyCode.RightWindows && !(k >= KeyCode.F1 && k <= KeyCode.F15);

    // Whatever had that key gets the old one back, so nothing is left doubled up.
    public static void Set(Key a, bool spare, KeyCode k) { Put(a, spare, k); Changed(); }

    public static void Put(Key a, bool spare, KeyCode k)
    {
        var b = Of(a);
        KeyCode old = spare ? b.spare : b.key;
        if (old == k) return;
        if (k != KeyCode.None)
            foreach (var o in all)
            {
                if ((o.when & b.when) == 0) continue;
                if (o.key == k) o.key = o == b || !Taken(old, o, b) ? old : KeyCode.None;
                if (o.spare == k) o.spare = o == b || !Taken(old, o, b) ? old : KeyCode.None;
            }
        if (spare) b.spare = k; else b.key = k;
    }

    static bool Taken(KeyCode k, Bind by, Bind giving)
    {
        foreach (var o in all)
            if (o != by && o != giving && (o.when & by.when) != 0 && k != KeyCode.None && (o.key == k || o.spare == k)) return true;
        return false;
    }

    public static void Reset()
    {
        foreach (var b in all) { b.key = b.key0; b.spare = b.spare0; }
        Changed();
    }

    static void Changed()
    {
        Version++;
        prompts.Clear();
        PlayerPrefs.SetString(Saved, Write());
    }

    // Only what differs from the usual, by name: "Web:Alpha5:None;Map:Tab:None".
    public static string Write()
    {
        var parts = new List<string>();
        for (int i = 0; i < all.Length; i++) if (!Usual(all[i])) parts.Add((Key)i + ":" + all[i].key + ":" + all[i].spare);
        return string.Join(";", parts.ToArray());
    }

    public static void Read(string text)
    {
        loaded = true;
        foreach (var b in all) { b.key = b.key0; b.spare = b.spare0; }
        foreach (string one in text.Split(';'))
        {
            var f = one.Split(':');
            Key a;
            KeyCode k, s;
            if (f.Length != 3 || !System.Enum.TryParse(f[0], out a) || (int)a < 0 || (int)a >= all.Length || !System.Enum.TryParse(f[1], out k) || !System.Enum.TryParse(f[2], out s)) continue;
            // Put, not just set: an action added since may have one of these keys as its usual one.
            if (k == KeyCode.None || Allowed(k)) Put(a, false, k);
            if (s == KeyCode.None || Allowed(s)) Put(a, true, s);
        }
        Version++;
        prompts.Clear();
    }

    // Two actions that can both be asked for at once on one key.
    public static bool Clash(out string who)
    {
        who = "";
        for (int i = 0; i < all.Length; i++)
            for (int j = i + 1; j < all.Length; j++)
            {
                Bind a = all[i], b = all[j];
                if ((a.when & b.when) == 0) continue;
                if (a.key != KeyCode.None && (a.key == b.key || a.key == b.spare) || a.spare != KeyCode.None && (a.spare == b.key || a.spare == b.spare))
                { who = (Key)i + " and " + (Key)j; return true; }
            }
        return false;
    }

    // ── The screen ───────────────────────────────────────────────────────────

    public static bool Open;
    static KeyCode pressed;     // the mouse button just bound: letting go of it is not a click
    static bool yardPage;       // the screen has two pages
    static bool over;           // the pointer is on the slot being asked for
    static int asking = -1; // the action being given a key; times two, plus one for the spare
    public static bool Listening => Open && asking >= 0;

    // GameManager.Update, before anything else reads the keyboard.
    public static void Listen()
    {
        if (Input.GetKeyDown(KeyCode.Escape)) { asking = -1; return; }
        for (KeyCode k = KeyCode.Backspace; k < KeyCode.Mouse6; k++)
        {
            if (!Input.GetKeyDown(k)) continue;
            if (k == KeyCode.Mouse0 && !over) { asking = -1; return; } // clicked away: never mind
            if (!Allowed(k)) { SFX.Ui(SFX.Id.Deny, 0.6f); return; }
            Set((Key)(asking / 2), asking % 2 == 1, k);
            asking = -1;
            pressed = k;
            SFX.Ui(SFX.Id.Confirm, 0.6f);
            return;
        }
    }

    public static void Close() { Open = false; asking = -1; PlayerPrefs.Save(); }

    public static void Draw(float sw, float sh, System.Action<Rect> panel, GUIStyle title, GUIStyle small)
    {
        const float wide = 990f, tall = 561f, col = 318f, row = 31f;
        const int each = 13;
        Of(Key.Map); // loaded
        if (pressed != KeyCode.None && !Input.GetKey(pressed) && !Input.GetKeyUp(pressed)) pressed = KeyCode.None;
        float x0 = sw / 2f - wide / 2f, y0 = Mathf.Max(4f, sh / 2f - tall / 2f);
        panel(new Rect(x0, y0, wide, tall));
        GUI.Label(new Rect(x0, y0 + 4f, wide, 50f), "KEYS", title);
        int first = yardPage ? (int)Key.Bag : 0, last = yardPage ? all.Length : (int)Key.Bag;
        for (int i = first; i < last; i++)
        {
            float x = x0 + 24f + (i - first) / each * col, y = y0 + 58f + (i - first) % each * row;
            var b = all[i];
            GUI.Label(new Rect(x, y + 1f, 150f, 26f), b.says, small);
            Slot(new Rect(x + 148f, y, 74f, 26f), b.key, i * 2);
            Slot(new Rect(x + 226f, y, 74f, 26f), b.spare, i * 2 + 1);
        }
        float by = y0 + tall - 88f;
        HudSkin.Label.normal.textColor = Listening ? HudSkin.Amber : HudSkin.Dim;
        GUI.Label(new Rect(x0 + 24f, by, wide - 48f, 24f), Listening ? "Press a key or a mouse button. Esc keeps the old one."
            : "Click a key to change it. The second one is a spare. If another action has that key, the two swap.", HudSkin.Label);
        HudSkin.Label.normal.textColor = HudSkin.Dim;
        GUI.enabled = !Listening;
        if (GUI.Button(new Rect(x0 + 24f, by + 32f, 170f, 40f), "BACK")) { SFX.Ui(SFX.Id.Click); Close(); }
        if (GUI.Button(new Rect(x0 + wide / 2f - 150f, by + 32f, 300f, 40f), yardPage ? "FLYING AND WALKING" : "SHIPYARD KEYS")) { SFX.Ui(SFX.Id.Click); yardPage = !yardPage; }
        if (GUI.Button(new Rect(x0 + wide - 254f, by + 32f, 230f, 40f), "USUAL KEYS")) { SFX.Ui(SFX.Id.Click); Reset(); }
        GUI.enabled = true;
    }

    static GUIStyle cap;

    static void Slot(Rect r, KeyCode k, int id)
    {
        if (cap == null) cap = new GUIStyle(GUI.skin.button) { fontSize = 14, padding = new RectOffset(2, 2, 2, 2) };
        bool me = asking == id;
        if (me && Event.current.type == EventType.Repaint) over = r.Contains(Event.current.mousePosition);
        GUI.enabled = me || !Listening;
        if (HudSkin.OneLineButton(r, me ? "…" : Name(k), cap) && !me && pressed == KeyCode.None) { SFX.Ui(SFX.Id.Click, 0.6f); asking = id; }
        GUI.enabled = true;
    }
}
