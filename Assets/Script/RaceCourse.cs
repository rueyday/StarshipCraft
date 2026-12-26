using System.Collections.Generic;
using UnityEngine;

// Where each world's race runs, and how fast is fast. Pure data and geometry:
// Race flies it. The nodes were found by Tools/headless/BakeCourses.cs, which
// searches a world's own canyons for a loop wide and gentle enough to fly flat
// out, and prints the lines below. The worlds are seeded by name, so a course
// stays true until the terrain itself is changed: SmokeTest flies every one
// against the real ground and rock, and says so when it is time to bake again.
public class RaceCourse
{
    public const float Radius = 24f;        // of a gate
    public const float Step = 10f;          // metres between samples
    // What the medals ask for, as average metres a second round the course. The
    // starter ship makes 68 flat out: gold wants a clean lap from it, not a perfect one.
    public const float GoldPace = 64f, SilverPace = 57f, BronzePace = 47f;
    public const float Standing = 3f;       // seconds a standing start costs

    public readonly string World, Title;
    public readonly Vector3[] At;           // samples, metres from the surface centre; never wrapped
    public readonly Vector3[] Way;          // the direction of travel at each
    public readonly float[] Bend;           // 1 / radius there, signed: + is a right-hander
    public readonly int[] Gates;            // sample index of each; the first is also the finish
    public float Length { get; private set; }

    public float Gold => Standing + Length / GoldPace;
    public float Silver => Standing + Length / SilverPace;
    public float Bronze => Standing + Length / BronzePace;

    // 3 gold, 2 silver, 1 bronze, 0 none
    public int Medal(float seconds) => seconds <= 0f ? 0 : seconds <= Gold ? 3 : seconds <= Silver ? 2 : seconds <= Bronze ? 1 : 0;
    public static readonly string[] MedalName = { "NO MEDAL", "BRONZE", "SILVER", "GOLD" };

    class Plan { public string world, title; public int[] nodes; public Plan(string w, string t, int[] n) { world = w; title = t; nodes = n; } }

    // x, height, z of the path every hundred metres or so, in whole metres.
    static readonly Plan[] plans =
    {
        new Plan("Korrath", "THE COPPER RUN", new[] {
            1708, 76, 1876, 1669, 79, 1795, 1629, 86, 1714, 1587, 97, 1634, 1527, 110, 1567, 1447, 120, 1527, 1359, 116, 1510, 1269, 112, 1511,
            1181, 110, 1531, 1101, 110, 1571, 1031, 111, 1628, 976, 113, 1699, 940, 112, 1781, 935, 108, 1871, 961, 105, 1957, 999, 103, 2039,
            1038, 103, 2120, 1071, 104, 2203, 1078, 105, 2293, 1065, 97, 2382, 1025, 84, 2462, 982, 71, 2542, 938, 59, 2620, 897, 48, 2701,
            863, 38, 2784, 836, 30, 2870, 821, 30, 2959, 816, 35, 3049, 813, 39, 3139, 812, 45, 3229, 814, 51, 3319, 822, 58, 3409,
            841, 67, 3497, 877, 76, 3579, 934, 84, 3649, 1009, 81, 3699, 1093, 80, 3731, 1180, 83, 3755, 1267, 90, 3777, 1354, 102, 3799,
            1442, 119, 3820, 1560, 146, 3843, 1650, 171, 3837, 1737, 169, 3815, 1823, 163, 3787, 1906, 157, 3753, 1986, 148, 3712, 2066, 136, 3669,
            2150, 127, 3639, 2240, 122, 3630, 2330, 121, 3634, 2419, 125, 3645, 2508, 134, 3659, 2598, 147, 3671, 2686, 164, 3654, 2768, 163, 3618,
            2830, 158, 3554, 2868, 138, 3472, 2872, 121, 3383, 2845, 106, 3297, 2803, 96, 3218, 2760, 91, 3139, 2718, 91, 3059, 2684, 98, 2975,
            2659, 110, 2889, 2632, 126, 2803, 2596, 145, 2721, 2537, 168, 2653, 2467, 169, 2597, 2393, 170, 2544, 2318, 172, 2495, 2240, 173, 2449,
            2162, 173, 2404, 2083, 165, 2362, 2002, 153, 2321, 1931, 131, 2267, 1878, 113, 2194, 1834, 97, 2115, 1791, 85, 2036, 1750, 78, 1956, }),
        new Plan("Vessa", "THE SLIPWAY", new[] {
            -2693, 38, -650, -2778, 38, -678, -2864, 38, -706, -2950, 39, -733, -3035, 40, -761, -3120, 41, -791, -3204, 43, -822, -3288, 45, -854,
            -3373, 49, -884, -3458, 55, -910, -3545, 63, -933, -3633, 74, -953, -3720, 87, -976, -3805, 103, -1005, -3884, 121, -1047, -3949, 140, -1108,
            -3987, 140, -1189, -3994, 124, -1278, -3974, 109, -1366, -3950, 97, -1452, -3926, 88, -1539, -3904, 84, -1626, -3890, 83, -1714, -3887, 86, -1804,
            -3903, 94, -1892, -3941, 105, -1974, -3997, 120, -2043, -4065, 137, -2102, -4122, 157, -2171, -4152, 177, -2255, -4151, 182, -2345, -4114, 178, -2426,
            -4051, 155, -2489, -3969, 135, -2523, -3879, 119, -2534, -3790, 107, -2537, -3700, 100, -2535, -3611, 98, -2526, -3524, 99, -2503, -3448, 104, -2456,
            -3391, 90, -2387, -3351, 79, -2306, -3318, 69, -2223, -3284, 60, -2140, -3248, 53, -2057, -3211, 47, -1976, -3172, 42, -1895, -3129, 38, -1816,
            -3074, 51, -1745, -3009, 79, -1683, -2941, 108, -1624, -2875, 137, -1563, -2818, 166, -1494, -2761, 167, -1424, -2701, 169, -1358, -2637, 171, -1295,
            -2567, 173, -1238, -2492, 176, -1189, -2414, 178, -1145, -2334, 181, -1103, -2255, 184, -1061, -2178, 184, -1014, -2116, 171, -950, -2080, 153, -869,
            -2079, 135, -779, -2114, 117, -697, -2177, 102, -634, -2256, 87, -593, -2344, 73, -574, -2433, 61, -579, -2521, 48, -597, -2608, 38, -622, }),
        new Plan("Titanhold", "THE LONG BORE", new[] {
            -1177, 61, 2141, -1228, 56, 2067, -1279, 52, 1992, -1326, 51, 1916, -1368, 50, 1836, -1408, 52, 1756, -1449, 55, 1676, -1491, 59, 1596,
            -1536, 66, 1518, -1587, 75, 1445, -1648, 86, 1379, -1719, 100, 1323, -1796, 116, 1276, -1877, 134, 1237, -1964, 154, 1217, -2054, 175, 1210,
            -2143, 192, 1212, -2233, 197, 1223, -2321, 202, 1242, -2407, 204, 1268, -2489, 184, 1304, -2554, 162, 1365, -2610, 144, 1436, -2664, 132, 1508,
            -2717, 125, 1581, -2769, 125, 1654, -2815, 129, 1731, -2835, 135, 1819, -2842, 138, 1908, -2844, 137, 1998, -2839, 138, 2088, -2824, 143, 2177,
            -2806, 153, 2265, -2781, 166, 2351, -2739, 182, 2430, -2681, 195, 2499, -2614, 202, 2560, -2543, 203, 2614, -2464, 181, 2657, -2377, 153, 2677,
            -2287, 127, 2685, -2198, 105, 2692, -2108, 86, 2699, -2019, 72, 2710, -1931, 62, 2732, -1846, 56, 2761, -1762, 53, 2792, -1678, 52, 2826,
            -1597, 53, 2863, -1516, 57, 2903, -1436, 62, 2944, -1355, 69, 2984, -1273, 77, 3019, -1186, 87, 3040, -1096, 96, 3033, -1015, 104, 2995,
            -949, 112, 2935, -900, 119, 2859, -872, 124, 2774, -871, 129, 2684, -891, 125, 2597, -925, 119, 2514, -972, 105, 2437, -1024, 91, 2363,
            -1075, 79, 2289, -1126, 69, 2215, }),
        new Plan("Emberfall", "THE ASHWAY", new[] {
            547, 104, 1168, 555, 102, 1078, 565, 103, 989, 588, 108, 902, 633, 115, 824, 693, 124, 758, 764, 121, 703, 843, 118, 659,
            930, 106, 636, 1020, 93, 633, 1109, 82, 638, 1199, 74, 645, 1289, 70, 652, 1379, 69, 659, 1469, 71, 661, 1558, 75, 649,
            1639, 77, 611, 1706, 69, 551, 1761, 62, 480, 1812, 57, 406, 1861, 53, 330, 1926, 53, 229, 1974, 55, 153, 2020, 60, 76,
            2067, 68, -1, 2114, 77, -78, 2176, 88, -143, 2255, 88, -185, 2343, 90, -203, 2433, 92, -201, 2518, 94, -171, 2587, 87, -114,
            2638, 76, -41, 2686, 66, 36, 2733, 57, 113, 2780, 50, 189, 2826, 45, 267, 2872, 42, 344, 2918, 40, 422, 2961, 39, 501,
            2999, 38, 582, 3030, 35, 667, 3057, 33, 753, 3077, 30, 840, 3090, 30, 929, 3091, 40, 1019, 3086, 49, 1109, 3071, 59, 1198,
            3041, 68, 1282, 2989, 71, 1356, 2922, 65, 1415, 2846, 60, 1464, 2769, 56, 1510, 2691, 54, 1556, 2613, 54, 1602, 2535, 56, 1647,
            2457, 60, 1691, 2375, 65, 1727, 2287, 71, 1744, 2197, 62, 1736, 2111, 55, 1710, 2000, 46, 1664, 1917, 39, 1630, 1834, 33, 1596,
            1750, 30, 1563, 1665, 33, 1533, 1580, 40, 1503, 1495, 47, 1473, 1410, 55, 1443, 1326, 65, 1413, 1240, 76, 1385, 1151, 87, 1371,
            1063, 97, 1384, 983, 105, 1426, 913, 114, 1482, 831, 124, 1517, 742, 135, 1518, 658, 145, 1486, 590, 133, 1428, 551, 120, 1347,
            544, 110, 1258, }),
        new Plan("Lumen Vash", "THE PRISM MILE", new[] {
            -150, 39, -709, -61, 45, -722, 27, 52, -736, 116, 62, -751, 204, 75, -771, 290, 90, -796, 373, 108, -831, 449, 127, -878,
            520, 147, -934, 581, 143, -999, 617, 129, -1081, 623, 114, -1171, 608, 101, -1259, 569, 90, -1340, 514, 80, -1411, 445, 71, -1468,
            366, 64, -1510, 281, 58, -1541, 194, 54, -1562, 105, 50, -1577, 16, 48, -1592, -72, 48, -1610, -159, 49, -1631, -245, 52, -1658,
            -330, 58, -1686, -415, 66, -1715, -502, 76, -1740, -590, 90, -1757, -679, 108, -1762, -768, 128, -1748, -853, 150, -1719, -935, 175, -1681,
            -1016, 201, -1643, -1101, 216, -1613, -1187, 214, -1587, -1274, 209, -1565, -1361, 208, -1543, -1448, 209, -1522, -1537, 212, -1508, -1626, 219, -1497,
            -1716, 218, -1487, -1801, 198, -1460, -1880, 178, -1417, -1954, 160, -1366, -2027, 144, -1314, -2102, 130, -1264, -2172, 119, -1207, -2227, 112, -1137,
            -2269, 110, -1058, -2305, 111, -975, -2332, 118, -890, -2349, 127, -801, -2347, 140, -712, -2322, 155, -625, -2278, 157, -547, -2214, 159, -485,
            -2138, 161, -437, -2059, 164, -394, -1977, 166, -358, -1889, 169, -340, -1800, 160, -344, -1717, 140, -379, -1643, 122, -430, -1566, 105, -477,
            -1483, 89, -510, -1395, 76, -529, -1306, 65, -539, -1216, 56, -547, -1127, 49, -555, -1038, 44, -565, -949, 40, -580, -860, 37, -595,
            -772, 35, -612, -683, 33, -627, -595, 32, -642, -506, 32, -656, -417, 32, -671, -328, 33, -684, -239, 35, -697, }),
        new Plan("Umbra Vash", "THE SILENT LAP", new[] {
            2806, 89, -540, 2770, 97, -622, 2744, 106, -709, 2734, 103, -798, 2754, 99, -885, 2794, 96, -966, 2837, 96, -1045, 2879, 99, -1125,
            2905, 104, -1211, 2927, 112, -1298, 2958, 120, -1383, 2999, 126, -1463, 3045, 128, -1540, 3100, 131, -1612, 3159, 134, -1680, 3219, 136, -1748,
            3289, 125, -1804, 3374, 112, -1833, 3463, 100, -1841, 3553, 91, -1830, 3639, 86, -1804, 3719, 85, -1763, 3796, 88, -1715, 3868, 95, -1661,
            3937, 105, -1603, 3998, 117, -1538, 4041, 133, -1458, 4073, 133, -1374, 4097, 133, -1287, 4115, 133, -1199, 4126, 133, -1110, 4130, 133, -1020,
            4129, 133, -929, 4123, 134, -840, 4110, 134, -751, 4087, 127, -663, 4054, 115, -580, 4007, 101, -503, 3949, 89, -434, 3882, 77, -374,
            3810, 68, -320, 3733, 61, -272, 3651, 55, -235, 3565, 52, -209, 3477, 50, -191, 3387, 49, -184, 3297, 51, -188, 3208, 53, -204,
            3123, 57, -232, 3043, 61, -274, 2970, 67, -327, 2906, 74, -391, 2852, 81, -462, }),
    };

    public static int Count => plans.Length;
    static readonly Dictionary<string, RaceCourse> made = new Dictionary<string, RaceCourse>();

    public static RaceCourse For(string world)
    {
        RaceCourse c;
        if (made.TryGetValue(world, out c)) return c;
        foreach (var p in plans)
            if (p.world == world) return made[world] = new RaceCourse(p.world, p.title, p.nodes);
        return null;
    }

    public RaceCourse(string world, string title, int[] nodes)
    {
        World = world;
        Title = title;
        int n = nodes.Length / 3;
        var knot = new Vector3[n];
        for (int i = 0; i < n; i++) knot[i] = new Vector3(nodes[i * 3], nodes[i * 3 + 1], nodes[i * 3 + 2]);
        // A smooth closed curve through the nodes, then even steps along it.
        var fine = new List<Vector3>();
        for (int i = 0; i < n; i++)
            for (int k = 0; k < 24; k++)
                fine.Add(Curve(knot[(i + n - 1) % n], knot[i], knot[(i + 1) % n], knot[(i + 2) % n], k / 24f));
        float length = 0f;
        for (int i = 0; i < fine.Count; i++) length += (fine[(i + 1) % fine.Count] - fine[i]).magnitude;
        int many = Mathf.Max(8, Mathf.RoundToInt(length / Step));
        float each = length / many, run = 0f, want = 0f;
        At = new Vector3[many];
        int put = 0;
        for (int i = 0; i < fine.Count && put < many; i++)
        {
            Vector3 a = fine[i], b = fine[(i + 1) % fine.Count];
            float d = (b - a).magnitude;
            while (put < many && want <= run + d) { At[put++] = Vector3.Lerp(a, b, d > 0f ? (want - run) / d : 0f); want += each; }
            run += d;
        }
        while (put < many) At[put++] = fine[fine.Count - 1];
        Length = length;
        Way = new Vector3[many];
        Bend = new float[many];
        for (int i = 0; i < many; i++) Way[i] = (At[(i + 1) % many] - At[(i + many - 1) % many]).normalized;
        for (int i = 0; i < many; i++)
        {
            Vector3 was = Way[(i + many - 3) % many], next = Way[(i + 3) % many];
            Bend[i] = Vector3.SignedAngle(was, next, Vector3.up) * Mathf.Deg2Rad / (6f * each);
        }
        int gates = Mathf.Clamp(Mathf.RoundToInt(length / 430f), 10, 16);
        Gates = new int[gates];
        for (int i = 0; i < gates; i++) Gates[i] = Mathf.RoundToInt(i * many / (float)gates);
    }

    static Vector3 Curve(Vector3 a, Vector3 b, Vector3 c, Vector3 d, float t)
        => 0.5f * (2f * b + (c - a) * t + (2f * a - 5f * b + 4f * c - d) * t * t + (3f * b - a - 3f * c + d) * t * t * t);

    // Anywhere along it, in metres from the start line; laps wrap.
    public Vector3 Point(float s, out Vector3 way, out float bend)
    {
        float f = Mathf.Repeat(s, Length) / Length * At.Length;
        int i = Mathf.Min((int)f, At.Length - 1), j = (i + 1) % At.Length;
        f -= i;
        way = Vector3.Slerp(Way[i], Way[j], f);
        bend = Mathf.Lerp(Bend[i], Bend[j], f);
        return Vector3.Lerp(At[i], At[j], f);
    }

    public float GateAt(int g) => g >= Gates.Length ? Length : Gates[g] * Length / At.Length;
}
