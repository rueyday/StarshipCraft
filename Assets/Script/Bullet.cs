using System.Collections.Generic;
using UnityEngine;

// Glowing energy bolt with a light trail. Damages asteroids and ships of
// other factions; passes are prevented by simple faction checks, not layers.
//
// Bolts are the highest-churn object in the game (every gun, every ship, ten
// times a second), so they are POOLED: Spawn reuses a despawned bolt instead
// of building a GameObject with five components and a fresh material every
// shot. Despawned bolts are deactivated, which is also what resets their
// Physics.IgnoreCollision pairs — a pooled bolt must never keep ignoring the
// ship that fired the *previous* shot, or enemy fire would phase through you.
public class Bullet : MonoBehaviour
{
    public Faction faction;
    public int damage = 1;      // charged shots (Gun Mk III) hit for more
    public bool cosmetic;       // someone else's shot, mirrored over the network: light, no damage

    // Every bolt in flight. ClearWorld/DespawnTransient walk this instead of
    // paying for a FindObjectsOfType sweep.
    public static readonly List<Bullet> Live = new List<Bullet>();
    static readonly Stack<Bullet> pool = new Stack<Bullet>();

    const float Lifetime = 3f;

    Rigidbody rb;
    SphereCollider col;
    TrailRenderer trail;
    Renderer rend;
    Collider ignored;
    float age;

    public static Bullet Spawn(Vector3 pos, Vector3 velocity, Faction faction,
                               Collider owner = null, int damage = 1, float scale = 1f,
                               bool cosmetic = false)
    {
        Bullet b = pool.Count > 0 ? pool.Pop() : Build();
        b.faction = faction;
        b.damage = damage;
        b.cosmetic = cosmetic;
        b.age = 0f;

        Color c = FX.Accent(faction);
        b.rend.sharedMaterial = BoltMat(faction, damage > 1);
        b.trail.startColor = c;
        b.trail.endColor = new Color(c.r, c.g, c.b, 0f);
        b.trail.startWidth = 0.18f * scale;

        var t = b.transform;
        t.position = pos;
        t.rotation = Quaternion.LookRotation(velocity);
        t.localScale = new Vector3(0.12f, 0.12f, 0.6f) * scale;

        b.gameObject.SetActive(true);   // re-enabling the collider clears old ignores
        b.trail.Clear();                // no streak from wherever it died last time
        b.rb.velocity = velocity;
        b.col.radius = 0.15f * scale;

        b.ignored = owner;
        if (owner != null) Physics.IgnoreCollision(b.col, owner);

        Live.Add(b);
        return b;
    }

    static readonly Dictionary<int, Material> boltMats = new Dictionary<int, Material>();

    // One material per faction per weight — looked up by int key so firing a
    // shot never builds the interpolated cache string FX.Standard would need.
    static Material BoltMat(Faction f, bool charged)
    {
        int key = (int)f * 2 + (charged ? 1 : 0);
        Material m;
        if (boltMats.TryGetValue(key, out m) && m != null) return m;
        Color c = FX.Accent(f);
        m = FX.Standard(Color.white, c * (charged ? 6f : 3f), 0f, 0.5f);
        boltMats[key] = m;
        return m;
    }

    static Bullet Build()
    {
        var go = new GameObject("Bullet");
        go.AddComponent<MeshFilter>().mesh = MeshFactory.CubeMesh();

        var b = go.AddComponent<Bullet>();
        b.rend = go.AddComponent<MeshRenderer>();

        b.trail = go.AddComponent<TrailRenderer>();
        b.trail.time = 0.25f;
        b.trail.endWidth = 0f;
        b.trail.material = FX.ParticleMat();

        b.col = go.AddComponent<SphereCollider>();

        b.rb = go.AddComponent<Rigidbody>();
        b.rb.useGravity = false;
        b.rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
        return b;
    }

    void Update()
    {
        age += Time.deltaTime;
        if (age >= Lifetime) Despawn();
    }

    void Despawn()
    {
        Live.Remove(this);
        if (ignored != null)
        {
            // Drop the pairing explicitly as well as by deactivating, so a
            // recycled bolt can never phase through someone else's hull.
            if (col != null && col.enabled) Physics.IgnoreCollision(col, ignored, false);
            ignored = null;
        }
        rb.velocity = Vector3.zero;
        gameObject.SetActive(false);
        pool.Push(this);
    }

    // Wipe every bolt in flight (scene swaps, respawns, new runs).
    public static void DespawnAll()
    {
        for (int i = Live.Count - 1; i >= 0; i--)
            if (Live[i] != null) Live[i].Despawn();
        Live.Clear();
    }

    void OnCollisionEnter(Collision col2)
    {
        var other = col2.collider.attachedRigidbody;
        var gm = GameManager.Instance;
        Vector3 travel = rb != null ? rb.velocity.normalized : transform.forward;

        // Check the collider itself first: belt rocks share the ring's
        // kinematic rigidbody, so the Asteroid lives on the collider's object.
        var ast = col2.collider.GetComponent<Asteroid>();
        if (ast == null && other != null) ast = other.GetComponent<Asteroid>();
        if (ast != null)
        {
            FX.Impact(transform.position, new Color(1f, 0.8f, 0.5f));
            if (cosmetic) { Despawn(); return; } // rocks are local; only real bolts break them
            if (faction == Faction.Player && gm != null) gm.OnPlayerHitConfirm();
            ast.Hit(faction == Faction.Player);
            Despawn();
            return;
        }

        var ship = other != null ? other.GetComponent<Ship>() : null;
        if (ship != null)
        {
            if (ship.faction == faction) { Despawn(); return; }

            // A mirrored shot only sparks: the damage it did was already
            // applied by the machine that fired it, and reported to the owner.
            if (cosmetic)
            {
                FX.Impact(col2.GetContact(0).point, FX.Accent(faction));
                Despawn();
                return;
            }

            // Someone else's ship (a crewmate, or the host's NPC): report the
            // hit to its owner in its own frame; the hull breaks over there.
            if (ship.RemoteAvatar)
            {
                FX.Impact(col2.GetContact(0).point, FX.Accent(faction));
                if (faction == Faction.Player && gm != null) gm.OnPlayerHitConfirm();
                // Only shots that exist for everyone count: your own gun, or
                // the host's NPCs. A client's local sky (off in another zone)
                // must not wound crewmates with ships they can't see.
                var net = NetLink.Instance;
                if (net != null && (faction == Faction.Player || net.IsHost))
                    net.ReportHit(ship, col2.GetContact(0).point, damage);
                Despawn();
                return;
            }

            if (gm != null)
            {
                if (ship == gm.PlayerShip) gm.OnPlayerDamaged(-travel); // toward the shooter
                else if (faction == Faction.Player) gm.OnPlayerHitConfirm();
            }
            if (faction == Faction.Player && NetLink.Instance != null && NetLink.Instance.Active)
                ship.LastHitBy = NetLink.Instance.Session.LocalId; // host's own kill credit
            ship.TakeHit(col2.GetContact(0).point, damage);
            Despawn();
            return;
        }

        Despawn();
    }
}
