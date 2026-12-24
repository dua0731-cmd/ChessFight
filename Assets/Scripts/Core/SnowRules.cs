using System;

namespace ChessFight.Network
{
    // R1159 (user 12-24: "눈을 뭉쳐가지고 눈싸움도 하고", "눈 사이에 몰래 돌을 넣어가지고 아프게 하는 그런 장난도"): the
    // practice yard's snowball fight, the part with no Unity in it, so its timing and its arc are tested on their own.
    // R1159 ② (user 12-25: "눈싸움은 지금 그거 던질 때 일반적인 3인칭 게임에서 투사체를 던질 때처럼 해야 돼", "눈을 보면서 우클릭을
    // 하면은 던질 눈을 뭉치는 걸로"): one click of the right button packs a ball, the left one held aims it and let go of throws
    // it; and the right one held on goes from the ball in the hands to a big one on the ground, to be rolled (YardSnowman).

    // What a player's hands are doing with snow. The numbers travel in the yard's packets (YardWire.People: three bits).
    public enum SnowPhase : byte { Empty = 0, Packing = 1, Ball = 2, Hiding = 3, Throwing = 4, Aiming = 5, Heaping = 6, Rolling = 7 }

    // What one step of the hands brought about.
    public enum SnowStep : byte { None = 0, Packed = 1, StoneIn = 2, Thrown = 3, Crumbled = 4, Heaped = 5, LetGo = 6, Kicked = 7 }

    public static class SnowRules
    {
        // Seconds a ball takes to pack (one click starts it), and the snow key is held to work a stone into it. The stone takes
        // longer: whoever watches sees somebody go on kneading a ball that is already round, which is all the warning there is.
        public const float PackSeconds = .5f, StoneSeconds = .8f;
        // The key held on past the ball: this much longer until a big one lies on the ground.
        public const float HeapSeconds = .7f;
        // The arm goes back at least so long before a throw, however short the click; let go of, it comes over (the ball leaves)
        // and follows through.
        public const float AimSeconds = .1f, ReleaseSeconds = .08f, ThrowSeconds = .32f;
        // The share of a run a player kneading snow still walks at, and one who aims.
        public const float KneadingWalk = .3f, AimingWalk = .62f;
        // A big ball out of reach for so long is let go of (it hops over an edge, somebody bumps it).
        public const float ReachSeconds = .3f;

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
        // The press of the snow key that finished the last stage is still down: it does not start the next one.
        bool spent;
        // The throwing button was down at the last step (only its going down counts), and it went down while the ball was still
        // being packed: it is aimed as soon as there is one.
        bool held, early;
        // This throw's ball has left the hand.
        bool gone;

        public bool Kneading => Phase == SnowPhase.Packing || Phase == SnowPhase.Hiding || Phase == SnowPhase.Heaping;
        public bool HasBall => Phase == SnowPhase.Ball || Phase == SnowPhase.Hiding || Phase == SnowPhase.Aiming || Phase == SnowPhase.Heaping
                               || (Phase == SnowPhase.Throwing && !gone);
        // A click now is the hands' (a throw, a kick), not the pawn's dive. The follow-through takes it too: a second click a
        // moment after the throw is not meant as a dive.
        public bool TakesClick => Phase != SnowPhase.Empty;
        // How far through the stage it is on (0..1), for the bar on the screen.
        public float Share => Phase == SnowPhase.Packing ? Math.Min(1f, Since / SnowRules.PackSeconds)
                            : Phase == SnowPhase.Hiding ? Math.Min(1f, Since / SnowRules.StoneSeconds)
                            : Phase == SnowPhase.Heaping ? Math.Min(1f, Since / SnowRules.HeapSeconds) : 0f;

        void Go(SnowPhase phase)
        {
            Phase = phase;
            Since = 0f;
            gone = early = false;
        }

        // key: the snow key is held (the right button, meant for the snow); hold: the throwing button is; onSnow: standing where
        // there is snow to take up; free: its hands are its own (on its feet, not held, nothing in them, no skill); near: a big
        // ball is in reach; room: there may be one more of them.
        public SnowStep Step(float dt, bool key, bool hold, bool onSnow, bool free, bool near = false, bool room = false)
        {
            Since += dt;
            if (!key) spent = false;
            bool press = hold && !held;
            held = hold;
            if (!free) return Drop();
            switch (Phase)
            {
                case SnowPhase.Empty:
                    if (!key || spent) return SnowStep.None;
                    if (near) Go(SnowPhase.Rolling);
                    else if (onSnow) Go(SnowPhase.Packing);
                    return SnowStep.None;
                case SnowPhase.Packing:
                    early |= press;
                    if (Since < SnowRules.PackSeconds) return SnowStep.None;
                    spent = key;
                    Stone = false;
                    Go(early ? SnowPhase.Aiming : key && room ? SnowPhase.Heaping : SnowPhase.Ball);
                    return SnowStep.Packed;
                case SnowPhase.Heaping:
                    if (press) { Go(SnowPhase.Aiming); return SnowStep.None; }
                    if (!key) { Go(SnowPhase.Ball); return SnowStep.None; }   // it keeps the ball it has
                    if (Since < SnowRules.HeapSeconds) return SnowStep.None;
                    Go(SnowPhase.Rolling);
                    return SnowStep.Heaped;
                case SnowPhase.Rolling:
                    if (press) { spent = key; Go(SnowPhase.Empty); return SnowStep.Kicked; }
                    if (key && (near || Since < SnowRules.ReachSeconds)) { if (near) Since = 0f; return SnowStep.None; }
                    spent = key;
                    Go(SnowPhase.Empty);
                    return SnowStep.LetGo;
                case SnowPhase.Ball:
                    if (press) Go(SnowPhase.Aiming);
                    else if (key && !spent && !Stone) Go(SnowPhase.Hiding);
                    return SnowStep.None;
                case SnowPhase.Hiding:
                    if (press) { Go(SnowPhase.Aiming); return SnowStep.None; }   // aimed before the stone was in
                    if (!key) { Go(SnowPhase.Ball); return SnowStep.None; }
                    if (Since < SnowRules.StoneSeconds) return SnowStep.None;
                    spent = true;
                    Stone = true;
                    Go(SnowPhase.Ball);
                    return SnowStep.StoneIn;
                case SnowPhase.Aiming:
                    // The other button calls the throw off; the ball stays, and the throwing one must go down anew.
                    if (key && !spent) { spent = true; Go(SnowPhase.Ball); return SnowStep.None; }
                    if (!hold && Since >= SnowRules.AimSeconds) Go(SnowPhase.Throwing);
                    return SnowStep.None;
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
