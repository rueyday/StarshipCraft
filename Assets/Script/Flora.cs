using UnityEngine;

// What stands about on the land, one piece at a time: trees, crystals, cactus,
// scrap. Cheap shapes, because a forest chunk holds hundreds. Plant returns how
// thick a trunk it left to walk into, or 0 for anything you can step over.
public static class Flora
{
    static Color C(float r, float g, float b) => new Color(r, g, b, 1f);
    static float R(System.Random rng, float a, float b) => a + (b - a) * (float)rng.NextDouble();

    // A trunk is a spike: its top is inside the leaves, so it needs no cap.
    static void Trunk(KitMesh k, Vector3 at, float r, float tall, Color col) => k.Cyl(at - Vector3.up * 0.4f, r, 0.04f, tall, 5, col);

    // What the last thing drawn is good for (Loot): set by every Plant.
    public static Loot.Crop Drew { get; private set; }

    static Loot.Crop CropOf(Growth g)
    {
        switch (g)
        {
            case Growth.Forest: case Growth.Pines: case Growth.Grass: return Loot.Crop.Tree;
            case Growth.Reeds: return Loot.Crop.Reed;
            case Growth.Heath: return Loot.Crop.Heath;
            case Growth.Cactus: return Loot.Crop.Bush;
            case Growth.IceBlades: case Growth.Seracs: return Loot.Crop.Ice;
            case Growth.Vents: return Loot.Crop.Vent;
            case Growth.Salt: return Loot.Crop.Salt;
            case Growth.Scrap: return Loot.Crop.Scrap;
            case Growth.Cinders: case Growth.LavaVents: return Loot.Crop.Cone;
            case Growth.Charred: return Loot.Crop.Charred;
            case Growth.Petrified: case Growth.Glass: return Loot.Crop.Petrified;
            case Growth.Sulphur: return Loot.Crop.Sulphur;
            case Growth.Chimes: case Growth.Crystals: return Loot.Crop.Crystal;
            case Growth.Glowcaps: return Loot.Crop.Cap;
            case Growth.Lamps: return Loot.Crop.Lamp;
            default: return Loot.Crop.Rock;
        }
    }

    public static float Plant(KitMesh k, Biome land, Vector3 at, System.Random rng)
    {
        Drew = CropOf(land.growth);
        float roll = (float)rng.NextDouble(), small = Mathf.Pow((float)rng.NextDouble(), 3f), size = 1.5f + 6f * small;
        float yaw = R(rng, 0f, 360f);
        var lean = new Vector3(R(rng, -0.5f, 0.5f), 0f, R(rng, -0.5f, 0.5f)) * size;
        Color stone = Color.Lerp(land.steep, land.mid, R(rng, 0f, 0.6f));
        stone.a = 1f;
        switch (land.growth)
        {
            case Growth.Forest:
            {
                if (roll > 0.93f) break;
                float tall = R(rng, 9f, 17f) * (roll < 0.05f ? 1.5f : 1f);
                Color leaf = Color.Lerp(C(0.07f, 0.2f, 0.08f), C(0.2f, 0.34f, 0.1f), R(rng, 0f, 1f));
                if (roll < 0.68f) Conifer(k, at, tall, leaf, C(0.2f, 0.14f, 0.09f), yaw);
                else // broadleaf: a lumpy crown on a bare trunk
                {
                    Trunk(k, at, tall * 0.05f, tall * 0.7f, C(0.26f, 0.2f, 0.14f));
                    k.Rock(at + Vector3.up * tall * 0.62f, tall * 0.34f, rng, leaf);
                }
                return tall * 0.045f;
            }
            case Growth.Pines:
            {
                if (roll > 0.94f) break;
                float tall = R(rng, 8f, 16f);
                Conifer(k, at, tall, Color.Lerp(C(0.1f, 0.2f, 0.2f), C(0.72f, 0.8f, 0.86f), roll < 0.35f ? R(rng, 0.5f, 1f) : R(rng, 0f, 0.35f)), C(0.18f, 0.15f, 0.14f), yaw);
                return tall * 0.045f;
            }
            case Growth.Grass:
                if (roll < 0.3f) // hedgerow scrub
                {
                    Drew = Loot.Crop.Bush;
                    k.Rock(at, R(rng, 1.2f, 3f), rng, Color.Lerp(C(0.14f, 0.27f, 0.11f), C(0.3f, 0.4f, 0.15f), R(rng, 0f, 1f)));
                    return 0f;
                }
                if (roll < 0.68f)
                {
                    float tall = R(rng, 5f, 11f);
                    Trunk(k, at, tall * 0.05f, tall * 0.7f, C(0.26f, 0.2f, 0.14f));
                    k.Rock(at + Vector3.up * tall * 0.6f, tall * 0.36f, rng, Color.Lerp(C(0.16f, 0.32f, 0.1f), C(0.42f, 0.46f, 0.14f), R(rng, 0f, 1f)));
                    return tall * 0.045f;
                }
                break;
            case Growth.Reeds:
                if (roll < 0.72f)
                {
                    Color reed = Color.Lerp(C(0.3f, 0.4f, 0.16f), C(0.52f, 0.48f, 0.22f), R(rng, 0f, 1f));
                    for (int i = 0; i < 5; i++)
                    {
                        Vector3 p = at + new Vector3(R(rng, -1.6f, 1.6f), -0.3f, R(rng, -1.6f, 1.6f));
                        k.Cyl(p, 0.1f, 0.03f, R(rng, 2.4f, 4.6f), 4, reed, yaw);
                    }
                    return 0f;
                }
                if (roll < 0.88f) // a mangrove, standing on its own roots
                {
                    Drew = Loot.Crop.Tree;
                    float tall = R(rng, 7f, 12f);
                    for (int i = 0; i < 4; i++)
                        k.Tube(at + KitMesh.Turn(yaw + i * 90f, Vector3.forward * tall * 0.24f) - Vector3.up, at + Vector3.up * tall * 0.36f, 0.22f, 0.3f, C(0.24f, 0.2f, 0.16f), 5);
                    Trunk(k, at + Vector3.up * tall * 0.3f, 0.5f, tall * 0.5f, C(0.24f, 0.2f, 0.16f));
                    k.Dome(at + Vector3.up * tall * 0.66f, tall * 0.48f, tall * 0.28f, 7, C(0.16f, 0.3f, 0.16f));
                    return tall * 0.06f;
                }
                break;
            case Growth.Heath:
                if (roll < 0.62f)
                {
                    k.Rock(at, R(rng, 0.8f, 2.2f), rng, Color.Lerp(C(0.42f, 0.2f, 0.38f), C(0.5f, 0.34f, 0.3f), R(rng, 0f, 1f)));
                    return 0f;
                }
                if (roll < 0.72f) { Drew = Loot.Crop.Rock; k.Box(at - Vector3.up * 0.5f, new Vector3(size * 0.5f, 3f + size, size * 0.3f), yaw, stone, 0.7f, lean * 0.3f); return size * 0.2f; }
                break;
            case Growth.IceBlades:
                if (roll < 0.45f) { Blade(k, at, size, yaw, lean, C(0.6f, 0.82f, 0.97f), 0.12f); return size * 0.18f; }
                break;
            case Growth.Seracs:
                if (roll < 0.8f)
                {
                    float big = size * 1.7f;
                    Blade(k, at, big, yaw, lean, Color.Lerp(C(0.3f, 0.68f, 0.95f), C(0.8f, 0.94f, 1f), R(rng, 0f, 1f)), 0.25f);
                    if (roll < 0.4f) Blade(k, at + lean * 0.6f, big * 0.6f, yaw + 50f, -lean * 0.5f, C(0.5f, 0.82f, 1f), 0.3f);
                    return big * 0.2f;
                }
                break;
            case Growth.Vents:
                if (roll < 0.5f) // a mineral cone with hot blue water in it
                {
                    k.Cyl(at - Vector3.up * 0.3f, size * 1.3f, size * 0.6f, size * 0.55f, 9, Color.Lerp(C(0.7f, 0.62f, 0.48f), C(0.86f, 0.86f, 0.84f), R(rng, 0f, 1f)), yaw);
                    k.Cyl(at + Vector3.up * (size * 0.55f - 0.25f), size * 0.5f, size * 0.5f, 0.12f, 9, KitMesh.Glow(C(0.2f, 0.85f, 0.95f), 0.6f), yaw);
                    return size * 0.7f;
                }
                break;
            case Growth.Cactus:
                if (roll < 0.22f)
                {
                    float tall = R(rng, 4f, 9f);
                    Color skin = Color.Lerp(C(0.26f, 0.34f, 0.18f), C(0.4f, 0.4f, 0.2f), R(rng, 0f, 1f));
                    k.Cyl(at - Vector3.up * 0.3f, 0.5f, 0.38f, tall, 7, skin);
                    for (int i = 0; i < 2; i++)
                    {
                        Vector3 side = KitMesh.Turn(yaw + i * 170f, Vector3.forward), elbow = at + Vector3.up * tall * (0.36f + i * 0.14f);
                        k.Tube(elbow, elbow + side * 1.5f, 0.28f, 0.28f, skin, 6);
                        k.Cyl(elbow + side * 1.5f - Vector3.up * 0.2f, 0.3f, 0.22f, tall * 0.32f, 6, skin);
                    }
                    return 0.5f;
                }
                if (roll < 0.5f) { k.Rock(at, R(rng, 0.6f, 1.6f), rng, C(0.44f, 0.38f, 0.22f)); return 0f; }
                break;
            case Growth.Salt:
                if (roll < 0.75f)
                {
                    k.Cyl(at - Vector3.up * 0.3f, size * 0.7f, size * 0.18f, size * 1.4f, 6, C(0.92f, 0.88f, 0.84f), yaw);
                    return size * 0.35f;
                }
                break;
            case Growth.Spires:
                if (roll < 0.55f) // a hoodoo: soft neck, hard cap
                {
                    float tall = 4f + size * 2.2f, r = tall * 0.16f;
                    Color red = Color.Lerp(land.mid, land.high, R(rng, 0f, 1f));
                    red.a = 1f;
                    k.Cyl(at - Vector3.up * 0.5f, r * 1.3f, r * 0.62f, tall, 7, red, yaw);
                    k.Cyl(at + Vector3.up * (tall - 0.6f), r * 0.75f, r * 1.25f, r * 0.7f, 7, stone, yaw);
                    return r * 1.1f;
                }
                break;
            case Growth.Scrap:
                if (roll < 0.85f)
                {
                    Color rust = Color.Lerp(C(0.42f, 0.24f, 0.13f), C(0.32f, 0.32f, 0.33f), R(rng, 0f, 1f));
                    var tip = Quaternion.Euler(R(rng, -50f, 50f), yaw, R(rng, -50f, 50f));
                    if (roll < 0.35f) k.Slab(at + Vector3.up * size * 0.3f, tip, new Vector3(size * 1.6f, 0.35f, size), rust);                       // hull plate
                    else if (roll < 0.6f) k.Loft(at + Vector3.up * size * 0.2f, tip, new[] { Vector3.zero, Vector3.up * size * 1.8f }, new[] { Vector2.one * size * 0.4f, Vector2.one * size * 0.34f }, 9, rust); // pipe
                    else // ribs of something
                        for (int i = 0; i < 3; i++)
                            k.Slab(at + KitMesh.Turn(yaw, Vector3.forward * i * 1.7f) + Vector3.up * size * 0.7f, Quaternion.Euler(8f * i - 10f, yaw, 16f), new Vector3(0.4f, size * 1.7f, 0.5f), rust, 0.6f);
                    return size * 0.4f;
                }
                break;
            case Growth.Cinders:
                if (roll < 0.14f)
                {
                    k.Cyl(at, size, size * 0.55f, size * 0.7f, 7, stone, yaw);
                    k.Cyl(at + Vector3.up * size * 0.7f, size * 0.42f, size * 0.42f, 0.3f, 7, KitMesh.Glow(C(1f, 0.35f, 0.07f), 0.9f), yaw);
                    return size * 0.7f;
                }
                break;
            case Growth.LavaVents:
                if (roll < 0.6f)
                {
                    k.Cyl(at - Vector3.up * 0.4f, size * 0.9f, size * 0.5f, size * 1.3f, 7, stone, yaw);
                    k.Cyl(at + Vector3.up * (size * 1.3f - 0.4f), size * 0.4f, size * 0.4f, 0.3f, 7, KitMesh.Glow(C(1f, 0.4f, 0.08f), 1f), yaw);
                    k.Slab(at + KitMesh.Turn(yaw, Vector3.forward * size * 0.72f) + Vector3.up * size * 0.4f, Quaternion.Euler(-18f, yaw, 0f), new Vector3(size * 0.16f, size * 1.2f, 0.2f), KitMesh.Glow(C(1f, 0.32f, 0.05f), 0.9f));
                    return size * 0.6f;
                }
                break;
            case Growth.Charred:
            case Growth.Petrified:
                if (roll < 0.88f)
                {
                    float tall = R(rng, 6f, 14f) * (roll < 0.25f ? 0.35f : 1f);
                    Color bark = land.growth == Growth.Charred ? C(0.06f, 0.055f, 0.055f) : C(0.21f, 0.2f, 0.19f);
                    Vector3 top = at + Vector3.up * tall + new Vector3(lean.x, 0f, lean.z) * 0.4f;
                    k.Tube(at - Vector3.up * 0.4f, top, tall * 0.05f, tall * 0.014f, bark, 5);
                    for (int i = 0; i < 3 && tall > 5f; i++) // what's left of the branches
                    {
                        Vector3 from = Vector3.Lerp(at, top, 0.45f + i * 0.17f);
                        k.Tube(from, from + KitMesh.Turn(yaw + i * 130f, new Vector3(0f, 0.55f, 1f)) * tall * 0.2f, tall * 0.02f, 0.03f, bark, 4);
                    }
                    return tall * 0.05f;
                }
                break;
            case Growth.Sulphur:
                if (roll < 0.6f)
                {
                    k.Rock(at, size * 0.9f, rng, Color.Lerp(C(0.85f, 0.72f, 0.12f), C(0.62f, 0.4f, 0.1f), R(rng, 0f, 1f)));
                    return size * 0.5f;
                }
                break;
            case Growth.Chimes: // singing crystal in the grass
                if (roll < 0.6f)
                {
                    k.Cyl(at, size * 0.4f, size * 0.12f, size * 1.6f, 5, KitMesh.Glow(C(0.35f, 0.95f, 0.78f), 0.55f), yaw);
                    return size * 0.3f;
                }
                break;
            case Growth.Crystals:
                if (roll < 0.85f)
                {
                    float big = 1.5f + size * 1.5f;
                    Color light = Color.Lerp(C(0.25f, 0.6f, 1f), C(0.6f, 0.95f, 1f), R(rng, 0f, 1f));
                    for (int i = 0; i < 3; i++)
                    {
                        Vector3 way = KitMesh.Turn(yaw + i * 120f, new Vector3(0f, 1f, 0.3f + 0.25f * i)).normalized;
                        float len = big * (2f - i * 0.45f), r = big * (0.3f - i * 0.06f);
                        k.Loft(at - Vector3.up * 0.4f, Quaternion.FromToRotation(Vector3.up, way),
                               new[] { Vector3.zero, Vector3.up * len * 0.82f, Vector3.up * len }, new[] { Vector2.one * r * 0.8f, Vector2.one * r, Vector2.one * 0.02f }, 5, KitMesh.Glow(light, 0.35f + 0.12f * i));
                    }
                    return big * 0.3f;
                }
                break;
            case Growth.Glowcaps:
                if (roll < 0.9f)
                {
                    float tall = roll < 0.12f ? R(rng, 14f, 22f) : R(rng, 2f, 9f), r = tall * R(rng, 0.34f, 0.5f);
                    Color cap = Color.Lerp(C(0.75f, 0.25f, 0.8f), C(0.3f, 0.55f, 0.95f), R(rng, 0f, 1f));
                    k.Cyl(at - Vector3.up * 0.3f, tall * 0.07f, tall * 0.045f, tall * 0.86f, 7, C(0.72f, 0.68f, 0.76f));
                    k.Cyl(at + Vector3.up * tall * 0.78f, r * 0.2f, r * 0.96f, tall * 0.06f, 11, KitMesh.Glow(cap, 0.8f));   // lit gills
                    k.Dome(at + Vector3.up * tall * 0.84f, r, tall * 0.24f, 11, KitMesh.Glow(cap * 0.7f, 0.12f));
                    return tall * 0.07f;
                }
                break;
            case Growth.Lamps: // tall stems with a light on, standing in the shallows
                if (roll < 0.85f)
                {
                    float tall = R(rng, 2.5f, 6.5f);
                    Color light = KitMesh.Glow(Color.Lerp(C(1f, 0.9f, 0.55f), C(0.5f, 1f, 0.85f), R(rng, 0f, 1f)), 0.9f);
                    Vector3 top = at + Vector3.up * tall + lean * 0.35f;
                    k.Tube(at - Vector3.up * 0.4f, top, 0.12f, 0.05f, C(0.3f, 0.5f, 0.44f), 4);
                    k.Cyl(top - Vector3.up * 0.1f, 0.14f, 0.42f, 0.55f, 6, light, yaw);
                    return 0f;
                }
                break;
            case Growth.Glass:
                if (roll < 0.5f) { k.Box(at - Vector3.up * 0.4f, new Vector3(size * 0.6f, size * 1.9f, size * 0.18f), yaw, C(0.03f, 0.03f, 0.04f), 0.2f, lean); return size * 0.2f; }
                break;
            case Growth.Scrub:
                break;
        }
        Drew = Loot.Crop.Rock;
        k.Rock(at, size, rng, stone);
        return size > 2.2f ? size * 0.7f : 0f;
    }

    static void Blade(KitMesh k, Vector3 at, float size, float yaw, Vector3 lean, Color col, float glow)
        => k.Box(at - Vector3.up * 0.3f, new Vector3(size * 0.5f, size * 1.7f, size * 0.4f), yaw, KitMesh.Glow(col, glow), 0.15f, lean);

    static void Conifer(KitMesh k, Vector3 at, float tall, Color leaf, Color bark, float yaw)
    {
        leaf.a = 1f;
        k.Cyl(at - Vector3.up * 0.4f, tall * 0.04f, 0.04f, tall * 0.5f, 5, bark);
        k.Cyl(at + Vector3.up * tall * 0.16f, tall * 0.25f, 0.04f, tall * 0.5f, 6, leaf * 0.82f + new Color(0f, 0f, 0f, 0.18f), yaw);
        k.Cyl(at + Vector3.up * tall * 0.42f, tall * 0.18f, 0.04f, tall * 0.58f, 6, leaf, yaw + 30f);
    }
}
