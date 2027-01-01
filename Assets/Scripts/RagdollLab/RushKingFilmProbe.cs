using System.Collections;
using System.Collections.Generic;
using System.IO;
using ChessFight.Gameplay;
using ChessFight.Network;
using UnityEngine;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// 2027-01-01 (R1028, then R1029, R1033 and R1038): Pawn Rush's own king's walk, 성검 소환, 룩앤롤 and 나이트메어 in its skill test
    /// scene, at fixed moments with fixed random numbers: the drawing is shared with Sword Fight, and a change made for Sword Fight
    /// must leave every one of these pictures as it was. Logs/RushKingFilm/*.png (whole pictures, to compare one run with another),
    /// rush_&lt;piece&gt;.png the sheets. Tools/Run-SwordUltFilm.ps1 -Rush [-Pieces King,Queen,Bishop,Rook,Knight].
    /// </summary>
    [DefaultExecutionOrder(30000)]
    public sealed class RushKingFilmProbe : SwordSkillFilm
    {
        protected override string Folder => "Logs/RushKingFilm";
        static readonly (PieceKind piece, int skill)[] Shows =
        {
            (PieceKind.King, PawnRushSkillIds.KingWalk), (PieceKind.Bishop, PawnRushSkillIds.HolyDescent),
            (PieceKind.Rook, PawnRushSkillIds.RookRoll), (PieceKind.Knight, PawnRushSkillIds.Nightmare),
            (PieceKind.Queen, PawnRushSkillIds.QueenDescent),
        };
        static readonly float[] When = { .1f, .3f, .5f, .8f, 1.2f, 2f, 2.9f, 3.2f, 3.32f, 3.5f, 4f, 5.5f, 6.2f, 8.4f, 11.9f, 12.4f, 13f, 14f, 15f, 16f };

        LabGame game;
        PawnRushSkillBed rush;
        RagdollPawn king;

        protected override void OnDestroy()
        {
            if (PawnRushSkillFx.ViewOverride == shooter) PawnRushSkillFx.ViewOverride = null;
            base.OnDestroy();
        }

        void Stand()
        {
            shooter.transform.SetPositionAndRotation(new Vector3(8.5f, 7f, -11f), Quaternion.LookRotation(new Vector3(-6.4f, -6.2f, 12f)));
            shooter.fieldOfView = 60f;
        }

        protected override IEnumerator Run()
        {
            Line("# R1028 film: Pawn Rush's ultimates");
            float until = Time.realtimeSinceStartup + 40f;
            while ((rush = FindFirstObjectByType<PawnRushSkillBed>()) == null || (game = rush.GetComponent<LabGame>()) == null || game.players.Length == 0 || game.players[0].pawn == null)
            {
                if (Time.realtimeSinceStartup > until) { Fail("the Pawn Rush test scene never started"); yield break; }
                yield return null;
            }
            yield return Frames(60);
            rush.matchFeel = false;
            game.SuppressInput = true;
            king = game.players[0].pawn;
            shooter = new GameObject("R1028 rush film camera").AddComponent<Camera>();
            shooter.CopyFrom(game.labCamera != null ? game.labCamera.Cam : Camera.main);
            shooter.enabled = false;
            shooter.targetTexture = null;
            shooter.allowHDR = true;
#if CF_URP
            UnityEngine.Rendering.Universal.CameraExtensions.GetUniversalAdditionalCameraData(shooter).renderPostProcessing = true;
#endif
            high = new Texture2D(HighW, HighH, TextureFormat.RGBA32, false);
            wide = new Texture2D(TileW, TileH, TextureFormat.RGBAHalf, false, true);
            string wanted = Wanted();
            foreach (var show in Shows)
                if (wanted.Contains(show.piece.ToString().ToLowerInvariant())) yield return One(show.piece, show.skill);
            Finish();
        }

        static string Wanted()
        {
            var args = System.Environment.GetCommandLineArgs();
            int i = System.Array.IndexOf(args, "-ultpieces");
            return i >= 0 && i + 1 < args.Length ? args[i + 1].ToLowerInvariant() : "king";
        }

        IEnumerator One(PieceKind piece, int skill)
        {
            string name = piece.ToString().ToLowerInvariant();
            king.ResetSkill();
            king.SetPiece(piece);
            king.Team = Teams.White;
            king.ResetSkill();
            rush.skills.loadout.ultOn = true;   // (this PC may have left the ultimates off in the skill window)
            rush.skills.loadout.Set(System.Array.IndexOf(PawnRushLoadout.RowPieces, piece), PawnRushLoadout.UltSlot, skill);
            Vector3[] spots = { new Vector3(0f, 0f, 9f), new Vector3(-3f, 0f, 12f), new Vector3(.3f, 0f, -7f), new Vector3(-.4f, 0f, -11f) };
            // (The lab has four places for dummies and no more: AddDummy does nothing past them.)
            for (int have = -1; game.dummies.Count < spots.Length && game.dummies.Count != have;)
            {
                have = game.dummies.Count;
                game.AddDummy();
            }
            for (int i = 0; i < game.dummies.Count; i++)
            {
                var d = game.dummies[i];
                d.SetPiece(PieceKind.Pawn);
                d.Team = i < 2 ? Teams.Black : Teams.White;
                d.Teleport((i < spots.Length ? spots[i] : new Vector3(-13f + i, 0f, 13f)) + Vector3.up * (d.standHeight + .02f), Vector3.forward);
            }
            king.Teleport(new Vector3(0f, king.standHeight + .02f, -3f), Vector3.forward);
            Stand();
            PawnRushSkillFx.ViewOverride = shooter;
            yield return Frames(70);
            king.FillGauge();
            Random.InitState(20270101);
            rush.skills.testCooldown = 2f;   // (keeps the team gauge full, as the older film of all six does)
            king.SetInput(new PawnInput { ability2 = true, aim = Vector3.forward });
            float wait = Time.time;
            while (king.PlanSkill != skill && Time.time - wait < 2f) { king.SetInput(new PawnInput { ability2 = true, aim = Vector3.forward }); yield return null; }
            if (king.PlanSkill != skill) { Fail($"Pawn Rush's {name}'s ultimate did not start (plan {king.PlanSkill}, gauge {king.UltGauge:0.00}, slot {king.SlotSkill(PawnRushLoadout.UltSlot)}, at {king.FeetPoint})"); yield break; }
            NewSheet(When.Length);
            float t0 = Time.time;
            int next = 0, broken = 0, clicks = 0;
            while (next < When.Length)
            {
                float t = Time.time - t0;
                Stand();   // (the show moves the camera it is given: from the same place every frame)
                bool click = clicks == 0 && t > 2.8f || clicks == 1 && t > 6f || clicks == 2 && t > 8.2f;
                if (click) clicks++;
                king.SetInput(new PawnInput { move = t > 1f && t < 2.6f || t > 4f && t < 5.8f ? Vector3.forward : Vector3.zero, aim = Vector3.forward, shove = click, shoveHeld = click });
                if (t >= When[next] - .002f)
                {
                    broken += Broken();
                    Shoot();
                    Keep($"rush_{name}_{next:00}_{Mathf.RoundToInt(When[next] * 1000f):00000}");
                    Tile(next++);
                }
                yield return null;
            }
            SaveSheet($"rush_{name}");
            Check(broken == 0, $"폰 러쉬 {name}: {broken} broken (NaN) pixels");
            king.SetInput(default);
            yield return Frames(90);
        }
    }
}
