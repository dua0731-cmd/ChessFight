using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using ChessFight.Network;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace ChessFight.RagdollLab.Editor
{
    /// <summary>
    /// R1234 (the user, 12-30: "룩 힘세지기 후 리스폰 하면 쿨 초기화 되는 버그 혹시 다른 스킬도 죽으면 스킬이 초기화 되는지도 확인해"): each
    /// skill used in the skill test scene and its piece put back in the middle of it, as a fall is (Teleport, then the
    /// respawn's guard): its cooldown must run afterwards - one that began at the key goes on from what was left. And, for
    /// what the same day asked of the queen, her shout and her eight-way shove on one who lies, dives or stands behind a wall.
    /// Tools/Run-PlayCheck.ps1 -Method ChessFight.RagdollLab.Editor.SkillRespawnCheck.RunBatch -Report SkillRespawn/respawn.txt
    /// </summary>
    [InitializeOnLoad]
    public static class SkillRespawnCheck
    {
        const string Scene = "Assets/Scenes/SkillTest/PawnRush_SkillTest/PawnRush_SkillTest.unity", Folder = "Logs/SkillRespawn";
        const string ActiveKey = "ChessFight.SkillRespawn.Active", CodeKey = "ChessFight.SkillRespawn.Code", ExitKey = "ChessFight.SkillRespawn.Exit";
        const BindingFlags Any = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
        const double Limit = 420.0;
        static readonly List<string> lines = new List<string>();
        static double requestedAt, idleAt, beganAt;
        static int bad;
        static bool done;

        struct Case { public string name; public int id, slot; public PieceKind piece; public string script; public float hold; public Vector2[] enemies; }

        static Case C(string name, int id, PieceKind piece, int slot, string script, float hold, params float[] at)
        {
            var e = new Vector2[at.Length / 2];
            for (int i = 0; i < e.Length; i++) e[i] = new Vector2(at[2 * i], at[2 * i + 1]);
            return new Case { name = name, id = id, piece = piece, slot = slot, script = script, hold = hold, enemies = e };
        }

        // hold: how long into the skill the piece is put back.
        static readonly Case[] Cases =
        {
            C("힘세지기", PawnRushSkillIds.Strongman, PieceKind.Rook, 0, "k", .8f),
            C("성벽 짓기", PawnRushSkillIds.WallBuild, PieceKind.Rook, 1, "k", .6f),
            C("넘어간다~!", PawnRushSkillIds.Timber, PieceKind.Rook, 1, "k", .5f, .3f, 4f),
            C("돼지", PawnRushSkillIds.GatePig, PieceKind.Rook, 1, "k", .4f, .5f, 4f),
            C("점프&밟기", PawnRushSkillIds.JumpStomp, PieceKind.Knight, 0, "a0,1,-0.22 w0.1 k", .35f, 0f, 5.4f),
            C("뒷발차기", PawnRushSkillIds.BackKick4, PieceKind.Knight, 1, "k", .08f, 0f, -1.6f),
            C("히힝!", PawnRushSkillIds.Neigh, PieceKind.Knight, 1, "k", .2f, 0f, 3.5f),
            C("성수", PawnRushSkillIds.HolyWater4, PieceKind.Bishop, 0, "k", .12f, 0f, 15f),
            C("핀!", PawnRushSkillIds.PinBeam, PieceKind.Bishop, 1, "k", .2f, .2f, 5f),
            C("설교", PawnRushSkillIds.Sermon, PieceKind.Bishop, 1, "k", .4f, .5f, 7f),
            C("교차 밧줄", PawnRushSkillIds.CrossRope, PieceKind.Bishop, 0, "k w0.35 c", 1.7f, .3f, 4.5f),   // (R1250: swung round and thrown first; an enemy on it by then)
            C("무엄하다!", PawnRushSkillIds.Insolent, PieceKind.Queen, 1, "k", .25f, .5f, 3f),
            C("팔방 밀치기", PawnRushSkillIds.RingShove, PieceKind.Queen, 1, "k", .08f, .7f, 1.2f),
            C("행차", PawnRushSkillIds.Procession, PieceKind.Queen, 0, "k", .3f, .5f, 5f),
            C("퀸 희생", PawnRushSkillIds.QueenSac4, PieceKind.Queen, 1, "k", .3f, 2f, 1f),
            C("첫 두걸음", PawnRushSkillIds.StepsDiag, PieceKind.Pawn, 0, "k", .3f, 1.2f, 4.2f),
            C("대각선 공격", PawnRushSkillIds.DiagHit, PieceKind.Pawn, 1, "k", .08f, 1.2f, 1.5f),
            C("밧줄 앙파상", PawnRushSkillIds.RopePassant, PieceKind.Pawn, 1, "k w0.3 c+ w1.05 c-", 1.55f, .3f, 3f),   // thrown (one still in the hand costs nothing, D8)
        };

        static SkillRespawnCheck()
        {
            EditorApplication.playModeStateChanged += OnPlayMode;
            if (SessionState.GetBool(ExitKey, false) && !EditorApplication.isPlayingOrWillChangePlaymode) EditorApplication.delayCall += Quit;
        }

        public static void RunBatch()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EditorSceneManager.OpenScene(Scene, OpenSceneMode.Single);
            SessionState.SetBool(ActiveKey, true);
            SessionState.SetBool(ExitKey, false);
            SessionState.SetInt(CodeKey, 1);
            requestedAt = idleAt = EditorApplication.timeSinceStartup;
            EditorApplication.update += BeginWhenIdle;
        }

        static void BeginWhenIdle()
        {
            double now = EditorApplication.timeSinceStartup;
            if (now - requestedAt > 300.0) { EditorApplication.update -= BeginWhenIdle; Quit(); return; }
            if (EditorApplication.isCompiling || EditorApplication.isUpdating) { idleAt = now; return; }
            if (now - idleAt < 2.0) return;
            EditorApplication.update -= BeginWhenIdle;
            EditorApplication.isPlaying = true;
        }

        static void OnPlayMode(PlayModeStateChange change)
        {
            if (change == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(ActiveKey, false))
            {
                lines.Clear();
                bad = 0;
                done = false;
                beganAt = EditorApplication.timeSinceStartup;
                EditorApplication.update += Watch;
                UnityEngine.Object.FindFirstObjectByType<PawnRushSkillBed>().StartCoroutine(Guarded(Run()));
            }
            if (change == PlayModeStateChange.EnteredEditMode && SessionState.GetBool(ExitKey, false)) Quit();
        }

        static void Watch()
        {
            if (EditorApplication.isPaused) EditorApplication.isPaused = false;
            if (!done && EditorApplication.timeSinceStartup - beganAt < Limit) return;
            EditorApplication.update -= Watch;
            if (!done) { bad++; Say("FAIL  ran over " + Limit + " s"); }
            Directory.CreateDirectory(Folder);
            lines.Add(bad == 0 ? "PASS" : "FAILED: " + bad);
            File.WriteAllLines(Path.Combine(Folder, "respawn.txt"), lines);
            SessionState.SetBool(ActiveKey, false);
            SessionState.SetBool(ExitKey, true);
            SessionState.SetInt(CodeKey, bad == 0 ? 0 : 1);
            EditorApplication.isPlaying = false;
        }

        static void Quit()
        {
            SessionState.SetBool(ActiveKey, false);
            SessionState.SetBool(ExitKey, false);
            if (Application.isBatchMode) EditorApplication.Exit(SessionState.GetInt(CodeKey, 1));
        }

        static IEnumerator Guarded(IEnumerator run)
        {
            while (true)
            {
                object step;
                try
                {
                    if (!run.MoveNext()) break;
                    step = run.Current;
                }
                catch (Exception e) { bad++; Say("FAIL  " + e); break; }
                yield return step;
            }
            done = true;
        }

        static void Say(string line)
        {
            lines.Add(line);
            Debug.Log("[SkillRespawn] " + line);
        }

        static void Check(bool ok, string line)
        {
            if (!ok) bad++;
            Say((ok ? "PASS  " : "FAIL  ") + line);
        }

        static RagdollPawn P1(LabGame game) => game != null && game.players.Length > 0 ? game.players[0].pawn : null;

        static void Wear(PawnRushSkillBed bed, Case c)
        {
            // As PawnRushFxSheet does: the skill in its slot, every slot playing.
            var lo = bed.skills.loadout;
            int basis = PawnRushSkillIds.SetFour(c.id) ? 13 : 12;
            lo.CopyFrom(PawnRushLoadout.Preset(basis));
            lo.Apply(PawnRushLoadout.OpSystem, PawnRushLoadout.SystemOf(basis));
            lo.Apply(PawnRushLoadout.OpSlots, PawnRushLoadout.MaxNormal);
            int row = Array.IndexOf(PawnRushLoadout.RowPieces, c.piece);
            lo.Apply(row * PawnRushLoadout.Slots + c.slot, c.id);
            if (c.id != PawnRushSkillIds.CrossRope) return;
            lo.system = PawnRushLoadout.Many;
            lo.Set(row, c.slot, c.id);
        }

        static readonly Vector3 Ground = new Vector3(0f, 0f, 2f), Face = Vector3.forward;

        static IEnumerator Run()
        {
            var bed = UnityEngine.Object.FindFirstObjectByType<PawnRushSkillBed>();
            var game = bed.GetComponent<LabGame>();
            for (int i = 0; i < 30 || P1(game) == null; i++) yield return null;
            game.SuppressInput = true;
            Time.timeScale = 2f;
            bed.skills.testCooldown = 0f;   // the cooldowns of the design, not the scene's test ones
            var running = typeof(RagdollPawn).GetProperty("SkillRunning", Any);
            if (running == null) throw new InvalidOperationException("RagdollPawn.SkillRunning is gone");
            foreach (var c in Cases)
            {
                Wear(bed, c);
                PawnRushSkillProbe.Perform(c.piece, c.slot, c.script, Ground, Face, c.enemies, 6f);
                yield return null;
                while (!PawnRushSkillProbe.Staged) yield return null;
                var p1 = P1(game);
                float began = -1f, from = Time.time;
                string seen = "";
                while (Time.time - from < 4f)
                {
                    // (One done at its key - a thrown bottle - is never seen under way: its cooldown is.)
                    bool on = (bool)running.GetValue(p1) && !p1.SkillAiming;
                    string now = p1.SkillStage + "/" + p1.PlanPhaseNow + (p1.SkillAiming ? " aims" : "");
                    if (!seen.EndsWith(now)) seen += " " + now;
                    if ((on || p1.SlotReadyIn(c.slot) > 0f) && began < 0f) began = Time.time;
                    if (began >= 0f && (Time.time - began >= c.hold || !on)) break;
                    yield return new WaitForFixedUpdate();
                }
                if (began < 0f) { Check(false, $"{c.name}: did not start ({seen}; {p1.SkillDetail}; slot {c.slot} holds {PawnRushSkillBook.Name(p1.SlotSkill(c.slot))})"); continue; }
                bool under = (bool)running.GetValue(p1);
                float before = p1.SlotReadyIn(c.slot);
                p1.Teleport(new Vector3(-6f, p1.standHeight + .05f, -4f), Vector3.forward);
                p1.RespawnGuard();
                yield return new WaitForFixedUpdate();
                yield return new WaitForFixedUpdate();
                float after = p1.SlotReadyIn(c.slot);
                bool ok = after > .5f && (before <= .05f || after > before - .3f);
                Check(ok, $"{c.name}: put back {Time.time - began:0.00} s into it ({(under ? "under way" : "over by then")}), cooldown {before:0.0} s before, {after:0.0} s after");
                // ... and it stays: nothing clears it as the piece stands there.
                yield return new WaitForSeconds(.5f);
                float later = p1.SlotReadyIn(c.slot);
                if (later < after - 1f || after > .5f && later <= 0f) Check(false, $"{c.name}: the cooldown went from {after:0.0} to {later:0.0} s in half a second");
            }
            yield return Queen(bed, game);
            Time.timeScale = 1f;
        }

        // The queen's two: 무엄하다! on one lying and on one diving; 팔방 밀치기 on one half hidden, and not through a wall.
        static IEnumerator Queen(PawnRushSkillBed bed, LabGame game)
        {
            var shout = Array.Find(Cases, c => c.id == PawnRushSkillIds.Insolent);
            var shove = Array.Find(Cases, c => c.id == PawnRushSkillIds.RingShove);
            for (int k = 0; k < 3; k++)
            {
                Wear(bed, shout);
                PawnRushSkillProbe.Perform(PieceKind.Queen, 1, "w0.6 k", Ground, Face, new[] { new Vector2(.3f, 3f) }, 6f);
                yield return null;
                while (!PawnRushSkillProbe.Staged) yield return null;
                var foe = game.dummies[0];
                yield return new WaitForSeconds(.3f);
                if (k == 1) foe.Knockdown("check", 3f);
                if (k == 2) { yield return new WaitForSeconds(.35f); foe.SetInput(new PawnInput { move = Vector3.back, aim = Vector3.back, sprint = true, shove = true }); }
                float from = Time.time;
                bool tiny = false;
                string state = "";
                while (Time.time - from < 3.5f)
                {
                    if (k == 2 && Time.time - from > .1f) foe.SetInput(default);
                    if (foe.Diving && state == "") state = "diving";
                    tiny |= foe.CurrentCc == Cc4.Tiny;
                    yield return null;
                }
                Check(tiny && (k != 2 || state != ""), $"무엄하다! on one {(k == 0 ? "standing" : k == 1 ? "lying" : "diving")}: {(tiny ? "쪼꼬미" : "nothing")}{(k == 2 && state == "" ? " (it never dived)" : "")}");
            }
            // At 1.2 m: in the open; its lower half behind a low block (seen over it); and wholly behind a wall.
            var hurts = new float[3];
            for (int k = 0; k < 3; k++)
            {
                Wear(bed, shove);
                PawnRushSkillProbe.Perform(PieceKind.Queen, 1, "w0.6 k", Ground, Face, new[] { new Vector2(0f, 1.6f) }, 3f);
                yield return null;
                while (!PawnRushSkillProbe.Staged) yield return null;
                GameObject block = null;
                if (k > 0)
                {
                    block = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    float high = k == 1 ? .35f : 3f;
                    block.transform.position = Ground + Face * .85f + Vector3.up * high * .5f;
                    block.transform.localScale = new Vector3(4f, high, .12f);
                    Physics.SyncTransforms();
                }
                var foe = game.dummies[0];
                Vector3 at = foe.FeetPoint;
                float moved = 0f, from = Time.time;
                while (Time.time - from < 2.2f)
                {
                    moved = Mathf.Max(moved, (foe.FeetPoint - at).magnitude);
                    yield return null;
                }
                hurts[k] = moved;
                if (block != null) UnityEngine.Object.Destroy(block);
                yield return null;
            }
            Check(hurts[0] > .5f, $"팔방 밀치기 at 1.6 m in the open: thrown {hurts[0]:0.0} m");
            Check(hurts[1] > .5f, $"팔방 밀치기 over a block to the knee: thrown {hurts[1]:0.0} m");
            Check(hurts[2] < .3f, $"팔방 밀치기 through a wall: thrown {hurts[2]:0.0} m");
        }
    }
}
