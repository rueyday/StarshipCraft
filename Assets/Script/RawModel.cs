using System.Collections.Generic;
using UnityEngine;

// What the raw materials look like: a handful of each, about a metre across.
// For their pictures, and for anything that wants to show one lying about.
public static class RawModel
{
    class Heap { public Mesh[] meshes; public Material[] mats; }
    static readonly Heap[] heaps = new Heap[Mats.Raws.Length];

    static readonly List<Material> used = new List<Material>();
    static readonly List<List<CombineInstance>> parts = new List<List<CombineInstance>>();

    // Hangs it under `at`: one piece for each thing it is made of, kept for next time.
    public static void Build(Transform at, int raw)
    {
        var heap = heaps[raw];
        if (heap == null || heap.meshes[0] == null) heap = heaps[raw] = Model(raw);
        for (int i = 0; i < heap.meshes.Length; i++)
        {
            var go = new GameObject(Mats.Raws[raw].name);
            go.transform.SetParent(at, false);
            go.AddComponent<MeshFilter>().sharedMesh = heap.meshes[i];
            go.AddComponent<MeshRenderer>().sharedMaterial = heap.mats[i];
        }
    }

    static Heap Model(int raw)
    {
        used.Clear(); parts.Clear();
        Draw(Mats.Raws[raw].name, Mats.Raws[raw].color, raw);
        var h = new Heap { meshes = new Mesh[used.Count], mats = used.ToArray() };
        for (int i = 0; i < used.Count; i++)
        {
            h.meshes[i] = new Mesh { name = Mats.Raws[raw].name };
            h.meshes[i].CombineMeshes(parts[i].ToArray(), true, true);
        }
        return h;
    }

    static void Put(Mesh mesh, Material mat, Vector3 pos, Vector3 size, Vector3 turn = default(Vector3))
    {
        int i = used.IndexOf(mat);
        if (i < 0) { i = used.Count; used.Add(mat); parts.Add(new List<CombineInstance>()); }
        parts[i].Add(new CombineInstance { mesh = mesh, transform = Matrix4x4.TRS(pos, Quaternion.Euler(turn), size) });
    }

    static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);
    static Vector3 One(float s) => new Vector3(s, s, s);

    static readonly Quaternion Toward = Quaternion.FromToRotation(Vector3.up, new Vector3(0.62f, 0.68f, 0.38f)); // tipped up to be looked at

    static Material Made(string name)
    {
        for (int i = 0; i < Mats.Count; i++) if (Mats.Of(i).name == name) return FX.MatOf(i, false);
        return FX.MatOf(0, false);
    }

    static void Lumps(Material mat, int seed, float big = 0.42f)
    {
        Put(MeshFactory.CreateAsteroidMesh(seed), mat, V(-0.06f, 0.02f, -0.12f), V(1.1f, 0.95f, 1f) * big, V(10f, 30f, 0f));
        Put(MeshFactory.CreateAsteroidMesh(seed + 1), mat, V(0.36f, -0.2f, 0.12f), One(big * 0.58f), V(0f, 80f, 30f));
        Put(MeshFactory.CreateAsteroidMesh(seed + 2), mat, V(-0.16f, -0.24f, 0.36f), One(big * 0.5f), V(40f, 10f, 0f));
    }

    // Bright bits showing on a lump: a scatter of small ones just under its skin.
    static void Flecks(Material mat, int seed, int count, float size, float reach = 0.4f)
    {
        var rng = new System.Random(seed);
        for (int i = 0; i < count; i++)
        {
            float y = (float)rng.NextDouble() * 1.3f - 0.4f, a = (float)rng.NextDouble() * 6.283f, s = Mathf.Sqrt(Mathf.Max(0f, 1f - y * y));
            Put(MeshFactory.CreateAsteroidMesh(seed + i % 3), mat, V(-0.06f, 0.02f, -0.12f) + V(Mathf.Cos(a) * s, y, Mathf.Sin(a) * s) * reach,
                One(size * (0.6f + (float)rng.NextDouble() * 0.7f)), V(a * 90f, y * 200f, 0f));
        }
    }

    // A pointed crystal, standing at `at` and leaning over.
    static void Shard(Material mat, Vector3 at, float wide, float tall, Vector3 lean, int sides = 6)
    {
        Quaternion q = Quaternion.Euler(lean) * Quaternion.Euler(-90f, 0f, 0f);
        Vector3 up = q * Vector3.forward;
        float body = tall * 0.7f;
        Put(MeshFactory.CreateCone(0.8f, 1f, 1f, sides, false), mat, at, V(wide, wide, body), q.eulerAngles);
        Put(MeshFactory.CreateCone(1f, 0.04f, 1f, sides, false), mat, at + up * body, V(wide, wide, tall - body), q.eulerAngles);
    }

    static void Rod(Material mat, Vector3 a, Vector3 b, float r, int sides = 10, bool smooth = true)
        => Put(MeshFactory.CreateCone(1f, 1f, 1f, sides, smooth), mat, a, V(r, r, (b - a).magnitude), Quaternion.LookRotation(b - a).eulerAngles);

    // `size` is right across it: the game's sphere is a metre from its middle.
    static void Ball(Material mat, Vector3 pos, Vector3 size, Vector3 turn = default(Vector3)) => Put(MeshFactory.CreateSphereMesh(), mat, pos, size * 0.5f, turn);

    static void Slab(Material mat, Vector3 pos, Vector3 size, Vector3 turn) => Put(ShapeMesh.Of(Shape.Cube), mat, pos, size, turn);

    static void Draw(string name, Color c, int raw)
    {
        int seed = 300 + raw * 7;
        Color dark = Color.black;
        switch (name)
        {
            case "Iron ore": // red-brown, with the metal showing
                Lumps(FX.Standard(new Color(0.46f, 0.27f, 0.21f), dark, 0.15f, 0.3f, FX.TexArmor), seed);
                Flecks(Made("Steel"), seed, 12, 0.075f, 0.36f);
                break;
            case "Nickel": // pellets, heaped
                for (int i = 0; i < 10; i++)
                    Ball(FX.Standard(new Color(0.78f, 0.78f, 0.72f), dark, 0.6f, 0.72f), i < 6 ? V(i % 3 * 0.34f - 0.42f + i / 3 * 0.17f, -0.26f, i / 3 * 0.3f - 0.2f) : i < 9 ? V((i - 6) * 0.34f - 0.34f, 0.02f, -0.05f) : V(0.02f, 0.3f, -0.05f), One(0.36f), V(i * 40f, i * 70f, 0f));
                break;
            case "Carbon": // coal: flat, black, shining faces
                for (int i = 0; i < 7; i++)
                    Slab(FX.Standard(new Color(0.17f, 0.17f, 0.19f), dark, 0.3f, 0.82f, FX.TexArmor), V(Mathf.Sin(i * 2.1f) * 0.27f, -0.22f + (i > 4 ? 0.32f : i * 0.03f), Mathf.Cos(i * 2.1f) * 0.27f), V(0.42f, 0.34f, 0.38f) * (1f - i * 0.06f), V(i * 37f, i * 61f, i * 23f));
                break;
            case "Silica": // clear points out of a bed of sand
                Put(MeshFactory.CreateCone(0.55f, 0.2f, 0.26f, 18), Made("Sandstone"), V(0f, -0.4f, 0f), One(1f), V(-90f, 0f, 0f));
                for (int i = 0; i < 5; i++) Shard(FX.Standard(new Color(0.93f, 0.93f, 0.9f), new Color(0.1f, 0.1f, 0.1f), 0.1f, 0.93f), V(Mathf.Sin(i * 1.3f) * 0.2f, -0.25f, Mathf.Cos(i * 1.3f) * 0.2f), 0.11f, 0.55f - i * 0.05f, V(Mathf.Cos(i * 1.3f) * 26f, 0f, -Mathf.Sin(i * 1.3f) * 26f));
                break;
            case "Titanium": // bars
                for (int i = 0; i < 3; i++) Bar(Made("Titanium"), V(i == 2 ? 0f : i * 0.44f - 0.22f, i == 2 ? 0.1f : -0.17f, 0f), i == 2 ? 14f : 0f);
                break;
            case "Copper": // a heap of nuggets, green where they are old
                for (int i = 0; i < 8; i++)
                    Put(MeshFactory.CreateAsteroidMesh(seed + i % 4), Made(i % 4 == 3 ? "Green copper" : "Copper plate"), i < 5 ? V(Mathf.Sin(i * 1.26f) * 0.32f, -0.24f, Mathf.Cos(i * 1.26f) * 0.32f) : i < 7 ? V(i == 5 ? -0.12f : 0.17f, 0.02f, i == 5 ? 0.08f : -0.05f) : V(0f, 0.26f, 0f), One(0.22f - i * 0.007f), V(i * 50f, i * 80f, 0f));
                break;
            case "Timber":
            {
                Material bark = FX.Standard(new Color(0.27f, 0.18f, 0.12f), dark, 0f, 0.15f, FX.TexVent, 2f), cut = Made("Planks");
                for (int i = 0; i < 3; i++)
                {
                    Vector3 a = V(i == 2 ? 0f : i * 0.44f - 0.22f, i == 2 ? 0.17f : -0.2f, -0.5f), b = a + Vector3.forward * (0.95f + i * 0.05f);
                    Rod(bark, a, b, 0.21f, 12);
                    Rod(cut, b, b + Vector3.forward * 0.015f, 0.185f, 12);
                    Rod(FX.Standard(new Color(0.42f, 0.27f, 0.15f), dark, 0f, 0.2f), b + Vector3.forward * 0.012f, b + Vector3.forward * 0.02f, 0.075f, 12);
                }
                break;
            }
            case "Stone": Lumps(FX.Standard(new Color(0.62f, 0.61f, 0.58f), dark, 0f, 0.2f, FX.TexArmor), seed); break;
            case "Basalt": // broken columns
                for (int i = 0; i < 5; i++)
                    Rod(Made("Basalt"), V(i % 3 * 0.33f - 0.3f + i / 3 * 0.16f, -0.45f, i / 3 * 0.3f - 0.12f), V(i % 3 * 0.33f - 0.3f + i / 3 * 0.16f, 0.4f - i * 0.17f, i / 3 * 0.3f - 0.12f), 0.19f, 6, false);
                break;
            case "Obsidian": // knives
                for (int i = 0; i < 6; i++)
                    Shard(FX.Standard(new Color(0.17f, 0.12f, 0.26f), dark, 0.5f, 0.93f), V(Mathf.Sin(i * 1.05f) * 0.16f, -0.42f, Mathf.Cos(i * 1.05f) * 0.16f), 0.17f, i == 0 ? 0.95f : 0.62f, V(Mathf.Cos(i * 1.05f) * (i == 0 ? 5f : 32f), i * 30f, -Mathf.Sin(i * 1.05f) * (i == 0 ? 5f : 32f)), 4);
                break;
            case "Deep ice":
                for (int i = 0; i < 4; i++)
                    Slab(Made("Ice"), V(i == 3 ? 0f : Mathf.Sin(i * 2.1f) * 0.26f, i == 3 ? 0.24f : -0.2f, i == 3 ? 0f : Mathf.Cos(i * 2.1f) * 0.26f), One(i == 3 ? 0.4f : 0.46f), V(i * 9f, i * 34f, i * 7f));
                break;
            case "Wyrm scale": // three of them, each as big as a plate
                for (int i = 0; i < 3; i++)
                {
                    Vector3 p = Toward * V(i * 0.26f - 0.26f, i * 0.09f - 0.1f, i == 1 ? -0.16f : 0.14f);
                    Put(MeshFactory.CreateCone(0.4f, 0.16f, 0.12f, 7, false), Made("Wyrm scale"), p, One(1f), (Toward * Quaternion.Euler(-90f, 0f, i * 25f)).eulerAngles);
                    Ball(Made("Wyrm scale"), p, V(0.78f, 0.1f, 0.78f), (Toward * Quaternion.Euler(0f, i * 40f, 0f)).eulerAngles);
                }
                break;
            case "Rust sand":
                Put(MeshFactory.CreateCone(0.62f, 0.04f, 0.56f, 20), FX.Standard(c, dark, 0f, 0.12f, FX.TexArmor, 3f), V(0f, -0.35f, 0f), One(1f), V(-90f, 0f, 0f));
                Put(MeshFactory.CreateCone(0.34f, 0.02f, 0.3f, 16), FX.Standard(c * 0.8f, dark, 0f, 0.12f, FX.TexArmor, 3f), V(0.3f, -0.35f, 0.34f), One(1f), V(-90f, 0f, 0f));
                break;
            case "Walker plate": // torn off, bolts and all
            {
                Material red = Made("Walker armour"), steel = Made("Steel");
                Vector3 turn = Toward.eulerAngles, up = Toward * Vector3.up;
                Slab(red, Vector3.zero, V(0.7f, 0.14f, 0.95f), turn);
                Put(ShapeMesh.Of(Shape.Wedge), red, Toward * V(-0.1f, 0.15f, -0.18f), V(0.42f, 0.2f, 0.5f), turn);
                for (int i = 0; i < 4; i++)
                {
                    Vector3 p = Toward * V(i % 2 * 0.54f - 0.27f, 0.06f, i / 2 * 0.78f - 0.39f);
                    Rod(steel, p, p + up * 0.06f, 0.06f, 6, false);
                }
                break;
            }
            case "Resonant crystal":
                for (int i = 0; i < 7; i++)
                    Shard(FX.Standard(new Color(0.16f, 0.5f, 0.47f), new Color(0.12f, 0.55f, 0.5f) * (i % 2 == 0 ? 1f : 0.6f), 0.2f, 0.94f), V(Mathf.Sin(i * 0.9f) * 0.18f, -0.45f, Mathf.Cos(i * 0.9f) * 0.18f), i == 0 ? 0.17f : 0.11f, i == 0 ? 1f : 0.78f - i * 0.05f, V(Mathf.Cos(i * 0.9f) * (i == 0 ? 0f : 27f), 0f, -Mathf.Sin(i * 0.9f) * (i == 0 ? 0f : 27f)));
                break;
            case "Glowcap":
                for (int i = 0; i < 3; i++)
                {
                    Vector3 foot = V(i == 0 ? -0.08f : i == 1 ? 0.33f : -0.36f, -0.45f, i == 0 ? -0.05f : i == 1 ? 0.12f : 0.26f);
                    float tall = i == 0 ? 0.55f : i == 1 ? 0.34f : 0.24f, wide = i == 0 ? 0.74f : i == 1 ? 0.46f : 0.36f;
                    Rod(FX.Standard(new Color(0.75f, 0.85f, 0.74f), new Color(0.05f, 0.14f, 0.09f), 0f, 0.4f), foot, foot + Vector3.up * tall, 0.075f * wide / 0.5f);
                    Put(ShapeMesh.Of(Shape.Dome), Made("Glowcap"), foot + Vector3.up * (tall + wide * 0.3f), V(wide, wide * 0.72f, wide));
                }
                break;
            case "Quiet stone":
                Slab(Made("Quiet stone"), V(-0.05f, 0f, -0.05f), V(0.6f, 0.92f, 0.34f), V(0f, 24f, 4f));
                Slab(Made("Quiet stone"), V(0.24f, -0.3f, 0.3f), V(0.38f, 0.3f, 0.3f), V(0f, -20f, 0f));
                break;
            case "Old bone":
            {
                Material bone = Made("Bone");
                Vector3 a = V(-0.36f, -0.3f, 0.2f), b = V(0.34f, 0.3f, -0.18f), across = V(0.1f, -0.12f, 0.02f);
                Rod(bone, a, b, 0.095f, 12);
                foreach (var end in new[] { a, b })
                    for (int s = -1; s <= 1; s += 2) Ball(bone, end + across * s, One(0.34f));
                break;
            }
            case "Scrap":
            {
                Material rust = Made("Rust plate"), steel = FX.Standard(new Color(0.45f, 0.46f, 0.5f), dark, 0.9f, 0.6f, FX.TexBrushed), hull = Made("Gunmetal");
                Slab(rust, V(-0.1f, -0.3f, 0.05f), V(0.85f, 0.07f, 0.6f), V(6f, 20f, 8f));
                Slab(hull, V(0.15f, -0.12f, -0.1f), V(0.6f, 0.06f, 0.5f), V(-24f, 60f, 18f));
                Rod(steel, V(-0.45f, -0.15f, 0.3f), V(0.4f, 0.2f, -0.05f), 0.07f);
                Rod(steel, V(-0.12f, 0.06f, 0.1f), V(-0.1f, 0.2f, 0.16f), 0.23f, 16);
                for (int i = 0; i < 8; i++) Slab(steel, V(-0.11f, 0.13f, 0.13f) + Quaternion.Euler(23f, 0f, 0f) * V(Mathf.Cos(i * 0.785f), 0f, Mathf.Sin(i * 0.785f)) * 0.25f, V(0.09f, 0.13f, 0.09f), V(23f, -i * 45f, 0f)); // a gear
                break;
            }
            case "Circuitry":
            {
                Vector3 turn = Toward.eulerAngles;
                Slab(Made("Circuit board"), Vector3.zero, V(0.8f, 0.05f, 0.95f), turn);
                for (int i = 0; i < 3; i++)
                    Slab(FX.Standard(new Color(0.06f, 0.06f, 0.07f), dark, 0.2f, 0.6f), Toward * V(i % 2 * 0.3f - 0.17f, 0.06f, i * 0.27f - 0.27f), V(0.2f, 0.09f, 0.2f), turn);
                for (int i = 0; i < 8; i++) Slab(Made("Gold leaf"), Toward * V(0.41f, 0f, i * 0.105f - 0.37f), V(0.09f, 0.07f, 0.06f), turn);
                break;
            }
            case "Gold":
                Lumps(Made("Gold leaf"), seed, 0.4f);
                Flecks(Made("Gold leaf"), seed, 7, 0.11f, 0.33f);
                break;
            case "Sunglass": // a lens the size of a plate, with the sun still in it
            {
                Quaternion q = Toward * Quaternion.Euler(-90f, 0f, 0f);
                Ball(FX.Standard(new Color(0.75f, 0.4f, 0.1f), new Color(0.42f, 0.17f, 0.02f), 0.35f, 0.96f), Vector3.zero, V(0.84f, 0.84f, 0.3f), q.eulerAngles);
                Put(MeshFactory.CreateCone(0.5f, 0.5f, 0.1f, 24), Made("Brass"), q * V(0f, 0f, -0.08f), One(1f), q.eulerAngles);
                break;
            }
            case "Fibre": // a sheaf, tied
                for (int i = 0; i < 16; i++)
                {
                    float a = i * 2.4f, r = 0.045f * Mathf.Sqrt(i);
                    Vector3 p = V(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r);
                    Rod(FX.Standard(c * (0.75f + i % 4 * 0.14f), dark, 0f, 0.25f), p * 2.1f + Vector3.down * 0.5f, p * 0.9f, 0.032f, 5);
                    Rod(FX.Standard(c * (0.75f + i % 4 * 0.14f), dark, 0f, 0.25f), p * 0.9f, p * 2.7f + Vector3.up * (0.42f + i % 3 * 0.07f), 0.032f, 5);
                }
                Rod(Made("Leather"), V(0f, -0.06f, 0f), V(0f, 0.06f, 0f), 0.2f, 14);
                break;
            case "Pigment": // a bowl of it
                Put(MeshFactory.CreateBell(0.24f, 0.52f, 0.36f, 20), Made("Planks"), V(0f, -0.4f, 0f), One(1f), V(-90f, 0f, 0f));
                Put(MeshFactory.CreateCone(0.24f, 0.24f, 0.02f, 16), Made("Planks"), V(0f, -0.4f, 0f), One(1f), V(-90f, 0f, 0f));
                Put(MeshFactory.CreateCone(0.45f, 0.03f, 0.34f, 20), FX.Standard(c, c * 0.12f, 0f, 0.1f, FX.TexArmor, 3f), V(0f, -0.13f, 0f), One(1f), V(-90f, 0f, 0f));
                break;
            case "Cobalt": // cubes grown into each other
                for (int i = 0; i < 6; i++)
                    Slab(FX.Standard(c, new Color(0f, 0.01f, 0.04f), 0.9f, 0.86f, FX.TexArmor), V(Mathf.Sin(i * 2.4f) * 0.25f, -0.18f + i * 0.09f, Mathf.Cos(i * 2.4f) * 0.25f), One(0.5f - i * 0.045f), V(i * 14f, i * 33f, i * 19f));
                break;
            default: Lumps(FX.Standard(c, dark, 0.2f, 0.4f, FX.TexArmor), seed); break;
        }
    }

    // Cast in a mould: narrower on top.
    static void Bar(Material mat, Vector3 at, float turn)
    {
        Quaternion q = Quaternion.Euler(0f, turn, 0f);
        Slab(mat, at, V(0.26f, 0.24f, 0.86f), V(0f, turn, 0f));
        for (int s = -1; s <= 1; s += 2) // its sloping sides
            Put(ShapeMesh.Of(Shape.Wedge), mat, at + q * V(s * 0.165f, 0f, 0f), V(0.86f, 0.24f, 0.07f), V(0f, turn + 90f * s, 0f));
    }
}
