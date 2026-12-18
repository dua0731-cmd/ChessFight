using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using ChessFight.Gameplay;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using B = ChessFight.PawnRush.KnightStablesBuilder;
using T = ChessFight.PawnRush.KnightStablesTimes;

namespace ChessFight.PawnRush.Editor
{
    // R1072 12-18 (the user: "돌진 했다가 다시 돌아오는 과정에서 자연스럽지 못해 끊기고 돌아가는 듯한 느낌" · "출정 나이트도
    // 마찬가지로 뒷발로 찼다가 돌아오는 과정 애니메이션이 갑자기 훅 튀어"): how smoothly the stables' two driven horses move, as
    // the game poses them. The dressed section in a scratch scene (as KnightStablesValidation's dressed run); the aisle's first
    // lunging horse (StallNeck 0: its mover by Preview, its clips by PosePicture) through a whole cycle, and row 0's bucking
    // knight (BuckingKnights.PretendForPicture + PosePicture: the rump lift and the clips) from standing through three bucks,
    // then thrown off its rhythm by a rider mid-fret. Every 1/120 s, every bone's place in the world; a jolt is a bone whose
    // place bends more in one step than a horse's body can (the second difference: |p(t+dt) - 2 p(t) + p(t-dt)|, as m/s2).
    // "play": the mover one physics step (1/120 s) behind the clips, as the interpolated rigidbody is in Play.
    //   Unity -batchmode -projectPath <copy> -executeMethod ChessFight.PawnRush.Editor.KnightStablesHorseMotion.RunBatch
    //   (Tools/Run-KnightStablesHorseMotion.ps1). Results: Logs/KnightStablesValidation/horse_motion.txt.
    public static class KnightStablesHorseMotion
    {
        const string Folder = "Logs/KnightStablesValidation", Report = "horse_motion.txt";
        const double Dt = 1.0 / 120.0;
        // A body part bending faster than this in one step is a jolt (m/s2): a galloping horse's hooves reach about 150.
        const float Jolt = 250f;

        static string F(double v, string f = "0.##") => v.ToString(f, CultureInfo.InvariantCulture);

        static void Log(string value)
        {
            Directory.CreateDirectory(Folder);
            File.AppendAllText(Path.Combine(Folder, Report), value + "\n");
            if (value.Length > 0) Debug.Log("[KnightStablesHorseMotion] " + value);
        }

        [MenuItem("ChessFight/Pawn Rush/Validate/Knight Stables horse motion (Edit)", false, 213)]
        public static void RunMenu() => RunBatch();

        public static void RunBatch()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Directory.CreateDirectory(Folder);
            File.WriteAllText(Path.Combine(Folder, Report), "R1072 knight stables horse motion (" +
                DateTime.Now.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) + "). Edit mode: the game's posing code, no Play.\n");
            int code = 0;
            try { code = Run(); }
            catch (Exception e) { Log("ERROR " + e.GetType().Name + ": " + e.Message + "\n" + e.StackTrace); code = 2; }
            if (Application.isBatchMode) EditorApplication.Exit(code);
        }

        sealed class Track
        {
            public readonly List<double> u = new List<double>();
            public readonly List<string> phase = new List<string>();
            public readonly List<Vector3[]> at = new List<Vector3[]>();
        }

        // The dressed section in a scratch scene (as KnightStablesValidation's dressed run): its content.
        static Transform Stables()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(KnightStablesValidation.SectionPrefab);
            if (prefab == null) { Log("ERROR no section prefab"); return null; }
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
            var stables = go.GetComponent<KnightStablesSection>();
            B.Build(stables);
            var content = go.transform.Find(KnightStablesSection.ContentName);
            content.gameObject.AddComponent<KnightStablesDressing>().DressNow();
            return content;
        }

        static int Run()
        {
            var content = Stables();
            if (content == null) return 2;

            int jolts = 0;
            // ---- the lunging horse
            var neck = content.GetComponentsInChildren<StallNeck>(true).FirstOrDefault(n => n.Index == 0 && n.Rig != null);
            if (neck == null) { Log("ERROR no lunging horse on stall 0"); return 2; }
            var lungeBones = Bones(neck.Rig);
            Clips("lunging horse", neck.Rig, lungeBones, new[] { "idle", "snort", "lunge", "hold", "back" },
                  new[] { ("idle", "snort"), ("snort", "lunge"), ("lunge", "hold"), ("hold", "back"), ("back", "idle") });
            foreach (bool play in new[] { false, true })
            {
                var tr = new Track();
                double t0 = 700.0 + T.NeckAt[0];   // u = 0 at t0: the snort starts
                for (double t = t0 - .6; t <= t0 + T.NeckCycle + .6; t += Dt)
                {
                    neck.Preview(play ? t - Dt : t);
                    neck.PosePicture(t);
                    float u = (float)T.Mod(t - T.NeckAt[0], T.NeckCycle);
                    tr.u.Add(t - t0);
                    tr.phase.Add(LungePhase(u));
                    tr.at.Add(lungeBones.Select(b => b.position).ToArray());
                }
                jolts += Judge("lunging horse (stall 0)" + (play ? ", play: the mover a physics step behind" : ""), tr, lungeBones);
            }

            // ---- the bucking knight
            var bucking = content.GetComponentInChildren<BuckingKnights>(true);
            if (bucking == null) { Log("ERROR no bucking knights"); return 2; }
            int row = 0, k = row * 2 + (1 - bucking.CalmLane(row));
            var horse = bucking.Horse(k);
            if (horse == null) { Log("ERROR no horse on bucking knight " + k); return 2; }
            var buckBones = Bones(horse);
            Clips("bucking knight", horse, buckBones, new[] { "idle", "buck", "fret", "bow" },
                  new[] { ("idle", "buck"), ("buck", "fret"), ("fret", "buck"), ("idle", "bow") });
            {
                var tr = new Track();
                // the first throw; riders thrown again mid-fret (u 1.4 of the third round) and then mid-buck (0.6 into that one)
                const double t0 = 100.0;
                double[] again = { 6.0 + 1.4, 6.0 + 2.0 };
                double threw = t0;
                for (double t = t0 - 1.0; t <= t0 + 9.5; t += Dt)
                {
                    foreach (double a in again)
                        if (t >= t0 + a && threw < t0 + a) threw = t;
                    bool upset = t >= t0;
                    bucking.PretendForPicture(row, upset, false, upset ? (float)(t - threw) : 0f, t);
                    bucking.PosePicture(t);
                    float ago = (float)(t - threw), uu = ago % T.KickRearAgain;
                    tr.u.Add(t - t0);
                    tr.phase.Add(!upset ? "idle" : ago < T.KickBuck ? (threw > t0 ? "buck (thrown again)" : "first buck") : uu < T.KickBuck ? "buck" : "fret");
                    tr.at.Add(buckBones.Select(b => b.position).ToArray());
                }
                jolts += Judge("bucking knight (row 0, lane " + (1 - bucking.CalmLane(row)) + ")", tr, buckBones);
            }
            Log("");
            Log(jolts == 0 ? "NO JOLTS AT A CLIP CHANGE" : jolts + " JOLTS AT A CLIP CHANGE");
            return jolts == 0 ? 0 : 1;
        }

        // ------------------------------------------------------------------ the horses' dust, pictured

        // 12-18 (the user: "말 먼지가 뭉쳐 보여 먼지 그래픽을 실사로 해서 올려봐 먼지처럼 보이게"): pictures of the horses' dust
        // as Play would show it (KnightStablesFx.PlayPicture: the hooves' strikes seen step by step, the kicks fired) - the
        // aisle's first lunging horse just landed from its lunge and backing, row 0's bucking knight after a kick - each as it
        // was (KnightStablesFx.RealHorseDust off: the flat chaff puffs) and as it is. Logs/KnightStablesValidation/
        // horse_dust_*.png. Tools/Run-KnightStablesHorseMotion.ps1 -Dust.
        [MenuItem("ChessFight/Pawn Rush/Validate/Knight Stables horse dust pictures (Edit)", false, 214)]
        public static void RunDustMenu() => RunDustBatch();

        public static void RunDustBatch()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            int code;
            bool real = KnightStablesFx.RealHorseDust;
            try { code = Dust(); }
            catch (Exception e) { Debug.LogError("[KnightStablesHorseMotion] " + e); code = 2; }
            finally { KnightStablesFx.RealHorseDust = real; }
            if (Application.isBatchMode) EditorApplication.Exit(code);
        }

        static Transform frame;
        static Camera camera;

        static int Dust()
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) { Debug.LogError("[KnightStablesHorseMotion] no graphics device"); return 2; }
            frame = Stables();
            if (frame == null) return 2;
            var fx = frame.GetComponentInChildren<KnightStablesFx>(true);
            var neck = frame.GetComponentsInChildren<StallNeck>(true).FirstOrDefault(n => n.Index == 0 && n.Rig != null);
            var bucking = frame.GetComponentInChildren<BuckingKnights>(true);
            if (fx == null || neck == null || bucking == null) { Debug.LogError("[KnightStablesHorseMotion] no effects, lunging horse or bucking knights"); return 2; }
            RenderSettings.skybox = AssetDatabase.GetBuiltinExtraResource<Material>("Default-Skybox.mat");
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Skybox;
            RenderSettings.ambientIntensity = 1f;
            var sun = new GameObject("Dust sun").AddComponent<Light>();
            sun.type = LightType.Directional; sun.intensity = 1.25f; sun.shadows = LightShadows.Soft;
            sun.transform.rotation = Quaternion.Euler(50f, -40f, 0f);
            RenderSettings.sun = sun;
            camera = new GameObject("Dust camera").AddComponent<Camera>();
            camera.tag = "MainCamera";   // KnightStablesFx.Strike: hooves near the camera
            camera.clearFlags = CameraClearFlags.Skybox;
            camera.nearClipPlane = .05f; camera.farClipPlane = 600f;
            // the scene's depth as the game's camera has it: the soft particles (the dust's material) fade against it, and
            // with none they are not drawn at all
#if CF_URP
            var data = camera.gameObject.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
            data.requiresDepthTexture = true;
            data.requiresColorTexture = true;
            data.renderPostProcessing = true;
#endif

            // the lunging horse: out into the aisle from its stall (side), its hooves landing about 2 m out
            int side = T.NeckSide[0];
            float door = side > 0 ? B.AisleZ1 : B.AisleZ0, mid = (B.AisleZ0 + B.AisleZ1) * .5f, x = T.NeckX[0];
            double t0 = 700.0 + T.NeckAt[0];
            Action<double> lunger = t => { neck.Preview(t); neck.PosePicture(t); };
            var land = new Vector3(x, .45f, door - side * 2.1f);
            var shots = new List<(string name, double time, Vector3 eye, Vector3 at, float fov, Action<double> pose)>
            {
                ("aisle_lunging", t0 + T.Snort + T.NeckOut * .75, new Vector3(x + 5.4f, 1.5f, mid - side * 1.3f), land, 55f, lunger),
                ("aisle_landed", t0 + T.Snort + T.NeckOut + .3, new Vector3(x + 5.4f, 1.5f, mid - side * 1.3f), land, 55f, lunger),
                ("aisle_landed_close", t0 + T.Snort + T.NeckOut + .3, new Vector3(x + 2.6f, .75f, mid - side * 1.4f), land + new Vector3(0f, -.15f, 0f), 50f, lunger),
                ("aisle_backing", t0 + T.Snort + T.NeckOut + T.NeckHold + 1.4, new Vector3(x + 5.4f, 1.5f, mid - side * 1.3f), new Vector3(x, .45f, door - side * 1.2f), 55f, lunger),
            };
            // the bucking knight: thrown at 100 s, its hinds kicking out 0.1 s after (KnightStablesFx: Kind.Kick)
            const int row = 0;
            const double threw = 100.0;
            Action<double> bucker = t => { bucking.PretendForPicture(row, t >= threw, false, (float)Math.Max(0.0, t - threw), t); bucking.PosePicture(t); };
            // the camera behind and beside the bucking horse, on its hinds (where the kick throws the dust)
            bucker(threw - .5);
            var horse = bucking.Horse(row * 2 + 1 - bucking.CalmLane(row));
            if (horse == null) { Debug.LogError("[KnightStablesHorseMotion] no bucking horse in row 0"); return 2; }
            var hindL = Bone(horse.transform, "HindPastern.L");
            var hindR = Bone(horse.transform, "HindPastern.R");
            var hinds = hindL != null && hindR != null ? (hindL.position + hindR.position) * .5f : horse.transform.position;
            var hindAt = frame.InverseTransformPoint(hinds) + new Vector3(0f, .3f, 0f);
            // behind it as the kick throws (KnightStablesFx: from the fore pastern to the hinds), high over the stall boards
            var fore = Bone(horse.transform, "Pastern.L");
            var back = fore != null ? Vector3.ProjectOnPlane(hinds - fore.position, Vector3.up).normalized : -horse.transform.forward;
            var behind = frame.InverseTransformDirection(back);
            var beside = frame.InverseTransformDirection(horse.transform.right);
            // its stall's back board stands right behind its hinds: from over the gap at either side
            var eyeR = hindAt + beside * 2.3f + behind * .4f + new Vector3(0f, 2.7f, 0f);
            var eyeL = hindAt - beside * 2.3f + behind * .4f + new Vector3(0f, 2.7f, 0f);
            hindAt += behind * .3f;
            Debug.Log($"[KnightStablesHorseMotion] bucking horse {horse.name} hinds {hindAt}");
            shots.Add(("bridge_kick_r", threw + .55, eyeR, hindAt, 60f, bucker));
            shots.Add(("bridge_kick_l", threw + .55, eyeL, hindAt, 60f, bucker));
            shots.Add(("bridge_landed_r", threw + 1.4, eyeR, hindAt, 60f, bucker));
            shots.Add(("bridge_landed_l", threw + 1.4, eyeL, hindAt, 60f, bucker));
            foreach (var s in shots)
                foreach (bool real in new[] { false, true })
                {
                    KnightStablesFx.RealHorseDust = real;
                    foreach (var p in frame.GetComponentsInChildren<IRampartPreview>(true)) p.Preview(s.time);
                    foreach (var p in frame.GetComponentsInChildren<IStablesPicture>(true)) p.PosePicture(s.time);
                    fx.PlayPicture(s.time, s.pose);
                    foreach (var d in frame.GetComponentsInChildren<KnightStablesDressing>(true)) d.Follow();
                    Physics.SyncTransforms();
                    Debug.Log($"[KnightStablesHorseMotion] {s.name} {(real ? "now" : "before")}: {fx.Bursts} bursts, {fx.Strikes} strikes so far; particles "
                              + string.Join(", ", fx.GetComponentsInChildren<ParticleSystem>(true).Where(ps => ps.particleCount > 0).Select(ps => ps.name + " " + ps.particleCount)));
                    var hoof = fx.GetComponentsInChildren<ParticleSystem>(true).FirstOrDefault(ps => ps.name == "KS hoof dust (fx)");
                    if (hoof != null && hoof.particleCount > 0)
                    {
                        var ps_ = new ParticleSystem.Particle[hoof.particleCount];
                        int got = hoof.GetParticles(ps_);
                        var box = new Bounds(frame.InverseTransformPoint(ps_[0].position), Vector3.zero);
                        float big = 0f;
                        for (int i = 0; i < got; i++) { box.Encapsulate(frame.InverseTransformPoint(ps_[i].position)); big = Mathf.Max(big, ps_[i].GetCurrentSize(hoof)); }
                        Debug.Log($"[KnightStablesHorseMotion]   hoof dust {got} in {box.min} .. {box.max}, biggest {big:0.00} m; aimed at {s.at}");
                    }
                    Picture("horse_dust_" + s.name + (real ? "_now" : "_before"), s.eye, s.at, s.fov);
                }
            UnityEngine.Object.DestroyImmediate(camera.gameObject);
            UnityEngine.Object.DestroyImmediate(sun.gameObject);
            return 0;
        }

        static Transform Bone(Transform root, string name)
        {
            foreach (var c in root.GetComponentsInChildren<Transform>(true)) if (c.name == name) return c;
            return null;
        }

        static void Picture(string name, Vector3 eye, Vector3 target, float fieldOfView)
        {
            const int width = 1600, height = 900;
            camera.transform.position = frame.TransformPoint(eye);
            camera.transform.rotation = Quaternion.LookRotation(frame.TransformPoint(target) - frame.TransformPoint(eye), Vector3.up);
            camera.fieldOfView = fieldOfView;
            camera.aspect = (float)width / height;
            var texture = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32);
            var before = RenderTexture.active;
            Texture2D picture = null;
            try
            {
                texture.Create();
                var request = new UnityEngine.Rendering.RenderPipeline.StandardRequest { destination = texture };
                if (UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline != null && UnityEngine.Rendering.RenderPipeline.SupportsRenderRequest(camera, request))
                    UnityEngine.Rendering.RenderPipeline.SubmitRenderRequest(camera, request);
                else { camera.targetTexture = texture; camera.Render(); camera.targetTexture = null; }
                RenderTexture.active = texture;
                picture = new Texture2D(width, height, TextureFormat.RGB24, false);
                picture.ReadPixels(new Rect(0f, 0f, width, height), 0, 0);
                picture.Apply();
                Directory.CreateDirectory(Folder);
                File.WriteAllBytes(Path.Combine(Folder, name + ".png"), picture.EncodeToPNG());
                Debug.Log("[KnightStablesHorseMotion] picture " + name + ".png");
            }
            finally
            {
                RenderTexture.active = before;
                if (picture != null) UnityEngine.Object.DestroyImmediate(picture);
                texture.Release();
                UnityEngine.Object.DestroyImmediate(texture);
            }
        }

        // Each clip by itself, in the horse's own frame (no device moving it): its length, the fastest a bone turns in one
        // step (a flipped key spins a bone round between two frames) and the hardest bend; then how far apart each bone is
        // where the game goes from one clip to the next (the end of `a`, the start of `b`).
        static void Clips(string what, KnightStablesHorse h, Transform[] bones, string[] clips, (string a, string b)[] seams)
        {
            Log("");
            Log("== " + what + ": the clips by themselves");
            var frame = h.transform;
            Vector3[] Sample(string clip, float t)
            {
                h.Pose(clip, t);
                return bones.Select(b => frame.InverseTransformPoint(b.position)).ToArray();
            }
            Quaternion[] Turns() => bones.Select(b => b.localRotation).ToArray();
            foreach (var c in clips)
            {
                if (!h.Has(c)) { Log("   " + c + ": none"); continue; }
                float len = h.Length(c);
                var at = new List<Vector3[]>();
                var turns = new List<Quaternion[]>();
                var ts = new List<float>();
                for (float t = 0f; t <= len + 1e-4f; t += (float)Dt)
                {
                    at.Add(Sample(c, t));
                    turns.Add(Turns());
                    ts.Add(t);
                }
                float spin = 0f, bendMax = 0f;
                int spinAt = 0, spinBone = 0, bendAt = 0, bendBone = 0;
                for (int i = 1; i < at.Count; i++)
                    for (int b = 0; b < bones.Length; b++)
                    {
                        float deg = Quaternion.Angle(turns[i - 1][b], turns[i][b]);
                        if (deg > spin) { spin = deg; spinAt = i; spinBone = b; }
                        if (i < at.Count - 1)
                        {
                            float a = (at[i + 1][b] - 2f * at[i][b] + at[i - 1][b]).magnitude / (float)(Dt * Dt);
                            if (a > bendMax) { bendMax = a; bendAt = i; bendBone = b; }
                        }
                    }
                int spins = 0;
                for (int i = 1; i < at.Count; i++)
                    for (int b = 0; b < bones.Length; b++)
                        if (Quaternion.Angle(turns[i - 1][b], turns[i][b]) > 20f) { spins++; break; }
                Log("   " + c.PadRight(6) + " " + F(len, "0.000") + " s: fastest turn " + F(spin, "0.0") + " deg in one step (" + bones[spinBone].name +
                    " at " + F(ts[spinAt], "0.000") + " s), steps with a bone turning over 20 deg: " + spins + "; hardest bend " + F(bendMax, "0") + " m/s2 (" +
                    bones[bendBone].name + " at " + F(ts[bendAt], "0.000") + " s)");
            }
            foreach (var (a, b) in seams)
            {
                if (!h.Has(a) || !h.Has(b)) continue;
                var end = Sample(a, h.Length(a));
                var start = Sample(b, 0f);
                int worst = 0;
                float gap = 0f;
                for (int i = 0; i < bones.Length; i++)
                {
                    float d = (end[i] - start[i]).magnitude;
                    if (d > gap) { gap = d; worst = i; }
                }
                Log("   seam " + (a + " -> " + b).PadRight(16) + " the biggest gap " + F(gap * 100f, "0.0") + " cm (" + bones[worst].name + ")");
            }
        }

        static Transform[] Bones(KnightStablesHorse horse)
        {
            var smr = horse.GetComponentInChildren<SkinnedMeshRenderer>(true);
            return smr.bones.Where(b => b != null).ToArray();
        }

        static string LungePhase(float u)
        {
            float o = T.Snort, h = o + T.NeckOut, home = h + T.NeckHold, rest = home + T.NeckBack;
            return u < o ? "snort" : u < h ? "lunge" : u < home ? "hold" : u < rest ? "back" : "back to idle";
        }

        // The jolts in a track: per phase the hardest bend and where; every step bending past Jolt (the worst of each run of
        // them); hooves on the ground sliding. How many jolts at a clip change.
        static int Judge(string what, Track tr, Transform[] bones)
        {
            Log("");
            Log("== " + what + ": " + tr.u.Count + " steps of 1/120 s, " + bones.Length + " bones");
            int n = tr.u.Count, nb = bones.Length;
            var bend = new float[n];
            var worst = new int[n];
            for (int i = 1; i < n - 1; i++)
                for (int b = 0; b < nb; b++)
                {
                    float a = (tr.at[i + 1][b] - 2f * tr.at[i][b] + tr.at[i - 1][b]).magnitude / (float)(Dt * Dt);
                    if (a > bend[i]) { bend[i] = a; worst[i] = b; }
                }
            // per phase: the hardest bend, and its 90th percentile (how hard the phase moves on the whole)
            foreach (var ph in tr.phase.Distinct())
            {
                var idx = Enumerable.Range(1, n - 2).Where(i => tr.phase[i] == ph).ToList();
                if (idx.Count == 0) continue;
                int top = idx.OrderByDescending(i => bend[i]).First();
                var sorted = idx.Select(i => bend[i]).OrderBy(v => v).ToList();
                Log("   " + ph.PadRight(22) + " hardest " + F(bend[top], "0") + " m/s2 (" + bones[worst[top]].name + " at " + F(tr.u[top], "0.000") +
                    " s), 90% under " + F(sorted[(int)(.9f * (sorted.Count - 1))], "0") + " m/s2");
            }
            // the jolts: runs of steps past Jolt, the worst of each. One at a clip change (a step of the run next to another
            // clip) is the game's posing - a seam; the others are a clip's own quick moves (a lunging leg, a kick).
            int jolts = 0, seams = 0;
            for (int i = 1; i < n - 1; i++)
            {
                if (bend[i] < Jolt) continue;
                int j = i, best = i;
                while (j + 1 < n - 1 && bend[j + 1] >= Jolt) { j++; if (bend[j] > bend[best]) best = j; }
                jolts++;
                bool seam = false;
                for (int s = i; s <= j; s++) seam |= tr.phase[s - 1] != tr.phase[s] || tr.phase[s + 1] != tr.phase[s];
                if (seam) seams++;
                Vector3 d2 = tr.at[best + 1][worst[best]] - 2f * tr.at[best][worst[best]] + tr.at[best - 1][worst[best]];
                Log("   JOLT " + F(tr.u[best], "0.000") + " s (" + tr.phase[best] + (seam ? ", at a clip change" : "") +
                    "): " + bones[worst[best]].name + " " + F(bend[best], "0") + " m/s2 (" + F(d2.magnitude * 100f, "0.0") + " cm off its path in one step), " + (j - i + 1) + " steps");
                i = j;
            }
            Log("   " + jolts + " jolts, " + seams + " at a clip change");
            // the hardest one step by step: where its bone goes, how far each step
            int hardest = Enumerable.Range(1, n - 2).OrderByDescending(i => bend[i]).First();
            if (bend[hardest] >= Jolt)
            {
                int bb = worst[hardest];
                Log("   the hardest, " + bones[bb].name + " step by step (s: x y z, cm moved):");
                for (int i = Math.Max(1, hardest - 6); i <= Math.Min(n - 1, hardest + 18); i++)
                    Log("      " + F(tr.u[i], "0.000") + " " + tr.phase[i].PadRight(20) + F(tr.at[i][bb].x, "0.000") + " " + F(tr.at[i][bb].y, "0.000") + " " +
                        F(tr.at[i][bb].z, "0.000") + "  " + F((tr.at[i][bb] - tr.at[i - 1][bb]).magnitude * 100f, "0.0"));
            }
            // hooves standing on the ground: how far they slide while they are lowest (within 5 mm of their lowest in the phase:
            // the backing's steps lift only 7 cm, 2 cm took in their swings' ends)
            foreach (var ph in tr.phase.Distinct())
            {
                var idx = Enumerable.Range(1, n - 1).Where(i => tr.phase[i] == ph && tr.phase[i - 1] == ph).ToList();
                if (idx.Count == 0) continue;
                var parts = new List<string>();
                for (int b = 0; b < nb; b++)
                {
                    string name = bones[b].name;
                    if (!name.StartsWith("Pastern", StringComparison.Ordinal) && !name.StartsWith("HindPastern", StringComparison.Ordinal)) continue;
                    float low = idx.Min(i => tr.at[i][b].y);
                    float slide = 0f, fastest = 0f;
                    foreach (int i in idx)
                    {
                        if (tr.at[i][b].y > low + .005f || tr.at[i - 1][b].y > low + .005f) continue;
                        Vector3 d = tr.at[i][b] - tr.at[i - 1][b];
                        d.y = 0f;
                        slide += d.magnitude;
                        fastest = Mathf.Max(fastest, d.magnitude / (float)Dt);
                    }
                    parts.Add(name + " " + F(slide * 100f, "0") + " cm (" + F(fastest, "0.0") + " m/s)");
                }
                Log("   on the ground, " + ph.PadRight(20) + string.Join(", ", parts));
            }
            return seams;
        }
    }
}
