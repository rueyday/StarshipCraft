using UnityEngine;

// Reads input and feeds it to the Ship: the mouse steers, Keys.cs says which key
// does what. Mk III hardware and the tools (Gear.cs) are inert without the block
// that grants them, so every key is always safe to press. Left or right tapped twice
// sidesteps (RCS Mk II).
public class PlayerController : MonoBehaviour
{
    Ship ship;

    // A parked ship is off limits until its pilot first throttles up or fires:
    // hostiles used to ram newcomers on the deck while they read the controls.
    // Capped, so sitting still can't win a mission.
    const float ParkedGrace = 30f;
    float parked = ParkedGrace;

    void Awake()
    {
        ship = GetComponent<Ship>();
        ship.Invulnerable = true;
    }

    // Back in the seat of a ship left on the ground: the same grace again.
    public void Park()
    {
        parked = ParkedGrace;
        ship.Invulnerable = true;
    }

    void LateUpdate()
    {
        if (parked <= 0f) return;
        bool flown = Mathf.Abs(ship.ThrustInput) > 0.05f || ship.Turbo;
        parked = flown ? 0f : parked - Time.deltaTime;
        if (parked <= 0f) ship.Invulnerable = false;
    }

    // Auto-aim keeps hold of one hostile near the nose; the guns do the rest.
    float lockT;
    void TickLock()
    {
        var gm = GameManager.Instance;
        if (gm == null || !GameSettings.AutoAim) { ship.Locked = null; return; }
        lockT -= Time.deltaTime;
        if (lockT > 0f && ship.Locked != null) return;
        lockT = 0.1f;
        var was = ship.Locked;
        ship.Locked = Targeting.Pick(ship, gm.Ships, was);
        if (ship.Locked != null && ship.Locked != was) SFX.Ui(SFX.Id.Lock, 0.5f);
    }

    readonly SideTap sidestep = new SideTap();

    void FireMissile()
    {
        var gm = GameManager.Instance;
        var at = ship.Locked != null ? ship.Locked : gm != null ? Targeting.Pick(ship, gm.Ships, null) : null;
        if (ship.TryMissile(at)) parked = Mathf.Min(parked, 0.001f);
        else if (ship.HasMissiles) SFX.Ui(SFX.Id.Deny, 0.6f);
    }

    void Tool(int kind, bool down, bool held)
    {
        if (!down && !held || ship.Gear == null) return;
        if (ship.Gear.Use(kind, down, held)) parked = Mathf.Min(parked, 0.001f);
        else if (down && !ship.Gear.Has(kind) && GameManager.Instance != null)
            GameManager.Instance.AnnounceMsg("NO " + ShipBlueprint.TypeName(Gear.BlockOf(kind)).ToUpper() + " ABOARD — FIT ONE IN THE SHIPYARD");
    }

    // Down or up; the next world remembers which.
    void ToggleLanding()
    {
        var gm = GameManager.Instance;
        string no = !ship.HasLanding ? "NO LANDING GEAR LEFT — SALVAGE BRINGS IT BACK" : gm == null || gm.Surface == null ? "LANDING GEAR ONLY WORKS OVER A PLANET" : "";
        if (no.Length > 0)
        {
            SFX.Ui(SFX.Id.Deny, 0.6f);
            if (gm != null) gm.AnnounceMsg(no);
            return;
        }
        ship.SetLanding(!ship.LandingOn);
        GameSettings.LandingGear = ship.LandingOn;
        if (ship.LandingOn) Campaign.Did("LANDING");
    }

    static void ToggleAim()
    {
        GameSettings.AutoAim = !GameSettings.AutoAim;
        SFX.Ui(SFX.Id.Click, 0.7f, GameSettings.AutoAim ? 1.4f : 0.8f);
        if (GameManager.Instance != null) GameManager.Instance.AnnounceMsg(GameSettings.AutoAim ? "AUTO-AIM ON" : "AUTO-AIM OFF");
    }

    void Fire()
    {
        parked = Mathf.Min(parked, 0.001f); // LateUpdate ends the grace
        ship.TryFire();
    }

    void Update()
    {
        // Map view and free cam borrow WASD/mouse — the ship just drifts.
        if (GameManager.Instance != null && GameManager.Instance.ShipInputSuspended)
        {
            ship.ThrustInput = 0f;
            ship.TorqueInput = Vector3.zero;
            ship.Boost = ship.Brake = ship.Turbo = false;
            ship.SetChargeHeld(false);
            ship.Locked = null;
            TouchControls.ClearTaps();
            return;
        }
        TickLock();

        // Mobile: the virtual stick/rail replaces mouse+keyboard entirely.
        if (TouchControls.Enabled)
        {
            ship.ThrustInput = TouchControls.Throttle;
            ship.Boost = Race.On && TouchControls.TurboHeld; // the rivals burn all the way round
            ship.Brake = false;
            ship.Turbo = TouchControls.TurboHeld && !Race.On;
            ship.TorqueInput = new Vector3(-TouchControls.Steer.y, TouchControls.Steer.x, 0f);
            if (TouchControls.AnchorTap) { TouchControls.AnchorTap = false; ship.SetAnchored(!ship.Anchored); }
            if (TouchControls.ArmorTap) { TouchControls.ArmorTap = false; ship.SetArmorMode(!ship.ArmorMode); }
            if (TouchControls.AimTap) { TouchControls.AimTap = false; ToggleAim(); }
            if (TouchControls.FlareTap) { TouchControls.FlareTap = false; ship.DropFlares(); }
            if (TouchControls.MissileTap) { TouchControls.MissileTap = false; FireMissile(); }
            if (TouchControls.DodgeTap) { TouchControls.DodgeTap = false; ship.TryDodge(TouchControls.Steer.x < -0.1f ? -1 : 1); }
            if (TouchControls.LandingTap) { TouchControls.LandingTap = false; ToggleLanding(); }
            if (TouchControls.BlinkTap) { TouchControls.BlinkTap = false; ship.TryBlink(); }
            if (TouchControls.FlipTap) { TouchControls.FlipTap = false; ship.TryFlip(); }
            ship.SetChargeHeld(TouchControls.ChargeHeld);
            for (int i = 0; i < Gear.Kinds; i++) Tool(i, TouchControls.GearTap[i], TouchControls.GearHeld[i]);
            if (TouchControls.FireHeld && !TouchControls.ChargeHeld) Fire();
            return;
        }

        ship.ThrustInput = Keys.Along;
        ship.Boost = Keys.Held(Key.Boost);
        ship.Brake = Keys.Held(Key.Brake);
        ship.Turbo = Keys.Held(Key.Turbo) && !Race.On; // no straight-lining a race

        float sens = GameSettings.mouseSens * Web.MouseScale;
        float sign = GameSettings.invertY ? 1f : -1f;
        float pitch = Mathf.Clamp(Input.GetAxis("Mouse Y") * sens * sign, -1f, 1f);
        float yaw   = Mathf.Clamp(Input.GetAxis("Mouse X") * sens
                                  + Keys.Across * 0.8f, -1f, 1f); // A/D turn too
        float roll  = Keys.Held(Key.RollLeft) ? 1f : Keys.Held(Key.RollRight) ? -1f : 0f;
        ship.TorqueInput = new Vector3(pitch, yaw, roll);

        if (Keys.Down(Key.Anchor)) ship.SetAnchored(!ship.Anchored);
        if (Keys.Down(Key.Armor)) ship.SetArmorMode(!ship.ArmorMode);

        if (Keys.Down(Key.Landing)) ToggleLanding();
        if (Keys.Down(Key.AutoAim)) ToggleAim();
        if (Keys.Down(Key.Flares)) ship.DropFlares();
        bool stuck = GameManager.Instance != null && GameManager.Instance.PlayerStranded; // the same key is the way home then
        if (!stuck && Keys.Down(Key.Missile)) FireMissile();

        int step = sidestep.Feed(Keys.Held(Key.Left), Keys.Held(Key.Right), Time.time);
        if (step != 0) ship.TryDodge(step);

        // Mk III manoeuvres.
        if (Keys.Down(Key.Blink)) ship.TryBlink();
        if (Keys.Down(Key.Flip)) ship.TryFlip();

        for (int i = 0; i < Gear.Kinds; i++) Tool(i, Keys.Down(Key.Laser + i), Keys.Held(Key.Laser + i));

        // Alt-fire winds the capacitors; normal fire stays suppressed until
        // the charged bolt goes (Ship.SetChargeHeld owns that rule).
        bool charging = Keys.Held(Key.Charge);
        ship.SetChargeHeld(charging);

        if (!charging && Keys.Held(Key.Fire))
            Fire();
    }
}

// Left and right also turn the ship, so only two quick taps on the same side count: a
// short press, let go, and pressed again at once. Holding or correcting never does.
public class SideTap
{
    public const float Short = 0.2f, Gap = 0.22f;
    const int Both = 2;
    int held, tapped;
    float since;

    // -1 or 1 on the frame of the second press.
    public int Feed(bool left, bool right, float now)
    {
        int side = left && right ? Both : left ? -1 : right ? 1 : 0;
        if (side == held) return 0;
        bool quick = now - since <= (held != 0 ? Short : Gap);
        int was = held;
        held = side;
        since = now;
        if (side == 0) { tapped = quick && was != Both ? was : 0; return 0; }
        bool twice = was == 0 && quick && tapped == side;
        tapped = 0;
        if (!twice) return 0;
        since = float.MinValue; // this press is spent: it can't be the first of another two
        return side;
    }
}
