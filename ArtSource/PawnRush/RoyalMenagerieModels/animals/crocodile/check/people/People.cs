// People crossing the crocodiles' bridge (2026-12-25, the user: "악어 난이도가 너무 쉬움"), against the game's own BridgeCrocodile. Each
// kind does one thing a player does: see Kinds. One bitten is carried off, spends 5 s in the water, comes back at the beach's
// checkpoint and tries again the same way. Numbers of a model, not of people.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using ChessFight.Gameplay;
using ChessFight.PawnRush;
using UnityEngine;
using T = ChessFight.PawnRush.RoyalMenagerieTimes;

sealed class Person : Collider, ILaunchable, IMachineCarry
{
    public string kind;
    public Random rnd;
    public float along, off, lane, h, vh, v, want, top, stopAt = 1e9f, stopFor;
    public double start, until = double.PositiveInfinity, freeAt = -1, doneAt = double.NaN, water = double.NaN;
    public BridgeCrocodile by; public double byAt; public Vector3 byOff;
    public bool held, onDeck, through;
    public int bites, rears, tries = 1, jumps, firstRears;
    public bool firstBitten;
    float wob, wobW, ground, dive = -9f, act; int doing; double actUntil, jumpAt = double.NaN;
    readonly Dictionary<BridgeCrocodile, double> seen = new Dictionary<BridgeCrocodile, double>();
    readonly Dictionary<BridgeCrocodile, double> dealt = new Dictionary<BridgeCrocodile, double>();
    // gravity and jump of the ragdoll in the Pawn Rush course: 0.87 m high, 0.69 s in the air
    const float G = 14.6f, Up = 5.04f, Acc = 12f;
    public bool Live(double now) => now >= start && now < until && !through && double.IsNaN(water);

    public Vector3 LaunchFrom { get { var p = T.BridgeAt(along, off); p.y = T.L2 + h; return p; } }
    public void Launch(Vector3 velocity) { held = false; water = ObstacleClock.Now + 5.0; }
    public bool Carry(Vector3 hips, Vector3 velocity, Vector3 facing, float lean)
    {
        if (!held) { held = true; bites++; if (tries == 1) firstBitten = true; }
        return true;
    }
    public void Drop(Vector3 velocity) { }

    public void Begin()
    {
        lane = kind == "edge" ? (rnd.NextDouble() < .5 ? -1f : 1f) * (1.13f + .2f * (float)rnd.NextDouble()) : -1.1f + 2.2f * (float)rnd.NextDouble();
        off = lane; h = vh = 0f; wob = (float)rnd.NextDouble() * 6.28f; wobW = 1.2f + 1.4f * (float)rnd.NextDouble();
        bool slow = kind == "run" || kind == "stop" || (kind == "watch" || kind == "mixed") && rnd.NextDouble() < .35;
        top = slow ? 2.5f : 3.6f;
        v = top; want = top; doing = 0; ground = 0f; jumpAt = double.NaN; dive = -9f;
        if (kind == "stop") { stopAt = 2f + 15f * (float)rnd.NextDouble(); stopFor = 1f + 1.5f * (float)rnd.NextDouble(); }
        seen.Clear(); dealt.Clear();
    }

    double Late(double mean) => Math.Max(.16, mean + .06 * Math.Sqrt(-2 * Math.Log(1 - rnd.NextDouble())) * Math.Cos(6.2832 * rnd.NextDouble()));

    public void Step(double now, float dt, BridgeCrocodile[] crocs)
    {
        if (now < start || through) return;
        if (!double.IsNaN(water))
        {
            if (now < water) return;
            water = double.NaN; tries++; if (kind == "stand") return; Begin(); along = -4.6f;
            return;
        }
        if (by != null)
        {
            // look=client: the other PC's jaws have them, whatever this one's do
            float u = by.PathTime(by.Clock) - T.CrocBiteH;
            if (now - byAt > 3.3 || u < 0f) { by = null; water = now + 5.0; return; }
            var g = by.GripAt(by.Clock); var b = T.BridgeLocal(g); float k = T.Ease((float)(now - byAt) / T.CrocAlignT);
            along = b.x + byOff.x * (1f - k); off = b.y + byOff.y * (1f - k); h = g.y - T.L2 - T.CrocChestOver + byOff.z * (1f - k);
            return;
        }
        if (held) { bool still = false; foreach (var c in crocs) if (ReferenceEquals(c.Held, this)) still = true; if (!still) { held = false; water = now + 5.0; } return; }
        if (kind == "stand") return;
        if (kind == "dodger")
        {
            // the Play check's CrocDodger (P22): steps 3 m along out of a ring on it as the crocodile rears
            foreach (var c in crocs)
            {
                if (c.Doing != BridgeCrocodile.Does.Lock || c.Clock - c.Since < .05 || seen.TryGetValue(c, out double was) && was == c.Since) continue;
                var d = c.RingAt - LaunchFrom; d.y = 0f;
                if (d.magnitude > T.CrocGripR + 1f) continue;
                seen[c] = c.Since; stopAt = Mathf.Abs(along - 5f) < Mathf.Abs(along - 2f) ? 2f : 5f;
            }
            along = Mathf.MoveTowards(along, stopAt, 3.6f * dt);
            return;
        }
        want = top;
        if (doing != 0 && now >= actUntil) doing = 0;
        if (doing == 1) want = 0f;            // stands (stopped short)
        if (doing == 2) want = 3.6f;          // sprints on
        if (doing == 3) want = -2.5f;         // back a step
        if (along >= stopAt && stopFor > 0f) { want = 0f; if (v < .1f) stopFor -= dt; }
        if (kind == "watch" || kind == "mixed" && top > 3f || kind == "bait" || kind == "skilled") Look(now, crocs);
        if (kind == "jump" && h <= 0f && (ground += dt) > .1f) Jump();
        if (kind == "jumprun" && h <= 0f && (ground += dt) > .45f) Jump();
        if (!double.IsNaN(jumpAt) && now >= jumpAt) { jumpAt = double.NaN; if (h <= 0f) Jump(); }
        float to = want;
        if (kind == "dive")
        {
            // a dive each time it may: +3 m/s, a low flight and a slide on its front, up again after 1.2 s
            float u = (float)now - dive;
            if (u > 1.75f && h <= 0f) { dive = (float)now; u = 0f; vh = 1.6f; h = .001f; v = 5.3f; }
            if (u < 1.2f) to = u < .5f ? 5.3f : 1.2f; else if (u < 1.5f) to = 1.5f;
        }
        v = Mathf.MoveTowards(v, to, (h > 0f ? 3f : Acc) * dt);
        float bob = v * .1f * Mathf.Sin(6.2832f * (float)(now % 100.0) / .35f + wob) + v * .02f * Mathf.Sin(wobW * (float)(now % 100.0) + wob);
        along += (v + bob) * dt;
        // nobody runs a ruler's line: it wanders 0.2 m either way of its lane (along the very edge, 0.06)
        float drift = (kind == "edge" ? .06f : .2f) * Mathf.Sin(wobW * .9f * (float)(now % 100.0) + wob);
        off = Mathf.MoveTowards(off, Mathf.Clamp(lane + drift, -1.36f, 1.36f), 1f * dt);
        if (h > 0f || vh > 0f) { vh -= G * dt; h += vh * dt; if (h <= 0f) { h = 0f; vh = 0f; ground = 0f; } }
        if (along > T.BridgeLen + .6f) { through = true; doneAt = now; }
    }

    void Jump() { vh = Up; h = .001f; ground = 0f; jumps++; }

    // Whoever watches: once a ring on them (or that they will be on) has turned red, their reaction later they do what gets them
    // out of it: stop short, run on past, back off, or jump. `bait` does it at the ripple already and waits the bite out;
    // `skilled` is quick and jumps as the jaws come.
    void Look(double now, BridgeCrocodile[] crocs)
    {
        foreach (var c in crocs)
        {
            bool red = (c.Doing == BridgeCrocodile.Does.Lock || c.Doing == BridgeCrocodile.Does.Bite) && c.PathTime(c.Clock) >= T.CrocLockH + T.CrocFollowT;
            bool ripple = c.Doing == BridgeCrocodile.Does.Track || c.Doing == BridgeCrocodile.Does.Lock || c.Doing == BridgeCrocodile.Does.Bite;
            bool cue = kind == "bait" ? ripple && T.OnBridge(LaunchFrom) && ReferenceEquals(c.Target, this) : red;
            if (!cue) { seen.Remove(c); dealt.Remove(c); continue; }
            if (dealt.ContainsKey(c)) continue;
            if (!seen.TryGetValue(c, out double from)) { seen[c] = now + Late(kind == "skilled" ? .22 : .28); continue; }
            if (now < from) continue;
            dealt[c] = now;
            var r = T.BridgeLocal(c.RingAt);
            float ahead = r.x - along;
            if (kind == "bait")
            {
                // stands still where it is until this one has bitten (or given up), then on
                doing = 1; actUntil = now + 1.1 + .5 * rnd.NextDouble();
                continue;
            }
            double bite = c.Since + (c.Doing == BridgeCrocodile.Does.Bite ? T.LungeT : T.SnapLock + T.LungeT) - (c.Clock - ObstacleClock.Now);
            float left = (float)(bite - now);
            if (Mathf.Abs(r.y - off) > .8f) continue;
            float at = along + v * left;
            if (Mathf.Abs(at - r.x) > .6f) continue;                       // not where they will be: on they go
            float brake = v * v / (2f * Acc);
            bool canStop = ahead - brake > .42f, canPass = along + v * left + .5f * Mathf.Min(Acc * left * left, (3.6f - v) * left) - r.x > .42f;
            double q = rnd.NextDouble();
            if (kind == "skilled" && h <= 0f && q < .6) jumpAt = Math.Max(now, bite - T_JumpLead - .05 + .05 * (rnd.NextDouble() * 2 - 1));
            else if (q < .4 || !canStop && !canPass) jumpAt = now;
            else if (canStop) { doing = 1; actUntil = bite + .15 + .2 * rnd.NextDouble(); }
            else { doing = 2; actUntil = bite + .3; }
        }
    }
    const double T_JumpLead = .12;
}

static class Program
{
    static readonly CultureInfo C = CultureInfo.InvariantCulture;
    static void Main(string[] a)
    {
        // kind n trials
        string kind = a[0]; int n = int.Parse(a[1], C), trials = int.Parse(a[2], C);
        const BindingFlags S = BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Public, I = BindingFlags.NonPublic | BindingFlags.Instance;
        var type = typeof(BridgeCrocodile);
        Transform.Home.parent = Transform.Home;
        // look: "kin" measures the root frame to frame (120 a second), "trace" tells every stage of trial 0
        string look = a.Length > 3 ? a[3] : "";
        float dt = look == "" ? 1f / 60f : 1f / 120f;
        var kin = look == "" ? null : new Kin();
        Time.fixedDeltaTime = dt;
        // client: a PC that only draws the characters, the other one judging every other close bite otherwise than it
        bool client = look == "client"; ObstacleClock.Authority = !client;
        long judgedN = 0, otherwise = 0, right = 0, wrong = 0; double rightAfter = 0;
        long people = 0, firstBit = 0, firstRears = 0, bites = 0, twice = 0, never = 0, hunts = 0, rears = 0, misses = 0, gave = 0, tries = 0;
        double lost = 0, longest = 0; var offs = new List<float>();
        for (int tr = 0; tr < trials; tr++)
        {
            foreach (var name in new[] { "hunters", "watched", "paces", "seenNow", "stale", "bitten" })
            {
                var f = type.GetField(name, S);
                if (f != null) f.GetValue(null).GetType().GetMethod("Clear").Invoke(f.GetValue(null), null);
            }
            type.GetField("watchedFor", S)?.SetValue(null, null);
            type.GetField("watchedAt", S)?.SetValue(null, -1f);
            Physics.All.Clear();
            var rnd = new Random(tr * 7919 + 13);
            double clock0 = 1000 + rnd.NextDouble() * 200;
            var crocs = new BridgeCrocodile[T.Crocs];
            for (int k = 0; k < crocs.Length; k++)
            {
                crocs[k] = new BridgeCrocodile();
                crocs[k].Configure(k, default, null, null, null, null, null);
                type.GetMethod("OnEnable", I).Invoke(crocs[k], null);
            }
            var all = new List<Person>();
            double t0 = 1.0;
            for (int i = 0; i < n; i++)
            {
                var p = new Person { kind = kind == "mix6" ? Mix[i % Mix.Length] : kind, rnd = new Random(tr * 97 + i * 31 + 5), start = clock0 + t0 };
                t0 += .35 + .5 * rnd.NextDouble();
                p.Begin(); p.along = -10f;
                all.Add(p); Physics.All.Add(p);
            }
            if (kind == "p22")
            {
                // where the Play check has its stand-ins and its two real pawns (RoyalMenagerieValidation): who bites whom, and when
                clock0 = tr * .73; all.Clear();
                T.CrocStretch(0, out float s0, out float s1); T.CrocStretch(3, out float r0, out float r1);
                foreach (var (what, x, y) in new[] { ("stand", (s0 + s1) * .5f, .6f), ("dodger", 5f, -.6f), ("stand", 12.685f, .65f - T.BridgeW * .5f), ("stand", 15.757f, 1.6f - T.BridgeW * .5f) })
                    all.Add(new Person { kind = what, rnd = rnd, along = x, off = y, stopAt = x, start = clock0 + 1.5 });
                // and somebody running up to the bridge before them, gone again (the crab file's runner there): the crocodiles
                // may lie in wait elsewhere already
                if (tr % 2 == 1) { var up = new Person { kind = "run", rnd = new Random(tr), start = clock0, until = clock0 + 2 + tr % 5 }; up.Begin(); up.along = -6f; all.Add(up); }
            }
            var last = new BridgeCrocodile.Does[crocs.Length];
            var truth = new int[crocs.Length]; var mine = new bool[crocs.Length]; var bitAt = new double[crocs.Length];
            for (int s = 0; s < (kind == "p22" ? 15 : 150) / dt; s++)
            {
                double now = clock0 + s * (double)dt;
                ObstacleClock.Now = now; Time.fixedTime = s * dt;
                Physics.All.Clear();
                bool any = false;
                foreach (var p in all) { p.Step(now, dt, crocs); if (!p.through) any = true; if (p.Live(now)) Physics.All.Add(p); }
                if (!any) break;
                for (int k = 0; k < crocs.Length; k++)
                {
                    crocs[k].Step();
                    var d = crocs[k].Doing;
                    kin?.Take(crocs[k], dt, now - clock0, s == 0, look == "trace" && tr == 0);
                    if (d == BridgeCrocodile.Does.Lock && last[k] != d && crocs[k].Target is Person who) { who.rears++; if (who.tries == 1) who.firstRears++; }
                    last[k] = d;
                    if (!client) continue;
                    var c = crocs[k];
                    if (!c.Judged) truth[k] = 0;
                    else if (truth[k] == 0)
                    {
                        var g = c.GripAt(c.Clock); Person close = null; float at = .7f;
                        foreach (var p in all)
                        {
                            if (!p.Live(now) || p.by != null) continue;
                            var e = p.LaunchFrom - g; e.y = 0f;
                            if (e.magnitude < at && g.y - p.LaunchFrom.y > -.2f) { at = e.magnitude; close = p; }
                        }
                        mine[k] = c.Caught; bitAt[k] = now; judgedN++;
                        bool really = close != null && (rnd.NextDouble() < .5 ? c.Caught : !c.Caught);
                        truth[k] = really ? 1 : 2; if (really != c.Caught) otherwise++;
                        if (really)
                        {
                            var b = T.BridgeLocal(g);
                            close.by = c; close.byAt = now; close.byOff = new Vector3(close.along - b.x, close.off - b.y, close.h - (g.y - T.L2 - T.CrocChestOver)); close.bites++;
                        }
                    }
                    else if (c.Caught != mine[k]) { if (c.Caught == (truth[k] == 1)) { right++; rightAfter += now - bitAt[k]; } else wrong++; mine[k] = c.Caught; }
                }
            }
            foreach (var c in crocs) { hunts += c.Snaps; misses += c.Misses; gave += c.GaveUp; type.GetMethod("OnDisable", I).Invoke(c, null); }
            if (kind == "p22") Console.WriteLine("  start " + (tr * .73).ToString("0.00", C) + ": bitten " + string.Join(" ", all.ConvertAll(p => p.bites.ToString())) + "  hunts " + string.Join(" ", Array.ConvertAll(crocs, c => c.Snaps.ToString())) + "  misses " + string.Join(" ", Array.ConvertAll(crocs, c => c.Misses.ToString())));
            foreach (var p in all)
            {
                people++; if (p.firstBitten) firstBit++; firstRears += p.firstRears; bites += p.bites; rears += p.rears; tries += p.tries;
                if (p.bites > 2) twice++;
                double free = (T.BridgeLen + 10.6) / p.top;
                if (double.IsNaN(p.doneAt)) { never++; p.doneAt = clock0 + 150; }
                double late = Math.Max(0, p.doneAt - p.start - free);
                lost += late; longest = Math.Max(longest, late);
            }
        }
        Console.WriteLine(string.Format(C, "{0,-8} {1} | first crossing: attacks {2:0.00}, bitten {3,3:0} % | to get over: bites {4:0.00}, over two {5:0.0} %, lost {6:0.0} s (worst {7:0}), never {8} | hunts {9:0.00} rears {10:0.00} given up {11:0.00} per try",
            kind, n, firstRears / (double)people, 100.0 * firstBit / people, bites / (double)people, 100.0 * twice / people, lost / people, longest, never, hunts / (double)tries, rears / (double)tries, gave / (double)tries));
        kin?.Tell();
        if (client) Console.WriteLine(string.Format(C, "      client: {0} bites, {1} judged otherwise by the other PC; {2} seen again rightly ({3:0.00} s after), {4} wrongly", judgedN, otherwise, right, rightAfter / Math.Max(1, right), wrong));
    }
    static readonly string[] Mix = { "sprint", "watch", "jump", "watch", "run", "skilled" };
}

// The root's own motion frame to frame, the most of each stage: speed (m/s), speeding up (m/s2), turning (deg/s), its
// shoulders sideways (m/s, swimming only) - the limits of the Play check (P37: 8, 120, 300, 0.3).
sealed class Kin
{
    static readonly FieldInfo At = typeof(BridgeCrocodile).GetField("at", BindingFlags.NonPublic | BindingFlags.Instance), Post = typeof(BridgeCrocodile).GetField("frameAlong", BindingFlags.NonPublic | BindingFlags.Instance), Yaw = typeof(BridgeCrocodile).GetField("yawNow", BindingFlags.NonPublic | BindingFlags.Instance);
    sealed class Was { public Vector3 at, vel; public float yaw, spin; public int n; public BridgeCrocodile.Does does, before; public double since; }
    readonly Dictionary<string, string> where = new Dictionary<string, string>();
    readonly Dictionary<int, Was> was = new Dictionary<int, Was>();
    readonly SortedDictionary<string, float[]> most = new SortedDictionary<string, float[]>();
    public void Take(BridgeCrocodile c, float dt, double t, bool first, bool tell)
    {
        var at = (Vector3)At.GetValue(c); float yaw = (float)Yaw.GetValue(c);
        if (first || !was.TryGetValue(c.Index, out var w)) { was[c.Index] = new Was { at = at, yaw = yaw, does = c.Doing }; return; }
        if (tell && c.Doing != w.does) { Console.WriteLine(string.Format(CultureInfo.InvariantCulture, "   {0,6:0.00} crocodile {1}: {2} -> {3} after {4:0.00} s, at {5:0.0} m along, its post {6:0.0}, its spot {7:0.0} in {8:0.0}", t, c.Index + 1, w.does, c.Doing, t - w.since, T.BridgeLocal(at).x, Post.GetValue(c), T.BridgeLocal(c.RingAt).x, T.CrocDepth(c.RingAt, T.CrocSide(c.Index)))); }
        if (c.Doing != w.does) { w.since = t; w.before = w.does; }
        w.does = c.Doing;
        Vector3 vel = (at - w.at) / dt; float spin = Mathf.DeltaAngle(w.yaw, yaw) / dt;
        if (w.n++ > 12)
        {
            string key = c.Doing.ToString();
            if (!most.TryGetValue(key, out var m)) most[key] = m = new float[] { 0f, 0f, 0f, 0f, 0f, 0f, 99f, 99f, 0f, 0f };
            if ((vel - w.vel).magnitude / dt > m[1]) where[key] = string.Format(CultureInfo.InvariantCulture, "{0:0.000} s after {1}", t - w.since, w.before);
            if (Math.Abs(spin) > m[2]) where[key + "+"] = string.Format(CultureInfo.InvariantCulture, "{0:0.000} s after {1}", t - w.since, w.before);
            m[0] = Math.Max(m[0], vel.magnitude); m[1] = Math.Max(m[1], (vel - w.vel).magnitude / dt); m[2] = Math.Max(m[2], Math.Abs(spin)); m[3] = Math.Max(m[3], Math.Abs(spin - w.spin) / dt);
            float r = yaw * Mathf.Deg2Rad; var right = new Vector3(Mathf.Cos(r), 0f, -Mathf.Sin(r));
            var flat = vel; flat.y = 0f;
            m[4] = Math.Max(m[4], Math.Abs(Vector3.Dot(flat, right) + spin * Mathf.Deg2Rad * T.CrocShoulder));
            m[5]++;
            // how near the deck's edge (or under it, below 0) its shoulders and its snout come
            Vector3 fwd = new Vector3(Mathf.Sin(r), 0f, Mathf.Cos(r)), sh = at + fwd * T.CrocShoulder;
            float so = T.BridgeLocal(sh).y * T.CrocSide(c.Index) - T.BridgeW * .5f, no = T.BridgeLocal(sh + fwd * .85f).y * T.CrocSide(c.Index) - T.BridgeW * .5f;
            m[6] = Math.Min(m[6], so); m[7] = Math.Min(m[7], no); if (so < 0f) m[8]++;
            if (flat.magnitude < .7f) m[9]++;
        }
        w.at = at; w.vel = vel; w.yaw = yaw; w.spin = spin;
    }
    public void Tell()
    {
        foreach (var kv in most) Console.WriteLine(string.Format(CultureInfo.InvariantCulture, "      {0,-8} {1,5:0.0} m/s  {2,5:0} m/s2  {3,4:0} deg/s  {4,6:0} deg/s2  shoulders sideways {5:0.00} m/s  ({6:0} frames; hardest {7}, turning {8})", kv.Key, kv.Value[0], kv.Value[1], kv.Value[2], kv.Value[3], kv.Value[4], kv.Value[5], where.TryGetValue(kv.Key, out var o) ? o : "-", where.TryGetValue(kv.Key + "+", out var o2) ? o2 : "-"));
        foreach (var kv in most) Console.WriteLine(string.Format(CultureInfo.InvariantCulture, "      {0,-8} off the deck's edge at least: shoulders {1:0.00} m, snout {2:0.00} m; shoulders under it {3:0.00} % of its frames; slower than .7 m/s {4:0.0} %", kv.Key, kv.Value[6], kv.Value[7], 100f * kv.Value[8] / kv.Value[5], 100f * kv.Value[9] / Math.Max(1f, kv.Value[5])));
    }
}
