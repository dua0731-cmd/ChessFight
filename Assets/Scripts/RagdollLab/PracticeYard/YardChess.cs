using System.Collections.Generic;
using System.Threading.Tasks;
using ChessFight.Game;
using ChessFight.Network;
using UnityEngine;
using L = ChessFight.RagdollLab.PracticeYardLayout;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// The practice yard's big chess board (R887, user 11-28: "체스는 실제 체스 게임 규칙을 넣고 난이도를 상 중 하로 …
    /// 하는 초보, 중은 어느 정도 하는 사람, 상은 겁나 잘하는 사람"; it replaces R886's mate-in-one problems): a whole game
    /// of chess against the computer, on an 8 x 8 board on the yard's floor (a square L.ChessSquare wide). The player is
    /// White and moves by walking: on a white piece's square the grab key picks it up (it floats over the pawn, the
    /// squares it may go to light up), on one of those squares the key again sets it down. Then Black answers
    /// (ChessEngine, on another thread; its piece slides across). All of the rules (ChessPosition): castling - the
    /// king is set down two squares aside and the rook comes over; en passant; a pawn on the last rank becomes a queen;
    /// check (the king's square turns red), checkmate, stalemate and the draws.
    /// Stepping onto the board asks "체스를 시작하시겠습니까?" (R892); yes, and the level is asked - easy, medium,
    /// hard - and the game begins. A game over puts the board away after a moment (it asks again). What is going on is
    /// on the card at the bottom of the screen while the pawn is at the board.
    /// The pieces are the giant chess course's models and the board is the yard's own (YardModels, R893), with no
    /// colliders (a pawn walks through them); plain shapes stand in if a model is missing.
    /// </summary>
    public sealed partial class YardChess : MonoBehaviour
    {
        PracticeYardCourse course;
        readonly Renderer[] tiles = new Renderer[64];
        readonly Dictionary<int, Transform> pieces = new Dictionary<int, Transform>();
        readonly List<Material> made = new List<Material>();
        readonly Dictionary<int, int> targets = new Dictionary<int, int>();   // a square the picked-up piece may go to -> the move
        Material light, dark, glow, white, black;
        Transform pieceRoot;
        ChessPosition position;
        ChessEngine engine;
        Task<int> thinking;
        readonly System.Random random = new System.Random();
        int level = ChessEngine.Medium, selected = -1, lastFrom = -1, lastTo = -1, sliding;
        float thinkSince, slideSince = -1f, overAt = -1f, toldAt = -100f, awayFor;
        bool grabWas, shown, playing, asking, declined;
        ChessPosition.End ended;
        Transform slider;
        Vector3 slideFrom, slideTo;

        const float MinThink = 0.7f, SlideTime = 0.4f, AgainAfter = 6f;

        public ChessPosition Position => position;
        public int Level => level;
        public bool Thinking => thinking != null || slideSince >= 0f;
        /// <summary>A game is being played (the player said yes and chose a level).</summary>
        public bool Playing => playing;
        /// <summary>The board is asking whether to start, or which level (for the check).</summary>
        public bool Asking => asking;
        public ChessPosition.End Ended => ended;
        public int Selected => selected;
        /// <summary>Games ended, and how (for the check): won, lost, drawn by the player.</summary>
        public int Won { get; private set; }
        public int Lost { get; private set; }
        public int Drawn { get; private set; }

        public void Setup(PracticeYardCourse owner)
        {
            course = owner;
            engine = new ChessEngine();
            light = Made(new Color(.93f, .88f, .78f), .55f);
            dark = Made(new Color(.38f, .24f, .17f), .55f);
            glow = Made(new Color(1f, .8f, .2f), .6f);
            LitMaterials.SetEmission(glow, new Color(.75f, .5f, .05f));
            white = Made(new Color(.96f, .93f, .86f), .7f);
            black = Made(new Color(.13f, .12f, .15f), .7f);
            // R893: the Blender board (YardChessFrame round it, a YardChessSquare per square, in the Royal Library's
            // cream stone and walnut, as the giant chess course's board); plain shapes if the models are missing.
            stone = YardModels.Library("stone") ?? light;
            walnut = YardModels.Library("walnut") ?? dark;
            if (YardModels.Make(YardModels.Props + "YardChessFrame", transform, L.ChessCentre, 0f, 1f) == null)
            {
                var rim = Shape(transform, PrimitiveType.Cube, L.ChessCentre + Vector3.up * 0.006f,
                                new Vector3(L.ChessSquare * 8f + 0.5f, 0.012f, L.ChessSquare * 8f + 0.5f), dark);
                rim.name = "Rim";
            }
            for (int i = 0; i < 64; i++)
            {
                int square = i;
                var model = YardModels.Make(YardModels.Props + "YardChessSquare", transform, SquareCentre(i), 0f, 1f, (r, key) => TileLook(square));
                if (model != null)
                {
                    model.name = "Square " + ChessPosition.Name1(i);
                    tiles[i] = model.GetComponentInChildren<Renderer>();
                    continue;
                }
                var tile = Shape(transform, PrimitiveType.Cube, SquareCentre(i) + Vector3.up * 0.014f,
                                 new Vector3(L.ChessSquare, 0.012f, L.ChessSquare), TileLook(i));
                tile.name = "Square " + ChessPosition.Name1(i);
                tiles[i] = tile.GetComponent<Renderer>();
            }
            pieceRoot = new GameObject("Pieces").transform;
            pieceRoot.SetParent(transform, false);
            SetUpFx();
            SetOut();
        }

        void OnDestroy()
        {
            if (engine != null) engine.Stop = true;
            TearDownFx();
            foreach (var m in made) if (m != null) Destroy(m);
        }

        Material Made(Color color, float smooth)
        {
            var m = LitMaterials.NewLit(color, smooth);
            made.Add(m);
            return m;
        }

        Material stone, walnut;   // the squares' own looks (the library's, or light / dark)
        Material TileLook(int square) => (square % 8 + square / 8) % 2 == 0 ? walnut ?? dark : stone ?? light;   // a1 is dark

        /// <summary>The middle of a square on the floor (a1 in the south-west corner, White at the south).</summary>
        public static Vector3 SquareCentre(int square) =>
            L.ChessCentre + new Vector3((square % 8 - 3.5f) * L.ChessSquare, 0f, (square / 8 - 3.5f) * L.ChessSquare);

        /// <summary>The square under a point, or -1 off the board.</summary>
        public static int SquareAt(Vector3 point)
        {
            float f = (point.x - L.ChessCentre.x) / L.ChessSquare + 4f, r = (point.z - L.ChessCentre.z) / L.ChessSquare + 4f;
            if (f < 0f || f >= 8f || r < 0f || r >= 8f) return -1;
            return Mathf.FloorToInt(r) * 8 + Mathf.FloorToInt(f);
        }

        // How the piece on a square stands (Piece: White faces north, Black south); a piece carried turns and is set back so.
        Quaternion Facing(int square) => position != null && position.Sq[square] < 0 ? Quaternion.Euler(0f, 180f, 0f) : Quaternion.identity;

        static string LevelName(int level) => level <= ChessEngine.Easy ? Loc.T("하") : level == ChessEngine.Medium ? Loc.T("중") : Loc.T("상");

        // The pieces set out and nobody playing: the board as it waits to be asked about.
        void SetOut()
        {
            NewGame(level);
            playing = false;
        }

        /// <summary>A new game at this level (0 easy, 1 medium, 2 hard); the player is White.</summary>
        public void NewGame(int atLevel)
        {
            ClearDuel();   // R896: whatever two-player game was on the board is no longer (YardChess.Duel.cs)
            lastMove = 0;
            playing = true;
            awayFor = 0f;
            // A move still being thought of is dropped: that mind is told to stop and left to it (it is not used
            // again - another thread is still in it), and a new one made.
            if (thinking != null && !thinking.IsCompleted) { engine.Stop = true; engine = new ChessEngine(); }
            thinking = null;
            slideSince = overAt = -1f;
            level = Mathf.Clamp(atLevel, ChessEngine.Easy, ChessEngine.Hard);
            position = ChessPosition.FromFen(ChessPosition.StartFen);
            ended = ChessPosition.End.None;
            selected = lastFrom = lastTo = -1;
            targets.Clear();
            Sync();
        }

        /// <summary>The check: any position, to play on from.</summary>
        public void SetForTest(string fen)
        {
            NewGame(level);
            position = ChessPosition.FromFen(fen);
            Sync();
        }

        // Every piece made anew from the position, and the squares' colours.
        void Sync()
        {
            foreach (var p in pieces.Values) if (p != null) Destroy(p.gameObject);
            pieces.Clear();
            heldThere = -1;   // R968: a piece another player held up is made anew on its square
            holder = 0;
            if (position == null) return;
            for (int i = 0; i < 64; i++)
                if (position.Sq[i] != 0) pieces[i] = Piece(position.Sq[i], SquareCentre(i));
            Paint();
        }

        // R894: the squares keep their own look; the picked square, where it may go, the last move and a check are
        // the glowing marks over them (YardChess.Fx).
        void Paint()
        {
            for (int i = 0; i < 64; i++) tiles[i].sharedMaterial = TileLook(i);
            ShowMarks();
        }

        void Deselect()
        {
            if (selected >= 0 && pieces.TryGetValue(selected, out var p) && p != null)
            {
                p.position = SquareCentre(selected);
                p.rotation = Facing(selected);
                bounces.Add(new Bounce { t = p, since = Time.time });
                Cue(PieceKnock, .5f, 1f);   // R899: set back down where it was
            }
            if (selected >= 0) SendHold(-1);   // R968: the others see it put back
            selected = -1;
            targets.Clear();
            FxPutBack();
            Paint();
        }

        void Update()
        {
            if (position == null) return;
            float now = Time.time;
            var hud = PracticeYardHud.Current;
            var pawn = course != null && course.Ridden == null ? course.Pawn : null;
            Vector3 at = pawn != null && pawn.Hips != null ? pawn.Hips.position : Vector3.one * 1e5f;
            bool low = at.y < L.ChessCentre.y + 2.5f;
            int square = low ? SquareAt(at) : -1;
            bool near = low && Mathf.Abs(at.x - L.ChessCentre.x) < L.ChessSquare * 4f + 3.2f && Mathf.Abs(at.z - L.ChessCentre.z) < L.ChessSquare * 4f + 2f;

            Step(now);
            TickFx(now, Time.deltaTime);
            Offer(hud, square >= 0, near);

            // The card at the bottom while the pawn is at the board and a game is on (R896: or this player waits for
            // somebody to play, or two others play here).
            if (near && (playing || seeking || Watching))
            {
                shown = true;
                hud?.Coach(Title(), Words(), thinking != null ? Mathf.Clamp01((now - thinkSince) / ThinkTime()) : 0f);
                if (playing && now - toldAt > 60f && square >= 0)
                {
                    toldAt = now;
                    string key = "[" + GameSettings.KeyCap(GameKey.Grab) + "]";
                    hud?.Notice(PlaysWhite ? Loc.F("백 기물 위에서 {0} 키로 집고, 옮길 칸에서 한 번 더 누르세요", key)
                                           : Loc.F("흑 기물 위에서 {0} 키로 집고, 옮길 칸에서 한 번 더 누르세요", key), 5f);
                }
            }
            else if (shown) { shown = false; hud?.Coach(null, null, 0f); if (selected >= 0) Deselect(); }

            if (selected >= 0 && pieces.TryGetValue(selected, out var carried) && carried != null && pawn != null)
            {
                // The piece picked up floats over the pawn; off the board it goes back.
                if (square < 0) Deselect();
                else FxCarry(carried, at, now);
            }
            CarryHeld(now);   // R968: the other player's piece, over its pawn
            bool free = Application.isFocused && !GameMenu.IsOpen && !ChatBox.KeysHeld && !SettingsWindow.IsOpen && !NameScreen.Showing;
            bool grab = free && GameSettings.Held(GameKey.Grab);
            bool pressed = grab && !grabWas;
            grabWas = grab;
            // R897 (user 11-28: "상대가 안 올 수도 있으니 취소도 넣어주고"): waiting for somebody to play, the grab key calls it off.
            if (pressed && seeking) { CancelSeeking(); declined = true; }
            else if (pressed && square >= 0) Press(square);
            // R897: at the board in a game the eagles do not take this player (PracticeYardCourse
            // puts it on the seat; YardEagle.Talons reads it).
            AtPlay = near && playing;   // only somebody playing: one waiting for a game, or watching one, can be taken (user 11-28)
        }

        // R892 (user 11-28: "체스 판 안에 가면 그때 체스를 시작하시겠습니까? … 네를 누르면 그때 난이도를 선택할 수 있는
        // UI"): nothing happens on the board until it is stepped onto - then the question, and on yes the three levels.
        // No: not asked again until the pawn has left the board and come back. A game left alone for AwayReset is put
        // away (the board waits to be asked about again).
        const float AwayReset = 30f;

        // R896 (user 11-28: "예를 누르면 혼자 하기랑 다른 플레이어랑 하기를 나눠서 선택 … 혼자 하기는 누르면 기존 난이도
        // 상 중 하 다른 플레이어랑 하기를 누르면 2명이서 플레이"): yes -> how to play -> alone: the three levels; with
        // another player: YardChess.Duel.cs (waiting for one, or - when somebody already waits - asked to play that one).
        void Offer(PracticeYardHud hud, bool onBoard, bool near)
        {
            DuelTick(hud, near);
            if (playing)
            {
                awayFor = near ? 0f : awayFor + Time.deltaTime;
                if (awayFor > AwayReset && thinking == null && slideSince < 0f)
                {
                    if (InDuel) LeaveDuel(); else SetOut();
                }
                return;
            }
            if (!onBoard)
            {
                declined = false;
                if (asking) { asking = false; hud?.CloseAsk(); }
                return;
            }
            // Not while two others play here, nor while this player waits for one or has asked one.
            if (asking || hud == null || Watching || seeking || joining != 0) return;
            if (seeker != 0 && seeker != declinedSeeker) { AskJoin(hud); return; }
            if (declined) return;
            asking = true;
            hud.Ask(Loc.T("체스를 시작하시겠습니까?"), new[] { Loc.T("네"), Loc.T("아니요") }, answer =>
            {
                if (answer != 0) { asking = false; declined = true; return; }
                hud.Ask(Loc.T("대국 방식을 선택하세요"), new[] { Loc.T("혼자 하기"), Loc.T("다른 플레이어와 하기") }, how =>
                {
                    if (how != 0) { asking = false; StartSeeking(hud); return; }
                    hud.Ask(Loc.T("난이도를 선택하세요"), new[] { Loc.T("하"), Loc.T("중"), Loc.T("상") }, chosen =>
                    {
                        asking = false;
                        NewGame(chosen);
                        hud.Notice(Loc.F("난이도 {0} · 백으로 시작합니다", LevelName(chosen)), 2.5f);
                    });
                });
            });
        }

        float ThinkTime() => level >= ChessEngine.Hard ? (float)ChessEngine.HardSeconds : MinThink;

        string Words()
        {
            if (seeking) return Loc.F("함께 둘 플레이어를 기다리고 있습니다 · {0} 키로 취소", "[" + GameSettings.KeyCap(GameKey.Grab) + "]");
            if (Watching) return Loc.F("{0} 님(백)과 {1} 님(흑)의 대국", NameOf(duelWhite), NameOf(duelBlack));
            if (duelEnd != 0) return Loc.T("상대가 대국을 떠났습니다");
            switch (ended)
            {
                // The side to move is the one mated.
                case ChessPosition.End.Checkmate: return position.White == PlaysWhite ? Loc.T("체크메이트… 졌습니다") : Loc.T("체크메이트! 이겼습니다");
                case ChessPosition.End.Stalemate: return Loc.T("스테일메이트 · 무승부입니다");
                case ChessPosition.End.FiftyMoves: return Loc.T("50수 규칙 · 무승부입니다");
                case ChessPosition.End.Repetition: return Loc.T("같은 자리 세 번 · 무승부입니다");
                case ChessPosition.End.Material: return Loc.T("기물 부족 · 무승부입니다");
            }
            if (InDuel)
            {
                if (position.White != PlaysWhite || slideSince >= 0f) return Loc.F("{0} 님의 차례입니다", NameOf(Opponent));
                return position.InCheck ? Loc.T("체크! 당신 차례입니다") : PlaysWhite ? Loc.T("당신 차례입니다 (백)") : Loc.T("당신 차례입니다 (흑)");
            }
            if (thinking != null || slideSince >= 0f) return Loc.T("상대가 생각하는 중입니다");
            return position.InCheck ? Loc.T("체크! 당신 차례입니다") : Loc.T("당신 차례입니다 (백)");
        }

        // The game's own clockwork: Black's move thought of, slid across and made; a finished game begun again.
        void Step(float now)
        {
            if (overAt >= 0f)
            {
                if (now >= overAt) SetOut();   // the board waits to be asked about again
                return;
            }
            if (slideSince >= 0f)
            {
                float t = Mathf.Clamp01((now - slideSince) / SlideTime);
                if (slider != null)
                {
                    slider.position = Vector3.Lerp(slideFrom, slideTo, Mathf.SmoothStep(0f, 1f, t)) + Vector3.up * (0.35f * Mathf.Sin(t * Mathf.PI));
                    FxTrail(slider.position);
                }
                if (t < 1f) return;
                slideSince = -1f;
                Apply(sliding);
                return;
            }
            if (thinking == null) return;
            if (!thinking.IsCompleted || now - thinkSince < MinThink) return;
            int move = thinking.Status == TaskStatus.RanToCompletion ? thinking.Result : 0;
            thinking = null;
            if (move == 0 || position.White) return;   // dropped (a new game) or nothing to play
            sliding = move;
            int from = ChessPosition.From(move);
            pieces.TryGetValue(from, out slider);
            slideFrom = SquareCentre(from);
            slideTo = SquareCentre(ChessPosition.To(move));
            slideSince = now;
        }

        // A move made on the board; the game's end looked for; Black set thinking after White's.
        void Apply(int move)
        {
            // R894: the piece taken (on the square moved to, or beside it en passant) is kept out of Sync's sweep: it
            // is knocked off the board instead (YardChess.Fx).
            int from = ChessPosition.From(move), to = ChessPosition.To(move), takenAt = -1;
            if (position.Sq[to] != 0) takenAt = to;
            else if (System.Math.Abs(position.Sq[from]) == ChessPosition.Pawn && from % 8 != to % 8) takenAt = position.Sq[from] > 0 ? to - 8 : to + 8;
            Transform taken = null;
            if (takenAt >= 0 && pieces.TryGetValue(takenAt, out taken)) pieces.Remove(takenAt);
            position.Make(move);
            lastMove = move;
            lastFrom = from;
            lastTo = to;
            selected = -1;
            targets.Clear();
            Sync();
            FxMoved(to, taken, takenAt >= 0 ? SquareCentre(takenAt) : Vector3.zero, ChessPosition.Promotion(move) != 0);
            ended = position.Over();
            if (ended != ChessPosition.End.None)
            {
                FxEnded(ended);
                overAt = Time.time + AgainAfter;
                if (Watching) { }   // two others' game: nobody here won or lost
                else if (ended != ChessPosition.End.Checkmate) Drawn++;
                else if (position.White == PlaysWhite) Lost++;
                else Won++;
                // The mated king lies down.
                if (ended == ChessPosition.End.Checkmate && pieces.TryGetValue(position.KingSquare(position.White), out var king) && king != null)
                    king.rotation = Quaternion.Euler(0f, 0f, 88f);
                if (!Watching) PracticeYardHud.Current?.Notice(Words(), 4f);
                DuelMoved(move);
                return;
            }
            // R896: between two players nobody thinks here - the move goes to the other PC (YardChess.Duel.cs).
            if (InDuel || Watching) { DuelMoved(move); return; }
            if (position.White) return;
            // Black's turn: thought of off the main thread (the hard level takes its two seconds).
            var copy = position.Clone();
            int at = level;
            var mind = engine;
            mind.Stop = false;
            thinkSince = Time.time;
            var dice = new System.Random(random.Next());   // its own: System.Random is not safe from two threads (a dropped think may still run)
            thinking = Task.Run(() => mind.Think(copy, at, dice));
        }

        /// <summary>The grab key on a square (the check presses it too): pick up, set down, or put back.</summary>
        public void Press(int square)
        {
            if (position == null || !playing || square < 0 || square > 63 || ended != ChessPosition.End.None || duelEnd != 0) return;
            var hud = PracticeYardHud.Current;
            // Against the computer the player is White; between two players, the colour it was given.
            bool asWhite = PlaysWhite;
            if (position.White != asWhite || thinking != null || slideSince >= 0f)
            {
                hud?.Notice(Loc.T("상대가 둘 차례입니다. 잠시 기다려 주세요"), 1.8f);
                return;
            }
            if (selected < 0)
            {
                int piece = position.Sq[square];
                if (piece == 0) return;
                if (piece > 0 != asWhite)
                {
                    hud?.Notice(asWhite ? Loc.T("흑 기물은 움직일 수 없어요. 백 기물을 집으세요") : Loc.T("백 기물은 움직일 수 없어요. 흑 기물을 집으세요"), 2f);
                    return;
                }
                selected = square;
                targets.Clear();
                foreach (int move in position.LegalMoves())
                {
                    if (ChessPosition.From(move) != square) continue;
                    int to = ChessPosition.To(move), promotion = ChessPosition.Promotion(move);
                    // A pawn on the last rank: a queen (the other promotions are legal but not offered here).
                    if (promotion != 0 && promotion != ChessPosition.Queen) continue;
                    targets[to] = move;
                }
                Paint();
                FxPicked(square);
                SendHold(square);   // R968: the others see it picked up and carried
                hud?.Notice(targets.Count > 0 ? Loc.T("빛나는 칸으로 가서 내려놓으세요") : Loc.T("이 기물은 지금 갈 곳이 없어요"), 2f);
                return;
            }
            if (square == selected) { Deselect(); return; }
            if (!targets.TryGetValue(square, out int chosen))
            {
                hud?.Notice(Loc.T("그 칸으로는 갈 수 없어요"), 2f);
                Deselect();
                return;
            }
            Apply(chosen);
        }

        // ------------------------------------------------------------------ the pieces

        static readonly string[] PieceModels = { "RlChessPawn", "RlChessKnight", "RlChessBishop", "RlChessRook", "RlChessQueen", "RlChessKing" };
        // QA 18: the yard's pieces this many times as tall as the giant course's shape (same width).
        const float PieceStretch = 1.4f;
        const float SquareTop = 0.03f;   // YardChessSquare's top over the floor: the pieces stand on it

        // R893 (user 11-28: "연습장 씬 기물 거인 체스 코스에 있는 기물로 해서 바꿔주고"): the giant chess course's
        // pieces (GiantChessCourse.BuildPiece) - ivory and ebony with brass bands, the black king's cross in brass -
        // scaled from their 10 m square to the yard's. They face the other side (White north, Black south).
        Transform Piece(int piece, Vector3 at)
        {
            bool isWhite = piece > 0;
            int kind = isWhite ? piece : -piece;
            var root = new GameObject((isWhite ? "White " : "Black ") + "PNBRQK"[kind - 1]).transform;
            root.SetParent(pieceRoot, false);
            root.position = at;
            root.rotation = Quaternion.Euler(0f, isWhite ? 0f : 180f, 0f);
            var body = isWhite ? YardModels.Library("ivory") ?? white : YardModels.Library("ebony") ?? black;
            var brass = YardModels.Library("brass") ?? glow;
            // A model's front is its pivot's forward after Make's half turn: yaw -180 puts White's to the north.
            var model = YardModels.Make(YardModels.Pieces + PieceModels[kind - 1], root, at + Vector3.up * SquareTop,
                                        isWhite ? -180f : 0f, L.ChessSquare / 10f,
                                        (r, key) => key == "ivory" ? (r == "Cross" && !isWhite ? brass : body) : null);
            // QA 18 (2026-12-09: "광장에서 즐길 수 있는 체스 게임의 말들의 비율이 이상함. 납작한 느낌임"): the giant course's
            // squat pieces stood up - PieceStretch times taller at the same width.
            if (model != null) model.localScale = Vector3.Scale(model.localScale, new Vector3(1f, PieceStretch, 1f));
            if (model == null) PlainPiece(root, kind, isWhite);
            return root;
        }

        // The pieces from plain shapes (R887), if the models are missing.
        void PlainPiece(Transform root, int kind, bool isWhite)
        {
            var look = isWhite ? white : black;
            float s = L.ChessSquare;
            void Add(PrimitiveType shape, Vector3 local, Vector3 size, Vector3? turn = null)
            {
                var part = Shape(root, shape, Vector3.zero, size * s, look);
                part.localPosition = local * s;
                if (turn.HasValue) part.localRotation = Quaternion.Euler(turn.Value);
            }
            Add(PrimitiveType.Cylinder, new Vector3(0f, .05f, 0f), new Vector3(.62f, .05f, .62f));   // the foot
            switch (kind)
            {
                case ChessPosition.Pawn:
                    Add(PrimitiveType.Cylinder, new Vector3(0f, .27f, 0f), new Vector3(.3f, .17f, .3f));
                    Add(PrimitiveType.Sphere, new Vector3(0f, .56f, 0f), new Vector3(.34f, .34f, .34f));
                    break;
                case ChessPosition.Rook:
                    Add(PrimitiveType.Cylinder, new Vector3(0f, .4f, 0f), new Vector3(.42f, .3f, .42f));
                    Add(PrimitiveType.Cylinder, new Vector3(0f, .76f, 0f), new Vector3(.54f, .07f, .54f));
                    for (int i = 0; i < 4; i++)
                        Add(PrimitiveType.Cube, Quaternion.Euler(0f, 90f * i, 0f) * new Vector3(.2f, .89f, 0f), new Vector3(.12f, .12f, .2f), new Vector3(0f, 90f * i, 0f));
                    break;
                case ChessPosition.Knight:
                    Add(PrimitiveType.Cylinder, new Vector3(0f, .32f, 0f), new Vector3(.36f, .22f, .36f));
                    Add(PrimitiveType.Cube, new Vector3(0f, .72f, .02f), new Vector3(.22f, .44f, .3f), new Vector3(-14f, 0f, 0f));   // the neck
                    Add(PrimitiveType.Cube, new Vector3(0f, .93f, .2f), new Vector3(.2f, .2f, .42f), new Vector3(24f, 0f, 0f));      // the head
                    Add(PrimitiveType.Cube, new Vector3(0f, 1.08f, .02f), new Vector3(.06f, .14f, .1f));                             // the ears
                    break;
                case ChessPosition.Bishop:
                    Add(PrimitiveType.Cylinder, new Vector3(0f, .42f, 0f), new Vector3(.3f, .32f, .3f));
                    Add(PrimitiveType.Sphere, new Vector3(0f, .9f, 0f), new Vector3(.36f, .48f, .36f));
                    Add(PrimitiveType.Sphere, new Vector3(0f, 1.2f, 0f), new Vector3(.13f, .13f, .13f));
                    break;
                case ChessPosition.Queen:
                    Add(PrimitiveType.Cylinder, new Vector3(0f, .52f, 0f), new Vector3(.34f, .42f, .34f));
                    Add(PrimitiveType.Cylinder, new Vector3(0f, 1.0f, 0f), new Vector3(.5f, .06f, .5f));
                    for (int i = 0; i < 6; i++)
                        Add(PrimitiveType.Sphere, Quaternion.Euler(0f, 60f * i, 0f) * new Vector3(.2f, 1.12f, 0f), new Vector3(.11f, .11f, .11f));
                    Add(PrimitiveType.Sphere, new Vector3(0f, 1.2f, 0f), new Vector3(.16f, .16f, .16f));
                    break;
                default:   // the king
                    Add(PrimitiveType.Cylinder, new Vector3(0f, .56f, 0f), new Vector3(.36f, .46f, .36f));
                    Add(PrimitiveType.Cylinder, new Vector3(0f, 1.08f, 0f), new Vector3(.5f, .06f, .5f));
                    Add(PrimitiveType.Cube, new Vector3(0f, 1.36f, 0f), new Vector3(.09f, .44f, .09f));
                    Add(PrimitiveType.Cube, new Vector3(0f, 1.42f, 0f), new Vector3(.3f, .09f, .09f));
                    break;
            }
        }

        static Transform Shape(Transform parent, PrimitiveType shape, Vector3 position, Vector3 size, Material look)
        {
            var go = GameObject.CreatePrimitive(shape);
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.position = position;
            go.transform.localScale = size;
            go.GetComponent<Renderer>().sharedMaterial = look;
            return go.transform;
        }
    }
}
