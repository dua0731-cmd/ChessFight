using System;
using System.Collections.Generic;
using R = ChessFight.Network.RoyalVaultRules;

// A geometry-parameterised fork-2 model built from the Rules' device timing (every device function is a function of the clock
// alone; the layout only moves where the walks between them start and end). Ideal play as the Rules' fork models: wait at
// each device's line for its first fully safe start, walk straight between lines, choose the best file / row.
public class Geo
{
    public string Name = "R841";
    // J1 arrivals and the target (the runout's mouth).
    public double TargetX = 0, TargetZ = 121;
    // The walkway: its mouth on J1's north edge (x WalkX0..WalkX1 at WalkZ0); the hammers' axles AxleOffset[i] past the mouth.
    public double WalkX0 = -14, WalkX1 = -8, WalkZ0 = 58.7;
    public double LandingDeep = 6;            // the landing's length (the climb face at WalkZ0 + walkway length + LandingDeep)
    public double WalkLen = 22.3;             // mouth to the landing's south edge
    // The roof, in the face's frame: the face's x = the walkway's; V1's ledge west of the cabinet as R841.
    // RoofMirror: the ledge on the walkway's east side and the drawers sweeping east (false: R841, west).
    public bool RoofMirror = false;
    // The drop opening's x range in the world and the drop's landing z (V2's north edge).
    public double DropX0 = -16, DropX1 = -10;
    public double RoofShift = 0;              // the whole roof (V1, V2, drop) moved along z by this (positive: north)
    public double V2Long = 5.15;              // V2 from the hop to its north edge (103.85..109)
    // Extra walking on the roof (an L-turn etc.): metres added between the drawers and the drop.
    public double RoofExtra = 0, RoofExtraBefore = 0;
    // The safe side: the bridge mouth on J1's east edge (x BridgeX0, z BridgeZ0..BridgeZ1), its belt length, the court.
    public double BridgeX0 = 8, BridgeZ0 = 50.7, BridgeZ1 = 53.7, BridgeLen = 6;
    public double CourtX0 = 14, CourtX1 = 22;
    public double PressZShift = 0;            // the press band and everything after it moved along z (0: R841)
    public double StripLen = 24;              // the strip's length (z 67..91 in R841)
    // After the strip: landing 2 then stair 2 straight on; then an optional turn; then the stair's top at (StairTopX, StairTopZ).
    public double Landing2Deep = 4, Stair2Run = 6, Stair2Rise = 2;
    public double StairTopX0 = 12, StairTopX1 = 24;   // stair 2's top edge x range at its top z
    public double SafeExtra = 0;              // extra metres walked on the safe side (a turning stair, a gallery)
    public double SafeExtraBelt = 0;          // of SafeExtra, metres on a backward belt at BeltExtraSpeed (m/s, negative)
    public double BeltExtraSpeed = -1.0;
    // A wall the terrace walk must go round (risky side: e.g. the balcony): via point, or NaN.
    public double RiskyViaX = double.NaN, RiskyViaZ = double.NaN;
    public double SafeViaX = double.NaN, SafeViaZ = double.NaN;
    // A roof-drawer sweep respawns at CP3 (the climb landing: climb again) instead of CP4 (the apron).
    public bool SweepToCP3 = false;
    // Blind-runner knobs: how far a hammer knockdown slides a pawn back (m).
    public double HammerPushBack = 1.0;
    // The roof drawers' pitch (R841 4.2): drawer k at DrawerZ[0] + k x pitch in the roof's frame; the roof (V2, the drop) moves
    // north by the extra length.
    public double DrawerPitch = 4.2;
    public Geo Clone() => (Geo)MemberwiseClone();
}

public static class Model
{
    public static double Hyp(double a, double b) => Math.Sqrt(a * a + b * b);
    static double Clamp(double x, double a, double b) => x < a ? a : x > b ? b : x;

    // Relative device lines (R841 numbers, measured from the walkway's mouth z 58.7).
    public static double Z1a(Geo g) => g.WalkZ0 + (R.HammerAxleZ[0] - R.HammerZoneHalf - R.WalkZ0);
    public static double Z2b(Geo g) => g.WalkZ0 + (R.HammerAxleZ[1] + R.HammerZoneHalf - R.WalkZ0);
    public static double FaceZ(Geo g) => g.WalkZ0 + g.WalkLen + g.LandingDeep;

    public struct Parts
    {
        public double J1, Walk, Wait, Climb, Belt, Terrace, Total, WH1, WH2, WC, WD, WP, WS;
        public string Row;
    }

    // The best way from a to b through a mouth segment (x m0..m1 at z mz): straight if it crosses the mouth, else via its nearer end.
    public static double ViaMouth(double ax, double az, double bx, double bz, double m0, double m1, double mz)
    {
        double best = double.MaxValue;
        for (int k = 0; k <= 60; k++)
        {
            double xm = m0 + (m1 - m0) * k / 60.0;
            best = Math.Min(best, Hyp(xm - ax, mz - az) + Hyp(bx - xm, bz - mz));
        }
        return best;
    }

    public static double Risky(Geo g, double ax, double az, double t0, double v, R.Mishap mishap, out Parts p)
    {
        p = new Parts();
        double t = t0, zone = R.HammerZoneHalf;
        // 1. J1 to the hammer-1 line on the walkway, at the x the climb will want (the face's middle file) clamped to the walkway.
        double x0 = g.WalkX0 + R.BodyHalf, x1 = g.WalkX1 - R.BodyHalf, mid = (g.WalkX0 + g.WalkX1) / 2;
        double xh = Clamp(ax, x0, x1);
        double z1a = Z1a(g), d = ViaMouth(ax, az, xh, z1a, x0, x1, g.WalkZ0);
        t += d / v;
        p.J1 = d;
        // 2. The hammers (the Rules' ideal play; same phase).
        double z = z1a, walk = 0;
        for (int i = 0; i < R.HammerAxleZ.Length; i++)
        {
            double line = g.WalkZ0 + (R.HammerAxleZ[i] - R.WalkZ0) - zone, cross = 2 * zone / v;
            t += (line - z) / v;
            walk += line - z;
            if (mishap == R.Mishap.HammerKnockdown && i == 0) t += R.HammerClearFor(0, t) + R.HammerKnockdown + R.GetUpSeconds;
            double hw = t;
            for (int n = 0; n < 1000 && R.HammerClearFor(i, t) < cross; n++) t += 0.01;
            if (i == 0) p.WH1 = t - hw; else p.WH2 = t - hw;
            t += cross;
            walk += 2 * zone;
            z = line + 2 * zone;
        }
        // 3. Across the landing to the file that lets a pawn up soonest, the climb.
        double faceZ = FaceZ(g), stand = faceZ - (R.FaceZ - R.ClimbStandZ), best = double.MaxValue, fileX = mid, bestWalk = 0;
        for (int k = 0; k < R.ClimbFiles; k++)
        {
            double fx = g.WalkX0 + R.ClimbFileWide * (k + .5), w = Hyp(fx - xh, stand - z), s = t + w / v;
            for (int n = 0; n < 1000 && !R.ClimbSafeToLatch(k, s, 1); n++) s += 0.01;
            if (s < best) { best = s; fileX = fx; bestWalk = w; }
        }
        walk += bestWalk;
        p.WC = best - (t + bestWalk / v);
        double climb = R.ClimbSeconds(R.FaceTop - R.FaceFoot, 1);
        t = best + climb;
        p.Climb = climb;
        // 4. The apron to the ledge's first drawer line, the ledge (the Rules' shelf walk, in the face's frame).
        double shelfX = g.RoofMirror ? g.WalkX1 + (R.WalkX0 - R.ShelfX) : g.WalkX0 + (R.ShelfX - R.WalkX0);   // -14 in R841
        double sh = faceZ - R.FaceZ + g.RoofShift, wait = R.DrawerZ[0] - R.DrawerLong / 2 - R.BodyHalf - 0.05;
        double a = Hyp(shelfX - fileX, (wait + sh) - (faceZ + R.BodyHalf)) + g.RoofExtraBefore;
        t += a / v;
        walk += a;
        z = wait;
        if (mishap == R.Mishap.DrawerSweep)
        {
            double hit = DrawerHitPhase(0, R.ShelfX), u = R.Wrap(t + R.DrawerPhase[0], R.DrawerCycle);
            t += u <= hit ? hit - u : R.DrawerCycle - u + hit;
            t += R.DrawerRest + R.DrawerOutSeconds - hit + R.FallSeconds(R.Roof - R.KillY1) + R.KillRespawnSeconds;
            if (!g.SweepToCP3)
                // back from CP4 (the apron's middle) to the drawer's wait line, in the roof's own frame
                t += Hyp(R.ShelfX - R.CheckpointX[4], wait - R.CheckpointZ[4]) / v;
            else
            {
                // respawned on CP3 (the landing's middle): to a file, climb again, the apron to the wait line
                double lz = faceZ - g.LandingDeep / 2, best2 = double.MaxValue, fx2 = mid;
                for (int k = 0; k < R.ClimbFiles; k++)
                {
                    double fx = g.WalkX0 + R.ClimbFileWide * (k + .5), s2 = t + Hyp(fx - mid, stand - lz) / v;
                    for (int n = 0; n < 1000 && !R.ClimbSafeToLatch(k, s2, 1); n++) s2 += 0.01;
                    if (s2 < best2) { best2 = s2; fx2 = fx; }
                }
                t = best2 + climb + (Hyp(shelfX - fx2, (wait + sh) - (faceZ + R.BodyHalf)) + g.RoofExtraBefore) / v;
            }
        }
        double before = t;
        double zAfter = z;
        t = ShelfWalk(t, v, ref zAfter, g.DrawerPitch);
        p.WD = t - before - (zAfter - z) / v;
        walk += zAfter - z;
        z = zAfter;
        // 5. Over the hop and V2 to the drop opening's best point, the drop, the terrace to the target.
        double v2z1 = R.V2Z1 + sh + 2 * (g.DrawerPitch - 4.2), fall = R.FallSeconds(R.RoofHigh - R.Terrace);
        double bestEnd = double.MaxValue, bestRoof = 0, bestTer = 0;
        for (int k = 0; k <= 40; k++)
        {
            double xd = g.DropX0 + R.BodyHalf + (g.DropX1 - g.DropX0 - 2 * R.BodyHalf) * k / 40.0;
            double roof = Hyp(xd - shelfX, v2z1 - (z + sh)) + g.RoofExtra;   // z is in the roof's frame (behind the last drawer)
            double land = v2z1 + v * fall;   // carried on during the fall
            double ter = double.IsNaN(g.RiskyViaX) ? Hyp(g.TargetX - xd, g.TargetZ - land)
                       : Hyp(g.RiskyViaX - xd, g.RiskyViaZ - land) + Hyp(g.TargetX - g.RiskyViaX, g.TargetZ - g.RiskyViaZ);
            double e = (roof + ter) / v;
            if (e < bestEnd) { bestEnd = e; bestRoof = roof; bestTer = ter; }
        }
        t += bestEnd + fall;
        walk += bestRoof;
        p.Terrace = bestTer;
        p.Walk = walk;
        p.Total = t - t0;
        p.Wait = p.Total - (p.J1 + walk + bestTer) / v - climb - fall;
        return p.Total;
    }

    static double DrawerHitPhase(int i, double x)
    {
        for (double u = R.DrawerRest; u < R.DrawerRest + R.DrawerOutSeconds; u += 0.001)
            if (R.ShelfX1 - R.DrawerTravel * ChessFight.Network.SortingYardRules.Profile(u - R.DrawerRest, R.DrawerOutSeconds, R.DrawerRamp) - R.DrawerShellBeyond < x + R.BodyHalf) return u;
        return R.DrawerRest + R.DrawerOutSeconds;
    }

    // The Rules' shelf walk (R841), in the ledge's own frame (z from DrawerZ).
    public static double DZ(int i, double pitch) => R.DrawerZ[0] + i * pitch;

    public static double ShelfWalk(double t, double v, ref double z, double pitch = 4.2)
    {
        for (int i = 0; i < R.DrawerZ.Length; i++)
        {
            double back = DZ(i, pitch) + R.DrawerLong / 2 + R.BodyHalf, line = DZ(i, pitch) - R.DrawerLong / 2 - R.BodyHalf - 0.05;
            if (z < line) { t += (line - z) / v; z = line; }
            for (int k = 0; k < 2000 && !ShelfPassClear(i, t, z, back, v, pitch); k++) t += 0.01;
            t += (back - z) / v;
            z = back;
        }
        return t;
    }

    static bool ShelfPassClear(int i, double t, double z, double back, double v, double pitch)
    {
        double front = DZ(i, pitch) - R.DrawerLong / 2 - R.BodyHalf;
        for (double s = 0; z + v * s < back; s += 0.01) if (z + v * s > front && R.DrawerReachX(i, t + s) < R.ShelfX + R.BodyHalf) return false;
        return true;
    }

    public static double Safe(Geo g, double ax, double az, double t0, double v, out Parts p)
    {
        p = new Parts();
        // 1. J1 to the bridge's mouth at the z that suits (its middle third), the bridge against its belt.
        double zb0 = g.BridgeZ0 + R.BodyHalf, zb1 = g.BridgeZ1 - R.BodyHalf, zb = Clamp(az, zb0, zb1);
        double j1 = Hyp(g.BridgeX0 - ax, zb - az);
        double t = t0 + j1 / v;
        p.J1 = j1;
        double ride = R.BeltRideSeconds(R.BeltBridge, t, v, g.BridgeLen);
        t += ride;
        p.Belt = ride - g.BridgeLen / v;
        double bx1 = g.BridgeX0 + g.BridgeLen;
        double shift = g.PressZShift;
        double waitZ = R.PressBandZ0 - R.BodyHalf + shift, cross = (R.PressBandZ1 - R.PressBandZ0) / v, best = double.MaxValue;
        double walkBest = 0;
        string rowBest = "";
        double courtDx = g.CourtX0 - R.CourtX0;   // the court moved along x
        for (int row = 0; row < 2; row++)
        {
            double rx = R.StripRowX(row) + courtDx;
            double w = Hyp(rx - bx1, waitZ - zb), s = t + w / v;
            double s0 = s;
            for (int n = 0; n < 1000 && !R.PressSafeToCross(s, cross); n++) s += 0.01;
            double wp = s - s0;
            double w2 = (R.StripZ0 + shift) - waitZ;
            int endRow;
            double sw = StripWalk(s + w2 / v, v, row, g.StripLen, out endRow, out double stripWalked);
            double ex = R.StripRowX(endRow) + courtDx, ez = R.StripZ0 + shift + g.StripLen;
            // landing 2 and stair 2 straight on (as R841), then any extra, then the stair top's nearest point to the target.
            double topZ = ez + g.Landing2Deep + g.Stair2Run;
            double run = Math.Sqrt(g.Landing2Deep * g.Landing2Deep + 0) + Math.Sqrt(g.Stair2Run * g.Stair2Run + g.Stair2Rise * g.Stair2Rise);
            // the best point on the stair's top edge, then the terrace
            double endBest = double.MaxValue, terBest = 0, upBest = 0;
            for (int k = 0; k <= 40; k++)
            {
                double xt = g.StairTopX0 + R.BodyHalf + (g.StairTopX1 - g.StairTopX0 - 2 * R.BodyHalf) * k / 40.0;
                // diagonal across landing 2 and the stair: the flat offset spread over the run
                double up = Math.Sqrt(Math.Pow(xt - ex, 2) + Math.Pow(g.Landing2Deep + g.Stair2Run, 2) + g.Stair2Rise * g.Stair2Rise);
                double ter = double.IsNaN(g.SafeViaX) ? Hyp(g.TargetX - xt, g.TargetZ - topZ)
                           : Hyp(g.SafeViaX - xt, g.SafeViaZ - topZ) + Hyp(g.TargetX - g.SafeViaX, g.TargetZ - g.SafeViaZ);
                if ((up + ter) < endBest) { endBest = up + ter; terBest = ter; upBest = up; }
            }
            double extra = g.SafeExtra / v;
            if (g.SafeExtraBelt > 0) extra = (g.SafeExtra - g.SafeExtraBelt) / v + g.SafeExtraBelt / (v + g.BeltExtraSpeed);
            double end = sw + extra + endBest / v;
            if (end < best)
            {
                best = end;
                walkBest = g.BridgeLen + w + w2 + stripWalked + upBest + g.SafeExtra;
                p.Terrace = terBest;
                rowBest = row + "->" + endRow;
                p.WP = wp;
                p.WS = (sw - (s + w2 / v)) - g.StripLen / v;
            }
        }
        p.Walk = walkBest;
        p.Row = rowBest;
        p.Total = best - t0;
        p.Wait = p.Total - (p.J1 + walkBest + p.Terrace) / v - p.Belt;
        return p.Total;
    }

    public static double StripRowX(int row) => R.StripRowX(row);

    // The Rules' strip walk (R841) for a strip of `len` metres; stripWalked is the metres walked (z gained plus the crossings).
    static double StripWalk(double t, double v, int row, double len, out int endRow, out double walked)
    {
        double z = 0, leave = 2 * R.BodyHalf / v, belt = R.StripBeltX1 - R.StripBeltX0, across = (belt + 2 * R.BodyHalf) / v;
        walked = 0;
        if (R.PlateFlatFor(row, t) <= leave + 0.05)
        {
            t += across;
            walked += belt + 2 * R.BodyHalf;
            row = 1 - row;
        }
        for (int n = 0; n < 50; n++)
        {
            double left = R.PlateFlatFor(row, t), need = (len - z) / v;
            if (left >= need) { endRow = row; walked += len - z; return t + need; }
            double go = Math.Max(0, left - leave - 0.05);
            t += go + across;
            walked += v * go + belt + 2 * R.BodyHalf;
            z += v * go + R.BeltSpeed(R.BeltStrip, t) * belt / v;
            row = 1 - row;
        }
        endRow = row;
        return t;
    }
}
