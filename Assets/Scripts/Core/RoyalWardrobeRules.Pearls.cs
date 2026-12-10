using System;

namespace ChessFight.Network
{
    // The pearl necklace way's shake (R1055; the user, 12-10: "착지할 때마다 그 진주가 흔들거리고, 그 여파로 앞뒤에 있는 다른
    // 진주들도 흔들리도록", and "진주가 흔들릴 때 그 위에 선 사람도 휘청이게"). The pearls are fixed on their strings, but a pawn
    // that comes down on one - it fell faster than ShakeLandSpeed within ShakeLandWithin before it stands there - sets off a
    // shake: an event (way, strand, pearl, time). The shake runs out along both strings of that way at ShakeSpeed, weaker
    // the farther it has come (e^-d/ShakeReach) and ShakeOther as strong on the other string. Each pearl it reaches dips and
    // rolls about its string in a damped swing (ShakeDecay, ShakeSwing), neighbours rolling opposite ways like links of a
    // chain; every live event's swing is summed, capped at ShakeDipCap and ShakeRollCap, and an event is over ShakeLife after
    // the landing. Whoever stands on a pearl that a shake reaches at least StumbleWeight strong, in its first half swing,
    // stumbles: IStatusReceiver.Stagger for StumbleSeconds and a nudge of StumbleNudge toward the side the pearl's top leans
    // to - but not the pawn whose landing it was. The authority (ObstacleClock.Authority) sees the landings and judges the
    // stumbles (StateDrivenMover: who lands where is not the clock's); the poses are this file's functions of the events and
    // the clock, the same on every PC once the host has sent the events: ShakeEvents slots of two bytes (ShakeNetBytes), where
    // the pearl is (ShakeCode, ShakeNone: an empty slot) and the landing's clock tick (ShakeTicks a second, its low eight
    // bits: ShakeTimeOf finds the latest time on or before now with that tick, exact on every PC as the clock is shared).
    public static partial class RoyalWardrobeRules
    {
        public const double ShakeDip = 0.15, ShakeRoll = 12, ShakeDecay = 0.5, ShakeSwing = 0.6, ShakeReach = 2.5, ShakeSpeed = 8.0,
                            ShakeOther = 0.7, ShakeLife = 2.5, ShakeDipCap = 0.2, ShakeRollCap = 15;
        public const double ShakeLandSpeed = 2.0, ShakeLandWithin = 0.2, ShakeCooldown = 0.4;
        public const double StumbleWeight = 0.4, StumbleSeconds = 0.5, StumbleNudge = 1.0;
        public const int ShakeEvents = 8, ShakeNetBytes = 2 * ShakeEvents, ShakeNone = 0xFF, ShakeTicks = 50;
        // A pawn stands on a pearl when its hips are this high over the way's top (StandLow under it to StandHigh over it),
        // they are not rising or falling faster than StandStill, and they are over the pearl's flat (StandAside of the string
        // and StandAlong of the pearl's middle).
        public const double StandLow = 0.35, StandHigh = PawnHips + 0.35, StandStill = 1.0, StandAside = PearlFlat / 2 + 0.15,
                            StandAlong = PearlFlat / 2 + 0.03;

        // How strong a shake set off on (strand0, pearl0) is at (strand, pearl) of the same way, and how long it takes to get
        // there.
        public static double ShakeWeight(int strand0, int pearl0, int strand, int pearl) =>
            Math.Exp(-Math.Abs(PearlZs[pearl] - PearlZs[pearl0]) / ShakeReach) * (strand == strand0 ? 1 : ShakeOther);

        public static double ShakeDelay(int pearl0, int pearl) => Math.Abs(PearlZs[pearl] - PearlZs[pearl0]) / ShakeSpeed;

        // The swing `tau` seconds after the shake reached a pearl: a damped sine, its first half swing down (and, on the pearl
        // that was landed on, leaning outward).
        public static double ShakeWave(double tau) =>
            tau < 0 ? 0 : Math.Exp(-tau / ShakeDecay) * Math.Sin(2 * Math.PI * tau / ShakeSwing);

        // Neighbours roll opposite ways.
        public static int ShakeSign(int pearl0, int pearl) => ((pearl - pearl0) & 1) == 0 ? 1 : -1;

        // One event's part of a pearl's pose `age` seconds after the landing: its dip (metres, down negative) and how far its
        // top leans outward, away from the middle line (degrees).
        public static double ShakeDipOf(int strand0, int pearl0, double age, int strand, int pearl)
        {
            if (age < 0 || age > ShakeLife) return 0;
            return -ShakeDip * ShakeWeight(strand0, pearl0, strand, pearl) * ShakeWave(age - ShakeDelay(pearl0, pearl));
        }

        public static double ShakeLeanOf(int strand0, int pearl0, double age, int strand, int pearl)
        {
            if (age < 0 || age > ShakeLife) return 0;
            return ShakeRoll * ShakeWeight(strand0, pearl0, strand, pearl) * ShakeSign(pearl0, pearl) * ShakeWave(age - ShakeDelay(pearl0, pearl));
        }

        // A pearl's whole pose from the live events (codes and landing times, ShakeNone or a time over ShakeLife ago: none).
        public static void ShakePose(int way, int strand, int pearl, int[] codes, double[] times, double now, out double dip, out double lean)
        {
            dip = 0;
            lean = 0;
            for (int e = 0; e < codes.Length; e++)
            {
                int code = codes[e];
                if (code == ShakeNone || ShakeWay(code) != way) continue;
                double age = now - times[e];
                dip += ShakeDipOf(ShakeStrand(code), ShakePearl(code), age, strand, pearl);
                lean += ShakeLeanOf(ShakeStrand(code), ShakePearl(code), age, strand, pearl);
            }
            dip = Math.Max(-ShakeDipCap, Math.Min(ShakeDipCap, dip));
            lean = Math.Max(-ShakeRollCap, Math.Min(ShakeRollCap, lean));
        }

        // Whether a pawn standing on (strand, pearl) stumbles from a shake set off on (strand0, pearl0) `age` seconds ago: it is
        // strong enough there, and the pearl is in its first half swing. And which way the nudge goes (+1 outward).
        public static bool ShakeStumbles(int strand0, int pearl0, double age, int strand, int pearl)
        {
            if (age < 0 || age > ShakeLife || ShakeWeight(strand0, pearl0, strand, pearl) < StumbleWeight) return false;
            double tau = age - ShakeDelay(pearl0, pearl);
            return tau >= 0 && tau <= ShakeSwing / 2;
        }

        public static int StumbleOutward(int pearl0, int pearl) => ShakeSign(pearl0, pearl);

        // Where a pawn's hips stand on the way: the strand and the pearl, or false.
        public static bool OnPearl(int way, double x, double y, double z, double vy, out int strand, out int pearl)
        {
            strand = -1;
            pearl = -1;
            if (y < WayY - StandLow || y > WayY + StandHigh || Math.Abs(vy) > StandStill) return false;
            for (int s = 0; s < 2 && strand < 0; s++)
                if (Math.Abs(x - StrandX(way, s)) <= StandAside) strand = s;
            if (strand < 0) return false;
            pearl = PearlNear(z, StandAlong);
            return pearl >= 0;
        }

        // The net form: where (one byte, the way's bit, the string's bit and the pearl) and when (the tick's low eight bits).
        public static int ShakeCode(int way, int strand, int pearl) => (way & 1) << 7 | (strand & 1) << 6 | (pearl & 63);
        public static int ShakeWay(int code) => (code >> 7) & 1;
        public static int ShakeStrand(int code) => (code >> 6) & 1;
        public static int ShakePearl(int code) => code & 63;
        public static int ShakeTick(double t) => (int)((long)Math.Floor(t * ShakeTicks) & 0xFF);

        public static double ShakeTimeOf(int tick, double now)
        {
            long at = (long)Math.Floor(now * ShakeTicks);
            return (at - ((at - (tick & 0xFF)) & 0xFF)) / (double)ShakeTicks;
        }
    }
}
