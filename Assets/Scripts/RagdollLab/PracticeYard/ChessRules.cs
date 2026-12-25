using System.Collections.Generic;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// A chess position and the whole of the game's rules, for the practice yard's board (R887, user 11-28: "체스는 실제
    /// 체스 게임 규칙을 넣고"; it replaces R886's mate-in-one rules, which had no castling or en passant). Pure: no Unity
    /// types, so the engine (ChessEngine) can search on another thread.
    /// The board is 64 ints, square = rank * 8 + file (rank 0 is White's first rank, file 0 the a-file); a piece is 1..6
    /// (pawn, knight, bishop, rook, queen, king), White positive and Black negative, 0 empty.
    /// A move is one int: from | to &lt;&lt; 6 | promotion piece &lt;&lt; 12 | flag &lt;&lt; 15 (en passant, castling, a pawn's
    /// double step). Every rule is here: all moves and captures, the double step and en passant, castling (rights lost
    /// by moving or losing the king or rook; not out of, through or into check), promotion to any piece, check,
    /// checkmate, stalemate, and the draws by the fifty-move rule, threefold repetition and too little material.
    /// </summary>
    public sealed class ChessPosition
    {
        // R1183: the longest game another PC's board may say it is (the undo list holds MaxPly).
        public const int MostPly = 2000;
        public const int Pawn = 1, Knight = 2, Bishop = 3, Rook = 4, Queen = 5, King = 6;
        public const int FlagEnPassant = 1, FlagCastle = 2, FlagDouble = 3;
        public const string StartFen = "rnbqkbnr/pppppppp/8/8/8/8/PPPPPPPP/RNBQKBNR w KQkq - 0 1";
        const int MaxPly = 2048;

        public readonly int[] Sq = new int[64];
        /// <summary>White is to move.</summary>
        public bool White = true;
        /// <summary>Castling still allowed: 1 White king side, 2 White queen side, 4 Black king side, 8 Black queen side.</summary>
        public int Castle;
        /// <summary>The square a pawn may be taken on in passing, or -1.</summary>
        public int Ep = -1;
        /// <summary>Half moves since a pawn moved or a piece was taken (the fifty-move rule at 100).</summary>
        public int HalfMove;
        /// <summary>Half moves made on this position since it was set up.</summary>
        public int Ply;
        public ulong Hash;

        readonly int[] king = new int[2];
        readonly int[] undoMove = new int[MaxPly], undoTaken = new int[MaxPly], undoCastle = new int[MaxPly], undoEp = new int[MaxPly], undoHalf = new int[MaxPly];
        readonly ulong[] undoHash = new ulong[MaxPly];

        static readonly ulong[] ZPiece = new ulong[13 * 64], ZCastle = new ulong[16], ZEp = new ulong[8];
        static readonly ulong ZSide;
        static readonly int[] CastleKeep = new int[64];
        static readonly int[] KnightDf = { 1, 2, 2, 1, -1, -2, -2, -1 }, KnightDr = { 2, 1, -1, -2, -2, -1, 1, 2 };
        static readonly int[] KingDf = { 1, 1, 0, -1, -1, -1, 0, 1 }, KingDr = { 0, 1, 1, 1, 0, -1, -1, -1 };

        static ChessPosition()
        {
            ulong x = 0x9E3779B97F4A7C15UL;
            ulong Next() { x ^= x << 13; x ^= x >> 7; x ^= x << 17; return x; }
            for (int i = 0; i < ZPiece.Length; i++) ZPiece[i] = Next();
            for (int i = 0; i < 16; i++) ZCastle[i] = Next();
            for (int i = 0; i < 8; i++) ZEp[i] = Next();
            ZSide = Next();
            for (int i = 0; i < 64; i++) CastleKeep[i] = 15;
            CastleKeep[0] = 15 & ~2; CastleKeep[4] = 15 & ~3; CastleKeep[7] = 15 & ~1;
            CastleKeep[56] = 15 & ~8; CastleKeep[60] = 15 & ~12; CastleKeep[63] = 15 & ~4;
        }

        public static int Move(int from, int to, int promotion = 0, int flag = 0) => from | to << 6 | promotion << 12 | flag << 15;
        public static int From(int move) => move & 63;
        public static int To(int move) => move >> 6 & 63;
        public static int Promotion(int move) => move >> 12 & 7;
        public static int Flag(int move) => move >> 15 & 3;
        /// <summary>"e2e4", "e7e8q".</summary>
        public static string Name(int move) =>
            Name1(From(move)) + Name1(To(move)) + (Promotion(move) != 0 ? "" + " nbrq"[Promotion(move) - 1] : "");
        public static string Name1(int square) => "" + (char)('a' + square % 8) + (char)('1' + square / 8);

        /// <summary>The position of a FEN (the placement alone is taken as White to move with no castling); null when
        /// the placement is not eight ranks of eight.</summary>
        public static ChessPosition FromFen(string fen)
        {
            if (string.IsNullOrEmpty(fen)) return null;
            var parts = fen.Trim().Split(' ');
            var ranks = parts[0].Split('/');
            if (ranks.Length != 8) return null;
            var p = new ChessPosition();
            p.king[0] = p.king[1] = -1;
            for (int r = 0; r < 8; r++)
            {
                int file = 0;
                foreach (char c in ranks[r])
                {
                    if (c >= '1' && c <= '8') { file += c - '0'; continue; }
                    int piece = "pnbrqk".IndexOf(char.ToLowerInvariant(c)) + 1;
                    if (piece == 0 || file > 7) return null;
                    if (piece == 1 && (r == 0 || r == 7)) return null;   // R1183: no pawn stands there; its next move left the board
                    int s = (7 - r) * 8 + file++;
                    p.Sq[s] = char.IsUpper(c) ? piece : -piece;
                    if (piece == King) p.king[char.IsUpper(c) ? 0 : 1] = s;
                }
                if (file != 8) return null;
            }
            if (p.king[0] < 0 || p.king[1] < 0) return null;
            p.White = parts.Length < 2 || parts[1] != "b";
            if (parts.Length > 2)
                foreach (char c in parts[2])
                    p.Castle |= c == 'K' ? 1 : c == 'Q' ? 2 : c == 'k' ? 4 : c == 'q' ? 8 : 0;
            if (parts.Length > 3 && parts[3].Length == 2 && parts[3][0] >= 'a' && parts[3][0] <= 'h')
                p.Ep = (parts[3][1] - '1') * 8 + (parts[3][0] - 'a');
            if (parts.Length > 4) int.TryParse(parts[4], out p.HalfMove);
            p.Hash = p.ComputeHash();
            return p;
        }

        public ChessPosition Clone()
        {
            var c = new ChessPosition { White = White, Castle = Castle, Ep = Ep, HalfMove = HalfMove, Ply = Ply, Hash = Hash };
            System.Array.Copy(Sq, c.Sq, 64);
            c.king[0] = king[0]; c.king[1] = king[1];
            System.Array.Copy(undoHash, c.undoHash, Ply);
            System.Array.Copy(undoHalf, c.undoHalf, Ply);
            return c;
        }

        ulong ComputeHash()
        {
            ulong h = 0;
            for (int i = 0; i < 64; i++) if (Sq[i] != 0) h ^= ZPiece[(Sq[i] + 6) * 64 + i];
            h ^= ZCastle[Castle];
            if (Ep >= 0) h ^= ZEp[Ep & 7];
            if (!White) h ^= ZSide;
            return h;
        }

        public int KingSquare(bool white) => king[white ? 0 : 1];
        public bool InCheck => Attacked(king[White ? 0 : 1], !White);

        /// <summary>Is `square` attacked by the side `byWhite`?</summary>
        public bool Attacked(int square, bool byWhite)
        {
            int f = square & 7, r = square >> 3, s = byWhite ? 1 : -1;
            int pr = r - s;   // a white pawn attacks up the board, so it stands one rank below
            if (pr >= 0 && pr < 8)
            {
                if (f > 0 && Sq[pr * 8 + f - 1] == s * Pawn) return true;
                if (f < 7 && Sq[pr * 8 + f + 1] == s * Pawn) return true;
            }
            for (int i = 0; i < 8; i++)
            {
                int ff = f + KnightDf[i], rr = r + KnightDr[i];
                if (ff >= 0 && ff < 8 && rr >= 0 && rr < 8 && Sq[rr * 8 + ff] == s * Knight) return true;
                int df = KingDf[i], dr = KingDr[i];
                ff = f + df; rr = r + dr;
                if (ff < 0 || ff > 7 || rr < 0 || rr > 7) continue;
                int p = Sq[rr * 8 + ff];
                if (p == s * King) return true;
                int line = df == 0 || dr == 0 ? Rook : Bishop;
                while (true)
                {
                    if (p != 0)
                    {
                        if (p == s * Queen || p == s * line) return true;
                        break;
                    }
                    ff += df; rr += dr;
                    if (ff < 0 || ff > 7 || rr < 0 || rr > 7) break;
                    p = Sq[rr * 8 + ff];
                }
            }
            return false;
        }

        /// <summary>Every move the side to move might make, into `list` (some may leave its king in check: Make says so).
        /// `takesOnly`: captures and queen promotions alone. Returns how many.</summary>
        public int Generate(int[] list, bool takesOnly)
        {
            int n = 0, us = White ? 1 : -1;
            for (int s = 0; s < 64; s++)
            {
                int p = Sq[s] * us;
                if (p <= 0) continue;
                int f = s & 7, r = s >> 3;
                switch (p)
                {
                    case Pawn:
                    {
                        int ahead = s + 8 * us;
                        bool last = r == (White ? 6 : 1);
                        if (Sq[ahead] == 0)
                        {
                            if (last)
                            {
                                list[n++] = Move(s, ahead, Queen);
                                if (!takesOnly) { list[n++] = Move(s, ahead, Rook); list[n++] = Move(s, ahead, Bishop); list[n++] = Move(s, ahead, Knight); }
                            }
                            else if (!takesOnly)
                            {
                                list[n++] = Move(s, ahead);
                                if (r == (White ? 1 : 6) && Sq[ahead + 8 * us] == 0) list[n++] = Move(s, ahead + 8 * us, 0, FlagDouble);
                            }
                        }
                        for (int df = -1; df <= 1; df += 2)
                        {
                            if (f + df < 0 || f + df > 7) continue;
                            int t = ahead + df;
                            if (Sq[t] * us < 0)
                            {
                                if (last) { list[n++] = Move(s, t, Queen); list[n++] = Move(s, t, Rook); list[n++] = Move(s, t, Bishop); list[n++] = Move(s, t, Knight); }
                                else list[n++] = Move(s, t);
                            }
                            else if (t == Ep) list[n++] = Move(s, t, 0, FlagEnPassant);
                        }
                        break;
                    }
                    case Knight:
                        for (int i = 0; i < 8; i++)
                        {
                            int ff = f + KnightDf[i], rr = r + KnightDr[i];
                            if (ff < 0 || ff > 7 || rr < 0 || rr > 7) continue;
                            int t = rr * 8 + ff, there = Sq[t] * us;
                            if (there < 0 || (there == 0 && !takesOnly)) list[n++] = Move(s, t);
                        }
                        break;
                    case King:
                        for (int i = 0; i < 8; i++)
                        {
                            int ff = f + KingDf[i], rr = r + KingDr[i];
                            if (ff < 0 || ff > 7 || rr < 0 || rr > 7) continue;
                            int t = rr * 8 + ff, there = Sq[t] * us;
                            if (there < 0 || (there == 0 && !takesOnly)) list[n++] = Move(s, t);
                        }
                        if (!takesOnly)
                        {
                            // Castling: the right still held, the rook at home, the squares between empty, and the king
                            // not in check now nor on the square it passes (the one it lands on: Make).
                            int home = White ? 4 : 60, kingSide = White ? 1 : 4, queenSide = White ? 2 : 8;
                            if (s == home && (Castle & (kingSide | queenSide)) != 0 && !Attacked(home, !White))
                            {
                                if ((Castle & kingSide) != 0 && Sq[home + 1] == 0 && Sq[home + 2] == 0 && Sq[home + 3] == us * Rook && !Attacked(home + 1, !White))
                                    list[n++] = Move(home, home + 2, 0, FlagCastle);
                                if ((Castle & queenSide) != 0 && Sq[home - 1] == 0 && Sq[home - 2] == 0 && Sq[home - 3] == 0 && Sq[home - 4] == us * Rook && !Attacked(home - 1, !White))
                                    list[n++] = Move(home, home - 2, 0, FlagCastle);
                            }
                        }
                        break;
                    default:
                        for (int i = 0; i < 8; i++)
                        {
                            int df = KingDf[i], dr = KingDr[i];
                            bool straight = df == 0 || dr == 0;
                            if (p == Rook && !straight || p == Bishop && straight) continue;
                            int ff = f + df, rr = r + dr;
                            while (ff >= 0 && ff < 8 && rr >= 0 && rr < 8)
                            {
                                int t = rr * 8 + ff, there = Sq[t] * us;
                                if (there > 0) break;
                                if (there < 0) { list[n++] = Move(s, t); break; }
                                if (!takesOnly) list[n++] = Move(s, t);
                                ff += df; rr += dr;
                            }
                        }
                        break;
                }
            }
            return n;
        }

        /// <summary>Makes the move. False when it leaves the mover's own king in check (not allowed): Unmake it.</summary>
        public bool Make(int move)
        {
            int from = move & 63, to = move >> 6 & 63, promotion = move >> 12 & 7, flag = move >> 15 & 3;
            int us = White ? 1 : -1, piece = Sq[from], taken = Sq[to];
            undoMove[Ply] = move; undoCastle[Ply] = Castle; undoEp[Ply] = Ep; undoHalf[Ply] = HalfMove; undoHash[Ply] = Hash;
            ulong h = Hash ^ ZPiece[(piece + 6) * 64 + from];
            if (flag == FlagEnPassant)
            {
                int behind = to - 8 * us;
                taken = Sq[behind];
                Sq[behind] = 0;
                h ^= ZPiece[(taken + 6) * 64 + behind];
            }
            else if (taken != 0) h ^= ZPiece[(taken + 6) * 64 + to];
            undoTaken[Ply] = taken;
            int placed = promotion != 0 ? us * promotion : piece;
            Sq[from] = 0;
            Sq[to] = placed;
            h ^= ZPiece[(placed + 6) * 64 + to];
            if (flag == FlagCastle)
            {
                int rookFrom = to > from ? to + 1 : to - 2, rookTo = to > from ? to - 1 : to + 1, rook = us * Rook;
                Sq[rookFrom] = 0;
                Sq[rookTo] = rook;
                h ^= ZPiece[(rook + 6) * 64 + rookFrom] ^ ZPiece[(rook + 6) * 64 + rookTo];
            }
            if (piece == us * King) king[White ? 0 : 1] = to;
            int rights = Castle & CastleKeep[from] & CastleKeep[to];
            if (rights != Castle) { h ^= ZCastle[Castle] ^ ZCastle[rights]; Castle = rights; }
            if (Ep >= 0) h ^= ZEp[Ep & 7];
            Ep = flag == FlagDouble ? (from + to) >> 1 : -1;
            if (Ep >= 0) h ^= ZEp[Ep & 7];
            HalfMove = piece == us * Pawn || taken != 0 ? 0 : HalfMove + 1;
            bool mover = White;
            White = !White;
            Hash = h ^ ZSide;
            Ply++;
            return !Attacked(king[mover ? 0 : 1], !mover);
        }

        public void Unmake()
        {
            Ply--;
            int move = undoMove[Ply], from = move & 63, to = move >> 6 & 63, promotion = move >> 12 & 7, flag = move >> 15 & 3;
            White = !White;
            int us = White ? 1 : -1;
            int piece = promotion != 0 ? us * Pawn : Sq[to];
            Sq[from] = piece;
            Sq[to] = 0;
            if (flag == FlagEnPassant) Sq[to - 8 * us] = undoTaken[Ply];
            else Sq[to] = undoTaken[Ply];
            if (flag == FlagCastle)
            {
                int rookFrom = to > from ? to + 1 : to - 2, rookTo = to > from ? to - 1 : to + 1;
                Sq[rookTo] = 0;
                Sq[rookFrom] = us * Rook;
            }
            if (piece == us * King) king[White ? 0 : 1] = from;
            Castle = undoCastle[Ply]; Ep = undoEp[Ply]; HalfMove = undoHalf[Ply]; Hash = undoHash[Ply];
        }

        /// <summary>The side to move passes (the engine's null move); undone with UnmakeNull.</summary>
        public void MakeNull()
        {
            undoMove[Ply] = 0; undoCastle[Ply] = Castle; undoEp[Ply] = Ep; undoHalf[Ply] = HalfMove; undoHash[Ply] = Hash;
            if (Ep >= 0) Hash ^= ZEp[Ep & 7];
            Ep = -1;
            White = !White;
            Hash ^= ZSide;
            HalfMove++;
            Ply++;
        }

        public void UnmakeNull()
        {
            Ply--;
            White = !White;
            Ep = undoEp[Ply]; HalfMove = undoHalf[Ply]; Hash = undoHash[Ply];
        }

        /// <summary>The moves the side to move may really make.</summary>
        public List<int> LegalMoves()
        {
            var buffer = new int[256];
            int n = Generate(buffer, false);
            var legal = new List<int>(n);
            for (int i = 0; i < n; i++)
            {
                if (Make(buffer[i])) legal.Add(buffer[i]);
                Unmake();
            }
            return legal;
        }

        /// <summary>How often the position now on the board has stood there before with the same side to move (the
        /// draw by repetition at 2: the third time).</summary>
        public int Repeats()
        {
            int seen = 0;
            for (int i = Ply - 2, back = HalfMove - 2; i >= 0 && back >= 0; i -= 2, back -= 2)
                if (undoHash[i] == Hash) seen++;
            return seen;
        }

        /// <summary>Neither side can mate whatever happens: bare kings, or one knight or bishop alone.</summary>
        public bool TooLittleMaterial()
        {
            int minors = 0;
            for (int i = 0; i < 64; i++)
            {
                int p = Sq[i] < 0 ? -Sq[i] : Sq[i];
                if (p == 0 || p == King) continue;
                if (p == Pawn || p == Rook || p == Queen) return false;
                if (++minors > 1) return false;
            }
            return true;
        }

        public enum End { None, Checkmate, Stalemate, FiftyMoves, Repetition, Material }

        /// <summary>Whether the game is over as it stands (Checkmate: the side to move has lost).</summary>
        public End Over()
        {
            if (LegalMoves().Count == 0) return InCheck ? End.Checkmate : End.Stalemate;
            if (TooLittleMaterial()) return End.Material;
            if (HalfMove >= 100) return End.FiftyMoves;
            if (Repeats() >= 2) return End.Repetition;
            return End.None;
        }

        /// <summary>How many positions `depth` half moves on (the standard count that proves the move rules).</summary>
        public long Perft(int depth) => Perft(depth, new int[depth + 1][]);

        long Perft(int depth, int[][] buffers)
        {
            if (depth == 0) return 1;
            var buffer = buffers[depth] ?? (buffers[depth] = new int[256]);
            int n = Generate(buffer, false);
            long nodes = 0;
            for (int i = 0; i < n; i++)
            {
                if (Make(buffer[i])) nodes += Perft(depth - 1, buffers);
                Unmake();
            }
            return nodes;
        }
    }
}
