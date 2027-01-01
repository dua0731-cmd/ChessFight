using System;
using System.Collections;
using ChessFight.Network;
using UnityEngine;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// 2026-12-31 (R1229): the bishop's F filmed closely (-thirdfilm bishop_throw): his two swords on their way out, crossing
    /// and coming back, as his player sees it (the game's own camera), going along beside his right sword, and from ahead.
    /// What it does is checked too: one cross, those round it struck.
    /// </summary>
    public sealed partial class SwordThirdFilmProbe
    {
        static readonly float[] BishopThrow =
        {
            .50f, .535f, .57f, .60f, .635f, .67f, .70f, .735f, .77f, .80f,
            .835f, .87f, .90f, .935f, .97f, 1.05f, 1.15f, 1.3f, 1.5f, 1.8f,
        };
        Vector3 besideSword;

        IEnumerator FilmBishopThrow()
        {
            var fx = FindFirstObjectByType<SwordFightSkillFx>();
            var stand = new[] { new Vector3(.1f, 0f, 3.5f), new Vector3(-.75f, 0f, 3.4f), new Vector3(3.2f, 0f, 3.6f) };
            var rig = game.CameraRig;
            var follow = gameObject.AddComponent<FollowHero>();
            follow.rig = rig;
            fx.ViewerOverride = () => hero.Pawn;
            IEnumerator Set()
            {
                yield return Ready(PieceKind.Bishop, new Vector3(0f, top, -3f), stand);
                follow.who = hero.Pawn;
                yield return null;
                if (rig != null) { rig.yaw = 0f; rig.pitch = 18f; }
                besideSword = spot + new Vector3(.4f, 1f, .3f);
                yield return Wait(.3f);
            }
            // Once unfilmed: what the first use of all has to make ready would fall into the film.
            yield return Set();
            hero.Skills.PressKey();
            yield return Confirm();
            yield return Wait(2.4f);
            for (int v = 0; v < 3; v++)
            {
                yield return Film(BishopThrow, "bishop_throw", Set, null, v);
                Check(Count(SfFxKind.BishopCross) == 1 && Count(SfFxKind.BishopHit) == 2, $"X자 베기 ({Views[v]}): crossed {Count(SfFxKind.BishopCross)} time, struck {Count(SfFxKind.BishopHit)} of the 2 there (crossed {(hero.Skills.Point - hero.Skills.Origin).magnitude:0.00} m ahead)");
            }
            fx.ViewerOverride = null;
            Destroy(follow);
        }

        void BishopThrowEye(ref Vector3 eye, ref Vector3 look, ref float fov)
        {
            if (hero.ThrownSwordOut(0, out Vector3 at, out _) || hero.ThrownSwordBack(0, out at, out _)) besideSword = at;
            if (view == 0 && game.CameraRig != null)
            {
                var cam = game.CameraRig.Cam;
                eye = cam.transform.position; look = eye + cam.transform.forward; fov = cam.fieldOfView;
            }
            else if (view == 1) { eye = besideSword + new Vector3(.55f, 1.0f, -1.55f); look = besideSword; fov = 52f; }
            else { eye = spot + new Vector3(-2.6f, 2.6f, 6.6f); look = spot + new Vector3(.35f, .5f, 2.1f); fov = 60f; }
        }
    }
}
