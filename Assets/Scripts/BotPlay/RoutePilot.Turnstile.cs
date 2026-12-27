using ChessFight.RagdollLab;
using UnityEngine;
using B = ChessFight.PawnRush.PortraitGalleryBuilder;
using Stile = ChessFight.BotPlay.RouteCourse.Turnstile;

namespace ChessFight.BotPlay
{
    // Through the portrait gallery's revolving door (RouteCourse.Turnstile.cs): the three nearest go into the quarter that is open to
    // the gallery, each at a place of its own along the wing ahead, take hold of it and walk it round till they see the passage, let
    // go and out. While the servant pushes it back they hold on to it if there are as many of them as he counts for, else they wait.
    public sealed partial class RoutePilot
    {
        const double StileFor = 45.0, StileOff = 10.0;
        const float StileBeside = 24f;                // degrees behind the wing that one stands to push it
        static readonly float[] stileAt = { 1.4f, 2f, .85f };   // m from the hub
        double stileHold = -1;
        int stileSlot = -1;

        void LeaveStile(double off = 0.0)
        {
            if (device != Device.Turnstile) return;
            stileHold = -1;
            stileSlot = -1;
            Release(Device.Turnstile, off);
        }

        void TellStile(string what, double T) =>
            world.Line("route_stile")?.S("bot", name).S("what", what).F("s", (float)(T - deviceFrom), "0.#").V("pos", hips - course.Origin).End();

        // True: nothing else steers now.
        bool OnTurnstile(ref PawnInput input, RagdollPawn pawn, double T)
        {
            var s = course.Portrait;
            if (s == null) return false;
            var p = hips - course.Origin;
            bool low = p.y - course.Book.Stand > -.6f && p.y - course.Book.Stand < 1.3f, inside = low && Stile.Inside(p), before = low && Stile.Before(p);
            if (device != Device.Turnstile && !inside && !before) return false;
            if (!Engage(Device.Turnstile, T, "빙글 도는 문")) return false;
            loose = false;
            if (!inside && !before || T - deviceFrom > StileFor)
            {
                TellStile(Stile.Behind(p) ? "through" : before || inside ? "long" : "off", T);
                LeaveStile(before || inside ? StileOff : 0.0);
                return false;
            }
            if (!ground) return true;
            float at = Stile.At(p);
            if (inside) Round(ref input, s, pawn, p, at, T);
            else ToStile(ref input, s, pawn, p, T);
            return true;
        }

        // On the gallery's side: in, if it is one of the next three and there is the time for the turn; else it stands by.
        void ToStile(ref PawnInput input, Stile s, RagdollPawn pawn, Vector3 p, double T)
        {
            int q = s.Quarter(Stile.In), others = s.Others(q, pawn, course.Origin), rank = 0;
            var mouth = new Vector3(B.HallX + .2f, p.y, (B.DoorOpenZ0 + B.PassZ0) * .5f);
            float mine = Flat(mouth - p).magnitude;
            foreach (var o in RagdollPawn.All)
            {
                if (o == null || o == pawn || o.Hips == null || o.State != PawnState.Active) continue;
                var r = o.Hips.position - course.Origin;
                if (Mathf.Abs(r.y - p.y) < 1f && Stile.Before(r) && Flat(mouth - r).magnitude < mine) rank++;
            }
            // (how far the quarter's middle is off the way in: past 34 degrees a wing is before it)
            float off = Mathf.Abs(Mathf.DeltaAngle(s.Middle(q), Stile.In)), quiet = Stile.Quiet(T);
            bool goes = others + rank < Stile.Room && off < 34f && (quiet > (others > 0 ? .8f : 1.6f));
            if (!goes)
            {
                Waiting = true;
                loose = rank >= Stile.Room;
                Intent = "문 차례 기다리기";
                int k = Mathf.Max(0, rank);
                StandBy(ref input, course.Origin + new Vector3(mouth.x - .95f - .85f * (k / 3), p.y, mouth.z + (k % 3 - 1) * .95f), Vector3.right, 2.5f);
                return;
            }
            Waiting = false;
            var to = Stile.Polar(s.Middle(q), 1.7f, p.y);
            // (in by the middle of the opening, clear of its posts)
            if (Mathf.Abs(p.z - mouth.z) > 1f && p.x < mouth.x - .2f) to = mouth;
            Move(ref input, Flat(to - p).normalized * WayMap.SprintTop, true);
        }

        // In a quarter: the wing ahead, by the hands, till the passage is open to it; then out.
        void Round(ref PawnInput input, Stile s, RagdollPawn pawn, Vector3 p, float at, double T)
        {
            int q = s.Quarter(at);
            float r = Stile.Off(p), past = s.Past(Stile.Out), here = s.Past(at);
            bool holds = s.HeldBy(pawn), open = s.Quarter(Stile.Out) == q && past > 15f && past < 78f;
            Waiting = false;
            if (open || p.z > B.PassZ0 - .5f && p.x > B.PassX0 + .3f)
            {
                Intent = "회전문 나가기";
                var gate = new Vector3(Mathf.Clamp(p.x, B.PassX0 + .55f, B.PassX1 - .55f), p.y, B.PassZ0 + 1.2f);
                Move(ref input, Flat(gate - p).normalized * WayMap.SprintTop, true);
                return;
            }
            if (stileSlot < 0) stileSlot = Mathf.Min(s.Others(q, pawn, course.Origin), Stile.Room - 1);
            bool served = Stile.Pushed(T);
            if (served && s.Others(q, pawn, course.Origin) + 1 < Stile.Room)
            {
                // (he is stronger than they are: hands off, in the middle of the quarter, round with it till he is done)
                Waiting = true;
                Intent = "회전문 기다리기";
                stileHold = -1;
                var mid = Stile.Polar(s.Middle(q), 1.4f, p.y);
                if (Flat(mid - p).magnitude > .3f) Move(ref input, Vector3.ClampMagnitude(Flat(mid - p) * 5f, 3f), true);
                return;
            }
            float wing = s.Wing(q), want = stileAt[stileSlot];
            var toWing = Flat(Stile.Polar(wing, want, p.y) - p);
            var tangent = new Vector3(Mathf.Cos(at * Mathf.Deg2Rad), 0f, -Mathf.Sin(at * Mathf.Deg2Rad));
            if (holds)
            {
                Intent = "회전문 밀기";
                if (stileHold < 0) { stileHold = T; TellStile("push", T); }
                input.grab = true;
                var inward = Flat(Stile.C - p).normalized;
                input.move = Vector3.ClampMagnitude(tangent + inward * Mathf.Clamp((r - want) * .9f, -.4f, .4f), 1f);
                input.aim = toWing.sqrMagnitude > 1e-4f ? toWing.normalized : tangent;
                return;
            }
            stileHold = -1;
            Intent = "회전문 잡기";
            var spot = Stile.Polar(wing - StileBeside, want, p.y);
            float d = Flat(spot - p).magnitude;
            // (hands out as soon as the wing is within reach, faced)
            if (d > .35f && here < 62f) Move(ref input, Flat(spot - p) / d * Mathf.Clamp(d * 6f, 1.5f, 3.4f), true);
            else input.move = toWing.sqrMagnitude > 1e-4f ? toWing.normalized * .8f : tangent * .8f;
            if (d < .8f) input.aim = toWing.sqrMagnitude > 1e-4f ? toWing.normalized : tangent;
            input.grab = d < .7f || here > 58f;
        }
    }
}
