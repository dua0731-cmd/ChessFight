using ChessFight.Game;
using ChessFight.Network;
using UnityEngine;
using UnityEngine.Rendering;
using Kit = ChessFight.RagdollLab.SkillInkKit;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// An enemy's skill landing on the player, as that player's own screen has it (R1229, 2027-01-01; the user: "이제 상대방 화면에 맞으면
    /// 그려지는 드로우 콜이랑 타격감 넣어줘 전에 한 번 넣었는데 새 스킬이 나왔으니까 업데이트 해야 해"). What was there before (R1107: the edges flush red, an
    /// arc on the side the blow came from) stays, for every skill and the ultimates; each skill of the reworked version now also
    /// does to the picture what it does to the piece: a cut opens across it, the floor cracks up into it, a shadow leaps from
    /// below, a chain of thorns is drawn tight and breaks. And the view itself is knocked the way the piece is (<see cref="Knock"/>).
    /// Half a second in all; nothing of it is a rule, and nothing goes over the wire: every PC hears every skill's moments already.
    /// One of these is one screen, as <see cref="SwordDarkView"/> is: the player's own (SwordFightSkillFx.HitScreen.cs) and the
    /// test scene's rival view (<see cref="SwordRivalView"/>) both draw through it, so what is filmed is what is played.
    /// The picture is ChessFight/Sword Hit Screen, one draw into that camera's picture only, under the HUD.
    /// </summary>
    public sealed class SwordHitView
    {
        /// <summary>How long the red lasts (s), and how red the edges are at most: a skill's, an ultimate's (R1107's).</summary>
        const float RedTime = 0.55f, RedUltTime = 0.85f, RedMost = 0.55f, RedUltMost = 0.75f;
        /// <summary>A mark is gone after this (s); the chain waits this long at most to be let go.</summary>
        const float MarkTime = 0.62f, ChainWait = 1.1f, ChainBreak = 0.34f;
        /// <summary>How the view is knocked: how fast it goes back and how fast it swings (per s).</summary>
        const float KnockFade = 11f, KnockSwing = 24f;

        static readonly int EdgeId = Shader.PropertyToID("_Edge"), LipId = Shader.PropertyToID("_Lip"), DeepId = Shader.PropertyToID("_Deep"),
            RedId = Shader.PropertyToID("_Red"), WhenId = Shader.PropertyToID("_When"), CutAId = Shader.PropertyToID("_CutA"), HowAId = Shader.PropertyToID("_HowA"),
            CutBId = Shader.PropertyToID("_CutB"), HowBId = Shader.PropertyToID("_HowB"), CrackId = Shader.PropertyToID("_Crack"), RiseId = Shader.PropertyToID("_Rise"),
            FloorId = Shader.PropertyToID("_Floor"), RushId = Shader.PropertyToID("_Rush"), HoofId = Shader.PropertyToID("_Hoof"), ChainId = Shader.PropertyToID("_Chain"), StarId = Shader.PropertyToID("_Star");

        /// <summary>What one skill does to the picture. Places in half screen heights from its middle, x as a share of half its
        /// width, for a blow that goes to the right; the other way it is mirrored.</summary>
        struct Mark
        {
            public Vector4 cutA, cutB;      // from, to
            public Vector4 howA, howB;      // bow, half width, after (s), how rough
            public Vector4 crack;           // -, -, its size (1: 4.25 m each way from their feet), how much
            public Vector4 star;            // at, size, how much
            public float rise, rush, hoof, chain;
            public Color edge, lip, deep;
        }

        Mark mark;
        float markAt = 99f, markLasts, seed;
        bool chained;
        float broken;          // s since the chain was let go (below 0: not yet)
        Vector3 floor;         // under them as they were struck: the cracks lie there
        float redAt = 99f, redLasts, redPeak;
        Vector3 from;          // where whoever struck stood
        bool hasFrom;
        Vector3 knockWay;      // the world's way of the last knock, and how hard (degrees)
        float knockAt = 99f, knock;
        RagdollPawn who;

        Material material;
        MaterialPropertyBlock block;
        Mesh whole;
        bool looked;

        /// <summary>Something is on the screen now.</summary>
        public bool On => redAt < redLasts || markAt < markLasts;
        /// <summary>How red its edges are now (for the check).</summary>
        public float Red => Level();
        /// <summary>A mark of a skill's own is on it (for the check).</summary>
        public bool Marked => markAt < markLasts;

        public void Reset()
        {
            markAt = redAt = knockAt = 99f;
            markLasts = redLasts = 0f;
            chained = false;
        }

        public void Destroy()
        {
            Reset();
            if (material != null) Object.Destroy(material);
            if (whole != null) Object.Destroy(whole);
            material = null;
            whole = null;
            looked = false;
        }

        // ---------------------------------------------------------------- what struck

        /// <summary>The moments that are an enemy's skill landing on a piece (target: the piece). Not the sword's own cut (R808 has its
        /// own), not a block, not the bishop's slow (it follows his pin).</summary>
        public static bool Lands(SfFxKind kind)
        {
            switch (kind)
            {
                case SfFxKind.KingCounterHit: case SfFxKind.KingRepel: case SfFxKind.KingLandHit:
                case SfFxKind.QueenHit: case SfFxKind.QueenCut:
                case SfFxKind.RookHit:
                case SfFxKind.BishopPin: case SfFxKind.BishopHit: case SfFxKind.BishopSlideHit: case SfFxKind.BishopCatch:
                case SfFxKind.KnightHit: case SfFxKind.KnightKickHit:
                case SfFxKind.PawnHit: case SfFxKind.PawnBounce:
                case SfFxKind.UltHit:
                case SfFxKind.KingDecreeDown: case SfFxKind.KingDecreeHit:   // the reworked version's own
                case SfFxKind.RookKeepHit: case SfFxKind.KnightMoonHit: case SfFxKind.BishopShadeHit:
                case SfFxKind.QueenChainCatch: case SfFxKind.QueenChainHit:
                case SfFxKind.QueenCrownHit: case SfFxKind.QueenDarkHit:
                case SfFxKind.QueenCrownParry:   // a sword of her crown strikes whoever comes near
                    return true;
                default:
                    return false;
            }
        }

        /// <summary>An enemy's skill has landed on the piece this screen is played with. <paramref name="foe"/>: its colours are to be a
        /// foe's here (R534: red), as every other effect of that skill on this screen is.</summary>
        public void Strike(SfFxEvent e, Camera cam, bool foe)
        {
            var by = e.by != null ? e.by.Pawn : null;
            Redden(by, e.target, e.at, e.kind == SfFxKind.UltHit);
            Vector3 way = e.dir;
            if (way.sqrMagnitude < 1e-4f && by != null && e.target != null) way = e.target.Hips.position - by.Hips.position;
            Jolt(e.kind, way);
            if (e.kind == SfFxKind.QueenChainHit && chained && markAt < markLasts)
            {
                // Let go: the same chain breaks, it is not drawn anew.
                broken = 0f;
                markLasts = markAt + ChainBreak;
                return;
            }
            if (!(Look(e.kind, cam, way, e.order) is Mark m)) return;
            if (foe)
            {
                m.edge = SkillTeamTint.Red(m.edge);
                m.lip = SkillTeamTint.Red(m.lip);
                m.deep = SkillTeamTint.Red(m.deep);
            }
            mark = m;
            markAt = 0f;
            seed = Random.Range(0f, 40f);
            if (m.crack.w > 0f) floor = Kit.FloorUnder(e.target != null ? e.target.Hips.position : e.at, 1.5f);
            chained = m.chain > 0f;
            broken = e.kind == SfFxKind.QueenChainHit ? 0f : -1f;
            markLasts = !chained ? MarkTime : broken < 0f ? ChainWait : ChainBreak;
        }

        /// <summary>An ultimate has struck it: the red alone (they have pictures of their own).</summary>
        public void StrikeUlt(RagdollPawn by, RagdollPawn target)
        {
            Redden(by, target, target != null ? target.Hips.position : Vector3.zero, true);
            if (by != null && target != null) Jolt(SfFxKind.UltHit, target.Hips.position - by.Hips.position);
        }

        void Redden(RagdollPawn by, RagdollPawn target, Vector3 at, bool ultimate)
        {
            // A second blow while the first still shows: again from the start, never weaker than what is left of the first.
            redPeak = Mathf.Max(ultimate ? RedUltMost : RedMost, Level());
            redLasts = ultimate ? RedUltTime : RedTime;
            redAt = 0f;
            who = target;
            hasFrom = by != null;
            from = by != null ? by.Hips.position : at;
        }

        /// <summary>0..peak: up in 0.06 s, then an eased fall over the rest.</summary>
        float Level()
        {
            if (redAt < 0f || redAt >= redLasts || redLasts <= 0f) return 0f;
            const float rise = 0.06f;
            float k = redAt < rise ? redAt / rise : 1f - (redAt - rise) / (redLasts - rise);
            return redPeak * k * k;
        }

        // ---------------------------------------------------------------- each skill's mark

        static Color Times(Color c, float k) => new Color(c.r * k, c.g * k, c.b * k, 1f);

        /// <summary>A skill's own mark on the picture; null for one that has none (the red alone).</summary>
        static Mark? Look(SfFxKind kind, Camera cam, Vector3 way, int order)
        {
            var m = new Mark { crack = new Vector4(0f, 0f, 1f, 0f), star = new Vector4(0f, 0f, 0.3f, 0f) };
            float side = 1f;
            if (cam != null) side = Vector3.Dot(way, cam.transform.right) >= 0f ? 1f : -1f;
            float wide = cam != null ? Mathf.Max(1f, cam.aspect) : 16f / 9f;
            Vector4 Line(float x0, float y0, float x1, float y1) => new Vector4(x0 * wide * side, y0, x1 * wide * side, y1);
            Vector4 How(float bow, float half, float after = 0f, float rough = 0f) => new Vector4(bow * side, half, after, rough);
            void Colors(PieceKind piece)
            {
                var pal = SwordFightSkillFx.CardColors(piece);
                m.edge = Times(pal.main, 1.25f);
                m.lip = Times(Color.Lerp(pal.light, Color.white, 0.35f), 1.35f);
                m.deep = Times(pal.deep, 0.35f);
            }
            void Gold()
            {
                // The king's: an old gold lit from inside (as his 왕명 and his shield are).
                Colors(PieceKind.King);
                m.edge = Times(Color.Lerp(SwordFightSkillFx.CardColors(PieceKind.King).main, new Color(1f, 0.64f, 0.20f), 0.6f), 1.3f);
            }
            switch (kind)
            {
                // 왕명: his sword comes down on them; then the full turn, level across everything.
                case SfFxKind.KingDecreeDown:
                    Gold();   // (the floor's own cracks are his skill's: KingDecree.cs)
                    m.cutA = Line(0.10f, 1.12f, 0.0f, -0.92f);
                    m.howA = How(0.03f, 0.013f);
                    return m;
                case SfFxKind.KingDecreeHit:
                    Gold();
                    m.cutA = Line(-1.06f, 0.10f, 1.06f, -0.16f);
                    m.howA = How(0.12f, 0.021f);
                    return m;
                // 왕의 반격: his answer to a cut, down across.
                case SfFxKind.KingCounterHit:
                    Gold();
                    m.cutA = Line(-0.92f, 0.86f, 0.92f, -0.80f);
                    m.howA = How(0.07f, 0.019f);
                    return m;
                // 왕의 귀환, the rook's wave: the floor under them breaks.
                case SfFxKind.KingLandHit:
                    Gold();
                    m.crack = new Vector4(0f, 0f, 0.80f, 1f);
                    return m;
                case SfFxKind.RookHit:
                    Stone();
                    m.crack = new Vector4(0f, 0f, 0.95f, 1f);
                    return m;
                // 성채검: a wall of a sword, broad and torn.
                case SfFxKind.RookKeepHit:
                    Stone();
                    m.cutA = Line(-1.08f, 0.30f, 1.08f, -0.26f);
                    m.howA = How(0.20f, 0.040f, 0f, 1f);
                    return m;
                // 두 칼 던지기: the two swords cross in them.
                case SfFxKind.BishopHit:
                    Colors(PieceKind.Bishop);
                    m.cutA = Line(-0.80f, 0.90f, 0.80f, -0.90f);
                    m.howA = How(0.05f, 0.016f);
                    m.cutB = Line(0.80f, 0.90f, -0.80f, -0.90f);
                    m.howB = How(-0.05f, 0.016f, 0.05f);
                    return m;
                // 대각선 미끄럼: he goes past them along his diagonal and shoves: the two lines he leaves, and the picture dragged after him.
                case SfFxKind.BishopSlideHit:
                    Colors(PieceKind.Bishop);
                    m.rush = 0.8f;
                    m.cutA = Line(-1.06f, -0.22f, 0.70f, -0.92f);
                    m.howA = How(0.03f, 0.010f);
                    m.cutB = Line(-0.80f, -0.08f, 0.98f, -0.78f);
                    m.howB = How(0.03f, 0.007f, 0.03f);
                    return m;
                // 그림자 비숍: out of the floor right under them.
                case SfFxKind.BishopShadeHit:
                    Colors(PieceKind.Bishop);
                    m.deep = new Color(0.15f, 0.15f, 0.18f, 1f);
                    m.rise = 1f;
                    m.cutA = Line(0.07f, -1.12f, -0.05f, 1.06f);
                    m.howA = How(0.05f, 0.018f, 0.02f);
                    return m;
                // The knight: the fork's two lines from where he lands; his hooves; 달빛 행마, two sickles.
                case SfFxKind.KnightHit:
                    Amber();
                    m.cutA = Line(-0.06f, -1.02f, -0.66f, 0.86f);
                    m.howA = How(-0.05f, 0.013f);
                    m.cutB = Line(0.06f, -1.02f, 0.66f, 0.86f);
                    m.howB = How(0.05f, 0.013f, 0.03f);
                    return m;
                case SfFxKind.KnightKickHit:
                    Amber();
                    m.rush = 1f;
                    m.hoof = 1f;
                    return m;
                case SfFxKind.KnightMoonHit:
                    Amber();
                    m.cutA = order % 2 == 0 ? Line(-0.86f, 0.62f, 0.74f, -0.72f) : Line(-0.86f, -0.62f, 0.74f, 0.72f);
                    m.howA = How(order % 2 == 0 ? 0.42f : -0.42f, 0.019f);
                    m.cutB = order % 2 == 0 ? Line(0.90f, 0.50f, -0.62f, -0.80f) : Line(0.90f, -0.50f, -0.62f, 0.80f);
                    m.howB = How(order % 2 == 0 ? 0.36f : -0.36f, 0.014f, 0.055f);
                    return m;
                // 왕관 검진: one of the eight goes through them; 막기: one of them strikes out from her.
                case SfFxKind.QueenCrownHit:
                    Colors(PieceKind.Queen);
                    m.cutA = Line(-0.26f, 1.10f, 0.20f, -1.10f);
                    m.howA = How(0f, 0.016f);
                    m.star = new Vector4(-0.03f * wide * side, 0.02f, 0.62f, 1f);
                    return m;
                case SfFxKind.QueenCrownParry:
                    Colors(PieceKind.Queen);
                    m.cutA = Line(-1.04f, 0.42f, 0.30f, -0.14f);
                    m.howA = How(0.02f, 0.012f);
                    m.star = new Vector4(0.02f * wide * side, -0.02f, 0.40f, 0.8f);
                    return m;
                // 장미 사슬검.
                case SfFxKind.QueenChainCatch:
                case SfFxKind.QueenChainHit:
                    m.edge = SwordFightSkillFx.RoseMain;
                    m.lip = SwordFightSkillFx.RoseHot;
                    m.deep = SwordFightSkillFx.RoseDark;
                    m.chain = 1f;
                    return m;
                // 암전: its own black opens along her cut (SwordDarkView); what is left of that line once the world is back.
                case SfFxKind.QueenDarkHit:
                    m.edge = new Color(1.25f, 0.10f, 0.06f, 1f);
                    m.lip = new Color(1.35f, 0.95f, 0.50f, 1f);
                    m.deep = new Color(0.10f, 0f, 0f, 1f);
                    m.cutA = Line(-1.04f, 0.62f, 1.04f, -0.62f);
                    m.howA = How(0f, 0.017f, 0.10f);
                    return m;
                default:
                    return null;
            }

            void Stone()
            {
                Colors(PieceKind.Rook);
                m.edge = Times(Color.Lerp(SwordFightSkillFx.CardColors(PieceKind.Rook).main, new Color(1f, 0.60f, 0.27f), 0.62f), 1.25f);
                m.deep = new Color(0.10f, 0.075f, 0.06f, 1f);
            }
            void Amber()
            {
                m.edge = SwordFightSkillFx.KnightAmber;
                m.lip = SwordFightSkillFx.KnightHot;
                m.deep = new Color(0.10f, 0.055f, 0.02f, 1f);
            }
        }

        // ---------------------------------------------------------------- the view is knocked

        /// <summary>How hard each skill knocks the view (degrees at most), and what it adds to the push's own way (up: down on them or up
        /// from below).</summary>
        static float Knock(SfFxKind kind, out float up)
        {
            up = 0f;
            switch (kind)
            {
                case SfFxKind.RookKeepHit: return 2.6f;
                case SfFxKind.KingDecreeHit: return 2.3f;
                case SfFxKind.KingDecreeDown: up = -1.6f; return 2.0f;
                case SfFxKind.QueenDarkHit: return 2.2f;
                case SfFxKind.BishopShadeHit: up = 1.8f; return 2.2f;
                case SfFxKind.KingCounterHit: case SfFxKind.KnightMoonHit: case SfFxKind.QueenCrownHit: return 2.0f;
                case SfFxKind.RookHit: case SfFxKind.KingLandHit: case SfFxKind.KnightHit: up = 1.0f; return 1.8f;
                case SfFxKind.QueenChainCatch: return 1.6f;
                case SfFxKind.QueenChainHit: up = -1.2f; return 1.7f;
                case SfFxKind.QueenCrownParry: return 1.2f;
                case SfFxKind.UltHit: return 2.4f;
                default: return 1.7f;
            }
        }

        void Jolt(SfFxKind kind, Vector3 way)
        {
            float hard = Knock(kind, out float up);
            float left = knock * Mathf.Exp(-knockAt * KnockFade);
            if (hard < left) return;
            way.y = 0f;
            way = way.sqrMagnitude > 1e-4f ? way.normalized : Vector3.zero;
            if (kind == SfFxKind.QueenChainCatch) way = -way;   // (thrown at them, and it draws them back to her)
            knockWay = (way + Vector3.up * up).normalized;
            knock = hard;
            knockAt = 0f;
        }

        void StepKnock(Camera cam, float dt)
        {
            if (knockAt > 0.6f) return;
            knockAt += dt;
            // Over at once and back with one small swing past its place: the head thrown, not a tremble (that is Shake's).
            float k = Mathf.Clamp01(knockAt / 0.022f) * Mathf.Exp(-knockAt * KnockFade) * Mathf.Cos(knockAt * KnockSwing);
            float a = knock * k * GameSettings.ShakeScale;
            if (Mathf.Abs(a) < 1e-3f) return;
            var t = cam.transform;
            float x = Vector3.Dot(knockWay, t.right), y = knockWay.y, z = Vector3.Dot(knockWay, Vector3.ProjectOnPlane(t.forward, Vector3.up).normalized);
            t.position += (t.right * x + Vector3.up * (y * 0.8f) + t.forward * (z * 0.6f)) * (a * 0.045f);
            t.rotation *= Quaternion.Euler((-y * 0.9f + z * 0.45f) * a, x * a * 0.8f, -x * a * 0.9f);
        }

        // ---------------------------------------------------------------- each frame

        /// <summary>Every frame, once this camera is where it stays: knocks it, and draws into its picture. <paramref name="viewer"/>: the
        /// piece this screen is played with (null: nobody's: nothing). <paramref name="dt"/>: the effects' time, which a hit's stop
        /// does not stop.</summary>
        public void Step(RagdollPawn viewer, Camera cam, float dt)
        {
            if (viewer == null || cam == null || who != null && viewer != who) { Reset(); who = viewer; return; }
            bool red = redAt < redLasts, marked = markAt < markLasts;
            if (red) redAt += dt;
            if (marked)
            {
                markAt += dt;
                if (chained && broken >= 0f) broken += dt;
                else if (chained && markAt > ChainWait - ChainBreak) broken = 0f;   // (never let go of: it was cut off)
            }
            StepKnock(cam, dt);
            if (red || marked) Draw(viewer, cam);
        }

        void Draw(RagdollPawn viewer, Camera cam)
        {
            if (Made() == null) return;
            float flash = GameSettings.FlashScale, level = Level() * flash;
            float fade = markAt < markLasts ? 1f - Mathf.Clamp01((markAt - (markLasts - 0.12f)) / 0.12f) : 0f;
            // Which way it came from, round the way the camera looks (0: before it, up in the picture).
            float angle = 0f, arc = 0f;
            Vector3 way = from - viewer.Hips.position, fwd = cam.transform.forward, right = cam.transform.right;
            way.y = fwd.y = right.y = 0f;
            if (hasFrom && way.sqrMagnitude > 0.01f && fwd.sqrMagnitude > 1e-4f)
            {
                angle = Mathf.Atan2(Vector3.Dot(way, right.normalized), Vector3.Dot(way, fwd.normalized));
                arc = Mathf.Clamp01(level * 1.5f);
            }
            float slack = chained ? 1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(markAt / 0.11f)) : 1f;
            float apart = chained && broken >= 0f ? 1f - Mathf.Exp(-broken * 9f) : 0f;
            block.SetVector(RedId, new Vector4(level, angle, arc, 0f));
            block.SetVector(WhenId, new Vector4(markAt, seed, fade * Mathf.Lerp(0.35f, 1f, flash), 0f));
            block.SetColor(EdgeId, mark.edge);
            block.SetColor(LipId, mark.lip);
            block.SetColor(DeepId, mark.deep);
            block.SetVector(CutAId, mark.cutA);
            block.SetVector(HowAId, mark.howA);
            block.SetVector(CutBId, mark.cutB);
            block.SetVector(HowBId, mark.howB);
            block.SetVector(CrackId, new Vector4(seed, 0f, mark.crack.z, mark.crack.w));
            block.SetVector(FloorId, floor);
            block.SetFloat(HoofId, mark.hoof);
            block.SetFloat(RiseId, mark.rise);
            block.SetVector(RushId, RushWay(cam));
            block.SetVector(ChainId, new Vector4(slack, apart, mark.chain, 0f));
            block.SetVector(StarId, mark.star);
            Graphics.DrawMesh(whole, Matrix4x4.identity, material, 0, cam, 0, block, ShadowCastingMode.Off, false);
        }

        /// <summary>The way it ran into them, in the picture: aside, and into it (away from the eye) or out of it.</summary>
        Vector4 RushWay(Camera cam)
        {
            if (mark.rush <= 0f) return new Vector4(1f, 0f, 0f, 0f);
            Vector3 fwd = Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up).normalized;
            var way = new Vector2(Vector3.Dot(knockWay, cam.transform.right), Vector3.Dot(knockWay, fwd));
            way = way.sqrMagnitude > 1e-4f ? way.normalized : Vector2.right;
            return new Vector4(way.x, way.y, mark.rush, 0f);
        }

        Material Made()
        {
            if (material != null || looked) return material;
            looked = true;
            var shader = Shader.Find("ChessFight/Sword Hit Screen");
            if (shader == null) shader = Resources.Load<Shader>("SwordFightSkillFx/SwordHitScreen");
            if (shader == null || !shader.isSupported) return null;
            material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave, name = "Sword hit screen" };
            material.SetTexture("_CrackTex", Resources.Load<Texture2D>("SwordFightSkillFx/SwordDecreeCracks"));
            block = new MaterialPropertyBlock();
            whole = new Mesh { hideFlags = HideFlags.HideAndDontSave, name = "Whole picture" };
            whole.vertices = new[] { new Vector3(-1f, -1f), new Vector3(1f, -1f), new Vector3(1f, 1f), new Vector3(-1f, 1f) };
            whole.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            whole.bounds = new Bounds(Vector3.zero, Vector3.one * 1e6f);   // (never left out: it is wherever the camera is)
            return material;
        }

        /// <summary>For the warm-up: its material and mesh, nothing on them (all of its numbers are 0 until something strikes).</summary>
        public void Warm(System.Action<Material, Mesh> pair) { if (Made() != null) pair(material, whole); }
    }
}
