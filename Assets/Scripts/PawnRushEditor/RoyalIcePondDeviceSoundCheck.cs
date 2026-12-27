using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using ChessFight.Gameplay;
using UnityEngine;
using B = ChessFight.PawnRush.RoyalIcePondBuilder;
using T = ChessFight.PawnRush.RoyalIcePondTimes;
using Object = UnityEngine.Object;

namespace ChessFight.PawnRush.Editor
{
    // R1120 12-27: signs 3 - 7 of the pond's sounds and its air (RoyalIcePondSound.Carousel / Pavilion / Bridge / Slide / Air), a
    // part of Tools/Run-RoyalIcePondEffects.ps1 -Sounds. Counts and times only; how they sound is for a person's ears.
    public static partial class RoyalIcePondEffectsCheck
    {
        sealed class Told { public string name; public double at; public Vector3 spot; public float gain; }

        static readonly List<Told> told = new List<Told>();
        static Told[] Of(string start) => told.Where(h => h.name.StartsWith(start)).ToArray();

        // Did `name` start once at each of these seconds of a round (from `from` on), and not else?
        static bool OnTime(string name, double cycle, double from, float[] seconds, out string how, float slack = .04f)
        {
            var all = Of(name);
            var at = all.Select(h => (float)T.Mod(h.at, cycle)).ToArray();
            how = name + " " + string.Join(" ", at.Select(x => F(x)));
            return all.Length == seconds.Length && seconds.All(s => at.Any(a => Mathf.Abs(Mathf.DeltaAngle(a * 360f / (float)cycle, s * 360f / (float)cycle)) * (float)cycle / 360f < slack));
        }

        static int LoopsHeard(RoyalIcePondSound sound) => sound.GetComponentsInChildren<AudioSource>().Count(a => a.name.StartsWith("Ice pond loop") && a.isPlaying && a.volume > .003f
            && (a.spatialBlend < .5f || (a.transform.position - cam.transform.position).sqrMagnitude < a.maxDistance * a.maxDistance));

        static IEnumerator DeviceSounds(RoyalIcePondSound sound)
        {
            Action<string, Vector3, float> hear = (n, at, g) => told.Add(new Told { name = n, at = ObstacleClock.Now, spot = frame.InverseTransformPoint(at), gain = g });
            sound.Heard += hear;
            double kept = ObstacleClock.SceneOffset;
            var glaze = placed.GetComponentInChildren<GlazeBridge>(true);
            Vector3 OnBridge(float side, float down, float up) => frame.InverseTransformPoint(glaze.transform.TransformPoint(new Vector3(side, glaze.Rise * (T.GlazeLen - down) / T.GlazeLen + up, T.GlazeLen - down)));
            Vector3 InLane(int lane, float r, float up) => T.P(r, T.VaultA0 + T.Deg((T.SlideS0[lane] + T.SlideS1[lane]) * .5f), T.VaultY + up);

            // ---- the floors
            bool Floor(string where, Vector3 at, string step)
            {
                var f = CourseSurfaceSound.Under(frame.TransformPoint(at), 1.2f, null);
                int clips = 0;
                if (f != null && f.step != null) { for (int i = 0; i < f.stepTakes; i++) if (Resources.Load<AudioClip>(f.step + i) != null) clips++; for (int i = 0; i < f.landTakes; i++) if (Resources.Load<AudioClip>(f.land + i) != null) clips++; }
                bool ok = f != null && f.step != null && f.step.EndsWith(step) && clips == f.stepTakes + f.landTakes;
                Log("      " + where + ": " + (f == null ? "not marked" : f.step + ", " + f.land + ", " + clips + " clips") + (ok ? "" : "   <-- not " + step));
                return ok;
            }
            var floe = placed.GetComponentsInChildren<PondFloe>(true).First(p => p.Ring == 0);
            bool floors = Floor("the pavilion's roof", T.P(4.2f, 200f, T.PavRoofY(4.2f)), "IpSnowStep") & Floor("its crown", T.P(1.5f, 200f, T.PavRoofY(1.5f)), "IpSnowStep")
                          & Floor("the ice house's roof, in a lane", InLane(0, 46.5f, 0f), "IpSnowStep") & Floor("its rib", T.P(T.BankRun, T.RibA(1) + T.Deg(T.RibD * .5f), T.VaultY), "IpSnowStep")
                          & Floor("a floe", frame.InverseTransformPoint(floe.transform.position) + V(0f, .05f, 0f), "IpFloeStep");
            Check("sounds: underfoot on snow and on a floe", floors, "above");
            Phase(1.9, T.GlazeCycle);
            yield return null;
            bool iced = Floor("the bridge, glazed", OnBridge(0f, 4f, 0f), "IpIceStep"), below = Floor("the bridge under the glaze", T.P(11f, T.BridgeA, T.BridgeY(11f)), "IpStoneStep");
            Phase(7.5, T.GlazeCycle);
            yield return null;
            bool sanded = Floor("the bridge, sanded", OnBridge(0f, 4f, 0f), "SandWalk");
            Check("sounds: the bridge turns from ice to sand underfoot", iced && below && sanded, "above");
            var wall = CourseSurfaceSound.Held(frame.TransformPoint(T.P(T.RPav + .3f, 200f, 1.5f)), 1f);
            var lattice = CourseSurfaceSound.Held(frame.TransformPoint(V(3.5f, 6.5f, T.TowerZ0 - .6f)), 1f);
            Check("sounds: both lattices are climbed as a ladder", wall != null && lattice != null && wall.name.Contains("lattice") && lattice.name.Contains("lattice") && Resources.Load<AudioClip>(wall.climb) != null, (wall == null ? "none" : wall.name + " " + wall.climb) + ", " + (lattice == null ? "none" : lattice.name));

            foreach (bool online in new[] { false, true })
            {
                if (online) ObstacleClock.UseOnlineSize(true); else ObstacleClock.SceneOffset = kept;
                string how = online ? " (online clock)" : "";
                int most = 0, begun = 0;
                IEnumerator Round(Vector3 ear, double cycle, double at, double rounds = 1.0, Action each = null)
                {
                    cam.transform.position = frame.TransformPoint(ear);
                    Phase(at, cycle);
                    for (int i = 0; i < 30; i++) yield return null;      // (the loops of the place before are gone)
                    told.Clear();
                    double from = ObstacleClock.Now;
                    while (ObstacleClock.Now - from < cycle * rounds - 1.0 / 120.0)
                    {
                        yield return null;
                        each?.Invoke();
                        most = Mathf.Max(most, LoopsHeard(sound));
                        begun = Mathf.Max(begun, told.Count(h => ObstacleClock.Now - h.at < .5));
                    }
                }

                // ---- sign 3: one turn of the carousel, from behind whoever waits for a handle
                var run = Round(T.Grab + V(3f, 3.4f, -5f), T.Turn, .7);
                while (run.MoveNext()) yield return null;
                var come = Of("IpHandleCome");
                bool ahead = come.Length == T.Arms;
                foreach (var h in come) { float best = 9f; for (int j = 0; j < T.Arms; j++) best = Mathf.Min(best, Mathf.Abs(Mathf.DeltaAngle(T.ArmAngle(h.at + .4, j), T.GrabAt))); ahead &= best < 1.5f; }
                Check("carousel sounds: a handle is told before it comes" + how, ahead, come.Length + " in a turn, .4 s before each");
                Check("carousel sounds: the hangers creak, the sails sweep" + how, Of("IpHangerCreak").Length >= 5 && Of("IpHangerCreak").Length <= 6 && Of("IpMillSail").Length >= 2 && Of("IpMillSail").Length <= 3 && Of("IpHandleGrab").Length == 0, Of("IpHangerCreak").Length + " creaks, " + Of("IpMillSail").Length + " sweeps, " + Of("IpArmSnow").Length + " + " + Of("IpMillSnow").Length + " bits of snow, no one hanging: " + Of("IpHandleGrab").Length);

                // ---- sign 4: the pavilion, one turn of its paddle wheels, from over the floes
                float behindMost = 0f, behindLeast = 99f, lap = 9f, lapOff = 0f;
                int frames = 0;
                var over = T.P(9f, 95f, 3.4f);
                int near = placed.GetComponentInChildren<EaveSnow>(true).Paddles.Count(w => (w.position - frame.TransformPoint(over)).magnitude < 12f);
                run = Round(over, 9.0, .2, 1.0, () =>
                {
                    var p = frame.InverseTransformPoint(sound.PourAt);
                    float d = (float)T.Mod(T.Angle(p) - T.SnowAngle(ObstacleClock.Now), 360.0);
                    behindMost = Mathf.Max(behindMost, d); behindLeast = Mathf.Min(behindLeast, d);
                    if (++frames < 90) return;
                    lap = Mathf.Min(lap, Mathf.Max(sound.LapLoud(0), sound.LapLoud(1)));
                    for (int i = 0; i < 2; i++) if (sound.LapLoud(i) > .5f) lapOff = Mathf.Max(lapOff, placed.GetComponentsInChildren<PondFloe>(true).Min(f => (f.transform.position - sound.LapAt(i)).magnitude));
                });
                while (run.MoveNext()) yield return null;
                Check("pavilion sounds: the snow pours where it falls" + how, behindLeast > 5f && behindMost < T.SnowSpan, "loop " + F(behindLeast) + " - " + F(behindMost) + " degrees behind the cart (it falls over " + F(T.SnowSpan) + ")");
                Check("pavilion sounds: paddles, axles, the vane, the nearest floes" + how, Of("IpPaddleSlap").Length >= 14 && Of("IpPaddleSlap").Length <= 16 && near >= 1 && Of("IpPaddleAxle").Length == near && Of("IpVaneCreak").Length >= 1 && lap > .1f && lapOff < .3f && Of("IpEaveWarn").Length == 0,
                      Of("IpPaddleSlap").Length + " slaps, " + Of("IpPaddleAxle").Length + " axle creaks (" + near + " wheels within 12 m), " + Of("IpVaneCreak").Length + " of the vane; the water under a floe at least " + F(lap) + ", " + F(lapOff) + " m off it; no one on the wall: " + Of("IpEaveWarn").Length + " warnings");

                // ---- sign 5: the bridge
                float rollRun = 9f, rollRest = 0f, winchUp = 9f, winchRest = 0f, carriedOff = 0f; int carriedMost = 0;
                run = Round(OnBridge(0f, 7f, 3.4f) + V(1.5f, 0f, -1f), T.GlazeCycle, 7.0, 1.0, () =>
                {
                    double now = ObstacleClock.Now;
                    float u = (float)T.Mod(now, T.GlazeCycle);
                    if (u > .3f && u < 1.3f || u > 3.9f && u < 4.9f) rollRun = Mathf.Min(rollRun, sound.CartRollLoud);
                    if (u > 1.6f && u < 3.5f || u > 5.2f) rollRest = Mathf.Max(rollRest, sound.CartRollLoud);
                    if (u > 2.1f && u < 4.2f || u > 5.7f && u < 7.8f) winchUp = Mathf.Min(winchUp, sound.WinchLoud);
                    if (u < 1.6f || u > 4.7f && u < 5.2f || u > 8.3f) winchRest = Mathf.Max(winchRest, sound.WinchLoud);
                    carriedMost = Mathf.Max(carriedMost, sound.Carried);
                    if (u > .1f && u < 1.2f && sound.Carried > 0)
                    {
                        float best = 9f;
                        for (int i = 0; i < sound.Carried; i++) best = Mathf.Min(best, (frame.InverseTransformPoint(sound.CarriedAt(i)) - OnBridge(T.CartRail, T.CartAt(u, T.SheetV), .5f)).magnitude);
                        carriedOff = Mathf.Max(carriedOff, best);
                    }
                });
                while (run.MoveNext()) yield return null;
                bool all = true; string log = "";
                foreach (var (name, at) in new (string, float[])[]
                {
                    ("IpGlazeWarn", new[] { 8.2f }), ("IpFlapOpen", new[] { 0f }), ("IpSlushPour", new[] { 0f }), ("IpIceWave", new[] { 0f }), ("IpGlazeSet", new[] { .7f, 1.5f }), ("IpFlapShut", new[] { 1.69f }),
                    ("IpGlazeStop", new[] { 1.333f, 4.933f }), ("IpGlazeHome", new[] { 4.333f, 7.933f }), ("IpSandWarn", new[] { 2.8f }), ("IpSandPour", new[] { 3.6f }), ("IpIceHeave", new[] { 3.65f, 4.03f, 4.41f, 4.79f }), ("IpDiscDown", new[] { 4.933f }),
                })
                {
                    bool ok = OnTime(name, T.GlazeCycle, 0.0, at, out var line);
                    all &= ok;
                    log += line + (ok ? "; " : " <-- not " + string.Join(" ", at.Select(x => F(x))) + "; ");
                }
                Check("bridge sounds: every beat of a round" + how, all && Of("IpPlateFall").Length == 4 && Of("IpBridgeSpill").Length == 2, log + Of("IpPlateFall").Length + " plates, " + Of("IpBridgeSpill").Length + " spills");
                Check("bridge sounds: the carts' wheels and winches" + how, rollRun > .95f && rollRest < .05f && winchUp > .95f && winchRest < .05f, "wheels " + F(rollRun) + " running, " + F(rollRest) + " standing; winch " + F(winchUp) + " / " + F(winchRest));
                Check("bridge sounds: the slush goes down with its cart" + how, carriedMost >= 2 && carriedOff < .25f, carriedMost + " going along at most, " + F(carriedOff) + " m off the cart");
                var side = Of("IpGlazeWarn").Concat(Of("IpSandWarn")).Select(h => glaze.transform.InverseTransformPoint(frame.TransformPoint(h.spot)).x).ToArray();
                Check("bridge sounds: ice on the right, sand on the left" + how, side.Length == 2 && side[0] > 2f && side[1] < -2f, string.Join(" / ", side.Select(x => F(x))) + " m aside");

                // ---- sign 6: the avalanche, from the stairs' end of the roof's clear middle
                run = Round(T.P(47f, T.VaultMid, T.VaultY + 3.4f), T.SlideCycle, 5.0);
                while (run.MoveNext()) yield return null;
                all = true; log = "";
                foreach (var (name, at) in new (string, float[])[]
                {
                    ("IpSlideCrack", new[] { 6.7f, 2.7f }), ("IpSlideWarn", new[] { 6.7f, 2.7f }), ("IpSlideRun", new[] { 0f, 4f }), ("IpSlideWedge", new[] { .6f, 1.3f, 4.6f, 5.3f }), ("IpSlidePour", new[] { 1.35f, 5.35f }), ("IpSlideSplash", new[] { 2.35f, 6.35f }),
                })
                {
                    bool ok = OnTime(name, T.SlideCycle, 0.0, at, out var line);
                    all &= ok;
                    log += line + (ok ? "; " : " <-- not " + string.Join(" ", at.Select(x => F(x))) + "; ");
                }
                bool own = true;
                foreach (var h in Of("IpSlideWarn")) { int lane = T.Mod(h.at, T.SlideCycle) > 5.0 ? 0 : 1; float s = T.SlideS(h.spot); own &= s > T.SlideS0[lane] && s < T.SlideS1[lane]; }
                Check("avalanche sounds: every beat of a round" + how, all && Of("IpSlideSettle").Length >= 7 && Of("IpSlideSettle").Length <= 9, log + Of("IpSlideSettle").Length + " last lumps");
                Check("avalanche sounds: the warning comes from the lane that goes" + how, own && Of("IpSlideWarn").Length == 2, string.Join(" / ", Of("IpSlideWarn").Select(h => F(T.SlideS(h.spot)))) + " m along the roof");
                Check("sounds: not too many at once by the devices" + how, most <= 14 && begun <= 14, most + " loops at most, " + begun + " one-offs begun within half a second at most");

                // ---- a clock that jumps plays nothing it skipped
                Phase(1.0, 360.0);
                yield return null; yield return null;
                told.Clear();
                Phase(200.0, 360.0);
                yield return null;
                var jumped = told.Where(h => new[] { "IpHandle", "IpHanger", "IpMillSail", "IpPaddle", "IpGlaze", "IpFlap", "IpSlush", "IpIceWave", "IpSand", "IpIceHeave", "IpSlide" }.Any(n => h.name.StartsWith(n))).ToArray();
                Check("device sounds: a clock's jump is silent" + how, jumped.Length == 0, jumped.Length + " heard " + string.Join(" ", jumped.Select(h => h.name)));
            }
            ObstacleClock.SceneOffset = kept;

            // ---- the air: four places
            string airs = ""; bool air = true; var ones = new Dictionary<string, int>();
            foreach (var (where, at, bowl, yard, wind) in new[] { ("over the ice", T.P(24f, 160f, 3f), 1f, 0f, 0f), ("in the entry yard", V(4f, 6.5f, 3f), .5f, 1f, -1f), ("on the pavilion", T.P(2f, 180f, 8.6f), 1f, 0f, -1f), ("on the slide tower", V(0f, 14f, 118f), .5f, 1f, .6f) })
            {
                cam.transform.position = frame.TransformPoint(at);
                told.Clear();
                for (int i = 0; i < 1100; i++) yield return null;
                bool ok = Mathf.Abs(sound.Air(0) - bowl) < .02f && Mathf.Abs(sound.Air(1) - yard) < .02f && (wind < 0f || Mathf.Abs(sound.Air(2) - wind) < .02f);
                air &= ok;
                airs += where + ": bowl " + F(sound.Air(0)) + " yard " + F(sound.Air(1)) + " wind " + F(sound.Air(2)) + " loops " + LoopsHeard(sound) + (ok ? "; " : " <-- ; ");
                foreach (var n in new[] { "IpGust", "IpLantern", "IpBrash", "IpIceGroan", "IpFirSnow" }) { ones.TryGetValue(n, out int had); ones[n] = had + Of(n).Length; }
            }
            Check("air: the flat tones by place", air, airs);
            Check("air: now and then", ones["IpGust"] >= 2 && ones["IpBrash"] >= 2 && ones["IpIceGroan"] >= 2 && ones["IpFirSnow"] >= 1, "in 73 s: " + string.Join(", ", ones.Select(o => o.Key + " " + o.Value)));
            cam.transform.position = frame.TransformPoint(T.P(36f, 178f, 4f));
            for (int i = 0; i < 90; i++) yield return null;
            bool pennant = sound.PlaceHeard("KnightStablesSfx/KsBannerFlap"), lapping = sound.PlaceHeard("PawnRushGardenSfx/MoatLap"), shaft = sound.PlaceHeard("IpShaftWater"), market = sound.PlaceHeard("IpMarket");
            cam.transform.position = frame.TransformPoint(T.P(0f, 0f, 14f));      // (the sleigh is within its bells' 70 m from here all the way round)
            for (int i = 0; i < 30; i++) yield return null;
            bool bells = sound.BellsHeard;
            cam.transform.position = frame.TransformPoint(T.P(46f, 178f, 9f));
            for (int i = 0; i < 30; i++) yield return null;
            Check("air: what stands about the pond", pennant && lapping && shaft && market && bells && sound.PlaceHeard("IpCocoaSteam"), "by the mast: pennant " + pennant + ", water " + lapping + ", shaft " + shaft + ", market " + market + "; over the middle: the sleigh's bells " + bells + "; by the west bank: a cocoa cart " + sound.PlaceHeard("IpCocoaSteam"));
            cam.transform.position = frame.TransformPoint(V(0f, 6f, -8f));
            for (int i = 0; i < 120; i++) yield return null;
            float leak = sound.GetComponentsInChildren<AudioSource>().Where(a => a.name.StartsWith("Ice pond")).Max(a => a.name.StartsWith("Ice pond loop") && a.isPlaying ? a.volume : 0f);
            Check("air: silent in the corridor", leak < .001f, "loudest loop " + F(leak));

            // ---- pawns: a floe
            var body = Sledder(frame.InverseTransformPoint(floe.transform.position) + V(0f, 1.4f, 0f), out var driver, out var feet);
            told.Clear();
            for (int i = 0; i < 80; i++) { cam.transform.position = floe.transform.position + frame.TransformDirection(V(0f, 3.4f, -5.6f)); yield return null; }
            int dips = Of("IpFloeDip").Length, tips = Of("IpFloeTip").Length;
            var second = Sledder(frame.InverseTransformPoint(floe.transform.position) + V(.4f, 1.4f, 0f), out _, out _);
            for (int i = 0; i < 70; i++) { cam.transform.position = floe.transform.position + frame.TransformDirection(V(0f, 3.4f, -5.6f)); yield return null; }
            int tipped = Of("IpFloeTip").Length, dips2 = Of("IpFloeDip").Length, bobs = Of("IpFloeBob").Length;
            Object.Destroy(body); Object.Destroy(second);
            for (int i = 0; i < 40; i++) { cam.transform.position = floe.transform.position + frame.TransformDirection(V(0f, 3.4f, -5.6f)); yield return null; }
            Check("floe sounds: a landing, two tip it, the last one leaves", dips == 1 && tips == 0 && tipped == 1 && dips2 >= 2 && Of("IpFloeBob").Length - bobs == 1, dips + " dip by the first, " + (dips2 - dips) + " by the second, " + tipped + " tip, " + (Of("IpFloeBob").Length - bobs) + " bob after them");

            // ---- a handle: one who hangs on for real, one a client draws, one who only stands there
            var carousel = placed.GetComponentInChildren<SkateCarousel>(true);
            body = Sledder(T.Grab + V(0f, .3f, -2.2f), out driver, out feet);
            var pawn = Ragdoll(body);
            var watched = feet;
            void Behind() => cam.transform.position = watched.LaunchFrom + frame.TransformDirection(V(0f, 3.4f, -5.6f));
            told.Clear();
            for (int i = 0; i < 300; i++) { Behind(); yield return null; }
            int stood = Of("IpHandleGrab").Length;
            string took = "never"; float loud = 0f;
            told.Clear();
            foreach (float under in new[] { .75f, .6f, .9f, 1.05f })
                foreach (float beside in new[] { .3f, .42f })
                {
                    if (took != "never") continue;
                    var h = T.Handle(ObstacleClock.Now, 0);
                    var o = new Vector3(h.x - T.K.x, 0f, h.z - T.K.y).normalized;
                    var step = new GameObject("check: a step on the carousel");
                    step.transform.SetPositionAndRotation(frame.TransformPoint(h + o * (beside + .1f) + Vector3.down * (under + .05f)), Quaternion.LookRotation(frame.TransformDirection(-o)));
                    step.transform.SetParent(carousel.transform, true);
                    step.AddComponent<BoxCollider>().size = new Vector3(1.2f, .1f, 1f);
                    driver.SetCommand(default);
                    driver.Teleport(frame.TransformPoint(h + o * beside + Vector3.down * (under - .02f)), Quaternion.LookRotation(frame.TransformDirection(-o)));
                    for (int i = 0; i < 90 && took == "never"; i++)
                    {
                        var now = T.Handle(ObstacleClock.Now, 0);
                        driver.SetCommand(i < 15 ? default : new CharacterCommand { Grab = true, Move = frame.TransformDirection(new Vector3(T.K.x - now.x, 0f, T.K.y - now.z).normalized) * .25f });
                        Behind();
                        yield return null;
                        if (Held(pawn) == "True") took = F(under) + " m under it, " + F(beside) + " m out";
                    }
                    Object.Destroy(step);
                }
            int hung = 0, rode = 0;
            for (int i = 0; i < 90; i++) { driver.SetCommand(new CharacterCommand { Grab = true }); Behind(); yield return null; loud = Mathf.Max(loud, sound.RideLoud); if (Held(pawn) == "True") { hung++; if (sound.Riding == 1) rode++; } }
            int grabs = Of("IpHandleGrab").Length, lets = Of("IpHandleLet").Length;
            for (int i = 0; i < 60; i++) { driver.SetCommand(default); Behind(); yield return null; }
            Check("handle sounds: one who hangs on", took != "never" && stood == 0 && grabs >= 1 && grabs <= 2 && rode > hung * .9f && loud > .9f && Of("IpHandleLet").Length - lets == 1 && sound.Riding == 0 && sound.RideLoud < .05f,
                  "took hold from " + took + "; " + grabs + " grabs heard (standing by as three handles passed: " + stood + "), carried " + rode + " of " + hung + " frames, loop up to " + F(loud) + ", " + (Of("IpHandleLet").Length - lets) + " letting go, loop after it " + F(sound.RideLoud));
            Object.Destroy(body);
            for (int i = 0; i < 10; i++) yield return null;
            body = Sledder(T.Grab + V(0f, .3f, -2.2f), out driver, out feet);
            watched = feet;
            for (int i = 0; i < 6; i++) yield return null;
            var doll = new RoyalIcePondPuppet(body, feet);
            told.Clear(); loud = 0f;
            Vector3 last = default;
            for (int i = 0; i < 170; i++)
            {
                if (i < 120) { var h = T.Handle(ObstacleClock.Now, 2); var o = new Vector3(h.x - T.K.x, 0f, h.z - T.K.y).normalized; last = h + o * .45f + Vector3.down * 1.05f; }
                else last += Vector3.down * .02f;
                doll.Put(frame.TransformPoint(last));
                Behind();
                yield return null;
                loud = Mathf.Max(loud, sound.RideLoud);
            }
            Check("handle sounds: a client's puppet", Of("IpHandleGrab").Length == 1 && Of("IpHandleLet").Length == 1 && loud > .9f && sound.Riding == 0, Of("IpHandleGrab").Length + " grab, loop up to " + F(loud) + ", " + Of("IpHandleLet").Length + " letting go");

            // ---- the eave: a puppet that hangs on the wall as the snow comes round
            Phase(1.0, T.SnowTurn);
            told.Clear();
            for (int i = 0; i < 420; i++) { doll.Put(frame.TransformPoint(T.P(T.RPav + .45f, 200f, 1.1f))); cam.transform.position = frame.TransformPoint(T.P(T.RPav + 6f, 200f, 4.4f)); yield return null; }
            var warned = Of("IpEaveWarn"); var knocked = Of("IpSnowKnock");
            float lead2 = warned.Length > 0 && knocked.Length > 0 ? (float)(knocked[0].at - warned[0].at) : -1f;
            Check("eave sounds: a warning, then the snow", warned.Length >= 1 && warned.Length <= 2 && knocked.Length >= 1 && Mathf.Abs(lead2 - .5f) < .08f, warned.Length + " warnings, " + knocked.Length + " knocks, " + F(lead2) + " s between");
            Object.Destroy(body);
            for (int i = 0; i < 10; i++) yield return null;

            // ---- the wave and the avalanche: on the host, then as a client that only hears of it
            foreach (bool client in new[] { false, true })
            {
                ObstacleClock.Authority = !client;
                Phase(8.3, T.GlazeCycle);
                body = Sledder(OnBridge(0f, 3f, .15f), out driver, out feet);
                watched = feet;
                told.Clear();
                for (int i = 0; i < 110; i++) { Behind(); yield return null; }
                int waves = Of("IpWaveHit").Length;
                float when = waves > 0 ? (float)T.Mod(Of("IpWaveHit")[0].at, T.GlazeCycle) : -1f;
                Object.Destroy(body);
                Phase(7.2, T.SlideCycle);
                body = Sledder(InLane(0, 46.5f, .2f), out driver, out feet);
                watched = feet;
                told.Clear();
                for (int i = 0; i < 150; i++) { Behind(); yield return null; }
                int caught = Of("IpSlideCatch").Length;
                Object.Destroy(body);
                for (int i = 0; i < 5; i++) yield return null;
                if (!client) { Check("host's hits: the wave and the avalanche", waves == 1 && when > .4f && when < .75f && caught == 1, waves + " by the wave " + F(when) + " s after it set off, " + caught + " by the avalanche"); continue; }
                told.Clear();
                foreach (int kind in new[] { RoyalIcePondSound.HitSnow, RoyalIcePondSound.HitWave, RoyalIcePondSound.HitSlide }) CourseHitSound.Hear(kind, cam.transform.position + cam.transform.forward * 4f, 1f);
                Check("host's hits: a client judges none and hears them", waves == 0 && caught == 0 && Of("IpSnowKnock").Length == 1 && Of("IpWaveHit").Length == 1 && Of("IpSlideCatch").Length == 1, waves + " + " + caught + " of its own, three from the host: " + string.Join(" ", told.Select(h => h.name)));
            }
            ObstacleClock.Authority = true;

            // ---- the tower's boards
            body = Sledder(V(3.5f, T.DeckY + .1f, 111.5f), out driver, out feet);
            watched = feet;
            told.Clear();
            Vector3 start = feet.LaunchFrom;
            for (int i = 0; i < 40; i++) { driver.SetCommand(default); Behind(); yield return null; }
            int upon = Of("IpTowerCreak").Length;
            for (int i = 0; i < 200; i++) { driver.SetCommand(new CharacterCommand { Move = frame.TransformDirection(V(-.45f, 0f, 1f).normalized) }); Behind(); yield return null; }
            int walkedOn = Of("IpTowerCreak").Length - upon;
            float walked = (feet.LaunchFrom - start).magnitude;
            Check("tower sounds: the boards creak", upon == 1 && walkedOn >= 1 && walkedOn <= 3, upon + " as it comes on, " + walkedOn + " over " + F(walked) + " m");
            Object.Destroy(body);
            for (int i = 0; i < 5; i++) yield return null;
            ObstacleClock.SceneOffset = kept;
            sound.Heard -= hear;
        }

        // A dive: the shared '털썩' alone. On the feet: the floor's own. (The movement sounds are RagdollLab's, which this assembly
        // does not know: by name.)
        static IEnumerator DiveSounds()
        {
            var type = AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType("ChessFight.RagdollLab.PawnRushSkillSfx")).First(x => x != null);
            GameObject own = null;
            if (Object.FindAnyObjectByType(type) == null) { own = new GameObject("check: the pawns' own sounds"); own.AddComponent(type); }
            var heard = new List<string>();
            Action<string, float, float> note = (name, gain, pan) => { if (gain > 0f) heard.Add(name); };
            var played = type.GetEvent("Played");
            played.AddEventHandler(null, note);
            ObstacleClock.Authority = true;
            Phase(7.2, T.SawCycle);
            foreach (var (where, at, land) in new[] { ("the entry yard", V(8f, T.BankY + .1f, 3f), "IpStoneLand"), ("the sled hill", V(0f, T.HillY + .1f, 13f), "PgWoodLand"), ("the ice way", T.P(T.RRun, 262f, .1f), "IpIceLand"), ("the ice house's roof", T.P(47f, T.VaultMid, T.VaultY + .1f), "IpSnowLand") })
            {
                var body = Sledder(at, out var driver, out var feet);
                void Behind() => cam.transform.position = feet.LaunchFrom + frame.TransformDirection(V(0f, 3.4f, -5.6f));
                for (int i = 0; i < 30; i++) { driver.SetCommand(default); Behind(); yield return null; }
                heard.Clear();
                for (int i = 0; i < 45; i++) { driver.SetCommand(new CharacterCommand { Jump = i == 0 }); Behind(); yield return null; }
                int onFeet = heard.Count(n => n.StartsWith(land)), flat = heard.Count(n => n == "CourseLandFlop");
                heard.Clear();
                for (int i = 0; i < 45; i++) { driver.SetCommand(new CharacterCommand { Move = frame.TransformDirection(Vector3.forward), Shove = i == 15, ShoveHeld = i >= 15 && i < 20 }); Behind(); yield return null; }
                int dived = heard.Count(n => n == "CourseDive"), flop = heard.Count(n => n == "CourseLandFlop"), under = heard.Count(n => n.Contains("Land") && n != "CourseLandFlop");
                Check("dive sounds: " + where, onFeet == 1 && flat == 0 && dived == 1 && flop >= 1 && under == 0, "a hop: " + onFeet + " " + land + ", " + flat + " flops; a dive: " + dived + " whoosh, " + flop + " shared flops, " + under + " of the floor's own");
                Object.Destroy(body);
                for (int i = 0; i < 5; i++) yield return null;
            }
            played.RemoveEventHandler(null, note);
            if (own != null) Object.Destroy(own);
        }
    }
}
