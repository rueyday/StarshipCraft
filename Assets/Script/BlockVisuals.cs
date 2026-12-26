using System.Collections.Generic;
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
// vertices are a budget: a 40-block ship pays for each of them forty times
// over. Parts are cheaper than they look: everything but the body is merged per
// material and cached (Attach), so a block is a body plus two to five draws. The
// chamfered bodies are the cheapest win in here: same single part as a cube,
// but the cut edges catch a highlight and leave V-grooves between neighbours
// so a wall of blocks reads as panelled plating.
public static class BlockVisuals
{
    // The first part drawn is the body, centred on the cell.
    static void Draw(BlockDef def, Faction f, int look)
    {
        if (!def.Plain && Shapes.Fits(def.type)) { DrawShaped(def, f, look); return; }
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
        Material bare  = FX.Standard(new Color(0.46f, 0.47f, 0.5f), Color.black, 0.9f, 0.62f,
                                     FX.TexBrushed, 2f);
        Material lamp  = FX.Standard(Color.black, (mk3 ? exotic : accent) * 2f, 0f, 0.5f);

        switch (def.type)
        {
            case BlockType.Thruster:
            {
                Chamfer(Vector3.zero, new Vector3(0.95f, 0.95f, 0.8f), block);
                float bell = mk2 ? 0.52f : 0.44f;
                // Machined mount collar where the bell bolts on. One flat-shaded
                // prism buys the assembled-hardware read that a stack of rings
                // would cost five parts for.
                Prism(new Vector3(0f, 0f, -0.42f), Vector3.forward, 0.55f, 0.16f, panel);
                float mouth = mk2 ? -0.95f : -0.9f, deep = mk2 ? -0.74f : -0.7f;
                Color ring = mk3 ? new Color(0.78f, 0.45f, 1f) * 3.2f
                           : mk2 ? new Color(0.4f, 0.75f, 1f) * 2.6f
                                 : new Color(1f, 0.5f, 0.1f) * 2.2f;
                Material fire = FX.Standard(Color.black, ring, 0f, 0.5f);
                // A hollow bell: the fire sits down inside it behind the
                // injector vanes, and the wall in front of it is dark.
                Part(MeshFactory.CreateBell(0.2f, bell, -0.4f - mouth), new Vector3(0f, 0f, -0.4f), Vector3.one, dark, Quaternion.LookRotation(Vector3.back));
                float throat = Mathf.Lerp(0.2f, bell, (-0.4f - deep) / (-0.4f - mouth)) * 0.93f;
                Cone(new Vector3(0f, 0f, deep), Vector3.back, throat, throat, 0.012f, fire);
                Cone(new Vector3(0f, 0f, deep - 0.01f), Vector3.back, 0.1f, 0.02f, 0.13f, bare, 8);
                for (int k = 0; k < 3; k++)
                    Strut(new Vector3(0f, 0f, deep - 0.03f) + Spin(k * 60f) * throat, new Vector3(0f, 0f, deep - 0.03f) - Spin(k * 60f) * throat, 0.035f, 0.03f, dark);
                Part(MeshFactory.CreateBell(bell * 1.02f, bell * 1.02f, 0.05f), new Vector3(0f, 0f, mouth + 0.035f), Vector3.one, bare, Quaternion.LookRotation(Vector3.back)); // rolled lip, past the bell's own edge
                for (int k = 0; k < 8; k++) // stiffeners down the outside
                    Strut(Spin(k * 45f + 22.5f) * 0.23f + Vector3.back * 0.45f, Spin(k * 45f + 22.5f) * (bell + 0.005f) + Vector3.forward * (mouth + 0.05f), 0.035f, 0.035f, panel);
                // Propellant lines in the body's cut corners, bending in to the collar.
                for (int k = 0; k < 4; k++)
                {
                    Vector3 o = Spin(45f + k * 90f);
                    Material pipe = k % 2 == 0 ? bare : dark;
                    Pipe(o * 0.575f + Vector3.forward * 0.34f, o * 0.575f + Vector3.back * 0.3f, 0.04f, pipe);
                    Pipe(o * 0.575f + Vector3.back * 0.3f, o * 0.4f + Vector3.back * 0.5f, 0.04f, pipe);
                    Cube(o * 0.57f + Vector3.forward * 0.1f, new Vector3(0.11f, 0.11f, 0.06f), panel);
                }
                for (int side = -1; side <= 1; side += 2) // access hatch and status lamp each flank
                {
                    Cube(new Vector3(side * 0.47f, 0f, 0.12f), new Vector3(0.05f, 0.36f, 0.3f), panel);
                    Cube(new Vector3(side * 0.497f, 0.1f, 0.12f), new Vector3(0.012f, 0.03f, 0.2f), lamp);
                    Studs(new Vector3(side * 0.495f, 0f, 0.12f), Vector3.up * 0.14f, Vector3.forward * 0.11f, bare);
                }
                for (int k = -1; k <= 1; k++) // cooling slats under the belly
                    Cube(new Vector3(0f, -0.47f, k * 0.17f - 0.02f), new Vector3(0.56f, 0.06f, 0.07f), dark);
                if (!mk3) // radiator spine — tells you which way the engine faces
                          // even with the bell pointed away. The Mk III coil cage
                          // occupies the same space, so it takes over the read.
                    Cube(new Vector3(0f, 0.44f, -0.04f), new Vector3(0.68f, 0.12f, 0.62f),
                         FX.Standard(new Color(0.13f, 0.13f, 0.15f), new Color(1f, 0.4f, 0.1f) * 0.5f,
                                     0.7f, 0.5f, FX.TexVent, 2f));
                if (!mk3)
                    for (int k = -2; k <= 2; k++) // its fins
                        Cube(new Vector3(k * 0.13f, 0.495f, -0.04f), new Vector3(0.03f, 0.05f, 0.58f), dark); // proud of the plate: level with it, they flicker
                if (mk2)
                {
                    Cube(new Vector3(0.5f, 0f, -0.1f), new Vector3(0.1f, 0.5f, 0.75f), dark);
                    Cube(new Vector3(-0.5f, 0f, -0.1f), new Vector3(0.1f, 0.5f, 0.75f), dark);
                }
                if (mk3) // blink coils: a vaned drive cage around the bell
                {
                    Material coil = FX.Standard(Color.black, exotic * 2.4f, 0f, 0.5f);
                    Cube(new Vector3(0f, 0.5f, -0.1f), new Vector3(0.5f, 0.1f, 0.75f), dark);
                    Cube(new Vector3(0f, -0.5f, -0.1f), new Vector3(0.5f, 0.1f, 0.75f), dark);
                    Cone(new Vector3(0f, 0f, -0.25f), Vector3.back, 0.6f, 0.6f, 0.05f, coil);
                    Cone(new Vector3(0f, 0f, 0.42f), Vector3.back, 0.5f, 0.5f, 0.05f, coil);
                }
                break;
            }

            case BlockType.Gun:
            {
                Chamfer(Vector3.zero, new Vector3(0.8f, 0.8f, 0.9f), block);
                Cube(new Vector3(0f, 0.32f, 0.1f), new Vector3(0.5f, 0.3f, 0.6f), dark);
                for (int k = 0; k < 4; k++) // cooling ribs over the breech
                    Cube(new Vector3(0f, 0.465f, -0.1f + k * 0.13f), new Vector3(0.44f, 0.04f, 0.05f), bare);
                for (int side = -1; side <= 1; side += 2)
                {
                    Cube(new Vector3(side * 0.4f, 0.06f, 0.06f), new Vector3(0.05f, 0.34f, 0.5f), panel);        // cheek plate
                    Studs(new Vector3(side * 0.427f, 0.06f, 0.06f), Vector3.up * 0.13f, Vector3.forward * 0.2f, bare);
                    Cube(new Vector3(side * 0.43f, 0.06f, 0.06f), new Vector3(0.012f, 0.03f, 0.26f), lamp);
                    Pipe(new Vector3(side * 0.29f, -0.29f, -0.4f), new Vector3(side * 0.24f, -0.24f, 0.52f), 0.045f, bare); // recoil rods
                }
                Cube(new Vector3(0f, -0.41f, -0.05f), new Vector3(0.3f, 0.08f, 0.62f), panel);                 // mounting rail
                Cube(new Vector3(0f, 0f, -0.46f), new Vector3(0.46f, 0.46f, 0.06f), panel);                    // breech plate
                Studs(new Vector3(0f, 0f, -0.49f), Vector3.up * 0.18f, Vector3.right * 0.18f, bare);
                // Octagonal barrel shroud: hides the barrel root and keeps the
                // gun reading as machined hardware even seen head-on.
                // Kept short on the Mk II so it clears the first Mk III
                // capacitor ring at z 0.55 instead of swallowing it.
                Prism(new Vector3(0f, 0f, 0.36f), Vector3.forward,
                      mk2 ? 0.34f : 0.27f, mk2 ? 0.18f : 0.3f, panel);
                Material tip = FX.Standard(Color.black, accent * 2.5f, 0f, 0.5f);
                if (mk2)
                {
                    Cube(new Vector3(0f, 0.55f, -0.1f), new Vector3(0.08f, 0.35f, 0.5f), dark);
                    Cone(new Vector3(0f, 0.62f, 0.08f), Vector3.forward, 0.07f, 0.085f, 0.16f, bare, 10); // sight
                    Cone(new Vector3(0f, 0.62f, 0.235f), Vector3.forward, 0.065f, 0.065f, 0.012f, tip, 10);
                    for (int side = -1; side <= 1; side += 2)
                    {
                        float x = side * 0.16f;
                        Cone(new Vector3(x, 0f, 0.45f), Vector3.forward, 0.13f, 0.1f, 0.45f, dark);
                        Cone(new Vector3(x, 0f, 0.9f), Vector3.forward, 0.07f, 0.07f, 0.58f, dark);
                        Cone(new Vector3(x, 0f, 1.48f), Vector3.forward, 0.08f, 0.04f, 0.08f, tip);
                        for (int k = 0; k < 3; k++) // heat-sink discs
                            Cone(new Vector3(x, 0f, 0.62f + k * 0.09f), Vector3.forward, 0.145f, 0.145f, 0.03f, bare, 10);
                        Prism(new Vector3(x, 0f, 1.34f), Vector3.forward, 0.1f, 0.1f, bare);
                    }
                    if (mk3) // capacitor rings that hold the charged shot
                    {
                        Material coil = FX.Standard(Color.black, exotic * 2.2f, 0f, 0.5f);
                        for (int i = 0; i < 3; i++)
                            Cone(new Vector3(0f, 0f, 0.55f + i * 0.34f), Vector3.forward,
                                 0.27f, 0.27f, 0.05f, coil);
                    }
                }
                else
                {
                    // Ammo feed along the flank, and a brake on the single
                    // barrel — the Mk II spends those parts on its second barrel.
                    Cube(new Vector3(0.42f, -0.18f, -0.12f), new Vector3(0.13f, 0.13f, 0.66f), dark);
                    Cone(new Vector3(0f, 0f, 0.45f), Vector3.forward, 0.16f, 0.13f, 0.45f, dark);
                    Cone(new Vector3(0f, 0f, 0.9f), Vector3.forward, 0.08f, 0.08f, 0.5f, dark);
                    Prism(new Vector3(0f, 0f, 1.24f), Vector3.forward, 0.13f, 0.1f, panel);
                    for (int k = 0; k < 4; k++) // perforated jacket
                        Cone(new Vector3(0f, 0f, 0.7f + k * 0.1f), Vector3.forward, 0.165f, 0.165f, 0.04f, bare, 10);
                    for (int k = 0; k < 5; k++) // rounds showing in the feed
                        Cube(new Vector3(0.475f, -0.18f, -0.36f + k * 0.12f), new Vector3(0.04f, 0.09f, 0.05f), bare);
                    Cone(new Vector3(0f, 0f, 1.4f), Vector3.forward, 0.09f, 0.05f, 0.08f, tip);
                }
                break;
            }

            case BlockType.Cannon:
            {
                // One fat barrel on a squat receiver: everything about it says
                // slow and heavy next to the gun's twin needles. Recoil
                // cylinders ride the flanks; the breech glows between shots.
                Chamfer(Vector3.zero, new Vector3(0.92f, 0.86f, 0.9f), block);
                Material tip = FX.Standard(Color.black, (mk3 ? exotic : accent) * 2.6f, 0f, 0.5f);
                Cube(new Vector3(0.46f, -0.1f, -0.05f), new Vector3(0.12f, 0.3f, 0.7f), dark);
                Cube(new Vector3(-0.46f, -0.1f, -0.05f), new Vector3(0.12f, 0.3f, 0.7f), dark);
                Prism(new Vector3(0f, 0f, 0.4f), Vector3.forward, 0.38f, 0.2f, panel);
                for (int side = -1; side <= 1; side += 2) // recoil cylinders, polished rod in a dark sleeve
                {
                    Pipe(new Vector3(side * 0.33f, 0.26f, -0.3f), new Vector3(side * 0.33f, 0.26f, 0.5f), 0.08f, dark, 10);
                    Pipe(new Vector3(side * 0.33f, 0.26f, 0.5f), new Vector3(side * 0.2f, 0.12f, 0.98f), 0.04f, bare);
                    Studs(new Vector3(side * 0.52f, -0.1f, -0.05f), Vector3.up * 0.1f, Vector3.forward * 0.28f, bare);
                    Cube(new Vector3(side * 0.525f, -0.1f, -0.05f), new Vector3(0.014f, 0.04f, 0.4f), lamp);
                }
                Cube(new Vector3(0f, 0.42f, -0.08f), new Vector3(0.42f, 0.1f, 0.5f), panel); // loading hatch
                Studs(new Vector3(0f, 0.475f, -0.08f), Vector3.right * 0.16f, Vector3.forward * 0.2f, bare);
                Pipe(new Vector3(-0.14f, 0.49f, -0.08f), new Vector3(0.14f, 0.49f, -0.08f), 0.025f, bare, 6);
                for (int k = 0; k < 4; k++) // barrel hoops
                    Cone(new Vector3(0f, 0f, 0.62f + k * 0.13f), Vector3.forward, 0.235f - k * 0.013f, 0.235f - k * 0.013f, 0.045f, bare, 12);
                for (int k = 0; k < 4; k++) // brake ports
                    Cube(Spin(k * 90f) * 0.185f + Vector3.forward * 1.57f, new Vector3(0.07f, 0.07f, 0.07f), dark);
                for (int k = 0; k < 6; k++) // breech bolts round the glow
                    Cube(Spin(k * 60f) * 0.36f + Vector3.back * 0.46f, new Vector3(0.07f, 0.07f, 0.06f), bare);
                Cone(new Vector3(0f, 0f, 0.5f), Vector3.forward, 0.22f, 0.17f, 0.6f, dark);
                Cone(new Vector3(0f, 0f, 1.1f), Vector3.forward, 0.14f, 0.14f, 0.55f, dark);
                Prism(new Vector3(0f, 0f, 1.5f), Vector3.forward, 0.2f, 0.14f, panel);
                Cone(new Vector3(0f, 0f, 1.62f), Vector3.forward, 0.12f, 0.08f, 0.06f, tip);
                Prism(new Vector3(0f, 0f, -0.42f), Vector3.forward, 0.3f, 0.1f, tip); // breech glow
                if (mk2) // bracing ring halfway down the barrel
                    Cone(new Vector3(0f, 0f, 0.95f), Vector3.forward, 0.2f, 0.2f, 0.06f,
                         FX.Standard(Color.black, accent * 1.8f, 0f, 0.5f));
                if (mk3) // capacitor collar: the Mk III cannon's bolt is lit all the way out
                    for (int i = 0; i < 2; i++)
                        Cone(new Vector3(0f, 0f, 0.7f + i * 0.5f), Vector3.forward, 0.24f, 0.24f, 0.05f,
                             FX.Standard(Color.black, exotic * 2.2f, 0f, 0.5f));
                break;
            }

            case BlockType.Missile:
            {
                // A box of tubes with the noses showing: two, three, then four.
                Chamfer(Vector3.zero, new Vector3(0.94f, 0.72f, 0.98f), block);
                Cube(new Vector3(0f, 0f, 0.46f), new Vector3(0.84f, 0.6f, 0.08f), dark);
                Cube(new Vector3(0f, 0.38f, -0.1f), new Vector3(0.5f, 0.08f, 0.6f), panel);
                Studs(new Vector3(0f, 0.425f, -0.1f), Vector3.right * 0.2f, Vector3.forward * 0.25f, bare);
                for (int side = -1; side <= 1; side += 2)
                {
                    for (int k = 0; k < 4; k++) // pressed ribs along the pod
                        Cube(new Vector3(side * 0.475f, 0f, -0.36f + k * 0.21f), new Vector3(0.04f, 0.46f, 0.06f), dark);
                    Pipe(new Vector3(side * 0.42f, -0.32f, -0.46f), new Vector3(side * 0.42f, -0.32f, 0.42f), 0.035f, bare, 6);
                    Cube(new Vector3(side * 0.3f, 0.425f, -0.1f), new Vector3(0.03f, 0.05f, 0.7f), bare);            // hoist rails
                    Cone(new Vector3(side * 0.22f, 0f, -0.47f), Vector3.back, 0.15f, 0.17f, 0.05f, dark, 12);        // back-blast vents
                    Cube(new Vector3(side * 0.22f, 0f, -0.515f), new Vector3(0.24f, 0.03f, 0.02f), panel);
                }
                Material nose = FX.Standard(new Color(0.85f, 0.85f, 0.9f), new Color(0.06f, 0.06f, 0.06f), 0.3f, 0.7f);
                Material band = FX.Standard(Color.black, (mk3 ? exotic : new Color(1f, 0.3f, 0.12f)) * 2.4f, 0f, 0.5f);
                int tubes = mk3 ? 4 : mk2 ? 3 : 2;
                for (int i = 0; i < tubes; i++)
                {
                    float x = tubes == 4 ? (i % 2 - 0.5f) * 0.42f : (i - (tubes - 1) * 0.5f) * 0.28f;
                    float y = tubes == 4 ? (i / 2 - 0.5f) * 0.3f : 0f;
                    float r = tubes == 2 ? 0.13f : 0.115f;
                    Cone(new Vector3(x, y, 0.46f), Vector3.forward, r, r, 0.1f, band);
                    Part(MeshFactory.CreateBell(r * 1.12f, r * 1.12f, 0.09f), new Vector3(x, y, 0.48f), Vector3.one, bare, Quaternion.identity); // tube rim
                    Cone(new Vector3(x, y, 0.54f), Vector3.forward, r * 0.8f, r * 0.55f, 0.12f, nose);
                    Cone(new Vector3(x, y, 0.66f), Vector3.forward, r * 0.55f, 0.01f, 0.1f, nose);
                }
                break;
            }

            case BlockType.Laser:
            case BlockType.Web:
            case BlockType.Tether:
            case BlockType.Pulse:
                DrawGear((Gear.Kind)(def.type - BlockType.Laser), def.mk, block, dark, panel, bare);
                break;

            case BlockType.Heat:
            {
                // A flower of gold mirrors folded round a lamp: more petals, and
                // a second row of them, with each mark.
                Chamfer(new Vector3(0f, -0.16f, 0f), new Vector3(0.88f, 0.5f, 0.88f), dark);
                for (int k = 0; k < 4; k++)
                {
                    Vector3 o = Quaternion.Euler(0f, k * 90f, 0f) * Vector3.forward, across = Vector3.Cross(Vector3.up, o);
                    Cube(o * 0.445f + Vector3.down * 0.16f, Abs(across * 0.52f + Vector3.up * 0.26f + o * 0.04f), panel);
                    Studs(o * 0.468f + Vector3.down * 0.16f, across * 0.2f, Vector3.up * 0.08f, bare);
                    Vector3 c = Quaternion.Euler(0f, 45f + k * 90f, 0f) * Vector3.forward * 0.5f;
                    Pipe(c + Vector3.down * 0.38f, c * 0.62f + Vector3.up * 0.16f, 0.03f, bare, 6); // struts under the leaves
                }
                Cone(new Vector3(0f, 0.09f, 0f), Vector3.up, 0.3f, 0.2f, 0.12f, bare, 12);
                Material lit = FX.Standard(Color.black, (mk3 ? exotic : new Color(1f, 0.62f, 0.2f)) * 2.4f, 0f, 0.5f);
                Part(MeshFactory.CreateSphereMesh(), new Vector3(0f, 0.27f, 0f), Vector3.one * 0.13f, lit);
                int leaves = mk2 ? 8 : 6;
                for (int row = 0; row < (mk3 ? 2 : 1); row++)
                    for (int k = 0; k < leaves; k++)
                    {
                        Quaternion turn = Quaternion.Euler(0f, (k + row * 0.5f) * 360f / leaves, 0f), open = turn * Quaternion.Euler(row == 0 ? -24f : -52f, 0f, 0f);
                        float far = row == 0 ? 0.33f : 0.25f, wide = 2f * Mathf.PI * far / leaves * 0.86f;
                        Part(MeshFactory.ChamferMesh(), turn * new Vector3(0f, row == 0 ? 0.24f : 0.34f, far), new Vector3(wide, 0.035f, row == 0 ? 0.36f : 0.26f), block, open);
                        if (row == 0) Part(MeshFactory.CubeMesh(), turn * new Vector3(0f, 0.222f, far), new Vector3(0.03f, 0.03f, 0.34f), bare, open); // rib
                    }
                break;
            }

            case BlockType.Turret: DrawMount(mk2, mk3, block, dark, panel, bare, lamp); break; // its guns turn: DrawHead

            case BlockType.Landing: DrawHousing(mk2, mk3, block, dark, panel, bare, lamp); break; // its legs fold: DrawLeg

            case BlockType.Hangar:
            {
                // A bay with its lights on, open toward +Z: approach lamps round
                // the mouth, and a fighter's nose just inside.
                Chamfer(Vector3.zero, new Vector3(0.94f, 0.94f, 0.4f), block);
                Material glow = FX.Standard(Color.black, (mk3 ? exotic : new Color(0.55f, 0.8f, 1f)) * 2.2f, 0f, 0.5f);
                Material warn = FX.Standard(new Color(0.42f, 0.34f, 0.12f), Color.black, 0.5f, 0.45f, FX.TexHazard, 2f);
                for (int side = -1; side <= 1; side += 2)
                {
                    Cube(new Vector3(side * 0.44f, 0f, 0.02f), new Vector3(0.12f, 1f, 0.96f), panel);
                    Cube(new Vector3(0f, side * 0.44f, 0.02f), new Vector3(0.98f, 0.12f, 0.96f), panel);
                    Cube(new Vector3(side * 0.44f, 0f, 0.49f), new Vector3(0.13f, 1.01f, 0.05f), warn);
                    Cube(new Vector3(0f, side * 0.44f, 0.49f), new Vector3(0.8f, 0.13f, 0.05f), warn);
                    Cube(new Vector3(side * 0.36f, 0f, 0.3f), new Vector3(0.03f, 0.05f, 0.36f), glow);
                    for (int k = 0; k < 4; k++) Cube(new Vector3(side * 0.12f, -0.375f, 0.2f + k * 0.09f), new Vector3(0.05f, 0.012f, 0.05f), glow); // the way in
                    Cube(new Vector3(side * 0.505f, 0f, -0.1f), new Vector3(0.03f, 0.5f, 0.5f), dark); // blast doors, slid back
                    Studs(new Vector3(side * 0.522f, 0f, -0.1f), Vector3.up * 0.2f, Vector3.forward * 0.2f, bare);
                }
                Cube(new Vector3(0f, 0f, 0.215f), new Vector3(0.78f, 0.78f, 0.02f), dark);
                Cube(new Vector3(0f, 0.33f, 0.3f), new Vector3(0.6f, 0.03f, 0.1f), glow);
                Cone(new Vector3(0f, -0.08f, 0.22f), Vector3.forward, 0.12f, 0.02f, 0.24f, bare, 8); // her nose, her wings
                Cube(new Vector3(0f, -0.1f, 0.26f), new Vector3(0.52f, 0.03f, 0.1f), bare);
                Cube(new Vector3(0f, 0f, -0.47f), new Vector3(0.7f, 0.7f, 0.06f), dark);
                for (int k = 0; k < def.mk; k++) Cube(new Vector3((k - (def.mk - 1) * 0.5f) * 0.18f, 0.508f, 0.2f), new Vector3(0.08f, 0.012f, 0.3f), glow); // marks, by count
                if (mk2) Cube(new Vector3(0f, 0.5f, -0.2f), new Vector3(0.6f, 0.07f, 0.4f), dark);
                break;
            }

            case BlockType.Drive:
            {
                // A capital engine: a bell as long as its housing, hooped and
                // braced, with a furnace in it.
                Chamfer(Vector3.zero, new Vector3(0.98f, 0.98f, 0.86f), block, 0.08f);
                Color burn = mk3 ? new Color(0.75f, 0.5f, 1f) : mk2 ? new Color(0.45f, 0.75f, 1f) : new Color(1f, 0.55f, 0.18f);
                Material fire = FX.Standard(Color.black, burn * 3.2f, 0f, 0.5f), coil = FX.Standard(Color.black, burn * 1.8f, 0f, 0.5f);
                Prism(new Vector3(0f, 0f, -0.38f), Vector3.back, 0.53f, 0.14f, panel);
                Part(MeshFactory.CreateBell(0.3f, 0.5f, 1.05f), new Vector3(0f, 0f, -0.45f), Vector3.one, dark, Quaternion.LookRotation(Vector3.back));
                Cone(new Vector3(0f, 0f, -0.92f), Vector3.back, 0.4f, 0.4f, 0.012f, fire);
                Cone(new Vector3(0f, 0f, -0.93f), Vector3.back, 0.16f, 0.03f, 0.3f, fire, 10);
                for (int k = 0; k < 3; k++) // hoops
                    Part(MeshFactory.CreateBell(0.4f + k * 0.055f, 0.41f + k * 0.055f, 0.06f), new Vector3(0f, 0f, -0.72f - k * 0.3f), Vector3.one, k == 2 ? bare : panel, Quaternion.LookRotation(Vector3.back));
                for (int k = 0; k < 8; k++)
                    Strut(Spin(k * 45f + 22.5f) * 0.35f + Vector3.back * 0.48f, Spin(k * 45f + 22.5f) * 0.51f + Vector3.back * 1.42f, 0.05f, 0.05f, k % 2 == 0 ? panel : bare);
                for (int k = 0; k < 4; k++) // pumps in the corners, feeding back into the bell
                {
                    Vector3 o = Spin(45f + k * 90f);
                    Pipe(o * 0.6f + Vector3.forward * 0.3f, o * 0.6f + Vector3.back * 0.34f, 0.08f, bare, 10);
                    Pipe(o * 0.6f + Vector3.back * 0.34f, o * 0.38f + Vector3.back * 0.66f, 0.05f, dark);
                    Vector3 f0 = Spin(k * 90f);
                    Cube(f0 * 0.49f, Abs(f0 * 0.05f + Spin(k * 90f + 90f) * 0.4f + Vector3.forward * 0.5f), dark);
                    for (int q = -1; q <= 1; q++) Cube(f0 * 0.515f + Vector3.forward * q * 0.15f, Abs(f0 * 0.02f + Spin(k * 90f + 90f) * 0.34f + Vector3.forward * 0.05f), coil);
                }
                Cube(new Vector3(0f, 0f, 0.44f), new Vector3(0.7f, 0.7f, 0.06f), panel);
                if (mk2) Part(MeshFactory.CreateBell(0.53f, 0.53f, 0.05f), new Vector3(0f, 0f, -0.55f), Vector3.one, coil, Quaternion.LookRotation(Vector3.back));
                if (mk3) Part(MeshFactory.CreateBell(0.54f, 0.54f, 0.05f), new Vector3(0f, 0f, -1.42f), Vector3.one, coil, Quaternion.LookRotation(Vector3.back));
                break;
            }

            case BlockType.Shield:
            {
                // A projector: lit orb on a short mast, four emitter prongs at
                // the corners. The bubble itself is Ship's (one per hull).
                Chamfer(Vector3.zero, new Vector3(0.9f, 0.7f, 0.9f), block);
                Material glow = FX.Standard(Color.black, (mk3 ? exotic : accent) * 2.8f, 0f, 0.5f);
                Material orb  = FX.Standard(accent * 0.3f, (mk3 ? exotic : accent) * 0.75f, 0.2f, 0.9f);
                Cone(new Vector3(0f, 0.35f, 0f), Vector3.up, 0.14f, 0.1f, 0.12f, panel);
                Part(MeshFactory.CreateSphereMesh(), new Vector3(0f, 0.5f, 0f),
                     Vector3.one * (mk2 ? 0.4f : 0.32f), orb);
                for (int sx = -1; sx <= 1; sx += 2)
                    for (int sz = -1; sz <= 1; sz += 2)
                        Cone(new Vector3(sx * 0.36f, 0.35f, sz * 0.36f), Vector3.up,
                             0.07f, 0.02f, mk2 ? 0.34f : 0.26f, glow);
                for (int k = 0; k < 3; k++) // windings on the mast
                    Cone(new Vector3(0f, 0.35f + k * 0.035f, 0f), Vector3.up, 0.17f - k * 0.015f, 0.17f - k * 0.015f, 0.018f, bare, 12);
                for (int k = 0; k < 4; k++)
                {
                    Vector3 o = Quaternion.Euler(0f, k * 90f, 0f) * Vector3.forward, across = Vector3.Cross(Vector3.up, o);
                    Cube(o * 0.455f, Abs(across * 0.5f + Vector3.up * 0.34f + o * 0.04f), panel);        // capacitor bank doors
                    Studs(o * 0.478f, across * 0.2f, Vector3.up * 0.12f, bare);
                    Cube(o * 0.48f, Abs(across * 0.26f + Vector3.up * 0.03f + o * 0.012f), lamp);
                    Vector3 c = Quaternion.Euler(0f, 45f + k * 90f, 0f) * Vector3.forward * 0.51f;
                    Pipe(c + Vector3.up * 0.32f, new Vector3(c.x * 0.3f, 0.4f, c.z * 0.3f), 0.022f, dark, 6);   // feed to the orb
                    Cone(c + Vector3.up * 0.33f, Vector3.up, 0.1f, 0.08f, 0.05f, bare, 8);                     // prong sockets
                }
                if (mk2) // field ring around the mast
                    Cone(new Vector3(0f, 0.36f, 0f), Vector3.up, 0.42f, 0.42f, 0.04f, glow);
                if (mk3) // second ring, crossed, in the exotic trim
                    Cone(new Vector3(0f, 0.5f, 0f), Vector3.forward, 0.3f, 0.3f, 0.04f, glow);
                break;
            }

            case BlockType.Reactor:
            {
                // A caged core like the Core itself, but run amber and ribbed
                // the other way, so a reactor bank never reads as a second heart.
                Cube(Vector3.zero, Vector3.one * 0.96f, block);
                Material cage = FX.Standard(new Color(0.12f, 0.11f, 0.1f), Color.black, 0.9f, 0.5f,
                                            FX.TexGrate, 2f);
                Cube(new Vector3(0f, 0f,  0.33f), new Vector3(1.03f, 1.03f, 0.14f), cage);
                Cube(new Vector3(0f, 0f, -0.33f), new Vector3(1.03f, 1.03f, 0.14f), cage);
                Cube(new Vector3( 0.33f, 0f, 0f), new Vector3(0.14f, 1.03f, 1.03f), cage);
                Cube(new Vector3(-0.33f, 0f, 0f), new Vector3(0.14f, 1.03f, 1.03f), cage);
                Material ring = FX.Standard(Color.black,
                    new Color(1f, 0.6f, 0.2f) * (mk3 ? 3f : mk2 ? 2.5f : 2f), 0f, 0.5f);
                Prism(new Vector3(0f, -0.03f, 0f), Vector3.up, 0.55f, 0.06f, ring);
                if (mk2) Prism(new Vector3(0f, 0f, -0.03f), Vector3.forward, 0.57f, 0.06f, ring);
                for (int sx = -1; sx <= 1; sx += 2)
                    for (int sz = -1; sz <= 1; sz += 2)
                    {
                        // Coolant risers up the four corners, clamped twice.
                        Pipe(new Vector3(sx * 0.47f, -0.46f, sz * 0.47f), new Vector3(sx * 0.47f, 0.46f, sz * 0.47f), 0.05f, bare);
                        Cube(new Vector3(sx * 0.46f, 0.26f, sz * 0.46f), new Vector3(0.14f, 0.06f, 0.14f), dark);
                        Cube(new Vector3(sx * 0.46f, -0.26f, sz * 0.46f), new Vector3(0.14f, 0.06f, 0.14f), dark);
                    }
                Cone(new Vector3(0f, 0.48f, 0f), Vector3.up, 0.2f, 0.16f, 0.05f, panel, 12);   // fuel port
                Cone(new Vector3(0f, 0.525f, 0f), Vector3.up, 0.09f, 0.09f, 0.012f, ring, 12);
                for (int k = 0; k < 6; k++)
                    Cube(Quaternion.Euler(0f, k * 60f, 0f) * Vector3.forward * 0.17f + Vector3.up * 0.525f, Vector3.one * 0.035f, bare);
                if (mk3) // exotic stabiliser vanes on the top and bottom faces
                {
                    Material vane = FX.Standard(Color.black, exotic * 1.8f, 0f, 0.5f);
                    Cube(new Vector3(0f, 0.5f, 0f), new Vector3(0.7f, 0.06f, 0.12f), vane);
                    Cube(new Vector3(0f, -0.5f, 0f), new Vector3(0.7f, 0.06f, 0.12f), vane);
                }
                break;
            }

            case BlockType.Steering:
            {
                Chamfer(Vector3.zero, Vector3.one * 0.62f, block);
                Material jet = FX.Standard(new Color(0.09f, 0.09f, 0.11f), accent * 1.4f, 0.8f, 0.6f);
                float r0 = mk2 ? 0.2f : 0.17f, len = mk2 ? 0.34f : 0.3f;
                Cone(new Vector3( 0.31f, 0f, 0f), Vector3.right, r0, 0.07f, len, jet);
                Cone(new Vector3(-0.31f, 0f, 0f), Vector3.left,  r0, 0.07f, len, jet);
                Cone(new Vector3(0f,  0.31f, 0f), Vector3.up,    r0, 0.07f, len, jet);
                Cone(new Vector3(0f, -0.31f, 0f), Vector3.down,  r0, 0.07f, len, jet);
                // Bolted base flange and a lit sensor eye: the pod stops looking
                // like a loose part and starts looking mounted and aimed. Both
                // sit on the free +-Z faces, clear of the four nozzles.
                Cube(new Vector3(0f, 0f, -0.33f), new Vector3(0.76f, 0.76f, 0.09f), panel);
                Cone(new Vector3(0f, 0f, 0.28f), Vector3.forward, 0.11f, 0.14f, 0.11f, jet);
                Studs(new Vector3(0f, 0f, -0.29f), Vector3.up * 0.33f, Vector3.right * 0.33f, bare, 0.055f);
                for (int k = 0; k < 4; k++)
                {
                    Vector3 o = Spin(k * 90f);
                    Cone(o * 0.3f, o, r0 * 1.22f, r0 * 1.12f, 0.05f, panel, 12);                           // nozzle seat
                    Part(MeshFactory.CreateBell(0.085f, 0.1f, 0.05f), o * (0.28f + len), Vector3.one, bare, Quaternion.LookRotation(o)); // lip
                    Pipe(Spin(k * 90f + 45f) * 0.42f + Vector3.back * 0.29f, Spin(k * 90f + 45f) * 0.36f + Vector3.forward * 0.24f, 0.03f, bare, 6); // feed lines
                }
                Prism(new Vector3(0f, 0f, 0.27f), Vector3.forward, 0.2f, 0.05f, bare);
                if (mk2) // glowing gyro ring around the pod
                    Cone(new Vector3(0f, 0f, -0.025f), Vector3.forward, 0.46f, 0.46f, 0.05f,
                         FX.Standard(Color.black, accent * 1.8f, 0f, 0.5f));
                if (mk3) // a second gimbal ring crossing the first: the flip gyro
                {
                    Material gyro = FX.Standard(Color.black, exotic * 2.2f, 0f, 0.5f);
                    Cone(new Vector3(0f, 0f, 0f), Vector3.up, 0.5f, 0.5f, 0.05f, gyro);
                    Cone(new Vector3(0f, 0f, 0f), Vector3.right, 0.44f, 0.44f, 0.05f, gyro);
                }
                break;
            }

            case BlockType.Armor:
            {
                // Armor is the one block that fills its whole cell — that bulk
                // IS its silhouette next to the chamfered hull, so the detail
                // goes into the pads and the girdle, not the outline.
                Cube(Vector3.zero, Vector3.one, block);
                Material plate = mk2
                    ? FX.Standard(new Color(0.28f, 0.26f, 0.2f), accent * 0.35f, 0.9f, 0.6f, FX.TexArmor)
                    : FX.Standard(new Color(0.22f, 0.22f, 0.23f), Color.black, 0.85f, 0.45f, FX.TexArmor);
                float t = mk2 ? 0.14f : 0.1f;
                Cube(new Vector3(0f, 0f,  0.5f), new Vector3(0.66f, 0.66f, t), plate);
                Cube(new Vector3(0f, 0f, -0.5f), new Vector3(0.66f, 0.66f, t), plate);
                Cube(new Vector3( 0.5f, 0f, 0f), new Vector3(t, 0.66f, 0.66f), plate);
                Cube(new Vector3(-0.5f, 0f, 0f), new Vector3(t, 0.66f, 0.66f), plate);
                Cube(new Vector3(0f,  0.5f, 0f), new Vector3(0.66f, t, 0.66f), plate);
                Cube(new Vector3(0f, -0.5f, 0f), new Vector3(0.66f, t, 0.66f), plate);
                // Each pad: bolts at two corners, and a cut that differs plate to plate.
                for (int k = 0; k < 6; k++)
                {
                    Vector3 o = Faces[k], u = Faces[(k + 2) % 6], w = Vector3.Cross(o, u);
                    float top = 0.5f + t * 0.5f;
                    Cube(o * top + (u + w) * 0.25f, Vector3.one * 0.06f, bare);
                    Cube(o * top - (u + w) * 0.25f, Vector3.one * 0.06f, bare);
                    int cut = (look + k) % 4;
                    if (cut == 0) Cube(o * top, Abs(u * 0.5f + w * 0.05f + o * 0.012f), dark);
                    else if (cut == 1) Cube(o * top, Abs(u * 0.3f + w * 0.3f + o * 0.03f), plate);
                    else if (cut == 2) { Cube(o * top + w * 0.1f, Abs(u * 0.4f + w * 0.04f + o * 0.012f), dark); Cube(o * top - w * 0.1f, Abs(u * 0.4f + w * 0.04f + o * 0.012f), dark); }
                }
                // Girdle strap showing in the gaps between the pads: hazard
                // stripes on Mk I, live accent trim from Mk II up, so the tier
                // reads from across a battle.
                Cube(Vector3.zero, new Vector3(1.06f, 0.11f, 1.06f), mk2
                    ? FX.Standard(Color.black, (mk3 ? exotic : accent) * 1.5f, 0f, 0.5f)
                    : FX.Standard(new Color(0.3f, 0.26f, 0.12f), Color.black, 0.6f, 0.45f,
                                  FX.TexHazard, 2f));
                if (mk3) // reactive charges bolted to every corner
                {
                    Material charge = FX.Standard(new Color(0.3f, 0.12f, 0.06f), exotic * 1.6f, 0.4f, 0.6f);
                    for (int sx = -1; sx <= 1; sx += 2)
                        for (int sy = -1; sy <= 1; sy += 2)
                            Cube(new Vector3(sx * 0.42f, sy * 0.42f, 0f),
                                 new Vector3(0.14f, 0.14f, 0.9f), charge);
                }
                break;
            }

            case BlockType.Hull:
            {
                // The game's most common block, so its budget is one body plus
                // two thin greebles. The chamfer does the heavy lifting.
                // Shallower chamfer than the standalone bodies: four hull
                // blocks meeting on a Z edge leave a void down the middle, and
                // daylight through a one-block-thick wall is worse than a
                // deeper groove is better.
                Chamfer(Vector3.zero, Vector3.one * 0.98f, block, 0.08f);
                // Conduit run nested in the chamfer groove.
                Cube(new Vector3(0.43f, 0.43f, 0f), new Vector3(0.13f, 0.13f, 0.94f), dark);
                // One small fitting a side, dealt from a set by where the block
                // sits, so a wall of hull is plated rather than wallpapered.
                for (int k = 0; k < 4; k++)
                {
                    Vector3 o = Spin(k * 90f), u = Spin(k * 90f + 90f), z = Vector3.forward;
                    float up = (look + k) % 2 == 0 ? 0.24f : -0.24f; // clear of the waistband
                    switch ((look * 3 + k) % 5)
                    {
                        case 0: // hatch
                            Cube(o * 0.495f + u * up, Abs(o * 0.04f + u * 0.3f + z * 0.5f), panel);
                            Cube(o * 0.515f + u * up + z * 0.17f, Abs(o * 0.02f + u * 0.16f + z * 0.04f), dark);
                            break;
                        case 1: // vent
                            for (int q = -1; q <= 1; q++) Cube(o * 0.495f + u * (up + q * 0.09f), Abs(o * 0.03f + u * 0.045f + z * 0.55f), dark);
                            break;
                        case 2: // conduit with clamps
                            Pipe(o * 0.49f + u * up - z * 0.46f, o * 0.49f + u * up + z * 0.46f, 0.035f, panel, 6);
                            Cube(o * 0.495f + u * up, Abs(o * 0.09f + u * 0.12f + z * 0.07f), dark);
                            break;
                        case 3: // patch plate, bolted
                            Cube(o * 0.495f + u * up + z * 0.1f, Abs(o * 0.025f + u * 0.34f + z * 0.6f), panel);
                            Cube(o * 0.51f + u * (up + 0.12f) + z * 0.33f, Vector3.one * 0.04f, dark);
                            Cube(o * 0.51f + u * (up - 0.12f) - z * 0.13f, Vector3.one * 0.04f, dark);
                            break;
                        default: // running lamp
                            Cube(o * 0.495f + u * up, Abs(o * 0.03f + u * 0.1f + z * 0.3f), dark);
                            Cube(o * 0.512f + u * up, Abs(o * 0.012f + u * 0.035f + z * 0.2f), lamp);
                            break;
                    }
                }
                if (mk2) // glowing alloy waistband
                    Cube(Vector3.zero, new Vector3(1.0f, 0.07f, 1.0f),
                         FX.Standard(Color.black, mk3 ? exotic * 1.5f : accent * 1.2f, 0f, 0.5f));
                else     // recessed seam: a dark line that reads as a panel join
                    Cube(Vector3.zero, new Vector3(1.0f, 0.05f, 1.0f), dark);
                if (mk3) // lattice alloy: a second band, crossed
                    Cube(Vector3.zero, new Vector3(0.07f, 1.0f, 1.0f),
                         FX.Standard(Color.black, exotic * 1.5f, 0f, 0.5f));
                break;
            }

            default: // Core — one per ship and the heart of the story, so it can
                     // afford the most hardware: a caged reactor whose ribs wrap
                     // the cell just clear of the glowing faces, leaving lit
                     // windows between them.
            {
                Cube(Vector3.zero, Vector3.one * 0.98f, block);
                Material cage = FX.Standard(new Color(0.11f, 0.11f, 0.13f), Color.black, 0.9f, 0.5f,
                                            FX.TexGrate, 2f);
                Cube(new Vector3(0f,  0.33f, 0f), new Vector3(1.04f, 0.15f, 1.04f), cage);
                Cube(new Vector3(0f, -0.33f, 0f), new Vector3(1.04f, 0.15f, 1.04f), cage);
                Cube(new Vector3( 0.33f, 0f, 0f), new Vector3(0.15f, 1.04f, 1.04f), cage);
                Cube(new Vector3(-0.33f, 0f, 0f), new Vector3(0.15f, 1.04f, 1.04f), cage);
                for (int sx = -1; sx <= 1; sx += 2)
                    for (int sy = -1; sy <= 1; sy += 2)
                        for (int sz = -1; sz <= 1; sz += 2) // corner locks holding the cage
                        {
                            Cube(new Vector3(sx * 0.46f, sy * 0.46f, sz * 0.46f), Vector3.one * 0.16f, panel);
                            Cube(new Vector3(sx * 0.52f, sy * 0.46f, sz * 0.46f), Vector3.one * 0.06f, bare);
                        }
                for (int k = 0; k < 4; k++) // control rods through the top and bottom
                {
                    Vector3 o = Quaternion.Euler(0f, 45f + k * 90f, 0f) * Vector3.forward * 0.24f;
                    Pipe(o + Vector3.up * 0.44f, o + Vector3.up * 0.535f, 0.05f, bare);
                    Pipe(o + Vector3.down * 0.44f, o + Vector3.down * 0.535f, 0.05f, bare);
                }
                // Containment ring. Mk II winds a second one across it, Mk III a third.
                Material ring = FX.Standard(Color.black,
                    (mk3 ? exotic : accent) * (mk2 ? 2.6f : 2f), 0f, 0.5f);
                Prism(new Vector3(0f, 0f, -0.03f), Vector3.forward, 0.56f, 0.06f, ring);
                if (mk2) Prism(new Vector3(0f, -0.03f, 0f), Vector3.up, 0.58f, 0.06f, ring);
                if (mk3) Prism(new Vector3(-0.03f, 0f, 0f), Vector3.right, 0.6f, 0.06f, ring);
                break;
            }
        }
    }

    // What a turret stands on.
    static void DrawMount(bool mk2, bool mk3, Material block, Material dark, Material panel, Material bare, Material lamp)
    {
        Chamfer(Vector3.zero, new Vector3(0.94f, 0.3f, 0.94f), block);
        Cube(new Vector3(0f, -0.3f, 0f), new Vector3(0.96f, 0.38f, 0.96f), block);
        Prism(new Vector3(0f, 0.13f, 0f), Vector3.up, 0.5f, 0.09f, panel);
        Cone(new Vector3(0f, 0.2f, 0f), Vector3.up, 0.4f, 0.4f, 0.05f, bare, 20);
        for (int k = 0; k < 4; k++)
        {
            Vector3 o = Quaternion.Euler(0f, k * 90f, 0f) * Vector3.forward, across = Vector3.Cross(Vector3.up, o);
            Cube(o * 0.485f + Vector3.down * 0.27f, Abs(across * 0.56f + Vector3.up * 0.26f + o * 0.04f), panel); // magazine doors
            Studs(o * 0.507f + Vector3.down * 0.27f, across * 0.22f, Vector3.up * 0.09f, bare);
            Cube(o * 0.475f + Vector3.up * 0.02f, Abs(across * 0.4f + Vector3.up * 0.03f + o * 0.012f), lamp);
            if (mk2) Cube(Quaternion.Euler(0f, 45f + k * 90f, 0f) * Vector3.forward * 0.6f + Vector3.up * 0.1f, new Vector3(0.12f, 0.16f, 0.12f), dark);
        }
    }

    // And its guns, about the point they turn on. +Z is where they fire.
    static void DrawHead(BlockDef def, Faction f)
    {
        bool mk2 = def.mk >= 2, mk3 = def.mk >= 3;
        Color accent = FX.Accent(f), exotic = Color.Lerp(accent, new Color(1f, 0.72f, 0.25f), 0.65f);
        Material dark = FX.Standard(new Color(0.09f, 0.09f, 0.11f), Color.black, 0.8f, 0.6f, FX.TexBrushed, 2f);
        Material bare = FX.Standard(new Color(0.46f, 0.47f, 0.5f), Color.black, 0.9f, 0.62f, FX.TexBrushed, 2f);
        Material block = FX.BlockMat(f, def), tip = FX.Standard(Color.black, (mk3 ? exotic : accent) * 2.4f, 0f, 0.5f);
        Chamfer(Vector3.zero, new Vector3(0.62f, 0.3f, 0.6f), block);
        Cube(new Vector3(0f, 0.1f, -0.12f), new Vector3(0.44f, 0.18f, 0.36f), dark);
        Cube(new Vector3(0f, 0.03f, -0.33f), new Vector3(0.4f, 0.22f, 0.1f), bare);                        // counterweight
        for (int side = -1; side <= 1; side += 2) Cube(new Vector3(side * 0.33f, 0f, 0f), new Vector3(0.06f, 0.2f, 0.42f), dark);
        Cone(new Vector3(0.17f, 0.17f, 0.06f), Vector3.forward, 0.05f, 0.06f, 0.14f, bare, 8);             // sight
        Cone(new Vector3(0.17f, 0.17f, 0.195f), Vector3.forward, 0.045f, 0.045f, 0.01f, tip, 8);
        float far = mk3 ? 1.25f : 1.05f;
        for (int i = 0; i < (mk2 ? 2 : 1); i++)
        {
            float x = mk2 ? (i - 0.5f) * 0.28f : 0f;
            Prism(new Vector3(x, 0f, 0.26f), Vector3.forward, 0.12f, 0.18f, dark);
            Pipe(new Vector3(x, 0f, 0.4f), new Vector3(x, 0f, far), mk2 ? 0.055f : 0.07f, dark, 10);
            for (int k = 0; k < 3; k++) Cone(new Vector3(x, 0f, 0.5f + k * 0.12f), Vector3.forward, 0.09f, 0.09f, 0.035f, mk3 ? tip : bare, 10);
            Prism(new Vector3(x, 0f, far), Vector3.forward, 0.095f, 0.1f, bare);
            Cone(new Vector3(x, 0f, far + 0.1f), Vector3.forward, 0.055f, 0.04f, 0.02f, tip, 8);
        }
    }

    // What the legs fold up into: a flat box with a repulsor in its belly.
    static void DrawHousing(bool mk2, bool mk3, Material block, Material dark, Material panel, Material bare, Material lamp)
    {
        Chamfer(Vector3.zero, new Vector3(0.9f, 0.34f, 0.96f), block);
        Cube(new Vector3(0f, 0.32f, 0f), new Vector3(0.96f, 0.36f, 0.96f), block);
        Cube(new Vector3(0f, -0.175f, 0f), new Vector3(0.74f, 0.03f, 0.82f), dark);
        Material warn = FX.Standard(new Color(0.42f, 0.34f, 0.12f), Color.black, 0.5f, 0.45f, FX.TexHazard, 2f);
        for (int k = 0; k < 4; k++)
        {
            Vector3 o = Quaternion.Euler(0f, k * 90f, 0f) * Vector3.forward, across = Vector3.Cross(Vector3.up, o);
            Cube(o * 0.485f + Vector3.up * 0.3f, Abs(across * 0.6f + Vector3.up * 0.16f + o * 0.03f), k % 2 == 0 ? panel : warn);
            Studs(o * 0.502f + Vector3.up * 0.3f, across * 0.25f, Vector3.up * 0.05f, bare);
            if (mk2) Cube(o * 0.485f + Vector3.up * 0.16f, Abs(across * 0.5f + Vector3.up * 0.03f + o * 0.014f), lamp);
        }
        // The pump that swings them, and the repulsor: one ring, two, then a lit crown.
        Pipe(new Vector3(-0.3f, 0.06f, 0.49f), new Vector3(0.3f, 0.06f, 0.49f), 0.045f, bare, 8);
        Pipe(new Vector3(-0.3f, 0.06f, -0.49f), new Vector3(0.3f, 0.06f, -0.49f), 0.045f, bare, 8);
        Cone(new Vector3(0f, -0.18f, 0f), Vector3.down, 0.2f, 0.15f, 0.06f, panel, 12);
        Cone(new Vector3(0f, -0.235f, 0f), Vector3.down, 0.11f, 0.11f, 0.012f, lamp, 12);
        if (mk2) Part(MeshFactory.CreateBell(0.25f, 0.27f, 0.05f), new Vector3(0f, -0.18f, 0f), Vector3.one, bare, Quaternion.LookRotation(Vector3.down));
        if (mk3) for (int k = 0; k < 6; k++) Cube(new Vector3(0f, -0.2f, 0f) + Quaternion.Euler(0f, k * 60f, 0f) * Vector3.forward * 0.3f, new Vector3(0.05f, 0.05f, 0.05f), lamp);
    }

    // One leg, hinged at the origin and lying along +Z; when it is down, `Lean` off
    // straight and stretched, the pad at the end of it is level with the ground.
    const float Lean = 17f, LegLong = 0.7f, Stretch = 1.35f;
    static void DrawLeg(BlockDef def, Faction f)
    {
        bool mk2 = def.mk >= 2, mk3 = def.mk >= 3;
        Color accent = FX.Accent(f), exotic = Color.Lerp(accent, new Color(1f, 0.72f, 0.25f), 0.65f);
        Material dark = FX.Standard(new Color(0.09f, 0.09f, 0.11f), Color.black, 0.8f, 0.6f, FX.TexBrushed, 2f);
        Material bare = FX.Standard(new Color(0.46f, 0.47f, 0.5f), Color.black, 0.9f, 0.62f, FX.TexBrushed, 2f);
        Material lamp = FX.Standard(Color.black, (mk3 ? exotic : accent) * 2.2f, 0f, 0.5f);
        float thick = mk2 ? 0.1f : 0.09f;
        Vector3 hip = new Vector3(0.07f, 0f, 0f);
        Pipe(-hip, hip, 0.065f, dark, 8);                                                                  // hinge
        Cube(new Vector3(0f, 0f, 0.17f), new Vector3(thick + 0.03f, thick + 0.02f, 0.34f), dark);          // sleeve
        Cube(new Vector3(0f, 0f, 0.44f), new Vector3(thick * 0.7f, thick * 0.7f, 0.42f), bare);            // and what runs out of it
        Pipe(new Vector3(0f, -0.07f, 0.06f), new Vector3(0f, -0.045f, 0.5f), 0.022f, bare, 6);             // ram
        if (mk3) Cube(new Vector3(0f, 0.045f, 0.2f), new Vector3(thick + 0.05f, 0.05f, 0.24f), bare);      // shin guard
        // The pad, tipped so that it comes out level once the leg is stretched.
        var level = Quaternion.LookRotation(new Vector3(0f, -Mathf.Sin(Lean * Mathf.Deg2Rad), Mathf.Cos(Lean * Mathf.Deg2Rad) * Stretch));
        Vector3 end = new Vector3(0f, 0f, LegLong - 0.05f), down = level * Vector3.forward;
        if (!mk2) // a skid, fore and aft
        {
            Part(MeshFactory.ChamferMesh(), end, new Vector3(0.78f, 0.13f, 0.05f), dark, level);
            Part(MeshFactory.CubeMesh(), end + down * 0.028f, new Vector3(0.6f, 0.05f, 0.012f), lamp, level);
            return;
        }
        float r = mk3 ? 0.165f : 0.14f;
        Cone(end - down * 0.03f, down, r * 0.55f, r, 0.05f, dark, 10);
        Cone(end + down * 0.018f, down, r, r * 0.94f, 0.018f, bare, 10);
        Cone(end + down * 0.034f, down, r * 0.7f, r * 0.66f, 0.008f, lamp, 10);
    }

    // The legs of one block: two on a Mk I, folding past each other, or four chasing
    // each other round the box. Down unless told otherwise, so a yard shows what it is.
    public const string LegsName = "Legs";
    static readonly Dictionary<int, Baked> legs = new Dictionary<int, Baked>();
    public static Transform Legs(Transform parent, BlockDef def, Faction f)
    {
        int key = def.mk * 8 + (int)f;
        Baked b;
        if (!legs.TryGetValue(key, out b) || b.meshes.Length == 0 || b.meshes[0] == null) { pieces.Clear(); DrawLeg(def, f); legs[key] = b = Merge("Leg", 0); }
        var all = new GameObject(LegsName).transform;
        all.SetParent(parent, false);
        var each = new Transform[def.mk >= 2 ? 4 : 2];
        for (int i = 0; i < each.Length; i++)
        {
            each[i] = new GameObject("Leg").transform;
            each[i].SetParent(all, false);
            for (int k = 0; k < b.meshes.Length; k++) Child(each[i], "Detail", b.meshes[k], b.mats[k]);
        }
        PoseLegs(each, def.mk, 1f);
        return all;
    }

    // 0 folded inside the block, 1 down.
    public static void PoseLegs(Transform[] each, int mk, float k)
    {
        k = k * k * (3f - 2f * k);
        for (int i = 0; i < each.Length; i++)
        {
            Vector3 at, outward, fold;
            if (mk >= 2)
            {
                Quaternion q = Quaternion.Euler(0f, i * 90f, 0f);
                at = q * new Vector3(0.36f, -0.3f, 0.36f);
                outward = q * new Vector3(0.7071f, 0f, 0.7071f);
                fold = q * new Vector3(-0.24f, -0.06f, -1f); // along the side, passing inside the next hinge
            }
            else
            {
                float side = i == 0 ? 1f : -1f;
                at = new Vector3(0.36f * side, -0.27f, 0.13f * side);
                outward = new Vector3(side, 0f, 0f);
                fold = new Vector3(-side, -0.17f, 0f);
            }
            float lean = Lean * Mathf.Deg2Rad;
            Quaternion up = Quaternion.LookRotation(fold, mk >= 2 ? outward : Vector3.up),
                       down = Quaternion.LookRotation(outward * Mathf.Sin(lean) + Vector3.down * Mathf.Cos(lean), outward);
            each[i].localPosition = at;
            each[i].localRotation = Quaternion.Slerp(up, down, k);
            each[i].localScale = new Vector3(1f, 1f, Mathf.Lerp(1f, mk >= 2 ? Stretch : Stretch + 0.1f, k));
        }
    }

    // ── Shaped blocks, and blocks made of something ──────────────────────────
    // There can be a thousand of these on a ship, so: the body, one dark set of
    // fittings where the shape has room for them, and one lit strip from Mk II up.
    // A hull block of a material is the material and nothing else.
    static void DrawShaped(BlockDef def, Faction f, int look)
    {
        bool armour = def.type == BlockType.Armor, mk2 = def.mk >= 2;
        Color accent = FX.Accent(f), glow = def.mk >= 3 ? Color.Lerp(accent, new Color(1f, 0.72f, 0.25f), 0.65f) : accent;
        Material block = FX.BlockMat(f, def);
        Part(armour && def.shape == Shape.Cube ? PaddedCube() : ShapeMesh.Of(def.shape, def.turn), Vector3.zero, Vector3.one, block);
        if (!armour && def.mat > 0) return;

        facing = Matrix4x4.Rotate(Turn.Rotation(def.turn)); // the rest is drawn as if it weren't turned
        Material lit = mk2 && !FX.SeenThrough(def.mat) ? FX.Standard(Color.black, glow * 1.4f, 0f, 0.5f) : null; // (it would fill glass from side to side)
        if (armour) Plating(def, lit, FX.Standard(new Color(0.22f, 0.22f, 0.23f), Color.black, 0.85f, 0.45f, FX.TexArmor));
        else Trim(def.shape, look, lit, FX.Standard(new Color(0.09f, 0.09f, 0.11f), Color.black, 0.8f, 0.6f, FX.TexBrushed, 2f));
        facing = Matrix4x4.identity;
    }

    // What a plain alloy shape carries: the same sort of fittings as a hull block.
    static void Trim(Shape s, int look, Material lit, Material dark)
    {
        switch (s)
        {
            case Shape.Slab:      Face(new Vector3(0f, 0f, 0f), Vector3.up, look, lit, dark); break;
            case Shape.Panel:     Face(new Vector3(0f, -0.25f, 0f), Vector3.up, look, lit, dark); break;
            case Shape.Wedge:     Face(Vector3.zero, new Vector3(0f, 1f, 1f), look, lit, dark); break;
            case Shape.SlopeLow:  Face(new Vector3(0f, -0.25f, 0f), new Vector3(0f, 2f, 1f), look, lit, dark); break;
            case Shape.SlopeHigh: Face(new Vector3(0f, 0.25f, 0f), new Vector3(0f, 2f, 1f), look, lit, dark); break;
            case Shape.Blade:
                Face(new Vector3(0f, 0.25f, 0f), new Vector3(0f, 2f, 1f), look, lit, dark);
                Face(new Vector3(0f, -0.25f, 0f), new Vector3(0f, -2f, 1f), look + 1, lit, dark);
                break;
            case Shape.Round:     Face(new Vector3(0f, 0.207f, 0.207f), new Vector3(0f, 1f, 1f), look, lit, dark); break;
            case Shape.Cylinder:
                Band(new Vector3(0f, 0f, -0.47f), Vector3.forward, 0.512f, 0.07f, dark);
                Band(new Vector3(0f, 0f, 0.4f), Vector3.forward, 0.512f, 0.07f, dark);
                if (lit != null) Band(new Vector3(0f, 0f, -0.36f), Vector3.forward, 0.506f, 0.03f, lit);
                break;
            case Shape.Cone:
            case Shape.Dome:
                Band(new Vector3(0f, -0.494f, 0f), Vector3.up, 0.512f, 0.07f, dark);
                if (lit != null) Band(new Vector3(0f, -0.43f, 0f), Vector3.up, 0.5f, 0.025f, lit);
                break;
            case Shape.Nose:
                Band(new Vector3(0f, 0f, -0.494f), Vector3.forward, 0.512f, 0.07f, dark);
                if (lit != null) Band(new Vector3(0f, 0f, -0.43f), Vector3.forward, 0.506f, 0.03f, lit);
                break;
            case Shape.Pole:
                Band(new Vector3(0f, -0.494f, 0f), Vector3.up, 0.24f, 0.07f, dark, 12);
                Band(new Vector3(0f, 0.424f, 0f), Vector3.up, 0.24f, 0.07f, dark, 12);
                if (lit != null) Band(new Vector3(0f, -0.02f, 0f), Vector3.up, 0.21f, 0.04f, lit, 12);
                break;
            case Shape.Fin:
                Cube(new Vector3(0f, -0.464f, 0f), new Vector3(0.28f, 0.06f, 0.98f), dark);
                if (lit != null) Cube(new Vector3(0f, 0.02f, -0.495f), new Vector3(0.035f, 0.9f, 0.02f), lit);
                break;
            default: // corners, points and arches are read by their edges: only the light
                if (lit != null && s == Shape.Arch) { Cube(new Vector3(0f, 0.3f, 0.5f), new Vector3(0.5f, 0.035f, 0.02f), lit); Cube(new Vector3(0f, 0.3f, -0.5f), new Vector3(0.5f, 0.035f, 0.02f), lit); }
                break;
        }
    }

    // One fitting on a face, dealt by where the block sits, and the lit strip across its foot.
    static void Face(Vector3 at, Vector3 n, int look, Material lit, Material dark)
    {
        n = n.normalized;
        Quaternion q = Quaternion.LookRotation(Vector3.Cross(Vector3.right, n), n); // its z runs down the slope
        Vector3 down = q * Vector3.forward, x = Vector3.right;
        switch (look % 4)
        {
            case 0: // hatch
                Part(MeshFactory.CubeMesh(), at + x * 0.16f - down * 0.08f, new Vector3(0.36f, 0.05f, 0.4f), dark, q);
                break;
            case 1: // vent
                for (int k = 0; k < 3; k++) Part(MeshFactory.CubeMesh(), at - x * 0.14f - down * (0.18f - k * 0.1f), new Vector3(0.5f, 0.045f, 0.045f), dark, q);
                break;
            case 2: // conduit across it, clamped
                Pipe(at - x * 0.49f - down * 0.2f + n * 0.01f, at + x * 0.49f - down * 0.2f + n * 0.01f, 0.035f, dark, 6);
                Part(MeshFactory.CubeMesh(), at - x * 0.22f - down * 0.2f, new Vector3(0.07f, 0.1f, 0.12f), dark, q);
                Part(MeshFactory.CubeMesh(), at + x * 0.22f - down * 0.2f, new Vector3(0.07f, 0.1f, 0.12f), dark, q);
                break;
            default: // two lifting eyes
                Part(MeshFactory.CubeMesh(), at - x * 0.3f - down * 0.1f, new Vector3(0.1f, 0.06f, 0.16f), dark, q);
                Part(MeshFactory.CubeMesh(), at + x * 0.3f - down * 0.1f, new Vector3(0.1f, 0.06f, 0.16f), dark, q);
                break;
        }
        if (lit != null) Part(MeshFactory.CubeMesh(), at + down * 0.26f, new Vector3(0.98f, 0.03f, 0.04f), lit, q);
    }

    static void Band(Vector3 at, Vector3 way, float r, float wide, Material mat, int segs = 20) => Cone(at, way, r, r, wide, mat, segs);

    // What says armour whatever it is made of: heavy dark straps right round the
    // shape, or a skirt round its foot, bolted on.
    static void Plating(BlockDef def, Material lit, Material plate)
    {
        Shape s = def.shape;
        switch (s)
        {
            case Shape.Cube:
                for (int i = 0; i < 8; i++)
                {
                    var c = new Vector3((i & 1) * 2 - 1, (i >> 1 & 1) * 2 - 1, (i >> 2) * 2 - 1);
                    Cube(c * 0.42f, Vector3.one * 0.25f, plate);                                      // corner castings
                    Cube(new Vector3(c.x * 0.555f, c.y * 0.42f, c.z * 0.42f), Vector3.one * 0.07f, plate); // and their bolts
                    Cube(new Vector3(c.x * 0.42f, c.y * 0.42f, c.z * 0.555f), Vector3.one * 0.07f, plate);
                }
                if (!FX.SeenThrough(def.mat)) Cube(Vector3.zero, new Vector3(1.06f, 0.1f, 1.06f), lit ?? FX.Standard(new Color(0.3f, 0.26f, 0.12f), Color.black, 0.6f, 0.45f, FX.TexHazard, 2f));
                return;
            case Shape.Slab: case Shape.Panel: case Shape.Wedge: case Shape.SlopeLow: case Shape.SlopeHigh:
            case Shape.Blade: case Shape.Round: case Shape.Cove: case Shape.Cylinder: case Shape.Arch:
            {
                bool lengthways = s == Shape.Cylinder || s == Shape.Arch;
                Vector3 along = lengthways ? Vector3.forward : Vector3.right;
                Strap(s, along, -0.33f, 0.16f, 0.1f, plate);
                Strap(s, along, 0.33f, 0.16f, 0.1f, plate);
                if (lit != null) { Strap(s, along, -0.225f, 0.03f, 0.06f, lit); Strap(s, along, 0.225f, 0.03f, 0.06f, lit); }
                break;
            }
            case Shape.Cone: case Shape.Dome:
                Band(new Vector3(0f, -0.52f, 0f), Vector3.up, 0.54f, 0.14f, plate);
                if (lit != null) Band(new Vector3(0f, -0.38f, 0f), Vector3.up, s == Shape.Dome ? 0.51f : 0.46f, 0.03f, lit);
                break;
            case Shape.Nose:
                Band(new Vector3(0f, 0f, -0.52f), Vector3.forward, 0.54f, 0.14f, plate);
                Band(new Vector3(0f, 0f, -0.12f), Vector3.forward, 0.485f, 0.1f, plate);
                if (lit != null) Band(new Vector3(0f, 0f, -0.38f), Vector3.forward, 0.52f, 0.03f, lit);
                break;
            case Shape.Pole:
                Band(new Vector3(0f, -0.51f, 0f), Vector3.up, 0.29f, 0.14f, plate, 12);
                Band(new Vector3(0f, 0.37f, 0f), Vector3.up, 0.29f, 0.14f, plate, 12);
                if (lit != null) Band(new Vector3(0f, -0.02f, 0f), Vector3.up, 0.22f, 0.05f, lit, 12);
                break;
            case Shape.Fin:
                Cube(new Vector3(0f, -0.45f, 0f), new Vector3(0.32f, 0.12f, 1.02f), plate);
                if (lit != null) Cube(new Vector3(0f, 0.02f, -0.495f), new Vector3(0.035f, 0.9f, 0.02f), lit);
                break;
            case Shape.Corner: case Shape.InnerCorner: case Shape.Spike:
                Cube(new Vector3(0f, -0.45f, 0f), new Vector3(1.04f, 0.13f, 1.04f), plate);
                if (lit != null) Cube(new Vector3(0f, -0.38f, 0f), new Vector3(0.96f, 0.03f, 0.96f), lit);
                break;
            default: // the tip and the round corner: bolted at the foot
                foreach (var p in new[] { new Vector3(0.28f, -0.44f, -0.44f), new Vector3(-0.44f, -0.44f, 0.28f), new Vector3(-0.44f, 0.28f, -0.44f) })
                    Cube(p, Vector3.one * 0.16f, plate);
                break;
        }
    }

    // A slice of the shape itself, a little bigger all round.
    static void Strap(Shape s, Vector3 along, float at, float wide, float proud, Material mat)
    {
        var mesh = ShapeMesh.Of(s);
        Vector3 mid = mesh.bounds.center, size = mesh.bounds.size, k = Vector3.zero;
        if (s != Shape.Slab && s != Shape.Panel && s != Shape.Cylinder && s != Shape.Arch) mid -= new Vector3(0f, s == Shape.Blade ? 0f : size.y, size.z) * 0.1f; // sloped ones weigh low and aft
        for (int i = 0; i < 3; i++) k[i] = along[i] > 0.5f ? wide : 1f + proud / size[i];
        Part(mesh, along * at + mid - Vector3.Scale(mid, k), k, mat);
    }

    // A block with a thick pad on each side, all of one stuff.
    static Mesh padded;
    static Mesh PaddedCube()
    {
        if (padded != null) return padded;
        var cube = ShapeMesh.Of(Shape.Cube);
        var all = new List<CombineInstance> { new CombineInstance { mesh = cube, transform = Matrix4x4.identity } };
        foreach (var o in Faces)
            all.Add(new CombineInstance { mesh = cube, transform = Matrix4x4.TRS(o * 0.5f, Quaternion.identity, Abs(o) * 0.1f + (Vector3.one - Abs(o)) * 0.72f) });
        padded = new Mesh { name = "Padded" };
        padded.CombineMeshes(all.ToArray(), true, true);
        return padded;
    }

    // ── Baking: a block is drawn once into a list, merged, and kept ─────────

    struct Piece { public Mesh mesh; public Matrix4x4 at; public Material mat; }
    class Baked
    {
        public Mesh body; public Vector3 size; public Material skin;
        public Mesh[] meshes; public Material[] mats;
    }

    public const int Looks = 4; // how many ways hull and armour are fitted out
    static readonly List<Piece> pieces = new List<Piece>();
    static Matrix4x4 facing = Matrix4x4.identity; // how a shaped block's fittings are turned
    static readonly Dictionary<int, Baked> baked = new Dictionary<int, Baked>();
    static readonly Vector3[] Faces = { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };

    public static int LookOf(BlockDef def, Vector3Int cell) => def.type == BlockType.Hull || def.type == BlockType.Armor
        ? (cell.x * 7 + cell.y * 13 + cell.z * 5 & 0xffff) % Looks : 0;

    // The part of a turret that turns, as a child of its block.
    public const string HeadName = "Head";
    static readonly Dictionary<int, Baked> heads = new Dictionary<int, Baked>();
    public static Transform Head(Transform parent, BlockDef def, Faction f)
    {
        int key = def.mk * 8 + (int)f;
        Baked b;
        if (!heads.TryGetValue(key, out b) || b.body == null) { pieces.Clear(); DrawHead(def, f); heads[key] = b = Merge("Turret"); }
        var head = new GameObject(HeadName).transform;
        head.SetParent(parent, false);
        head.localPosition = Vector3.up * 0.33f;
        Child(head, "Guns", b.body, b.skin).transform.localScale = b.size;
        for (int i = 0; i < b.meshes.Length; i++) Child(head, "Detail", b.meshes[i], b.mats[i]);
        return head;
    }

    // Returns the body's renderer: Ship drives its glow (core pulse, armour
    // mode) through a property block, so the body always stands alone. The
    // grid cell picks the look.
    public static Renderer Attach(Transform parent, BlockDef def, Faction f, Vector3Int cell)
    {
        int look = LookOf(def, cell);
        int key = ((((int)def.type * 8 + def.mk) * 8 + (int)f) * Looks + look) * Mats.Count * Shapes.Count + def.mat * Shapes.Count + (int)def.shape;
        key = key * Turn.Count + (Shapes.Fits(def.type) ? def.turn : 0);
        Baked b;
        if (!baked.TryGetValue(key, out b) || b.body == null) baked[key] = b = Bake(def, f, look);

        var body = Child(parent, "Body", b.body, b.skin);
        body.transform.localScale = b.size;
        for (int i = 0; i < b.meshes.Length; i++) Child(parent, "Detail", b.meshes[i], b.mats[i]);
        if (def.type == BlockType.Turret) Head(parent, def, f);
        if (def.type == BlockType.Landing) Legs(parent, def, f);
        return body;
    }

    static Baked Bake(BlockDef def, Faction f, int look)
    {
        pieces.Clear();
        Draw(def, f, look);
        return Merge(def.type.ToString());
    }

    // From `first` on: the pieces before it aren't part of the merge.
    static Baked Merge(string what, int first = 1)
    {
        var mats = new List<Material>();
        var meshes = new List<Mesh>();
        for (int i = first; i < pieces.Count; i++)
        {
            Material mat = pieces[i].mat;
            if (mats.Contains(mat)) continue;
            var same = new List<CombineInstance>();
            for (int k = i; k < pieces.Count; k++)
                if (pieces[k].mat == mat) same.Add(new CombineInstance { mesh = pieces[k].mesh, transform = pieces[k].at });
            var m = new Mesh { name = what + "Detail" };
            m.CombineMeshes(same.ToArray(), true, true);
            mats.Add(mat);
            meshes.Add(m);
        }
        return new Baked { body = pieces[0].mesh, size = pieces[0].at.lossyScale, skin = pieces[0].mat, meshes = meshes.ToArray(), mats = mats.ToArray() };
    }

    static Renderer Child(Transform parent, string childName, Mesh mesh, Material mat)
    {
        var go = new GameObject(childName);
        go.transform.SetParent(parent, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var r = go.AddComponent<MeshRenderer>();
        r.sharedMaterial = mat;
        if (mat.renderQueue >= 3000) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; // glass
        return r;
    }

    static void Part(Mesh mesh, Vector3 pos, Vector3 scale, Material mat, Quaternion rot = default(Quaternion))
    {
        if (rot.w == 0f && rot.x == 0f && rot.y == 0f && rot.z == 0f) rot = Quaternion.identity;
        pieces.Add(new Piece { mesh = mesh, at = facing * Matrix4x4.TRS(pos, rot, scale), mat = mat });
    }

    static void Cube(Vector3 pos, Vector3 scale, Material mat) => Part(MeshFactory.CubeMesh(), pos, scale, mat);

    // Cube with its four Z-parallel edges cut back — same one part and one
    // shared mesh as Cube, but bevelled. Each distinct chamfer width is one
    // more cached mesh, so keep the set small.
    static void Chamfer(Vector3 pos, Vector3 scale, Material mat, float chamfer = 0.14f)
        => Part(MeshFactory.ChamferMesh(chamfer), pos, scale, mat);

    static void Cone(Vector3 pos, Vector3 dir, float r0, float r1, float length, Material mat,
                     int segs = 16, bool smooth = true, float roll = 0f)
        => Part(MeshFactory.CreateCone(r0, r1, length, segs, smooth), pos, Vector3.one, mat,
                Quaternion.LookRotation(dir) * Quaternion.AngleAxis(roll, Vector3.forward));

    // Flat-shaded octagonal drum, rolled so its flats face the cell's axes and
    // its corners are cut: the machined-collar shape that reads at a glance.
    // r is the corner radius, so it never exceeds r*cos(22.5 deg) on any axis.
    static void Prism(Vector3 pos, Vector3 dir, float r, float length, Material mat)
        => Cone(pos, dir, r, r, length, mat, 8, false, 22.5f);

    static void Pipe(Vector3 a, Vector3 b, float r, Material mat, int segs = 8)
        => Part(MeshFactory.CreateCone(1f, 1f, 1f, segs), a, new Vector3(r, r, (b - a).magnitude), mat, Quaternion.LookRotation(b - a));

    static void Strut(Vector3 a, Vector3 b, float wide, float tall, Material mat)
        => Part(MeshFactory.CubeMesh(), (a + b) * 0.5f, new Vector3(wide, tall, (b - a).magnitude), mat, Quaternion.LookRotation(b - a));

    // Four bolt heads at the corners of a rectangle.
    static void Studs(Vector3 at, Vector3 u, Vector3 w, Material mat, float size = 0.04f)
    {
        for (int i = 0; i < 4; i++)
            Cube(at + u * (i < 2 ? 1f : -1f) + w * (i % 2 == 0 ? 1f : -1f), Vector3.one * size, mat);
    }

    // A unit spoke in the XY plane: round a barrel, a bell or the hull's sides.
    // The four tools: one housing, four unmistakable front ends.
    static void DrawGear(Gear.Kind kind, int mk, Material block, Material dark, Material panel, Material bare)
    {
        Material lit = FX.Standard(Color.black, Gear.Tint(kind) * (1.6f + 0.4f * mk), 0f, 0.5f);
        Chamfer(new Vector3(0f, 0f, -0.08f), new Vector3(0.84f, 0.8f, 0.8f), block);
        Cube(new Vector3(0f, 0f, -0.485f), new Vector3(0.5f, 0.5f, 0.03f), panel);
        for (int side = -1; side <= 1; side += 2)
        {
            Cube(new Vector3(side * 0.43f, 0f, -0.08f), new Vector3(0.05f, 0.4f, 0.56f), dark);
            for (int k = 0; k < mk; k++) Cube(new Vector3(side * 0.46f, 0f, -0.24f + k * 0.16f), new Vector3(0.025f, 0.26f, 0.05f), lit); // marks, by count
        }
        switch (kind)
        {
            case Gear.Kind.Laser: // a lens in a finned barrel
                Cone(new Vector3(0f, 0f, 0.32f), Vector3.forward, 0.27f, 0.2f, 0.5f, dark, 14);
                for (int k = 0; k < 3; k++) Cone(new Vector3(0f, 0f, 0.4f + k * 0.12f), Vector3.forward, 0.3f - k * 0.02f, 0.3f - k * 0.02f, 0.04f, bare, 14);
                Cone(new Vector3(0f, 0f, 0.8f), Vector3.forward, 0.24f, 0.24f, 0.07f, panel, 14);
                Cone(new Vector3(0f, 0f, 0.87f), Vector3.forward, 0.17f, 0.05f, 0.06f, lit, 14);
                break;
            case Gear.Kind.Web: // a drum of thread and a wide throat
                Pipe(new Vector3(-0.38f, 0.42f, -0.1f), new Vector3(0.38f, 0.42f, -0.1f), 0.15f, bare, 12);
                for (int k = 0; k < 3; k++) Pipe(new Vector3(-0.22f + k * 0.18f, 0.42f, -0.1f), new Vector3(-0.14f + k * 0.18f, 0.42f, -0.1f), 0.172f, lit, 12);
                Cone(new Vector3(0f, 0f, 0.32f), Vector3.forward, 0.2f, 0.36f, 0.36f, dark, 8);
                for (int k = 0; k < 8; k++) Cube(Spin(k * 45f) * 0.35f + Vector3.forward * 0.69f, Vector3.one * 0.075f, bare);
                Cone(new Vector3(0f, 0f, 0.655f), Vector3.forward, 0.24f, 0.02f, 0.03f, lit, 8);
                break;
            case Gear.Kind.Tether: // three claws round a hook
                Pipe(new Vector3(-0.32f, -0.42f, -0.05f), new Vector3(0.32f, -0.42f, -0.05f), 0.13f, bare, 12);
                Cone(new Vector3(0f, 0f, 0.32f), Vector3.forward, 0.2f, 0.16f, 0.24f, dark, 10);
                for (int k = 0; k < 3; k++)
                {
                    Vector3 o = Spin(90f + k * 120f);
                    Pipe(o * 0.24f + Vector3.forward * 0.34f, o * 0.36f + Vector3.forward * 0.6f, 0.055f, bare, 6);
                    Pipe(o * 0.36f + Vector3.forward * 0.6f, o * 0.13f + Vector3.forward * 0.86f, 0.045f, bare, 6);
                }
                Cone(new Vector3(0f, 0f, 0.56f), Vector3.forward, 0.1f, 0.02f, 0.26f, lit, 8);
                break;
            default: // a ring coil round a bright ball
                for (int k = 0; k < 8; k++) Cube(Spin(k * 45f) * 0.36f + Vector3.forward * 0.4f, new Vector3(0.11f, 0.11f, 0.16f), dark);
                Part(MeshFactory.CreateBell(0.4f, 0.4f, 0.08f), new Vector3(0f, 0f, 0.42f), Vector3.one, bare, Quaternion.identity);
                Part(MeshFactory.CreateSphereMesh(), new Vector3(0f, 0f, 0.42f), Vector3.one * 0.4f, lit);
                break;
        }
    }

    static Vector3 Spin(float degrees) => Quaternion.Euler(0f, 0f, degrees) * Vector3.right;

    static Vector3 Abs(Vector3 v) => new Vector3(Mathf.Abs(v.x), Mathf.Abs(v.y), Mathf.Abs(v.z));
}
