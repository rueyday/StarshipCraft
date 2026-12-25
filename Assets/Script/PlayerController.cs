using UnityEngine;

// Reads input and feeds it to the Ship. W/S throttle, mouse pitch/yaw,
// Q/E roll, Shift boost, X brake, Space/LMB fire,
// K turns auto-aim on and off, R or the middle button sends a missile, B drops flares.
// Mk III hardware adds three: C blinks, Z flips, and RMB (or V) holds the
// gun capacitors for a charged shot. Each is inert without the block that
// grants it, so the keys are always safe to press.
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
        if (ship.Locked != null && ship.Locked != was) SFX.Ui(SFX.Id.Click, 0.35f, 1.9f);
    }

    void FireMissile()
    {
        var gm = GameManager.Instance;
        var at = ship.Locked != null ? ship.Locked : gm != null ? Targeting.Pick(ship, gm.Ships, null) : null;
        if (ship.TryMissile(at)) parked = Mathf.Min(parked, 0.001f);
        else if (ship.HasMissiles) SFX.Ui(SFX.Id.Click, 0.5f, 0.6f);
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
            return;
        }
        TickLock();

        // Mobile: the virtual stick/rail replaces mouse+keyboard entirely.
        if (TouchControls.Enabled)
        {
            ship.ThrustInput = TouchControls.Throttle;
            ship.Boost = false;
            ship.Brake = false;
            ship.Turbo = TouchControls.TurboHeld;
            ship.TorqueInput = new Vector3(-TouchControls.Steer.y, TouchControls.Steer.x, 0f);
            if (TouchControls.AnchorTap) { TouchControls.AnchorTap = false; ship.SetAnchored(!ship.Anchored); }
            if (TouchControls.ArmorTap) { TouchControls.ArmorTap = false; ship.SetArmorMode(!ship.ArmorMode); }
            if (TouchControls.AimTap) { TouchControls.AimTap = false; ToggleAim(); }
            if (TouchControls.FlareTap) { TouchControls.FlareTap = false; ship.DropFlares(); }
            if (TouchControls.MissileTap) { TouchControls.MissileTap = false; FireMissile(); }
            if (TouchControls.BlinkTap) { TouchControls.BlinkTap = false; ship.TryBlink(); }
            if (TouchControls.FlipTap) { TouchControls.FlipTap = false; ship.TryFlip(); }
            ship.SetChargeHeld(TouchControls.ChargeHeld);
            if (TouchControls.FireHeld && !TouchControls.ChargeHeld) Fire();
            return;
        }

        ship.ThrustInput = Input.GetAxis("Vertical");
        ship.Boost = Input.GetKey(KeyCode.LeftShift);
        ship.Brake = Input.GetKey(KeyCode.X);
        ship.Turbo = Input.GetKey(KeyCode.T);

        float sens = GameSettings.mouseSens * Web.MouseScale;
        float sign = GameSettings.invertY ? 1f : -1f;
        float pitch = Mathf.Clamp(Input.GetAxis("Mouse Y") * sens * sign, -1f, 1f);
        float yaw   = Mathf.Clamp(Input.GetAxis("Mouse X") * sens
                                  + Input.GetAxis("Horizontal") * 0.8f, -1f, 1f); // A/D turn too
        float roll  = Input.GetKey(KeyCode.Q) ? 1f : Input.GetKey(KeyCode.E) ? -1f : 0f;
        ship.TorqueInput = new Vector3(pitch, yaw, roll);

        if (Input.GetKeyDown(KeyCode.G)) ship.SetAnchored(!ship.Anchored);
        if (Input.GetKeyDown(KeyCode.F)) ship.SetArmorMode(!ship.ArmorMode);

        if (Input.GetKeyDown(KeyCode.K)) ToggleAim();
        if (Input.GetKeyDown(KeyCode.B)) ship.DropFlares();
        bool stuck = GameManager.Instance != null && GameManager.Instance.PlayerStranded; // R is the way home then
        if (Input.GetMouseButtonDown(2) || !stuck && Input.GetKeyDown(KeyCode.R)) FireMissile();

        // Mk III manoeuvres.
        if (Input.GetKeyDown(KeyCode.C)) ship.TryBlink();
        if (Input.GetKeyDown(KeyCode.Z)) ship.TryFlip();

        // Alt-fire winds the capacitors; normal fire stays suppressed until
        // the charged bolt goes (Ship.SetChargeHeld owns that rule).
        bool charging = Input.GetMouseButton(1) || Input.GetKey(KeyCode.V);
        ship.SetChargeHeld(charging);

        if (!charging && (Input.GetKey(KeyCode.Space) || Input.GetMouseButton(0)))
            Fire();
    }
}
