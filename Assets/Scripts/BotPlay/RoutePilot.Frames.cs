using ChessFight.RagdollLab;
using UnityEngine;
using B = ChessFight.PawnRush.PortraitGalleryBuilder;
using Clock = ChessFight.PawnRush.PortraitGalleryTimes;
using Carried = ChessFight.BotPlay.RouteCourse.Frames;

namespace ChessFight.BotPlay
{
    // Through the portrait gallery's workshop (RouteCourse.Frames.cs): from gap to gap of the crates, into a lane when no frame is
    // about to pass there, along it at a sprint, and through whatever frame it cannot be ahead of: with the frames by a jump and a
    // dive, for a body on its belly is through the hole at once; against them by a jump at the last moment, for they pass quickly.
    public sealed partial class RoutePilot
    {
        const double FramesFor = 75.0, FramesOff = 8.0;
        const float FrameBody = .62f;                 // m along the lane between a frame's plane and a body that does not touch it or its workers
        const float FrameUp = .4f, FrameDown = .17f;  // s from the jump to the dive, from the dive to the frame's plane
        const float FrameHop = .12f;                  // s from a jump at the last moment to the plane
        const float FrameRoom = .62f;                 // s it takes from the sill to where the hole is
        int frameGate = -1, frameSeat;
        double frameJump = -1;
        bool frameDives;
        float frameWay = 1f;

        void LeaveFrames(double off = 0.0)
        {
            if (device != Device.Frames) return;
            frameGate = -1;
            frameJump = -1;
            Release(Device.Frames, off);
        }

        void TellFrames(string what, int k, double T) =>
            world.Line("route_frame")?.S("bot", name).S("what", what).I("k", k).F("s", (float)(T - deviceFrom), "0.#").V("pos", hips - course.Origin).End();

        // True: nothing else steers now.
        bool OnFrames(ref PawnInput input, RagdollPawn pawn, double T, ref bool dived, ref bool jumped)
        {
            if (course.Lanes == null) return false;
            var p = hips - course.Origin;
            bool there = p.y - course.Book.Stand < 1.4f && p.z > B.HallZ0 + .4f && p.z < B.RowZ1[Carried.Gates - 1] + .1f && Mathf.Abs(p.x) < B.HallX + .8f;
            if (device != Device.Frames && !there) return false;
            if (!Engage(Device.Frames, T, "액자 사이로 달리기")) return false;
            loose = false;
            if (!there || T - deviceFrom > FramesFor)
            {
                TellFrames(there ? "long" : "past", Carried.Gate(p), T);
                LeaveFrames(there ? FramesOff : 0.0);
                return false;
            }
            int lane = Carried.Lane(p), gate = Carried.Gate(p);
            if (gate != frameGate) { frameGate = gate; TellFrames("gate", gate, T); }
            if (!ground) { FrameFlies(ref input, lane, p, T, ref dived); return true; }
            if (frameJump >= 0 && T - frameJump < .1) { FrameFlies(ref input, lane, p, T, ref dived); return true; }
            frameJump = -1;
            if (lane < 0) BeforeFrames(ref input, gate, p, T);
            else AmongFrames(ref input, lane, p, T, ref jumped);
            return true;
        }

        // On its way to a gap, and in it: up to the lane's edge, and in when there is the time to be in the middle before a frame is.
        void BeforeFrames(ref PawnInput input, int gate, Vector3 p, double T)
        {
            if (gate >= Carried.Gates) { Move(ref input, new Vector3(0f, 0f, WayMap.SprintTop), true); return; }
            float x0 = B.GapX0[gate] + .5f, x1 = B.GapX1[gate] - .5f, z0 = B.RowZ0[gate], sill = B.RowZ1[gate] - Carried.Sill;
            float way = gate < Carried.Lanes ? Mathf.Sign(Carried.GateX(gate + 1) - Carried.GateX(gate)) : 0f;
            // its place at the edge: abreast, the first in the corner nearest to where they go on
            int ahead = 0;
            foreach (var o in RagdollPawn.All)
            {
                if (o == null || o == me || o.Hips == null) continue;
                var q = o.Hips.position - course.Origin;
                if (q.y > p.y + 1f || q.z < z0 - 1.5f || q.z > sill + .3f || q.x < x0 - .6f || q.x > x1 + .6f) continue;
                if (q.z > p.z + .02f) ahead++;
            }
            float place = way == 0f ? Mathf.Clamp(p.x, x0, x1) : (way > 0f ? x1 : x0) - way * .95f * (ahead % 4);
            if (p.z < z0 - .3f)
            {
                // (round the corner of the crates, not into them)
                float inX = Mathf.Clamp(p.x, x0, x1);
                var to = Mathf.Abs(p.x - inX) > .02f && p.z > z0 - .75f ? new Vector3(inX, 0f, p.z) : new Vector3(Mathf.Lerp(inX, place, .5f), 0f, z0 + .4f);
                Move(ref input, Flat(to - p).normalized * WayMap.SprintTop, true);
                return;
            }
            if (gate == Carried.Gates - 1) { Move(ref input, new Vector3((Mathf.Clamp(p.x, x0, x1) - p.x) * 3f, 0f, WayMap.SprintTop), true); return; }
            float left = sill - p.z, reach = left / WayMap.SprintTop;
            if (left < 1.6f && FrameLets(gate, p.x, way, T + reach) || left >= 1.6f)
            {
                Waiting = false;
                Move(ref input, new Vector3(Mathf.Clamp((place - p.x) * 2.5f, -2f, 2f), 0f, 3f), true);
                return;
            }
            Waiting = true;
            Intent = "액자 지나가길 기다리기";
            StandBy(ref input, course.Origin + new Vector3(place, p.y, sill - .05f - .8f * (ahead / 4)), Vector3.forward, WayMap.SprintTop, .3f);
        }

        // Into the lane there at that time: none about to pass, and none ahead so near that there is no run-up to it any more.
        bool FrameLets(int lane, float x, float way, double t)
        {
            Carried.Near(lane, x, way, t, out float ahead, out float behind);
            // (one from behind comes on while it gets past the workers; one just gone by is a little further on by then)
            if (behind < FrameBody + Clock.FrameSpeed * (way > 0f ? .3f : -.12f)) return false;
            return ahead > (2.5f - Clock.FrameSpeed * way) * FrameRoom + FrameRun(way) + .15f;
        }

        // m from the plane at which it jumps: with the frames the jump and the dive, against them the jump alone.
        static float FrameRun(float way) => way > 0f
            ? (WayMap.SprintTop - Clock.FrameSpeed) * FrameUp + (WayMap.SprintTop + HopBoost - Clock.FrameSpeed) * FrameDown
            : (WayMap.SprintTop + Clock.FrameSpeed) * FrameHop;

        // In a lane: straight for the next gap if it is there before a frame is, else along the middle, and through that frame.
        void AmongFrames(ref PawnInput input, int lane, Vector3 p, double T, ref bool jumped)
        {
            Waiting = false;
            float x0 = B.GapX0[lane + 1] + .5f, x1 = B.GapX1[lane + 1] - .5f, end = Clock.LaneZ1[lane] + .25f, mid = Carried.LaneMid(lane);
            float gx = Mathf.Clamp(p.x, x0, x1);
            var out_ = new Vector3(gx - p.x, 0f, end - p.z);
            float way = Mathf.Abs(gx - p.x) > .05f ? Mathf.Sign(gx - p.x) : 0f, takes = out_.magnitude / 3.4f;
            // would one be where it is on that line, at any moment of it?
            bool free = true;
            for (float s = 0f; s <= takes && free; s += .1f)
            {
                float x = p.x + out_.x * Mathf.Min(1f, s / takes);
                Carried.Near(lane, x, 1f, T + s, out float east, out float west);
                free = Mathf.Min(east, west) > FrameBody - (s < .15f ? .2f : 0f);
            }
            if (free) { Move(ref input, out_.normalized * WayMap.SprintTop, true); return; }
            // (already before its gap: the one in its way comes from the west)
            if (way == 0f) way = -1f;
            frameWay = way;
            Carried.Near(lane, p.x, way, T, out float ahead, out float behind);
            float side = Mathf.Clamp(p.z - mid, -.8f, .8f) + mid - p.z, off = Mathf.Abs(p.z - mid);
            // one right behind it that comes on, or it is up against one: away from it first
            float need = FrameRun(way), closing = Vector3.Dot(OwnVel, Vector3.right * way) - Clock.FrameSpeed * way;
            if (ahead < need - .55f && way > 0f && behind > 2.2f) { Move(ref input, new Vector3(-WayMap.RunTop, 0f, side * 2f), false); return; }
            float lateral = Mathf.Clamp(side * 3.2f, -2.6f, 2.6f);
            Move(ref input, new Vector3(way * Mathf.Sqrt(Mathf.Max(1f, WayMap.SprintTop * WayMap.SprintTop - lateral * lateral)), 0f, lateral), true);
            if (off > Carried.Hole + .25f || Vector3.Dot(Flat(me.Facing), Vector3.right * way) < .7f) return;
            float at = way > 0f ? closing * FrameUp + (Mathf.Min(HopFast, Vector3.Dot(OwnVel, Vector3.right) + HopBoost) - Clock.FrameSpeed) * FrameDown : closing * FrameHop;
            if (ahead > Mathf.Max(.3f, at) || ahead < .12f) return;
            frameDives = way > 0f && ahead > .9f && !exhausted;
            input.jump = jumped = true;
            frameJump = T;
            Leaps++;
            TellFrames(frameDives ? "dive" : "hop", lane, T);
        }

        // In the air: on the way it went off, and with the frames down on its belly in time for the hole.
        void FrameFlies(ref PawnInput input, int lane, Vector3 p, double T, ref bool dived)
        {
            if (frameJump < 0 || lane < 0) { Move(ref input, Flat(vel), false); return; }
            var along = Vector3.right * frameWay;
            Move(ref input, along * WayMap.SprintTop, true);
            if (!frameDives || T - frameJump < .22) return;
            Carried.Near(lane, p.x, frameWay, T, out float ahead, out _);
            float fast = Mathf.Min(HopFast, Mathf.Max(0f, vel.x * frameWay) + HopBoost) - Clock.FrameSpeed * frameWay;
            if (ahead > fast * FrameDown && T - frameJump < .5) return;
            input.move = input.aim = along;
            input.shove = true;
            input.sprint = false;
            dived = true;
            frameDives = false;
        }
    }
}
