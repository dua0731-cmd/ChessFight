using UnityEngine;

namespace ChessFight.RagdollLab
{
    /// <summary>R1259: what the pawn on the 7th rank and the giant pawn raise round them (RagdollPawn.Giant.cs): dust, thuds, a shaking view.
    /// Rough on purpose: the feel comes last.</summary>
    public sealed partial class PawnRushSkillFx
    {
        /// <summary>A giant's thud shakes every view in the hall, the nearer the more.</summary>
        void GiantShake(Vector3 at, float amount, float round, float seconds = 0.22f)
        {
            var cam = ViewCamera;
            if (cam == null) return;
            float d = Vector3.Distance(cam.transform.position, at);
            float k = Mathf.Clamp01(1.15f - d / Mathf.Max(1f, round));
            if (k > 0f) Shake(amount * k, seconds);
        }

        void SeventhRankFx(SkillFxEvent e, float lvl)
        {
            var by = e.by;
            if (by == null || e.count == 0) return;
            UltClip(UltClipId.Promote, 0.7f * lvl, 0.7f);
            UltClip(UltClipId.SubDrop, 0.8f * lvl, 0.8f);
            kit.DustRing(by.FeetPoint + Vector3.up * 0.05f, 14, 1.3f, CmDust, 0.45f, 0.6f);
            float next = 0f;
            int stride = 0;
            kit.Run(600f, (fx, d) =>
            {
                if (by == null || !by.SeventhNow) return false;
                WantGiant(by, 1.16f, 3f);
                float run = Mathf.InverseLerp(4f, 8.5f, by.HorizontalSpeed);
                if (run > 0f && by.Grounded && fx.age >= next)
                {
                    // Each heavy stride: dust thrown out behind it and a dull thud.
                    next = fx.age + Mathf.Lerp(0.3f, 0.2f, run);
                    Vector3 at = by.FeetPoint - FlatDir(by.Facing) * 0.25f + Vector3.up * 0.12f;
                    Vector3 side = Vector3.Cross(Vector3.up, FlatDir(by.Facing)) * ((stride++ & 1) == 0 ? 0.22f : -0.22f);
                    CmPoof(at + side, CmDust, 4, 0.26f, 0.3f + 0.2f * run, 0.55f, 0.35f, -FlatDir(by.Facing) * 1.1f + side * 2f);
                    if (run > 0.4f) CmPoof(at, CmGold, 2, 0.16f, 0.13f, 0.4f, 0.5f, -FlatDir(by.Facing) * 1.4f);
                    UltClip(UltClipId.SubDrop, 0.16f * S3Heard(at) * (0.5f + run), 1.7f);
                    if (by == Viewer) Shake(0.012f + 0.014f * run, 0.1f);
                }
                return true;
            });
        }

        void GiantPawnFx(SkillFxEvent e, float lvl)
        {
            var by = e.by;
            float s = Mathf.Max(1f, e.size), heard = S3Heard(e.at);
            switch (e.count)
            {
                case RagdollPawn.GiantBegins:
                    if (by == null || e.Old) return;
                    UltClip(UltClipId.Riser, 0.9f * lvl, 0.55f);
                    UltClip(UltClipId.Swell, 0.8f * lvl, 0.6f);
                    UltClip(UltClipId.Swell, 0.9f * lvl, 0.5f, 0.35f);
                    UltClip(UltClipId.SubDrop, 1f * lvl, 0.45f, 0.75f);
                    UltClip(UltClipId.Wah, 0.7f * lvl, 0.4f, 0.8f);
                    GiantShake(e.at, 0.1f, 70f, 1.2f);
                    for (int i = 0; i < 3; i++)
                    {
                        float wait = 0.05f + 0.34f * i;
                        kit.Run(wait, (fx, d) => true).end = () =>
                        {
                            if (by != null) kit.DustRing(by.FeetPoint + Vector3.up * 0.1f, 18, 0.16f * by.GiantScale + 1.2f, CmDust, 0.25f + 0.09f * by.GiantScale, 0.8f);
                        };
                    }
                    break;
                case RagdollPawn.GiantStomps:
                    kit.DustRing(e.at + Vector3.up * 0.1f, 12, 0.17f * s + 0.2f, CmDust, 0.1f + 0.065f * s, 0.6f);
                    UltClip(UltClipId.SubDrop, Mathf.Clamp(0.12f + 0.05f * s, 0.15f, 0.8f) * heard, Mathf.Lerp(1.3f, 0.6f, GiantFeel.Might(s)));
                    GiantShake(e.at, 0.008f * s, 9f + 3.4f * s, 0.2f);
                    break;
                case RagdollPawn.GiantLeaps:
                case RagdollPawn.GiantDives:
                    UltClip(UltClipId.Wind, 0.7f * heard, 0.6f);
                    UltClip(UltClipId.Whoosh, 0.7f * heard, 0.5f, 0.25f);
                    break;
                case RagdollPawn.GiantLands:
                case RagdollPawn.GiantSlams:
                {
                    bool slam = e.count == RagdollPawn.GiantSlams;
                    UltClip(UltClipId.SubDrop, 1f * heard, 0.42f);
                    UltClip(UltClipId.Crack, 0.8f * heard, 0.5f);
                    GiantShake(e.at, (slam ? 0.024f : 0.018f) * s + 0.02f, 14f + 5f * s, slam ? 0.55f : 0.4f);
                    kit.DustRing(e.at + Vector3.up * 0.15f, 22, 0.45f * s, CmDust, 0.2f + 0.11f * s, 0.9f);
                    kit.DustRing(e.at + Vector3.up * 0.15f, 26, 0.85f * s, CmDust, 0.15f + 0.07f * s, 1.1f);
                    break;
                }
                case RagdollPawn.GiantReaches:
                    UltClip(UltClipId.Whoosh, 0.7f * heard, 0.45f);
                    break;
                case RagdollPawn.GiantTakes:
                    UltClip(UltClipId.Tap, 0.9f * heard, 0.6f);
                    CmPoof(e.at, CmWhite, 4, 0.3f, 0.2f, 0.35f, 0.4f);
                    break;
                case RagdollPawn.GiantThrows:
                    UltClip(UltClipId.Whoosh, 0.9f * heard, 0.6f);
                    break;
                case RagdollPawn.GiantHits:
                    if (e.target == null) return;
                    CmPoof(e.at, CmDust, 4, 0.35f, 0.26f, 0.4f, 0.4f);
                    if (e.size < 1.5f) CmStreak(e.target, CmDust, 0.7f, 0.26f, 0.2f);
                    UltClip(UltClipId.Crack, 0.35f * heard, 0.9f);
                    break;
                case RagdollPawn.GiantBreaks:
                    UltClip(UltClipId.Crack, 1f * heard, 0.45f);
                    UltClip(UltClipId.SubDrop, 0.9f * heard, 0.6f, 0.25f);
                    GiantShake(e.at, 0.16f, 45f, 0.5f);
                    break;
                case RagdollPawn.GiantEnds:
                    if (by == null) return;
                    UltClip(UltClipId.Wind, 0.6f * lvl, 1.6f);
                    CmPoof(by.FeetPoint + Vector3.up * 0.4f, CmWhite, 8, 0.6f, 0.3f, 0.5f, 0.5f);
                    break;
            }
        }
    }
}
