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
            MoreStar = 7, MoreBurst = 8, MoreSword = 9, MoreDark = 10, MoreEyes = 11, MoreCell = 12;

        /// <summary>The board's squares (m): the ones the bishop's shadow lights as it passes under them.</summary>
        const float BoardSquare = 2.5f;

        // The eyes of 암전: red on every screen.
        static readonly Color EyeEdge = new Color(2.2f, 0.12f, 0.08f, 1f), EyeLip = new Color(2.6f, 0.9f, 0.5f, 1f), EyeDeep = new Color(0.25f, 0f, 0f, 1f);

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

        /// <summary>성채검: the half circle ahead filling through the windup, the blade's line going round it, both gone
        /// through the recovery.</summary>
        void RookKeepMarks(SwordFightSkills s)
        {
            var material = ThirdMoreMaterial();
            if (material == null || s.Pawn == null) return;
            var owner = s;
            kit.Keep(s, "rook keep", () =>
            {
                var f = new Kit.Fx();
                var fan = new MoreQuad(kit, material, "Rook keep (fan)");
                var scythe = new MoreQuad(kit, material, "Rook keep (sweep)");
                float released = -1f, fanFill = 0f, fanAlpha = 0f, cutFill = 0f, cutAlpha = 0f;
                Vector3 centre = Kit.FloorUnder(owner.Pawn.Hips.position, 1.5f), along = Kit.FlatDir(owner.ThirdDir, Vector3.forward);
                f.end = () =>
                {
                    fan.Destroy();
                    scythe.Destroy();
                };
                f.step = (x, d) =>
                {
                    bool held = owner != null && owner.Pawn != null && kit.Held(x) && owner.ThirdStage != SfThird.None;
                    if (!held && released < 0f) released = x.age;
                    float gone = released < 0f ? 0f : Mathf.Clamp01((x.age - released) / 0.2f);
                    if (gone >= 1f) return false;
                    var T = SwordFightSkills.Third;
                    if (held)
                    {
                        along = Kit.FlatDir(owner.ThirdDir, Vector3.forward);
                        centre = owner.ThirdStage == SfThird.Windup ? Kit.FloorUnder(owner.Pawn.Hips.position, 1.5f) : owner.ThirdAt;
                        switch (owner.ThirdStage)
                        {
                            case SfThird.Windup:
                                fanFill = Mathf.Clamp01(owner.ThirdTime / Mathf.Max(0.05f, T.rookWindup));
                                fanAlpha = Mathf.Clamp01(owner.ThirdTime / 0.12f);
                                cutFill = cutAlpha = 0f;
                                break;
                            case SfThird.Active:
                                fanFill = fanAlpha = 1f;
                                cutFill = owner.RookSweep;
                                cutAlpha = 1f;
                                break;
                            default:
                                fanFill = 1f;
                                fanAlpha = 1f - Mathf.Clamp01(owner.ThirdTime / 0.25f);
                                cutFill = 1f;
                                cutAlpha = 1f - Mathf.Clamp01(owner.ThirdTime / 0.2f);
                                break;
                        }
                    }
                    var pal = PieceColors(PieceKind.Rook);
                    float left = 1f - gone;
                    fan.Lay(centre + Vector3.up * ThirdLift, along, T.rookRadius);
                    fan.Paint(MoreFan, fanFill, fanAlpha * left, pal, ThirdReach, 0f, x.age);
                    // The blade goes low: a hand over the floor.
                    scythe.Lay(centre + Vector3.up * 0.22f, along, T.rookRadius);
                    scythe.Paint(MoreScythe, cutFill, cutAlpha * left, pal, ThirdReach, 0f, x.age);
                    return true;
                };
                return f;
            });
        }

        /// <summary>그림자 비숍: his shadow on the floor over where he is under it, the squares it passes lit one after
        /// another, and the spot where he will come up - a ring closing on the burst's reach, the floor in it white.</summary>
        void BishopShadeMarks(SwordFightSkills s)
        {
            var material = ThirdMoreMaterial();
            if (material == null || s.Pawn == null) return;
            var owner = s;
            kit.Keep(s, "bishop shade", () =>
            {
                var f = new Kit.Fx();
                var shade = new MoreQuad(kit, material, "Bishop shade (shadow)");
                var spot = new MoreQuad(kit, material, "Bishop shade (spot)");
                float released = -1f, shadeAlpha = 0f, spotFill = 0f, spotAlpha = 0f;
                Vector3 at = owner.ThirdAt, along = Kit.FlatDir(owner.ThirdDir, Vector3.forward);
                int cellX = int.MinValue, cellZ = int.MinValue;
                f.end = () =>
                {
                    shade.Destroy();
                    spot.Destroy();
                };
                f.step = (x, d) =>
                {
                    bool held = owner != null && owner.Pawn != null && kit.Held(x) && owner.ThirdStage != SfThird.None;
                    if (!held && released < 0f) released = x.age;
                    float gone = released < 0f ? 0f : Mathf.Clamp01((x.age - released) / 0.2f);
                    if (gone >= 1f) return false;
                    var T = SwordFightSkills.Third;
                    var pal = PieceColors(PieceKind.Bishop);
                    bool under = held && owner.ThirdStage == SfThird.Active;
                    bool locked = under && owner.ThirdDetail == SwordFightSkills.ThirdLockText;
                    if (under)
                    {
                        // (Between two of the host's packets a client's shadow runs on at its speed.)
                        Vector3 to = owner.ThirdAt;
                        at = Vector3.Distance(at, to) > 3f || locked ? to : Vector3.MoveTowards(at, to, T.bishopSpeed * 1.3f * d);
                        along = Kit.FlatDir(owner.ThirdDir, along);
                        if (!locked) ShadeSquare(at, ref cellX, ref cellZ, pal);
                    }
                    shadeAlpha = Mathf.MoveTowards(shadeAlpha, under ? 1f : 0f, d * 8f);
                    spotFill = locked ? Mathf.Clamp01(owner.ThirdTime / Mathf.Max(0.05f, T.bishopLock)) : spotFill;
                    spotAlpha = Mathf.MoveTowards(spotAlpha, locked ? 1f : 0f, d * (locked ? 20f : 6f));
                    float left = 1f - gone;
                    shade.LayOval(at + Vector3.up * ThirdLift, along, 0.75f, 1.25f);
                    shade.Paint(MoreShade, 0f, shadeAlpha * left, pal, 1f, 0f, x.age);
                    // The ring starts at 1.9 reaches out and closes on the reach: the quad is twice the reach across each way.
                    spot.Lay(at + Vector3.up * (ThirdLift + 0.01f), along, T.bishopRadius, 0.5f);
                    spot.Paint(MoreSpot, spotFill, spotAlpha * left, pal, 0.5f, 0f, x.age);
                    return true;
                };
                return f;
            });
        }

        /// <summary>The board's square over the shadow lights as the shadow comes under it (once a square).</summary>
        void ShadeSquare(Vector3 at, ref int cellX, ref int cellZ, Kit.Palette pal)
        {
            var floor = SwordFightEdgeFloor.Current;
            if (floor == null || !floor.Find()) return;
            Vector2 min = floor.Area.min;
            int cx = Mathf.FloorToInt((at.x - min.x) / BoardSquare), cz = Mathf.FloorToInt((at.z - min.y) / BoardSquare);
            if (cx == cellX && cz == cellZ) return;
            cellX = cx;
            cellZ = cz;
            Vector3 centre = new Vector3(min.x + (cx + 0.5f) * BoardSquare, floor.Top, min.y + (cz + 0.5f) * BoardSquare);
            if (!floor.OnFloor(centre)) return;
            MoreOnce(MoreCell, centre, Vector3.forward, BoardSquare * 0.5f, 0.5f, pal, "Bishop shade (square)", 0f, 0.96f);
        }

        /// <summary>왕관 검진 (the reworked queen's F, in place of 꼬치 베기's marks): the swords that are left floating
        /// round her, each on its ray, and the star on the floor as it draws out before they fly.</summary>
        void QueenCrownMarks(SwordFightSkills s)
        {
            if (!s.CrownUp) return;
            var material = ThirdMoreMaterial();
            if (material == null || s.Pawn == null) return;
            var owner = s;
            kit.Keep(s, "queen crown", () =>
            {
                var f = new Kit.Fx();
                var swords = new MoreQuad[8];
                for (int i = 0; i < 8; i++) swords[i] = new MoreQuad(kit, material, "Queen crown (sword)");
                var star = new MoreQuad(kit, material, "Queen crown (star)");
                var shown = new float[8];
                float released = -1f, starFill = 0f;
                int mask = 255;
                Vector3 hips = owner.Pawn.Hips.position, floorAt = Kit.FloorUnder(hips, 1.5f), along = Kit.FlatDir(owner.Dir, Vector3.forward);
                f.end = () =>
                {
                    for (int i = 0; i < 8; i++) swords[i].Destroy();
                    star.Destroy();
                };
                f.step = (x, d) =>
                {
                    bool held = owner != null && owner.Pawn != null && kit.Held(x) && owner.CrownUp;
                    if (!held && released < 0f) released = x.age;
                    // (As they fly the moment draws them: these are gone at once.)
                    float gone = released < 0f ? 0f : Mathf.Clamp01((x.age - released) / 0.06f);
                    if (gone >= 1f) return false;
                    var T = SwordFightSkills.Third;
                    if (held)
                    {
                        mask = owner.CrownSwords;
                        along = Kit.FlatDir(owner.Dir, along);
                        starFill = owner.CrownStar;
                        hips = owner.Pawn.Hips.position;
                        floorAt = starFill > 0f ? owner.Point : Kit.FloorUnder(hips, 1.5f);
                    }
                    var pal = PieceColors(PieceKind.Queen);
                    var cam = ViewCamera;
                    float left = 1f - gone;
                    for (int i = 0; i < 8; i++)
                    {
                        bool on = (mask & (1 << i)) != 0;
                        shown[i] = Mathf.MoveTowards(shown[i], on ? 1f : 0f, d * (on ? 6f : 14f));
                        Vector3 way = SwordFightSkills.CrownWay(along, i);
                        float bob = 0.05f * Mathf.Sin(x.age * 3f + i * 0.8f);
                        // Round her at hip height; out and up a little as the star draws out.
                        Vector3 pos = hips + way * (T.crownRing + 0.25f * starFill) + Vector3.up * (0.3f + bob + 0.2f * starFill);
                        swords[i].LayUp(pos, cam != null ? cam.transform.position - pos : -way, 0.16f, 0.48f);
                        swords[i].Paint(MoreSword, 0f, shown[i] * left, pal, 1f, 0f, x.age);
                    }
                    star.Lay(floorAt + Vector3.up * ThirdLift, along, T.crownReach);
                    star.Paint(MoreStar, starFill, starFill > 0f ? left : 0f, pal, ThirdReach, mask, x.age);
                    return true;
                };
                return f;
            });
        }

        /// <summary>암전 (the reworked queen's E, in place of the gold line): the floor round the enemy gone dark, and the
        /// red eyes open where she will be - until she is.</summary>
        void QueenDarkMarks(SwordFightSkills s)
        {
            if (s.EdgeStage != SfEdge.Windup) return;
            var material = ThirdMoreMaterial();
            if (material == null || s.Pawn == null) return;
            var owner = s;
            kit.Keep(s, "queen dark", () =>
            {
                var f = new Kit.Fx();
                var dark = new MoreQuad(kit, material, "Queen dark (zone)");
                var eyes = new MoreQuad(kit, material, "Queen dark (eyes)");
                float released = -1f, t = 0f;
                Vector3 at = owner.EdgeAt, eyeAt = owner.EdgeLand;
                f.end = () =>
                {
                    dark.Destroy();
                    eyes.Destroy();
                };
                f.step = (x, d) =>
                {
                    bool held = owner != null && owner.Pawn != null && kit.Held(x) && owner.EdgeStage == SfEdge.Windup && owner.QueenNew;
                    if (!held && released < 0f) released = x.age;
                    float gone = released < 0f ? 0f : Mathf.Clamp01((x.age - released) / 0.14f);
                    if (gone >= 1f) return false;
                    var T = SwordFightSkills.Third;
                    if (held)
                    {
                        at = owner.EdgeAt;
                        eyeAt = owner.EdgeLand;
                        t = owner.EdgeTime;
                    }
                    else t += d;
                    float left = 1f - gone;
                    dark.Lay(at + Vector3.up * (ThirdLift + 0.02f), Vector3.forward, T.darkZone);
                    dark.Paint(MoreDark, Mathf.Clamp01(t / 0.15f), left, PieceColors(PieceKind.Queen), ThirdReach, 0f, x.age);
                    var cam = ViewCamera;
                    Vector3 eyePos = eyeAt + Vector3.up * 1.25f;
                    eyes.LayUp(eyePos, cam != null ? cam.transform.position - eyePos : Vector3.forward, 0.55f, 0.3f);
                    eyes.Paint(MoreEyes, Mathf.Clamp01((t - 0.08f) / 0.22f), left, EyeEdge, EyeLip, EyeDeep, 1f, 0f, x.age);
                    return true;
                };
                return f;
            });
        }

        // ---------------------------------------------------------------- the moments (OnThirdFx)

        /// <summary>The moments of the six skills made after the king's; false for any other kind.</summary>
        bool OnThirdPieceFx(SfFxEvent e)
        {
            switch (e.kind)
            {
                // The rook: the sweep starts - a jolt (its blade is drawn from his state); thrown by it - a real hit.
                case SfFxKind.RookKeepSweep:
                    if (e.by.Pawn != null) { Shake(e.by.Pawn, null, 0.12f, 8); Punch(e.by.Pawn, null, 4f, 12); }
                    return true;
                case SfFxKind.RookKeepHit: RealHit(e, 3, 0.16f); return true;
                // The knight.
                case SfFxKind.KnightMoonHop: KnightMoonHopFx(e); return true;
                case SfFxKind.KnightMoonCut:
                    if (e.by.Pawn != null) { Shake(e.by.Pawn, null, 0.08f, 6); Punch(e.by.Pawn, null, 2.5f, 10); }
                    return true;
                case SfFxKind.KnightMoonHit: RealHit(e, 3, 0.12f); return true;
                // The bishop.
                case SfFxKind.BishopShadeDive:
                    ThirdOnce(DiscPulse, e.at - Kit.FlatDir(e.dir, Vector3.forward) * 0.5f, Kit.FlatDir(e.dir, Vector3.forward), 0.9f, 0.3f, PieceColors(PieceKind.Bishop), "Bishop shade (dive)");
                    return true;
                case SfFxKind.BishopShadeLock:
                    SparkLight(e.at + Vector3.up * 0.25f, 2.4f, 0.14f, 3f, Color.white);
                    return true;
                case SfFxKind.BishopShadeRise: BishopShadeRiseFx(e); return true;
                case SfFxKind.BishopShadeHit: RealHit(e, 3, 0.14f); return true;
                // The queen's chain.
                case SfFxKind.QueenChainThrow: QueenChainThrowFx(e); return true;
                case SfFxKind.QueenChainCatch: QueenChainCatchFx(e); return true;
                case SfFxKind.QueenChainMiss: return true;   // it falls slack and is drawn back in (its state)
                case SfFxKind.QueenChainHit: QueenChainHitFx(e); return true;
                // The reworked queen's F.
                case SfFxKind.QueenCrownCast:
                    ThirdOnce(DiscPulse, e.at, Kit.FlatDir(e.dir, Vector3.forward), SwordFightSkills.Third.crownRing + 0.3f, 0.3f, PieceColors(PieceKind.Queen), "Queen crown (cast)");
                    if (e.by.Pawn != null) Punch(e.by.Pawn, null, 2.5f, 10);
                    return true;
                case SfFxKind.QueenCrownParry:
                    SparkLight(e.at, 3f, 0.14f, 3f, PieceColors(PieceKind.Queen).main);
                    HotSparks(e.at, Kit.FlatDir(e.dir, Vector3.forward) + Vector3.up * 0.4f, 6, 3f);
                    if (e.by.Pawn != null && e.target != null) Shake(e.by.Pawn, e.target, 0.08f, 6);
                    return true;
                case SfFxKind.QueenCrownBurst: QueenCrownBurstFx(e); return true;
                case SfFxKind.QueenCrownHit: RealHit(e, 3, 0.14f); return true;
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

        /// <summary>He comes up through the floor: the two cuts crossed over the spot, the floor's shock out to their
        /// reach, a light, a jolt.</summary>
        void BishopShadeRiseFx(SfFxEvent e)
        {
            var pal = PieceColors(PieceKind.Bishop);
            Vector3 along = Kit.FlatDir(e.dir, Vector3.forward);
            MoreOnce(MoreCross, e.at + Vector3.up * 0.02f, along, e.size * 1.2f, 0.45f, pal, "Bishop shade (cross)");
            ThirdOnce(DiscShock, e.at, along, e.size, 0.7f, pal, "Bishop shade (burst)");
            SparkLight(e.at + Vector3.up * 0.6f, 3.2f, 0.2f, 3.6f, pal.main);
            if (e.by.Pawn == null) return;
            Shake(e.by.Pawn, null, 0.1f, 8);
            Punch(e.by.Pawn, null, 3.5f, 12);
        }

        /// <summary>The swords fly: the rays as beams on the floor, and each sword itself out along its ray.</summary>
        void QueenCrownBurstFx(SfFxEvent e)
        {
            var T = SwordFightSkills.Third;
            var pal = PieceColors(PieceKind.Queen);
            Vector3 along = Kit.FlatDir(e.dir, Vector3.forward);
            int mask = Mathf.Clamp(e.order, 0, 255);
            MoreOnce(MoreBurst, e.at, along, e.size, 0.4f, pal, "Queen crown (burst)", mask);
            SparkLight(e.at + Vector3.up * 0.6f, 3.2f, 0.16f, 4f, pal.main);
            if (e.by.Pawn != null)
            {
                Shake(e.by.Pawn, null, 0.1f, 8);
                Punch(e.by.Pawn, null, 3.5f, 12);
            }
            var material = ThirdMoreMaterial();
            if (material == null || mask == 0) return;
            var flying = new MoreQuad[8];
            for (int i = 0; i < 8; i++) if ((mask & (1 << i)) != 0) flying[i] = new MoreQuad(kit, material, "Queen crown (flying)");
            Vector3 from = e.at + Vector3.up * 0.5f;
            const float flight = 0.16f;
            var fx = kit.Run(flight + 0.1f, (x, d) =>
            {
                float u = Mathf.Clamp01(x.age / flight), alpha = 1f - Mathf.Clamp01((x.age - flight) / 0.1f);
                for (int i = 0; i < 8; i++)
                {
                    if (flying[i] == null) continue;
                    Vector3 way = SwordFightSkills.CrownWay(along, i);
                    // Point first along its ray, flat over the floor.
                    Vector3 head = from + way * Mathf.Lerp(T.crownRing + 0.9f, e.size, u);
                    flying[i].LayStrip(head - way * 0.96f, head, 0.16f);
                    flying[i].Paint(MoreSword, 0f, alpha, pal, 1f, 0f, x.age);
                }
                return true;
            });
            fx.end = () =>
            {
                for (int i = 0; i < 8; i++) if (flying[i] != null) flying[i].Destroy();
            };
        }

        /// <summary>The light comes back on with her in it: a shock out to the cut's reach, a bright light, a jolt.</summary>
        void QueenDarkCutFx(SfFxEvent e)
        {
            var pal = PieceColors(PieceKind.Queen);
            ThirdOnce(DiscShock, e.at, Kit.FlatDir(e.dir, Vector3.forward), e.size, 0.6f, pal, "Queen dark (cut)");
            SparkLight(e.at + Vector3.up * 0.7f, 4.5f, 0.2f, 5f, Color.Lerp(pal.light, Color.white, 0.5f));
            if (e.by.Pawn == null) return;
            Shake(e.by.Pawn, null, 0.1f, 8);
            Punch(e.by.Pawn, null, 3.5f, 12);
        }
    }
}
