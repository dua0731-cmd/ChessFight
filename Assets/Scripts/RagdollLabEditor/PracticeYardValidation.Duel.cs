using ChessFight.Game;
using UnityEngine;

namespace ChessFight.RagdollLab.Editor
{
    /// <summary>
    /// The practice yard's automatic check, the chess game for two (R896): with the made-up second player of the
    /// online steps in the yard (PracticeYardValidation.Net.cs - its packets are made here and handed in, what this PC
    /// sends is kept), this PC's pawn is put on the board and the screen's questions are answered as a player would.
    /// First this player waits and the other joins (this one is White), then the other waits and this one is asked
    /// (this one is Black). Two real PCs are not checked here.
    /// </summary>
    public static partial class PracticeYardValidation
    {
        static int chessFrom, refusedFrom, blackMove;

        static void FeedChess(ChessNote n)
        {
            if (fake == null) return;
            fake.Inbox.Enqueue(new FakeCarrier.Packet { peer = Other, bytes = (byte[])YardWire.Chess(fake.Match, n).Clone() });
        }

        static int ChessSent(byte kind, int from, bool reliableOnly = false)
        {
            int count = 0;
            for (int i = from; i < fake.Sent.Count; i++)
            {
                var p = fake.Sent[i];
                if (reliableOnly && !p.reliable) continue;
                if (YardWire.TypeOf(p.bytes) == YardWire.TypeChess && YardWire.ReadChess(p.bytes, fake.Match, out var n) && n.kind == kind) count++;
            }
            return count;
        }

        static int MoveOf(ChessPosition p, int from, int to)
        {
            foreach (int m in p.LegalMoves()) if (ChessPosition.From(m) == from && ChessPosition.To(m) == to) return m;
            return 0;
        }

        static void AddChessSteps()
        {
            Add("two-player chess: onto the board", 0.2f, () =>
            {
                var sent = new ChessNote { kind = ChessNote.Board, a = 76561198000000001UL, b = 76561198000000002UL, ply = 37, move = 123456, end = 1,
                                           fen = "r3k2r/8/8/3pP3/8/8/8/R3K2R w KQkq d6 3 1" };
                byte[] bytes = (byte[])YardWire.Chess(42, sent).Clone();
                bool ok = YardWire.ReadChess(bytes, 42, out var got);
                var back = ChessPosition.FromFen(sent.fen);
                Check("D0 a chess word comes out of its packet as it went in, and a position out of its FEN", ok && got.kind == sent.kind && got.a == sent.a
                      && got.b == sent.b && got.ply == 37 && got.move == 123456 && got.end == 1 && got.fen == sent.fen && !YardWire.ReadChess(bytes, 43, out _)
                      && YardChess.Fen(back) == sent.fen && YardChess.Fen(ChessPosition.FromFen(ChessPosition.StartFen)) == ChessPosition.StartFen,
                      ok ? got.fen + " / " + YardChess.Fen(back) : "not read");
                Spawner.MoveTo(YardChess.SquareCentre(12), Quaternion.identity);
                chessFrom = fake.Sent.Count;
            });
            Add("two-player chess: asked how to play", 0.8f, () =>
            {
                var hud = PracticeYardHud.Current;
                var chess = Yard.Chess;
                bool asked = chess.Asking && hud.Asking;
                hud.Answer(0);            // yes
                bool how = chess.Asking && hud.Asking;
                hud.Answer(1);            // with another player
                Check("D1 on the board: yes, then how to play - with another player, this one waits for one", asked && how && chess.Seeking
                      && !chess.Playing && !hud.Asking, "asked " + asked + ", how " + how + ", waiting " + chess.Seeking);
                // R897: the waiting called off (the grab key does this), then begun again for the steps after.
                int at = fake.Sent.Count;
                chess.CancelSeeking();
                Check("D1b the waiting can be called off, and the others are told", !chess.Seeking && ChessSent(ChessNote.SeekOff, at) == 1, "waiting " + chess.Seeking);
                chess.SeekForTest();
                chessFrom = fake.Sent.Count;
            });
            Add("two-player chess: somebody comes", 1.3f, () =>
            {
                int seeks = ChessSent(ChessNote.Seek, chessFrom);
                Check("D2 the others in the yard are told this player waits for a game, about once a second", seeks >= 1 && seeks <= 3, seeks + " in 1.3 s");
                Check("D2 the others in the yard are told this player waits for a game, about once a second", seeks >= 1 && seeks <= 3, seeks + " in 1.3 s");
                FeedChess(new ChessNote { kind = ChessNote.Join, a = Other, b = Me });
            });
            Add("two-player chess: the game begins", 0.3f, () =>
            {
                var chess = Yard.Chess;
                Check("D3 the other player joins: a game for two, this player White, the board sent to everybody", chess.InDuel && chess.Playing
                      && chess.PlaysWhite && chess.DuelWhite == Me && chess.DuelBlack == Other && !chess.Seeking && ChessSent(ChessNote.Board, chessFrom, true) >= 1,
                      "white " + chess.DuelWhite + ", black " + chess.DuelBlack + ", boards " + ChessSent(ChessNote.Board, chessFrom));
                // R897: at the board in a game, the eagles do not take this player; the other player's PC says the same of its own.
                var mine = Yard.Local;
                Check("D3b a player at the chess board in a game is not the eagles' to take", mine.Safe && chess.AtPlay, "safe " + mine.Safe);
                fake.Inbox.Enqueue(new FakeCarrier.Packet { peer = Other, bytes = (byte[])YardWire.Input(fake.Match, ++fedSequence, 0,
                    new YardInput { chess = true, skills = fedSkills }).Clone() });
                int before = fake.Sent.Count;
                chess.Press(12);
                int holds = ChessSent(ChessNote.Hold, before, true);
                chess.Press(28);
                Check("D3c picking up a piece is told to the others (R968)", holds == 1, holds + " hold words");
                // R968: Black picks up its e-pawn first; this PC shows it held up over Black's pawn.
                FeedChess(new ChessNote { kind = ChessNote.Hold, a = Other, ply = 1, move = 52 });
            });
            Add("two-player chess: the other player holds a piece", 0.6f, () =>
            {
                var chess = Yard.Chess;
                float lifted = chess.PieceHeight(52) - YardChess.SquareCentre(52).y;
                Check("D3d the piece the other player picked up is held up here too, over its pawn (R968)", chess.HeldByOther == 52 && lifted > 0.5f,
                      "held " + chess.HeldByOther + ", " + lifted.ToString("0.00") + " m up");
                // Black's answer, as its PC sends it.
                blackMove = MoveOf(chess.Position, 52, 36);
                FeedChess(new ChessNote { kind = ChessNote.Move, a = Other, ply = 2, move = blackMove });
            });
            Add("two-player chess: the other player's move", 0.9f, () =>
            {
                var p = Yard.Chess.Position;
                var theirs = Yard.SeatOf(OtherPawn);
                Check("D4b the other player's PC says it is at its chess game: its pawn is not taken here either", theirs != null && theirs.Safe, "");
                Check("D4 this player's move goes out, the other's comes in and is played", blackMove != 0 && p.Ply == 2 && p.White && p.Sq[28] == 1
                      && p.Sq[36] == -1 && p.Sq[52] == 0, "ply " + p.Ply + ", " + YardChess.Fen(p));
                Check("D4c the held piece is set down by the move: nothing held up any more (R968)", Yard.Chess.HeldByOther < 0
                      && Mathf.Abs(Yard.Chess.PieceHeight(36) - YardChess.SquareCentre(36).y) < 0.3f, "held " + Yard.Chess.HeldByOther);
                refusedFrom = ChessSent(ChessNote.Board, chessFrom, true);
                // Not Black's turn: refused, and Black is told where the game is.
                FeedChess(new ChessNote { kind = ChessNote.Move, a = Other, ply = 3, move = blackMove });
            });
            Add("two-player chess: a move out of turn", 0.3f, () =>
            {
                var p = Yard.Chess.Position;
                Check("D5 a move out of turn is refused and the board sent back to its player", p.Ply == 2 && p.White
                      && ChessSent(ChessNote.Board, chessFrom, true) > refusedFrom, "ply " + p.Ply);
                FeedChess(new ChessNote { kind = ChessNote.Leave, a = Other });
            });
            Add("two-player chess: the other player leaves", 0.3f, () =>
            {
                var chess = Yard.Chess;
                Check("D6 the other player left: the game is over, nothing more is played", chess.DuelOver && chess.InDuel, "over " + chess.DuelOver);
            });
            // The board waits again in a moment; meanwhile the other player waits for a game: this one, still on the
            // board, is asked to play it.
            Add("two-player chess: asked to play somebody waiting", 0f, () =>
            {
                var hud = PracticeYardHud.Current;
                var chess = Yard.Chess;
                bool asked = chess.Asking && hud.Asking && chess.SeekerHeard == Other && !chess.Playing;
                int at = fake.Sent.Count;
                hud.Answer(0);
                Check("D7 on the board with somebody waiting: asked to play that one, and yes asks it for the game", asked && ChessSent(ChessNote.Join, at) == 1,
                      "asked " + asked + ", joins sent " + ChessSent(ChessNote.Join, at));
                // Its board: the game begins with this player Black; then White's first move.
                FeedChess(new ChessNote { kind = ChessNote.Board, a = Other, b = Me, ply = 0, fen = YardChess.Fen(ChessPosition.FromFen(ChessPosition.StartFen)) });
                var after = ChessPosition.FromFen(ChessPosition.StartFen);
                int e4 = MoveOf(after, 12, 28);
                after.Make(e4);
                FeedChess(new ChessNote { kind = ChessNote.Board, a = Other, b = Me, ply = 1, move = e4, fen = YardChess.Fen(after) });
            }, () =>
            {
                FeedChess(new ChessNote { kind = ChessNote.Seek, a = Other });
                var chess = Yard.Chess;
                return !chess.Playing && chess.Asking && chess.SeekerHeard == Other;
            }, 10f);
            Add("two-player chess: playing Black", 0.9f, () =>
            {
                var chess = Yard.Chess;
                var p = chess.Position;
                bool began = chess.InDuel && !chess.PlaysWhite && chess.DuelWhite == Other && p.Ply == 1 && !p.White && p.Sq[28] == 1;
                int at = fake.Sent.Count;
                chess.Press(8);            // a white pawn: not this player's
                bool refused = chess.Selected < 0;
                chess.Press(52);
                chess.Press(36);
                p = chess.Position;
                int sent = ChessSent(ChessNote.Move, at);
                Check("D8 the game the other began: this player is Black, moves only its own pieces, and its move goes to White", began && refused
                      && p.Ply == 2 && p.White && p.Sq[36] == -1 && sent == 1,
                      "began " + began + ", white piece refused " + refused + ", ply " + p.Ply + ", moves sent " + sent);
                FeedChess(new ChessNote { kind = ChessNote.Leave, a = Other });
                Spawner.MoveTo(Spawner.StartPosition, Spawner.StartRotation);
                stepStart = Time.time;
            });
        }
    }
}
