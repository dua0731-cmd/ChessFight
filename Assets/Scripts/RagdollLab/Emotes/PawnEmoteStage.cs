using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.Rendering;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// The emote stage (R938, ChessFight > Development > Emote Stage): a white and a black pawn standing on a plain
    /// floor, playing the five pawn emotes on keys 1 - 5 (0 stops, C moves the camera in or out). With
    /// <see cref="captureTo"/> set it plays them all on its own and saves pictures (the batch check).
    /// </summary>
    public sealed class PawnEmoteStage : MonoBehaviour
    {
        public RagdollPawn pawnPrefab;
        public RagdollTuning tuning;
        public Material white, black;
        public string captureTo;

        public static bool CaptureDone { get; private set; }
        public static int CaptureErrors { get; private set; }

        readonly List<RagdollPawn> pawns = new List<RagdollPawn>();
        Camera view;
        bool far;
        GUIStyle label, button;

        void Start()
        {
            BuildStage();
            Spawn(new Vector3(-0.85f, 0f, 0f), white, ChessFight.Gameplay.Teams.White);
            Spawn(new Vector3(0.85f, 0f, 0f), black, ChessFight.Gameplay.Teams.Black);
            if (!string.IsNullOrEmpty(captureTo)) StartCoroutine(Capture());
        }

        void BuildStage()
        {
            var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.name = "Floor";
            floor.transform.SetParent(transform, false);
            floor.transform.position = new Vector3(0f, -0.25f, 0f);
            floor.transform.localScale = new Vector3(24f, 0.5f, 24f);
            var lit = floor.GetComponent<Renderer>();
            lit.material.color = new Color(0.46f, 0.5f, 0.56f);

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
            view.fieldOfView = 36f;
            view.clearFlags = CameraClearFlags.SolidColor;
            view.backgroundColor = new Color(0.33f, 0.38f, 0.48f);
            view.gameObject.AddComponent<AudioListener>();
            Frame();
        }

        void Frame()
        {
            Vector3 at = far ? new Vector3(0f, 3.6f, 8f) : new Vector3(0f, 1.35f, 4.1f);
            view.transform.position = at;
            view.transform.rotation = Quaternion.LookRotation(new Vector3(0f, 0.65f, 0f) - at, Vector3.up);
        }

        void Spawn(Vector3 ground, Material material, int team)
        {
            var pawn = Instantiate(pawnPrefab, ground + Vector3.up * 0.02f, Quaternion.LookRotation(Vector3.forward, Vector3.up));
            pawn.name = "Emote pawn " + pawns.Count;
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

        void PlayAll(PawnEmoteId id)
        {
            foreach (var pawn in pawns)
            {
                if (PawnEmoteShow.Play(pawn, id))
                    pawn.GetComponent<PawnEmoteShow>().View = view;
            }
        }

        void StopAll()
        {
            foreach (var pawn in pawns) PawnEmoteShow.Stop(pawn);
        }

        void Update()
        {
            if (!string.IsNullOrEmpty(captureTo)) return;
            for (int i = 0; i < PawnEmoteCatalog.All.Length; i++)
                if (Input.GetKeyDown(KeyCode.Alpha1 + i) || Input.GetKeyDown(KeyCode.Keypad1 + i)) PlayAll(PawnEmoteCatalog.All[i]);
            if (Input.GetKeyDown(KeyCode.Alpha0) || Input.GetKeyDown(KeyCode.Escape)) StopAll();
            if (Input.GetKeyDown(KeyCode.C)) { far = !far; Frame(); }
        }

        void OnGUI()
        {
            if (!string.IsNullOrEmpty(captureTo)) return;
            if (label == null)
            {
                label = new GUIStyle(GUI.skin.label) { fontSize = 18 };
                button = new GUIStyle(GUI.skin.button) { fontSize = 18, alignment = TextAnchor.MiddleLeft };
            }
            GUILayout.BeginArea(new Rect(16, 16, 300, 400));
            GUILayout.Label("감정표현 무대 (폰)", label);
            for (int i = 0; i < PawnEmoteCatalog.All.Length; i++)
            {
                var info = PawnEmoteCatalog.Of(PawnEmoteCatalog.All[i]);
                if (GUILayout.Button($" {i + 1}  {info.label}{(info.free ? "  (무료)" : "")}", button, GUILayout.Height(36)))
                    PlayAll(PawnEmoteCatalog.All[i]);
            }
            if (GUILayout.Button(" 0  멈추기", button, GUILayout.Height(32))) StopAll();
            if (GUILayout.Button(" C  카메라 가까이 / 멀리", button, GUILayout.Height(32))) { far = !far; Frame(); }
            GUILayout.EndArea();
        }

        // ------------------------------------------------------------------ the batch check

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

            foreach (var id in PawnEmoteCatalog.All)
            {
                var info = PawnEmoteCatalog.Of(id);
                far = false;
                Frame();
                int started = 0;
                foreach (var pawn in pawns)
                    if (PawnEmoteShow.Play(pawn, id))
                    {
                        pawn.GetComponent<PawnEmoteShow>().View = view;
                        started++;
                    }
                report.AppendLine($"{id}: started on {started}/{pawns.Count} pawns (state {pawns[0].State}, grounded {pawns[0].Grounded})");
                var show = pawns[0].GetComponent<PawnEmoteShow>();
                float length = info.loop ? info.length * 2f : info.length;
                int shots = 16, taken = 0, maxEffects = 0;
                int guard = 0;
                while (show != null && taken < shots && guard++ < 600)
                {
                    yield return null;      // never WaitForEndOfFrame: it does not come back in batch mode
                    if (!show.Playing) break;
                    maxEffects = Mathf.Max(maxEffects, show.EffectCount);
                    float want = length * (taken + 0.6f) / shots;
                    if (show.Elapsed >= want)
                    {
                        Shoot(Path.Combine(captureTo, $"{(int)id}_{id}_{taken:00}.png"));
                        taken++;
                    }
                }
                report.AppendLine($"  pictures {taken}/{shots}, most effects at once {maxEffects}, still playing {show != null && show.Playing}");
                StopAll();
                for (int i = 0; i < 30; i++) yield return null;
                int hiddenLeft = 0;
                foreach (var r in pawns[0].GetComponentsInChildren<Renderer>(true))
                    if (r is SkinnedMeshRenderer && !r.enabled) hiddenLeft++;
                report.AppendLine($"  after stop: pawn drawing hidden {hiddenLeft}");
                File.WriteAllText(Path.Combine(captureTo, "emotes.txt"), report.ToString(), Encoding.UTF8);
            }

            // moving ends an emote at once
            PawnEmoteShow.Play(pawns[0], PawnEmoteId.HopDance);
            for (int i = 0; i < 30; i++) yield return null;
            foreach (var rb in pawns[0].bodies) rb.AddForce(Vector3.right * 3.5f, ForceMode.VelocityChange);
            float fastest = 0f;
            for (int i = 0; i < 15; i++)
            {
                yield return null;
                fastest = Mathf.Max(fastest, pawns[0].HorizontalSpeed);
            }
            var moved = pawns[0].GetComponent<PawnEmoteShow>();
            report.AppendLine($"pushed while dancing: still playing {moved != null && moved.Playing} (expect False), " +
                              $"fastest {fastest:F2} m/s, state {pawns[0].State}");
            StopAll();
            for (int i = 0; i < 90; i++) yield return null;
            var closeUps = CloseUps(report);
            while (closeUps.MoveNext()) yield return closeUps.Current;

            report.AppendLine("errors " + CaptureErrors);
            File.WriteAllText(Path.Combine(captureTo, "emotes.txt"), report.ToString(), Encoding.UTF8);
            Application.logMessageReceived -= OnLog;
            Time.captureFramerate = 0;
            CaptureDone = true;
        }

        /// <summary>Pictures of the white pawn's face at chosen moments, to see what the eyes and hands do.</summary>
        IEnumerator CloseUps(StringBuilder report)
        {
            var list = new (PawnEmoteId id, float[] times)[]
            {
                (PawnEmoteId.FistPump, new[] { 0.3f, 0.75f, 2.4f, 3.9f }),
                (PawnEmoteId.HopDance, new[] { 0.3f, 1.4f, 2.1f }),
                (PawnEmoteId.CoverEyes, new[] { 0.15f, 0.7f, 1.25f, 2.1f, 2.85f }),
                (PawnEmoteId.Tantrum, new[] { 2.4f, 4.6f, 4.7f, 4.85f, 5.0f, 5.3f, 5.6f }),
            };
            var pawn = pawns[0];
            foreach (var shot in list)
            {
                for (int i = 0; i < 30; i++) yield return null;
                Vector3 head = pawn.Hips.position + Vector3.up * 0.5f;
                view.transform.position = head + pawn.Facing * 1.55f + Vector3.up * 0.3f;
                view.transform.rotation = Quaternion.LookRotation(head - Vector3.up * 0.12f - view.transform.position, Vector3.up);
                if (!PawnEmoteShow.Play(pawn, shot.id))
                {
                    report.AppendLine($"close-up {shot.id}: could not start (state {pawn.State}, grounded {pawn.Grounded})");
                    continue;
                }
                var show = pawn.GetComponent<PawnEmoteShow>();
                show.View = view;
                int taken = 0, guard = 0;
                while (taken < shot.times.Length && guard++ < 400)
                {
                    yield return null;
                    if (!show.Playing) break;
                    if (show.Elapsed >= shot.times[taken])
                    {
                        Shoot(Path.Combine(captureTo, $"face_{(int)shot.id}_{shot.id}_{taken:00}.png"));
                        taken++;
                    }
                }
                report.AppendLine($"close-up {shot.id}: {taken}/{shot.times.Length}");
                PawnEmoteShow.Stop(pawn);
            }
        }

        void Shoot(string path)
        {
            var rt = RenderTexture.GetTemporary(960, 600, 24, RenderTextureFormat.ARGB32);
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
