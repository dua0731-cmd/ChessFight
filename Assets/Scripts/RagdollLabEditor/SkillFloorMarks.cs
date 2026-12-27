using System;
using System.IO;
using System.Text;
using ChessFight.Game;
using ChessFight.RagdollLab;
using ChessFight.RagdollLab.Editor;
using UnityEditor;
using UnityEngine;

namespace ChessFight.PawnRush.Editor
{
    /// <summary>
    /// R1211: whether the skills' marks show on a carpet. Plays the skill films (PawnRushFxSheet, the shots of -fxShots) in the
    /// skill test scene and draws the very same moment four times: on the bare floor and with a rug of 5 cm lying on it (a
    /// picture without a collider, as the maps' carpets are), each with the marks as they were before R1211
    /// (_SkillFloorLift below 0) and as they are now. For each shot a sheet of the moment that changed most (left to right
    /// bare / rug, top before, bottom now), and in marks.txt how much of the picture the change moved: on the bare floor next to
    /// nothing should, on the rug what the rug had hidden, on the bare floor with a lift of 30 cm (the _deep sheet, bottom right)
    /// how much room is left, and against the same moment on a rug of 4 mm, too thin to hide a mark (the _left sheet, top left),
    /// what is hidden still: next to nothing but what stands up out of the floor. Tools/Run-SkillFloors.ps1 -Job SkillFloorMarks -Shots a,b,c.
    /// </summary>
    [InitializeOnLoad]
    public static class SkillFloorMarks
    {
        const string ActiveKey = "ChessFight.SkillFloorMarks";
        const int W = 960, H = 540, Every = 8;
        const float Rug = 0.05f, Thin = 0.004f, Deep = 0.3f;

        sealed class Moment { public int frame, bare, rug, deep, left, bareFar; public Color32[][] shots; }

        static readonly StringBuilder report = new StringBuilder();
        static Moment bestRug, bestBare, bestDeep, bestLeft;
        static int count, mostFar;
        static string shot = "";
        static GameObject rug;
        static RenderTexture rt;
        static Texture2D read;

        static SkillFloorMarks()
        {
            if (!SessionState.GetBool(ActiveKey, false)) return;
            PawnRushFxSheet.Drawn = Each;
            EditorApplication.playModeStateChanged += c => { if (c == PlayModeStateChange.ExitingPlayMode) End(); };
        }

        static string Folder => Path.Combine("Logs", "SkillFloors");

        public static void RunBatch()
        {
            SessionState.SetBool(ActiveKey, true);
            Directory.CreateDirectory(Folder);
            PawnRushFxSheetBatch.Run();
        }

        static void Each(Camera cam, string dir, int n)
        {
            string name = Path.GetFileName(dir);
            if (name != shot) { Flush(); shot = name; }
            if (n % Every != 0) return;
            if (rug == null)
            {
                rug = GameObject.CreatePrimitive(PrimitiveType.Cube);
                rug.name = "Rug (no collider)";
                UnityEngine.Object.DestroyImmediate(rug.GetComponent<Collider>());
                rug.transform.position = new Vector3(0f, Rug * 0.5f, 9f);
                rug.transform.localScale = new Vector3(44f, Rug, 44f);
                var cloth = LitMaterials.NewLit(new Color(0.42f, 0.05f, 0.06f), 0.1f);
                cloth.SetFloat("_ReceiveShadows", 0f);   // (shadows lie elsewhere on a thicker rug: they would count as moved)
                cloth.EnableKeyword("_RECEIVE_SHADOWS_OFF");
                rug.GetComponent<MeshRenderer>().sharedMaterial = cloth;
                rt = new RenderTexture(W, H, 24);
                read = new Texture2D(W, H, TextureFormat.RGB24, false);
            }
            var m = new Moment { frame = n, shots = new Color32[6][] };
            for (int k = 0; k < 6; k++)
            {
                // 0 1: before, bare | rug; 2 3: now, bare | rug; 4: bare, lifted higher; 5: before, on a rug too thin to hide a mark.
                rug.SetActive((k & 1) != 0);
                float thick = k == 5 ? Thin : Rug;
                rug.transform.position = new Vector3(0f, thick * 0.5f, 9f);
                rug.transform.localScale = new Vector3(44f, thick, 44f);
                Shader.SetGlobalFloat("_SkillFloorLift", k < 2 || k == 5 ? -1f : k < 4 ? 0f : Deep);
                cam.targetTexture = rt;
                cam.Render();
                cam.targetTexture = null;
                RenderTexture.active = rt;
                read.ReadPixels(new Rect(0, 0, W, H), 0, 0);
                RenderTexture.active = null;
                m.shots[k] = read.GetPixels32();
            }
            Shader.SetGlobalFloat("_SkillFloorLift", 0f);
            rug.SetActive(false);
            m.bare = Moved(m.shots[0], m.shots[2], out m.bareFar);
            m.rug = Moved(m.shots[1], m.shots[3], out _);
            m.deep = Moved(m.shots[0], m.shots[4], out _);
            m.left = Moved(m.shots[5], m.shots[3], out _);
            count++;
            mostFar = Mathf.Max(mostFar, m.bareFar);
            if (bestRug == null || m.rug > bestRug.rug) bestRug = m;
            if (bestBare == null || m.bare > bestBare.bare) bestBare = m;
            if (bestDeep == null || m.deep > bestDeep.deep) bestDeep = m;
            if (bestLeft == null || m.left > bestLeft.left) bestLeft = m;
        }

        /// <summary>Pixels a step apart that the eye would see (24 of 255 on any channel), and those far apart (80).</summary>
        static int Moved(Color32[] a, Color32[] b, out int far)
        {
            int n = 0;
            far = 0;
            for (int i = 0; i < a.Length; i++)
            {
                int d = Mathf.Max(Mathf.Abs(a[i].r - b[i].r), Mathf.Max(Mathf.Abs(a[i].g - b[i].g), Mathf.Abs(a[i].b - b[i].b)));
                if (d >= 24) n++;
                if (d >= 80) far++;
            }
            return n;
        }

        static void Flush()
        {
            if (bestRug == null) return;
            report.AppendLine($"{shot,-14} rug: up to {bestRug.rug,6} px came back (f{bestRug.frame}); bare: up to {bestBare.bare,6} px moved, {mostFar,5} far (f{bestBare.frame}); bare at {Deep * 100f:0} cm: {bestDeep.deep,6} (f{bestDeep.frame}); rug against a {Thin * 1000f:0} mm one: {bestLeft.left,6} px (f{bestLeft.frame}); {count} moments");
            Save(bestRug, "rug");
            if (bestBare.bare > 150) Save(bestBare, "bare");
            if (bestDeep.deep > 150) Save(bestDeep, "deep", 3, 4);
            Save(bestLeft, "left", 0, 5);
            bestRug = bestBare = bestDeep = bestLeft = null;
            count = mostFar = 0;
            File.WriteAllText(Path.Combine(Folder, "marks.txt"), report.ToString());
        }

        static void Save(Moment m, string what, int at = -1, int other = 0)
        {
            var sheet = new Texture2D(W * 2, H * 2, TextureFormat.RGB24, false);
            for (int k = 0; k < 4; k++) sheet.SetPixels32((k & 1) * W, k < 2 ? H : 0, W, H, m.shots[k == at ? other : k]);
            File.WriteAllBytes(Path.Combine(Folder, $"{shot}_{what}.jpg"), sheet.EncodeToJPG(88));
            UnityEngine.Object.DestroyImmediate(sheet);
        }

        static void End()
        {
            Flush();
            shot = "";
            File.WriteAllText(Path.Combine(Folder, "marks.txt"), report.ToString());
            SessionState.SetBool(ActiveKey, false);
            PawnRushFxSheet.Drawn = null;
        }
    }
}
