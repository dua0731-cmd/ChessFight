using System.Text;
using ChessFight.Game;
using ChessFight.Network;
using UnityEngine;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// The practice yard's chess board, a game between two players (R896, user 11-28: "예를 누르면 혼자 하기랑 다른
    /// 플레이어랑 하기를 나눠서 선택 … 다른 플레이어랑 하기를 누르면 2명이서 플레이 하는 방식"). After "yes" the board asks
    /// how: alone (the three levels, against the computer, as before) or with another player.
    ///   With another player: this player waits on the board for one (it says so to the others in the yard once a
    ///   second). Another player of the yard who steps onto the board is asked whether to play that one; on yes the
    ///   game begins - the one who waited is White, the one who came is Black. Each moves its own pieces on its own
    ///   turn the same way as alone (the grab key on a piece, again on the square). Stepping off the board for a
    ///   few seconds stops the waiting; a game left alone for AwayReset, or whose other player is gone from the yard,
    ///   is over ("the other player left").
    ///   Everybody else in the yard sees the game on the board (they watch; the board does not ask them anything
    ///   until it is over). A player in a game of its own against the computer keeps its own board.
    /// It runs over the online yard's packets (YardNet.SendChess, ChessNote), between the players themselves:
    ///   Seek / SeekOff   "I am waiting for somebody to play" / no longer (to everybody)
    ///   Join             "I will play you" (to the one waiting)
    ///   Board            White's word on the game - who plays, the position (a FEN), the move that led to it, how it
    ///                    ended - to everybody at each move and once a second. White's PC decides the game: Black's
    ///                    moves go to it (Move) and come back in the next Board; Black shows its own move at once and
    ///                    takes White's position if that move was not accepted.
    ///   Leave            "I have left the game" (to everybody)
    ///   Hold             "I have picked up the piece on this square" / put it back (move = -1) (to everybody; R968,
    ///                    user 12-01: "상대방 드는 모션이 안보임") - the others float it over that player's pawn as
    ///                    the holder sees it, until the move arrives (an older PC does not know the word and skips it)
    /// Every PC plays the same rules (ChessRules), so a move is checked wherever it arrives.
    /// </summary>
    public sealed partial class YardChess
    {
        const float SeekEvery = 1f, SeekLasts = 3f, BoardEvery = 1f, BoardLasts = 5f, JoinWait = 4f, SeekAway = 4f, AheadFor = 2.5f;
        const int LeftGame = 100;

        ulong duelWhite, duelBlack, seeker, joining, toldSeeker, declinedSeeker, holder;
        int heldThere = -1;   // R968: the square whose piece the other player (or, watching, either) holds up
        bool seeking, remoteMove, hooked;
        int duelEnd, lastMove;
        float seekHeardAt = -100f, seekSentAt = -100f, boardHeardAt = -100f, boardSentAt = -100f, joinAskedAt = -100f, seekAwayFor, movedAt = -100f;

        YardNet Net => course != null ? course.Net : null;
        ulong Me => Net != null ? Net.SelfId : 0;
        /// <summary>This player waits on the board for another to play.</summary>
        public bool Seeking => seeking;
        /// <summary>This player is in a game with another player.</summary>
        public bool InDuel => duelWhite != 0 && Me != 0 && (duelWhite == Me || duelBlack == Me);
        /// <summary>Two other players' game is on the board.</summary>
        public bool Watching => duelWhite != 0 && !InDuel;
        public bool PlaysWhite => !InDuel || duelWhite == Me;
        ulong Opponent => duelWhite == Me ? duelBlack : duelWhite;
        string NameOf(ulong id) => Net != null ? Net.NameOf(id) : "";

        // Nobody's two-player game is on this board any more (nothing is said to anybody).
        void ClearDuel()
        {
            duelWhite = duelBlack = joining = 0;
            duelEnd = 0;
            seeking = remoteMove = false;
            heldThere = -1;
            holder = 0;
        }

        // ------------------------------------------------------------------ a piece held up by the other player (R968)

        // This player picked up a piece (square) or put it back (-1): the others are told, to show it.
        void SendHold(int square)
        {
            if (!InDuel) return;
            Net?.SendChess(0, new ChessNote { kind = ChessNote.Hold, a = Me, ply = (ushort)position.Ply, move = square }, true);
        }

        void HearHold(ulong from, ChessNote n)
        {
            bool player = InDuel ? from == Opponent : Watching && (from == duelWhite || from == duelBlack);
            if (!player || n.ply != position.Ply || slideSince >= 0f || ended != ChessPosition.End.None || duelEnd != 0) return;
            if (n.move < 0 || n.move > 63) { DropHeld(true); return; }
            // Only a piece of the holder's own colour, on its own turn.
            bool white = from == duelWhite;
            int piece = position.Sq[n.move];
            if (piece == 0 || piece > 0 != white || position.White != white) return;
            if (heldThere >= 0 && heldThere != n.move) DropHeld(false);
            if (heldThere == n.move) return;
            heldThere = n.move;
            holder = from;
            FxPicked(n.move);
        }

        // The held piece back on its square (with the same knock as one's own, when it is put back).
        void DropHeld(bool knock)
        {
            if (heldThere < 0) return;
            if (pieces.TryGetValue(heldThere, out var p) && p != null)
            {
                p.position = SquareCentre(heldThere);
                p.rotation = Facing(heldThere);
                if (knock)
                {
                    bounces.Add(new Bounce { t = p, since = Time.time });
                    Cue(PieceKnock, .5f, 1f);
                }
            }
            heldThere = -1;
            holder = 0;
            FxPutBack();
        }

        // Every frame: the held piece floats over its holder's pawn (it stays on its square if that pawn is not here).
        void CarryHeld(float now)
        {
            if (heldThere < 0 || !pieces.TryGetValue(heldThere, out var p) || p == null) return;
            var pawn = Net != null ? Net.PawnOfPlayer(holder) : null;
            if (pawn == null || pawn.Hips == null) return;
            FxCarry(p, pawn.Hips.position, now);
        }

        /// <summary>For the check: the square whose piece another player holds up (-1: none), and that piece's height.</summary>
        public int HeldByOther => heldThere;
        public float PieceHeight(int square) => pieces.TryGetValue(square, out var p) && p != null ? p.position.y : float.NaN;

        // ------------------------------------------------------------------ looking for somebody to play

        void StartSeeking(PracticeYardHud hud)
        {
            var net = Net;
            if (Watching) { hud?.Notice(Loc.T("다른 대국이 진행 중입니다. 끝난 뒤에 다시 시도해 주세요"), 3f); return; }
            // Somebody is waiting already: that is the other player.
            if (seeker != 0 && net != null && net.Here(seeker)) { Join(hud, seeker); return; }
            seeking = true;
            seekAwayFor = 0f;
            seekSentAt = -100f;
            hud?.Notice(net != null && net.Online ? Loc.F("대국 상대를 찾기 시작했습니다. {0} 키를 누르거나 체스판을 벗어나면 취소됩니다", "[" + GameSettings.KeyCap(GameKey.Grab) + "]")
                                                 : Loc.T("지금 연습장에 다른 플레이어가 없습니다. 플레이어가 입장하면 대국을 신청할 수 있습니다"), 4.5f);
        }

        void StopSeeking(bool say)
        {
            if (!seeking) return;
            seeking = false;
            Net?.SendChess(0, new ChessNote { kind = ChessNote.SeekOff, a = Me }, true);
            if (say) PracticeYardHud.Current?.Notice(Loc.T("상대 찾기를 취소했습니다"), 2.5f);
        }

        /// <summary>This player is at the board in a game (the eagles leave it alone, R897); not while it only waits for one or watches.</summary>
        public bool AtPlay { get; private set; }

        /// <summary>The waiting called off (the grab key while waiting; the check calls it too).</summary>
        public void CancelSeeking() => StopSeeking(true);

        /// <summary>The check: wait for somebody to play, as "with another player" does.</summary>
        public void SeekForTest() => StartSeeking(PracticeYardHud.Current);

        void Join(PracticeYardHud hud, ulong whom)
        {
            joining = whom;
            joinAskedAt = Time.time;
            Net?.SendChess(whom, new ChessNote { kind = ChessNote.Join, a = Me, b = whom }, true);
            hud?.Notice(Loc.F("{0} 님에게 대국을 신청했습니다", NameOf(whom)), 2.5f);
        }

        // On the board with somebody waiting for a game: asked whether to play that one.
        void AskJoin(PracticeYardHud hud)
        {
            ulong whom = seeker;
            asking = true;
            hud.Ask(Loc.F("{0} 님이 대국 상대를 찾고 있습니다. 함께 두시겠습니까?", NameOf(whom)), new[] { Loc.T("대국하기"), Loc.T("아니요") }, answer =>
            {
                asking = false;
                if (answer != 0) { declinedSeeker = whom; declined = true; return; }
                if (seeker != whom || Net == null || !Net.Here(whom)) { hud.Notice(Loc.T("상대가 대국 신청을 거두었습니다"), 2.5f); return; }
                Join(hud, whom);
            });
        }

        // ------------------------------------------------------------------ every frame (from Offer)

        void DuelTick(PracticeYardHud hud, bool near)
        {
            var net = Net;
            if (net != null && !hooked) { hooked = true; net.ChessHeard = HearChess; }
            float now = Time.time;
            if (seeking)
            {
                seekAwayFor = near ? 0f : seekAwayFor + Time.deltaTime;
                if (seekAwayFor > SeekAway) StopSeeking(true);
                else if (net != null && net.Online && now - seekSentAt >= SeekEvery)
                {
                    seekSentAt = now;
                    net.SendChess(0, new ChessNote { kind = ChessNote.Seek, a = Me }, false);
                }
            }
            // Somebody else's waiting is forgotten when it is no longer heard.
            if (seeker != 0 && (now - seekHeardAt > SeekLasts || net == null || !net.Here(seeker))) seeker = toldSeeker = declinedSeeker = 0;
            if (joining != 0 && now - joinAskedAt > JoinWait)
            {
                joining = 0;
                hud?.Notice(Loc.T("대국에 참여하지 못했습니다. 잠시 후 다시 시도해 주세요"), 3f);
            }
            if (InDuel)
            {
                bool white = duelWhite == Me;
                if (duelEnd == 0 && ended == ChessPosition.End.None)
                {
                    if (net == null || !net.Here(Opponent)) EndLeft(Loc.T("상대가 연습장을 떠나 대국이 종료되었습니다"));
                    else if (!white && now - boardHeardAt > BoardLasts) EndLeft(Loc.T("상대와의 연결이 끊어져 대국이 종료되었습니다"));
                }
                // Not in the last moments of a finished game: a late one would set the others' boards out again.
                if (white && now - boardSentAt >= BoardEvery && (overAt < 0f || overAt - now > 3f)) SendBoard(false);
            }
            else if (Watching && (now - boardHeardAt > BoardLasts || net == null || !net.Here(duelWhite))) SetOut();   // over, or gone
        }

        // The other player is gone: the game is over without a result, and the board waits again in a moment.
        void EndLeft(string say)
        {
            if (duelEnd != 0) return;
            duelEnd = LeftGame;
            overAt = Time.time + AgainAfter;
            if (selected >= 0) Deselect();
            DropHeld(false);
            PracticeYardHud.Current?.Notice(say, 4f);
            if (duelWhite == Me) SendBoard(true);
        }

        // This player leaves its game (away from the board too long).
        void LeaveDuel()
        {
            if (!InDuel) return;
            Net?.SendChess(0, new ChessNote { kind = ChessNote.Leave, a = Me }, true);
            SetOut();
            PracticeYardHud.Current?.Notice(Loc.T("체스판을 오래 비워 대국이 종료되었습니다"), 3.5f);
        }

        void BeginDuel(ulong white, ulong black)
        {
            NewGame(level);
            duelWhite = white;
            duelBlack = black;
            boardHeardAt = Time.time;
            boardSentAt = -100f;
            toldAt = -100f;
        }

        // ------------------------------------------------------------------ the words that arrive

        void HearChess(ulong from, ChessNote n)
        {
            var hud = PracticeYardHud.Current;
            ulong me = Me;
            if (from == 0 || from == me || position == null) return;
            float now = Time.time;
            switch (n.kind)
            {
                case ChessNote.Seek:
                    if (n.a != from) return;
                    seeker = from;
                    seekHeardAt = now;
                    if (toldSeeker != from && !playing && !seeking && joining == 0)
                    {
                        toldSeeker = from;
                        hud?.Notice(Loc.F("{0} 님이 체스 대국 상대를 찾고 있습니다", NameOf(from)), 4f);
                    }
                    // Two waiting at once: the one with the smaller number waits on, the other plays it.
                    if (seeking && me > from) { seeking = false; Join(hud, from); }
                    break;
                case ChessNote.SeekOff:
                    if (n.a == from && seeker == from) seeker = toldSeeker = declinedSeeker = 0;
                    break;
                case ChessNote.Join:
                    // (Somebody else got there first: the Board the late one hears says so, and its asking runs out.)
                    if (n.a != from || n.b != me || !seeking) return;
                    BeginDuel(me, from);
                    SendBoard(true);
                    hud?.Notice(Loc.F("{0} 님과 대국을 시작합니다. 당신은 백입니다", NameOf(from)), 4f);
                    break;
                case ChessNote.Board:
                    if (n.a == from) HearBoard(from, n, hud);
                    break;
                case ChessNote.Move:
                    HearMove(from, n);
                    break;
                case ChessNote.Hold:
                    if (n.a == from) HearHold(from, n);
                    break;
                case ChessNote.Leave:
                    if (n.a != from) return;
                    if (InDuel && from == Opponent && duelEnd == 0 && ended == ChessPosition.End.None) EndLeft(Loc.T("상대가 대국을 떠났습니다"));
                    else if (Watching && (from == duelWhite || from == duelBlack)) SetOut();
                    break;
            }
        }

        void HearBoard(ulong from, ChessNote n, PracticeYardHud hud)
        {
            ulong me = Me;
            if (n.b == 0 || n.a == n.b || n.a == me) return;
            if (playing && !InDuel) return;                              // a game of this player's own against the computer
            if (InDuel && (from != duelWhite || duelWhite == me)) return; // not this game's White
            if (!InDuel)
            {
                if (n.b == me)
                {
                    // The game this player asked for.
                    if (joining != n.a) return;
                    if (asking) { asking = false; hud?.CloseAsk(); }
                    BeginDuel(n.a, me);
                    hud?.Notice(Loc.F("{0} 님과 대국을 시작합니다. 당신은 흑입니다", NameOf(n.a)), 4f);
                }
                else if (duelWhite != n.a || duelBlack != n.b)
                {
                    // Two others' game: watched here.
                    if (seeking) { seeking = false; hud?.Notice(Loc.T("다른 대국이 시작되어 상대 찾기를 멈췄습니다"), 3f); }
                    if (asking) { asking = false; hud?.CloseAsk(); }
                    NewGame(level);
                    playing = false;
                    duelWhite = n.a;
                    duelBlack = n.b;
                }
            }
            boardHeardAt = Time.time;
            if (slideSince >= 0f) return;   // a move is on its way across the board: the next Board settles it
            if (n.fen != Fen(position) || n.ply != position.Ply)
            {
                bool next = n.ply == position.Ply + 1 && n.move != 0 && Legal(n.move);
                // This player's own move shown ahead of White's word on it: waited for a moment.
                bool ahead = InDuel && n.ply < position.Ply && Time.time - movedAt < AheadFor;
                if (next) Slide(n.move, true);
                else if (!ahead)
                {
                    var set = ChessPosition.FromFen(n.fen);
                    if (set == null || n.ply > ChessPosition.MostPly) return;   // R1183
                    set.Ply = n.ply;
                    position = set;
                    selected = -1;
                    targets.Clear();
                    lastMove = n.move;
                    lastFrom = n.move != 0 ? ChessPosition.From(n.move) : -1;
                    lastTo = n.move != 0 ? ChessPosition.To(n.move) : -1;
                    FxPutBack();
                    Sync();
                    ended = position.Over();
                    if (ended != ChessPosition.End.None && overAt < 0f) overAt = Time.time + AgainAfter;
                }
            }
            if (n.end >= LeftGame && InDuel && duelEnd == 0 && ended == ChessPosition.End.None) EndLeft(Loc.T("상대가 대국을 떠났습니다"));
        }

        // White's PC: Black's move. Played if it is the next move and a legal one; else Black is told where the game is.
        void HearMove(ulong from, ChessNote n)
        {
            if (!InDuel || duelWhite != Me || from != duelBlack || duelEnd != 0 || ended != ChessPosition.End.None) return;
            if (slideSince >= 0f) return;
            if (!position.White && n.ply == position.Ply + 1 && Legal(n.move)) Slide(n.move, true);
            else SendBoardTo(from);
        }

        bool Legal(int move)
        {
            foreach (int legal in position.LegalMoves()) if (legal == move) return true;
            return false;
        }

        // A move heard, drawn across the board before it is made (Step makes it at the end of the slide).
        void Slide(int move, bool remote)
        {
            if (selected >= 0) Deselect();
            if (heldThere >= 0 && heldThere != ChessPosition.From(move)) DropHeld(false);
            sliding = move;
            remoteMove = remote;
            int from = ChessPosition.From(move);
            pieces.TryGetValue(from, out slider);
            slideFrom = SquareCentre(from);
            // R968: the piece the other player holds up comes down from where it floats.
            if (heldThere == from && slider != null) { slideFrom = slider.position; slider.rotation = Facing(from); }
            heldThere = -1;
            holder = 0;
            slideTo = SquareCentre(ChessPosition.To(move));
            slideSince = Time.time;
        }

        // After a move in a two-player game (Apply): White tells everybody; Black tells White its own move.
        void DuelMoved(int move)
        {
            bool remote = remoteMove;
            remoteMove = false;
            if (!InDuel) return;
            if (duelWhite == Me) { SendBoard(true); return; }
            if (remote) return;
            movedAt = Time.time;
            Net?.SendChess(duelWhite, new ChessNote { kind = ChessNote.Move, a = Me, ply = (ushort)position.Ply, move = move }, true);
        }

        ChessNote BoardNote() => new ChessNote
        {
            kind = ChessNote.Board, a = duelWhite, b = duelBlack, ply = (ushort)position.Ply,
            move = lastFrom >= 0 ? lastMove : 0, end = (byte)(duelEnd != 0 ? duelEnd : (int)ended), fen = Fen(position),
        };

        void SendBoard(bool reliable)
        {
            if (duelWhite != Me || duelBlack == 0) return;
            boardSentAt = Time.time;
            Net?.SendChess(0, BoardNote(), reliable);
        }

        void SendBoardTo(ulong whom)
        {
            if (duelWhite != Me || duelBlack == 0) return;
            Net?.SendChess(whom, BoardNote(), true);
        }

        /// <summary>The position as a FEN (what FromFen reads back; the move number is not kept in it).</summary>
        public static string Fen(ChessPosition p)
        {
            if (p == null) return "";
            var s = new StringBuilder(80);
            for (int rank = 7; rank >= 0; rank--)
            {
                int empty = 0;
                for (int file = 0; file < 8; file++)
                {
                    int piece = p.Sq[rank * 8 + file];
                    if (piece == 0) { empty++; continue; }
                    if (empty > 0) { s.Append(empty); empty = 0; }
                    char c = "pnbrqk"[System.Math.Abs(piece) - 1];
                    s.Append(piece > 0 ? char.ToUpperInvariant(c) : c);
                }
                if (empty > 0) s.Append(empty);
                if (rank > 0) s.Append('/');
            }
            s.Append(p.White ? " w " : " b ");
            if (p.Castle == 0) s.Append('-');
            else
            {
                if ((p.Castle & 1) != 0) s.Append('K');
                if ((p.Castle & 2) != 0) s.Append('Q');
                if ((p.Castle & 4) != 0) s.Append('k');
                if ((p.Castle & 8) != 0) s.Append('q');
            }
            s.Append(' ');
            if (p.Ep >= 0) s.Append(ChessPosition.Name1(p.Ep)); else s.Append('-');
            s.Append(' ').Append(p.HalfMove).Append(" 1");
            return s.ToString();
        }

        // ------------------------------------------------------------------ what the card says

        string Title()
        {
            if (seeking) return Loc.T("체스 상대 찾는 중");
            if (Watching) return Loc.T("체스 관전 중");
            if (InDuel) return Loc.F("{0} 님과 체스 대국", NameOf(Opponent));
            return Loc.F("체스 난이도 {0}", LevelName(level));
        }

        // ------------------------------------------------------------------ for the automatic check

        public ulong DuelWhite => duelWhite;
        public ulong DuelBlack => duelBlack;
        public ulong SeekerHeard => seeker;
        public bool DuelOver => duelEnd != 0;
    }
}
