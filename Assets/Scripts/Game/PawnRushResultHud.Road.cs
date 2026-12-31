using ChessFight.Network;
using UnityEngine;
using UnityEngine.UIElements;

namespace ChessFight.Game
{
    // R1262 왕관 길, along the foot's left: the file with the pawn walking what this match gave it (CrownRoadRow), how many squares and
    // for what, and the crowns in the purse. It sets out once the package is in (p4); the crown is in the purse as the pawn is crowned.
    // Nothing for one who only watched.
    public sealed partial class PawnRushResultHud
    {
        const float RoadLeft = 30f, RoadWide = 326f, FootTall = 76f, RoadAfter = .5f;
        VisualElement reward;
        CrownRoadRow road;
        Label gain, why, purse;
        CrownWalk walk;
        bool walked, crowned;
        float roadFrom;

        void BuildRoad()
        {
            walked = crowned = false;
            reward = Row();
            reward.style.position = Position.Absolute;
            reward.style.left = RoadLeft; reward.style.top = 0; reward.style.height = FootTall;
            reward.style.transformOrigin = new TransformOrigin(Length.Percent(0f), Length.Percent(66f));
            road = new CrownRoadRow();
            road.style.width = RoadWide; road.style.height = FootTall; road.style.flexShrink = 0;
            reward.Add(road);
            var words = new VisualElement { pickingMode = PickingMode.Ignore };
            words.style.marginLeft = 22; words.style.marginTop = 8; words.style.flexShrink = 0;
            words.Add(gain = Display("", 24f, GoldLine));
            gain.style.alignSelf = Align.FlexStart;
            gain.style.transformOrigin = new TransformOrigin(Length.Percent(0f), Length.Percent(60f));
            gain.style.textShadow = new TextShadow { offset = new Vector2(0, 1.5f), blurRadius = 3, color = Rgba(0, 0, 0, .8f) };
            words.Add(why = Text("", 13f, Soft));
            why.style.marginTop = 1;
            reward.Add(words);
            var crown = new MenuMarks.CrownMark(GoldLine, Color.clear, 0f);
            crown.style.flexGrow = 0; crown.style.flexShrink = 0;
            crown.style.width = 22; crown.style.height = 17; crown.style.marginLeft = 34; crown.style.marginRight = 8; crown.style.marginTop = 8;
            reward.Add(crown);
            reward.Add(purse = Bold("", 18f, Warm));
            purse.style.marginTop = 8;
            reward.style.opacity = 0;
            reward.style.display = DisplayStyle.None;
            foot.Add(reward);
        }

        // As large as the buttons on the right leave room for (a note beside them, a longer language).
        void FitRoad(GeometryChangedEvent _)
        {
            float room = act.layout.xMin - RoadLeft - 14f, wide = reward.layout.width, size = wide > room && room > 0f ? room / wide : 1f;
            if (!float.IsNaN(size)) reward.style.scale = new Scale(new Vector2(size, size));
        }

        void StepRoad(float tp)
        {
            if (!walked)
            {
                if (!(CourtCloset.WalkNow is CrownWalk now)) return;
                walked = true;
                walk = now;
                roadFrom = Mathf.Max(times[3], tp) + RoadAfter;
                road.Set(walk);
                gain.text = Loc.F("+{0}칸", walk.Steps);
                gain.style.color = walk.Steps > 0 ? GoldLine : Dim;
                why.text = Why(walk);
                purse.text = (CourtCloset.Balance - walk.Crowns).ToString();
                reward.style.display = DisplayStyle.Flex;
            }
            float t = tp - roadFrom;
            road.Step(t);
            if (walk.Crowns <= 0) return;
            float k = Mathf.Clamp01((t - road.CrownAt) / .5f), punch = t >= road.CrownAt ? Keys(k, Ease.Punch, (0, 1f), (.35f, 1.22f), (1, 1f)) : 1f;
            gain.style.scale = purse.style.scale = new Scale(new Vector2(punch, punch));
            if (t >= road.CrownAt == crowned) return;
            crowned = !crowned;
            gain.text = crowned ? Loc.F("왕관 +{0}", walk.Crowns) : Loc.F("+{0}칸", walk.Steps);
            purse.text = (CourtCloset.Balance - (crowned ? 0 : walk.Crowns)).ToString();
        }

        // What the squares were for, or why there are none.
        static string Why(CrownWalk walk) => walk.Idle ? Loc.T("움직이지 않은 경기는 칸이 없습니다")
            : Loc.F("경기 {0}칸", walk.Finish) + (walk.Win > 0 ? "   " + Loc.F("승리 {0}칸", walk.Win) : "");
    }
}
