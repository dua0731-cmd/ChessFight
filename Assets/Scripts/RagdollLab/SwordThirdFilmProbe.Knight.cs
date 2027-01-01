using System;
using System.Collections;
using System.IO;
using ChessFight.Network;
using UnityEngine;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// 2026-12-31 (R1229): the knight's 달빛 행마 filmed (-thirdfilm knight): as his player sees it (the game's own camera), from the side over
    /// the whole path, close at the moon, and as an enemy who runs past sees it (knight_foe). It measures that time only seems to run
    /// slowly: how far behind the others are drawn, that they are back in place when the path is cut, that the swords' places the
    /// snapshots read are never the late ones. knight_f: his F filmed the same way, the colour the third skill is held to.
    /// </summary>
    public sealed partial class SwordThirdFilmProbe
    {
        static readonly float[] Knight =
        {
            .05f, .09f, .13f, .18f, .23f, .28f, .34f, .40f, .46f, .54f,
            .62f, .72f, .84f, .96f, 1.08f, 1.18f, 1.25f, 1.29f, 1.32f, 1.34f,
            1.365f, 1.39f, 1.42f, 1.47f, 1.53f, 1.61f, 1.75f, 1.95f, 2.3f, 2.8f,
        };
        static readonly float[] KnightF = { .1f, .2f, .3f, .38f, .45f, .52f, .6f, .68f, .76f, .84f, .92f, 1f, 1.1f, 1.2f, 1.35f, 1.6f };
        static readonly int[] KnightWhole = { 4, 8, 11, 14, 16, 18, 19, 20, 22, 24, 26 };
        const float KnightRuns = 1.45f;   // how long the runner runs (s after the press)

        SwordSlowLook slow;
        SwordFightPawn runner;
        float behindMost, behindMetres, behindAtCut, handMost, ranDrawn, ranTrue, ranFrom, drawnFrom;
        bool cutSeen;

        IEnumerator FilmKnight()
        {
            var fx = FindFirstObjectByType<SwordFightSkillFx>();
            var rig = game.CameraRig;
            var follow = gameObject.AddComponent<FollowHero>();
            follow.rig = rig;
            // One on the path, one who runs past it (the scene has two enemies).
            var stand = new[] { new Vector3(.05f, 0f, 1.5f), new Vector3(-1.7f, 0f, .4f) };
            IEnumerator Set(bool foe)
            {
                yield return Ready(PieceKind.Knight, new Vector3(0f, top, -3.8f), stand);
                runner = foes.Count > 1 ? foes[1] : null;
                var who = foe && runner != null ? runner : hero;
                follow.who = who.Pawn;
                fx.ViewerOverride = () => who.Pawn;
                yield return null;
                if (rig != null) { rig.yaw = 0f; rig.pitch = 18f; }
                yield return Wait(.3f);
                behindMost = behindMetres = behindAtCut = handMost = 0f;
                ranFrom = drawnFrom = float.NaN;
                cutSeen = false;
            }
            SwordFightSkills.Fx += WatchCut;
            // Once unfilmed: what the first use of all has to make ready would fall into the film.
            yield return Set(false);
            hero.Skills.PressThird();
            yield return Wait(2.6f);
            for (int v = 0; v < 4; v++)
            {
                yield return Film(Knight, v == 3 ? "knight_foe" : "knight", () => Set(v == 3), null, v);
                KnightCheck(Views[v], v == 3);
            }
            // The same without the late pictures: the same ones struck.
            SwordSlowLook.On = false;
            yield return Set(false);
            moments.Clear();
            pressedAt = -1f;
            hero.Skills.PressThird();
            yield return Wait(2f);
            Check(Count(SfFxKind.KnightMoonHit) == 1 && behindMost <= 0f, $"달빛 행마: with the look off the same one is struck ({Count(SfFxKind.KnightMoonHit)})");
            SwordSlowLook.On = true;
            SwordFightSkills.Fx -= WatchCut;
            fx.ViewerOverride = null;
            Destroy(follow);
        }

        void KnightCheck(string where, bool foe)
        {
            Check(Count(SfFxKind.KnightMoonHop) == 3 && Count(SfFxKind.KnightMoonCut) == 1, $"달빛 행마 ({where}): {Count(SfFxKind.KnightMoonHop)} moves, cut {Count(SfFxKind.KnightMoonCut)} time");
            Check(Count(SfFxKind.KnightMoonHit) == 1, $"달빛 행마 ({where}): struck {Count(SfFxKind.KnightMoonHit)}, the one on the path");
            float most = foe ? SwordSlowLook.OwnMost : SwordSlowLook.Most;
            Check(behindMost > most * .8f && behindMost < most + .02f, $"달빛 행마 ({where}): the runner is drawn {behindMost:0.00} s, {behindMetres:0.00} m behind at most");
            Check(cutSeen && behindAtCut <= .001f, $"달빛 행마 ({where}): everyone is drawn where he is as the path is cut ({behindAtCut:0.000} s behind)");
            float pace = ranDrawn / Mathf.Max(.01f, ranTrue);
            Check(ranTrue > .4f && pace > .15f && pace < (foe ? .75f : .6f), $"달빛 행마 ({where}): seen to run {ranDrawn:0.00} m of its {ranTrue:0.00} m in the deep of it ({pace:0.00} of its pace)");
            Check(handMost < 1.3f, $"달빛 행마 ({where}): the sword the snapshots read stays in its hand ({handMost:0.00} m from the hips at most)");
        }

        void WatchCut(SfFxEvent e)
        {
            if (e.kind != SfFxKind.KnightMoonCut || slow == null) return;
            cutSeen = true;
            foreach (var f in foes) behindAtCut = Mathf.Max(behindAtCut, slow.Behind(f.Skills));
            behindAtCut = Mathf.Max(behindAtCut, slow.Behind(hero.Skills));
        }

        /// <summary>The runner's keys; and where its sword is as the snapshots read it.</summary>
        PawnInput KnightRunner()
        {
            var input = new PawnInput { aim = Vector3.forward, ability2 = true };
            if (Time.time - pressedAt < KnightRuns) input.move = Vector3.forward;
            handMost = Mathf.Max(handMost, runner.WeaponOffset.magnitude);
            return input;
        }

        void KnightLook()
        {
            if (slow == null) slow = FindFirstObjectByType<SwordSlowLook>();
            if (slow == null || runner == null) return;
            float t = Time.time - pressedAt;
            Vector3 hips = runner.Pawn.Hips.transform.position;
            behindMost = Mathf.Max(behindMost, slow.Behind(runner.Skills));
            behindMetres = Mathf.Max(behindMetres, runner.Pawn.PictureBehind.magnitude);
            if (t < .2f || t > .5f) return;
            if (float.IsNaN(ranFrom)) { ranFrom = hips.z; drawnFrom = hips.z + runner.Pawn.PictureBehind.z; }
            ranTrue = hips.z - ranFrom;
            ranDrawn = hips.z + runner.Pawn.PictureBehind.z - drawnFrom;
        }

        void KnightEye(ref Vector3 eye, ref Vector3 look, ref float fov)
        {
            if ((view == 0 || view == 3) && game.CameraRig != null)
            {
                var cam = game.CameraRig.Cam;
                eye = cam.transform.position; look = eye + cam.transform.forward; fov = cam.fieldOfView;
            }
            else if (view == 1) { eye = spot + new Vector3(-5.9f, 3.5f, .9f); look = spot + new Vector3(.75f, .35f, 4.3f); fov = 62f; }
            else { eye = spot + new Vector3(-1.7f, 1.55f, 3.2f); look = spot + new Vector3(1.0f, 1.05f, 7.3f); fov = 56f; }
        }

        /// <summary>A whole picture of this moment too.</summary>
        void KnightPicture(int slot)
        {
            const int W = 1280, H = 720;
            var rt = RenderTexture.GetTemporary(W, H, 24, RenderTextureFormat.ARGB32);
            var was = RenderTexture.active;
            var whole = new Texture2D(W, H, TextureFormat.RGB24, false);
            try
            {
                shooter.targetTexture = rt;
                shooter.Render();
                RenderTexture.active = rt;
                whole.ReadPixels(new Rect(0, 0, W, H), 0, 0, false);
                File.WriteAllBytes(Path.Combine(folder, $"knight_{(view == 3 ? "foe" : Views[view])}_{slot:00}.jpg"), whole.EncodeToJPG(88));
            }
            finally
            {
                shooter.targetTexture = null;
                RenderTexture.active = was;
                RenderTexture.ReleaseTemporary(rt);
                Destroy(whole);
            }
        }
    }
}
