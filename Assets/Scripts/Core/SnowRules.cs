using System;

namespace ChessFight.Network
{
    // R1159 (user 12-24: "눈을 뭉쳐가지고 눈싸움도 하고", "눈 사이에 몰래 돌을 넣어가지고 아프게 하는 그런 장난도"): the
    // practice yard's snowball fight, the part with no Unity in it, so its timing and its arc are tested on their own.

    // What a player's hands are doing with snow. The numbers travel in the yard's packets (YardWire.People).
    public enum SnowPhase : byte { Empty = 0, Packing = 1, Ball = 2, Hiding = 3, Throwing = 4 }

    // What one step of the hands brought about.
    public enum SnowStep : byte { None = 0, Packed = 1, StoneIn = 2, Thrown = 3, Crumbled = 4 }

    public static class SnowRules
    {
        // Seconds the key is held to pack a ball, and held again to work a stone into it. The stone takes longer: whoever
        // watches sees somebody go on kneading a ball that is already round, which is all the warning there is.
        public const float PackSeconds = .5f, StoneSeconds = .8f;
        // From the click: the arm goes back and comes over (the ball leaves), then follows through.
        public const float ReleaseSeconds = .1f, ThrowSeconds = .34f;
        // The share of a run a player kneading snow still walks at.
        public const float KneadingWalk = .3f;

        // The angle (radians over level) to throw at so that a ball leaving at `speed` under `gravity` passes a point `flat`
        // metres away and `rise` metres higher: the lower of the two there are (the flatter, quicker throw). Out of reach: the
        // angle that comes nearest to it (half way between straight up and the line to it).
        public static double Angle(double flat, double rise, double speed, double gravity)
        {
            if (flat < 1e-3) return rise >= 0 ? Math.PI / 2 : -Math.PI / 2;
            double square = speed * speed;
            double under = square * square - gravity * (gravity * flat * flat + 2 * rise * square);
            if (under < 0) return (Math.PI / 2 + Math.Atan2(rise, flat)) / 2;
            return Math.Atan((square - Math.Sqrt(under)) / (gravity * flat));
        }

        // How long a ball thrown so takes to have gone `flat` metres (s).
        public static double Seconds(double flat, double angle, double speed)
        {
            double along = speed * Math.Cos(angle);
            return along < 1e-6 ? 0 : flat / along;
        }
    }

    // One pair of hands: stepped by the PC that simulates the pawn, and set from that PC's word on every other one (Show).
    public struct SnowHands
    {
        public SnowPhase Phase;
        // A stone is in the ball (nobody but its owner is told).
        public bool Stone;
        // Seconds in this phase.
        public float Since;
        // The press that finished the last stage is still down: it does not start the next one.
        bool spent;
        // This throw's ball has left the hand.
        bool gone;

        public bool Kneading => Phase == SnowPhase.Packing || Phase == SnowPhase.Hiding;
        public bool HasBall => Phase == SnowPhase.Ball || Phase == SnowPhase.Hiding || (Phase == SnowPhase.Throwing && !gone);
        // A click now is the hands' (a throw), not the pawn's dive. The follow-through takes it too: a second click a moment
        // after the throw is not meant as a dive.
        public bool TakesClick => Phase == SnowPhase.Ball || Phase == SnowPhase.Hiding || Phase == SnowPhase.Throwing;
        // How far through the stage it is on (0..1), for the bar on the screen.
        public float Share => Phase == SnowPhase.Packing ? Math.Min(1f, Since / SnowRules.PackSeconds)
                            : Phase == SnowPhase.Hiding ? Math.Min(1f, Since / SnowRules.StoneSeconds) : 0f;

        void Go(SnowPhase phase)
        {
            Phase = phase;
            Since = 0f;
            gone = false;
        }

        // key: the snow key is held; click: the left button went down; onSnow: standing where there is snow to take up;
        // free: its hands are its own (on its feet, not held, nothing in them, no skill).
        public SnowStep Step(float dt, bool key, bool click, bool onSnow, bool free)
        {
            Since += dt;
            if (!key) spent = false;
            if (!free) return Drop();
            switch (Phase)
            {
                case SnowPhase.Empty:
                    if (key && !spent && onSnow) Go(SnowPhase.Packing);
                    return SnowStep.None;
                case SnowPhase.Packing:
                    if (!key || !onSnow) { Go(SnowPhase.Empty); return SnowStep.None; }
                    if (Since < SnowRules.PackSeconds) return SnowStep.None;
                    spent = true;
                    Stone = false;
                    Go(SnowPhase.Ball);
                    return SnowStep.Packed;
                case SnowPhase.Ball:
                    if (click) Go(SnowPhase.Throwing);
                    else if (key && !spent && !Stone) Go(SnowPhase.Hiding);
                    return SnowStep.None;
                case SnowPhase.Hiding:
                    if (click) { Go(SnowPhase.Throwing); return SnowStep.None; }   // thrown before the stone was in
                    if (!key) { Go(SnowPhase.Ball); return SnowStep.None; }
                    if (Since < SnowRules.StoneSeconds) return SnowStep.None;
                    spent = true;
                    Stone = true;
                    Go(SnowPhase.Ball);
                    return SnowStep.StoneIn;
                default:
                    if (!gone)
                    {
                        if (Since < SnowRules.ReleaseSeconds) return SnowStep.None;
                        gone = true;
                        spent = key;
                        return SnowStep.Thrown;   // Stone still says what was in it, until the hands are empty
                    }
                    if (Since >= SnowRules.ThrowSeconds) { Stone = false; Go(SnowPhase.Empty); }
                    return SnowStep.None;
            }
        }

        // The hands are needed for something else, or were knocked open: a ball in them falls apart.
        public SnowStep Drop()
        {
            bool had = HasBall;
            if (Phase != SnowPhase.Empty) Go(SnowPhase.Empty);
            Stone = false;
            return had ? SnowStep.Crumbled : SnowStep.None;
        }

        // On a PC that only draws: what the simulating one says. The seconds in the phase run on by themselves (Run).
        public void Show(SnowPhase phase, bool stone)
        {
            Stone = stone;
            if (phase != Phase) Go(phase);
        }

        public void Run(float dt)
        {
            Since += dt;
            if (Phase == SnowPhase.Throwing && Since >= SnowRules.ReleaseSeconds) gone = true;
        }
    }
}
