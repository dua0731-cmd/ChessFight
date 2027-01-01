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
        bool teamThrough;    // this team's game is cleared or its gate open: the card and the rule go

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
            // R1236: cleared, its gate still waiting for the team on the gold pad: nothing more to do in the game (RulesLine says where to go).
            if (station.Game != null && station.Game.Completed) return null;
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
            teamThrough = false;
            if (inside && stations != null)
                foreach (var station in stations)
                    if (station != null && station.Team == hintTeam && ((station.Gate != null && station.Gate.IsOpen) || (station.Game != null && station.Game.Completed))) teamThrough = true;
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

        // R1010 (user 12-05 on the HUD canvas "A안 3차": "미니게임은 지금 처럼 미니 게임 흑팀 백팀 구분 할 수 있도록"): the card
        // keeps telling the two teams' sides apart. R1185 (dy 12-28): the card and the one-line rule are HudCards', in wood.
        // Laid out on the canvas's 1280 x 720 (HudGlass.Scale).
        void OnGUI()
        {
            if (Event.current.type != EventType.Repaint || LoadingScreenView.Showing) return;
            float s = HudGlass.Scale;
            var previous = GUI.color;
            if (showBrief && !teamThrough) Briefing(s);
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
            float size = 12f * s, edge = 5f * s;
            float tagW = Mathf.Max(54f * s, HudGlass.Width(teamName, font, size, true) + 16f * s);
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
            float h = 27f * s;
            var box = new Rect((Screen.width - need) * .5f, HudRows.Up("way", HudRows.Way, 76f * s, h, need), need, h);
            HudGlass.Dusk(box, 6f * s, 3f * s, .4f);
            HudGlass.Board(box, s, Arena.TeamColor(hintTeam, true));
            HudGlass.Text(new Rect(box.x + edge, box.y, tagW, h), teamName, font, size, HudGlass.Amber, TextAnchor.MiddleCenter, true);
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
        // the team's game is cleared (R1236; until then to its gate's opening).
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
            // the card (R1185: HudCards'), smaller whole on a narrow screen, under the course's row
            float u = Mathf.Min(s, HudRows.TopRoom / HudCards.BriefWide);
            int left = OnLeft(Teams.White) ? Teams.White : Teams.Black;
            var card = new HudCards.Brief
            {
                Place = Loc.T(PlaceName()), Title = title, How = how[0], More = how.Length > 1 ? how[1] : null,
                Left = HalfOf(left, true), Right = HalfOf(1 - left, false), Time = Mathf.Clamp01(1f - since / BriefSeconds)
            };
            float tall = HudCards.Tall(card, u);
            HudCards.Draw(card, new Rect((Screen.width - HudCards.BriefWide * u) * .5f, HudRows.Down("rule", HudRows.Rule, 84f * s, tall), HudCards.BriefWide * u, tall), u);
        }

        // Whose side is which, in the order they stand seen from the entrance: mine on the ivory half.
        HudCards.Half HalfOf(int team, bool left)
        {
            string where = PawnRushMissions.Shared(game)
                ? Loc.T(team == Teams.White ? "가운데 공용 판의 밝은 칸" : "가운데 공용 판의 어두운 칸")
                : Loc.T(left ? "입구에서 왼쪽 진영" : "입구에서 오른쪽 진영") + ", " + Loc.T(team == Teams.White ? "청록색" : "주황색");
            return new HudCards.Half { Mine = team == hintTeam, Team = team == Teams.Black ? 1 : 0, Name = Loc.T(team == hintTeam ? "우리 팀" : "상대 팀"), Where = where, Lane = Arena.TeamColor(team, true) };
        }

        // After the card: the rule in one line, kept in sight - the game in gold, what to do, and both teams' counts where the
        // game has one (R687: pieces taken, towers rung ...).
        void RuleStrip(float s, string title, string what)
        {
            var task = new HudCards.Task { Title = title, What = what, MyTeam = hintTeam == Teams.Black ? 1 : 0 };
            if (stations != null)
                foreach (var station in stations)
                    if (station != null && station.Game is IProgressCount counted && counted.Total > 0)
                    {
                        if (station.Team == hintTeam) task.Ours = counted.Done;
                        else task.Theirs = counted.Done;
                        task.Of = Mathf.Max(task.Of, counted.Total);
                    }
            float room = HudRows.TopRoom;
            var size = HudCards.Size(task, s, room);
            HudCards.Draw(task, new Rect((Screen.width - size.x) * .5f, HudRows.Down("rule", HudRows.Rule, 84f * s, size.y), size.x, size.y), s, room);
        }
    }
}
