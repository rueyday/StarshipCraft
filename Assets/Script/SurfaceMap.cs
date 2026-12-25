using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// The planet map (M inside a world): the whole loop as one drawn chart, north
// up, that you can drag and zoom for ever because the world has no edge.
// Space keeps the 3D system map in GameManager.
//
// The chart is a pyramid of square tiles, like any street map: level 0 would be
// the whole loop, each level after it cuts the last in four. Level Base is baked
// once, kept, and always drawn underneath; finer tiles are baked for whatever is
// on screen and the least recently seen are dropped. Everything that makes the
// ground worth looking at (streets, rails, woods, contours) is drawn INTO the
// tiles, so a frame of map is a few dozen textures and the lettering. Baking is
// sliced over frames (Update, Bake): a browser has one thread.
//
// Lives on the SurfaceWorld's own object, so it goes when the world goes.
//
// Coordinates: "metres" are canonical (x east, y = world z north, from the
// surface centre). Everything on screen goes through Spot(), which picks the
// copy of the loop nearest the middle of the map. GUI y runs down, z runs up.
public class SurfaceMap : MonoBehaviour
{
    const int T = 256;             // texels along a tile, a one-texel border included
    const int N = T - 2;           // what it shows
    const int Base = 2, Finest = 7;
    const float MinView = 900f;    // metres from the top of the screen to the bottom

    SurfaceWorld world;
    float loop;

    // ── View ─────────────────────────────────────────────────────────────────
    Vector2 middle;                // metres at the centre of the screen
    float view, wantView;          // metres tall, and where the zoom is heading
    Vector2 zoomAt;                // the screen point that stays put meanwhile
    bool follow = true, pressed, dragging, pinching, framed;
    Vector2 lastPointer, pressAt;
    float lastPinch, sw = 1280f, sh = 800f, scale = 1f;
    Rect titleBox, closeBtn, homeBtn, inBtn, outBtn, keyBtn, pinBtn, scaleBox, legendBox, tabBox;
    int legend = -1;               // -1: whatever suits the screen

    // ── What is on it ────────────────────────────────────────────────────────
    class Item
    {
        public Vector2 at, size;
        public string name;        // null: just a mark
        public Texture2D glyph;
        public float px;
        public Color col;
        public GUIStyle style;
        // Metres per GUI unit: how far out the mark and its name are still worth
        // the room, and how close in the drawn streets say it better.
        public float markTo = 99f, nameTo = 99f, markFrom;
        public Vector2 spot;       // this frame
        public bool drawn;
    }
    readonly List<Item> items = new List<Item>();
    int itemKey = -1;
    readonly Rect[] taken = new Rect[512];
    int takenCount;

    string about = "", title, subtitle, readout = "", readout2 = "", scaleText = "", contourText = "", lastTally;
    float textT, scaleMetres;
    bool hasGoal;
    Vector2 goal;
    float heading;

    static readonly Color TownCol = new Color(1f, 0.85f, 0.55f), GoalCol = new Color(0.4f, 1f, 0.7f),
        FoeCol = new Color(1f, 0.3f, 0.25f), FriendCol = new Color(0.35f, 1f, 0.55f), MarkCol = new Color(0.86f, 0.94f, 1f),
        SiteCol = new Color(1f, 0.62f, 0.4f), RegionCol = new Color(0.8f, 0.93f, 1f), RailCol = new Color(0.8f, 0.86f, 1f),
        PinCol = new Color(1f, 0.42f, 0.85f), UnknownCol = new Color(0.68f, 0.76f, 0.82f, 0.85f);

    // The map of this world, made the first time it is asked for.
    public static SurfaceMap For(SurfaceWorld w, PlanetDef def)
    {
        if (shown != null && shown.world == w) return shown;
        shown = w.gameObject.AddComponent<SurfaceMap>();
        shown.world = w;
        shown.loop = w.Loop;
        shown.wantView = shown.view = w.Loop;
        shown.title = def.name.ToUpper();
        shown.subtitle = shown.about = Sky(def.weather) + "  ·  " + Units.Distance(w.Loop, false) + " around";
        shown.Recentre(true);
        return shown;
    }
    static SurfaceMap shown;

    static string Sky(WeatherKind k)
    {
        switch (k)
        {
            case WeatherKind.Dust:   return "Dust storms";
            case WeatherKind.Cloud:  return "Broken cloud";
            case WeatherKind.Snow:   return "Snow";
            case WeatherKind.Ember:  return "Ashfall";
            case WeatherKind.Aurora: return "Aurora";
            default:                 return "Still air";
        }
    }

    // Back over the ship, and stay there until the map is dragged away.
    public void Recentre(bool snap)
    {
        follow = true;
        pressed = dragging = pinching = false;
        if (snap) { middle = Player(); wantView = view; }
        textT = 0f;
    }

    Vector2 Player()
    {
        var gm = GameManager.Instance;
        return gm != null && gm.Focus != null ? Metres(gm.Focus.position) : Vector2.zero;
    }

    // ── The pilot's own mark ─────────────────────────────────────────────────

    bool pinned;
    Vector2 pin;
    string pinName;
    GameObject beam;
    const float PinReached = 110f;
    const string Unnamed = "WAYPOINT";

    // Where the pilot has asked to go on this world: the copy nearest them, on
    // the ground. `name` is what was clicked on, or "WAYPOINT".
    public static bool Waypoint(SurfaceWorld w, out Vector3 at, out string name)
    {
        at = Vector3.zero;
        name = "";
        if (shown == null || shown.world != w || !shown.pinned) return false;
        at = shown.PinSpot();
        name = shown.pinName;
        return true;
    }

    public static void ClearWaypoint() { if (shown != null) shown.Unpin(); }

    Vector3 PinSpot()
    {
        var gm = GameManager.Instance;
        Vector3 p = world.Center + new Vector3(pin.x, 0f, pin.y);
        p.y += world.HeightAt(p);
        return gm != null && gm.Focus != null ? world.Nearest(p, gm.Focus.position) : p;
    }

    // A click: drop the mark, on top of whatever has a name there, or pick it up.
    public void Click(Vector2 gui)
    {
        if (pinned && (Spot(pin) + Vector2.down * 12f - gui).magnitude < 20f) { Unpin(); SFX.Ui(SFX.Id.Click); return; }
        var it = Under(gui, 16f);
        pin = Flat(it != null ? it.at : Under(gui));
        pinName = it != null ? it.name : Unnamed;
        pinned = true;
        textT = 0f;
        SFX.Ui(SFX.Id.Confirm, 0.6f, 1.1f);
        if (beam == null) beam = MakeBeam();
    }

    void Unpin()
    {
        pinned = false;
        textT = 0f;
        if (beam != null) Destroy(beam);
        beam = null;
    }

    // A thread of light over the place, seen from the cockpit.
    GameObject MakeBeam()
    {
        var shader = Shader.Find("StarshipCraft/Glow");
        if (shader == null) return null;
        var go = new GameObject("Waypoint");
        go.transform.SetParent(transform, false);
        // Two crossed sheets, narrow at the foot; the texture fades the edges and the top.
        var m = new Mesh { name = "Waypoint" };
        const float W = 5f, Tall = 620f;
        m.vertices = new[] { new Vector3(-W, -20f, 0f), new Vector3(W, -20f, 0f), new Vector3(-W, Tall, 0f), new Vector3(W, Tall, 0f),
                             new Vector3(0f, -20f, -W), new Vector3(0f, -20f, W), new Vector3(0f, Tall, -W), new Vector3(0f, Tall, W) };
        m.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 1), new Vector2(1, 1) };
        m.triangles = new[] { 0, 2, 1, 1, 2, 3, 4, 6, 5, 5, 6, 7 };
        m.RecalculateNormals();
        const int S = 32;
        var px = new Color[S * S];
        for (int y = 0; y < S; y++)
            for (int x = 0; x < S; x++)
            {
                float side = 1f - Mathf.Abs((x + 0.5f) / S * 2f - 1f);
                px[y * S + x] = new Color(1f, 1f, 1f, side * side * (1f - y / (S - 1f)));
            }
        var tex = new Texture2D(S, S, TextureFormat.RGBA32, true) { name = "Waypoint", wrapMode = TextureWrapMode.Clamp };
        tex.SetPixels(px);
        tex.Apply(true, true);
        go.AddComponent<MeshFilter>().sharedMesh = m;
        beamMat = new Material(shader) { mainTexture = tex, color = new Color(PinCol.r, PinCol.g, PinCol.b, 0.75f) };
        var r = go.AddComponent<MeshRenderer>();
        r.sharedMaterial = beamMat;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        beamMesh = m;
        beamTex = tex;
        return go;
    }
    Material beamMat;
    Mesh beamMesh;
    Texture2D beamTex;

    void TickPin()
    {
        if (!pinned) return;
        var gm = GameManager.Instance;
        if (gm == null || gm.Focus == null) return;
        Vector3 at = PinSpot(), d = at - gm.Focus.position;
        d.y = 0f;
        if (beam != null) beam.transform.position = at;
        // Got there: it has done its job. Not while they are still looking at the map.
        if (!Open && d.sqrMagnitude < PinReached * PinReached) Unpin();
    }

    bool Open => Time.unscaledTime - tickedAt < 0.25f;
    float tickedAt = -9f;

    // ── Projection ───────────────────────────────────────────────────────────

    Vector2 Metres(Vector3 p) => new Vector2(p.x - world.Center.x, p.z - world.Center.z);
    Vector3 World(Vector2 m) => world.Center + new Vector3(m.x, 0f, m.y);

    // Shortest way round, on both axes: always within half a loop.
    Vector2 Flat(Vector2 d) => new Vector2(d.x - loop * Mathf.Round(d.x / loop), d.y - loop * Mathf.Round(d.y / loop));

    Vector2 Spot(Vector2 metres)
    {
        Vector2 d = Flat(metres - middle) * (sh / view);
        return new Vector2(sw * 0.5f + d.x, sh * 0.5f - d.y);
    }

    Vector2 Under(Vector2 gui) => middle + new Vector2(gui.x - sw * 0.5f, sh * 0.5f - gui.y) * (view / sh);

    // The nearest thing with a name that is drawn within `reach` of a screen point.
    Item Under(Vector2 gui, float reach)
    {
        Item near = null;
        foreach (var it in items)
        {
            if (it.name == null || it.glyph == null || !it.drawn) continue;
            float d = (Spot(it.at) - gui).magnitude;
            if (d >= reach) continue;
            reach = d;
            near = it;
        }
        return near;
    }

    // ── Input, once a frame while the map is open ────────────────────────────

    const float KeyRow = 20f;
    const int KeyRows = 15;

    void Layout()
    {
        bool touch = TouchControls.Enabled;
        titleBox  = new Rect(10f, 10f, Mathf.Min(390f, sw - 180f), 92f);
        closeBtn  = new Rect(sw - 160f, 10f, 150f, 40f);
        homeBtn   = new Rect(sw - 160f, 56f, 150f, 40f);
        inBtn     = new Rect(sw - 160f, 102f, 72f, 40f);
        outBtn    = new Rect(sw - 82f, 102f, 72f, 40f);
        keyBtn    = new Rect(sw - 160f, 148f, 150f, 40f);
        pinBtn    = pinned ? new Rect(sw - 160f, 194f, 150f, 40f) : new Rect(-9f, -9f, 0f, 0f);
        scaleBox  = new Rect(10f, sh - 104f, Mathf.Min(430f, sw - 200f), 94f);
        float tall = KeyRows * KeyRow + 16f;
        bool room = sh - 244f > tall + 10f, open = legend < 0 ? room && !touch : legend == 1;
        legendBox = !open ? new Rect(-9f, -9f, 0f, 0f)
                  : room && !touch ? new Rect(sw - 180f, sh - tall - 10f, 170f, tall)
                  : new Rect(10f, 108f, 340f, Mathf.Ceil(KeyRows * 0.5f) * KeyRow + 16f); // low screens: two columns under the title
        // The flight MAP button still answers a finger here (TouchControls.Poll):
        // show it, so nobody closes the map by starting a drag on it.
        float s = Mathf.Min(sw, sh);
        tabBox = touch ? new Rect(sw - s * 0.075f, sh - s * 0.42f, s * 0.1f, s * 0.1f) : new Rect(-9f, -9f, 0f, 0f);
    }

    bool OnUi(Vector2 p) => titleBox.Contains(p) || closeBtn.Contains(p) || homeBtn.Contains(p) || inBtn.Contains(p) || outBtn.Contains(p) ||
                            keyBtn.Contains(p) || pinBtn.Contains(p) || scaleBox.Contains(p) || legendBox.Contains(p) || tabBox.Contains(p);

    public void Tick(float uiScale)
    {
        scale = uiScale;
        sw = Screen.width / uiScale;
        sh = Screen.height / uiScale;
        tickedAt = Time.unscaledTime;
        if (!framed) { framed = true; view = wantView = ClampView(loop * sh / sw); } // once round the world, edge to edge
        Layout();

        // Fingers that pan the map also land on hidden flight buttons.
        TouchControls.AnchorTap = TouchControls.ArmorTap = TouchControls.BlinkTap = TouchControls.FlipTap = false;

        Vector2 pointer = Gui(Input.mousePosition, uiScale);
        if (Input.touchCount >= 2)
        {
            Vector2 a = Gui(Input.GetTouch(0).position, uiScale), b = Gui(Input.GetTouch(1).position, uiScale);
            pointer = (a + b) * 0.5f;
            float apart = Mathf.Max(20f, (a - b).magnitude);
            if (pinching)
            {
                Pan(pointer - lastPointer);
                Vector2 held = Under(pointer);
                wantView = view = ClampView(view * lastPinch / apart);
                middle += held - Under(pointer);
                follow = false;
            }
            pinching = true;
            pressed = dragging = false;
            lastPinch = apart;
            lastPointer = pointer;
        }
        else
        {
            pinching = false;
            if (Input.GetMouseButtonDown(0) && !OnUi(pointer)) { pressed = true; dragging = false; lastPointer = pressAt = pointer; }
            if (!Input.GetMouseButton(0))
            {
                // Let go without having gone anywhere: that was a click.
                if (pressed && !dragging) Click(pressAt);
                pressed = dragging = false;
            }
            if (pressed && !dragging && (pointer - pressAt).magnitude > (TouchControls.Enabled ? 11f : 5f)) dragging = true;
            if (dragging && pointer != lastPointer)
            {
                Pan(pointer - lastPointer);
                lastPointer = pointer;
                follow = false;
            }
            float wheel = Mathf.Clamp(Input.mouseScrollDelta.y, -3f, 3f);
            if (wheel != 0f && !OnUi(pointer))
            {
                follow = false;
                Zoom(Mathf.Pow(0.86f, wheel), pointer);
            }
        }

        float dt = Time.unscaledDeltaTime;
        if (view != wantView)
        {
            Vector2 held = Under(zoomAt);
            view = Mathf.Abs(view - wantView) < wantView * 0.002f ? wantView
                 : Mathf.Lerp(view, wantView, 1f - Mathf.Exp(-14f * dt));
            middle += held - Under(zoomAt);
        }
        if (follow) middle += Flat(Player() - middle) * (1f - Mathf.Exp(-10f * dt));
        middle = Flat(middle);

        textT -= dt;
        if (textT <= 0f) { textT = 0.1f; Refresh(pointer); }
    }

    static Vector2 Gui(Vector2 screen, float uiScale)
        => new Vector2(screen.x / uiScale, (Screen.height - screen.y) / uiScale);

    // The ground under the finger moves with the finger.
    void Pan(Vector2 d) => middle += new Vector2(-d.x, d.y) * (view / sh);

    float ClampView(float v) => Mathf.Clamp(v, MinView, loop * 1.12f);

    void Zoom(float factor, Vector2 about)
    {
        wantView = ClampView(wantView * factor);
        zoomAt = about;
    }

    // Strings and lookups the drawing needs, at 10 Hz.
    void Refresh(Vector2 pointer)
    {
        var gm = GameManager.Instance;
        if (gm == null) return;
        int marks = world.Landmarks != null ? world.Landmarks.Count : 0;
        int key = world.Towns.Count * 1000 + marks + (world.Finds != null ? world.Finds.Seen * 1000000 : 0) +
                  (world.Jobs != null ? world.Jobs.DoneCount * 100000 : 0) + peaks.Count;
        if (world.Finds != null && lastTally != world.Finds.Tally)
        {
            lastTally = world.Finds.Tally;
            subtitle = about + "  ·  " + lastTally;
        }
        if (key != itemKey) { itemKey = key; Gather(); }

        // A marker out in space has no place on this map.
        Vector3 pos = Vector3.zero;
        hasGoal = Campaign.Instance != null && Campaign.Instance.RadarMarker(out pos)
               || world.Jobs != null && world.Jobs.Target(out pos);
        if (hasGoal)
        {
            goal = Metres(pos);
            hasGoal = Mathf.Max(Mathf.Abs(goal.x), Mathf.Abs(goal.y)) < loop * 2f;
        }

        // The longest round length that fits the scale panel.
        float nice = 100f;
        for (int i = 0; i < Steps.Length; i++) if (Steps[i] * sh / view <= 145f) nice = Steps[i];
        if (nice != scaleMetres)
        {
            scaleMetres = nice;
            scaleText = Units.Distance(nice, false);
        }
        float gap = Interval(loop / (1 << Level()) / N);
        contourText = gap > 0f ? "contours " + Units.Distance(gap, false) : "";

        // What is under the pointer; under a finger there is nothing to point
        // with, so there it is the pin.
        bool point = !TouchControls.Enabled && !OnUi(pointer) && pointer.x > 0f && pointer.y > 0f && pointer.x < sw && pointer.y < sh;
        if (!point && !pinned)
        {
            readout = TouchControls.Enabled ? "Tap the map to set a waypoint" : "Point at the map to read it";
            readout2 = "You are in " + world.RegionAt(World(Player())).Name;
            return;
        }
        Vector2 at = point ? Under(pointer) : pin, to = Flat(at - Player());
        int way = Mathf.RoundToInt(Mathf.Atan2(to.x, to.y) * Mathf.Rad2Deg / 45f);
        Vector3 there = World(at);
        float ground = world.HeightAt(there);
        var near = point ? Under(pointer, 18f) : null;
        string what = near != null ? near.name : point || pinName == Unnamed ? Here(there, ground) : pinName;
        readout = (point ? "" : "Waypoint: ") + Units.Distance(to.magnitude, false) + " " + Compass[(way + 8) % 8] +
                  "  ·  square " + Square(at) + "  ·  " + Units.Distance(ground, false) + " up";
        readout2 = what + "  ·  " + world.RegionAt(there).Name;
    }

    string Here(Vector3 at, float ground)
    {
        var t = world.TownAt(at, 10f);
        if (t != null) return !t.Minor ? t.Name : t.Size == Settlement.Rank.District ? "Outskirts" : "Settlement";
        var s = world.SiteAt(at, 10f);
        if (s != null) return world.Finds == null || world.Finds.Known(s) ? s.Name : "Uncharted";
        if (world.Wet && ground <= 0f) return world.Kind == WeatherKind.Ember ? "Lava" : world.Kind == WeatherKind.Snow ? "Ice" : "Water";
        if (world.OnRail(at)) return "Railway";
        return world.Trodden(at) ? "Road" : "Open country";
    }

    static readonly float[] Steps = { 100f, 200f, 500f, 1000f, 2000f, 5000f, 10000f };
    static readonly string[] Compass = { "N", "NE", "E", "SE", "S", "SW", "W", "NW" };

    // Grid squares are about 2 km, whole ones round the loop: letters going east,
    // numbers going south, A1 the north-west corner of the canonical square.
    int Squares => Mathf.Clamp(Mathf.RoundToInt(loop / 2000f), 4, 26);
    string Square(Vector2 m)
    {
        float side = loop / Squares;
        m = Flat(m);
        return ((char)('A' + Mathf.Clamp((int)((m.x + loop * 0.5f) / side), 0, Squares - 1))).ToString() +
               (1 + Mathf.Clamp((int)((loop * 0.5f - m.y) / side), 0, Squares - 1));
    }

    static readonly string[] letters = new string[26], numbers = new string[26];

    // Most important first: marks and names are placed in this order until they collide.
    void Gather()
    {
        BuildArt();
        items.Clear();
        foreach (var t in world.Towns)
        {
            if (t == world.Capital)
                items.Insert(0, new Item { at = t.Home, name = t.Name, glyph = star, px = 30f, col = TownCol, style = big, markFrom = 3.4f });
            else if (t.Size == Settlement.Rank.City)
                items.Insert(Mathf.Min(1, items.Count), new Item { at = t.Home, name = t.Name, glyph = city, px = 23f, col = TownCol, style = big, markFrom = 3.4f });
        }
        if (world.Gate != null)
            items.Add(new Item { at = Metres(world.Gate.transform.position), name = "JUMP GATE", glyph = hoop, px = 24f,
                                 col = Gate.Tint, style = small, nameTo = 12f });
        foreach (var r in world.Regions)
        {
            bool been = world.Finds == null || world.Finds.Known(r);
            items.Add(new Item { at = r.Home, name = Spaced(r.Name), style = wide, col = new Color(RegionCol.r, RegionCol.g, RegionCol.b, been ? 1f : 0.72f) });
        }
        if (world.Jobs != null)
            foreach (var o in world.Jobs.Offers)
                if (!o.Done)
                    items.Add(new Item { at = Metres(o.at), name = o.job.title, glyph = job, px = 22f, style = small, col = Jobs.Tint, markTo = 26f, nameTo = 9f });
        foreach (var t in world.Towns)
            if (!t.Minor && t.Size == Settlement.Rank.Town)
                items.Add(new Item { at = t.Home, name = t.Name, glyph = square, px = 15f, col = TownCol, style = small, markFrom = 2.6f });
        // Somewhere is marked before you have been there; what it is, isn't.
        foreach (var s in world.Sites)
            if (world.Finds == null || world.Finds.Known(s))
                items.Add(new Item { at = s.Home, name = s.Name, glyph = siteArt[(int)s.Form], px = 26f, style = small, col = SiteCol, nameTo = 14f });
        foreach (var s in stops)
            items.Add(new Item { at = s.at, name = s.name, glyph = station, px = 20f, col = RailCol, style = small, markTo = 13f, nameTo = 7f });
        foreach (var s in world.Sites)
            if (world.Finds != null && !world.Finds.Known(s))
                items.Add(new Item { at = s.Home, name = "Uncharted", glyph = query, px = 19f, style = small, col = UnknownCol, nameTo = 6f });
        if (world.Landmarks != null)
            foreach (var m in world.Landmarks)
                items.Add(new Item { at = m.Home, name = m.Name, glyph = markArt[(int)m.Form], px = 20f, col = MarkCol, style = small,
                                     markTo = m.Form == Landmark.Shape.Arch ? 11f : 19f, nameTo = 7f });
        foreach (var p in peaks)
            items.Add(new Item { at = p.at, name = p.name, glyph = peak, px = 13f, col = PeakCol, style = fine, markTo = 10f, nameTo = 8f });
        foreach (var t in world.Towns)
            if (t.Minor && t != world.Capital)
                items.Add(new Item { at = t.Home, glyph = dot, px = 9f, col = TownCol, markTo = t.Size == Settlement.Rank.District ? 0f : 24f, markFrom = 2.6f });
    }
    static readonly Color PeakCol = new Color(1f, 0.96f, 0.88f, 0.9f);

    static string Spaced(string s)
    {
        var b = new System.Text.StringBuilder();
        foreach (char c in s) { if (b.Length > 0) b.Append(' '); b.Append(c); }
        return b.ToString();
    }

    // ── Drawing (OnGUI: reads only, makes no garbage) ────────────────────────

    // True when CLOSE was pressed.
    public bool Draw(float width, float height)
    {
        sw = width;
        sh = height;
        Layout();
        BuildArt();
        if (Event.current.type == EventType.Repaint) DrawWorld();

        // Panels and buttons run for every event, or their control ids drift.
        HudSkin.DrawPanel(titleBox);
        GUI.Label(new Rect(22f, 14f, titleBox.width - 20f, 30f), title, bigLeft);
        GUI.Label(new Rect(22f, 44f, titleBox.width - 20f, 24f), subtitle, tiny);
        GUI.Label(new Rect(22f, 70f, titleBox.width - 20f, 24f), !based ? "Surveying the surface…"
            : TouchControls.Enabled ? "Drag — pan  ·  Pinch — zoom  ·  Tap — waypoint" : "Drag — pan  ·  Scroll — zoom  ·  Click — waypoint", tiny);

        HudSkin.DrawPanel(scaleBox);
        float bar = scaleMetres * sh / view, y = scaleBox.y + 24f;
        GUI.color = Color.white;
        GUI.DrawTexture(new Rect(24f, y, bar, 2f), Texture2D.whiteTexture);
        GUI.DrawTexture(new Rect(24f, y - 7f, 2f, 9f), Texture2D.whiteTexture);
        GUI.DrawTexture(new Rect(23f + bar * 0.5f, y - 4f, 1f, 6f), Texture2D.whiteTexture);
        GUI.DrawTexture(new Rect(22f + bar, y - 7f, 2f, 9f), Texture2D.whiteTexture);
        GUI.Label(new Rect(32f + bar, y - 14f, 80f, 24f), scaleText, tiny);
        GUI.Label(new Rect(94f + bar, y - 14f, 120f, 24f), contourText, faint);
        Stamp(north, new Vector2(scaleBox.xMax - 26f, scaleBox.y + 24f), 34f, Color.white);
        GUI.Label(new Rect(22f, y + 12f, scaleBox.width - 20f, 24f), readout, tiny);
        GUI.Label(new Rect(22f, y + 36f, scaleBox.width - 20f, 24f), readout2, tiny);

        if (legendBox.width > 0f) DrawLegend();
        if (tabBox.width > 0f)
        {
            HudSkin.DrawPanel(tabBox);
            GUI.Label(new Rect(tabBox.x + 13f, tabBox.center.y - 12f, 24f, 24f), "X", tiny);
        }

        bool close = GUI.Button(closeBtn, "CLOSE", HudSkin.Button);
        if (GUI.Button(homeBtn, "RECENTRE", HudSkin.Button)) { SFX.Ui(SFX.Id.Click); Recentre(false); }
        var mid = new Vector2(sw * 0.5f, sh * 0.5f);
        if (GUI.Button(inBtn, "+", HudSkin.Button)) { SFX.Ui(SFX.Id.Click); Zoom(0.6f, mid); }
        if (GUI.Button(outBtn, "-", HudSkin.Button)) { SFX.Ui(SFX.Id.Click); Zoom(1f / 0.6f, mid); }
        if (GUI.Button(keyBtn, "LEGEND", HudSkin.Button)) { SFX.Ui(SFX.Id.Click); legend = legendBox.width > 0f ? 0 : 1; }
        // Always there for the ids; off the screen when there is nothing to clear.
        if (GUI.Button(pinBtn, "CLEAR PIN", HudSkin.Button)) { SFX.Ui(SFX.Id.Click); Unpin(); }
        if (close) SFX.Ui(SFX.Id.Click);
        return close;
    }

    int keyAt;
    void DrawLegend()
    {
        HudSkin.DrawPanel(legendBox);
        keyAt = 0;
        Key(arrow, HudSkin.Cyan, 20f, "You");
        Key(pinArt, PinCol, 22f, "Waypoint");
        Key(target, GoalCol, 20f, "Objective");
        Key(job, Jobs.Tint, 18f, "Work");
        Key(star, TownCol, 21f, "Capital");
        Key(city, TownCol, 18f, "City");
        Key(square, TownCol, 14f, "Town");
        Key(dot, TownCol, 9f, "Settlement");
        Key(rail, Color.white, 24f, "Railway");
        Key(road, Color.white, 24f, "Road");
        Key(siteArt[(int)Site.Kind.Temple], SiteCol, 21f, "Site");
        Key(query, UnknownCol, 18f, "Uncharted");
        Key(markArt[0], MarkCol, 19f, "Landmark");
        Key(hoop, Gate.Tint, 19f, "Jump gate");
        Key(dot, FoeCol, 12f, "Hostile");
    }

    void Key(Texture2D glyph, Color col, float px, string text)
    {
        bool two = legendBox.width > 200f;
        int half = (KeyRows + 1) / 2, column = two ? keyAt / half : 0;
        float x = legendBox.x + column * 165f, y = legendBox.y + 18f + (two ? keyAt % half : keyAt) * KeyRow;
        keyAt++;
        Stamp(glyph, new Vector2(x + 22f, y), px, col);
        GUI.Label(new Rect(x + 40f, y - 12f, 126f, 24f), text, tiny);
    }

    void DrawWorld()
    {
        var full = new Rect(0f, 0f, sw, sh);
        float mpp = view / sh; // metres per GUI unit
        Fill(full, HudSkin.Ink);
        int level = Level();
        DrawTiles(Base);
        for (int l = Mathf.Max(Base + 1, level - 2); l <= level; l++) DrawTiles(l);

        // Zoomed right out the world repeats; only one copy carries the marks.
        float half = loop * 0.5f / mpp, cx = sw * 0.5f, cy = sh * 0.5f;
        var shade = new Color(0f, 0.02f, 0.05f, 0.62f);
        float top = Mathf.Max(0f, cy - half), bottom = Mathf.Min(sh, cy + half);
        var edge = new Color(HudSkin.Cyan.r, HudSkin.Cyan.g, HudSkin.Cyan.b, 0.4f);
        if (top > 0.5f)
        {
            Fill(new Rect(0f, 0f, sw, top), shade);
            Fill(new Rect(0f, bottom, sw, sh - bottom), shade);
            Fill(new Rect(cx - half, top, half * 2f, 1f), edge);
            Fill(new Rect(cx - half, bottom, half * 2f, 1f), edge);
        }
        if (cx > half + 0.5f)
        {
            Fill(new Rect(0f, top, cx - half, bottom - top), shade);
            Fill(new Rect(cx + half, top, sw - cx - half, bottom - top), shade);
            Fill(new Rect(cx - half, top, 1f, bottom - top), edge);
            Fill(new Rect(cx + half, top, 1f, bottom - top), edge);
        }

        GUI.color = new Color(0f, 0.01f, 0.03f, 0.45f);
        GUI.DrawTexture(full, HudSkin.Vignette);
        DrawGrid(mpp);
        DrawMarks(mpp, level);
        GUI.color = Color.white;
    }

    // Lines on the reference squares, lettered along the edges of the screen.
    void DrawGrid(float mpp)
    {
        int n = Squares;
        float side = loop / n, cx = sw * 0.5f, cy = sh * 0.5f;
        var line = new Color(0.8f, 0.95f, 1f, 0.13f);
        float left = middle.x - cx * mpp + loop * 0.5f, low = middle.y - cy * mpp + loop * 0.5f; // from the south-west corner
        float half = loop * 0.5f / mpp, x0 = Mathf.Max(0f, cx - half), x1 = Mathf.Min(sw, cx + half), y0 = Mathf.Max(0f, cy - half), y1 = Mathf.Min(sh, cy + half);
        faint.alignment = TextAnchor.MiddleCenter;
        for (int i = Mathf.FloorToInt(left / side); i * side < left + sw * mpp; i++)
        {
            float x = (i * side - left) / mpp, mid = x + side * 0.5f / mpp;
            if (x > x0 && x < x1) Fill(new Rect(x, y0, 1f, y1 - y0), line);
            var r = new Rect(mid - 12f, y0 + 1f, 24f, 18f);
            if (mid > x0 && mid < x1 && Free(r)) Letter(r, letters[Mod(i, n)]);
        }
        for (int i = Mathf.FloorToInt(low / side); i * side < low + view; i++)
        {
            float y = sh - (i * side - low) / mpp, mid = y - side * 0.5f / mpp;
            if (y > y0 && y < y1) Fill(new Rect(x0, y, x1 - x0, 1f), line);
            var r = new Rect(x0 + 1f, mid - 9f, 24f, 18f);
            if (mid > y0 && mid < y1 && Free(r)) Letter(r, numbers[n - 1 - Mod(i, n)]);
        }
        faint.alignment = TextAnchor.MiddleLeft;
    }

    void Letter(Rect r, string s)
    {
        GUI.color = new Color(0f, 0.02f, 0.05f, 0.55f);
        GUI.DrawTexture(r, HudSkin.BarFill);
        GUI.color = Color.white;
        GUI.Label(r, s, faint);
    }

    bool Free(Rect r) => !titleBox.Overlaps(r) && !scaleBox.Overlaps(r) && !legendBox.Overlaps(r) && !closeBtn.Overlaps(r) && !tabBox.Overlaps(r);

    void DrawMarks(float mpp, int level)
    {
        var gm = GameManager.Instance;
        // Nothing gets marked underneath a panel.
        takenCount = 0;
        Take(titleBox); Take(scaleBox); Take(legendBox); Take(tabBox);
        Take(new Rect(closeBtn.x, closeBtn.y, closeBtn.width, (pinned ? pinBtn : keyBtn).yMax - closeBtn.y));

        Vector2 me = Vector2.zero, pinAt = Vector2.zero;
        bool flying = gm != null && gm.PlayerShip != null;
        if (flying)
        {
            me = Spot(Metres(gm.Focus.position));
            Vector3 nose = gm.Foot != null ? Quaternion.Euler(0f, gm.Foot.Heading, 0f) * Vector3.forward : gm.PlayerShip.transform.forward;
            if (nose.x * nose.x + nose.z * nose.z > 0.01f) heading = Mathf.Atan2(nose.x, nose.z) * Mathf.Rad2Deg;
        }
        if (pinned) { pinAt = Spot(pin); Take(new Rect(pinAt.x - 10f, pinAt.y - 26f, 20f, 28f)); }

        // Marks first, the important ones claiming their ground...
        foreach (var it in items)
        {
            it.drawn = false;
            float a = Mathf.Min(Fade(it.markTo, mpp), it.markFrom > 0f ? Mathf.Clamp01((mpp - it.markFrom) / (it.markFrom * 0.2f)) : 1f);
            it.spot = Spot(it.at);
            if (!OnScreen(it.spot, 20f)) continue;
            it.drawn = mpp < it.markTo;
            if (it.glyph == null || a <= 0.01f) continue;
            float r = it.px * 0.32f;
            it.drawn = Take(new Rect(it.spot.x - r, it.spot.y - r, r * 2f, r * 2f));
            if (it.drawn) Stamp(it.glyph, it.spot, it.px, new Color(it.col.r, it.col.g, it.col.b, it.col.a * a));
        }

        if (gm != null)
            foreach (var s in gm.Ships)
            {
                if (s == null || s == gm.PlayerShip && gm.Foot == null) continue;
                Vector2 p = Spot(Metres(s.transform.position));
                if (OnScreen(p, 10f)) Stamp(dot, p, 12f, s.faction == Faction.Enemy ? FoeCol : FriendCol);
            }

        // The way there, as the crow flies.
        if (pinned && flying) Dashes(me, me + Flat(pin - Metres(gm.Focus.position)) * new Vector2(1f, -1f) / mpp, PinCol);

        // ...then what they are called, in the room that is left.
        if (flying) Take(new Rect(me.x - 13f, me.y - 13f, 26f, 26f));
        float beat = Mathf.Repeat(Time.unscaledTime * 0.6f, 1f);
        if (hasGoal)
        {
            Vector2 p = Spot(goal);
            if (!Rim(p, GoalCol))
            {
                Pulse(p, beat, GoalCol);
                Stamp(target, p, 28f, GoalCol);
                Name(p, 28f, "OBJECTIVE", ref goalSize, small, GoalCol);
            }
        }
        foreach (var it in items)
        {
            if (it.name == null || !it.drawn || !OnScreen(it.spot, 0f)) continue;
            float a = Fade(it.nameTo, mpp);
            if (a <= 0.01f) continue;
            // Streets drawn full size carry their name across the middle.
            float under = it.markFrom > 0f && mpp < it.markFrom ? 0f : it.px;
            Name(it.spot, under, it.name, ref it.size, it.style, new Color(it.col.r, it.col.g, it.col.b, it.col.a * a));
        }
        Heights(level);
        Doors(mpp);

        if (pinned && !Rim(pinAt, PinCol)) Stamp(pinArt, pinAt + Vector2.down * 13f, 34f, PinCol);
        if (flying && !Rim(me, HudSkin.Cyan))
        {
            Pulse(me, Mathf.Repeat(beat + 0.5f, 1f), HudSkin.Cyan);
            Turned(arrow, me, 34f, heading, HudSkin.Cyan);
        }
    }
    Vector2 goalSize, garageSize, bankSize;

    static float Fade(float upTo, float mpp) => Mathf.Clamp01((upTo - mpp) / (upTo * 0.12f));

    // The two doors worth walking to, in towns that are standing.
    void Doors(float mpp)
    {
        if (mpp > 2.4f) return;
        foreach (var t in world.Towns)
        {
            if (t.Minor || !t.Raised || !OnScreen(Spot(t.Home), 300f)) continue;
            if (t.HasGarage) Door(t.GarageDoor, "Garage", ref garageSize);
            if (t.HasBank) Door(t.BankDoor, "Bank", ref bankSize);
        }
    }

    void Door(Vector3 at, string text, ref Vector2 size)
    {
        Vector2 p = Spot(Metres(at));
        if (!OnScreen(p, 0f)) return;
        Stamp(dot, p, 11f, HudSkin.Good);
        Name(p, 11f, text, ref size, fine, HudSkin.Good);
    }

    // Heights written along the thicker contours, one to a tile.
    void Heights(int level)
    {
        foreach (var t in tiles.Values)
        {
            if (t.level != level || t.text == null) continue;
            Vector2 p = Spot(t.mark);
            if (!OnScreen(p, 0f) || !Take(new Rect(p.x - 15f, p.y - 9f, 30f, 18f))) continue;
            var m = GUI.matrix;
            GUI.matrix = m * Matrix4x4.TRS(p, Quaternion.Euler(0f, 0f, t.tilt), Vector3.one);
            GUI.color = Color.white;
            var r = new Rect(-20f, -9f, 40f, 18f);
            fine.normal.textColor = new Color(0f, 0f, 0f, 0.6f);
            GUI.Label(new Rect(r.x + 1f, r.y + 1f, r.width, r.height), t.text, fine);
            fine.normal.textColor = new Color(1f, 0.95f, 0.82f, 0.85f);
            GUI.Label(r, t.text, fine);
            GUI.matrix = m;
        }
    }

    void Dashes(Vector2 a, Vector2 b, Color col)
    {
        Vector2 d = b - a;
        float len = d.magnitude;
        if (len < 40f) return;
        d /= len;
        // Only what is on the screen, and never more than a screenful of it.
        float from = 24f, to = Mathf.Min(len - 14f, sw + sh);
        var m = GUI.matrix;
        GUI.matrix = m * Matrix4x4.TRS(a, Quaternion.Euler(0f, 0f, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg), Vector3.one);
        for (float s = from; s < to; s += 16f)
        {
            if (!OnScreen(a + d * s, 20f)) continue;
            Fill(new Rect(s, -2f, Mathf.Min(9f, to - s), 4f), new Color(0f, 0f, 0f, 0.5f));
            Fill(new Rect(s, -1f, Mathf.Min(9f, to - s), 2f), col);
        }
        GUI.matrix = m;
    }

    bool OnScreen(Vector2 p, float slack) => p.x > -slack && p.y > -slack && p.x < sw + slack && p.y < sh + slack;

    // Off the screen: an arrowhead at the edge pointing the way instead.
    bool Rim(Vector2 p, Color col)
    {
        if (OnScreen(p, 0f)) return false;
        const float inset = 22f;
        Vector2 mid = new Vector2(sw * 0.5f, sh * 0.5f), d = p - mid;
        float k = Mathf.Min((mid.x - inset) / Mathf.Max(0.01f, Mathf.Abs(d.x)), (mid.y - inset) / Mathf.Max(0.01f, Mathf.Abs(d.y)));
        // Panels sit along the edges: come in until clear of them.
        for (int i = 0; i < 30 && OnUi(mid + d * k); i++) k *= 0.96f;
        Turned(chevron, mid + d * k, 24f, Mathf.Atan2(d.x, -d.y) * Mathf.Rad2Deg, col);
        return true;
    }

    // A name under its mark, or over it, or beside it, or not at all. No mark: across the spot.
    void Name(Vector2 p, float px, string text, ref Vector2 size, GUIStyle style, Color col)
    {
        if (size.x == 0f) size = style.CalcSize(new GUIContent(text)); // once per name
        // Near the edge a name slides back in rather than being cut.
        var r = new Rect(Mathf.Clamp(p.x - size.x * 0.5f, 3f, Mathf.Max(3f, sw - size.x - 3f)), px > 0f ? p.y + px * 0.36f : p.y - size.y * 0.5f, size.x, size.y);
        if (!Take(r))
        {
            r.y = p.y - (px > 0f ? px * 0.4f : 14f) - size.y;
            if (!Take(r))
            {
                if (px <= 0f) { r.y = p.y + 24f; if (!Take(r)) return; }
                else
                {
                    r.y = p.y - size.y * 0.5f;
                    r.x = p.x + px * 0.5f;
                    if (r.xMax > sw || !Take(r))
                    {
                        r.x = p.x - px * 0.5f - size.x;
                        if (r.x < 0f || !Take(r))
                        {
                            if (style != big) return; // the great cities are named whatever is in the way
                            r.x = p.x - size.x * 0.5f;
                            r.y = p.y - px * 0.4f - size.y;
                        }
                    }
                }
            }
        }
        GUI.color = Color.white;
        style.normal.textColor = new Color(0f, 0f, 0f, 0.85f * col.a * col.a);
        GUI.Label(new Rect(r.x + 1f, r.y + 1f, r.width, r.height), text, style);
        GUI.Label(new Rect(r.x - 1f, r.y, r.width, r.height), text, style);
        style.normal.textColor = new Color(Mathf.Lerp(col.r, 1f, 0.35f), Mathf.Lerp(col.g, 1f, 0.35f), Mathf.Lerp(col.b, 1f, 0.35f), col.a);
        GUI.Label(r, text, style);
    }

    bool Take(Rect r)
    {
        for (int i = 0; i < takenCount; i++) if (taken[i].Overlaps(r)) return false;
        if (takenCount < taken.Length) taken[takenCount++] = r;
        return true;
    }

    static void Fill(Rect r, Color c)
    {
        GUI.color = c;
        GUI.DrawTexture(r, Texture2D.whiteTexture);
    }

    static void Stamp(Texture2D glyph, Vector2 p, float px, Color col)
    {
        GUI.color = col;
        GUI.DrawTexture(new Rect(p.x - px * 0.5f, p.y - px * 0.5f, px, px), glyph);
        GUI.color = Color.white;
    }

    static void Pulse(Vector2 p, float t, Color col)
        => Stamp(HudSkin.Ring, p, Mathf.Lerp(20f, 96f, t), new Color(col.r, col.g, col.b, (1f - t) * 0.8f));

    // Clockwise degrees. Spelled out because GUIUtility.RotateAroundPivot takes
    // its pivot in real pixels, not in units of a scaled GUI.matrix.
    static void Turned(Texture2D glyph, Vector2 p, float px, float degrees, Color col)
    {
        var m = GUI.matrix;
        GUI.matrix = m * Matrix4x4.TRS(p, Quaternion.Euler(0f, 0f, degrees), Vector3.one);
        Stamp(glyph, Vector2.zero, px, col);
        GUI.matrix = m;
    }

    // ── Tiles ────────────────────────────────────────────────────────────────

    class Tile
    {
        public int level, x, z, used;
        public Texture2D tex;
        public float born;
        public Vector2 mark;       // where a contour's height is written
        public float tilt;
        public string text;
    }
    readonly Dictionary<int, Tile> tiles = new Dictionary<int, Tile>();
    int fineTiles, bases;
    bool based;                    // the whole world is on paper
    // A browser has one thread (see Bake); it and phones get the picture a little softer, sooner.
    static bool alone = Web.Active, light = Web.Active || TouchControls.Enabled;

    static int Mod(int i, int n) { i %= n; return i < 0 ? i + n : i; }
    static int KeyOf(int level, int x, int z) => level << 20 | z << 10 | x;

    // How fine a level this zoom deserves: tiles shown near their own size.
    int Level()
    {
        float most = T * (light ? 1.9f : 1.5f), px = sh * scale / wantView; // screen pixels to a metre
        int l = Base;
        while (l < Finest && loop / (1 << l) * px > most) l++;
        // However large the screen, no more than the cache holds.
        while (l > Base && Seen(l) > (light ? 30 : 80)) l--;
        return l;
    }

    int Seen(int level)
    {
        float side = loop / (1 << level);
        return Mathf.CeilToInt(wantView * sw / sh / side + 1f) * Mathf.CeilToInt(wantView / side + 1f);
    }

    void DrawTiles(int level)
    {
        float side = loop / (1 << level), k = sh / view, w = view * sw / sh, now = Time.unscaledTime;
        float left = middle.x - w * 0.5f, low = middle.y - view * 0.5f;
        int n = 1 << level;
        // Half a screen pixel over the edge, into the border: tiles that only just
        // met would let the coarse one beneath shine through the joint.
        float lap = 0.5f / scale, more = lap / (side * k) * N / T;
        var uv = new Rect(1f / T - more, 1f / T - more, N / (float)T + more * 2f, N / (float)T + more * 2f);
        for (int z = Mathf.FloorToInt(low / side); z * side < low + view; z++)
            for (int x = Mathf.FloorToInt(left / side); x * side < left + w; x++)
            {
                Tile t;
                if (!tiles.TryGetValue(KeyOf(level, Mod(x, n), Mod(z, n)), out t)) continue;
                t.used = Time.frameCount;
                float x0 = (x * side - left) * k, x1 = ((x + 1) * side - left) * k, y1 = sh - (z * side - low) * k, y0 = sh - ((z + 1) * side - low) * k;
                GUI.color = new Color(1f, 1f, 1f, Mathf.Clamp01((now - t.born) * 4f));
                GUI.DrawTextureWithTexCoords(new Rect(x0 - lap, y0 - lap, x1 - x0 + lap * 2f, y1 - y0 + lap * 2f), t.tex, uv, true);
            }
    }

    IEnumerator work;
    float bakeMs, worstMs, bakeStart; // kept for the curious: see Report

    // "tiles baked, milliseconds of work each, longest single slice"
    public string Report() => made + " tiles, " + (bakeMs / Mathf.Max(1, made)).ToString("0.0") + " ms each on the main thread, worst slice " + worstMs.ToString("0.0") +
                              " ms, " + tiles.Count + " held, level " + Level() + (Missing() ? ", still baking" : ", done");
    int made;

    void Update()
    {
        TickPin();
        bool open = Open;
        if (work == null)
        {
            if (!surveyed) work = Survey();
            else
            {
                int level, x, z;
                if (Next(open, out level, out x, out z)) work = Bake(level, x, z);
            }
            if (work == null) return;
        }
        // Unhurried if the map was closed again before it finished.
        float start = Time.realtimeSinceStartup, stop = start + (open ? 0.005f : 0.002f), last = start;
        do
        {
            if (!work.MoveNext())
            {
                work = null;
                int level, x, z;
                if (Next(open, out level, out x, out z)) work = Bake(level, x, z);
            }
            float t = Time.realtimeSinceStartup;
            worstMs = Mathf.Max(worstMs, (t - last) * 1000f);
            last = t;
        }
        while (work != null && !waiting && last < stop);
        bakeMs += (last - start) * 1000f;
    }

    bool Missing() { int a, b, c; return work != null || Next(true, out a, out b, out c); }

    // The tile most wanted: the whole world first, then what is on screen, from
    // the middle out.
    bool Next(bool open, out int level, out int bx, out int bz)
    {
        bx = bz = 0;
        level = Base;
        if (!based)
        {
            if (Wanted(level, middle, loop, loop, out bx, out bz)) return true;
            based = true;
        }
        if (!open) return false;
        level = Level();
        return level > Base && Wanted(level, middle, wantView * sw / sh, wantView, out bx, out bz);
    }

    bool Wanted(int level, Vector2 mid, float wide, float tall, out int bx, out int bz)
    {
        int n = 1 << level;
        float side = loop / n, best = float.MaxValue;
        bx = bz = 0;
        // A tile a hair inside the edge isn't worth it, and a whole lap must not count twice.
        float left = mid.x - wide * 0.5f, low = mid.y - tall * 0.5f;
        int x0 = Mathf.FloorToInt(left / side), x1 = Mathf.Min(x0 + n - 1, Mathf.FloorToInt((left + wide) / side));
        int z0 = Mathf.FloorToInt(low / side), z1 = Mathf.Min(z0 + n - 1, Mathf.FloorToInt((low + tall) / side));
        for (int z = z0; z <= z1; z++)
            for (int x = x0; x <= x1; x++)
            {
                if (tiles.ContainsKey(KeyOf(level, Mod(x, n), Mod(z, n)))) continue;
                float dx = (x + 0.5f) * side - mid.x, dz = (z + 0.5f) * side - mid.y, d = dx * dx + dz * dz;
                if (d >= best) continue;
                best = d;
                bx = Mod(x, n);
                bz = Mod(z, n);
            }
        return best < float.MaxValue;
    }

    void Keep(Tile t)
    {
        t.born = Time.unscaledTime;
        t.used = Time.frameCount;
        tiles[KeyOf(t.level, t.x, t.z)] = t;
        made++;
        if (t.level == Base) return;
        fineTiles++;
        int most = light ? 44 : 120;
        while (fineTiles > most)
        {
            Tile oldest = null;
            foreach (var o in tiles.Values) if (o.level != Base && (oldest == null || o.used < oldest.used)) oldest = o;
            tiles.Remove(KeyOf(oldest.level, oldest.x, oldest.z));
            Destroy(oldest.tex);
            fineTiles--;
        }
    }

    // ── What the tiles are drawn from, looked up once ────────────────────────

    struct Seg { public Vector2 a, d; public float along; public bool major; } // d: the way to b
    struct Mark { public Vector2 at; public string name; }
    readonly List<Seg> roads = new List<Seg>(), rails = new List<Seg>();
    readonly List<Mark> peaks = new List<Mark>(), stops = new List<Mark>();
    bool surveyed;
    float cell, gain = 1f, noiseStep;
    byte[] whose;                  // which region, on a coarse grid
    int coarse;
    Color ground, pad, tall, roofs, ink, trail;
    static float[] noise;
    const int NoiseSize = 256;

    IEnumerator Survey()
    {
        cell = loop / world.Cells;
        if (noise == null)
        {
            var f = new float[NoiseSize * NoiseSize];
            for (int z = 0; z < NoiseSize; z++)
            {
                for (int x = 0; x < NoiseSize; x++) f[z * NoiseSize + x] = WorldArt.Fbm(x / (float)NoiseSize, z / (float)NoiseSize, 11, 4711, 5) - 0.5f;
                if (z % 8 == 7) yield return null;
            }
            noise = f;
        }
        noiseStep = loop / Mathf.Round(loop / 620f) / NoiseSize; // whole repeats to the loop

        // Night worlds are nearly black: develop them until they can be read.
        float lum = 0f;
        int seen = 0, cells = world.Cells;
        for (int z = 0; z < cells; z += 16)
            for (int x = 0; x < cells; x += 16, seen++) lum += world.CellTint(x, z).grayscale;
        gain = Mathf.Clamp(0.42f * seen / Mathf.Max(0.01f, lum), 0.7f, 2.8f);
        yield return null;

        ruined = Settlement.Ruined(world.Kind);
        Color plaza = Settlement.Plaza(world.Kind);
        plaza.a = 1f;
        pad   = Color.Lerp(plaza, ruined ? new Color(0.36f, 0.35f, 0.36f) : new Color(0.74f, 0.72f, 0.68f), 0.7f);
        tall  = ruined ? new Color(0.62f, 0.6f, 0.6f) : new Color(1f, 0.93f, 0.8f);
        roofs  = ruined ? new Color(0.5f, 0.47f, 0.46f) : Color.Lerp(plaza, new Color(0.86f, 0.62f, 0.44f), 0.75f);
        ink = new Color(0.08f, 0.08f, 0.1f);
        trail = ruined ? new Color(0.62f, 0.6f, 0.6f) : new Color(1f, 0.95f, 0.8f);

        // The roads, by the same rule SurfaceWorld.PaintRoads lays them: from
        // each place to the nearest one founded before it.
        for (int n = 1; n < world.Towns.Count; n++)
        {
            var t = world.Towns[n];
            if (t.Size == Settlement.Rank.District) continue;
            Settlement near = null;
            float gap = float.MaxValue;
            for (int i = 0; i < n; i++)
            {
                float d = world.Flat(world.Towns[i].Home - t.Home).sqrMagnitude;
                if (d < gap) { gap = d; near = world.Towns[i]; }
            }
            roads.Add(new Seg { a = t.Home, d = world.Flat(near.Home - t.Home), major = t.Size != Settlement.Rank.Village });
            if (n % 8 == 7) yield return null;
        }

        if (world.Rail != null)
        {
            float along = 0f;
            for (int i = 0; i < world.Rail.Points; i++)
            {
                Vector3 a = world.Rail.Point(i), b = world.Rail.Point(i + 1);
                var s = new Seg { a = new Vector2(a.x, a.z), d = world.Flat(new Vector2(b.x - a.x, b.z - a.z)), along = along, major = !world.Rail.Missing(i) };
                rails.Add(s);
                along += s.d.magnitude;
            }
            // It calls at every great city, at the point of the line StationOut from
            // the middle: Railway keeps which points are stops to itself.
            foreach (var t in world.Towns)
            {
                if (t.Size != Settlement.Rank.Capital && t.Size != Settlement.Rank.City) continue;
                float best = 200f;
                Vector2 at = Vector2.zero;
                foreach (var s in rails)
                {
                    float d = Mathf.Abs(world.Flat(s.a - t.Home).magnitude - StationOut);
                    if (d < best) { best = d; at = s.a; }
                }
                if (best < 200f) stops.Add(new Mark { at = at, name = t.Name + " STATION" });
            }
            yield return null;
        }

        // Whose country each patch is, for the borders.
        coarse = cells / CoarseField.Stride;
        whose = new byte[coarse * coarse];
        var index = new Dictionary<Region, byte>();
        for (int i = 0; i < world.Regions.Count; i++) index[world.Regions[i]] = (byte)i;
        for (int z = 0; z < coarse; z++)
        {
            for (int x = 0; x < coarse; x++) whose[z * coarse + x] = index[world.RegionAt(World(new Vector2(x, z) * cell * CoarseField.Stride))];
            if (z % 16 == 15) yield return null;
        }

        // Summits: the highest cell of each block, if no neighbouring block beats it.
        const int Block = 44;
        int blocks = cells / Block;
        var top = new float[blocks * blocks];
        var where = new Vector2[blocks * blocks];
        for (int bz = 0; bz < blocks; bz++)
        {
            for (int bx = 0; bx < blocks; bx++)
            {
                int i = bz * blocks + bx;
                top[i] = -1f;
                for (int z = bz * Block; z < (bz + 1) * Block; z += 2)
                    for (int x = bx * Block; x < (bx + 1) * Block; x += 2)
                    {
                        float h = world.CellHeight(x, z);
                        if (h > top[i]) { top[i] = h; where[i] = new Vector2(x, z) * cell; }
                    }
            }
            yield return null;
        }
        for (int bz = 0; bz < blocks; bz++)
            for (int bx = 0; bx < blocks; bx++)
            {
                int i = bz * blocks + bx;
                bool best = top[i] > 60f;
                for (int d = 0; d < 9 && best; d++)
                    if (top[Mod(bz + d / 3 - 1, blocks) * blocks + Mod(bx + d % 3 - 1, blocks)] > top[i]) best = false;
                if (best) peaks.Add(new Mark { at = Flat(where[i]), name = Units.Distance(top[i], false) });
            }
        surveyed = true;
    }
    const float StationOut = Railway.StationOut;
    bool ruined;

    // Metres between contours at a tile's fineness; 0: none.
    static float Interval(float metresPerTexel) => metresPerTexel > 16f ? 0f : metresPerTexel > 6.5f ? 50f : metresPerTexel > 2.6f ? 25f : 10f;

    // ── Baking one tile ──────────────────────────────────────────────────────
    // Heights and colours come off the world's 31 m grid, drawn up smoothly, with
    // rock grain added that is only ever seen, never measured; then light, water
    // and contours; then everything that stands on it.

    // One tile at a time, so these are shared.
    float s, tileX, tileZ, across;   // metres per texel; the corner of what is shown; metres across
    int patchX, patchZ, patch;      // the piece of grid under it
    float[] pH, pSteep;
    // Its colours. From far out every other cell will do: working out what colour
    // the ground is costs more than everything else here.
    int hue, hueX, hueZ, hues;      // cells to a sample, where they start, how many
    float[] pR, pG, pB, pShade;
    readonly float[] tH = new float[T * T], tD = new float[T * T];
    readonly Color32[] buf = new Color32[T * T];
    float every, grainK;
    bool wet;
    Color liquid;

    // Pure arithmetic, a few rows between breaths.
    static IEnumerable Rows(System.Action<int> row, int count, int few)
    {
        for (int z = 0; z < count; z++)
        {
            row(z);
            if (z % few == few - 1) yield return null;
        }
    }

    IEnumerator Bake(int level, int bx, int bz)
    {
        var tile = new Tile { level = level, x = bx, z = bz };
        if (alone) foreach (var _ in Drawing(tile)) yield return null;
        else
        {
            // Nothing in Drawing touches the engine, so where there is a second
            // thread it all goes there and the game never waits for a map.
            var job = System.Threading.Tasks.Task.Run(() => { foreach (var _ in Drawing(tile)) { } });
            waiting = true;
            while (!job.IsCompleted) yield return null;
            waiting = false;
            if (job.IsFaulted) Debug.LogException(job.Exception);
        }
        tile.tex = new Texture2D(T, T, TextureFormat.RGBA32, false) { name = "Map tile", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
        tile.tex.SetPixels32(buf);
        tile.tex.Apply(false, true);
        Keep(tile);
    }
    bool waiting;                   // for the other thread

    IEnumerable Drawing(Tile tile)
    {
        across = loop / (1 << tile.level);
        s = across / N;
        tileX = tile.x * across;
        tileZ = tile.z * across;
        wet = world.Wet;
        liquid = world.LiquidColor;
        every = Interval(s);
        grainK = Mathf.Clamp01((11f - s) / 6f);
        patchX = Mathf.FloorToInt(tileX / cell) - 2;
        patchZ = Mathf.FloorToInt(tileZ / cell) - 2;
        patch = Mathf.CeilToInt(across / cell) + 7;
        if (pH == null || pH.Length < patch * patch)
        {
            int n = patch * patch;
            pH = new float[n]; pSteep = new float[n];
        }
        hue = s > 11f ? 2 : 1;
        hueX = Mathf.FloorToInt(tileX / (cell * hue)) - 1;
        hueZ = Mathf.FloorToInt(tileZ / (cell * hue)) - 1;
        hues = Mathf.CeilToInt(across / (cell * hue)) + 4;
        if (pR == null || pR.Length < hues * hues)
        {
            int n = hues * hues;
            pR = new float[n]; pG = new float[n]; pB = new float[n]; pShade = new float[n];
        }
        foreach (var _ in Rows(PatchRow, patch, 6)) yield return null;
        foreach (var _ in Rows(HueRow, hues, 3)) yield return null;
        foreach (var _ in Rows(HeightRow, T, 8)) yield return null;
        foreach (var _ in Rows(PaintRow, T, 4)) yield return null;

        if (every > 0f) FindMark(tile);
        yield return null;
        foreach (var _ in Growths()) yield return null;
        Ways();
        yield return null;
        foreach (var _ in Places()) yield return null;
        foreach (var _ in Line()) yield return null;
    }

    void PatchRow(int z)
    {
        for (int x = 0; x < patch; x++)
        {
            int i = z * patch + x, gx = patchX + x, gz = patchZ + z;
            pH[i] = world.CellHeight(gx, gz);
            if (grainK <= 0f) continue;
            float ex = world.CellHeight(gx + 1, gz) - world.CellHeight(gx - 1, gz), ez = world.CellHeight(gx, gz + 1) - world.CellHeight(gx, gz - 1);
            pSteep[i] = Mathf.Min(1f, Mathf.Sqrt(ex * ex + ez * ez) / (2f * cell));
        }
    }

    void HueRow(int z)
    {
        const int reach = 7, slant = 5; // cells: about 220 m, a canyon's width
        for (int x = 0; x < hues; x++)
        {
            int i = z * hues + x, gx = (hueX + x) * hue, gz = (hueZ + z) * hue;
            float y = Dry(world.CellHeight(gx, gz));
            Color c = world.CellTint(gx, gz) * gain;
            pR[i] = c.r; pG[i] = c.g; pB[i] = c.b;
            // Lower than its surroundings: a canyon floor. Higher: a rim.
            float around = (Dry(world.CellHeight(gx + reach, gz)) + Dry(world.CellHeight(gx - reach, gz)) + Dry(world.CellHeight(gx, gz + reach)) + Dry(world.CellHeight(gx, gz - reach)) +
                            Dry(world.CellHeight(gx + slant, gz + slant)) + Dry(world.CellHeight(gx - slant, gz + slant)) +
                            Dry(world.CellHeight(gx + slant, gz - slant)) + Dry(world.CellHeight(gx - slant, gz - slant))) * 0.125f;
            float sunk = (around - y) / 60f;
            pShade[i] = sunk > 0f ? 1f - 0.32f * Mathf.Min(1f, sunk) : 1f + 0.2f * Mathf.Min(1f, -sunk);
        }
    }

    float Dry(float h) => wet && h < 0f ? 0f : h;

    readonly float[][] lines = new float[4][]; // scratch rows
    float[] Scratch(int i)
    {
        if (lines[i] == null || lines[i].Length < patch) lines[i] = new float[patch + 64];
        return lines[i];
    }

    void HeightRow(int j)
    {
        float v = (tileZ + (j - 0.5f) * s) / cell - patchZ;
        int v0 = (int)v;
        float f = v - v0, a, b, c, d;
        Weights(f, out a, out b, out c, out d);
        float[] line = Scratch(0), steep = Scratch(1);
        int r = v0 * patch;
        for (int x = 0; x < patch; x++)
        {
            line[x] = pH[r - patch + x] * a + pH[r + x] * b + pH[r + patch + x] * c + pH[r + patch * 2 + x] * d;
            steep[x] = pSteep[r + x] + (pSteep[r + patch + x] - pSteep[r + x]) * f;
        }
        float nz = (tileZ + (j - 0.5f) * s) / noiseStep;
        for (int i = 0; i < T; i++)
        {
            float u = (tileX + (i - 0.5f) * s) / cell - patchX;
            int u0 = (int)u;
            float g = u - u0;
            Weights(g, out a, out b, out c, out d);
            float h = line[u0 - 1] * a + line[u0] * b + line[u0 + 1] * c + line[u0 + 2] * d;
            int k = j * T + i;
            tH[k] = h;
            if (wet && h < 0f) { tD[k] = 0f; continue; }
            if (grainK > 0f)
            {
                float st = steep[u0] + (steep[u0 + 1] - steep[u0]) * g, nx = (tileX + (i - 0.5f) * s) / noiseStep;
                h += (Noise(nx, nz) * (1.6f + 26f * st) + Noise(nx * 4f, nz * 4f) * (0.5f + 5f * st)) * grainK;
            }
            tD[k] = h;
        }
    }

    static float Noise(float x, float z)
    {
        int x0 = Mathf.FloorToInt(x), z0 = Mathf.FloorToInt(z);
        float fx = x - x0, fz = z - z0;
        const int M = NoiseSize - 1;
        int r0 = (z0 & M) * NoiseSize, r1 = (z0 + 1 & M) * NoiseSize, c0 = x0 & M, c1 = x0 + 1 & M;
        float a = noise[r0 + c0], b = noise[r1 + c0];
        a += (noise[r0 + c1] - a) * fx;
        b += (noise[r1 + c1] - b) * fx;
        return a + (b - a) * fz;
    }

    static void Weights(float t, out float a, out float b, out float c, out float d)
    {
        float t2 = t * t, t3 = t2 * t;
        a = -0.5f * t3 + t2 - 0.5f * t;
        b = 1.5f * t3 - 2.5f * t2 + 1f;
        c = -1.5f * t3 + 2f * t2 + 0.5f * t;
        d = 0.5f * t3 - 0.5f * t2;
    }

    void PaintRow(int j)
    {
        float wideCell = cell * hue, v = (tileZ + (j - 0.5f) * s) / wideCell - hueZ;
        int v0 = (int)v, r = v0 * hues;
        float f = v - v0;
        float[] lr = Scratch(0), lg = Scratch(1), lb = Scratch(2), ls = Scratch(3);
        for (int x = 0; x < hues; x++)
        {
            int k = r + x, m = k + hues;
            lr[x] = pR[k] + (pR[m] - pR[k]) * f;
            lg[x] = pG[k] + (pG[m] - pG[k]) * f;
            lb[x] = pB[k] + (pB[m] - pB[k]) * f;
            ls[x] = pShade[k] + (pShade[m] - pShade[k]) * f;
        }
        int up = j < T - 1 ? T : 0, down = j > 0 ? T : 0;
        float perZ = 1f / (((up + down) / T) * s), patchSize = cell * CoarseField.Stride;
        float cv = (tileZ + (j - 0.5f) * s) / patchSize;
        int cz = Mathf.FloorToInt(cv), cz0 = Mod(cz, coarse) * coarse, cz1 = Mod(cz + 1, coarse) * coarse;
        cv -= cz;
        for (int i = 0; i < T; i++)
        {
            float u = (tileX + (i - 0.5f) * s) / wideCell - hueX;
            int u0 = (int)u, k = j * T + i;
            float g = u - u0;
            float red = lr[u0] + (lr[u0 + 1] - lr[u0]) * g, green = lg[u0] + (lg[u0 + 1] - lg[u0]) * g,
                  blue = lb[u0] + (lb[u0 + 1] - lb[u0]) * g, shade = ls[u0] + (ls[u0 + 1] - ls[u0]) * g;

            int e = i < T - 1 ? 1 : 0, w = i > 0 ? 1 : 0;
            float perX = 1f / ((e + w) * s);
            // Light from the north-west, slopes drawn steeper than they are.
            float gx = (tD[k + e] - tD[k - w]) * perX * 2.4f, gz = (tD[k + up] - tD[k - down]) * perZ * 2.4f;
            float lit = (0.7071f + (gx - gz) * 0.5f) / (0.7071f * Mathf.Sqrt(1f + gx * gx + gz * gz));
            lit = Mathf.Clamp(lit, 0.32f, 1.42f) * shade;
            red *= lit; green *= lit; blue *= lit;

            // How the real ground slopes, for lines drawn at one width.
            float h = tH[k], hx = (tH[k + e] - tH[k - w]) * perX, hz = (tH[k + up] - tH[k - down]) * perZ;
            float slope = Mathf.Sqrt(hx * hx + hz * hz), run = Mathf.Max(slope, 0.004f) * s; // metres climbed per texel
            if (wet && h < 0.6f * run)
            {
                float deep = Mathf.Clamp01(-h / 24f), under = Mathf.Clamp01(-h / run + 0.5f);
                float l = Mathf.Lerp(1.12f, 0.58f, deep);
                // Bright shallows hugging the shore, then a line for the shore itself.
                float shallow = Mathf.Clamp01(1f + h / 3.5f) * 0.32f;
                red   = Mathf.Lerp(red,   liquid.r * l + shallow * 0.55f, under);
                green = Mathf.Lerp(green, liquid.g * l + shallow * 0.6f, under);
                blue  = Mathf.Lerp(blue,  liquid.b * l + shallow * 0.55f, under);
                float line = Mathf.Clamp01(1.1f - Mathf.Abs(h) / run) * 0.4f;
                red *= 1f - line; green *= 1f - line; blue *= 1f - line;
            }
            else if (every > 0f && slope > 0.012f)
            {
                float q = h / every, whole = Mathf.Round(q), off = Mathf.Abs(q - whole) * every / run; // texels from the line
                bool thick = Heavy(whole);
                // Where they would run together only the heavy ones are drawn.
                float room = every / run, dark = thick ? 0.42f : 0.26f * Mathf.Clamp01((room - 2.5f) / 2.5f);
                if (thick) dark *= Mathf.Clamp01((room * 4f - 3f) / 4f);
                dark *= Mathf.Clamp01((thick ? 1.15f : 0.85f) - off);
                red *= 1f - dark; green *= 1f - dark; blue *= 1f - dark;
            }

            // A dashed line where one country becomes another.
            float cu = (tileX + (i - 0.5f) * s) / patchSize;
            int cx = Mathf.FloorToInt(cu), c0 = Mod(cx, coarse), c1 = Mod(cx + 1, coarse);
            byte p = whose[cz0 + c0], p1 = whose[cz0 + c1], m0 = whose[cz1 + c0], m1 = whose[cz1 + c1];
            if (p != p1 || p != m0 || p != m1)
            {
                cu -= cx;
                float wp = (1f - cu) * (1f - cv), wq = cu * (1f - cv), wm = (1f - cu) * cv, wn = cu * cv;
                byte me = cv < 0.5f ? (cu < 0.5f ? p : p1) : (cu < 0.5f ? m0 : m1);
                float mine = (p == me ? wp : 0f) + (p1 == me ? wq : 0f) + (m0 == me ? wm : 0f) + (m1 == me ? wn : 0f);
                float away = Mathf.Abs(mine - 0.5f) * patchSize / s;
                float dash = (i + j) % 9 < 5 ? Mathf.Clamp01((s > 16f ? 1.1f : 1.5f) - away) * 0.42f : 0f;
                red += (1f - red) * dash; green += (0.97f - green) * dash; blue += (0.9f - blue) * dash;
            }
            buf[k] = new Color32(Byte(red), Byte(green), Byte(blue), 255);
        }
    }

    // Every hundred metres, or every fifty when lines are ten apart.
    bool Heavy(float whole) => Mathf.RoundToInt(whole) % (every > 40f ? 2 : every > 20f ? 4 : 5) == 0;

    static byte Byte(float v) => v <= 0f ? (byte)0 : v >= 1f ? (byte)255 : (byte)(v * 255f + 0.5f);

    // Somewhere on a heavy contour, near the middle, with room for a number.
    void FindMark(Tile t)
    {
        float best = float.MaxValue;
        for (int j = 40; j < T - 40; j += 2)
            for (int i = 40; i < T - 40; i++)
            {
                int k = j * T + i;
                float h = tH[k];
                if (h < every) continue;
                float q = h / every, whole = Mathf.Round(q);
                if (!Heavy(whole)) continue;
                float hx = (tH[k + 3] - tH[k - 3]) / (6f * s), hz = (tH[k + T * 3] - tH[k - T * 3]) / (6f * s), slope = Mathf.Sqrt(hx * hx + hz * hz);
                if (slope < 0.03f || Mathf.Abs(q - whole) * every > slope * s) continue;
                if (every / (slope * s) < 5f) continue; // too crowded to write on
                float dx = i - T * 0.5f, dz = j - T * 0.5f, d = dx * dx + dz * dz;
                if (d >= best) continue;
                Vector2 at = new Vector2(tileX + (i - 0.5f) * s, tileZ + (j - 0.5f) * s);
                if (world.TownAt(World(at), 40f) != null) continue;
                best = d;
                t.mark = at;
                // Along the line, never upside down. GUI angles run clockwise.
                float a = Mathf.Atan2(hx, hz) * Mathf.Rad2Deg;
                if (a > 90f) a -= 180f; else if (a < -90f) a += 180f;
                t.tilt = a;
                t.text = Mathf.RoundToInt(whole * every).ToString();
            }
    }

    // ── Things drawn on the ground, in texels of the tile being baked ────────

    void Blend(int i, float r, float g, float b, float a)
    {
        if (a <= 0f) return;
        if (a > 1f) a = 1f;
        Color32 c = buf[i];
        buf[i] = new Color32((byte)(c.r + (Mathf.Clamp01(r) * 255f - c.r) * a), (byte)(c.g + (Mathf.Clamp01(g) * 255f - c.g) * a),
                             (byte)(c.b + (Mathf.Clamp01(b) * 255f - c.b) * a), 255);
    }

    // Texel coordinates of a place, of whichever copy is nearest this tile.
    Vector2 Texel(Vector2 metres)
    {
        Vector2 mid = new Vector2(tileX + across * 0.5f, tileZ + across * 0.5f);
        return Flat(metres - mid) / s + new Vector2(T * 0.5f, T * 0.5f);
    }

    static bool Near(Vector2 p, float r) => p.x > -r && p.y > -r && p.x < T + r && p.y < T + r;

    void Disc(Vector2 c, float r, Color col, float alpha, float soft = 1f)
    {
        int x0 = Mathf.Max(0, (int)(c.x - r - soft)), x1 = Mathf.Min(T - 1, (int)(c.x + r + soft));
        int z0 = Mathf.Max(0, (int)(c.y - r - soft)), z1 = Mathf.Min(T - 1, (int)(c.y + r + soft));
        for (int z = z0; z <= z1; z++)
            for (int x = x0; x <= x1; x++)
            {
                float dx = x + 0.5f - c.x, dz = z + 0.5f - c.y;
                Blend(z * T + x, col.r, col.g, col.b, Mathf.Clamp01((r - Mathf.Sqrt(dx * dx + dz * dz)) / soft + 0.5f) * alpha);
            }
    }

    void Hoop(Vector2 c, float r, float half, Color col, float alpha)
    {
        int x0 = Mathf.Max(0, (int)(c.x - r - half - 1f)), x1 = Mathf.Min(T - 1, (int)(c.x + r + half + 1f));
        int z0 = Mathf.Max(0, (int)(c.y - r - half - 1f)), z1 = Mathf.Min(T - 1, (int)(c.y + r + half + 1f));
        for (int z = z0; z <= z1; z++)
            for (int x = x0; x <= x1; x++)
            {
                float dx = x + 0.5f - c.x, dz = z + 0.5f - c.y;
                Blend(z * T + x, col.r, col.g, col.b, Mathf.Clamp01(half + 0.5f - Mathf.Abs(Mathf.Sqrt(dx * dx + dz * dz) - r)) * alpha);
            }
    }

    // A box `along` its own way and `wide` across it, from the middle.
    void Block(Vector2 c, Vector2 way, float along, float wide, Color col, float alpha)
    {
        float r = along + wide + 1f;
        int x0 = Mathf.Max(0, (int)(c.x - r)), x1 = Mathf.Min(T - 1, (int)(c.x + r));
        int z0 = Mathf.Max(0, (int)(c.y - r)), z1 = Mathf.Min(T - 1, (int)(c.y + r));
        for (int z = z0; z <= z1; z++)
            for (int x = x0; x <= x1; x++)
            {
                float dx = x + 0.5f - c.x, dz = z + 0.5f - c.y;
                float a = Mathf.Abs(dx * way.x + dz * way.y) - along, b = Mathf.Abs(dz * way.x - dx * way.y) - wide;
                Blend(z * T + x, col.r, col.g, col.b, Mathf.Clamp01(0.5f - Mathf.Max(a, b)) * alpha);
            }
    }

    // A strip from a, `d` long. `period` > 0: dashes, `on` of it inked, counted from `phase`.
    // `ground`: roads stay out of the water and go to dots up a cliff.
    void Strip(Vector2 a, Vector2 d, float half, Color col, float alpha, float period, float on, float phase, bool ground)
    {
        float len = d.magnitude;
        if (len < 0.001f) return;
        Vector2 way = d / len;
        float reach = half + 1f;
        // Cut to the tile first: a road can be a hundred tiles long.
        float t0 = 0f, t1 = len;
        for (int k = 0; k < 2; k++)
        {
            float o = k == 0 ? a.x : a.y, w = k == 0 ? way.x : way.y;
            if (Mathf.Abs(w) < 1e-4f) { if (o < -reach || o > T + reach) return; continue; }
            float p = (-reach - o) / w, q = (T + reach - o) / w;
            t0 = Mathf.Max(t0, Mathf.Min(p, q));
            t1 = Mathf.Min(t1, Mathf.Max(p, q));
        }
        if (t0 >= t1) return;
        Vector2 m = a + way * t0, n = a + way * t1;
        int z0 = Mathf.Max(0, (int)(Mathf.Min(m.y, n.y) - reach)), z1 = Mathf.Min(T - 1, (int)(Mathf.Max(m.y, n.y) + reach));
        for (int z = z0; z <= z1; z++)
        {
            // Only as much of the row as the strip crosses.
            float lo = Mathf.Min(m.x, n.x), hi = Mathf.Max(m.x, n.x);
            if (Mathf.Abs(way.y) > 0.01f)
            {
                float u0 = a.x + (z + 0.5f - reach - a.y) / way.y * way.x, u1 = a.x + (z + 0.5f + reach - a.y) / way.y * way.x;
                lo = Mathf.Max(lo, Mathf.Min(u0, u1));
                hi = Mathf.Min(hi, Mathf.Max(u0, u1));
            }
            int x0 = Mathf.Max(0, (int)(lo - reach)), x1 = Mathf.Min(T - 1, (int)(hi + reach));
            for (int x = x0; x <= x1; x++)
            {
                float dx = x + 0.5f - a.x, dz = z + 0.5f - a.y, along = dx * way.x + dz * way.y;
                float off = Mathf.Abs(dz * way.x - dx * way.y);
                if (along < -0.5f || along > len + 0.5f) continue;
                float k = Mathf.Clamp01(half + 0.5f - off) * alpha;
                if (k <= 0f) continue;
                int i = z * T + x;
                if (period > 0f && Mathf.Repeat(along + phase, period) > on) continue;
                if (ground)
                {
                    float h = tH[i];
                    if (wet && h < 0.5f) continue;
                    float hx = tH[z * T + Mathf.Min(T - 1, x + 1)] - tH[z * T + Mathf.Max(0, x - 1)], hz = tH[Mathf.Min(T - 1, z + 1) * T + x] - tH[Mathf.Max(0, z - 1) * T + x];
                    if (hx * hx + hz * hz > s * s * 0.5f && Mathf.Repeat(along, 6f) > 2.5f) continue;
                }
                Blend(i, col.r, col.g, col.b, k);
            }
        }
    }

    void Ways()
    {
        for (int pass = 0; pass < 2; pass++) // every casing first, so crossings join up
            foreach (var r in roads)
            {
                // By its middle: that is the copy the whole road is near.
                Vector2 d = r.d / s, a = Texel(r.a + r.d * 0.5f) - d * 0.5f;
                if (s > 16f)
                {
                    if (pass == 1 && (r.major || s < 30f)) Strip(a, d, r.major ? 0.45f : 0.15f, trail, r.major ? 0.55f : 0.4f, 0f, 0f, 0f, true);
                    continue;
                }
                float half = Mathf.Max(r.major ? 4.5f / s : 3f / s, r.major ? 1.15f : 0.7f);
                if (pass == 0) Strip(a, d, half + 1f, ink, r.major ? 0.5f : 0.3f, 0f, 0f, 0f, true);
                else Strip(a, d, half, trail, r.major ? 0.95f : 0.75f, 0f, 0f, 0f, true);
            }
    }

    // The railway: a dark line with light sleepers, the same width at every zoom.
    IEnumerable Line()
    {
        float half = s > 16f ? 1.1f : s > 5f ? 1.9f : 2.5f, dash = s > 16f ? 5f : 11f;
        int seen = 0;
        for (int pass = 0; pass < 2; pass++)
            foreach (var r in rails)
            {
                if (++seen % 150 == 0) yield return null;
                Vector2 a = Texel(r.a), d = r.d / s;
                if (!Near(a, d.magnitude + 4f)) continue;
                if (!r.major) { if (pass == 1) Strip(a, d, 0.5f, ink, 0.5f, 5f, 2f, 0f, false); continue; } // a span down
                if (pass == 0) Strip(a, d, half, ink, 0.95f, 0f, 0f, 0f, false);
                else Strip(a, d, half * 0.5f, RailCol, 1f, dash, dash * 0.55f, r.along / s, false);
            }
    }

    static float Chance(int x, int z, int salt)
    {
        int h = x * 374761393 + z * 668265263 + salt * 1442695041;
        h = (h ^ (h >> 13)) * 1274126177;
        return ((h ^ (h >> 16)) & 0xFFFF) / 65536f;
    }

    // Towns as they are laid out (Settlement.Layout): rings of lots cut by a
    // cross of avenues. Which lots are empty is a guess; the streets are true.
    IEnumerable Places()
    {
        int seen = 0;
        for (int n = 0; n < world.Towns.Count; n++)
        {
            var t = world.Towns[n];
            Vector2 c = Texel(t.Home);
            float R = t.Radius / s;
            if (!Near(c, R + 6f)) continue;
            bool great = t.Size == Settlement.Rank.Capital || t.Size == Settlement.Rank.City, village = t.Size == Settlement.Rank.Village;
            if (s > 16f)
            {
                if (village) continue;
                Disc(c, R + 1f, ink, 0.45f);
                Disc(c, R, pad, 0.9f);
                continue;
            }
            Disc(c + new Vector2(1f, -1f), R + 14f / s, ink, 0.35f, 2f);
            Disc(c, R + 12f / s, pad, village ? 0.7f : 0.94f);
            if (R > 60f) yield return null;
            Hoop(c, R + 12f / s, 0.6f, ink, 0.55f);
            float street = great ? 13f : 9f, half = (village ? 3f : street * 0.62f) / s;
            Color paved = Color.Lerp(pad, ink, 0.42f);
            for (int q = 0; q < 2; q++)
                Block(c, q == 0 ? Vector2.right : Vector2.up, R + 12f / s, Mathf.Max(half, 0.6f), paved, 0.8f);
            if (s < 9f)
            {
                float lot = great ? 34f : 27f;
                bool district = t.Size == Settlement.Rank.District;
                for (float r = great ? 62f : village ? 34f : 42f; r < t.Radius - (great ? 22f : 12f); r += lot)
                {
                    int lots = Mathf.FloorToInt(2f * Mathf.PI * r / lot);
                    for (int i = 0; i < lots; i++)
                    {
                        float a = i / (float)lots * Mathf.PI * 2f;
                        if (Mathf.Abs(Mathf.Sin(a * 2f)) * r * 0.5f < street) continue;
                        if (Chance(i, (int)r, n) < (ruined ? 0.35f : 0.12f)) continue;
                        var way = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                        Vector2 at = c + way * (r / s);
                        if (!Near(at, 24f / s)) continue;
                        float size = Mathf.Lerp(1.15f, 0.8f, r / t.Radius) * (0.8f + 0.35f * Chance(i, (int)r, n + 991));
                        bool high = Chance(i, (int)r, n + 313) < Mathf.Lerp(great ? 1.1f : district ? 1f : village ? 0f : 0.6f, 0f, r / t.Radius);
                        float L = lot * 0.33f * size / s, W = lot * 0.27f * size / s, drop = (high ? 9f : 4f) / s;
                        Block(at + new Vector2(drop, -drop) * 0.7f, way, L, W, ink, 0.5f);
                        Color roof = high ? tall : Color.Lerp(roofs, tall, Chance(i, (int)r, n + 77) * 0.35f);
                        Block(at, way, L, W, roof, 1f);
                    }
                    if (R > 60f) yield return null;
                }
                float hall = (great ? 24f : village ? 8f : 15f) / s;
                Disc(c + new Vector2(6f, -6f) / s, hall, ink, 0.5f);
                Disc(c, hall, tall, 1f);
                Hoop(c, hall * 0.6f, 0.6f, ink, 0.45f);
            }
            if (++seen % 2 == 0) yield return null;
        }
        if (s > 16f) yield break;
        // The levelled pad of a site that has been found: something is there.
        foreach (var site in world.Sites)
        {
            Vector2 c = Texel(site.Home);
            if (Near(c, site.Radius / s + 4f)) Hoop(c, site.Radius / s, 0.7f, trail, 0.5f);
        }
    }

    // ── What grows, as a mapmaker draws it ───────────────────────────────────

    enum Symbol { None, Crown, Cone, Tuft }

    static Symbol Look(Growth g, out Color c, out float size)
    {
        size = 1f;
        switch (g)
        {
            case Growth.Forest:    c = new Color(0.16f, 0.36f, 0.14f); return Symbol.Crown;
            case Growth.Grass:     c = new Color(0.28f, 0.46f, 0.18f); size = 0.85f; return Symbol.Crown;
            case Growth.Reeds:     c = new Color(0.62f, 0.66f, 0.32f); return Symbol.Tuft;
            case Growth.Heath:     c = new Color(0.47f, 0.33f, 0.45f); size = 0.7f; return Symbol.Crown;
            case Growth.Pines:     c = new Color(0.15f, 0.33f, 0.27f); return Symbol.Cone;
            case Growth.IceBlades: c = new Color(0.8f, 0.94f, 1f); size = 0.8f; return Symbol.Cone;
            case Growth.Seracs:    c = new Color(0.62f, 0.84f, 1f); size = 1.2f; return Symbol.Cone;
            case Growth.Vents:     c = new Color(0.3f, 0.3f, 0.34f); size = 0.8f; return Symbol.Crown;
            case Growth.Cactus:    c = new Color(0.36f, 0.48f, 0.22f); size = 0.6f; return Symbol.Crown;
            case Growth.Spires:    c = new Color(0.68f, 0.36f, 0.2f); size = 1.1f; return Symbol.Cone;
            case Growth.Scrap:     c = new Color(0.42f, 0.33f, 0.3f); size = 0.8f; return Symbol.Cone;
            case Growth.LavaVents: c = new Color(1f, 0.5f, 0.12f); size = 0.6f; return Symbol.Crown;
            case Growth.Charred:   c = new Color(0.17f, 0.13f, 0.13f); size = 0.8f; return Symbol.Cone;
            case Growth.Sulphur:   c = new Color(0.82f, 0.74f, 0.25f); size = 0.8f; return Symbol.Crown;
            case Growth.Chimes:    c = new Color(0.45f, 0.85f, 0.75f); size = 0.7f; return Symbol.Tuft;
            case Growth.Crystals:  c = new Color(0.72f, 0.62f, 1f); return Symbol.Cone;
            case Growth.Glowcaps:  c = new Color(0.35f, 0.82f, 0.85f); return Symbol.Crown;
            case Growth.Lamps:     c = new Color(0.95f, 0.9f, 0.55f); size = 0.6f; return Symbol.Crown;
            case Growth.Glass:     c = new Color(0.16f, 0.16f, 0.22f); return Symbol.Cone;
            case Growth.Petrified: c = new Color(0.55f, 0.53f, 0.5f); return Symbol.Cone;
            default: c = Color.black; return Symbol.None;
        }
    }

    IEnumerable Growths()
    {
        if (s > 24f) yield break; // from out there the ground's own colour says it
        // A symbol every few texels, whatever that is in metres: this is a chart.
        int n = Mathf.RoundToInt(loop / Mathf.Max(24f, 6f * s));
        float gap = loop / n, step = gap / s;
        int count = Mathf.CeilToInt(T / step) + 2, x0 = Mathf.FloorToInt((tileX - s) / gap) - 1, z0 = Mathf.FloorToInt((tileZ - s) / gap) - 1;
        for (int j = count; j >= 0; j--) // north to south: what stands in front is drawn last
        {
            for (int i = 0; i <= count; i++)
            {
                int gx = Mod(x0 + i, n), gz = Mod(z0 + j, n);
                float a = Chance(gx, gz, 1), b = Chance(gx, gz, 2), c = Chance(gx, gz, 3);
                Vector2 at = new Vector2(x0 + i + 0.1f + 0.8f * a, z0 + j + 0.1f + 0.8f * b) * gap;
                Vector3 there = World(at);
                var land = world.BiomeAt(there, c);
                Color col;
                float size;
                var form = Look(land.growth, out col, out size);
                // Forests close up, meadows keep a tree here and there.
                if (form == Symbol.None || Chance(gx, gz, 4) > land.thick * land.thick * 0.085f + land.thick * 0.06f) continue;
                float h = world.HeightAt(there);
                if (world.Wet && h < (form == Symbol.Tuft ? 0.05f : 1.5f) || world.Trodden(there) || world.TownAt(there, 14f) != null || world.SiteAt(there, 0f) != null) continue;
                Vector2 p = (at - new Vector2(tileX, tileZ)) / s + Vector2.one; // the border texel
                float r = Mathf.Clamp(9f / s, 1.5f, 6.5f) * size * (0.75f + 0.5f * Chance(gx, gz, 5));
                float hue = 0.85f + 0.3f * Chance(gx, gz, 6);
                Grow(form, p, r, new Color(col.r * hue, col.g * hue, col.b * hue));
            }
            if (j % 3 == 0) yield return null;
        }
    }

    void Grow(Symbol form, Vector2 p, float r, Color c)
    {
        if (!Near(p, r * 2f)) return;
        if (form == Symbol.Tuft)
        {
            for (int i = -1; i <= 1; i++)
                Strip(p + new Vector2(i * r * 0.5f, 0f), new Vector2(i * r * 0.3f, r * (i == 0 ? 1.3f : 0.9f)), 0.35f, c, 0.8f, 0f, 0f, 0f, false);
            return;
        }
        Disc(p + new Vector2(r * 0.5f, -r * 0.45f), r, ink, 0.32f, 1.5f);
        if (form == Symbol.Crown)
        {
            Disc(p, r, c, 0.95f);
            if (r > 2f) Disc(p + new Vector2(-r * 0.28f, r * 0.28f), r * 0.55f, new Color(c.r * 1.45f, c.g * 1.4f, c.b * 1.4f), 0.75f, 1.6f);
            return;
        }
        // A little peak, lit side and dark side.
        int x0 = Mathf.Max(0, (int)(p.x - r)), x1 = Mathf.Min(T - 1, (int)(p.x + r));
        int z0 = Mathf.Max(0, (int)(p.y - r * 0.7f)), z1 = Mathf.Min(T - 1, (int)(p.y + r * 1.5f));
        for (int z = z0; z <= z1; z++)
            for (int x = x0; x <= x1; x++)
            {
                float dx = x + 0.5f - p.x, up = (z + 0.5f - p.y + r * 0.7f) / (r * 2.2f);
                float cover = Mathf.Clamp01((1f - up) * r * 0.85f - Mathf.Abs(dx) + 0.5f) * Mathf.Clamp01(up * r * 2.2f + 0.5f), l = dx < 0f ? 1.3f : 0.72f;
                Blend(z * T + x, c.r * l, c.g * l, c.b * l, cover * 0.95f);
            }
    }

    void OnDestroy()
    {
        foreach (var t in tiles.Values) if (t.tex != null) Destroy(t.tex);
        if (beamMat != null) Destroy(beamMat);
        if (beamMesh != null) Destroy(beamMesh);
        if (beamTex != null) Destroy(beamTex);
        if (shown == this) shown = null;
    }

    // ── Marks and lettering, made once ───────────────────────────────────────

    static Texture2D arrow, chevron, square, city, star, job, hoop, dot, target, station, query, peak, pinArt, north, rail, road;
    static Texture2D[] siteArt, markArt;
    static GUIStyle big, bigLeft, small, tiny, wide, fine, faint;

    static void BuildArt()
    {
        if (big != null) return;
        big = new GUIStyle(HudSkin.Value) { fontSize = 20, alignment = TextAnchor.MiddleCenter, wordWrap = false };
        bigLeft = new GUIStyle(HudSkin.Value) { fontSize = 22 };
        bigLeft.normal.textColor = HudSkin.Cyan;
        small = new GUIStyle(big) { fontSize = 14 };
        fine = new GUIStyle(HudSkin.Label) { fontSize = 12, alignment = TextAnchor.MiddleCenter, wordWrap = false };
        tiny = new GUIStyle(HudSkin.Label) { fontSize = 15, wordWrap = false };
        faint = new GUIStyle(tiny) { fontSize = 12, alignment = TextAnchor.MiddleLeft };
        faint.normal.textColor = new Color(0.72f, 0.88f, 0.95f, 0.85f);
        wide = new GUIStyle(HudSkin.Label) { fontSize = 17, fontStyle = FontStyle.Italic, alignment = TextAnchor.MiddleCenter, wordWrap = false };
        for (int i = 0; i < 26; i++) { letters[i] = ((char)('A' + i)).ToString(); numbers[i] = (i + 1).ToString(); }

        arrow   = Glyph(p => Poly(p, 0f, 0.8f, 0.6f, -0.7f, 0f, -0.36f, -0.6f, -0.7f));
        chevron = Glyph(p => Poly(p, 0f, 0.65f, 0.7f, -0.45f, -0.7f, -0.45f));
        square  = Glyph(p => Mathf.Max(Mathf.Abs(p.x), Mathf.Abs(p.y)) - 0.6f);
        city    = Glyph(p => { float d = Mathf.Max(Mathf.Abs(p.x), Mathf.Abs(p.y)); return Mathf.Min(d - 0.32f, Mathf.Abs(d - 0.66f) - 0.1f); });
        star    = Glyph(p => Poly(p, 0f, 0.82f, 0.21f, 0.27f, 0.78f, 0.25f, 0.34f, -0.1f, 0.48f, -0.66f, 0f, -0.35f, -0.48f, -0.66f, -0.34f, -0.1f, -0.78f, 0.25f, -0.21f, 0.27f));
        job     = Glyph(p => { float d = (Mathf.Abs(p.x) + Mathf.Abs(p.y)) * 0.7071f; return Mathf.Max(d - 0.55f, 0.14f - Mathf.Max(Mathf.Abs(p.x) * 1.6f, Mathf.Abs(p.y) * 0.5f) + (p.y > -0.18f && p.y < -0.08f ? -1f : 0f)); });
        hoop    = Glyph(p => Mathf.Abs(p.magnitude - 0.58f) - 0.14f);
        dot     = Glyph(p => p.magnitude - 0.6f);
        target  = Glyph(p => Mathf.Min(p.magnitude - 0.24f, Mathf.Abs(p.magnitude - 0.68f) - 0.09f));
        station = Glyph(p => Mathf.Max(Box(p, 0f, 0f, 0.62f, 0.62f), -Mathf.Min(Box(p, 0f, 0.2f, 0.4f, 0.17f), Mathf.Min(Box(p, -0.26f, -0.3f, 0.1f, 0.1f), Box(p, 0.26f, -0.3f, 0.1f, 0.1f)))));
        query   = Glyph(p => Mathf.Min(Mathf.Min(p.y > 0.28f || p.x > 0f && p.y > 0.05f ? Mathf.Abs((p - new Vector2(0f, 0.32f)).magnitude - 0.32f) - 0.12f : 9f,
                                                 Rod(p, 0.04f, 0f, 0f, -0.22f, 0.12f)), (p - new Vector2(0f, -0.62f)).magnitude - 0.15f));
        peak    = Glyph(p => Poly(p, 0f, 0.6f, 0.65f, -0.5f, -0.65f, -0.5f));
        pinArt  = Glyph(p => Mathf.Max(Mathf.Min((p - new Vector2(0f, 0.3f)).magnitude - 0.48f, Poly(p, 0f, -0.86f, 0.42f, 0.08f, -0.42f, 0.08f)), 0.18f - (p - new Vector2(0f, 0.3f)).magnitude));
        // A needle over an N.
        north   = Glyph(p => Mathf.Min(Poly(p, 0f, 0.92f, 0.3f, 0.12f, 0f, 0.3f, -0.3f, 0.12f),
                             Mathf.Min(Rod(p, -0.24f, -0.75f, -0.24f, -0.12f, 0.07f), Mathf.Min(Rod(p, 0.24f, -0.75f, 0.24f, -0.12f, 0.07f), Rod(p, -0.24f, -0.12f, 0.24f, -0.75f, 0.07f)))));
        rail    = Glyph(p => Mathf.Max(Box(p, 0f, 0f, 0.95f, 0.13f), 0.22f - Mathf.Repeat(p.x + 0.1f, 0.62f)));
        road    = Glyph(p => Box(p, 0f, 0f, 0.95f, 0.11f));

        siteArt = new Texture2D[11];
        siteArt[(int)Site.Kind.Windfarm] = Glyph(p => Mathf.Min(Mathf.Min(Rod(p, 0f, 0.15f, 0f, -0.8f, 0.08f), Rod(p, 0f, 0.15f, 0f, 0.8f, 0.11f)),
                                                      Mathf.Min(Rod(p, 0f, 0.15f, 0.58f, -0.2f, 0.11f), Rod(p, 0f, 0.15f, -0.58f, -0.2f, 0.11f))));
        siteArt[(int)Site.Kind.Solar]    = Glyph(p => Mathf.Max(Box(p, 0f, 0f, 0.74f, 0.52f), 0.06f - Mathf.Min(Mathf.Abs(p.y), Mathf.Min(Mathf.Abs(p.x - 0.25f), Mathf.Abs(p.x + 0.25f)))));
        siteArt[(int)Site.Kind.Mine]     = Glyph(p => Mathf.Min(Mathf.Min(Rod(p, -0.5f, -0.6f, 0.4f, 0.42f, 0.09f), Rod(p, 0.5f, -0.6f, -0.4f, 0.42f, 0.09f)),
                                                      Mathf.Min(Rod(p, 0.16f, 0.66f, 0.66f, 0.2f, 0.15f), Rod(p, -0.16f, 0.66f, -0.66f, 0.2f, 0.15f))));
        siteArt[(int)Site.Kind.Wreck]    = Glyph(p => Mathf.Min(Poly(p, -0.75f, -0.2f, -0.2f, 0.62f, 0.02f, 0.1f, -0.28f, -0.5f), Poly(p, 0.12f, 0.42f, 0.78f, 0.02f, 0.5f, -0.6f, -0.05f, -0.5f, 0.24f, -0.02f)));
        siteArt[(int)Site.Kind.Dishes]   = Glyph(p => { Vector2 q = new Vector2((p.x - p.y) * 0.7071f, (p.x + p.y) * 0.7071f);
                                                      return Mathf.Min(Mathf.Max((q - new Vector2(0f, 0.22f)).magnitude - 0.68f, q.y - 0.02f), Mathf.Min(Rod(p, 0f, 0f, 0.42f, 0.42f, 0.08f), Rod(p, -0.2f, -0.3f, 0f, -0.8f, 0.12f))); });
        siteArt[(int)Site.Kind.Colossus] = Glyph(p => Mathf.Min((p - new Vector2(0f, 0.56f)).magnitude - 0.24f, Poly(p, -0.46f, 0.22f, 0.46f, 0.22f, 0.3f, -0.78f, -0.3f, -0.78f)));
        siteArt[(int)Site.Kind.Temple]   = Glyph(p => Mathf.Min(Mathf.Min(Poly(p, 0f, 0.75f, 0.76f, 0.24f, -0.76f, 0.24f), Box(p, 0f, -0.62f, 0.72f, 0.12f)),
                                                      Mathf.Min(Box(p, 0f, -0.14f, 0.1f, 0.38f), Mathf.Min(Box(p, 0.46f, -0.14f, 0.1f, 0.38f), Box(p, -0.46f, -0.14f, 0.1f, 0.38f)))));
        siteArt[(int)Site.Kind.Tether]   = Glyph(p => Mathf.Min(Mathf.Min(Rod(p, 0f, 0.85f, 0f, -0.7f, 0.07f), Poly(p, 0f, -0.2f, 0.5f, -0.78f, -0.5f, -0.78f)), Mathf.Abs((p - new Vector2(0f, 0.32f)).magnitude - 0.3f) - 0.09f));
        siteArt[(int)Site.Kind.Farm]     = Glyph(p => Mathf.Min(Mathf.Min(Rod(p, 0f, -0.75f, 0f, 0.7f, 0.08f), Mathf.Min(Rod(p, 0f, 0.1f, 0.42f, 0.5f, 0.11f), Rod(p, 0f, 0.1f, -0.42f, 0.5f, 0.11f))),
                                                      Mathf.Min(Rod(p, 0f, -0.4f, 0.42f, 0f, 0.11f), Rod(p, 0f, -0.4f, -0.42f, 0f, 0.11f))));
        siteArt[(int)Site.Kind.Walker]   = Glyph(p => Mathf.Min(Mathf.Min(Box(p, -0.08f, 0.32f, 0.46f, 0.26f), Box(p, 0.56f, 0.42f, 0.18f, 0.14f)),
                                                      Mathf.Min(Mathf.Min(Rod(p, -0.38f, 0.1f, -0.56f, -0.72f, 0.09f), Rod(p, -0.14f, 0.1f, -0.1f, -0.72f, 0.09f)), Rod(p, 0.24f, 0.1f, 0.42f, -0.72f, 0.09f))));
        siteArt[(int)Site.Kind.Stones]   = Glyph(p => Mathf.Min(Mathf.Min(Box(p, -0.46f, -0.1f, 0.15f, 0.5f), Box(p, 0.46f, -0.1f, 0.15f, 0.5f)), Box(p, 0f, 0.52f, 0.68f, 0.14f)));
        markArt = new Texture2D[4];
        markArt[(int)Landmark.Shape.Arch]    = Glyph(p => p.y > -0.1f ? Mathf.Abs((p - new Vector2(0f, -0.1f)).magnitude - 0.56f) - 0.17f : Mathf.Min(Box(p, -0.56f, -0.4f, 0.17f, 0.32f), Box(p, 0.56f, -0.4f, 0.17f, 0.32f)));
        markArt[(int)Landmark.Shape.Pillars] = Glyph(p => Mathf.Min(Box(p, -0.46f, -0.22f, 0.15f, 0.44f), Mathf.Min(Box(p, 0f, 0.05f, 0.17f, 0.7f), Box(p, 0.46f, -0.32f, 0.15f, 0.34f))));
        markArt[(int)Landmark.Shape.Needle]  = Glyph(p => Poly(p, 0.05f, 0.88f, 0.36f, -0.7f, -0.36f, -0.7f));
        markArt[(int)Landmark.Shape.Bones]   = Glyph(p => Mathf.Min(Rod(p, -0.4f, -0.4f, 0.4f, 0.4f, 0.13f), Mathf.Min(Mathf.Min((p - new Vector2(0.34f, 0.58f)).magnitude, (p - new Vector2(0.58f, 0.34f)).magnitude),
                                                      Mathf.Min((p - new Vector2(-0.34f, -0.58f)).magnitude, (p - new Vector2(-0.58f, -0.34f)).magnitude)) - 0.2f));
    }

    static float Box(Vector2 p, float x, float y, float w, float h) => Mathf.Max(Mathf.Abs(p.x - x) - w, Mathf.Abs(p.y - y) - h);

    static float Rod(Vector2 p, float ax, float ay, float bx, float by, float r)
    {
        Vector2 a = new Vector2(ax, ay), e = new Vector2(bx, by) - a, w = p - a;
        return (w - e * Mathf.Clamp01(Vector2.Dot(w, e) / e.sqrMagnitude)).magnitude - r;
    }

    // Signed distance to a polygon given as x, y pairs.
    static float Poly(Vector2 p, params float[] v)
    {
        float d = float.MaxValue;
        bool inside = false;
        for (int i = 0, j = v.Length - 2; i < v.Length; j = i, i += 2)
        {
            var a = new Vector2(v[i], v[i + 1]);
            var b = new Vector2(v[j], v[j + 1]);
            Vector2 e = b - a, w = p - a;
            d = Mathf.Min(d, (w - e * Mathf.Clamp01(Vector2.Dot(w, e) / e.sqrMagnitude)).magnitude);
            if (a.y > p.y != b.y > p.y && p.x < e.x * (p.y - a.y) / e.y + a.x) inside = !inside;
        }
        return inside ? -d : d;
    }

    // White shape with a dark rim, so a tint reads on snow and on lava alike.
    // Shapes are drawn in -1..1, y up.
    static Texture2D Glyph(System.Func<Vector2, float> shape)
    {
        const int S = 48;
        var px = new Color[S * S];
        for (int y = 0; y < S; y++)
            for (int x = 0; x < S; x++)
            {
                float d = shape(new Vector2((x + 0.5f) / S * 2f - 1f, (y + 0.5f) / S * 2f - 1f)) * S * 0.5f;
                float fill = Mathf.Clamp01(0.5f - d), rim = Mathf.Clamp01((4f - d) * 0.5f) * 0.8f;
                px[y * S + x] = new Color(fill, fill, fill, Mathf.Max(fill, rim));
            }
        var t = new Texture2D(S, S, TextureFormat.RGBA32, true)
        { name = "Map glyph", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, hideFlags = HideFlags.HideAndDontSave };
        t.SetPixels(px);
        t.Apply(true, true);
        return t;
    }
}
