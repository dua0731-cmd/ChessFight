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
    ///   the jump    straight up like a spring, then it hangs there paddling; the horseshoe and its ring on the floor where the
    ///               second press would stomp, and on its own player's screen the way there; the hind legs driven down, the
    ///               shock running out over the floor, a somersault off the flat one - or its hooves shoot away from under it.
    ///   the rage    up on its hind legs, the bridle bursts off its head, then a gallop with steam and flying dust, in the
    ///               user's own asks a blue aurora round it and one along its player's screen (PawnRushSkillFx.KnightAurora.cs),
    ///               its time left a ring over its head (as the strong rook's), red at the last; then its legs give, it drops,
    ///               and lies there heaving with a tired face, "헥헥" coming out of its mouth, until the blue ring is full.
    /// Drawn only: nothing here is sent or moves a body. Not seen in Unity by the user yet.
    /// </summary>
    public partial class PawnRushSkillFx
    {
        sealed class KrShow
        {
            public int deed;                    // a new pose ends the one before it
            public bool raging, panting, lit;   // (lit: its aurora is up)
            public Mesh faceWas, faceOn;        // the tired face it wears, and the one under it
            public float popped = -9f;          // when its ring last jumped (time won)
            public float busyUntil;             // a pose of its own runs: no gallop
            public float gait;                  // strides run with the reins off: its legs and its hoofbeats go by it
            // The mark.
            public bool on, drawn;
            public Vector3 at, shown, up = Vector3.up;
            public float born, radius = 1.1f, top, floor;   // (the jump's top and the floor under it: its own screen reckons the mark by them)
        }

        readonly Dictionary<RagdollPawn, KrShow> krShows = new Dictionary<RagdollPawn, KrShow>();

        KrShow KrOf(RagdollPawn by)
        {
            if (!krShows.TryGetValue(by, out var show)) krShows[by] = show = new KrShow();
            return show;
        }

        // Springing up, front legs thrown over its head; up there, looking down, all four in the air; reaching down for the floor.
        static readonly KickPose KrSpring = KickKey(-12f, -10f, -20f, 128f, 0.26f, 6f), KrOverTop = KickKey(14f, 12f, 26f, 74f, 0.08f, 40f),
            KrReachDown = KickKey(4f, 6f, 16f, 30f, 0.06f, 2f);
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
            if (e.count >= RagdollPawn.KhOff)
            {
                KnightRideFx(e, show, lvl, dir);
                return;
            }
            switch (e.count)
            {
                case RagdollPawn.KrCrouch:
                {
                    float press = Mathf.Max(0.04f, e.size);
                    SkSay("KnReady", 0.7f * lvl, 1.1f);
                    KrPose(by, press + 0.1f, t => WantStretch(by, KrPress(0.34f * Mathf.Sin(Mathf.Clamp01(t / press) * Mathf.PI * 0.5f))));
                    break;
                }
                case RagdollPawn.KrLeapOff:
                {
                    float air = Mathf.Max(0.3f, e.size), rise = Mathf.Clamp(e.normal.z, 0.08f, 1f);
                    bool raging = by.RageSeen;
                    show.top = e.normal.x;
                    show.floor = e.normal.y;
                    SkSay("KnJump", lvl, raging ? 1.16f : 1f);
                    Vector3 floor = RealGround(e.at + Vector3.up * 0.3f);
                    if (e.at.y - floor.y < 0.2f)
                    {
                        RealDustRing(floor, 5, 0.9f, 0.2f);
                        RealPuff(floor + Vector3.up * 0.1f, ToneDust, 3, 0.6f, 0.26f, 0.42f, 0.5f);
                        RealThud(floor, 0.9f, 1, 0.2f, 8);
                    }
                    KrPose(by, air + 0.12f, t =>
                    {
                        // Up like a spring let go; up there it paddles with all fours, looking down; then it reaches for the floor.
                        float up = Mathf.Clamp01(t / rise), down = Mathf.Clamp01((t - air + 0.3f) / 0.3f), paddle = (t - rise) * 19f;
                        var top = KrOverTop;
                        top.arms += 34f * Mathf.Sin(paddle);
                        top.swing += 26f * Mathf.Sin(paddle + 1.9f);
                        top.pitch += 5f * Mathf.Sin(paddle * 0.5f);
                        top.head += 6f * Mathf.Sin(paddle * 0.5f + 1f);
                        WantKick(by, up < 1f ? KickPose.Lerp(KickPose.Lerp(KickRest, KrSpring, Mathf.Clamp01(up / 0.3f)), top, Mathf.SmoothStep(0f, 1f, (up - 0.55f) / 0.45f))
                            : KickPose.Lerp(top, KrReachDown, Mathf.SmoothStep(0f, 1f, down)));
                        float stretch = 0.24f * (1f - up) - 0.1f * Mathf.Sin(Mathf.Clamp01((up - 0.6f) / 0.4f) * Mathf.PI);
                        WantStretch(by, new Vector3(1f - 0.45f * stretch, 1f + stretch, 1f - 0.45f * stretch));
                    });
                    KrStreak(by, rise + 0.1f, 0.3f, 0.2f, 0.7f);
                    break;
                }
                case RagdollPawn.KrMarkOn:
                    show.top = e.normal.x;
                    show.floor = e.normal.y;
                    KrMark(by, show, e.at, true, e.size);
                    break;
                case RagdollPawn.KrMarkOff:
                    KrMark(by, show, e.at, false, e.size);
                    break;
                case RagdollPawn.KrDive:
                {
                    KrMark(by, show, e.at, false, 0f);
                    float dive = Mathf.Max(0.1f, e.size);
                    SkSay("KnDive", lvl);
                    KrPose(by, dive + 0.08f, t =>
                    {
                        // Gathered to a ball, then both hind legs like a hammer, the whole body drawn long behind them.
                        float u = Mathf.Clamp01(t / dive), k = Kit.EaseOut(Mathf.Clamp01((u - 0.35f) / 0.4f));
                        WantKick(by, u < 0.35f ? KickPose.Lerp(KrOverTop, KrGather, Mathf.SmoothStep(0f, 1f, u / 0.35f)) : KickPose.Lerp(KrGather, KrStampDown, k));
                        WantStretch(by, new Vector3(1f - 0.12f * k, 1f + 0.26f * k, 1f - 0.12f * k));
                    });
                    KrStreak(by, dive + 0.1f, 0.4f, 0.24f, 0.95f);
                    break;
                }
                case RagdollPawn.KrHit:
                {
                    var who = e.target;
                    SkSay("KnStomp", lvl);
                    Vector3 floor = RealGround((who != null ? who.FeetPoint : e.at) + Vector3.up * 0.4f);
                    if (who != null) realStruck.Remove(who);
                    // (hardly any dust here: the flat one under it is what is to be seen, the shock carries the dust out)
                    RealChips(e.at, Vector3.up * 1.2f, BodyColor(who), 12, 4.5f);
                    RealThud(floor, 1.2f, 1, 0.1f, 12);
                    HitStop(0.09f);
                    JyShake(floor, 0.24f);
                    KrPose(by, 0.2f, t => WantKick(by, KickPose.Lerp(KrStampDown, KrGather, Mathf.Clamp01(t / 0.12f))));
                    break;
                }
                case RagdollPawn.KrShock:
                    KrShockLook(by, RealGround(e.at + Vector3.up * 0.3f), Mathf.Max(0.5f, e.size), e.normal.y > 1f ? e.normal.y : KnightRushFeel.ShockSpeed);
                    break;
                case RagdollPawn.KrStiff:
                    KrStiffLook(e.target, Mathf.Max(0.2f, e.size), dir, lvl);
                    break;
                case RagdollPawn.KrMiss:
                    KrMissLook(by, e.at, dir, Mathf.Max(0.2f, e.size), lvl);
                    break;
                case RagdollPawn.KrLand:
                {
                    KrMark(by, show, e.at, false, 0f);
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
                    // Off the flat one and once round, tucked: forward where it goes on, backward where it springs back.
                    float round = Vector3.Dot(dir, by.Facing) < 0f ? -360f : 360f;
                    SkSay("KnJump", lvl, 1.12f);
                    Vector3 floor = RealGround(e.at + Vector3.up * 0.3f);
                    RealPuff(floor + Vector3.up * 0.3f, ToneDust, 3, 0.6f, 0.28f, 0.4f, 0.4f);
                    const float air = 0.52f;
                    KrPose(by, air + 0.16f, t =>
                    {
                        float u = Mathf.Clamp01(t / air), tuck = Mathf.Sin(Mathf.PI * u);
                        if (u < 1f) WantKick(by, KickKey(round * Mathf.Lerp(u, Mathf.SmoothStep(0f, 1f, u), 0.6f), 16f * tuck, 18f * tuck, 70f * tuck, -0.05f * tuck, 0f));
                    });
                    break;
                }
                case RagdollPawn.KrBonk:
                {
                    // Into the wall: pressed flat against it, plaster and dust, then down it slides.
                    KrMark(by, show, by.FeetPoint, false, 0f);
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
                    KrNeigh(lvl);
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
                    KrScreenAurora(by, show);
                    if (by == Viewer)
                    {
                        SwordAuroraSounds();
                        UltAudioBuild();
                        UltPlay(auroraBloom, 0.5f, 0f, 1.25f);
                    }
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
                    KrFace(by, show, true);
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
                    float fell = -1f;
                    kit.Run(1.2f, (fx, d) =>
                    {
                        if (by == null) return false;
                        // (when it lies there: over far enough, or it fell in some other way)
                        if (fell < 0f)
                        {
                            if (by.HipsTilt < 72f && fx.age < 0.6f) return true;
                            fell = fx.age;
                            Vector3 floor = RealGround(by.Hips.position + Vector3.up * 0.3f);
                            SkSay("KnStomp", S3Heard(floor), 0.62f);
                            SkSay("KnLand", S3Heard(floor), 0.6f, 0.03f);
                            RealDustRing(floor, 6, 1.1f, 0.16f);
                            RealThud(floor, 1.3f, 1, 0.14f, 10);
                            JyShake(floor, 0.2f);
                        }
                        return fx.age < fell + 0.1f;
                    });
                    KrPantLook(by, show, Mathf.Max(0.5f, e.size));
                    break;
                }
                case RagdollPawn.KrWriggle:
                    SkSay("KnFlatPress", 0.7f * lvl, 0.8f);
                    RealPuff(RealGround(e.at + Vector3.up * 0.3f) + Vector3.up * 0.08f, ToneDust, 2, 0.4f, 0.2f, 0.35f, 0.1f, -dir * 1.2f);
                    break;
                case RagdollPawn.KrOver:
                    KrFace(by, show, false);
                    RealSnort(by);
                    break;
            }
        }

        /// <summary>A soft streak behind it, its side's colour - the aurora's with the reins off.</summary>
        void KrStreak(RagdollPawn by, float seconds, float width, float tail, float opacity)
        {
            var p = S3Colors(by);
            if (by.RageSeen) RealStreak(by, KrAuroraMid, new Color(0.8f, 0.94f, 1f), seconds, width, tail * 1.4f, opacity * 0.7f);
            else RealStreak(by, p.main, TeamCore(by, p.light), seconds, width * 0.6f, tail * 0.7f, opacity * 0.6f);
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

        /// <summary>The horseshoe and its ring on the floor, gliding after where the camera looks; the enemies see it red. On its
        /// own player's screen also the way it would come down there.</summary>
        void KrMark(RagdollPawn by, KrShow show, Vector3 at, bool on, float radius)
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
            show.radius = Mathf.Max(0.4f, radius);
            if (show.drawn) return;
            show.drawn = true;
            var shoe = RealShoe(by, "Leap floor mark");
            var holes = RealSolid(SkillMeshes.HorseshoeHoles(), new Color(0.07f, 0.06f, 0.055f), "Leap floor mark holes");
            shoe.onFloor = holes.onFloor = true;
            var ring = LightStrip(ToneLine(by));
            var warn = LightStrip(ToneWarn);
            var way = LightStrip(ToneLine(by));
            var pts = new List<Vector3>(50);
            float caught = 0f;
            var f = kit.Run(5f, (fx, dt) =>
            {
                if (by == null || !show.on) return false;
                // (On a client its own player's mark goes by the camera here, not by the host's word of a round trip ago.)
                if (by == Viewer && by.NetworkPuppet && show.top > show.floor && by.KrMarkFor(by.Hips.position, show.top, show.floor, ViewAim(ViewCamera), by.RageSeen, out var own)) show.at = own;
                float d = Mathf.Max(0f, dt);
                show.shown = Vector3.Lerp(show.shown, show.at, 1f - Mathf.Exp(-26f * d));
                bool foe = FoeWithin(by, show.at, show.radius, KnightRushFeel.HitHigh);
                caught = Mathf.MoveTowards(caught, foe ? 1f : 0f, d * 9f);
                float pop = Kit.EaseOut(Mathf.Clamp01((Clock - show.born) / 0.12f)), beat = 1f + 0.05f * Mathf.Sin(fx.age * 14f) - 0.1f * caught, r = show.radius * beat * Mathf.Lerp(0.6f, 1f, pop);
                Vector3 c = show.shown, from = Flat(c - by.FeetPoint);
                Vector3 up = Vector3.Slerp(show.up, by.KrFloorUp(c, out float lift), 1f - Mathf.Exp(-22f * d));   // (it lies as the floor does)
                show.up = up;
                c += Vector3.up * lift;
                Quaternion tilt = Quaternion.FromToRotation(Vector3.up, up);
                Quaternion lie = tilt * Quaternion.LookRotation(from.sqrMagnitude > 0.04f ? from.normalized : FlatDirOr(by.Facing), Vector3.up);
                Vector3 size = new Vector3(0.75f, 0.15f, 0.75f) * Mathf.Lerp(0.6f, 1f + 0.12f * caught, pop);
                CmPlace(shoe, c + up * 0.04f, lie, size);
                CmPlace(holes, c + up * 0.04f, lie, size);
                // The ring: as wide as the stomp catches; closed in and thicker when somebody is in it.
                pts.Clear();
                for (int i = 0; i <= 48; i++)
                {
                    float a = i * Mathf.PI * 2f / 48f;
                    pts.Add(c + up * 0.05f + tilt * new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r));
                }
                bool red = kit.Threat(by);
                var line = red ? warn : ring;
                line.Build(pts, i => 0.055f + 0.05f * caught, kit.Eye, true);
                line.opacity = pop * (0.72f + 0.28f * caught);
                line.Apply();
                (red ? ring : warn).Hide();
                if (by != Viewer)
                {
                    way.Hide();
                    return true;
                }
                // The bend it would take, thin, from its hooves down to the shoe.
                Vector3 feet = by.FeetPoint + Vector3.up * 0.1f, to = c + Vector3.up * 0.08f, b = feet + from * 0.4f + Vector3.up * 0.15f, over = to + Vector3.up * 1.1f;
                pts.Clear();
                for (int i = 0; i <= 16; i++)
                {
                    float u = i / 16f, v = 1f - u;
                    pts.Add(feet * (v * v * v) + b * (3f * v * v * u) + over * (3f * v * u * u) + to * (u * u * u));
                }
                way.Build(pts, i => 0.03f * Mathf.Sin(Mathf.PI * (i + 0.6f) / 17.2f), kit.Eye);
                way.opacity = 0.75f * pop;
                way.Apply();
                return true;
            });
            f.props.Add(shoe);
            f.props.Add(holes);
            f.strips.Add(ring);
            f.strips.Add(warn);
            f.strips.Add(way);
            f.end = () => show.drawn = false;
        }

        /// <summary>The shock off a stomped head: a wall of dust and a pale line running out over the floor, grit jumping up as it
        /// passes.</summary>
        void KrShockLook(RagdollPawn by, Vector3 c, float reach, float speed)
        {
            bool raging = by.RageSeen;
            Color tone = raging ? KrAuroraMid : new Color(0.93f, 0.95f, 1f);
            var front = LightStrip(tone);
            var wake = LightStrip(new Color(tone.r, tone.g, tone.b, 0.5f));
            var pts = new List<Vector3>(62);
            float run = reach / Mathf.Max(1f, speed), life = run + 0.22f, puffed = 0f;
            var f = kit.Run(life, (fx, d) =>
            {
                float t = Mathf.Clamp01(fx.age / run), r = Mathf.Max(0.15f, reach * (1f - (1f - t) * (1f - t) * 0.35f - 0.65f * (1f - t)));
                float fade = 1f - Mathf.Clamp01((fx.age - run * 0.75f) / (life - run * 0.75f));
                for (int k = 0; k < 2; k++)
                {
                    float at = k == 0 ? r : r * 0.82f, high = k == 0 ? 0.07f : 0.05f;
                    pts.Clear();
                    for (int i = 0; i <= 60; i++)
                    {
                        float a = i * Mathf.PI * 2f / 60f;
                        pts.Add(c + new Vector3(Mathf.Cos(a) * at, high, Mathf.Sin(a) * at));
                    }
                    var line = k == 0 ? front : wake;
                    float wide = k == 0 ? 0.16f : 0.42f;
                    line.Build(pts, i => wide, kit.Eye, true);
                    line.opacity = fade * (k == 0 ? 0.95f : 0.3f);
                    line.Apply();
                }
                puffed += d;
                if (puffed > 0.03f && t < 1f)
                {
                    puffed = 0f;
                    for (int i = 0; i < 7; i++)
                    {
                        Vector3 way = Quaternion.AngleAxis(Random.Range(0f, 360f), Vector3.up) * Vector3.forward, there = c + way * r;
                        RealPuff(there + Vector3.up * 0.06f, ToneDust, 1, 0.1f, 0.2f, 0.34f, 0.3f, way * 1.8f, 0.72f, 0.4f);
                        if (i < 3) RealChips(there + Vector3.up * 0.05f, Vector3.up * 1.6f + way * 0.4f, FloorColor(there), 1, 2.6f, 0.8f);
                    }
                }
                return true;
            });
            f.strips.Add(front);
            f.strips.Add(wake);
        }

        /// <summary>The shock reached it: bolt upright, every hair on end, shivering like a struck tuning fork.</summary>
        void KrStiffLook(RagdollPawn who, float seconds, Vector3 way, float lvl)
        {
            if (who == null) return;
            SkSay("KnShackle", 0.55f * lvl, 1.35f);
            Vector3 floor = RealGround(who.FeetPoint + Vector3.up * 0.3f), side = Vector3.Cross(Vector3.up, way);
            RealPuff(floor + Vector3.up * 0.08f, ToneDust, 3, 0.4f, 0.24f, 0.4f, 0.35f, way * 0.8f);
            KrPose(who, seconds + 0.06f, t =>
            {
                float u = Mathf.Clamp01(t / seconds), k = 1f - u * u, shiver = Mathf.Sin(t * 105f) * k;
                float up = Kit.EaseOut(Mathf.Clamp01(t / 0.06f)) * Mathf.Clamp01((1f - u) / 0.2f);
                WantStretch(who, new Vector3(1f - 0.1f * up, 1f + 0.2f * up, 1f - 0.1f * up));
                WantPose(who, Quaternion.AngleAxis(6f * shiver, way) * Quaternion.AngleAxis(-7f * up, side), false);
                WantKick(who, KickKey(0f, -6f * up, -10f * up, 58f * up + 9f * shiver, 0.04f * up, 0f));
            });
            // The jolt still running round it: a ragged ring of light, another every few frames.
            var jolt = LightStrip(new Color(0.8f, 0.93f, 1f));
            var pts = new List<Vector3>(30);
            float next = 0f;
            var f = kit.Run(seconds, (fx, d) =>
            {
                if (who == null) return false;
                float left = 1f - fx.age / seconds;
                if (fx.age >= next)
                {
                    next = fx.age + 0.045f;
                    pts.Clear();
                    float turn = Random.Range(0f, 360f), lean = Random.Range(-0.22f, 0.22f), high = Random.Range(0.12f, 0.62f);
                    for (int i = 0; i <= 28; i++)
                    {
                        float a = (turn + i * 360f / 28f) * Mathf.Deg2Rad, r = i % 28 == 0 ? 0.4f : Random.Range(0.33f, 0.5f);
                        pts.Add(who.FeetPoint + new Vector3(Mathf.Cos(a) * r, high + lean * Mathf.Cos(a) + (i % 28 == 0 ? 0f : Random.Range(-0.07f, 0.07f)), Mathf.Sin(a) * r));
                    }
                }
                jolt.Build(pts, i => 0.028f, kit.Eye);
                jolt.opacity = Mathf.Clamp01(left * 2.4f);
                jolt.Apply();
                return true;
            });
            f.strips.Add(jolt);
        }

        /// <summary>Nobody under its hooves: they shoot away over the floor, it comes down on its back, all fours in the air.</summary>
        void KrMissLook(RagdollPawn by, Vector3 at, Vector3 dir, float seconds, float lvl)
        {
            Vector3 floor = RealGround(at + Vector3.up * 0.4f), side = Vector3.Cross(Vector3.up, dir);
            SkSay("KnScrape", lvl, 1.25f);
            RealSparks(floor + Vector3.up * 0.06f, dir + Vector3.up * 0.4f, 8, 4f, ToneLight(by));
            // Two skid marks as long as the hooves slide, dust thrown up before them.
            var skids = new[] { LightStrip(new Color(0.2f, 0.17f, 0.14f)), LightStrip(new Color(0.2f, 0.17f, 0.14f)) };
            var pts = new List<Vector3>(2);
            float slid = 0f, spray = 0f;
            bool down = false;
            var f = kit.Run(2.4f, (fx, d) =>
            {
                if (by == null) return false;
                if (!down) slid = Mathf.Clamp(Mathf.Max(slid, Vector3.Dot(by.FeetPoint - at, dir) + 0.25f), 0.15f, 1.7f);
                for (int k = 0; k < 2; k++)
                {
                    Vector3 a = floor + side * (k == 0 ? -0.13f : 0.13f) + Vector3.up * 0.035f;
                    pts.Clear();
                    for (int i = 0; i <= 8; i++) pts.Add(a + dir * (slid * i / 8f));
                    skids[k].Build(pts, i => 0.07f * Mathf.Sin(Mathf.PI * (i + 1.4f) / 10.5f), kit.Eye, true);
                    skids[k].opacity = 0.55f * Mathf.Clamp01((2.4f - fx.age) / 0.8f);
                    skids[k].Apply();
                }
                spray += d;
                if (!down && spray > 0.05f)
                {
                    spray = 0f;
                    RealPuff(floor + dir * slid + Vector3.up * 0.06f, ToneDust, 1, 0.2f, 0.2f, 0.36f, 0.3f, dir * 2f, 0.75f, 0.42f);
                }
                if (!down && fx.age > 0.16f && by.Hips.position.y - floor.y < 0.42f && fx.age > 0.24f)
                {
                    // Down on its back.
                    down = true;
                    Vector3 c = RealGround(by.Hips.position + Vector3.up * 0.3f);
                    SkSay("KnLand", 1.25f * lvl, 0.72f);
                    RealThud(c, 1.2f, 2, 0.16f, 12);
                    RealDustRing(c, 5, 1f, 0.16f);
                    JyShake(c, 0.12f);
                }
                return true;
            });
            f.strips.Add(skids[0]);
            f.strips.Add(skids[1]);
            KrPose(by, seconds + 0.2f, t =>
            {
                // Front legs rowing for something to hold, then feebler kicks at the air.
                float k = 1f - 0.75f * Mathf.Clamp01(t / seconds), row = Mathf.Sin(t * 24f);
                WantKick(by, KickKey(0f, -10f * k, -14f * k, 96f * k + 40f * k * row, 0.1f * k, 26f * k * Mathf.Sin(t * 21f + 1f)));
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
            KrAurora(by, show);
            if (show.raging) return;
            show.raging = true;
            var ring = LightStrip(ToneLine(by));
            var low = LightStrip(ToneWarn);
            var pts = new List<Vector3>(34);
            float phase = 0f, snort = 0.7f, drop = 0f, still = 0f, over = 0f;
            int strides = 0;
            show.gait = 0f;
            var f = kit.Run(120f, (fx, d) =>
            {
                // (Its end told late or never: the seconds themselves run out - a leap under way may outlast them a little.)
                over = by != null && by.RageLeft <= 0f ? over + d : 0f;
                if (by == null || !by.RageSeen || over > 2.5f) return false;
                float left = by.RageLeft, v = by.HorizontalSpeed;
                bool last = left <= KnightRushFeel.LastSeconds;
                bool free = by.State == PawnState.Active && by.PlanPhaseNow == PlanPhase.None && Clock > show.busyUntil && !by.BeingHeld && !by.Climbing;
                KrHoofbeats(by, show, d, v, last ? KnightRushFeel.LastSeconds - left : -1f);
                phase = show.gait * Mathf.PI * 2f;
                if (free && by.Grounded && v > 0.7f)
                {
                    still = 0f;
                    float a = Mathf.Clamp01(v / 3.2f), s = Mathf.Sin(phase);
                    WantKick(by, KickKey((3f + 12f * s) * a, 3f * a * s, (-6f - 8f * s) * a, (46f - 44f * s) * a, 0.07f * a * Mathf.Max(0f, -s), -30f * s * a, 0.08f * a * Mathf.Max(0f, Mathf.Sin(phase + 0.6f))));
                    if (phase >= (strides + 1) * Mathf.PI * 2f)   // (after a leap: one print, not one for each stride in the air)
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

        /// <summary>Flat out and heavy as a sack: the body sunk into itself, its neck on the floor, heaving slowly; with each breath
        /// steam and a "헥" out of its mouth (the user: "헥헥거리는 배경 없는 말풍선"), sweat runs; the ring over it, the hindrance
        /// "지침"'s blue, fills up until it can stand.</summary>
        void KrPantLook(RagdollPawn by, KrShow show, float seconds)
        {
            KrFace(by, show, true);
            if (show.panting) return;
            show.panting = true;
            var ring = LightStrip(CcColor(Cc4.Tired));
            var pts = new List<Vector3>(34);
            float breath = 0.5f, over = 0f;
            int n = 0;
            var f = kit.Run(seconds + 1.5f, (fx, d) =>
            {
                over = by != null && by.SpentDown ? 0f : over + d;
                if (by == null || over > 0.1f) return false;
                const float each = 0.92f;
                float t = Mathf.Repeat(fx.age - 0.5f, each) / each, sink = Mathf.SmoothStep(0f, 1f, fx.age / 0.7f);
                // Two short breaths and a long sinking one; the belly spreads on the floor, the head hangs and nods with it.
                float heave = t < 0.44f ? Mathf.Abs(Mathf.Sin(t / 0.44f * Mathf.PI * 2f)) : -0.5f * Mathf.Sin((t - 0.44f) / 0.56f * Mathf.PI);
                // Sunk into itself like a sack, whichever way it lies: flatter from above, wider along the floor.
                Vector3 high = Quaternion.Inverse(by.Hips.rotation) * Vector3.up;
                high = Vector3.Scale(high, high);
                float wide = sink * (0.13f + 0.03f * heave), low = wide + sink * (0.21f - 0.13f * heave);
                WantStretch(by, new Vector3(1f + wide - low * high.x, 1f + wide - low * high.y, 1f + wide - low * high.z));
                WantKick(by, KickKey(0f, 6f * sink, (16f - 11f * heave) * sink, -14f * sink, -0.05f * sink, 0f));
                if (fx.age >= breath)
                {
                    // ("헥" "헥", then the long breath)
                    breath += n % 2 == 0 ? 0.24f : each - 0.24f;
                    // (out of its mouth: the way its nose points)
                    Vector3 head = DrawnHead(by), mouth = Flat(by.bodies[(int)BodyId.Head].rotation * Vector3.forward);
                    mouth = mouth.sqrMagnitude > 0.02f ? mouth.normalized : FlatDir(by.Facing);
                    RealPuff(head + mouth * 0.24f + Vector3.up * 0.02f, CmSteam, 1, 0.2f, 0.13f, 0.4f, 0.08f, mouth * 1.6f, 0.9f, 0.3f);
                    SkSay("KnSnort", 0.8f * S3Heard(by.FeetPoint), n % 2 == 0 ? 0.74f : 0.64f);
                    KrBreathWord(by, head, Flat(head - by.Hips.position), n, 1.15f);
                    if (n % 2 == 0) KrSweat(by, 2);
                    n++;
                }
                KrRing(ring, pts, by.Hips.position + Vector3.up * 0.95f, Mathf.Clamp01(1f - by.SpentLeft / seconds), 9f, 0.9f);
                return true;
            });
            f.strips.Add(ring);
            f.end = () =>
            {
                show.panting = false;
                KrFace(by, show, false);
            };
        }
    }
}
