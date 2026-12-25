using System;
using System.Collections.Generic;
using System.Linq;
using ChessFight.Network;
using UnityEngine;
using UnityEngine.UIElements;

namespace ChessFight.Game
{
    // R1157 (the user 2026-12-23, draft "1-A"): how the result screen looks - the lobby's: flat walnut cards with a thin edge, cream for
    // my own side, gold for what matters, slanted bold titles, Exo 2 figures, the lobby's buttons (PawnRushResultHud.uss .fb,
    // SlantPlate). What moves and when is in PawnRushResultHud.cs.
    //
    // The buttons (StepButtons, RematchView): 다시 매칭 is in the place it always had and really looks for the next match now. For a
    // party's member it is off (its leader presses it), while matchmaking is stopped it is off with the time left beside it, and a
    // room a player made has only 방으로.
    public sealed partial class PawnRushResultHud
    {
        static readonly Color White = Hex(0xFFF7EA), Soft = Hex(0xD6BE96), GoldText = Hex(0xE9BC63), Gold = Hex(0xD1A24A), Walnut = Hex(0x2B1E15, .97f),
            Dark = Hex(0x1F1711, .97f), Well = Hex(0x180F0A), Edge = Hex(0x5C4530), Cream = Hex(0xF9E2B2), Ink = Hex(0x361F11), InkSoft = Hex(0x624226),
            Warn = Hex(0xFFBEB0);

        // ---------- small parts ----------

        static void Round(VisualElement e, float radius) =>
            e.style.borderTopLeftRadius = e.style.borderTopRightRadius = e.style.borderBottomLeftRadius = e.style.borderBottomRightRadius = radius;

        static VisualElement Card(Color fill, Color edge, float radius = 4f)
        {
            var e = new VisualElement { pickingMode = PickingMode.Ignore };
            e.style.backgroundColor = fill;
            Border(e, 1f, edge);
            Round(e, radius);
            return e;
        }

        // Bold and leaning, as the lobby's titles.
        static Label Lean(string text, float size, Color color)
        {
            var label = Text(text, size, color);
            label.style.unityFontStyleAndWeight = FontStyle.BoldAndItalic;
            return label;
        }

        // Places and scores, in the title's figures.
        static Label Figure(string text, float size, Color color)
        {
            var label = Text(text, size, color);
            if (RuntimePanels.TitleFont != null) label.style.unityFont = RuntimePanels.TitleFont;
            return label;
        }

        // R750: a translated team name longer than four letters ("White team") gives way to the colour's own name ("White").
        static string ShortTeam(int team)
        {
            string name = TeamName(team);
            return name.Length <= 4 ? name : team == 0 ? Loc.T("백") : Loc.T("흑");
        }

        // A player's name, mine with (나).
        static string Mine(ResultPlayer player) => player.Self ? player.Name + " (" + Loc.T("나") + ")" : player.Name;

        static string TeamName(int team) => team == 0 ? Loc.T("백팀") : Loc.T("흑팀");

        static VisualElement Piece(PieceKind kind, int team, Color under) => new ChessGlyphs.PieceMark(kind, team == 0, under);

        // The lobby's flat button; `lean`: with its sides leaning (SlantPlate).
        Button Press(string text, string look, bool lean, float w, float h, float size, Action onClick)
        {
            var button = new Button { focusable = false };
            button.AddToClassList("fb");
            button.AddToClassList(look);
            button.style.minWidth = w;
            button.style.height = h;
            button.style.paddingLeft = button.style.paddingRight = 20;
            var words = new Label(text) { pickingMode = PickingMode.Ignore, name = "words" };
            words.AddToClassList("fb-text");
            words.style.fontSize = size;
            words.style.unityFontStyleAndWeight = lean && look == "fb-gold" ? FontStyle.BoldAndItalic : FontStyle.Bold;
            button.Add(words);
            if (lean) SlantPlate.On(button);
            button.clicked += onClick;
            actions[button] = () => { if (button.enabledInHierarchy) onClick(); };
            return button;
        }

        // ---------- along the top: the finish order, a card for each who finished ----------

        // Up to five stand in a row; more (a Sword Fight has up to eight) in two rows of lower cards, so the names stay whole.
        float ribbonHalf;

        void BuildRibbon(List<FinishLine> order, int need)
        {
            tick = new VisualElement { pickingMode = PickingMode.Ignore };
            Abs(tick, 24, 16, 1232, 58);
            tick.style.opacity = 0;
            Stage(false).Add(tick);
            bool low = order.Count > 5;
            int row = low ? (order.Count + 1) / 2 : order.Count;
            // (six in a row, when a whole 6 대 6 came in, only fit as narrower cards)
            float gap = row > 5 ? 8f : 10f, w = Mathf.Min(212f, (1232f - gap * (row - 1)) / Mathf.Max(1, row)), h = low ? 45f : 58f;
            ribbonHalf = (w * row + gap * (row - 1)) * .5f;
            for (int i = 0; i < order.Count; i++)
            {
                int line = i / row, inLine = Mathf.Min(row, order.Count - line * row);
                float left = 616f - (w * inLine + gap * (inLine - 1)) * .5f;
                var card = FinishCard(order[i], w, h, low);
                Abs(card, left + (i % row) * (w + gap), line * (h + 6f), w, h);
                card.style.opacity = 0;
                card.style.transformOrigin = new TransformOrigin(Length.Percent(50), Length.Percent(50));
                tick.Add(card);
                chips.Add((card, ChipAt(i)));
            }
        }

        // The performance line (settings: FPS, 핑, 패킷 손실) is at the top right on every screen: cards that reach it go under it.
        float RibbonDrop()
        {
            float wide = screen.layout.width;
            if (!PerfLine.Shown || !(wide > 0f)) return 0f;
            float pixels = Screen.width / wide;
            return Screen.width * .5f + (ribbonHalf + 6f) * pixels > PerfLine.Left ? PerfLine.Drop / pixels - 6f : 0f;
        }

        // "3 [piece] 이름 / 백팀     3:52", Sword Fight "흑팀  장외 4": mine cream; the one who decided it says so in place of its team.
        VisualElement FinishCard(FinishLine line, float w, float h, bool low)
        {
            var player = line.Player;
            bool me = player.Self, tight = w < 210f;
            float side = tight ? 8f : 11f, clock = sword ? 0f : tight ? 40f : 46f;
            float number = (low ? 15f : 17f) + (line.Place > 9 ? 7f : 0f), mark = tight ? 22f : low ? 24f : 26f, after = tight ? 5f : 8f;
            var card = Card(me ? Cream : Walnut, me ? GoldText : Edge);
            card.style.flexDirection = FlexDirection.Row;
            card.style.alignItems = Align.Center;
            card.style.paddingLeft = side - 1f; card.style.paddingRight = side;
            var place = Figure(line.Place.ToString(), low ? 19f : 22f, me ? Ink : GoldText);
            place.style.width = number;
            place.style.flexShrink = 0;
            card.Add(place);
            var piece = Piece(player.Piece, player.Team, me ? Cream : Walnut);
            piece.style.width = mark; piece.style.height = low ? 32 : 38; piece.style.marginLeft = 5; piece.style.marginRight = after;
            piece.style.flexShrink = 0;
            card.Add(piece);
            float room = w - 2f - (side * 2f - 1f) - (number + 5f + mark + after) - clock;
            var who = new VisualElement { pickingMode = PickingMode.Ignore };
            who.style.width = room;
            who.style.flexShrink = 0;
            who.Add(Fitted(Mine(player), low ? 15f : 16f, me ? Ink : White, room));
            string said = line.Clinched ? (sword ? Loc.T("최고의 기물") : Loc.T("승리 확정")) : TeamName(player.Team);
            var tone = me ? InkSoft : line.Clinched ? GoldText : Soft;
            VisualElement small;
            if (sword)
            {
                // (the two shrink together, so the count is never the part that is cut)
                small = Row();
                small.style.alignSelf = Align.FlexStart;
                small.style.flexShrink = 0;
                var first = Text(said, 13f, tone, true);
                first.style.marginRight = 11;
                small.Add(first);
                small.Add(Text(Loc.F("장외 {0}", player.Knockouts), 13f, tone, true));
                foreach (var part in small.Children()) part.style.flexShrink = 0;
                NetworkHudView.KeepRowIn(small, room);
            }
            else small = Fitted(said, 13f, tone, room);
            small.style.marginTop = low ? 0 : 1;
            who.Add(small);
            card.Add(who);
            if (!sword)
            {
                var at = Text(MatchResult.Clock(player.FinishSeconds), tight ? 15f : 16f, me ? Ink : White, true);
                at.style.position = Position.Absolute;
                at.style.right = side; at.style.top = 0; at.style.bottom = 0;
                at.style.unityTextAlign = TextAnchor.MiddleRight;
                card.Add(at);
            }
            return card;
        }

        // A line that grows smaller for its room, and is cut only when that is not enough.
        static Label Fitted(string text, float size, Color color, float room)
        {
            var label = Text(text, size, color, true);
            label.style.width = room;
            label.style.overflow = Overflow.Hidden;
            label.style.textOverflow = TextOverflow.Ellipsis;
            NetworkHudView.KeepIn(label, room, size, Mathf.Max(11f, size - 4f));
            return label;
        }

        // ---------- the scoreboard ----------

        const float Half = 342f, Middle = 114f, BarTall = 62f;   // (the bar's own edge is one more on every side)

        void BuildScoreboard(MatchResult result, List<FinishLine> order, int myTeam, int need, int winner)
        {
            sb = new VisualElement { pickingMode = PickingMode.Ignore };
            Abs(sb, 240, 532, 800, 110);
            sb.style.opacity = 0;
            Stage(true).Add(sb);
            string winName = winner == 0 ? "백팀" : "흑팀";
            sub = Text(sword ? (winner < 0 ? Loc.F("무승부 {0} : {1}", result.Score[0], result.Score[1])
                                           : Loc.F("{0} 승리, 장외 {1} : {2}", Loc.T(winName), result.Score[0], result.Score[1]))
                       : winner < 0 ? Loc.T("두 팀 모두 결승 인원을 채우지 못했습니다")
                       : Loc.F("{0} {1}명이 먼저 결승선을 넘었습니다", Loc.T(winName), need), 18f, White, true);
            Abs(sub, -100, 0, 1000, 28);
            sub.style.unityTextAlign = TextAnchor.MiddleCenter;
            sub.style.textShadow = new TextShadow { offset = new Vector2(0, 2), blurRadius = 5, color = Rgba(0, 0, 0, .9f) };
            sub.style.opacity = 0;
            sb.Add(sub);

            var bar = Card(Walnut, GoldText);
            Abs(bar, 0, 46, 800, BarTall + 2f);
            bar.style.overflow = Overflow.Hidden;
            sb.Add(bar);
            for (int team = 0; team < 2; team++) bar.Add(TeamHalf(result, order, team, myTeam, need, winner));

            var mid = new VisualElement { pickingMode = PickingMode.Ignore };
            Abs(mid, Half, 0, Middle, BarTall);
            mid.style.backgroundColor = Well;
            mid.style.alignItems = Align.Center;
            mid.style.justifyContent = Justify.Center;
            mid.Add(Text(Loc.T("경기 시간"), 13f, Soft, true));
            mid.Add(Text(MatchResult.Clock(result.MatchSeconds), 22f, White, true));
            bar.Add(mid);

            if (winner >= 0)
            {
                wonLine = new VisualElement { pickingMode = PickingMode.Ignore };
                Abs(wonLine, winner == 0 ? 0 : Half + Middle, BarTall - 3f, Half, 3f);
                wonLine.style.backgroundColor = Gold;
                wonLine.style.transformOrigin = new TransformOrigin(Length.Percent(winner == 0 ? 0 : 100), Length.Percent(50));
                wonLine.style.scale = new Scale(new Vector2(0f, 1f));
                bar.Add(wonLine);
            }
        }

        // A team's side, from its outer edge in: its name and whose it is, its slots, its score. Mine is cream.
        VisualElement TeamHalf(MatchResult result, List<FinishLine> order, int team, int myTeam, int need, int winner)
        {
            bool left = team == 0, mine = team == myTeam, lost = winner >= 0 && team != winner;
            var half = new VisualElement { pickingMode = PickingMode.Ignore };
            Abs(half, left ? 0 : Half + Middle, 0, Half, BarTall);
            if (mine) half.style.backgroundColor = Cream;
            // what is on it, apart from its colour (it pales on the losers')
            var on = new VisualElement { pickingMode = PickingMode.Ignore };
            Abs(on, 0, 0, Half, BarTall);
            half.Add(on);
            if (lost) lostParts.Add(on);

            var names = new VisualElement { pickingMode = PickingMode.Ignore };
            Abs(names, left ? 18 : Half - 18 - 94, 0, 94, BarTall);
            names.style.justifyContent = Justify.Center;
            names.style.alignItems = left ? Align.FlexStart : Align.FlexEnd;
            var called = Lean(ShortTeam(team), 20f, mine ? Ink : White);
            var whose = Text(mine ? Loc.T("우리 팀") : Loc.T("상대 팀"), 13f, mine ? InkSoft : Soft, true);
            NetworkHudView.KeepIn(called, 86f, 20f, 14f);
            NetworkHudView.KeepIn(whose, 86f, 13f, 10.5f);
            names.Add(called);
            names.Add(whose);
            on.Add(names);

            var fin = order.Where(o => o.Player.Team == team).Take(need).ToList();
            // R1109: Sword Fight's slots also hold the side's players who caused no fall, after the ones who did.
            if (sword)
                foreach (var p in result.NotFinished(team))
                    if (fin.Count < need) fin.Add(new FinishLine(p, 0, 0, false, false));
            // (R1109: a Sword Fight's score may have two figures; both sides then keep the wider place for it)
            bool two = sword && Mathf.Max(result.GoalCount(0), result.GoalCount(1)) >= 10;
            float slotsFrom = two ? 108f : 114f, slotsRoom = two ? 152f : 168f;
            float gap = need > 4 ? 4f : 6f, size = Mathf.Min(40f, Mathf.Floor((slotsRoom - gap * (need - 1)) / need));
            float used = size * need + gap * (need - 1), at = slotsFrom + (slotsRoom - used) * .5f;
            for (int k = 0; k < need; k++)
            {
                bool has = k < fin.Count;
                var fill = mine ? Hex(0x361F11, .14f) : Hex(0x000000, .22f);
                var slot = Card(fill, has ? (mine ? Hex(0xB48B4A) : GoldText) : mine ? Hex(0x624226, .55f) : Hex(0x8C7A66, .8f));
                float x = at + k * (size + gap);
                Abs(slot, left ? x : Half - x - size, (BarTall - size) * .5f, size, size);
                on.Add(slot);
                if (!has) continue;
                var piece = Piece(fin[k].Player.Piece, team, mine ? Hex(0xDFC696) : Hex(0x221811));
                piece.style.position = Position.Absolute;
                piece.style.left = piece.style.right = 1; piece.style.top = piece.style.bottom = 2;
                piece.style.transformOrigin = new TransformOrigin(Length.Percent(50), Length.Percent(50));
                piece.style.opacity = 0;
                slot.Add(piece);
                int turn = order.IndexOf(fin[k]);
                slots.Add((piece, turn >= 0 ? ChipAt(turn) : times[2]));
            }

            // the score: a reel of figures, each rolling in as a finisher counts
            int n = sword ? Mathf.Clamp(result.GoalCount(team), 0, 99) : Mathf.Min(result.GoalCount(team), fin.Count);
            float wide = two ? 62f : 32f;
            var reel = new VisualElement { pickingMode = PickingMode.Ignore };
            Abs(reel, left ? Half - 14 - wide : 14, 7, wide, 48);
            reel.style.overflow = Overflow.Hidden;
            on.Add(reel);
            for (int v = 0; v <= n; v++)
            {
                var figure = Figure(v.ToString(), two ? 42f : 44f, mine ? Ink : Soft);
                Abs(figure, 0, 0, wide, 48);
                figure.style.unityTextAlign = TextAnchor.MiddleCenter;
                figure.style.opacity = 0;
                reel.Add(figure);
                // R1109: Sword Fight's score rolls up by itself after the package comes in, one every 0.12 s.
                float inAt = sword ? times[2] + .12f * v : v == 0 ? times[2] : ChipAt(order.IndexOf(fin[v - 1]));
                float outAt = v < n ? (sword ? times[2] + .12f * (v + 1) : ChipAt(order.IndexOf(fin[v]))) : float.MaxValue;
                digits.Add((figure, inAt, outAt));
            }
            return half;
        }

        // ---------- the bar at the foot: who never arrived, the countdown, the buttons ----------

        VisualElement countFill, act;
        Label stopText;
        Button again, home, homeMain;
        RematchView buttonsFor;
        float buttonsAt;
        bool buttonsSet;

        // What 다시 매칭 can do now (PawnRushResultFlow.Rematch online; Ready in a preview). Asked four times a second.
        public Func<RematchView> Rematch;

        void BuildFoot(MatchResult result, int myTeam)
        {
            foot = new VisualElement { pickingMode = PickingMode.Ignore };
            foot.style.position = Position.Absolute;
            foot.style.left = 0; foot.style.right = 0; foot.style.bottom = 0;
            foot.style.height = 64;
            foot.style.backgroundColor = Dark;
            foot.style.opacity = 0;
            screen.Add(foot);
            var line = new VisualElement { pickingMode = PickingMode.Ignore };
            line.style.position = Position.Absolute;
            line.style.left = 0; line.style.right = 0; line.style.top = 0;
            line.style.height = 1;
            line.style.backgroundColor = Edge;
            foot.Add(line);
            countFill = new VisualElement { pickingMode = PickingMode.Ignore };
            Abs(countFill, 0, -1, 0, 3);
            countFill.style.backgroundColor = Gold;
            foot.Add(countFill);

            crawl = Row();
            Abs(crawl, 212, 0, 640, 64);
            crawl.style.overflow = Overflow.Hidden;
            var tag = Text(result.Sword ? Loc.T("장외 0") : Loc.T("미도착"), 13f, Soft, true);
            tag.style.paddingTop = tag.style.paddingBottom = 3;
            tag.style.paddingLeft = tag.style.paddingRight = 9;
            Border(tag, 1f, Edge);
            Round(tag, 3f);
            crawl.Add(tag);
            var missing = new[] { new MissingTeam(result.NotFinished(0), 0), new MissingTeam(result.NotFinished(1), 1) };
            foreach (var team in missing) crawl.Add(team.Group);
            crawl.Query<VisualElement>().ForEach(e => { if (e != crawl) e.style.flexShrink = 0f; });
            crawl.style.opacity = 0;
            foot.Add(crawl);

            act = Row();
            act.style.position = Position.Absolute;
            act.style.right = 24;
            act.style.top = 0;
            act.style.height = 64;
            foot.Add(act);
            // R750: the names end where the countdown and the buttons begin (they are wider in English): cut there, not under them.
            act.RegisterCallback<GeometryChangedEvent>(_ =>
            {
                float room = act.layout.x - 212f - 16f;
                if (!(room > 0f)) return;
                crawl.style.width = Mathf.Min(760f, room);
                WholeOnes();
            });
            crawl.RegisterCallback<GeometryChangedEvent>(_ => WholeOnes());

            // Names that would be cut off give way to how many they are: the other side's first, then mine.
            void WholeOnes()
            {
                float room = crawl.layout.width - tag.layout.width + 1f;
                if (!(room > 0f) || !missing[0].Measure() || !missing[1].Measure()) return;
                var mine = missing[myTeam == 1 ? 1 : 0]; var other = missing[myTeam == 1 ? 0 : 1];
                bool both = mine.Long + other.Long <= room, one = mine.Long + other.Short <= room;
                mine.Show(both || one);
                other.Show(both);
                other.Group.style.visibility = both || one || mine.Short + other.Short <= room ? Visibility.Visible : Visibility.Hidden;
            }
            stopText = Text("", 14f, Warn, true);
            stopText.style.marginRight = 18;
            act.Add(stopText);
            countText = Text("", 14f, Soft, true);
            countText.style.marginRight = 18;
            act.Add(countText);
            string back = PawnRushResultFlow.ToRoom && !preview ? Loc.T("방으로") : Loc.T("로비로");
            act.Add(home = Press(back, "fb-wood", true, 116f, 46f, 17f, () => Lobby?.Invoke()));
            home.style.marginRight = 8;
            act.Add(again = Press(Loc.T("다시 매칭"), "fb-gold", true, 184f, 46f, 20f, () => Requeue?.Invoke()));
            again.AddToClassList(MenuSound.SoundClass(MenuSound.Kind.MatchStart));
            // where there is no 다시 매칭, the way back is the main one
            act.Add(homeMain = Press(back, "fb-gold", true, 184f, 46f, 20f, () => Lobby?.Invoke()));
            buttonsSet = false;
            StepButtons(Time.unscaledTime);
        }

        // "백팀 오프닝, 캐슬링", me first and in gold, and how many more past two; in short "백팀 4명".
        sealed class MissingTeam
        {
            public readonly VisualElement Group = Row();
            public float Long, Short;
            readonly VisualElement names = Row();
            readonly Label count;

            public MissingTeam(List<ResultPlayer> players, int team)
            {
                Group.style.marginLeft = team == 0 ? 14 : 18;
                var name = Text(ShortTeam(team), 14f, White, true);
                name.style.marginRight = 6;
                Group.Add(name);
                Group.Add(names);
                // (the bare number where the word for them is long, or has another form for one)
                count = Text(players.Count == 0 ? Loc.T("없음") : Loc.Lang == "en" || Loc.Lang == "ru" ? players.Count.ToString() : Loc.F("{0}명", players.Count), 14f, Soft);
                Group.Add(count);
                var shown = players.OrderByDescending(p => p.Self).Take(players.Count == 3 ? 3 : 2).ToList();
                if (shown.Count == 0) names.Add(Text(Loc.T("없음"), 14f, Soft));
                for (int i = 0; i < shown.Count; i++)
                {
                    names.Add(Text(Mine(shown[i]), 14f, shown[i].Self ? GoldText : White, shown[i].Self));
                    if (i == shown.Count - 1) continue;
                    var comma = Text(",", 14f, White);
                    comma.style.marginRight = 5;
                    names.Add(comma);
                }
                if (players.Count <= shown.Count) return;
                var rest = Text(Loc.F("외 {0}명", players.Count - shown.Count), 14f, Soft);
                rest.style.marginLeft = 6;
                names.Add(rest);
            }

            // Both ways stand side by side until they are measured (the line cannot be seen yet).
            public bool Measure()
            {
                if (Long > 0f) return true;
                float all = Group.layout.width, a = names.layout.width, b = count.layout.width;
                if (!(all > 0f) || !(a > 0f) || !(b > 0f)) return false;
                all += Group.resolvedStyle.marginLeft;
                Long = all - b;
                Short = all - a;
                return true;
            }

            public void Show(bool whole)
            {
                names.style.display = whole ? DisplayStyle.Flex : DisplayStyle.None;
                count.style.display = whole ? DisplayStyle.None : DisplayStyle.Flex;
            }
        }

        // The countdown's gold line and words; the buttons as they are now.
        void StepFoot(float left, float now)
        {
            countFill.style.width = Length.Percent(100f * left / LobbySeconds);
            StepButtons(now);
            bool room = PawnRushResultFlow.ToRoom && !preview;
            string words = buttonsFor.State == RematchState.Going ? Loc.T("로비로 가서 바로 상대를 찾습니다")
                         : left > 0 ? Loc.F(room ? "{0}초 뒤 방으로" : "{0}초 뒤 로비로", Mathf.CeilToInt(left))
                         : preview ? Loc.T("미리보기라 여기서 멈춥니다") : room ? Loc.T("방으로 가는 중") : Loc.T("로비로 가는 중");
            if (countText.text != words) countText.text = words;
        }

        void StepButtons(float now)
        {
            if (buttonsSet && now < buttonsAt) return;
            buttonsAt = now + .25f;
            RematchView view;
            try { view = Rematch?.Invoke() ?? default; }
            catch (Exception e) { Debug.LogException(e); view = default; }
            if (buttonsSet && view.State == buttonsFor.State && view.Note == buttonsFor.Note) return;
            buttonsSet = true;
            buttonsFor = view;
            bool offered = view.State != RematchState.None;
            Show(again, offered);
            Show(home, offered);
            Show(homeMain, !offered);
            again.SetEnabled(view.State == RematchState.Ready);
            var words = again.Q<Label>("words");
            bool waits = view.State == RematchState.Waiting;
            words.text = waits ? Loc.T("파티장을 기다리는 중") : Loc.T("다시 매칭");
            words.style.fontSize = waits ? 16f : 20f;
            words.style.unityFontStyleAndWeight = view.State == RematchState.Ready ? FontStyle.BoldAndItalic : FontStyle.Bold;
            stopText.text = view.Note ?? "";
            Show(stopText, !string.IsNullOrEmpty(view.Note));

            static void Show(VisualElement e, bool on) => e.style.display = on ? DisplayStyle.Flex : DisplayStyle.None;
        }

        // 결과판 숨기기, at the bar's left end; it stays when the package goes (then 결과판 보기).
        void BuildHide()
        {
            hide = Press(Loc.T("결과판 숨기기"), "fb-wood", false, 168f, 42f, 15f, () => ToggleBoard?.Invoke());
            hide.style.position = Position.Absolute;
            hide.style.left = 24;
            hide.style.bottom = 11;
            hide.style.opacity = 0;
            hideText = hide.Q<Label>("words");
            screen.Add(hide);
        }

        // ---------- the 나 tag over my piece ----------

        void BuildTag()
        {
            metag = new VisualElement { pickingMode = PickingMode.Ignore };
            metag.style.position = Position.Absolute;
            metag.style.width = 37;
            metag.style.height = 36;
            var plate = new Shape((p, w, h) =>
            {
                Paint.Fill(p, new[] { V(5, 0), V(w, 0), V(w - 5, 28), V(0, 28) }, Cream);
                Paint.Fill(p, new[] { V(w / 2 - 6, 27.5f), V(w / 2 + 6, 27.5f), V(w / 2, 36) }, Cream);
            });
            Abs(plate, 0, 0, 37, 36);
            metag.Add(plate);
            var t = Text(Loc.T("나"), 16f, Ink, true);
            Abs(t, 0, 3, 37, 22);
            t.style.unityTextAlign = TextAnchor.MiddleCenter;
            metag.Add(t);
            metag.style.opacity = 0;
            screen.Add(metag);
        }

        // ---------- the result word ----------

        void BuildWord(int winner)
        {
            ttl = new VisualElement { pickingMode = PickingMode.Ignore };
            Abs(ttl, 340, 450, 600, 80);
            ttl.style.transformOrigin = new TransformOrigin(Length.Percent(50), Length.Percent(50));
            Stage(true).Add(ttl);
            ttlIn = new VisualElement { pickingMode = PickingMode.Ignore };
            Abs(ttlIn, 0, 0, 600, 80);
            ttlIn.style.transformOrigin = new TransformOrigin(Length.Percent(50), Length.Percent(50));
            ttl.Add(ttlIn);
            // (made at the size it is seen at when it comes in, twice what it docks at: sharp in both)
            const float Fine = 2f;
            var big = Lean(winner < 0 ? Loc.T("무승부") : win ? Loc.T("승리!") : Loc.T("패배"), 66f * Fine, win ? Cream : Soft);
            Abs(big, -300, -40, 600 * Fine, 80 * Fine);
            big.style.unityTextAlign = TextAnchor.MiddleCenter;
            big.style.textShadow = new TextShadow { offset = new Vector2(0, 2.5f * Fine), blurRadius = 4 * Fine, color = Rgba(0, 0, 0, .8f) };
            big.style.scale = new Scale(new Vector2(1f / Fine, 1f / Fine));
            word = new VisualElement { pickingMode = PickingMode.Ignore };
            Abs(word, 0, 0, 600, 80);
            word.style.transformOrigin = new TransformOrigin(Length.Percent(50), Length.Percent(50));
            word.Add(big);
            ttlIn.Add(word);
            ttl.style.opacity = 0;
        }

        // ---------- the score left while the package is hidden ----------

        void BuildMini(MatchResult result)
        {
            mini = Card(Walnut, Edge);
            mini.style.position = Position.Absolute;
            mini.style.left = 24;
            mini.style.top = 16;
            mini.style.height = 44;
            mini.style.flexDirection = FlexDirection.Row;
            mini.style.alignItems = Align.Center;
            mini.style.overflow = Overflow.Hidden;
            var badge = new VisualElement { pickingMode = PickingMode.Ignore };
            badge.style.alignSelf = Align.Stretch;
            badge.style.justifyContent = Justify.Center;
            badge.style.paddingLeft = badge.style.paddingRight = 14;
            badge.style.backgroundColor = win ? Cream : Well;
            badge.Add(Lean(result.WinningTeam < 0 ? Loc.T("무승부") : win ? Loc.T("승리!") : Loc.T("패배"), 20f, win ? Ink : Soft));
            mini.Add(badge);
            Add(TeamName(0), 16f, White, 14f);
            var score = Figure(result.GoalCount(0) + " : " + result.GoalCount(1), 22f, GoldText);
            score.style.marginLeft = 12;
            mini.Add(score);
            Add(TeamName(1), 16f, White, 12f).style.marginRight = 16;
            mini.style.opacity = 0;
            screen.Add(mini);

            Label Add(string text, float size, Color color, float gap)
            {
                var label = Text(text, size, color, true);
                label.style.marginLeft = gap;
                mini.Add(label);
                return label;
            }
        }
    }
}
