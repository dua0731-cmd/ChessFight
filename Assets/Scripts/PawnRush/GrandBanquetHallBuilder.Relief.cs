using ChessFight.Gameplay;
using UnityEngine;
using BE = ChessFight.Network.BanquetEasyRules;

namespace ChessFight.PawnRush
{
    // R1059 (the user's pick of R1055, 2026-12-12 "이대로 짓기" - an easy way only where a beat stays hard once its obstacle
    // stops: "대계단의 계단처럼 장애물만 없으면 쉽게 건널 수 있는 구간은 굳이 추가적으로 다리를 놓거나 하지 않아도 돼. 배
    // 다리처럼 장애물이 멈춘다고 해서 쉽게 건너지 못하는 곳들을 위주로 기획하면 돼"; the plan beat by beat:
    // Docs/PawnRush/PAWN_RUSH_RELIEF_WAYS_V3_PROPOSAL.md): the grand banquet hall's relief (SectionRelief, given once the
    // mini-game after the hall is cleared, on every PC from the obstacle clock). The way stays the hall's own way, round the
    // whole hall; each beat that stays hard is made easy where it is, by its own carriers and in the hall's own things:
    //
    //   1 the waiters        walk a gap and stand, a gap every 6.6 s (BanquetWaiter.Ease): one stands with his tray at the
    //                        counter's edge, level with it (at most 3.8 s to wait), one beside the long table with his tray
    //                        lifted to its height on a brass pole (BanquetWaiterBody) - on at the counter, off onto the table.
    //   2 the tablecloth     the magician's trick ends, the cloth lies (TableclothTrick.Relieve): nothing else is needed.
    //   3 the cloche lifts   stand open 6 s at the table and 6 s at the dais (ClocheLift.Ease).
    //   4 the waltz          the floor eases to a stand whenever a queen stands at the dais's boarding place or at the
    //                        rostrum, 2.6 s, and she lets a gold gate down over the gap; a gold rail round her shoulders
    //                        keeps her riders on, with nothing to hold (WaltzCouple.Ease, BanquetQueenGate). The boarding
    //                        and alighting lamps light for it (ClockLamp.Follow), and the coach counts to it.
    //   5 the kettledrums    the small one throws everyone onto the big one's middle (LaunchPad.AimEach); the big one throws
    //                        onto the buffet as before.
    //   6 the fountain       wafers come out of the chocolate and wind up round its three tiers, spun sugar goes on from its
    //                        top up to the loft (BanquetFountainPiece, BanquetEasyRules.FountainWay): 65 m walked, 13
    //                        degrees at most. The loft's ladder stays for whoever leaps.
    //   7 the chandeliers    hold 2.5 s at each end of every swing (LooseChandeliers.Relieve, called before this).
    //
    // What R960 · R1025 · R1045 laid instead - the gangways, the king's stair, the buffet gangway, the stage stair, the
    // lamplighters' walk (ReliefWay.Plan has nothing for the hall now), the lifts parked at the dais, the checkpoints moved
    // to the king's stair, the orchestra floor's kill volume put out - is gone: whoever is anywhere on the way when the relief
    // comes goes on from there, and a fall goes back to its checkpoint as before. Every carrier switches at a seam of its own
    // schedule (BanquetEasyRules: where the plain and the easy one agree in place and speed), so nothing jumps and every PC
    // shows the same once it has switched.
    public static partial class GrandBanquetHallBuilder
    {
        public const string EasyFountainName = "Relief way (banquet): wafer spiral";
        // The small kettledrum's head (its LaunchPad), which aims each throw from the relief on.
        public const string SmallDrumHead = "BH timpano N head";
        // The lamps light this long before a queen's gate is down at their stop, and while it is (as before a plain stop).
        public const float EasyLampBefore = 1.2f;

        // The cloche lifts' easy cycles on the clock: the west one's from 0, the east one's half a cycle (9.4 s) later - one
        // stands open at the table while the other does at the dais.
        public static float EasyLiftDelay(int lift) => (float)(lift * .5 * BE.LiftPeriod(BE.EasyLiftBoard, BE.EasyLiftTop));

        static Material Wafer => Arena.Lit("M_BanquetWafer", Arena.Hex("#D9A45B"), 0f, .75f);
        static Material Sugar => Arena.Lit("M_BanquetSugar", Arena.Hex("#F4E6C6"), .12f, .15f);

        // The hall's own part of its relief: returns how many easy ways it opened, and how many of its devices it ended.
        public static int Relieve(PawnRushSection section, out int ended)
        {
            ended = 0;
            if (section == null) return 0;
            var found = section.transform.Find(GrandBanquetHallSection.ContentName);
            var content = found != null ? found : section.transform;
            double now = ObstacleClock.Now;
            int ways = 0;

            // 2: the trick ends.
            foreach (var trick in content.GetComponentsInChildren<TableclothTrick>(true))
            {
                trick.Relieve();
                ended++;
            }

            // 1: the waiters walk and stand.
            int waiters = 0;
            foreach (var waiter in content.GetComponentsInChildren<BanquetWaiter>(true))
            {
                waiter.Ease(now);
                if (waiter.GetComponent<BanquetWaiterBody>() == null) BanquetWaiterBody.Make(waiter, Brass);
                waiters++;
            }
            if (waiters > 0) ways++;

            // 3: the lifts stand open longer (a platter and its cloche on the same side given the same).
            float middle = (ClocheX[0] + ClocheX[1]) * .5f;
            int lifts = 0;
            foreach (var lift in content.GetComponentsInChildren<ClocheLift>(true))
            {
                lift.Ease(now, EasyLiftDelay(lift.transform.localPosition.x < middle ? 0 : 1));
                lifts++;
            }
            if (lifts > 0) ways++;

            // 4: the waltz stands at the two stops, and the standing queen lets her gate down.
            WaltzCouple first = null;
            foreach (var couple in content.GetComponentsInChildren<WaltzCouple>(true))
            {
                couple.Ease(now);
                if (couple.GetComponent<BanquetQueenGate>() == null) BanquetQueenGate.Make(couple, now, Brass, Carpet);
                if (first == null) first = couple;
            }
            if (first != null)
            {
                ways++;
                double from = first.EasedFrom;
                foreach (var lamp in content.GetComponentsInChildren<ClockLamp>(true))
                {
                    int stop = lamp.name.StartsWith("BH boarding lamp") ? 0 : lamp.name.StartsWith("BH alighting lamp") ? 1 : -1;
                    if (stop < 0) continue;
                    lamp.Follow(from, t => BE.WaltzWait(t, from, BanquetWaltz.Period, BanquetWaltz.AlightAt, stop) <= EasyLampBefore);
                }
            }

            // 5: the small kettledrum aims each throw at the big one's middle.
            foreach (var pad in content.GetComponentsInChildren<LaunchPad>(true))
                if (pad.name == SmallDrumHead)
                {
                    pad.AimEach();
                    ways++;
                }

            // 6: the wafers and the sugar up the fountain.
            if (content.Find(EasyFountainName) == null && BanquetFountainPiece.Lay(content, EasyFountainName, now, Wafer, Sugar, Brass) > 0) ways++;
            return ways;
        }
    }
}
