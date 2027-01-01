using System;
using System.Collections.Generic;
using System.Linq;
using ChessFight.Network;
using UnityEngine;
using UnityEngine.UIElements;

namespace ChessFight.Game
{
    // R742 (user 11-21: "전적에서 그 판을 더블 클릭 하면 내가 그 판에서 했던 상세 내역" → mock-up A,
    // https://claude.ai/artifact/Hss71hGh9SqW3vXe27er85): a match's detail in the record list's place. Press a line (R1135;
    // a double click before that, and it still does); '‹ 목록으로' or Esc goes back. What it shows is the record's MatchDetail (Core): no distances anywhere.
    //   header   the result's badge, the mode, the sides, when, the match's length
    //   hero     Pawn Rush: the crossing (or 도착 못 함 / 경기 중 나감) and the pieces this player went through;
    //            Sword Fight: the score and how it ended, this player's piece
    //   middle   Pawn Rush: the sections in order (when, falls, promotions) | my numbers and the teams' result;
    //            Sword Fight: the score over the match (this player's knockouts gold, falls red) | my numbers
    //   bottom   Pawn Rush: both teams' line-ups with places and times;
    //            Sword Fight: the falls this player was in | every player's falls caused and taken
    // A record from before R742 has no detail: the header and the hero, and a line that says so.
    public sealed partial class NetworkHudView
    {
        VisualElement recordDetail, recordList;
        Label recordBack;   // 돌아가기's words (BuildRecordFrame)
        public bool RecordDetailOpen => recordDetail != null && Visible(recordDetail);

        void BuildRecordDetail(VisualElement list)
        {
            recordList = list;
            recordDetail = Element("rd-page", recordPage, PickingMode.Position);   // over the list's side, a little wider than it
            recordDetail.style.display = DisplayStyle.None;
        }

        // The detail of the record on a row of the page shown, as a press on it opens it (the lobby capture's way in).
        public void OpenRecordDetailAt(int row)
        {
            if (row >= 0 && row < rcShown.Count) OpenRecordDetail(rcShown[row]);
        }

        public void CloseRecordDetail()
        {
            if (recordDetail == null) return;
            if (RecordDetailOpen) Turned();
            recordDetail.style.display = DisplayStyle.None;
            recordDetail.Clear();
            Show(recordList, true);
            if (recordBack != null) recordBack.text = Loc.T("돌아가기");
        }

        MatchRecord detailOf;
        int detailStreamer;

        // Streamer mode turned on or off (설정) over an open detail: its names change at once (RefreshRecord).
        void RefreshRecordDetail()
        {
            if (RecordDetailOpen && detailStreamer != StreamerMode.Version) OpenRecordDetail(detailOf);
        }

        // R792: while streamer mode hides names, the others by their place in the match's list ("플레이어 N").
        static string Shown(MatchDetail d, DetailPlayer p) => StreamerMode.Listed(d.Players.IndexOf(p) + 1, p.Name, p.Self);

        static string Shown(MatchDetail d, string name)
        {
            var p = d.Players.FirstOrDefault(x => x.Name == name);
            return p != null ? Shown(d, p) : StreamerMode.Listed(d.Players.Count + 1, name, false);
        }

        void OpenRecordDetail(MatchRecord r)
        {
            if (recordDetail == null || r == null) return;
            bool again = RecordDetailOpen && r == detailOf;   // drawn anew where it stands
            detailOf = r;
            detailStreamer = StreamerMode.Version;
            if (!again) Turned();
            recordDetail.Clear();
            Show(recordList, false);
            if (recordBack != null) recordBack.text = Loc.T("목록으로");
            if (!again) Enter(recordDetail);
            bool sword = r.Mode == GameModes.SwordFight.Key;
            var d = r.Detail;

            // header
            var head = Element("rd-head", recordDetail);
            Pressable("", "ms-pick rd-back " + MenuSound.SoundClass(MenuSound.Kind.Close), head, CloseRecordDetail).Add(Arrow(-1f));
            var modeCell = Element("rd-mode", head);
            Element(sword ? "cx-dot cx-dot-sf" : "cx-dot cx-dot-pr", modeCell);
            Text(RecordText.ModeName(r.Mode), "rd-mode-name", modeCell);
            // Each fact its own label with a thin line between (R1145: no middle dots in the lobby's words).
            var meta = Element("rd-meta", head);
            Fact(RecordText.Size(r));
            Fact(RecordText.When(r.When, DateTime.Now, TimeZoneInfo.Local.GetUtcOffset(DateTime.UtcNow)));
            if (d != null && d.Duration >= 0) Fact(Loc.F("경기 시간 {0}", MatchResult.Clock(d.Duration)));
            if (r.Ranked && SteamEdition.Leaderboards) Fact(Loc.T("순위 판"));      // R745: whether it counted for the 순위 boards
            if (r.Custom) Fact(Loc.T("방 생성 판"));   // R1052
            void Fact(string words)
            {
                if (string.IsNullOrEmpty(words)) return;
                if (meta.childCount > 0) Element("rd-meta-bar", meta);
                Text(words, "rd-meta-text", meta);
            }

            // hero: how it ended in the list's word and colour, then the place and time or the score
            var hero = Element("rd-hero", recordDetail);
            var heroText = Element("rd-hero-text", hero);
            var big = Element("row rd-big", heroText);
            MarkResult(Text(ResultWord(r.Result), "rd-result", big), r.Result);
            if (r.Result != RecordResult.Left) Text(Headline(r), "rd-headline", big);
            Text(HeroLine(r, d), "rd-heroline", heroText);
            Element("grow", hero);
            var journey = Element("rd-journey", hero);
            if (!sword && d != null && d.Promotions.Count > 0)
            {
                // R1185 (user's video 12-25): one promotion says where it was. With more, each piece has its time under its name
                // and the sections below say where ("승격: 나이트"): four places in a row were wider than the card and lay over
                // the result's word. The last five at most.
                bool many = d.Promotions.Count > 1;
                int from = Math.Max(0, d.Promotions.Count - JourneyMost);
                journey.EnableInClassList("rd-journey-many", many);
                Step(journey, from > 0 ? d.Promotions[from - 1].Piece : PieceKind.Pawn,
                     from > 0 ? Loc.T(ChessPieces.Name(d.Promotions[from - 1].Piece)) : Loc.T("폰 출발"));
                foreach (var p in d.Promotions.Skip(from))
                {
                    string at = MatchResult.Clock(p.At);
                    Text(many ? "→" : "→\n" + (string.IsNullOrEmpty(p.Leg) ? "" : Loc.T(p.Leg) + " ") + at, "rd-arrow", journey);
                    Step(journey, p.Piece, Loc.T(ChessPieces.Name(p.Piece)), many ? at : null);
                }
            }
            else Step(journey, r.Piece, Loc.T(ChessPieces.Name(r.Piece)));

            if (d == null || d.Empty)
            {
                Text(Loc.T("이 경기는 상세 기록이 없습니다"), "rc-empty rd-none", recordDetail);
                Text(Loc.T("상세 기록은 최근 업데이트 이후의 온라인 경기부터 저장됩니다"), "rc-empty-sub", recordDetail);
                Show(recordDetail, true);
                return;
            }
            if (sword) SwordDetail(r, d); else RushDetail(r, d);
            Show(recordDetail, true);
        }

        static string Headline(MatchRecord r)
        {
            if (r.Mode != GameModes.SwordFight.Key) return RecordText.Headline(r);
            string how = r.End == SwordEnd.Target ? Loc.T("먼저 10점") : r.End == SwordEnd.TimeUp ? Loc.T("시간 종료") : Loc.T("서든데스");
            return r.ScoreOurs + " : " + r.ScoreTheirs + " (" + how + ")";
        }

        static string HeroLine(MatchRecord r, MatchDetail d)
        {
            string team = r.Result == RecordResult.Win ? Loc.T("우리 팀 승리") : r.Result == RecordResult.Loss ? Loc.T("우리 팀 패배")
                        : r.Result == RecordResult.Left ? "" : Loc.T("무승부");
            if (r.Mode == GameModes.SwordFight.Key)
            {
                if (r.Result == RecordResult.Left || d == null) return team;
                var mine = d.Players.FirstOrDefault(p => p.Self);
                bool top = mine != null && d.Players.Where(p => p.Ours).All(p => p.Knockouts <= mine.Knockouts) && mine.Knockouts > 0;
                return (top ? Loc.F("내가 넣은 점수 {0} (우리 팀에서 가장 많이)", r.Knockouts) : Loc.F("내가 넣은 점수 {0}", r.Knockouts));
            }
            if (r.Place > 0 && d != null)
            {
                int ourFinishers = d.Players.Count(p => p.Ours && p.Place > 0);
                int myOrder = d.Players.Count(p => p.Ours && p.Place > 0 && p.Place <= r.Place);
                return r.CountsToWin ? Loc.F("우리 팀 {0}명 중 {1}번째로 왕관 발판에 도착해 승리에 기여했습니다", ourFinishers, myOrder)
                                     : Loc.F("우리 팀 {0}명 중 {1}번째로 왕관 발판에 도착했습니다", ourFinishers, myOrder);
            }
            return team;
        }

        const int JourneyMost = 5;   // promotions shown in the hero's row

        void Step(VisualElement parent, PieceKind piece, string caption, string at = null)
        {
            var step = Element("rd-step", parent);
            var icon = Element("rd-step-icon", step);
            SetIcon(icon, piece, 0);
            Text(caption, "rd-step-text", step);
            if (at != null) Text(at, "rd-step-at", step);
        }

        // Three to a line, or two to a line of four.
        void Stats(VisualElement parent, params (string value, string label)[] cells)
        {
            int per = cells.Length == 4 ? 2 : 3;
            VisualElement line = null;
            for (int i = 0; i < cells.Length; i++)
            {
                bool first = i % per == 0;
                if (first) line = Element("row rd-stat-line", parent);
                var cell = Element((i / per + i % per) % 2 == 0 ? "rd-stat" : "rd-stat rd-stat-next", line);   // a chessboard's squares
                Text(cells[i].value, "rd-stat-value", cell);
                Text(cells[i].label, "rd-stat-label", cell);
            }
        }

        // ---------- Pawn Rush ----------

        void RushDetail(MatchRecord r, MatchDetail d)
        {
            var middle = Element("rd-middle", recordDetail);
            var legs = Element("rd-col rd-col-wide", middle);
            Text(Loc.T("구간 기록"), "rd-title", legs);
            legs.EnableInClassList("rd-legs-seven", d.Legs.Count > 6);
            double end = r.Place > 0 && r.FinishSeconds >= 0 ? r.FinishSeconds : d.Duration;
            for (int i = 0; i < d.Legs.Count && i < 7; i++)
            {
                var leg = d.Legs[i];
                bool last = i == d.Legs.Count - 1;
                var row = Element("rd-leg", legs);
                Text((i + 1).ToString(), "rd-leg-n", row);
                var texts = Element("rd-leg-texts", row);
                Text(PawnRushSections.Words(Loc.T(leg.Name)), "rd-leg-name", texts);   // "국왕 알현실 B · 대성당": saved in the record by that name
                var notes = new List<string>();
                if (leg.Falls > 0) notes.Add(Loc.F("떨어짐 {0}", leg.Falls));
                foreach (var p in d.Promotions) if (p.Leg == leg.Name) notes.Add(Loc.F("승격: {0}", Loc.T(ChessPieces.Name(p.Piece))));
                if (last && r.Place > 0) notes.Add(Loc.F("{0}위 도착", r.Place));
                Text(notes.Count > 0 ? string.Join(", ", notes) : Loc.T("떨어짐 없음"), "rd-leg-note", texts);
                string to = last && end < 0 ? "" : " → " + MatchResult.Clock(d.LegEnd(i, end));
                Text(MatchResult.Clock(leg.At) + to, "rd-leg-time", row);
            }
            if (d.Legs.Count == 0) Text(Loc.T("구간 기록이 없습니다"), "rd-leg-note", legs);

            var mine = Element("rd-col rd-col-end", middle);
            Text(Loc.T("내 플레이"), "rd-title", mine);
            Stats(mine, (d.Falls.ToString(), Loc.T("떨어짐")), (d.Checkpoints.ToString(), Loc.T("체크포인트")), (d.Skills.ToString(), Loc.T("스킬")),
                  (d.Dives.ToString(), Loc.T("다이빙")), (d.Grabs.ToString(), Loc.T("잡기")), (d.Promotions.Count.ToString(), Loc.T("승격")));
            if (d.Players.Count > 0)
            {
                int ours = d.Players.Count(p => p.Ours && p.Place > 0), theirs = d.Players.Count(p => !p.Ours && p.Place > 0);
                var clincher = d.Players.FirstOrDefault(p => p.Name == d.Clincher && p.Place > 0);
                string decided = clincher == null ? "" : r.Result == RecordResult.Win ? "\n" + Loc.F("{0}의 {1} 도착으로 승리 결정", Shown(d, clincher), MatchResult.Clock(clincher.Seconds))
                                                    : "\n" + Loc.F("상대 {0}의 {1} 도착으로 결정", Shown(d, clincher), MatchResult.Clock(clincher.Seconds));
                var box = Text(Loc.F("우리 팀 {0}명, 상대 팀 {1}명 도착", ours, theirs) + decided, "rd-team-result", mine);
                MarkResult(box, r.Result);
            }

            if (d.Players.Count == 0) return;
            var bottom = Element("rd-bottom", recordDetail);
            foreach (bool ours in new[] { true, false })
            {
                var col = Element(ours ? "rd-col" : "rd-col rd-col-end", bottom);
                Text(ours ? (r.Result == RecordResult.Win ? Loc.T("우리 팀 승리") : Loc.T("우리 팀")) : r.Result == RecordResult.Loss ? Loc.T("상대 팀 승리") : Loc.T("상대 팀"), "rd-title", col);
                var grid = Element("rd-roster", col);
                foreach (var p in d.Players.Where(p => p.Ours == ours))
                {
                    var row = Element("rd-player" + (p.Self ? " rd-player-me" : ""), grid);
                    SetIcon(Element("rd-player-icon", row), p.Piece, ours ? 0 : 1);
                    var texts = Element("rd-player-texts", row);
                    KeepIn(Text(Shown(d, p), "rd-player-name", texts), 138f, 14f, 10f);
                    Text(p.Place > 0 ? Loc.F("{0}위 {1}", p.Place, MatchResult.Clock(p.Seconds)) : Loc.T("도착 못 함"), "rd-player-result", texts);
                }
            }
        }

        // ---------- Sword Fight ----------

        void SwordDetail(MatchRecord r, MatchDetail d)
        {
            var middle = Element("rd-middle", recordDetail);
            var chartCol = Element("rd-col rd-col-wide", middle);
            var title = Element("rd-chart-head", chartCol);
            Text(Loc.T("점수 흐름"), "rd-title rd-chart-title", title);
            Key(title, "rd-key-us", Loc.T("우리 팀"));
            Key(title, "rd-key-them", Loc.T("상대 팀"));
            Key(title, "rd-key-me", Loc.T("내가 떨어뜨림"));
            Key(title, "rd-key-fell", Loc.T("내가 떨어짐"));
            chartCol.Add(new ScoreChart(d));

            var mine = Element("rd-col rd-col-end", middle);
            Text(Loc.T("내 플레이"), "rd-title", mine);
            Stats(mine, (r.Knockouts.ToString(), Loc.T("떨어뜨림")), (r.Falls.ToString(), Loc.T("떨어짐")));
            // R1229: its three skills, in the order of their keys.
            var uses = new (string, string)[SwordSkillNames.Keys.Length];
            for (int i = 0; i < uses.Length; i++)
            {
                var slot = SwordSkillNames.Slot(r.Piece, i);
                int times = slot == SwordSlot.Third ? d.SwordT : slot == SwordSlot.Edge ? d.SwordE : d.SwordF;
                string key = SwordSkillNames.Keys[i];
                uses[i] = (times.ToString(), (key == SwordSkillNames.RightClick ? Loc.T(key) : key) + " " + Loc.T(SwordSkillNames.Name(r.Piece, slot)));
            }
            Stats(mine, uses);
            mine.ElementAt(mine.childCount - 1).AddToClassList("rd-stat-skills");   // a long key and name take two lines

            var bottom = Element("rd-bottom", recordDetail);
            var events = Element("rd-col rd-col-wide", bottom);
            Text(Loc.T("나와 관련된 장외"), "rd-title", events);
            var involved = d.Feed.Where(f => f.ByMe || f.OfMe).Take(6).ToList();
            foreach (var f in involved)
            {
                var row = Element("rd-event", events);
                Text(MatchResult.Clock(f.At), "rd-event-time", row);
                Element(f.ByMe ? "rd-event-dot rd-dot-me" : "rd-event-dot rd-dot-fell", row);
                string text = f.ByMe ? Loc.F("{0} 님을 떨어뜨림", Shown(d, f.Victim)) : string.IsNullOrEmpty(f.Credit) ? Loc.T("스스로 떨어짐") : Loc.F("{0} 님에게 떨어짐", Shown(d, f.Credit));
                Text(text, "rd-event-text", row);
                Text(f.ByMe || !string.IsNullOrEmpty(f.Credit) ? Loc.T(f.Cause) : "", "rd-event-cause", row);
            }
            if (involved.Count == 0) Text(Loc.T("떨어뜨리거나 떨어진 기록이 없습니다"), "rd-leg-note", events);

            var roster = Element("rd-col rd-col-end", bottom);
            var head = Element("rd-sword-row rd-sword-head", roster);
            Text(Loc.T("명단"), "rd-title rd-sword-who", head);
            KeepIn(Text(Loc.T("떨어뜨림"), "rd-sword-num rd-title", head), 66f, 13f, 11f);
            KeepIn(Text(Loc.T("떨어짐"), "rd-sword-num rd-title", head), 66f, 13f, 11f);
            foreach (var p in d.Players)
            {
                var row = Element("rd-sword-row" + (p.Self ? " rd-player-me" : p.Ours ? "" : " rd-player-them"), roster);
                var who = Element("rd-sword-who", row);
                SetIcon(Element("rd-player-icon", who), p.Piece, p.Ours ? 0 : 1);
                KeepIn(Text(Shown(d, p), "rd-player-name rd-sword-name", who), 138f, 14f, 10f);
                Text(p.Knockouts.ToString(), "rd-sword-num rd-sword-ko", row);
                Text(p.Falls.ToString(), "rd-sword-num", row);
            }
        }

        void Key(VisualElement parent, string mark, string text)
        {
            var key = Element("rd-key", parent);
            Element("rd-key-mark " + mark, key);
            Text(text, "rd-key-text", key);
        }

        // The score over the match: each side's score as steps, this player's knockouts in gold and falls in red.
        sealed class ScoreChart : VisualElement
        {
            static readonly Color Us = new Color(.98f, .95f, .9f), Them = new Color(.56f, .5f, .42f),
                Gold = new Color(.914f, .737f, .388f), Red = new Color(.91f, .502f, .424f), Line = new Color(.953f, .922f, .867f, .25f);
            readonly MatchDetail detail;
            readonly double length;
            readonly int top;

            public ScoreChart(MatchDetail d)
            {
                detail = d;
                length = Math.Max(1, d.Duration > 0 ? d.Duration : d.Feed.Count > 0 ? d.Feed.Max(f => f.At) : 1);
                top = Math.Max(10, Math.Max(d.Score(true), d.Score(false)));
                AddToClassList("rd-chart");
                pickingMode = PickingMode.Ignore;
                generateVisualContent += Draw;
                Axis("0", 0f, 1f, false); Axis(top.ToString(), 0f, 0f, false);
                Axis("0:00", 0f, 1f, true); Axis(MatchResult.Clock(length), 1f, 1f, true);
            }

            void Axis(string text, float x, float y, bool time)
            {
                var label = new Label(text) { pickingMode = PickingMode.Ignore };
                label.AddToClassList("rd-axis");
                label.style.position = Position.Absolute;
                if (time) { label.style.bottom = -16; if (x > .5f) label.style.right = 0; else label.style.left = 22; }
                else
                {
                    label.style.left = 0;
                    label.style.top = y > .5f ? new Length(100, LengthUnit.Percent) : new Length(0);
                    label.style.translate = new Translate(new Length(0), Length.Percent(-50));
                }
                Add(label);
            }

            void Draw(MeshGenerationContext context)
            {
                float w = layout.width, h = layout.height;
                if (float.IsNaN(w) || w < 40f || h < 20f) return;
                const float left = 22f;
                float X(double t) => left + (float)(Math.Max(0, Math.Min(length, t)) / length) * (w - left - 4f);
                float Y(int s) => h - 2f - (float)s / top * (h - 8f);
                var p = context.painter2D;
                p.lineWidth = 1f;
                p.strokeColor = Line;
                p.BeginPath(); p.MoveTo(new Vector2(left, Y(0))); p.LineTo(new Vector2(w - 4f, Y(0))); p.Stroke();
                foreach (bool ours in new[] { false, true })
                {
                    p.lineWidth = 2.5f;
                    p.strokeColor = ours ? Us : Them;
                    p.BeginPath();
                    int s = 0;
                    p.MoveTo(new Vector2(X(0), Y(0)));
                    foreach (var f in detail.Feed.Where(f => f.Ours == ours).OrderBy(f => f.At))
                    {
                        p.LineTo(new Vector2(X(f.At), Y(s)));
                        s++;
                        p.LineTo(new Vector2(X(f.At), Y(s)));
                    }
                    p.LineTo(new Vector2(X(length), Y(s)));
                    p.Stroke();
                }
                int us = 0, them = 0;
                foreach (var f in detail.Feed.OrderBy(f => f.At))
                {
                    if (f.Ours) us++; else them++;
                    if (!f.ByMe && !f.OfMe) continue;
                    p.fillColor = f.ByMe ? Gold : Red;
                    p.BeginPath();
                    p.Arc(new Vector2(X(f.At), Y(f.Ours ? us : them)), 5f, 0f, 360f);
                    p.Fill();
                }
            }
        }
    }
}
