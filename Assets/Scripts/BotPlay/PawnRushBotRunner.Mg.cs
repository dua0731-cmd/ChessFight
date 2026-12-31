using System;
using System.Collections.Generic;
using System.Reflection;
using ChessFight.Gameplay;
using ChessFight.Network;
using ChessFight.PawnRush;
using ChessFight.RagdollLab;
using UnityEngine;
using PawnState = ChessFight.RagdollLab.PawnState;

namespace ChessFight.BotPlay
{
    // The bots play the mini-games themselves (course slot 1's three: A paint, C drawbridge, D capstan). Until now a team's game
    // was finished by the stand-in (MiniGameStandIns) -botMiniGameSeconds after its first bot reached the station, the bots
    // standing on the entry strip meanwhile. Here, while the bot's team has not done the game of the section it stands in:
    //   A (MgPaint + PaintBoard): a square of the team's colour each, unpainted and claimed by no teammate, the nearest first;
    //     the bot stands on its middle (PaintBoard counts a pawn within Reach 1 m of it) until it is painted (Hold 1.5 s, at
    //     most Workers squares charge at once), then takes the next. The board is shared by both stations, so the bot may
    //     walk over the other station's half too.
    //   C (MgDrawbridge): a free rope knot each (GrabHandle; four, WorkerCap pullers); the bot walks to a spot just past the
    //     knot on the pulling side, steps at it holding Grab until a hand holds it, then walks the pulling way (the knot's
    //     PullAxis), sprinting while its stamina lasts (1.8 a pull).
    //   D (MgCapstan): a bar each (CapstanHands at most); the bot comes round the outside to a spot behind its bar at
    //     1.9 m from the axis and walks the marked way round (clockwise from above in white's station, the mirror in black's),
    //     pushing the bar with its body. If the bars do not move for 8 s the way is turned round (the frame's sense is not
    //     certain from the code alone).
    // A bot with no task (every square or knot or bar taken) does what it did before: stands on the entry strip. The stand-in
    // stays as the cap: for these three games it fires MgPlayCap s after the arrival instead of -botMiniGameSeconds, and logs
    // mg_rescue when the bots were playing. Logs: mg_start, mg_task, mg_done, mg_giveup, mg_rescue. -botNoMgPlay: as before.
    public sealed partial class PawnRushBotRunner
    {
        static readonly bool NoMgPlay = Array.IndexOf(BotPlayConfig.Args, "-botNoMgPlay") >= 0;

        // The stand-in's time for a game the bots play (s after the team's first arrival).
        const float MgPlayCap = 150f;

        const BindingFlags MgInside = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
        static readonly FieldInfo MgPaintBoardField = typeof(MgPaint).GetField("board", MgInside);
        static readonly FieldInfo MgPaintedField = typeof(PaintBoard).GetField("painted", MgInside);
        static readonly FieldInfo MgKnotsField = typeof(MgDrawbridge).GetField("knots", MgInside);
        static readonly FieldInfo MgBarsField = typeof(MgCapstan).GetField("bars", MgInside);

        enum MgKind { None, Paint, Bridge, Capstan, Knight, Bells, Planks, EnPassant, Checkmate, Escort, CheckBlock }   // (the last four: MgLate.cs)

        // One team's game being played: what the bots read of it and who has taken what.
        sealed class MgGameRun
        {
            public MiniGameBase Game;
            public MissionStation Station;
            public MgKind Kind;
            public int Team;
            public float Since;
            public bool Ended;
            public readonly Dictionary<int, Bot> Claims = new Dictionary<int, Bot>();
            // A: the board and its painted squares
            public PaintBoard Board;
            public bool[] Painted;
            // C: the knots
            public GrabHandle[] Knots;
            // D: the bars, their colliders, the way round (+1 / -1, turned round when the bars stall) and the stall clock
            public Rigidbody Bars;
            public readonly List<Collider> BarCols = new List<Collider>();
            public float Way = 1f;
            public float BestProgress, BestAt;
            public float FlippedAt = -99f;
            // J, E, B (PawnRushBotRunner.MgMid.cs): the game's frame; E's towers; B's board and carriers
            public Transform Frame;
            public Vector3[] Towers;
            public PlankBoard Planks;
            public ICharacterDriver[] Carrier;
            public Vector3 King;
            public bool KingKnown;
        }

        // One bot's task.
        sealed class MgRun
        {
            public MgGameRun G;
            public int Target = -1;
            public float TaskSince, ArriveAt = -1f, ReachSince = -1f, GripOffUntil = -1f, HeldAt = -1f, BestProgress, BestAt;
            public int Tries, Tasks;
            public bool Sprint = true;
            public int Mode, Level = -1;
            public float ModeAt = -1f, LedgeAt = -1f, RestSince = -1f;
            public readonly Dictionary<int, float> Avoid = new Dictionary<int, float>();
        }

        readonly Dictionary<MiniGameBase, MgGameRun> mgGames = new Dictionary<MiniGameBase, MgGameRun>();
        readonly Dictionary<Bot, MgRun> mgRuns = new Dictionary<Bot, MgRun>();
        PawnRushRound mgRound;

        static MgKind MgKindOf(MiniGameBase game) =>
            game is MgPaint ? MgKind.Paint : game is MgDrawbridge ? MgKind.Bridge : game is MgCapstan ? MgKind.Capstan
            : game is MgKnightPads ? MgKind.Knight : game is MgBells ? MgKind.Bells : game is MgPlanks ? MgKind.Planks : MgLateKindOf(game);

        // The stand-in's wait for a station's game (PawnRushBotRunner.MiniGameStandIns): the cap for a game the bots play.
        float MgStandInSeconds(MiniGameBase game) =>
            !NoMgPlay && MgKindOf(game) != MgKind.None ? Mathf.Max(MgPlayCap, config.MiniGameSeconds) : config.MiniGameSeconds;

        // The stand-in is about to finish a station's game: noted when the bots were playing it.
        void MgRescue(MissionStation station, float clock)
        {
            var game = station != null ? station.Game : null;
            if (game == null || !mgGames.TryGetValue(game, out var g) || g.Ended) return;
            g.Ended = true;
            log.Line("mg_rescue", clock).I("team", g.Team).S("game", game.GetType().Name).F("progress01", game.Progress01, "0.###")
               .F("secs", clock - g.Since, "0.#").End();
            MgReleaseAll(g);
        }

        bool MiniGameStep(Bot b, float clock, ref PawnInput input)
        {
            if (NoMgPlay || b.Pawn == null || b.Pawn.Hips == null || round == null) return false;
            if (mgRound != round)
            {
                mgRound = round;
                mgGames.Clear();
                mgRuns.Clear();
            }
            if (b.Section < 0 || b.Section >= round.Sections.Count) { MgEnd(b); return false; }
            var station = TeamStation(round.Sections[b.Section], b.Team);
            var game = station != null ? station.Game : null;
            if (game == null) { MgEnd(b); return false; }
            // (the entry band before the station's dais: onto it by its ramp first - MgRamp below)
            if (!(game is MgPaint) && MgRamp(b, station, clock, ref input)) return true;
            mgGames.TryGetValue(game, out var g);
            if (game.Completed)
            {
                if (g != null && !g.Ended)
                {
                    g.Ended = true;
                    log.Line("mg_done", clock).I("team", g.Team).S("game", game.GetType().Name).F("seconds", clock - g.Since, "0.#")
                       .B("late", game.Late).End();
                    MgReleaseAll(g);
                }
                MgEnd(b);
                // E: the way to the gate goes round the towers (the route runs through the middle column's)
                if (!NoMgPlay && game is MgBells bells && MgBellsAround(b, bells, station, ref input)) return true;
                return !NoMgPlay && MgLeave(b, g, station, clock, ref input);
            }
            var kind = MgKindOf(game);
            if (kind == MgKind.None || (g != null && g.Ended)) { MgEnd(b); return false; }
            var hips = b.Pawn.Hips.position;
            if (g == null)
            {
                g = MgMakeGame(game, station, kind, clock);
                if (g == null) return false;
            }
            if (!InStation(station, hips) && !(kind == MgKind.Paint && MgOnBoard(g.Board, hips))) { MgEnd(b); return false; }
            if (!mgRuns.TryGetValue(b, out var r) || r.G != g)
            {
                MgEnd(b);
                r = mgRuns[b] = new MgRun { G = g, TaskSince = clock, BestAt = clock };
                log.Line("mg_start", clock).S("bot", b.Name).I("team", b.Team).S("game", game.GetType().Name).End();
            }
            bool played;
            if (b.Pawn.State != PawnState.Active && kind != MgKind.Knight)
            {
                // knocked over or getting up: no input, the task kept (a grip goes with the fall anyway)
                input = default;
                played = r.Target >= 0;
            }
            else switch (kind)
            {
                case MgKind.Paint: played = MgPaintStep(b, r, clock, hips, ref input); break;
                case MgKind.Bridge: played = MgBridgeStep(b, r, clock, hips, ref input); break;
                case MgKind.Knight: played = MgKnightStep(b, r, clock, hips, ref input); break;
                case MgKind.Bells: played = MgBellsStep(b, r, clock, hips, ref input); break;
                case MgKind.Planks: played = MgPlanksStep(b, r, clock, hips, ref input); break;
                case MgKind.EnPassant: case MgKind.Checkmate: case MgKind.Escort: case MgKind.CheckBlock:
                    played = MgLateStep(b, r, clock, hips, ref input); break;   // (PawnRushBotRunner.MgLate.cs)
                default: played = MgCapstanStep(b, r, clock, hips, ref input); break;
            }
            if (!played) { MgRelease(b, r); return false; }
            b.Waiting = true;   // (the safety net's clock stands while it plays: the stand-in is the cap)
            return true;
        }

        // After the game (s2 sweep, 12-19): a bot where the game left it is not on the section's route - a painter on the
        // other station's half of the board walked the route's end straight into the wall between the two gates, a
        // capstan pusher stood inside the bars' circle. It goes out to its own gate first: out of the bars' circle
        // (radially, between two bars), round it (12-27: one that came from the entry side walked at it and was led out of it
        // again for 15 s), then to a point before the gate on its line, then through.
        readonly HashSet<Bot> mgLeaving = new HashSet<Bot>();

        bool MgLeave(Bot b, MgGameRun g, MissionStation station, float clock, ref PawnInput input)
        {
            if (g == null || (g.Kind != MgKind.Paint && g.Kind != MgKind.Capstan)) return false;
            var gate = station.Gate;
            var pawn = b.Pawn;
            if (gate == null || !gate.IsOpen || pawn.State != PawnState.Active || pawn.Climbing) { mgLeaving.Remove(b); return false; }
            var hips = pawn.Hips.position;
            var other = TeamStation(round.Sections[b.Section], 1 - b.Team);
            bool here = InStation(station, hips) || (other != null && InStation(other, hips)) || (g.Kind == MgKind.Paint && MgOnBoard(g.Board, hips));
            var st = station.transform;
            var p = st.InverseTransformPoint(hips);
            var gp = st.InverseTransformPoint(gate.transform.position);
            if (!here || p.z > gp.z + .8f) { mgLeaving.Remove(b); return false; }
            Vector3 to;
            bool bars = g.Kind == MgKind.Capstan && g.Bars != null;
            var ring = bars ? st.InverseTransformPoint(g.Bars.position) : Vector3.zero;
            if (bars && MgFlat(hips - g.Bars.position).magnitude < 3.6f)
            {
                var c = g.Bars.position;
                var d = MgFlat(hips - c);
                var dir = d.sqrMagnitude > .01f ? d.normalized : MgFlat(gate.transform.position - c).normalized;
                to = c + dir * 4.4f;
            }
            else if (bars && p.z < ring.z + 1.5f && p.z > ring.z - 6f && (Mathf.Abs(p.x - ring.x) < 4.2f || mgLeaving.Contains(b)))
            {
                // (before it still: to its side first, then on past it)
                float side = p.x < ring.x ? -1f : 1f;
                to = st.TransformPoint(new Vector3(ring.x + side * 4.7f, p.y, Mathf.Abs(p.x - ring.x) < 4.2f ? p.z : ring.z + 2.5f));
            }
            else if (Mathf.Abs(p.x - gp.x) > 1.1f && p.z > gp.z - 2.6f)
                to = st.TransformPoint(new Vector3(gp.x, p.y, gp.z - 2.6f));
            else if (Mathf.Abs(p.x - gp.x) > 1.1f || p.z < gp.z - 4f)
            {
                if (!mgLeaving.Contains(b)) return false;   // (far from the gate and never led out: the route's way)
                to = st.TransformPoint(new Vector3(gp.x, p.y, Mathf.Max(p.z, gp.z - 2.6f)));
            }
            else to = st.TransformPoint(new Vector3(gp.x, p.y, gp.z + 2f));
            if (mgLeaving.Add(b))
                log.Line("mg_leave", clock).S("bot", b.Name).I("team", b.Team).S("game", g.Game.GetType().Name)
                   .F("x", p.x - gp.x, "0.#").F("z", p.z - gp.z, "0.#").End();
            var move = MgGoTo(hips, to, 1f, .1f);
            if (move.sqrMagnitude < 1e-4f) move = MgFlat(gate.transform.position - hips).normalized * .6f;
            MgInput(ref input, move, move, false, false);
            b.Waiting = true;
            return true;
        }

        // R6 (s9 12-19, 정문 쇠살문 누각): each station's 0.4 m dais is entered by its 4.4 m ramp (local x -2.2..2.2, z -1.6..0),
        // and the capstan room's gate posts flank it 1 m before the dais (D_GatePost, local x +-2.9, z -1). The route's leg from
        // the entry to the ramp (section (0, 2) to (+-12, 3)) runs into the inner post: two bots pinned on it from the start
        // stood till the rescue, and three that took a bar from the band (mg_task while still before the dais) walked at it,
        // gave the bar up ("unreached") and stood there after the game. A bot on the band before its station's dais and off the
        // ramp's line steps back off the posts' row, along the band to the ramp's foot (between the posts and the band's
        // props) and up it; the game's own steering (or MgLeave, or the route) goes on from the dais. Logs mg_ramp once a
        // bot is led (leg: back / lane / across / up).
        const float MgRampHalf = 1.9f, MgRampLaneZ = -2f, MgRampLaneX = 3.4f;
        readonly HashSet<Bot> mgRamped = new HashSet<Bot>();

        bool MgRamp(Bot b, MissionStation station, float clock, ref PawnInput input)
        {
            var pawn = b.Pawn;
            if (station == null || pawn.State != PawnState.Active || pawn.Climbing) { mgRamped.Remove(b); return false; }
            var st = station.transform;
            var hips = pawn.Hips.position;
            var p = st.InverseTransformPoint(hips);
            if (Mathf.Abs(p.x) > MissionStation.Half + 1f || p.z < -Arena.RampLength - 3.2f || p.z > -.25f || p.y < -2f || p.y > Arena.DaisHeight + 1.8f)
            {
                mgRamped.Remove(b);
                return false;
            }
            float ax = Mathf.Abs(p.x), s = p.x < 0f ? -1f : 1f;
            Vector3 to;
            string leg;
            bool started = mgRamped.Contains(b);
            if (ax <= MgRampHalf && p.z >= MgRampLaneZ - .3f)
            {
                // on the ramp's line: straight up (nothing to correct when the bot walked it itself)
                if (!started) return false;
                to = new Vector3(0f, p.y, 1f);
                leg = "up";
            }
            else if (ax > MgRampHalf && p.z > MgRampLaneZ + .3f) { to = new Vector3(p.x, p.y, MgRampLaneZ); leg = "back"; }
            else if (ax > MgRampLaneX + .3f) { to = new Vector3(s * MgRampLaneX, p.y, MgRampLaneZ + .1f); leg = "lane"; }
            else { to = new Vector3(0f, p.y, MgRampLaneZ); leg = "across"; }
            // Far out on the band and not yet in the posts' row, the route's own way is left alone: only a bot that has come
            // into the posts' row (or the lane before the ramp) beside the ramp is led.
            if (!started && leg == "lane") return false;
            if (mgRamped.Add(b))
                log.Line("mg_ramp", clock).S("bot", b.Name).I("team", b.Team).S("game", station.Game != null ? station.Game.GetType().Name : "-")
                   .S("leg", leg).F("x", p.x, "0.#").F("z", p.z, "0.#").B("done", station.Game != null && station.Game.Completed).End();
            var move = MgGoTo(hips, st.TransformPoint(to), .6f, .12f);
            if (move.sqrMagnitude < 1e-4f) move = MgFlat(st.TransformPoint(new Vector3(0f, p.y, 1f)) - hips).normalized * .6f;
            MgInput(ref input, move, move, false, false);
            return true;
        }

        MgGameRun MgMakeGame(MiniGameBase game, MissionStation station, MgKind kind, float clock)
        {
            var g = new MgGameRun { Game = game, Station = station, Kind = kind, Team = station.Team, Since = clock, BestAt = clock };
            string missing = null;
            try
            {
                switch (kind)
                {
                    case MgKind.Paint:
                        g.Board = MgPaintBoardField != null ? MgPaintBoardField.GetValue(game) as PaintBoard : null;
                        if (g.Board == null) g.Board = station.GetComponentInParent<PawnRushSection>()?.GetComponentInChildren<PaintBoard>(true);
                        g.Painted = g.Board != null && MgPaintedField != null ? MgPaintedField.GetValue(g.Board) as bool[] : null;
                        if (g.Board == null) missing = "board";
                        else if (g.Painted == null) missing = "painted";
                        break;
                    case MgKind.Bridge:
                        g.Knots = MgKnotsField != null ? MgKnotsField.GetValue(game) as GrabHandle[] : null;
                        if (g.Knots == null || g.Knots.Length == 0) missing = "knots";
                        break;
                    case MgKind.Capstan:
                        g.Bars = MgBarsField != null ? MgBarsField.GetValue(game) as Rigidbody : null;
                        if (g.Bars != null)
                            foreach (var c in g.Bars.GetComponentsInChildren<Collider>(true))
                                if (c.gameObject.name == "Bar") g.BarCols.Add(c);
                        if (g.Bars == null) missing = "bars";
                        else if (g.BarCols.Count == 0) missing = "bar_colliders";
                        g.Way = station.Mirrored ? -1f : 1f;
                        break;
                    default:
                        missing = MgIsLate(kind) ? MgReadLate(g, kind) : MgReadMid(g, kind);
                        break;
                }
            }
            catch (Exception e) { missing = "error " + e.GetType().Name + ": " + e.Message; }
            if (missing != null)
            {
                // (logged once: the game is kept as ended, so the bots stand on the strip for the stand-in as before)
                g.Ended = true;
                log.Line("mg_giveup", clock).S("bot", "-").I("team", g.Team).S("game", game.GetType().Name).S("task", "read").S("why", missing).End();
            }
            mgGames[game] = g;
            return g.Ended ? null : g;
        }

        void MgEnd(Bot b)
        {
            if (!mgRuns.TryGetValue(b, out var r)) return;
            MgRelease(b, r);
            mgRuns.Remove(b);
        }

        void MgRelease(Bot b, MgRun r)
        {
            if (r.Target >= 0 && r.G.Claims.TryGetValue(r.Target, out var who) && who == b) r.G.Claims.Remove(r.Target);
            r.Target = -1;
            r.ArriveAt = r.ReachSince = r.HeldAt = -1f;
            r.Tries = 0;
        }

        void MgReleaseAll(MgGameRun g)
        {
            g.Claims.Clear();
            foreach (var r in mgRuns.Values) if (r.G == g) { r.Target = -1; r.ArriveAt = r.ReachSince = r.HeldAt = -1f; }
        }

        // Taken by another bot that still has it as its task.
        bool MgTaken(MgGameRun g, int target, Bot self)
        {
            if (!g.Claims.TryGetValue(target, out var who) || who == self) return false;
            if (who != null && mgRuns.TryGetValue(who, out var wr) && wr.G == g && wr.Target == target) return true;
            g.Claims.Remove(target);
            return false;
        }

        void MgClaim(Bot b, MgRun r, int target, string task, string name, float clock)
        {
            r.Target = target;
            r.G.Claims[target] = b;
            r.TaskSince = clock;
            r.ArriveAt = r.ReachSince = r.HeldAt = -1f;
            r.Tries = 0;
            r.BestProgress = r.G.Game.Progress01;
            r.BestAt = clock;
            r.Tasks++;
            log.Line("mg_task", clock).S("bot", b.Name).I("team", b.Team).S("task", task).S("target", name).End();
        }

        void MgGiveUp(Bot b, MgRun r, string task, string name, string why, float clock, float avoidFor)
        {
            log.Line("mg_giveup", clock).S("bot", b.Name).I("team", b.Team).S("game", r.G.Game.GetType().Name).S("task", task)
               .S("target", name).S("why", why).F("secs", clock - r.TaskSince, "0.#").End();
            if (r.Target >= 0 && avoidFor > 0f) r.Avoid[r.Target] = clock + avoidFor;
            MgRelease(b, r);
        }

        bool MgAvoided(MgRun r, int target, float clock) => r.Avoid.TryGetValue(target, out float until) && clock < until;

        // ------------------------------------------------------------------ shared moves

        static Vector3 MgFlat(Vector3 v)
        {
            v.y = 0f;
            return v;
        }

        // Where the last step led to (RoomSteps: a jump-dive on the way there).
        static Vector3 mgGoal;
        static int mgGoalFrame = -1;

        // Toward a point: full speed when far, slower inside `slowWithin`, nothing within `stop`.
        static Vector3 MgGoTo(Vector3 hips, Vector3 to, float slowWithin = 1.2f, float stop = .15f)
        {
            mgGoal = to;
            mgGoalFrame = Time.frameCount;
            var d = MgFlat(to - hips);
            float m = d.magnitude;
            if (m < stop) return Vector3.zero;
            return d / m * Mathf.Clamp(m / Mathf.Max(.1f, slowWithin), .35f, 1f);
        }

        static void MgInput(ref PawnInput input, Vector3 move, Vector3 face, bool sprint, bool grab)
        {
            input = default;
            input.move = move.sqrMagnitude > 1e-4f ? Vector3.ClampMagnitude(MgFlat(move), 1f) : Vector3.zero;
            var f = MgFlat(face);
            input.aim = f.sqrMagnitude > 1e-4f ? f.normalized : input.move.sqrMagnitude > 1e-4f ? input.move.normalized : Vector3.zero;
            input.sprint = sprint && input.move.sqrMagnitude > .01f;
            input.grab = grab;
        }

        // A dive at a point (the left click) once within `reach` of it, running at it until then.
        static void MgDiveAt(ref PawnInput input, Vector3 hips, Vector3 at, float reach)
        {
            var d = MgFlat(at - hips);
            MgInput(ref input, d.normalized, d, true, false);
            input.shove = d.magnitude <= reach;
        }

        // Sprint while the stamina lasts, again once it has come back (hysteresis).
        static bool MgSprint(MgRun r, Bot b)
        {
            float s = b.Driver != null ? b.Driver.Stamina01 : 1f;
            if (r.Sprint && s < .2f) r.Sprint = false;
            else if (!r.Sprint && s > .6f) r.Sprint = true;
            return r.Sprint;
        }

        // ------------------------------------------------------------------ A, the paint board

        static bool MgOnBoard(PaintBoard board, Vector3 world)
        {
            if (board == null) return false;
            var grid = board.Grid;
            var p = board.transform.InverseTransformPoint(world);
            return p.x >= grid.V0 - 1.5f && p.x <= grid.V1 + 1.5f && p.z >= grid.U0 - 1.5f && p.z <= grid.U1 + 1.5f && p.y > -3f && p.y < 3f;
        }

        Vector3 MgSquareWorld(PaintBoard board, int s)
        {
            var grid = board.Grid;
            var c = grid.Center(grid.FileOf(s), grid.RankOf(s));
            return board.transform.TransformPoint(new Vector3(c.V, 0f, c.U));
        }

        string MgSquareName(PaintBoard board, int s)
        {
            var grid = board.Grid;
            return grid.Name(grid.FileOf(s), grid.RankOf(s));
        }

        bool MgPaintStep(Bot b, MgRun r, float clock, Vector3 hips, ref PawnInput input)
        {
            var g = r.G;
            var board = g.Board;
            var grid = board.Grid;
            int count = Mathf.Min(grid.Count, g.Painted.Length);
            if (r.Target >= count || (r.Target >= 0 && g.Painted[r.Target])) MgRelease(b, r);
            if (r.Target < 0)
            {
                int best = -1;
                float bestD = float.MaxValue;
                for (int s = 0; s < count; s++)
                {
                    if (g.Painted[s] || board.TeamOf(s) != b.Team || MgTaken(g, s, b) || MgAvoided(r, s, clock)) continue;
                    float d = MgFlat(MgSquareWorld(board, s) - hips).magnitude;
                    if (d < bestD) { bestD = d; best = s; }
                }
                if (best < 0) return false;
                MgClaim(b, r, best, "paint", MgSquareName(board, best), clock);
            }
            var at = MgSquareWorld(board, r.Target);
            float dist = MgFlat(at - hips).magnitude;
            if (dist < .7f && r.ArriveAt < 0f) r.ArriveAt = clock;
            if (r.ArriveAt < 0f && clock - r.TaskSince > 25f)
            {
                MgGiveUp(b, r, "paint", MgSquareName(board, r.Target), "unreached", clock, 20f);
                return MgPaintStep(b, r, clock, hips, ref input);
            }
            // (Hold is 1.5 s, but only Workers squares of the team charge at once: a long wait is someone else's turn first)
            if (r.ArriveAt >= 0f && clock - r.ArriveAt > 15f)
            {
                MgGiveUp(b, r, "paint", MgSquareName(board, r.Target), "no_paint", clock, 15f);
                return MgPaintStep(b, r, clock, hips, ref input);
            }
            var move = MgGoTo(hips, at, 1.2f, .3f);
            MgInput(ref input, move, move, dist > 6f && MgSprint(r, b), false);
            return true;
        }

        // ------------------------------------------------------------------ C, the drawbridge's rope

        bool MgBridgeStep(Bot b, MgRun r, float clock, Vector3 hips, ref PawnInput input)
        {
            var g = r.G;
            var knots = g.Knots;
            var mg = b.Driver as IMiniGamePawn;
            if (r.Target >= knots.Length || (r.Target >= 0 && knots[r.Target] == null)) MgRelease(b, r);
            if (r.Target < 0)
            {
                int best = -1;
                float bestD = float.MaxValue;
                for (int k = 0; k < knots.Length; k++)
                {
                    if (knots[k] == null || MgTaken(g, k, b) || MgAvoided(r, k, clock)) continue;
                    float d = MgFlat(knots[k].transform.position - hips).magnitude;
                    if (d < bestD) { bestD = d; best = k; }
                }
                if (best < 0) return false;
                MgClaim(b, r, best, "pull", "knot" + (best + 1), clock);
            }
            var knot = knots[r.Target];
            var kp = knot.transform.position;
            var axis = MgFlat(knot.PullAxis);
            axis = axis.sqrMagnitude > 1e-4f ? axis.normalized : -MgFlat(g.Station.transform.forward).normalized;
            var toKnot = MgFlat(kp - hips);
            bool holding = GrabHandle.Holds(mg, knot);
            if (holding)
            {
                // Pulling: walk the pulling way, the hands on the knot (the body keeps facing it while it grips).
                if (r.HeldAt < 0f)
                {
                    r.HeldAt = clock;
                    r.BestProgress = g.Game.Progress01;
                    r.BestAt = clock;
                }
                if (g.Game.Progress01 > r.BestProgress + .002f) { r.BestProgress = g.Game.Progress01; r.BestAt = clock; }
                if (clock - r.BestAt > 8f)
                {
                    MgGiveUp(b, r, "pull", "knot" + (r.Target + 1), "stalled", clock, 10f);
                    MgInput(ref input, Vector3.zero, toKnot, false, false);
                    return true;
                }
                MgInput(ref input, axis, toKnot, MgSprint(r, b), true);
                return true;
            }
            r.HeldAt = -1f;
            if (mg != null && b.Pawn.Grabbing)
            {
                // Holding something else (the floor, another handle): let go and try again.
                r.GripOffUntil = clock + .35f;
                r.ReachSince = -1f;
                MgInput(ref input, Vector3.zero, toKnot, false, false);
                return true;
            }
            // The spot: just past the knot on the pulling side, a little to one side of the rope (by the knot's number).
            var side = Vector3.Cross(Vector3.up, axis) * (r.Target % 2 == 0 ? 1f : -1f);
            var spot = kp + axis * .6f + side * .3f;
            float toSpot = MgFlat(spot - hips).magnitude;
            if (r.ReachSince < 0f && toSpot > .45f)
            {
                if (clock - r.TaskSince > 25f)
                {
                    MgGiveUp(b, r, "pull", "knot" + (r.Target + 1), "unreached", clock, 15f);
                    MgInput(ref input, Vector3.zero, toKnot, false, false);
                    return true;
                }
                var move = MgGoTo(hips, spot, 1.2f, .2f);
                MgInput(ref input, move, move, toSpot > 6f && MgSprint(r, b), false);
                return true;
            }
            // Reach: a slow step at the knot with Grab held until a hand takes it; let go and try again every 1.5 s.
            if (clock < r.GripOffUntil)
            {
                MgInput(ref input, Vector3.zero, toKnot, false, false);
                return true;
            }
            if (r.ReachSince < 0f) r.ReachSince = clock;
            if (clock - r.ReachSince > 1.5f || toKnot.magnitude > 1.6f)
            {
                r.Tries++;
                r.ReachSince = -1f;
                r.GripOffUntil = clock + .4f;
                if (r.Tries >= 4) MgGiveUp(b, r, "pull", "knot" + (r.Target + 1), "no_grip", clock, 15f);
                MgInput(ref input, Vector3.zero, toKnot, false, false);
                return true;
            }
            var step = toKnot.magnitude > .35f ? toKnot.normalized * .4f : Vector3.zero;
            MgInput(ref input, step, toKnot, false, true);
            return true;
        }

        // ------------------------------------------------------------------ D, the capstan

        const float CapstanPushRadius = 1.9f, CapstanBehind = .55f, CapstanOutside = 3.6f;
        const float CapstanInside = 2.9f;            // m from the drum: between the bars (they reach 3)
        const int CapstanHands = 4;                  // bots at one capstan; the others are left to the room's fights
        const float CapstanStalls = 8f, CapstanJerk = 1.5f;   // s the bars do not move though pushed; so long the other way then

        bool MgCapstanStep(Bot b, MgRun r, float clock, Vector3 hips, ref PawnInput input)
        {
            var g = r.G;
            var bars = g.Bars;
            var center = bars.position;
            var up = bars.transform.up;
            if (up.y < .5f) up = Vector3.up;
            // The bars stalled while pushed (somebody lies before one, the other team holds against it): a jerk back, and on. The way
            // round is the game's own: till 12-28 the whole team turned round here for 12 s and more, and pushed it nowhere.
            float progress = g.Game.Progress01;
            if (progress > g.BestProgress + .003f) { g.BestProgress = progress; g.BestAt = clock; }
            bool pushed = false;
            foreach (var o in mgRuns.Values) pushed |= o.G == g && o.ArriveAt >= 0f;
            if (!pushed) g.BestAt = Mathf.Max(g.BestAt, clock - 2f);
            if (clock - g.BestAt > CapstanStalls)
            {
                g.FlippedAt = clock;
                g.BestAt = clock;
                log.Line("mg_giveup", clock).S("bot", b.Name).I("team", b.Team).S("game", g.Game.GetType().Name).S("task", "push")
                   .S("target", "way").S("why", "stalled_jerk").F("progress01", progress, "0.###").End();
            }
            int max = Mathf.Min(CapstanHands, g.BarCols.Count);
            if (r.Target >= g.BarCols.Count || (r.Target >= 0 && g.BarCols[r.Target] == null)) MgRelease(b, r);
            if (r.Target < 0)
            {
                int taken = 0;
                for (int i = 0; i < g.BarCols.Count; i++) if (MgTaken(g, i, b)) taken++;
                if (taken >= max) return false;
                int best = -1;
                float bestD = float.MaxValue;
                for (int i = 0; i < g.BarCols.Count; i++)
                {
                    if (g.BarCols[i] == null || MgTaken(g, i, b) || MgAvoided(r, i, clock)) continue;
                    float d = MgFlat(MgBarSpot(g, i, center, up) - hips).magnitude;
                    if (d < bestD) { bestD = d; best = i; }
                }
                if (best < 0) return false;
                MgClaim(b, r, best, "push", "bar" + (best + 1), clock);
            }
            var spot = MgBarSpot(g, r.Target, center, up);
            var radial = MgFlat(hips - center);
            float rad = radial.magnitude;
            radial = rad > 1e-3f ? radial / rad : Vector3.forward;
            if (r.ArriveAt < 0f)
            {
                float toSpot = MgFlat(spot - hips).magnitude;
                // (Between the bars already, thrown there or come in as they turned: the bar ahead is as good as its own. On its way
                // to its own, beyond another bar or the drum, it pushed against its team: two against two, and the capstan stood
                // still for 25 s.)
                if (toSpot < .6f || rad > .6f && rad < CapstanInside) r.ArriveAt = clock;
                else
                {
                    if (clock - r.TaskSince > 30f)
                    {
                        MgGiveUp(b, r, "push", "bar" + (r.Target + 1), "unreached", clock, 10f);
                        MgInput(ref input, Vector3.zero, Vector3.zero, false, false);
                        return true;
                    }
                    // Round the outside of the bars (they reach 3 m) to the spot's side, then in to it.
                    var spotDir = MgFlat(spot - center).normalized;
                    var to = spot;
                    if (rad > 3.1f && Vector3.Angle(radial, spotDir) > 25f)
                    {
                        // a step round the ring at CapstanOutside, the short way
                        float sgn = Mathf.Sign(Vector3.Dot(Vector3.Cross(radial, spotDir), up));
                        var aside = Quaternion.AngleAxis(sgn * Mathf.Min(40f, Vector3.Angle(radial, spotDir)), up) * radial;
                        to = center + aside * CapstanOutside;
                    }
                    var move = MgGoTo(hips, to, 1f, .2f);
                    MgInput(ref input, move, move, toSpot > 6f && MgSprint(r, b), false);
                    return true;
                }
            }
            // Pushing: the marked way round at the bot's own radius, drawn back to the push radius; back to the spot if it
            // has been thrown off the ring.
            if (rad > 3.4f || rad < .6f)
            {
                r.ArriveAt = -1f;
                r.TaskSince = clock;
                MgInput(ref input, MgGoTo(hips, spot), Vector3.zero, false, false);
                return true;
            }
            var tangent = Vector3.Cross(up, radial).normalized * (clock - g.FlippedAt < CapstanJerk ? -g.Way : g.Way);
            var push = tangent + radial * Mathf.Clamp((CapstanPushRadius - rad) * .8f, -.6f, .6f);
            MgInput(ref input, push.normalized, push, MgSprint(r, b), false);
            return true;
        }

        // Behind bar i (against the way round) at the push radius.
        static Vector3 MgBarSpot(MgGameRun g, int i, Vector3 center, Vector3 up)
        {
            var d = MgFlat(g.BarCols[i].bounds.center - center);
            d = d.sqrMagnitude > 1e-4f ? d.normalized : Vector3.forward;
            var tangent = Vector3.Cross(up, d).normalized * g.Way;
            return center + d * CapstanPushRadius - tangent * CapstanBehind;
        }
    }
}
