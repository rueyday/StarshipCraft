using UnityEngine;

// One body and how it moves. The feet are laid out first: a planted foot goes
// backward under the hips exactly as fast as the body goes forward, so it never
// slides, and the hips, knees and ankles are solved to reach it. Walk, jog and
// sprint are one gait whose numbers change with speed. Tick it once a frame.
public class FigureRig
{
    public enum Act { Stand, Talk, Air, Ride }

    public readonly Transform root;
    public readonly SkinnedMeshRenderer skin;
    readonly Transform[] bone = new Transform[Figure.Bones];
    readonly Figure.Kit kit;
    readonly float leg;
    float u;              // the left leg's place in its cycle, 0-1; 0 = heel strikes
    float go, still = 1f, talk, air, ride; // how much of each is showing
    float pace, idle;

    public FigureRig(Figure.Look look, int palette, Transform parent, string name = "Person")
    {
        kit = Figure.Get(look, palette);
        leg = kit.thigh + kit.shin;
        root = new GameObject(name).transform;
        root.SetParent(parent, false);
        for (int i = 0; i < bone.Length; i++)
        {
            int up = Figure.Parent[i];
            bone[i] = new GameObject("b" + i).transform;
            bone[i].SetParent(up < 0 ? root : bone[up], false);
            bone[i].localPosition = kit.joint[i] - (up < 0 ? Vector3.zero : kit.joint[up]);
        }
        skin = root.gameObject.AddComponent<SkinnedMeshRenderer>();
        skin.sharedMesh = kit.mesh;
        skin.bones = bone;
        skin.rootBone = bone[Figure.Hips];
        skin.quality = SkinQuality.Bone1;
        skin.localBounds = new Bounds(Vector3.zero, new Vector3(2.2f, 2.6f, 2.2f));
        skin.sharedMaterial = SurfaceWorld.Worn;
        idle = (root.GetInstanceID() & 1023) * 0.1f;
        Tick(Act.Stand, 0f, 0f);
    }

    // The gait at each speed (m/s): metres per full cycle, share of it a foot is
    // down, ankle lift in the swing, hip bob, forward lean, arm swing, elbow.
    static readonly float[] At = { 0f, 1.4f, 4.6f, 10.5f };
    static readonly float[] Cycle = { 1.0f, 1.42f, 2.5f, 3.9f }, Duty = { 0.64f, 0.61f, 0.36f, 0.26f }, Lift = { 0.03f, 0.05f, 0.2f, 0.36f },
        Bob = { 0.008f, 0.018f, -0.035f, -0.04f }, Lean = { 0f, 2.5f, 9f, 17f }, Arms = { 8f, 21f, 34f, 56f }, Elbow = { 10f, 20f, 82f, 98f };

    static float Of(float[] table, float speed)
    {
        for (int i = 1; i < At.Length; i++)
            if (speed <= At[i] || i == At.Length - 1)
                return Mathf.Lerp(table[i - 1], table[i], Mathf.InverseLerp(At[i - 1], At[i], speed));
        return table[0];
    }

    static float Ease(float t) { t = Mathf.Clamp01(t); return t * t * (3f - 2f * t); }

    public void Tick(Act act, float speed, float dt)
    {
        float quick = dt <= 0f ? 1f : 1f - Mathf.Exp(-dt * 11f);
        pace = Mathf.Lerp(pace, speed, dt <= 0f ? 1f : 1f - Mathf.Exp(-dt * 14f));
        bool moving = speed > 0.25f && act != Act.Air && act != Act.Ride;
        go = Mathf.Lerp(go, moving ? 1f : 0f, quick);
        talk = Mathf.Lerp(talk, act == Act.Talk && !moving ? 1f : 0f, quick * 0.6f);
        air = Mathf.Lerp(air, act == Act.Air ? 1f : 0f, quick);
        ride = Mathf.Lerp(ride, act == Act.Ride ? 1f : 0f, dt <= 0f ? 1f : quick * 1.4f);
        still = 1f - Mathf.Max(go, Mathf.Max(air, ride));
        idle += dt;

        float size = leg / 0.93f, cycle = Of(Cycle, pace) * size, duty = Of(Duty, pace);
        u = Mathf.Repeat(u + speed * dt / cycle, 1f);
        if (!moving && go < 0.05f) u = 0.12f; // set off on a planted foot

        // ── Hips ──
        float beat = u * Mathf.PI * 4f, wave = u * Mathf.PI * 2f, mid = duty * 0.5f * Mathf.PI * 4f;
        float bob = Of(Bob, pace) * Mathf.Cos(beat - mid) * size;
        float stand = (leg + 0.075f) - 0.006f * size, stride = stand - Mathf.Lerp(0.05f, 0.095f, Mathf.InverseLerp(1.4f, 9f, pace)) * size + bob;
        // Walking, the hips ride as high as the legs allow: over a straight leg, down
        // between two spread ones. Keeping them low is what makes a walk a shuffle.
        float z0, y0, p0, z1, y1, p1;
        Ankle(u, cycle, duty, size, out z0, out y0, out p0);
        Ankle(Mathf.Repeat(u + 0.5f, 1f), cycle, duty, size, out z1, out y1, out p1);
        float far = leg * 0.992f, a0 = y0 + Mathf.Sqrt(Mathf.Max(0.1f, far * far - z0 * z0)), a1 = y1 + Mathf.Sqrt(Mathf.Max(0.1f, far * far - z1 * z1)), a2 = stand - 0.008f * size;
        float low = Mathf.Min(a0, Mathf.Min(a1, a2));
        low -= Mathf.Log(Mathf.Exp((low - a0) * 70f) + Mathf.Exp((low - a1) * 70f) + Mathf.Exp((low - a2) * 70f)) / 70f; // a min with its corners rounded
        stride = Mathf.Lerp(low, stride, Mathf.InverseLerp(1.8f, 4.2f, pace));
        float breathe = Mathf.Sin(idle * 1.5f), shift = Mathf.Sin(idle * 0.37f);
        float hipY = Mathf.Lerp(stand, stride, go);
        hipY = Mathf.Lerp(hipY, stand + 0.02f, air);
        hipY = Mathf.Lerp(hipY, 0.68f, ride);
        // Weight over the foot that is down; the pelvis turns with the leading leg.
        float over = Mathf.Cos(wave - duty * Mathf.PI) * -0.02f * go + shift * 0.012f * still;
        float turn = Mathf.Cos(wave) * Mathf.Lerp(5f, 9f, Mathf.InverseLerp(1.4f, 9f, pace)) * go;
        float drop = Mathf.Cos(wave - duty * Mathf.PI) * 2.6f * go;
        float lean = Of(Lean, pace) * go + ride * 17f + air * 9f;
        Vector3 hip = new Vector3(over, hipY, 0f);
        bone[Figure.Hips].localPosition = hip;
        bone[Figure.Hips].localRotation = Quaternion.Euler(lean * 0.25f, turn, drop);
        bone[Figure.Chest].localRotation = Quaternion.Euler(lean * 0.75f + breathe * 0.7f * still, -turn * 2f + shift * 3f * still, -drop * 1.3f);
        bone[Figure.Head].localRotation = Quaternion.Euler(-lean * 0.85f + breathe * 0.4f * still - air * 4f, turn + Mathf.Sin(idle * 0.61f) * 11f * still, drop * 0.4f)
                                        * Quaternion.Euler(talk * Mathf.Sin(idle * 3.1f) * 3.5f, 0f, 0f);

        // ── Legs ──
        Leg(Figure.ThighL, u, cycle, duty, hip, size, 0);
        Leg(Figure.ThighR, Mathf.Repeat(u + 0.5f, 1f), cycle, duty, hip, size, 1);

        // ── Arms: each swings against its own leg, elbow folding on the way up ──
        float swing = Of(Arms, pace), fold = Of(Elbow, pace);
        for (int i = 0; i < 2; i++)
        {
            float side = i == 0 ? -1f : 1f, s = -Mathf.Cos(wave + i * Mathf.PI);
            float shoulder = s * swing * go + (s * 0.5f + 0.5f) * go * 4f, elbow = Mathf.Lerp(7f + breathe, fold + s * swing * 0.35f, go), across = 0f, away = 2f;
            shoulder += 2f * still;
            if (i == 1) // makes a point with the right hand
            {
                shoulder = Mathf.Lerp(shoulder, 26f + Mathf.Sin(idle * 2.3f) * 9f, talk);
                elbow = Mathf.Lerp(elbow, 78f + Mathf.Sin(idle * 3.7f) * 16f, talk);
            }
            else elbow = Mathf.Lerp(elbow, 24f, talk);
            shoulder = Mathf.Lerp(shoulder, i == 0 ? 14f : -12f, air); elbow = Mathf.Lerp(elbow, 42f, air); away = Mathf.Lerp(away, 27f, air);
            shoulder = Mathf.Lerp(shoulder, 74f, ride); elbow = Mathf.Lerp(elbow, 22f, ride);
            across = -side * Mathf.Lerp(4f, 16f, Mathf.InverseLerp(2f, 9f, pace)) * go;
            int arm = i == 0 ? Figure.ArmL : Figure.ArmR;
            bone[arm].localRotation = Quaternion.Euler(-shoulder, 0f, side * away);
            bone[arm + 1].localRotation = Quaternion.Euler(-elbow, across, 0f);
        }

        // Coats and robes: carried back by the wind of moving, opened by the knees.
        float spread = Mathf.Abs(Mathf.Cos(wave)) * go;
        bone[Figure.Skirt].localRotation = Quaternion.Euler(Mathf.Lerp(0f, kit.robe ? 7f : 15f, Mathf.InverseLerp(0.8f, 9f, pace)) * go - lean * 0.25f + ride * -38f + air * 12f, -turn * 0.6f + Mathf.Sin(wave) * 3f * go, -drop);
        bone[Figure.Skirt].localScale = new Vector3(1f, ride > 0.5f && !kit.robe ? 0.55f : 1f, 1f + spread * Mathf.Lerp(0.34f, 0.95f, Mathf.InverseLerp(1.2f, 6f, pace)) * (kit.robe ? 0.4f : 1f));
    }

    // Where the ankle is at t in the cycle: metres ahead of the hips, height, and
    // how far the toes point down.
    void Ankle(float t, float cycle, float duty, float size, out float z, out float y, out float pitch)
    {
        float step = cycle * duty, front = step * 0.46f, quick = Mathf.InverseLerp(1.8f, 6f, pace);
        float strike = -17f * (1f - quick * 0.75f), push = Mathf.Lerp(40f, 54f, quick);
        if (t < duty)
        {
            float k = t / duty; // heel down, roll flat, push off the ball
            pitch = Mathf.Lerp(strike, 0f, Ease(k / 0.2f)) + push * Ease((k - 0.5f) / 0.5f);
            Roll(front - step * k, pitch, size, out z, out y);
            return;
        }
        float s = (t - duty) / (1f - duty), zb, yb, zf, yf;
        Roll(front - step, push, size, out zb, out yb);
        Roll(front, strike, size, out zf, out yf);
        // Leaves and meets the ground already moving with it, as far as that goes.
        float carry = -Mathf.Min((1f - duty) * cycle, step * 0.75f), s2 = s * s, s3 = s2 * s;
        z = (2f * s3 - 3f * s2 + 1f) * zb + (s3 - 2f * s2 + s) * carry + (3f * s2 - 2f * s3) * zf + (s3 - s2) * carry;
        y = Mathf.Lerp(yb, yf, Ease(s * 1.5f)) + Of(Lift, pace) * size * Mathf.Pow(Mathf.Sin(Mathf.PI * Mathf.Pow(s, 0.72f)), 1.3f);
        pitch = Mathf.Lerp(push, strike, Ease(s * 1.3f));
    }

    // The ankle of a foot whose flat sole would be centred under z: it turns about
    // the ball when the heel is up and about the heel when the toes are.
    static void Roll(float at, float pitch, float size, out float z, out float y)
    {
        float pivot = pitch > 0f ? 0.13f : -0.07f, s = Mathf.Sin(pitch * Mathf.Deg2Rad), c = Mathf.Cos(pitch * Mathf.Deg2Rad);
        z = at + pivot - pivot * c + 0.075f * s;
        y = pivot * s + 0.075f * c;
    }

    void Leg(int thigh, float t, float cycle, float duty, Vector3 hip, float size, int which)
    {
        const float Sole = 0.075f;
        float z, y, pitch;
        Ankle(t, cycle, duty, size, out z, out y, out pitch);

        // Standing: one foot a little ahead, both flat.
        float sz = which == 0 ? 0.05f : -0.05f;
        z = Mathf.Lerp(sz, z, go); y = Mathf.Lerp(Sole, y, go); pitch *= go;
        // In the air: legs trailing, one tucked. Astride: feet on the pegs.
        z = Mathf.Lerp(z, which == 0 ? -0.1f : -0.3f, air); y = Mathf.Lerp(y, which == 0 ? 0.2f : 0.34f, air); pitch = Mathf.Lerp(pitch, 38f, air);
        z = Mathf.Lerp(z, 0.02f, ride); y = Mathf.Lerp(y, 0.2f, ride); pitch = Mathf.Lerp(pitch, 8f, ride);

        // Two bones to reach it, knee forward.
        float dy = hip.y - y, reach = Mathf.Clamp(Mathf.Sqrt(z * z + dy * dy), 0.3f, leg * 0.9985f);
        float a = kit.thigh, b = kit.shin;
        float open = Mathf.Acos(Mathf.Clamp((a * a + reach * reach - b * b) / (2f * a * reach), -1f, 1f)) * Mathf.Rad2Deg;
        float bend = 180f - Mathf.Acos(Mathf.Clamp((a * a + b * b - reach * reach) / (2f * a * b), -1f, 1f)) * Mathf.Rad2Deg;
        float up = Mathf.Atan2(z, dy) * Mathf.Rad2Deg + open;

        // The pelvis has already turned: undo it, so feet track straight ahead.
        var level = Quaternion.Inverse(bone[Figure.Hips].localRotation);
        float toe = (which == 0 ? -1f : 1f) * Mathf.Lerp(7f, 4f, go), splay = (which == 0 ? -1f : 1f) * ride * 15f;
        bone[thigh].localRotation = level * Quaternion.Euler(-up, toe + splay, 0f);
        bone[thigh + 1].localRotation = Quaternion.Euler(bend, 0f, 0f);
        bone[thigh + 2].localRotation = Quaternion.Euler(up - bend + pitch, 0f, 0f);
    }
}
