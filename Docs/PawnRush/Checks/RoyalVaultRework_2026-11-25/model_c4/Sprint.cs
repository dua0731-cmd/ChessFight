using System;
using R = ChessFight.Network.RoyalVaultRules;

// The Sprint bot with stamina (RagdollPawn.UpdateSprint / UpdateStamina): sprints at 3.6 whenever it may, draining 1/s; at 0 it
// is Exhausted until 2.4 (30 %) is back; recovery 2/s once 0.8 s passed since the last spend, on its feet, not sprinting, not
// climbing (running at 2.5 recovers too); a plain climb drains 1/s (no lunges: conservative for the risky branch). Each device
// is timed at the pace the bot has as it decides (3.6 if it can sprint the crossing, else 2.5), as RoyalVaultBotTest's Pace.
// Otherwise the ideal play of Model (same lines, same choices).
public class Mover
{
    public double T, S, Idle = 10;
    public bool Ex;
    const double Run = 2.5, Spr = 3.6, Max = 8, Resume = 2.4, Delay = 0.8, Regen = 2, Dt = 0.01;
    public Mover(double t, double s) { T = t; S = s; Ex = s <= 0; }
    public bool CanSprint => !Ex && S > 0;
    public double Pace(double crossMetres = 0) => CanSprint && S >= crossMetres / Spr ? Spr : Run;

    void Tick(bool sprinting, bool climbing)
    {
        if (Ex && S >= Resume) Ex = false;
        if (sprinting || climbing)
        {
            S = Math.Max(0, S - Dt);
            Idle = 0;
            if (S <= 0) Ex = true;
        }
        else
        {
            Idle += Dt;
            if (Idle >= Delay) S = Math.Min(Max, S + Regen * Dt);
        }
        T += Dt;
    }

    // Walk `metres` along the ground (a belt adds `belt` m/s to the ground speed).
    public void Walk(double metres, double belt = 0)
    {
        double d = 0;
        for (int n = 0; n < 100000 && d < metres - 1e-9; n++)
        {
            bool spr = CanSprint;
            double v = (spr ? Spr : Run) + belt, step = v * Dt;
            if (d + step > metres) { double f = (metres - d) / step; T += Dt * f; if (spr) S = Math.Max(0, S - Dt * f); d = metres; break; }
            d += step;
            Tick(spr, false);
        }
    }

    public void WaitUntil(Func<double, bool> ok, int max = 2000)
    {
        for (int n = 0; n < max && !ok(T); n++) Tick(false, false);
    }

    public void Climb(double seconds, double topOut)
    {
        for (double s = 0; s < seconds - 1e-9; s += Dt) Tick(false, true);
        for (double s = 0; s < topOut - 1e-9; s += Dt) Tick(false, false);
    }
}

public static class SprintModel
{
    static double Clamp(double x, double a, double b) => x < a ? a : x > b ? b : x;

    public static double Risky(Geo g, double ax, double az, double t0, double s0)
    {
        var m = new Mover(t0, s0);
        double zone = R.HammerZoneHalf, x0 = g.WalkX0 + R.BodyHalf, x1 = g.WalkX1 - R.BodyHalf, mid = (g.WalkX0 + g.WalkX1) / 2;
        double xh = Clamp(ax, x0, x1), z1a = Model.Z1a(g);
        m.Walk(Model.ViaMouth(ax, az, xh, z1a, x0, x1, g.WalkZ0));
        double z = z1a;
        for (int i = 0; i < R.HammerAxleZ.Length; i++)
        {
            double line = g.WalkZ0 + (R.HammerAxleZ[i] - R.WalkZ0) - zone;
            m.Walk(line - z);
            int ii = i;
            m.WaitUntil(t => R.HammerClearFor(ii, t) >= 2 * zone / m.Pace(2 * zone) + 0.05);
            m.Walk(2 * zone);
            z = line + 2 * zone;
        }
        double faceZ = Model.FaceZ(g), stand = faceZ - (R.FaceZ - R.ClimbStandZ), best = double.MaxValue, fileX = mid, walkTo = 0;
        int file = 0;
        double pace = m.Pace();
        for (int k = 0; k < R.ClimbFiles; k++)
        {
            double fx = g.WalkX0 + R.ClimbFileWide * (k + .5), w = Model.Hyp(fx - xh, stand - z), s = m.T + w / pace;
            for (int n = 0; n < 1000 && !R.ClimbSafeToLatch(k, s, 1); n++) s += 0.01;
            if (s < best) { best = s; fileX = fx; walkTo = w; file = k; }
        }
        m.Walk(walkTo);
        int kk = file;
        m.WaitUntil(t => R.ClimbSafeToLatch(kk, t, 1));
        m.Climb((R.FaceTop - R.FaceFoot) / R.ClimbUpSpeed, R.ClimbTopOut);
        double shelfX = g.WalkX0 + (R.ShelfX - R.WalkX0), sh = faceZ - R.FaceZ + g.RoofShift, wait = R.DrawerZ[0] - R.DrawerLong / 2 - R.BodyHalf - 0.05;
        m.Walk(Model.Hyp(shelfX - fileX, (wait + sh) - (faceZ + R.BodyHalf)) + g.RoofExtraBefore);
        z = wait;
        for (int i = 0; i < R.DrawerZ.Length; i++)
        {
            double back = Model.DZ(i, g.DrawerPitch) + R.DrawerLong / 2 + R.BodyHalf, line = Model.DZ(i, g.DrawerPitch) - R.DrawerLong / 2 - R.BodyHalf - 0.05;
            if (z < line) { m.Walk(line - z); z = line; }
            int ii = i;
            double zz = z;
            m.WaitUntil(t => ShelfPassClear(ii, t, zz, back, m.Pace(back - zz), g.DrawerPitch));
            m.Walk(back - z);
            z = back;
        }
        double v2z1 = R.V2Z1 + sh + 2 * (g.DrawerPitch - 4.2), fall = R.FallSeconds(R.RoofHigh - R.Terrace), bestEnd = double.MaxValue, bestRoof = 0, bestTer = 0;
        double vv = m.Pace();
        for (int k = 0; k <= 40; k++)
        {
            double xd = g.DropX0 + R.BodyHalf + (g.DropX1 - g.DropX0 - 2 * R.BodyHalf) * k / 40.0;
            double roof = Model.Hyp(xd - shelfX, v2z1 - (z + sh)) + g.RoofExtra, land = v2z1 + vv * fall;
            double ter = double.IsNaN(g.RiskyViaX) ? Model.Hyp(g.TargetX - xd, g.TargetZ - land)
                       : Model.Hyp(g.RiskyViaX - xd, g.RiskyViaZ - land) + Model.Hyp(g.TargetX - g.RiskyViaX, g.TargetZ - g.RiskyViaZ);
            if (roof + ter < bestEnd) { bestEnd = roof + ter; bestRoof = roof; bestTer = ter; }
        }
        m.Walk(bestRoof);
        m.T += fall;
        m.Walk(bestTer);
        return m.T - t0;
    }

    static bool ShelfPassClear(int i, double t, double z, double back, double v, double pitch)
    {
        double front = Model.DZ(i, pitch) - R.DrawerLong / 2 - R.BodyHalf;
        for (double s = 0; z + v * s < back; s += 0.01) if (z + v * s > front && R.DrawerReachX(i, t + s) < R.ShelfX + R.BodyHalf) return false;
        return true;
    }

    public static double Safe(Geo g, double ax, double az, double t0, double s0)
    {
        double best = double.MaxValue;
        for (int row0 = 0; row0 < 2; row0++)
        {
            var m = new Mover(t0, s0);
            double zb = Clamp(az, g.BridgeZ0 + R.BodyHalf, g.BridgeZ1 - R.BodyHalf);
            m.Walk(Model.Hyp(g.BridgeX0 - ax, zb - az));
            m.Walk(g.BridgeLen, R.BeltSpeed(R.BeltBridge, 0));
            double courtDx = g.CourtX0 - R.CourtX0, shift = g.PressZShift, waitZ = R.PressBandZ0 - R.BodyHalf + shift;
            double rx = R.StripRowX(row0) + courtDx;
            m.Walk(Model.Hyp(rx - (g.BridgeX0 + g.BridgeLen), waitZ - zb));
            m.WaitUntil(t => R.PressSafeToCross(t, (R.PressBandZ1 - R.PressBandZ0) / m.Pace(R.PressBandZ1 - R.PressBandZ0 + 2 * R.BodyHalf)));
            m.Walk((R.StripZ0 + shift) - waitZ);
            // the strip: the Rules' strip walk at the pace the bot has at each decision
            int row = row0;
            double z = 0, len = g.StripLen, belt = R.StripBeltX1 - R.StripBeltX0;
            {
                double v = m.Pace(), leave = 2 * R.BodyHalf / v;
                if (R.PlateFlatFor(row, m.T) <= leave + 0.05) { m.Walk(belt + 2 * R.BodyHalf); row = 1 - row; }
            }
            for (int n = 0; n < 50; n++)
            {
                double v = m.Pace(), leave = 2 * R.BodyHalf / v, left = R.PlateFlatFor(row, m.T), need = (len - z) / v;
                if (left >= need) { m.Walk(len - z); z = len; break; }
                double go = Math.Max(0, left - leave - 0.05);
                double before = m.T;
                m.Walk(v * go);
                z += v * go;
                double t1 = m.T;
                m.Walk(belt + 2 * R.BodyHalf);
                z += R.BeltSpeed(R.BeltStrip, t1) * belt / v;
                row = 1 - row;
            }
            double ex = R.StripRowX(row) + courtDx, ez = R.StripZ0 + shift + g.StripLen, topZ = ez + g.Landing2Deep + g.Stair2Run, endBest = double.MaxValue;
            for (int k = 0; k <= 40; k++)
            {
                double xt = g.StairTopX0 + R.BodyHalf + (g.StairTopX1 - g.StairTopX0 - 2 * R.BodyHalf) * k / 40.0;
                double up = Math.Sqrt(Math.Pow(xt - ex, 2) + Math.Pow(g.Landing2Deep + g.Stair2Run, 2) + g.Stair2Rise * g.Stair2Rise);
                double ter = double.IsNaN(g.SafeViaX) ? Model.Hyp(g.TargetX - xt, g.TargetZ - topZ)
                           : Model.Hyp(g.SafeViaX - xt, g.SafeViaZ - topZ) + Model.Hyp(g.TargetX - g.SafeViaX, g.TargetZ - g.SafeViaZ);
                endBest = Math.Min(endBest, up + ter);
            }
            m.Walk(endBest + g.SafeExtra);
            best = Math.Min(best, m.T - t0);
        }
        return best;
    }

    public static void Table(Geo g)
    {
        Console.WriteLine("--- stamina-limited Sprint bot (3.6 sprint / 2.5 run, 8 s bar, plain climb): " + g.Name);
        foreach (var a in H4.Arrivals)
        {
            string line = $"  {a.name,-22}";
            foreach (double s0 in new[] { 8.0, 2.4, 0.0 })
            {
                double r = 0, s = 0;
                int n = 0;
                for (int k = 0; k < H1.N; k += 4)
                {
                    double t0 = H1.Origin + H1.Step * k;
                    r += Risky(g, a.x, a.z, t0, s0);
                    s += Safe(g, a.x, a.z, t0, s0);
                    n++;
                }
                r /= n; s /= n;
                line += $"   stamina at J1 {s0}: risky {r:F2} safe {s:F2} S-R {s - r:F2}";
            }
            Console.WriteLine(line);
        }
    }
}
