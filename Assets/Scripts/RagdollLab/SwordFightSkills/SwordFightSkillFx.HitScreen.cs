using ChessFight.Network;
using UnityEngine;
using Kit = ChessFight.RagdollLab.SkillInkKit;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// How a skill feels to be struck by (R1229, 2027-01-01; the user: "이제 상대방 화면에 맞으면 그려지는 드로우 콜이랑 타격감 넣어줘 전에 한 번 넣었는데 새 스킬이
    /// 나왔으니까 업데이트 해야 해"), one table for every skill of the reworked version:
    /// <list type="bullet">
    /// <item>the struck piece is held still for a moment before it flies (online its picture only, on every screen: RagdollPawn.HoldVisual;
    /// alone the whole game, as before). Until now a skill held for 3 frames, less than a plain sword cut's 6;</item>
    /// <item>the shake and the zoom on the two pieces' own screens, by the skill's weight;</item>
    /// <item>what the blow leaves on the body, for the ones that had nothing there (왕명's turn, 그림자 비숍, 암전);</item>
    /// <item>and the struck player's own screen (<see cref="SwordHitView"/>).</item>
    /// </list>
    /// Pictures only: the pushes, the times and who is struck are the skills' (locked), and nothing new is sent.
    /// </summary>
    public partial class SwordFightSkillFx
    {
        /// <summary>The queen's rose and the knight's amber for the screen (their own skills' colours: RoseChain, KnightMoon).</summary>
        internal static Color RoseMain => KeepTimes(Rose.main, 1.05f);
        internal static Color RoseHot => RoseLip;
        internal static Color RoseDark => KeepTimes(Rose.deep, 0.55f);
        internal static Color KnightAmber => KeepTimes(MoonBronze, 1.55f);
        internal static Color KnightHot => KeepTimes(MoonAmber, 1.25f);

        readonly SwordHitView hitView = new SwordHitView();
        /// <summary>This player's own hit screen (for the checks).</summary>
        public SwordHitView HitView => hitView;

        /// <summary>The match's: whether its player can be struck now (alive, the round running). None set: always.</summary>
        public System.Func<bool> HitScreenLive { get; set; }

        struct Feel
        {
            /// <summary>Frames (60 a second) the struck piece and the one who struck are held online, and the game alone; the shake (m, frames);
            /// the zoom (degrees, frames).</summary>
            public int held, by, alone, shakes, zooms;
            public float shake, zoom;
            public Feel(int held, int alone, float shake, int shakes, float zoom, int zooms)
            {
                this.held = held; this.alone = alone; this.shake = shake; this.shakes = shakes; this.zoom = zoom; this.zooms = zooms;
                by = 3;
            }
        }

        static bool FeelOf(SfFxKind kind, out Feel f)
        {
            switch (kind)
            {
                case SfFxKind.RookKeepHit: f = new Feel(11, 7, 0.24f, 12, 4.2f, 14) { by = 5 }; return true;   // the heaviest: a castle's weight
                case SfFxKind.KingDecreeHit: f = new Feel(8, 5, 0.17f, 9, 3.2f, 11); return true;
                case SfFxKind.QueenDarkHit: f = new Feel(8, 5, 0.16f, 9, 3.2f, 11); return true;
                case SfFxKind.KingDecreeDown: f = new Feel(7, 4, 0.13f, 9, 3.0f, 10); return true;
                case SfFxKind.KingCounterHit: f = new Feel(7, 4, 0.15f, 8, 3.0f, 10); return true;
                case SfFxKind.KnightMoonHit: f = new Feel(7, 4, 0.14f, 8, 2.8f, 10); return true;
                case SfFxKind.BishopShadeHit: f = new Feel(7, 4, 0.16f, 8, 3.0f, 10); return true;
                case SfFxKind.QueenCrownHit: f = new Feel(7, 4, 0.14f, 8, 2.8f, 10); return true;
                case SfFxKind.RookHit: case SfFxKind.KingLandHit: f = new Feel(6, 3, 0.15f, 8, 2.6f, 10); return true;
                case SfFxKind.BishopHit: case SfFxKind.KnightHit: case SfFxKind.KnightKickHit: f = new Feel(6, 3, 0.12f, 7, 2.5f, 10); return true;
                case SfFxKind.BishopSlideHit: f = new Feel(6, 3, 0.11f, 7, 2.4f, 9); return true;
                case SfFxKind.QueenChainHit: f = new Feel(6, 3, 0.14f, 9, 3.0f, 10); return true;
                case SfFxKind.QueenChainCatch: f = new Feel(5, 3, 0.12f, 9, 3.0f, 10); return true;
                case SfFxKind.QueenCrownParry: f = new Feel(5, 3, 0.10f, 7, 2.2f, 8); return true;
                default: f = default; return false;
            }
        }

        /// <summary>For the check: how long the struck piece is held (frames, online), or 0.</summary>
        public static int HeldFrames(SfFxKind kind) => FeelOf(kind, out var f) ? f.held : 0;

        /// <summary>After a moment's own effects (each of these takes the stronger of what is there and what is asked for).</summary>
        void HitFeelFx(SfFxEvent e)
        {
            if (e.target == null || e.by == null || e.by.Pawn == null || !FeelOf(e.kind, out var f)) return;
            var by = e.by.Pawn;
            if (e.kind == SfFxKind.RookKeepHit)
            {
                // One sweep strikes several: the first is the full stop, the others shorter, so the swing is not chopped up.
                if (e.order > 0) { f.held = 8; f.by = 2; f.alone = 4; }
                ShoveView(by, e.dir, 0.16f, 12);
            }
            if (hitStop && Online)
            {
                e.target.HoldVisual(f.held * F);
                by.HoldVisual(f.by * F);
            }
            else HitStop(f.alone, by, e.target);
            Shake(by, e.target, f.shake, f.shakes);
            Punch(by, e.target, f.zoom, f.zooms);
            StruckBody(e);
        }

        Vector3 shoveWay;
        float shoveLeft, shoveTotal;

        /// <summary>The view of the one who struck is carried the way the blow went and comes back: the weight behind it. (The struck player's own
        /// is SwordHitView's.)</summary>
        void ShoveView(RagdollPawn by, Vector3 way, float metres, int frames)
        {
            if (!shake || ViewOverride == null && Viewer != by) return;
            shoveWay = Kit.FlatDir(way, Vector3.forward) * (metres * ChessFight.Game.GameSettings.ShakeScale);
            shoveLeft = shoveTotal = frames * F;
        }

        void StepShove(Camera cam)
        {
            if (shoveLeft <= 0f || cam == null) return;
            shoveLeft -= dt;
            float k = Mathf.Clamp01(shoveLeft / Mathf.Max(0.01f, shoveTotal));
            cam.transform.position += shoveWay * (k * k);
        }

        /// <summary>What the blow does on the body, for the skills that had only chips there.</summary>
        void StruckBody(SfFxEvent e)
        {
            Vector3 way = Kit.FlatDir(e.dir, Vector3.forward), chest = e.target.bodies[(int)BodyId.Chest].transform.position;
            switch (e.kind)
            {
                case SfFxKind.KingDecreeHit:
                {
                    // The turn goes through them level: a flash along it, sparks after it, the cut in their wood.
                    var pal = PieceColors(PieceKind.King);
                    Vector3 across = Vector3.Cross(Vector3.up, way), at = chest - way * 0.22f;
                    CrownFlash(at, across, 0.62f, 0.17f, pal);
                    SparkLight(at, 2.4f, 0.13f, 1.2f, pal.main);
                    HotSparks(at, way + across * 0.6f + Vector3.up * 0.3f, 9, 5.2f);
                    CutMark(e.target, OnBody(e.target, e.by.Pawn.Hips.position, out Vector3 normal), normal, across);
                    break;
                }
                case SfFxKind.BishopShadeHit:
                {
                    // From under them and up.
                    var pal = PieceColors(PieceKind.Bishop);
                    Vector3 at = e.target.Hips.position - way * 0.12f;
                    CrownFlash(at, (Vector3.up + way * 0.2f).normalized, 0.58f, 0.17f, pal);
                    SparkLight(at, 2.0f, 0.13f, 1.2f, pal.main);
                    RealSparks(at, Vector3.up + way * 0.4f, 9, 5f, 0.6f, 0.4f);
                    break;
                }
                case SfFxKind.QueenDarkHit:
                {
                    // Her cut in the open again: red with a gold edge (a foe's is red all through: the tint).
                    var pal = new Kit.Palette("#F2331C", "#FFC873", "#5A0606", "#200202");
                    Vector3 across = Vector3.Cross(Vector3.up, way), at = chest - way * 0.22f;
                    CrownFlash(at, (across + Vector3.down * 0.5f).normalized, 0.60f, 0.18f, pal);
                    SparkLight(at, 2.4f, 0.14f, 1.3f, DarkLampColor);
                    HotSparks(at, way + Vector3.up * 0.5f, 9, 5.2f);
                    CutMark(e.target, OnBody(e.target, e.by.Pawn.Hips.position, out Vector3 normal), normal, across);
                    break;
                }
            }
        }

        // ---------------------------------------------------------------- the struck player's own screen

        /// <summary>Is this moment an enemy's skill landing on <paramref name="viewer"/>?</summary>
        internal static bool StrikesViewer(SfFxEvent e, RagdollPawn viewer)
        {
            if (viewer == null || e.target != viewer || !SwordHitView.Lands(e.kind)) return false;
            var by = e.by != null ? e.by.Pawn : null;
            return by == null || by != viewer && by.Team != viewer.Team;
        }

        void HitScreenFx(SfFxEvent e)
        {
            if (ViewOverride != null || !StrikesViewer(e, Viewer) || HitScreenLive != null && !HitScreenLive()) return;
            hitView.Strike(e, ViewCamera, IsFoe(e.by != null ? e.by.Pawn : null));
        }

        /// <summary>An ultimate's blow (Pawn Rush's, driven by the match) on this player's own piece.</summary>
        public void HitScreenUlt(RagdollPawn by, RagdollPawn target)
        {
            var v = Viewer;
            if (ViewOverride != null || v == null || target != v || by != null && (by == v || by.Team == v.Team)) return;
            if (HitScreenLive != null && !HitScreenLive()) return;
            hitView.StrikeUlt(by, target);
        }

        void StepHitScreen(Camera cam)
        {
            bool live = effects && ViewOverride == null && (HitScreenLive == null || HitScreenLive());
            StepShove(cam);
            hitView.Step(live ? Viewer : null, cam, dt);
        }
    }
}
