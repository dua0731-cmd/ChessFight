using System;
using System.Collections.Generic;
using ChessFight.Network;
using UnityEngine;
using UnityEngine.UIElements;

namespace ChessFight.Game
{
    // R1135 (2026-12-22, the user: JY's mode screen with main's press; it took the place of R1009's four cards and step
    // chips): the screen the lobby's mode card opens (NetworkHud.uxml mode-select), under the top bar, over the lobby's
    // stage blurred and darkened (one frame of the lobby camera).
    //   - Two big cards, one a mode: the place for its picture (empty until the user's shots of the game are in), its name,
    //     what one does in it, and for 폰 러쉬 the size (3 대 3 / 6 대 6) and, picked, its version (기본 / 개선판, R1017).
    //     Sword Fight plays four a side, which is never written (the user 12-05: "소드 파이트는 4대4 고정 글씨 띄우지 마").
    //   - 사용자 지정 게임: 방 생성 (a room for friends: pressed, it asks for the room's mode and size under it, three to six
    //     a side) and 방 번호로 참가 (the code window). The two cards and the room are one choice: picking a card shuts the
    //     room's setup.
    //   - 돌아가기 (Esc) bottom left; bottom right what is picked and one button (Enter): 선택 완료, or 방 만들기 with the
    //     room's setup open.
    // A pick is only a draft until that button: 선택 완료 gives the mode and size to the party (PickMode, PickSize), saves
    // them for the next time (LobbyPick) and goes back to the lobby, where 매칭 시작 starts with them; 돌아가기 leaves the
    // party's as they were. (Until R1135 every press went to the party at once and matching started here.)
    //
    // Only the party leader opens it - idle, or over its random matching (the user 12-05: "매칭 중에도 로비랑 매칭 창을 들어
    // 갈 수 있게 해"): the mode being matched stays up with "매칭 중", the picks are locked, the right column is the way into
    // the practice yard while waiting, and the button is 매칭 취소. It shuts when the leader may neither pick nor match (the
    // match starting, a room joined, the party passed on, Steam gone), on another tab, and on 플레이.
    public sealed partial class NetworkHudView
    {
        // .ms-summary is 285 px of 12 px text (WrapWords' units: a Hangul syllable two, anything else one).
        const int CardLineUnits = 46;

        VisualElement modeSelect, msBackdrop, msCentre, msRoomSetup;
        Button msRoom, msCode, msYard, msDone, msCancel;
        Label msSideHead, msNote, msDoneText;
        readonly List<ModeCard> msCards = new List<ModeCard>();
        readonly Dictionary<string, Button> msRoomModes = new Dictionary<string, Button>();
        readonly Dictionary<int, Button> msRoomSizes = new Dictionary<int, Button>();
        // The draft: the mode's key (a version's own, R1017) and how many a side; whether a size was pressed on this visit
        // (only a pressed one is saved for the next time). The room's own two, while its setup is open.
        string msMode, msRoomMode;
        int msSize, msRoomSize;
        bool msSizePressed, msRoomOpen;
        // The last refresh's model: the picks are checked against it.
        HudModel msModel;
        Texture2D msShot;

        sealed class ModeCard
        {
            // The card's key (GameModes.CardKey) and the version of it a press on the card picks.
            public string Key, Version, SummaryKey;
            public bool Playable;
            public Button Root;
            public VisualElement Ring, Versions;
            public Label Tag, Summary;
            public readonly Dictionary<int, Button> SizeButtons = new Dictionary<int, Button>();
            public readonly Dictionary<int, Button> VersionButtons = new Dictionary<int, Button>();
        }

        public bool ModeSelectOpen => Visible(modeSelect);

        // R1023: the smallest room size the party may pick (the spectators' seats not counted in it).
        static int LeastRoom(in HudModel model) => model.LeastRoomSize > 0 ? model.LeastRoomSize : model.LeastMatchSize;

        // R1009: the random matching the leader's party is on, its search running - the screen may be open over it.
        static bool MatchingNow(in HudModel model) => model.Online && model.Leader && model.Matching && model.Busy;

        void BuildModeSelect()
        {
            modeSelect = root.Q<VisualElement>("mode-select");
            if (modeSelect == null) return;
            msBackdrop = modeSelect.Q<VisualElement>("ms-backdrop");
            msCentre = modeSelect.Q<VisualElement>(className: "ms-centre");
            AddIcon(Bind(root, "ms-back", () => CloseModeSelect(false)), MenuMarks.Icon.Back);   // its click sound is the button's
            msSideHead = root.Q<Label>("ms-side-head");
            msRoom = Bind(root, "ms-room", PressRoom);
            AddIcon(msRoom, MenuMarks.Icon.RookPlus);
            msCode = Bind(root, "ms-code", () => OpenCode(true));
            AddIcon(msCode, MenuMarks.Icon.Key);
            msYard = Bind(root, "ms-yard", () => BrowseYard?.Invoke());
            AddIcon(msYard, MenuMarks.Icon.Rook);
            msNote = root.Q<Label>("ms-note");
            msDone = Bind(root, "ms-done", PressDone);
            msDoneText = msDone?.Q<Label>(className: "fb-text");
            msCancel = Bind(root, "ms-cancel", () => Cancel?.Invoke());

            var cards = root.Q<VisualElement>("ms-cards");
            if (cards != null) foreach (var mode in GameModes.All) cards.Add(BuildModeCard(mode));
            msRoomSetup = root.Q<VisualElement>("ms-room-setup");
            if (msRoomSetup != null) BuildRoomSetup();
        }

        VisualElement BuildModeCard(GameModeInfo mode)
        {
            var card = new ModeCard { Key = mode.Key, Version = mode.Key, SummaryKey = mode.Key, Playable = mode.Playable };
            // The whole card is the button; its size and version buttons lie on it and take their own press.
            card.Root = Pressable("", "ms-card", null, () => PickCard(card));
            // The mode's picture: its medallion before a castle until the user's shots of the game are in.
            var emblem = new LobbyArt.ModeEmblem(false);
            emblem.Show(mode.Key);
            Element("ms-art", card.Root).Add(emblem);
            card.Root.RegisterCallback<PointerEnterEvent>(_ => emblem.Over = card.Root.enabledInHierarchy);
            card.Root.RegisterCallback<PointerLeaveEvent>(_ => emblem.Over = false);
            bool sized = MatchFormat.Fixed(mode.Key) == 0;
            KeepIn(Text(Loc.T(mode.Name), "ms-name", card.Root), sized ? 140f : 284f, 20f, 13f);   // beside the two sizes
            card.Summary = Text(EvenWrap(Loc.T(mode.Summary), CardLineUnits), "ms-summary", card.Root);
            if (sized)
            {
                var sizes = Element("row ms-sizes", card.Root);
                foreach (int n in MatchFormat.Picks(mode.Key, false))
                {
                    int size = n;
                    card.SizeButtons[n] = Pressable(Loc.F("{0} 대 {1}", n, n), "ms-pick", sizes, () => PickCardSize(card, size));
                }
            }
            var versions = GameModes.Versions(mode.Key);
            if (versions != null)
            {
                card.Versions = Element("row ms-versions", card.Root);
                for (int v = 0; v < versions.Length; v++)
                {
                    string key = versions[v].Key;
                    card.VersionButtons[v] = Pressable(Loc.T(GameModes.VersionName(key)), "ms-pick", card.Versions, () => PickVersion(card, key));
                }
            }
            card.Tag = Text("", "ms-tag", card.Root);
            card.Ring = Element("ms-ring", card.Root);
            msCards.Add(card);
            return card.Root;
        }

        // R1009 (the user 12-05: "친구끼리 6대6을 할 수도 있고 4대4 이런식으로 다양하게 할 수 있는 구조로 만들어주고"): a room for
        // friends to split into two sides (the room screen, R694): its mode, and three to six a side.
        void BuildRoomSetup()
        {
            var modes = Element("ms-room-row ms-room-modes", msRoomSetup);
            foreach (var mode in GameModes.All)
            {
                if (!mode.Playable) continue;
                string key = mode.Key;
                msRoomModes[key] = Pressable(Loc.T(mode.Name), "ms-pick", modes, () => PickRoomMode(key));
            }
            var sizes = Element("ms-room-row", msRoomSetup);
            for (int n = MatchFormat.Smallest; n <= MatchFormat.Largest; n++)
            {
                int size = n;
                msRoomSizes[n] = Pressable(Loc.F("{0} 대 {1}", n, n), "ms-pick", sizes, () => PickRoomSize(size));
            }
        }

        // WrapWords at the narrowest width that needs no more lines than the full one, so the lines come out
        // about even and a summary does not end on a lone word ("…, 먼저 / 10점" became "… 떨어뜨리면 / 1점, 먼저 10점").
        static string EvenWrap(string text, int units)
        {
            string wrapped = WrapWords(text, units);
            int lines = wrapped.Split('\n').Length;
            for (int w = units - 1; w > 0; w--)
            {
                string tighter = WrapWords(text, w);
                if (tighter.Split('\n').Length > lines) break;
                wrapped = tighter;
            }
            return wrapped;
        }

        // ---------- open and shut ----------

        // The idle leader's (the lobby's mode card), or the leader's over the random matching it started.
        static bool CanOpenModeSelect(in HudModel model) =>
            model.Online && ((model.CanChangeMode && !model.Busy) || MatchingNow(model));

        void OpenModeSelect()
        {
            if (modeSelect == null || ModeSelectOpen || !CanOpenModeSelect(msModel)) return;
            // The draft begins as the party's pick. From a mode of one size, 폰 러쉬's is the size last picked on this PC.
            bool known = GameModes.Find(msModel.ModeKey) != null;
            Draft(known ? msModel.ModeKey : GameModes.Default.Key,
                  known && MatchFormat.Fixed(msModel.ModeKey) == 0 ? msModel.MatchSize : LobbyPick.Size);
            CloseVoiceMenu();
            Close(friendsPanel);
            Close(partyPanel);
            Close(detailsPanel);
            Close(codeModal);
            Show(modeSelect, true);
            Turned();
            // The hall out of focus, as behind the lobby's pages; without the stage a blurred picture of the lobby.
            lobbyRoot?.EnableInClassList("tab-away", true);
            SetStage();
            bool soft = LobbyStage.Current != null && LobbyStage.Current.HallSoft;
            modeSelect.EnableInClassList("ms-soft", soft);
            if (!soft) SnapBackdrop();
            Enter(msCentre);
            Show(bottomRight, false);
            ShowGoalCard();
            FitSideCards(bottomRight);
            RenderModeSelect(msModel);
        }

        void Draft(string mode, int size)
        {
            msMode = mode;
            msSize = size;
            msSizePressed = false;
            msRoomOpen = false;
            foreach (var card in msCards) card.Version = GameModes.CardKey(mode) == card.Key ? mode : card.Key;
        }

        // Back to the lobby, the draft let go (돌아가기, Esc, another tab, 플레이, or the leader may pick no more).
        void CloseModeSelect(bool sound)
        {
            if (!ModeSelectOpen) return;
            if (sound) MenuSound.Play(MenuSound.Kind.Close);
            Show(modeSelect, false);
            Turned();
            if (Tab == LobbyTab.Play)
            {
                lobbyRoot?.EnableInClassList("tab-away", false);
                SetStage();
            }
            Show(bottomRight, true);
            ShowGoalCard();
            Close(codeModal);
        }

        // The lobby's capture tool (LobbyTabsCapture: the AI's own look at the layout, not a user check): the mode screen
        // open with this pick, sending nothing to the party; the model last rendered stands for the party.
        public void PreviewModeSelect(string mode, int size)
        {
            if (!ModeSelectOpen) OpenModeSelect();
            Draft(mode, size);
            RenderModeSelect(msModel);
        }

        // The capture tool's 방 생성, its setup open with this room mode and size.
        public void PreviewRoomSetup(string mode, int size)
        {
            if (!ModeSelectOpen) OpenModeSelect();
            Draft(mode, size);
            OpenRoomSetup();
            RenderModeSelect(msModel);
        }

        // ---------- picks ----------

        bool CanPick => msModel.CanChangeMode && !msModel.Busy;

        // How many a side the draft would match at: the size pressed, or the next one the party fits in.
        int DraftSize => MatchFormat.Queue(msMode, msSize, msModel.LeastMatchSize);
        int RoomSize => Mathf.Clamp(msRoomSize, Mathf.Min(LeastRoom(msModel), MatchFormat.Largest), MatchFormat.Largest);

        void PickCard(ModeCard card)
        {
            if (!CanPick || !card.Playable) return;
            msRoomOpen = false;
            msMode = card.Version;
            RenderModeSelect(msModel);
        }

        void PickCardSize(ModeCard card, int size)
        {
            if (!CanPick || !card.Playable || size < msModel.LeastMatchSize) return;
            msSize = size;
            msSizePressed = true;
            PickCard(card);
        }

        // R1017: a version of 폰 러쉬 is the party's mode, so the matching and the room it makes carry it by themselves.
        void PickVersion(ModeCard card, string key)
        {
            if (!CanPick) return;
            card.Version = key;
            PickCard(card);
        }

        // 방 생성: its setup under it, begun from what the cards had; pressed again it shuts and the cards' pick is back.
        void PressRoom()
        {
            if (!CanPick) return;
            if (msRoomOpen) msRoomOpen = false; else OpenRoomSetup();
            RenderModeSelect(msModel);
        }

        void OpenRoomSetup()
        {
            msRoomOpen = true;
            Turned();
            msRoomMode = msMode;
            msRoomSize = DraftSize;
        }

        void PickRoomMode(string key)
        {
            if (!CanPick || !msRoomOpen) return;
            // R1017: 폰 러쉬's button pressed again goes on to the next version (폰 러쉬 > 폰 러쉬 개선판 > 폰 러쉬; its words say
            // which); pressed first it keeps the version its card has.
            var versions = GameModes.Versions(key);
            if (versions != null)
            {
                if (GameModes.CardKey(msRoomMode) == key) key = versions[(GameModes.VersionOf(msRoomMode) + 1) % versions.Length].Key;
                else foreach (var card in msCards) if (card.Key == key) { key = card.Version; break; }
            }
            msRoomMode = key;
            RenderModeSelect(msModel);
        }

        // R1017: the words on the room's 폰 러쉬 button for a version.
        static string RoomPawnRushLabel(int version) =>
            version == 1 ? Loc.T("폰 러쉬 개선판") : Loc.T(GameModes.KingRush.Name);

        void PickRoomSize(int size)
        {
            if (!CanPick || !msRoomOpen || size < LeastRoom(msModel)) return;
            msRoomSize = size;
            RenderModeSelect(msModel);
        }

        // 선택 완료 (Enter too): the draft goes to the party and the lobby is back; or 방 만들기: the room's mode to the party,
        // then the room (its size goes with the room only, not to the party's matching).
        void PressDone()
        {
            if (!CanPick) return;
            if (msRoomOpen)
            {
                if (!msModel.CanCreateTest) return;
                int seats = RoomSize;
                if (msRoomMode != msModel.ModeKey) PickMode?.Invoke(msRoomMode);
                CreateRoom?.Invoke(seats);
                return;   // the screen shuts as the room comes up (RenderModeSelect); refused, it stays with the notice
            }
            if (MatchFormat.TooBig(msMode, msModel.LeastMatchSize)) return;
            int size = DraftSize;
            if (msMode != msModel.ModeKey) PickMode?.Invoke(msMode);
            if (MatchFormat.Fixed(msMode) == 0 && size != msModel.MatchSize) PickSize?.Invoke(size);
            LobbyPick.Save(msMode, msSizePressed ? size : LobbyPick.Size);
            CloseModeSelect(false);
        }

        // ---------- refresh ----------

        void RenderModeSelect(in HudModel model)
        {
            msModel = model;
            if (modeSelect == null) return;
            // Open while the leader may pick, or over the random matching it started; a room, the match starting, the party
            // passed on, Steam gone or another tab shut it.
            bool holds = Tab == LobbyTab.Play && CanOpenModeSelect(model);
            if (ModeSelectOpen && !holds) CloseModeSelect(false);
            if (!ModeSelectOpen) return;

            bool matching = MatchingNow(model);
            if (matching) msRoomOpen = false;
            string shown = matching ? model.ModeKey : msRoomOpen ? null : msMode;
            int size = matching ? model.MatchSize : DraftSize;

            foreach (var card in msCards)
            {
                bool on = shown != null && card.Key == GameModes.CardKey(shown);
                card.Root.EnableInClassList("ms-card-on", on);
                card.Root.SetEnabled(card.Playable && !matching);
                Show(card.Ring, on);
                Show(card.Tag, on || !card.Playable);
                Say(card.Tag, !card.Playable ? Loc.T("준비 중") : matching ? Loc.T("매칭 중") : Loc.T("선택 중"));
                foreach (var pair in card.SizeButtons)
                {
                    pair.Value.EnableInClassList("ms-pick-on", on && pair.Key == size);
                    pair.Value.SetEnabled(!matching && pair.Key >= model.LeastMatchSize);
                }
                string key = on ? shown : card.Version;
                if (card.Versions != null)
                {
                    Show(card.Versions, on);
                    foreach (var pair in card.VersionButtons)
                        pair.Value.EnableInClassList("ms-pick-on", pair.Key == GameModes.VersionOf(key));
                }
                // The version picked says its own summary (rewrapped only when it changes).
                if (card.SummaryKey == key) continue;
                card.SummaryKey = key;
                var info = GameModes.Find(key);
                if (info != null) card.Summary.text = EvenWrap(Loc.T(info.Summary), CardLineUnits);
            }
            bool tall = false;
            foreach (var card in msCards) tall |= card.Summary.text.Split('\n').Length > 2;
            foreach (var card in msCards) card.Root.parent.EnableInClassList("ms-tall", tall);

            // The right column: the room and the number while picking, the practice yard while matching (the user 12-08:
            // "대기열 중 광장 들어가는 것에 대한 친절도").
            modeSelect.Query<Label>(className: "ms-side-name").ForEach(name => name.EnableInClassList("ms-long", Units(name.text) > 19));
            Say(msSideHead, matching ? Loc.T("기다리는 동안") : Loc.T("사용자 지정 게임"));
            Show(msYard, matching);
            Enable(msYard, model.CanBrowseYard);
            Show(msRoom, !matching);
            msRoom?.EnableInClassList("ms-side-on", msRoomOpen);
            Show(msRoomSetup, msRoomOpen);
            Show(msCode, !matching);
            Enable(msCode, model.CanJoinParty || model.CanJoinMatch);
            if (msRoomOpen)
            {
                foreach (var pair in msRoomModes)
                {
                    bool on = pair.Key == GameModes.CardKey(msRoomMode);
                    pair.Value.EnableInClassList("ms-pick-on", on);
                    if (!GameModes.PawnRush(pair.Key)) continue;
                    string label = RoomPawnRushLabel(on ? GameModes.VersionOf(msRoomMode) : 0);
                    if (pair.Value.text != label) pair.Value.text = label;
                }
                foreach (var pair in msRoomSizes)
                {
                    pair.Value.EnableInClassList("ms-pick-on", pair.Key == RoomSize);
                    pair.Value.SetEnabled(pair.Key >= LeastRoom(model));
                }
            }

            // The foot: what is picked, or in red why it cannot be; the search with its size and time while matching.
            bool tooBig = !matching && !msRoomOpen && MatchFormat.TooBig(msMode, model.LeastMatchSize);
            bool noRoom = msRoomOpen && !model.CanCreateTest;
            string note = matching ? (string.IsNullOrEmpty(model.BusyTitle) ? Loc.T("상대를 찾는 중") : model.BusyTitle) + "  " + model.BusySub
                        : tooBig ? Loc.F(MatchFormat.FixedSizeMessage, MatchFormat.Fixed(msMode))
                        : noRoom && !string.IsNullOrEmpty(model.PlayNote) ? model.PlayNote
                        : msRoomOpen ? PickWords(msRoomMode, Loc.F("{0} 대 {1}", RoomSize, RoomSize))
                        : PickWords(msMode, SizeWords(msMode, size));
            Say(msNote, note);
            msNote?.EnableInClassList("ms-note-warn", tooBig || noRoom);
            Say(msDoneText, msRoomOpen ? Loc.T("방 만들기") : Loc.T("선택 완료"));
            Show(msDone, !matching);
            Enable(msDone, !tooBig && !noRoom);
            Show(msDone?.Q(className: "fb-cap"), !tooBig && !noRoom);
            Show(msCancel, matching);
            Enable(msCancel, model.CanCancel);
        }

        // "폰 러쉬  3 대 3"
        static string PickWords(string mode, string size)
        {
            var info = GameModes.Find(mode) ?? GameModes.Default;
            return size == "" ? Loc.T(info.Name) : Loc.T(info.Name) + "  " + size;
        }

        // ---------- the blurred lobby behind ----------

        // R1009, "로비 무대를 흐리고 어둡게 - 같은 공간에서 열린 창이라는 느낌": one frame of the lobby camera, small,
        // stepped down to an eighth and back up so it comes out soft (no blur shader), under the screen's dark shade
        // (.ms-shade). Without the camera, or if the frame cannot be taken, the screen's own dark fill shows instead.
        void SnapBackdrop()
        {
            if (msBackdrop == null) return;
            if (lineupCamera == null || !lineupCamera.isActiveAndEnabled || Screen.width <= 0)
            {
                msBackdrop.style.backgroundImage = StyleKeyword.None;
                return;
            }
            const int w = 320;
            int h = Mathf.Clamp(Mathf.RoundToInt(w * (float)Screen.height / Screen.width), 120, 320) / 8 * 8;
            var steps = new RenderTexture[4];
            var target = lineupCamera.targetTexture;
            var active = RenderTexture.active;
            try
            {
                for (int i = 0; i < steps.Length; i++)
                {
                    steps[i] = RenderTexture.GetTemporary(w >> i, h >> i, i == 0 ? 24 : 0, RenderTextureFormat.ARGB32);
                    steps[i].filterMode = FilterMode.Bilinear;
                }
                lineupCamera.targetTexture = steps[0];
                lineupCamera.Render();
                lineupCamera.targetTexture = target;
                for (int i = 1; i < steps.Length; i++) Graphics.Blit(steps[i - 1], steps[i]);
                for (int i = steps.Length - 1; i > 0; i--) Graphics.Blit(steps[i], steps[i - 1]);
                if (msShot == null || msShot.width != w || msShot.height != h)
                {
                    if (msShot != null) Destroy(msShot);
                    msShot = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
                }
                RenderTexture.active = steps[0];
                msShot.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                msShot.Apply();
                msBackdrop.style.backgroundImage = new StyleBackground(msShot);
            }
            catch (Exception e)
            {
                Debug.LogWarning("[ChessFight] 모드 선택 화면의 흐린 로비 배경을 만들지 못했습니다: " + e.Message);
                msBackdrop.style.backgroundImage = StyleKeyword.None;
            }
            finally
            {
                lineupCamera.targetTexture = target;
                RenderTexture.active = active;
                foreach (var step in steps) if (step != null) RenderTexture.ReleaseTemporary(step);
            }
        }

        void ReleaseModeSelect()
        {
            if (msShot != null) Destroy(msShot);
            msShot = null;
        }
    }
}
