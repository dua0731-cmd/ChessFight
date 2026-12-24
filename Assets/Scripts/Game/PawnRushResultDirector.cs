using System;
using ChessFight.Network;
using UnityEngine;

namespace ChessFight.Game
{
    // The Pawn Rush result scenes (Docs/Architecture/UI.md §13, REQUIREMENTS R76):
    // PawnRushVictory.unity for the team that won and PawnRushLose.unity for the team that
    // lost, the same director with one switch. The stage (a chessboard on a table under a
    // hanging lamp) and the broadcast package over it are built from code when Play starts.
    //
    // Opened on its own it shows the design sample's match (MatchResult.Example): R replays,
    // H hides the package. Since R125 the race loads it (PawnRushResultFlow.Show) with the real
    // match: no preview keys then, and the 12 s countdown or either button goes back to the
    // lobby (PawnRushResultFlow.ToLobby). R1157: "다시 매칭" looks for the next match from there (Again); a party's
    // members leave their results with their leader's press.
    [DisallowMultipleComponent]
    public sealed class PawnRushResultDirector : MonoBehaviour
    {
        [Tooltip("Victory scene (true) or the losing team's scene (false).")]
        [SerializeField] bool victory = true;
        [Tooltip("Preview keys and labels, for looking at the design without a match.")]
        [SerializeField] bool preview = true;
        [Tooltip("Preview only: hold the show at this many seconds (negative plays it). For looking at one moment.")]
        [SerializeField] float holdAt = -1f;
        [Tooltip("Preview only: start with the result package hidden, as if H was pressed.")]
        [SerializeField] bool holdHidden = false;

        // Raised by the buttons and when the 12 s countdown runs out.
        public event Action LobbyRequested, RequeueRequested;

        MatchResult result;
        int myTeam;
        bool boardOn = true, timeUp, hiddenApplied;
        Camera view;
        Transform world;
        PawnRushResultHud hud;
        PawnRushResultStage stage;
        float startedAt, calledAt, savedShadowDistance = -1;

        // Show `match` as the player on `team` sees it.
        public void Show(MatchResult match, int team)
        {
            result = match;
            myTeam = team == 1 ? 1 : 0;
            if (view != null) Rebuild();
        }

        // Preview only, the same as setting holdAt and holdHidden in the Inspector.
        public void Hold(float seconds, bool hidden)
        {
            holdAt = seconds;
            holdHidden = hidden;
        }

        float BoardAt => victory ? PawnRushResultStage.WinBoardAt : PawnRushResultStage.LoseBoardAt;

        void Start()
        {
            view = Camera.main;
            if (view == null)
            {
                var host = new GameObject("Main Camera") { tag = "MainCamera" };
                view = host.AddComponent<Camera>();
                host.AddComponent<AudioListener>();
            }
            // Keep the show running when the window is behind another (as NetworkRuntime does).
            Application.runInBackground = true;
            savedShadowDistance = PipelineSettings.ShadowDistance;
            PipelineSettings.ShadowDistance = 90f;
            // R679: the winners' or the losers' music (nothing until its file exists)
            ResultMusic.Play(gameObject, victory);

            // Loaded by a race that just ended (R125): its match, and the way back to the lobby.
            if (PawnRushResultFlow.Take(out var raced, out int racedTeam))
            {
                preview = false;
                holdAt = -1f;
                holdHidden = false;
                result = raced;
                myTeam = racedTeam;
                LobbyRequested += PawnRushResultFlow.ToLobby;
                RequeueRequested += PawnRushResultFlow.Again;
                // The course's camera held the mouse; the result's buttons need it back.
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }

            var hudHost = new GameObject("Result HUD");
            hudHost.transform.SetParent(transform, false);
            hud = hudHost.AddComponent<PawnRushResultHud>();
            hud.Build(preview);
            hud.Rematch = () => preview ? new RematchView(RematchState.Ready) : PawnRushResultFlow.RematchNow();
            hud.ToggleBoard += () => SetBoard(!boardOn);
            hud.Requeue += () => { RequeueRequested?.Invoke(); if (preview) hud.Toast(Loc.T("미리보기라 다시 매칭하지 않습니다. 게임에서는 파티 그대로 다음 경기를 찾습니다.")); };
            hud.Lobby += () => { LobbyRequested?.Invoke(); if (preview) hud.Toast(Loc.T("미리보기라 로비로 가지 않습니다. 게임에서는 바로 로비로 갑니다.")); };

            // Nothing passed in: the design sample's match, where white wins.
            if (result == null)
            {
                myTeam = victory ? 0 : 1;
                result = MatchResult.Example(myTeam);
            }
            Rebuild();
        }

        void Rebuild()
        {
            if (world != null) Destroy(world.gameObject);
            world = new GameObject("Result World").transform;
            world.SetParent(transform, false);
            stage = new PawnRushResultStage(world, view, result, myTeam, victory);
            hud.Show(result, myTeam, victory, BoardAt);
            Replay();
        }

        void Replay()
        {
            startedAt = Time.time;
            timeUp = false;
            stage.Reset();
            hiddenApplied = preview && holdHidden;
            SetBoard(!hiddenApplied);
        }

        void SetBoard(bool on)
        {
            boardOn = on;
            hud.SetBoard(on);
        }

        void Update()
        {
            if (stage == null) return;
            if (preview && Input.GetKeyDown(KeyCode.R)) Replay();
            // A change to holdHidden in the Inspector while playing hides or shows the package.
            if (preview && holdHidden != hiddenApplied) { hiddenApplied = holdHidden; SetBoard(!holdHidden); }
            float tp = preview && holdAt >= 0 ? holdAt : Time.time - startedAt;
            // R1166: not an H (ㅗ) typed in the chat
            if (Input.GetKeyDown(KeyCode.H) && !ChatBox.KeysHeld && tp >= BoardAt) SetBoard(!boardOn);

            // R1157: the party's leader has pressed 다시 매칭 on its own result - out with it.
            if (!preview && !timeUp && Time.unscaledTime >= calledAt)
            {
                calledAt = Time.unscaledTime + .25f;
                if (PawnRushResultFlow.RematchNow().State == RematchState.Called) { timeUp = true; LobbyRequested?.Invoke(); }
            }

            stage.Update(Time.time, tp, boardOn);
            hud.Tick(tp);
            hud.PlaceMarker(stage.SelfHead, view, stage.HasSelf && tp > .6f);
            if (!timeUp && tp >= BoardAt + PawnRushResultHud.LobbySeconds)
            {
                timeUp = true;
                LobbyRequested?.Invoke();
                if (preview) hud.Toast(Loc.T("12초가 지나 게임이라면 로비로 갑니다. 미리보기에서는 여기 머무릅니다 (R 다시 재생)."));
            }
        }

        void OnDestroy()
        {
            if (savedShadowDistance >= 0) PipelineSettings.ShadowDistance = savedShadowDistance;
        }
    }
}
