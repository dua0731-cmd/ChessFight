using ChessFight.RagdollLab;
using UnityEngine;

namespace ChessFight.BotPlay
{
    // Over a floor whose ways change under way, where no piece of a person's run helps (the library's giant chess board,
    // SmartBot.Chess.cs): somebody else says where to, this pilot has the legs - a run while the breath lasts, and a throw of
    // itself along where there is room for one (RoutePilot.Hops.cs) - and is asked what it is free for, as on any open floor.
    public sealed partial class RoutePilot
    {
        double overAt = double.NegativeInfinity;
        Vector3 overWay;

        public bool Crossing(double T) => T - overAt < .3;

        // Somebody else gave the body its keys there this frame (a chase, a tackle).
        public void CrossLed(double T) { overAt = T; HopReset(); }

        // To a place (its own: it stands). dive: a throw along it, when its next one is due.
        public PawnInput Cross(RagdollPawn pawn, RouteCourse c, Vector3 to, bool fast, bool dive, double T, out bool dived, out bool jumped)
        {
            var input = new PawnInput();
            if (CrossAirborne(pawn, c, T, ref input, out dived, out jumped)) return input;
            var way = Flat(to - hips);
            float d = way.magnitude;
            if (d < .05f)
            {
                Waiting = true;
                input.aim = overWay;
                return input;
            }
            overWay = way / d;
            if (dive && HopTo(ref input, to, d, T, ref dived, ref jumped)) return input;
            Move(ref input, overWay * 3.6f, fast);
            return input;
        }

        // Away from here this instant, thrown to that place, whatever its run and breath and whoever is in the way (a dive asks for
        // none of it): at once (floor), or out of a jump, which carries further.
        public PawnInput Fling(RagdollPawn pawn, RouteCourse c, Vector3 to, bool floor, double T, out bool dived, out bool jumped)
        {
            var input = new PawnInput();
            if (CrossAirborne(pawn, c, T, ref input, out dived, out jumped)) return input;
            overWay = Flat(to - hips).normalized;
            HopGo(ref input, overWay, to, floor || !ground, T, ref dived, ref jumped);
            hopMust = true;
            return input;
        }

        // On the way of a dive already?
        bool CrossAirborne(RagdollPawn pawn, RouteCourse c, double T, ref PawnInput input, out bool dived, out bool jumped)
        {
            dived = jumped = false;
            if (c != course) NewCourse(c);
            Track(pawn, T);
            double gap = T - overAt;
            overAt = T;
            Waiting = false;
            if (gap > .3) HopReset();
            return bounding && Hopping(ref input, T, gap, ref dived, ref jumped);
        }
    }
}
