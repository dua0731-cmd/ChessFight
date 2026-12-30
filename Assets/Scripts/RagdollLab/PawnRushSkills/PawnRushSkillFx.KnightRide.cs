using System.Collections.Generic;
using ChessFight.Gameplay;
using UnityEngine;
using Kit = ChessFight.RagdollLab.SkillInkKit;
using Random = UnityEngine.Random;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// The knight's 콩콩 밟기 (222) and 태우고 달리기 (223) as every PC draws them, from their moments (RagdollPawn.KnightRide.cs). A light
    /// prototype on purpose (the user, 2026-12-31: "이펙트까지 끝까지 해서 다 만들 게 아니라 가벼운 프로토타입으로 끝까지"): the bodies' poses, the
    /// horse's own sounds and a little dust, all borrowed; no effects of their own yet.
    /// </summary>
    public partial class PawnRushSkillFx
    {
        // On all fours: the body level, all four legs down to the floor. (degrees the front and the hind legs swing, + front ahead, + hind behind)
        static KickPose KgFours(float front, float hind, float rock = 0f, float lift = 0f, float head = 0f) =>
            KickKey(64f + rock, -10f, -62f - 0.5f * rock + head, 64f + front, 0.12f, -64f + hind, lift + 0.05f);

        // Sat back on its hind legs, front legs dug in: the dead stop.
        static readonly KickPose KgDig = KickKey(-26f, 6f, 16f, 92f, 0.1f, -58f, -0.04f);

        /// <summary>From KnightRushFx: the moments of the second pair.</summary>
        void KnightRideFx(SkillFxEvent e, KrShow show, float lvl, Vector3 dir)
        {
            var by = e.by;
            switch (e.count)
            {
                case RagdollPawn.KhOff:
                {
                    // One hop: up like a spring, tucked over the top, both hind legs down. The third goes once round first.
                    int n = Mathf.Clamp(Mathf.RoundToInt(e.normal.x), 0, 2);
                    float air = Mathf.Max(0.25f, e.size), rise = Mathf.Clamp(e.normal.z, 0.08f, 1f);
                    SkSay("KnJump", lvl * (0.8f + 0.1f * n), 1.24f - 0.1f * n);
                    if (n == 2) KrNeigh(0.7f * lvl);
                    Vector3 floor = RealGround(e.at + Vector3.up * 0.3f);
                    if (e.at.y - floor.y < 0.2f) RealPuff(floor + Vector3.up * 0.08f, ToneDust, 3, 0.5f, 0.24f, 0.4f, 0.4f);
                    KrPose(by, air + 0.25f, t =>
                    {
                        float up = Mathf.Clamp01(t / rise), down = Mathf.Clamp01((t - air + 0.2f) / 0.16f), round = n == 2 ? 360f * Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - 0.12f) / Mathf.Max(0.2f, air - 0.36f))) : 0f;
                        var top = KrOverTop;
                        top.arms += 30f * Mathf.Sin(t * 22f);
                        var pose = up < 1f && down <= 0f ? KickPose.Lerp(KrSpring, top, Mathf.SmoothStep(0f, 1f, up)) : KickPose.Lerp(top, KrStampDown, down);
                        pose.pitch += round;
                        WantKick(by, pose);
                        float stretch = 0.22f * (1f - up) + 0.14f * down;
                        WantStretch(by, new Vector3(1f - 0.45f * stretch, 1f + stretch, 1f - 0.45f * stretch));
                    });
                    break;
                }
                case RagdollPawn.KhLand:
                {
                    Vector3 floor = RealGround(e.at + Vector3.up * 0.3f);
                    SkSay("KnLand", lvl, 1.2f - 0.12f * e.size);
                    RealPuff(floor + Vector3.up * 0.06f, ToneDust, 3, 0.5f, 0.22f, 0.36f, 0.35f);
                    KrPose(by, 0.12f, t => WantStretch(by, KrPress(0.3f * Mathf.Sin(Mathf.Clamp01(t / 0.12f) * Mathf.PI))));
                    break;
                }
                case RagdollPawn.KhBoom:
                {
                    Vector3 floor = RealGround(e.at + Vector3.up * 0.3f);
                    SkSay("KnStomp", 1.1f * lvl, 0.86f);
                    RealDustRing(floor, 6, Mathf.Max(0.8f, e.size), 0.2f);
                    RealThud(floor, 1.4f, 3, 0.2f, 12);
                    JyShake(floor, 0.2f);
                    KrPose(by, 0.24f, t => WantStretch(by, KrPress(0.36f * Mathf.Sin(Mathf.Clamp01(t / 0.24f) * Mathf.PI))));
                    break;
                }
                case RagdollPawn.KgRear:
                {
                    // Up on its hind legs with a neigh, pawing; then down on all fours.
                    float up = Mathf.Max(0.2f, e.size);
                    KrNeigh(1.2f * lvl);
                    show.busyUntil = Clock + up;
                    KrPose(by, up + 0.1f, t =>
                    {
                        var rear = KrRearUp;
                        rear.arms += 26f * Mathf.Sin(t * 34f);
                        WantKick(by, t < up * 0.5f ? KickPose.Lerp(KickRest, rear, Kit.EaseOut(t / (up * 0.5f)))
                            : t < up * 0.75f ? rear : KickPose.Lerp(rear, KgFours(0f, 0f), Kit.EaseIn(Mathf.Clamp01((t - up * 0.75f) / (up * 0.25f)))));
                    });
                    break;
                }
                case RagdollPawn.KgGo:
                {
                    Vector3 floor = RealGround(e.at + Vector3.up * 0.3f);
                    SkSay("KnStomp", 0.7f * lvl, 1.2f);
                    RealPuff(floor + Vector3.up * 0.08f, ToneDust, 4, 0.6f, 0.28f, 0.42f, 0.4f, -dir * 1.4f);
                    show.deed++;
                    KgGallopLook(by, show);
                    break;
                }
                case RagdollPawn.KgOn:
                    SkSay("KnKickHit", 0.8f * lvl, 1.25f);
                    if (e.target != null) kgOnAt[e.target] = Clock;
                    if (by == Viewer) UltClip(UltClipId.Tick, 0.5f, 1.3f);
                    break;
                case RagdollPawn.KgOff:
                    if (e.size > 1.5f) SkSay("KnJump", lvl, 0.9f);
                    if (e.target != null) kgOnAt.Remove(e.target);
                    break;
                case RagdollPawn.KgPress:
                    SkSay("KnFlatPress", 0.7f * lvl, 1.1f);
                    break;
                case RagdollPawn.KgStop:
                {
                    // The dead stop: sat back, all four dug in, dust ahead.
                    float hold = Mathf.Max(0.2f, e.size), fast = Mathf.Clamp01(e.normal.x / 6f);
                    Vector3 floor = RealGround(e.at + Vector3.up * 0.3f);
                    SkSay("KnScrape", lvl, 1f);
                    if (fast > 0.3f) KrNeigh(0.6f * lvl);
                    for (int i = 0; i < 4; i++) RealPuff(floor + dir * (0.25f + 0.2f * i) + Vector3.up * 0.06f, ToneDust, 2, 0.4f, 0.26f, 0.45f, 0.35f, dir * 2.2f * fast, 0.8f, 0.45f);
                    JyShake(floor, 0.12f * fast);
                    KrPose(by, hold + 0.1f, t => WantKick(by, t < 0.07f ? KickPose.Lerp(KgFours(20f, -30f), KgDig, t / 0.07f)
                        : t < hold * 0.6f ? KgDig : KickPose.Lerp(KgDig, KickRest, Mathf.SmoothStep(0f, 1f, (t - hold * 0.6f) / (hold * 0.4f + 0.1f)))));
                    break;
                }
            }
        }

        /// <summary>When each rider was tossed up (Clock).</summary>
        readonly Dictionary<RagdollPawn, float> kgOnAt = new Dictionary<RagdollPawn, float>();

        /// <summary>As long as it gallops: the legs, the hoofbeats, the dust, the ring of its time left, and those on its back.</summary>
        void KgGallopLook(RagdollPawn by, KrShow show)
        {
            if (show.raging) return;
            show.raging = true;
            show.gait = 0f;
            var ring = LightStrip(ToneLine(by));
            var low = LightStrip(ToneWarn);
            var pts = new List<Vector3>(34);
            int strides = 0;
            float air = 0f;
            var f = kit.Run(60f, (fx, d) =>
            {
                if (by == null || !by.KgGallops) return false;
                float v = by.HorizontalSpeed;
                KrHoofbeats(by, show, d, v, -1f);
                float phase = show.gait * Mathf.PI * 2f, run = Mathf.Clamp01(v / 4.5f), in4 = Mathf.Clamp01(fx.age / 0.12f);
                if (by.State == PawnState.Active && !by.BeingHeld)
                {
                    air = Mathf.MoveTowards(air, by.Grounded ? 0f : 1f, d * 8f);
                    // Reaching out fore and aft, then all four gathered under it.
                    float s = Mathf.Sin(phase), idle = Mathf.Sin(fx.age * 9f) * (1f - run);
                    var ground = KgFours(52f * s * run + 14f * idle, 48f * Mathf.Sin(phase - 0.45f) * run, 10f * Mathf.Cos(phase) * run, (0.03f + 0.1f * Mathf.Max(0f, -s)) * run, 6f * idle);
                    WantKick(by, KickPose.Lerp(KickRest, KickPose.Lerp(ground, KgFours(58f, 58f, -6f), air), in4));
                    if (by.Grounded && v > 1f && show.gait >= strides + 1)
                    {
                        strides = Mathf.FloorToInt(show.gait);
                        Vector3 go = FlatDir(by.Facing), floor = RealGround(by.FeetPoint + Vector3.up * 0.3f);
                        RealPuff(floor - go * 0.3f + Vector3.up * 0.06f, ToneDust, 2, 0.45f, 0.26f, 0.44f, 0.3f, -go * 2.2f, 0.75f, 0.4f);
                        Hoofprints(floor, go, -0.1f, 0.8f);
                    }
                }
                foreach (var o in RagdollPawn.All)
                    if (o != null && o.KgCarrier == by) KgRiderLook(by, o, phase, run);
                bool last = by.KgLeft < 2f;
                KrRing(last ? low : ring, pts, DrawnHead(by) + Vector3.up * (0.75f + 0.45f * Mathf.Min(2, by.KgCarries)), by.KgShare, 9f, last ? 0.55f + 0.45f * Mathf.Sin(fx.age * 16f) : 1f);
                (last ? ring : low).Hide();
                return true;
            });
            f.strips.Add(ring);
            f.strips.Add(low);
            f.end = () => show.raging = false;
        }

        /// <summary>An enemy on its back: over the horse's head once round, then across it like a sack, legs and arms going, the third
        /// sat on the other two; a team mate rides as one should.</summary>
        void KgRiderLook(RagdollPawn by, RagdollPawn o, float phase, float run)
        {
            Vector3 f = FlatDir(by.Facing), side = Vector3.Cross(Vector3.up, f);
            if (!kgOnAt.TryGetValue(o, out float at)) kgOnAt[o] = at = Clock;
            float since = Clock - at, u = Mathf.Clamp01(since / KnightRideFeel.UpSeconds), beat = Mathf.Sin(phase - 0.8f * o.KgSeat) * run, t = Clock * 17f + o.KgSeat * 2f;
            if (o.Team == by.Team && by.Team != Teams.None)
            {
                WantKick(o, KickKey(-8f + 9f * beat, 0f, 6f * beat, 64f, -0.05f, -56f));
                return;
            }
            float row = Mathf.Sin(t), kick = Mathf.Sin(t * 0.83f + 1f);
            if (o.KgSeat >= 2)
            {
                WantPose(o, Quaternion.AngleAxis(-360f * Mathf.SmoothStep(0f, 1f, u), side) * Quaternion.AngleAxis(16f * beat + 10f * row, f), true);
                WantKick(o, KickKey(-10f + 14f * beat, 0f, 10f * beat, 140f + 34f * row, 0f, -50f + 24f * kick));
                return;
            }
            float lie = (o.KgSeat == 0 ? 96f : -96f) + 9f * beat;
            WantPose(o, Quaternion.AngleAxis(-360f * Mathf.SmoothStep(0f, 1f, u), side) * Quaternion.AngleAxis(lie * u, f), true);
            WantKick(o, KickKey(6f * row, 10f * beat, 24f * beat, 96f + 58f * row, 0.05f, 40f * kick));
        }
    }
}
