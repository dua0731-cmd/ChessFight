using ChessFight.Network;
using UnityEngine;
using Kit = ChessFight.RagdollLab.SkillInkKit;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// Pawn Rush's first fun test, the queen's moments on every screen (RagdollPawn.FunQueenRook.cs; 2026-12-05). New counts
    /// of the skills' own kinds, raised by the host only while the fun test plays; with it off none comes and nothing here
    /// draws. Not seen in Unity by anyone yet.
    ///
    ///   S4Carpet 5  행차's prep: a red roll lying across her way in front of her, popping in as she claps (her team's
    ///               carpet), following her as she runs, until the carpet goes
    ///   S4Carpet 6  one rolled up and rolled back toward her: "데굴데굴~" riding with it, dust kicked up behind as it goes
    ///   S4Carpet 7  its roll back over: the carpet springs off it, "김밥!" big over it, a thud
    ///   S4Shout 2   one popped back by 무엄하다!: "뿅!" over it, a puff at its feet
    /// </summary>
    public partial class PawnRushSkillFx
    {
        /// <summary>S4CarpetFx: true when it was one of these (count 5 to 7).</summary>
        bool FunCarpetFx(SkillFxEvent e, float lvl)
        {
            switch (e.count)
            {
                case RagdollPawn.FunCarpetPrep: FunCarpetPrepFx(e, lvl); return true;
                case RagdollPawn.FunCarpetRollBack: FunCarpetRollFx(e, lvl); return true;
                case RagdollPawn.FunCarpetUnrolled: FunCarpetUnrolledFx(e, lvl); return true;
                default: return false;
            }
        }

        /// <summary>S4ShoutFx: true when it was the pop (count 2).</summary>
        bool FunShoutFx(SkillFxEvent e, float lvl)
        {
            if (e.count != RagdollPawn.FunShoutPop) return false;
            var who = e.target;
            if (who == null || who.bodies == null) return true;
            if (RealSet)   // R1227
            {
                RealPop(who, e.dir, lvl);
                return true;
            }
            PopWord("뿅!", DrawnHead(who) + Vector3.up * 0.35f, Kit.Hex("#FF9AD5"), 0.4f, 0.8f, who);
            CmPoof(who.FeetPoint + Vector3.up * 0.05f, CmDust, 3, 0.35f, 0.2f, 0.35f, 0.2f, FlatDir(e.dir) * 0.5f);
            UltClip(UltClipId.Tap, 0.5f * lvl, 1.8f);
            return true;
        }

        void FunCarpetPrepFx(SkillFxEvent e, float lvl)
        {
            var by = e.by;
            if (by == null || by.bodies == null) return;
            float prep = Mathf.Max(0.1f, e.size), width = e.normal.y > 0f ? e.normal.y : 3f;
            Vector3 dir = FlatDir(e.dir);
            var drum = CmProp(S4cCylinderMesh(), CarpetOf(by), "Carpet roll (prep)", 0.014f);
            UltClip(UltClipId.Tap, 0.7f * lvl, 1.15f);       // the clap
            UltClip(UltClipId.Promote, 0.35f * lvl, 0.9f);   // the fanfare's first note
            const float r = 0.45f;
            var f = kit.Run(prep + 0.05f, (fx, d) =>
            {
                if (by == null) return false;
                float grow = Mathf.Max(0.02f, Kit.EaseOutBack(Mathf.Clamp01(fx.age / 0.15f)));
                // Across her way 1.1 m ahead of her feet, as the unrolling carpet's drum lies (PawnRushSkillFx.SetFourC.cs).
                // R1208: on the floor there, up a stair or down one, as the carpet will go.
                var path = CarpetPath4.Lay(by.FeetPoint, dir, 1.6f, width);
                Vector3 way = dir, up = Vector3.up;
                if (!path.Level) path.Rest(1.1f, 2f * r, out way, out up);
                Vector3 across = Vector3.Cross(up, way);
                Vector3 at = path.Point(1.1f) + across * (width * 0.5f * grow) + up * (r * grow);
                CmPlace(drum, at, Quaternion.LookRotation(way, up) * Quaternion.Euler(0f, 0f, 90f), new Vector3(r, width, r) * grow);
                return true;
            });
            f.props.Add(drum);
        }

        void FunCarpetRollFx(SkillFxEvent e, float lvl)
        {
            var who = e.target;
            if (who == null || who.bodies == null) return;
            float life = Mathf.Max(0.15f, e.size);
            Vector3 way = FlatDir(e.dir);
            UltClip(UltClipId.Whoosh, 0.7f * lvl, 0.75f);
            UltClip(UltClipId.March, 0.4f * lvl, 1.25f);
            PopWord("데굴데굴~", who.Hips.position + Vector3.up * 0.9f, Kit.Hex("#FF8A80"), 0.42f, life + 0.45f, who);
            float nextDust = 0f;
            kit.Run(life, (fx, d) =>
            {
                if (who == null) return false;
                if (fx.age >= nextDust)
                {
                    nextDust = fx.age + 0.07f;
                    CmPoof(who.FeetPoint + Vector3.up * 0.05f, CmDust, 2, 0.3f, 0.2f, 0.35f, 0.2f, -way * 0.6f);
                }
                return true;
            });
        }

        void FunCarpetUnrolledFx(SkillFxEvent e, float lvl)
        {
            var who = e.target;
            if (who == null || who.bodies == null) return;
            Vector3 hips = who.Hips.position;
            CmPoof(hips, CarpetOf(e.by), 5, 0.6f, 0.26f, 0.4f, 0.3f);
            PopWord("김밥!", hips + Vector3.up * 1.1f, Kit.Hex("#FF6A3D"), 0.6f, 1.1f, who);
            UltClip(UltClipId.SubDrop, 0.6f * lvl, 1.2f);
        }
    }
}
