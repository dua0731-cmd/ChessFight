using System.Collections;
using System.Linq;
using ChessFight.Gameplay;
using UnityEngine;
using B = ChessFight.PawnRush.RoyalJewelWorkshopBuilder;
using T = ChessFight.PawnRush.RoyalJewelWorkshopTimes;

namespace ChessFight.PawnRush.Editor
{
    // R1123 12-25 (-jwWeigh), with the game's own pawn: a swinging sieve gives under it the way a hung tray would (weight,
    // landing, a run's start and stop, a jump) and carries it still; a saw cart pushes only what it touches; the grindstones'
    // belts run as fast as the pulleys they lie on.
    public static partial class RoyalJewelWorkshopFxCheck
    {
        static SwingingSieve Sieve(int k) => placed.GetComponentsInChildren<SwingingSieve>().First(s => s.Index == k);
        static float Pitch(SieveGive g) => Mathf.DeltaAngle(0f, g.Tilt.eulerAngles.z);
        static float Tip(SieveGive g) => Mathf.DeltaAngle(0f, g.Tilt.eulerAngles.x);

        // The pawn's feet put on sieve s at x, z of its bed, `up` over it.
        static void PutOn(SwingingSieve s, float x, float z, float up = .05f, float yaw = 0f)
        {
            Vector3 at = frame.InverseTransformPoint(s.transform.position);
            Put(new Vector3(at.x + x, up, at.z + z), yaw);
        }

        static Vector3 OnBed(SwingingSieve s) => s.transform.InverseTransformPoint(driver.FollowTarget.position);

        // Someone drawn where a host says (a frame's step at a time): what another PC's sieve feels.
        sealed class Puppet : MonoBehaviour, ICharacterDriver
        {
            public SwingingSieve on;
            public float speed;
            float x = -1f;
            public void SetCommand(in CharacterCommand command) { }
            public Transform FollowTarget => transform;
            public void Teleport(Vector3 position, Quaternion rotation) { }
            public void Update()
            {
                x += speed * Time.deltaTime;
                if (Mathf.Abs(x) > 1f) { speed = -speed; x = Mathf.Sign(x); }
                transform.position = on.transform.TransformPoint(new Vector3(x, T.PawnHips, 0f));
            }
        }

        // Jumps off sieve 2-1's front, the same run at the same moments of its swing on a sieve that gives and on a stiff one (-jwJumps).
        static IEnumerator Jumps()
        {
            Log("");
            Log("== Jumping off a sieve that gives, beside a stiff one");
            const int Tries = 8;
            const double Slot = T.SieveT * 5.0 / Tries;      // 5 swings to 8 tries: eight different moments, met again by the stiff one
            var s = Sieve(2);
            var reach = new float[2, Tries];
            for (int mode = 0; mode < 2; mode++)
            {
                SwingingSieve.Gives = mode == 0;
                Put(V(5f, .1f, 5f));
                IEnumerator w = Until(0.0, T.SieveT);
                while (w.MoveNext()) yield return null;
                double start = ObstacleClock.Now;
                for (int i = 0; i < Tries; i++)
                {
                    PutOn(s, -1.2f, 0f, .05f, 90f);
                    w = Wait((float)(start + i * Slot + 1.4 - ObstacleClock.Now)); while (w.MoveNext()) yield return null;
                    double from = Time.timeAsDouble;
                    while (OnBed(s).x < .9f && Time.timeAsDouble < from + 1.2) { driver.SetCommand(new CharacterCommand { Move = frame.right, Aim = frame.right, Sprint = true }); yield return null; }
                    Vector3 left = Hips;
                    float bed = OnBed(s).x, sunk = SwingingSieve.Gives ? s.Give.Sunk : 0f, peak = left.y, fast = 0f, rise = 0f;
                    Vector3 last = Hips;
                    for (int n = 0; n < 80; n++)
                    {
                        driver.SetCommand(new CharacterCommand { Move = frame.right, Aim = frame.right, Sprint = true, Jump = n == 0 });
                        yield return null;
                        Vector3 h = Hips;
                        if (n < 8) { rise = Mathf.Max(rise, (h.y - last.y) * 60f); fast = Mathf.Max(fast, (h.x - last.x) * 60f); }
                        last = h;
                        peak = Mathf.Max(peak, h.y);
                        if (n > 8 && h.y < T.PawnHips) { reach[mode, i] = h.x - left.x; break; }
                    }
                    driver.SetCommand(default);
                    Log("      " + (mode == 0 ? "gives" : "stiff") + " " + i + ": " + F(reach[mode, i]) + " m; from " + F(bed) + " on the bed, sunk " + F(-sunk * 100f) + " cm, off at " + F(fast) + " m/s and " + F(rise) + " up, top " + F(peak - left.y) + " m");
                    Put(V(5f, .1f, 5f));
                }
            }
            SwingingSieve.Gives = true;
            float with = 0f, without = 0f, least = 9f, leastStiff = 9f;
            for (int i = 0; i < Tries; i++) { with += reach[0, i] / Tries; without += reach[1, i] / Tries; least = Mathf.Min(least, reach[0, i]); leastStiff = Mathf.Min(leastStiff, reach[1, i]); }
            Check("a jump off it reaches nearly as far as off a stiff one", with > without * .9f && least > leastStiff - .35f,
                  F(with) + " m on average and " + F(least) + " at least, off a stiff one " + F(without) + " and " + F(leastStiff));
        }

        static IEnumerator Weigh()
        {
            Log("");
            Log("== The sieves give under the game's pawn");
            var s = Sieve(2);
            var g = s.Give;
            IEnumerator w;
            Put(V(5f, .1f, 5f));
            w = Wait(1f); while (w.MoveNext()) yield return null;
            Vector2 rest = T.SieveAt(0, 2);
            float off = float.MaxValue;
            for (double d = 0; d <= .06; d += .002) off = Mathf.Min(off, Mathf.Abs(frame.InverseTransformPoint(s.transform.position).x - rest.x + T.SieveShift(2, ObstacleClock.Now - d)));
            Check("nobody on it: the clock's swing alone", g.Still && g.Riders == 0 && off < .01f && Quaternion.Angle(s.transform.rotation, frame.rotation) < .01f, F(off) + " m off the clock");

            // stood in the middle, at each side, at a corner
            foreach (var (name, x, z) in new[] { ("the middle", 0f, 0f), ("its west side", -1.15f, 0f), ("its east side", 1.15f, 0f), ("its south side", 0f, -2f), ("its north side", 0f, 2f) })
            {
                PutOn(s, x, z);
                w = Wait(3.2f); while (w.MoveNext()) yield return null;
                Vector3 on = OnBed(s);
                float low = -Pitch(g) * Mathf.Sign(x), side = Tip(g) * Mathf.Sign(z);
                bool down = (x == 0f ? Mathf.Abs(Pitch(g)) < .8f : low > 1f) && (z == 0f ? Mathf.Abs(Tip(g)) < .8f : side > 1f);
                bool stays = new Vector2(on.x - x, on.z - z).magnitude < .35f && Mathf.Abs(on.y - T.PawnHips) < .15f;
                Check("stood on " + name + ": sinks, tips to that side, carries it", g.Riders == 1 && g.Sunk < -.02f && down && stays,
                      "sunk " + F(-g.Sunk * 100f) + " cm, along " + F(Pitch(g)) + " and across " + F(Tip(g)) + " degrees; the pawn " + F(new Vector2(on.x - x, on.z - z).magnitude) + " m from where it was put after 3.2 s");
                if (x != 0f || z != 0f)
                {
                    Vector3 at = frame.InverseTransformPoint(s.transform.position);
                    Aim(at + (x != 0f ? V(0f, .7f, -5.2f) : V(-4.6f, .8f, 0f)), at + V(0f, .1f, 0f), 50f);
                    yield return null; yield return null;
                    Shot("weigh_" + name.Split(' ')[1]);
                }
            }

            // let go from a jump's height at its side: knocked down, bobs, calms
            PutOn(s, 1f, 0f, 1f);
            float deepest = 0f, most = 0f, highest = -9f; int turns = 0; float before = 0f, dir = 0f;
            double until = Time.timeAsDouble + 3.0;
            while (Time.timeAsDouble < until)
            {
                deepest = Mathf.Min(deepest, g.Sunk); most = Mathf.Max(most, Mathf.Abs(Pitch(g)));
                if (deepest < -.05f) highest = Mathf.Max(highest, g.Sunk);
                float d = Mathf.Sign(g.Sunk - before); if (d != dir && Mathf.Abs(g.Sunk - before) > .0005f) { turns++; dir = d; }
                before = g.Sunk;
                yield return null;
            }
            Check("landed on from 1 m: knocked down, bobs, calms", deepest < -.07f && highest > deepest + .03f && turns >= 2 && Mathf.Abs(OnBed(s).x) < 1.6f,
                  F(-deepest * 100f) + " cm down at most, back up to " + F(-highest * 100f) + ", then " + F(-g.Sunk * 100f) + "; " + F(most) + " degrees at most, " + turns + " turns");

            // a run's start shoves it back, its stop drags it along
            PutOn(s, -1.1f, 0f, .05f, 90f);
            w = Wait(4f); while (w.MoveNext()) yield return null;
            float still = g.Along, back = 0f, fore = 0f, fastest = 0f;
            Go(Vector3.right);
            double from = Time.timeAsDouble;
            Vector3 last = OnBed(s);
            while (OnBed(s).x < .55f && Time.timeAsDouble < from + 2.0) { yield return null; back = Mathf.Min(back, g.Along - still); fastest = Mathf.Max(fastest, (OnBed(s).x - last.x) * 60f); last = OnBed(s); }
            driver.SetCommand(default);
            float atStop = g.Along;
            w = Wait(1.3f); while (w.MoveNext()) { fore = Mathf.Max(fore, g.Along - atStop); yield return null; }
            Check("a run's start shoves it back, its stop drags it along", back < -.02f && fore > .02f,
                  "running to " + F(fastest) + " m/s: " + F(back * 100f) + " cm back; stopping: " + F(fore * 100f) + " cm forward");

            // on another PC: a pawn drawn a frame at a time
            Put(V(5f, .1f, 5f));
            w = Wait(3f); while (w.MoveNext()) yield return null;
            var fake = new GameObject("puppet") { }; fake.AddComponent<SphereCollider>().radius = .2f; fake.GetComponent<Collider>().isTrigger = false;
            fake.AddComponent<Rigidbody>().isKinematic = true;
            var puppet = fake.AddComponent<Puppet>(); puppet.on = s; puppet.speed = 0f;
            w = Wait(4f); while (w.MoveNext()) yield return null;
            float sank = g.Sunk, shake = 0f, a1 = g.Sunk, a2 = g.Sunk;
            for (int i = 0; i < 60; i++) { yield return null; shake = Mathf.Max(shake, Mathf.Abs(g.Sunk - 2f * a1 + a2)); a2 = a1; a1 = g.Sunk; }
            Check("drawn from a host's word it gives alike and does not shiver", sank < -.02f && shake < .002f, "sunk " + F(-sank * 100f) + " cm, " + F(shake * 1000f) + " mm of shiver a frame");
            Object.Destroy(fake);

            // ---------------------------------------------------------------- the carts
            Log("");
            Log("== The saw cart pushes what it touches");
            float top = float.MinValue, post = T.CartDepth * .5f - .15f;
            Put(V(25f, B.SawY + .05f, 45.5f));
            w = Wait(.8f); while (w.MoveNext()) yield return null;
            foreach (var c in pawn.GetComponentsInChildren<Collider>()) if (c.enabled && !c.isTrigger) top = Mathf.Max(top, frame.InverseTransformPoint(c.bounds.max).y - B.SawY);
            Log("      the pawn is " + F(top) + " m tall; the stone hangs " + F(T.CartClear) + " m over the floor");
            var cart = placed.GetComponentsInChildren<SawCart>().First(c => c.Index == 0);
            foreach (var (name, z, hit) in new[] { ("between the posts, as tall as it stands (the stone hangs lower)", 0f, true), ("in a post's way", post, true), ("0.5 m beside the posts", post + .5f, false) })
            {
                // set down behind the cart's west end while it is at the saw; it comes back over the spot
                w = Until(T.CartLoad + T.CartGo + .4 - T.CartAt[0], T.CartT); while (w.MoveNext()) yield return null;
                Put(V(B.StripX0 + 1.6f, B.SawY + .03f, T.CartZ[0] + z));
                int pushes = cart.Pushed;
                float x0 = B.StripX0 + 1.6f, moved = 0f;
                bool shot = false;
                w = Wait(T.CartSaw - .4f + T.CartBack + .3f);
                while (w.MoveNext())
                {
                    moved = Mathf.Max(moved, x0 - Hips.x);
                    if (!shot && cart.transform.localPosition.x < x0 + 1.4f)
                    {
                        shot = true;
                        Aim(V(B.StripX0 - 1.6f, B.SawY + 1.5f, T.CartZ[0] - 3.4f), V(B.StripX0 + 2f, B.SawY + .6f, T.CartZ[0]), 60f);
                        Shot("cart_" + (z == 0f ? "under" : hit ? "post" : "beside"));
                    }
                    yield return null;
                }
                int got = cart.Pushed - pushes;
                Check("a pawn " + name + (hit ? " is pushed" : " is left alone"), hit ? got == 1 && moved > .4f : got == 0 && moved < .3f, got + " pushes, moved " + F(moved) + " m west");
            }

            // ---------------------------------------------------------------- the belts
            Log("");
            Log("== The grindstones' belts");
            Put(V(5f, .1f, 5f));
            var belts = placed.GetComponentInChildren<JewelBelts>();
            Check("ten belts, two of them crossed", belts != null && belts.Belts.Count == T.StoneN && belts.Belts.Count(b => b.crossed) == T.With.Length, belts == null ? "none" : belts.Belts.Count + " belts");
            if (belts == null) yield break;
            foreach (var b in new[] { belts.Belts[0], belts.Belts[2] })
            {
                float jump = 0f, bend = 1f, rim = 0f;
                JewelBelts.Path(b, 0f, out var p0, out var a0, out var o0);
                for (int i = 1; i <= 4000; i++)
                {
                    JewelBelts.Path(b, b.length * i / 4000f, out var p, out var along, out var outer);
                    jump = Mathf.Max(jump, (p - p0).magnitude / (b.length / 4000f));
                    bend = Mathf.Min(bend, Vector3.Dot(outer, o0));
                    p0 = p; o0 = outer;
                }
                // the belt against the rims it lies on, over a tenth of a second
                double t0 = ObstacleClock.Now, t1 = t0 + .1;
                float ran = Mathf.Repeat(JewelBelts.Run(b, t1) - JewelBelts.Run(b, t0) + b.length * .5f, b.length) - b.length * .5f;
                float low = Mathf.DeltaAngle(JewelBelts.LowerTurn(b, t0), JewelBelts.LowerTurn(b, t1)) * Mathf.Deg2Rad * JewelBelts.Round;
                float high = Mathf.DeltaAngle(JewelBelts.UpperTurn(b, t0), JewelBelts.UpperTurn(b, t1)) * Mathf.Deg2Rad * JewelBelts.Round * (b.crossed ? -1f : 1f);
                rim = Mathf.Max(Mathf.Abs(ran - low), Mathf.Abs(ran - high));
                Check((b.crossed ? "a crossed" : "an open") + " belt is one loop and runs with both pulleys", jump < 1.06f && bend > .99f && rim < .0005f && Mathf.Abs(ran) > .01f,
                      F(b.length) + " m round, " + F(ran * 10f) + " m/s, " + F(rim * 1000f) + " mm of slip in 0.1 s; stretched " + F(jump) + " at most");
            }
            int laid = belts.Laid;
            var clock = System.Diagnostics.Stopwatch.StartNew();
            Aim(V(25f, B.GrindY + 2.2f, 80f), V(28.3f, B.GrindY + .4f, 83f), 60f);
            w = Wait(.5f); while (w.MoveNext()) yield return null;
            Check("they are laid anew while seen", belts.Laid > laid + 20, (belts.Laid - laid) + " times in 0.5 s");
            foreach (var (name, k, eye, up) in new[] { ("open_low", 0, V(1.5f, .9f, -1.0f), .1f), ("open_top", 0, V(1.3f, 4.2f, -1.1f), 5.2f), ("crossed_mid", 2, V(2.4f, 2.6f, -1.6f), 2.6f), ("crossed_top", 2, V(1.3f, 4.2f, -1.1f), 5.2f) })
            {
                var b = belts.Belts[k];
                Vector3 at = frame.InverseTransformPoint(b.at.position);
                Aim(at + eye, at + V(0f, up, 0f), name.EndsWith("mid") ? 75f : 55f);
                for (int i = 0; i < 4; i++) yield return null;
                Shot("belt_" + name + "_a");
                w = Wait(.6f); while (w.MoveNext()) yield return null;
                Shot("belt_" + name + "_b");
            }
            Aim(V(24.2f, B.GrindY + 2.4f, 76.6f), V(28f, B.GrindY + 1.6f, 85f), 65f);
            for (int i = 0; i < 4; i++) yield return null;
            Shot("belt_row");
        }
    }
}
