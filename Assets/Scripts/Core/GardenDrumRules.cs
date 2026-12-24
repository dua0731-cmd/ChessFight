using System;

namespace ChessFight.Network
{
    // The royal water garden's beat 3 (R1173): the eight floating drums really rock. Until then a drum's lean was a picture
    // over a flat, still collider, and the user (2026-12-24) found the stretch "단순히 점프로 넘어가는 것 뿐 ... 보기만 좋고
    // 아무런 기능이 없어. 차라리 더 강렬하게 흔들렸으면 좋겠어". Now the drum itself, its collider with it, leans:
    //   swell  the water rocks every drum the whole time, mostly from side to side of the way (a function of the clock)
    //   load   it leans toward the pieces on it, the more the nearer they stand to its edge and the more of them there are
    //   land   a piece coming down on it kicks it over toward the side it came down on, as hard as it fell
    //   slide  over SlideFrom degrees whoever is on it slips toward the low side, never faster than a run (2.5 m/s), so a
    //          piece that keeps moving always gets back up and one that stands still near the edge goes in the water
    // It leans much less along the way (x) than across it (z): the lean along the way lowers the edge the next jump is made
    // from, and a sprint jump clears a step of only about 0.43 m.
    //
    // A tilt is two angles in degrees, X toward east and Z toward north: the side that goes DOWN. The spring forgets where it
    // started, so PCs stepping it from the same pieces come to the same lean without a packet (GardenDrumDip).
    public static class GardenDrumRules
    {
        public const double SwellX = 1.5, SwellZ = 6.0, SwellXPeriod = 5.0, SwellZPeriod = 3.4;   // degrees, s
        public const double LoadX = 4.0, LoadZ = 11.0;          // degrees for one piece at the very edge
        public const double MaxTarget = 15.0, MaxTilt = 16.0;   // degrees; a pawn walks up 19.5
        public const double MaxSpeed = 35.0;                    // degrees/s: 1.8 m/s at the edge, so no foot is left in the air
        public const double KickX = 3.6, KickZ = 9.0;           // degrees/s per m/s of fall, at the very edge
        public const double Spring = 15.4, Damp = 1.7;          // a rock every 1.6 s, dying away over three or four of them
        public const double CalmDamp = 7.8;                     // the easy way's calm water: level without rocking past it
        public const double SlideFrom = 4.0, SlidePerDegree = .17, SlideMost = 2.0;   // degrees, m/s a degree, m/s

        public struct Rock { public double X, Z, SpeedX, SpeedZ; }

        // What the water alone does to drum `drum` (0..7) at `time` on the shared clock.
        public static void Swell(int drum, double time, out double x, out double z)
        {
            x = SwellX * Wave(time / SwellXPeriod + drum * .37);
            z = SwellZ * Wave(time / SwellZPeriod - drum * .29);
        }

        // Turns: wrapped in double before the sine, the clock being Unix time in a match.
        static double Wave(double turns) => Math.Sin(turns % 1.0 * 2.0 * Math.PI);

        // One physics step. loadX, loadZ: the pieces' offsets from the middle, summed (1 = one piece at the very edge).
        public static void Step(ref Rock r, int drum, double time, double loadX, double loadZ, bool calm, double dt)
        {
            double x = 0, z = 0;
            if (!calm)
            {
                Swell(drum, time, out x, out z);
                x += LoadX * loadX;
                z += LoadZ * loadZ;
                Limit(ref x, ref z, MaxTarget);
            }
            double damp = calm ? CalmDamp : Damp;
            r.SpeedX += (Spring * (x - r.X) - damp * r.SpeedX) * dt;
            r.SpeedZ += (Spring * (z - r.Z) - damp * r.SpeedZ) * dt;
            Limit(ref r.SpeedX, ref r.SpeedZ, MaxSpeed);
            r.X += r.SpeedX * dt;
            r.Z += r.SpeedZ * dt;
            double tilt = Tilt(r);
            if (tilt <= MaxTilt) return;
            // Against its stop: it stays there and keeps no speed further over.
            double ux = r.X / tilt, uz = r.Z / tilt, over = r.SpeedX * ux + r.SpeedZ * uz;
            r.X = ux * MaxTilt;
            r.Z = uz * MaxTilt;
            if (over <= 0) return;
            r.SpeedX -= ux * over;
            r.SpeedZ -= uz * over;
        }

        // A piece came down on it `offsetX`, `offsetZ` from the middle (1 = the edge) at `fall` m/s.
        public static void Land(ref Rock r, double offsetX, double offsetZ, double fall)
        {
            fall = Math.Max(0, Math.Min(9, fall));
            r.SpeedX += KickX * offsetX * fall;
            r.SpeedZ += KickZ * offsetZ * fall;
            Limit(ref r.SpeedX, ref r.SpeedZ, MaxSpeed);
        }

        public static double Tilt(Rock r) => Math.Sqrt(r.X * r.X + r.Z * r.Z);

        // How fast whoever is on it slips, and which way (m/s, east and north).
        public static void Slide(Rock r, out double x, out double z)
        {
            x = z = 0;
            double tilt = Tilt(r);
            if (tilt <= SlideFrom) return;
            double speed = Math.Min(SlideMost, (tilt - SlideFrom) * SlidePerDegree);
            x = r.X / tilt * speed;
            z = r.Z / tilt * speed;
        }

        static void Limit(ref double x, ref double z, double most)
        {
            double size = Math.Sqrt(x * x + z * z);
            if (size <= most) return;
            x *= most / size;
            z *= most / size;
        }
    }
}
