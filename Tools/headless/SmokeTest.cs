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

    // The editing itself: money, undo, mirror, paint, turning the ship round, and
    // a capital ship that stays quick to work on.
    static void CheckShipyard(GameManager gm)
    {
        int had = Progression.Credits;
        Progression.Refund(100000);
        var ship = new ShipBlueprint();
        for (int z = 1; z <= 3; z++) { ship.AddRaw(new Vector3Int(0, 0, z), new BlockDef(BlockType.Hull, 1, 0, z == 3 ? Shape.Wedge : Shape.Cube, 0)); ship.AddRaw(new Vector3Int(0, 0, -z), new BlockDef(BlockType.Hull)); }
        for (int x = -1; x <= 1; x += 2) { ship.AddRaw(new Vector3Int(x, 0, -2), new BlockDef(BlockType.Hull)); ship.AddRaw(new Vector3Int(x, 0, -3), new BlockDef(BlockType.Thruster)); }
        var edit = new YardEdit(ship);
        var draft = new YardEdit.Draft();
        System.Func<int> worth = () => Progression.Credits + Progression.CostOf(ship);
        string first = NetCodec.Encode(ship);
        int all = worth();
        var plate = new BlockDef(BlockType.Armor, 1, 0, Shape.Wedge, Turn.Find(new Vector3Int(1, 0, 0), Vector3Int.up));

        var top = Vector3Int.zero;
        var cells = new List<Vector3Int>();
        for (int x = 1; x <= 3; x++) cells.Add(top + new Vector3Int(x, 1, 0));
        edit.Place(draft, cells, plate);
        Check(!draft.Ok, "a row that touches nothing is refused");
        cells.Insert(0, top + Vector3Int.up);
        edit.Mirror = true;
        edit.Place(draft, cells, plate);
        Check(draft.Ok && draft.cells.Count == 7 && draft.cost == 7 * Progression.CostOf(plate) && edit.Do(draft), "a mirrored row is priced and placed");
        Check(ship.Blocks[top + new Vector3Int(2, 1, 0)].turn == plate.turn && Turn.Nose(ship.Blocks[top + new Vector3Int(-2, 1, 0)].turn).x == -1, "the other wing is a mirror image");
        Check(worth() == all, "what is spent is in the ship");

        int steel = 1;
        edit.Paint(draft, new List<Vector3Int> { top + new Vector3Int(1, 1, 0) }, new BlockDef(BlockType.Hull, 1, steel, Shape.Cube, 0), false);
        Check(edit.Do(draft) && draft.cells.Count == 2 && ship.Blocks[top + new Vector3Int(-1, 1, 0)].mat == steel && ship.Blocks[top + new Vector3Int(1, 1, 0)].shape == Shape.Wedge
              && ship.Blocks[top + new Vector3Int(1, 1, 0)].type == BlockType.Armor, "paint changes the material and nothing else, on both sides");
        edit.Paint(draft, new List<Vector3Int> { top + new Vector3Int(3, 1, 0) }, new BlockDef(BlockType.Hull), true);
        Check(edit.Do(draft) && draft.cost == -2 * Progression.CostOf(plate) && worth() == all, "swap gives back the difference");
        edit.Take(draft, new List<Vector3Int> { top + Vector3Int.up });
        Check(draft.cells.Count == 7 && edit.Do(draft) && worth() == all && NetCodec.Decode(NetCodec.Encode(ship)).Blocks.Count == ship.Blocks.Count, "what hung on a block goes with it, and is paid back");
        edit.Take(draft, new List<Vector3Int> { Vector3Int.zero });
        Check(!draft.Ok, "the core can't be taken off");

        // Trim and turning count as edits too.
        string before = NetCodec.Encode(ship);
        edit.Trim(new Vector3Int(3, 0, 0), 50, 0, true);
        edit.Trim(new Vector3Int(5, 0, 0), 80, -20, true);
        edit.EndDrag();
        Check(ship.Yaw == 80 && edit.Undo() == "" && ShipPresets.Same(ship, NetCodec.Decode(before)) && !ship.Trimmed, "a slider drag is one thing to undo");
        Vector3Int engine = Vector3Int.zero;
        foreach (var kv in ship.Blocks) if (kv.Value.type == BlockType.Thruster && kv.Key.x > 0) engine = kv.Key;
        if (engine.x > 0)
        {
            edit.TiltEngine(engine, 1, 1);
            int y1, p1, y2, p2;
            Tilt.Read(ship.Blocks[engine].turn, out y1, out p1);
            Tilt.Read(ship.Blocks[YardEdit.Across(engine)].turn, out y2, out p2);
            Check(y1 == 1 && y2 == -1 && p1 == 1 && p2 == 1, "mirrored engines tilt together");
            edit.Reset();
            Check(ship.Blocks[engine].turn == 0 && ship.Blocks[YardEdit.Across(engine)].turn == 0, "reset straightens them");
        }
        int was = ship.Blocks.Count;
        float mass = ship.Weigh().mass;
        string square = NetCodec.Encode(ship);
        edit.TurnShip(true);
        bool still = ship.Blocks.Count == was && Mathf.Abs(ship.Weigh().mass - mass) < 0.01f;
        ship.PruneDisconnected();
        Check(still && ship.Blocks.Count == was && !ShipPresets.Same(ship, NetCodec.Decode(square)), "the whole ship turns in one piece");
        for (int i = 0; i < 3; i++) edit.TurnShip(true);
        Check(ShipPresets.Same(ship, NetCodec.Decode(square)), "four quarter turns come home");
        edit.TurnShip(true); edit.TurnShip(false);
        Check(ShipPresets.Same(ship, NetCodec.Decode(square)), "left undoes right");

        string last = NetCodec.Encode(ship);
        int steps = 0;
        while (edit.CanUndo && edit.Undo() == "") steps++;
        Check(steps > 8 && ShipPresets.Same(ship, NetCodec.Decode(first)) && Progression.CostOf(ship) == Progression.CostOf(NetCodec.Decode(first)) && worth() == all, "undo goes all the way back, credits too (" + steps + " steps)");
        while (edit.CanRedo && edit.Redo() == "") steps--;
        Check(steps == 0 && ShipPresets.Same(ship, NetCodec.Decode(last)) && worth() == all, "and redo all the way forward");
        // Money spent elsewhere since: it says so and changes nothing.
        edit.Mirror = false;
        edit.Place(draft, new List<Vector3Int> { top + Vector3Int.up }, plate);
        edit.Do(draft);
        edit.Undo();
        Progression.TrySpend(Progression.Credits);
        Check(edit.Redo() != "" && !ship.Blocks.ContainsKey(top + Vector3Int.up) && Progression.Credits == 0, "nothing is built on credit");
        edit.Place(draft, new List<Vector3Int> { top + Vector3Int.up }, plate);
        Check(!draft.Ok && !edit.Do(draft), "nor placed");
        Progression.Refund(100000);

        // Lopsided on purpose: both cures, and plain words when neither can work.
        var odd = new ShipBlueprint();
        for (int z = 1; z <= 5; z++) odd.TryAdd(new Vector3Int(0, 0, -z), new BlockDef(BlockType.Hull));
        for (int y = 1; y <= 3; y++) odd.TryAdd(new Vector3Int(0, y, -3), new BlockDef(BlockType.Hull));
        var trim = new YardEdit(odd);
        Check(trim.LineUp().Length > 0 && !trim.CanUndo, "no engine: lining up says so");
        odd.TryAdd(new Vector3Int(0, 0, -6), new BlockDef(BlockType.Thruster));
        Check(!odd.Weigh().Straight && trim.LineUp() == "" && odd.Weigh().Straight && trim.Undo() == "" && !odd.Trimmed, "line up the nose, and undo it");
        Check(trim.ShiftWeight() == "" && odd.Weigh().Straight, "shift the weight");

        // Every shape lands with a face against what it was put on.
        foreach (Shape s in System.Enum.GetValues(typeof(Shape)))
            foreach (var f in new[] { Vector3Int.up, Vector3Int.down, Vector3Int.left, Vector3Int.right, new Vector3Int(0, 0, 1), new Vector3Int(0, 0, -1) })
            {
                int t = ShipBuilder.Smart(s, f, Vector3.zero, new Vector3(3f, 2f, 5f));
                if (s != Shape.Cube && Turn.Top(t) != f && Turn.Nose(t) != f && Turn.Right(t) != f && !(s == Shape.Arch && f.y == 0)) Check(false, s + " faces nowhere on " + f);
            }

        string bar = Hotbar.Write();
        Hotbar.Read("3.1.0.0,1.1.2.3,junk|1|2,2,5,999");
        Check(Hotbar.At == 1 && Hotbar.Hand.shape == (Shape)3 && Hotbar.Recent.Count == 2 && Hotbar.Slot(2).type == BlockType.Steering, "a hotbar is read back, rubbish and all");
        Hotbar.Read(bar);

        // Limits are said before anything is placed.
        edit.Place(draft, new List<Vector3Int> { new Vector3Int(0, 0, 31) }, new BlockDef(BlockType.Hull));
        Check(!draft.Ok, "nothing out of the core's reach");
        var guns = new List<Vector3Int>();
        for (int i = 0; i <= ShipBlueprint.MaxTurrets; i++) guns.Add(new Vector3Int(1 + i, 1, -2));
        edit.Place(draft, guns, new BlockDef(BlockType.Turret));
        Check(draft.no.Contains("turrets"), "one turret too many is refused in words (" + draft.no + ")");

        var legless = new ShipBlueprint();
        legless.TryAdd(new Vector3Int(0, 0, -1), new BlockDef(BlockType.Thruster));
        var fit = new YardEdit(legless);
        Check(!legless.HasLanding && fit.FitLanding() == "" && legless.HasLanding && fit.Undo() == "" && !legless.HasLanding && fit.Redo() == "" && legless.HasLanding, "the yard fits landing gear, and it can be undone");
        var bare = new YardEdit(new ShipBlueprint());
        bare.TurnShip(true);
        Check(!bare.CanUndo, "turning a ship that looks the same from every side is no step to undo");
        fit.Trim(new Vector3Int(10, 0, 0), 0, 0, true);
        fit.TurnShip(true);
        fit.Undo();
        fit.Trim(new Vector3Int(20, 0, 0), 0, 0, true);
        Check(!fit.CanRedo && fit.Undo() == "" && legless.Ballast.x == 10, "a slider let go of by something else is a step of its own");

        // Small ships on a full shelf can't all be swapped for the biggest: a save code couldn't carry them.
        string keptShips = ShipShelf.Text;
        while (ShipShelf.All.Count > 0) ShipShelf.Remove(0);
        var small = NetCodec.Decode("SC1:0.0.-1.3.1;0.-1.0.18.1;");
        for (int i = 0; i < ShipShelf.Most; i++) ShipShelf.Add("SMALL", small);
        var grand = new ShipBlueprint();
        for (int i = 1; grand.Blocks.Count < ShipBlueprint.MaxBlocks; i++)
            grand.TryAdd(new Vector3Int(i % 20 - 10, i / 400, i / 20 % 20), new BlockDef(i % 3 == 0 ? BlockType.Armor : BlockType.Hull, 1 + i % 3, i % Mats.Count, (Shape)(i % Shapes.Count), i * 7 % Turn.Count));
        int swapped = 0;
        for (int i = 0; i < ShipShelf.Most; i++) if (ShipShelf.Replace(i, grand)) swapped++;
        var carried = SaveData.Decode(new SaveData { shelf = ShipShelf.Text, ship = NetCodec.Encode(grand) }.Encode());
        Check(swapped > 4 && swapped < ShipShelf.Most && carried != null && carried.shelf == ShipShelf.Text, "the fullest shelf still fits a save code (" + swapped + " big ships)");
        ShipShelf.Text = keptShips;
        PlayerPrefs.SetString(ShipShelf.Key, keptShips);

        // A solid lump: only its outside is drawn, and what touches the core, until it is big enough for a skin.
        var lump = new ShipBlueprint();
        for (int i = 0; i < 125; i++) lump.AddRaw(new Vector3Int(i % 5 - 2, i / 5 % 5 - 2, i / 25 - 2), new BlockDef(BlockType.Hull));
        var lumpGo = new GameObject("Lump");
        var lb = lumpGo.AddComponent<ShipBuilder>();
        lb.Init(lump, gm.ViewCamera);
        int shell = lumpGo.transform.childCount;
        Check(lb.Skin == null && shell == 104, "what is shut in isn't drawn (" + shell + ")");
        lb.Edit.Take(draft, new List<Vector3Int> { new Vector3Int(1, 2, 1) });
        lb.Edit.Do(draft);
        Check(lumpGo.transform.childCount == shell, "a hole shows what was under it");
        lb.Edit.Undo();
        Check(lumpGo.transform.childCount == shell, "and filling it hides it again");
        var deck = new List<Vector3Int>();
        for (int i = 0; i < 25; i++) deck.Add(new Vector3Int(i % 5 - 2, 3, i / 5 - 2));
        lb.Edit.Place(draft, deck, new BlockDef(BlockType.Hull));
        Check(lb.Edit.Do(draft) && lump.Big && lb.Skin != null && lumpGo.transform.childCount == 1, "a ship grown big is drawn in one skin");
        lb.Edit.Undo();
        Check(lb.Skin == null && lumpGo.transform.childCount == shell, "and in blocks again when it shrinks");
        UnityEngine.Object.DestroyImmediate(lumpGo);

        // A capital ship: 58 long, 1,160 blocks.
        var big = new ShipBlueprint();
        for (int z = -30; z < 28; z++)
            for (int x = -2; x <= 2; x++)
                for (int y = 0; y < 4; y++) big.AddRaw(new Vector3Int(x, y, z), new BlockDef(z == -30 ? BlockType.Thruster : BlockType.Hull));
        var go = new GameObject("Big");
        go.transform.position = Carrier.Instance.YardCenter;
        var b = go.AddComponent<ShipBuilder>();
        var clock = System.Diagnostics.Stopwatch.StartNew();
        b.Init(big, gm.ViewCamera);
        long open = clock.ElapsedMilliseconds;
        int drawn = go.GetComponentsInChildren<Renderer>().Length;
        Check(big.Blocks.Count == 1160 && b.Skin != null && drawn < 300 && go.GetComponentsInChildren<Collider>().Length == 0, "a big ship is drawn in " + drawn + " pieces, with no colliders");
        Check((gm.ViewCamera.transform.position - go.transform.position).magnitude < 28.1f, "the camera stays in the yard's clear air");
        Vector3Int cell, face;
        Vector3 at;
        var down = new Ray(go.transform.TransformPoint(new Vector3(1.2f, 60f, 7.1f)), Vector3.down);
        Check(b.Aim(down, out cell, out face, out at) && cell == new Vector3Int(1, 3, 7) && face == Vector3Int.up, "the pointer finds the block under it");
        Check(!b.Aim(new Ray(go.transform.TransformPoint(new Vector3(40f, 60f, 7f)), Vector3.down), out cell, out face, out at), "and misses past the edge");
        clock.Restart();
        for (int i = 0; i < 10000; i++) b.Aim(down, out cell, out face, out at);
        float aim = clock.ElapsedMilliseconds / 10f;
        var one = new List<Vector3Int> { new Vector3Int(0, 4, 5) };
        clock.Restart();
        for (int i = 0; i < 20; i++) { b.Edit.Place(draft, one, new BlockDef(BlockType.Hull)); b.Edit.Do(draft); b.Skin.Finish(); b.Edit.Take(draft, one); b.Edit.Do(draft); b.Skin.Finish(); }
        float each = clock.ElapsedMilliseconds / 40f;
        int verts = b.Skin.Vertices;
        b.Edit.Take(draft, new List<Vector3Int> { new Vector3Int(1, 3, 7) });
        b.Edit.Do(draft);
        b.Skin.Finish();
        Check(b.Skin.Vertices != verts, "a hole in a big hull shows");
        b.Edit.Undo();
        b.Skin.Finish();
        Check(b.Skin.Vertices == verts, "and is gone when it is filled");
        var skin = b.Skin;
        b.Edit.Trim(new Vector3Int(0, 0, 5), 100, 0);
        Check(b.Skin == skin && b.Edit.Undo() == "" && !big.Trimmed, "the slider doesn't draw a big hull again at every step");
        Debug.Log("SMOKE info big ship: opens in " + open + " ms, an edit " + each + " ms, pointing " + aim + " us");
        Check(each < 12f, "an edit to a 1,160-block ship is quick (" + each + " ms)");
        UnityEngine.Object.DestroyImmediate(go);

        Progression.TrySpend(Progression.Credits);
        Progression.Refund(had);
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
        for (int i = 0; i < NetSession.MaxPlayers; i++)
        {
            Vector3 mine = Carrier.Instance.RespawnOf(i);
            Check(!Physics.CheckSphere(mine, 5.5f), "launch point " + (i + 1) + " is clear");
            for (int k = 0; k < i; k++) Check((Carrier.Instance.RespawnOf(k) - mine).magnitude > 13f, "and " + (k + 1) + " doesn't start inside it");
        }
        Check(!Physics.CheckBox(o + new Vector3(-24f, -2f, -38f), new Vector3(9f, 6f, 20f))
              && !Physics.CheckBox(o + new Vector3(-24f, -2f, 18f), new Vector3(9f, 6f, 20f)), "both hangar bays are open");
        Check(Physics.Raycast(o + new Vector3(-24f, -2f, -38f), Vector3.down, 9f), "the hangar has a floor");
        foreach (var post in NpcData.Posts)
            if (post.anchor == "CARRIER")
                Check(!Physics.CheckSphere(o + post.offset, 8f), "room on the carrier for " + post.who);
    }

    static void CheckMusic(GameManager gm)
    {
        var music = UnityEngine.Object.FindObjectOfType<Music>();
        Check(music != null && gm.MusicKey == "MENU", "music is there, and the menu has its own");
        if (music == null) return;
        Call(music, "Awake");
        for (int i = 0; i < 4000 && !music.Has(Score.Layer.Calm); i++) Call(music, "Update");
        var clip = music.GetComponents<AudioSource>()[0].clip;
        Check(music.Playing == "MENU" && clip != null && clip.channels == 2 && clip.samples == Score.Frames(Score.Find("MENU"), Score.Layer.Calm),
              "the menu theme bakes a slice at a time and plays");
        bool all = UnityEngine.Object.FindObjectOfType<Ambience>() != null;
        foreach (SFX.Id id in Enum.GetValues(typeof(SFX.Id))) { var c = SFX.Clip(id, 0); all &= c != null && c.length > 0.05f && c.channels == 1; }
        Check(all && !SFX.Warm(), "every sound effect is ready before the music starts");
        float was = GameSettings.Music;
        GameSettings.Music = 0.25f;
        Check(Mathf.Approximately(PlayerPrefs.GetFloat("vol_music", -1f), 0.25f), "the music volume is remembered");
        GameSettings.Music = was;
    }

    // Left half way, a mission goes on from there; RESTART forgets it.
    static void CheckCheckpoint()
    {
        var c = Campaign.Instance;
        int i = 0;
        while (StoryData.At(i).objectives.Length < 4) i++;
        string key = "AT:" + StoryData.At(i).code + ":";
        Campaign.SwapFlag(key, "2");
        int step = Campaign.Checkpoint(i);
        c.Select(i);
        Check(step > 0 && c.Stage == StoryData.At(i).objectives[step], "a mission goes on from its checkpoint (step " + (step + 1) + ")");
        c.Select(i, true);
        Check(c.Stage == StoryData.At(i).objectives[0] && Campaign.Checkpoint(i) == 0, "restarting forgets the checkpoint");

        // Every flight starts in space: shot down or resumed half way, a step on a world has to say which.
        var progress = typeof(Campaign).GetMethod("StageProgress", BindingFlags.Instance | BindingFlags.NonPublic);
        string lost = "";
        for (int n = 0; n < StoryData.MissionCount; n++)
            foreach (var o in StoryData.At(n).objectives)
            {
                Vector3 at;
                if (o.zone == "SPACE") continue;
                var world = Array.Find(GameManager.Instance.PlanetDefs, p => p.name == o.zone);
                if (!c.TryMarker(o, out at) || at != world.spacePos || (string)progress.Invoke(c, new object[] { o }) != "Travel to " + o.zone) lost += " " + StoryData.At(n).code;
            }
        Check(lost == "", "steps on a world are marked from space" + lost);

        // Left on the last question, the answer is no.
        int asks = 0;
        while (StoryData.At(asks).endChoice == null || StoryData.At(asks).endChoice.noFlag.Length == 0) asks++;
        var ask = StoryData.At(asks).endChoice;
        int xp = PlayerPrefs.GetInt("prog_xp"), cr = PlayerPrefs.GetInt("prog_credits"), far = PlayerPrefs.GetInt("campaign");
        Campaign.ClearFlag(ask.yesFlag);
        Campaign.ClearFlag(ask.noFlag);
        c.Select(asks);
        Call(c, "CompleteMission");
        c.Stop();
        Check(Campaign.HasFlag(ask.noFlag) && !Campaign.HasFlag(ask.yesFlag), "walking out on a question counts as no");
        Campaign.ClearFlag(ask.noFlag);
        PlayerPrefs.SetInt("prog_xp", xp); PlayerPrefs.SetInt("prog_credits", cr); PlayerPrefs.SetInt("campaign", far);
        Progression.Reload();
    }

    static object CallStatic(Type t, string name, params object[] args)
    {
        var m = t.GetMethod(name, BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
        if (m == null) throw new Exception(t.Name + " has no static " + name);
        return m.Invoke(null, args);
    }

    // Warships: the order they come apart in, room round them, and somewhere to be.
    static void CheckFleet(GameManager gm)
    {
        for (int size = 0; size < 3; size++)
        {
            string n = Warship.Classes[size];
            var w = Warship.Create(gm.Space, "TEST", size, Faction.Enemy, new Vector3(0f, 9000f, 0f), Quaternion.identity);
            Physics.SyncTransforms();
            Check(w.Total(Warship.Kind.Shield) == size + 1 && w.Total(Warship.Kind.Turret) >= 3 && w.Reactor != null, n + " has her parts (" + w.Parts.Count + ")");
            Check(!w.Wound(w.Reactor, 9999f) && w.Reactor.Left01 == 1f, n + ": nothing hurts the reactor while a generator stands");
            int buried = 0, inside = 0;
            foreach (var p in w.Parts)
            {
                // Something must be able to reach it from outside: try a ring of ways in.
                bool seen = false;
                for (int i = 0; i < 64 && !seen; i++)
                {
                    Vector3 d = UnityEngine.Random.onUnitSphere;
                    RaycastHit hit;
                    if (Physics.Raycast(p.Middle + d * 300f, -d, out hit, 320f) && hit.collider.GetComponent<Warship.Part>() == p) seen = true;
                }
                if (!seen) buried++;
                for (int yaw = 0; yaw < 360 && p.kind == Warship.Kind.Turret; yaw += 180)
                {
                    p.house.localRotation = Quaternion.Euler(0f, yaw, 0f);
                    if (Physics.CheckSphere(p.guns.TransformPoint(new Vector3(4.2f, 0f, 30f)), 0.6f)) { inside++; Debug.Log("SMOKE info " + n + " warship gun at " + p.transform.position + " yaw " + yaw); }
                }
            }
            Check(buried == 0, n + ": every part can be hit (" + buried + " can't)");
            Check(inside == 0, n + ": no gun fires from inside something (" + inside + ")");
            bool died = true;
            foreach (var p in w.Parts) if (p.kind == Warship.Kind.Shield) died &= w.Wound(p, 9999f);
            Check(died && !w.Shielded && w.Open(w.Reactor) && w.Wound(w.Reactor, 9999f), n + ": generators, then the reactor");
            Vector3 round = Warship.Round(w.transform.position + w.transform.right * 200f, w.transform.position - w.transform.right * 200f);
            Check((round - w.transform.position).magnitude > w.Beam + 30f, n + ": raiders steer round her");
            Check(Warship.Round(new Vector3(3000f, 9000f, 0f), Vector3.zero) == Vector3.zero, n + ": and take no notice from afar");
            Warship.Clear();
        }
        Check(Warship.Live.Count == 0, "warships clear away");

        // A friend who arrives late builds the same battle from the runner's news.
        FleetBattle.Begin(gm, 1, new Vector3(0f, 9000f, 0f), 30f);
        var gone = FleetBattle.Enemy.Parts[0];
        FleetBattle.Enemy.Darken(gone);
        FleetBattle.Enemy.Parts[1].hp *= 0.5f;
        string called = FleetBattle.Enemy.Called, by = FleetBattle.Friend.Called;
        float half = FleetBattle.Enemy.Parts[1].hp;
        var news = BattleNews.Read(((BattleNews)CallStatic(typeof(FleetBattle), "Now")).Write().Split('|'));
        FleetBattle.Clear();
        CallStatic(typeof(FleetBattle), "Follow", gm, news);
        Check(FleetBattle.On && FleetBattle.Enemy.Called == called && FleetBattle.Friend.Called == by && FleetBattle.Enemy.Parts[0].Dead &&
              Mathf.Abs(FleetBattle.Enemy.Parts[1].hp - half) < 0.2f && (FleetBattle.Enemy.transform.position - new Vector3(0f, 9000f, 0f)).magnitude < 0.1f, "a friend who comes late finds the battle as it stands");
        news.battle += 1000;
        news.over = true;
        CallStatic(typeof(FleetBattle), "Follow", gm, news);
        Check(!FleetBattle.On, "and drops an old one when a newer one is already over");
        FleetBattle.Fresh();
        int bad = 0;
        for (int i = 0; i < 200; i++)
        {
            Vector3 at = FleetBattle.Site(gm, gm.Home, new System.Random(i));
            float far = (at - gm.Home).magnitude;
            if (!gm.OpenSky(at, 700f) || far > 3100f) bad++;
        }
        Check(bad == 0, "a battle always has open sky, within reach (" + bad + " bad)");
        Check(FleetBattle.ClassFor(1, 0) == 0 && FleetBattle.ClassFor(1, 6) == 2 && FleetBattle.ClassFor(12, 0) == 2, "bigger ships as the pilot gets better");
        string flags = PlayerPrefs.GetString("campaign_flags"), bag = PlayerPrefs.GetString(Crafting.Key);
        PlayerPrefs.SetInt("fleet_wins", 6);
        Campaign.ResetPilot();
        Check(PlayerPrefs.GetInt("fleet_wins", 0) == 0, "a pilot who starts over meets a frigate first");
        PlayerPrefs.SetString("campaign_flags", flags);
        PlayerPrefs.SetString(Crafting.Key, bag);
        Campaign.Reload();
        Crafting.Reload();
    }

    // The warships a story mission stages: room round each, damage that lasts, and
    // no way to hurt her before her step.
    static void CheckToldFleet(GameManager gm)
    {
        int told = 0;
        foreach (var act in StoryData.Acts)
            foreach (var m in act.missions)
                foreach (var o in m.objectives)
                {
                    if (o.capital < 0) continue;
                    told++;
                    if (o.zone != "SPACE") continue; // CheckHover
                    Vector3 at = o.offset;
                    if (o.anchor == "CARRIER") at += gm.Home;
                    else foreach (var def in gm.PlanetDefs) if (def.name == o.anchor) at += def.spacePos;
                    Vector3 friend = at + Quaternion.Euler(0f, o.heading, 0f) * FleetBattle.Abeam(o.capital);
                    Check(gm.OpenSky(at, 450f) && gm.OpenSky(friend, 450f), m.code + ": " + o.boss + " and " + o.consort + " have open sky");
                }
        Check(told == 3, "three missions stage a warship (" + told + ")");

        Vector3 far = new Vector3(0f, 9000f, 0f);
        FleetBattle.Forget();
        FleetBattle.Stage(gm, "TEST", 1, "FRIEND", 0, far, 90f);
        var w = FleetBattle.Enemy;
        var gen = w.Parts.Find(p => p.kind == Warship.Kind.Shield);
        w.Shut = true;
        Check(!w.Wound(gen, 9999f) && !FleetBattle.On, "a story warship can't be hurt before her step");
        w.Shut = false;
        Check(FleetBattle.Bite(1f) == 4f && FleetBattle.Bite(9f) == 9f, "a small gun still bites on a story warship");
        Check(FleetBattle.Staged("TEST") && FleetBattle.On && w.Wound(gen, 9999f), "and can once it comes");
        FleetBattle.Words(gm);
        FleetBattle.Clear();
        FleetBattle.Stage(gm, "TEST", 1, "FRIEND", 0, far, 90f);
        w = FleetBattle.Enemy;
        Check(w.Up(Warship.Kind.Shield) == 1 && w.Reactor.Left01 == 1f, "her damage is still there for a pilot who comes back");
        FleetBattle.Forget();
        FleetBattle.Stage(gm, "TEST", 1, "FRIEND", 0, far, 90f);
        Check(FleetBattle.Enemy.Up(Warship.Kind.Shield) == 2, "and gone when the mission is flown again");
        FleetBattle.Clear();
        FleetBattle.Forget();
        var hard = Warship.Create(gm.Space, "HARD", 1, Faction.Enemy, far, Quaternion.identity, 2f);
        Check(hard.Reactor.max == 2f * w.Reactor.max, "a tougher warship leaves the story's alone");
        Warship.Clear();
        Check(Warship.Live.Count == 0 && !FleetBattle.Staged("TEST"), "a story battle clears away");
    }

    // Over a world: both hulls clear of the ground, streets and roofs, under the clouds.
    static void CheckHover(PlanetDef def, SurfaceWorld surf)
    {
        foreach (var act in StoryData.Acts)
            foreach (var m in act.missions)
                foreach (var o in m.objectives)
                {
                    if (o.capital < 0 || o.zone != def.name) continue;
                    Vector3 at = FleetBattle.Hover(surf, o.offset, o.capital, o.heading), abeam = Quaternion.Euler(0f, o.heading, 0f) * FleetBattle.Abeam(o.capital);
                    Vector3 along = Quaternion.Euler(0f, o.heading, 0f) * Vector3.forward;
                    float room = 1e9f;
                    for (int i = -5; i <= 5; i++)
                        for (int k = 0; k < 2; k++)
                        {
                            Vector3 p = at + along * (i * 45f) + abeam * k;
                            room = Mathf.Min(room, p.y - surf.Center.y - surf.FloorAt(p));
                        }
                    Check(room > 60f, m.code + ": " + o.boss + " hangs clear of " + def.name + " (" + room.ToString("0") + " m)");
                    Check(at.y - surf.Center.y < SurfaceWorld.CloudTop - 120f, m.code + ": and below its clouds");
                }
    }

    // The ship you walk through: every slice builds, and a body the pilot's size
    // gets from the bay to both couplings and up to the bridge on its own feet.
    static void CheckDecks(GameManager gm)
    {
        var decks = Interior.Begin(new Vector3(0f, 12000f, 0f));
        int slices = 0;
        while (decks.Step() && slices < 50) slices++;
        decks.gameObject.SetActive(true);
        Check(decks.Ready && slices >= Interior.Rooms.Length, "the decks build in slices (" + slices + ")");
        var leaves = new System.Collections.Generic.List<GameObject>();
        foreach (Transform t in decks.transform) if (t.name == "Leaf") leaves.Add(t.gameObject);
        Check(leaves.Count == Interior.Ways.Length * 2, "every door has two leaves");
        foreach (var c in decks.GetComponentsInChildren<CapsuleCollider>()) c.enabled = false; // the guards
        Physics.SyncTransforms();

        // With the doors shut nothing gets out of the bay; the bulkhead is one of them.
        foreach (var w in Interior.Ways)
        {
            Vector3 way = w.across ? Vector3.forward : Vector3.right, at = decks.At(w.at + Vector3.up * 1.2f);
            Check(Physics.Raycast(at - way * 1.5f, way, 3f, 1), "door " + w.a + "-" + w.b + " shuts");
        }
        foreach (var l in leaves) l.SetActive(false);
        // Nowhere to fall out of: floor, ceiling and four walls round every room.
        int holes = 0;
        foreach (var r in Interior.Rooms)
            foreach (var d in new[] { Vector3.up, Vector3.down, Vector3.left, Vector3.right, Vector3.back })
                for (int i = 0; i < 12; i++)
                {
                    var p = new Vector3(UnityEngine.Random.Range(r.min.x + 0.4f, r.max.x - 0.4f), 0f, UnityEngine.Random.Range(r.min.z + 0.4f, r.max.z - 0.4f));
                    p.y = UnityEngine.Random.Range(Interior.Deck(p) + 0.3f, r.max.y - 0.3f);
                    if (!Physics.Raycast(decks.At(p), d, 200f, 1)) holes++;
                }
        Check(holes == 0, "no way out of the decks but the hatch (" + holes + " gaps)");

        var go = new GameObject("Smoke legs") { layer = 2 };
        go.transform.position = decks.At(new Vector3(-7f, 0.2f, -20f));
        var legs = go.AddComponent<CharacterController>();
        legs.height = 1.75f; legs.radius = 0.32f; legs.center = Vector3.up * 0.9f; legs.slopeLimit = 58f; legs.stepOffset = 0.5f;
        System.Func<Vector3, float, bool> walk = (to, within) =>
        {
            for (int i = 0; i < 1500; i++)
            {
                Vector3 gap = decks.At(to) - go.transform.position;
                gap.y = 0f;
                if (gap.magnitude < within) return true;
                legs.Move((gap.normalized * 4.6f + Vector3.down * 6f) / 50f);
            }
            return false;
        };
        Check(walk(new Vector3(0f, 0f, -4f), 0.5f) && walk(new Vector3(0f, 0f, 30f), 0.5f), "from the ship to the junction on foot");
        Check(walk(new Vector3(-9f, 0f, 30f), 0.6f) && walk(new Vector3(-12f, 0f, 26.6f), 0.6f) && walk(new Vector3(-19.5f, 0f, 27f), 0.6f) && walk(Interior.Couplings[0], 1.4f), "the engine room's coupling can be walked to");
        Check(walk(new Vector3(-19.5f, 0f, 27f), 0.6f) && walk(new Vector3(-12f, 0f, 26.6f), 0.6f) && walk(new Vector3(-9f, 0f, 30f), 0.6f) && walk(new Vector3(0f, 0f, 30f), 0.5f)
              && walk(new Vector3(9f, 0f, 30f), 0.6f) && walk(new Vector3(10f, 0f, 32.5f), 0.6f) && walk(new Vector3(15.5f, 0f, 32.5f), 0.6f) && walk(Interior.Couplings[1], 1.4f), "the cabins' coupling can be walked to");
        Check(walk(new Vector3(15.5f, 0f, 32.5f), 0.6f) && walk(new Vector3(10f, 0f, 32.5f), 0.6f) && walk(new Vector3(9f, 0f, 30f), 0.6f) && walk(new Vector3(0f, 0f, 30f), 0.5f) && walk(new Vector3(0f, 0f, 78f), 0.5f), "through the bulkhead and down the hall");
        Check(walk(new Vector3(0f, 0f, 92f), 0.5f) && Mathf.Abs(go.transform.position.y - decks.At(Vector3.up * Interior.Upper).y) < 0.2f, "up the stair to the bridge deck");
        Check(walk(new Vector3(2.4f, 0f, 98f), 0.6f) && walk(new Vector3(2.4f, 0f, 104f), 0.6f) && walk(Interior.Captain, 2.8f), "to the captain");
        Check(walk(new Vector3(2.4f, 0f, 104f), 0.6f) && walk(new Vector3(2.4f, 0f, 98f), 0.6f) && walk(new Vector3(0f, 0f, 90f), 0.6f) && walk(new Vector3(0f, 0f, -4f), 0.6f) && walk(new Vector3(-7f, 0f, -20f), 0.6f), "and all the way back to the ship");
        UnityEngine.Object.DestroyImmediate(go);
        UnityEngine.Object.DestroyImmediate(decks.gameObject);

        Vector3 berth = FleetBattle.Site(gm, gm.Home, new System.Random(63));
        Check(gm.OpenSky(berth, 600f), "she stands in open sky, " + (berth - gm.Home).magnitude.ToString("0") + " m out");
        var hull = Warship.Create(gm.Space, "TEST", 1, Faction.Ally, new Vector3(0f, 9000f, 0f), Quaternion.identity);
        hull.Turn(Faction.Enemy);
        hull.Reactor.hp = 0f;
        bool fell = true;
        foreach (var kind in new[] { Warship.Kind.Shield, Warship.Kind.Engine })
            foreach (var p in hull.Parts) if (p.kind == kind) fell &= hull.Wound(p, 9999f);
        Check(fell && !hull.Open(hull.Reactor) && !hull.Broken, "she can be stopped without being blown up");
        Warship.Clear();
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
            CheckFleet(gm);
            CheckToldFleet(gm);
            CheckDecks(gm);
            CheckYard();
            CheckWords();
            CheckShipyard(gm);
            CheckFields();
            CheckSpawns();
            CheckMusic(gm);
            CheckCheckpoint();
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
            CheckHullMeshes();
            BuildShip("default", (ShipBlueprint)CallStatic(typeof(GameManager), "DefaultPlayerBlueprint"), Faction.Ally);
            for (int mk = 1; mk <= 3; mk++)
            {
                BuildShip("npc mk" + mk, (ShipBlueprint)CallStatic(typeof(GameManager), "NPCBlueprint", mk), Faction.Enemy);
                BuildShip("heavy mk" + mk, (ShipBlueprint)CallStatic(typeof(GameManager), "HeavyBlueprint", mk), Faction.Enemy);
                BuildShip("legion mk" + mk, NpcData.LegionBlueprint(mk), Faction.Enemy);
                BuildShip("legion heavy mk" + mk, NpcData.LegionHeavyBlueprint(mk), Faction.Enemy);
                foreach (var key in new[] { "FOUNDRY", "ARDENT" })
                    BuildShip("boss " + key + " mk" + mk, NpcData.BossBlueprint(key, mk), Faction.Enemy);
                BuildShip("concord mk" + mk, NpcData.ConcordBlueprint(mk, false), Faction.Enemy);
                BuildShip("concord heavy mk" + mk, NpcData.ConcordBlueprint(mk, true), Faction.Ally);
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
                    all.TryAdd(new Vector3Int(z / 25, 0, z++ % 25), new BlockDef(t, mk));
            }
            Check(all.Blocks.Count == 1 + BlockDef.MaxType * 3, "catalogue hull has every part (" + all.Blocks.Count + ")");
            var catalogue = BuildShip("catalogue", all, Faction.Enemy);
            if (catalogue != null)
            {
                Check(catalogue.FieldMax == 0f, "enemies have no basic shield");
                Check(catalogue.ShieldMax > 0f, "shield pool from projectors");
                Check(catalogue.HasBlink && catalogue.HasFlip && catalogue.HasCharge && catalogue.HasDodge, "mk3 abilities detected");
            }

            var bare = new ShipBlueprint();
            bare.TryAdd(new Vector3Int(0, 0, -1), new BlockDef(BlockType.Thruster, 1));
            var mine = BuildShip("bare", bare, Faction.Player);
            Check(mine != null && mine.FieldMax == Progression.FieldHits(Progression.FieldLevel) && mine.Field01 == 1f && mine.ShieldMax == 0f, "every ship of the player's has a basic shield");
            CheckAim(mine, catalogue);
            CheckMissile();
            CheckCore(mine);
            CheckGear();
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
            CheckAdrift(gm);

            // Half its engines gone and it is told so; with one of four gone it flies on.
            var lame = BuildShip("lame", full.Clone(), Faction.Ally);
            var engines = gone.FindAll(c => full.Blocks[c].type == BlockType.Thruster);
            lame.Blueprint.Remove(engines[0]);
            Call(lame, "RebuildPhysics");
            bool still = !lame.Limps;
            for (int i = 1; i * 2 < engines.Count + 1 && i < engines.Count; i++) lame.Blueprint.Remove(engines[i]);
            Call(lame, "RebuildPhysics");
            Check(still && lame.Limps && lame.ThrusterCount > 0, "a ship knows when it only limps (" + lame.ThrusterCount + " of " + engines.Count + " engines)");
            UnityEngine.Object.DestroyImmediate(lame.gameObject);

            // The same rescue for a ship that flies on drives alone.
            var heavy = new ShipBlueprint();
            heavy.TryAdd(new Vector3Int(0, 1, 0), new BlockDef(BlockType.Hull));
            heavy.TryAdd(new Vector3Int(0, 0, -1), new BlockDef(BlockType.Hull));
            heavy.TryAdd(new Vector3Int(0, 0, -2), new BlockDef(BlockType.Drive));
            var stub = heavy.Clone();
            stub.Remove(new Vector3Int(0, 1, 0));
            stub.Remove(new Vector3Int(0, 0, -2));
            var adrift = BuildShip("adrift", stub, Faction.Ally);
            if (adrift != null)
            {
                Check(adrift.TryRepair(heavy) && adrift.ThrusterCount == 1, "a lost drive is put back first, too");
                UnityEngine.Object.DestroyImmediate(adrift.gameObject);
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
            foreach (var name in new[] { "StarshipCraft/World", "StarshipCraft/Giant", "StarshipCraft/Liquid", "StarshipCraft/Clouds", "StarshipCraft/Glow", "StarshipCraft/EntryCloud", "StarshipCraft/Gate", "StarshipCraft/Warp" })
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
                CheckLanding(gm, def, surf);
                CheckColossus(def, surf);
                CheckLodes(def, surf);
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
            Check(gates.Length == gm.PlanetDefs.Length + 2, "a gate per world, one at the carrier and one by the sun");
            CheckSun(gm, gates);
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
            CheckShapes();
            Physics.autoSimulation = false;
            CheckTrim();
            CheckCapitals(gm);
            CheckLegs();
            Physics.autoSimulation = true;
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

    // Everything any mission, contract, gate or battle uses is out of the sun's reach,
    // and so is every straight line between two such places.
    static void CheckSun(GameManager gm, Gate[] gates)
    {
        Check((Sun.Light - Quaternion.Euler(35f, -60f, 0f) * Vector3.forward).magnitude < 1e-4f && Vector3.Dot(-Sun.Centre.normalized, Sun.Light) > 0.9999f,
              "the sun hangs where the light comes from");

        var places = new System.Collections.Generic.List<Vector3> { gm.Home };
        foreach (var def in gm.PlanetDefs) places.Add(def.spacePos);
        for (int i = 0; i < gates.Length - 1; i++) places.Add(gates[i].transform.position);
        foreach (var poi in new[] { "SHATTER FIELD", "THE SPINDLE", "THE GRAVEYARD" })
        {
            Vector3 p;
            Check(gm.TryGetPoi(poi, out p), poi + " is on the map");
            places.Add(p);
        }
        var resolve = typeof(Campaign).GetMethod("ResolveAnchor", BindingFlags.Instance | BindingFlags.NonPublic);
        int story = 0;
        System.Action<Mission> Take = m =>
        {
            foreach (var o in m.objectives)
            {
                if (o.zone.Length > 0 && o.zone != "SPACE" || o.anchor.Length == 0) continue; // on the ground, or wherever the pilot is
                var args = new object[] { o.anchor, null };
                if (!(bool)resolve.Invoke(Campaign.Instance, args)) continue;
                places.Add((Vector3)args[1] + o.offset);
                story++;
            }
        };
        for (int i = 0; i < StoryData.MissionCount; i++) Take(StoryData.At(i));
        for (int i = 0; i < 60; i++) Take(Contracts.Generate(i, 1 + i % 12));
        float reach = Sun.Radius + Sun.Reach, closest = float.MaxValue;
        for (int i = 0; i < places.Count; i++)
            for (int j = i; j < places.Count; j++)
            {
                Vector3 a = places[i] - Sun.Centre, d = places[j] - places[i];
                float t = d.sqrMagnitude < 1f ? 0f : Mathf.Clamp01(-Vector3.Dot(a, d) / d.sqrMagnitude);
                closest = Mathf.Min(closest, (a + d * t).magnitude);
            }
        Check(story > 60 && closest > reach + 2000f, "no route comes near the sun (" + places.Count + " places, " + story + " of them objectives, nearest line " + (closest - reach).ToString("0") + " m outside its pull)");

        var gate = gates[gates.Length - 1];
        bool clear = true;
        for (float d = 0f; d < 400f; d += 20f) clear &= !Sun.Near(gate.Exit + gate.transform.forward * d);
        Check(clear && !gm.OpenSky(Sun.Centre + Sun.Light * reach, 300f), "the sun's gate lets out clear of its pull, and no battle is held there");

        // The pull, up a line well away from Parasol.
        Vector3 up = Vector3.Cross(Sun.Light, Vector3.up).normalized;
        bool grows = true;
        float was = 0f;
        for (float h = Sun.Reach - 60f; h > 0f; h -= 50f)
        {
            Vector3 at = Sun.Centre + up * (Sun.Radius + h), pull = GravityField.Sample(at);
            grows &= pull.magnitude > was && Vector3.Dot(pull.normalized, -up) > 0.999f;
            was = pull.magnitude;
        }
        Check(grows && was > 80f, "the pull points in and grows all the way down (" + was.ToString("0") + " m/s2 at the surface)");
        Check(GravityField.Sample(Sun.Centre + up * (reach + 1f)) == Vector3.zero && GravityField.Sample(gm.Home + Vector3.up * 3000f) == Vector3.zero, "and there is none of it anywhere else");

        // What a pilot can climb out of, flown on boost alone.
        var bp = ShipPresets.Default.Blueprint.Clone();
        var ship = BuildShip("sundiver", bp, Faction.Enemy);
        if (ship != null)
        {
            float edge = Sun.NoReturn(ship.BoostAccel);
            Check(edge > 0f && edge < Sun.Hot * 0.6f, "the first ship can still climb out from deep inside the heat (" + ship.BoostAccel.ToString("0") + " m/s2, no return below " + edge.ToString("0") + " m)");
            Check(Climb(ship.BoostAccel, edge + 150f) && !Climb(ship.BoostAccel, edge * 0.8f), "the no-return line tells the truth");
            Check(ship.SunMark == 0 && ship.HitsLeft > 10, "it carries no sun shield");
            UnityEngine.Object.DestroyImmediate(ship.gameObject);
        }
        for (int mk = 1; mk <= 3; mk++)
        {
            var with = ShipPresets.Default.Blueprint.Clone();
            with.TryAdd(new Vector3Int(0, 1, 0), new BlockDef(BlockType.Heat, mk));
            if (with.Count(BlockType.Heat) == 0) foreach (var cell in new System.Collections.Generic.List<Vector3Int>(with.Blocks.Keys)) if (with.TryAdd(cell + Vector3Int.up, new BlockDef(BlockType.Heat, mk))) break;
            var s = BuildShip("sun shield mk" + mk, with, Faction.Enemy);
            Check(s != null && s.SunMark == mk && Sun.HoldsTo(mk) < Sun.HoldsTo(mk - 1), "sun shield Mk " + mk + " fits, and goes lower");
            if (s != null) UnityEngine.Object.DestroyImmediate(s.gameObject);
        }

        // Heat, by the second.
        Check(Burns(0, Parasol.Height, false) < 5f && Burns(0, 4000f, false) < 12f, "without a sun shield a hull is alight in seconds");
        Check(Burns(3, Parasol.Height, false) > 600f && Burns(2, Parasol.Height, false) > 600f && Burns(3, 100f, false) > 600f, "Mk II and III hold for good at Parasol, Mk III just off the surface");
        Check(Burns(3, 40f, false) < 20f && Burns(2, 700f, false) < 20f && Burns(1, 1500f, false) < 20f, "each mark fails below its line");
        Check(Burns(0, Parasol.Height, true) > 600f && Parasol.Shade(Parasol.At) && Parasol.Loose(Parasol.At) == 0f && Sun.Pull(Parasol.At) == Vector3.zero, "the mirror's shade is cool, and still");
        Check(!Parasol.Shade(Parasol.At - Sun.Light * 200f) && !Parasol.Shade(Parasol.At + up * 200f) && Parasol.Loose(Parasol.At + up * 800f) == 1f, "and it ends");
        Check(Parasol.Talk("KEEPER OKE") != null && Parasol.Talk("WICK") != null && Parasol.Talk("MAB") == null, "Parasol has something to say");

        // The sky's sights are where they can be seen.
        for (int i = 0; i < NightSky.Things; i++)
            Check(Vector3.Angle(NightSky.Toward(i), -Sun.Light) > 22f, "sky sight " + i + " is not lost in the sun's glare");
    }

    static bool Climb(float accel, float height)
    {
        float v = 0f;
        for (int i = 0; i < 6000 && height > 0f; i++)
        {
            v += (accel - Sun.Strength(height) - v * 0.4f) * 0.02f;
            if (v > Ship.MaxSpeed) v = Mathf.Lerp(v, Ship.MaxSpeed, 0.04f);
            height += v * 0.02f;
            if (height > Sun.Reach) return true;
        }
        return false;
    }

    static float Burns(int mark, float height, bool shade)
    {
        float heat = 0f;
        for (int i = 0; i < 13000; i++) if ((heat = Sun.Warm(heat, height, mark, shade, 0.05f)) >= 1f) return i * 0.05f;
        return 1e6f;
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

    // ── The block shapes ─────────────────────────────────────────────────────

    // Six times the volume is a sum over the faces; the faces' areas must also
    // cancel out, or there is a hole somewhere.
    static float Volume(Vector3[] v, int[] t, out Vector3 gap)
    {
        float sum = 0f;
        gap = Vector3.zero;
        for (int i = 0; i < t.Length; i += 3)
        {
            Vector3 a = v[t[i]], b = v[t[i + 1]], c = v[t[i + 2]];
            sum += Vector3.Dot(a, Vector3.Cross(b, c));
            gap += Vector3.Cross(b - a, c - a) * 0.5f;
        }
        return sum / 6f;
    }

    // The outline a shape shows on one side of its cell: the corners it has there.
    static string Edge(Shape s, int turn, Vector3 side)
    {
        var at = new System.Collections.Generic.SortedSet<string>();
        foreach (var p in ShapeMesh.Of(s, turn).vertices)
            if (Mathf.Abs(Vector3.Dot(p, side) - 0.5f) < 1e-4f)
            {
                Vector3 q = p - side * Vector3.Dot(p, side);
                at.Add(Mathf.RoundToInt(q.x * 1000f) + "," + Mathf.RoundToInt(q.y * 1000f) + "," + Mathf.RoundToInt(q.z * 1000f));
            }
        return at.Count == 0 ? "nothing" : string.Join(" ", at);
    }

    static void CheckShapes()
    {
        string bad = "", table = "";
        int most = 0;
        for (int i = 0; i < Shapes.Count; i++)
        {
            var s = (Shape)i;
            var drawn = ShapeMesh.Of(s);
            Vector3[] v = drawn.vertices, n = drawn.normals;
            int[] t = drawn.triangles;
            Vector3 gap;
            float full = Volume(v, t, out gap);
            table += " " + s + " " + full.ToString("0.000") + "/" + v.Length;
            most = Mathf.Max(most, v.Length);
            if (Mathf.Abs(full - Shapes.Fill(s)) > 0.02f) bad += s + " fills " + full.ToString("0.0000") + ", the table says " + Shapes.Fill(s) + "; ";
            if (gap.magnitude > 1e-3f) bad += s + " has a hole " + gap.ToString("0.000") + "; ";
            if (drawn.tangents.Length != v.Length || drawn.uv.Length != v.Length) bad += s + " has no texture frame; ";
            for (int k = 0; k < t.Length; k += 3)
            {
                Vector3 face = Vector3.Cross(v[t[k + 1]] - v[t[k]], v[t[k + 2]] - v[t[k]]);
                if (face.magnitude < 1e-6f) { bad += s + " has a face of no size; "; break; }
                bool lit = true;
                for (int q = 0; q < 3; q++) lit &= Vector3.Dot(face.normalized, n[t[k + q]]) > 0.6f && Mathf.Abs(n[t[k + q]].magnitude - 1f) < 1e-3f;
                if (!lit) { bad += s + " is lit from the wrong side; "; break; }
            }
            for (int turn = 0; turn < Turn.Count; turn++)
            {
                var hull = ShapeMesh.Solid(s, turn);
                float solid = Volume(hull.corners, hull.tris, out gap);
                var turned = ShapeMesh.Of(s, turn).vertices;
                var way = Turn.Rotation(s == Shape.Cube ? 0 : turn);
                bool same = turned.Length == v.Length, inside = true;
                for (int k = 0; same && k < v.Length; k++) same &= (way * v[k] - turned[k]).sqrMagnitude < 1e-6f;
                var box = new Bounds(Vector3.zero, Vector3.one * 1.0001f);
                foreach (var p in turned) inside &= box.Contains(p);
                foreach (var p in hull.corners) inside &= box.Contains(p);
                if (!same) bad += s + " turned " + turn + " is not itself turned; ";
                if (!inside) bad += s + " turned " + turn + " leaves its cell; ";
                if (hull.corners.Length > 40 || gap.magnitude > 1e-3f || solid <= 0f || Mathf.Abs(solid - full) > 0.09f) bad += s + " solid " + turn + " " + solid.ToString("0.00") + " of " + full.ToString("0.00") + " (" + hull.corners.Length + "); ";

                // The other wing: what is drawn there is this one seen in a mirror.
                var other = new System.Collections.Generic.HashSet<Vector3Int>();
                foreach (var p in ShapeMesh.Of(s, Turn.Mirror(s, turn)).vertices) other.Add(Grid(p));
                foreach (var p in turned)
                    if (!other.Contains(Grid(new Vector3(-p.x, p.y, p.z)))) { bad += s + " turned " + turn + " has the wrong mirror; "; break; }
            }
        }
        Check(bad.Length == 0, "every shape is whole, fits its cell and mirrors (most corners " + most + "):" + table + " " + bad);

        // Shapes that are meant to meet do. `side` is the first one's; the second has the face turned to it.
        Vector3 L = Vector3.left, R = Vector3.right, F = Vector3.forward, B = Vector3.back, D = Vector3.down;
        int starboard = Turn.Find(new Vector3Int(1, 0, 0), new Vector3Int(0, 1, 0)); // falls away to the right
        System.Action<Shape, int, Vector3, Shape, int> meets = (a, ta, side, b, tb) =>
        {
            string one = Edge(a, ta, side), two = Edge(b, tb, -side);
            Check(one == two && one != "nothing", a + " meets " + b + (one == two ? "" : ": " + one + " | " + two));
        };
        meets(Shape.Corner, 0, L, Shape.Wedge, 0);
        meets(Shape.Corner, 0, B, Shape.Wedge, starboard);
        meets(Shape.InnerCorner, 0, R, Shape.Wedge, 0);
        meets(Shape.InnerCorner, 0, F, Shape.Wedge, starboard);
        meets(Shape.Tip, 0, L, Shape.Wedge, 0);
        meets(Shape.Tip, 0, B, Shape.Wedge, starboard);
        meets(Shape.RoundCorner, 0, L, Shape.Round, 0);
        Check(Heights(Shape.SlopeHigh, F) == Heights(Shape.SlopeLow, B), "the long slope runs on from one half to the other");
        int stern = Turn.Find(new Vector3Int(0, 1, 0), new Vector3Int(0, 0, -1)); // a tube stood on end
        Check(Rim(Shape.Dome, 0, D) == Rim(Shape.Cylinder, stern, Vector3.up) && Rim(Shape.Cone, 0, D) == Rim(Shape.Dome, 0, D) && Rim(Shape.Nose, 0, B) == Rim(Shape.Cylinder, 0, F), "domes, cones and noses sit flush on a tube");

        // A block of nearly every kind there is, in the shapes, then a crowd.
        var bp = new ShipBlueprint();
        for (int i = 1; i < Mathf.Max(Mats.Count, Shapes.Count * 2); i++)
        {
            bp.AddRaw(new Vector3Int(i, 0, 0), new BlockDef(BlockType.Hull, 1 + i % 3, i % Mats.Count, (Shape)(i % Shapes.Count), i % Turn.Count));
            bp.AddRaw(new Vector3Int(i, 0, 1), new BlockDef(BlockType.Armor, 1 + i % 3, i % 2 * (i % Mats.Count), (Shape)(i / 2 % Shapes.Count), i % Turn.Count));
            bp.AddRaw(new Vector3Int(i, 0, 2), new BlockDef(BlockType.Hull, 1 + i % 3, 0, (Shape)(i % Shapes.Count), i % Turn.Count));
        }
        var ship = BuildShip("in every material and shape", bp, Faction.Player);
        int draws = 0, dull = 0;
        foreach (var r in ship.GetComponentsInChildren<MeshRenderer>()) draws++;
        foreach (var kv in bp.Blocks)
            if (kv.Value.type == BlockType.Armor)
            {
                var o = new GameObject("Smoke plate");
                var m = BlockVisuals.Attach(o.transform, kv.Value, Faction.Player, kv.Key).sharedMaterial;
                if (!m.HasProperty("_EmissionColor") || m.shader.name == "Standard" && !m.IsKeywordEnabled("_EMISSION")) dull++;
                UnityEngine.Object.DestroyImmediate(o);
            }
        Check(dull == 0, "armour can light up whatever it is made of (" + dull + " can't)");
        Check(draws < bp.Blocks.Count * 2.6f, "shaped blocks are cheap to draw (" + (draws / (float)bp.Blocks.Count).ToString("0.0") + " pieces each)");
        UnityEngine.Object.DestroyImmediate(ShipPicture.Paint(bp));
        for (int i = 0; i < Mats.Raws.Length; i++)
        {
            var o = new GameObject("Smoke raw");
            RawModel.Build(o.transform, i);
            var rs = o.GetComponentsInChildren<MeshRenderer>();
            var box = new Bounds();
            foreach (var r in rs) box.Encapsulate(r.bounds);
            if (rs.Length == 0 || box.extents.magnitude > 1.6f || ShipPicture.Raw(i) == null || ShipPicture.Raw(i) != ShipPicture.Raw(i)) Check(false, "a picture of " + Mats.Raws[i].name);
            UnityEngine.Object.DestroyImmediate(o);
        }
        var gun = new BlockDef(BlockType.Gun, 2);
        Check(ShipPicture.Block(gun) == ShipPicture.Block(gun) && ShipPicture.Block(gun) != ShipPicture.Block(gun.With(3)), "each block has one picture");
    }

    static Vector3Int Grid(Vector3 p) => new Vector3Int(Mathf.RoundToInt(p.x * 1000f), Mathf.RoundToInt(p.y * 1000f), Mathf.RoundToInt(p.z * 1000f));

    static string Heights(Shape s, Vector3 side)
    {
        float lo = 9f, hi = -9f;
        foreach (var p in ShapeMesh.Of(s).vertices) if (Vector3.Dot(p, side) > 0.4999f) { lo = Mathf.Min(lo, p.y); hi = Mathf.Max(hi, p.y); }
        return lo.ToString("0.00") + " " + hi.ToString("0.00");
    }

    static string Rim(Shape s, int turn, Vector3 side) // which way the tube lies doesn't matter
    {
        var at = new System.Collections.Generic.SortedSet<string>();
        Vector3 u = Mathf.Abs(side.y) > 0.5f ? Vector3.forward : Vector3.up, w = Vector3.right;
        foreach (var p in ShapeMesh.Of(s, turn).vertices)
            if (Vector3.Dot(p, side) > 0.4999f) at.Add(Mathf.RoundToInt(Mathf.Abs(Vector3.Dot(p, u)) * 1000f) + "," + Mathf.RoundToInt(Mathf.Abs(Vector3.Dot(p, w)) * 1000f));
        return string.Join(" ", at);
    }

    static void CheckBuildVariants()
    {
        // The browser build draws one of everything behind its loading page.
        bool haze = RenderSettings.fog;
        int before = UnityEngine.Object.FindObjectsOfType<GameObject>().Length;
        FX.Rehearse();
        Check(UnityEngine.Object.FindObjectsOfType<GameObject>().Length == before && RenderSettings.fog == haze,
              "compiling the shaders early leaves nothing behind");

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

    static string Metres(float m) { return m.ToString("0.0") + " m"; }

    // Landing gear over a real world: it holds a ship up, catches a falling one and stands
    // it on its feet; without it, or with it folded, the world pulls as it always did.
    static void CheckLanding(GameManager gm, PlanetDef def, SurfaceWorld surf)
    {
        var field = typeof(GameManager).GetField("surface", BindingFlags.Instance | BindingFlags.NonPublic);
        field.SetValue(gm, surf);
        Physics.autoSimulation = false;
        var others = new List<GravityField.Source>(GravityField.Sources); // this test has several worlds in one place
        GravityField.Sources.RemoveAll(s => s.name != def.name);
        Vector3 home = surf.Center + new Vector3(surf.Capital.Home.x, 0f, surf.Capital.Home.y), lie;
        float from = 0f, freely = 0f; // how far a second and a half drops a ship with no landing gear
        Action<Ship, float> put = (s, up) =>
        {
            home.y = surf.Center.y + surf.HeightAt(home) + 200f;
            s.transform.SetPositionAndRotation(home, Quaternion.identity);
            Physics.SyncTransforms();
            float ground = home.y - s.Below(400f, out lie);
            from = ground + s.Belly + up;
            s.transform.position = s.Body.position = new Vector3(home.x, from, home.z);
            s.Body.rotation = Quaternion.identity;
            s.Body.velocity = s.Body.angularVelocity = s.TorqueInput = Vector3.zero;
            s.ThrustInput = 0f;
            Physics.SyncTransforms();
        };
        Func<Ship, float> fell = s => from - s.transform.position.y;
        Func<float, bool> asEver = m => Mathf.Abs(m - freely) < 0.3f;

        var plain = ShipPresets.Default.Blueprint.Clone();
        foreach (var c in new List<Vector3Int>(plain.Blocks.Keys)) if (plain.Blocks[c].type == BlockType.Landing) plain.Remove(c);
        var none = Alone("no legs " + def.name, plain, Faction.Player);
        put(none, 60f);
        Fly(none, 75);
        freely = fell(none);
        float most = 0.5f * def.gravity * 1.5f * 1.5f;
        Check(freely > most * 0.75f && freely < most * 1.03f, def.name + ": without landing gear the world pulls (" + Metres(freely) + ")");
        UnityEngine.Object.DestroyImmediate(none.gameObject);

        var ship = Alone("landing " + def.name, ShipPresets.Default.Blueprint, Faction.Player);
        ship.SetLanding(true);
        put(ship, 60f);
        float worst = 0f;
        Fly(ship, 500, () => worst = Mathf.Max(worst, Mathf.Abs(fell(ship))));
        Check(ship.LandingShare(def.gravity) >= 1f && worst < 1.5f, def.name + ": landing gear holds a ship still for 10 s (moved " + Metres(worst) + ")");

        ship.SetLanding(false);
        put(ship, 60f);
        Fly(ship, 75);
        Check(asEver(fell(ship)), def.name + ": folded, it falls as before (" + Metres(fell(ship)) + " of " + Metres(freely) + ")");

        // Dropped from 60 m, legs down late, nose low and drifting: down on its feet.
        put(ship, 60f);
        ship.transform.rotation = ship.Body.rotation = Quaternion.Euler(18f, 0f, 12f);
        ship.Body.velocity = new Vector3(6f, 0f, 4f);
        float blow = 0f, before;
        int blocks = ship.Blueprint.Blocks.Count;
        for (int i = 0; i < 1500; i++)
        {
            if (!ship.LandingOn && ship.Below(400f, out lie) < 30f) ship.SetLanding(true);
            before = ship.Body.velocity.y;
            Fly(ship, 1);
            if (ship.Below(60f, out lie) - ship.Stance < 0.5f) blow = Mathf.Max(blow, -before);
        }
        float gap = ship.Below(60f, out lie) - ship.Stance, tip = Vector3.Angle(ship.transform.up, lie);
        Check(Mathf.Abs(gap) < 0.3f && blow < 3f && tip < 6f && ship.Body.velocity.magnitude < 0.3f && ship.Blueprint.Blocks.Count == blocks,
              def.name + ": a 60 m drop ends on its feet (touched at " + blow.ToString("0.0") + " m/s, " + Metres(gap) + " off, " + tip.ToString("0.0") + " degrees over)");

        // And up again, from the flattest open ground outside the city: the drop above ends
        // between walls, and hitting one says nothing about the climb.
        Vector3 city = home;
        float flat = 1e9f;
        for (int k = 0; k < 400; k++)
        {
            Vector3 p = city + Quaternion.Euler(0f, k * 47f, 0f) * Vector3.forward * (600f + k * 5f);
            float lo = 1e9f, hi = -1e9f;
            for (int i = 0; i < 25; i++) { float h = surf.HeightAt(p + new Vector3(i % 5 - 2, 0f, i / 5 - 2) * 12f); lo = Mathf.Min(lo, h); hi = Mathf.Max(hi, h); }
            p.y = surf.Center.y + hi + 45f;
            if (hi - lo < flat && lo > 1f && !Physics.CheckSphere(p, 40f)) { flat = hi - lo; home = p; }
        }
        put(ship, 2f);
        Fly(ship, 150);
        Vector3 parked = ship.transform.position;
        ship.ThrustInput = 1f;
        ship.TorqueInput = new Vector3(-0.6f, 0f, 0f);
        Fly(ship, 200);
        Check(ship.transform.position.y - parked.y > 25f, def.name + ": takes off with its legs down (" + Metres(ship.transform.position.y - parked.y) + " up in 4 s)");

        Vector3 open = home;
        home = city;

        // Shot off, one set and then the rest.
        float whole = ship.LandingShare(100f);
        bool first = true;
        foreach (var c in new List<Vector3Int>(ship.Blueprint.Blocks.Keys))
        {
            if (ship.Blueprint.Blocks[c].type != BlockType.Landing) continue;
            ship.Blueprint.Remove(c);
            Call(ship, "RebuildPhysics");
            if (first) Check(ship.HasLanding && ship.LandingShare(100f) < whole * 0.8f, def.name + ": fewer legs lift less");
            first = false;
        }
        put(ship, 60f);
        Fly(ship, 75);
        Check(!ship.HasLanding && !ship.LandingDown && ship.Stance == ship.Belly && asEver(fell(ship)), def.name + ": with its legs shot off it falls, and still knows how low it hangs");
        UnityEngine.Object.DestroyImmediate(ship.gameObject);

        // 500 blocks on one small set still fall, only slower; on enough of them they hang.
        for (int pass = 0; pass < 2; pass++)
        {
            var bp = new ShipBlueprint();
            for (int z = -9; z <= 9; z++) for (int x = -3; x <= 3; x++) for (int y = 0; y < 4; y++) if (x != 0 || y != 0 || z != 0) bp.AddRaw(new Vector3Int(x, y, z), new BlockDef(BlockType.Hull));
            for (int x = -2; x <= 2; x += 4) for (int z = -6; z <= 6; z += 12)
                if (pass == 1 || (x < 0 && z < 0)) bp.AddRaw(new Vector3Int(x, -1, z), new BlockDef(BlockType.Landing, pass == 0 ? 1 : 3));
            var big = Alone("heavy " + def.name, bp, Faction.Player);
            big.SetLanding(true);
            put(big, 60f);
            float part = big.LandingShare(def.gravity);
            Fly(big, pass == 0 ? 75 : 500);
            if (pass == 1) Check(part >= 1f && Mathf.Abs(fell(big)) < 2f, def.name + ": " + bp.Blocks.Count + " blocks hang on enough landing gear (" + Metres(fell(big)) + ")");
            else Check(part > 0f && part < 0.2f && fell(big) > freely * 0.5f && fell(big) < freely + 0.3f, def.name + ": one small set can't hold " + bp.Blocks.Count + " blocks (carries " + Mathf.RoundToInt(part * 100f) + "%, fell " + Metres(fell(big)) + ")");
            UnityEngine.Object.DestroyImmediate(big.gameObject);
        }

        // Every ready-made ship comes down on open ground and stands there.
        if (def.name == "Korrath")
        {
            home = open;
            foreach (var ready in ShipPresets.All)
            {
                var lander = Alone(ready.name, ready.Blueprint, Faction.Player);
                lander.SetLanding(true);
                put(lander, 20f);
                lander.Body.velocity = Vector3.down * 6f;
                Fly(lander, 750);
                Vector3 stood = lander.transform.position;
                Fly(lander, 250);
                float crept = (lander.transform.position - stood).magnitude;
                float off = lander.Below(60f, out lie) - lander.Stance;
                Check(off > -0.4f && off < 0.4f + (lander.Big ? flat : 0f) && crept < 0.05f && Vector3.Angle(lander.transform.up, Vector3.up) < 12f && lander.Blueprint.Blocks.Count == ready.Blueprint.Blocks.Count,
                      ready.name + " lands and stands (" + off.ToString("0.00") + " m off, " + crept.ToString("0.00") + " m crept in 5 s, " + Vector3.Angle(lander.transform.up, Vector3.up).ToString("0.0") + " degrees; ground varies " + Metres(flat) + ")");
                UnityEngine.Object.DestroyImmediate(lander.gameObject);
            }
            home = city;
        }

        // Raiders and wingmen fly as they always did.
        var foe = Alone("raider " + def.name, ShipPresets.Default.Blueprint, Faction.Enemy);
        put(foe, 60f);
        Fly(foe, 75);
        Check(!foe.LandingDown && asEver(fell(foe)), def.name + ": landing gear does nothing for a raider");
        UnityEngine.Object.DestroyImmediate(foe.gameObject);
        Physics.autoSimulation = true;
        GravityField.Sources.Clear();
        GravityField.Sources.AddRange(others);
        field.SetValue(gm, null);
    }

    // Legs fold inside their block and reach the ground they are measured to.
    static void CheckLegs()
    {
        for (int mk = 1; mk <= 3; mk++)
        {
            var root = new GameObject("legs").transform;
            var hinge = BlockVisuals.Legs(root, new BlockDef(BlockType.Landing, mk), Faction.Player);
            var legs = new Transform[hinge.childCount];
            for (int i = 0; i < legs.Length; i++) legs[i] = hinge.GetChild(i);
            Bounds down = Extent(root);
            BlockVisuals.PoseLegs(legs, mk, 0f);
            Bounds up = Extent(root);
            Check(up.min.y > -0.62f && up.max.y < 0.5f && up.min.x > -0.58f && up.max.x < 0.58f && up.min.z > -0.58f && up.max.z < 0.58f, "Mk " + mk + " legs fold away (" + up.min.ToString("0.00") + " to " + up.max.ToString("0.00") + ")");
            Check(Mathf.Abs(-down.min.y - LandingGear.Foot) < 0.06f, "Mk " + mk + " feet reach the ground they stand on (" + (-down.min.y).ToString("0.00") + ")");
            int draws = hinge.GetComponentsInChildren<MeshRenderer>().Length;
            Check(draws <= 12, "Mk " + mk + " legs are few draws (" + draws + ")");
            UnityEngine.Object.DestroyImmediate(root.gameObject);
        }
        var ship = Alone("adrift", ShipPresets.Default.Blueprint, Faction.Player);
        ship.SetLanding(true);
        Check(ship.HasLanding && !ship.LandingDown, "landing gear stays folded in space");
        var design = ship.Blueprint.Clone();
        foreach (var c in new List<Vector3Int>(ship.Blueprint.Blocks.Keys))
            if (ship.Blueprint.Blocks[c].type == BlockType.Landing || ship.Blueprint.Blocks[c].type == BlockType.Gun) ship.Blueprint.Remove(c);
        Call(ship, "RebuildPhysics");
        Check(!ship.HasLanding && ship.TryRepair(design) && ship.HasLanding, "field repair brings landing gear back first");
        UnityEngine.Object.DestroyImmediate(ship.gameObject);
    }

    static Bounds Extent(Transform root)
    {
        var b = new Bounds();
        bool any = false;
        foreach (var f in root.GetComponentsInChildren<MeshFilter>())
            foreach (var v in f.sharedMesh.vertices)
            {
                Vector3 p = f.transform.TransformPoint(v);
                if (any) b.Encapsulate(p); else b = new Bounds(p, Vector3.zero);
                any = true;
            }
        return b;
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
        // The law gets through those streets to whoever stands at the vault.
        var law = surf.City;
        var riders = (System.Collections.IList)typeof(CityLife).GetField("riders", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(law);
        UnityEngine.Random.InitState(5);
        int came = 0;
        const int sent = 40;
        for (int i = 0; i < sent; i++)
        {
            Get(law, "Arrive", town.BankDoor, GameManager.Instance);
            if (riders.Count == 0) continue;
            for (float t = 0f; t < 25f; t += 0.04f)
            {
                Vector3 to = town.BankDoor - law.RiderAt(0);
                float gap = new Vector2(to.x, to.z).magnitude;
                if (gap < 7f) { came++; break; }
                Get(law, "Ride", GameManager.Instance, riders[0], town.BankDoor, gap, false, 0.04f);
            }
            UnityEngine.Object.DestroyImmediate(((Transform)riders[0].GetType().GetField("t").GetValue(riders[0])).gameObject);
            UnityEngine.Object.DestroyImmediate(((Transform)riders[0].GetType().GetField("bolt").GetValue(riders[0])).gameObject);
            riders.Clear();
        }
        Check(came >= sent * 3 / 5, def.name + ": the law's riders find the bank (" + came + " of " + sent + ")");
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

    // Words that have to fit a place of a fixed width, measured in the font
    // a browser draws them in.
    static void CheckWords()
    {
        const System.Reflection.BindingFlags hidden = System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic;
        var style = new GUIStyle { font = Resources.Load<Font>("Fonts/LiberationSans") };
        System.Func<string, int, float> wide = (s, size) => { style.fontSize = size; return style.CalcSize(new GUIContent(s)).x; };
        Check(wide("Balance and heading", 17) > 148f, "words can be measured");

        string cut = "";
        foreach (var bind in (System.Array)typeof(Keys).GetField("all", hidden).GetValue(null))
        {
            var says = (string)bind.GetType().GetField("says").GetValue(bind);
            if (wide(says, 17) > 147f) cut += says + ", ";
        }
        for (KeyCode k = KeyCode.Backspace; k < KeyCode.Mouse6; k++)
            if (System.Enum.IsDefined(typeof(KeyCode), k) && !k.ToString().Contains("Curly") && wide(Keys.Name(k), 10) > 70f) cut += Keys.Name(k) + ", ";
        foreach (var line in (string[])typeof(Shipyard).GetField("toolLines", hidden).GetValue(null)) if (wide(line, 13) > 284f) cut += line + ", ";
        var number = new[] { "I", "II", "III", "IV", "V", "VI" };
        for (int i = 1; i < StoryData.Acts.Length; i++) if (wide(number[i] + "  " + StoryData.Acts[i].name, 18) > 226f) cut += StoryData.Acts[i].name + ", "; // LOCKED stands beside it
        Check(cut.Length == 0, "every label fits its place" + (cut.Length > 0 ? ", but not: " + cut : ""));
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
        foreach (var l in w.Lodes.All) { all.Add(l.home.x); all.Add(l.home.y); all.Add((int)l.form * 10 + l.shape); all.Add(l.size); }
        for (int i = 0; i < 200; i++) all.Add(w.HeightAt(w.Center + new Vector3(i * 137f - 9000f, 0f, i * i * 0.4f - 8000f)));
        return all;
    }

    // Outcrops: enough of both kinds, one near town, each standing clear on level
    // ground; they come apart shot by shot and grow back.
    static void CheckLodes(PlanetDef def, SurfaceWorld surf)
    {
        var ls = surf.Lodes;
        int first = 0, second = 0, bad = 0;
        float near = 1e9f, steep = 0f;
        string why = "";
        foreach (var l in ls.All)
        {
            if (l.form == Loot.LodeOn(surf.Kind, true)) second++; else first++;
            Vector3 at = surf.Center + new Vector3(l.home.x, l.ground, l.home.y);
            near = Mathf.Min(near, surf.Flat(l.home - surf.Capital.Home).magnitude);
            if (surf.TownAt(at, 10f) != null || surf.SiteAt(at, 6f) != null || surf.OnRail(at) || surf.LandmarkAt(at, 6f) != null) { bad++; why = " (" + l.home + ")"; }
            for (int a = 0; a < 6; a++) steep = Mathf.Max(steep, Mathf.Abs(surf.HeightAt(at + Quaternion.Euler(0f, a * 60f, 0f) * Vector3.forward * 5f) - l.ground));
        }
        Check(first >= 20 && second >= 12, def.name + " has outcrops of both kinds: " + first + " and " + second);
        Check(bad == 0, def.name + " outcrops stand clear of everything else: " + bad + why);
        Check(near < 3200f, def.name + " has an outcrop near town: " + near.ToString("0") + " m");
        Check(steep < 7f, def.name + " outcrops stand on level ground: " + steep.ToString("0.0") + " m");

        foreach (bool two in new[] { false, true })
            for (int shape = 0; shape < 3; shape++)
                for (int left = 0; left <= Loot.Pieces; left++)
                {
                    var m = Lodes.MeshOf(Loot.LodeOn(surf.Kind, two), shape, left);
                    bool sound = m.vertexCount > 40 && m.vertexCount < 2600 && m.bounds.extents.magnitude < 14f && m.bounds.max.y > 0.2f;
                    if (sound && left > 0) sound = m.vertexCount > Lodes.MeshOf(Loot.LodeOn(surf.Kind, two), shape, left - 1).vertexCount;
                    if (!sound) Check(false, def.name + " outcrop mesh " + two + shape + left + ": " + m.vertexCount + " vertices, " + m.bounds);
                }

        var one = ls.All[0];
        Vector3 stand = surf.Center + new Vector3(one.home.x, one.ground, one.home.y);
        ls.Tick(stand + Vector3.right * 200f, 1f);
        Check(one.go != null && ls.Close == one && one.state.seen && ls.At(stand + Vector3.up * 2f, 1f) == one, def.name + " outcrop comes up when near");
        for (int i = 0; i < 3 && one.state.left == Loot.Pieces; i++) surf.Blast(stand + Vector3.up * 2f, Vector3.down, Grade.Light);
        Check(one.state.left == Loot.Pieces - 1, def.name + " three light hits break a piece off");
        for (int i = 0; i < 40; i++) surf.Blast(stand + Vector3.up * 2f, Vector3.down, Grade.Light);
        Check(one.Bare && Mathf.Abs(surf.HeightAt(stand) - one.ground) < 0.6f, def.name + " outcrop is mined out, and nobody dug under it");
        one.state.backAt = -1f;
        ls.Tick(stand + Vector3.right * 20f, 1f);
        Check(one.Bare, def.name + " outcrop doesn't grow in front of you");
        ls.Tick(stand + Vector3.right * 200f, 1f);
        Check(one.state.left == Loot.Pieces, def.name + " outcrop grows back");
        ls.Tick(stand + Vector3.right * surf.Loop * 0.5f, 1f);
        Check(one.go == null, def.name + " outcrop is put away");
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
        CheckHover(def, surf);
        CheckRace(def, surf);
        int walls = surf.Capital.GetComponentsInChildren<BoxCollider>().Length;
        int verts = surf.Capital.GetComponent<MeshFilter>().sharedMesh.vertexCount;
        Check(walls > 30 && verts > 5000, def.name + " capital has buildings (" + walls + " solids, " + verts + " verts)");

        // Mission markers sit on the land, never on a roof.
        var inTown = surf.Place(new Vector3(surf.Capital.Home.x, 60f, surf.Capital.Home.y));
        Check(surf.TownAt(inTown, 20f) == null, def.name + " markers are pushed clear of town");
        Vector3 far = origin + new Vector3(surf.Loop * 0.49f, 0f, 0f), me = origin - new Vector3(surf.Loop * 0.49f, 0f, 0f);
        Check((surf.Nearest(far, me) - me).magnitude < surf.Loop * 0.03f, def.name + " neighbours stay close over the seam");
    }

    // The race: a closed course, wide of the ground and of everything raised beside
    // it, that a ship can hold. If this fails the terrain has changed: bake again
    // (Tools/headless/BakeCourses.cs).
    static void CheckRace(PlanetDef def, SurfaceWorld surf)
    {
        var r = RaceCourse.For(def.name);
        Check(r != null && surf.Race != null && surf.Race.Course == r, def.name + " has a race");
        if (r == null) return;
        int n = r.At.Length, low = 0, dirt = 0;
        float least = float.MaxValue, tight = 0f, jump = 0f;
        var stood = new List<Action>();
        for (int i = 0; i < n; i++)
        {
            Vector3 p = surf.Center + r.At[i];
            float gap = r.At[i].y - surf.HeightAt(p);
            least = Mathf.Min(least, gap);
            if (gap < 20f) low++;
            for (int k = 0; k < 8; k++)
                if (r.At[i].y - surf.HeightAt(p + Quaternion.Euler(0f, k * 45f, 0f) * Vector3.forward * 15f) < 12f) { dirt++; break; }
            tight = Mathf.Max(tight, Mathf.Abs(r.Bend[i]));
            jump = Mathf.Max(jump, Mathf.Abs((r.At[(i + 1) % n] - r.At[i]).magnitude - RaceCourse.Step));
            var l = surf.LandmarkAt(p, 60f);
            if (l != null && !l.Raised) { var job = l.Raise(); while (job.MoveNext()) { } stood.Add(l.Lower); }
            var t = surf.TownAt(p, 60f);
            if (t != null && !t.Raised) { var job = t.Raise(); while (job.MoveNext()) { } stood.Add(t.Lower); }
            var s = surf.SiteAt(p, 60f);
            if (s != null && !s.Raised) { var job = s.Raise(); while (job.MoveNext()) { } stood.Add(s.Lower); }
        }
        foreach (var line in surf.Rail.Stretches)
        {
            bool near = false;
            foreach (var p in r.At) if (surf.Flat(new Vector2(p.x, p.z) - line.Home).magnitude < 700f) { near = true; break; }
            if (!near || line.Raised) continue;
            var job = line.Raise();
            while (job.MoveNext()) { }
            stood.Add(line.Lower);
        }
        Physics.SyncTransforms();
        int hit = 0, rim = 0;
        string what = "";
        for (int i = 0; i < n; i++)
        {
            Vector3 a = surf.Nearest(surf.Center + r.At[i], surf.Center), b = surf.Nearest(surf.Center + r.At[(i + 1) % n], a);
            foreach (var c in Physics.OverlapCapsule(a, b, 15f, 1, QueryTriggerInteraction.Ignore))
                if (c.name != "Bedrock" && c.name != "Solid ground") { hit++; what = c.name; break; }
        }
        foreach (int g in r.Gates) // the whole ring in clear air
        {
            Vector3 at = surf.Center + r.At[g], side = Vector3.Cross(Vector3.up, r.Way[g]).normalized, up = Vector3.Cross(r.Way[g], side);
            for (int k = 0; k < 16; k++)
            {
                Vector3 q = at + (side * Mathf.Cos(k * Mathf.PI / 8f) + up * Mathf.Sin(k * Mathf.PI / 8f)) * RaceCourse.Radius;
                if (q.y - surf.Center.y < surf.HeightAt(q) + 0.5f) { rim++; break; }
            }
        }
        foreach (var lower in stood) lower();
        Check(low == 0 && dirt == 0 && rim == 0, def.name + " race keeps off the ground (" + least.ToString("0") + " m at the lowest, " + dirt + " close, " + rim + " rings touching)");
        Check(hit == 0, def.name + " race keeps clear of rock and roofs (" + hit + " of " + n + " " + what + ")");
        Check(tight < 1f / 160f && jump < 2f, def.name + " race can be flown flat out, nearly (tightest bend " + (1f / tight).ToString("0") + " m)");
        Vector2 off = surf.Flat(new Vector2(r.At[0].x, r.At[0].z) - surf.Capital.Home);
        Check(off.magnitude < 4200f, def.name + " race starts within reach of the capital (" + off.magnitude.ToString("0") + " m)");
        Vector3 way;
        float bend;
        Check((r.Point(r.Length + 5f, out way, out bend) - r.Point(5f, out way, out bend)).magnitude < 0.1f, def.name + " race closes on itself");
        for (int b = 0; b < 2; b++) Check(Race.RingMesh(surf.Kind, b == 1).vertexCount > 100, def.name + " hoops its own way");
    }

    // The giant of this world: a road clear of everything, feet that stay put,
    // and weak points that only open in their turn.
    static void CheckColossus(PlanetDef def, SurfaceWorld surf)
    {
        Check(Colossus.Haunts(surf.Kind) == (def.name == "Titanhold" || def.name == "Vessa"), def.name + " has the giant it should, or none");
        if (!Colossus.Haunts(surf.Kind)) return;
        var c = Colossus.Create(surf);
        var clock = System.Diagnostics.Stopwatch.StartNew();
        long worst = 0, last = 0;
        int steps = 0, crossed = 0;
        while (c.Step()) { worst = Math.Max(worst, clock.ElapsedMilliseconds - last); last = clock.ElapsedMilliseconds; steps++; }
        string what = def.name + " " + c.Called;
        Check(c.Route.Ready && c.Route.Length > 3000f, what + " has a road (" + c.Route.Length.ToString("0") + " m)");
        Debug.Log("SMOKE info " + what + ": " + steps + " steps, worst " + worst + " ms, all " + clock.ElapsedMilliseconds + " ms");
        if (!c.Route.Ready) return;
        for (float s = 0f; s < c.Route.Length; s += 15f)
        {
            Vector2 p = c.Route.At(s);
            Vector3 at = surf.Center + new Vector3(p.x, 0f, p.y);
            if (surf.TownAt(at, 85f) != null || surf.SiteAt(at, 85f) != null || surf.LandmarkAt(at, 85f) != null || surf.OnRail(at) ||
                surf.Rail != null && surf.Flat(new Vector2(surf.Rail.Closest(at).x - at.x, surf.Rail.Closest(at).z - at.z)).magnitude < 70f) crossed++;
        }
        Check(crossed == 0, what + " road keeps clear of towns, places and the line (" + crossed + " spots too near)");
        int verts = 0;
        foreach (var m in c.GetComponentsInChildren<MeshFilter>()) verts += m.sharedMesh.vertexCount;
        Check(verts > 4000 && verts < 400000, what + " is all there (" + verts + " verts)");

        foreach (var p in c.Parts) Check(c.Open(p) == (p.stage == 0) && (p.stage == 0 || !c.Wound(p, 9999f)), what + " " + p.name + " opens in its turn");
        Check(Mathf.Abs(c.Health01 - 1f) < 0.01f, what + " starts whole");
        c.Settle(surf.Center + new Vector3(c.Route.At(0f).x, 0f, c.Route.At(0f).y));

        var walker = c as Walker;
        if (walker != null)
        {
            float slid = 0f, reach = 0f, off = 0f;
            int least = Walker.Legs;
            var was = new Vector3[Walker.Legs];
            var held = new bool[Walker.Legs];
            for (int n = 0; n < 12000; n++)
            {
                walker.Advance(0.25f, 1f / 50f, null);
                walker.Settle(walker.transform.position);
                int down = 0;
                for (int i = 0; i < Walker.Legs; i++)
                {
                    Vector3 foot = walker.Foot(i);
                    bool on = walker.Planted(i);
                    if (on)
                    {
                        down++;
                        if (held[i] && (foot - was[i]).magnitude < 20f) slid = Mathf.Max(slid, (foot - was[i]).magnitude);
                        off = Mathf.Max(off, Mathf.Abs(foot.y - surf.Center.y - surf.HeightAt(foot)));
                    }
                    if (n > 300) reach = Mathf.Max(reach, walker.Reach(i));
                    was[i] = foot;
                    held[i] = on;
                }
                least = Mathf.Min(least, down);
            }
            Check(slid < 0.02f, what + " planted feet never slide over 3 km (worst " + (slid * 100f).ToString("0.0") + " cm)");
            Check(off < 0.3f, what + " planted feet are on the ground (off by " + off.ToString("0.00") + " m)");
            Check(reach < 1f, what + " legs always reach (most " + (reach * 100f).ToString("0") + "% of their length)");
            Check(least >= 3, what + " always stands on three feet or more (" + least + ")");
        }
        var wyrm = c as Leviathan;
        if (wyrm != null)
        {
            float near = 99f, wide = 0f;
            int shown = 0;
            const int Ticks = 9000;
            for (int n = 0; n < Ticks; n++)
            {
                wyrm.Roam(1f / 50f);
                wyrm.Settle(wyrm.transform.position);
                for (int i = 1; i <= Leviathan.Segments; i++)
                {
                    float d = (wyrm.Spot(i) - wyrm.Spot(i - 1)).magnitude;
                    near = Mathf.Min(near, d);
                    wide = Mathf.Max(wide, d);
                }
                foreach (var p in wyrm.Parts)
                    if (p.stage == 0 && p.Middle.y > surf.Center.y + surf.HeightAt(p.Middle) + 6f) { shown++; break; }
            }
            Check(near > 6.5f && wide < 8.2f, what + " never tears or bunches (rings " + near.ToString("0.0") + "-" + wide.ToString("0.0") + " m apart)");
            Check(shown > Ticks / 2, what + " shows a gland " + shown * 100 / Ticks + "% of the time");
        }
        if (walker != null)
        {
            // On its belly its knees stand up all round the vents: from the air they must still be easy to hit.
            var at = typeof(Colossus).GetProperty("Stage");
            at.SetValue(c, 1, null);
            for (int n = 0; n < 600; n++) walker.Advance(0f, 1f / 50f, null);
            Physics.SyncTransforms();
            float far = 0f;
            for (int i = 0; i < Walker.Legs; i++) far = Mathf.Max(far, walker.Reach(i));
            Check(far < 1f, what + " legs still reach when it is down (most " + (far * 100f).ToString("0") + "% of their length)");
            foreach (var p in c.Parts)
                if (p.stage == 1) Check(Clear(p, 45f) >= 60 && Clear(p, 60f) >= 60, what + " vent at " + p.transform.localPosition + " is open from above (" + Clear(p, 15f) + "/" + Clear(p, 30f) + "/" + Clear(p, 45f) + "/" + Clear(p, 60f) + "% of bearings at 15/30/45/60 degrees)");
            at.SetValue(c, 0, null);
        }
        // Enough of a stage opens the next, and its health falls all the way.
        int all = c.Parts.Count, done = 0, stages = 0;
        foreach (var p in c.Parts) stages = Mathf.Max(stages, p.stage + 1);
        var stage = typeof(Colossus).GetProperty("Stage");
        for (int s = 0; s < stages; s++)
        {
            foreach (var p in c.Parts) if (p.stage == s) { p.hp = 0f; done++; if (c.StageDone) break; }
            Check(c.StageDone, what + " stage " + s + " can be finished");
            stage.SetValue(c, s + 1, null);
        }
        Check(c.Health01 < 0.01f, what + " ends at nothing (" + done + " of " + all + " parts)");
        UnityEngine.Object.DestroyImmediate(c.gameObject);
    }

    // From how many bearings, that high above it, a shot at a weak point lands on it.
    static int Clear(Colossus.Part p, float steep)
    {
        int hits = 0;
        const int Bearings = 72;
        Vector3 at = p.transform.TransformPoint(p.GetComponent<BoxCollider>().center);
        for (int i = 0; i < Bearings; i++)
        {
            Vector3 d = Quaternion.Euler(-steep, i * 360f / Bearings, 0f) * Vector3.forward;
            RaycastHit hit;
            if (Physics.Raycast(at + d * 220f, -d, out hit, 260f, 1, QueryTriggerInteraction.Ignore) && hit.collider.GetComponent<Colossus.Part>() == p) hits++;
        }
        return hits * 100 / Bearings;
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

    // The core at each mark, and what gets past the dome of an anchored ship.
    static void CheckCore(Ship mine)
    {
        var looks = new HashSet<string>();
        for (int mk = 1; mk <= Progression.MaxCore; mk++)
        {
            var go = new GameObject("core");
            BlockVisuals.Attach(go.transform, new BlockDef(BlockType.Core, mk), Faction.Player, Vector3Int.zero);
            int verts = 0;
            foreach (var f in go.GetComponentsInChildren<MeshFilter>()) if (f.sharedMesh != null) verts += f.sharedMesh.vertexCount;
            Check(verts > 0 && looks.Add(verts + ":" + go.GetComponentsInChildren<Renderer>().Length), "core Mk " + mk + " has a look of its own (" + verts + " vertices)");
            UnityEngine.Object.DestroyImmediate(go);
        }
        Check(MeshFactory.DomeMesh() != null && MeshFactory.DomeMesh().vertexCount > 0, "the dome has a mesh");
        Check(mine.DomeMax == Progression.DomeHits(Progression.CoreMark) && Ship.Dome == null, "no dome until the ship is anchored");
        Check(!Ship.Sheltered(Vector3.forward * 100f, Vector3.zero, 1), "and nothing is stopped without one");
    }

    // The ship's tools: found by their blocks, gone with them, and a web that holds
    // a raider without holding it for ever.
    static void CheckGear()
    {
        var bp = new ShipBlueprint();
        for (int i = 0; i < Gear.Kinds; i++) bp.TryAdd(new Vector3Int(0, 0, i + 1), new BlockDef(Gear.BlockOf(i), 1 + i % 3));
        bp.TryAdd(new Vector3Int(0, 0, -1), new BlockDef(BlockType.Thruster, 1));
        var mine = BuildShip("gear", bp, Faction.Player);
        var foe = BuildShip("webbed", NpcData.LegionBlueprint(1), Faction.Enemy);
        if (mine == null || foe == null) return;
        bool all = mine.Gear != null;
        for (int i = 0; all && i < Gear.Kinds; i++) all = mine.Gear.Has(i) && mine.Gear.Ready01(i) == 1f;
        Check(all && foe.Gear == null, "all four tools aboard, and only on the player's ship");
        if (all)
        {
            mine.Gear.Refit(mine, new ShipBlueprint());
            Check(!mine.Gear.Any, "tools shot off are gone");
        }
        float held = foe.Snare(5f);
        Check(held > 0f && foe.Snared > 0f && !foe.Loose && foe.Snare(5f) == 0f, "a web holds a raider once, not over and over");
        for (int mk = 2; mk <= 3; mk++)
            for (int i = 0; i < Gear.Kinds; i++)
                Check(Gear.ReachOf((Gear.Kind)i, mk) > Gear.ReachOf((Gear.Kind)i, mk - 1), "Mk " + mk + " " + (Gear.Kind)i + " reaches further");
        UnityEngine.Object.DestroyImmediate(mine.gameObject);
        UnityEngine.Object.DestroyImmediate(foe.gameObject);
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
            float early = Chase(mk, -90f, 200f), stepped = Chase(mk, -90f, 55f);
            Check(stepped > 4f && early < 3f, "Mk " + mk + " missile is slipped by a sidestep at the last moment, not an early one (" + stepped.ToString("0.0") + ", " + early.ToString("0.0") + " m)");
            Check(Missile.DamageOf(mk) >= 4 && ShipBlueprint.ReloadOf(new BlockDef(BlockType.Missile, mk)) > 4f, "Mk " + mk + " missile hits hard and reloads slowly");
        }
    }

    // Closest pass at a ship running from it. Negative speed: it breaks hard
    // to one side when the missile is 80 m off, or sidesteps once at `step` metres.
    static float Chase(int mk, float speed, float step = 0f)
    {
        Vector3 m = Vector3.back * 300f, nose = Vector3.forward, ship = Vector3.zero, vel = Vector3.forward * Mathf.Abs(speed);
        float best = float.MaxValue;
        const float dt = 0.01f;
        bool turned = false;
        for (float t = 0f; t < 5f + mk; t += dt)
        {
            if (step > 0f) { if ((ship - m).magnitude < step) { vel += Vector3.right * Ship.DodgeKick; step = -1f; } }
            else if (step == 0f && speed < 0f && (ship - m).magnitude < 80f) turned = true;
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
    // A friend arrives where much is down already: the same ruins, all at once and without the fireworks.
    static void CheckArrival(PlanetDef def, SurfaceWorld surf)
    {
        var town = surf.Towns[surf.Towns.Count - 1];
        bool was = town.Raised;
        var up = town.Raise(); while (up.MoveNext()) { }
        System.Func<Vector3> sum = () => { Vector3 all = Vector3.zero; foreach (var p in town.Walls.GetComponent<MeshFilter>().sharedMesh.vertices) all += p * 0.01f; return all; };
        int many = Mathf.Min(20, town.Walls.Count);
        Vector3 whole = sum();
        var replaying = typeof(Crew).GetProperty("Replaying");
        replaying.GetSetMethod(true).Invoke(null, new object[] { true });
        for (int i = 0; i < many; i++) town.Fell(i, Vector3.forward);
        bool waited = !town.Walls.Down(0);
        surf.CatchUp();
        replaying.GetSetMethod(true).Invoke(null, new object[] { false });
        int down = 0;
        for (int i = 0; i < many; i++) if (town.Walls.Down(i)) down++;
        Vector3 ruin = sum();
        town.Lower();
        up = town.Raise(); while (up.MoveNext()) { }
        Check(many > 3 && waited && down == many && (ruin - whole).magnitude > 0.1f && (sum() - ruin).magnitude < 0.01f, def.name + " looks the same to a friend who comes after the damage (" + down + " of " + many + " down)");
        if (!was) town.Lower();
    }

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
        CheckArrival(def, surf);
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

    static int HullMeshes()
    {
        int n = 0;
        foreach (var m in Resources.FindObjectsOfTypeAll<Mesh>()) if (m.name == "Hull") n++;
        return n;
    }

    // A hull mesh is cut again for every block lost: the old one must go.
    static void CheckHullMeshes()
    {
        var ship = BuildShip("mesh keeper", NpcData.LegionBlueprint(2), Faction.Enemy);
        int before = HullMeshes();
        for (int i = 0; i < 10; i++) Call(ship, "RebuildPhysics");
        Check(before > 0 && HullMeshes() == before, "losing blocks leaves no old hull meshes behind (" + (HullMeshes() - before) + ")");
        UnityEngine.Object.DestroyImmediate(ship.gameObject);
    }

    // ── Set-up ships and capital ships in flight ─────────────────────────────

    static void Fly(Ship s, int steps, Action each = null)
    {
        for (int i = 0; i < steps; i++) { if (each != null) each(); Call(s, "FixedUpdate"); Physics.Simulate(0.02f); }
    }

    static Ship Alone(string label, ShipBlueprint bp, Faction f)
    {
        foreach (var o in UnityEngine.Object.FindObjectsOfType<Ship>()) o.Body.detectCollisions = false; // the rest of this test's litter
        var s = BuildShip(label, bp, f);
        s.transform.position = s.Body.position = new Vector3(0f, 15000f, 0f);
        Physics.SyncTransforms();
        return s;
    }

    static ShipBlueprint Lopsided()
    {
        var bp = ShipPresets.Default.Blueprint.Clone();
        for (int y = 1; y <= 6; y++) bp.TryAdd(new Vector3Int(0, y, 1), new BlockDef(BlockType.Hull, 1));
        return bp;
    }

    static void CheckTrim()
    {
        // Nobody on the stick, and a ready-made ship still goes where it points.
        foreach (var p in ShipPresets.All)
        {
            var s = Alone(p.name + " hands off", p.Blueprint.Clone(), Faction.Player);
            s.ThrustInput = 1f;
            Fly(s, 250);
            float off = Vector3.Angle(s.transform.forward, Vector3.forward);
            Check(s.Body.velocity.magnitude > 15f && off < 4f, p.name + ": flies straight with hands off (nose off by " + off.ToString("0.0") + " after 5 s)");
            UnityEngine.Object.DestroyImmediate(s.gameObject);
        }
        var bad = Alone("lopsided hands off", Lopsided(), Faction.Player);
        bad.ThrustInput = 1f;
        Fly(bad, 250);
        float swung = Vector3.Angle(bad.transform.forward, Vector3.forward);
        Check(!bad.Blueprint.Weigh().Straight && swung > 10f, "a lopsided ship still veers (veer " + bad.Blueprint.Weigh().Veer.ToString("0.00") + ", nose off by " + swung.ToString("0") + ")");
        UnityEngine.Object.DestroyImmediate(bad.gameObject);

        // Set up three ways, and every one flies along its own nose with the guns to match.
        var pitched = ShipPresets.Default.Blueprint.Clone();
        pitched.SetTrim(Vector3Int.zero, 0, 120);
        pitched.LineUp();
        pitched.SetTrim(pitched.Ballast, pitched.Yaw, 120);
        if (!pitched.Weigh().Straight) pitched.ShiftWeight();
        var shifted = Lopsided(); shifted.ShiftWeight();
        var tilted = Lopsided();
        int best = 0; float least = 1e9f;
        for (int p = -Tilt.Most; p <= Tilt.Most; p++)
        {
            foreach (var c in new List<Vector3Int>(tilted.Blocks.Keys))
                if (tilted.Blocks[c].type == BlockType.Thruster) tilted.Blocks[c] = new BlockDef(BlockType.Thruster, 1, 0, Shape.Cube, Tilt.Code(0, p));
            if (p != 0 && tilted.Weigh().Veer < least) { least = tilted.Weigh().Veer; best = p; }
        }
        foreach (var c in new List<Vector3Int>(tilted.Blocks.Keys))
            if (tilted.Blocks[c].type == BlockType.Thruster) tilted.Blocks[c] = new BlockDef(BlockType.Thruster, 1, 0, Shape.Cube, Tilt.Code(0, best));
        // Balanced, but it pushes at a slant: the yard says so, and turns the nose to suit.
        bool slid = tilted.Weigh().Straight && !tilted.Weigh().True;
        var tilting = new YardEdit(tilted);
        Check(slid && tilting.LineUp() == "" && tilted.Weigh().True && tilting.Undo() == "" && !tilted.Weigh().True && tilting.Redo() == "", "tilted engines: lining up turns the nose to them, and undoes");
        foreach (var one in new[] { new KeyValuePair<string, ShipBlueprint>("a 12 degree heading", pitched), new KeyValuePair<string, ShipBlueprint>("shifted weight", shifted), new KeyValuePair<string, ShipBlueprint>("tilted engines", tilted) })
        {
            var bp = one.Value;
            var s = Alone(one.Key, bp, Faction.Player);
            // A light hand on the stick, as any pilot has: a hull this near true needs no more.
            s.ThrustInput = 1f;
            float hand = 0f;
            Fly(s, 150, () =>
            {
                Vector3 to = s.transform.InverseTransformDirection(Vector3.forward);
                s.TorqueInput = Vector3.ClampMagnitude(new Vector3(-to.y, to.x, 0f) * 4f - s.transform.InverseTransformDirection(s.Body.angularVelocity), 0.4f);
                hand = Mathf.Max(hand, s.TorqueInput.magnitude);
            });
            s.TorqueInput = Vector3.zero;
            Debug.Log("SMOKE info " + one.Key + ": at most " + (hand * 100f).ToString("0") + "% stick to hold it");
            float turned = Vector3.Angle(s.transform.forward, Vector3.forward), off = Vector3.Angle(s.Body.velocity, s.transform.forward);
            // Engines tilted off the nose push the ship along at that slant: it crabs, but doesn't turn.
            float lean = Vector3.Angle(bp.Weigh().along, Vector3.forward);
            Check(s.Body.velocity.magnitude > 15f && turned < 4f && Mathf.Abs(off - lean) < 4f, one.Key + " flies straight (nose off by " + turned.ToString("0.0") + ", drifts " + off.ToString("0.0") + " with engines leaning " + lean.ToString("0.0") + " degrees; veer " + bp.Weigh().Veer.ToString("0.00") + ")");
            // Everything drawn is where the ship thinks it is.
            bool agree = true, points = true;
            float low = 0f;
            foreach (var kv in bp.Blocks)
            {
                Transform t = null;
                foreach (Transform c in s.transform) if (c.name == kv.Value.type.ToString() && (c.localPosition - bp.At(kv.Key)).sqrMagnitude < 1e-4f) t = c;
                agree &= t != null;
                low = Mathf.Min(low, bp.At(kv.Key).y);
                if (t != null && kv.Value.type == BlockType.Gun) points &= Vector3.Angle(t.forward, s.transform.forward) < 0.1f;
                if (t != null && kv.Value.type == BlockType.Thruster) points &= Vector3.Angle(t.localRotation * Vector3.forward, Tilt.Push(kv.Value.turn)) < 0.1f;
                Vector3Int got = (Vector3Int)Get(s, "StruckCell", bp.At(kv.Key));
                agree &= got == kv.Key;
            }
            Check(agree && points, one.Key + ": blocks, guns, engines and hits all agree");
            Check(Mathf.Abs(s.Belly - (0.5f - low)) < 1e-3f, one.Key + ": knows how low it hangs");
            Bullet.DespawnAll();
            s.TryFire();
            bool nose = Bullet.Live.Count > 0;
            foreach (var b in Bullet.Live) nose &= Vector3.Angle(b.GetComponent<Rigidbody>().velocity - s.Body.velocity, s.transform.forward) < 1.5f;
            Check(nose, one.Key + ": shoots along its nose");
            Bullet.DespawnAll();
            // Everything else that means "forward" means the same one: turbo, blink, flip and missiles.
            s.Body.velocity = Vector3.zero; s.Body.angularVelocity = Vector3.zero;
            s.Turbo = true;
            Fly(s, 50);
            float slant = Vector3.Angle(s.Body.velocity, s.transform.forward);
            Check(s.Body.velocity.magnitude > 100f && slant < 4f, one.Key + ": turbo runs along the nose (" + s.Body.velocity.magnitude.ToString("0") + " m/s, off by " + slant.ToString("0.0") + ")");
            s.Turbo = false;
            UnityEngine.Object.DestroyImmediate(s.gameObject);

            var fit = bp.Clone();
            foreach (var c in new List<Vector3Int>(fit.Blocks.Keys))
            {
                var d = fit.Blocks[c];
                if (d.type == BlockType.Thruster || d.type == BlockType.Steering) fit.Blocks[c] = new BlockDef(d.type, 3, d.mat, d.shape, d.turn);
                else if (d.type == BlockType.Gun) fit.Blocks[c] = new BlockDef(BlockType.Missile, 1);
            }
            s = Alone(one.Key + " mk3", fit, Faction.Ally);
            Vector3 was = s.Body.position, nose3 = s.transform.forward;
            Check(s.TryBlink() && Vector3.Angle(s.Body.position - was, nose3) < 0.5f && (s.Body.position - was).magnitude > 60f, one.Key + ": blinks along its nose");
            s.Body.velocity = nose3 * 20f;
            Check(s.TryFlip() && Vector3.Angle(s.transform.forward, -nose3) < 0.5f && Vector3.Angle(s.Body.velocity, nose3) < 0.5f, one.Key + ": flips end for end");
            Missile.DespawnAll();
            bool away = s.TryMissile(null) && Missile.Live.Count == 1;
            Check(away && Vector3.Angle(Missile.Live[0].transform.forward, s.transform.forward) < 0.5f, one.Key + ": missiles leave along its nose");
            Missile.DespawnAll();
            // A block shot away and bolted back on is where it was.
            var gone = new Vector3Int(99, 0, 0);
            foreach (var kv in bp.Blocks) if (kv.Value.type == BlockType.Gun) gone = kv.Key;
            var whole = bp.Clone();
            var torn = bp.Clone(); torn.Blocks.Remove(gone);
            UnityEngine.Object.DestroyImmediate(s.gameObject);
            s = Alone(one.Key + " torn", torn, Faction.Player);
            bool back = s.TryRepair(whole), there = false;
            foreach (Transform c in s.transform) there |= c.name == "Gun" && (c.localPosition - bp.At(gone)).sqrMagnitude < 1e-4f;
            Check(back && there, one.Key + ": a repair puts the block back where it was");
            // What a friend is sent is the same ship, and a lost block leaves it one.
            var far = NetCodec.Decode(NetCodec.Encode(bp));
            Check(ShipPresets.Same(far, bp) && Mathf.Abs(far.Weigh().Veer - bp.Weigh().Veer) < 1e-4f, one.Key + ": a friend sees the same ship");
            UnityEngine.Object.DestroyImmediate(s.gameObject);
        }
    }

    static object Get(object o, string method, params object[] args)
        => o.GetType().GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public).Invoke(o, args);

    // A capital ship's engines are drives, and they come back first too; the pilot
    // hears of being stranded once, and again only after an engine was mended.
    static void CheckAdrift(GameManager gm)
    {
        ShipBlueprint whole = null;
        foreach (var p in ShipPresets.All) if (p.name == "GREYLAG") whole = p.Blueprint;
        var hurt = whole.Clone();
        foreach (var kv in whole.Blocks) if (ShipBlueprint.Pushes(kv.Value.type) || kv.Value.type == BlockType.Gun || kv.Value.type == BlockType.Armor) hurt.Blocks.Remove(kv.Key);
        var near = Vector3Int.zero; // missing too, and closer to the core than any drive
        foreach (var c in hurt.Blocks.Keys) if (c != Vector3Int.zero && (near == Vector3Int.zero || c.sqrMagnitude < near.sqrMagnitude)) near = c;
        hurt.Blocks.Remove(near);
        var s = Alone("adrift", hurt, Faction.Player);
        var streak = typeof(GameManager).GetField("streak", BindingFlags.Instance | BindingFlags.NonPublic); // being stranded ends one
        streak.SetValue(gm, 3);
        Get(s, "Engineless");
        bool told = (int)streak.GetValue(gm) == 0;
        streak.SetValue(gm, 3);
        Get(s, "Engineless");
        Check(told && (int)streak.GetValue(gm) == 3, "stranded is said once");
        streak.SetValue(gm, 0);
        // What comes off a hull is made of what the hull was made of.
        var mixed = new ShipBlueprint();
        var brick = new BlockDef(BlockType.Hull, 1, Mats.Count - 1, Shape.Cube, 0);
        mixed.TryAdd(Vector3Int.up, brick);
        var other = Alone("mixed", mixed, Faction.Ally);
        Check((Material)Get(other, "MadeOf", Vector3Int.up) == FX.BlockMat(Faction.Ally, brick) && FX.BlockMat(Faction.Ally, brick) != FX.BlockMat(Faction.Ally, new BlockDef(BlockType.Hull)), "broken-off blocks keep their material");
        UnityEngine.Object.DestroyImmediate(other.gameObject);
        Check(s.ThrusterCount == 0 && s.TryRepair(whole) && s.ThrusterCount == 1, "a capital ship's drive is mended first");
        UnityEngine.Object.DestroyImmediate(s.gameObject);
    }

    static void CheckCapitals(GameManager gm)
    {
        var cr = Carrier.Instance;
        Vector3 room = new Vector3(15f, 14f, 31f);
        Check(!Physics.CheckBox(cr.Mooring, room) && !Physics.CheckBox(cr.Slip, room) && !Physics.CheckBox((cr.Mooring + cr.Slip) * 0.5f, room + Vector3.forward * 80f), "a capital ship has room beside the carrier");
        for (int i = 1; i < 4; i++) Check(!Physics.CheckBox(cr.SlipOf(i), room) && cr.SlipOf(i).y - cr.SlipOf(i - 1).y > room.y * 2f, "and so has friend " + i + "'s");
        foreach (var post in NpcData.Posts)
            if (post.anchor == "CARRIER") Check((cr.transform.position + post.offset - cr.Slip).magnitude > 45f && (cr.transform.position + post.offset - cr.Mooring).magnitude > 45f, post.who + " is out of its way");

        foreach (var preset in ShipPresets.All)
        {
            if (!preset.Blueprint.Big) continue;
            string n = preset.name;
            var bp = preset.Blueprint.Clone();
            var clock = System.Diagnostics.Stopwatch.StartNew();
            var s = Alone(n, bp, Faction.Ally);
            s.Skin.Finish();
            long built = clock.ElapsedMilliseconds;
            int rends = s.GetComponentsInChildren<MeshRenderer>().Length, draws = s.Skin.Draws;
            Debug.Log("SMOKE info " + n + ": " + bp.Blocks.Count + " blocks, " + built + " ms to build, " + draws + " skin draws, " + rends + " renderers, " + s.Skin.Vertices + " vertices, " + s.BoxCount + " boxes, size " + s.HullSize + ", scale " + s.Scale.ToString("0.0"));
            Check(s.Big && draws < 420 && s.BoxCount < bp.Blocks.Count / 2, n + ": drawn in " + draws + " pieces and solid as " + s.BoxCount + " boxes");
            // Every block is inside something solid, and nothing solid hangs in the air.
            int open = 0;
            foreach (var c in bp.Blocks.Keys) if (!Physics.CheckSphere(s.transform.TransformPoint(bp.At(c)), 0.35f)) open++;
            Check(open == 0, n + ": solid everywhere it is drawn (" + open + " gaps)");

            // Straight, and it turns: slowly, but it gets there and stops.
            s.ThrustInput = 1f;
            Fly(s, 250);
            float speed = s.Body.velocity.magnitude, turned = Vector3.Angle(s.transform.forward, Vector3.forward);
            Check(speed > 25f && turned < 4f, n + " flies straight (" + speed.ToString("0") + " m/s after 5 s, nose off by " + turned.ToString("0.0") + ")");
            s.ThrustInput = 0f;
            float t = 0f;
            Vector3 was = s.transform.forward;
            while (t < 60f && Vector3.Angle(s.transform.forward, was) < 90f) { s.TorqueInput = new Vector3(0f, 1f, 0f); Fly(s, 1); t += 0.02f; }
            s.TorqueInput = Vector3.zero;
            float at90 = t;
            Vector3 let = s.transform.forward;
            Fly(s, 200);
            float slid = Vector3.Angle(let, s.transform.forward);
            Debug.Log("SMOKE info " + n + ": a quarter turn in " + at90.ToString("0.0") + " s, runs on " + slid.ToString("0") + " degrees");
            Check(at90 > 3f && at90 < 14f && slid < 25f, n + " comes about in good time");

            // Too long for the pad: a mission that says land on the carrier takes her at her mooring.
            var whose = typeof(GameManager).GetProperty("PlayerShip");
            var before = gm.PlayerShip;
            Vector3 from = s.transform.position;
            s.Body.velocity = Vector3.zero;
            whose.SetValue(gm, s);
            s.transform.position = cr.Mooring + Vector3.right * 30f;
            bool home = (bool)Get(Campaign.Instance, "IsLanded", gm);
            s.transform.position = cr.Mooring + Vector3.right * 200f;
            Check(home && !(bool)Get(Campaign.Instance, "IsLanded", gm), n + " lands alongside the carrier");
            s.transform.position = from;
            whose.SetValue(gm, before);

            // Half a dozen blocks of one box going at once, as when a wing is cut off.
            var cut = new List<Vector3Int>();
            foreach (var c in bp.Blocks.Keys) if (c.z == -5) cut.Add(c);
            var own = s.Blueprint;
            var solid = s.GetType().GetField("boxes", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(s) as HullBoxes;
            var kept = new List<KeyValuePair<Vector3Int, BlockDef>>();
            foreach (var c in cut) { kept.Add(new KeyValuePair<Vector3Int, BlockDef>(c, own.Blocks[c])); own.Blocks.Remove(c); }
            foreach (var c in cut) solid.Remove(c);
            Physics.SyncTransforms();
            int ghosts = 0, holes = 0;
            foreach (var c in cut) if (Physics.CheckSphere(s.transform.TransformPoint(bp.At(c)), 0.3f)) ghosts++;
            foreach (var c in own.Blocks.Keys) if (!Physics.CheckSphere(s.transform.TransformPoint(bp.At(c)), 0.35f)) holes++;
            Check(ghosts == 0 && holes == 0, n + ": a slice of " + cut.Count + " blocks shot away is gone and the rest is solid (" + ghosts + " left, " + holes + " holes)");
            foreach (var kv in kept) { own.Blocks[kv.Key] = kv.Value; solid.Add(kv.Key); }

            // A hit: the same block goes from the plan, the boxes and the picture, and quickly.
            var victims = new List<Vector3Int>();
            foreach (var kv in bp.Blocks) if (kv.Value.type == BlockType.Hull && (kv.Key.x + kv.Key.z * 3 + 300) % 11 == 0 && kv.Key != Vector3Int.zero) victims.Add(kv.Key);
            clock.Reset(); clock.Start();
            int found = 0;
            foreach (var v in victims) if ((Vector3Int)Get(s, "StruckCell", bp.At(v)) == v) found++;
            double aim = clock.Elapsed.TotalMilliseconds / victims.Count;
            Check(found == victims.Count, n + ": a hit finds its block (" + found + " of " + victims.Count + ")");
            clock.Reset(); clock.Start();
            for (int i = 0; i < 20; i++) Get(s, "RebuildPhysics");
            Debug.Log("SMOKE info " + n + ": finding the block " + aim.ToString("0.000") + " ms, weighing it all again " + (clock.Elapsed.TotalMilliseconds / 20).ToString("0.00") + " ms");
            int chunks = 0; double slow = 0.0;
            for (int i = 0; i < 12 && i < victims.Count; i++)
            {
                s.Skin.Scorch(victims[i], 0.4f);
                while (s.Skin.Busy) { clock.Reset(); clock.Start(); s.Skin.Tick(); slow = Math.Max(slow, clock.Elapsed.TotalMilliseconds); chunks++; }
            }
            Debug.Log("SMOKE info " + n + ": one chunk of skin again, " + slow.ToString("0.0") + " ms at worst (" + chunks + " made)");
            s.Skin.Mend(); s.Skin.Finish();
            Check(s.Skin.Draws == draws, n + ": mended, it looks as it did");
            CheckGuns(gm, s, n);
            if (s.HasDeck) CheckDeck(s, n);
            Check(s.HasDeck || n != "LONGHALL", n + " has a deck");
            UnityEngine.Object.DestroyImmediate(s.gameObject);
        }
        CheckWing(gm);
    }

    // Raiders all round, one at a time: something answers, and never through her own plates.
    static void CheckGuns(GameManager gm, Ship s, string n)
    {
        var foe = BuildShip("raider", NpcData.LegionBlueprint(1), Faction.Enemy);
        gm.Ships.Clear(); gm.Ships.Add(s); gm.Ships.Add(foe);
        foe.Body.isKinematic = true;
        s.transform.rotation = Quaternion.identity; s.Body.velocity = s.Body.angularVelocity = Vector3.zero;
        int covered = 0, asked = 0;
        foreach (var way in new[] { Vector3.up, Vector3.left, Vector3.right, Vector3.back + Vector3.up * 0.4f, Vector3.forward + Vector3.up * 0.4f, Vector3.down, new Vector3(1f, -0.5f, 0.3f) })
        {
            asked++;
            foe.transform.position = s.transform.position + way.normalized * 95f;
            Physics.SyncTransforms();
            int before = s.Turrets.Shots;
            for (int i = 0; i < 160 && s.Turrets.Shots == before; i++) s.Turrets.Tick(0.05f);
            if (s.Turrets.Shots > before) covered++;
        }
        bool own = false;
        foreach (var b in Bullet.Live)
        {
            Vector3 v = b.GetComponent<Rigidbody>().velocity.normalized;
            foreach (var hit in Physics.RaycastAll(b.transform.position, v, 90f)) if (hit.rigidbody == s.Body) own = true;
        }
        Check(covered >= asked - 1, n + ": " + s.Turrets.Count + " turrets cover " + covered + " of " + asked + " sides");
        Check(!own, n + ": no turret shoots its own ship");
        Bullet.DespawnAll();
        gm.Ships.Clear();
        UnityEngine.Object.DestroyImmediate(foe.gameObject);
    }

    // Boots, and a friend's ship, on her own deck.
    static void CheckDeck(Ship s, string n)
    {
        s.transform.rotation = Quaternion.identity;
        Physics.SyncTransforms();
        var go = new GameObject("Smoke boots") { layer = 2 };
        go.transform.position = s.transform.TransformPoint(s.Deck) + Vector3.up * 0.3f;
        var legs = go.AddComponent<CharacterController>();
        legs.height = 1.75f; legs.radius = 0.32f; legs.center = Vector3.up * 0.9f; legs.stepOffset = 0.5f;
        float top = go.transform.position.y;
        for (int i = 0; i < 40; i++) legs.Move(new Vector3(0f, -0.06f, 0.06f));
        Check(legs.isGrounded && Mathf.Abs(go.transform.position.y - s.transform.TransformPoint(s.Deck).y) < 0.15f, n + ": the pilot walks on deck (stands " + (go.transform.position.y - top + 0.3f).ToString("0.00") + " m off it)");
        UnityEngine.Object.DestroyImmediate(go);
        if (n != "LONGHALL") return;
        var guest = BuildShip("guest", ShipPresets.Default.Blueprint, Faction.Ally);
        int clear = 0;
        for (int z = 0; z <= 14; z += 7)
        {
            guest.transform.position = s.transform.TransformPoint(new Vector3(0f, s.Deck.y + guest.Belly + 0.4f, z));
            guest.Body.velocity = Vector3.down * 2f;
            guest.Body.detectCollisions = true;
            s.Body.isKinematic = true;
            Physics.SyncTransforms();
            for (int i = 0; i < 80; i++) { guest.Body.AddForce(Vector3.down * 5f, ForceMode.Acceleration); Physics.Simulate(0.02f); }
            Vector3 l = s.transform.InverseTransformPoint(guest.transform.position);
            if (Mathf.Abs(l.y - s.Deck.y - guest.Belly) < 0.35f && Vector3.Angle(guest.transform.up, Vector3.up) < 6f) clear++;
        }
        Check(clear == 3, n + ": a friend's ship can set down on it (" + clear + " of 3 places)");
        s.Body.isKinematic = false;
        UnityEngine.Object.DestroyImmediate(guest.gameObject);
    }

    static void CheckWing(GameManager gm)
    {
        var bp = ShipPresets.All[Array.FindIndex(ShipPresets.All, p => p.name == "LONGHALL")].Blueprint.Clone();
        Check(Wing.CarriedBy(bp) == 5, "LONGHALL carries five fighters (" + Wing.CarriedBy(bp) + ")");
        var s = Alone("wing", bp, Faction.Player);
        gm.Ships.Clear(); gm.Ships.Add(s);
        Check(s.Wing != null && s.Wing.Total == 5 && s.Wing.Out == 0, "and they are aboard");
        var foe = BuildShip("raider", NpcData.LegionBlueprint(1), Faction.Enemy);
        foe.transform.position = s.transform.position + new Vector3(0f, 60f, 300f);
        gm.Ships.Add(foe);
        s.Wing.Tick(gm, 0.6f);
        Check(s.Wing.Out == 1, "the first is away as soon as there is trouble");
        for (int i = 0; i < 12; i++) s.Wing.Tick(gm, 1f);
        Check(s.Wing.Out == 5 && gm.Ships.Count == 7, "then the rest, and no more than there are (" + s.Wing.Out + ")");
        bool clear = true, count = (int)Get(gm, "CountFaction", Faction.Ally) == 0;
        foreach (var f in gm.Ships)
            if (f != s && f != foe)
            {
                clear &= f.FromHangar && !f.IsSolid && f.GetComponent<NPCController>() != null;
                RaycastHit hit;
                Vector3 v = f.Body.velocity.normalized;
                foreach (var h in Physics.RaycastAll(f.transform.position, v, 60f)) if (h.rigidbody == s.Body) clear = false;
            }
        Check(clear, "every one leaves through its mouth, clear of the ship");
        Check(count, "hangar fighters don't take the place of wingmen");
        Ship shot = null;
        foreach (var f in gm.Ships) if (f != s && f != foe) shot = f;
        gm.Ships.Remove(shot);
        UnityEngine.Object.DestroyImmediate(shot.gameObject);
        for (int i = 0; i < 4; i++) s.Wing.Tick(gm, 1f);
        Check(s.Wing.Lost == 1 && s.Wing.Out == 4 && s.Wing.Ready == 0, "one shot down is missed, and not replaced at once (lost " + s.Wing.Lost + ", out " + s.Wing.Out + ", ready " + s.Wing.Ready + ")");
        foreach (var f in new List<Ship>(gm.Ships)) if (f != s) UnityEngine.Object.DestroyImmediate(f.gameObject);
        gm.Ships.Clear();
        UnityEngine.Object.DestroyImmediate(s.gameObject);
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
            Check(ship.BlockCount == bp.Blocks.Count && (ship.Big || parts > bp.Blocks.Count),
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
