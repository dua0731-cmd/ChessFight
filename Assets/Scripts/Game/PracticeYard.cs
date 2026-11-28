using System;
using ChessFight.Network;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ChessFight.Game
{
    // R870, the matchmaking practice yard (Docs/Player/PRACTICE_YARD_DESIGN_v0.2.md; user 11-27: "랜덤 매칭을 누르면 바로
    // 가지 말고 미니게임 둘러보기를 눌러서 가는 방향", "튜토리얼 맵을 불러와서"): its own scene (SceneNames.PracticeYard, the
    // tutorial's map built by RagdollLabBuilder.PracticeYard), entered from the lobby's matching card and left back to
    // the lobby behind the scene transition. The session (matching, the party, the chat) lives on in NetworkRuntime the
    // whole time; a match found while in the yard loads its scene from there (NetworkRuntime.FollowMatch), as from the
    // lobby.
    //
    // The yard changes two things every scene shares - the physics rate and the Pawn Rush movement (CourseSkills) - and
    // must give them back before the next scene sets its own (a match scene has a PhysicsProfile of its own, and a scene
    // loaded in the background can wake before the old one is gone). So the yard's course hands them back when told to
    // (StandDown): when its way out begins (Leave, under the cover; the bootstrap when the match starts), not when it is
    // destroyed.
    public static class PracticeYard
    {
        /// <summary>The yard's scene is in this build (the lobby offers it only then).</summary>
        public static bool Available => Application.CanStreamedLevelBeLoaded(SceneNames.PracticeYard);

        /// <summary>The yard was entered from the lobby's matching card: it goes back when the matching ends.
        /// False for the yard opened on its own in the Editor (an offline practice).</summary>
        public static bool FromLobby { get; private set; }

        /// <summary>A way into or out of the yard is running (the scene transition). A match found meanwhile waits for it
        /// (NetworkRuntime.FollowMatch), so two scene loads never overlap.</summary>
        public static bool Moving => moving && SceneTransition.Busy;
        static bool moving;

        /// <summary>When this PC's matching began (Time.unscaledTime), carried between the lobby and the yard so the
        /// matching clock does not start again at 00:00; -1 while not matching.</summary>
        public static float MatchingSince = -1f;

        /// <summary>The yard's course gives the shared settings back (physics rate, Pawn Rush movement): raised once the
        /// yard is about to be left. The course subscribes while it lives.</summary>
        public static event Action StandDown;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            FromLobby = moving = false;
            MatchingSince = -1f;
            StandDown = null;
        }

        /// <summary>The yard is about to be left: its course hands back what it changed.</summary>
        public static void GiveBack()
        {
            try { StandDown?.Invoke(); }
            catch (Exception e) { Debug.LogException(e); }
        }

        /// <summary>From the lobby into the yard, behind the board. False when a transition already runs or the scene is
        /// missing.</summary>
        public static bool Enter(Vector2 from)
        {
            if (SceneTransition.Busy || !Available) return false;
            AsyncOperation load = null;
            int loadedFrame = -1;
            moving = true;
            FromLobby = true;
            SceneTransition.Run(Loc.T("매칭 연습장"), from,
                () => load = SceneManager.LoadSceneAsync(SceneNames.PracticeYard),
                () =>
                {
                    if (load == null || !load.isDone) return false;
                    if (loadedFrame < 0) loadedFrame = Time.frameCount;
                    return Time.frameCount > loadedFrame + 3;
                },
                () => new Vector2(.5f, .55f),
                () => moving = false);
            return true;
        }

        /// <summary>From the yard back to the lobby, behind the board (the matching goes on). As SceneTransition.ToLobby,
        /// with the yard standing down under the cover first.</summary>
        public static bool Leave(Vector2 from)
        {
            if (SceneTransition.Busy) return false;
            AsyncOperation load = null;
            int loadedFrame = -1;
            moving = true;
            SceneTransition.Run(Loc.T("로비"), from,
                () =>
                {
                    GiveBack();
                    FromLobby = false;
                    load = SceneManager.LoadSceneAsync(SceneNames.Lobby);
                },
                () =>
                {
                    if (load == null || !load.isDone || UnityEngine.Object.FindAnyObjectByType<LobbyStage>() == null) return false;
                    if (loadedFrame < 0) loadedFrame = Time.frameCount;
                    return Time.frameCount > loadedFrame + 2;
                },
                () =>
                {
                    var stage = UnityEngine.Object.FindAnyObjectByType<LobbyStage>();
                    return stage != null ? stage.SelfOnScreen() : new Vector2(.5f, .62f);
                },
                () => moving = false);
            return true;
        }
    }
}
