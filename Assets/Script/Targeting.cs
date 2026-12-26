using UnityEngine;

// First-order intercept math for the lead reticle: where to aim so a bolt of
// the given speed meets a moving target. Work in the shooter's frame — bolts
// inherit the shooter's velocity, so only relative motion matters.
public static class Targeting
{
    public const float LockRange = 420f, LockCone = 28f; // what auto-aim can hold on to
    public const float Swing = 14f;                       // how far a gun turns off the nose

    // The hostile closest to the nose. The one already held wins ties, so the
    // lock doesn't flicker between two ships side by side.
    public static Ship Pick(Ship me, System.Collections.Generic.List<Ship> all, Ship held)
    {
        Ship best = null;
        float least = LockCone;
        Vector3 from = me.transform.position, nose = me.transform.forward;
        float skip = Mathf.Max(6f, me.Bulk * 1.6f); // from outside our own hull
        foreach (var s in all)
        {
            if (s == null || s == me || s.faction != Faction.Enemy || s.Invulnerable || s.Body == null) continue;
            Vector3 to = s.transform.position - from;
            float far = to.magnitude;
            if (far > LockRange || far < 1f) continue;
            float off = Vector3.Angle(nose, to) + far * 0.01f - (s == held ? 6f : 0f);
            if (off >= least) continue;
            RaycastHit hit; // not through a hill or a rock
            if (far > skip && Physics.Raycast(from + to / far * skip, to / far, out hit, far - skip, 1, QueryTriggerInteraction.Ignore) &&
                hit.collider.GetComponentInParent<Ship>() == null) continue;
            least = off;
            best = s;
        }
        return best;
    }

    // Which way to throw a bolt from `muzzle` so it meets the target; the nose
    // when that is further round than the gun can swing.
    public static Vector3 Aim(Ship me, Vector3 muzzle, float boltSpeed, Ship target)
    {
        Vector3 nose = me.transform.forward;
        if (target == null || target.Body == null)
        {
            Vector3 beast = Colossus.Aim(me, muzzle, boltSpeed, nose);
            return beast != nose ? beast : Lodes.Aim(me, muzzle, boltSpeed, nose);
        }
        Vector3 to = target.transform.position - muzzle, drift = Moving(target) - Moving(me);
        float t;
        if (!Lead(to, drift, boltSpeed, out t) || t > 3f) return nose;
        Vector3 dir = (to + drift * t).normalized;
        return Vector3.Angle(nose, dir) <= Swing ? dir : nose;
    }

    public static Vector3 Moving(Ship s) => s.Remote ? s.Drift : s.Body.isKinematic ? Vector3.zero : s.Body.velocity;

    // relPos = target - shooter, relVel = targetVel - shooterVel.
    // On success, time is the flight time; aim at target + relVel * time.
    public static bool Lead(Vector3 relPos, Vector3 relVel, float boltSpeed, out float time)
    {
        float a = Vector3.Dot(relVel, relVel) - boltSpeed * boltSpeed;
        float b = 2f * Vector3.Dot(relPos, relVel);
        float c = Vector3.Dot(relPos, relPos);
        time = 0f;

        if (Mathf.Abs(a) < 0.001f) // bolt barely faster than target: linear case
        {
            if (Mathf.Abs(b) < 0.001f) return false;
            time = -c / b;
            return time > 0f;
        }

        float disc = b * b - 4f * a * c;
        if (disc < 0f) return false;
        float sq = Mathf.Sqrt(disc);
        float t1 = (-b - sq) / (2f * a);
        float t2 = (-b + sq) / (2f * a);
        time = Mathf.Min(t1, t2);
        if (time < 0f) time = Mathf.Max(t1, t2);
        return time > 0f;
    }
}
