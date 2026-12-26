using UnityEngine;

// Taking a ship and going aboard her (VI-3, the Ardent). She stands off the
// carrier from the start of the mission, is shot to a standstill when the story
// says so (generators, then engines; her reactor is left alone, she must not
// burn), and then L by her bay flies the ship in. Inside, her hull is put away
// and the walkable decks (Interior) stand in its place, so the bay's mouth and
// the bridge window look out on the real sky. OnFoot runs the pilot; this keeps
// what outlives a visit: couplings thrown, guards down, and the dip to black.
public static class Boarding
{
    const string Name = "ARDENT";
    const int Size = 1;

    public static Warship Hull { get; private set; }
    public static Interior Decks { get; private set; }

    static float dark, side;
    static bool hold;           // the screen is on its way to black
    static int thrown, felled;  // bits
    static int gens, engines, guns;
    static string goal = "";

    // ── The mission ──────────────────────────────────────────────────────────

    public static bool Fighting => Hull != null && !Hull.Shut;
    public static string Goal => goal;
    public static float Left01
    {
        get
        {
            float left = 0f, all = 0f;
            foreach (var p in Hull.Parts)
                if (p.kind == Warship.Kind.Shield || p.kind == Warship.Kind.Engine) { left += Mathf.Max(0f, p.hp); all += p.max; }
            return left / all;
        }
    }

    public static bool Thrown(int i) => (thrown >> i & 1) == 1;
    public static void Throw(int i) { thrown |= 1 << i; }
    public static bool Powered => thrown == 3 || Campaign.StepsTo("POWER") < 0;
    public static bool Felled(int i) => (felled >> i & 1) == 1;
    public static void Fell(int i) { felled |= 1 << i; }

    // Once a frame while flying (GameManager.Update).
    public static void Tick(GameManager gm)
    {
        dark = Mathf.MoveTowards(dark, hold ? 1f : 0f, Time.deltaTime / 0.55f);
        int away = Campaign.StepsTo("DOCK");
        if (away == Campaign.Never) { if (Hull != null) Clear(); return; }
        if (gm.Surface != null || gm.InTransit || Decks != null) return;
        if (Hull == null) Raise(gm);
        if (away == 1 && Hull.Shut)
        {
            Hull.Shut = false;
            gens = Hull.Up(Warship.Kind.Shield);
            engines = Hull.Up(Warship.Kind.Engine);
            guns = Hull.Up(Warship.Kind.Turret);
        }
        if (away <= 0) Silence();
        if (Fighting) Fight(gm);
    }

    static void Raise(GameManager gm)
    {
        Vector3 at = FleetBattle.Site(gm, gm.Home, new System.Random(63));
        Hull = Warship.Create(gm.Space, Name, Size, Faction.Ally, at, Quaternion.identity); // the Concord's paint
        Hull.Turn(Faction.Enemy);
        Hull.Shut = true;
        Hull.Reactor.hp = 0f;
        if (Hull.Reactor.lit != null) Hull.Reactor.lit.enabled = false;
        side = gm.Home.x < at.x ? -1f : 1f; // her bay faces the way the pilot comes
        Cradle();
        goal = "";
    }

    // The way in: a lit box standing out of her flank.
    static readonly Vector3 Mouth = new Vector3(38f, -2f, -91f);
    static Vector3 MouthAt => Hull.transform.position + new Vector3(Mouth.x * side, Mouth.y, Mouth.z);
    static Vector3 Out => Vector3.right * side;

    static void Cradle()
    {
        var k = new KitMesh(9f);
        Color hull = new Color(0.6f, 0.62f, 0.65f), trim = new Color(0.16f, 0.36f, 0.55f), lit = KitMesh.Glow(new Color(0.55f, 0.85f, 1f));
        const float Deep = 18f, Wide = 26f, High = 15f;
        for (int s = -1; s <= 1; s += 2)
        {
            k.Slab(new Vector3(0f, s * (High * 0.5f + 1f), -Deep * 0.5f), Quaternion.identity, new Vector3(Wide + 4f, 2f, Deep), hull);
            k.Slab(new Vector3(s * (Wide * 0.5f + 1f), 0f, -Deep * 0.5f), Quaternion.identity, new Vector3(2f, High, Deep - 0.4f), hull);
            k.Slab(new Vector3(0f, s * (High * 0.5f - 0.2f), -0.7f), Quaternion.identity, new Vector3(Wide - 0.8f, 0.36f, 0.5f), lit);
            k.Slab(new Vector3(s * (Wide * 0.5f - 0.2f), 0f, -0.7f), Quaternion.identity, new Vector3(0.36f, High - 0.8f, 0.5f), lit);
            k.Slab(new Vector3(0f, s * (High * 0.5f + 2.2f), -5f), Quaternion.identity, new Vector3(9f, 0.9f, 7f), trim);
            for (int i = 0; i < 4; i++) k.Slab(new Vector3(s * 5f, -High * 0.5f + 0.06f, -2.5f - i * 3.4f), Quaternion.identity, new Vector3(0.5f, 0.12f, 2f), lit);
        }
        k.Slab(new Vector3(0f, 0f, -15f), Quaternion.identity, new Vector3(Wide, High, 0.6f), new Color(0.03f, 0.035f, 0.045f));
        var go = new GameObject("Bay");
        go.transform.SetPositionAndRotation(MouthAt, Quaternion.LookRotation(Out));
        go.transform.SetParent(Hull.transform, true); // keeping its own size: her hull is scaled
        go.AddComponent<MeshFilter>().sharedMesh = k.Build("Bay");
        go.AddComponent<OwnMesh>();
        go.AddComponent<MeshRenderer>().sharedMaterial = SurfaceWorld.Plated;
        var box = go.AddComponent<BoxCollider>();
        box.center = new Vector3(0f, 0f, -Deep * 0.5f);
        box.size = new Vector3(Wide + 4f, High + 4f, Deep);
    }

    static void Fight(GameManager gm)
    {
        int g = Hull.Up(Warship.Kind.Shield), e = Hull.Up(Warship.Kind.Engine), t = Hull.Up(Warship.Kind.Turret);
        if (g < gens) gm.AnnounceMsg(g > 0 ? "GENERATOR DOWN — " + g + " TO GO" : "SHIELDS DOWN — TAKE HER ENGINES");
        else if (e < engines && e > 0) gm.AnnounceMsg("ENGINE OUT — " + e + " TO GO");
        else if (t < guns && t == 0) gm.AnnounceMsg("HER GUNS ARE SILENT");
        gens = g; engines = e; guns = t;
        if (g + e > 0) return;
        Silence();
        gm.Bounty(Hull.transform.position + Out * 60f, Vector3.zero, 3000);
        gm.AnnounceMsg("THE ARDENT IS ADRIFT");
        Campaign.Instance.CapitalDown();
    }

    // Everything on her dark, however it came to that.
    static void Silence()
    {
        if (Hull.Broken || Hull.Shut && Hull.Up(Warship.Kind.Engine) == 0) return;
        foreach (var p in Hull.Parts)
        {
            p.hp = 0f;
            if (p.lit != null) p.lit.enabled = false;
        }
        Hull.Shut = true;
    }

    // From Campaign.RefreshHudText, ten times a second.
    public static void Words()
    {
        if (!Fighting) return;
        int all = Hull.Total(Warship.Kind.Shield), e = Hull.Total(Warship.Kind.Engine);
        goal = gens > 0 ? "Shield generators  " + (all - gens) + " / " + all : "Engines  " + (e - engines) + " / " + e;
    }

    public static string How(string act, bool touch)
    {
        if (Decks == null) return touch ? "Fly up to her bay, tap DOCK" : "Fly up to her bay, then " + Keys.Name(Key.Land);
        if (act == "DOCK") return "Coming in";
        if (act != "POWER") return "Walk to the bridge" + (touch ? "" : ", then " + Keys.Name(Key.Use));
        return (touch ? "Throw the couplings  " : Keys.Name(Key.Use) + " at each coupling  ") + ((thrown & 1) + (thrown >> 1)) + " / 2";
    }

    // Where the story's marker for her hangs.
    public static bool Marker(Vector3 from, out Vector3 at)
    {
        at = Vector3.zero;
        if (Decks != null) { at = Decks.Goal(from); return true; }
        if (Hull == null) return false;
        at = Campaign.StepsTo("DOCK") > 0 ? Hull.transform.position : MouthAt;
        return true;
    }

    // ── Going in and coming out ──────────────────────────────────────────────

    // The note under the crosshair, when L would dock from here.
    public static string Offer(GameManager gm)
    {
        var s = gm.PlayerShip;
        if (Hull == null || Decks != null || gm.Foot != null || gm.InTransit || Campaign.StepsTo("DOCK") > 0 || s == null || s.Body == null || s.ThrusterCount == 0 || s.Big) return "";
        Vector3 off = s.transform.position - MouthAt;
        bool there = off.sqrMagnitude < 280f * 280f && Vector3.Dot(off, Out) > 12f && (s.Body.isKinematic || s.Body.velocity.sqrMagnitude < 90f * 90f);
        return there ? Keys.Prompt(Key.Land, "DOCK WITH THE ARDENT") : "";
    }

    // The ship flying itself in: out in front of the mouth, then through it.
    public static void Approach(Vector3 from, Quaternion was, float k, out Vector3 at, out Quaternion turn)
    {
        float e = k * k * (3f - 2f * k);
        Vector3 door = MouthAt - Out * 6f, front = MouthAt + Out * Mathf.Min(90f, (from - MouthAt).magnitude * 0.6f);
        at = Vector3.Lerp(Vector3.Lerp(from, front, e), Vector3.Lerp(front, door, e), e);
        turn = Quaternion.Slerp(was, Quaternion.LookRotation(-Out), Mathf.Clamp01(e * 1.7f));
    }
    public static float ApproachTime(Vector3 from) => Mathf.Clamp((from - MouthAt).magnitude / 55f, 2f, 4.5f);
    // From outside and to one side, watching the ship go in.
    public static Vector3 WatchFrom(Vector3 ship, float size) => ship + Out * (size * 1.5f + 14f) + new Vector3(0f, size * 0.3f + 4f, size * 0.5f + 5f);

    static Interior next;
    // Builds the decks while the ship is on its way. True when they are ready and nobody can see.
    public static bool Prepare(bool arriving)
    {
        if (next == null) next = Interior.Begin(Hull.transform.position);
        bool more = next.Step();
        if (arriving) hold = true;
        return !more && dark >= 1f;
    }

    public static Interior Enter(Ship ship)
    {
        Decks = next;
        next = null;
        Hull.gameObject.SetActive(false);
        Decks.gameObject.SetActive(true);
        Layer(ship, Interior.Layer);
        hold = false;
        return Decks;
    }

    // Behind black again: her hull is back, and the ship is clear of it.
    public static bool Fade() { hold = true; return dark >= 1f; }
    public static void Blink() { dark = 1f; }

    public static void Leave(Ship ship)
    {
        hold = false;
        if (Decks == null) return;
        Object.Destroy(Decks.gameObject);
        Decks = null;
        if (Hull != null) Hull.gameObject.SetActive(true);
        if (ship == null || Hull == null) return;
        Layer(ship, 0);
        ship.transform.SetPositionAndRotation(MouthAt + Out * (50f + ship.HullSize.z), Quaternion.LookRotation(Out));
        ship.Body.position = ship.transform.position;
        ship.Body.rotation = ship.transform.rotation;
    }

    // All but the root, which carries the collider.
    static void Layer(Ship ship, int layer)
    {
        foreach (var t in ship.GetComponentsInChildren<Transform>(true)) if (t != ship.transform) t.gameObject.layer = layer;
    }

    // From GameManager.ClearWorld. The hull itself goes with FleetBattle's.
    public static void Clear()
    {
        if (Decks != null) Object.Destroy(Decks.gameObject);
        if (next != null) Object.Destroy(next.gameObject);
        if (Hull != null) Object.Destroy(Hull.gameObject);
        Decks = next = null;
        Hull = null;
        hold = false;
        dark = 0f;
        thrown = felled = 0;
        goal = "";
    }

    // ── On the glass ─────────────────────────────────────────────────────────

    public static void Shade(float sw, float sh)
    {
        if (dark <= 0f) return;
        GUI.color = new Color(0f, 0f, 0f, Mathf.Clamp01(dark * 1.15f));
        GUI.DrawTexture(new Rect(0f, 0f, sw, sh), Texture2D.whiteTexture);
        GUI.color = Color.white;
    }

    public static void Draw(float sh, float ui, Camera cam)
    {
        if (Fighting && Hull.gameObject.activeInHierarchy) FleetBattle.Brackets(Hull, sh, ui, cam);
    }
}
