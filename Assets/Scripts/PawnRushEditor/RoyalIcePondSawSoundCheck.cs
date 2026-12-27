using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using ChessFight.Gameplay;
using UnityEngine;
using T = ChessFight.PawnRush.RoyalIcePondTimes;
using Object = UnityEngine.Object;

namespace ChessFight.PawnRush.Editor
{
    // R1120 12-27: sign 2 of the pond's sounds, the ice saws and falling in (RoyalIcePondSound.Saws.cs), a part of
    // Tools/Run-RoyalIcePondEffects.ps1 -Sounds. Counts and times only; how they sound is for a person's ears.
    public static partial class RoyalIcePondEffectsCheck
    {
        static float RailNear(int i, Vector3 world, out float along)
        {
            Vector3 way = T.Dir(T.Rails[i]), off = frame.InverseTransformPoint(world) - T.RailPoint(i, 0f);
            along = Vector3.Dot(off, way);
            return Mathf.Abs(Vector3.Dot(off, Vector3.Cross(Vector3.up, way)));
        }

        static int RailOf(Vector3 world, out float along)
        {
            float a = RailNear(0, world, out float sa), b = RailNear(1, world, out float sb);
            along = a <= b ? sa : sb;
            return a <= b ? 0 : 1;
        }

        static IEnumerator SawSounds(RoyalIcePondSound sound)
        {
            var heard = new List<(string name, double at, Vector3 spot, float gain)>();
            Action<string, Vector3, float> hear = (n, at, g) => heard.Add((n, ObstacleClock.Now, at, g));
            sound.Heard += hear;
            double kept = ObstacleClock.SceneOffset;
            float cross = T.CrossS;
            Vector3 Beside(int i, float s, float side, float up) => frame.TransformPoint(T.RailPoint(i, s, up) + Vector3.Cross(Vector3.up, T.Dir(T.Rails[i])) * side);

            // ---- one whole round of both saws, heard from where the camera of a player waiting at the first crossing is
            foreach (bool online in new[] { false, true })
            {
                if (online) ObstacleClock.UseOnlineSize(true); else ObstacleClock.SceneOffset = 0.0;
                string how = online ? " (online clock)" : "";
                Phase(.3, T.SawCycle);
                for (int i = 0; i < 40; i++) yield return null;
                cam.transform.position = Beside(0, cross, 7f, 3.4f);
                Phase(.3, T.SawCycle);
                yield return null; yield return null; yield return null;
                heard.Clear();
                double from = ObstacleClock.Now;
                float restCut = 0f, restRoll = 0f, restSpin = 9f, runCut = 9f, runRoll = 9f, runSpin = 0f, overOpen = 9f, churnTop = 0f, churnShut = 0f, chipTop = 0f;
                int loops = 0, voices = 0;
                while (ObstacleClock.Now - from < T.SawCycle)
                {
                    yield return null;
                    double now = ObstacleClock.Now;
                    float u = (float)T.Mod(now, T.SawCycle), into = Mathf.Repeat(u, 6.5f);      // both stand 0 - 1.5, both run 1.5 - 6.5
                    if (into > .3f && into < 1.3f) { restCut = Mathf.Max(restCut, sound.CutLoud(0), sound.CutLoud(1)); restRoll = Mathf.Max(restRoll, sound.RollLoud(0), sound.RollLoud(1)); restSpin = Mathf.Min(restSpin, sound.SpinLoud(0), sound.SpinLoud(1)); }
                    if (into > 2f && into < 6.2f)
                    {
                        for (int i = 0; i < 2; i++)
                        {
                            float cut = sound.CutLoud(i);
                            if (into > 4.5f) runCut = Mathf.Min(runCut, cut);      // well off the end it came back from
                            overOpen = Mathf.Min(overOpen, cut);
                            runRoll = Mathf.Min(runRoll, sound.RollLoud(i));
                            runSpin = Mathf.Max(runSpin, sound.SpinLoud(i));
                        }
                    }
                    churnTop = Mathf.Max(churnTop, sound.ChurnLoud);
                    chipTop = Mathf.Max(chipTop, sound.ChipLoud);
                    if (sound.ChurnLoud > .5f)
                    {
                        int r = RailOf(sound.ChurnAt, out float s);
                        float open = 0f;
                        for (float d = -1.5f; d <= 1.5f; d += .5f) open = Mathf.Max(open, T.StripOpen(now, r, Mathf.Clamp(s + d, .1f, T.RailLen - .1f)));
                        churnShut = Mathf.Max(churnShut, 1f - open);
                    }
                    loops = Mathf.Max(loops, LoopsHeard(sound));
                    voices = Mathf.Max(voices, heard.Count(h => now - h.at < .5));
                }
                var warns = heard.Where(h => h.name == "IpSawWarn").ToArray();
                bool early = warns.Length > 0;
                string leads = "";
                foreach (var w in warns)
                {
                    int r = RailOf(w.spot, out _);
                    float lead = 9f;
                    for (float d = 0f; d < 2f && lead > 8f; d += .01f) if (T.SawCutting(w.at + d, r) > 0f) lead = d;
                    early &= T.SawCutting(w.at, r) <= 0f && Mathf.Abs(lead - .5f) < .03f;
                    leads += " " + F(lead);
                }
                Check("saw sounds: the warning before each start" + how, early && warns.Length == 4, warns.Length + " heard (two carts, both ends), s before the cart sets off:" + leads);
                var splits = heard.Where(h => h.name.StartsWith("IpStripSplit")).ToArray();
                var cracks = heard.Where(h => h.name.StartsWith("IpStripCrack")).ToArray();
                var shuts = heard.Where(h => h.name.StartsWith("IpStripShut")).ToArray();
                float leastLead = 9f, mostLead = 0f; int alone = 0, openAlready = 0, notShut = 0;
                foreach (var s in splits)
                {
                    var c = cracks.Where(k => (k.spot - s.spot).sqrMagnitude < .01f && k.at < s.at && s.at - k.at < .6).ToArray();
                    if (c.Length == 0) { if (s.at - from > .4) alone++; continue; }
                    float lead = (float)(s.at - c.Last().at);
                    leastLead = Mathf.Min(leastLead, lead); mostLead = Mathf.Max(mostLead, lead);
                }
                foreach (var c in cracks) if (ObstacleClock.Now - c.at > .4 && !splits.Any(s => (s.spot - c.spot).sqrMagnitude < .01f && s.at > c.at && s.at - c.at < .4)) openAlready++;
                foreach (var c in shuts) { int r = RailOf(c.spot, out float s); if (T.StripOpen(c.at, r, s) > .07f || T.StripOpen(c.at + .2, r, s) > 0f) notShut++; }
                // what a round holds by the clock alone, on the first rail within the earshot along it
                int want = 0;
                for (int k = 0; k < T.StripSegments; k++)
                {
                    float s = (k + .5f) * T.RailLen / T.StripSegments;
                    if (Mathf.Abs(s - cross) > 6f) continue;
                    for (int f = 0; f < T.SawCycle * 60; f++) if (T.StripOpen(from + f / 60.0, 0, s) <= 0f && T.StripOpen(from + (f + 1) / 60.0, 0, s) > 0f) want++;
                }
                int first = splits.Count(s => RailOf(s.spot, out _) == 0);
                Check("saw sounds: the ice cracks before it opens" + how, splits.Length > 0 && alone == 0 && leastLead > .25f && mostLead < .36f, cracks.Length + " cracks, " + splits.Length + " splits, " + F(leastLead) + " - " + F(mostLead) + " s between, " + alone + " splits with no crack");
                Check("saw sounds: every metre splits once" + how, first == want, first + " heard along the first rail, " + want + " by the clock");
                Check("saw sounds: open water does not crack again" + how, openAlready == 0, openAlready + " of " + cracks.Length + " cracks with no split after it");
                Check("saw sounds: the halves knock shut" + how, shuts.Length > 0 && notShut == 0, shuts.Length + " heard, " + notShut + " while still open");
                int stops = heard.Count(h => h.name == "IpSawStop"), joints = heard.Count(h => h.name.Contains("JwRailJoint"));
                Check("saw sounds: stops and rail joints" + how, stops == 4 && joints > 5 && joints <= 20, stops + " stops (two carts, both ends), " + joints + " joints within earshot");
                Check("saw sounds: standing, only the blade" + how, restCut < .02f && restRoll < .02f && restSpin > .9f, "cut " + F(restCut) + ", wheels " + F(restRoll) + ", blade " + F(restSpin));
                Check("saw sounds: under way" + how, runCut > .9f && runRoll > .9f && runSpin < .65f && overOpen > .4f && overOpen < .75f, "cut " + F(runCut) + " (over its own open water " + F(overOpen) + "), wheels " + F(runRoll) + ", blade " + F(runSpin));
                Check("saw sounds: the open water and the chips" + how, churnTop > .9f && churnShut < .6f && chipTop > .9f, "water up to " + F(churnTop) + " (furthest shut under it " + F(churnShut) + "), chips up to " + F(chipTop));
                Check("saw sounds: not too many at once" + how, loops <= 16 && voices <= 14, loops + " loops at most, " + voices + " one-offs begun within half a second at most");
            }

            // ---- a clock that jumps plays nothing it skipped
            Phase(3.0, T.SawCycle);
            yield return null; yield return null;
            heard.Clear();
            Phase(9.9, T.SawCycle);
            yield return null;
            Check("saw sounds: a clock's jump is silent", heard.Count == 0, heard.Count + " heard: " + string.Join(" ", heard.Select(h => h.name)));

            // ---- in the corridor before the pond: nothing
            cam.transform.position = frame.TransformPoint(V(0f, 6f, -8f));
            for (int i = 0; i < 90; i++) yield return null;
            float leak = sound.GetComponentsInChildren<AudioSource>().Where(a => a.name.StartsWith("Ice pond loop")).Max(a => a.isPlaying ? a.volume : 0f);
            Check("saw sounds: silent in the corridor", leak < .001f, "loudest loop " + F(leak));

            // ---- a pawn standing in the cart's way, on the host; and the shove as a client gets it
            cam.transform.position = Beside(0, cross, 7f, 3.4f);
            Phase(.2, T.SawCycle);
            var stood = Sledder(T.RailPoint(0, 6f, .3f), out var stoodDriver, out var stoodFeet);
            for (int i = 0; i < 20; i++) yield return null;
            heard.Clear();
            int had = sound.Shoves;
            double met = -1.0, first2 = -1.0;
            for (int i = 0; i < 330; i++)
            {
                stoodDriver.SetCommand(default);
                yield return null;
                float face = T.SawAt(ObstacleClock.Now, 0) + .6f;
                RailNear(0, stoodFeet.LaunchFrom, out float s);
                if (met < 0.0 && s - face < .55f) met = ObstacleClock.Now;
                if (first2 < 0.0 && sound.Shoves > had) first2 = ObstacleClock.Now;
            }
            int thumps = heard.Count(h => h.name == "IpSawShove");
            Check("saw sounds: the cart shoves a pawn", sound.Shoves - had == 1 && thumps == 1 && Math.Abs(first2 - met) < .25, (sound.Shoves - had) + " judged, " + thumps + " heard, " + F(first2 - met) + " s after the cart's front came within .55 m of its middle");
            Object.Destroy(stood);
            for (int i = 0; i < 10; i++) yield return null;
            heard.Clear();
            ObstacleClock.Authority = false;
            Phase(.2, T.SawCycle);
            stood = Sledder(T.RailPoint(0, 6f, .3f), out stoodDriver, out stoodFeet);
            had = sound.Shoves;
            for (int i = 0; i < 240; i++) yield return null;
            int own = heard.Count(h => h.name == "IpSawShove");
            CourseHitSound.Hear(RoyalIcePondSound.HitSaw, Beside(0, cross, 0f, .7f), 1f);
            Check("saw sounds: a client hears the host's shove only", sound.Shoves == had && own == 0 && heard.Count(h => h.name == "IpSawShove") == 1, own + " of its own, " + (heard.Count(h => h.name == "IpSawShove") - own) + " from the host");
            ObstacleClock.Authority = true;
            Object.Destroy(stood);
            for (int i = 0; i < 10; i++) yield return null;

            // ---- walking over the strip while it lies shut: a hair crack or two; standing on it, none
            int[] ticks = new int[3]; int still = 0, stoodStill = 0;
            for (int n = 0; n <= ticks.Length; n++)
            {
                bool stands = n == ticks.Length;     // the last one is put on it and stays
                Phase(7.2, T.SawCycle);              // the first saw at its far end: this metre stays shut, no cart comes, for 4 s
                Vector3 side = Vector3.Cross(Vector3.up, T.Dir(T.Rails[0]));
                var walker = Sledder(T.RailPoint(0, cross, .2f) - side * (stands ? 0f : 3.2f), out var walkDriver, out var walkFeet);
                for (int i = 0; i < 8; i++) yield return null;
                heard.Clear();
                Vector3 walked = walkFeet.LaunchFrom;
                for (int i = 0; i < 130; i++)
                {
                    walkDriver.SetCommand(stands ? default : new CharacterCommand { Move = frame.TransformDirection(side) });
                    cam.transform.position = walkFeet.LaunchFrom + frame.TransformDirection(V(0f, 3.4f, 0f) - side * 5.6f);
                    yield return null;
                    if (stands && RailNear(0, walkFeet.LaunchFrom, out _) < 1f && (walkFeet.LaunchFrom - walked).magnitude * 60f < .8f) stoodStill++;
                    walked = walkFeet.LaunchFrom;
                }
                int told = heard.Count(h => h.name.StartsWith("IpStripTick"));
                if (stands) still = told; else ticks[n] = told;
                Object.Destroy(walker);
                for (int i = 0; i < 5; i++) yield return null;
            }
            Check("saw sounds: a hair crack underfoot", ticks.All(t => t >= 1 && t <= 3) && still == 0 && stoodStill > 60, "crossings: " + string.Join(", ", ticks) + "; standing on it " + still + " (" + stoodStill + " frames)");

            // ---- falling into the pond: a player's own pawn, then one as a client has it
            var pool = placed.GetComponentsInChildren<GardenSplashPool>(true).First(p => p.name.StartsWith("IP splash"));
            foreach (bool puppet in new[] { false, true })
            {
                var at = V(16f, puppet ? 2f : 2.6f, 40f);
                cam.transform.position = frame.TransformPoint(at + V(0f, 3f, -6f));
                var body = Sledder(at, out _, out var feet);
                RoyalIcePondPuppet doll = null;
                if (puppet) { for (int i = 0; i < 6; i++) yield return null; doll = new RoyalIcePondPuppet(body, feet); }
                heard.Clear();
                int splashes = pool.Splashes; double wet = -1.0;
                Vector3 p = frame.InverseTransformPoint(feet.LaunchFrom);
                for (int i = 0; i < 130; i++)
                {
                    if (doll != null)
                    {
                        p.y = Mathf.Max(T.WaterY - 1.2f, p.y - 6f / 60f);
                        doll.Put(frame.TransformPoint(p));
                    }
                    yield return null;
                    if (wet < 0.0 && pool.Splashes > splashes) wet = ObstacleClock.Now;
                }
                var clinks = heard.Where(h => h.name.StartsWith("IpIceClink")).ToArray();
                var floats = heard.Where(h => h.name.StartsWith("IpWaterFloat")).ToArray();
                Check("pond sounds: falling in" + (puppet ? " (a client's puppet)" : ""), pool.Splashes - splashes == 1 && clinks.Length == 1 && floats.Length == 1 && Math.Abs(clinks[0].at - wet) < .05 && Math.Abs(floats[0].at - wet - .3) < .06,
                      (pool.Splashes - splashes) + " splash, " + clinks.Length + " ice" + (clinks.Length > 0 ? " " + F(clinks[0].at - wet) + " s after it" : "") + ", " + floats.Length + " splashing about" + (floats.Length > 0 ? " " + F(floats[0].at - wet) + " s after it" : ""));
                Object.Destroy(body);
                for (int i = 0; i < 10; i++) yield return null;
            }
            ObstacleClock.SceneOffset = kept;
            sound.Heard -= hear;
        }

        // A pawn as a client draws it: a network puppet, posed whole, its bodies kinematic.
        sealed class RoyalIcePondPuppet
        {
            readonly MonoBehaviour pawn;
            readonly object pose;
            readonly System.Reflection.FieldInfo hips;
            readonly Vector3 lift;

            public RoyalIcePondPuppet(GameObject body, ILaunchable feet)
            {
                pawn = body.GetComponentsInChildren<MonoBehaviour>().First(m => m.GetType().Name == "RagdollPawn");
                var poseType = pawn.GetType().Assembly.GetType("ChessFight.RagdollLab.RagdollPose");
                pose = Activator.CreateInstance(poseType);
                pawn.GetType().GetMethod("CaptureNetworkPose", Anything).Invoke(pawn, new[] { pose });
                pawn.GetType().GetMethod("SetNetworkPuppet", Anything).Invoke(pawn, new object[] { true });
                hips = poseType.GetField("hips", Anything);
                lift = (Vector3)hips.GetValue(pose) - feet.LaunchFrom;
            }

            public void Put(Vector3 feetAt)
            {
                hips.SetValue(pose, feetAt + lift);
                pawn.GetType().GetMethod("ApplyNetworkPose", Anything).Invoke(pawn, new[] { pose });
            }
        }
    }
}
