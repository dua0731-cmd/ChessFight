using System;
using ChessFight.RagdollLab;
using UnityEngine;
using Face = ChessFight.BotPlay.RouteCourse.Face;

namespace ChessFight.BotPlay
{
    // Up a wall at another time or beside whoever is at the place its piece goes up by (RouteCourse.Faces.cs): into line at the lane
    // of it where it is its turn the soonest, close up the wall behind whoever is before it, and on by the pieces from the top.
    public sealed partial class RoutePilot
    {
        const double FaceFor = 40.0, FaceOff = 3.0, FaceAsk = .3, FaceSoon = 1.2;   // (s its piece's own time is off, from which it need not wait for it)
        const float FaceFar = 7f, FaceTurn = 1.4f;    // m from a lane from which it goes to it; s each one before it there takes
        const int FaceTries = 2;
        Face face;
        int faceTries;
        double faceAsk, faceSeen, faceLunge, faceHop, faceFrom = -1, faceOver, faceLook;
        bool faceHeld, faceOpen, faceWaits;
        Func<int, int, Vector3> faceWait;

        void LeaveFace(double off = 0.0)
        {
            if (device != Device.Face) return;
            face = null;
            rungLane = -1;
            faceHeld = false;
            Release(Device.Face, off);
        }

        void TellFace(string what, double T) =>
            world.Line("route_side")?.S("bot", name).S("what", what).F("lane", rungLane >= 0 ? face.Lanes[rungLane] : 0f, "0.#").F("s", (float)(T - deviceFrom), "0.#").F("sta", breath, "0.##").V("pos", hips - course.Origin).End();

        // The wall of act i of its piece is somebody else's for now, or its own time there is a good while off, and the wall stands
        // still: into line at the lane of it where it is its turn the soonest. True: it goes there.
        bool Sidewards(int i, double T)
        {
            if (T < faceAsk || Engaged || !ground || !RouteCourse.Room()) return false;
            faceAsk = T + FaceAsk;
            var f = course.FaceOf(clip, i, t0);
            if (f == null || Mathf.Abs(hips.y - f.Foot) > .5f) return false;
            var me = Me?.Pawn;
            int best = -1;
            float least = float.MaxValue;
            var not = RouteCourse.Explain ? "" : null;
            for (int k = 0; k < f.Lanes.Length; k++)
            {
                var at = f.At(k, 0f);
                float d = Flat(at - hips).magnitude, cost = d / 2.6f + FaceTurn * world.Walls.Line(at, this, T) + (WallTurns.Free(at, me) ? 0f : .6f);
                if (cost >= least) continue;
                var why = d > FaceFar ? "far" : !course.Walk(hips, f.At(k, .5f)) ? "no way: " + course.NoWay : !course.Free(f, k, T + cost + .3) ? "struck" : "";
                if (not != null) not += (k > 0 ? ", " : "") + (why.Length > 0 ? why : $"{cost:0.0} s");
                if (why.Length > 0) continue;
                least = cost;
                best = k;
            }
            if (not != null) world.Line("route_beside")?.S("bot", name).I("piece", clip.Index).S("lanes", not).I("best", best).V("pos", hips - course.Origin).End();
            if (best < 0 || !Engage(Device.Face, T, "벽 오르기")) return false;
            face = f;
            rungLane = best;
            rungAsk = T + .5;
            faceTries = 0;
            faceHeld = false;
            faceFrom = -1;
            faceLook = 0;
            faceWaits = false;
            TellFace("take", T);
            return true;
        }

        // True: nothing else steers now.
        bool OnFace(ref PawnInput input, RagdollPawn pawn, double T, ref bool jumped)
        {
            if (device != Device.Face) return false;
            var f = face;
            Intent = "벽 오르기";
            loose = false;
            if (pawn.Climbing || pawn.ToppingOut) { Behind(ref input, pawn, f, T); return true; }
            if (ground && f.Top - hips.y < .5f)
            {
                if (faceHeld) { TellFace("up", T); WallsDone++; faceHeld = false; faceOver = T; }
                // (off the lip: the next one comes over it there)
                if (T - faceOver < .45 && Vector3.Dot(hips - f.Hold, f.Into) < 1.5f && course.Broad(hips + f.Into * .8f)) { Move(ref input, f.Into * WayMap.SprintTop, true); return true; }
                LeaveFace();
                return false;
            }
            if (faceHeld)
            {
                if (OffFace(ref input, f, T)) return true;
                if (++faceTries >= FaceTries || hips.y < f.Foot - 1f || !ground) { TellFace("off", T); LeaveFace(FaceOff); return false; }
            }
            var q = Flat((rungLane >= 0 ? f.At(rungLane, 0f) : f.Hold) - hips);
            if (T - deviceFrom > FaceFor || Mathf.Abs(hips.y - f.Foot) > .9f || q.magnitude > FaceFar + 2f) { TellFace("off", T); LeaveFace(FaceOff); return false; }
            if (!ground) return true;
            if (faceWaits && Dodge(ref input, about, T)) return true;
            // (nothing that comes along it meanwhile)
            if (rungLane >= 0 && (T >= faceLook || T < faceLook - 1.0) && q.magnitude < 2f) { faceLook = T + .2; faceOpen = course.Free(f, rungLane, T + q.magnitude / 2.8 + .3); }
            ToRungs(ref input, pawn, f, faceWait ??= FaceWait, q.magnitude >= 2f || faceOpen, T, ref jumped);
            faceWaits = Waiting;
            return true;
        }

        // Where one stands who is not next at a lane, in the course's own frame: where it is, if whoever takes hold there does not
        // reach it and it is nobody else's place, or else the nearest place that is so. (In rows at a metre and a half they changed
        // places with every one who went up, past the hold and into the hands that closed on it, 12-25.)
        const float FaceClear = 1.65f;                // m from every hold of the wall
        static readonly float[] faceRings = { 1.75f, 2.6f, 3.5f };
        double faceMoves;
        Vector3 faceStand;

        Vector3 FaceWait(int lane, int before)
        {
            var hold = face.At(lane, 0f);
            bool had = now < faceMoves + 2.0 && Flat(faceStand - hold).magnitude < 5f;
            if (had && now < faceMoves || !RouteCourse.Room()) return (had ? faceStand : StopsAt) - course.Origin;
            faceMoves = now + .3;
            var at = StopsAt;
            at.y = hips.y;
            float best = Against(at, hold) - .25f;
            var to = at;
            if (had && Flat(faceStand - at).magnitude > .3f) Try(faceStand, .25f);
            for (int ring = 0; ring < faceRings.Length && best > .4f; ring++)
                for (int k = 0; k < 6; k++)
                {
                    var q = hold - Quaternion.AngleAxis(-75f + 30f * k, Vector3.up) * face.Into * faceRings[ring];
                    q.y = hips.y;
                    Try(q, 0f);
                }
            faceStand = best < 90f ? to : at;
            return faceStand - course.Origin;

            void Try(Vector3 q, float less)
            {
                float cost = Flat(q - hips).magnitude * .5f - less;
                if (cost >= best) return;
                // (not past the hold)
                var way = Flat(q - hips);
                float s = Mathf.Clamp01(Vector3.Dot(Flat(hold - hips), way) / Mathf.Max(.01f, way.sqrMagnitude));
                if (s > .02f && Flat(hips + way * s - hold).magnitude < WallTurns.Room + .1f) cost += 3f;
                if (cost >= best || (cost += Against(q, hold)) >= best || !course.Walk(hips, q)) return;
                best = cost;
                to = q;
            }
        }

        // What speaks against standing at a place before the wall (99: one cannot).
        float Against(Vector3 q, Vector3 hold)
        {
            float cost = Mathf.Max(0f, Flat(q - hold).magnitude - 2.4f) * .3f;
            for (int k = 0; k < face.Lanes.Length; k++) if (Flat(q - face.At(k, 0f)).magnitude < FaceClear) cost += 4f;
            foreach (var o in RagdollPawn.All)
                if (o != null && o != me && o.Hips != null && Mathf.Abs(o.Hips.position.y - q.y) < 1.2f && Flat(o.Hips.position - q).magnitude < .8f) { cost += 1.5f; break; }
            if (!course.Broad(q)) { if (!course.Foothold(q)) return 99f; cost += .6f; }
            var by = stood ?? about;
            return by != null && course.ClearSpot(by, q, now, 1.2f) < 1.2f ? cost + 3f : cost;
        }

        // On it by the hands: up, with a jump whenever there is the breath for one. False: it does not hang on it.
        bool UpFace(ref PawnInput input, RagdollPawn pawn, Face f, double T)
        {
            if (!pawn.Climbing && !pawn.ToppingOut) return false;
            float left = f.Top - hips.y;
            if (!faceHeld) { faceHeld = true; faceLunge = T + .45; Walls++; }
            faceSeen = T;
            input.grab = true;
            input.aim = f.Into;
            input.move = pawn.ToppingOut ? f.Into * .3f : f.Into;
            if (!pawn.ToppingOut && left > 1.2f && T >= faceLunge && pawn.Stamina * FullBreath - left / 1.2f > 1.2f)
            {
                input.jump = true;
                faceLunge = T + .75 + .2 * rng.NextDouble();
            }
            return true;
        }

        // Off it: over its edge, or down again. False: that is over.
        bool OffFace(ref PawnInput input, Face f, double T)
        {
            input.grab = T - faceSeen < .12;
            input.move = f.Into * .5f;
            input.aim = f.Into;
            if (!ground && T - faceSeen < 1.6) return true;
            faceHeld = false;
            faceFrom = -1;
            return false;
        }

        // From before it to where the hands take it (`along` it, `aside` of it still), and hold of it. False: it does not get hold.
        bool OnToFace(ref PawnInput input, RagdollPawn pawn, Face f, Vector3 at, float along, float aside, double T, ref bool jumped)
        {
            if (aside > .2f || along > .5f)
            {
                faceFrom = -1;
                Move(ref input, Vector3.ClampMagnitude(Flat(at - f.Into * (aside > .5f ? .45f : 0f) - hips) * 3.5f, WayMap.RunTop), false);
                if (along < 1f && aside < .5f) input.aim = f.Into;
                return true;
            }
            // (turned to it first: from beside, the hands close on whatever is there)
            if (faceFrom < 0) { faceFrom = T; faceHop = T + .55; }
            bool faces = Vector3.Dot(Flat(pawn.Facing).normalized, f.Into) > .75f;
            input.move = f.Into;
            input.aim = f.Into;
            input.grab = faces && T - faceFrom > .08;
            if (faces && T >= faceHop) { input.jump = jumped = true; faceHop = T + 1.0; }
            return T - faceFrom < 3.0;
        }
    }
}
