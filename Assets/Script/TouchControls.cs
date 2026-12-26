using System.Collections.Generic;
using UnityEngine;

// Mobile control layer (Android/iOS): a virtual steering stick on the left,
// a throttle rail on the right edge, and action buttons — read straight from
// Input.touches because IMGUI only sees one finger. Inert on desktop: every
// entry point early-outs unless the platform is actually mobile.
//
// Coordinates: touch space is y-UP from the bottom-left; IMGUI is y-DOWN from
// the top-left. Zones live in touch space; Draw() converts.
public static class TouchControls
{
    public static bool Enabled => Application.isMobilePlatform;
    public static bool Upright => Enabled && Screen.height > Screen.width; // too narrow for any of the screens

    public static Vector2 Steer;      // -1..1, x = yaw, y = pitch (up = nose up)
    public static float Throttle;     // -1..1 while a finger rides the rail
    public static bool FireHeld, TurboHeld;

    public static bool ChargeHeld;    // Gun Mk III alt-fire

    // One-frame taps; the consumer resets them.
    public static bool AnchorTap, ArmorTap, MapTap;
    public static bool AimTap;            // auto-aim on and off
    public static bool FlareTap, MissileTap;
    public static bool BlinkTap, FlipTap; // Mk III manoeuvres
    public static bool DodgeTap;          // to the side the stick leans
    public static bool LandingTap;        // legs down and up, over a world

    // The tools (Gear), shown only when fitted; the laser wants holding.
    public static readonly bool[] GearTap = new bool[Gear.Kinds], GearHeld = new bool[Gear.Kinds];
    static readonly string[] gearShort = { "LSR", "WEB", "TTH", "PLS" };
    static bool Fitted(int i) { var gm = GameManager.Instance; return gm != null && gm.Foot == null && gm.PlayerShip != null && gm.PlayerShip.Gear != null && gm.PlayerShip.Gear.Has(i); }
    static Rect GearBtn(int i) => Btn(i, 0.71f);

    static int steerId = -1, railId = -1;
    static List<int> down = new List<int>(), was = new List<int>(); // fingers on the glass, this frame and last
    static Vector2 steerOrigin;

    static float S => Mathf.Min(Screen.width, Screen.height);

    // Zones (touch space, y up).
    static Rect SteerZone   => new Rect(0f, 0f, Screen.width * 0.42f, Screen.height * 0.78f);
    static Rect ThrottleRail => new Rect(Screen.width - S * 0.14f, Screen.height * 0.16f,
                                         S * 0.14f, Screen.height * 0.6f);
    static Rect FireBtn   => new Rect(Screen.width - S * 0.42f, S * 0.05f, S * 0.24f, S * 0.24f);
    static Rect TurboBtn  => Btn(0);
    static Rect AnchorBtn => Btn(1);
    static Rect ArmorBtn  => Btn(2);
    static Rect MapBtn    => Btn(3);
    // Four across, all of them clear of the throttle rail.
    static Rect Btn(int i, float y = 0.32f) => new Rect(Screen.width - S * (0.59f - 0.115f * i), S * y, S * 0.1f, S * 0.1f);
    // Second row: the Mk III abilities. Only four buttons fit across the
    // first row, so the new hardware gets its own shelf above it.
    static Rect BlinkBtn  => Btn2(0);
    static Rect FlipBtn   => Btn2(1);
    static Rect ChargeBtn => Btn2(2);
    static Rect AimBtn    => Btn2(3);
    // Third: what you reach for when something is chasing you.
    static Rect FlareBtn   => Btn3(0);
    static Rect MissileBtn => Btn3(1);
    static Rect DodgeBtn   => Btn3(2);
    static Rect LegsBtn    => Btn3(3);
    static bool Legs { get { var gm = GameManager.Instance; return gm != null && gm.Surface != null && gm.Foot == null; } }
    static Rect Btn3(int i) => Btn(i, 0.58f);
    static Rect Btn2(int i) => Btn(i, 0.45f);

    static string flares = "FLR", missiles = "MSL"; // with how many are left
    public static void Stock(string flr, string msl) { flares = flr; missiles = msl; }

    // Where a panel this wide sits: the middle, or on a small phone just left of the buttons.
    public static float Beside(float sw, float wide)
    {
        float mid = (sw - wide) * 0.5f;
        return Enabled ? Mathf.Max(8f, Mathf.Min(mid, sw * (1f - 0.61f * S / Screen.width) - wide)) : mid;
    }

    // Taps meant for a map, a menu or the pilot's legs mustn't reach the ship later.
    public static void ClearTaps()
    {
        AnchorTap = ArmorTap = AimTap = FlareTap = MissileTap = BlinkTap = FlipTap = DodgeTap = LandingTap = false;
    }

    // Called once per frame (GameManager.Update) before controllers read input.
    public static void Poll()
    {
        if (!Enabled) return;

        for (int g = 0; g < Gear.Kinds; g++) GearTap[g] = GearHeld[g] = false;
        bool fire = false, turbo = false, rail = false, charge = false;
        var last = was; was = down; down = last; down.Clear();
        for (int i = 0; i < Input.touchCount; i++)
        {
            Touch t = Input.GetTouch(i);
            Vector2 p = t.position;
            // A browser can call one finger new for two frames running, which
            // dropped the anchor and weighed it again.
            bool began = t.phase == TouchPhase.Began && !was.Contains(t.fingerId);
            if (t.phase != TouchPhase.Ended && t.phase != TouchPhase.Canceled) down.Add(t.fingerId);

            if (began)
            {
                if (steerId < 0 && SteerZone.Contains(p)) { steerId = t.fingerId; steerOrigin = p; }
                else if (ThrottleRail.Contains(p)) railId = t.fingerId;
                else if (AnchorBtn.Contains(p)) AnchorTap = true;
                else if (ArmorBtn.Contains(p))  ArmorTap = true;
                else if (MapBtn.Contains(p))    MapTap = true;
                else if (BlinkBtn.Contains(p))  BlinkTap = true;
                else if (FlipBtn.Contains(p))   FlipTap = true;
                else if (AimBtn.Contains(p))    AimTap = true;
                else if (FlareBtn.Contains(p))  FlareTap = true;
                else if (DodgeBtn.Contains(p)) DodgeTap = true;
                else if (LegsBtn.Contains(p) && Legs) LandingTap = true;
                else if (MissileBtn.Contains(p)) MissileTap = true;
            }

            if (t.fingerId == steerId)
            {
                if (t.phase == TouchPhase.Ended || t.phase == TouchPhase.Canceled)
                { steerId = -1; Steer = Vector2.zero; }
                else
                    Steer = Vector2.ClampMagnitude((p - steerOrigin) / (S * 0.13f), 1f);
            }

            for (int g = 0; g < Gear.Kinds; g++)
                if (GearBtn(g).Contains(p) && Fitted(g)) { GearHeld[g] = true; GearTap[g] |= began; }
            if (FireBtn.Contains(p)) fire = true;
            if (TurboBtn.Contains(p)) turbo = true;
            if (ChargeBtn.Contains(p)) charge = true;
            if (t.fingerId == railId && (t.phase == TouchPhase.Ended || t.phase == TouchPhase.Canceled)) railId = -1;
            if (t.fingerId == railId)
            {
                rail = true;
                Throttle = Mathf.Clamp((p.y - ThrottleRail.center.y) / (ThrottleRail.height * 0.45f), -1f, 1f);
            }
        }
        FireHeld = fire;
        TurboHeld = turbo;
        ChargeHeld = charge;
        if (!rail) Throttle = 0f;
        if (Input.touchCount == 0)
        {
            steerId = railId = -1;
            Steer = Vector2.zero;
            ChargeHeld = false;
        }
    }

    // ── Overlay rendering (inside GameManager.OnGUI, GUI.matrix already scaled) ──

    public static void Draw(float uiScale, bool flight)
    {
        if (!Enabled) return;
        Color faint = new Color(0.45f, 0.95f, 1f, 0.35f);
        Color line  = new Color(0.45f, 0.95f, 1f, 0.8f);

        if (flight)
        {
            bool foot = GameManager.Instance != null && GameManager.Instance.Foot != null;
            // Steering stick: base ring at the anchor, knob at the deflection.
            if (steerId >= 0)
            {
                Vector2 c = ToGui(steerOrigin, uiScale);
                float r = S * 0.13f / uiScale;
                Box(new Rect(c.x - r, c.y - r, r * 2f, r * 2f), faint);
                Vector2 k = ToGui(steerOrigin + Steer * S * 0.13f, uiScale);
                Box(new Rect(k.x - 14f, k.y - 14f, 28f, 28f), line);
            }

            DrawZone(ThrottleRail, uiScale, faint, foot ? "WALK" : "THR");
            DrawZone(FireBtn, uiScale, FireHeld ? line : faint, foot ? "JET" : "FIRE");
            DrawZone(TurboBtn, uiScale, TurboHeld ? line : faint, foot ? "RUN" : "TRB");
            DrawZone(MapBtn, uiScale, faint, "MAP");
            if (foot) DrawZone(ChargeBtn, uiScale, ChargeHeld ? line : faint, "STUN");
            else
            {
                DrawZone(AnchorBtn, uiScale, faint, "ANC");
                DrawZone(ArmorBtn, uiScale, faint, "ARM");
                DrawZone(BlinkBtn, uiScale, faint, "BLNK");
                DrawZone(FlipBtn, uiScale, faint, "FLIP");
                DrawZone(FlareBtn, uiScale, faint, flares);
                DrawZone(MissileBtn, uiScale, faint, missiles);
                DrawZone(DodgeBtn, uiScale, faint, "SIDE");
                if (Legs) DrawZone(LegsBtn, uiScale, GameManager.Instance.PlayerShip != null && GameManager.Instance.PlayerShip.LandingOn ? line : faint, "LEGS");
                DrawZone(AimBtn, uiScale, GameSettings.AutoAim ? line : faint, "AIM");
                DrawZone(ChargeBtn, uiScale, ChargeHeld ? line : faint, "CHG");
                for (int g = 0; g < Gear.Kinds; g++) if (Fitted(g)) DrawZone(GearBtn(g), uiScale, GearHeld[g] ? line : faint, gearShort[g]);
            }

            // Throttle position marker.
            Vector2 railC = ToGui(ThrottleRail.center, uiScale);
            float half = ThrottleRail.height * 0.45f / uiScale;
            Box(new Rect(railC.x - ThrottleRail.width * 0.5f / uiScale,
                         railC.y - Throttle * half - 3f,
                         ThrottleRail.width / uiScale, 6f), line);
        }
    }

    static GUIStyle st;
    static void DrawZone(Rect touchRect, float uiScale, Color c, string label)
    {
        Rect r = ToGuiRect(touchRect, uiScale);
        GUI.color = new Color(0.01f, 0.05f, 0.09f, 0.3f); // or it can't be read against a bright world
        GUI.DrawTexture(r, Texture2D.whiteTexture);
        Box(r, c);
        if (st == null) st = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = 13 };
        st.normal.textColor = new Color(c.r, c.g, c.b, Mathf.Min(1f, c.a + 0.5f));
        GUI.Label(r, label, st);
    }

    static void Box(Rect r, Color c)
    {
        GUI.color = c;
        GUI.DrawTexture(new Rect(r.x, r.y, r.width, 2f), Texture2D.whiteTexture);
        GUI.DrawTexture(new Rect(r.x, r.yMax - 2f, r.width, 2f), Texture2D.whiteTexture);
        GUI.DrawTexture(new Rect(r.x, r.y, 2f, r.height), Texture2D.whiteTexture);
        GUI.DrawTexture(new Rect(r.xMax - 2f, r.y, 2f, r.height), Texture2D.whiteTexture);
        GUI.color = Color.white;
    }

    static Vector2 ToGui(Vector2 touchPos, float uiScale)
        => new Vector2(touchPos.x / uiScale, (Screen.height - touchPos.y) / uiScale);

    static Rect ToGuiRect(Rect t, float uiScale)
        => new Rect(t.x / uiScale, (Screen.height - t.yMax) / uiScale,
                    t.width / uiScale, t.height / uiScale);
}
