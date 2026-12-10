using System.Collections.Generic;
using System.Diagnostics;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// The practice yard's chess opponent (R887, user 11-28: "난이도를 상 중 하로 … 하는 초보, 중은 어느 정도 하는 사람,
    /// 상은 겁나 잘하는 사람으로 해서 로직을 넣어"). Pure (no Unity types): it thinks on another thread.
    /// One search for all three, held back differently:
    ///   Easy   a beginner: looks one move ahead (and at the captures that follow), judges by material and where the
    ///          pieces stand, misjudges every move by up to a pawn and more, and one move in four is simply any legal
    ///          move - it leaves pieces hanging and misses threats, but takes what is given.
    ///   Medium someone who plays: three moves deep with the captures played out, so it sees simple tactics (forks,
    ///          pieces left hanging, mates in two), a little unsure between moves that look alike.
    ///   Hard   very strong: as deep as HardSeconds allows (iterative deepening, usually 6 - 9 half moves in the middle
    ///          game and deeper in the endgame) with a transposition table, null-move pruning, late move reductions, a
    ///          check extension and killer / history move ordering; no mistakes on purpose. Only its first moves vary
    ///          (so games do not repeat).
    /// The judgment of a position: material, piece-square tables (the king's blended from the middle game's to the
    /// endgame's by what is left on the board), the bishop pair.
    /// </summary>
    public sealed class ChessEngine
    {
        public const int Easy = 0, Medium = 1, Hard = 2;
        public const double HardSeconds = 2.0;
        const int Infinite = 30000, Mate = 29000, MaxDepth = 48, TableBits = 20;

        static readonly int[] Worth = { 0, 100, 320, 330, 500, 900, 0 };
        // From White's side, the top row the eighth rank (the "simplified evaluation function" tables).
        static readonly int[][] Stand =
        {
            null,
            new[] { 0,0,0,0,0,0,0,0, 50,50,50,50,50,50,50,50, 10,10,20,30,30,20,10,10, 5,5,10,25,25,10,5,5, 0,0,0,20,20,0,0,0, 5,-5,-10,0,0,-10,-5,5, 5,10,10,-20,-20,10,10,5, 0,0,0,0,0,0,0,0 },
            new[] { -50,-40,-30,-30,-30,-30,-40,-50, -40,-20,0,0,0,0,-20,-40, -30,0,10,15,15,10,0,-30, -30,5,15,20,20,15,5,-30, -30,0,15,20,20,15,0,-30, -30,5,10,15,15,10,5,-30, -40,-20,0,5,5,0,-20,-40, -50,-40,-30,-30,-30,-30,-40,-50 },
            new[] { -20,-10,-10,-10,-10,-10,-10,-20, -10,0,0,0,0,0,0,-10, -10,0,5,10,10,5,0,-10, -10,5,5,10,10,5,5,-10, -10,0,10,10,10,10,0,-10, -10,10,10,10,10,10,10,-10, -10,5,0,0,0,0,5,-10, -20,-10,-10,-10,-10,-10,-10,-20 },
            new[] { 0,0,0,0,0,0,0,0, 5,10,10,10,10,10,10,5, -5,0,0,0,0,0,0,-5, -5,0,0,0,0,0,0,-5, -5,0,0,0,0,0,0,-5, -5,0,0,0,0,0,0,-5, -5,0,0,0,0,0,0,-5, 0,0,0,5,5,0,0,0 },
            new[] { -20,-10,-10,-5,-5,-10,-10,-20, -10,0,0,0,0,0,0,-10, -10,0,5,5,5,5,0,-10, -5,0,5,5,5,5,0,-5, 0,0,5,5,5,5,0,-5, -10,5,5,5,5,5,0,-10, -10,0,5,0,0,0,0,-10, -20,-10,-10,-5,-5,-10,-10,-20 },
            new[] { -30,-40,-40,-50,-50,-40,-40,-30, -30,-40,-40,-50,-50,-40,-40,-30, -30,-40,-40,-50,-50,-40,-40,-30, -30,-40,-40,-50,-50,-40,-40,-30, -20,-30,-30,-40,-40,-30,-30,-20, -10,-20,-20,-20,-20,-20,-20,-10, 20,20,0,0,0,0,20,20, 20,30,10,0,0,10,30,20 },
        };
        static readonly int[] KingLate = { -50,-40,-30,-20,-20,-30,-40,-50, -30,-20,-10,0,0,-10,-20,-30, -30,-10,20,30,30,20,-10,-30, -30,-10,30,40,40,30,-10,-30, -30,-10,30,40,40,30,-10,-30, -30,-10,20,30,30,20,-10,-30, -30,-30,0,0,0,0,-30,-30, -50,-30,-30,-30,-30,-30,-30,-50 };

        readonly ulong[] tableKey = new ulong[1 << TableBits];
        readonly int[] tableMove = new int[1 << TableBits];
        readonly short[] tableScore = new short[1 << TableBits];
        readonly sbyte[] tableDepth = new sbyte[1 << TableBits], tableKind = new sbyte[1 << TableBits];   // 1 exact, 2 at least, 3 at most
        readonly int[][] moves = new int[MaxDepth + 8][], order = new int[MaxDepth + 8][];
        readonly int[] killerA = new int[MaxDepth + 8], killerB = new int[MaxDepth + 8];
        readonly int[] history = new int[2 * 64 * 64];
        readonly Stopwatch clock = new Stopwatch();
        ChessPosition pos;
        double limit;
        bool timed, outOfTime;
        long nodes;

        /// <summary>Set from another thread to make Think give up (it returns the best move it has).</summary>
        public volatile bool Stop;
        /// <summary>What the last Think looked at: how deep it got, how many positions, its judgment in hundredths of a
        /// pawn for the side that moved (for the check and the log).</summary>
        public int LastDepth { get; private set; }
        public long LastNodes => nodes;
        public int LastScore { get; private set; }

        public ChessEngine()
        {
            for (int i = 0; i < moves.Length; i++) { moves[i] = new int[256]; order[i] = new int[256]; }
        }

        /// <summary>The move to play for the side to move at this level (0 when it has none). The position is searched on
        /// a copy; `random` gives the weaker levels their slips and every level its opening variety.</summary>
        public int Think(ChessPosition position, int level, System.Random random)
        {
            pos = position.Clone();
            Stop = outOfTime = false;
            nodes = 0;
            LastDepth = 0;
            clock.Restart();
            var legal = pos.LegalMoves();
            if (legal.Count == 0) return 0;
            if (legal.Count == 1) { LastDepth = 1; return legal[0]; }
            System.Array.Clear(history, 0, history.Length);
            System.Array.Clear(killerA, 0, killerA.Length);
            System.Array.Clear(killerB, 0, killerB.Length);
            if (level <= Easy)
            {
                // One move in four: whatever comes to hand.
                if (random.Next(4) == 0) { LastDepth = 0; return legal[random.Next(legal.Count)]; }
                return Pick(legal, 1, 130, random);
            }
            if (level == Medium) return Pick(legal, 3, 18, random);
            // Hard: its first moves vary a little (a full look four deep at each), then it thinks to the clock.
            if (position.Ply < 6) return Pick(legal, 4, 22, random);
            timed = true;
            limit = HardSeconds;
            int best = legal[0];
            for (int depth = 1; depth <= MaxDepth; depth++)
            {
                int score = Search(depth, -Infinite, Infinite, 0, true);
                if (outOfTime) break;
                int found = Probe(pos.Hash);
                if (found != 0) best = found;
                LastDepth = depth;
                LastScore = score;
                if (score > Mate - 200 || score < -Mate + 200) break;   // a forced mate found (or coming): no need to look on
                if (clock.Elapsed.TotalSeconds > limit * 0.55) break;   // the next depth would not finish
            }
            timed = false;
            return legal.Contains(best) ? best : legal[0];
        }

        // Every move looked at to `depth` with a full window, each judgment blurred by up to `blur`; the best is played.
        int Pick(List<int> legal, int depth, int blur, System.Random random)
        {
            timed = false;
            int best = legal[0], bestScore = int.MinValue, clean = -Infinite;
            foreach (int move in legal)
            {
                pos.Make(move);
                int score = -Search(depth - 1, -Infinite, Infinite, 1, true);
                pos.Unmake();
                if (Stop) break;
                clean = System.Math.Max(clean, score);
                // A mate seen is not blurred away (even a beginner plays the mate it sees).
                int seen = score > Mate - 200 ? score : score + random.Next(-blur, blur + 1);
                if (seen > bestScore) { bestScore = seen; best = move; }
            }
            LastDepth = depth;
            LastScore = clean;
            return best;
        }

        int Probe(ulong key)
        {
            int slot = (int)(key & ((1UL << TableBits) - 1));
            return tableKey[slot] == key ? tableMove[slot] : 0;
        }

        int Search(int depth, int alpha, int beta, int ply, bool mayPass)
        {
            if ((++nodes & 2047) == 0 && (Stop || (timed && clock.Elapsed.TotalSeconds > limit))) outOfTime = true;
            if (outOfTime || Stop) return 0;
            if (ply > 0 && (pos.HalfMove >= 100 || pos.Repeats() > 0 || pos.TooLittleMaterial())) return 0;
            if (ply >= MaxDepth) return Judge();
            bool check = pos.InCheck;
            if (check) depth++;
            if (depth <= 0) return Quiet(alpha, beta, ply);

            ulong key = pos.Hash;
            int slot = (int)(key & ((1UL << TableBits) - 1)), first = 0;
            if (tableKey[slot] == key)
            {
                first = tableMove[slot];
                if (ply > 0 && tableDepth[slot] >= depth)
                {
                    int stored = tableScore[slot];
                    if (stored > Mate - 200) stored -= ply; else if (stored < -Mate + 200) stored += ply;
                    int kind = tableKind[slot];
                    if (kind == 1 || (kind == 2 && stored >= beta) || (kind == 3 && stored <= alpha)) return stored;
                }
            }
            // Passing would still be good enough: this line is not worth looking at closely.
            if (mayPass && !check && depth >= 3 && ply > 0 && beta < Mate - 200 && HasPieces())
            {
                pos.MakeNull();
                int passed = -Search(depth - 3, -beta, -beta + 1, ply + 1, false);
                pos.UnmakeNull();
                if (outOfTime || Stop) return 0;
                if (passed >= beta) return beta;
            }

            var list = moves[ply];
            var rank = order[ply];
            int count = pos.Generate(list, false), us = pos.White ? 0 : 1;
            for (int i = 0; i < count; i++)
            {
                int m = list[i], to = m >> 6 & 63, taken = pos.Sq[to], mover = pos.Sq[m & 63];
                if (m == first) rank[i] = 1 << 28;
                else if (taken != 0 || (m >> 15 & 3) == ChessPosition.FlagEnPassant)
                    rank[i] = (1 << 24) + Worth[taken < 0 ? -taken : taken == 0 ? 1 : taken] * 16 - Worth[mover < 0 ? -mover : mover];
                else if ((m >> 12 & 7) != 0) rank[i] = (1 << 23) + (m >> 12 & 7);
                else if (m == killerA[ply]) rank[i] = (1 << 22) + 1;
                else if (m == killerB[ply]) rank[i] = 1 << 22;
                else rank[i] = history[(us * 64 + (m & 63)) * 64 + to];
            }
            int bestMove = 0, best = -Infinite, tried = 0, raised = alpha;
            for (int i = 0; i < count; i++)
            {
                int at = i;
                for (int j = i + 1; j < count; j++) if (rank[j] > rank[at]) at = j;
                int move = list[at];
                list[at] = list[i]; list[i] = move;
                int r = rank[at]; rank[at] = rank[i]; rank[i] = r;
                bool quiet = pos.Sq[move >> 6 & 63] == 0 && (move >> 12 & 7) == 0 && (move >> 15 & 3) != ChessPosition.FlagEnPassant;
                if (!pos.Make(move)) { pos.Unmake(); continue; }
                tried++;
                int score;
                if (tried == 1) score = -Search(depth - 1, -beta, -raised, ply + 1, true);
                else
                {
                    // Later quiet moves are looked at less deeply first, and again in full only if they surprise.
                    int less = depth >= 3 && tried > 4 && quiet && !check ? (tried > 12 ? 2 : 1) : 0;
                    score = -Search(depth - 1 - less, -raised - 1, -raised, ply + 1, true);
                    if (score > raised && (less > 0 || score < beta)) score = -Search(depth - 1, -beta, -raised, ply + 1, true);
                }
                pos.Unmake();
                if (outOfTime || Stop) return 0;
                if (score > best)
                {
                    best = score;
                    bestMove = move;
                    if (score > raised)
                    {
                        raised = score;
                        if (score >= beta)
                        {
                            if (quiet)
                            {
                                if (killerA[ply] != move) { killerB[ply] = killerA[ply]; killerA[ply] = move; }
                                history[(us * 64 + (move & 63)) * 64 + (move >> 6 & 63)] += depth * depth;
                            }
                            break;
                        }
                    }
                }
            }
            if (tried == 0) return check ? -Mate + ply : 0;   // checkmate (sooner is worse) or stalemate
            int keep = best;
            if (keep > Mate - 200) keep += ply; else if (keep < -Mate + 200) keep -= ply;
            tableKey[slot] = key;
            tableMove[slot] = bestMove;
            tableScore[slot] = (short)keep;
            tableDepth[slot] = (sbyte)System.Math.Min(depth, 127);
            tableKind[slot] = (sbyte)(best >= beta ? 2 : best > alpha ? 1 : 3);
            return best;
        }

        // The captures played out, so a position is never judged in the middle of an exchange.
        int Quiet(int alpha, int beta, int ply)
        {
            if ((++nodes & 2047) == 0 && (Stop || (timed && clock.Elapsed.TotalSeconds > limit))) outOfTime = true;
            if (outOfTime || Stop) return 0;
            int stand = Judge();
            if (ply >= MaxDepth) return stand;
            if (stand >= beta) return beta;
            if (stand > alpha) alpha = stand;
            var list = moves[ply];
            var rank = order[ply];
            int count = pos.Generate(list, true);
            for (int i = 0; i < count; i++)
            {
                int m = list[i], taken = pos.Sq[m >> 6 & 63], mover = pos.Sq[m & 63];
                rank[i] = Worth[taken < 0 ? -taken : taken == 0 ? 1 : taken] * 16 - Worth[mover < 0 ? -mover : mover] + ((m >> 12 & 7) != 0 ? 9000 : 0);
            }
            for (int i = 0; i < count; i++)
            {
                int at = i;
                for (int j = i + 1; j < count; j++) if (rank[j] > rank[at]) at = j;
                int move = list[at];
                list[at] = list[i]; list[i] = move;
                int r = rank[at]; rank[at] = rank[i]; rank[i] = r;
                if (!pos.Make(move)) { pos.Unmake(); continue; }
                int score = -Quiet(-beta, -alpha, ply + 1);
                pos.Unmake();
                if (outOfTime || Stop) return 0;
                if (score >= beta) return beta;
                if (score > alpha) alpha = score;
            }
            return alpha;
        }

        // The side to move has more than its king and pawns (else passing proves nothing: zugzwang).
        bool HasPieces()
        {
            int us = pos.White ? 1 : -1;
            for (int i = 0; i < 64; i++)
            {
                int p = pos.Sq[i] * us;
                if (p > ChessPosition.Pawn && p < ChessPosition.King) return true;
            }
            return false;
        }

        /// <summary>The position's worth for the side to move, in hundredths of a pawn.</summary>
        int Judge()
        {
            var sq = pos.Sq;
            int score = 0, pieces = 0, whiteBishops = 0, blackBishops = 0, whiteKing = 0, blackKing = 0;
            for (int i = 0; i < 64; i++)
            {
                int p = sq[i];
                if (p == 0) continue;
                if (p > 0)
                {
                    if (p == ChessPosition.King) { whiteKing = i; continue; }
                    score += Worth[p] + Stand[p][(7 - (i >> 3)) * 8 + (i & 7)];
                    if (p != ChessPosition.Pawn) pieces += Worth[p];
                    if (p == ChessPosition.Bishop) whiteBishops++;
                }
                else
                {
                    if (p == -ChessPosition.King) { blackKing = i; continue; }
                    score -= Worth[-p] + Stand[-p][(i >> 3) * 8 + (i & 7)];
                    if (p != -ChessPosition.Pawn) pieces += Worth[-p];
                    if (p == -ChessPosition.Bishop) blackBishops++;
                }
            }
            if (whiteBishops >= 2) score += 30;
            if (blackBishops >= 2) score -= 30;
            // The kings: hidden while the board is full, out in the middle once it has emptied.
            int late = 256 - System.Math.Min(256, pieces * 256 / 5200);
            int wk = (7 - (whiteKing >> 3)) * 8 + (whiteKing & 7), bk = (blackKing >> 3) * 8 + (blackKing & 7);
            score += (Stand[6][wk] * (256 - late) + KingLate[wk] * late) / 256;
            score -= (Stand[6][bk] * (256 - late) + KingLate[bk] * late) / 256;
            return pos.White ? score : -score;
        }
    }
}
