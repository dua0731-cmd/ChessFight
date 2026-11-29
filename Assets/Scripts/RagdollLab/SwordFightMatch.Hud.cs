using System.Collections.Generic;
using ChessFight.Game;
using ChessFight.Network;
using UnityEngine;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// The prototype match's HUD in the demo's look (R149, Docs/GameModes/SwordFight/DEMO.md), drawn with IMGUI:
    /// cream panels with a brass line; at the top the score panel (each side's pieces as round pips, dim and dropped while
    /// out; "3 : 2" and the clock "1:23 / 4:00", red for the last 30 s, a tick each of the last 10); a pill name tag over
    /// every head (the piece, the name, a gold "E" when its edge skill is ready, enemies' too); the big tilted stamp
    /// ("장외!" with who and how, "빼앗음!", "반격!", "귀환!", "역전!", "탈출!", "성벽 붕괴!", the winner) that pops in and
    /// fades; the caption panel at the bottom (here: what this player can do now); the pick cards, the 3·2·1 and the end
    /// card.
    /// </summary>
    public sealed partial class SwordFightMatch
    {
        static readonly Color Ink = SwordFightShapes.Hex("#2b1f17"), InkSoft = SwordFightShapes.Hex("#6a5443"), StampFill = SwordFightShapes.Hex("#f4e2b0"),
            StampLine = SwordFightShapes.Hex("#3a2414"), Cream = SwordFightShapes.Hex("#f3ecdd"), Gold = SwordFightShapes.Hex("#f2c14e");

        Font display;
        GUIStyle displayStyle, bodyStyle;
<<<<<<< HEAD
        Texture2D panelTex, pipW, pipB, pillW, pillB, badgeTex, dimTex, brassTex;
=======
        Texture2D panelTex, pipW, pipB, dimTex, brassTex;
>>>>>>> main
        // The pick cards in the settings window's design A look (10-30): smoked dark glass, a thin gold edge.
        static readonly Color Amber = SwordFightShapes.Hex("#f2b632"), Parch = SwordFightShapes.Hex("#efe4d2"),
            ParchBright = SwordFightShapes.Hex("#fff4dc"), Muted = SwordFightShapes.Hex("#a8957c");
        Texture2D pickPanelTex, cardTex, cardHotTex, cardOffTex, capTex, capDimTex, chipTex, chipMeTex, ringTex, railTex, fillTex;
<<<<<<< HEAD
        readonly Dictionary<int, Texture2D> icons = new Dictionary<int, Texture2D>();
        int feedSeen;
=======
        int feedSeen;
        // R736: the falls this player caused (the feed's credit) and took this match, for its record.
        int recordKnockouts, recordFalls;
        // R742: every fighter's falls caused and taken this match (by id), for the record's line-up.
        readonly Dictionary<ulong, int> recordBy = new Dictionary<ulong, int>(), recordOf = new Dictionary<ulong, int>();

        // R742: this player's F and E uses, for the record's detail.
        void OnRecordSkill(SfFxEvent e)
        {
            var log = MatchRecords.Log;
            var me = game != null ? game.Local : null;
            if (log == null || e.by == null || me == null || me.Pawn == null || e.by.Pawn != me.Pawn) return;
            if (e.kind == SfFxKind.Cast) log.SwordF++;
            else if (e.kind == SfFxKind.EdgeCast) log.SwordE++;
        }
>>>>>>> main
        AudioSource tick;
        int lastTickSecond = -1;

        // The stamp: one at a time, the newest replaces it (as the demo).
        string stampTitle, stampSub;
        float stampAt = -99f, stampLen = 1f;
        readonly List<(float at, string title, string sub, float len)> stampQueue = new List<(float, string, string, float)>();
        bool endStamped;

<<<<<<< HEAD
        static string Team(int team) => team == 0 ? "흰" : "검은";
=======
        // The team words live inside whole Loc keys ("흰 팀 승리", "{0} · 흰 팀 +1"), so each language words them its own way.
        static bool IsWhite(int team) => team == 0;
        // The feed's cause as shown (CauseName stays Korean: the match record stores it).
        static string CauseShown(SwordFeed e) => Loc.T(CauseName(e));
>>>>>>> main

        string NameOf(ulong id) => id != 0 && game.Fighters.TryGetValue(id, out var f) && f != null ? f.Pawn.DisplayName : "?";

        static string CauseName(SwordFeed e)
        {
            var piece = (PieceKind)e.CausePiece;
            switch (e.Cause)
            {
                case SwordCause.Sword: return "칼";
                case SwordCause.Skill: return SwordFightSkills.Name(piece);
                case SwordCause.Edge: return SwordFightSkills.EdgeName(piece);
                case SwordCause.PawnStep: return "폰 걸음";
                case SwordCause.Collapse: return "성벽 붕괴";
                case SwordCause.Debug: return "F7";
                default: return "";
            }
        }

<<<<<<< HEAD
=======
        // Fighters on this side and on the other (bots too: the record's "6 대 6").
        void CountSides(int team, out int ours, out int theirs)
        {
            ours = theirs = 0;
            foreach (var f in game.Fighters.Values)
            {
                if (f == null || f.Pawn == null) continue;
                if (f.Pawn.Team == team) ours++; else theirs++;
            }
        }

        // R736: what a "나감" of this match would say (the piece, the sides), kept up while the match runs.
        void NoteRecord()
        {
            if (!MatchRecords.Armed) return;
            var self = game.Local;
            if (self == null || self.Pawn == null) return;
            CountSides(self.Pawn.Team, out int ours, out int theirs);
            MatchRecords.Note(self.Pawn.Piece, ours, theirs);
        }

>>>>>>> main
        void Stamp(string title, string sub, float len, float delay = 0f) => stampQueue.Add((Time.time + delay, title, sub, len));

        /// <summary>New lines of the feed: "장외!" with who and how, then "빼앗음!" a quarter second later.</summary>
        void StepFeed()
        {
<<<<<<< HEAD
=======
            NoteRecord();
            if (view.FeedSeq < feedSeen) { recordKnockouts = recordFalls = 0; recordBy.Clear(); recordOf.Clear(); }   // a new round
>>>>>>> main
            foreach (var e in view.Feed)
            {
                if (e.Seq <= feedSeen) continue;
                feedSeen = e.Seq;
<<<<<<< HEAD
                string who = e.Credit == 0 ? $"{NameOf(e.Victim)} — 스스로" : $"{NameOf(e.Victim)} ← {NameOf(e.Credit)}의 {CauseName(e)}";
                Stamp("장외!", $"{who} · {Team(1 - e.VictimTeam)} 팀 +1", 1.1f);
                if (e.Stolen != 255 && e.Credit != 0)
                {
                    Stamp("빼앗음!", $"{NameOf(e.Credit)} → {ChessPieces.Name((PieceKind)e.Stolen)}", 1.2f, 0.25f);
=======
                // R736: the falls this player caused and took, for the match record.
                if (e.Credit != 0 && e.Credit == game.LocalId) recordKnockouts++;
                if (e.Victim == game.LocalId) recordFalls++;
                // R742: every player's, and the line itself, for the record's detail.
                if (e.Credit != 0) recordBy[e.Credit] = (recordBy.TryGetValue(e.Credit, out int by) ? by : 0) + 1;
                recordOf[e.Victim] = (recordOf.TryGetValue(e.Victim, out int of) ? of : 0) + 1;
                var me = game.Local;
                MatchRecords.Log?.Score(new DetailFall
                {
                    At = view.Clock,
                    Ours = me != null && me.Pawn != null && e.VictimTeam != me.Pawn.Team,
                    ByMe = e.Credit != 0 && e.Credit == game.LocalId,
                    OfMe = e.Victim == game.LocalId,
                    Victim = NameOf(e.Victim),
                    Credit = e.Credit == 0 ? "" : NameOf(e.Credit),
                    Cause = e.Credit == 0 ? "스스로" : CauseName(e),
                });
                string who = e.Credit == 0 ? Loc.F("{0} — 스스로", NameOf(e.Victim)) : Loc.F("{0} ← {1}의 {2}", NameOf(e.Victim), NameOf(e.Credit), CauseShown(e));
                Stamp(Loc.T("장외!"), IsWhite(1 - e.VictimTeam) ? Loc.F("{0} · 흰 팀 +1", who) : Loc.F("{0} · 검은 팀 +1", who), 1.1f);
                if (e.Stolen != 255 && e.Credit != 0)
                {
                    Stamp(Loc.T("빼앗음!"), $"{NameOf(e.Credit)} → {Loc.T(ChessPieces.Name((PieceKind)e.Stolen))}", 1.2f, 0.25f);
>>>>>>> main
                    game.Fighters.TryGetValue(e.Credit, out var credit);
                    StealPillar(credit);
                }
            }
            if (view.FeedSeq < feedSeen) feedSeen = view.FeedSeq;   // a new round
            if (view.Phase == SwordPhase.Result && !endStamped)
            {
                endStamped = true;
<<<<<<< HEAD
                string how = view.Phase == SwordPhase.Result && view.Clock < settings.Duration - 0.01 ? $"먼저 {settings.Target}점" : view.Clock > settings.Duration + 0.01 ? "서든데스" : "4:00 종료";
                Stamp(view.Winner < 0 ? "무승부" : $"{Team(view.Winner)} 팀 승리", $"{view.White} : {view.Black} · {how}", 3.6f, 0.05f);
=======
                string how = view.Phase == SwordPhase.Result && view.Clock < settings.Duration - 0.01 ? Loc.F("먼저 {0}점", settings.Target) : view.Clock > settings.Duration + 0.01 ? Loc.T("서든데스") : Loc.T("4:00 종료");
                Stamp(view.Winner < 0 ? Loc.T("무승부") : IsWhite(view.Winner) ? Loc.T("흰 팀 승리") : Loc.T("검은 팀 승리"), $"{view.White} : {view.Black} · {how}", 3.6f, 0.05f);
                // R679: the winners' or the losers' music from the result on (a draw has none; nothing until its file exists)
                var self = game.Local;
                if (view.Winner >= 0 && self != null && self.Pawn != null)
                    ChessFight.Game.ResultMusic.Play(gameObject, view.Winner == self.Pawn.Team);
                // R736: this player's match record (only an online match armed by its link is written).
                if (self != null && self.Pawn != null && MatchRecords.Armed)
                {
                    CountSides(self.Pawn.Team, out int ours, out int theirs);
                    // R742: the line-up for the detail: ours first, the most falls caused first.
                    var log = MatchRecords.Log;
                    if (log != null)
                    {
                        log.Players.Clear();
                        var lineup = new List<DetailPlayer>();
                        foreach (var pair in game.Fighters)
                        {
                            var f = pair.Value;
                            if (f == null || f.Pawn == null) continue;
                            lineup.Add(new DetailPlayer
                            {
                                Name = f.Pawn.DisplayName, Ours = f.Pawn.Team == self.Pawn.Team, Self = pair.Key == game.LocalId, Piece = f.Pawn.Piece,
                                Knockouts = recordBy.TryGetValue(pair.Key, out int k) ? k : 0, Falls = recordOf.TryGetValue(pair.Key, out int fl) ? fl : 0,
                            });
                        }
                        lineup.Sort((a, b) => a.Ours != b.Ours ? (a.Ours ? -1 : 1) : b.Knockouts != a.Knockouts ? b.Knockouts - a.Knockouts : a.Falls - b.Falls);
                        foreach (var p in lineup) log.Add(p);
                    }
                    MatchRecords.Finish(RecordBuild.SwordFight(self.Pawn.Team, view.White, view.Black, view.Winner, view.Clock, settings.Duration,
                                                               self.Pawn.Piece, ours, theirs, recordKnockouts, recordFalls, log));
                }
>>>>>>> main
            }
            if (view.Phase != SwordPhase.Result) endStamped = false;
            for (int i = stampQueue.Count - 1; i >= 0; i--)
            {
                if (Time.time < stampQueue[i].at) continue;
                (stampTitle, stampSub, stampLen) = (stampQueue[i].title, stampQueue[i].sub, stampQueue[i].len);
                stampAt = Time.time;
                stampQueue.RemoveAt(i);
            }
        }

        /// <summary>The demo's named moments (every screen hears the skills' moments).</summary>
        void NamedStamp(SfFxEvent e)
        {
            switch (e.kind)
            {
<<<<<<< HEAD
                case SfFxKind.KingParry: Stamp("반격!", "칼을 받아냄", 0.9f); break;
                case SfFxKind.KingStab: Stamp("귀환!", "칼을 박고 매달림", 0.9f); break;
                case SfFxKind.KnightFlip: Stamp("역전!", "나이트가 머리를 넘는다", 0.9f); break;
                case SfFxKind.BishopSlide: Stamp("탈출!", "비숍이 대각선으로 빠져나간다", 0.9f); break;   // R236, was the rescue's "구원!"
                case SfFxKind.RookBreak: Stamp("성벽 붕괴!", "바닥째 무너진다", 0.9f); break;
=======
                case SfFxKind.KingParry: Stamp(Loc.T("반격!"), Loc.T("칼을 받아냄"), 0.9f); break;
                case SfFxKind.KingStab: Stamp(Loc.T("귀환!"), Loc.T("칼을 박고 매달림"), 0.9f); break;
                case SfFxKind.KnightFlip: Stamp(Loc.T("역전!"), Loc.T("나이트가 머리를 넘는다"), 0.9f); break;
                case SfFxKind.BishopSlide: Stamp(Loc.T("탈출!"), Loc.T("비숍이 대각선으로 빠져나간다"), 0.9f); break;   // R236, was the rescue's "구원!"
                case SfFxKind.RookBreak: Stamp(Loc.T("성벽 붕괴!"), Loc.T("바닥째 무너진다"), 0.9f); break;
>>>>>>> main
            }
        }

        void StepClockSound()
        {
            if (view.Phase != SwordPhase.Playing) { lastTickSecond = -1; return; }
            int s = Mathf.CeilToInt(Remaining);
            if (s <= 10 && s > 0 && s != lastTickSecond && lastTickSecond != -1)
            {
                if (tick == null)
                {
                    tick = gameObject.AddComponent<AudioSource>();
                    tick.playOnAwake = false;
                    tick.spatialBlend = 0f;
                    const int rate = 44100;
                    var data = new float[rate / 12];
                    for (int i = 0; i < data.Length; i++) data[i] = Mathf.Sin(i * 2f * Mathf.PI * 1320f / rate) * Mathf.Exp(-i / (rate * 0.02f)) * 0.5f;
                    tick.clip = AudioClip.Create("Sword Fight tick", data.Length, 1, rate, false);
                    tick.clip.SetData(data, 0);
                }
<<<<<<< HEAD
=======
                // R786: the effects volume (it followed only the master volume).
                tick.volume = ChessFight.Game.GameSettings.Effects;
>>>>>>> main
                tick.Play();
            }
            lastTickSecond = s;
        }

        // ---------------------------------------------------------------- textures

        static Texture2D Rounded(int w, int h, float radius, Color fill, Color line, float lineWidth)
        {
            var t = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    // Distance inside a rounded rectangle.
                    float px = x + 0.5f, py = y + 0.5f;
                    float qx = Mathf.Max(radius - px, px - (w - radius), 0f), qy = Mathf.Max(radius - py, py - (h - radius), 0f);
                    float d = radius - Mathf.Sqrt(qx * qx + qy * qy);   // > 0 inside
                    float a = Mathf.Clamp01(d + 0.5f);
                    Color c = d < lineWidth ? line : fill;
                    c.a *= a;
                    t.SetPixel(x, y, c);
                }
            t.Apply();
            return t;
        }

<<<<<<< HEAD
        Texture2D Icon(PieceKind kind, bool whiteStyle)
        {
            int key = (int)kind * 2 + (whiteStyle ? 1 : 0);
            if (icons.TryGetValue(key, out var have) && have != null) return have;
            Vector2[] outline = kind switch
            {
                PieceKind.King => ChessOutlines.King, PieceKind.Queen => ChessOutlines.Queen, PieceKind.Rook => ChessOutlines.Rook,
                PieceKind.Bishop => ChessOutlines.Bishop, PieceKind.Knight => ChessOutlines.Knight, _ => ChessOutlines.Pawn,
            };
            const int W = 40, H = 64;
            float s = H / 205f;
            var inside = new bool[W * H];
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    var p = new Vector2((x + 0.5f) / s - (W / s - 100f) / 2f, (H - y - 0.5f) / s);
                    bool inn = Inside(outline, p);
                    if (kind == PieceKind.Queen) foreach (var b in ChessOutlines.QueenBalls) inn |= (p - new Vector2(b.x, b.y)).magnitude <= b.z;
                    if (kind == PieceKind.Pawn) inn |= (p - new Vector2(ChessOutlines.PawnHead.x, ChessOutlines.PawnHead.y)).magnitude <= ChessOutlines.PawnHead.z;
                    inside[y * W + x] = inn;
                }
            var t = new Texture2D(W, H, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    bool inn = inside[y * W + x];
                    bool edge = false;
                    if (inn)
                        for (int dy = -2; dy <= 2 && !edge; dy++)
                            for (int dx = -2; dx <= 2; dx++)
                            {
                                int nx = x + dx, ny = y + dy;
                                if (nx < 0 || ny < 0 || nx >= W || ny >= H || !inside[ny * W + nx]) { edge = true; break; }
                            }
                    Color c = !inn ? Color.clear : whiteStyle ? (edge ? Ink : Cream) : Cream;
                    t.SetPixel(x, y, c);
                }
            t.Apply();
            icons[key] = t;
            return t;
        }

        static bool Inside(Vector2[] poly, Vector2 p)
        {
            bool c = false;
            for (int i = 0, j = poly.Length - 1; i < poly.Length; j = i++)
                if ((poly[i].y > p.y) != (poly[j].y > p.y) && p.x < (poly[j].x - poly[i].x) * (p.y - poly[i].y) / (poly[j].y - poly[i].y) + poly[i].x) c = !c;
            return c;
        }

=======
>>>>>>> main
        void Styles()
        {
            if (panelTex != null) return;
            display = Resources.Load<Font>("Fonts/BlackHanSans-Regular");
            displayStyle = new GUIStyle(GUI.skin.label) { font = display, alignment = TextAnchor.MiddleCenter, richText = false };
            bodyStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
            sliced = new GUIStyle();
            panelTex = Rounded(32, 32, 10f, new Color(246 / 255f, 236 / 255f, 214 / 255f, 0.92f), SwordFightShapes.Hex("#b8924a"), 1.2f);
            pipW = Rounded(26, 26, 13f, Cream, SwordFightShapes.Hex("#c9a04c"), 1.5f);
            pipB = Rounded(26, 26, 13f, SwordFightShapes.Hex("#2a2421"), SwordFightShapes.Hex("#c9a04c"), 1.5f);
<<<<<<< HEAD
            pillW = Rounded(24, 18, 9f, new Color(243 / 255f, 236 / 255f, 221 / 255f, 0.92f), new Color(243 / 255f, 236 / 255f, 221 / 255f, 0.92f), 0f);
            pillB = Rounded(24, 18, 9f, new Color(32 / 255f, 27 / 255f, 24 / 255f, 0.9f), new Color(32 / 255f, 27 / 255f, 24 / 255f, 0.9f), 0f);
            badgeTex = Rounded(16, 14, 6f, Gold, Gold, 0f);
=======
>>>>>>> main
            brassTex = Rounded(16, 16, 8f, SwordFightShapes.Hex("#c9a04c"), SwordFightShapes.Hex("#b8924a"), 1f);
            pickPanelTex = Rounded(40, 40, 16f, new Color(20 / 255f, 13 / 255f, 8 / 255f, 0.92f), new Color(Amber.r, Amber.g, Amber.b, 0.35f), 1.2f);
            cardTex = Rounded(28, 28, 12f, SwordFightShapes.Hex("#2b2017"), SwordFightShapes.Hex("#4a3826"), 1.2f);
            cardHotTex = Rounded(28, 28, 12f, SwordFightShapes.Hex("#3a2a18"), Amber, 2.2f);
            cardOffTex = Rounded(28, 28, 12f, SwordFightShapes.Hex("#1a120c"), SwordFightShapes.Hex("#3d2f22"), 1.2f);
            capTex = Rounded(12, 12, 4f, Amber, Amber, 0f);
            capDimTex = Rounded(12, 12, 4f, SwordFightShapes.Hex("#4a3826"), SwordFightShapes.Hex("#4a3826"), 0f);
            chipTex = Rounded(32, 32, 16f, SwordFightShapes.Hex("#2b2017"), SwordFightShapes.Hex("#2b2017"), 0f);
            chipMeTex = Rounded(32, 32, 16f, new Color(Amber.r, Amber.g, Amber.b, 0.14f), new Color(Amber.r, Amber.g, Amber.b, 0.5f), 1.2f);
            ringTex = Rounded(64, 64, 32f, SwordFightShapes.Hex("#1a120c"), Amber, 4f);
            railTex = Rounded(8, 8, 4f, SwordFightShapes.Hex("#3d2f22"), SwordFightShapes.Hex("#3d2f22"), 0f);
            fillTex = Rounded(8, 8, 4f, Amber, Amber, 0f);
            dimTex = new Texture2D(1, 1);
            dimTex.SetPixel(0, 0, new Color(18 / 255f, 12 / 255f, 8 / 255f, 0.55f));
            dimTex.Apply();
        }

        GUIStyle sliced;   // made in OnGUI: no Unity object in a field initializer (PITFALLS 50)

        void Panel(Rect r, Texture2D tex, int border = 10)
        {
            sliced.normal.background = tex;
            sliced.border = new RectOffset(border, border, border, border);
            if (Event.current.type == EventType.Repaint) sliced.Draw(r, false, false, false, false);
        }

        void Text(Rect r, string text, GUIStyle style, int size, Color color, TextAnchor anchor = TextAnchor.MiddleCenter)
        {
            style.fontSize = size;
            style.alignment = anchor;
            var old = GUI.color;
            GUI.color = color;
            GUI.Label(r, text, style);
            GUI.color = old;
        }

        // ---------------------------------------------------------------- drawing

        void OnGUI()
        {
            if (game == null) return;
<<<<<<< HEAD
=======
            // R645 (11-14, 사용자 "상대를 찾았습니다에서 먼저 플레이어 이름이 보여"): nothing of the match's HUD - the name
            // tags (drawn here, not by MatchNameplate's own guard) and the score panel - over the entrance screen's clash.
            if (ChessFight.Game.LoadingScreenView.Showing) return;
            // R645: nor over the camera's flight round the map
            if (Flying) return;
>>>>>>> main
            Styles();
            float w = Screen.width, h = Screen.height, ui = Mathf.Clamp(h / 900f, 0.8f, 1.6f);
            var me = game.Local;
            int myTeam = me != null ? me.Pawn.Team : 0;

<<<<<<< HEAD
            DrawTags(ui);
=======
            DrawTags();
            DrawHitMarks(ui);   // R808
>>>>>>> main
            DrawScore(w, ui);
            DrawCaption(w, h, ui, me);
            switch (view.Phase)
            {
<<<<<<< HEAD
                case SwordPhase.Pick: DrawPick(w, h, ui, myTeam); break;
                case SwordPhase.Countdown: BigStamp(w, h, Mathf.Clamp(3 - (int)PhaseTime, 1, 3).ToString(), null, (float)(PhaseTime % 1.0), 1f); break;
                case SwordPhase.Playing:
                    if (view.Clock < 1.0 && PhaseTime < 1.0) BigStamp(w, h, "시작!", null, (float)PhaseTime, 1f);
=======
                // R624: a lobby match picked on the entrance screen; the scene's cards are for offline and the lab rooms.
                case SwordPhase.Pick: if (!PicksBefore) DrawPick(w, h, ui, myTeam); break;
                case SwordPhase.Countdown:
                    double count = CountTime;
                    if (count >= 0) BigStamp(w, h, Mathf.Clamp(3 - (int)count, 1, 3).ToString(), null, (float)(count % 1.0), 1f);
                    break;
                case SwordPhase.Playing:
                    if (view.Clock < 1.0 && PhaseTime < 1.0) BigStamp(w, h, Loc.T("시작!"), null, (float)PhaseTime, 1f);
>>>>>>> main
                    break;
            }
            if (Time.time - stampAt < stampLen) BigStamp(w, h, stampTitle, stampSub, (Time.time - stampAt) / stampLen, ui);
            if (view.Phase == SwordPhase.Result && PhaseTime > 4.0) DrawEndCard(w, h, ui, myTeam);
            if (debugView) Text(new Rect(14f, 70f * ui, 600f, 22f), "F12 판정 표시: 칼 원뿔(노랑) · 장외 선(빨강) · 떨어지기 시작(머리 위)", bodyStyle, Mathf.RoundToInt(13 * ui), Color.yellow, TextAnchor.MiddleLeft);
        }

        void DrawScore(float w, float ui)
        {
            var whites = new List<SwordMatchFighter>();
            var blacks = new List<SwordMatchFighter>();
            foreach (var f in view.Fighters)
                if (game.Fighters.TryGetValue(f.Id, out var fighter) && fighter != null) (fighter.Pawn.Team == 0 ? whites : blacks).Add(f);
            float pip = 26f * ui, gap = 5f * ui, clockW = 92f * ui;
            float sideW = Mathf.Max(whites.Count, blacks.Count, 1) * (pip + gap) - gap;
            float panelW = sideW * 2f + clockW + 2f * 14f * ui + 32f * ui, panelH = 46f * ui;
            var r = new Rect(w * 0.5f - panelW / 2f, 14f * ui, panelW, panelH);
            Panel(r, panelTex);
            float x = r.x + 16f * ui, cy = r.y + panelH / 2f;
            for (int i = 0; i < whites.Count; i++) DrawPip(new Rect(x + sideW - (whites.Count - i) * (pip + gap) + gap, cy - pip / 2f, pip, pip), whites[i], true);
            for (int i = 0; i < blacks.Count; i++) DrawPip(new Rect(r.xMax - 16f * ui - sideW + i * (pip + gap), cy - pip / 2f, pip, pip), blacks[i], false);
            float clockX = w * 0.5f - clockW / 2f;
            Text(new Rect(clockX, r.y + 3f * ui, clockW, 26f * ui), $"{view.White} : {view.Black}", displayStyle, Mathf.RoundToInt(22 * ui), Ink);
            string small;
<<<<<<< HEAD
            if (view.Phase == SwordPhase.SuddenDeath) small = "서든데스";
=======
            if (view.Phase == SwordPhase.SuddenDeath) small = Loc.T("서든데스");
>>>>>>> main
            else { int g = Mathf.Clamp(Mathf.FloorToInt((float)(view.Phase == SwordPhase.Pick || view.Phase == SwordPhase.Countdown ? 0 : Clock)), 0, (int)settings.Duration); small = $"{g / 60}:{g % 60:00} / 4:00"; }
            Color c = view.Phase == SwordPhase.Playing && Remaining <= 30f ? SwordFightShapes.Hex("#c0392b") : InkSoft;
            Text(new Rect(clockX - 10f, r.y + 27f * ui, clockW + 20f, 16f * ui), small, bodyStyle, Mathf.RoundToInt(11 * ui), c);
        }

        void DrawPip(Rect r, SwordMatchFighter f, bool white)
        {
            bool gone = !f.Alive;
            var old = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, gone ? 0.18f : 1f);
            if (gone) r.y += 4f;
            GUI.DrawTexture(r, white ? pipW : pipB);
            var piece = view.Phase == SwordPhase.Pick && !f.Picked ? PieceKind.Pawn : f.Piece;
<<<<<<< HEAD
            var icon = Icon(piece, white);
=======
            var icon = MatchNameplate.Icon(piece, white);
>>>>>>> main
            float ih = r.height * 0.78f, iw = ih * icon.width / icon.height;
            GUI.DrawTexture(new Rect(r.center.x - iw / 2f, r.center.y - ih / 2f, iw, ih), icon);
            GUI.color = old;
        }

<<<<<<< HEAD
        void DrawTags(float ui)
        {
            var cam = game.CameraRig != null ? game.CameraRig.Cam : Camera.main;
            if (cam == null) return;
            float h = Screen.height;
            foreach (var f in game.Fighters.Values)
            {
                if (f == null || !f.Alive) continue;
                Vector3 s = cam.WorldToScreenPoint(f.Pawn.bodies[(int)BodyId.Head].position + Vector3.up * 0.5f);
                if (s.z < 0.2f) continue;
                var info = view.Find(f.Id);
                bool white = f.Pawn.Team == 0;
                var piece = view.Phase == SwordPhase.Pick && info.HasValue ? info.Value.Piece : f.Pawn.Piece;
                bool e = info.HasValue && info.Value.EReady;
                int size = Mathf.RoundToInt(11 * ui);
                bodyStyle.fontSize = size;
                float textW = bodyStyle.CalcSize(new GUIContent(f.Pawn.DisplayName)).x;
                float ih = 14f * ui, iw = ih * 40f / 64f, pad = 6f * ui, badgeW = e ? 16f * ui : 0f;
                float tagW = pad + iw + 3f * ui + textW + (e ? 3f * ui + badgeW : 0f) + pad, tagH = 18f * ui;
                var r = new Rect(s.x - tagW / 2f, h - s.y - tagH, tagW, tagH);
                Panel(r, white ? pillW : pillB, 8);
                GUI.DrawTexture(new Rect(r.x + pad, r.y + (tagH - ih) / 2f, iw, ih), Icon(piece, white));
                Text(new Rect(r.x + pad + iw + 3f * ui, r.y, textW + 2f, tagH), f.Pawn.DisplayName, bodyStyle, size, white ? Ink : Cream, TextAnchor.MiddleLeft);
                if (e)
                {
                    var br = new Rect(r.xMax - pad - badgeW, r.y + 2f * ui, badgeW, tagH - 4f * ui);
                    GUI.DrawTexture(br, badgeTex);
                    Text(br, "E", bodyStyle, size, Ink);
                }
                if (debugView) DrawFallStart(f, s, h);
=======
        // ---------------------------------------------------------------- R808: this player's own hits

        /// <summary>R808 (승규 님 11-23, the online play: "피격을 해도 허공을 가로지르는 것 같음, 피격에 따른 사용자에 피드백이
        /// 있어야함"): where this player's own cut bit, a mark on its screen only - four short amber strokes in an X round
        /// the cut piece's chest, leaving its middle clear, popping in a little big and fading out over HitMarkTime. The
        /// cut and its sound come through SwordFightPawn.Cut (on a client once its bodies reach the cut, with the cutter
        /// found by its strike), so the mark is on the piece as the blade bites. False: no marks.</summary>
        public static bool HitMarksOn = true;
        const float HitMarkTime = .3f;
        readonly List<(SwordFightPawn victim, float at)> hitMarks = new List<(SwordFightPawn, float)>();

        void OnCutMark(SwordFightPawn victim, SwordFightPawn by)
        {
            if (!HitMarksOn || game == null || victim == null || by == null || by != game.Local) return;
            hitMarks.Add((victim, Time.unscaledTime));
            if (SwordFeelStats.Measuring) SwordFeelStats.Marks++;   // R813
        }

        void DrawHitMarks(float ui)
        {
            if (hitMarks.Count == 0 || Event.current.type != EventType.Repaint) return;
            float now = Time.unscaledTime;
            for (int i = hitMarks.Count - 1; i >= 0; i--)
                if (hitMarks[i].victim == null || now - hitMarks[i].at > HitMarkTime) hitMarks.RemoveAt(i);
            var cam = game.CameraRig != null ? game.CameraRig.Cam : Camera.main;
            if (cam == null) return;
            Matrix4x4 keep = GUI.matrix;
            Color colour = GUI.color;
            foreach (var (victim, at) in hitMarks)
            {
                if (victim.Pawn == null) continue;
                Vector3 s = cam.WorldToScreenPoint(victim.Pawn.bodies[(int)BodyId.Chest].position);
                if (s.z <= 0f) continue;
                var centre = new Vector2(s.x, Screen.height - s.y);
                float age = now - at, fade = 1f - Mathf.Clamp01(age / HitMarkTime);
                float pop = 1f + .35f * (1f - Mathf.Clamp01(age / .06f));
                float inner = 9f * ui * pop, length = 11f * ui * pop, thick = Mathf.Max(2f, 2.4f * ui);
                GUI.color = new Color(Amber.r, Amber.g, Amber.b, fade * fade);
                for (int k = 0; k < 4; k++)
                {
                    GUI.matrix = keep;
                    GUIUtility.RotateAroundPivot(45f + 90f * k, centre);
                    GUI.DrawTexture(new Rect(centre.x + inner, centre.y - thick / 2f, length, thick), Texture2D.whiteTexture);
                }
            }
            GUI.matrix = keep;
            GUI.color = colour;
        }

        void DrawTags()
        {
            var cam = game.CameraRig != null ? game.CameraRig.Cam : Camera.main;
            if (cam == null || Event.current.type != EventType.Repaint) return;
            foreach (var f in game.Fighters.Values)
            {
                if (f == null || !f.Alive) continue;
                var info = view.Find(f.Id);
                var piece = view.Phase == SwordPhase.Pick && info.HasValue ? info.Value.Piece : f.Pawn.Piece;
                bool ready = info.HasValue && info.Value.EReady;
                if (MatchNameplate.Draw(cam, f.Pawn, piece, ready, out var screen) && debugView)
                    DrawFallStart(f, screen, Screen.height);
>>>>>>> main
            }
        }

        /// <summary>The demo's stamp: Black Han Sans, cream with a dark brown edge and drop, tilted 6°, popping in from 1.8×
        /// and fading at the end; a smaller line under it.</summary>
        void BigStamp(float w, float h, string title, string sub, float u, float ui)
        {
            if (string.IsNullOrEmpty(title) || u < 0f || u > 1f) return;
            float sc = 1f, op = 1f;
            if (u < 0.12f) { float q = u / 0.12f; sc = 1.8f - 0.85f * q; op = q; }
            else if (u < 0.2f) sc = 0.95f + 0.05f * (u - 0.12f) / 0.08f;
            else if (u > 0.82f) op = 1f - (u - 0.82f) / 0.18f;
            var pivot = new Vector2(w * 0.5f, h * 0.4f);
            var saved = GUI.matrix;
            GUIUtility.ScaleAroundPivot(Vector2.one * sc, pivot);
            GUIUtility.RotateAroundPivot(-6f, pivot);
            int size = Mathf.RoundToInt(Mathf.Clamp(w * 0.11f, 54f, 120f));
            var r = new Rect(pivot.x - w, pivot.y - size * 0.6f, w * 2f, size * 1.2f);
            displayStyle.fontSize = size;
            displayStyle.alignment = TextAnchor.MiddleCenter;
            var old = GUI.color;
            // The drop under it, then the dark edge all round, then the cream face.
            GUI.color = new Color(StampLine.r, StampLine.g, StampLine.b, op);
            GUI.Label(new Rect(r.x, r.y + 6f, r.width, r.height), title, displayStyle);
            for (int k = 0; k < 8; k++)
            {
                float a = k / 8f * Mathf.PI * 2f;
                GUI.Label(new Rect(r.x + Mathf.Cos(a) * 3f, r.y + Mathf.Sin(a) * 3f, r.width, r.height), title, displayStyle);
            }
            GUI.color = new Color(StampFill.r, StampFill.g, StampFill.b, op);
            GUI.Label(r, title, displayStyle);
            if (!string.IsNullOrEmpty(sub))
            {
                int subSize = Mathf.RoundToInt(size * 0.24f);
                var sr = new Rect(r.x, r.yMax + 2f, r.width, subSize * 1.6f);
                bodyStyle.fontSize = subSize;
                bodyStyle.alignment = TextAnchor.MiddleCenter;
                GUI.color = new Color(0f, 0f, 0f, 0.6f * op);
                GUI.Label(new Rect(sr.x + 1f, sr.y + 2f, sr.width, sr.height), sub, bodyStyle);
                GUI.color = new Color(1f, 0.957f, 0.84f, op);
                GUI.Label(sr, sub, bodyStyle);
            }
            GUI.color = old;
            GUI.matrix = saved;
        }

        /// <summary>The demo's caption panel at the bottom: here what this player has now (its piece, its F and E).</summary>
        void DrawCaption(float w, float h, float ui, SwordFightPawn me)
        {
            if (me == null || !Live(view.Phase)) return;
            string main, sub;
            var info = view.Find(me.Id);
            if (!me.Alive)
            {
                float left = info.HasValue ? Mathf.Max(0f, LeftFor(info.Value)) : me.RespawnSeconds;
<<<<<<< HEAD
                main = $"{left:0.0}초 뒤 폰으로 돌아온다";
                sub = "들고 있던 기물은 잃는다. 폰으로 상대를 떨어뜨리면 그 기물을 빼앗는다";
=======
                // R640: back as the piece it picked (no pawn, no steal), its cooldowns going on.
                main = Loc.F("{0:0.0}초 뒤 돌아온다", left);
                sub = Loc.F("{0} 그대로 돌아온다. 스킬 쿨타임도 이어진다", Loc.T(ChessPieces.Name(me.Pawn.Piece)));
>>>>>>> main
            }
            else
            {
                var sk = me.Skills;
                var piece = me.Pawn.Piece;
<<<<<<< HEAD
                string f = piece == PieceKind.Pawn ? "F 첫 두 걸음" : $"F {SwordFightSkills.Name(piece)}";
                if (sk != null) f += sk.Cooldown > 0f ? $" {sk.Cooldown:0.0}초" : " 준비";
                string e = piece == PieceKind.Pawn ? "E 없음" : $"E {SwordFightSkills.EdgeName(piece)}" + (sk != null && sk.EdgeCooldown > 0f ? $" {sk.EdgeCooldown:0.0}초" : " 준비");
                main = $"{ChessPieces.Name(piece)} · {f} · {e}";
                sub = piece == PieceKind.Pawn ? "대각선으로 부딪히면 넘어뜨린다. 둘째 걸음은 방향을 바꿀 수 있다" : "좌클릭 베기 · F 조준 뒤 좌클릭 발동, 우클릭 취소 · E는 떨어지기 시작할 때";
=======
                string f = piece == PieceKind.Pawn ? "F " + Loc.T("첫 두 걸음") : "F " + Loc.T(SwordFightSkills.Name(piece));
                if (sk != null) f += sk.Cooldown > 0f ? " " + Loc.F("{0:0.0}초", sk.Cooldown) : " " + Loc.T("준비");
                string e = piece == PieceKind.Pawn ? Loc.T("E 없음") : "E " + Loc.T(SwordFightSkills.EdgeName(piece)) + (sk != null && sk.EdgeCooldown > 0f ? " " + Loc.F("{0:0.0}초", sk.EdgeCooldown) : " " + Loc.T("준비"));
                main = $"{Loc.T(ChessPieces.Name(piece))} · {f} · {e}";
                sub = piece == PieceKind.Pawn ? Loc.T("대각선으로 부딪히면 넘어뜨린다. 둘째 걸음은 방향을 바꿀 수 있다") : Loc.T("좌클릭 베기 · F 조준 뒤 F 발동, 좌·우클릭 취소 · E는 떨어지기 시작할 때");
>>>>>>> main
            }
            float pw = Mathf.Min(760f * ui, w - 24f), ph = 58f * ui;
            var r = new Rect(w * 0.5f - pw / 2f, h - ph - 14f * ui, pw, ph);
            Panel(r, panelTex);
            Text(new Rect(r.x + 18f * ui, r.y + 8f * ui, pw - 36f * ui, 26f * ui), main, displayStyle, Mathf.RoundToInt(20 * ui), Ink, TextAnchor.MiddleLeft);
            Text(new Rect(r.x + 18f * ui, r.y + 33f * ui, pw - 36f * ui, 18f * ui), sub, bodyStyle, Mathf.RoundToInt(12 * ui), InkSoft, TextAnchor.MiddleLeft);
        }

        void DrawPick(float w, float h, float ui, int myTeam)
        {
            // 10-30 design A (사용자, https://claude.ai/artifact/GA6MaACNmS8iCFmLj5StYu "기물 고르기 A"): a dark glass panel,
            // the seconds in a gold ring with a draining bar, dark cards (the one under the mouse lifts with a gold edge,
            // the number in its corner, F and E as key caps, a teammate's pick dim with their name), and the team's picks.
            float left = Mathf.Max(0f, (float)(settings.PickSeconds - PhaseTime));
            var pieces = SwordMatchRules.Pickable;
            float pad = 28f * ui, cw = 168f * ui, chh = 250f * ui, gap = 14f * ui, lift = 8f * ui;
            float pw = pieces.Length * cw + (pieces.Length - 1) * gap + 2f * pad, ph = 452f * ui;
            var r = new Rect(w * 0.5f - pw / 2f, h * 0.5f - ph / 2f, pw, ph);
            Panel(r, pickPanelTex, 16);

            float x = r.x + pad, iw = pw - 2f * pad, y = r.y + 22f * ui;
<<<<<<< HEAD
            Text(new Rect(x, y, iw, 38f * ui), "시작 기물 고르기", displayStyle, Mathf.RoundToInt(30 * ui), Amber, TextAnchor.MiddleLeft);
            Text(new Rect(x, y + 40f * ui, iw, 20f * ui), "같은 팀 안에서는 겹치지 않아요", bodyStyle, Mathf.RoundToInt(13 * ui), Muted, TextAnchor.MiddleLeft);
=======
            Text(new Rect(x, y, iw, 38f * ui), Loc.T("시작 기물 고르기"), displayStyle, Mathf.RoundToInt(30 * ui), Amber, TextAnchor.MiddleLeft);
            Text(new Rect(x, y + 40f * ui, iw, 20f * ui), Loc.T("같은 팀 안에서는 겹치지 않아요"), bodyStyle, Mathf.RoundToInt(13 * ui), Muted, TextAnchor.MiddleLeft);
>>>>>>> main
            float ring = 60f * ui;
            var rr = new Rect(r.xMax - pad - ring, y, ring, ring);
            Panel(rr, ringTex, 30);
            Text(rr, Mathf.CeilToInt(left).ToString(), displayStyle, Mathf.RoundToInt(26 * ui), ParchBright);
            float frac = settings.PickSeconds > 0 ? Mathf.Clamp01(left / (float)settings.PickSeconds) : 0f;
            var rail = new Rect(x, y + 70f * ui, iw, 4f * ui);
            Panel(rail, railTex, 2);
            if (rail.width * frac >= 4f) Panel(new Rect(rail.x, rail.y, rail.width * frac, rail.height), fillTex, 2);

            var mine = view.Find(game.LocalId);
            bool picked = mine.HasValue && mine.Value.Picked;
            float top = r.y + 112f * ui;
            var mouse = Event.current.mousePosition;
            for (int i = 0; i < pieces.Length; i++)
            {
                var p = pieces[i];
                ulong takenBy = 0;
                foreach (var f in view.Fighters)
                    if (f.Picked && f.Piece == p && f.Id != game.LocalId && game.Fighters.TryGetValue(f.Id, out var o) && o != null && o.Pawn.Team == myTeam) takenBy = f.Id;
                bool mineNow = picked && mine.Value.Piece == p;
                bool off = takenBy != 0 || (picked && !mineNow);
                var cr = new Rect(x + i * (cw + gap), top, cw, chh);
                if (pickChosen == p && (off || picked)) pickChosen = null;
                var hit = new Rect(cr.x, top - lift, cw, chh + lift);
                // Chosen (a click or 1~5, waiting for Enter or a double click) or mine: lifted, gold. Under the mouse: the gold edge only.
                bool chosen = !off && (mineNow || (!picked && pickChosen == p));
                bool hot = chosen || (!off && !picked && hit.Contains(mouse));
                if (chosen) cr.y -= lift;
                var old = GUI.color;
                GUI.color = new Color(1f, 1f, 1f, off ? 0.45f : 1f);
                Panel(cr, hot ? cardHotTex : off ? cardOffTex : cardTex, 12);

                var badge = new Rect(cr.x + 12f * ui, cr.y + 12f * ui, 26f * ui, 26f * ui);
                Panel(badge, chosen ? capTex : capDimTex, 4);
                Text(badge, (i + 1).ToString(), bodyStyle, Mathf.RoundToInt(13 * ui), chosen ? Ink : Parch);

<<<<<<< HEAD
                var icon = Icon(p, false);
                float ih = 78f * ui, icw = ih * icon.width / icon.height;
                GUI.DrawTexture(new Rect(cr.center.x - icw / 2f, cr.y + 22f * ui, icw, ih), icon);
                Text(new Rect(cr.x, cr.y + 108f * ui, cw, 30f * ui), ChessPieces.Name(p), displayStyle, Mathf.RoundToInt(24 * ui), hot ? ParchBright : Parch);
                SkillLine(new Rect(cr.x + 14f * ui, cr.y + 150f * ui, cw - 28f * ui, 24f * ui), "F", SwordFightSkills.Name(p), chosen, ui);
                SkillLine(new Rect(cr.x + 14f * ui, cr.y + 182f * ui, cw - 28f * ui, 24f * ui), "E", SwordFightSkills.EdgeName(p), chosen, ui);
                string foot = takenBy != 0 ? NameOf(takenBy) + " 고름" : mineNow ? "골랐어요" : chosen ? "Enter · 더블클릭으로 확정" : hot ? "클릭해서 선택" : "";
=======
                var icon = MatchNameplate.Icon(p, false);
                float ih = 78f * ui, icw = ih * icon.width / icon.height;
                GUI.DrawTexture(new Rect(cr.center.x - icw / 2f, cr.y + 22f * ui, icw, ih), icon);
                Text(new Rect(cr.x, cr.y + 108f * ui, cw, 30f * ui), Loc.T(ChessPieces.Name(p)), displayStyle, Mathf.RoundToInt(24 * ui), hot ? ParchBright : Parch);
                // R674: the keys as bound in the settings window (F and E unless rebound).
                SkillLine(new Rect(cr.x + 14f * ui, cr.y + 150f * ui, cw - 28f * ui, 24f * ui), GameSettings.KeyCap(GameKey.Use), Loc.T(SwordFightSkills.Name(p)), chosen, ui);
                SkillLine(new Rect(cr.x + 14f * ui, cr.y + 182f * ui, cw - 28f * ui, 24f * ui), GameSettings.KeyCap(GameKey.Skill), Loc.T(SwordFightSkills.EdgeName(p)), chosen, ui);
                string foot = takenBy != 0 ? Loc.F("{0} 고름", NameOf(takenBy)) : mineNow ? Loc.T("골랐어요") : chosen ? Loc.T("Space · 더블클릭으로 확정") : hot ? Loc.T("클릭해서 선택") : "";
>>>>>>> main
                if (foot != "") Text(new Rect(cr.x, cr.yMax - 34f * ui, cw, 22f * ui), foot, bodyStyle, Mathf.RoundToInt(12 * ui), takenBy != 0 ? Muted : Amber);
                GUI.color = old;
                // One click marks the card, a double click sends it (Enter sends the marked one: PickKeys).
                var e = Event.current;
                if (!picked && takenBy == 0 && e.type == EventType.MouseDown && e.button == 0 && hit.Contains(e.mousePosition))
                {
                    pickChosen = p;
                    if (e.clickCount >= 2) PickLocal(p);
                    e.Use();
                }
            }

            // The team's picks along the bottom, me first.
            float ly = r.yMax - 52f * ui;
            GUI.color = new Color(1f, 1f, 1f, 0.08f);
            GUI.DrawTexture(new Rect(x, ly - 10f * ui, iw, 1f), Texture2D.whiteTexture);
            GUI.color = Color.white;
<<<<<<< HEAD
            Text(new Rect(x, ly, 70f * ui, 32f * ui), "우리 팀", bodyStyle, Mathf.RoundToInt(13 * ui), Amber, TextAnchor.MiddleLeft);
            float cx = x + 74f * ui;
            if (mine.HasValue) cx = TeamChip(cx, ly, mine.Value.Picked ? $"나 · {ChessPieces.Name(mine.Value.Piece)}" : "나 · 고르는 중", true, ui);
=======
            Text(new Rect(x, ly, 70f * ui, 32f * ui), Loc.T("우리 팀"), bodyStyle, Mathf.RoundToInt(13 * ui), Amber, TextAnchor.MiddleLeft);
            float cx = x + 74f * ui;
            if (mine.HasValue) cx = TeamChip(cx, ly, mine.Value.Picked ? Loc.F("나 · {0}", Loc.T(ChessPieces.Name(mine.Value.Piece))) : Loc.T("나 · 고르는 중"), true, ui);
>>>>>>> main
            foreach (var f in view.Fighters)
            {
                if (f.Id == game.LocalId || !game.Fighters.TryGetValue(f.Id, out var o) || o == null || o.Pawn.Team != myTeam) continue;
                if (cx > x + iw * 0.5f) break;   // leave room for the hint on the right
<<<<<<< HEAD
                cx = TeamChip(cx, ly, f.Picked ? $"{NameOf(f.Id)} · {ChessPieces.Name(f.Piece)}" : $"{NameOf(f.Id)} · 고르는 중", false, ui);
            }
            string waiting = picked ? "골랐어요. 다른 사람을 기다리는 중" : pickAsked.HasValue ? "방장에게 보내는 중" : pickChosen.HasValue ? $"{ChessPieces.Name(pickChosen.Value)} 선택 · Enter나 더블클릭으로 확정" : "클릭 · 1~5로 선택, Enter나 더블클릭으로 확정";
=======
                cx = TeamChip(cx, ly, f.Picked ? $"{NameOf(f.Id)} · {Loc.T(ChessPieces.Name(f.Piece))}" : Loc.F("{0} · 고르는 중", NameOf(f.Id)), false, ui);
            }
            string waiting = picked ? Loc.T("골랐어요. 다른 사람을 기다리는 중") : pickAsked.HasValue ? Loc.T("방장에게 보내는 중") : pickChosen.HasValue ? Loc.F("{0} 선택 · Space나 더블클릭으로 확정", Loc.T(ChessPieces.Name(pickChosen.Value))) : Loc.T("클릭 · 1~5로 선택, Space나 더블클릭으로 확정");
>>>>>>> main
            Text(new Rect(x, ly, iw, 32f * ui), waiting, bodyStyle, Mathf.RoundToInt(13 * ui), Muted, TextAnchor.MiddleRight);
        }

        // "F 꼬치 베기": the key as a small cap, then the skill's name.
        void SkillLine(Rect r, string key, string name, bool hot, float ui)
        {
<<<<<<< HEAD
            var cap = new Rect(r.x, r.y + (r.height - 22f * ui) / 2f, 22f * ui, 22f * ui);
=======
            // A rebound key with a longer name ("Shift", "좌클릭") widens the cap instead of spilling out of it.
            bodyStyle.fontSize = Mathf.RoundToInt(12 * ui);
            float capWidth = Mathf.Max(22f * ui, bodyStyle.CalcSize(new GUIContent(key)).x + 10f * ui);
            var cap = new Rect(r.x, r.y + (r.height - 22f * ui) / 2f, capWidth, 22f * ui);
>>>>>>> main
            Panel(cap, hot ? capTex : capDimTex, 4);
            Text(cap, key, bodyStyle, Mathf.RoundToInt(12 * ui), hot ? Ink : Amber);
            Text(new Rect(cap.xMax + 8f * ui, r.y, r.width - cap.width - 8f * ui, r.height), name, bodyStyle, Mathf.RoundToInt(13 * ui), hot ? ParchBright : Parch, TextAnchor.MiddleLeft);
        }

        // A rounded chip with a teammate's pick; returns where the next one starts.
        float TeamChip(float x, float y, string text, bool me, float ui)
        {
            bodyStyle.fontSize = Mathf.RoundToInt(13 * ui);
            float tw = bodyStyle.CalcSize(new GUIContent(text)).x + 28f * ui;
            var r = new Rect(x, y, tw, 32f * ui);
            Panel(r, me ? chipMeTex : chipTex, 15);
            Text(r, text, bodyStyle, Mathf.RoundToInt(13 * ui), me ? ParchBright : SwordFightShapes.Hex("#cdbda5"));
            return r.xMax + 10f * ui;
        }

        void DrawEndCard(float w, float h, float ui, int myTeam)
        {
            GUI.DrawTexture(new Rect(0f, 0f, w, h), dimTex);
            float pw = Mathf.Min(560f * ui, w - 40f), ph = 300f * ui;
            var r = new Rect(w * 0.5f - pw / 2f, h * 0.5f - ph / 2f, pw, ph);
            Panel(r, panelTex);
<<<<<<< HEAD
            string how = view.Clock > settings.Duration + 0.01 ? "서든데스" : view.Clock < settings.Duration - 0.01 ? $"{settings.Target}점" : "4:00 종료";
            string title = view.Winner < 0 ? $"{how} — 무승부 {view.White} : {view.Black}" : $"{how} — {Team(view.Winner)} 팀 승리 {view.White} : {view.Black}";
            float x = r.x + 24f * ui, iw = pw - 48f * ui, y = r.y + 22f * ui;
            Text(new Rect(x, y, iw, 38f * ui), title, displayStyle, Mathf.RoundToInt(28 * ui), Ink, TextAnchor.MiddleLeft);
            y += 42f * ui;
            string mine = view.Winner < 0 ? "비겼다." : view.Winner == myTeam ? "우리 팀이 이겼다." : "우리 팀이 졌다.";
            Text(new Rect(x, y, iw, 22f * ui), mine + " 떨어뜨린 수가 점수, 폰으로 떨어뜨리면 그 기물을 빼앗는다.", bodyStyle, Mathf.RoundToInt(13 * ui), InkSoft, TextAnchor.MiddleLeft);
            y += 34f * ui;
            Row(x, ref y, iw, ui, "흰 팀", $"장외로 얻은 점수 {view.OutsWhite} · 빼앗기 {view.StealsWhite}");
            Row(x, ref y, iw, ui, "검은 팀", $"장외로 얻은 점수 {view.OutsBlack} · 빼앗기 {view.StealsBlack}");
            var br = new Rect(x, r.yMax - 64f * ui, 200f * ui, 42f * ui);
            Panel(br, brassTex, 7);
            Text(br, "로비로 돌아가기", bodyStyle, Mathf.RoundToInt(14 * ui), Ink);
=======
            string how = view.Clock > settings.Duration + 0.01 ? Loc.T("서든데스") : view.Clock < settings.Duration - 0.01 ? Loc.F("{0}점", settings.Target) : Loc.T("4:00 종료");
            string title = view.Winner < 0 ? Loc.F("{0} — 무승부 {1} : {2}", how, view.White, view.Black)
                : IsWhite(view.Winner) ? Loc.F("{0} — 흰 팀 승리 {1} : {2}", how, view.White, view.Black) : Loc.F("{0} — 검은 팀 승리 {1} : {2}", how, view.White, view.Black);
            float x = r.x + 24f * ui, iw = pw - 48f * ui, y = r.y + 22f * ui;
            Text(new Rect(x, y, iw, 38f * ui), title, displayStyle, Mathf.RoundToInt(28 * ui), Ink, TextAnchor.MiddleLeft);
            y += 42f * ui;
            string mine = view.Winner < 0 ? Loc.T("비겼다.") : view.Winner == myTeam ? Loc.T("우리 팀이 이겼다.") : Loc.T("우리 팀이 졌다.");
            // R640: no steals any more (the line and the rows say only the falls).
            Text(new Rect(x, y, iw, 22f * ui), mine + " " + Loc.T("떨어뜨린 수가 점수."), bodyStyle, Mathf.RoundToInt(13 * ui), InkSoft, TextAnchor.MiddleLeft);
            y += 34f * ui;
            Row(x, ref y, iw, ui, Loc.T("흰 팀"), Loc.F("장외로 얻은 점수 {0}", view.OutsWhite));
            Row(x, ref y, iw, ui, Loc.T("검은 팀"), Loc.F("장외로 얻은 점수 {0}", view.OutsBlack));
            var br = new Rect(x, r.yMax - 64f * ui, 200f * ui, 42f * ui);
            Panel(br, brassTex, 7);
            Text(br, Loc.T("로비로 돌아가기"), bodyStyle, Mathf.RoundToInt(14 * ui), Ink);
>>>>>>> main
            if (GUI.Button(br, GUIContent.none, GUIStyle.none)) game.Exit();
        }

        void Row(float x, ref float y, float w, float ui, string head, string body)
        {
            Text(new Rect(x, y, 90f * ui, 26f * ui), head, bodyStyle, Mathf.RoundToInt(14 * ui), Ink, TextAnchor.MiddleLeft);
            Text(new Rect(x + 90f * ui, y, w - 90f * ui, 26f * ui), body, bodyStyle, Mathf.RoundToInt(14 * ui), Ink, TextAnchor.MiddleLeft);
            y += 32f * ui;
        }
    }
}
