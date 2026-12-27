using ChessFight.Game;
using ChessFight.Gameplay;
using ChessFight.Network;
using UnityEngine;

namespace ChessFight.PawnRush
{
    public sealed partial class MiniGameSection
    {
        readonly MgCheckmate[] teamHunts = new MgCheckmate[2];
        string visibleHint;
        int hintTeam;
        // R679: the briefing card, from the moment this PC's pawn walks into the room
        const float BriefSeconds = 9f, BriefAgain = 20f;
        float briefAt = -100f, lastInside = -100f;
        bool teamGateOpen;

        // Left and right refer to the view from the entrance. In A both teams play the same board.
        public string DirectionHint(int team, Vector3 world)
        {
            if ((team != Teams.White && team != Teams.Black) || stations == null || stations.Length != 2) return null;
            var p = transform.InverseTransformPoint(world);
            if (p.z < -8f || p.z > 28.5f || Mathf.Abs(p.x) > (p.z < 0f ? 6.5f : 22.5f) || p.y < -2f || p.y > 20f) return null;
            var station = stations[0] != null && stations[0].Team == team ? stations[0] : stations[1];
            if (station == null || station.Team != team) return null;
            bool left = transform.InverseTransformPoint(station.transform.position).x < 0f;
            if (station.Gate != null && station.Gate.IsOpen) return Loc.T(left ? "입구 기준 왼쪽 출구가 열렸습니다" : "입구 기준 오른쪽 출구가 열렸습니다");
            if (game == PawnRushMissions.Paint)
                return Loc.T(team == Teams.White ? "중앙 공용 판에서 밝은 칸을 칠하세요" : "중앙 공용 판에서 어두운 칸을 칠하세요");
            if (p.z < 5.5f || Mathf.Abs(p.x) < 2f)
                return Loc.T(left ? "우리 팀 진영은 입구에서 왼쪽" : "우리 팀 진영은 입구에서 오른쪽");
            if ((p.x < 0f) != left)
                return Loc.T(left ? "상대 진영입니다. 우리 진영은 입구에서 왼쪽" : "상대 진영입니다. 우리 진영은 입구에서 오른쪽");
            return teamHunts[team] != null ? teamHunts[team].HuntHint : null;
        }

        // R679: is this team's station the one on the left, seen from the entrance (white's is, as built).
        bool OnLeft(int team)
        {
            if (stations == null) return team == Teams.White;
            foreach (var station in stations)
                if (station != null && station.Team == team) return transform.InverseTransformPoint(station.transform.position).x < 0f;
            return team == Teams.White;
        }

        void LateUpdate()
        {
            var driver = MiniGameBase.LocalDriver;
            var target = driver?.FollowTarget;
            hintTeam = MissionStation.LocalTeam;
            bool inside = target != null && InRoom(hintTeam, target.position);
            visibleHint = inside && !GameMenu.IsOpen ? DirectionHint(hintTeam, target.position) : null;
            if (StationPromotion.ChoosingFor(driver) != null) { visibleHint = null; inside = false; }
            if (GameMenu.IsOpen) inside = false;
            // R679: the card opens as the pawn walks in, and again if it comes back after a while away (a respawn
            // at the room's own checkpoint does not open it again)
            if (inside)
            {
                if (Time.time - lastInside > BriefAgain) briefAt = Time.time;
                lastInside = Time.time;
            }
            teamGateOpen = false;
            if (inside && stations != null)
                foreach (var station in stations)
                    if (station != null && station.Team == hintTeam && station.Gate != null && station.Gate.IsOpen) teamGateOpen = true;
            showBrief = inside;
        }

        bool showBrief;

        // The room's box, as DirectionHint's (from 8 m before the entrance to the gates' line).
        bool InRoom(int team, Vector3 world)
        {
            if ((team != Teams.White && team != Teams.Black) || stations == null || stations.Length != 2) return false;
            var p = transform.InverseTransformPoint(world);
            return !(p.z < -8f || p.z > 28.5f || Mathf.Abs(p.x) > (p.z < 0f ? 6.5f : 22.5f) || p.y < -2f || p.y > 20f);
        }

        // R1010 (user 12-05 on the HUD canvas "A안 3차": "미니게임은 지금 처럼 미니 게임 흑팀 백팀 구분 할 수 있도록 가운데
        // 정렬로", then "유니티에 넣어줘"): the card keeps what it says and is drawn in the lobby's glass, everything centred;
        // the way line and the one-line rule are glass boxes too. Laid out on the canvas's 1280 x 720 (HudGlass.Scale).
        void OnGUI()
        {
            if (Event.current.type != EventType.Repaint || LoadingScreenView.Showing) return;
            float s = HudGlass.Scale;
            var previous = GUI.color;
            if (showBrief && !teamGateOpen) Briefing(s);
            GUI.color = Color.white;
            if (visibleHint != null) WayLine(s);
            // R703: the flow rules' line (the other team is through: this gate opens by itself in so many seconds).
            // R704: or the team's count on its gather pad, shown to its players anywhere on the course.
            RulesLine(s, showBrief);
            GUI.color = previous;
        }

        // The way line at the bottom middle, over the stamina bar: the team's world colour on its left edge, the team's
        // name, the hint. R758 (user 11-22, English: "White team" folded into two lines): the box grows to what the words
        // need, on one line; past the screen the words get smaller.
        void WayLine(float s)
        {
            string teamName = Loc.T(hintTeam == Teams.White ? "백팀" : "흑팀");
            var font = HudGlass.Body;
            float size = 14f * s, edge = 4f * s;
            float tagW = Mathf.Max(62f * s, HudGlass.Width(teamName, font, size, true) + 14f * s);
            float textW = HudGlass.Width(visibleHint, font, size, true);
            float need = edge + tagW + textW + 20f * s, most = Screen.width - 8f;
            if (need > most)
            {
                float shrink = most / need;
                size *= shrink;
                tagW *= shrink;
                textW *= shrink;
                need = most;
            }
            float h = 30f * s;
            var box = new Rect((Screen.width - need) * .5f, HudRows.Up("way", HudRows.Way, 76f * s, h, need), need, h);
            HudGlass.Shadow(box, s, 6f, 2f, .35f);
            HudGlass.Box(box, s, HudGlass.Glass, HudGlass.Alpha(HudGlass.Kick, .45f));
            float line = Mathf.Max(1f, s);
            HudGlass.Round(new Rect(box.x + line, box.y + line, edge, h - 2f * line), Arena.TeamColor(hintTeam, true), 0f);
            HudGlass.Text(new Rect(box.x + edge, box.y, tagW, h), teamName, font, size, HudGlass.Ivory, TextAnchor.MiddleCenter, true);
            HudGlass.Text(new Rect(box.x + edge + tagW, box.y, textW + 4f, h), visibleHint, font, size, HudGlass.Ivory, TextAnchor.MiddleLeft, true);
        }

        // Where the mini-game stands, for its card: the court of the section before it (R1178), else its own room.
        string PlaceName()
        {
            var court = TryGetComponent<SectionCourtDock>(out var dock) ? dock.Layout : null;
            return court != null && !string.IsNullOrEmpty(court.place) ? court.place : MiniGameSectionBuilder.Names[game];
        }

        // R679 (the user after the 6 vs 6 test: "미니게임 설명 더 확실히 (흑 백 진영 구분 및 미니게임 방법)"): until now
        // a section round told a player only which way its lane was - the rule itself was never shown (the one-line
        // hints were course 01's). For BriefSeconds from walking in: a card at the top with the room, the game, what
        // to do (PawnRushMissions.HowTo) and which side is whose - white's lane and colour, black's lane and colour,
        // this player's own marked "우리 팀". After that the rule stays as one small line under the top edge until
        // the team's gate opens.
        // R682: under the standings strip when it is on screen (it takes the top middle). R1174: HudRows places it, and what
        // comes up meanwhile (the eagles' line, a skill's warning) stands under it.
        void Briefing(float s)
        {
            if (game < 0 || game >= PawnRushMissions.Count) return;
            float since = Time.time - briefAt;
            string[] how = Loc.T(PawnRushMissions.HowTo[game]).Split('\n');
            // R1174: while this player's fall notice is up the card is its one line, so there is room for both
            bool fell = PawnRushFallNotice.MineShowing, full = since < BriefSeconds && !fell;
            float alpha = fell ? 1f : full ? Mathf.Clamp01(since / .25f) * Mathf.Clamp01((BriefSeconds - since) / .5f) : Mathf.Clamp01((since - BriefSeconds) / .4f);
            string title = Loc.T(PawnRushMissions.Names[game]).Substring(2);
            GUI.color = new Color(1f, 1f, 1f, alpha);
            if (!full)
            {
                RuleStrip(s, title, how[0]);
                return;
            }
            // the card: 512 wide on the canvas (narrower screens shrink it whole), under the standings strip
            float u = Mathf.Min(s, HudRows.TopRoom / 512f);
            bool two = how.Length > 1;
            // R1174: a line too long for the card in the language shown goes on a second row, and the card grows by it
            float size1 = 14f * u, size2 = 13f * u, room = 480f * u;
            var rows1 = HudRows.Words(how[0], room, ref size1, out _);
            var rows2 = two ? HudRows.Words(how[1], room, ref size2, out _, false) : null;
            float tall1 = HudRows.Tall(rows1, size1, 20f * u), tall2 = two ? HudRows.Tall(rows2, size2, 19f * u) : 0f;
            float more = tall1 - 20f * u + (two ? tall2 - 19f * u : 0f), height = (two ? 178f : 156f) * u + more;
            var card = new Rect((Screen.width - 512f * u) * .5f, HudRows.Down("rule", HudRows.Rule, 64f * s, height), 512f * u, height);
            HudGlass.Shadow(card, u, 12f, 6f, .5f);
            HudGlass.Box(card, u);
            // the room (a gold kicker), the game, what to do
            HudGlass.Kicker(new Rect(card.x, card.y + 10f * u, card.width, 16f * u), Loc.T(PlaceName()), 11f * u, HudGlass.Kick, 2f * u,
                            TextAnchor.MiddleCenter);
            HudGlass.Text(new Rect(card.x, card.y + 29f * u, card.width, 30f * u), title, HudGlass.Display(title), 26f * u, HudGlass.Ivory);
            var body = new Rect(card.x + 16f * u, card.y + 62f * u, room, tall1);
            HudRows.Draw(body, rows1, size1, HudGlass.Ivory);
            if (two) HudRows.Draw(new Rect(body.x, body.yMax + 3f * u, room, tall2), rows2, size2, HudGlass.Alpha(HudGlass.Ivory, .8f), TextAnchor.MiddleCenter, false);
            // whose side is which: white's chip and black's, in the order they stand seen from the entrance; mine in its
            // colour's full edge with a gold "우리 팀" tag, the other fainter with "상대 팀"
            bool shared = PawnRushMissions.Shared(game);
            int leftTeam = OnLeft(Teams.White) ? Teams.White : Teams.Black;
            float gap = 10f * u, chipW = 232f * u, chipH = 48f * u, cy = card.y + (two ? 116f : 94f) * u + more;
            float x0 = card.center.x - chipW - gap * .5f;
            for (int side = 0; side < 2; side++)
            {
                int team = side == 0 ? leftTeam : 1 - leftTeam;
                bool mine = team == hintTeam;
                var chip = new Rect(x0 + side * (chipW + gap), cy, chipW, chipH);
                var colour = Arena.TeamColor(team, true);
                float dim = mine ? 1f : .85f;
                HudGlass.Round(chip, HudGlass.Alpha(colour, mine ? .14f : .07f), 3f * u);
                HudGlass.Round(chip, HudGlass.Alpha(colour, mine ? 1f : .6f), 3f * u, (mine ? 2f : 1f) * u);
                string name = Loc.T(team == Teams.White ? "백팀" : "흑팀"), tag = Loc.T(mine ? "우리 팀" : "상대 팀");
                float nameW = HudGlass.Width(name, HudGlass.Body, 14f * u, true), tagW = HudGlass.Width(tag, HudGlass.Body, 10f * u, true) + 12f * u;
                float lx = chip.center.x - (nameW + 6f * u + tagW) * .5f, ly = chip.y + 5f * u;
                HudGlass.Text(new Rect(lx, ly, nameW + 2f, 20f * u), name, HudGlass.Body, 14f * u, HudGlass.Alpha(HudGlass.Ivory, dim), TextAnchor.MiddleLeft, true);
                var pill = new Rect(lx + nameW + 6f * u, ly + 2.5f * u, tagW, 15f * u);
                HudGlass.Pill(pill, mine ? HudGlass.Gold : new Color(243 / 255f, 235 / 255f, 221 / 255f, .14f * dim));
                HudGlass.Text(pill, tag, HudGlass.Body, 10f * u, mine ? HudGlass.Dark : HudGlass.Alpha(HudGlass.Ivory, .75f * dim), TextAnchor.MiddleCenter, true);
                string where = shared
                    ? Loc.T(team == Teams.White ? "가운데 공용 판의 밝은 칸" : "가운데 공용 판의 어두운 칸")
                    : Loc.T(side == 0 ? "입구에서 왼쪽 진영" : "입구에서 오른쪽 진영") + ", " + Loc.T(team == Teams.White ? "청록색" : "주황색");
                float whereSize = 11f * u, whereW = HudGlass.Width(where, HudGlass.Body, whereSize);
                if (whereW > chipW - 10f * u) whereSize = Mathf.Floor(whereSize * (chipW - 10f * u) / whereW);
                HudGlass.Text(new Rect(chip.x, chip.y + 27f * u, chip.width, 16f * u), where, HudGlass.Body, whereSize,
                              HudGlass.Alpha(HudGlass.Ivory, (mine ? .85f : .7f) * dim), TextAnchor.MiddleCenter);
            }
        }

        // After the card: the rule in one line, kept in sight - the game in gold, what to do, and the count where the game
        // has one (R687: pieces taken, towers rung ... "6개 중 3개").
        void RuleStrip(float s, string title, string what)
        {
            string rest = "    " + what;
            if (stations != null)
                foreach (var station in stations)
                    if (station != null && station.Team == hintTeam && station.Game is IProgressCount counted && counted.Total > 0)
                        rest += "  (" + Loc.F("{1}개 중 {0}개", counted.Done, counted.Total) + ")";
            var titleFont = HudGlass.Display(title);
            float tw = HudGlass.Width(title, titleFont, 15f * s), rw = HudGlass.Width(rest, HudGlass.Body, 14f * s, true);
            float w = tw + rw + 32f * s, h = 30f * s, most = HudRows.TopRoom;
            if (w > most)
            {
                // R1174: no room for both on one row (a long rule, a narrow window): the game over its rule
                float size = 14f * s;
                var rows = HudRows.Words(rest.Trim(), most - 32f * s, ref size, out float wide);
                w = Mathf.Max(tw, wide) + 32f * s;
                h = 26f * s + HudRows.Tall(rows, size, 24f * s);
                var tall = new Rect((Screen.width - w) * .5f, HudRows.Down("rule", HudRows.Rule, 64f * s, h), w, h);
                HudGlass.Shadow(tall, s, 6f, 2f, .35f);
                HudGlass.Box(tall, s);
                HudGlass.Text(new Rect(tall.x, tall.y + 5f * s, w, 21f * s), title, titleFont, 15f * s, HudGlass.GoldText);
                HudRows.Draw(new Rect(tall.x, tall.y + 25f * s, w, h - 27f * s), rows, size, HudGlass.Ivory);
                return;
            }
            var box = new Rect((Screen.width - w) * .5f, HudRows.Down("rule", HudRows.Rule, 64f * s, h), w, h);
            HudGlass.Shadow(box, s, 6f, 2f, .35f);
            HudGlass.Box(box, s);
            float x = box.x + 16f * s;
            HudGlass.Text(new Rect(x, box.y, tw + 2f, h), title, titleFont, 15f * s, HudGlass.GoldText, TextAnchor.MiddleLeft);
            HudGlass.Text(new Rect(x + tw, box.y, rw + 4f, h), rest, HudGlass.Body, 14f * s, HudGlass.Ivory, TextAnchor.MiddleLeft, true);
        }
    }
}
