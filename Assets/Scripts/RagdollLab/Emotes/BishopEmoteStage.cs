using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;
using UnityEngine.Rendering;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// The bishop emote stage (R953, ChessFight > Development > Emote Stage (Bishop)): a white and a black bishop standing
    /// on a plain floor, playing the five bishop emotes on keys 1 - 5 (0 stops, C moves the camera in or out, V turns the
    /// view to the side). With <see cref="captureTo"/> set it plays them all on its own and saves pictures.
    /// </summary>
    public sealed class BishopEmoteStage : MonoBehaviour
    {
        public RagdollPawn pawnPrefab;
        public RagdollTuning tuning;
        public Material white, black;
        public string captureTo;

        public static bool CaptureDone { get; private set; }
        public static int CaptureErrors { get; private set; }

        const float Apart = 1.9f;       // the sleeve things and the check floor are wide

        readonly List<RagdollPawn> pawns = new List<RagdollPawn>();
        Camera view;
        bool far, side;
        GUIStyle label, button;

        void Start()
        {
            BuildStage();
            Spawn(new Vector3(-Apart, 0f, 0f), white, ChessFight.Gameplay.Teams.White);
            Spawn(new Vector3(Apart, 0f, 0f), black, ChessFight.Gameplay.Teams.Black);
            StartCoroutine(Run());
        }

        void BuildStage()
        {
            var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.name = "Floor";
            floor.transform.SetParent(transform, false);
            floor.transform.position = new Vector3(0f, -0.25f, 0f);
            floor.transform.localScale = new Vector3(30f, 0.5f, 30f);
            floor.GetComponent<Renderer>().material.color = new Color(0.46f, 0.5f, 0.56f);

            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.transform.SetParent(transform, false);
            sun.type = LightType.Directional;
            sun.intensity = 1.25f;
            sun.color = new Color(1f, 0.96f, 0.9f);
            sun.shadows = LightShadows.Soft;
            sun.transform.rotation = Quaternion.Euler(48f, 200f, 0f);
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.55f, 0.6f, 0.7f);

            view = new GameObject("Stage camera").AddComponent<Camera>();
            view.transform.SetParent(transform, false);
            view.tag = "MainCamera";
            view.fieldOfView = 40f;
            view.clearFlags = CameraClearFlags.SolidColor;
            view.backgroundColor = new Color(0.33f, 0.38f, 0.48f);
            view.gameObject.AddComponent<AudioListener>();
            Frame();
        }

        void Frame()
        {
            Vector3 aim = new Vector3(0f, 1.15f, 0f);
            Vector3 at = far ? new Vector3(0f, 6f, 14f) : new Vector3(0f, 2.7f, 7.8f);
            if (side) at = Quaternion.Euler(0f, 30f, 0f) * at;
            Look(at, aim);
        }

        void Look(Vector3 at, Vector3 aim)
        {
            view.transform.position = at;
            view.transform.rotation = Quaternion.LookRotation(aim - at, Vector3.up);
        }

        void Spawn(Vector3 ground, Material material, int team)
        {
            var pawn = Instantiate(pawnPrefab, ground + Vector3.up * 0.02f, Quaternion.LookRotation(Vector3.forward, Vector3.up));
            pawn.name = "Emote bishop " + pawns.Count;
            pawn.tuning = tuning;
            if (material != null && pawn.skin != null) pawn.skin.sharedMaterial = material;
            foreach (var rb in pawn.bodies)
            {
                rb.solverIterations = 12;
                rb.solverVelocityIterations = 4;
            }
            pawn.Team = team;
            pawns.Add(pawn);
        }

        IEnumerator Run()
        {
            // the rigs' own Start runs first, then the pawns become bishops (the model, and the black set for black)
            yield return null;
            yield return null;
            foreach (var pawn in pawns) pawn.SetPiece(ChessFight.Network.PieceKind.Bishop);
            if (!string.IsNullOrEmpty(captureTo)) yield return Capture();
        }

        int PlayAll(BishopEmoteId id)
        {
            int started = 0;
            foreach (var pawn in pawns)
                if (BishopEmoteShow.Play(pawn, id))
                {
                    pawn.GetComponent<BishopEmoteShow>().View = view;
                    started++;
                }
            return started;
        }

        void StopAll()
        {
            foreach (var pawn in pawns) BishopEmoteShow.Stop(pawn);
        }

        void Update()
        {
            if (!string.IsNullOrEmpty(captureTo)) return;
            for (int i = 0; i < BishopEmoteCatalog.All.Length; i++)
                if (Input.GetKeyDown(KeyCode.Alpha1 + i) || Input.GetKeyDown(KeyCode.Keypad1 + i)) PlayAll(BishopEmoteCatalog.All[i]);
            if (Input.GetKeyDown(KeyCode.Alpha0) || Input.GetKeyDown(KeyCode.Escape)) StopAll();
            if (Input.GetKeyDown(KeyCode.C)) { far = !far; Frame(); }
            if (Input.GetKeyDown(KeyCode.V)) { side = !side; Frame(); }
        }

        void OnGUI()
        {
            if (!string.IsNullOrEmpty(captureTo)) return;
            if (label == null)
            {
                label = new GUIStyle(GUI.skin.label) { fontSize = 18 };
                button = new GUIStyle(GUI.skin.button) { fontSize = 18, alignment = TextAnchor.MiddleLeft };
            }
            GUILayout.BeginArea(new Rect(16, 16, 300, 440));
            GUILayout.Label("감정표현 무대 (퀸)", label);
            for (int i = 0; i < BishopEmoteCatalog.All.Length; i++)
            {
                var info = BishopEmoteCatalog.Of(BishopEmoteCatalog.All[i]);
                if (GUILayout.Button($" {i + 1}  {info.label}{(info.free ? "  (무료)" : "")}", button, GUILayout.Height(36)))
                    PlayAll(BishopEmoteCatalog.All[i]);
            }
            if (GUILayout.Button(" 0  멈추기", button, GUILayout.Height(32))) StopAll();
            if (GUILayout.Button(" C  카메라 가까이 / 멀리", button, GUILayout.Height(32))) { far = !far; Frame(); }
            if (GUILayout.Button(" V  비스듬히 / 정면", button, GUILayout.Height(32))) { side = !side; Frame(); }
            GUILayout.EndArea();
        }

        // ------------------------------------------------------------------ the batch check

        /// <summary>The moments pictured in each emote (seconds), close to the preview's stills.</summary>
        static float[] Moments(BishopEmoteId id) => id switch
        {
            BishopEmoteId.Glide => new[] { 0.45f, 1.0f, 1.55f, 2.0f, 2.95f, 3.5f, 4.2f, 4.5f, 4.92f, 5.4f },
            BishopEmoteId.Taunt => new[] { 0.6f, 1.2f, 1.7f, 2.14f, 2.5f, 2.85f, 3.15f, 3.7f, 4.0f, 4.5f, 4.75f, 4.95f, 5.3f, 5.75f },
            BishopEmoteId.Dance => new[] { 0.5f, 0.95f, 1.5f, 2.05f, 2.65f, 3.25f, 3.9f, 4.15f, 4.75f, 5.4f, 5.95f, 9.9f,
                                          1.1333f + 3 * 4.8f + 2.9f, 1.1333f + 3 * 4.8f + 4.5f },
            BishopEmoteId.Spill => new[] { 0.3f, 0.6f, 1.4f, 1.85f, 2.2f, 2.7f, 3.0f, 3.4f, 3.75f, 4.2f, 4.7f, 5.1f, 5.45f, 5.75f },
            _ => new[] { 0.3f, 0.9f, 1.5f, 2.0f, 2.3f, 2.85f, 3.2f, 3.55f, 3.68f, 4.0f, 4.45f, 4.7f, 5.2f, 5.6f },
        };

        /// <summary>Moments pictured close on the white and the black face.</summary>
        static float[] FaceMoments(BishopEmoteId id) => id switch
        {
            BishopEmoteId.Glide => new[] { 0.9f, 4.5f },
            BishopEmoteId.Taunt => new[] { 3.6f, 4.55f },
            BishopEmoteId.Dance => new[] { 0.65f, 5.6f },
            BishopEmoteId.Spill => new[] { 0.3f, 4.2f },
            _ => new[] { 0.45f, 3.3f, 4.4f },
        };

        IEnumerator Capture()
        {
            CaptureDone = false;
            CaptureErrors = 0;
            var report = new StringBuilder();
            void OnLog(string message, string stack, LogType type)
            {
                if (type != LogType.Error && type != LogType.Exception && type != LogType.Assert) return;
                CaptureErrors++;
                if (CaptureErrors < 30) report.AppendLine("ERROR " + message + "\n" + stack);
            }
            Application.logMessageReceived += OnLog;
            Time.captureFramerate = 30;
            Directory.CreateDirectory(captureTo);
            for (int i = 0; i < 60; i++) yield return null;     // settle on the floor

            side = false;
            Frame();
            Shoot(Path.Combine(captureTo, "0_standing.png"));
            Close(0);
            Shoot(Path.Combine(captureTo, "0_face_white.png"), 600, 600);
            Close(1);
            Shoot(Path.Combine(captureTo, "0_face_black.png"), 600, 600);

            var missing = new SortedSet<string>();
            var asked = new SortedSet<string>();
            foreach (var id in BishopEmoteCatalog.All)
            {
                var info = BishopEmoteCatalog.Of(id);
                CheckHands(id, report);

                // 1: the pictures from the preview's angle
                int started = PlayAll(id);
                report.AppendLine($"{id}: started on {started}/{pawns.Count} bishops (piece {pawns[0].Piece}, state {pawns[0].State}, grounded {pawns[0].Grounded})");
                var show = pawns[0].GetComponent<BishopEmoteShow>();
                if (show != null && show.Player != null)
                    foreach (var name in show.Player.CueSounds)
                    {
                        asked.Add(name);
                        if (Resources.Load<AudioClip>("Emotes/Sfx/" + name) == null) missing.Add(name);
                    }
                var moments = Moments(id);
                var faces = FaceMoments(id);
                int taken = 0, face = 0, maxEffects = 0, guard = 0;
                while (show != null && (taken < moments.Length || face < faces.Length) && guard++ < 1500)
                {
                    yield return null;              // end-of-frame never comes in batch mode
                    if (!show.Playing) break;
                    maxEffects = Mathf.Max(maxEffects, show.EffectCount);
                    if (face < faces.Length && show.Elapsed >= faces[face])
                    {
                        Close(0);
                        Shoot(Path.Combine(captureTo, $"{(int)id + 1}_{id}_face_white_{faces[face]:00.00}.png"), 600, 600);
                        Close(1);
                        Shoot(Path.Combine(captureTo, $"{(int)id + 1}_{id}_face_black_{faces[face]:00.00}.png"), 600, 600);
                        face++;
                    }
                    if (taken < moments.Length && show.Elapsed >= moments[taken])
                    {
                        // one bishop from the preview's angle (her front right), big enough to read
                        Look(Pawn(0) + Quaternion.Euler(0f, 24f, 0f) * new Vector3(0f, 2.5f, 4.7f), Pawn(0) + Vector3.up * 0.95f);
                        Shoot(Path.Combine(captureTo, $"{(int)id + 1}_{id}_{taken:00}.png"), 640, 640);
                        if (taken % 4 == 1)
                        {
                            side = false; far = false; Frame();
                            Shoot(Path.Combine(captureTo, $"{(int)id + 1}_{id}_both_{taken:00}.png"));
                        }
                        if (taken == moments.Length / 2)
                        {
                            far = true; Frame();
                            Shoot(Path.Combine(captureTo, $"{(int)id + 1}_{id}_far.png"));
                            far = false;
                        }
                        side = false; Frame();
                        taken++;
                    }
                }
                report.AppendLine($"  pictures {taken}/{moments.Length}, faces {face}/{faces.Length}, most effects at once {maxEffects}, still playing {show != null && show.Playing}");
                if (!info.loop)
                {
                    for (int i = 0; i < 75 && show.Playing; i++) yield return null;
                    report.AppendLine($"  ends by itself: still playing {show.Playing} (expect False)");
                }
                StopAll();
                for (int i = 0; i < 45; i++) yield return null;
                report.AppendLine("  after stop: " + Leftovers());
            }

            // 2: stopping in the middle takes everything with it at once
            foreach (var id in BishopEmoteCatalog.All)
            {
                PlayAll(id);
                for (int i = 0; i < 70; i++) yield return null;
                StopAll();
                yield return null;
                report.AppendLine($"cut {id} at 2.3 s: " + Leftovers());
            }

            // 3: moving ends an emote at once
            BishopEmoteShow.Play(pawns[0], BishopEmoteId.Dance);
            for (int i = 0; i < 30; i++) yield return null;
            foreach (var rb in pawns[0].bodies) rb.AddForce(Vector3.right * 4f, ForceMode.VelocityChange);     // the whole bishop
            for (int i = 0; i < 15; i++) yield return null;
            var moved = pawns[0].GetComponent<BishopEmoteShow>();
            report.AppendLine($"pushed while dancing: still playing {moved != null && moved.Playing} (expect False); " + Leftovers());

            report.AppendLine($"sounds asked by the cues {asked.Count}, not loading {missing.Count} [{string.Join(", ", missing)}]");
            report.AppendLine(string.Join(" ", asked));
            report.AppendLine("errors " + CaptureErrors);
            File.WriteAllText(Path.Combine(captureTo, "emotes.txt"), report.ToString(), Encoding.UTF8);
            Application.logMessageReceived -= OnLog;
            Time.captureFramerate = 0;
            CaptureDone = true;
        }

        Vector3 Pawn(int i) => new Vector3(i == 0 ? -Apart : Apart, 0f, 0f);

        void Close(int i)
        {
            var pawn = pawns[i];
            float h = BishopEmoteShow.DrawnHeight(pawn);
            Vector3 face = Pawn(i) + Vector3.up * (h * 0.61f);
            Look(face + new Vector3(0f, h * 0.05f, h * 1.05f), face);
        }

        /// <summary>What an ended emote left behind: hidden pawn drawings, its objects and effects.</summary>
        string Leftovers()
        {
            int hidden = pawns.Sum(p => p.GetComponentsInChildren<SkinnedMeshRenderer>(true).Count(r => !r.enabled));
            int objects = FindObjectsByType<Transform>(FindObjectsSortMode.None)
                .Count(t => t.parent == null && t.name != "Bishop emote stage" && (t.name.StartsWith("Bishop emote ") || t.name == "Emote effects"));
            return $"bishop drawing hidden {hidden}, emote objects left {objects}";
        }

        /// <summary>
        /// The ball hands of the imported clip against the preview's, over the whole clip. The mittens were changed after the films were
        /// made (R1171: smaller, a little higher, the palms where they were), so that their middles lie elsewhere on the hand than the
        /// preview's: how far is measured on the first sample, where the bishop stands, and the preview's place on the hand is what is followed.
        /// </summary>
        void CheckHands(BishopEmoteId id, StringBuilder report)
        {
            var player = new BishopEmotePlayer(id, white, Vector3.zero, Vector3.forward, BishopEmoteShow.DrawnHeight(pawns[0]));
            var samples = player.Data?.HandSamples;
            if (!player.Valid || samples.Count == 0)
            {
                report.AppendLine($"ERROR {id}: the player is not valid, or no hands were written down");
                CaptureErrors++;
                player.Dispose();
                return;
            }
            var skin = player.Root.GetComponentsInChildren<SkinnedMeshRenderer>(true).First(r => r.name == "Bishop");
            var vertices = skin.sharedMesh.vertices;
            var weights = skin.sharedMesh.boneWeights;
            var bind = skin.sharedMesh.bindposes;
            var bones = skin.bones;
            float worst = 0f, moved = 0f;
            int worstFrame = 0;
            for (int s = 0; s < 2; s++)
            {
                int bone = System.Array.FindIndex(bones, b => b.name == (s == 0 ? "mixamorig:LeftHand" : "mixamorig:RightHand"));
                Vector3 sum = Vector3.zero;
                int n = 0;
                for (int v = 0; v < vertices.Length; v++)
                    if (weights[v].boneIndex0 == bone && weights[v].weight0 > 0.5f)
                    {
                        sum += vertices[v];
                        n++;
                    }
                Matrix4x4 Hand() => bones[bone].localToWorldMatrix * bind[bone];
                Vector3 Preview(BishopEmoteData.Hands sample) => s == 0 ? sample.left : sample.right;

                player.Pose(samples[0].frame);
                Vector3 followed = Hand().inverse.MultiplyPoint3x4(player.At(Preview(samples[0])));
                Vector3 mitten = player.ToBlend(Hand().MultiplyPoint3x4(sum / Mathf.Max(1, n)));
                moved = Mathf.Max(moved, Vector3.Distance(mitten, Preview(samples[0])));
                foreach (var sample in samples)
                {
                    player.Pose(sample.frame);
                    float off = Vector3.Distance(player.ToBlend(Hand().MultiplyPoint3x4(followed)), Preview(sample));
                    if (off > worst) { worst = off; worstFrame = sample.frame; }
                }
            }
            bool ok = worst < 0.015f && moved < 0.035f;
            if (!ok) CaptureErrors++;
            report.AppendLine($"{(ok ? "PASS" : "FAIL")} {id} hands against the preview: worst {worst:F4} (preview units, bishop 1.45 tall) at frame {worstFrame}, {samples.Count} frames; the mittens' middles {moved:F4} from the preview's");
            player.Dispose();
        }

        void Shoot(string path, int width = 960, int height = 600)
        {
            var rt = RenderTexture.GetTemporary(width, height, 24, RenderTextureFormat.ARGB32);
            var request = new RenderPipeline.StandardRequest { destination = rt };
            if (RenderPipeline.SupportsRenderRequest(view, request)) RenderPipeline.SubmitRenderRequest(view, request);
            else
            {
                view.targetTexture = rt;
                view.Render();
                view.targetTexture = null;
            }
            var previous = RenderTexture.active;
            RenderTexture.active = rt;
            var picture = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
            picture.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            picture.Apply();
            RenderTexture.active = previous;
            File.WriteAllBytes(path, picture.EncodeToPNG());
            Destroy(picture);
            RenderTexture.ReleaseTemporary(rt);
        }
    }
}
