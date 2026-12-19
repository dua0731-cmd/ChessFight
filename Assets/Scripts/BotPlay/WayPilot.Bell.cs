using ChessFight.Gameplay;
using ChessFight.PawnRush;
using ChessFight.RagdollLab;
using UnityEngine;
using CT = ChessFight.PawnRush.RoyalClockTowerTimes;

namespace ChessFight.BotPlay
{
    // The great bell's ring (BellRing: the clock tower's bell loft): for 1.2 s every 7.5 s whoever stands on a walked beam is
    // knocked off it across - 19 m down into the pendulum pit - and the beams run 38 m with no floor beside them, so no
    // crossing fits between two rings. The sign: "들보 옆에 매달려 버틸 것" - hang from the beam's side. 12-19 s6: 45 falls
    // off the beams a run (3.8 a bot), all at the ring. Standing on a beam with the ring under a second away: off its nearer
    // side facing it, the button held, so the hands catch its edge as the body goes down; hung there through the ring; then
    // held forward over it (the pawn's own pull-up, RagdollPawn.Jump's autoVault) and on. Next to a beam (its ends, the stair
    // head) the bot waits off it till the ring is over. Its plan is dropped when it starts and made again after.
    public sealed partial class WayPilot
    {
        public int Braces, BracesHung;
        static BellRing bellSeen;
        static float bellLooked = -99f;
        static Vector4[] bellBeams;
        static float bellTop;
        int braceBeam = -1;
        Vector3 braceOff;
        double braceSince;
        bool braceHung;
        const float BraceLead = 1f, BraceAfter = .15f;

        static BellRing BellNow()
        {
            if (bellSeen == null && Time.time - bellLooked > 3f || Time.time < bellLooked)
            {
                bellLooked = Time.time;
                bellSeen = Object.FindFirstObjectByType<BellRing>(FindObjectsInactive.Exclude);
                bellBeams = null;
                if (bellSeen != null)
                    try { bellBeams = WayDangers.Read<Vector4[]>(bellSeen, "beams"); bellTop = WayDangers.Read<float>(bellSeen, "top"); }
                    catch (System.Exception) { bellBeams = null; }
            }
            return bellSeen != null && bellBeams != null && bellBeams.Length > 0 ? bellSeen : null;
        }

        static bool OnLedge(RagdollPawn pawn) => pawn.handL != null && pawn.handL.HoldingLedge || pawn.handR != null && pawn.handR.HoldingLedge;

        // True: the input is the brace's this step.
        bool Bell(ref PawnInput input, RagdollPawn pawn, double T)
        {
            if (braceBeam < 0 && (map == null || section < 0)) return false;
            var bell = BellNow();
            if (bell == null) { braceBeam = -1; return false; }
            double period = CT.Tick * CT.StrikeEvery;
            float u = (float)CT.Mod(ObstacleClock.Now - CT.StrikeTime(0), period);
            bool near = u > period - BraceLead || u < CT.RingShake + BraceAfter;
            var lf = bell.transform.InverseTransformPoint(feet);
            bool hung = OnLedge(pawn);
            bool stands = bell.Stands(lf, out int beam);
            if (braceBeam >= 0)
            {
                var toBeam = -braceOff;
                if (hung) braceHung = true;
                bool over = !near || T - braceSince > 6.0;
                // (still on the beam while its feet are over its edge - 12-19 s7: ended there on "not standing", 208 of 220
                // braces ended in 0.3 s and were begun again at the edge, where the ring found them: on it up to 0.6 m down)
                bool below = lf.y < bellTop - .6f;
                if (!over && (hung || !pawn.Grounded || !below))
                {
                    Intent = "종 울림: 들보에 매달리기";
                    input.grab = true;
                    input.aim = toBeam;
                    // off the edge on its feet; in the air, the hands to the edge; hung, still (forward would vault back up)
                    input.move = hung ? Vector3.zero : pawn.Grounded ? braceOff * .6f : toBeam * .3f;   // (slow: the hands stay over the edge)
                    return true;
                }
                if (hung && T - braceSince < 9.0)
                {
                    Intent = "종 울림 뒤: 들보 위로";
                    input.grab = true;
                    input.aim = toBeam;
                    input.move = toBeam;
                    return true;
                }
                if (pawn.Grounded && (below || !near) || T - braceSince > 9.0)
                {
                    if (braceHung) BracesHung++;
                    world.Line("way_bell_end")?.S("bot", name).I("sec", section).B("hung", braceHung).B("on_beam", stands).F("s", (float)(T - braceSince), "0.#").V("pos", feet).End();
                    braceBeam = -1;
                    plan.Ok = false;
                    nextPlan = T;
                    return false;
                }
                input.grab = true;
                input.aim = toBeam;
                return true;
            }
            if (!near || !pawn.Grounded || hung) return false;
            if (!stands)
            {
                // at a beam's end or beside it, about to go on: not now
                if (Mathf.Abs(lf.y - bellTop) > .8f || leap != null && leap.Jumped) return false;
                foreach (var b in bellBeams)
                    if (lf.x > b.x - 1f && lf.x < b.y + 1f && lf.z > b.z - 1f && lf.z < b.w + 1f)
                    {
                        Intent = "종 울림: 들보 앞에서 기다리기";
                        input.move = Vector3.zero;
                        return true;
                    }
                return false;
            }
            var bm = bellBeams[beam];
            bool alongZ = bm.w - bm.z > bm.y - bm.x;
            float side = alongZ ? (lf.x >= (bm.x + bm.y) * .5f ? 1f : -1f) : (lf.z >= (bm.z + bm.w) * .5f ? 1f : -1f);
            braceOff = Flat(bell.transform.TransformDirection(alongZ ? new Vector3(side, 0f, 0f) : new Vector3(0f, 0f, side))).normalized;
            braceBeam = beam;
            braceSince = T;
            braceHung = false;
            Braces++;
            world.Line("way_bell")?.S("bot", name).I("sec", section).I("beam", beam).F("to_ring", u > 1f ? (float)period - u : -u, "0.##").F("sta", stamina, "0.##").V("pos", feet).End();
            if (leap != null) Cancel("bell");
            Intent = "종 울림: 들보에 매달리기";
            input.grab = true;
            input.aim = -braceOff;
            input.move = braceOff;
            return true;
        }
    }
}
