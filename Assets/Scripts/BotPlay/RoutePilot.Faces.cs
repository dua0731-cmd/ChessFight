using System;
using ChessFight.RagdollLab;
using UnityEngine;
using Face = ChessFight.BotPlay.RouteCourse.Face;

namespace ChessFight.BotPlay
{
    // Up a wide wall beside whoever is at the place its piece goes up by (RouteCourse.Faces.cs): to the nearest lane of it that is
    // nobody's, hands on it there when nobody is in their reach, up by climbing and jumping, and on by the pieces from the top.
    public sealed partial class RoutePilot
    {
        const float FaceBack = 1.25f;                 // m from the wall that it gets its breath back at, out of the others' reach
        const double FaceFor = 24.0, FaceOff = 3.0, FaceAsk = .4, FaceSoon = 1.2;   // (s its piece's own time is off, from which it need not wait for it)
        const int FaceTries = 2;
        Face face;
        int faceLane, faceTries;
        double faceAsk, faceSeen, faceLunge, faceHop, faceFrom = -1;
        bool faceHeld;

        void LeaveFace(double off = 0.0)
        {
            if (device != Device.Face) return;
            face = null;
            Release(Device.Face, off);
        }

        void TellFace(string what, double T) =>
            world.Line("route_side")?.S("bot", name).S("what", what).F("lane", face.Lanes[faceLane], "0.#").F("s", (float)(T - deviceFrom), "0.#").F("sta", breath, "0.##").V("pos", hips - course.Origin).End();

        // The wall of act i of its piece is somebody else's for now, or its own time there is a good while off: the nearest other
        // place on it that is free. True: it goes there.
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
                float cost = Flat(at - hips).magnitude;
                if (cost >= least) continue;
                var why = cost > 7f ? "far" : world.Walls.Line(at, this, T) > 0 ? "line" : !WallTurns.Free(at, me) ? "somebody" : !course.Walk(hips, f.At(k, .5f)) ? "no way: " + course.NoWay : !course.Free(f, k, T + cost / 2.8 + .3) ? "struck" : "";
                if (not != null) not += (k > 0 ? ", " : "") + (why.Length > 0 ? why : "good");
                if (why.Length > 0) continue;
                least = cost;
                best = k;
            }
            if (not != null) world.Line("route_beside")?.S("bot", name).I("piece", clip.Index).S("lanes", not).I("best", best).V("pos", hips - course.Origin).End();
            if (best < 0 || !Engage(Device.Face, T, "옆자리로 벽 오르기")) return false;
            face = f;
            faceLane = best;
            faceTries = 0;
            faceHeld = false;
            faceFrom = -1;
            TellFace("take", T);
            return true;
        }

        // True: nothing else steers now.
        bool OnFace(ref PawnInput input, RagdollPawn pawn, double T, ref bool jumped)
        {
            if (device != Device.Face) return false;
            var f = face;
            Intent = "옆자리로 벽 오르기";
            float left = f.Top - hips.y;
            if (UpFace(ref input, pawn, f, T)) return true;
            if (ground && left < .5f)
            {
                TellFace("up", T);
                WallsDone++;
                LeaveFace();
                return false;
            }
            if (faceHeld)
            {
                if (OffFace(ref input, f, T)) return true;
                if (++faceTries >= FaceTries || hips.y < f.Foot - 1f || !ground) { TellFace("off", T); LeaveFace(FaceOff); return false; }
            }
            var at = f.At(faceLane, 0f);
            var q = Flat(at - hips);
            if (T - deviceFrom > FaceFor || Mathf.Abs(hips.y - f.Foot) > .9f || q.magnitude > 9f) { TellFace("off", T); LeaveFace(FaceOff); return false; }
            if (pawn.Stamina < f.Breath && T - deviceFrom < 6.0 + 7.0 * faceTries)
            {
                Waiting = true;
                Intent = "숨 고르기";
                var back = f.At(faceLane, FaceBack);
                StandBy(ref input, back, f.Into, 2.5f, .4f);
                return true;
            }
            float along = Vector3.Dot(q, f.Into), aside = (q - f.Into * along).magnitude;
            bool turn = world.Walls.Ask(this, at, f.Into, q.magnitude, T) == 0 && (q.magnitude > .8f || WallTurns.Free(at, pawn));
            if (!turn)
            {
                Waiting = true;
                faceFrom = -1;
                var back = f.At(faceLane, FaceBack);
                StandBy(ref input, back, f.Into, 2.5f, .4f);
                return true;
            }
            if (!OnToFace(ref input, pawn, f, at, along, aside, T, ref jumped)) { TellFace("off", T); LeaveFace(FaceOff); return false; }
            return true;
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
