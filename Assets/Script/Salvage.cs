using System.Collections.Generic;
using UnityEngine;

// Salvage pods: what a destroyed hostile leaves behind. Fly through one and
// it bolts a lost block of your design back on (an engine first, if you have
// none — being stranded is now something a wingman's kill can rescue you
// from); with the hull whole it pays a few credits instead.
//
// No collider and no rigidbody: a pod is a spinning emissive cube moved by
// hand, so bolts pass through it and a field of them costs nothing in
// physics. Pooled, with a static Live list like Bullet — clear them with
// DespawnAll, never FindObjectsOfType.
public class Salvage : MonoBehaviour
{
    public static readonly List<Salvage> Live = new List<Salvage>();
    static readonly Stack<Salvage> pool = new Stack<Salvage>();
    static Material mat;

    const float Lifetime = 25f;
    const float MagnetRange = 45f;   // inside this the pod drifts to you
    const float GrabRange = 5f;

    Vector3 vel;
    float age, spin;

    public static void Drop(Vector3 pos, Vector3 inherit, int count)
    {
        for (int i = 0; i < count; i++)
        {
            Salvage s = null;
            while (pool.Count > 0 && s == null) s = pool.Pop();
            if (s == null)
            {
                var go = new GameObject("Salvage");
                go.AddComponent<MeshFilter>().mesh = MeshFactory.CubeMesh();
                if (mat == null)
                    mat = FX.Standard(new Color(0.2f, 0.15f, 0.05f), new Color(1f, 0.72f, 0.25f) * 3f, 0.3f, 0.7f);
                go.AddComponent<MeshRenderer>().sharedMaterial = mat;
                s = go.AddComponent<Salvage>();
            }
            else s.gameObject.SetActive(true);

            s.transform.position = pos + Random.insideUnitSphere * 2.5f;
            s.transform.rotation = Random.rotation;
            s.transform.localScale = Vector3.one * 0.7f;
            s.vel = inherit * 0.3f + Random.insideUnitSphere * 5f;
            s.age = 0f;
            s.spin = Random.Range(90f, 200f);
            Live.Add(s);
        }
    }

    public static void DespawnAll()
    {
        for (int i = Live.Count - 1; i >= 0; i--)
            if (Live[i] != null) Live[i].Despawn();
        Live.Clear();
    }

    void Despawn()
    {
        Live.Remove(this);
        gameObject.SetActive(false);
        pool.Push(this);
    }

    void Update()
    {
        float dt = Time.deltaTime;
        age += dt;
        if (age >= Lifetime) { Despawn(); return; }

        var gm = GameManager.Instance;
        var ship = gm != null ? gm.PlayerShip : null;
        if (ship != null)
        {
            Vector3 to = ship.transform.position - transform.position;
            float d = to.magnitude;
            if (d < GrabRange)
            {
                gm.OnSalvageCollected(transform.position);
                Gather.Take(Loot.Pod, transform.position);
                Despawn();
                return;
            }
            // Tractor: the closer you are, the harder it pulls, and it rides
            // along with your velocity so a fast pass still collects.
            if (d < MagnetRange)
            {
                float pull = 1f - d / MagnetRange;
                Vector3 shipVel = ship.Body != null && !ship.Body.isKinematic ? ship.Body.velocity : Vector3.zero;
                vel = Vector3.Lerp(vel, shipVel + to / Mathf.Max(d, 0.01f) * (20f + 60f * pull), dt * (2f + 6f * pull));
            }
        }
        vel *= 1f - Mathf.Clamp01(dt * 0.4f);     // drift to a stop on its own
        vel += Sun.Pull(transform.position) * dt;
        transform.position += vel * dt;
        transform.Rotate(Vector3.up, spin * dt, Space.World);

        // Pulse, and blink out over the last four seconds.
        float left = Lifetime - age;
        float pulse = 0.7f + 0.12f * Mathf.Sin(age * 6f);
        if (left < 4f && Mathf.Repeat(age * 5f, 1f) < 0.35f) pulse *= 0.35f;
        transform.localScale = Vector3.one * pulse;
    }
}
