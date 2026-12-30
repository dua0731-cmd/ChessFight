using System.Collections.Generic;
using ChessFight.Network;
using UnityEngine;
using Kit = ChessFight.RagdollLab.SkillInkKit;
using Random = UnityEngine.Random;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// R1227: the queen's 무엄하다! for real (PawnRushSkillFx.RealKit.cs): three breaths of air drawn into her mouth; the three
    /// waves of the shout rolling out over her fan as soft gold air, the floor's dust swept out along with them. No speech
    /// bubble. The same waves, reach, fan, times and sounds as S4ShoutFx. (12-28, the user: "무엄하다 할 때 그래픽을 살짝 올려줘": more air
    /// drawn in, each wave a body of air with a bright front, gold flecks and more of the floor carried along.)
    /// </summary>
    public partial class PawnRushSkillFx
    {
        void RealShoutFx(SkillFxEvent e, float lvl)
        {
            var by = e.by;
            if (e.count == 0)
            {
                if (by == null) return;
                float breath = Mathf.Max(0.1f, e.size);
                SkSay("QnBreath", lvl);
                const int Lines = 5;
                var lines = new Kit.Strip[Lines];
                for (int i = 0; i < Lines; i++) lines[i] = WispStrip(CmWhite.deep, CmWhite.light);
                float nextDust = 0f;
                var pts = new List<Vector3>(6);
                var f = kit.Run(breath, (fx, d) =>
                {
                    if (by == null) return false;
                    float t = fx.age / breath;
                    // Her chest filling: leant back a little.
                    WantPose(by, Quaternion.AngleAxis(-9f * Mathf.Sin(t * Mathf.PI * 0.6f), Vector3.Cross(Vector3.up, FlatDir(by.Facing))), false);
                    Vector3 face = FlatDir(by.Facing), mouth = DrawnHead(by) + face * 0.22f;
                    if (fx.age >= nextDust)
                    {
                        // The floor's dust drawn in to her feet.
                        nextDust = fx.age + 0.05f;
                        Vector3 far = Quaternion.AngleAxis(Random.Range(-75f, 75f), Vector3.up) * face;
                        var air = kit.realDust;
                        if (air != null && !hush)
                        {
                            SkillDust.Tint(ToneDust.main, ToneDust.deep, out var sun, out var shadow, 0.75f);
                            Vector3 lies = RealGround(by.FeetPoint + Vector3.up * 0.4f);
                            air.Emit(lies + far * 1.7f + Vector3.up * 0.1f, -far * 5.5f + Vector3.up * 0.3f, Random.Range(0.18f, 0.28f), 0.5f, sun, shadow, 1.2f, 0.12f, 0.26f, lies.y);
                        }
                    }
                    for (int i = 0; i < Lines; i++)
                    {
                        float fan = i - (Lines - 1) * 0.5f;
                        Vector3 from = mouth + Quaternion.AngleAxis(fan * 28f, Vector3.up) * face * 1.35f + Vector3.up * (0.2f * fan * ((i & 1) == 0 ? 1f : -1f));
                        float k = Mathf.Repeat(t * 2f + i * 0.37f, 1f);
                        Vector3 bow = Vector3.Cross(from - mouth, Vector3.up) * 0.12f;
                        pts.Clear();
                        for (int j = 0; j < 6; j++)
                        {
                            float u = Mathf.Clamp01(k - 0.45f * (1f - j / 5f));
                            pts.Add(Vector3.Lerp(from, mouth, u) + bow * Mathf.Sin(u * Mathf.PI));
                        }
                        lines[i].Build(pts, j => Mathf.Lerp(0.17f, 0.06f, k), kit.Eye);
                        lines[i].opacity = 0.7f * Mathf.Sin(Mathf.Clamp01(k * 1.1f) * Mathf.PI);
                        lines[i].Apply();
                    }
                    return true;
                });
                foreach (var l in lines) f.strips.Add(l);
                return;
            }
            float range = Mathf.Max(1f, e.size), cone = Params != null ? Params.shoutCone : 90f;
            Vector3 at = e.at, dir = FlatDir(e.dir), floor = RealGround((by != null ? by.FeetPoint : at) + Vector3.up * 0.4f);
            Shake(0.1f, 16f * Frame);
            RealThud(floor, 0.9f, 4, 0.28f, 0);
            if (by != null)
                kit.Run(0.4f, (fx, d) =>
                {
                    if (by == null) return false;
                    float k = fx.age < 0.06f ? fx.age / 0.06f : 1f - Mathf.SmoothStep(0f, 1f, (fx.age - 0.12f) / 0.28f);
                    if (by.State == PawnState.Active) WantPose(by, Quaternion.AngleAxis(11f * k, Vector3.Cross(Vector3.up, dir)), false);   // (all of it out of her)
                    return true;
                });
            SkSay("QnShout", lvl);
            var p = S3Colors(by);
            for (int w = 0; w < 3; w++)
            {
                float delay = w * 0.09f;
                // A body of air three deep, a bright front running before it.
                var wave = new Kit.Strip[3];
                for (int i = 0; i < 3; i++) wave[i] = WispStrip(Color.Lerp(p.main, p.deep, 0.12f), p.light, true);
                var front = LightStrip(QueenOwnLight);
                var f = kit.Run(delay + 0.45f, (fx, d) =>
                {
                    float t = (fx.age - delay) / 0.45f;
                    if (t < 0f)
                    {
                        foreach (var s in wave) s.Hide();
                        front.Hide();
                        return true;
                    }
                    float r = Mathf.Lerp(0.6f, range, Kit.EaseOut(t)), on = 1f - Mathf.Clamp01((t - 0.6f) / 0.4f), wide = 1f - 0.35f * t;
                    RealArc(wave[0], at, dir, Vector3.up, r, cone * 0.5f, 0.52f * wide, 0.95f * on);
                    RealArc(wave[1], at + Vector3.up * (0.2f + 0.3f * t), dir, Vector3.up, r * 0.93f, cone * 0.44f, 0.4f * wide, 0.55f * on);
                    RealArc(wave[2], at - Vector3.up * (0.2f + 0.2f * t), dir, Vector3.up, r * 0.93f, cone * 0.44f, 0.4f * wide, 0.55f * on);
                    RealArc(front, at, dir, Vector3.up, r + 0.1f, cone * 0.46f, 0.035f * wide, 0.9f * on);
                    front.taper = 0.5f;
                    return true;
                });
                foreach (var s in wave) f.strips.Add(s);
                f.strips.Add(front);
            }
            RealSparks(at + dir * 0.4f, dir * 1.6f, 16, 7f, QueenOwnLight);
            // The floor's dust swept out under it, over the same fan and as far.
            var dust = kit.realDust;
            if (dust == null || hush) return;
            SkillDust.Tint(ToneDust.main, ToneDust.deep, out var lit, out var shade, 0.75f);
            const int Ways = 13;
            for (int i = 0; i < Ways; i++)
                for (int j = 0; j < 3; j++)
                {
                    Vector3 way = Quaternion.Euler(0f, cone * (Mathf.Lerp(-0.46f, 0.46f, i / (Ways - 1f)) + Random.Range(-0.04f, 0.04f)), 0f) * dir;
                    float s = Random.Range(0.26f, 0.44f), near = 0.5f + 0.7f * j;
                    dust.Emit(new Vector3(floor.x, floor.y + s * 0.3f, floor.z) + way * near, way * ((range - near) * Random.Range(0.7f, 1f) * 4.2f) + Vector3.up * Random.Range(0.1f, 0.5f),
                              s, Random.Range(0.6f, 0.95f), lit, shade, Random.Range(1.2f, 1.7f), Random.Range(0.08f, 0.2f), Random.Range(0.22f, 0.34f), floor.y);
                    if (j < 2)
                        dust.Grit(floor + way * near + Vector3.up * 0.04f, way * Random.Range(3f, 5.5f) + Vector3.up * Random.Range(1f, 2f), Random.Range(0.012f, 0.022f), Random.Range(0.5f, 0.8f), shade, floor.y);
                }
        }

        /// <summary>FunShoutFx's small shove: dust off its feet that way.</summary>
        void RealPop(RagdollPawn who, Vector3 dir, float lvl)
        {
            RealPuff(who.FeetPoint + Vector3.up * 0.05f, ToneDust, 3, 0.35f, 0.2f, 0.35f, 0.2f, FlatDirOr(dir) * 0.5f);
            SkSay("QnPop", lvl);
        }
    }
}
