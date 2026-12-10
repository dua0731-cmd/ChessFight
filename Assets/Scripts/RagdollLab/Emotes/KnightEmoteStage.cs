using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.Rendering;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// The knight emote stage (R947, ChessFight > Development > Emote Stage (Knight)): a white and a black knight standing on
    /// a plain floor, playing the five knight emotes on keys 1 - 5 (0 stops, C moves the camera in or out, V turns the
    /// view to the side). With <see cref="captureTo"/> set it plays them all on its own and saves pictures.
    /// </summary>
    public sealed class KnightEmoteStage : MonoBehaviour
    {
        public RagdollPawn pawnPrefab;
        public RagdollTuning tuning;
        public Material white, black;
        public string captureTo;

        public static bool CaptureDone { get; private set; }
        public static int CaptureErrors { get; private set; }

        readonly List<RagdollPawn> pawns = new List<RagdollPawn>();
        Camera view;
        bool far, side;
        GUIStyle label, button;

        void Start()
        {
            BuildStage();
            Spawn(new Vector3(-1.5f, 0f, 0f), white, ChessFight.Gameplay.Teams.White);
            Spawn(new Vector3(1.5f, 0f, 0f), black, ChessFight.Gameplay.Teams.Black);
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
            Vector3 aim = new Vector3(0f, 1.0f, 0f);
            Vector3 at = far ? new Vector3(0f, 5f, 12f) : new Vector3(0f, 2.1f, 6.4f);
            if (side) at = Quaternion.Euler(0f, 35f, 0f) * at;
            view.transform.position = at;
            view.transform.rotation = Quaternion.LookRotation(aim - at, Vector3.up);
        }

        void Spawn(Vector3 ground, Material material, int team)
        {
            var pawn = Instantiate(pawnPrefab, ground + Vector3.up * 0.02f, Quaternion.LookRotation(Vector3.forward, Vector3.up));
            pawn.name = "Emote knight " + pawns.Count;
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
            // the rigs' own Start runs first, then the pawns become knights (the model, and the black set for black)
            yield return null;
            yield return null;
            foreach (var pawn in pawns) pawn.SetPiece(ChessFight.Network.PieceKind.Knight);
            if (!string.IsNullOrEmpty(captureTo)) yield return Capture();
        }

        void PlayAll(KnightEmoteId id)
        {
            foreach (var pawn in pawns)
                if (KnightEmoteShow.Play(pawn, id))
                    pawn.GetComponent<KnightEmoteShow>().View = view;
        }

        void StopAll()
        {
            foreach (var pawn in pawns) KnightEmoteShow.Stop(pawn);
        }

        void Update()
        {
            if (!string.IsNullOrEmpty(captureTo)) return;
            for (int i = 0; i < KnightEmoteCatalog.All.Length; i++)
                if (Input.GetKeyDown(KeyCode.Alpha1 + i) || Input.GetKeyDown(KeyCode.Keypad1 + i)) PlayAll(KnightEmoteCatalog.All[i]);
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
            GUILayout.Label("감정표현 무대 (나이트)", label);
            for (int i = 0; i < KnightEmoteCatalog.All.Length; i++)
            {
                var info = KnightEmoteCatalog.Of(KnightEmoteCatalog.All[i]);
                if (GUILayout.Button($" {i + 1}  {info.label}{(info.free ? "  (무료)" : "")}", button, GUILayout.Height(36)))
                    PlayAll(KnightEmoteCatalog.All[i]);
            }
            if (GUILayout.Button(" 0  멈추기", button, GUILayout.Height(32))) StopAll();
            if (GUILayout.Button(" C  카메라 가까이 / 멀리", button, GUILayout.Height(32))) { far = !far; Frame(); }
            if (GUILayout.Button(" V  비스듬히 / 정면", button, GUILayout.Height(32))) { side = !side; Frame(); }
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

            side = false;
            Frame();
            Shoot(Path.Combine(captureTo, "0_standing.png"));
            foreach (var id in KnightEmoteCatalog.All)
            {
                var info = KnightEmoteCatalog.Of(id);
                int started = 0;
                foreach (var pawn in pawns)
                    if (KnightEmoteShow.Play(pawn, id))
                    {
                        pawn.GetComponent<KnightEmoteShow>().View = view;
                        started++;
                    }
                report.AppendLine($"{id}: started on {started}/{pawns.Count} knights (piece {pawns[0].Piece}, state {pawns[0].State}, grounded {pawns[0].Grounded})");
                var show = pawns[0].GetComponent<KnightEmoteShow>();
                // the dance: the opening and three rounds, so the loop's seam is in the pictures
                float length = info.loop ? info.open + info.length * 3f : info.length;
                int shots = info.loop ? 30 : 24, taken = 0, maxEffects = 0;
                int guard = 0;
                while (show != null && taken < shots && guard++ < 900)
                {
                    yield return null;              // end-of-frame never comes in batch mode
                    if (!show.Playing) break;
                    maxEffects = Mathf.Max(maxEffects, show.EffectCount);
                    float want = length * (taken + 0.6f) / shots;
                    if (show.Elapsed >= want)
                    {
                        Shoot(Path.Combine(captureTo, $"{(int)id + 1}_{id}_{taken:00}.png"));
                        taken++;
                    }
                }
                report.AppendLine($"  pictures {taken}/{shots}, most effects at once {maxEffects}, still playing {show != null && show.Playing}");
                StopAll();
                for (int i = 0; i < 45; i++) yield return null;
                int hiddenLeft = 0;
                foreach (var r in pawns[0].GetComponentsInChildren<Renderer>(true))
                    if (r is SkinnedMeshRenderer && !r.enabled) hiddenLeft++;
                report.AppendLine($"  after stop: knight drawing hidden {hiddenLeft}");
            }

            // moving ends an emote at once
            KnightEmoteShow.Play(pawns[0], KnightEmoteId.Dance);
            for (int i = 0; i < 30; i++) yield return null;
            foreach (var rb in pawns[0].bodies) rb.AddForce(Vector3.right * 4f, ForceMode.VelocityChange);     // the whole knight
            for (int i = 0; i < 15; i++) yield return null;
            var moved = pawns[0].GetComponent<KnightEmoteShow>();
            report.AppendLine($"pushed while dancing: still playing {moved != null && moved.Playing} (expect False)");

            report.AppendLine("errors " + CaptureErrors);
            File.WriteAllText(Path.Combine(captureTo, "emotes.txt"), report.ToString(), Encoding.UTF8);
            Application.logMessageReceived -= OnLog;
            Time.captureFramerate = 0;
            CaptureDone = true;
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
