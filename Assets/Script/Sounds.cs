using System;

// Every sound effect, drawn by arithmetic: no recordings, no Unity in here, so
// Validate.cs can make them all and measure them. SFX.cs plays them.
//
// The loud ones are built the way sound designers build them: a sharp onset, a
// body, a thump underneath and a tail. `take` gives a slightly different one of
// the same thing, so a burst of fire isn't one sample hammered over and over.
public static class Sounds
{
    public const int Rate = 44100;

    // How many different takes are worth having.
    public static int Takes(SFX.Id id)
    {
        switch (id)
        {
            case SFX.Id.Laser: case SFX.Id.Step: return 4;
            case SFX.Id.Cannon: case SFX.Id.Hit: case SFX.Id.Boom: case SFX.Id.BigBoom:
            case SFX.Id.Zap: case SFX.Id.Rock: return 3;
            default: return 1;
        }
    }

    public static bool Loops(SFX.Id id) => id == SFX.Id.Hum || id == SFX.Id.Rush || id == SFX.Id.Wind || id == SFX.Id.Beam;

    public static float[] Make(SFX.Id id, int take)
    {
        var p = new Pen((int)id * 97 + take * 13 + 5);
        float v = take == 0 ? 1f : 1f + (p.Next() - 0.5f) * 0.14f; // this take's own pitch
        switch (id)
        {
            case SFX.Id.Laser:
                p.Start(0.34f);
                p.Hiss(0f, 0.012f, 9000f, 5000f, 400f, 0.7f);
                p.Tone(0f, 0.17f, 1650f * v, 240f * v, 22f, 0.75f, 1.5f, 1.8f);
                p.Tone(0f, 0.12f, 210f * v, 70f, 26f, 0.6f);
                p.Hiss(0.01f, 0.32f, 3800f * v, 500f, 13f, 0.3f);
                return p.Done(0.8f);

            case SFX.Id.Cannon:
                p.Start(0.95f);
                p.Hiss(0f, 0.02f, 8000f, 3000f, 220f, 0.9f);
                p.Tone(0f, 0.42f, 620f * v, 70f * v, 9f, 0.6f, 0.5f, 2.4f);
                p.Tone(0f, 0.5f, 150f * v, 36f, 7f, 1.1f);
                p.Hiss(0.015f, 0.9f, 2600f * v, 160f, 5.5f, 0.7f);
                return p.Done(0.92f);

            case SFX.Id.Missile: // a cough, then the motor catches and leaves
                p.Start(1.15f);
                p.Tone(0f, 0.12f, 130f, 55f, 20f, 0.7f);
                p.Swell(0.03f, 1.1f, 700f, 5200f, 0.09f, 2.6f, 0.8f);
                p.Tone(0.03f, 1f, 90f, 240f, 3f, 0.35f, 0.5f, 3f);
                return p.Done(0.85f);

            case SFX.Id.Flare: // three charges out of the rack, fizzing
                p.Start(0.8f);
                for (int i = 0; i < 3; i++)
                {
                    p.Tone(i * 0.075f, 0.09f, 420f - i * 40f, 120f, 34f, 0.6f);
                    p.Hiss(i * 0.075f, 0.5f, 7000f, 2500f, 7f, 0.35f);
                }
                return p.Done(0.75f);

            case SFX.Id.Hit: // plate struck by something hot
                p.Start(0.3f);
                p.Hiss(0f, 0.05f, 9000f, 2500f, 70f, 0.9f);
                foreach (float r in new[] { 1f, 1.58f, 2.37f, 3.46f }) p.Tone(0f, 0.28f, 330f * v * r, 322f * v * r, 13f + 5f * r, 0.36f / r);
                p.Tone(0f, 0.1f, 170f, 80f, 30f, 0.5f);
                return p.Done(0.8f);

            case SFX.Id.Mark: // your shot landed: heard in every fight, so small and dry
                p.Start(0.07f);
                p.Tone(0f, 0.06f, 1760f, 1760f, 62f, 0.5f);
                p.Tone(0f, 0.04f, 2637f, 2637f, 90f, 0.25f);
                return p.Done(0.5f);

            case SFX.Id.Hurt: // felt through the seat
                p.Start(0.45f);
                p.Tone(0f, 0.4f, 120f, 42f, 9f, 1f);
                p.Hiss(0f, 0.25f, 1400f, 200f, 15f, 0.55f);
                for (int i = 0; i < 6; i++) p.Tone(0.04f + i * 0.035f, 0.03f, 500f + 260f * p.Next(), 380f, 90f, 0.16f);
                return p.Done(0.85f);

            case SFX.Id.Zap: // a shield taking it
                p.Start(0.42f);
                p.Tone(0f, 0.4f, 880f * v, 560f * v, 11f, 0.5f, 1.41f, 2.6f);
                p.Tone(0f, 0.4f, 1320f * v, 1280f * v, 9f, 0.22f);
                p.Hiss(0f, 0.1f, 9000f, 3000f, 40f, 0.35f);
                return p.Done(0.65f);

            case SFX.Id.ShieldUp:
                p.Start(0.7f);
                p.Tone(0f, 0.68f, 220f, 440f, 2.6f, 0.4f, 1f, 1.2f, 0.12f);
                p.Tone(0.1f, 0.58f, 440f, 880f, 3f, 0.25f, 0f, 0f, 0.12f);
                return p.Done(0.55f);

            case SFX.Id.ShieldDown:
                p.Start(0.75f);
                p.Tone(0f, 0.6f, 620f, 90f, 4f, 0.6f, 1.5f, 2.2f);
                p.Hiss(0f, 0.7f, 5000f, 200f, 6f, 0.45f);
                p.Tone(0f, 0.3f, 100f, 45f, 9f, 0.8f);
                return p.Done(0.8f);

            case SFX.Id.Boom:
                p.Start(1.5f);
                Blast(p, v, 1.45f, 5f, 0.9f);
                return p.Done(0.95f);

            case SFX.Id.BigBoom:
                p.Start(2.8f);
                Blast(p, 0.72f * v, 2.75f, 2.6f, 1.3f);
                p.Tone(0.06f, 1.6f, 58f, 27f, 2.4f, 0.9f);
                for (int i = 0; i < 16; i++) // what comes down afterwards
                    p.Hiss(0.35f + i * 0.13f + 0.09f * p.Next(), 0.12f, 1600f * (0.5f + p.Next()), 300f, 30f, 0.3f * (1f - i / 20f));
                return p.Done(0.97f);

            case SFX.Id.Rubble: // a building's worth of stone and steel settling
                p.Start(2.6f);
                p.Swell(0f, 2.55f, 420f, 160f, 0.25f, 1.7f, 0.8f);
                for (int i = 0; i < 44; i++)
                {
                    float at = 2.2f * p.Next() * p.Next(), big = p.Next();
                    p.Hiss(at, 0.16f, 900f + 2600f * (1f - big), 200f, 26f, 0.25f + 0.35f * big);
                    if (big > 0.6f) p.Tone(at, 0.14f, 150f * (1.4f - big * 0.6f), 60f, 24f, 0.4f);
                    if (big < 0.15f) p.Tone(at, 0.4f, 500f + 900f * p.Next(), 480f, 12f, 0.1f); // a girder rings
                }
                return p.Done(0.9f);

            case SFX.Id.Rock:
                p.Start(0.8f);
                p.Hiss(0f, 0.04f, 9000f, 2500f, 90f, 1f);
                p.Tone(0f, 0.25f, 140f * v, 55f, 13f, 0.8f);
                for (int i = 0; i < 14; i++) p.Hiss(0.02f + 0.6f * p.Next() * p.Next(), 0.09f, 2600f * v * (0.4f + p.Next()), 500f, 42f, 0.5f);
                return p.Done(0.85f);

            // ── The cockpit. All in D, like the title music, so nothing clashes. ──
            case SFX.Id.Click:
                p.Start(0.06f);
                p.Tone(0f, 0.05f, 1175f, 1100f, 75f, 0.5f);
                p.Hiss(0f, 0.008f, 7000f, 5000f, 500f, 0.3f);
                return p.Done(0.42f);
            case SFX.Id.Confirm:
                p.Start(0.4f);
                p.Bell(0f, 880f, 0.4f, 12f);
                p.Bell(0.075f, 1175f, 0.5f, 10f);
                return p.Done(0.5f);
            case SFX.Id.Deny:
                p.Start(0.26f);
                p.Tone(0f, 0.1f, 196f, 190f, 9f, 0.5f, 1f, 1.6f);
                p.Tone(0.12f, 0.13f, 147f, 140f, 11f, 0.5f, 1f, 1.6f);
                return p.Done(0.5f);
            case SFX.Id.Coin:
                p.Start(0.5f);
                p.Bell(0f, 1760f, 0.35f, 13f);
                p.Bell(0.06f, 2349f, 0.4f, 9f);
                return p.Done(0.45f);
            case SFX.Id.Lock:
                p.Start(0.14f);
                p.Tone(0f, 0.05f, 1568f, 1568f, 25f, 0.4f, 1f, 0.5f);
                p.Tone(0.065f, 0.06f, 2093f, 2093f, 25f, 0.4f, 1f, 0.5f);
                return p.Done(0.4f);
            case SFX.Id.Alert: // a missile: has to cut through everything
                p.Start(0.09f);
                p.Tone(0f, 0.085f, 1480f, 1480f, 10f, 0.5f, 1f, 1.4f);
                return p.Done(0.62f);
            case SFX.Id.Radio: // the channel opens
                p.Start(0.17f);
                p.Hiss(0f, 0.09f, 3200f, 2200f, 22f, 0.35f);
                p.Tone(0.045f, 0.1f, 988f, 988f, 30f, 0.35f);
                return p.Done(0.35f);
            case SFX.Id.Level:
                p.Start(1.7f);
                float[] up = { 587.3f, 740f, 880f, 1174.7f };
                for (int i = 0; i < 4; i++) p.Bell(i * 0.1f, up[i], 0.4f, 4.5f);
                for (int i = 0; i < 3; i++) p.Tone(0.3f, 1.3f, up[i] * 0.5f, up[i] * 0.5f, 2.6f, 0.16f, 1f, 0.8f, 0.05f);
                return p.Done(0.7f);
            case SFX.Id.Fanfare: // a mission done: the anthem's fifth and octave, then home in the major
                p.Start(3f);
                float[,] horn = { { 0f, 0.3f, 293.7f }, { 0.3f, 0.14f, 440f }, { 0.45f, 2.4f, 587.3f }, { 0.45f, 2.4f, 370f }, { 0.45f, 2.4f, 440f }, { 0.45f, 2.4f, 146.8f } };
                for (int i = 0; i < 6; i++)
                {
                    p.Tone(horn[i, 0], horn[i, 1] + 0.1f, horn[i, 2] * 1.002f, horn[i, 2] * 1.002f, i < 2 ? 3f : 1.5f, 0.3f, 1f, 1.7f, 0.03f);
                    p.Tone(horn[i, 0], horn[i, 1] + 0.1f, horn[i, 2] * 0.997f, horn[i, 2] * 0.997f, i < 2 ? 3f : 1.5f, 0.2f, 2f, 0.8f, 0.04f);
                }
                p.Tone(0.45f, 0.5f, 110f, 50f, 7f, 0.6f);
                return p.Done(0.75f);

            // ── Going places ──
            case SFX.Id.Warp:
                p.Start(0.9f);
                p.Swell(0f, 0.88f, 500f, 6500f, 0.5f, 5f, 0.5f);
                p.Tone(0f, 0.85f, 130f, 1050f, 1.6f, 0.4f, 1.01f, 1.5f, 0.35f);
                p.Tone(0f, 0.85f, 65f, 180f, 2f, 0.5f, 0f, 0f, 0.2f);
                return p.Done(0.75f);
            case SFX.Id.Jump: // through a gate, or down through the clouds
                p.Start(2.4f);
                p.Swell(0f, 2.35f, 300f, 4200f, 0.8f, 1.9f, 0.7f);
                p.Tone(0f, 2.2f, 48f, 96f, 1.1f, 0.8f, 0f, 0f, 0.5f);
                foreach (float r in new[] { 1f, 1.5f, 2f, 3f }) p.Tone(0.2f, 2.1f, 146.8f * r, 293.7f * r, 1.4f, 0.16f, 1.005f, 1f, 0.6f);
                return p.Done(0.85f);
            case SFX.Id.Blink: // drawn in, gone, back
                p.Start(0.5f);
                p.Swell(0f, 0.12f, 1200f, 8000f, 0.1f, 40f, 0.7f);
                p.Tone(0f, 0.12f, 300f, 2400f, 1f, 0.35f, 0f, 0f, 0.09f);
                p.Tone(0.13f, 0.34f, 1900f, 110f, 11f, 0.7f, 0.5f, 2f);
                p.Tone(0.13f, 0.2f, 120f, 45f, 14f, 0.8f);
                return p.Done(0.8f);
            case SFX.Id.Dodge: // all the jets on one side, a hard cough of gas
                p.Start(0.42f);
                p.Hiss(0f, 0.4f, 6500f, 700f, 11f, 0.9f);
                p.Tone(0f, 0.16f, 190f, 60f, 18f, 0.8f);
                p.Hiss(0.05f, 0.3f, 2200f, 900f, 9f, 0.4f);
                return p.Done(0.8f);
            case SFX.Id.Clank: // a clamp, a hatch, landing legs
                p.Start(0.5f);
                p.Tone(0f, 0.2f, 130f, 62f, 17f, 0.9f);
                foreach (float r in new[] { 1f, 1.83f, 2.71f }) p.Tone(0.004f, 0.45f, 236f * r, 233f * r, 9f + 4f * r, 0.28f / r);
                p.Hiss(0f, 0.03f, 5000f, 1500f, 120f, 0.6f);
                p.Hiss(0.09f, 0.3f, 4200f, 2800f, 12f, 0.12f); // air let go
                return p.Done(0.75f);
            case SFX.Id.Place:
                p.Start(0.2f);
                p.Tone(0f, 0.09f, 190f, 95f, 32f, 0.8f);
                p.Tone(0.012f, 0.16f, 587f, 587f, 24f, 0.3f);
                p.Hiss(0f, 0.012f, 7000f, 3000f, 300f, 0.5f);
                return p.Done(0.6f);
            case SFX.Id.Step:
                p.Start(0.15f);
                p.Hiss(0f, 0.09f, 1300f * v, 350f, 38f, 0.8f);
                p.Tone(0f, 0.07f, 105f * v, 62f, 42f, 0.7f);
                p.Hiss(0.035f + 0.015f * p.Next(), 0.08f, 2600f * v, 900f, 48f, 0.25f);
                return p.Done(0.5f);
            case SFX.Id.Klaxon:
                p.Start(0.62f);
                p.Tone(0f, 0.28f, 440f, 440f, 1.2f, 0.5f, 1f, 2.4f, 0.01f);
                p.Tone(0.3f, 0.3f, 349f, 349f, 1.6f, 0.5f, 1f, 2.4f, 0.01f);
                return p.Done(0.7f);

            case SFX.Id.Gather: // something small dropped in a tin cup: D and the A over it
                p.Start(0.42f);
                p.Tone(0f, 0.4f, 1174.7f, 1174.7f, 13f, 0.5f);
                p.Tone(0.012f, 0.3f, 1760f, 1760f, 20f, 0.24f);
                p.Tone(0f, 0.36f, 587.3f, 587.3f, 11f, 0.3f);
                p.Hiss(0f, 0.012f, 6000f, 3000f, 260f, 0.12f);
                return p.Done(0.5f);

            // ── Loops ──
            case SFX.Id.Hum: return Hum();
            case SFX.Id.Rush: return p.Bed(3f, 0.28f, 0.02f, 0.10f, 3);
            case SFX.Id.Wind: return p.Bed(9f, 0.055f, 0.012f, 0.55f, 2);

            case SFX.Id.Beam: return p.Bed(1.5f, 0.42f, 0.16f, 0.05f, 2); // air burning
            case SFX.Id.Web: // a wet slap and threads pulling tight
                p.Start(0.5f);
                p.Hiss(0f, 0.09f, 5200f * v, 900f, 40f, 0.9f);
                for (int i = 0; i < 4; i++) p.Tone(0.03f + i * 0.045f, 0.16f, 300f * v + i * 130f, 520f * v + i * 170f, 20f, 0.4f, 1.41f, 1.2f);
                return p.Done(0.8f);
            case SFX.Id.Hook: // a line paid out, then the claw shuts
                p.Start(0.6f);
                p.Swell(0f, 0.3f, 1800f, 6500f, 0.02f, 7f, 0.5f);
                p.Tone(0f, 0.28f, 190f, 760f, 6f, 0.5f, 2f, 1.5f);
                p.Tone(0.27f, 0.2f, 940f, 900f, 24f, 0.6f, 2.76f, 1.4f);
                p.Hiss(0.27f, 0.04f, 8000f, 3000f, 90f, 0.7f);
                return p.Done(0.85f);
            case SFX.Id.Legs: // a pump, the legs running out, and the lock
                p.Start(0.75f);
                p.Tone(0f, 0.5f, 150f, 268f, 1.2f, 0.32f, 2.02f, 0.9f, 0.05f);
                p.Swell(0f, 0.5f, 900f, 2600f, 0.06f, 2f, 0.26f);
                p.Tone(0.5f, 0.16f, 140f, 66f, 22f, 0.9f);
                p.Tone(0.5f, 0.22f, 410f, 402f, 20f, 0.26f, 2.76f, 1.1f);
                p.Hiss(0.5f, 0.03f, 5200f, 1600f, 110f, 0.55f);
                return p.Done(0.7f);
            case SFX.Id.Pulse: // the floor drops out
                p.Start(1.2f);
                p.Tone(0f, 1.1f, 210f, 30f, 3.6f, 1.2f);
                p.Tone(0f, 0.5f, 900f, 90f, 9f, 0.4f, 0.5f, 2.5f);
                p.Swell(0f, 1.1f, 4200f, 180f, 0.012f, 5f, 0.6f);
                return p.Done(0.92f);
            default: p.Start(0.1f); return p.Done(0.1f);
        }
    }

    static void Blast(Pen p, float v, float length, float decay, float weight)
    {
        p.Hiss(0f, 0.03f, 11000f, 4000f, 120f, 1f);
        p.Tone(0f, length * 0.6f, 135f * v, 34f, decay * 1.5f, weight);
        p.Hiss(0.005f, length * 0.98f, 3400f * v, 110f, decay, 1.1f);
        p.Hiss(0.03f, length * 0.6f, 900f * v, 90f, decay * 1.2f, 0.9f);
        for (int i = 0; i < 9; i++) p.Hiss(0.06f + length * 0.5f * p.Next(), 0.05f, 5000f * (0.4f + p.Next()), 1200f, 70f, 0.22f);
    }

    static float[] Hum() // one second: whole cycles only, so it closes on itself
    {
        var d = new float[Rate];
        for (int i = 0; i < d.Length; i++)
        {
            double t = 2.0 * Math.PI * i / Rate;
            double beat = 1.0 + 0.14 * Math.Sin(3.0 * t) + 0.06 * Math.Sin(7.0 * t);
            d[i] = (float)((0.46 * Math.Sin(55.0 * t) + 0.2 * Math.Sin(110.0 * t + 0.6 * Math.Sin(2.0 * t)) + 0.15 * Math.Sin(111.0 * t)
                 + 0.12 * Math.Sin(165.0 * t) + 0.07 * Math.Sin(221.0 * t) + 0.05 * Math.Sin(331.0 * t)) * beat * 0.62);
        }
        return d;
    }

    // ── What the sounds are drawn with ───────────────────────────────────────

    class Pen
    {
        float[] d;
        readonly Random rng;
        uint noise;

        public Pen(int seed) { rng = new Random(seed); noise = (uint)seed * 7919u + 1u; }
        public float Next() => (float)rng.NextDouble();
        float White() { noise = unchecked(noise * 1664525 + 1013904223); return (int)noise / 2147483648f; }
        public void Start(float seconds) { d = new float[(int)(Rate * seconds)]; }

        // A pitch sliding from one note to another, dying away. `ratio`/`depth`
        // bend it with a second oscillator (FM): metal, buzz, electricity.
        public void Tone(float at, float dur, float f0, float f1, float decay, float amp, float ratio = 0f, float depth = 0f, float attack = 0.0015f)
        {
            int from = (int)(at * Rate), n = Math.Min((int)(dur * Rate), d.Length - from);
            double ph = 0.0, mod = 0.0;
            float f = f0, slide = (float)Math.Pow(f1 / f0, 1.0 / Math.Max(1, n)), level = amp, fall = (float)Math.Exp(-decay / Rate);
            int tail = Math.Min(n / 3, 500);
            for (int i = 0; i < n; i++)
            {
                f *= slide;
                level *= fall;
                double bent = 0.0;
                if (depth > 0f) { mod += f * ratio / Rate; bent = Math.Sin(mod * 2.0 * Math.PI) * depth * (level / amp); }
                ph += f / Rate;
                float up = i / (attack * Rate);
                d[from + i] += (float)Math.Sin(ph * 2.0 * Math.PI + bent) * level * (up < 1f ? up : 1f) * (i > n - tail ? (n - i) / (float)tail : 1f);
            }
        }

        // Noise through a filter that closes (or opens) as it dies.
        public void Hiss(float at, float dur, float cut0, float cut1, float decay, float amp) => Swell(at, dur, cut0, cut1, 0.001f, decay, amp);

        public void Swell(float at, float dur, float cut0, float cut1, float attack, float decay, float amp)
        {
            int from = (int)(at * Rate), n = Math.Min((int)(dur * Rate), d.Length - from);
            if (n <= 0) return;
            float cut = cut0, slide = (float)Math.Pow(cut1 / cut0, 1.0 / n), fall = (float)Math.Exp(-decay / Rate), level = amp, a = 0f, lp = 0f, lp2 = 0f;
            int tail = Math.Min(n / 3, 900);
            for (int i = 0; i < n; i++)
            {
                if ((i & 31) == 0) a = 1f - (float)Math.Exp(-2.0 * Math.PI * cut / Rate);
                cut *= slide;
                float up = i / (attack * Rate);
                if (up >= 1f) { up = 1f; level *= fall; }
                lp += (White() - lp) * a;
                lp2 += (lp - lp2) * a;
                // A low filter lets less through: make up for it.
                d[from + i] += lp2 * level * up * (1f + 1.1f / (float)Math.Sqrt(a + 0.004f)) * 0.55f * (i > n - tail ? (n - i) / (float)tail : 1f);
            }
        }

        public void Bell(float at, float hz, float amp, float decay)
        {
            float left = (d.Length - (int)(at * Rate)) / (float)Rate;
            Tone(at, left, hz, hz, decay, amp);
            Tone(at, left, hz * 2.003f, hz * 2.003f, decay * 1.7f, amp * 0.3f);
            Tone(at, Math.Min(left, 0.12f), hz * 4.1f, hz * 4.1f, decay * 4f, amp * 0.12f);
        }

        // Endless moving air: noise with slow swells, its end folded into its start.
        public float[] Bed(float seconds, float a, float low, float swell, int waves)
        {
            int n = (int)(Rate * seconds), fold = Rate / 2;
            var raw = new float[n + fold];
            float lp = 0f, lp2 = 0f, hp = 0f;
            for (int i = -4000; i < raw.Length; i++)
            {
                double t = 2.0 * Math.PI * i / n;
                float s = (float)(Math.Sin(waves * t) * 0.6 + Math.Sin((waves * 2 + 1) * t + 1.3) * 0.4); // whole waves: it meets itself
                float k = a * (1f + swell * s);
                lp += (White() - lp) * k;
                lp2 += (lp - lp2) * k;
                hp += (lp2 - hp) * low;
                if (i >= 0) raw[i] = (lp2 - hp) * (1f + swell * 0.8f * s);
            }
            d = new float[n];
            for (int i = 0; i < n; i++)
            {
                double w = i < fold ? i / (double)fold : 1.0;
                d[i] = i < fold ? (float)(raw[i] * Math.Sin(w * Math.PI / 2.0) + raw[n + i] * Math.Cos(w * Math.PI / 2.0)) : raw[i];
            }
            return Scale(0.7f);
        }

        // Rounded off rather than clipped, then brought to its level.
        public float[] Done(float peak)
        {
            for (int i = 0; i < d.Length; i++) d[i] = (float)Math.Tanh(d[i] * 1.2f);
            int tail = Math.Min(d.Length / 4, 400);
            for (int i = 0; i < tail; i++) d[d.Length - 1 - i] *= i / (float)tail;
            return Scale(peak);
        }

        float[] Scale(float peak)
        {
            float top = 1e-6f;
            for (int i = 0; i < d.Length; i++) top = Math.Max(top, Math.Abs(d[i]));
            for (int i = 0; i < d.Length; i++) d[i] *= peak / top;
            return d;
        }
    }
}
