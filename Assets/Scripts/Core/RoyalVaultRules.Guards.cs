using System;

namespace ChessFight.Network
{
    // R958 (the user, 2026-11-30, with a drawing of the coin field from above: "'금화 더미와 보석' 구간에서 침입자를 감지하고, 맵의
    // 양쪽 벽에 있는 경비원들(폰 캐릭터 모양) 이 총을 쏘는 장애물 시스템을 추가했으면 좋겠어. 내가 첨부한 이미지처럼 배치해줘.
    // 빨간원이 경비원들이고 파란색 선으로 표시한 범위가 각각의 경비원의 사거리라고 생각하면 돼"): six guards, three on each side
    // wall of the coin field, each watching its own lane's half of two rows - rows 1-2, 3-4 (its half of the rest pair) and 5-6;
    // row 7, J1 and the forecourt are nobody's, as drawn. A guard stands on a ledge up the wall a quarter of its far row's
    // diameter past that row's middle and looks back across its lane at the pawns coming on: seen from its shoulder its band is
    // a wedge from about straight across to about 50 deg back, the drawing's blue lines.
    //
    // StateDrivenMover: a guard turns to and shoots at the pawns it sees, which is no function of the shared clock. The
    // authority (offline, or the host: ObstacleClock.Authority) steps each guard (GuardStep) from the pawns in the coin field
    // and judges the hits; online the host sends every guard's state in the course state (ISectionNetPart, GuardNetBytes a
    // guard: GuardWrite, GuardRead) and the other PCs draw it. Only a watching guard's sweep (GuardGaze) is the clock's.
    //
    // A guard's round: Watch (its gun sweeping its band) -> Track (it has seen a pawn: GuardSpotSeconds turning to it, "!" and
    // its lamp blinking, then GuardAimSeconds of a red laser on the pawn's chest, following it) -> Lock (GuardLockSeconds: the
    // laser stops where the pawn was, the lamp steady red) -> the shot, at GuardShotSpeed from the muzzle through the locked
    // point and on (whoever it passes within GuardShotRadius of is knocked down GuardKnockdown s and pushed GuardPush m/s along
    // it, GuardLift up) -> Reload (GuardReloadSeconds watching no one) -> Watch. A pawn that moves about a metre aside while the
    // laser is locked is missed; one standing still - waiting for a gem - is hit. A guard follows one pawn at a time, the
    // nearest when it looks, and lets it go the moment it leaves its band. The authority leaves out of the guards' sight a pawn
    // just back at a checkpoint (CP1 is on the rest pair, inside the middle guards' bands) for GuardGraceSeconds.
    public static partial class RoyalVaultRules
    {
        public const int GuardCount = 6, GuardsPerWall = 3, GuardNetBytes = 4;
        // Where they stand (m): the ledge's top (the guard's feet) GuardLedgeY up the wall, GuardLedgeDeep out from it and
        // GuardLedgeHalf either way along it, GuardLedgeThick thick; the guard GuardInset in from the wall's face; the shoulder its
        // gun turns about GuardShoulderY over its feet and GuardShoulderIn nearer the hall's middle; the gun GuardBarrel long.
        // A band reaches GuardBandMargin past its rows' round edges along the lane, from GuardSeeY0 up to the ledge. The laser and
        // the shot go for a pawn's chest, GuardAimLift over its Position (the hips).
        public const double GuardLedgeY = 5, GuardLedgeDeep = 1.4, GuardLedgeHalf = 1.1, GuardLedgeThick = 0.3, GuardInset = 0.7,
                            GuardShoulderY = 1.2, GuardShoulderIn = 0.15, GuardBarrel = 0.9, GuardBandMargin = 0.4, GuardSeeY0 = -0.5,
                            GuardAimLift = 0.35;
        // The round (s): turning to a pawn seen, the laser on it, the laser locked, reloading after the shot. The shot (m/s, m):
        // its speed and how far it goes at most; a body within GuardShotRadius of its line is hit (GuardHitReach: from the
        // body's middle). The hit: pushed along the shot, lifted, knocked down. A pawn back at a checkpoint is left alone
        // GuardGraceSeconds. A watching guard sweeps its band every GuardSweepPeriod.
        public const double GuardSpotSeconds = 0.35, GuardAimSeconds = 0.85, GuardLockSeconds = 0.45, GuardReloadSeconds = 1.6,
                            GuardShotSpeed = 32, GuardShotReach = 24, GuardShotRadius = 0.45, GuardPush = 4, GuardLift = 1,
                            GuardKnockdown = 1.2, GuardGraceSeconds = 2, GuardSweepPeriod = 4.4;
        // The course state (GuardWrite): the phase and the time into it in GuardNetTick steps (a byte), then the gun's point as
        // three bytes of GuardNetStep from the guard - across the hall from 0, back down the course from GuardNetBack0, and the
        // height from GuardNetY0 (every point a guard sees fits: the Core test checks it).
        public const double GuardNetTick = 1.0 / 32, GuardNetStep = 0.06, GuardNetBack0 = -3, GuardNetY0 = -1;

        public static double GuardHitReach => GuardShotRadius + BodyHalf;
        // From the moment a guard sees a pawn to its shot.
        public static double GuardWarning => GuardSpotSeconds + GuardAimSeconds + GuardLockSeconds;

        // ------------------------------------------------------------------ where they stand and what they watch

        // Guards 0..2 stand on the west wall, 3..5 on the east; guard g's pair of rows, near and far (rows 1-2, 3-4, 5-6).
        public static int GuardSide(int g) => g < GuardsPerWall ? SideWest : SideEast;
        public static int GuardPair(int g) => g % GuardsPerWall;
        public static int GuardNearRow(int g) => 2 * GuardPair(g) + 1;
        public static int GuardFarRow(int g) => 2 * GuardPair(g) + 2;

        // The guard's feet (x, GuardLedgeY, z): GuardInset in from its wall, a quarter of its far row's diameter past that row's
        // middle (28.925, 42.325, 53.6625).
        public static double GuardX(int g) => GuardSide(g) * (HallX1 - GuardInset);
        public static double GuardZ(int g)
        {
            int k = GuardFarRow(g);
            return TowerZ(k) + TowerDiameter(k) / 4;
        }

        // The shoulder its gun turns about.
        public static double GuardPivotX(int g) => GuardX(g) - GuardSide(g) * GuardShoulderIn;
        public static double GuardPivotY => GuardLedgeY + GuardShoulderY;
        public static double GuardPivotZ(int g) => GuardZ(g);

        // Its band along the lane: its near row's near edge to its far row's far edge, GuardBandMargin more either way (18.45 ..
        // 30.6, 30.65 .. 44.6, 44.65 .. 55.15: they never overlap, and row 7 from 55.6 is outside them all).
        public static double GuardBandZ0(int g)
        {
            int k = GuardNearRow(g);
            return TowerZ(k) - TowerDiameter(k) / 2 - GuardBandMargin;
        }

        public static double GuardBandZ1(int g) => TowerFarZ(GuardFarRow(g)) + GuardBandMargin;

        // Whether guard g sees a point (section frame; a pawn's Position): on its side of the middle line out to its ledge's
        // inner edge, within its band along the course, from GuardSeeY0 up to its ledge. No line of sight: nothing in the coin
        // field hides a pawn from the walls.
        public static bool GuardSees(int g, double x, double y, double z) =>
            GuardSide(g) * x > 0 && GuardSide(g) * x <= HallX1 - GuardLedgeDeep && y >= GuardSeeY0 && y <= GuardLedgeY
            && z >= GuardBandZ0(g) && z <= GuardBandZ1(g);

        // The guard that sees a point, or -1 (one at most: the bands of a side never overlap).
        public static int GuardWatching(double x, double y, double z)
        {
            for (int g = 0; g < GuardCount; g++)
                if (GuardSees(g, x, y, z)) return g;
            return -1;
        }

        // How far back a point is from straight across, seen from guard g's shoulder (deg; 0 straight across the hall, positive
        // back down the course): the drawing's wedge runs from about 0 to about 50.
        public static double GuardBearing(int g, double x, double z) =>
            Math.Atan2(GuardPivotZ(g) - z, GuardSide(g) * (GuardPivotX(g) - x)) * 180 / Math.PI;

        // A watching guard's gun: on its lane's line, from its band's far end back to its near end and on again every
        // GuardSweepPeriod (the guards a sixth of it apart), a pawn's chest over the middle of its rows' tops. A look only.
        public static void GuardGaze(int g, double t, out double x, out double y, out double z)
        {
            double u = 0.5 - 0.5 * Math.Cos(2 * Math.PI * Wrap(t + g * GuardSweepPeriod / GuardCount, GuardSweepPeriod) / GuardSweepPeriod);
            x = GuardSide(g) * TowerLaneX;
            z = GuardBandZ1(g) + (GuardBandZ0(g) - GuardBandZ1(g)) * u;
            y = (TowerTop(GuardNearRow(g)) + TowerTop(GuardFarRow(g))) / 2 + 0.5 + GuardAimLift;
        }

        // ------------------------------------------------------------------ the round (the authority's)

        public enum GuardPhase { Watch, Track, Lock, Reload }

        // A guard's state: its phase, when the phase began (Reload: the moment of the shot), the pawn it follows (the
        // authority's own number for it; -1 when none, and always on a PC that only hears the host) and the point its gun is on -
        // Track: the pawn's chest now; Lock and Reload: where the laser locked, which the shot goes through.
        public struct GuardState
        {
            public GuardPhase Phase;
            public double Since, AimX, AimY, AimZ;
            public int Target;

            public static GuardState Idle(double now) => new GuardState { Phase = GuardPhase.Watch, Since = now, Target = -1 };
        }

        // A pawn the authority shows the guards: its number (the same pawn the same number, step after step) and its Position
        // (section frame). The authority leaves out those not to be shot: a network puppet, one back at a checkpoint less than
        // GuardGraceSeconds ago.
        public struct GuardPawn
        {
            public int Id;
            public double X, Y, Z;

            public GuardPawn(int id, double x, double y, double z)
            {
                Id = id;
                X = x;
                Y = y;
                Z = z;
            }
        }

        // The time tests below allow for a Unix-scale clock's rounding.
        const double GuardEps = 1e-6;

        // One step of guard g at `now` (the authority's physics step). From Track it locks once GuardSpotSeconds +
        // GuardAimSeconds have passed since it saw the pawn; from Lock it fires GuardLockSeconds on (Reload's Since is that
        // moment, exactly); a guard back to Watch looks again at once.
        public static void GuardStep(int g, ref GuardState s, double now, GuardPawn[] pawns, int count)
        {
            switch (s.Phase)
            {
                case GuardPhase.Track:
                {
                    int at = GuardFind(g, s.Target, pawns, count);
                    if (at < 0)
                    {
                        s = GuardState.Idle(now);
                        goto case GuardPhase.Watch;
                    }
                    GuardFollow(ref s, pawns[at]);
                    if (now - s.Since >= GuardSpotSeconds + GuardAimSeconds - GuardEps)
                    {
                        s.Phase = GuardPhase.Lock;
                        s.Since = now;
                    }
                    return;
                }
                case GuardPhase.Lock:
                    if (now - s.Since >= GuardLockSeconds - GuardEps)
                    {
                        s.Phase = GuardPhase.Reload;
                        s.Since += GuardLockSeconds;
                        s.Target = -1;
                    }
                    return;
                case GuardPhase.Reload:
                    if (now - s.Since < GuardReloadSeconds - GuardEps) return;
                    s = GuardState.Idle(now);
                    goto case GuardPhase.Watch;
                case GuardPhase.Watch:
                default:
                {
                    // Watch: the nearest pawn it sees (across the floor from its shoulder; the lower number if two are as near).
                    int pick = -1;
                    double best = double.MaxValue;
                    for (int i = 0; i < count; i++)
                    {
                        var p = pawns[i];
                        if (!GuardSees(g, p.X, p.Y, p.Z)) continue;
                        double d = Hyp(p.X - GuardPivotX(g), p.Z - GuardPivotZ(g));
                        if (d < best - 1e-9 || (d <= best + 1e-9 && pick >= 0 && p.Id < pawns[pick].Id))
                        {
                            best = d;
                            pick = i;
                        }
                    }
                    if (pick < 0) return;
                    s.Phase = GuardPhase.Track;
                    s.Since = now;
                    s.Target = pawns[pick].Id;
                    GuardFollow(ref s, pawns[pick]);
                    return;
                }
            }
        }

        // The pawn with that number if the guard still sees it, or -1.
        static int GuardFind(int g, int id, GuardPawn[] pawns, int count)
        {
            for (int i = 0; i < count; i++)
                if (pawns[i].Id == id) return GuardSees(g, pawns[i].X, pawns[i].Y, pawns[i].Z) ? i : -1;
            return -1;
        }

        static void GuardFollow(ref GuardState s, GuardPawn p)
        {
            s.AimX = p.X;
            s.AimY = p.Y + GuardAimLift;
            s.AimZ = p.Z;
        }

        // When the guard fires (Track and Lock: if it keeps the pawn; Reload: when it did; NaN while it watches).
        public static double GuardFireAt(GuardState s) =>
            s.Phase == GuardPhase.Track ? s.Since + GuardWarning
            : s.Phase == GuardPhase.Lock ? s.Since + GuardLockSeconds
            : s.Phase == GuardPhase.Reload ? s.Since : double.NaN;

        // The cues. Its lamp: blinking red while it turns to a pawn and aims, steady red while the laser is locked, dark
        // otherwise. The "!" over its head while it turns to a pawn it has just seen; the laser from then until the shot.
        public static Cue GuardCue(GuardState s) =>
            s.Phase == GuardPhase.Track ? Cue.Warn : s.Phase == GuardPhase.Lock ? Cue.Stop : Cue.Off;

        public static bool GuardSpotting(GuardState s, double t) => s.Phase == GuardPhase.Track && t - s.Since < GuardSpotSeconds;

        public static bool GuardLaser(GuardState s, double t) =>
            s.Phase == GuardPhase.Lock || (s.Phase == GuardPhase.Track && t - s.Since >= GuardSpotSeconds);

        // ------------------------------------------------------------------ the shot

        // The muzzle when the gun is on (ax, ay, az): GuardBarrel from the shoulder toward it.
        public static void GuardMuzzle(int g, double ax, double ay, double az, out double x, out double y, out double z)
        {
            double px = GuardPivotX(g), py = GuardPivotY, pz = GuardPivotZ(g);
            double dx = ax - px, dy = ay - py, dz = az - pz, l = Math.Sqrt(dx * dx + dy * dy + dz * dz);
            if (l < 1e-9)
            {
                x = px;
                y = py;
                z = pz;
                return;
            }
            x = px + dx / l * GuardBarrel;
            y = py + dy / l * GuardBarrel;
            z = pz + dz / l * GuardBarrel;
        }

        // The shot's line: from the muzzle (x, y, z) along the unit (dx, dy, dz) toward the locked point.
        public static void GuardShotLine(int g, GuardState s, out double x, out double y, out double z, out double dx, out double dy, out double dz)
        {
            GuardMuzzle(g, s.AimX, s.AimY, s.AimZ, out x, out y, out z);
            dx = s.AimX - x;
            dy = s.AimY - y;
            dz = s.AimZ - z;
            double l = Math.Sqrt(dx * dx + dy * dy + dz * dz);
            if (l < 1e-9)
            {
                dx = -GuardSide(g);
                dy = dz = 0;
                return;
            }
            dx /= l;
            dy /= l;
            dz /= l;
        }

        // How far the shot has gone at t (0 before it is fired, GuardShotReach at most): Reload only.
        public static double GuardShotGone(GuardState s, double t) =>
            s.Phase != GuardPhase.Reload ? 0 : Math.Max(0, Math.Min(GuardShotReach, (t - s.Since) * GuardShotSpeed));

        // Where the shot is at t, if it is in flight (Reload, from its moment until it has gone GuardShotReach; the authority's
        // PC also ends it at the first still solid it meets).
        public static bool GuardShotAt(int g, GuardState s, double t, out double x, out double y, out double z)
        {
            GuardShotLine(g, s, out x, out y, out z, out double dx, out double dy, out double dz);
            if (s.Phase != GuardPhase.Reload || t < s.Since - GuardEps || (t - s.Since) * GuardShotSpeed > GuardShotReach) return false;
            double gone = GuardShotGone(s, t);
            x += dx * gone;
            y += dy * gone;
            z += dz * gone;
            return true;
        }

        // Whether the shot passes a body's middle (x, y, z) within GuardHitReach between t0 and t1 (the authority judges the
        // hits with physics, the shot's capsule against the bodies' colliders; the tests and the bots ask this).
        public static bool GuardShotPasses(int g, GuardState s, double t0, double t1, double x, double y, double z)
        {
            if (s.Phase != GuardPhase.Reload || t1 < s.Since) return false;
            GuardShotLine(g, s, out double mx, out double my, out double mz, out double dx, out double dy, out double dz);
            double a = GuardShotGone(s, Math.Max(t0, s.Since)), b = GuardShotGone(s, t1);
            if (b <= a) return false;
            double along = Math.Max(a, Math.Min(b, (x - mx) * dx + (y - my) * dy + (z - mz) * dz));
            double cx = mx + dx * along - x, cy = my + dy * along - y, cz = mz + dz * along - z;
            return cx * cx + cy * cy + cz * cz <= GuardHitReach * GuardHitReach;
        }

        // The push a hit gives, along the shot across the floor (a unit; GuardPush times it, GuardLift up).
        public static void GuardPushWay(int g, GuardState s, out double x, out double z)
        {
            GuardShotLine(g, s, out _, out _, out _, out double dx, out _, out double dz);
            double l = Hyp(dx, dz);
            if (l < 1e-9)
            {
                x = -GuardSide(g);
                z = 0;
                return;
            }
            x = dx / l;
            z = dz / l;
        }

        // ------------------------------------------------------------------ the course state (online)

        // Guard g's state at `now` in GuardNetBytes: the phase in the top two bits and the time into it (GuardNetTick steps, 63 at
        // most) in the rest of a byte, then the gun's point across, back and up (GuardNetStep steps).
        public static void GuardWrite(ref NetBlock block, int g, GuardState s, double now)
        {
            int ticks = (int)Math.Floor(Math.Max(0, now - s.Since) / GuardNetTick + 1e-6);
            block.U8(((int)s.Phase << 6) | Math.Min(63, ticks));
            block.U8(GuardQuantize(GuardSide(g) * (GuardX(g) - s.AimX), 0));
            block.U8(GuardQuantize(GuardZ(g) - s.AimZ, GuardNetBack0));
            block.U8(GuardQuantize(s.AimY, GuardNetY0));
        }

        // What a PC that is not the host makes of it at `now`: the phase began half a step before the time written (no target).
        public static GuardState GuardRead(ref NetBlock block, int g, double now)
        {
            int head = block.ReadU8(), across = block.ReadU8(), back = block.ReadU8(), up = block.ReadU8();
            return new GuardState
            {
                Phase = (GuardPhase)((head >> 6) & 3),
                Since = now - ((head & 63) + 0.5) * GuardNetTick,
                Target = -1,
                AimX = GuardX(g) - GuardSide(g) * across * GuardNetStep,
                AimZ = GuardZ(g) - (GuardNetBack0 + back * GuardNetStep),
                AimY = GuardNetY0 + up * GuardNetStep,
            };
        }

        static int GuardQuantize(double v, double v0) => Math.Max(0, Math.Min(255, (int)Math.Round((v - v0) / GuardNetStep)));
    }
}
