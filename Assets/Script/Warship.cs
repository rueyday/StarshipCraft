using System.Collections.Generic;
using UnityEngine;

// A capital ship you take apart. Three hull sections in line, and on them the
// parts that matter: turrets that track and fire, shield generators that keep
// everything else safe, engines, and a reactor under armoured lids. Kill the
// generators and the lids open; kill the reactor and she breaks in three.
//
// Not a Ship: no blocks, no flight model. She holds station (a hull that crept
// along would also defeat Ship.ComeLoose for anyone pinned against it) and is
// hit through Warship.Part colliders by Bullet and Missile. FleetBattle decides
// when there is one and what it is worth, for free flight and the story alike.
public class Warship : MonoBehaviour
{
    public enum Kind { Turret, Shield, Engine, Reactor }

    public class Part : MonoBehaviour
    {
        public Warship ship;
        public Kind kind;
        public float hp, max;
        public bool Dead => hp <= 0f;
        public Transform house, guns;   // turrets
        public Renderer lit;            // what goes dark
        public float next, side;
        public Vector3 Middle => transform.TransformPoint(center);
        public Vector3 center;
        public float Left01 => max > 0f ? Mathf.Clamp01(hp / max) : 0f;
    }

    // Everything standing, for bolts and for hulls that mustn't fly into one.
    public static readonly List<Warship> Live = new List<Warship>();
    public static readonly string[] Classes = { "FRIGATE", "CRUISER", "BATTLESHIP" };
    static readonly float[] Size = { 0.45f, 0.7f, 1f };
    static readonly float[] Tough = { 0.4f, 0.7f, 1f };

    public Faction Side { get; private set; }
    public int Class { get; private set; }
    public string Called { get; private set; }
    public bool Broken { get; private set; }
    public readonly List<Part> Parts = new List<Part>();
    public Transform[] Sections = new Transform[3];
    public Part Reactor { get; private set; }
    public float Length => 400f * transform.localScale.x;
    public float Beam => 46f * transform.localScale.x;
    public Warship Foe;                 // the ship of the line she trades fire with
    float tough;                        // what every part takes, times this
    public bool Shut;                   // the story isn't there yet: she can't be hurt, and leaves the pilot alone

    Transform[] lids = new Transform[2];
    float open, saidAt = -99f, broadside;
    static readonly Color LegionLit = new Color(1f, 0.16f, 0.08f) * 1.6f, FreeLit = new Color(0.25f, 0.75f, 1f) * 1.5f;

    public int Up(Kind k) { int n = 0; foreach (var p in Parts) if (p.kind == k && !p.Dead) n++; return n; }
    public int Total(Kind k) { int n = 0; foreach (var p in Parts) if (p.kind == k) n++; return n; }
    public bool Shielded => Up(Kind.Shield) > 0;
    int EnginesUp => Up(Kind.Engine);

    public static Warship Create(Transform root, string called, int size, Faction side, Vector3 at, Quaternion facing, float tough = 1f)
    {
        var go = new GameObject("Warship " + called);
        go.transform.SetParent(root, false);
        go.transform.SetPositionAndRotation(at, facing);
        go.transform.localScale = Vector3.one * Size[size];
        var w = go.AddComponent<Warship>();
        w.Called = called;
        w.Class = size;
        w.Side = side;
        w.tough = tough;
        w.Draw();
        Live.Add(w);
        return w;
    }

    // Fights for this side, whatever her paint says (Boarding).
    public void Turn(Faction side) { Side = side; }

    public static void Clear()
    {
        for (int i = Live.Count - 1; i >= 0; i--)
            if (Live[i] != null) { if (Application.isPlaying) Destroy(Live[i].gameObject); else DestroyImmediate(Live[i].gameObject); }
        Live.Clear();
    }

    void OnDestroy() { Live.Remove(this); }

    // ── Building her ─────────────────────────────────────────────────────────

    static DeepSpace.Rib R(float z, float w, float h) { return new DeepSpace.Rib(z, w, h); }

    DeepSpace.Hulk Kit(string name, Vector3 at, int seed)
    {
        bool legion = Side == Faction.Enemy;
        return new DeepSpace.Hulk(transform, name, at, Quaternion.identity, seed,
            legion ? new Color(0.2f, 0.19f, 0.22f) : new Color(0.62f, 0.64f, 0.66f),
            legion ? new Color(0.42f, 0.07f, 0.06f) : new Color(0.16f, 0.36f, 0.55f),
            legion ? LegionLit : FreeLit);
    }

    void Draw()
    {
        bool legion = Side == Faction.Enemy;

        // Stern: the engine block, stepped up to a citadel.
        var h = Kit("Stern", new Vector3(0f, 0f, -130f), 11);
        Sections[0] = h.at.transform;
        h.Hull(legion ? new[] { R(-62f, 30f, 24f), R(-40f, 42f, 31f), R(-8f, 45f, 33f), R(28f, 42f, 31f), R(62f, 38f, 29f) }
                      : new[] { R(-62f, 38f, 22f), R(-40f, 46f, 27f), R(-8f, 46f, 28f), R(28f, 40f, 28f), R(62f, 34f, 27f) }, false, true);
        h.plate.Box(new Vector3(0f, 38f, -14f), new Vector3(36f, 14f, 66f), Quaternion.identity, 0.84f);
        h.burnt.Box(new Vector3(0f, 45.6f, -14f), new Vector3(24f, 1.4f, 52f), Quaternion.identity);
        if (legion)
        {
            // A tall, narrow tower with a blade each side: seen from far off.
            h.plate.Box(new Vector3(0f, 62f, -18f), new Vector3(16f, 34f, 26f), Quaternion.Euler(-8f, 0f, 0f), 0.7f);
            h.plate.Box(new Vector3(0f, 82f, -19f), new Vector3(30f, 7f, 14f), Quaternion.identity, 0.9f);
            h.ember.Box(new Vector3(0f, 82f, -11.6f), new Vector3(25f, 1.6f, 0.8f));
            for (int s = -1; s <= 1; s += 2)
            {
                h.burnt.Box(new Vector3(s * 19f, 88f, -24f), new Vector3(2f, 26f, 12f), Quaternion.Euler(-22f, 0f, -s * 14f), 0.4f);
                h.plate.Box(new Vector3(s * 52f, -2f, -30f), new Vector3(6f, 62f, 54f), Quaternion.Euler(0f, 0f, s * 34f), 0.55f);
                h.ember.Box(new Vector3(s * 46.4f, 4f, 8f), new Vector3(0.9f, 1.4f, 46f));
            }
        }
        else
        {
            h.plate.Box(new Vector3(0f, 54f, -6f), new Vector3(26f, 18f, 34f), Quaternion.identity, 0.8f);
            h.ember.Box(new Vector3(0f, 57f, 10.4f), new Vector3(17f, 1.8f, 0.8f), Quaternion.Euler(-9f, 0f, 0f));
            h.bone.Tube(new Vector3(0f, 62f, -14f), new Vector3(0f, 92f, -18f), 1.4f, 0.5f, 7);
            h.dark.Box(new Vector3(0f, 80f, -16f), new Vector3(20f, 0.9f, 0.9f));
        }
        h.Solid(new Vector3(0f, 0f, 0f), new Vector3(72f, 60f, 122f));
        h.Solid(new Vector3(0f, 40f, -14f), new Vector3(34f, 16f, 64f));
        h.Solid(new Vector3(0f, 66f, -16f), new Vector3(18f, 40f, 24f));
        h.Finish();

        // Amidships: broadside galleries and the reactor's well.
        h = Kit("Amidships", Vector3.zero, 23);
        Sections[1] = h.at.transform;
        h.Hull(legion ? new[] { R(-68f, 38f, 29f), R(-34f, 40f, 30f), R(0f, 41f, 30f), R(34f, 39f, 29f), R(68f, 35f, 28f) }
                      : new[] { R(-68f, 34f, 27f), R(-34f, 32f, 26f), R(0f, 32f, 26f), R(34f, 34f, 26f), R(68f, 36f, 26f) }, true, true);
        for (int s = -1; s <= 1; s += 2)
        {
            for (int i = 0; i < 7; i++)
            {
                Vector3 g = new Vector3(s * 37f, 5f, -54f + i * 18f);
                h.dark.Box(g, new Vector3(9f, 8f, 10f), Quaternion.Euler(0f, 0f, s * -20f));
                h.bone.Tube(g, g + new Vector3(s * 15f, -1.5f, 0f), 1.3f, 1f, 9);
            }
            h.ember.Box(new Vector3(s * 35f, 14f, 0f), new Vector3(0.9f, 1f, 122f), Quaternion.Euler(0f, 0f, s * 20f));
        }
        h.Solid(Vector3.zero, new Vector3(66f, 54f, 134f));
        h.Finish();

        // Bow: the Legion's a ram, the Free Reach's a blunt spade.
        h = Kit("Bow", new Vector3(0f, 0f, 130f), 37);
        Sections[2] = h.at.transform;
        h.Hull(legion ? new[] { R(-62f, 35f, 28f), R(-34f, 32f, 26f), R(-4f, 26f, 23f), R(30f, 17f, 18f), R(74f, 4f, 9f) }
                      : new[] { R(-62f, 36f, 26f), R(-34f, 39f, 24f), R(-4f, 38f, 21f), R(24f, 32f, 17f), R(48f, 20f, 10f) }, true, false);
        if (legion)
        {
            h.burnt.Box(new Vector3(0f, -14f, 46f), new Vector3(6f, 16f, 74f), Quaternion.Euler(-9f, 0f, 0f), 0.6f);
            h.bone.Beam(new Vector3(0f, -19f, 14f), new Vector3(0f, -11f, 104f), 4f, 5f);
            for (int s = -1; s <= 1; s += 2) h.ember.Box(new Vector3(s * 14f, 5f, 40f), new Vector3(0.8f, 1.2f, 50f), Quaternion.Euler(0f, -s * 15f, 0f));
        }
        else h.burnt.Box(new Vector3(0f, 21f, 2f), new Vector3(16f, 3f, 60f), Quaternion.Euler(6f, 0f, 0f), 0.8f);
        h.Solid(new Vector3(0f, 0f, -26f), new Vector3(58f, 48f, 72f));
        h.Solid(new Vector3(0f, 0f, 24f), new Vector3(34f, 36f, 40f));
        if (legion) h.Solid(new Vector3(0f, -4f, 58f), new Vector3(12f, 22f, 40f));
        h.Finish();

        // Parts. The bigger she is, the more of them.
        float k = Tough[Class];
        var spots = new[]
        {
            new Vector3(0f, 25f, 110f), new Vector3(0f, -28f, 40f), new Vector3(0f, 29f, 57f), new Vector3(0f, -29f, -48f),
            new Vector3(0f, 30f, -60f), new Vector3(0f, -25f, 100f), new Vector3(-26f, 28f, -84f), new Vector3(26f, 28f, -84f),
        };
        int[] sectionOf = { 2, 1, 1, 1, 1, 2, 0, 0 };
        int turrets = Class == 0 ? 3 : Class == 1 ? 5 : 8;
        for (int i = 0; i < turrets; i++) Turret(sectionOf[i], spots[i], 45f * k);

        var pods = new[] { new Vector3(47f, 12f, 22f), new Vector3(-47f, 12f, 22f), new Vector3(0f, 74f, -178f) };
        for (int i = 0; i <= Class; i++) Generator(i == 2 ? 0 : 1, Class == 0 ? new Vector3(0f, -46f, -6f) : pods[i], 70f * k);

        int bells = Class == 0 ? 2 : Class == 1 ? 3 : 4;
        for (int i = 0; i < bells; i++)
            Engine(bells == 3 ? new Vector3((i - 1) * 21f, i == 1 ? 9f : -6f, -192f)
                 : new Vector3((i % 2 * 2 - 1) * 15f, bells == 2 ? 0f : (i / 2 * 2 - 1) * 10f, -192f), 60f * k);
        Well(170f * k);
    }

    Part Make(Kind kind, int section, Vector3 at, float hp, Vector3 center, Vector3 size)
    {
        var go = new GameObject(kind.ToString());
        go.transform.SetParent(Sections[section], false);
        go.transform.localPosition = at - Sections[section].localPosition;
        var p = go.AddComponent<Part>();
        p.ship = this;
        p.kind = kind;
        p.hp = p.max = hp * tough;
        p.center = center;
        var box = go.AddComponent<BoxCollider>();
        box.center = center;
        box.size = size;
        Parts.Add(p);
        return p;
    }

    void Turret(int section, Vector3 at, float hp)
    {
        var p = Make(Kind.Turret, section, at, hp, Vector3.up * 6f, new Vector3(20f, 12f, 22f));
        if (at.y < 0f) p.transform.localRotation = Quaternion.Euler(0f, 0f, 180f);
        p.next = Parts.Count * 0.37f;
        var b = Kit("Ring", Vector3.zero, 3);
        b.at.transform.SetParent(p.transform, false);
        b.dark.Tube(Vector3.zero, Vector3.up * 3f, 11.5f, 10f, 16);
        b.Finish();
        var h = Kit("House", Vector3.zero, 5);
        h.at.transform.SetParent(p.transform, false);
        h.plate.Box(Vector3.up * 6.6f, new Vector3(17f, 7.4f, 20f), Quaternion.identity, 0.78f);
        h.burnt.Box(new Vector3(0f, 10.7f, -3f), new Vector3(8f, 1.2f, 6f), Quaternion.identity);
        h.ember.Box(new Vector3(0f, 8.6f, 8.6f), new Vector3(7f, 0.8f, 0.6f));
        h.Finish();
        p.house = h.at.transform;
        var g = Kit("Guns", new Vector3(0f, 6.4f, 6f), 7);
        g.at.transform.SetParent(p.house, false);
        g.at.transform.localPosition = new Vector3(0f, 6.4f, 6f);
        for (int s = -1; s <= 1; s += 2)
        {
            g.dark.Tube(new Vector3(s * 4.2f, 0f, 0f), new Vector3(s * 4.2f, 0f, 9f), 1.8f, 1.5f, 10);
            g.bone.Tube(new Vector3(s * 4.2f, 0f, 9f), new Vector3(s * 4.2f, 0f, 27f), 1f, 0.9f, 10);
        }
        g.Finish();
        p.guns = g.at.transform;
    }

    void Generator(int section, Vector3 at, float hp)
    {
        var p = Make(Kind.Shield, section, at, hp, Vector3.zero, Vector3.one * 19f);
        var h = Kit("Generator", Vector3.zero, 9);
        h.at.transform.SetParent(p.transform, false);
        // The arm back to the hull, and a cage round the light.
        Vector3 inward = Mathf.Abs(at.x) > 1f ? new Vector3(-Mathf.Sign(at.x) * 18f, -5f, 0f) : new Vector3(0f, at.y > 0f ? -22f : 20f, 0f);
        h.plate.Beam(inward, inward * 0.4f, 7f, 7f);
        h.dark.Tube(inward * 0.55f, inward * 0.3f, 7.5f, 6f, 14);
        for (int i = 0; i < 4; i++)
        {
            Quaternion q = Quaternion.Euler(0f, i * 45f, 0f);
            for (int a = 0; a < 12; a++)
            {
                Vector3 u = q * Quaternion.Euler(a * 30f, 0f, 0f) * Vector3.up * 9.2f, v = q * Quaternion.Euler((a + 1) * 30f, 0f, 0f) * Vector3.up * 9.2f;
                h.bone.Beam(u, v, 0.9f, 0.9f);
            }
        }
        h.Finish();
        var orb = new GameObject("Light");
        orb.transform.SetParent(p.transform, false);
        orb.transform.localScale = Vector3.one * 11f;
        orb.AddComponent<MeshFilter>().sharedMesh = MeshFactory.CreateSphereMesh();
        p.lit = orb.AddComponent<MeshRenderer>();
        p.lit.sharedMaterial = FX.Standard(new Color(0.1f, 0.3f, 0.5f), new Color(0.12f, 0.45f, 0.8f), 0f, 0.6f);
    }

    void Engine(Vector3 at, float hp)
    {
        var p = Make(Kind.Engine, 0, at, hp, Vector3.back * 12f, new Vector3(18f, 18f, 24f));
        var h = Kit("Engine", Vector3.zero, 13);
        h.at.transform.SetParent(p.transform, false);
        h.bone.Pipe(Vector3.forward * 4f, Vector3.back * 6f, 6f, 7f, 18);
        h.dark.Pipe(Vector3.back * 6f, Vector3.back * 24f, 6.4f, 9.4f, 20);
        h.burnt.Funnel(Vector3.back * 6f, Vector3.back * 24f, 5.6f, 9f, 20);
        for (int i = 0; i < 3; i++) h.bone.Pipe(Vector3.back * (9f + i * 5f), Vector3.back * (10.4f + i * 5f), 7.7f + i * 0.85f, 7.9f + i * 0.85f, 20);
        h.Finish();
        var glow = new GameObject("Glow");
        glow.transform.SetParent(p.transform, false);
        var s = new Carrier.Skin("Fire", FX.Standard(Color.black, Side == Faction.Enemy ? new Color(1f, 0.4f, 0.14f) * 2f : new Color(0.35f, 0.75f, 1f) * 2f, 0f, 0.4f), 4f);
        s.Tube(Vector3.back * 10f, Vector3.back * 13f, 6.4f, 6.6f, 20);
        s.Finish(glow.transform);
        p.lit = glow.GetComponentInChildren<Renderer>();
    }

    // The reactor sits in a well on her back, under two lids.
    void Well(float hp)
    {
        var p = Reactor = Make(Kind.Reactor, 1, new Vector3(0f, 30f, -2f), hp, Vector3.up * 5f, new Vector3(24f, 14f, 34f));
        var h = Kit("Well", Vector3.zero, 17);
        h.at.transform.SetParent(p.transform, false);
        for (int s = -1; s <= 1; s += 2)
        {
            h.plate.Box(new Vector3(s * 13f, 4f, 0f), new Vector3(4f, 10f, 40f), Quaternion.identity, 0.8f);
            h.plate.Box(new Vector3(0f, 4f, s * 18.5f), new Vector3(26f, 10f, 4f), Quaternion.identity, 0.8f);
            for (int i = -2; i <= 2; i++) h.bone.Beam(new Vector3(s * 10f, 1f, i * 7f), new Vector3(s * 5f, 7f, i * 7f), 1.2f, 1.2f);
        }
        h.Finish();
        var core = new GameObject("Core");
        core.transform.SetParent(p.transform, false);
        var c = new Carrier.Skin("Core", FX.Standard(Color.black, new Color(1f, 0.55f, 0.16f) * 2.2f, 0f, 0.4f), 4f);
        c.Tube(new Vector3(0f, 3f, -14f), new Vector3(0f, 3f, 14f), 5f, 5f, 16);
        c.Finish(core.transform);
        p.lit = core.GetComponentInChildren<Renderer>();
        for (int s = 0; s < 2; s++)
        {
            var l = Kit("Lid", Vector3.zero, 19 + s);
            l.at.transform.SetParent(p.transform, false);
            l.plate.Box(new Vector3(0f, 9.6f, 0f), new Vector3(13.6f, 2.4f, 36f), Quaternion.identity, 0.95f);
            l.burnt.Box(new Vector3(s == 0 ? 4f : -4f, 11f, 0f), new Vector3(2f, 0.8f, 32f), Quaternion.identity);
            l.Finish();
            lids[s] = l.at.transform;
        }
        PutLids();
    }

    void PutLids()
    {
        for (int s = 0; s < 2; s++)
            if (lids[s] != null) lids[s].localPosition = new Vector3((s == 0 ? -1f : 1f) * (6.6f + 15f * Mathf.SmoothStep(0f, 1f, open)), -4f * open, 0f);
    }

    // ── Being shot at ────────────────────────────────────────────────────────

    // A cannon is worth several gun bolts, as it is on a building.

    // What this hit does to a part: nothing while something shields it.
    public bool Open(Part p) => !Broken && !Shut && !p.Dead && (p.kind == Kind.Shield || !Shielded);

    // Pure bookkeeping, so it can be checked without a scene. True: it died.
    public bool Wound(Part p, float worth)
    {
        if (!Open(p)) return false;
        p.hp -= worth;
        return p.hp <= 0f;
    }

    // Bullet and Missile call this for anything they hit that belongs to a
    // warship. Returns false when the collider isn't one's.
    public static bool Struck(Collider hit, Vector3 at, Faction from, float worth, bool ghost)
    {
        if (Live.Count == 0 || hit == null) return false;
        var part = hit.GetComponent<Part>();
        var w = part != null ? part.ship : hit.GetComponentInParent<Warship>();
        if (w == null) return false;
        if (Bullet.Friends(w.Side, from)) return true;
        var gm = GameManager.Instance;
        bool mine = from == Faction.Player && !ghost;
        if (part == null || part.Dead || w.Broken) { FX.Impact(at, new Color(1f, 0.8f, 0.55f)); return true; }
        if (!mine) { FX.Impact(at, new Color(1f, 0.7f, 0.4f)); return true; }
        if (!w.Open(part))
        {
            // The shield takes it: blue, and a word about why.
            FX.Impact(at, new Color(0.35f, 0.8f, 1f));
            FX.Flash(at, new Color(0.3f, 0.7f, 1f), 3f, 0.2f);
            SFX.Play(SFX.Id.Zap, at, 0.6f);
            if (Time.time - w.saidAt > 6f) { w.saidAt = Time.time; gm.AnnounceMsg(w.Shut ? "SHIELDED — SHE CAN WAIT, SEE THE OBJECTIVE" : "SHIELDED — KILL THE GENERATORS FIRST"); }
            return true;
        }
        gm.OnPlayerHitConfirm();
        FleetBattle.Hit(w, part, worth);
        if (FleetBattle.Mine && w.Wound(part, worth)) w.Lose(part);
        else
        {
            Blaze.Fireball(at, 1.6f + 0.35f * worth);
            SFX.Play(SFX.Id.Hit, at, 0.8f, 0.7f);
        }
        return true;
    }

    public void Lose(Part p)
    {
        Vector3 at = p.Middle;
        float s = transform.localScale.x;
        Blaze.Fireball(at, 15f * s);
        Blaze.Sparks(at, 30, 34f);
        FX.Flash(at, new Color(1f, 0.7f, 0.4f), 8f, 0.7f);
        SFX.Play(SFX.Id.BigBoom, at, 1f, 0.8f);
        Burn.Light(p.transform, p.center, 7f * s, 60f);
        Darken(p);
        var gm = GameManager.Instance;
        gm.CameraShake(0.7f);
        FleetBattle.PartLost(this, p);
        if (p.kind == Kind.Shield) SFX.Ui(SFX.Id.ShieldDown, 0.8f, 0.7f);
        if (p.kind == Kind.Reactor) BreakUp();
    }

    // How a dead part looks, without the bang: also for one lost before we came.
    public void Darken(Part p)
    {
        p.hp = 0f;
        if (p.lit != null) p.lit.enabled = false;
        if (p.guns == null) return;
        p.guns.localRotation = Quaternion.Euler(16f, 5f, 0f); // hanging
        p.house.localRotation *= Quaternion.Euler(5f, 0f, -7f);
    }

    // The damage she had when the pilot last left her, quietly put back.
    public void Restore(float[] hp)
    {
        if (hp == null || hp.Length != Parts.Count) return;
        for (int i = 0; i < hp.Length; i++)
        {
            Parts[i].hp = hp[i];
            if (Parts[i].Dead) Darken(Parts[i]);
        }
        if (!Shielded) { open = 1f; PutLids(); }
    }

    // ── Her end ──────────────────────────────────────────────────────────────

    readonly float[] sink = new float[3]; // over a world the pieces fall: metres a second, below zero once down

    float endT;
    readonly Vector3[] pull = new Vector3[3], spin = new Vector3[3];
    int blasts;

    public void BreakUp()
    {
        if (Broken) return;
        Broken = true;
        endT = 0f;
        blasts = 0;
        for (int i = 0; i < 3; i++)
        {
            pull[i] = transform.forward * (i - 1) * 7f + transform.TransformDirection(new Vector3(Random.Range(-2f, 2f), i == 1 ? -3f : Random.Range(0.5f, 3f), 0f));
            spin[i] = new Vector3(i == 1 ? 1.2f : (1 - i) * -2.6f, Random.Range(-1.6f, 1.6f), Random.Range(-2.4f, 2.4f));
        }
        foreach (var p in Parts) { p.hp = 0f; if (p.lit != null) p.lit.enabled = false; }
    }

    void TickEnd(float dt)
    {
        float before = endT, s = transform.localScale.x;
        endT += dt;
        // Four seconds of her coming apart inside, then the two breaks go.
        const float Fuse = 4f;
        while (blasts < 16 && endT > blasts * Fuse / 16f)
        {
            Vector3 at = transform.TransformPoint(new Vector3(Random.Range(-32f, 32f), Random.Range(-24f, 30f), Random.Range(-170f, 170f)));
            Blaze.Fireball(at, (7f + blasts * 0.6f) * s);
            SFX.Play(SFX.Id.Boom, at, 1f, 0.7f);
            blasts++;
        }
        if (before < Fuse && endT >= Fuse)
        {
            for (int k = -1; k <= 1; k += 2)
            {
                Vector3 at = transform.TransformPoint(new Vector3(0f, 0f, k * 66f));
                for (int i = 0; i < 8; i++) Blaze.Fireball(at + Random.insideUnitSphere * 40f * s, Random.Range(45f, 75f) * s, false);
                Blaze.Sparks(at, 120, 130f * s);
                FX.Flash(at, new Color(1f, 0.8f, 0.55f), 16f, 1.6f);
                                for (int i = 0; i < 2; i++) // the open ends burn on
                {
                    var sec = Sections[k < 0 ? i : i + 1];
                    Burn.Light(sec, sec.InverseTransformPoint(at + Random.insideUnitSphere * 14f * s), 14f * s, 70f);
                }
            }
            SFX.Ui(SFX.Id.BigBoom, 1f, 0.5f);
            var gm = GameManager.Instance;
            if (gm != null && gm.PlayerShip != null)
                gm.CameraShake(Mathf.Clamp(3f - (gm.PlayerShip.transform.position - transform.position).magnitude / 500f, 0.4f, 3f));
        }
        if (endT < Fuse) return;
        float go = Mathf.Clamp01((endT - Fuse) / 2f);
        var world = GameManager.Instance != null ? GameManager.Instance.Surface : null;
        for (int i = 0; i < 3; i++)
        {
            if (sink[i] < 0f) continue;
            Vector3 to = Sections[i].position + pull[i] * go * dt;
            if (world != null)
            {
                sink[i] = Mathf.Min(sink[i] + 14f * go * dt, 90f);
                to.y -= sink[i] * dt;
                float floor = world.Center.y + world.HeightAt(to) + 18f * s;
                if (to.y <= floor) { to.y = floor; sink[i] = -1f; Crash(to, s); }
            }
            Sections[i].position = to;
            Sections[i].Rotate(spin[i] * go * dt, Space.Self);
        }
        if (Random.value < dt * 0.8f && endT < 40f)
        {
            var sec = Sections[Random.Range(0, 3)];
            Blaze.Fireball(sec.TransformPoint(new Vector3(Random.Range(-30f, 30f), Random.Range(-20f, 25f), Random.Range(-55f, 55f))), Random.Range(6f, 13f) * s);
        }
    }

    static void Crash(Vector3 at, float s)
    {
        at.y -= 14f * s;
        for (int i = 0; i < 5; i++) Blaze.Fireball(at + new Vector3(Random.Range(-45f, 45f), 6f, Random.Range(-45f, 45f)) * s, Random.Range(24f, 40f) * s, false);
        FX.Dust(at, 14, 60f * s, 40f * s);
        SFX.Play(SFX.Id.BigBoom, at, 1f, 0.6f);
        var gm = GameManager.Instance;
        if (gm.Focus != null) gm.CameraShake(Mathf.Clamp(2.4f - (gm.Focus.position - at).magnitude / 400f, 0.3f, 2.4f));
    }

    // ── Her guns ─────────────────────────────────────────────────────────────

    void Update()
    {
        float dt = Time.deltaTime;
        if (Broken) { TickEnd(dt); return; }
        if (!Shielded && open < 1f) { open = Mathf.Min(1f, open + dt * 0.5f); PutLids(); }
        var gm = GameManager.Instance;
        if (gm == null || !gm.Flying) return;
        if (!Shut) foreach (var p in Parts) if (p.kind == Kind.Turret && !p.Dead) Aim(p, gm, dt);
        Broadside(dt);
    }

    const float Reach = 460f, Fast = 170f;

    // What a turret goes after: the closest hostile hull it can bear on.
    Ship Prey(Part p, GameManager gm)
    {
        Ship best = null;
        float least = Reach;
        Vector3 from = p.Middle;
        foreach (var s in gm.Ships)
        {
            if (s == null || s.Body == null || s.Invulnerable || s.ThrusterCount == 0 || Bullet.Friends(s.faction, Side)) continue; // adrift is out of the fight
            Vector3 to = s.transform.position - from;
            float d = to.magnitude;
            if (d > least || Vector3.Dot(to, p.transform.up) < d * -0.06f) continue; // below its deck
            least = d;
            best = s;
        }
        return best;
    }

    // Until the next shot at each pilot: this one, or a friend's avatar.
    readonly Dictionary<Ship, float> lull = new Dictionary<Ship, float>();
    public const float BoltSize = 3.2f;

    float Fierce => 0.75f + 0.25f * tough; // 1 for the story's ships and any frigate

    void Aim(Part p, GameManager gm, float dt)
    {
        Vector3 look = Vector3.zero;
        var prey = Prey(p, gm);
        if (prey != null)
        {
            Vector3 to = prey.transform.position - p.Middle, moving = Targeting.Moving(prey);
            float t;
            look = Targeting.Lead(to, moving, Fast, out t) ? to + moving * Mathf.Min(t, 3f) : to;
        }
        else if (Foe != null && !Foe.Broken) look = Foe.transform.position - p.Middle;
        if (look == Vector3.zero) return;

        Vector3 flat = p.transform.InverseTransformDirection(look.normalized);
        float yaw = Mathf.Atan2(flat.x, flat.z) * Mathf.Rad2Deg, lift = Mathf.Clamp(Mathf.Asin(Mathf.Clamp(flat.y, -1f, 1f)) * Mathf.Rad2Deg, -4f, 80f);
        p.house.localRotation = Quaternion.RotateTowards(p.house.localRotation, Quaternion.Euler(0f, yaw, 0f), 55f * dt);
        p.guns.localRotation = Quaternion.RotateTowards(p.guns.localRotation, Quaternion.Euler(-lift, 0f, 0f), 45f * dt);
        p.next -= dt;
        if (prey == null || p.next > 0f || !FleetBattle.Mine || Vector3.Angle(p.guns.forward, look) > 5f) return;
        // One gun at a time on a pilot: a volley can't be slid out of.
        if (prey == gm.PlayerShip || prey.Remote)
        {
            float until;
            if (lull.TryGetValue(prey, out until) && Time.time < until) return;
            lull[prey] = Time.time + (1.1f - 0.25f * Class) / Fierce;
        }

        // Slow, bright and heavy: you see them coming and slide out of the way.
        float skill = gm.NpcSkill;
        p.next = Random.Range(2.2f, 3.4f) * (Class == 0 ? 1.5f : 1f) * (EnginesUp == 0 ? 2f : 1f) / (Mathf.Clamp(skill, 0.5f, 1.6f) * Fierce);
        p.side = p.side > 0f ? -1f : 1f;
        Vector3 at = p.guns.TransformPoint(new Vector3(p.side * 4.2f, 0f, 30f));
        Vector3 way = Quaternion.Euler(Random.insideUnitSphere * (Mathf.Lerp(4.5f, 1.5f, Mathf.Clamp01(skill - 0.4f)) / Fierce)) * look.normalized;
        Bullet.Spawn(at, way * Fast, Side, null, 1, BoltSize);
        if (Side == Faction.Enemy) Crew.Turret(at, way * Fast);
        FX.MuzzleFlash(at, FX.Accent(Side));
        SFX.Play(SFX.Id.Cannon, at, 0.8f, 0.8f);
    }

    // The two big ships trade broadsides. For show: FleetBattle keeps the score.
    void Broadside(float dt)
    {
        if (Foe == null || Foe.Broken) return;
        broadside -= dt;
        if (broadside > 0f) return;
        broadside = Random.Range(0.5f, 1.3f);
        float s = transform.localScale.x;
        Vector3 to = Foe.transform.position - transform.position;
        float side = Vector3.Dot(to, transform.right) > 0f ? 1f : -1f;
        Vector3 at = transform.TransformPoint(new Vector3(side * 60f, 5f, -54f + 18f * Random.Range(0, 7)));
        Vector3 aim = Foe.transform.TransformPoint(new Vector3(0f, Random.Range(-14f, 18f), Random.Range(-150f, 130f)));
        var b = Bullet.Spawn(at, (aim - at).normalized * 260f, Side, null, 1, 5f * Mathf.Max(0.6f, s));
        b.Ghost = true;
        FX.MuzzleFlash(at, FX.Accent(Side));
    }

    // ── Room for the fighters ────────────────────────────────────────────────

    // Where to steer instead when the way to `aim` goes through somebody's hull.
    public static Vector3 Round(Vector3 me, Vector3 aim)
    {
        foreach (var w in Live)
        {
            if (w == null) continue;
            Vector3 mid = w.transform.position;
            Vector3 past = Round(me, aim, mid, w.transform, w.Length * 0.5f, w.Beam + 38f, 45f);
            if (past != aim) return past;
        }
        return aim;
    }

    // The same round any long hull: `half` its length, `room` kept from its keel line.
    public static Vector3 Round(Vector3 me, Vector3 aim, Vector3 mid, Transform hull, float half, float room, float wide)
    {
        if ((me - mid).sqrMagnitude > (half + 260f) * (half + 260f)) return aim;
        Vector3 axis = hull.forward, way = (aim - me).normalized;
        for (float d = 0f; d <= 150f; d += 30f)
        {
            Vector3 p = me + way * d, near = mid + axis * Mathf.Clamp(Vector3.Dot(p - mid, axis), -half, half);
            Vector3 off = p - near;
            if (off.sqrMagnitude > room * room) continue;
            if (off.sqrMagnitude < 1f) off = hull.up;
            return near + off.normalized * (room + wide) + way * 40f;
        }
        return aim;
    }
}
