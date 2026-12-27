using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using ChessFight.Gameplay;
using ChessFight.Network;
using UnityEngine;
using R = ChessFight.Network.JewelClawRules;
using T = ChessFight.PawnRush.RoyalJewelWorkshopTimes;
using Object = UnityEngine.Object;

namespace ChessFight.PawnRush.Editor
{
    // R1123 12-26: the workshop's sounds (RoyalJewelWorkshopSound), sign by sign, a part of the Fx check
    // (Tools/Run-RoyalJewelWorkshopFx.ps1 -Sounds; only with that switch): is every clip there, are the floors marked, does each
    // sound start when it should on both sizes of the clock. It counts and times; how they sound is for a person's ears.
    public static partial class RoyalJewelWorkshopFxCheck
    {
        static IEnumerator Sounds()
        {
            IEnumerator w;
            var sound = placed.GetComponentInChildren<RoyalJewelWorkshopSound>();
            Check("sounds: made", sound != null, sound != null ? "RoyalJewelWorkshopSound runs" : "none");
            if (sound == null) yield break;
            // heard from the check's own camera. The scene's other ear, far away, is taken off, not only switched off: the gate
            // looks for its ear with FindAnyObjectByType, which may hand it a switched-off one (then nothing is heard, 12-26).
            foreach (var ear in Object.FindObjectsByType<AudioListener>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (ear.gameObject != cam.gameObject) Object.DestroyImmediate(ear);
            var own = cam.GetComponent<AudioListener>();
            if (own == null) own = cam.gameObject.AddComponent<AudioListener>();
            own.enabled = true;
            float astray = (SectionSoundGate.EarOr(Vector3.one * 9999f) - cam.transform.position).magnitude;
            Check("sounds: heard from the check's camera", astray < .1f, F(astray) + " m off");

            var gone = RoyalJewelWorkshopSound.Names.Where(n => Resources.Load<AudioClip>("RoyalJewelWorkshopSfx/" + n) == null).ToArray();
            Check("sounds: every clip is there", gone.Length == 0, RoyalJewelWorkshopSound.Names.Count() + " clips, missing: " + string.Join(" ", gone));
            Vector2 s1 = T.SieveAt(0, 1);
            foreach (var (name, at, step) in new[] { ("the yard", V(2.5f, 0f, 2f), "JwMarbleStep"), ("a sieve's net", V(s1.x, 0f, s1.y), "JwMeshStep") })
            {
                var floor = CourseSurfaceSound.Under(frame.TransformPoint(at), 1.2f, null);
                int clips = 0;
                if (floor != null && floor.step != null)
                {
                    for (int i = 0; i < floor.stepTakes; i++) if (Resources.Load<AudioClip>(floor.step + i) != null) clips++;
                    for (int i = 0; i < floor.landTakes; i++) if (Resources.Load<AudioClip>(floor.land + i) != null) clips++;
                }
                Check("sounds: " + name + " steps and lands with its own", floor != null && floor.step != null && floor.step.EndsWith(step) && clips == 9, floor == null ? "not marked" : floor.step + ", " + clips + " of 9 clips");
            }

            if (Has("-jwLightSounds")) { var only = LightSounds(sound); while (only.MoveNext()) yield return null; yield break; }

            if (Has("-jwSignSounds")) { var only = SignSounds(sound); while (only.MoveNext()) yield return null; yield break; }

            var heard = new List<(string name, float since, float gain)>();
            Action<string, Vector3, float> hear = (n, at, g) => heard.Add((n, JewelSieveGems.SinceTurn(ObstacleClock.Now), g));
            sound.Heard += hear;
            Put(V(0f, .1f, 3.5f));
            foreach (bool online in new[] { false, true })
            {
                ObstacleClock.UseOnlineSize(online);
                string at = online ? " (online clock)" : "";
                Aim(V(s1.x + 1f, 2.4f, s1.y - 5f), V(s1.x, 0f, s1.y), 60f);
                w = Until(0, T.SieveT); while (w.MoveNext()) yield return null;
                heard.Clear();
                w = Wait(T.SieveT * 2f); while (w.MoveNext()) yield return null;
                var jerks = heard.Where(h => h.name.StartsWith("JwSieveJerk")).ToArray();
                int full = jerks.Count(j => j.gain > .9f), turns = heard.Count(h => h.name == "JwSieveTurn");
                Check("sounds: four turns in two swings" + at, turns == 4 && jerks.Length == 12 && full == 4, turns + " warnings, " + jerks.Length + " jerks, " + full + " of them in full");
                // (SinceTurn counts on from the last turn to .12 s before the next: just before a turn it reads up to half a round)
                float off = jerks.Length == 0 ? 9f : jerks.Max(j => { float s = j.since > T.SieveT * .25f ? j.since - T.SieveT * .5f : j.since; return Mathf.Abs(s + RoyalJewelWorkshopSound.LeadOf(j.name)); });
                Check("sounds: loudest as the sieves turn" + at, off < .12f, "off by " + F(off * 1000f) + " ms at most (a frame's length here is part of it)");
            }
            ObstacleClock.UseOnlineSize(false);

            heard.Clear();
            Put(V(s1.x, 1.9f, s1.y));
            w = Wait(1.6f); while (w.MoveNext()) yield return null;
            Check("sounds: a landing on a net", heard.Any(h => h.name.StartsWith("JwSieveLand")), heard.Count(h => h.name.StartsWith("JwSieveLand")) + " heard");
            for (int i = 0; i < 6; i++)
            {
                Go(i % 2 == 0 ? Vector3.forward : Vector3.back);
                w = Wait(.5f); while (w.MoveNext()) yield return null;
            }
            Check("sounds: stones kicked by a walking pawn", heard.Any(h => h.name.StartsWith("JwGemKick")), heard.Count(h => h.name.StartsWith("JwGemKick")) + " in 3 s");
            Put(V(0f, .1f, 3.5f));
            w = Wait(.6f); while (w.MoveNext()) yield return null;
            Check("sounds: the net let go", heard.Any(h => h.name == "JwSieveOff"), heard.Count(h => h.name == "JwSieveOff") + " heard");
            heard.Clear();
            Put(V(s1.x, -2.5f, s1.y));
            w = Wait(1.4f); while (w.MoveNext()) yield return null;
            Check("sounds: a fall into the dust", heard.Count(h => h.name.StartsWith("JwPitPoof")) == 1, heard.Count(h => h.name.StartsWith("JwPitPoof")) + " heard");
            sound.Heard -= hear;
            Put(V(0f, .1f, 3.5f));
            var claws = ClawSounds(sound); while (claws.MoveNext()) yield return null;
            var lights = LightSounds(sound); while (lights.MoveNext()) yield return null;
            var signs = SignSounds(sound); while (signs.MoveNext()) yield return null;
        }

        // Sign 1's claws: one that catches (its host's bytes kept), one that misses, and those bytes played to it as a client.
        static IEnumerator ClawSounds(RoyalJewelWorkshopSound sound)
        {
            var all = placed.GetComponentsInChildren<RawStoneClaw>().OrderBy(c => c.Index).ToArray();
            var claw = all[0];
            var cause = CourseSurfaceSound.Under(frame.TransformPoint(V(T.ClawX, 0f, 16f)), 1.2f, null);
            Check("claw sounds: the causeway is marble underfoot", cause != null && cause.step != null && cause.step.EndsWith("JwMarbleStep"), cause == null ? "not marked" : cause.step);
            var heard = new List<(string name, double at, float gain, double since, JewelClawPhase phase)>();
            Action<string, Vector3, float> hear = (n, at, g) =>
            {
                if (n.StartsWith("JwClaw") || n.StartsWith("JwPit")) heard.Add((n, ObstacleClock.Now, g, ObstacleClock.Now - claw.State.Since, claw.State.Phase));
            };
            sound.Heard += hear;
            Aim(V(-18.5f, 3.2f, 11f), V(-24.6f, 2.4f, 16.5f), 60f);
            foreach (string way in new[] { "catching", "missing" })
            {
                Put(V(-29.5f, .1f, 7f));
                for (int i = 0; i < 600 && all.Any(x => x.State.Phase != JewelClawPhase.Watch); i++) yield return null;
                var w = Wait(1.2f); while (w.MoveNext()) yield return null;
                heard.Clear();
                int caught = claw.Caught;
                Put(V(T.ClawX, .05f, 16.6f));
                var packets = new List<(double at, byte[] bytes)>();
                double t0 = ObstacleClock.Now, next = t0, locked = -1, met = -1, let = -1;
                float ran = 0f, wound = 0f, woundDown = 0f, idle = 1f;
                while (ObstacleClock.Now - t0 < 7.5)
                {
                    double now = ObstacleClock.Now;
                    if (now >= next)
                    {
                        var b = new byte[R.NetBytes];
                        var block = new NetBlock(b, 0, b.Length);
                        claw.WriteNet(ref block);
                        packets.Add((now, b));
                        next += .1;
                    }
                    var s = claw.State;
                    if (s.Phase == JewelClawPhase.Lock && locked < 0) { locked = s.Since; met = locked + R.Warning; if (way == "missing") Put(V(0f, .1f, 3.5f)); }
                    if (s.Phase == JewelClawPhase.Let && let < 0) let = s.Since;
                    var loops = sound.Machine(0);
                    if (s.Phase == JewelClawPhase.Track || s.Phase == JewelClawPhase.Carry) ran = Mathf.Max(ran, loops.run);
                    if (s.Phase == JewelClawPhase.Lift) wound = Mathf.Max(wound, loops.lift);
                    if (s.Phase == JewelClawPhase.Drop && now - s.Since > .15) woundDown = Mathf.Max(woundDown, loops.lift);
                    if (s.Phase == JewelClawPhase.Lock && now - s.Since > .3) idle = Mathf.Min(idle, loops.run);
                    yield return null;
                }
                int Of(string n) => heard.Count(h => h.name.StartsWith(n));
                double At(string n) => heard.Where(h => h.name == n).Select(h => h.at).DefaultIfEmpty(-99).First();
                bool got = claw.Caught > caught, wants = way == "catching";
                string line = string.Join(" ", heard.Select(h => h.name.Substring(2) + "@" + F((float)(h.at - t0))));
                Check("claw sounds: " + way, got == wants && Of("JwClawWake") >= 1 && Of("JwClawLock") == 1 && Of("JwClawDrop") == 1 && Of("JwClawShut") == 1
                      && Of("JwClawGrab") == (wants ? 1 : 0) && Of("JwClawLet") == (wants ? 1 : 0) && Of("JwPitThud") == (wants ? 1 : 0) && Of("JwPitPoof") == 0, line);
                double offLock = At("JwClawLock") - locked, offDrop = At("JwClawDrop") - locked - R.LockS, offShut = At("JwClawShut") + .009 - met;
                Check("claw sounds: in time, " + way, Math.Abs(offLock) < .06 && Math.Abs(offDrop) < .06 && Math.Abs(offShut) < .04,
                      "warning " + F((float)offLock * 1000f) + " ms after it locks, " + F((float)(met - At("JwClawLock"))) + " s before the jaws; chain " + F((float)offDrop * 1000f) + " ms, jaws " + F((float)offShut * 1000f) + " ms off");
                Check("claw sounds: its machine, " + way, ran > .25f && wound > .3f && woundDown < .2f && idle < .05f,
                      "running " + F(ran) + ", winding up " + F(wound) + ", the lift while it falls " + F(woundDown) + ", running once locked " + F(idle));
                if (!wants) continue;
                Log("      let go to the dust: " + F((float)(At("JwPitThud") - let)) + " s (the dust in the picture: .95)");

                // the same bytes, .1 s late, to a PC that does not judge
                Put(V(0f, .1f, 3.5f));
                w = Wait(1f); while (w.MoveNext()) yield return null;
                var host = heard.Where(h => !h.name.StartsWith("JwPit")).ToArray();
                heard.Clear();
                ObstacleClock.Authority = false;
                ObstacleClock.SceneOffset -= ObstacleClock.Now - t0;
                claw.OnSection(null);
                int p = 0;
                while (ObstacleClock.Now - t0 < 7.3)
                {
                    while (p < packets.Count && ObstacleClock.Now >= packets[p].at + .1)
                    {
                        var block = new NetBlock(packets[p].bytes, 0, R.NetBytes);
                        claw.ReadNet(ref block);
                        p++;
                    }
                    yield return null;
                }
                ObstacleClock.Authority = true;
                ObstacleClock.SceneOffset = 0.0;
                var once = new[] { "JwClawLock", "JwClawDrop", "JwClawShut", "JwClawGrab", "JwClawLet" };
                string client = string.Join(" ", once.Select(n => n.Substring(6) + " x" + Of(n) + " " + F((float)(At(n) - host.Where(h => h.name == n).Select(h => h.at).DefaultIfEmpty(-99).First()) * 1000f) + " ms"));
                Check("claw sounds: a client .1 s late", once.All(n => Of(n) == 1) && Math.Abs(At("JwClawShut") + .009 - met) < .06, "after the host's: " + client);
            }
            // somebody dodging to and fro under it: it has to check and come back
            Put(V(-29.5f, .1f, 7f));
            for (int i = 0; i < 600 && all.Any(x => x.State.Phase != JewelClawPhase.Watch); i++) yield return null;
            heard.Clear();
            Put(V(T.ClawX, .05f, 13.5f));
            double from = ObstacleClock.Now;
            while (ObstacleClock.Now - from < 5.0)
            {
                Go(T.Mod(ObstacleClock.Now - from, 1.4) < .7 ? Vector3.forward : Vector3.back);
                yield return null;
            }
            driver.SetCommand(default);
            int brakes = heard.Count(h => h.name == "JwClawBrake");
            Check("claw sounds: it brakes after a dodger", brakes >= 1 && brakes <= 7, brakes + " in 5 s: " + string.Join(" ", heard.Select(h => h.name.Substring(2) + "@" + F((float)(h.at - from)))));
            sound.Heard -= hear;
            Put(V(0f, .1f, 3.5f));
        }
    }
}
