using System;
using System.Globalization;
using UnityEngine;

namespace ChessFight.Network
{
    // R1157 - 다시 매칭 on the result of a random match (the user 2026-12-23, the drafts "1-A": the button stays where it is, and
    // pressing it really looks for the next match). It went to the lobby and nothing more until now.
    //
    // The button marks the wish (AskRematch) and the result is left as it always was (Cancel): out of the match room, the lobby
    // loads. Once this PC is out, its party's leader starts the same random matching the lobby's 매칭 시작 does (FindMatch) - with
    // every one of its checks: a stop on matchmaking, a party too big, bots. A party looks together:
    //   the leader    writes the finished match into the party ("again") and waits, up to RematchWait, for its members to be out
    //                 of the match as well (PartyStillPlaying);
    //   a member      sees it on its own result (PartyGoesAgain) and leaves the result too. One that does not - a slow PC, an
    //                 older build - leaves with its result's countdown, as before.
    // Nothing is searched for that nobody asked for: the countdown alone goes to the lobby and no further. The wish is dropped, and
    // the player simply stands in the lobby, when the wait runs out, the party has another leader, another mode is picked, or
    // anything else has begun. Rooms a player made have none of this: they go back to their room (SteamSession.Again.cs).
    public sealed partial class SteamSession
    {
        // RematchPause: the runtime sees this PC without a match and loads the lobby before a new room can be there; the party's
        // "idle" goes out too.
        public const float RematchWait = 30f, RematchPause = .5f;

        ulong rematchFrom;
        string rematchMode = "";
        float rematchAt, rematchUntil;

        // On the result of a random match: the next one may be looked for from here.
        public bool CanRematch => Online && Party != 0 && Match != 0 && Started && !privateRoom && !IsSpectator(Self) && (MatchEnded || resultSeen == Match);
        // 다시 매칭 has been pressed and the search has not begun (this PC is on its way out, or waits for its party).
        public bool Rematching => rematchFrom != 0;
        // A member: the party's leader has pressed it on this very match's result.
        public bool PartyGoesAgain => !IsLeader && CanRematch && Data(Party, "again") == Match.ToString(CultureInfo.InvariantCulture);

        // The result's 다시 매칭: marks the wish; the caller then leaves the match as it does for 로비로. False: nothing marked.
        public bool AskRematch()
        {
            if (!CanRematch || !IsLeader) return false;
            float now = Time.realtimeSinceStartup;
            rematchFrom = Match; rematchMode = PartyMode.Key;
            rematchAt = now + RematchPause; rematchUntil = now + RematchWait;
            if (PartyMembers.Length > 1) Set(Party, "again", Match.ToString(CultureInfo.InvariantCulture));
            Diagnose("결과 화면에서 다시 매칭을 누름");
            return true;
        }

        void ForgetRematch() { rematchFrom = 0; rematchMode = ""; }

        // Every poll, after the party and the room are read.
        void StepRematch(float now)
        {
            if (rematchFrom == 0) return;
            string dropped = now > rematchUntil ? "기다리는 시간이 지남"
                           : !IsLeader || Party == 0 ? "파티장이 아님"
                           : Searching || (Match != 0 && Match != rematchFrom) ? "다른 매칭이나 방이 먼저 시작됨"
                           : PartyMode.Key != rematchMode ? "다른 모드를 고름"
                           : null;
            if (dropped != null) { ForgetRematch(); Diagnose("다시 매칭을 그만둠: " + dropped); return; }
            if (Match != 0 || now < rematchAt || Busy || PartyStillPlaying) return;
            ForgetRematch();
            int size = MatchFormat.Queue(PartyMode.Key, PartySize, PartyMembers.Length + PartyBots);
            if (size != PartySize) SetSize(size);
            Diagnose("다시 매칭: 같은 모드로 상대를 찾기 시작함");
            FindMatch();
        }
    }
}
