using ChessFight.Network;
using UnityEngine;
using UnityEngine.UIElements;

namespace ChessFight.Game
{
    // R1135 (2026-12-22, the user: JY's layout with main's press, the deepest of the three tones, "조금 약간만 크게 배치"): the
    // lobby's bottom right (NetworkHud.uxml bottom-right).
    //   - The mode card: the mode and the size 매칭 시작 will look for. Pressed, or M, it opens the mode screen
    //     (NetworkHudView.ModeSelect.cs), where they are picked; 매칭 시작 itself no longer asks for anything.
    //   - 연습장: into the practice yard with the party, one press (LobbyBootstrap.YardOffered says when).
    //   - 매칭 시작 (the button alone since R1234, Enter is the chat's): the party's random matching at once. Off, it always says why under it (WhyNotStart).
    //   - While matching the card says 상대를 찾는 중 with the time, and only 매칭 취소 is under it (the user 12-05: "상대를
    //     찾는 중 이랑 취소 버튼만 남기고 연습장으로 가기는 빼줘"); the leader's card or M opens the mode screen over
    //     the matching ("매칭 중에도 로비랑 매칭 창을 들어 갈 수 있게 해"), where the way into the yard is. R1230: after a minute
    //     and a half without a match the leader has 먼 방도 찾기 beside it (the user 12-28).
    //   - A party member sees the leader's pick on the card, not to be pressed, over one button that is off, "파티장이
    //     고르는 중" - or takes it to its party in the yard (연습장에서 파티 합류).
    //   - Sword Fight's size is nowhere (the user 12-05: "소드 파이트는 4대4 고정 글씨 띄우지 마").
    // Keys work but no button writes its key, here or on any screen (the user 2026-12-23: "모드 변경 키 m,enter은 안보이게해야 하고", "버튼
    // 안에 키 레이어가 보이는데 이런 부분 있으면 다 지워").
    // While matching the block stands at the top centre (NetworkHudView.StationMove.cs).
    // All of them lean as one block (R1140; plates of WalnutPlate.cs since R1185, the measures that keep them in line are in Walnut.uss).
    // Over it the way back into a left match (R538), under it the reason. The card's picture: LobbyArt.ModeEmblem.
    public sealed partial class NetworkHudView
    {
        // A press right after the row changed under the pointer is the last press's second half, not an answer to the new
        // buttons: a double click on 매칭 시작 would call the matching off at once, one on 매칭 취소 would start it again.
        const float StationGuard = .6f;

        Button modeCard, yardButton, farButton;
        Label cardSize, cardMore, cardName, playText;
        VisualElement cardLine, cardNext;
        StartShow startNet, swordCut;
        bool stationBusy, stationSeen, stationFar;
        // The two lines whose breaks are worked out here, and what they were worked out from.
        string noteFor, rejoinFor;
        float stationGuardUntil = -1f;

        void BuildStation()
        {
            modeCard = Bind(root, "mode-card", OpenModeSelect);
            cardSize = root.Q<Label>("lb-size");
            cardMore = root.Q<Label>("lb-more");
            cardName = root.Q<Label>("lb-name");
            KeepIn(cardName, 190f, 26f, 15f);   // up to the ring, and beside the seal to the arrow
            KeepRowIn(cardName?.parent.Q(className: "lb-small"), 210f);
            cardLine = root.Q<VisualElement>("lb-line");
            if (modeCard != null)
            {
                cardNext = new MenuMarks.IconMark(MenuMarks.Icon.Next, 2.6f);
                cardNext.AddToClassList("lb-next");
                modeCard.Add(cardNext);
            }
            yardButton = Bind(root, "yard", () => BrowseYard?.Invoke());
            AddIcon(yardButton, MenuMarks.Icon.Rook);
            farButton = Bind(root, "far", () => LookFar?.Invoke());
            play = Bind(root, "play", PressPlay);
            playText = play?.Q<Label>(className: "fb-text");
            start = Bind(root, "start", () => StartGame?.Invoke());
            cancel = Bind(root, "cancel", () => Cancel?.Invoke());
            var row = root.Q("lb-row");
            if (row?.parent != null) 
            {
                row.parent.Add(startNet = new StartNet(row, modeCard, yardButton, play, start, cancel));
                row.parent.Add(swordCut = new SwordCut(row, modeCard, yardButton, play, start, cancel));
            }
        }

        // A line icon before a flat button's words.
        static void AddIcon(Button button, MenuMarks.Icon icon)
        {
            if (button == null) return;
            var mark = new MenuMarks.IconMark(icon);
            mark.AddToClassList("fb-icon");
            button.Insert(0, mark);
        }

        // "나갔던 폰 러쉬 경기가 …. 내 자리로 …" on one line if it fits, or a sentence a line.
        static string TwoLines(string text, int units)
        {
            int stop = Units(text) > units ? Mathf.Max(text.LastIndexOf(". ", System.StringComparison.Ordinal), text.LastIndexOf('。')) : -1;
            return stop < 0 ? text : text.Substring(0, stop + 1) + "\n" + text.Substring(stop + 1).TrimStart();
        }

        static void Say(Label label, string text)
        {
            if (label != null && label.text != (text ?? "")) label.text = text ?? "";
        }

        // How wide a line is, as WrapWords counts it: a Hangul (or Chinese) letter two, anything else one.
        static int Units(string text)
        {
            int units = 0;
            foreach (char c in text ?? "") units += c >= 'ᄀ' ? 2 : 1;
            return units;
        }

        // ---------- what 매칭 시작 does ----------

        // The size the party's matching would look for just now: the pick, or the next one the party fits in.
        static int StartSize(in HudModel model) => MatchFormat.Queue(model.ModeKey, model.MatchSize, model.LeastMatchSize);

        // "5 대 5"; nothing for a mode of one size.
        static string SizeWords(string mode, int size) => MatchFormat.Fixed(mode) > 0 ? "" : Loc.F("{0} 대 {1}", size, size);

        // R1011: a party bigger than the mode's largest side (Sword Fight four, Pawn Rush five, R1147) does not match into it.
        static bool CanStartMatching(in HudModel model) =>
            model.Online && model.Leader && !model.Busy && model.CanPlay && !MatchFormat.TooBig(model.ModeKey, model.LeastMatchSize);

        // Why it is off, "" when it is on or the button itself says so: a party too big for the mode, a deserter's stop,
        // a left match still running, a member still in one, bots in the party.
        static string WhyNotStart(in HudModel model)
        {
            if (!model.Online || model.Busy) return "";
            if (model.Leader && MatchFormat.TooBig(model.ModeKey, model.LeastMatchSize))
                return Loc.F(MatchFormat.TooBigMessage(model.ModeKey), MatchFormat.MostParty(model.ModeKey));
            if (!string.IsNullOrEmpty(model.PlayNote)) return model.PlayNote;
            return model.Leader && !model.CanPlay ? model.BotsNote ?? "" : "";
        }

        static bool MemberToYard(in HudModel model) => model.Online && !model.Leader && !model.Busy && model.CanBrowseYard;

        // 매칭 시작, or a member's 연습장에서 파티 합류.
        void PressPlay()
        {
            if (MemberToYard(msModel)) { BrowseYard?.Invoke(); return; }
            if (!CanStartMatching(msModel)) return;
            int size = StartSize(msModel);
            if (size != msModel.MatchSize) PickSize?.Invoke(size);
            var show = ShowOf(msModel.ModeKey);
            if (show != null)
            {
                show.Throw();
                thrownAt = Time.unscaledTime;
                MenuSound.Play(GameModes.Sword(msModel.ModeKey) ? MenuSound.Kind.StartSword : MenuSound.Kind.StartNet);   // R1184
            }
            Play?.Invoke();
        }

        // R1140: what the start sets off, a net in 폰 러쉬 and two swords' cuts in 소드 파이트.
        StartShow ShowOf(string mode) => GameModes.Sword(mode) ? swordCut : GameModes.PawnRush(mode) ? startNet : null;

        // The shown mode's held at a moment, for LobbyTabsCapture's pictures (less than 0: away).
        public void PreviewStartShow(float seconds)
        {
            ShowOf(msModel.ModeKey)?.Hold(seconds);
            HoldStation(seconds);
        }

        // ---------- refresh ----------

        void RenderStation(in HudModel model)
        {
            bool busy = model.Busy, member = model.Online && !model.Leader, toYard = MemberToYard(model);
            bool opens = Tab == LobbyTab.Play && CanOpenModeSelect(model);
            bool far = busy && model.CanLookFar && !model.Found && !model.ShowStart;
            if (stationSeen && (busy != stationBusy || far != stationFar)) stationGuardUntil = Time.unscaledTime + StationGuard;
            stationFar = far;
            bottomRight?.EnableInClassList("st-far", far);
            // While the banner over the hall says it (a match found, waiting for the party) the card has nothing to add.
            bool told = busy && model.ShowMatch;
            SeatStation(busy, told, stationSeen);
            stationSeen = true;
            stationBusy = busy;
            Show(modeCard, !told);

            var mode = GameModes.Find(model.ModeKey) ?? GameModes.Default;
            string name = Loc.T(mode.Name), small = busy && !told ? model.BusySub ?? "" : SizeWords(mode.Key, StartSize(model));
            Say(cardSize, small);
            Say(cardMore, busy ? name : Loc.T("모드 변경"));
            Show(cardMore, busy ? !told : opens);
            Show(cardLine, small != "" && (busy ? !told : opens));
            Show(cardNext, opens);
            string big = busy && !told ? model.BusyTitle : name;
            Say(cardName, big);
            Enable(modeCard, opens);

            Show(yardButton, !busy && !member);
            Enable(yardButton, model.CanBrowseYard);
            int yardUnits = Units(Loc.T("연습장"));
            yardButton?.EnableInClassList("lb-long", yardUnits > 9);
            yardButton?.EnableInClassList("lb-longer", yardUnits > 15);
            Show(farButton, far);
            farButton?.EnableInClassList("lb-longer", Units(Loc.T("먼 방도 찾기")) > 13);
            // R1184: 매칭 시작 has its own sound, the same button's 연습장에서 파티 합류 the others' 확정.
            play?.EnableInClassList(MenuSound.SoundClass(MenuSound.Kind.Confirm), toYard);
            string words = toYard ? model.BrowseYardLabel : member ? Loc.T("파티장이 고르는 중") : Loc.T("매칭 시작");
            Say(playText, words);
            play?.EnableInClassList("lb-long", Units(words) > (member ? 24 : 13));
            play?.EnableInClassList("lb-longer", !member && Units(words) > 16);
            bool starts = toYard || CanStartMatching(model);
            Show(play, !busy);
            Enable(play, starts);
            // R1148: not once the match has started - pressing it then left the match just found
            Show(cancel, busy && !model.Found);
            Enable(cancel, model.CanCancel);
            padCancels = busy && !model.Found && model.CanCancel && (model.Matching || !model.ShowStart);
            Show(start, busy && model.ShowStart && !model.Found);
            Enable(start, model.CanStart);
            // A room's two share the row.
            string leave = busy && !model.Matching && model.ShowStart ? Loc.T("방 나가기") : Loc.T("매칭 취소");
            Say(cancel?.Q<Label>(className: "fb-text"), leave);
            cancel?.EnableInClassList("lb-long", busy && model.ShowStart && Units(leave) > 9);
            start?.EnableInClassList("lb-long", Units(Loc.T("경기 시작")) > 9);
            var picking = Time.unscaledTime < stationGuardUntil ? PickingMode.Ignore : PickingMode.Position;
            foreach (var button in new[] { yardButton, farButton, play, cancel, start }) if (button != null) button.pickingMode = picking;

            string why = WhyNotStart(model);
            if (playNote != null && noteFor != why) playNote.text = EvenWrap(noteFor = why, 46);
            Show(playNote, why != "");
            if (rejoin != null)
            {
                // Also while this player waits in the lobby for party members still in that match (Busy).
                bool back = !string.IsNullOrEmpty(model.RejoinNote);
                Show(rejoin, back);
                if (back && rejoinFor != model.RejoinNote) rejoinSub.text = TwoLines(rejoinFor = model.RejoinNote, 54);
            }
        }
    }
}
