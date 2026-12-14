using System;

namespace ChessFight.Network
{
    // The Royal Wardrobe's course 3, the tailor's shears (R1060, the user's plan of 12-13): from the landing both lanes of
    // chests come out on to the cutting table the robe rails start from, two pairs of shears lie end to end over the drop
    // and are the way. The first lies with its finger loops against the landing and its blades north; the second the other
    // way about, its blades' points against the first's and its loops against the table:
    //   the landing -> a loop -> the shank -> the boss over the screw -> a blade -> (the points) -> a blade -> the boss ->
    //   the shank -> a loop -> the table.
    // Both open and shut in the same time, but not together (ShearLead): the second begins to open before the first has
    // quite shut, so the two are never shut at once - a pawn goes from blade to blade in the moments the first is nearly
    // shut and the second not yet far open (the user: "첫 번째 가위가 완전히 접히기 전에 두 번째 가위는 펼쳐지기 시작하고").
    // Wide open, a pair's loops are farther from its floor than the longest leap and its points far from the other's; half
    // shut, a loop is still a jump from its floor (the user: "적당히 오므려져 있을 때에도 건널 수 있고 완전히 펼쳐져 있을
    // 때에는 또 건널 수가 없는"). Whoever stands on an arm is carried with it; the boss over a screw never moves.
    // Whoever falls comes back to the landing.
    // R1102 (the user, 12-15): a blade and the other arm's handle never come near each other as a pair opens ("플레이어 눈으로
    // 보기에 손잡이랑 가위 날 부분이 겹쳐지면 안 돼") - each arm opens ShearOpen 60 degrees (75 before, when they all but
    // lay on each other), the blades are narrower at the root, the shanks slimmer and the boss wider, so beyond the boss
    // they stay BladeHandleClear apart; and no leap goes from a floor to a boss or from a boss to a floor ("점프 슬라이딩
    // 해서도 한 번에 못 넘어가고 무조건 가위의 날과 손잡이 부분을 거쳐서") - the handles are longer (HandleReach 8.6, 7.0
    // before; a boss was 4.85 m from its floor, a sprint jump with a dive 5.03). To keep the wide-open loops out of reach at
    // the smaller angle both floors are open only ShearMouth either side of the middle line (railed beyond): the loops,
    // swung out, lie to the side of the mouth.
    public static partial class RoyalWardrobeRules
    {
        // ------------------------------------------------------------------ a pair of shears

        // In a pair's own frame (x to the right, z from the loops toward the points, the screw at the origin), the arm whose
        // blade lies right when shut; the other arm is its mirror in x. Both turn about the screw, the right blade right
        // and the left one left, and never cross each other.
        //   blade   from ArmFrom to BladeLength beyond the screw, its inner edge BladeSeam / 2 from the seam, its outer
        //           edge BladeRoot from the seam at ArmFrom and BladeTip at the point.
        //   shank   from ArmFrom on the other side of the screw, ShankWide wide there, widening to ShankFlare at ShankTo
        //           on its outer edge and running to ShankPoint on its inner one: it reaches into the loop and stops short
        //           of its eye.
        //   loop    an oval finger loop about (-LoopAside, -LoopAlong), LoopHalfWide by LoopHalfLong outside and
        //           EyeHalfWide by EyeHalfLong inside (the eye is a hole: no floor), built of LoopSegments parts. The two
        //           loops lie HandleSlit apart when shut.
        //   boss    a fixed round plate BossRadius about the screw, BossProud over the arms: the one place of a pair that
        //           never moves, and where a pawn waits.
        // ShearGap: what lies between a shut pair's loops and its floor. TipGap: between the two pairs' points, were both
        // shut. HandleReach: how far from the screw the loops end (LoopAlong + LoopHalfLong).
        public const int ShearCount = 2;
        public const double ShearGap = 0.15, TipGap = 0.3, HandleReach = 8.6, BossRadius = 3.0, BossProud = 0.02, ArmFrom = 2.7, BladeLength = 7.6,
                            BladeRoot = 1.3, BladeTip = 1.0, BladeThick = 0.4, BladeSeam = 0.06;
        public const double HandleSlit = 0.1, ShankWide = 1.0, ShankFlare = 1.8, ShankTo = 5.7, ShankPoint = 6.5, LoopAside = 1.35, LoopAlong = 6.9,
                            LoopHalfWide = 1.3, LoopHalfLong = 1.7, EyeHalfWide = 0.5, EyeHalfLong = 0.85;
        public const int LoopSegments = 16;
        public static readonly double[] BladeOutlineX = { BladeSeam / 2, BladeRoot, BladeTip, BladeSeam / 2 },
                                        BladeOutlineZ = { ArmFrom, ArmFrom, BladeLength, BladeLength },
                                        ShankOutlineX = { -HandleSlit / 2, -HandleSlit / 2 - ShankWide, -HandleSlit / 2 - ShankFlare, -HandleSlit / 2 },
                                        ShankOutlineZ = { -ArmFrom, -ArmFrom, -ShankTo, -ShankPoint };

        // Where the two pairs lie: on the hall's middle line, level with the landing and the table. ShearFace: 1, its loops
        // lie south (toward the landing) and its blades north; -1, the other way about.
        public const double ShearX = 0, ShearY = ChestY, Shear0Z = LandZ1 + ShearGap + HandleReach, Shear1Z = Shear0Z + 2 * BladeLength + TipGap;
        public static readonly double[] ShearZ = { Shear0Z, Shear1Z };
        public static readonly int[] ShearFace = { 1, -1 };
        // The landing's north edge and the cutting table's south edge are open ShearMouth either side of the middle line
        // (railed beyond): where the pairs' loops come to them (R1102: the landing's was 5 m and the table's open from side to
        // side).
        public const double ShearMouth = 3.6, LandMouth = ShearMouth, TableMouth = ShearMouth;

        // ------------------------------------------------------------------ the cutting table

        // The far side of the shears and the floor the first robe rail is boarded from (the rails' floor 0, Robes.cs):
        // TableHalf either side of the middle line, its south edge open TableMouth either side (R1102).
        public const double TableZ0 = Shear1Z + HandleReach + ShearGap, TableDeep = 5, TableZ1 = TableZ0 + TableDeep, TableHalf = 7;

        // ------------------------------------------------------------------ the time

        // A cycle: shut, opening (eased), held open, closing (eased). ShearOpen: degrees each arm stands open at the most.
        // ShearLead[i]: how far ahead of the first pair's time pair i runs - more than ShearShut, so the second has begun to
        // open before the first is shut.
        public const double ShearOpen = 60, ShearShut = 3.4, ShearOpening = 3.6, ShearHeld = 1.0, ShearClosing = 3.6,
                            ShearCycle = ShearShut + ShearOpening + ShearHeld + ShearClosing;
        public static readonly double[] ShearLead = { 0, 3.7 };

        // Degrees each arm of a pair stands open `tau` seconds into its own cycle.
        static double ShearAngleIn(double tau)
        {
            tau = Wrap(tau, ShearCycle);
            if (tau < ShearShut) return 0;
            tau -= ShearShut;
            if (tau < ShearOpening) return ShearOpen * Smooth(tau / ShearOpening);
            tau -= ShearOpening;
            if (tau < ShearHeld) return ShearOpen;
            return ShearOpen * (1 - Smooth((tau - ShearHeld) / ShearClosing));
        }

        // Degrees each arm of pair `shear` stands open.
        public static double ShearAngle(int shear, double t) => ShearAngleIn(t + ShearLead[shear]);

        // How fast its arms turn (degrees a second, opening positive).
        public static double ShearRate(int shear, double t) => (ShearAngle(shear, t + 0.005) - ShearAngle(shear, t - 0.005)) / 0.01;

        // The fastest a blade's point goes (m/s): the eased turn is half as fast again in its middle as on the whole.
        public static double ShearTipFastest => 1.5 * ShearOpen / Math.Min(ShearOpening, ShearClosing) * Math.PI / 180 * BladeLength;

        // ------------------------------------------------------------------ where an arm is

        // A point of an arm of pair `shear` standing `angle` degrees open, in the section's frame: (x, z) are the point as
        // the right arm has it shut in the pair's own frame, `side` the side that arm's blade lies on in that frame (1
        // right, -1 left). A pair that faces the other way has its right on the section's west.
        public static double ArmX(int shear, int side, double x, double z, double angle)
        {
            double a = angle * Math.PI / 180.0;
            return ShearX + ShearFace[shear] * side * (x * Math.Cos(a) + z * Math.Sin(a));
        }

        public static double ArmZ(int shear, double x, double z, double angle)
        {
            double a = angle * Math.PI / 180.0;
            return ShearZ[shear] + ShearFace[shear] * (-x * Math.Sin(a) + z * Math.Cos(a));
        }

        // The arm of a pair whose blade lies on the section's `east` side (1) or west (-1): its `side` for ArmX.
        public static int ArmOn(int shear, int east) => ShearFace[shear] * east;

        // A point of a loop's outer line (outer) or of its eye, `degrees` round it, as the right arm has it shut.
        public static double LoopX(double degrees, bool outer) =>
            -LoopAside + (outer ? LoopHalfWide : EyeHalfWide) * Math.Cos(degrees * Math.PI / 180.0);
        public static double LoopZ(double degrees, bool outer) =>
            -LoopAlong + (outer ? LoopHalfLong : EyeHalfLong) * Math.Sin(degrees * Math.PI / 180.0);

        // How far it is from a pair's floor (the landing, the table: their open mouths) to its nearest handle - a loop or a
        // shank - when it stands `angle` degrees open: ShearGap when shut (R1102: across the mouth, 0 to ShearMouth either
        // side, to whichever part of the handles lies nearest it - before, the floor's edge was taken as open wherever the
        // loops were and only the loops counted). Both arms' handles lie mirrored: the right arm's tells.
        public static double HandleGap(double angle)
        {
            double edge = -(HandleReach + ShearGap), best = double.MaxValue;
            for (int k = 0; k < LoopSegments * 2; k++)
            {
                double d0 = 360.0 * k / (LoopSegments * 2), d1 = 360.0 * (k + 1) / (LoopSegments * 2);
                best = Math.Min(best, MouthTo(Turned(LoopX(d0, true), LoopZ(d0, true), angle), Turned(LoopX(d1, true), LoopZ(d1, true), angle), edge));
            }
            for (int k = 0; k < ShankOutlineX.Length; k++)
            {
                int n = (k + 1) % ShankOutlineX.Length;
                best = Math.Min(best, MouthTo(Turned(ShankOutlineX[k], ShankOutlineZ[k], angle), Turned(ShankOutlineX[n], ShankOutlineZ[n], angle), edge));
            }
            return best;
        }

        // A point of the right arm, as the right arm has it shut, in the pair's own frame when it stands `angle` open.
        static (double x, double z) Turned(double x, double z, double angle)
        {
            double a = angle * Math.PI / 180.0;
            return (x * Math.Cos(a) + z * Math.Sin(a), -x * Math.Sin(a) + z * Math.Cos(a));
        }

        // The least distance between the mouth (z = edge, |x| <= ShearMouth) and the segment p..q.
        static double MouthTo((double x, double z) p, (double x, double z) q, double edge) =>
            Math.Min(Math.Min(PointToSegment(p.x, p.z, -ShearMouth, edge, ShearMouth, edge), PointToSegment(q.x, q.z, -ShearMouth, edge, ShearMouth, edge)),
                     Math.Min(PointToSegment(-ShearMouth, edge, p.x, p.z, q.x, q.z), PointToSegment(ShearMouth, edge, p.x, p.z, q.x, q.z)));

        static double PointToSegment(double px, double pz, double ax, double az, double bx, double bz)
        {
            double dx = bx - ax, dz = bz - az, l2 = dx * dx + dz * dz;
            double t = l2 <= 0 ? 0 : Math.Max(0, Math.Min(1, ((px - ax) * dx + (pz - az) * dz) / l2));
            double ex = px - ax - t * dx, ez = pz - az - t * dz;
            return Math.Sqrt(ex * ex + ez * ez);
        }

        // How far a boss's edge lies from its floor: no leap is so long (R1102).
        public static double BossGap => HandleReach + ShearGap - BossRadius;

        // How near a blade comes to the other arm's handle (shank or loop) beyond the boss, the pair standing `angle` open
        // (R1102: wide open they lay on each other); 0 if they overlap there. The left arm's blade and the right arm's handle
        // swing to the same side; the other two are their mirror. By their outlines, a point every few centimetres.
        public static double BladeToHandle(double angle)
        {
            var blade = Outline(BladeOutlineX, BladeOutlineZ, -1, angle);
            var shank = Outline(ShankOutlineX, ShankOutlineZ, 1, angle);
            var loopX = new double[LoopSegments * 2];
            var loopZ = new double[LoopSegments * 2];
            for (int k = 0; k < loopX.Length; k++) { loopX[k] = LoopX(360.0 * k / loopX.Length, true); loopZ[k] = LoopZ(360.0 * k / loopX.Length, true); }
            var loop = Outline(loopX, loopZ, 1, angle);
            double best = double.MaxValue;
            foreach (var handle in new[] { shank, loop })
            {
                var a = Beyond(blade);
                var h = Beyond(handle);
                foreach (var q in a) if (Inside(q, handle)) return 0;
                foreach (var q in h) if (Inside(q, blade)) return 0;
                foreach (var q in a)
                    foreach (var r in h)
                        best = Math.Min(best, Math.Sqrt((q.x - r.x) * (q.x - r.x) + (q.z - r.z) * (q.z - r.z)));
            }
            return best;
        }

        // An outline of the arm on `side` (its blade's side shut: 1 right) standing `angle` open, in the pair's own frame.
        static (double x, double z)[] Outline(double[] x, double[] z, int side, double angle)
        {
            var o = new (double x, double z)[x.Length];
            for (int i = 0; i < x.Length; i++)
            {
                var t = Turned(x[i], z[i], angle);
                o[i] = (side * t.x, t.z);
            }
            return o;
        }

        // The points along an outline, every 5 cm, that lie beyond the boss (what can be seen of it).
        static System.Collections.Generic.List<(double x, double z)> Beyond((double x, double z)[] o)
        {
            var list = new System.Collections.Generic.List<(double x, double z)>();
            for (int i = 0; i < o.Length; i++)
            {
                var p = o[i];
                var q = o[(i + 1) % o.Length];
                int n = Math.Max(1, (int)Math.Ceiling(Math.Sqrt((q.x - p.x) * (q.x - p.x) + (q.z - p.z) * (q.z - p.z)) / 0.05));
                for (int k = 0; k < n; k++)
                {
                    double x = p.x + (q.x - p.x) * k / n, z = p.z + (q.z - p.z) * k / n;
                    if (x * x + z * z > BossRadius * BossRadius) list.Add((x, z));
                }
            }
            return list;
        }

        static bool Inside((double x, double z) p, (double x, double z)[] o)
        {
            bool inside = false;
            for (int i = 0, j = o.Length - 1; i < o.Length; j = i++)
                if ((o[i].z > p.z) != (o[j].z > p.z) && p.x < o[i].x + (p.z - o[i].z) * (o[j].x - o[i].x) / (o[j].z - o[i].z))
                    inside = !inside;
            return inside;
        }

        // How far apart, at the least, a blade and the other arm's handle stay beyond the boss.
        public const double BladeHandleClear = 0.5;

        // How far a loop's middle lies from the middle line when its pair stands `angle` degrees open.
        public static double LoopOut(double angle)
        {
            double a = angle * Math.PI / 180.0;
            return LoopAside * Math.Cos(a) + LoopAlong * Math.Sin(a);
        }

        // The least distance between the ends of the two pairs' blades on one side of the middle line, the first standing
        // `first` degrees open and the second `second`: TipGap were both shut.
        public static double TipDistance(double first, double second)
        {
            double best = double.MaxValue;
            for (int i = 0; i <= 4; i++)
                for (int k = 0; k <= 4; k++)
                {
                    double xi = BladeSeam / 2 + (BladeTip - BladeSeam / 2) * i / 4.0, xk = BladeSeam / 2 + (BladeTip - BladeSeam / 2) * k / 4.0;
                    double dx = ArmX(0, ArmOn(0, 1), xi, BladeLength, first) - ArmX(1, ArmOn(1, 1), xk, BladeLength, second);
                    double dz = ArmZ(0, xi, BladeLength, first) - ArmZ(1, xk, BladeLength, second);
                    best = Math.Min(best, Math.Sqrt(dx * dx + dz * dz));
                }
            return best;
        }

        public static double TipDistanceAt(double t) => TipDistance(ShearAngle(0, t), ShearAngle(1, t));

        // ------------------------------------------------------------------ the lamps

        // HopGap: a drop a pawn hops at a run without thinking; ReachGap: one a sprint's jump still gets over.
        public const double HopGap = 1.2, ReachGap = 2.0, TipCueAhead = 2.0;

        // By a pair's floor: green while its loops are a hop from the floor, blinking while a sprint's jump still reaches
        // them, red while they are too far.
        public static Cue ShearHandleCue(int shear, double t)
        {
            double gap = HandleGap(ShearAngle(shear, t));
            return gap <= HopGap ? Cue.Go : gap <= ReachGap ? Cue.Warn : Cue.Stop;
        }

        // On the two bosses: green while the blades' points are a hop apart, blinking TipCueAhead before that, else red.
        public static Cue ShearTipCue(double t)
        {
            if (TipDistanceAt(t) <= HopGap) return Cue.Go;
            for (int i = 1; i <= 10; i++)
                if (TipDistanceAt(t + TipCueAhead * i / 10) <= HopGap) return Cue.Warn;
            return Cue.Stop;
        }
    }
}
