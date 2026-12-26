using System;
using System.Collections.Generic;
using UnityEngine;

// Every change the shipyard can make to a design, with its price, and how to take
// it back. No GameObjects: ShipBuilder shows what this decides.
//
// An edit is drawn up first (Draft: exactly which blocks, what it costs, or why
// not) and only then carried out, so the ghost on screen and what you get can't differ.
public class YardEdit
{
    public struct Change
    {
        public Vector3Int at;
        public bool had, has;
        public BlockDef was, now;
    }

    public class Draft
    {
        public readonly List<Change> cells = new List<Change>();
        public int cost;       // below 0: money back
        public string no = ""; // why it can't be done
        public bool Ok => no.Length == 0 && cells.Count > 0;
    }

    class Step
    {
        public Change[] cells = none;
        public int paid;
        public Vector3Int ballast0, ballast1;
        public int yaw0, yaw1, pitch0, pitch1;
        public bool open; // a slider still being dragged: the next bit joins it
    }

    public const int MostBlocks = ShipBlueprint.MaxBlocks, MostSteps = 200;
    static readonly Change[] none = new Change[0];
    static readonly Vector3Int[] faces =
    {
        new Vector3Int(1, 0, 0), new Vector3Int(-1, 0, 0), new Vector3Int(0, 1, 0),
        new Vector3Int(0, -1, 0), new Vector3Int(0, 0, 1), new Vector3Int(0, 0, -1),
    };
    static readonly Vector3Int up = new Vector3Int(0, 1, 0), core = new Vector3Int(0, 0, 0);

    public readonly ShipBlueprint Ship;
    public bool Mirror;                   // whatever is done on one wing is done on the other
    public Action<IList<Change>> Changed; // after the design has changed; empty for a new trim
    readonly List<Step> past = new List<Step>(), future = new List<Step>();

    public YardEdit(ShipBlueprint ship) { Ship = ship; }

    public bool CanUndo => past.Count > 0;
    public bool CanRedo => future.Count > 0;

    public static Vector3Int Across(Vector3Int p) => new Vector3Int(-p.x, p.y, p.z);

    // The same block on the other wing.
    public static BlockDef Mirrored(BlockDef d)
    {
        if (Shapes.Fits(d.type)) { if (d.shape != Shape.Cube) d.turn = Turn.Mirror(d.shape, d.turn); }
        else if (ShipBlueprint.Pushes(d.type) && d.turn != 0)
        {
            int yaw, pitch;
            Tilt.Read(d.turn, out yaw, out pitch);
            d.turn = Tilt.Code(-yaw, pitch);
        }
        return d;
    }

    // "" when this pilot can place it; otherwise what to do about it.
    public static string Locked(BlockDef d)
    {
        if (!Crafting.Known(d.mat)) return Mats.Of(d.mat).name + ": make it once at the bench";
        if (Progression.Unlocked(d.type, d.mk)) return "";
        int level = Progression.LevelOf(d.type, d.mk);
        string name = ShipBlueprint.TypeName(d.type) + (d.mk > 1 ? " " + ShipBlueprint.MarkName(d.mk) : "");
        return Progression.Level < level ? name + " comes at level " + level : name + " comes later in the story";
    }

    // ── Drawing up ───────────────────────────────────────────────────────────
    // Reused by the pointer every time it moves, so these fill a draft they are given.

    readonly HashSet<Vector3Int> seen = new HashSet<Vector3Int>();
    readonly Queue<Vector3Int> queue = new Queue<Vector3Int>();
    readonly Dictionary<Vector3Int, BlockDef> wanted = new Dictionary<Vector3Int, BlockDef>();

    // New blocks in empty cells. Only the ones that end up joined to the ship.
    public void Place(Draft d, List<Vector3Int> cells, BlockDef def)
    {
        Clear(d);
        wanted.Clear();
        bool left = cells.Count > 0 && cells[0].x < 0;
        BlockDef other = Mirrored(def);
        foreach (var p in cells)
        {
            // A plate across the middle is one half each way.
            bool far = Mirror && p.x != 0 && p.x < 0 != left;
            Want(p, far ? other : def);
            if (Mirror && p.x != 0) Want(Across(p), far ? def : other);
        }
        queue.Clear();
        foreach (var kv in wanted) if (Ship.Touches(kv.Key)) queue.Enqueue(kv.Key);
        while (queue.Count > 0)
        {
            var p = queue.Dequeue();
            BlockDef now;
            if (!wanted.TryGetValue(p, out now)) continue;
            wanted.Remove(p);
            d.cells.Add(new Change { at = p, has = true, now = now });
            foreach (var f in faces) if (wanted.ContainsKey(p + f)) queue.Enqueue(p + f);
        }
        if (d.cells.Count == 0) { d.no = "No room there"; return; }
        Room(d, def.type);
        Price(d, def);
    }

    // The limits are the blueprint's (Refuse), which counts one block at a time.
    void Room(Draft d, BlockType t)
    {
        int more = 0, same = 0;
        foreach (var c in d.cells)
        {
            if (!c.had) { more++; if (d.no.Length == 0) d.no = Ship.Refuse(c.at, c.now) ?? ""; }
            if (!c.had || c.was.type != t) same++;
        }
        if (d.no.Length > 0) return;
        if (Ship.Blocks.Count + more > MostBlocks) d.no = MostBlocks + " blocks is the biggest ship there is";
        else if (t == BlockType.Turret && Ship.Count(t) + same > ShipBlueprint.MaxTurrets) d.no = ShipBlueprint.MaxTurrets + " turrets is all one core can aim";
        else if (t == BlockType.Hangar && Ship.Count(t) + same > ShipBlueprint.MaxHangars) d.no = ShipBlueprint.MaxHangars + " hangars is all one ship can run";
    }

    void Want(Vector3Int p, BlockDef def) { if (!Ship.Blocks.ContainsKey(p) && !wanted.ContainsKey(p)) wanted[p] = def; }

    // Blocks out, and with them whatever they alone were holding on.
    public void Take(Draft d, List<Vector3Int> cells)
    {
        Clear(d);
        seen.Clear(); // the ones going
        foreach (var p in cells)
        {
            if (Ship.Blocks.ContainsKey(p) && p != core) seen.Add(p);
            if (Mirror && Ship.Blocks.ContainsKey(Across(p)) && p != core) seen.Add(Across(p));
        }
        if (seen.Count == 0) { d.no = cells.Contains(core) ? "The core stays: everything is built on it" : "Nothing there"; return; }
        foreach (var p in seen) Lose(d, p);
        seen.Add(core);
        queue.Clear();
        queue.Enqueue(core);
        while (queue.Count > 0)
        {
            var p = queue.Dequeue();
            foreach (var f in faces) if (Ship.Blocks.ContainsKey(p + f) && seen.Add(p + f)) queue.Enqueue(p + f);
        }
        if (seen.Count < Ship.Blocks.Count) foreach (var p in Ship.Blocks.Keys) if (!seen.Contains(p)) Lose(d, p);
        Price(d, default(BlockDef));
    }

    void Lose(Draft d, Vector3Int p) => d.cells.Add(new Change { at = p, had = true, was = Ship.Blocks[p] });

    // whole: the blocks become the one in hand. Otherwise only what they are made of changes.
    public void Paint(Draft d, List<Vector3Int> cells, BlockDef def, bool whole)
    {
        Clear(d);
        if (!whole && !Shapes.Fits(def.type)) { d.no = "Pick a material to paint with"; return; }
        seen.Clear();
        bool core0 = false;
        foreach (var p in cells)
        {
            core0 |= p == core;
            Redo(d, p, def, whole);
            if (Mirror && p.x != 0) Redo(d, Across(p), Mirrored(def), whole);
        }
        if (seen.Count == 0) d.no = core0 ? "The core stays as it is" : whole ? "Nothing there" : "Only hull and armor can be painted";
        else if (d.cells.Count == 0) d.no = whole ? "It is that already" : "It is made of that already";
        else { if (whole) Room(d, def.type); Price(d, whole ? def : new BlockDef(BlockType.Hull, def.mk, def.mat, Shape.Cube, 0)); }
    }

    void Redo(Draft d, Vector3Int p, BlockDef def, bool whole)
    {
        BlockDef was;
        if (p == core || !Ship.Blocks.TryGetValue(p, out was) || !whole && !Shapes.Fits(was.type) || !seen.Add(p)) return;
        BlockDef now = def;
        if (!whole) now = new BlockDef(was.type, was.type == BlockType.Hull && def.mat == 0 ? def.type == BlockType.Hull ? def.mk : 1 : was.mk, def.mat, was.shape, was.turn);
        else if (was.shape == def.shape && (was.type == def.type || Shapes.Fits(was.type) && Shapes.Fits(def.type))) now.turn = was.turn; // it already faces the right way
        if (!now.Same(was)) d.cells.Add(new Change { at = p, had = true, has = true, was = was, now = now });
    }

    static void Clear(Draft d) { d.cells.Clear(); d.cost = 0; d.no = ""; }

    void Price(Draft d, BlockDef def)
    {
        foreach (var c in d.cells) d.cost += (c.has ? Progression.CostOf(c.now) : 0) - (c.had ? Progression.CostOf(c.was) : 0);
        if (d.no.Length > 0) return;
        if (def.type != BlockType.Core) d.no = Locked(def);
        if (d.no.Length == 0 && d.cost > Progression.Credits) d.no = "That costs " + d.cost + " cr. You have " + Progression.Credits;
    }

    // ── Carrying out ─────────────────────────────────────────────────────────

    public bool Do(Draft d) => d.Ok && Do(d.cells.ToArray(), d.cost, Ship.Ballast, Ship.Yaw, Ship.Pitch);

    bool Do(Change[] cells, int cost, Vector3Int ballast, int yaw, int pitch)
    {
        if (cells.Length == 0 && ballast == Ship.Ballast && yaw == Ship.Yaw && pitch == Ship.Pitch) return true; // nothing to undo
        var s = New();
        s.cells = cells;
        s.paid = cost;
        s.ballast1 = ballast; s.yaw1 = yaw; s.pitch1 = pitch;
        if (!Go(s, false)) return false;
        Keep(s);
        return true;
    }

    Step New() => new Step { ballast0 = Ship.Ballast, yaw0 = Ship.Yaw, pitch0 = Ship.Pitch };

    void Keep(Step s)
    {
        future.Clear();
        EndDrag(); // whatever was being dragged is over, or a later undo would leave it open
        past.Add(s);
        if (past.Count > MostSteps) past.RemoveAt(0);
    }

    bool Go(Step s, bool back)
    {
        int pay = back ? -s.paid : s.paid;
        if (!Progression.TrySpend(pay)) return false;
        Progression.Refund(-pay);
        for (int i = 0; i < s.cells.Length; i++)
        {
            var c = s.cells[i];
            if (back ? c.had : c.has) Ship.Blocks[c.at] = back ? c.was : c.now;
            else Ship.Blocks.Remove(c.at);
        }
        if (back) Ship.SetTrim(s.ballast0, s.yaw0, s.pitch0); // also what marks the design as changed
        else Ship.SetTrim(s.ballast1, s.yaw1, s.pitch1);
        if (Changed != null) Changed(back ? Backwards(s.cells) : s.cells);
        return true;
    }

    static Change[] Backwards(Change[] cells)
    {
        var o = new Change[cells.Length];
        for (int i = 0; i < o.Length; i++) o[i] = new Change { at = cells[i].at, had = cells[i].has, has = cells[i].had, was = cells[i].now, now = cells[i].was };
        return o;
    }

    // "" if it worked.
    public string Undo() => Step1(past, future, true, "Nothing to undo");
    public string Redo() => Step1(future, past, false, "Nothing to do again");

    string Step1(List<Step> from, List<Step> to, bool back, string empty)
    {
        if (from.Count == 0) return empty;
        var s = from[from.Count - 1];
        s.open = false;
        if (!Go(s, back)) return "That costs " + Mathf.Abs(s.paid) + " cr. You have " + Progression.Credits;
        from.RemoveAt(from.Count - 1);
        to.Add(s);
        return "";
    }

    // ── The whole ship ───────────────────────────────────────────────────────

    // Another design in this one's place, at the difference in price.
    public bool Swap(ShipBlueprint next) => Do(Between(next.Blocks), Progression.CostOf(next) - Progression.CostOf(Ship), next.Ballast, next.Yaw, next.Pitch);

    Change[] Between(Dictionary<Vector3Int, BlockDef> next)
    {
        var o = new List<Change>();
        foreach (var kv in Ship.Blocks)
        {
            BlockDef now;
            bool has = next.TryGetValue(kv.Key, out now);
            if (!has || !now.Same(kv.Value)) o.Add(new Change { at = kv.Key, had = true, has = has, was = kv.Value, now = now });
        }
        foreach (var kv in next)
            if (!Ship.Blocks.ContainsKey(kv.Key)) o.Add(new Change { at = kv.Key, has = true, now = kv.Value });
        return o.ToArray();
    }

    // Landing gear in the best open spot, by the blueprint's own choosing. "" if it went on.
    public string FitLanding()
    {
        var next = Ship.Clone();
        if (!next.FitLanding()) return "There is no open spot under the hull. Take a block off underneath";
        return Swap(next) ? "" : "Not enough credits";
    }

    // A quarter turn round the core, for a ship built facing sideways. The hull and
    // its shapes swing round; engines and guns still point ahead.
    public void TurnShip(bool right)
    {
        var axis = right ? up : new Vector3Int(0, -1, 0);
        var next = new Dictionary<Vector3Int, BlockDef>();
        foreach (var kv in Ship.Blocks)
        {
            var d = kv.Value;
            if (Shapes.Fits(d.type) && d.shape != Shape.Cube) d.turn = Turn.Quarter(d.turn, axis);
            next[Round(kv.Key, axis)] = d;
        }
        Do(Between(next), 0, Round(Ship.Ballast, axis), 0, 0);
    }

    static Vector3Int Round(Vector3Int p, Vector3Int axis) => new Vector3Int(0, p.y, 0) + Turn.Cross(axis, p);

    // ── How it flies ─────────────────────────────────────────────────────────

    // more: a slider being dragged, so all of it is one thing to undo.
    public void Trim(Vector3Int ballast, int yaw, int pitch, bool more = false)
    {
        var s = past.Count > 0 && past[past.Count - 1].open ? past[past.Count - 1] : null;
        if (s == null)
        {
            if (ballast == Ship.Ballast && yaw == Ship.Yaw && pitch == Ship.Pitch) return;
            Keep(s = New());
        }
        Ship.SetTrim(ballast, yaw, pitch);
        s.ballast1 = Ship.Ballast; s.yaw1 = Ship.Yaw; s.pitch1 = Ship.Pitch;
        s.open = more;
        if (Changed != null) Changed(none);
    }

    public void EndDrag() { if (past.Count > 0) past[past.Count - 1].open = false; }

    // "" if it flies straight now; otherwise why it can't, and what would help.
    public string LineUp()
    {
        var s = New();
        var b = Ship.Weigh();
        bool tilted = AnyTilt();
        if (!(tilted && b.Slide >= 2f) && Ship.LineUp()) { Trimmed(s); return ""; }
        if (tilted) // the nose turns to them instead, which leaves them straight on their mounts
        {
            var next = Ship.Clone();
            foreach (var kv in Ship.Blocks) if (ShipBlueprint.Pushes(kv.Value.type)) next.Blocks[kv.Key] = Tilted(kv.Key, 0).now;
            if (next.LineUp() && Swap(next)) return "";
        }
        if (b.push <= 0f) return "Add an engine first";
        if (b.True) return "It flies straight already";
        Vector3 way = b.centreBuilt - b.engineBuilt;
        if (way.z < 0.05f) return "The engines sit ahead of the weight. Put them further back";
        float yaw = Mathf.Abs(Mathf.Atan2(way.x, way.z)), pitch = Mathf.Abs(Mathf.Asin(way.normalized.y));
        int off = Mathf.CeilToInt(Mathf.Max(yaw, pitch) * Mathf.Rad2Deg);
        if (off > ShipBlueprint.MaxHeading / 10) return "The nose would have to turn " + off + "°, and 30 is the most. Move the engines nearer the middle";
        return "Not with these engines. Move them nearer the middle";
    }

    public string ShiftWeight()
    {
        var s = New();
        if (Ship.ShiftWeight()) { Trimmed(s); return ""; }
        if (Ship.Weigh().push <= 0f) return "Add an engine first";
        return AnyTilt() ? "The tilted engines pull against it. Straighten them first" : "The engines push past the edge of the hull. Move them in, or build some hull there";
    }

    void Trimmed(Step s)
    {
        s.ballast1 = Ship.Ballast; s.yaw1 = Ship.Yaw; s.pitch1 = Ship.Pitch;
        if (s.ballast0 == s.ballast1 && s.yaw0 == s.yaw1 && s.pitch0 == s.pitch1) return;
        Keep(s);
        if (Changed != null) Changed(none);
    }

    bool AnyTilt() { foreach (var kv in Ship.Blocks) if (ShipBlueprint.Pushes(kv.Value.type) && kv.Value.turn != 0) return true; return false; }

    // Everything as it was built: no ballast, nose ahead, engines straight.
    public void Reset()
    {
        var o = new List<Change>();
        foreach (var kv in Ship.Blocks) if (ShipBlueprint.Pushes(kv.Value.type) && kv.Value.turn != 0) o.Add(Tilted(kv.Key, 0));
        if (o.Count > 0 || Ship.Trimmed) Do(o.ToArray(), 0, core, 0, 0);
    }

    Change Tilted(Vector3Int p, int code)
    {
        var was = Ship.Blocks[p];
        return new Change { at = p, had = true, has = true, was = was, now = new BlockDef(was.type, was.mk, 0, Shape.Cube, code) };
    }

    // Steps right and up; zero for both puts it straight.
    public void TiltEngine(Vector3Int p, int right, int upward)
    {
        BlockDef d;
        if (!Ship.Blocks.TryGetValue(p, out d) || !ShipBlueprint.Pushes(d.type)) return;
        int yaw = 0, pitch = 0;
        if (right != 0 || upward != 0) Tilt.Read(d.turn, out yaw, out pitch);
        yaw = Mathf.Clamp(yaw + right, -Tilt.Most, Tilt.Most);
        pitch = Mathf.Clamp(pitch + upward, -Tilt.Most, Tilt.Most);
        int code = Tilt.Code(yaw, pitch), other = Tilt.Code(-yaw, pitch);
        var o = new List<Change>();
        if (code != d.turn) o.Add(Tilted(p, code));
        BlockDef twin;
        if (Mirror && p.x != 0 && Ship.Blocks.TryGetValue(Across(p), out twin) && ShipBlueprint.Pushes(twin.type) && twin.turn != other) o.Add(Tilted(Across(p), other));
        if (o.Count > 0) Do(o.ToArray(), 0, Ship.Ballast, Ship.Yaw, Ship.Pitch);
    }
}
