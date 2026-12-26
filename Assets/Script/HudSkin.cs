using UnityEngine;

// One skin for every screen. Everything here is rasterised once at startup
// (rounded rectangles, rings, a vignette) and handed to IMGUI as 9-sliced
// style backgrounds, so the shipyard, the story menu and the
// flight HUD all change together when a colour changes here.
//
// Rules: build once (Build), read anywhere; nothing in this file writes game
// state. Textures are tiny (32–256 px) and shared.
public static class HudSkin
{
    public static readonly Color Cyan   = new Color(0.45f, 0.95f, 1f);
    public static readonly Color Dim    = new Color(0.45f, 0.95f, 1f, 0.55f);
    public static readonly Color Ink    = new Color(0.02f, 0.06f, 0.10f);
    public static readonly Color Amber  = new Color(1f, 0.72f, 0.25f);
    public static readonly Color Good   = new Color(0.4f, 1f, 0.6f);
    public static readonly Color Warn   = new Color(1f, 0.6f, 0.3f);

    public static GUISkin Skin { get; private set; }
    public static GUIStyle Title, Heading, Body, Small, Label, Value, Button, Field, Panel;
    public static Texture2D Vignette, Ring, Dot, Bar, BarFill;

    static bool built;

    public static void Build()
    {
        if (built) return;
        built = true;

        // ── Backgrounds ─────────────────────────────────────────────────────
        var panelTex = Rounded(48, 9f, new Color(0.05f, 0.13f, 0.19f, 0.9f),
                               new Color(0.02f, 0.07f, 0.11f, 0.88f), new Color(Cyan.r, Cyan.g, Cyan.b, 0.32f), 1.5f);
        var btnTex   = Rounded(40, 7f, new Color(0.07f, 0.17f, 0.25f, 0.94f),
                               new Color(0.04f, 0.11f, 0.17f, 0.94f), new Color(Cyan.r, Cyan.g, Cyan.b, 0.6f), 1.5f);
        var btnHover = Rounded(40, 7f, new Color(0.12f, 0.3f, 0.42f, 0.97f),
                               new Color(0.08f, 0.22f, 0.32f, 0.97f), new Color(Cyan.r, Cyan.g, Cyan.b, 0.95f), 1.5f);
        var btnDown  = Rounded(40, 7f, new Color(Cyan.r, Cyan.g, Cyan.b, 0.95f),
                               new Color(0.7f, 1f, 1f, 0.95f), Color.white, 1.5f);
        var fieldTex = Rounded(40, 6f, new Color(0.02f, 0.06f, 0.1f, 0.95f),
                               new Color(0.01f, 0.04f, 0.07f, 0.95f), new Color(Cyan.r, Cyan.g, Cyan.b, 0.45f), 1.5f);
        var railTex  = Rounded(24, 5f, new Color(0.05f, 0.12f, 0.18f, 0.95f),
                               new Color(0.05f, 0.12f, 0.18f, 0.95f), new Color(Cyan.r, Cyan.g, Cyan.b, 0.3f), 1f);
        var thumbTex = Rounded(24, 11f, Cyan, new Color(0.7f, 1f, 1f), Color.white, 1f);
        Bar     = Rounded(24, 5f, new Color(0f, 0f, 0f, 0.6f), new Color(0f, 0f, 0f, 0.6f),
                          new Color(Cyan.r, Cyan.g, Cyan.b, 0.35f), 1f);
        BarFill = Rounded(24, 4f, Color.white, Color.white, Color.white, 0f);
        Vignette = RadialVignette(256);
        Ring = RingTex(64, 22f, 2f);
        Dot = Rounded(16, 8f, Color.white, Color.white, Color.white, 0f);

        // ── Skin: default-styled widgets (GUI.Button without a style, the
        //    choice card, touch buttons) pick this up through GUI.skin. ─────
        Skin = Object.Instantiate(GUI.skin);
        Skin.hideFlags = HideFlags.HideAndDontSave;
        // A browser has no system fonts to borrow glyphs from, and Unity's
        // built-in one there lacks the dash and dots half the HUD uses.
        if (Web.Active) Skin.font = Resources.Load<Font>("Fonts/LiberationSans-Regular");

        Button = Skin.button;
        SetBg(Button.normal, btnTex, Cyan);
        SetBg(Button.hover, btnHover, Color.white);
        SetBg(Button.active, btnDown, Ink);
        SetBg(Button.focused, btnTex, Cyan);
        SetBg(Button.onNormal, btnTex, Cyan);
        SetBg(Button.onHover, btnHover, Color.white);
        SetBg(Button.onActive, btnDown, Ink);
        SetBg(Button.onFocused, btnTex, Cyan);
        Button.border = new RectOffset(12, 12, 12, 12);
        Button.padding = new RectOffset(10, 10, 4, 4);
        Button.fontSize = 20;
        Button.fontStyle = FontStyle.Bold;
        Button.alignment = TextAnchor.MiddleCenter;

        Field = Skin.textField;
        SetBg(Field.normal, fieldTex, Color.white);
        SetBg(Field.hover, fieldTex, Color.white);
        SetBg(Field.focused, fieldTex, Color.white);
        SetBg(Field.active, fieldTex, Color.white);
        Field.border = new RectOffset(12, 12, 12, 12);
        Field.padding = new RectOffset(10, 10, 6, 6);
        Field.fontSize = 18;

        var rail = Skin.horizontalSlider;
        SetBg(rail.normal, railTex, Color.white);
        rail.border = new RectOffset(8, 8, 8, 8);
        rail.fixedHeight = 8f;
        rail.margin = new RectOffset(0, 0, 0, 0);
        rail.overflow = new RectOffset(0, 0, -5, -5);
        var thumb = Skin.horizontalSliderThumb;
        SetBg(thumb.normal, thumbTex, Color.white);
        SetBg(thumb.hover, thumbTex, Color.white);
        SetBg(thumb.active, thumbTex, Color.white);
        thumb.fixedWidth = 18f;
        thumb.fixedHeight = 18f;
        thumb.border = new RectOffset(0, 0, 0, 0);

        Panel = new GUIStyle(GUI.skin.box);
        SetBg(Panel.normal, panelTex, Cyan);
        Panel.border = new RectOffset(14, 14, 14, 14);

        // ── Text ─────────────────────────────────────────────────────────────
        Title = new GUIStyle(GUI.skin.label)
        { fontSize = 52, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
        Title.normal.textColor = Cyan;

        Heading = new GUIStyle(GUI.skin.label)
        { fontSize = 15, fontStyle = FontStyle.Bold, alignment = TextAnchor.UpperLeft };
        Heading.normal.textColor = Dim;

        Body = new GUIStyle(GUI.skin.label)
        { fontSize = 24, alignment = TextAnchor.MiddleCenter, wordWrap = true };
        Body.normal.textColor = Color.white;

        Small = new GUIStyle(GUI.skin.label)
        { fontSize = 17, alignment = TextAnchor.UpperLeft, wordWrap = true };
        Small.normal.textColor = Cyan;

        checkText = new GUIStyle(Small) { wordWrap = false, padding = new RectOffset(30, 0, 2, 0) };
        checkText.onNormal.textColor = checkText.hover.textColor = checkText.onHover.textColor = Color.white;

        Label = new GUIStyle(Small) { wordWrap = false };
        Label.normal.textColor = Dim;

        Value = new GUIStyle(Small) { wordWrap = false, fontStyle = FontStyle.Bold };
        Value.normal.textColor = Color.white;
    }

    static void SetBg(GUIStyleState s, Texture2D tex, Color text)
    {
        s.background = tex;
        s.textColor = text;
    }

    // ── Drawing helpers (read-only) ──────────────────────────────────────────

    // A rounded, bordered panel with a thin accent line under its top edge.
    public static void DrawPanel(Rect r)
    {
        GUI.Box(r, GUIContent.none, Panel);
        GUI.color = new Color(Cyan.r, Cyan.g, Cyan.b, 0.22f);
        GUI.DrawTexture(new Rect(r.x + 12f, r.y + 1.5f, r.width - 24f, 1f), Texture2D.whiteTexture);
        GUI.color = Color.white;
    }

    // The size this style needs for the words to fit on one line of that width.
    static readonly GUIContent said = new GUIContent();
    static int SizeFor(GUIStyle style, string s, float width)
    {
        int was = style.fontSize, size = was;
        said.text = s;
        for (; size > 10; size--) { style.fontSize = size; if (style.CalcSize(said).x <= width) break; }
        style.fontSize = was;
        return size;
    }

    // Smaller words rather than words cut off.
    public static void OneLine(Rect r, string s, GUIStyle style)
    {
        int was = style.fontSize;
        style.fontSize = SizeFor(style, s, r.width);
        GUI.Label(r, s, style);
        style.fontSize = was;
    }
    public static bool OneLineButton(Rect r, string s, GUIStyle style)
    {
        int was = style.fontSize;
        style.fontSize = SizeFor(style, s, r.width);
        bool hit = GUI.Button(r, s, style);
        style.fontSize = was;
        return hit;
    }

    // A box to tick: Unity's own is too small and dark to read here.
    static GUIStyle checkText;
    public static bool Check(Rect r, bool on, string label)
    {
        var box = new Rect(r.x, r.y + 3f, 20f, 20f);
        GUI.DrawTexture(box, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, new Color(0.01f, 0.04f, 0.07f, 0.95f), 0f, 4f);
        GUI.DrawTexture(box, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, Cyan, on ? 2f : 1f, 4f);
        if (on) GUI.DrawTexture(new Rect(box.x + 5f, box.y + 5f, 10f, 10f), Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, Cyan, 0f, 2f);
        return GUI.Toggle(r, on, label, checkText);
    }

    // Rounded progress bar: dark track, coloured fill.
    public static void DrawBar(Rect r, float fill01, Color fillCol)
    {
        GUI.color = Color.white;
        GUI.DrawTexture(r, Bar, ScaleMode.StretchToFill, true, 0f, Color.white, Vector4.zero, Vector4.one * 5f);
        float w = Mathf.Max(0f, (r.width - 4f) * Mathf.Clamp01(fill01));
        if (w > 1f)
            GUI.DrawTexture(new Rect(r.x + 2f, r.y + 2f, w, r.height - 4f), BarFill,
                            ScaleMode.StretchToFill, true, 0f, fillCol, Vector4.zero, Vector4.one * 4f);
        GUI.color = Color.white;
    }

    // ── Rasterisers ──────────────────────────────────────────────────────────

    // Anti-aliased rounded rectangle: vertical gradient fill (`top` is the
    // lighter, upper edge — SetPixels row 0 is the texture's BOTTOM), bordered.
    // Meant to be 9-sliced, so corners are the only detail.
    static Texture2D Rounded(int size, float radius, Color top, Color bottom, Color border, float bw)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        var px = new Color[size * size];
        float half = size * 0.5f;
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = Mathf.Abs(x + 0.5f - half) - (half - radius - 0.5f);
                float dy = Mathf.Abs(y + 0.5f - half) - (half - radius - 0.5f);
                float d = Mathf.Sqrt(Mathf.Max(dx, 0f) * Mathf.Max(dx, 0f) + Mathf.Max(dy, 0f) * Mathf.Max(dy, 0f))
                        + Mathf.Min(Mathf.Max(dx, dy), 0f) - radius;
                float outer = Mathf.Clamp01(0.5f - d);          // inside the shape
                float inner = Mathf.Clamp01(0.5f - (d + bw));   // inside the border
                Color fill = Color.Lerp(bottom, top, (float)y / (size - 1));
                Color c = Color.Lerp(border, fill, bw > 0f ? inner : 1f);
                c.a = bw > 0f ? Mathf.Lerp(border.a, fill.a, inner) * outer : fill.a * outer;
                px[y * size + x] = c;
            }
        tex.SetPixels(px);
        tex.Apply();
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;
        tex.hideFlags = HideFlags.HideAndDontSave;
        return tex;
    }

    static Texture2D RingTex(int size, float radius, float width)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        var px = new Color[size * size];
        float half = size * 0.5f;
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float d = Mathf.Abs(Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(half, half)) - radius);
                float a = Mathf.Clamp01(width * 0.5f + 0.5f - d);
                px[y * size + x] = new Color(1f, 1f, 1f, a);
            }
        tex.SetPixels(px);
        tex.Apply();
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.hideFlags = HideFlags.HideAndDontSave;
        return tex;
    }

    // White with alpha rising toward the corners; tint it with GUI.color.
    static Texture2D RadialVignette(int size)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        var px = new Color[size * size];
        float half = size * 0.5f;
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float d = Vector2.Distance(new Vector2(x, y), new Vector2(half, half)) / half; // 1 at the edge midpoint
                float a = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((d - 0.55f) / 0.75f));
                px[y * size + x] = new Color(1f, 1f, 1f, a);
            }
        tex.SetPixels(px);
        tex.Apply();
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.hideFlags = HideFlags.HideAndDontSave;
        return tex;
    }
}
