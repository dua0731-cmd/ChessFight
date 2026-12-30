using System.Collections.Generic;
using ChessFight.Gameplay;
using ChessFight.Network;
using UnityEngine;
using Kit = ChessFight.RagdollLab.SkillInkKit;
using Random = UnityEngine.Random;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// R1227: the knight's two skills on the course, for real (PawnRushSkillFx.RealKit.cs). 점프&amp;밟기: its hooves' prints and dust as
    /// it springs, a horseshoe of the team's metal lying where it will come down in the ring it stamps, a bronze streak
    /// behind the dive, dust and chips under the stamp and the shoe pressed on the back of the one under it; the fork a
    /// ring of metal running out over the floor in rolling dust, a shoe driven in over the ankles it ties; the shoe
    /// pressed into the floor where it lands. 뒷발차기: dust, two snorts of steam, the two shoes flying back out, a soft bronze
    /// arc of them, dust kicked up, gold sparks on a hit. The same show as JyStompFx, JyFloorMarkFx, JyShackleFx,
    /// CcFlatLook and CmKick: their moments, places, sizes, times, turns of the body and sounds.
    /// </summary>
    public partial class PawnRushSkillFx
    {
        void RealStompFx(SkillFxEvent e, float lvl)
        {
            var by = e.by;
            switch (e.count)
            {
                case 0:
                {
                    if (by == null) return;
                    float prep = Mathf.Max(0.1f, e.size);
                    SkSay("KnReady", lvl);
                    kit.Run(prep, (fx, d) =>
                    {
                        if (by == null) return false;
                        float t = fx.age / prep;
                        Vector3 right = Vector3.Cross(Vector3.up, FlatDir(by.Facing));
                        WantPose(by, Quaternion.AngleAxis(-22f * Mathf.Sin(Mathf.Clamp01(t * 1.6f) * Mathf.PI), right), false);
                        return true;
                    });
                    break;
                }
                case 1:
                {
                    // Up (KnightTakeOff): its two prints in the floor, dust and grit kicked back off them.
                    if (by == null) return;
                    SkSay("KnJump", lvl);
                    jyMarks[by] = new List<JyMark>();
                    Vector3 floor = RealGround(e.at + Vector3.up * 0.3f), dir = FlatDirOr(e.dir);
                    leapPaths[by] = new LeapPath { start = floor, launchedAt = Clock };
                    Shake(0.04f, 4f * Frame);
                    Hoofprints(floor, dir, -0.2f, 1.3f);
                    RealPuff(floor + Vector3.up * 0.1f, ToneDust, 3, 0.6f, 0.28f, 0.45f, 0.3f, -dir * 1.6f);
                    RealThud(floor, 0.8f, 3, 0.24f, 6);
                    break;
                }
                case 2:
                {
                    // (R965: the host no longer sends it; the list is what the other moments clear.)
                    if (by == null || e.target == null) return;
                    if (!jyMarks.TryGetValue(by, out var list)) jyMarks[by] = list = new List<JyMark>();
                    if (list.Find(m => m.who == e.target) == null) list.Add(new JyMark { who = e.target, lit = e.size <= 1.5f, born = Clock });
                    break;
                }
                case 3:
                {
                    if (by == null) return;
                    JyFloorMarkOff(by);
                    float dive = Mathf.Max(0.1f, e.size);
                    SkSay("KnDive", lvl);
                    kit.Run(dive, (fx, d) =>
                    {
                        if (by == null) return false;
                        Vector3 right = Vector3.Cross(Vector3.up, FlatDir(by.Facing));
                        float u = Mathf.Clamp01(fx.age / dive);
                        float lean = PawnRushFunTest.On ? 360f * Mathf.SmoothStep(0f, 1f, u) : -18f * Mathf.Sin(Mathf.PI * u);
                        WantPose(by, Quaternion.AngleAxis(lean, right), true);
                        return true;
                    });
                    var p = S3Colors(by);
                    RealStreak(by, p.main, TeamCore(by, p.light), dive + 0.1f, 0.24f, 0.2f, 0.75f);
                    break;
                }
                case 4:
                {
                    var who = e.target;
                    JyFloorMarkOff(by);
                    SkSay("KnStomp", lvl);
                    if (by != null && jyMarks.TryGetValue(by, out var list)) list.Clear();
                    Vector3 floor = RealGround((who != null ? who.FeetPoint : e.at) + Vector3.up * 0.4f);
                    if (who != null) realStruck.Remove(who);
                    RealStrike(who, e.at, Vector3.down + FlatDirOr(e.dir) * 0.3f, 3, by, 0.09f);
                    RealThud(floor, 1.3f, 5, 0.32f, 9);
                    JyShake(floor, 0.16f);
                    if (!PawnRushFunTest.On) StompFlip(by);   // (PawnRushSkillFx.KickPose.cs; the fun test goes round on its way down)
                    break;
                }
                case 5:
                {
                    // The fork: a ring of the team's metal out along the floor to its radius, dust rolling out under it.
                    float r = Mathf.Max(0.5f, e.size);
                    Vector3 c = RealGround(e.at + Vector3.up * 0.3f);
                    RealDustRing(c, 6, r * 0.85f, 0.28f);
                    var inlay = RealInlayMaterial();
                    if (inlay == null) return;
                    var (ring, ringR) = RealQuad("Fork ring", inlay);
                    var block = new MaterialPropertyBlock();
                    var f = kit.Run(0.55f, (fx, d) =>
                    {
                        float t = fx.age / 0.55f, outer = r * Mathf.Max(0.05f, Kit.EaseOut(Mathf.Clamp01(t / 0.6f)));
                        RealInlay(ring, ringR, block, by, c, Vector3.forward, outer, outer * 0.86f, 0.92f, 0f, 0f, 1f - Mathf.Clamp01((t - 0.7f) / 0.3f), true);
                        return true;
                    });
                    f.end = () => { if (ring != null) Destroy(ring.gameObject); };
                    break;
                }
                case 6:
                    RealShackle(e.target, Mathf.Max(0.3f, e.size), by);
                    SkSay("KnShackle", lvl, 1f, 0.06f);
                    break;
                case 8:
                    RealFloorMark(by, e.at, e.size > 0.5f);
                    break;
                case 7:
                {
                    if (by != null && jyMarks.TryGetValue(by, out var list)) list.Clear();
                    JyFloorMarkOff(by);
                    float turning = FlipLeft(by);
                    if (turning > 0.02f)
                    {
                        // Still going round after its stomp: it lands when its drawing does, where it then stands.
                        flipDown.Remove(by);
                        kit.Run(turning + 1f, (fx, d) =>
                        {
                            if (by == null || by.State != PawnState.Active) return false;
                            if (fx.age < turning) return true;
                            var late = e;
                            late.at = by.FeetPoint;
                            RealStompFx(late, lvl);
                            return false;
                        });
                        break;
                    }
                    SkSay("KnLand", lvl);
                    Vector3 c = RealGround(e.at + Vector3.up * 0.3f);
                    RealThud(c, 0.7f, 2, 0.24f, 4);
                    // The shoe of its landing: pressed into the floor in its metal, sinking away.
                    var shoe = RealShoe(by, "Landing shoe");
                    shoe.onFloor = true;
                    Quaternion lie = Quaternion.LookRotation(FlatDirOr(e.dir), Vector3.up);
                    var f = kit.Run(1.2f, (fx, d) =>
                    {
                        float sink = Mathf.Clamp01((fx.age - 0.8f) / 0.4f);
                        CmPlace(shoe, c + Vector3.up * (0.03f - 0.06f * sink), lie, new Vector3(0.6f, 0.15f, 0.6f) * Mathf.Lerp(1.12f, 1f, Kit.EaseOut(Mathf.Clamp01(fx.age / 0.08f))));
                        return true;
                    });
                    f.props.Add(shoe);
                    break;
                }
            }
        }

        /// <summary>A horseshoe of the team's own metal (silver, gold), bare.</summary>
        Kit.Prop RealShoe(RagdollPawn by, string name)
        {
            var m = TeamMetal(by, CmShoeGold);
            return RealMetal(SkillMeshes.Horseshoe(), Color.Lerp(m.main, m.deep, 0.85f) * (by != null && by.Team == Teams.Black ? 1f : 0.8f), name);   // (worn steel, not chrome: chrome is the floor's own white)
        }

        /// <summary>
        /// Where it will come down (JyFloorMarkFx: the same mark, gliding after the aim): a horseshoe of the team's metal, its
        /// nail holes dark, in a ring let into the floor the stamp's size, breathing a little. On the screens of the side it
        /// is aimed at a wider ring with the red line round it.
        /// </summary>
        void RealFloorMark(RagdollPawn by, Vector3 at, bool on)
        {
            if (by == null || NoAim) return;
            if (!jySpots.TryGetValue(by, out var spot)) jySpots[by] = spot = new JySpot();
            if (on && !spot.on)
            {
                spot.born = Clock;
                spot.shown = at;
            }
            spot.on = on;
            spot.at = at;
            if (!on || Clock < spot.runUntil) return;
            const float lasts = 6f;
            spot.runUntil = Clock + lasts;
            float radius = Params != null ? Params.jyStompRadius : 1.5f;
            var shoe = RealShoe(by, "Stomp floor mark");
            var holes = RealSolid(SkillMeshes.HorseshoeHoles(), new Color(0.07f, 0.06f, 0.055f), "Stomp floor mark holes");
            shoe.onFloor = holes.onFloor = true;
            var inlay = RealInlayMaterial();
            var (ring, ringR) = RealQuad("Stomp floor ring", inlay);
            var block = new MaterialPropertyBlock();
            float taken = 0f;
            var f = kit.Run(lasts, (fx, dt) =>
            {
                if (by == null || !spot.on)
                {
                    spot.runUntil = 0f;
                    return false;
                }
                spot.shown = Vector3.Lerp(spot.shown, spot.at, 1f - Mathf.Exp(-18f * Mathf.Max(0f, dt)));
                float pop = Kit.EaseOut(Mathf.Clamp01((Clock - spot.born) / 0.15f)), beat = 1f + 0.05f * Mathf.Sin(fx.age * 12f);
                Vector3 c = spot.shown;
                Quaternion lie = Quaternion.LookRotation(FlatDirOr(by.Facing), Vector3.up);
                Vector3 size = new Vector3(0.75f, 0.15f, 0.75f) * Mathf.Lerp(0.6f, 1f, pop);
                CmPlace(shoe, c + Vector3.up * 0.04f, lie, size);
                CmPlace(holes, c + Vector3.up * 0.04f, lie, size);
                bool red = kit.Threat(by);
                float outer = radius * beat * Mathf.Lerp(0.7f, 1f, pop);
                taken = Taken(taken, FoeWithin(by, spot.at, radius), dt);
                if (inlay != null) RealInlay(ring, ringR, block, by, c, Vector3.forward, outer, outer * (red ? 0.76f : 0.86f), 0.84f, red ? 1f : 0f, 0f, pop, taken: taken);
                return true;
            });
            f.props.Add(shoe);
            f.props.Add(holes);
            f.end = () => { if (ring != null) Destroy(ring.gameObject); };
        }

        /// <summary>JyShackleFx: a shoe of the team's metal standing over its ankles, driven into the floor like a staple.</summary>
        void RealShackle(RagdollPawn who, float seconds, RagdollPawn by)
        {
            if (who == null) return;
            var iron = RealShoe(by, "Fork shackle");
            bool shut = false;
            var f = kit.Run(seconds, (fx, d) =>
            {
                if (who == null) return false;
                float drop = Kit.EaseIn(Mathf.Clamp01(fx.age / 0.09f)), outk = Mathf.Clamp01((fx.age - seconds + 0.2f) / 0.2f);
                Vector3 floor = RealGround(who.FeetPoint + Vector3.up * 0.3f);
                CmPlace(iron, floor + Vector3.up * (0.12f + 0.45f * (1f - drop) - 0.3f * outk), Quaternion.LookRotation(FlatDir(who.Facing), Vector3.up) * Quaternion.Euler(-80f, 0f, 0f), Vector3.one * 0.5f);
                if (!shut && drop >= 1f)
                {
                    shut = true;
                    RealThud(floor, 0.55f, 2, 0.18f, 5);
                    RealSparks(floor + Vector3.up * 0.1f, Vector3.up, 4, 2.4f, ToneLight(by));
                }
                return true;
            });
            f.props.Add(iron);
        }

        /// <summary>Hot sparks struck off metal or stone: short lines of light flying, falling, dying.</summary>
        void RealSparks(Vector3 at, Vector3 dir, int n, float speed, Color color)
        {
            dir = dir.sqrMagnitude > 1e-6f ? dir.normalized : Vector3.up;
            for (int i = 0; i < n; i++)
            {
                Vector3 v = (dir + Random.insideUnitSphere * 0.9f).normalized * speed * Random.Range(0.6f, 1.3f), p = at;
                float life = Random.Range(0.18f, 0.38f);
                var line = LightStrip(color);
                var pts = new List<Vector3>(2);
                var f = kit.Run(life, (fx, d) =>
                {
                    v += Physics.gravity * d;
                    p += v * d;
                    float k = fx.age / life;
                    pts.Clear();
                    pts.Add(p - v * 0.028f);
                    pts.Add(p);
                    line.Build(pts, j => j == 0 ? 0.004f : 0.016f * (1f - 0.6f * k), kit.Eye);
                    line.taper = 0f;
                    line.opacity = 1f - k * k;
                    line.Apply();
                    return true;
                });
                f.strips.Add(line);
            }
        }

        // ---------------------------------------------------------------- 납작이

        /// <summary>CcFlatLook with no eyes: pressed flat by the same numbers, the shoe that did it left on its back.</summary>
        void RealFlatLook(CcLook look, float lvl)
        {
            var who = look.who;
            jyFlatPresses[who] = 0;
            var print = RealShoe(look.by, "Flat stamp");
            float born = Clock, high = Params != null ? Params.flatHigh : 0.25f, wide = Params != null ? Params.flatWide : 1.5f;
            int need = Params != null ? Mathf.Max(1, Params.flatPresses) : 5;
            float baseH = -1f;
            var f = kit.Run(Mathf.Max(0.3f, look.until - Clock) + 0.2f, (fx, d) =>
            {
                if (who == null || Clock > look.until) return false;
                int presses = jyFlatPresses.TryGetValue(who, out var pr) ? pr : 0;
                float t = Clock - born;
                float entry = t < 0.25f ? Mathf.Lerp(1.8f, wide, Kit.EaseOut(t / 0.25f)) : wide;
                float share = Mathf.Clamp01((float)presses / need);
                float h = Mathf.Lerp(high, 0.9f, share * 0.8f), w = Mathf.Lerp(entry, 1.1f, share * 0.8f);
                foreach (var o in RagdollPawn.All)
                {
                    if (o == null || o == who) continue;
                    Vector3 off = o.FeetPoint - who.FeetPoint;
                    if (Flat(off).magnitude < 0.55f * w && off.y > 0.1f && off.y < 0.9f) look.occupiedUntil = Clock + 0.15f;
                }
                if (Clock < look.occupiedUntil) h *= 0.95f;
                WantStretch(who, new Vector3(w, h, w));
                if (who.HorizontalSpeed > 0.8f) WantPose(who, Quaternion.AngleAxis(7f * Mathf.Sin(t * 11f), FlatDir(who.Facing)), false);
                if (baseH < 0f) baseH = Mathf.Max(0.8f, GiantBaseHeight(who));
                Vector3 face = FlatDir(who.Facing);
                CmPlace(print, who.FeetPoint + Vector3.up * (baseH * h + 0.015f) - face * (0.1f * w), Quaternion.LookRotation(face, Vector3.up), new Vector3(0.45f, 0.12f, 0.45f) * w);
                return true;
            });
            f.props.Add(print);
            RealPuff(who.FeetPoint + Vector3.up * 0.1f, ToneDust, 3, 0.6f, 0.3f, 0.4f, 0.15f);
        }

        void RealFlatPress(SkillFxEvent e, float lvl)
        {
            var who = e.target != null ? e.target : e.by;
            if (who == null) return;
            int need = Mathf.Max(1, Mathf.RoundToInt(e.size));
            jyFlatPresses[who] = e.count;
            if (e.count < need)
            {
                RealPuff(who.FeetPoint + Vector3.up * 0.08f, ToneDust, 1, 0.4f, 0.18f, 0.3f, 0.1f);
                SkSay("KnFlatPress", lvl, 1f + 0.06f * e.count);
                return;
            }
            RealPuff(who.Hips.position, ToneDust, 4, 0.6f, 0.3f, 0.4f, 0.4f);
            SkSay("KnUnflat", lvl);
            kit.Run(0.35f, (fx, d) =>
            {
                if (who == null) return false;
                WantPose(who, Quaternion.AngleAxis(360f * Kit.EaseOut(fx.age / 0.35f), Vector3.up), false);
                return true;
            });
        }

        // ---------------------------------------------------------------- 뒷발차기

        // (12-28, the user: "나이트 뒷발 차기 이펙트를 좀 더 맛있게 해줘": it gathers itself and scrapes the floor, the body throws its weight
        // into the kick, the shoes go out with the air after them, and a hit has a hold, a burst, the shoes' prints on the one
        // it struck and a trail of dust to where that one comes down.)
        void RealKick(SkillFxEvent e, float lvl)
        {
            var by = e.by;
            Vector3 back = -FlatDir(e.dir);
            if (e.count == 0)
            {
                RealPuff(e.at + Vector3.up * 0.05f, ToneDust, 3, 0.4f, 0.26f, 0.35f, 0.1f);
                if (by == null) return;
                bool snorts = e.size > 0f;   // (the 12-05 fun test's, with its sounds)
                float windup = Mathf.Clamp(snorts ? e.size : Params != null ? Params.kickWindup : 0.2f, 0.1f, 2f);
                if (snorts)
                {
                    SkSay("KnSnort", lvl);
                }
                RealSnort(by);
                RealScrape(by, 1f);
                KickGather(by, windup);   // (PawnRushSkillFx.KickPose.cs)
                bool again = false;
                kit.Run(windup, (fx, d) =>
                {
                    if (by == null) return false;
                    if (!again && fx.age >= windup * 0.5f)
                    {
                        again = true;
                        if (snorts)
                        {
                            SkSay("KnSnort", 0.8f * lvl);
                            RealSnort(by);
                        }
                        RealScrape(by, -1f);
                    }
                    float t = Mathf.Clamp01(fx.age / windup);
                    WantStretch(by, new Vector3(1f + 0.05f * t, 1f - 0.09f * t, 1f + 0.05f * t));
                    return true;
                });
                return;
            }
            bool hit = e.count > 1;
            Vector3 behind = e.at + back * 0.85f + Vector3.up * 0.45f, floor = RealGround(e.at + back * 0.6f + Vector3.up * 0.4f);
            if (hit)
            {
                HitStop(6f * Frame);
                Shake(0.12f, 14f * Frame);
            }
            SkSay(hit ? "KnKickHit" : "KnKickMiss", lvl);
            var p = S3Colors(by);
            KickThrow(by, hit);   // (PawnRushSkillFx.KickPose.cs)
            RealThud(RealGround(e.at - back * 0.15f + Vector3.up * 0.4f), 0.55f, 2, 0.2f, 5);
            if (!PawnRushFunTest.On)
            {
                RealKickHooves(e, back);
                if (hit)
                {
                    Vector3 on = behind + back * 0.45f + Vector3.up * 0.35f;
                    Color gold = CmGold.main;
                    RealBlowRing(on - Vector3.up * 0.1f, back, 1.35f, 0.22f, gold);
                    RealBurst(on, back, 14, 1.15f, 0.075f, Color.Lerp(gold, Color.white, 0.45f), 62f);
                    RealSparks(on, back + Vector3.up * 0.4f, 26, 7.5f, gold);
                    RealSparks(on, back + Vector3.up * 0.2f, 8, 4.5f, Color.Lerp(gold, Color.white, 0.7f));
                    RealKicked(by, back, behind, e.count - 1);
                }
            }
            RealHalfRing(behind, back, p.main, TeamCore(by, p.light), hit ? 0.95f : 0.62f);
            RealPuff(e.at + back * 0.6f + Vector3.up * 0.1f, ToneDust, 5, 0.9f, 0.34f, 0.4f, 0.2f, back * 1.3f, 0.75f, 0.24f);
            RealChips(floor + Vector3.up * 0.06f, back + Vector3.up * 0.55f, FloorColor(floor), hit ? 18 : 9, 5.2f, 1.4f);
            RealStreak(by, p.main, TeamCore(by, p.light), 0.35f, 0.22f, 0.12f);
        }

        /// <summary>A hind shoe scraped back over the floor: dust and grit thrown out behind it.</summary>
        void RealScrape(RagdollPawn by, float foot)
        {
            Vector3 back = -FlatDir(by.Facing), side = Vector3.Cross(Vector3.up, back);
            Vector3 at = RealGround(by.FeetPoint + back * 0.2f + side * (0.14f * foot) + Vector3.up * 0.3f);
            SkSay("KnScrape", S3Heard(at));
            RealPuff(at + Vector3.up * 0.06f, ToneDust, 3, 0.55f, 0.28f, 0.45f, 0.2f, back * 2f, 0.75f, 0.42f);
            RealChips(at + Vector3.up * 0.05f, back + Vector3.up * 0.7f, FloorColor(at), 5, 3f);
        }

        /// <summary><paramref name="n"/> short lines of air shot out of a blow at <paramref name="at"/>, within
        /// <paramref name="cone"/> degrees of <paramref name="dir"/>: out fast, drawn after themselves, gone in a third of a second.</summary>
        void RealBurst(Vector3 at, Vector3 dir, int n, float reach, float width, Color color, float cone)
        {
            dir = dir.sqrMagnitude > 1e-6f ? dir.normalized : Vector3.up;
            Vector3 off = Vector3.Cross(dir, Mathf.Abs(dir.y) > 0.9f ? Vector3.right : Vector3.up).normalized;
            float start = Random.Range(0f, 360f);
            for (int i = 0; i < n; i++)
            {
                Vector3 way = Quaternion.AngleAxis(start + (i + Random.Range(-0.3f, 0.3f)) * 360f / n, dir) * Quaternion.AngleAxis(cone * Random.Range(0.55f, 1f), off) * dir;
                float far = reach * Random.Range(0.6f, 1.15f), life = Random.Range(0.18f, 0.28f), wide = width * Random.Range(0.7f, 1.2f);
                var line = WispStrip(color, Color.Lerp(color, Color.white, 0.6f), true);
                var pts = new List<Vector3>(5);
                var f = kit.Run(life, (fx, d) =>
                {
                    float t = fx.age / life, tip = Kit.EaseOut(t), tail = Mathf.Clamp01(t * 1.35f - 0.35f);
                    pts.Clear();
                    for (int j = 0; j < 5; j++) pts.Add(at + way * (0.18f + far * Mathf.Lerp(tail, tip, j / 4f)));
                    line.Build(pts, j => wide * (1f - 0.5f * t), kit.Eye);
                    line.opacity = 1f - t * t;
                    line.Apply();
                    return true;
                });
                f.strips.Add(line);
            }
        }

        /// <summary>The ones the kick struck: its two shoes' prints left on each a moment, dust torn off it as it flies, and more where
        /// it comes down.</summary>
        void RealKicked(RagdollPawn by, Vector3 back, Vector3 behind, int most)
        {
            var near = new List<RagdollPawn>();
            foreach (var o in RagdollPawn.All)
                if (o != null && o != by && o.bodies != null && (by == null || o.Team != by.Team || o.Team == Teams.None) && Flat(o.Hips.position - behind).magnitude < 1.9f) near.Add(o);
            near.Sort((a, b) => Flat(a.Hips.position - behind).sqrMagnitude.CompareTo(Flat(b.Hips.position - behind).sqrMagnitude));
            for (int i = 0; i < Mathf.Min(most, near.Count); i++)
            {
                var who = near[i];
                var left = RealShoe(by, "Kick print");
                var right = RealShoe(by, "Kick print");
                // Where the shoes met it, carried along with the body.
                Transform body = who.bodies[(int)BodyId.Chest].transform;
                Vector3 side = Vector3.Cross(Vector3.up, back);
                Vector3 spot = body.InverseTransformPoint(body.position - back * 0.22f + Vector3.up * 0.04f);
                Quaternion lie = Quaternion.Inverse(body.rotation) * (Quaternion.LookRotation(Vector3.up, back) * Quaternion.Euler(0f, 180f, 0f));
                Vector3 apart = body.InverseTransformDirection(side) * 0.1f;
                float next = 0.02f;
                bool down = false;
                var f = kit.Run(1f, (fx, d) =>
                {
                    if (who == null || body == null) return false;
                    float s = 0.24f * Mathf.Lerp(1.6f, 1f, Kit.EaseOut(Mathf.Clamp01(fx.age / 0.07f))) * (1f - Mathf.Clamp01((fx.age - 0.45f) / 0.15f));
                    Vector3 c = body.TransformPoint(spot), gap = body.TransformDirection(apart);
                    CmPlace(left, c - gap, body.rotation * lie, Vector3.one * Mathf.Max(0.005f, s));
                    CmPlace(right, c + gap, body.rotation * lie, Vector3.one * Mathf.Max(0.005f, s));
                    if (!down && fx.age < 0.6f && fx.age >= next)
                    {
                        next = fx.age + 0.06f;
                        RealPuff(who.Hips.position - Vector3.up * 0.2f, ToneDust, 1, 0.12f, 0.24f, 0.32f, 0.05f, default, 0.75f, 0.2f);
                    }
                    if (!down && fx.age > 0.22f && who.Hips.position.y - FloorUnder(who).y < 0.6f)
                    {
                        down = true;
                        Vector3 floor = FloorUnder(who);
                        RealThud(floor, 1.1f, 4, 0.28f, 10);
                        RealPuff(floor + Vector3.up * 0.12f, ToneDust, 2, 0.6f, 0.32f, 0.4f, 0.2f, back * 0.8f, 0.75f, 0.24f);
                        JyShake(floor, 0.07f);
                    }
                    return true;
                });
                f.props.Add(left);
                f.props.Add(right);
            }
        }

        /// <summary>KickHooves: the two hind shoes, of the team's bare metal, flying back and apart, the air drawn after them.</summary>
        void RealKickHooves(SkillFxEvent e, Vector3 back)
        {
            Vector3 side = Vector3.Cross(Vector3.up, back);
            var left = RealShoe(e.by, "Left hoof");
            var right = RealShoe(e.by, "Right hoof");
            Color main = Color.Lerp(TonePaint(e.by), ToneLine(e.by), 0.5f);
            var air = new[] { WispStrip(main, ToneLight(e.by)), WispStrip(main, ToneLight(e.by)) };
            Quaternion face = Quaternion.LookRotation(Vector3.up, back) * Quaternion.Euler(0f, 180f, 0f);
            var pts = new List<Vector3>(7);
            const float lasts = 0.32f;
            var f = kit.Run(lasts, (fx, d) =>
            {
                float t = Mathf.Clamp01(fx.age / lasts), outwards = Kit.EaseOut(Mathf.Min(1f, t * 1.9f));
                Vector3 Way(float o, float s) => e.at + back * (0.15f + o * 1.12f) + Vector3.up * (0.12f + o * 0.46f) + side * (s * (0.13f + o * 0.36f));
                float size = 0.55f * Mathf.Max(0.02f, 1f - Mathf.SmoothStep(0f, 1f, (t - 0.6f) / 0.4f));
                CmPlace(left, Way(outwards, -1f), face * Quaternion.Euler(0f, -18f, 0f), Vector3.one * size);
                CmPlace(right, Way(outwards, 1f), face * Quaternion.Euler(0f, 18f, 0f), Vector3.one * size);
                float tail = Mathf.Clamp01(t * 1.6f - 0.45f);
                for (int i = 0; i < 2; i++)
                {
                    pts.Clear();
                    for (int j = 0; j < 7; j++) pts.Add(Way(Mathf.Lerp(tail * 0.9f, outwards, j / 6f), i == 0 ? -1f : 1f));
                    air[i].Build(pts, j => Mathf.Lerp(0.08f, 0.3f, j / 6f), kit.Eye);
                    air[i].opacity = 0.85f * (1f - Mathf.Clamp01((t - 0.45f) / 0.55f));
                    air[i].Apply();
                }
                return true;
            });
            f.props.Add(left);
            f.props.Add(right);
            foreach (var a in air) f.strips.Add(a);
        }

        /// <summary>Kit.HalfRing as moved air: the same 140 degrees standing across the push, over the top, spreading and thinning.</summary>
        void RealHalfRing(Vector3 at, Vector3 dir, Color main, Color core, float radius)
        {
            var arc = WispStrip(Color.Lerp(main, core, 0.3f), core, true);
            var f = kit.Run(16f * Frame, (fx, d) =>
            {
                float a = fx.age / Frame, k = Kit.EaseOut(Mathf.Clamp01(a / 6f));
                RealArc(arc, at + dir * (0.15f + 0.2f * k), Vector3.up, dir, radius * Mathf.Lerp(0.35f, 1.05f, k), 70f, 0.3f * Mathf.Lerp(0.7f, 1.15f, a / 16f), 1f - Mathf.Clamp01((a - 6f) / 10f));
                return true;
            });
            f.strips.Add(arc);
        }

        /// <summary>Snort: a puff of steam out of either nostril.</summary>
        void RealSnort(RagdollPawn by)
        {
            Vector3 head = DrawnHead(by), face = FlatDir(by.Facing), side = Vector3.Cross(Vector3.up, face);
            for (int s = -1; s <= 1; s += 2)
                RealPuff(head + face * 0.2f + side * (0.08f * s) - Vector3.up * 0.08f, CmSteam, 2, 0.4f, 0.18f, 0.45f, 0.1f, (face + side * (0.6f * s)) * 1.4f, 0.92f, 0.42f);
        }
    }
}
