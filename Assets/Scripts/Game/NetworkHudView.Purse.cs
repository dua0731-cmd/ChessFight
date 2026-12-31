using ChessFight.Network;
using UnityEngine;
using UnityEngine.UIElements;

namespace ChessFight.Game
{
    // My crowns in the top bar (R1185) and, before them, how far the pawn has come on 왕관 길 (R1262, CrownRoadBar). With the pointer on
    // them a small plate says how many squares are left to the next crown.
    public sealed partial class NetworkHudView
    {
        VisualElement purseBox;
        CrownRoadBar purseRoad;
        Label purseCount, roadTip;
        int crownsShown = -1;

        void BuildPurse()
        {
            purseBox = root.Q<VisualElement>("purse-box");
            purseCount = root.Q<Label>("purse");
            root.Q("purse-crown")?.Add(new MenuMarks.CrownMark(PieceFigure.Hex(0xFFC03A), Color.clear, 0f));
            var place = root.Q("purse-road");
            if (place == null || purseBox == null) return;
            place.Add(purseRoad = new CrownRoadBar());
            purseRoad.StretchToParentSize();

            roadTip = Text("", "a-road-tip wn", root);
            Show(roadTip, false);
            purseBox.RegisterCallback<PointerEnterEvent>(_ => TipPurse(true));
            purseBox.RegisterCallback<PointerLeaveEvent>(_ => TipPurse(false));
            roadTip.RegisterCallback<GeometryChangedEvent>(_ => PlaceTip());
        }

        void RenderPurse()
        {
            int crowns = CourtCloset.Balance;
            if (purseCount != null && crowns != crownsShown) purseCount.text = (crownsShown = crowns).ToString();
            purseRoad?.Set(CourtCloset.Road.Step);
        }

        /// <summary>The plate as with the pointer on the crowns, for a picture.</summary>
        public void PreviewPurse(bool on) => TipPurse(on);

        void TipPurse(bool on)
        {
            if (on)
            {
                roadTip.text = Loc.F("왕관까지 {0}칸", CourtCloset.Road.Left);
                roadTip.BringToFront();
            }
            Show(roadTip, on);
            PlaceTip();
        }

        // Under the crowns, inside the window.
        void PlaceTip()
        {
            float wide = roadTip.layout.width;
            if (!(wide > 1f)) return;
            var box = root.WorldToLocal(purseBox.worldBound);
            roadTip.style.left = Mathf.Clamp(box.center.x - wide * .5f, 12f, Mathf.Max(12f, root.layout.width - wide - 12f));
        }
    }
}
