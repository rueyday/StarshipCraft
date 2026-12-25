using UnityEngine;

// What lives out there. Two herds on the ground and a flock overhead, kept
// within sight of the player and quietly moved on ahead when left behind, so a
// world the size of a country has something moving in it wherever you are.
// They graze, amble, and bolt from ships, speeders and people who come close.
// The silenced worlds have none (SurfaceWorld.Open).
public class Wildlife : MonoBehaviour
{
    // One animal's build, in metres.
    class Breed
    {
        public float length, hip, girth, neck, lift, head; // lift: how upright the neck is, 0-1
        public Color coat, dark, mark;
        public int horns;   // 0 none, 1 swept back, 2 tusks, 3 branching
        public bool shaggy;
        public Vector3 hipAt(int leg) => new Vector3((leg % 2 == 0 ? -1f : 1f) * girth * 0.62f, hip, (leg < 2 ? 0.36f : -0.36f) * length);
    }

    const int Body = 0, Neck = 1, Head = 2, Tail = 3, Upper = 4, Lower = 8, Bones = 12;

    class Beast
    {
        public Transform t;
        public Transform[] bone;
        public Vector3 at, goal;
        public float yaw, u, pace, speed, wait, graze, scale, fright;
        public int herd;
    }

    class Flyer { public Transform t, left, right; public float phase, r, h, beat; }

    SurfaceWorld world;
    WeatherKind kind;
    Breed breed;
    Mesh beastMesh, birdMesh;
    Vector3[] joint;
    Beast[] beasts;
    Flyer[] flock;
    readonly Vector3[] herdAt = new Vector3[2];
    readonly bool[] placed = new bool[2];
    Vector3 flockAt;
    float flockTurn;

    static Color C(float r, float g, float b) => new Color(r, g, b, 1f);

    static Breed Of(WeatherKind k)
    {
        switch (k)
        {
            case WeatherKind.Dust: return new Breed { length = 3.6f, hip = 3f, girth = 0.95f, neck = 2.6f, lift = 0.8f, head = 0.62f, horns = 1,
                coat = C(0.55f, 0.4f, 0.25f), dark = C(0.24f, 0.17f, 0.12f), mark = C(0.78f, 0.62f, 0.4f) };
            case WeatherKind.Snow: return new Breed { length = 3.8f, hip = 1.9f, girth = 1.35f, neck = 1f, lift = 0.25f, head = 0.95f, horns = 2, shaggy = true,
                coat = C(0.44f, 0.39f, 0.36f), dark = C(0.17f, 0.15f, 0.15f), mark = C(0.88f, 0.86f, 0.8f) };
            case WeatherKind.Aurora: return new Breed { length = 2.4f, hip = 2.2f, girth = 0.56f, neck = 1.7f, lift = 0.85f, head = 0.44f, horns = 3,
                coat = C(0.24f, 0.36f, 0.42f), dark = C(0.1f, 0.16f, 0.22f), mark = KitMesh.Glow(C(0.45f, 1f, 0.85f), 0.9f) };
            default: return new Breed { length = 3f, hip = 2f, girth = 0.9f, neck = 1.7f, lift = 0.6f, head = 0.58f, horns = 1,
                coat = C(0.46f, 0.3f, 0.18f), dark = C(0.2f, 0.14f, 0.1f), mark = C(0.76f, 0.68f, 0.52f) };
        }
    }

    public static Wildlife Create(SurfaceWorld world, WeatherKind kind)
    {
        if (Settlement.Ruined(kind)) return null;
        var go = new GameObject("Wildlife");
        go.transform.SetParent(world.transform, false);
        var w = go.AddComponent<Wildlife>();
        w.world = world;
        w.kind = kind;
        w.breed = Of(kind);
        w.Sculpt();
        bool light = Web.Active || TouchControls.Enabled;
        w.beasts = new Beast[light ? 10 : 18];
        for (int i = 0; i < w.beasts.Length; i++) w.beasts[i] = w.Make(i);
        w.flock = new Flyer[light ? 9 : 16];
        for (int i = 0; i < w.flock.Length; i++) w.flock[i] = w.Hatch(i);
        return w;
    }

    // ── Bodies ───────────────────────────────────────────────────────────────

    float Thigh => breed.hip * 0.5f;
    float Shin => breed.hip * 0.5f;

    void Sculpt()
    {
        var b = breed;
        joint = new Vector3[Bones];
        joint[Body] = new Vector3(0f, b.hip, 0f);
        joint[Neck] = new Vector3(0f, b.hip + b.girth * 0.35f, b.length * 0.46f);
        Vector3 up = new Vector3(0f, b.lift, 1f - b.lift * 0.7f).normalized;
        joint[Head] = joint[Neck] + up * b.neck;
        joint[Tail] = new Vector3(0f, b.hip + b.girth * 0.4f, -b.length * 0.5f);
        for (int i = 0; i < 4; i++)
        {
            joint[Upper + i] = b.hipAt(i);
            joint[Lower + i] = b.hipAt(i) + Vector3.down * Thigh;
        }

        var k = new KitMesh(3f);
        k.Rig();
        var along = Quaternion.Euler(90f, 0f, 0f);
        k.Bone = Body;
        float L = b.length, g = b.girth;
        // Barrel: rump, belly, a deep chest and the shoulder above it. Ring z is down.
        k.Loft(joint[Body], along, new[] { new Vector3(0f, -L * 0.56f, -g * 0.1f), new Vector3(0f, -L * 0.48f, -g * 0.08f), new Vector3(0f, -L * 0.25f, 0f), new Vector3(0f, 0f, g * 0.08f),
                   new Vector3(0f, L * 0.27f, 0f), new Vector3(0f, L * 0.44f, -g * 0.12f), new Vector3(0f, L * 0.56f, -g * 0.2f) },
               new[] { new Vector2(0.02f, 0.02f), new Vector2(g * 0.6f, g * 0.7f), new Vector2(g * 0.84f, g * 0.9f), new Vector2(g * 0.88f, g * 0.88f),
                       new Vector2(g * 0.84f, g * 1.02f), new Vector2(g * 0.6f, g * 0.76f), new Vector2(0.02f, 0.02f) }, 14, b.coat);
        // A ridge of darker plates down the back, and marks along the flank.
        for (int i = 0; i < 7; i++)
        {
            float t = i / 6f, s = Mathf.Sin((t * 0.8f + 0.1f) * Mathf.PI);
            k.Slab(joint[Body] + new Vector3(0f, g * (0.84f + 0.16f * s), Mathf.Lerp(-0.42f, 0.42f, t) * L), Quaternion.Euler(-14f, 0f, 0f), new Vector3(g * 0.3f, g * (0.2f + 0.3f * s), L * 0.12f), b.dark, 0.35f);
            for (int e = -1; e <= 1; e += 2)
                k.Blob(joint[Body] + new Vector3(e * g * (0.72f + 0.1f * s), g * 0.3f, Mathf.Lerp(-0.36f, 0.36f, t) * L), new Vector3(0.07f, g * 0.2f * s, L * 0.032f), Quaternion.Euler(0f, 0f, e * 24f), b.mark, 7, 4);
        }
        if (b.shaggy)
            for (int i = 0; i < 18; i++)
            {
                float t = (i / 2) / 8f, e = i % 2 == 0 ? -1f : 1f;
                k.Slab(joint[Body] + new Vector3(e * g * 0.86f, -g * 0.42f, Mathf.Lerp(-0.42f, 0.42f, t) * L), Quaternion.Euler(180f + i % 3 * 8f - 8f, 0f, e * 10f), new Vector3(0.16f, g * 1.1f, L * 0.13f), Color.Lerp(b.coat, b.dark, 0.35f + 0.2f * (i % 3)), 0.25f);
            }

        k.Bone = Neck;
        Vector3 n = joint[Neck], h = joint[Head];
        var nq = Quaternion.FromToRotation(Vector3.up, h - n);
        float reach = (h - n).magnitude;
        k.Loft(n, nq, new[] { Vector3.up * -g * 0.3f, Vector3.up * reach * 0.25f, Vector3.up * reach * 0.7f, Vector3.up * reach * 1.04f },
               new[] { new Vector2(g * 0.5f, g * 0.62f), new Vector2(g * 0.4f, g * 0.5f), new Vector2(b.head * 0.46f, b.head * 0.56f), new Vector2(b.head * 0.44f, b.head * 0.46f) }, 12, b.coat);
        for (int i = 0; i < 5; i++) k.Slab(Vector3.Lerp(n, h, 0.1f + i * 0.2f) - nq * Vector3.forward * b.head * 0.6f, nq, new Vector3(0.07f, reach * 0.17f, b.head * 0.4f), b.dark, 0.5f); // mane

        k.Bone = Head;
        float s0 = b.head;
        var hq = Quaternion.Euler(112f, 0f, 0f); // muzzle forward and a little down
        k.Loft(h - hq * Vector3.up * s0 * 0.4f, hq, new[] { Vector3.zero, Vector3.up * s0 * 0.2f, Vector3.up * s0 * 0.8f, Vector3.up * s0 * 1.5f, Vector3.up * s0 * 1.9f, Vector3.up * s0 * 2f },
               new[] { new Vector2(0.02f, 0.02f), new Vector2(s0 * 0.42f, s0 * 0.46f), new Vector2(s0 * 0.44f, s0 * 0.5f), new Vector2(s0 * 0.26f, s0 * 0.32f), new Vector2(s0 * 0.2f, s0 * 0.22f), new Vector2(0.02f, 0.02f) }, 12, b.coat);
        k.Blob(h + hq * Vector3.up * s0 * 1.42f, new Vector3(s0 * 0.23f, s0 * 0.2f, s0 * 0.24f), hq, b.dark, 9, 5);
        for (int e = -1; e <= 1; e += 2)
        {
            k.Blob(h + hq * new Vector3(e * s0 * 0.4f, s0 * 0.28f, -s0 * 0.16f), Vector3.one * s0 * 0.09f, hq, C(0.03f, 0.03f, 0.03f), 7, 5);
            k.Slab(h + new Vector3(e * s0 * 0.48f, s0 * 0.42f, -s0 * 0.25f), Quaternion.Euler(-26f, 0f, -e * 42f), new Vector3(s0 * 0.24f, s0 * 0.6f, 0.05f), b.coat, 0.3f); // ears
            Vector3 root = h + new Vector3(e * s0 * 0.26f, s0 * 0.44f, -s0 * 0.05f);
            Color bone = b.horns == 3 ? b.mark : C(0.7f, 0.64f, 0.52f);
            if (b.horns == 1) Curve(k, root, new Vector3(e * 0.3f, 1f, -0.5f), new Vector3(e * 0.1f, -0.1f, -0.9f), s0 * 2.1f, s0 * 0.14f, bone);
            else if (b.horns == 2) Curve(k, h + hq * new Vector3(e * s0 * 0.24f, s0 * 1.1f, s0 * 0.22f), new Vector3(e * 0.5f, -0.5f, 0.7f), new Vector3(-e * 0.2f, 1f, 0.8f), s0 * 1.7f, s0 * 0.13f, bone);
            else if (b.horns == 3)
            {
                Curve(k, root, new Vector3(e * 0.6f, 1f, -0.3f), new Vector3(e * 0.1f, 1f, 0.6f), s0 * 2.6f, s0 * 0.09f, bone);
                for (int i = 0; i < 3; i++) k.Tube(root + new Vector3(e * 0.36f, 0.6f, -0.14f) * s0 * (0.8f + i * 0.7f), root + new Vector3(e * 0.36f, 0.6f, -0.14f) * s0 * (0.8f + i * 0.7f) + new Vector3(e * (0.5f - i * 0.1f), 0.5f, 0.5f) * s0, s0 * 0.06f, 0.01f, bone, 5);
            }
        }

        k.Bone = Tail;
        Vector3 end = joint[Tail] + new Vector3(0f, -b.hip * 0.42f, -b.length * 0.14f);
        k.Tube(joint[Tail] + Vector3.forward * 0.2f, end, g * 0.13f, g * 0.05f, b.coat, 7);
        k.Blob(end, new Vector3(g * 0.12f, g * 0.3f, g * 0.12f), Quaternion.identity, b.dark, 7, 5);

        for (int i = 0; i < 4; i++)
        {
            Vector3 hip = joint[Upper + i], knee = joint[Lower + i], foot = knee + Vector3.down * Shin;
            bool fore = i < 2;
            k.Bone = Upper + i;
            k.Loft(knee, Quaternion.identity, new[] { Vector3.down * 0.04f, Vector3.up * Thigh * 0.35f, Vector3.up * Thigh * 0.85f, Vector3.up * (Thigh + g * 0.3f), Vector3.up * (Thigh + g * 0.5f) },
                   new[] { Vector2.one * g * 0.15f, new Vector2(g * 0.18f, g * 0.24f), new Vector2(g * 0.26f, g * (fore ? 0.36f : 0.46f)), new Vector2(g * 0.22f, g * (fore ? 0.34f : 0.44f)), Vector2.one * 0.02f }, 10, b.coat);
            k.Bone = Lower + i;
            k.Blob(knee, new Vector3(g * 0.16f, g * 0.19f, g * 0.18f), Quaternion.identity, b.coat, 9, 5);
            k.Loft(foot, Quaternion.identity, new[] { Vector3.up * 0.1f, Vector3.up * Shin * 0.25f, Vector3.up * Shin * 0.75f, Vector3.up * Shin },
                   new[] { Vector2.one * g * 0.12f, Vector2.one * g * 0.1f, new Vector2(g * 0.12f, g * 0.15f), Vector2.one * g * 0.15f }, 9, b.dark);
            k.Cyl(foot, g * 0.2f, g * 0.13f, 0.16f, 9, C(0.08f, 0.07f, 0.07f));
        }
        beastMesh = Bind(k, "Beast", joint);

        // Flyers: a long body, crooked wings, a tail like a rudder.
        var f = new KitMesh(3f);
        f.Rig();
        Color back = kind == WeatherKind.Aurora ? C(0.16f, 0.3f, 0.42f) : kind == WeatherKind.Dust ? C(0.26f, 0.19f, 0.15f) : C(0.8f, 0.82f, 0.84f);
        Color tip = kind == WeatherKind.Aurora ? KitMesh.Glow(C(0.4f, 1f, 0.9f), 0.8f) : kind == WeatherKind.Dust ? C(0.62f, 0.3f, 0.16f) : C(0.16f, 0.17f, 0.2f);
        f.Bone = 0;
        f.Loft(Vector3.zero, along, new[] { Vector3.up * -1f, Vector3.up * -0.5f, Vector3.up * 0.3f, Vector3.up * 0.8f, Vector3.up * 1.3f }, new[] { new Vector2(0.03f, 0.03f), new Vector2(0.17f, 0.13f), new Vector2(0.2f, 0.17f), new Vector2(0.1f, 0.1f), new Vector2(0.01f, 0.01f) }, 9, back);
        f.Slab(new Vector3(0f, 0f, -1.25f), Quaternion.Euler(-90f, 0f, 0f), new Vector3(0.24f, 0.7f, 0.05f), tip, 2.4f);
        for (int e = 0; e < 2; e++)
        {
            float s = e == 0 ? -1f : 1f;
            f.Bone = 1 + e;
            f.Slab(new Vector3(s * 0.66f, 0.03f, 0.18f), Quaternion.Euler(0f, 0f, -s * 90f) * Quaternion.Euler(8f * s, 0f, 0f), new Vector3(0.06f, 1.1f, 0.72f), back, 0.74f);
            f.Slab(new Vector3(s * 1.66f, 0.03f, 0.02f), Quaternion.Euler(0f, s * 20f, 0f) * Quaternion.Euler(0f, 0f, -s * 90f), new Vector3(0.05f, 1.15f, 0.5f), tip, 0.12f);
        }
        birdMesh = Bind(f, "Flyer", new[] { Vector3.zero, new Vector3(-0.12f, 0f, 0.15f), new Vector3(0.12f, 0f, 0.15f) });
    }

    static void Curve(KitMesh k, Vector3 at, Vector3 from, Vector3 to, float len, float r, Color col)
    {
        const int n = 5;
        for (int i = 0; i < n; i++)
        {
            Vector3 next = at + Vector3.Slerp(from.normalized, to.normalized, i / (n - 1f)) * len / n;
            k.Tube(at, next, r * (1f - i / (float)n), r * (1f - (i + 1f) / n) + 0.004f, col, 7);
            at = next;
        }
    }

    static Mesh Bind(KitMesh k, string name, Vector3[] joints)
    {
        var m = k.Build(name);
        m.boneWeights = k.Weights();
        var pose = new Matrix4x4[joints.Length];
        for (int i = 0; i < pose.Length; i++) pose[i] = Matrix4x4.Translate(-joints[i]);
        m.bindposes = pose;
        return m;
    }

    static Transform Skin(string name, Transform parent, Mesh mesh, Vector3[] joints, int[] up, out Transform[] bone, float size)
    {
        var t = new GameObject(name).transform;
        t.SetParent(parent, false);
        bone = new Transform[joints.Length];
        for (int i = 0; i < bone.Length; i++)
        {
            bone[i] = new GameObject("b" + i).transform;
            bone[i].SetParent(up[i] < 0 ? t : bone[up[i]], false);
            bone[i].localPosition = joints[i] - (up[i] < 0 ? Vector3.zero : joints[up[i]]);
        }
        var skin = t.gameObject.AddComponent<SkinnedMeshRenderer>();
        skin.sharedMesh = mesh;
        skin.bones = bone;
        skin.rootBone = bone[0];
        skin.quality = SkinQuality.Bone1;
        skin.localBounds = new Bounds(Vector3.zero, Vector3.one * size);
        skin.sharedMaterial = SurfaceWorld.Plain;
        t.gameObject.SetActive(false);
        return t;
    }

    static readonly int[] BeastUp = { -1, Body, Neck, Body, Body, Body, Body, Body, Upper, Upper + 1, Upper + 2, Upper + 3 };

    Beast Make(int i)
    {
        var b = new Beast { herd = i % 2, scale = i < 2 ? 1.15f : 0.8f + 0.3f * ((i * 7) % 10) / 10f, u = i * 0.37f % 1f };
        if (i >= 8 && i % 5 == 0) b.scale = 0.5f; // young
        b.t = Skin("Beast", transform, beastMesh, joint, BeastUp, out b.bone, breed.length * 4f);
        b.t.localScale = Vector3.one * b.scale;
        return b;
    }

    Flyer Hatch(int i)
    {
        Transform[] bone;
        var t = Skin("Flyer", transform, birdMesh, new[] { Vector3.zero, new Vector3(-0.12f, 0f, 0.15f), new Vector3(0.12f, 0f, 0.15f) }, new[] { -1, 0, 0 }, out bone, 6f);
        t.localScale = Vector3.one * (1f + 0.5f * ((i * 3) % 7) / 7f);
        return new Flyer { t = t, left = bone[1], right = bone[2], phase = i * 0.61f, r = 34f + (i * 13) % 46, h = (i * 7) % 24 - 12f, beat = 5f + (i * 5) % 4 };
    }

    // ── Living ───────────────────────────────────────────────────────────────

    void Update()
    {
        var gm = GameManager.Instance;
        if (gm == null || gm.Focus == null || gm.Surface != world) return;
        bool foot = gm.Foot != null && gm.Foot.Outside;
        Tick(gm.Focus.position, foot ? (gm.Foot.Riding ? 48f : 20f) : 130f, Mathf.Min(Time.deltaTime, 0.05f));
    }

    public void Tick(Vector3 me, float scare, float dt)
    {
        float high = me.y - world.Center.y - world.HeightAt(me);
        for (int h = 0; h < 2; h++)
        {
            if (placed[h])
            {
                herdAt[h] = world.Nearest(herdAt[h], me);
                Vector3 d = herdAt[h] - me; d.y = 0f;
                if (d.sqrMagnitude > 950f * 950f) placed[h] = false;
            }
            if (!placed[h] && high < 420f) Settle(h, me);
        }
        for (int i = 0; i < beasts.Length; i++)
        {
            var b = beasts[i];
            bool show = placed[b.herd];
            if (b.t.gameObject.activeSelf != show) b.t.gameObject.SetActive(show);
            if (show) Live(b, me, scare, dt);
        }
        Fly(me, high, dt);
    }

    // Somewhere open, a few hundred metres on, not in front of anybody's eyes.
    void Settle(int h, Vector3 me)
    {
        var cam = Camera.main;
        for (int tries = 0; tries < 5; tries++)
        {
            Vector2 dir = Random.insideUnitCircle.normalized * Random.Range(190f, 720f);
            Vector3 at = me + new Vector3(dir.x, 0f, dir.y);
            if (dir.magnitude < 480f && cam != null && Vector3.Dot(cam.transform.forward, (at - cam.transform.position).normalized) > 0.3f) continue;
            if (!Footing(at) || !Footing(at + Vector3.right * 25f) || !Footing(at + Vector3.forward * 25f)) continue;
            herdAt[h] = at;
            placed[h] = true;
            foreach (var b in beasts)
            {
                if (b.herd != h) continue;
                Vector2 off = Random.insideUnitCircle * 24f;
                b.at = b.goal = at + new Vector3(off.x, 0f, off.y);
                b.yaw = Random.value * 360f;
                b.graze = 1f;
                b.wait = Random.Range(1f, 9f);
                b.fright = 0f;
            }
            return;
        }
    }

    bool Footing(Vector3 at)
    {
        float y = world.HeightAt(at);
        if (world.Wet && y < 1.2f || world.TownAt(at, 20f) != null || world.SiteAt(at, 10f) != null || world.LandmarkAt(at, 10f) != null) return false;
        return Mathf.Abs(world.HeightAt(at + Vector3.right * 5f) - y) < 2.6f && Mathf.Abs(world.HeightAt(at + Vector3.forward * 5f) - y) < 2.6f;
    }

    void Live(Beast b, Vector3 me, float scare, float dt)
    {
        b.at = world.Nearest(b.at, me);
        b.goal = world.Nearest(b.goal, b.at);
        Vector3 off = b.at - me; 
        if (Mathf.Abs(off.y) < 200f && off.x * off.x + off.z * off.z < scare * scare)
        {
            if (b.fright <= 0f) // one runs, they all run
                foreach (var o in beasts) if (o.herd == b.herd && o.fright <= 0f) o.fright = Random.Range(4f, 7f);
            b.goal = b.at + Quaternion.Euler(0f, Random.Range(-25f, 25f), 0f) * new Vector3(off.x, 0f, off.z).normalized * 60f;
        }
        b.fright -= dt;
        Vector3 to = b.goal - b.at; to.y = 0f;
        float want = 0f;
        if (b.fright > 0f)
        {
            want = 8.5f + b.scale * 2f;
            if (to.magnitude < 6f) b.goal = b.at + Quaternion.Euler(0f, b.yaw + Random.Range(-30f, 30f), 0f) * Vector3.forward * 40f;
            herdAt[b.herd] = Vector3.Lerp(herdAt[b.herd], b.at, dt * 0.4f);
        }
        else if (b.wait > 0f) b.wait -= dt;
        else if (to.magnitude < 1f)
        {
            Vector2 r = Random.insideUnitCircle * 30f;
            b.goal = world.Nearest(herdAt[b.herd], b.at) + new Vector3(r.x, 0f, r.y);
            b.wait = Random.Range(3f, 14f);
        }
        else want = 1.3f;

        if (want > 0f && to.sqrMagnitude > 0.01f)
        {
            float turn = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
            b.yaw = Mathf.MoveTowardsAngle(b.yaw, turn, dt * (b.fright > 0f ? 170f : 55f));
        }
        b.speed = Mathf.MoveTowards(b.speed, want, dt * (want > b.speed ? 7f : 5f));
        Vector3 way = Quaternion.Euler(0f, b.yaw, 0f) * Vector3.forward, next = b.at + way * b.speed * dt;
        if (b.speed > 0.05f)
        {
            if (Footing(next + way * 3f)) b.at = next;
            else { b.goal = b.at + Quaternion.Euler(0f, 130f, 0f) * way * 25f; b.speed *= 0.6f; b.wait = 0f; }
        }
        // Feet on the slope, back along it.
        float half = breed.length * 0.36f * b.scale;
        float fore = world.HeightAt(b.at + way * half), aft = world.HeightAt(b.at - way * half);
        b.t.SetPositionAndRotation(new Vector3(b.at.x, world.Center.y + (fore + aft) * 0.5f, b.at.z),
            Quaternion.Euler(-Mathf.Atan2(fore - aft, half * 2f) * Mathf.Rad2Deg, b.yaw, 0f));
        b.graze = Mathf.MoveTowards(b.graze, b.speed < 0.1f && b.fright <= 0f ? 1f : 0f, dt * 0.9f);
        if (off.sqrMagnitude < 320f * 320f) Pose(b, dt);
    }

    // Planted feet go back as fast as the body goes forward; pairs cross.
    void Pose(Beast b, float dt)
    {
        float leg = breed.hip, run = Mathf.InverseLerp(2f, 8f, b.speed);
        float reach = Mathf.Lerp(0.3f, 0.62f, run) * leg, duty = Mathf.Lerp(0.62f, 0.4f, run);
        b.u = Mathf.Repeat(b.u + b.speed / b.scale * dt / (2f * reach / duty), 1f);
        float go = Mathf.Clamp01(b.speed), t = Time.time + b.scale * 40f;
        for (int i = 0; i < 4; i++)
        {
            float u = Mathf.Repeat(b.u + (i == 0 || i == 3 ? 0f : 0.5f) + (i >= 2 ? 0.08f * (1f - run) : 0f), 1f), z, lift = 0f;
            if (u < duty) z = Mathf.Lerp(reach, -reach, u / duty);
            else
            {
                float s = (u - duty) / (1f - duty);
                z = Mathf.Lerp(-reach, reach, s * s * (3f - 2f * s));
                lift = Mathf.Sin(s * Mathf.PI) * Mathf.Lerp(0.12f, 0.3f, run) * leg;
            }
            z *= go; lift *= go;
            // Two bones to the foot; front knees bend forward, hocks back.
            float down = leg - lift, far = Mathf.Min(Mathf.Sqrt(z * z + down * down), leg * 0.999f);
            float bend = Mathf.Acos(Mathf.Clamp(far / leg, -1f, 1f)) * Mathf.Rad2Deg, aim = Mathf.Atan2(z, down) * Mathf.Rad2Deg;
            float knee = i < 2 ? 1f : -1f;
            b.bone[Upper + i].localRotation = Quaternion.Euler(-(aim + knee * bend), 0f, 0f);
            b.bone[Lower + i].localRotation = Quaternion.Euler(knee * bend * 2f, 0f, 0f);
        }
        float bob = Mathf.Sin(b.u * Mathf.PI * 4f) * 0.03f * leg * (0.4f + run) * go;
        b.bone[Body].localPosition = joint[Body] + Vector3.up * (bob - 0.02f * leg);
        b.bone[Body].localRotation = Quaternion.Euler(Mathf.Sin(b.u * Mathf.PI * 2f) * 5f * run, 0f, 0f);
        float nod = Mathf.Sin(b.u * Mathf.PI * 4f + 0.6f) * 4f * go;
        float down2 = b.graze * b.graze * (3f - 2f * b.graze) * Mathf.Lerp(50f, 118f, breed.lift);
        b.bone[Neck].localRotation = Quaternion.Euler(down2 + nod + run * 16f, Mathf.Sin(t * 0.37f) * 7f, 0f);
        b.bone[Head].localRotation = Quaternion.Euler(-down2 * 0.42f + Mathf.Sin(t * 3f) * 3f * b.graze - run * 12f, 0f, 0f);
        b.bone[Tail].localRotation = Quaternion.Euler(run * -34f, Mathf.Sin(t * 1.9f) * 16f, 0f);
    }

    void Fly(Vector3 me, float high, float dt)
    {
        bool show = high < 400f;
        flockAt = world.Nearest(flockAt, me);
        Vector3 off = flockAt - me; off.y = 0f;
        if (off.sqrMagnitude > 700f * 700f)
        {
            Vector2 d = Random.insideUnitCircle.normalized * 420f;
            flockAt = me + new Vector3(d.x, 0f, d.y);
        }
        flockTurn += dt * 3.2f;
        flockAt += Quaternion.Euler(0f, flockTurn, 0f) * Vector3.forward * 9f * dt;
        float ground = world.Center.y + world.HeightAt(flockAt);
        flockAt.y = Mathf.Lerp(flockAt.y, ground + (world.TownAt(flockAt, 60f) != null ? 135f : 62f), Mathf.Clamp01(dt * 0.4f + (Mathf.Abs(flockAt.y - ground) > 400f ? 1f : 0f)));
        for (int i = 0; i < flock.Length; i++)
        {
            var f = flock[i];
            if (f.t.gameObject.activeSelf != show) f.t.gameObject.SetActive(show);
            if (!show) continue;
            float a = Time.time * 13f / f.r + f.phase * 0.5f, wob = Mathf.Sin(Time.time * 0.31f + f.phase);
            Vector3 at = flockAt + new Vector3(Mathf.Cos(a) * f.r, f.h + wob * 6f, Mathf.Sin(a) * f.r * 0.8f);
            Vector3 way = new Vector3(-Mathf.Sin(a), wob * -0.08f, Mathf.Cos(a) * 0.8f);
            f.t.SetPositionAndRotation(at, Quaternion.LookRotation(way) * Quaternion.Euler(0f, 0f, 24f));
            // Bursts of beating between glides.
            float beat = Mathf.Clamp01(Mathf.Sin(Time.time * 0.6f + f.phase * 3f) * 2f + 0.9f);
            float flap = Mathf.Sin(Time.time * f.beat + f.phase * 7f) * 34f * beat + 7f;
            f.left.localRotation = Quaternion.Euler(0f, 0f, -flap);
            f.right.localRotation = Quaternion.Euler(0f, 0f, flap);
        }
    }

    // For checks: how many are about, and the furthest any hoof is from the ground.
    public int Out { get { int n = 0; foreach (var b in beasts) if (b.t.gameObject.activeSelf) n++; return n; } }
    public Vector3 HerdAt(int h) => herdAt[h];

    void OnDestroy()
    {
        if (beastMesh != null) Destroy(beastMesh);
        if (birdMesh != null) Destroy(birdMesh);
    }
}
