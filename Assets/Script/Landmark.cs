using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// Natural rock worth a detour: arches over canyons, stone forests, needles with
// an eye to thread, and long runs of ribs. Each landmark is a handful of Solids.
// A Solid is a distance function (negative inside the rock) that gets weathered
// per WeatherKind (strata, flutes, basalt columns, crystal facets), then skinned
// with surface nets into one shared mesh. Every opening is carved AFTER the
// weathering, so what is promised to be clear is clear.
//
// Space: everything is local to the GameObject, unrotated, y = 0 at Ground.
// yaw is degrees about Y; "forward" = Quaternion.Euler(0, yaw, 0) * (0,0,1), so
// yaw = atan2(dir.x, dir.z). Forward means
//   Arch    across the canyon: the span runs along it, you fly at 90 degrees to it
//   Needle  the way you fly through the eye
//   Bones   the way the tunnel runs
//   Pillars nothing
// Create only plans (cheap; Top and Radius are safe upper bounds); Raise builds, Lower frees.
public class Landmark : MonoBehaviour
{
    public enum Shape { Arch, Pillars, Needle, Bones }

    public string Name;
    public Shape Form;
    public Vector2 Home;          // canonical position, metres from surface centre
    public float Radius, Ground;  // footprint; height of local y = 0
    public float Top;             // nothing solid stands above this (local y)
    public bool Raised { get; private set; }

    WeatherKind kind;
    int seed;
    float yaw;
    Material mat;
    System.Func<Vector2, float> heightAt;
    readonly List<Solid> solids = new List<Solid>();

    GameObject rock;  // the raised geometry: mesh on it, colliders under it
    Mesh mesh;
    int run;          // bumped by Lower, so a stale Raise stops touching things

    public static Landmark Create(Transform parent, WeatherKind weather, Shape form, int index, Vector2 home, float ground,
                                  float yaw, float span, float depth, int seed, Material mat, System.Func<Vector2, float> heightAt)
    {
        var go = new GameObject("Landmark");
        go.transform.SetParent(parent, false);
        go.transform.localPosition = new Vector3(home.x, ground, home.y);
        var l = go.AddComponent<Landmark>();
        l.kind = weather;
        l.Form = form;
        l.Home = home;
        l.Ground = ground;
        l.yaw = yaw;
        l.seed = seed;
        l.mat = mat;
        l.heightAt = heightAt;
        l.Name = NameOf(weather, form, index);
        go.name = "Landmark " + l.Name;
        var rng = new System.Random(seed);
        l.MakeStrata(new System.Random(seed / 53 + 7)); // one planet, one set of beds
        switch (form)
        {
            case Shape.Arch: l.PlanArch(rng, index, Mathf.Max(170f, span), Mathf.Max(60f, depth)); break;
            case Shape.Pillars: l.PlanPillars(rng); break;
            case Shape.Needle: l.PlanNeedle(rng, index); break;
            default: l.PlanBones(rng, index); break;
        }
        return l;
    }

    // ── Names ────────────────────────────────────────────────────────────────

    static string NameOf(WeatherKind k, Shape form, int index)
    {
        string all;
        switch (k)
        {
            case WeatherKind.Dust: all = Pick(form,
                "THE THRESHOLD|SUNGATE|THE RUST BRIDGE|HAWK'S LINTEL|THE LONG YOKE|OLD SADDLEBACK|THE DRY DOOR|REDSPAN|THE THIEF'S BOW|NOON ARCH|THE COPPER VAULT|TINKER'S CROSSING",
                "THE CONGREGATION|HOODOO COURT|THE THOUSAND WIDOWS|THE STANDING ARMY|CLAY PARLIAMENT|THE SANDMAZE|CARAVAN'S END|THE SKITTLES|OCHRE WOOD|THE IDLERS",
                "THE SUNDIAL|OLD KORRATH'S THUMB|THE NEEDLE OF NOON|THE LONE PROPHET|VULTURE'S EYE|THE RED STYLUS|THE WATCHMAN|DUSTPIERCER|THE GNOMON|KING'S FINGER",
                "THE LEVIATHAN|THE WORMYARD|SAND KING'S RIBS|THE EMPTY HULL|THE DEAD CARAVAN|THE OLD SWIMMER|THIRST'S CAGE|THE BLEACHING|THE LONG GRAVE|THE CROOKED HOOPS"); break;
            case WeatherKind.Snow: all = Pick(form,
                "THE FROZEN DOOR|BLUEGATE|THE GLASS BRIDGE|WINTER'S YOKE|THE COLD LINTEL|SILVERSPAN|THE HUSHED VAULT|RIMEBOW|THE LAST THAW|WHITE CROSSING|THE ICE TRUCE|PALE ARCH",
                "THE FANGS|SERAC WOOD|THE WHITE CHOIR|THE ICE COURT|THE SHIVERING FOREST|GLASSGROVE|THE FROST PIKES|THE COLD MAZE|WOLF'S JAW|THE FROZEN CROWD",
                "THE ICICLE CROWN|POLESTAR SPIRE|THE BLUE LANCE|THE WINTER NEEDLE|FROSTBITE|THE GLACIER'S EYE|THE COLD CANDLE|SKYTHORN|THE WHITE MAST|THE LONG TOOTH",
                "THE ICE WHALE|THE FROZEN KEEL|RIBS OF WINTER|THE GLASS SERPENT|THE WRECK OF FROST|BOREAL CAGE|THE PALE HOOPS|THE SLEEPING DRAKE|THE SNOWBOUND KING|COLDSPINE"); break;
            case WeatherKind.Ember: all = Pick(form,
                "THE FURNACE DOOR|CINDERGATE|THE BLACK YOKE|ASHBRIDGE|THE ANVIL'S BOW|SMITH'S LINTEL|THE BURNT SPAN|HELLMOUTH|THE KILN VAULT|SOOT ARCH|THE SCORCHED CROSSING|MAGMA GATE",
                "THE ORGAN PIPES|CHARWOOD|THE BLACK CHOIR|THE CHIMNEYS|BASALT COURT|THE BURNT FOREST|THE SMOKESTACKS|THE CINDER MAZE|THE COAL WARDENS|OBSIDIAN GROVE",
                "THE POKER|DEVIL'S SPINDLE|THE EMBER NEEDLE|THE BLACK CANDLE|VULCAN'S EYE|THE SLAG SPIRE|THE BRANDING IRON|ASHPIERCER|THE LAST CHIMNEY|THE DARK LANCE",
                "THE CHARRED WYRM|THE GRATE|THE BURNT KEEL|RIBS OF THE FORGE|THE FIRE CAGE|THE BLACK SERPENT|THE CINDER SPINE|THE IRON HOOPS|THE PYRE|DRAGON'S LEAVINGS"); break;
            case WeatherKind.Aurora: all = Pick(form,
                "THE SINGING DOOR|PRISMGATE|THE LIGHT BRIDGE|THE CHIME VAULT|EMERALD YOKE|GLIMMERSPAN|THE HUMMING ARCH|THE GREEN LINTEL|THE RESONANT BOW|DAWN CROSSING|THE VERDANT DOOR|SHARDBRIDGE",
                "THE CHOIR|CRYSTAL WOOD|THE CHANDELIER|THE GLASS ORCHARD|THE TUNING FORKS|SHARDGROVE|THE BRIGHT MAZE|THE LUMEN COURT|THE HARP|THE GREEN CATHEDRAL",
                "THE HIGH NOTE|LUMEN SPIRE|THE TEAL LANCE|THE SONGNEEDLE|THE LIGHT WELL|STARCATCHER|THE CRYSTAL MAST|THE EYE OF VASH|AURORA'S PIN|THE BEACON SHARD",
                "THE GLASS LEVIATHAN|THE XYLOPHONE|RIBS OF LIGHT|THE SHINING KEEL|THE CRYSTAL CAGE|THE SONG'S SPINE|THE HARPSTRINGS|THE GREEN SERPENT|THE BRIGHT HOOPS|THE ECHOING HULL"); break;
            case WeatherKind.Quiet: all = Pick(form,
                "THE SHUT MOUTH|THE NAMELESS DOOR|THE BLIND ARCH|THE MUTE BRIDGE|THE GREY LINTEL|NOWHERE GATE|THE HOLLOW YOKE|THE UNLIT SPAN|THE LAST DOOR|THE STILL VAULT|THE ABSENT GATE|SILENT CROSSING",
                "THE LISTENERS|THE MOURNERS|THE GREY CROWD|THE WITNESSES|THE STOPPED CLOCKS|THE JURY|THE UNSPOKEN|THE DARK WOOD|THE WAITING ROOM|THE FORGOTTEN",
                "THE FINAL WORD|THE GRAVESTONE|THE SILENCE|THE BLIND EYE|THE UNRUNG BELL|THE LONG SHADOW|THE BLACK STYLUS|THE UNANSWERED|THE ONE WHO STAYED|THE COLD FINGER",
                "THE UNBURIED|THE LAST BREATH|THE EMPTY CAGE|THE GREY KEEL|THE HUSHED BEAST|THE LONG ABSENCE|THE BARE RIBS|THE NAMELESS WRECK|THE STILL SERPENT|THE BROKEN HOOPS"); break;
            default: all = Pick(form,
                "THE MOSSGATE|RAINBRIDGE|THE GREEN DOOR|THE DRIPPING VAULT|FERNSPAN|THE MISTY LINTEL|HERON'S BOW|THE OLD YOKE|THE WEEPING ARCH|CLOUD CROSSING|THE GARDENER'S GATE|THE FALLEN BRIDGE",
                "THE HANGING GARDENS|KARSTWOOD|THE GREEN GIANTS|THE MIST COURT|THE STONE ORCHARD|THE BEARDED KINGS|THE CLOUDCOMBERS|THE FERN MAZE|HERON'S ROOST|THE OLD FOREST",
                "THE GREEN NEEDLE|RAINCATCHER|THE CLOUDPIN|THE HERMIT|THE STORM'S EYE|MOSSBACK SPIRE|THE TALL GARDEN|THE LIGHTNING ROD|VESSA'S THIMBLE|THE MISTPIERCER",
                "THE SUNKEN WHALE|THE GREEN KEEL|THE MOSSY RIBS|THE DROWNED SERPENT|THE OVERGROWN HULL|THE TRELLIS|THE STONE CROQUET|THE GIANT'S BASKET|THE RAIN CAGE|THE LOST LEVIATHAN"); break;
        }
        var names = all.Split('|');
        int lap = index / names.Length;
        string name = names[index % names.Length];
        if (lap == 0) return name;
        if (name.StartsWith("THE ")) name = name.Substring(4);
        string[] again = { "THE FAR ", "THE OTHER ", "THE LESSER ", "THE LOST " };
        return again[(lap - 1) % again.Length] + name;
    }

    static string Pick(Shape form, string arch, string pillars, string needle, string bones)
        => form == Shape.Arch ? arch : form == Shape.Pillars ? pillars : form == Shape.Needle ? needle : bones;

    // ── Plans ────────────────────────────────────────────────────────────────

    // One piece of rock. p is in the solid's own frame: turned by `turn` about
    // the landmark's Y axis and moved by `at`; y is the landmark's y.
    class Solid
    {
        public System.Func<Vector3, float> body;  // < 0 inside
        public System.Func<Vector3, float> clear; // > 0 where it must stay open, may be null
        public Vector2 at;
        public float turn, cell = 3.5f;
        public Vector3 min, max;
        public float foot;                        // ground height where it stands
        public float height = 100f;
        public float rough = 1f, grain = 1f;      // weathering depth and feature size
        public Prism[] gems;                      // crystals are drawn as such, not carved
        public int cracks;                        // glowing seams
        public readonly List<Core> cores = new List<Core>();
        public int firstVertex, endVertex, firstIndex;
    }

    // A stretch of a solid that gets boxes: measured from the axis outwards.
    struct Core
    {
        public Vector3 at, axis, right;
        public float half, reach;
        public int boxes;
        public Prism gem; // measure this crystal alone, not whatever it leans on
    }

    float Range(System.Random rng, float a, float b) => a + (b - a) * (float)rng.NextDouble();

    Vector3 Out(Solid s, Vector3 p) => new Vector3(s.at.x, 0f, s.at.y) + Quaternion.Euler(0f, s.turn, 0f) * p;

    // Lowest ground under a footprint, relative to local y = 0.
    float FootAt(Vector3 local, float r)
    {
        if (heightAt == null) return 0f;
        float low = float.MaxValue;
        for (int i = 0; i < 5; i++)
        {
            var o = i == 0 ? Vector2.zero : new Vector2((i & 1) == 0 ? r : -r, i < 3 ? r : -r) * 0.7f;
            low = Mathf.Min(low, heightAt(Home + new Vector2(local.x, local.z) + o));
        }
        return low - Ground;
    }

    void PlanArch(System.Random rng, int index, float S, float D)
    {
        Radius = S * 0.5f + 20f;
        int style = index % 4; // bow, windowed bridge, twin bows, fat bridge
        var s = new Solid { turn = yaw, cell = style == 2 ? 4.3f : 3.8f, height = D, cracks = 9, rough = 0.95f };
        solids.Add(s);
        float clearH = D * 0.56f;
        s.clear = p => Mathf.Min(clearH - p.y, 52f - Mathf.Abs(p.z));
        if (style == 0 || style == 2)
        {
            float T = Range(rng, 22f, 29f), H = D * Range(rng, 0.8f, 0.98f) + T * 0.5f;
            float hang = style == 2 ? 17f : 0f;
            var a = Bow(rng, S, H, T, -hang);
            if (style == 0)
            {
                s.body = a.Sdf;
                AddCores(s, a, 2, 3);
            }
            else
            {
                float t2 = Range(rng, 18f, 21f);
                var b = Bow(rng, S * 0.97f, Mathf.Max(D * 0.69f + t2 * 0.5f + 4f, H * 0.8f), t2, hang + 3f);
                s.body = p => Smin(a.Sdf(p), b.Sdf(p), 7f);
                AddCores(s, a, 2, 3);
                AddCores(s, b, 2, 2);
            }
            float w = hang + T * 1.35f + 8f;
            Top = H + T * 0.5f + 8f;
            s.min = new Vector3(-w, -9f, -S * 0.5f - 12f);
            s.max = new Vector3(w, Top, S * 0.5f + 12f);
            return;
        }

        bool window = style == 1;
        float under = D * Range(rng, 0.66f, 0.72f), wide = Mathf.Max(S * 0.36f, 80f);
        float crown = window ? under + Range(rng, 52f, 58f) : Mathf.Max(D * Range(rng, 0.98f, 1.06f), under + 26f);
        float W = window ? Range(rng, 11f, 13f) : Range(rng, 14f, 19f);
        float slip = Range(rng, -8f, 8f), sway = Range(rng, -7f, 7f), ph = Range(rng, 0f, 6f);
        Vector3 fwd = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
        float rimA = Rim(fwd * S * 0.5f, D), rimB = Rim(-fwd * S * 0.5f, D);
        float eyeZ = Range(rng, -10f, 10f), eyeY = under + (crown - under) * 0.53f;
        System.Func<float, float> roof = z =>
        {
            float rim = z > 0f ? rimA : rimB, t = Mathf.Clamp01(Mathf.Abs(z) / (S * 0.5f + 4f));
            float bump = 3f * Mathf.Sin(z * 0.045f + ph) + 2f * Mathf.Sin(z * 0.11f + ph * 2f);
            return Mathf.Lerp(crown + bump, rim - 6f, t * t * (3f - 2f * t));
        };
        System.Func<float, float> breadth = z =>
        {
            float t = Mathf.Abs(z) / (S * 0.5f);
            return W * (1f + 0.9f * t * t) + 1.6f * Mathf.Sin(z * 0.07f + ph);
        };
        s.body = p =>
        {
            float hole = (1f - Super((p.z - slip) / wide, Mathf.Max(0f, p.y) / under, 2.3f)) * Mathf.Min(wide, under) * 0.85f;
            float d = Smax(hole, (p.y - roof(p.z)) * 0.9f, 7f);
            d = Smax(d, Mathf.Abs(p.x - sway * Mathf.Cos(p.z * 0.02f)) - breadth(p.z), 9f);
            if (window)
            {
                float e = (1f - Super((p.z - eyeZ) / 46f, (p.y - eyeY) / ((crown - under) * 0.27f), 2f)) * 13f;
                d = Smax(d, e, 5f);
            }
            return Mathf.Max(d, Mathf.Abs(p.z) - S * 0.5f - 10f);
        };
        Top = Mathf.Max(crown, Mathf.Max(rimA, rimB)) + 10f;
        float half = W * 2f + 10f;
        s.cell = 4.3f;
        s.min = new Vector3(-half, -9f, -S * 0.5f - 14f);
        s.max = new Vector3(half, Top, S * 0.5f + 14f);
        // Upright slices of the deck; the legs are whatever stands past the opening.
        int n = Mathf.CeilToInt(S / 13f);
        for (int i = 0; i < n; i++)
        {
            float z = Mathf.Lerp(-S * 0.5f, S * 0.5f, (i + 0.5f) / n), hw = S * 0.5f / n;
            float k = Mathf.Clamp01(1f - Mathf.Pow(Mathf.Abs(z - slip) / wide, 2.3f));
            float lo = Mathf.Abs(z - slip) >= wide ? -8f : under * Mathf.Pow(k, 1f / 2.3f), hi = roof(z);
            if (!window || Mathf.Abs(z - eyeZ) > 48f) { Slice(s, z, lo, hi, hw); continue; }
            float gap = (crown - under) * 0.27f * Mathf.Sqrt(1f - Mathf.Pow((z - eyeZ) / 48f, 2f));
            Slice(s, z, lo, eyeY - gap, hw);
            Slice(s, z, eyeY + gap, hi, hw);
        }
    }

    float Rim(Vector3 local, float depth)
        => heightAt == null ? depth : Mathf.Clamp(heightAt(Home + new Vector2(local.x, local.z)) - Ground, depth * 0.75f, depth * 1.1f);

    static void Slice(Solid s, float z, float lo, float hi, float half)
    {
        if (hi - lo < 5f) return;
        s.cores.Add(new Core { at = new Vector3(0f, (lo + hi) * 0.5f, z), axis = Vector3.forward, right = Vector3.right,
                               half = half, reach = Mathf.Max(60f, (hi - lo) * 0.7f), boxes = 2 });
    }

    // A freestanding arch: legs run down the canyon walls to the floor.
    Tube Bow(System.Random rng, float S, float H, float T, float hang)
    {
        const int n = 22;
        var t = new Tube(n + 1) { squash = Range(rng, 1.05f, 1.25f) };
        float aL = Mathf.Max(S * Range(rng, 0.355f, 0.385f), 60f + T * 0.85f), aR = Mathf.Max(S * Range(rng, 0.355f, 0.385f), 60f + T * 0.85f);
        float skew = Range(rng, -14f, 14f), heavy = Range(rng, -0.35f, 0.35f), ph = Range(rng, 0f, 6f), pow = 2f / Range(rng, 2.15f, 2.5f);
        for (int i = 0; i <= n; i++)
        {
            float a = Mathf.PI * i / n, c = Mathf.Cos(a), h = Pow(Mathf.Sin(a), pow);
            float y = H * h, z = (c < 0f ? -aL : aR) * Mathf.Pow(Mathf.Abs(c), pow) + skew * h;
            if (i == 0 || i == n) { y = -12f; z *= 1.05f; }
            z += 2.5f * Mathf.Sin(i * 1.9f + ph) * (1f - h);
            float x = hang * (0.25f + 0.75f * h) + 3f * Mathf.Sin(i * 0.9f + ph) * h;
            t.p[i] = new Vector3(x, y, z);
            float leg = 1f - h;
            t.r[i] = T * 0.5f * (1f + (0.85f + (c < 0f ? heavy : -heavy)) * leg) * (1f + 0.13f * Mathf.Sin(i * 1.35f + ph * 2f));
        }
        return t;
    }

    static void AddCores(Solid s, Tube t, int step, int boxes)
    {
        for (int i = 0; i + 1 < t.p.Length; i += step)
        {
            int j = Mathf.Min(i + step, t.p.Length - 1);
            Vector3 d = t.p[j] - t.p[i], mid = (t.p[i] + t.p[j]) * 0.5f;
            if (step > 1) mid = Vector3.Lerp(mid, t.p[(i + j) / 2], 0.5f);
            s.cores.Add(new Core { at = mid, axis = d.normalized, right = t.flat, half = d.magnitude * 0.5f,
                                   reach = 40f, boxes = boxes });
        }
    }

    // Standing stones. Widths are fractions of R from foot to top.
    static readonly float[] Hoodoo = { 1f, 0.84f, 0.72f, 0.63f, 0.57f, 0.52f, 0.5f, 0.62f, 1.02f, 0.94f };
    static readonly float[] Butte = { 1f, 0.9f, 0.84f, 0.8f, 0.79f, 0.76f, 0.77f, 0.73f, 0.72f, 0.6f };
    static readonly float[] Karst = { 0.86f, 0.82f, 0.86f, 0.93f, 0.97f, 0.96f, 0.9f, 0.8f, 0.62f, 0.34f };
    static readonly float[] Fang = { 1f, 0.88f, 0.79f, 0.71f, 0.62f, 0.53f, 0.44f, 0.35f, 0.24f, 0.08f };
    static readonly float[] Chimney = { 1.04f, 0.92f, 0.84f, 0.78f, 0.72f, 0.64f, 0.52f, 0.42f, 0.34f, 0.18f };
    static readonly float[] Organ = { 1f, 0.88f, 0.82f, 0.79f, 0.77f, 0.76f, 0.75f, 0.74f, 0.73f, 0.72f };
    static readonly float[] Slab = { 1f, 0.98f, 0.95f, 0.93f, 0.9f, 0.88f, 0.86f, 0.84f, 0.8f, 0.76f };

    class Column
    {
        public float x, z, y0, y1, r, squash = 1f, turn;
        public Vector2 lean;   // how far the top stands off the foot
        public float[] outline;
        public float blunt = 0.35f; // how rounded the top is

        public Vector2 Axis(float t) => new Vector2(x, z) + lean * (0.45f * t + 0.55f * t * t);

        public float Sdf(Vector3 p)
        {
            float t = Mathf.Clamp01((p.y - y0) / (y1 - y0));
            Vector2 c = Axis(t);
            float dx = p.x - c.x, dz = p.z - c.y, wide = r * Eval(outline, t);
            float d;
            if (squash < 0.999f)
            {
                float cs = Mathf.Cos(turn), sn = Mathf.Sin(turn);
                float a = dx * cs + dz * sn, b = (dz * cs - dx * sn) / squash;
                d = (Mathf.Sqrt(a * a + b * b) - wide) * Mathf.Lerp(squash, 1f, 0.35f);
            }
            else d = Mathf.Sqrt(dx * dx + dz * dz) - wide;
            return Smax(d * 0.95f, p.y - y1, Mathf.Max(1.5f, r * blunt));
        }
    }

    // A six-sided crystal with a pointed end.
    class Prism
    {
        public Vector3 foot;
        public Quaternion inv; // landmark to crystal
        public float length, r, spin;

        public float Sdf(Vector3 p)
        {
            Vector3 q = inv * (p - foot);
            float cs = Mathf.Cos(spin), sn = Mathf.Sin(spin), a = q.x * cs + q.z * sn, b = q.z * cs - q.x * sn;
            float hex = Mathf.Max(Mathf.Abs(a), Mathf.Max(Mathf.Abs(a * 0.5f + b * 0.866f), Mathf.Abs(a * 0.5f - b * 0.866f)));
            return Mathf.Max(hex - r * (1.08f - 0.2f * Mathf.Clamp01(q.y / length)), hex * 0.82f + (q.y - length) * 0.57f);
        }
    }

    void PlanPillars(System.Random rng)
    {
        Radius = 260f;
        int want = rng.Next(19, 27);
        var spots = new List<Vector3>(); // x, z, reach
        var tops = new List<Vector4>();  // top centre, wide enough to hang an arch on
        for (int tries = 0; tries < 4000 && spots.Count < want; tries++)
        {
            float big = Mathf.Pow((float)rng.NextDouble(), 1.3f);
            if (tries > 500) big *= 0.25f; // small ones fill the gaps
            float R = Mathf.Lerp(11f, 20f, big);
            float h = Mathf.Clamp(Mathf.Lerp(62f, 132f, big) * Range(rng, 0.8f, 1.35f), 50f, 146f);
            var lean = Quaternion.Euler(0f, Range(rng, 0f, 360f), 0f) * Vector3.forward
                       * (tries < 500 && rng.NextDouble() < 0.3 ? Range(rng, 0.1f, 0.2f) * h : Range(rng, 0f, 0.04f) * h);
            float reach = R * 1.04f + lean.magnitude * 0.5f;
            float a = Range(rng, 0f, Mathf.PI * 2f), at = Mathf.Sqrt((float)rng.NextDouble()) * (Radius - reach);
            var mid = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * at;
            bool ok = true;
            foreach (var o in spots)
                if ((new Vector2(o.x, o.y) - mid).magnitude < o.z + reach + 58f) { ok = false; break; }
            if (!ok) continue;
            spots.Add(new Vector3(mid.x, mid.y, reach));
            var foot = mid - new Vector2(lean.x, lean.z) * 0.5f;
            float g = FootAt(new Vector3(foot.x, 0f, foot.y), R);
            tops.Add(StandPillar(rng, foot, g, h, R, new Vector2(lean.x, lean.z), spots.Count - 1));
        }

        // A couple of neighbours share a lintel, high enough to race under.
        int lintels = kind == WeatherKind.Aurora ? 1 : rng.Next(2, 4);
        var used = new HashSet<int>();
        for (int pass = 0; pass < lintels; pass++)
        {
            float best = 112f;
            int bi = -1, bj = -1;
            for (int i = 0; i < tops.Count; i++)
                for (int j = i + 1; j < tops.Count; j++)
                {
                    if (used.Contains(i) || used.Contains(j) || tops[i].y < 62f || tops[j].y < 62f) continue;
                    if (tops[i].w < 7f || tops[j].w < 7f || Mathf.Abs(tops[i].y - tops[j].y) > 45f) continue;
                    float d = new Vector2(tops[i].x - tops[j].x, tops[i].z - tops[j].z).magnitude;
                    if (d < best) { best = d; bi = i; bj = j; }
                }
            if (bi < 0) break;
            used.Add(bi); used.Add(bj);
            Lintel(rng, tops[bi], tops[bj], best);
        }
    }

    Vector4 StandPillar(System.Random rng, Vector2 foot, float g, float h, float R, Vector2 lean, int nth)
    {
        var s = new Solid { at = foot, foot = g, cell = 4.5f, height = h, rough = Mathf.Lerp(0.6f, 1f, (R - 11f) / 9f), grain = 0.85f, cracks = 4 };
        solids.Add(s);
        float y0 = g - 8f, y1 = g + h, side = Mathf.Max(R * 1.35f, 14f), lx = lean.x, lz = lean.y;
        s.min = new Vector3(Mathf.Min(0f, lx) - side, y0, Mathf.Min(0f, lz) - side);
        s.max = new Vector3(Mathf.Max(0f, lx) + side, y1 + 7f, Mathf.Max(0f, lz) + side);
        Top = Mathf.Max(Top, y1 + 7f);

        if (kind == WeatherKind.Aurora)
        {
            // A cluster: one great crystal and lesser ones splayed about its foot.
            int count = rng.Next(3, 6);
            var gems = new Prism[count];
            Vector3 axis = new Vector3(lx, h, lz);
            for (int i = 0; i < count; i++)
            {
                float a = Range(rng, 0f, 360f);
                Vector3 off = i == 0 ? Vector3.zero : Quaternion.Euler(0f, a, 0f) * Vector3.forward * R * 0.46f;
                Vector3 dir = i == 0 ? axis : axis * 0.8f / h + off / R * Range(rng, 0.12f, 0.3f);
                float len = i == 0 ? axis.magnitude + 8f : h * Range(rng, 0.3f, 0.72f);
                gems[i] = new Prism { foot = new Vector3(off.x, y0, off.z), length = len, r = R * (i == 0 ? 0.64f : Range(rng, 0.3f, 0.44f)),
                                      inv = Quaternion.Inverse(Quaternion.FromToRotation(Vector3.up, dir.normalized)), spin = Range(rng, 0f, 1f) };
                // Nothing may lean out of the envelope its neighbours were spaced by.
                Vector3 tip = off + dir.normalized * len;
                float far = new Vector2(tip.x - lx, tip.z - lz).magnitude;
                if (i > 0 && far > R * 1.1f && off.sqrMagnitude > 0f)
                    gems[i].inv = Quaternion.Inverse(Quaternion.FromToRotation(Vector3.up, (axis / h + off / R * 0.05f).normalized));
            }
            s.gems = gems;
            s.body = p =>
            {
                float d = gems[0].Sdf(p);
                for (int i = 1; i < gems.Length; i++) d = Mathf.Min(d, gems[i].Sdf(p));
                return d;
            };
            GemCores(s, 60f);
            return new Vector4(foot.x + lx, y1 - R, foot.y + lz, R * 0.6f);
        }

        var main = new Column { y0 = y0, y1 = y1, r = R, lean = lean, turn = Range(rng, 0f, 3f), squash = Range(rng, 0.72f, 1f) };
        double roll = rng.NextDouble();
        switch (kind)
        {
            case WeatherKind.Dust: main.outline = roll < 0.45 ? Hoodoo : Butte; main.blunt = 0.18f; break;
            case WeatherKind.Snow: main.outline = roll < 0.75 ? Fang : Butte; main.blunt = 0.2f; break;
            case WeatherKind.Ember: main.outline = Organ; main.blunt = 0.1f; main.squash = 1f; break;
            case WeatherKind.Quiet: main.outline = Slab; main.blunt = 0.08f; main.squash = Range(rng, 0.45f, 0.75f); break;
            default: main.outline = Karst; main.blunt = 0.55f; break;
        }
        // Lesser stones fused to its flank break the silhouette.
        int extra = main.outline == Hoodoo ? 0 : rng.Next(1, 3);
        var flank = new Column[extra];
        for (int i = 0; i < extra; i++)
        {
            float a = Range(rng, 0f, 6.28f), r = R * Range(rng, 0.42f, 0.58f);
            flank[i] = new Column
            {
                x = Mathf.Cos(a) * (R * 1.05f - r), z = Mathf.Sin(a) * (R * 1.05f - r), y0 = y0, y1 = g + h * Range(rng, 0.38f, 0.8f),
                r = r, lean = lean * 0.6f, outline = main.outline, blunt = main.blunt, turn = a
            };
        }
        s.body = p =>
        {
            float d = main.Sdf(p);
            for (int i = 0; i < flank.Length; i++) d = Smin(d, flank[i].Sdf(p), 2.5f);
            return d;
        };
        Stack(s, Vector3.zero, lean, y0, y1 - 1f, 17f);
        return new Vector4(foot.x + lx, y1, foot.y + lz, main.outline == Fang ? 0f : R * 0.7f);
    }

    // Upright cores following a column's lean.
    static void Stack(Solid s, Vector3 foot, Vector2 lean, float y0, float y1, float step, float reach = 45f, int boxes = 2)
    {
        int n = Mathf.Max(2, Mathf.CeilToInt((y1 - y0) / step));
        Vector3 last = foot + Vector3.up * y0;
        for (int i = 1; i <= n; i++)
        {
            float t = i / (float)n, k = 0.45f * t + 0.55f * t * t;
            var next = new Vector3(foot.x + lean.x * k, Mathf.Lerp(y0, y1, t), foot.z + lean.y * k);
            s.cores.Add(new Core { at = (last + next) * 0.5f, axis = (next - last).normalized, right = Vector3.right,
                                   half = (next - last).magnitude * 0.5f, reach = reach, boxes = boxes });
            last = next;
        }
    }

    void Lintel(System.Random rng, Vector4 a, Vector4 b, float gap)
    {
        var s = new Solid { cell = 3f, rough = 0.5f, grain = 0.7f, height = 40f };
        solids.Add(s);
        var d = new Vector3(b.x - a.x, 0f, b.z - a.z);
        s.turn = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
        s.at = new Vector2(a.x + b.x, a.z + b.z) * 0.5f;
        float thick = Range(rng, 5f, 6.5f), rise = gap * Range(rng, 0.16f, 0.26f), drop = 9f;
        const int n = 9;
        var t = new Tube(n + 1) { squash = 1.1f };
        for (int i = 0; i <= n; i++)
        {
            float u = i / (float)n, up = Mathf.Sin(u * Mathf.PI);
            t.p[i] = new Vector3(1.5f * Mathf.Sin(i * 1.7f), Mathf.Lerp(a.y, b.y, u) - drop + rise * up, (u - 0.5f) * gap);
            t.r[i] = thick * (1.35f - 0.35f * up) * (1f + 0.1f * Mathf.Sin(i * 2.3f));
        }
        s.body = t.Sdf;
        AddCores(s, t, 1, 2);
        float hi = Mathf.Max(a.y, b.y) - drop + rise + thick * 1.4f + 3f;
        s.foot = Mathf.Min(a.y, b.y) - 100f;
        s.min = new Vector3(-13f, Mathf.Min(a.y, b.y) - drop - thick * 2f - 3f, -gap * 0.5f - 10f);
        s.max = new Vector3(13f, hi, gap * 0.5f + 10f);
        Top = Mathf.Max(Top, hi);
    }

    Prism Gem(System.Random rng, Vector3 foot, Vector3 tip, float r)
        => new Prism { foot = foot, length = (tip - foot).magnitude, r = r, spin = Range(rng, 0f, 1f),
                       inv = Quaternion.Inverse(Quaternion.FromToRotation(Vector3.up, (tip - foot).normalized)) };

    void PlanNeedle(System.Random rng, int index)
    {
        float H = Range(rng, 252f, 288f);
        Radius = 88f;
        Top = H + 9f;
        var s = new Solid { turn = yaw, cell = 4.4f, height = H, rough = 1.25f, grain = 1.5f, cracks = 12 };
        solids.Add(s);
        s.foot = FootAt(Vector3.zero, 50f);
        float g = s.foot, y0 = g - 8f, flip = rng.Next(2) == 0 ? 1f : -1f;
        s.min = new Vector3(-84f, y0, -42f);
        s.max = new Vector3(84f, Top, 42f);

        if (kind == WeatherKind.Aurora)
        {
            // Two great crystals fallen together, a third standing on their shoulders.
            var gems = new[]
            {
                Gem(rng, new Vector3(-flip * 70f, y0, 0f), new Vector3(flip * 14f, g + 205f, 4f), 17f),
                Gem(rng, new Vector3(flip * 70f, y0, 0f), new Vector3(-flip * 12f, g + 172f, -5f), 15.5f),
                Gem(rng, new Vector3(-flip * 5f, g + 105f, 0f), new Vector3(flip * 11f, g + H, 0f), 19f),
                Gem(rng, new Vector3(-flip * 63f, y0, 10f), new Vector3(-flip * 73f, g + 76f, 25f), 9.5f),
                Gem(rng, new Vector3(flip * 63f, y0, -10f), new Vector3(flip * 76f, g + 58f, -26f), 9f),
                Gem(rng, new Vector3(-flip * 58f, y0, -11f), new Vector3(-flip * 52f, g + 50f, -29f), 8f)
            };
            s.gems = gems;
            s.body = p =>
            {
                float d = gems[0].Sdf(p);
                for (int i = 1; i < gems.Length; i++) d = Mathf.Min(d, gems[i].Sdf(p));
                return d;
            };
            s.clear = p => 44f - 0.48f * (p.y - g) - Mathf.Abs(p.x); // the A between them
            GemCores(s, 45f);
            return;
        }

        if (index % 2 == 0)
        {
            // A blade with its eye low down, pinched in to one side, drawn out to a point.
            float eyeY = g + Range(rng, 48f, 56f), eyeA = 30f, eyeB = Range(rng, 64f, 74f), lean = flip * Range(rng, 8f, 16f);
            float[] wide = { 67f, 60f, 56f, 55f, 54f, 50f, 40f, 25f, 20f, 18f, 15f, 8f };
            float[] deep = { 33f, 27f, 24f, 23f, 23f, 23f, 21f, 18f, 15f, 12f, 9f, 5f };
            bool horn = index % 4 == 2;
            var second = new Column { x = -flip * 26f, y0 = g + 90f, y1 = g + H * 0.68f, r = 15f, lean = new Vector2(-flip * 7f, 0f), outline = Fang, blunt = 0.2f };
            s.body = p =>
            {
                float t = Mathf.Clamp01((p.y - g) / H), w = Eval(wide, t), k = Eval(deep, t);
                float round = Mathf.Min(w, k) * 0.85f;
                float ax = Mathf.Max(0f, Mathf.Abs(p.x - lean * t * t * 2f) - w + round), az = Mathf.Max(0f, Mathf.Abs(p.z) - k + round);
                float inner = Mathf.Max(Mathf.Abs(p.x - lean * t * t * 2f) - w, Mathf.Abs(p.z) - k);
                float d = Mathf.Sqrt(ax * ax + az * az) - round;
                if (ax <= 0f && az <= 0f) d = Mathf.Min(d, inner);
                d = Smax(d * 0.92f, p.y - g - H, 5f);
                if (horn) d = Smin(d, second.Sdf(p), 6f);
                float eye = (1f - Super(p.x / eyeA, (p.y - eyeY) / eyeB, 2.1f)) * eyeA;
                return Smax(d, eye, 5f);
            };
            s.clear = p => (1f - Super(p.x / 27.5f, (p.y - eyeY) / (eyeB - 4f), 2f)) * 26f;
            int legs = 9;
            for (int i = 0; i < legs; i++)
            {
                float lo = Mathf.Lerp(y0, eyeY + eyeB, i / (float)legs), hi = Mathf.Lerp(y0, eyeY + eyeB, (i + 1f) / legs), y = (lo + hi) * 0.5f;
                float q = Mathf.Abs((y - eyeY) / eyeB), open = q < 1f ? eyeA * Mathf.Pow(1f - Mathf.Pow(q, 2.1f), 1f / 2.1f) : 0f;
                float edge = Eval(wide, (y - g) / H);
                for (int side = -1; side <= 1; side += 2)
                    s.cores.Add(new Core { at = new Vector3(side * (open + edge) * 0.5f, y, 0f), axis = Vector3.up, right = Vector3.right,
                                           half = (hi - lo) * 0.5f, reach = 45f, boxes = 3 });
            }
            for (int i = 0; i < 11; i++)
            {
                float lo = Mathf.Lerp(eyeY + eyeB, g + H - 3f, i / 11f), hi = Mathf.Lerp(eyeY + eyeB, g + H - 3f, (i + 1f) / 11f), t = ((lo + hi) * 0.5f - g) / H;
                s.cores.Add(new Core { at = new Vector3(lean * t * t * 2f, (lo + hi) * 0.5f, 0f), axis = Vector3.up, right = Vector3.right,
                                       half = (hi - lo) * 0.5f, reach = 60f, boxes = 3 });
            }
            if (horn) Stack(s, new Vector3(second.x, 0f, 0f), second.lean, g + 125f, second.y1 - 6f, 15f, 30f);
            return;
        }

        // A spire with a flying buttress: the eye is the gap between them.
        s.rough = 0.8f; // slender rock: too much weather would saw it through
        var spire = new Column { x = -flip * 40f, y0 = y0, y1 = g + H, r = 25f, lean = new Vector2(flip * 22f, 0f), outline = Chimney, blunt = 0.12f, squash = 0.85f };
        var shoulder = new Column { x = -flip * 45f, z = 9f, y0 = y0, y1 = g + H * 0.55f, r = 17f, lean = new Vector2(flip * 10f, 5f), outline = Fang, blunt = 0.2f };
        const int m = 14;
        var prop = new Tube(m + 1) { squash = 1.15f };
        float spring = g + Range(rng, 138f, 152f);
        for (int i = 0; i <= m; i++)
        {
            float u = i / (float)m, a = u * Mathf.PI * 0.5f;
            prop.p[i] = new Vector3(flip * Mathf.Lerp(-34f, 55f, Pow(Mathf.Cos(a), 0.8f)), Mathf.Lerp(y0 - 4f, spring, Pow(Mathf.Sin(a), 0.85f)), 2f * Mathf.Sin(i * 0.8f));
            prop.r[i] = Mathf.Lerp(16f, 12.5f, Mathf.Sin(a)) * (1f + 0.1f * Mathf.Sin(i * 1.6f)) + (u > 0.8f ? (u - 0.8f) * 25f : 0f);
        }
        s.body = p => Smin(Smin(spire.Sdf(p), shoulder.Sdf(p), 8f), prop.Sdf(p), 7f);
        float hub = flip * 11f;
        s.clear = p => (1f - Super((p.x - hub) / 27.5f, (p.y - g - 66f) / 48f, 2.2f)) * 26f;
        Stack(s, new Vector3(spire.x, 0f, 0f), spire.lean, y0, g + H - 4f, 15f, 60f, 3);
        AddCores(s, prop, 1, 2);
    }

    void PlanBones(System.Random rng, int index)
    {
        int count = rng.Next(9, 14), style = index % 3; // open ribs, ribs on a spine, stone hoops
        float step = Range(rng, 42f, 50f), length = step * (count - 1), bend = Range(rng, 9f, 15f), phase = Range(rng, 0f, 6f);
        Radius = length * 0.5f + 72f;
        var fwd = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
        var right = Quaternion.Euler(0f, yaw, 0f) * Vector3.right;
        for (int i = 0; i < count; i++)
        {
            float along = i * step - length * 0.5f, drift = bend * Mathf.Sin(i * 0.75f + phase);
            Vector3 mid = fwd * along + right * drift;
            float belly = Mathf.Sin(Mathf.PI * (i + 0.7f) / (count + 0.4f)); // biggest amidships
            float W = Mathf.Lerp(40f, 50f, belly), H = Mathf.Lerp(62f, 92f, belly) * Range(rng, 0.93f, 1.07f);
            float thick = Mathf.Lerp(6f, 8.2f, belly);
            float gl = FootAt(mid - right * W, 6f), gr = FootAt(mid + right * W, 6f), g = Mathf.Min((gl + gr) * 0.5f, Mathf.Min(gl, gr) + 12f);
            var s = new Solid { turn = yaw + Range(rng, -5f, 5f), at = new Vector2(mid.x, mid.z), cell = 4.8f, foot = g, height = H,
                                rough = style == 2 ? 0.5f : 0.33f, grain = 0.62f, cracks = 3 };
            solids.Add(s);
            if (kind == WeatherKind.Aurora)
            {
                CrystalRib(rng, s, W, H, gl, gr, i % 2 == index % 2);
                continue;
            }
            float open = 31f, sky = Mathf.Min(H - 12f, 60f);
            s.clear = p => (1f - Super(p.x / open, Mathf.Max(0f, p.y - g) / sky, 2.4f)) * open;
            float rake = Range(rng, -3f, 5f); // they all lean aft a little
            bool broken = rng.NextDouble() < 0.22;
            var tubes = new List<Tube>();
            if (style == 2)
            {
                const int n = 18;
                int gapA = broken ? rng.Next(10, 14) : 99;
                var t = new Tube(broken ? gapA : n + 1) { flat = Vector3.forward, squash = Range(rng, 1.1f, 1.5f) };
                float ph = Range(rng, 0f, 6f);
                for (int k = 0; k < t.p.Length; k++)
                {
                    float a = Mathf.PI * k / n, h = Pow(Mathf.Sin(a), 0.85f), c = Mathf.Cos(a);
                    t.p[k] = new Vector3(-(W + 1.5f * Mathf.Sin(k * 1.4f + ph)) * Mathf.Sign(c) * Mathf.Pow(Mathf.Abs(c), 0.85f),
                                         Mathf.Lerp(k < n / 2 ? gl : gr, g, h) + (k == 0 || k == n ? -8f : H * h), rake * h);
                    t.r[k] = thick * (1.05f + 0.45f * (1f - h)) * (1f + 0.14f * Mathf.Sin(k * 1.9f + ph));
                }
                tubes.Add(t);
                if (broken) // the other stump
                {
                    var u = new Tube(4) { flat = Vector3.forward, squash = 1.2f };
                    for (int k = 0; k < 4; k++)
                    {
                        float a = Mathf.PI * (n - k) / n, h = Mathf.Pow(Mathf.Abs(Mathf.Sin(a)), 0.85f);
                        u.p[k] = new Vector3(W * Mathf.Pow(Mathf.Abs(Mathf.Cos(a)), 0.85f), Mathf.Lerp(gr, g, h) + (k == 0 ? -8f : H * h), rake * h);
                        u.r[k] = thick * (1.5f - 0.2f * k);
                    }
                    tubes.Add(u);
                }
            }
            else
            {
                float meet = style == 1 ? 0f : W * Range(rng, 0.24f, 0.4f);
                for (int side = -1; side <= 1; side += 2)
                {
                    const int n = 12;
                    bool snapped = broken && side > 0 && style == 0;
                    var t = new Tube(snapped ? 7 : n + 1) { flat = Vector3.forward, squash = 1.55f };
                    for (int k = 0; k < t.p.Length; k++)
                    {
                        float u = k / (float)n, a = u * Mathf.PI * 0.5f;
                        float x = Mathf.Lerp(meet, W, Pow(Mathf.Cos(a), 0.75f)) + 5f * Mathf.Sin(u * Mathf.PI) * (1f - u);
                        float y = H * Pow(Mathf.Sin(a), 0.95f);
                        t.p[k] = new Vector3(side * x, Mathf.Lerp(side < 0 ? gl : gr, g, u) + (k == 0 ? -8f : y), rake * u + 6f * u * u);
                        // Bone: knuckled at the foot, slender, tapering to a tip.
                        float tip = style == 1 ? 0.75f : 0.52f;
                        t.r[k] = thick * (k < 2 ? 1.18f : Mathf.Lerp(1.05f, tip, Mathf.Pow(u, 1.4f)));
                    }
                    tubes.Add(t);
                }
                if (style == 1)
                {
                    // Its vertebra, reaching for the next: gaps between them let the light in.
                    var v = new Tube(5) { flat = Vector3.right, squash = 1.3f };
                    for (int k = 0; k < 5; k++)
                    {
                        float u = k / 4f - 0.5f;
                        v.p[k] = new Vector3(0f, g + H + 3f - 2f * Mathf.Abs(u), 6f + rake + u * step * 0.82f);
                        v.r[k] = thick * (k == 2 ? 1.25f : k % 2 == 1 ? 0.75f : 0.95f);
                    }
                    tubes.Add(v);
                    var fin = new Tube(3) { flat = Vector3.right, squash = 0.6f };
                    for (int k = 0; k < 3; k++)
                    {
                        fin.p[k] = new Vector3(0f, g + H + 3f + k * 7f, 6f + rake - k * 5f);
                        fin.r[k] = thick * (0.9f - 0.3f * k);
                    }
                    tubes.Add(fin);
                }
            }
            s.min = Vector3.one * 1e9f;
            s.max = Vector3.one * -1e9f;
            foreach (var t in tubes)
            {
                AddCores(s, t, style == 2 || t.p.Length > 6 ? 2 : 1, 2);
                for (int k = 0; k < t.p.Length; k++)
                {
                    var pad = Vector3.one * (t.r[k] * 1.25f + 3.5f);
                    if (t.flat == Vector3.forward) pad.z = t.r[k] * t.squash + 3.5f; else pad.x = t.r[k] * Mathf.Max(1f, t.squash) + 3.5f;
                    s.min = Vector3.Min(s.min, t.p[k] - pad);
                    s.max = Vector3.Max(s.max, t.p[k] + pad);
                }
            }
            s.min.y = Mathf.Min(gl, gr) - 8f;
            Top = Mathf.Max(Top, s.max.y);
            var parts = tubes.ToArray();
            s.body = p =>
            {
                float d = parts[0].Sdf(p);
                for (int k = 1; k < parts.Length; k++) d = Smin(d, parts[k].Sdf(p), 3.5f);
                return d;
            };
        }
    }

    // Two sprays of crystal either side of the way; every other pair crosses overhead.
    void CrystalRib(System.Random rng, Solid s, float W, float H, float gl, float gr, bool crossed)
    {
        var gems = new List<Prism>();
        for (int side = -1; side <= 1; side += 2)
        {
            float g = (side < 0 ? gl : gr), y0 = g - 8f;
            gems.Add(Gem(rng, new Vector3(side * (W + 1f), y0, 0f), new Vector3(side * (W + Range(rng, -3f, 7f)), g + H * Range(rng, 0.62f, 0.95f), Range(rng, -7f, 7f)), Range(rng, 6.5f, 8f)));
            gems.Add(Gem(rng, new Vector3(side * (W + 6f), y0, 6f), new Vector3(side * (W + 20f), g + H * Range(rng, 0.3f, 0.55f), 14f), Range(rng, 4f, 5.5f)));
            gems.Add(Gem(rng, new Vector3(side * (W + 5f), y0, -5f), new Vector3(side * (W + 9f), g + H * Range(rng, 0.2f, 0.4f), -19f), Range(rng, 3.5f, 5f)));
            if (crossed)
                gems.Add(Gem(rng, new Vector3(side * (W + 1f), g + H * 0.5f, 0f), new Vector3(-side * Range(rng, 8f, 15f), g + H + Range(rng, 4f, 12f), side * 6f), Range(rng, 5f, 6f)));
        }
        s.gems = gems.ToArray();
        s.min = new Vector3(-W - 27f, Mathf.Min(gl, gr) - 8f, -26f);
        s.max = new Vector3(W + 27f, Mathf.Max(gl, gr) + H + 14f, 26f);
        Top = Mathf.Max(Top, s.max.y);
        var all = s.gems;
        s.body = p =>
        {
            float d = all[0].Sdf(p);
            for (int k = 1; k < all.Length; k++) d = Mathf.Min(d, all[k].Sdf(p));
            return d;
        };
        GemCores(s, 45f);
    }

    static void GemCores(Solid s, float step)
    {
        foreach (var gem in s.gems)
        {
            var rot = Quaternion.Inverse(gem.inv);
            Vector3 a = gem.foot, b = a + rot * Vector3.up * (gem.length - gem.r * 0.7f);
            int n = Mathf.CeilToInt(gem.length / step);
            for (int k = 0; k < n; k++)
                s.cores.Add(new Core { at = Vector3.Lerp(a, b, (k + 0.5f) / n), axis = rot * Vector3.up, gem = gem, boxes = 2, reach = gem.r * 1.3f,
                                       right = rot * Quaternion.Euler(0f, -gem.spin * Mathf.Rad2Deg, 0f) * Vector3.right, half = (b - a).magnitude * 0.5f / n });
        }
    }

    // ── Distance helpers ─────────────────────────────────────────────────────

    // Round rock along a polyline, `squash` times as thick along `flat`.
    class Tube
    {
        public readonly Vector3[] p;
        public readonly float[] r;
        public Vector3 flat = Vector3.right;
        public float squash = 1f;
        public Tube(int n) { p = new Vector3[n]; r = new float[n]; }

        float[] seg;  // per stretch: start, run, 1/length^2, middle, bounding radius
        int hint;     // where the last sample was nearest; the next one usually is too

        void Prepare()
        {
            seg = new float[(p.Length - 1) * 11];
            for (int i = 0, k = 0; i + 1 < p.Length; i++)
            {
                Vector3 a = p[i], d = p[i + 1] - a, m = a + d * 0.5f;
                seg[k++] = a.x; seg[k++] = a.y; seg[k++] = a.z;
                seg[k++] = d.x; seg[k++] = d.y; seg[k++] = d.z;
                seg[k++] = 1f / d.sqrMagnitude;
                seg[k++] = m.x; seg[k++] = m.y; seg[k++] = m.z;
                seg[k++] = d.magnitude * 0.5f + Mathf.Max(r[i], r[i + 1]);
            }
        }

        public float Sdf(Vector3 q)
        {
            if (seg == null) Prepare();
            var g = seg;
            int n = p.Length - 1, from = hint;
            float best = 1e9f, fat = Mathf.Max(1f, squash), thin = 1f / squash - 1f;
            float fx = flat.x, fy = flat.y, fz = flat.z, qx = q.x, qy = q.y, qz = q.z;
            for (int c = 0; c < n; c++)
            {
                int i = from + c;
                if (i >= n) i -= n;
                int k = i * 11;
                float mx = qx - g[k + 7], my = qy - g[k + 8], mz = qz - g[k + 9], far = (best + g[k + 10]) * fat;
                if (mx * mx + my * my + mz * mz > far * far) continue;
                float x = qx - g[k], y = qy - g[k + 1], z = qz - g[k + 2], ax = g[k + 3], ay = g[k + 4], az = g[k + 5];
                float t = (x * ax + y * ay + z * az) * g[k + 6];
                t = t < 0f ? 0f : t > 1f ? 1f : t;
                x -= ax * t; y -= ay * t; z -= az * t;
                float side = (x * fx + y * fy + z * fz) * thin;
                x += fx * side; y += fy * side; z += fz * side;
                float e = Mathf.Sqrt(x * x + y * y + z * z) - r[i] - (r[i + 1] - r[i]) * t;
                if (e < best) { best = e; hint = i; }
            }
            return best * Mathf.Min(1f, squash);
        }
    }

    // Sin(pi) is a hair below zero, and a power of that is not a number.
    static float Pow(float x, float p) => Mathf.Pow(Mathf.Max(0f, x), p);

    static float Super(float x, float y, float p)
        => Mathf.Pow(Mathf.Pow(Mathf.Abs(x), p) + Mathf.Pow(Mathf.Abs(y), p), 1f / p);

    static float Smin(float a, float b, float k)
    {
        float h = Mathf.Max(0f, k - Mathf.Abs(a - b)) / k;
        return Mathf.Min(a, b) - h * h * k * 0.25f;
    }
    static float Smax(float a, float b, float k) => -Smin(-a, -b, k);

    static float Eval(float[] keys, float t)
    {
        t = Mathf.Clamp01(t) * (keys.Length - 1);
        int i = Mathf.Min((int)t, keys.Length - 2);
        float f = t - i;
        f = Mathf.Lerp(f, f * f * (3f - 2f * f), 0.5f);
        return keys[i] + (keys[i + 1] - keys[i]) * f;
    }

    static float Hash(int x, int y, int z, int s)
    {
        unchecked
        {
            int h = x * 374761393 + y * 668265263 + z * 1274126177 + s * 974634301;
            h = (h ^ (h >> 13)) * 1274126177;
            return ((h ^ (h >> 16)) & 0x7fffffff) / 2147483648f;
        }
    }

    // Smooth value noise, -1..1.
    float Noise(float x, float y, float z, int s)
    {
        s += seed;
        int ix = Mathf.FloorToInt(x), iy = Mathf.FloorToInt(y), iz = Mathf.FloorToInt(z);
        x -= ix; y -= iy; z -= iz;
        x = x * x * (3f - 2f * x); y = y * y * (3f - 2f * y); z = z * z * (3f - 2f * z);
        float a = Hash(ix, iy, iz, s), b = Hash(ix + 1, iy, iz, s), c = Hash(ix, iy + 1, iz, s), d = Hash(ix + 1, iy + 1, iz, s);
        float e = Hash(ix, iy, iz + 1, s), f = Hash(ix + 1, iy, iz + 1, s), g = Hash(ix, iy + 1, iz + 1, s), h = Hash(ix + 1, iy + 1, iz + 1, s);
        a += (b - a) * x; c += (d - c) * x; e += (f - e) * x; g += (h - g) * x;
        a += (c - a) * y; e += (g - e) * y;
        return (a + (e - a) * z) * 2f - 1f;
    }

    // Broken rock: every cell is a flat face at its own tilt.
    float Facet(Vector3 p, float size, int s)
    {
        s += seed;
        float x = p.x / size, y = p.y / size, z = p.z / size;
        int ix = Mathf.FloorToInt(x - 0.5f), iy = Mathf.FloorToInt(y - 0.5f), iz = Mathf.FloorToInt(z - 0.5f);
        float best = 1e9f, value = 0f;
        for (int i = 0; i < 8; i++)
        {
            int cx = ix + (i & 1), cy = iy + ((i >> 1) & 1), cz = iz + (i >> 2);
            float a = Hash(cx, cy, cz, s), b = Hash(cy, cz, cx, s + 1), c = Hash(cz, cx, cy, s + 2);
            float dx = x - cx - 0.15f - 0.7f * a, dy = y - cy - 0.15f - 0.7f * b, dz = z - cz - 0.15f - 0.7f * c;
            float d = dx * dx + dy * dy + dz * dz;
            if (d >= best) continue;
            best = d;
            value = dx * (b - 0.5f) + dy * (c - 0.5f) + dz * (a - 0.5f) + (Hash(cx, cy, cz, s + 3) - 0.5f) * 0.25f;
        }
        return value * size;
    }

    // ── Weather ──────────────────────────────────────────────────────────────

    const int BedLow = 80;           // metres of table below y = 0
    float[] ledge;                   // how far each metre of rock sticks out, -1..1
    Color[] beds;                    // and its colour

    void MakeStrata(System.Random rng)
    {
        ledge = new float[BedLow + 420];
        beds = new Color[ledge.Length];
        Color[] stone;
        switch (kind)
        {
            case WeatherKind.Dust: stone = new[] { RGB(0.72f, 0.43f, 0.25f), RGB(0.86f, 0.62f, 0.38f), RGB(0.6f, 0.31f, 0.18f), RGB(0.93f, 0.75f, 0.52f), RGB(0.78f, 0.5f, 0.28f) }; break;
            case WeatherKind.Snow: stone = new[] { RGB(0.62f, 0.8f, 0.93f), RGB(0.72f, 0.87f, 0.96f), RGB(0.52f, 0.73f, 0.9f), RGB(0.8f, 0.91f, 0.98f) }; break;
            case WeatherKind.Ember: stone = new[] { RGB(0.17f, 0.155f, 0.16f), RGB(0.22f, 0.195f, 0.19f), RGB(0.13f, 0.12f, 0.125f) }; break;
            case WeatherKind.Aurora: stone = new[] { RGB(0.14f, 0.42f, 0.43f), RGB(0.17f, 0.5f, 0.48f), RGB(0.12f, 0.36f, 0.41f) }; break;
            case WeatherKind.Quiet: stone = new[] { RGB(0.19f, 0.19f, 0.205f), RGB(0.225f, 0.22f, 0.235f), RGB(0.16f, 0.16f, 0.175f) }; break;
            default: stone = new[] { RGB(0.54f, 0.54f, 0.5f), RGB(0.62f, 0.61f, 0.56f), RGB(0.46f, 0.47f, 0.45f) }; break;
        }
        bool soft = false;
        for (int i = 0; i < ledge.Length;)
        {
            soft = !soft; // hard cliffs, then something that weathers back
            int thick = soft ? rng.Next(3, 6) : rng.Next(9, 30);
            float hard = soft ? Range(rng, -1.1f, -0.3f) : Range(rng, 0.15f, 0.9f);
            for (int k = 0; k < thick && i < ledge.Length; k++, i++)
            {
                float f = (k + 0.5f) / thick * 2f - 1f;
                ledge[i] = hard - 0.25f * f * f * f * f;
            }
        }
        for (int i = 0; i < beds.Length;)
        {
            int thick = rng.Next(3, 11);
            Color c = stone[rng.Next(stone.Length)] * Range(rng, 0.92f, 1.08f);
            for (int k = 0; k < thick && i < beds.Length; k++, i++) beds[i] = c;
        }
    }

    static Color RGB(float r, float g, float b) => new Color(r, g, b, 1f);

    float Bed(Vector3 p) => p.y + 4f * Noise(p.x / 70f, 0f, p.z / 70f, 90);

    float Ledge(float y)
    {
        y = Mathf.Clamp(y + BedLow, 0f, ledge.Length - 2f);
        int i = (int)y;
        return ledge[i] + (ledge[i + 1] - ledge[i]) * (y - i);
    }

    // Weathering never moves the surface further than this.
    static float Skin(Solid s) => 8f * s.rough + 2f;

    float Field(Solid s, Vector3 p)
    {
        float d = s.body(p);
        if (s.gems != null) return d;
        float skin = Skin(s);
        if (d > skin || d < -skin)
        {
            if (s.clear == null || d > 0f) return d;
            return Smax(d, s.clear(p), 4f);
        }
        // The solids of a landmark weather differently, but share their beds.
        float gx = (p.x + s.at.x) / s.grain, gz = (p.z + s.at.y) / s.grain, gy = p.y / s.grain, m = 0f;
        switch (kind)
        {
            case WeatherKind.Dust: // blocks split along upright joints, beds stepping in and out
                m = 1.35f * Ledge(Bed(p)) + 0.95f * Facet(new Vector3(gx, gy * 0.22f, gz), 15f, 1);
                m -= 1.5f * Noise(gx / 30f, gy / 60f, gz / 30f, 2) + Groove(gx / 14f, gy / 110f, gz / 14f, 3, 0.13f) * 2.2f;
                break;
            case WeatherKind.Snow: // long clean fractures
                m = 0.6f * Facet(new Vector3(gx, gy * 0.25f, gz), 17f, 1) - 1.5f * Noise(gx / 30f, gy / 70f, gz / 30f, 2);
                m -= Groove(gx / 17f, gy / 70f, gz / 17f, 3, 0.09f) * 2f;
                break;
            case WeatherKind.Ember:
                m = Columns(gx, gz) + 0.4f * Ledge(Bed(p)) - 1.4f * Noise(gx / 26f, gy / 40f, gz / 26f, 1);
                break;
            case WeatherKind.Aurora:
                m = 0.85f * Facet(new Vector3(gx, gy * 0.35f, gz), 19f, 1);
                break;
            case WeatherKind.Quiet:
                m = 0.6f * Facet(new Vector3(gx, gy * 0.4f, gz), 24f, 1) + 0.5f * Ledge(Bed(p));
                break;
            default: // rain-fluted limestone
                m = -1.8f * Noise(gx / 24f, gy / 45f, gz / 24f, 1) + 0.7f * Ledge(Bed(p));
                m -= Groove(gx / 10f, gy / 90f, gz / 10f, 2, 0.26f) * 2.9f + 0.9f * Noise(gx / 7f, gy / 16f, gz / 7f, 3);
                break;
        }
        d -= Mathf.Clamp(m * s.rough, -8f, 5f);
        return s.clear == null ? d : Smax(d, s.clear(p), 4f);
    }

    // 1 along the winding zero lines of a noise, 0 away from them: rills and cracks.
    float Groove(float x, float y, float z, int s, float width)
    {
        float v = 1f - Mathf.Abs(Noise(x, y, z, s)) / width;
        return v > 0f ? v * v * (3f - 2f * v) : 0f;
    }

    // Basalt: six-sided columns, each standing its own distance out.
    float Columns(float x, float z)
    {
        const float size = 7.5f;
        x /= size; z /= size * 0.866f;
        int row = Mathf.FloorToInt(z);
        float best = 9f, next = 9f, step = 0f;
        for (int r = row; r <= row + 1; r++)
        {
            float shift = (r & 1) * 0.5f;
            int col = Mathf.FloorToInt(x - shift);
            for (int c = col; c <= col + 1; c++)
            {
                float dx = x - c - shift, dz = (z - r) * 0.866f, d = dx * dx + dz * dz;
                if (d < best) { next = best; best = d; step = Hash(c, r, 0, seed); }
                else if (d < next) next = d;
            }
        }
        float seam = 1f - Mathf.Clamp01((Mathf.Sqrt(next) - Mathf.Sqrt(best)) / 0.3f);
        return (step - 0.4f) * 5f - seam * seam * 2.2f;
    }

    Color Paint(Solid s, Vector3 p, Vector3 n, float open)
    {
        float bed = Mathf.Clamp(Bed(p) + 1.5f * Noise(p.x / 9f, p.y / 9f, p.z / 9f, 91) + BedLow, 0f, beds.Length - 2f);
        Color c = Color.Lerp(beds[(int)bed], beds[(int)bed + 1], bed - (int)bed);
        float blotch = Noise((p.x + s.at.x) / 17f, p.y / 23f, (p.z + s.at.y) / 17f, 92);
        float up = p.y - s.foot, glow = 0f;
        switch (kind)
        {
            case WeatherKind.Dust:
                c = Color.Lerp(c, RGB(0.9f, 0.7f, 0.46f), Ramp(0.45f, 0.8f, n.y) * 0.8f);
                c *= 1f + 0.1f * blotch;
                break;
            case WeatherKind.Snow:
                c = Color.Lerp(RGB(0.34f, 0.6f, 0.84f), c, Ramp(0.15f, 0.8f, open + 0.1f * blotch));
                c = Color.Lerp(c, RGB(0.95f, 0.97f, 1f), Ramp(0.3f, 0.55f, n.y + 0.15f * blotch));
                glow = 0.05f + 0.12f * (1f - open);
                break;
            case WeatherKind.Ember:
                c = Color.Lerp(c, RGB(0.31f, 0.28f, 0.27f), Ramp(0.5f, 0.85f, n.y) * 0.8f);
                float heat = Ramp(17f, 0f, up + 9f * blotch) * Ramp(0.95f, 0.5f, open);
                c = Color.Lerp(c, RGB(0.95f, 0.27f, 0.05f), heat * 0.8f);
                glow = heat * 0.75f;
                break;
            case WeatherKind.Aurora:
                float high = Mathf.Clamp01(up / s.height);
                c = Color.Lerp(c, RGB(0.32f, 0.86f, 0.78f), high * high * 0.75f + 0.12f * blotch);
                glow = 0.05f + 0.26f * high * high + 0.1f * Mathf.Max(0f, blotch);
                break;
            case WeatherKind.Quiet:
                c *= 1f + 0.12f * blotch;
                break;
            default:
                float streak = Noise((p.x + s.at.x) / 5f, p.y / 60f, (p.z + s.at.y) / 5f, 93);
                c = Color.Lerp(c, RGB(0.27f, 0.29f, 0.26f), Ramp(0.05f, 0.6f, streak) * 0.65f);
                float moss = Mathf.Max(Ramp(0.22f, 0.5f, n.y + 0.22f * blotch), Ramp(0.55f, 0.1f, up / 40f + 0.4f * blotch) * 0.6f);
                c = Color.Lerp(c, Color.Lerp(RGB(0.2f, 0.35f, 0.12f), RGB(0.36f, 0.48f, 0.18f), 0.5f + 0.5f * blotch), moss);
                break;
        }
        float shade = Mathf.Lerp(0.42f, 1.06f, open);
        return KitMesh.Glow(new Color(c.r * shade, c.g * shade, c.b * shade), glow);
    }

    static float Ramp(float a, float b, float x)
    {
        x = Mathf.Clamp01((x - a) / (b - a));
        return x * x * (3f - 2f * x);
    }

    // ── Building ─────────────────────────────────────────────────────────────

    readonly System.Diagnostics.Stopwatch clock = new System.Diagnostics.Stopwatch();
    const double Slice_ms = 1.4;

    bool Due() => clock.Elapsed.TotalMilliseconds > Slice_ms;
    void Resume() { clock.Reset(); clock.Start(); }

    // Work buffers for one Raise, dropped when it ends.
    class Work
    {
        public readonly List<Vector3> v = new List<Vector3>(), n = new List<Vector3>();
        public readonly List<Vector2> uv = new List<Vector2>();
        public readonly List<Color> c = new List<Color>();
        public readonly List<int> t = new List<int>();
        public float[] field = new float[0];
        public int[] cellVertex = new int[0];
        // The solid in hand: one entry per crossing cell, then split by UV axis.
        public readonly List<Vector3> pos = new List<Vector3>(), nor = new List<Vector3>();
        public readonly List<Color> col = new List<Color>();
        public readonly List<int> split = new List<int>();
    }

    public IEnumerator Raise()
    {
        if (Raised) yield break;
        Lower(); // whatever an abandoned Raise left behind
        int mine = run;
        var w = new Work();
        var runs = new List<KitMesh.Piece>();
        Resume();
        foreach (var s in solids)
        {
            s.firstIndex = w.t.Count;
            int from = w.v.Count;
            var skin = Carve(s, w);
            while (skin.MoveNext())
            {
                yield return null;
                if (run != mine) yield break;
                Resume();
            }
            runs.Add(new KitMesh.Piece { v0 = from, v1 = w.v.Count, t0 = s.firstIndex, t1 = w.t.Count, grade = s.height > 40f ? Grade.Giant : Grade.Heavy, sits = true, low = s.foot });
        }

        yield return null;
        if (run != mine) yield break;
        mesh = new Mesh { name = "Landmark" };
        if (w.v.Count > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
        mesh.SetVertices(w.v);
        mesh.SetNormals(w.n);
        mesh.SetUVs(0, w.uv);
        mesh.SetColors(w.c);
        mesh.SetTriangles(w.t, 0);
        mesh.RecalculateBounds();
        var b = mesh.bounds;
        b.Encapsulate(b.min + Vector3.down * 900f); // the World shader sinks far geometry
        mesh.bounds = b;
        rock = new GameObject("Rock");
        rock.transform.SetParent(transform, false);
        rock.AddComponent<MeshFilter>().sharedMesh = mesh;
        rock.AddComponent<MeshRenderer>().sharedMaterial = mat;
        w = null;

        yield return null;
        if (run != mine) yield break;
        Resume();
        Walls = Breakage.On(rock, mesh, mat, runs.ToArray(), fallen);
        for (int i = 0; i < solids.Count; i++)
            foreach (var core in solids[i].cores)
            {
                int boxes = rock.transform.childCount;
                Harden(solids[i], core);
                for (; boxes < rock.transform.childCount; boxes++)
                    foreach (var box in rock.transform.GetChild(boxes).GetComponents<BoxCollider>()) Walls.Own(i, box);
                if (!Due()) continue;
                yield return null;
                if (run != mine) yield break;
                Resume();
            }
        var again = Walls.Restore();
        while (again.MoveNext())
        {
            yield return null;
            if (run != mine) yield break;
        }
        Raised = true;
    }

    public Breakage Walls { get; private set; }
    readonly HashSet<int> fallen = new HashSet<int>();
    public void Fell(int part, Vector3 way) { if (part < 0) return; if (Raised && part < Walls.Count) Walls.Topple(part, way); else fallen.Add(part); }

    public void Lower()
    {
        run++;
        Raised = false;
        Scrap(rock);
        Scrap(mesh);
        rock = null;
        mesh = null;
    }

    void OnDestroy() { Lower(); }

    static void Scrap(Object o)
    {
        if (o == null) return;
        if (Application.isPlaying) Destroy(o); else DestroyImmediate(o);
    }

    // Boxes filling the rock around one stretch of its axis, a touch inside the
    // surface so nobody ever hits thin air.
    void Harden(Solid s, Core k)
    {
        // Weathering may have taken an end off: pull the box back to where there is rock.
        float lo = -k.half, hi = k.half;
        for (int i = 0; i < 8 && Sample(s, k, k.at + k.axis * hi) > -1f; i++) hi -= k.half * 0.2f;
        for (int i = 0; i < 8 && Sample(s, k, k.at + k.axis * lo) > -1f; i++) lo += k.half * 0.2f;
        if (hi - lo < 1.5f) return;
        k.at += k.axis * (lo + hi) * 0.5f;
        k.half = (hi - lo) * 0.5f;
        Vector3 fwd = Vector3.Cross(k.right, k.axis).normalized, right = Vector3.Cross(k.axis, fwd);
        float xp = Reach(s, k, right), xn = Reach(s, k, -right), zp = Reach(s, k, fwd), zn = Reach(s, k, -fwd);
        if (xp + xn < 1.5f || zp + zn < 1.5f) return;
        var go = new GameObject("Box");
        go.transform.SetParent(rock.transform, false);
        go.transform.localPosition = Out(s, k.at);
        go.transform.localRotation = Quaternion.Euler(0f, s.turn, 0f) * Quaternion.LookRotation(fwd, k.axis);
        if (k.boxes < 3)
        {
            Box(s, k, go, right, fwd, xp, xn, zp, zn, 0.92f, 0.55f);
            Box(s, k, go, right, fwd, xp, xn, zp, zn, 0.55f, 0.92f);
            return;
        }
        Box(s, k, go, right, fwd, xp, xn, zp, zn, 0.95f, 0.38f);
        Box(s, k, go, right, fwd, xp, xn, zp, zn, 0.73f, 0.7f);
        Box(s, k, go, right, fwd, xp, xn, zp, zn, 0.38f, 0.95f);
    }

    // One box, its sides drawn in wherever a corner would poke out of the rock.
    void Box(Solid s, Core k, GameObject go, Vector3 right, Vector3 fwd, float xp, float xn, float zp, float zn, float fx, float fz)
    {
        if (Sample(s, k, k.at) > -0.5f) return;
        float cx = (xp - xn) * 0.5f, cz = (zp - zn) * 0.5f, hx = (xp + xn) * 0.5f * fx, hz = (zp + zn) * 0.5f * fz;
        xp = cx + hx; xn = cx - hx; zp = cz + hz; zn = cz - hz;
        bool fits = false;
        for (int pass = 0; pass < 12; pass++)
        {
            fits = true;
            float dx = (xp - xn) * 0.09f, dz = (zp - zn) * 0.09f, x0 = xn, x1 = xp, z0 = zn, z1 = zp;
            for (int i = 0; i < 4; i++)
            {
                Vector3 p = k.at + right * ((i & 1) != 0 ? x1 : x0) + fwd * ((i & 2) != 0 ? z1 : z0), up = k.axis * k.half * 0.95f;
                if (Sample(s, k, p + up) < 1f && Sample(s, k, p - up) < 1f) continue;
                fits = false;
                if ((i & 1) != 0) xp = x1 - dx; else xn = x0 + dx;
                if ((i & 2) != 0) zp = z1 - dz; else zn = z0 + dz;
            }
            if (fits) break;
        }
        if (!fits && Mathf.Min(xp - xn, zp - zn) < 2f) return; // a sliver on a jagged edge
        var b = go.AddComponent<BoxCollider>();
        b.center = new Vector3((xp + xn) * 0.5f, 0f, (zp + zn) * 0.5f);
        b.size = new Vector3(xp - xn, k.half * 2f, zp - zn);
    }

    float Sample(Solid s, Core k, Vector3 p) => k.gem != null ? k.gem.Sdf(p) : Field(s, p);

    // Distance from the axis to open air, taking the thinnest of three stations.
    float Reach(Solid s, Core k, Vector3 dir)
    {
        float least = k.reach;
        for (int i = -1; i <= 1; i++)
        {
            Vector3 from = k.at + k.axis * k.half * 0.7f * i;
            float at = 0f;
            for (int step = 0; step < 40 && at < least; step++)
            {
                float d = Sample(s, k, from + dir * at);
                if (d > -0.4f) break;
                at += Mathf.Max(0.5f, -d * 0.6f);
            }
            least = Mathf.Min(least, at);
        }
        return least;
    }

    // Surface nets over the solid's own little grid.
    IEnumerator Carve(Solid s, Work w)
    {
        s.firstVertex = w.v.Count;
        if (s.gems != null)
        {
            foreach (var gem in s.gems)
            {
                Cut(s, w, gem);
                if (Due()) yield return null;
            }
            s.endVertex = w.v.Count;
            yield break;
        }
        Vector3 cell = new Vector3(s.cell, s.cell * 0.92f, s.cell), size = s.max - s.min;
        int nx = Mathf.CeilToInt(size.x / cell.x) + 1, ny = Mathf.CeilToInt(size.y / cell.y) + 1, nz = Mathf.CeilToInt(size.z / cell.z) + 1;
        int total = nx * ny * nz;
        if (w.field.Length < total) { w.field = new float[total]; w.cellVertex = new int[total]; }
        float[] f = w.field;
        int[] at = w.cellVertex;

        // Whole blocks well clear of the surface are settled by one sample.
        const int B = 6;
        int bx = (nx + B - 1) / B, by = (ny + B - 1) / B, bz = (nz + B - 1) / B;
        var block = new float[bx * by * bz];
        float clearOf = cell.magnitude * B * 0.55f + Skin(s);
        for (int x = 0; x < bx; x++)
        {
            for (int z = 0; z < bz; z++)
                for (int y = 0; y < by; y++)
                {
                    float d = Field(s, s.min + Vector3.Scale(cell, new Vector3(x, y, z) * B + Vector3.one * (B - 1) * 0.5f));
                    block[(x * bz + z) * by + y] = Mathf.Abs(d) > clearOf ? d : 0f;
                }
            if (Due()) yield return null;
        }

        for (int x = 0; x < nx; x++)
            for (int z = 0; z < nz; z++)
            {
                int row = (x * nz + z) * ny, far = (x / B * bz + z / B) * by;
                for (int y = 0; y < ny; y++)
                {
                    float known = block[far + y / B];
                    if (known != 0f)
                    {
                        for (int end = Mathf.Min(ny, (y / B + 1) * B); y < end; y++) f[row + y] = known;
                        y--;
                        continue;
                    }
                    float d = Field(s, s.min + new Vector3(x * cell.x, y * cell.y, z * cell.z));
                    f[row + y] = d;
                    // Far from any surface: the next few samples can't cross one.
                    int skip = (int)((Mathf.Abs(d) - Skin(s) - 1f) * 0.6f / cell.y);
                    for (; skip > 0 && y + 1 < ny; skip--) f[row + ++y] = d;
                }
                if (Due()) yield return null;
            }

        w.pos.Clear(); w.nor.Clear(); w.col.Clear(); w.split.Clear();
        int sx = nz * ny, sz = ny;
        for (int x = 0; x < nx - 1; x++)
            for (int z = 0; z < nz - 1; z++)
            {
                for (int y = 0; y < ny - 1; y++)
                {
                    int i = x * sx + z * sz + y;
                    at[i] = -1;
                    int mask = 0;
                    for (int k = 0; k < 8; k++)
                        if (f[i + ((k & 1) != 0 ? sx : 0) + ((k >> 1) & 1) + ((k & 4) != 0 ? sz : 0)] < 0f) mask |= 1 << k;
                    if (mask == 0 || mask == 255) continue;
                    Vector3 sum = Vector3.zero, slope = Vector3.zero;
                    int cuts = 0;
                    for (int k = 0; k < 8; k++)
                    {
                        float a = Corner(f, i, k, sx, sz);
                        slope += new Vector3((k & 1) != 0 ? a : -a, (k & 2) != 0 ? a : -a, (k & 4) != 0 ? a : -a);
                        for (int bit = 1; bit < 8; bit <<= 1)
                        {
                            if ((k & bit) != 0 || ((mask >> k) & 1) == ((mask >> (k | bit)) & 1)) continue;
                            float b = Corner(f, i, k | bit, sx, sz), t = a / (a - b);
                            var q = new Vector3(k & 1, (k >> 1) & 1, k >> 2);
                            q[bit == 1 ? 0 : bit == 2 ? 1 : 2] += t;
                            sum += q;
                            cuts++;
                        }
                    }
                    sum /= cuts;
                    at[i] = w.pos.Count;
                    Polish(s, w, s.min + new Vector3((x + sum.x) * cell.x, (y + sum.y) * cell.y, (z + sum.z) * cell.z), slope.normalized);
                }
                if (Due()) yield return null;
            }

        // One quad around every grid edge that enters or leaves the rock.
        for (int x = 0; x < nx - 1; x++)
        {
            for (int z = 0; z < nz - 1; z++)
                for (int y = 0; y < ny - 1; y++)
                {
                    int i = x * sx + z * sz + y;
                    bool solid = f[i] < 0f;
                    if (y > 0 && z > 0 && solid != f[i + sx] < 0f) Quad(s, w, at[i - 1 - sz], at[i - sz], at[i], at[i - 1], solid);
                    if (x > 0 && z > 0 && solid != f[i + 1] < 0f) Quad(s, w, at[i - sz - sx], at[i - sx], at[i], at[i - sz], solid);
                    if (x > 0 && y > 0 && solid != f[i + sz] < 0f) Quad(s, w, at[i - sx - 1], at[i - 1], at[i], at[i - sx], solid);
                }
            if (Due()) yield return null;
        }
        if (kind == WeatherKind.Ember || kind == WeatherKind.Aurora)
        {
            var rng = new System.Random(seed + s.firstVertex * 31);
            for (int i = 0; i < s.cracks; i++)
            {
                Seam(s, w, rng);
                if (Due()) yield return null;
            }
        }
        s.endVertex = w.v.Count;
    }

    // A crystal: flat faces with bright bevelled edges, coming to a point.
    void Cut(Solid s, Work w, Prism g)
    {
        var turn = Quaternion.Euler(0f, s.turn, 0f);
        var rot = Quaternion.Inverse(g.inv);
        const int rows = 3;
        float neck = g.length - g.r * 0.88f * 1.44f;
        Vector3 apex = g.foot + rot * new Vector3(g.r * 0.12f, g.length, g.r * 0.08f);
        for (int i = 0; i < 6; i++)
            for (int part = 0; part < 2; part++)
            {
                bool edge = part == 1;
                float bevel = 0.075f;
                for (int j = 0; j <= rows; j++)
                {
                    float y0 = neck * Mathf.Min(j, rows) / rows, y1 = neck * (j + 1f) / rows;
                    Vector3 a = g.foot + rot * Rim6(g, i, edge ? 1f - bevel : bevel, y0), b = g.foot + rot * Rim6(g, i, edge ? 1f + bevel : 1f - bevel, y0);
                    Vector3 c = apex, d = apex;
                    if (j < rows)
                    {
                        c = g.foot + rot * Rim6(g, i, edge ? 1f + bevel : 1f - bevel, y1);
                        d = g.foot + rot * Rim6(g, i, edge ? 1f - bevel : bevel, y1);
                    }
                    Vector3 n = Vector3.Cross(d - a, b - a).normalized;
                    if (Vector3.Dot(n, (a + b) * 0.5f - (g.foot + rot * Vector3.up * y0)) < 0f) n = -n;
                    int k = w.v.Count;
                    Facet(s, w, turn, a, n, y0 / g.length, edge, i);
                    Facet(s, w, turn, b, n, y0 / g.length, edge, i);
                    Facet(s, w, turn, c, n, j < rows ? y1 / g.length : 1f, edge, i);
                    if (j < rows) Facet(s, w, turn, d, n, y1 / g.length, edge, i);
                    bool facing = Vector3.Dot(Vector3.Cross(b - a, c - a), n) > 0f;
                    w.t.Add(k); w.t.Add(facing ? k + 1 : k + 2); w.t.Add(facing ? k + 2 : k + 1);
                    if (j < rows) { w.t.Add(k); w.t.Add(facing ? k + 2 : k + 3); w.t.Add(facing ? k + 3 : k + 2); }
                }
            }
    }

    // A point on the six-sided rim: side i, `along` it from 0 to 1 (past 1 runs onto the next side).
    static Vector3 Rim6(Prism g, int i, float along, float y)
    {
        if (along > 1f) { along -= 1f; i++; }
        float r = g.r * (1.08f - 0.2f * Mathf.Clamp01(y / g.length)) / 0.866f, a = (i * 60f + 30f) * Mathf.Deg2Rad, b = a + 60f * Mathf.Deg2Rad;
        float x = Mathf.Lerp(Mathf.Cos(a), Mathf.Cos(b), along) * r, z = Mathf.Lerp(Mathf.Sin(a), Mathf.Sin(b), along) * r;
        float cs = Mathf.Cos(g.spin), sn = Mathf.Sin(g.spin);
        return new Vector3(x * cs - z * sn, y, x * sn + z * cs);
    }

    void Facet(Solid s, Work w, Quaternion turn, Vector3 p, Vector3 n, float t, bool edge, int side)
    {
        w.v.Add(Out(s, p));
        w.n.Add(turn * n);
        w.uv.Add(new Vector2(p.x + p.z, p.y * 0.4f) / Texel);
        float tone = 0.8f + 0.3f * Hash(side, (int)(p.x + s.at.x), 5, seed);
        Color c = Color.Lerp(RGB(0.06f, 0.24f, 0.3f), RGB(0.22f, 0.72f, 0.68f), t * t * 0.8f + 0.2f * t) * tone;
        if (edge) c = Color.Lerp(RGB(0.14f, 0.5f, 0.5f), RGB(0.5f, 1f, 0.88f), t);
        w.c.Add(KitMesh.Glow(c, edge ? 0.25f + 0.6f * t : 0.05f + 0.3f * t * t));
    }

    static float Corner(float[] f, int i, int k, int sx, int sz)
        => f[i + ((k & 1) != 0 ? sx : 0) + ((k >> 1) & 1) + ((k & 4) != 0 ? sz : 0)];

    // Pull a rough vertex onto the true surface, and light and paint it.
    void Polish(Solid s, Work w, Vector3 p, Vector3 coarse)
    {
        float d;
        Vector3 n = Slope(s, p, 0.9f, out d);
        if (Vector3.Dot(n, coarse) < 0.3f) n = coarse;
        p -= n * Mathf.Clamp(d, -s.cell * 0.45f, s.cell * 0.45f);
        n = (n * 0.72f + coarse * 0.28f).normalized;
        float open = Mathf.Clamp01(Field(s, p + n * 5f) / 5f) * 0.65f + Mathf.Clamp01(s.body(p + n * 1.5f) * 0.12f + 0.62f) * 0.35f;
        w.pos.Add(p);
        w.nor.Add(n);
        w.col.Add(Paint(s, p, n, open));
        w.split.Add(-1); w.split.Add(-1); w.split.Add(-1);
    }

    Vector3 Slope(Solid s, Vector3 p, float e, out float middle)
    {
        float a = Field(s, p + new Vector3(e, -e, -e)), b = Field(s, p + new Vector3(-e, -e, e));
        float c = Field(s, p + new Vector3(-e, e, -e)), d = Field(s, p + new Vector3(e, e, e));
        middle = (a + b + c + d) * 0.25f;
        return new Vector3(a - b - c + d, -a - b + c + d, -a + b - c + d).normalized;
    }

    void Quad(Solid s, Work w, int a, int b, int c, int d, bool facing)
    {
        if (a < 0 || b < 0 || c < 0 || d < 0) return;
        if (!facing) { int k = b; b = d; d = k; }
        Vector3 face = Vector3.Cross(w.pos[c] - w.pos[a], w.pos[d] - w.pos[b]);
        float fx = Mathf.Abs(face.x), fy = Mathf.Abs(face.y), fz = Mathf.Abs(face.z);
        int axis = fy >= fx && fy >= fz ? 1 : fx >= fz ? 0 : 2;
        a = Emit(s, w, a, axis); b = Emit(s, w, b, axis); c = Emit(s, w, c, axis); d = Emit(s, w, d, axis);
        // Split along the shorter diagonal: ridges stay sharp.
        if ((w.v[a] - w.v[c]).sqrMagnitude <= (w.v[b] - w.v[d]).sqrMagnitude)
        {
            w.t.Add(a); w.t.Add(b); w.t.Add(c); w.t.Add(a); w.t.Add(c); w.t.Add(d);
        }
        else
        {
            w.t.Add(a); w.t.Add(b); w.t.Add(d); w.t.Add(b); w.t.Add(c); w.t.Add(d);
        }
    }

    const float Texel = 48f;

    int Emit(Solid s, Work w, int i, int axis)
    {
        int slot = i * 3 + axis, k = w.split[slot];
        if (k >= 0) return k;
        k = w.v.Count;
        w.split[slot] = k;
        Vector3 p = w.pos[i];
        w.v.Add(Out(s, p));
        w.n.Add(Quaternion.Euler(0f, s.turn, 0f) * w.nor[i]);
        w.c.Add(w.col[i]);
        w.uv.Add((axis == 1 ? new Vector2(p.x, p.z) : axis == 0 ? new Vector2(p.z, p.y) : new Vector2(p.x, p.y)) / Texel);
        return k;
    }

    // A glowing seam wandering up the rock: a thin ridge whose edges sink into it.
    void Seam(Solid s, Work w, System.Random rng)
    {
        if (w.pos.Count == 0) return;
        bool lava = kind == WeatherKind.Ember;
        Vector3 p = Vector3.zero;
        bool found = false;
        for (int i = 0; i < 60 && !found; i++)
        {
            p = w.pos[rng.Next(w.pos.Count)];
            float up = p.y - s.foot;
            found = lava ? up < 16f : up < s.height * 0.6f;
        }
        if (!found) return;
        Color hot = lava ? RGB(1f, 0.36f, 0.06f) : RGB(0.35f, 1f, 0.82f);
        int rows = lava ? rng.Next(12, 26) : rng.Next(8, 16), last = -1;
        float wander = Range(rng, -0.6f, 0.6f), wide = lava ? Range(rng, 0.7f, 1.25f) : Range(rng, 0.45f, 0.8f);
        var turn = Quaternion.Euler(0f, s.turn, 0f);
        for (int i = 0; i <= rows; i++)
        {
            float d;
            Vector3 n = Slope(s, p, 1.4f, out d);
            p -= n * Mathf.Clamp(d, -2f, 2f);
            Vector3 side = Vector3.Cross(n, Vector3.up);
            if (side.sqrMagnitude < 0.05f) break;
            side.Normalize();
            Vector3 climb = Vector3.Cross(side, n);
            wander = Mathf.Clamp(wander + Range(rng, -0.75f, 0.75f), -1.1f, 1.1f);
            Vector3 dir = (climb + side * wander).normalized, across = Vector3.Cross(n, dir);
            float fade = 1f - i / (float)rows, half = wide * (0.25f + 0.75f * fade) * (i == 0 ? 0.3f : 1f);
            int k = w.v.Count;
            for (int e = -1; e <= 1; e++)
            {
                w.v.Add(Out(s, p + across * half * e + n * (e == 0 ? 0.55f : -0.35f)));
                w.n.Add(turn * n);
                w.uv.Add(new Vector2(p.x + p.z, p.y) / Texel);
                w.c.Add(KitMesh.Glow(hot, (e == 0 ? 0.95f : 0.55f) * (0.35f + 0.65f * fade)));
            }
            if (last >= 0)
                for (int e = 0; e < 2; e++)
                {
                    w.t.Add(last + e); w.t.Add(last + e + 1); w.t.Add(k + e + 1);
                    w.t.Add(last + e); w.t.Add(k + e + 1); w.t.Add(k + e);
                }
            last = k;
            p += dir * Range(rng, 2.2f, 3.6f);
        }
    }
}
