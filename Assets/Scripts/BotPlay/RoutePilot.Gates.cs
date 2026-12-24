using ChessFight.RagdollLab;
using UnityEngine;

namespace ChessFight.BotPlay
{
    // At a heavy gate on the way (RouteCourse.Gates.cs), as the way planner opens one (WayPilot.Hands): the first ones take a
    // leaf and walk it open, the button held, till two can go through side by side; the others wait a step behind them and go
    // through the middle as soon as a body fits.
    public sealed partial class RoutePilot
    {
        const int Pushers = 4;
        WayMap.Hand gate;
        bool gatePushed;
        double gateSince, gateNext;
        public int Doors;

        // True: nothing else steers now.
        bool Door(ref PawnInput input, RagdollPawn pawn, double T)
        {
            if (clip != null && (leaping || hanging || turning)) return false;
            var feet = hips - Vector3.up * course.Book.Stand;
            if (gate == null)
            {
                if (T < gateNext || !ground) return false;
                gateNext = T + .1;
                gate = course.GateBy(feet);
                if (gate == null) return false;
                gateSince = T;
                gatePushed = false;
                // (its piece is over here, and no fault of the piece's)
                Drop("gate");
            }
            var x = gate;
            if (x.Gate == null || T - gateSince > 40.0) { LeaveGate(T, 6.0); return false; }
            Lost = false;
            idleSince = -1;
            var through = Flat(x.Frame * Vector3.forward).normalized;
            var q = Quaternion.Inverse(x.Frame) * (feet - x.Origin);
            bool wide = RouteCourse.GateWide(x), open = wide || x.Gate.Swing >= x.Open, holds = WayPilot.HoldsOn(pawn, x);
            if (holds && !wide)
            {
                if (!gatePushed)
                {
                    gatePushed = true;
                    Doors++;
                    world.Line("route_door")?.S("bot", name).F("swing", x.Gate.Swing, "0.#").I("pushers", x.Gate.Pushers).V("pos", hips - course.Origin).End();
                }
                Intent = "성문 밀기";
                input.grab = true;
                input.move = through * .8f;
                input.aim = through;
                return true;
            }
            if (open)
            {
                if (holds) { input.move = through * .3f; input.aim = through; return true; }   // (the button up: the hands open)
                if (q.z > RouteCourse.GateDeep(x) || wide && q.z > .6f || q.z < -3.5f) { LeaveGate(T, .1); return false; }
                Intent = "성문 지나가기";
                // to the middle first, where the leaves leave room, then straight on
                var to = Mathf.Abs(q.x) > .4f ? new Vector3(Mathf.Clamp(q.x, -.25f, .25f), 0f, Mathf.Max(q.z, -.7f) + .35f) : new Vector3(Mathf.Clamp(q.x, -.25f, .25f), 0f, q.z + 1.2f);
                Move(ref input, Apart(Flat(x.Frame * (to - new Vector3(q.x, 0f, q.z))).normalized * 2.5f), false);
                return true;
            }
            if (!ground) return true;
            Intent = "성문 밀기";
            if (x.Gate.Pushers >= Pushers)
            {
                // (enough of them: out of their way)
                Waiting = true;
                if (q.z > -1.8f) GoTo(ref input, x.Origin + x.Frame * new Vector3(q.x, q.y, -2.1f), 1.6f);
                input.aim = through;
                return true;
            }
            // to the leaf, in front of the ring nearer to it
            float side = Mathf.Abs(q.x) > .15f ? Mathf.Sign(q.x) : (seed & 1) == 0 ? 1f : -1f;
            var spot = x.Origin + x.Frame * new Vector3(side * Mathf.Clamp(Mathf.Abs(q.x), .5f, Mathf.Min(1.6f, x.Half - .5f)), q.y, -.75f);
            float d = Flat(spot - feet).magnitude;
            if (d > .3f)
            {
                GoTo(ref input, spot + Vector3.up * course.Book.Stand, d > 2f ? 3.4f : WayMap.RunTop);
                input.grab = d < .7f;
                if (d < 1.2f) input.aim = through;
                return true;
            }
            input.grab = true;
            input.move = through * .6f;
            input.aim = through;
            return true;
        }

        void LeaveGate(double T, double again)
        {
            gate = null;
            gateNext = T + again;
            nextThink = 0;
        }
    }
}
