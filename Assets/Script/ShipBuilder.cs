using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// The ship on the stand in the shipyard: what the pilot sees, points at and
// turns round. YardEdit decides what an edit does, Shipyard draws the screen
// round it, Hotbar holds the blocks to build with.
//
// Mouse: LMB does what the tool says (drag for a row or a plate, wheel while
// dragging for a thicker one), RMB takes away, MMB picks a block up, and a drag
// that starts on empty sky turns the view. Touch: tap to act, drag to look, hold
// and drag for a plate, two fingers to move and zoom.
//
// The pointer walks the grid itself, so there is not one collider here, and only
// blocks that can be seen are drawn. That is what keeps a big hull quick.
public class ShipBuilder : MonoBehaviour
{
    public enum Tool { Build, Remove, Paint, Swap }

    public YardEdit Edit { get; private set; }
    public ShipBlueprint Blueprint => Edit.Ship;
    public BlockDef Selected => Hotbar.Hand;
    public Tool Using;
    public bool Tilting;                       // the balance panel is open: a click picks an engine
    public Vector3Int? Engine;                 // the one picked
    public Balance Balance { get; private set; }
    public int Facing = -1;                    // how the pilot turned the block, or -1 to let the yard choose
    public string Count { get; private set; } = ""; // what the drag would place, beside the pointer

    Camera cam;
    readonly Dictionary<Vector3Int, GameObject> objs = new Dictionary<Vector3Int, GameObject>();
    int seenVersion = -1;

    public void Init(ShipBlueprint blueprint, Camera camera)
    {
        Edit = new YardEdit(blueprint) { Changed = OnChanged };
        cam = camera;
        Dress();
        Weigh();
        Frame(true);
    }

    void OnDestroy()
    {
        foreach (var m in new[] { blue, red, amber }) OwnMesh.Free(m);
        foreach (var m in marks.Values) OwnMesh.Free(m);
        if (sample != null) OwnMesh.Free(sample);
        if (skin != null) skin.Free();
        if (cam != null) cam.nearClipPlane = 0.3f;
    }

    // ── The blocks ───────────────────────────────────────────────────────────

    static readonly Vector3Int[] faces =
    {
        new Vector3Int(1, 0, 0), new Vector3Int(-1, 0, 0), new Vector3Int(0, 1, 0),
        new Vector3Int(0, -1, 0), new Vector3Int(0, 0, 1), new Vector3Int(0, 0, -1),
    };

    // Shut in by whole blocks on every side: nobody can see it.
    bool Buried(Vector3Int p)
    {
        foreach (var f in faces)
        {
            BlockDef d;
            if (!Blueprint.Blocks.TryGetValue(p + f, out d) || !Shapes.Fits(d.type) || d.shape != Shape.Cube || Mats.Of(d.mat).alpha < 1f) return false;
        }
        return true;
    }

    // ── A capital ship is drawn as it is in flight, in chunks (HullSkin) ─────

    HullSkin skin;
    public HullSkin Skin => skin;
    GameObject stand;        // undoes the turn a skin gives itself: here the hull stays as built
    bool loose;              // the heading has moved: guns and engines are to be pointed again
    readonly List<Vector3Int> movers = new List<Vector3Int>();

    void Dress()
    {
        foreach (var go in objs.Values) OwnMesh.Free(go);
        objs.Clear();
        if (skin != null) { skin.Free(); OwnMesh.Free(stand); }
        skin = null;
        loose = false;
        if (!Blueprint.Big)
        {
            foreach (var kv in Blueprint.Blocks) if (!Buried(kv.Key)) CreateObj(kv.Key, kv.Value, false);
            return;
        }
        stand = new GameObject("Stand");
        stand.transform.SetParent(transform, false);
        stand.transform.localRotation = Quaternion.Inverse(HullBoxes.Skew(Blueprint));
        skin = new HullSkin(stand.transform, Blueprint, Faction.Player, Progression.CoreMark);
        skin.Finish();
        foreach (var kv in Blueprint.Blocks) if (Apart(kv.Value.type)) Head(kv.Key, kv.Value);
    }

    // The skin leaves guns that turn and legs that fold to others.
    static bool Apart(BlockType t) => t == BlockType.Turret || t == BlockType.Landing;
    void Head(Vector3Int p, BlockDef d)
    {
        CreateObj(p, d, false);
        foreach (var r in objs[p].GetComponentsInChildren<Renderer>())
        {
            bool head = false;
            for (var t = r.transform; t != objs[p].transform && !head; t = t.parent) head = t.name == BlockVisuals.HeadName || t.name == BlockVisuals.LegsName;
            r.enabled = head;
        }
    }

    void Reskin(IList<YardEdit.Change> cells)
    {
        if (cells.Count > 400) { Dress(); return; }
        for (int i = 0; i < cells.Count; i++)
        {
            var c = cells[i];
            if (c.had) { skin.Remove(c.at); Drop(c.at); }
            if (c.has) { skin.Add(c.at); if (Apart(c.now.type)) Head(c.at, c.now); }
        }
        loose |= cells.Count == 0;
    }

    // Turrets and hangars stand whichever way is free, which any edit can change.
    void Restand()
    {
        movers.Clear();
        foreach (var kv in Blueprint.Blocks) if (kv.Value.type == BlockType.Turret || kv.Value.type == BlockType.Hangar) movers.Add(kv.Key);
        foreach (var p in movers)
        {
            GameObject go;
            if (objs.TryGetValue(p, out go)) go.transform.localRotation = Pointing(p, Blueprint.Blocks[p]);
            if (skin != null) { skin.Remove(p); skin.Add(p); }
        }
    }

    void CreateObj(Vector3Int pos, BlockDef def, bool animate)
    {
        var go = new GameObject(def.type.ToString());
        go.transform.SetParent(transform, false);
        go.transform.localPosition = (Vector3)pos;
        go.transform.localRotation = Pointing(pos, def);
        if (def.type == BlockType.Core) def.mk = Progression.CoreMark;
        BlockVisuals.Attach(go.transform, def, Faction.Player, pos);
        objs[pos] = go;
        if (animate) StartCoroutine(PopIn(go.transform));
    }

    // As in flight (Ship.CreateBlockObj): the hull lies the way it was built, and
    // whatever points swings round to the heading.
    Quaternion Pointing(Vector3Int pos, BlockDef d)
        => Shapes.Fits(d.type) ? Quaternion.identity : Quaternion.Inverse(HullBoxes.Skew(Blueprint)) * HullSkin.Stand(Blueprint, pos, d);

    void Drop(Vector3Int p)
    {
        GameObject go;
        if (!objs.TryGetValue(p, out go)) return;
        objs.Remove(p);
        OwnMesh.Free(go);
    }

    // Only what changed, and the neighbours that covers or uncovers.
    void OnChanged(IList<YardEdit.Change> cells)
    {
        if (Blueprint.Big != (skin != null)) Dress();
        else if (skin != null) Reskin(cells);
        else Rebuild(cells);
        if (cells.Count > 0) Restand();
        if (Engine != null && !(Blueprint.Blocks.ContainsKey(Engine.Value) && ShipBlueprint.Pushes(Blueprint.Blocks[Engine.Value].type))) Engine = null;
        Weigh();
    }

    void Rebuild(IList<YardEdit.Change> cells)
    {
        bool few = cells.Count <= 24 && Application.isPlaying;
        for (int i = 0; i < cells.Count; i++)
        {
            var c = cells[i];
            Drop(c.at);
            if (c.has && !Buried(c.at)) CreateObj(c.at, c.now, few);
        }
        for (int i = 0; i < cells.Count; i++)
            foreach (var f in faces)
            {
                Vector3Int p = cells[i].at + f;
                BlockDef d;
                if (!Blueprint.Blocks.TryGetValue(p, out d)) continue;
                bool shown = objs.ContainsKey(p), want = !Buried(p);
                if (shown && !want) Drop(p);
                else if (!shown && want) CreateObj(p, d, false);
            }
        if (cells.Count == 0)
            foreach (var kv in objs) kv.Value.transform.localRotation = Pointing(kv.Key, Blueprint.Blocks[kv.Key]);
    }

    void Weigh()
    {
        Balance = Blueprint.Weigh();
        lo = hi = Vector3Int.zero;
        nose = 0f;
        foreach (var p in Blueprint.Blocks.Keys)
        {
            lo = Vector3Int.Min(lo, p);
            hi = Vector3Int.Max(hi, p);
            nose = Mathf.Max(nose, Vector3.Dot(p, Blueprint.Heading));
        }
        seenVersion = Blueprint.Version;
    }
    Vector3Int lo, hi;
    float nose; // how far the ship reaches along its heading
    public float Length => Mathf.Max(hi.x - lo.x, hi.y - lo.y, hi.z - lo.z) + 1;

    // A new core (the upgrade screen).
    public void Refit() { if (skin != null) { Dress(); return; } Drop(Vector3Int.zero); CreateObj(Vector3Int.zero, Blueprint.Blocks[Vector3Int.zero], false); }

    // Placement animation: block scales up with a springy overshoot.
    IEnumerator PopIn(Transform t)
    {
        float e = 0f;
        while (t != null && e < 0.22f)
        {
            e += Time.deltaTime;
            float k = Mathf.Clamp01(e / 0.22f);
            t.localScale = Vector3.one * (k < 0.7f ? k / 0.7f * 1.12f : Mathf.Lerp(1.12f, 1f, (k - 0.7f) / 0.3f));
            yield return null;
        }
        if (t != null) t.localScale = Vector3.one;
    }

    // ── The camera ───────────────────────────────────────────────────────────
    // Everything here is in blocks. The empty sky round the stand is only Room
    // metres deep, so a view from further out shrinks the ship and the camera's
    // place together: the picture is the same, and the deck stays out of it.

    const float Room = 28f;
    float yaw = 35f, pitch = 18f, dist = 9f, wantDist = 9f;
    Vector3 focus, wantFocus;

    // All of it in view, or straight back to it.
    public void Frame(bool now = false)
    {
        wantFocus = (Vector3)(lo + hi) * 0.5f;
        wantDist = Mathf.Max(7f, ((Vector3)(hi - lo) + Vector3.one).magnitude * (cam != null && cam.aspect < 1.5f ? 1.35f : 1.12f));
        if (now) { focus = wantFocus; dist = wantDist; PlaceCamera(); }
    }

    void Look(Vector3Int p) { wantFocus = p; wantDist = Mathf.Min(wantDist, 7f); }

    void Orbit(Vector2 by)
    {
        float k = 220f / Mathf.Min(Screen.width, Screen.height);
        yaw += by.x * k;
        pitch = Mathf.Clamp(pitch - by.y * k, -85f, 85f);
    }

    void Pan(Vector2 by)
    {
        float k = 1.15f * dist / Screen.height;
        Vector3 to = wantFocus - Quaternion.Euler(pitch, yaw, 0f) * new Vector3(by.x, by.y, 0f) * k;
        for (int i = 0; i < 3; i++) to[i] = Mathf.Clamp(to[i], lo[i] - 4f, hi[i] + 4f);
        focus += to - wantFocus;
        wantFocus = to;
    }

    void Zoom(float by) => wantDist = Mathf.Clamp(wantDist * by, 2.5f, Mathf.Max(30f, Length * 3f));

    void MoveCamera()
    {
        float ox = Keys.Across, oy = Keys.Along, dt = Time.deltaTime;
        if (Shifted) Pan(new Vector2(-ox, -oy) * Screen.height * 0.9f * dt);
        else
        {
            yaw += ox * 90f * dt;
            pitch = Mathf.Clamp(pitch + oy * 70f * dt, -85f, 85f);
        }
        float k = 1f - Mathf.Exp(-14f * dt);
        focus = Vector3.Lerp(focus, wantFocus, k);
        dist = Mathf.Lerp(dist, wantDist, k);
        PlaceCamera();
    }

    void PlaceCamera()
    {
        if (cam == null) return;
        var rot = Quaternion.Euler(pitch, yaw, 0f);
        Vector3 at = focus - rot * Vector3.forward * dist;
        float far = Mathf.Max(at.magnitude, Mathf.Max(((Vector3)lo).magnitude, ((Vector3)hi).magnitude) + 1f), k = Mathf.Min(1f, Room / far);
        if (Mathf.Abs(transform.localScale.x - k) > 1e-4f) transform.localScale = Vector3.one * k;
        cam.transform.position = transform.position + at * k;
        cam.transform.rotation = rot;
        cam.nearClipPlane = Mathf.Clamp(dist * k * 0.08f, 0.08f, 0.6f);
    }

    static bool Shifted => Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
    static bool Alted => Input.GetKey(KeyCode.LeftAlt) || Input.GetKey(KeyCode.RightAlt);

    // ── Pointing ─────────────────────────────────────────────────────────────

    // The block a ray meets first and the face it comes in by, walking the grid
    // cell by cell. Whole cells, whatever the shape, so a thin plate is as easy to hit.
    public bool Aim(Ray world, out Vector3Int cell, out Vector3Int face, out Vector3 at)
    {
        Vector3 o = transform.InverseTransformPoint(world.origin) + Vector3.one * 0.5f, d = transform.InverseTransformDirection(world.direction);
        cell = face = Vector3Int.zero;
        at = Vector3.zero;
        // Straight to the box round the ship.
        float near = 0f, far = float.MaxValue;
        int first = -1;
        for (int i = 0; i < 3; i++)
        {
            float a = lo[i], b = hi[i] + 1f;
            if (Mathf.Abs(d[i]) < 1e-6f) { if (o[i] < a || o[i] > b) return false; continue; }
            float t0 = (a - o[i]) / d[i], t1 = (b - o[i]) / d[i];
            if (t0 > t1) { float s = t0; t0 = t1; t1 = s; }
            if (t0 > near) { near = t0; first = i; }
            far = Mathf.Min(far, t1);
        }
        if (near > far) return false;
        Vector3 p = o + d * near, next = Vector3.zero, step = Vector3.zero;
        var way = Vector3Int.zero;
        for (int i = 0; i < 3; i++)
        {
            cell[i] = Mathf.Clamp(Mathf.FloorToInt(p[i]), lo[i], hi[i]);
            way[i] = d[i] > 0f ? 1 : -1;
            step[i] = Mathf.Abs(d[i]) < 1e-6f ? float.MaxValue : 1f / Mathf.Abs(d[i]);
            next[i] = step[i] == float.MaxValue ? float.MaxValue : (cell[i] + (way[i] > 0 ? 1 : 0) - o[i]) / d[i];
        }
        float t = near;
        for (int guard = 0; guard < 600; guard++)
        {
            if (Blueprint.Blocks.ContainsKey(cell))
            {
                if (first < 0) return false; // the eye is inside it
                face[first] = -way[first];
                at = o + d * t - Vector3.one * 0.5f - (Vector3)cell;
                return true;
            }
            first = next.x < next.y ? next.x < next.z ? 0 : 2 : next.y < next.z ? 1 : 2;
            t = next[first];
            if (t > far) return false;
            next[first] += step[first];
            cell[first] += way[first];
        }
        return false;
    }

    // How a shape goes down unless the pilot has turned it: its foot on the face
    // aimed at, its slope falling away from the hull or toward the eye.
    public static int Smart(Shape s, Vector3Int face, Vector3 at, Vector3 eye)
    {
        if (s == Shape.Cube) return 0;
        Vector3Int upward = new Vector3Int(0, 1, 0);
        bool side = face.y == 0;
        switch (s)
        {
            case Shape.Nose:
            case Shape.Cylinder: return Turn.Find(face, side ? upward : new Vector3Int(0, 0, -face.y));
            case Shape.Slab:
            case Shape.Panel:
            case Shape.Pole:
            case Shape.Cone:
            case Shape.Dome:
            case Shape.Spike:
            case Shape.Fin: return Turn.Find(face.z == 0 ? new Vector3Int(0, 0, 1) : upward, face);
        }
        Vector3Int top = side ? at.y < -0.2f ? new Vector3Int(0, -1, 0) : upward : face;
        // Toward the eye, along whichever of the ship's axes is nearest.
        Vector3Int nose = side && s != Shape.Arch ? face : Mathf.Abs(eye.x) > Mathf.Abs(eye.z) ? new Vector3Int(eye.x > 0f ? 1 : -1, 0, 0) : new Vector3Int(0, 0, eye.z > 0f ? 1 : -1);
        if (s == Shape.Corner || s == Shape.InnerCorner || s == Shape.Tip || s == Shape.RoundCorner)
        {
            // These fall two ways, forward and right: both should face out.
            Vector3Int r = Turn.Cross(top, nose);
            if (Vector3.Dot(r, eye) < 0f) nose = new Vector3Int(-r.x, -r.y, -r.z);
        }
        return Turn.Find(nose, top);
    }

    bool aimed;               // there is a block under the pointer
    Vector3Int hit, face;
    Vector3 hitAt;

    int Way(BlockDef d)
    {
        if (!Shapes.Fits(d.type) || d.shape == Shape.Cube) return 0;
        return Facing >= 0 ? Facing : Smart(d.shape, startFace, startAt, transform.InverseTransformPoint(cam.transform.position) - start);
    }

    // Round the face it stands on, or over to another side.
    public void TurnBlock(bool over)
    {
        var d = Selected;
        if (!Shapes.Fits(d.type) || d.shape == Shape.Cube) { Shipyard.Say(Shapes.Fits(d.type) ? "A whole block is the same every way. Pick a shape to turn" : "Engines, guns and tools always point ahead", true); return; }
        int now = Facing >= 0 ? Facing : aimed ? Way(d) : 0;
        Vector3Int axis = new Vector3Int(0, 1, 0);
        if (over)
        {
            Vector3 r = Quaternion.Euler(0f, yaw, 0f) * Vector3.right;
            axis = Mathf.Abs(r.x) > Mathf.Abs(r.z) ? new Vector3Int(1, 0, 0) : new Vector3Int(0, 0, 1);
        }
        Facing = Turn.Quarter(now, axis);
        SFX.Ui(SFX.Id.Click, 0.6f, 1.3f);
    }

    // ── What the hand is doing ───────────────────────────────────────────────

    enum Grip { None, Maybe, Fill, Orbit, Pan }
    Grip grip;
    int button;
    bool taking;              // this drag removes, whatever the tool
    float downAt;
    Vector2 downPos, last;
    Vector3Int start, corner, startFace;
    Vector3 startAt;
    int depth;
    bool twoFingers;

    // Esc, or something opening over the yard.
    public bool Cancel()
    {
        bool was = grip == Grip.Fill;
        grip = Grip.None;
        return was;
    }

    void Update()
    {
        if (seenVersion != Blueprint.Version) Weigh();
        if (skin != null)
        {
            if (loose && !Input.GetMouseButton(0)) Dress(); // once the slider is let go of
            else skin.Tick();
        }
        ReadKeys();
        Vector2 mouse = Input.mousePosition;
        if (TouchControls.Enabled && TwoFingers()) grip = Grip.None;
        else Hands(mouse, Shipyard.Over(mouse));
        MoveCamera();
        last = mouse;
        ShowDraft(mouse);
        ShowMarks();
    }

    void OnDisable() { grip = Grip.None; Count = ""; }

    void Hands(Vector2 mouse, bool overPanel)
    {
        bool touch = TouchControls.Enabled;
        float wheel = Mathf.Clamp(Mathf.Abs(Input.mouseScrollDelta.y) > 0f ? Input.mouseScrollDelta.y : Input.mouseScrollDelta.x, -1f, 1f);
        if (wheel != 0f && !overPanel)
        {
            if (grip == Grip.Fill) depth = Mathf.Clamp(depth + (wheel > 0f ? 1 : -1), 0, 40);
            else if (Shifted || Alted) Hotbar.Choose((Hotbar.At + (wheel > 0f ? Hotbar.Slots - 1 : 1)) % Hotbar.Slots);
            else Zoom(Mathf.Pow(0.88f, wheel));
        }

        aimed = !overPanel && Aim(cam.ScreenPointToRay(mouse), out hit, out face, out hitAt);

        if (grip == Grip.None)
        {
            for (button = 0; button < 3 && !Input.GetMouseButtonDown(button); button++) { }
            if (button == 3 || overPanel || twoFingers) { if (button == 3 && !Input.GetMouseButton(0)) twoFingers = false; return; }
            downPos = last = mouse;
            downAt = Time.unscaledTime;
            taking = button == 1 || Using == Tool.Remove && button == 0;
            bool grab = aimed && !(Tilting && button < 2) && !(button == 0 && Alted);
            grip = button == 2 || touch || Tilting ? Grip.Maybe : grab ? Grip.Fill : button == 1 || Shifted ? Grip.Pan : Grip.Orbit;
            if (grip == Grip.Fill) StartFill();
            return;
        }

        bool up = !Input.GetMouseButton(button);
        bool moved = (mouse - downPos).sqrMagnitude > (touch ? 200f : 25f) * Mathf.Max(1f, Screen.height / 900f);
        switch (grip)
        {
            case Grip.Maybe:
                if (up)
                {
                    grip = Grip.None;
                    if (button == 2) Pick();
                    else if (Tilting) PickEngine();
                    else if (aimed) { StartFill(); Finish(); }
                }
                else if (moved) grip = button == 2 && Shifted ? Grip.Pan : Grip.Orbit;
                else if (touch && !Tilting && aimed && Time.unscaledTime - downAt > 0.35f) { grip = Grip.Fill; StartFill(); SFX.Ui(SFX.Id.Click, 0.4f, 0.8f); }
                break;
            case Grip.Fill:
                if (!taking && Input.GetMouseButtonDown(1)) { grip = Grip.None; break; } // the other button lets go of it
                if (moved) Stretch(cam.ScreenPointToRay(mouse));
                if (up) { grip = Grip.None; Finish(); }
                break;
            case Grip.Orbit: if (up) grip = Grip.None; else Orbit(mouse - last); break;
            case Grip.Pan:   if (up) grip = Grip.None; else Pan(mouse - last); break;
        }
    }

    // Two fingers: slide the view, pinch to zoom. Nothing is built until both are off.
    bool TwoFingers()
    {
        if (Input.touchCount < 2) return false;
        twoFingers = true;
        Touch a = Input.GetTouch(0), b = Input.GetTouch(1);
        Pan((a.deltaPosition + b.deltaPosition) * 0.5f);
        float was = ((a.position - a.deltaPosition) - (b.position - b.deltaPosition)).magnitude, now = (a.position - b.position).magnitude;
        if (was > 1f && now > 1f) Zoom(was / now);
        return true;
    }

    bool Building => !taking && Using == Tool.Build;

    void StartFill()
    {
        startFace = face;
        startAt = hitAt;
        start = corner = Building ? hit + face : hit;
        depth = 0;
    }

    // The far corner is where the pointer meets the plane the first block lies in.
    void Stretch(Ray world)
    {
        Vector3 o = transform.InverseTransformPoint(world.origin), d = transform.InverseTransformDirection(world.direction), n = startFace;
        float along = Vector3.Dot(d, n);
        if (Mathf.Abs(along) < 0.02f) return;
        float t = Vector3.Dot(start - o, n) / along;
        if (t < 0f) return;
        Vector3 p = o + d * t;
        for (int i = 0; i < 3; i++) corner[i] = startFace[i] != 0 ? start[i] : Mathf.Clamp(Mathf.RoundToInt(p[i]), start[i] - 63, start[i] + 63);
    }

    readonly YardEdit.Draft draft = new YardEdit.Draft();
    readonly List<Vector3Int> cells = new List<Vector3Int>();
    BlockDef drawn;          // the block the draft is made with, turned

    void DrawUp()
    {
        cells.Clear();
        Vector3Int a = Vector3Int.Min(start, corner), b = Vector3Int.Max(start, corner);
        long size = (long)(b.x - a.x + 1) * (b.y - a.y + 1) * (b.z - a.z + 1) * (depth + 1);
        if (size > YardEdit.MostBlocks * 2) { draft.cells.Clear(); draft.no = "Too many at once"; return; }
        cells.Add(start); // first: it says which wing this is
        for (int k = 0; k <= depth; k++)
            for (int x = a.x; x <= b.x; x++)
                for (int y = a.y; y <= b.y; y++)
                    for (int z = a.z; z <= b.z; z++)
                    {
                        var p = new Vector3Int(x, y, z) + startFace * (Building ? k : -k);
                        if (p != start) cells.Add(p);
                    }
        drawn = Selected;
        drawn.turn = Way(drawn);
        if (taking) Edit.Take(draft, cells);
        else if (Using == Tool.Build && Hotbar.Empty(drawn)) { draft.cells.Clear(); draft.no = "That slot is empty. Press " + Keys.Name(Key.Bag, "ALL PARTS") + " and pick something for it"; }
        else if (Using == Tool.Build) Edit.Place(draft, cells, drawn);
        else if (Hotbar.Empty(drawn)) { draft.cells.Clear(); draft.no = "Pick a block to work with first"; }
        else Edit.Paint(draft, cells, drawn, Using == Tool.Swap);
    }

    void Finish()
    {
        DrawUp();
        drawnFor = 0;
        if (!draft.Ok || !Edit.Do(draft)) { Shipyard.Say(draft.no, true); return; }
        bool lost = taking;
        if (lost && draft.cells.Count > cells.Count * (Edit.Mirror ? 2 : 1)) Shipyard.Say(draft.cells.Count + " blocks came off: they were only joined on there. " + Keys.Name(Key.Undo, "UNDO") + " puts them back");
        else if (draft.cells.Count > 1) Shipyard.Say(Words());
        if (!lost && Shapes.Fits(drawn.type)) Hotbar.Used(drawn.mat);
        // A few sparks, not one for every block of a deck.
        for (int i = 0; i < draft.cells.Count; i += Mathf.Max(1, draft.cells.Count / 4))
            FX.Impact(transform.TransformPoint(draft.cells[i].at), lost ? new Color(1f, 0.6f, 0.3f) : new Color(0.4f, 0.9f, 1f));
        if (lost) SFX.Ui(SFX.Id.Clank, 0.5f, 1.4f); else SFX.Ui(SFX.Id.Place, 0.7f, draft.cells.Count > 8 ? 0.8f : 1f);
    }

    string Words()
    {
        int n = draft.cells.Count;
        string s = n + (n == 1 ? " block" : " blocks");
        if (draft.cost > 0) s += "  ·  " + draft.cost + " cr";
        else if (draft.cost < 0) s += "  ·  " + -draft.cost + " cr back";
        return s;
    }

    // The block under the pointer into the hand, facing as it does.
    public void Pick()
    {
        if (!aimed) { Shipyard.Say("Point at a block to pick it up", true); return; }
        var d = Blueprint.Blocks[hit];
        if (d.type == BlockType.Core) { Shipyard.Say("Every ship has one core already", true); return; }
        Hotbar.Pick(d);
        Shipyard.HandChanged();
        Facing = Shapes.Fits(d.type) && d.shape != Shape.Cube ? d.turn : -1;
        if (Using == Tool.Remove) Using = Tool.Build;
        SFX.Ui(SFX.Id.Click, 0.7f, 1.2f);
    }

    void PickEngine()
    {
        if (!aimed) { Engine = null; return; }
        if (!ShipBlueprint.Pushes(Blueprint.Blocks[hit].type)) { Shipyard.Say("Only engines tilt. Click one", true); return; }
        Engine = hit;
        SFX.Ui(SFX.Id.Click, 0.7f);
    }

    void ReadKeys()
    {
        bool command = Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl) || Input.GetKey(KeyCode.LeftCommand) || Input.GetKey(KeyCode.RightCommand);
        if (Keys.Down(Key.Undo)) { if (Shifted) Redo(); else Undo(); }
        if (Keys.Down(Key.Redo)) Redo();
        if (command) return; // the rest belong to the browser or the system
        for (int i = 0; i < Hotbar.Slots; i++)
            if (Keys.Fixed(KeyCode.Alpha1 + i, Keys.Yard)) Shipyard.ChooseSlot(i);
        if (Keys.Down(Key.Mark)) Shipyard.NextMark();
        if (Keys.Down(Key.TurnBlock)) TurnBlock(Shifted);
        if (Keys.Down(Key.TipBlock)) TurnBlock(true);
        if (Keys.Down(Key.Mirror)) Shipyard.ToggleMirror();
        if (Keys.Down(Key.Brush)) Shipyard.Choose(Using == Tool.Build ? Tool.Paint : Using == Tool.Paint ? Tool.Swap : Tool.Build);
        if (Keys.Down(Key.Pick)) Pick();
        if (Keys.Down(Key.Look)) { if (aimed) Look(hit); else Frame(); }
        if (Keys.Down(Key.Whole)) Frame();
    }

    public void Undo() => Said(Edit.Undo());
    public void Redo() => Said(Edit.Redo());
    static void Said(string no)
    {
        if (no.Length > 0) Shipyard.Say(no, true);
        else SFX.Ui(SFX.Id.Click, 0.7f, 0.9f);
    }

    // ── What is shown of it before it is done ────────────────────────────────

    const int MostGhosts = 160; // past that the outline has to do
    Material blue, red, amber;
    static Mesh wire, rod, tip;
    long drawnFor;
    float pulse;

    void ShowDraft(Vector2 mouse)
    {
        bool filling = grip == Grip.Fill;
        if (!filling)
        {
            if (!aimed || Tilting || grip == Grip.Orbit || grip == Grip.Pan || TouchControls.Enabled) { Count = ""; drawnFor = 0; return; }
            taking = Using == Tool.Remove;
            StartFill();
        }
        // Drawn up again only when something it depends on has moved.
        long key = Stamp();
        if (key != drawnFor)
        {
            DrawUp();
            drawnFor = key;
            bool one = draft.cells.Count <= 1 && draft.cost == 0;
            Count = !draft.Ok ? filling ? draft.no : "" : one && !(taking && draft.cells.Count > cells.Count) ? "" : Words();
        }

        if (blue == null) { blue = FX.Ghost(Color.clear); red = FX.Ghost(Color.clear); amber = FX.Ghost(Color.clear); }
        pulse += Time.deltaTime;
        float a = 0.36f + 0.1f * Mathf.Sin(pulse * 5f);
        Material m = taking || !draft.Ok ? red : Using == Tool.Build ? blue : amber;
        m.color = taking || !draft.Ok ? new Color(1f, 0.3f, 0.2f, a) : Using == Tool.Build ? new Color(0.35f, 0.9f, 1f, a) : new Color(1f, 0.75f, 0.25f, a);

        if (draft.cells.Count <= MostGhosts)
            foreach (var c in draft.cells)
            {
                if (c.has) Ghost(c.at, c.now, c.had ? 1.03f : 1f, m);
                else Graphics.DrawMesh(MeshFactory.CubeMesh(), At(c.at, Quaternion.identity, Vector3.one * 1.04f), m, 0, null, 0, null, false, false);
            }
        else m = null;
        Color line = taking || !draft.Ok ? HudSkin.Warn : Using == Tool.Build ? HudSkin.Cyan : HudSkin.Amber;
        Vector3Int far = corner + startFace * (Building ? depth : -depth);
        Box(start, far, line, m == null);
        if (Edit.Mirror && start.x != 0) Box(YardEdit.Across(start), YardEdit.Across(far), line, m == null);
    }

    // One number for everything a draft depends on.
    long Stamp()
    {
        var h = Hotbar.Hand;
        long k = start.GetHashCode();
        k = k * 1000003 + corner.GetHashCode();
        k = k * 1000003 + startFace.GetHashCode();
        k = k * 1000003 + depth * 16 + (int)Using * 2 + (taking ? 1 : 0);
        k = k * 1000003 + Blueprint.Version;
        k = k * 1000003 + ((int)h.type * 4 + h.mk) * Mats.Count + h.mat;
        k = k * 1000003 + (int)h.shape * Turn.Count + Way(h);
        return k * 1000003 + Progression.Credits * 2 + (Edit.Mirror ? 1 : 0);
    }

    Matrix4x4 At(Vector3 p, Quaternion q, Vector3 size) => transform.localToWorldMatrix * Matrix4x4.TRS(p, q, size);

    // The very block, in its very place: a shape's own mesh, or the part as it will be built.
    GameObject sample;
    BlockDef sampled;
    readonly List<MeshFilter> pieces = new List<MeshFilter>();

    void Ghost(Vector3Int p, BlockDef d, float size, Material m)
    {
        if (Shapes.Fits(d.type))
        {
            Graphics.DrawMesh(ShapeMesh.Of(d.shape), At(p, d.shape == Shape.Cube ? Quaternion.identity : Turn.Rotation(d.turn), Vector3.one * size), m, 0, null, 0, null, false, false);
            return;
        }
        if (sample == null || sampled.type != d.type || sampled.mk != d.mk)
        {
            if (sample != null) Destroy(sample);
            sample = new GameObject("Sample");
            sample.SetActive(false);
            BlockVisuals.Attach(sample.transform, d, Faction.Player, Vector3Int.zero);
            pieces.Clear();
            sample.GetComponentsInChildren(true, pieces);
            sampled = d;
        }
        var root = At(p, Pointing(p, d), Vector3.one * size);
        foreach (var f in pieces)
            if (f.sharedMesh != null) Graphics.DrawMesh(f.sharedMesh, root * f.transform.localToWorldMatrix, m, 0, null, 0, null, false, false); // the sample stands at the origin
    }

    void Box(Vector3Int a, Vector3Int b, Color c, bool filled)
    {
        if (wire == null)
        {
            var v = new Vector3[8];
            for (int i = 0; i < 8; i++) v[i] = new Vector3((i & 1) - 0.5f, (i >> 1 & 1) - 0.5f, (i >> 2) - 0.5f);
            wire = new Mesh { name = "Outline", hideFlags = HideFlags.HideAndDontSave, vertices = v };
            wire.SetIndices(new[] { 0, 1, 2, 3, 4, 5, 6, 7, 0, 2, 1, 3, 4, 6, 5, 7, 0, 4, 1, 5, 2, 6, 3, 7 }, MeshTopology.Lines, 0);
        }
        Vector3 size = b - a;
        size = new Vector3(Mathf.Abs(size.x), Mathf.Abs(size.y), Mathf.Abs(size.z)) + Vector3.one * 1.02f;
        var at = At((Vector3)(a + b) * 0.5f, Quaternion.identity, size);
        Graphics.DrawMesh(wire, at, Mark(new Color(c.r, c.g, c.b, 0.9f)), 0, null, 0, null, false, false);
        if (filled) Graphics.DrawMesh(MeshFactory.CubeMesh(), at, taking || !draft.Ok ? red : Using == Tool.Build ? blue : amber, 0, null, 0, null, false, false);
    }

    // ── Where the weight is, where the engines push and where the nose goes ──

    readonly Dictionary<Color, Material> marks = new Dictionary<Color, Material>();
    Material Mark(Color c)
    {
        Material m;
        if (!marks.TryGetValue(c, out m) || m == null) marks[c] = m = new Material(Resources.Load<Shader>("Marker")) { color = c, hideFlags = HideFlags.HideAndDontSave };
        return m;
    }

    // For the labels: on the grid, as built.
    public Vector3 WeightAt => Balance.centreBuilt;
    public Vector3 NoseTip { get; private set; }
    public Vector3 PushTip { get; private set; }

    void ShowMarks()
    {
        var b = Balance;
        Vector3 ahead = Blueprint.Heading;
        float thick = dist * (Tilting ? 0.008f : 0.005f), strong = Tilting ? 1f : 0.55f;
        Color ok = b.push > 0f && b.True ? HudSkin.Good : HudSkin.Amber;

        // The nose: a long arrow out of the front.
        Vector3 from = b.centreBuilt + ahead * (nose + 0.8f - Vector3.Dot(b.centreBuilt, ahead));
        float reach = Mathf.Max(2f, Length * 0.35f);
        NoseTip = from + ahead * (reach + dist * 0.04f); // the word goes just past the point
        Color cyan = HudSkin.Cyan;
        Arrow(from, ahead, reach, thick, new Color(cyan.r, cyan.g, cyan.b, strong));

        // The weight. White rim so it shows on a bright hull.
        float ball = Mathf.Max(0.3f, dist * (Tilting ? 0.045f : 0.03f));
        Ball(b.centreBuilt, ball * 1.25f, new Color(0f, 0f, 0f, 0.6f * strong));
        Ball(b.centreBuilt, ball, new Color(1f, 0.9f, 0.25f, strong));

        PushTip = b.centreBuilt;
        if (b.push > 0f && b.along.sqrMagnitude > 1e-6f)
        {
            // The push: from the engines past the weight, and the gap between them if there is one.
            Vector3 way = (Quaternion.LookRotation(ahead, Blueprint.Top) * b.along).normalized;
            float pass = Mathf.Max(1f, Vector3.Dot(b.centreBuilt - b.engineBuilt, way));
            Vector3 beside = b.engineBuilt + way * pass;
            PushTip = beside + way * (1f + reach * 0.3f + dist * 0.04f);
            Color push = new Color(ok.r, ok.g, ok.b, strong);
            Arrow(b.engineBuilt, way, pass + 1f + reach * 0.3f, thick, push);
            if (!b.Straight) Bar(b.centreBuilt, beside, thick * 0.7f, new Color(1f, 0.35f, 0.25f, strong));
        }

        if (Tilting && Engine != null)
        {
            Box(Engine.Value, Engine.Value, HudSkin.Amber, false);
            if (Edit.Mirror && Engine.Value.x != 0) Box(YardEdit.Across(Engine.Value), YardEdit.Across(Engine.Value), HudSkin.Amber, false);
        }
        if (Edit.Mirror && !Tilting) // the line everything is mirrored about
        {
            float y = lo.y - 0.75f;
            Bar(new Vector3(0f, y, lo.z - 2f), new Vector3(0f, y, hi.z + 2f), thick * 0.6f, new Color(0.8f, 0.5f, 1f, 0.7f));
        }
    }

    void Ball(Vector3 at, float size, Color c) => Graphics.DrawMesh(MeshFactory.CreateSphereMesh(), At(at, Quaternion.identity, Vector3.one * size), Mark(c), 0, null, 0, null, false, false);

    void Bar(Vector3 a, Vector3 b, float thick, Color c)
    {
        Vector3 d = b - a;
        if (d.sqrMagnitude < 1e-6f) return;
        if (rod == null) rod = MeshFactory.CreateCone(1f, 1f, 1f, 8);
        Graphics.DrawMesh(rod, At(a, Quaternion.LookRotation(d), new Vector3(thick, thick, d.magnitude)), Mark(c), 0, null, 0, null, false, false);
    }

    void Arrow(Vector3 from, Vector3 way, float length, float thick, Color c)
    {
        float head = Mathf.Min(length * 0.5f, thick * 9f);
        Bar(from, from + way * (length - head), thick, c);
        if (tip == null) tip = MeshFactory.CreateCone(1f, 0.02f, 1f, 12);
        Graphics.DrawMesh(tip, At(from + way * (length - head), Quaternion.LookRotation(way), new Vector3(thick * 3.2f, thick * 3.2f, head)), Mark(c), 0, null, 0, null, false, false);
    }

    // Where one of those is on the screen, in pixels from the bottom left; false if behind us.
    public bool OnScreen(Vector3 grid, out Vector2 at)
    {
        Vector3 p = cam.WorldToScreenPoint(transform.TransformPoint(grid));
        at = p;
        return p.z > 0f;
    }
}
