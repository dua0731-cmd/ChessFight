using System;
using System.Collections.Generic;

namespace ChessFight.Network
{
    // JY-sword-rework (2026-12-05), the 12-04 proposal's "판이 체스를 둬요": in a BoardMoves match the board plays a
    // chess move every few seconds from early on, instead of Classic's four passes that erase squares from 2:00 (a
    // match rarely lasted that long). A move takes no square for good:
    //   - a ghost rook rolls down a whole line and shoves what stands on it toward the line's end;
    //   - a bishop's diagonal of four drops out for a few seconds and comes back (the rook's 성벽 붕괴 does the same);
    //   - a knight slams down on its L of three and throws what stands there up.
    // Only the queen still takes the rim for good, a minute before the end. Like the ghost passes, the whole plan comes
    // from the match's seed and its length, so every PC works out the same moves from the seed and the clock and
    // nothing rides on the wire. Core: no Unity.
    public enum SwordMoveKind : byte { RookSweep = 0, BishopOut = 1, KnightSlam = 2 }

    public sealed class SwordMove
    {
        /// <summary>The clock second its warning starts (the squares light up, the ghost fades in).</summary>
        public double At;
        public SwordMoveKind Kind;
        /// <summary>Its squares in path order. The rook's are the whole line, first to last the way it rolls.</summary>
        public int[] Cells = new int[0];
        /// <summary>The rook's way, a square a step (0, 0 for the others).</summary>
        public int Dx, Dy;

        public const double Warning = 1.5;
        /// <summary>The rook's roll from its first square to its last.</summary>
        public const double RollTime = 1.1;
        /// <summary>The knight's slam, and the moment a move is over on the screen.</summary>
        public const double SlamTime = 0.3;

        /// <summary>The move itself: the rook starts rolling, the diagonal drops, the knight lands.</summary>
        public double ActAt => At + Warning;

        public PieceKind Piece => Kind == SwordMoveKind.RookSweep ? PieceKind.Rook : Kind == SwordMoveKind.BishopOut ? PieceKind.Bishop : PieceKind.Knight;

        /// <summary>When it is over (<paramref name="bishopOut"/>: how long a diagonal stays out).</summary>
        public double EndAt(double bishopOut) =>
            Kind == SwordMoveKind.BishopOut ? ActAt + Math.Max(0, bishopOut) : Kind == SwordMoveKind.RookSweep ? ActAt + RollTime : ActAt + SlamTime;

        /// <summary>The clock second the rolling rook's middle is over square number <paramref name="index"/> of its line.</summary>
        public double RollsOver(int index) => ActAt + RollTime * (Cells.Length <= 1 ? 0 : (double)index / (Cells.Length - 1));
    }

    public static class SwordMoves
    {
        /// <summary>The queen takes the rim then (a BoardMoves match's one erasing pass).</summary>
        public static double RimAt(double duration, SwordTune tune)
        {
            return Math.Max(10, duration - (tune != null ? tune.RimBeforeEnd : 60));
        }

        /// <summary>A BoardMoves match's passes in the shape the board's own code plays (SwordGhosts.Plan's: four, the
        /// queen last): three that take nothing, and the queen's rim at <see cref="RimAt"/>.</summary>
        public static List<SwordGhost> Ghosts(double duration, SwordTune tune)
        {
            double rim = RimAt(duration, tune);
            var plan = new List<SwordGhost>();
            plan.Add(new SwordGhost { At = rim, Piece = PieceKind.Rook });
            plan.Add(new SwordGhost { At = rim, Piece = PieceKind.Bishop });
            plan.Add(new SwordGhost { At = rim, Piece = PieceKind.Knight });
            plan.Add(new SwordGhost { At = rim, Piece = PieceKind.Queen, Cells = SwordGhosts.RimPath() });
            return plan;
        }

        /// <summary>
        /// Every move of a match, in order. One every <see cref="SwordTune.MoveEvery"/> s from
        /// <see cref="SwordTune.MoveFirst"/>, none in the seconds the queen takes the rim, none in the last five. The
        /// three kinds come in a shuffled order that repeats, so each is seen once in three moves. Once the rim is gone
        /// a move keeps to the inner squares. A diagonal or an L that would cut the board in two or leave a side under
        /// two respawn squares is drawn again (20 tries, then that move is left out).
        /// </summary>
        public static List<SwordMove> Plan(int seed, double duration, SwordTune tune)
        {
            var moves = new List<SwordMove>();
            if (tune == null || tune.MoveEvery < 5) return moves;
            var rng = new Random(seed ^ 0x2B5C7A11);
            double rimAt = RimAt(duration, tune);
            var order = new[] { SwordMoveKind.RookSweep, SwordMoveKind.BishopOut, SwordMoveKind.KnightSlam };
            for (int i = order.Length - 1; i > 0; i--)
            {
                int j = rng.Next(i + 1);
                var keep = order[i]; order[i] = order[j]; order[j] = keep;
            }
            var rimGone = new bool[SwordBoard.Count];
            for (int c = 0; c < SwordBoard.Count; c++) rimGone[c] = SwordBoard.Rim(c);
            var whole = new bool[SwordBoard.Count];
            int n = 0;
            for (double at = Math.Max(5, tune.MoveFirst); at + SwordMove.Warning + 3 < duration - 5; at += tune.MoveEvery, n++)
            {
                var kind = order[n % order.Length];
                // the queen's own seconds: her warning, her drop and a breath after
                if (at + SwordMove.Warning + Math.Max(SwordMove.RollTime, tune.BishopOut) > rimAt - 0.5 && at < rimAt + SwordGhost.Warning + 2) continue;
                bool inner = at + SwordMove.Warning + Math.Max(SwordMove.RollTime, tune.BishopOut) >= rimAt;
                bool[] erased = inner ? rimGone : whole;
                SwordMove move = null;
                for (int attempt = 0; attempt < 20 && move == null; attempt++)
                    move = kind == SwordMoveKind.RookSweep ? Rook(rng, inner) : kind == SwordMoveKind.BishopOut ? Bishop(rng, inner, erased) : Knight(rng, inner);
                if (move == null) continue;
                move.At = at;
                moves.Add(move);
            }
            return moves;
        }

        static bool Allowed(int cell, bool inner)
        {
            return cell >= 0 && !SwordBoard.Obstacle(cell) && !(inner && SwordBoard.Rim(cell));
        }

        /// <summary>A whole rank or file that has no pedestal on it (b, g, 2 and 7 have), rolled either way; the inner
        /// six squares of an inner line once the rim is gone.</summary>
        static SwordMove Rook(Random rng, bool inner)
        {
            int[] lines = inner ? new[] { 2, 3, 4, 5 } : new[] { 0, 2, 3, 4, 5, 7 };
            bool rank = rng.Next(2) == 0;
            int line = lines[rng.Next(lines.Length)];
            bool forward = rng.Next(2) == 0;
            int from = inner ? 1 : 0, to = inner ? SwordBoard.Size - 2 : SwordBoard.Size - 1;
            var cells = new List<int>();
            for (int k = from; k <= to; k++)
            {
                int along = forward ? k : from + to - k;
                cells.Add(rank ? SwordBoard.Cell(along, line) : SwordBoard.Cell(line, along));
            }
            int step = forward ? 1 : -1;
            return new SwordMove { Kind = SwordMoveKind.RookSweep, Cells = cells.ToArray(), Dx = rank ? step : 0, Dy = rank ? 0 : step };
        }

        /// <summary>A diagonal of four (pedestals stay), whose loss keeps the board whole.</summary>
        static SwordMove Bishop(Random rng, bool inner, bool[] erased)
        {
            int dx = rng.Next(2) == 0 ? 1 : -1, dy = rng.Next(2) == 0 ? 1 : -1;
            int x = rng.Next(SwordBoard.Size), y = rng.Next(SwordBoard.Size);
            var cells = new List<int>();
            for (int i = 0; i < 4; i++)
            {
                int c = SwordBoard.Cell(x + dx * i, y + dy * i);
                if (c < 0 || (inner && SwordBoard.Rim(c))) return null;
                if (!SwordBoard.Obstacle(c)) cells.Add(c);
            }
            if (cells.Count < 3 || !Whole(erased, cells)) return null;
            return new SwordMove { Kind = SwordMoveKind.BishopOut, Cells = cells.ToArray() };
        }

        /// <summary>An L of three (pedestals stay).</summary>
        static SwordMove Knight(Random rng, bool inner)
        {
            int[] ax = { 1, -1, 0, 0 }, ay = { 0, 0, 1, -1 };
            int a = rng.Next(4);
            int px = ay[a], py = ax[a];
            if (rng.Next(2) == 0) { px = -px; py = -py; }
            int x = rng.Next(SwordBoard.Size), y = rng.Next(SwordBoard.Size);
            int[] raw = { SwordBoard.Cell(x + ax[a], y + ay[a]), SwordBoard.Cell(x + 2 * ax[a], y + 2 * ay[a]), SwordBoard.Cell(x + 2 * ax[a] + px, y + 2 * ay[a] + py) };
            var cells = new List<int>();
            foreach (int c in raw)
            {
                if (c < 0 || (inner && SwordBoard.Rim(c))) return null;
                if (!SwordBoard.Obstacle(c)) cells.Add(c);
            }
            if (cells.Count < 2) return null;
            return new SwordMove { Kind = SwordMoveKind.KnightSlam, Cells = cells.ToArray() };
        }

        /// <summary>With these squares out too, the board is one piece and each side keeps two respawn squares.</summary>
        static bool Whole(bool[] erased, List<int> cells)
        {
            var now = (bool[])erased.Clone();
            bool queenDone = true;
            for (int c = 0; c < SwordBoard.Count; c++) if (SwordBoard.Rim(c) && !now[c]) { queenDone = false; break; }
            foreach (int c in cells) { if (c < 0 || now[c]) return false; now[c] = true; }
            return SwordBoard.Connected(now) && SwordBoard.SpawnCells(0, now, queenDone).Count >= 2 && SwordBoard.SpawnCells(1, now, queenDone).Count >= 2;
        }

        /// <summary>The squares that are out at this clock second (the bishops' diagonals that have dropped and are not
        /// back yet).</summary>
        public static bool[] OutAt(List<SwordMove> plan, double clock, double bishopOut)
        {
            var gone = new bool[SwordBoard.Count];
            if (plan == null) return gone;
            foreach (var m in plan)
                if (m.Kind == SwordMoveKind.BishopOut && clock >= m.ActAt && clock < m.EndAt(bishopOut))
                    foreach (int c in m.Cells) gone[c] = true;
            return gone;
        }

        /// <summary>The squares nobody should be put back on at this clock second: a move's squares from its warning
        /// (a little before, so a piece chosen for one is not caught) until it is over.</summary>
        public static bool[] Busy(List<SwordMove> plan, double clock, double bishopOut)
        {
            var busy = new bool[SwordBoard.Count];
            if (plan == null) return busy;
            foreach (var m in plan)
                if (clock >= m.At - 1.0 && clock < m.EndAt(bishopOut) + 0.5)
                    foreach (int c in m.Cells) busy[c] = true;
            return busy;
        }

        /// <summary>The move whose warning or act is running at this clock second (null: none).</summary>
        public static SwordMove Current(List<SwordMove> plan, double clock, double bishopOut)
        {
            if (plan == null) return null;
            foreach (var m in plan) if (clock >= m.At && clock < m.EndAt(bishopOut)) return m;
            return null;
        }
    }
}
