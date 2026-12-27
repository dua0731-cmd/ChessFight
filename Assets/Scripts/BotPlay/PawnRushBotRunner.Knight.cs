using System.Collections.Generic;
using ChessFight.Network;
using ChessFight.PawnRush;
using ChessFight.RagdollLab;
using UnityEngine;
using PawnState = ChessFight.RagdollLab.PawnState;

namespace ChessFight.BotPlay
{
    // 왕궁 세탁장 after the team's game (MgKnightPads, "the knight's road"). The stand-in finishes the game, but the way to the
    // gate is still the road: tubs standing out of the water a knight's move apart (middles 5 m apart, about 2 m of water
    // between), a pad in the middle of each. Space on a pad throws the pawn 7 m/s up with its run kept, on a fixed arc
    // (RagdollTuning launchSteer 0) under plain gravity (a launched pawn has no extra pull: RagdollPawn.BodyCarried), 1.43 s
    // in the air - so the run makes the hop: 2.5 m/s 3.6 m, a sprint's 3.6 m/s 5.1 m. Walking the route a bot stepped off
    // the entrance floor into the water, was put back on it 1.2 s later (MgWaterReturn) and did it again until the safety
    // net's rescue after 60 s: from the stand-in (or its arrival) to the next section every bot of rtj_1234 and rtj_4242
    // took 66 - 122 s, in the other games' sections 15 - 29 s (12-19).
    //
    // Here a bot takes a road of its own (by its slot), walks onto the road's first tub from the entrance floor and hops tub
    // to tub: to a spot behind the pad's middle on the line from the next tub, a short pause while that tub is taken, a run
    // at it (a sprint when the hop needs one), the jump where its arc (its run for 1.43 s) comes down on the next tub's
    // middle - within the pad's reach -, and a late dive in the air should it come down short. From the road's last tub (a
    // gold tub by the king's tub; an outer road hops across to one first) a last hop goes past the king's tub's side onto
    // the gate passage, and the route has the bot again. A bot in the water is put back on the last tub it stood on and goes
    // on from there. The pieces the stand-in left standing (MgKnightPads takes none once done) are kept clear of: the run's
    // line goes round a piece on its tub, a landing comes down off one. -botNoKnightRoad: the route, as before.
    //
    // 12-27, a whole match: six white bots came in over 60 s, one after another. The first two took the king and went on to the
    // gate strip; those behind took the nearest roads again, whose pieces were gone, and all six stood before the shut gate to the
    // match's end, three pieces untouched on the roads at the sides. So: a road with a piece nobody is on the way to comes first
    // (KnightLaneFor); one that waits on a gold tub goes back for such a piece, over the tubs, and comes again (KnightFetch);
    // the king's tub is hopped onto only for the king; one put back on the entrance floor begins anew; and with nobody left on
    // the roads the lowest-numbered of those on the strip goes back by the water (KnightPast). (PawnRushBotRunner.KnightFetch.cs)
    public sealed partial class PawnRushBotRunner
    {
        public static readonly bool NoKnightRoad = System.Array.IndexOf(BotPlayConfig.Args, "-botNoKnightRoad") >= 0;
        const int KnightExit = -2;
        const int KnightKing = -3;   // (the mini-game played, PawnRushBotRunner.MgMid.cs: the hop from a gold tub onto the king's tub)

        sealed class KnightWay
        {
            public MgKnightPads Game;
            public Transform Frame;                  // the game's: y 0 the tubs' tops, +z toward the gate
            public string[] Names;                   // the roads' tubs
            public Vector3[] Mid;                    // their middles (Frame)
            public Vector3[] Piece;                  // a piece standing on it (Frame); y under -50: none
            public string[][] Lanes;
            public float Half;                       // half a tub's side
            public float Flight;                     // a pad jump's seconds back down to its take-off's height
            public readonly Dictionary<int, Vector3> Exits = new Dictionary<int, Vector3>();   // a gold tub's last hop's landing
            public Vector3 King;                     // the king's tub's landing (Frame), for KnightKing
            public int[] PieceOf;                    // which of the game's pieces stands on it (-1: none)
            public int[][] Near;                     // the tubs a hop away from it
            public int[] Hops, Before, Queue;        // the ways over them from one (KnightReach)
            public int IndexOf(string name) => System.Array.IndexOf(Names, name);
        }

        sealed class KnightRun
        {
            public KnightWay Way;
            public readonly List<int> Plan = new List<int>();   // tubs (Way.Names) to its road's last, then KnightExit
            public int Lane, At = -1;                // At: the plan's step it last stood on (-1: the entrance floor)
            public int Phase;                        // 0 to the run-up spot, 1 the run, 2 the hop's flight
            public float PhaseAt, Pause, Waited = -1f, Since;
            public float SeenAt = -99f, StepAt;      // on the road last (or past it); its last step on
            public float HoldAt = -1f, Notice;       // waiting on its gold tub since; till it has looked round there
            public float StripAt = -1f, BackAt = -9f;   // past the roads with nobody left on them since; going back by the water (this frame)
            public bool Dove, Sprint, WasWet;
            public int Hops, Lands, Wet, Dives, Aborts;
            public bool Done;
        }

        readonly Dictionary<MgKnightPads, KnightWay> knightWays = new Dictionary<MgKnightPads, KnightWay>();
        readonly RaycastHit[] knightHits = new RaycastHit[16];

        static Vector3 KFlat(Vector3 v) => new Vector3(v.x, 0f, v.z);

        KnightWay KnightWayOf(MgKnightPads game, int team)
        {
            if (knightWays.TryGetValue(game, out var w)) return w;
            w = null;
            var road = game.Road;
            var frame = game.transform;
            if (road != null && road.Lanes != null && road.Squares != null && road.Squares.Length > 0)
            {
                int n = road.Squares.Length;
                var mid = new Vector3[n];
                var piece = new Vector3[n];
                var pieceOf = new int[n];
                bool all = true;
                for (int i = 0; i < n; i++)
                {
                    var pad = frame.Find("Jump pad " + road.Squares[i]);
                    if (pad == null) { all = false; break; }
                    mid[i] = frame.InverseTransformPoint(pad.position);
                    var p = frame.Find("Piece " + road.Squares[i]);
                    piece[i] = p != null ? frame.InverseTransformPoint(p.position) : new Vector3(0f, -99f, 0f);
                    pieceOf[i] = System.Array.IndexOf(road.PieceSquares, road.Squares[i]);
                }
                if (all)
                    w = new KnightWay
                    {
                        Game = game, Frame = frame, Names = road.Squares, Mid = mid, Piece = piece, Lanes = road.Lanes,
                        Half = road.SquareSize * .5f, Flight = 2f * KnightRoute.PadUp / Mathf.Max(.1f, -Physics.gravity.y),
                        PieceOf = pieceOf, Near = KnightNear(mid), Hops = new int[n], Before = new int[n], Queue = new int[n],
                    };
            }
            knightWays[game] = w;
            log.Line("knight_road", RaceClock).I("team", team).B("found", w != null).I("lanes", road != null && road.Lanes != null ? road.Lanes.Length : 0)
               .I("tubs", w != null ? w.Names.Length : 0).F("half", w != null ? w.Half : 0f, "0.##").F("flight", w != null ? w.Flight : 0f, "0.###")
               .V("scale", frame.lossyScale).End();
            return w;
        }

        // Its road: the one whose first tub is nearest, of those fewer teammates are on than their share (the team over
        // the roads; by the slot when none is found). (By the slot alone the black station's roads, mirrored, sent its bots
        // across one another's way on the entrance floor.)
        int KnightLaneFor(Bot b, KnightWay w, Vector3 at)
        {
            int n = w.Lanes.Length, mates = 0;
            var count = new int[n];
            foreach (var o in bots)
            {
                if (o.Team != b.Team) continue;
                mates++;
                var ok = o.Knight;
                if (o != b && ok != null && ok.Way == w && !ok.Done && ok.Lane >= 0 && ok.Lane < n) count[ok.Lane]++;
            }
            int cap = Mathf.Max(1, Mathf.CeilToInt(mates / (float)n)), best = -1;
            float bd = float.MaxValue;
            for (int l = 0; l < n; l++)
            {
                int t = w.Lanes[l].Length > 0 ? w.IndexOf(w.Lanes[l][0]) : -1;
                if (t < 0) continue;
                // (the game still to play: every road a bot first, its pieces stand on them all - and before those, a road with a
                // piece nobody is on the way to)
                float d = Mathf.Abs(at.x - w.Mid[t].x) + count[l] * (w.Game.Completed ? 3f : 50f) + (count[l] >= cap ? 100f : 0f);
                if (!w.Game.Completed && !KnightWants(b, w, w.Lanes[l])) d += 200f;
                if (d < bd) { bd = d; best = l; }
            }
            return best >= 0 ? best : KnightLaneOf(w, b.Slot);
        }

        // A road for each slot: the middle two first (their last tubs are the gold ones by the king's tub), then the outer.
        static int KnightLaneOf(KnightWay w, int slot)
        {
            int n = w.Lanes.Length;
            int[] order = n >= 4 ? new[] { 1, 2, 0, 3 } : n == 3 ? new[] { 1, 2, 0 } : new[] { 0, 1 };
            return Mathf.Clamp(order[((slot % order.Length) + order.Length) % order.Length], 0, n - 1);
        }

        // Its plan from the tub it stands on (-1: from the entrance floor, its own road's first tub): that tub's road on, across
        // to the nearer gold tub if the road ends on another, and the last hop.
        void KnightPlan(KnightRun k, int fromTub)
        {
            var w = k.Way;
            k.Plan.Clear();
            string[] lane = w.Lanes[k.Lane];
            int i0 = 0;
            if (fromTub >= 0)
            {
                string start = w.Names[fromTub];
                foreach (var l in w.Lanes)
                {
                    int j = System.Array.IndexOf(l, start);
                    if (j >= 0) { lane = l; i0 = j; break; }
                }
            }
            for (int i = i0; i < lane.Length; i++)
            {
                int t = w.IndexOf(lane[i]);
                if (t >= 0) k.Plan.Add(t);
            }
            if (k.Plan.Count == 0) { k.Done = true; return; }
            int last = k.Plan[k.Plan.Count - 1];
            if (System.Array.IndexOf(KnightRoad.PressSquares, w.Names[last]) < 0)
            {
                int best = -1;
                float bd = float.MaxValue;
                foreach (var ps in KnightRoad.PressSquares)
                {
                    int t = w.IndexOf(ps);
                    if (t < 0) continue;
                    float d = (w.Mid[t] - w.Mid[last]).sqrMagnitude;
                    if (d < bd) { bd = d; best = t; }
                }
                if (best >= 0) { k.Plan.Add(best); last = best; }
            }
            KnightEnd(k, last);
            if (fromTub < 0) k.At = -1;
        }

        // The plan's end: the last hop from its gold tub. It begins on its first tub.
        void KnightEnd(KnightRun k, int last)
        {
            var w = k.Way;
            k.Plan.Add(KnightExit);
            if (!w.Exits.ContainsKey(last))
            {
                var exit = w.Exits[last] = KnightExitFrom(w, last);
                log.Line("knight_exit", RaceClock).S("gold", w.Names[last]).V("local", exit).B("passage", exit.z > MgKnightPads.North + .5f).End();
            }
            k.At = 0;
            k.Phase = 0;
            k.Waited = k.HoldAt = -1f;
            k.StepAt = RaceClock;
        }

        // The last hop's landing from a gold tub: past the gate strip on the gate passage, toward the middle (over the king's
        // tub's side: the king stands in its middle); the gate strip's middle where no floor is found there. (The passage lies
        // 0.38 m under the tubs' tops: a floor only within 0.3 m of their height was not found, and the gate strip's 0.7 m was
        // the aim - two dives at it in kn1, 12-19.)
        Vector3 KnightExitFrom(KnightWay w, int gold)
        {
            var g = w.Mid[gold];
            var exit = new Vector3(Mathf.Clamp(g.x * .45f, -1.5f, 1.5f), g.y, MgKnightPads.North + 1.1f);
            var top = w.Frame.TransformPoint(exit);
            int n = Physics.RaycastNonAlloc(top + Vector3.up * 1.5f, Vector3.down, knightHits, 3f, ~0, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue;
            for (int i = 0; i < n; i++)
            {
                var c = knightHits[i].collider;
                if (c == null || c.GetComponentInParent<RagdollPawn>() != null) continue;
                float dy = knightHits[i].point.y - top.y;
                if (dy < -.6f || dy > .3f || Mathf.Abs(dy) >= Mathf.Abs(best)) continue;
                best = dy;
            }
            if (best == float.MaxValue) exit.z = MgKnightPads.North + .35f;
            else exit.y = w.Frame.InverseTransformPoint(top + Vector3.up * best).y;
            return exit;
        }

        // The road's tub a point stands over (Frame; the hips from a little under its top to a jump's height over it), or -1.
        static int KnightTubAt(KnightWay w, Vector3 at)
        {
            if (at.y < -.25f || at.y > 1.4f) return -1;
            for (int i = 0; i < w.Mid.Length; i++)
                if (Mathf.Abs(at.x - w.Mid[i].x) <= w.Half + .05f && Mathf.Abs(at.z - w.Mid[i].z) <= w.Half + .05f) return i;
            return -1;
        }

        // Where a hop comes down on a tub: its middle, or off the piece standing on it.
        static Vector3 KnightLandAt(KnightWay w, int tub)
        {
            var m = w.Mid[tub];
            var p = w.Piece[tub];
            if (p.y < -50f) return m;
            var away = new Vector3(m.x - p.x, 0f, m.z - p.z);
            if (away.sqrMagnitude > w.Half * w.Half * 2.2f || away.sqrMagnitude < 1e-4f) return m;
            return m + away.normalized * .35f;
        }

        Vector3 KnightTarget(KnightRun k, int step) =>
            k.Plan[step] == KnightExit ? k.Way.Exits[k.Plan[step - 1]] : k.Plan[step] == KnightKing ? k.Way.King : KnightLandAt(k.Way, k.Plan[step]);

        // The hop from tub `a` at `to` (Frame): the line it runs along - through the pad's middle, or beside it, off a piece
        // standing on the tub - and the spot it starts its run from (on the tub, 1 m back where there is room).
        static void KnightLine(KnightWay w, int a, Vector3 to, out Vector3 from, out Vector3 dir, out Vector3 runUp)
        {
            var m = w.Mid[a];
            from = m;
            dir = KFlat(to - m).normalized;
            var p = w.Piece[a];
            if (p.y > -50f)
            {
                var side = new Vector3(dir.z, 0f, -dir.x);
                var rel = new Vector3(p.x - m.x, 0f, p.z - m.z);
                float off = Vector3.Dot(rel, side), along = Vector3.Dot(rel, dir);
                float clear = .7f - Mathf.Abs(off);
                if (clear > 0f && along > -1.2f && rel.sqrMagnitude < w.Half * w.Half * 2.2f)
                {
                    from = m - side * (off >= 0f ? 1f : -1f) * Mathf.Min(clear, .4f);
                    dir = KFlat(to - from).normalized;
                }
            }
            float back = 1f, room = w.Half - .3f;
            runUp = from - dir * back;
            while (back > .3f && (Mathf.Abs(runUp.x - m.x) > room || Mathf.Abs(runUp.z - m.z) > room))
            {
                back -= .1f;
                runUp = from - dir * back;
            }
        }

        // The next tub free to come down on: nobody of the team standing within 1.3 m of the landing, and nobody running at
        // or in the air to a landing within 1.5 m of it (a run that began in the same moment as another at the same tub took
        // both into the water: kn1, 12-19, 7 of 7 falls in, the gold tubs where two roads meet). `hard`: someone running or
        // in the air to it (never gone past); only standing there gives way after a wait.
        bool KnightClear(Bot b, KnightRun k, Vector3 toW, out bool hard)
        {
            hard = false;
            var w = k.Way;
            bool clear = true;
            foreach (var o in bots)
            {
                if (o == b || o.Pawn == null || o.Team != b.Team || o.Pawn.Hips == null) continue;
                var p = o.Pawn.Hips.position;
                // (one that waits there steps aside: KnightAside)
                float room = KnightHolds(o, w) ? .75f : 1.3f;
                if (KFlat(p - toW).sqrMagnitude < room * room && Mathf.Abs(p.y - toW.y) < 2.5f) clear = false;
                var ok = o.Knight;
                if (ok == null || ok.Way != w || ok.Done || ok.Phase < 1 || ok.At + 1 < 0 || ok.At + 1 >= ok.Plan.Count) continue;
                var their = w.Frame.TransformPoint(KnightTarget(ok, ok.At + 1));
                if (KFlat(their - toW).sqrMagnitude < 1.5f * 1.5f) { hard = true; return false; }
            }
            return clear;
        }

        // Another of the team on the knight road, on the same tub, nearer `spot` than this bot (within 1.2 m of it; the lower
        // index on a tie). (Only on the same tub: one waiting on the entrance floor's edge for the first tub stands 0.7 m
        // from that tub's spot, and each would have waited for the other.)
        bool KnightSpotTaken(Bot b, KnightRun k, Vector3 spot, Vector3 hips)
        {
            var w = k.Way;
            int tub = k.Plan[Mathf.Max(0, k.At)];
            float mine = KFlat(hips - spot).sqrMagnitude;
            foreach (var o in bots)
            {
                if (o == b || o.Team != b.Team || o.Pawn == null || o.Pawn.Hips == null) continue;
                var ok = o.Knight;
                if (ok == null || ok.Way != w || ok.Done || ok.Phase == 2 || KnightHolds(o, w)) continue;
                if (KnightTubAt(w, w.Frame.InverseTransformPoint(o.Pawn.Hips.position)) != tub) continue;
                float theirs = KFlat(o.Pawn.Hips.position - spot).sqrMagnitude;
                if (theirs > 1.2f * 1.2f) continue;
                if (theirs < mine - .01f || (Mathf.Abs(theirs - mine) <= .01f && o.Index < b.Index)) return true;
            }
            return false;
        }

        // A teammate standing on a tub (its hips over it).
        bool KnightTubTaken(Bot b, int tub)
        {
            var w = b.Knight != null ? b.Knight.Way : null;
            if (w == null || tub < 0) return false;
            foreach (var o in bots)
            {
                if (o == b || o.Team != b.Team || o.Pawn == null || o.Pawn.Hips == null) continue;
                if (KnightTubAt(w, w.Frame.InverseTransformPoint(o.Pawn.Hips.position)) == tub) return true;
            }
            return false;
        }

        string KnightName(KnightRun k, int step) =>
            step < 0 ? "entrance" : k.Plan[step] == KnightExit ? "exit" : k.Plan[step] == KnightKing ? "king" : k.Way.Names[k.Plan[step]];

        // The knight road this frame: true when it has the bot (the input set here), false when the route has it.
        bool KnightStep(Bot b, float clock, ref PawnInput input)
        {
            if (NoKnightRoad || b.Pawn == null || b.Pawn.Hips == null || b.InCorridor || round == null || b.Section < 0
                || b.Section >= round.Sections.Count) return false;
            var station = TeamStation(round.Sections[b.Section], b.Team);
            var game = station != null ? station.Game as MgKnightPads : null;
            // (also while the game is played: PawnRushBotRunner.MgMid.cs)
            if (game == null || (!game.Completed && !MgKnightPlays(game))) return false;
            if (game.Completed && Depart && b.DepartedFrom != station) return false;   // (-botDepart: still its moment on its spot)
            var w = KnightWayOf(game, b.Team);
            if (w == null) return false;
            var pawn = b.Pawn;
            var hips = pawn.Hips.position;
            var at = w.Frame.InverseTransformPoint(hips);
            var k = b.Knight;
            if (Mathf.Abs(at.x) > 10.5f || at.z < -1.5f || at.z > MgKnightPads.North + 1.8f)
            {
                // (a last hop that flew past the gate strip lands beyond the station's area: out all the same - kn2's W1 had no
                // knight_out line, 12-19)
                if (k != null && k.Way == w && !k.Done && at.z > MgKnightPads.North + 1.8f && pawn.Grounded && !pawn.Launched)
                {
                    k.Done = true;
                    log.Line("knight_out", clock).S("bot", b.Name).I("team", b.Team).F("secs", clock - k.Since, "0.#").I("hops", k.Hops).I("lands", k.Lands)
                       .I("wet", k.Wet).I("dives", k.Dives).I("aborts", k.Aborts).B("far", true).End();
                }
                return k != null && k.Way == w && k.Done && KnightPast(b, k, at, clock, ref input);
            }
            if (k == null || k.Way != w)
            {
                // (a new one only up on the game's own floor: from the entry band the way up is the station's ramp. From the
                // ramp's very end on, where MgRamp leaves it: one that came to a stand between the two waited there for the rest
                // of its team's game - 18 s in the match of 12-26, 190 s in a test)
                if (at.z < -.24f || at.y < -.4f || at.y > 1.6f) return false;
                k = b.Knight = new KnightRun { Way = w, Lane = KnightLaneFor(b, w, at), Since = clock };
                KnightPlan(k, -1);
                log.Line("knight_start", clock).S("bot", b.Name).I("team", b.Team).I("lane", k.Lane).S("road", string.Join(" ", w.Lanes[k.Lane]))
                   .I("steps", k.Plan.Count).End();
            }
            k.SeenAt = clock;
            if (k.Done)
            {
                // R1199: out over the gate strip once, and back in the water since (pushed, thrown): the game puts it on the last
                // tub it stood on, and the route only walks off that again - every 2.1 s for 108 s in the user's match of 12-26.
                // On a tub again: the road from there.
                int back = at.z < MgKnightPads.North - .6f && pawn.Grounded ? KnightTubAt(w, at) : -1;
                // (12-27: or back on the entrance floor - its R, a respawn - with the game still to play: the road from its beginning)
                bool anew = back < 0 && !game.Completed && pawn.Grounded && at.z >= -.24f && at.z < MgKnightPads.South + .05f && at.y > -.3f && at.y < 1.4f;
                if (back < 0 && !anew) return KnightPast(b, k, at, clock, ref input);
                k.Done = false;
                if (anew) k.Lane = KnightLaneFor(b, w, at);
                KnightPlan(k, back);
                world?.Line("knight_again")?.S("bot", b.Name).I("team", b.Team).S("tub", back >= 0 ? w.Names[back] : "entrance").I("lane", k.Lane).End();
            }
            // Standing on the gate strip or past it: the route has it again. (Not while still in the last hop's air.)
            if (at.z >= MgKnightPads.North - .1f && at.y > -.3f && pawn.Grounded && !pawn.Launched)
            {
                k.Done = true;
                log.Line("knight_out", clock).S("bot", b.Name).I("team", b.Team).F("secs", clock - k.Since, "0.#").I("hops", k.Hops).I("lands", k.Lands)
                   .I("wet", k.Wet).I("dives", k.Dives).I("aborts", k.Aborts).End();
                return false;
            }
            input = default;
            input.aim = KFlat(pawn.Facing);
            if (pawn.State != PawnState.Active) return true;   // (down or getting up: still)
            // In the water: put back on the last tub it stood on 1.2 s later (MgWaterReturn).
            if (at.y < -.35f && at.z > MgKnightPads.South && at.z < MgKnightPads.North)
            {
                if (!k.WasWet)
                {
                    k.WasWet = true;
                    k.Wet++;
                    log.Line("knight_wet", clock).S("bot", b.Name).S("from", KnightName(k, k.At)).I("phase", k.Phase).V("pos", hips).End();
                }
                k.Phase = 0;
                k.Waited = -1f;
                k.Dove = false;
                return true;
            }
            k.WasWet = false;
            int tub = KnightTubAt(w, at);
            bool entrance = tub < 0 && at.z < MgKnightPads.South + .05f && at.y > -.3f && at.y < 1.4f;
            if (k.Phase == 2)
            {
                bool down = pawn.Grounded && !pawn.Launched;
                if (!down || clock - k.PhaseAt < .25f)
                {
                    if (!down) KnightAir(b, k, hips, clock, ref input);
                    return true;
                }
                // Come down: where?
                int aim = k.At + 1;
                var toW = w.Frame.TransformPoint(KnightTarget(k, aim));
                string on = tub >= 0 ? w.Names[tub] : entrance ? "entrance" : "else";
                bool ok = tub >= 0 && aim < k.Plan.Count && k.Plan[aim] == tub;
                if (ok) k.Lands++;
                log.Line("knight_land", clock).S("bot", b.Name).S("to", KnightName(k, aim)).S("on", on).B("ok", ok)
                   .F("off_m", KFlat(hips - toW).magnitude, "0.##").F("air", clock - k.PhaseAt, "0.##").B("dove", k.Dove).End();
                k.Phase = 0;
                k.Waited = -1f;
                k.Dove = false;
            }
            if (!pawn.Grounded) return true;   // (a bump, a stumble: still until it stands)
            if (tub >= 0)
            {
                // (a way back for a piece comes over a tub twice: the one it stood on or the next ahead, before an earlier one)
                int was = Mathf.Clamp(k.At, 0, k.Plan.Count), step = k.Plan.IndexOf(tub, was);
                if (step < 0) step = k.Plan.LastIndexOf(tub);
                if (step < 0) KnightPlan(k, tub);
                else
                {
                    if (step != k.At) k.StepAt = clock;
                    k.At = step;
                }
            }
            else if (entrance && k.At >= 0)
            {
                if (!game.Completed) k.Lane = KnightLaneFor(b, w, at);
                KnightPlan(k, -1);
            }
            else if (!entrance && at.y > -.3f && at.y < 1.4f && at.z > MgKnightPads.North - 3.2f)
            {
                // (on the king's tub, up - a short last hop -, or the gate strip's corner: it touches the gate strip)
                var gate = w.Frame.TransformPoint(new Vector3(Mathf.Clamp(at.x, -1.5f, 1.5f), at.y, MgKnightPads.North + 1.2f));
                var g = KFlat(gate - hips);
                input.move = g.normalized * .7f;
                input.aim = g.normalized;
                k.Phase = 0;
                return true;
            }
            if (k.Done) return false;
            if (k.At + 1 >= k.Plan.Count) { k.Done = true; return false; }
            // (the game played: on its gold tub until the game is done, or the hop onto the king's tub)
            if (!game.Completed && MgKnightHold(b, k, game, hips, clock, ref input)) return true;
            // The hop ahead: from the tub it is on (from the entrance floor: the first tub's own hop, walked onto first).
            int fromStep = Mathf.Max(0, k.At), toStep = fromStep + 1;
            var to = KnightTarget(k, toStep);
            KnightLine(w, k.Plan[fromStep], to, out var from, out var dir, out var runUp);
            var padW = w.Frame.TransformPoint(w.Mid[k.Plan[fromStep]]);
            var fromW = w.Frame.TransformPoint(from);
            var toWorld = w.Frame.TransformPoint(to);
            var runUpW = w.Frame.TransformPoint(runUp);
            var dirW = KFlat(w.Frame.TransformDirection(dir)).normalized;
            if (k.Phase == 0)
            {
                // A teammate nearer its spot, on its way to it or standing on it: wait where it stands until it has gone.
                // (Two on one gold tub, both for its last hop's spot, pushed each other for 4.5 s and fell in together, then
                // again once put back on it: kn1 W3 and W6 on e7, 12-19.)
                if (k.At >= 0 && KnightSpotTaken(b, k, runUpW, hips))
                {
                    input.aim = dirW;
                    k.Waited = -1f;
                    return true;
                }
                var d = KFlat(runUpW - hips);
                float dist = d.magnitude;
                if (dist > .2f || k.At < 0)
                {
                    // From the entrance floor: first to its edge in front of the spot, then straight onto the tub (not
                    // along the floor's edge, over the water between the first tubs).
                    if (k.At < 0 && at.z < MgKnightPads.South - .15f)
                    {
                        var runUpL = w.Frame.InverseTransformPoint(runUpW);
                        bool taken = KnightTubTaken(b, k.Plan[0]);
                        if (Mathf.Abs(at.x - runUpL.x) > .35f || taken)
                        {
                            var edge = w.Frame.TransformPoint(new Vector3(runUpL.x, at.y, Mathf.Min(at.z, MgKnightPads.South - .6f)));
                            d = KFlat(edge - hips);
                            dist = d.magnitude;
                            if (taken && dist < .3f)
                            {
                                // (at the edge, its road's first tub taken: wait there)
                                input.aim = dirW;
                                return true;
                            }
                        }
                    }
                    // (slowly near the spot: it is 0.3 m from the tub's edge)
                    input.move = d / Mathf.Max(dist, .01f) * Mathf.Clamp(dist * 1.4f, .3f, k.At < 0 && dist > 1.5f ? 1f : .7f);
                    input.aim = dist > .05f ? d / dist : dirW;
                    k.Waited = -1f;
                    return true;
                }
                input.aim = dirW;
                if (k.Waited < 0f)
                {
                    k.Waited = clock;
                    uint hsh = (uint)(b.Index * 7919 + k.Hops * 104729 + seed * 31 + k.Aborts * 613);
                    k.Pause = clock + .15f + .45f * ((hsh * 2654435761u >> 16) & 1023) / 1023f;
                }
                if (clock < k.Pause) return true;
                if (!KnightClear(b, k, toWorld, out bool hard) && (hard || clock - k.Waited < 6f)) return true;
                k.Phase = 1;
                k.PhaseAt = clock;
                k.Sprint = (KFlat(toWorld - fromW).magnitude - .5f) / w.Flight > WayMap.RunTop - .15f;
            }
            if (k.Phase == 1)
            {
                var rel = KFlat(hips - fromW);
                float past = Vector3.Dot(rel, dirW);
                var v = KFlat(pawn.Hips.linearVelocity);
                float speed = Vector3.Dot(v, dirW);
                var land = KFlat(hips) + v * w.Flight;
                float shortBy = Vector3.Dot(KFlat(toWorld) - land, dirW);
                bool inPad = KFlat(hips - padW).magnitude < .95f;
                var toward = KFlat(toWorld - hips);
                input.move = toward.sqrMagnitude > 1e-4f ? toward.normalized : dirW;
                input.aim = dirW;
                input.sprint = k.Sprint;
                // (the arc's landing a little short of a tub's middle: its run carries it on as it stops; the last hop's
                // on the gate passage's floor, solid on past it)
                float lead = k.Plan[toStep] == KnightExit ? .05f : .35f;
                if (inPad && (past > -.4f && speed > 1.2f && shortBy <= lead || past >= .75f))
                {
                    input.jump = true;
                    k.Phase = 2;
                    k.PhaseAt = clock;
                    k.Dove = false;
                    k.Hops++;
                    log.Line("knight_hop", clock).S("bot", b.Name).S("from", KnightName(k, fromStep)).S("to", KnightName(k, toStep))
                       .F("speed", speed, "0.##").F("past", past, "0.##").F("short", shortBy, "0.##").B("sprint", k.Sprint).End();
                    return true;
                }
                if (past > .75f && !inPad || clock - k.PhaseAt > 3f)
                {
                    // (past the pad's reach without the jump: stop, round to the spot again)
                    k.Aborts++;
                    log.Line("knight_abort", clock).S("bot", b.Name).S("from", KnightName(k, fromStep)).F("past", past, "0.##")
                       .F("speed", speed, "0.##").F("secs", clock - k.PhaseAt, "0.#").End();
                    k.Phase = 0;
                    k.Waited = -1f;
                    input.move = Vector3.zero;
                }
            }
            return true;
        }

        // In the hop's flight (no steering on a pad's arc): a late dive at the landing when it would come down short or wide.
        void KnightAir(Bot b, KnightRun k, Vector3 hips, float clock, ref PawnInput input)
        {
            var w = k.Way;
            var pawn = b.Pawn;
            int aim = k.At + 1;
            if (aim >= k.Plan.Count) return;
            var toW = w.Frame.TransformPoint(KnightTarget(k, aim));
            var fromW = w.Frame.TransformPoint(w.Mid[k.Plan[Mathf.Max(0, k.At)]]);
            var dir = KFlat(toW - fromW).normalized;
            input.aim = dir;
            if (k.Dove) return;
            var v = pawn.Hips.linearVelocity;
            float g = pawn.Launched ? -Physics.gravity.y : (float)RoyalVaultRules.FallGravity;
            float h = hips.y - (toW.y + pawn.standHeight), disc = v.y * v.y + 2f * g * h;
            float rem = disc > 0f ? (v.y + Mathf.Sqrt(disc)) / g : 0f;
            var land = KFlat(hips) + KFlat(v) * rem;
            var miss = KFlat(toW) - land;
            float shortBy = Vector3.Dot(miss, dir), side = (miss - dir * shortBy).magnitude;
            // How far short of its aim, along the hop, the water begins: a tub's near edge, or for the last hop the gate
            // strip's. A dive (3 m/s more along it, a slide on the chest after) only when the arc comes down in the water,
            // timed to come down on the near part of the tub and slide on.
            var dirL = w.Frame.InverseTransformDirection(dir);
            float edge = k.Plan[aim] == KnightExit
                ? (k.Way.Exits[k.Plan[aim - 1]].z - MgKnightPads.North) / Mathf.Max(.3f, Mathf.Abs(dirL.z))
                : w.Half / Mathf.Max(.3f, Mathf.Max(Mathf.Abs(dirL.x), Mathf.Abs(dirL.z)));
            bool isShort = shortBy > edge - .3f && rem <= Mathf.Max(.12f, (shortBy - .7f) / 3f + .1f);
            bool wide = side > w.Half - .2f && rem <= side / 3f + .15f;
            if (rem > .06f && (isShort || wide))
            {
                var d = KFlat(toW - hips).normalized;
                input.move = d;
                input.aim = d;
                input.shove = true;
                k.Dove = true;
                k.Dives++;
                log.Line("knight_dive", clock).S("bot", b.Name).S("to", KnightName(k, aim)).F("short", shortBy, "0.##").F("side", side, "0.##")
                   .F("rem", rem, "0.##").End();
            }
        }
    }
}
