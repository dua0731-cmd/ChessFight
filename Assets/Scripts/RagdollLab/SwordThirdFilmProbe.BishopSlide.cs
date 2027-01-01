using System.Collections;
using System.IO;
using ChessFight.Network;
using UnityEngine;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// 2026-12-31 (R1229): the bishop's E filmed (-thirdfilm bishop_slide): the squares he can slide to, from five places on the
    /// board (its middle, one square off a rail, along a rail, a light square, the near edge), each as his player sees it and from
    /// over him; then the slide. Two enemies stand off his way. Logs/SwordThirdFilm/bishop_slide.png, four across.
    /// </summary>
    public sealed partial class SwordThirdFilmProbe
    {
        static readonly float[] BishopSlide = new float[16];
        Vector3 slideAim = Vector3.forward;
        bool slideOver;

        IEnumerator FilmBishopSlide()
        {
            var fx = FindFirstObjectByType<SwordFightSkillFx>();
            var rig = game.CameraRig;
            var follow = gameObject.AddComponent<FollowHero>();
            follow.rig = rig;
            fx.ViewerOverride = () => hero.Pawn;
            for (int i = 0; i < BishopSlide.Length; i++) BishopSlide[i] = float.MaxValue;
            sheet = Sheet(BishopSlide.Length);
            next = view = 0;
            var places = new (Vector3 at, float yaw, string name)[]
            {
                (new Vector3(.6f, 0f, -2.7f), 40f, "mid board"),
                (new Vector3(4.7f, 0f, -.6f), 40f, "a square off the rail"),
                (new Vector3(6.9f, 0f, -1.2f), -40f, "along the rail"),
                (new Vector3(1.3f, 0f, -.8f), -30f, "a light square"),
                (new Vector3(4.8f, 0f, -6.8f), -45f, "the near edge"),
            };
            IEnumerator Shot()
            {
                int was = next;
                BishopSlide[next] = 0f;
                float until = Time.realtimeSinceStartup + 5f;
                while (next == was && Time.realtimeSinceStartup < until) yield return null;
            }
            IEnumerator Aim((Vector3 at, float yaw, string name) p)
            {
                times = null;
                slideAim = Quaternion.AngleAxis(p.yaw, Vector3.up) * Vector3.forward;
                yield return Ready(PieceKind.Bishop, new Vector3(p.at.x, top, p.at.z), new[] { new Vector3(-3.4f, 0f, 3.1f), new Vector3(-5f, 0f, -1f) });
                follow.who = hero.Pawn;
                yield return null;
                if (rig != null) { rig.yaw = p.yaw; rig.pitch = 30f; }
                times = BishopSlide;
                pressedAt = Time.time;
                yield return Wait(.3f);
                hero.Skills.PressEdge();
                yield return Wait(.5f);
                Check(hero.Skills.EdgeStage == SfEdge.Aim, $"대각선 미끄럼 from {p.name}: his squares show ({hero.Skills.EdgeStage}, {hero.Skills.EdgeWhy})");
            }
            foreach (var p in places)
            {
                yield return Aim(p);
                slideOver = false;
                yield return Shot();
                SlideWhole(p.name);
                slideOver = true;
                yield return Shot();
                hero.Skills.PressEdge();
                yield return Wait(1.6f);
            }
            slideOver = false;
            yield return Aim(places[0]);
            Vector3 from = hero.Pawn.Hips.position;
            hero.Skills.PressEdge();
            foreach (float wait in new[] { .08f, .12f, .12f, .12f, .15f, .2f }) { yield return Wait(wait); yield return Shot(); }
            yield return Wait(.8f);
            Vector3 went = hero.Pawn.Hips.position - from;
            went.y = 0f;
            Check(went.magnitude > 4f && hero.Pawn.State == PawnState.Active, $"대각선 미끄럼: he slid {went.magnitude:0.0} m and stands");
            pressedAt = -1f;
            times = null;
            File.WriteAllBytes(Path.Combine(folder, "bishop_slide.png"), sheet.EncodeToPNG());
            fx.ViewerOverride = null;
            Destroy(follow);
        }

        /// <summary>The last picture again, whole.</summary>
        void SlideWhole(string name)
        {
            const int W = 1280, H = 720;
            var rt = RenderTexture.GetTemporary(W, H, 24, RenderTextureFormat.ARGB32);
            var was = RenderTexture.active;
            var whole = new Texture2D(W, H, TextureFormat.RGB24, false);
            shooter.targetTexture = rt;
            shooter.Render();
            RenderTexture.active = rt;
            whole.ReadPixels(new Rect(0, 0, W, H), 0, 0, false);
            File.WriteAllBytes(Path.Combine(folder, "bishop_slide " + name + ".png"), whole.EncodeToPNG());
            shooter.targetTexture = null;
            RenderTexture.active = was;
            RenderTexture.ReleaseTemporary(rt);
            Destroy(whole);
        }

        void BishopSlideEye(ref Vector3 eye, ref Vector3 look, ref float fov)
        {
            if (!slideOver && game.CameraRig != null)
            {
                var cam = game.CameraRig.Cam;
                eye = cam.transform.position; look = eye + cam.transform.forward; fov = cam.fieldOfView;
                return;
            }
            look = new Vector3(hero.Pawn.Hips.position.x, top, hero.Pawn.Hips.position.z);
            eye = look + new Vector3(0f, 9.5f, -3.5f);
            fov = 60f;
        }
    }
}
