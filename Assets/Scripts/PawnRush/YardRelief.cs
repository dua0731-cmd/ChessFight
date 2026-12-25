using System.Collections.Generic;
using ChessFight.Game;
using ChessFight.Gameplay;
using UnityEngine;
using CY = ChessFight.Network.CarriageYardEasyRules;

namespace ChessFight.PawnRush
{
    // R1057 (the user's pick of R1055, 2026-12-12 "이대로 짓기"; R1055 was their words of that day: "대계단의 계단처럼
    // 장애물만 없으면 쉽게 건널 수 있는 구간은 굳이 추가적으로 다리를 놓거나 하지 않아도 돼. 배 다리처럼 장애물이 멈춘다고
    // 해서 쉽게 건너지 못하는 곳들을 위주로 기획하면 돼"; R1050 theirs of 12-09: "전체적인 컨셉이 흐트러지지 않으면서도 큰
    // 어려움 없이 유저가 코스를 클리어 할 수 있게. 그리고 코스를 돌던 유저도 해당 코스에서부터 자연스럽게 쉽게 넘어갈 수
    // 있게"): the Royal Carriage Yard's easy way where stopping its obstacle is not enough, in place of R783's planks over
    // the giant wheel's gap and its ramps up onto the loft and the cliff (Docs/PawnRush/PAWN_RUSH_RELIEF_WAYS_V3_PROPOSAL.md,
    // cards 2, 6 and 8). The yard's own machines do it, timed on the shared obstacle clock (CarriageYardEasyRules):
    //
    //   beat 2, the giant waterwheel   the miller turns the flume's water aside (the pour dries up, YardWaterfall.Dry) and
    //   -> stopped, step boards        the wheel runs down to a stop with its spokes clear of both walkways
    //                                  (HorizontalWaterwheel.Stop); then a step board on chains from a gallows comes down
    //                                  over each walkway's 3.4 m gap (YardStepBoard). Within about 13 s.
    //   beat 6, the loft hoists        the pallets sit 4 s at the floor and at the loft instead of 2.2 (PalletHoist.Ease):
    //   -> slow hoists                 walked onto and ridden up. The loft's 2.4 m drop at its north end is the course.
    //   beat 8, the lifting wheel      a noria: it turns a quarter turn at a time and stands (VerticalWaterwheel.Noria), four
    //   -> the noria                   buckets hanging level from its rims (NoriaBucket, NoriaGate): walked into at the
    //                                  basin's edge, carried up, walked out of onto the landing at the top. Its handles
    //                                  still carry whoever holds one.
    //
    //   beat 5, the timber cranes      R1175: each lays its raft over the log pond at its west or east dock and leaves it
    //   -> two bridges                 there (SlewCrane.Settle): walked over.
    //
    // Whoever was on a walkway walks on over the board; whoever held the lifting wheel rides on and is let go as before;
    // whoever falls in starts again at CP1 or CP3 and walks it. The rest of the yard (the carriages, the conveyor, the
    // storage rows, the slamming chests) goes as in R783, and the last gate opens (SectionRelief). Every
    // PC does this from its own moment the way opened.
    public static class YardRelief
    {
        const float HoistSeconds = 4f;
        // The signs over the two wheels, and what they say once the easy way is open (Strings.txt has both).
        const string GiantSign = "2. 거대 물레방아: 바퀴살 사이 구멍으로 점프 + 다이빙", GiantEasy = "2. 거대 물레방아: 멈춘 바퀴 옆 디딤판으로 건너기";
        const string LiftSign = "물레방아에 점프해서 매달리기 (우클릭을 누른 채로)", LiftEasy = "물레방아 두레박: 멈추면 걸어 들어가 타기";

        // Opens it in the yard `section` (any section holding these machines). Returns how many ways it opened (the
        // crossing, the rafts, the hoists, the noria).
        public static int Open(PawnRushSection section)
        {
            if (section == null) return 0;
            double now = ObstacleClock.Now;
            var yard = section.GetComponentInChildren<RoyalCarriageYard>(true);
            float gap = yard != null ? yard.CrossingGap : RoyalCarriageYard.DefaultGap;
            int ways = 0;

            // beat 2: the wheel stops, the step boards come down
            foreach (var wheel in section.GetComponentsInChildren<HorizontalWaterwheel>(true))
            {
                if (!wheel.gameObject.activeInHierarchy) continue;
                wheel.Stop(now);
                StepBoards(wheel, gap);
                TurnWaterAside(wheel.transform.parent);
                Retell(wheel.transform.parent, GiantSign, GiantEasy);
                ways++;
            }

            // beat 6: the hoists slow down
            int hoists = 0;
            foreach (var hoist in section.GetComponentsInChildren<PalletHoist>(true))
            {
                if (!hoist.gameObject.activeInHierarchy) continue;
                hoist.Ease(now, HoistSeconds);
                hoists++;
            }
            if (hoists > 0) ways++;

            // beat 5 (R1175): both timber cranes leave their rafts lying over the log pond
            int rafts = 0;
            foreach (var crane in section.GetComponentsInChildren<SlewCrane>(true))
            {
                if (!crane.gameObject.activeInHierarchy) continue;
                crane.Settle(now);
                rafts++;
            }
            if (rafts > 0) ways++;

            // beat 8: the lifting wheel becomes a noria
            foreach (var wheel in section.GetComponentsInChildren<VerticalWaterwheel>(true))
            {
                if (!wheel.gameObject.activeInHierarchy) continue;
                if (!wheel.Noria(now))
                {
                    Debug.LogWarning("[PawnRush] 낙오자 구제 - 세로 물레방아 " + wheel.name + "가 거꾸로 돌아 두레박을 달 수 없습니다");
                    continue;
                }
                var group = new GameObject("Relief way (yard): noria buckets").transform;
                group.SetParent(wheel.transform.parent, false);
                for (int k = 0; k < CY.Buckets; k++) NoriaBucket.Make(wheel, k, group);
                Retell(wheel.transform.parent, LiftSign, LiftEasy);
                ways++;
            }
            return ways;
        }

        // ------------------------------------------------------------------ beat 2: the step boards

        // In the canal's frame (the wheel's parent: the walkways along z, their deck DeckBelowAxle under the axle): a board
        // over each walkway's gap, hinged on its south end, from 0.15 m outside where the stopped spokes cross the deck to
        // the walkway's outer edge.
        static void StepBoards(HorizontalWaterwheel wheel, float gap)
        {
            var canal = wheel.transform.parent;
            var group = new GameObject("Relief way (yard): step boards").transform;
            group.SetParent(canal, false);
            var axle = wheel.transform.localPosition;
            float deck = axle.y - wheel.DeckBelowAxle;
            float walkInner = wheel.PassageOffset - wheel.PassageWidth * .5f, walkOuter = wheel.PassageOffset + wheel.PassageWidth * .5f;
            double tilt = CY.GiantStopAt * System.Math.PI / 180.0;
            float spoke = (float)(wheel.DeckBelowAxle * System.Math.Tan(tilt) + CY.GiantSpokeHalf / System.Math.Cos(tilt));
            float inner = Mathf.Max(walkInner, spoke + .15f);
            float hinge = axle.z - gap * .5f - YardStepBoard.Overlap, length = gap + 2f * YardStepBoard.Overlap;
            float water = RoyalCarriageYard.CanalSurface;
            foreach (float side in new[] { -1f, 1f })
            {
                float x0 = side < 0f ? -walkOuter : inner, x1 = side < 0f ? -inner : walkOuter;
                float w0 = side < 0f ? -walkOuter : walkInner, w1 = side < 0f ? -walkInner : walkOuter;
                YardStepBoard.Make(group, side < 0f ? "Step board W" : "Step board E", x0, x1, deck, hinge, length, w0, w1, water, wheel);
            }
        }

        // The flume's water goes aside: what has left its mouth falls on (the worked-out water) and the drawn pour, spill
        // and foam under the wheel go (switched off, so the water's quality tiers cannot show them again).
        static void TurnWaterAside(Transform canal)
        {
            if (canal == null) return;
            foreach (var fall in canal.GetComponentsInChildren<YardWaterfall>(true)) fall.Dry(Time.time);
            foreach (Transform t in canal)
                if (t.name == "Pour" || t.name == "Spill" || t.name == "Foam") t.gameObject.SetActive(false);
        }

        // A sign of the yard's (YardKit.Label: named after its Korean) says something else from now on, in the game's
        // language (SignText).
        static void Retell(Transform group, string from, string to)
        {
            if (group == null) return;
            foreach (var text in group.GetComponentsInChildren<TextMesh>(true))
            {
                if (text.name != "Label " + from) continue;
                text.name = "Label " + to;
                text.text = to;
                SignText.TranslateUnder(text.transform);
            }
        }

        // ------------------------------------------------------------------ materials

        static readonly Dictionary<string, Material> materials = new Dictionary<string, Material>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => materials.Clear();

        // The yard's own material of that name (PawnRushCarriageYard), or `fallback`.
        public static Material Mat(string name, Material fallback)
        {
            if (materials.TryGetValue(name, out var found) && found != null) return found;
            var material = Resources.Load<Material>("PawnRushCarriageYard/Materials/" + name);
            if (material == null) material = fallback;
            materials[name] = material;
            return material;
        }
    }
}
