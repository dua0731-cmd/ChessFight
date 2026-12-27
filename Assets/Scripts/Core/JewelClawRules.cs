using System;
using System.Collections.Generic;

namespace ChessFight.Network
{
    // What a claw of the royal jewel workshop's west row does now (R1123, 2026-12-22).
    public enum JewelClawPhase { Watch, Track, Lock, Drop, Shut, Lift, Carry, Let, Back, Rest }

    // One pawn on the causeway as a claw sees it (the workshop's frame, metres and m/s).
    public struct JewelClawSeen
    {
        public int Id;
        public double X, Z, VX, VZ;
    }

    public struct JewelClawState
    {
        public JewelClawPhase Phase;
        public double Since;      // when the phase began, on the shared obstacle clock
        public double X, Z;       // where the hub is over the causeway; it stays there from Lock to Lift
        public double VX, VZ;
        public double Low;        // 0 at its watching height .. 1 at its aiming height (Watch and Track only)
        public int Target;        // whom it follows (the PC that judges only); -1 nobody
        public bool Judged;       // this grab has been judged
        public bool Held;         // somebody hangs in its jaws
    }

    // The claws that pick PLAYERS (the user, 12-22: "뽑기는 보석 말고 플레이어 추적 시스템을 넣어서 플레이어를 뽑기로 바꿔줘"): each of
    // three cranes over the causeway minds its own stretch of it. It watches, swaying along its stretch, until a pawn comes
    // near; then its hub follows that pawn (Track) and, over the last of it, gets ahead of a running one by what the grab will
    // take; it stops dead with its jaws wide (Lock), falls (Drop) and shuts (Shut). Whoever stands within GrabR of the spot it
    // stopped over when the jaws meet (GrabAt into Shut) is lifted, carried west over the dust pit and let go. A miss: up
    // empty and a rest.
    //
    // How to dodge: from Lock to the jaws a pawn has Warning (1.05 s). One running straight on is caught (LeadMost is ahead of
    // it), one that stops as it locks, turns back or came sprinting is not; one that stands still has to step GrabR aside.
    //
    // Pure: the PC that judges (ObstacleClock.Authority) steps it with whom it sees; the others get NetBytes a claw (Write,
    // Read) and only let the timed phases run on (Advance). A phase's start travels as a time on the shared clock, not as an
    // age, so the jaws fall at the same moment on every PC whatever the packet's delay.
    public static class JewelClawRules
    {
        public const int Count = 3, NetBytes = 4;

        // The causeway (its x) and the claws' stretches (the middle of each, m).
        public const double CauseX0 = -25, CauseX1 = -23, HomeX = -24, DropX = -28.5;
        public const double Zone = 5.5, Travel = 1.7, ReachX0 = -24.6, ReachX1 = -24;
        public const double SeeBefore = 4.95, SeeAfter = 2.85, SeeSide = .25, SeeLow = -.6, SeeHigh = 1.6;
        public static double HomeZ(int k) => 16 + Zone * k;

        // The hub's heights: watching, aiming, wound up before it falls, down. (12-27, the user: "집게 구조물을 약간만 더 내려줘 지금
        // 플레이어가 집게 구조물을 잘 못볼 거 같아": 6 and 4.6 before - above the game camera's picture, most of all
        // with the camera set near: at 3.4 m back nothing of a claw over its own pawn was on the screen.)
        public const double HighY = 4.5, AimY = 3.4, WindUp = .35, LowY = 1.5;
        public const double GrabR = 1.1;

        // Seconds.
        public const double TrackLeast = 1.1, TrackMost = 2.6, LockS = .6, DropS = .32, ShutS = .3, GrabAt = .13, LiftS = .85, CarryS = 1.2,
                            LetS = .5, BackS = 1.1, RestS = 1.1, LowerS = 1;
        public static double Warning => LockS + DropS + GrabAt;

        // How it moves over the causeway: following (m/s, m/s2) and swaying while it watches.
        public const double TrackV = 6, TrackA = 26, WatchV = 1, WatchA = 2.5, Follow = 5;
        public const double SwayAmp = 1.2, SwayT = 8;
        // The lead: none at first (it comes over the pawn), all of it by LeadFrom + LeadS into Track; LeadMost at most.
        public const double LeadFrom = .4, LeadS = .6, LeadMost = 2.6, LockNear = .2;

        const double NetTick = 1.0 / 50, NetWrap = 256 * NetTick, NetAhead = .25, NetX0 = -25, NetXStep = 1.2 / 255, NetZStep = 4.0 / 255;

        public static double Ease(double u)
        {
            u = Clamp(u, 0, 1);
            return u * u * (3 - 2 * u);
        }

        static double Clamp(double v, double a, double b) => v < a ? a : v > b ? b : v;
        static double Mod(double a, double m) { double r = a % m; return r < 0 ? r + m : r; }

        public static double SwayZ(int k, double now) => HomeZ(k) + SwayAmp * Math.Sin(2 * Math.PI * (Mod(now, SwayT) / SwayT + k / 3.0));

        public static JewelClawState Start(int k, double now) =>
            new JewelClawState { Phase = JewelClawPhase.Watch, Since = now, X = HomeX, Z = SwayZ(k, now), Target = -1 };

        // Whether claw k minds a pawn whose feet are here: on the causeway, not in the air over it, in its stretch or coming to it.
        public static bool Sees(int k, double x, double y, double z) =>
            x > CauseX0 - SeeSide && x < CauseX1 + SeeSide && y > SeeLow && y < SeeHigh && z > HomeZ(k) - SeeBefore && z < HomeZ(k) + SeeAfter;

        // Where the hub should be to grab `one` with `lead` (0 .. 1) of the way it goes until the jaws meet.
        public static void Aim(int k, in JewelClawSeen one, double lead, out double x, out double z)
        {
            double along = Clamp(one.VZ * Warning, -LeadMost, LeadMost) * lead, across = Clamp(one.VX * Warning, -LeadMost, LeadMost) * lead;
            x = Clamp(one.X + across, ReachX0, ReachX1);
            z = Clamp(one.Z + along, HomeZ(k) - Travel, HomeZ(k) + Travel);
        }

        public static double LeadAt(double inTrack) => Ease((inTrack - LeadFrom) / LeadS);

        // One step on the PC that judges. `seen`: the pawns claw k Sees.
        public static void Step(ref JewelClawState s, int k, double now, double dt, IReadOnlyList<JewelClawSeen> seen)
        {
            Advance(ref s, k, now);
            if (s.Phase == JewelClawPhase.Watch)
            {
                int near = Nearest(s, seen);
                if (near >= 0)
                {
                    s.Target = seen[near].Id;
                    Enter(ref s, JewelClawPhase.Track, now);
                }
            }
            if (s.Phase == JewelClawPhase.Track)
            {
                int i = Index(seen, s.Target);
                if (i < 0)
                {
                    i = Nearest(s, seen);
                    if (i < 0) { s.Target = -1; Enter(ref s, JewelClawPhase.Watch, now); }
                    else { s.Target = seen[i].Id; s.Since = now; }
                }
                if (i >= 0)
                {
                    var one = seen[i];
                    double t = now - s.Since;
                    Aim(k, one, LeadAt(t), out double x, out double z);
                    bool held = z <= HomeZ(k) - Travel || z >= HomeZ(k) + Travel;   // at the end of its stretch: it waits there
                    Move(ref s, x, z, 0, held ? 0 : one.VZ, TrackV, TrackA, dt);
                    Lower(ref s, dt);
                    double offX = s.X - x, offZ = s.Z - z;
                    // Only at one it can reach: where that pawn will be must be under the jaws.
                    double thereX = one.X + one.VX * Warning, thereZ = one.Z + Clamp(one.VZ * Warning, -LeadMost, LeadMost);
                    bool within = Flat(thereX - s.X, thereZ - s.Z) < GrabR;
                    if (within && s.Low >= 1 && (t >= TrackLeast && offX * offX + offZ * offZ < LockNear * LockNear || t >= TrackMost))
                        Enter(ref s, JewelClawPhase.Lock, now);
                }
            }
            if (s.Phase == JewelClawPhase.Watch)
            {
                Move(ref s, HomeX, SwayZ(k, now), 0, 0, WatchV, WatchA, dt);
                Lower(ref s, dt);
            }
        }

        // The timed phases (every PC): Lock, Drop, Shut, Lift, then Carry, Let, Back with somebody or Rest without, and Watch.
        public static void Advance(ref JewelClawState s, int k, double now)
        {
            for (int guard = 0; guard < 8; guard++)
            {
                double length = Length(s.Phase);
                if (length <= 0 || now - s.Since < length) return;
                double end = s.Since + length;
                switch (s.Phase)
                {
                    case JewelClawPhase.Lock: Enter(ref s, JewelClawPhase.Drop, end); break;
                    case JewelClawPhase.Drop: s.Judged = false; s.Held = false; Enter(ref s, JewelClawPhase.Shut, end); break;
                    case JewelClawPhase.Shut: Enter(ref s, JewelClawPhase.Lift, end); break;
                    case JewelClawPhase.Lift: Enter(ref s, s.Held ? JewelClawPhase.Carry : JewelClawPhase.Rest, end); break;
                    case JewelClawPhase.Carry: s.Held = false; Enter(ref s, JewelClawPhase.Let, end); break;
                    case JewelClawPhase.Let: Enter(ref s, JewelClawPhase.Back, end); break;
                    case JewelClawPhase.Back:
                        s.X = HomeX;
                        Enter(ref s, JewelClawPhase.Watch, end);
                        break;
                    case JewelClawPhase.Rest: Enter(ref s, JewelClawPhase.Watch, end); break;
                }
            }
        }

        // 0: no set length (Watch, Track).
        public static double Length(JewelClawPhase p)
        {
            switch (p)
            {
                case JewelClawPhase.Lock: return LockS;
                case JewelClawPhase.Drop: return DropS;
                case JewelClawPhase.Shut: return ShutS;
                case JewelClawPhase.Lift: return LiftS;
                case JewelClawPhase.Carry: return CarryS;
                case JewelClawPhase.Let: return LetS;
                case JewelClawPhase.Back: return BackS;
                case JewelClawPhase.Rest: return RestS;
                default: return 0;
            }
        }

        // Whether the jaws meet now (once a grab): the PC that judges then asks Catches for everybody and sets Held.
        public static bool Judges(ref JewelClawState s, double now)
        {
            if (s.Judged || s.Phase != JewelClawPhase.Shut || now - s.Since < GrabAt) return false;
            s.Judged = true;
            return true;
        }

        public static bool Catches(in JewelClawState s, double x, double z) => Flat(x - s.X, z - s.Z) <= GrabR;

        // Where the hub is.
        public static void Hub(in JewelClawState s, double now, out double x, out double y, out double z)
        {
            double t = now - s.Since;
            x = s.X;
            z = s.Z;
            switch (s.Phase)
            {
                case JewelClawPhase.Lock: y = AimY + WindUp * Ease(t / (LockS * .7)); break;
                case JewelClawPhase.Drop: { double u = Clamp(t / DropS, 0, 1); y = AimY + WindUp + (LowY - AimY - WindUp) * u * u; break; }
                case JewelClawPhase.Shut: y = LowY; break;
                case JewelClawPhase.Lift: y = LowY + (HighY - LowY) * Ease(t / LiftS); break;
                case JewelClawPhase.Carry: y = HighY; x = s.X + (DropX - s.X) * Ease(t / CarryS); break;
                case JewelClawPhase.Let: y = HighY; x = DropX; break;
                case JewelClawPhase.Back: y = HighY; x = DropX + (HomeX - DropX) * Ease(t / BackS); break;
                case JewelClawPhase.Rest: y = HighY; break;
                default: y = HighY + (AimY - HighY) * Ease(s.Low); break;
            }
        }

        // How open the jaws are: 0 shut .. 1 wide. HeldOpen is how far they close on a body.
        public const double IdleOpen = .12, TrackOpen = .4, HeldOpen = .2;
        public static double Open(in JewelClawState s, double now)
        {
            double t = now - s.Since;
            switch (s.Phase)
            {
                case JewelClawPhase.Lock: return TrackOpen + (1 - TrackOpen) * Ease(t / .16);
                case JewelClawPhase.Drop: return 1;
                case JewelClawPhase.Shut: return 1 + (HeldOpen - 1) * Ease(t / (GrabAt + .07));
                case JewelClawPhase.Lift: return s.Held ? HeldOpen : HeldOpen * (1 - Ease(t / .2));
                case JewelClawPhase.Carry: return HeldOpen;
                case JewelClawPhase.Let: return t < .3 ? HeldOpen + (1 - HeldOpen) * Ease(t / .12) : 1 + (IdleOpen - 1) * Ease((t - .3) / (LetS - .3));
                case JewelClawPhase.Rest: return IdleOpen * Ease(t / RestS);
                default: return IdleOpen + (TrackOpen - IdleOpen) * Ease(s.Low);
            }
        }

        // ------------------------------------------------------------------ online

        // The phase and Held; the phase's start on the shared clock (NetTick steps, wrapped); the spot.
        public static void Write(ref NetBlock block, int k, in JewelClawState s)
        {
            block.U8((int)s.Phase | (s.Held ? 16 : 0));
            block.U8((int)Math.Floor(Mod(s.Since, NetWrap) / NetTick) & 255);
            block.U8((int)Clamp(Math.Round((s.X - NetX0) / NetXStep), 0, 255));
            block.U8((int)Clamp(Math.Round((s.Z - HomeZ(k) + 2) / NetZStep), 0, 255));
        }

        // What a PC that does not judge makes of it at `now`; `before` is what it had (a phase already known keeps its start, and
        // the height it had come down to).
        public static JewelClawState Read(ref NetBlock block, int k, double now, in JewelClawState before)
        {
            int head = block.ReadU8(), tick = block.ReadU8(), x = block.ReadU8(), z = block.ReadU8();
            var s = before;
            s.Phase = (JewelClawPhase)Math.Min(head & 15, (int)JewelClawPhase.Rest);
            s.Held = (head & 16) != 0;
            s.X = NetX0 + x * NetXStep;
            s.Z = HomeZ(k) - 2 + z * NetZStep;
            s.VX = s.VZ = 0;
            s.Target = -1;
            s.Judged = true;
            double age = Mod(now - (tick + .5) * NetTick, NetWrap);
            if (age > NetWrap - NetAhead) age -= NetWrap;   // the other clock is a little ahead
            double since = now - age;
            s.Since = before.Phase == s.Phase && Math.Abs(before.Since - since) < 2 * NetTick ? before.Since : since;
            Advance(ref s, k, now);
            return s;
        }

        // How far down it is while it watches or follows (every PC runs this between packets).
        public static void Lower(ref JewelClawState s, double dt)
        {
            if (s.Phase == JewelClawPhase.Track) s.Low = Math.Min(1, s.Low + dt / LowerS);
            else if (s.Phase == JewelClawPhase.Watch) s.Low = Math.Max(0, s.Low - dt / LowerS);
        }

        // ------------------------------------------------------------------

        static double Flat(double x, double z) => Math.Sqrt(x * x + z * z);

        static void Enter(ref JewelClawState s, JewelClawPhase p, double at)
        {
            s.Phase = p;
            s.Since = at;
            if (p != JewelClawPhase.Watch && p != JewelClawPhase.Track) { s.Low = p >= JewelClawPhase.Lift ? 0 : 1; s.VX = s.VZ = 0; }
            if (p == JewelClawPhase.Watch || p == JewelClawPhase.Rest || p == JewelClawPhase.Back) s.Target = -1;
        }

        static void Move(ref JewelClawState s, double x, double z, double goalVX, double goalVZ, double most, double accel, double dt)
        {
            s.VX = Toward(s.VX, Clamp(goalVX + (x - s.X) * Follow, -most, most), accel * dt);
            s.VZ = Toward(s.VZ, Clamp(goalVZ + (z - s.Z) * Follow, -most, most), accel * dt);
            s.X += s.VX * dt;
            s.Z += s.VZ * dt;
        }

        static double Toward(double v, double to, double step) => v + Clamp(to - v, -step, step);

        static int Index(IReadOnlyList<JewelClawSeen> seen, int id)
        {
            for (int i = 0; seen != null && i < seen.Count; i++) if (seen[i].Id == id) return i;
            return -1;
        }

        static int Nearest(in JewelClawState s, IReadOnlyList<JewelClawSeen> seen)
        {
            int best = -1;
            double least = double.MaxValue;
            for (int i = 0; seen != null && i < seen.Count; i++)
            {
                double d = Flat(seen[i].X - s.X, seen[i].Z - s.Z);
                if (d < least) { least = d; best = i; }
            }
            return best;
        }
    }
}
