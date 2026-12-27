using System;
using ChessFight.RagdollLab;
using UnityEngine;
using B = ChessFight.PawnRush.PortraitGalleryBuilder;
using Pictures = ChessFight.BotPlay.RouteCourse.PictureStore;

namespace ChessFight.BotPlay
{
    // Through the portrait gallery's picture store (RouteCourse.Store.cs): past the two racks that shut its passage by their open
    // side, and up the one at its end in the lane that is free the soonest while it is out.
    public sealed partial class RoutePilot
    {
        const double StoreFor = 70.0, StoreOff = 8.0;
        const float StoreIdle = 2.2f;                  // s till it is out from which one has time for the others
        static readonly Func<int, int, Vector3> StoreWait = Pictures.Wait;

        void LeaveStore(double off = 0.0)
        {
            if (device != Device.Store) return;
            rungLane = -1;
            faceHeld = false;
            Release(Device.Store, off);
        }

        void TellStore(string what, double T) =>
            world.Line("route_rack")?.S("bot", name).S("what", what).I("lane", rungLane).F("s", (float)(T - deviceFrom), "0.#").F("sta", breath, "0.##").V("pos", hips - course.Origin).End();

        // True: nothing else steers now.
        bool OnStore(ref PawnInput input, RagdollPawn pawn, double T, ref bool jumped)
        {
            var s = course.Store;
            if (s == null) return false;
            var p = hips - course.Origin;
            float feet = p.y - course.Book.Stand;
            bool there = Pictures.On(p, feet);
            if (device != Device.Store)
            {
                if (!there || feet > B.BeamY - .5f || !Engage(Device.Store, T, "그림 창고 지나가기")) return false;
                rungLane = -1;
                rungAsk = 0;
                faceHeld = false;
                faceFrom = -1;
            }
            Intent = "그림 창고 지나가기";
            loose = false;
            var f = s.Rungs;
            if (pawn.Climbing || pawn.ToppingOut)
            {
                if (!faceHeld) TellStore("hold", T);
                Behind(ref input, pawn, f, T);
                return true;
            }
            if (ground && feet > B.BeamY - .4f)
            {
                // (off the lip: the next one comes over it there)
                if (faceHeld) { TellStore("up", T); WallsDone++; faceHeld = false; }
                if (!there || p.z > B.StepZ + 1.2f) { LeaveStore(); return false; }
                Move(ref input, new Vector3(0f, 0f, WayMap.SprintTop), true);
                return true;
            }
            if (faceHeld)
            {
                if (OffFace(ref input, f, T)) return true;
                TellStore("off", T);
                faceHeld = false;
            }
            if (!there || T - deviceFrom > StoreFor) { TellStore(there ? "long" : "left", T); LeaveStore(there ? StoreOff : 0.0); return false; }
            if (!ground) return true;
            int gate = Pictures.Gate(p.z);
            if (gate < Pictures.Gates) { rungLane = -1; ToGate(ref input, s, gate, p, T); return true; }
            float open = s.Open(T, out float till);
            loose = till > StoreIdle;
            ToRungs(ref input, pawn, f, StoreWait, open > 0f || till < .5f, T, ref jumped);
            return true;
        }

        // To the next gate and by it, on the side that shuts last and opens first.
        void ToGate(ref PawnInput input, Pictures s, int gate, Vector3 p, double T)
        {
            float d = Pictures.GateAt(gate) - p.z, x = Mathf.Clamp(p.x, B.StoreX0 + .5f, B.StoreX1 - .4f), east = B.StoreX1 - .42f;
            float soon = Mathf.Max(0f, d) / 3.4f;
            // (from outside the passage: in by its opening first)
            if (p.x > B.StoreX1 - .3f) { Move(ref input, new Vector3(-WayMap.SprintTop, 0f, p.z < B.StoreZ0 + .7f ? 1f : 0f), true); return; }
            bool clear = s.Passes(gate, x, T, Mathf.Max(0f, soon - .12f), soon + .28f);
            if (!clear && s.Passes(gate, east, T, Mathf.Max(0f, soon - .12f), soon + .35f)) { x = east; clear = true; }
            if (!clear && d < Pictures.Before + .9f)
            {
                Waiting = true;
                Intent = "그림 걸이 기다리기";
                // (behind whoever stands there already)
                float back = Pictures.Before;
                foreach (var o in RagdollPawn.All)
                {
                    if (o == null || o == me || o.Hips == null) continue;
                    var q = o.Hips.position - course.Origin;
                    if (Mathf.Abs(q.y - p.y) < 1f && Mathf.Abs(q.x - p.x) < .6f && q.z > p.z + .1f && q.z < Pictures.GateAt(gate)) back = Mathf.Max(back, Pictures.GateAt(gate) - q.z + .75f);
                }
                StandBy(ref input, course.Origin + new Vector3(Mathf.Max(p.x, B.StoreX1 - 2.2f), p.y, Pictures.GateAt(gate) - back), Vector3.forward, 2.5f, .4f);
                return;
            }
            var to = new Vector3(x - p.x, 0f, Mathf.Max(.6f, d + .5f));
            // (beside the edge first, then by it)
            if (clear && d < Pictures.Before + .3f && x - p.x > .3f) to.z = Mathf.Min(to.z, .15f);
            Move(ref input, to.normalized * WayMap.SprintTop, true);
        }
    }
}
