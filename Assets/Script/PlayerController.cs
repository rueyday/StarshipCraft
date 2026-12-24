using UnityEngine;

// Reads input and feeds it to the Ship. W/S throttle, mouse pitch/yaw,
// Q/E roll, Shift boost, X brake, Space/LMB fire.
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

    void LateUpdate()
    {
        if (parked <= 0f) return;
        bool flown = Mathf.Abs(ship.ThrustInput) > 0.05f || ship.Turbo;
        parked = flown ? 0f : parked - Time.deltaTime;
        if (parked <= 0f) ship.Invulnerable = false;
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
            return;
        }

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
