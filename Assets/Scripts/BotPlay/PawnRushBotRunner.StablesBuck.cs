using ChessFight.PawnRush;
using ChessFight.RagdollLab;
using UnityEngine;
using PawnState = ChessFight.RagdollLab.PawnState;
using KS = ChessFight.PawnRush.KnightStablesBuilder;
using KT = ChessFight.PawnRush.KnightStablesTimes;

namespace ChessFight.BotPlay
{
    // 나이트 마구간 ⑥ the bucking knights on the gatehouse bridge: five rows of two knights on the stalls' straw (x 27.7 down to
    // 10.9, lanes z 97.15 and 100.85); the only way past a row is over a knight's back - onto the small block at its east
    // flank (0.5 m, then 1.0 m), onto its back (1.9 m), down its west flank. In each row one knight bucks whoever gets on it
    // (thrown back east over the row behind) and is upset from then on (red ears, rearing every 3 s); the calm one, once
    // crossed, lowers its head (BuckingKnights). s7 (12-19): 7 of 18 rescues stood before the first row - the way map's hops
    // at the 0.35 m block landed a metre off, again and again. What a person does: a lane per row - the calm one once it is
    // shown (a knight seen throwing, or one seen crossed: BuckingKnights.Upset / Proven, then CalmLane), else a guess -; up
    // in short hops from a standing start square in front of the block, over the back, off its west flank
    // ("stables_buck_row", "stables_buck_hop"). Off with -botNoStables.
    public sealed partial class PawnRushBotRunner
    {
        bool StablesBuck(Bot b, Stables s, StablesRun r, RagdollPawn pawn, Vector3 feet, float clock, ref PawnInput input)
        {
            var bk = s.Buck;
            int rows = KT.RowsX.Length;
            float straw = KS.TowerY + KS.KnFloorH, fy = feet.y - straw;
            bool on = bk != null && feet.x > KT.RowsX[rows - 1] + KS.KnBackX0 - .2f && feet.x < KS.KnStrawX1 + KS.KnStoneD + .6f
                      && feet.z > KS.BridgeZ0 + .2f && feet.z < KS.BridgeZ1 - .2f && feet.y > KS.TowerY - .4f && feet.y < straw + 2.8f;
            if (!on) { r.BuckRow = -1; return false; }
            if (pawn.State != PawnState.Active) return false;
            // its row: the first not yet behind it (its back's west flank)
            int row = -1;
            for (int k = 0; k < rows; k++)
                if (feet.x > KT.RowsX[k] + KS.KnBackX0 - .15f) { row = k; break; }
            if (row < 0) { r.BuckRow = -1; return false; }
            bool known = bk.Upset(row) || bk.Proven(row);
            bool mounted = fy > .3f && feet.x < KT.RowsX[row] + KS.KnBlockX + .1f;
            if (row != r.BuckRow || (known && !mounted && r.BuckLane != bk.CalmLane(row)))
            {
                r.BuckRow = row;
                r.BuckLane = known ? bk.CalmLane(row) : (b.Index + row) % 2;
                r.BuckStep = -1;
                log.Line("stables_buck_row", clock).S("bot", b.Name).I("row", row).I("lane", r.BuckLane).B("known", known).V("at", feet).End();
            }
            float x = KT.RowsX[row], zl = KT.LanesZ[r.BuckLane];
            if (!pawn.Grounded) return true;   // (a hop: its own way down)
            int step = fy > 1.45f ? 3 : fy > .75f ? 2 : fy > .3f ? 1 : 0;
            if (step == 3)
            {
                // on its back: off its west flank
                StWalk(s, feet, new Vector3(x + KS.KnBackX0 - 1.1f, feet.y, zl), Vector3.left, .3f, false, ref input);
                return true;
            }
            if (step == 0)
            {
                // (to the straw in front of the block, square to it, then a hop from standing)
                if (feet.x > x + 2.6f || Mathf.Abs(feet.z - zl) > .3f || feet.x > x + 1.8f)
                {
                    StWalk(s, feet, new Vector3(x + 1.55f, feet.y, zl), Vector3.left, feet.x > x + 2.6f ? .8f : .4f, false, ref input);
                    // (the stone steps up onto the straw at its east end)
                    if (fy < -.25f && feet.x < KS.KnStrawX1 + KS.KnStoneD + .4f && clock >= r.NextJump) { input.jump = true; r.NextJump = clock + .7f; }
                    return true;
                }
            }
            // a short hop west: onto the low block, the high one, the back
            input = default;
            var west = s.Frame.TransformDirection(Vector3.left);
            var across = s.Frame.TransformDirection(Vector3.forward) * Mathf.Clamp((zl - feet.z) * 1.5f, -.4f, .4f);
            input.move = (west * .5f + across);
            input.aim = west;
            if (clock >= r.NextJump)
            {
                input.jump = true;
                r.NextJump = clock + .65f;
                if (step != r.BuckStep) log.Line("stables_buck_hop", clock).S("bot", b.Name).I("row", row).I("lane", r.BuckLane).I("step", step).End();
                r.BuckStep = step;
            }
            return true;
        }
    }
}
