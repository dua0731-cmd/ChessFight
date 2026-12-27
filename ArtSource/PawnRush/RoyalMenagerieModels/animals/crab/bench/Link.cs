// Another PC's crab beside the host's (crab_bench.py link): the same crab stepped with ObstacleClock.Authority off, before it the
// host's stand-in as the last frame had it ; every second catch is lost from the claw half way (the Play
// check's P16g). aside=1: every third strike the other PC sees them aside as the jaws close, and takes the host's catch up late.
using System; using System.Collections.Generic; using System.Linq; using System.Reflection; using ChessFight.Gameplay; using ChessFight.PawnRush; using UnityEngine; using T = ChessFight.PawnRush.RoyalMenagerieTimes;
sealed class Stand : Component, ILaunchable, ICharacterDriver, IMachineCarry
{
    public bool gone; public Transform body; public Vector3 home; public double homeAt = double.NaN;
    public static Stand Make(Vector3 feet) { var go = new GameObject("stand"); var s = go.AddComponent<Stand>(); s.body = go.transform; s.home = feet + Vector3.up * .5f; go.transform.position = s.home; return s; }
    public Transform FollowTarget => body; public Vector3 LaunchFrom => body.position + Vector3.down * .5f; public void Launch(Vector3 v) { }
    public Vector3 CarryMove => Vector3.zero; public bool CarrySprint(float dt) => false; public bool CarryShove => false;
    public bool Carry(Vector3 h, Vector3 v, Vector3 f, float lean) { if (gone) return false; body.position = h; homeAt = double.NaN; return true; }
    public void Drop(Vector3 v) { homeAt = Time.fixedTimeAsDouble + 1.0; }
    public void Step() { if (Time.fixedTimeAsDouble >= homeAt) { homeAt = double.NaN; body.position = home; } }
}
static class Link
{
    public static bool ASIDE; public static float HITCH, SPEED; public static int HOST, TOOK, MISSED; static readonly System.Random Rng = new System.Random(5);
    static object F(BeachCrab c, string n) => typeof(BeachCrab).GetField(n, BindingFlags.NonPublic | BindingFlags.Instance)?.GetValue(c);
    static BeachCrab One(int k, float x) { var go = new GameObject("RM crab " + k); go.transform.localPosition = new Vector3(0, x, T.CrabMiddleR(k)); var c = go.AddComponent<BeachCrab>(); c.Configure(k); c.Awaken(); typeof(BeachCrab).GetMethod("OnEnable", BindingFlags.NonPublic | BindingFlags.Instance)?.Invoke(c, null); return c; }
    public static void Run(int k, float dt, float frame, double secs, bool show, List<float> aparts)
    {
        MenagerieReach.All.Clear(); double begin = Time.fixedTimeAsDouble;
        var host = One(k, 0); var there = One(k, 100); float z = 41.5f + 4.5f * (k - 1); var a = Stand.Make(new Vector3(1.2f, 0, z)); var b = Stand.Make(new Vector3(1.2f, 100, z)); MenagerieReach.All.Add(a); MenagerieReach.All.Add(b);
        double next = Time.timeAsDouble; int begun = 0, caught = 0; double back = double.NaN; bool goneScene = false, asideScene = false; float apart = 0; float runX = 7f, side = 0f; string note = "";
        while (Time.fixedTimeAsDouble - begin < secs)
        {
            // the host's step first, then the other PC's frames up to it: its clock and its pawns are the host's a moment ago, the
            // pawns drawn between two of the host's poses (SteamPawnRushLink.Playback)
            double t0 = Time.fixedTimeAsDouble; Vector3 p0 = a.body.position; Time.fixedTimeAsDouble += dt; Time.timeAsDouble = Time.fixedTimeAsDouble;
            if (SPEED > 0f && !a.gone && host.Held == null && double.IsNaN(a.homeAt))   // someone running for the gap beside it, again and again
            {
                runX -= SPEED * dt; if (runX < -2f) { runX = 7f; side = (float)(Rng.NextDouble() * 2.6 - 1.3); }
                a.body.position = a.home + new Vector3(runX - 1.2f + .012f * Mathf.Sin(22f * (float)(Time.fixedTimeAsDouble % 100.0)), 0f, side);
            }
            else if (SPEED > 0f) runX = 7f;
            double t = host.Clock; if (t >= back) { a.gone = false; a.body.position = a.home; back = double.NaN; }
            host.Tick(); a.Step();
            if (host.Strikes > begun) { begun = host.Strikes; goneScene = begun % 2 == 1; asideScene = ASIDE && begun % 3 == 2; }
            Vector3 p1 = a.body.position; if ((p1 - p0).magnitude > .5f) p0 = p1;
            for (; next < Time.fixedTimeAsDouble; next += HITCH > 0f && Rng.NextDouble() < .1 ? HITCH : frame)
            {
                Time.timeAsDouble = next; Vector3 last = Vector3.Lerp(p0, p1, (float)((next - t0) / dt));
                float w = (float)(host.Clock - host.DoesAt) - (host.Does == BeachCrab.Act.Strike ? CrabGrip.StrikeT : 0f); bool closing = asideScene && (host.Does == BeachCrab.Act.Strike || host.Does == BeachCrab.Act.Lift);
                b.body.position = last + Vector3.up * 100f + (closing ? Vector3.right * (.16f * T.Ease((w + CrabGrip.StrikeT - CrabGrip.LockT) / .09f) * (1f - T.Ease((w - .04f) / .12f))) : Vector3.zero);
                typeof(BeachCrab).GetMethod("LateUpdate", BindingFlags.NonPublic | BindingFlags.Instance)?.Invoke(there, null);
                if (host.Held != null && there.Held != null && !a.gone && there.Clock - there.Catch.CaughtAt > .25)
                {
                    Time.timeAsDouble = next + dt; float d = (CrabGrip.Neck(b, out _) - there.GripAt(there.Clock)).magnitude;
                    if (apart == 0f) note += $"\n   from {there.Clock - there.Catch.CaughtAt:0.000} s after the shut, {d:0.000} apart then";
                    apart = Mathf.Max(apart, d);
                }
            }
            Time.timeAsDouble = Time.fixedTimeAsDouble; ObstacleClock.Authority = false; there.Tick(); ObstacleClock.Authority = true;
            if (goneScene && host.Held != null && host.Does == BeachCrab.Act.Shake && t - host.DoesAt > .43) { a.gone = true; a.body.position = a.home + Vector3.down * 20f; back = t + 2.2; }   // (between two steps: both see it at the next)
            string Say(BeachCrab c) => $"{c.Does} at {c.DoesAt % 1000:0.000} side {c.Side} reach {c.Reach} yaw {(float)F(c, "aimYaw"):0.0} out {(float)F(c, "aimReach"):0.000} raise {F(c, "aimRaise"):0.0} stepped {c.StepAt(c.Clock)} grip off {c.LastGripOff:0.000}";
            if (host.Does == BeachCrab.Act.Lift && host.Clock - host.DoesAt < dt * 2 && caught < host.Catches) { caught = host.Catches; apart = 0; note = (goneScene ? "Gone" : asideScene ? "OnlyHost" : "Same") + "\n   host  " + Say(host) + "\n   there " + Say(there); }
            if (host.Held == null && note != "")
            {
                HOST++; if (apart > 0f) { TOOK++; aparts.Add(apart); } else MISSED++;
                if (show || apart > .06f || apart == 0f) Console.WriteLine($"  {note}\n   apart {apart:0.000}"); note = "";
            }
        }
    }
}
