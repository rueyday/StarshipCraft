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
    public Grade force;         // what it can knock down: see Breakage
    public bool Ghost;          // a friend's shot: seen, but it does its damage over there

    // Every bolt in flight. ClearWorld/DespawnTransient walk this instead of
    // paying for a FindObjectsOfType sweep.
    public static readonly List<Bullet> Live = new List<Bullet>();
    static readonly Stack<Bullet> pool = new Stack<Bullet>();

    const float Lifetime = 3f;

    Rigidbody rb;
    SphereCollider col;
    TrailRenderer trail;
    Renderer rend;
    Ship ignored;
    float age;

    public static Bullet Spawn(Vector3 pos, Vector3 velocity, Faction faction,
                               Ship owner = null, int damage = 1, float scale = 1f, Grade force = Grade.Light)
    {
        Bullet b = pool.Count > 0 ? pool.Pop() : Build();
        b.faction = faction;
        b.damage = damage;
        b.force = force;
        b.age = 0f;
        b.Ghost = false;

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
        if (owner != null) owner.Pass(b.col, true);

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

    // Sent back the way it came, and now one of ours.
    public void Turn()
    {
        faction = Faction.Player;
        Vector3 back = -rb.velocity;
        rb.velocity = back;
        transform.rotation = Quaternion.LookRotation(back);
        rend.sharedMaterial = BoltMat(faction, damage > 1);
        Color c = FX.Accent(faction);
        trail.startColor = c;
        trail.endColor = new Color(c.r, c.g, c.b, 0f);
        age = 0f;
        if (ignored != null) ignored.Pass(col, false); // it can hit the one who fired it
        ignored = null;
    }

    void Update()
    {
        age += Time.deltaTime;
        if (age >= Lifetime) { Despawn(); return; }
        if (Ship.Dome == null || faction != Faction.Enemy) return;
        Vector3 now = transform.position; // Ghost: a friend's screen settles that one
        if (Ship.Sheltered(now - rb.velocity * Mathf.Max(Time.deltaTime, Time.fixedDeltaTime), now, Ghost ? 0 : damage)) Despawn();
    }

    void Despawn()
    {
        Live.Remove(this);
        if (ignored != null)
        {
            // Drop the pairing explicitly as well as by deactivating, so a
            // recycled bolt can never phase through someone else's hull.
            ignored.Pass(col, false);
            ignored = null;
        }
        rb.velocity = Vector3.zero;
        gameObject.SetActive(false);
        pool.Push(this);
    }

    // The looping surface moved everything back one lap.
    public void Shift(Vector3 by)
    {
        transform.position += by;
        rb.position = transform.position;
        trail.Clear(); // or it streaks across the whole map
    }

    // Wipe every bolt in flight (scene swaps, respawns, new runs).
    public static void DespawnAll()
    {
        for (int i = Live.Count - 1; i >= 0; i--)
            if (Live[i] != null) Live[i].Despawn();
        Live.Clear();
    }

    // Wingmen fly close: their stray fire stops on your hull but does no harm.
    public static bool Friends(Faction a, Faction b) => (a == Faction.Enemy) == (b == Faction.Enemy);

    // Raiders are built cheap and come apart fast; your hull takes bolts one at a
    // time, so "soaks 2 hits" on the shield means two bolts.
    public static int Hits(Faction struck, int damage) => struck == Faction.Enemy ? damage + 2 : damage;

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
            if (faction == Faction.Player && gm != null) gm.OnPlayerHitConfirm();
            if (!Ghost) ast.Hit(faction == Faction.Player);
            Despawn();
            return;
        }

        var ship = other != null ? other.GetComponent<Ship>() : null;
        if (ship != null)
        {
            if (Friends(ship.faction, faction)) { Despawn(); return; }
            if (Ghost) { FX.Impact(transform.position, new Color(1f, 0.8f, 0.55f)); Despawn(); return; }

            if (gm != null)
            {
                if (ship == gm.PlayerShip) gm.OnPlayerDamaged(-travel); // toward the shooter
                else if (faction == Faction.Player) gm.OnPlayerHitConfirm();
            }
            if (faction == Faction.Player) { ship.PlayerHitTime = Time.time; ship.HitBy = -1; } // streak credit
            ship.TakeHit(col2.GetContact(0).point, Hits(ship.faction, damage));
            Despawn();
            return;
        }

        if (Colossus.Struck(col2.collider, col2.GetContact(0).point, faction, Colossus.Worth(damage, force), Ghost)) { Despawn(); return; }
        if (Warship.Struck(col2.collider, col2.GetContact(0).point, faction, FleetBattle.Bite(Colossus.Worth(damage, force)), Ghost)) { Despawn(); return; }

        // Ground and buildings: with a big enough gun they come apart. Only the
        // player's shots do it, or a stray patrol would level the capital.
        Vector3 at = col2.GetContact(0).point;
        if (faction == Faction.Player && gm != null && gm.Surface != null)
        {
            var wall = col2.collider.GetComponent<Breakage.Wall>();
            // On a demolition job Mab loads breaching rounds: any gun will do.
            if (wall == null) gm.Surface.Blast(at, travel, Campaign.Digging && force < Grade.Heavy ? Grade.Heavy : force);
            else if (wall.owner.Hit(wall.part, at, travel, Campaign.Breaching ? Grade.Giant : force, damage)) gm.CameraShake(0.5f);
        }
        FX.Impact(at, new Color(1f, 0.8f, 0.55f));
        SFX.Play(SFX.Id.Hit, at, 0.5f, 0.8f);
        Despawn();
    }
}
