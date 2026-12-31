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
    /// 2026-12-31 (R1229): films the king's 왕명 and the queen's 장미 사슬검 of the reworked version in the match scene
    /// (SwordThirdFilmCheck plays it alone, in batch mode on the test copy: Tools/Run-SwordThirdFilm.ps1). An ally, driven
    /// here (Scripted, so the match does not still it), uses the skill on enemies that stand still; twenty moments a skill go
    /// on two sheets, Logs/SwordThirdFilm/&lt;skill&gt;_player.png (from behind it, as its player sees it) and
    /// &lt;skill&gt;_side.png, four across, in time order. It also measures: where the king's sword came down against where the
    /// splits run from, whether each enemy lies on its front while he holds it, that an enemy gets up again after he is
    /// struck out of it, and where the queen's chain leaves the one it brought. Not a play test, not online.
    /// </summary>
    [DefaultExecutionOrder(30000)]
    public sealed class SwordThirdFilmProbe : MonoBehaviour
    {
        public const string Folder = "Logs/SwordThirdFilm";
        public static bool Done { get; private set; }
        public static int Failures { get; private set; }

        static readonly FieldInfo RulesField = typeof(SwordFightMatch).GetField("rules", BindingFlags.Instance | BindingFlags.NonPublic);

        /// <summary>The frames' times (s after the press).</summary>
        static readonly float[] King =
        {
            .15f, .34f, .46f, .52f, .57f, .64f, .74f, .88f, 1.02f, 1.2f,
            1.38f, 1.5f, 1.6f, 1.67f, 1.74f, 1.86f, 1.94f, 2.04f, 2.2f, 2.55f,
        };
        static readonly float[] Queen =
        {
            .12f, .26f, .34f, .42f, .5f, .58f, .63f, .68f, .74f, .8f,
            .87f, .94f, 1.01f, 1.08f, 1.15f, 1.22f, 1.29f, 1.4f, 1.62f, 2f,
        };
        const int TileW = 480, TileH = 270, Across = 4;

        readonly StringBuilder report = new StringBuilder();
        readonly List<SwordFightPawn> foes = new List<SwordFightPawn>();
        readonly List<SfFxEvent> moments = new List<SfFxEvent>();
        SwordFightGame game;
        SwordFightPawn hero, me;
        Camera shooter;
        Texture2D player, side;
        string folder;
        float top, pressedAt = -1f;
        float[] times;
        int next;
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
            if (player != null) Destroy(player);
            if (side != null) Destroy(side);
        }

        void OnFx(SfFxEvent e)
        {
            moments.Add(e);
            if (e.by == null || e.by.Fighter != hero) return;
            if (e.kind == SfFxKind.KingDecreeStrike)
            {
                Vector3 off = hero.BladeTip - e.at;
                Line($"  the sword struck: its tip {new Vector2(off.x, off.z).magnitude:0.00} m from where the splits run from ({off.x:0.00}, {off.z:0.00}), {hero.BladeTip.y - top:0.00} m over the floor");
            }
        }

        void FixedUpdate()
        {
            if (hero != null) hero.SetInput(new PawnInput { aim = Vector3.forward, ability2 = true });
            foreach (var f in foes) if (f != null) f.SetInput(new PawnInput { aim = Vector3.back, ability2 = true });
        }

        void LateUpdate()
        {
            if (pressedAt < 0f || times == null || next >= times.Length || Time.time - pressedAt < times[next]) return;
            Vector3 mid = spot + new Vector3(0f, 0f, times == Queen ? 2.4f : .3f);
            Shoot(player, next, spot + new Vector3(.55f, 2.35f, -3.6f), mid + new Vector3(0f, .55f, .6f), 58f);
            if (times == Queen) Shoot(side, next, mid + new Vector3(-3.9f, 1.7f, -.5f), mid + new Vector3(0f, .5f, .1f), 50f);
            else Shoot(side, next, mid + new Vector3(-3.7f, 2.2f, 2.9f), mid + new Vector3(0f, .35f, .1f), 50f);
            next++;
        }

        IEnumerator Run()
        {
            Line("# R1229 third skills film (" + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + ")");
            float until = Time.realtimeSinceStartup + 40f;
            while ((game = FindFirstObjectByType<SwordFightGame>()) == null || game.Match == null || game.Local == null || game.Fighters.Count < 4)
            {
                if (Time.realtimeSinceStartup > until) { Fail("the match scene never started with four fighters"); yield break; }
                yield return null;
            }
            game.Match.SetVariant(SwordVariant.Trio);
            game.ResetRound();
            yield return null;
            me = game.Local;
            foreach (var f in game.Fighters.Values)
            {
                if (f == null || f == me) continue;
                if (f.Pawn.Team == me.Pawn.Team) { if (hero == null) hero = f; }
                else foes.Add(f);
                f.Scripted = true;
            }
            if (hero == null || foes.Count == 0) { Fail("an ally to use it and an enemy to take it"); yield break; }
            until = Time.realtimeSinceStartup + 40f;
            while (!(RulesField != null && RulesField.GetValue(game.Match) is SwordMatchRules rules && rules.Phase == SwordPhase.Playing) || SwordFightGame.InputLocked)
            {
                if (Time.realtimeSinceStartup > until) { Fail("the match never reached play"); yield break; }
                yield return null;
            }
            var floor = SwordFightEdgeFloor.Current;
            top = floor != null && floor.Found ? floor.Top : 0f;
            Line($"Playing ({game.Match.Variant}, third skills {(SwordReworkNow.Has(SwordFeature.Third) ? "on" : "OFF")}). Floor top {top:0.00} m, {foes.Count} enemies.");
            if (!SwordReworkNow.Has(SwordFeature.Third)) { Fail("the version has no third skills"); yield break; }
            MakeShooter();
            player = Sheet();
            side = Sheet();

            // ---------------- the king
            yield return Ready(PieceKind.King, new Vector3(0f, top, -1f), new[] { new Vector3(-.35f, 0f, 1.9f), new Vector3(1.75f, 0f, .7f), new Vector3(-1.6f, 0f, -.7f), new Vector3(.5f, 0f, 2.75f) });
            yield return Film(King, "king", KingCheck());
            int downs = Count(SfFxKind.KingDecreeDown), cut = Count(SfFxKind.KingDecreeHit);
            Check(Count(SfFxKind.KingDecreeStrike) == 1 && Count(SfFxKind.KingDecreePlant) == 1 && Count(SfFxKind.KingDecreeSpin) == 1, "왕명: struck, driven in, turned - once each");
            Check(downs == Mathf.Min(4, foes.Count), $"왕명: brought down {downs} of the {Mathf.Min(4, foes.Count)} in the circle");
            Check(cut >= 1, $"왕명: the turn threw {cut}");

            // ---------------- the king, struck while he holds them down
            yield return Ready(PieceKind.King, new Vector3(0f, top, -1f), new[] { new Vector3(-.35f, 0f, 1.7f), new Vector3(1.6f, 0f, .7f) });
            moments.Clear();
            hero.Skills.PressThird();
            while (Count(SfFxKind.KingDecreeDown) < Mathf.Min(2, foes.Count) && Time.time < until + 200f && hero.Skills.ThirdStage != SfThird.None) yield return new WaitForFixedUpdate();
            SwordFightPawn.Down(hero.Pawn, Vector3.back * 4f, .65f, 0f, true, default, null);
            float struck = Time.time;
            yield return Wait(.1f);
            Check(hero.Skills.ThirdStage == SfThird.None, "왕명: a blow on him ends it");
            float up = -1f;
            while (Time.time - struck < 3f)
            {
                bool all = true;
                for (int i = 0; i < Mathf.Min(2, foes.Count); i++) all &= foes[i].Pawn.State == PawnState.Active;
                if (all) { up = Time.time - struck; break; }
                yield return new WaitForFixedUpdate();
            }
            Check(up > 0f && Count(SfFxKind.KingDecreePlant) == 0, $"왕명: called off, the ones it held were on their feet {up:0.00} s later");

            // ---------------- the queen
            yield return Ready(PieceKind.Queen, new Vector3(0f, top, -2.6f), new[] { new Vector3(.12f, 0f, 5f), new Vector3(3f, 0f, 4.2f) });
            yield return Film(Queen, "queen", QueenCheck());
            Check(Count(SfFxKind.QueenChainCatch) == 1 && Count(SfFxKind.QueenChainHit) == 1, "장미 사슬검: caught one and floored it before her");

            // ---------------- the queen, missing
            yield return Ready(PieceKind.Queen, new Vector3(0f, top, -2.6f), new[] { new Vector3(2.2f, 0f, 4f), new Vector3(3f, 0f, 5f) });
            yield return Film(Queen, "queen_miss", null);
            Check(Count(SfFxKind.QueenChainMiss) == 1 && Count(SfFxKind.QueenChainCatch) == 0, "장미 사슬검: a miss catches no one");
            Finish();
        }

        int Count(SfFxKind kind) => moments.FindAll(m => m.kind == kind && m.by != null && m.by.Fighter == hero).Count;

        IEnumerator Ready(PieceKind piece, Vector3 at, Vector3[] enemies)
        {
            game.PieceRequest?.Invoke(hero.Id, piece);
            yield return Wait(.4f);
            spot = at;
            Place(hero, spot, Vector3.forward);
            for (int i = 0; i < foes.Count; i++)
                Place(foes[i], i < enemies.Length ? spot + enemies[i] : new Vector3(7f - i, top, 8f), Vector3.back);
            Place(me, new Vector3(-8f, top, -8f), Vector3.forward);
            yield return Wait(.9f);
            foreach (var f in foes) f.EndProtection();
        }

        IEnumerator Film(float[] when, string name, IEnumerator check)
        {
            moments.Clear();
            Clear(player);
            Clear(side);
            next = 0;
            times = when;
            pressedAt = Time.time;
            Line(name + ":");
            hero.Skills.PressThird();
            if (check != null) StartCoroutine(check);
            float until = Time.time + 6f;
            while (next < times.Length && Time.time < until) yield return null;
            pressedAt = -1f;
            File.WriteAllBytes(Path.Combine(folder, name + "_player.png"), player.EncodeToPNG());
            File.WriteAllBytes(Path.Combine(folder, name + "_side.png"), side.EncodeToPNG());
            yield return Wait(1f);
        }

        /// <summary>Just before the sword goes in again, and before the turn: how each enemy in the circle lies.</summary>
        IEnumerator KingCheck()
        {
            var T = SwordFightSkills.Third;
            foreach (float at in new[] { T.kingSplit + .2f, T.KingPlantAt, T.KingSpinAt - .04f })
            {
                float when = pressedAt + T.kingWindup + at;
                while (Time.time < when) yield return new WaitForFixedUpdate();
                for (int i = 0; i < Mathf.Min(4, foes.Count); i++)
                {
                    var p = foes[i].Pawn;
                    float front = -Vector3.Dot(p.bodies[0].rotation * Vector3.forward, Vector3.up), chest = -Vector3.Dot(p.bodies[1].rotation * Vector3.forward, Vector3.up);
                    Vector3 toKing = hero.Pawn.Hips.position - p.Hips.position;
                    toKing.y = 0f;
                    float head = Vector3.Dot((p.bodies[0].rotation * Vector3.up), toKing.normalized);
                    bool flat = p.State == PawnState.Ragdoll && front > .7f && p.Hips.position.y - top < .5f;
                    string line = $"  {at:0.00} s after the blow, enemy {i + 1}: {p.State}, face down {front:0.00} (chest {chest:0.00}), head toward him {head:0.00}, hips {p.Hips.position.y - top:0.00} m up";
                    if (at > T.kingSplit + .3f) Check(flat, line.TrimStart()); else Line(line);
                }
            }
        }

        IEnumerator QueenCheck()
        {
            RagdollPawn held = null;
            float turned = 0f, was = 0f, highest = 0f, fastest = 0f;
            float until = Time.time + 3f;
            while (Time.time < until && Count(SfFxKind.QueenChainHit) == 0)
            {
                if (hero.Skills.ThirdTarget != null && hero.Skills.ThirdDetail == SwordFightSkills.ThirdPullText)
                {
                    var p = hero.Skills.ThirdTarget;
                    Vector3 f = p.bodies[0].rotation * Vector3.forward;
                    float yaw = Mathf.Atan2(f.x, f.z) * Mathf.Rad2Deg;
                    if (held == null) was = yaw;
                    held = p;
                    turned += Mathf.DeltaAngle(was, yaw);
                    was = yaw;
                    highest = Mathf.Max(highest, p.Hips.position.y - top);
                    fastest = Mathf.Max(fastest, p.Hips.linearVelocity.magnitude);
                }
                yield return new WaitForFixedUpdate();
            }
            if (held == null) { Fail("장미 사슬검: no one was wound in it"); yield break; }
            Vector3 gap = held.Hips.position - hero.Pawn.Hips.position;
            gap.y = 0f;
            Line($"  the piece in it turned {turned:0} degrees, its hips at most {highest:0.00} m up, {fastest:0.0} m/s at most, let go {gap.magnitude:0.00} m from her");
            Check(turned > 300f, $"장미 사슬검: it turns with the chain ({turned:0} degrees)");
            Check(gap.magnitude > 1f && gap.magnitude < 2.1f, $"장미 사슬검: brought to {gap.magnitude:0.00} m before her");
            yield return Wait(1.6f);
            Check(held.State == PawnState.Active, $"장미 사슬검: up again afterwards ({held.State})");
        }

        void Place(SwordFightPawn f, Vector3 at, Vector3 facing)
        {
            f.Respawn(at, facing, true);
            f.EndProtection();
            f.Skills?.EndCooldowns();
        }

        static IEnumerator Wait(float seconds)
        {
            float until = Time.time + seconds;
            while (Time.time < until) yield return new WaitForFixedUpdate();
        }

        void MakeShooter()
        {
            var main = Camera.main;
            shooter = new GameObject("R1229 third film camera").AddComponent<Camera>();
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

        static Texture2D Sheet() => new Texture2D(TileW * Across, TileH * ((King.Length + Across - 1) / Across), TextureFormat.RGB24, false);

        void Shoot(Texture2D sheet, int slot, Vector3 eye, Vector3 look, float fov)
        {
            if (shooter == null) return;
            shooter.fieldOfView = fov;
            shooter.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(look - eye));
            var rt = RenderTexture.GetTemporary(TileW, TileH, 24, RenderTextureFormat.ARGB32);
            var was = RenderTexture.active;
            try
            {
                shooter.targetTexture = rt;
                shooter.Render();
                RenderTexture.active = rt;
                int x = slot % Across, y = slot / Across, rows = sheet.height / TileH;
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

        static void Clear(Texture2D t) => t.SetPixels32(new Color32[t.width * t.height]);

        void Check(bool ok, string what)
        {
            if (!ok) Failures++;
            Line((ok ? "OK   " : "FAIL ") + what);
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
            Debug.Log("[SwordThirdFilm] " + text);
        }

        void Finish()
        {
            Line($"\nRESULT {Failures} failed. Sheets: {folder}");
            try { File.WriteAllText(Path.Combine(folder, "report.txt"), report.ToString(), new UTF8Encoding(false)); }
            catch (Exception e) { Debug.LogError("[SwordThirdFilm] report not written: " + e.Message); }
            Done = true;
        }
    }
}
