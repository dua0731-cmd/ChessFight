using System;
using ChessFight.RagdollLab;
using UnityEngine;
using B = ChessFight.PawnRush.PortraitGalleryBuilder;
using Watch = ChessFight.BotPlay.RouteCourse.Keepers;

namespace ChessFight.BotPlay
{
    // Up the portrait gallery's servants' stair past the keepers' eyes (RouteCourse.Keepers.cs): at a sprint, dead still for as long
    // as an eye is lit on it, not into the light of the next one; up the ladder in the lane that is free the soonest, close under
    // whoever is before it, hanging still in the last one's light, and clear of the lip on top for the next.
    public sealed partial class RoutePilot
    {
        const double KeepersFor = 90.0, KeepersOff = 8.0;
        const float FreezeIn = .1f;                   // s before an eye is lit that it lets go of its keys: a body runs on for as long
        const float OverLip = .46f, OverFor = .65f;   // m under the ladder's top from which it goes over by itself; s till it is out of the light then
        static readonly Func<int, int, Vector3> WatchWait = Watch.Wait;
        bool watchStill;

        void LeaveKeepers(double off = 0.0)
        {
            if (device != Device.Keepers) return;
            rungLane = -1;
            faceHeld = false;
            Release(Device.Keepers, off);
        }

        void TellWatch(string what, double T) =>
            world.Line("route_eye")?.S("bot", name).S("what", what).I("lane", rungLane).F("s", (float)(T - deviceFrom), "0.#").F("sta", breath, "0.##").V("pos", hips - course.Origin).End();

        // True: nothing else steers now.
        bool OnKeepers(ref PawnInput input, RagdollPawn pawn, double T, ref bool jumped)
        {
            if (course.Watched == null) return false;
            var p = hips - course.Origin;
            float feet = p.y - course.Book.Stand;
            bool there = Watch.On(p, feet);
            if (device != Device.Keepers)
            {
                if (!there || feet > B.BridgeY - .4f && p.z > B.LadderZ + 1f || !Engage(Device.Keepers, T, "눈을 피해 올라가기")) return false;
                rungLane = -1;
                rungAsk = 0;
                watchStill = false;
                faceHeld = false;
                faceFrom = -1;
            }
            Intent = "눈을 피해 올라가기";
            loose = false;
            var f = course.Watched.Rungs;
            if (pawn.Climbing || pawn.ToppingOut) { UpRungs(ref input, pawn, f, T); return true; }
            if (ground && feet > B.BridgeY - .4f)
            {
                // (off the lip: the next one comes over it there)
                if (faceHeld) { TellWatch("up", T); WallsDone++; faceHeld = false; }
                if (!there || p.z > B.LadderZ + 1.4f) { LeaveKeepers(); return false; }
                Move(ref input, new Vector3(0f, 0f, WayMap.SprintTop), true);
                return true;
            }
            if (faceHeld)
            {
                if (OffFace(ref input, f, T)) return true;
                TellWatch("off", T);
                faceHeld = false;
            }
            if (!there || T - deviceFrom > KeepersFor) { TellWatch(there ? "long" : "left", T); LeaveKeepers(there ? KeepersOff : 0.0); return false; }
            if (!ground) return true;
            if (p.z < B.StairZ1 - .9f && rungLane < 0) UpStair(ref input, p, T);
            else ToRungs(ref input, pawn, f, WatchWait, true, T, ref jumped);
            return true;
        }

        // Up the stair: still in the light, not into the next.
        void UpStair(ref PawnInput input, Vector3 p, double T)
        {
            int eye = Watch.Under(p.z), next = Watch.Next(p.z, out float way);
            bool lit = eye >= 0 && Watch.Dark(eye, T) < FreezeIn;
            if (lit || next >= 0 && way < .4f && (Watch.Lit(next, T) > way / WayMap.SprintTop || Watch.Dark(next, T) < way / WayMap.SprintTop + FreezeIn))
            {
                if (!watchStill && lit) { watchStill = true; TellWatch("still", T); }
                Intent = "눈앞에서 꼼짝 않기";
                Waiting = true;
                input.move = Vector3.zero;
                input.sprint = false;
                input.aim = Vector3.forward;
                return;
            }
            watchStill = false;
            float aside = Mathf.Clamp(p.x, B.PassX0 + .55f, B.PassX1 - .55f) - p.x;
            Move(ref input, new Vector3(aside * 4f, 0f, WayMap.SprintTop), true);
        }

        // On the ladder: up, but still in the last eye's light, and never so near under its lip that it would be over it in the light.
        void UpRungs(ref PawnInput input, RagdollPawn pawn, RouteCourse.Face f, double T)
        {
            if (!faceHeld) TellWatch("hold", T);
            float left = f.Top - hips.y, dark = Watch.Dark(Watch.Stairs, T);
            bool seen = left < Watch.Seen, late = dark + .2f < Mathf.Max(0f, left - OverLip) / 1.2f + OverFor;
            if (!pawn.ToppingOut && (seen && (dark < FreezeIn || late && left < OverLip + .12f)))
            {
                Intent = "눈앞에서 꼼짝 않기";
                HangOn(ref input, f, T);
                return;
            }
            // (a jump up it goes a metre in .3 s, and nobody stops halfway)
            if (seen && dark < .4f || late && left < OverLip + 1.1f) faceLunge = Math.Max(faceLunge, T + .1);
            Behind(ref input, pawn, f, T);
        }
    }
}
