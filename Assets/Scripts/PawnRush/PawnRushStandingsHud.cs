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
    // smoked glass in square boxes (HudGlass). The strip: the rank in the title face (gold at 1st), "/ 12"; my team's
    // lane on top, sky, the other's under it, rose, each marked with its side's pawn; the section names under the lanes,
    // the mini-games' in gold; the crown and each side's count on the platform. The list: a gold kicker, then a line a
    // racer - rank, a tick of the side's colour, the piece's icon, the name - mine on gold with a "나" tag, a "⋮" over it
    // when racers are skipped. (R1185: all of its look is HudCourse's now; the list is the first three and me.)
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
        static void ResetStatics() { Watched = null; current = null; }

        static PawnRushStandingsHud current;

        const int MaxRacers = 24, ListLines = 4;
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
            public PawnRushStandings.FallHold Fall;     // R1237: its place is kept while it falls
        }

        PawnRushRound round;
        readonly List<Segment> segments = new List<Segment>();
        readonly Dictionary<CrownFinish.Runner, Racer> known = new Dictionary<CrownFinish.Runner, Racer>();
        readonly List<Racer> racers = new List<Racer>();
        readonly double[] progress = new double[MaxRacers];
        readonly int[] ranks = new int[MaxRacers], order = new int[MaxRacers], lines = new int[ListLines];
        double[] weights = new double[0], metres = new double[0], start = new double[0], width = new double[0];
        int self = -1, marked = -1, lineCount;   // marked: self, or the one watched
        float nextRefresh;

        void Awake()
        {
            round = GetComponent<PawnRushRound>();
            current = this;
        }

        void OnDestroy() { if (current == this) current = null; }

        /// <summary>R1236: how far a racer standing at `at` still has to go, worked out as these standings place it, so that
        /// the result's list of those who did not finish keeps the order of the live ranking. False without a section round.</summary>
        public static bool MetresLeft(CrownFinish.Runner runner, Vector3 at, out float left)
        {
            left = -1f;
            var hud = current;
            if (hud == null || hud.round == null || !hud.round.HasBuilt || hud.round.Sections.Count == 0) return false;
            if (runner == null || (runner.Team != Teams.White && runner.Team != Teams.Black)) return false;
            hud.Segments();
            if (!hud.known.TryGetValue(runner, out var r)) hud.known[runner] = r = new Racer { Runner = runner };
            hud.Place(r, at);
            left = (float)PawnRushStandings.MetresLeft(hud.metres, hud.segments.Count, r.Section, r.Through);
            return true;
        }

        /// <summary>R1237: the section a racer was last placed in (a fall keeps it), or null.</summary>
        public static PawnRushSection LastSection(CrownFinish.Runner runner)
        {
            var hud = current;
            if (hud == null || runner == null || !hud.known.TryGetValue(runner, out var r) || !r.Seen) return null;
            return r.Section >= 0 && r.Section < hud.segments.Count ? hud.segments[r.Section].Section : null;
        }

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
                foreach (var racer in known.Values) { racer.Section = 0; racer.Through = 0f; racer.Seen = false; racer.Shown = -1f; racer.Fall = default; }
                weights = new double[built.Count];
                metres = new double[built.Count];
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
                    metres[i] = s.Length[0];     // one length for both teams: the same place is the same distance
                    segments.Add(s);
                }
                PawnRushStandings.Layout(weights, built.Count, 0, start, width);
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
            // R1237: falling, it keeps the place it had
            if (r.Fall.Step(at.y, Time.timeAsDouble, PawnRushFallNotice.Falling(r.Runner.Driver)))
            {
                r.Section = r.Fall.Section;
                r.Through = (float)r.Fall.Through;
                return;
            }
            Locate(r, at);
            if (r.Seen) r.Fall.Found(r.Section, r.Through);
        }

        void Locate(Racer r, Vector3 at)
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

        // R1185 (the user 12-28, the look "비스듬한 호두나무"): HudCourse draws it - the course as one row of a chess board with everyone on
        // it, in the throne room the crown platform's count in its place, and my place with the short list at the top right.
        const float HereSeconds = 5f;       // how long a course's name stays under my piece after I come into it

        readonly List<HudCourse.Part> parts = new List<HudCourse.Part>();
        readonly List<HudCourse.Runner> runners = new List<HudCourse.Runner>();
        readonly List<HudCourse.Line> shown = new List<HudCourse.Line>();
        int here = -1;
        float hereAt = -100f;

        void OnGUI()
        {
            if (!Showing || Event.current.type != EventType.Repaint || segments.Count == 0) return;
            // the settings window is uGUI, and OnGUI draws over every canvas: nothing of the standings over it (user 11-23)
            if (SettingsWindow.IsOpen) return;
            float unit = Mathf.Clamp(Screen.height / 720f, .75f, 2.4f), wide = HudCourse.Wide + 2f * 200f;
            if (wide * unit > Screen.width) unit = Screen.width / wide;     // a narrow screen: the row and the list side by side, smaller
            var me = marked >= 0 ? racers[marked] : null;
            int myTeam = self >= 0 ? racers[self].Runner.Team : MissionStation.LocalTeam == Teams.Black ? Teams.Black : Teams.White;
            var old = GUI.color;
            GUI.color = Color.white;
            // R1100: the performance line top right (PerfLine, only for who switched it on) moves the list down.
            float left = HudCourse.Places(me != null ? ranks[marked] : 0, racers.Count, me != null ? Ordinal(ranks[marked]) : "", Loc.T("관전"), Lines(), unit, PerfLine.Drop);
            HudRows.ListAt(left);   // R1174: a long notice under the row keeps off the list
            Bottom = me != null && segments.Count > 1 && me.Section == segments.Count - 1 ? Throne(myTeam, unit) : Course(me, myTeam, unit);
            HudKeys.Want(self >= 0 && me != null && me.Section == 0);    // the controls stay up through the first course
            HudRows.Down("strip", HudRows.Strip, 0f, Bottom + 2f * unit);   // R1174: the notices under it stand off it
            GUI.color = old;
        }

        float Course(Racer me, int myTeam, float unit)
        {
            parts.Clear();
            for (int i = 0; i < segments.Count; i++)
            {
                var s = segments[i];
                parts.Add(new HudCourse.Part
                {
                    Start = (float)start[i], Width = (float)width[i], Mini = s.Mini != null, Name = s.Label,
                    Done = s.Mini != null && (s.TeamProgress[myTeam] >= 1f || me != null && me.Section > i)
                });
            }
            runners.Clear();
            foreach (var r in racers)
                if (r != me) runners.Add(new HudCourse.Runner { At = Mathf.Clamp01(r.Shown), Ours = r.Runner.Team == myTeam, Piece = PieceOf(r) });
            // the name of the course I have just come into (a mini-game says its own on its card)
            int now = me != null ? me.Section : -1;
            if (now != here)
            {
                here = now;
                hereAt = Time.unscaledTime;
            }
            float since = Time.unscaledTime - hereAt;
            string name = now >= 0 && now < segments.Count && segments[now].Mini == null ? Bare(segments[now].Label) : null;
            float alpha = Mathf.Clamp01(since / .25f) * Mathf.Clamp01((HereSeconds - since) / .4f);
            var finish = CrownFinish.Current;
            int other = 1 - myTeam;
            return HudCourse.Course(parts, runners, me != null ? Mathf.Clamp01(me.Shown) : -1f, me != null ? PieceOf(me) : PieceKind.Pawn, me != null ? me.Runner.Team : myTeam, myTeam, name, alpha,
                                    finish.OnPlatform(myTeam), PawnRushFinish.Needed(finish.Players(myTeam)), finish.OnPlatform(other), PawnRushFinish.Needed(finish.Players(other)), unit, 0f);
        }

        float Throne(int myTeam, float unit)
        {
            var finish = CrownFinish.Current;
            int other = 1 - myTeam, need = PawnRushFinish.Needed(finish.Players(myTeam));
            string rule = PawnRushRules.Current.Hold == PawnRushRules.HoldOn
                ? Loc.F("왕관 발판에서 {0}명이 {1}초 동안 버티면 이깁니다", need, PawnRushFinish.HoldSeconds.ToString("0.#"))
                : Loc.F("왕관 발판에 {0}명이 함께 서면 이깁니다", need);
            return HudCourse.Crown(finish.OnPlatform(myTeam), need, finish.OnPlatform(other), PawnRushFinish.Needed(finish.Players(other)), myTeam, rule, unit, 0f);
        }

        // The first racers and this PC's own (or the one watched), a step between them where racers are left out.
        List<HudCourse.Line> Lines()
        {
            shown.Clear();
            bool skipped = lineCount > 0 && lines[lineCount - 1] == marked && order[lineCount - 1] != marked;
            for (int i = 0; i < lineCount; i++)
            {
                var r = racers[lines[i]];
                bool own = lines[i] == marked;
                shown.Add(new HudCourse.Line { Rank = ranks[lines[i]], Team = r.Runner.Team, Name = Name(r.Runner, own && self >= 0), Piece = PieceOf(r), Own = own, Skipped = own && skipped });
            }
            return shown;
        }

        static PieceKind PieceOf(Racer r) =>
            r.Runner.Driver is IPromotable promotable && !(r.Runner.Driver is Object o && o == null) ? promotable.Piece : PieceKind.Pawn;

        // A bracketed part of a place's name is left off ("국왕 알현실 (임시)" -> "국왕 알현실"; R688).
        static string Bare(string label)
        {
            int open = string.IsNullOrEmpty(label) ? -1 : label.IndexOf('(');
            return open > 0 ? label.Substring(0, open).Trim() : label;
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
    }
}
