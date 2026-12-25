using UnityEngine;

// The skyline: two giants for each world, 100 to 140 m tall, standing on the
// inner lots of capitals and cities (Settlement.Layout). Everything else in a town
// stays under Settlement.Roof; these don't, so Settlement keeps their tops
// for whoever flies by (SurfaceWorld.FloorAt). Feet stay inside a lot: 14 m
// either side of the middle.

public partial class ArchKorrath
{
    // Nine wards, nine roofs. Each guild paid for one and none would be lower.
    void NineRoofs(Pen p)
    {
        Color wall = Wall(p);
        for (int i = 0; i < 3; i++) p.Turned(0f, i * 0.8f, 0f, 8, stone, 0f, 14f - i * 1.3f, 0.8f, 14f - i * 1.3f, 0.8f, 6f);
        float y = 2.4f, r = 9.4f;
        for (int i = 0; i < 8; i++) { float a = i * 0.785f + 0.39f; p.Tube(Mathf.Cos(a) * 10.4f, 2.2f, Mathf.Sin(a) * 10.4f, Mathf.Cos(a) * 9.6f, 11f, Mathf.Sin(a) * 9.6f, 0.75f, 0.6f, timber, 7); }
        for (int i = 0; i < 9; i++)
        {
            float h = i == 0 ? 9.5f : 9.2f - i * 0.28f;
            p.Smooth(0f, y, 0f, 16, i % 2 == 0 ? wall : Tone(wall, 0.9f), 0f, r * 0.8f, h, r * 0.76f);
            p.PaneRing(0f, y + h * 0.5f, 0f, r * 0.79f, 14, r * 0.2f, h * 0.42f, lit, dark, 0.8f);
            for (int j = 0; j < 8; j++) // posts between the panes, and brackets under the eaves
            {
                float a = j * 0.785f + i * 0.2f, c = Mathf.Cos(a), n = Mathf.Sin(a);
                p.Tube(c * r * 0.81f, y, n * r * 0.81f, c * r * 0.78f, y + h, n * r * 0.78f, 0.34f, 0.3f, timber, 5);
                p.Tube(c * r * 0.8f, y + h * 0.62f, n * r * 0.8f, c * r * 1.24f, y + h * 0.96f, n * r * 1.24f, 0.2f, 0.2f, timber, 4);
            }
            if (i > 0) // a gallery to stand on, planted
            {
                p.Ring(0f, y + 0.2f, 0f, r * 1.02f, r * 0.26f, 0.5f, 16, timber);
                p.Ring(0f, y + 1.5f, 0f, r * 1.02f, 0.18f, 0.18f, 16, rope);
                if (i % 3 == 1) Spill(p, 0f, y + 0.8f, 0f, r * 0.96f, 6, r * 0.14f);
            }
            Hat(p, 0f, y + h, 0f, r * (i == 0 ? 1.62f : 1.5f), r * 0.62f, i % 3 == 2 ? old : copper, 18);
            if (i % 2 == 0) for (int j = 0; j < 4; j++) { float a = j * 1.571f + 0.785f; p.Box(Mathf.Cos(a) * r * 1.36f, y + h - 1.9f, Mathf.Sin(a) * r * 1.36f, 0.8f, 1.2f, 0.8f, lantern); }
            p.Solid(0f, y, 0f, r * 1.45f, h, r * 1.45f);
            p.Solid(0f, y + h - 0.4f, 0f, r * 2.1f, 1.8f, r * 2.1f);
            y += h + r * 0.17f;
            r *= 0.925f;
        }
        // The mast: nine rings on it, and a lamp the barges steer by.
        p.Tube(0f, y, 0f, 0f, y + 22f, 0f, 0.7f, 0.2f, timber, 7);
        for (int i = 0; i < 9; i++) p.Ring(0f, y + 5f + i * 1.5f, 0f, 2.2f - i * 0.17f, 0.4f, 0.35f, 12, i % 2 == 0 ? copper : rope);
        p.Blob(0f, y + 22.4f, 0f, 1f, 1.3f, 1f, lantern, 10, 6);
        p.Solid(0f, y, 0f, 2f, 22f, 2f);
        p.Solid(0f, 0f, 0f, 21f, 2.4f, 21f);
        for (int i = 0; i < 4; i++) { var o = p.On(0f, 0f, 0f, i * 90f); o.Box(0f, 0f, -13f, 5f, 1.4f, 4f, stone); o.Box(0f, 2.4f, -8f, 3.6f, 5f, 1.2f, i == 0 ? timber : lantern); }
    }

    // The tree they built because the real ones wouldn't grow this tall: a
    // trunk of oak staves round a lift of glass, and an orchard on every bough.
    void Orchard(Pen p)
    {
        const float h = 92f;
        p.Smooth(0f, 0f, 0f, 16, timber, 0f, 12.5f, 2.5f, 8.8f, 9f, 6.4f, h * 0.45f, 4.9f, h * 0.8f, 4.4f, h, 5.6f);
        for (int i = 0; i < 9; i++) // roots
        {
            float a = i * 0.698f + p.R(-0.1f, 0.1f), c = Mathf.Cos(a), n = Mathf.Sin(a), far = p.R(11.5f, 13.8f);
            p.Tube(c * 5.8f, 9f, n * 5.8f, c * 8.6f, 3.2f, n * 8.6f, 1.1f, 1.5f, timber, 7);
            p.Tube(c * 8.6f, 3.4f, n * 8.6f, c * far, 0f, n * far, 1.5f, 0.6f, timber, 7);
            if (i % 2 == 0) p.Blob(c * far * 0.86f, 1f, n * far * 0.86f, 1.7f, 1.1f, 1.7f, moss, 7, 4);
        }
        for (int i = 0; i < 10; i++) // the staves turn as they climb
        {
            float a = i * 0.628f, b = a + 1.1f;
            p.Tube(Mathf.Cos(a) * 6.6f, 8f, Mathf.Sin(a) * 6.6f, Mathf.Cos(b) * 4.9f, h * 0.74f, Mathf.Sin(b) * 4.9f, 0.5f, 0.4f, Tone(timber, 1.35f), 5);
        }
        for (float y = 12f; y < h - 6f; y += 6f) p.PaneRing(0f, y, 0f, Mathf.Lerp(6.5f, 4.6f, y / h), 7, 1.1f, 3.2f, lit, dark, 0.85f);
        float turn = p.R(0f, 6f);
        for (int i = 0; i < 9; i++)
        {
            float t = i / 8f, y = 24f + t * 58f, a = turn + i * 2.4f, reach = Mathf.Lerp(12.5f, 8.5f, t), R = Mathf.Lerp(7.4f, 5.2f, t);
            float x = Mathf.Cos(a) * reach, z = Mathf.Sin(a) * reach;
            p.Tube(Mathf.Cos(a) * 3.8f, y - 9f, Mathf.Sin(a) * 3.8f, x * 0.8f, y - 1.6f, z * 0.8f, 1.2f, 0.9f, timber, 7); // the bough
            p.Smooth(x, y - 2.6f, z, 12, timber, 0f, 0.8f, 1.2f, R * 0.66f, 2.6f, R);
            p.Turned(x, y, z, 12, i % 2 == 0 ? copper : old, 0f, R, 0.7f, R * 1.02f, 0.7f, R * 0.6f);
            p.Smooth(x, y + 0.5f, z, 10, Wall(p), 0f, R * 0.44f, 3.6f, R * 0.42f);
            p.PaneRing(x, y + 2.2f, z, R * 0.44f, 8, 1f, 1.7f, lit, dark, 0.9f);
            Hat(p, x, y + 4.1f, z, R * 0.72f, 2.8f, copper, 12);
            Spill(p, x, y + 1f, z, R * 0.84f, 6, R * 0.24f);
            if (i % 2 == 0) Tree(p, x + Mathf.Cos(a) * R * 0.66f, y + 0.6f, z + Mathf.Sin(a) * R * 0.66f, 5.5f);
            p.Tube(x, y - 2.6f, z, x, y - 6f, z, 0.08f, 0.08f, rope, 3);
            p.Smooth(x, y - 7.2f, z, 7, lantern, 0f, 0.25f, 0.5f, 0.65f, 1.3f, 0.2f);
            p.Solid(x, y - 1.4f, z, R * 1.6f, 6f, R * 1.6f);
        }
        // The crown.
        p.Smooth(0f, h - 1f, 0f, 16, timber, 0f, 5f, 2.4f, 11f);
        p.Turned(0f, h + 1.4f, 0f, 16, walls[0], 0f, 11f, 1f, 11.4f, 1f, 7f);
        Spill(p, 0f, h + 2.8f, 0f, 10f, 12, 2.2f);
        p.Smooth(0f, h + 2f, 0f, 14, walls[2], 0f, 6.6f, 7f, 6f);
        p.PaneRing(0f, h + 5.6f, 0f, 6.5f, 14, 1.8f, 3.6f, lit, dark, 0.95f);
        Hat(p, 0f, h + 9f, 0f, 11.6f, 9f, copper, 20);
        p.Solid(0f, 0f, 0f, 15f, 9f, 15f);
        p.Solid(0f, 9f, 0f, 9.4f, h - 9f, 9.4f);
        p.Solid(0f, h, 0f, 17f, 12f, 17f);
        p.Door(-9.6f, timber, dark, lantern, 2.6f);
    }
}

public partial class ArchTitanhold
{
    // Chimneys are rank, and this is all of it: nine stacks round one furnace.
    void NineStacks(Pen p)
    {
        Color wall = Wall(p);
        Ribs(p, 0f, 27f, 16f, 27f, 0.82f, 5, 2f, 3f, Tone(wall, 0.74f));
        float t = Batter(p, 0f, 0f, 0f, 27f, 16f, 27f, wall, 0.82f);
        for (int s = 0; s < 4; s++) for (int j = -1; j <= 1; j += 2) { float a = s * 90f * Mathf.Deg2Rad; Slot(p, -Mathf.Sin(a) * 13f + Mathf.Cos(a) * j * 5f, 2f, -Mathf.Cos(a) * 13f - Mathf.Sin(a) * j * 5f, 3f, 7f, s * 90f); }
        p.Turned(0f, t, 0f, 14, iron, 0f, 9.4f, 3f, 9.4f, 5f, 7.4f, 44f, 5.8f, 44f, 4f);
        for (int i = 0; i < 5; i++) // the furnace's own seams, white-hot at the foot
        {
            p.Band(0f, t + 6f + i * 7.6f, 0f, 8.4f - i * 0.35f, 1f, 1.4f, 14, rust);
            p.PaneRing(0f, t + 10.4f + i * 7.6f, 0f, 7.3f - i * 0.32f, 9, 1.5f, 4.2f, i < 2 ? fire : slit, dark, 0.9f - i * 0.12f);
        }
        for (int i = 0; i < 8; i++)
        {
            float a = (i * 45f + 22.5f) * Mathf.Deg2Rad, x = Mathf.Cos(a) * 9.8f, z = Mathf.Sin(a) * 9.8f, h = 62f + i % 4 * 9f;
            Chimney(p, x, t - 0.6f, z, 2f, h, i % 3 == 0 ? rust : i % 3 == 1 ? wall : iron);
            p.Tube(x * 0.94f, t + 26f, z * 0.94f, x * 0.55f, t + 21f, z * 0.55f, 0.9f, 0.9f, rust, 7); // the flue that feeds it
            p.Tube(x * 0.94f, t + 40f + i % 2 * 4f, z * 0.94f, x * 0.5f, t + 36f, z * 0.5f, 0.7f, 0.7f, iron, 6);
        }
        for (int i = 0; i < 3; i++) // walkways hold them together
        {
            p.Ring(0f, t + 18f + i * 17f, 0f, 12.6f, 1.6f, 0.6f, 16, iron);
            p.Ring(0f, t + 19.4f + i * 17f, 0f, 12.7f, 0.2f, 0.2f, 16, pale);
            p.Solid(0f, t + 18f + i * 17f, 0f, 22f, 1f, 22f);
        }
        Chimney(p, 0f, t + 43f, 0f, 4.4f, 56f, wall);
        for (int i = 0; i < 4; i++) p.Band(0f, t + 53f + i * 11f, 0f, 5.8f - i * 0.5f, 0.8f, 1.8f, 14, i % 2 == 0 ? iron : rust);
        for (int s = -1; s <= 1; s += 2) Shade(p, s * 6f, 9.4f, -15.6f, 7f, 4.4f, -12f, s < 0 ? cloth : teal);
        p.Solid(0f, t, 0f, 13f, 45f, 13f);
        p.Door(-15.4f, iron, dark, fire, 3f);
    }

    // Four buttresses and a weight. When the Ninth Foundry wants a thing flat
    // it is put under this.
    void Hammer(Pen p)
    {
        Color wall = Wall(p);
        const float h = 74f;
        for (int i = 0; i < 4; i++)
        {
            float sx = i % 2 * 2 - 1, sz = i / 2 * 2 - 1;
            p.Push(sx * 10.4f, 0f, sz * 10.4f, 7f, h, 7f, -sx * 3.2f, -sz * 3.2f, wall, 0.62f);
            p.Push(sx * 13f, 0f, sz * 13f, 3.2f, h * 0.5f, 3.2f, -sx * 3.4f, -sz * 3.4f, Tone(wall, 0.76f), 0.5f);
            for (int j = 0; j < 6; j++)
            {
                float t = 0.08f + j * 0.15f, w = Mathf.Lerp(7f, 4.4f, t), off = 10.4f - 3.2f * t;
                p.Box(sx * off, h * t, sz * (off + w * 0.5f), 1.1f, h * 0.08f, 0.5f, slit, 0.9f);
                p.Box(sx * (off + w * 0.5f), h * t, sz * off, 0.5f, h * 0.08f, 1.1f, slit, 0.9f);
                p.Box(sx * off, h * (t + 0.1f), sz * off, w + 0.9f, 1f, w + 0.9f, iron);
            }
            p.SolidLean(sx * 10.4f, 0f, sz * 10.4f, sx * 7.2f, h, sz * 7.2f, 6f, 6f, 4);
        }
        for (int i = 0; i < 3; i++) // cross-ties between the legs
        {
            float y = h * (0.3f + i * 0.24f), off = 10.4f - 3.2f * y / h;
            for (int s = 0; s < 4; s++)
            {
                var o = p.On(0f, y, 0f, s * 90f);
                o.Beam(0f, 0f, -off, off * 2f, 2.6f, 2.4f, i == 1 ? rust : iron);
                o.Box(0f, 0.6f, -off - 1.25f, off * 1.2f, 1.2f, 0.3f, slit);
            }
            p.Solid(0f, y, 0f, off * 2f + 2f, 2.6f, off * 2f + 2f);
        }
        // The hammer itself, half way down, and what it is about to land on.
        p.Tube(0f, h * 0.62f, 0f, 0f, h + 4f, 0f, 2.6f, 2.6f, pale, 12);
        p.Turned(0f, h * 0.38f, 0f, 12, iron, 0f, 5f, 2f, 6f, 13f, 6f, 15f, 4f, 18f, 3f, 18f, 2f);
        p.Turned(0f, h * 0.38f - 0.5f, 0f, 12, fire, 0f, 4.6f, 0.6f, 5f);
        p.Solid(0f, h * 0.38f, 0f, 11f, 18f, 11f);
        p.Turned(0f, 0f, 0f, 12, iron, 0f, 6.4f, 4f, 5.4f, 5f, 6.2f, 6.6f, 6.2f, 6.6f, 0.1f);
        p.Blob(0f, 7f, 0f, 3.6f, 1.6f, 2.8f, fire, 10, 5);
        p.Solid(0f, 0f, 0f, 11f, 7f, 11f);
        // The head house: heavier than anything has a right to be up there.
        p.Beam(0f, h - 1f, 0f, 21f, 4f, 21f, iron, 1.22f);
        float top = Batter(p, 0f, h + 3f, 0f, 25f, 14f, 25f, wall, 0.86f);
        Ribs(p, h + 3f, 25f, 14f, 25f, 0.86f, 6, 1.7f, 2.2f, Tone(wall, 0.78f));
        p.Panes(0f, h + 5f, 0f, 24.6f, 8f, 24.6f, 2, 12, slit, dark, 0.8f);
        p.Box(0f, top, 0f, 14f, 6f, 14f, iron, 0.7f);
        for (int s = -1; s <= 1; s += 2) { Chimney(p, s * 7f, top - 0.3f, 5f, 1.7f, 17f, rust); Chimney(p, s * 7f, top - 0.3f, -5f, 1.4f, 11f, wall); }
        p.Turned(0f, top + 6f, 0f, 10, iron, 0f, 1.2f, 6f, 0.8f, 7f, 3f, 8f, 3f, 8f, 0.1f);
        p.Smooth(0f, top + 13.6f, 0f, 9, fire, 0f, 2.6f, 2f, 1.8f, 4f, 0.05f);
        p.Solid(0f, top, 0f, 12f, 12f, 12f);
    }
}

public partial class ArchVessa
{
    // A cruiser that never got her engines, stood on her stern and lived in.
    void StandingCruiser(Pen p)
    {
        Color hull = Wall(p);
        const float h = 112f;
        // Slip and cradle.
        p.Turned(0f, 0f, 0f, 12, steel, 0f, 13.6f, 1.6f, 13f, 1.6f, 9f);
        for (int i = 0; i < 6; i++)
        {
            float a = (i * 60f + 30f) * Mathf.Deg2Rad, c = Mathf.Cos(a), n = Mathf.Sin(a);
            p.Tube(c * 12.6f, 0f, n * 12.6f, c * 7f, 27f, n * 6f, 1.3f, 0.8f, steel, 7);
            p.Box(c * 12.4f, 0f, n * 12.4f, 3.4f, 2.6f, 3.4f, hazard, 0.7f, -i * 60f);
            p.Solid(c * 10.8f, 0f, n * 10.8f, 3f, 16f, 3f);
        }
        for (int i = -1; i <= 1; i += 2) { p.Turned(i * 5f, 1f, 0f, 14, navy, 0f, 4.4f, 5f, 3f, 7f, 2.6f, 9f, 3f); p.Ring(i * 5f, 3f, 0f, 4.4f, 0.5f, 0.8f, 14, primer); }
        // Primer below the waterline, then paint, and a prow for a spire.
        p.Upright(0f, 7f, 0f, 0f, 16, primer, 0f, 6.4f, 5f, 0f, 4f, 9f, 7f, 0f, 24f, 10.6f, 7.8f, 0f, 24.1f, 10.5f, 7.7f, 0f);
        p.Upright(0f, 31f, 0f, 0f, 16, hull, 0f, 10.6f, 7.8f, 0f, 26f, 10.2f, 7.4f, 0f, 48f, 7.8f, 5.8f, 0f, 66f, 4.2f, 3.6f, -0.4f, h - 32f, 0.5f, 0.6f, -1.2f);
        p.Upright(0f, 30.4f, 0f, 0f, 16, snow, 0f, 10.75f, 7.95f, 0f, 1.1f, 10.75f, 7.95f, 0f); // the boot-top line
        for (int i = 0; i < 9; i++) // frames, showing through the plate
        {
            float y = 12f + i * 8f, t = y < 57f ? 1f : Mathf.Lerp(1f, 0.6f, (y - 57f) / 27f);
            p.Upright(0f, y, 0f, 0f, 16, Tone(hull, 0.7f), 0f, 10.7f * t, 7.9f * t, 0f, 0.7f, 10.8f * t, 8f * t, 0f, 1.4f, 10.7f * t, 7.9f * t, 0f);
            for (int s = -1; s <= 1; s += 2) for (int j = -2; j <= 2; j++) if (p.Odds(0.86)) p.Port(j * 3.1f * t, y + 4.8f, s * 7.6f * t * Mathf.Sqrt(1f - j * j * 0.085f), s < 0 ? 0f : 180f, 0.95f, steel, lamp);
        }
        // Her superstructure sticks out sideways now; it is the best address on Vessa.
        for (int i = 0; i < 4; i++)
        {
            float y = 40f + i * 7.4f, w = 9.4f - i * 1.2f;
            p.Beam(0f, y, -9.6f, w, 6f, 6.6f - i * 0.7f, walls0, 0.96f);
            p.Panes(0f, y + 1f, -9.6f, w, 4f, 6.6f - i * 0.7f, 1, 6, lamp, dark, 0.9f);
            p.Beam(0f, y + 6f, -9.8f, w + 1.6f, 0.5f, 7.6f - i * 0.7f, steel);
            p.Box(0f, y + 6.5f, -9.8f, w + 1.2f, 0.3f, 7.2f - i * 0.7f, snow);
            p.Solid(0f, y, -9.6f, w, 6.6f, 6.6f);
        }
        for (int s = -1; s <= 1; s += 2)
        {
            // Bilge keels for buttresses; a turret with its guns to the sky.
            p.Push(s * 11.4f, 9f, 0f, 2.6f, 40f, 1.4f, -s * 1f, 0f, primer, 0.5f);
            p.Upright(s * 4.6f, 66f, -6.6f, 0f, 9, steel, 0f, 1.6f, 1.6f, 0f, 1f, 2.3f, 2f, 0f, 4f, 2.1f, 1.8f, 0f, 5f, 1.2f, 1.2f, 0f);
            for (int j = -1; j <= 1; j += 2) p.Tube(s * 4.6f + j * 0.8f, 70f, -6.8f, s * 4.6f + j * 0.8f, 79f, -7.4f, 0.4f, 0.3f, steel, 6);
            Funnel(p, s * 3.6f, 58f, 7f, 1.4f, 9f, hazard);
        }
        p.Box(0f, 88f, 0f, 14f, 0.6f, 0.8f, steel); // yard and halyards
        for (int s = -1; s <= 1; s += 2) p.Tube(s * 6.8f, 88f, 0f, 0f, h - 3f, -0.8f, 0.1f, 0.1f, foil, 3);
        p.Blob(0f, h - 0.4f, -1.2f, 0.9f, 1.4f, 0.9f, hot, 8, 5);
        p.Solid(0f, 0f, 0f, 14f, 8f, 11f);
        p.Solid(0f, 8f, 0f, 18.6f, 50f, 12.6f);
        p.Solid(0f, 58f, 0f, 14f, 20f, 10f);
        p.Solid(0f, 78f, 0f, 7f, 14f, 6f);
        p.Solid(0f, 92f, -0.6f, 2.4f, h - 94f, 2.4f);
    }

    // The crane that built the cranes, with somebody's keel still on the hook.
    void GrandCrane(Pen p)
    {
        const float h = 86f;
        p.Box(0f, 0f, 0f, 27f, 2f, 27f, steel, 0.94f);
        for (int i = 0; i < 4; i++) { float sx = i % 2 * 2 - 1, sz = i / 2 * 2 - 1; p.Box(sx * 9f, 2f, sz * 9f, 5.4f, 4f, 5.4f, hazard, 0.8f); p.Solid(sx * 9f, 0f, sz * 9f, 5.4f, 14f, 5.4f); }
        p.Lattice(0f, 5.6f, 0f, 25f, 12.6f, h - 8f, 7, 0.85f, primer, 0f);
        for (int i = 0; i < 6; i++) // cabins slung inside the legs, stair to stair
        {
            float y = 13f + i * 11f, w = Mathf.Lerp(12f, 8f, i / 5f);
            Color c = i % 3 == 2 ? hazard : Wall(p);
            p.Beam(0f, y, 0f, w, 7f, w * 0.86f, c, 0.97f);
            p.Panes(0f, y + 1.2f, 0f, w, 5f, w * 0.86f, 1, 5, lamp, dark, 0.8f);
            p.Beam(0f, y + 7f, 0f, w + 1.4f, 0.5f, w * 0.86f + 1.4f, steel);
            p.Box(0f, y + 7.5f, 0f, w + 0.8f, 0.4f, w * 0.86f + 0.8f, snow, 0.9f);
            for (int s = -1; s <= 1; s += 2) p.Tube(s * w * 0.4f, y - 4f, w * 0.3f, s * w * 0.4f, y, -w * 0.3f, 0.25f, 0.25f, hazard, 4);
            p.Solid(0f, y, 0f, w, 8f, w * 0.86f);
        }
        p.Tube(0f, 2f, 0f, 0f, h, 0f, 1.5f, 1.2f, steel, 9);
        // The slewing ring, the house, and forty metres of jib each way.
        p.Turned(0f, h - 3f, 0f, 16, steel, 0f, 6.4f, 1.4f, 8.6f, 3f, 8.6f, 3f, 4f);
        p.Ring(0f, h - 1.4f, 0f, 8.9f, 0.5f, 0.5f, 16, ice);
        var o = p.On(0f, h, 0f, p.N(0, 3) * 90f + 20f);
        o.Box(0f, 0f, 1f, 9f, 8f, 12f, walls0, 0.92f);
        o.Panes(0f, 2.4f, 1f, 9f, 4.6f, 12f, 1, 6, lamp, dark, 0.95f);
        o.Box(0f, 8f, 1f, 8.6f, 0.5f, 11.4f, snow, 0.9f);
        o.Solid(0f, 0f, 1f, 9f, 9f, 12f);
        for (int s = -1; s <= 1; s += 2)
        {
            o.Tube(s * 2.6f, 5f, -4f, s * 0.9f, 11f, -30f, 0.6f, 0.4f, primer, 6);
            o.Tube(s * 2.6f, 9f, -4f, s * 0.9f, 12.6f, -30f, 0.45f, 0.35f, primer, 6);
            for (int i = 0; i < 7; i++)
            {
                float t0 = i / 7f, t1 = (i + 1f) / 7f, x0 = Mathf.Lerp(2.6f, 0.9f, t0), x1 = Mathf.Lerp(2.6f, 0.9f, t1);
                o.Tube(s * x0, Mathf.Lerp(5f, 11f, t0), Mathf.Lerp(-4f, -30f, t0), s * x1, Mathf.Lerp(9f, 12.6f, t1), Mathf.Lerp(-4f, -30f, t1), 0.22f, 0.22f, primer, 4);
                if (s > 0) o.Tube(-x0, Mathf.Lerp(5f, 11f, t0), Mathf.Lerp(-4f, -30f, t0), x1, Mathf.Lerp(5f, 11f, t1), Mathf.Lerp(-4f, -30f, t1), 0.2f, 0.2f, primer, 4);
            }
            o.Tube(s * 1.6f, 8f, 1f, 0f, 27f, 1f, 0.6f, 0.4f, primer, 6); // king post
            o.Tube(s * 2.2f, 4f, 7f, s * 2.2f, 5f, 17f, 0.6f, 0.5f, primer, 6);
            o.Tube(0f, 27f, 1f, s * 0.8f, 12.6f, -29f, 0.12f, 0.12f, foil, 3);
            o.Tube(0f, 27f, 1f, s * 2.2f, 5f, 16.5f, 0.12f, 0.12f, foil, 3);
        }
        o.Beam(0f, 1.6f, 15f, 6.4f, 5f, 5f, hazard); // counterweight
        o.Solid(0f, 1.6f, 14f, 6.4f, 5f, 9f);
        o.Solid(0f, 6f, -17f, 4f, 6f, 26f);
        o.Blob(0f, 27.4f, 1f, 0.8f, 1f, 0.8f, hot, 8, 5);
        o.Solid(0f, 8f, 1f, 2f, 19f, 2f);
        // On the hook.
        for (int s = -1; s <= 1; s += 2) o.Tube(0f, 10.6f, -26f, 0f, -14f, -26f + s * 5f, 0.12f, 0.12f, foil, 3);
        o.Hull(0f, -17f, -26f, 0f, 10, navy, -9f, 0.6f, 0.6f, 0.6f, -7f, 2.4f, 2f, 0f, 2f, 2.8f, 2.3f, 0f, 7f, 1.4f, 1.3f, 0.3f, 9.6f, 0.1f, 0.1f, 1f);
        for (int i = 0; i < 4; i++) o.Hoop(0f, -17f, -31f + i * 3.4f, 0f, 2.75f, 0.2f, 8, hazard, 0f, 360f);
        o.Solid(0f, -19.4f, -26f, 5f, 5f, 17f);
        p.Door(-13.2f, steel, dark, lamp, 2.6f, 0f, 2f);
    }
}

public partial class ArchEmberfall
{
    // The world's organ. It took the wind off the caldera and the whole valley
    // sang; the tall ranks were the first thing the silence broke.
    void ColdOrgan(Pen p)
    {
        for (int i = 0; i < 3; i++) p.Ngon(0f, i * 1.5f, 0f, 14f - i * 1.6f, 13.6f - i * 1.6f, 1.5f, 6, i == 1 ? clinker : basalt, 30f);
        p.Solid(0f, 0f, 0f, 21f, 4.5f, 21f);
        int cut = p.N(0, 5);
        for (int ring = 0; ring < 3; ring++)
        {
            int n = ring == 0 ? 1 : ring * 6;
            for (int i = 0; i < n; i++)
            {
                float a = (i * 360f / n + ring * 15f) * Mathf.Deg2Rad, at = ring * 4.5f, x = Mathf.Cos(a) * at, z = Mathf.Sin(a) * at;
                float h = 104f - ring * 21f - (i * 7 % 5) * 5f;
                bool snapped = ring > 0 && (i + cut) % 6 < 2;
                if (snapped) h *= p.R(0.32f, 0.6f);
                Column(p, x, 4f, z, 2.35f, h, i % 3 == 0 ? glassy : i % 3 == 1 ? basalt : walls[1], 30f, true);
                p.Box(x * 1.1f, 9f, z * 1.1f, 2.6f, 5f, 2.6f, dark, 0.7f, -a * Mathf.Rad2Deg); // the mouth, cold
                for (int j = 1; j < 4; j++) p.Ngon(x, 4f + h * j * 0.24f, z, 2.6f, 2.6f, 0.7f, 6, bronze, 30f);
                if (snapped) p.Slab(x, 4.6f + h, z, p.R(-14f, 14f), 30f, p.R(-18f, 18f), 3.2f, 2.4f, 3f, Tone(basalt, 1.2f), 0.4f);
                else p.Ngon(x, 4f + h, z, 2.7f, 1.7f, 1.6f, 6, green, 30f);
            }
        }
        for (int i = 0; i < 6; i++) // buttresses, and the chains that braced it
        {
            float a = (i * 60f + 30f) * Mathf.Deg2Rad, c = Mathf.Cos(a), n = Mathf.Sin(a);
            p.Tube(c * 13f, 3f, n * 13f, c * 10f, 34f, n * 10f, 1.5f, 0.9f, scorch, 6);
            if (i % 2 == 0) Chain(p, c * 10f, 33f, n * 10f, c * 4f, 58f, n * 4f, 0.8f);
        }
        p.Ring(0f, 40f, 0f, 11.6f, 1f, 1.2f, 18, bronze);
        Bell(p, 11.4f, 28f, 0f, 2.6f, green);
        Chain(p, 11.4f, 32f, 0f, 11.2f, 40f, 0f, 0.6f);
        Bell(p, -9f, 0f, -12.4f, 2.4f, bronze, true);
        Drift(p, 6f, -12f, 5f);
        Drift(p, -11f, 8f, 4f);
        p.Solid(0f, 4f, 0f, 14f, 30f, 14f);
    }

    // A spire split down the middle the day everything stopped. One half stood.
    void SplitSpire(Pen p)
    {
        p.Ngon(0f, 0f, 0f, 14f, 13f, 2f, 6, clinker);
        float y = 2f, r = 11f, turn = 0f, whole = p.Odds(0.5) ? 1f : -1f;
        for (int i = 0; i < 8; i++)
        {
            float h = 13.4f - i * 0.5f;
            Color c = i % 2 == 0 ? basalt : i % 4 == 1 ? glassy : walls[3];
            if (i < 3) // below the crack
            {
                p.Ngon(0f, y, 0f, r, r * 0.94f, h, 6, c, turn);
                p.Ngon(0f, y + h - 0.9f, 0f, r * 1.05f, r * 1.05f, 1.1f, 6, scorch, turn);
                for (int j = 0; j < 6; j++) { float a = (turn + j * 60f + 30f) * Mathf.Deg2Rad; p.Box(Mathf.Sin(a) * r * 0.82f, y + h * 0.2f, Mathf.Cos(a) * r * 0.82f, 2.2f, h * 0.5f, 1.4f, dark, 0.7f, turn + j * 60f + 30f); }
                p.Solid(0f, y, 0f, r * 1.62f, h, r * 1.62f);
            }
            else // two halves with the sky between them
            {
                float gap = 0.8f + (i - 3) * 0.75f, tall = h;
                for (int s = -1; s <= 1; s += 2)
                {
                    if (s != whole && i > 4) continue;
                    p.Push(s * (gap + r * 0.46f), y, 0f, r * 0.92f, tall, r * 1.5f, s * 0.35f, 0f, s == whole ? c : Tone(c, 0.85f), 0.94f);
                    p.Box(s * (gap + r * 0.46f), y + tall - 0.8f, 0f, r * 0.98f, 0.9f, r * 1.56f, scorch);
                    p.Box(s * (gap + 0.2f), y + 1f, 0f, 0.8f, tall - 2f, r * 1.1f, clinker, 0.8f); // burnt inside
                    for (int e = -1; e <= 1; e += 2) p.Box(s * (gap + r * 0.46f), y + tall * 0.22f, e * r * 0.74f, r * 0.34f, tall * 0.48f, 0.8f, dark, 0.8f);
                    p.Solid(s * (gap + r * 0.46f), y, 0f, r * 0.92f, tall, r * 1.5f);
                }
                if (i == 5) for (int j = 0; j < 4; j++) p.Slab(-whole * (gap + p.R(1f, r * 0.9f)), y + 0.6f, p.R(-r * 0.6f, r * 0.6f), p.R(-30f, 30f), p.R(0f, 90f), p.R(-30f, 30f), 2.6f, 2f, 2.2f, basalt);
            }
            y += h;
            r *= 0.88f;
            turn += 10f;
        }
        for (int i = 0; i < 3; i++) p.Tube(whole * (6f + i), y - 1f, -2f + i * 2f, whole * (6.4f + i), y + 9f - i * 2.6f, -2f + i * 2f, 0.5f, 0.14f, bronze, 5);
        Chain(p, whole * 4.4f, 74f, 0f, whole * 1.6f, 50f, 0f, 0.9f);
        Bell(p, whole * 1.6f, 45f, 0f, 2.9f, green);
        Fallen(p, -whole * 11f, -9.6f, 2.2f, 13f, 80f, basalt);
        Drift(p, -whole * 8f, -11f, 5f);
        Drift(p, 9f, 10f, 4f);
    }
}

public partial class ArchLumen
{
    // One note held since before anyone was counting. The petals open a little
    // further each century; the rings have never touched anything.
    void LongNote(Pen p)
    {
        Color c = Wall(p), c2 = Tone(lilac, 1.1f);
        const float h = 118f;
        p.Smooth(0f, 0f, 0f, 20, deep, 0f, 13.4f, 0.8f, 12.6f, 1.8f, 8f);
        p.Lathe(Quaternion.identity, 0f, 1f, 0f, 20, mint, false, new[] { 0f, 10.4f, 0.1f, 9.6f });
        Whorl(p, 0f, 0.6f, 0f, 9, 6.4f, 34f, 4.4f, 1.1f, 2.6f, 5.4f, c, 0f, 8, 0.6f);
        Whorl(p, 0f, 1f, 0f, 7, 4.8f, 58f, 3.6f, 0.9f, 1.5f, 3.6f, pearl, 20f, 9, 0.7f);
        Whorl(p, 0f, 2f, 0f, 5, 3.4f, 84f, 2.8f, 0.8f, 0.9f, 2.4f, c2, 36f, 10, 0.8f);
        // The note itself, seen through the seams.
        p.Smooth(0f, 1f, 0f, 12, glowPearl, 0f, 4.6f, 30f, 3f, 64f, 2f, 92f, 1.2f, h - 4f, 0.3f);
        p.Smooth(0f, 60f, 0f, 12, pearl, 0f, 2.9f, 16f, 2.6f, 34f, 1.7f, h - 61f, 0.05f);
        for (int i = 0; i < 6; i++) // turning as it rises
        {
            float a = i * 1.047f, b = a + 2.2f;
            for (int j = 0; j < 4; j++)
            {
                float t0 = j / 4f, t1 = (j + 1f) / 4f, r0 = Mathf.Lerp(4.4f, 1.6f, t0), r1 = Mathf.Lerp(4.4f, 1.6f, t1), u = Mathf.Lerp(a, b, t0), v = Mathf.Lerp(a, b, t1);
                p.Tube(Mathf.Cos(u) * r0, 56f + t0 * 48f, Mathf.Sin(u) * r0, Mathf.Cos(v) * r1, 56f + t1 * 48f, Mathf.Sin(v) * r1, 0.34f, 0.28f, i % 2 == 0 ? shell : rose, 6);
            }
        }
        for (int i = 0; i < 5; i++)
            Halo(p, 0f, 46f + i * 14.5f, 0f, 10.6f - i * 1.5f, 1.1f - i * 0.1f, i % 2 == 0 ? pearl : shell, i % 2 == 0 ? mint : violet, p.R(-9f, 9f), p.R(-9f, 9f));
        for (int i = 0; i < 8; i++) // motes of itself, drifting off
        {
            float a = p.R(0f, 6.28f), r = p.R(6f, 11f), y = p.R(40f, 96f);
            p.Blob(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r, 0.5f, 1.1f, 0.5f, i % 2 == 0 ? mint : violet, 7, 4);
        }
        p.Solid(0f, 0f, 0f, 14f, 34f, 14f);
        p.Solid(0f, 34f, 0f, 10f, 30f, 10f);
        p.Solid(0f, 64f, 0f, 6f, 24f, 6f);
        p.Solid(0f, 88f, 0f, 3f, h - 90f, 3f);
    }

    // Two of them, leaning together to hear. What hangs between is the answer.
    void Listeners(Pen p)
    {
        Color c = Wall(p);
        const float h = 96f;
        p.Turned(0f, 0f, 0f, 18, deep, 0f, 13.8f, 0.7f, 13.2f, 0.7f, 5f);
        for (int s = -1; s <= 1; s += 2)
        {
            Color mine = s < 0 ? c : lilac;
            // Shells within shells, bowed out and meeting overhead.
            p.Upright(0f, 0f, 0f, s * 90f, 14, mine, 0f, 5.6f, 3.4f, 8f, 8f, 5f, 2.9f, 9.4f, 30f, 4.6f, 2.4f, 11.2f, 56f, 3.9f, 2f, 10.4f, 78f, 2.7f, 1.4f, 6.6f, h, 0.4f, 0.3f, 1.6f);
            p.Upright(0f, 3f, 0f, s * 90f, 10, Lit(0.45f, 1f, 0.8f, 0.7f), 0f, 1f, 0.9f, 6.2f, 25f, 0.8f, 0.6f, 9f, 52f, 0.7f, 0.5f, 8.5f, 74f, 0.4f, 0.3f, 5.2f);
            for (int j = 0; j < 7; j++) // ribs like the inside of an ear
            {
                float t = j / 6f, y = 12f + t * 62f, x = Mathf.Lerp(9.8f, 10.8f, Mathf.Sin(t * 3.14f)) - Mathf.Max(0f, t - 0.7f) * 12f;
                p.Smooth(s * x, y, 0f, 12, j % 2 == 0 ? pearl : shell, 0f, 3.6f - t * 1.4f, 1.1f, 4.3f - t * 1.6f, 2.2f, 3.6f - t * 1.4f);
            }
            for (int j = 0; j < 3; j++) Crystal(p, s * (9f + j * 1.4f), 0f, -4.4f + j * 4.4f, 0f, -s * (10f + j * 5f), 1.7f, 9f + j * 2f, j == 1 ? glowPearl : rose);
            Whorl(p, s * 9f, 0.4f, 0f, 6, 3.4f, 10f, 2.2f, 0.6f, 0.9f, 2.2f, Tone(mine, 0.85f), 0f, 5, 0.4f);
            p.SolidLean(s * 8f, 0f, 0f, s * 11f, 34f, 0f, 6f, 9f, 3);
            p.SolidLean(s * 11f, 34f, 0f, s * 5.6f, 82f, 0f, 5f, 7f, 5);
        }
        // The answer.
        for (int i = 0; i < 5; i++) Halo(p, 0f, 22f + i * 11f, 0f, 5f - Mathf.Abs(i - 2) * 0.7f, 0.7f, pearl, i % 2 == 0 ? violet : mint, i * 8f - 16f, 10f - i * 5f);
        p.Blob(0f, 45f, 0f, 2.6f, 6.4f, 2.6f, glowPearl, 12, 8);
        p.Blob(0f, 45f, 0f, 1.5f, 9.6f, 1.5f, mint, 10, 8);
        p.Tube(0f, 0.6f, 0f, 0f, 35f, 0f, 0.24f, 0.05f, mint, 6);
        p.Blob(0f, h - 1f, 0f, 1.6f, 2.6f, 1.6f, violet, 10, 6);
        p.Solid(0f, 34f, 0f, 5f, 22f, 5f);
    }
}

public partial class ArchUmbra
{
    // Sixty metres of nothing under a cube. It has not moved. People checked.
    void HeldCube(Pen p)
    {
        Color c = Wall(p);
        Skirt(p, 0f, 0f, 22f, 22f);
        for (int i = 0; i < 4; i++) // four blades, thinner than they should be
        {
            float sx = i % 2 * 2 - 1, sz = i / 2 * 2 - 1;
            p.Box(sx * 9.4f, 0f, sz * 9.4f, 2.2f, 58f, 2.2f, i % 2 == 0 ? c : Tone(c, 0.86f));
            p.Box(sx * 9.4f, 0f, sz * 9.4f, 4f, 3f, 4f, slate);
            for (int j = 1; j < 4; j++) Seam(p, sx * 9.4f, j * 14.5f, sz * 9.4f, 2.3f, 0.3f, 2.3f);
            p.Solid(sx * 9.4f, 0f, sz * 9.4f, 2.6f, 58f, 2.6f);
        }
        p.Beam(0f, 57f, 0f, 27f, 1f, 27f, hole);
        for (int i = 0; i < 3; i++) // the cube, in three courses, cut once clean through
        {
            float y = 58f + i * 9.6f;
            if (i == 1) { Pierced(p, 0f, y, 0f, 27f, 9.4f, 27f, 3.1f, 0f, 4.7f, Tone(c, 1.06f)); continue; }
            p.Beam(0f, y, 0f, 27f, 9.4f, 27f, i == 0 ? c : Tone(c, 0.92f));
            p.Solid(0f, y, 0f, 27f, 9.6f, 27f);
        }
        for (int i = 1; i < 3; i++) p.Beam(0f, 58f + i * 9.6f - 0.25f, 0f, 26.4f, 0.3f, 26.4f, hole);
        p.Beam(0f, 86.7f, 0f, 9f, 13f, 9f, slate);
        Seam(p, 0f, 93f, 0f, 9.1f, 0.4f, 9.1f);
        p.Solid(0f, 86f, 0f, 9f, 13.6f, 9f);
        // Its shadow is a pit: same size, same shape.
        p.Box(0f, 0.9f, 0f, 13f, 0.12f, 13f, hole);
        p.Slab(0f, 5.6f, 0f, 0f, 45f, 0f, 3.4f, 9f, 3.4f, coal);
        p.Solid(0f, 0f, 0f, 4.4f, 10f, 4.4f);
        Chips(p, 0f, -11f, 5f, 4, slate);
    }

    // Two halves of one slab, a hand's width off closing for four years.
    void AlmostShut(Pen p)
    {
        Color c = Wall(p);
        const float h = 116f;
        Skirt(p, 0f, 0f, 24f, 17f);
        for (int s = -1; s <= 1; s += 2)
        {
            float tall = s < 0 ? h : h * 0.93f;
            Color mine = s < 0 ? c : Tone(c, 0.84f);
            for (int i = 0; i < 4; i++) // four great blocks to a side, each a hair out of true
            {
                float y = tall * i / 4f, off = (i * 37 % 5 - 2) * 0.22f;
                p.Box(s * 6.4f + off, y, off * 1.6f, 10.6f, tall / 4f - 0.35f, 14f, i % 2 == 0 ? mine : Tone(mine, 1.08f));
                p.Box(s * 6.4f, y + tall / 4f - 0.35f, 0f, 9.8f, 0.35f, 13f, hole);
            }
            p.Solid(s * 6.4f, 0f, 0f, 10.8f, tall, 14.4f);
            // Half a circle cut in each: together, one eye.
            p.Lathe(Quaternion.Euler(-90f, 0f, 0f), 0f, h * 0.7f, 0f, 24, slate, true, new[] { 7.2f * s, 6.4f, 7.7f * s, 6.4f, 7.7f * s, 4.6f, 7.2f * s, 4.6f });
            p.Lathe(Quaternion.Euler(-90f, 0f, 0f), 0f, h * 0.7f, 0f, 24, hole, false, new[] { 7.35f, 4.7f, 7.45f, 0.05f });
            p.Lathe(Quaternion.Euler(90f, 0f, 0f), 0f, h * 0.7f, 0f, 24, hole, false, new[] { 7.35f, 4.7f, 7.45f, 0.05f });
            p.Push(s * 13f, 0f, 0f, 2.4f, h * 0.44f, 8f, -s * 0.8f, 0f, slate, 0.5f);
            p.Solid(s * 12.8f, 0f, 0f, 2.4f, h * 0.4f, 7.6f);
        }
        p.Box(0f, 0f, 0f, 2.2f, h * 0.9f, 12f, coal);  // what is behind it
        p.Box(0f, 0f, -7.6f, 7f, 6f, 1.2f, coal, 0.92f);
        p.Box(0f, 0f, -8f, 1.4f, 5f, 0.8f, hole);
        for (int i = 0; i < 3; i++) p.Box(0f, 0f, -10f - i * 1.6f, 9f + i * 2f, 0.9f - i * 0.3f, 1.8f, bone);
        Chips(p, 9f, -10f, 3f, 3, slate);
    }
}
