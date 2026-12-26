using System.Collections.Generic;
using System.Diagnostics;
using UnityEngine;

// Plays the score (Score.cs): the theme of wherever you are, with the fight and
// boss layers riding on top of it as they are needed. Layers of a theme share a
// tempo and start together, so bringing one in is only a volume.
//
// A new theme is baked a few milliseconds a frame while the old one fades, then
// comes in quietly. After two times round it rests, then returns with other notes:
// it is hearing the same thing without a break that wears people out. Umbra Vash has no calm layer: its silence is in the story.
public class Music : MonoBehaviour
{
    public static Music Instance { get; private set; }

    const float Slice = 0.0025f;     // s of baking a frame
    const float Mix = 0.55f;         // under the guns and the engines
    const float FightRange = 750f, Hold = 7f;
    const float Rounds = 2f, Rest = 24f;

    readonly AudioSource[] src = new AudioSource[3];
    readonly float[] vol = new float[3];
    Theme theme;                     // what is loaded or being baked
    int ready;                       // layers finished, as bits
    int making = -1;
    float[] work;
    IEnumerator<int> bake;
    float look, dangerT, bossT;
    float age, restT;                // s the calm layer has been heard; s until it may return
    int take;

    public string Playing => theme == null ? "" : theme.key;
    public bool Has(Score.Layer l) => (ready & 1 << (int)l) != 0;
    public float Volume(Score.Layer l) => vol[(int)l];
    public int Take => take;

    void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(this); return; }
        Instance = this;
        for (int i = 0; i < 3; i++)
        {
            src[i] = gameObject.AddComponent<AudioSource>();
            src[i].playOnAwake = false;
            src[i].loop = true;
            src[i].spatialBlend = 0f;
            src[i].priority = 0;
            src[i].volume = 0f;
            src[i].ignoreListenerPause = true; // a paused game isn't a silent one
        }
    }

    void Update()
    {
        var gm = GameManager.Instance;
        if (gm == null) return;
        float dt = Mathf.Min(Time.unscaledDeltaTime, 0.1f);

        if ((look -= dt) <= 0f) { look = 0.25f; Look(gm); }
        if (!gm.Paused) { dangerT -= dt; bossT -= dt; }
        if (SFX.Warm()) return; // the effects first: they are needed sooner

        bool on = GameSettings.Music > 0.001f;
        string want = gm.MusicKey;
        bool right = theme != null && theme.key == want && on;
        bool boss = right && bossT > 0f, fight = right && (dangerT > 0f || boss);

        // Volumes: quick up into a fight, slow back down.
        bool tired = right && Has(Score.Layer.Calm) && age > Rounds * Score.Frames(theme, Score.Layer.Calm) / Score.Rate;
        if (right && !fight && vol[0] > 0f) age += dt;
        Fade(0, right && !tired ? (fight ? 0.4f : 1f) : 0f, tired ? 0.12f : right ? 0.35f : 0.6f, dt);
        Fade(1, fight ? 1f : 0f, fight ? 0.9f : 0.3f, dt);
        Fade(2, boss ? 0.9f : 0f, boss ? 0.6f : 0.3f, dt);

        if (!right)
        {
            if (vol[0] + vol[1] + vol[2] > 0.001f) return; // still fading out
            Unload();
            if (on) theme = Score.Find(want);
            return;
        }

        if (tired && vol[0] <= 0f)
        {
            Drop(0);
            age = 0f;
            restT = Rest;
            take++;
        }
        restT -= dt;
        if (bake != null) { Work(); return; }
        if (!theme.silent && !Has(Score.Layer.Calm) && restT <= 0f) Make(Score.Layer.Calm);
        else if (!Has(Score.Layer.Fight) && theme.key != "MENU") Make(Score.Layer.Fight);
        else if (boss && !Has(Score.Layer.Boss)) Make(Score.Layer.Boss);
    }

    void Fade(int i, float to, float speed, float dt)
    {
        if ((ready & 1 << i) == 0) to = 0f;
        vol[i] = Mathf.MoveTowards(vol[i], to, speed * dt);
        src[i].volume = vol[i] * vol[i] * Mix * GameSettings.Music;
    }

    // Is anyone about to shoot, or already shooting?
    void Look(GameManager gm)
    {
        if (!gm.Flying || gm.Focus == null) { dangerT = bossT = 0f; return; }
        Vector3 me = gm.Focus.position;
        bool near = gm.PlayerShip != null && Time.time - gm.PlayerShip.LastHitTime < 4f;
        foreach (var s in gm.Ships)
        {
            if (near) break;
            near = s != null && s.faction == Faction.Enemy && s.ThrusterCount > 0 &&
                   (s.transform.position - me).sqrMagnitude < FightRange * FightRange;
        }
        if (!near && gm.Surface != null && gm.Surface.City != null) near = gm.Surface.City.Wanted > 0;
        if (near) dangerT = Hold;
        if (Campaign.Instance != null && Campaign.Instance.BossName.Length > 0 || FleetBattle.On && FleetBattle.Near) bossT = dangerT = Hold;
    }

    // ── Baking ───────────────────────────────────────────────────────────────

    void Make(Score.Layer l)
    {
        making = (int)l;
        work = new float[Score.Frames(theme, l) * 2];
        bake = Score.Bake(theme, l, work, l == Score.Layer.Calm ? take : 0);
    }

    void Work()
    {
        var clock = Stopwatch.StartNew();
        while (bake.MoveNext())
            if (clock.Elapsed.TotalSeconds > Slice) return;
        bake = null;

        var clip = AudioClip.Create(theme.key + " " + (Score.Layer)making, work.Length / 2, 2, Score.Rate, false);
        clip.SetData(work, 0);
        work = null;
        var s = src[making];
        s.clip = clip;
        // Join the layer that is already going round, on the same beat.
        // (Nothing to be heard yet? Then from the top, all together.)
        if (making == 0 && vol[1] + vol[2] < 0.01f)
            for (int i = 1; i < 3; i++) if ((ready & 1 << i) != 0) src[i].timeSamples = 0;
        int lead = 0;
        while (lead < 3 && (ready & 1 << lead) == 0) lead++;
        int at = lead < 3 ? src[lead].timeSamples % clip.samples : 0;
        s.volume = 0f;
        s.Play();
        if (at > 0) s.timeSamples = at;
        ready |= 1 << making;
        making = -1;
    }

    void Unload()
    {
        bake = null;
        work = null;
        making = -1;
        ready = 0;
        theme = null;
        age = restT = 0f;
        for (int i = 0; i < 3; i++) Drop(i);
    }

    void Drop(int i)
    {
        ready &= ~(1 << i);
        var clip = src[i].clip;
        if (clip == null) return;
        src[i].Stop();
        src[i].clip = null;
        Destroy(clip);
    }
}
