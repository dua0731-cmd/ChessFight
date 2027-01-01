using System.Collections.Generic;
using ChessFight.Game;
using ChessFight.Network;
using UnityEngine;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// The prototype match's HUD (R149, Docs/GameModes/SwordFight/DEMO.md), drawn with IMGUI: a pill name tag over every
    /// head (the piece, the name, a gold "E" when its edge skill is ready, enemies' too), the pick cards, the 3·2·1, a tick
    /// each of the last 10 s and the result screen (SwordFightMatch.Result.cs). R1008: the score, the clock, the pieces, the
    /// fall log, the big stamp ("장외!" for the falls this player made or took, "빼앗음!", "반격!", "귀환!", "역전!", "탈출!",
    /// "성벽 붕괴!", the winner) and the skills at the bottom are the lobby-look glass of SwordFightMatch.Glass.cs (the
    /// demo's cream score panel and caption panel are gone).
    /// </summary>
    public sealed partial class SwordFightMatch
    {
        static readonly Color Ink = SwordFightShapes.Hex("#2b1f17"), Cream = SwordFightShapes.Hex("#f3ecdd");

        Font display;
        GUIStyle displayStyle, bodyStyle;
        Texture2D panelTex, pipW, pipB, dimTex, brassTex;
        // The pick cards in the settings window's design A look (10-30): smoked dark glass, a thin gold edge.
        static readonly Color Amber = SwordFightShapes.Hex("#f2b632"), Parch = SwordFightShapes.Hex("#efe4d2"),
            ParchBright = SwordFightShapes.Hex("#fff4dc"), Muted = SwordFightShapes.Hex("#a8957c");
        Texture2D pickPanelTex, cardTex, cardHotTex, cardOffTex, capTex, capDimTex, chipTex, chipMeTex, ringTex, railTex, fillTex;
        int feedSeen;
        // R736: the falls this player caused (the feed's credit) and took this match, for its record.
        int recordKnockouts, recordFalls;
        // R742: every fighter's falls caused and taken this match (by id), for the record's line-up.
        readonly Dictionary<ulong, int> recordBy = new Dictionary<ulong, int>(), recordOf = new Dictionary<ulong, int>();

        // R742: this player's skill uses, for the record's detail (R1229: the queen's F is 왕관 검진, and the third skill).
        void OnRecordSkill(SfFxEvent e)
        {
            var log = MatchRecords.Log;
            var me = game != null ? game.Local : null;
            if (log == null || e.by == null || me == null || me.Pawn == null || e.by.Pawn != me.Pawn) return;
            if (e.kind == SfFxKind.Cast || e.kind == SfFxKind.QueenCrownCast) log.SwordF++;
            else if (e.kind == SfFxKind.EdgeCast) log.SwordE++;
            else if (e.kind == SfFxKind.ThirdCast) log.SwordT++;
        }
        AudioSource tick;
        int lastTickSecond = -1;

        // The stamp: one at a time, the newest replaces it (as the demo). R1008: a fall's carries the side's point as a chip.
        string stampTitle, stampSub, stampChip;
        int stampChipTeam;
        float stampAt = -99f, stampLen = 1f;
        const float LongStamp = 1.5f;   // R1236: a stamp this long is a notice, not a moment
        readonly List<(float at, string title, string sub, float len, string chip, int chipTeam)> stampQueue = new List<(float, string, string, float, string, int)>();
        bool endStamped;

        // The team words live inside whole Loc keys ("백팀 승리", "백팀 +1"), so each language words them its own way.
        static bool IsWhite(int team) => team == 0;
        // The feed's cause as shown (CauseName stays Korean: the match record stores it).
        static string CauseShown(SwordFeed e) => Loc.T(CauseName(e));

        string NameOf(ulong id) => id != 0 && game.Fighters.TryGetValue(id, out var f) && f != null ? f.Pawn.DisplayName : "?";

        static string CauseName(SwordFeed e) => MeansName(e.Cause, (PieceKind)e.CausePiece);

        // R868: the same for a means alone (the result screen's main means, its finishing blow); "스스로" for none.
        static string MeansName(SwordCause cause, PieceKind piece)
        {
            switch (cause)
            {
                case SwordCause.Self: return "스스로";
                case SwordCause.Sword: return "칼";
                case SwordCause.Skill: return SwordFightSkills.Name(piece);
                case SwordCause.Edge: return SwordFightSkills.EdgeName(piece);
                case SwordCause.PawnStep: return "폰 걸음";
                case SwordCause.Collapse: return "성벽 붕괴";
                case SwordCause.Debug: return "F7";
                // JY-sword-rework: the new versions' means (Classic never writes them).
                case SwordCause.Ultimate: return "궁극기";
                case SwordCause.Board: return "판";
                case SwordCause.Third: return SwordFightSkills.ThirdName(piece);
                default: return "";
            }
        }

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

        void Stamp(string title, string sub, float len, float delay = 0f, string chip = null, int chipTeam = 0) =>
            stampQueue.Add((Time.time + delay, title, sub, len, chip, chipTeam));

        /// <summary>New lines of the feed: a row of the fall log for each; for a fall this player made or took (every fall
        /// for one watching with no piece) "장외!" with who and how and the side's point, then "빼앗음!" a quarter second
        /// later.</summary>
        void StepFeed()
        {
            NoteRecord();
            if (view.FeedSeq < feedSeen) { recordKnockouts = recordFalls = 0; recordBy.Clear(); recordOf.Clear(); feedRows.Clear(); ResultReset(); KillClear(); }   // a new round
            CountTwos();   // JY-sword-rework (LateDouble): which of the new falls scored two (SwordFightMatch.ReworkHud.cs)
            foreach (var e in view.Feed)
            {
                if (e.Seq <= feedSeen) continue;
                bool two = TwoPoints(e);
                feedSeen = e.Seq;
                // R736: the falls this player caused and took, for the match record.
                if (e.Credit != 0 && e.Credit == game.LocalId) recordKnockouts++;
                if (e.Victim == game.LocalId) recordFalls++;
                // R742: every player's, and the line itself, for the record's detail.
                if (e.Credit != 0) recordBy[e.Credit] = (recordBy.TryGetValue(e.Credit, out int by) ? by : 0) + 1;
                recordOf[e.Victim] = (recordOf.TryGetValue(e.Victim, out int of) ? of : 0) + 1;
                ResultLine(e);   // R868
                KillLog(e);      // 2027-01-01: test builds' Player.log (SwordFightMatch.KillLog.cs)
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
                AddFeedRow(e);   // R1008: the fall log at the top right, every fall
                // R1008 (the HUD canvas B안 3차's rule): the big stamp only for a fall this player made or took; the others
                // are the log's. One watching with no piece of its own sees them all.
                bool mine = me == null || (e.Credit != 0 && e.Credit == game.LocalId) || e.Victim == game.LocalId;
                if (mine)
                {
                    string who = e.Credit == 0 ? Loc.F("{0} 스스로 떨어짐", NameOf(e.Victim)) : Loc.F("{0} ← {1}의 {2}", NameOf(e.Victim), NameOf(e.Credit), CauseShown(e));
                    // JY-sword-rework: "+2" for a fall in a LateDouble match's last seconds (never in Classic).
                    string chip = two ? (IsWhite(1 - e.VictimTeam) ? Loc.T("백팀 +2") : Loc.T("흑팀 +2"))
                                      : IsWhite(1 - e.VictimTeam) ? Loc.T("백팀 +1") : Loc.T("흑팀 +1");
                    Stamp(Loc.T("장외!"), who, 1.1f, 0f, chip, 1 - e.VictimTeam);
                    // R871 (user 11-27: "장외! 문구가 나오는 사운드가 없어" → take A2): the stamp's thump, centred (heard from
                    // the view's own camera), with the music's point duck under it. R1008: with the stamp, so the falls
                    // this player made or took.
                    var view0 = game.CameraRig != null ? game.CameraRig.Cam : Camera.main;
                    SwordFightSkillSfx.Moment("RingOut", view0 != null ? view0.transform.position : Vector3.zero, null);
                }
                if (e.Stolen != 255 && e.Credit != 0)
                {
                    if (mine) Stamp(Loc.T("빼앗음!"), $"{NameOf(e.Credit)} → {Loc.T(ChessPieces.Name((PieceKind)e.Stolen))}", 1.2f, 0.25f);
                    game.Fighters.TryGetValue(e.Credit, out var credit);
                    StealPillar(credit);
                }
            }
            if (view.FeedSeq < feedSeen) feedSeen = view.FeedSeq;   // a new round
            if (view.Phase == SwordPhase.Result && !endStamped)
            {
                endStamped = true;
                KillSum("결과까지");
                ResultBegin();   // R868: the result screen's numbers, from every line of the match
                // JY-sword-rework: a time match has no target, and the clock ends a version's match at its own length.
                string how = view.Phase == SwordPhase.Result && settings.Target > 0 && view.Clock < settings.Duration - 0.01 ? Loc.F("먼저 {0}점", settings.Target)
                    : view.Clock > settings.Duration + 0.01 ? Loc.T("서든데스") : settings.Rework ? EndAtText() : Loc.T("4:00 종료");
                Stamp(view.Winner < 0 ? Loc.T("무승부") : IsWhite(view.Winner) ? Loc.T("백팀 승리") : Loc.T("흑팀 승리"), $"{ScoreLine()} ({how})", 3.6f, 0.05f);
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
            }
            if (view.Phase != SwordPhase.Result) endStamped = false;
            StepStamps();
        }

        /// <summary>The queued stamps whose time has come (the bed's HUD too, SwordFightMatch.BedHud.cs).</summary>
        void StepStamps()
        {
            // R1236 (the 12-29 test film): the caster's own call ("QUEEN'S DESCENT") stands where the stamps do. While it is
            // up a short stamp ("장외!", "귀환!") is dropped - the fall log keeps the fall - and a longer notice waits for its end.
            bool call = Live(view.Phase) && rushFx != null && rushFx.SwordCallUp;
            if (call && Time.time - stampAt < stampLen) stampLen = 0f;
            for (int i = stampQueue.Count - 1; i >= 0; i--)
            {
                if (Time.time < stampQueue[i].at) continue;
                if (call)
                {
                    if (stampQueue[i].len < LongStamp) stampQueue.RemoveAt(i);
                    continue;
                }
                (stampTitle, stampSub, stampLen, stampChip, stampChipTeam) = (stampQueue[i].title, stampQueue[i].sub, stampQueue[i].len, stampQueue[i].chip, stampQueue[i].chipTeam);
                stampAt = Time.time;
                stampQueue.RemoveAt(i);
            }
        }

        /// <summary>R1236: the score as the scoreboard stands it, my team's first (white's for one watching).</summary>
        string ScoreLine() => game.Local != null && game.Local.Pawn != null && game.Local.Pawn.Team == 1
            ? $"{view.Black} : {view.White}" : $"{view.White} : {view.Black}";

        /// <summary>The demo's named moments (every screen hears the skills' moments).</summary>
        void NamedStamp(SfFxEvent e)
        {
            switch (e.kind)
            {
                // (2026-12-31, 개편판: a skill stopped on his shield is no counter; told to the two it is between alone.)
                case SfFxKind.KingParry when e.order == (int)SfBlock.Skill:
                    if (game.Local != null && (e.by == game.Local.Skills || e.target == game.Local.Pawn)) Stamp(Loc.T("방어!"), Loc.T("방패로 스킬을 막아냄"), 0.7f);
                    break;
                case SfFxKind.KingParry: Stamp(Loc.T("반격!"), Loc.T("칼을 받아냄"), 0.9f); break;
                case SfFxKind.KingStab: Stamp(Loc.T("귀환!"), Loc.T("칼을 박고 매달림"), 0.9f); break;
                case SfFxKind.KnightFlip: Stamp(Loc.T("역전!"), Loc.T("나이트가 머리를 넘는다"), 0.9f); break;
                case SfFxKind.BishopSlide: Stamp(Loc.T("탈출!"), Loc.T("비숍이 대각선으로 빠져나간다"), 0.9f); break;   // R236, was the rescue's "구원!"
                case SfFxKind.RookBreak: Stamp(Loc.T("성벽 붕괴!"), Loc.T("바닥째 무너진다"), 0.9f); break;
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
                // R786: the effects volume (it followed only the master volume).
                tick.volume = ChessFight.Game.GameSettings.Effects;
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

        void Styles()
        {
            if (panelTex != null) { displayStyle.font = RuntimePanels.DisplayFace; return; }   // (the language may have changed)
            display = RuntimePanels.DisplayFace;
            displayStyle = new GUIStyle(GUI.skin.label) { font = display, alignment = TextAnchor.MiddleCenter, richText = false };
            bodyStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
            // (the skin's label is a light grey, which would tint every colour asked for)
            displayStyle.normal.textColor = bodyStyle.normal.textColor = Color.white;
            sliced = new GUIStyle();
            panelTex = Rounded(32, 32, 10f, new Color(246 / 255f, 236 / 255f, 214 / 255f, 0.92f), SwordFightShapes.Hex("#b8924a"), 1.2f);
            pipW = Rounded(26, 26, 13f, Cream, SwordFightShapes.Hex("#c9a04c"), 1.5f);
            pipB = Rounded(26, 26, 13f, SwordFightShapes.Hex("#2a2421"), SwordFightShapes.Hex("#c9a04c"), 1.5f);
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
            if (bedHud) { BedGui(); return; }   // R1039: the skill test bed's HUD (SwordFightMatch.BedHud.cs)
            if (game == null) return;
            // R645 (11-14, 사용자 "상대를 찾았습니다에서 먼저 플레이어 이름이 보여"): nothing of the match's HUD - the name
            // tags (drawn here, not by MatchNameplate's own guard) and the score panel - over the entrance screen's clash.
            if (ChessFight.Game.LoadingScreenView.Showing) return;
            // R645: nor over the camera's flight round the map
            if (Flying) return;
            Styles();
            float w = Screen.width, h = Screen.height, ui = Mathf.Clamp(h / 900f, 0.8f, 1.6f);
            var me = game.Local;
            int myTeam = me != null ? me.Pawn.Team : 0;

            // R868: the result screen takes the whole screen once it is up (the winner's stamp, the score panel and the
            // name tags give way to it).
            if (ResultUp)
            {
                DrawResult(w, h, myTeam);
                return;
            }
            // R1008: the lobby-look glass (SwordFightMatch.Glass.cs) on the canvas's 1280 x 720; the name tags stay as they were.
            float s = HudScale(h);
            GlassScale(s);
            DrawShade(w, h, s, me);
            DrawTags();
            DrawHitMarks(ui);   // R808
            DrawScoreGlass(w, s, myTeam);
            DrawRosters(w, s, myTeam);
            DrawUltPlates(w, s);   // R1039: the ultimates' plates under the clock (SwordFightMatch.ReworkHud.cs)
            DrawFeed(w, s);
            DrawDock(w, h, s, me);
            DrawBoardBanner();   // JY-sword-rework: the board's next move (SwordFightMatch.Moves.cs; nothing in Classic)
            switch (view.Phase)
            {
                // R624: a lobby match picked on the entrance screen; the scene's cards are for offline and the lab rooms.
                case SwordPhase.Pick: if (!PicksBefore) DrawPick(w, h, ui, myTeam); break;
            }
            if (Time.time - stampAt < stampLen) BandStamp(w, h, stampTitle, stampSub, (Time.time - stampAt) / stampLen, stampChip, stampChipTeam);
            if (debugView) Text(new Rect(14f, 70f * ui, 600f, 22f), "F12 판정 표시: 칼 원뿔(노랑) · 장외 선(빨강) · 떨어지기 시작(머리 위)", bodyStyle, Mathf.RoundToInt(13 * ui), Color.yellow, TextAnchor.MiddleLeft);
            if (ReworkPanelOpen) DrawReworkPanel(ui);   // JY-sword-rework: F5's switch panel (SwordFightMatch.Dev.cs)
        }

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
            // JY-sword-rework: the hurt pips over the tags (SwordFightMatch.ReworkHud.cs; the tags themselves as they were).
            bool pips = settings.Rework && settings.Has(SwordFeature.Hurt) && Live(view.Phase);
            foreach (var f in game.Fighters.Values)
            {
                if (f == null || !f.Alive) continue;
                var info = view.Find(f.Id);
                var piece = view.Phase == SwordPhase.Pick && info.HasValue ? info.Value.Piece : f.Pawn.Piece;
                bool ready = info.HasValue && info.Value.EReady;
                bool drawn = MatchNameplate.Draw(cam, f.Pawn, piece, ready, out var screen);
                if (drawn && debugView)
                    DrawFallStart(f, screen, Screen.height);
                if (pips) DrawHurtPips(cam, f, info, drawn, screen);
            }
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
            Text(new Rect(x, y, iw, 38f * ui), Loc.T("시작 기물 고르기"), displayStyle, Mathf.RoundToInt(30 * ui), Amber, TextAnchor.MiddleLeft);
            Text(new Rect(x, y + 40f * ui, iw, 20f * ui), Loc.T("같은 팀 안에서는 겹치지 않아요"), bodyStyle, Mathf.RoundToInt(13 * ui), Muted, TextAnchor.MiddleLeft);
            float ring = 60f * ui;
            var rr = new Rect(r.xMax - pad - ring, y, ring, ring);
            Panel(rr, ringTex, 30);
            Text(rr, Mathf.CeilToInt(left).ToString(), displayStyle, Mathf.RoundToInt(26 * ui), ParchBright);
            // R1025 (LOCKED, HANDOFF §4 rule 16): no "판: …" line any more - there is one Sword Fight (the user's fixed
            // version) and F6 no longer changes it.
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
                bool hot = chosen || (!off && !picked && PadFocus.Under("piece " + i, hit.Contains(mouse)));
                if (chosen) cr.y -= lift;
                var old = GUI.color;
                GUI.color = new Color(1f, 1f, 1f, off ? 0.45f : 1f);
                Panel(cr, hot ? cardHotTex : off ? cardOffTex : cardTex, 12);
                float lit = PadRing.Glow("piece " + i);   // R1237: the controller's choice, under the words
                if (lit > 0f) HudGlass.Round(new Rect(cr.x + 3f * ui, cr.y + 3f * ui, cr.width - 6f * ui, cr.height - 6f * ui), new Color(1f, .8f, .5f, .2f * lit), 8f * ui);

                var badge = new Rect(cr.x + 12f * ui, cr.y + 12f * ui, 26f * ui, 26f * ui);
                Panel(badge, chosen ? capTex : capDimTex, 4);
                Text(badge, (i + 1).ToString(), bodyStyle, Mathf.RoundToInt(13 * ui), chosen ? Ink : Parch);

                var icon = MatchNameplate.Icon(p, false);
                float ih = 78f * ui, icw = ih * icon.width / icon.height;
                GUI.DrawTexture(new Rect(cr.center.x - icw / 2f, cr.y + 22f * ui, icw, ih), icon);
                Text(new Rect(cr.x, cr.y + 108f * ui, cw, 30f * ui), Loc.T(ChessPieces.Name(p)), displayStyle, Mathf.RoundToInt(24 * ui), hot ? ParchBright : Parch);
                // R674: the keys as bound in the settings window (F and E unless rebound).
                // JY-sword-rework (round5 intent-2): with an ultimate (the new versions' Q) a third line names it, the three
                // lines a little closer and the foot a little lower to make room; Classic keeps main's two lines and foot.
                bool ultLine = settings.Rework && settings.Has(SwordFeature.Ultimate);
                float lineF = ultLine ? 144f : 150f, lineE = ultLine ? 170f : 182f, footUp = ultLine ? 26f : 34f;
                SkillLine(new Rect(cr.x + 14f * ui, cr.y + lineF * ui, cw - 28f * ui, 24f * ui), GameSettings.KeyCap(GameKey.Use), Loc.T(SwordFightSkills.Name(p)), chosen, ui);
                SkillLine(new Rect(cr.x + 14f * ui, cr.y + lineE * ui, cw - 28f * ui, 24f * ui), GameSettings.KeyCap(GameKey.Skill), Loc.T(SwordFightSkills.EdgeName(p)), chosen, ui);
                // The ultimate's key is Q whatever the settings bind (SwordFightMatch.cs, LabNetLink.Sword.cs); its name as the
                // dock's Q slot shows it (SwordFightMatch.ReworkHud.cs UltName: the deep ones in 확장판).
                if (ultLine) SkillLine(new Rect(cr.x + 14f * ui, cr.y + 196f * ui, cw - 28f * ui, 24f * ui), GamePad.UltimateName, Loc.T(UltName(p)), chosen, ui);
                string foot = takenBy != 0 ? Loc.F("{0} 고름", NameOf(takenBy)) : mineNow ? Loc.T("골랐어요") : chosen ? Loc.T(GamePad.Showing ? "한 번 더 누르면 확정" : "Space나 더블클릭으로 확정") : hot ? Loc.T(GamePad.Showing ? "A로 선택" : "클릭해서 선택") : "";
                // R1237: by controller; A marks a card, A again on it sends it.
                if (!picked && takenBy == 0 && !GameMenu.IsOpen && !SettingsWindow.IsOpen) PadFocus.Offer("piece " + i, hit);
                if (foot != "") Text(new Rect(cr.x, cr.yMax - footUp * ui, cw, 22f * ui), foot, bodyStyle, Mathf.RoundToInt(12 * ui), takenBy != 0 ? Muted : Amber);
                GUI.color = old;
                // One click marks the card, a double click sends it (Enter sends the marked one: PickKeys).
                var e = Event.current;
                if (!picked && takenBy == 0 && e.type == EventType.MouseDown && e.button == 0 && hit.Contains(e.mousePosition))
                {
                    pickChosen = p;
                    if (e.clickCount >= 2) PickLocal(p);
                    e.Use();
                }
                if (!picked && takenBy == 0 && PadFocus.Took("piece " + i))
                {
                    if (pickChosen == p) PickLocal(p);
                    pickChosen = p;
                }
            }

            // The team's picks along the bottom, me first.
            float ly = r.yMax - 52f * ui;
            GUI.color = new Color(1f, 1f, 1f, 0.08f);
            GUI.DrawTexture(new Rect(x, ly - 10f * ui, iw, 1f), Texture2D.whiteTexture);
            GUI.color = Color.white;
            Text(new Rect(x, ly, 70f * ui, 32f * ui), Loc.T("우리 팀"), bodyStyle, Mathf.RoundToInt(13 * ui), Amber, TextAnchor.MiddleLeft);
            float cx = x + 74f * ui;
            if (mine.HasValue) cx = TeamChip(cx, ly, mine.Value.Picked ? Loc.F("나 ({0})", Loc.T(ChessPieces.Name(mine.Value.Piece))) : Loc.T("나 (고르는 중)"), true, ui);
            foreach (var f in view.Fighters)
            {
                if (f.Id == game.LocalId || !game.Fighters.TryGetValue(f.Id, out var o) || o == null || o.Pawn.Team != myTeam) continue;
                if (cx > x + iw * 0.5f) break;   // leave room for the hint on the right
                cx = TeamChip(cx, ly, f.Picked ? $"{NameOf(f.Id)} ({Loc.T(ChessPieces.Name(f.Piece))})" : Loc.F("{0} (고르는 중)", NameOf(f.Id)), false, ui);
            }
            string waiting = picked ? Loc.T("골랐어요. 다른 사람을 기다리는 중") : pickAsked.HasValue ? Loc.T("방장에게 보내는 중") : pickChosen.HasValue ? Loc.F(GamePad.Showing ? "{0} 선택, 한 번 더 누르면 확정" : "{0} 선택, Space나 더블클릭으로 확정", Loc.T(ChessPieces.Name(pickChosen.Value)))
                : Loc.T(GamePad.Showing ? "A로 선택, 한 번 더 누르면 확정" : "클릭이나 1~5로 선택, Space나 더블클릭으로 확정");
            Text(new Rect(x, ly, iw, 32f * ui), waiting, bodyStyle, Mathf.RoundToInt(13 * ui), Muted, TextAnchor.MiddleRight);
        }

        // "F 왕관 검진": the key as a small cap, then the skill's name.
        void SkillLine(Rect r, string key, string name, bool hot, float ui)
        {
            // A rebound key with a longer name ("Shift", "좌클릭") widens the cap instead of spilling out of it.
            bodyStyle.fontSize = Mathf.RoundToInt(12 * ui);
            float capWidth = Mathf.Max(22f * ui, bodyStyle.CalcSize(new GUIContent(key)).x + 10f * ui);
            var cap = new Rect(r.x, r.y + (r.height - 22f * ui) / 2f, capWidth, 22f * ui);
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

        // R868: the plain cream end card (DrawEndCard) gave way to the result screen, SwordFightMatch.Result.cs.
    }
}
