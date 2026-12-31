using ChessFight.Network;
using UnityEngine;
using Kit = ChessFight.RagdollLab.SkillInkKit;
using Object = UnityEngine.Object;
using Random = UnityEngine.Random;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// 2026-12-29 (개편판, SwordFeature.Third; the user: "추가로 만들어서 해야지 색만 그 기물 기존 색으로 해주고"): what the third
    /// skills look like - a look of their own (the shader ChessFight/Sword Third, Resources/SwordFightSkillFx/SwordThird),
    /// in the colours their piece's skills already wear (<see cref="PieceColors"/>).
    /// Every mark is one flat disc the shader draws on (<see cref="ThirdDisc"/>), made under the kit's root while its
    /// piece is the kit's owner, with its three colours set anew each frame - so a foe's turns red on the other side's
    /// screens the way every other skill's does (SkillTeamTint), with nothing done for it here.
    /// The king's 왕명 has a file and a shader of its own since 2026-12-31 (SwordFightSkillFx.KingDecree.cs, ChessFight/Sword
    /// Decree).
    /// No sounds: the third skills' are still to be made and picked by ear (the moments find no clip and stay quiet).
    /// Not seen in Unity yet.
    /// </summary>
    public partial class SwordFightSkillFx
    {
        /// <summary>The share of a disc's half side its skill's reach takes (the shader's _Reach): the rest is room for
        /// the rim's glow.</summary>
        const float ThirdReach = 0.9f;
        /// <summary>How far over the floor a mark lies (m).</summary>
        const float ThirdLift = 0.03f;

        static readonly int ThirdEdgeId = Shader.PropertyToID("_Edge"), ThirdLipId = Shader.PropertyToID("_Lip"),
            ThirdDeepId = Shader.PropertyToID("_Deep"), ThirdAlphaId = Shader.PropertyToID("_Alpha"),
            ThirdKindId = Shader.PropertyToID("_Kind"), ThirdFillId = Shader.PropertyToID("_Fill"),
            ThirdReachId = Shader.PropertyToID("_Reach"), ThirdTurnId = Shader.PropertyToID("_Turn"),
            ThirdClockId = Shader.PropertyToID("_Clock"), ThirdSeedId = Shader.PropertyToID("_Seed");

        // The shader's kinds.
        const int DiscSeal = 0, DiscShock = 1, DiscSweep = 2, DiscPulse = 3;

        Material matThird;
        bool thirdLooked;

        /// <summary>The third skills' material (null if its shader is missing: no marks then).</summary>
        Material ThirdMaterial()
        {
            if (matThird != null || thirdLooked) return matThird;
            thirdLooked = true;
            var shader = Shader.Find("ChessFight/Sword Third");
            if (shader == null) shader = Resources.Load<Shader>("SwordFightSkillFx/SwordThird");
            if (shader == null || !shader.isSupported) return null;
            matThird = new Material(shader) { hideFlags = HideFlags.HideAndDontSave, name = "Sword third" };
            return matThird;
        }

        void DestroyThirdParts()
        {
            if (matThird != null) Destroy(matThird);
            DestroyDecreeParts();      // the king's (SwordFightSkillFx.KingDecree.cs)
            DestroyThirdMoreParts();   // the other pieces' (SwordFightSkillFx.ThirdPieces.cs)
        }

        /// <summary>One flat disc of the third skills' shader, lying level: on the floor, or at a blade's height.</summary>
        sealed class ThirdDisc
        {
            readonly Transform t;
            readonly MeshRenderer r;
            readonly MaterialPropertyBlock block = new MaterialPropertyBlock();
            readonly float seed;

            public ThirdDisc(Kit kit, Material material, string name)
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
                seed = Random.Range(0, 64);   // a whole number (the shock's seams are cut in whole sectors)
            }

            /// <summary>Level, its middle at <paramref name="centre"/>, its own +y along <paramref name="along"/>, its
            /// skill's reach <paramref name="radius"/> m.</summary>
            public void Lay(Vector3 centre, Vector3 along, float radius)
            {
                if (t == null) return;
                along.y = 0f;
                if (along.sqrMagnitude < 1e-6f) along = Vector3.forward;
                float side = 2f * Mathf.Max(0.05f, radius) / ThirdReach;
                t.SetPositionAndRotation(centre, Quaternion.LookRotation(Vector3.up, along.normalized));
                t.localScale = new Vector3(side, side, 1f);
            }

            /// <summary>Its look this frame. The colours are set every frame: SkillTeamTint turns them red on a foe's
            /// screen after this, and reads the material's own when a block's colour was not set again.</summary>
            public void Paint(int kind, float fill, float alpha, Kit.Palette pal, float turn, float clock)
            {
                if (r == null) return;
                bool on = alpha > 0.004f;
                if (r.enabled != on) r.enabled = on;
                if (!on) return;
                block.SetColor(ThirdEdgeId, Bright(pal.main, 1.5f));
                block.SetColor(ThirdLipId, Bright(Color.Lerp(pal.light, Color.white, 0.35f), 1.7f));
                block.SetColor(ThirdDeepId, Bright(pal.deep, 0.5f));
                block.SetFloat(ThirdAlphaId, Mathf.Clamp01(alpha));
                block.SetFloat(ThirdKindId, kind);
                block.SetFloat(ThirdFillId, Mathf.Clamp01(fill));
                block.SetFloat(ThirdReachId, ThirdReach);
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

        // ---------------------------------------------------------------- each frame (WatchOne)

        /// <summary>The marks a third skill keeps on the floor while it runs. On every screen.</summary>
        void ThirdMarks(SwordFightSkills s)
        {
            if (s.ThirdStage == SfThird.None) return;
            switch (s.Piece)
            {
                case PieceKind.King: KingDecreeMarks(s); break;
                default: ThirdPieceMarks(s); break;   // the rook's, the bishop's, the queen's (SwordFightSkillFx.ThirdPieces.cs)
            }
        }

        // ---------------------------------------------------------------- the moments (DrawFx)

        /// <summary>The third skills' moments and 연계 베기's; false for any other kind.</summary>
        bool OnThirdFx(SfFxEvent e)
        {
            switch (e.kind)
            {
                case SfFxKind.ThirdCast: return true;   // its marks are drawn from its state (ThirdMarks)
                case SfFxKind.ComboCut: ComboCutFx(e); return true;
                case SfFxKind.KingDecreeStrike: KingDecreeStrikeFx(e); return true;
                case SfFxKind.KingDecreeDown: KingDecreeDownFx(e); return true;
                case SfFxKind.KingDecreePlant: KingDecreePlantFx(e); return true;
                case SfFxKind.KingDecreeSpin: KingDecreeSpinFx(e); return true;
                // Cut by the turn: a sword's cut landing (chips of its own wood, a hold, a shake), as every real hit.
                case SfFxKind.KingDecreeHit: RealHit(e, 3, 0.14f); return true;
            }
            // The six skills made after it (SwordFightSkillFx.ThirdPieces.cs).
            return OnThirdPieceFx(e);
        }

        /// <summary>A disc that plays once at a spot: <paramref name="life"/> seconds from nothing to gone.</summary>
        void ThirdOnce(int kind, Vector3 at, Vector3 along, float radius, float life, Kit.Palette pal, string name)
        {
            var material = ThirdMaterial();
            if (material == null) return;
            var disc = new ThirdDisc(kit, material, name);
            disc.Lay(at + Vector3.up * ThirdLift, along, radius);
            var fx = kit.Run(life, (x, d) =>
            {
                disc.Paint(kind, Mathf.Clamp01(x.age / Mathf.Max(0.02f, life)), 1f, pal, 0f, x.age);
                return true;
            });
            fx.end = disc.Destroy;
        }

        /// <summary>연계 베기 (SwordFeature.Combo): a cut that landed inside the window a skill's hit opened, and threw
        /// further for it - on top of the cut's own hit, a ring at the struck piece's feet and a light where it was cut,
        /// in the cutter's piece's colours.</summary>
        void ComboCutFx(SfFxEvent e)
        {
            if (e.target == null || e.by.Pawn == null) return;
            var pal = PieceColors(e.by.Piece);
            ThirdOnce(DiscPulse, Kit.FloorUnder(e.target.Hips.position, 1.5f), Kit.FlatDir(e.dir, Vector3.forward), 1.1f, 0.3f, pal, "Combo cut");
            SparkLight(e.at, 2.4f, 0.12f, 2.8f, pal.main);
            Shake(e.by.Pawn, e.target, 0.09f, 7);
            Punch(e.by.Pawn, e.target, 2.5f, 10);
        }
    }
}
