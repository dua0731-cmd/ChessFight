using System;

namespace ChessFight.Network
{
    // The Royal Chapel's devices over time (R1131) but the font's (.Font.cs) and the light's (.Light.cs). Two kinds:
    //   on the clock   the wax drips, the hot wicks and the organ's tune (and the dishes' ways, the shutters): a pure
    //                  function of the shared obstacle clock and the round's seed, the same on every PC with nothing sent.
    //   set off        the drums and the bells start because someone kneels or grabs: the authority judges and sends each
    //                  one's phase and the time since it began in two bytes (Code0/SinceCode); every PC moves the pieces from
    //                  those (the functions below). The dishes' lean is a byte each, the angel's jet two (.Font.cs).
    //   v3 (12-23) keeps the drums, the chute's wax and the organ as they were (the organ now stands on the nave's west wall),
    //   gives the true bells two screens to open for good, and drops the bellows pedals, the giant book and the belfry's
    //   first bridge (proposal 3.2 says why).
    public static partial class RoyalChapelRules
    {
        // ------------------------------------------------------------------ the state bytes

        // Byte 0: the phase (3 bits) and two flags (a drum's facing; a bell's tried and opened); byte 1: the time since the
        // phase began in NetStep steps (every timed phase is shorter than 255 steps).
        public const double NetStep = .02;
        public const int NetBytes = 2 * (DrumCount + BellCount) + DishCount + 2;

        public static int Code0(int phase, int flag, int second = 0) => (phase & 7) | (flag & 1) << 3 | (second & 1) << 4;
        public static int CodePhase(int code0) => code0 & 7;
        public static int CodeFlag(int code0) => code0 >> 3 & 1;
        public static int CodeSecond(int code0) => code0 >> 4 & 1;
        public static int SinceCode(double since) => SinceByte(since, NetStep);
        public static double CodeSince(int code1) => ByteSince(code1, NetStep);
        public static double MaxTimedPhase => Math.Max(DrumTurnSeconds, Math.Max(SwingOutSeconds, Math.Max(SwingBackSeconds, BellRestSeconds)));

        // ------------------------------------------------------------------ ② the confessional drums

        // At rest (Idle) the compartment facing the loft takes whoever walks in; whoever kneels on its cushion starts the
        // drum: Warn (its lamp blinks, the others can still jump out or be shoved out), then it turns half round (its rotor
        // rides everyone on its floor), then Eject: whoever is in the compartment now facing the porch is sent out onto the
        // porch with a small hop (no knockdown), and the drum rests with its other compartment facing the loft.
        // (Spec: Telegraph 0.5, Rotating 1.0 s, Eject + Cooldown 0.3 s, eject v_z 2.5. The half turn here is 1.6 s: at
        // 1.0 s the floor's rim would run past 11 m/s.)
        public const int DrumIdle = 0, DrumWarn = 1, DrumTurning = 2, DrumEject = 3;
        public const double DrumWarnSeconds = .5, DrumTurnSeconds = 1.6, DrumEjectSeconds = .3, DrumEjectUp = 2.2, DrumEjectForward = 3.0;

        public static double DrumPhaseSeconds(int phase) =>
            phase == DrumWarn ? DrumWarnSeconds : phase == DrumTurning ? DrumTurnSeconds : phase == DrumEject ? DrumEjectSeconds : double.PositiveInfinity;

        public static int DrumNext(int phase) => phase == DrumWarn ? DrumTurning : phase == DrumTurning ? DrumEject : DrumIdle;

        // The rotor's turn in degrees about +y. `facing` is which compartment faces the loft (it flips when a turn ends).
        public static double DrumAngle(int facing, int phase, double since)
        {
            double basis = 180 * (facing & 1);
            return phase == DrumTurning ? basis + 180 * Smooth(since / DrumTurnSeconds) : basis;
        }

        // Degrees a second the rotor turns at.
        public static double DrumRate(int phase, double since) => phase == DrumTurning ? 180 * SmoothRate(since / DrumTurnSeconds) / DrumTurnSeconds : 0;

        // The fastest the floor's rim moves, m/s.
        public static double DrumRimSpeed => 1.5 * Math.PI / DrumTurnSeconds * DrumRadius;

        public static Cue DrumCue(int phase) => phase == DrumIdle ? Cue.Go : phase == DrumWarn ? Cue.Warn : Cue.Stop;

        // ------------------------------------------------------------------ ③ the wax drips

        // Over the chute and its foot hang BeamCount candle beams BeamOn metres down it (ChuteFrame), each with CandleCount
        // candles across, BeamOver over the wax - the two that hang under the bridge of light lower, from its frame. Every
        // DripPeriod one candle of each beam lets fall a drop of wax: its ring shows DripWarn before, round where it lands;
        // whoever is in the ring when it lands loses footing DripStagger and is pushed a little on (IStatusReceiver.Stagger: on
        // its feet, but no moving). Each beam's beat and the candle of each drop come from the round's seed.
        public const int BeamCount = 6, CandleCount = 5;
        public static readonly double[] BeamOn = { 3.5, 7.5, 11.5, 15.5, 19.5, 26.5 }, BeamOver = { 6.5, 6.5, 6.5, 4.6, 4.6, 6.5 }, CandleX = { -3.6, -1.8, 0, 1.8, 3.6 };
        public const double DripPeriod = 3.2, DripWarn = .7, DripRadius = 1.6, DripStagger = 1.2, DripPush = 1.2, DripSplash = .6, BeamReach = 5.1;
        const int DripSalt = 0x5C1, CandleSalt = 0x5C2, WickSalt = 0x5C3;

        public static double BeamY(int beam) => ChuteY(BeamOn[beam]) + BeamOver[beam];

        // Whether a beam hangs under the bridge of light (from its frame, not from the roof).
        public static bool BeamUnderLight(int beam)
        {
            ChuteFrame.To(0, BeamOn[beam], out double x, out double z);
            LightFrame.From(x, z, out double d, out _);
            return Math.Abs(d) < LightHalf;
        }

        public static double DripOffset(int seed, int beam) => Share(seed, DripSalt, beam) * DripPeriod;

        // The beam's drop that landed last at or before t (its number), and when one lands.
        public static long DripCycle(double t, int seed, int beam) => (long)Math.Floor((t - DripOffset(seed, beam)) / DripPeriod);
        public static double DripLands(long cycle, int seed, int beam) => cycle * DripPeriod + DripOffset(seed, beam);
        public static int DripCandle(int seed, int beam, long cycle) => (int)(Mix(seed, CandleSalt, beam * 100003L + cycle) % CandleCount);

        // Seconds until the beam's next drop lands (0 .. DripPeriod], and its candle.
        public static double DripUntil(double t, int seed, int beam, out int candle)
        {
            long c = DripCycle(t, seed, beam) + 1;
            candle = DripCandle(seed, beam, c);
            return DripLands(c, seed, beam) - t;
        }

        // A candle's cue: Warn while its drop is coming (the ring), Stop a moment after it landed (the splash), Off.
        public static Cue DripCue(double t, int seed, int beam, int candle)
        {
            if (DripUntil(t, seed, beam, out int next) <= DripWarn && next == candle) return Cue.Warn;
            long last = DripCycle(t, seed, beam);
            return t - DripLands(last, seed, beam) < DripSplash && DripCandle(seed, beam, last) == candle ? Cue.Stop : Cue.Off;
        }

        // Where the falling drop is: 1 at its candle, 0 on the floor (it falls through the warning).
        public static double DripHeight(double until) => until >= DripWarn ? 1 : 1 - (1 - until / DripWarn) * (1 - until / DripWarn);

        // ------------------------------------------------------------------ ③ the hot wicks

        // Two wicks stand up out of the wax (WickX to the right, WickOn down the chute), WickBurn each by turns, which first
        // from the seed. A lit one throws whoever steps on it on down the chute (WickUp, WickForward; no knockdown) over the
        // next beam's drips; WickWarn before it lights its lamp blinks.
        public const int WickCount = 2;
        public static readonly double[] WickX = { -2.2, 2.2 }, WickOn = { 6, 13.5 };
        public const double WickRadius = .8, WickBurn = 4, WickWarn = .6, WickUp = 3.2, WickForward = 7.5, WickRest = 1;

        public static int WickFirst(int seed) => (int)(Mix(seed, WickSalt, 0) & 1);

        public static bool WickLit(double t, int seed, int wick) => (Wrap(t, 2 * WickBurn) < WickBurn ? WickFirst(seed) : 1 - WickFirst(seed)) == wick;

        public static Cue WickCue(double t, int seed, int wick) =>
            WickLit(t, seed, wick) ? Cue.Go : WickBurn - Wrap(t, WickBurn) <= WickWarn ? Cue.Warn : Cue.Off;

        // Where a pawn thrown from a wick comes down on the chute (its hips over the floor again), how fast it falls then,
        // and when: stepped on the chute's slope.
        public static double WickLanding(int wick, out double landOn, out double fallSpeed)
        {
            double z0 = WickOn[wick], y0 = ChuteY(z0) + PawnHips, t = 0, step = .001;
            while (t < 5)
            {
                t += step;
                double y = y0 + WickUp * t - Gravity / 2 * t * t, z = z0 + WickForward * t;
                if (WickUp - Gravity * t < 0 && y <= ChuteY(z) + PawnHips) break;
            }
            landOn = z0 + WickForward * t;
            fallSpeed = Gravity * t - WickUp;
            return t;
        }

        // ------------------------------------------------------------------ ④ the organ's tune

        // The organ plays a processional on the clock: on each stage of its front one lane's pipe speaks at a time, for
        // NoteSeconds, the lanes in the order of the stage's Tune, round and round every TunePeriod (stage 2 StageLag
        // behind), the same in every round and on every PC (nothing sent). A speaking pipe's breath blows from its mouth -
        // MouthY, a climbing pawn's hips as he passes it, GustHalf either way - out over GustReach in front of the face:
        // whoever clings there is blown off the wall (GustOut away from it, GustUp; no knockdown) and falls back, to the
        // nave's floor from stage 1 and onto the ledge from stage 2. NoteWarn before a pipe speaks its lamp blinks; between
        // its notes a lane is quiet TunePeriod - NoteSeconds, time to climb past its mouth if one starts as it falls silent.
        // The silent lanes at the face's ends never speak: safe, but one climber wide.
        public static readonly int[][] Tune = { new[] { 1, 3, 0, 2 }, new[] { 2, 0, 3, 1 } };
        public static readonly double[] MouthY = { -.3, 4.9 }, StageLag = { 0, 2.5 };
        public const double TunePeriod = 5, NoteSeconds = 1, NoteWarn = .8, GustHalf = 1, GustReach = .9, GustOut = .8, GustUp = .3;
        public static double NoteGap => TunePeriod / PipeLanes;

        // When lane's pipe on stage first spoke in the tune's round, seconds after the round's start.
        static double NoteStart(int stage, int lane) => StageLag[stage] + Array.IndexOf(Tune[stage], lane) * NoteGap;

        // Seconds since it last began to speak (0 .. TunePeriod), whether it speaks, seconds until it speaks next (0 while it
        // does), and its note's number (a pawn is blown once a note).
        public static double PipeSince(double t, int stage, int lane) => Wrap(t - NoteStart(stage, lane), TunePeriod);
        public static bool PipeSounds(double t, int stage, int lane) => PipeSince(t, stage, lane) < NoteSeconds;
        public static double PipeUntil(double t, int stage, int lane)
        {
            double since = PipeSince(t, stage, lane);
            return since < NoteSeconds ? 0 : TunePeriod - since;
        }
        public static long PipeNote(double t, int stage, int lane) => (long)Math.Floor((t - NoteStart(stage, lane)) / TunePeriod);

        public static Cue PipeCue(double t, int stage, int lane)
        {
            double until = PipeUntil(t, stage, lane);
            return until <= 0 ? Cue.Stop : until <= NoteWarn ? Cue.Warn : Cue.Off;
        }

        // How long a pawn blown off a stage at the top of its mouth's reach falls before his hips are over the floor below
        // (the ledge from stage 2, the nave from stage 1), and how far out from the face he comes down.
        public static double GustFall(int stage, out double outFromFace)
        {
            double h0 = MouthY[stage] + GustHalf, floor = StageFoot(stage) + PawnHips, t = 0;
            while (t < 5)
            {
                t += .001;
                if (GustUp - Gravity * t < 0 && h0 + GustUp * t - Gravity / 2 * t * t <= floor) break;
            }
            outFromFace = ClingOut + GustOut * t;
            return t;
        }

        // ------------------------------------------------------------------ ⑥ the bells and the glass

        // A bell hangs BellPivotOver over the bridge at its gate's GateRope; its rope reaches down to RopeLong under the pivot,
        // its grip (the last RopeGrip, GrabOnly) just over a pawn's head: one jumps for it. Whoever holds it swings it forward
        // (Swing, SwingOut in SwingOutSeconds). The true bell rings as it passes RingAngle: a wave runs along the bridge from
        // the rope at WaveSpeed for WaveReach, knocking back whoever stands on the floor in its way (WaveTall: a jump or a dive
        // lets it pass; anyone hanging on the rope is in the air), and it breaks the glass when it reaches it - for good: the
        // gate stays open for the rest of the round and its bells ring no more (v3; until then the glass closed again after
        // 2 s, and with the true rope known the pack still queued for it, 31 s in the middle of R1131's bots). At the swing's
        // end whoever holds the rope is thrown on (FlingForward, FlingUp) through where the glass was; the rope swings back
        // (Back), hangs still a moment (Rest) and can be swung again.
        //   The cracked bells: the swing rings nothing (no wave, the glass stays whole) and at its end throws whoever holds
        //   the rope back along the bridge (FalseBack, FalseUp), down FalseDown. Nothing shows which is which until someone
        //   swings one: then its lamp stays green (the true one) or red (cracked) for the round. This is the catch-up: the
        //   leaders find the true rope of each gate by trying; whoever comes after runs through.
        public const int BellIdle = 0, BellSwing = 1, BellBack = 2, BellRest = 3;
        public const double BellPivotOver = 9.5, RopeLong = 8.4, RopeGrip = 1.6, RopeGripRadius = .45, SwingOut = 35, SwingOutSeconds = .9, RingAngle = 20,
                            SwingBackSeconds = 1.6, BellRestSeconds = .5, FlingForward = 5.5, FlingUp = 3, RingerUnder = .6,
                            WaveSpeed = 14, WaveReach = 7.5, WaveTall = .55, WaveBack = 6, WaveUp = 2, WaveDown = 1,
                            GlassTall = 4.5, GlassThick = .3, FalseBack = 4, FalseUp = 2.5, FalseDown = 1;
        const int RopeSalt = 0x5C4;

        // The seed's true rope of a gate.
        public static int TrueRope(int seed, int gate) => (int)(Mix(seed, RopeSalt, gate) % RopesPerGate);
        public static bool TrueBell(int seed, int bell) => TrueRope(seed, BellGate(bell)) == BellRope(bell);

        // The rope's foot over the floor at rest.
        public static double RopeFoot => BellPivotOver - RopeLong;

        // Seconds into the swing when it rings (Smooth(u) * SwingOut reaches RingAngle).
        public static double RingSince
        {
            get
            {
                double lo = 0, hi = 1, want = RingAngle / SwingOut;
                for (int i = 0; i < 50; i++)
                {
                    double mid = (lo + hi) / 2;
                    if (Smooth(mid) < want) lo = mid;
                    else hi = mid;
                }
                return (lo + hi) / 2 * SwingOutSeconds;
            }
        }

        public static double BreakSince(int gate) => RingSince + (GateGlass[gate] - GateRope[gate]) / WaveSpeed;
        public static double WaveSeconds => WaveReach / WaveSpeed;

        public static double BellPhaseSeconds(int phase) =>
            phase == BellSwing ? SwingOutSeconds : phase == BellBack ? SwingBackSeconds : phase == BellRest ? BellRestSeconds : double.PositiveInfinity;

        public static int BellNext(int phase) => phase == BellSwing ? BellBack : phase == BellBack ? BellRest : BellIdle;

        // Seconds since the swing began, or -1 at rest.
        public static double BellCycle(int phase, double since) =>
            phase == BellSwing ? since : phase == BellBack ? SwingOutSeconds + since : phase == BellRest ? SwingOutSeconds + SwingBackSeconds + since : -1;

        // The rope's swing, degrees forward of hanging.
        public static double RopeAngle(int phase, double since)
        {
            if (phase == BellSwing) return SwingOut * Smooth(since / SwingOutSeconds);
            if (phase != BellBack) return 0;
            double u = Clamp01(since / SwingBackSeconds);
            return SwingOut * Math.Cos(1.5 * Math.PI * u) * (1 - u);
        }

        // The rope's foot at a swing (s forward of the pivot, h over the floor under the pivot).
        public static void RopeFootAt(double angle, out double ds, out double h)
        {
            ds = RopeLong * Sin(angle);
            h = BellPivotOver - RopeLong * Cos(angle);
        }

        // Whether a true bell's swing has reached the glass (it is open from then on).
        public static bool Breaks(int gate, int phase, double since) => BellCycle(phase, since) >= BreakSince(gate);

        // A gate's lamps.
        public static Cue GlassCue(bool open) => open ? Cue.Go : Cue.Stop;

        // A rope's lamp: blinking while swung, dark until first swung, then green (the true one) or red (cracked).
        public static Cue RopeCue(int phase, bool tried, bool isTrue) => phase == BellSwing ? Cue.Warn : !tried ? Cue.Off : isTrue ? Cue.Go : Cue.Stop;

        // How far along the bridge the wave's front is (s), or NaN when there is none.
        public static double WaveFront(int gate, int phase, double since)
        {
            double cycle = BellCycle(phase, since), c = cycle - RingSince;
            return cycle < 0 || c < 0 || c > WaveSeconds ? double.NaN : GateRope[gate] + WaveSpeed * c;
        }

        // Where a ringer thrown at the swing's end with his hips RingerUnder the rope's foot comes down - on through the glass
        // (true) or back (a cracked bell's) - s along the bridge, and his fall speed then.
        public static double RingerLanding(int gate, bool isTrue, out double landS, out double fallSpeed)
        {
            RopeFootAt(SwingOut, out double ds, out double h);
            double s0 = GateRope[gate] + ds, h0 = h - RingerUnder, rise = (AltarY - GalleryY) / BridgeRun, t = 0;
            double along = isTrue ? FlingForward : -FalseBack, up = isTrue ? FlingUp : FalseUp;
            while (t < 5)
            {
                t += .001;
                double hh = h0 + up * t - Gravity / 2 * t * t - rise * along * t;
                if (up - Gravity * t < 0 && hh <= PawnHips) break;
            }
            landS = s0 + along * t;
            fallSpeed = Gravity * t - up;
            return t;
        }

        // When the thrown ringer passes the glass, seconds since the swing began.
        public static double RingerAtGlass(int gate)
        {
            RopeFootAt(SwingOut, out double ds, out _);
            return SwingOutSeconds + (GateGlass[gate] - GateRope[gate] - ds) / FlingForward;
        }
    }
}
