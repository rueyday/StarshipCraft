using System;
using System.Collections.Generic;

// The music, written and played by arithmetic: no audio files, no Unity in here,
// so Validate.cs can bake every layer and measure it. Music.cs plays the result.
//
// A theme is a key, a tempo, eight chords and a set of instruments. It bakes to
// three layers of the same tempo that loop together: CALM (a world's own sound),
// FIGHT (drums, bass, strings) and BOSS (brass and heavy drums). Every note's
// tail wraps round to the start, so a loop has no seam.
//
// Baking is an iterator because a browser has one thread: Music runs it for a
// few milliseconds a frame.
public class Theme
{
    public string key;                      // "MENU", "SPACE" or a planet's name
    public int bpm, root;                   // root: midi note of the bass
    public int[] scale;                     // seven semitone steps
    public int[] chords;                    // a scale degree a bar
    public int[] tune;                      // degrees the melody may use
    public Score.Voice pad, pick, lead;
    public float picks, notes;              // how busy, 0-1
    public float wet = 0.35f;               // echo
    public bool forge;                      // struck metal under it
    public bool run;                        // a synth sequence, swelling and sinking
    public bool silent;                     // no calm layer at all
    public int seed;
}

public static class Score
{
    public enum Layer { Calm, Fight, Boss }
    public enum Voice { None, Strings, Choir, Glass, Pluck, Bell, Flute, Brass, Synth }

    public const int Rate = 22050, CalmBars = 16, FightBars = 8;

    static readonly int[] Minor = { 0, 2, 3, 5, 7, 8, 10 }, Dorian = { 0, 2, 3, 5, 7, 9, 10 },
        Lydian = { 0, 2, 4, 6, 7, 9, 11 }, Phrygian = { 0, 1, 3, 5, 7, 8, 10 }, Dominant = { 0, 1, 4, 5, 7, 8, 10 };
    static readonly int[] All = { 0, 1, 2, 3, 4, 5, 6 }, Five = { 0, 2, 3, 4, 6 }, Bright = { 0, 1, 2, 4, 5 };

    // Each world is a different people, so each has its own scale and instruments.
    public static readonly Theme[] Themes =
    {
        new Theme { key = "MENU", bpm = 76, root = 38, scale = Minor, tune = All, chords = new[] { 0, 5, 2, 6, 0, 5, 3, 4 },
                    pad = Voice.Strings, pick = Voice.Pluck, lead = Voice.Brass, picks = 0.25f, notes = 1f, run = true, seed = 1 },
        new Theme { key = "SPACE", bpm = 60, root = 38, scale = Dorian, tune = Five, chords = new[] { 0, 0, 3, 3, 0, 6, 3, 0 },
                    pad = Voice.Glass, pick = Voice.Bell, lead = Voice.None, picks = 0.2f, wet = 0.5f, run = true, seed = 2 },
        // Pagodas over an ocean: plucked strings, five notes.
        new Theme { key = "Korrath", bpm = 72, root = 45, scale = Minor, tune = Five, chords = new[] { 0, 5, 6, 0, 3, 5, 6, 0 },
                    pad = Voice.Strings, pick = Voice.Pluck, lead = Voice.Flute, picks = 0.6f, notes = 0.55f, seed = 3 },
        // Snow: small bells, a raised fourth.
        new Theme { key = "Vessa", bpm = 66, root = 40, scale = Lydian, tune = Bright, chords = new[] { 0, 1, 0, 5, 0, 1, 2, 1 },
                    pad = Voice.Glass, pick = Voice.Bell, lead = Voice.Flute, picks = 0.5f, notes = 0.3f, wet = 0.45f, seed = 4 },
        // The Ninth Foundry: a hammer that never stops.
        new Theme { key = "Titanhold", bpm = 80, root = 36, scale = Phrygian, tune = Five, chords = new[] { 0, 0, 1, 0, 5, 6, 1, 0 },
                    pad = Voice.Strings, pick = Voice.None, lead = Voice.Brass, notes = 0.3f, forge = true, seed = 5 },
        // Ash and ruins: one reed over a held note.
        new Theme { key = "Emberfall", bpm = 56, root = 38, scale = Dominant, tune = All, chords = new[] { 0, 0, 1, 0, 0, 3, 1, 0 },
                    pad = Voice.Strings, pick = Voice.None, lead = Voice.Flute, notes = 0.6f, wet = 0.45f, seed = 6 },
        // The aurora sings.
        new Theme { key = "Lumen Vash", bpm = 63, root = 42, scale = Lydian, tune = Bright, chords = new[] { 0, 4, 1, 0, 5, 1, 2, 4 },
                    pad = Voice.Choir, pick = Voice.Bell, lead = Voice.Choir, picks = 0.3f, notes = 0.35f, wet = 0.55f, seed = 7 },
        // The Quiet: the silence is the story there. Only a fight breaks it.
        new Theme { key = "Umbra Vash", bpm = 60, root = 35, scale = Minor, tune = Five, chords = new[] { 0, 0, 5, 0, 0, 3, 5, 0 },
                    silent = true, seed = 8 },
    };

    public static Theme Find(string key)
    {
        foreach (var t in Themes) if (t.key == key) return t;
        return Themes[1];
    }

    public static int Beat(Theme t) => Rate * 60 / t.bpm;
    public static int Frames(Theme t, Layer l) => Beat(t) * 4 * (l == Layer.Calm ? CalmBars : FightBars);
    static float Hz(float midi) => 440f * (float)Math.Pow(2.0, (midi - 69f) / 12f);

    // A scale degree (any octave) as a midi note.
    public static int Note(Theme t, int degree)
    {
        int oct = degree >= 0 ? degree / 7 : -((6 - degree) / 7);
        return t.root + oct * 12 + t.scale[degree - oct * 7];
    }

    // ── Baking ───────────────────────────────────────────────────────────────

    // Fills `mix` (stereo, interleaved, 2 * Frames long), a slice at a time.
    // Another `take` is the same place with other notes, so it needn't wear out.
    public static IEnumerator<int> Bake(Theme t, Layer layer, float[] mix, int take = 0)
    {
        var b = new Bench(mix, t.seed * 31 + (int)layer + take * 101);
        IEnumerator<int> part = layer == Layer.Calm ? Calm(t, b) : layer == Layer.Fight ? Fight(t, b) : Boss(t, b);
        while (part.MoveNext()) yield return 0;
        part = Echo(mix, layer == Layer.Calm ? t.wet : 0.16f, layer == Layer.Calm ? 0.84f : 0.72f);
        while (part.MoveNext()) yield return 0;
        part = Level(mix, layer == Layer.Calm ? 0.10f : 0.15f);
        while (part.MoveNext()) yield return 0;
    }

    static IEnumerator<int> Calm(Theme t, Bench b)
    {
        int beat = Beat(t), bar = beat * 4;
        for (int n = 0; n < CalmBars; n++)
        {
            int chord = t.chords[n % 8];
            // Close voicing: each chord tone in the octave above the bass.
            for (int v = 0; v < 3; v++)
            {
                float f = Hz(12 + Note(t, (chord + v * 2) % 7));
                for (int side = -1; side <= 1; side += 2)
                {
                    b.Sustain(t.pad, f * (1f + side * 0.0022f), n * bar, bar + beat, 0.16f, side * 0.7f, beat * 1.4f, beat * 1.6f);
                    yield return 0;
                }
            }
            b.Sustain(Voice.Strings, Hz(Note(t, chord > 3 ? chord - 7 : chord)), n * bar, bar + beat / 2, 0.2f, 0f, beat, beat);
            yield return 0;

            if (t.pick != Voice.None)
                for (int s = 0; s < 8; s++)
                {
                    if (b.Chance() > t.picks * (s % 4 == 0 ? 1.5f : 1f)) continue;
                    int d = chord + 2 * b.Pick(4);
                    while (Array.IndexOf(t.tune, d % 7) < 0) d++;
                    b.Strike(t.pick, Hz(24 + Note(t, d)), n * bar + s * beat / 2, 0.2f + 0.1f * b.Chance(), b.Chance() * 1.2f - 0.6f);
                    yield return 0;
                }

            if (t.run)
            {
                // Up the chord and back in sixteenths, out of the haze and into it again.
                int six = beat / 4;
                for (int s = 0; s < 16; s++)
                {
                    float swell = 0.5f - 0.5f * (float)Math.Cos((n * 16 + s) * 2.0 * Math.PI / (CalmBars * 8));
                    if (swell < 0.06f) continue;
                    int k = s % 8 < 5 ? s % 8 : 8 - s % 8;
                    b.Sustain(Voice.Synth, Hz(12 + Note(t, chord + k * 2)), n * bar + s * six, six, 0.085f * swell * (s % 4 == 0 ? 1.4f : 1f),
                              (float)Math.Sin(s * 0.8 + n) * 0.6f, six * 0.05f, six * 2.2f);
                    if (s % 4 == 3) yield return 0;
                }
            }

            if (t.forge)
                for (int s = 0; s < 4; s++)
                {
                    b.Drum(Drums.Tom, n * bar + s * beat, s == 0 ? 0.5f : 0.22f, 0f);
                    if (s == 2 || s == 3 && n % 4 == 3) b.Drum(Drums.Metal, n * bar + s * beat, 0.2f, s == 2 ? -0.5f : 0.5f);
                    yield return 0;
                }
        }

        if (t.key == "MENU") // the game's own tune, twice: horn, then with a choir over it
        {
            for (int pass = 0; pass < 2; pass++)
            {
                int at = pass * 8 * bar;
                for (int i = 0; i + 1 < Anthem.Length; i += 2)
                {
                    int len = (int)(Anthem[i + 1] * beat);
                    float f = Hz(12 + Note(t, (int)Anthem[i]));
                    b.Sustain(t.lead, f, at, len + beat / 5, 0.3f, -0.15f, beat * 0.12f, beat * 0.4f);
                    if (pass == 1) b.Sustain(Voice.Choir, f * 2f, at, len + beat / 4, 0.13f, 0.3f, beat * 0.3f, beat * 0.6f);
                    at += len;
                    yield return 0;
                }
            }
        }
        else if (t.lead != Voice.None)
        {
            // Phrases of two bars, mostly by step, landing on the chord.
            int at = 7; // degree
            for (int n = 2; n < CalmBars - 1; n += 2)
            {
                if (b.Chance() > t.notes + 0.25f) continue;
                int time = n * bar, end = (n + 2) * bar - beat;
                while (time < end)
                {
                    int chord = t.chords[time / bar % 8];
                    bool strong = time % (beat * 2) == 0;
                    int len = strong ? (b.Chance() < 0.55f ? beat * 2 : beat + beat / 2) : beat / 2 * (1 + b.Pick(2));
                    len = Math.Min(len, end - time);
                    at += b.Pick(5) - 2;
                    if (at > 11) at -= 3; else if (at < 4) at += 3;
                    if (strong) at = Nearest(at, d => (d - chord + 14) % 7 % 2 == 0 && (d - chord + 14) % 7 < 6 && Array.IndexOf(t.tune, d % 7) >= 0);
                    else at = Nearest(at, d => Array.IndexOf(t.tune, d % 7) >= 0);
                    b.Sustain(t.lead, Hz(12 + Note(t, at)), time, len + beat / 5, 0.22f, 0.2f, beat * 0.15f, beat * 0.5f);
                    time += len;
                    if (b.Chance() > t.notes + 0.3f) time += beat - time % beat;
                    yield return 0;
                }
            }
        }
    }

    // Degree, beats. Rising fifth, then the octave: Boss() builds on the same shape.
    static readonly float[] Anthem =
    {
        0, 1.5f, 4, 0.5f, 4, 2,   5, 1, 4, 1, 2, 2,   6, 1.5f, 4, 0.5f, 2, 2,   3, 1, 2, 1, 1, 2,
        0, 1.5f, 4, 0.5f, 7, 2,   9, 1, 7, 1, 5, 2,   7, 1.5f, 5, 0.5f, 3, 2,   4, 4,
    };
    public static float AnthemBeats { get { float n = 0f; for (int i = 1; i < Anthem.Length; i += 2) n += Anthem[i]; return n; } }

    static int Nearest(int d, Func<int, bool> ok)
    {
        for (int i = 0; i < 7; i++) { if (ok(d - i)) return d - i; if (ok(d + i)) return d + i; }
        return d;
    }

    static IEnumerator<int> Fight(Theme t, Bench b)
    {
        int beat = Beat(t), bar = beat * 4, six = beat / 4;
        // Which sixteenths the strings lean on; one pattern a theme.
        int[] lean = t.seed % 2 == 0 ? new[] { 0, 3, 6, 10, 12 } : new[] { 0, 4, 7, 10, 14 };
        for (int n = 0; n < FightBars; n++)
        {
            int chord = t.chords[n], low = chord > 3 ? chord - 7 : chord;
            for (int s = 0; s < 16; s++)
            {
                int at = n * bar + s * six;
                bool hard = Array.IndexOf(lean, s) >= 0;
                if (s % 2 == 0) b.Sustain(Voice.Brass, Hz(Note(t, low) - (t.root > 40 ? 12 : 0)), at, (int)(six * 1.7f), hard ? 0.4f : 0.26f, 0f, six * 0.08f, six * 0.5f);
                int d = chord + (s % 4 == 1 ? 2 : s % 4 == 3 ? 4 : hard ? 7 : 0);
                b.Sustain(Voice.Strings, Hz(12 + Note(t, d)), at, six, hard ? 0.34f : 0.17f, s % 2 == 0 ? -0.5f : 0.5f, six * 0.12f, six * 0.6f);
                if (s == 0 || s == 6 || s == 10) b.Drum(Drums.Kick, at, s == 0 ? 0.95f : 0.7f, 0f);
                if (s == 4 || s == 12) b.Drum(Drums.Snare, at, 0.5f, 0.1f);
                if (n % 4 == 3 && s >= 12) b.Drum(Drums.Tom, at, 0.4f + 0.1f * (s - 12), (s - 13.5f) * 0.3f);
                b.Drum(Drums.Hat, at, s % 4 == 2 ? 0.16f : 0.07f, 0.35f);
                yield return 0;
            }
        }
    }

    static IEnumerator<int> Boss(Theme t, Bench b)
    {
        int beat = Beat(t), bar = beat * 4;
        for (int n = 0; n < FightBars; n++)
        {
            int chord = t.chords[n], low = chord > 3 ? chord - 7 : chord, at = n * bar;
            int[] shape = { 0, 4, 7 };
            float[] beats = { 1.5f, 0.5f, 2f };
            for (int i = 0; i < 3; i++)
            {
                int len = (int)(beats[i] * beat);
                float f = Hz(12 + Note(t, low + shape[i]));
                for (int side = -1; side <= 1; side += 2)
                    b.Sustain(Voice.Brass, f * (1f + side * 0.003f), at, len + beat / 6, 0.32f, side * 0.4f, beat * 0.06f, beat * 0.3f);
                b.Sustain(Voice.Brass, f * 0.5f, at, len, 0.3f, 0f, beat * 0.06f, beat * 0.3f);
                at += len;
                yield return 0;
            }
            for (int v = 0; v < 3; v++)
            {
                b.Sustain(Voice.Choir, Hz(24 + Note(t, (chord + v * 2) % 7)), n * bar, bar, 0.11f, v - 1f, beat * 0.4f, beat);
                yield return 0;
            }
            for (int s = 0; s < 8; s++)
            {
                if (s % 4 == 0) b.Drum(Drums.Kick, n * bar + s * beat / 2, 1f, 0f);
                b.Drum(Drums.Tom, n * bar + s * beat / 2, s % 3 == 0 ? 0.7f : 0.35f, s % 2 == 0 ? -0.35f : 0.35f);
                yield return 0;
            }
            if (n % 2 == 0) b.Drum(Drums.Metal, n * bar, 0.35f, 0.4f);
        }
    }

    // A small hall. The loop goes through twice: once to fill the hall with its
    // own tail, once to keep.
    static IEnumerator<int> Echo(float[] mix, float wet, float feed)
    {
        int[] size = { 1117, 1373, 1601, 1867 };
        var line = new float[4][];
        for (int i = 0; i < 4; i++) line[i] = new float[size[i]];
        float[] damp = new float[4];
        int[] at = new int[4];
        float[] o = new float[4];
        int n = mix.Length / 2, warm = Math.Min(n, Rate * 5);
        for (int k = -warm; k < n; k++)
        {
            int i = (k < 0 ? k + n : k) * 2;
            float dry = (mix[i] + mix[i + 1]) * 0.35f, sum = 0f;
            for (int j = 0; j < 4; j++) { o[j] = line[j][at[j]]; sum += o[j]; }
            sum *= 0.5f;
            for (int j = 0; j < 4; j++)
            {
                damp[j] += (o[j] - sum - damp[j]) * 0.6f;
                line[j][at[j]] = dry + damp[j] * feed;
                if (++at[j] >= size[j]) at[j] = 0;
            }
            if (k >= 0)
            {
                mix[i] += (o[0] + o[2]) * wet;
                mix[i + 1] += (o[1] + o[3]) * wet;
            }
            if ((k & 4095) == 0) yield return 0;
        }
    }

    // Every layer to the same loudness, with a soft ceiling.
    static IEnumerator<int> Level(float[] mix, float loud)
    {
        double sum = 0.0;
        for (int i = 0; i < mix.Length; i++) { sum += mix[i] * mix[i]; if ((i & 65535) == 0) yield return 0; }
        float gain = loud / (float)Math.Sqrt(sum / mix.Length + 1e-9);
        for (int i = 0; i < mix.Length; i++)
        {
            float x = mix[i] * gain, a = x < 0f ? -x : x;
            if (a > 0.5f) x = (x < 0f ? -1f : 1f) * (0.5f + 0.45f * (1f - 1f / (1f + (a - 0.5f) / 0.45f)));
            mix[i] = x;
            if ((i & 32767) == 0) yield return 0;
        }
    }

    // ── Instruments ──────────────────────────────────────────────────────────

    enum Drums { Kick, Snare, Tom, Hat, Metal }

    class Bench
    {
        readonly float[] mix;
        readonly int frames;
        readonly Random rng;
        uint noise = 22222;

        public Bench(float[] m, int seed) { mix = m; frames = m.Length / 2; rng = new Random(seed); }
        public float Chance() => (float)rng.NextDouble();
        public int Pick(int n) => rng.Next(n);
        float Noise() { noise = unchecked(noise * 1664525 + 1013904223); return (int)noise / 2147483648f; }

        void Pan(float pan, float amp, out float l, out float r)
        {
            double a = (Math.Max(-1f, Math.Min(1f, pan)) + 1.0) * Math.PI / 4.0;
            l = amp * (float)Math.Cos(a); r = amp * (float)Math.Sin(a);
        }

        // Anything held: a wave read from a table, shaped by its attack and release.
        public void Sustain(Voice v, float hz, int start, int length, float amp, float pan, float attack, float release)
        {
            if (v == Voice.None) return;
            float[] wave = Wave(v, hz);
            float l, r;
            Pan(pan, amp, out l, out r);
            int total = length + (int)release, at = start % frames;
            float phase = Chance() * Size, step = hz * Size / Rate;
            float shake = v == Voice.Flute ? 0.006f : v == Voice.Choir ? 0.005f : v == Voice.Brass ? 0.002f : 0.0012f;
            float rate = v == Voice.Glass || v == Voice.Strings ? 0.7f : 5.1f;
            float up = 1f / Math.Max(1f, attack), down = 1f / Math.Max(1f, release), bend = 1f;
            for (int i = 0; i < total; i++)
            {
                if ((i & 63) == 0) // the pitch only wavers slowly
                    bend = 1f + shake * (float)Math.Sin(i * (2.0 * Math.PI) * rate / Rate) * Math.Min(1f, i / (Rate * 0.35f));
                float env = i * up;
                if (env > 1f) env = 1f;
                if (i > length) env *= 1f - (i - length) * down;
                env = env * env * (3f - 2f * env);
                int p = (int)phase;
                float x = wave[p] + (wave[p + 1] - wave[p]) * (phase - p);
                x *= env;
                mix[at * 2] += x * l;
                mix[at * 2 + 1] += x * r;
                phase += step * bend;
                if (phase >= Size) phase -= Size;
                if (++at >= frames) at = 0;
            }
        }

        public void Strike(Voice v, float hz, int start, float amp, float pan)
        {
            float l, r;
            Pan(pan, amp, out l, out r);
            int at = start % frames;
            if (v == Voice.Pluck) // a burst of noise going round a string
            {
                float period = Rate / hz - 0.5f;
                int n = (int)period;
                float slip = period - n, last = 0f;
                var str = new float[n + 1];
                float soft = 0f;
                for (int i = 0; i <= n; i++) { soft += (Noise() - soft) * 0.6f; str[i] = soft * 1.6f; }
                int len = Rate * 5 / 2;
                for (int i = 0, p = 0; i < len; i++)
                {
                    int q = p + 1 > n ? 0 : p + 1;
                    float x = str[p] * slip + str[q] * (1f - slip);
                    str[p] = (x + last) * 0.4985f;
                    last = x;
                    p = q;
                    float fade = i > len - 2000 ? (len - i) / 2000f : 1f;
                    mix[at * 2] += x * l * fade;
                    mix[at * 2 + 1] += x * r * fade;
                    if (++at >= frames) at = 0;
                }
                return;
            }
            // A bell: a few partials, the high ones dying first.
            float[] sine = Wave(Voice.None, hz);
            float[] ratio = { 1f, 2.004f, 3.01f, 5.42f }, part = { 1f, 0.35f, 0.18f, 0.1f }, die = { 1.6f, 2.6f, 4.5f, 9f };
            for (int k = 0; k < 4; k++)
            {
                float f = hz * ratio[k];
                if (f > Rate * 0.45f) break;
                float phase = 0f, step = f * Size / Rate, a = part[k] * 0.8f, fall = (float)Math.Exp(-die[k] / Rate);
                int len = (int)(Rate * 6.5f / die[k]), to = start % frames;
                for (int i = 0; i < len; i++)
                {
                    int p = (int)phase;
                    float x = sine[p] * a * (i < 40 ? i / 40f : 1f);
                    a *= fall;
                    mix[to * 2] += x * l;
                    mix[to * 2 + 1] += x * r;
                    phase += step;
                    if (phase >= Size) phase -= Size;
                    if (++to >= frames) to = 0;
                }
            }
        }

        public void Drum(Drums d, int start, float amp, float pan)
        {
            float l, r;
            Pan(pan, amp, out l, out r);
            int at = start % frames;
            int len = (int)(Rate * (d == Drums.Kick ? 0.4f : d == Drums.Snare ? 0.28f : d == Drums.Tom ? 0.5f : d == Drums.Hat ? 0.06f : 1.4f));
            double phase = 0.0;
            float low = 0f;
            for (int i = 0; i < len; i++)
            {
                float s = i / (float)Rate, x, n = d == Drums.Kick || d == Drums.Metal ? 0f : Noise();
                switch (d)
                {
                    case Drums.Kick:
                        phase += (46.0 + 110.0 * Math.Exp(-s * 32f)) / Rate;
                        x = (float)Math.Sin(phase * 2.0 * Math.PI) * (float)Math.Exp(-s * 9f) * 1.3f;
                        break;
                    case Drums.Tom:
                        phase += (82.0 + 60.0 * Math.Exp(-s * 18f)) / Rate;
                        low += (n - low) * 0.12f;
                        x = ((float)Math.Sin(phase * 2.0 * Math.PI) + low * 0.8f) * (float)Math.Exp(-s * 8f);
                        break;
                    case Drums.Snare:
                        phase += 185.0 / Rate;
                        low += (n - low) * 0.55f;
                        x = low * (float)Math.Exp(-s * 17f) + (float)Math.Sin(phase * 2.0 * Math.PI) * (float)Math.Exp(-s * 26f) * 0.5f;
                        break;
                    case Drums.Hat:
                        x = (n - low) * (float)Math.Exp(-s * 75f);
                        low = n;
                        break;
                    default: // struck plate
                        x = (float)(Math.Sin(s * 2.0 * Math.PI * 523.0) + 0.7 * Math.Sin(s * 2.0 * Math.PI * 847.0)
                            + 0.5 * Math.Sin(s * 2.0 * Math.PI * 1411.0)) * 0.45f * (float)Math.Exp(-s * 5f);
                        break;
                }
                if (i < 24) x *= i / 24f;
                if (i > len - 200) x *= (len - i) / 200f;
                mix[at * 2] += x * l;
                mix[at * 2 + 1] += x * r;
                if (++at >= frames) at = 0;
            }
        }
    }

    // One cycle of each voice, with only the harmonics that fit under the
    // sample rate at that pitch (anything above folds back as a whine).
    const int Size = 2048;
    static readonly Dictionary<int, float[]> waves = new Dictionary<int, float[]>();

    static float[] Wave(Voice v, float hz)
    {
        int most = 1;
        while (most < 16 && most * 2 * hz < Rate * 0.42f) most *= 2;
        float[] w;
        if (waves.TryGetValue((int)v * 32 + most, out w)) return w;
        w = new float[Size + 1];
        double power = 0.0;
        for (int h = 1; h <= most; h++)
        {
            double a = Part(v, h);
            if (a == 0.0) continue;
            power += a * a;
            for (int i = 0; i <= Size; i++) w[i] += (float)(a * Math.Sin(2.0 * Math.PI * h * i / Size + h * h * 0.7));
        }
        float level = 1f / (float)Math.Sqrt(power);
        for (int i = 0; i <= Size; i++) w[i] *= level;
        waves[(int)v * 32 + most] = w;
        return w;
    }

    static double Part(Voice v, int h)
    {
        switch (v)
        {
            case Voice.Strings: return Math.Pow(h, -1.35);
            case Voice.Brass:   return h < 4 ? 1.0 / Math.Sqrt(h) : 1.4 * Math.Pow(h, -1.25);
            case Voice.Synth:   return h < 7 ? 1.0 / h : 0.0;
            case Voice.Choir:   return h == 1 ? 1.0 : h == 2 ? 0.75 : h == 3 ? 0.4 : h == 4 ? 0.22 : h < 8 ? 0.07 : 0.0;
            case Voice.Glass:   return h == 1 ? 1.0 : h == 2 ? 0.3 : h == 4 ? 0.16 : h == 6 ? 0.06 : 0.0;
            case Voice.Flute:   return h == 1 ? 1.0 : h == 2 ? 0.42 : h == 3 ? 0.24 : h == 4 ? 0.08 : h == 5 ? 0.05 : 0.0;
            default:            return h == 1 ? 1.0 : 0.0;
        }
    }
}
