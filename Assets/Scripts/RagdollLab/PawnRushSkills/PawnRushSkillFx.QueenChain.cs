using System;
using System.Collections.Generic;
using ChessFight.Game;
using ChessFight.Network;
using UnityEngine;
using Random = UnityEngine.Random;
using C = ChessFight.RagdollLab.QueenChainTuning;
using Kit = ChessFight.RagdollLab.SkillInkKit;
using M = ChessFight.RagdollLab.QueenBladeFx;
using T = ChessFight.RagdollLab.QueenBladeTuning;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// R1252, the fourth plan of the queen's combo (QueenMoves.cs) as every PC sees it: while she is at it she is drawn by a figure of her own
    /// (QueenFigure) that goes through the film's movement from the host's moments; her sword, its flight up into the sky and back into her
    /// hand; and what goes off at each blow, clothed as a royal procession (dy 2026-12-31 11:12 KST; the things: PawnRushSkillFx.QueenRoyal.cs).
    /// Nothing waits for the network inside a moment: only the next moment does.
    /// </summary>
    public partial class PawnRushSkillFx
    {
        /// <summary>How big her greatsword is drawn, first to last: longer than she is tall.</summary>
        const float QcSword = 0.82f;

        /// <summary>One queen at her combo.</summary>
        sealed class QcShow
        {
            public RagdollPawn by;
            public QueenFigure fig;
            public QbSword sword;
            /// <summary>Her own skin, not drawn while the figure is there.</summary>
            public SkinnedMeshRenderer skin;
            public bool own = true;
            /// <summary>The moment under way (QueenBladeFx: the step, 0 its wind-up, 1 it goes, 2 it has landed), its movement, how far into it.</summary>
            public int step, part;
            public QueenTrack track;
            public float t;
            /// <summary>A hit stop: so long still, of so long, shaking her so hard. (A jolt shakes her as time goes on.)</summary>
            public float stop, stopped, stops, shakes, jolt;
            /// <summary>Movement time since she began, and what is to happen when.</summary>
            public float clock;
            readonly List<(float at, Action act)> due = new List<(float, Action)>();
            /// <summary>What her poses are counted from, how far she goes, how high the floor is there and along it.</summary>
            public Vector3 home;
            public float heading, far, land;
            public float[] ground;
            public bool laid, struck;
            public QueenPose pose, last;
            /// <summary>Her upper body comes after what her base does, and whips: ahead, to her right.</summary>
            public Vector2 lagB, lagS;
            public Vector3 v0;
            public float tilt0, roll0;
            /// <summary>The sword as it was drawn last; in the sky: 1 going up and hanging there, 2 on its way down to her hand.</summary>
            public Vector3 grip;
            public Quaternion blade = Quaternion.identity;
            public float glow;
            /// <summary>...3: over the crown it draws.</summary>
            public int sky;
            public float skyT, skyPitch, downPitch, skySpin;
            public Vector3 skyFrom, skyTo;
            public Quaternion skyTurn;
            public QcLane lane;
            public QcBoard board;
            public QcCrown crown;
            public QcStar star;
            /// <summary>Light that runs out along the eight ways while everything stands still.</summary>
            public QbSheet rays, shine, veil;
            /// <summary>Seconds since the lane was laid, the board was thrown up, it began to shut, the crown stood on the floor, the star began, the star was
            /// struck (below 0: not yet).</summary>
            public float laneT, liftT = -1f, shutT = -1f, landT = -1f, starT, struckT = -1f;
            /// <summary>How high the crown was when it began to fall, or she was stopped.</summary>
            public float crownHigh;
            public readonly float[] kicks = new float[8];
            /// <summary>When it ended (Clock), knocked over or not; when her state was last seen to be at it.</summary>
            public float endAt = -1f, seen;
            public bool lost;
            public Vector3 loose, looseAxis;
            public float looseSpin;
            public int bounced;
            public int cuts;
            public bool dead;
            QbBits paper;

            public Vector3 Dir => T.Way(heading);
            public Quaternion Field => Quaternion.Euler(0f, heading, 0f);
            /// <summary>How big she and her sword are drawn (쪼꼬미: half as big; GiantScaleOf).</summary>
            public float big = 1f;
            public Vector3 Tip => grip + blade * Vector3.forward * (T.Tip * QcSword * big);
            public Vector3 At(float x, float y, float z)
            {
                Vector3 p = home + Field * new Vector3(x, 0f, z);
                p.y = Floor(z) + y;
                return p;
            }

            public float Floor(float z)
            {
                if (ground == null) return far > 0.1f ? Mathf.Lerp(home.y, land, Mathf.Clamp01(z / far)) : home.y;
                float g = Mathf.Clamp((z + 1f) / 0.25f, 0f, ground.Length - 1.001f);
                int i = (int)g;
                return Mathf.Lerp(ground[i], ground[i + 1], g - i);
            }

            public QbBits Paper(PawnRushSkillFx o) => paper ?? (paper = new QbBits(o, o.matQbPaint, "Queen's gold paper") { glint = true });
            public void Swept() { if (paper != null) paper.closing = true; }

            public void In(float delay, Action act)
            {
                int i = due.Count;
                while (i > 0 && due[i - 1].at > clock + delay) i--;
                due.Insert(i, (clock + delay, act));
            }
            public void Due()
            {
                while (due.Count > 0 && due[0].at <= clock)
                {
                    var act = due[0].act;
                    due.RemoveAt(0);
                    act();
                }
            }
            public void Forget() => due.Clear();

            public void Stop(float seconds, float shake) { stop = stops = seconds; stopped = 0f; shakes = shake; }

            /// <summary>The next moment begins, out of the pose she is in, counted from another place and way.</summary>
            public void Go(int nextStep, int nextPart, Vector3 from, float way)
            {
                var p = pose;
                Vector3 at = At(p.x, p.y, p.z), hilt = grip;
                Quaternion turned = Quaternion.Euler(0f, heading + p.yaw, 0f), held = p.free > 0.5f ? Field * p.Blade : blade;
                Vector3 loosely = p.free > 0.5f && p.world > 0.5f ? At(p.gp.x, p.gp.y, p.gp.z) : hilt;
                bool other = Mathf.Abs(Mathf.DeltaAngle(way, heading)) > 0.01f || (from - home).sqrMagnitude > 1e-6f;
                step = nextStep;
                part = nextPart;
                home = from;
                heading = way;
                if (other || nextStep == 2 && nextPart == 0)
                {
                    Vector3 l = Quaternion.Inverse(Field) * (at - home);
                    p = p.Copy();
                    p.x = l.x;
                    p.z = l.z;
                    p.y = Mathf.Max(0f, at.y - Floor(l.z));
                    if (other) p.yaw = Mathf.DeltaAngle(0f, turned.eulerAngles.y - heading);
                    if (nextStep == 2 && fig != null)
                    {
                        // (Whatever way she held it: from here on it is counted from where it is.)
                        Vector3 g = Quaternion.Inverse(Field) * (loosely - home);
                        p.free = p.world = p.hold = 1f;
                        p.drag = 0f;
                        p.gp = new Vector3(g.x, loosely.y - Floor(g.z), g.z);
                        p.Blade = Quaternion.Inverse(Field) * held;
                    }
                    pose = p;
                    v0 = Vector3.zero;
                }
                last = pose;
                track = QueenMoves.Of(step, part, pose, far);
                t = 0f;
                stop = 0f;
            }

            /// <summary>Her own body is drawn again, or the figure instead of it.</summary>
            public void Own(bool on)
            {
                if (fig == null) return;
                own = on;
                fig.Show(!on);
                if (skin != null) skin.forceRenderingOff = !on;
            }
        }

        readonly Dictionary<RagdollPawn, QcShow> qcShows = new Dictionary<RagdollPawn, QcShow>();
        /// <summary>Her figure stands for her now: no other drawing of her body beside it (UltGiants).</summary>
        bool QcDraws(RagdollPawn p) => p != null && qcShows.TryGetValue(p, out var a) && !a.own;
        float qcReadyAt;

        /// <summary>Now and then: the model of every queen who has the skill is cut up before she needs it (a frame's work).</summary>
        void QcReady()
        {
            if (!C.On || kit == null || Clock < qcReadyAt) return;
            qcReadyAt = Clock + 1f;
            foreach (var p in RagdollPawn.All)
                if (p != null && p.HasSkill(PawnRushSkillIds.QueenBlade)) QueenFigure.Ready(DrawnSkinOf(p));
        }

        QcShow QcBegins(RagdollPawn by, Vector3 feet, Vector3 dir)
        {
            EnsureQcRoyal();
            EnsureQbShow();
            var a = new QcShow { by = by, home = feet, heading = T.Yaw(dir), land = feet.y, far = 0f, seen = Clock, skin = DrawnSkinOf(by) };
            a.fig = QueenFigure.Make(a.skin, root);
            a.sword = new QbSword(this, by);
            a.pose = a.last = QueenMoves.Bare.Copy().Fixed();
            a.big = Mathf.Clamp(GiantScaleOf(by), 0.2f, 2f);
            a.track = new QueenTrack(a.pose);
            a.grip = feet + Vector3.up;
            a.Own(a.fig == null);
            qcShows[by] = a;
            kit.Run(600f, (fx, d) =>
            {
                if (a.dead) return false;
                bool on = a.by != null && a.by.isActiveAndEnabled && QcStep(a, d);
                if (!on) QcGone(a);
                return on;
            });
            return a;
        }

        void QcGone(QcShow a)
        {
            if (a.dead) return;
            a.dead = true;
            a.Own(true);
            a.fig?.Destroy();
            a.sword.Destroy();
            a.lane?.Destroy();
            a.board?.Destroy();
            a.crown?.Destroy();
            a.star?.Destroy();
            a.rays?.Destroy();
            a.shine?.Destroy();
            a.veil?.Destroy();
            a.Swept();
            if (a.by is object && qcShows.TryGetValue(a.by, out var held) && held == a) qcShows.Remove(a.by);
        }

        void DestroyQueenChain()
        {
            foreach (var a in new List<QcShow>(qcShows.Values)) QcGone(a);
            qcShows.Clear();
            DestroyQcRoyal();
        }

        // ---------------------------------------------------------------- the moments

        void QcMoment(SkillFxEvent e)
        {
            qcShows.TryGetValue(e.by, out var a);
            if (e.count == M.Over)
            {
                if (a == null || a.endAt >= 0f) return;
                if (Mathf.RoundToInt(e.size) == M.Dropped) QcLose(a);
                else QcEnd(a);
                return;
            }
            int step = M.ChainStep(e.count), part = M.ChainPart(e.count);
            if (step == 0) return;
            if (part == 3)
            {
                QcStruck(a, e, step);
                return;
            }
            Vector3 dir = FlatDirOr(Flat(e.dir));
            if (a != null && (a.endAt >= 0f || step == 1 && part == 0))
            {
                QcGone(a);
                a = null;
            }
            bool fresh = a == null;
            if (fresh) a = QcBegins(e.by, step == 1 ? e.at : FloorUnder(e.by), dir);
            float way = T.Yaw(dir);
            a.seen = Clock;
            switch (step * 10 + part)
            {
                case 10:
                    a.far = C.DashFar;
                    a.Go(1, 0, e.at, way);
                    QcCallShow(a);
                    break;
                case 15:
                    a.home = e.at;
                    a.heading = way;
                    a.far = Mathf.Max(0.1f, e.normal.x);
                    if (fresh)
                    {
                        a.Go(1, 0, e.at, way);
                        a.t = C.Locks;
                    }
                    QcGround(a);
                    a.laid = true;
                    a.laneT = 0f;
                    a.lane = new QcLane(this, e.at, dir, a.far);
                    QcLaneShow(a);
                    break;
                case 11:
                    a.far = Mathf.Max(0.1f, e.normal.x);
                    a.home = e.at;
                    a.heading = way;
                    QcGround(a);
                    a.Go(1, 1, e.at, way);
                    QcDashShow(a);
                    break;
                case 20:
                    Vector3 feet = e.at - dir * C.Ahead;
                    feet.y = FloorUnder(e.by).y;
                    if (QbGround(feet + Vector3.up * 1.2f, 3.4f, out var there, out _)) feet.y = there.y;
                    a.ground = null;
                    a.far = 0f;
                    a.Go(2, 0, feet, way);
                    a.land = feet.y;
                    a.board?.Destroy();
                    a.board = new QcBoard(this, e.at, dir, e.normal.sqrMagnitude > 0.5f ? e.normal.normalized : Vector3.up);
                    QcTurnShow(a);
                    break;
                case 21:
                    if (a.board == null) break;
                    a.Go(2, 1, a.home, a.heading);
                    a.liftT = 0f;
                    a.Stop(C.HoldHeave, 1.2f);
                    QcHeaveShow(a);
                    break;
                case 30:
                    if (a.board == null) break;
                    a.Go(3, 0, a.home, a.heading);
                    QcWingsShow(a);
                    break;
                case 31:
                    if (a.board == null) break;
                    a.Go(3, 1, a.home, a.heading);
                    a.shutT = 0f;
                    QcShutShow(a);
                    break;
                case 40:
                    if (a.board == null) break;
                    a.Go(4, 0, a.home, a.heading);
                    a.crown?.Destroy();
                    a.crown = new QcCrown(this, e.at, a.Dir, a.board.Normal);
                    a.landT = -1f;
                    QcCrownShow(a);
                    break;
                case 41:
                    if (a.crown == null) break;
                    a.Go(4, 1, a.home, a.heading);
                    QcCrownFallShow(a);
                    break;
                case 42:
                    if (a.crown == null) break;
                    a.Go(4, 2, a.home, a.heading);
                    a.landT = 0f;
                    a.Stop(C.HoldCrown, 1.4f);
                    QcCrownLandShow(a, e.at);
                    break;
                case 50:
                    a.far = Mathf.Max(0.3f, Flat(e.at - a.home).magnitude);
                    a.land = e.at.y;
                    a.Go(5, 0, a.home, fresh ? way : a.heading);
                    a.star?.Destroy();
                    a.star = new QcStar(this, e.at, a.heading, a.board);
                    a.starT = 0f;
                    QcCallDown(a);
                    QcCrouchShow(a);
                    break;
                case 51:
                    if (a.star == null) break;
                    a.Go(5, 1, a.home, a.heading);
                    QcLeapShow(a);
                    break;
                case 52:
                    if (a.star == null) break;
                    a.sky = 0;
                    a.Go(5, 2, a.home, a.heading);
                    a.Stop(C.HoldStrike, 1.6f);
                    QcStrikeShow(a, e.at);
                    break;
            }
        }

        /// <summary>The floor along her way, from a metre behind where she starts.</summary>
        void QcGround(QcShow a)
        {
            var g = new float[Mathf.CeilToInt((a.far + 4f) / 0.25f) + 2];
            float last = a.home.y;
            for (int i = 0; i < g.Length; i++)
            {
                Vector3 p = a.home + a.Dir * (i * 0.25f - 1f);
                p.y = last + 0.9f;
                if (QbGround(p, 3f, out var floor, out _)) last = floor.y;
                g[i] = last;
            }
            a.ground = g;
        }

        /// <summary>It is over: she stands there as she is, the sword goes out, all of it sinks away.</summary>
        void QcEnd(QcShow a)
        {
            if (a.endAt >= 0f) return;
            a.endAt = Clock;
            a.Forget();
            a.stop = 0f;
            Vector3 feet = FloorUnder(a.by), l = Quaternion.Inverse(a.Field) * (feet - a.home);
            float yaw = a.pose.yaw + Mathf.DeltaAngle(a.heading + a.pose.yaw, T.Yaw(FlatDirOr(Flat(a.by.Facing))));
            a.track = new QueenTrack(a.pose).To(0.16f, QueenMoves.Bare.At(l.x, feet.y - a.Floor(l.z), l.z, yaw), 's');
            a.t = 0f;
            QcCrownLost(a);
            if (a.fig == null) return;
            SparkBurst(a.grip + a.blade * Vector3.forward * 0.7f, 14, QueenGoldOf(a.by), Vector3.up, 80f, 0.8f, 2.6f, 0.5f, 0.05f);
            QbSoundAt("QbRing", a.grip, 0.6f, 1.3f);
        }

        /// <summary>Knocked over: that was all. Her own body falls; the sword flies out of her hand, or down out of the sky, and clatters there.</summary>
        void QcLose(QcShow a)
        {
            a.endAt = Clock;
            a.lost = true;
            a.Forget();
            a.stop = 0f;
            QcCrownLost(a);
            bool there = a.fig != null && !(a.step == 1 && a.part == 0 && a.t < 0.2f);
            a.Own(true);
            Vector3 way = Flat(a.by.Hips.linearVelocity);
            a.loose = a.sky > 0 ? Vector3.zero : Vector3.ClampMagnitude(way, 3f) * 0.6f + Vector3.up * 3.4f;
            a.looseAxis = (Vector3.Cross(Vector3.up, FlatDirOr(way)) + Vector3.up * 0.35f).normalized;
            a.looseSpin = there ? 560f : 0f;
            if (!there) a.bounced = 99;
            QbSound("QbClang", a.by, 0.7f, 1.2f);
            QbSound("QbOut", a.by, 1f);
        }

        /// <summary>The crown up in the sky, and nobody to bring it down: all that falls is a little one.</summary>
        void QcCrownLost(QcShow a)
        {
            if (a.crown == null || a.crown.High < 0.4f) return;
            a.crownHigh = a.crown.High;
            Vector3 at = a.crown.Mid;
            QbCrownToss(at + Vector3.up * a.crownHigh, Vector3.up * 1.5f, 0.12f, 1.8f, at.y);
            SparkBurst(at + Vector3.up * (a.crownHigh + 0.8f), 30, QueenGoldOf(a.by), Vector3.up, 180f, 1.5f, 5f, 0.6f, 0.07f);
            QbSoundAt("QbImage", at, 0.9f, 0.8f);
        }

        void QcLooseStep(QcShow a, float d)
        {
            float t = Clock - a.endAt, size = QcSword * (1f - Kit.EaseIn(QbAt(t, 1.35f, 1.65f)));
            if (a.bounced >= 99) size = 0f;
            else
            {
                Vector3 mid = a.grip + a.blade * Vector3.forward * (0.7f * size);
                a.loose += Vector3.down * (15f * d);
                mid += a.loose * d;
                a.blade = Quaternion.AngleAxis(a.looseSpin * d, a.looseAxis) * a.blade;
                float floor = Kit.FloorUnder(mid + Vector3.up * 0.6f, 2f).y + 0.05f;
                if (mid.y < floor + 0.02f && a.loose.y < 0f)
                {
                    mid.y = floor + 0.02f;
                    a.bounced++;
                    a.loose = a.bounced < 3 ? new Vector3(a.loose.x * 0.5f, -a.loose.y * 0.34f, a.loose.z * 0.5f) : Vector3.zero;
                    a.looseSpin *= 0.35f;
                    if (a.bounced < 3)
                    {
                        QbSoundAt("QbClang", mid, a.bounced == 1 ? 1f : 0.45f, a.bounced == 1 ? 0.95f : 1.25f);
                        SparkBurst(mid, 10 / a.bounced, QueenGoldOf(a.by), Vector3.up, 65f, 2f, 6f, 0.4f, 0.05f);
                        RealThud(mid, 0.6f, 2, 0.25f, 4);
                    }
                }
                if (a.bounced > 0)
                {
                    // Down flat.
                    Vector3 along = FlatDirOr(Flat(a.blade * Vector3.forward));
                    Quaternion up = Quaternion.LookRotation(along, Vector3.up), down = Quaternion.LookRotation(along, Vector3.down);
                    a.blade = Quaternion.Slerp(a.blade, Quaternion.Angle(a.blade, up) < Quaternion.Angle(a.blade, down) ? up : down, 1f - Mathf.Exp(-14f * d));
                }
                a.grip = mid - a.blade * Vector3.forward * (0.7f * size);
            }
            a.sword.Place(a.grip, a.blade, size);
            a.sword.Glow(QueenGoldOf(a.by), 0f);
        }

        // ---------------------------------------------------------------- each frame

        bool QcStep(QcShow a, float d)
        {
            var by = a.by;
            bool up = by.State == PawnState.Active;
            if (by.QueenBladeStep > 0) a.seen = Clock;
            if (a.endAt < 0f)
            {
                if (!up) QcLose(a);
                // (Never told so: her state says she is not at it any more.)
                else if (Clock - a.seen > 0.8f) QcEnd(a);
            }
            float run = d;
            if (a.stop > 0f)
            {
                float still = Mathf.Min(a.stop, d);
                a.stop -= still;
                a.stopped += still;
                run -= still;
            }
            a.t += run;
            a.clock += run;
            a.laneT += run;
            a.starT += run;
            if (a.liftT >= 0f) a.liftT += run;
            if (a.shutT >= 0f) a.shutT += run;
            if (a.landT >= 0f) a.landT += run;
            if (a.struckT >= 0f) a.struckT += run;
            if (a.endAt < 0f && a.step == 1 && a.part == 0 && !a.laid)
            {
                // She turns with her player's look until the lane is laid, and stands where her body stands.
                a.heading = Mathf.MoveTowardsAngle(a.heading, T.Yaw(FlatDirOr(Flat(by.PlanDir))), 620f * d);
                a.home = Vector3.Lerp(a.home, FloorUnder(by), 1f - Mathf.Exp(-12f * d));
            }
            float gone = a.endAt >= 0f ? Clock - a.endAt : 0f;
            if (a.lost) QcLooseStep(a, d);
            else QcHer(a, run, d, up, gone);
            if (a.endAt < 0f) a.Due();   // (what goes off goes off from where she and the sword are now)
            QcThings(a, gone);
            return a.endAt < 0f || gone < (a.lost ? 1.7f : 0.5f);
        }

        /// <summary>She herself, and the sword.</summary>
        void QcHer(QcShow a, float run, float d, bool up, float gone)
        {
            if (a.fig == null) return;
            if (a.endAt >= 0f && (gone > 0.16f || !up))
            {
                if (!a.own) a.Own(true);
            }
            else
            {
                var drawn = DrawnSkinOf(a.by);
                if (drawn != a.skin)
                {
                    if (a.skin != null) a.skin.forceRenderingOff = false;
                    a.skin = drawn;
                }
                if (a.skin != null) a.skin.forceRenderingOff = true;
                a.fig.Dress(a.skin);
                a.fig.Big = a.big = Mathf.Clamp(GiantScaleOf(a.by), 0.2f, 2f);
                a.pose = a.track.Sample(a.t);
                QcSpring(a, run);
                a.fig.Set(QcShaken(a), a.home, a.heading, a.Floor, QcSword);
            }
            float size = QcSword * a.big;
            if (a.endAt >= 0f) size *= 1f - Kit.EaseIn(QbAt(gone, 0f, 0.2f));
            else if (a.sky > 0) QcSky(a, run);
            else
            {
                a.grip = a.fig.Grip;
                a.blade = a.fig.Blade;
                // (Not before it is seen to fall.)
                if (a.step == 1 && a.part == 0 && a.t < 0.19f) size = 0f;
            }
            a.sword.Place(a.grip, a.blade, size);
            a.glow = Mathf.MoveTowards(a.glow, 0f, 3.5f * d);
            a.sword.Glow(QueenGoldOf(a.by), size > 0.1f ? a.glow : 0f);
        }

        static void QcSpring(QcShow a, float run)
        {
            if (run < 1e-5f) return;
            QueenPose p = a.pose, l = a.last;
            Vector3 v = (new Vector3(p.x, p.y, p.z) - new Vector3(l.x, l.y, l.z)) / run;
            float tilt = (p.tilt - l.tilt) / run, roll = (p.roll - l.roll) / run;
            Vector3 acc = Quaternion.Inverse(Quaternion.Euler(0f, p.yaw, 0f)) * ((v - a.v0) / run);
            float push = Mathf.Clamp(-(tilt - a.tilt0) / run * 0.16f - acc.z * 5f, -26000f, 26000f) * 0.8f;
            float side = Mathf.Clamp(-(roll - a.roll0) / run * 0.16f - acc.x * 5f, -26000f, 26000f) * 0.8f;
            a.v0 = v;
            a.tilt0 = tilt;
            a.roll0 = roll;
            a.last = p;
            const float Om = 24f, Z = 0.34f;
            int n = Mathf.Clamp(Mathf.CeilToInt(run * 360f), 1, 40);
            float h = run / n;
            for (int i = 0; i < n; i++)
            {
                a.lagB.y += (-Om * Om * a.lagB.x - 2f * Z * Om * a.lagB.y + push) * h;
                a.lagB.x = Mathf.Clamp(a.lagB.x + a.lagB.y * h, -34f, 34f);
                a.lagS.y += (-Om * Om * a.lagS.x - 2f * Z * Om * a.lagS.y + side) * h;
                a.lagS.x = Mathf.Clamp(a.lagS.x + a.lagS.y * h, -30f, 30f);
            }
        }

        /// <summary>Her pose with what comes on top of it: the spring, the stop's shaking, the trembling under the board.</summary>
        QueenPose QcShaken(QcShow a)
        {
            var p = a.pose.Copy();
            p.bend += a.lagB.x;
            p.side += a.lagS.x;
            float k = a.stop > 0f ? a.shakes * (1f - a.stopped / Mathf.Max(0.01f, a.stops)) : a.jolt;
            a.jolt = Mathf.MoveTowards(a.jolt, 0f, Dt * 6f);
            if (k > 0.01f)
            {
                int i = Mathf.RoundToInt(Clock * 60f);
                float s = (i & 1) == 0 ? 1f : -1f;
                p.x += s * 0.022f * k;
                p.roll += s * 1.6f * k;
                p.tilt += ((i & 2) == 0 ? 1.2f : -1.2f) * k;
            }
            // (Under the board, twice; and under the weight of a crown.)
            float w = a.part != 0 || a.stop > 0f ? 0f
                : a.step == 2 ? Mathf.Max(QbAt(a.t, C.HeaveOne, C.HeaveOne + 0.12f) * QbAt(a.t, C.HeaveOne + 0.24f, C.HeaveOne + 0.16f), QbAt(a.t, C.HeaveTwo, C.Wind[1]))
                : a.step == 4 ? 0.7f * QbAt(a.t, 0.36f, 0.7f) : 0f;
            if (w > 0.001f)
            {
                float n = Clock * 60f;
                p.roll += Mathf.Sin(n * 2.6f) * 2.6f * w;
                p.tilt += Mathf.Sin(n * 3.7f) * 1.6f * w;
                p.x += Mathf.Sin(n * 3.1f) * 0.010f * w;
            }
            return p;
        }

        // ---------------------------------------------------------------- the sword in the sky

        const float QcSkyHigh = 5.6f;

        /// <summary>Out of her hands with all the force of the throw.</summary>
        void QcToss(QcShow a)
        {
            if (a.fig == null) return;
            a.sky = 1;
            a.skyT = 0f;
            a.skyFrom = a.grip = a.fig.Grip;
            Vector3 w = Quaternion.Inverse(a.Field) * a.fig.Blade * Vector3.forward;
            a.skyPitch = Mathf.Atan2(w.y, w.z) * Mathf.Rad2Deg;
        }

        /// <summary>It comes down again, so as to be in her hand's way in the middle of her leap.</summary>
        void QcCallDown(QcShow a)
        {
            if (a.fig == null) return;
            if (a.sky == 0)
            {
                a.grip = a.At(0f, QcSkyHigh, a.far);
                a.skyPitch = 200f;
            }
            else
            {
                Vector3 w = Quaternion.Inverse(a.Field) * a.blade * Vector3.forward;
                a.skyPitch = Mathf.Atan2(w.y, w.z) * Mathf.Rad2Deg;
            }
            a.sky = 2;
            a.skyFrom = a.grip;
            a.downPitch = 274f;
            while (a.downPitch < a.skyPitch + 560f) a.downPitch += 360f;
            a.fig.Set(QueenMoves.Of(5, 1, a.pose, a.far).Sample(C.CatchAt), a.home, a.heading, a.Floor, QcSword);
            a.skyTo = a.fig.Grip;
        }

        void QcSky(QcShow a, float run)
        {
            float pitch;
            if (a.sky == 1)
            {
                a.skyT += run;
                Vector3 over = a.board != null ? a.board.Mid : a.At(0f, 0f, C.Ahead);
                over += Vector3.up * (QcSkyHigh + 0.14f * Mathf.Sin(a.skyT * 2.3f));
                float u = Mathf.Clamp01(a.skyT / 0.85f), e = 1f - (1f - u) * (1f - u);
                a.grip = new Vector3(Mathf.Lerp(a.skyFrom.x, over.x, u), Mathf.Lerp(a.skyFrom.y, over.y, e), Mathf.Lerp(a.skyFrom.z, over.z, u));
                pitch = a.skyPitch += Mathf.Lerp(640f, 300f, Mathf.Clamp01(a.skyT / 1.1f)) * run;
            }
            else if (a.sky == 3)
            {
                // Lying flat it whirls round, and where its point goes the crown is; then it stands there, point down.
                a.skyT += run;
                const float Mid = 0.75f;
                Vector3 over = a.crown != null ? a.crown.Mid + Vector3.up * (C.CrownHigh + 0.95f) : a.skyFrom;
                if (a.step == 4 && a.part == 0)
                {
                    a.skySpin += Mathf.Lerp(300f, 1500f, QbAt(a.skyT, 0f, 0.35f)) * Mathf.Lerp(1f, 0.25f, QbAt(a.skyT, 0.6f, 0.95f)) * run;
                    a.blade = Quaternion.Slerp(a.skyTurn, Quaternion.Euler(0f, a.skySpin, 0f), Smooth01(a.skyT / 0.2f));
                    a.grip = Vector3.Lerp(a.skyFrom, over - a.blade * Vector3.forward * Mid, Smooth01(a.skyT / 0.24f));
                }
                else
                {
                    a.blade = Quaternion.Slerp(a.blade, a.Field * Quaternion.Euler(90f, 0f, 0f), 1f - Mathf.Exp(-9f * run));
                    a.grip = Vector3.Lerp(a.grip, over + Vector3.up * 0.9f, 1f - Mathf.Exp(-6f * run));
                }
                return;
            }
            else
            {
                // Up out of sight it goes first, and comes down like a star that falls.
                float all = C.Wind[4] + C.CatchAt, t = a.part == 0 ? Mathf.Min(a.t, C.Wind[4]) : C.Wind[4] + a.t, u = Mathf.Clamp01(t / all);
                if (a.step == 5 && a.part >= 1 && a.t >= C.CatchAt)
                {
                    a.sky = 0;
                    a.grip = a.fig.Grip;
                    a.blade = a.fig.Blade;
                    return;
                }
                const float Turns = 0.62f;
                float top = Mathf.Max(a.skyFrom.y, a.skyTo.y) + 4.5f, down = Mathf.Clamp01((u - Turns) / (1f - Turns));
                a.grip = Vector3.Lerp(a.skyFrom, a.skyTo, Smooth01(u));
                a.grip.y = u < Turns ? Mathf.Lerp(a.skyFrom.y, top, Smooth01(u / Turns)) : Mathf.Lerp(top, a.skyTo.y, down * down);
                if (u > Turns) a.glow = Mathf.Max(a.glow, 1.6f * down);
                pitch = Mathf.Lerp(a.skyPitch, a.downPitch, u * u);
            }
            a.blade = a.Field * Quaternion.Euler(-pitch, 0f, 0f);
        }

        // ---------------------------------------------------------------- the carpets and the board, each frame

        void QcThings(QcShow a, float gone)
        {
            float sunk = Mathf.Clamp01(gone / 0.35f);
            if (a.board != null)
            {
                bool mark = a.step == 2 && a.part == 0;
                a.board.Mark(mark && gone <= 0f ? (a.t - 0.02f) / 0.22f : 0f);
                bool strains = mark && a.t > C.HeaveOne;
                float tilt = a.liftT >= 0f ? C.Lift(a.liftT) : strains ? C.Strain(a.t, Clock) : 0f;
                // (The crown has come down on it: it jumps once more.)
                if (a.landT >= 0f) tilt += 1.6f * Mathf.Exp(-9f * a.landT) * Mathf.Abs(Mathf.Sin(a.landT * 24f));
                float fold = a.shutT >= 0f ? C.Shut(a.shutT) : a.step == 3 ? C.Wing(a.t - C.WingsFrom, Clock) : 0f;
                a.board.Place(tilt * (1f - sunk), fold * (1f - sunk), a.liftT < 0f && !strains ? 1f : sunk);
                if (sunk >= 1f) { a.board.Destroy(); a.board = null; }
            }
            if (a.lane != null)
            {
                // (It lies as it was laid, till all is over: then it rolls itself up.)
                a.lane.Lay(Smooth01(a.laneT / 0.40f) * (1f - sunk), a.board);
                if (sunk >= 1f) { a.lane.Destroy(); a.lane = null; }
            }
            if (a.crown != null)
            {
                float high = 0f, drawn = 1f, lean = 0f, way = 0f;
                if (a.landT < 0f)
                {
                    float give = QbAt(a.t, C.HaulFrom + 0.05f, C.Wind[3]);
                    drawn = a.step == 4 && a.part == 0 ? (a.t - 0.10f) / 0.50f : 1f;
                    high = a.endAt >= 0f ? a.crownHigh
                        : a.part == 0 ? C.CrownHigh + 0.10f * Mathf.Sin(a.t * 5f) + 0.02f * Mathf.Sin(Clock * 95f) * QbAt(a.t, 0.4f, 0.8f) - 0.45f * give * give
                        : (C.CrownHigh - 0.45f) * (1f - Mathf.Pow(Mathf.Clamp01(a.t / C.CrownFall), 1.7f));
                }
                else if (a.struckT < 0f) lean = C.Rocks(a.landT, out way);
                for (int k = 0; k < 8; k++)
                {
                    // Each beat knocks at a point of it from inside.
                    float t = a.star != null && a.struckT < 0f ? a.starT - C.Beats[Mathf.Clamp(QcStar.BeatOf(k), 0, 7)] - 0.06f : -1f;
                    a.kicks[k] = t < 0f ? 0f : 7f * Mathf.Exp(-9f * t) * Mathf.Abs(Mathf.Sin(t * 26f));
                }
                a.crown.Place(drawn, high, lean, way, C.Petal(a.struckT), a.kicks, sunk);
                a.crown.Mark(a.landT < 0f && a.endAt < 0f ? QbAt(a.t, 0f, a.part == 0 ? 0.45f : 0.001f) + 0.001f : 0f, 0.16f + 0.42f * (1f - Mathf.Clamp01(high / C.CrownHigh)) + 0.12f * drawn);
                if (sunk >= 1f) { a.crown.Destroy(); a.crown = null; }
            }
            if (a.star != null)
            {
                a.star.Lay(a.starT, a.struckT, sunk);
                QcRays(a);
                if (sunk >= 1f) { a.star.Destroy(); a.star = null; }
            }
        }

        /// <summary>The sword is in, everything stands still: only light runs out from it, down all eight ways, to their ends. Then it goes up from them
        /// like curtains, and out of the middle a pillar of it into the sky.</summary>
        void QcRays(QcShow a)
        {
            const float Up = 0.34f, Tall = 17f;
            float t = a.struckT;
            bool on = a.step == 5 && a.part == 2 && a.endAt < 0f && (a.stop > 0f || t >= 0f && t < Up * 1.6f);
            if (!on)
            {
                a.rays?.Hide();
                a.shine?.Hide();
                a.veil?.Hide();
                return;
            }
            if (a.rays == null)
            {
                a.rays = new QbSheet(this, matQbPaint, "Queen's rays", 3);
                a.shine = new QbSheet(this, qcShine, "Queen's shine", 4);
                a.veil = new QbSheet(this, qcVeil, "Queen's veil", 4);
            }
            float run = a.stop > 0f ? Kit.EaseOut(a.stopped / Mathf.Max(0.01f, a.stops)) : 1f, after = Mathf.Max(0f, t);
            float lies = 1f - Mathf.Clamp01(after / 0.18f), stands = t < 0f ? 0f : Mathf.Pow(1f - Mathf.Clamp01(after / Up), 1.6f), high = 3.4f * Kit.EaseOut(Mathf.Clamp01(after / 0.09f));
            Color gold = QueenGoldOf(a.by), pale = Color.Lerp(QueenLightOf(a.by), Color.white, 0.55f);
            Color Lit(Color c, float bright, float alpha) => new Color(c.r * bright, c.g * bright, c.b * bright, Mathf.Clamp01(alpha));
            a.rays.Begin();
            a.shine.Begin();
            a.veil.Begin();
            for (int k = 0; k < 8; k++)
            {
                const int Parts = 12;
                Vector3 side = Vector3.Cross(Vector3.up, T.Way(a.heading + 45f * k));
                for (int i = 0; i < Parts; i++)
                {
                    float x = C.MateRound * i / Parts, y = Mathf.Min(C.MateRound * (i + 1) / Parts, C.MateRound * run);
                    if (x > C.MateRound * run) break;
                    float ux = x / C.MateRound, uy = y / C.MateRound;
                    Vector3 p = a.star.On(k, x) + Vector3.up * 0.10f, q = a.star.On(k, y) + Vector3.up * 0.10f;
                    float w0 = 0.075f * (1f - 0.8f * ux) * lies, w1 = 0.075f * (1f - 0.8f * uy) * lies;
                    if (lies > 0.01f) a.rays.Quad(p - side * w0, q - side * w1, q + side * w1, p + side * w0, pale);
                    float g0 = Mathf.Lerp(0.62f, 0.26f, ux) * (1f + 3f * after), g1 = Mathf.Lerp(0.62f, 0.26f, uy) * (1f + 3f * after);
                    Color c = Lit(gold, 1.7f, 0.95f * lies);
                    a.shine.Quad(p - side * g0, q - side * g1, q + side * g1, p + side * g0, c);
                    if (stands <= 0.003f) continue;
                    Vector3 h0 = Vector3.up * (high * (1f - 0.75f * ux)), h1 = Vector3.up * (high * (1f - 0.75f * uy));
                    a.veil.Quad(p, q, q + h1, p + h0, Lit(gold, 1.5f, 0.75f * stands * (1f - 0.8f * ux)), Lit(gold, 1.5f, 0.75f * stands * (1f - 0.8f * uy)), Lit(gold, 1f, 0f), Lit(gold, 1f, 0f));
                }
            }
            var cam = ViewCamera;
            if (t >= 0f && cam != null)
            {
                float left = 1f - Mathf.Clamp01(after / (Up * 1.6f)), wide = Mathf.Lerp(0.4f, 2.3f, Kit.EaseOut(Mathf.Clamp01(after / 0.07f))) * left * left;
                Vector3 foot = a.star.On(0, 0.5f) - T.Way(a.heading) * 0.5f, across = Vector3.Cross(Vector3.up, Flat(cam.transform.position - foot)).normalized;
                foreach (float w in new[] { wide, wide * 0.38f })
                {
                    Color c = w < wide ? pale : gold;
                    Vector3 up = Vector3.up * Tall;
                    a.shine.Quad(foot - across * w, foot - across * (w * 0.7f) + up, foot + across * (w * 0.7f) + up, foot + across * w, Lit(c, 1.8f, 0.95f * left), Lit(c, 1.2f, 0f), Lit(c, 1.2f, 0f), Lit(c, 1.8f, 0.95f * left));
                }
            }
            a.rays.End(2.2f, 1f);
            a.shine.End();
            a.veil.End();
        }

        // ---------------------------------------------------------------- what goes off

        /// <summary>A gold ring running out over the floor.</summary>
        void QcWave(Vector3 at, Vector3 up, float radius, float run, Color c, float bright)
        {
            float life = run + 0.32f;
            Quaternion lies = Quaternion.FromToRotation(Vector3.up, up) * Quaternion.Euler(90f, 0f, 0f);
            Add(new Shape(root, "Queen's wave", meshQuad, matRing)
            {
                life = life, at = at + up * 0.09f, rotation = lies, color = c, paint = 0.6f,
                animate = (s, u) =>
                {
                    float t = u * life;
                    s.scale = Vector3.one * (2f * radius * Mathf.Lerp(0.12f, 1f, Mathf.Clamp01(t / run)) + 0.8f * Mathf.Clamp01((t - run) / 0.32f));
                    s.bright = bright * (1f - Mathf.Clamp01((t - run * 0.7f) / (life - run * 0.7f)));
                },
            });
        }

        /// <summary>The jolt on the screens near by.</summary>
        void QcShake(Vector3 at, float amp, float seconds)
        {
            var cam = ViewCamera;
            if (cam != null) amp *= 1f - Mathf.Clamp01((Vector3.Distance(cam.transform.position, at) - 12f) / 18f);
            if (amp > 0.01f) Shake(amp, seconds);
        }

        void QcSay(int step) => QbPlay("QueenBladeSfx/QcName" + step, 0.95f, 1f, 0f);

        static readonly string[][] QcCries =
        {
            new[] { "으아아악~!", "뭐, 뭐야~?!", "비켜어~!" },
            new[] { "떴다아~?!", "엄마야~!", "발이 안 닿아~!" },
            new[] { "끼었다~!", "숨 막혀~!", "문 열어줘~!" },
            new[] { "와앙~?!", "머리 울려~!", "이거 왕관이야~?!", "나 갇혔어~!" },
            new[] { "나 왜 날아~!!", "다음 판에 보자~!", "졌습니다~!" },
        };

        void QcCry(RagdollPawn who, int step, int n, float delay)
        {
            if (who == null || kit == null || hush || NoWords || Mathf.Abs(Clock + delay - qbCriedAt) < 0.22f) return;
            qbCriedAt = Clock + delay;
            var words = QcCries[Mathf.Clamp(step - 1, 0, QcCries.Length - 1)];
            string word = Loc.T(words[Mathf.Abs(n) % words.Length]);
            kit.Run(Mathf.Max(0.01f, delay), (fx, d) => true).end = () =>
            {
                if (who != null && kit != null) SayBubble(who, word, 0.95f, 0.24f);
            };
        }

        void QcStruck(QcShow a, SkillFxEvent e, int step)
        {
            if (e.target == null) return;
            int n = a != null ? a.cuts++ : 0;
            if (a != null && step == 1 && a.step == 1 && !a.struck)
            {
                // (The first one stops her for a blink; then she has them all.)
                a.struck = true;
                a.Stop(C.HoldDash, 1f);
                QbSoundAt("QcRam", e.at, 1f);
                QcShake(e.at, 0.45f, 0.22f);
            }
            RealFlash(e.at, step >= 4 ? 0.35f : 0.6f);
            if (step < 4) QbSoundAt("QbPin", e.at, 0.6f, 0.86f + 0.08f * (n % 5));
            QcCry(e.target, step, n, 0.10f + 0.05f * (n % 3));
        }

        // 1

        void QcCallShow(QcShow a)
        {
            var by = a.by;
            QbSoundAt("QbFanfare", a.home, 0.8f, 1.08f);
            a.In(0.18f, () => { QbSoundAt("QcFall", a.home, 1f); a.glow = 1f; });
            a.In(C.Lands, () =>
            {
                Vector3 in_ = a.At(0.27f, 0f, 0f);
                a.jolt = 0.6f;
                a.glow = 1.1f;
                QbSoundAt("QcLand", in_, 1f);
                SparkBurst(in_ + Vector3.up * 0.1f, 18, QueenGoldOf(by), Vector3.up, 62f, 2.5f, 7f, 0.45f, 0.06f);
                RealThud(in_, 0.9f, 2, 0.24f, 8);
                QcWave(in_, Vector3.up, 1.7f, 0.16f, QueenGoldOf(by), 1.0f);
                QcPaperBurst(a, in_, 34, 0.5f, 2.4f, 2.4f, 5.4f, 0.25f);
                QcShake(in_, 0.24f, 0.18f);
            });
            a.In(0.50f, () => QbSoundAt("QcOut", a.home, 1f));
            a.In(C.Drawn, () =>
            {
                Vector3 in_ = a.At(0.27f, 0f, 0f);
                SparkBurst(in_ + Vector3.up * 0.1f, 8, QueenLightOf(by), Vector3.up, 40f, 2f, 5f, 0.35f, 0.05f);
                RealThud(in_, 0.5f, 1, 0.18f, 6);
            });
            a.In(0.70f, () => QcSay(1));
            a.In(C.Rests - 0.01f, () =>
            {
                Vector3 tip = a.Tip;
                a.jolt = 0.25f;
                QbSoundAt("QcTip", tip, 1f);
                RealThud(Kit.FloorUnder(tip + Vector3.up * 0.5f, 2f), 0.4f, 1, 0.16f, 3);
            });
        }

        void QcLaneShow(QcShow a)
        {
            QbSoundAt("QbCarpetOut", a.home, 0.9f, 1.15f);
            a.In(0.02f, () => QbSoundAt("QcHeft", a.home, 1f));
            a.In(0.185f, () =>
            {
                // Its point stops dead on them.
                a.glow = 1.3f;
                QbPing(a.Tip, QueenLightOf(a.by), 0.9f, 0.16f, 2.2f);
                QbSoundAt("QcPoint", a.Tip, 1f);
            });
            for (int i = 1; i <= 4; i++)
            {
                float l = a.far * i / 4f;
                a.In(0.07f * i, () =>
                {
                    if (a.lane == null) return;
                    foreach (float side in new[] { -1.7f, 1.7f }) QcPaperBurst(a, a.lane.On(l, side), 5, 0.2f, 1.2f, 1.6f, 3.4f, 0.2f);
                });
            }
        }

        void QcDashShow(QcShow a)
        {
            var by = a.by;
            QbSoundAt("QcDash", a.home, 1f);
            a.glow = 1.6f;
            a.struck = false;
            RealThud(a.home, 1.3f, 2, 0.32f, 6);
            QcWave(a.home, Vector3.up, 1.8f, 0.14f, QueenGoldOf(by), 0.9f);
            QcShake(a.home, 0.30f, 0.20f);
            for (int i = 0; i < 6; i++)
            {
                float t = 0.03f + 0.030f * i;
                a.In(t, () =>
                {
                    Vector3 at = a.At(0f, 0f, a.far * C.DashAt(t));
                    QcPaperBurst(a, at, 12, 1.4f, 4.2f, 2.0f, 5.5f, 1.2f);
                });
            }
            a.In(C.DashTime, () =>
            {
                Vector3 front = a.At(0f, 0f, a.far + 0.9f);
                QbSoundAt("QcBrake", front, 1f);
                RealThud(front, 1.7f, 3, 0.36f, 9);
                QcPaperBurst(a, front, 60, 0.8f, 4.4f, 2.5f, 6.5f, 0.8f);
                QcShake(front, 0.42f, 0.26f);
            });
            for (int i = 0; i < 3; i++)
            {
                int k = i;
                a.In(0.84f + 0.07f * i, () =>
                {
                    if (a.cuts <= k) return;
                    Vector3 heap = a.At(0.6f * (k - 1), 0f, a.far + 1.9f);
                    QbSoundAt("QcFlop", heap, 1f - 0.15f * k, 0.9f + 0.1f * k);
                    RealThud(heap, 0.8f, 1, 0.24f, 2);
                });
            }
        }

        // 2

        void QcTurnShow(QcShow a)
        {
            a.In(0.03f, () => QcSay(2));
            QbSoundAt("QbGlint", a.home, 0.7f, 0.9f);
            a.In(0.10f, () => QbSoundAt("QcTurn", a.home, 1f));
            foreach (float at in new[] { C.HeaveOne, C.HeaveTwo })
            {
                bool one = at < C.HeaveTwo;
                a.In(at, () =>
                {
                    QbSoundAt(one ? "QcHeft2" : "QcStrain", a.home, 1f);
                    a.jolt = 0.4f;
                    for (int i = -1; i <= 1; i++) if (a.board != null) RealThud(a.board.Mid + a.board.Turn * new Vector3(i * 2.4f, 0.05f, -C.Half), one ? 0.4f : 0.6f, 1, 0.35f, one ? 2 : 4);
                });
            }
            // (No: down it goes again.)
            a.In(C.HeaveOne + 0.28f, () => { if (a.board != null) QbSoundAt("QcTip", a.board.NearEdge(0f), 1f, 0.7f); });
        }

        void QcHeaveShow(QcShow a)
        {
            var by = a.by;
            var board = a.board;
            Vector3 mid = board.Mid;
            QbSoundAt("QcHeave", mid, 1f);
            a.In(0.001f, () =>
            {
                // All along the crack it bursts out, gold; and what she swept together flies up in rags.
                Quaternion turn = board.Turn;
                for (int i = -3; i <= 3; i++)
                {
                    Vector3 p = mid + turn * new Vector3(i * 1.15f, 0.1f, -C.Half);
                    if (Mathf.Abs(i) > 1) RealThud(p, 1.0f, 1, 0.34f, 4);   // (not before her: her throw is to be seen)
                    for (int k = 0; k < 12; k++)
                        QcPaper(a, p + turn * new Vector3(Random.Range(-0.5f, 0.5f), 0.1f, 0f), turn * new Vector3(Random.Range(-1.2f, 1.2f), Random.Range(5f, 11f), Random.Range(-2.6f, 1.2f)), Random.Range(1.3f, 2.4f), mid.y);
                }
                QcRags(a, 110);
                QcWave(mid, board.Normal, C.Half + 1.6f, 0.20f, QueenGoldOf(by), 1.1f);
                QcShake(mid, 0.95f, 0.42f);
            });
            a.In(QueenMoves.LetGo, () =>
            {
                QcToss(a);
                a.glow = 1.5f;
                QbSoundAt("QcToss", a.grip, 1f);
            });
            a.In(0.43f, () =>
            {
                QbSoundAt("QcFlat", mid, 1f);
                for (int i = 0; i < 4; i++) RealThud(mid + board.Turn * (Quaternion.Euler(0f, 90f * i, 0f) * new Vector3(0f, 0.05f, C.Half + 0.2f)), 1.8f, 2, 0.36f, 4);
                QcShake(mid, 0.40f, 0.24f);
            });
        }

        /// <summary>What of the red carpet lay on the board is torn up: rags of it, and gold paper.</summary>
        void QcRags(QcShow a, int n)
        {
            if (a.lane == null || a.board == null) return;
            var torn = a.lane.Tear(a.board);
            n = Mathf.Min(n, torn.Count * 2);
            for (int i = 0; i < n; i++)
            {
                Vector3 p = torn[Random.Range(0, torn.Count)] + Random.insideUnitSphere * 0.2f + Vector3.up * Random.Range(0.1f, 0.6f);
                Vector3 v = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f) * Vector3.forward * Random.Range(0.3f, 3.2f) + Vector3.up * Random.Range(4f, 9.5f);
                if ((i & 1) == 0) a.Paper(this).Add(p, v, new Color(Random.Range(0.55f, 0.8f), 0.03f, 0.07f), Random.Range(0.11f, 0.24f), Random.Range(1.3f, 2.3f), 1.5f, 6f, Random.Range(0.6f, 1f), a.home.y);
                else QcPaper(a, p, v, Random.Range(1.4f, 2.4f), a.home.y);
            }
        }

        // 3

        void QcWingsShow(QcShow a)
        {
            QcSay(3);
            a.In(0.02f, () => QbSoundAt("QcWings", a.board.Mid, 1f, 1.15f));
        }

        void QcShutShow(QcShow a)
        {
            var by = a.by;
            var board = a.board;
            a.In(C.Snap, () =>
            {
                Vector3 up = board.Normal, mid = board.Mid, top = mid + up * C.Half;
                a.Stop(C.HoldClap, 1.3f);
                QbSoundAt("QcClap", mid + up, 1f);
                RealFlash(a.fig != null ? a.fig.Feet + Vector3.up * 0.7f : mid, 0.7f);
                QcShake(mid, 1.0f, 0.42f);
                a.In(0.001f, () =>
                {
                    // Out at the top it comes, like dust out of a book.
                    Vector3 along = board.Turn * Vector3.forward;
                    for (int i = -4; i <= 4; i++)
                    {
                        Vector3 p = top + along * (i * 0.8f);
                        RealPuff(p, ToneDust, 2, 0.5f, 0.7f, 0.4f, 1.4f, Vector3.up * 1.2f);
                        for (int k = 0; k < 13; k++)
                            QcPaper(a, p, along * Random.Range(-1.6f, 1.6f) + board.Turn * Vector3.right * Random.Range(-3.2f, 3.2f) + up * Random.Range(2.5f, 8.5f), Random.Range(1.4f, 2.6f), mid.y, 1.1f);
                    }
                    for (int s = -1; s <= 1; s += 2)
                        for (int i = -1; i <= 1; i++) RealThud(mid + board.Turn * new Vector3(s * 0.8f, 0.05f, i * 2.3f), 1.9f, 2, 0.38f, 3);
                    QcWave(top, up, 3.2f, 0.18f, QueenGoldOf(by), 1.2f);
                    QcWave(mid, up, C.Half + 2f, 0.22f, QueenLightOf(by), 0.8f);
                });
            });
            a.In(C.Snap + C.Stay + 0.02f, () => QbSoundAt("QcOpen", board.Mid, 1f));
        }

        // 4

        void QcCrownShow(QcShow a)
        {
            var by = a.by;
            var crown = a.crown;
            a.sky = a.fig != null ? 3 : 0;
            a.skyT = 0f;
            a.skyFrom = a.grip;
            a.skyTurn = a.blade;
            a.skySpin = a.heading;
            a.glow = 1.6f;
            a.In(0.02f, () => QcSay(4));
            a.In(0.06f, () => QbSoundAt("QcCrownRise", crown.Mid, 1f));
            for (int k = 0; k < 8; k++)
            {
                int n = k;
                a.In(0.13f + 0.046f * k, () =>
                {
                    Vector3 p = crown.Mid + crown.Way(n) * Vector3.forward * C.CrownRound + Vector3.up * (C.CrownHigh + 0.6f);
                    QbSoundAt("QcLeaf", crown.Mid, 0.9f, 0.9f + 0.11f * n);
                    SparkBurst(p, 7, QueenGoldOf(by), Vector3.up, 180f, 0.8f, 2.6f, 0.45f, 0.06f);
                    for (int i = 0; i < 4; i++) QcPaper(a, p, Random.insideUnitSphere * 1.6f, Random.Range(1.2f, 2f), crown.Mid.y);
                });
            }
            a.In(0.62f, () => { QbPing(crown.Mid + Vector3.up * (C.CrownHigh + 1f), QueenLightOf(by), 6.5f, 0.3f, 1.6f); a.glow = 1.2f; });
            a.In(C.HaulFrom, () => { QbSoundAt("QcHaul", a.home, 1f); a.jolt = 0.4f; });
        }

        void QcCrownFallShow(QcShow a)
        {
            QbSoundAt("QcCrownDrop", a.crown.Mid, 1f);
            for (int i = 0; i < 26; i++)
            {
                Vector3 way = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f) * Vector3.forward;
                QcPaper(a, a.crown.Mid + way * C.CrownRound + Vector3.up * Random.Range(2f, 5.5f), Vector3.up * Random.Range(-3f, 1f) + way * Random.Range(0f, 1.5f), Random.Range(1.2f, 2.2f), a.crown.Mid.y);
            }
        }

        void QcCrownLandShow(QcShow a, Vector3 at)
        {
            var by = a.by;
            Vector3 up = a.board != null ? a.board.Normal : Vector3.up;
            QbSoundAt("QcCrownLand", at, 1f);
            RealFlash(at + Vector3.up * 0.5f, 0.8f);
            QcShake(at, 1.15f, 0.5f);
            a.In(0.001f, () =>
            {
                for (int k = 0; k < 16; k++)
                {
                    Vector3 way = T.Way(a.heading + 22.5f * k), p = at + way * (C.CrownRound + 0.25f);
                    if ((k & 1) == 0) RealThud(p, 1.9f, 1, 0.42f, 4);
                    for (int i = 0; i < 6; i++) QcPaper(a, p + up * 0.1f, way * Random.Range(1f, 5f) + Vector3.up * Random.Range(1.5f, 5.5f) + Random.insideUnitSphere, Random.Range(1.4f, 2.4f), at.y);
                }
                QcWave(at, up, C.CrownRound + 2.4f, 0.24f, QueenGoldOf(by), 1.2f);
                QcWave(at, up, C.CrownRound, 0.16f, QueenLightOf(by), 0.9f);
            });
            // It rocks like a dropped coin, quicker and quicker, and lies still.
            float[] knocks = { 0.17f, 0.30f, 0.40f, 0.48f, 0.545f, 0.60f, 0.645f };
            for (int i = 0; i < knocks.Length; i++)
            {
                int n = i;
                a.In(knocks[i], () =>
                {
                    C.Rocks(knocks[n], out float way);
                    Vector3 p = at + a.Field * Quaternion.Euler(0f, way, 0f) * Vector3.forward * C.CrownRound;
                    QbSoundAt("QcRattle", p, 0.95f * Mathf.Pow(0.8f, n), 0.85f + 0.07f * n);
                    if (n < 4) RealThud(p, 0.7f, 1, 0.24f, 2);
                });
            }
        }

        // 5

        void QcCrouchShow(QcShow a)
        {
            var by = a.by;
            var star = a.star;
            for (int i = 0; i < C.Beats.Length; i++)
            {
                int n = i;
                float loud = (n + 1f) / C.Beats.Length;
                a.In(C.Beats[i], () =>
                {
                    // One more carpet with every beat of the drum; it comes from under the crown, and that rings.
                    int k = QcStar.WayOf(n);
                    QbSoundAt("QcDrum", a.home, Mathf.Lerp(0.6f, 1f, loud), Mathf.Lerp(0.88f, 1.12f, loud));
                    a.jolt = 0.25f + 0.35f * loud;
                    a.glow = Mathf.Max(a.glow, loud);
                    QcShake(a.home, 0.05f + 0.13f * loud, 0.12f);
                    QcWave(a.At(0f, 0f, 0f), Vector3.up, 0.9f + 0.9f * loud, 0.12f, QueenGoldOf(by), 0.5f + 0.4f * loud);
                    a.In(0.06f, () => { if (a.crown != null) QbSoundAt("QcRattle", star.On(k, C.CrownRound), 0.35f * loud, 1.1f + 0.05f * n); });
                    a.In(C.BeatRun * 0.7f, () => QcPaperBurst(a, star.On(k, C.MateRound - 0.3f), 9, 0.3f, 1.8f, 1.6f, 4.2f, 0.3f));
                });
            }
            // Not a sound; and into it her last word.
            a.In(C.Beats[C.Beats.Length - 1] + 0.10f, () => { QbCutSound(0.12f); QcSay(5); });
        }

        void QcLeapShow(QcShow a)
        {
            var by = a.by;
            QbSoundAt("QcLeap", a.home, 1f);
            RealThud(a.home, 1.6f, 3, 0.36f, 8);
            QcPaperBurst(a, a.home, 34, 0.6f, 3.0f, 1.5f, 5f, 0.4f);
            QcWave(a.home, Vector3.up, 2.2f, 0.16f, QueenGoldOf(by), 0.9f);
            QcShake(a.home, 0.45f, 0.22f);
            if (a.crown != null)
            {
                // All in the crown jumps as she stamps off.
                Vector3 mid = a.crown.Mid;
                QbSoundAt("QcRattle", mid, 1f, 0.8f);
                for (int k = 0; k < 8; k++) RealThud(mid + a.crown.Way(k) * Vector3.forward * C.CrownRound, 0.8f, 1, 0.28f, 2);
                QcPaperBurst(a, mid, 40, 0.3f, 1.4f, 4f, 7f, 2.2f);
            }
            a.In(C.CatchAt, () =>
            {
                // At the very top it is in her hands, and shines.
                a.glow = 2.6f;
                QbSoundAt("QcCatch", a.skyTo, 1f);
                RealFlash(a.skyTo, 0.9f);
                QbPing(a.skyTo, QueenLightOf(by), 2.6f, 0.20f, 2.8f);
                QbPing(a.skyTo, QueenGoldOf(by), 7f, 0.26f, 1.3f);
                SparkBurst(a.skyTo, 30, QueenGoldOf(by), Vector3.up, 180f, 2f, 7f, 0.5f, 0.06f);
            });
            a.In(C.LeapDown - 0.02f, () => QbSoundAt("QcDive", a.skyTo, 1f));
        }

        void QcStrikeShow(QcShow a, Vector3 at)
        {
            var by = a.by;
            QbSoundAt("QcPlant", at, 1f);
            RealFlash(at + Vector3.up * 0.4f, 1f);
            a.glow = 2.6f;
            a.In(0.001f, () =>
            {
                a.struckT = 0f;
                a.glow = 3f;
                Vector3 up = a.board != null ? a.board.Normal : Vector3.up;
                Quaternion turn = C.BoardTurn(a.Dir, up);
                QbSoundAt("QcBurst", at, 1f);
                QbSoundAt("QbCrash", at, 0.9f, 0.85f);
                QbSoundAt("QbPopper", at, 0.9f, 0.9f);
                QbSoundAt("QbCarpetShake", at, 0.9f);
                RealFlash(at + Vector3.up * 1.4f, 2.2f);
                QbPing(at + Vector3.up * 1.2f, QueenLightOf(by), 13f, 0.34f, 2.0f);
                QcCrownBurst(a, at, turn);
                a.crown?.Gild();
                if (a.board != null)
                {
                    QcShatter(a.board, at);
                    a.board.Destroy();
                    a.board = null;
                }
                RealThud(at, 5.4f, 6, 0.8f, 26);
                QcWave(at, up, C.MateRound + 1.2f, 0.34f, QueenGoldOf(by), 1.3f);
                QcWave(at, up, C.MateRound * 0.7f, 0.24f, QueenLightOf(by), 1.1f);
                for (int k = 0; k < 8; k++)
                {
                    // Down each of the eight ways it runs out, throwing up gold and crowns, and at the end of each a fountain goes up.
                    Vector3 way = T.Way(a.heading + 45f * k);
                    int ray = k;
                    for (int i = 1; i <= 4; i++)
                    {
                        float far = 1.5f * i;
                        int n = k * 4 + i;
                        QcLater(a, 0.035f * far, () =>
                        {
                            Vector3 p = at + way * far;
                            for (int c = 0; c < 12; c++)
                                QcPaper(a, p + Random.insideUnitSphere * 0.3f, way * Random.Range(1.5f, 7.5f) + Vector3.up * Random.Range(3f, 9.5f) + Random.insideUnitSphere * 1.6f, Random.Range(1.5f, 2.9f), at.y, 1.2f);
                            if ((n & 1) == 0) QbCrownToss(p + Vector3.up * 0.2f, way * Random.Range(1.5f, 4.5f) + Vector3.up * Random.Range(5f, 8.5f), 0f, Random.Range(0.9f, 1.3f));
                        });
                    }
                    for (int i = 0; i < 6; i++)
                        QcLater(a, 0.24f + 0.045f * i, () =>
                        {
                            if (a.star == null) return;
                            Vector3 p = a.star.On(ray, C.MateRound - 0.5f);
                            for (int c = 0; c < 9; c++)
                                QcPaper(a, p + Random.insideUnitSphere * 0.15f, Vector3.up * Random.Range(7f, 13f) + Random.insideUnitSphere * 1.5f, Random.Range(1.7f, 2.9f), p.y, 1.25f);
                            SparkBurst(p, 3, QueenGoldOf(by), Vector3.up, 16f, 6f, 12f, 0.6f, 0.07f);
                        });
                }
                QcShake(at, 1.7f, 0.85f);
                // The crown's points come down on their backs, all at once.
                QcLater(a, C.PetalDown, () =>
                {
                    QbSoundAt("QcPetals", at, 1f);
                    for (int k = 0; k < 8; k++) RealThud(at + T.Way(a.heading + 45f * k) * (C.CrownRound + 1.5f), 1.5f, 1, 0.42f, 3);
                    QcShake(at, 0.7f, 0.35f);
                });
                // And over all of it the feast: gold goes off in the sky, trumpets.
                QcLater(a, 0.52f, () => QbSoundAt("QbFanfare", at, 1f));
                for (int i = 0; i < 6; i++)
                {
                    int n = i;
                    QcLater(a, 0.55f + 0.15f * i, () =>
                    {
                        Vector3 p = at + Quaternion.Euler(0f, a.heading + 135f * n, 0f) * Vector3.forward * Random.Range(1.8f, 3.6f) + Vector3.up * Random.Range(4.6f, 6.6f);
                        QbSoundAt("QbPopper", p, 0.7f, Random.Range(0.8f, 1.15f));
                        QbPing(p, QueenGoldOf(by), 2.6f, 0.24f, 1.8f);
                        SparkBurst(p, 34, (n & 1) == 0 ? QueenGoldOf(by) : QueenLightOf(by), Vector3.up, 180f, 3f, 7f, 0.8f, 0.07f);
                        for (int c = 0; c < 26; c++) QcPaper(a, p, Random.onUnitSphere * Random.Range(1f, 5.5f), Random.Range(1.8f, 3f), at.y, 1.1f);
                    });
                }
            });
            a.In(C.LastRest - 0.35f, () => QbSoundAt("QbSink", at, 0.35f));
        }

        /// <summary>That much later, whatever she does meanwhile (the last blow's feast goes on when she walks off).</summary>
        void QcLater(QcShow a, float delay, Action act)
        {
            if (kit == null) return;
            kit.Run(Mathf.Max(0.001f, delay), (fx, d) => true).end = () =>
            {
                if (kit != null && root != null && !hush) act();
            };
        }
    }
}
