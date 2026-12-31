using System.Collections.Generic;
using ChessFight.Game;
using UnityEngine;
using UnityEngine.Rendering;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// 10-29 (승규 님: "칼로 상대 맞출 때 vfx 만들어줘"): a sword's cut (click or drag) landing on a piece, the same for every
    /// piece and on every screen (<see cref="SwordFightPawn.Cut"/>, raised with the hit sound). Drawn for real, no rings and
    /// no puffs: a thin bright slash across the piece along the way the blade went, a short white flash where it bit, a
    /// warm light for a frame or two, a few chips of the piece's own wood thrown on the blade's way, and a small kick of the
    /// view for the two pieces in it. <see cref="SwordHitVfxOn"/> false turns it off.
    /// </summary>
    public partial class SwordFightSkillFx
    {
        public static bool SwordHitVfxOn = true;

        // Each sword's tip a frame ago, for the way a blade was going when it bit.
        readonly Dictionary<SwordFightPawn, Vector3> lastTips = new Dictionary<SwordFightPawn, Vector3>();

        void OnEnable() => SwordFightPawn.Cut += OnCut;
        void OnDisable() => SwordFightPawn.Cut -= OnCut;

        /// <summary>Remembers each sword's tip (after this frame's effects, so a cut next frame sees the way it went).</summary>
        void TrackTips()
        {
            if (game == null) return;
            foreach (var f in game.Fighters.Values)
                if (f != null && f.SwordBody != null) lastTips[f] = f.BladeTip;
        }

        void OnCut(SwordFightPawn victim, SwordFightPawn cutter)
        {
            if (!SwordHitVfxOn || !effects || kit == null || victim == null || victim.Pawn == null) return;
            Vector3 chest = victim.Pawn.bodies[(int)BodyId.Chest].position;
            // Whose blade bit: R808, the cutter when this machine knows it (where the cut is run; on a client the foe whose
            // strike was at the same moment, SwordFightPawn.FindCutter). Else, as before, the other side's sword nearest
            // the chest - which in a crowd could be the wrong one, and the view's kick went to the wrong player.
            SwordFightPawn by = cutter != null && cutter.Pawn != null && cutter.SwordBody != null ? cutter : null;
            float best = 2.5f;
            Vector3 onBlade = chest;
            if (by != null) onBlade = NearestOnBlade(by, chest);
            else if (game != null)
                foreach (var f in game.Fighters.Values)
                {
                    if (f == null || f == victim || f.Pawn == null || f.SwordBody == null || f.Pawn.Team == victim.Pawn.Team) continue;
                    Vector3 p = NearestOnBlade(f, chest);
                    float dist = (p - chest).magnitude;
                    if (dist < best) { best = dist; by = f; onBlade = p; }
                }
            // On the piece's face where the blade meets it.
            Vector3 at = by != null ? Vector3.Lerp(chest, onBlade, 0.45f) : chest;
            Vector3 away = by != null ? chest - by.Pawn.Hips.position : victim.Pawn.Facing;
            away.y = 0f;
            away = away.sqrMagnitude > 1e-4f ? away.normalized : Vector3.forward;
            // The way the blade was going: its tip since last frame, else across the blade toward the piece.
            Vector3 swing = Vector3.zero;
            if (by != null && lastTips.TryGetValue(by, out var was)) swing = by.BladeTip - was;
            if (swing.sqrMagnitude < 1e-5f && by != null) swing = Vector3.Cross(by.BladeTip - by.BladeRoot, Vector3.up);
            if (swing.sqrMagnitude < 1e-5f) swing = Vector3.Cross(away, Vector3.up);
            swing.Normalize();

            CutSlash(at, swing);
            ClashFlash(at, 0.75f);
            SparkLight(at, 1.6f, 0.1f, 2f, new Color(1f, 0.9f, 0.75f));
            BodyFlash(victim.Pawn);
            var keepA = chipA; var keepB = chipB; float keepShare = chipShare;
            Color c = BodyColor(victim.Pawn);
            chipA = ChipsOf(c); chipB = ChipsOf(c, 0.75f); chipShare = 0.6f;
            WallChips(at, swing * 0.6f + away * 0.4f + Vector3.up * 0.35f, 12, 3.4f, 0.6f, 0.01f, 0.032f);
            chipA = keepA; chipB = keepB; chipShare = keepShare;
            var attacker = by != null ? by.Pawn : null;
            // R670 (승규 님: "어떻게 피격 할 때 쫀뜩하게"): the cut piece's picture holds still for a few frames with the blade
            // in it - the cutter's own swing is caught for as long where it is run (SwordFightPawn.BiteTime), so the blade
            // stays in the held piece on every screen - and then it is thrown. Only its picture (RagdollPawn.HoldVisual):
            // the game does not stop, offline or online. And the two pieces' own views are kicked harder than they were
            // (0.02 m and 1.2 degrees).
            // R1237: and in that held picture the piece is knocked back already, away from the cutter (RagdollVisualSync.Flinch.cs).
            if (victim.Pawn.VisualSync != null) victim.Pawn.VisualSync.Flinch(away);
            if (hitStop) victim.Pawn.HoldVisual(CutHoldFrames * F);
            Shake(attacker, victim.Pawn, 0.045f, 7);
            Punch(attacker, victim.Pawn, 2.6f, 10);
        }

        /// <summary>R1237: how white the cut piece's whole body goes as the blade bites (0..1), how many frames it stays so and in
        /// how many it is gone. Settings, 번쩍임 줄이기, dims it with the rest (GameSettings.FlashScale).</summary>
        const float BodyFlashPeak = 0.55f, BodyFlashStay = 3f, BodyFlashFrames = 9f;
        static readonly int HitFlashId = Shader.PropertyToID("_HitFlash");

        /// <summary>The cut piece's whole body lit for a moment (ChessFight/Character's _HitFlash): which piece was hit is seen at
        /// once, in a crowd and against the light too.</summary>
        void BodyFlash(RagdollPawn pawn)
        {
            var lit = new List<Renderer>();
            foreach (var r in pawn.GetComponentsInChildren<Renderer>())
                if (r.sharedMaterial != null && r.sharedMaterial.HasProperty(HitFlashId)) lit.Add(r);
            if (lit.Count == 0) return;
            var block = new MaterialPropertyBlock();
            void Set(float level)
            {
                foreach (var r in lit)
                {
                    if (r == null) continue;
                    r.GetPropertyBlock(block);
                    block.SetFloat(HitFlashId, level);
                    r.SetPropertyBlock(block);
                }
            }
            float peak = BodyFlashPeak * GameSettings.FlashScale;
            Set(peak);
            var f = kit.Run(BodyFlashFrames * F, (fx, d) =>
            {
                float k = Mathf.Clamp01((fx.age / F - BodyFlashStay) / (BodyFlashFrames - BodyFlashStay));
                Set(peak * (1f - k) * (1f - k));
                return true;
            });
            f.end = () =>
            {
                // No block again (a piece has none of its own): a renderer with one is drawn outside the batches.
                foreach (var r in lit) if (r != null) r.SetPropertyBlock(null);
            };
        }

        /// <summary>R670: how many frames (of 60 a second) a cut piece's picture is held as the blade bites. R808: 4 → 6, as
        /// long as the blade's own catch (SwordFightPawn.BiteTime .10 s), and on a client from the moment the drawn bodies
        /// reach the cut (it started up to 33 ms early, before the blade got there).</summary>
        public const int CutHoldFrames = 6;

        /// <summary>R808 (승규 님 11-23: a cut on a piece just back on the board went through it as if nobody stood there):
        /// a click cut met the shell of a piece under its respawn protection (SwordFightPawn.HitShells; the bubble itself
        /// flares, SwordFightMatch.Board). Steel on the shell where the blade met it, as the clash of two blades is drawn
        /// (a white flash and a cold light, no sparks: 승규 님 10-25 "불꽃 말고"), and a small kick of the two pieces' views.</summary>
        void ShellRing(SfFxEvent e)
        {
            if (!SwordHitVfxOn) return;
            var cutter = e.by.Pawn;
            Vector3 back = cutter != null ? cutter.Hips.position - e.at : -e.dir;
            back.y = 0f;
            SteelClash(e.at, back.sqrMagnitude > 1e-4f ? back.normalized : Vector3.back, 0.6f);
            Shake(cutter, e.target, 0.02f, 4);
        }

        /// <summary>The point of <paramref name="f"/>'s blade nearest <paramref name="p"/>.</summary>
        static Vector3 NearestOnBlade(SwordFightPawn f, Vector3 p)
        {
            Vector3 a = f.BladeRoot, ab = f.BladeTip - a;
            float t = ab.sqrMagnitude > 1e-6f ? Mathf.Clamp01(Vector3.Dot(p - a, ab) / ab.sqrMagnitude) : 0f;
            return a + ab * t;
        }

        /// <summary>The slash a cut leaves for a moment: two thin bright lines across <paramref name="at"/> along
        /// <paramref name="swing"/> as the eye sees it (a long soft one and a sharp core), opening along the cut in two
        /// frames and thinning out in ten. (R1237: half as long again and twice as thick - thinner than a blade, it was lost in play.)</summary>
        void CutSlash(Vector3 at, Vector3 swing)
        {
            var parts = new List<(Transform t, MeshRenderer r, MaterialPropertyBlock b)>();
            for (int i = 0; i < 2; i++)
            {
                var go = new GameObject("Cut slash", typeof(MeshFilter), typeof(MeshRenderer));
                go.transform.SetParent(kit.root, false);
                go.GetComponent<MeshFilter>().sharedMesh = kit.meshQuad;
                var r = go.GetComponent<MeshRenderer>();
                r.sharedMaterial = FlashMaterial();
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
                parts.Add((go.transform, r, new MaterialPropertyBlock()));
            }
            var f = kit.Run(12f * F, (fx, d) =>
            {
                var cam = ViewCamera;
                if (cam == null) return true;
                var view = cam.transform;
                float sx = Vector3.Dot(swing, view.right), sy = Vector3.Dot(swing, view.up);
                float ang = sx * sx + sy * sy > 1e-4f ? Mathf.Atan2(sy, sx) * Mathf.Rad2Deg : 0f;
                Quaternion face = view.rotation * Quaternion.Euler(0f, 0f, ang);
                Vector3 toEye = (view.position - at).normalized;
                float a = fx.age / F;
                float open = Mathf.Clamp01(a / 2f), k = Mathf.Clamp01((a - 2f) / 10f);
                for (int i = 0; i < parts.Count; i++)
                {
                    var (t, r, b) = parts[i];
                    // Swept on a little in the blade's way as it opens, drawn a little toward the eye.
                    t.SetPositionAndRotation(at + toEye * 0.12f + swing * (0.08f * open), face);
                    // The glow falls off soft, so only about the middle half of each line shows: as long as the piece is wide.
                    float len = (i == 0 ? 2f : 1.5f) * (0.35f + 0.65f * open);
                    float thick = (i == 0 ? 0.17f : 0.055f) * (1f - 0.8f * k);
                    t.localScale = new Vector3(len, thick, 1f);
                    Color c = (i == 0 ? new Color(1f, 0.86f, 0.62f) * 1.8f : new Color(1f, 0.97f, 0.9f) * 3.4f);
                    c.a = (1f - k) * (1f - k) * (i == 0 ? 0.6f : 1f);
                    b.SetColor(LitMaterials.BaseColorId, c);
                    r.SetPropertyBlock(b);
                }
                return true;
            });
            f.end = () => { foreach (var p in parts) if (p.t != null) Destroy(p.t.gameObject); };
        }
    }
}
