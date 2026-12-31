using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using ChessFight.Network;
using UnityEngine;
#if CF_URP
using UnityEngine.Rendering.Universal;
#endif

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// 2026-12-31 (R1229): what the films of the reworked skills share - the skill test scene's player, a camera of the film's
    /// own, sheets of pictures in time order (four across), the report, a check for broken (NaN) pixels. A film is one of these
    /// with its own <see cref="Run"/>: <see cref="SwordKingFilmProbe"/> (the queen's, SwordQueenFilmProbe, has its own copy of this). Played by
    /// SwordQueenFilmCheck in batch mode on a copy (Tools/Run-SwordQueenFilm.ps1); the HUD is not drawn there.
    /// </summary>
    public abstract class SwordSkillFilm : MonoBehaviour
    {
        protected abstract string Folder { get; }
        public static bool Done { get; protected set; }
        public static int Failures { get; protected set; }

        protected const int TileW = 640, TileH = 360, Across = 4, HighW = 1280, HighH = 720;
        protected const float Frame = 1f / 60f;

        readonly StringBuilder report = new StringBuilder();
        protected readonly List<SfFxEvent> moments = new List<SfFxEvent>();
        protected SwordFightSkillBed bed;
        protected SwordFightPawn me;
        protected Camera shooter;
        protected Texture2D sheet, high, wide;
        protected string folder;

        protected virtual void Start()
        {
            Done = false;
            Failures = 0;
            folder = Path.GetFullPath(Path.Combine(Application.dataPath, "..", Folder));
            Directory.CreateDirectory(folder);
            foreach (var old in Directory.GetFiles(folder, "*.png")) File.Delete(old);
            SwordFightSkills.Fx += moments.Add;
            Time.captureDeltaTime = Frame;
            running.Push(Run());
        }

        protected virtual void OnDestroy()
        {
            SwordFightSkills.Fx -= moments.Add;
            if (SwordFightSkillFx.ViewOverride == shooter) SwordFightSkillFx.ViewOverride = null;
            Time.captureDeltaTime = 0f;
            foreach (var t in new[] { sheet, high, wide }) if (t != null) Destroy(t);
        }

        readonly Stack<IEnumerator> running = new Stack<IEnumerator>();

        /// <summary>The film goes on at the very end of the frame, after the effects have placed what this frame's moments
        /// started, as the game's own picture is taken (a coroutine would film before them).</summary>
        void LateUpdate()
        {
            while (running.Count > 0)
            {
                var now = running.Peek();
                if (!now.MoveNext()) { running.Pop(); continue; }
                if (now.Current is IEnumerator inner) { running.Push(inner); continue; }
                return;
            }
        }

        protected abstract IEnumerator Run();

        /// <summary>The scene is there, its player ready, the cameras made.</summary>
        protected IEnumerator Begin(string what)
        {
            Line("# R1229 film: " + what + " (" + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + ")");
            float until = Time.realtimeSinceStartup + 40f;
            while ((bed = FindFirstObjectByType<SwordFightSkillBed>()) == null || bed.Local == null || bed.Local.Skills == null || bed.Game.CameraRig == null)
            {
                if (Time.realtimeSinceStartup > until) { Fail("the skill test scene never started"); yield break; }
                yield return null;
            }
            yield return Frames(60);
            MakeShooter();
            high = new Texture2D(HighW, HighH, TextureFormat.RGBA32, false);
            wide = new Texture2D(TileW, TileH, TextureFormat.RGBAHalf, false, true);
        }

        // ---------------------------------------------------------------- the cameras

        /// <summary>As its player sees it: the scene's own camera.</summary>
        protected void Player()
        {
            var cam = bed.Game.CameraRig.Cam;
            shooter.transform.SetPositionAndRotation(cam.transform.position, cam.transform.rotation);
            shooter.fieldOfView = cam.fieldOfView;
        }

        protected void Look(Vector3 eye, Vector3 at, float fov)
        {
            shooter.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(at - eye));
            shooter.fieldOfView = fov;
        }

        protected void MakeShooter()
        {
            var main = bed.Game.CameraRig.Cam;
            shooter = new GameObject("R1229 queen film camera").AddComponent<Camera>();
            shooter.CopyFrom(main);
            shooter.enabled = false;
            shooter.targetTexture = null;
            shooter.allowHDR = true;
#if CF_URP
            var data = shooter.GetUniversalAdditionalCameraData();
            var from = main.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = true;
            data.volumeLayerMask = from.volumeLayerMask;
            data.antialiasing = from.antialiasing;
            data.renderShadows = from.renderShadows;
#endif
        }

        protected void Shoot()
        {
            var rt = RenderTexture.GetTemporary(HighW, HighH, 24, RenderTextureFormat.ARGB32);
            shooter.targetTexture = rt;
            shooter.Render();
            Take(rt, high);
            shooter.targetTexture = null;
            RenderTexture.ReleaseTemporary(rt);
        }

        /// <summary>Pixels that are no number in the world's picture before its bloom (which spreads one over the screen).</summary>
        protected int Broken()
        {
            var rt = RenderTexture.GetTemporary(TileW, TileH, 24, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear);
#if CF_URP
            var data = shooter.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = false;
#endif
            shooter.targetTexture = rt;
            shooter.Render();
            Take(rt, wide);
            shooter.targetTexture = null;
#if CF_URP
            data.renderPostProcessing = true;
#endif
            RenderTexture.ReleaseTemporary(rt);
            int n = 0;
            var raw = wide.GetRawTextureData<ushort>();
            for (int i = 0; i < raw.Length; i++) if ((raw[i] & 0x7C00) == 0x7C00) n++;
            return n;
        }

        protected static void Take(RenderTexture from, Texture2D into)
        {
            var was = RenderTexture.active;
            RenderTexture.active = from;
            into.ReadPixels(new Rect(0, 0, into.width, into.height), 0, 0, false);
            into.Apply(false);
            RenderTexture.active = was;
        }

        // ---------------------------------------------------------------- the sheets

        protected void NewSheet(int shots)
        {
            if (sheet != null) Destroy(sheet);
            sheet = new Texture2D(TileW * Across, TileH * Mathf.CeilToInt(shots / (float)Across), TextureFormat.RGB24, false);
            sheet.SetPixels32(new Color32[sheet.width * sheet.height]);
        }

        /// <summary>The large picture, halved, onto the sheet.</summary>
        protected void Tile(int slot)
        {
            var from = high.GetPixels32();
            var tile = new Color32[TileW * TileH];
            for (int y = 0; y < TileH; y++)
                for (int x = 0; x < TileW; x++)
                {
                    int i = y * 2 * HighW + x * 2;
                    Color32 a = from[i], b = from[i + 1], c = from[i + HighW], d = from[i + HighW + 1];
                    tile[y * TileW + x] = new Color32((byte)((a.r + b.r + c.r + d.r) / 4), (byte)((a.g + b.g + c.g + d.g) / 4), (byte)((a.b + b.b + c.b + d.b) / 4), 255);
                }
            int rows = sheet.height / TileH;
            sheet.SetPixels32(slot % Across * TileW, (rows - 1 - slot / Across) * TileH, TileW, TileH, tile);
        }

        protected void SaveSheet(string name) => File.WriteAllBytes(Path.Combine(folder, name + ".png"), sheet.EncodeToPNG());

        /// <summary>The picture just taken, large.</summary>
        protected void Keep(string name) => File.WriteAllBytes(Path.Combine(folder, name + ".png"), high.EncodeToPNG());

        // ---------------------------------------------------------------- small helpers

        protected static IEnumerator Frames(int n) { for (int i = 0; i < n; i++) yield return null; }

        protected void Check(bool ok, string what)
        {
            if (!ok) Failures++;
            Line((ok ? "OK   " : "FAIL ") + what);
        }

        protected void Fail(string what, bool ends = true)
        {
            Failures++;
            Line("FAIL " + what);
            if (ends) Finish();
        }

        protected void Line(string text)
        {
            report.AppendLine(text);
            Debug.Log("[" + Path.GetFileName(folder) + "] " + text);
        }

        protected void Finish()
        {
            if (Done) return;
            Line($"\nRESULT {Failures} failed. Sheets: {folder}");
            try { File.WriteAllText(Path.Combine(folder, "report.txt"), report.ToString(), new UTF8Encoding(false)); }
            catch (Exception e) { Debug.LogError("[" + Path.GetFileName(folder) + "] report not written: " + e.Message); }
            Done = true;
        }
    }
}
