using ChessFight.Gameplay;
using ChessFight.Network;
using UnityEngine;
using Kit = ChessFight.RagdollLab.SkillInkKit;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// R1227 (the user 2026-12-28: "아니 색이 왜 다 퀸 색이야 기존 색에서 이펙트만 좀 바꿔달라는 건데"): the colours of the skills drawn for
    /// real are the ones each had before - the team's ivory and silver or ebony and gold (SkillInkKit.TeamDress), the knight's
    /// bronze, the holy water's blue, the queen's gold - read from the same places the old looks read them. Red only where
    /// it was: round a warning, on the screens of the side it is aimed at (Kit.Threat).
    /// </summary>
    public partial class PawnRushSkillFx
    {
        static readonly Color QueenOwnLight = new Color(1f, 0.9f, 0.62f);

        /// <summary>The puffs' own dust colour (CmDust), as dry dust in the sun and not as paper: a step deeper.</summary>
        static readonly Kit.Palette ToneDust = new Kit.Palette("#CBBDA3", "#DDD1BA", "#7D6F59", "#4A3B28");

        /// <summary>A mark's face: the team's paint (ivory, ebony); the queen's gold.</summary>
        Color TonePaint(RagdollPawn p)
        {
            if (p != null && p.Piece == PieceKind.Queen) return QueenGold;
            var d = Dress(p);
            return d != null ? d.Value.paint.main : kit.PieceColors(p).main;
        }

        /// <summary>A thin line of <paramref name="p"/>'s skill: the team's metal (silver, gold); the queen's gold.</summary>
        Color ToneLine(RagdollPawn p)
        {
            if (p != null && p.Piece == PieceKind.Queen) return QueenGold;
            var d = Dress(p);
            return d != null ? d.Value.metal.main : kit.PieceColors(p).main;
        }

        /// <summary>The colour of a spark struck off <paramref name="p"/>'s metal: white for the white team, gold for the black.</summary>
        Color ToneLight(RagdollPawn p)
        {
            if (p != null && p.Piece == PieceKind.Queen) return QueenOwnLight;
            if (Dress(p) == null) return Color.Lerp(kit.PieceColors(p).light, Color.white, 0.3f);
            return p.Team == Teams.Black ? new Color(1f, 0.82f, 0.46f) : LightLine;
        }

        /// <summary>A shoe of the team's metal pressed into something: its shade.</summary>
        Color TonePrint(RagdollPawn p) => TeamMetal(p, CmShoeGold).deep;

        /// <summary>An aim mark's light red while an enemy is in it (the user 2026-12-29: "적이 들어오면 약간의 빨간색으로
        /// 구별해줘"), on every screen but those it warns: there the whole red line is round it already.</summary>
        static readonly Color ToneTaken = new Color(0.9f, 0.2f, 0.15f);

        /// <summary><paramref name="amount"/> 0 .. 1 follows whether an enemy is in the mark: about a tenth of a second either way.</summary>
        static float Taken(float amount, bool inside, float dt) => Mathf.MoveTowards(amount, inside ? 1f : 0f, Mathf.Max(0f, dt) * 9f);

        /// <summary>One <paramref name="by"/> could strike stands within <paramref name="radius"/> of <paramref name="at"/> - as
        /// RagdollPawn.JyStompTarget looks for one, from what every PC knows.</summary>
        static bool FoeWithin(RagdollPawn by, Vector3 at, float radius, float high = 1.5f)
        {
            foreach (var o in RagdollPawn.All)
            {
                if (o == null || o == by || !Teams.AreEnemies(by.Team, o.Team) || o.State != PawnState.Active || o.SkillUntargetable || o.Floating) continue;
                if (Flat(o.Hips.position - at).magnitude <= radius && Mathf.Abs(o.FeetPoint.y - at.y) <= high) return true;
            }
            return false;
        }

        /// <summary>One is on the pawn's front left or front right square now, as RagdollPawn.JyDiagPick measures it - from
        /// where the squares were laid (R1255: <paramref name="feet"/>, <paramref name="face"/>).</summary>
        bool FoeOnDiagonal(RagdollPawn by, Vector3 feet, Vector3 face, bool left)
        {
            var s = Params;
            if (s == null) return false;
            foreach (var o in RagdollPawn.All)
            {
                if (o == null || o == by || !Teams.AreEnemies(by.Team, o.Team) || o.State != PawnState.Active || o.SkillUntargetable || o.Floating) continue;
                Vector3 d = o.Hips.position - (PawnRushPlus.On ? feet + Vector3.up * by.standHeight : by.Hips.position), f = Flat(d);
                if (!RagdollPawn.DiagHigh(d.y) || f.magnitude > s.jyDiagReach || f.magnitude < 0.2f) continue;
                float angle = Vector3.SignedAngle(face, f, Vector3.up), wide = Mathf.Abs(angle);
                if (wide >= s.jyDiagInner && wide <= s.jyDiagOuter && angle < 0f == left) return true;
            }
            return false;
        }

        /// <summary>The pawn's painted squares (Kit.Tile in its team's dress) turned as <see cref="RealInlay"/>'s are.</summary>
        static void TakenTile(Kit.Tile t, float taken)
        {
            if (taken <= 0f) return;
            t.fill = Kit.A(Color.Lerp(t.fill, ToneTaken, 0.2f * taken), t.fill.a);
            t.bevel = Kit.A(Color.Lerp(t.bevel, ToneTaken, 0.62f * taken), t.bevel.a);
            t.rim = Kit.A(Color.Lerp(t.rim, ToneTaken, 0.2f * taken), t.rim.a);
        }

        /// <summary>The red of a warning (the kit's own for the other side).</summary>
        Color ToneWarn => kit != null ? kit.enemy.main : Kit.EnemyRed.main;

        // ---------------------------------------------------------------- the marks' stuff

        Material realInlayMat;

        /// <summary>The stuff of a floor mark (Skill Inlay); null if its shader is missing.</summary>
        Material RealInlayMaterial()
        {
            if (realInlayMat != null) return realInlayMat;
            var shader = Shader.Find("ChessFight/Skill Inlay") ?? Resources.Load<Shader>("PawnRushSkillFx/SkillInlay");
            if (shader == null) return null;
            return realInlayMat = new Material(shader) { hideFlags = HideFlags.HideAndDontSave, name = "Skill inlay" };
        }

        static readonly int InlayFill = Shader.PropertyToID("_Fill"), InlayLine = Shader.PropertyToID("_Line"), InlaySeam = Shader.PropertyToID("_Seam"),
            InlayWarn = Shader.PropertyToID("_Warn"), InlaySize = Shader.PropertyToID("_Size"), InlayHalf = Shader.PropertyToID("_Half"),
            InlayInner = Shader.PropertyToID("_Inner"), InlayArrow = Shader.PropertyToID("_Arrow"), InlayArrowColor = Shader.PropertyToID("_ArrowColor"), InlayFade = Shader.PropertyToID("_Fade");

        /// <summary>Lay one mark: a square <paramref name="half"/> either way, or a ring from <paramref name="inner"/> out to
        /// it. <paramref name="cover"/>: how solid it is; <paramref name="warn"/>: the red line, only ever passed for a warning on a
        /// screen it is aimed at; <paramref name="metal"/>: of the team's metal through and through; <paramref name="up"/>: off the
        /// floor where that slopes (none: level); <paramref name="taken"/>: an enemy is in it, 0 .. 1.</summary>
        void RealInlay(Transform t, MeshRenderer r, MaterialPropertyBlock b, RagdollPawn by, Vector3 floor, Vector3 fwd, float half, float inner,
                       float cover, float warn, float arrow, float fade, bool metal = false, Vector3 up = default, float taken = 0f)
        {
            if (up == default) up = Vector3.up;
            float side = half * 2f + 0.34f;
            t.SetPositionAndRotation(floor + up * 0.012f, Quaternion.LookRotation(-up, fwd));
            t.localScale = Vector3.one * side;
            Color seam = Dress(by) != null && by.Team == Teams.Black ? new Color(0.05f, 0.035f, 0.025f) : new Color(0.12f, 0.115f, 0.13f);
            Color line = ToneLine(by), red = ToneWarn, fill = metal ? line * 0.86f : TonePaint(by);
            if (warn > 0f) taken = 0f;
            line = Color.Lerp(line, ToneTaken, 0.62f * taken);
            fill = Color.Lerp(fill, ToneTaken, 0.2f * taken);
            cover = Mathf.Clamp01(cover);
            b.Clear();
            b.SetColor(InlayFill, Kit.A(fill, cover));
            b.SetColor(InlayLine, Kit.A(metal ? Color.Lerp(line, Color.white, 0.35f) : line, 1f));
            b.SetColor(InlaySeam, Kit.A(seam, Mathf.Lerp(0.45f, 0.85f, cover)));
            b.SetColor(InlayWarn, new Color(red.r, red.g, red.b, Mathf.Clamp01(warn)));
            b.SetFloat(InlaySize, side);
            b.SetFloat(InlayHalf, half);
            b.SetFloat(InlayInner, inner);
            var dress = Dress(by);
            b.SetFloat(InlayArrow, arrow);
            b.SetColor(InlayArrowColor, dress != null && by.Team != Teams.Black ? dress.Value.ink : line);   // (as the old pad's: the team's ink on ivory; gold on ebony)
            b.SetFloat(InlayFade, Mathf.Clamp01(fade));
            r.SetPropertyBlock(b);
            r.enabled = fade > 0.002f;
        }
    }
}
