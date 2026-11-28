using System;
using R = ChessFight.Network.RoyalVaultRules;

// The blind runner (the Run bot): 2.5 m/s, never waits, never reads a cue; walks into every device as it comes and pays for it.
// A time-stepped walk (dt 0.01 s) through each device with the Rules' motion; the walks between devices as the ideal model's.
// Simplifications (stated in the proposal): a hammer knockdown lies HammerKnockdown + GetUpSeconds and slides HammerPushBack m
// back, with YardKit's 1.5 s chain grace (the head then only shoves it back ahead of itself); a climber punched in the band drops
// onto the landing and latches again 0.5 s after it lands; a roof drawer met while it holds out stops the runner at its side
// (it walks into the drawer's flank), one met on its out stroke sweeps it off the open edge (pit, respawn); the press crush or
// wave knocks it down 1.2 s and puts it 1 m outside the die (crush) or the band (wave) on the side its hips are on; on the
// leaf strip it walks its row's middle until the row tilts past PlateSlipAngle, slides onto the belt (0.7 s) and crosses it
// to the other row's middle (the belt carrying it back meanwhile).
public static class Blind
{
    const double Dt = 0.01, V = R.RunSpeed;

    // Whether hammer i's head (its box HammerInner..HammerOuter out from the axle, HammerAlong wide, the hit shell 0.15 m round
    // it) touches a standing body (z +- BodyHalf, 0..HammerBodyTop over the floor) with its hips at z (the Rules' frame).
    public static bool HeadHits(int i, double t, double z)
    {
        double th = R.HammerAngle(i, t) * Math.PI / 180, sn = Math.Sin(th), cs = Math.Cos(th);
        double r0 = R.HammerInner - .15, r1 = R.HammerOuter + .15, sHalf = R.HammerAlong / 2 + .15;
        for (int a = 0; a <= 4; a++)
            for (int b = -1; b <= 1; b++)
            {
                double dz = z + b * R.BodyHalf - R.HammerAxleZ[i], dy = R.HammerBodyTop * a / 4.0 - R.HammerAxleAbove;
                double r = -dz * sn - dy * cs, s = -dz * cs + dy * sn;
                if (r >= r0 && r <= r1 && Math.Abs(s) <= sHalf) return true;
            }
        return false;
    }

    // The respawn's spread (the fall, the checkpoint's six spots, the walk off it): a uniform 0..1 s, seeded by the start.
    static double Spread(ref uint seed)
    {
        seed = seed * 1664525u + 1013904223u;
        return (seed >> 8) / 16777216.0;
    }

    public struct Stats
    {
        public double Total;
        public int HammerDowns, Punches, Sweeps, PressDowns, Slides;
    }

    // ------------------------------------------------------------------ risky

    public static double Risky(Geo g, double ax, double az, double t0, out Stats st)
    {
        st = new Stats();
        uint seed = (uint)(Math.Abs(t0 * 1000) % 4000000000.0) + 17u;
        double x0 = g.WalkX0 + R.BodyHalf, x1 = g.WalkX1 - R.BodyHalf, mid = (g.WalkX0 + g.WalkX1) / 2;
        double xh = Math.Max(x0, Math.Min(x1, ax));
        double z1a = Model.Z1a(g), t = t0 + Model.ViaMouth(ax, az, xh, z1a, x0, x1, g.WalkZ0) / V;
        // The hammers: walk from zone 1's line to zone 2's end in the Rules' frame (z - WalkZ0 + R.WalkZ0).
        double off = R.WalkZ0 - g.WalkZ0;
        double z = z1a + off, end = Model.Z2b(g) + off, graceTo = -1;
        int guard = 0;
        while (z < end && guard++ < 200000)
        {
            bool hit = false;
            for (int i = 0; i < R.HammerAxleZ.Length; i++)
            {
                if (!R.HammerAtBody(i, t)) continue;
                if (HeadHits(i, t, z) && t >= graceTo)
                {
                    // knocked down (the builder's YardImpact: let through the head for a whole pass, 2.04 s, cooldown 3 s)
                    st.HammerDowns++;
                    double at = t;
                    t += R.HammerKnockdown + R.GetUpSeconds;
                    z = Math.Max(z1a + off - 1, z - g.HammerPushBack);
                    graceTo = at + 2 * R.HammerBodyHalfAngle / R.HammerDegreesPerSecond + .1;
                    hit = true;
                    break;
                }
            }
            if (!hit) z += V * Dt;
            t += Dt;
        }
        // The landing to the nearest file's foot, the climb (punched while its body is in the band as the drawer punches out).
        double faceZ = Model.FaceZ(g), stand = faceZ - (R.FaceZ - R.ClimbStandZ);
        int file = 0;
        double fileX = g.WalkX0 + R.ClimbFileWide * .5, bestD = double.MaxValue;
        for (int k = 0; k < R.ClimbFiles; k++)
        {
            double fx = g.WalkX0 + R.ClimbFileWide * (k + .5), d = Math.Abs(fx - xh);
            if (d < bestD) { bestD = d; file = k; fileX = fx; }
        }
        t += Model.Hyp(fileX - xh, stand - (end - off)) / V;
        double enter = R.ClimbBandEnters(1), leave = R.ClimbBandLeaves(1), climb = R.ClimbSeconds(R.FaceTop - R.FaceFoot, 1);
        for (int tries = 0; tries < 10; tries++)
        {
            if (st.Punches >= 3)
            {
                for (int n = 0; n < 1000 && !R.ClimbSafeToLatch(file, t, 1); n++) t += 0.01;
                t += climb;
                break;
            }
            double punchedAt = -1;
            for (double tau = enter; tau <= leave; tau += Dt) if (R.ClimbPunching(file, t + tau)) { punchedAt = tau; break; }
            if (punchedAt < 0) { t += climb; break; }
            st.Punches++;
            double h = R.ClimbUpSpeed * punchedAt;   // the feet over the landing
            t += punchedAt + R.FallSeconds(h) + 0.3 + 0.4 * Spread(ref seed);
        }
        // The apron to the ledge's middle line at the first drawer's line, then blind along it.
        double shelfX = g.RoofMirror ? g.WalkX1 + (R.WalkX0 - R.ShelfX) : g.WalkX0 + (R.ShelfX - R.WalkX0);
        double sh = faceZ - R.FaceZ + g.RoofShift, wait = R.DrawerZ[0] - R.DrawerLong / 2 - R.BodyHalf - 0.05;
        t += (Model.Hyp(shelfX - fileX, (wait + sh) - (faceZ + R.BodyHalf)) + g.RoofExtraBefore) / V;
        double zr = wait, zEnd = R.DrawerZ[R.DrawerZ.Length - 1] + R.DrawerLong / 2 + R.BodyHalf;
        guard = 0;
        while (zr < zEnd && guard++ < 200000)
        {
            if (st.Sweeps >= 2)
            {
                // the bot gives up being blind at a beat after 2 falls (RoyalVaultBotTest.GiveUp): the Jumper's ideal shelf walk
                double zz = zr;
                t = Model.ShelfWalk(t, V, ref zz, g.DrawerPitch);
                zr = zz;
                break;
            }
            bool blocked = false, swept = false;
            for (int i = 0; i < R.DrawerZ.Length; i++)
            {
                double span = R.DrawerLong / 2 + R.BodyHalf;
                double u = R.Wrap(t + R.DrawerPhase[i], R.DrawerCycle);
                bool outStroke = u >= R.DrawerRest && u < R.DrawerRest + R.DrawerOutSeconds;
                bool reaches = R.DrawerReachX(i, t) < R.ShelfX + R.BodyHalf;
                if (Math.Abs(zr - R.DrawerZ[i]) < span)
                {
                    if (reaches && outStroke) { swept = true; break; }
                    // inside the span while it holds out or goes in (it came in behind the face): carried on
                }
                else if (zr < R.DrawerZ[i] - span && zr + V * Dt >= R.DrawerZ[i] - span && R.DrawerFaceX(i, t) < R.ShelfX + R.BodyHalf)
                    blocked = true;   // walking into the out drawer's flank
            }
            if (swept)
            {
                st.Sweeps++;
                // carried to the end of the stroke, off the edge, down to the kill volume, respawned
                int i = 0;
                for (int k = 0; k < R.DrawerZ.Length; k++) if (Math.Abs(zr - R.DrawerZ[k]) < R.DrawerLong / 2 + R.BodyHalf) i = k;
                double u = R.Wrap(t + R.DrawerPhase[i], R.DrawerCycle);
                t += Math.Max(0, R.DrawerRest + R.DrawerOutSeconds - u) + R.FallSeconds(R.Roof - R.KillY1) + R.KillRespawnSeconds + 2 * Spread(ref seed);
                if (!g.SweepToCP3)
                {
                    t += Model.Hyp(R.ShelfX - R.CheckpointX[4], wait - R.CheckpointZ[4]) / V;
                }
                else
                {
                    // CP3: to the nearest file, climb (blind again), the apron
                    // respawned on one of CP3's spots across the landing: the file nearest to it
                    double lz = faceZ - g.LandingDeep / 2, spot = g.WalkX0 + .5 + (g.WalkX1 - g.WalkX0 - 1) * Spread(ref seed);
                    file = Math.Min(R.ClimbFiles - 1, (int)Math.Floor((spot - g.WalkX0) / R.ClimbFileWide));
                    fileX = g.WalkX0 + R.ClimbFileWide * (file + .5);
                    t += Model.Hyp(fileX - spot, stand - lz) / V + Spread(ref seed);
                    for (int tries = 0; tries < 10; tries++)
                    {
                        if (st.Punches >= 3)
                        {
                            for (int n = 0; n < 1000 && !R.ClimbSafeToLatch(file, t, 1); n++) t += 0.01;
                            t += climb;
                            break;
                        }
                        double punchedAt = -1;
                        for (double tau = enter; tau <= leave; tau += Dt) if (R.ClimbPunching(file, t + tau)) { punchedAt = tau; break; }
                        if (punchedAt < 0) { t += climb; break; }
                        st.Punches++;
                        t += punchedAt + R.FallSeconds(R.ClimbUpSpeed * punchedAt) + 0.3 + 0.4 * Spread(ref seed);
                    }
                    t += (Model.Hyp(shelfX - fileX, (wait + sh) - (faceZ + R.BodyHalf)) + g.RoofExtraBefore) / V;
                }
                zr = wait;
                continue;
            }
            if (!blocked) zr += V * Dt;
            t += Dt;
        }
        // Over the hop and V2 to the drop opening's best point, the drop, the terrace (as the ideal model).
        double v2z1 = R.V2Z1 + sh, fall = R.FallSeconds(R.RoofHigh - R.Terrace), bestEnd = double.MaxValue;
        for (int k = 0; k <= 40; k++)
        {
            double xd = g.DropX0 + R.BodyHalf + (g.DropX1 - g.DropX0 - 2 * R.BodyHalf) * k / 40.0;
            double roof = Model.Hyp(xd - shelfX, v2z1 - (zr + sh)) + g.RoofExtra, land = v2z1 + V * fall;
            double ter = double.IsNaN(g.RiskyViaX) ? Model.Hyp(g.TargetX - xd, g.TargetZ - land)
                       : Model.Hyp(g.RiskyViaX - xd, g.RiskyViaZ - land) + Model.Hyp(g.TargetX - g.RiskyViaX, g.TargetZ - g.RiskyViaZ);
            bestEnd = Math.Min(bestEnd, (roof + ter) / V);
        }
        t += bestEnd + fall;
        st.Total = t - t0;
        return st.Total;
    }

    // ------------------------------------------------------------------ safe

    public static double Safe(Geo g, double ax, double az, double t0, out Stats st)
    {
        st = new Stats();
        double zb = Math.Max(g.BridgeZ0 + R.BodyHalf, Math.Min(g.BridgeZ1 - R.BodyHalf, az));
        double t = t0 + Model.Hyp(g.BridgeX0 - ax, zb - az) / V;
        t += R.BeltRideSeconds(R.BeltBridge, t, V, g.BridgeLen);
        double courtDx = g.CourtX0 - R.CourtX0, shift = g.PressZShift;
        // The Run bot takes the west row and walks its leaves' middle (also through the court).
        double lane = (R.StripX0 + R.StripBeltX0) / 2 + courtDx;
        double waitZ = R.PressBandZ0 - R.BodyHalf + shift;
        t += Model.Hyp(lane - (g.BridgeX0 + g.BridgeLen), waitZ - zb) / V;
        // The press, blind, in its own frame (z - shift).
        double z = R.PressBandZ0 - R.BodyHalf, zOut = R.PressBandZ1 + R.BodyHalf, reach = R.PressDieAlong / 2 + R.PressCrushBeyond + R.BodyHalf;
        double ghost = -1;
        int guard = 0;
        while (z < zOut && guard++ < 200000)
        {
            if (st.PressDowns >= 3 && z <= R.PressBandZ0 - R.BodyHalf)
            {
                double cross = (R.PressBandZ1 - R.PressBandZ0) / V;
                t += (R.PressBandZ0 - R.BodyHalf - z) / V;
                for (int n = 0; n < 1000 && !R.PressSafeToCross(t, cross); n++) t += 0.01;
                t += (zOut - (R.PressBandZ0 - R.BodyHalf)) / V;
                z = zOut;
                break;
            }
            bool crushed = R.PressDieBottom(t) < R.PressHeadroom && Math.Abs(z - R.PressZ) < reach && t >= ghost;
            bool waved = R.PressSinceLanding(t) < R.PressWaveSeconds && z > R.PressBandZ0 && z < R.PressBandZ1 && t >= ghost;
            if (crushed || waved)
            {
                st.PressDowns++;
                double side = z < R.PressZ ? -1 : 1;
                t += R.PressKnockdown + R.GetUpSeconds;
                z = crushed ? R.PressZ + side * (reach + 1) : (side < 0 ? R.PressBandZ0 - R.BodyHalf - 1 : R.PressBandZ1 + R.BodyHalf + 1);
                ghost = t + 0.3;
                continue;
            }
            z += V * Dt;
            t += Dt;
        }
        t += ((R.StripZ0) - z) / V;
        // The strip, blind on row 0's middle.
        int row = 0;
        double zs = 0, len = g.StripLen, lastSwitch = t - 10, rowMid0 = (R.StripX0 + R.StripBeltX0) / 2, rowMid1 = (R.StripBeltX1 + R.StripX1) / 2;
        guard = 0;
        while (zs < len && guard++ < 200000)
        {
            if (R.PlateAngle(row, t) > R.PlateSlipAngle && t - lastSwitch > 1)
            {
                st.Slides++;
                // slide onto the belt (0.7 s, carried back on the belt for part of it), cross it to the other row's middle
                double slide = 0.7, cross = (Math.Abs(rowMid1 - rowMid0) - (R.StripBeltX1 - R.StripBeltX0)) / 2 / V + (R.StripBeltX1 - R.StripBeltX0) / V;
                t += slide + cross;
                zs += R.BeltSpeed(R.BeltStrip, t) * (0.3 + (R.StripBeltX1 - R.StripBeltX0) / V);
                zs = Math.Max(0, zs);
                row = 1 - row;
                lastSwitch = t;
                continue;
            }
            zs += V * Dt;
            t += Dt;
        }
        // Landing 2, stair 2 and the terrace as the ideal model, from the row it ends on.
        double ex = (row == 0 ? rowMid0 : rowMid1) + courtDx, ez = R.StripZ0 + shift + g.StripLen, topZ = ez + g.Landing2Deep + g.Stair2Run, endBest = double.MaxValue;
        for (int k = 0; k <= 40; k++)
        {
            double xt = g.StairTopX0 + R.BodyHalf + (g.StairTopX1 - g.StairTopX0 - 2 * R.BodyHalf) * k / 40.0;
            double up = Math.Sqrt(Math.Pow(xt - ex, 2) + Math.Pow(g.Landing2Deep + g.Stair2Run, 2) + g.Stair2Rise * g.Stair2Rise);
            double ter = double.IsNaN(g.SafeViaX) ? Model.Hyp(g.TargetX - xt, g.TargetZ - topZ)
                       : Model.Hyp(g.SafeViaX - xt, g.SafeViaZ - topZ) + Model.Hyp(g.TargetX - g.SafeViaX, g.TargetZ - g.SafeViaZ);
            endBest = Math.Min(endBest, up + ter);
        }
        double extra = g.SafeExtra / V;
        if (g.SafeExtraBelt > 0) extra = (g.SafeExtra - g.SafeExtraBelt) / V + g.SafeExtraBelt / (V + g.BeltExtraSpeed);
        t += extra + endBest / V;
        st.Total = t - t0;
        return st.Total;
    }
}
