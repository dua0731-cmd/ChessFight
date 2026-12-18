using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using ChessFight.Network;
using UnityEngine;
#if CF_URP
using UnityEngine.Rendering.Universal;
#endif

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// R1114 (user 12-18: "지금 보다 훨씬 멋있게 이펙트랑 vfx 만들어봐"): films the charged cut's pictures in the match scene
    /// (SwordChargeFilmCheck plays it alone, in batch mode on the test copy: Tools/Run-SwordChargeFilm.ps1). An ally bot,
    /// driven here (Scripted, so the match does not still it), charges each piece's cut with the right click held past
    /// level 2 and lets it go at an enemy dummy standing in its way; sixteen frames a piece - six of the charge, close, and
    /// ten of the cut, wider - go on one sheet, Logs/SwordChargeFilm/&lt;piece&gt;.png (four across, in time order, left to
    /// right and down). Pictures only: it checks nothing but that the charge and its moments happened. Through the game's
    /// own post-processing (the match camera's), so the bloom is the game's.
    /// </summary>
    [DefaultExecutionOrder(30000)]
    public sealed class SwordChargeFilmProbe : MonoBehaviour
    {
        public const string Folder = "Logs/SwordChargeFilm";
        public static bool Done { get; private set; }
        public static int Failures { get; private set; }

        const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;
        static readonly FieldInfo RulesField = typeof(SwordFightMatch).GetField("rules", Hidden);

        static readonly PieceKind[] Pieces = { PieceKind.Rook, PieceKind.Queen, PieceKind.Knight, PieceKind.King, PieceKind.Bishop, PieceKind.Pawn };
        /// <summary>When the right click is let go (s after it was pressed): past level 2 (1.0 s).</summary>
        const float ReleaseAt = 1.3f;
        /// <summary>The frames' times (s after the press): six of the charge, then ten of the cut.</summary>
        static readonly float[] Times =
        {
            .12f, .3f, .52f, .75f, 1.06f, 1.25f,
            ReleaseAt + .06f, ReleaseAt + .1f, ReleaseAt + .14f, ReleaseAt + .18f, ReleaseAt + .23f,
            ReleaseAt + .3f, ReleaseAt + .38f, ReleaseAt + .5f, ReleaseAt + .65f, ReleaseAt + .9f,
        };
        const int TileW = 480, TileH = 270, Across = 4;

        readonly StringBuilder report = new StringBuilder();
        readonly List<SfFxEvent> moments = new List<SfFxEvent>();
        SwordFightGame game;
        SwordFightPawn charger, target, me, other;
        Camera shooter;
        Texture2D sheet;
        string folder;
        float top, pressedAt = -1f;
        bool holding;
        int nextShot;
        Vector3 spot;

        void Start()
        {
            Done = false;
            Failures = 0;
            folder = Path.GetFullPath(Path.Combine(Application.dataPath, "..", Folder));
            Directory.CreateDirectory(folder);
            foreach (var old in Directory.GetFiles(folder, "*.png")) File.Delete(old);
            SwordFightSkills.Fx += OnFx;
            StartCoroutine(Run());
        }

        void OnDestroy()
        {
            SwordFightSkills.Fx -= OnFx;
            if (sheet != null) Destroy(sheet);
        }

        void OnFx(SfFxEvent e) => moments.Add(e);

        void FixedUpdate()
        {
            if (charger == null || pressedAt < 0f) return;
            charger.SetInput(new PawnInput { aim = Vector3.forward, ability2 = true, grab = holding });
        }

        void LateUpdate()
        {
            if (pressedAt < 0f || sheet == null || nextShot >= Times.Length) return;
            if (Time.time - pressedAt < Times[nextShot]) return;
            Shoot(nextShot, nextShot < 6);
            // What is showing, in the report: at full charge and in the middle of the cut.
            if (nextShot == 4 || nextShot == 9) ListParts(nextShot == 4 ? "full charge" : "the cut");
            nextShot++;
        }

        /// <summary>The charge's parts under its kit now (SwordFightPawn.ChargeRoot): each by name, a spray with its live
        /// particles, a mesh part marked when it is not drawn.</summary>
        void ListParts(string when)
        {
            var root = SwordFightPawn.ChargeRoot;
            if (root == null) { Line("  no charge parts at " + when); return; }
            var text = new StringBuilder("  parts at " + when + ":");
            foreach (Transform t in root)
            {
                text.Append(" | ").Append(t.name.StartsWith("Charge ") ? t.name.Substring(7) : t.name);
                if (!t.gameObject.activeInHierarchy) { text.Append(" (off)"); continue; }
                var ps = t.GetComponent<ParticleSystem>();
                if (ps != null) { text.Append(" ").Append(ps.particleCount); continue; }
                var r = t.GetComponent<Renderer>();
                if (r != null && !r.enabled) text.Append(" (hidden)");
            }
            Line(text.ToString());
        }

        IEnumerator Run()
        {
            Line("# R1114 charged cut film (" + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + ")");
            float until = Time.realtimeSinceStartup + 40f;
            while ((game = FindFirstObjectByType<SwordFightGame>()) == null || game.Match == null || game.Local == null || game.Fighters.Count < 4)
            {
                if (Time.realtimeSinceStartup > until) { Fail("the match scene never started with four fighters"); yield break; }
                yield return null;
            }
            if (!SwordReworkNow.Has(SwordFeature.Charge))
            {
                Line("Version " + game.Match.Variant + " has no charged cut: Final for the film.");
                game.Match.SetVariant(SwordVariant.Final);
                game.ResetRound();
                yield return null;
            }
            me = game.Local;
            foreach (var f in game.Fighters.Values)
            {
                if (f == null || f == me) continue;
                if (f.Pawn.Team == me.Pawn.Team) { if (charger == null) charger = f; }
                else if (target == null) target = f;
                else if (other == null) other = f;
            }
            if (charger == null || target == null) { Fail("an ally to charge and an enemy to cut"); yield break; }
            // Driven here, all three: the bots' own play (SwordReworkBot) would walk the dummies into the charge.
            charger.Scripted = true;
            target.Scripted = true;
            if (other != null) other.Scripted = true;
            until = Time.realtimeSinceStartup + 40f;
            while (!(RulesField != null && RulesField.GetValue(game.Match) is SwordMatchRules rules && rules.Phase == SwordPhase.Playing) || SwordFightGame.InputLocked)
            {
                if (Time.realtimeSinceStartup > until) { Fail("the match never reached play"); yield break; }
                yield return null;
            }
            var floor = SwordFightEdgeFloor.Current;
            top = floor != null && floor.Found ? floor.Top : 0f;
            Line($"Playing ({game.Match.Variant}, charge {(SwordReworkNow.Has(SwordFeature.Charge) ? "on" : "OFF")}). Floor top {top:0.00} m. "
                 + $"Charger {charger.Pawn.DisplayName} (team {charger.Pawn.Team}), target {target.Pawn.DisplayName}.");
            MakeShooter();
            sheet = new Texture2D(TileW * Across, TileH * ((Times.Length + Across - 1) / Across), TextureFormat.RGB24, false);

            foreach (var piece in Pieces)
            {
                game.PieceRequest?.Invoke(charger.Id, piece);
                yield return Wait(.4f);
                bool ring = piece == PieceKind.Knight || piece == PieceKind.King;
                spot = new Vector3(0f, top, -1.5f);
                Place(charger, spot, Vector3.forward);
                Place(target, ring ? new Vector3(1.7f, top, -.9f) : new Vector3(.35f, top, 1.4f), ring ? Vector3.left : Vector3.back);
                Place(me, new Vector3(-7f, top, -7f), Vector3.forward);
                if (other != null) Place(other, new Vector3(7f, top, 7f), Vector3.back);
                yield return Wait(.9f);
                moments.Clear();
                Clear(sheet);
                nextShot = 0;
                holding = true;
                pressedAt = Time.time;
                while (Time.time - pressedAt < ReleaseAt) yield return null;
                holding = false;
                while (nextShot < Times.Length) yield return null;
                pressedAt = -1f;
                charger.SetInput(new PawnInput { aim = Vector3.forward, ability2 = true });
                string file = Path.Combine(folder, piece + ".png");
                File.WriteAllBytes(file, sheet.EncodeToPNG());
                int levels = moments.FindAll(m => m.kind == SfFxKind.ChargeLevel && m.by != null && m.by.Fighter == charger).Count;
                var release = moments.Find(m => m.kind == SfFxKind.ChargeRelease && m.by != null && m.by.Fighter == charger);
                int hits = moments.FindAll(m => m.kind == SfFxKind.ChargedHit && m.by != null && m.by.Fighter == charger).Count;
                bool ok = levels >= 2 && release.by != null && release.order >= 2;
                if (!ok) Failures++;
                Line($"{(ok ? "OK  " : "FAIL")} {piece}: levels {levels}, release level {(release.by != null ? release.order : -1)}, charged hits {hits} -> {file}");
                yield return Wait(.8f);
            }
            Finish();
        }

        void Place(SwordFightPawn f, Vector3 at, Vector3 facing)
        {
            f.Respawn(at, facing, true);
            f.EndProtection();
            if (f.Scripted) f.SetInput(new PawnInput { aim = facing, ability2 = true });
        }

        static IEnumerator Wait(float seconds)
        {
            float until = Time.time + seconds;
            while (Time.time < until) yield return new WaitForFixedUpdate();
        }

        void MakeShooter()
        {
            var main = Camera.main;
            shooter = new GameObject("R1114 charge film camera").AddComponent<Camera>();
            if (main != null) shooter.CopyFrom(main);
            shooter.enabled = false;
            shooter.targetTexture = null;
            shooter.allowHDR = true;
            shooter.nearClipPlane = .05f;
            shooter.farClipPlane = 200f;
#if CF_URP
            var data = shooter.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = true;
            if (main != null)
            {
                var from = main.GetUniversalAdditionalCameraData();
                data.volumeLayerMask = from.volumeLayerMask;
                data.antialiasing = from.antialiasing;
                data.renderShadows = from.renderShadows;
            }
#endif
        }

        /// <summary>Frame <paramref name="slot"/> of the sheet: the charge close (from behind the sword side, a little up),
        /// the cut wider (from further back and higher, the whole of its reach in view).</summary>
        void Shoot(int slot, bool close)
        {
            if (shooter == null) return;
            Vector3 eye = close ? spot + new Vector3(1.9f, 1.9f, -2.6f) : spot + new Vector3(-2.2f, 3f, -3.9f);
            Vector3 look = close ? spot + new Vector3(0f, 1.05f, .25f) : spot + new Vector3(0f, .55f, 1.4f);
            shooter.fieldOfView = close ? 42f : 52f;
            shooter.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(look - eye));
            var rt = RenderTexture.GetTemporary(TileW, TileH, 24, RenderTextureFormat.ARGB32);
            var was = RenderTexture.active;
            try
            {
                shooter.targetTexture = rt;
                shooter.Render();
                RenderTexture.active = rt;
                int x = slot % Across, y = slot / Across, rows = sheet.height / TileH;
                // Into the sheet's own pixels only (EncodeToPNG reads those): no upload back to the graphics card a frame.
                sheet.ReadPixels(new Rect(0, 0, TileW, TileH), x * TileW, (rows - 1 - y) * TileH, false);
            }
            catch (Exception e) { Line("(frame " + slot + " not taken: " + e.Message + ")"); }
            finally
            {
                shooter.targetTexture = null;
                RenderTexture.active = was;
                RenderTexture.ReleaseTemporary(rt);
            }
        }

        static void Clear(Texture2D t)
        {
            var black = new Color32[t.width * t.height];
            t.SetPixels32(black);
        }

        void Fail(string what)
        {
            Failures++;
            Line("FAIL " + what);
            Finish();
        }

        void Line(string text)
        {
            report.AppendLine(text);
            Debug.Log("[SwordChargeFilm] " + text);
        }

        void Finish()
        {
            Line($"\nRESULT {Failures} failed. Sheets: {folder}");
            try { File.WriteAllText(Path.Combine(folder, "report.txt"), report.ToString(), new UTF8Encoding(false)); }
            catch (Exception e) { Debug.LogError("[SwordChargeFilm] report not written: " + e.Message); }
            Done = true;
        }
    }
}
