using System.Collections.Generic;
using System.Text;
using UnityEngine;

// Raw materials on their way into the hold. Whatever broke says what it was
// (Take, with a table from Loot); pieces fly to the pilot, and only when they
// arrive are they counted, sounded and written on the screen. Also the notices
// (a first find, a recipe within reach) and the page that lists what you carry.
//
// Nothing here is ever lost: pieces still in the air when the scene changes are
// put in the hold on the spot.
public class Gather : MonoBehaviour
{
    static Gather me;
    const int MostBits = 48;
    const float Alongside = 600f; // m: a friend's rock this close is yours as well

    void Awake() { me = this; }

    // ── Giving ───────────────────────────────────────────────────────────────

    static readonly System.Func<float> dice = () => Random.value;

    // `sure`: picked by hand, so the first thing on the list always comes.
    public static void Take(Loot.Yield[] what, Vector3 from, bool sure = false, float often = 1f)
    {
        var gm = GameManager.Instance;
        if (me == null || gm == null || gm.Focus == null || !Application.isPlaying) return;
        // A friend broke it: theirs, and ours too if we were there to see.
        if (Crew.Applying && (Crew.Replaying || (gm.Focus.position - from).sqrMagnitude > Alongside * Alongside)) return;
        for (int i = 0; i < what.Length; i++)
        {
            if (often < 1f && Random.value > often) continue;
            int n = Loot.Roll(what[i], dice);
            if (n == 0 && sure && i == 0) n = 1;
            if (n > 0) me.Fly(what[i].raw, n, from);
        }
    }

    public static void Rock(Vector3 at, bool whole)
    {
        Take(Loot.Rock(whole), at);
        int f = GameManager.Instance.FieldAt(at);
        if (f >= 0) Take(Loot.Field(f), at, false, Loot.FieldShare(whole));
    }

    // Something built, or a landmark, came down.
    public static void Broke(Breakage what, Grade grade, bool rock, Vector3 at)
    {
        var w = GameManager.Instance != null ? GameManager.Instance.Surface : null;
        if (w == null || grade == Grade.Fixed) return;
        var mark = rock ? what.GetComponentInParent<Landmark>() : null;
        var table = mark != null && mark.Form == Landmark.Shape.Bones ? Loot.Bones : rock ? Loot.Ground(w.Kind) : Loot.Building(w.Kind);
        for (int i = Loot.Worth((int)grade); i > 0; i--) Take(table, at + Vector3.up * 3f);
    }

    // ── In the air ───────────────────────────────────────────────────────────

    class Bit { public Transform t; public MeshRenderer skin; public Vector3 from, out_, axis; public float age, time; public int raw, n; }
    readonly List<Bit> bits = new List<Bit>();
    readonly Stack<Bit> spare = new Stack<Bit>();
    static Mesh[] lump;

    void Fly(int raw, int n, Vector3 from)
    {
        if (raw < 0) return;
        for (; n > 0; n--)
        {
            if (bits.Count >= MostBits) { Bank(raw, n); return; }
            Bit b = spare.Count > 0 ? spare.Pop() : Make();
            b.raw = raw;
            b.n = 1;
            b.from = from + Random.insideUnitSphere * 0.8f;
            b.out_ = Random.onUnitSphere * Random.Range(1.5f, 4f) + Vector3.up * 1.5f;
            b.axis = Random.onUnitSphere;
            b.age = 0f;
            b.time = Random.Range(0.65f, 1.05f);
            b.skin.sharedMaterial = Skin(raw);
            b.t.GetComponent<MeshFilter>().sharedMesh = lump[Random.Range(0, lump.Length)];
            b.t.position = b.from;
            b.t.gameObject.SetActive(true);
            bits.Add(b);
        }
    }

    Bit Make()
    {
        if (lump == null || lump[0] == null)
        {
            lump = new Mesh[3];
            for (int i = 0; i < lump.Length; i++)
            {
                var k = new KitMesh(1f);
                var rng = new System.Random(i * 31 + 4);
                k.Rock(Vector3.zero, 0.5f, rng, Color.white);
                k.Rock(new Vector3(0.18f, -0.1f, 0.1f), 0.34f, rng, Color.white);
                lump[i] = k.Build("Piece");
            }
        }
        var go = new GameObject("Piece");
        go.transform.SetParent(transform, false);
        go.AddComponent<MeshFilter>();
        var r = go.AddComponent<MeshRenderer>();
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return new Bit { t = go.transform, skin = r };
    }

    static readonly Dictionary<int, Material> skins = new Dictionary<int, Material>();
    public static Material Skin(int raw)
    {
        Material m;
        if (skins.TryGetValue(raw, out m) && m != null) return m;
        Color c = Mats.Raws[raw].color;
        return skins[raw] = FX.Standard(c, c * 0.45f, 0.35f, 0.6f); // lit a little from inside, or a dark one is lost at night
    }

    public static void ShiftAll(Vector3 by) { if (me != null) foreach (var b in me.bits) b.from += by; }

    // The scene is changing under them.
    public static void Settle()
    {
        if (me == null) return;
        for (int i = me.bits.Count - 1; i >= 0; i--) me.Land(i);
    }

    void Land(int i)
    {
        var b = bits[i];
        bits.RemoveAt(i);
        b.t.gameObject.SetActive(false);
        spare.Push(b);
        Bank(b.raw, b.n);
    }

    void Update()
    {
        var gm = GameManager.Instance;
        if (gm == null) return;
        float dt = Time.deltaTime;
        if (gm.Focus == null) Settle();
        else
        {
            bool foot = gm.Foot != null;
            Vector3 home = gm.Focus.position + Vector3.up * (foot ? 1.1f : 0f), eye = Camera.main != null ? Camera.main.transform.position : home;
            for (int i = bits.Count - 1; i >= 0; i--)
            {
                var b = bits[i];
                b.age += dt;
                float k = b.age / b.time;
                if (k >= 1f) { Land(i); continue; }
                // Thrown clear first, then pulled in faster and faster.
                float pull = k * k * k;
                Vector3 at = Vector3.Lerp(b.from + b.out_ * (1f - (1f - k) * (1f - k)), home, pull);
                b.t.position = at;
                b.t.rotation = Quaternion.AngleAxis(b.age * 420f, b.axis);
                // Never too small to see leaving, nor filling the glass as it arrives.
                float far = (at - eye).magnitude, size = foot ? 0.34f : 0.9f;
                b.t.localScale = Vector3.one * Mathf.Min(Mathf.Max(size, far * 0.011f), far * 0.05f) * Mathf.Clamp01((1f - k) * 6f);
            }
        }
        if (gm.Paused) return;
        TickText(dt);
        flushT += dt;
        if (flushT > 45f) { flushT = 0f; Crafting.Flush(); }
    }
    float flushT;

    // ── In the hold ──────────────────────────────────────────────────────────

    static readonly float[] Scale = { 1f, 1.1225f, 1.2599f, 1.4983f, 1.6818f, 2f }; // D E F# A B D
    int note;
    float noteT;

    void Bank(int raw, int n)
    {
        bool first = !Crafting.Found(raw);
        int got = Crafting.Add(raw, n);
        Line(raw, got);
        if (noteT <= 0.9f) // not a machine gun of them
        {
            note = noteT > 0f ? Mathf.Min(note + 1, Scale.Length - 1) : 0;
            noteT = 1f;
            SFX.Ui(SFX.Id.Gather, 0.55f, Scale[note]);
        }
        if (got == 0) return;
        if (first) Show(new Card { head = "NEW MATERIAL", name = Mats.Raws[raw].name, line = "For the shipyard bench", col = Mats.Raws[raw].color });
        Ready();
    }

    // Recipes that have just come within reach, once each.
    static bool[] told;
    static int toldAt = -1;

    // What could be made already when the game was opened is no news.
    static void Remember()
    {
        told = new bool[Mats.Count];
        for (int i = 1; i < Mats.Count; i++) told[i] = Crafting.Known(i) || Crafting.CanMake(Mats.Of(i));
    }

    void Ready()
    {
        if (told == null) Remember();
        for (int i = 1; i < Mats.Count; i++)
        {
            var m = Mats.Of(i);
            if (told[i] || Crafting.Known(i) || !Crafting.CanMake(m)) continue;
            told[i] = true;
            // One notice for all that come together.
            Card open = cards.Count > 0 && cards[cards.Count - 1].makes > 0 ? cards[cards.Count - 1] : null;
            if (open == null || cards.Count == 1 && cardT > 0.8f)
                Show(new Card { head = "YOU CAN NOW MAKE", name = m.name, line = "At the shipyard bench", col = m.color, makes = 1 });
            else
            {
                open.makes++;
                open.line = "And " + (open.makes - 1) + " more, at the shipyard bench";
            }
        }
    }

    // ── On the screen ────────────────────────────────────────────────────────

    class Line_ { public int raw, n; public float t; public string text; }
    readonly List<Line_> lines = new List<Line_>();
    class Card { public string head, name, line; public Color col; public int makes; }
    readonly List<Card> cards = new List<Card>();
    float cardT;
    const float LineFor = 3f, CardFor = 3.6f;

    void Line(int raw, int n)
    {
        Line_ l = null;
        foreach (var o in lines) if (o.raw == raw) l = o;
        if (l == null)
        {
            if (lines.Count >= 5) lines.RemoveAt(0);
            lines.Add(l = new Line_ { raw = raw });
        }
        l.n += n;
        l.t = LineFor;
        l.text = l.n > 0 ? "+" + l.n + "  " + Mats.Raws[raw].name : Mats.Raws[raw].name + "  (full)";
    }

    void Show(Card c) { cards.Add(c); }

    void TickText(float dt)
    {
        if (told == null || toldAt != Crafting.Loads) { toldAt = Crafting.Loads; Remember(); }
        if (noteT > 0f) noteT -= dt;
        for (int i = lines.Count - 1; i >= 0; i--) if ((lines[i].t -= dt) <= 0f) lines.RemoveAt(i);
        if (cards.Count == 0) { cardT = 0f; return; }
        if (cardT == 0f) SFX.Ui(SFX.Id.Confirm, 0.5f, cards[0].makes > 0 ? 1.1225f : 1f);
        cardT += dt * (cards.Count > 3 ? 1.6f : 1f);
        if (cardT > CardFor) { cards.RemoveAt(0); cardT = 0f; }
    }

    public static void ForgetText() { if (me != null) { me.lines.Clear(); me.cards.Clear(); me.cardT = 0f; } }

    static GUIStyle row, name_;

    // Right-hand side, between the contacts and the radar; on a phone those are spoken
    // for, so in the middle, over the ship: small, and one thing at a time.
    public static void Draw(float sw, float sh, System.Action<Rect> panel)
    {
        if (me == null || me.lines.Count == 0 && me.cards.Count == 0 || Event.current.type != EventType.Repaint) return;
        Styles();
        bool touch = TouchControls.Enabled;
        float x = touch ? sw / 2 - 120f : sw - 250f, y = touch ? 140f : Mathf.Min(sh * 0.3f, sh - 480f);
        if (me.cards.Count > 0)
        {
            var c = me.cards[0];
            float t = me.cardT, a = Mathf.Clamp01(t * 5f) * Mathf.Clamp01((CardFor - t) * 3f);
            float slide = touch ? 0f : (1f - Mathf.Clamp01(t * 5f)) * 40f;
            GUI.color = new Color(1f, 1f, 1f, a);
            var r = new Rect(x + slide, y, 240f, touch ? 54f : 78f);
            GUI.Box(r, GUIContent.none, HudSkin.Panel);
            Swatch(new Rect(r.x + 12f, r.y + 12f, 6f, r.height - 24f), c.col, a);
            GUI.color = new Color(1f, 1f, 1f, a);
            GUI.Label(new Rect(r.x + 28f, r.y + 7f, 206f, 20f), c.head, HudSkin.Heading);
            GUI.Label(new Rect(r.x + 28f, r.y + 25f, 206f, 28f), c.name, name_);
            if (!touch) GUI.Label(new Rect(r.x + 28f, r.y + 50f, 206f, 20f), c.line, small);
            y += 86f;
        }
        int most = !touch ? me.lines.Count : me.cards.Count > 0 ? 0 : 2;
        for (int i = me.lines.Count - 1; i >= 0 && most > 0; i--, most--)
        {
            var l = me.lines[i];
            float a = Mathf.Clamp01(l.t * 1.6f);
            GUI.color = new Color(0.02f, 0.06f, 0.08f, a * 0.55f); // snow is as white as the words
            GUI.DrawTexture(new Rect(x, y, 240f, 22f), Texture2D.whiteTexture);
            Swatch(new Rect(x + 14f, y + 7f, 9f, 9f), Mats.Raws[l.raw].color, a);
            GUI.color = new Color(1f, 1f, 1f, a);
            GUI.Label(new Rect(x + 32f, y, 206f, 24f), l.text, row);
            y += 23f;
        }
        GUI.color = Color.white;
    }

    static GUIStyle small, count, dim;

    static void Styles()
    {
        if (row != null) return;
        row = new GUIStyle(HudSkin.Value) { fontSize = 16, wordWrap = false };
        name_ = new GUIStyle(HudSkin.Value) { fontSize = 19, wordWrap = false };
        small = new GUIStyle(HudSkin.Label) { fontSize = 13, wordWrap = false };
        dim = new GUIStyle(HudSkin.Label) { fontSize = 12, wordWrap = true };
        count = new GUIStyle(HudSkin.Value) { fontSize = 17, alignment = TextAnchor.UpperRight };
    }

    // The colour of the thing, on a dark edge so black ones show.
    static void Swatch(Rect r, Color c, float a)
    {
        GUI.color = new Color(0.6f, 0.75f, 0.8f, a * 0.55f);
        GUI.DrawTexture(new Rect(r.x - 1f, r.y - 1f, r.width + 2f, r.height + 2f), Texture2D.whiteTexture);
        GUI.color = new Color(c.r, c.g, c.b, a);
        GUI.DrawTexture(r, Texture2D.whiteTexture);
        GUI.color = Color.white;
    }

    // ── The hold, from the pause menu ────────────────────────────────────────

    static readonly string[] counts = new string[Mats.Raws.Length];
    static string tally = "";
    static int countsAt = -1;

    // True when BACK was pressed.
    public static bool DrawHold(float sw, float sh, System.Action<Rect> panel)
    {
        Styles();
        if (countsAt != Crafting.Version)
        {
            countsAt = Crafting.Version;
            int found = 0;
            for (int i = 0; i < counts.Length; i++)
            {
                if (Crafting.Found(i)) found++;
                counts[i] = Crafting.Have(i).ToString();
            }
            tally = "Found " + found + " of " + counts.Length + "   ·   can make " + Crafting.KnownCount + " of " + (Mats.Count - 1);
        }
        const int Across = 3;
        int rows = (Mats.Raws.Length + Across - 1) / Across;
        bool tight = sh < 640f;
        float line = tight ? Mathf.Floor((sh - 122f) / rows) : 54f, wide = Mathf.Min(960f, sw - 20f), cell = (wide - 32f) / Across, h = 112f + rows * line;
        float x = sw / 2 - wide / 2, y = sh / 2 - h / 2;
        panel(new Rect(x, y, wide, h));
        GUI.Label(new Rect(x + 20f, y + 12f, 300f, 28f), "MATERIALS", HudSkin.Heading);
        GUI.Label(new Rect(x + 20f, y + 32f, wide - 40f, 22f), tally, small);
        for (int i = 0; i < Mats.Raws.Length; i++)
        {
            // Down the columns, in the table's own order.
            float cx = x + 16f + i / rows * cell, cy = y + 60f + i % rows * line;
            bool found = Crafting.Found(i);
            var m = Mats.Raws[i];
            float a = found ? 1f : 0.4f;
            Swatch(new Rect(cx + 4f, cy + 5f, 12f, 12f), m.color, a);
            GUI.color = new Color(1f, 1f, 1f, a);
            GUI.Label(new Rect(cx + 24f, cy, cell - 90f, 24f), m.name, row);
            if (found) GUI.Label(new Rect(cx + cell - 72f, cy, 52f, 24f), counts[i], count);
            GUI.color = new Color(1f, 1f, 1f, found ? 0.75f : 0.9f);
            if (!tight) GUI.Label(new Rect(cx + 24f, cy + 21f, cell - 44f, 32f), m.where, dim);
            GUI.color = Color.white;
        }
        bool back = GUI.Button(new Rect(sw / 2 - 75f, y + h - 46f, 150f, 36f), "BACK", HudSkin.Button);
        if (back) SFX.Ui(SFX.Id.Click);
        return back;
    }
}
