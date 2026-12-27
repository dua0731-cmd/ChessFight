// People through the crab file, outside Unity: the game's own BeachCrab and CrabGrip, stand-in pawns.
// World = the beach's frame: x before the file (to the giraffes), y over the sand, z from the cage's middle.
using System; using System.Collections.Generic; using System.Linq; using ChessFight.Gameplay; using ChessFight.PawnRush; using UnityEngine; using T = ChessFight.PawnRush.RoyalMenagerieTimes;

enum Way { Run, Sprint, Hop, Leap, Stop, Back, JumpAway, Slant }

sealed class Man : Component, ILaunchable, ICharacterDriver, IMachineCarry
{
    public static System.Random R; public static List<BeachCrab> Crabs; public static float React = .3f;
    public Way Way; public Vector3 feet, vel; public bool ground = true, held; public double hopAt, startAt, passed = double.NaN, restAt, doneAt = double.NaN;
    public int Caught; public double off; public float blocked, tip, aimOff, leapX, slant, top; public Transform hips, chest, head; public Vector3 face = new Vector3(-1, 0, 0);
    public double lastDrop = -99, shakeOff; public int Struck, Seen; readonly HashSet<double> met = new HashSet<double>(); float bob, sway; public bool lane; public static float SwayA = .012f, SwayW = 22f; bool face1;   // (the real pawns' neck against their hips as they run: P16h, 12-25)
    // Off a giraffe: down its forehead and nose, straight on, onto the sand from 0.25 m (12-25, the giraffes made again:
    // RoyalMenagerieTimes.Giraffes.cs). giraffe=before: off the old necks' ends, 1.3 m up, slantwise.
    public static bool Before;
    static Vector3 Off => Before ? new Vector3(-.9f, 0, .44f) : new Vector3(-.98f, 0, .19f);
    static float Tip(bool low) => Before ? (low ? 4.03f : 4.42f) : low ? 2.95f : 3.3f;
    float Neck(float x) => Before ? 1.34f + (x - tip) * .15f : Mathf.Min(1.42f, .25f + (x - tip) * .94f);
    public static Vector3 Start(bool low, double aside) => new Vector3(Tip(low) + 1.8f, 1.6f, (Before ? low ? 40.12f : 44.98f : low ? 39.55f : 44.04f) + (float)aside);
    double brakeTill = -1, backTill = -1; bool hopNow, dash;

    public static Man Make(Way way, Vector3 at, double start)
    {
        var go = new GameObject("man"); var m = go.AddComponent<Man>(); var phys = new GameObject("Physics").transform;
        Transform Part(string n) { var g = new GameObject(n); g.transform.SetParent(phys); g.AddComponent<Rigidbody>(); return g.transform; }
        m.hips = Part("Hips"); m.chest = Part("Chest"); m.head = Part("Head");
        m.Way = way; m.feet = at; m.startAt = start; m.bob = (float)R.NextDouble() * 6.28f; m.sway = (float)R.NextDouble() * 6.28f;
        m.top = way == Way.Run || way == Way.Slant ? 2.5f : way == Way.Stop || way == Way.Back || way == Way.JumpAway ? (R.NextDouble() < .5 ? 2.5f : 3.6f) : 3.6f;
        m.aimOff = Mathf.Clamp((float)(Gauss() * .3), -.6f, .6f); m.leapX = 1f + (float)R.NextDouble() * 1.6f; m.hopAt = start + R.NextDouble() * .7; m.slant = (float)(R.NextDouble() * 2 - 1);
        m.tip = Tip(at.z < 42.5f); m.off = start + 1.8 / -Off.x / m.top; m.hopAt += m.off - start; m.vel = Off * m.top; m.Pose(0); return m;
    }
    public static double Gauss() { double u = 1 - R.NextDouble(), v = R.NextDouble(); return Math.Sqrt(-2 * Math.Log(u)) * Math.Cos(2 * Math.PI * v); }

    public Transform FollowTarget => hips; public Vector3 LaunchFrom => feet + Vector3.down * .024f; public void Launch(Vector3 v) { }
    public Vector3 CarryMove => Vector3.zero; public bool CarrySprint(float dt) => false; public bool CarryShove => false;
    Vector3 carryAt; public bool Carry(Vector3 h, Vector3 v, Vector3 f, float lean) { if (!held) { held = true; Caught++; } feet = h - Vector3.up * .254f; vel = Vector3.zero; hips.position = h; Pose(0); return true; }
    public void Drop(Vector3 v) { held = false; feet.y = 0; ground = true; lastDrop = ObstacleClock.Now; restAt = lastDrop + .15 + R.NextDouble() * .3; }

    // chest and head as the real pawn runs (NOTES: the neck 0.022 m before its feet standing, 0.11 at 2.5 m/s; 0.55 .. 0.577 over the sand)
    public void Pose(float dt)
    {
        Vector3 flat = new Vector3(vel.x, 0, vel.z); float v = flat.magnitude; if (v > .3f && !held) face = Vector3.Slerp(face, flat / v, Mathf.Clamp01(12 * dt)).normalized;
        bob += dt * (6f + 5f * v); float run = Mathf.Clamp01(v / 2.5f);
        Vector3 neck = feet + face * (.022f + .035f * v) + Vector3.up * (.577f - .016f * run + .01f * run * MathF.Sin(bob));
        sway += dt * SwayW; neck += face * (SwayA * run * MathF.Sin(sway)); Vector3 up = (Vector3.up + face * (.16f * v)).normalized; head.position = neck + up * .03f; chest.position = neck - up * .252f; if (!held) hips.position = feet + Vector3.up * .254f;
    }

    // the gap it goes for: the nearest of the four when it gets there
    float Gap(double now)
    {
        double at = now + Math.Max(0, feet.x) / top; float s = T.CrabShift(at), best = 0, far = 99;
        for (int k = -1; k < 4; k++)
        {
            float z = T.CrabMiddleR(k) + 2.25f + s, lo = z - 1.1f, hi = z + 1.1f; lo = Mathf.Max(lo, T.RockIn + .1f); hi = Mathf.Min(hi, T.RockOut - .1f); if (hi - lo < .7f) continue;
            z = Mathf.Clamp(z + aimOff, lo + .3f, hi - .3f); float d = Mathf.Abs(z - feet.z); if (d < far) { far = d; best = z; }
        }
        return best;
    }

    public void Step(double now, float dt)
    {
        if (held || now < startAt || !double.IsNaN(doneAt)) { Pose(dt); return; }
        Vector3 want = Vector3.zero;
        if (now >= restAt)
        {
            Vector3 to = feet.x > tip ? feet + Off : feet.x > -.5f ? new Vector3(-.8f, 0, Gap(now)) : new Vector3(-4f, 0, 45f);
            if (Way == Way.Slant && feet.x > -.5f) to.z += slant * 1.2f * Mathf.Clamp01(feet.x);
            if (feet.x > -.5f && feet.x < .9f) to.x = -3f;
            if (lane) to = feet + Vector3.left;
            want = to - feet; want.y = 0; want = want.normalized;
        }
        bool jump = false;
        foreach (var c in Crabs)
            if (c.Does == BeachCrab.Act.Strike && ReferenceEquals(c.Aimed, this))
            {
                if (met.Add(c.DoesAt + c.Index * 1e-3)) { Struck++; dash = new Vector3(vel.x, 0, vel.z).magnitude < .8f; if (dash) brakeTill = -1; shakeOff = c.DoesAt + React + Gauss() * .06; }
                if (now >= shakeOff && Way == Way.Stop && !dash) brakeTill = Math.Max(brakeTill, c.DoesAt + CrabGrip.StrikeT + .08);
                if (now >= shakeOff && Way == Way.Back) backTill = Math.Max(backTill, c.DoesAt + CrabGrip.StrikeT + .08);
                if (now >= shakeOff && now < shakeOff + .05 && Way == Way.JumpAway) jump = true;
            }
        if (now < brakeTill) want = Vector3.zero;
        if (now < backTill) want = -want;
        if (Way == Way.Hop && now >= hopAt) { jump = true; if (ground) hopAt = now + .69 + R.NextDouble() * .5; }
        if (Way == Way.Leap && feet.x < leapX && !hopNow) { jump = true; hopNow = true; }
        Vector3 flat = Vector3.MoveTowards(new Vector3(vel.x, 0, vel.z), want * top, 22f * (ground ? 1f : .4f) * dt);
        float vy = vel.y, h = feet.x > tip ? Neck(feet.x) : feet.y > .75f && Over(feet) ? 1f : 0f;
        if (ground && jump) { vy = 4.9f; ground = false; }
        if (!ground) { vy -= (vy > 0 ? 13.7f : 15.8f) * dt; feet.y += vy * dt; if (vy <= 0 && feet.y <= h) { feet.y = h; vy = 0; ground = true; } }
        else if (feet.y > h + .02f) ground = false;
        feet += flat * dt; vel = new Vector3(flat.x, vy, flat.z);
        // (over the brow they fly on until the face comes up to meet them, then down along it)
        if (!Before && feet.x > tip) { h = Neck(feet.x); if (ground && !face1 && feet.y - h > .005f) { ground = false; face1 = true; } if (!ground && face1 && feet.y <= h) { ground = true; vel.y = 0; } }
        if (feet.x > tip && ground) feet.y = h;
        if (feet.y < .8f) foreach (var c in Crabs)
        {
            Vector3 m = c.At(now), d = feet - m; float qx = Mathf.Clamp(d.x, -.6f, .6f), qz = Mathf.Clamp(d.z, -1.15f, 1.15f); Vector3 o = new Vector3(d.x - qx, 0, d.z - qz); float l = o.magnitude;
            if (l >= .25f) continue;
            if (Mathf.Abs(o.x) > Mathf.Abs(o.z)) { blocked += dt; if (blocked > .5f) { slant = 0; aimOff = 0; } }
            if (l < 1e-4f) { o = new Vector3(0, 0, Mathf.Sign(d.z)); feet += o * (1.15f - Mathf.Abs(d.z) + .25f); } else feet += o / l * (.25f - l);
        }
        feet.z = Mathf.Clamp(feet.z, T.RockIn + .3f, T.RockOut - .3f);
        if (feet.x < -1.5f) doneAt = now;
        Pose(dt);
    }
    bool Over(Vector3 p) { foreach (var c in Crabs) { Vector3 d = p - c.At(ObstacleClock.Now); if (Mathf.Abs(d.x) < .65f && Mathf.Abs(d.z) < 1.2f) return true; } return false; }
}

static class Bench
{
    static string LEGS; static float FPS;
    static bool TRACE; static int PICK, EVERY = 6;
    static void Call(object c, string n) => c.GetType().GetMethod(n, System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)?.Invoke(c, null);
    static List<BeachCrab> Set() { var l = new List<BeachCrab>(); for (int k = 0; k < 4; k++) { var go = new GameObject("RM crab " + k); go.transform.localPosition = new Vector3(0, 0, T.CrabMiddleR(k)); var c = go.AddComponent<BeachCrab>(); c.Configure(k); c.Awaken(); Call(c, "OnEnable"); l.Add(c); } return l; }

    static void Main(string[] a)
    {
        string what = a.Length > 0 ? a[0] : "rate"; int n = 400; float hz = 120; int seed = 1; string[] only = null; double clock0 = 1798164000;
        foreach (var x in a.Skip(1)) { var p = x.Split('='); if (p[0] == "n") n = int.Parse(p[1]); if (p[0] == "hz") hz = float.Parse(p[1]); if (p[0] == "seed") seed = int.Parse(p[1]); if (p[0] == "react") Man.React = float.Parse(p[1]); if (p[0] == "trace") TRACE = true; if (x == "giraffe=before") Man.Before = true; if (p[0] == "pick") PICK = int.Parse(p[1]); if (p[0] == "every") EVERY = int.Parse(p[1]); if (p[0] == "only") only = p[1].Split(','); if (p[0] == "clock") clock0 = double.Parse(p[1]); }
        Man.R = new System.Random(seed); float dt = 1f / hz; Time.fixedDeltaTime = dt; ObstacleClock.Offset = clock0;
        foreach (var x in a) { if (x.StartsWith("sway=")) Man.SwayA = float.Parse(x.Substring(5)); if (x.StartsWith("swayw=")) Man.SwayW = float.Parse(x.Substring(6)); }
        if (what == "rate") foreach (Way w in Enum.GetValues(typeof(Way))) if (only == null || only.Contains(w.ToString())) Run(w.ToString(), n, dt, 1, _ => w);
        if (what == "six") foreach (var w in new[] { Way.Run, Way.Sprint, Way.Hop, Way.Stop }) Run("six " + w, n, dt, 6, _ => w);
        if (what == "feet") { LEGS = a.First(x => x.StartsWith("legs=")).Substring(5); FPS = a.Where(x => x.StartsWith("fps=")).Select(x => float.Parse(x.Substring(4))).FirstOrDefault(60f); CrabMotion.Load(LEGS); Run("one mixed", n, dt, 1, _ => (Way)Man.R.Next(8)); Run("six mixed", n / 3, dt, 6, _ => (Way)Man.R.Next(8)); Console.WriteLine(CrabMotion.Text()); }
        if (what == "link") { Link.ASIDE = a.Contains("aside=1"); Link.SPEED = a.Where(x => x.StartsWith("speed=")).Select(x => float.Parse(x.Substring(6))).FirstOrDefault(0f); Link.HITCH = a.Where(x => x.StartsWith("hitch=")).Select(x => float.Parse(x.Substring(6))).FirstOrDefault(0f); FPS = a.Where(x => x.StartsWith("fps=")).Select(x => float.Parse(x.Substring(4))).FirstOrDefault(60f); var all = new List<float>(); for (int i = 0; i < n; i++) { Time.timeAsDouble = Time.fixedTimeAsDouble = Man.R.NextDouble() * 1000; Link.Run(1 + i % 2, dt, 1f / FPS, 60, TRACE, all); } all.Sort(); Console.WriteLine($"{all.Count} catches: apart median {all[all.Count / 2]:0.000}, 90 % {all[all.Count * 9 / 10]:0.000}, most {all[all.Count - 1]:0.000}; over .06: {all.Count(x => x > .06f)}, over .1: {all.Count(x => x > .1f)}; the host caught {Link.HOST}, never in the other's claw {Link.MISSED}"); }
        if (what == "lane") Lane(n, dt);
        if (what == "mix") Run("six mixed", n, dt, 6, i => (Way)((i + Man.R.Next(8)) % 8));
    }

    // Straight at a crab, 2.6 m/s, the jaws meant to close 1 s on (the Play check's P16d): how far off its neck they close, its
    // neck swaying to and fro with its steps (sway=.024 m as the real pawn's, swayw= rad/s).
    static void Lane(int n, float dt)
    {
        foreach (float aside in new[] { -.55f, 0f, .55f })
        {
            var offs = new List<float>(); int strikes = 0, caught = 0; var how = new Dictionary<string, int>();
            for (int g = 0; g < n; g++)
            {
                Time.timeAsDouble = Time.fixedTimeAsDouble = Man.R.NextDouble() * 1000; MenagerieReach.All.Clear(); var crabs = Set(); Man.Crabs = crabs; var c = crabs[1 + g % 2]; double t0 = ObstacleClock.Now, shut = t0 + 1.0;
                var m = Man.Make(Way.Run, new Vector3(3.8f, 0, c.FileAt(shut).z + aside), t0); m.top = 2.6f; m.lane = true; m.vel = new Vector3(-2.6f, 0, 0); m.ground = true; m.tip = 99; MenagerieReach.All.Add(m);
                for (int q = 0; q < 2.5 / dt; q++)
                {
                    Time.timeAsDouble = Time.fixedTimeAsDouble = Time.fixedTimeAsDouble + dt; int had = crabs.Sum(x => x.Catches + x.Misses); Vector3 neck = CrabGrip.Neck(m, out Vector3 up); var by = crabs.FirstOrDefault(x => x.Does == BeachCrab.Act.Strike);
                    foreach (var x in crabs) x.Tick();
                    if (crabs.Sum(x => x.Catches + x.Misses) > had && by != null)
                    {
                        strikes++; if (by.Held != null) caught++; double at = by.DoesAt; if (by.Held != null) offs.Add(by.LastGripOff); else { Vector3 d = by.At(at) + by.ClawLocal(at, CrabGrip.Part.G) - neck; d -= up * Vector3.Dot(d, up); offs.Add(d.magnitude); }
                        string k = (by.Side == 0 ? "L " : "R ") + (by.Reach == 0 ? "Near" : "Far") + (by.Held != null ? "" : " MISS"); how[k] = how.GetValueOrDefault(k) + 1; break;
                    }
                    m.Step(ObstacleClock.Now, dt);
                }
                foreach (var x in crabs) Call(x, "OnDisable");
            }
            offs.Sort(); if (offs.Count == 0) { Console.WriteLine($"{aside}: none"); continue; }
            Console.WriteLine($"lane {aside,5:0.00}: {n} ran, struck {strikes}, caught {caught}; off median {offs[offs.Count / 2]:0.000}, 90 % {offs[offs.Count * 9 / 10]:0.000}, most {offs[^1]:0.000}; " + string.Join(", ", how.OrderBy(x => x.Key).Select(x => x.Key + " " + x.Value)));
        }
    }

    static void Run(string name, int n, float dt, int group, Func<int, Way> way)
    {
        int people = 0, caught = 0, twice = 0, more = 0, struck = 0, strikes = 0, misses = 0; double took = 0, clean = 0; int cleanN = 0; double worst = 0; var offs = new List<float>();
        for (int g = 0; g < n; g++)
        {
            Time.timeAsDouble = Time.fixedTimeAsDouble = Man.R.NextDouble() * 1000; MenagerieReach.All.Clear(); var crabs = Set(); Man.Crabs = crabs; var models = LEGS == null ? null : crabs.ConvertAll(CrabMotion.Of); double frame = Time.timeAsDouble; var men = new List<Man>(); double t0 = ObstacleClock.Now;
            for (int i = 0; i < group; i++) { bool low = Man.R.NextDouble() < .5; var m = Man.Make(way(i), Man.Start(low, Man.Gauss() * .25), ObstacleClock.Now + (group > 1 ? Man.R.NextDouble() * 2.5 : 0)); men.Add(m); MenagerieReach.All.Add(m); }
            for (int q = 0; q < 60 / dt && men.Any(m => double.IsNaN(m.doneAt)); q++)
            {
                double fix = Time.fixedTimeAsDouble + dt;
                if (models != null) for (; frame < fix; frame += 1.0 / FPS) { if (frame < fix - dt) continue; Time.timeAsDouble = frame; foreach (var m in models) m.Frame(ObstacleClock.Now); }
                Time.timeAsDouble = Time.fixedTimeAsDouble = fix;
                int had = crabs.Sum(c => c.Catches);
                foreach (var c in crabs) c.Tick(); foreach (var m in men) m.Step(ObstacleClock.Now, dt);
                if (TRACE && g == PICK && q % EVERY == 0) { var m = men[0]; Console.WriteLine($"{ObstacleClock.Now - m.startAt,6:0.00} man {m.feet.x,5:0.00} {m.feet.y,4:0.00} {m.feet.z,5:0.00} v {m.vel.x,5:0.0} | " + string.Join(" | ", crabs.Select(c => { var p = c.At(c.Clock); var f = c.FileAt(c.Clock); return $"{p.x,5:0.00} {p.z - f.z,5:0.00} dz {m.feet.z - p.z,5:0.0} {c.Does}"; }))); }
                if (crabs.Sum(c => c.Catches) > had) foreach (var c in crabs) if (c.Does == BeachCrab.Act.Lift && ObstacleClock.Now - c.DoesAt < dt * 1.5) offs.Add(c.LastGripOff);
            }
            foreach (var c in crabs) { strikes += c.Strikes; misses += c.Misses; Call(c, "OnDisable"); }
            foreach (var m in men) { people++; double s = (double.IsNaN(m.doneAt) ? 60 + t0 : m.doneAt) - m.startAt; if (m.Caught > 0) caught++; else { clean += s; cleanN++; } if (m.Caught > 1) twice++; if (m.Caught > 2) more++; if (m.Struck > 0) struck++; took += s; worst = Math.Max(worst, s); if (TRACE && (s > 25 || m.Caught > 2)) Console.WriteLine($"  group {g}: {s:0.0} s, caught {m.Caught}, at {m.feet.x:0.00} {m.feet.z:0.00}"); }
        }
        offs.Sort();
        Console.WriteLine($"{name,-14} {people,5} people: caught {100.0 * caught / people,5:0.0} %, twice {100.0 * twice / people,4:0.0}, 3+ {100.0 * more / people,4:0.0}; struck at {100.0 * struck / people,5:0.0} %; strikes {strikes}, missed {100.0 * misses / Math.Max(1, strikes),4:0} %; time {took / people,5:0.00} s (never caught {(cleanN > 0 ? clean / cleanN : 0),4:0.00}), worst {worst:0.0}; grip off median {(offs.Count > 0 ? offs[offs.Count / 2] : 0):0.000}");
    }
}
