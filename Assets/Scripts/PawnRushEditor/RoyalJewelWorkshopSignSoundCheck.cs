using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using ChessFight.Gameplay;
using UnityEngine;
using B = ChessFight.PawnRush.RoyalJewelWorkshopBuilder;
using T = ChessFight.PawnRush.RoyalJewelWorkshopTimes;

namespace ChessFight.PawnRush.Editor
{
    // R1123 12-27: the sounds of signs 3 to 7 and the bed under them, a part of the sound check (RoyalJewelWorkshopSoundCheck.cs;
    // alone with -jwSignSounds): the floors, the carts, the arms, the falls, the stones, the frames, the room.
    public static partial class RoyalJewelWorkshopFxCheck
    {
        static IEnumerator SignSounds(RoyalJewelWorkshopSound sound)
        {
            IEnumerator w;
            var heard = new List<(string name, double clock, Vector3 at)>();
            Action<string, Vector3, float> hear = (n, at, g) => heard.Add((n, ObstacleClock.Now, frame.InverseTransformPoint(at)));
            sound.Heard += hear;
            int Of(string n) => heard.Count(h => h.name.StartsWith(n, StringComparison.Ordinal));
            string Line() => string.Join(" ", heard.GroupBy(h => h.name).Select(g => g.Key + " x" + g.Count()));
            // the furthest any of a sound's starts is from `at` of its round of `cycle`, over the `shifts` its devices have (s)
            float Off(string n, double at, double cycle, IEnumerable<float> shifts) => heard.Where(h => h.name == n).Select(h =>
                shifts.Min(s => { double d = T.Mod(h.clock + s - at, cycle); return (float)Math.Min(d, cycle - d); })).DefaultIfEmpty(99f).Max();

            // every floor by its colliders' names
            foreach (var (begins, step) in new[] { ("JW cutting loft (strip)", "JwGritStep"), ("JW cutting loft (wing)", "JwGritStep"), ("JW grinding loft (", "JwWetStep"), ("JW grindstone step (", "JwWetStep"),
                                                   ("JW grindstone (stone)", "JwWheelStep"), ("JW crown stand", "JwCarpetStep"), ("JW catching frame floor", "JwFrameStep") })
            {
                var all = placed.GetComponentsInChildren<Collider>(true).Where(c => !c.isTrigger && c.name.StartsWith(begins, StringComparison.Ordinal) && !c.name.Contains("column")).ToArray();
                int ok = all.Count(c => c.TryGetComponent(out CourseSurfaceSound s) && s.step != null && s.step.EndsWith(step)
                                        && Enumerable.Range(0, s.stepTakes).All(i => Resources.Load<AudioClip>(s.step + i) != null) && Enumerable.Range(0, s.landTakes).All(i => Resources.Load<AudioClip>(s.land + i) != null));
                Check("sounds: underfoot, " + begins, all.Length > 0 && ok == all.Length, ok + " of " + all.Length + " with " + step);
            }

            // sign 3: two rounds of the carts from beside the middle one
            Put(V(0f, .1f, 3.5f));
            Aim(V(B.StripX0 + 1f, B.SawY + 3f, T.CartZ[1] - 5f), V(B.HallX1 - 2f, B.SawY + 1f, T.CartZ[1]), 60f);
            w = Wait(1f); while (w.MoveNext()) yield return null;
            heard.Clear();
            double t0 = ObstacleClock.Now;
            float most = 0f, still = 0f;
            while (ObstacleClock.Now - t0 < T.CartT * 2f)
            {
                double u = T.Mod(ObstacleClock.Now + T.CartAt[1], T.CartT);
                if (u > T.CartLoad + .5f && u < T.CartLoad + T.CartGo - .5f) most = Mathf.Max(most, sound.Rolling(1));
                if (u > T.CartLoad * .5f && u < T.CartLoad - .1f) still = Mathf.Max(still, sound.Rolling(1));
                yield return null;
            }
            const double sawAt = T.CartLoad + T.CartGo, back = sawAt + T.CartSaw;
            float[] marks = { Off("JwCartWarn", back - RoyalJewelWorkshopFx.CartLead - .03, T.CartT, T.CartAt), Off("JwSawSpin", sawAt - .5, T.CartT, T.CartAt), Off("JwSawCut", sawAt, T.CartT, T.CartAt),
                              Off("JwSawDown", back, T.CartT, T.CartAt), Off("JwCartStop", T.CartT - .02, T.CartT, T.CartAt) };
            Check("sounds: the carts' round", new[] { "JwCartWarn", "JwSawSpin", "JwSawCut", "JwSawDown", "JwCartStop" }.All(n => Of(n) >= 4 && Of(n) <= 6 && Of(n) % 2 == 0) && Of("JwRailJoint") >= 12 && marks.Max() < .05f, Line() + "; off by " + F(marks.Max() * 1000f) + " ms at most");
            Check("sounds: the carts' wheels", most > .5f && still < .02f, "rolling " + F(most) + ", while loaded " + F(still));
            var carts = placed.GetComponentsInChildren<SawCart>();
            int pushed = carts.Sum(c => c.Pushed);
            heard.Clear();
            for (int go = 0; go < 3 && carts.Sum(c => c.Pushed) == pushed; go++)
            {
                w = Until(T.Mod(back + .1 - T.CartAt[1], T.CartT), T.CartT); while (w.MoveNext()) yield return null;
                Put(V(T.CartWEnd + 1.2f, B.SawY + .05f, T.CartZ[1]));
                w = Wait(2f); while (w.MoveNext()) yield return null;
            }
            Check("sounds: a cart's push", carts.Sum(c => c.Pushed) > pushed && Of("JwCartHit") == carts.Sum(c => c.Pushed) - pushed, (carts.Sum(c => c.Pushed) - pushed) + " pushed, " + Of("JwCartHit") + " heard");

            // sign 4: the first arm's four swings, then somebody it knocks out of the light
            var arms = placed.GetComponentsInChildren<PolishArm>().OrderBy(a => a.Index).ToArray();
            var beams = placed.GetComponentsInChildren<JewelBeam>().OrderBy(b => b.Index).ToArray();
            Put(V(0f, .1f, 3.5f));
            FollowEye(arms[0].Beam, arms[0].S);
            w = Wait(1.5f); while (w.MoveNext()) yield return null;
            heard.Clear();
            w = Wait(T.ArmT * 2f); while (w.MoveNext()) yield return null;
            var shifts = arms.Select(a => T.ArmPhase[a.Index] * T.ArmT).ToArray();
            float swing = Off("JwArmSwing", -.222, T.ArmT * .5, shifts), turn = Off("JwArmTurn", T.ArmT * .25, T.ArmT * .5, shifts);
            Check("sounds: the arms swing and turn", Of("JwArmSwing") >= 4 && Of("JwArmTurn") >= 4 && Of("JwLoftDrip") >= 6 && swing < .05f && turn < .06f, Line() + "; the swing off by " + F(swing * 1000f) + " ms, the turn " + F(turn * 1000f));
            var rides = placed.GetComponentInChildren<LightRides>();
            int knocks = rides.ArmKnocks;
            heard.Clear();
            for (int go = 0; go < 4 && rides.ArmKnocks == knocks; go++)
            {
                Put(V(0f, .1f, 3.5f));
                var arm = arms[0];
                float wait = 1f;
                while (wait < 1f + T.ArmT && Mathf.Abs(T.ArmSide(arm.Index, ObstacleClock.Now + wait + T.RideReach(0f, arm.S) + go * .08)) > .15f) wait += .02f;
                w = Wait(wait); while (w.MoveNext()) yield return null;
                Put(Mouth(arm.Beam));
                for (double t = Time.timeAsDouble; Time.timeAsDouble - t < T.RideReach(0f, arm.S) + 1f;) { FollowEye(arm.Beam, Hips); yield return null; }
            }
            Check("sounds: an arm's knock", rides.ArmKnocks > knocks && Of("JwArmHit") == rides.ArmKnocks - knocks, (rides.ArmKnocks - knocks) + " knocked, " + Of("JwArmHit") + " heard");

            // the falls
            foreach (var (name, at, clip) in new[] { ("the vats", V(21.5f, -.6f, 53f), "PawnRushGardenSfx/GardenSplash"), ("a trough", V(B.StripX0 + 1.1f, B.GrindY + .1f, B.Row1Z0 + 3f), "JwTroughSplash") })
            {
                Aim(at + V(-3f, 5f, -4f), at, 60f);
                Put(V(0f, .1f, 3.5f));
                w = Wait(.5f); while (w.MoveNext()) yield return null;
                heard.Clear();
                Put(at);
                w = Wait(1.5f); while (w.MoveNext()) yield return null;
                Check("sounds: a fall into " + name, Of(clip) == 1, Line());
            }

            // sign 5
            Put(V(0f, .1f, 3.5f));
            Vector2 s0 = T.StoneAt(1);
            Aim(V(s0.x, B.GrindY + 2.5f, s0.y - 5f), V(s0.x, B.GrindY, s0.y), 60f);
            w = Wait(1.5f); while (w.MoveNext()) yield return null;
            var grinding = sound.Grinding;
            int against = Enumerable.Range(0, T.StoneN).First(k => !T.RunsWith(k));
            Vector2 on = T.StoneAt(against);
            Aim(V(on.x, B.GrindY + 2.5f, on.y - 4f), V(on.x, B.GrindY, on.y), 60f);
            Put(V(on.x, B.GrindY + T.StoneOver + .1f, on.y));
            float scrape = 0f;
            for (int i = 0; i < 70; i++) { scrape = Mathf.Max(scrape, sound.Grinding.scrape); yield return null; }
            Put(V(0f, .1f, 3.5f));
            w = Wait(1f); while (w.MoveNext()) yield return null;
            // the row walked from end to end as one plays it: the camera 6.5 m behind and 2.5 m over, never quieter than it should be
            float stoneLeast = 9f, beltLeast = 9f;
            for (int k = 0; k < T.StoneN; k++)
            {
                Vector2 here = T.StoneAt(k), go = T.StoneAt(Mathf.Min(k + 1, T.StoneN - 1)) - T.StoneAt(Mathf.Min(k + 1, T.StoneN - 1) - 1);
                Vector2 seat = here - go.normalized * 6.5f;
                Aim(V(seat.x, B.GrindY + 2.7f, seat.y), V(here.x, B.GrindY + 1f, here.y), 60f);
                w = Wait(.7f); while (w.MoveNext()) yield return null;
                var ear = sound.GrindingAtEar;
                stoneLeast = Mathf.Min(stoneLeast, ear.stone); beltLeast = Mathf.Min(beltLeast, ear.belt);
            }
            Check("sounds: the stones heard along the row", stoneLeast > .8f && beltLeast > .7f, "at the ear never under " + F(stoneLeast) + " of a stone's own, " + F(beltLeast) + " of a belt's");
            Check("sounds: the stones", grinding.stones == 3 && grinding.belts >= 1 && grinding.belts <= 2 && scrape > .5f && sound.Grinding.scrape < .02f,
                  grinding.stones + " stones and " + grinding.belts + " belts near the row; the scrape under feet " + F(scrape) + ", off it " + F(sound.Grinding.scrape));

            // signs 6 and 7: a wrong frame, then the right one
            var prisms = placed.GetComponentInChildren<PrismFrames>();
            prisms.Clear();
            int right = prisms.RightOf(0);
            foreach (int k in new[] { (right + 1) % PrismFrames.PerPrism, right })
            {
                prisms.Mouth(k, out Vector3 centre, out _, out _);
                Put(V(0f, .1f, 3.5f));
                Aim(centre + V(-1f, 2.6f, -4f), centre + V(0f, 1.6f, 6f), 66f);
                w = Wait(1f); while (w.MoveNext()) yield return null;
                heard.Clear();
                Put(V(centre.x, B.PolishY + .1f, centre.z));
                w = Wait(4f); while (w.MoveNext()) yield return null;
                bool wrong = k != right;
                int F6(string n) => Of(n);
                Check(wrong ? "sounds: a wrong frame" : "sounds: the right frame", F6("JwFrameLatch") == (wrong ? 2 : 0) && F6("JwFrameTip") == (wrong ? 1 : 0) && F6("JwLightDie") == (wrong ? 1 : 0) && F6("JwFrameLamp") == (wrong ? 0 : 1), Line());
            }
            prisms.Clear();
            Put(V(0f, .1f, 3.5f));

            // the bed
            var room = placed.GetComponentInChildren<RoyalJewelWorkshopAmbience>();
            Check("sounds: the room's own", room != null && RoyalJewelWorkshopAmbience.Names.All(n => Resources.Load<AudioClip>("RoyalJewelWorkshopSfx/" + n) != null), room == null ? "none" : RoyalJewelWorkshopAmbience.Names.Count() + " clips");
            if (room != null)
            {
                var lines = new List<string>();
                bool fine = true;
                int spots = 0;
                foreach (var (name, eye, want) in new[] { ("yard", V(4f, 3f, 20f), new[] { 1, 0, 0, 0 }), ("pit", V(-14f, 2f, 5f), new[] { 1, 1, 0, 0 }), ("saw loft", V(27f, 7f, 48f), new[] { 1, 0, 1, 0 }),
                                                          ("stones", V(27.5f, 11.5f, 80f), new[] { 1, 0, 1, 0 }), ("prism 1", V(26.5f, 15.5f, 108f), new[] { 1, 0, 1, 0 }), ("crown", V(0f, 23f, 126f), new[] { 1, 0, 1, 1 }) })
                {
                    Aim(eye, eye + Vector3.forward, 60f);
                    w = Wait(2.6f); while (w.MoveNext()) yield return null;
                    for (int i = 0; i < 4; i++) fine &= room.Tone(i) > .05f == (want[i] == 1);
                    spots = Mathf.Max(spots, room.SpotsHeard);
                    lines.Add(name + " " + string.Join("/", Enumerable.Range(0, 4).Select(i => F(room.Tone(i)))) + " +" + room.SpotsHeard);
                }
                Check("sounds: the room by where one is", fine && spots >= 2 && spots <= 8, "hall/pit/vat/crown + spots: " + string.Join(", ", lines));
            }
            sound.Heard -= hear;
        }
    }
}
