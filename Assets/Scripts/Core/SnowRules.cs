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

        // The big balls (YardSnow.Big.cs). What two hands heap up, and what the first metre over snow adds to its radius (m).
        // R1159 ③ (user 12-25: "커지는 속도가 느려지긴 하지만 계속 커질 수 있게 하면 어떨까?"): there is no largest one. The snow of a
        // metre goes round the whole of it, so the larger it is the less that adds: at twice the size half as much.
        public const float HeapRadius = .24f, GrowsPerMetre = .045f;
        // So many go on each other, and from so many up it is a snowman. They are pressed together: their middles are this share of
        // the two radii apart. ③ (user 12-25: "눈사람 쌀 때도 내가 굴린 그 눈덩이 크기가 반영되면 좋고"): each stays as large as it was
        // rolled.
        public const float Pressed = .87f;
        public const int MostStacked = 3, SnowmanFrom = 2;
        // So many snowballs knock the head off a snowman; one with a stone in it counts for more.
        public const int HeadOff = 4, StoneCounts = 3;
        // The share of a run a player rolling one goes at, and how fast it comes round with it (degrees a second): with the
        // smallest, and with one however large.
        const float LightWalk = .84f, HeavyWalk = .42f, LightTurn = 280f, HeavyTurn = 60f;
        // ③ (user 12-25: "눈덩이가 어느 정도 커지면은 이제 [적을] 거기에 파묻혀가지고 같이 굴릴 수도 있게"): from this radius on (m), and
        // so fast (m/s), one takes in whoever it meets.
        public const float SwallowFrom = .7f, SwallowSpeed = .7f;

        // A ball that has gone so many metres over snow, and how many of them it takes from one size to another.
        public static float Grown(float radius, float metres) => metres <= 0f ? radius : (float)Math.Sqrt((double)radius * radius + 2.0 * GrowsPerMetre * HeapRadius * metres);
        public static float Metres(float from, float to) => to <= from ? 0f : (float)(((double)to * to - (double)from * from) / (2.0 * GrowsPerMetre * HeapRadius));

        // How far over the middle of one the middle of the one on top of it is.
        public static float Rise(float under, float over) => (under + over) * Pressed;

        // How large it is against the one two hands heap up, for all that changes with that: 1 for that one, .5 for one twice as large.
        static double Light(float radius) => Math.Min(1.0, HeapRadius / Math.Max(1e-3, radius));
        public static float RollingWalk(float radius) => Math.Max(HeavyWalk, LightWalk * (float)Math.Sqrt(Light(radius)));
        public static float RollingTurn(float radius) => Math.Max(HeavyTurn, LightTurn * (float)Math.Pow(Light(radius), .68));

        // How many find room in the skin of one so large.
        public static int Holds(float radius) => radius < SwallowFrom ? 0 : (int)(4f * radius * radius / (SwallowFrom * SwallowFrom) + .01f);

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
        // For how long the big ball it rolls has been out of reach (s).
        float lost;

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
            Since = lost = 0f;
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
                    lost = near ? 0f : lost + dt;
                    if (key && lost < SnowRules.ReachSeconds) return SnowStep.None;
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

        // What they were at is done without them (the big ball they rolled went up on another): the key has to come up first.
        public void Done()
        {
            Drop();
            spent = true;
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

    // Rolled into a big ball (R1159 ③; user 12-25: "거기에 파묻혀가지고 같이 굴릴 수도 있게"): for so long at most, every press of a
    // button works it loose sooner, and once out no ball takes it in again for a moment.
    public struct SnowHold
    {
        // How long it lasts, what a press takes off that, and how long it is spared after (s).
        public const float Lasts = 12f, PressTakes = .4f, Spared = 3f;

        public float Left { get; private set; }      // seconds it is in it still
        float spare;
        public bool In => Left > 0f;
        public bool Free => !In && spare <= 0f;      // a ball may take it in
        // How far it has worked itself loose (0..1), for the bar on the screen.
        public float Loose => In ? 1f - Left / Lasts : 0f;

        public void Take() { Left = Lasts; spare = 0f; }

        // So much later, so many buttons pressed meanwhile. True: it has just come loose.
        public bool Step(float dt, int presses = 0)
        {
            spare = Math.Max(0f, spare - dt);
            if (!In) return false;
            Left = Math.Max(0f, Left - dt - presses * PressTakes);
            if (In) return false;
            spare = Spared;
            return true;
        }

        // Out of it at once (the ball is gone). True: it was in it.
        public bool Out()
        {
            bool was = In;
            Left = 0f;
            if (was) spare = Spared;
            return was;
        }
    }

    // The snow on a body (R1159 ②; user 12-25: "너 알아서 더 재밌게 해줘"): whoever is hit again and again in a short time is a
    // snowman itself for a moment. Every press of a button shakes some of it off, and for a while after it cannot happen again.
    public struct SnowCoat
    {
        // So many balls make one, each one's snow is gone again after so many seconds; how long it lasts, what a press takes off
        // that, and how long it is spared after (s).
        public const float From = 4f, MeltSeconds = 2.6f, Lasts = 3.6f, PressTakes = .3f, Spared = 8f;

        public float Snow { get; private set; }      // balls' worth of it
        public float Left { get; private set; }      // seconds it is a snowman still
        float spare;
        public bool Buried => Left > 0f;

        // A ball has hit it. True: that one made a snowman of it.
        public bool Hit()
        {
            if (Buried || spare > 0f) return false;
            Snow += 1f;
            if (Snow <= From - 1f) return false;     // the last one may come a little late: what melted of the others is forgiven
            Snow = 0f;
            Left = Lasts;
            return true;
        }

        // So much later, so many buttons pressed meanwhile. True: it has just come out of it.
        public bool Step(float dt, int presses = 0)
        {
            Snow = Math.Max(0f, Snow - dt / MeltSeconds);
            spare = Math.Max(0f, spare - dt);
            if (!Buried) return false;
            Left = Math.Max(0f, Left - dt - presses * PressTakes);
            if (Buried) return false;
            spare = Spared;
            return true;
        }

        // Out of it at once (it was knocked down, or put back at the start). True: it was in it.
        public bool Free()
        {
            bool was = Buried;
            Left = Snow = 0f;
            if (was) spare = Spared;
            return was;
        }
    }
}
