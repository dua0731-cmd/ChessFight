using System;

namespace ChessFight.NetSim
{
    /// <summary>
    /// A pawn's hips over a match, 120 steps a second: it runs or sprints at the game's speeds (RagdollTuning), sways with its
    /// steps, turns, stops, jumps (PawnRushPhysicsParams), runs into things, is shoved and thrown, and is now and then put back
    /// at a checkpoint. No physics and no course: the ways it goes are made up, set so that going straight on from the last
    /// 50 ms misses it by about as much as it missed the people of the study's real match (7.2; `NetSim motion` prints both).
    /// </summary>
    public sealed class Motion
    {
        public const double StepMs = 1000 / 120.0, Stand = .256;
        const double Dt = StepMs / 1000, Gravity = 9.81 * 1.4, Fall = 1.15;
        public readonly float[] X, Y, Z;
        /// <summary>The time it was last put somewhere else at once, at each step (ms; far back while it has not been).</summary>
        public readonly double[] PutAt;
        /// <summary>Nothing happens to it for 50 ms before and after that step: no bump, no landing, no shove (its speed changes by
        /// less than 1.2 m/s in a 60th of a second).</summary>
        public readonly bool[] Calm;

        public Motion(double ms, int seed)
        {
            int steps = (int)(ms / StepMs) + 2;
            X = new float[steps]; Y = new float[steps]; Z = new float[steps]; PutAt = new double[steps]; Calm = new bool[steps];
            var dice = new Random(seed);
            Func<double, double> wait = mean => -mean * Math.Log(1 - dice.NextDouble());
            double x = 40 * dice.NextDouble(), z = 40 * dice.NextDouble(), y = 0, vx = 0, vy = 0, vz = 0, heading = 6.28 * dice.NextDouble(), speed = 3.6, put = -1e9, stride = dice.NextDouble();
            double turn = 0, jump = wait(3), bump = wait(2.6), shove = wait(7.5), thrown = wait(13), away = wait(50), limp = 0;
            for (int i = 0; i < steps; i++)
            {
                double t = i * Dt;
                bool up = y > 1e-6 || vy > 0;
                if (t >= turn) { turn = t + .15 + wait(.85); heading += (dice.NextDouble() - .5) * (dice.Next(5) == 0 ? 6 : 1.4); speed = dice.Next(9) == 0 ? 0 : dice.Next(3) == 0 ? 2.5 : 3.6; }
                if (limp > 0) limp -= Dt;
                double grip = up ? 5 : limp > 0 ? 6 : 26, wx = Math.Cos(heading) * speed, wz = Math.Sin(heading) * speed;
                if (limp > 0) wx = wz = 0;
                double ax = wx - vx, az = wz - vz, a = Math.Sqrt(ax * ax + az * az), most = grip * Dt;
                if (a > most) { ax *= most / a; az *= most / a; }
                vx += ax; vz += az;
                if (!up && limp <= 0 && t >= jump) { jump = t + .7 + wait(2.6); vy = 4.9; up = true; }
                if (t >= bump) { bump = t + wait(2.6); double keep = -.25 + .5 * dice.NextDouble(); vx *= keep; vz *= keep; }
                if (t >= shove) { shove = t + wait(7.5); Push(3 + 4 * dice.NextDouble(), 1.5 + 1.5 * dice.NextDouble()); }
                if (t >= thrown) { thrown = t + wait(13); Push(8 + 6 * dice.NextDouble(), 4 + 4 * dice.NextDouble()); }
                if (t >= away) { away = t + 5 + wait(50); put = i * StepMs; x += 12 + 10 * dice.NextDouble(); y = vx = vy = vz = 0; }
                if (up) { vy -= Gravity * (vy < 0 ? Fall : 1) * Dt; y += vy * Dt; if (y <= 0 && vy < 0) y = vy = 0; }
                x += vx * Dt; z += vz * Dt;
                // The hips over the feet: from side to side once in two steps, forward and up at every one.
                double going = Math.Sqrt(vx * vx + vz * vz), run = up || limp > 0 ? 0 : Math.Min(1, going / 2.5), s = 0, c = 0;
                stride += Dt * (1.6 + .25 * going);
                if (going > .1) { s = vz / going; c = vx / going; }
                double side = .029 * run * Math.Sin(2 * Math.PI * stride), on = .027 * run * Math.Sin(4 * Math.PI * stride), high = .025 * run * Math.Cos(4 * Math.PI * stride);
                X[i] = (float)(x + c * on - s * side);
                Z[i] = (float)(z + s * on + c * side);
                Y[i] = (float)(Stand + y + (y > 0 ? 0 : Math.Max(0, high)));
                PutAt[i] = put;

                void Push(double by, double lift)
                {
                    double way = 6.28 * dice.NextDouble();
                    vx += Math.Cos(way) * by; vz += Math.Sin(way) * by; vy = Math.Max(vy, lift); y = Math.Max(y, 1e-5); limp = .5 + .7 * dice.NextDouble();
                }
            }
            for (int i = 0; i < steps; i++)
            {
                Calm[i] = i > 9 && i < steps - 9;
                for (int k = i - 6; k <= i + 6 && Calm[i]; k++)
                {
                    double bx = X[k + 2] - 2.0 * X[k] + X[k - 2], by = Y[k + 2] - 2.0 * Y[k] + Y[k - 2], bz = Z[k + 2] - 2.0 * Z[k] + Z[k - 2];
                    Calm[i] = Math.Sqrt(bx * bx + by * by + bz * bz) < 1.2 * 2 * Dt && PutAt[k + 2] == PutAt[k - 2];
                }
            }
        }

        /// <summary>Where it is at a time, between two steps as Unity draws it (Rigidbody interpolation).</summary>
        public void At(double ms, out double x, out double y, out double z)
        {
            double step = Math.Max(0, Math.Min(X.Length - 1.001, ms / StepMs)); int i = (int)step; double t = step - i;
            if (PutAt[i + 1] != PutAt[i]) t = 1;
            x = X[i] + (X[i + 1] - (double)X[i]) * t; y = Y[i] + (Y[i + 1] - (double)Y[i]) * t; z = Z[i] + (Z[i + 1] - (double)Z[i]) * t;
        }

        public bool CalmAt(double ms) => Calm[(int)Math.Max(0, Math.Min(X.Length - 1, ms / StepMs))];

        /// <summary>It was put somewhere else in the last half second (Core JumpCut's flag).</summary>
        public bool Put(double ms) => ms - PutAt[(int)Math.Max(0, Math.Min(X.Length - 1, ms / StepMs))] < ChessFight.Network.JumpCut.Seconds * 1000;
    }
}
