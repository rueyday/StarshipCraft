using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// What lives under Vessa's snow: a quarter of a kilometre of plate that swims
// through the ground as if it were water. Left alone it goes round its country
// in great arches. Come close and it hunts by the sound of your engines: a wake
// runs along the surface toward you, a ring closes on the ground, and it comes
// up through the middle of it. Between times it stands up and spits ice.
//
// Only the head is steered. Everything behind follows the very path the head
// took (a trail of points), so nothing about the body can slide or tear.
// The glands along it melt its way: with three gone it can't dive, and its
// throat hangs open.
public class Leviathan : Colossus
{
    public override string Called => "THE HOLLOW TIDE";
    protected override string Kind => "ICE WYRM";
    static readonly string[] goals = { "Burst the glowing glands along its body", "It can't dive: fire into its open throat" };
    protected override string[] Goals => goals;
    protected override int Need(int stage) => stage == 0 ? 3 : 1;
    protected override float Room => 60f;
    protected override float Climb => 70f;
    protected override float Notice => 700f;

    public const int Segments = 30;
    const float Spacing = 8f, Gap = 2f, Tall = 98f;
    static readonly Color frost = KitMesh.Glow(new Color(0.05f, 0.5f, 0.75f, 1f)), pale = new Color(0.4f, 0.44f, 0.5f, 1f);

    Transform head, jawL, jawR, jawD;
    readonly Transform[] seg = new Transform[Segments];
    readonly Vector3[] pos = new Vector3[Segments + 1];      // canonical; 0 is the head
    readonly Quaternion[] rot = new Quaternion[Segments + 1];

    public override Vector3 Heart
    {
        get
        {
            Vector3 p = InWorld(at);
            p.y = Mathf.Max(p.y, World.Center.y + World.HeightAt(p) + 14f);
            return p;
        }
    }
    public float Radius(int i) => i == 0 ? 12f : i < 4 ? 9.5f + i * 0.6f : i < 16 ? 12.5f : Mathf.Lerp(12.5f, 2.6f, (i - 16f) / (Segments - 16f));
    public Vector3 Spot(int i) => pos[i];

    // ── The path it took ─────────────────────────────────────────────────────

    struct Mark { public Vector3 p, side; }
    readonly Mark[] trail = new Mark[(int)(Segments * Spacing / Gap) + 8];
    int newest;
    Vector3 dir = Vector3.forward, side = Vector3.right;

    Mark Back(int n) => trail[(newest - Mathf.Clamp(n, 0, trail.Length - 1) + trail.Length) % trail.Length];

    void Lay()
    {
        while ((at - Back(0).p).magnitude >= Gap)
        {
            Vector3 last = Back(0).p;
            newest = (newest + 1) % trail.Length;
            trail[newest] = new Mark { p = last + (at - last).normalized * Gap, side = side };
        }
    }

    // Forward at v, turning toward `goal` no faster than `turn` degrees a second.
    void Swim(Vector3 goal, float v, float turn, float dt)
    {
        Vector3 to = goal - at;
        if (to.sqrMagnitude > 1f) dir = Vector3.RotateTowards(dir, to.normalized, turn * Mathf.Deg2Rad * dt, 0f).normalized;
        side = Vector3.ProjectOnPlane(side, dir).normalized;
        // Back uppermost again, whenever it isn't going straight up or down.
        Vector3 level = Vector3.Cross(Vector3.up, dir);
        if (level.magnitude > 0.55f) side = Vector3.RotateTowards(side, level.normalized, 1.1f * dt, 0f);
        at += dir * v * dt;
        Lay();
    }

    void Pose()
    {
        float ahead = (at - Back(0).p).magnitude, now = Time.time;
        for (int i = 0; i <= Segments; i++)
        {
            float d = i * Spacing;
            if (d <= ahead) { pos[i] = at - dir * d; rot[i] = Quaternion.LookRotation(dir, Vector3.Cross(dir, side)); continue; }
            float n = (d - ahead) / Gap;
            int k = (int)n;
            Mark a = Back(k), b = Back(k + 1);
            pos[i] = Vector3.Lerp(a.p, b.p, n - k);
            Vector3 way = (Back(k - 1).p - Back(k + 2).p).normalized;
            if (way == Vector3.zero) way = dir;
            rot[i] = Quaternion.LookRotation(way, Vector3.Cross(way, a.side));
        }
        // Standing up, it sways.
        if (sway > 0.001f)
        {
            float foot = Ground(at.x, at.z);
            Vector3 face = Vector3.ProjectOnPlane(facing, Vector3.up).normalized, across = Vector3.Cross(Vector3.up, face);
            for (int i = 0; i <= Segments; i++)
            {
                float h = Mathf.Clamp01((pos[i].y - foot) / Tall);
                if (h <= 0f) break;
                pos[i] += (across * Mathf.Sin(now * 0.9f - i * 0.14f) * 13f + face * (h * 15f - 4f + 4f * Mathf.Sin(now * 1.3f - i * 0.2f))) * h * h * sway;
            }
            for (int i = 1; i <= Segments; i++)
            {
                Vector3 way = (pos[i - 1] - pos[Mathf.Min(i + 1, Segments)]).normalized;
                if (way != Vector3.zero) rot[i] = Quaternion.LookRotation(way, rot[i] * Vector3.up);
            }
            // The head looks at whoever it is after.
            rot[0] = Quaternion.Slerp(rot[0], Quaternion.LookRotation(facing, Vector3.up), sway);
        }
        Hang();
    }

    void Hang()
    {
        head.localPosition = Local(pos[0]);
        head.localRotation = rot[0];
        for (int i = 0; i < Segments; i++)
        {
            seg[i].localPosition = Local(pos[i + 1]);
            seg[i].localRotation = rot[i + 1];
        }
        float a = gape * 38f + Mathf.Sin(Time.time * 2.1f) * 2.5f;
        jawL.localRotation = Quaternion.Euler(0f, -a, 0f);
        jawR.localRotation = Quaternion.Euler(0f, a, 0f);
        jawD.localRotation = Quaternion.Euler(a * 0.9f, 0f, 0f);
    }

    // ── What it does ─────────────────────────────────────────────────────────

    enum Mode { Roam, Stalk, Warn, Rise, Over, Climb, Stand, Leave, Crawl, Dying }
    Mode mode = Mode.Roam;
    float modeT, road = 60f, sway, gape, spitT, apex, hurtT, rumbleT;
    int turn, spits;
    Vector3 mark, landing, facing = Vector3.forward;
    Transform hoop;

    void Go(Mode m) { mode = m; modeT = 0f; }

    // Also what the smoke test steps, with no game about.
    public void Roam(float dt)
    {
        // The road, a little ahead of its nose, rising and falling like a swell.
        for (int i = 0; i < 40; i++)
        {
            Vector2 d = World.Flat(Route.At(road) - new Vector2(at.x, at.z));
            if (d.magnitude > 48f) break;
            road += 3f;
        }
        Vector2 to = World.Flat(Route.At(road) - new Vector2(at.x, at.z));
        Vector3 goal = new Vector3(at.x + to.x, 0f, at.z + to.y);
        goal.y = Ground(goal.x, goal.z) + 6f + 44f * Mathf.Sin(road * Mathf.PI * 2f / 330f);
        Swim(goal, 34f, 62f, dt);
        Pose();
    }

    protected override void Move(float dt, GameManager gm)
    {
        modeT += dt;
        hurtT -= dt;
        if (Down) { Die(dt, gm); return; }
        Vector3 me = Canon(gm.Focus.position);
        bool stuck = Stage > 0;
        gape = Mathf.MoveTowards(gape, stuck || mode == Mode.Stand || mode == Mode.Rise ? 1f : 0.12f, dt * 1.6f);
        sway = Mathf.MoveTowards(sway, mode == Mode.Stand ? 1f : 0f, dt * 0.7f);
        facing = Vector3.RotateTowards(facing, (me - at).normalized, 1.2f * dt, 0f);
        if (mode != Mode.Warn && hoop != null && hoop.gameObject.activeSelf) hoop.gameObject.SetActive(false);

        float ground = Ground(at.x, at.z), pushed = Mathf.Clamp(gm.NpcSkill, 0.6f, 1.5f);
        if (!Fighting && mode != Mode.Roam && !stuck && (mode == Mode.Stalk || mode == Mode.Warn)) { road = Route.Nearest(new Vector2(at.x, at.z)); Go(Mode.Roam); }
        switch (mode)
        {
            case Mode.Roam:
                Roam(dt);
                if (Fighting) Go(Mode.Stalk);
                break;

            // Down, and after you: the wake shows where it is.
            case Mode.Stalk:
            {
                Vector3 want = Canon(Ahead(gm, 1.4f));
                Vector2 p = Clear(new Vector2(want.x, want.z), 50f);
                bool stand = turn % 2 == 1;
                if (stand) { Vector2 off = new Vector2(at.x, at.z) - p; p = Clear(p + (off.sqrMagnitude < 1f ? Vector2.up : off.normalized) * 170f, 50f); }
                Vector3 goal = new Vector3(p.x, Ground(p.x, p.y) - 70f, p.y);
                Swim(goal, 92f, 95f, dt);
                Pose();
                float off2 = new Vector2(goal.x - at.x, goal.z - at.z).magnitude;
                if (at.y < ground - 40f && off2 < 45f || modeT > 9f && at.y < ground - 25f)
                {
                    mark = new Vector3(p.x, Ground(p.x, p.y), p.y);
                    turn++;
                    Go(stand ? Mode.Climb : Mode.Warn);
                    if (!stand) SFX.Play(SFX.Id.BigBoom, InWorld(mark), 1f, 0.3f);
                }
                break;
            }

            // Turning about under the mark. Two seconds to not be there.
            case Mode.Warn:
            {
                float a = modeT * 2.6f;
                Swim(mark + new Vector3(Mathf.Cos(a) * 16f, -72f, Mathf.Sin(a) * 16f), 46f, 160f, dt);
                Pose();
                float whole = 2.1f / pushed, k = modeT / whole;
                Ringed(k);
                if (Random.value < dt * 26f) Blaze.Smoke(InWorld(mark) + new Vector3(Random.Range(-14f, 14f), 1f, Random.Range(-14f, 14f)), 2, 9f, 7f, 2f, 6f);
                Shake(gm, InWorld(mark), 0.35f, 300f);
                if (k < 1f) break;
                apex = Mathf.Clamp(me.y - mark.y + 34f, 105f, 175f);
                landing = Landing(mark);
                Burst(gm, mark, 1f);
                Go(Mode.Rise);
                break;
            }

            case Mode.Rise:
                Swim(mark + Vector3.up * (apex + 60f), 88f, 260f, dt);
                Pose();
                Ram(gm);
                if (at.y > mark.y + apex || modeT > 4.5f) Go(Mode.Over);
                break;

            // Over the top and in again, its whole length following.
            case Mode.Over:
                Swim(at.y > Ground(landing.x, landing.z) + 30f ? landing + Vector3.up * 10f : landing + (landing - mark).normalized * 60f + Vector3.down * 80f, 58f, 78f, dt);
                Pose();
                Ram(gm);
                if (at.y < ground - 34f || modeT > 8f)
                {
                    Burst(gm, new Vector3(at.x, ground, at.z), 0.7f);
                    if (stuck) Go(Mode.Climb); else Go(Mode.Stalk);
                    mark = new Vector3(at.x, ground, at.z);
                }
                break;

            // Straight up out of the ground, and there it stays a while.
            case Mode.Climb:
            {
                Vector3 top = new Vector3(mark.x, mark.y + Tall, mark.z);
                bool under = at.y < mark.y && (new Vector2(at.x, at.z) - new Vector2(mark.x, mark.z)).magnitude > 9f;
                float was = at.y;
                Swim(under ? mark + Vector3.down * 60f + (at.y > mark.y - 30f ? Vector3.down * 40f : Vector3.zero) : top + Vector3.up * 30f, under ? 60f : 52f, 170f, dt);
                Pose();
                if (was < mark.y && at.y >= mark.y) Burst(gm, mark, 0.8f);
                if (at.y >= top.y || modeT > 7f && at.y > mark.y + 50f) { spitT = 1.2f; spits = 0; Go(Mode.Stand); }
                else if (modeT > 9f) { mark = new Vector3(at.x, ground, at.z); modeT = 3f; }
                break;
            }

            case Mode.Stand:
                Pose();
                spitT -= dt;
                if (Fighting && spitT <= 0f && spits < 4) Breathe(gm, pushed);
                if (modeT > (stuck ? 16f : 13f)) { landing = Landing(at); Go(stuck ? Mode.Crawl : Mode.Leave); }
                break;

            case Mode.Leave:
                Swim(at.y > ground + 26f ? landing : at + dir * 20f + Vector3.down * 60f, 50f, 85f, dt);
                Pose();
                if (at.y < ground - 34f || modeT > 7f) { Burst(gm, new Vector3(at.x, ground, at.z), 0.6f); Go(Mode.Stalk); }
                break;

            // No glands, no melt: it drags itself along the top.
            case Mode.Crawl:
            {
                Vector3 to = Vector3.ProjectOnPlane(landing - at, Vector3.up).normalized;
                Vector3 on = at + (to == Vector3.zero ? dir : to) * 34f + Vector3.Cross(Vector3.up, to) * Mathf.Sin(modeT * 1.7f) * 17f;
                on.y = Ground(on.x, on.z) + 11f;
                Swim(on, 21f, 80f, dt);
                Pose();
                if (modeT > 7f || !ColossusRoute.Free(World, new Vector2(at.x + to.x * 40f, at.z + to.z * 40f), 40f, 999f)) { mark = new Vector3(at.x, ground, at.z); Go(Mode.Climb); }
                break;
            }
        }
        Snow(gm, dt);
    }

    // The nearest open ground to p: never up through a street or the line.
    Vector2 Clear(Vector2 p, float room)
    {
        for (int i = 0; i < 40; i++)
        {
            float a = i * 137.5f * Mathf.Deg2Rad, r = 46f * Mathf.Sqrt(i);
            Vector2 q = p + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r;
            if (ColossusRoute.Free(World, q, room, 999f)) return q;
        }
        return World.Flat(Route.At(Route.Nearest(p)) - p) + p;
    }

    Vector3 Landing(Vector3 from)
    {
        Vector3 on = Vector3.ProjectOnPlane(dir, Vector3.up).normalized;
        float first = on == Vector3.zero ? Random.Range(0f, 360f) : Mathf.Atan2(on.x, on.z) * Mathf.Rad2Deg;
        for (int i = 0; i < 12; i++)
        {
            Vector3 p = from + Quaternion.Euler(0f, first + (i + 1) / 2 * 30f * (i % 2 == 0 ? 1f : -1f), 0f) * Vector3.forward * 150f;
            if (!ColossusRoute.Free(World, new Vector2(p.x, p.z), 45f, 999f)) continue;
            p.y = Ground(p.x, p.z);
            return p;
        }
        from.y = Ground(from.x, from.z);
        return from + Vector3.forward * 30f;
    }

    void Ringed(float k)
    {
        if (hoop == null) hoop = Marking(true);
        hoop.gameObject.SetActive(true);
        hoop.localPosition = Local(mark) + Vector3.up * 3f;
        float r = Mathf.Lerp(62f, 24f, Mathf.Clamp01(k));
        hoop.localScale = new Vector3(r, r * 0.6f, r);
    }

    void Ram(GameManager gm)
    {
        if (hurtT > 0f) return;
        for (int i = 0; i < 4; i++)
            if (Hurt(gm, InWorld(pos[i]), 19f, 3)) { hurtT = 2.5f; return; }
    }

    // Coming up, or going in: the ground goes with it.
    void Burst(GameManager gm, Vector3 where, float size)
    {
        Vector3 p = InWorld(where);
        for (int i = 0; i < 3; i++) Blaze.Wave(p + Vector3.up * 2f, 20f + 14f * i * size, 15f * size, 15f * size, 2f);
        Blaze.Smoke(p + Vector3.up * 6f, 16, 22f * size, 26f * size, 2f, 24f * size, 0.6f);
        World.Fell(p, Vector3.up, 34f * size);
        World.Dig(p, 16f);
        SFX.Play(SFX.Id.BigBoom, p, 1f, 0.4f);
        Shake(gm, p, 2f * size, 700f);
    }

    // Three rings of ice at once, then bolts of it.
    void Breathe(GameManager gm, float pushed)
    {
        spits++;
        spitT = 2f / pushed;
        Vector3 mouth = head.TransformPoint(new Vector3(0f, -2f, 30f)), nose = gm.Focus.position;
        if (spits % 2 == 1)
            for (int i = -1; i <= 1; i++)
            {
                Vector3 to = Ahead(gm, 1.9f) + Vector3.Cross(Vector3.up, (nose - mouth).normalized) * i * 52f + Random.insideUnitSphere * 12f;
                to.y = Mathf.Max(to.y, World.Center.y + World.HeightAt(to) + 3f);
                Throw(mouth, to, 2.2f, 23f, 2, true);
            }
        else for (int i = 0; i < 4; i++) Spit(gm, mouth + head.forward * 8f, 105f, 5f, 3.4f); // clear of its own jaws
        Blaze.Smoke(mouth, 8, 9f, 14f, 2f, 1f);
        SFX.Play(SFX.Id.Boom, mouth, 1f, 0.45f);
    }

    // Snow thrown up wherever it goes through the surface, and over its back.
    void Snow(GameManager gm, float dt)
    {
        if ((Heart - gm.Focus.position).sqrMagnitude > 1900f * 1900f) return;
        rumbleT -= dt;
        bool moving = mode != Mode.Stand;
        for (int i = 0; i < Segments; i++)
        {
            float a = pos[i].y - Ground(pos[i].x, pos[i].z), b = pos[i + 1].y - Ground(pos[i + 1].x, pos[i + 1].z);
            if (a > 0f == b > 0f) continue;
            Vector3 p = InWorld(Vector3.Lerp(pos[i], pos[i + 1], Mathf.Abs(a) / (Mathf.Abs(a) + Mathf.Abs(b) + 0.01f)));
            if (moving && Random.value < dt * 16f) Blaze.Smoke(p + Random.insideUnitSphere * Radius(i) * 0.8f, 2, Radius(i) * 1.1f, 9f, 2f, 9f);
            if (moving && rumbleT <= 0f) { rumbleT = 1.1f; SFX.Play(SFX.Id.Rock, p, 1f, 0.35f); Shake(gm, p, 0.6f, 260f); }
        }
        // The wake over its head while it is down there.
        float under = Ground(at.x, at.z) - at.y;
        if (under > 8f && under < 110f && mode != Mode.Roam && Random.value < dt * 34f)
        {
            Vector3 p = InWorld(new Vector3(at.x, Ground(at.x, at.z) + 1f, at.z)) + Vector3.ProjectOnPlane(Random.insideUnitSphere, Vector3.up) * 8f;
            Blaze.Smoke(p, 2, 8f, 6f, 2f, 7f);
        }
    }

    // ── Coming apart ─────────────────────────────────────────────────────────

    protected override void OnPart(Part p, GameManager gm)
    {
        Burn.Light(p.transform.parent, Vector3.up * 8f, 5f, 45f);
        Blaze.Smoke(p.Middle, 12, 14f, 16f, 2f, 8f);
        if (Stage == 0) gm.AnnounceMsg("GLAND BURST");
    }

    protected override void OnStage(GameManager gm)
    {
        SFX.Ui(SFX.Id.BigBoom, 0.9f, 0.28f);
        foreach (var p in Parts) p.lit.enabled = p.stage == Stage;
        gm.CameraShake(1.4f);
        // Wherever it is, up it comes.
        if (mode == Mode.Stand) return;
        if (at.y < Ground(at.x, at.z) + 5f)
        {
            Vector2 p = Clear(new Vector2(at.x, at.z), 45f);
            mark = new Vector3(p.x, Ground(p.x, p.y), p.y);
            Go(Mode.Climb);
        }
    }

    // ── Its end ──────────────────────────────────────────────────────────────

    int bangs, root;
    bool rested;
    Vector3 axis;
    readonly Vector3[] from = new Vector3[Segments + 1];
    readonly Quaternion[] was = new Quaternion[Segments + 1];

    protected override void Fall(GameManager gm)
    {
        Go(Mode.Dying);
        bangs = 0;
        root = -1;
        mark = new Vector3(at.x, Ground(at.x, at.z), at.z);
        if (hoop != null) hoop.gameObject.SetActive(false);
    }

    // Up to its full height with the light going off inside it, a moment's
    // stillness, and then all of it comes down like a tower.
    void Die(float dt, GameManager gm)
    {
        const float Fuse = 4.2f, Fell = 2.6f;
        if (rested) return;
        if (downT < Fuse)
        {
            gape = Mathf.MoveTowards(gape, 1.5f, dt);
            if (at.y < mark.y + Tall) Swim(new Vector3(mark.x, mark.y + Tall + 60f, mark.z), 48f, 150f, dt);
            sway = Mathf.MoveTowards(sway, 1f, dt);
            Pose();
            while (bangs < 16 && downT > bangs * Fuse / 16f)
            {
                int i = bangs % 12;
                Vector3 p = InWorld(pos[i]) + Random.insideUnitSphere * Radius(i);
                Blaze.Fireball(p, 12f + bangs);
                FX.Flash(p, new Color(0.4f, 0.85f, 1f), 8f, 0.4f);
                SFX.Play(SFX.Id.Boom, p, 1f, 0.6f);
                Shake(gm, p, 0.5f, 600f);
                bangs++;
            }
            return;
        }
        if (root < 0)
        {
            Vector3 mouth = head.position;
            for (int i = 0; i < 7; i++) Blaze.Fireball(mouth + Random.insideUnitSphere * 16f, 34f);
            Blaze.Sparks(mouth, 60, 70f);
            FX.Flash(mouth, new Color(0.5f, 0.85f, 1f), 14f, 1.2f);
            SFX.Ui(SFX.Id.BigBoom, 1f, 0.35f);
            for (root = 0; root < Segments && pos[root].y > Ground(pos[root].x, pos[root].z) + 6f; root++) { }
            for (int i = 0; i <= Segments; i++) { from[i] = pos[i]; was[i] = rot[i]; }
            Vector3 way = Landing(pos[root]) - pos[root];
            axis = Vector3.Cross(Vector3.up, Vector3.ProjectOnPlane(way, Vector3.up).normalized);
        }
        float k = Mathf.Clamp01((downT - Fuse) / Fell), angle = 90f * k * k;
        for (int i = 0; i < root; i++)
        {
            // The top lags the bottom a little, as a chain does.
            Quaternion q = Quaternion.AngleAxis(Mathf.Max(0f, angle - (1f - k) * (root - i) * 0.9f), axis);
            Vector3 p = from[root] + q * (from[i] - from[root]);
            p.y = Mathf.Max(p.y, Ground(p.x, p.z) + Radius(i) * 0.62f);
            pos[i] = p;
            rot[i] = q * was[i];
        }
        at = new Vector3(pos[0].x, pos[0].y, pos[0].z);
        Settle(gm.Focus.position);
        Hang();
        if (k < 1f) return;
        rested = true;
        for (int i = 0; i <= root; i += 2)
        {
            Vector3 p = InWorld(new Vector3(pos[i].x, Ground(pos[i].x, pos[i].z) + 1f, pos[i].z));
            Blaze.Wave(p, 17f, 17f, 15f, 2f);
            World.Fell(p, Vector3.down, 17f);
            if (i % 6 == 0) Burn.Light(i == 0 ? head : seg[i - 1], Vector3.up * 8f, 6f, 200f);
        }
        SFX.Ui(SFX.Id.BigBoom, 1f, 0.3f);
        Shake(gm, InWorld(pos[root / 2]), 3f, 1300f);
        foreach (var p in Parts) p.lit.enabled = false;
    }

    // ── Building it ──────────────────────────────────────────────────────────

    protected override IEnumerator Assemble()
    {
        head = Bone("Head", transform, Skull());
        Solid(head, new Vector3(0f, 1f, 8f), new Vector3(20f, 18f, 40f));
        yield return null;
        jawL = Bone("Jaw", head, Jaw(-1f));
        jawL.localPosition = new Vector3(-9f, -2f, 4f);
        jawR = Bone("Jaw", head, Jaw(1f));
        jawR.localPosition = new Vector3(9f, -2f, 4f);
        jawD = Bone("Jaw", head, Jaw(0f));
        jawD.localPosition = new Vector3(0f, -8f, 4f);
        yield return null;

        var ring = new Mesh[4];
        for (int i = 0; i < ring.Length; i++) { ring[i] = Keep(Plates(i).Mesh("Ring")); yield return null; }
        for (int i = 0; i < Segments; i++)
        {
            seg[i] = Wear(Bone("Ring", transform, null), ring[i % ring.Length]);
            float r = Radius(i + 1);
            seg[i].localScale = new Vector3(r / 10f, r / 10f, Mathf.Lerp(1f, r / 10f, 0.35f));
            Solid(seg[i], Vector3.zero, new Vector3(17f, 17f, 9f));
        }
        yield return null;
        for (int i = 0; i < 5; i++)
        {
            // A sac bulging out of each flank, caged; hit it from either side.
            var g = new Forge(40 + i);
            for (int s = -1; s <= 1; s += 2)
            {
                g.k.Blob(new Vector3(s * 10.4f, 2.5f, 0f), new Vector3(4.6f, 6f, 5.6f), Quaternion.identity, frost, 12, 8);
                for (int c = -1; c <= 1; c++) g.Beam(new Vector3(s * 9f, 9.5f, c * 3.4f), new Vector3(s * 15.6f, 2.5f, c * 3.7f), 0.9f, 0.9f, g.dark);
                for (int c = -1; c <= 1; c++) g.Beam(new Vector3(s * 15.6f, 2.5f, c * 3.7f), new Vector3(s * 9.4f, -4.5f, c * 3.4f), 0.9f, 0.9f, g.dark);
            }
            Weak("Gland", seg[2 + i * 3], Vector3.zero, Quaternion.identity, 0, 21f, 24f, g).GetComponent<BoxCollider>().size = new Vector3(32f, 14f, 11f);
        }
        var h = new Forge(50);
        h.k.Blob(new Vector3(0f, 0f, 0f), new Vector3(7.5f, 7f, 7f), Quaternion.identity, KitMesh.Glow(new Color(0.12f, 0.6f, 0.85f, 1f)), 14, 9);
        Weak("Throat", head, new Vector3(0f, -3f, 16f), Quaternion.identity, 1, 90f, 18f, h).GetComponent<BoxCollider>().size = new Vector3(19f, 19f, 30f);
        Parts[5].lit.enabled = false; // shut away until the glands are gone
        yield return null;

        for (int s = -1; s <= 1; s += 2) Shine(head, new Vector3(s * 14f, 7f, 14f), new Color(0.35f, 0.85f, 1f, 1f), 14f);
        yield return null;

        // Laid out along the start of its road, under the ground.
        Vector2 p = Route.At(road), f = Route.Heading(road);
        dir = new Vector3(f.x, 0f, f.y);
        side = Vector3.Cross(Vector3.up, dir);
        at = new Vector3(p.x, Ground(p.x, p.y) - 30f, p.y);
        for (int i = 0; i < trail.Length; i++) trail[(trail.Length - i) % trail.Length] = new Mark { p = at - dir * Gap * i, side = side };
        newest = 0;
        Pose();
    }

    static Forge Pen(int seed) => new Forge(seed) { plate = new Color(0.17f, 0.2f, 0.25f, 1f), dark = new Color(0.05f, 0.06f, 0.08f, 1f), trim = new Color(0.32f, 0.38f, 0.45f, 1f), bone = pale };

    // One ring of its armour, radius 10: eight overlapping plates flared to the
    // rear, a blade on the back, hooks down the sides, light in the seams.
    Forge Plates(int kind)
    {
        var f = Pen(30 + kind);
        f.k.Tube(new Vector3(0f, 0f, -5f), new Vector3(0f, 0f, 5f), 8.6f, 8.2f, f.dark, 12);
        f.k.Tube(new Vector3(0f, 0f, 4.2f), new Vector3(0f, 0f, 5.4f), 8.75f, 8.75f, KitMesh.Glow(new Color(0.03f, 0.3f, 0.45f, 1f), 0.8f), 12);
        for (int i = 0; i < 8; i++)
        {
            float a = i * 45f + 22.5f;
            Quaternion q = Quaternion.Euler(0f, 0f, a);
            bool belly = a > 135f && a < 225f;
            Color c = belly ? new Color(0.36f, 0.34f, 0.36f, 1f) : Color.Lerp(f.plate, f.trim, f.Next(0f, 0.45f));
            // Outer plate, then a second course on top, then its worn pale rim.
            f.k.Slab(q * new Vector3(0f, 9.3f, -0.8f), q * Quaternion.Euler(-9f, 0f, 0f), new Vector3(7.7f, 1.7f, 11.6f), c, 0.94f);
            if (belly) { for (int s = -1; s <= 1; s++) f.k.Slab(q * new Vector3(0f, 10.2f, s * 3f), q * Quaternion.Euler(-9f, 0f, 0f), new Vector3(6.4f, 1f, 1.8f), f.dark, 0.9f); continue; }
            f.k.Slab(q * new Vector3(f.Next(-0.6f, 0.6f), 10.6f, -1.8f), q * Quaternion.Euler(-13f, 0f, 0f), new Vector3(5.4f, 1.3f, 8f), Color.Lerp(c, f.dark, 0.3f), 0.85f);
            f.k.Slab(q * new Vector3(0f, 10.9f, -6.6f), q * Quaternion.Euler(-14f, 0f, 0f), new Vector3(6.4f, 1f, 1.7f), pale, 0.8f);
        }
        // Down its back: a blade swept to the rear, every ring a different height.
        float tall = 6f + kind * 1.9f;
        f.k.Slab(new Vector3(0f, 10f + tall * 0.5f, -2.5f - tall * 0.24f), Quaternion.Euler(-30f, 0f, 0f), new Vector3(2f, tall + 2f, 7f), f.dark, 0.3f);
        f.k.Slab(new Vector3(0f, 10f + tall * 0.55f, -5.4f - tall * 0.3f), Quaternion.Euler(-30f, 0f, 0f), new Vector3(1.2f, tall + 1f, 1.6f), pale, 0.3f);
        for (int s = -1; s <= 1; s += 2)
        {
            f.k.Slab(new Vector3(s * 6.6f, 11f, -4f), Quaternion.Euler(-42f, 0f, -s * 34f), new Vector3(1.5f, 7f, 3.4f), f.dark, 0.2f);
            // Hooks low on the flanks: what it pulls itself along with.
            f.k.Slab(new Vector3(s * 11.2f, -4.6f, -1.6f), Quaternion.Euler(-24f, 0f, -s * 118f), new Vector3(2f, 6.5f + kind, 3f), pale, 0.15f);
        }
        return f;
    }

    // Wedge-skulled, crowned with swept horns, four slits each side for eyes.
    Forge Skull()
    {
        var f = Pen(35);
        f.k.Tube(new Vector3(0f, 0f, -9f), new Vector3(0f, 0f, 4f), 9f, 9.5f, f.dark, 12);
        f.Hull(new[] { new Forge.Rib(-7f, 3f, 10.5f, 9f), new Forge.Rib(4f, 5f, 12.5f, 7.5f), new Forge.Rib(17f, 4.6f, 10f, 5.4f), new Forge.Rib(30f, 2.6f, 5.6f, 3.6f), new Forge.Rib(38f, 0.4f, 2f, 1.6f) }, 4.4f, 0.8f);
        f.k.Slab(new Vector3(0f, 12.4f, 5f), Quaternion.Euler(8f, 0f, 0f), new Vector3(4.4f, 4f, 30f), f.dark, 0.4f);
        for (int i = 0; i < 4; i++) f.k.Slab(new Vector3(0f, 15f - i * 0.9f, -4f + i * 7f), Quaternion.Euler(-38f, 0f, 0f), new Vector3(1.4f, 7.5f - i * 1.3f, 3.4f), pale, 0.2f);
        for (int s = -1; s <= 1; s += 2)
        {
            // Brow ridge, and the crown: three horns a side, longest on top.
            f.k.Slab(new Vector3(s * 9.8f, 9.8f, 9f), Quaternion.Euler(9f, -s * 13f, -s * 24f), new Vector3(4.4f, 2.4f, 22f), f.plate, 0.7f);
            for (int i = 0; i < 3; i++)
            {
                Vector3 a = new Vector3(s * (6f + i * 3.2f), 10.5f - i * 4.6f, -5f), b = a + new Vector3(s * (3f + i * 3.4f), 6f - i * 3.2f, -13f + i * 1.5f), c = b + new Vector3(s * (0.6f + i * 0.8f), 5.4f - i * 1.6f, -13f + i * 3f);
                f.Beam(a, b, 4f - i * 0.6f, 4.4f - i * 0.6f, f.dark, 0.75f);
                f.Beam(b, c, 3f - i * 0.5f, 3.3f - i * 0.5f, pale, 0.1f);
            }
            for (int i = 0; i < 4; i++) f.k.Slab(new Vector3(s * (12.7f - i * 1.1f), 6.6f - i * 0.5f, 6f + i * 4.4f), Quaternion.Euler(8f, -s * 12f, -s * 14f), new Vector3(2.4f, 1.2f, 3f), frost);
            for (int i = 0; i < 6; i++) // teeth along the upper lip
                f.k.Slab(new Vector3(s * (9.6f - i * 1.25f), -2.6f + i * 0.35f, 10f + i * 4.4f), Quaternion.Euler(180f + 10f, 0f, s * 8f), new Vector3(1.5f, 6.5f - i * 0.4f, 1.7f), pale, 0.08f);
        }
        return f;
    }

    // side -1, 1: the two that close from the flanks; 0: the one below.
    Forge Jaw(float s)
    {
        var f = Pen(37 + (int)s);
        if (s == 0f)
        {
            f.Block(new Vector3(0f, -1.5f, 12f), Quaternion.Euler(3f, 0f, 0f), new Vector3(12f, 4.4f, 26f), 0.86f, 4.4f, 0.7f);
            f.k.Slab(new Vector3(0f, -3.4f, 27f), Quaternion.Euler(62f, 0f, 0f), new Vector3(8f, 11f, 4f), f.trim, 0.25f);
            for (int t = -1; t <= 1; t += 2) for (int i = 0; i < 5; i++) f.k.Slab(new Vector3(t * (5f - i * 0.5f), 2.8f, 6f + i * 5f), Quaternion.Euler(-10f, 0f, -t * 8f), new Vector3(1.4f, 5.6f, 1.6f), pale, 0.08f);
            return f;
        }
        // A hooked blade in two lengths, toothed along the inside.
        f.Beam(Vector3.zero, new Vector3(s * 4.6f, -1f, 15f), 7f, 4f, f.plate, 0.85f);
        f.Beam(new Vector3(s * 4.6f, -1f, 14f), new Vector3(-s * 1.6f, -2f, 33f), 5.6f, 3.2f, f.trim, 0.3f);
        f.Beam(new Vector3(s * 5.8f, 1.6f, 3f), new Vector3(s * 6.4f, 0.8f, 16f), 1.4f, 2.4f, f.dark, 0.6f);
        for (int i = 0; i < 5; i++) f.k.Slab(new Vector3(s * (2.6f - i * 0.7f), -1.4f, 9f + i * 4.6f), Quaternion.Euler(0f, 0f, s * 90f) * Quaternion.Euler(14f, 0f, 0f), new Vector3(1.4f, 5.4f, 1.6f), pale, 0.08f);
        return f;
    }
}
