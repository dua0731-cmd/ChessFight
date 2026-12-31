using System;
using System.Collections.Generic;
using ChessFight.Game;
using ChessFight.Gameplay;
using ChessFight.Network;
using UnityEngine;

namespace ChessFight.PawnRush
{
    // The end of the race (R125): the crown platform at the top of the tower (the gold circle under the crown,
    // the course's FinishZone). A team wins the moment more than half of its players stand on it at once
    // (PawnRushFinish). Then every screen shows who won for a few seconds, the winners' PCs load PawnRushVictory
    // and the losers' PawnRushLose (PawnRushResultFlow), and from there everyone goes back to the lobby.
    //
    // Offline the playtest registers its one pawn; online the match link registers the roster (players count,
    // bots do not: they only stand at the start, R92) and only the host judges - the others take its word with
    // the course state (ApplyRemote). The finish times on the result board are when each pawn first stood on it.
    //
    // R538 (user 11-10: "승리 조건은 플레이 중인 인원으로 실시간 조정되어야 해. 플레이어가 나가면 그거에 맞춰서 조정되어야하고 다시
    // 들어오면 복구되어야 해"): "more than half of its players" is of the players in the match right now. The link
    // takes a player who leaves off the list (Unregister) and puts one who comes back on it again (Register), so the
    // number a team needs follows who is playing: 4 of 6, 3 of 5 or 4, 2 of 3 or 2, 1 of 1. The count line shows the
    // number as it stands, and a line under it says so for a few seconds when it changes.
    [DefaultExecutionOrder(-50)]
    public sealed partial class CrownFinish : MonoBehaviour
    {
        // How long the winner shows on the course before the result scenes load.
        public const float BannerSeconds = 3.5f;
        // 12-05, the tease loop (PawnRushTease.FinishBannerSeconds, 6 s): longer while it is on, so both teams have time
        // for a whole-body emote on the course (nothing stops their keys meanwhile); BannerSeconds with it off or outside a
        // Pawn Rush round. 12-05 review: the fun test's switch alone (the room's online, the same on every PC), not the
        // loop's own knob.
        static float Banner => PawnRushFunTest.On && CourseSkills.SkillTree ? Mathf.Max(BannerSeconds, PawnRushTease.FinishBannerSeconds) : BannerSeconds;

        public sealed class Runner
        {
            public ICharacterDriver Driver;
            public int Team;
            public string Name = "";
            public byte Seat = SkillWireNone;   // the roster place (SkillWire.Ref), online
            public bool Counts = true;          // a person; a bot counts toward the majority only by the room's rule (Judged)
            public bool Self, Host;
            public float FirstOn = -1f;         // the race clock when it first stood on the platform
            public bool On;
        }

        const byte SkillWireNone = 255;

        public static CrownFinish Current { get; private set; }

        // The host's (or offline) decision, for the link to tell the room it ended.
        public event Action<int> Decided;

        // Judged here (offline, or this PC hosts); otherwise the host's word arrives with the course state.
        public bool Authority = true;

        readonly List<Runner> runners = new List<Runner>();
        Vector3 middle;
        float radius = PawnRushFinish.Radius;
        bool found;
        IFinishGate gate;   // R1215: what keeps the circle shut for a while (the trial's crown); null on every other ending
        LateHelpRule late;  // R1259 (폰 러쉬 추가판; it does nothing while that is off): those left behind
        float raceStart;
        float decidedAt = -1f;
        bool shown;
        // R538: what each team needed last (-1: not looked at yet), and the line that says it has changed.
        const float NeedNoteSeconds = 6f, NeedQuietSeconds = 3f;
        int neededWhite = -1, neededBlack = -1;
        float builtAt, needNoteUntil = -1f;
        string needNote = "";

        public int Winner { get; private set; } = PawnRushFinish.None;
        public float Clock => Time.time - raceStart;

        // R1052 (the 12-09 build test: the result's times counted the scene's first seconds - the 3, 2, 1 and, since QA
        // 16 · 17 put the 7 s course fly-over before it, the fly-over too; user 12-09 "오케이" to taking them out): the
        // race clock stands at 0 until the start bar sinks and runs from its drop, on every PC (a client's still follows
        // the host's through ApplyRemote). A PC whose scene starts after the drop (back in a match) counts from the drop
        // by the bar's shared clock. No bar (a test without one): from the scene's start, as before.
        bool raceBegun;
        // R1138 (D2: the result's times and the best records had the wait for everyone's loading in them, about 20 s): a round
        // of sections has no start bar - only course 01's scene has one - so an online match's clock ran from the scene's
        // start. Its race starts at the match's shared start, which the link tells (StartAtClock). NaN: nobody has said.
        double startClock = double.NaN;

        /// <summary>Online: the race starts at this obstacle-clock time where no start bar holds it (the match's shared start).</summary>
        public void StartAtClock(double clockTime)
        {
            startClock = clockTime;
            HoldClockUntilStart();   // from this frame on: the match record is armed right after it
        }

        /// <summary>R1148: the match counts 3, 2, 1 to its shared start with the screen open already.</summary>
        public bool CountingIn => StartBar.Current == null && !double.IsNaN(startClock) && ObstacleClock.Now < startClock;

        void HoldClockUntilStart()
        {
            if (raceBegun) return;
            var bar = StartBar.Current;
            if (bar == null)
            {
                if (double.IsNaN(startClock)) return;
                double since = ObstacleClock.Now - startClock;
                if (since < 0d) { raceStart = Time.time; return; }   // everyone is still coming in
                raceBegun = true;
                raceStart = Time.time - (float)since;
                return;
            }
            if (bar.Remaining != 0f) { raceStart = Time.time; return; }   // counting down, or nothing has started it
            raceBegun = true;
            raceStart = Time.time - (bar.Clocked ? Mathf.Max(0f, (float)(ObstacleClock.Now - bar.ReleaseClock)) : 0f);
        }
        public float WinClock { get; private set; }
        public IReadOnlyList<Runner> Runners => runners;
        public bool Found => found;
        public Vector3 Middle => middle;
        public float Radius => radius;

        void Awake()
        {
            Current = this;
            raceStart = Time.time;
            builtAt = Time.time;
            // R742: this player's sections, falls, checkpoints and promotions for the match record (online matches only).
            if (GetComponent<PawnRushMatchLog>() == null) gameObject.AddComponent<PawnRushMatchLog>();
            if (!TryGetComponent(out late)) late = gameObject.AddComponent<LateHelpRule>();
        }

        void OnDestroy()
        {
            if (Current == this) Current = null;
        }

        void Start()
        {
            if (!found) FindPlatform();
        }

        // A section round's goal (R508): the FinishZone under `within` - the round's own sections, not one a rebuilt
        // round leaves in the scene until the frame ends. Called when the round is built.
        public void Bind(Transform within)
        {
            found = false;
            gate = within != null ? within.GetComponentInChildren<IFinishGate>(true) : null;
            if (within != null)
                foreach (var zone in within.GetComponentsInChildren<FinishZone>(true))
                {
                    if (!Platform(zone, out middle, out radius)) continue;
                    found = true;
                    return;
                }
            Debug.LogWarning("[PawnRush] 이번 판 구간에 골(FinishZone)이 없습니다. 승리 판정이 꺼집니다.");
        }

        // The platform: the course's finish circle (its trigger's middle, on its floor, and its radius).
        void FindPlatform()
        {
            foreach (var zone in FindObjectsByType<FinishZone>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (!Platform(zone, out middle, out radius)) continue;
                found = true;
                return;
            }
            Debug.LogWarning("[PawnRush] 결승 왕관 발판(FinishZone)을 찾지 못했습니다. 승리 판정이 꺼집니다.");
        }

        // A finish circle's middle on its floor and its radius: the tower's 6 m crown circle, the endgame throne's 8.5 m.
        public static bool Platform(FinishZone zone, out Vector3 middle, out float radius)
        {
            middle = default;
            radius = PawnRushFinish.Radius;
            var collider = zone != null ? zone.GetComponent<Collider>() : null;
            if (collider == null) return false;
            // The circle is a cylinder primitive (CourseBuilder.Cylinder): its collider is a capsule, which Unity rounds
            // into a ball when it is wider than tall, so its bounds are not the circle. A cylinder's half height is its
            // y scale and its diameter its x scale.
            if (collider is CapsuleCollider)
            {
                var scale = zone.transform.lossyScale;
                middle = zone.transform.position - Vector3.up * Mathf.Abs(scale.y);
                radius = Mathf.Abs(scale.x) * .5f;
            }
            else
            {
                var b = collider.bounds;
                middle = new Vector3(b.center.x, b.min.y, b.center.z);
                radius = Mathf.Min(b.extents.x, b.extents.z);
            }
            return true;
        }

        // ------------------------------------------------------------------ who runs

        public Runner Register(ICharacterDriver driver, int team, string name, bool counts, bool self, byte seat = SkillWireNone, bool host = false)
        {
            if (driver == null) return null;
            var r = Find(driver);
            if (r == null) runners.Add(r = new Runner { Driver = driver });
            r.Team = team;
            r.Name = name ?? "";
            r.Counts = counts;
            r.Self = self;
            r.Seat = seat;
            r.Host = host;
            return r;
        }

        public void Unregister(ICharacterDriver driver)
        {
            var r = Find(driver);
            if (r != null) runners.Remove(r);
        }

        public Runner Find(ICharacterDriver driver)
        {
            foreach (var r in runners) if (r.Driver == driver) return r;
            return null;
        }

        public Runner BySeat(byte seat)
        {
            foreach (var r in runners) if (r.Seat == seat) return r;
            return null;
        }

        // The race from the start again (the offline playtest's restart): nobody has finished, nobody won.
        public void Restart()
        {
            raceStart = Time.time;
            raceBegun = false;   // R1052: the bar counts down again (StartBar.Rearm); the clock waits for its drop
            startClock = double.NaN;   // R1138: a match's start was the finished run's
            Winner = PawnRushFinish.None;
            decidedAt = -1f;
            shown = false;
            holdTeam = PawnRushFinish.None;
            holdTime = 0f;
            gate?.Rearm();
            late.Restart();
            foreach (var r in runners) { r.FirstOn = -1f; r.On = false; }
            selfOnHeard = false;
        }

        // ------------------------------------------------------------------ judging

        void FixedUpdate()
        {
            HoldClockUntilStart();
            if (!found) return;
            int whiteOn = 0, blackOn = 0, whitePlayers = 0, blackPlayers = 0;
            foreach (var r in runners)
            {
                var hips = r.Driver != null ? r.Driver.FollowTarget : null;
                r.On = hips != null && PawnRushFinish.OnPlatform(hips.position.x - middle.x, hips.position.y - middle.y, hips.position.z - middle.z, radius);
                // JY-skill-lab: a piece a skill takes off the count (a ghost bishop) is not on it while that lasts.
                if (r.On && CourseSkills.OffTheCount != null && CourseSkills.OffTheCount(r.Driver)) r.On = false;
                if (r.Self) HearSelfOn(r.On);   // R1020: this PC's pawn up on the platform (CrownFinish.Sound.cs)
                if (!Authority) continue;
                if (r.On && r.FirstOn < 0f && Winner == PawnRushFinish.None) r.FirstOn = Clock;
                if (!Judged(r)) continue;
                if (r.Team == Teams.White) { whitePlayers++; if (r.On) whiteOn++; }
                else if (r.Team == Teams.Black) { blackPlayers++; if (r.On) blackOn++; }
            }
            if (!Authority || Winner != PawnRushFinish.None) return;
            if (gate != null && !gate.Open || late.CrownWaits > 0f) { holdTeam = PawnRushFinish.None; holdTime = 0f; return; }
            int winner = PawnRushFinish.Winner(whiteOn, whitePlayers, blackOn, blackPlayers);
            // JY-skill-lab (X-판17, the room's rule): the majority must hold the platform HoldSeconds, so one ultimate that
            // brings a team onto it, or throws the other off it, does not end the round at once.
            if (PawnRushRules.Current.Hold == PawnRushRules.HoldOn)
                winner = PawnRushFinish.StepHold(ref holdTeam, ref holdTime, winner, Time.fixedDeltaTime, PawnRushFinish.HoldSeconds);
            if (winner != PawnRushFinish.None) Decide(winner, Clock);
        }

        // JY-skill-lab (X-판17): the team holding the platform's majority now, and for how long.
        int holdTeam = PawnRushFinish.None;
        float holdTime;

        void Decide(int team, float clock)
        {
            Winner = team;
            WinClock = clock;
            decidedAt = Time.time;
            Debug.Log($"[PawnRush] 승리: {Teams.Name(team)}팀 (왕관 발판 과반, {MatchResult.Clock(clock)})");
            HearWinner();   // R1020: on every PC, the host's decision or its word (CrownFinish.Sound.cs)
            // R736: this player's match record (only an online match armed by its link is written).
            if (MatchRecords.Armed)
                try { MatchRecords.Finish(RecordBuild.PawnRush(Result(), MatchRecords.Log)); }
                catch (Exception e) { Debug.LogException(e); }
            Decided?.Invoke(team);
        }

        // The host's word (online, not the host): the winner, the race clock and who has stood on the platform when.
        public void ApplyRemote(int winner, float clock, byte[] seats, float[] times, int count)
        {
            float before = raceStart;
            raceStart = Time.time - clock;
            // R742: the match record's log was timed on this PC's own clock until now: onto the host's.
            MatchRecords.Log?.Shift(before - raceStart);
            for (int i = 0; i < count; i++)
            {
                var r = BySeat(seats[i]);
                if (r != null) r.FirstOn = times[i];
            }
            if (Winner == PawnRushFinish.None && (winner == 0 || winner == 1)) Decide(winner, clock);
        }

        // R1214: whom the majority is taken from - the people, and the bots too unless the room waits for the people. The
        // rule is the room's, so every PC shows the numbers its host judges by. (Counts itself stays "a person": the
        // gold pad and the play log read it.)
        static bool Judged(Runner r) => PawnRushRules.Current.CountsToFinish(r.Counts);

        // Counts for the HUD and the course state.
        public int OnPlatform(int team)
        {
            int n = 0;
            foreach (var r in runners) if (Judged(r) && r.Team == team && r.On) n++;
            return n;
        }

        public int Players(int team)
        {
            int n = 0;
            foreach (var r in runners) if (Judged(r) && r.Team == team) n++;
            return n;
        }

        // ------------------------------------------------------------------ the result

        void Update()
        {
            HoldClockUntilStart();
            if (Winner == PawnRushFinish.None || shown || Time.time - decidedAt < Banner) return;
            shown = true;
            var self = Self;
            // R697: a spectator (no pawn of its own here) is shown the winners' side of the result.
            int team = self != null ? self.Team : Winner == Teams.Black ? Teams.Black : Teams.White;
            try { PawnRushResultFlow.Show(Result(), team); }
            catch (Exception e)
            {
                Debug.LogException(e);
                PawnRushResultFlow.ToLobby();
            }
        }

        // This PC's own runner (none for a spectator). R742: public for the match record's log (PawnRushMatchLog).
        public Runner Self
        {
            get
            {
                foreach (var r in runners) if (r.Self) return r;
                return null;
            }
        }

        // The race as the result scenes show it: everyone registered, the finish clock of those who reached the
        // platform, and how far the others still were.
        public MatchResult Result()
        {
            var course = PawnRushCourse.Current;
            var result = new MatchResult
            {
                WinningTeam = Winner,
                Needed = PawnRushFinish.Needed(Players(Winner)),
                MatchSeconds = WinClock,
            };
            foreach (var r in runners)
            {
                var player = new ResultPlayer
                {
                    Name = r.Name, Team = r.Team == Teams.Black ? 1 : 0, Self = r.Self, Host = r.Host, Counted = Judged(r),
                    Piece = r.Driver is IPromotable p ? p.Piece : PieceKind.Pawn,
                    FinishSeconds = r.FirstOn >= 0f ? r.FirstOn : -1,
                };
                var hips = r.Driver != null ? r.Driver.FollowTarget : null;
                // R1236: a section round has no single course, so nobody's distance was known and the result listed the others
                // by name. The distance is the live standings' own now: the result keeps the order the screen showed.
                if (!player.Finished && hips != null && PawnRushStandingsHud.MetresLeft(r, hips.position, out float left)) player.MetersLeft = left;
                else if (!player.Finished && course != null && hips != null)
                {
                    int team = Mathf.Max(0, r.Team);
                    float total = ProgressPath.Length(course.Path(team));
                    player.MetersLeft = Mathf.Max(0f, total - course.Along(hips.position, team, out _));
                }
                result.Players.Add(player);
            }
            return result;
        }

        // ------------------------------------------------------------------ HUD

        // R538: the number a team needs has changed with who is playing (a player left, or came back). Not while the
        // scene is still filling with its players (the first seconds: every pawn registers one after another).
        void NoteNeeded(int whitePlayers, int blackPlayers)
        {
            int white = whitePlayers > 0 ? PawnRushFinish.Needed(whitePlayers) : 0, black = blackPlayers > 0 ? PawnRushFinish.Needed(blackPlayers) : 0;
            bool settled = Time.time - builtAt >= NeedQuietSeconds && neededWhite >= 0;
            if (settled && Winner == PawnRushFinish.None && (white != neededWhite || black != neededBlack))
            {
                needNote = Loc.F("승리 인원이 바뀌었어요    백 {0} → {1}    흑 {2} → {3}", Say(neededWhite), Say(white), Say(neededBlack), Say(black));
                needNoteUntil = Time.time + NeedNoteSeconds;
            }
            neededWhite = white; neededBlack = black;
        }

        static string Say(int needed) => needed > 0 ? Loc.F("{0}명", needed) : Loc.T("없음");

        void OnGUI()
        {
            if (!found) return;
            // R1236: nothing of it over the loading screen (the strip waits for it as well, so this box stood in its place there).
            if (Event.current.type != EventType.Repaint || LoadingScreenView.Showing) return;
            float s = HudGlass.Scale;
            int w = Players(Teams.White), b = Players(Teams.Black);
            bool hold = PawnRushRules.Current.Hold == PawnRushRules.HoldOn;
            string count = Loc.F("왕관 발판    백 {1}명 중 {0}명    흑 {3}명 중 {2}명", OnPlatform(Teams.White), PawnRushFinish.Needed(w), OnPlatform(Teams.Black), PawnRushFinish.Needed(b))
                           + "  " + (hold ? (holdTeam != PawnRushFinish.None && Winner == PawnRushFinish.None
                                        ? Loc.F("({0} 버티는 중, {1}초 남음)", Loc.T(Teams.Name(holdTeam) + "팀"), Mathf.Max(0f, PawnRushFinish.HoldSeconds - holdTime).ToString("0.0"))
                                        : Loc.F("(팀 과반이 {0}초 버티면 승리)", PawnRushFinish.HoldSeconds.ToString("0.#")))
                              : Loc.T("(팀 과반이 동시에 올라가면 승리)"));
            // R682: the standings strip (PawnRushStandingsHud) stands in this place and carries the count; this box is
            // drawn only where there is no strip, and the note goes under whichever is there.
            bool strip = PawnRushStandingsHud.Showing;
            if (!strip)
            {
                // (a course on its own, without the match's row at the top)
                float size = 11.4f * s, wide = HudGlass.Width(count, HudGlass.Body, size, true) + 30f * s;
                var box = new Rect((Screen.width - wide) * .5f, 8f * s, wide, 23f * s);
                HudRows.Down("strip", HudRows.Strip, 0f, box.yMax);
                HudGlass.Plate(box, HudGlass.Wood.Ebony, s);
                HudGlass.Text(box, count, HudGlass.Body, size, HudGlass.Ivory, TextAnchor.MiddleCenter, true);
            }
            NoteNeeded(w, b);
            float room = HudRows.TopRoom;
            if (Winner == PawnRushFinish.None && Time.time < needNoteUntil)
            {
                var note = new HudGlass.Said { Crowned = true };
                if (HudGlass.Split(needNote, out string first, out string second)) { note.Title = first; note.Line = second; }
                else note.Title = first;
                var size = HudGlass.NoticeSize(note, s, room);
                HudGlass.Notice(note, new Rect((Screen.width - size.x) * .5f, HudRows.Down("crown", HudRows.Crown, 92f * s, size.y), size.x, size.y), s, room);
            }
            if (Winner == PawnRushFinish.None) return;
            var self = Self;
            bool won = self != null && self.Team == Winner;
            string sub = self == null ? "" : Loc.T(won ? "우리 팀이 왕관 발판을 차지했습니다" : "상대 팀이 왕관 발판을 차지했습니다");
            var said = new HudGlass.Said { Crowned = true, Bright = won, Title = Loc.T(Teams.Name(Winner) + "팀 승리!"), Line = Loc.F("{0}, 곧 결과 화면이 나와요", sub).TrimStart(',', ' ') };
            var area = HudGlass.NoticeSize(said, s * 1.35f, room);
            HudGlass.Notice(said, new Rect((Screen.width - area.x) * .5f, Screen.height * .3f, area.x, area.y), s * 1.35f, room);
        }
    }
}
