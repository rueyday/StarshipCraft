using System.Collections.Generic;
using UnityEngine;

// A web, from the launcher to its end. It flies; it wraps the first raider or
// loose rock it meets, or hangs where it stops and waits for a raider to blunder
// in. Anything wrapped can hardly fly, two wrapped things near each other are
// hauled together, a missile that meets a web is a dud, and a laser sets one alight.
public class Net : MonoBehaviour
{
    public static readonly List<Net> Live = new List<Net>();
    enum Phase { Flying, Hanging, Wrapped }

    public static float HoldOf(int mk) => mk >= 3 ? 8f : mk == 2 ? 6f : 4f;    // seconds it holds a ship
    public static float SpanOf(int mk) => mk >= 3 ? 17f : mk == 2 ? 13f : 9f;  // reach of one left hanging
    const float Speed = 130f, Flight = 1.5f, Hangs = 14f, PairReach = 90f, PairPull = 26f;
    const int MostHanging = 6;

    public bool Ghost; // a friend's: seen here, but it does its work over there
    Phase phase;
    int mk;
    float left, tick, alight, size;
    Vector3 vel;
    Ship owner;
    Ship ship;       // what it is round
    Rigidbody body;

    static Mesh disc, cage;
    static Material thread, fire;

    public static Net Throw(Vector3 at, Vector3 way, Vector3 carried, int mk, Ship owner)
    {
        if (thread == null) thread = FX.Standard(new Color(0.75f, 0.9f, 0.72f), Gear.Tint(Gear.Kind.Web) * 0.8f, 0f, 0.4f);
        var go = new GameObject("Net");
        go.transform.SetPositionAndRotation(at, Quaternion.LookRotation(way));
        go.transform.localScale = Vector3.one * 0.4f;
        go.AddComponent<MeshFilter>().sharedMesh = disc != null ? disc : disc = Weave(false);
        go.AddComponent<MeshRenderer>().sharedMaterial = thread;
        var n = go.AddComponent<Net>();
        n.mk = mk;
        n.vel = way * Speed + carried;
        n.left = Flight;
        n.owner = owner;
        Live.Add(n);
        return n;
    }

    public static void DespawnAll()
    {
        for (int i = Live.Count - 1; i >= 0; i--) if (Live[i] != null) Destroy(Live[i].gameObject);
        Live.Clear();
    }

    // The looping surface moved everything back one lap; a wrapped one rides its catch.
    public static void ShiftAll(Vector3 by)
    {
        foreach (var n in Live) if (n != null && n.phase != Phase.Wrapped) n.transform.position += by;
    }

    void OnDestroy() { Live.Remove(this); }

    void Update()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f) return;
        left -= dt;
        if (phase == Phase.Flying) Fly(dt);
        else if (phase == Phase.Hanging) Hang(dt);
        else Hold(dt);
    }

    void Fly(float dt)
    {
        transform.localScale = Vector3.one * Mathf.Lerp(3.2f, 0.4f, left / Flight);
        transform.Rotate(0f, 0f, 200f * dt, Space.Self);
        if (Dud(6f)) { Destroy(gameObject); return; }
        Vector3 step = vel * dt;
        RaycastHit hit;
        if (Physics.SphereCast(transform.position, 1.3f, step.normalized, out hit, step.magnitude, 1, QueryTriggerInteraction.Ignore) && !(owner != null && hit.rigidbody == owner.Body))
        {
            var rb = hit.collider.attachedRigidbody;
            var s = rb != null ? rb.GetComponent<Ship>() : null;
            if (s == null || s.faction == Faction.Enemy) // a friend: it goes by
            {
                transform.position = hit.point;
                if (s != null || rb != null && !rb.isKinematic && rb.GetComponent<Asteroid>() != null) Wrap(rb, s);
                else Spread();
                return;
            }
        }
        transform.position += step;
        if (left <= 0f) Spread();
    }

    void Spread()
    {
        phase = Phase.Hanging;
        left = Hangs;
        size = SpanOf(mk);
        SFX.Play(SFX.Id.Web, transform.position, 0.6f, 0.8f);
        int hung = 0; // the oldest goes when there are too many
        for (int i = Live.Count - 1; i >= 0; i--)
            if (Live[i].phase == Phase.Hanging && !Live[i].Ghost && ++hung > MostHanging) { Live[i].left = 0f; break; }
    }

    void Hang(float dt)
    {
        float open = Mathf.Min(size, transform.localScale.x + size * 3f * dt);
        transform.localScale = Vector3.one * open * Mathf.Clamp01(left);
        if (left <= 0f) { Destroy(gameObject); return; }
        tick -= dt;
        var gm = GameManager.Instance;
        if (tick > 0f || Ghost || gm == null) return;
        tick = 0.08f;
        if (Dud(size)) left = Mathf.Min(left, 1f);
        foreach (var s in gm.Ships)
            if (s != null && s.Body != null && s.faction == Faction.Enemy && !s.Invulnerable && (s.transform.position - transform.position).sqrMagnitude < size * size && s.Loose)
            {
                Wrap(s.Body, s);
                return;
            }
    }

    // An enemy missile that touches the threads loses its seeker.
    bool Dud(float reach)
    {
        if (Ghost) return false;
        foreach (var m in Missile.Live)
            if (m != null && m.Side == Faction.Enemy && !m.Lured && (m.transform.position - transform.position).sqrMagnitude < reach * reach)
            {
                m.Tangle();
                FX.Impact(m.transform.position, Gear.Tint(Gear.Kind.Web));
                return true;
            }
        return false;
    }

    void Wrap(Rigidbody what, Ship s)
    {
        phase = Phase.Wrapped;
        body = what;
        ship = s;
        left = HoldOf(mk) * (s == null ? 2f : 1f);
        if (s != null && !Ghost) { left = s.Snare(left); s.PlayerHitTime = Time.time; }
        if (left <= 0f) { Destroy(gameObject); return; }
        var rend = what.GetComponent<Renderer>();
        size = s != null ? s.HullSize.magnitude * 0.55f + 0.6f : rend != null ? rend.bounds.extents.magnitude * 0.8f : 4f;
        GetComponent<MeshFilter>().sharedMesh = cage != null ? cage : cage = Weave(true);
        SFX.Play(SFX.Id.Web, transform.position, 0.9f);
        if (!Ghost && s != null) SFX.Ui(SFX.Id.Mark, 0.6f, 0.7f);
    }

    void Hold(float dt)
    {
        if (body == null || left <= 0f) { Destroy(gameObject); return; }
        transform.position = ship != null ? ship.transform.position : body.position;
        float draw = 1f + 0.05f * Mathf.Sin(Time.time * 17f);
        transform.localScale = Vector3.one * size * draw * Mathf.Clamp01(left * 3f);
        if (alight <= 0f || Ghost) return;
        alight -= dt;
        tick -= dt;
        if (tick <= 0f)
        {
            tick = 0.45f;
            Vector3 at = transform.position + Random.insideUnitSphere * size * 0.6f;
            Blaze.Flames(at, 6, size * 0.4f);
            if (ship != null) Gear.Hurt(ship, at, 1);
        }
        if (alight <= 0f) left = 0f;
    }

    // Two catches close enough are hauled into each other.
    void FixedUpdate()
    {
        if (phase != Phase.Wrapped || Ghost || body == null || body.isKinematic) return;
        foreach (var n in Live)
        {
            if (n == this || n.phase != Phase.Wrapped || n.Ghost || n.body == null || n.body == body) continue;
            Vector3 to = n.body.position - body.position;
            if (to.sqrMagnitude > PairReach * PairReach) continue;
            body.AddForce(to.normalized * PairPull, ForceMode.Acceleration);
        }
    }

    // The laser found it: it burns off whatever it is holding.
    public static bool Light(Ship on)
    {
        foreach (var n in Live)
            if (n.phase == Phase.Wrapped && n.ship == on && on != null && n.alight <= 0f && !n.Ghost)
            {
                if (fire == null) fire = FX.Standard(new Color(0.2f, 0.08f, 0.04f), new Color(1f, 0.45f, 0.12f) * 2.5f, 0f, 0.3f);
                n.GetComponent<MeshRenderer>().sharedMaterial = fire;
                n.alight = 2.6f;
                n.left = Mathf.Max(n.left, n.alight);
                n.tick = 0f;
                return true;
            }
        return false;
    }

    // Threads as thin square bars, one unit in radius: a wheel, or a cage of hoops.
    static Mesh Weave(bool ball)
    {
        var v = new List<Vector3>();
        var t = new List<int>();
        if (ball)
            for (int h = 0; h < 6; h++)
            {
                var q = h < 3 ? Quaternion.Euler(0f, h * 60f, 0f) : Quaternion.Euler(90f, 0f, 0f);
                float up = h < 3 ? 0f : (h - 4) * 0.55f, r = Mathf.Sqrt(1f - up * up);
                Hoop(v, t, q, Vector3.back * up, r, 14);
            }
        else
        {
            for (int s = 0; s < 8; s++)
            {
                float a = s * Mathf.PI / 4f;
                Bar(v, t, Vector3.zero, new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f));
            }
            for (int r = 1; r <= 3; r++) Hoop(v, t, Quaternion.identity, Vector3.zero, r / 3.2f, 8);
        }
        var m = new Mesh { name = ball ? "Web cage" : "Web" };
        m.SetVertices(v);
        m.SetTriangles(t, 0);
        m.RecalculateNormals();
        m.RecalculateBounds();
        return m;
    }

    static void Hoop(List<Vector3> v, List<int> t, Quaternion q, Vector3 mid, float r, int sides)
    {
        for (int i = 0; i < sides; i++)
        {
            float a = i * Mathf.PI * 2f / sides, b = (i + 1) * Mathf.PI * 2f / sides;
            Bar(v, t, q * (mid + new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f) * r), q * (mid + new Vector3(Mathf.Cos(b), Mathf.Sin(b), 0f) * r));
        }
    }

    static void Bar(List<Vector3> v, List<int> t, Vector3 a, Vector3 b)
    {
        const float wide = 0.011f;
        Vector3 way = (b - a).normalized, x = Vector3.Cross(way, Mathf.Abs(way.z) > 0.9f ? Vector3.up : Vector3.forward).normalized * wide, y = Vector3.Cross(way, x);
        for (int side = 0; side < 4; side++)
        {
            Vector3 p = side == 0 ? x : side == 1 ? y : side == 2 ? -x : -y, q = side == 0 ? y : side == 1 ? -x : side == 2 ? -y : x;
            int n = v.Count;
            v.Add(a + p); v.Add(a + q); v.Add(b + q); v.Add(b + p);
            t.Add(n); t.Add(n + 1); t.Add(n + 2); t.Add(n); t.Add(n + 2); t.Add(n + 3);
        }
    }
}
