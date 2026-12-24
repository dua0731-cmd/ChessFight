using System;

namespace ChessFight.Network
{
    // R1183 (user 12-24: "핵, 보안 문제를 점검해줘 … 순위 조작"): whether a ranked match's end can be true, asked by every PC of its
    // own copy just before it is written (Game/MatchRecords.Finish). The end of a match is one player's word - the PC that
    // runs the physics - and a changed game could say "we won" a second after the start, or name a winner that is no team at
    // all, which wrote a loss for everybody. An end that cannot be is still shown and still written, but not as a ranked
    // match: nobody's place moves, and the held "나감" goes with it.
    //
    // Only what the rules themselves make impossible is asked here, so an honest player with a bad line is never caught: a
    // host that lies within the rules (moves its own team, freezes the other) is past what a game without a server can see.
    // Nothing here changes a rule, a packet or the protocol; Sword Fight's locked rules (HANDOFF §4 rule 16) are read only.
    public static class ResultCheck
    {
        // Pawn Rush's course is minutes long; nobody has ever crossed it in this many seconds.
        public const double RushFloor = 60;
        // Whole-second clocks and a late "go" on one side.
        public const double Slack = 3;

        // `sinceStart`: seconds since the room's shared start by Steam's clock, as this PC reads it; NaN when not known.
        public static bool Possible(MatchRecord end, double sinceStart, out string why)
        {
            why = "";
            if (end == null || end.Result == RecordResult.Left) return true;
            bool timed = !double.IsNaN(sinceStart) && !double.IsInfinity(sinceStart);
            if (end.Mode == GameModes.SwordFight.Key)
            {
                int ours = end.ScoreOurs, theirs = end.ScoreTheirs;
                if (ours < 0 || theirs < 0 ||
                    (end.Result == RecordResult.Win && ours <= theirs) ||
                    (end.Result == RecordResult.Loss && theirs <= ours) ||
                    (end.Result == RecordResult.Draw && ours != theirs))
                {
                    why = $"점수 {ours}:{theirs}와 승패가 맞지 않음";
                    return false;
                }
                // The fixed version has no goal to reach: only its whole length, or sudden death after it, ends a match.
                var rules = new SwordMatchSettings();
                SwordRework.Apply(rules, SwordVariant.Final);
                if (rules.Target > 0) return true;
                double clock = end.Detail != null && end.Detail.Duration >= 0 ? end.Detail.Duration : rules.Duration;
                if (clock < rules.Duration - Slack || (timed && sinceStart < rules.Duration - Slack))
                {
                    why = $"경기 시간을 다 채우지 않고 끝남(시계 {clock:0}초 · 시작 뒤 {(timed ? sinceStart.ToString("0") : "?")}초)";
                    return false;
                }
                return true;
            }
            if (end.Mode == GameModes.KingRush.Key && timed && sinceStart < RushFloor)
            {
                why = $"시작 {sinceStart:0}초 만에 끝남";
                return false;
            }
            return true;
        }
    }
}
