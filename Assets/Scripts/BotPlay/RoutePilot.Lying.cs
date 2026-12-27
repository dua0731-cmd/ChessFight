using ChessFight.RagdollLab;
using UnityEngine;

namespace ChessFight.BotPlay
{
    // Put down, people look at their way on while they lie there and are off as soon as they stand. The bots began to look for it
    // on their feet, after each of the four or five knocks of a course (12-25; line `route_take`: how long that took).
    public sealed partial class RoutePilot
    {
        const float LieStill = 1.2f;                  // m/s under which it lies about where it will get up

        double droppedAt = double.NegativeInfinity;   // when it let go of a piece last, and why
        double stoodAt = double.NegativeInfinity;        // when it was asked for its way again after a while without
        string droppedFor = "";

        // After a dive of its own as well, if it let go of its piece for that (RoutePilot.Open.cs).
        public bool LooksLying => hopOpen;

        // `till`: s till it stands.
        public void Lies(RagdollPawn pawn, RouteCourse c, double T, float till)
        {
            if (c == null || c != course || clip != null || gate != null || Engaged || Homing) return;
            if (pawn.Hips.linearVelocity.sqrMagnitude > LieStill * LieStill) return;
            if (hopOpen) till = Mathf.Max(.05f, (float)(openUp - T));
            now = T;
            me = pawn;
            hips = pawn.Hips.position;
            vel = Vector3.zero;
            ground = true;
            exhausted = pawn.Exhausted;
            breath = pawn.Stamina;
            Think(T + till);
        }

        void TellTake(in Leg l, double T)
        {
            if (T - droppedAt > 30.0) return;
            var line = world.Line("route_take");
            if (line == null) return;
            var to = Flat(course.Place(clip, row, T) - hips);
            float d = to.magnitude;
            line.S("bot", name).I("piece", clip.Index).I("row", row).S("after", droppedFor).F("dropped", (float)(now - droppedAt), "0.##").F("up", (float)System.Math.Min(99.0, now - stoodAt), "0.##")
                .F("search", (float)(T - searchFrom), "0.##").F("d", d, "0.##").F("in", (float)(t0 + row * Step - T), "0.##").F("turn", d > .3f ? Vector3.Angle(to, Way(clip, row)) : 0f, "0").V("pos", hips - course.Origin).End();
            droppedAt = double.NegativeInfinity;
        }
    }
}
