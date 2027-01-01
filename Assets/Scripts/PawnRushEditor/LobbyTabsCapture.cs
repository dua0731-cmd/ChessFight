using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ChessFight.Game;
using ChessFight.Network;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace ChessFight.PawnRush.Editor
{
    // R736: pictures of the lobby's 기물 도감 and 전적 tabs for the AI's own look (not a user check). Play in an empty
    // scene: the lobby's 3D stage (LobbyStage) and the lobby HUD (NetworkHudView) built as the lobby builds them, but
    // with no NetworkRuntime (no Steam: nothing is made on Steam), a made-up party and a made-up record book
    // (MatchRecords.Preview, nothing saved). The stage's camera draws into one texture, the HUD into another
    // (RuntimePanels.CaptureTarget, cleared see-through), and each picture lays the HUD over the stage.
    // Run on the project copy: Tools/Run-LobbyTabsCapture.ps1. Pictures and lobby_tabs.txt in Logs/LobbyTabsCapture.
    [InitializeOnLoad]
    public static partial class LobbyTabsCapture
    {
        const string ActiveKey = "ChessFight.R736.LobbyTabs.Capture";
        const string ExitKey = "ChessFight.R736.LobbyTabs.Exit";
        const string CodeKey = "ChessFight.R736.LobbyTabs.Code";
        const string Folder = "Logs/LobbyTabsCapture";
        const int FirstHold = 90, HoldFrames = 25;
        static int Width = 1280, Height = 720;   // the window's size ("ko@1280x536"); the HUD is laid out for 1280 x 720 as in the game
        static float menuSize = 1f;
        const float RuntimeLimit = 300f;

        static LobbyStage stage;
        static NetworkHudView hud;
        static RenderTexture scene, ui;
        static int index, held;
        static double beganAt, playRequestedAt, editorIdleAt;
        static readonly List<string> errors = new List<string>();
        static readonly List<string> lines = new List<string>();

        // Each picture: its name and what to show first.
        static readonly (string name, Action show)[] Shots =
        {
            ("1_play", () => hud.SetTab(LobbyTab.Play)),
            // R1185: the lobby's chat (ChatBox, a panel of the runtime's) with a few lines of the party's.
            ("1c_play_chat", () => Over(() =>
            {
                var host = new GameObject("Lobby chat");
                var chat = host.AddComponent<ChatBox>();
                chat.Build();
                var log = new ChatLog();
                double now = Time.realtimeSinceStartupAsDouble;
                log.Add(ChatChannel.Party, 0, "", Loc.F("{0} 님이 파티에 들어왔어요", "캐슬링"), true, false, now - 60);
                log.Add(ChatChannel.Party, 12, "캐슬링", "방금 판 진짜 아깝다", false, false, now - 40);
                log.Add(ChatChannel.Party, 1, "나이트메어", "마지막 계단에서 잡힐 줄은 몰랐어", false, true, now - 30);
                log.Add(ChatChannel.Party, 12, "캐슬링", "한 판 더 하자", false, false, now - 10);
                chat.Connect(log, c => c == ChatChannel.Party, (_, __) => "");
                chat.Where = ChatBox.Layout.Lobby;
                return host;
            })),
            // R1262: the crowns of the top bar with the pointer on them
            ("1r_play_crowns", () => { hud.SetTab(LobbyTab.Play); hud.PreviewPurse(true); }),
            ("1s_play_crowns_off", () => hud.PreviewPurse(false)),
            ("2_codex_knight_white", () => { hud.SetTab(LobbyTab.Codex); hud.SetCodexMode(0); hud.SelectCodex(PieceKind.Knight, 0); }),
            // R1135: the same piece in 소드 파이트, its sword in its hand; the king and the pawn each play one mode only.
            ("2b_codex_knight_sword", () => { hud.SetTab(LobbyTab.Codex); hud.SetCodexMode(1); hud.SelectCodex(PieceKind.Knight, 0); }),
            // R1158: the skills' pictures, the white and the black team's, both modes.
            ("2m_codex_rook_white", () => { hud.SetTab(LobbyTab.Codex); hud.SetCodexMode(0); hud.SelectCodex(PieceKind.Rook, 0); }),
            ("2n_codex_queen_black", () => { hud.SetTab(LobbyTab.Codex); hud.SetCodexMode(0); hud.SelectCodex(PieceKind.Queen, 1); }),
            ("2o_codex_bishop_sword_black", () => { hud.SetTab(LobbyTab.Codex); hud.SetCodexMode(1); hud.SelectCodex(PieceKind.Bishop, 1); }),
            // The skin worn in 꾸미기 is in its hand here too, and its own sword again once it is taken off.
            ("2c_codex_rook_skin", () => { if (!CourtCloset.Worn(37)) CourtCloset.Wear(37); hud.SetTab(LobbyTab.Codex); hud.SetCodexMode(1); hud.SelectCodex(PieceKind.Rook, 0); }),
            ("2d_codex_rook_own", () => { Is("도감: the skin worn, in the hand", InHand("Skin Sword")); if (CourtCloset.Worn(37)) CourtCloset.Wear(37); hud.SelectCodex(PieceKind.Rook, 0); }),
            ("2e_codex_rook_after", () => Is("도감: taken off, its own sword", InHand("Own Sword") && !InHand("Skin Sword"))),
            // R1135 ⑤: a skill's card pressed, the piece doing it on the left (a picture every 25 frames); then its stand again.
            ("2f_codex_show", () => { hud.SetTab(LobbyTab.Codex); hud.SetCodexMode(1); hud.SelectCodex(PieceKind.Queen, 0); Press("cx-skill", 0); }),
            ("2g_codex_show", () => { }), ("2h_codex_show", () => { }), ("2i_codex_show", () => { }), ("2j_codex_show", () => { }),
            ("2k_codex_show_off", () => hud.SelectCodex(PieceKind.Queen, 1)),
            ("3_codex_king_black", () => { hud.SetTab(LobbyTab.Codex); hud.SelectCodex(PieceKind.King, 1); }),
            ("4_codex_pawn_white", () => { hud.SetTab(LobbyTab.Codex); hud.SelectCodex(PieceKind.Pawn, 0); }),
            // R1135: 도전과제 (one reached, one on its way), 꾸미기: a sword won, one to buy, a ride, a spray, an emote; its pages; and
            // 크게 보기: a sword, the same in its piece's hand, a ride alone and ridden, a spray, an emote.
            ("4b_goals", () => hud.OpenGoal(1)),
            ("4c_goals_open", () => hud.OpenGoal(2)),
            ("4d_dress_sword", () => hud.PreviewDress(37)),
            ("4e_dress_buy", () => hud.PreviewDress(45)),
            ("4f_dress_ride", () => hud.PreviewDress(4)),
            ("4g_dress_spray", () => hud.PreviewDress(9)),
            ("4h_dress_emote", () => hud.PreviewDress(12)),
            ("4i_dress_page3", () => hud.PreviewDress(34)),
            ("4j_near_sword", () => hud.PreviewDress(45, 1)),
            ("4k_near_held", () => hud.PreviewDress(41, 2)),
            ("4l_near_ride", () => hud.PreviewDress(8, 1)),
            ("4m_near_ridden", () => hud.PreviewDress(4, 2)),
            ("4n_near_spray", () => hud.PreviewDress(10, 1)),
            ("4o_near_emote", () => hud.PreviewDress(12, 1)),
            ("5_record_all", () => hud.SetTab(LobbyTab.Record)),
            // R742: a line opened: the newest (Pawn Rush, 2nd) and the fifth (Sword Fight 10 : 6).
            ("5b_record_detail_rush", () => hud.OpenRecordDetailAt(0)),
            ("5c_record_detail_sword", () => hud.OpenRecordDetailAt(4)),
            ("6_record_sword", () => hud.SelectRecordFilter(2)),
            // R1135: Pawn Rush's, the rooms players made's, and a full book's pages (‹ 1 … ›).
            ("6k_record_rush", () => { hud.SetTab(LobbyTab.Record); hud.SelectRecordFilter(1); }),
            ("6l_record_custom", () => { MatchRecords.Preview(CustomExample()); hud.SetTab(LobbyTab.Record); hud.SelectRecordFilter(3); }),
            ("6m_record_pages", () => { MatchRecords.Preview(RankExample(false)); hud.SetTab(LobbyTab.Record); hud.SelectRecordFilter(0); }),
            ("6m2_record_page5", () => Press("rc-page-btn", 5)),
            ("6n_record_example", () => { MatchRecords.Preview(Example()); hud.SelectRecordFilter(0); }),
            // R743: the 순위 page (a tab till R1135) over made-up boards (Rankings.Preview). R745: the friends who are not on the board yet
            // ("12/20판"), this player's neighbours, the second page, profile pictures on some lines. R746: two boards -
            // Pawn Rush's and Sword Fight's, none over both: Pawn Rush's (this player 96th), its friends, its neighbours
            // and its second page, Sword Fight's (322nd), then Sword Fight short of its 20 matches (and its friends),
            // a player short of both, and no Steam.
            ("6b_rank_rush", () => { MatchRecords.Preview(RankExample(false)); PreviewBoards(true, true); hud.SetTab(LobbyTab.Rank); hud.SelectRanking(RankBoard.PawnRush, RankScope.Global); }),
            ("6c_rank_rush_friends", () => hud.SelectRanking(RankBoard.PawnRush, RankScope.Friends)),
            ("6g_rank_rush_around", () => hud.SelectRanking(RankBoard.PawnRush, RankScope.Around)),
            ("6h_rank_rush_page2", () => { hud.SelectRanking(RankBoard.PawnRush, RankScope.Global); hud.TurnRanking(1); }),
            ("6d_rank_sword", () => hud.SelectRanking(RankBoard.SwordFight, RankScope.Global)),
            ("6e_rank_sword_short", () => { MatchRecords.Preview(RankExample(true)); PreviewBoards(true, false); hud.SelectRanking(RankBoard.SwordFight, RankScope.Global); }),
            ("6i_rank_sword_short_friends", () => hud.SelectRanking(RankBoard.SwordFight, RankScope.Friends)),
            ("6j_rank_new", () => { MatchRecords.Preview(Example()); PreviewBoards(false, false); hud.SelectRanking(RankBoard.PawnRush, RankScope.Global); }),
            ("6f_rank_offline", () => { Rankings.Preview(null, null); hud.SelectRanking(RankBoard.PawnRush, RankScope.Global); }),
            ("7_record_empty", () => { MatchRecords.Preview(new RecordBook()); hud.SetTab(LobbyTab.Record); hud.SelectRecordFilter(0); }),
            // R738: the settings window (its own picture: it covers the lobby) with 게임 나가기, then its question.
            ("8_settings", () =>
            {
                SettingsWindow.Close();   // (left from the language before, it would be built again outside this picture)
                RuntimePanels.CaptureTarget = settings;
                try { SettingsWindow.Open(); }
                finally { RuntimePanels.CaptureTarget = null; }
            }),
            // R865: the description panel (shown on hover) with each page's longest description, to see it fits.
            ("8b_settings_desc_voice", () => SettingsDesc("소리", "음성 채팅")),
            ("8c_settings_desc_keys", () => SettingsDesc("조작", "키 설정")),
            ("8d_settings_desc_quality", () => SettingsDesc("화면", "그래픽 품질")),
            ("8e_settings_desc_hud", () => SettingsDesc("게임플레이", "화면 표시")),
            ("8f_settings_desc_access", () => SettingsDesc("접근성", "보기 편하게")),
            ("8g_settings_desc_pad", () => SettingsDesc("조작", "컨트롤러")),   // R1233
            // R1235 (PadPage): the controller's buttons in every mode, two of them held on a made-up pad, one plate under the mouse, and
            // the lines there again on the page before it.
            ("8h_settings_pad_rush", () => { SettingsDesc("조작", "컨트롤러 버튼"); Is("the controller's page", PadPage.Current != null); PadPage.Current?.ShowMode(0); }),
            ("8i_settings_pad_sword", () => { PadPage.Current.ShowMode(1); PadPage.Current.Pick(GamePad.RT); }),
            ("8j_settings_pad_yard", () => { PadPage.Current.ShowMode(2); PadPage.Current.Pick(GamePad.Up); }),
            ("8k_settings_pad_watch", () => { PadPage.Current.ShowMode(3); PadPage.Current.Pick(GamePad.RB); }),
            ("8l_settings_pad_menu", () => { PadPage.Current.ShowMode(4); PadPage.Current.Pick(GamePad.A); }),
            ("8m_settings_pad_held", () => { PadPage.Current.ShowMode(0); PadPage.Current.Pick(GamePad.LS); Hold(GamePad.LS, 1f); }),
            ("8n_settings_pad_plate", () => { Hold(0); XInputPad.Pretend = null; PadPlate(true); }),
            ("8o_settings_pad_after", () => { PadPlate(false); SettingsDesc("조작", "컨트롤러"); Is("the controller's page is gone", PadPage.Current == null); }),
            ("9_settings_quit", SettingsWindow.AskQuitNow),
            // R1009 (the user 12-05: "상대를 찾는 중 이랑 취소 버튼만 남기고 연습장으로 가기는 빼줘"): the lobby's matching card -
            // the search and 매칭 취소 only (R918's yard row - the leader's button, a member's line or button - is gone;
            // the yard's Esc menu is IMGUI, which batch mode does not draw: YardMenuCapture).
            // R1135: the lobby's bottom right - matching, its leader's card (it opens the mode screen again).
            ("10_0_lobby", () => { SettingsWindow.Close(); hud.SetTab(LobbyTab.Play); }),   // (the page has its size after the first picture)
            ("10_lobby_matching", () => { SettingsWindow.Close(); hud.SetTab(LobbyTab.Play); hud.Render(MatchingCard()); Stand(false); }),
            // R1230: a minute and a half without a match, 먼 방도 찾기 beside 매칭 취소 and the line that comes with it; and once it is pressed.
            ("10f_matching_far", () => { var m = MatchingCard(); m.CanLookFar = true; m.BusySub = Loc.F("{0} 대 {1}", 5, 5) + "   01:32"; hud.Render(m); hud.ShowToast(Loc.T("가까운 상대가 없어 조금 먼 상대까지 찾습니다. 움직임이 조금 늦게 보일 수 있습니다.")); }),
            ("10g_matching_far_on", () => { var m = MatchingCard(); m.BusyTitle = Loc.T("먼 방도 찾는 중"); m.BusySub = Loc.F("{0} 대 {1}", 5, 5) + "   01:40"; hud.Render(m); }),
            // R1135: another page while matching runs, its time under 로비; a match found brings the lobby back.
            // 2026-12-23: the block at the top centre against all the rest there can be meanwhile (Clear): six long names, the
            // notices, the party's card beside it.
            ("10p_matching_six", () => { hud.SetTab(LobbyTab.Play); Crowd(true); hud.Render(MatchingCard()); }),
            ("10q_matching_notices", () => { hud.Render(MatchingCard()); hud.SetInvite("체크메이트", 99, 2); hud.ShowToast(Loc.T("파티에 참가했습니다.")); }),
            ("10r_matching_party_card", () => { hud.SetInvite("", 0); hud.Render(MatchingCard()); Press("friends-open"); }),
            // (the chat has a panel of its own: Clear measures against where it stands, FriendChat.uss)
            ("10r2_matching_chat", () => { Press("party-close"); hud.ChattingWith = 12; }),
            ("10r3_matching_settled", () => hud.ChattingWith = 0),   // the six names have found their lines by now
            ("10s_matching_waiting", () => { Crowd(false); Stand(false); var m = Found(Loc.T("파티원들이 경기를 마치기를 기다리는 중"), Loc.T("먼저 나왔어요. 혼자 하려면 파티를 나가세요")); m.BusyTitle = Loc.T("파티원 경기 중"); m.RejoinNote = Loc.F("나갔던 {0} 경기가 아직 진행 중이에요. 내 자리로 돌아갈 수 있어요", Loc.T(GameModes.KingRush.Name)); hud.Render(m); }),
            ("10b_matching_closet", () => { hud.SetTab(LobbyTab.Dress); hud.Render(MatchingCard()); Is("꾸미기 while matching", hud.Tab == LobbyTab.Dress); }),
            ("10c_matching_found", () =>
            {
                var model = MatchingCard();
                model.Matching = false;
                hud.Render(model);
                Is("a match found shows the lobby", hud.Tab == LobbyTab.Play);
            }),
            // R1135: the idle leader's (폰 러쉬 with its size, 소드 파이트 without one, the long version's name), a party too big
            // for Sword Fight, the way back into a left match, a member's, a member whose party is in the practice yard,
            // offline, a room of one's own being made.
            ("12_lobby_pawnrush", () => hud.Render(Picking(GameModes.KingRush.Key, 5, true))),
            ("12b_lobby_sword", () => hud.Render(Picking(GameModes.SwordFight.Key, 4, true))),
            // R1140: 매칭 시작's net in 폰 러쉬, at a few of its moments over the matching card (12n*).
            ("12n1_net", () => { hud.Render(MatchingCard()); hud.PreviewStartShow(.06f); }), ("12n2_net", () => hud.PreviewStartShow(.16f)), ("12n3_net", () => hud.PreviewStartShow(.28f)),
            ("12n4_net", () => hud.PreviewStartShow(.4f)), ("12n5_net", () => hud.PreviewStartShow(.55f)), ("12n6_net", () => hud.PreviewStartShow(.7f)), ("12n7_net", () => hud.PreviewStartShow(.85f)),
            ("12n8_net_away", () => hud.PreviewStartShow(-1f)),
            // and 소드 파이트's cuts; then the ring round the medallion, a few pictures of it as it goes (12s*)
            ("12s0_sword_start", () => hud.Render(Picking(GameModes.SwordFight.Key, 4, true))),
            ("12s1_cut", () => { var m = MatchingCard(); m.ModeKey = GameModes.SwordFight.Key; m.MatchSize = 4; m.BusySub = "00:42"; hud.Render(m); hud.PreviewStartShow(.07f); }),
            ("12s2_cut", () => hud.PreviewStartShow(.15f)), ("12s3_cut", () => hud.PreviewStartShow(.2f)), ("12s4_cut", () => hud.PreviewStartShow(.26f)),
            ("12s5_cut", () => hud.PreviewStartShow(.36f)), ("12s6_cut", () => hud.PreviewStartShow(.5f)), ("12s7_cut", () => hud.PreviewStartShow(.7f)),
            ("12s8_ring", () => hud.PreviewStartShow(-1f)), ("12s9_ring", () => { }), ("12sa_ring", () => { }), ("12sb_ring", () => { }),
            // R1146: 소드 파이트's card, as 폰 러쉬's (10p on), against all the rest there can be meanwhile (Clear), and as it runs
            ("12t1_film_six", () => { Crowd(true); hud.Render(SwordCard()); }),
            ("12t2_film_notices", () => { hud.Render(SwordCard()); hud.SetInvite("체크메이트", 99, 2); hud.ShowToast(Loc.T("파티에 참가했습니다.")); }),
            ("12t3_film_party_card", () => { hud.SetInvite("", 0); hud.Render(SwordCard()); Press("friends-open"); }),
            ("12t4_film_chat", () => { Press("party-close"); hud.ChattingWith = 12; }),
            ("12t5_film_settled", () => hud.ChattingWith = 0),
            ("12t6_film", () => { Crowd(false); Stand(false); hud.Render(SwordCard()); }), ("12t7_film", () => { }), ("12t8_film", () => { }), ("12t9_film", () => { }),
            // its four fights take turns, and any may come first: opened with the second, round the end of the file into the first, and opened with the first, the third and the fourth
            ("12u0_rush_between", () => hud.Render(Picking(GameModes.KingRush.Key, 5, true))),
            ("12u1_second_first", () => { FightFirst(1); hud.Render(Picking(GameModes.SwordFight.Key, 4, true)); }), ("12u2_second", () => { }), ("12u3_second", () => { }), ("12u4_second", () => { }),
            ("12u5_second", () => { long at = FightFrame(); lines.Add("opened with the second fight: frame " + at); Is("the second fight came first", at >= 725 && at < 1439); }),
            ("12u6_round", () => FightTo(2802)), ("12u7_round", () => { }), ("12u8_round", () => { }), ("12u9_round", () => { }), ("12ua_round", () => { }), ("12ub_round", () => { }),
            ("12uc_round", () => { long at = FightFrame(); lines.Add("round the end: frame " + at); Is("the first fight follows the last", at >= 0 && at < 725); }),
            ("12ud_rush_between", () => hud.Render(Picking(GameModes.KingRush.Key, 5, true))),
            ("12ue_first_first", () => { FightFirst(0); hud.Render(SwordCard()); }), ("12uf_first", () => { }), ("12ug_first", () => { }), ("12uh_first", () => { }),
            ("12ui_first", () => { long at = FightFrame(); lines.Add("opened with the first fight: frame " + at); Is("the first fight came first", at >= 0 && at < 725); }),
            ("12uj_rush_between", () => hud.Render(Picking(GameModes.KingRush.Key, 5, true))),
            ("12uk_third_first", () => { FightFirst(2); hud.Render(Picking(GameModes.SwordFight.Key, 4, true)); }), ("12ul_third", () => { }), ("12um_third", () => { }), ("12un_third", () => { }),
            ("12uo_third", () => { long at = FightFrame(); lines.Add("opened with the third fight: frame " + at); Is("the third fight came first", at >= 1439 && at < 2147); }),
            ("12up_rush_between", () => hud.Render(Picking(GameModes.KingRush.Key, 5, true))),
            ("12uq_fourth_first", () => { FightFirst(3); hud.Render(SwordCard()); }), ("12ur_fourth", () => { }), ("12us_fourth", () => { }), ("12ut_fourth", () => { }),
            ("12uu_fourth", () => { long at = FightFrame(); lines.Add("opened with the fourth fight: frame " + at); Is("the fourth fight came first", at >= 2147 && at < 2841); }),
            ("12uv_toss", () => { var first = Tosses(40); lines.Add("40 openings, how often each fight came first: " + string.Join(", ", first)); Is("any fight comes first by chance", System.Array.TrueForAll(first, n => n > 0)); }),
            ("12c_lobby_version", () => hud.Render(Picking(GameModes.PawnRushPlus.Key, 6, true))),
            ("12d_lobby_too_big", () => { var m = Picking(GameModes.SwordFight.Key, 5, true); m.LeastMatchSize = m.PartySize = 5; hud.Render(m); }),
            ("12e_lobby_member", () => hud.Render(Picking(GameModes.KingRush.Key, 5, false))),
            ("12f_lobby_member_yard", () =>
            {
                var model = Picking(GameModes.KingRush.Key, 5, false);
                model.CanBrowseYard = true;
                model.BrowseYardLabel = Loc.T("연습장에서 파티 합류");
                hud.Render(model);
            }),
            ("12g_lobby_rejoin", () =>
            {
                var model = Picking(GameModes.KingRush.Key, 5, true);
                model.CanChangeMode = model.CanChangeSize = model.CanPlay = model.CanBrowseYard = false;
                model.RejoinNote = Loc.F("나갔던 {0} 경기가 아직 진행 중이에요. 내 자리로 돌아갈 수 있어요", Loc.T(GameModes.KingRush.Name));
                model.PlayNote = Loc.T("진행 중인 경기가 끝나기 전에는 새 경기를 시작할 수 없어요");
                hud.Render(model);
            }),
            ("12h_lobby_offline", () => hud.Render(new HudModel { PlayerName = "나이트메어", Version = "capture", ModeKey = GameModes.KingRush.Key, MatchSize = 5, LeastMatchSize = 1,
                                                                  CanRetry = true })),
            ("12i_lobby_room", () =>
            {
                var model = MatchingCard();
                model.Matching = model.CanBrowseYard = false;
                model.BusyTitle = Loc.T("비공개 방");
                model.BusySub = "00:12   2/12";
                model.ShowStart = model.CanStart = true;
                hud.Render(model);
            }),
            // The longest names there can be, whole on the ribbons and in the top bar (WholeNames).
            ("12k_longest_names", () => { SettingsWindow.Close(); hud.SetTab(LobbyTab.Play); var m = Picking(GameModes.KingRush.Key, 5, true); m.PlayerName = Longest[0]; hud.Render(m); Names(true); }),
            // R1135: the mode screen - 폰 러쉬, its 추가판, 소드 파이트, a party too big for it, 방 생성's setup under the picked card
            // (폰 러쉬 추가판 three a side, then 소드 파이트 four, R1147), and over a matching (폰 러쉬's, then 소드 파이트's).
            ("13_mode_pawnrush", () => { hud.SetTab(LobbyTab.Play); hud.Render(Picking(GameModes.KingRush.Key, 5, true)); hud.PreviewModeSelect(GameModes.KingRush.Key, 5); }),
            ("13b_mode_version", () => hud.PreviewModeSelect(GameModes.PawnRushPlus.Key, 5)),
            ("13c_mode_sword", () => hud.PreviewModeSelect(GameModes.SwordFight.Key, 5)),
            ("13d_mode_too_big", () => { var m = Picking(GameModes.KingRush.Key, 6, true); m.LeastMatchSize = m.PartySize = 5; hud.Render(m); hud.PreviewModeSelect(GameModes.SwordFight.Key, 5); }),
            ("13e_mode_room", () => { hud.Render(Picking(GameModes.KingRush.Key, 5, true)); hud.PreviewRoomSetup(GameModes.PawnRushPlus.Key, 3); }),
            ("13f_mode_room_sword", () => hud.PreviewRoomSetup(GameModes.SwordFight.Key, 4)),
            // R1143: the pointer over a corner of each card: its crest leans that way and the light follows (CrestArt).
            ("13i_mode_hover", () => { hud.PreviewModeSelect(GameModes.KingRush.Key, 5); Over("ms-card", 0, .92f, .2f); }),
            ("13j_mode_hover", () => { }),
            ("13k_mode_hover_sword", () => Over("ms-card", 1, .1f, .3f)),
            ("13l_mode_hover_sword", () => { }),
            ("13g_mode_matching", () => { hud.Render(Picking(GameModes.KingRush.Key, 5, true)); hud.PreviewModeSelect(GameModes.KingRush.Key, 5); hud.Render(MatchingCard()); }),
            ("13h_mode_matching_sword", () => { var m = MatchingCard(); m.ModeKey = GameModes.SwordFight.Key; m.MatchSize = 4; m.BusySub = "00:42"; hud.Render(m); }),
            // R1135: the buttons pressed as a player would (Press: what the pointer would hit, then its action), with a stand-in
            // for the party that takes what the HUD sends (Party). A step a picture; what each must send is checked.
            // The tab pressed shuts the mode screen a picture before left open.
            ("14a_press_card", () => { PartyBegin(GameModes.KingRush.Key, 5); hud.Render(Party()); if (hud.ModeSelectOpen) Press("tab-play"); }),
            ("14b_press_draft", () => { Press("mode-card"); Sent("mode screen", ""); }),
            ("14c_press_back", () => { Press("ms-card", 1); Press("ms-back"); Sent("돌아가기 leaves the party's pick", ""); }),
            ("14d_press_open", () => Press("mode-card")),
            // (R1147: Pawn Rush's random match is five a side only; its room still takes six)
            ("14e_press_size", () => { Press("5 대 5"); Sent("a pick is a draft", ""); }),
            ("14f_press_done", () => { Press("ms-done"); Sent("선택 완료", ""); }),
            ("14g_press_open", () => Press("mode-card")),
            ("14h_press_sword", () => { Press("ms-card", 1); Press("ms-done"); Sent("소드 파이트 picked", "mode swordfight"); }),
            ("14i_press_play", () => { Press("play"); Sent("매칭 시작", "size 4|play"); hud.Render(Party()); Guarded("cancel"); }),
            ("14j_press_busy", () => { hud.Render(Party()); Press("mode-card"); Sent("the matching card", ""); }),
            ("14k_press_yard", () => { Press("ms-yard"); Sent("연습장 while matching", "yard"); }),
            ("14l_press_cancel", () => { Press("ms-cancel"); Sent("매칭 취소", "cancel"); }),
            // The search called off in the mode screen: it stays, to pick again.
            ("14n_press_room", () => { Press("ms-room"); Sent("방 생성 opens", ""); }),
            ("14o_press_room_size", () => { Press("5 대 5", 1); Press("ms-card", 0); }),
            ("14p_press_make", () => { Press("ms-done"); Sent("방 만들기", "mode kingrush|room 5"); }),
            ("14q_press_yard", () => { PartyBegin(GameModes.KingRush.Key, 5); hud.PreviewModeSelect(GameModes.KingRush.Key, 5); Press("ms-back"); }),
            ("14r_press_yard", () => { Press("yard"); Sent("연습장", "yard"); PartyEnd(); }),
            // R1135: the top bar and the 전적 page, pressed: the list's filter, a match and back, 순위 and back, the gear.
            ("15a_press_record", () => { MatchRecords.Preview(Example()); PreviewBoards(true, true); hud.SelectRecordFilter(0); hud.SetTab(LobbyTab.Play); Press("tab-record"); Is("전적", hud.Tab == LobbyTab.Record); }),
            ("15b_press_filter", () => { Press("rc-filter", 1); Is("폰 러쉬's piece on the stand", hud.StagePiece == PieceKind.Knight); Press("rc-filter", 0); }),
            ("15b2_press_page", () => Press("rc-page-btn", 2)),
            ("15c_press_match", () => { Press("rc-row", 1); Is("a match opens", hud.RecordDetailOpen); }),
            ("15d_press_list", () => { Press("rd-back"); Is("‹ 목록으로", !hud.RecordDetailOpen); }),
            ("15e_press_rank", () => { Press("lt-rank"); Is("순위", hud.Tab == LobbyTab.Rank); }),
            // R1161: this player's line under the list goes to 내 주변; the arrow keys turn the pages.
            ("15e2_press_pin", () => { Press("rk-pin-row"); Is("내 주변", hud.RankingScope == RankScope.Around); }),
            ("15e3_key_page", () => { hud.SelectRanking(RankBoard.PawnRush, RankScope.Global); Key(KeyCode.RightArrow); }),
            ("15e4_key_page", () => { Is("right arrow: the second page", hud.RankingPage == 1); Key(KeyCode.LeftArrow); }),
            ("15e5_key_page", () => Is("left arrow: the first page again", hud.RankingPage == 0)),
            // The rules: the icon opens them over the list, again closes them; Esc closes them and stays on the page.
            ("15e6_press_rules", () => { Press("rk-info"); Is("the icon opens the rules", hud.RulesOpen); }),
            ("15e7_press_rules", () => { Press("rk-info"); Is("the icon again closes them", !hud.RulesOpen); Press("rk-info"); }),
            ("15e8_key_rules", () => Key(KeyCode.Escape)),
            ("15e9_key_rules", () => Is("Esc closes the rules only", !hud.RulesOpen && hud.Tab == LobbyTab.Rank)),
            ("15f_press_mine", () => { Press("rk-tab", 1); Press("rk-scope", 2); Press("lt-mine"); Is("내 전적", hud.Tab == LobbyTab.Record); }),
            ("15g_press_back", () => { Press("lt-rank"); Press("lt-back"); Is("돌아가기", hud.Tab == LobbyTab.Play); }),
            ("15h_press_gear", () =>
            {
                RuntimePanels.CaptureTarget = settings;
                try { Press("settings-open"); }
                finally { RuntimePanels.CaptureTarget = null; }
                Is("설정", SettingsWindow.IsOpen);
                SettingsWindow.Close();
            }),
            // The lobby's tour on the top bar: the three tabs, the gear (NetworkHudView.Guide.cs, LobbySteps).
            ("16_guide_tabs", () => { SettingsWindow.Close(); hud.SetTab(LobbyTab.Record); hud.SetTab(LobbyTab.Play); hud.Render(Picking(GameModes.KingRush.Key, 6, true)); hud.PreviewGuide(5); }),
            ("16b_guide_gear", () => hud.PreviewGuide(8)),
            // The cards of the top bar's buttons, an invite, joining by code, the short notices.
            // (a card is pressed in the picture after the one it opens in: a button not laid out yet cannot be)
            ("17_friends_open", () => { Ask("EndGuide", false); hud.SetTab(LobbyTab.Record); hud.SetTab(LobbyTab.Play); var m = Picking(GameModes.KingRush.Key, 5, true); m.CanAddBot = m.CanRemoveBot = true; m.Bots = "1"; m.BotsNote = Loc.T("봇 포함 시 비공개 방 전용"); hud.Render(m); Press("friends-open"); }),
            ("17_party_card", () => Press("party-open")),
            ("17b_friends_card", () =>
            {
                hud.SetFriends(new List<FriendInfo>
                {
                    new FriendInfo { Id = 11, Name = "체크메이트", Presence = FriendPresence.InGame, Detail = Loc.T("로비") },
                    new FriendInfo { Id = 12, Name = "캐슬링", Presence = FriendPresence.Online },
                    new FriendInfo { Id = 13, Name = "Endgame", Presence = FriendPresence.Away },
                    new FriendInfo { Id = 14, Name = "폰스타", Presence = FriendPresence.Offline },
                }, new ulong[] { 11 });
                Press("party-friends");
            }),
            ("17d_code_window", () => { Press("friends-close"); Ask("OpenCode", false); }),
            ("17d2_code_room", () => { Ask("OpenCode", true); Type("code", "42 6890 6151"); }),
            ("17d3_code_wrong", () => { Ask("OpenCode", true); Type("code", "abc 6890"); }),
            ("17e_invite", () => { Press("code-close"); hud.SetInvite("체크메이트", 99); }),
            ("17f_toast", () => { hud.SetInvite("", 0); hud.ShowToast(Loc.T("파티에 참가했습니다.")); }),
            ("17g_toast_error", () => hud.ShowToast(Loc.T("Steam 순위표를 불러오지 못했습니다"), true)),
            // A name pressed: a member's voice off. A match found; a member back first; the way back into a match.
            ("17h_voice_menu", () => { VoiceBoard.Running = true; Ask("ToggleVoiceMenu", 1); }),
            ("17i_match_found", () => { Stand(false); Ask("CloseVoiceMenu"); VoiceBoard.Running = false; hud.Render(Found(Loc.T("상대를 찾았습니다"), "")); }),
            ("17j_match_waiting", () => { Stand(false); var m = Found(Loc.T("파티원들이 경기를 마치기를 기다리는 중"), Loc.T("먼저 나왔어요. 혼자 하려면 파티를 나가세요")); m.BusyTitle = Loc.T("파티원 경기 중"); hud.Render(m); }),
            // Windows with a panel of their own over the lobby: a friend's 1:1 chat beside the friends' card.
            ("18_friend_chat", () =>
            {
                hud.Render(Picking(GameModes.KingRush.Key, 5, true));
                Press("friends-open");
                Over(() =>
                {
                    var host = new GameObject("Friend chat");
                    var chat = host.AddComponent<FriendChatWindow>();
                    chat.Build();
                    var book = new FriendChatBook();
                    double now = Time.realtimeSinceStartupAsDouble;
                    book.Add(12, false, "지금 한 판 할래?", now - 400);
                    book.Add(12, false, "폰 러쉬 3 대 3", now - 395);
                    book.Add(12, true, "좋아! 파티 보낼게", now - 200);
                    book.Add(12, false, "ㅇㅋ 기다릴게", now - 20);
                    chat.Connect(book, _ => "캐슬링", _ => Loc.T("이 게임 중"), (_, __) => "", _ => FriendPresence.InGame);
                    chat.BesideFriends = true;
                    chat.BottomGap = hud.SideCardsBottom;
                    chat.Open(12);
                    return host;
                });
            }),
            ("19_name_change", () => { if (Find("friends-close", 0) != null) Press("friends-close"); Name("나이트메어", true, null); }),
            ("19b_name_first", () => Name("", false, null)),
            ("19c_name_idea", () => Name("폰", false, "Suggest")),
            ("19d_name_longest", () => Name(Longest[0], true, null)),
            // R1135: the keys, down the way they come from the keyboard (LegacyKeys.Pretend). Each looks at what the last one did.
            ("20a_key_mode", () => { MatchRecords.Preview(Example()); Ask("EndGuide", false); PartyBegin(GameModes.KingRush.Key, 5); hud.SetTab(LobbyTab.Codex); hud.SetTab(LobbyTab.Play); Key(KeyCode.M); }),
            ("20b_key_done", () => { Is("M: the mode screen", hud.ModeSelectOpen); Key(KeyCode.Return); }),
            ("20c_key_mode", () => { Is("Enter: 선택 완료", !hud.ModeSelectOpen); sent.Clear(); Key(KeyCode.M); }),
            ("20d_key_back", () => { Is("M again", hud.ModeSelectOpen); Key(KeyCode.Escape); }),
            ("20e_key_friends", () => { Is("Esc: back from the mode screen", !hud.ModeSelectOpen && !SettingsWindow.IsOpen); Sent("nothing changed", ""); Key(KeyCode.F); }),
            ("20f_key_shut", () => { Is("F: the friends", hud.FriendsOpen); Key(KeyCode.Escape); }),
            ("20g_key_settings", () => { Is("Esc: the friends shut, no more", !hud.FriendsOpen && !SettingsWindow.IsOpen); Key(KeyCode.Escape); }),
            ("20h_key_settings", () => { Is("Esc: the settings", SettingsWindow.IsOpen); Key(KeyCode.Escape); }),
            ("20i_key_card", () => { Is("Esc: the settings shut", !SettingsWindow.IsOpen); hud.SetTab(LobbyTab.Dress); hud.PreviewDress(Peek<List<int>>("dsShown")[0]); Key(KeyCode.RightArrow); }),
            ("20j_key_row", () => { Is("→: the next card", Card() == 1); Key(KeyCode.DownArrow); }),
            ("20k_key_left", () => { Is("↓: the row below", Card() == 1 + CourtInventory.SwordPieces); Key(KeyCode.LeftArrow); }),
            ("20l_key_up", () => { Is("←: the one before", Card() == CourtInventory.SwordPieces); Key(KeyCode.UpArrow); }),
            ("20m_key_stop", () => { Is("↑: the row above", Card() == 0); hud.OpenNear(); Key(KeyCode.Space); }),
            ("20n_key_turn", () => { Is("Space on 크게 보기: it stands", hud.NearOpen && stage.GoodStill); Key(KeyCode.Space); }),
            ("20o_key_next", () => { Is("Space: it turns", !stage.GoodStill); Key(KeyCode.RightArrow); }),
            ("20p_key_before", () => { Is("→: the next on 크게 보기", hud.NearOpen && Card() == 1); Key(KeyCode.LeftArrow); }),
            ("20q_key_wear", () => { Is("←: the one before there", hud.NearOpen && Card() == 0); hud.PreviewDress(4, 1); worn = CourtCloset.Worn(4); }),
            ("20qa_key_wear", () => Key(KeyCode.Return)),
            ("20r_key_leave", () => { Is("Enter: 장착하기 / 장착 해제", hud.NearOpen && CourtCloset.Worn(4) != worn); Key(KeyCode.Escape); }),
            ("20s_key_lobby", () => { Is("Esc: back to 꾸미기", !hud.NearOpen && hud.Tab == LobbyTab.Dress); Key(KeyCode.Escape); }),
            ("20t_key_goal", () => { Is("Esc: back to the lobby", hud.Tab == LobbyTab.Play && !SettingsWindow.IsOpen); hud.OpenGoal(0); Key(KeyCode.DownArrow); }),
            ("20u_key_prize", () => { Is("↓: the next challenge", Peek<int>("goalPicked") == 1); Key(KeyCode.Return); }),
            ("20v_key_piece", () => { Is("Enter: its prize in 꾸미기", hud.Tab == LobbyTab.Dress && Peek<int>("dressItem") == CourtInventory.Prize(1)); hud.SelectCodex(PieceKind.Pawn, 0); hud.SetTab(LobbyTab.Codex); Key(KeyCode.RightArrow); }),
            ("20w_key_type", () => { Is("→: the next piece", hud.CodexKind == PieceKind.Rook); hud.SetTab(LobbyTab.Play); Ask("OpenCode", false); Key(KeyCode.M); }),
            ("20x_key_typed", () => { Is("M while typing is a letter", !hud.ModeSelectOpen && hud.IsTyping); Key(KeyCode.Escape); }),
            ("20y_key_start", () => { Is("Esc: the code window shut", !hud.IsTyping && !SettingsWindow.IsOpen); sent.Clear(); Key(KeyCode.Return); }),
            // R1234: Enter in the lobby is the chat's (ChatTypingCheck opens it there); it starts nothing.
            ("20z_key_match", () => { Sent("Enter in the lobby: no matching", ""); Press("play"); hold = Time.unscaledTime; }),
            ("20za_key_match", () => { Is("(0.6 s of the double press guard gone)", Time.unscaledTime - hold > .6f); Sent("매칭 시작 pressed", "play"); sent.Clear(); Key(KeyCode.M); }),
            ("20zb_key_stay", () => { Is("M while matching: the mode screen", hud.ModeSelectOpen); Key(KeyCode.Return); }),
            ("20zc_key_out", () => { Is("Enter there calls nothing off", hud.ModeSelectOpen); Sent("nothing", ""); Key(KeyCode.Escape); }),
            ("20zd_key_end", () => { Is("Esc: the lobby, still matching", !hud.ModeSelectOpen && partyBusy); partyBusy = false; hud.Render(Party()); PartyEnd(); }),
            // R1135: a double click is one press of what it is on, not a second one of what comes there (NetworkHudView.SecondHalf).
            ("21a_click", () => { MatchRecords.Preview(Example()); Ask("EndGuide", false); PartyBegin(GameModes.KingRush.Key, 5); hud.SetTab(LobbyTab.Codex); hud.SetTab(LobbyTab.Play); }),
            ("21b_click_tab", () => { Click("tab-dress"); Is("one click: 꾸미기", hud.Tab == LobbyTab.Dress); }),
            ("21c_twice_back", () => { Click("lt-back", 0, 2); Is("돌아가기 twice: the lobby, not 다음 도전과제", hud.Tab == LobbyTab.Play); }),
            ("21d_mode", () => { Click("mode-card"); Is("the mode screen", hud.ModeSelectOpen); }),
            ("21e_twice_done", () => { Click("ms-done", 0, 2); Is("선택 완료 twice: the lobby", !hud.ModeSelectOpen); Sent("no matching", ""); }),
            ("21f_near", () => { hud.SetTab(LobbyTab.Dress); hud.PreviewDress(5, 1); Is("크게 보기", hud.NearOpen); }),
            ("21g_twice_near_back", () => { Click("lt-back", 0, 2); Is("돌아가기 twice there: 꾸미기", !hud.NearOpen && hud.Tab == LobbyTab.Dress); }),
            ("21h_twice_buy", () => { Click("ds-main", 0, 2); Is("구매하기 twice: asked, not bought", !CourtCloset.Owned(5) && Peek<bool>("dressConfirm")); }),
            ("21i_buy", () => { Click("ds-main", 0, 2); Is("구매 확정 twice: bought, not put on or off", CourtCloset.Owned(5) && !CourtCloset.Worn(5)); hud.PreviewDress(9); }),
            ("21j_twice_goal", () => { Click("ds-main", 0, 2); Is("도전과제 보기 twice: its own challenge", hud.Tab == LobbyTab.Goals && Peek<int>("goalPicked") == CourtInventory.GoalFor(9)); }),
            ("21k_two_buttons", () =>
            {
                hud.SetTab(LobbyTab.Dress);
                hud.PreviewDress(5, 1);
                var middle = new Vector2(640f, 330f) * 1f;
                Point(EventType.MouseDown, middle, 1);
                Point(EventType.MouseDown, middle, 0);
                Point(EventType.MouseUp, middle, 1);
                Point(EventType.MouseUp, middle, 0);
            }),
            ("21ka_near_notice", () => hud.ShowToast(Loc.F("{0} 장착 완료", CourtCloset.Name(5)))),
            ("21l_let_go", () => { Click("lt-back"); Is("both buttons let go: the buttons work", !hud.NearOpen); hud.SetTab(LobbyTab.Play); }),
            // the short notice on every page: at its foot, on nothing of it
            ("21m_notice_codex", () => { hud.SetTab(LobbyTab.Codex); hud.ShowToast(Loc.T("파티 코드를 복사했어요")); }),
            ("21n_notice_record", () => { hud.SetTab(LobbyTab.Record); hud.ShowToast(Loc.T("파티 코드를 복사했어요")); }),
            ("21o_notice_mode", () => { hud.SetTab(LobbyTab.Play); Press("mode-card"); hud.ShowToast(Loc.T("파티 코드를 복사했어요")); }),
            ("21p_notice_end", () => { Press("ms-back"); PartyEnd(); }),
            // R1142: the medal banner coming, up, turning over to a second prize, the longest names, going; the card at the bottom left.
            ("30_goal_coming", () => { hud.SetTab(LobbyTab.Play); hud.Render(Picking(GameModes.KingRush.Key, 5, true)); hud.PreviewGoalBanner(new[] { 0, 3 }, .4f); }),
            ("30b_goal", () => hud.PreviewGoalBanner(new[] { 0, 3 }, 2f)),
            ("30c_goal_turning", () => hud.PreviewGoalBanner(new[] { 0, 3 }, 4.52f)),
            ("30d_goal_turning", () => hud.PreviewGoalBanner(new[] { 0, 3 }, 4.78f)),
            ("30e_goal_second", () => hud.PreviewGoalBanner(new[] { 0, 3 }, 6.5f)),
            ("30f_goal_going", () => hud.PreviewGoalBanner(new[] { 0, 3 }, 8.85f)),
            ("30g_goal_blade", () => { hud.PreviewGoalBanner(null, -1f); hud.PreviewGoalBanner(new[] { 1 }, 2f); }),
            ("30ga_invite", () => { hud.PreviewGoalBanner(null, -1f); hud.SetInvite("체크메이트", 99, 0); }),
            ("30h_goal_invite", () => hud.PreviewGoalBanner(new[] { 2 }, 2f)),
            ("30i_goal_notice", () => { hud.SetInvite("", 0); hud.ShowToast(Loc.T("파티 코드를 복사했어요")); hud.PreviewGoalBanner(new[] { 2 }, 2f); }),
            ("30j_card_coming", () => { hud.PreviewGoalBanner(null, -1f); hud.PreviewGoalCard(1, 3, 4, .22f); }),
            ("30k_card_filling", () => hud.PreviewGoalCard(1, 3, 4, 1.1f)),
            ("30l_card", () => hud.PreviewGoalCard(1, 3, 4, 3f)),
            ("30m_card_away", () => hud.PreviewGoalCard(1, 3, 4, -1f)),
            // The same by itself, from matches written into the book as the game does it.
            ("31_match_done", () =>
            {
                MatchRecords.Preview(new RecordBook());
                hud.Render(Picking(GameModes.SwordFight.Key, 3, true));
                Is("a new player: nothing at the bottom left, no dot", !Up("next-goal") && !Up("goal-banner") && !CourtCloset.UnseenNews);
                Ask("StepGoalShow", true);   // as the lobby comes back from the match
                Played(GameModes.SwordFight.Key, RecordResult.Loss, 3);
                // (R1262: one match is not always a crown)
                hud.ShowReceipt(CourtCloset.TryTakeReceipt(out string crowns) ? crowns : Loc.F("경기 보상으로 왕관 {0}개를 받았어요", 1));
                Ahead(.3f);
                Is("the lobby stands a moment first", !Up("goal-banner"));
                Ahead(1.6f);
                Is("the first medal, the crowns' line waiting", Up("goal-banner") && Peek<int>("bannerFace") == 0 && Peek<string>("receipt") != null);
            }),
            ("31b_second", () => { Ahead(3.6f); Is("the second in its place", Up("goal-banner") && Peek<int>("bannerFace") == 3); }),
            ("31c_card", () => { Ahead(5f); Is("then the card and the crowns' line; the dot stays", !Up("goal-banner") && Up("next-goal") && Up("toast") && Peek<string>("receipt") == null && Peek<int>("goalShown") == 1 && Seen(Peek<VisualElement>("goalDot"))); }),
            ("31d_after", () => { Ahead(5f); Is("and the lobby is empty again", !Up("next-goal") && !Up("goal-banner")); }),
            ("31e_goals_opened", () => { hud.OpenGoal(0); Ahead(.1f); Is("도전과제 opened: no dot", !CourtCloset.UnseenNews); }),
            ("31f_cut", () =>
            {
                hud.SetTab(LobbyTab.Play);
                for (int i = 0; i < 4; i++) Played(GameModes.KingRush.Key, RecordResult.Win, 0);
                Ahead(1.4f);
                Is("five matches over a rematch", Up("goal-banner") && Peek<int>("bannerFace") == 1);
                hud.Render(MatchingCard());
                Ahead(.6f);
                Is("matching began: it goes", !Up("goal-banner") && !Up("next-goal"));
            }),
            ("31g_again", () => { hud.Render(Picking(GameModes.KingRush.Key, 5, true)); Ahead(3f); Is("not read yet, so it comes again", Up("goal-banner") && Peek<int>("bannerFace") == 1); }),
            ("31h_pressed", () => { Click("goal-banner"); Is("pressed: 꾸미기 on its prize, no dot", hud.Tab == LobbyTab.Dress && Peek<int>("dressItem") == CourtInventory.Prize(1)); }),
            ("31i_back", () => { Is("and it is told", !CourtCloset.UnseenNews); hud.SetTab(LobbyTab.Play); Ahead(1.2f); Is("then only what came on", !Up("goal-banner") && Up("next-goal") && Peek<int>("goalShown") == 2); }),
            ("31j_end", () => { Ahead(6f); MatchRecords.Preview(Example()); Ahead(1f); Is("another's book: nothing to tell", !Up("next-goal") && !Up("goal-banner")); }),
            // R1237: the screens by controller alone. Each step looks at what the one before it did; what the stick can never come to is an error.
            ("43a_pad_lobby", () => { PadLayers(); SettingsWindow.Close(); Ask("EndGuide", false); PartyBegin(GameModes.KingRush.Key, 5); hud.SetTab(LobbyTab.Codex); hud.SetTab(LobbyTab.Play); Tap(GamePad.X); }),
            ("43b_pad_codex", () => { PadAt("the lobby"); Is("the lobby begins on 매칭 시작", PadFocus.Chosen != null && PadFocus.Chosen.ClassListContains("fb-gold")); Tap(GamePad.RB); }),
            ("43c_pad_goals", () => { Is("RB: 기물 도감", hud.Tab == LobbyTab.Codex); PadAt("기물 도감"); Tap(GamePad.RB); }),
            ("43d_pad_record", () => { Is("RB: 도전과제", hud.Tab == LobbyTab.Goals); PadAt("도전과제"); Tap(GamePad.RB); }),
            ("43e_pad_dress", () => { Is("RB: 전적", hud.Tab == LobbyTab.Record); PadAt("전적"); Tap(GamePad.RB); }),
            ("43f_pad_around", () => { Is("RB: 상점", hud.Tab == LobbyTab.Dress); PadAt("상점"); Tap(GamePad.RB); }),
            ("43g_pad_card", () => { Is("RB once more: 로비", hud.Tab == LobbyTab.Play); PadUnder(Find("mode-card", 0)); PadFocus.To(Find("mode-card", 0)); }),
            // Any key is the keyboard's at once, any button the pad's; a stick still held as a key goes down does not take it back.
            ("43g1_pad_key", () => { Is("what is chosen lies under the pointer", padUnder == 1); Key(KeyCode.LeftShift); }),
            ("43g2_pad_back", () => { Is("a key: the keyboard's", !GamePad.Showing && !PadFocus.Active); Tap(GamePad.X); }),
            ("43g3_pad_stick", () => { Is("a button: the pad's", GamePad.Showing && PadFocus.Active); Hold(0, 0f, new Vector2(0f, -.9f)); }),
            ("43g4_pad_key", () => { Is("a stick held: the pad's", GamePad.Showing); Key(KeyCode.LeftShift); }),
            ("43g5_pad_back", () => { Is("a key with the stick held: the keyboard's, and it stays so", !GamePad.Showing); Tap(GamePad.X); }),
            ("43g6_pad_stick", () => { Is("a button: the pad's again", GamePad.Showing); Key(KeyCode.LeftShift); }),
            ("43g7_pad_stick", () => { Is("a key again", !GamePad.Showing); Hold(0, 0f, new Vector2(.9f, 0f)); }),
            ("43g8_pad_card", () => { Is("a stick tilted anew: the pad's", GamePad.Showing); Hold(0); PadFocus.To(Find("mode-card", 0)); }),
            // B held calls the matching off, a short B does not, nor one held on a card or in the settings.
            ("43ga_pad_match", () => { partyBusy = true; hud.Render(Party()); sent.Clear(); Tap(GamePad.B); }),
            ("43gb_pad_hold", () => { Sent("a short B while matching", ""); Is("(it only went back)", !SettingsWindow.IsOpen && partyBusy); Hold(GamePad.B); }),
            ("43gc_pad_hold", () => { }),
            ("43gd_pad_hold", () => Sent("B held", "cancel")),
            ("43ge_pad_again", () => { Sent("B held on: once", ""); Hold(0); partyBusy = true; hud.Render(Party()); Press("friends-open"); }),
            ("43gf_pad_card", () => { Is("the party's card over the matching", Up("party-card") || hud.FriendsOpen); sent.Clear(); Hold(GamePad.B); }),
            ("43gg_pad_card", () => Is("B: the card shuts", !Up("party-card") && !hud.FriendsOpen)),
            ("43gh_pad_modes", () => { Sent("the B that shut the card, held on", ""); Hold(0); Press("mode-card"); }),
            ("43gi_pad_modes", () => { Is("the mode screen while matching", hud.ModeSelectOpen); sent.Clear(); Hold(GamePad.B); }),
            ("43gj_pad_modes", () => { }),
            ("43gk_pad_room", () => { Sent("B held on the mode screen", "cancel"); Hold(0); if (hud.ModeSelectOpen) Press("ms-back"); }),
            ("43gl_pad_card", () => { sent.Clear(); hud.Render(Party()); PadFocus.To(Find("mode-card", 0)); }),
            ("43h_pad_mode", () => { Is("on the mode card", PadFocus.Chosen == Find("mode-card", 0)); Tap(GamePad.A); }),
            ("43i_pad_back", () => { Is("A: the mode screen", hud.ModeSelectOpen); Is("it begins on a mode, not on the gear", PadFocus.Chosen != null && !PadFocus.Chosen.ClassListContains("a-top")); PadAt("the mode screen"); Tap(GamePad.B); }),
            ("43j_pad_friends", () => { Is("B: the lobby", !hud.ModeSelectOpen); Is("back on the mode card", PadFocus.Chosen == Find("mode-card", 0)); PadFocus.To(Find("friends-open", 0)); }),
            ("43k_pad_friends", () => Tap(GamePad.A)),
            ("43l_pad_shut", () => { Is("A: the friends' card", hud.FriendsOpen); PadAt("the friends' card"); Tap(GamePad.B); }),
            ("43m_pad_code", () => { Is("B: it shuts", !hud.FriendsOpen); Ask("OpenCode", true); }),
            ("43n_pad_digit", () => { Is("the number's keyboard is out", PadKeyboard.IsOpen); PadAt("the number's keyboard"); Tap(GamePad.A); }),
            ("43o_pad_rub", () => { Is("A: a digit", Peek<TextField>("code").value == "3"); Tap(GamePad.X); }),
            ("43p_pad_done", () => { Is("X: it is gone", Peek<TextField>("code").value == ""); Tap(GamePad.Menu); }),
            ("43q_pad_window", () => { Is("Menu: the keyboard shuts, the window stays", !PadKeyboard.IsOpen && Up("code-modal")); PadAt("the number's window"); Tap(GamePad.B); }),
            ("43r_pad_settings", () => { Is("B: the window shuts", !Up("code-modal") && !SettingsWindow.IsOpen); Tap(GamePad.Menu); }),
            ("43s_pad_page", () => { Is("Menu: the settings", SettingsWindow.IsOpen); PadAt("the settings"); Tap(GamePad.RB); }),
            ("43t_pad_value", () => { PadAt("the settings' second tab"); SettingsDesc("조작", "컨트롤러"); PadFocus.To(SettingsRoot().Q(className: "s2-track")); padSens = GameSettings.Float("padsens", 1f); }),
            ("43u_pad_value", () => { Is("on the speed's rail", PadFocus.Chosen != null && PadFocus.Chosen.ClassListContains("s2-track")); PadAt("the controller's settings"); Tap(GamePad.Left); }),
            // A value is changed only once A has taken it in hand; until then left and right go past it.
            ("43u1_pad_past", () => { Is("left: past the value, which stays", !PadFocus.Chosen.ClassListContains("s2-track") && Mathf.Abs(GameSettings.Float("padsens", 1f) - padSens) < .01f); PadFocus.To(SettingsRoot().Q(className: "s2-track")); }),
            ("43u2_pad_hand", () => { Is("not in hand yet", !PadFocus.Adjusting); Tap(GamePad.A); }),
            ("43u3_pad_hand", () => { Is("A: in hand", PadFocus.Adjusting); Tap(GamePad.Right); }),
            ("43v_pad_value", () => { Is("right: a step more", GameSettings.Float("padsens", 1f) > padSens + .05f); Tap(GamePad.Left); }),
            ("43v1_pad_let", () => { Is("left: as it was", Mathf.Abs(GameSettings.Float("padsens", 1f) - padSens) < .01f); Tap(GamePad.B); }),
            ("43v2_pad_let", () => { Is("B: let go, nothing else", SettingsWindow.IsOpen && !PadFocus.Adjusting && PadFocus.Chosen.ClassListContains("s2-track")); Tap(GamePad.A); }),
            ("43v3_pad_down", () => { Is("A: in hand again", PadFocus.Adjusting); Tap(GamePad.Down); }),
            ("43v4_pad_arrows", () => { Is("down: let go, the next row", !PadFocus.Adjusting && !PadFocus.Chosen.ClassListContains("s2-track")); SettingsDesc("화면", "그래픽 품질"); PadFocus.To(SettingsRoot().Q(className: "s2-ar").parent); }),
            ("43v5_pad_arrows", () => { Is("on a value with arrows", PadFocus.Chosen != null && PadFocus.Chosen.Q(className: "s2-ar") != null); PadAt("the graphics"); padWas = PadFocus.Chosen.Q<Label>(className: "s2-vt").text; Tap(GamePad.A); }),
            ("43v6_pad_arrows", () => { Is("A: in hand, the value as it was", PadFocus.Adjusting && PadFocus.Chosen.Q<Label>(className: "s2-vt").text == padWas); Tap(GamePad.Right); }),
            ("43v7_pad_arrows", () => { Is("right: another one, still in hand", PadFocus.Adjusting && PadFocus.Chosen.Q<Label>(className: "s2-vt").text != padWas); Tap(GamePad.Left); }),
            ("43v8_pad_arrows", () => { Is("left: back", PadFocus.Chosen.Q<Label>(className: "s2-vt").text == padWas); Tap(GamePad.A); }),
            ("43w_pad_list", () => { Is("A: let go", !PadFocus.Adjusting); SettingsDesc("화면", "디스플레이"); PadFocus.To(SettingsRoot().Q(className: "s2-dd")); }),
            ("43x_pad_list", () => Tap(GamePad.A)),
            ("43y_pad_list", () => { Is("A: the list, on what is set", PadFocus.Chosen != null && PadFocus.Chosen.ClassListContains("s2-opt-on")); PadAt("a list"); Tap(GamePad.B); }),
            ("43z_pad_quit", () => { Is("B: the list shuts, the window stays", SettingsWindow.IsOpen && PadFocus.Chosen != null && PadFocus.Chosen.ClassListContains("s2-dd")); SettingsWindow.AskQuitNow(); }),
            ("43za_pad_plate", () => { Is("the question begins on 취소", PadFocus.Chosen is Button stay && stay.text == Loc.T("취소")); PadAt("the question"); Tap(GamePad.B); }),
            ("43zb_pad_plate", () => { SettingsDesc("조작", "컨트롤러 버튼"); PadPage.Current?.ShowMode(4); PadFocus.To(SettingsRoot().Q(className: "pm-plate")); }),
            ("43zc_pad_out", () => { PadAt("the controller's page"); Tap(GamePad.B); }),
            ("43zd_pad_name", () => { Is("B: the settings shut", !SettingsWindow.IsOpen); Name("폰", true, null); }),
            ("43ze_pad_name", () => { PadAt("the name"); PadFocus.To(over.GetComponent<UIDocument>().rootVisualElement.Q("name-field")); }),
            ("43zf_pad_hangul", () => Tap(GamePad.A)),
            ("43zg_pad_hangul", () => { Is("A on the line: the keyboard", PadKeyboard.IsOpen); PadAt("the keyboard"); PadType(0); }),
            ("43zh_pad_hangul", () => PadType(1)),
            ("43zi_pad_hangul", () => PadType(2)),
            ("43zj_pad_shift", () => { Is("three keys: " + NameTyped(), NameTyped() == "폰" + (Loc.Lang == "ko" ? "킹" : string.Concat(PadKeysOf()))); Tap(GamePad.LB); }),
            ("43zk_pad_english", () => { Tap(GamePad.RB); }),
            ("43zl_pad_end", () => { PadAt("the English keyboard"); Tap(GamePad.B); }),
            ("43zm_pad_end", () => { Is("B: the keyboard shuts", !PadKeyboard.IsOpen); PadLayersEnd(); PartyEnd(); }),
            // R1233: the controller, with a made-up pad (XInputPad.Pretend: the real cursor is left alone). First the menus ...
            ("40a_pad_back", () => { SettingsWindow.Close(); Ask("EndGuide", false); PartyBegin(GameModes.KingRush.Key, 5); hud.SetTab(LobbyTab.Codex); hud.SetTab(LobbyTab.Play); Hold(GamePad.B); }),
            ("40b_pad_up", () => { Is("pad B with nothing open: nothing", !SettingsWindow.IsOpen && !hud.ModeSelectOpen); Is("pad: its marks", GamePad.Showing && GameSettings.KeyCap(GameKey.Use) == "X"); Hold(0); }),
            ("40c_pad_menu", () => Hold(GamePad.Menu)),
            ("40d_pad_up", () => { Is("pad Menu: the settings", SettingsWindow.IsOpen); Hold(0); }),
            ("40e_pad_back", () => Hold(GamePad.B)),
            ("40f_pad_held", () => { Is("pad B: the settings shut", !SettingsWindow.IsOpen); Hear(); Hold(GamePad.A | GamePad.X); }),
            // ... then as in a match: the buttons that came along, all of them afresh, a stick at rest, the bishop's rope.
            ("40g_pad_match", () => { Is("pad A and X in a menu: no jump, no skill", padJumps == 0 && padUses == 0); padPlays = true; }),
            ("40h_pad_up", () => { Is("still held in the match: nothing yet", padJumps == 0 && padUses == 0 && !GameSettings.Held(GameKey.Use)); Hold(0); }),
            ("40i_pad_all", () => { Hear(); Hold(GamePad.A | GamePad.X | GamePad.Y | GamePad.LB | GamePad.RB, 1f, new Vector2(0f, 1f), new Vector2(1f, 0f)); }),
            ("40j_pad_rest", () =>
            {
                Is("A X Y RT RB: once each", padJumps == 1 && padUses == 1 && padSkills == 1 && padShoves == 1 && padUlts == 1);
                Is("LT and LB held", GameSettings.Held(GameKey.Grab) && GameSettings.Sprint);
                Is("the left stick: ahead", (GameSettings.Move - Vector2.up).magnitude < .01f);
                Is("the right stick: to the right", padTurned.x > 1f && Mathf.Abs(padTurned.y) < .01f);
                Hold(0, 0f, new Vector2(.1f, .1f), new Vector2(-.1f, .1f));
            }),
            ("40k_pad_rope", () => { Is("inside the dead zone: still", GameSettings.Move == Vector2.zero && GamePad.Look == Vector2.zero); Hear(); padRope = true; }),
            ("40l_pad_rope", () => Hold(GamePad.Down)),
            ("40m_pad_away", () => { Is("d-pad down on the rope: the wheel, not the start", padReeled < 0f && padHomes == 0); padRope = false; Hold(0); }),
            ("40n_pad_down", () => { Hear(); Hold(GamePad.Down); }),
            ("40o_pad_end", () => { Is("d-pad down without it: the start", padHomes == 1); padPlays = false; XInputPad.Pretend = null; PartyEnd(); }),
            // 12-30, the user: a chat out on the screen goes in at the first Esc, typing in it or not, and only the next Esc is the
            // settings' - in the lobby, in a room and with a friend's 1:1 window open; the real lobby under the real chat.
            ("42a_esc", () => { SettingsWindow.Close(); Ask("EndGuide", false); PartyBegin(GameModes.KingRush.Key, 5); hud.SetTab(LobbyTab.Codex); hud.SetTab(LobbyTab.Play); EscChat(); }),
            ("42b_esc", () => { Is("the lobby's chat stands out", !EscIn() && !escChat.IsOpen); Key(KeyCode.Escape); }),
            ("42c_esc", () => { Is("Esc: the chat goes in, no settings", EscIn() && !SettingsWindow.IsOpen); Key(KeyCode.Escape); }),
            ("42d_esc", () => { Is("Esc again: the settings", SettingsWindow.IsOpen); Key(KeyCode.Escape); }),
            ("42e_esc", () => { Is("Esc: the settings shut", !SettingsWindow.IsOpen); Key(KeyCode.Return); }),
            ("42f_esc", () => { Is("Enter: the chat out and typing", !EscIn() && escChat.IsOpen); Key(KeyCode.Escape); }),
            ("42g_esc", () => { Is("Esc while typing: the chat goes in, no settings", EscIn() && !escChat.IsOpen && !SettingsWindow.IsOpen); Key(KeyCode.Escape); }),
            ("42h_esc", () => { Is("Esc again: the settings", SettingsWindow.IsOpen); SettingsWindow.Close(); escChat.Where = ChatBox.Layout.Room; }),
            ("42i_esc", () => { Is("a room's chat stands out", !EscIn()); Key(KeyCode.Escape); }),
            ("42j_esc", () => { Is("Esc in a room: the chat goes in, no settings", EscIn() && !SettingsWindow.IsOpen); Key(KeyCode.Return); }),
            ("42k_esc", () => { Is("Enter in a room: out and typing", !EscIn() && escChat.IsOpen); Key(KeyCode.Escape); }),
            ("42l_esc", () => { Is("Esc while typing in a room: in, no settings", EscIn() && !escChat.IsOpen && !SettingsWindow.IsOpen); Key(KeyCode.Escape); }),
            ("42m_esc", () => { Is("Esc again in a room: the settings", SettingsWindow.IsOpen); SettingsWindow.Close(); escChat.Where = ChatBox.Layout.Lobby; EscFold(false); escFriend.Open(12); }),
            ("42n_esc", () => { Is("the friend window and the chat are out", escFriend.IsOpen && !EscIn()); Key(KeyCode.Escape); }),
            ("42o_esc", () => { Is("Esc: both go in, no settings", !escFriend.IsOpen && EscIn() && !SettingsWindow.IsOpen); Key(KeyCode.Escape); }),
            ("42p_esc", () => { Is("Esc again: the settings", SettingsWindow.IsOpen); SettingsWindow.Close(); EscFold(false); Key(KeyCode.F); }),
            ("42q_esc", () => { Is("F: the friends' card, the chat out", hud.FriendsOpen && !EscIn()); Key(KeyCode.Escape); }),
            ("42r_esc", () => { Is("Esc: the card alone", !hud.FriendsOpen && !EscIn() && !SettingsWindow.IsOpen); PlayerPrefs.SetInt(EscKey, escSaved); PartyEnd(); }),
        };
        // 42*: the chat and a friend's window over the lobby. What the lobby's chat was left as is put back at the end.
        static ChatBox escChat;
        static FriendChatWindow escFriend;
        static int escSaved;
        const System.Reflection.BindingFlags EscAny = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic;
        static string EscKey => (string)typeof(ChatBox).GetField("FoldKey", EscAny).GetValue(null);
        static bool EscIn() => (bool)typeof(ChatBox).GetProperty("Folded", EscAny).GetValue(escChat);
        static void EscFold(bool up) => typeof(ChatBox).GetMethod("Fold", EscAny).Invoke(escChat, new object[] { up, false });
        static void EscChat()
        {
            escSaved = PlayerPrefs.GetInt(EscKey, 0);
            Over(() =>
            {
                var host = new GameObject("Esc chat");
                // Each on an object of its own: a panel under another's object would join it.
                var own = new GameObject("Chat");
                own.transform.SetParent(host.transform, false);
                escChat = own.AddComponent<ChatBox>();
                escChat.Build();
                var log = new ChatLog();
                log.Add(ChatChannel.Party, 12, "캐슬링", "한 판 더 하자", false, false, Time.realtimeSinceStartupAsDouble - 10);
                escChat.Connect(log, c => c == ChatChannel.Party || c == ChatChannel.All, (_, __) => "");
                escChat.Where = ChatBox.Layout.Lobby;
                EscFold(false);
                var other = new GameObject("Esc friend");
                other.transform.SetParent(host.transform, false);
                escFriend = other.AddComponent<FriendChatWindow>();
                escFriend.Build();
                escFriend.Connect(new FriendChatBook(), _ => "캐슬링", _ => "", (_, __) => "", _ => FriendPresence.InGame);
                return host;
            });
        }
        static bool worn;
        static float hold, shownAt;

        // R1233: the made-up pad and what the match hears of it, looked at once a frame (PadTick).
        static bool padPlays, padRope;
        static int padJumps, padUses, padSkills, padShoves, padUlts, padHomes, padFrame;
        static float padReeled;
        static Vector2 padTurned;

        static void Hold(int buttons, float triggers = 0f, Vector2 left = default, Vector2 right = default) => XInputPad.Pretend = new XInputPad.Pad
        {
            connected = true, buttons = (ushort)buttons, leftTrigger = triggers, rightTrigger = triggers, rawLeft = left, rawRight = right, left = left, right = right,
        };

        // R1237: a button pressed and let go within the step.
        static int tapUntil;
        static float padSens;
        static string padWas;
        static void Tap(int buttons) { Hold(buttons); tapUntil = Time.frameCount + 4; }

        // Whether the panel takes this to lie under the pointer.
        static int padUnder;
        static void PadUnder(VisualElement e)
        {
            padUnder = 0;
            if (e == null) return;
            e.RegisterCallback<PointerEnterEvent>(_ => padUnder++);
            e.RegisterCallback<PointerLeaveEvent>(_ => padUnder--);
        }

        static RenderTexture padRing, padKeys;
        static bool padSensHad;

        // The ring and the keyboard on the screen, each into a picture of its own; whatever opens meanwhile goes into the settings window's.
        static void PadLayers()
        {
            RenderTexture Make(string name)
            {
                var texture = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32) { name = "Lobby capture (" + name + ")" };
                texture.Create();
                targets.Add(texture);
                return texture;
            }
            padSensHad = PlayerPrefs.HasKey(PadSensKey);
            RuntimePanels.CaptureTarget = settings;
            PadRing.CaptureTarget = padRing = Make("ring");
            PadKeyboard.CaptureTarget = padKeys = Make("keyboard");
            PadRing.Renew();
        }

        static string PadSensKey => (string)typeof(GameSettings).GetProperty("Prefix", EscAny).GetValue(null) + "padsens";

        static void PadLayersEnd()
        {
            if (!padSensHad) GameSettings.Forget("padsens");   // (this PC's Editor has the same settings)
            RuntimePanels.CaptureTarget = PadRing.CaptureTarget = PadKeyboard.CaptureTarget = null;
            XInputPad.Pretend = null;
            tapUntil = 0;
            PadRing.Renew();
            padRing = padKeys = null;
        }

        // What is chosen there, and that the stick comes to everything that can be.
        static void PadAt(string where)
        {
            var missed = new List<string>();
            int all = PadFocus.Reach(missed);
            var at = PadFocus.Chosen;
            string what = at == null ? "nothing" : (at.name + " " + string.Join(".", at.GetClasses()) + " " + (at as TextElement)?.text).Trim();
            lines.Add($"pad {where} {Loc.Lang}: {all} to choose, on {what}");
            if (at == null) errors.Add($"pad {where}: nothing is chosen");
            foreach (var one in missed) errors.Add($"pad {where}: the stick never comes to {one}");
        }

        static string[] PadKeysOf() => Loc.Lang == "ko" ? new[] { "ㅋ", "ㅣ", "ㅇ" } : Loc.Lang == "ru" ? new[] { "й", "ц", "у" } : new[] { "q", "w", "e" };

        static void PadType(int nth)
        {
            string key = PadKeysOf()[nth];
            var box = PadKeyboard.Board?.Q("pkb-" + key);
            if (box == null) { errors.Add("no key " + key); return; }
            PadFocus.To(box);
            tapUntil = 0;
            box.schedule.Execute(() => Tap(GamePad.A)).StartingIn(300);
        }

        static string NameTyped() => over.GetComponent<UIDocument>().rootVisualElement.Q<TextField>("name-field").value;

        // The mouse comes to the name plate of the controller's X and holds it, or lets it go.
        static void PadPlate(bool down)
        {
            var window = SettingsRoot();
            var plate = window?.Query<Button>(className: "pm-plate").ToList().Find(b => b.Q<Label>(className: "pm-name").text == Loc.T("기물 스킬"));
            if (plate == null) { errors.Add("no plate of the controller's X"); return; }
            void Send(EventBase e) { using (e) { e.target = plate; plate.SendEvent(e); } }
            var system = new Event { type = down ? EventType.MouseDown : EventType.MouseUp, button = 0, mousePosition = plate.worldBound.center };
            if (down) Send(PointerEnterEvent.GetPooled(system));
            Send(down ? PointerDownEvent.GetPooled(system) : (EventBase)PointerUpEvent.GetPooled(system));
        }

        static VisualElement SettingsRoot()
        {
            const System.Reflection.BindingFlags any = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic;
            object window = typeof(SettingsWindow).GetField("current", any)?.GetValue(null);
            return window == null ? null : typeof(SettingsWindow).GetField("root", any)?.GetValue(window) as VisualElement;
        }

        static void Hear()
        {
            padJumps = padUses = padSkills = padShoves = padUlts = padHomes = 0;
            padReeled = 0f;
            padTurned = Vector2.zero;
        }

        static void PadTick()
        {
            if (!XInputPad.Pretend.HasValue || padFrame == Time.frameCount) return;
            padFrame = Time.frameCount;
            if (tapUntil > 0 && Time.frameCount >= tapUntil) { tapUntil = 0; Hold(0); }
            if (GameSettings.Pressed(GameKey.Jump)) padJumps++;
            if (GameSettings.Pressed(GameKey.Use)) padUses++;
            if (GameSettings.Pressed(GameKey.Skill)) padSkills++;
            if (GameSettings.Pressed(GameKey.Shove)) padShoves++;
            if (GamePad.Pressed(GamePad.Ultimate)) padUlts++;
            if (GamePad.Pressed(GamePad.Down)) padHomes++;
            padReeled += GamePad.Reel;
            padTurned += GamePad.Look;
            if (padPlays) GamePad.GameWaits();   // (a match whose cursor is not taken: the cursor itself is never locked here)
            if (padRope) GamePad.TakeReel();
        }

        // R1142: a match into the book on show, as MatchRecords.Finish does it (a book on show is never saved).
        static ulong playedMatch = 9000;

        static void Played(string mode, RecordResult result, int knockouts)
        {
            CourtCloset.Refresh();
            var record = new MatchRecord { Match = ++playedMatch, Mode = mode, Result = result, Knockouts = knockouts, Piece = PieceKind.Rook, Ours = 5, Theirs = 5, CountsToWin = result == RecordResult.Win, When = DateTimeOffset.UtcNow.ToUnixTimeSeconds() };
            MatchRecords.Book.Add(record);
            CourtCloset.OnMatchSaved(record);
        }

        // The banner and the card run on that far now; each step takes this frame's time.
        static void Ahead(float seconds)
        {
            float step = Mathf.Clamp(Time.unscaledDeltaTime, .001f, .05f);
            for (int i = Mathf.CeilToInt(seconds / step); i > 0; i--) Ask("StepGoalShow", false);
        }

        static bool Up(string name)
        {
            var e = hud.GetComponent<UIDocument>().rootVisualElement.Q(name);
            return e != null && e.style.display.keyword == StyleKeyword.Undefined && e.style.display.value != DisplayStyle.None;
        }

        // The pointer itself on a button's middle, `times` quickly one after another, as from the mouse: the panel finds what is there.
        static void Click(string what, int nth = 0, int times = 1)
        {
            var button = Find(what, nth);
            if (button == null) { errors.Add("click: no button on the screen: " + what); return; }
            var at = button.worldBound.center;
            for (int i = 0; i < times; i++)
            {
                Point(EventType.MouseDown, at, 0, i + 1);
                Point(EventType.MouseUp, at, 0, i + 1);
            }
        }

        static void Point(EventType type, Vector2 at, int button, int clicks = 1)
        {
            var top = hud.GetComponent<UIDocument>().rootVisualElement.panel.visualTree;
            var system = new Event { type = type, mousePosition = at, button = button, clickCount = clicks, pointerType = UnityEngine.PointerType.Mouse };
            EventBase e = type == EventType.MouseDown ? PointerDownEvent.GetPooled(system) : type == EventType.MouseUp ? PointerUpEvent.GetPooled(system) : (EventBase)PointerMoveEvent.GetPooled(system);
            using (e) top.SendEvent(e);
        }

        // The pointer moved to a share of a button's width and height.
        static void Over(string what, int nth, float across, float down)
        {
            var button = Find(what, nth);
            if (button == null) { errors.Add("over: no button on the screen: " + what); return; }
            var box = button.worldBound;
            Point(EventType.MouseMove, new Vector2(box.x + box.width * across, box.y + box.height * down), 0);
        }

        // Down for the whole of the next frame.
        static void Key(KeyCode key)
        {
            LegacyKeys.Pretend = key;
            LegacyKeys.PretendFrame = Time.frameCount + 1;
        }

        // ModeFilm's own: which fight comes first when the sword film is opened next, where the film is, and to go there.
        const System.Reflection.BindingFlags Kept = System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
        static void FightFirst(int fight) => typeof(ModeFilm).GetField("fight", Kept).SetValue(null, fight);
        static UnityEngine.Video.VideoPlayer FightPlayer()
        {
            var film = (ModeFilm)typeof(ModeFilm).GetField("current", Kept).GetValue(null);
            return film == null ? null : film.GetComponent<UnityEngine.Video.VideoPlayer>();
        }
        static long FightFrame() { var player = FightPlayer(); return player == null ? -1 : player.frame; }
        static void FightTo(long at) { var player = FightPlayer(); if (player != null) player.frame = at; }
        // The film opened and let go so many times: how often each fight would have come first.
        static int[] Tosses(int times)
        {
            var first = new int[4];
            for (int i = 0; i < times; i++)
            {
                var player = FightPlayer();
                if (player != null) Object.DestroyImmediate(player.gameObject);
                first[(int)typeof(ModeFilm).GetField("fight", Kept).GetValue(null)]++;
                ModeFilm.Show(ModeFilm.SwordVideo);
            }
            return first;
        }

        // The lobby's own field.
        static T Peek<T>(string name) => (T)typeof(NetworkHudView)
            .GetField(name, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).GetValue(hud);

        // The place of 꾸미기's picked thing among those shown.
        static int Card() => Peek<List<int>>("dsShown").IndexOf(Peek<int>("dressItem"));
        // `-captureOnly 10,11`: only the pictures whose names start so (Run-LobbyTabsCapture.ps1 -Only).
        static (string name, Action show)[] run = Shots, picked = Shots;

        // The leader of a party of two random matching for Pawn Rush five a side; the yard may be gone to (the mode
        // screen's 연습장).
        static HudModel MatchingCard() => new HudModel
        {
            Online = true, PlayerName = "나이트메어", FriendsOnline = 3, Version = "capture", Leader = true,
            ModeKey = GameModes.KingRush.Key, PartySize = 2, PartyCode = "123456", Bots = "0",
            MatchSize = 5, MatchSizes = MatchFormat.Sizes(false), LeastMatchSize = 2, RoomSeats = 10,   // R962: while matching the row is fixed

            Busy = true, Matching = true, BusyTitle = Loc.T("상대를 찾는 중"), BusySub = Loc.F("{0} 대 {1}", 5, 5) + "   00:42", MatchTimer = "00:42", CanCancel = true,
            CanBrowseYard = true,
        };
        static HudModel SwordCard() { var m = MatchingCard(); m.ModeKey = GameModes.SwordFight.Key; m.MatchSize = 4; m.BusySub = "00:42"; return m; }
        // The lobby idle, a party of two; the leader may pick and go to the practice yard, a member may not.
        static HudModel Picking(string mode, int size, bool leader) => new HudModel
        {
            Online = true, PlayerName = "나이트메어", FriendsOnline = 3, Version = "capture", Leader = leader,
            ModeKey = mode, CanChangeMode = leader, PartySize = 2, PartyCode = "123456", Bots = "0",
            MatchSize = size, MatchSizes = MatchFormat.Sizes(false), LeastMatchSize = 2, CanChangeSize = leader, RoomSeats = size * 2,
            CanPlay = leader, CanCreateTest = leader, CanInvite = true, CanJoinParty = true, CanJoinMatch = leader, CanLeaveParty = true, CanCopyParty = true,
            CanBrowseYard = leader,
        };
        // ---------- R1135: pressing the buttons ----------

        static readonly List<string> sent = new List<string>();
        static NetworkHudView wiredHud;
        static string partyMode, keptMode;
        static int partySize, keptSize;
        static bool partyBusy, kept;

        // A party of two that takes what the HUD sends. The pick saved on this PC (LobbyPick, PlayerPrefs, which the open
        // Editor shares) is put back in PartyEnd.
        static void PartyBegin(string mode, int size)
        {
            if (!kept) { kept = true; keptMode = PlayerPrefs.GetString("cf.lobby.mode", ""); keptSize = PlayerPrefs.GetInt("cf.lobby.size", 0); }
            partyMode = mode;
            partySize = size;
            partyBusy = false;
            sent.Clear();
            if (wiredHud != hud)
            {
                wiredHud = hud;
                hud.PickMode += m => { sent.Add("mode " + m); partyMode = m; };
                hud.PickSize += n => { sent.Add("size " + n); partySize = n; };
                hud.Play += () => { sent.Add("play"); partyBusy = true; };
                hud.Cancel += () => { sent.Add("cancel"); partyBusy = false; };
                hud.CreateRoom += n => sent.Add("room " + n);
                hud.BrowseYard += () => sent.Add("yard");
                hud.LookFar += () => sent.Add("far");
            }
            hud.Render(Party());
        }

        static void PartyEnd()
        {
            if (!kept) return;
            kept = false;
            if (keptMode == "") PlayerPrefs.DeleteKey("cf.lobby.mode"); else PlayerPrefs.SetString("cf.lobby.mode", keptMode);
            if (keptSize == 0) PlayerPrefs.DeleteKey("cf.lobby.size"); else PlayerPrefs.SetInt("cf.lobby.size", keptSize);
            PlayerPrefs.Save();
        }

        static HudModel Party()
        {
            var model = partyBusy ? MatchingCard() : Picking(partyMode, partySize, true);
            model.ModeKey = partyMode;
            model.MatchSize = partySize;
            if (partyBusy) model.BusySub = MatchFormat.Fixed(partyMode) > 0 ? "00:42" : Loc.F("{0} 대 {1}", partySize, partySize) + "   00:42";
            return model;
        }

        static void Sent(string step, string expected)
        {
            string got = string.Join("|", sent);
            sent.Clear();
            if (got == expected) lines.Add($"press {step}: '{got}'");
            else errors.Add($"press {step}: sent '{got}', expected '{expected}'");
            hud.Render(Party());
        }

        static void Is(string step, bool so)
        {
            if (so) lines.Add("press " + step + ": as it should");
            else errors.Add("press " + step + ": did not happen");
        }

        // Whether the piece on the page's stand holds that sword (LobbyStage.SkinSword / OwnSword name them).
        static bool InHand(string sword)
        {
            var stage = LobbyStage.Current;
            return stage != null && stage.GetComponentsInChildren<Transform>().Any(t => t.name == sword);
        }

        // The button by its name, by its words (the current language's), or the `nth` of a class; shown ones only.
        static Button Find(string what, int nth)
        {
            var root = hud.GetComponent<UIDocument>().rootVisualElement;
            string words = Loc.T(what);
            if (what.EndsWith(" 대 " + what[0])) words = Loc.F("{0} 대 {1}", what[0], what[0]);
            Button Shown(IEnumerable<Button> list, int n) => list.Where(b =>
            {
                for (VisualElement p = b; p != null; p = p.parent) if (p.resolvedStyle.display == DisplayStyle.None) return false;
                return b.worldBound.width > 1f;
            }).Skip(n).FirstOrDefault();
            var all = root.Query<Button>().ToList();
            return Shown(all.Where(b => b.name == what), 0) ?? Shown(all.Where(b => b.ClassListContains(what)), nth) ?? Shown(all.Where(b => b.text == words), nth);
        }

        static Button Hit(Button button)
        {
            for (VisualElement e = button.panel.Pick(button.worldBound.center); e != null; e = e.parent) if (e is Button hit) return hit;
            return null;
        }

        static void Press(string what, int nth = 0)
        {
            var button = Find(what, nth);
            if (button == null) { errors.Add("press: no button on the screen: " + what); return; }
            if (!button.enabledInHierarchy) { errors.Add("press: off: " + what); return; }
            var hit = Hit(button);
            // A card's own middle may lie under a button of its own.
            if (hit != button && !button.Contains(hit)) { errors.Add($"press: {what} is covered by {hit?.name ?? "nothing"}"); return; }
            var actions = (Dictionary<Button, Action>)typeof(NetworkHudView)
                .GetField("actions", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).GetValue(hud);
            if (!actions.TryGetValue(button, out var action)) { errors.Add("press: no action: " + what); return; }
            action();
        }

        // What only the lobby itself calls (a card opened by a press elsewhere, a tour's end).
        static void Ask(string what, params object[] with)
        {
            var method = typeof(NetworkHudView).GetMethod(what, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            if (method == null) { errors.Add("the lobby has no " + what); return; }
            method.Invoke(hud, with);
        }

        static void Type(string field, string text)
        {
            var box = hud.GetComponent<UIDocument>().rootVisualElement.Q<TextField>(field);
            if (box == null) errors.Add("no field " + field); else box.value = text;
        }

        // A window with a panel of its own (over the lobby's), drawn into the settings window's picture and laid over the rest.
        static readonly HashSet<string> OverShots = new HashSet<string> { "43ze_pad_name", "43zf_pad_hangul", "43zg_pad_hangul", "43zh_pad_hangul", "43zi_pad_hangul", "43zj_pad_shift", "43zk_pad_english", "43zl_pad_end", "43zm_pad_end", "42a_esc", "42b_esc", "42c_esc", "42d_esc", "42e_esc", "42f_esc", "42g_esc", "42h_esc", "42i_esc", "42j_esc", "42k_esc", "42l_esc", "42m_esc", "42n_esc", "42o_esc", "42p_esc", "42q_esc", "42r_esc", "1c_play_chat", "18_friend_chat", "19_name_change", "19b_name_first", "19c_name_idea", "19d_name_longest" };
        static GameObject over;

        // The party on the board; its empty spot is gone while the party is busy, as in the game (LobbyBootstrap.BuildLineup).
        static List<LineupEntry> party;
        static bool spot;

        static void Stand(bool open)
        {
            if (party == null || spot == open) return;
            spot = open;
            party.RemoveAll(p => p.Invite);
            if (open) party.Add(new LineupEntry { Invite = true });
            stage.Show(party);
            hud.SetLineup(party, stage.View);
        }

        // A full party, its names as long as they can be; or the usual two again.
        static void Crowd(bool six)
        {
            party.RemoveAll(p => p.Id > 12 || p.Invite);
            if (six) for (ulong id = 13; id <= 16; id++) party.Add(new LineupEntry { Id = id, Name = Longest[id % 2] });
            spot = six;   // a full party has no empty spot; so the next pictures leave it standing (DropOver) and its names settle
            stage.Show(party);
            hud.SetLineup(party, stage.View);
        }

        // ---------- the matching's block at the top centre (NetworkHudView.StationMove.cs) ----------

        static bool Seen(VisualElement element)
        {
            for (var e = element; e != null; e = e.parent)
                if (e.resolvedStyle.display == DisplayStyle.None || e.resolvedStyle.visibility != Visibility.Visible || e.resolvedStyle.opacity < .02f) return false;
            return element.worldBound.width > 0f && element.worldBound.height > 0f;
        }

        // Where a text's letters are, not its box.
        static Rect Letters(TextElement text)
        {
            var box = text.contentRect;
            var full = text.MeasureTextSize(text.text, 0f, VisualElement.MeasureMode.Undefined, 0f, VisualElement.MeasureMode.Undefined);
            bool wraps = text.resolvedStyle.whiteSpace == WhiteSpace.Normal && full.x > box.width;
            bool cut = text.resolvedStyle.textOverflow == TextOverflow.Ellipsis && full.x > box.width;
            float w = wraps || cut ? box.width : full.x, h = wraps ? box.height : full.y;
            string align = text.resolvedStyle.unityTextAlign.ToString();
            float x = align.EndsWith("Left") ? box.x : align.EndsWith("Right") ? box.xMax - w : box.center.x - w * .5f;
            float y = align.StartsWith("Upper") ? box.y : align.StartsWith("Lower") ? box.yMax - h : box.center.y - h * .5f;
            return text.LocalToWorld(new Rect(x, y, w, h));
        }

        // The user 2026-12-23: "크기 다른 UI글을 가리는 지 검증해". Whenever the block is at the top: it is inside the window, no words
        // of anything else are under or over it (4 px round it), and its own words are inside its plates.
        static void Clear(string picture)
        {
            var root = hud.GetComponent<UIDocument>().rootVisualElement;
            var block = root.Q("bottom-right");
            if (block == null || !Peek<bool>("stationUp") || Peek<float>("glideHeld") >= 0f || !Seen(block)) return;
            var plates = block.Query<Button>().ToList().Where(Seen).ToList();
            if (plates.Count == 0) return;
            var page = root.worldBound;
            string nearest = "";
            float gap = float.MaxValue;
            int looked = 0;
            foreach (var plate in plates)
            {
                var at = plate.worldBound;
                if (at.xMin < page.xMin || at.xMax > page.xMax || at.yMin < page.yMin || at.yMax > page.yMax) errors.Add($"{picture}: {plate.name} is out of the window {at}");
                if (hud.ChattingWith != 0 && at.xMax > page.xMax - 374f) errors.Add($"{picture}: {plate.name} is under the 1:1 chat {at}");
            }
            foreach (var text in root.Query<TextElement>().ToList())
            {
                if (string.IsNullOrWhiteSpace(text.text) || !Seen(text)) continue;
                var letters = Letters(text);
                if (block.Contains(text))
                {
                    var home = plates.FirstOrDefault(p => p.Contains(text));
                    if (home == null || home == text) continue;
                    var inside = home.worldBound;
                    if (letters.xMin < inside.xMin || letters.xMax > inside.xMax || letters.yMin < inside.yMin - 1f || letters.yMax > inside.yMax + 1f)
                        errors.Add($"{picture}: '{text.text}' runs out of {home.name}: {letters} in {inside}");
                    continue;
                }
                looked++;
                foreach (var plate in plates)
                {
                    var at = plate.worldBound;
                    float dx = Mathf.Max(0f, Mathf.Max(at.xMin - letters.xMax, letters.xMin - at.xMax)), dy = Mathf.Max(0f, Mathf.Max(at.yMin - letters.yMax, letters.yMin - at.yMax));
                    float far = Mathf.Sqrt(dx * dx + dy * dy);
                    if (far < gap) { gap = far; nearest = text.text.Replace("\n", " "); }
                    if (far < 4f) errors.Add($"{picture}: '{text.text}' {letters} meets {plate.name} {at}");
                }
            }
            var whole = block.worldBound;
            lines.Add($"clear {picture} {Width}x{Height}@{menuSize} {Loc.Lang}: the block {whole.width:0}x{whole.height:0} at ({whole.x:0}, {whole.y:0}) of {page.width:0}x{page.height:0}; {looked} other texts, the nearest '{nearest}' {gap:0} px away");
        }

        // Two names of twelve Korean letters on the board, or the usual ones.
        static readonly string[] Usual = { "나이트메어", "龙骑士" }, Longest = { "가나다라마바사아자차카타", "폰러쉬를사랑하는기사단장" };
        static bool longest;

        static void Names(bool long_)
        {
            if (party == null || longest == long_) return;
            longest = long_;
            for (int i = 0; i < Usual.Length; i++) { var p = party[i]; p.Name = (long_ ? Longest : Usual)[i]; party[i] = p; }
            stage.Show(party);
            hud.SetLineup(party, stage.View);
        }

        // Before another state: what the last one put up goes, unless this one has it too.
        static void DropOver(string next)
        {
            Stand(true);
            Names(false);
            if (over == null || OverShots.Contains(next ?? "")) return;
            Object.DestroyImmediate(over);
            over = null;
        }

        static void Over(Func<GameObject> build)
        {
            if (over != null) Object.DestroyImmediate(over);
            RuntimePanels.CaptureTarget = settings;
            try { over = build(); }
            finally { RuntimePanels.CaptureTarget = null; }
            foreach (var document in over.GetComponentsInChildren<UIDocument>())
            {
                if (document.panelSettings == null) continue;
                document.panelSettings.colorClearValue = new Color(0f, 0f, 0f, 0f);
                document.panelSettings.scale = menuSize;
            }
        }

        static void Name(string now, bool renaming, string then) => Over(() =>
        {
            var host = new GameObject("Name screen");
            var screen = host.AddComponent<NameScreen>();
            screen.Build(now, renaming);
            if (then != null)
                typeof(NameScreen).GetMethod(then, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(screen, null);
            return host;
        });

        // The moment a match is found, as the lobby's model has it.
        static HudModel Found(string title, string note)
        {
            var m = Picking(GameModes.KingRush.Key, 5, true);
            m.Busy = m.ShowMatch = true;
            m.Found = note == "";
            m.BusyTitle = Loc.T("상대를 찾았습니다");
            m.BusySub = "00:42   10/10";
            m.MatchKicker = Loc.F("{0} 랜덤 매칭", Loc.T(GameModes.KingRush.Name));
            m.MatchTitle = title;
            m.MatchNote = note;
            m.MatchTimer = "00:42";
            m.RoomSeats = 10;
            m.OursFilled = 5;
            m.TheirsFilled = note == "" ? 5 : 0;
            return m;
        }

        // Right after the row changed under the pointer a press must go nowhere (NetworkHudView.StationGuard).
        static void Guarded(string what)
        {
            var root = hud.GetComponent<UIDocument>().rootVisualElement;
            var button = root.Q<Button>(what);
            if (button == null || button.pickingMode != PickingMode.Ignore) errors.Add("press: " + what + " takes the second half of a double click");
            else lines.Add("press " + what + ": shut to a double click");
        }

        static readonly HashSet<string> SettingsShots = new HashSet<string>
        {
            "8_settings", "8b_settings_desc_voice", "8c_settings_desc_keys", "8d_settings_desc_quality",
            "8e_settings_desc_hud", "8f_settings_desc_access", "8g_settings_desc_pad", "9_settings_quit",
            "8h_settings_pad_rush", "8i_settings_pad_sword", "8j_settings_pad_yard", "8k_settings_pad_watch", "8l_settings_pad_menu",
            "8m_settings_pad_held", "8n_settings_pad_plate", "8o_settings_pad_after",
        };

        // R865: opens a page of the open settings window and shows its longest description as a hover would. The
        // window keeps its schema private, so this reads it by reflection (capture tool only).
        static void SettingsDesc(string tabName, string pageName)
        {
            const System.Reflection.BindingFlags any = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Static
                | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic;
            var type = typeof(SettingsWindow);
            object window = type.GetField("current", any)?.GetValue(null);
            if (window == null) { errors.Add("settings window not open for " + tabName); return; }
            var tabs = type.GetField("tabs", any)?.GetValue(window) as System.Collections.IList;
            if (tabs == null) { errors.Add("settings tabs not found"); return; }
            static object Get(object o, string field) => o.GetType().GetField(field, any)?.GetValue(o);
            for (int t = 0; t < tabs.Count; t++)
            {
                if ((string)Get(tabs[t], "Name") != tabName) continue;
                var pages = (Array)Get(tabs[t], "Pages");
                for (int p = 0; p < pages.Length; p++)
                {
                    var page = pages.GetValue(p);
                    if ((string)Get(page, "Name") != pageName) continue;
                    type.GetField("tabIndex", any).SetValue(null, t);
                    type.GetField("pageIndex", any).SetValue(null, p);
                    type.GetMethod("ShowTab", any).Invoke(window, null);
                    string label = "", desc = "";
                    foreach (var section in (Array)Get(page, "Sections"))
                        foreach (var item in (Array)Get(section, "Items"))
                        {
                            string d = Loc.T((string)Get(item, "Desc") ?? "");
                            if (d.Length > desc.Length) { desc = d; label = Loc.T((string)Get(item, "Label") ?? ""); }
                        }
                    type.GetMethod("Describe", any).Invoke(window, new object[] { label, desc, null });
                    lines.Add($"settings {tabName}/{pageName}: longest description '{label}' ({desc.Length} chars)");
                    return;
                }
            }
            errors.Add($"settings page not found: {tabName}/{pageName}");
        }
        static RenderTexture settings;
        static string switchTo;

        static LobbyTabsCapture()
        {
            EditorApplication.playModeStateChanged += OnPlayMode;
            if (SessionState.GetBool(ExitKey, false) && !EditorApplication.isPlayingOrWillChangePlaymode)
                EditorApplication.delayCall += CompleteExit;
        }

        [MenuItem("ChessFight/Development/Capture/Lobby Tabs (Play)", false, 300)]
        public static void RunMenu() => RunPlayBatch();

        public static void RunPlayBatch()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            EditorSceneManager.playModeStartScene = null;
            SessionState.SetBool(ActiveKey, true);
            SessionState.SetBool(ExitKey, false);
            SessionState.SetInt(CodeKey, 1);
            playRequestedAt = editorIdleAt = EditorApplication.timeSinceStartup;
            EditorApplication.update -= BeginPlayWhenIdle;
            EditorApplication.update += BeginPlayWhenIdle;
        }

        static void BeginPlayWhenIdle()
        {
            double now = EditorApplication.timeSinceStartup;
            if (now - playRequestedAt > 90f)
            {
                EditorApplication.update -= BeginPlayWhenIdle;
                SessionState.SetBool(ActiveKey, false);
                Debug.LogError("[LobbyTabsCapture] FAIL: Editor startup did not settle before Play Mode");
                if (Application.isBatchMode) EditorApplication.Exit(1);
                return;
            }
            if (EditorApplication.isCompiling || EditorApplication.isUpdating) { editorIdleAt = now; return; }
            if (now - editorIdleAt < 2f) return;
            EditorApplication.update -= BeginPlayWhenIdle;
            EditorApplication.isPlaying = true;
        }

        static void OnPlayMode(PlayModeStateChange change)
        {
            if (change == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(ActiveKey, false)) Begin();
            if (change == PlayModeStateChange.EnteredEditMode && SessionState.GetBool(ExitKey, false)) CompleteExit();
        }

        static void Begin()
        {
            errors.Clear();
            lines.Clear();
            index = held = 0;
            beganAt = EditorApplication.timeSinceStartup;
            Directory.CreateDirectory(Folder);
            Application.logMessageReceived += OnLog;
            lines.Add("R736 lobby tabs capture: the lobby stage and HUD with no Steam, a made-up party and record book.");
            // R749: `-captureLanguage zh-Hans` (Run-LobbyTabsCapture.ps1 -Language) shows the pictures in that language.
            // Loc.Use only, never GameLanguage.Pick: nothing goes into PlayerPrefs, which this PC's open Editor shares.
            string language = CaptureLanguage();
            // R865: `-captureSwitch` builds the lobby in Korean and changes to the language just before the first
            // picture, as a player who picks it in the settings does: what is already on screen must follow (Loc.Again).
            switchTo = Array.IndexOf(Environment.GetCommandLineArgs(), "-captureSwitch") >= 0 && language.Length > 0 ? language : null;
            if (switchTo != null) lines.Add("built in Korean, switching to " + switchTo + " before the first picture");
            var argv = Environment.GetCommandLineArgs();
            int onlyAt = Array.IndexOf(argv, "-captureOnly");
            string[] only = onlyAt >= 0 && onlyAt + 1 < argv.Length ? argv[onlyAt + 1].Split(',') : null;
            run = picked = only == null ? Shots : Shots.Concat(Films()).Concat(FoundFilms()).Where(s => only.Any(p => p.Length > 0 && s.name.StartsWith(p))).ToArray();
            if (only != null) lines.Add("only the pictures starting " + string.Join(" / ", only) + ": " + run.Length);
            // R1135: `-captureLanguage ko,en,ru` takes the pictures again in each, the HUD built anew (its layout is translated
            // once, as it is built), into a folder of its own; one Unity start for them all.
            languages.Clear();
            foreach (var l in language.Split(',')) if (l.Trim().Length > 0) languages.Enqueue(l.Trim());
            perLanguage = languages.Count > 1;
            if (switchTo == null) NextLanguage(); else languages.Clear();
            try
            {
                MatchRecords.Preview(Example());

                stage = new GameObject("Lobby Stage").AddComponent<LobbyStage>();
                stage.Build();
                Targets();
                // R738: the menu sounds are there and play (MenuSound; nothing can be heard in batch mode).
                foreach (MenuSound.Kind kind in Enum.GetValues(typeof(MenuSound.Kind)))
                {
                    if (kind == MenuSound.Kind.None) continue;
                    var clip = Resources.Load<AudioClip>("UiSound/Menu" + kind);
                    if (clip == null) errors.Add("missing sound Resources/UiSound/Menu" + kind);
                    else lines.Add($"sound Menu{kind}: {clip.length:0.000} s, {clip.frequency} Hz, {clip.channels} ch");
                    MenuSound.Play(kind);
                }
                BuildHud();
            }
            catch (Exception e)
            {
                errors.Add(e.ToString());
                Finish(1);
                return;
            }
            EditorApplication.update -= Tick;
            EditorApplication.update += Tick;
        }

        static readonly Queue<string> languages = new Queue<string>();
        static bool perLanguage;
        static string folder = Folder;

        static void NextLanguage()
        {
            folder = Folder;
            if (languages.Count == 0) return;
            // R1135: "ko@1280x536" a window of that shape, "ko@1280x720@1.15" the settings' 메뉴 크기 too, and "ko=5_/6b" only these
            // pictures of the run's.
            string entry = languages.Dequeue();
            string[] own = entry.Split('='), parts = own[0].Split('@');
            string language = parts[0];
            string[] size = (parts.Length > 1 ? parts[1] : "1280x720").Split('x');
            Width = int.Parse(size[0]);
            Height = int.Parse(size[1]);
            menuSize = parts.Length > 2 ? float.Parse(parts[2], System.Globalization.CultureInfo.InvariantCulture) : 1f;
            run = own.Length > 1 ? picked.Where(s => own[1].Split('/').Any(p => p.Length > 0 && s.name.StartsWith(p))).ToArray() : picked;
            Targets();
            if (Loc.Use(language)) lines.Add("language " + Loc.Lang);
            else errors.Add("the string table has no column '" + language + "'");
            if (perLanguage) folder = Folder + "/" + string.Join("_", parts);
            Directory.CreateDirectory(folder);
        }

        // The textures the stage and the menus are drawn into, of the window's size. Old ones are let go at the end: the HUD
        // drawing into them is destroyed only after this frame.
        static readonly List<RenderTexture> targets = new List<RenderTexture>();

        static void Targets()
        {
            if (stage == null || (ui != null && ui.width == Width && ui.height == Height)) return;
            RenderTexture Make(string name)
            {
                var texture = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32) { name = "Lobby capture (" + name + ")" };
                texture.Create();
                targets.Add(texture);
                return texture;
            }
            scene = Make("stage");
            ui = Make("HUD");
            settings = Make("settings");
            if (stage.View != null) stage.View.targetTexture = scene;
            Graded(stage.View);
        }

        static void BuildHud()
        {
            CrestArt.WindowWide = Width;
            RuntimePanels.CaptureTarget = ui;
            var host = new GameObject("Lobby HUD");
            try
            {
                hud = host.AddComponent<NetworkHudView>();
                hud.Build(Resources.Load<VisualTreeAsset>("NetworkHud"), Resources.Load<ThemeStyleSheet>("NetworkTheme"), null, new Vector2Int(1280, 720));
                hud.GuidesOff = true;   // R1022: no guided tour over the pictures
            }
            finally { RuntimePanels.CaptureTarget = null; }
            var document = host.GetComponent<UIDocument>();
            if (document != null && document.panelSettings != null)
            {
                document.panelSettings.colorClearValue = new Color(0f, 0f, 0f, 0f);
                document.panelSettings.scale = menuSize;   // set here, not in PlayerPrefs, which this PC's open Editor shares
            }

            spot = true;
            longest = false;
            party = new List<LineupEntry>
            {
                new LineupEntry { Id = 11, Name = Usual[0], Leader = true, Me = true },
                new LineupEntry { Id = 12, Name = Usual[1] },
                new LineupEntry { Invite = true },
            };
            // The HUD alone brings the hall and the party back, as in the game (2026-12-23: a new lobby came up blurred and empty,
            // and a Showcase(false) here hid it from these pictures).
            Is("a new lobby: the party on the board, the hall sharp", !stage.PartyOut);
            stage.Show(party);
            hud.SetLineup(party, stage.View);
            hud.Render(new HudModel
            {
                Online = true, PlayerName = "나이트메어", FriendsOnline = 3, Version = "capture",
                ModeKey = GameModes.KingRush.Key, CanChangeMode = true, Leader = true, PartySize = 2, PartyCode = "123456", Bots = "0",
                // R962: the size row - four a side picked, a party of two (so every size offered can be picked).
                MatchSize = 4, MatchSizes = MatchFormat.Sizes(false), LeastMatchSize = 2, CanChangeSize = true, RoomSeats = 8,
                CanPlay = true, CanCreateTest = true, CanInvite = true, CanJoinParty = true, CanLeaveParty = true, CanCopyParty = true,
                CanBrowseYard = true,
            });
        }

        static string CaptureLanguage()
        {
            var args = Environment.GetCommandLineArgs();
            for (int i = 0; i + 1 < args.Length; i++)
                if (args[i] == "-captureLanguage") return args[i + 1].Trim();
            return "";
        }

        // A made-up book: the mock-up's recent matches, newest first.
        static RecordBook Example()
        {
            var book = new RecordBook();
            double now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            string pr = GameModes.KingRush.Key, sf = GameModes.SwordFight.Key;
            var list = new List<MatchRecord>
            {
                new MatchRecord { Mode = pr, Result = RecordResult.Loss, Piece = PieceKind.Knight, Ours = 6, Theirs = 6, MetersLeft = 12 },
                new MatchRecord { Mode = sf, Result = RecordResult.Loss, Piece = PieceKind.Knight, Ours = 3, Theirs = 3, ScoreOurs = 5, ScoreTheirs = 10, Knockouts = 1, Falls = 4 },
                new MatchRecord { Mode = sf, Result = RecordResult.Win, Piece = PieceKind.Rook, Ours = 2, Theirs = 2, ScoreOurs = 10, ScoreTheirs = 4, Knockouts = 6, Falls = 1 },
                new MatchRecord { Mode = sf, Result = RecordResult.Win, Piece = PieceKind.Bishop, Ours = 6, Theirs = 6, ScoreOurs = 10, ScoreTheirs = 8, Knockouts = 3, Falls = 2 },
                RecordBuild.Left(pr, PieceKind.Pawn, 6, 6),
                new MatchRecord { Mode = sf, Result = RecordResult.Loss, Piece = PieceKind.Queen, Ours = 6, Theirs = 6, ScoreOurs = 8, ScoreTheirs = 9, Knockouts = 1, Falls = 2, End = SwordEnd.TimeUp },
                new MatchRecord { Mode = pr, Result = RecordResult.Win, Piece = PieceKind.Queen, Ours = 6, Theirs = 6, Place = 1, FinishSeconds = 238, CountsToWin = true },
                new MatchRecord { Mode = sf, Result = RecordResult.Win, Piece = PieceKind.Knight, Ours = 4, Theirs = 4, ScoreOurs = 10, ScoreTheirs = 6, Knockouts = 4, Falls = 1, Detail = SwordExample() },
                new MatchRecord { Mode = pr, Result = RecordResult.Loss, Piece = PieceKind.Bishop, Ours = 5, Theirs = 5, MetersLeft = 41 },
                new MatchRecord { Mode = pr, Result = RecordResult.Win, Piece = PieceKind.Rook, Ours = 6, Theirs = 6, Place = 5, FinishSeconds = 302, CountsToWin = true },
                new MatchRecord { Mode = sf, Result = RecordResult.Loss, Piece = PieceKind.Rook, Ours = 3, Theirs = 3, ScoreOurs = 7, ScoreTheirs = 10, Knockouts = 2, Falls = 3 },
                new MatchRecord { Mode = pr, Result = RecordResult.Win, Piece = PieceKind.Knight, Ours = 6, Theirs = 6, Place = 2, FinishSeconds = 261, CountsToWin = true, Detail = RushExample() },
            };
            // Oldest first into the book, an hour and a bit apart.
            for (int i = 0; i < list.Count; i++)
            {
                var r = list[i];
                r.Match = (ulong)(1000 + i);
                r.When = now - (list.Count - i) * 4000;
                // R745: six of them were ranked matches (matchmaking, six people a side): the list marks those.
                r.Ranked = i == 0 || (i >= 3 && i <= 6) || i == 9;
                book.Add(r);
            }
            return book;
        }

        // R1135: the example with three matches in rooms players made.
        static RecordBook CustomExample()
        {
            var book = Example();
            double now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            for (int i = 0; i < 3; i++)
                book.Add(new MatchRecord
                {
                    Match = (ulong)(3000 + i), Mode = i == 1 ? GameModes.KingRush.Key : GameModes.SwordFight.Key, Custom = true, When = now - (3 - i) * 900,
                    Result = i == 0 ? RecordResult.Loss : i == 1 ? RecordResult.Win : RecordResult.Draw, Piece = PieceKind.Rook, Ours = 2 + i, Theirs = 2 + i,
                    Place = i == 1 ? 1 : 0, FinishSeconds = i == 1 ? 244 : -1, CountsToWin = i == 1, ScoreOurs = i == 0 ? 6 : 9, ScoreTheirs = i == 0 ? 10 : 9, Knockouts = 2, Falls = 3,
                    End = i == 2 ? SwordEnd.TimeUp : SwordEnd.Target,
                });
            return book;
        }

        // R743: the book for the 순위 pictures: older matches before the example's twelve. R745: only ranked matches
        // count, so the older ones are all ranked ones (and six of the example's are): Pawn Rush 38 ranked with 21
        // wins, Sword Fight 24 with 12 - or, `swordShort`, 8 with 4 (short of the 20 its board asks; Pawn Rush's board
        // has this player all the same, R746).
        static RecordBook RankExample(bool swordShort)
        {
            var book = new RecordBook();
            double now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            int rush = 34, sword = swordShort ? 6 : 22;
            for (int i = 0; i < rush + sword; i++)
            {
                bool sf = i >= rush;
                int k = sf ? i - rush : i;
                bool win = sf ? k % 2 == 0 : k < 19;
                book.Add(new MatchRecord
                {
                    Match = (ulong)(2000 + i), Mode = sf ? GameModes.SwordFight.Key : GameModes.KingRush.Key,
                    Result = win ? RecordResult.Win : RecordResult.Loss, Piece = sf || k % 3 != 0 ? PieceKind.Knight : PieceKind.Rook,
                    Ours = 6, Theirs = 6, Place = !sf && win ? 3 : 0, FinishSeconds = !sf && win ? 280 : -1, CountsToWin = !sf && win,
                    When = now - 86400 * 2 - (rush + sword - i) * 3600, Ranked = true,
                });
            }
            foreach (var r in Enumerable.Reverse(Example().Recent)) book.Add(r);
            return book;
        }

        // A made-up player's Steam ID: the same for a name on every board.
        static ulong Pid(string name)
        {
            uint hash = 2166136261;
            foreach (char c in name) hash = (hash ^ c) * 16777619;
            return 76561190000000000UL + hash;
        }

        static readonly Dictionary<ulong, Texture2D> faces = new Dictionary<ulong, Texture2D>();

        // A made-up profile picture for some of the players (two colours of their own), so both looks are in the
        // pictures: a picture, and the coloured initial of a player whose picture has not come.
        static Texture2D Face(ulong id)
        {
            if (id % 5 >= 3) return null;
            if (faces.TryGetValue(id, out var kept) && kept != null) return kept;
            const int size = 48;
            var a = Color.HSVToRGB((id * 2654435761UL % 360UL) / 360f, .55f, .85f);
            var b = Color.HSVToRGB(((id * 2654435761UL + 140UL) % 360UL) / 360f, .5f, .45f);
            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dx = x - size * .5f, dy = y - size * .42f;
                    bool head = dx * dx + dy * dy < size * size * .045f, body = y < size * .3f && Mathf.Abs(dx) < size * (.34f - y * .004f);
                    pixels[y * size + x] = head || body ? b : a;
                }
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { name = "Capture face " + id, hideFlags = HideFlags.HideAndDontSave };
            texture.SetPixels(pixels);
            texture.Apply();
            faces[id] = texture;
            return texture;
        }

        // R743: made-up boards, the mock-up's (https://claude.ai/artifact/6NgDdWLAxx2WaZLduqD2Cb); this player's own
        // lines as the book above has them. R745: a second page, this player's neighbours, and the friends' progress
        // lines (every friend who has played) that put the ones who are not on a board under it. R746: two boards,
        // Pawn Rush's and Sword Fight's - none over both. `rushOn` / `swordOn`: this player is on that board.
        static void PreviewBoards(bool rushOn, bool swordOn)
        {
            int today = Rankings.Today;
            RankEntry E(int rank, string name, PieceKind piece, int games, int wins, int days, bool friend = false, bool self = false) =>
                new RankEntry { Id = Pid(name), Rank = rank, Name = name, Piece = piece, Games = games, Wins = wins,
                                LastDay = today - days, Friend = friend, Self = self };
            const PieceKind P = PieceKind.Pawn, R = PieceKind.Rook, N = PieceKind.Knight, B = PieceKind.Bishop, Q = PieceKind.Queen, K = PieceKind.King;
            const string me = "나이트메어";

            var rush = new Rankings.Board { Status = Rankings.Status.Ready, Total = 686 };
            rush.Top.AddRange(new[]
            {
                E(1, "그랜드마스터", K, 75, 54, 0), E(2, "체크메이트", Q, 50, 35, 0), E(3, "앙파상", P, 24, 16, 35),
                E(4, "프로모션", P, 21, 14, 1), E(5, "룩마스터", R, 29, 19, 1), E(6, "퀸사이드", Q, 40, 25, 0, true),
                E(7, "폰스타", P, 28, 17, 0, true), E(8, "비숍킹", B, 42, 25, 2), E(9, "스테일메이트", B, 24, 14, 3), E(10, "시실리안", N, 40, 23, 0),
            });
            rush.Pages[1] = new List<RankEntry>
            {
                E(11, "캐슬링", R, 21, 12, 41, true), E(12, "폰드림", P, 44, 25, 0), E(13, "검은기사", N, 30, 17, 52), E(14, "룩앤롤", R, 53, 30, 1),
                E(15, "캐슬러", R, 23, 13, 4), E(16, "미들게임", R, 39, 22, 0), E(17, "나이트워치", N, 48, 27, 2), E(18, "다크비숍", B, 32, 18, 9),
                E(19, "퀸즈갬빗", Q, 41, 23, 0), E(20, "츠크츠방", K, 25, 14, 3),
            };
            rush.Friends.AddRange(new[] { E(6, "퀸사이드", Q, 40, 25, 0, true), E(7, "폰스타", P, 28, 17, 0, true), E(11, "캐슬링", R, 21, 12, 41, true) });
            if (rushOn)
            {
                rush.Mine = E(96, me, N, 38, 21, 0, self: true);
                rush.Around.AddRange(new[]
                {
                    E(93, "백랭크", Q, 45, 25, 9), E(94, "오픈파일", R, 27, 15, 0), E(95, "핀과포크", N, 47, 26, 2), rush.Mine,
                    E(97, "화이트폰", P, 20, 11, 6), E(98, "더블체크", B, 31, 17, 0), E(99, "엔드게임", K, 24, 13, 1),
                });
                rush.Friends.Add(rush.Mine);
            }
            rush.Friends.Add(E(402, "정원사", B, 23, 11, 2, true));

            var sword = new Rankings.Board { Status = Rankings.Status.Ready, Total = 669 };
            sword.Top.AddRange(new[]
            {
                E(1, "체크메이트", Q, 34, 25, 0), E(2, "룩앤롤", R, 23, 16, 1), E(3, "퀸사이드", Q, 28, 18, 0, true),
                E(4, "그랜드마스터", K, 50, 31, 0), E(5, "캐슬링", R, 20, 12, 41, true), E(6, "비숍킹", B, 28, 16, 2),
                E(7, "검은기사", N, 25, 14, 52), E(8, "폰드림", P, 40, 22, 0), E(9, "캐슬러", R, 22, 12, 4), E(10, "시실리안", N, 21, 11, 0),
            });
            sword.Friends.AddRange(new[] { E(3, "퀸사이드", Q, 28, 18, 0, true), E(5, "캐슬링", R, 20, 12, 41, true) });
            if (swordOn)
            {
                sword.Mine = E(322, me, N, 24, 12, 0, self: true);
                sword.Around.AddRange(new[]
                {
                    E(319, "미들게임", R, 35, 18, 0), E(320, "다크비숍", B, 40, 20, 31), E(321, "퀸즈갬빗", Q, 26, 13, 0), sword.Mine,
                    E(323, "나이트워치", N, 22, 11, 2), E(324, "핀과포크", N, 20, 10, 2), E(325, "츠크츠방", K, 27, 13, 3),
                });
                sword.Friends.Add(sword.Mine);
            }
            sword.Friends.Add(E(377, "정원사", B, 22, 10, 2, true));

            // Every friend who has played, as the progress board has them: their ranked matches of each mode.
            RankProgress F(string name, PieceKind piece, int rushGames, int rushWins, int swordGames, int swordWins, int days)
            {
                double last = (today - days) * 86400.0;
                var p = new RankProgress { Id = Pid(name), Name = name, Friend = true, RushPiece = piece, SwordPiece = piece };
                p.Rush = new ModeTotals { Games = rushGames, Wins = rushWins, Losses = rushGames - rushWins, RankedGames = rushGames, RankedWins = rushWins, Last = last, RankedLast = rushGames > 0 ? last : 0 };
                p.Sword = new ModeTotals { Games = swordGames, Wins = swordWins, Losses = swordGames - swordWins, RankedGames = swordGames, RankedWins = swordWins, Last = last, RankedLast = swordGames > 0 ? last : 0 };
                p.PieceGames[(int)piece] = rushGames + swordGames;
                return p;
            }
            var friends = new List<RankProgress>
            {
                F("퀸사이드", Q, 40, 25, 28, 18, 0), F("캐슬링", R, 21, 12, 20, 12, 41), F("정원사", B, 23, 11, 22, 10, 2),
                F("폰스타", P, 28, 17, 18, 9, 0), F("비숍러버", B, 12, 7, 3, 1, 1), F("오프닝", N, 5, 2, 0, 0, 12),
            };
            Rankings.Preview(rush, sword, friends, Face);
        }

        // R742: made-up details, as the mock-up's (https://claude.ai/artifact/Hss71hGh9SqW3vXe27er85).
        static MatchDetail RushExample()
        {
            var d = new MatchDetail { Duration = 298, Clincher = "캐슬링", Checkpoints = 11, Skills = 7, Dives = 12, Grabs = 3 };
            d.Enter("왕실 수로 정원", 0); d.Fall();
            d.Enter("해자 도개교", 68); d.Promote(PieceKind.Knight, 112);
            d.Enter("대계단 현관홀", 140); d.Fall(); d.Fall();
            d.Enter("국왕 체스 홀", 198);
            d.Enter("국왕 작전실", 236);
            d.Enter("국왕 알현실 (임시)", 254);
            void P(string name, bool ours, PieceKind piece, int place, double secs, bool self = false) =>
                d.Add(new DetailPlayer { Name = name, Ours = ours, Piece = piece, Place = place, Seconds = secs, Self = self });
            P("체크메이트", true, PieceKind.Queen, 1, 242); P("나이트메어", true, PieceKind.Knight, 2, 261, true); P("퀸사이드", true, PieceKind.Rook, 3, 275);
            P("캐슬링", true, PieceKind.Bishop, 5, 298); P("앙파상", true, PieceKind.Pawn, 0, -1); P("BOT 1", true, PieceKind.Pawn, 0, -1);
            P("룩마스터", false, PieceKind.Rook, 4, 290); P("비숍킹", false, PieceKind.Knight, 0, -1); P("스테일메이트", false, PieceKind.Queen, 0, -1);
            P("폰스타", false, PieceKind.Pawn, 0, -1); P("프로모션", false, PieceKind.Rook, 0, -1); P("BOT 2", false, PieceKind.Pawn, 0, -1);
            return d;
        }

        static MatchDetail SwordExample()
        {
            var d = new MatchDetail { Duration = 192, SwordF = 6, SwordE = 1, SwordT = 4 };
            var them = new[] { "룩마스터", "비숍킹", "스테일메이트", "폰스타" };
            double[] ours = { 25, 38, 52, 65, 88, 104, 140, 150, 178, 192 }, theirs = { 30, 75, 107, 120, 160, 170 };
            var mine = new Dictionary<double, (string victim, string cause)>
                { { 38, ("룩마스터", "칼") }, { 65, ("폰스타", "포크 강하") }, { 140, ("스테일메이트", "벼랑 끝 역전") }, { 178, ("룩마스터", "칼") } };
            var all = ours.Select(t => (t, true)).Concat(theirs.Select(t => (t, false))).OrderBy(x => x.Item1);
            int n = 0;
            foreach (var (t, us) in all)
            {
                n++;
                if (us && mine.TryGetValue(t, out var m)) d.Score(new DetailFall { At = t, Ours = true, ByMe = true, Victim = m.victim, Credit = "나이트메어", Cause = m.cause });
                else if (!us && t == 107) d.Score(new DetailFall { At = t, Ours = false, OfMe = true, Victim = "나이트메어", Credit = "비숍킹", Cause = "포크 강하" });
                else d.Score(new DetailFall { At = t, Ours = us, Victim = us ? them[n % 4] : "퀸사이드", Credit = us ? "퀸사이드" : them[n % 4], Cause = "칼" });
            }
            void P(string name, bool o, PieceKind piece, int ko, int falls, bool self = false) =>
                d.Add(new DetailPlayer { Name = name, Ours = o, Piece = piece, Knockouts = ko, Falls = falls, Self = self });
            P("나이트메어", true, PieceKind.Knight, 4, 1, true); P("퀸사이드", true, PieceKind.Queen, 3, 2); P("캐슬링", true, PieceKind.Rook, 2, 2); P("BOT 1", true, PieceKind.Bishop, 1, 1);
            P("룩마스터", false, PieceKind.Rook, 2, 3); P("비숍킹", false, PieceKind.Knight, 2, 2); P("스테일메이트", false, PieceKind.Queen, 1, 3); P("폰스타", false, PieceKind.Rook, 1, 2);
            return d;
        }

        static void OnLog(string condition, string stack, LogType type)
        {
            if (condition != null && condition.StartsWith("Host type is not matching any asset type") && condition.Contains(".urtshader")) return;
            if (type == LogType.Error || type == LogType.Assert || type == LogType.Exception) errors.Add(condition + "\n" + stack);
        }

        static void Tick()
        {
            if (!EditorApplication.isPlaying || hud == null) return;
            if (EditorApplication.isPaused) EditorApplication.isPaused = false;
            PadTick();
            try
            {
                if (EditorApplication.timeSinceStartup - beganAt > (run.Any(s => Filmed(s.name)) ? RuntimeLimit * 2f : RuntimeLimit)) throw new InvalidOperationException("capture took too long");
                if (index >= run.Length)
                {
                    if (languages.Count == 0) { Finish(errors.Count == 0 ? 0 : 1); return; }
                    Object.Destroy(hud.gameObject);
                    NextLanguage();
                    BuildHud();
                    index = held = 0;
                }
                if (held == 0 && index == 0 && switchTo != null)
                {
                    if (Loc.Use(switchTo)) lines.Add("language " + Loc.Lang + " (switched)");
                    else errors.Add("the string table has no column '" + switchTo + "'");
                    switchTo = null;
                }
                if (held == 0) { DropOver(run[index].name); run[index].show(); hud.SettleStation(); if (!Filmed(run[index].name)) hud.PreviewPick(-1f); }
                // (The keys' steps, 20*: past the guards against a double press too - 25 frames are 0.3 s on a quick PC.)
                if (held == 0) shownAt = Time.unscaledTime;
                if (++held < (index == 0 ? FirstHold : Filmed(run[index].name) ? FilmHold : HoldFrames) || (run[index].name.StartsWith("20") || run[index].name.Contains("settings_pad") || run[index].name.StartsWith("43")) && Time.unscaledTime - shownAt < .7f) return;
                held = 0;
                if (Filmed(run[index].name)) { Save(run[index++].name); return; }
                misfits.Clear();
                FindMisfits(run[index].name);
                Clear(run[index].name);
                foreach (var m in misfits) lines.Add("does not fit: " + m);
                Save(run[index].name);
                index++;
            }
            catch (Exception e)
            {
                errors.Add(e.ToString());
                Finish(1);
            }
        }

        static Color32[] Read(RenderTexture texture)
        {
            var previous = RenderTexture.active;
            RenderTexture.active = texture;
            var picture = new Texture2D(Width, Height, TextureFormat.RGBA32, false);
            picture.ReadPixels(new Rect(0f, 0f, Width, Height), 0, 0);
            picture.Apply();
            RenderTexture.active = previous;
            var pixels = picture.GetPixels32();
            Object.DestroyImmediate(picture);
            return pixels;
        }

        // The HUD (drawn see-through, its colour already weighed by its cover) over the stage.
        static void Save(string name)
        {
            if (SettingsShots.Contains(name))
            {
                var shot = Read(settings);
                var own = new Texture2D(Width, Height, TextureFormat.RGB24, false);
                own.SetPixels32(shot);
                own.Apply();
                string at = Path.Combine(folder, name + ".png");
                File.WriteAllBytes(at, own.EncodeToPNG());
                Object.DestroyImmediate(own);
                lines.Add("picture " + at);
                return;
            }
            if (stage.Seen != null) stage.Seen.Render();   // R1135 ⑤: a skill of 기물 도감 is seen by its own camera
            string path = Path.Combine(folder, name + ".png");
            Compose(path, OverShots.Contains(name));
            lines.Add("picture " + path);
        }

        // R1135: laid over each other in light, not in screen values, as the game's window blends them (the project draws in
        // linear colour): a half dark scrim takes less off the picture than halving its screen values would.
        static float[] toLight;
        static byte[] toScreen;

        static void Compose(string path, bool withOver = false)
        {
            if (toLight == null)
            {
                toLight = new float[256];
                for (int i = 0; i < 256; i++) toLight[i] = Mathf.GammaToLinearSpace(i / 255f);
                toScreen = new byte[8193];
                for (int i = 0; i < toScreen.Length; i++) toScreen[i] = (byte)Mathf.RoundToInt(Mathf.LinearToGammaSpace(i / 8192f) * 255f);
            }
            var back = Read(scene);
            var front = Read(ui);
            byte Mix(byte top, byte under, float left) => toScreen[(int)(Mathf.Min(1f, toLight[top] + toLight[under] * left) * 8192f + .5f)];
            void Lay(Color32[] layer)
            {
                for (int i = 0; i < back.Length; i++)
                {
                    var f = layer[i];
                    if (f.a == 0) continue;
                    float left = 1f - f.a / 255f;
                    var b = back[i];
                    back[i] = new Color32(Mix(f.r, b.r, left), Mix(f.g, b.g, left), Mix(f.b, b.b, left), 255);
                }
            }
            Lay(front);
            if (withOver || padRing != null && (over != null || SettingsWindow.IsOpen)) Lay(Read(settings));
            if (padRing != null)
            {
                if (PadKeyboard.IsOpen) Lay(Read(padKeys));
                Lay(Read(padRing));
            }
            var output = new Texture2D(Width, Height, TextureFormat.RGBA32, false);   // (as the film's encoder wants it)
            output.SetPixels32(back);
            output.Apply();
            string name = Path.GetFileNameWithoutExtension(path);
            if (Filmed(name)) FilmFrame(name, output);
            if (!Filmed(name) || index % 3 == 0) File.WriteAllBytes(path, output.EncodeToPNG());
            Object.DestroyImmediate(output);
        }

        // R1135: the picture's camera draws into a texture, which GameLook leaves ungraded: the same grade, bloom and edges as
        // the game's window has.
        static void Graded(Camera view)
        {
#if CF_URP
            if (view == null) return;
            var data = UnityEngine.Rendering.Universal.CameraExtensions.GetUniversalAdditionalCameraData(view);
            data.renderPostProcessing = true;
            data.antialiasing = UnityEngine.Rendering.Universal.AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            data.antialiasingQuality = UnityEngine.Rendering.Universal.AntialiasingQuality.High;
#endif
        }

        static void Finish(int code)
        {
            EditorApplication.update -= Tick;
            Application.logMessageReceived -= OnLog;
            FilmEnd();
            PartyEnd();
            foreach (var e in errors) lines.Add("ERROR " + e);
            lines.Add(code == 0 ? "PASS: pictures taken, no errors logged" : "FAIL: see the errors above");
            try { File.WriteAllLines(Path.Combine(Folder, "lobby_tabs.txt"), lines); } catch (Exception) { }
            SettingsWindow.Close();
            foreach (var t in targets) if (t != null) t.Release();
            targets.Clear();
            scene = ui = settings = null;
            hud = null;
            stage = null;
            SessionState.SetBool(ActiveKey, false);
            SessionState.SetInt(CodeKey, code);
            SessionState.SetBool(ExitKey, true);
            EditorApplication.isPlaying = false;
        }

        static void CompleteExit()
        {
            SessionState.SetBool(ExitKey, false);
            if (Application.isBatchMode) EditorApplication.Exit(SessionState.GetInt(CodeKey, 1));
        }
    }
}
