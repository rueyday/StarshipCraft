using System.Collections.Generic;
using UnityEngine;

// A guided missile: faster than you cruise, but it can only turn so tightly, so
// a hard turn across its nose late on makes it miss. Flares pull it away for
// certain unless it is already on top of you. Moved by hand like Salvage (no
// rigidbody); a ray along each step finds what it hits.
public class Missile : MonoBehaviour
{
    public static readonly List<Missile> Live = new List<Missile>();

    public const float TooLate = 22f;      // closer than this a flare is no use
    const float LureRange = 420f, Fuse = 5f, Splash = 9f;

    public Ship Target { get; private set; }
    public Faction Side { get; private set; }
    public bool Ghost;                     // a friend launched it, or an NPC of theirs: see Burst
    public bool Lured => lure != null || blind;
    Flare lure;
    bool blind;                            // lost it: flies straight until it burns out
    int mk;
    float speed, turn, left, puff;
    Vector3 carried;                       // the launcher's own motion, fading
    Ship owner;

    // By mark: metres a second, degrees a second, hits it deals.
    public static float SpeedOf(int mk) => mk >= 3 ? 175f : mk == 2 ? 160f : 145f;
    public static float TurnOf(int mk) => mk >= 3 ? 24f : mk == 2 ? 23f : 22f;
    public static int DamageOf(int mk) => mk >= 3 ? 8 : mk == 2 ? 6 : 4;
    public static Grade GradeOf(int mk) => mk >= 3 ? Grade.Giant : mk == 2 ? Grade.Heavy : Grade.Solid;

    static Mesh body;
    static Material skin;

    static Mesh Body()
    {
        if (body != null) return body;
        var k = new KitMesh(4f);
        var fwd = Quaternion.Euler(90f, 0f, 0f);
        Color white = new Color(0.82f, 0.83f, 0.86f, 1f), dark = new Color(0.1f, 0.1f, 0.12f, 1f), red = KitMesh.Glow(new Color(1f, 0.3f, 0.12f));
        k.Loft(Vector3.zero, fwd, new[] { Vector3.up * -0.9f, Vector3.up * 0.55f, Vector3.up * 0.85f, Vector3.up * 1.15f },
               new[] { Vector2.one * 0.16f, Vector2.one * 0.16f, Vector2.one * 0.11f, Vector2.one * 0.01f }, 10, white);
        k.Loft(Vector3.zero, fwd, new[] { Vector3.up * 0.42f, Vector3.up * 0.52f }, new[] { Vector2.one * 0.17f, Vector2.one * 0.17f }, 10, red);
        k.Loft(Vector3.zero, fwd, new[] { Vector3.up * -1.02f, Vector3.up * -0.9f }, new[] { Vector2.one * 0.13f, Vector2.one * 0.15f }, 10, dark);
        for (int i = 0; i < 4; i++)
        {
            var q = Quaternion.Euler(0f, 0f, 45f + i * 90f);
            k.Slab(q * new Vector3(0f, 0.3f, -0.72f), q, new Vector3(0.03f, 0.34f, 0.36f), dark, 0.7f);
        }
        return body = k.Build("Missile");
    }

    public static Missile Launch(Vector3 at, Vector3 nose, Vector3 carried, int mk, Faction side, Ship target, Ship owner)
    {
        var go = new GameObject("Missile");
        go.transform.SetPositionAndRotation(at, Quaternion.LookRotation(nose));
        go.AddComponent<MeshFilter>().sharedMesh = Body();
        if (skin == null) skin = new Material(Shader.Find("StarshipCraft/World")) { mainTexture = Texture2D.whiteTexture };
        go.AddComponent<MeshRenderer>().sharedMaterial = SurfaceWorld.Plain != null ? SurfaceWorld.Plain : skin;
        var m = go.AddComponent<Missile>();
        m.mk = mk;
        m.Side = side;
        m.Target = target;
        m.blind = target == null;
        m.owner = owner;
        m.carried = carried;
        m.left = Fuse + mk;
        m.speed = SpeedOf(mk) * 0.45f;
        m.turn = TurnOf(mk);
        var burn = FX.EngineFlame(go.transform, Vector3.back * 1.1f, new Color(1f, 0.7f, 0.35f)).emission;
        burn.rateOverTime = 70f;
        FX.Burning(go.transform, Vector3.back * 1.2f, new Color(1f, 0.6f, 0.25f), 2.2f);
        Live.Add(m);
        return m;
    }

    public static void DespawnAll()
    {
        for (int i = Live.Count - 1; i >= 0; i--) if (Live[i] != null) Destroy(Live[i].gameObject);
        Live.Clear();
        Flare.DespawnAll();
    }

    void OnDestroy() { Live.Remove(this); }

    // The ship's tools: a web spoils its seeker, a laser sets it off, a pulse sends it back.
    public void Tangle() { blind = true; speed *= 0.4f; }
    public void Pop() { Burst(transform.position, null); }

    public void Turn(Ship at)
    {
        Side = Faction.Player;
        Target = at;
        lure = null;
        blind = at == null;
        owner = null;
        carried = Vector3.zero;
        left = Fuse + mk;
        transform.rotation = Quaternion.LookRotation(at != null ? at.transform.position - transform.position : -transform.forward);
    }

    public void Shift(Vector3 by) { transform.position += by; }

    // Everything after this ship that can still be fooled follows a flare.
    public static int Lure(Ship from, List<Flare> flares)
    {
        int n = 0;
        foreach (var m in Live)
        {
            if (m == null || m.Target != from || m.Lured || flares.Count == 0) continue;
            float d = (m.transform.position - from.transform.position).magnitude;
            if (d < TooLate || d > LureRange) continue;
            m.lure = flares[n % flares.Count];
            n++;
        }
        return n;
    }

    // The closest one still coming for this ship.
    public static Missile After(Ship ship, out float distance)
    {
        Missile best = null;
        distance = float.MaxValue;
        foreach (var m in Live)
        {
            if (m == null || m.Target != ship || m.Lured) continue;
            float d = (m.transform.position - ship.transform.position).magnitude;
            if (d < distance) { distance = d; best = m; }
        }
        return best;
    }

    // One frame of guidance, on its own so it can be checked without a scene.
    public static Vector3 Guide(Vector3 nose, Vector3 to, Vector3 targetVel, float speed, float degrees)
    {
        float t;
        if (Targeting.Lead(to, targetVel, speed, out t)) to += targetVel * Mathf.Min(t, 1.2f);
        return Vector3.RotateTowards(nose, to.normalized, degrees * Mathf.Deg2Rad, 0f).normalized;
    }

    void Update()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f) return;
        left -= dt;
        speed = Mathf.MoveTowards(speed, SpeedOf(mk), dt * 190f);
        carried *= Mathf.Exp(-dt * 1.5f);
        Vector3 me = transform.position, nose = transform.forward;

        if (lure != null)
        {
            Vector3 to = lure.transform.position - me;
            if (to.magnitude < 7f) { Burst(me, null); return; }
            nose = Guide(nose, to, Vector3.zero, speed, turn * 2f * dt);
        }
        else if (Target != null && Target.Body != null && !blind)
        {
            Vector3 to = Target.transform.position - me;
            // Past it, or turned inside: it has lost you and doesn't come round.
            if (left < Fuse + mk - 0.8f && Vector3.Dot(nose, to.normalized) < 0.1f) blind = true;
            else nose = Guide(nose, to, Targeting.Moving(Target), speed, turn * dt);
        }
        else blind = true;

        transform.rotation = Quaternion.LookRotation(nose);
        Vector3 step = (nose * speed + carried) * dt;
        RaycastHit hit;
        if (Physics.SphereCast(me, 0.35f, step.normalized, out hit, step.magnitude, 1, QueryTriggerInteraction.Ignore) && !(owner != null && hit.rigidbody == owner.Body))
        {
            transform.position = hit.point;
            Burst(hit.point, hit.collider);
            return;
        }
        transform.position = me + step;
        if (Side == Faction.Enemy && Ship.Sheltered(me, me + step, DamageOf(mk))) { Burst(transform.position, null); return; }
        // Near enough counts.
        if (!Lured && Target != null && (Target.transform.position - transform.position).magnitude < 2.6f) { Burst(transform.position, null); return; }

        puff -= dt;
        if (puff <= 0f) { puff = 0.045f; Blaze.Smoke(me - nose * 1.2f, 1, 1.5f, 0.6f, 0.8f, 0.2f, 0.15f); }
        if (left <= 0f) Burst(transform.position, null);
    }

    void Burst(Vector3 at, Collider hit)
    {
        var gm = GameManager.Instance;
        Vector3 way = transform.forward;
        Blaze.Fireball(at, 3.5f + mk);
        FX.Flash(at, new Color(1f, 0.7f, 0.35f), 6f, 0.35f);
        SFX.Play(SFX.Id.Boom, at, 1f, 1.1f);

        // Splash: every hull close enough on the other side, less the further off.
        if (gm != null)
        {
            for (int i = gm.Ships.Count - 1; i >= 0; i--)
            {
                var s = gm.Ships[i];
                if (s == null || s.faction == Side || s.Body == null || Side != Faction.Enemy && s.faction != Faction.Enemy) continue;
                // Each pilot judges missiles at their own hull, so a dodge that worked on
                // their screen worked. NPCs are judged where the missile was launched.
                if (s != gm.PlayerShip && (Ghost || s.Remote && s.faction != Faction.Enemy)) continue;
                bool direct = hit != null && hit.GetComponentInParent<Ship>() == s;
                float d = (s.transform.position - at).magnitude - s.HullSize.magnitude * 0.35f;
                if (!direct && d > Splash) continue;
                int hits = direct ? DamageOf(mk) : Mathf.Max(1, Mathf.RoundToInt(DamageOf(mk) * (1f - Mathf.Clamp01(d / Splash)) * 0.7f));
                if (s == gm.PlayerShip) { gm.OnPlayerDamaged(-way); gm.CameraShake(0.9f); }
                else if (Side == Faction.Player) { gm.OnPlayerHitConfirm(); s.PlayerHitTime = Time.time; }
                // Two at a time, spread over the hull, so it tears pieces off rather than overkilling one.
                for (; hits > 0 && s != null && s.Body != null; hits -= 2) s.TakeHit(at + Random.insideUnitSphere * 1.6f, Mathf.Min(2, hits));
            }
            bool beast = Colossus.Struck(hit, at, Side, DamageOf(mk) * 4f, Ghost);
            Warship.Struck(hit, at, Side, DamageOf(mk) * 4f, Ghost);
            var rock = hit != null ? hit.GetComponentInParent<Asteroid>() : null;
            if (rock != null && !Ghost) rock.Hit(Side == Faction.Player);
            if (!beast && Side == Faction.Player && gm.Surface != null && hit != null && hit.GetComponentInParent<Ship>() == null)
            {
                var wall = hit.GetComponent<Breakage.Wall>();
                if (wall == null) gm.Surface.Blast(at, way, Campaign.Digging && mk < 2 ? Grade.Heavy : GradeOf(mk));
                else if (wall.owner.Hit(wall.part, at, way, Campaign.Breaching ? Grade.Giant : GradeOf(mk), DamageOf(mk) * 2)) gm.CameraShake(0.5f);
            }
        }
        Destroy(gameObject);
    }
}

// Burning bait, thrown out behind and below in a fan of six.
public class Flare : MonoBehaviour
{
    static readonly List<Flare> live = new List<Flare>();
    static Material mat;
    Vector3 vel;
    float age, puff;

    public static List<Flare> Fan(Transform from, Vector3 carried)
    {
        var fan = new List<Flare>();
        if (mat == null) mat = FX.Standard(Color.white, new Color(1f, 0.85f, 0.55f) * 4f, 0f, 0.5f);
        for (int i = 0; i < 6; i++)
        {
            var go = new GameObject("Flare");
            go.transform.position = from.position - from.forward * 2.5f - from.up;
            go.transform.localScale = Vector3.one * 0.35f;
            go.AddComponent<MeshFilter>().sharedMesh = MeshFactory.CreateSphereMesh();
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            FX.Burning(go.transform, Vector3.zero, new Color(1f, 0.75f, 0.35f), 3.4f);
            var f = go.AddComponent<Flare>();
            float side = (i - 2.5f) / 2.5f;
            f.vel = carried * 0.55f + from.right * side * 26f - from.up * (16f - 8f * Mathf.Abs(side)) - from.forward * 14f;
            live.Add(f);
            fan.Add(f);
        }
        return fan;
    }

    public static void DespawnAll()
    {
        for (int i = live.Count - 1; i >= 0; i--) if (live[i] != null) Destroy(live[i].gameObject);
        live.Clear();
    }

    public static void ShiftAll(Vector3 by) { foreach (var f in live) if (f != null) f.transform.position += by; }

    void OnDestroy() { live.Remove(this); }

    void Update()
    {
        float dt = Time.deltaTime;
        age += dt;
        vel = vel * Mathf.Exp(-dt * 0.9f) + GravityField.Sample(transform.position) * dt * 0.5f;
        transform.position += vel * dt;
        transform.localScale = Vector3.one * (0.3f + 0.12f * Mathf.Sin(age * 47f)) * Mathf.Clamp01((3.4f - age) * 2f);
        puff -= dt;
        if (puff <= 0f && age < 2.8f) { puff = 0.07f; Blaze.Smoke(transform.position, 1, 1.1f, 0.4f, 0.9f, 0.4f, 0.1f); Blaze.Sparks(transform.position, 1, 3f); }
        if (age > 3.4f) Destroy(gameObject);
    }
}
