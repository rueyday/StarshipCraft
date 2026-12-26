using UnityEngine;

// Plays every sound in the game. Sounds.cs draws them: no audio files, matching
// the zero-asset rule. A small pool of AudioSources plays one-shots (3D for
// world sounds, 2D for UI); engines, air and wind are loops their owner drives.
// The volumes live in GameSettings.
public static class SFX
{
    // Appending is safe; nothing stores these.
    public enum Id
    {
        Laser, Hit, Hurt, Boom, BigBoom, Click, Confirm, Warp, Clank, Place, Rock,
        Cannon, Missile, Flare, Mark, Zap, ShieldUp, ShieldDown, Rubble, Deny, Coin, Lock, Alert,
        Radio, Level, Fanfare, Jump, Blink, Step, Klaxon, Hum, Rush, Wind,
        Beam, Web, Hook, Pulse, Dodge, Legs, Gather
    }
    public static readonly int Count = System.Enum.GetValues(typeof(Id)).Length;

    static AudioSource[] pool;
    static int next;
    static readonly AudioClip[][] clips = new AudioClip[Count][];
    static readonly int[] lastTake = new int[Count];

    static void Ensure()
    {
        if (pool != null && pool[0] != null) return;
        var root = new GameObject("SFX");
        pool = new AudioSource[20];
        for (int i = 0; i < pool.Length; i++)
        {
            var go = new GameObject("src" + i);
            go.transform.SetParent(root.transform, false);
            pool[i] = go.AddComponent<AudioSource>();
            pool[i].playOnAwake = false;
            pool[i].dopplerLevel = 0f;
            pool[i].minDistance = 14f;
            pool[i].maxDistance = 450f;
        }
    }

    // ── Making them ──────────────────────────────────────────────────────────
    // One a frame while the menu is up (Music calls this), because a browser has
    // one thread and the first explosion is no time for homework. Anything
    // wanted sooner is made on the spot.

    static int warmed;
    public static bool Warm()
    {
        for (; warmed < Count; warmed++)
            for (int t = 0; t < Sounds.Takes((Id)warmed); t++)
                if (clips[warmed] == null || clips[warmed][t] == null) { Clip((Id)warmed, t); return true; }
        return false;
    }

    public static AudioClip Clip(Id id, int take)
    {
        int i = (int)id;
        if (clips[i] == null) clips[i] = new AudioClip[Sounds.Takes(id)];
        if (clips[i][take] == null)
        {
            var d = Sounds.Make(id, take);
            var c = AudioClip.Create(id.ToString() + take, d.Length, 1, Sounds.Rate, false);
            c.SetData(d, 0);
            clips[i][take] = c;
        }
        return clips[i][take];
    }

    // ── Public API ───────────────────────────────────────────────────────────

    // Out in the world: never twice the same take running, never quite the same pitch.
    public static void Play(Id id, Vector3 pos, float vol = 1f, float pitch = 1f)
        => Fire(id, pos, vol, pitch * Random.Range(0.96f, 1.04f), 1f);

    public static void Ui(Id id, float vol = 1f, float pitch = 1f)
        => Fire(id, Vector3.zero, vol, pitch, 0f);

    static void Fire(Id id, Vector3 pos, float vol, float pitch, float spatial)
    {
        if (!Application.isPlaying || GameSettings.volume <= 0f) return;
        Ensure();
        int takes = Sounds.Takes(id), take = 0;
        if (takes > 1)
        {
            take = (lastTake[(int)id] + Random.Range(1, takes)) % takes;
            if (clips[(int)id] == null || clips[(int)id][take] == null) take = 0; // not made yet: the first will do
            lastTake[(int)id] = take;
        }
        // A free voice if there is one; a long boom shouldn't be cut by a click.
        for (int i = 0; i < pool.Length && pool[next].isPlaying; i++) next = (next + 1) % pool.Length;
        var src = pool[next];
        next = (next + 1) % pool.Length;
        src.transform.position = pos;
        src.spatialBlend = spatial;
        src.ignoreListenerPause = spatial == 0f; // menu clicks still sound while paused
        src.pitch = pitch;
        src.PlayOneShot(Clip(id, take), vol * GameSettings.volume);
    }

    // A loop attached to something; the caller drives volume and pitch.
    public static AudioSource Loop(Transform parent, Id id = Id.Hum)
    {
        if (!Application.isPlaying) return null;
        Ensure();
        var go = new GameObject(id.ToString());
        go.transform.SetParent(parent, false);
        var src = go.AddComponent<AudioSource>();
        src.clip = Clip(id, 0);
        src.loop = true;
        src.spatialBlend = 1f;
        src.dopplerLevel = 0f;
        src.minDistance = 8f;
        src.maxDistance = 120f;
        src.volume = 0f;
        src.Play();
        return src;
    }
}
