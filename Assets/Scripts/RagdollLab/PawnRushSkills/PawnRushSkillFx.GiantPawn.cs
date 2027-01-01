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

        /// <summary>The help of one left behind, for as long as it lasts, on every screen. dy, 2026-12-31: "화면에 이제 막 빨라지는 이펙트 뜨면서 묵직하게
        /// 빠르게 이동해지도록 ... 그냥 평소랑 다른 게 뭐가 있는지도 모르겠고": the 7th rank is a thing that rushes. It goes off with a bang; at a run the
        /// wind tears past its own player's screen (SeventhRushLines; the view opens: RagdollPawn.LateStandBack) and howls, ribbons of air
        /// trail off it, every stride thuds, throws up dust and shakes the view. It is a little bigger, with a crown over its head and a
        /// golden edge, not a golden body. All of it goes by how fast it is seen to go. 엔드게임 is a breath of the same wind.</summary>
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
            bool own = by == Viewer;
            if (e.count == RagdollPawn.EndGameComes)
            {
                if (!e.Old)
                {
                    // (up to eleven pieces have it at once: loud for its own player only)
                    float heard = own ? 1f : 0.4f * lvl;
                    UltClip(UltClipId.Whoosh, 0.7f * heard, 1.15f);
                    if (own) UltClip(UltClipId.SubDrop, 0.6f, 1f);
                    kit.DustRing(by.FeetPoint + Vector3.up * 0.05f, 8, 0.9f, CmDust, 0.22f, 0.45f);
                }
                float windTill = -1f;
                kit.Run(600f, (fx, d) =>
                {
                    if (by == null || !by.EndGameNow) return false;
                    float wind = by.LateWind;
                    if (by == Viewer) SeventhRushLines.Blow(wind, by.HorizontalSpeed > 1f ? by.Hips.linearVelocity : by.Facing);
                    if (wind > 0.15f && Clock > windTill)
                    {
                        windTill = Clock + 28f;
                        for (int k = -1; k <= 1; k += 2)
                        {
                            float side = 0.2f * k;
                            InkTrail(() => by != null && by.EndGameNow && by.LateWind > 0.1f && Clock < windTill
                                         ? by.Hips.position + Vector3.Cross(Vector3.up, FlatDir(by.Facing)) * side : (Vector3?)null, CmWhite, 0.22f, 0.06f, Color.white);
                        }
                    }
                    if (wind <= 0.1f) windTill = -1f;
                    return true;
                });
                return;
            }
            if (!e.Old)
            {
                UltClip(UltClipId.Promote, 0.6f * lvl, 0.7f);
                UltClip(UltClipId.SubDrop, 1f * lvl, 0.6f);
                UltClip(UltClipId.Crack, 0.7f * lvl, 0.6f);
                UltClip(UltClipId.Whoosh, 0.9f * lvl, 0.6f, 0.08f);
                kit.DustRing(by.FeetPoint + Vector3.up * 0.05f, 16, 1.5f, CmDust, 0.5f, 0.6f);
                kit.DustRing(by.FeetPoint + Vector3.up * 0.05f, 22, 3f, CmDust, 0.34f, 0.8f);
                CmFlash(by.Hips.position, 1.7f, 12, CmGold);
                if (own)
                {
                    SeventhRushLines.Burst(FlatDir(by.Facing));
                    Shake(0.11f, 0.45f);
                }
            }
            EnsureKingCall();
            // (its own player looks over its head: a smaller crown, hardly a shaft)
            CrownOver(by, () => by.SeventhNow, 600f, null, own ? 0.34f : 0.52f, own ? 0.7f : 0.95f, own ? 1f : 7f, own ? 0.25f : 1f);
            var glow = new MaterialPropertyBlock();
            glow.SetFloat("_Mix", 0.1f);   // (hardly any gold on the body itself: its edge has it)
            glow.SetFloat("_XRay", 0f);    // (not seen through walls, as the king's called ones are)
            var gold = KingColors;
            float next = 0f, fleck = 0f, trailUntil = -1f;
            int stride = 0;
            kit.Run(600f, (fx, d) =>
            {
                if (by == null || !by.SeventhNow) { if (own) RagdollPawn.SteerWith(null); return false; }
                float wind = by.LateWind;
                Vector3 go = by.HorizontalSpeed > 1f ? FlatDir(by.Hips.linearVelocity) : FlatDir(by.Facing);
                WantGiant(by, 1.22f, 3f);
                glow.SetColor("_Tint", gold.main);
                glow.SetColor("_RimColor", Hdr(gold.light, 1.6f + 1.4f * wind));
                glow.SetFloat("_Glow", Mathf.Clamp01(fx.age / 0.15f) * (0.45f + 0.4f * wind));
                glow.SetFloat("_Flow", fx.age);
                glow.SetFloat("_Flash", 1f - Mathf.Clamp01(fx.age / 0.25f));
                WantGlow(by, glow);
                if (by == Viewer) { SeventhRushLines.Blow(wind, go); if (own) RagdollPawn.SteerWith(by); }
                if (wind > 0.02f) UltBed(UltClipId.Wind, 0.95f * wind * (by == Viewer ? 1f : 0.5f * S3Heard(by.Hips.position)), 0.75f + 0.55f * wind);
                if (wind > 0.3f && (fleck -= d) <= 0f)
                {
                    // Air torn off its edges.
                    fleck = 0.03f;
                    Vector3 round = Vector3.Cross(go, Random.onUnitSphere).normalized * Random.Range(0.45f, 0.95f);
                    SpeedLine(by.Hips.position + round + go * Random.Range(0.4f, 1.6f), -go, Random.Range(1f, 2.2f) * (0.5f + wind), 3f, Random.Range(0.03f, 0.06f), Random.Range(0.12f, 0.2f));
                }
                if (wind > 0.12f && Clock > trailUntil)
                {
                    trailUntil = Clock + 28f;   // (a trail's own time is 30 s; it ends as the run does)
                    for (int k = -1; k <= 1; k++)
                    {
                        float side = 0.3f * k, up = k == 0 ? 0.42f : 0.05f;
                        InkTrail(() => by != null && by.SeventhNow && by.LateWind > 0.06f && Clock < trailUntil
                                     ? by.Hips.position + Vector3.Cross(Vector3.up, FlatDir(by.Facing)) * side + Vector3.up * up : (Vector3?)null,
                                 k == 0 ? CmGold : CmWhite, own ? 0.1f : 0.34f, own ? 0.07f : k == 0 ? 0.22f : 0.14f, k == 0 ? gold.light : Color.white);   // (its own player's camera stands in them: short and thin)
                    }
                }
                if (wind <= 0.05f) trailUntil = -1f;
                if (wind > 0.08f && fx.age >= next && by.RushOverFloor)
                {
                    // Each heavy stride: a thud, dust thrown out behind it to both sides, the view jolts.
                    next = fx.age + Mathf.Lerp(0.3f, 0.21f, wind);
                    Vector3 at = by.FeetPoint - go * 0.2f + Vector3.up * 0.12f;
                    Vector3 side = Vector3.Cross(Vector3.up, go) * ((stride++ & 1) == 0 ? 0.42f : -0.42f);
                    // (low and to the sides: its own player looks at its back)
                    CmPoof(at + side, CmDust, 5, 0.3f, 0.2f + 0.2f * wind, 0.55f, 0.35f, -go * 1.6f + side * 3f);
                    if (wind > 0.5f) kit.DustRing(at + side - Vector3.up * 0.08f, 6, 0.9f, CmDust, 0.2f, 0.35f);
                    UltClip(UltClipId.SubDrop, 0.42f * S3Heard(at) * (0.35f + 0.65f * wind), 1.25f);
                    UltClip(UltClipId.Tap, 0.3f * S3Heard(at) * wind, 0.55f);
                    if (by == Viewer) Shake(0.018f + 0.03f * wind, 0.13f);
                }
                return true;
            });
        }

        /// <summary>It ran somebody over, or something that would have floored any other hardly slowed it.</summary>
        void SeventhThud(SkillFxEvent e)
        {
            if (e.by == null || e.Old) return;
            float heard = S3Heard(e.at);
            UltClip(UltClipId.SubDrop, 0.8f * heard, 0.75f);
            UltClip(UltClipId.Crack, 0.6f * heard, 0.75f);
            CmFlash(e.at, 0.7f, 7);
            LineBurst(e.at, e.dir, 70f, 7, 0.6f, 1.5f, 0.2f);
            kit.DustRing(e.by.FeetPoint + Vector3.up * 0.05f, 10, 1.3f, CmDust, 0.32f, 0.45f);
            if (e.by == Viewer) Shake(0.07f, 0.25f);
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
                case RagdollPawn.SeventhThuds:
                    SeventhThud(e);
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
