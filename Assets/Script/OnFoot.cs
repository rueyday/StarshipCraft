using UnityEngine;

// The pilot out of the ship. L sets the ship down by itself and opens the
// hatch; from there it is a third-person walk: WASD and mouse, Shift to run,
// Space to jump and (held) burn the jump pack, F for the speeder bike, E to
// board or talk, R to call the ship over. GameManager.Focus is whichever of
// the two you are, and the world streams, loops and is solid around that.
// The parked ship is anchored and out of everyone's sights until it flies.
// Aboard another ship it is the same walk with an Interior for ground: `world`
// is null and `decks` isn't.
public class OnFoot : MonoBehaviour
{
    // The third way is out on the pilot's own capital ship, in open space: `topside`,
    // the hull itself is the ground, and neither of the other two is set.
    enum Phase { Docking, Landing, Out, Calling, Leaving }

    const float WalkSpeed = 4.6f, RunSpeed = 10.5f, JumpSpeed = 6.2f, JetClimb = 7.5f, JetCruise = 17f;
    // The jetpack flies, but it is no ship: slow, and dry in seconds. Garages
    // sell bigger cells and a hotter bike (CityLife).
    static readonly float[] JetTime = { 7f, 10.5f, 15f }, Cruise = { 46f, 54f, 62f }, Sprint = { 80f, 92f, 105f };
    static float CruiseSpeed => Cruise[CityLife.BikeMod];
    static float SprintSpeed => Sprint[CityLife.BikeMod];
    const float TalkReach = 3.2f;

    Ship ship;
    SurfaceWorld world;
    Interior decks;
    bool topside;
    PlayerController pilotSeat;
    Phase phase;
    CharacterController legs;
    Transform body, bike;
    FigureRig suit;
    ParticleSystem jets;
    bool jetting;

    // The ship flying itself down
    Vector3 from, to;
    Quaternion fromRot, toRot;
    float flight, flightTime, arc;

    float yaw, pitch = 12f, facing, camDist = 5f, ease, fov = 60f, bank;
    Vector3 velocity, eyeFrom;
    Quaternion lookFrom;
    float fuel = 1f, burning;

    public bool Riding { get; private set; }
    public FigureRig.Act Pose { get; private set; }
    public bool Outside => phase == Phase.Out || phase == Phase.Calling;
    public bool Jetting => jetting;
    public bool OnGround => legs != null && legs.isGrounded;
    public float Fuel01 => fuel;
    public float Speed => new Vector2(velocity.x, velocity.z).magnitude;
    public Vector3 Drift => new Vector3(velocity.x, 0f, velocity.z);
    // What the hull or the suit has left while someone aboard is shooting back.
    public bool Aboard => decks != null;
    public float Suit01 => decks != null ? decks.Suit01 : 1f;

    // For the HUD, refreshed at 10 Hz
    public string SpeedText = "", ShipText = "", PlaceText = "", Prompt = "", Said = "", Speaker = "";
    public float SaidT;
    float textT;
    Townsfolk.Person beside;
    public bool CanBoard { get; private set; }
    public bool CanTalk => beside != null;

    // ── Coming in to land ────────────────────────────────────────────────────

    // Why the ship can't be left here, or "" when it can.
    public static string Refusal(GameManager gm)
    {
        var s = gm.PlayerShip;
        const string Shot = "UNDER FIRE — SHAKE THEM FIRST";
        if (s == null || s.Body == null) return "NO SHIP";
        if (gm.Surface == null && s.Big) return Boarding.Hull != null && !s.HasDeck ? "TOO BIG FOR THAT BAY" : !s.HasDeck ? "NO FLAT DECK TO WALK ON" :
            Time.time - s.LastHitTime < 4f ? Shot : s.Body.velocity.magnitude > 25f ? "TOO FAST — SLOW DOWN FIRST" : "";
        if (gm.Surface == null) return Boarding.Offer(gm).Length == 0 ? "ONLY ON A PLANET" : Time.time - s.LastHitTime < 4f ? Shot : "";
        if (s.transform.position.y - gm.Surface.Center.y - gm.Surface.HeightAt(s.transform.position) > 160f) return "TOO HIGH TO LAND";
        if (Time.time - s.LastHitTime < 4f) return Shot;
        // Wandering raiders give up on a ship that sets down (StepOut); ones a
        // mission or a job put there don't.
        bool work = Campaign.Instance != null && Campaign.Instance.Active || gm.Surface.Jobs != null && gm.Surface.Jobs.Active != null;
        if (work) foreach (var o in gm.Ships)
            if (o != null && o.faction == Faction.Enemy && !o.Invulnerable &&
                (o.transform.position - s.transform.position).sqrMagnitude < 700f * 700f) return "HOSTILES CLOSE — CAN'T LAND";
        return "";
    }

    // Null when there is nowhere flat enough.
    public static OnFoot Begin(Ship ship, SurfaceWorld world, Camera cam)
    {
        Vector3 spot;
        bool legs = ship.LandingOn;
        ship.SetLanding(true); // it stands on them, if it has any
        Vector3 ahead = ship.Body.isKinematic ? Vector3.zero : Vector3.ProjectOnPlane(ship.Body.velocity, Vector3.up) * 0.8f;
        if (!FindSpot(ship, world, ship.transform.position + Vector3.ClampMagnitude(ahead, 60f), Vector3.zero, 0f, out spot)) { ship.SetLanding(legs); return null; }
        var f = Take(ship);
        f.world = world;
        f.Fly(spot, 26f, 0f);
        f.phase = Phase.Landing;
        return f;
    }

    // Out on deck, wherever the ship is: it stops, levels and holds there.
    public static OnFoot Topside(Ship ship)
    {
        var f = Take(ship);
        f.topside = true;
        f.Fly(ship.transform.position, 26f, 0f);
        f.phase = Phase.Landing;
        return f;
    }

    // Into the bay of the ship Boarding holds; the ship flies itself.
    public static OnFoot Dock(Ship ship)
    {
        var f = Take(ship);
        f.from = ship.transform.position;
        f.fromRot = ship.transform.rotation;
        f.flightTime = Boarding.ApproachTime(f.from);
        f.phase = Phase.Docking;
        return f;
    }

    // The pilot's hands are off the ship from here until Board.
    static OnFoot Take(Ship ship)
    {
        var go = new GameObject("Pilot") { layer = 2 };
        var f = go.AddComponent<OnFoot>();
        f.ship = ship;
        f.pilotSeat = ship.GetComponent<PlayerController>();
        if (f.pilotSeat != null) f.pilotSeat.enabled = false;
        ship.ThrustInput = 0f;
        ship.TorqueInput = Vector3.zero;
        ship.Boost = ship.Brake = ship.Turbo = false;
        ship.SetChargeHeld(false);
        ship.Invulnerable = true;
        ship.SetAnchored(true);
        go.transform.position = ship.transform.position;
        return f;
    }

    // The nearest level, dry, empty patch of ground the hull fits on.
    // Not within `room` metres of `clear` either (that's where you're standing).
    static bool FindSpot(Ship ship, SurfaceWorld world, Vector3 near, Vector3 clear, float room, out Vector3 spot)
    {
        Vector3 half = ship.HullSize * 0.5f + new Vector3(0.6f, 0f, 0.6f);
        float reach = Mathf.Max(half.x, half.z), pace = Mathf.Max(8f, reach * 0.8f);
        // A capital ship bridges a dip and rests on the highest ground under it.
        float rough = ship.Big ? 2.6f + reach * 0.15f : 2.6f;
        for (int ring = 0; ring < 14; ring++)
            for (int i = 0; i < (ring == 0 ? 1 : 6 + ring * 2); i++)
            {
                float a = i / (6f + ring * 2f) * Mathf.PI * 2f, r = ring * pace;
                spot = near + new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r);
                if (new Vector2(spot.x - clear.x, spot.z - clear.z).magnitude < room) continue;
                float lo = float.MaxValue, hi = 0f;
                for (int q = 0; q < 9; q++)
                {
                    float y = world.HeightAt(spot + new Vector3(q % 3 - 1, 0f, q / 3 - 1) * reach);
                    lo = Mathf.Min(lo, y);
                    hi = Mathf.Max(hi, y);
                }
                if (hi - lo > rough || world.Wet && lo < 1.5f) continue;
                spot.y = world.Center.y + (ship.Big ? hi : world.HeightAt(spot)) + ship.Stance;
                if (Physics.CheckBox(spot + Vector3.up * (half.y + 1.2f), new Vector3(reach, half.y + 0.6f, reach), Quaternion.identity, 1)
                    && Blocked(ship, spot + Vector3.up * (half.y + 1.2f), new Vector3(reach, half.y + 0.6f, reach))) continue;
                return true;
            }
        spot = near;
        return false;
    }

    static bool Blocked(Ship ship, Vector3 at, Vector3 half)
    {
        foreach (var c in Physics.OverlapBox(at, half, Quaternion.identity, 1, QueryTriggerInteraction.Ignore))
            if (c.transform != ship.transform && !c.transform.IsChildOf(ship.transform)) return true;
        return false;
    }

    // The ground, or the deck, under a point.
    float Ground(Vector3 p) => decks != null ? decks.Floor(p) : topside ? ship.transform.position.y - ship.Belly - 40f : world.Center.y + world.HeightAt(p);

    void Fly(Vector3 spot, float speed, float rise)
    {
        from = ship.transform.position;
        fromRot = ship.transform.rotation;
        to = spot;
        Vector3 way = Vector3.ProjectOnPlane(rise > 0f ? to - from : ship.transform.forward, Vector3.up);
        if (way.magnitude < 0.2f) way = Vector3.ProjectOnPlane(ship.transform.up, Vector3.up);
        // Lying along the slope, belly to the ground.
        float rx = ship.HullSize.x * 0.5f, rz = ship.HullSize.z * 0.5f;
        var up = new Vector3((Ground(to + Vector3.left * rx) - Ground(to + Vector3.right * rx)) / (2f * rx), 1f,
                             (Ground(to + Vector3.back * rz) - Ground(to + Vector3.forward * rz)) / (2f * rz)).normalized;
        if (ship.Big) up = Vector3.up; // people walk about on it
        way = Vector3.ProjectOnPlane(way.sqrMagnitude > 0.01f ? way : Vector3.forward, up);
        toRot = Quaternion.LookRotation(way, up);
        flightTime = Mathf.Clamp((to - from).magnitude / speed, 1.2f, 7f);
        flight = 0f;
        arc = rise;
    }

    // True once it is down.
    bool FlyOn(float dt)
    {
        flight += dt / flightTime;
        float k = Mathf.Clamp01(flight), e = k * k * (3f - 2f * k);
        Vector3 p = Vector3.Lerp(from, to, e);
        if (arc > 0f)
        {
            p.y = Mathf.Lerp(from.y, to.y, e) + arc * Mathf.Sin(k * Mathf.PI);
            p.y = Mathf.Max(p.y, Ground(p) + ship.Stance);
        }
        else if (!topside) p.y = Mathf.Max(Mathf.Lerp(from.y, to.y, k * (2f - k)), Ground(p) + ship.Stance);
        ship.transform.SetPositionAndRotation(p, Quaternion.Slerp(fromRot, toRot, Mathf.Clamp01(e * 1.4f)));
        ship.Body.position = p;
        if (k < 1f) return false;
        if (topside) return true;
        FX.Impact(to + Vector3.down * ship.Stance, new Color(0.75f, 0.68f, 0.58f));
        SFX.Play(SFX.Id.Clank, to, 0.9f, 0.7f);
        return true;
    }

    void StepOut()
    {
        phase = Phase.Out;
        float side = ship.HullSize.x * 0.5f + 1.4f;
        Vector3 at = ship.transform.position;
        for (int i = 0; i < 8; i++) // whichever side has room, left first
        {
            Vector3 d = Quaternion.Euler(0f, ship.transform.eulerAngles.y - 90f + i * 45f, 0f) * Vector3.forward;
            at = ship.transform.position + d * Mathf.Max(side, ship.HullSize.z * 0.5f * Mathf.Abs(Vector3.Dot(d, ship.transform.forward)) + 1.4f);
            at.y = Ground(at) + 0.1f;
            if (!Physics.CheckCapsule(at + Vector3.up * 0.7f, at + Vector3.up * 1.6f, 0.4f, 1)) break;
        }
        if (ship.HasDeck) at = ship.transform.TransformPoint(ship.Deck) + Vector3.up * 0.1f; // up top, with a view
        transform.position = at;

        legs = gameObject.AddComponent<CharacterController>();
        legs.height = 1.75f;
        legs.radius = 0.32f;
        legs.center = Vector3.up * 0.9f;
        legs.slopeLimit = 58f;
        legs.stepOffset = 0.5f;

        body = new GameObject("Suit").transform;
        body.SetParent(transform, false);
        suit = new FigureRig(Figure.Look.Pilot, 0, body, "Pilot's suit");
        jets = FX.EngineFlame(body, new Vector3(0f, 0.95f, -0.22f), new Color(0.5f, 0.85f, 1f));
        jets.transform.localRotation = Quaternion.LookRotation(Vector3.down);
        jets.transform.localScale = Vector3.one * 0.35f;
        Jet(true); Jet(false);
        if (ship.HasDeck) yaw = facing = ship.transform.eulerAngles.y;
        else yaw = facing = Quaternion.LookRotation(Vector3.ProjectOnPlane(at - ship.transform.position, Vector3.up)).eulerAngles.y + 150f;
        if (decks != null) // face the way in
        {
            yaw = facing = Quaternion.LookRotation(Vector3.ProjectOnPlane(decks.At(Vector3.zero) - at, Vector3.up)).eulerAngles.y;
            suit.skin.gameObject.layer = Interior.Layer;
        }
        SFX.Ui(SFX.Id.Click, 0.7f, 0.7f);
        CameraFrom(Camera.main);
    }

    void CameraFrom(Camera cam)
    {
        if (cam == null) return;
        ease = 1f;
        eyeFrom = cam.transform.position;
        lookFrom = cam.transform.rotation;
    }

    // ── Every frame, from GameManager.Update ─────────────────────────────────

    // False once the pilot is back aboard and this object is done.
    public bool Tick(GameManager gm, bool controls)
    {
        float dt = Mathf.Min(Time.deltaTime, 0.05f);
        if (ship == null || world == null && phase > Phase.Docking && decks == null && !topside) return false;
        if (phase == Phase.Docking) { GoIn(dt); return true; }
        if (phase == Phase.Leaving)
        {
            ship.transform.position += Vector3.back * (flight += dt * 9f) * dt;
            return !Boarding.Fade();
        }
        if (phase == Phase.Landing)
        {
            bool down = FlyOn(dt);
            transform.position = ship.transform.position;
            if (down) StepOut();
            return true;
        }
        if (phase == Phase.Calling && FlyOn(dt)) phase = Phase.Out;

        Vector2 move = Vector2.zero, look = Vector2.zero;
        bool fast = false, jump = false, jumpHeld = false, use = false, mount = false, call = false;
        if (controls)
        {
            if (TouchControls.Enabled)
            {
                move = new Vector2(0f, TouchControls.Throttle);
                look = new Vector2(TouchControls.Steer.x * 130f, -TouchControls.Steer.y * 70f) * dt;
                fast = TouchControls.TurboHeld;
                jumpHeld = TouchControls.FireHeld;
                jump = jumpHeld && legs.isGrounded;
            }
            else
            {
                move = new Vector2(Keys.Across, Keys.Along);
                float s = GameSettings.mouseSens * 4.5f * Web.MouseScale;
                look = new Vector2(Input.GetAxis("Mouse X"), Input.GetAxis("Mouse Y") * (GameSettings.invertY ? 1f : -1f)) * s;
                fast = Keys.Held(Key.Run);
                jump = Keys.Down(Key.Jump);
                jumpHeld = Keys.Held(Key.Jump);
                use = Keys.Down(Key.Use);
                mount = Keys.Down(Key.Bike);
                call = Keys.Down(Key.Call);
            }
            use |= askUse; mount |= askMount; call |= askCall;
        }
        askUse = askMount = askCall = false;
        yaw += look.x;
        pitch = Mathf.Clamp(pitch + look.y, -50f, 72f);

        if (mount) Mount(!Riding);
        if (call) Call(gm);
        Move(move, fast, jump, jumpHeld, dt);
        Burn(gm, dt);
        Shoot(gm, controls && (TouchControls.Enabled ? TouchControls.ChargeHeld : Keys.Held(Key.Stun)) && !Web.NeedsClick, dt);

        CanBoard = phase == Phase.Out && ToShip() < 4.5f;
        if (decks != null)
        {
            decks.Tick(gm, this, controls, dt);
            if (use && !decks.Use(gm, this) && CanBoard) GoOut();
            use = false;
        }
        beside = !Riding && world != null && world.Folk != null ? world.Folk.Closest(transform.position, TalkReach) : null;
        if (SaidT > 0f) SaidT -= dt;
        // The job on offer first: you walked into its ring to hear it.
        if (use && world != null && world.Jobs != null && world.Jobs.Near != null) { world.Jobs.AskTake(); use = false; }
        if (use && world != null && world.City != null && world.City.Near == CityLife.Door.Bank) { world.City.AskUse(); use = false; }
        if (use)
        {
            // Whoever is nearer: the hatch or the neighbour.
            if (beside != null && (!CanBoard || (beside.t.position - transform.position).magnitude < 2f))
            {
                Speaker = Townsfolk.Title(beside.look, world.Kind);
                Said = world.Folk.Talk(beside, transform.position);
                SaidT = 6f;
                Campaign.Did("TALK");
                SFX.Ui(SFX.Id.Click, 0.5f, beside.look == Figure.Look.Droid ? 1.7f : 1.2f);
            }
            else if (CanBoard) return false;
            else if (!Riding && pickT <= 0f && world != null) { if (Pick()) pickT = 0.4f; }
        }
        pickT -= dt;
        textT -= dt;
        if (textT <= 0f) { textT = 0.1f; RefreshText(); }
        return true;
    }

    // ── In and out of a bay ──────────────────────────────────────────────────

    static readonly Vector3 BayEye = new Vector3(-15.5f, 6.2f, -7.5f); // the bay's own camera

    void GoIn(float dt)
    {
        flight += dt / flightTime;
        float k = Mathf.Clamp01(flight);
        Vector3 at;
        Quaternion turn;
        Boarding.Approach(from, fromRot, k, out at, out turn);
        ship.transform.SetPositionAndRotation(at, turn);
        ship.Body.position = at;
        transform.position = at;
        if (!Boarding.Prepare(k > 0.8f) || k < 1f) return;

        decks = Boarding.Enter(ship);
        ship.transform.SetPositionAndRotation(decks.At(new Vector3(0f, ship.Belly + 2.6f, -78f)), Quaternion.identity);
        Fly(decks.At(new Vector3(0f, ship.Belly, -13f - ship.HullSize.z * 0.5f)), 14f, 0f);
        phase = Phase.Landing;
        SFX.Ui(SFX.Id.Clank, 0.7f, 0.7f);
    }

    void GoOut()
    {
        phase = Phase.Leaving;
        flight = 0f;
        body.gameObject.SetActive(false);
        SFX.Ui(SFX.Id.Clank, 0.7f, 1.1f);
    }

    // Phone buttons set these; Tick consumes them (OnGUI runs twice a frame).
    bool askUse, askMount, askCall;
    public void AskUse() { askUse = true; }
    public void AskMount() { askMount = true; }
    public void AskCall() { askCall = true; }

    void Move(Vector2 move, bool fast, bool jump, bool jumpHeld, float dt)
    {
        var heading = Quaternion.Euler(0f, yaw, 0f);
        Vector3 pull = GravityField.Sample(transform.position);
        float fall = decks != null || topside ? -9.8f : Mathf.Min(pull.y, -4f); // Lumen Vash pulls up near the clouds; boots stay boots
        bool grounded = legs.isGrounded;
        bool wading = world != null && world.Wet && world.HeightAt(transform.position) < 0.2f && transform.position.y - world.Center.y < 1f;

        Vector3 flat = new Vector3(velocity.x, 0f, velocity.z);
        if (Riding)
        {
            // The bike turns toward where you look and slides a little doing it.
            float want = move.y * (move.y < 0f ? 14f : fast ? SprintSpeed : CruiseSpeed);
            float turn = Mathf.DeltaAngle(facing, yaw + move.x * 40f);
            float step = Mathf.Clamp(turn * 3.2f, -150f, 150f) * dt;
            facing += step;
            bank = Mathf.Lerp(bank, Mathf.Clamp(-turn * 0.9f, -38f, 38f), dt * 6f);
            Vector3 nose = Quaternion.Euler(0f, facing, 0f) * Vector3.forward;
            flat = Vector3.Lerp(flat, nose * want, 1f - Mathf.Exp(-dt * (Mathf.Abs(want) > 1f ? 1.5f : 2.2f)));
        }
        else
        {
            Vector3 want = heading * Vector3.ClampMagnitude(new Vector3(move.x, 0f, move.y), 1f) * (fast ? RunSpeed : WalkSpeed) * (wading ? 0.55f : 1f);
            bool flying = jumpHeld && !grounded && fuel > 0f;
            if (flying) want = heading * Vector3.ClampMagnitude(new Vector3(move.x, 0f, move.y), 1f) * (fast ? JetCruise * 1.35f : JetCruise);
            flat = Vector3.Lerp(flat, want, 1f - Mathf.Exp(-dt * (grounded ? 12f : flying ? 1.8f : 0.8f)));
            if (want.magnitude > 0.5f)
                facing = Mathf.MoveTowardsAngle(facing, Mathf.Atan2(want.x, want.z) * Mathf.Rad2Deg, dt * 720f);
            bank = 0f;
        }

        float up = velocity.y;
        if (grounded && up < 0f) up = Riding ? -8f : -3f; // hug the slope
        if (jump && grounded) { up = Riding ? 9f : JumpSpeed; SFX.Play(SFX.Id.Step, transform.position, 0.6f, 0.85f); }
        bool jet = jumpHeld && !grounded && !jump && fuel > 0f;
        if (jet)
        {
            up = Mathf.MoveTowards(up, JetClimb, (up < 0f ? 34f : 16f) * dt) - fall * dt; // cancels the fall it is about to get
            fuel = Mathf.Max(0f, fuel - dt / JetTime[CityLife.JetMod] * (Riding ? 2f : 1f));
        }
        else if (grounded) fuel = Mathf.Min(1f, fuel + dt / 3.5f);
        Jet(jet);
        up = Mathf.Max(up + fall * dt, -60f);

        velocity = new Vector3(flat.x, up, flat.z);
        Vector3 was = transform.position;
        legs.Move(velocity * dt);
        // What we ran into stopped us; don't keep pushing at full speed.
        Vector3 went = (transform.position - was) / Mathf.Max(dt, 0.001f);
        if (Riding && new Vector2(went.x, went.z).magnitude < Speed * 0.5f) { velocity.x = went.x; velocity.z = went.z; }

        float floor = Ground(transform.position);
        if (topside && transform.position.y < floor + 25f) { SentHome(GameManager.Instance); Say("OVER THE SIDE — THE LINE BROUGHT YOU BACK"); }
        else if (transform.position.y < floor - 0.4f) Put(new Vector3(transform.position.x, floor + 0.1f, transform.position.z));

        float speed = Speed;
        Pose = Riding ? FigureRig.Act.Ride : !legs.isGrounded && transform.position.y > floor + 0.5f ? FigureRig.Act.Air
                  : SaidT > 4f && Speaker.Length > 0 ? FigureRig.Act.Talk : FigureRig.Act.Stand;
        suit.Tick(Pose, speed, dt);
        body.localPosition = Vector3.up * (Riding ? 0.32f + Mathf.Sin(Time.time * 3f) * 0.04f : 0f);
        body.localRotation = Quaternion.Euler(Riding ? -velocity.y * 0.6f * Mathf.Clamp01(speed / 20f) * (legs.isGrounded ? 0f : 1f) : 0f, facing, bank);
    }

    void Jet(bool on)
    {
        if (on == jetting) return;
        jetting = on;
        var em = jets.emission;
        em.enabled = on;
        em.rateOverTime = on ? 70f : 0f;
    }

    void Put(Vector3 at)
    {
        legs.enabled = false;
        transform.position = at;
        legs.enabled = true;
    }

    // Lava: the suit gives you a second and a half, then it is a walk of shame.
    void Burn(GameManager gm, float dt)
    {
        if (world == null) return;
        bool hot = world.Kind == WeatherKind.Ember && !Riding && world.HeightAt(transform.position) < 0.2f &&
                   transform.position.y - world.Center.y < 0.9f;
        burning = hot ? burning + dt : 0f;
        if (hot) gm.OnPlayerDamaged(Vector3.down);
        if (burning < 1.5f) return;
        burning = 0f;
        SentHome(gm);
        gm.AnnounceMsg("SUIT OVERHEATED — BACK AT THE SHIP");
    }

    // Set down beside the ship, off the bike, with nothing broken but pride.
    public void SentHome(GameManager gm)
    {
        if (Riding) Mount(false);
        Vector3 d = Vector3.ProjectOnPlane(transform.position - ship.transform.position, Vector3.up).normalized;
        Vector3 at = ship.transform.position + d * (ship.HullSize.magnitude * 0.5f + 1.5f);
        if (decks != null) at = ship.transform.position + Vector3.left * (ship.HullSize.x * 0.5f + 1.5f);
        at.y = Ground(at) + 0.2f;
        if (ship.HasDeck) at = ship.transform.TransformPoint(ship.Deck) + Vector3.up * 0.2f;
        velocity = Vector3.zero;
        Put(at);
    }

    public float Height => world == null && decks == null ? 0f : transform.position.y - Ground(transform.position);

    // A stun bolt: knocks the speed out of you.
    public void Stun(GameManager gm, Vector3 from)
    {
        velocity = new Vector3(velocity.x * 0.45f, Mathf.Min(velocity.y, 1f), velocity.z * 0.45f);
        fuel = Mathf.Max(0f, fuel - 0.12f);
        gm.OnPlayerDamaged(from);
        gm.CameraShake(0.5f);
        SFX.Ui(SFX.Id.Hurt, 0.5f, 1.3f);
    }

    // The sidearm: a stunner. Lawmen and runaways feel it, nobody else does.
    float shotT, boltT;
    Transform bolt;

    void Shoot(GameManager gm, bool trigger, float dt)
    {
        shotT -= dt;
        if (bolt != null && bolt.gameObject.activeSelf)
        {
            boltT -= dt;
            bolt.position += bolt.forward * 200f * dt;
            if (boltT <= 0f) bolt.gameObject.SetActive(false);
        }
        var cam = Camera.main;
        if (!trigger || shotT > 0f || cam == null) return;
        shotT = 0.24f;
        Vector3 eye = cam.transform.position, dir = cam.transform.forward;
        float reach = 160f;
        RaycastHit wall;
        if (Physics.Raycast(eye + dir * camDist, dir, out wall, reach, 1, QueryTriggerInteraction.Ignore)) reach = wall.distance + camDist;
        Vector3 hand = transform.position + Vector3.up * 1.35f + Quaternion.Euler(0f, yaw, 0f) * new Vector3(0.3f, 0f, 0.4f);
        if (bolt == null)
        {
            bolt = new GameObject("Stun bolt").transform;
            bolt.gameObject.AddComponent<MeshFilter>().sharedMesh = CityLife.BoltMesh();
            bolt.gameObject.AddComponent<MeshRenderer>().sharedMaterial = SurfaceWorld.Plain;
            bolt.SetParent(decks != null ? decks.transform : world != null ? world.transform : null, true);
        }
        bolt.SetPositionAndRotation(hand, Quaternion.LookRotation(eye + dir * reach - hand));
        bolt.gameObject.SetActive(true);
        boltT = reach / 200f;
        if (!Riding) facing = yaw;
        SFX.Play(SFX.Id.Laser, hand, 0.5f, 1.35f);
        if (decks != null ? decks.Hit(eye, dir, reach) : world != null && (world.City != null && world.City.Hit(eye, dir, reach) || world.Jobs != null && world.Jobs.Hit(eye, dir, reach))) gm.OnPlayerHitConfirm();
    }

    void OnDestroy() { if (bolt != null) Destroy(bolt.gameObject); }

    void Mount(bool on)
    {
        if (on && topside) { Say("NO SPEEDER OUT HERE — IT WOULD GO OVER THE SIDE"); return; }
        if (on && decks != null) { Say("THE SPEEDER STAYS WITH THE SHIP"); return; }
        if (on && (!legs.isGrounded || Physics.CheckSphere(transform.position + Vector3.up * 1.6f, 0.9f, 1)))
        { Say("NO ROOM FOR THE SPEEDER HERE"); return; }
        Riding = on;
        if (bike == null)
        {
            bike = new GameObject("Speeder").transform;
            bike.SetParent(body, false);
            bike.gameObject.AddComponent<MeshFilter>().sharedMesh = Figure.Bike();
            bike.gameObject.AddComponent<MeshRenderer>().sharedMaterial = SurfaceWorld.Plain;
        }
        bike.gameObject.SetActive(on);
        legs.radius = on ? 0.75f : 0.32f;
        legs.center = Vector3.up * (on ? 1.05f : 0.9f);
        legs.stepOffset = on ? 0.9f : 0.5f;
        legs.slopeLimit = on ? 68f : 58f;
        if (!on) velocity = Vector3.ClampMagnitude(velocity, RunSpeed);
        FX.Flash(transform.position + Vector3.up, new Color(0.45f, 0.95f, 1f), 3f, 0.3f);
        SFX.Ui(SFX.Id.Clank, 0.6f, on ? 1.5f : 1.1f);
    }

    void Call(GameManager gm)
    {
        if (phase != Phase.Out) return;
        if (decks != null) { Say("THE SHIP IS IN THE BAY — WALK BACK TO IT"); return; }
        if (ToShip() < 25f) { Say("THE SHIP IS RIGHT HERE"); return; }
        if (ship.ThrusterCount == 0) { Say("NO ENGINES LEFT — WALK BACK TO IT"); return; }
        Vector3 spot;
        ship.transform.position = world.Nearest(ship.transform.position, transform.position);
        if (!FindSpot(ship, world, transform.position + Quaternion.Euler(0f, yaw, 0f) * Vector3.forward * (ship.HullSize.magnitude * 0.5f + 8f),
                      transform.position, ship.HullSize.magnitude * 0.5f + 2.5f, out spot))
        { Say("NO ROOM TO LAND HERE"); return; }
        Fly(spot, 140f, Mathf.Clamp((spot - ship.transform.position).magnitude * 0.25f, 60f, 220f));
        phase = Phase.Calling;
        SFX.Ui(SFX.Id.Warp, 0.6f, 1.5f);
        Say("SHIP INBOUND");
    }

    void Say(string note) { Speaker = ""; Said = note; SaidT = 2.5f; }

    // To the hull, not its middle.
    float ToShip()
    {
        Vector3 local = ship.transform.InverseTransformPoint(transform.position), half = ship.HullSize * 0.5f;
        local = new Vector3(Mathf.Max(0f, Mathf.Abs(local.x) - half.x), Mathf.Max(0f, Mathf.Abs(local.y) - half.y), Mathf.Max(0f, Mathf.Abs(local.z) - half.z));
        return local.magnitude;
    }

    // Back in the seat, engines cold until the pilot throttles up.
    public void Board()
    {
        if (ship == null) return;
        if (phase == Phase.Calling) { flight = 1f; FlyOn(0f); }
        if (decks != null) Boarding.Leave(ship);
        ship.SetAnchored(false);
        if (pilotSeat != null) { pilotSeat.enabled = true; pilotSeat.Park(); }
    }

    // The world went round its loop and took us with it.
    public void Shift(Vector3 by)
    {
        if (legs != null) legs.enabled = false;
        transform.position += by;
        if (legs != null) legs.enabled = true;
        from += by; to += by; eyeFrom += by;
    }

    // Only the ship did: it is always at its copy nearest the pilot.
    public void ShipMoved(Vector3 by) { from += by; to += by; }

    // Whatever grows or sticks out of the ground beside us: an outcrop before a bush.
    float pickT;
    const float HandReach = 2.4f;

    bool Pick()
    {
        var l = world.Lodes.At(transform.position, HandReach);
        if (l != null && !l.Bare) { world.Lodes.Break(l, transform.position + Facing * Vector3.forward * 0.8f + Vector3.up); return true; }
        if (!world.Pick(transform.position)) return false;
        SFX.Play(SFX.Id.Step, transform.position, 0.8f, 1.3f);
        return true;
    }

    string Offered()
    {
        if (Riding || phase != Phase.Out) return "";
        var l = world.Lodes.At(transform.position, HandReach);
        int raw = l != null ? l.Bare ? -1 : Loot.Lodes[(int)l.form].raw : -1;
        if (raw < 0)
        {
            var crop = world.Growing(transform.position);
            if (crop == Loot.Crop.None) return "";
            raw = Loot.Of(crop, world.Kind)[0].raw;
        }
        return Keys.Prompt(Key.Use, take[raw]);
    }
    static readonly string[] take = System.Array.ConvertAll(Mats.Raws, r => "TAKE " + (r.name.Length > 12 ? r.name.Substring(r.name.LastIndexOf(' ') + 1) : r.name).ToUpper()); // the box is short

    void RefreshText()
    {
        SpeedText = Units.Speed(Speed, false);
        float d = ToShip();
        ShipText = phase == Phase.Calling ? "INBOUND" : d < 3f ? "HERE" : Units.Distance(d, false);
        if (decks != null)
        {
            PlaceText = Interior.Rooms[(int)decks.Here].name;
            Prompt = decks.Prompt(transform.position);
            if (Prompt.Length == 0 && CanBoard) Prompt = Keys.Prompt(Key.Use, "BACK TO YOUR SHIP");
            return;
        }
        if (topside)
        {
            PlaceText = "ON DECK";
            Prompt = CanBoard ? Keys.Prompt(Key.Use, "BACK TO THE BRIDGE") : "";
            return;
        }
        var town = world.TownAt(transform.position, 30f);
        var site = town == null ? world.SiteAt(transform.position, 20f) : null;
        PlaceText = site != null ? site.Name : town == null ? world.RegionAt(transform.position).Name : town.Name.Length > 0 ? town.Name : town.Size == Settlement.Rank.District ? "CITY DISTRICT" : "VILLAGE";
        Prompt = world.Jobs != null && world.Jobs.Near != null ? "" : world.City != null && world.City.Near != CityLife.Door.None ? world.City.Prompt : CanTalk && (!CanBoard || (beside.t.position - transform.position).magnitude < 2f)
            ? Keys.Prompt(Key.Use, "TALK TO THE " + Townsfolk.Title(beside.look, world.Kind))
            : CanBoard ? Keys.Prompt(Key.Use, "BOARD YOUR SHIP") : Offered();
    }

    // ── Camera ───────────────────────────────────────────────────────────────

    public void TickCamera(Camera cam)
    {
        float dt = Time.deltaTime;
        if (phase == Phase.Docking)
        {
            float t = 1f - Mathf.Exp(-dt * 2.6f);
            cam.transform.position = Vector3.Lerp(cam.transform.position, Boarding.WatchFrom(ship.transform.position, ship.HullSize.magnitude), t);
            cam.transform.rotation = Quaternion.Slerp(cam.transform.rotation, Quaternion.LookRotation(ship.transform.position - cam.transform.position), t * 1.5f);
            cam.fieldOfView = fov = 60f;
            return;
        }
        if (decks != null && !Outside)
        {
            cam.transform.position = decks.At(BayEye);
            cam.transform.LookAt(ship.transform.position);
            cam.fieldOfView = fov = 60f;
            return;
        }
        if (phase == Phase.Landing)
        {
            // Off to one side and above, watching it settle.
            float size = ship.HullSize.magnitude;
            Vector3 side = toRot * new Vector3(-0.75f, 0.42f, -1f).normalized * (size * 1.1f + 7f);
            Vector3 eye = ship.transform.position + side;
            if (world != null) eye.y = Mathf.Max(eye.y, world.Center.y + world.HeightAt(eye) + 2f);
            float k = 1f - Mathf.Exp(-dt * 3f);
            cam.transform.position = Vector3.Lerp(cam.transform.position, eye, k);
            cam.transform.rotation = Quaternion.Slerp(cam.transform.rotation,
                Quaternion.LookRotation(ship.transform.position - cam.transform.position), k * 1.6f);
            cam.fieldOfView = fov = Mathf.Lerp(cam.fieldOfView, 60f, k);
            return;
        }

        var rot = Quaternion.Euler(pitch, yaw, 0f);
        Vector3 pivot = transform.position + Vector3.up * (Riding ? 1.9f : 1.6f) + rot * Vector3.right * (Riding ? 0f : 0.45f);
        float want = Riding ? 7.5f : 4.3f, ball = 0.25f;
        RaycastHit hit;
        if (decks != null)
        {
            // Indoors: the shoulder itself may be through a wall, so feel for it from
            // the head, which is as far from walls and ceiling as the suit is wide.
            ball = 0.36f;
            want = 3.4f;
            Vector3 head = transform.position + Vector3.up * 1.42f, right = rot * Vector3.right;
            float aside = Physics.SphereCast(head, ball, right, out hit, 0.5f, 1, QueryTriggerInteraction.Ignore) ? hit.distance : 0.5f;
            pivot = head + right * Mathf.Max(0f, aside - 0.02f);
        }
        if (Physics.SphereCast(pivot, ball, rot * Vector3.back, out hit, want, 1, QueryTriggerInteraction.Ignore)) want = Mathf.Max(decks != null ? 0f : 0.6f, hit.distance);
        camDist = want < camDist ? want : Mathf.Lerp(camDist, want, 1f - Mathf.Exp(-dt * 5f));
        Vector3 at = pivot + rot * Vector3.back * camDist;
        if (world != null) at.y = Mathf.Max(at.y, world.Center.y + world.HeightAt(at) + 0.3f);
        if (world == null) suit.skin.enabled = camDist > 0.85f; // backed into a corner: look past yourself, not through

        ease = Mathf.Max(0f, ease - dt / 0.9f);
        float s = ease * ease * (3f - 2f * ease);
        cam.transform.position = Vector3.Lerp(at, eyeFrom, s);
        cam.transform.rotation = Quaternion.Slerp(rot, lookFrom, s);
        fov = Mathf.Lerp(fov, 60f + (Riding ? Mathf.Clamp01(Speed / SprintSpeed) * 18f : Speed > 8f ? 5f : 0f), 1f - Mathf.Exp(-dt * 5f));
        cam.fieldOfView = fov;
    }

    // Where a passenger sits.
    public Vector3 Pillion => body.TransformPoint(new Vector3(0f, 0.1f, -0.62f));
    public Quaternion Facing => body.rotation;

    // Which way the radar's top points.
    public float Heading => yaw;
}
