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

        /// <summary>The 7th rank for as long as it lasts, on every screen (dy, 2026-12-31, had it and saw nothing of it): a quarter bigger and
        /// glowing gold, a crown over its head with a shaft of light the others see from afar, a gold trail and heavy strides as it runs.</summary>
        void SeventhRankFx(SkillFxEvent e, float lvl)
        {
            var by = e.by;
            if (by == null || e.count == RagdollPawn.SeventhGoes) return;
            if (e.count == RagdollPawn.SeventhFetched)
            {
                if (e.Old) return;
                // Gone from here in a flash of gold (what it becomes there, GiantPawnFx tells).
                float near = S3Heard(e.at);
                CmFlash(e.at + Vector3.up * 0.6f, 1.5f, 12, CmGold);
                CmPoof(e.at + Vector3.up * 0.3f, CmGold, 9, 0.7f, 0.3f, 0.6f, 1.1f);
                UltClip(UltClipId.Whoosh, 0.9f * Mathf.Max(lvl, near), 0.7f);
                return;
            }
            UltClip(UltClipId.Promote, 0.7f * lvl, 0.7f);
            UltClip(UltClipId.SubDrop, 0.8f * lvl, 0.8f);
            UltClip(UltClipId.Riser, 0.6f * lvl, 0.8f);
            kit.DustRing(by.FeetPoint + Vector3.up * 0.05f, 14, 1.3f, CmDust, 0.45f, 0.6f);
            CmFlash(by.Hips.position, 1.4f, 12, CmGold);
            EnsureKingCall();
            bool own = by == Viewer;   // (its own player looks over its head: a smaller crown, hardly a shaft)
            CrownOver(by, () => by.SeventhNow, 600f, null, own ? 0.38f : 0.52f, own ? 0.78f : 0.95f, own ? 1.2f : 7f, own ? 0.3f : 1f);
            var glow = new MaterialPropertyBlock();
            glow.SetFloat("_Mix", 0.42f);   // (its team's black or white still shows through the gold)
            glow.SetFloat("_XRay", 0f);     // (not seen through walls, as the king's called ones are)
            var gold = KingColors;
            float next = 0f, fleck = 0f, trailUntil = -1f;
            int stride = 0;
            kit.Run(600f, (fx, d) =>
            {
                if (by == null || !by.SeventhNow) return false;
                WantGiant(by, 1.25f, 3f);
                glow.SetColor("_Tint", gold.main);
                glow.SetColor("_RimColor", Hdr(gold.light, 2.2f));
                glow.SetFloat("_Glow", Mathf.Clamp01(fx.age / 0.15f) * (0.72f + 0.16f * Mathf.Sin(fx.age * 5f)));
                glow.SetFloat("_Flow", fx.age);
                glow.SetFloat("_Flash", 1f - Mathf.Clamp01(fx.age / 0.25f));
                WantGlow(by, glow);
                if ((fleck -= d) <= 0f)
                {
                    fleck = 0.05f;
                    motes.Emit(by.Hips.position + Random.insideUnitSphere * 0.32f + Vector3.up * Random.Range(-0.1f, 0.5f), Vector3.up * Random.Range(0.4f, 1f) + Random.insideUnitSphere * 0.3f,
                               Random.Range(0.04f, 0.075f), Random.Range(0.35f, 0.6f), Tint(gold.light, Random.value * 0.4f));
                }
                float run = Mathf.InverseLerp(4f, 8.5f, by.HorizontalSpeed);
                if (run > 0.25f && Clock > trailUntil)
                {
                    trailUntil = Clock + 28f;   // (the trail's own time is 30 s; it ends as the run does)
                    InkTrail(() =>
                    {
                        if (by != null && by.SeventhNow && by.HorizontalSpeed > 3.5f && Clock < trailUntil) return by.Hips.position - Vector3.up * 0.12f;
                        trailUntil = -1f;
                        return null;
                    }, CmGold, 0.42f, 0.34f, gold.light);
                }
                if (run > 0f && by.Grounded && fx.age >= next)
                {
                    // Each heavy stride: dust thrown out behind it and a dull thud.
                    next = fx.age + Mathf.Lerp(0.3f, 0.2f, run);
                    Vector3 at = by.FeetPoint - FlatDir(by.Facing) * 0.25f + Vector3.up * 0.12f;
                    Vector3 side = Vector3.Cross(Vector3.up, FlatDir(by.Facing)) * ((stride++ & 1) == 0 ? 0.22f : -0.22f);
                    CmPoof(at + side, CmDust, 4, 0.26f, 0.3f + 0.2f * run, 0.55f, 0.35f, -FlatDir(by.Facing) * 1.1f + side * 2f);
                    if (run > 0.3f) CmPoof(at, CmGold, 4, 0.24f, 0.18f, 0.45f, 0.6f, -FlatDir(by.Facing) * 1.4f);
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
