// R1121 2026-12-23: how often the four elephants catch, by who crosses and how (the user: "이 구간이 너무 쉬어서 더 많이
// 붙잡히게 하면 좋을 듯"). A simulation, nobody ran it: the device (HuntingElephant, RoyalMenagerieTimes.Elephants.cs) copied by
// hand and guessed pawns nearer a player than menagerie_elephants.py's: 22 m/s^2 legs, 8 s of stamina, most holding sprint
// (3.6 m/s), on the decals' way, straight from gate to gate or along a fence. Change a number there, change it here.
// 2026-12-25: this is the device as it was on 12-23. Since then its walk is another (Steer, WakeT, StopGap, RestIn 55, the
// rests), and bench/ (xc.sh) measures the real sources instead of a copy: use that for the catch rate now.
//   dotnet run rm_elephant_difficulty.cs                       the 12-22 device and the new one side by side
//   dotnet run rm_elephant_difficulty.cs -- homeIn=.7 / homeIn=2.3 dodge=4    the new one with other numbers, a set after each /
using System.Globalization;
using static System.Math;

CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
var sets = new List<(string, Knobs)>();
if (args.Length == 0) { sets.Add(("OLD (12-22)", Knobs.Old())); sets.Add(("NEW (12-23)", new Knobs())); }
else
    foreach (var part in string.Join(" ", args).Split('/'))
    {
        var k = part.Contains("old") ? Knobs.Old() : new Knobs();
        foreach (var a in part.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            if (a.Contains('=')) typeof(Knobs).GetField(a.Split('=')[0])!.SetValue(k, double.Parse(a.Split('=')[1]));
        sets.Add((part.Trim(), k));
    }
bool brief = sets.Count > 2;
var cases = new (string kind, int n, double spread)[]
{
    ("mix", 6, 4), ("good", 6, 4), ("good", 1, 0), ("straight sprint", 1, 0), ("straight run", 1, 0), ("way sprint", 1, 0), ("mix", 12, 6),
    ("runners", 6, 4), ("way run", 1, 0), ("north sprint", 1, 0), ("south sprint", 1, 0),
};
foreach (var (name, k) in sets)
{
    Console.WriteLine(name);
    if (!brief) Console.WriteLine("  who                  caught twice  3+  | aimed never | lost(all) lost(caught) first  last | cross slowest | empty by elephant");
    foreach (var (kind, n, spread) in brief ? cases[..6] : cases)
    {
        int rounds = n > 1 ? 400 : 2000;
        var rows = new List<Row>[rounds];
        var per = new int[4];
        int miss = 0, stuck = 0;
        Parallel.For(0, rounds, i =>
        {
            var herd = Sim.Run(k, kind, n, spread, new Random(1000 + i), out var pawns);
            lock (per) { foreach (var e in herd) { per[e.I] += e.Catches; miss += e.Misses; } stuck += pawns.Count(p => double.IsNaN(p.Left)); }
            var done = pawns.Where(p => !double.IsNaN(p.Left)).OrderBy(p => p.Entered).ToList();
            rows[i] = done.Select((p, j) => new Row(j == 0, j == done.Count - 1, p.Caught, p.Locks, p.Lost, p.Left - p.Entered)).ToList();
        });
        var all = rows.SelectMany(r => r).ToList();
        double Pc(Func<Row, bool> f) => 100.0 * all.Count(f) / Max(1, all.Count);
        double Mean(Func<Row, bool> f, Func<Row, double> v) => all.Where(f).Select(v).DefaultIfEmpty(0).Average();
        Console.WriteLine($"  {kind,-16} x{n,-2} {Pc(r => r.Caught > 0),6:0.0} {Pc(r => r.Caught > 1),5:0.0} {Pc(r => r.Caught > 2),4:0.0} | {Mean(r => true, r => r.Locks),4:0.00} {Pc(r => r.Locks == 0),4:0}% |"
            + $" {Mean(r => true, r => r.Lost),6:0.00} {Mean(r => r.Caught > 0, r => r.Lost),8:0.00}     {Mean(r => r.First, r => r.Lost),5:0.00} {Mean(r => r.Last, r => r.Lost),5:0.00} |"
            + $" {Mean(r => true, r => r.Cross),5:0.0} {all.Max(r => r.Cross),5:0.0} | {100.0 * miss / Max(1, miss + per.Sum()),3:0}% [{string.Join(" ", per)}]{(stuck > 0 ? "  STUCK " + stuck : "")}");
    }
}

record Row(bool First, bool Last, int Caught, int Locks, double Lost, double Cross);

// The numbers of RoyalMenagerieTimes.Elephants.cs that set how hard it is (as there: "how hard the elephants are").
class Knobs
{
    public double sight = 9, lose = 11, walk = 1.2, turn = 50, leash = 4.6, reachMax = 5, cone = 35, side = 2, reachV = 3.2, reachAcc = 40;
    public double homeIn = 1.2, restIn = 40, ringLead = .45, ringMost = 1.2, aimLead = .8, paceEase = .2, spare = 8, dodge = 5, notice = .42;
    public double share = 0, backV = .8, retarget = 1.5, gateClear = 7.5, apart = 9.6, empty = 2.3, trumpet = 1.6;
    public static Knobs Old() => new Knobs { homeIn = 0, restIn = 0, ringLead = 0, ringMost = 0, aimLead = 0, spare = 4, dodge = 0, notice = 0, apart = 7.6 };
}

readonly record struct P2(double X, double Z)
{
    public static P2 operator +(P2 a, P2 b) => new(a.X + b.X, a.Z + b.Z);
    public static P2 operator -(P2 a, P2 b) => new(a.X - b.X, a.Z - b.Z);
    public static P2 operator *(P2 a, double s) => new(a.X * s, a.Z * s);
    public double Len => Sqrt(X * X + Z * Z);
    public double Dot(P2 o) => X * o.X + Z * o.Z;
    public P2 Norm => Len > 1e-9 ? this * (1 / Len) : new P2(0, 0);
    public P2 Clamp(double most) => Len > most ? this * (most / Len) : this;
}

static class Sim
{
    public const double Sq = 4.2, X0 = -4 * Sq, X1 = 4 * Sq, Z0 = -4 * Sq, Z1 = 4 * Sq, Dt = .02;   // z from the board's middle line
    public const double WalkAcc = 1.7, TurnWalk = 22, TurnAcc = 90, PaceFull = 20, PaceNone = 50, HoldPerM = 8, ClipFade = .12;
    public const double Fence = 3.9, ReachMin = 3, StopGap = 4.45, Lock = .45, GrabR = 1.6, ReachLead = 1, GrabNeck = .08;
    public const double Lift = 1.1, Stare = .35, Pull = .35, Spin = .83, Dizzy = 1, Lost = Lift + Stare + Pull + Spin + Dizzy;
    public static double YawOf(P2 d) => Atan2(d.X, d.Z) * 180 / PI;
    public static P2 Ahead(double yaw) => new(Sin(yaw * PI / 180), Cos(yaw * PI / 180));
    public static double Wrap(double a) => ((a + 180) % 360 + 360) % 360 - 180;
    public static bool On(P2 p, double m = 0) => p.X >= X0 - m && p.X <= X1 + m && p.Z >= Z0 - m && p.Z <= Z1 + m;

    public static List<Elephant> Run(Knobs k, string kind, int n, double spread, Random r, out List<Pawn> pawns)
    {
        var herd = Enumerable.Range(0, 4).Select(i => new Elephant(i, k, r)).ToList();
        pawns = new List<Pawn>();
        double t0 = r.NextDouble() * 336;
        for (int i = 0; i < n; i++)
        {
            double s = t0 + 5 + (n > 1 ? r.NextDouble() * spread : 0), pick = r.NextDouble();
            if (kind == "mix") pawns.Add(new Pawn(r, s, pick < .45 ? "way" : pick < .8 ? "straight" : pick < .9 ? "north" : "south", r.NextDouble() < .7, .45 + .5 * r.NextDouble(), .22, .5));
            else if (kind == "runners") pawns.Add(new Pawn(r, s, "way", false, .45 + .5 * r.NextDouble(), .22, .5));
            else if (kind == "good") pawns.Add(new Pawn(r, s, pick < .5 ? "way" : "straight", true, 1, .2, .32));
            else pawns.Add(new Pawn(r, s, kind.Split(' ')[0], kind.EndsWith("sprint"), 0, 9, 9) { Avoid = .3, Hesitant = 0 });
        }
        for (double t = t0; t < t0 + 100; t += Dt)
        {
            foreach (var e in herd) e.Step(t, pawns, herd);
            foreach (var p in pawns) p.Step(t, herd, pawns);
            if (pawns.TrueForAll(p => !double.IsNaN(p.Left))) break;
        }
        return herd;
    }
}

class Elephant
{
    public readonly int I;
    readonly Knobs k;
    readonly Random r;
    public P2 Home, At, Ring, Reach;
    P2 reachV, goal, seen, seenV, stroll;
    public double Yaw, V, Rate, Since, RestYaw;
    public string Does = "idle";
    public Pawn? Target, ReachFor;
    Pawn? lockedOn;
    bool seenSet;
    long beat = long.MinValue;
    int what;
    double head;
    public int Catches, Misses;

    public Elephant(int i, Knobs k, Random r)
    {
        I = i; this.k = k; this.r = r;
        double[] x = { -8.4, -4.2, 4.2, 8.4 }, z = { 6.3, -7.35, 7.35, -6.3 };
        Home = At = new P2(x[i], z[i] - Sign(z[i]) * k.homeIn);
        RestYaw = Yaw = -90 - Sign(z[i]) * k.restIn;        // turned from the west toward the lane
    }

    bool Stand(P2 p, List<Elephant>? herd)
    {
        if ((p - Home).Len > k.leash || Abs(p.X) > Sim.X1 - Sim.Fence || Abs(p.Z) > Sim.Z1 - Sim.Fence) return false;
        if ((p - new P2(Sim.X0, 0)).Len < k.gateClear || (p - new P2(Sim.X1, 0)).Len < k.gateClear) return false;
        if (herd != null) foreach (var o in herd) if (o != this && (p - o.At).Len < k.apart) return false;
        return true;
    }

    double Cap(double v)
    {
        double hold = Min(Sim.TurnWalk, (Sim.TurnWalk / 1.2 + Sim.HoldPerM) * v), s = Clamp(v / Sim.ClipFade, 0, 1);
        return k.turn + (hold - k.turn) * s * s * (3 - 2 * s);
    }

    void Steer(double toward, double want, List<Elephant> herd, double most = 1e9)
    {
        double next = want > V ? Min(want, V + Sim.WalkAcc * Sim.Dt) : V, cap = Min(Min(Cap(V), Cap(next)), most), off = Sim.Wrap(toward - Yaw);
        double w = Sign(off) * Min(cap, Min(2 * Abs(off), Sqrt(2 * Sim.TurnAcc * Abs(off))));
        Rate += Clamp(w - Rate, -Sim.TurnAcc * Sim.Dt, Sim.TurnAcc * Sim.Dt);
        Yaw += Rate * Sim.Dt;
        double need = V * V / (2 * Sim.WalkAcc) + .15, room = 0;
        while (room < need && Stand(At + Sim.Ahead(Yaw) * (room + .1), herd)) room += .1;
        if (room < need) want = 0;
        if (want > V && Abs(Rate) > Cap(next) + .5) want = V;
        V = want > V ? Min(want, V + Sim.WalkAcc * Sim.Dt) : Max(want, V - Sim.WalkAcc * Sim.Dt);
        At += Sim.Ahead(Yaw) * (V * Sim.Dt);
    }

    double Pace(double off) => k.walk * Clamp((Sim.PaceNone - Abs(off)) / (Sim.PaceNone - Sim.PaceFull), 0, 1);

    Pawn? Nearest(double t, List<Pawn> pawns, List<Elephant> herd, out double d)
    {
        Pawn? best = null;
        double score = 1e9;
        d = k.sight;
        foreach (var p in pawns)
        {
            if (!p.Huntable(t)) continue;
            double q = (p.At - At).Len;
            if (q > k.sight) continue;
            double s = q + (k.share > 0 && herd.Any(o => o != this && o.Target == p && o.Does is "track" or "lock") ? k.share : 0);
            if (s < score) { score = s; best = p; d = q; }
        }
        return best;
    }

    void Rest(double t, List<Elephant> herd)
    {
        long b = (long)Floor(t / 7);
        if (b != beat)
        {
            beat = b;
            what = r.Next(4);
            head = RestYaw + (r.NextDouble() * 2 - 1) * 70;
            P2 to = At + Sim.Ahead(Yaw + (r.NextDouble() * 2 - 1) * 60) * (.8 + .8 * r.NextDouble());
            stroll = Home + (to - Home).Clamp(1.6);
            if (!Stand(stroll, null)) what = 1;
        }
        P2 spot = what == 2 ? stroll : (Home - At).Len < 1.9 ? At : Home;
        double h = what == 3 ? head : what == 2 ? Yaw : RestYaw + Clamp(Sim.Wrap(Yaw - RestYaw), -70, 70);
        P2 d = spot - At;
        if (d.Len > .3) { double a = Sim.YawOf(d); Steer(a, Min(.45, Pace(Sim.Wrap(a - Yaw))) * Min(1, d.Len / .8), herd, 25); }
        else Steer(h, 0, herd, 25);
    }

    public void Step(double t, List<Pawn> pawns, List<Elephant> herd)
    {
        double u = t - Since;
        switch (Does)
        {
            case "idle":
            case "back":
                var one = Nearest(t, pawns, herd, out _);
                if (one != null) { Target = one; Does = "track"; Since = t; seenSet = false; return; }
                if (Does == "back")
                {
                    P2 d = Home - At;
                    if (d.Len >= 1.2) { double a = Sim.YawOf(d); Steer(a, Min(k.backV, Pace(Sim.Wrap(a - Yaw))), herd, 35); return; }
                    Does = "idle";
                }
                Rest(t, herd);
                return;
            case "track":
            {
                var near = Nearest(t, pawns, herd, out double nd);
                var was = Target;
                if (!Target!.Huntable(t) || (Target.At - At).Len > k.lose)
                {
                    if (near == null) { Target = null; Does = "back"; Since = t; return; }
                    Target = near;
                }
                else if (near != null && near != Target && nd < (Target.At - At).Len - k.retarget) Target = near;
                if (Target != was) seenSet = false;
                P2 p = Target.At;
                if (seenSet) seenV += ((p - seen) * (1 / Sim.Dt) - seenV) * Min(1, Sim.Dt / k.paceEase); else seenV = new P2(0, 0);
                seen = p;
                seenSet = true;
                Ring = p + (seenV * k.ringLead).Clamp(k.ringMost);
                double dist = (Ring - At).Len, off = Abs(Sim.Wrap(Sim.YawOf(Ring - At) - Yaw));
                if (u >= k.notice && dist >= Sim.ReachMin && dist <= k.reachMax && off <= k.cone && dist * Sin(off * PI / 180) <= k.side && Sim.On(Ring))
                {
                    Does = "lock";
                    Since = t;
                    Reach = goal = InReach(Ring);
                    reachV = new P2(0, 0);
                    ReachFor = lockedOn = Target;
                    if (k.ringMost == 0) { Reach = goal = InReach(p); seenV = new P2(0, 0); }
                    return;
                }
                P2 aim = p + seenV * k.aimLead;
                aim = p + (aim - p) * Clamp(((aim - At).Len - 1) / (Sim.ReachMin - 1), 0, 1);   // not past itself
                double toward = Sim.YawOf(aim - At);
                Steer(toward, (aim - At).Len > Sim.StopGap ? Pace(Sim.Wrap(toward - Yaw)) : 0, herd);
                return;
            }
            case "lock":
                Follow(t, u, pawns);
                Steer(Sim.YawOf(Reach - At), 0, herd);
                if (u < Sim.Lock) return;
                var got = pawns.Where(p => p.Huntable(t) && (p.At - Reach).Len <= Sim.GrabNeck).OrderBy(p => (p.At - Reach).Len).FirstOrDefault();
                Since = t;
                Target = null;
                if (got != null) { Catches++; got.Catch(t, k.spare); Does = "hold"; } else { Misses++; Does = "empty"; if (lockedOn != null) lockedOn.Dodged(t, k.dodge); }
                return;
            default:
                Steer(Yaw, 0, herd);
                if (u >= (Does == "hold" ? Sim.Lift + Sim.Stare + Sim.Pull + k.trumpet : k.empty)) { Does = "back"; Since = t; }
                return;
        }
    }

    P2 InReach(P2 p)
    {
        P2 f = Sim.Ahead(Yaw), s = new(f.Z, -f.X);
        for (int i = 0; i < 2; i++)
        {
            p = Ring + (p - Ring).Clamp(Sim.GrabR);
            P2 from = p - At;
            from = from.Norm * Clamp(from.Len, Sim.ReachMin, k.reachMax);
            p = At + f * Max(from.Dot(f), Sim.ReachMin * .5) + s * Clamp(from.Dot(s), -k.side, k.side);
        }
        return Ring + (p - Ring).Clamp(Sim.GrabR);
    }

    void Follow(double t, double u, List<Pawn> pawns)
    {
        bool In(Pawn? p) => p != null && p.Huntable(t) && (p.At - Ring).Len <= Sim.GrabR;
        if (!In(ReachFor))
        {
            if (ReachFor != null) seenSet = false;
            ReachFor = pawns.Where(In).OrderBy(p => (p.At - Reach).Len).FirstOrDefault();
        }
        if (ReachFor != null)
        {
            seenV = seenSet ? seenV + ((ReachFor.At - seen) * (1 / Sim.Dt) - seenV) * .5 : new P2(0, 0);
            seen = ReachFor.At;
            seenSet = true;
            goal = InReach(seen + (seenV * Max(0, Sim.Lock - u)).Clamp(k.ringMost > 0 ? 1.7 : Sim.ReachLead));
        }
        P2 to = goal - Reach;
        P2 want = to.Norm * Min(k.reachV, Sqrt(2 * k.reachAcc * to.Len));
        reachV += (want - reachV).Clamp(k.reachAcc * Sim.Dt);
        P2 next = Reach + reachV * Sim.Dt;
        if (to.Len < 1e-5 || (goal - next).Dot(to) <= 0) { reachV = (goal - Reach) * (1 / Sim.Dt); next = goal; }
        Reach = next;
    }
}

class Pawn
{
    readonly Random r;
    readonly double start, skill, soon, late;
    readonly bool sprinter;
    readonly List<P2> way = new();
    readonly HashSet<int> faltered = new();
    public P2 At, Vel;
    public double Entered = double.NaN, Left = double.NaN, Lost, Avoid = 1, Hesitant;
    public int Caught, Locks;
    int leg;
    double busy = -1, spared = -1, stamina = 8, used = -9, react = double.NaN, dashUntil = -1, dashV, falter = -1;
    bool spent;
    P2 dash;
    Elephant? from;

    public Pawn(Random r, double start, string style, bool sprinter, double skill, double soon, double late)
    {
        this.r = r; this.start = start; this.sprinter = sprinter; this.skill = skill; this.soon = soon; this.late = late;
        Hesitant = .25 * r.NextDouble();
        double s = (r.NextDouble() * 2 - 1) * 1.4;
        At = new P2(Sim.X0 - 3, (r.NextDouble() * 2 - 1) * 1.5);
        way.Add(new P2(Sim.X0, s * .4));
        if (style == "way") { way.Add(new P2(-8.4, -1 + s)); way.Add(new P2(-2, 1.2 + s)); way.Add(new P2(4.2, -1 + s)); }
        else if (style != "straight") { double z = style == "north" ? Sim.Z1 - 1.2 : Sim.Z0 + 1.2; way.Add(new P2(-12, z)); way.Add(new P2(12, z)); }
        way.Add(new P2(Sim.X1 + 1, s * .4));
    }

    public bool Huntable(double t) => !double.IsNaN(Entered) && double.IsNaN(Left) && t >= busy && t >= spared && Sim.On(At);

    public void Dodged(double t, double grace) => spared = Max(spared, t + grace);

    public void Catch(double t, double spare)
    {
        busy = t + Sim.Lost;
        spared = busy + spare;
        Lost += Sim.Lost;
        Caught++;
        Vel = new P2(0, 0);
        react = double.NaN;
        dashUntil = -1;
    }

    public void Step(double t, List<Elephant> herd, List<Pawn> pawns)
    {
        if (t < start || !double.IsNaN(Left) || t < busy) return;
        if (double.IsNaN(Entered) && At.X >= Sim.X0) Entered = t;
        if (At.X >= Sim.X1) { Left = t; return; }
        foreach (var e in herd)
            if (e.Does == "lock" && e != from && (At - e.Ring).Len <= Sim.GrabR)
            {
                from = e;
                Locks++;
                if (r.NextDouble() < skill) react = t + soon + (late - soon) * r.NextDouble();
            }
        if (from != null && from.Does != "lock") from = null;
        while (leg < way.Count - 1 && ((way[leg] - At).Len < 1.5 || way[leg].X < At.X - .5)) leg++;
        P2 f = (way[leg] - At).Norm;
        if (t >= react)
        {
            react = double.NaN;
            if (from != null)
            {
                // off the coil's course: across the reach, against the way it was going, a third of them in a dive
                P2 away = (At - from.At).Norm, s = new(away.Z, -away.X);
                double side = Vel.Dot(s) > .5 ? -1 : Vel.Dot(s) < -.5 ? 1 : r.NextDouble() < .5 ? 1 : -1;
                if (r.NextDouble() < .3) side = -side;
                dash = (s * (side * .8) + away * .6).Norm;
                dashUntil = t + .6;
                dashV = 3.6;
                if (r.NextDouble() < .35) { dashV = 5.3; Vel = dash * 5.3; stamina -= .6; }
            }
        }
        P2 want;
        if (t < dashUntil) want = dash * dashV;
        else
        {
            double v = sprinter && !spent ? 3.6 : 2.5;
            foreach (var e in herd)
                if (e.Does == "track" && e.Target == this && (At - e.At).Len < 7 && faltered.Add(e.I) && r.NextDouble() < Hesitant) falter = t + .3 + .4 * r.NextDouble();
            if (t < falter) v = 1;
            foreach (var o in pawns)
                if (o != this && double.IsNaN(o.Left) && !double.IsNaN(o.Entered) && (o.At - At).Len < .8) { v *= .85; break; }
            foreach (var e in herd)
            {
                P2 d = At - e.At;
                if (d.Len < 6.5) f += d.Norm * ((6.5 - d.Len) / 6.5 * (e.Target == this ? 1.6 : .8) * Avoid);
            }
            want = f.Norm * v;
        }
        Vel += (want - Vel).Clamp(22 * Sim.Dt);
        if (Vel.Len > 2.7) { stamina -= Sim.Dt; used = t; if (stamina <= 0) { stamina = 0; spent = true; } }
        else if (t - used > .8) { stamina = Min(8, stamina + 2 * Sim.Dt); if (stamina > 2.4) spent = false; }
        At += Vel * Sim.Dt;
        if (At.X > Sim.X0 - 3 && At.X < Sim.X1) At = new P2(At.X, Clamp(At.Z, Sim.Z0 + .4, Sim.Z1 - .4));
        foreach (var e in herd)
        {
            // its body: a box 3 m across, 5.2 m long
            P2 a = Sim.Ahead(e.Yaw), s = new(a.Z, -a.X), d = At - e.At;
            double lx = d.Dot(s), lz = d.Dot(a), ox = 1.7 - Abs(lx), oz = 2.8 - Abs(lz);
            if (ox <= 0 || oz <= 0) continue;
            At += ox < oz ? s * (Sign(lx) * ox) : a * (Sign(lz) * oz);
        }
    }
}
