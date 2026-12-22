using System;

namespace ChessFight.Network
{
    // The Royal Chapel's devices over time (R1131). Two kinds:
    //   on the clock   the wax drips, the hot wicks and the organ's tune on the screen: a pure function of the shared
    //                  obstacle clock (and the round's seed), the same on every PC with nothing sent.
    //   set off        the drums, the pedals, the leaves and the bells start because someone kneels, stands, steps or grabs:
    //                  the authority judges and sends each one's phase and the time since it began in two bytes
    //                  (Code0/SinceCode; a pedal at rest sends its charge instead; a bell's flag: swung this round), 24
    //                  bytes in all; every PC moves the pieces from those (the functions below).
    public static partial class RoyalChapelRules
    {
        // ------------------------------------------------------------------ the state bytes

        // Byte 0: the phase (3 bits) and a flag (a drum's facing); byte 1: the time since the phase began in NetStep steps
        // (every timed phase is shorter than 255 steps).
        public const double NetStep = .02;
        public const int NetBytes = 2 * (DrumCount + PedalCount + LeafCount + BellCount);

        public static int Code0(int phase, int flag) => (phase & 7) | (flag & 1) << 3;
        public static int CodePhase(int code0) => code0 & 7;
        public static int CodeFlag(int code0) => code0 >> 3 & 1;
        public static int SinceCode(double since) => SinceByte(since, NetStep);
        public static double CodeSince(int code1) => ByteSince(code1, NetStep);
        public static double MaxTimedPhase => Math.Max(Math.Max(DrumTurnSeconds, UpdraftSeconds), Math.Max(LeafHoldSeconds, Math.Max(SwingBackSeconds, BellRestSeconds)));

        // ------------------------------------------------------------------ ① the confessional drums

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

        // ------------------------------------------------------------------ ② the wax drips

        // Over the chute and the basin hang BeamCount candle beams (spec: drops at z 25 .. 48, period 3.2 s, a warning ring
        // 0.7 s r 1.6), each with CandleCount candles across. Every DripPeriod one candle of each beam lets fall a drop of
        // wax: its ring shows DripWarn before, round where it lands; whoever is in the ring when it lands loses footing
        // DripStagger and is pushed a little on (IStatusReceiver.Stagger: on its feet, but no moving - the spec's "50% slow
        // and stagger"). Each beam's beat and the candle of each drop come from the round's seed.
        public const int BeamCount = 6, CandleCount = 5;
        public static readonly double[] BeamZ = { 24.5, 28.5, 32.5, 36.5, 40.5, 48.5 }, CandleX = { -3.6, -1.8, 0, 1.8, 3.6 };
        public const double DripPeriod = 3.2, DripWarn = .7, DripRadius = 1.6, DripStagger = 1.2, DripPush = 1.2, BeamOver = 6.5, DripSplash = .6;
        const int DripSalt = 0x5C1, CandleSalt = 0x5C2, WickSalt = 0x5C3;

        public static double BeamY(int beam) => ChuteY(BeamZ[beam]) + BeamOver;

        public static double DripOffset(int seed, int beam) => Mix(seed, DripSalt, beam) % 10000 / 10000.0 * DripPeriod;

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

        // ------------------------------------------------------------------ ② the hot wicks

        // Two wicks stand up out of the wax (spec: z 27.5 at x -2.2, 34.5 at x +2.2; 4 s each, by turns, which first from
        // the seed). A lit one throws whoever steps on it on down the chute (WickUp, WickForward; no knockdown) over the
        // next beam's drips; WickWarn before it lights its lamp blinks. (Spec: Launch(0, 9, 5.5) up to the chandelier
        // platforms. The upper palace has no chandeliers - they are the banquet hall's - and those platforms could not be
        // reached from the chute; the wicks throw a pawn on along the chute instead.)
        public const int WickCount = 2;
        public static readonly double[] WickX = { -2.2, 2.2 }, WickZ = { 27, 34.5 };
        public const double WickRadius = .8, WickBurn = 4, WickWarn = .6, WickUp = 3.2, WickForward = 7.5, WickRest = 1;

        public static int WickFirst(int seed) => (int)(Mix(seed, WickSalt, 0) & 1);

        public static bool WickLit(double t, int seed, int wick) => (Wrap(t, 2 * WickBurn) < WickBurn ? WickFirst(seed) : 1 - WickFirst(seed)) == wick;

        public static Cue WickCue(double t, int seed, int wick) =>
            WickLit(t, seed, wick) ? Cue.Go : WickBurn - Wrap(t, WickBurn) <= WickWarn ? Cue.Warn : Cue.Off;

        // Where a pawn thrown from a wick comes down on the chute (its hips over the floor again), how fast it falls then,
        // and when: stepped on the chute's slope.
        public static double WickLanding(int wick, out double landZ, out double fallSpeed)
        {
            double z0 = WickZ[wick], y0 = ChuteY(z0) + PawnHips, t = 0, step = .001;
            while (t < 5)
            {
                t += step;
                double y = y0 + WickUp * t - Gravity / 2 * t * t, z = z0 + WickForward * t;
                if (WickUp - Gravity * t < 0 && y <= ChuteY(z) + PawnHips) break;
            }
            landZ = z0 + WickForward * t;
            fallSpeed = Gravity * t - WickUp;
            return t;
        }

        // ------------------------------------------------------------------ ③ the bellows pedals

        // A pedal fills while anyone stands on it (PedalFill a second: the sides in 2.5 s, the middle in 3.5 s, as the spec)
        // and drains PedalDrain a second while nobody does. Full: Warn PedalWarnSeconds, then the updraft UpdraftSeconds -
        // whoever is in its column in the first UpdraftCatch of it is carried straight up at UpdraftSpeed to UpdraftOver over
        // the deck, then along over the organ's edge at GlideSpeed to its landing (spread by where each stood), and let go
        // there, falling onto the deck; then the pedal rests PedalCoolSeconds empty. (The spec pushed the riders forward at
        // the top; carried, nobody catches the organ's edge, whatever corner of the pedal he stood on.)
        public const int PedalIdle = 0, PedalWarn = 1, PedalUpdraft = 2, PedalCool = 3;
        public static readonly double[] PedalFill = { .4, 1 / 3.5, .4 };
        public const double PedalDrain = .25, PedalWarnSeconds = .6, UpdraftSeconds = 1.8, UpdraftCatch = .6, UpdraftSpeed = 6.8, UpdraftOver = 2.4,
                            GlideSpeed = 6, PedalCoolSeconds = 1, LandSpread = .5, ColumnTall = 3;

        public static double PedalPhaseSeconds(int phase) =>
            phase == PedalWarn ? PedalWarnSeconds : phase == PedalUpdraft ? UpdraftSeconds : phase == PedalCool ? PedalCoolSeconds : double.PositiveInfinity;

        public static int PedalNext(int phase) => phase == PedalWarn ? PedalUpdraft : phase == PedalUpdraft ? PedalCool : PedalIdle;

        // The riders' hips at the top of the rise (section y), and where they start.
        public static double UpdraftTopHips => DeckY + UpdraftOver;
        public static double PedalHips => NaveY + PedalLift + PawnHips;
        public static double RiseSeconds => (UpdraftTopHips - PedalHips) / UpdraftSpeed;

        // Where a rider who stood at (x, z) on pedal p comes down.
        public static void PedalLanding(int p, double x, double z, out double landX, out double landZ)
        {
            landX = LandX[p] + (x - PedalX[p]) * LandSpread;
            landZ = LandZ[p] + (z - (PedalZ0[p] + PedalZ1[p]) / 2) * LandSpread;
        }

        // A charge as a byte and back.
        public static int ChargeCode(double charge) => (int)Math.Round(Clamp01(charge) * 255);
        public static double CodeCharge(int code) => (code & 255) / 255.0;

        public static Cue PedalCue(int phase, double charge) =>
            phase == PedalUpdraft ? Cue.Go : phase == PedalWarn ? Cue.Warn : phase == PedalCool ? Cue.Stop : charge > 0 ? Cue.Warn : Cue.Off;

        // ------------------------------------------------------------------ ④ the book's leaves

        // Whoever steps on a leaf's clasp sets it off: Warn LeafWarnSeconds, then it flips over the gutter in LeafFlipSeconds
        // (its solid gone while it swings) - everyone on it is thrown over the gutter onto the north page, the further from
        // the hinge the further on (FlingNear .. FlingFar past the lip) - and slaps down: whoever stands on the north page
        // within SwatDeep of the lip under it is knocked down. It lies over the gutter LeafHoldSeconds as a bridge
        // (LeafBridgeDegrees, its last LeafHoldWarn blinking) that anyone may run up; then it swings back in
        // LeafReturnSeconds (solid gone: whoever is on it over the gutter falls in) and rests LeafCoolSeconds.
        // (Spec: Telegraph 0.6, Flip 0.45 s to 172 degrees, launch (0, 8.8, 6.8) at 0.15 s, swat (0, 3.5, 9.5) at
        // 0.40 .. 0.45 s, BridgeHold 3 s, Return 1.2 s. The swat here knocks down rather than throwing the waiter 9.5 m/s
        // on, which would reward standing in the way.)
        public const int LeafIdle = 0, LeafWarn = 1, LeafFlip = 2, LeafHold = 3, LeafReturn = 4, LeafCool = 5;
        public const double LeafWarnSeconds = .6, LeafFlipSeconds = .45, LeafHoldSeconds = 3, LeafHoldWarn = 1, LeafReturnSeconds = 1.2, LeafCoolSeconds = .5,
                            FlingNear = 2.5, FlingFar = 6.5, FlingClearance = 1, SwatDeep = 2, SwatPush = 2, SwatUp = 2.5, SwatDown = 1.4;

        public static double LeafPhaseSeconds(int phase) =>
            phase == LeafWarn ? LeafWarnSeconds : phase == LeafFlip ? LeafFlipSeconds : phase == LeafHold ? LeafHoldSeconds
            : phase == LeafReturn ? LeafReturnSeconds : phase == LeafCool ? LeafCoolSeconds : double.PositiveInfinity;

        public static int LeafNext(int phase) => phase == LeafCool || phase == LeafIdle ? LeafIdle : phase + 1;

        // The bridge's slope: its underside lies on the north page's lip.
        public static double LeafBridgeDegrees => Math.Atan2(GutterRise, GutterZ1 - GutterZ0) * Rad;
        public static double LeafRest => 180 - LeafBridgeDegrees;

        // The leaf's turn about its hinge (+x), degrees: 0 lying on the south page, LeafRest lying over the gutter.
        public static double LeafAngle(int phase, double since)
        {
            switch (phase)
            {
                case LeafFlip: return LeafRest * Smooth(since / LeafFlipSeconds);
                case LeafHold: return LeafRest;
                case LeafReturn: return LeafRest * (1 - Smooth(since / LeafReturnSeconds));
                default: return 0;
            }
        }

        public static bool LeafSolid(int phase) => phase != LeafFlip && phase != LeafReturn;

        // Where on the north page a pawn thrown from z on a leaf comes down.
        public static double FlingZ(double z) => GutterZ1 + FlingNear + (FlingFar - FlingNear) * Clamp01((GutterZ0 - z) / LeafLong);

        // The leaf's far end as it lies over the gutter (z, the top of its far end).
        public static double LeafTipZ => GutterZ0 + LeafLong * Cos(LeafBridgeDegrees);
        public static double LeafTipTop => HingeY + LeafLong * Sin(LeafBridgeDegrees) + LeafThick / 2 / Cos(LeafBridgeDegrees);

        public static Cue LeafCue(int phase, double since) =>
            phase == LeafIdle ? Cue.Go : phase == LeafWarn ? Cue.Warn : phase == LeafHold ? (since >= LeafHoldSeconds - LeafHoldWarn ? Cue.Warn : Cue.Go) : Cue.Stop;

        // ------------------------------------------------------------------ ⑤ the bells and the glass

        // A bell hangs BellPivotOver over each bridge at RopeAlong; its rope reaches down to RopeLong under the pivot, its
        // grip (the last RopeGrip, GrabOnly) just over a pawn's head: one jumps for it. Whoever holds it swings it forward
        // (Swing, SwingOut in SwingOutSeconds); as it passes RingAngle the bell rings: a wave runs along the bridge from the
        // rope at WaveSpeed for WaveReach, knocking back whoever stands on the floor in its way (WaveTall: a jump or a dive
        // lets it pass; anyone hanging on the rope is in the air), and it breaks the glass when it reaches it. At the swing's
        // end whoever holds the rope is thrown on (FlingForward, FlingUp) through where the glass was. The rope swings back
        // (Back) and hangs still (Rest) until the glass is whole again; GlassOpen after it broke it is, its last GlassRegen
        // blinking. (Spec: ring at 20 degrees forward, wave 0.55 m tall at 14 m/s for 18 m, ground hit 9.5 m/s back,
        // glass broken 0.42 s after the ring, open 3.5 s, regen cue 0.5 s. Here the wave knocks back 6 m/s: at 9.5 a pawn
        // flew off the bridge's side; and the swing is the bell's own - the spec asked the ringer for v_fwd 5.5, which no
        // pawn runs. v2, 12-22: the glass is open 2 s, not 3.5 - at 3.5 the whole crowd waiting behind the rope ran through
        // on one ring (R1131's bots: 11 of 12 within a second of each other), and the spec's ringer was to take it all; now
        // he is thrown through, and only who waits between the rope and the glass and jumps the wave gets through with him.)
        public const int BellIdle = 0, BellSwing = 1, BellBack = 2, BellRest = 3;
        public const double BellPivotOver = 9.5, RopeLong = 8.4, RopeGrip = 1.6, RopeGripRadius = .45, SwingOut = 35, SwingOutSeconds = .9, RingAngle = 20,
                            SwingBackSeconds = 1.6, FlingForward = 5.5, FlingUp = 3, RingerUnder = .6,
                            WaveSpeed = 14, WaveReach = 18, WaveTall = .55, WaveBack = 6, WaveUp = 2, WaveDown = 1,
                            GlassOpen = 2, GlassRegen = .5, GlassTall = 4.5, GlassThick = .3;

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

        public static double BreakSince => RingSince + (GlassAlong - RopeAlong) / WaveSpeed;
        public static double WaveSeconds(int bridge) => Math.Min(WaveReach, BridgeRun(bridge) - RopeAlong) / WaveSpeed;
        public static double BellRestSeconds => Math.Max(.5, BreakSince + GlassOpen - SwingOutSeconds - SwingBackSeconds);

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

        public static bool GlassBroken(int phase, double since)
        {
            double c = BellCycle(phase, since);
            return c >= BreakSince && c < BreakSince + GlassOpen;
        }

        public static Cue GlassCue(int phase, double since)
        {
            if (!GlassBroken(phase, since)) return Cue.Stop;
            return BellCycle(phase, since) >= BreakSince + GlassOpen - GlassRegen ? Cue.Warn : Cue.Go;
        }

        public static Cue BellCue(int phase) => phase == BellIdle ? Cue.Go : phase == BellSwing ? Cue.Warn : Cue.Off;

        // How far along the bridge the wave's front is (s), or NaN when there is none.
        public static double WaveFront(int bridge, int phase, double since)
        {
            double c = BellCycle(phase, since) - RingSince;
            if (c < 0 || BellCycle(phase, since) < 0 || c > WaveSeconds(bridge)) return double.NaN;
            return RopeAlong + WaveSpeed * c;
        }

        // Where the ringer, let go at the swing's end with his hips RingerUnder the rope's foot, comes down: s along the
        // bridge and his fall speed then.
        public static double RingerLanding(int bridge, out double landS, out double fallSpeed)
        {
            RopeFootAt(SwingOut, out double ds, out double h);
            double s0 = RopeAlong + ds, h0 = h - RingerUnder, rise = (BridgeY1[bridge] - BridgeY0[bridge]) / BridgeRun(bridge), t = 0;
            while (t < 5)
            {
                t += .001;
                double hh = h0 + FlingUp * t - Gravity / 2 * t * t - rise * FlingForward * t;
                if (FlingUp - Gravity * t < 0 && hh <= PawnHips) break;
            }
            landS = s0 + FlingForward * t;
            fallSpeed = Gravity * t - FlingUp;
            return t;
        }

        // When the thrown ringer passes the glass, seconds since the swing began.
        public static double RingerAtGlass
        {
            get
            {
                RopeFootAt(SwingOut, out double ds, out _);
                return SwingOutSeconds + (GlassAlong - RopeAlong - ds) / FlingForward;
            }
        }

        // ------------------------------------------------------------------ ⑦ bridge 2's true bell (the catch-up)

        // Bridge 2 has three ropes side by side. The round's seed makes one the true bell's (TrueRope): it rings, its wave
        // runs, the glass breaks, its ringer is thrown through. The other two hang from cracked bells: the swing rings
        // nothing (no wave, the glass stays whole) and at its end throws whoever holds the rope back along the bridge
        // (FalseBack, FalseUp), down FalseDown. Nothing shows which is which until someone swings one: then its lamp stays
        // green (the true one) or red (cracked) for the round - the leaders find the true rope by trying, and whoever comes
        // after goes straight to the green one.
        public const double FalseBack = 4, FalseUp = 2.5, FalseDown = 1;
        const int RopeSalt = 0x5C4;

        // The seed's true rope of a bridge whose ropes are not all true (bridge 2).
        public static int TrueRope(int seed, int bridge) => (int)(Mix(seed, RopeSalt, bridge) % (uint)RopeCount(bridge));
        public static bool TrueBell(int seed, int bell) => AllTrue(BellBridge[bell]) || TrueRope(seed, BellBridge[bell]) == BellRope[bell];

        // A rope's lamp: bridge 1's two as BellCue; on bridge 2 blinking while swung, dark until first swung, then green or red.
        public static Cue RopeCue(int bell, int phase, bool tried, bool isTrue) =>
            AllTrue(BellBridge[bell]) ? BellCue(phase) : phase == BellSwing ? Cue.Warn : !tried ? Cue.Off : isTrue ? Cue.Go : Cue.Stop;

        // Where a cracked bell's ringer, thrown back at the swing's end, comes down: s along the bridge and his fall speed.
        public static double FalseLanding(int bridge, out double landS, out double fallSpeed)
        {
            RopeFootAt(SwingOut, out double ds, out double h);
            double s0 = RopeAlong + ds, h0 = h - RingerUnder, rise = (BridgeY1[bridge] - BridgeY0[bridge]) / BridgeRun(bridge), t = 0;
            while (t < 5)
            {
                t += .001;
                double hh = h0 + FalseUp * t - Gravity / 2 * t * t + rise * FalseBack * t;
                if (FalseUp - Gravity * t < 0 && hh <= PawnHips) break;
            }
            landS = s0 - FalseBack * t;
            fallSpeed = Gravity * t - FalseUp;
            return t;
        }

        // ------------------------------------------------------------------ ⑤ the organ's tune on the screen

        // The organ plays a processional on the clock: on each stage of the screen one lane's pipe speaks at a time, for
        // NoteSeconds, the lanes in the order of the stage's Tune, round and round every TunePeriod (stage 2 StageLag
        // behind), the same in every round and on every PC (nothing sent). A speaking pipe's breath blows from its mouth -
        // MouthY, a climbing pawn's hips as he passes it, GustHalf either way - out over GustReach in front of the face:
        // whoever clings there is blown off the wall (GustOut away from it, GustUp; no knockdown) and falls back, to the
        // page from stage 1 and onto the ledge from stage 2. NoteWarn before a pipe speaks its lamp blinks; between its
        // notes a lane is quiet TunePeriod - NoteSeconds, time to climb past its mouth if one starts as it falls silent. The
        // silent lanes at the face's ends never speak: safe, but one climber wide.
        public static readonly int[][] Tune = { new[] { 0, 3, 1, 4, 2 }, new[] { 4, 1, 3, 0, 2 } };
        public static readonly double[] MouthY = { 4.7, 9.7 }, StageLag = { 0, 2.5 };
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
        // (the ledge from stage 2, the page from stage 1), and how far out from the face he comes down.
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
    }
}
