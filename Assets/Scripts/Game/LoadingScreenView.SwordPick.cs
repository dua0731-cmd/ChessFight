using System;
using System.Collections.Generic;
using ChessFight.Network;
using UnityEngine;
using UnityEngine.UIElements;

namespace ChessFight.Game
{
    // Sword Fight's entrance screen from the host's start (R624, 11-13). The piece pick moved here from the match scene
    // (사용자: "플레이어 찾기 후 매칭 스러운 걸 뭔가 추가 후 지금 소드파이트 기물 선택을 매칭으로 가지고 오고 싶어"), in the
    // order the user set on the canvas https://claude.ai/artifact/P4pMoyFbZdQrjixsfSfbNe ("전체 흐름을 1>2>3>A로 하자"):
    //   ① "상대를 찾았습니다" - the two sides' player cards facing each other, a VS between them, and our side's cards going
    //      down into the pick's team row (SwordPickDraft.FoundSeconds; LoadingScreenView.SwordFound.cs since R1148);
    //   ② "기물을 선택하십시오" - five piece cards (1~5 or a click marks one, Space / Enter / a double click confirms it,
    //      SwordPickRequested), a teammate's piece greyed out with their name, the seconds left (PickSeconds);
    //   ③ "우리 팀이 선택한 기물" - our side's pieces (R972: no "자동 배정" tag on those drawn at the close) (TeamSeconds);
    //      ② and ③ are in LoadingScreenView.PickCards.cs since R1147;
    //   ④ A "갈라지는 결투" - the screen splits on a diagonal, our side's pieces from the left and theirs from the right
    //      (their picks shown for the first time), a sword that cuts the seam (R636) and a flash where they meet, a VS slam and a shake
    //      (ClashSeconds), then it holds while the scene finishes loading, and the match's own 3·2·1 follows
    //      (LoadingScreenView.Clash.cs since R1148).
    // Every frame comes from LoadingState.Reveal (seconds since the host started, on the shared clock) and the picks the
    // session reads (MatchLoader fills State.Picks), so every PC is at the same beat; only the close of the picks is this
    // PC's own moment when every player picked early. The match scene waits to switch on until ④ has played
    // (SwordHolding), as Pawn Rush's course reveal does, since switching on freezes the frame.
    // Laid out on the canvas's 1280 x 720 stage and scaled to fit, over the lobby's blurred hall and in its colours (R1147,
    // R1148: LoadingScreenView.HallLook.cs). The pieces are flat chess icons as boards and chess apps draw them
    // (사용자 "사진으로 그냥 가져다 붙여 놓은 거 같은 느낌 … 실제 체스에서 쓰는 아이콘으로": the rendered figures went),
    // Resources/Loading/ChessIcons, drawn by ArtSource/Loading/ChessIcons/chess_icons.py: a white piece ivory with an
    // ebony line, a black piece ebony with a gold line (the black team's set, R527).
    public sealed partial class LoadingScreenView
    {
        // ---- timing (seconds) ----

        // After the picks close: our team's pieces, then the clash; the scene may switch on once both have played.
        // R645 (11-14, 사용자 "칼을 베서 자르는 게 너무 빨라서 안보이고"): the clash runs .4 s longer for the slower cut.
        const float TeamSeconds = 3f, ClashSeconds = 3.9f;
        VisualElement sword, swordBox;
        readonly List<VisualElement> swordHides = new List<VisualElement>();
        bool swordShown;
        // The moment (Reveal seconds) this PC saw the picks close, -1 before.
        float swordClosedAt = -1f;
        // The card marked (a click, 1~5) and the one sent, waiting for the session to show it as ours.
        PieceKind? swordMarked, swordAsked;
        // The player has marked a piece (one is marked from the start).
        bool pickTouched;
        int swordScreen = -1;

        readonly List<int> sideUs = new List<int>(), sideThem = new List<int>();

        /// <summary>While Sword Fight's screens play (the picks open, then ③ and ④), the match scene waits to switch on:
        /// MatchLoader asks this.</summary>
        public bool SwordHolding => sword != null && State.SwordPick && !State.Matching && State.Reveal >= 0f
                                    && (swordClosedAt < 0f || State.Reveal - swordClosedAt < TeamSeconds + ClashSeconds);

        // ---------------------------------------------------------------- building

        void BuildSword()
        {
            if (screen == null) return;
            // what the screens cover: the team lists, the title, the VS, the buttons, the progress line and the tip
            foreach (var name in new[] { "load-side-white", "load-side-black", "load-shade", "load-roster-white", "load-roster-black", "load-start-note", "load-tip" })
            {
                var e = screen.Q<VisualElement>(name);
                if (e != null) swordHides.Add(e);
            }
            foreach (var cls in new[] { "load-head", "load-vs-row", "load-allin-row", "load-cancel-row", "load-progress" })
            {
                var e = screen.Q<VisualElement>(className: cls);
                if (e != null) swordHides.Add(e);
            }

            sword = RLayer(screen);
            sword.name = "sword-pick";
            sword.style.display = DisplayStyle.None;
            swordStills = new SwordStills(swordModels);
            // the lobby's hall behind the first and the third
            HallBehind(sword);

            swordBox = RBox(sword, 0f, 0f, StageWide, StageTall);
            swordBox.style.transformOrigin = new TransformOrigin(0f, 0f);
            BuildFound(swordBox);
            BuildPick(swordBox);
            BuildTeam(swordBox);
            BuildClash(swordBox);
            WarmSwordClips();
        }

        static Label Left(Label label)
        {
            label.style.unityTextAlign = TextAnchor.MiddleLeft;
            return label;
        }

        static Label Right(Label label)
        {
            label.style.unityTextAlign = TextAnchor.MiddleRight;
            return label;
        }

        static Label Bold(Label label)
        {
            label.style.unityFontStyleAndWeight = FontStyle.Bold;
            return label;
        }

        // ---------------------------------------------------------------- every frame

        void SyncSword(float now)
        {
            if (sword == null || screen == null) return;
            float t = State.SwordPick && !State.Matching ? State.Reveal : -1f;
            bool on = t >= 0f;
            if (on != swordShown)
            {
                swordShown = on;
                // R674: heard even with the window behind another (settings → 경기 잡힘 알림음).
                if (on) ScreenOverlay.MatchFound();
                sword.style.display = on ? DisplayStyle.Flex : DisplayStyle.None;
                var hidden = on ? new StyleEnum<Visibility>(Visibility.Hidden) : new StyleEnum<Visibility>(StyleKeyword.Null);
                foreach (var e in swordHides) e.style.visibility = hidden;
            }
            if (!on) { swordClosedAt = -1f; swordScreen = -1; pickTouched = false; pickSeen.Clear(); SyncSwordSound(-1f); return; }
            FitBox(swordBox);
            Sides(sideUs, sideThem);

            var stage = SwordPickDraft.StageAt(t, State.SwordAllPicked);
            if (stage == SwordPickDraft.Stage.Closed && swordClosedAt < 0f) swordClosedAt = Mathf.Min(t, (float)SwordPickDraft.CloseAt);
            float u = swordClosedAt >= 0f ? t - swordClosedAt : -1f;
            int which = stage == SwordPickDraft.Stage.Found ? 0 : stage == SwordPickDraft.Stage.Picking ? 1 : u < TeamSeconds ? 2 : 3;
            if (which != swordScreen)
            {
                swordScreen = which;
                foundGroup.style.display = which == 0 ? DisplayStyle.Flex : DisplayStyle.None;
                pickGroup.style.display = which == 1 ? DisplayStyle.Flex : DisplayStyle.None;
                teamGroup.style.display = which == 2 || which == 3 && u < TeamSeconds + ClashMeet ? DisplayStyle.Flex : DisplayStyle.None;
                clashGroup.style.display = which == 3 ? DisplayStyle.Flex : DisplayStyle.None;
                if (which > 1) pickStage.Dispose();   // (its figure and its large picture are not needed any more)
            }
            switch (which)
            {
                case 0: SyncFound(t); break;
                case 1: SyncPick(t - (float)SwordPickDraft.FoundSeconds, t); break;
                case 2: SyncTeam(u); break;
                default:
                    if (u < TeamSeconds + ClashMeet) SyncTeam(u);
                    else Shown(teamGroup, false);
                    SyncClash(u - TeamSeconds);
                    break;
            }
            WarmStills(which, t);
            // R631: the screen's sound (LoadingScreenView.SwordPickSound.cs)
            SyncSwordSound(t);
        }

        // The pieces with their swords drawn ahead, one a frame: our side's five while the found screen plays, then whatever of both sides is
        // chosen (theirs are first seen at the clash).
        void WarmStills(int which, float t)
        {
            if (which == 3 || t < .4f) return;
            int team = MyTeam();
            if (which < 2)
            {
                foreach (var piece in SwordMatchRules.Pickable)
                    if (Warm(piece, team, SwordOf(State.Me, piece))) return;
            }
            for (int side = 0; side < 2; side++)
                foreach (int e in side == 0 ? sideUs : sideThem)
                    if (Warm(PickOf(e), side == 0 ? team : 1 - team, SwordOf(e, PickOf(e)))) return;
        }

        // True when one was drawn now.
        bool Warm(PieceKind piece, int team, int skin) => !swordStills.Has(piece, team, skin) && swordStills.Get(piece, team, skin) != null;

        // The hall covers everything behind these screens from their first frame (the study is not drawn meanwhile; R1148: it
        // faded in over the study's board, which showed for a moment).
        bool SwordHallUp => swordShown;

        void FitBox(VisualElement box)
        {
            float w = screen.layout.width, h = screen.layout.height;
            if (float.IsNaN(w) || float.IsNaN(h) || w <= 0f || h <= 0f) return;
            float k = Mathf.Min(w / StageWide, h / StageTall);
            box.style.left = (w - StageWide * k) / 2f;
            box.style.top = (h - StageTall * k) / 2f;
            box.style.scale = new Scale(new Vector2(k, k));
        }

        // The players on this PC's side (this PC's own first) and the others, as indexes into State's lists.
        void Sides(List<int> ours, List<int> theirs)
        {
            ours.Clear();
            theirs.Clear();
            int myTeam = MyTeam();
            if (State.Me >= 0 && State.Me < State.Teams.Count) ours.Add(State.Me);
            for (int i = 0; i < State.Teams.Count; i++)
            {
                if (i == State.Me) continue;
                if (State.Teams[i] == myTeam) ours.Add(i); else theirs.Add(i);
            }
        }

        int MyTeam() => State.Me >= 0 && State.Me < State.Teams.Count ? State.Teams[State.Me] : 0;

        PieceKind PickOf(int i) => i >= 0 && i < State.Picks.Count ? State.Picks[i] : PieceKind.Pawn;

        // The teammate (name) holding this piece now, null for none.
        string Holder(PieceKind piece)
        {
            for (int k = 1; k < sideUs.Count; k++)
            {
                int e = sideUs[k];
                if (PickOf(e) == piece) return e < State.Names.Count ? State.Names[e] : "";
            }
            return null;
        }

        void SwordKeys()
        {
            if (ChatBox.KeysHeld || GameMenu.IsOpen || SettingsWindow.IsOpen) return;
            var pieces = SwordMatchRules.Pickable;
            for (int i = 0; i < pieces.Length; i++)
                if (KeyDown(KeyCode.Alpha1 + i) || KeyDown(KeyCode.Keypad1 + i)) MarkPiece(pieces[i]);
            // (until the player has marked one, a key pressed in passing chooses nothing)
            if (pickTouched && swordMarked.HasValue && (KeyDown(KeyCode.Space) || KeyDown(KeyCode.Return) || KeyDown(KeyCode.KeypadEnter)))
                ConfirmPiece(swordMarked.Value);
        }

        static bool KeyDown(KeyCode key)
        {
            try { return Input.GetKeyDown(key); }
            catch (InvalidOperationException) { return false; }
        }

        bool PickOpen => swordScreen == 1 && !Hiding && PickOf(State.Me) == PieceKind.Pawn && !swordAsked.HasValue;

        void MarkPiece(PieceKind piece)
        {
            if (!PickOpen || Holder(piece) != null) return;
            if (swordMarked != piece) SwordMark(false);
            swordMarked = piece;
            pickTouched = true;
        }

        void ConfirmPiece(PieceKind piece)
        {
            if (!PickOpen || Holder(piece) != null) return;
            swordMarked = piece;
            swordAsked = piece;
            PlayerPrefs.SetInt(LastPickKey, (int)piece);
            SwordMark(true);
            SwordPickRequested?.Invoke(piece);
        }

        const string IconFolder = "Loading/ChessIcons/";
        static readonly Dictionary<string, Texture2D> icons = new Dictionary<string, Texture2D>();

        // A piece's chess icon on an element (white for the white team, black for the black), set only when it changes.
        static void SetFigure(VisualElement element, ref string key, PieceKind piece, int team)
        {
            string want = piece == PieceKind.Pawn ? "" : piece + (team == 0 ? "_White" : "_Black");
            if (key == want) return;
            key = want;
            var texture = want == "" ? null : Icon(want);
            element.style.backgroundImage = texture != null ? new StyleBackground(texture) : new StyleBackground(StyleKeyword.None);
            element.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Contain);
        }

        static Texture2D Icon(string name)
        {
            if (!icons.TryGetValue(name, out var texture) || texture == null)
            {
                texture = Resources.Load<Texture2D>(IconFolder + name);
                if (texture == null) Debug.LogWarning("[Loading] 기물 아이콘이 없습니다: Resources/" + IconFolder + name);
                icons[name] = texture;
            }
            return texture;
        }

        void DisposeSword()
        {
            swordStills?.Dispose();
            pickStage.Dispose();
            swordModels.Clear();
        }
    }
}
