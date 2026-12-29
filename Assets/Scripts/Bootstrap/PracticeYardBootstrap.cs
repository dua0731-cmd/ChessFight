using System;
using ChessFight.Network;
using UnityEngine;

namespace ChessFight.Game
{
    // R870 (Docs/Player/PRACTICE_YARD_DESIGN_v0.2.md): the practice yard's part of the online flow, as LobbyBootstrap is
    // the lobby's. NetworkRuntime attaches it when the yard's scene loads. It does not own the session; it shows the
    // matching on the yard's card (PracticeYardHud: the mode's tab with the lobby card's title and clock; R909: no buttons on it
    // any more), and puts the Esc menu in (나가기 = back to the lobby, nothing lost). When the
    // matching ends without a match (cancelled here or by the party leader, an error, Steam gone) it goes back to the
    // lobby. When a match is found it tells the yard to give the shared settings back at once (PracticeYard.GiveBack);
    // NetworkRuntime.FollowMatch then loads the match scene from here, as from the lobby.
    //
    // R918: the yard is the waiting room, a Steam room of its own (SteamSession.Yard.cs): this tells the session when the
    // yard's scene is up (YardScene) and goes back to the lobby when the session no longer has this PC in the yard while
    // the matching goes on (its party's leader went back with 파티와 나가기).
    //
    // R1009: a player not matching may be here too (the lobby's mode screen, 연습장): the lobby again only once the
    // session no longer has this PC in the yard (or Steam is gone), not because nothing is being matched; the matching
    // card shows only while there is a matching.
    //
    // The yard opened on its own in the Editor has no NetworkRuntime and no bootstrap: an offline practice.
    [DisallowMultipleComponent]
    public sealed class PracticeYardBootstrap : MonoBehaviour
    {
        const float RefreshSeconds = .2f, EndedFor = 1.5f;
        float idleSince = -1f, offlineSince = -1f;

        NetworkRuntime runtime;
        SteamSession session => runtime.Session;
        Func<bool> gate;
        float refreshAt;
        bool leaving, stoodDown;
        // R1022: the arrival notice said (once, as the way in clears).
        bool greeted;

        void Awake()
        {
            runtime = NetworkRuntime.Instance;
            if (runtime == null) { enabled = false; return; }
            // The yard's pawn reads its own keys (PlaytestSpawner); the capsule motion layer gets none (as in the lobby).
            gate = () => false;
            runtime.MovementGate = gate;
            // R918: the yard's scene is up - from now on this PC counts as in the yard for the others of the yard's room
            // (SteamSession.Yard.cs; R895's flag in the match room is gone).
            if (runtime.Session != null) runtime.Session.YardScene = true;
            // Esc: the in-game menu, its 나가기 back to the lobby (the matching goes on; nothing is lost).
            // R910: the yard's own menu - 게임으로 돌아가기, 설정, 로비로 가기, 매칭 취소 (while there is one to call off).
            // R918 (user 11-29: "파티와 나가기를 누르면 파티랑 방장이랑 같이 나가고 안누르면 나만 나가게", "파티원은 못키고 파티장만
            // 킬 수 있게"): the leader of a party of two or more has 파티와 나가기 beside 로비로 가기.
            var menu = GameMenu.UseYard(gameObject, LeaveMenu, CancelMenu,
                             () => session != null && session.Online && session.Busy && !session.Started && !session.WaitingForParty && !leaving,
                             () => session != null && session.Online && session.IsLeader && session.PartyMembers.Length > 1);
            if (menu != null) menu.YardParty = () => session != null && session.Online ? session.PartyMembers.Length : 0;   // R1157
            menu?.UseYardFar(() => session != null && session.CanLookFar && !leaving, () => session?.LookFar());   // R1230
            // R1047 (the user 12-09: "광장(연습장)에서도 게임 매칭 잡을 수 있게"): the menu starts a random matching too.
            menu?.UseYardStart(new GameMenu.YardStart
            {
                Shown = CanStartHere,
                Mode = () => session.PartyMode.Key,
                Size = StartSize,
                Sizes = () => MatchFormat.Fixed(session.PartyMode.Key) > 0 ? null : MatchFormat.Picks(session.PartyMode.Key, session.AllowPublicBots),
                Least = () => session.PartyMembers.Length + session.PartyBots,
                Blocked = StartBlocked,
                PickMode = PickMode,
                PickSize = size => { if (session.SetSize(size)) LobbyPick.Save(session.PartyMode.Key, size); },   // R1135: kept for the next time
                Start = StartMatching,
            });
        }

        // R1047: a random matching may be started from the yard by a player leading its party (a player alone leads a party
        // of one) with nothing under way: no matching, no match room, no match to go back into, not on the way out. A
        // party's member does not get the block - its leader starts the party's matching, wherever the leader is.
        bool CanStartHere() =>
            session != null && session.Online && session.IsLeader && !session.Busy && !session.Started
            && !session.JoiningLive && !leaving && !PracticeYard.Moving;

        // R1047: why 매칭 시작 is off just now, as the lobby's mode screen says it (LobbyBootstrap.BuildModel's PlayNote and
        // BotsNote, SteamSession.FindMatch's refusals); "" when it may start.
        string StartBlocked()
        {
            string stop = session.PenaltyNotice;
            if (!string.IsNullOrEmpty(stop)) return stop;
            if (session.CanRejoin) return Loc.T("진행 중인 경기가 끝나기 전에는 새 경기를 시작할 수 없어요");
            if (session.PartyStillPlaying) return Loc.T(SteamSession.PartyPlayingMessage);
            if (session.BotsBlockPublicMatch) return Loc.T("봇 포함 시 비공개 방 전용");
            var mode = session.PartyMode;
            if (!mode.Playable) return Loc.T("준비 중");
            if (session.TooBigForMode) return Loc.F(MatchFormat.TooBigMessage(mode.Key), MatchFormat.MostParty(mode.Key));
            return "";
        }

        // R1157: how many a side the matching would look for now, as the lobby's 매칭 시작 has it: the party's pick, or the size the
        // mode is matched at that comes nearest to it (a size picked for a room is not one). It asked for a size to be picked
        // instead, which Pawn Rush has had only one of since R1147.
        int StartSize() => MatchFormat.Queue(session.PartyMode.Key, session.PartySize, session.PartyMembers.Length + session.PartyBots);

        // R1047: a mode chip - 폰 러쉬's keeps the version the party already plays (R1017, as the lobby's card does).
        void PickMode(string key)
        {
            if (GameModes.Versions(key) != null && GameModes.CardKey(session.PartyMode.Key) == key) return;
            if (!session.SetMode(key)) return;
            LobbyPick.Save(key, LobbyPick.Size);   // R1135: kept for the next time
            // Back from a mode of one size, 폰 러쉬 has the size last picked again.
            if (MatchFormat.Fixed(key) == 0 && Array.IndexOf(MatchFormat.Picks(key, session.AllowPublicBots), session.PartySize) < 0)
                session.SetSize(LobbyPick.Size);
        }

        // R1047: 매칭 시작 in the yard's menu - the party's random matching, as the lobby's (LobbyBootstrap: hud.Play). The
        // visit goes on while it runs (SteamSession.YardAllowed): a match found loads from here; called off, the player stays.
        void StartMatching()
        {
            if (!CanStartHere()) return;
            var mode = session.PartyMode;
            int size = StartSize();
            if (session.PartySize != size) session.SetSize(size);
            session.FindMatch();
            if (!string.IsNullOrEmpty(session.Error))
            {
                Debug.Log("[ChessFight] 매칭 연습장: 연습장에서 매칭을 시작하지 못했습니다 - " + session.Error);
                PracticeYardHud.Current?.Notice(Loc.Again(session.Error), 5f);
                return;
            }
            Debug.Log($"[ChessFight] 매칭 연습장: 연습장에서 매칭을 시작합니다 ({mode.Key} · {session.PartySize} 대 {session.PartySize}).");
            PracticeYard.MatchingSince = Time.unscaledTime;
        }

        void Update()
        {
            if (runtime == null || session == null) return;
            // A match found: the yard hands back the physics rate and the Pawn Rush movement now, before the match
            // scene's own wake up (NetworkRuntime.FollowMatch loads it from here).
            if (session.Started && !stoodDown)
            {
                stoodDown = true;
                PracticeYard.GiveBack();
                Debug.Log("[ChessFight] 매칭 연습장: 경기를 찾아 경기로 갑니다.");
            }
            float now = Time.unscaledTime;
            if (now < refreshAt) return;
            refreshAt = now + RefreshSeconds;

            // R908 (user 11-28: "매칭 중 둘러보기를 했는데 30초 정도 있으면 자동으로 나가지는데"): the matching is taken as
            // over only once it has looked so for EndedFor on end - one refresh that read it idle (the room's data between
            // two writes, Steam a moment slow) sent the player back to the lobby while the matching went on, and set the
            // clock back to 00:00.
            bool busyNow = session.Online && session.Busy;
            if (busyNow) idleSince = -1f;
            else if (idleSince < 0f) idleSince = now;
            bool busy = busyNow || now - idleSince < EndedFor;
            if (busy && PracticeYard.MatchingSince < 0f) PracticeYard.MatchingSince = now;
            if (!busy) PracticeYard.MatchingSince = -1f;
            if (session.Online) offlineSince = -1f;
            else if (offlineSince < 0f) offlineSince = now;
            // R1009 (the user 12-05: players not matching come into the yard too): the lobby again only once the session no
            // longer has this PC in the yard - a matching it came in with ended without a match (the session waits
            // YardRoom.EndedFor on that, R908), its party's leader went back with 파티와 나가기, a room of its own - or Steam
            // has been gone for EndedFor; no longer just because nothing is being matched (a visit stays).
            bool steamGone = !session.Online && now - offlineSince >= EndedFor;
            if (PracticeYard.FromLobby && !session.Started && (steamGone || !session.YardWanted) && !leaving && !PracticeYard.Moving)
            {
                Debug.Log("[ChessFight] 매칭 연습장: 세션이 연습장을 나가 로비로 갑니다 - 매칭이 끝남 · 파티장의 파티와 나가기 · Steam 끊김 등 (" + State() + ")");
                BackToLobby();
            }

            var hud = PracticeYardHud.Current;
            if (hud == null) return;
            bool following = session.Party != 0 && session.Busy && !session.IsLeader && session.Match == 0;
            // R1150: a visit's matching called off from the menu here has stopped (the room's host was asked first).
            if (calledOff && !session.Leaving)
            {
                calledOff = false;
                // (its card goes at once, with no EndedFor to wait out: for that second it said an opponent was being looked for again)
                if (!session.Started && !busyNow) { busy = false; idleSince = now - EndedFor; }
                // (a member whose party matches on without it starts nothing here)
                if (session.WaitingForParty) hud.Notice(Loc.T("파티가 매칭 중입니다. 매칭이 끝나면 파티에 다시 합류합니다."), 5f);
                else if (!session.Started) hud.Notice(Loc.T("매칭을 취소했습니다. Esc 메뉴에서 다시 시작할 수 있습니다"), 5f);
            }
            if (session.TakeFarNote(out string far) && !session.Started) hud.Notice(far, 7f);   // R1230
            string title = session.Started ? Loc.T("상대를 찾았습니다")
                         : session.Leaving ? Loc.T(SteamSession.LeavingMessage)
                         : following ? Loc.T("파티장을 따라가는 중")
                         : session.LooksFar ? Loc.T("먼 방도 찾는 중")   // R1230
                         : Loc.T("상대를 찾는 중");
            var mode = session.MatchMode ?? session.PartyMode;
            // R907 (user 11-28: "랜덤 매칭을 지워주고"): the card names the mode alone. R1007: the lobby's matching card at
            // the top, the mode (폰 러쉬 · 소드 파이트) in its pill, the gold tick once the match is found; no buttons (R909).
            // R1022 (the user 12-08, the 12-07 playtest: "대기열 중 광장 들어가는 것에 대한 친절도"): a line under the card says
            // the match takes this player along by itself and where to call it off; once found, that it is on its way.
            string hint = session.LeaveUndone != "" ? session.LeaveUndone
                        : session.Started ? Loc.T("곧 경기로 이동합니다")
                        : session.Leaving ? ""
                        : session.CanLookFar ? Loc.T("먼 방도 찾기와 매칭 취소는 Esc 메뉴에서")   // R1230
                        : Loc.T("상대를 찾으면 자동으로 경기로 이동합니다. 매칭 취소는 Esc 메뉴에서");
            // R1157: the lobby's card as it is now (R1140): the size (not Sword Fight's, written nowhere) and the time over the title.
            string size = mode != null && MatchFormat.Fixed(mode.Key) == 0 ? Loc.F("{0} 대 {1}", session.QueueSize, session.QueueSize) : "";
            hud.ShowMatch(busy, mode?.Key, title, size, Clock(now), session.Started, hint);
            Greet(hud, busy);
        }

        // R1022: as the way in clears, one notice on what this visit is - the matching goes on (and a member that its
        // leader brought it), or nothing for a visit without a matching.
        void Greet(PracticeYardHud hud, bool busy)
        {
            if (greeted || SceneTransition.Busy || session.Started) return;
            greeted = true;
            // R1047: a visit without a matching - its leader (or a player alone) hears where the matching starts.
            if (!busy) { if (CanStartHere()) hud.Notice(Loc.T("Esc 메뉴에서 매칭을 시작할 수 있습니다"), 6f); return; }
            bool brought = session.Party != 0 && !session.IsLeader;
            hud.Notice(brought ? Loc.T("파티장을 따라 연습장에 왔습니다. 매칭은 계속됩니다")
                               : Loc.T("매칭은 계속됩니다. 연습장에서 놀며 기다리세요"), 6f);
        }

        // R908: each way out says which it was in the log (the user saw the yard left by itself).
        string State() => $"Steam {(session.Online ? "연결" : "끊김")} · 찾는 중 {session.Searching} · 방 {session.Match} · 파티 {session.Party}"
                        + $" · 경기 {session.Started} · 상태 \"{session.Status}\"" + (string.IsNullOrEmpty(session.Error) ? "" : $" · 오류 \"{session.Error}\"");

        // A visit's matching was called off from the menu and may still be stopping (SteamSession.Leaving).
        bool calledOff;

        // R910: the menu's 매칭 취소 - the matching called off and back to the lobby at once (not after the yard has seen
        // it idle for EndedFor).
        void CancelMenu()
        {
            if (session == null || session.Started || session.Leaving) return;
            // R1047: a visit (it came in without a matching, R1009, and may have started one here) stays in the yard - only
            // the matching stops. One that came in matching goes back to the lobby as before.
            if (session.YardVisit)
            {
                Debug.Log("[ChessFight] 매칭 연습장: Esc 메뉴의 매칭 취소로 매칭만 멈추고 연습장에 남습니다.");
                session.Cancel();
                calledOff = true;   // the line comes once it has stopped (Update)
                return;
            }
            Debug.Log("[ChessFight] 매칭 연습장: Esc 메뉴의 매칭 취소로 매칭을 멈추고 로비로 갑니다.");
            // R918: out of the yard's room at once (not once the matching has looked over for a while).
            session.LeaveYard(false);
            session.Cancel();
            BackToLobby();
        }

        // R918: `withParty` - the leader's 파티와 나가기 was on: the whole party goes back (the session clears its call).
        void LeaveMenu(bool withParty)
        {
            Debug.Log(withParty ? "[ChessFight] 매칭 연습장: Esc 메뉴의 로비로 가기로 파티와 함께 로비로 갑니다."
                                : "[ChessFight] 매칭 연습장: Esc 메뉴의 로비로 가기로 로비로 갑니다.");
            session?.LeaveYard(withParty);
            BackToLobby();
        }

        // The Esc menu's 나가기, and the matching's end: the lobby behind the board. A transition still running
        // (the way in opening) is waited for: the next refresh tries again.
        void BackToLobby()
        {
            if (leaving || session.Started) return;
            if (PracticeYard.Leave(new Vector2(.5f, .5f))) leaving = true;
        }

        // The matching's time, carried from the lobby (the user 11-17: random matching counts the time and nothing else).
        static string Clock(float now)
        {
            int seconds = PracticeYard.MatchingSince < 0f ? 0 : Mathf.FloorToInt(now - PracticeYard.MatchingSince);
            return $"{seconds / 60:00}:{seconds % 60:00}";
        }

        void OnDestroy()
        {
            if (runtime != null && runtime.MovementGate == gate) runtime.MovementGate = null;
            if (runtime != null && runtime.Session != null)
            {
                var s = runtime.Session;
                s.YardScene = false;
                // R918: the yard's scene gone some other way than the menu or a match: out of the yard's room too.
                if (s.YardWanted && !s.Started) s.LeaveYard(false);
            }
        }
    }
}
