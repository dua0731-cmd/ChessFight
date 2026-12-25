using System;

namespace ChessFight.Network
{
    using V3 = StairHallVault.V3;

    // The grand stair hall's velvet ropes and the posts that hold them (R1191), as springs: whoever is shoved through a
    // rope drags it along, and let go it swings back and settles. Numbers only; RopeRail draws them.
    public static class HallRope
    {
        // A place that hangs on a spring: solved exactly, so a long frame cannot make it fly off.
        public struct Spring
        {
            public V3 X, V;

            public void Step(V3 rest, double hertz, double settle, double dt)
            {
                // settle: the seconds in which a swing shrinks to about a third
                double k = 1 / settle, w = Math.Sqrt(Math.Max(1, 4 * Math.PI * Math.PI * hertz * hertz - k * k)), e = Math.Exp(-k * dt);
                double c = Math.Cos(w * dt), s = Math.Sin(w * dt);
                V3 x = X - rest, a = (V + x * k) * (1 / w);
                X = rest + (x * c + a * s) * e;
                V = (a * (w * c) - x * (w * s) - (x * c + a * s) * k) * e;
            }

            public bool Still(V3 rest, double x, double v) => (X - rest).Length < x && V.Length < v;
        }

        // How far a rope hangs at rest between posts `length` apart.
        public static double Sag(double length, double spacing, double sag) => sag * Math.Pow(length / spacing, 1.6);

        // A rope from a to b whose place `at` (0 .. 1 along it) is `d` off its rest. `grip` 1: someone holds it there and it
        // draws straight to them; 0: nobody does (the wind, a swing after they let go) and it hangs and bellies round.
        public static V3 Point(V3 a, V3 b, double sag, V3 d, double at, double grip, double t)
        {
            double k = t < at ? t / at : (1 - t) / (1 - at), round = k * (2 - k), tight = grip * Math.Min(1, d.Length / .45);
            return a + (b - a) * t + d * (round + (k - round) * grip) + new V3(0, -4 * sag * t * (1 - t) * (1 - .75 * tight), 0);
        }
    }
}
