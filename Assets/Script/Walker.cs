using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// The Legion's siege walker on Titanhold: a hundred and thirty metres of
// foundry on six legs, going round and round a country it has already taxed.
//
// The gait is a function of distance walked and nothing else: a foot's n-th
// step is where the body will be at mid-stance, so a planted foot cannot slide
// (smoke-tested) and the legs are solved from hip to foot every frame. Shoot
// out three knees and it goes down on its belly; its heat vents have to open
// then; with the vents gone the furnace in its chest does.
public class Walker : Colossus
{
    public override string Called => "INDEMNITY";
    protected override string Kind => "LEGION SIEGE WALKER";
    static readonly string[] goals = { "Break its glowing knees", "It is down: hit the heat vents on its back", "The furnace is open: destroy the core" };
    protected override string[] Goals => goals;
    protected override float Room => 85f;
    protected override float Climb => 42f;
    protected override float Notice => 850f;
    protected override int Need(int stage) => stage < 2 ? 3 : 1;

    const float Stride = 54f, Duty = 0.62f, Ride = 62f, Sat = 27f, Pace = 12f;
    const float Thigh = 50f, Shin = 88f, Ankle = 7f;
    public const int Legs = 6;
    static readonly Color furnace = KitMesh.Glow(new Color(0.95f, 0.2f, 0.025f, 1f)), eyeRed = KitMesh.Glow(new Color(0.8f, 0.05f, 0.03f, 1f));

    class Leg
    {
        public Vector3 hip, home;       // on the body; on the ground plane under it
        public float side, group;
        public Transform thigh, shin, foot;
        public Part knee;
        public int step = int.MinValue;
        public Vector3 at;              // canonical, where the sole is now
        public bool down, fell;
        public float set;               // 0-1: a foot caught in the air, being put down
    }

    readonly Leg[] legs = new Leg[Legs];
    Transform body, tower, head, gun;
    readonly Transform[] lids = new Transform[4], doors = new Transform[2], pods = new Transform[4];
    float walked = 400f, pace, ride = Ride, splay, open, chest;
    Vector3 up = Vector3.up;
    bool settled;

    public override Vector3 Heart => body != null ? body.TransformPoint(new Vector3(0f, 6f, 10f)) : transform.position;
    public Vector3 Foot(int i) => legs[i].foot.position;
    public bool Planted(int i) => legs[i].down;
    public float Reach(int i) => (legs[i].thigh.position - legs[i].foot.position - Vector3.up * Ankle).magnitude / (Thigh + Shin);

    // ── Walking ──────────────────────────────────────────────────────────────

    Vector3 Footfall(Leg l, int n)
    {
        // Mid-stance of step n, along the road.
        float s = (n - l.group + Duty * 0.5f) * Stride;
        Vector2 p = Route.At(s), f = Route.Heading(s);
        Vector2 q = p + new Vector2(f.y, -f.x) * (l.home.x + l.side * splay) + f * l.home.z;
        return new Vector3(q.x, Ground(q.x, q.y), q.y);
    }

    protected override void Move(float dt, GameManager gm)
    {
        if (Down) { Topple(dt, gm); return; }
        float want = Stage > 0 ? 0f : Pace * (1f - 0.17f * (Legs - Left(0)));
        pace = Mathf.MoveTowards(pace, want, dt * (Stage > 0 ? 14f : 5f));
        Advance(pace * dt, dt, gm);
        Arms(dt, gm);
    }

    // Also what the smoke test steps.
    public void Advance(float by, float dt, GameManager gm)
    {
        walked += by;
        // Going down, the feet slide out from under it: the knees sink, and its
        // back lies open to whoever comes from above.
        if (Stage > 0) splay = Mathf.MoveTowards(splay, 64f, dt * 26f);
        Vector2 p = Route.At(walked), f = Route.Heading(walked);
        float mean = 0f, front = 0f, left = 0f, sag = 0f, list = 0f;
        foreach (var l in legs)
        {
            float u = walked / Stride + l.group;
            int n = Mathf.FloorToInt(u);
            float k = u - n;
            Vector3 a = Footfall(l, n);
            bool was = l.down;
            l.down = k < Duty;
            if (l.down) l.at = a;
            else
            {
                float t = (k - Duty) / (1f - Duty);
                Vector3 b = Footfall(l, n + 1);
                float lift = Mathf.Sin(Mathf.PI * Mathf.Pow(t, 0.8f)) * (l.knee.Dead ? 7f : 21f);
                if (Stage > 0) l.set = Mathf.MoveTowards(l.set, 1f, dt * 0.9f);
                Vector3 q = Vector3.Lerp(a, b, Ease(t));
                float floor = Ground(q.x, q.z);
                q.y = Mathf.Lerp(Mathf.Max(Mathf.Lerp(a.y, b.y, Ease(t)) + lift, floor + lift * 0.4f), floor, Ease(l.set));
                l.at = q;
                if (l.set >= 1f) l.down = true;
            }
            if (l.down && !was && l.step != int.MinValue) Land(l, gm);
            l.step = n;
            // The ground under the feet, not the feet: a raised one mustn't rock it.
            float y = Ground(l.at.x, l.at.z);
            mean += y / Legs;
            if (Mathf.Abs(l.home.z) > 1f) front += y * Mathf.Sign(l.home.z) * 0.5f;
            left -= y * l.side / 3f;
            // It sits lower as knees go, and over toward the bad side.
            if (l.knee.Dead) { sag += 4f; list += l.side * 3.2f; }
        }
        float rise = Stage > 0 ? Sat : Ride - sag;
        ride = Mathf.MoveTowards(ride, rise, dt * (Stage > 0 ? 17f : 5f));
        if (Stage > 0 && !settled && ride <= Sat + 0.5f) { settled = true; Belly(gm); }
        float bob = pace / Pace * Mathf.Sin(walked / Stride * Mathf.PI * 4f) * 1.4f, high = mean + ride + bob;
        float ease = dt <= 0f ? 1f : 1f - Mathf.Exp(-dt * (Stage > 0 ? 6f : 1.6f));
        at = new Vector3(p.x, Mathf.Lerp(at.y, high, ease), p.y);

        Vector3 fwd = new Vector3(f.x, 0f, f.y), right = new Vector3(f.y, 0f, -f.x);
        Vector3 lean = (Vector3.up - fwd * Mathf.Clamp(front / 108f, -0.2f, 0.2f) * 0.7f + right * Mathf.Clamp(left / 138f, -0.2f, 0.2f) * 0.7f
                        + right * Mathf.Sin(list * Mathf.Deg2Rad) * (Stage > 0 ? 0.4f : 1f)
                        + right * Mathf.Sin(walked / Stride * Mathf.PI * 2f) * 0.012f * pace / Pace).normalized;
        up = Vector3.Slerp(up, lean, dt <= 0f ? 1f : 1f - Mathf.Exp(-dt * 1.6f));
        body.localPosition = new Vector3(0f, at.y, 0f);
        body.localRotation = Quaternion.LookRotation(Vector3.ProjectOnPlane(fwd, up), up);
        foreach (var l in legs) Solve(l);
    }

    // Hip to foot, knee up and out.
    void Solve(Leg l)
    {
        Vector3 foot = Local(l.at);
        l.foot.localPosition = foot;
        Vector3 fwd = Vector3.ProjectOnPlane(body.localRotation * Vector3.forward, Vector3.up).normalized;
        float slope = l.down ? Mathf.Clamp((Ground(l.at.x + fwd.x * 9f, l.at.z + fwd.z * 9f) - Ground(l.at.x - fwd.x * 9f, l.at.z - fwd.z * 9f)) / 18f, -0.4f, 0.4f) : -0.22f;
        l.foot.localRotation = Quaternion.LookRotation(fwd + Vector3.up * slope, Vector3.up);
        Vector3 hip = body.localPosition + body.localRotation * l.hip, ankle = foot + Vector3.up * Ankle, d = ankle - hip;
        float len = Mathf.Clamp(d.magnitude, Shin - Thigh + 1f, Thigh + Shin - 0.5f);
        float a = Mathf.Acos(Mathf.Clamp((Thigh * Thigh + len * len - Shin * Shin) / (2f * Thigh * len), -1f, 1f));
        Vector3 dir = d.normalized, outw = body.localRotation * new Vector3(l.side, 0f, l.home.z * 0.006f);
        Vector3 pole = Vector3.ProjectOnPlane(Vector3.up * 1.2f + outw, dir).normalized;
        Vector3 bone = dir * Mathf.Cos(a) + pole * Mathf.Sin(a), knee = hip + bone * Thigh;
        l.thigh.localPosition = hip;
        l.thigh.localRotation = Along(bone, outw);
        l.shin.localPosition = knee;
        l.shin.localRotation = Along((ankle - knee).normalized, outw);
    }

    static Quaternion Along(Vector3 dir, Vector3 face)
    {
        Vector3 z = Vector3.ProjectOnPlane(face, dir);
        if (z.sqrMagnitude < 0.01f) z = Vector3.ProjectOnPlane(Vector3.up, dir);
        return Quaternion.LookRotation(z, dir);
    }

    // Eight thousand tonnes on one foot.
    void Land(Leg l, GameManager gm)
    {
        if (gm == null || gm.Focus == null) return;
        Vector3 pos = InWorld(l.at);
        if ((gm.Focus.position - pos).sqrMagnitude > 2200f * 2200f) return;
        Blaze.Wave(pos + Vector3.up, 12f, 8f, 9f, 0.75f);
        SFX.Play(SFX.Id.BigBoom, pos, 1f, 0.42f);
        Shake(gm, pos, 1.1f, 420f);
        World.Fell(pos, Vector3.down, 15f);
        Hurt(gm, pos, gm.Foot != null ? 22f : 15f, 2);
    }

    void Belly(GameManager gm)
    {
        if (gm == null) return;
        Vector3 pos = InWorld(new Vector3(at.x, at.y - Sat, at.z));
        for (int i = 0; i < 3; i++) Blaze.Wave(pos + Vector3.up * 2f, 34f + i * 16f, 16f, 17f, 0.75f);
        SFX.Ui(SFX.Id.BigBoom, 1f, 0.35f);
        Shake(gm, pos, 2.6f, 900f);
        World.Fell(pos, Vector3.down, 48f);
    }

    // ── Its arms ─────────────────────────────────────────────────────────────

    float podT = 2f, mortarT = 5f, beamT = 8f, bite, smokeT;
    int podN, volley;
    enum Beam { Idle, Track, Hold, Fire }
    Beam beam;
    Vector3 line = Vector3.forward;
    Transform ray;
    Renderer rayLit;
    static Material thin, thick;

    void Arms(float dt, GameManager gm)
    {
        // Stacks: you can see where it is by its smoke.
        smokeT -= dt;
        Vector3 me = gm.Focus.position;
        float far = (Heart - me).magnitude;
        if (smokeT <= 0f && far < 4200f)
        {
            smokeT = 0.32f;
            for (int s = -1; s <= 1; s += 2) Blaze.Smoke(tower.TransformPoint(new Vector3(s * 11f, 52f, -13f)), 1, 13f, 1.5f, 0.05f, 11f, 0.15f);
        }
        float was = open + chest;
        if (Stage == 1) open = Mathf.Min(1f, open + dt * 0.45f);
        if (Stage == 2) chest = Mathf.Min(1f, chest + dt * 0.4f);
        if (open + chest != was) Hinge();

        // The head follows whoever is about.
        bool hunting = Fighting && far < 1100f;
        Vector3 look = body.InverseTransformDirection(Ahead(gm, 0.2f) - head.position).normalized;
        float yaw = hunting ? Mathf.Clamp(Mathf.Atan2(look.x, look.z) * Mathf.Rad2Deg, -62f, 62f) : Mathf.Sin(Time.time * 0.21f) * 26f;
        float pitch = hunting ? Mathf.Clamp(-Mathf.Asin(look.y) * Mathf.Rad2Deg, -38f, 26f) : 6f;
        if (Stage == 2) pitch = Mathf.Min(pitch, -18f); // head thrown back from the heat: its gun mustn't cover the core
        if (beam != Beam.Hold && beam != Beam.Fire)
            head.localRotation = Quaternion.RotateTowards(head.localRotation, Quaternion.Euler(pitch, yaw, 0f), 32f * dt);
        if (!hunting) { Quiet(4f); return; }

        // Side guns, one after another.
        podT -= dt;
        if (podT <= 0f && Stage == 0)
        {
            podT = 0.85f / Mathf.Clamp(gm.NpcSkill, 0.5f, 1.6f);
            podN = (podN + 1) % pods.Length;
            var g = pods[podN];
            if (far < 430f && Vector3.Dot(me - g.position, body.right * (podN % 2 == 0 ? -1f : 1f)) > 0f)
            {
                Vector3 from = g.position + (me - g.position).normalized * 20f;
                FX.MuzzleFlash(from, FX.Accent(Faction.Enemy));
                Spit(gm, from, 135f, 3.4f, 3f);
            }
        }

        // Mortars on its back: rings in the air ahead of you, closing.
        mortarT -= dt;
        if (mortarT <= 0f && far < 900f)
        {
            volley++;
            mortarT = volley % 4 == 0 ? (Stage == 0 ? 8f : 9f) : 1.1f;
            const float Delay = 2.3f;
            Vector3 from = body.TransformPoint(new Vector3(volley % 2 == 0 ? 9f : -9f, 33f, -5f));
            Vector3 to = Ahead(gm, Delay * 0.85f) + Random.insideUnitSphere * 26f;
            to.y = Mathf.Max(to.y, World.Center.y + World.HeightAt(to) + 3f);
            Throw(from, to, Delay, 24f, 2, false);
            FX.MuzzleFlash(from, new Color(1f, 0.6f, 0.3f));
            Blaze.Smoke(from, 4, 6f, 9f, 0.25f, 6f);
            SFX.Play(SFX.Id.Boom, from, 1f, 0.5f);
        }
        Lance(gm, dt, far);
    }

    void Quiet(float wait)
    {
        beam = Beam.Idle;
        beamT = Mathf.Max(beamT, wait);
        if (ray != null) ray.gameObject.SetActive(false);
    }

    void MakeRay()
    {
        var k = new KitMesh(4f);
        k.Tube(Vector3.zero, Vector3.forward, 0.5f, 0.5f, Color.white, 14);
        if (thin == null) { thin = GlowMat(new Color(1f, 0.15f, 0.08f, 0.55f)); thick = GlowMat(new Color(1f, 0.5f, 0.2f, 0.95f)); }
        ray = Wear(Bone("Lance", transform, null), Keep(k.Build("Lance")), thin);
        rayLit = ray.GetComponent<Renderer>();
        rayLit.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        ray.gameObject.SetActive(false);
    }

    // The main gun. A thin line finds you, stops dead, and three quarters of a
    // second later everything along it burns: be somewhere else by then.
    void Lance(GameManager gm, float dt, float far)
    {
        if (ray == null) MakeRay();
        beamT -= dt;
        Vector3 from = gun.TransformPoint(Vector3.forward * 30f), to = Ahead(gm, 0.25f) - from;
        if (beam == Beam.Idle)
        {
            if (beamT > 0f || far > 760f || Vector3.Angle(gun.forward, to) > 16f) return;
            beam = Beam.Track;
            beamT = 2.1f;
            line = gun.forward;
            rayLit.sharedMaterial = thin;
            ray.gameObject.SetActive(true);
            SFX.Play(SFX.Id.Warp, from, 1f, 1.5f);
        }
        else if (beam == Beam.Track)
        {
            line = Vector3.RotateTowards(line, to.normalized, 26f * Mathf.Deg2Rad * dt, 0f);
            if (beamT <= 0f) { beam = Beam.Hold; beamT = 0.75f; SFX.Play(SFX.Id.Click, from, 1f, 0.5f); }
        }
        else if (beam == Beam.Hold && beamT <= 0f)
        {
            beam = Beam.Fire;
            beamT = 1.1f;
            bite = 0f;
            rayLit.sharedMaterial = thick;
            SFX.Play(SFX.Id.BigBoom, from, 1f, 1.3f);
            Shake(gm, from, 1.2f, 700f);
        }
        float reach = 1000f;
        RaycastHit end;
        bool ground = Physics.Raycast(from, line, out end, reach, 1, QueryTriggerInteraction.Ignore);
        if (ground) reach = end.distance;
        if (beam == Beam.Fire)
        {
            if (beamT <= 0f) { Quiet(Random.Range(8f, 12f) / Mathf.Clamp(gm.NpcSkill, 0.6f, 1.5f)); return; }
            if (bite == 0f && ground && end.collider.GetComponentInParent<Ship>() == null)
            {
                Blaze.Fireball(end.point, 16f);
                Blaze.Wave(end.point, 14f, 12f, 11f, 0.6f);
                World.Dig(end.point, 14f);
            }
            bite -= dt;
            Vector3 off = gm.Focus.position - from;
            float along = Vector3.Dot(off, line);
            if (bite <= 0f && along > 0f && along < reach + 7f && Hurt(gm, from + line * along, 7f, 3)) bite = 0.5f;
            if (Random.value < dt * 30f) Blaze.Sparks(from + line * Random.Range(4f, 60f), 2, 14f);
        }
        float wide = beam == Beam.Fire ? 9f + Mathf.Sin(Time.time * 60f) * 2f : beam == Beam.Hold ? 1.5f : 0.7f;
        ray.position = from;
        ray.rotation = Quaternion.LookRotation(line);
        ray.localScale = new Vector3(wide, wide, reach);
    }

    // ── Coming apart ─────────────────────────────────────────────────────────

    public override bool Open(Part p) => base.Open(p) && (Stage != 1 || open > 0.6f) && (Stage != 2 || chest > 0.6f);

    protected override void OnPart(Part p, GameManager gm)
    {
        Burn.Light(p.transform.parent, p.transform.localPosition, p.size * 0.45f, 70f);
        if (Stage == 0) gm.AnnounceMsg("KNEE GONE — IT IS SLOWING");
    }

    protected override void OnStage(GameManager gm)
    {
        // The knees left over go dark with it: nothing there to shoot at now.
        foreach (var p in Parts) if (p.stage < Stage) p.lit.enabled = false;
        SFX.Ui(SFX.Id.BigBoom, 0.8f, 0.3f);
        Quiet(5f);
    }

    void Hinge()
    {
        for (int i = 0; i < 4; i++) lids[i].localRotation = Quaternion.Euler(0f, 0f, (i % 2 == 0 ? 1f : -1f) * 112f * Ease(open));
        for (int i = 0; i < 2; i++) doors[i].localRotation = Quaternion.Euler(0f, (i == 0 ? 1f : -1f) * 118f * Ease(chest), 0f);
    }

    int bangs, blows;
    protected override void Fall(GameManager gm) { Quiet(99f); }

    // Five seconds of furnace running away inside it, then the back goes out of
    // it: the head drops, the tower goes over, the legs splay, and it burns.
    void Topple(float dt, GameManager gm)
    {
        const float Fuse = 5f;
        const int Bangs = 22;
        while (bangs < Bangs && downT > bangs * Fuse / Bangs)
        {
            Vector3 p = body.TransformPoint(new Vector3((bangs % 2 == 0 ? -1f : 1f) * Random.Range(24f, 32f), Random.Range(-4f, 46f), Random.Range(-52f, 56f)));
            Blaze.Fireball(p, 10f + bangs * 0.8f);
            SFX.Play(SFX.Id.Boom, p, 1f, Random.Range(0.6f, 0.9f));
            Shake(gm, p, 0.4f, 600f);
            bangs++;
        }
        if (downT < Fuse || downT > Fuse + 14f) return;
        // Three blows, stern to bow, each opening more of it up.
        if (blows < 3 && downT > Fuse + blows * 0.55f)
        {
            Vector3 p = body.TransformPoint(new Vector3(0f, 14f, -36f + blows * 38f));
            blows++;
            for (int i = 0; i < 9; i++) Blaze.Fireball(p + Random.insideUnitSphere * 30f, 44f);
            Blaze.Sparks(p, 60, 90f);
            Blaze.Wave(p + Vector3.down * 22f, 34f + 26f * blows, 34f, 30f, 0.6f);
            FX.Flash(p, new Color(1f, 0.7f, 0.4f), 16f, 1.4f);
            SFX.Ui(SFX.Id.BigBoom, 1f, 0.26f + 0.05f * blows);
            Shake(gm, p, 3f, 1500f);
        }
        if (downT < Fuse + 11f && Random.value < dt * 9f) Blaze.Smoke(body.TransformPoint(new Vector3(Random.Range(-14f, 14f), 24f, Random.Range(-40f, 40f))), 1, 30f, 5f, 0.04f, 26f);
        if (bangs == Bangs)
        {
            bangs++;
            World.Fell(body.position, Vector3.down, 90f);
            foreach (var l in lids) Fling(l);
            foreach (var d in doors) Fling(d);
            foreach (var q in pods) Fling(q);
            foreach (var spot in new[] { new Vector3(0f, 18f, 30f), new Vector3(12f, 16f, -10f), new Vector3(-10f, 22f, -36f), new Vector3(0f, 34f, -30f), new Vector3(0f, -4f, 58f) })
                Burn.Light(body, spot, 10f, 260f);
        }
        float t = downT - Fuse, k = Ease(t / 3.4f), s = Mathf.Clamp01(t / 1.7f);
        body.localPosition = new Vector3(0f, at.y - 13f * s * s, 0f);
        tower.localRotation = Quaternion.Euler(-10f * k, 0f, 74f * k * k);
        if (k > 0.9f && bangs == Bangs + 1)
        {
            bangs++;
            Vector3 p = tower.TransformPoint(new Vector3(0f, 34f, 0f));
            Blaze.Wave(p, 30f, 18f, 15f, 0.7f);
            Blaze.Fireball(p, 20f);
            SFX.Play(SFX.Id.BigBoom, p, 1f, 0.45f);
            Shake(gm, p, 1.6f, 700f);
        }
        head.localRotation = Quaternion.RotateTowards(head.localRotation, Quaternion.Euler(44f, 9f, 14f), Mathf.Min(40f, t * 26f) * dt);
        // Legs with a knee shot out go down flat, one after another; the rest let go outward.
        for (int i = 0; i < Legs; i++)
        {
            var l = legs[i];
            Solve(l);
            if (l.knee.Dead) { Drop(l, Mathf.Clamp01((t - 0.6f - 0.4f * i) / 1.3f), gm); continue; }
            l.thigh.localRotation = Quaternion.AngleAxis(-14f * k * l.side, body.localRotation * Vector3.forward) * l.thigh.localRotation;
            l.shin.localPosition = l.thigh.localPosition + l.thigh.localRotation * Vector3.up * Thigh;
            l.shin.localRotation = Along((l.foot.localPosition + Vector3.up * Ankle - l.shin.localPosition).normalized, body.localRotation * new Vector3(l.side, 0f, 0f));
        }
        for (int i = loose.Count - 1; i >= 0; i--) if (Tumble(i, dt)) { loose.RemoveAt(i); flung.RemoveAt(i); }
    }

    void Drop(Leg l, float t, GameManager gm)
    {
        t *= t;
        Vector3 hip = l.thigh.localPosition, away = Vector3.ProjectOnPlane(body.localRotation * new Vector3(l.side, 0f, l.home.z * 0.006f), Vector3.up).normalized;
        Vector3 bone = Vector3.Slerp(l.thigh.localRotation * Vector3.up, Flat(hip, away, Thigh), t), knee = hip + bone * Thigh;
        Vector3 low = Vector3.Slerp(l.shin.localRotation * Vector3.up, Flat(knee, away, Shin), t);
        l.thigh.localRotation = Along(bone, Vector3.Slerp(away, Vector3.up, t));
        l.shin.localPosition = knee;
        l.shin.localRotation = Along(low, Vector3.Slerp(away, Vector3.up, t));
        l.foot.localPosition = knee + low * Shin - Vector3.up * Ankle * (1f - t);
        l.foot.localRotation = Quaternion.Slerp(l.foot.localRotation, Quaternion.LookRotation(Vector3.up, away), t);
        if (t < 1f || l.fell) return;
        l.fell = true;
        Vector3 p = transform.TransformPoint(knee);
        for (int i = 0; i < 3; i++) Blaze.Wave(p + away * (i * 36f - 20f), 16f, 16f, 16f, 0.75f);
        SFX.Play(SFX.Id.BigBoom, p, 1f, 0.4f);
        Shake(gm, p, 1.6f, 700f);
    }

    // From a joint, the way a limb of this length points once it lies on the ground.
    Vector3 Flat(Vector3 joint, Vector3 away, float length)
    {
        Vector3 end = joint + away * length;
        float dy = Mathf.Clamp((Ground(at.x + end.x, at.z + end.z) + 7f - joint.y) / length, -0.9f, 0.9f);
        return away * Mathf.Sqrt(1f - dy * dy) + Vector3.up * dy;
    }

    readonly List<Transform> loose = new List<Transform>();
    readonly List<Vector3> flung = new List<Vector3>();

    void Fling(Transform t)
    {
        t.SetParent(transform, true);
        loose.Add(t);
        flung.Add((t.position - body.position).normalized * Random.Range(22f, 42f) + Vector3.up * Random.Range(24f, 46f));
        foreach (var c in t.GetComponents<Collider>()) c.enabled = false;
    }

    // True once it has come to rest.
    bool Tumble(int i, float dt)
    {
        var t = loose[i];
        Vector3 v = flung[i] += Vector3.down * 22f * dt;
        t.position += v * dt;
        t.Rotate(new Vector3(70f, 40f, 90f) * dt, Space.Self);
        if (Random.value < dt * 12f) Blaze.Smoke(t.position, 1, 5f, 0.5f, 0.06f, 0.6f);
        if (t.position.y > World.Center.y + World.HeightAt(t.position) + 2f) return false;
        Blaze.Wave(t.position, 9f, 6f, 6f, 0.75f);
        SFX.Play(SFX.Id.Boom, t.position, 0.8f, 0.6f);
        return true;
    }

    // ── Building it ──────────────────────────────────────────────────────────

    protected override IEnumerator Assemble()
    {
        body = Bone("Body", transform, Hull());
        Solid(body, new Vector3(0f, 0f, -4f), new Vector3(46f, 26f, 100f));
        Solid(body, new Vector3(0f, 16f, -14f), new Vector3(34f, 16f, 74f));
        yield return null;

        tower = Bone("Tower", body, Tower());
        tower.localPosition = new Vector3(0f, 22f, -30f);
        Solid(tower, new Vector3(0f, 20f, 0f), new Vector3(26f, 40f, 26f));
        Solid(tower, new Vector3(0f, 46f, 3f), new Vector3(30f, 12f, 20f));
        yield return null;

        head = Bone("Head", body, Head());
        head.localPosition = new Vector3(0f, 17f, 54f);
        Solid(head, new Vector3(0f, 1f, 15f), new Vector3(24f, 20f, 36f));
        gun = Bone("Gun", head, Gun());
        gun.localPosition = new Vector3(0f, -9f, 14f);
        Solid(gun, new Vector3(0f, 0f, 12f), new Vector3(8f, 8f, 30f));
        yield return null;

        for (int i = 0; i < pods.Length; i++)
        {
            pods[i] = Bone("Side gun", body, SideGun(i % 2 == 0 ? -1f : 1f));
            pods[i].localPosition = new Vector3(i % 2 == 0 ? -27f : 27f, -7f, i < 2 ? 18f : -18f);
        }
        yield return null;

        // Heat vents down its spine, under lids.
        for (int i = 0; i < 4; i++)
        {
            float side = i % 2 == 0 ? -1f : 1f;
            var spot = new Vector3(side * 10f, 27.6f, i < 2 ? 27f : 8f);
            var g = new Forge(60 + i);
            for (int s = -2; s <= 2; s++) g.k.Slab(new Vector3(0f, 0f, s * 2.7f), Quaternion.Euler(30f, 0f, 0f), new Vector3(11f, 0.8f, 2.4f), furnace);
            g.k.Slab(Vector3.down * 1.2f, Quaternion.identity, new Vector3(12f, 1f, 14f), KitMesh.Glow(new Color(0.8f, 0.12f, 0.02f, 1f)));
            Weak("Vent", body, spot, Quaternion.identity, 1, 15f, 13f, g).GetComponent<BoxCollider>().size = new Vector3(13f, 7f, 15f);
            var l = new Forge(70 + i);
            l.Block(new Vector3(-side * 6.6f, 1.2f, 0f), Quaternion.identity, new Vector3(13.2f, 2.6f, 16.5f), 0.95f, 6f, 0.7f);
            lids[i] = Bone("Lid", body, l);
            lids[i].localPosition = spot + new Vector3(side * 6.8f, 1.6f, 0f);
        }
        yield return null;

        // The furnace behind its breastplate.
        var core = new Forge(80);
        core.Strut(new Vector3(0f, 0f, -3f), new Vector3(0f, 0f, 1f), 7.6f, 6.4f, KitMesh.Glow(new Color(1f, 0.3f, 0.05f, 1f)), 14);
        for (int i = 0; i < 6; i++) core.Beam(new Vector3(0f, 0f, 1.8f), Quaternion.Euler(0f, 0f, i * 60f) * new Vector3(0f, 9f, 1.4f), 1.3f, 1.3f, core.dark);
        Weak("Core", body, new Vector3(0f, -5f, 57.5f), Quaternion.identity, 2, 38f, 17f, core).GetComponent<BoxCollider>().size = new Vector3(18f, 17f, 8f);
        for (int i = 0; i < 2; i++)
        {
            float side = i == 0 ? -1f : 1f;
            var d = new Forge(82 + i);
            d.Block(new Vector3(-side * 5.6f, 0f, 1f), Quaternion.identity, new Vector3(10.8f, 19f, 3.6f), 0.94f, 6f, 0.8f);
            for (int s = -1; s <= 1; s++) d.k.Slab(new Vector3(-side * 5f, s * 5.6f, 3.9f), Quaternion.identity, new Vector3(8f, 0.7f, 1f), furnace);
            doors[i] = Bone("Door", body, d);
            doors[i].localPosition = new Vector3(side * 11.4f, -5f, 63f);
        }
        yield return null;

        Mesh thigh = Keep(ThighMesh().Mesh("Thigh"));
        yield return null;
        Mesh shin = Keep(ShinMesh().Mesh("Shin"));
        yield return null;
        Mesh foot = Keep(FootMesh().Mesh("Foot"));
        yield return null;
        for (int i = 0; i < Legs; i++)
        {
            float side = i % 2 == 0 ? -1f : 1f, z = (1 - i / 2) * 38f;
            var l = legs[i] = new Leg { side = side, hip = new Vector3(side * 23f, 2f, z * 0.92f), home = new Vector3(side * 69f, 0f, z * 1.42f), group = i == 0 || i == 3 || i == 4 ? 0f : 0.5f };
            l.thigh = Wear(Bone("Thigh", transform, null), thigh);
            l.shin = Wear(Bone("Shin", transform, null), shin);
            l.foot = Wear(Bone("Foot", transform, null), foot);
            Solid(l.thigh, Vector3.up * Thigh * 0.45f, new Vector3(13f, Thigh * 0.8f, 15f));
            Solid(l.shin, Vector3.up * 50f, new Vector3(12f, 68f, 13f));
            Solid(l.foot, Vector3.up * 3.5f, new Vector3(24f, 7f, 28f));
            var g = new Forge(90 + i);
            for (int s = -1; s <= 1; s += 2)
            {
                g.Strut(new Vector3(s * 8f, 0f, 0f), new Vector3(s * 12.4f, 0f, 0f), 7.4f, 6f, furnace, 16);
                g.Strut(new Vector3(s * 11.6f, 0f, 0f), new Vector3(s * 14f, 0f, 0f), 3.4f, 2.6f, g.dark, 8);
                // Caged: iron over fire, not a lamp.
                for (int b = 0; b < 7; b++)
                {
                    Vector3 spoke = Quaternion.Euler(b * 360f / 7f, 0f, 0f) * Vector3.up;
                    g.Beam(new Vector3(s * 13f, 0f, 0f) + spoke * 2f, new Vector3(s * 11.4f, 0f, 0f) + spoke * 8.4f, 1.5f, 1.3f, g.dark);
                    g.Beam(new Vector3(s * 11.4f, 0f, 0f) + spoke * 8.2f, new Vector3(s * 11.4f, 0f, 0f) + Quaternion.Euler(360f / 7f, 0f, 0f) * spoke * 8.2f, 2f, 1.6f, g.trim);
                }
            }
            l.knee = Weak("Knee", l.shin, Vector3.zero, Quaternion.identity, 0, 18f, 21f, g);
        }
        var red = new Color(1f, 0.16f, 0.08f, 1f);
        for (int s = -1; s <= 1; s += 2) Shine(head, new Vector3(s * 5f, 3f, 35f), red, 15f);
        Shine(tower, new Vector3(0f, 58f, 0f), red, 22f, 1.6f);
        Hinge();
        Advance(0f, 0f, null);
    }

    static Forge.Rib R(float z, float y, float w, float h) => new Forge.Rib(z, y, w, h);

    Forge Hull()
    {
        var f = new Forge(5);
        f.Hull(new[] { R(-56f, 2f, 13f, 9f), R(-46f, 0f, 21f, 14f), R(-18f, -1f, 24f, 15f), R(14f, -1f, 25f, 15f), R(40f, -1f, 22f, 14.5f), R(55f, -3f, 15f, 12f) }, 8.5f, 0.9f);
        // Back deck, stepped up toward the tower, with a trench for the vents.
        f.Block(new Vector3(0f, 17f, -32f), Quaternion.identity, new Vector3(36f, 9f, 34f), 0.86f, 8f, 0.9f);
        for (int s = -1; s <= 1; s += 2)
        {
            f.Block(new Vector3(s * 19f, 18f, 16f), Quaternion.Euler(0f, 0f, -s * 12f), new Vector3(5f, 13f, 48f), 0.8f, 8f, 0.8f);
            f.k.Slab(new Vector3(s * 10f, 22.3f, 16f), Quaternion.identity, new Vector3(15f, 7f, 40f), f.dark);
            // Flank armour: long skirts over the hips, red-edged.
            for (int i = -1; i <= 1; i++)
            {
                f.Block(new Vector3(s * 29f, 11f, i * 35f), Quaternion.Euler(0f, 0f, -s * 32f), new Vector3(5f, 15f, 27f), 0.82f, 7.5f, 0.9f);
                f.k.Slab(new Vector3(s * 33.6f, 4.2f, i * 35f), Quaternion.Euler(0f, 0f, -s * 32f), new Vector3(3f, 1.6f, 25f), f.trim);
                f.Drum(new Vector3(s * 23f, 2f, i * 35f), Vector3.forward, 9.5f, 15f, f.trim);
            }
            // Pipes slung under the belly, and lights along the flank.
            for (int i = 0; i < 3; i++) f.Strut(new Vector3(s * (3f + i * 3.6f), -17.4f, -40f), new Vector3(s * (3f + i * 3.6f), -17.4f, 38f), 1.3f, 1.3f, i == 1 ? f.trim : f.bone, 8);
            for (int i = 0; i < 6; i++) f.k.Slab(new Vector3(s * 26.4f, -5.5f, -14f + i * 7f), Quaternion.identity, new Vector3(2f, 0.9f, 3.4f), eyeRed);
        }
        f.k.Slab(new Vector3(0f, 24f, 16f), Quaternion.identity, new Vector3(4f, 9f, 42f), f.plate, 0.6f);
        // Mortar throats either side of the spine, aft of the vents.
        for (int s = -1; s <= 1; s += 2)
            for (int i = 0; i < 2; i++)
                f.Strut(new Vector3(s * 9f, 20f, -7f - i * 5.6f), new Vector3(s * 9f, 31f, -4f - i * 5.6f), 2.5f, 2.7f, f.dark, 12);
        // The collar round the furnace.
        for (int s = -1; s <= 1; s += 2)
        {
            f.Block(new Vector3(s * 15.4f, -5f, 58f), Quaternion.Euler(0f, s * 8f, 0f), new Vector3(6f, 25f, 12f), 0.85f, 7f, 0.8f);
            f.k.Slab(new Vector3(0f, -5f + s * 12.6f, 58.4f), Quaternion.identity, new Vector3(27f, 5f, 11f), f.dark);
        }
        // Its stern: exhaust grille and two great fins.
        for (int i = 0; i < 5; i++) f.k.Slab(new Vector3(0f, -4f + i * 3.4f, -57f), Quaternion.Euler(24f, 0f, 0f), new Vector3(20f, 1f, 2.6f), i % 2 == 0 ? furnace : f.bone);
        for (int s = -1; s <= 1; s += 2) f.Block(new Vector3(s * 17f, 13f, -58f), Quaternion.Euler(-24f, 0f, -s * 18f), new Vector3(3f, 34f, 13f), 0.45f, 7f, 0.7f);
        return f;
    }

    // A citadel: slab-sided, overhanging, two stacks and a red-lit gallery.
    Forge Tower()
    {
        var f = new Forge(9);
        f.Block(new Vector3(0f, 12f, 0f), Quaternion.identity, new Vector3(27f, 26f, 27f), 0.84f, 7f, 0.9f);
        f.Block(new Vector3(0f, 32f, 1f), Quaternion.Euler(-3f, 0f, 0f), new Vector3(20f, 18f, 20f), 0.86f, 6.5f, 0.8f);
        f.Block(new Vector3(0f, 45.5f, 4f), Quaternion.Euler(4f, 0f, 0f), new Vector3(30f, 9f, 21f), 0.88f, 6f, 0.8f);
        f.k.Slab(new Vector3(0f, 45f, 14.9f), Quaternion.Euler(4f, 0f, 0f), new Vector3(25f, 1.7f, 2f), eyeRed);
        for (int s = -1; s <= 1; s += 2)
        {
            f.k.Slab(new Vector3(s * 15f, 45.4f, 4f), Quaternion.Euler(4f, 0f, 0f), new Vector3(2f, 1.5f, 15f), eyeRed);
            f.k.Slab(new Vector3(s * 9.8f, 32f, 11.2f), Quaternion.Euler(-3f, 0f, 0f), new Vector3(1.2f, 14f, 1.6f), f.trim);
            // Stacks up its back.
            f.Strut(new Vector3(s * 11f, 4f, -13f), new Vector3(s * 11f, 50f, -13f), 3.6f, 3f, f.dark, 14);
            for (int i = 0; i < 5; i++) f.Strut(new Vector3(s * 11f, 14f + i * 8f, -13f), new Vector3(s * 11f, 16f + i * 8f, -13f), 4.3f, 4.3f, i % 2 == 0 ? f.bone : f.trim, 14);
            f.Disc(new Vector3(s * 11f, 50.4f, -13f), Vector3.up, 2.4f, 12, furnace);
            // Blades: its silhouette from far off.
            f.Block(new Vector3(s * 14f, 60f, -3f), Quaternion.Euler(-16f, 0f, -s * 13f), new Vector3(2.2f, 30f, 10f), 0.35f, 6f, 0.5f);
            f.k.Slab(new Vector3(s * 14.4f, 60f, 3.4f), Quaternion.Euler(-16f, 0f, -s * 13f), new Vector3(1f, 28f, 2f), f.trim, 0.5f);
        }
        f.Strut(new Vector3(0f, 48f, -2f), new Vector3(0f, 78f, -8f), 1f, 0.3f, f.bone, 7);
        for (int i = 0; i < 3; i++) f.Beam(new Vector3(-7f + i * 1.6f, 57f + i * 6f, -4f - i * 1.2f), new Vector3(7f - i * 1.6f, 57f + i * 6f, -4f - i * 1.2f), 0.6f, 0.6f, f.bone);
        f.k.Slab(new Vector3(0f, 78f, -8f), Quaternion.identity, Vector3.one * 1.8f, eyeRed);
        return f;
    }

    // A visor over a slit: no face, only something looking.
    Forge Head()
    {
        var f = new Forge(13);
        f.Drum(new Vector3(0f, 0f, 1f), Vector3.right, 7f, 19f, f.trim);
        f.Hull(new[] { R(-2f, 1f, 9f, 8f), R(10f, 2f, 13f, 10f), R(24f, 0f, 11.5f, 8.5f), R(36f, -3.5f, 5.5f, 4f) }, 5.5f, 0.7f);
        f.Block(new Vector3(0f, 11f, 14f), Quaternion.Euler(9f, 0f, 0f), new Vector3(21f, 4f, 34f), 0.8f, 5.5f, 0.7f);           // brow
        f.k.Slab(new Vector3(0f, 14.6f, 12f), Quaternion.Euler(9f, 0f, 0f), new Vector3(3.4f, 5f, 34f), f.trim, 0.4f);
        f.k.Slab(new Vector3(0f, 5f, 31f), Quaternion.Euler(14f, 0f, 0f), new Vector3(18f, 2f, 6f), eyeRed, 0.9f);              // the slit
        f.k.Slab(new Vector3(0f, 7.8f, 31f), Quaternion.Euler(16f, 0f, 0f), new Vector3(20f, 2.6f, 10f), f.dark, 0.8f);
        for (int s = -1; s <= 1; s += 2)
        {
            f.Block(new Vector3(s * 12.6f, -1f, 20f), Quaternion.Euler(4f, -s * 14f, s * 8f), new Vector3(3.4f, 15f, 28f), 0.8f, 5.5f, 0.6f); // cheeks
            f.k.Slab(new Vector3(s * 9f, -6f, 31f), Quaternion.Euler(-8f, -s * 20f, 0f), new Vector3(2f, 5f, 12f), f.bone, 0.5f);     // tusks of plate
            for (int i = 0; i < 3; i++) f.k.Slab(new Vector3(s * 15f, 3f - i * 3f, 22f), Quaternion.Euler(0f, -s * 14f, s * 8f), new Vector3(1.4f, 0.9f, 9f), i == 0 ? eyeRed : f.dark);
        }
        return f;
    }

    Forge Gun()
    {
        var f = new Forge(15);
        f.Drum(Vector3.zero, Vector3.right, 4.6f, 9f, f.bone);
        f.Strut(Vector3.zero, new Vector3(0f, 0f, 14f), 3.6f, 3.2f, f.plate, 12);
        for (int i = 0; i < 4; i++) f.Strut(new Vector3(0f, 0f, 5f + i * 2.6f), new Vector3(0f, 0f, 6.3f + i * 2.6f), 4.3f, 4.3f, i % 2 == 0 ? f.dark : f.trim, 12);
        for (int i = 0; i < 3; i++)
        {
            Vector3 o = Quaternion.Euler(0f, 0f, i * 120f) * Vector3.up * 2.3f;
            f.Strut(o + Vector3.forward * 12f, o * 0.8f + Vector3.forward * 28f, 1.1f, 0.8f, f.dark, 8);
        }
        f.Strut(new Vector3(0f, 0f, 14f), new Vector3(0f, 0f, 21f), 1.3f, 0.9f, eyeRed, 8);
        return f;
    }

    Forge SideGun(float side)
    {
        var f = new Forge(17);
        f.Block(new Vector3(side * 3f, 0f, 0f), Quaternion.identity, new Vector3(9f, 8f, 12f), 0.85f, 5f, 0.6f);
        for (int s = -1; s <= 1; s += 2) f.Strut(new Vector3(side * 5f, s * 1.8f, 4f), new Vector3(side * 8f, s * 1.8f, 17f), 1f, 0.8f, f.dark, 8);
        f.k.Slab(new Vector3(side * 8f, 0f, 0f), Quaternion.identity, new Vector3(1.6f, 1f, 7f), eyeRed);
        return f;
    }

    // Limbs run up +Y from their upper joint; +Z is outward.
    Forge ThighMesh()
    {
        var f = new Forge(21);
        f.Drum(Vector3.zero, Vector3.right, 8f, 14f, f.trim);
        f.Block(new Vector3(0f, Thigh * 0.5f, 0f), Quaternion.identity, new Vector3(11f, Thigh - 6f, 13f), 0.8f, 7f, 0.9f);
        f.Block(new Vector3(0f, Thigh * 0.52f, 7f), Quaternion.Euler(-3f, 0f, 0f), new Vector3(13.4f, Thigh - 17f, 3.4f), 0.8f, 7f, 0.8f);
        f.k.Slab(new Vector3(0f, Thigh * 0.52f, 9.8f), Quaternion.Euler(-3f, 0f, 0f), new Vector3(2f, Thigh - 20f, 1.6f), f.trim, 0.8f);
        for (int s = -1; s <= 1; s += 2) // rams along the back
        {
            f.Strut(new Vector3(s * 4f, 5f, -8.6f), new Vector3(s * 4f, 27f, -8.6f), 2.2f, 2.2f, f.dark, 10);
            f.Strut(new Vector3(s * 4f, 26f, -8.6f), new Vector3(s * 4f, Thigh - 4f, -6.5f), 1.3f, 1.3f, f.bone, 8);
        }
        return f;
    }

    Forge ShinMesh()
    {
        var f = new Forge(23);
        f.Drum(Vector3.zero, Vector3.right, 8.6f, 16f, f.dark);
        f.Block(new Vector3(0f, 26f, 0f), Quaternion.identity, new Vector3(12f, 44f, 14f), 0.82f, 7f, 0.9f);
        f.Block(new Vector3(0f, 25f, 8f), Quaternion.Euler(3f, 0f, 0f), new Vector3(14.6f, 42f, 4f), 0.7f, 7f, 0.9f);    // greave
        f.Block(new Vector3(0f, -4f, 7.4f), Quaternion.Euler(-24f, 0f, 0f), new Vector3(13f, 15f, 4f), 0.6f, 6f, 0.8f);    // the knee's cowl
        f.k.Slab(new Vector3(0f, 25f, 11.2f), Quaternion.Euler(3f, 0f, 0f), new Vector3(2.4f, 38f, 1.8f), f.trim, 0.6f);
        f.plate = Color.Lerp(f.plate, new Color(0.33f, 0.27f, 0.2f, 1f), 0.55f); // below here it has been walking in it
        f.Block(new Vector3(0f, 64f, 0f), Quaternion.identity, new Vector3(9.4f, 36f, 11f), 0.78f, 6.5f, 0.8f);
        for (int i = 0; i < 4; i++) f.Strut(new Vector3(0f, 46f + i * 3f, 0f), new Vector3(0f, 47.6f + i * 3f, 0f), 7.6f - i * 0.3f, 7.6f - i * 0.3f, i % 2 == 0 ? f.dark : f.bone, 14);
        for (int s = -1; s <= 1; s += 2)
        {
            f.Strut(new Vector3(s * 7f, 10f, -5f), new Vector3(s * 6.4f, 50f, -5f), 1.8f, 1.8f, f.dark, 9);
            f.Strut(new Vector3(s * 6.4f, 48f, -5f), new Vector3(s * 4.6f, 80f, -4f), 1.1f, 1.1f, f.bone, 8);
        }
        f.Drum(new Vector3(0f, Shin, 0f), Vector3.right, 5.8f, 12f, f.bone);
        return f;
    }

    // Sole at y = 0: a pad with four splayed claws.
    Forge FootMesh()
    {
        var f = new Forge(25);
        f.plate = Color.Lerp(f.plate, new Color(0.36f, 0.29f, 0.21f, 1f), 0.6f);
        f.Strut(new Vector3(0f, -3f, 0f), new Vector3(0f, 3.4f, 0f), 11.5f, 9.6f, f.dark, 16);
        f.Strut(new Vector3(0f, 3f, 0f), new Vector3(0f, Ankle + 1f, 0f), 8.4f, 5f, f.plate, 14);
        for (int i = 0; i < 4; i++)
        {
            Quaternion q = Quaternion.Euler(0f, i < 3 ? (i - 1) * 48f : 180f, 0f);
            f.Block(q * new Vector3(0f, 2.2f, 11f), q * Quaternion.Euler(9f, 0f, 0f), new Vector3(8f, 6f, 15f), 0.8f, 5f, 0.6f);
            f.k.Slab(q * new Vector3(0f, 0.6f, 20f), q * Quaternion.Euler(72f, 0f, 0f), new Vector3(6f, 9f, 5f), f.bone, 0.35f);
            f.k.Slab(q * new Vector3(0f, 6f, 9f), q * Quaternion.Euler(9f, 0f, 0f), new Vector3(2f, 1.8f, 13f), f.trim, 0.8f);
        }
        return f;
    }
}
