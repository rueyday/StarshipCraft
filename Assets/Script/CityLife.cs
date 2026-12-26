using System.Collections.Generic;
using UnityEngine;

// What the city does back. Garages mend the ship for free (repairs are never
// charged, anywhere) and sell work on the speeder and the jetpack; the capital's
// bank can be robbed. That brings the law: riders on black speeders who chase
// until they lose sight of you long enough, or catch you and take the money
// back. Lives on the SurfaceWorld. Ticked from GameManager.Update; the HUD
// buttons only set flags. On the silenced worlds the vault still has guards:
// nobody told the droids.
public class CityLife : MonoBehaviour
{
    public enum Door { None, Bank, Garage }

    class Rider
    {
        public Transform t, bolt;
        public FigureRig suit;
        public Vector3 at;
        public float yaw, speed, shot, boltT, down;
        public int hits;
    }

    public const int MaxMod = 2;
    public static readonly int[] BikeCost = { 150, 350 }, JetCost = { 120, 300 };
    const int FirstTake = 250, NextTake = 100;
    const float VaultTime = 9f, Lose = 130f, CoolTime = 6f, Restock = 300f;

    SurfaceWorld world;
    PlanetDef def;
    readonly List<Rider> riders = new List<Rider>();
    static readonly Dictionary<string, float> robbed = new Dictionary<string, float>(); // when, this session

    public Door Near { get; private set; }
    public int Wanted { get; private set; }     // 0-3
    public int Hot { get; private set; }        // stolen, not yet yours
    public float Crack01 { get; private set; }  // the vault, while you stand there
    public float Caught01 => Mathf.Clamp01(caught / 2.4f);
    public bool Seen { get; private set; }
    public string Prompt = "", Status = "";
    public string[] Menu = { "", "", "", "" };

    bool cracking, askUse;
    int askBuy = -1;
    float cool, caught, moreT, mendT, textT, alarmT;
    bool mending;
    Vector3 bankAt;

    public static CityLife Create(SurfaceWorld world, PlanetDef def)
    {
        var go = new GameObject("City life");
        go.transform.SetParent(world.transform, false);
        var c = go.AddComponent<CityLife>();
        c.world = world;
        c.def = def;
        return c;
    }

    public static int BikeMod => Campaign.HasFlag("BIKE:2") ? 2 : Campaign.HasFlag("BIKE:1") ? 1 : 0;
    public static int JetMod => Campaign.HasFlag("JET:2") ? 2 : Campaign.HasFlag("JET:1") ? 1 : 0;

    public void AskUse() { askUse = true; }
    public void AskBuy(int which) { askBuy = which; }

    // ── Every frame ──────────────────────────────────────────────────────────

    public void Tick(GameManager gm)
    {
        if (gm.Focus == null) return;
        float dt = Mathf.Min(Time.deltaTime, 0.05f);
        Vector3 me = gm.Focus.position;
        bool walking = gm.Foot != null && gm.Foot.Outside;

        Near = Door.None;
        if (walking && !gm.Foot.Riding)
        {
            var town = world.TownAt(me, 20f);
            if (town != null && town.Raised)
            {
                if (town.HasBank && Flat(town.BankDoor - me) < 6.5f) { Near = Door.Bank; bankAt = town.BankDoor; }
                else if (town.HasGarage && Flat(town.GarageDoor - me) < 7.5f) Near = Door.Garage;
            }
        }

        if (Near == Door.Garage && Wanted == 0)
        {
            if (!TouchControls.Enabled && !gm.MapShown)
                for (int i = 0; i < 4; i++) if (Keys.Fixed(KeyCode.Alpha1 + i, Keys.Walking)) askBuy = i;
            if (askBuy >= 0) Buy(gm, askBuy);
        }
        if (Near == Door.Bank && askUse && !cracking) StartRobbery(gm);
        askUse = false;
        askBuy = -1;

        if (mending) Mend(gm, dt);
        if (cracking) Crack(gm, me, walking, dt);
        if (Wanted > 0) Chase(gm, me, walking, dt);
        else if (riders.Count > 0) Dismiss();

        textT -= dt;
        if (textT <= 0f) { textT = 0.1f; RefreshText(gm); }
    }

    static float Flat(Vector3 d) => new Vector2(d.x, d.z).magnitude;

    // ── The garage ───────────────────────────────────────────────────────────

    void Buy(GameManager gm, int which)
    {
        Campaign.Did("GARAGE");
        if (which == 0)
        {
            mending = true;
            mendT = 0f;
            gm.AnnounceMsg("REPAIR DRONES SENT TO YOUR SHIP");
            SFX.Ui(SFX.Id.Place, 0.8f);
            return;
        }
        if (which == 3)
        {
            if (Progression.FieldLevel < Progression.MaxField && gm.FitShield()) gm.AnnounceMsg("SHIELD UPGRADED — IT SOAKS " + Progression.FieldHits(Progression.FieldLevel) + " HITS NOW");
            textT = 0f;
            return;
        }
        bool bike = which == 1;
        int have = bike ? BikeMod : JetMod;
        if (have >= MaxMod) return;
        int cost = (bike ? BikeCost : JetCost)[have];
        if (!Progression.TrySpend(cost)) { gm.AnnounceMsg("NOT ENOUGH CREDITS"); SFX.Ui(SFX.Id.Deny, 0.8f); return; }
        Campaign.SetFlag((bike ? "BIKE:" : "JET:") + (have + 1));
        Progression.Flush();
        gm.AnnounceMsg(bike ? "SPEEDER TUNED — FASTER, AND LOUDER" : "BIGGER CELLS — THE JETPACK FLIES LONGER");
        SFX.Ui(SFX.Id.Confirm, 0.9f);
        textT = 0f;
    }

    // Block by block, wherever it is parked.
    void Mend(GameManager gm, float dt)
    {
        mendT -= dt;
        if (mendT > 0f) return;
        mendT = 0.12f;
        if (gm.MendShip()) return;
        mending = false;
        gm.AnnounceMsg("SHIP REPAIRED — GOOD AS NEW");
        SFX.Ui(SFX.Id.Confirm, 0.8f, 0.8f);
    }

    // ── The bank ─────────────────────────────────────────────────────────────

    bool Emptied => robbed.ContainsKey(def.name) && Time.time - robbed[def.name] < Restock;

    void StartRobbery(GameManager gm)
    {
        bool told = Campaign.Asks("ROB");
        if (!told && Campaign.Instance != null && Campaign.Instance.Active) { gm.AnnounceMsg("NOT IN THE MIDDLE OF A MISSION"); return; }
        if (Emptied && !told) { gm.AnnounceMsg("THE VAULT IS STILL EMPTY — GIVE THEM A FEW MINUTES"); return; }
        cracking = true;
        Crack01 = 0f;
        alarmT = 0f;
        Raise(2);
        moreT = 6f; // a head start before the first riders turn up
        gm.AnnounceMsg("ALARM! STAY BY THE VAULT");
        if (world.Folk != null) world.Folk.Panic(bankAt, 90f);
    }

    void Crack(GameManager gm, Vector3 me, bool walking, float dt)
    {
        alarmT -= dt;
        if (alarmT <= 0f) { alarmT = 0.7f; SFX.Play(SFX.Id.Klaxon, bankAt, 0.9f); FX.Flash(bankAt + Vector3.up * 7f, new Color(1f, 0.15f, 0.1f), 6f, 0.4f); }
        if (!walking || Flat(bankAt - me) > 9f)
        {
            cracking = false;
            Crack01 = 0f;
            gm.AnnounceMsg("YOU LEFT THE VAULT SHUT");
            return;
        }
        Crack01 += dt / VaultTime;
        if (Crack01 < 1f) return;
        cracking = false;
        Crack01 = 0f;
        robbed[def.name] = Time.time;
        Hot = Campaign.HasFlag("BANK:" + def.name) ? NextTake : FirstTake;
        Raise(3);
        FX.Explosion(bankAt + Vector3.up * 2f, new Color(1f, 0.8f, 0.3f), 0.8f);
        SFX.Play(SFX.Id.Boom, bankAt, 0.9f);
        gm.CameraShake(0.8f);
        gm.AnnounceMsg("VAULT OPEN — " + Hot + " CREDITS. NOW LOSE THE LAW");
    }

    // Shooting the place up. One stall is a nuisance; a street of towers isn't.
    float harm;
    public void Vandal(GameManager gm, Vector3 at, Grade size)
    {
        if (world.Folk != null) world.Folk.Panic(at, 140f);
        if (Campaign.Instance != null && Campaign.Instance.Active) return; // war is war
        bool clean = Wanted == 0;
        harm = (clean ? 0f : harm) + (size == Grade.Light ? 1f : size == Grade.Giant ? 6f : 3f);
        Raise(harm < 3f ? 1 : harm < 9f ? 2 : 3);
        if (clean) gm.AnnounceMsg("THEY SAW THAT — THE LAW IS COMING");
    }

    void Raise(int stars)
    {
        Wanted = Mathf.Max(Wanted, stars);
        cool = 0f;
        Seen = true;
    }

    // Clean away: by hiding, or by leaving the world altogether.
    public void GotAway(GameManager gm, string how)
    {
        int take = Hot;
        Wanted = Hot = 0;
        caught = cool = 0f;
        Dismiss();
        if (take <= 0) { gm.AnnounceMsg(how); return; }
        Campaign.Did("ROB");
        gm.OnLevelUp(Progression.OnJob(Campaign.HasFlag("BANK:" + def.name) ? 0 : 40, take));
        Campaign.SetFlag("BANK:" + def.name);
        Progression.Flush();
        gm.AnnounceMsg(how + "   +" + take + " CREDITS");
        SFX.Ui(SFX.Id.Coin, 0.9f);
    }

    void Busted(GameManager gm)
    {
        Wanted = Hot = 0;
        caught = cool = 0f;
        cracking = false;
        Crack01 = 0f;
        Dismiss();
        int fine = Mathf.Min(50, Progression.Credits);
        Progression.TrySpend(fine);
        Progression.Flush();
        gm.Foot.SentHome(gm);
        gm.AnnounceMsg("BUSTED — THE MONEY'S GONE, AND A FINE OF " + fine);
        SFX.Ui(SFX.Id.Hurt, 0.9f, 0.6f);
    }

    // ── The law ──────────────────────────────────────────────────────────────

    void Chase(GameManager gm, Vector3 me, bool walking, float dt)
    {
        moreT -= dt;
        float nearest = float.MaxValue;
        bool aloft = !walking && gm.PlayerShip != null && me.y - world.Center.y - world.HeightAt(me) > 60f;
        for (int i = riders.Count - 1; i >= 0; i--)
        {
            var r = riders[i];
            r.at = world.Nearest(r.at, me);
            float gap = Flat(r.at - me);
            if (gap > 420f) { Remove(i); continue; }
            Ride(gm, r, me, gap, walking, dt);
            if (r.down <= 0f) nearest = Mathf.Min(nearest, gap);
        }

        Seen = nearest < Lose && !aloft;
        // Riders keep coming while they know where you are.
        if (riders.Count < Wanted * 2 && moreT <= 0f && (Seen || cracking || riders.Count == 0 && cool < 1f))
        {
            moreT = Seen ? 5f : 1.2f;
            Arrive(me, gm);
        }

        bool held = walking && nearest < 6.5f && gm.Foot.Speed < 24f && gm.Foot.Height < 5f;
        caught = held ? caught + dt * (gm.Foot.Speed < 3f ? 1f : 0.5f) : Mathf.Max(0f, caught - dt);
        if (caught >= 2.4f) { Busted(gm); return; }

        if (Seen || cracking || moreT > 0f && riders.Count == 0) { cool = 0f; return; }
        cool += dt * (aloft ? 2f : 1f);
        if (cool < CoolTime) return;
        cool = 0f;
        Wanted--;
        if (Wanted == 0) GotAway(gm, "YOU LOST THEM");
    }

    void Arrive(Vector3 me, GameManager gm)
    {
        // Ahead of a runner, so there is something to swerve round; else anywhere.
        float yaw = gm.Foot != null ? gm.Foot.Heading : 0f;
        for (int i = 0; i < 14; i++)
        {
            float a = yaw + Random.Range(-1f, 1f) * (60f + i * 9f), far = Random.Range(110f, 170f);
            Vector3 at = me + Quaternion.Euler(0f, a, 0f) * Vector3.forward * far;
            var town = world.TownAt(at);
            if (town != null && !town.Walkable(at - town.transform.position)) continue;
            if (world.Wet && world.HeightAt(at) < 0.3f && world.Kind == WeatherKind.Ember) continue;
            var r = new Rider { at = at, yaw = a + 180f, shot = Random.Range(1f, 3f) };
            r.at.y = world.Center.y + world.HeightAt(at);
            r.t = Part("Law", Figure.Bike(true), transform);
            bool droid = Settlement.Ruined(world.Kind);
            r.suit = new FigureRig(droid ? Figure.Look.Droid : Figure.Look.Guard, riders.Count % Figure.Palettes, r.t, "Rider");
            r.bolt = Part("Stun bolt", BoltMesh(), transform);
            r.bolt.gameObject.SetActive(false);
            r.t.position = r.at;
            riders.Add(r);
            return;
        }
    }

    static Transform Part(string name, Mesh mesh, Transform parent)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        go.AddComponent<MeshRenderer>().sharedMaterial = SurfaceWorld.Plain;
        return go.transform;
    }

    static Mesh bolt;
    public static Mesh BoltMesh()
    {
        if (bolt != null) return bolt;
        var k = new KitMesh(1f);
        k.Loft(Vector3.zero, Quaternion.Euler(90f, 0f, 0f), new[] { Vector3.down * 0.9f, Vector3.zero, Vector3.up * 0.9f },
               new[] { Vector2.one * 0.005f, Vector2.one * 0.05f, Vector2.one * 0.005f }, 6, KitMesh.Glow(new Color(0.45f, 0.8f, 1f)));
        return bolt = k.Build("Bolt");
    }

    void Ride(GameManager gm, Rider r, Vector3 me, float gap, bool walking, float dt)
    {
        if (r.down > 0f) // knocked off: the bike coasts and settles
        {
            r.down -= dt;
            r.speed = Mathf.MoveTowards(r.speed, 0f, dt * 40f);
        }
        else
        {
            Vector3 to = me - r.at;
            float want = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
            // Spread out round the quarry rather than riding in single file.
            if (gap > 12f) want += Mathf.Sin(Time.time * 0.7f + r.shot * 9f + riders.IndexOf(r) * 2f) * 14f;
            want = Around(r.at, want, Mathf.Min(gap, 14f));
            float turn = Mathf.DeltaAngle(r.yaw, want);
            r.yaw += Mathf.Clamp(turn, -115f * dt, 115f * dt);
            float top = gap < 4f ? 0f : gap < 7f ? (walking ? gm.Foot.Speed : 0f) : Mathf.Lerp(18f, 64f, gap / 90f);
            if (Mathf.Abs(turn) > 60f) top = Mathf.Min(top, 14f);
            r.speed = Mathf.MoveTowards(r.speed, top, dt * 30f);
            Shoot(gm, r, me, gap, walking, dt);
        }
        Vector3 step = Quaternion.Euler(0f, r.yaw, 0f) * Vector3.forward * r.speed * dt, at = r.at + step;
        Vector3 clear = at - me; clear.y = 0f; // alongside, never on top
        if (clear.magnitude < 2.6f) { Vector3 aside = clear.sqrMagnitude > 0.01f ? clear.normalized : Vector3.right; at.x = me.x + aside.x * 2.6f; at.z = me.z + aside.z * 2.6f; }
        var town = world.TownAt(at);
        if (town != null && town.Raised && !town.Walkable(at - town.transform.position))
        {
            // Along the wall: nose to it, half of them never arrived.
            Vector3 mid = town.transform.position, along = new Vector3(at.x, at.y, r.at.z), across = new Vector3(r.at.x, at.y, at.z);
            at = town.Walkable(along - mid) ? along : town.Walkable(across - mid) ? across : r.at;
            r.speed = Mathf.Max(Mathf.Min(r.speed, 9f), r.speed - 60f * dt);
        }
        at.y = Mathf.Lerp(r.at.y, world.Center.y + world.HeightAt(at), 1f - Mathf.Exp(-dt * 10f));
        r.at = at;
        r.suit.Tick(FigureRig.Act.Ride, 0f, dt);
        r.t.position = at + Vector3.up * (r.down > 0f ? 0.05f : 0.35f + Mathf.Sin(Time.time * 4f + r.shot) * 0.05f);
        r.t.rotation = Quaternion.Euler(0f, r.yaw, r.down > 0f ? 55f : 0f);
        if (r.bolt.gameObject.activeSelf)
        {
            r.boltT -= dt;
            r.bolt.position += r.bolt.forward * 160f * dt;
            if (r.boltT <= 0f) r.bolt.gameObject.SetActive(false);
        }
    }

    // The heading nearest `want` with open street ahead.
    float Around(Vector3 at, float want, float look)
    {
        var town = world.TownAt(at, 5f);
        if (town == null || !town.Raised) return want;
        Vector3 local = at - town.transform.position;
        for (int i = 0; i < 9; i++)
        {
            float a = want + (i % 2 == 0 ? 1f : -1f) * ((i + 1) / 2) * 32f;
            Vector3 dir = Quaternion.Euler(0f, a, 0f) * Vector3.forward;
            bool open = true;
            for (float d = 1.5f; d <= look && open; d += 1.5f)
            {
                Vector3 p = local + dir * d;
                open = town.Walkable(p) || p.x * p.x + p.z * p.z > town.Radius * town.Radius;
            }
            if (open) return a;
        }
        return want;
    }

    void Shoot(GameManager gm, Rider r, Vector3 me, float gap, bool walking, float dt)
    {
        r.shot -= dt;
        if (r.shot > 0f || !walking || gap > 75f || Wanted < 2) return;
        Vector3 from = r.at + Vector3.up * 1.5f, to = me + Vector3.up * 1.1f - from;
        if (Physics.Raycast(from, to.normalized, to.magnitude - 1.5f, 1, QueryTriggerInteraction.Ignore)) { r.shot = 0.4f; return; }
        r.shot = Random.Range(2.2f, 4f);
        bool hit = Random.value < (gm.Foot.Speed > 20f ? 0.22f : 0.45f);
        Vector3 dir = (to.normalized + (hit ? Vector3.zero : Random.insideUnitSphere * 0.07f)).normalized;
        r.bolt.SetPositionAndRotation(from, Quaternion.LookRotation(dir));
        r.bolt.gameObject.SetActive(true);
        r.boltT = Mathf.Min(0.6f, to.magnitude / 160f + (hit ? 0f : 0.25f));
        SFX.Play(SFX.Id.Laser, from, 0.45f, 1.5f);
        if (hit) gm.Foot.Stun(gm, -dir);
    }

    // The pilot's own stunner. True when it knocked somebody about.
    public bool Hit(Vector3 from, Vector3 dir, float reach)
    {
        Rider best = null;
        foreach (var r in riders)
        {
            if (r.down > 0f) continue;
            Vector3 to = r.at + Vector3.up * 0.9f - from;
            float along = Vector3.Dot(to, dir);
            if (along < 0f || along > reach || (to - dir * along).magnitude > 1.1f + along * 0.012f) continue;
            reach = along;
            best = r;
        }
        if (best == null) return false;
        FX.Impact(best.at + Vector3.up, new Color(0.45f, 0.8f, 1f));
        if (++best.hits >= 2)
        {
            best.down = 9f;
            best.hits = 0;
            best.suit.root.gameObject.SetActive(false);
            if (riders.Count > 0) moreT = Mathf.Max(moreT, 4f);
        }
        return true;
    }

    void Remove(int i)
    {
        Destroy(riders[i].t.gameObject);
        Destroy(riders[i].bolt.gameObject);
        riders.RemoveAt(i);
    }

    void Dismiss() { for (int i = riders.Count - 1; i >= 0; i--) Remove(i); }

    void LateUpdate()
    {
        // The fallen get up and walk home: gone once nobody is looking at them.
        for (int i = riders.Count - 1; i >= 0; i--)
            if (!riders[i].suit.root.gameObject.activeSelf && riders[i].down <= 0f) Remove(i);
    }

    // ── For the HUD and radar ────────────────────────────────────────────────

    public int RiderCount => riders.Count;
    public Vector3 RiderAt(int i) => riders[i].at;

    void RefreshText(GameManager gm)
    {
        Status = Wanted == 0 ? "" : cracking ? "CRACKING THE VAULT" : Seen ? (Hot > 0 ? "CARRYING " + Hot : "THEY SEE YOU")
               : "LOSING THEM  " + Mathf.CeilToInt(CoolTime - cool);
        Prompt = Near == Door.Bank && !cracking && Wanted == 0
            ? Emptied && !Campaign.Asks("ROB") ? "THE VAULT IS EMPTY FOR NOW" : Settlement.Ruined(world.Kind) ? Keys.Prompt(Key.Use, "BREAK INTO THE VAULT") : Keys.Prompt(Key.Use, "ROB THE BANK") : "";
        if (Near != Door.Garage) return;
        Menu[0] = mending ? "REPAIRING…" : "REPAIR SHIP   FREE";
        Menu[1] = BikeMod >= MaxMod ? "SPEEDER   FULLY TUNED" : "TUNE SPEEDER   " + BikeCost[BikeMod];
        Menu[2] = JetMod >= MaxMod ? "JETPACK   FULL CELLS" : "BIGGER JETPACK   " + JetCost[JetMod];
        Menu[3] = Progression.FieldLevel >= Progression.MaxField ? "SHIELD   TOP MARK" : "BETTER SHIELD   " + Progression.FieldCost(Progression.FieldLevel);
    }
}
