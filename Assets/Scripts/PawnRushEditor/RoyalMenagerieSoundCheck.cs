using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using ChessFight.Gameplay;
using UnityEngine;
using T = ChessFight.PawnRush.RoyalMenagerieTimes;
using Object = UnityEngine.Object;

namespace ChessFight.PawnRush.Editor
{
    // R1121 12-28: the menagerie's sounds (RoyalMenagerieSound), a part of the effects check (Tools/Run-RoyalMenagerieFx.ps1
    // -Sounds; only with that switch): is every clip there, are the floors marked, is each sound heard and when. The ear goes
    // from sign to sign with real pawns who are caught, thrown and dropped. It counts and times; how they sound is for a
    // person's ears.
    public static partial class RoyalMenagerieFxCheck
    {
        static readonly List<(string name, float at, Vector3 spot, float gain)> heard = new List<(string, float, Vector3, float)>();

        static string Kind(string name) => name.TrimEnd('0', '1', '2', '3', '4', '5', '6', '7', '8', '9');

        static IEnumerator Sounds()
        {
            var sound = placed.GetComponentInChildren<RoyalMenagerieSound>();
            Check("sounds: made", sound != null, sound != null ? "RoyalMenagerieSound runs" : "none");
            if (sound == null) yield break;
            foreach (var ear in Object.FindObjectsByType<AudioListener>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (ear.gameObject != cam.gameObject) Object.DestroyImmediate(ear);
            if (cam.GetComponent<AudioListener>() == null) cam.gameObject.AddComponent<AudioListener>();
            var gone = RoyalMenagerieSound.Names.Where(n => Resources.Load<AudioClip>(n.IndexOf('/') < 0 ? "RoyalMenagerieSfx/" + n : n) == null).ToArray();
            Check("sounds: every clip is there", gone.Length == 0, RoyalMenagerieSound.Names.Count() + " clips, missing: " + string.Join(" ", gone));
            Floors();

            var section = placed.GetComponentInChildren<PawnRushSection>();
            string at = ""; bool right = true;
            foreach (var (where, p, want) in new[] { ("over the board", new Vector3(0f, 6f, T.CZ), 1f), ("on the tigers' lane", T.P(234f, T.LaneR, 4f), 1f), ("at the observatory", T.Observatory + Vector3.up * 3f, 1f), ("in the way in", new Vector3(0f, 3f, -7f), 0f), ("in the way out", T.Exit + new Vector3(0f, 3f, 16f), 0f) })
            {
                cam.transform.position = frame.TransformPoint(p);
                float g = SectionSoundGate.Presence(section);
                right &= Mathf.Abs(g - want) < .01f;
                at += where + " " + F(g) + "  ";
            }
            Check("sounds: the pit hears itself, the corridors do not", right, at);

            heard.Clear();
            Action<string, Vector3, float> hear = (n, p, g) => heard.Add((n, Time.time, p, g));
            sound.Heard += hear;
            var loudest = new Dictionary<string, float>();
            var pawns = new List<Pawn>();
            Pawn Put(Vector3 p, Vector3 faces) { var one = Place(p, faces); pawns.Add(one); return one; }
            void Listen() { foreach (var n in Loops) loudest[n] = Mathf.Max(loudest.TryGetValue(n, out var was) ? was : 0f, sound.Loud(n)); }
            IEnumerator Stay(float seconds, Vector3 eye, Vector3 target, Action each = null)
            {
                Aim(eye, target, 60f);
                double until = Time.timeAsDouble + seconds;
                while (Time.timeAsDouble < until) { each?.Invoke(); Listen(); yield return null; }
            }
            void Clear() { foreach (var p in pawns) if (p.go != null) Object.Destroy(p.go); pawns.Clear(); }

            // ---- sign 1: somebody stands on the middle lines, somebody by a rail post
            Put(T.P(T.LineB[2], T.LaneR), T.P(T.LineB[2], 40f) - T.P(T.LineB[2], 30f));
            Put(T.LineSpot(3, 1.6f, 2.2f), Vector3.forward);
            Put(T.P(T.LineB[4], T.LaneR + 1f), Vector3.forward);
            foreach (float b in new[] { 228f, 248f }) { var s = Stay(9f, T.P(b, T.LaneR - 1.5f, 2.6f), T.P(b, 45f, 2f)); while (s.MoveNext()) yield return null; }
            Tell("tigers");
            Growls();
            Clear();

            // ---- sign 2: three stand still on the board: noticed, followed, picked up
            Put(new Vector3(-8.4f, 0f, T.CZ - .8f), Vector3.right);
            Put(new Vector3(4.2f, 0f, T.CZ), Vector3.right);
            var strolls = Put(new Vector3(-2f, 0f, T.CZ + 9f), Vector3.right);
            var hunters = placed.GetComponentsInChildren<HuntingElephant>(true);
            int escaped = 0;
            {
                float t0 = Time.time;
                var s = Stay(22f, new Vector3(-3f, 3f, T.CZ - 3f), new Vector3(-3f, 1f, T.CZ + 6f), () =>
                {
                    if (strolls.go != null) strolls.driver.SetCommand(new CharacterCommand { Move = frame.TransformDirection(T.Ahead((Time.time - t0) * 40f)) });
                    // the later ones get away as the trunk goes for them
                    if (Time.time - t0 < 9f || escaped > 1) return;
                    foreach (var e in hunters)
                        if (e.Doing == HuntingElephant.Does.Lock && Vanish(pawns, frame.InverseTransformPoint(e.transform.parent.TransformPoint(e.RingAt)), 3f)) { escaped++; Put(new Vector3(-8.4f + escaped * 6f, 0f, T.CZ - 5f), Vector3.right); }
                });
                while (s.MoveNext()) yield return null;
            }
            Tell("elephants");
            Clear();
            Vector3 rack = new Vector3(33.7f, T.L1, 58.62f);
            var onSaddle = Put(rack, Vector3.right);
            var byNet = Put(new Vector3(30.9f, .2f, 58.62f), Vector3.right);
            int turn = 0;
            {
                var s = Stay(10f, new Vector3(31f, T.L1 + 3f, 60f), new Vector3(34f, T.L1, 52f), () =>
                {
                    turn++;
                    onSaddle.driver.SetCommand(new CharacterCommand { Move = frame.TransformDirection(turn / 25 % 2 == 0 ? Vector3.forward : Vector3.back) * .7f });
                    byNet.driver.SetCommand(new CharacterCommand { Move = frame.TransformDirection(Vector3.right) });
                });
                while (s.MoveNext()) yield return null;
            }
            Tell("the wall elephant, its net");
            Clear();

            // ---- sign 3: one dropped into an open pouch, one against it, one into the ha-ha
            var roo = placed.GetComponentsInChildren<PouchKangaroo>(true).First(k => k.Index == 0);
            var rooHome = roo.transform.parent;
            while (T.RooPhase(0, roo.Clock) < .2f || T.RooPhase(0, roo.Clock) > .4f) { Aim(T.P(64f, 43f, T.L1 + 3f), T.P(56f, 40f, T.L1), 60f); Listen(); yield return null; }
            roo.PouchAt(roo.Clock, out var pouch, out _);
            Put(frame.InverseTransformPoint(rooHome.TransformPoint(pouch)) + Vector3.up * .3f, Vector3.forward);
            bool second = false;
            {
                var s = Stay(8f, T.P(64f, 43f, T.L1 + 3f), T.P(56f, 40f, T.L1), () =>
                {
                    float u = T.RooPhase(0, roo.Clock);
                    if (u > 3.6f && u < 5.4f) Aim(T.P(50f, 41f, T.L2 + 2.5f), T.RooLand(0), 60f);     // over there with it
                    if (second || u < 1.2f || u > 1.5f) return;
                    second = true;
                    roo.PouchAt(roo.Clock, out var where, out _);
                    Put(frame.InverseTransformPoint(rooHome.TransformPoint(where)) + Vector3.up * .9f, Vector3.forward);
                    Put(T.P(57f, 46f, 7f), Vector3.forward);
                });
                while (s.MoveNext()) yield return null;
            }
            Log("      the kangaroo carried " + roo.Carried + ", bounced " + roo.Bounced);
            Tell("kangaroos");
            Stamps(roo);
            Clear();

            // ---- sign 4: one on a lowered neck stays on it, one falls into the straw
            var gir = placed.GetComponentsInChildren<GiraffeMotion>(true).First(m => m.Index == 0);
            bool sat = false;
            Put(T.P(34.5f, 41f, 8f), Vector3.forward);
            {
                var s = Stay(12f, T.P(36f, 44f, T.L2 + 3f), T.P(34f, 40f, T.L2 + 2f), () =>
                {
                    if (sat || gir.Phase < 3f || gir.Phase > 3.4f) return;
                    sat = true;
                    Put(T.GirTopAt(0, T.GirWalkEnd * .6f), Vector3.forward);
                });
                while (s.MoveNext()) yield return null;
            }
            Tell("giraffes");
            Clear();

            // ---- sign 5: some stand before the crabs, some on the bridge, one falls into the pond
            for (int k = 0; k < 3; k++) Put(T.P(25.2f, 35.5f + k * 4.2f, T.L2), T.P(20f, 40f) - T.P(26f, 40f));
            { var s = Stay(13f, T.P(26f, 42f, T.L2 + 2.6f), T.P(22f, 42f, T.L2)); while (s.MoveNext()) yield return null; }
            Tell("crabs");
            Clear();
            Put(T.BridgeAt(T.BridgeLen * .3f, .7f), Vector3.forward);
            Put(T.BridgeAt(T.BridgeLen * .65f, -.7f), Vector3.forward);
            Put(T.P(8f, 39.5f, T.L2 + 1f), Vector3.forward);
            var crocodiles = placed.GetComponentsInChildren<BridgeCrocodile>(true);
            bool away = false, wetSaid = false;
            var walker = Put(T.BridgeAt(1f), T.BridgeHeading(1f));
            {
                var s = Stay(16f, T.BridgeAt(T.BridgeLen * .5f) + Vector3.up * 2.6f, T.BridgeAt(T.BridgeLen * .8f), () =>
                {
                    float x = T.BridgeLocal(walker.Feet).x;
                    walker.driver.SetCommand(new CharacterCommand { Move = x < T.BridgeLen ? Flat(frame.TransformDirection(T.BridgeHeading(Mathf.Clamp(x, 0f, T.BridgeLen)))).normalized : Vector3.zero });
                    foreach (var c in crocodiles)
                    {
                        if (c.Doing == BridgeCrocodile.Does.Bite && !wetSaid)
                        {
                            wetSaid = true;
                            var mark = CourseSurfaceSound.Under(c.transform.parent.TransformPoint(c.RingNow(c.Clock)) + Vector3.up * .2f, 1.4f, null);
                            Check("sounds: the planks are wet where a crocodile came up", mark != null && mark.step == "RoyalMenagerieSfx/RmWetPlankStep", mark != null ? mark.step + " " + mark.land : "none");
                        }
                        if (!away && wetSaid && c.Doing == BridgeCrocodile.Does.Lock) away = Vanish(pawns, frame.InverseTransformPoint(c.transform.parent.TransformPoint(c.RingNow(c.Clock))), 3f, walker);
                    }
                });
                while (s.MoveNext()) yield return null;
            }
            Tell("crocodiles, the bridge");
            Clear();

            // ---- sign 6: one in the nearer square of each, then their plays
            var bodies = placed.GetComponentsInChildren<OrangutanBody>(true).OrderBy(o => o.Orang).ToArray();
            var board = placed.GetComponentInChildren<OrangutanHands>(true);
            string alike = ""; bool same = true; int rights = 0, wrongs = 0;
            // two that are not neighbours at a time, one of them on its right square and one on its wrong one; then some who
            // leave before the hand is there, and rounds more until every play has been heard
            for (int round = 0; round < 8; round++)
            {
                int first = round % 2;
                bool leaves = round == 2 || round == 3;
                foreach (int o in new[] { first, first + 2 })
                {
                    bool rightOne = (o < 2) == (first == 0);
                    int square = rightOne ? board.RightOf(o) : 1 - board.RightOf(o);
                    Put(T.PalmHome(o, square), Vector3.forward);
                }
                float b = first == 0 ? -12f : -17f;
                var s = Stay(10f, T.P(b, 44f, T.L2 + 6f), T.P(b, 48f, T.L2 + 2f), () =>
                {
                    if (!leaves) return;
                    foreach (int o in new[] { first, first + 2 })
                    {
                        var leg = bodies[o][0];
                        if (leg.Does == OrangutanBody.Does.Come && bodies[o].Clock - leg.Since > .3) for (int h = 0; h < 2; h++) Vanish(pawns, T.PalmHome(o, h), 1.5f);
                    }
                });
                while (s.MoveNext()) yield return null;
                Tell("the hands, " + (round + 1));
                if (round < 2) foreach (int o in new[] { first, first + 2 }) same &= Hands(o, (o < 2) == (first == 0), ref alike, ref rights, ref wrongs);
                Clear();
                if (round >= 3 && new[] { "RmOrangNose", "RmOrangBum", "RmOrangLaugh", "RmPalmEmpty" }.All(all_.Contains)) break;
            }
            Check("sounds: a right hand and a wrong one sound alike until 1.25 s", same && rights > 0 && wrongs > 0, rights + " right, " + wrongs + " wrong" + alike);
            { var s = Stay(3f, T.Observatory + new Vector3(3f, 3f, -3f), T.Observatory); while (s.MoveNext()) yield return null; }
            { var s = Stay(2f, new Vector3(4f, 2f, 84f), new Vector3(4f, 6f, 90f)); while (s.MoveNext()) yield return null; }
            Tell("the observatory, the falls");
            sound.Heard -= hear;

            // ---- all in all
            var kinds = RoyalMenagerieSound.Names.Where(n => !Loops.Contains(n) && n != "RmClimbRope" && !n.StartsWith("RmGrassLand") && !n.StartsWith("RmHideLand") && !n.StartsWith("RmWetPlankLand")).Select(Kind).Distinct().ToArray();
            var never = kinds.Where(k => !all_.Contains(k)).ToArray();
            Check("sounds: every kind was heard", never.Length == 0, all_.Count + " of " + kinds.Length + " kinds; not once: " + (never.Length == 0 ? "none" : string.Join(" ", never)));
            Check("sounds: every loop was heard", Loops.All(n => loudest[n] > .02f), string.Join("  ", Loops.Select(n => n + " " + F(loudest[n]))));
            var watch = System.Diagnostics.Stopwatch.StartNew();
            var update = typeof(RoyalMenagerieSound).GetMethod("Update", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            for (int i = 0; i < 200; i++) update.Invoke(sound, null);
            Check("sounds: what a frame of them costs", watch.Elapsed.TotalMilliseconds / 200.0 < 1.0, F(watch.Elapsed.TotalMilliseconds / 200.0) + " ms");
        }

        static readonly string[] Loops = { "RmMeatDrag", "RmWinchTurn", "RmCrocSwim", "RmFallsFar", "RmFallsNear", "RmFallsLip", "RmPondLap", "RmReeds", "RmHillWind", "RmCageHum", "RmZooTone", "RmHighWind" };
        static readonly HashSet<string> all_ = new HashSet<string>();
        static readonly List<(string name, float at, Vector3 spot, float gain)> part = new List<(string, float, Vector3, float)>();

        static void Tell(string where)
        {
            part.Clear();
            part.AddRange(heard);
            heard.Clear();
            foreach (var h in part) all_.Add(Kind(h.name));
            Log("      " + where + ": " + string.Join("  ", part.GroupBy(h => Kind(h.name)).OrderBy(g => g.Key).Select(g => g.Key.Replace("Rm", "") + " " + g.Count())));
            int most = 0;
            for (int i = 0; i < part.Count; i++) most = Mathf.Max(most, part.Count(h => h.at <= part[i].at && h.at > part[i].at - 1f));
            Log("      " + part.Count + " one-offs, " + most + " in the busiest second");
        }

        // The growl begins a second before the spring.
        static void Growls()
        {
            var leads = new List<float>();
            foreach (var spring in part.Where(h => Kind(h.name) == "RmTigerSpring"))
            {
                var growl = part.Where(h => Kind(h.name) == "RmTigerGrowl" && h.at < spring.at && spring.at - h.at < 2f && (h.spot - spring.spot).magnitude < 3f).ToArray();
                if (growl.Length > 0) leads.Add(spring.at - growl.Last().at);
            }
            Check("sounds: a tiger growls a second before it springs", leads.Count >= 6 && leads.All(l => l > 1f && l < 1.3f), leads.Count + " springs, " + (leads.Count > 0 ? F(leads.Min()) + " to " + F(leads.Max()) : "-") + " s before");
        }

        static void Stamps(PouchKangaroo roo)
        {
            var leaps = part.Where(h => Kind(h.name) == "RmRooLeap").ToArray();
            var lands = part.Where(h => Kind(h.name) == "RmRooLand").ToArray();
            int stamps = part.Count(h => Kind(h.name) == "RmRooStamp");
            Check("sounds: the kangaroos stamp, leap and land", stamps >= 6 && leaps.Length >= 6 && Mathf.Abs(leaps.Length - lands.Length) <= 3, stamps + " stamps, " + leaps.Length + " leaps, " + lands.Length + " landings");
        }

        // One is gone at once: whoever is nearest `at` (in the frame), no further than `within`.
        static bool Vanish(List<Pawn> pawns, Vector3 at, float within, Pawn but = null)
        {
            var one = pawns.Where(p => p != but && p.go != null && Flat(p.Feet - at).magnitude < within).OrderBy(p => Flat(p.Feet - at).magnitude).FirstOrDefault();
            if (one == null) return false;
            Object.Destroy(one.go);
            pawns.Remove(one);
            return true;
        }

        // Until 1.25 s the same sounds at the same times whichever hand it is.
        static bool Hands(int o, bool right, ref string told, ref int rights, ref int wrongs)
        {
            bool Mine(Vector3 spot) { float d = (Flat(spot - frame.TransformPoint(T.PalmHome(o, 0)))).magnitude, e = (Flat(spot - frame.TransformPoint(T.PalmHome(o, 1)))).magnitude; return Mathf.Min(d, e) < 3.6f; }
            var mine = part.Where(h => (h.name.Contains("Palm") || Kind(h.name) == "RmOrangPeer") && Mine(h.spot)).ToArray();
            int from = Array.FindIndex(mine, h => h.name == "RmPalmLift");
            if (from < 0) { told += "\n        " + o + " never lifted"; return false; }
            float t0 = mine[from].at - .4f;
            string early = string.Join(" ", mine.Where(h => h.at > t0 && h.at < t0 + 1.25f).Select(h => Kind(h.name).Replace("Rm", "") + " " + F(Mathf.Round((h.at - t0) * 20f) / 20f)));
            string late = string.Join(" ", mine.Where(h => h.at >= t0 + 1.25f && h.at < t0 + 3.6f).Select(h => Kind(h.name).Replace("Rm", "") + " " + F(h.at - t0)));
            if (right) rights++; else wrongs++;
            // it chuckles once it has let go in the wrong place, never before and never after a right one
            var chuckles = part.Where(h => Kind(h.name) == "RmOrangSnicker" && h.at > t0 && h.at < t0 + 5f && Mine(h.spot)).Select(h => h.at - t0).ToArray();
            late += " chuckles " + string.Join(" ", chuckles.Select(c => F(c)));
            bool chuckled = right ? chuckles.Length == 0 : chuckles.Length == 1 && chuckles[0] > 3.4f && chuckles[0] < 4.1f;
            told += "\n        " + o + (right ? " right: " : " wrong: ") + early + " | " + late;
            return chuckled && early == "PalmUnder 0.05 PalmLift 0.4 OrangPeer 1" && late.StartsWith(right ? "PalmUp" : "PalmDown");
        }

        static void Floors()
        {
            string F1(CourseSurfaceSound s) => s == null ? "plain" : (string.IsNullOrEmpty(s.step) ? (s.GetComponent<WoodFloor>() != null ? "wood" : s.GetComponent<SaddleFloor>() != null ? "saddle" : "plain") : s.step.Substring(s.step.LastIndexOf('/') + 1)) + "+" + (string.IsNullOrEmpty(s.land) ? "plain" : s.land.Substring(s.land.LastIndexOf('/') + 1));
            Vector3 Square(int x, int z) => new Vector3(T.BoardX0 + (x + .5f) * T.Sq + 1.4f, 0f, T.BoardZ0 + (z + .5f) * T.Sq + 1.4f);
            var gir0 = T.GirTopAt(0, T.GirWalkEnd * .5f);
            foreach (var (name, p, want) in new (string, Vector3, string)[]
            {
                ("the forecourt's carpet", new Vector3(1f, 0f, 4f), "JwCarpetStep+JwCarpetLand"),
                ("the lane's carpet", T.P(230f, T.LaneR), "JwCarpetStep+JwCarpetLand"),
                ("the lane's slabs", T.P(230f, T.LaneR + 2f), "plain+plain"),
                ("a dark square", Square(4, 6), "WoodWalk+PgWoodLand"),
                ("a light square", Square(5, 6), "JwMarbleStep+JwMarbleLand"),
                ("the tigers' hill", T.P(240f, 44f, T.Ground(44f, 240f)), "RmGrassStep+RmGrassLand"),
                ("the wall elephant's saddle", new Vector3(33.7f, T.L1, 58f), "saddle+JwCarpetLand"),
                ("the ha-ha", T.P(57f, 45f), "SandWalk+SandLand"),
                ("a giraffe's neck", gir0, "RmHideStep+RmHideLand"),
                ("the giraffes' pen", T.P(29f, 50f, T.PenFloor), "StrawWalk+StrawLand"),
                ("the beach", T.P(26.5f, 50f, T.L2), "SandWalk+SandLand"),
                ("the bridge", T.BridgeAt(T.BridgeLen * .5f), "wood+PgWoodLand"),
                ("the observatory", T.Observatory + new Vector3(3.5f, 0f, 0f), "JwMarbleStep+JwMarbleLand"),
                ("the way out", T.Exit - Vector3.forward, null),
                ("the orangutans' plate", T.P(-6f, 38f, T.L2), null),
                ("a square of a hand", T.PalmHome(2, 1), null),
            })
            {
                var s = CourseSurfaceSound.Under(frame.TransformPoint(p), 1.4f, null);
                string got = F1(s);
                bool ok = want != null ? got == want : got == "wood+PgWoodLand" || got.StartsWith("JwMarbleStep") || got.StartsWith("WoodWalk") || got.StartsWith("JwCarpet") || got.StartsWith("RmHide");
                int clips = 0, all = 0;
                if (s != null)
                {
                    if (!string.IsNullOrEmpty(s.step)) for (int i = 0; i < s.stepTakes; i++) { all++; if (Resources.Load<AudioClip>(s.step + i) != null) clips++; }
                    if (!string.IsNullOrEmpty(s.land)) for (int i = 0; i < s.landTakes; i++) { all++; if (Resources.Load<AudioClip>(s.land + i) != null) clips++; }
                }
                Check("sounds: underfoot, " + name, ok && clips == all, got + ", " + clips + " of " + all + " clips");
            }
            var bare = placed.GetComponentsInChildren<CourseFloor>(true).Where(f => f.GetComponentInChildren<CourseSurfaceSound>() == null).GroupBy(f => f.name).Select(g => g.Key + " x" + g.Count()).ToArray();
            Log("      floors still with the dry step: " + (bare.Length == 0 ? "none" : string.Join(", ", bare)));
            var net = placed.GetComponentsInChildren<Collider>(true).FirstOrDefault(c => c.name == "RM wall elephant's saddle net (held)");
            var held = net != null ? net.GetComponent<CourseSurfaceSound>() : null;
            Check("sounds: the net's ropes in the hands", held != null && Resources.Load<AudioClip>(held.climb) != null, held != null ? held.climb : "none");
        }
    }
}
