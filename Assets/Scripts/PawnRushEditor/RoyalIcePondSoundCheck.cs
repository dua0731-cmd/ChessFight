using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using ChessFight.Gameplay;
using UnityEditor;
using UnityEngine;
using B = ChessFight.PawnRush.RoyalIcePondBuilder;
using T = ChessFight.PawnRush.RoyalIcePondTimes;
using Object = UnityEngine.Object;

namespace ChessFight.PawnRush.Editor
{
    // R1120 12-27: the pond's sounds (RoyalIcePondSound), sign by sign, a part of the effects check
    // (Tools/Run-RoyalIcePondEffects.ps1 -Sounds; only with that switch): is every clip there, are the floors marked, does each
    // sound start when it should. It counts and times; how they sound is for a person's ears.
    public static partial class RoyalIcePondEffectsCheck
    {
        static IEnumerator Sounds()
        {
            var sound = placed.GetComponentInChildren<RoyalIcePondSound>();
            Check("sounds: made", sound != null, sound != null ? "RoyalIcePondSound runs" : "none");
            if (sound == null) yield break;
            // heard from the check's own camera. The scene's other ear, far away, is taken off, not only switched off: the gate
            // looks for its ear with FindAnyObjectByType, which may hand it a switched-off one (then nothing is heard).
            foreach (var ear in Object.FindObjectsByType<AudioListener>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (ear.gameObject != cam.gameObject) Object.DestroyImmediate(ear);
            if (cam.GetComponent<AudioListener>() == null) cam.gameObject.AddComponent<AudioListener>();
            float astray = (SectionSoundGate.EarOr(Vector3.one * 9999f) - cam.transform.position).magnitude;
            Check("sounds: heard from the check's camera", astray < .1f, F(astray) + " m off");

            var gone = RoyalIcePondSound.Names.Where(n => Resources.Load<AudioClip>(n.IndexOf('/') < 0 ? "RoyalIcePondSfx/" + n : n) == null).ToArray();
            Check("sounds: every clip is there", gone.Length == 0, RoyalIcePondSound.Names.Count() + " clips, missing: " + string.Join(" ", gone));

            // -Act <a part's name>: that part alone (saws, devices, dive)
            var words = Environment.GetCommandLineArgs();
            int only = Array.IndexOf(words, "-ipAct");
            if (only >= 0 && only + 1 < words.Length)
            {
                var part = words[only + 1] == "saws" ? SawSounds(sound) : words[only + 1] == "devices" ? DeviceSounds(sound) : DiveSounds();
                while (part.MoveNext()) yield return null;
                yield break;
            }

            // the whole bowl hears itself, and the way in and out of it does not
            var section = placed.GetComponentInChildren<PawnRushSection>();
            var ears = new[] { ("over the open water", V(16f, 6f, 40f), 1f), ("behind the ice house", V(50f, 14f, 95f), 1f), ("over the slide tower", V(0f, 19f, 128f), 1f), ("in the corridor before it", V(0f, 6f, -8f), 0f), ("past its exit", V(0f, 11f, 140f), 0f) };
            string heardAt = "";
            bool right = true;
            foreach (var (where, at, want) in ears)
            {
                cam.transform.position = frame.TransformPoint(at);
                float p = SectionSoundGate.Presence(section);
                right &= Mathf.Abs(p - want) < .01f;
                heardAt += where + " " + F(p) + "  ";
            }
            Check("sounds: the bowl hears itself, the corridors do not", right, heardAt);

            // the floors: what is under each place
            Vector3 way = (T.ChuteFoot - T.Gate).normalized;
            var floors = new (string name, Vector3 at, string step, string land)[]
            {
                ("the entry yard", V(8f, T.BankY, 4f), "IpStoneStep", "IpStoneLand"),
                ("the ramp up the hill", V(0f, (T.BankY + T.HillY) * .5f, 8.5f), "IpStoneStep", "IpStoneLand"),
                ("the sled hill", V(0f, T.HillY, 15f), null, "PgWoodLand"),
                ("the chute", T.Gate + way * 7f, "IpChuteStep", "IpChuteLand"),
                ("the ice way", T.P(T.RRun, 262f), "IpIceStep", "IpIceLand"),
                ("the jetty", T.P((T.RMoat + T.RIceIn) * .5f, T.JettyA), "IpIceStep", "IpIceLand"),
                ("the east bank", T.P(T.BankRun, 14f, T.BankY), "IpStoneStep", "IpStoneLand"),
                ("the north yard", V(0f, T.BankY, 113f), "IpStoneStep", "IpStoneLand"),
                ("the exit walkway", V(0f, T.DeckY, 130.5f), null, "PgWoodLand"),
            };
            foreach (var (name, at, step, land) in floors)
            {
                var floor = CourseSurfaceSound.Under(frame.TransformPoint(at), 1.2f, null);
                int clips = 0;
                if (floor != null)
                {
                    if (step != null && floor.step != null) for (int i = 0; i < floor.stepTakes; i++) if (Resources.Load<AudioClip>(floor.step + i) != null) clips++;
                    for (int i = 0; i < floor.landTakes; i++) if (Resources.Load<AudioClip>(floor.land + i) != null) clips++;
                }
                bool ok = floor != null && floor.land != null && floor.land.EndsWith(land) && clips == (step != null ? 9 : 3)
                          && (step != null ? floor.step != null && floor.step.EndsWith(step) : string.IsNullOrEmpty(floor.step) && floor.GetComponent<WoodFloor>() != null);
                Check("sounds: underfoot at " + name, ok, floor == null ? "not marked" : (string.IsNullOrEmpty(floor.step) ? "wood" : floor.step) + ", " + floor.land + ", " + clips + " clips (" + floor.name + ")");
            }
            // what is walked on and has no sound of its own
            var bare = placed.GetComponentsInChildren<CourseFloor>(true).Where(f => f.GetComponentInChildren<CourseSurfaceSound>() == null).GroupBy(f => f.name).Select(g => g.Key + " x" + g.Count()).ToArray();
            Log("      floors still with the dry step: " + (bare.Length == 0 ? "none" : string.Join(", ", bare)));

            // ---- sign 1: the chute
            var heard = new List<(string name, float at, float gain)>();
            Action<string, Vector3, float> hear = (n, at, g) => heard.Add((n, Time.time, g));
            sound.Heard += hear;
            cam.transform.position = frame.TransformPoint(T.Gate + V(0f, 3f, -6f));

            // one who runs off the hill, as a player does
            foreach (bool sprint in new[] { false, true })
            {
                heard.Clear();
                var run = Sledder(V(0f, T.HillY + 1f, 15f), out var driver, out var feet);
                driver.SetCommand(default);
                for (int i = 0; i < 60; i++) yield return null;
                float quiet = sound.SlideLoud, loud = 0f, top = 0f, passed = -1f, began = -1f, pitch = 0f, off = -1f; int most = 0;
                Vector3 was = frame.InverseTransformPoint(feet.LaunchFrom);
                for (int i = 0; i < 420; i++)
                {
                    var here = frame.InverseTransformPoint(feet.LaunchFrom);
                    Vector3 on = here.z < T.ChuteFoot.z ? way : V(0f, 0f, 1f);
                    driver.SetCommand(new CharacterCommand { Move = frame.TransformDirection(new Vector3(on.x, 0f, on.z)).normalized, Sprint = sprint });
                    cam.transform.position = feet.LaunchFrom + frame.TransformDirection(V(0f, 3.4f, -5.6f));
                    yield return null;
                    here = frame.InverseTransformPoint(feet.LaunchFrom);
                    float v = (here - was).magnitude * 60f;
                    was = here;
                    if (here.z > T.Gate.z + 1f && here.z < T.ChuteFoot.z) top = Mathf.Max(top, v);
                    if (began < 0f && sound.Sliding > 0) began = here.z;
                    if (passed < 0f && here.z >= T.ChuteFoot.z) passed = Time.time;
                    if (sound.SlideLoud > loud) { loud = sound.SlideLoud; pitch = sound.SlidePitch; }
                    most = Mathf.Max(most, sound.Sliding);
                    if (passed > 0f && off < 0f && sound.Sliding == 0) off = Time.time - passed;
                    if (passed > 0f && Time.time - passed > 1f) break;
                }
                string how = sprint ? "sprinting" : "running";
                int sprays = heard.Count(h => h.name.StartsWith("IpChuteSpray")), trickles = heard.Count(h => h.name.StartsWith("IpChuteTrickle"));
                float late = sprays == 0 ? 9f : heard.First(h => h.name.StartsWith("IpChuteSpray")).at - passed;
                Check("chute sounds: one " + how + " down it", quiet == 0f && most == 1 && loud > .6f, "top " + F(top) + " m/s, the slide starts at z " + F(began) + ", loudest " + F(loud) + " (pitch " + F(pitch) + "), " + F(quiet) + " while standing on the hill");
                Check("chute sounds: the spray off its foot (" + how + ")", sprays == 1 && Mathf.Abs(late) < .12f, sprays + " heard, " + F(late * 1000f) + " ms after the foot passed it, gain " + F(sprays == 0 ? 0f : heard.First(h => h.name.StartsWith("IpChuteSpray")).gain));
                Check("chute sounds: the snow trickles after (" + how + ")", trickles == 2, trickles + " heard");
                Check("chute sounds: silent once off it (" + how + ")", off >= 0f && off < .4f, off < 0f ? "still sounding" : F(off) + " s after the foot");
                Object.Destroy(run);
                for (int i = 0; i < 10; i++) yield return null;
            }

            // a crowd, as at a start: four loops at most, nobody's left on
            heard.Clear();
            var crowd = new List<(GameObject body, ICharacterDriver driver, ILaunchable feet)>();
            for (int k = 0; k < 8; k++)
            {
                var body = Sledder(T.Gate + way * (1.5f + 1.5f * (k / 2)) + V(k % 2 == 0 ? -.7f : .7f, 1f, 0f), out var driver, out var feet);
                crowd.Add((body, driver, feet));
            }
            int together = 0; float sum = 0f;
            for (int i = 0; i < 300; i++)
            {
                foreach (var one in crowd) one.driver.SetCommand(new CharacterCommand { Move = frame.TransformDirection(new Vector3(way.x, 0f, way.z)).normalized, Sprint = true });
                cam.transform.position = frame.TransformPoint(T.Gate + way * 5f + V(0f, 3.4f, -5f));
                yield return null;
                together = Mathf.Max(together, sound.Sliding);
                sum = Mathf.Max(sum, sound.SlideLoud);
            }
            int crowdSprays = heard.Count(h => h.name.StartsWith("IpChuteSpray")), crowdTrickles = heard.Count(h => h.name.StartsWith("IpChuteTrickle"));
            Check("chute sounds: a crowd of eight", together >= 2 && together <= 4 && sum <= 1.001f && crowdTrickles <= 10, together + " loops at once at most, " + crowdSprays + " sprays, " + crowdTrickles + " trickles");
            foreach (var one in crowd) Object.Destroy(one.body);
            for (int i = 0; i < 40; i++) yield return null;
            Check("chute sounds: silent when they are gone", sound.Sliding == 0, sound.Sliding + " loops");

            // as on a client: a network puppet, posed frame by frame, its bodies kinematic, with no velocity to read
            heard.Clear();
            var puppet = Sledder(T.Gate + way * .5f + V(0f, 1f, 0f), out var puppetDriver, out var puppetFeet);
            for (int i = 0; i < 40; i++) yield return null;
            var body2 = puppet.GetComponentsInChildren<MonoBehaviour>().First(m => m.GetType().Name == "RagdollPawn");
            var type = body2.GetType();
            var poseType = type.Assembly.GetType("ChessFight.RagdollLab.RagdollPose");
            object pose = Activator.CreateInstance(poseType);
            type.GetMethod("CaptureNetworkPose", Anything).Invoke(body2, new[] { pose });
            type.GetMethod("SetNetworkPuppet", Anything).Invoke(body2, new object[] { true });
            var hips = poseType.GetField("hips", Anything);
            Vector3 up = Vector3.Cross(way, new Vector3(way.z, 0f, -way.x).normalized), lift = (Vector3)hips.GetValue(pose) - puppetFeet.LaunchFrom;
            float puppetLoud = 0f; int puppetFrames = 0, puppetSounding = 0;
            for (float down = .5f; down < 19f; down += 4.5f / 60f)
            {
                var at = down < (T.ChuteFoot - T.Gate).magnitude ? T.Gate + way * down : T.ChuteFoot + V(0f, 0f, down - (T.ChuteFoot - T.Gate).magnitude);
                hips.SetValue(pose, frame.TransformPoint(at + up * .02f) + lift);
                type.GetMethod("ApplyNetworkPose", Anything).Invoke(body2, new[] { pose });
                cam.transform.position = frame.TransformPoint(at + V(0f, 3.4f, -5.6f));
                yield return null;
                puppetLoud = Mathf.Max(puppetLoud, sound.SlideLoud);
                if (down > 2f && down < 14f) { puppetFrames++; if (sound.SlideLoud > .5f) puppetSounding++; }
            }
            Check("chute sounds: a client's puppet too", puppetSounding == puppetFrames && heard.Count(h => h.name.StartsWith("IpChuteSpray")) == 1 && heard.Count(h => h.name.StartsWith("IpChuteTrickle")) == 2, "at 4.5 m/s loudest " + F(puppetLoud) + ", sounding " + puppetSounding + " of " + puppetFrames + " frames, " + heard.Count(h => h.name.StartsWith("IpChuteSpray")) + " spray, " + heard.Count(h => h.name.StartsWith("IpChuteTrickle")) + " trickles");
            Object.Destroy(puppet);
            sound.Heard -= hear;

            // ---- sign 2: the ice saws, falling in
            var saws = SawSounds(sound);
            while (saws.MoveNext()) yield return null;

            // ---- signs 3 to 7, the air
            var devices = DeviceSounds(sound);
            while (devices.MoveNext()) yield return null;
            var dives = DiveSounds();
            while (dives.MoveNext()) yield return null;
        }

        const System.Reflection.BindingFlags Anything = System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;

        static GameObject Sledder(Vector3 at, out ICharacterDriver driver, out ILaunchable feet)
        {
            var body = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(PawnPath), frame.TransformPoint(at), Quaternion.LookRotation(frame.TransformDirection(Vector3.forward)));
            driver = body.GetComponentInChildren<ICharacterDriver>();
            feet = driver as ILaunchable ?? body.GetComponentInChildren<ILaunchable>();
            driver.SetCommand(default);
            // a course's pawn moves by Pawn Rush's own numbers
            var pawn = body.GetComponentsInChildren<MonoBehaviour>().First(m => m.GetType().Name == "RagdollPawn");
            var feel = pawn.GetType().GetProperty("PawnRushPhysics", Anything);
            if (feel != null) feel.SetValue(pawn, Activator.CreateInstance(feel.PropertyType));
            else { var field = pawn.GetType().GetField("PawnRushPhysics", Anything); field.SetValue(pawn, Activator.CreateInstance(field.FieldType)); }
            return body;
        }
    }
}
