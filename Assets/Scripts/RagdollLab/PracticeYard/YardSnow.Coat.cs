using ChessFight.Game;
using ChessFight.Gameplay;
using ChessFight.Network;
using UnityEngine;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// A snowman with somebody in it (R1159 ②; user 12-25: "너 알아서 더 재밌게 해줘"): whoever is hit by one snowball after another
    /// ends up in two balls of their snow, a face on it, the arms stuck out like twigs, until it has shaken itself free - every
    /// press of jump or of the left button shakes some of it off, and it comes off by itself after a few seconds (SnowCoat has the
    /// times). Knocked over, it is out of it at once. The PC that simulates the yard counts the balls; the others are told who is
    /// in one (YardWire.People), and every screen draws them by itself.
    /// </summary>
    public sealed partial class YardSnow
    {
        /// <summary>The two balls round a pawn: how large and how high (m). A larger piece wears them larger by so much of what it
        /// is larger by: its crown looks out at the top. (A pawn, of whom nothing looks out, has a snowman's cap on.)</summary>
        const float CoatLow = 0.37f, CoatLowAt = 0.32f, CoatHigh = 0.268f, CoatHighAt = 0.785f, CoatGrows = 0.6f;

        sealed class Coat
        {
            public Transform root, hat;
            public float since, shaken = -10f;
        }

        // On its feet and its own: nobody who is down, hangs, swims, flies or rides wears snow.
        static bool Stands(Thrower t)
        {
            var p = t.pawn;
            return p != null && p.Hips != null && p.isActiveAndEnabled && !p.NetworkPuppet && p.State == PawnState.Active && !p.Climbing && !p.Floating
                   && !p.Diving && !p.OuterFlying && !(t.seat != null && (t.seat.Mounted || t.seat.Safe));
        }

        // One more ball's worth of snow on whoever was hit (the PC that simulates the yard).
        void Cake(Thrower t)
        {
            if (!Stands(t) || t.pawn.SkillRunning || !t.coat.Hit()) return;
            t.play.Presses = 0;
            t.play.Buried = true;
        }

        // Every physics step of the PC that simulates the yard: what melts, what was shaken off.
        void StepCoats(float dt)
        {
            foreach (var t in throwers)
            {
                int presses = t.play.Presses;
                t.play.Presses = 0;
                if (!Stands(t)) t.coat.Free(); else t.coat.Step(dt, presses);
                if (presses > 0 && t.coat.Buried) Shiver(t);
                t.play.Buried = t.coat.Buried;
            }
        }

        // ------------------------------------------------------------------ on every screen

        void DrawCoat(Thrower t, float now)
        {
            var pawn = t.pawn;
            var c = t.dressed;
            if (!t.play.Buried || pawn == null || pawn.Hips == null || !pawn.isActiveAndEnabled)
            {
                if (c == null) return;
                if (pawn != null && pawn.Hips != null)
                {
                    ShowFree(c.root.position, c.root.localScale.x);
                    if (c.hat != null)
                    {
                        // Off its head and into the air with it.
                        Vector3 back = -Front(pawn);
                        c.hat.SetParent(transform, true);
                        Fall(c.hat, back * 1.3f + Vector3.up * 3f + Random.insideUnitSphere * 0.5f, 300f, Random.Range(4f, 5f), 0.01f, Rest.Upright);
                    }
                }
                Undress(t);
                return;
            }
            // Where the body in it is drawn, leaning as it leans.
            Vector3 feet = pawn.Hips.transform.position - Vector3.up * pawn.standHeight, up = pawn.bodies[(int)BodyId.Head].transform.position - feet;
            float size = Mathf.Lerp(1f, RagdollPawn.PieceHeightOverPawn(pawn.Piece), CoatGrows);
            if (c == null)
            {
                c = t.dressed = new Coat { root = LastSceneArt.Group(transform, "Snowman with somebody in it", feet).transform, since = now };
                LastSceneArt.Part(c.root, "Ball 1", bigMesh, snowLook, Vector3.up * CoatLowAt, null, Vector3.one * CoatLow);
                // (The face lower on a rook: its battlements look out where the eyes would be.)
                Quaternion ball = Quaternion.Euler(0f, 130f, 0f), face = Quaternion.Euler(pawn.Piece == PieceKind.Rook ? 10f : 0f, 0f, 0f);
                LastSceneArt.Part(c.root, "Ball 2", bigMesh, snowLook, Vector3.up * CoatHighAt, ball, Vector3.one * CoatHigh);
                var head = LastSceneArt.Group(c.root, "Face", Vector3.up * CoatHighAt, face).transform;
                head.localScale = Vector3.one * CoatHigh;
                Face(head, pawn.Piece == PieceKind.Rook ? "face of a rook in a snowman" : "face of a pawn in a snowman", Quaternion.Inverse(face) * ball);
                if (pawn.Piece == PieceKind.Pawn) c.hat = Hat(head, PieceKind.Pawn, pawn.Team == Teams.Black);
                ShowBuried(t, feet);
            }
            // (An emote draws a body of its own somewhere else in it.)
            bool seen = pawn.skin == null || pawn.skin.enabled;
            if (c.root.gameObject.activeSelf != seen) c.root.gameObject.SetActive(seen);
            // This PC's own player sees its presses at once, whoever simulates them.
            if (course.Remote && t.seat != null && t.seat == course.Local && (t.seat.Jump || t.seat.Dive)) Shiver(t);
            float shaken = now - c.shaken, tremble = 1.3f * Mathf.Sin(now * 19f) + 9f * Mathf.Exp(-9f * shaken) * Mathf.Sin(shaken * 60f);
            c.root.SetPositionAndRotation(feet, Quaternion.FromToRotation(Vector3.up, up.sqrMagnitude > 0.01f ? up.normalized : Vector3.up)
                                                * Quaternion.LookRotation(Front(pawn)) * Quaternion.Euler(0f, 0f, tremble));
            c.root.localScale = Vector3.one * (size * Pop((now - c.since) / 0.26f));
        }

        // From nothing to its size and a little over it before it is right, for t from 0 to 1.
        static float Pop(float t)
        {
            t = Mathf.Clamp01(t) - 1f;
            return Mathf.Max(0.01f, 1f + 2.7f * t * t * t + 1.7f * t * t);
        }

        void Shiver(Thrower t)
        {
            var c = t.dressed;
            if (c == null || Time.time - c.shaken < 0.05f) return;
            c.shaken = Time.time;
            Vector3 middle = c.root.position + Vector3.up * 0.6f;
            Crumbs(middle, Vector3.up * 0.4f, 7, 1.9f, 0.9f);
            Powder(middle, Vector3.up * 0.3f, 4, 1f, 0.3f);
            Sound(pat, middle, 0.5f, Random.Range(0.8f, 0.95f));
        }

        void ShowBuried(Thrower t, Vector3 feet)
        {
            Vector3 middle = feet + Vector3.up * 0.55f;
            for (int i = 0; i < 4; i++) Powder(middle + Random.insideUnitSphere * 0.3f, Vector3.up * 0.4f, 6, 1.6f, 0.45f);
            Crumbs(middle, Vector3.up * 0.6f, 14, 1.8f, 1.2f);
            Sound(thud, middle, 1f, 0.75f);
            Sound(pat, middle, 0.8f, 0.7f);
            if (t.seat != null && t.seat == course.Local) PawnRushCourseSkills.Current?.ShakeView(0.12f, 0.3f);
        }

        // It bursts off, all round.
        void ShowFree(Vector3 feet, float size)
        {
            foreach (var ball in new[] { new Vector2(CoatLowAt, CoatLow), new Vector2(CoatHighAt, CoatHigh) })
            {
                Vector3 middle = feet + Vector3.up * (ball.x * size);
                for (int i = 0; i < 4; i++) Powder(middle + Random.insideUnitSphere * (ball.y * 0.7f), Vector3.up * 0.7f, 5, 2f, 0.45f);
                Crumbs(middle, Vector3.up * 0.9f, 14, 2.4f, 1.5f);
                Lumps(middle, ball.y * size, Vector3.up * 1.2f, 5);
            }
            Sound(crumble, feet + Vector3.up * 0.5f, 1f, 0.8f);
            Sound(thud, feet + Vector3.up * 0.5f, 0.7f, 0.9f);
        }

        static void Undress(Thrower t)
        {
            if (t.dressed != null && t.dressed.root != null) Destroy(t.dressed.root.gameObject);
            t.dressed = null;
        }
    }
}
