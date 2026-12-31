using System.Collections.Generic;
using ChessFight.Gameplay;
using UnityEngine;
using Kit = ChessFight.RagdollLab.SkillInkKit;
using Random = UnityEngine.Random;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// R1253: the knight's vault (220) and its dance (221) as every PC draws them, from their own moments (SkillFxKind.KnightRush,
    /// RagdollPawn.KnightRush.cs; the motions of the vault itself, of the hops and the wall kick: PawnRushSkillFx.KnightDance.cs). Of
    /// R1227's stuff: dust, steam, bare metal, chips; no words, no light round the body - what is to laugh at is the horse itself,
    /// bent bone by bone over the pose its body has (PawnRushSkillFx.KickPose.cs).
    ///   the vault   the horseshoe and its ring under whoever the second press would stomp; the hind legs driven down, a small shock
    ///               running out over the floor, a somersault off the flat one.
    ///   the dance   up on its hind legs, a stamp with all four thrown wide, then a gallop whose body throws itself into every start,
    ///               stop and turn; a little dust, a faint blue light at its hooves (dy, 2026-12-31: "이펙트도 지나치게 과하고": the
    ///               aurora round it and along the screen are gone); its time left a ring over its head (as the strong rook's), red at
    ///               the last; then its legs give, it drops, and lies there heaving with a tired face, "헥헥" coming out of its mouth,
    ///               until the blue ring is full.
    /// Drawn only: nothing here is sent or moves a body. Not seen in Unity by the user yet.
    /// </summary>
    public partial class PawnRushSkillFx
    {
        sealed class KrShow
        {
            public int deed;                    // a new pose ends the one before it
            public bool raging, panting;
            public Mesh faceWas, faceOn;        // the tired face it wears, and the one under it
            public float popped = -9f;          // when its ring last jumped (time won)
            public float busyUntil;             // a pose of its own runs: no gallop
            public float gait;                  // strides run in the dance: its legs and its hoofbeats go by it
            // The mark.
            public bool on, drawn;
            public RagdollPawn under;                       // whom it lies under
            public Vector3 shown, up = Vector3.up;
            public float born, radius = 1f;
        }

        readonly Dictionary<RagdollPawn, KrShow> krShows = new Dictionary<RagdollPawn, KrShow>();

        KrShow KrOf(RagdollPawn by)
        {
            if (!krShows.TryGetValue(by, out var show)) krShows[by] = show = new KrShow();
            return show;
        }

        // Up there, looking down, all four in the air; reaching down for the floor.
        static readonly KickPose KrOverTop = KickKey(14f, 12f, 26f, 74f, 0.08f, 40f), KrReachDown = KickKey(4f, 6f, 16f, 30f, 0.06f, 2f);
        // Gathered over the one below; both hind legs driven down.
        static readonly KickPose KrGather = KickKey(-14f, 14f, 18f, 100f, -0.05f, -34f), KrStampDown = KickKey(-8f, -8f, -10f, 118f, 0.32f, -4f);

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
                case RagdollPawn.KvRun:
                case RagdollPawn.KvPlant:
                case RagdollPawn.KdVault:
                case RagdollPawn.KdOnto:
                case RagdollPawn.KdTrod:
                case RagdollPawn.KdOff:
                case RagdollPawn.KdWallOn:
                case RagdollPawn.KdWallOff:
                case RagdollPawn.KdMiss:
                case RagdollPawn.KdDodged:
                    KnightDanceFx(e, lvl);
                    break;
                case RagdollPawn.KrLeapOff:
                {
                    float rise = Mathf.Clamp(e.normal.z, 0.08f, 1f);
                    SkSay("KnJump", lvl);
                    SkSay("KnUnflat", 0.6f * lvl, 1.1f);
                    KvRiseLook(by, dir, rise, Mathf.Max(0.3f, e.size));
                    KrStreak(by, rise, 0.24f, 0.18f, 0.5f);
                    break;
                }
                case RagdollPawn.KrMarkOn:
                    KrMark(by, show, e.target, e.size);
                    break;
                case RagdollPawn.KrMarkOff:
                    KrMark(by, show, null, 0f);
                    break;
                case RagdollPawn.KrDive:
                {
                    KrMark(by, show, null, 0f);
                    float dive = Mathf.Max(0.1f, e.size);
                    SkSay("KnDive", lvl);
                    KrPose(by, dive + 0.08f, t =>
                    {
                        // Gathered to a ball, then both hind legs like a hammer, the whole body drawn long behind them.
                        float u = Mathf.Clamp01(t / dive), k = Kit.EaseOut(Mathf.Clamp01((u - 0.35f) / 0.4f));
                        WantKick(by, u < 0.35f ? KickPose.Lerp(KrOverTop, KrGather, Mathf.SmoothStep(0f, 1f, u / 0.35f)) : KickPose.Lerp(KrGather, KrStampDown, k));
                        WantStretch(by, new Vector3(1f - 0.12f * k, 1f + 0.26f * k, 1f - 0.12f * k));
                    });
                    KrStreak(by, dive + 0.06f, 0.26f, 0.18f, 0.6f);
                    break;
                }
                case RagdollPawn.KrHit:
                {
                    var who = e.target;
                    SkSay("KnStomp", lvl);
                    Vector3 floor = RealGround((who != null ? who.FeetPoint : e.at) + Vector3.up * 0.4f);
                    if (who != null) realStruck.Remove(who);
                    // (hardly any dust here: the flat one under it is what is to be seen, the shock carries the dust out)
                    RealChips(e.at, Vector3.up * 1.2f, BodyColor(who), 7, 3.6f);
                    RealThud(floor, 1f, 1, 0.1f, 6);
                    HitStop(0.06f);
                    JyShake(floor, 0.12f);
                    KrPose(by, 0.2f, t => WantKick(by, KickPose.Lerp(KrStampDown, KrGather, Mathf.Clamp01(t / 0.12f))));
                    break;
                }
                case RagdollPawn.KrShock:
                    KrShockLook(by, RealGround(e.at + Vector3.up * 0.3f), Mathf.Max(0.5f, e.size), e.normal.y > 1f ? e.normal.y : KnightRushFeel.ShockSpeed);
                    break;
                case RagdollPawn.KrStiff:
                    KrStiffLook(e.target, Mathf.Max(0.2f, e.size), dir, lvl);
                    break;
                case RagdollPawn.KrThud:
                case RagdollPawn.KrLand:
                {
                    // (Hard, straight onto the floor with nobody there, or on its feet from up there.)
                    bool hard = e.count == RagdollPawn.KrThud;
                    KrMark(by, show, null, 0f);
                    show.deed++;
                    SkSay(hard ? "KnStomp" : "KnLand", (hard ? 0.8f : 1f) * lvl, hard ? 0.9f : 1f);
                    Vector3 c = RealGround(e.at + Vector3.up * 0.3f);
                    RealThud(c, hard ? 1.2f : 0.8f, 3, 0.24f, hard ? 10 : 5);
                    if (hard) RealDustRing(c, 5, 1f, 0.18f);
                    Hoofprints(c, dir, 0.1f, 1f);
                    float low = hard ? 0.3f : 0.14f, up = hard ? 0.28f : 0.2f;
                    KrPose(by, up, t => WantStretch(by, KrPress(low * Mathf.Sin(Mathf.Clamp01(t / up) * Mathf.PI))));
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
                    KrMark(by, show, null, 0f);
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
                    KdMove(by, up + 0.02f, t =>
                    {
                        // (All its weight on the hind legs, neck thrown back, the front legs striking out by turns; then down.)
                        float rise = Kit.EaseOut(Mathf.Clamp01(t / (up * 0.42f))), fall = KdEase(t, up * 0.8f, up);
                        var rear = KickKey(-34f, -10f, -14f + 9f * Mathf.Sin(t * 26f), 122f, 0.16f, 28f, 0.17f).Apart(12f).Out(0.26f, 12f, 40f * Mathf.Sin(t * 32f));
                        return KdKey.Lerp(KdKey.Lerp(KdAs(KickRest), KdAs(rear, 1.12f), rise), KdAs(KickKey(10f, 6f, 10f, 40f, 0f, 0f).Out(0.1f, 20f), 0.86f), fall);
                    }, 0.03f);
                    RealScrape(by, 1f);
                    break;
                }
                case RagdollPawn.KrFree:
                {
                    // Down again with a stamp, all four thrown wide.
                    Vector3 floor = RealGround(e.at + Vector3.up * 0.3f);
                    SkSay("KnStomp", 0.8f * lvl, 1.15f);
                    RealThud(floor, 1f, 2, 0.2f, 6);
                    JyShake(floor, 0.05f);
                    KdMove(by, 0.34f, t => KdKey.Lerp(KdAs(KickKey(0f, 4f, -16f, 70f, 0.02f, 0f).Apart(64f).Out(0.24f, 62f), 0.64f),
                        KdKey.Lerp(KdAs(KickKey(0f, -10f, -14f, 150f, 0.1f, 0f).Apart(40f).Out(0.26f, 38f), 1.16f), KdAs(KickRest), KdEase(t, 0.2f, 0.33f)), KdEase(t, 0.05f, 0.15f)), 0.02f);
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

        /// <summary>A soft short streak behind it, its side's colour - a pale blue in the dance.</summary>
        void KrStreak(RagdollPawn by, float seconds, float width, float tail, float opacity)
        {
            var p = S3Colors(by);
            if (by.RageSeen) RealStreak(by, KrBlue, new Color(0.8f, 0.94f, 1f), seconds, width * 0.7f, tail, opacity * 0.6f);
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

        /// <summary>The horseshoe and its ring on the floor under whoever the next press would stomp (null: nobody), gliding from one to
        /// the next and after him; the enemies see it red. On its own player's screen also the way it would come down there.</summary>
        void KrMark(RagdollPawn by, KrShow show, RagdollPawn under, float radius)
        {
            if (under != null && NoAim) return;
            if (under != null && !show.on)
            {
                show.born = Clock;
                show.shown = under.FeetPoint;
                show.up = by.KrFloorUp(show.shown, out _);
            }
            show.on = under != null;
            show.under = under;
            if (under == null) return;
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
            var f = kit.Run(5f, (fx, dt) =>
            {
                if (by == null || !show.on || show.under == null) return false;
                float d = Mathf.Max(0f, dt);
                Vector3 at = show.under.FeetPoint;
                show.shown = (show.shown - at).sqrMagnitude > 25f ? at : Vector3.Lerp(show.shown, at, 1f - Mathf.Exp(-26f * d));
                float pop = Kit.EaseOut(Mathf.Clamp01((Clock - show.born) / 0.12f)), beat = 0.92f + 0.06f * Mathf.Sin(fx.age * 14f), r = show.radius * beat * Mathf.Lerp(0.6f, 1f, pop);
                Vector3 c = show.shown, from = Flat(c - by.FeetPoint);
                Vector3 up = Vector3.Slerp(show.up, by.KrFloorUp(c, out float lift), 1f - Mathf.Exp(-22f * d));   // (it lies as the floor does)
                show.up = up;
                c += Vector3.up * lift;
                Quaternion tilt = Quaternion.FromToRotation(Vector3.up, up);
                Quaternion lie = tilt * Quaternion.LookRotation(from.sqrMagnitude > 0.04f ? from.normalized : FlatDirOr(by.Facing), Vector3.up);
                Vector3 size = new Vector3(0.75f, 0.15f, 0.75f) * Mathf.Lerp(0.6f, 1.1f, pop);
                CmPlace(shoe, c + up * 0.04f, lie, size);
                CmPlace(holes, c + up * 0.04f, lie, size);
                pts.Clear();
                for (int i = 0; i <= 48; i++)
                {
                    float a = i * Mathf.PI * 2f / 48f;
                    pts.Add(c + up * 0.05f + tilt * new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r));
                }
                bool red = kit.Threat(by);
                var line = red ? warn : ring;
                line.Build(pts, i => 0.1f, kit.Eye, true);
                line.opacity = pop;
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
            Color tone = raging ? KrBlue : new Color(0.93f, 0.95f, 1f);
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

        // ---------------------------------------------------------------- the dance: what lasts as long as it does

        /// <summary>While the dance is on: the gallop, the whole body thrown into every start, stop and turn as its hooves dig in - back
        /// on its haunches with the front legs stiff before it at a dead stop, low and long as it is off, leaning far into a turn, in the
        /// air too -; standing, it treads and tosses its head; a little dust at each stride; over its head the ring of its time left:
        /// jumping when it wins some, red and beating at the last.</summary>
        void KrRageLook(RagdollPawn by, KrShow show)
        {
            if (show.raging) return;
            show.raging = true;
            var ring = LightStrip(ToneLine(by));
            var low = LightStrip(ToneWarn);
            var pts = new List<Vector3>(34);
            float phase = 0f, snort = 0.7f, drop = 0f, still = 0f, over = 0f, dug = -9f, stop = 0f, go = 0f, last01 = 0f;
            int strides = 0;
            Vector3 was = by.Hips.position, quick = Vector3.zero, slow = Vector3.zero;
            show.gait = 0f;
            KrHoofLight(by);
            var f = kit.Run(120f, (fx, d) =>
            {
                // (Its end told late or never: the seconds themselves run out - a hop under way may outlast them a little.)
                over = by != null && by.RageLeft <= 0f ? over + d : 0f;
                if (by == null || !by.RageSeen || over > 2.5f) return false;
                float left = by.RageLeft, v = by.HorizontalSpeed;
                bool last = left <= KnightRushFeel.LastSeconds;
                bool free = by.State == PawnState.Active && by.PlanPhaseNow == PlanPhase.None && Clock > show.busyUntil && !by.BeingHeld && !by.Climbing;
                // How hard it speeds up, brakes or turns: its speed followed quickly, less the same followed slowly.
                if (d > 1e-4f)
                {
                    Vector3 now = by.Hips.position, went = Flat(now - was) / d;
                    was = now;
                    if (went.sqrMagnitude < 400f) quick = Vector3.Lerp(quick, went, 1f - Mathf.Exp(-40f * d));
                    slow = Vector3.Lerp(slow, quick, 1f - Mathf.Exp(-8f * d));
                }
                Vector3 pull = quick - slow, along = slow.sqrMagnitude > 0.25f ? slow.normalized : FlatDir(by.Facing);
                float with = Vector3.Dot(pull, along), aside = (pull - along * with).magnitude;
                stop = Mathf.MoveTowards(stop, Mathf.Clamp01((-with - 0.9f) / 1.8f), d * 14f);
                go = Mathf.MoveTowards(go, Mathf.Clamp01((with - 0.9f) / 1.6f), d * 12f);
                KrHoofbeats(by, show, d, v, last ? KnightRushFeel.LastSeconds - left : -1f);
                phase = show.gait * Mathf.PI * 2f;
                if (free)
                {
                    // Leaning the way it is thrown, over its hooves.
                    float lean = Mathf.Min(!by.Grounded ? 22f : with < 0f ? 30f : 21f, pull.magnitude * 7f);
                    if (lean > 1f) WantPose(by, Quaternion.AngleAxis(lean, Vector3.Cross(Vector3.up, pull.normalized)), !by.Grounded);
                }
                if (free && by.Grounded && (v > 0.7f || stop > 0.05f))
                {
                    still = 0f;
                    float a = Mathf.Clamp01(v / 3.2f), s = Mathf.Sin(phase);
                    var gallop = KickKey((3f + 12f * s) * a, 3f * a * s, (-6f - 8f * s) * a, (46f - 44f * s) * a, 0.07f * a * Mathf.Max(0f, -s), -30f * s * a, 0.08f * a * Mathf.Max(0f, Mathf.Sin(phase + 0.6f)));
                    var dash = KickKey(6f, -6f, -20f, 118f, 0.2f, 36f).Apart(4f).Out(0.18f, 14f);
                    var dig = KickKey(-4f, 10f, 20f, 66f, 0.14f, -46f).Apart(16f).Out(0.18f, 30f);
                    WantKick(by, KickPose.Lerp(KickPose.Lerp(gallop, dash, go * 0.8f), dig, stop));
                    if (stop > 0.3f || go > 0.3f)
                    {
                        float low01 = Mathf.Max(stop * 0.13f, go * 0.08f);
                        WantStretch(by, new Vector3(1f + 0.4f * low01, 1f - low01, 1f + 0.4f * low01));
                    }
                    if ((stop > 0.55f || aside > 2.2f || go > 0.7f && last01 < 0.5f) && Clock > dug + 0.28f)
                    {
                        // The hooves dig in: dirt thrown up the way it was going (or, off, behind it), four short scrapes on the floor.
                        dug = Clock;
                        Vector3 thrown = stop > 0.3f ? along : aside > 2.2f ? -(pull - along * with).normalized : -along, floor = RealGround(by.FeetPoint + Vector3.up * 0.3f);
                        SkSay("KnScrape", 0.6f * S3Heard(floor), stop > 0.3f ? 0.85f : 1.15f);
                        RealPuff(floor + thrown * 0.25f + Vector3.up * 0.06f, ToneDust, 3, 0.5f, 0.26f, 0.42f, 0.3f, thrown * 2.2f, 0.8f, 0.4f);
                        RealChips(floor + thrown * 0.2f + Vector3.up * 0.04f, thrown + Vector3.up * 0.7f, FloorColor(floor), 4, 3f);
                        Hoofprints(floor, thrown, 0.16f, 0.9f);
                    }
                    if (phase >= (strides + 1) * Mathf.PI * 2f)   // (after a leap: one print, not one for each stride in the air)
                    {
                        strides = Mathf.FloorToInt(phase / (Mathf.PI * 2f));
                        Vector3 way = FlatDir(by.Facing), floor = RealGround(by.FeetPoint + Vector3.up * 0.3f);
                        SkSay("KnScrape", 0.26f * S3Heard(floor), 1.35f);
                        RealPuff(floor + Vector3.up * 0.06f, ToneDust, 1, 0.4f, 0.22f, 0.36f, 0.2f, -way * 1.5f, 0.6f, 0.4f);
                        Hoofprints(floor, way, -0.1f, 0.7f);
                    }
                }
                else if (free && by.Grounded)
                {
                    // It cannot stand still: it treads and tosses its head.
                    still += d;
                    float tread = Mathf.Sin(still * 15f);
                    WantKick(by, KickKey(3f * tread, 0f, 12f * Mathf.Sin(still * 7f), 14f + 16f * Mathf.Sin(still * 15f + 0.8f), 0f, 0f, 0.03f * Mathf.Abs(tread)));
                }
                else if (free) WantKick(by, KickKey(2f, 4f, -6f, 58f, 0.1f, 40f));
                last01 = go;
                if (fx.age >= snort)
                {
                    snort = fx.age + (last ? 0.45f : 1.2f);
                    if (last || by.Grounded && v < 1.5f) RealSnort(by);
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

        /// <summary>What is left of the light round it: a faint blue thread behind each hind hoof as long as it moves.</summary>
        void KrHoofLight(RagdollPawn by)
        {
            const float tail = 0.16f;
            var strips = new[] { WispStrip(KrBlue, new Color(0.85f, 0.95f, 1f), false, true), WispStrip(KrBlue, new Color(0.85f, 0.95f, 1f), false, true) };
            var at = new[] { new List<Vector3>(), new List<Vector3>() };
            var when = new List<float>();
            float light = 0f;
            var f = kit.Run(130f, (fx, d) =>
            {
                if (by == null || !by.RageSeen) return false;
                light = Mathf.MoveTowards(light, Mathf.Clamp01((by.HorizontalSpeed - 1.5f) / 3f), d * 6f);
                when.Add(fx.age);
                at[0].Add(by.bodies[(int)BodyId.FootL].position);
                at[1].Add(by.bodies[(int)BodyId.FootR].position);
                while (when.Count > 0 && fx.age - when[0] > tail)
                {
                    when.RemoveAt(0);
                    at[0].RemoveAt(0);
                    at[1].RemoveAt(0);
                }
                int n = when.Count;
                for (int k = 0; k < 2; k++)
                {
                    if (n < 3 || light < 0.02f)
                    {
                        strips[k].Hide();
                        continue;
                    }
                    strips[k].Build(at[k], i => 0.07f * i / (n - 1f), kit.Eye);
                    strips[k].opacity = 0.42f * light;
                    strips[k].Apply();
                }
                return true;
            });
            f.strips.AddRange(strips);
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
