using UnityEngine;

public class Asteroid : MonoBehaviour
{
    public enum AsteroidSize { Large, Medium, Small }
    public AsteroidSize Size;

    bool dead;    // Destroy lands at end of frame; two bolts must not both score
    Rigidbody rb; // null for belt rocks (they ride the planet's kinematic ring)

    void Awake() => rb = GetComponent<Rigidbody>();

    // Every rock is cut on its own, and hundreds drift by in a long flight.
    void OnDestroy()
    {
        var f = GetComponent<MeshFilter>();
        if (f != null) OwnMesh.Free(f.sharedMesh);
    }

    void FixedUpdate()
    {
        // Free-floating rocks feel the cloud-layer gravity too.
        if (rb != null)
        {
            rb.AddForce(GravityField.Sample(transform.position), ForceMode.Acceleration);
            if (Sun.Height(transform.position) < 0f) Hit(false);
        }
    }

    // scored=true when a player bullet did the damage.
    public void Hit(bool scored)
    {
        if (dead) return;
        dead = true;
        float pitch = Size == AsteroidSize.Large ? 0.8f : Size == AsteroidSize.Medium ? 1f : 1.25f;
        SFX.Play(SFX.Id.Boom, transform.position, 0.7f, pitch);
        // Your own shot: the crack plays in the cockpit, so it reads the same
        // at 20 m and at 200 (a positional boom has faded to nothing by then).
        if (scored) SFX.Ui(SFX.Id.Rock, 0.8f, pitch);
        else SFX.Play(SFX.Id.Rock, transform.position, 0.8f, pitch);
        Shatter();
        if (GameManager.Instance != null)
            GameManager.Instance.OnAsteroidDestroyed(this, scored);
        Destroy(gameObject);
    }

    // Dust, a flash and tumbling chunks in the rock's own colour.
    void Shatter()
    {
        var rend = GetComponent<Renderer>();
        float r = rend != null ? rend.bounds.extents.magnitude * 0.6f : 2f;
        Vector3 at = transform.position;
        FX.Explosion(at, new Color(1f, 0.75f, 0.45f), Mathf.Clamp(r / 3f, 0.6f, 2f));
        if (rend == null) return;
        Vector3 drift = rb != null ? rb.velocity : Vector3.zero;
        int n = Size == AsteroidSize.Large ? 9 : Size == AsteroidSize.Medium ? 6 : 4;
        for (int i = 0; i < n; i++)
        {
            Vector3 dir = Random.onUnitSphere;
            FX.Debris(at + dir * r * 0.5f, Random.rotation, rend.sharedMaterial,
                      drift + dir * Random.Range(5f, 14f));
        }
    }

    void OnCollisionEnter(Collision col)
    {
        var body = col.collider.attachedRigidbody;
        var ship = body != null ? body.GetComponent<Ship>() : null;
        if (ship == null) return;

        // Gentle nudges bounce harmlessly — you can drift through the belt
        // with care. A real ram smashes a block and shatters the rock.
        if (col.relativeVelocity.magnitude < 6f) return;

        if (GameManager.Instance != null && ship == GameManager.Instance.PlayerShip)
            GameManager.Instance.OnPlayerDamaged(
                (transform.position - ship.transform.position).normalized);
        if (!ship.Big || !ship.SameCrash()) ship.TakeHit(col.GetContact(0).point);
        FX.Explosion(col.GetContact(0).point, new Color(0.9f, 0.7f, 0.4f), 0.7f);
        Hit(false);
    }
}
