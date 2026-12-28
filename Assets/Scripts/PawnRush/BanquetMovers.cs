using System;
using ChessFight.Gameplay;
using ChessFight.Network;
using UnityEngine;

namespace ChessFight.PawnRush
{
    // The grand banquet hall's moving things (대연회장, R815 design v0.4, R816 grey box). Each pose is a pure function of the
    // shared obstacle clock (HANDOFF rule 7), so every PC sees them in the same place without a packet, and whoever stands
    // on one or hangs on it is carried through IMovingSurface (Obstacle). The numbers are in GrandBanquetHallBuilder and
    // Docs/PawnRush/PAWN_RUSH_BANQUET_HALL_DESIGN_v0.4.md; ArtSource/PawnRush/BanquetHall/banquet_layout.py has the same
    // time functions.
    //
    // R1059 (the section's relief, the user's pick of R1055 - an easy way where a beat stays hard once its obstacle
    // stops): the waiters, the cloche lifts and the waltz do not stop but carry gently (Ease, from the shared clock:
    // BanquetEasyRules has the numbers and the moment each PC switches over, and is tested without Unity).

    // 1. A waiter of the parade: walks up the waiters' lane at a steady pace, out of the kitchen and in at the pantry door,
    //    and is back at the kitchen door the moment he is through it (a cut, not a walk back: JumpsBetween). His tray and
    //    the plate stack on it are the things to ride and climb.
    //    R1059: eased (the relief), he walks a gap and stands, a gap every 6.6 s, on every PC at the same moments - one of
    //    them stands with his tray level with the counter's edge, one beside the long table with his tray lifted to its
    //    height (his whole root rises, the tray and the stack and whoever stands on them with it; BanquetWaiterBody keeps
    //    his body on the floor).
    public sealed class BanquetWaiter : Obstacle
    {
        [SerializeField] float lane = 49f, speed = 2.2f, offset;
        double easeFrom = double.PositiveInfinity;

        public float Lane => lane;
        public float Speed => speed;
        public bool Eased => !double.IsPositiveInfinity(easeFrom);
        // The moment this PC's parade switched (or will switch) to walking and standing.
        public double EasedFrom => easeFrom;

        // Call on an INACTIVE object placed where it is at clock 0 - `offset` metres along the lane from its start - before
        // Awake evaluates the first pose.
        public void Configure(float laneMetres, float metresPerSecond, float offsetMetres)
        {
            lane = laneMetres;
            speed = metresPerSecond;
            offset = offsetMetres;
        }

        // R1127 ⑦ (12-28): the follow camera looks through the parade - tray, plates and body - as through the gallery's carried
        // frames (R287's rule for a part that only sweeps past). The trays are 3 m wide, so they counted as walls: whoever had dropped
        // off the counter beside one had the view come in from 6 m to 2 m each time a waiter walked past. Pieces stand on them and
        // climb them as before.
        protected override void Awake()
        {
            base.Awake();
            foreach (var c in GetComponentsInChildren<Collider>(true)) LookThrough(c.gameObject);
            LookThrough(gameObject);   // (and no camera shell for the model hung under it: CameraShells)
        }

        static void LookThrough(GameObject part)
        {
            if (!part.TryGetComponent(out Game.CameraSeeThrough _)) part.AddComponent<Game.CameraSeeThrough>();
        }

        // R1059: the relief. From the parade's first seam after `relief` (every waiter a gap short of a stand, at full pace)
        // he walks and stands.
        public void Ease(double relief)
        {
            if (Eased) return;
            easeFrom = BanquetEasyRules.WaiterFrom(relief, speed, lane / 4.0, BanquetEasyRules.WaiterStand);
        }

        // Metres he has walked at `time` (not wrapped: `offset` at clock 0) and how high his tray is lifted.
        public double Walked(double time, out double lift)
        {
            if (time < easeFrom)
            {
                lift = 0.0;
                return speed * time + offset;
            }
            return BanquetEasyRules.WaiterWalked(time, easeFrom, offset, out lift, speed, lane / 4.0, lane);
        }

        // Metres from the lane's start at `time`.
        public double Along(double time)
        {
            double d = Walked(time, out _) % lane;
            return d < 0.0 ? d + lane : d;
        }

        // How high his tray is lifted at `time` (R1059), and as drawn this frame (his root over where it was built).
        public float Lift(double time)
        {
            Walked(time, out double lift);
            return (float)lift;
        }

        public float Raised => Vector3.Dot(transform.position - StartPosition, StartRotation * Vector3.up);

        long Lap(double time) => (long)Math.Floor(Walked(time, out _) / lane);

        protected override void Evaluate(double time, out Vector3 position, out Quaternion rotation)
        {
            double along = Walked(time, out double lift) % lane;
            if (along < 0.0) along += lane;
            rotation = StartRotation;
            position = StartPosition + StartRotation * new Vector3(0f, (float)lift, (float)(along - offset));
        }

        protected override bool JumpsBetween(double from, double to) => Lap(from) != Lap(to);
    }

    // 3. A cloche lift at the long table's north end (R825, the user's idea after the first grey box: "엘리베이터처럼 닫히고
    //    접시 째 올리고 뚜껑이 열리고, 뚜껑이 닫히고 내려와서 열리면 다시 플레이어들이 탑승"). The platter is a floor and the
    //    cloche a hollow dome over it; together they are a dish lift up to the royal dais:
    //      open at the table (board) -> the cloche comes down over the platter -> both rise to the dais -> the cloche lifts
    //      off (step out onto the dais) -> it comes down -> both go down -> it lifts off at the table -> board again.
    //    The first grey box's cloche lifted with pawns on its rim, and the stop threw them up (the user: "슈퍼점프") and over
    //    the course; inside the shut cloche nobody can be thrown, and nothing is stood on but the platter. Two parts on one
    //    clock: the platter (the floor that rises) and the cloche (the platter's height plus its own lift).
    //    R1059: eased (the relief), it stands open 6 s at the table and 6 s at the dais instead of 3 and 2.6, on every PC
    //    alike once each has switched - where both cycles stand open at the same level, never mid-ride (R960 stopped it at
    //    the dais for good). Its heights are BanquetEasyRules.LiftHeights' (the plain cycle's too, in double: on the
    //    shared clock a float period drifts).
    public sealed class ClocheLift : Obstacle
    {
        public enum Part { Platter, Cloche }

        [SerializeField] Part part;
        [SerializeField] float rise = 5.9f, open = 2f, delay;
        [SerializeField] float board = 3f, top = 2.6f;
        [SerializeField] float easyDelay;
        double easeFrom = double.PositiveInfinity;

        const float Shut = (float)BanquetEasyRules.LiftShut, Up = (float)BanquetEasyRules.LiftUp;

        public Part Which => part;
        public float Rise => rise;
        public float Open => open;
        public bool Eased => !double.IsPositiveInfinity(easeFrom);
        // The moment this PC's lift switched (or will switch) to the easy cycle.
        public double EasedFrom => easeFrom;

        bool EasyAt(double time) => time >= easeFrom;
        double BoardAt(double time) => EasyAt(time) ? BanquetEasyRules.EasyLiftBoard : board;
        double TopAt(double time) => EasyAt(time) ? BanquetEasyRules.EasyLiftTop : top;
        double PeriodAt(double time) => BanquetEasyRules.LiftPeriod(BoardAt(time), TopAt(time));
        double Now => ObstacleClock.Now + phase;

        // board -> shut -> up -> open -> top (out) -> shut -> down -> open, back to board: the cycle running now.
        public float Period => (float)PeriodAt(Now);

        // R844 (the hall's sounds, GrandBanquetHallSound): seconds into this lift's cycle at `time`, and its moments -
        // the cloche starts down over the platter at the table (BoardEnds) and at the dais (TopEnds), touches it
        // (ShutAtTable, ShutAtTop: the platter starts up / down), lifts off at the dais (UpEnds) and at the table (DownEnds).
        // R1059: in the cycle that runs at that time (the moments: the one that runs now).
        public float CycleAt(double time)
        {
            double period = PeriodAt(time), u = (time - (EasyAt(time) ? easyDelay : delay)) % period;
            return (float)(u < 0.0 ? u + period : u);
        }

        // R1059: true if this PC's lift switched cycles between the two times (a sound would read the change as a turn).
        public bool Switched(double from, double to) => from < easeFrom && to >= easeFrom;

        public float BoardEnds => (float)BoardAt(Now);
        public float ShutAtTable => BoardEnds + Shut;
        public float UpEnds => ShutAtTable + Up;
        public float TopEnds => UpEnds + Shut + (float)TopAt(Now);
        public float ShutAtTop => TopEnds + Shut;
        public float DownEnds => ShutAtTop + Up;

        // Call on an INACTIVE object placed where it is with the platter down and the cloche open over it.
        public void Configure(Part which, float riseMetres, float openMetres, float delaySeconds)
        {
            part = which;
            rise = riseMetres;
            open = openMetres;
            delay = delaySeconds;
        }

        // R1059: the relief. `easyDelaySeconds` sets the easy cycle on the clock (the two lifts half of it apart); a
        // platter and its cloche, given the same, switch at the same moment.
        public void Ease(double relief, float easyDelaySeconds)
        {
            if (Eased) return;
            easyDelay = easyDelaySeconds;
            easeFrom = BanquetEasyRules.LiftFrom(relief, delay, easyDelay, board, top);
        }

        // The platter's height over the table, and the cloche's over the platter (0 shut, `open` lifted off), at `time`.
        // A cosine ease: 5.9 m in 2.2 s starts and stops at 6 m/s2, under gravity, so nobody inside leaves the floor.
        public void Heights(double time, out float platter, out float cloche)
        {
            bool easy = EasyAt(time);
            double b = BoardAt(time), t = TopAt(time), period = BanquetEasyRules.LiftPeriod(b, t);
            double u = (time - (easy ? easyDelay : delay)) % period;
            if (u < 0.0) u += period;
            BanquetEasyRules.LiftHeights(u, b, t, rise, open, out double p, out double c);
            platter = (float)p;
            cloche = (float)c;
        }

        protected override void Evaluate(double time, out Vector3 position, out Quaternion rotation)
        {
            Heights(time, out float platter, out float cloche);
            rotation = StartRotation;
            // Built with the platter down and the cloche open: the cloche's own lift counts from there.
            float y = part == Part.Platter ? platter : platter + cloche - open;
            position = StartPosition + StartRotation * new Vector3(0f, y, 0f);
        }
    }

    // 4. The waltz. The couples go round the dance floor anticlockwise along a rounded rectangle (the line of dance) and
    //    each couple turns clockwise about its middle at the rate that makes the queen stand still whenever she is on the
    //    outside: v = SPIN * PAIR. She stops every 2 pi PAIR along the way, so every Stop / Speed seconds some queen stands
    //    still at the same places - in front of the dais (where a pawn steps across onto her) and in front of the stage
    //    (where it gets off).
    //    R1027 (the user 12-09: "왈츠는 여왕 옷깃이나 어깨를 잡는 걸로 해줘. 그리고 계단보단 왈츠를 추는 여왕들의 사이즈를
    //    키우던, 원래 있던 복도의 높이를 낮추던 해서 높이를 맞춰줘" - a pawn went down 3 m from the gallery to board and
    //    stood on a spinning queen, and the stair of R1026's proposal was turned down): every couple is the old one made
    //    Grow times bigger, all ways alike (the figurines keep their shapes), so a queen's shoulders are as high as the
    //    dais's gallery: a pawn steps 0.75 m across onto them and takes hold of her gold collar (GrabOnly), which carries
    //    it round. Bigger couples fill the floor with fewer of them: seven, not ten. The track is as far out as the floor
    //    lets it be - the drawn skirt (its widest, flared on the beat: 2.28 m round her axis, 7.3 m up) 0.1 m from the
    //    dais's drawn face and 0.05 m from the stage's, a shoulder 0.75 m from the dais's edge, the hem clear of the
    //    screens and the pedestal 0.1 m from the long table's chairs - and its corners take what is left
    //    (ArtSource/PawnRush/BanquetHall/banquet_waltz_r1027.py).
    public static class BanquetWaltz
    {
        public const int Couples = 7;
        // How much bigger than the figurines' own size (their shoulders at 7.4 m): to the dais's height.
        public const float Grow = GrandBanquetHallBuilder.DaisY / GrandBanquetHallBuilder.StageY;
        // The queen's shoulders (the floor a pawn rides on, round her collar) and their radius; the drawn hem's widest.
        public const float Shoulder = GrandBanquetHallBuilder.DaisY, ShoulderR = 1.3f * Grow, HemR = 1.61f * Grow * 1.09f;
        public const float Pair = 1.9f * Grow, Speed = 2.5f;
        public const float TrackW = -14.7f, TrackE = 6.83f, TrackS = 11.34f, TrackN = 50.75f, BoardX = -4.25f;
        public static readonly float Stop = 2f * Mathf.PI * Pair, Spin = Speed / Pair;
        // The corner radius that makes the way round exactly Couples stops long, so the whole dance repeats every lap.
        public static readonly float Radius = (2f * (TrackE - TrackW) + 2f * (TrackN - TrackS) - Couples * Stop) / (8f - 2f * Mathf.PI);
        public static readonly float Length = Couples * Stop, Lap = Couples * Stop / Speed;
        static readonly float BoardS = TrackE - Radius - BoardX;
        // R1027: where a pawn gets off - the first time couple 0's queen stands still on the west straight, in front of
        // the stage's north end (the stage's alighting lamps), 5.0 s after the dais. R1045: onto the rostrum there, level
        // with her shoulders. Her next stop, 6.7 s on, is beside the big kettledrum (its head 1 m over her shoulders): no
        // way off there any more (R1027 let a pawn down onto the stage's south end).
        public const int AlightStop = 0, StageStops = 1;
        public static readonly float AlightAt = (.75f + AlightStop) * Stop / Speed;
        public static Vector2 AlightQueen => Queen(0, AlightAt);

        // (x, z) of the way round the floor `s` metres on from the north straight's east end, anticlockwise from above.
        public static Vector2 Track(double s)
        {
            float r = Radius, w = TrackW, e = TrackE, so = TrackS, n = TrackN;
            double left = s % Length;
            if (left < 0.0) left += Length;
            float d = (float)left, quarter = .5f * Mathf.PI * r;
            Vector2 Line(Vector2 a, Vector2 b, float k) => Vector2.Lerp(a, b, k);
            Vector2 Arc(Vector2 c, float startDeg, float along)
            {
                float a = startDeg * Mathf.Deg2Rad + along / r;
                return new Vector2(c.x + r * Mathf.Cos(a), c.y + r * Mathf.Sin(a));
            }
            float north = (e - r) - (w + r), side = (n - r) - (so + r);
            if (d <= north) return Line(new Vector2(e - r, n), new Vector2(w + r, n), d / north);
            d -= north;
            if (d <= quarter) return Arc(new Vector2(w + r, n - r), 90f, d);
            d -= quarter;
            if (d <= side) return Line(new Vector2(w, n - r), new Vector2(w, so + r), d / side);
            d -= side;
            if (d <= quarter) return Arc(new Vector2(w + r, so + r), 180f, d);
            d -= quarter;
            if (d <= north) return Line(new Vector2(w + r, so), new Vector2(e - r, so), d / north);
            d -= north;
            if (d <= quarter) return Arc(new Vector2(e - r, so + r), 270f, d);
            d -= quarter;
            if (d <= side) return Line(new Vector2(e, so + r), new Vector2(e, n - r), d / side);
            d -= side;
            return Arc(new Vector2(e - r, n - r), 0f, Mathf.Min(d, quarter));
        }

        // The couple's middle (x, z) and the queen's bearing (radians from +x toward +z) at `time`; couple 0's queen stands
        // still in front of the dais at clock 0.
        public static void Pose(int couple, double time, out Vector2 middle, out float bearing)
        {
            double t = time % Lap;
            if (t < 0.0) t += Lap;
            middle = Track(BoardS + couple * Stop + Speed * t);
            bearing = .5f * Mathf.PI - Spin * (float)t;
        }

        public static Vector2 Queen(int couple, double time)
        {
            Pose(couple, time, out var middle, out float bearing);
            return middle + Pair * new Vector2(Mathf.Cos(bearing), Mathf.Sin(bearing));
        }

        // R1059 (the relief, BanquetEasyRules): a dance period - a queen standing at the boarding place to the next - in
        // double from the very Lap the poses are reduced by (on the shared clock anything else drifts off the stops).
        public static double Period => (double)Lap / Couples;

        // The dance's time (what Pose takes) at clock `time`, the waltz eased to its stands from `from`: the clock before.
        public static double Dance(double time, double from) =>
            time < from ? time : BanquetEasyRules.WaltzDance(time, from, Period, AlightAt);

        // Which couple's queen stands at the boarding place (stop 0) or the rostrum's (1) at dance time `dance`.
        public static int CoupleAt(double dance, int stop) =>
            BanquetEasyRules.WaltzCoupleAt(dance, Period, stop == 0 ? 0.0 : AlightAt, Couples);
    }

    // R1059: eased (the relief), the whole floor eases to a stand whenever a queen stands at the dais's boarding place or
    //    at the rostrum, and stands 2.6 s while she lets her gold gate down over the gap (BanquetQueenGate) - from a seam
    //    of the shared clock, so every PC's couples dance the same once each has switched.
    public sealed class WaltzCouple : Obstacle
    {
        [SerializeField] int couple;
        double easeFrom = double.PositiveInfinity;

        public int Couple => couple;
        public bool Eased => !double.IsPositiveInfinity(easeFrom);
        // The moment this PC's waltz switched (or will switch) to standing at the stops.
        public double EasedFrom => easeFrom;

        // Call on an INACTIVE object, a child of the section's content, before Awake.
        public void Configure(int index) => couple = index;

        // R1059: the relief - every couple given the same moment works out the same seam.
        public void Ease(double relief)
        {
            if (Eased) return;
            easeFrom = BanquetEasyRules.WaltzFrom(relief, BanquetWaltz.Period);
        }

        // The dance's time at clock `time` (BanquetWaltz.Pose's).
        public double Dance(double time) => BanquetWaltz.Dance(time, easeFrom);

        // Where this couple's queen is (x, z) at clock `time`.
        public Vector2 Queen(double time) => BanquetWaltz.Queen(couple, Dance(time));

        // The queen stands at local +x, the king at -x: a turn of -bearing about y puts local +x on the bearing.
        protected override void Evaluate(double time, out Vector3 position, out Quaternion rotation)
        {
            BanquetWaltz.Pose(couple, Dance(time), out var middle, out float bearing);
            var frame = transform.parent;
            var local = new Vector3(middle.x, 0f, middle.y);
            var turn = Quaternion.Euler(0f, -bearing * Mathf.Rad2Deg, 0f);
            position = frame != null ? frame.TransformPoint(local) : local;
            rotation = frame != null ? frame.rotation * turn : turn;
        }
    }
}
