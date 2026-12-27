using System;
using System.Collections.Generic;
using System.Linq;
using ChessFight.Network;
using UnityEngine;
using UnityEngine.UIElements;

namespace ChessFight.Game
{
    // R1135 (2026-12-23, the user: "지금 뭔가 로비 화면이 마음에 안들어 직접 디자인 해서 너가 얼마나 대단한지 보여줘 전체 적인 배치는 JY
    // 배치를 참고해주면 돼"): the lobby's front over the new stage (LobbyStage.Hall.Front.cs). JY's places - five tabs at the top left, what
    // is mine at the top right, my pawn left of the middle, the mode card with its two buttons bottom right - and this game's
    // own materials:
    //   - the names over the pieces in plain white letters, as they were before R1135's cloth ribbons (the user 2026-12-23: "이름
    //     표는 전이 더 나아"). Two that would touch take two lines, the farther one higher on a thin pole.
    //   - the mode card's medallion before the mode's name, beside the mode's film (R1139, R1169, LobbyArt.ModeEmblem, ModeFilm).
    //   - at the bottom left, for a few seconds after a match, the challenge it brought on (R1142, NetworkHudView.GoalShow.cs); a press
    //     opens 도전과제 on it.
    //   - my crowns beside my name.
    // The stage answers: a piece pressed waves, cheers or hops (LobbyStage.Greet), and the party hops when the pointer comes
    // onto 매칭 시작 (Excite).
    public sealed partial class NetworkHudView
    {
        LobbyArt.ModeEmblem cardEmblem;
        Button goalCard;
        Label purseCount, goalName, goalCount;
        VisualElement goalPicture, goalFill, profileFace;
        int goalShown = -1, closetSeen = -1, crownsShown = -1;
        PieceKind? faceShown;
        bool frontShut;

        void BuildFront()
        {
            var art = root.Q<VisualElement>("lb-art");
            if (art != null) art.Add(cardEmblem = new LobbyArt.ModeEmblem { Words = new[] { root.Q<VisualElement>("lb-name"), root.Q<VisualElement>(className: "lb-small") } });
            if (modeCard != null && cardEmblem != null)
            {
                modeCard.RegisterCallback<PointerEnterEvent>(_ => cardEmblem.Over = modeCard.enabledInHierarchy);
                modeCard.RegisterCallback<PointerLeaveEvent>(_ => cardEmblem.Over = false);
            }
            play?.RegisterCallback<PointerEnterEvent>(_ => { if (play.enabledInHierarchy && LobbyStage.Current != null) LobbyStage.Current.Excite(); });

            // the piece I play most beside my name
            profileFace = root.Q<VisualElement>("profile-face");
            purseCount = root.Q<Label>("purse");
            root.Q("purse-crown")?.Add(new MenuMarks.CrownMark(PieceFigure.Hex(0xFFC03A), Color.clear, 0f));

            // the challenge a match has just brought on (NetworkHudView.GoalShow.cs)
            goalCard = Bind(root, "next-goal", () => { if (goalShown >= 0) OpenGoal(goalShown); });
            goalPicture = root.Q<VisualElement>("ng-pic");
            goalName = root.Q<Label>("ng-name");
            KeepIn(goalName, 180f, 15f, 11f);
            goalFill = root.Q<VisualElement>("ng-fill");
            goalCount = root.Q<Label>("ng-count");
            BuildGoalShow();

            // a press on a piece itself
            var hit = root.Q<VisualElement>("stage-hit");
            hit?.RegisterCallback<PointerDownEvent>(e =>
            {
                var stage = LobbyStage.Current;
                var page = root.worldBound;
                if (stage == null || e.button != 0 || page.width <= 0f || page.height <= 0f) return;
                int who = stage.PieceAt(new Vector2((e.position.x - page.x) / page.width, 1f - (e.position.y - page.y) / page.height));
                if (who >= 0) stage.Greet(who);
            });
        }

        void RenderFront(in HudModel model)
        {
            frontShut = model.Busy || model.ShowMatch;
            if (cardEmblem != null)
            {
                cardEmblem.Show(model.ModeKey);
                cardEmblem.Searching = model.Busy;
            }
            if (closetSeen == CourtCloset.Version) return;
            closetSeen = CourtCloset.Version;
            int crowns = CourtCloset.Balance;
            if (purseCount != null && crowns != crownsShown) purseCount.text = (crownsShown = crowns).ToString();
            var face = RecordGlance.Of(MatchRecords.Book, null, false).Piece;
            if (profileFace != null && faceShown != face) { faceShown = face; SetIcon(profileFace, face, 0); }
        }

        // ---------- the names over the pieces ----------

        // What is seen of each plate (the name, or the invite's pill), the words, the pole under a raised one.
        readonly List<VisualElement> plateFaces = new List<VisualElement>(), plateStems = new List<VisualElement>();
        readonly List<Label> plateNames = new List<Label>();
        readonly List<float> plateLifts = new List<float>();
        readonly List<Rect> plateBoxes = new List<Rect>();
        readonly List<int> plateOrder = new List<int>(), plateStack = new List<int>();
        readonly List<Vector3> plateAt = new List<Vector3>();   // x, y on the page, the depth
        const float PlateWide = 384f, PlateTall = 220f, PlateGap = 14f, PlateSettled = 31f, LiftSpeed = 260f;
        // While matching: the names would reach the block over them, so they are cut short (.names-tight) until it goes down.
        bool plateTight;

        // The column at the bottom right: with a bigger 메뉴 크기 and a note or the way back to a match in it, it reaches as far as
        // the invite's pill. (While matching it stands over the names, at the top centre: NetworkHudView.StationMove.cs.)
        Rect ColumnBox()
        {
            if (stationUp || bottomRight == null || bottomRight.resolvedStyle.display == DisplayStyle.None) return default;
            var box = root.WorldToLocal(bottomRight.worldBound);
            return float.IsNaN(box.width) ? default : new Rect(box.x, box.y - 6f, box.width, box.height + 6f);
        }

        // Nearest first, each plate over its piece; one that would touch a nearer one goes up over that one. It comes down again
        // only when there is clearly room, so the names do not jump while the camera gives way to the pointer.
        void SettlePlates()
        {
            plateOrder.Clear();
            for (int i = 0; i < plates.Count; i++) if (plateAt[i].z > 0f) plateOrder.Add(i);
            plateOrder.Sort((a, b) => plateAt[a].z.CompareTo(plateAt[b].z));
            // The nearer lies over the farther, so the pole of a raised name goes behind the names it passes.
            if (!plateOrder.SequenceEqual(plateStack))
            {
                plateStack.Clear();
                plateStack.AddRange(plateOrder);
                foreach (int i in plateStack) plates[i].SendToBack();
            }
            while (plateBoxes.Count < plates.Count) plateBoxes.Add(default);
            var column = ColumnBox();
            float ceiling = StationFoot() + 8f;
            if (!stationUp && plateTight) lineupLayer.EnableInClassList("names-tight", plateTight = false);
            float gap = plateTight ? 6f : PlateGap, settled = plateTight ? PlateGap : PlateSettled;
            for (int k = 0; k < plateOrder.Count; k++)
            {
                int i = plateOrder[k];
                var face = plateFaces[i].layout;
                float w = face.width, h = face.height;
                if (float.IsNaN(w) || w <= 0f) { plateBoxes[i] = default; continue; }
                float room = plateLifts[i] > 0f ? settled : gap, lift = 0f;
                var box = new Rect(plateAt[i].x - w * .5f, plateAt[i].y - h, w, h);
                for (int again = 0; again < plateOrder.Count; again++)
                {
                    bool moved = false;
                    for (int n = i < lineup.Count && lineup[i].Invite ? -1 : 0; n < k && !moved; n++)
                    {
                        var other = n < 0 ? column : plateBoxes[plateOrder[n]];
                        if (other.width <= 0f || box.xMax + room <= other.xMin || box.xMin - room >= other.xMax || box.yMin >= other.yMax || box.yMax <= other.yMin) continue;
                        lift = plateAt[i].y - other.yMin + 1f;
                        box.y = plateAt[i].y - lift - h;
                        moved = true;
                    }
                    if (!moved) break;
                }
                plateBoxes[i] = box;
                if (box.yMin < ceiling && !plateTight) lineupLayer.EnableInClassList("names-tight", plateTight = true);
                bool fresh = plates[i].style.display != DisplayStyle.Flex;
                plateLifts[i] = fresh ? lift : Mathf.MoveTowards(plateLifts[i], lift, LiftSpeed * Time.unscaledDeltaTime);
            }
        }
    }
}
