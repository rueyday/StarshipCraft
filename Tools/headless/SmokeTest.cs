using System;
using System.Collections.Generic;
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

    // What gameplay leans on: a flat, empty deck; open hangar bays; room at the
    // spots where the story's cast hold station.
    static void CheckCarrier()
    {
        Physics.SyncTransforms();
        Vector3 o = Carrier.Instance.transform.position;
        int bad = 0;
        for (int z = -165; z <= 195; z += 6)
            for (int x = -20; x <= 20; x += 4)
            {
                if (z > 150 && Mathf.Abs(x) > 12) continue;
                RaycastHit hit;
                if (!Physics.Raycast(o + new Vector3(x, 60f, z), Vector3.down, out hit, 100f) || Mathf.Abs(hit.point.y - o.y - 8f) > 0.01f) bad++;
            }
        Check(bad == 0, "carrier deck is flat and clear (" + bad + " bad spots)");
        Check(!Physics.CheckSphere(Carrier.Instance.RespawnPoint, 5.5f), "launch point is clear");
        Check(!Physics.CheckBox(o + new Vector3(-24f, -2f, -38f), new Vector3(9f, 6f, 20f))
              && !Physics.CheckBox(o + new Vector3(-24f, -2f, 18f), new Vector3(9f, 6f, 20f)), "both hangar bays are open");
        Check(Physics.Raycast(o + new Vector3(-24f, -2f, -38f), Vector3.down, 9f), "the hangar has a floor");
        foreach (var post in NpcData.Posts)
            if (post.anchor == "CARRIER")
                Check(!Physics.CheckSphere(o + post.offset, 8f), "room on the carrier for " + post.who);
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
            foreach (var c in UnityEngine.Object.FindObjectsOfType<Crew>()) Call(c, "Awake");
            Check(Crew.Instance != null && !Crew.On && !Crew.Led && Crew.Company == 0, "flying alone unless friends join");
            Check(GameManager.Instance == gm, "GameManager singleton");
            Check(gm.PlanetDefs != null && gm.PlanetDefs.Length == 6, "six planet defs");
            Check(Carrier.Instance != null, "carrier exists");
            CheckCarrier();
            CheckYard();
            CheckFields();
            CheckSpawns();
            Check(System.IO.File.ReadAllText("Assets/Resources/Gate.shader").Contains("\"DisableBatching\"=\"True\""), "two gates in view keep their swirl");
            Check(Campaign.Instance != null, "campaign exists");
            Check(Bullet.Friends(Faction.Ally, Faction.Player) && Bullet.Friends(Faction.Player, Faction.Ally)
                  && !Bullet.Friends(Faction.Enemy, Faction.Player), "a wingman's bolt never hurts you");
            Check(Bullet.Hits(Faction.Player, 1) == 1 && Bullet.Hits(Faction.Enemy, 1) == 3, "one bolt costs you one hit");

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
            Check(all.Blocks.Count == 1 + BlockDef.MaxType * 3, "catalogue hull has every part (" + all.Blocks.Count + ")");
            var catalogue = BuildShip("catalogue", all, Faction.Enemy);
            if (catalogue != null)
            {
                Check(catalogue.FieldMax == 0f, "enemies have no basic shield");
                Check(catalogue.ShieldMax > 0f, "shield pool from projectors");
                Check(catalogue.HasBlink && catalogue.HasFlip && catalogue.HasCharge, "mk3 abilities detected");
            }

            var bare = new ShipBlueprint();
            bare.TryAdd(new Vector3Int(0, 0, -1), new BlockDef(BlockType.Thruster, 1));
            var mine = BuildShip("bare", bare, Faction.Player);
            Check(mine != null && mine.FieldMax == Progression.FieldHits(Progression.FieldLevel) && mine.Field01 == 1f && mine.ShieldMax == 0f, "every ship of the player's has a basic shield");
            CheckAim(mine, catalogue);
            CheckMissile();
            Check(catalogue != null && catalogue.LauncherCount == 3 && catalogue.MissilesReady == 3 && mine.Flares == Ship.FlareMax, "launchers load and every ship has flares");
            for (int n = 1; n < Progression.MaxField; n++)
                Check(Progression.FieldHits(n + 1) > Progression.FieldHits(n) && Progression.FieldCost(n) > 0, "basic shield Mk " + (n + 1) + " is better and has a price");
            Check(ShipBlueprint.ShieldOf(new BlockDef(BlockType.Shield, 1)) > Progression.FieldHits(1) && ShipBlueprint.ShieldOf(new BlockDef(BlockType.Shield, 3)) > Progression.FieldHits(Progression.MaxField), "a projector beats the basic shield mark for mark");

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
            foreach (var name in new[] { "StarshipCraft/World", "StarshipCraft/Clouds", "StarshipCraft/Glow", "StarshipCraft/EntryCloud", "StarshipCraft/Gate", "StarshipCraft/Warp" })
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
                var surf = SurfaceWorld.Begin(def, origin);
                long worst = 0, last = 0;
                int steps = 0;
                while (surf.Step())
                {
                    worst = Math.Max(worst, clock.ElapsedMilliseconds - last);
                    last = clock.ElapsedMilliseconds;
                    steps++;
                }
                long built = clock.ElapsedMilliseconds;
                surf.Open();
                long ms = clock.ElapsedMilliseconds;
                var plan = Plan(surf);
                Debug.Log("SMOKE info " + def.name + ": " + steps + " steps, worst " + worst + " ms, open " + (ms - built) + " ms");
                Check(steps > 40, "built in slices " + def.name);
                CheckSurface(def, surf, origin);
                CheckGate(surf.Gate, "gate on " + def.name);
                CheckStreets(def, surf, origin);
                Check(surf.Gate.Exit.y - origin.y > surf.HeightAt(surf.Gate.Exit) + 40f &&
                      surf.TownAt(surf.Gate.transform.position, surf.Gate.Radius) == null, "gate clear of ground and town " + def.name);
                CheckTakeOff(gm, def, surf);
                Debug.Log("SMOKE info " + def.name + ": built in " + ms + " ms, " + surf.Towns.Count + " towns");
                UnityEngine.Object.DestroyImmediate(surf.gameObject);

                // Friends each build this world for themselves and only send each
                // other the number of what came down, so it must come out the same.
                UnityEngine.Random.InitState(steps * 7919);
                var twin = SurfaceWorld.Begin(def, origin + Vector3.right * 90000f);
                while (twin.Step()) { }
                twin.Open();
                var again = Plan(twin);
                float off = plan.Count == again.Count ? 0f : 1e9f;
                for (int i = 0; i < plan.Count && i < again.Count; i++) off = Mathf.Max(off, Mathf.Abs(plan[i] - again[i]));
                Check(off < 0.3f, def.name + " is the same world for every pilot (" + plan.Count + " figures, worst off by " + off.ToString("0.000") + ")");
                UnityEngine.Object.DestroyImmediate(twin.gameObject);
            }
            GravityField.Clear();

            var gates = (Gate[])typeof(GameManager).GetField("gates", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(gm);
            Check(gates.Length == gm.PlanetDefs.Length + 1, "a gate per world and one at the carrier");
            for (int i = 0; i < gates.Length; i++)
            {
                CheckGate(gates[i], "space gate " + i);
                foreach (var def in gm.PlanetDefs) // the way out must not run into a cloud deck
                    for (float d = 0f; d < 400f; d += 20f)
                        if ((gates[i].Exit + gates[i].transform.forward * d - def.spacePos).magnitude < def.EntryRadius + 60f)
                        { Check(false, "space gate " + i + " exit clear of " + def.name); break; }
            }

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
            Check(Units.Distance(5200f, true) == "0.52 AU" && Units.Distance(340f, true) == "0.034 AU" && Units.Speed(450f, true) == "2.70 AU/min" &&
                  Units.Distance(340f, false) == "340 m" && Units.Distance(5200f, false) == "5.2 km" && Units.Speed(10f, false) == "36 km/h", "units: AU in space, km under a sky");

            CheckFigures();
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

    static void CheckGate(Gate g, string what)
    {
        Vector3 c = g.transform.position, f = g.transform.forward, r = g.transform.right;
        Check(g.Crossed(c - f * 5f, c + f * 5f) && g.Crossed(c + f * 5f, c - f * 5f) &&
              !g.Crossed(c + f, c + f * 9f) && !g.Crossed(c - f * 5f + r * g.Radius * 1.3f, c + f * 5f + r * g.Radius * 1.3f),
              what + " triggers only through the ring");
        Check(!g.Crossed(g.Exit, g.Exit + f * 80f), what + " exit does not re-trigger");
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

    // Everything in a town you're meant to walk up to can be walked up to.
    static void CheckStreets(PlanetDef def, SurfaceWorld surf, Vector3 origin)
    {
        var town = surf.Capital;
        const float step = 1.5f;
        int half = Mathf.CeilToInt((town.Radius + 12f) / step);
        var been = new bool[half * 2 + 1, half * 2 + 1];
        var queue = new System.Collections.Generic.Queue<Vector2Int>();
        for (int i = 0; i <= half * 2; i++)
            foreach (var c in new[] { new Vector2Int(i, 0), new Vector2Int(i, half * 2), new Vector2Int(0, i), new Vector2Int(half * 2, i) })
                if (!been[c.x, c.y]) { been[c.x, c.y] = true; queue.Enqueue(c); }
        while (queue.Count > 0)
        {
            var c = queue.Dequeue();
            foreach (var n in new[] { c + Vector2Int.up, c + Vector2Int.down, c + Vector2Int.left, c + Vector2Int.right })
            {
                if (n.x < 0 || n.y < 0 || n.x > half * 2 || n.y > half * 2 || been[n.x, n.y]) continue;
                var at = new Vector3((n.x - half) * step, 0f, (n.y - half) * step);
                if (at.magnitude < town.Radius && !town.Walkable(at)) continue;
                been[n.x, n.y] = true;
                queue.Enqueue(n);
            }
        }
        Func<Vector3, float, bool> reached = (at, within) =>
        {
            Vector3 l = at - town.transform.position;
            for (int x = 0; x <= half * 2; x++)
                for (int z = 0; z <= half * 2; z++)
                    if (been[x, z] && new Vector2((x - half) * step - l.x, (z - half) * step - l.z).magnitude < within) return true;
            return false;
        };
        Check(town.HasBank && reached(town.BankDoor, 5f), def.name + " bank can be walked to");
        Check(town.HasGarage && reached(town.GarageDoor, 5f), def.name + " garage can be walked to");
        Check(surf.Jobs.Offers.Count == JobBook.PerWorld, def.name + " has work going");
        var stand = typeof(Jobs).GetMethod("Stand", BindingFlags.Instance | BindingFlags.NonPublic);
        for (int i = 0; i < 2; i++)
        {
            stand.Invoke(surf.Jobs, new object[] { surf.Jobs.Offers[i] });
            Check(reached(surf.Nearest(surf.Jobs.Offers[i].at, town.transform.position), 2.5f), def.name + " / " + surf.Jobs.Offers[i].job.title + " giver can be walked to");
        }
        Check((surf.Jobs.Offers[0].at - surf.Jobs.Offers[1].at).magnitude > 12f, def.name + " givers don't share a corner");
    }

    // Every outfit is a sound skinned mesh, and planted feet stay planted.
    static void CheckFigures()
    {
        for (int l = 0; l < 6; l++)
            for (int p = 0; p < Figure.Palettes; p++)
            {
                var kit = Figure.Get((Figure.Look)l, p);
                bool ok = kit.mesh.uv2.Length == kit.mesh.vertexCount && kit.mesh.boneWeights.Length == kit.mesh.vertexCount && kit.mesh.bindposes.Length == Figure.Bones && kit.mesh.vertexCount < 65000;
                foreach (var w in kit.mesh.boneWeights) if (w.boneIndex0 < 0 || w.boneIndex0 >= Figure.Bones) ok = false;
                var b = kit.mesh.bounds;
                if (!ok || b.min.y < -0.1f || b.min.y > 0.06f || b.max.y < 1.6f || b.max.y > 2.6f) Check(false, "outfit " + (Figure.Look)l + " " + p + " " + b);
            }
        var home = new GameObject("Smoke figure");
        var rig = new FigureRig(Figure.Look.Pilot, 0, home.transform);
        var foot = rig.skin.bones[Figure.FootL];
        foreach (float speed in new[] { 1.4f, 4.6f, 10.5f })
        {
            for (int i = 0; i < 240; i++) rig.Tick(FigureRig.Act.Stand, speed, 1f / 60f);
            float gone = 0f, start = 0f, slid = 0f, low = 1f;
            bool down = false;
            for (int i = 0; i < 4000; i++)
            {
                rig.Tick(FigureRig.Act.Stand, speed, 0.0005f);
                gone += speed * 0.0005f;
                Vector3 ball = home.transform.InverseTransformPoint(foot.TransformPoint(new Vector3(0f, -0.075f, 0.13f)));
                Vector3 heel = home.transform.InverseTransformPoint(foot.TransformPoint(new Vector3(0f, -0.075f, -0.07f)));
                low = Mathf.Min(low, Mathf.Min(ball.y, heel.y));
                bool now = ball.y < 0.004f;
                if (now && !down) start = ball.z + gone;
                if (now) slid = Mathf.Max(slid, Mathf.Abs(ball.z + gone - start));
                down = now;
            }
            Check(slid < 0.04f && low > -0.02f, "feet don't skate at " + speed + " m/s (" + (slid * 100f).ToString("0.0") + " cm, lowest " + (low * 100f).ToString("0.0") + ")");
        }
        UnityEngine.Object.DestroyImmediate(home);
    }

    // Nothing of the carrier's within the shipyard camera's reach.
    // Nothing may appear inside the carrier while its pilot sits on deck.
    static void CheckSpawns()
    {
        Physics.SyncTransforms();
        int buried = 0;
        var open = typeof(GameManager).GetMethod("OpenSpot", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
        for (int i = 0; i < 200; i++)
            if (Physics.CheckSphere((Vector3)open.Invoke(GameManager.Instance, new object[] { Carrier.Instance.RespawnPoint, 50f, 120f, 5f }), 4.9f)) buried++;
        Check(buried == 0, "rocks and raiders appear in open space beside the carrier (" + buried + " buried)");
    }

    // The story meets people in the middle of each field.
    static void CheckFields()
    {
        Physics.SyncTransforms();
        foreach (var name in new[] { "SHATTER FIELD", "THE SPINDLE", "THE GRAVEYARD" })
        {
            Vector3 at;
            Check(GameManager.Instance.TryGetPoi(name, out at), name + " is on the map");
            bool rock = false, big = false, lane = false;
            foreach (var c in Physics.OverlapSphere(at, 50f)) if (c.GetComponent<Asteroid>() != null) rock = true;
            foreach (var c in Physics.OverlapSphere(at, DeepSpace.Clear)) if (c.GetComponent<Asteroid>() == null) big = true;
            foreach (var h in Physics.SphereCastAll(at, 40f, -at.normalized, 1200f)) if (h.collider.GetComponent<Asteroid>() == null) lane = true;
            Check(!rock && !big, name + " has a clear middle");
            Check(!lane, name + " has a clear run home to the carrier");
            bool near = false;
            foreach (var c in Physics.OverlapSphere(at, 320f)) if (c.GetComponent<Asteroid>() == null) near = true;
            Check(near, name + " landmark in reach of a scan");
        }
    }

    static void CheckYard()
    {
        Physics.SyncTransforms();
        var at = Carrier.Instance.YardCenter;
        Check(!Physics.CheckSphere(at, 31f), "shipyard hangs clear of the carrier");
        foreach (var r in Carrier.Instance.GetComponentsInChildren<MeshFilter>())
        {
            if (r.GetComponentInParent<Carrier.Patrol>() != null) continue;
            foreach (var v in r.sharedMesh.vertices)
                if ((r.transform.TransformPoint(v) - at).sqrMagnitude < 31f * 31f) { Check(false, "shipyard view clear of " + r.name); break; }
        }
    }

    // Where everything a friend can knock down stands, in order, in metres
    // from the middle of the world; walls that are up count their pieces.
    static List<float> Plan(SurfaceWorld w)
    {
        var all = new List<float> { w.Towns.Count, w.Sites.Count, w.Landmarks.Count, w.Rail != null ? w.Rail.Points : 0 };
        foreach (var t in w.Towns) { all.Add(t.Home.x); all.Add(t.Home.y); all.Add(t.Raised ? t.Walls.Count : -1); }
        foreach (var t in w.Sites) { all.Add(t.Home.x); all.Add(t.Home.y); all.Add(t.Raised ? t.Walls.Count : -1); }
        foreach (var t in w.Landmarks) { all.Add(t.Home.x); all.Add(t.Home.y); all.Add(t.Raised ? t.Walls.Count : -1); }
        for (int i = 0; i < 200; i++) all.Add(w.HeightAt(w.Center + new Vector3(i * 137f - 9000f, 0f, i * i * 0.4f - 8000f)));
        return all;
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
                if (surf.TownAt(p, 30f) != null || surf.LandmarkAt(p, 30f) != null) continue; // roofs are checked below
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

        Check(surf.Towns.Count >= 20, def.name + " is settled (" + surf.Towns.Count + " places)");
        var names = new System.Collections.Generic.HashSet<string>();
        int standing = 0;
        foreach (var t in surf.Towns)
        {
            if (!t.Minor) Check(names.Add(t.Name), def.name + " / " + t.Name + " has a name of its own");
            if (t.Raised) standing++;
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
        Check(standing >= 6 && standing < surf.Towns.Count, def.name + " raises only what is near (" + standing + " of " + surf.Towns.Count + ")");
        Settlement away = null;
        foreach (var t in surf.Towns) if (!t.Raised) away = t;
        var job = away.Raise();
        for (int i = 0; i < 5; i++) job.MoveNext(); // walk away from it half built
        job = away.Raise();
        while (job.MoveNext()) { }
        Check(away.Raised && away.GetComponentsInChildren<MeshFilter>().Length >= 1 && away.GetComponent<MeshFilter>().sharedMesh.vertexCount > 500, def.name + " raises a far town on approach");
        away.Lower();
        Check(!away.Raised && away.transform.childCount == 0 && away.GetComponent<MeshFilter>() == null, def.name + " lowers it again");

        // Canyon country: deep, wide enough to fly, and arches that span it.
        float top = 0f;
        for (int i = 0; i < 4000; i++)
            top = Mathf.Max(top, surf.HeightAt(origin + new Vector3(UnityEngine.Random.value, 0f, UnityEngine.Random.value) * surf.Loop));
        int spans = 0;
        foreach (var l in surf.Landmarks) if (l.Form == Landmark.Shape.Arch) spans++;
        Check(top > 90f && top < 420f, def.name + " has high country (" + top.ToString("0") + " m)");
        Check(spans >= 2 && surf.Landmarks.Count >= 4, def.name + " has landmarks (" + spans + " arches of " + surf.Landmarks.Count + ")");
        CheckCountry(def, surf, origin);
        CheckBreaking(def, surf, origin);
        CheckRigs(def, surf);
        int walls = surf.Capital.GetComponentsInChildren<BoxCollider>().Length;
        int verts = surf.Capital.GetComponent<MeshFilter>().sharedMesh.vertexCount;
        Check(walls > 30 && verts > 5000, def.name + " capital has buildings (" + walls + " solids, " + verts + " verts)");

        // Mission markers sit on the land, never on a roof.
        var inTown = surf.Place(new Vector3(surf.Capital.Home.x, 60f, surf.Capital.Home.y));
        Check(surf.TownAt(inTown, 20f) == null, def.name + " markers are pushed clear of town");
        Vector3 far = origin + new Vector3(surf.Loop * 0.49f, 0f, 0f), me = origin - new Vector3(surf.Loop * 0.49f, 0f, 0f);
        Check((surf.Nearest(far, me) - me).magnitude < surf.Loop * 0.03f, def.name + " neighbours stay close over the seam");
    }

    // What the story stands on this world: in the open, whole, and it all comes down.
    static void CheckRigs(PlanetDef def, SurfaceWorld surf)
    {
        var seen = new HashSet<string>();
        for (int i = 0; i < StoryData.MissionCount; i++)
            foreach (var o in StoryData.At(i).objectives)
            {
                if (o.rig.Length == 0 || o.zone != def.name || !seen.Add(o.rig + o.offset)) continue;
                string what = def.name + " " + StoryData.At(i).code + " " + o.rig;
                int want = o.kind == ObjKind.Raze ? o.count : 1;
                var rig = StoryRig.Raise(o.rig, want, surf, o.offset);
                Vector3 at = rig.transform.position;
                Vector3 off = at - surf.Place(o.offset);
                Check(rig.Count == want && surf.TownAt(at, 5f) == null && surf.SiteAt(at, 5f) == null && new Vector2(off.x, off.z).magnitude < 450f, what + " stands in the open, " + new Vector2(off.x, off.z).magnitude.ToString("0") + " m from its mark");
                Check(!rig.Walls.Hit(0, at, Vector3.forward, Grade.Giant, 999), what + " can't be hurt before its time");
                if (!StoryRig.Scenery(o.rig))
                {
                    rig.Walls.Shut = false;
                    for (int n = 0; n < want; n++) rig.Walls.Topple(n, Vector3.forward);
                    Check(rig.Down == want, what + " comes down, all " + want);
                }
                UnityEngine.Object.DestroyImmediate(rig.gameObject);
            }
        if (surf.Rail != null) Check((surf.Rail.Closest(surf.Center) - surf.Center).magnitude < surf.Loop, def.name + " line can be found");
    }

    // Auto-aim: guns lead a target they can reach and leave the rest alone.
    static void CheckAim(Ship me, Ship foe)
    {
        if (me == null || foe == null) return;
        Vector3 was = foe.transform.position;
        Vector3 nose = me.transform.forward, from = me.transform.position;
        foe.transform.position = from + Quaternion.AngleAxis(8f, me.transform.up) * nose * 120f;
        float off = Vector3.Angle(nose, Targeting.Aim(me, from, 90f, foe));
        Check(Mathf.Abs(off - 8f) < 0.5f, "guns swing onto a locked ship (" + off.ToString("0.0") + " degrees)");
        Check(Targeting.Pick(me, new List<Ship> { me, foe }, null) == foe, "auto-aim picks the ship near the nose");
        foe.transform.position = from + Quaternion.AngleAxis(50f, me.transform.up) * nose * 120f;
        Check(Targeting.Aim(me, from, 90f, foe) == nose && Targeting.Pick(me, new List<Ship> { me, foe }, null) == null, "and leaves one off to the side alone");
        foe.transform.position = was;
    }

    // A missile must be dodgeable: it can't out-turn a hard break close in, but
    // it does catch a ship that just sits there or flies straight.
    static void CheckMissile()
    {
        for (int mk = 1; mk <= 3; mk++)
        {
            float still = Chase(mk, 0f), straight = Chase(mk, 60f), broke = Chase(mk, -90f);
            Check(still < 3f && straight < 3f, "Mk " + mk + " missile catches a ship that does nothing (" + still.ToString("0.0") + ", " + straight.ToString("0.0") + " m)");
            Check(broke > 5f, "Mk " + mk + " missile is dodged by a hard turn across it (misses by " + broke.ToString("0.0") + " m)");
            Check(Missile.DamageOf(mk) >= 4 && ShipBlueprint.ReloadOf(new BlockDef(BlockType.Missile, mk)) > 4f, "Mk " + mk + " missile hits hard and reloads slowly");
        }
    }

    // Closest pass at a ship running from it. Negative speed: it breaks hard
    // to one side when the missile is 80 m off.
    static float Chase(int mk, float speed)
    {
        Vector3 m = Vector3.back * 300f, nose = Vector3.forward, ship = Vector3.zero, vel = Vector3.forward * Mathf.Abs(speed);
        float best = float.MaxValue;
        const float dt = 0.01f;
        bool turned = false;
        for (float t = 0f; t < 5f + mk; t += dt)
        {
            if (speed < 0f && (ship - m).magnitude < 80f) turned = true;
            if (turned) vel = Vector3.RotateTowards(vel, Vector3.right * vel.magnitude, 70f * Mathf.Deg2Rad * dt, 0f);
            ship += vel * dt;
            if (Vector3.Dot(nose, (ship - m).normalized) > 0.1f) nose = Missile.Guide(nose, ship - m, vel, Missile.SpeedOf(mk), Missile.TurnOf(mk) * dt);
            m += nose * Missile.SpeedOf(mk) * dt;
            best = Mathf.Min(best, (ship - m).magnitude);
        }
        return best;
    }

    // Regions, sites, the railway, animals, and charting it all.
    // Knock some of it down: the ruin must be lower, still solid where it stands,
    // and there again after the place is lowered and raised.
    static void CheckBreaking(PlanetDef def, SurfaceWorld surf, Vector3 origin)
    {
        var town = surf.Capital;
        if (!town.Raised) { var up = town.Raise(); while (up.MoveNext()) { } }
        var b = town.Walls;
        int big = -1, stall = -1, shut = 0;
        for (int i = 0; i < b.Count; i++)
        {
            if (b.GradeOf(i) == Grade.Giant && big < 0) big = i;
            if (b.GradeOf(i) == Grade.Light && stall < 0) stall = i;
            if (b.GradeOf(i) == Grade.Fixed) shut++;
        }
        Check(b.Count > 30 && big >= 0 && shut >= 2, def.name + " capital comes apart in " + b.Count + " pieces, " + shut + " shielded");
        if (big < 0) return;
        System.Func<float> height = () =>
        {
            float top = 0f;
            foreach (var w in town.GetComponentsInChildren<Breakage.Wall>())
                if (w.part == big) foreach (var box in w.GetComponents<BoxCollider>()) if (box.enabled) top = Mathf.Max(top, w.transform.localPosition.y + box.size.y * 0.5f);
            return top;
        };
        float before = height();
        Check(!b.Hit(big, Vector3.zero, Vector3.forward, Grade.Heavy, 99), def.name + " tower shrugs off a lesser gun");
        Check(!b.Hit(big, Vector3.zero, Vector3.forward, Grade.Giant, 4) && b.Hit(big, Vector3.zero, Vector3.forward, Grade.Giant, 99), def.name + " tower takes several hits, then falls");
        float after = height();
        Check(b.Down(big) && after > 0.5f && after < before * 0.35f, def.name + " tower is a stump (" + before.ToString("0") + " to " + after.ToString("0") + " m)");
        town.Lower();
        var again = town.Raise(); while (again.MoveNext()) { }
        Check(town.Walls.Down(big) && Mathf.Abs(height() - after) < 0.1f, def.name + " tower is still down after you come back");
        foreach (var site in surf.Sites)
        {
            bool was = site.Raised;
            var up = site.Raise(); while (up.MoveNext()) { }
            int fell = 0, solid = 0;
            for (int i = 0; i < site.Walls.Count; i++) if (site.Walls.GradeOf(i) != Grade.Fixed) { solid++; site.Walls.Topple(i, Vector3.forward); if (site.Walls.Down(i)) fell++; }
            bool sound = true;
            foreach (var p in site.GetComponent<MeshFilter>().sharedMesh.vertices) if (float.IsNaN(p.x + p.y + p.z)) sound = false;
            if (site.Form != Site.Kind.Wreck) Check(solid > 0 && fell == solid && sound, def.name + " " + site.Form + " can be flattened (" + fell + ")");
            if (!was) site.Lower();
            if (site == surf.Sites[5]) break;
        }
        foreach (var l in surf.Landmarks)
        {
            bool was = l.Raised;
            var up = l.Raise(); while (up.MoveNext()) { }
            float top = l.GetComponentInChildren<MeshFilter>().sharedMesh.bounds.max.y;
            for (int i = 0; i < l.Walls.Count; i++) l.Walls.Topple(i, Vector3.forward);
            float now = 0f;
            foreach (var p in l.GetComponentInChildren<MeshFilter>().sharedMesh.vertices) now = Mathf.Max(now, p.y);
            Check(l.Walls.Count > 0 && now < top * 0.5f, def.name + " " + l.Form + " comes down (" + top.ToString("0") + " to " + now.ToString("0") + " m)");
            if (!was) l.Lower();
            break;
        }

        // A hole in open country: deep in the middle, nothing moved outside it, seams shut.
        Vector3 spot = Vector3.zero;
        bool dug = false;
        for (int i = 0; i < 400 && !dug; i++)
        {
            float a = i * 2.4f, r = 1500f + i * 9f;
            spot = origin + new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r);
            if (surf.HeightAt(spot) < 25f) continue;
            float was = surf.HeightAt(spot), far = surf.HeightAt(spot + Vector3.right * 60f);
            dug = surf.Dig(spot, 16f);
            if (!dug) continue;
            float deep = was - surf.HeightAt(spot);
            Check(deep > 4f && deep < 8f && surf.HeightAt(spot + Vector3.right * 60f) == far, def.name + " crater is " + deep.ToString("0.0") + " m deep");
            for (int n = 0; n < 12; n++) surf.Dig(spot, 16f);
            deep = was - surf.HeightAt(spot);
            Check(deep > 10f && deep < 18f && surf.Dents == 1, def.name + " crater deepens to " + deep.ToString("0.0") + " m and no more");
            surf.RedrawAll();
        }
        Check(dug, def.name + " has ground to dig");
        Check(!surf.Dig(town.transform.position, 16f), def.name + " streets don't cave in");
    }

    static void CheckCountry(PlanetDef def, SurfaceWorld surf, Vector3 origin)
    {
        bool dead = Settlement.Ruined(def.weather);
        var kinds = new System.Collections.Generic.HashSet<int>();
        var names = new System.Collections.Generic.HashSet<string>();
        foreach (var r in surf.Regions) { kinds.Add(r.Kind); Check(names.Add(r.Name), def.name + " region " + r.Name + " has a name of its own"); }
        Check(surf.Regions.Count >= 9 && kinds.Count == Biomes.Count, def.name + " has " + surf.Regions.Count + " regions of every kind");
        Check(surf.RegionAt(surf.Capital.transform.position).Kind == 0, def.name + " capital stands on home ground");
        int cities = 0;
        foreach (var t in surf.Towns) if (t.Size == Settlement.Rank.City) cities++;
        Check(cities >= 2, def.name + " has " + cities + " cities besides the capital");

        // Every site: clear of towns and the line, level, inside its own bounds, and buildable.
        Check(surf.Sites.Count >= 15, def.name + " has " + surf.Sites.Count + " sites");
        var forms = new System.Collections.Generic.HashSet<Site.Kind>();
        foreach (var s in surf.Sites)
        {
            Check(names.Add(s.Name), def.name + " site " + s.Name + " has a name of its own");
            foreach (var t in surf.Towns)
                if (surf.Flat(s.Home - t.Home).magnitude < s.Radius + t.Radius) Check(false, s.Name + " clear of " + t.Name);
            float lo = float.MaxValue, hi = float.MinValue;
            for (int i = 0; i < 40; i++)
            {
                float a = i / 40f * Mathf.PI * 2f, y = surf.HeightAt(origin + new Vector3(s.Home.x + Mathf.Cos(a) * s.Radius, 0f, s.Home.y + Mathf.Sin(a) * s.Radius));
                lo = Mathf.Min(lo, y); hi = Mathf.Max(hi, y);
            }
            Check(hi - lo < 0.2f && Mathf.Abs(lo - s.Ground) < 0.2f, def.name + " / " + s.Name + " stands on level ground (" + (hi - lo).ToString("0.0") + ")");
            if (!forms.Add(s.Form)) continue;
            bool was = s.Raised;
            var job = s.Raise();
            while (job.MoveNext()) { }
            var mesh = s.GetComponent<MeshFilter>().sharedMesh;
            var box = mesh.bounds;
            float reach = Mathf.Max(Mathf.Max(-box.min.x, box.max.x), Mathf.Max(-box.min.z, box.max.z));
            bool sound = true;
            foreach (var n in mesh.normals) if (float.IsNaN(n.x) || n.sqrMagnitude < 0.5f) { sound = false; break; }
            Check(mesh.vertexCount > 400 && sound && s.GetComponentsInChildren<BoxCollider>().Length > 3, def.name + " raises " + s.Form + " (" + mesh.vertexCount + " verts)");
            Check(box.max.y <= s.Top && reach < s.Radius + 45f, def.name + " " + s.Form + " keeps to its bounds (" + box.max.y.ToString("0") + " of " + s.Top + " high, " + reach.ToString("0") + " of " + s.Radius + " wide)");
            if (!was) s.Lower();
        }

        // The line: always above ground, never too steep, round every town.
        float steep = 0f, low = float.MaxValue, high = 0f;
        int through = 0;
        for (int i = 0; i < surf.Rail.Points; i++)
        {
            Vector3 a = surf.Rail.Point(i), b = surf.Rail.Point(i + 1);
            Vector2 d = surf.Flat(new Vector2(b.x - a.x, b.z - a.z));
            steep = Mathf.Max(steep, Mathf.Abs(b.y - a.y) / Mathf.Max(1f, d.magnitude));
            float land = surf.HeightAt(origin + a);
            low = Mathf.Min(low, a.y - land); high = Mathf.Max(high, a.y - land);
            if (surf.TownAt(origin + a, 10f) != null || surf.SiteAt(origin + a, 6f) != null || surf.LandmarkAt(origin + a, 0f) != null) through++;
        }
        Debug.Log("SMOKE info " + def.name + ": line " + (surf.Rail.Length / 1000f).ToString("0.0") + " km, " + low.ToString("0") + " to " + high.ToString("0") + " m up, grade " + steep.ToString("0.00"));
        Check(surf.Rail.Length > surf.Loop * 0.8f && low > 10f && steep < 0.2f, def.name + " railway runs clear of the ground");
        Check(through == 0, def.name + " railway goes round everything (" + through + " points don't)");
        var line = surf.Rail.Stretches[surf.Rail.Stretches.Count / 2];
        bool stood = line.Raised;
        var lay = line.Raise();
        while (lay.MoveNext()) { }
        Check(line.transform.GetComponent<MeshFilter>().sharedMesh.vertexCount > 200 && line.transform.childCount > 5, def.name + " builds a stretch of line");
        if (!stood) line.Lower();

        // Animals where there should be, standing on the ground, and none where there shouldn't.
        Check(surf.Fauna == null == dead, def.name + (dead ? " is empty" : " has wildlife"));
        if (surf.Fauna != null)
        {
            Vector3 me = surf.Capital.transform.position + new Vector3(surf.Capital.Radius + 700f, 5f, 0f);
            for (int i = 0; i < 400; i++) surf.Fauna.Tick(me, 10f, 0.05f);
            Check(surf.Fauna.Out > 0, def.name + " herds turn up (" + surf.Fauna.Out + ")");
        }
        surf.Verge.Tick(origin + new Vector3(0f, surf.HeightAt(origin) + 2f, 0f), true, 999);
        int grown = 0;
        foreach (var f in surf.Verge.GetComponentsInChildren<MeshFilter>()) if (f.sharedMesh != null && f.sharedMesh.vertexCount > 0) grown++;
        Check(grown > 5, def.name + " has something underfoot (" + grown + " patches)");
        surf.Verge.Tick(origin, false, 0);

        // Charting survives being saved.
        var gm = GameManager.Instance;
        int before = surf.Finds.Seen, credits = Progression.Credits;
        var site = surf.Sites[surf.Sites.Count - 1];
        var there = origin + new Vector3(site.Home.x, site.Ground, site.Home.y);
        if (!surf.Finds.Known(site)) { surf.Finds.Look(gm, there); surf.Finds.Look(gm, there); }
        Check(surf.Finds.Known(site) && surf.Finds.Seen > before && Progression.Credits > credits, def.name + " pays for finding " + site.Name);
        var again = Explorer.Create(surf, def);
        Check(again.Seen == surf.Finds.Seen && again.Known(site) && again.Finds.Count < 230, def.name + " remembers what was found (" + again.Tally + ")");
        UnityEngine.Object.DestroyImmediate(again.gameObject);
        Campaign.SwapFlag("SEEN:" + def.name + ":", "0");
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
            if (f != Faction.Player) Check(ship.Veer < 0.001f, label + ": its engines push it straight");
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
