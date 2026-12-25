using UnityEngine;
#if UNITY_WEBGL && !UNITY_EDITOR
using System.Runtime.InteropServices;
#endif

// What a browser does differently, in one place. Every member is inert (or the
// plain desktop behaviour) outside a WebGL build.
public static class Web
{
#if UNITY_WEBGL && !UNITY_EDITOR
    public const bool Active = true;
    [DllImport("__Internal")] static extern void WebCopyText(string text, string label);
    [DllImport("__Internal")] static extern string WebAskText(string prompt);
    [DllImport("__Internal")] static extern int WebHasMouse();
    [DllImport("__Internal")] static extern void WebGrabMouse();
    [DllImport("__Internal")] static extern void WebReady();
    [DllImport("__Internal")] static extern int WebScreen();
    [DllImport("__Internal")] static extern void WebToggleScreen();
    [DllImport("__Internal")] static extern void WebSaveMirror(string save);
    [DllImport("__Internal")] static extern string WebLoadMirror();
    [DllImport("__Internal")] static extern void WebKeepStorage();
#else
    public const bool Active = false;
#endif

    static bool announced;

    // The page keeps its loading screen up until the world is built.
    public static void Ready()
    {
        if (announced) return;
        announced = true;
#if UNITY_WEBGL && !UNITY_EDITOR
        WebReady();
#endif
    }

    // Full screen goes through the page: Screen.fullScreen waits for the NEXT
    // click, by which time the browser may refuse it.
#if UNITY_WEBGL && !UNITY_EDITOR
    public static bool CanFullScreen => WebScreen() >= 0;
    public static bool FullScreen => WebScreen() == 1;
    public static void ToggleFullScreen() { WebToggleScreen(); }
#else
    public static bool CanFullScreen => false;
    public static bool FullScreen => Screen.fullScreen;
    public static void ToggleFullScreen() { }
#endif

    // A second copy of the save in localStorage (see SaveGame).
#if UNITY_WEBGL && !UNITY_EDITOR
    public static void SaveMirror(string save) { WebSaveMirror(save); }
    public static string LoadMirror() { return WebLoadMirror(); }
    public static void KeepStorage() { WebKeepStorage(); }
#else
    public static void SaveMirror(string save) { }
    public static string LoadMirror() { return ""; }
    public static void KeepStorage() { }
#endif

    public static void Copy(string text, string label = "Your ship code:")
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        WebCopyText(text, label);
#else
        GUIUtility.systemCopyBuffer = text;
#endif
    }

    public static string Paste(string prompt = "Paste a ship code:")
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        string text = WebAskText(prompt);
        Input.ResetInputAxes(); // the dialog swallowed the key-up
        return text;
#else
        return GUIUtility.systemCopyBuffer;
#endif
    }

    // ── Mouse capture ────────────────────────────────────────────────────────
    // The browser owns Esc: it releases the mouse and the game may never see
    // the key. Losing the mouse in flight therefore IS the pause key. Taking it
    // needs a click, and Chrome refuses for about a second after an Esc, so
    // until it is ours we ask for a click rather than pausing again.

    static bool held;          // the browser has actually given us the mouse
    static float lostAt = -10f, gotAt = -10f;

    public static bool NeedsClick { get; private set; }

    // Browsers report a mouse move at twice what a desktop build does. And
    // until the mouse is ours it is only a pointer crossing the page.
    public static float MouseScale => !Active ? 1f
        : NeedsClick || Time.unscaledTime - gotAt < 0.15f ? 0f // the grab itself reads as a huge jerk
        : 0.5f;

    // True on the frame the player let go of the mouse. wantMouse: flying.
    public static bool LostMouse(bool wantMouse)
    {
        if (!Active || TouchControls.Enabled || !wantMouse)
        {
            held = NeedsClick = false;
            return false;
        }
        if (HasMouse)
        {
            if (!held) gotAt = Time.unscaledTime;
            held = true;
            NeedsClick = false;
            return false;
        }
        if (held)
        {
            held = false;
            lostAt = Time.unscaledTime;
            return true;
        }
        NeedsClick = true;
        if (Input.GetMouseButtonDown(0)) { Capture(); }
        return false;
    }

    // Ask the page, not Unity: Cursor.lockState reports what was requested, even
    // when the browser turned the request down.
#if UNITY_WEBGL && !UNITY_EDITOR
    static bool HasMouse => WebHasMouse() != 0;
#else
    static bool HasMouse => true;
#endif

    // Call from a click: a menu button that leads back to flying.
    public static void Capture()
    {
        if (!Active || TouchControls.Enabled) return;
        Cursor.lockState = CursorLockMode.None; // or a refused request looks already granted
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
#if UNITY_WEBGL && !UNITY_EDITOR
        WebGrabMouse();
#endif
    }

    // Some browsers do deliver the Esc as well; don't let it undo the pause.
    public static bool SwallowEsc => Active && Time.unscaledTime - lostAt < 0.4f;
}
