using System.Collections.Generic;
using ChessFight.Game;
using ChessFight.Gameplay;
using ChessFight.Network;
using UnityEngine;

namespace ChessFight.PawnRush
{
    // R682 (the user after the 6 vs 6 test, 11-16: "현재 순위 실시간 표시", "코스 진행도 표시"; the mock-up
    // Docs/PawnRush/Mockups/R681_RankProgressHud.svg, version B chosen): the match's standings.
    //
    //   the strip   at the top middle - this PC's rank ("6위 / 12"), the round's sections as a track of two lanes
    //               (white team above, black below; a dot a racer, this PC's own larger with a brass ring and a
    //               marker over it; a mini-game's segment framed in brass and filled by each team's progress), the
    //               crown platform's count (which until now was CrownFinish's long box in this place)
    //   the list    at the top right - the first five racers and this PC's own
    //
    // Where a racer is: the section its pawn stands in (PawnRushRound.SectionAt) and how far along that section's
    // ProgressPath it is; in a mini-game its team's progress there (1 once its gate is open). Between two sections
    // (a corridor, a fall under the floor) it keeps the last section it was seen in. The racers are the finish's
    // (CrownFinish.Runners: the match link's or the playtest's). Nothing is sent - every PC has the pawns' places and
    // the stations' progress - and the arithmetic is Core PawnRushStandings.
    //
    // Drawn as the mock-up at 1280 x 720, scaled by the screen's height; the strip stays in the middle, the list on
    // the right edge, and under the strip where a narrow screen leaves no room beside it.
    //
    // R1010 (user 12-05, the HUD canvas "A안 3차": "A로 해주고 폰러는 네모 박스로", then "유니티에 넣어줘"): the lobby's
    // smoked glass in square boxes (HudGlass). The strip: the rank in the display face (gold at 1st), "/ 12"; my team's
    // lane on top, sky, the other's under it, rose, each marked with its side's pawn; the section names under the lanes,
    // the mini-games' in gold; the crown and each side's count on the platform. The list: a gold kicker, then a line a
    // racer - rank, a tick of the side's colour, the piece's icon, the name - mine on gold with a "나" tag, a "⋮" over it
    // when racers are skipped.
    [DisallowMultipleComponent]
    public sealed class PawnRushStandingsHud : MonoBehaviour
    {
        /// <summary>The strip is on screen, and its lower edge in screen pixels (the mini-game briefing and the finish's
        /// notes go under it).</summary>
        public static bool Showing { get; private set; }
        public static float Bottom { get; private set; }

        /// <summary>R1160: the player a spectator watches (the match link sets it): its line is marked as this PC's own is, with
        /// "관전 중" for "나". Only without an own racer.</summary>
        public static ICharacterDriver Watched;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Watched = null;

        const int MaxRacers = 24, ListLines = 6;
        const float Refresh = .1f, DotSpeed = .7f;

        sealed class Segment
        {
            public PawnRushSection Section;
            public MiniGameSection Mini;
            public readonly List<Vector3>[] Path = new List<Vector3>[2];
            public readonly float[] Length = new float[2], TeamProgress = new float[2];
            public string Label;
        }

        sealed class Racer
        {
            public CrownFinish.Runner Runner;
            public int Section;
            public float Through, Shown = -1f;
            public bool Seen;
        }

        PawnRushRound round;
        readonly List<Segment> segments = new List<Segment>();
        readonly Dictionary<CrownFinish.Runner, Racer> known = new Dictionary<CrownFinish.Runner, Racer>();
        readonly List<Racer> racers = new List<Racer>();
        readonly double[] progress = new double[MaxRacers];
        readonly int[] ranks = new int[MaxRacers], order = new int[MaxRacers], lines = new int[ListLines];
        double[] weights = new double[0], start = new double[0], width = new double[0];
        int self = -1, marked = -1, lineCount;   // marked: self, or the one watched
        float nextRefresh;

        void Awake() => round = GetComponent<PawnRushRound>();

        void OnDisable()
        {
            Showing = false;
            Bottom = 0f;
            Watched = null;
        }

        // ------------------------------------------------------------------ where everyone is

        void Update()
        {
            var finish = CrownFinish.Current;
            bool on = round != null && round.HasBuilt && finish != null && finish.Runners.Count > 0 && round.Sections.Count > 0 && !LoadingScreenView.Showing;
            if (!on)
            {
                Showing = false;
                Bottom = 0f;
                return;
            }
            if (Time.unscaledTime >= nextRefresh)
            {
                nextRefresh = Time.unscaledTime + Refresh;
                Segments();
                Standings(finish);
            }
            // the dots glide to their places (a respawn is a quick slide back, not a jump)
            foreach (var r in racers)
            {
                float target = (float)PawnRushStandings.OnTrack(start, width, segments.Count, r.Section, r.Through);
                r.Shown = r.Shown < 0f ? target : Mathf.MoveTowards(r.Shown, target, DotSpeed * Time.unscaledDeltaTime);
            }
            Showing = racers.Count > 0;
            if (!Showing) Bottom = 0f;
        }

        // The round's sections as the track's segments (again whenever the round is built anew).
        void Segments()
        {
            var built = round.Sections;
            bool same = built.Count == segments.Count;
            for (int i = 0; same && i < built.Count; i++) same = segments[i].Section == built[i];
            if (!same)
            {
                segments.Clear();
                foreach (var racer in known.Values) { racer.Section = 0; racer.Through = 0f; racer.Seen = false; racer.Shown = -1f; }
                weights = new double[built.Count];
                start = new double[built.Count];
                width = new double[built.Count];
                for (int i = 0; i < built.Count; i++)
                {
                    var section = built[i];
                    var s = new Segment { Section = section, Mini = section != null ? section.GetComponent<MiniGameSection>() : null };
                    var path = section != null ? section.GetComponentInChildren<ProgressPath>(true) : null;
                    for (int team = 0; team < 2; team++)
                    {
                        s.Path[team] = path != null && path.Count >= 2 ? path.World(team) : null;
                        s.Length[team] = s.Path[team] != null ? ProgressPath.Length(s.Path[team]) : 0f;
                    }
                    bool mini = s.Mini != null || (section != null && section.Kind == PawnRushSection.SlotKind.MiniGame);
                    s.Label = mini ? Loc.T("미니게임") : section != null ? PawnRushSections.Words(Loc.T(section.DisplayName)) : "";
                    weights[i] = PawnRushStandings.Weight(mini, s.Length[0]);
                    segments.Add(s);
                }
                PawnRushStandings.Layout(weights, built.Count, Gap / TrackW, start, width);
            }
            // each team's progress in each mini-game (1 once its gate is open)
            foreach (var s in segments)
            {
                if (s.Mini == null || s.Mini.Stations == null) continue;
                foreach (var station in s.Mini.Stations)
                {
                    if (station == null || (station.Team != Teams.White && station.Team != Teams.Black)) continue;
                    var game = station.Game;
                    bool open = (station.Gate != null && station.Gate.IsOpen) || (game != null && game.Completed);
                    s.TeamProgress[station.Team] = open ? 1f : game != null ? Mathf.Clamp01(game.Progress01) : 0f;
                }
            }
        }

        void Standings(CrownFinish finish)
        {
            racers.Clear();
            self = -1;
            int watched = -1;
            foreach (var runner in finish.Runners)
            {
                if (runner == null || racers.Count >= MaxRacers) continue;
                if (runner.Team != Teams.White && runner.Team != Teams.Black) continue;
                var target = runner.Driver is Object o && o == null ? null : runner.Driver?.FollowTarget;
                if (target == null) continue;       // a racer who has left: no dot, no line
                if (!known.TryGetValue(runner, out var r)) known[runner] = r = new Racer { Runner = runner };
                Place(r, target.position);
                if (runner.Self) self = racers.Count;
                if (Watched != null && ReferenceEquals(runner.Driver, Watched)) watched = racers.Count;
                progress[racers.Count] = PawnRushStandings.Progress(r.Section, r.Through);
                racers.Add(r);
            }
            if (known.Count > MaxRacers * 4) known.Clear();     // racers of rounds long gone
            PawnRushStandings.Ranks(progress, racers.Count, ranks);
            PawnRushStandings.Order(ranks, racers.Count, order);
            marked = self >= 0 ? self : watched;
            lineCount = PawnRushStandings.ListRows(order, racers.Count, marked, ListLines, lines);
        }

        void Place(Racer r, Vector3 at)
        {
            var section = round.SectionAt(at, out _);
            int index = -1;
            if (section != null)
                for (int i = 0; i < segments.Count; i++)
                    if (segments[i].Section == section) { index = i; break; }
            if (index < 0)
            {
                // between two sections: past the end of the one it was in (or still before the first)
                if (r.Seen && round.InCorridor(at)) r.Through = r.Through > .5f ? 1f : 0f;
                return;
            }
            var s = segments[index];
            int team = r.Runner.Team == Teams.Black ? 1 : 0;
            r.Section = index;
            r.Seen = true;
            if (s.Mini != null) r.Through = s.TeamProgress[team];
            else if (s.Path[team] != null && s.Length[team] > .5f) r.Through = Mathf.Clamp01(ProgressPath.Along(s.Path[team], at, out _) / s.Length[team]);
            else
            {
                Vector3 a = section.EntryWorld.position, b = section.ExitWorld.position, ab = b - a;
                r.Through = ab.sqrMagnitude > .01f ? Mathf.Clamp01(Vector3.Dot(at - a, ab) / ab.sqrMagnitude) : 0f;
            }
        }

        // ------------------------------------------------------------------ the picture

        // R1010 (the HUD canvas "A안 3차", user 12-05: "유니티에 넣어줘"): the lobby's glass, square boxes. Colour tells the
        // side by who is whose - my team sky, the other rose (as Sword Fight's HUD) - and my team's lane is always on top.
        const float TrackX = 436f, TrackW = 428f, LaneMineY = 30f, LaneTheirsY = 44f, LaneH = 6f, Gap = 4f;
        static readonly Color Ink = new Color(14 / 255f, 12 / 255f, 10 / 255f);

        float unit, stripLeft, stripTop, listLeft, listTop;
        int myTeam;

        Rect S(float x, float y, float w, float h) => new Rect(stripLeft + x * unit, stripTop + y * unit, w * unit, h * unit);  // the strip's frame
        Rect L(float x, float y, float w, float h) => new Rect(listLeft + x * unit, listTop + y * unit, w * unit, h * unit);  // the list's

        Color Side(int team) => team == myTeam ? HudGlass.Ours : HudGlass.Theirs;

        void OnGUI()
        {
            if (!Showing || Event.current.type != EventType.Repaint || segments.Count == 0) return;
            // the settings window is uGUI, and OnGUI draws over every canvas: nothing of the standings over it (user 11-23)
            if (SettingsWindow.IsOpen) return;
            unit = Mathf.Clamp(Screen.height / 720f, .75f, 2.4f);
            if (688f * unit > Screen.width - 16f) unit = (Screen.width - 16f) / 688f;
            stripLeft = Screen.width * .5f - 640f * unit;       // the canvas's 1280 frame about the middle
            // R1100: the performance line top right (PerfLine, only for who switched it on): the strip stays where it is
            // unless the screen is narrow enough (4:3, 5:4) for the line to reach its right end; then it moves down too.
            stripTop = PerfLine.Shown && PerfLine.Left < stripLeft + 984f * unit ? PerfLine.Drop : 0f;
            Bottom = stripTop + 74f * unit;
            HudRows.Down("strip", HudRows.Strip, 0f, Bottom + 2f * unit);   // R1174: the notices under it stand off it
            myTeam = self >= 0 ? racers[self].Runner.Team : MissionStation.LocalTeam == Teams.Black ? Teams.Black : Teams.White;
            var old = GUI.color;
            Strip();
            // the list: on the right edge, and under the strip where the screen is too narrow to hold both side by side
            listLeft = Screen.width - 1280f * unit;
            listTop = listLeft + 1066f * unit < stripLeft + 992f * unit ? Bottom - 4f * unit : 0f;
            // R1100: and under the performance line (12 → 44 in the 1280 x 720 frame).
            listTop = Mathf.Max(listTop, PerfLine.Drop);
            List();
            GUI.color = old;
        }

        void Strip()
        {
            var finish = CrownFinish.Current;
            var box = S(296, 12, 688, 62);
            HudGlass.Shadow(box, unit);
            HudGlass.Box(box, unit);
            // the rank: big, gold at 1st; "위" and "/ 12" on its baseline
            if (self >= 0)
            {
                string rank = ranks[self].ToString(), ordinal = Ordinal(ranks[self]);
                var face = HudGlass.Display(rank);
                float w = HudGlass.Width(rank, face, 42f * unit) / unit;
                HudGlass.Text(S(326, 18, w + 4f, 46), rank, face, 42f * unit, ranks[self] == 1 ? HudGlass.GoldText : HudGlass.Ivory, TextAnchor.MiddleLeft);
                var small = HudGlass.Display(ordinal);
                float o = HudGlass.Width(ordinal, small, 17f * unit) / unit;
                HudGlass.Text(S(326 + w + 3f, 42, o + 4f, 20), ordinal, small, 17f * unit, HudGlass.Ivory, TextAnchor.MiddleLeft);
                HudGlass.Text(S(326 + w + o + 7f, 46, 60, 16), "/ " + racers.Count, HudGlass.Body, 12f * unit, HudGlass.Alpha(HudGlass.Ivory, .6f), TextAnchor.MiddleLeft, true);
            }
            else
            {
                string watch = Loc.T("관전");
                HudGlass.Text(S(326, 18, 80, 46), watch, HudGlass.Display(watch), 20f * unit, HudGlass.Ivory, TextAnchor.MiddleLeft);
            }
            HudGlass.Round(S(410, 22, 1, 42), HudGlass.Alpha(HudGlass.Kick, .4f), 0f);
            // the two lanes, each marked with its side's pawn: mine on top
            HudGlass.Image(S(417, 25, 15, 15), HudGlass.ChessIcon(PieceKind.Pawn, myTeam));
            HudGlass.Image(S(417, 39, 15, 15), HudGlass.ChessIcon(PieceKind.Pawn, 1 - myTeam));
            for (int i = 0; i < segments.Count; i++)
            {
                var s = segments[i];
                float x = TrackX + (float)start[i] * TrackW, w = (float)width[i] * TrackW;
                bool mini = s.Mini != null;
                for (int lane = 0; lane < 2; lane++)
                {
                    int team = lane == 0 ? myTeam : 1 - myTeam;
                    var r = S(x, lane == 0 ? LaneMineY : LaneTheirsY, w, LaneH);
                    float radius = 3f * unit;
                    if (!mini) { HudGlass.Round(r, HudGlass.Alpha(HudGlass.Ivory, .2f), radius); continue; }
                    HudGlass.Round(r, HudGlass.Alpha(HudGlass.Kick, .14f), radius);
                    float done = Mathf.Clamp01(s.TeamProgress[team]);
                    if (done > 0f) HudGlass.Round(new Rect(r.x, r.y, Mathf.Max(r.height, r.width * done), r.height), Side(team), radius);
                    HudGlass.Round(r, HudGlass.Alpha(HudGlass.Kick, .75f), radius, Mathf.Max(1f, unit));
                }
                HudGlass.Text(S(x - 20f, 52, w + 40f, 13), Short(s.Label, w), HudGlass.Body, 9f * unit,
                              mini ? HudGlass.Kick : HudGlass.Alpha(HudGlass.Ivory, .62f), TextAnchor.MiddleCenter, true);
            }
            // a dot a racer; this PC's own last, over the others
            for (int i = 0; i < racers.Count; i++)
                if (i != self) Dot(racers[i], false);
            if (self >= 0) Dot(racers[self], true);
            // the crown platform: the crown, each side's count on it against what it needs, the kicker under
            HudGlass.Image(S(880, 22, 20, 17), HudGlass.Crown(17f * unit), 1f, 1f, 0f, ScaleMode.StretchToFill);
            if (finish != null)
            {
                for (int lane = 0; lane < 2; lane++)
                {
                    int team = lane == 0 ? myTeam : 1 - myTeam;
                    string on = finish.OnPlatform(team).ToString(), need = "/ " + PawnRushFinish.Needed(finish.Players(team));
                    var face = HudGlass.Display(on);
                    float w = HudGlass.Width(on, face, 13f * unit) / unit;
                    float y = 20f + lane * 16f;
                    HudGlass.Text(S(906, y, w + 2f, 15), on, face, 13f * unit, Side(team), TextAnchor.MiddleLeft);
                    HudGlass.Text(S(906 + w + 3f, y + 1f, 40, 15), need, HudGlass.Display(need), 10f * unit, HudGlass.Alpha(HudGlass.Ivory, .55f), TextAnchor.MiddleLeft);
                }
            }
            HudGlass.Kicker(S(878, 53, 90, 13), Loc.T("왕관 발판"), 9f * unit, HudGlass.Kick, 1f * unit);
        }

        void Dot(Racer r, bool own)
        {
            float x = TrackX + Mathf.Clamp01(r.Shown) * TrackW;
            bool mine = r.Runner.Team == myTeam;
            float y = (mine ? LaneMineY : LaneTheirsY) + LaneH * .5f;
            var at = S(x, y, 0, 0);
            var colour = Side(r.Runner.Team);
            if (own)
            {
                // larger, a gold ring and a glow, a gold arrow over it
                HudGlass.Disc(at.x, at.y, 11f * unit, HudGlass.Alpha(HudGlass.Gold, .22f));
                HudGlass.Disc(at.x, at.y, 8f * unit, HudGlass.Gold);
                HudGlass.Disc(at.x, at.y, 6f * unit, colour);
                HudGlass.Text(S(x - 6f, 14, 12, 10), "▼", HudGlass.Body, 9f * unit, HudGlass.Gold, TextAnchor.MiddleCenter);
            }
            else
            {
                HudGlass.Disc(at.x, at.y, 5.5f * unit, Ink);
                HudGlass.Disc(at.x, at.y, 4f * unit, colour);
            }
        }

        void List()
        {
            if (lineCount <= 0) return;
            // the top racers and this PC's own; a "⋮" over its line when racers are skipped before it
            bool skipped = lineCount > 0 && lines[lineCount - 1] == marked && order[lineCount - 1] != marked;
            float height = 8f + 20f + lineCount * 24f + (skipped ? 10f : 0f) + 6f;
            var box = L(1066, 12, 198, height);
            HudRows.ListAt(box.x);   // R1174: a long notice under the strip keeps off the list
            HudGlass.Shadow(box, unit, 6f, 3f, .35f);
            HudGlass.Box(box, unit);
            HudGlass.Kicker(L(1079, 20, 170, 16), Loc.T("실시간 순위"), 11f * unit, HudGlass.Kick, 2f * unit);
            float y = 42f;
            for (int i = 0; i < lineCount; i++)
            {
                int racer = lines[i];
                var r = racers[racer];
                bool own = racer == marked;
                if (own && skipped)
                {
                    HudGlass.Text(L(1085, y - 2f, 10, 10), "⋮", HudGlass.Body, 10f * unit, HudGlass.Alpha(HudGlass.Ivory, .45f), TextAnchor.MiddleLeft);
                    y += 10f;
                }
                Row(r, ranks[racer], own, y);
                y += 24f;
            }
        }

        // One line: the rank, the side's tick, the piece's icon, the name; mine on gold with a "나" tag.
        void Row(Racer r, int rank, bool own, float y)
        {
            var colour = own ? HudGlass.GoldText : HudGlass.Ivory;
            if (own)
            {
                var band = L(1071, y, 188, 22);
                HudGlass.Round(band, HudGlass.Alpha(HudGlass.Gold, .16f), 0f);
                HudGlass.Round(band, HudGlass.Alpha(HudGlass.Gold, .75f), 0f, Mathf.Max(1f, unit));
            }
            string number = rank.ToString();
            HudGlass.Text(L(1079, y, 16, 22), number, HudGlass.Display(number), 14f * unit, colour, TextAnchor.MiddleCenter);
            HudGlass.Round(L(1102, y + 5f, 3, 12), Side(r.Runner.Team), 0f);
            var piece = r.Runner.Driver is IPromotable promotable && !(r.Runner.Driver is Object o && o == null) ? promotable.Piece : PieceKind.Pawn;
            HudGlass.Image(L(1112, y + 3f, 16, 16), HudGlass.ChessIcon(piece, r.Runner.Team));
            string me = own ? Loc.T(self >= 0 ? "나" : "관전 중") : null;
            float pill = own ? HudGlass.Width(me, HudGlass.Body, 10f * unit, true) / unit + 10f : 0f;
            float room = 1259f - 1135f - (own ? pill + 9f : 0f);
            string name = Fit(Name(r.Runner, own && self >= 0), room * unit, 12f * unit);
            HudGlass.Text(L(1135, y, room, 22), name, HudGlass.Body, 12f * unit, colour, TextAnchor.MiddleLeft, true);
            if (own)
            {
                float w = HudGlass.Width(name, HudGlass.Body, 12f * unit, true) / unit;
                var tag = L(1135 + w + 7f, y + 3.5f, pill, 15);
                HudGlass.Pill(tag, HudGlass.Gold);
                HudGlass.Text(tag, me, HudGlass.Body, 10f * unit, HudGlass.Dark, TextAnchor.MiddleCenter, true);
            }
        }

        // A name cut with "…" to the room it has (px).
        static string Fit(string name, float room, float size)
        {
            if (HudGlass.Width(name, HudGlass.Body, size, true) <= room) return name;
            for (int n = name.Length - 1; n > 1; n--)
            {
                string cut = name.Substring(0, n).TrimEnd() + "…";
                if (HudGlass.Width(cut, HudGlass.Body, size, true) <= room) return cut;
            }
            return name.Substring(0, 1) + "…";
        }

        static string Name(CrownFinish.Runner runner, bool own)
        {
            string name = string.IsNullOrEmpty(runner.Name) ? Loc.T(own ? "나" : "플레이어") : runner.Name;
            return name.Length > 10 ? name.Substring(0, 9) + "…" : name;
        }

        // R751: the small word after the big rank number - "위" in Korean, the table's word elsewhere ("名"), and
        // English's own ordinal ending (1st, 2nd, 3rd, 11th), which no single table cell can say.
        static string Ordinal(int rank)
        {
            if (Loc.Lang != "en") return Loc.T("위");
            int tens = rank % 100, ones = rank % 10;
            if (tens >= 11 && tens <= 13) return "th";
            return ones == 1 ? "st" : ones == 2 ? "nd" : ones == 3 ? "rd" : "th";
        }

        // A section's name under its segment: whole if it fits, else its last word ("왕실 수로 정원" -> "정원"). A
        // bracketed part is left off ("국왕 알현실 (임시)" -> "국왕 알현실"; R688).
        // R790: languages that put the head noun first ("Зал с парадной лестницей") would keep a dependent word
        // ("лестницей"), so there the name is cut to the room with "…" instead ("Зал с пара…").
        static string Short(string label, float room)
        {
            if (string.IsNullOrEmpty(label)) return "";
            int open = label.IndexOf('(');
            if (open > 0) label = label.Substring(0, open).Trim();
            if (label.Length * 8f <= room + 24f) return label;
            if (HeadFirst(Loc.Lang))
            {
                int fit = Mathf.Max(3, Mathf.FloorToInt((room + 24f) / 8f) - 1);
                return fit < label.Length ? label.Substring(0, fit).TrimEnd() + "…" : label;
            }
            int space = label.LastIndexOf(' ');
            return space >= 0 && space + 1 < label.Length ? label.Substring(space + 1) : label;
        }

        static bool HeadFirst(string lang) =>
            lang == "ru" || lang == "es" || lang == "es-419" || lang == "pt-BR" || lang == "fr" || lang == "pl";
    }
}
