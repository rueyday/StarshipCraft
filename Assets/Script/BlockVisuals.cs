using UnityEngine;

// Builds the visual geometry for one block, shared by ShipBuilder (preview)
// and Ship (flyable) so blocks look identical in both modes. Each functional
// block has a distinct silhouette, and every Mk II variant is visibly fancier:
//   Thruster — chamfered nacelle, mount collar, radiator spine, nozzle bell
//              + glowing ring; Mk II: bigger bell, side fins, blue flame ring
//   Gun      — chamfered receiver, breech, octagonal barrel shroud, muzzle
//              brake, ammo feed; Mk II: twin barrels and a targeting fin
//   RCS      — chamfered pod, four nozzles, bolted base flange, sensor eye;
//              Mk II: bigger jets inside a glowing gyro ring
//   Hull     — chamfered plating beam with a corner conduit and a seam band;
//              Mk II: lighter alloy with a glowing waistband
//   Armor    — full-cell slab with six bolted pads and a hazard-striped
//              girdle; Mk II: bevelled alloy pads and live accent trim
//   Core     — caged reactor: ribs wrapping the cell with glowing windows
//              between them, plus a containment ring
// Mk III keeps the Mk II silhouette and adds its ability hardware in
// violet-gold: drive coils, capacitor rings, a crossed flip gyro, reactive
// corner charges, lattice banding.
//
// Two rules keep this file honest. Everything must stay inside its own 1 m
// cell or ships visually interpenetrate (the engine bells and gun barrels
// deliberately break out along the block's axis — nothing else does), and the
// part count is a budget: a 40-block ship pays for each of these renderers
// forty times over, so one cleverly-shaped part beats five small ones. The
// chamfered bodies are the cheapest win in here: same single part as a cube,
// but the cut edges catch a highlight and leave V-grooves between neighbours
// so a wall of blocks reads as panelled plating.
public static class BlockVisuals
{
    public static Renderer Attach(Transform parent, BlockDef def, Faction f)
    {
        Color accent = FX.Accent(f);
        // mk2 = "the fancier silhouette", which Mk III inherits and then adds
        // its own violet-gold hardware on top of.
        bool mk2 = def.mk >= 2;
        bool mk3 = def.mk >= 3;
        Color exotic = Color.Lerp(accent, new Color(1f, 0.72f, 0.25f), 0.65f);
        // Shared greeble surfaces. Tiled 2x so a 1 m part shows two panel
        // cells rather than one stretched one.
        Material dark  = FX.Standard(new Color(0.09f, 0.09f, 0.11f), Color.black, 0.8f, 0.6f,
                                     FX.TexBrushed, 2f);
        Material panel = FX.Standard(new Color(0.2f, 0.21f, 0.24f), Color.black, 0.85f, 0.5f,
                                     FX.TexPanel, 2f);
        Material block = FX.BlockMat(f, def);

        switch (def.type)
        {
            case BlockType.Thruster:
            {
                var body = Chamfer(parent, Vector3.zero, new Vector3(0.95f, 0.95f, 0.8f), block);
                float bell = mk2 ? 0.52f : 0.44f;
                // Machined mount collar where the bell bolts on. One flat-shaded
                // prism buys the assembled-hardware read that a stack of rings
                // would cost five parts for.
                Prism(parent, new Vector3(0f, 0f, -0.42f), Vector3.forward, 0.55f, 0.16f, panel);
                Cone(parent, new Vector3(0f, 0f, -0.4f), Vector3.back, 0.2f, bell, mk2 ? 0.55f : 0.5f, dark);
                Color ring = mk3 ? new Color(0.78f, 0.45f, 1f) * 3.2f
                           : mk2 ? new Color(0.4f, 0.75f, 1f) * 2.6f
                                 : new Color(1f, 0.5f, 0.1f) * 2.2f;
                Cone(parent, new Vector3(0f, 0f, mk2 ? -0.93f : -0.88f), Vector3.back,
                     bell * 0.82f, bell * 0.82f, 0.06f, FX.Standard(Color.black, ring, 0f, 0.5f));
                if (!mk3) // radiator spine — tells you which way the engine faces
                          // even with the bell pointed away. The Mk III coil cage
                          // occupies the same space, so it takes over the read.
                    Cube(parent, new Vector3(0f, 0.44f, -0.04f), new Vector3(0.68f, 0.12f, 0.62f),
                         FX.Standard(new Color(0.13f, 0.13f, 0.15f), new Color(1f, 0.4f, 0.1f) * 0.5f,
                                     0.7f, 0.5f, FX.TexVent, 2f));
                if (mk2)
                {
                    Cube(parent, new Vector3(0.5f, 0f, -0.1f), new Vector3(0.1f, 0.5f, 0.75f), dark);
                    Cube(parent, new Vector3(-0.5f, 0f, -0.1f), new Vector3(0.1f, 0.5f, 0.75f), dark);
                }
                if (mk3) // blink coils: a vaned drive cage around the bell
                {
                    Material coil = FX.Standard(Color.black, exotic * 2.4f, 0f, 0.5f);
                    Cube(parent, new Vector3(0f, 0.5f, -0.1f), new Vector3(0.5f, 0.1f, 0.75f), dark);
                    Cube(parent, new Vector3(0f, -0.5f, -0.1f), new Vector3(0.5f, 0.1f, 0.75f), dark);
                    Cone(parent, new Vector3(0f, 0f, -0.25f), Vector3.back, 0.6f, 0.6f, 0.05f, coil);
                    Cone(parent, new Vector3(0f, 0f, 0.42f), Vector3.back, 0.5f, 0.5f, 0.05f, coil);
                }
                return body;
            }

            case BlockType.Gun:
            {
                var body = Chamfer(parent, Vector3.zero, new Vector3(0.8f, 0.8f, 0.9f), block);
                Cube(parent, new Vector3(0f, 0.32f, 0.1f), new Vector3(0.5f, 0.3f, 0.6f), dark);
                // Octagonal barrel shroud: hides the barrel root and keeps the
                // gun reading as machined hardware even seen head-on.
                // Kept short on the Mk II so it clears the first Mk III
                // capacitor ring at z 0.55 instead of swallowing it.
                Prism(parent, new Vector3(0f, 0f, 0.36f), Vector3.forward,
                      mk2 ? 0.34f : 0.27f, mk2 ? 0.18f : 0.3f, panel);
                Material tip = FX.Standard(Color.black, accent * 2.5f, 0f, 0.5f);
                if (mk2)
                {
                    Cube(parent, new Vector3(0f, 0.55f, -0.1f), new Vector3(0.08f, 0.35f, 0.5f), dark);
                    for (int side = -1; side <= 1; side += 2)
                    {
                        float x = side * 0.16f;
                        Cone(parent, new Vector3(x, 0f, 0.45f), Vector3.forward, 0.13f, 0.1f, 0.45f, dark);
                        Cone(parent, new Vector3(x, 0f, 0.9f), Vector3.forward, 0.07f, 0.07f, 0.58f, dark);
                        Cone(parent, new Vector3(x, 0f, 1.48f), Vector3.forward, 0.08f, 0.04f, 0.08f, tip);
                    }
                    if (mk3) // capacitor rings that hold the charged shot
                    {
                        Material coil = FX.Standard(Color.black, exotic * 2.2f, 0f, 0.5f);
                        for (int i = 0; i < 3; i++)
                            Cone(parent, new Vector3(0f, 0f, 0.55f + i * 0.34f), Vector3.forward,
                                 0.27f, 0.27f, 0.05f, coil);
                    }
                }
                else
                {
                    // Ammo feed along the flank, and a brake on the single
                    // barrel — the Mk II spends those parts on its second barrel.
                    Cube(parent, new Vector3(0.42f, -0.18f, -0.12f), new Vector3(0.13f, 0.13f, 0.66f), dark);
                    Cone(parent, new Vector3(0f, 0f, 0.45f), Vector3.forward, 0.16f, 0.13f, 0.45f, dark);
                    Cone(parent, new Vector3(0f, 0f, 0.9f), Vector3.forward, 0.08f, 0.08f, 0.5f, dark);
                    Prism(parent, new Vector3(0f, 0f, 1.24f), Vector3.forward, 0.13f, 0.1f, panel);
                    Cone(parent, new Vector3(0f, 0f, 1.4f), Vector3.forward, 0.09f, 0.05f, 0.08f, tip);
                }
                return body;
            }

            case BlockType.Cannon:
            {
                // One fat barrel on a squat receiver: everything about it says
                // slow and heavy next to the gun's twin needles. Recoil
                // cylinders ride the flanks; the breech glows between shots.
                var body = Chamfer(parent, Vector3.zero, new Vector3(0.92f, 0.86f, 0.9f), block);
                Material tip = FX.Standard(Color.black, (mk3 ? exotic : accent) * 2.6f, 0f, 0.5f);
                Cube(parent, new Vector3(0.46f, -0.1f, -0.05f), new Vector3(0.12f, 0.3f, 0.7f), dark);
                Cube(parent, new Vector3(-0.46f, -0.1f, -0.05f), new Vector3(0.12f, 0.3f, 0.7f), dark);
                Prism(parent, new Vector3(0f, 0f, 0.4f), Vector3.forward, 0.38f, 0.2f, panel);
                Cone(parent, new Vector3(0f, 0f, 0.5f), Vector3.forward, 0.22f, 0.17f, 0.6f, dark);
                Cone(parent, new Vector3(0f, 0f, 1.1f), Vector3.forward, 0.14f, 0.14f, 0.55f, dark);
                Prism(parent, new Vector3(0f, 0f, 1.5f), Vector3.forward, 0.2f, 0.14f, panel);
                Cone(parent, new Vector3(0f, 0f, 1.62f), Vector3.forward, 0.12f, 0.08f, 0.06f, tip);
                Prism(parent, new Vector3(0f, 0f, -0.42f), Vector3.forward, 0.3f, 0.1f, tip); // breech glow
                if (mk2) // bracing ring halfway down the barrel
                    Cone(parent, new Vector3(0f, 0f, 0.95f), Vector3.forward, 0.2f, 0.2f, 0.06f,
                         FX.Standard(Color.black, accent * 1.8f, 0f, 0.5f));
                if (mk3) // capacitor collar: the Mk III cannon's bolt is lit all the way out
                    for (int i = 0; i < 2; i++)
                        Cone(parent, new Vector3(0f, 0f, 0.7f + i * 0.5f), Vector3.forward, 0.24f, 0.24f, 0.05f,
                             FX.Standard(Color.black, exotic * 2.2f, 0f, 0.5f));
                return body;
            }

            case BlockType.Shield:
            {
                // A projector: lit orb on a short mast, four emitter prongs at
                // the corners. The bubble itself is Ship's (one per hull).
                var body = Chamfer(parent, Vector3.zero, new Vector3(0.9f, 0.7f, 0.9f), block);
                Material glow = FX.Standard(Color.black, (mk3 ? exotic : accent) * 2.8f, 0f, 0.5f);
                Material orb  = FX.Standard(Color.Lerp(accent, Color.white, 0.5f),
                                            (mk3 ? exotic : accent) * 2.2f, 0.2f, 0.9f);
                Cone(parent, new Vector3(0f, 0.35f, 0f), Vector3.up, 0.14f, 0.1f, 0.12f, panel);
                Part(parent, MeshFactory.CreateSphereMesh(), new Vector3(0f, 0.5f, 0f),
                     Vector3.one * (mk2 ? 0.4f : 0.32f), orb);
                for (int sx = -1; sx <= 1; sx += 2)
                    for (int sz = -1; sz <= 1; sz += 2)
                        Cone(parent, new Vector3(sx * 0.36f, 0.35f, sz * 0.36f), Vector3.up,
                             0.07f, 0.02f, mk2 ? 0.34f : 0.26f, glow);
                if (mk2) // field ring around the mast
                    Cone(parent, new Vector3(0f, 0.36f, 0f), Vector3.up, 0.42f, 0.42f, 0.04f, glow);
                if (mk3) // second ring, crossed, in the exotic trim
                    Cone(parent, new Vector3(0f, 0.5f, 0f), Vector3.forward, 0.3f, 0.3f, 0.04f, glow);
                return body;
            }

            case BlockType.Reactor:
            {
                // A caged core like the Core itself, but run amber and ribbed
                // the other way, so a reactor bank never reads as a second heart.
                var body = Cube(parent, Vector3.zero, Vector3.one * 0.96f, block);
                Material cage = FX.Standard(new Color(0.12f, 0.11f, 0.1f), Color.black, 0.9f, 0.5f,
                                            FX.TexGrate, 2f);
                Cube(parent, new Vector3(0f, 0f,  0.33f), new Vector3(1.03f, 1.03f, 0.14f), cage);
                Cube(parent, new Vector3(0f, 0f, -0.33f), new Vector3(1.03f, 1.03f, 0.14f), cage);
                Cube(parent, new Vector3( 0.33f, 0f, 0f), new Vector3(0.14f, 1.03f, 1.03f), cage);
                Cube(parent, new Vector3(-0.33f, 0f, 0f), new Vector3(0.14f, 1.03f, 1.03f), cage);
                Material ring = FX.Standard(Color.black,
                    new Color(1f, 0.6f, 0.2f) * (mk3 ? 3f : mk2 ? 2.5f : 2f), 0f, 0.5f);
                Prism(parent, new Vector3(0f, -0.03f, 0f), Vector3.up, 0.55f, 0.06f, ring);
                if (mk2) Prism(parent, new Vector3(0f, 0f, -0.03f), Vector3.forward, 0.57f, 0.06f, ring);
                if (mk3) // exotic stabiliser vanes on the top and bottom faces
                {
                    Material vane = FX.Standard(Color.black, exotic * 1.8f, 0f, 0.5f);
                    Cube(parent, new Vector3(0f, 0.5f, 0f), new Vector3(0.7f, 0.06f, 0.12f), vane);
                    Cube(parent, new Vector3(0f, -0.5f, 0f), new Vector3(0.7f, 0.06f, 0.12f), vane);
                }
                return body;
            }

            case BlockType.Steering:
            {
                var body = Chamfer(parent, Vector3.zero, Vector3.one * 0.62f, block);
                Material jet = FX.Standard(new Color(0.09f, 0.09f, 0.11f), accent * 1.4f, 0.8f, 0.6f);
                float r0 = mk2 ? 0.2f : 0.17f, len = mk2 ? 0.34f : 0.3f;
                Cone(parent, new Vector3( 0.31f, 0f, 0f), Vector3.right, r0, 0.07f, len, jet);
                Cone(parent, new Vector3(-0.31f, 0f, 0f), Vector3.left,  r0, 0.07f, len, jet);
                Cone(parent, new Vector3(0f,  0.31f, 0f), Vector3.up,    r0, 0.07f, len, jet);
                Cone(parent, new Vector3(0f, -0.31f, 0f), Vector3.down,  r0, 0.07f, len, jet);
                // Bolted base flange and a lit sensor eye: the pod stops looking
                // like a loose part and starts looking mounted and aimed. Both
                // sit on the free +-Z faces, clear of the four nozzles.
                Cube(parent, new Vector3(0f, 0f, -0.33f), new Vector3(0.76f, 0.76f, 0.09f), panel);
                Cone(parent, new Vector3(0f, 0f, 0.28f), Vector3.forward, 0.11f, 0.14f, 0.11f, jet);
                if (mk2) // glowing gyro ring around the pod
                    Cone(parent, new Vector3(0f, 0f, -0.025f), Vector3.forward, 0.46f, 0.46f, 0.05f,
                         FX.Standard(Color.black, accent * 1.8f, 0f, 0.5f));
                if (mk3) // a second gimbal ring crossing the first: the flip gyro
                {
                    Material gyro = FX.Standard(Color.black, exotic * 2.2f, 0f, 0.5f);
                    Cone(parent, new Vector3(0f, 0f, 0f), Vector3.up, 0.5f, 0.5f, 0.05f, gyro);
                    Cone(parent, new Vector3(0f, 0f, 0f), Vector3.right, 0.44f, 0.44f, 0.05f, gyro);
                }
                return body;
            }

            case BlockType.Armor:
            {
                // Armor is the one block that fills its whole cell — that bulk
                // IS its silhouette next to the chamfered hull, so the detail
                // goes into the pads and the girdle, not the outline.
                var body = Cube(parent, Vector3.zero, Vector3.one, block);
                Material plate = mk2
                    ? FX.Standard(new Color(0.28f, 0.26f, 0.2f), accent * 0.35f, 0.9f, 0.6f, FX.TexArmor)
                    : FX.Standard(new Color(0.22f, 0.22f, 0.23f), Color.black, 0.85f, 0.45f, FX.TexArmor);
                float t = mk2 ? 0.14f : 0.1f;
                Cube(parent, new Vector3(0f, 0f,  0.5f), new Vector3(0.66f, 0.66f, t), plate);
                Cube(parent, new Vector3(0f, 0f, -0.5f), new Vector3(0.66f, 0.66f, t), plate);
                Cube(parent, new Vector3( 0.5f, 0f, 0f), new Vector3(t, 0.66f, 0.66f), plate);
                Cube(parent, new Vector3(-0.5f, 0f, 0f), new Vector3(t, 0.66f, 0.66f), plate);
                Cube(parent, new Vector3(0f,  0.5f, 0f), new Vector3(0.66f, t, 0.66f), plate);
                Cube(parent, new Vector3(0f, -0.5f, 0f), new Vector3(0.66f, t, 0.66f), plate);
                // Girdle strap showing in the gaps between the pads: hazard
                // stripes on Mk I, live accent trim from Mk II up, so the tier
                // reads from across a battle.
                Cube(parent, Vector3.zero, new Vector3(1.06f, 0.11f, 1.06f), mk2
                    ? FX.Standard(Color.black, (mk3 ? exotic : accent) * 1.5f, 0f, 0.5f)
                    : FX.Standard(new Color(0.3f, 0.26f, 0.12f), Color.black, 0.6f, 0.45f,
                                  FX.TexHazard, 2f));
                if (mk3) // reactive charges bolted to every corner
                {
                    Material charge = FX.Standard(new Color(0.3f, 0.12f, 0.06f), exotic * 1.6f, 0.4f, 0.6f);
                    for (int sx = -1; sx <= 1; sx += 2)
                        for (int sy = -1; sy <= 1; sy += 2)
                            Cube(parent, new Vector3(sx * 0.42f, sy * 0.42f, 0f),
                                 new Vector3(0.14f, 0.14f, 0.9f), charge);
                }
                return body;
            }

            case BlockType.Hull:
            {
                // The game's most common block, so its budget is one body plus
                // two thin greebles. The chamfer does the heavy lifting.
                // Shallower chamfer than the standalone bodies: four hull
                // blocks meeting on a Z edge leave a void down the middle, and
                // daylight through a one-block-thick wall is worse than a
                // deeper groove is better.
                var body = Chamfer(parent, Vector3.zero, Vector3.one * 0.98f, block, 0.08f);
                // Conduit run nested in the chamfer groove.
                Cube(parent, new Vector3(0.43f, 0.43f, 0f), new Vector3(0.13f, 0.13f, 0.94f), dark);
                if (mk2) // glowing alloy waistband
                    Cube(parent, Vector3.zero, new Vector3(1.0f, 0.07f, 1.0f),
                         FX.Standard(Color.black, mk3 ? exotic * 1.5f : accent * 1.2f, 0f, 0.5f));
                else     // recessed seam: a dark line that reads as a panel join
                    Cube(parent, Vector3.zero, new Vector3(1.0f, 0.05f, 1.0f),
                         FX.Standard(new Color(0.04f, 0.04f, 0.05f), Color.black, 0.3f, 0.25f));
                if (mk3) // lattice alloy: a second band, crossed
                    Cube(parent, Vector3.zero, new Vector3(0.07f, 1.0f, 1.0f),
                         FX.Standard(Color.black, exotic * 1.5f, 0f, 0.5f));
                return body;
            }

            default: // Core — one per ship and the heart of the story, so it can
                     // afford the most hardware: a caged reactor whose ribs wrap
                     // the cell just clear of the glowing faces, leaving lit
                     // windows between them.
            {
                var body = Cube(parent, Vector3.zero, Vector3.one * 0.98f, block);
                Material cage = FX.Standard(new Color(0.11f, 0.11f, 0.13f), Color.black, 0.9f, 0.5f,
                                            FX.TexGrate, 2f);
                Cube(parent, new Vector3(0f,  0.33f, 0f), new Vector3(1.04f, 0.15f, 1.04f), cage);
                Cube(parent, new Vector3(0f, -0.33f, 0f), new Vector3(1.04f, 0.15f, 1.04f), cage);
                Cube(parent, new Vector3( 0.33f, 0f, 0f), new Vector3(0.15f, 1.04f, 1.04f), cage);
                Cube(parent, new Vector3(-0.33f, 0f, 0f), new Vector3(0.15f, 1.04f, 1.04f), cage);
                // Containment ring; Mk II winds a second one across it.
                Material ring = FX.Standard(Color.black,
                    (mk3 ? exotic : accent) * (mk2 ? 2.6f : 2f), 0f, 0.5f);
                Prism(parent, new Vector3(0f, 0f, -0.03f), Vector3.forward, 0.56f, 0.06f, ring);
                if (mk2) Prism(parent, new Vector3(0f, -0.03f, 0f), Vector3.up, 0.58f, 0.06f, ring);
                return body;
            }
        }
    }

    static Renderer Part(Transform parent, Mesh mesh, Vector3 pos, Vector3 scale, Material mat)
    {
        var go = new GameObject("Part");
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localScale = scale;
        go.AddComponent<MeshFilter>().mesh = mesh;
        var r = go.AddComponent<MeshRenderer>();
        r.material = mat;
        return r;
    }

    static Renderer Cube(Transform parent, Vector3 pos, Vector3 scale, Material mat)
        => Part(parent, MeshFactory.CubeMesh(), pos, scale, mat);

    // Cube with its four Z-parallel edges cut back — same one part and one
    // shared mesh as Cube, but bevelled. Each distinct chamfer width is one
    // more cached mesh, so keep the set small.
    static Renderer Chamfer(Transform parent, Vector3 pos, Vector3 scale, Material mat,
                            float chamfer = 0.14f)
        => Part(parent, MeshFactory.ChamferMesh(chamfer), pos, scale, mat);

    static Renderer Cone(Transform parent, Vector3 pos, Vector3 dir,
                         float r0, float r1, float length, Material mat,
                         int segs = 16, bool smooth = true, float roll = 0f)
    {
        var go = new GameObject("Part");
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localRotation = Quaternion.LookRotation(dir) *
                                     Quaternion.AngleAxis(roll, Vector3.forward);
        go.AddComponent<MeshFilter>().mesh = MeshFactory.CreateCone(r0, r1, length, segs, smooth);
        var r = go.AddComponent<MeshRenderer>();
        r.material = mat;
        return r;
    }

    // Flat-shaded octagonal drum, rolled so its flats face the cell's axes and
    // its corners are cut: the machined-collar shape that reads at a glance.
    // r is the corner radius, so it never exceeds r*cos(22.5 deg) on any axis.
    static Renderer Prism(Transform parent, Vector3 pos, Vector3 dir,
                          float r, float length, Material mat)
        => Cone(parent, pos, dir, r, r, length, mat, 8, false, 22.5f);
}
