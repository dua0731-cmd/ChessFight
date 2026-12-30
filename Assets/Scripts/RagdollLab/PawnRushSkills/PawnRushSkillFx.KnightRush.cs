using System.Collections.Generic;
using ChessFight.Gameplay;
using UnityEngine;
using Kit = ChessFight.RagdollLab.SkillInkKit;
using Random = UnityEngine.Random;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// R1253: the knight's leap (220) and its rage (221) as every PC draws them, from their own moments (SkillFxKind.KnightRush,
    /// RagdollPawn.KnightRush.cs). Of R1227's stuff: dust, steam, bare metal, chips; no words, no light round the body - what is
    /// to laugh at is the horse itself, bent bone by bone over the pose its body has (PawnRushSkillFx.KickPose.cs).
    ///   the leap    over it goes like a horse over a fence; the horseshoe and its ring on the floor where the second press
    ///               would stomp, and on its own player's screen the way there; the hind legs driven down, a somersault off the
    ///               flat one, or a stagger when it hit nobody.
    ///   the rage    up on its hind legs, the bridle bursts off its head, then a gallop with steam and flying dust, its time
    ///               left a ring over its head (as the strong rook's), red at the last; then its legs give, it drops, and lies
    ///               there heaving and steaming until the blue ring is full.
    /// Drawn only: nothing here is sent or moves a body. Not seen in Unity by the user yet.
    /// </summary>
    public partial class PawnRushSkillFx
    {
        sealed class KrShow
        {
            public int deed;                    // a new pose ends the one before it
            public bool raging, panting;
            public float popped = -9f;          // when its ring last jumped (time won)
            public float busyUntil;             // a pose of its own runs: no gallop
            // The mark.
            public bool on, drawn;
            public Vector3 at, shown, land, way, up = Vector3.up;
            public float born, radius = 1.1f;
        }

        readonly Dictionary<RagdollPawn, KrShow> krShows = new Dictionary<RagdollPawn, KrShow>();

        KrShow KrOf(RagdollPawn by)
        {
            if (!krShows.TryGetValue(by, out var show)) krShows[by] = show = new KrShow();
            return show;
        }

        // Springing off, front legs thrown up; over the top, knees tucked, hind legs trailing; reaching down for the floor.
        static readonly KickPose KrSpring = KickKey(-18f, -6f, -12f, 88f, 0.2f, 34f), KrOverTop = KickKey(6f, 6f, -4f, 66f, 0.12f, 52f),
            KrReachDown = KickKey(10f, -4f, -12f, 34f, 0.02f, 4f);
        // Gathered over the one below; both hind legs driven down.
        static readonly KickPose KrGather = KickKey(-14f, 14f, 18f, 100f, -0.05f, -34f), KrStampDown = KickKey(-8f, -8f, -10f, 118f, 0.32f, -4f);
        // Up on the hind legs: they stay under it.
        static readonly KickPose KrRearUp = KickKey(-30f, -8f, 8f, 100f, 0.14f, 26f, 0.16f);

        void KnightRushFx(SkillFxEvent e)
        {
            S3Build();
            if (kit == null || e.by == null) return;
            var by = e.by;
            var show = KrOf(by);
            float lvl = S3Heard(e.at);
            Vector3 dir = FlatDirOr(e.dir);
            switch (e.count)
            {
                case RagdollPawn.KrCrouch:
                {
                    float press = Mathf.Max(0.04f, e.size);
                    SkSay("KnReady", 0.7f * lvl, 1.1f);
                    KrPose(by, press + 0.1f, t => WantStretch(by, new Vector3(1f + 0.07f * Mathf.Sin(Mathf.Clamp01(t / press) * Mathf.PI * 0.5f),
                        1f - 0.2f * Mathf.Sin(Mathf.Clamp01(t / press) * Mathf.PI * 0.5f), 1f + 0.07f)));
                    break;
                }
                case RagdollPawn.KrLeapOff:
                {
                    float air = Mathf.Max(0.3f, e.size);
                    SkSay("KnJump", lvl);
                    Vector3 floor = RealGround(e.at + Vector3.up * 0.3f);
                    Hoofprints(floor, dir, -0.2f, 1.3f);
                    RealPuff(floor + Vector3.up * 0.1f, ToneDust, 4, 0.7f, 0.3f, 0.45f, 0.3f, -dir * 1.8f);
                    RealThud(floor, 0.9f, 3, 0.24f, 7);
                    show.land = e.normal;
                    show.way = dir;
                    KrPose(by, air + 0.12f, t =>
                    {
                        float u = t / air;
                        var pose = u < 0.16f ? KickPose.Lerp(KickRest, KrSpring, Mathf.Sqrt(u / 0.16f))
                            : u < 0.5f ? KickPose.Lerp(KrSpring, KrOverTop, Mathf.SmoothStep(0f, 1f, (u - 0.16f) / 0.34f))
                            : u < 0.95f ? KickPose.Lerp(KrOverTop, KrReachDown, Mathf.SmoothStep(0f, 1f, (u - 0.5f) / 0.45f))
                            : KickPose.Lerp(KrReachDown, KickRest, (u - 0.95f) / 0.15f);
                        WantKick(by, pose);
                    });
                    var p = S3Colors(by);
                    RealStreak(by, p.main, TeamCore(by, p.light), air * 0.55f, 0.2f, 0.16f, 0.5f);
                    break;
                }
                case RagdollPawn.KrMarkOn:
                    KrMark(by, show, e.at, true, e.size, e.normal);
                    break;
                case RagdollPawn.KrMarkOff:
                    KrMark(by, show, e.at, false, e.size, e.normal);
                    break;
                case RagdollPawn.KrDive:
                {
                    KrMark(by, show, e.at, false, 0f, show.land);
                    float dive = Mathf.Max(0.1f, e.size);
                    SkSay("KnDive", lvl);
                    KrPose(by, dive + 0.08f, t =>
                    {
                        float u = Mathf.Clamp01(t / dive);
                        WantKick(by, u < 0.45f ? KickPose.Lerp(KrOverTop, KrGather, Mathf.SmoothStep(0f, 1f, u / 0.45f)) : KickPose.Lerp(KrGather, KrStampDown, Kit.EaseOut((u - 0.45f) / 0.4f)));
                    });
                    var p = S3Colors(by);
                    RealStreak(by, p.main, TeamCore(by, p.light), dive + 0.1f, 0.26f, 0.2f, 0.8f);
                    break;
                }
                case RagdollPawn.KrHit:
                {
                    var who = e.target;
                    SkSay("KnStomp", lvl);
                    Vector3 floor = RealGround((who != null ? who.FeetPoint : e.at) + Vector3.up * 0.4f);
                    if (who != null) realStruck.Remove(who);
                    RealStrike(who, e.at, Vector3.down + dir * 0.3f, 3, by, 0.09f);
                    RealThud(floor, 1.2f, 2, 0.13f, 12);   // (low and thin: the flat one is what is to be seen)
                    JyShake(floor, 0.18f);
                    KrPose(by, 0.2f, t => WantKick(by, KickPose.Lerp(KrStampDown, KrGather, Mathf.Clamp01(t / 0.12f))));
                    break;
                }
                case RagdollPawn.KrFork:
                {
                    float r = Mathf.Max(0.5f, e.size);
                    Vector3 c = RealGround(e.at + Vector3.up * 0.3f);
                    RealDustRing(c, 3, r * 0.85f, 0.14f);
                    var inlay = RealInlayMaterial();
                    if (inlay == null) return;
                    var (ring, ringR) = RealQuad("Knight fork ring", inlay);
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
                case RagdollPawn.KrTied:
                    RealShackle(e.target, Mathf.Max(0.3f, e.size), by);
                    SkSay("KnShackle", lvl, 1f, 0.06f);
                    break;
                case RagdollPawn.KrMiss:
                    KrMissLook(by, e.at, dir, Mathf.Max(0.2f, e.size), lvl);
                    break;
                case RagdollPawn.KrLand:
                {
                    KrMark(by, show, e.at, false, 0f, show.land);
                    show.deed++;
                    SkSay("KnLand", lvl);
                    Vector3 c = RealGround(e.at + Vector3.up * 0.3f);
                    RealThud(c, 0.8f, 3, 0.24f, 5);
                    Hoofprints(c, dir, 0.1f, 1f);
                    KrPose(by, 0.2f, t => WantStretch(by, KrPress(0.14f * Mathf.Sin(Mathf.Clamp01(t / 0.2f) * Mathf.PI))));
                    break;
                }
                case RagdollPawn.KrHopOff:
                {
                    // Off the flat one and once round forward, tucked.
                    SkSay("KnJump", lvl, 1.12f);
                    Vector3 floor = RealGround(e.at + Vector3.up * 0.3f);
                    RealPuff(floor + Vector3.up * 0.3f, ToneDust, 3, 0.6f, 0.28f, 0.4f, 0.4f);
                    const float air = 0.52f;
                    KrPose(by, air + 0.16f, t =>
                    {
                        float u = Mathf.Clamp01(t / air), tuck = Mathf.Sin(Mathf.PI * u);
                        if (u < 1f) WantKick(by, KickKey(360f * Mathf.Lerp(u, Mathf.SmoothStep(0f, 1f, u), 0.6f), 16f * tuck, 18f * tuck, 70f * tuck, -0.05f * tuck, 0f));
                    });
                    break;
                }
                case RagdollPawn.KrBonk:
                {
                    // Into the wall: pressed flat against it, plaster and dust, then down it slides.
                    KrMark(by, show, by.FeetPoint, false, 0f, show.land);
                    SkSay("KnKickHit", lvl, 0.85f);
                    JyShake(e.at, 0.12f);
                    RealBlowRing(e.at, -dir, 0.9f, 0.2f, ToneDust.main);
                    RealChips(e.at, -dir + Vector3.up * 0.5f, FloorColor(by.FeetPoint), 12, 3.4f, 1.1f);
                    float along = Mathf.Abs(dir.x) > Mathf.Abs(dir.z) ? 0f : 1f;
                    KrPose(by, 0.45f, t =>
                    {
                        float k = Mathf.Clamp01(1f - t / 0.45f);
                        WantKick(by, KickKey(-10f * k, -8f * k, -20f * k, 120f * k, 0.08f * k, 24f * k));
                        WantStretch(by, along > 0.5f ? new Vector3(1f + 0.12f * k, 1f, 1f - 0.3f * k) : new Vector3(1f - 0.3f * k, 1f, 1f + 0.12f * k));
                    });
                    break;
                }
                case RagdollPawn.KrRear:
                {
                    // Up on its hind legs, front legs pawing the air.
                    float up = Mathf.Max(0.2f, e.size);
                    SkSay("KnReady", lvl);
                    SkSay("KnSnort", lvl, 0.9f, 0.05f);
                    RealSnort(by);
                    show.busyUntil = Clock + up + 0.12f;
                    KrPose(by, up + 0.12f, t =>
                    {
                        var rear = KrRearUp;
                        rear.arms += 24f * Mathf.Sin(t * 34f);
                        rear.head += 8f * Mathf.Sin(t * 26f);
                        WantKick(by, t < up * 0.45f ? KickPose.Lerp(KickRest, rear, Kit.EaseOut(t / (up * 0.45f)))
                            : t < up * 0.8f ? rear : KickPose.Lerp(rear, KickKey(10f, 6f, 10f, 20f, 0f, 0f), Kit.EaseIn((t - up * 0.8f) / (up * 0.2f))));
                    });
                    RealScrape(by, 1f);
                    break;
                }
                case RagdollPawn.KrFree:
                {
                    // Down again with a thud: the bridle bursts off its head.
                    Vector3 floor = RealGround(e.at + Vector3.up * 0.3f);
                    SkSay("KnStomp", 0.8f * lvl, 1.15f);
                    RealThud(floor, 1.4f, 3, 0.2f, 12);
                    JyShake(floor, 0.1f);
                    KrBridleOff(by, dir);
                    RealSnort(by);
                    show.popped = Clock;
                    KrRageLook(by, show);
                    break;
                }
                case RagdollPawn.KrGained:
                    show.popped = Clock;
                    KrRageLook(by, show);   // (told late: it may not be running here yet)
                    if (by == Viewer) UltClip(UltClipId.Tick, 0.45f, 1.5f);
                    break;
                case RagdollPawn.KrBob:
                case RagdollPawn.KrKicked:
                {
                    // The back kick's own look (RealKick), a little shorter gathered.
                    show.busyUntil = Clock + (e.count == RagdollPawn.KrBob ? 0.3f : 0.6f);
                    var kick = e;
                    kick.kind = SkillFxKind.S3Kick;
                    kick.count = e.count == RagdollPawn.KrBob ? 0 : 1 + Mathf.RoundToInt(e.size);
                    kick.size = e.count == RagdollPawn.KrBob ? Mathf.Max(0.1f, e.size) : 0f;
                    RealKick(kick, lvl);
                    break;
                }
                case RagdollPawn.KrSoon:
                    SkSay("KnSnort", lvl, 0.8f);
                    KrSweat(by, 6);
                    break;
                case RagdollPawn.KrWobble:
                {
                    float give = Mathf.Max(0.3f, e.size);
                    show.busyUntil = Clock + give + 0.2f;
                    SkSay("KnUnflat", lvl, 0.7f);
                    KrSweat(by, 8);
                    KrPose(by, give + 0.1f, t =>
                    {
                        // Its legs give one after the other, the head goes round.
                        float k = Mathf.Clamp01(t / give), sway = Mathf.Sin(t * 13f) * (0.4f + 0.6f * k);
                        WantPose(by, Quaternion.AngleAxis(15f * sway, dir) * Quaternion.AngleAxis(8f * Mathf.Cos(t * 9f), Vector3.Cross(Vector3.up, dir)), false);
                        WantKick(by, KickKey(10f * k, 14f * k, 26f * k + 12f * Mathf.Sin(t * 11f), 14f * Mathf.Sin(t * 17f), -0.05f * k, 0f));
                        WantStretch(by, KrPress(0.12f * k));
                    });
                    break;
                }
                case RagdollPawn.KrDrop:
                {
                    // (The thud when the body lies there, not when its legs give.)
                    show.deed++;
                    SkSay("KnLand", 1.2f * lvl, 0.7f, 0.36f);
                    kit.Run(1f, (fx, d) =>
                    {
                        if (by == null) return false;
                        if (fx.age < 0.36f) return true;
                        Vector3 floor = RealGround(by.Hips.position + Vector3.up * 0.3f);
                        RealThud(floor, 1.2f, 3, 0.2f, 8);
                        JyShake(floor, 0.1f);
                        return false;
                    });
                    KrPantLook(by, show, Mathf.Max(0.5f, e.size));
                    break;
                }
                case RagdollPawn.KrWriggle:
                    SkSay("KnFlatPress", 0.7f * lvl, 0.8f);
                    RealPuff(RealGround(e.at + Vector3.up * 0.3f) + Vector3.up * 0.08f, ToneDust, 2, 0.4f, 0.2f, 0.35f, 0.1f, -dir * 1.2f);
                    break;
                case RagdollPawn.KrOver:
                    RealSnort(by);
                    break;
            }
        }

        static Vector3 KrPress(float k) => new Vector3(1f + 0.5f * k, 1f - k, 1f + 0.5f * k);

        /// <summary>Draws <paramref name="pose"/> each frame for so long; the next one of the same knight ends it.</summary>
        void KrPose(RagdollPawn by, float seconds, System.Action<float> pose)
        {
            var show = KrOf(by);
            int mine = ++show.deed;
            kit.Run(seconds, (fx, d) =>
            {
                if (by == null || show.deed != mine) return false;
                pose(fx.age);
                return true;
            });
        }

        // ---------------------------------------------------------------- the mark of the second press

        /// <summary>The horseshoe and its ring on the floor (RealFloorMark's look, this stomp's size), gliding after where the keys
        /// point; the enemies see it with the red line. On its own player's screen also the way it would swoop there.</summary>
        void KrMark(RagdollPawn by, KrShow show, Vector3 at, bool on, float radius, Vector3 land)
        {
            if (on && NoAim) return;
            if (on && !show.on)
            {
                show.born = Clock;
                show.shown = at;
                show.up = by.KrFloorUp(at, out _);
            }
            show.on = on;
            if (!on) return;
            show.at = at;
            show.land = land;
            show.radius = Mathf.Max(0.4f, radius);
            if (show.drawn) return;
            show.drawn = true;
            var shoe = RealShoe(by, "Leap floor mark");
            var holes = RealSolid(SkillMeshes.HorseshoeHoles(), new Color(0.07f, 0.06f, 0.055f), "Leap floor mark holes");
            shoe.onFloor = holes.onFloor = true;
            var inlay = RealInlayMaterial();
            var (ring, ringR) = RealQuad("Leap floor ring", inlay);
            var block = new MaterialPropertyBlock();
            var way = LightStrip(ToneLine(by));
            var pts = new List<Vector3>(17);
            float taken = 0f;
            var f = kit.Run(4f, (fx, dt) =>
            {
                if (by == null || !show.on) return false;
                // (On a client its own player's mark goes by the keys here, not by the host's word of a round trip ago.)
                if (by == Viewer && by.NetworkPuppet && show.way != Vector3.zero && by.KrMarkFor(show.land, show.way, by.KrKeys, out var own)) show.at = own;
                show.shown = Vector3.Lerp(show.shown, show.at, 1f - Mathf.Exp(-22f * Mathf.Max(0f, dt)));
                float pop = Kit.EaseOut(Mathf.Clamp01((Clock - show.born) / 0.12f)), beat = 1f + 0.05f * Mathf.Sin(fx.age * 14f), r = show.radius;
                Vector3 c = show.shown, step = Flat(c - show.land);
                Vector3 up = Vector3.Slerp(show.up, by.KrFloorUp(c, out float lift), 1f - Mathf.Exp(-22f * Mathf.Max(0f, dt)));   // (it lies as the floor does)
                show.up = up;
                c += Vector3.up * lift;
                Quaternion lie = Quaternion.FromToRotation(Vector3.up, up) * Quaternion.LookRotation(step.sqrMagnitude > 0.04f ? step.normalized : FlatDirOr(by.Facing), Vector3.up);
                Vector3 size = new Vector3(0.75f, 0.15f, 0.75f) * Mathf.Lerp(0.6f, 1f, pop);
                CmPlace(shoe, c + up * 0.04f, lie, size);
                CmPlace(holes, c + up * 0.04f, lie, size);
                bool red = kit.Threat(by);
                float outer = r * beat * Mathf.Lerp(0.7f, 1f, pop);
                taken = Taken(taken, FoeWithin(by, show.at, r, KnightRushFeel.HitHigh), dt);
                if (inlay != null) RealInlay(ring, ringR, block, by, c, Vector3.forward, outer, outer * (red ? 0.76f : 0.86f), 0.84f, red ? 1f : 0f, 0f, pop, up: up, taken: taken);
                if (by == Viewer)
                {
                    // The bend it would take, thin, from its hooves down to the shoe.
                    Vector3 a = by.FeetPoint + Vector3.up * 0.1f, b = a + Vector3.ClampMagnitude(FlatVelocity(by), 6f) * 0.14f + Vector3.up * 0.15f, to = c + Vector3.up * 0.08f, over = to + Vector3.up * 0.9f;
                    pts.Clear();
                    for (int i = 0; i <= 16; i++)
                    {
                        float u = i / 16f, v = 1f - u;
                        pts.Add(a * (v * v * v) + b * (3f * v * v * u) + over * (3f * v * u * u) + to * (u * u * u));
                    }
                    way.Build(pts, i => 0.028f * Mathf.Sin(Mathf.PI * (i + 0.6f) / 17.2f), kit.Eye);
                    way.opacity = 0.75f * pop;
                    way.Apply();
                }
                else way.Hide();
                return true;
            });
            f.props.Add(shoe);
            f.props.Add(holes);
            f.strips.Add(way);
            f.end = () =>
            {
                show.drawn = false;
                if (ring != null) Destroy(ring.gameObject);
            };
        }

        static Vector3 FlatVelocity(RagdollPawn p)
        {
            Vector3 v = p.Hips != null ? p.Hips.linearVelocity : Vector3.zero;
            v.y = 0f;
            return v;
        }

        /// <summary>Nobody under its hooves: they ring on the floor, it staggers on them with its front legs rowing.</summary>
        void KrMissLook(RagdollPawn by, Vector3 at, Vector3 dir, float seconds, float lvl)
        {
            SkSay("KnStomp", 0.7f * lvl, 0.9f);
            Vector3 floor = RealGround(at + Vector3.up * 0.4f), side = Vector3.Cross(Vector3.up, dir);
            RealThud(floor, 1f, 3, 0.18f, 10);
            RealSparks(floor + Vector3.up * 0.06f, Vector3.up, 6, 3f, ToneLight(by));
            JyShake(floor, 0.07f);
            KrPose(by, seconds + 0.1f, t =>
            {
                float k = 1f - Mathf.Clamp01(t / seconds);
                WantPose(by, Quaternion.AngleAxis(26f * k * Mathf.Sin(t * 19f), dir) * Quaternion.AngleAxis(16f * k * Mathf.Cos(t * 14f), side), false);
                WantKick(by, KickKey(6f * k * Mathf.Sin(t * 15f), 0f, -10f * k, 60f * k + 34f * k * Mathf.Sin(t * 30f), 0f, 0f));
            });
        }

        // ---------------------------------------------------------------- the rage

        /// <summary>The straps of a bridle and its two rings, flung off its head.</summary>
        void KrBridleOff(RagdollPawn by, Vector3 dir)
        {
            Vector3 head = DrawnHead(by), side = Vector3.Cross(Vector3.up, dir);
            var leather = new Color(0.33f, 0.18f, 0.09f);
            for (int i = 0; i < 6; i++)
            {
                bool ring = i >= 4;
                var piece = ring ? RealMetal(kit.meshTorus, new Color(0.62f, 0.6f, 0.56f), "Bridle ring")
                                 : RealSolid(kit.RoundBox(new Vector3(0.055f, 0.014f, 0.3f + 0.09f * (i % 2)), 0.006f), leather, "Bridle strap");
                float turn = i * 60f + Random.Range(-18f, 18f);
                Vector3 v = Quaternion.AngleAxis(turn, Vector3.up) * dir * Random.Range(2.2f, 3.6f) + Vector3.up * Random.Range(3f, 4.6f);
                KrFling(piece, head + side * Random.Range(-0.12f, 0.12f) + Vector3.up * Random.Range(-0.05f, 0.12f), v, ring ? 0.11f : 1f, 1.7f);
            }
            RealBurst(head, Vector3.up, 9, 0.6f, 0.04f, ToneDust.light, 88f);
        }

        /// <summary>A thing thrown: it turns, falls, bounces once or twice and lies a moment, then sinks away.</summary>
        void KrFling(Kit.Prop thing, Vector3 at, Vector3 v, float size, float life)
        {
            Quaternion turn = Random.rotation;
            Vector3 axis = Random.onUnitSphere;
            float spin = Random.Range(500f, 900f);
            float floor = RealGround(at).y + 0.03f;
            var f = kit.Run(life, (fx, d) =>
            {
                v += Physics.gravity * d;
                at += v * d;
                if (at.y < floor && v.y < 0f)
                {
                    at.y = floor;
                    v = new Vector3(v.x * 0.45f, -v.y * 0.35f, v.z * 0.45f);
                    spin *= 0.3f;
                    if (v.y < 0.6f) v.y = 0f;
                }
                turn = Quaternion.AngleAxis(spin * d, axis) * turn;
                float gone = Mathf.Clamp01((fx.age - life + 0.25f) / 0.25f);
                CmPlace(thing, at, turn, Vector3.one * (size * Mathf.Max(0.01f, 1f - gone)));
                return true;
            });
            f.props.Add(thing);
        }

        /// <summary>While the reins are off: the gallop (standing, it paws and tosses its head), steam, dust and prints at each
        /// stride, and over its head the ring of its time left: jumping when it wins some, red and beating at the last.</summary>
        void KrRageLook(RagdollPawn by, KrShow show)
        {
            if (show.raging) return;
            show.raging = true;
            var ring = LightStrip(ToneLine(by));
            var low = LightStrip(ToneWarn);
            var pts = new List<Vector3>(34);
            float phase = 0f, snort = 0.7f, drop = 0f, still = 0f, over = 0f;
            int strides = 0;
            var f = kit.Run(120f, (fx, d) =>
            {
                // (Its end told late or never: the seconds themselves run out - a leap under way may outlast them a little.)
                over = by != null && by.RageLeft <= 0f ? over + d : 0f;
                if (by == null || !by.RageSeen || over > 2.5f) return false;
                float left = by.RageLeft, v = by.HorizontalSpeed;
                bool last = left <= KnightRushFeel.LastSeconds;
                bool free = by.State == PawnState.Active && by.PlanPhaseNow == PlanPhase.None && Clock > show.busyUntil && !by.BeingHeld && !by.Climbing;
                if (free && by.Grounded && v > 0.7f)
                {
                    still = 0f;
                    phase += v * d * 4.4f;
                    float a = Mathf.Clamp01(v / 3.2f), s = Mathf.Sin(phase);
                    WantKick(by, KickKey((3f + 12f * s) * a, 3f * a * s, (-6f - 8f * s) * a, (46f - 44f * s) * a, 0.07f * a * Mathf.Max(0f, -s), -30f * s * a, 0.08f * a * Mathf.Max(0f, Mathf.Sin(phase + 0.6f))));
                    if (phase >= (strides + 1) * Mathf.PI * 2f)
                    {
                        strides = Mathf.FloorToInt(phase / (Mathf.PI * 2f));
                        Vector3 go = FlatDir(by.Facing), floor = RealGround(by.FeetPoint + Vector3.up * 0.3f);
                        SkSay("KnScrape", 0.32f * S3Heard(floor), 1.35f);
                        RealPuff(floor + Vector3.up * 0.06f, ToneDust, 2, 0.45f, 0.26f, 0.42f, 0.25f, -go * 1.9f, 0.75f, 0.4f);
                        RealChips(floor + Vector3.up * 0.04f, -go + Vector3.up * 0.8f, FloorColor(floor), 3, 3f);
                        Hoofprints(floor, go, -0.1f, 0.8f);
                    }
                }
                else if (free && by.Grounded)
                {
                    // It cannot stand still: it treads and tosses its head.
                    still += d;
                    float tread = Mathf.Sin(still * 15f);
                    WantKick(by, KickKey(3f * tread, 0f, 12f * Mathf.Sin(still * 7f), 14f + 16f * Mathf.Sin(still * 15f + 0.8f), 0f, 0f, 0.03f * Mathf.Abs(tread)));
                }
                else if (free && !by.Grounded) WantKick(by, KickKey(2f, 4f, -6f, 58f, 0.1f, 40f));
                if (fx.age >= snort)
                {
                    snort = fx.age + (last ? 0.45f : 0.95f);
                    RealSnort(by);
                    if (last) SkSay("KnSnort", 0.5f * S3Heard(by.FeetPoint), 0.85f);
                }
                if (last && fx.age >= drop)
                {
                    drop = fx.age + 0.16f;
                    KrSweat(by, 1);
                }
                KrRing(last ? low : ring, pts, DrawnHead(by) + Vector3.up * 0.55f, by.RageShare, Clock - show.popped, last ? 0.55f + 0.45f * Mathf.Sin(fx.age * 16f) : 1f);
                (last ? ring : low).Hide();
                return true;
            });
            f.strips.Add(ring);
            f.strips.Add(low);
            f.end = () => show.raging = false;
        }

        /// <summary>The time left as a ring over a head, from the top round (the strong rook's timer): <paramref name="since"/>
        /// seconds ago it jumped.</summary>
        void KrRing(Kit.Strip strip, List<Vector3> pts, Vector3 c, float share, float since, float light)
        {
            var cam = ViewCamera;
            Vector3 right = cam != null ? cam.transform.right : Vector3.right, up = cam != null ? cam.transform.up : Vector3.up;
            float jump = since < 0.3f ? Mathf.Sin(since / 0.3f * Mathf.PI) : 0f, r = 0.24f * (1f + 0.4f * jump);
            pts.Clear();
            int n = Mathf.Max(2, Mathf.RoundToInt(32 * share));
            for (int i = 0; i <= n; i++)
            {
                float a = Mathf.PI * 0.5f - i * Mathf.PI * 2f * share / n;
                pts.Add(c + (right * Mathf.Cos(a) + up * Mathf.Sin(a)) * r);
            }
            strip.Build(pts, i => 0.034f * (1f + 0.6f * jump), kit.Eye);
            strip.opacity = Mathf.Clamp01(light);
            strip.Apply();
        }

        void KrSweat(RagdollPawn by, int n)
        {
            Vector3 head = DrawnHead(by);
            for (int i = 0; i < n; i++)
            {
                Vector3 off = Random.insideUnitSphere;
                off.y = Mathf.Abs(off.y);
                RealDrops(head + off * 0.16f, off + Vector3.up * 0.5f, 1, 1.5f, 0.034f, RealSweat);
            }
        }

        // ---------------------------------------------------------------- spent

        /// <summary>Flat out: the whole body heaves with each breath, steam pants out of its mouth, sweat runs; the ring over it, the
        /// hindrance "지침"'s blue, fills up until it can stand.</summary>
        void KrPantLook(RagdollPawn by, KrShow show, float seconds)
        {
            if (show.panting) return;
            show.panting = true;
            var ring = LightStrip(CcColor(Cc4.Tired));
            var pts = new List<Vector3>(34);
            float breath = 0.35f, over = 0f;
            var f = kit.Run(seconds + 1.5f, (fx, d) =>
            {
                over = by != null && by.SpentDown ? 0f : over + d;
                if (by == null || over > 0.1f) return false;
                const float each = 0.62f;
                float t = Mathf.Repeat(fx.age - 0.35f, each) / each, heave = Mathf.Sin(t * Mathf.PI * 2f);
                // In: it swells; out: it sinks, and the steam goes.
                WantStretch(by, new Vector3(1f + 0.055f * heave, 1f + 0.13f * heave, 1f + 0.055f * heave));
                if (fx.age >= breath)
                {
                    breath += each;
                    Vector3 head = DrawnHead(by), mouth = Flat(HeadUp(by));
                    mouth = mouth.sqrMagnitude > 0.02f ? mouth.normalized : FlatDir(by.Facing);
                    RealPuff(head + mouth * 0.22f + Vector3.up * 0.04f, CmSteam, 3, 0.5f, 0.24f, 0.5f, 0.14f, mouth * 2f, 0.92f, 0.46f);
                    SkSay("KnSnort", 0.85f * S3Heard(by.FeetPoint), 0.68f);
                    KrSweat(by, 2);
                }
                KrRing(ring, pts, by.Hips.position + Vector3.up * 0.75f, Mathf.Clamp01(1f - by.SpentLeft / seconds), 9f, 0.9f);
                return true;
            });
            f.strips.Add(ring);
            f.end = () => show.panting = false;
        }
    }
}
