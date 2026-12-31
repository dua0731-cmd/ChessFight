using ChessFight.Network;
using UnityEngine;
using Kit = ChessFight.RagdollLab.SkillInkKit;
using Object = UnityEngine.Object;
using Random = UnityEngine.Random;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// 2026-12-29 (개편판; the user: "추가로 만들어서 해야지 색만 그 기물 기존 색으로 해주고", "그냥 다 개발 진행해"): what the six
    /// skills made after the king's 왕명 look like - the rook's 성채검, the knight's 달빛 행마, the bishop's 그림자 비숍, the
    /// queen's 장미 사슬검, and the reworked queen's F (왕관 검진) and E (암전).
    /// A look of their own (the shader ChessFight/Sword Third More, Resources/SwordFightSkillFx/SwordThirdMore: one quad
    /// each, drawn on by the shader), in the colours their piece's skills already wear (<see cref="PieceColors"/>) - but
    /// the eyes of 암전, which are red whoever she is. As in SwordFightSkillFx.Third.cs every quad is made under the
    /// kit's root while its piece is the kit's owner and has its colours set anew each frame, so a foe's turns red on the
    /// other side's screens by itself.
    /// What lasts is drawn from the skill's state each frame (so a client that got the state before the moment shows it
    /// too); what happens once, from its moment. The marks are on every screen: seeing them is how they are escaped.
    /// The shader is in a file of its own: if it does not compile, these show nothing and the king's marks still do.
    /// No sounds: they are still to be made and picked by ear (the moments find no clip and stay quiet).
    /// Not seen in Unity yet - this file's shader has never been compiled.
    /// </summary>
    public partial class SwordFightSkillFx
    {
        // The shader's kinds.
        const int MoreFan = 0, MoreScythe = 1, MorePath = 2, MoreShade = 3, MoreSpot = 4, MoreCross = 5, MoreChain = 6,
            MoreCell = 12;

        /// <summary>The board's squares (m): the ones the bishop's shadow lights as it passes under them.</summary>
        const float BoardSquare = 2.5f;

        Material matThirdMore;
        bool thirdMoreLooked;

        /// <summary>The material of these six skills (null if its shader is missing or did not compile: no marks then).</summary>
        Material ThirdMoreMaterial()
        {
            if (matThirdMore != null || thirdMoreLooked) return matThirdMore;
            thirdMoreLooked = true;
            var shader = Shader.Find("ChessFight/Sword Third More");
            if (shader == null) shader = Resources.Load<Shader>("SwordFightSkillFx/SwordThirdMore");
            if (shader == null || !shader.isSupported) return null;
            matThirdMore = new Material(shader) { hideFlags = HideFlags.HideAndDontSave, name = "Sword third more" };
            return matThirdMore;
        }

        void DestroyThirdMoreParts()
        {
            if (matThirdMore != null) Destroy(matThirdMore);
            DestroyRoseParts();   // the queen's chain (SwordFightSkillFx.RoseChain.cs)
            DestroyKeepParts();   // the rook's castle (SwordFightSkillFx.RookKeep.cs)
            DestroyShadeParts();  // the bishop's shadow (SwordFightSkillFx.ShadeBishop.cs)
            DestroyDarkParts();   // the queen's dark (SwordFightSkillFx.QueenDark.cs)
            DestroyCrownParts();   // the queen's swords (SwordFightSkillFx.QueenCrown.cs)
            DestroyCounterParts();   // the king's counter (SwordFightSkillFx.KingCounter.cs)
        }

        /// <summary>One quad of the shader: flat on the floor, a strip between two points, or upright toward the camera.</summary>
        sealed class MoreQuad
        {
            readonly Transform t;
            readonly MeshRenderer r;
            readonly MaterialPropertyBlock block = new MaterialPropertyBlock();
            readonly float seed;

            /// <summary>A strip's length over its width (the shader's _Reach for the strips), set by <see cref="LayStrip"/>.</summary>
            public float Aspect { get; private set; } = 1f;

            public MoreQuad(Kit kit, Material material, string name)
            {
                var go = new GameObject(name);
                go.transform.SetParent(kit.root, false);
                t = go.transform;
                go.AddComponent<MeshFilter>().sharedMesh = kit.meshQuad;
                r = go.AddComponent<MeshRenderer>();
                r.sharedMaterial = material;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
                r.enabled = false;   // nothing until it is laid and painted
                seed = Random.Range(0, 64);
            }

            /// <summary>Level, its middle at <paramref name="centre"/>, its own +y along <paramref name="along"/>; the
            /// skill's reach <paramref name="radius"/> m takes <paramref name="share"/> of its half side.</summary>
            public void Lay(Vector3 centre, Vector3 along, float radius, float share = ThirdReach)
            {
                if (t == null) return;
                along.y = 0f;
                if (along.sqrMagnitude < 1e-6f) along = Vector3.forward;
                float side = 2f * Mathf.Max(0.05f, radius) / Mathf.Max(0.05f, share);
                t.SetPositionAndRotation(centre, Quaternion.LookRotation(Vector3.up, along.normalized));
                t.localScale = new Vector3(side, side, 1f);
            }

            /// <summary>Level, longer along <paramref name="along"/> than across.</summary>
            public void LayOval(Vector3 centre, Vector3 along, float halfWide, float halfLong)
            {
                if (t == null) return;
                along.y = 0f;
                if (along.sqrMagnitude < 1e-6f) along = Vector3.forward;
                t.SetPositionAndRotation(centre, Quaternion.LookRotation(Vector3.up, along.normalized));
                t.localScale = new Vector3(2f * halfWide, 2f * halfLong, 1f);
            }

            /// <summary>A strip from one point to another, its face up as far as its way allows.</summary>
            public void LayStrip(Vector3 from, Vector3 to, float halfWidth)
            {
                if (t == null) return;
                Vector3 along = to - from;
                float len = along.magnitude;
                if (len < 1e-3f) { Aspect = 1f; t.localScale = Vector3.zero; return; }
                along /= len;
                Vector3 normal = Vector3.Cross(Vector3.Cross(along, Vector3.up), along);
                if (normal.sqrMagnitude < 1e-6f) normal = Vector3.forward;   // straight up or down
                t.SetPositionAndRotation((from + to) * 0.5f, Quaternion.LookRotation(normal.normalized, along));
                t.localScale = new Vector3(2f * halfWidth, len, 1f);
                Aspect = len / Mathf.Max(0.01f, 2f * halfWidth);
            }

            /// <summary>Upright, facing <paramref name="toEye"/> (turned about the vertical only).</summary>
            public void LayUp(Vector3 centre, Vector3 toEye, float halfWide, float halfHigh)
            {
                if (t == null) return;
                toEye.y = 0f;
                if (toEye.sqrMagnitude < 1e-6f) toEye = Vector3.forward;
                t.SetPositionAndRotation(centre, Quaternion.LookRotation(-toEye.normalized, Vector3.up));
                t.localScale = new Vector3(2f * halfWide, 2f * halfHigh, 1f);
            }

            /// <summary>Its look this frame, in a piece's colours.</summary>
            public void Paint(int kind, float fill, float alpha, Kit.Palette pal, float reach, float turn, float clock) =>
                Paint(kind, fill, alpha, Bright(pal.main, 1.5f), Bright(Color.Lerp(pal.light, Color.white, 0.35f), 1.7f), Bright(pal.deep, 0.5f), reach, turn, clock);

            /// <summary>Its look this frame. The colours are set every frame: SkillTeamTint turns them red on a foe's
            /// screen after this.</summary>
            public void Paint(int kind, float fill, float alpha, Color edge, Color lip, Color deep, float reach, float turn, float clock)
            {
                if (r == null) return;
                bool on = alpha > 0.004f;
                if (r.enabled != on) r.enabled = on;
                if (!on) return;
                block.SetColor(ThirdEdgeId, edge);
                block.SetColor(ThirdLipId, lip);
                block.SetColor(ThirdDeepId, deep);
                block.SetFloat(ThirdAlphaId, Mathf.Clamp01(alpha));
                block.SetFloat(ThirdKindId, kind);
                block.SetFloat(ThirdFillId, Mathf.Clamp01(fill));
                block.SetFloat(ThirdReachId, reach);
                block.SetFloat(ThirdTurnId, turn);
                block.SetFloat(ThirdClockId, clock);
                block.SetFloat(ThirdSeedId, seed);
                r.SetPropertyBlock(block);
            }

            static Color Bright(Color c, float k) => new Color(c.r * k, c.g * k, c.b * k, 1f);

            public void Destroy()
            {
                if (t != null) Object.Destroy(t.gameObject);
            }
        }

        /// <summary>A flat quad of the shader that plays once at a spot: <paramref name="life"/> seconds, its _Fill
        /// going 0..1 over them.</summary>
        void MoreOnce(int kind, Vector3 at, Vector3 along, float radius, float life, Kit.Palette pal, string name, float turn = 0f, float share = ThirdReach)
        {
            var material = ThirdMoreMaterial();
            if (material == null) return;
            var quad = new MoreQuad(kit, material, name);
            quad.Lay(at + Vector3.up * ThirdLift, along, radius, share);
            var fx = kit.Run(life, (x, d) =>
            {
                quad.Paint(kind, Mathf.Clamp01(x.age / Mathf.Max(0.02f, life)), 1f, pal, share, turn, x.age);
                return true;
            });
            fx.end = quad.Destroy;
        }

        // ---------------------------------------------------------------- each frame (ThirdMarks, WatchOne, EdgeMarks)

        /// <summary>The marks the other four pieces' third skills keep while they run (ThirdMarks).</summary>
        void ThirdPieceMarks(SwordFightSkills s)
        {
            switch (s.Piece)
            {
                case PieceKind.Rook: RookKeepMarks(s); break;
                case PieceKind.Bishop: BishopShadeMarks(s); break;
                case PieceKind.Queen: QueenChainMarks(s); break;
                // (The knight's path is drawn from its moves' moments: each strip is laid once.)
            }
        }

        /// <summary>성채검: the castle built on his sword, the sweep, the half circle on the floor (SwordFightSkillFx.RookKeep.cs).</summary>
        void RookKeepMarks(SwordFightSkills s)
        {
            if (s.Pawn == null || !KeepReady()) return;
            kit.Keep(s, KeepKeys[ThirdUse(s)], () => MakeRookKeep(s));   // (SwordFightSkillFx.KingDecree.cs)
        }

        /// <summary>그림자 비숍: the hole he goes down into, his shadow, his own night vision, the burst
        /// (SwordFightSkillFx.ShadeBishop.cs).</summary>
        void BishopShadeMarks(SwordFightSkills s)
        {
            if (s.Pawn == null || !ShadeReady()) return;
            kit.Keep(s, ShadeKeys[ThirdUse(s)], () => MakeShadeBishop(s));   // (SwordFightSkillFx.KingDecree.cs)
        }

        // ---------------------------------------------------------------- the moments (OnThirdFx)

        /// <summary>The moments of the six skills made after the king's; false for any other kind.</summary>
        bool OnThirdPieceFx(SfFxEvent e)
        {
            switch (e.kind)
            {
                // The rook (SwordFightSkillFx.RookKeep.cs): the sweep starts - a jolt (its blade is drawn from his state);
                // thrown by it - a real hit, with stone knocked off the great sword.
                case SfFxKind.RookKeepSweep: RookKeepSweepFx(e); return true;
                case SfFxKind.RookKeepHit: RealHit(e, 3, 0.18f); RookKeepHitFx(e); return true;
                // The knight.
                case SfFxKind.KnightMoonHop: KnightMoonHopFx(e); return true;
                case SfFxKind.KnightMoonCut:
                    if (e.by.Pawn != null) { Shake(e.by.Pawn, null, 0.08f, 6); Punch(e.by.Pawn, null, 2.5f, 10); }
                    return true;
                case SfFxKind.KnightMoonHit: RealHit(e, 3, 0.12f); return true;
                // The bishop.
                // (SwordFightSkillFx.ShadeBishop.cs; the dive is drawn from his state)
                case SfFxKind.BishopShadeDive: return true;
                case SfFxKind.BishopShadeLock: BishopShadeLockFx(e); return true;
                case SfFxKind.BishopShadeRise: BishopShadeRiseFx(e); return true;
                case SfFxKind.BishopShadeHit: RealHit(e, 3, 0.16f); return true;
                // The queen's chain.
                case SfFxKind.QueenChainThrow: QueenChainThrowFx(e); return true;
                case SfFxKind.QueenChainCatch: QueenChainCatchFx(e); return true;
                case SfFxKind.QueenChainMiss: return true;   // it falls slack and is drawn back in (its state)
                case SfFxKind.QueenChainHit: QueenChainHitFx(e); return true;
                // The reworked queen's F.
                case SfFxKind.QueenCrownCast:
                    // (The swords coming down are drawn from her state.)
                    if (e.by.Pawn != null) Punch(e.by.Pawn, null, 2.5f, 10);
                    return true;
                case SfFxKind.QueenCrownParry: QueenCrownStrikeFx(e); return true;
                case SfFxKind.QueenCrownBurst: QueenCrownBurstFx(e); return true;
                case SfFxKind.QueenCrownHit: QueenCrownHitFx(e); return true;
                // The reworked queen's E.
                case SfFxKind.QueenDarkCast:
                    if (e.by.Pawn != null && e.target != null) Punch(e.by.Pawn, e.target, 3f, 10);
                    return true;
                case SfFxKind.QueenDarkCut: QueenDarkCutFx(e); return true;
                case SfFxKind.QueenDarkHit: RealHit(e, 3, 0.14f); return true;
            }
            return false;
        }

        /// <summary>One knight's move made: the two strips of its L laid on the floor, drawn out from where it left,
        /// staying until the path is cut (by the clock: the same on every screen), then flashing and gone - or just gone
        /// if its knight is struck out of the skill first.</summary>
        void KnightMoonHopFx(SfFxEvent e)
        {
            var T = SwordFightSkills.Third;
            var pal = PieceColors(PieceKind.Knight);
            Vector3 f = Kit.FlatDir(e.dir, Vector3.forward), side = Vector3.Cross(Vector3.up, f);
            Vector3 end = e.at, corner = end - side * e.size, start = corner - f * T.knightAhead;
            corner.y = start.y = end.y;
            SparkLight(end + Vector3.up * 0.5f, 2.2f, 0.1f, 2.6f, pal.main);
            ThirdOnce(DiscPulse, end, f, 0.7f, 0.25f, pal, "Knight moon (landing)");
            var material = ThirdMoreMaterial();
            if (material == null) return;
            var owner = e.by;
            // This move was made at order * hopTime into the moves; the cut comes knightLinger after the last.
            float until = Mathf.Max(0.1f, (T.knightHops - e.order) * T.knightHopTime + T.knightLinger);
            var ahead = new MoreQuad(kit, material, "Knight moon (ahead)");
            var aside = new MoreQuad(kit, material, "Knight moon (aside)");
            Vector3 lift = Vector3.up * ThirdLift, turn = (end - corner).sqrMagnitude > 1e-4f ? (end - corner).normalized : side;
            // Each runs half a width past its end, so the corner of the L is whole.
            ahead.LayStrip(start + lift, corner + f * T.knightHalf + lift, T.knightHalf);
            aside.LayStrip(corner + lift, end + turn * T.knightHalf + lift, T.knightHalf);
            float broken = -1f;
            var fx = kit.Run(until + 0.32f, (x, d) =>
            {
                if (broken < 0f && x.age > 0.3f && x.age < until - 0.05f && (owner == null || owner.ThirdStage == SfThird.None)) broken = x.age;
                float alpha = broken >= 0f ? 1f - Mathf.Clamp01((x.age - broken) / 0.2f) : 1f - Mathf.Clamp01((x.age - until - 0.12f) / 0.18f);
                if (alpha <= 0f) return false;
                float flash = broken >= 0f || x.age < until ? 0f : 1f - Mathf.Clamp01((x.age - until) / 0.3f);
                ahead.Paint(MorePath, Mathf.Clamp01(x.age / 0.06f), alpha, pal, ahead.Aspect, flash, x.age);
                aside.Paint(MorePath, Mathf.Clamp01((x.age - 0.05f) / 0.05f), alpha, pal, aside.Aspect, flash, x.age);
                return true;
            });
            fx.end = () =>
            {
                ahead.Destroy();
                aside.Destroy();
            };
        }
    }
}
