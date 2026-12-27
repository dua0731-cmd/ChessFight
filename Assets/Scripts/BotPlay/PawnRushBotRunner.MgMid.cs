using System;
using System.Reflection;
using ChessFight.Gameplay;
using ChessFight.Network;
using ChessFight.PawnRush;
using ChessFight.RagdollLab;
using UnityEngine;
using PawnState = ChessFight.RagdollLab.PawnState;

namespace ChessFight.BotPlay
{
    // The mini-games played (PawnRushBotRunner.Mg.cs), the middle zone's three:
    //   J (MgKnightPads, 왕궁 세탁장): the knight road helper (PawnRushBotRunner.Knight.cs) runs while the game is played too:
    //     every road a bot first (a piece stands on them), hop by hop to its gold tub (c7 / e7), taking the pieces on the way
    //     by standing on their tubs. There it waits (pressing the tub) until the game is done; once a teammate stands on each
    //     gold tub the king's tub rises, and one bot (the lowest number of those waiting on a gold tub) hops onto it and takes
    //     the king. A bot that has reached the gate strip stands there till the gate opens.
    //   E (MgBells, 왕궁 서고): a tower each (not rung, not taken by a teammate, the nearest): to the foot of its south face, then
    //     Grab and the move into the face (the pawn climbs itself), a rest on each 0.8 m ledge until the stamina is back, the
    //     next storey, the top's middle until its bell is rung; then the next tower (it walks off the top) or, with none left,
    //     it stands up there. After the game the way to the gate goes round the towers (the section's route runs straight
    //     through the middle column's: MgBellsAround).
    //   B (MgPlanks, 보수 중인 동관): to a pile with planks left (its inner side), a step at it with Grab held until it takes one;
    //     carrying (Grab kept down), to the near edge in front of the lowest free slot of a column (row 0, or the row before
    //     laid), then straight on along the column to CarryAhead short of the slot's middle, where it stands until the plank
    //     lays itself (HoverSeconds); Grab let go, back to a pile. A lying plank is taken like a pile when the piles are empty.
    public sealed partial class PawnRushBotRunner
    {
        static readonly PropertyInfo MgBellsRung = typeof(MgBells).GetProperty("Rung", MgInside);
        static readonly FieldInfo MgKingRest = typeof(MgKnightPads).GetField("kingRest", MgInside);
        static readonly PropertyInfo MgPlankBoard = typeof(MgPlanks).GetProperty("board", MgInside);
        static readonly FieldInfo MgPlankCarrier = typeof(MgPlanks).GetField("carrier", MgInside);

        string MgReadMid(MgGameRun g, MgKind kind)
        {
            g.Frame = g.Game.transform;
            switch (kind)
            {
                case MgKind.Knight:
                {
                    if (MgKingRest != null && MgKingRest.GetValue(g.Game) is Vector3 king)
                    {
                        g.King = king;
                        g.KingKnown = true;
                    }
                    return null;   // (without the king's tub the roads are still walked; the stand-in takes the king)
                }
                case MgKind.Bells:
                    g.Towers = ((MgBells)g.Game).Towers;
                    if (g.Towers == null || g.Towers.Length == 0) return "towers";
                    if (MgBellsRung == null || !(MgBellsRung.GetValue(g.Game) is bool[])) return "rung";
                    return null;
                case MgKind.Planks:
                    g.Planks = MgPlankBoard != null ? MgPlankBoard.GetValue(g.Game) as PlankBoard : null;
                    g.Carrier = MgPlankCarrier != null ? MgPlankCarrier.GetValue(g.Game) as ICharacterDriver[] : null;
                    if (g.Planks == null) return "plank_board";
                    if (g.Carrier == null) return "carrier";
                    return null;
            }
            return "kind";
        }

        // ------------------------------------------------------------------ J, the knight's road

        // The knight road helper plays the game too (PawnRushBotRunner.KnightStep's guard).
        bool MgKnightPlays(MgKnightPads game) =>
            !NoMgPlay && !NoKnightRoad && !(mgGames.TryGetValue(game, out var g) && g.Ended && !game.Completed);

        bool MgKnightStep(Bot b, MgRun r, float clock, Vector3 hips, ref PawnInput input)
        {
            if (NoKnightRoad) return false;
            var k = b.Knight;
            var game = (MgKnightPads)r.G.Game;
            if (k != null && k.Way != null && k.Way.Game == game)
            {
                // (the road noted in Level: the frame releases Target every frame this returns false)
                if (r.Level != k.Lane)
                {
                    r.Level = k.Lane;
                    r.TaskSince = clock;
                    log.Line("mg_task", clock).S("bot", b.Name).I("team", b.Team).S("task", "road").S("target", string.Join(" ", k.Way.Lanes[k.Lane])).End();
                }
                if (!k.Done) return false;   // (the knight road helper has its input)
                // Out on the gate strip, the gate still shut: stand there.
                var at = r.G.Frame.InverseTransformPoint(hips);
                if (at.z >= MgKnightPads.North - .2f && at.y > -.3f)
                {
                    if (KnightBack(b, clock)) return false;   // (on its way back: PawnRushBotRunner.KnightFetch.cs has its input)
                    input = default;
                    input.aim = MgFlat(r.G.Frame.forward);
                    b.Waiting = true;
                    // (as people wait there: a step, a look back at the others, a hop)
                    if (b.Smart != null && !NoBrawl && !SmartBot.NoRoomFight)
                    {
                        var t = RoomOf(b);
                        if (clock >= t.SpotNext)
                        {
                            t.SpotNext = clock + 3f + 5f * (float)t.R.NextDouble();
                            t.Stand = r.G.Frame.TransformPoint(new Vector3(Mathf.Lerp(-1.3f, 1.3f, (float)t.R.NextDouble()), at.y, Mathf.Clamp(at.z, MgKnightPads.North + .15f, MgKnightPads.North + .9f)));
                        }
                        RoomStand(b, t, clock, -r.G.Frame.forward, ref input);
                    }
                    return true;
                }
            }
            return false;
        }

        // On its gold tub (its plan's next step is the last hop) while the game is not done: hold there, pressing it - or,
        // the king's tub up, the hop onto it (the lowest-numbered bot of those waiting on a gold tub). True: input set here.
        bool MgKnightHold(Bot b, KnightRun k, MgKnightPads game, Vector3 hips, float clock, ref PawnInput input)
        {
            int next = k.At + 1;
            if (k.At < 0 || next >= k.Plan.Count || (k.Plan[next] != KnightExit && k.Plan[next] != KnightKing)) { k.HoldAt = -1f; return false; }
            var w = k.Way;
            mgGames.TryGetValue(game, out var g);
            // (up for the king only: once he was taken the others too went over his tub to the strip, and nobody was left on the
            // roads for the pieces still there - a whole match, 12-27)
            bool up = game.KingRaise >= KnightRoad.RaisedEnough && KnightKingLeft(w);
            if (k.Plan[next] == KnightKing)
            {
                if (up || k.Phase > 0) return false;
                k.Plan[next] = KnightExit;   // (sunk again before the hop, or the king taken: back to waiting)
            }
            if (up && g != null && g.KingKnown && MgKingTaker(b, w))
            {
                // Down on the king's tub off the king (in its middle), toward the tub it hops from.
                var from = w.Mid[k.Plan[k.At]];
                var away = MgFlat(from - g.King);
                w.King = g.King + (away.sqrMagnitude > 1e-4f ? away.normalized * .5f : Vector3.zero);
                k.Plan[next] = KnightKing;
                k.Phase = 0;
                k.Waited = k.HoldAt = -1f;
                log.Line("mg_task", clock).S("bot", b.Name).I("team", b.Team).S("task", "king").S("target", w.Names[k.Plan[k.At]] + ">d8").End();
                return false;
            }
            if (KnightFetch(b, k, clock)) return false;
            // Hold on the gold tub, a little off its middle (two may wait on one).
            var move = MgGoTo(hips, w.Frame.TransformPoint(KnightAside(b, k)), 1f, .2f) * .6f;
            input = default;
            input.move = move;
            input.aim = move.sqrMagnitude > 1e-4f ? move.normalized : MgFlat(w.Frame.forward);
            b.Waiting = true;
            return true;
        }

        // The bot that takes the king: the lowest index of the team's bots waiting on a gold tub (or already hopping to it).
        bool MgKingTaker(Bot b, KnightWay w)
        {
            foreach (var o in bots)
            {
                if (o.Team != b.Team || o.Pawn == null) continue;
                var ok = o.Knight;
                if (ok == null || ok.Way != w || ok.Done || ok.At < 0 || ok.At + 1 >= ok.Plan.Count) continue;
                int n = ok.Plan[ok.At + 1];
                if (n == KnightKing && o != b) return false;
                if (n != KnightExit && n != KnightKing) continue;
                if (o.Index < b.Index) return false;
            }
            return true;
        }

        // ------------------------------------------------------------------ E, the bell towers

        const float BellFootBack = .7f, BellRestStamina = .9f, BellMaxRest = 10f, BellLatchTimeout = 1.5f;

        static float BellFaceZ(Vector3 t, int storey)
        {
            int n = BellTowers.Storeys(t.y);
            return t.z - MgBells.Top * .5f - (n - 1 - storey) * MgBells.Ledge;
        }

        bool MgBellsStep(Bot b, MgRun r, float clock, Vector3 hips, ref PawnInput input)
        {
            var g = r.G;
            var frame = g.Frame;
            var towers = g.Towers;
            var rung = MgBellsRung.GetValue(g.Game) as bool[];
            if (rung == null) return false;
            var pawn = b.Pawn;
            var p = frame.InverseTransformPoint(hips);
            var fwd = MgFlat(frame.forward).normalized;
            if (r.Target >= towers.Length || (r.Target >= 0 && r.Target < rung.Length && rung[r.Target])) MgRelease(b, r);
            if (r.Target < 0)
            {
                int best = -1;
                float bestD = float.MaxValue;
                for (int i = 0; i < towers.Length && i < rung.Length; i++)
                {
                    if (rung[i] || MgTaken(g, i, b) || MgAvoided(r, i, clock)) continue;
                    var foot0 = new Vector3(towers[i].x, 0f, BellFaceZ(towers[i], 0) - BellFootBack);
                    float d = new Vector2(foot0.x - p.x, foot0.z - p.z).magnitude;
                    if (d < bestD) { bestD = d; best = i; }
                }
                if (best < 0)
                {
                    // Nothing left to take: on a top, stand there; else the strip, as before.
                    if (MgOnSomeTop(towers, p) >= 0) { MgInput(ref input, Vector3.zero, fwd, false, false); return true; }
                    return false;
                }
                MgClaim(b, r, best, "bell", "tower" + (best + 1), clock);
                r.Mode = 0;
                r.Level = -1;
            }
            var t = towers[r.Target];
            int storeys = BellTowers.Storeys(t.y);
            bool wall = pawn.Climbing || pawn.ToppingOut;
            // On its top: to the middle, and stand till the bell rings.
            if (Mathf.Abs(p.x - t.x) <= MgBells.Top * .5f + .3f && Mathf.Abs(p.z - t.z) <= MgBells.Top * .5f + .3f && p.y >= t.y - .4f && !wall)
            {
                if (r.ArriveAt < 0f)
                {
                    r.ArriveAt = clock;
                    log.Line("mg_task", clock).S("bot", b.Name).I("team", b.Team).S("task", "bell_top").S("target", "tower" + (r.Target + 1))
                       .F("climb_s", clock - r.TaskSince, "0.#").End();
                }
                var mid = frame.TransformPoint(new Vector3(t.x, t.y, t.z));
                MgInput(ref input, MgGoTo(hips, mid, .8f, .2f) * .6f, fwd, false, false);
                return true;
            }
            if (clock - r.TaskSince > 90f)
            {
                MgGiveUp(b, r, "bell", "tower" + (r.Target + 1), "too_long", clock, 20f);
                MgInput(ref input, Vector3.zero, fwd, false, false);
                return true;
            }
            if (wall)
            {
                // On the face: Grab and the move into it (RagdollPawn climbs; it tops out onto the ledge by itself).
                r.ReachSince = -1f;
                r.LedgeAt = -1f;
                MgInput(ref input, fwd, fwd, false, true);
                return true;
            }
            if (!pawn.Grounded) { MgInput(ref input, Vector3.zero, fwd, false, false); return true; }
            // Which level it stands on: the ground (0) or the ledge over storey s (s + 1), by its height.
            int level = Mathf.Clamp(Mathf.RoundToInt((p.y - .3f) / BellTowers.Storey), 0, storeys);
            bool onThis = level == 0 || (Mathf.Abs(p.x - t.x) <= MgBells.Top * .5f + .2f && p.z >= BellFaceZ(t, level - 1) - .3f && p.z <= t.z + MgBells.Top * .5f + .3f);
            if (level > 0 && !onThis)
            {
                // On another tower's ledge or top (a fall): walk off it toward its own foot.
                level = 0;
            }
            if (level != r.Level)
            {
                r.Level = level;
                r.LedgeAt = clock;
                r.ReachSince = -1f;
                r.Tries = 0;
            }
            float faceZ = BellFaceZ(t, Mathf.Min(level, storeys - 1));
            var foot = new Vector3(t.x, p.y, faceZ - BellFootBack);
            if (level == 0)
            {
                var footW = frame.TransformPoint(new Vector3(foot.x, p.y, foot.z));
                float d = new Vector2(foot.x - p.x, foot.z - p.z).magnitude;
                if (r.ReachSince < 0f && d > .35f)
                {
                    // (from the north or a side: round the tower's footprint first, to the south of it)
                    Vector3 to = footW;
                    if (p.z > faceZ - .2f && Mathf.Abs(p.x - t.x) < MgBells.Top * .5f + 1.2f)
                        to = frame.TransformPoint(new Vector3(t.x + (p.x >= t.x ? 1f : -1f) * (MgBells.Top * .5f + 1.3f), p.y, Mathf.Min(p.z, foot.z)));
                    var move = MgGoTo(hips, to, 1f, .2f);
                    MgInput(ref input, move, move, d > 6f && MgSprint(r, b), false);
                    return true;
                }
            }
            // At its foot (the ground or a ledge): a breath first (the grip let go: a climb ended with Grab held cannot take
            // hold again until it is let go), the stamina back, then Grab and the move into the face.
            if (r.ReachSince < 0f)
            {
                float stamina = b.Driver != null ? b.Driver.Stamina01 : 1f;
                if (clock - r.LedgeAt < .4f || (stamina < BellRestStamina && clock - r.LedgeAt < BellMaxRest))
                {
                    var hold = level == 0 ? MgGoTo(hips, frame.TransformPoint(foot), 1f, .15f) * .5f : Vector3.zero;
                    MgInput(ref input, hold, fwd, false, false);
                    return true;
                }
                r.ReachSince = clock;
            }
            if (clock - r.ReachSince > BellLatchTimeout)
            {
                r.Tries++;
                r.ReachSince = -1f;
                r.LedgeAt = clock;
                if (r.Tries >= 5)
                {
                    MgGiveUp(b, r, "bell", "tower" + (r.Target + 1), "no_latch", clock, 20f);
                    MgInput(ref input, Vector3.zero, fwd, false, false);
                    return true;
                }
                MgInput(ref input, Vector3.zero, fwd, false, false);
                return true;
            }
            MgInput(ref input, fwd, fwd, false, true);
            return true;
        }

        static int MgOnSomeTop(Vector3[] towers, Vector3 p)
        {
            for (int i = 0; i < towers.Length; i++)
                if (Mathf.Abs(p.x - towers[i].x) <= MgBells.Top * .5f + .3f && Mathf.Abs(p.z - towers[i].z) <= MgBells.Top * .5f + .3f && p.y >= towers[i].y - .4f)
                    return i;
            return -1;
        }

        // After the game: on the ground in front of a tower that stands in the way to the gate (the route's line, the station's
        // middle, runs through the middle column's towers: sweep s1, bots stood against their south faces until rescued), to
        // its side and past its north face. True: input set here.
        bool MgBellsAround(Bot b, MgBells game, MissionStation station, ref PawnInput input)
        {
            var pawn = b.Pawn;
            if (pawn == null || pawn.Hips == null || pawn.State != PawnState.Active || pawn.Climbing) return false;
            var hips = pawn.Hips.position;
            if (!InStation(station, hips)) return false;
            var frame = game.transform;
            var p = frame.InverseTransformPoint(hips);
            if (p.y > 1.5f) return false;   // (up on a tower: the route's own way down)
            var towers = game.Towers;
            const float Clear = .9f;
            for (int i = 0; i < towers.Length; i++)
            {
                var t = towers[i];
                float half = MgBells.Top * .5f, south = BellFaceZ(t, 0), north = t.z + half;
                // in its shadow: south of its north face (and not far south), within its width and a margin
                if (p.z > north + .3f || p.z < south - 4f || Mathf.Abs(p.x - t.x) > half + Clear + .6f) continue;
                // (the gate's way: toward the station's middle line; which side by where it stands)
                float sideX = t.x + (p.x >= t.x ? 1f : -1f) * (half + Clear + .3f);
                var to = Mathf.Abs(p.x - t.x) < half + Clear - .1f && p.z < south ? new Vector3(sideX, p.y, Mathf.Min(p.z, south - .6f))
                                                                               : new Vector3(sideX, p.y, north + 1.2f);
                var move = MgGoTo(hips, frame.TransformPoint(to), 1f, .1f);
                if (move.sqrMagnitude < 1e-4f) move = MgFlat(frame.forward).normalized * .6f;
                MgInput(ref input, move, move, false, false);
                return true;
            }
            return false;
        }

        // ------------------------------------------------------------------ B, the plank bridge

        const float PlankPileStand = .55f, PlankEdgeZ = 5.2f;

        // The plank this bot carries, or -1.
        static int MgCarried(MgGameRun g, Bot b)
        {
            var board = g.Planks;
            for (int i = 0; i < board.Planks && i < g.Carrier.Length; i++)
                if (board.State[i] == PlankState.Carried && ReferenceEquals(g.Carrier[i], b.Driver)) return i;
            return -1;
        }

        bool MgPlanksStep(Bot b, MgRun r, float clock, Vector3 hips, ref PawnInput input)
        {
            var g = r.G;
            var frame = g.Frame;
            var board = g.Planks;
            var layout = board.Layout;
            var p = frame.InverseTransformPoint(hips);
            var fwd = MgFlat(frame.forward).normalized;
            int carried = MgCarried(g, b);
            const int SlotKey = 100, LyingKey = 10;
            if (carried >= 0)
            {
                // Carrying (Grab kept down): to the lowest free slot of a column, along the column.
                if (r.Mode != 1)
                {
                    MgRelease(b, r);
                    r.Mode = 1;
                    r.ModeAt = clock;
                }
                int slot = r.Target - SlotKey;
                if (r.Target < SlotKey || layout.IsLaid(board.Laid, slot)) { MgRelease(b, r); slot = -1; }
                if (slot < 0)
                {
                    int best = -1;
                    float bestD = float.MaxValue;
                    for (int s = 0; s < layout.Slots; s++)
                    {
                        if (layout.IsLaid(board.Laid, s)) continue;
                        int row = s / PlankBridge.Columns;
                        if (row > 0 && !layout.IsLaid(board.Laid, s - PlankBridge.Columns)) continue;
                        float d = row * 50f + Mathf.Abs(layout.SlotX(s) - p.x) + (MgTaken(g, SlotKey + s, b) ? 20f : 0f);
                        if (d < bestD) { bestD = d; best = s; }
                    }
                    if (best < 0) { MgInput(ref input, Vector3.zero, fwd, false, true); return true; }
                    slot = best;
                    MgClaim(b, r, SlotKey + slot, "lay", "slot" + (slot + 1), clock);
                    r.Mode = 1;
                }
                if (clock - r.TaskSince > 30f)
                {
                    // (let go: the plank lies where it is or goes home)
                    MgGiveUp(b, r, "lay", "slot" + (slot + 1), "too_long", clock, 0f);
                    r.Mode = 2;
                    r.ModeAt = clock;
                    MgInput(ref input, Vector3.zero, fwd, false, false);
                    return true;
                }
                float sx = layout.SlotX(slot), sz = layout.SlotZ(slot) - (MgPlanks.CarryGap + layout.Row * .5f);
                Vector3 to;
                float slow = 1f;
                if (Mathf.Abs(p.x - sx) > .35f)
                    // over to the column in front of the chasm (back off the bridge first if it is on another column)
                    to = p.z > PlankBridge.Chasm0 - .2f ? new Vector3(p.x, p.y, PlankEdgeZ) : new Vector3(sx, p.y, Mathf.Min(p.z, PlankEdgeZ));
                else
                {
                    to = new Vector3(sx, p.y, sz);
                    slow = .8f;
                }
                var move = MgGoTo(hips, frame.TransformPoint(to), slow, .12f);
                // (near the spot: slow, straight along the column, so the plank faces the slot)
                if (Mathf.Abs(p.x - sx) <= .35f && move.sqrMagnitude > 1e-4f && Mathf.Abs(sz - p.z) < 1.5f) move = move.normalized * .45f;
                MgInput(ref input, move, move.sqrMagnitude > 1e-4f ? move : fwd, false, true);
                return true;
            }
            // Just laid (or let go): Grab up for a moment before the next take.
            if (r.Mode != 0)
            {
                if (r.Mode == 1)
                {
                    log.Line("mg_task", clock).S("bot", b.Name).I("team", b.Team).S("task", "laid").S("target", r.Target >= SlotKey ? "slot" + (r.Target - SlotKey + 1) : "-")
                       .I("laid", layout.Count(board.Laid)).End();
                    MgRelease(b, r);
                }
                r.Mode = 0;
                r.ModeAt = clock;
            }
            if (clock - r.ModeAt < .4f)
            {
                MgInput(ref input, Vector3.zero, fwd, false, false);
                return true;
            }
            // To take one: a pile with planks left (fewer teammates going there than it has), else a plank lying about.
            bool valid = r.Target >= 0 && (r.Target < PlankBridge.Piles ? board.Stock(r.Target) > 0
                : r.Target >= LyingKey && r.Target < LyingKey + board.Planks && board.State[r.Target - LyingKey] == PlankState.Lying);
            if (!valid) MgRelease(b, r);
            if (r.Target < 0)
            {
                int best = -1;
                float bestD = float.MaxValue;
                for (int pile = 0; pile < PlankBridge.Piles; pile++)
                {
                    int stock = board.Stock(pile), going = 0;
                    foreach (var kv in mgRuns)
                        if (kv.Key != b && kv.Value.G == g && kv.Value.Target == pile && kv.Value.Mode == 0) going++;
                    if (stock <= going || MgAvoided(r, pile, clock)) continue;
                    float d = new Vector2(MgPileSpot(pile, 0).x - p.x, MgPileSpot(pile, 0).z - p.z).magnitude;
                    if (d < bestD) { bestD = d; best = pile; }
                }
                if (best < 0)
                    for (int i = 0; i < board.Planks; i++)
                    {
                        if (board.State[i] != PlankState.Lying || MgTaken(g, LyingKey + i, b) || MgAvoided(r, LyingKey + i, clock)) continue;
                        float d = new Vector2(board.X[i] - p.x, board.Z[i] - p.z).magnitude;
                        if (d < bestD) { bestD = d; best = LyingKey + i; }
                    }
                if (best < 0) return false;
                // (a pile is shared: no claim in the table, the count above keeps it to its stock)
                if (best < PlankBridge.Piles)
                {
                    r.Target = best;
                    r.TaskSince = clock;
                    r.ArriveAt = r.ReachSince = -1f;
                    r.Tries = 0;
                    log.Line("mg_task", clock).S("bot", b.Name).I("team", b.Team).S("task", "take").S("target", "pile" + (best + 1)).End();
                }
                else MgClaim(b, r, best, "take", "plank" + (best - LyingKey + 1), clock);
            }
            Vector3 spot, at;
            if (r.Target < PlankBridge.Piles)
            {
                int lane = 0;
                foreach (var kv in mgRuns)
                    if (kv.Key != b && kv.Value.G == g && kv.Value.Target == r.Target && kv.Value.Mode == 0 && kv.Key.Index < b.Index) lane++;
                spot = MgPileSpot(r.Target, lane);
                at = new Vector3(PlankBridge.PileCentreX(r.Target), p.y, spot.z);
            }
            else
            {
                int i = r.Target - LyingKey;
                at = new Vector3(board.X[i], p.y, board.Z[i]);
                var away = new Vector3(p.x - at.x, 0f, p.z - at.z);
                spot = at + (away.sqrMagnitude > 1e-4f ? away.normalized : Vector3.back) * .6f;
            }
            spot.y = p.y;
            string name = r.Target < PlankBridge.Piles ? "pile" + (r.Target + 1) : "plank" + (r.Target - LyingKey + 1);
            float toSpot = new Vector2(spot.x - p.x, spot.z - p.z).magnitude;
            if (r.ReachSince < 0f && toSpot > .3f)
            {
                if (clock - r.TaskSince > 25f)
                {
                    MgGiveUp(b, r, "take", name, "unreached", clock, 10f);
                    MgInput(ref input, Vector3.zero, fwd, false, false);
                    return true;
                }
                var move = MgGoTo(hips, frame.TransformPoint(spot), 1f, .15f);
                MgInput(ref input, move, move, toSpot > 6f && MgSprint(r, b), false);
                return true;
            }
            // A step at it with Grab held (the game takes it once a hand is within PickReach).
            if (r.ReachSince < 0f) r.ReachSince = clock;
            var toward = MgFlat(frame.TransformPoint(at) - hips);
            if (clock - r.ReachSince > 2f)
            {
                r.Tries++;
                r.ReachSince = -1f;
                r.ModeAt = clock;
                r.Mode = 0;
                if (r.Tries >= 4) MgGiveUp(b, r, "take", name, "no_take", clock, 10f);
                MgInput(ref input, Vector3.zero, toward, false, false);
                return true;
            }
            MgInput(ref input, toward.sqrMagnitude > 1e-4f ? toward.normalized * .35f : Vector3.zero, toward, false, true);
            return true;
        }

        // Where a bot stands to take from a pile: on its inner side (toward the station's middle), PlankPileStand off it;
        // a second one 1 m further along it.
        static Vector3 MgPileSpot(int pile, int lane)
        {
            float cx = PlankBridge.PileCentreX(pile), inward = cx < 0f ? 1f : -1f;
            float z = PlankBridge.PileZ + ((lane % 2) == 0 ? -.45f : .45f);
            return new Vector3(cx + inward * (PlankBridge.PlankWidth * .5f + PlankPileStand), 0f, z);
        }
    }
}
