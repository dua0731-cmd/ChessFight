using System;
using ChessFight.Network;
using UnityEngine.SceneManagement;

namespace ChessFight.Game
{
    // R1157: what the result's 다시 매칭 can do now.
    public enum RematchState
    {
        None,      // not offered: a room a player made, or no Steam match
        Ready,     // pressed, it leaves for the lobby and looks for the next match in the same mode
        Waiting,   // a party's member: its leader presses it for all of them
        Stopped,   // matchmaking is stopped for this party (Note says for how long)
        Going,     // pressed, on its way out
        Called     // a member whose leader has pressed it: this PC leaves its result too
    }

    public readonly struct RematchView
    {
        public readonly RematchState State;
        public readonly string Note;
        public RematchView(RematchState state, string note = "") { State = state; Note = note; }
    }

    // From the end of a Pawn Rush race to the result scenes and back to the lobby (R125).
    //
    // The course (offline playtest, or the online match link) decides the race and calls Show: the winners'
    // PCs load PawnRushVictory, the losers' PawnRushLose, and the result scene takes the match from here
    // (PawnRushResultDirector). When the result is over (its 12 s, or a button) it calls ToLobby: online the
    // match link has set Leave, which leaves the match room, and the runtime loads the lobby as it does for any
    // match that ends; offline the lobby scene is loaded directly.
    public static class PawnRushResultFlow
    {
        static MatchResult pending;
        static int pendingTeam;
        static bool leaving;

        // Online: leave the match (set by the match link; the lobby follows from the session).
        public static Action Leave;
        // R1048: the match was in a room a player made, and leaving its result goes back to that room's screen.
        public static bool ToRoom;
        // R1157: the result's 다시 매칭 - what it can do now, and pressing it: true once the next match will be looked for when this
        // PC is out of this one (SteamSession.Rematch.cs). NetworkRuntime sets both for as long as it lives.
        public static Func<RematchView> Rematch;
        public static Func<bool> AskRematch;

        [UnityEngine.RuntimeInitializeOnLoadMethod(UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            pending = null;
            pendingTeam = 0;
            leaving = false;
            Leave = null;
            ToRoom = false;
            Rematch = null;
            AskRematch = null;
        }

        // Load this PC's result scene for `result`, seen by a player of `team`.
        public static void Show(MatchResult result, int team)
        {
            pending = result;
            pendingTeam = team == 1 ? 1 : 0;
            leaving = false;
            bool won = result != null && result.WinningTeam == pendingTeam;
            SceneManager.LoadScene(won ? SceneNames.PawnRushVictory : SceneNames.PawnRushLose);
        }

        // The result scene asks for the match it is to show (false: opened on its own, a preview).
        public static bool Take(out MatchResult result, out int team)
        {
            result = pending;
            team = pendingTeam;
            pending = null;
            return result != null;
        }

        public static RematchView RematchNow() => ToRoom || Rematch == null ? default : Rematch();

        // The result's 다시 매칭: marks that the next match is wanted, then the same way out as 로비로. Not marked (Steam gone, a
        // party's member), it is only the way out.
        public static void Again()
        {
            if (leaving) return;
            try { AskRematch?.Invoke(); }
            catch (Exception e) { UnityEngine.Debug.LogException(e); }
            ToLobby();
        }

        // Back to the lobby, once.
        public static void ToLobby()
        {
            if (leaving) return;
            leaving = true;
            var leave = Leave;
            Leave = null;
            if (leave != null)
            {
                try { leave(); return; }
                catch (Exception e) { UnityEngine.Debug.LogException(e); }
            }
            SceneManager.LoadScene(SceneNames.Lobby);
        }
    }
}
