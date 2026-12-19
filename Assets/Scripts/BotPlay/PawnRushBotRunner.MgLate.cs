using System;
using System.Collections.Generic;
using System.Reflection;
using ChessFight.Gameplay;
using ChessFight.Network;
using ChessFight.PawnRush;
using ChessFight.RagdollLab;
using UnityEngine;

namespace ChessFight.BotPlay
{
    // The mini-games played (PawnRushBotRunner.Mg.cs), the last four. What the bots read is what a player sees: where the
    // statues, kings, sled, rooks, carts and pieces stand, which are taken, frozen, garaged or solved, and the statues'
    // clock (their warning bob and step come round every 14 s on the shared obstacle clock). Nothing hidden is used.
    //   F (MgEnPassant): a statue each (not taken, not a teammate's), the one whose next window the bot can reach first;
    //     it waits 1.1 m beside its lane, a metre short of where the statue steps to, and once the window is open (after
    //     a short reaction) runs at it and dives within 1.15 m. A miss: the next window or another statue.
    //   H (MgCheckmate): kings chased, up to three bots a king: the first runs at it (its square attacked: a check, a
    //     flight, four checks freeze it), the others cut off the way it flees (two squares past it, away from the first);
    //     round the pillars. A frozen (gold) king: the nearest free bot runs at it and dives.
    //   G (MgKingEscort): the sled pushed from behind (input along the road; a slot each across its back; round to the
    //     new back at a corner); one bot on the next rook still in the road (two while it holds the sled), pushed from
    //     the side away from its garage.
    //   I (MgCheckBlock): each check not yet solved: a shield cart pushed along its rail from behind (two at most), a
    //     knight pushed off from the king's side (two), a pawn taken by a dive (one); then the double check: the king on
    //     its base pushed to the escape square.
    // Logs: mg_task (a statue, a king, a push), mg_act (dive / push and its result), mg_giveup; mg_start, mg_done and
    // mg_rescue come from Mg.cs. -botNoMgPlay turns it off with the rest.
    public sealed partial class PawnRushBotRunner
    {
        static readonly FieldInfo MgEpStatues = typeof(MgEnPassant).GetField("statues", MgInside);
        static readonly FieldInfo MgEpTaken = typeof(MgEnPassant).GetField("taken", MgInside);
        static readonly FieldInfo MgCmView = typeof(MgCheckmate).GetField("view", MgInside);
        static readonly FieldInfo MgCmKings = typeof(MgCheckmate).GetField("kings", MgInside);
        static readonly FieldInfo MgKeSled = typeof(MgKingEscort).GetField("sled", MgInside);
        static readonly FieldInfo MgKeRooks = typeof(MgKingEscort).GetField("rooks", MgInside);
        static readonly FieldInfo MgKeGaraged = typeof(MgKingEscort).GetField("garaged", MgInside);
        static readonly FieldInfo MgCbLayout = typeof(MgCheckBlock).GetField("layout", MgInside);
        static readonly FieldInfo MgCbMovers = typeof(MgCheckBlock).GetField("movers", MgInside);
        static readonly FieldInfo MgCbKingBase = typeof(MgCheckBlock).GetField("kingBase", MgInside);
        static readonly FieldInfo MgCbSolved = typeof(MgCheckBlock).GetField("solvedBits", MgInside);
        static readonly FieldInfo MgCbDoubleUp = typeof(MgCheckBlock).GetField("doubleUp", MgInside);
        static readonly FieldInfo MgCbDoubleDone = typeof(MgCheckBlock).GetField("doubleDone", MgInside);

        static MgKind MgLateKindOf(MiniGameBase game) =>
            game is MgEnPassant ? MgKind.EnPassant : game is MgCheckmate ? MgKind.Checkmate
            : game is MgKingEscort ? MgKind.Escort : game is MgCheckBlock ? MgKind.CheckBlock : MgKind.None;

        static bool MgIsLate(MgKind kind) =>
            kind == MgKind.EnPassant || kind == MgKind.Checkmate || kind == MgKind.Escort || kind == MgKind.CheckBlock;

        // What the bots read of one of these games (kept beside MgGameRun).
        sealed class MgLateGame
        {
            public Transform[] Statues;
            public bool[] Taken;
            public CheckmateHunt.King[] Kings;
            public Transform[] KingBodies;
            public bool[] Garaged;
            public Rigidbody[] Movers;
        }

        readonly Dictionary<MgGameRun, MgLateGame> mgLate = new Dictionary<MgGameRun, MgLateGame>();
        PawnRushRound mgLateRound;
        readonly List<Vector4> mgBlocks = new List<Vector4>();

        MgLateGame MgLateOf(MgGameRun g)
        {
            if (mgLateRound != round)
            {
                mgLateRound = round;
                mgLate.Clear();
            }
            if (!mgLate.TryGetValue(g, out var l)) mgLate[g] = l = new MgLateGame();
            return l;
        }

        // MgMakeGame's read for these four: null when everything the bots need is there.
        string MgReadLate(MgGameRun g, MgKind kind)
        {
            g.Frame = g.Game.transform;
            var l = MgLateOf(g);
            switch (kind)
            {
                case MgKind.EnPassant:
                    l.Statues = MgEpStatues != null ? MgEpStatues.GetValue(g.Game) as Transform[] : null;
                    l.Taken = MgEpTaken != null ? MgEpTaken.GetValue(g.Game) as bool[] : null;
                    if (l.Statues == null || l.Statues.Length == 0) return "statues";
                    return l.Taken == null ? "taken" : null;
                case MgKind.Checkmate:
                    l.Kings = MgCmView != null ? MgCmView.GetValue(g.Game) as CheckmateHunt.King[] : null;
                    l.KingBodies = MgCmKings != null ? MgCmKings.GetValue(g.Game) as Transform[] : null;
                    if (l.KingBodies == null || l.KingBodies.Length == 0) return "kings";
                    return l.Kings == null ? "view" : null;
                case MgKind.Escort:
                    l.Garaged = MgKeGaraged != null ? MgKeGaraged.GetValue(g.Game) as bool[] : null;
                    if (MgKeSled == null || MgKeRooks == null) return "sled";
                    return l.Garaged == null ? "garaged" : null;
                case MgKind.CheckBlock:
                    l.Movers = MgCbMovers != null ? MgCbMovers.GetValue(g.Game) as Rigidbody[] : null;
                    if (l.Movers == null) return "movers";
                    if (MgCbLayout == null || MgCbSolved == null || MgCbKingBase == null) return "layout";
                    return MgCbDoubleUp == null || MgCbDoubleDone == null ? "double" : null;
            }
            return "kind";
        }

        bool MgLateStep(Bot b, MgRun r, float clock, Vector3 hips, ref PawnInput input)
        {
            var l = MgLateOf(r.G);
            switch (r.G.Kind)
            {
                case MgKind.EnPassant: return MgEnPassantStep(b, r, l, clock, hips, ref input);
                case MgKind.Checkmate: return MgCheckmateStep(b, r, l, clock, hips, ref input);
                case MgKind.Escort: return MgEscortStep(b, r, l, clock, hips, ref input);
                case MgKind.CheckBlock: return MgCheckBlockStep(b, r, l, clock, hips, ref input);
            }
            return false;
        }

        void MgAct(Bot b, MgRun r, string act, string target, string result, float clock)
        {
            log.Line("mg_act", clock).S("bot", b.Name).I("team", b.Team).S("game", r.G.Game.GetType().Name).S("act", act)
               .S("target", target).S("result", result).F("secs", clock - r.TaskSince, "0.#").End();
        }

        // A person's reaction: 0.08 - 0.26 s, the bot's own.
        static float MgReact(Bot b) => .08f + ((b.Index * 37 + b.Team * 11) % 10) * .02f;

        // Round the round things in the way (x, z the middle, w the radius) toward `to`: the nearest one the straight line
        // runs into is passed on the side the bot is already on. The thing at the goal is left out.
        static Vector3 MgSteer(Vector3 hips, Vector3 to, List<Vector4> blocks)
        {
            var d = MgFlat(to - hips);
            float len = d.magnitude;
            if (len < .05f) return to;
            var u = d / len;
            var right = Vector3.Cross(Vector3.up, u);
            float bestT = float.MaxValue;
            var aim = to;
            foreach (var o in blocks)
            {
                var c = new Vector3(o.x, hips.y, o.z);
                float rad = o.w;
                var rc = MgFlat(c - hips);
                float t = Vector3.Dot(rc, u);
                if (t <= 0f || t > len + rad * .5f) continue;
                if (MgFlat(to - c).magnitude < rad) continue;
                float off = (rc - u * t).magnitude;
                if (off >= rad || t >= bestT) continue;
                bestT = t;
                float sgn = Vector3.Dot(rc, right) > 0f ? -1f : 1f;
                aim = c + right * sgn * (rad + .35f);
            }
            return aim;
        }

        static Vector4 MgBlock(Vector3 at, float radius) => new Vector4(at.x, at.y, at.z, radius);

        static bool MgInBlock(Vector3 p, List<Vector4> blocks)
        {
            foreach (var o in blocks)
                if (MgFlat(p - new Vector3(o.x, p.y, o.z)).magnitude < o.w) return true;
            return false;
        }

        // ------------------------------------------------------------------ F, en passant

        const float EpSide = 1.1f, EpShort = 1f, EpDiveReach = 1.15f, EpRun = 3.6f;

        // Where the bot waits for statue i: beside its lane (the side by the bot's number), a metre short of its step.
        Vector3 EpWaitSpot(MgGameRun g, EnPassantField field, int i, Bot b)
        {
            var home = field.Home(i);
            float side = ((b.Index + b.Team) & 1) == 0 ? EpSide : -EpSide;
            var local = MiniGameParts.Local(g.Station, new StationPoint(home.V + side, home.U - EnPassantRules.Advance - EpShort));
            return g.Game.transform.TransformPoint(local);
        }

        Vector3 EpStepped(MgGameRun g, EnPassantField field, int i)
        {
            var home = field.Home(i);
            return g.Game.transform.TransformPoint(MiniGameParts.Local(g.Station, new StationPoint(home.V, home.U - EnPassantRules.Advance)));
        }

        // Seconds until the bot can be at statue i's window: its next opening it can walk to in time.
        float EpWhen(MgGameRun g, EnPassantField field, int i, Bot b, Vector3 hips, double now)
        {
            float ph = field.Phase(now, i);
            if (ph >= EnPassantRules.Dash && ph < EnPassantRules.WindowEnd - .6f && MgFlat(EpStepped(g, field, i) - hips).magnitude < 2.2f) return 0f;
            float open = EnPassantRules.Dash - ph;
            while (open < 0f) open += EnPassantRules.Period;
            float travel = MgFlat(EpWaitSpot(g, field, i, b) - hips).magnitude / EpRun + .6f;
            return open < travel ? open + EnPassantRules.Period : open;
        }

        bool MgEnPassantStep(Bot b, MgRun r, MgLateGame l, float clock, Vector3 hips, ref PawnInput input)
        {
            var g = r.G;
            var game = (MgEnPassant)g.Game;
            var field = game.Field;
            int n = Mathf.Min(field.Count, Mathf.Min(l.Statues.Length, l.Taken.Length));
            double now = ObstacleClock.Now;
            if (r.Target >= n) MgRelease(b, r);
            if (r.Target >= 0 && l.Taken[r.Target])
            {
                MgAct(b, r, "dive", "statue" + (r.Target + 1), r.Mode == 2 ? "took" : "gone", clock);
                MgRelease(b, r);
            }
            if (r.Target < 0)
            {
                int best = -1;
                float bestWhen = float.MaxValue;
                for (int i = 0; i < n; i++)
                {
                    if (l.Taken[i] || l.Statues[i] == null || MgTaken(g, i, b) || MgAvoided(r, i, clock)) continue;
                    float when = EpWhen(g, field, i, b, hips, now);
                    if (when < bestWhen) { bestWhen = when; best = i; }
                }
                if (best < 0) return false;
                MgClaim(b, r, best, "hunt", "statue" + (best + 1), clock);
                r.Mode = 0;
                r.ModeAt = clock;
            }
            int t = r.Target;
            float ph = field.Phase(now, t);
            var statue = l.Statues[t].position;
            var stepped = EpStepped(g, field, t);
            if (r.Mode == 2)
            {
                // Dived: back up and the statue still there - a miss (the knocked-over branch held the input meanwhile).
                if (clock - r.ModeAt > .5f)
                {
                    MgAct(b, r, "dive", "statue" + (t + 1), "miss", clock);
                    r.Tries++;
                    if (r.Tries >= 3) MgGiveUp(b, r, "hunt", "statue" + (t + 1), "missed", clock, 20f);
                    else MgRelease(b, r);   // (the next window or another statue: chosen again)
                }
                input = default;
                input.aim = MgFlat(stepped - hips).normalized;
                return true;
            }
            if (r.Mode == 1)
            {
                if (ph > EnPassantRules.WindowEnd + .05f || clock - r.ModeAt > 1.4f)
                {
                    MgAct(b, r, "dive", "statue" + (t + 1), "late", clock);
                    MgRelease(b, r);
                    input = default;
                    return true;
                }
                MgDiveAt(ref input, hips, statue, EpDiveReach);
                if (input.shove)
                {
                    r.Mode = 2;
                    r.ModeAt = clock;
                }
                return true;
            }
            // Waiting: at the window (open a moment ago, time enough left) and close enough, go; else to the spot.
            if (ph >= EnPassantRules.Dash + MgReact(b) && ph <= EnPassantRules.WindowEnd - .35f && MgFlat(stepped - hips).magnitude < 2.4f)
            {
                r.Mode = 1;
                r.ModeAt = clock;
                MgDiveAt(ref input, hips, statue, EpDiveReach);
                if (input.shove) { r.Mode = 2; r.ModeAt = clock; }
                return true;
            }
            if (clock - r.TaskSince > 40f)
            {
                MgGiveUp(b, r, "hunt", "statue" + (t + 1), "unreached", clock, 20f);
                input = default;
                return true;
            }
            // A window passed while it was still on the way: choose again (maybe another statue is sooner now).
            if (ph > EnPassantRules.WindowEnd && ph < EnPassantRules.WindowEnd + .2f && clock - r.ModeAt > 1f)
            {
                MgRelease(b, r);
                input = default;
                return true;
            }
            var spot = EpWaitSpot(g, field, t, b);
            mgBlocks.Clear();
            for (int i = 0; i < n; i++)
                if (!l.Taken[i] && l.Statues[i] != null) mgBlocks.Add(MgBlock(l.Statues[i].position, .85f));
            float toSpot = MgFlat(spot - hips).magnitude;
            var move = MgGoTo(hips, MgSteer(hips, spot, mgBlocks), 1f, .2f);
            if (toSpot < .25f) move = Vector3.zero;
            float open = EnPassantRules.Dash - ph;
            while (open < 0f) open += EnPassantRules.Period;
            bool hurry = toSpot > 3f && open < toSpot / EpRun + 1.5f;
            MgInput(ref input, move, move.sqrMagnitude > 1e-4f ? move : stepped - hips, hurry && MgSprint(r, b), false);
            return true;
        }

        // ------------------------------------------------------------------ H, the checkmate hunt

        const int CmSlots = 3;

        Vector3 CmSquare(MgGameRun g, int file, int rank) =>
            g.Game.transform.TransformPoint(MiniGameParts.Local(g.Station, PawnRushBoard.Center(file, rank)));

        bool MgCheckmateStep(Bot b, MgRun r, MgLateGame l, float clock, Vector3 hips, ref PawnInput input)
        {
            var g = r.G;
            int n = Mathf.Min(l.KingBodies.Length, l.Kings.Length);
            int takeKey = CmSlots * n;
            // The task as it stands: a king gone or (for a chaser) frozen ends it.
            if (r.Target >= 0)
            {
                bool take = r.Target >= takeKey;
                int k = take ? r.Target - takeKey : r.Target % n;
                var st = k < n && l.Kings[k] != null ? l.Kings[k].State : CheckmateHunt.KingState.Captured;
                if (st == CheckmateHunt.KingState.Captured)
                {
                    MgAct(b, r, take ? "dive" : "chase", "king" + (k + 1), take && r.Mode == 2 ? "took" : "gone", clock);
                    MgRelease(b, r);
                }
                else if (!take && st == CheckmateHunt.KingState.Frozen)
                {
                    MgAct(b, r, "chase", "king" + (k + 1), "frozen", clock);
                    MgRelease(b, r);
                }
                else if (take && st == CheckmateHunt.KingState.Free)
                {
                    MgAct(b, r, "dive", "king" + (k + 1), r.Mode == 2 ? "miss_freed" : "freed", clock);
                    MgRelease(b, r);
                }
                // A chaser: a frozen king nobody takes, close by, comes first.
                else if (!take && clock - r.ModeAt > 1f)
                {
                    r.ModeAt = clock;
                    for (int j = 0; j < n; j++)
                        if (l.Kings[j].State == CheckmateHunt.KingState.Frozen && !MgTaken(g, takeKey + j, b)
                            && MgFlat(l.KingBodies[j].position - hips).magnitude < 9f)
                        {
                            MgRelease(b, r);
                            break;
                        }
                }
            }
            if (r.Target < 0)
            {
                int best = -1;
                float bestD = float.MaxValue;
                // A frozen king first (the nearest nobody takes)...
                for (int k = 0; k < n; k++)
                {
                    if (l.Kings[k].State != CheckmateHunt.KingState.Frozen || MgTaken(g, takeKey + k, b) || MgAvoided(r, takeKey + k, clock)) continue;
                    float d = MgFlat(l.KingBodies[k].position - hips).magnitude;
                    if (d < bestD) { bestD = d; best = takeKey + k; }
                }
                // ...else a free one: the first chaser's place before a cutter's, the nearest king.
                if (best < 0)
                    for (int slot = 0; slot < CmSlots && best < 0; slot++)
                        for (int k = 0; k < n; k++)
                        {
                            int key = slot * n + k;
                            if (l.Kings[k].State != CheckmateHunt.KingState.Free || MgTaken(g, key, b) || MgAvoided(r, key, clock)) continue;
                            float d = MgFlat(l.KingBodies[k].position - hips).magnitude;
                            if (d < bestD) { bestD = d; best = key; }
                        }
                if (best < 0) return false;
                bool take = best >= takeKey;
                int kk = take ? best - takeKey : best % n;
                MgClaim(b, r, best, take ? "take" : best < n ? "chase" : "cut", "king" + (kk + 1), clock);
                r.Mode = 0;
                r.ModeAt = clock;
            }
            int key0 = r.Target;
            bool taking = key0 >= takeKey;
            int king = taking ? key0 - takeKey : key0 % n;
            var body = l.KingBodies[king].position;
            mgBlocks.Clear();
            foreach (var name in CheckmateHunt.Pillars)
                if (PawnRushBoard.Parse(name, out int pf, out int pr)) mgBlocks.Add(MgBlock(CmSquare(g, pf, pr), 1.45f));
            for (int k = 0; k < n; k++)
                if (k != king && l.Kings[k].State != CheckmateHunt.KingState.Captured) mgBlocks.Add(MgBlock(l.KingBodies[k].position, .8f));
            if (taking)
            {
                if (r.Mode == 2)
                {
                    if (clock - r.ModeAt > .5f)
                    {
                        MgAct(b, r, "dive", "king" + (king + 1), "miss", clock);
                        r.Mode = 0;
                        if (++r.Tries >= 4) MgGiveUp(b, r, "take", "king" + (king + 1), "missed", clock, 6f);
                    }
                    input = default;
                    return true;
                }
                if (clock - r.TaskSince > 25f)
                {
                    MgGiveUp(b, r, "take", "king" + (king + 1), "unreached", clock, 8f);
                    input = default;
                    return true;
                }
                float d = MgFlat(body - hips).magnitude;
                if (d > 2.2f)
                {
                    var move = MgGoTo(hips, MgSteer(hips, body, mgBlocks), 1f, .1f);
                    MgInput(ref input, move, move, d > 4f && MgSprint(r, b), false);
                    return true;
                }
                MgDiveAt(ref input, hips, body, 1.2f);
                if (input.shove)
                {
                    r.Mode = 2;
                    r.ModeAt = clock;
                }
                return true;
            }
            if (clock - r.TaskSince > 70f)
            {
                MgGiveUp(b, r, "chase", "king" + (king + 1), "slow", clock, 10f);
                input = default;
                return true;
            }
            var kv = l.Kings[king];
            var square = CmSquare(g, kv.File, kv.Rank);
            var to = body;
            if (key0 >= n)
            {
                // A cutter: two squares past the king, away from its first chaser (or from this bot), on the board.
                Vector3 from = hips;
                if (g.Claims.TryGetValue(king, out var first) && first != null && first != b && first.Pawn != null && first.Pawn.Hips != null)
                    from = first.Pawn.Hips.position;
                var away = MgFlat(square - from);
                away = away.sqrMagnitude > .01f ? away.normalized : MgFlat(g.Game.transform.forward);
                if (key0 >= 2 * n) away = Quaternion.AngleAxis(((b.Index & 1) == 0 ? 50f : -50f), Vector3.up) * away;
                var spot = g.Game.transform.InverseTransformPoint(square + away * PawnRushBoard.Cell * 2f);
                spot.x = Mathf.Clamp(spot.x, -8.2f, 8.2f);
                spot.z = Mathf.Clamp(spot.z, 3f, 19f);
                to = g.Game.transform.TransformPoint(spot);
            }
            float dist = MgFlat(to - hips).magnitude;
            var go = MgGoTo(hips, MgSteer(hips, to, mgBlocks), 1.2f, key0 < n ? .95f : .4f);
            MgInput(ref input, go, go.sqrMagnitude > 1e-4f ? go : body - hips, dist > 3f && MgSprint(r, b), false);
            return true;
        }

        // ------------------------------------------------------------------ pushing a thing along a way (G, I)

        // Behind the thing (centre c, moving along dir, half size across) at `off` across its back, then pressing on it
        // with the input along dir; round its side first when the bot is beside or in front. True: pressing now.
        static bool MgPushOn(Vector3 hips, Vector3 c, Vector3 dir, float half, float off, List<Vector4> blocks, out Vector3 move)
        {
            dir = MgFlat(dir).normalized;
            var right = Vector3.Cross(Vector3.up, dir);
            var rel = MgFlat(hips - c);
            float along = Vector3.Dot(rel, dir), side = Vector3.Dot(rel, right);
            off = Mathf.Clamp(off, -(half + .2f), half + .2f);
            // (sm1: a bot pressing on a rook leant its hips to 0.45 m of its middle, out of a zone that ended at half + .05,
            // and stepped round again every 1.5 s; the game counts anything behind it within half + .75)
            if (along <= -.15f && along >= -(half + 1.15f) && Mathf.Abs(side) <= half + .35f)
            {
                move = (dir + right * Mathf.Clamp((off - side) * .8f, -.45f, .45f)).normalized;
                return true;
            }
            float sgn = Mathf.Abs(side) > .2f ? Mathf.Sign(side) : off != 0f ? Mathf.Sign(off) : 1f;
            // (sm1, team 1's rook: the side it stepped out to lay inside the sled held 2 m short of it, so it walked into the
            // sled for good. The other side when this one is inside something in the way.)
            var probe = c + right * sgn * (half + 1.05f) + dir * Mathf.Clamp(along, -(half + .85f), half + 1f);
            if (MgInBlock(probe, blocks)) sgn = -sgn;
            Vector3 to;
            if (along > -(half + .3f) && Mathf.Abs(side) < half + .8f)
                to = c + right * sgn * (half + 1.05f) + dir * along;          // in front or close beside: out to the side
            else if (along > -(half + .3f))
                to = c + right * sgn * (half + 1.05f) - dir * (half + .85f);  // beside: round to behind
            else
                to = c - dir * (half + .5f) + right * off;                      // behind: onto its slot
            move = MgGoTo(hips, MgSteer(hips, to, blocks), .8f, .1f);
            return false;
        }

        // The progress of a push (how far the thing has gone); 12 s without any since the first press: given up for a while.
        bool MgPushStalled(Bot b, MgRun r, float gone, bool pressing, bool held, string task, string name, float clock)
        {
            // (sm1: a bot that kept slipping off and stepping round never pressed 10 s on end, so it never gave up: the clock
            // now runs from its first press whether it presses or goes round again)
            if (gone > r.BestProgress + .05f || r.HeldAt < 0f || held)
            {
                if (gone > r.BestProgress) r.BestProgress = gone;
                r.BestAt = clock;
                return false;
            }
            if (clock - r.BestAt < 12f) return false;
            MgGiveUp(b, r, task, name, "stalled", clock, 8f);
            return true;
        }

        void MgPressing(Bot b, MgRun r, string target, bool pressing, float clock)
        {
            if (pressing && r.HeldAt < 0f) r.HeldAt = clock;   // (pressed on it at least once)
            if (pressing && r.ArriveAt < 0f)
            {
                r.ArriveAt = clock;
                MgAct(b, r, "push", target, "on", clock);
            }
            else if (!pressing && r.ArriveAt >= 0f && clock - r.ArriveAt > .5f) r.ArriveAt = -1f;
        }

        int MgClaimsOf(MgGameRun g, int from, int count, Bot self)
        {
            int n = 0;
            for (int k = from; k < from + count; k++) if (MgTaken(g, k, self)) n++;
            return n;
        }

        // ------------------------------------------------------------------ G, the king escort

        const int KeRookKey = 20, KeSledSlots = 6;
        static readonly float[] KeSlotOff = { 0f, .55f, -.55f, .95f, -.95f, .3f };

        bool MgEscortStep(Bot b, MgRun r, MgLateGame l, float clock, Vector3 hips, ref PawnInput input)
        {
            var g = r.G;
            var game = (MgKingEscort)g.Game;
            var road = game.Road;
            var sled = MgKeSled.GetValue(game) as Rigidbody;
            var rooks = MgKeRooks.GetValue(game) as Rigidbody[];
            if (road == null || sled == null || rooks == null) return false;
            var frame = game.transform;
            float m = g.Station.Mirrored ? -1f : 1f;
            float s = game.Distance;
            road.Position(s, out float dv, out float du);
            var dir = MgFlat(frame.TransformDirection(new Vector3(dv * m, 0f, du)));
            // The next rook still in the road, and whether it holds the sled now.
            int next = -1;
            for (int k = 0; k < road.Rooks && k < rooks.Length && k < l.Garaged.Length; k++)
                if (!l.Garaged[k] && rooks[k] != null) { next = k; break; }
            bool blocked = next >= 0 && s >= road.RookStop(next) - .4f;
            int bots = 0;
            foreach (var o in mgRuns.Values) if (o.G == g) bots++;
            if (r.Target >= KeRookKey)
            {
                int k = (r.Target - KeRookKey) / 2;
                if (k >= l.Garaged.Length || l.Garaged[k])
                {
                    MgAct(b, r, "push", "rook" + (k + 1), "garaged", clock);
                    MgRelease(b, r);
                }
            }
            // A sled pusher goes to the rook that holds the sled when nobody does.
            else if (r.Target >= 0 && blocked && MgClaimsOf(g, KeRookKey + next * 2, 2, b) == 0 && clock - r.ModeAt > 2f)
            {
                r.ModeAt = clock;
                MgRelease(b, r);
            }
            if (r.Target < 0)
            {
                int key = -1;
                if (next >= 0)
                {
                    int on = MgClaimsOf(g, KeRookKey + next * 2, 2, b);
                    int want = blocked ? 2 : bots >= 3 ? 1 : 0;
                    if (on < want && !MgAvoided(r, KeRookKey + next * 2, clock)) key = KeRookKey + next * 2 + (MgTaken(g, KeRookKey + next * 2, b) ? 1 : 0);
                }
                if (key < 0)
                    for (int j = 0; j < KeSledSlots; j++)
                        if (!MgTaken(g, j, b)) { key = j; break; }
                if (key < 0) return false;
                MgClaim(b, r, key, "push", key >= KeRookKey ? "rook" + ((key - KeRookKey) / 2 + 1) : "sled" + (key + 1), clock);
                r.ModeAt = clock;
                r.BestProgress = key >= KeRookKey ? 0f : s;
            }
            mgBlocks.Clear();
            bool rook = r.Target >= KeRookKey;
            int rk = rook ? (r.Target - KeRookKey) / 2 : -1;
            if (rook) mgBlocks.Add(MgBlock(sled.position, 1.5f));
            for (int k = 0; k < road.Rooks && k < rooks.Length; k++)
                if (rooks[k] != null && k != rk) mgBlocks.Add(MgBlock(rooks[k].position, .85f));
            Vector3 move;
            bool pressing;
            string name;
            float gone;
            if (rook)
            {
                name = "rook" + (rk + 1);
                PawnRushBoard.Parse(road.RookCells[rk], out int f0, out int r0);
                PawnRushBoard.Parse(road.RookGarages[rk], out int f1, out int r1);
                var cell = frame.TransformPoint(MiniGameParts.Local(g.Station, PawnRushBoard.Center(f0, r0)));
                var garage = frame.TransformPoint(MiniGameParts.Local(g.Station, PawnRushBoard.Center(f1, r1)));
                var groove = MgFlat(garage - cell).normalized;
                var at = rooks[rk].position;
                pressing = MgPushOn(hips, at, groove, MgKingEscort.RookHalf, ((r.Target & 1) == 0 ? .2f : -.2f), mgBlocks, out move);
                gone = Vector3.Dot(MgFlat(at - cell), groove);
            }
            else
            {
                name = "sled" + (r.Target + 1);
                float off = KeSlotOff[Mathf.Clamp(r.Target, 0, KeSlotOff.Length - 1)];
                pressing = MgPushOn(hips, sled.position, dir, MgKingEscort.SledHalf, off, mgBlocks, out move);
                gone = s;
            }
            MgPressing(b, r, name, pressing, clock);
            if (clock - r.TaskSince > 30f && r.HeldAt < 0f)
            {
                MgGiveUp(b, r, "push", name, "unreached", clock, 8f);
                input = default;
                return true;
            }
            if (MgPushStalled(b, r, gone, pressing, !rook && blocked, "push", name, clock)) { input = default; return true; }
            MgInput(ref input, move, move.sqrMagnitude > 1e-4f ? move : dir, !pressing && MgFlat(hips - sled.position).magnitude > 6f && MgSprint(r, b), false);
            return true;
        }

        // ------------------------------------------------------------------ I, check block

        const int CbDoubleKey = 40;

        bool MgCheckBlockStep(Bot b, MgRun r, MgLateGame l, float clock, Vector3 hips, ref PawnInput input)
        {
            var g = r.G;
            var game = (MgCheckBlock)g.Game;
            var layout = MgCbLayout.GetValue(game) as CheckBlockGenerator.Layout;
            var kingBase = MgCbKingBase.GetValue(game) as Rigidbody;
            if (layout == null || kingBase == null) return false;
            int solved = (int)MgCbSolved.GetValue(game);
            bool doubleUp = (bool)MgCbDoubleUp.GetValue(game), doubleDone = (bool)MgCbDoubleDone.GetValue(game);
            var list = layout.Situations;
            int n = Mathf.Min(list.Count, l.Movers.Length);
            var frame = game.transform;
            Func<CheckBlockGenerator.Square, Vector3> at = q => frame.TransformPoint(MiniGameParts.Local(g.Station, PawnRushBoard.Center(q.File, q.Rank)));
            // The task as it stands.
            if (r.Target >= 0)
            {
                bool dbl = r.Target >= CbDoubleKey;
                int i = dbl ? -1 : r.Target / 4;
                bool over = dbl ? doubleDone : i >= n || (solved >> i & 1) != 0;
                if (over)
                {
                    MgAct(b, r, dbl ? "push" : list[Mathf.Min(i, list.Count - 1)].Kind == CheckBlockGenerator.Kind.Pawn ? "dive" : "push",
                          dbl ? "king" : "check" + (i + 1), r.Mode == 2 ? "took" : "solved", clock);
                    MgRelease(b, r);
                }
            }
            if (r.Target < 0)
            {
                int key = -1;
                string task = "push", name = "-";
                if (doubleUp && !doubleDone)
                {
                    for (int j = 0; j < 3; j++) if (!MgTaken(g, CbDoubleKey + j, b)) { key = CbDoubleKey + j; break; }
                    name = "king";
                }
                else
                {
                    float best = float.MaxValue;
                    for (int i = 0; i < n; i++)
                    {
                        if ((solved >> i & 1) != 0 || l.Movers[i] == null || MgAvoided(r, i * 4, clock)) continue;
                        int cap = list[i].Kind == CheckBlockGenerator.Kind.Pawn ? 1 : 2;
                        int on = MgClaimsOf(g, i * 4, cap, b);
                        if (on >= cap) continue;
                        float score = MgFlat(l.Movers[i].position - hips).magnitude + on * 8f;
                        if (score < best)
                        {
                            best = score;
                            int free = i * 4;
                            while (MgTaken(g, free, b)) free++;
                            key = free;
                        }
                    }
                    if (key >= 0)
                    {
                        var kind = list[key / 4].Kind;
                        task = kind == CheckBlockGenerator.Kind.Pawn ? "take" : "push";
                        name = (kind == CheckBlockGenerator.Kind.Rail ? "cart" : kind == CheckBlockGenerator.Kind.Knight ? "knight" : "pawn") + (key / 4 + 1);
                    }
                }
                if (key < 0) return false;
                MgClaim(b, r, key, task, name, clock);
                r.Mode = 0;
                r.ModeAt = clock;
                r.BestProgress = 0f;
            }
            // Everything that stands on the board, round which the bot walks.
            mgBlocks.Clear();
            bool isDouble = r.Target >= CbDoubleKey;
            int me = isDouble ? -1 : r.Target / 4;
            if (!isDouble) mgBlocks.Add(MgBlock(kingBase.position, 1.35f));
            for (int i = 0; i < list.Count; i++)
            {
                var si = list[i];
                if (si.Kind == CheckBlockGenerator.Kind.Rail) mgBlocks.Add(MgBlock(at(si.From), .85f));
                if (i != me && i < l.Movers.Length && l.Movers[i] != null && !(si.Kind == CheckBlockGenerator.Kind.Pawn && (solved >> i & 1) != 0))
                    mgBlocks.Add(MgBlock(l.Movers[i].position, si.Kind == CheckBlockGenerator.Kind.Rail ? 1.25f : .85f));
            }
            Vector3 move;
            bool pressing;
            string label;
            float gone;
            if (isDouble)
            {
                label = "king";
                var dir = MgFlat(at(layout.Escape) - at(layout.King));
                var c = kingBase.position;
                pressing = MgPushOn(hips, c, dir, .9f, KeSlotOff[(r.Target - CbDoubleKey) % 3] * 1.2f, mgBlocks, out move);
                gone = Vector3.Dot(MgFlat(c - at(layout.King)), dir.normalized);
            }
            else
            {
                var si = list[me];
                var c = l.Movers[me].position;
                string kind = si.Kind == CheckBlockGenerator.Kind.Rail ? "cart" : si.Kind == CheckBlockGenerator.Kind.Knight ? "knight" : "pawn";
                label = kind + (me + 1);
                if (si.Kind == CheckBlockGenerator.Kind.Pawn)
                {
                    if (r.Mode == 2)
                    {
                        if (clock - r.ModeAt > .5f)
                        {
                            MgAct(b, r, "dive", label, "miss", clock);
                            r.Mode = 0;
                            if (++r.Tries >= 4) MgGiveUp(b, r, "take", label, "missed", clock, 6f);
                        }
                        input = default;
                        return true;
                    }
                    if (clock - r.TaskSince > 30f)
                    {
                        MgGiveUp(b, r, "take", label, "unreached", clock, 8f);
                        input = default;
                        return true;
                    }
                    // From the side away from the king (the king's base is wide), a short run and the dive.
                    var away = MgFlat(c - kingBase.position);
                    away = away.sqrMagnitude > .01f ? away.normalized : -MgFlat(frame.forward);
                    var from = c + away * 1.6f;
                    float d = MgFlat(c - hips).magnitude;
                    if (r.Mode == 0 && MgFlat(from - hips).magnitude > .5f && d > 1.3f)
                    {
                        var go = MgGoTo(hips, MgSteer(hips, from, mgBlocks), .8f, .1f);
                        MgInput(ref input, go, go, d > 5f && MgSprint(r, b), false);
                        return true;
                    }
                    r.Mode = 1;
                    MgDiveAt(ref input, hips, c, 1.15f);
                    if (input.shove)
                    {
                        r.Mode = 2;
                        r.ModeAt = clock;
                    }
                    else if (d > 3f) r.Mode = 0;
                    return true;
                }
                Vector3 dir;
                if (si.Kind == CheckBlockGenerator.Kind.Rail)
                {
                    dir = MgFlat(at(si.Block) - at(si.RailStart));
                    pressing = MgPushOn(hips, c, dir, MgCheckBlock.Cart * .5f, (r.Target & 3) == 0 ? .25f : -.25f, mgBlocks, out move);
                    gone = Vector3.Dot(MgFlat(c - at(si.RailStart)), dir.normalized);
                }
                else
                {
                    dir = MgFlat(at(si.From) - at(layout.King));
                    pressing = MgPushOn(hips, c, dir, .45f, (r.Target & 3) == 0 ? .15f : -.15f, mgBlocks, out move);
                    gone = Vector3.Dot(MgFlat(c - at(si.From)), dir.normalized);
                }
            }
            MgPressing(b, r, label, pressing, clock);
            if (clock - r.TaskSince > 30f && r.HeldAt < 0f)
            {
                MgGiveUp(b, r, "push", label, "unreached", clock, 8f);
                input = default;
                return true;
            }
            if (MgPushStalled(b, r, gone, pressing, false, "push", label, clock)) { input = default; return true; }
            MgInput(ref input, move, move, !pressing && move.sqrMagnitude > .5f && MgFlat(hips - kingBase.position).magnitude > 8f && MgSprint(r, b), false);
            return true;
        }
    }
}
