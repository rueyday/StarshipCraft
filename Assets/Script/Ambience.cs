using UnityEngine;

// What a place sounds like when nothing is happening: wind for the weather, air
// over the hull, boots, the jetpack and the speeder. Space has none of it, and
// neither has Umbra Vash ("no sound but your own hull").
public class Ambience : MonoBehaviour
{
    AudioSource wind, rush, bike;
    float windV, rushV, bikeV, walked;
    Vector3 was;

    // How hard it blows, and how high: a blizzard whistles, ash rumbles.
    static void Weather(WeatherKind k, out float loud, out float pitch)
    {
        switch (k)
        {
            case WeatherKind.Snow:   loud = 0.5f;  pitch = 1.25f; break;
            case WeatherKind.Dust:   loud = 0.55f; pitch = 0.85f; break;
            case WeatherKind.Cloud:  loud = 0.3f;  pitch = 1.05f; break;
            case WeatherKind.Ember:  loud = 0.42f; pitch = 0.6f;  break;
            case WeatherKind.Aurora: loud = 0.2f;  pitch = 1.5f;  break;
            default:                 loud = 0f;    pitch = 1f;    break;
        }
    }

    AudioSource Flat(SFX.Id id)
    {
        var s = SFX.Loop(transform, id);
        if (s != null) s.spatialBlend = 0f;
        return s;
    }

    void Update()
    {
        var gm = GameManager.Instance;
        if (gm == null || gm.Paused) return;
        var world = gm.Flying ? gm.Surface : null;
        float dt = Time.deltaTime, wantWind = 0f, high = 1f, wantRush = 0f, rushPitch = 1f, wantBike = 0f, bikePitch = 1f;

        bool decks = gm.Flying && Boarding.Decks != null;
        if (decks) { wantWind = 0.13f; high = 0.5f; } // the air still going round
        if (world != null) Weather(world.Kind, out wantWind, out high);
        if (world != null || decks)
        {
            var foot = gm.Foot != null && gm.Foot.Outside ? gm.Foot : null;
            var ship = gm.PlayerShip;
            if (foot != null)
            {
                Vector3 at = foot.transform.position, step = at - was;
                was = at;
                step.y = 0f;
                if (foot.Riding)
                {
                    float v = Mathf.Clamp01(foot.Speed / 45f);
                    wantBike = 0.3f + 0.45f * v;
                    bikePitch = 1.5f + 1.3f * v;
                    wantRush = 0.4f * v * v;
                    walked = 0f;
                }
                else if (foot.OnGround && step.magnitude < 3f) // further is a wrap round the world
                {
                    walked += step.magnitude;
                    float stride = foot.Speed > 5f ? 2.1f : 1.45f;
                    if (walked > stride) { walked = 0f; SFX.Play(SFX.Id.Step, at, foot.Speed > 5f ? 0.55f : 0.38f); }
                }
                if (foot.Jetting) { wantRush = 0.75f; rushPitch = 1.35f; }
            }
            else if (world != null && ship != null && ship.Body != null && !ship.Body.isKinematic && world.Kind != WeatherKind.Quiet)
            {
                float v = Mathf.Clamp01(ship.Body.velocity.magnitude / 160f);
                wantRush = v * v * 0.6f;
                rushPitch = 0.75f + 0.5f * v;
            }
        }

        Drive(ref wind, SFX.Id.Wind, ref windV, wantWind, high, 0.4f, dt);
        Drive(ref rush, SFX.Id.Rush, ref rushV, wantRush, rushPitch, 3f, dt);
        Drive(ref bike, SFX.Id.Hum, ref bikeV, wantBike, bikePitch, 2.5f, dt);
    }

    void Drive(ref AudioSource s, SFX.Id id, ref float v, float want, float pitch, float speed, float dt)
    {
        v = Mathf.MoveTowards(v, want, speed * dt);
        if (v <= 0f) { if (s != null && s.isPlaying) s.Stop(); return; }
        if (s == null) s = Flat(id);
        if (s == null) return;
        if (!s.isPlaying) s.Play();
        s.volume = v * GameSettings.volume;
        s.pitch = Mathf.Lerp(s.pitch, pitch, Mathf.Clamp01(dt * 4f));
    }
}
