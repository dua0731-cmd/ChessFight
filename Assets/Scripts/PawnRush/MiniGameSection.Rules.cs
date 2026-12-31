using ChessFight.Game;
using ChessFight.Gameplay;
using ChessFight.Network;
using UnityEngine;

namespace ChessFight.PawnRush
{
    // R703 (the user 2026-11-17: five ways for the round's flow, picked by the room's manager - PawnRushRules): what a
    // mini-game room does with the rules of the round it stands in.
    //
    //   Option 4 (After = AfterDelay)   one team has cleared its game and gone through; PawnRushRules.GateDelay
    //       seconds later the other team's gate opens as well, cleared or not (MiniGameBase.CompleteLate, on the PC
    //       that judges the games - offline or the host; the others hear it as that game's done). The team still at
    //       it sees the seconds count down.
    //   Option 3 (After = AfterGather)  R704: a cleared game does not open its gate; the gate opens when all of
    //       the team's players stand together on the gold pad before it (GatherPad; R1235 - most of them until then). The
    //       PC that judges the games opens it; the others hear it with the course state's gate flag. The team
    //       sees how many are on the pad and how many it takes, wherever on the course its players are.
    //   Options 1 and 2 (Relief)        once one team (ReliefFirst) or both (ReliefBoth; a gate opened late counts)
    //       have cleared, the obstacle section before this room gets its relief (SectionRelief). Every PC works this
    //       out from the cleared flags it has, so nothing more is sent.
    //
    // The moment of the first clear is this PC's own (the shared obstacle clock when it saw it): the host's for the
    // gate, each PC's for its countdown - a snapshot apart at most.
    public sealed partial class MiniGameSection
    {
        double firstClearAt = -1;
        int firstTeam = -1;
        bool relieved;
        // R1025: when this PC gives the section before this room its relief - SectionRelief.WarnSeconds after it saw it
        // earned, the notice counting down meanwhile (below 0: not yet earned).
        double reliefAt = -1;
        // R1237 (the user 12-31, the test film's report: the eagles were called though nobody was left behind): the relief is
        // called only while somebody is in that section (Straggler), looked for again every LookEvery s until then.
        const float LookEvery = .25f;
        // A client gives it by itself only this long after the host should have (its eagles say so sooner, CourseEagles.Read).
        const double ClientGrace = 2;
        PawnRushSection sectionBefore;
        PawnRushRound roundOf;
        float nextLook;
        // For this PC's team: seconds until its gate opens by itself (option 4), below 0 for no such wait.
        float gateOpensIn = -1f;
        // R704, option 3: the pads before the two gates, and for this PC's team how many of its players stand on its
        // pad of how many needed while its gate waits for them (gatherOn below 0: no such wait).
        readonly GatherPad[] pads = new GatherPad[2];
        int gatherOn = -1, gatherNeed;

        void Update()
        {
            if (stations == null || stations.Length != 2 || stations[0] == null || stations[1] == null) return;
            var a = stations[0].Game;
            var b = stations[1].Game;
            if (a == null || b == null) return;
            var rules = PawnRushRules.Current;
            Gather(rules.After == PawnRushRules.AfterGather);
            bool doneA = a.Completed, doneB = b.Completed;
            if (!doneA && !doneB)
            {
                // A new round (the games were reset).
                firstClearAt = -1;
                firstTeam = -1;
                relieved = false;
                reliefAt = -1;
                sectionBefore = null;
                gateOpensIn = -1f;
                return;
            }
            if (firstClearAt < 0)
            {
                firstClearAt = ObstacleClock.Now;
                firstTeam = doneA ? stations[0].Team : stations[1].Team;
            }

            gateOpensIn = -1f;
            if (rules.After == PawnRushRules.AfterDelay && doneA != doneB)
            {
                double left = PawnRushRules.GateDelay - (ObstacleClock.Now - firstClearAt);
                int waiting = doneA ? stations[1].Team : stations[0].Team;
                if (waiting == MissionStation.LocalTeam) gateOpensIn = Mathf.Max(0f, (float)left);
                if (left <= 0 && !MiniGameBase.Remote)
                {
                    var late = doneA ? b : a;
                    Debug.Log($"[PawnRush] 시차 개방: {Teams.Name(waiting)}팀 문이 {PawnRushRules.GateDelay:0}초 뒤 열림 ({GetComponent<PawnRushSection>()?.DisplayName})");
                    late.CompleteLate();
                }
            }

            if (!relieved && rules.Relief != PawnRushRules.ReliefOff && (rules.Relief == PawnRushRules.ReliefFirst || (doneA && doneB)))
            {
                // R1025 (the 12-07 test: "나올 때 예고 후 나오기"): said first (R1237: to who is in that section), then given.
                if (sectionBefore == null) sectionBefore = SectionBefore();
                var before = sectionBefore;
                if (before == null)
                {
                    relieved = true;
                    return;
                }
                // R1138: given already, by the host's eagles there (CourseEagles.Read: this PC came late): no "in 5 seconds".
                if (SectionRelief.Given(before))
                {
                    relieved = true;
                    return;
                }
                if (reliefAt < 0)
                {
                    if (Time.unscaledTime < nextLook) return;
                    nextLook = Time.unscaledTime + LookEvery;
                    if (!Straggler(before)) return;
                    reliefAt = ObstacleClock.Now + SectionRelief.WarnSeconds;
                    SectionReliefNotice.Warn(before, reliefAt);
                    CourseEagles.Prepare(before);   // R1131 (7): its model walls made in the 5 s
                }
                // A client waits a little for the host's word: whether somebody was still there may look different here.
                if (ObstacleClock.Now >= reliefAt + (MiniGameBase.Remote && CourseEagles.On ? ClientGrace : 0))
                {
                    if (!Straggler(before))
                    {
                        // The last one got through while it was being said: not called, and looked for again.
                        reliefAt = -1;
                        SectionReliefNotice.Cancel(before);
                        return;
                    }
                    relieved = true;
                    SectionRelief.Apply(before);
                }
            }
        }

        // Is a racer (a person or a bot) in that section, or fallen out of it and not back yet? One still in a section before
        // it is not: the relief is called when it comes in. Without the finish's list of racers (a test scene): yes.
        bool Straggler(PawnRushSection section)
        {
            var finish = CrownFinish.Current;
            if (finish == null || finish.Runners.Count == 0 || roundOf == null) return true;
            foreach (var runner in finish.Runners)
            {
                var target = runner == null || runner.Driver is Object o && o == null ? null : runner.Driver?.FollowTarget;
                if (target == null) continue;
                Vector3 at = target.position;
                var now = roundOf.SectionAt(at, out _);
                if (now == section) return true;
                if (now == null && !roundOf.InCorridor(at) && PawnRushStandingsHud.LastSection(runner) == section) return true;
            }
            return false;
        }

        // Option 3: the pads' pictures on every PC, the gates' opening where the games are judged.
        void Gather(bool rule)
        {
            gatherOn = -1;
            for (int i = 0; i < 2; i++)
            {
                var station = stations[i];
                if (!rule)
                {
                    if (pads[i] != null) pads[i].Hide();
                    continue;
                }
                if (pads[i] == null) pads[i] = GatherPad.Make(station);
                var pad = pads[i];
                if (pad == null) continue;
                var game = station.Game;
                bool cleared = game != null && game.Completed, open = station.Gate.IsOpen;
                pad.Count(out int on, out int players);
                pad.Show(cleared, open, on, players);
                if (!pad.Waiting) continue;
                if (!MiniGameBase.Remote && on >= pad.Need)
                {
                    Debug.Log($"[PawnRush] 모여서 발판: {Teams.Name(station.Team)}팀 {on}/{pad.Need}명이 모여 문이 열림 ({GetComponent<PawnRushSection>()?.DisplayName})");
                    station.OpenGateNow();
                    continue;
                }
                if (station.Team == MissionStation.LocalTeam)
                {
                    gatherOn = on;
                    gatherNeed = pad.Need;
                }
            }
        }

        // The obstacle section this room's players came through.
        PawnRushSection SectionBefore()
        {
            var own = GetComponent<PawnRushSection>();
            var round = GetComponentInParent<PawnRushRound>();
            if (round == null) round = FindFirstObjectByType<PawnRushRound>();
            roundOf = round;
            if (own == null || round == null) return null;
            foreach (var section in round.Sections)
                if (section != null && section.Slot == own.Slot - 1 && section.Kind == PawnRushSection.SlotKind.Obstacle) return section;
            return null;
        }

        // Guidance's OnGUI draws it over the lane hint. The gather line goes to the whole team wherever its players
        // are (the ones behind are who the gate waits for); the countdown only to the ones in the room.
        // R1185: the same notice as the others', over the way line (s: HudGlass.Scale, the canvas's 720): a flag and as many
        // small pawns as the gate waits for, or a clock and the seconds.
        void RulesLine(float s, bool inRoom)
        {
            var said = new HudGlass.Said();
            string words = null;
            if (gatherOn >= 0)
            {
                words = Loc.T(inRoom ? "미니게임 클리어! 문 앞 금색 발판에 모이세요" : "우리 팀이 미니게임을 깼습니다. 문 앞 금색 발판으로 오세요");
                said.Mark = HudGlass.Mark.Flag;
                said.Team = MissionStation.LocalTeam == Teams.Black ? 1 : 0;
                if (gatherNeed <= 8) { said.Pips = gatherOn; said.Of = gatherNeed; }
                else said.Right = gatherOn + " / " + gatherNeed;
            }
            else if (inRoom && gateOpensIn >= 0f)
            {
                words = Loc.F("상대 팀이 먼저 통과했습니다. {0}초 뒤 우리 문도 열립니다", Mathf.CeilToInt(gateOpensIn));
                said.Mark = HudGlass.Mark.Clock;
            }
            if (words == null) return;
            if (HudGlass.Split(words, out string first, out string second)) { said.Title = second; said.Line = first; }
            else said.Title = first;
            GUI.color = Color.white;
            float room = Screen.width - 40f * s;
            var size = HudGlass.NoticeSize(said, s, room);
            HudGlass.Notice(said, new Rect((Screen.width - size.x) * .5f, HudRows.Up("gather", HudRows.Gather, 114f * s, size.y, size.x), size.x, size.y), s, room);
        }
    }
}
