using System;
using System.Reflection;
using UnityEditor;
using UnityEngine;

// Edit-mode smoke test. Run it with Tools/headless/smoke.sh, which copies the
// project to a scratch directory, installs this file
// as Assets/Editor/SmokeTest.cs and runs Unity in batch mode. It lives in
// Tools/ (outside Assets) so the real project never compiles it.
//
// What it proves: every script and shader compiles under Unity's own compiler;
// the world, every hull the game can spawn and every part at every mark build
// without error; planet surfaces loop without a seam, are solid where they look
// solid and carry their towns; the pause menu leads out; field repair, the dogfight AI's manoeuvres and the pools
// behave.
//
// Edit-mode rules: Awake/Start don't run (call them by reflection),
// coroutines don't tick (WarpIn leaves scale at 0 — reset it), Time.deltaTime
// is ~0, and nothing here may reach Object.Destroy (so no TakeHit / Die).
public static class SmokeTest
{
    static int fails;
    static void Check(bool ok, string what)
    {
        if (ok) Debug.Log("SMOKE ok   " + what);
        else { fails++; Debug.LogError("SMOKE FAIL " + what); }
    }

    static void Call(object o, string name)
    {
        var m = o.GetType().GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
        if (m == null) throw new Exception(o.GetType().Name + " has no " + name);
        m.Invoke(o, null);
    }

    static object CallStatic(Type t, string name, params object[] args)
    {
        var m = t.GetMethod(name, BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
        if (m == null) throw new Exception(t.Name + " has no static " + name);
        return m.Invoke(null, args);
    }

    public static void Run()
    {
        try
        {
            // The one scene object, brought up the way Play mode would.
            var gmGo = new GameObject("GameManager");
            var gm = gmGo.AddComponent<GameManager>();
            Call(gm, "Awake");
            Call(gm, "Start");          // builds carrier, six globes, fields, Campaign
            foreach (var c in UnityEngine.Object.FindObjectsOfType<Campaign>()) Call(c, "Awake");
            Check(GameManager.Instance == gm, "GameManager singleton");
            Check(gm.PlanetDefs != null && gm.PlanetDefs.Length == 6, "six planet defs");
            Check(Carrier.Instance != null, "carrier exists");
            Check(Campaign.Instance != null, "campaign exists");

            // Story tables + progression invariants that need the Unity side.
            Check(StoryData.MissionCount == 42, "42 missions");
            Check(Progression.Level >= 1, "progression readable");
            Contracts.Ensure(1);
            Check(Contracts.Board.Count == Contracts.Slots, "contract board fills");

            // One of every hull, in non-player factions (no hum loop).
            BuildShip("default", (ShipBlueprint)CallStatic(typeof(GameManager), "DefaultPlayerBlueprint"), Faction.Ally);
            for (int mk = 1; mk <= 3; mk++)
            {
                BuildShip("npc mk" + mk, (ShipBlueprint)CallStatic(typeof(GameManager), "NPCBlueprint", mk), Faction.Enemy);
                BuildShip("heavy mk" + mk, (ShipBlueprint)CallStatic(typeof(GameManager), "HeavyBlueprint", mk), Faction.Enemy);
                BuildShip("legion mk" + mk, NpcData.LegionBlueprint(mk), Faction.Enemy);
                BuildShip("legion heavy mk" + mk, NpcData.LegionHeavyBlueprint(mk), Faction.Enemy);
                foreach (var key in new[] { "FOUNDRY", "ARDENT", "KAST" })
                    BuildShip("boss " + key + " mk" + mk, NpcData.BossBlueprint(key, mk), Faction.Enemy);
            }
            BuildShip("hauler", Campaign.HaulerBlueprint(), Faction.Ally);

            // Every part type at every mark on one hull: exercises every
            // BlockVisuals branch and every FX.BlockMat texture set.
            var all = new ShipBlueprint();
            int z = 1;
            foreach (BlockType t in Enum.GetValues(typeof(BlockType)))
            {
                if (t == BlockType.Core) continue;
                for (int mk = 1; mk <= BlockDef.MaxMk; mk++)
                    all.TryAdd(new Vector3Int(0, 0, z++), new BlockDef(t, mk));
            }
            Check(all.Blocks.Count == 1 + 8 * 3, "catalogue hull has every part (" + all.Blocks.Count + ")");
            var catalogue = BuildShip("catalogue", all, Faction.Enemy);
            if (catalogue != null)
            {
                Check(catalogue.ShieldMax > 0f, "shield pool from projectors");
                Check(catalogue.HasBlink && catalogue.HasFlip && catalogue.HasCharge, "mk3 abilities detected");
            }

            // Ship codes round-trip the new types; sanitize clamps, never throws.
            var code = NetCodec.Encode(all);
            var back = NetCodec.Decode(code);
            Check(back != null && back.Blocks.Count == all.Blocks.Count, "ship code round trip (" + code.Length + " chars)");
            var clamp = back.Clone();
            Progression.Sanitize(clamp);
            Check(clamp.Blocks.ContainsKey(Vector3Int.zero), "sanitize keeps the core");

            // Field repair: a hull with no engines gets an engine FIRST, then
            // regrows to the full design, then has nothing left to fix.
            var full = (ShipBlueprint)CallStatic(typeof(GameManager), "DefaultPlayerBlueprint");
            var hurt = full.Clone();
            var gone = new System.Collections.Generic.List<Vector3Int>();
            foreach (var kv in full.Blocks) if (kv.Value.type == BlockType.Thruster) gone.Add(kv.Key);
            gone.Add(new Vector3Int(0, 0, 2)); // the gun, too
            foreach (var c in gone) hurt.Remove(c);
            var wreck = BuildShip("wreck", hurt, Faction.Ally);
            if (wreck != null)
            {
                Check(wreck.ThrusterCount == 0, "wreck starts stranded");
                Check(wreck.TryRepair(full) && wreck.ThrusterCount == 1, "first repair restores an engine");
                int guard = 0;
                while (wreck.TryRepair(full) && guard++ < 50) { }
                Check(wreck.BlockCount == full.Blocks.Count, "repairs regrow the full design (" + wreck.BlockCount + "/" + full.Blocks.Count + ")");
                Check(!wreck.TryRepair(full), "nothing left to repair");
            }

            // Dogfight AI: tick a Mk III Legion fighter against a target. Any
            // exception fails; the Mk III manoeuvres and the break-off are
            // deterministic enough to assert on.
            var hunter = BuildShip("ai hunter", NpcData.LegionBlueprint(3), Faction.Enemy);
            var prey = BuildShip("ai prey", full, Faction.Ally);
            if (hunter != null && prey != null)
            {
                hunter.transform.position = new Vector3(0f, 9000f, 0f);
                prey.transform.position = new Vector3(0f, 9000f, 200f);
                gm.Ships.Add(hunter); gm.Ships.Add(prey);
                var ai = hunter.gameObject.AddComponent<NPCController>();
                Call(ai, "Awake");
                Check(hunter.HasBlink && hunter.HasFlip, "legion mk3 carries blink and flip");
                Check(hunter.BoltSpeed > 100f, "bolt speed from the best gun (" + hunter.BoltSpeed + ")");

                Call(ai, "Update");                                   // far and dead ahead: blink
                Check(hunter.transform.position.z > 40f, "ai blinks to close a long gap (z=" + hunter.transform.position.z.ToString("0") + ")");

                // Target behind at 50 m: it flips, and — now lined up — fires
                // in the same tick (so count bolts from before the flip).
                int boltsBefore = Bullet.Live.Count;
                prey.transform.position = hunter.transform.position - hunter.transform.forward * 50f;
                Call(ai, "Update");
                Check(Vector3.Dot(hunter.transform.forward, Vector3.forward) < -0.9f, "ai flips onto a target behind it");
                Call(ai, "Update");
                Check(Bullet.Live.Count > boltsBefore, "ai fires when lined up (" + (Bullet.Live.Count - boltsBefore) + " bolt)");

                prey.transform.position = hunter.transform.position + hunter.transform.forward * 12f;
                Call(ai, "Update");                                   // too close: break off, burning
                Check(hunter.Boost && hunter.ThrustInput >= 1f, "ai breaks off at point-blank instead of parking");

                var cap = BuildShip("ai capital", NpcData.BossBlueprint("FOUNDRY", 2), Faction.Enemy);
                if (cap != null)
                {
                    cap.transform.position = new Vector3(0f, 12000f, 0f);
                    prey.transform.position = new Vector3(0f, 12000f, 12f);
                    gm.Ships.Add(cap);
                    var capAi = cap.gameObject.AddComponent<NPCController>();
                    capAi.Capital = true;
                    Call(capAi, "Awake");
                    Call(capAi, "Update");
                    Check(!cap.Boost, "capital hull holds station, never jousts");
                }
                Bullet.DespawnAll();
            }

            // A shot straight into an NPC's core must break something, or a
            // hull with its engines behind its core can never be killed head-on.
            var struck = typeof(Ship).GetMethod("StruckCell", BindingFlags.Instance | BindingFlags.NonPublic);
            var foe = BuildShip("core foe", NpcData.LegionBlueprint(2), Faction.Enemy);
            var self = BuildShip("core self", full, Faction.Player);
            Check((Vector3Int)struck.Invoke(foe, new object[] { Vector3.zero }) != Vector3Int.zero, "a core shot carries through on enemies");
            Check((Vector3Int)struck.Invoke(self, new object[] { Vector3.zero }) == Vector3Int.zero, "the player's core still holds");

            // Pools: salvage pods and debris build, list and recycle cleanly.
            Salvage.Drop(new Vector3(0f, 9000f, 0f), Vector3.zero, 3);
            Check(Salvage.Live.Count == 3, "salvage drops (" + Salvage.Live.Count + ")");
            Salvage.DespawnAll();
            Check(Salvage.Live.Count == 0, "salvage despawns");
            Salvage.Drop(Vector3.zero, Vector3.zero, 2);
            Check(Salvage.Live.Count == 2, "salvage pool reuses pods");
            Salvage.DespawnAll();
            FX.Debris(Vector3.zero, Quaternion.identity, FX.BlockMat(Faction.Enemy, new BlockDef(BlockType.Hull)), Vector3.zero);
            Check(true, "pooled debris builds");

            // Shaders built for the surfaces and the globes.
            foreach (var name in new[] { "StarshipCraft/World", "StarshipCraft/Clouds", "StarshipCraft/Glow" })
            {
                var sh = Shader.Find(name);
                Check(sh != null && !ShaderUtil.ShaderHasError(sh), "shader " + name + " compiles");
            }

            // Every world: periodic, solid, inhabited.
            var origin = new Vector3(0f, -60000f, 0f);
            foreach (var def in gm.PlanetDefs)
            {
                Check(def.loopSize >= 4000f, "loop size " + def.name);
                var clock = System.Diagnostics.Stopwatch.StartNew();
                var surf = SurfaceWorld.Create(def, origin);
                long ms = clock.ElapsedMilliseconds;
                CheckSurface(def, surf, origin);
                CheckTakeOff(gm, def, surf);
                Debug.Log("SMOKE info " + def.name + ": built in " + ms + " ms, " + surf.Towns.Count + " towns");
                UnityEngine.Object.DestroyImmediate(surf.gameObject);
            }
            GravityField.Clear();

            // Navigation: pause freezes, Esc steps back, every way out works.
            var stateField = typeof(GameManager).GetField("state", BindingFlags.Instance | BindingFlags.NonPublic);
            var stateType = stateField.FieldType;
            stateField.SetValue(gm, Enum.Parse(stateType, "Playing"));
            Call(gm, "Back");
            Check(gm.Paused && Time.timeScale == 0f && gm.ShipInputSuspended, "esc in flight pauses");
            Call(gm, "Back");
            Check(!gm.Paused && Time.timeScale == 1f, "esc again resumes");
            Call(gm, "Back");
            Campaign.Instance.Select(0);
            var leave = typeof(GameManager).GetMethod("LeaveTo", BindingFlags.Instance | BindingFlags.NonPublic);
            leave.Invoke(gm, new[] { Enum.Parse(stateType, "Story") });
            Check(stateField.GetValue(gm).ToString() == "Story" && !gm.Paused && Time.timeScale == 1f &&
                  !Campaign.Instance.Active, "pause menu leaves a mission for mission select");
            Call(gm, "Back");
            Check(stateField.GetValue(gm).ToString() == "Menu", "esc from story returns to the main menu");
            Check(gm.DistanceText(5200f) == "0.52 AU" && gm.DistanceText(340f) == "340 m", "space distances read in AU");

            CheckBuildVariants();
        }
        catch (Exception e)
        {
            fails++;
            Debug.LogError("SMOKE EXCEPTION " + e);
        }
        Debug.Log(fails == 0 ? "SMOKE ALL OK" : "SMOKE " + fails + " FAILURES");
        EditorApplication.Exit(fails == 0 ? 0 : 1);
    }

    // A player build keeps only the built-in shader variants some material in
    // Resources uses; everything made in code must match one, or the packaged
    // game starts to a black screen while the editor looks perfect.
    static string VariantOf(Material m)
    {
        var kw = new System.Collections.Generic.List<string>(m.shaderKeywords);
        kw.Sort();
        return m.shader.name + " [" + string.Join(" ", kw.ToArray()) + "]";
    }

    static void CheckBuildVariants()
    {
        var shipped = new System.Collections.Generic.HashSet<string>();
        foreach (var m in Resources.LoadAll<Material>("Variants")) shipped.Add(VariantOf(m));
        Check(shipped.Count >= 6, "variant materials ship with the build (" + shipped.Count + ")");
        var missing = new System.Collections.Generic.HashSet<string>();
        int used = 0;
        foreach (var r in UnityEngine.Object.FindObjectsOfType<Renderer>())
            foreach (var m in r.sharedMaterials)
            {
                if (m == null || m.shader == null) continue;
                string n = m.shader.name;
                if (n != "Standard" && !n.StartsWith("Particles/")) continue;
                used++;
                if (!shipped.Contains(VariantOf(m))) missing.Add(VariantOf(m));
            }
        Check(used > 100 && missing.Count == 0, "every shader variant in use survives a build (" + used + " uses) " +
              string.Join(", ", new System.Collections.Generic.List<string>(missing).ToArray()));
    }

    // A ship lying on the ground must be able to throttle up and leave it; with
    // the throttle off it must stay down, or landings would never settle.
    static void CheckTakeOff(GameManager gm, PlanetDef def, SurfaceWorld surf)
    {
        var field = typeof(GameManager).GetField("surface", BindingFlags.Instance | BindingFlags.NonPublic);
        field.SetValue(gm, surf);
        var ship = BuildShip("take-off " + def.name, NpcData.LegionBlueprint(2), Faction.Ally);
        // Down in the capital's streets, where FloorAt answers "85 m up".
        var at = surf.Center + new Vector3(surf.Capital.Home.x, 0f, surf.Capital.Home.y);
        at.y = surf.Center.y + surf.HeightAt(at) + 1.6f;
        ship.transform.position = at;
        var pull = new object[] { GravityField.Sample(at) };
        ship.Body.velocity = Vector3.zero;
        float g = -((Vector3)pull[0]).y, y = 1.6f, v = 0f, rest = 0f;
        for (int pass = 0; pass < 2; pass++)
        {
            ship.ThrustInput = pass;               // throttle shut, then open
            y = 1.6f; v = 0f;
            for (int i = 0; i < 150; i++)          // three seconds, ground at 1.6
            {
                ship.transform.position = new Vector3(at.x, at.y - 1.6f + y, at.z);
                ship.Body.velocity = Vector3.up * v;
                v += (ship.LiftAt((Vector3)pull[0]) - g) * 0.02f;
                y += v * 0.02f;
                if (y < 1.6f) { y = 1.6f; v = Mathf.Max(0f, v); }
            }
            if (pass == 0) rest = y;
        }
        Check(rest < 1.7f && y > 4f && y < 12f, def.name + " take-off clears the ground (rest " + rest.ToString("0.0") + ", throttle " + y.ToString("0.0") + " m)");
        field.SetValue(gm, null);
        UnityEngine.Object.DestroyImmediate(ship.gameObject);
    }

    static void CheckSurface(PlanetDef def, SurfaceWorld surf, Vector3 origin)
    {
        // The left edge of the map is the right edge of the map.
        float worst = 0f;
        for (int i = 0; i < 400; i++)
        {
            var p = origin + new Vector3(UnityEngine.Random.Range(-1f, 1f), 0f, UnityEngine.Random.Range(-1f, 1f)) * def.loopSize;
            var lap = new Vector3(UnityEngine.Random.Range(-2, 3), 0f, UnityEngine.Random.Range(-2, 3)) * surf.Loop;
            worst = Mathf.Max(worst, Mathf.Abs(surf.HeightAt(p) - surf.HeightAt(p + lap)));
        }
        Check(worst < 0.3f, def.name + " terrain repeats exactly every lap (off by " + worst.ToString("0.000") + " m)");

        // Ground you can see is ground you can hit, across the seam as well.
        foreach (float at in new[] { 0f, surf.Loop * 0.5f })
        {
            var body = origin + new Vector3(at, 0f, at);
            typeof(SurfaceWorld).GetMethod("Follow", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(surf, new object[] { body, body });
            Physics.SyncTransforms();
            int hits = 0, right = 0;
            for (int i = 0; i < 200; i++)
            {
                var p = body + new Vector3(UnityEngine.Random.Range(-600f, 600f), 0f, UnityEngine.Random.Range(-600f, 600f));
                if (surf.TownAt(p, 30f) != null) continue; // roofs are checked below
                hits++;
                RaycastHit hit;
                if (Physics.Raycast(p + Vector3.up * 500f, Vector3.down, out hit, 1000f) &&
                    Mathf.Abs(hit.point.y - origin.y - surf.HeightAt(p)) < 0.5f) right++;
            }
            Check(right == hits, def.name + " solid ground matches the terrain at " + at.ToString("0") + " m (" + right + "/" + hits + ")");

            // Every direction has ground drawn at least 4 km out.
            var seen = new Bounds(body, Vector3.zero);
            foreach (var r in surf.GetComponentsInChildren<MeshRenderer>())
                if (r.name == "Ground") seen.Encapsulate(r.bounds);
            Check(seen.max.x - body.x > 4000f && body.x - seen.min.x > 4000f &&
                  seen.max.z - body.z > 4000f && body.z - seen.min.z > 4000f, def.name + " no edge in sight at " + at.ToString("0") + " m");
        }

        Check(surf.Towns.Count >= 3, def.name + " is settled (" + surf.Towns.Count + " towns)");
        foreach (var t in surf.Towns)
        {
            var c = origin + new Vector3(t.Home.x, 0f, t.Home.y);
            float lo = float.MaxValue, hi = float.MinValue;
            for (int i = 0; i < 60; i++)
            {
                float a = i / 60f * Mathf.PI * 2f;
                float y = surf.HeightAt(c + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * t.Radius);
                lo = Mathf.Min(lo, y); hi = Mathf.Max(hi, y);
            }
            Check(hi - lo < 0.1f && Mathf.Abs(lo - t.Ground) < 0.1f, def.name + " / " + t.Name + " stands on level ground");
        }
        int walls = surf.Capital.GetComponentsInChildren<BoxCollider>().Length;
        int verts = surf.Capital.GetComponent<MeshFilter>().sharedMesh.vertexCount;
        Check(walls > 30 && verts > 5000, def.name + " capital has buildings (" + walls + " solids, " + verts + " verts)");

        // Mission markers sit on the land, never on a roof.
        var inTown = surf.Place(new Vector3(surf.Capital.Home.x, 60f, surf.Capital.Home.y));
        Check(surf.TownAt(inTown, 20f) == null, def.name + " markers are pushed clear of town");
        Vector3 far = origin + new Vector3(surf.Loop * 0.49f, 0f, 0f), me = origin - new Vector3(surf.Loop * 0.49f, 0f, 0f);
        Check((surf.Nearest(far, me) - me).magnitude < surf.Loop * 0.03f, def.name + " neighbours stay close over the seam");
    }

    static Ship BuildShip(string label, ShipBlueprint bp, Faction f)
    {
        try
        {
            var go = new GameObject("Smoke " + label);
            go.transform.position = new Vector3(0f, 3000f, 0f);
            var ship = go.AddComponent<Ship>();
            ship.Init(bp, f);
            go.transform.localScale = Vector3.one; // WarpIn can't tick in edit mode
            int parts = go.GetComponentsInChildren<MeshRenderer>().Length;
            Check(ship.BlockCount == bp.Blocks.Count && parts > bp.Blocks.Count,
                  label + ": " + ship.BlockCount + " blocks, " + parts + " renderers, mass " + ship.Body.mass.ToString("0.0"));
            return ship;
        }
        catch (Exception e)
        {
            fails++;
            Debug.LogError("SMOKE FAIL " + label + ": " + e);
            return null;
        }
    }
}
