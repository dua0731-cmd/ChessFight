using System.Collections.Generic;
using ChessFight.Network;
using ChessFight.Game;
using ChessFight.Gameplay;
using ChessFight.VFX;
using UnityEngine;
using Random = UnityEngine.Random;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// 체크메이트 일섬 (R1030, 2027-01-01; Sword Fight's queen only - Pawn Rush keeps 여왕 강림), drawn after the user's plan
    /// ("체크, 체크, 메이트로 세 번 나눠 베고, 칼을 거둘 때 한꺼번에 터져"): bright gold, a gilded sword, gold dust, a dark like black silk.
    /// <list type="bullet">
    /// <item>she sinks low, the sword drawn back; only her crown and the blade shine - no hologram;</item>
    /// <item>the aim is a groove her sword's point cuts into the board, embers rising along it until she goes - no line of light;</item>
    /// <item>each cut: she is gone, and stands at the groove's far end; gold afterimages and a gash stay on the way, each bigger
    /// than the last, and none of them closes before the end;</item>
    /// <item>whoever was cut carries the cuts on the body, turned to whoever looks: one, two, three, to be counted from afar;</item>
    /// <item>while she puts the sword back nothing moves but gold dust;</item>
    /// <item>then every cut opens at once as a thick crescent, on the board and on the bodies, and the night falls in pieces along
    /// the three.</item>
    /// </list>
    /// No moon and no L of squares: those are 달빛 행마's. Only the picture; the rules are RagdollPawn.CheckmateCut.cs, whose
    /// moments these are: DriveWarn the groove, DriveLine a cut, UltStrike (size 0) one more cut in someone, UltStrike (size 1)
    /// someone thrown, DriveLand the sword home.
    /// </summary>
    public partial class PawnRushSkillFx
    {
        static bool CkSkill(UltShow u) => u != null && u.skill == PawnRushSkillIds.CheckmateCut;
        bool CkSword(UltShow u) => SwordLook && CkSkill(u);

        static BreakInk breakQueen;
        /// <summary>The queen: bright gold over black silk (#E4B454, #E4CC54; her skills').</summary>
        static BreakInk BreakQueen => breakQueen ??= new BreakInk
        {
            edge = BreakTimes(Color.Lerp(new Color(0.894f, 0.706f, 0.329f), new Color(1f, 0.74f, 0.27f), 0.55f), 1.45f),
            lip = BreakTimes(Color.Lerp(new Color(0.894f, 0.800f, 0.329f), Color.white, 0.34f), 1.6f), deep = new Color(0.085f, 0.062f, 0.018f), warm = 0.55f,
            spark = new Color(1f, 0.88f, 0.56f), ember = new Color(1f, 0.70f, 0.24f), mote = new Color(0.92f, 0.76f, 0.35f), key = new Color(1f, 0.90f, 0.68f),
        };

        static BreakInk ckSilkInk;

        /// <summary>Her silk: black cloth, its hem alone gold.</summary>
        static BreakInk CkSilkInk => ckSilkInk ??= new BreakInk
        {
            edge = BreakTimes(BreakQueen.edge, 0.62f), lip = BreakTimes(BreakQueen.edge, 0.10f), deep = new Color(0.010f, 0.008f, 0.006f), warm = 0.2f,
            spark = BreakQueen.spark, ember = BreakQueen.ember, mote = BreakQueen.mote, key = BreakQueen.key,
        };

        /// <summary>One of her cuts: where it goes, the groove drawn for it, the gash left by it.</summary>
        sealed class CkPath
        {
            public Vector3 a, b, dir;
            public float longs, born, cutAt = -1f;
            public int turn;
            public BreakTrail groove, gash;
            public readonly List<BreakBlow> blows = new List<BreakBlow>();
        }

        /// <summary>The cuts in one piece.</summary>
        sealed class CkMark
        {
            public RagdollPawn who;
            public float openAt = -1f, goneAt = -1f;
            public Vector3 way;
            public readonly List<(BreakPart part, float born, float tilt)> cuts = new List<(BreakPart, float, float)>();
        }

        sealed class CkFx
        {
            public readonly List<CkPath> paths = new List<CkPath>();
            public readonly List<CkMark> marks = new List<CkMark>();
            public readonly List<BreakRibbon> silk = new List<BreakRibbon>();
            /// <summary>Where her back was a moment ago (w: when), for the silk that hangs off it.</summary>
            public readonly List<Vector4> back = new List<Vector4>();
            public KwArm arm;
            public BreakTrail aim;
            public bool armLooked, came;
            public float low, crown, awayUntil = -1f, dashAt = -1f, stillAt = -1f, mateAt = -1f, overAt = -1f, dust, gleamAt = -10f, silkOn, stretchAt = -10f;
            public int cut = -1, stage = -1;
        }

        static int CkStageOf(UltShow u) => u != null && u.by != null && u.Playing ? u.by.CmStageNow : -1;
        /// <summary>The held breath between the last cut and the sword home: gold dust and nothing else.</summary>
        static bool CkStill(UltShow u) => CkSkill(u) && CkStageOf(u) == RagdollPawn.CmStill;
        /// <summary>She is on her way along a cut: not to be seen.</summary>
        bool CkAway(UltShow u) => u != null && u.state is CkFx f && Clock < f.awayUntil;

        // ---------------------------------------------------------------- the key

        void CkCast(UltShow u)
        {
            var f = new CkFx();
            u.state = f;
            if (!SwordLook) return;
            BreakBuild();
            var by = u.by;
            if (by == null) return;
            for (int i = 0; i < 4; i++) f.silk.Add(new BreakRibbon(this, CkSilkInk, "silk", matBreakRibbon));
            float level = SwordCueLevel(u);
            CkSound(CkSnd.Cast, 0.75f * level);
            // All of it by itself, frame by frame, until the last of it has gone (the show itself may be over before).
            anims.Add(new Ongoing((age, dt) =>
            {
                if (f.overAt < 0f && (u.gone || by == null || u.cut || (!u.Playing && f.mateAt < 0f))) CkOver(f);
                if (by != null) CkSilk(u, f, by, dt);
                CkMarks(u, f);
                bool done = f.overAt >= 0f && Clock - f.overAt > 1.6f;
                return !done;
            }, () => CkFree(f)) { tick = UltTick.Show });
        }

        /// <summary>Over: the grooves and the gashes close, what hangs in the air goes.</summary>
        void CkOver(CkFx f)
        {
            if (f == null || f.overAt >= 0f) return;
            f.overAt = Clock;
            foreach (var p in f.paths)
            {
                CkTrailEnd(p.groove, 0.5f);
                CkTrailEnd(p.gash, 1.1f);
                foreach (var w in p.blows) w.hold = Mathf.Min(w.hold, Clock - w.born + (f.mateAt >= 0f ? 0.5f : 0f));
            }
            CkTrailEnd(f.aim, 0f);
            f.aim = null;
            foreach (var m in f.marks) if (m.openAt < 0f && m.goneAt < 0f) m.goneAt = Clock;
        }

        void CkTrailEnd(BreakTrail t, float more)
        {
            if (t == null || t.done) return;
            t.done = true;
            if (t.line.Count > 0) t.life = Clock - t.line[0].w + more;
        }

        void CkFree(CkFx f)
        {
            if (f == null) return;
            f.arm?.Free();
            f.arm = null;
            foreach (var s in f.silk) s.Free();
            f.silk.Clear();
            foreach (var m in f.marks) foreach (var c in m.cuts) c.part.Free();
            f.marks.Clear();
        }

        // ---------------------------------------------------------------- her, each frame

        /// <summary>Where her hand, her blade and her shoulders are at each beat: hand yaw, hand pitch, blade yaw, blade pitch, twist
        /// (degrees round her from her front to her right, and up). 0-2 drawn back for each cut, 3-5 after it, 6 the sword home.</summary>
        static readonly float[][] CkPoses =
        {
            new[] { 128f, -16f, 184f, 4f, 34f }, new[] { -52f, -4f, -146f, 6f, -40f }, new[] { 96f, 34f, 190f, 26f, 30f },
            new[] { -30f, 4f, -86f, 6f, -44f }, new[] { 84f, 2f, 112f, 8f, 40f }, new[] { 16f, -20f, 6f, -14f, -22f },
            new[] { -40f, -26f, -172f, -18f, -12f },
        };

        static void CkBlend(float[] into, float[] a, float[] b, float k)
        {
            for (int i = 0; i < into.Length; i++) into[i] = Mathf.Lerp(a[i], b[i], k);
        }

        readonly float[] ckPose = new float[5];

        void CkStep(UltShow u, float dt, Camera cam)
        {
            if (!(u.state is CkFx f) || u.by == null || !CkSword(u)) return;
            var by = u.by;
            var s = Params;
            int stage = CkStageOf(u);
            if (stage != f.stage)
            {
                if (stage == RagdollPawn.CmStill) { f.stillAt = Clock; f.gleamAt = Clock; }
                if (stage == RagdollPawn.CmAim) f.gleamAt = Clock;
                f.stage = stage;
            }
            bool away = Clock < f.awayUntil;
            if (away)
            {
                WantGone(by);
                return;
            }
            if (f.awayUntil >= 0f && !f.came)
            {
                f.came = true;
                CkCome(u, f);
            }
            if (f.arm == null && !f.armLooked)
            {
                f.armLooked = true;
                f.arm = KwArmMake(by);
                if (f.arm != null) f.arm.ink = BreakQueen;
            }
            float since = f.dashAt >= 0f ? Clock - f.awayUntil : -1f;   // after the last cut
            bool ready = stage == RagdollPawn.CmLow || stage == RagdollPawn.CmAim || stage == RagdollPawn.CmWarn || stage == RagdollPawn.CmDash;
            float low = ready ? 1f : 0f;
            if (stage == RagdollPawn.CmStill) low = 1f - 0.75f * Smooth01((Clock - f.stillAt) / 0.32f);
            f.low = Mathf.MoveTowards(f.low, low, dt / 0.24f);
            float k = Smooth01(f.low);

            // The pose: drawn back for the next cut; after one, the end of its swing first; at the last, the sword home.
            int next = Mathf.Clamp(by.CmCutsNow, 0, 2);
            if (stage == RagdollPawn.CmStill && next == by.CmCutsNow)
                CkBlend(ckPose, CkPoses[next], CkPoses[6], BreakEase(Mathf.Clamp01((Clock - f.stillAt) / 0.30f)));   // (fewer than three: from the aim)
            else if (f.cut < 2 && f.mateAt >= 0f) System.Array.Copy(CkPoses[6], ckPose, 5);
            else if (f.cut < 0) System.Array.Copy(CkPoses[0], ckPose, 5);
            else
            {
                var after = CkPoses[3 + Mathf.Clamp(f.cut, 0, 2)];
                if (f.cut >= 2 || !ready) CkBlend(ckPose, after, CkPoses[6], BreakEase(Mathf.Clamp01((since - 0.10f) / 0.26f)));
                else CkBlend(ckPose, after, CkPoses[next], Smooth01((since - 0.10f) / 0.24f));
            }
            float strain = stage == RagdollPawn.CmWarn ? Mathf.Sin(Clock * 70f) * 1.1f : 0f, twist = ckPose[4] + strain;
            Vector3 front = Flat(by.Facing).sqrMagnitude > 1e-4f ? Flat(by.Facing).normalized : Vector3.forward, right = new Vector3(front.z, 0f, -front.x);
            float lean = Mathf.Lerp(3f, 21f, k) * (f.cut >= 2 && !ready ? 0.5f : 1f);
            bool shown = stage >= 0 || f.mateAt >= 0f && Clock - f.mateAt < 0.7f;
            if (shown)
            {
                float on = stage >= 0 ? 1f : 1f - Smooth01((Clock - f.mateAt - 0.25f) / 0.45f);
                WantPose(by, Quaternion.AngleAxis(lean * on, right) * Quaternion.AngleAxis(twist * on, Vector3.up), false);
                float squash = 0.15f * k * on;
                WantStretch(by, new Vector3(1f + squash * 0.35f, 1f - squash, 1f + squash * 0.35f));
            }
            // Only her crown and the blade shine.
            float want = stage < 0 ? 0f : stage == RagdollPawn.CmStill ? 0.35f : stage == RagdollPawn.CmWarn ? 1.35f : 0.85f + 0.15f * next;
            f.crown = Mathf.MoveTowards(f.crown, want, dt * (want > f.crown ? 3.4f : 2.2f));
            if (f.crown > 0.01f && shown) WantSeams(by, f.crown * (0.92f + 0.08f * Mathf.Sin(Clock * 6f)), 0f, 0f, BreakQueen, true);
            if (f.arm != null)
            {
                var a = f.arm;
                a.on = Mathf.MoveTowards(a.on, shown ? 1f : 0f, dt / 0.16f);
                a.handYaw = ckPose[0]; a.handPitch = ckPose[1]; a.bladeYaw = ckPose[2]; a.bladePitch = ckPose[3]; a.drag = 0f;
                a.glow = f.crown * 0.9f + (since >= 0f ? 1.1f * Mathf.Exp(-since / 0.16f) : 0f);
                a.gleam = Clock - f.gleamAt < 0.45f ? (Clock - f.gleamAt) / 0.45f : -1f;
                if (shown && a.on > 0.01f) WantArm(by, a);
                else if (a.sword != null && a.sword.gameObject.activeSelf) a.sword.gameObject.SetActive(false);
            }
            CkAim(u, f, s, stage, cam);

            // The held breath: gold dust sinking round her and over the cuts, and nothing else.
            if (stage == RagdollPawn.CmStill)
            {
                f.dust += dt * 70f;
                while (f.dust >= 1f)
                {
                    f.dust -= 1f;
                    var p = f.paths.Count > 0 && Random.value < 0.6f ? f.paths[Random.Range(0, f.paths.Count)] : null;
                    Vector3 at = p != null ? p.a + p.dir * (Random.value * p.longs) + Vector3.up * Random.Range(0.2f, 1.9f)
                        : FloorUnder(by) + new Vector3(Random.Range(-1.6f, 1.6f), Random.Range(0.3f, 2.4f), Random.Range(-1.6f, 1.6f));
                    motes.Emit(at + Random.insideUnitSphere * 0.35f, new Vector3(Random.Range(-0.12f, 0.12f), Random.Range(-0.45f, -0.12f), Random.Range(-0.12f, 0.12f)),
                        Random.Range(0.018f, 0.040f), Random.Range(0.8f, 1.5f), Tint(SwordSide(by, Random.value < 0.4f ? BreakQueen.spark : BreakQueen.mote), Random.value * 0.2f));
                }
            }
        }

        /// <summary>On her own screen while she aims: the scratch her sword's point would cut, as far as it would go.</summary>
        void CkAim(UltShow u, CkFx f, PawnRushSkillParams s, int stage, Camera cam)
        {
            bool on = stage == RagdollPawn.CmAim && s != null && cam != null && Viewer == u.by;
            if (!on)
            {
                if (f.aim != null) { CkTrailEnd(f.aim, 0f); f.aim.line.Clear(); f.aim = null; }
                return;
            }
            var b = BreakOf(u);
            Vector3 from = FloorUnder(u.by), way = Flat(cam.transform.forward);
            if (b == null || way.sqrMagnitude < 1e-4f) return;
            way.Normalize();
            from.y = b.y;
            Vector3 to = RagdollPawn.CmEnd(s, from, way);
            if (f.aim == null) f.aim = BreakTrailMake(BreakQueen, b.y + 0.028f, 0.115f, 30f, 1.15f, 0.9f);   // (wide and bright: she aims every cut by it)
            var line = f.aim.line;
            line.Clear();
            float longs = Flat(to - from).magnitude;
            for (float d = 0.55f; d < longs; d += 0.22f)
                line.Add(new Vector4(from.x + way.x * d, from.z + way.z * d, d, Clock - 0.45f - 0.20f * Mathf.Sin(Clock * 9f - d * 2.4f)));
        }

        // ---------------------------------------------------------------- the groove

        void CkWarnFx(UltShow u, SkillFxEvent e)
        {
            if (!(u.state is CkFx f)) return;
            var b = BreakOf(u);
            Vector3 a = e.at, to = e.normal;
            Vector3 dir = Flat(to - a);
            dir = dir.magnitude > 0.05f ? dir.normalized : Flat(e.dir).normalized;
            float y = b != null ? b.y : a.y;
            a.y = to.y = y;
            var p = new CkPath { a = a, b = to, dir = dir, longs = Flat(to - a).magnitude, born = Clock, turn = Mathf.Clamp(e.count, 0, 2) };
            f.paths.Add(p);
            int n = p.turn;
            float warn = Params != null ? Params.cmWarn : 0.3f, half = Params != null ? Params.cmHalf : 1.25f;
            p.groove = BreakTrailMake(BreakQueen, y + 0.027f, 0.085f + 0.015f * n, 40f, 1.15f, 2.2f);
            // (The board gives a little over the whole width of the cut: who stands on that is in it.)
            if (b != null) BreakStrike(b, a, half * 1.12f, 0.46f + 0.05f * n, 0.30f + 0.05f * n, warn + 0.1f, 0.35f, to);
            float front = 0f, embers = 0f, laid = 0f;
            const float draw = 0.13f;
            anims.Add(new Ongoing((age, dt) =>
            {
                if (f.overAt >= 0f || age > warn + 0.12f) return false;
                front = p.longs * BreakEase(Mathf.Clamp01(age / draw));
                while (laid <= front && laid <= p.longs)
                {
                    BreakTrailTo(p.groove, a + dir * laid, 0.01f);
                    if (Random.value < 0.35f)
                        sparks.Emit(a + dir * laid + Vector3.up * 0.04f, dir * Random.Range(2f, 6f) + Random.insideUnitSphere * 1.2f + Vector3.up * Random.Range(1f, 3f),
                            Random.Range(0.02f, 0.042f), Random.Range(0.2f, 0.45f), Tint(BreakSpark(u), 0.2f));
                    laid += 0.12f;
                }
                // Embers up out of it, as long as it waits for her.
                embers += dt * (95f + 45f * n);
                while (embers >= 1f)
                {
                    embers -= 1f;
                    Vector3 at = a + dir * (Random.value * front) + new Vector3(dir.z, 0f, -dir.x) * Random.Range(-0.09f, 0.09f) + Vector3.up * 0.03f;
                    motes.Emit(at, new Vector3(Random.Range(-0.35f, 0.35f), Random.Range(1.1f, 3.4f), Random.Range(-0.35f, 0.35f)), Random.Range(0.028f, 0.062f), Random.Range(0.4f, 0.85f),
                        Tint(BreakSpark(u, Random.value < 0.6f), Random.value * 0.25f));
                }
                return true;
            }) { tick = UltTick.Show });
            BreakChips(b, a + dir * (p.longs * 0.5f), 3 + n, dir * 2f, 2.2f);
            CkSound(CkSnd.Groove, (0.45f + 0.10f * n) * UltAudience(u, a), 1.12f - 0.08f * n);
        }

        // ---------------------------------------------------------------- a cut

        /// <summary>She goes: gone from the groove's start, at its end in cmDash s, and what that leaves.</summary>
        void CkLineFx(UltShow u, SkillFxEvent e)
        {
            if (!(u.state is CkFx f)) return;
            int n = Mathf.Clamp(e.count, 0, 2);
            CkPath p = null;
            foreach (var q in f.paths) if (q.turn == n) p = q;
            if (p == null)
            {
                // (Its groove never came: a moment lost on the way here.)
                CkWarnFx(u, e);
                p = f.paths[f.paths.Count - 1];
            }
            var by = u.by;
            var b = BreakOf(u);
            float dash = Params != null ? Params.cmDash : 0.15f, half = Params != null ? Params.cmHalf : 1.25f;
            p.cutAt = f.dashAt = Clock;
            f.awayUntil = Clock + dash + 0.02f;
            f.came = false;
            f.cut = n;
            f.stretchAt = Clock;
            float step = n * 0.5f;   // 0, 0.5, 1: each one bigger
            Vector3 mid = (p.a + p.b) * 0.5f, side = new Vector3(p.dir.z, 0f, -p.dir.x);

            // What she leaves standing on the way, in the order she passes: gold afterimages of her as she was, low and drawn back.
            if (by != null)
            {
                int copies = 3 + n;
                for (int i = 0; i < copies; i++) CkGhost(u, by, p, (i + 0.35f) / copies, dash * i / copies, 0.42f + 0.10f * i + 0.12f * n, 0.55f + 0.45f * (i + 1f) / copies);
                MoteBurst(ChestOf(by), 14 + 6 * n, BreakSpark(u), 0.5f, 0.6f, 1.6f, 0.9f, 0.05f);
                BreakDust(p.a, 8 + 4 * n, 0.4f, 3.4f, -p.dir, 0.7f);
            }

            // The gash: torn wide along the groove as she passes, and it stays open.
            CkTrailEnd(p.groove, dash);
            p.gash = BreakTrailMake(BreakQueen, p.a.y + 0.029f, 0.150f + 0.055f * n, 60f, 1.5f, 0.75f + 0.5f * step);
            p.gash.keep = 0.34f + 0.10f * n;   // (still live when the sword goes home)
            if (b != null)
            {
                p.blows.Add(BreakStrike(b, p.a, half * (0.62f + 0.12f * n), 1f, 0.62f + 0.19f * n, 30f, 1.1f, p.b));
                p.blows.Add(BreakStrike(b, p.a, half * (1.15f + 0.22f * n), 0.62f + 0.10f * n, 0.24f + 0.10f * n, 30f, 1.1f, p.b));
            }
            float laid = 0f, wood = 0f, puffs = 0f, next = 0f, cut = 0f;
            int boards = 5 + 3 * n, set = 0;
            float open = (2 - n) * 0.85f + 0.95f;   // (about until the end: the boards along it settle as it opens)
            anims.Add(new Ongoing((age, dt) =>
            {
                if (f.overAt >= 0f && age > dash) return false;
                float at = p.longs * Mathf.Clamp01(age / dash);
                while (laid <= at)
                {
                    BreakTrailTo(p.gash, p.a + p.dir * laid, 0.01f);
                    laid += 0.12f;
                }
                while (cut < at)
                {
                    sparks.Emit(p.a + p.dir * cut + Vector3.up * Random.Range(0.05f, 0.7f), p.dir * Random.Range(5f, 13f + 4f * n) + side * Random.Range(-3f, 3f) + Vector3.up * Random.Range(0.5f, 4f),
                        Random.Range(0.025f, 0.05f), Random.Range(0.25f, 0.55f), Tint(BreakSpark(u, Random.value < 0.4f), Random.value * 0.3f));
                    cut += 0.09f - 0.02f * n;
                }
                while (wood < at)
                {
                    BreakChips(b, p.a + p.dir * wood, 1, side * Random.Range(-2.5f, 2.5f) + p.dir * 2.5f, 3f + n);
                    wood += 0.55f - 0.12f * n;
                }
                while (puffs < at)
                {
                    BreakDust(p.a + p.dir * puffs, 1, 0.2f, 2.6f, side * Random.Range(-1f, 1f) + p.dir * 0.6f, 0.65f + 0.15f * n);
                    puffs += 0.34f - 0.06f * n;
                }
                while (set < boards && next <= at)
                {
                    float s = set % 2 == 0 ? 1f : -1f;
                    Vector3 where = p.a + p.dir * next + side * (s * Random.Range(0.30f, 0.52f + 0.10f * n));
                    BreakHeave(b, where, -side * s + p.dir * Random.Range(-0.35f, 0.35f), Random.Range(16f, 27f + 7f * n), Random.Range(0.55f, 0.8f + 0.12f * n), 0f, open + Random.value * 0.2f);
                    set++;
                    next = p.longs * (set + 0.2f) / boards;
                }
                return age < dash + 0.05f;
            }) { tick = UltTick.Show });
            // The blade itself going by: one thin crescent low over the way, gone again at once.
            CkMoon(p, 0.35f, 0.85f + 0.22f * n, 0.16f + 0.07f * n, 0.08f, 0.24f + 0.05f * n, n == 1 ? -58f : 58f, 0f);

            Flare(mid + Vector3.up * 1.1f, BreakQueen.key, 3f + 2f * n, 8f + 3f * n, 0.22f + 0.05f * n);
            float level = UltAudience(u, mid);
            CkSound(CkSnd.Dash, (0.62f + 0.12f * n) * level, 1.06f - 0.06f * n);
            CkSound(n >= 2 ? CkSnd.LastCut : CkSnd.Cut, (0.62f + 0.19f * n) * level, 1.05f - 0.07f * n, dash * 0.35f);
            if (n >= 1) QdSound(QdSnd.Lift, 0.5f * n * level, 0.9f, dash * 0.5f);
            var me = Viewer;
            float near = me == by ? 1f : me != null ? 0.75f * Mathf.Clamp01(1f - Vector3.Distance(me.Hips.position, mid) / 22f) : 0.5f;
            Shake((0.12f + 0.07f * n) * near, 0.25f + 0.08f * n);
            if (me != by || by == null) return;
            camKickAt = RealClock;
            camKickFov = 5f + 2.5f * n;
            camRollKick = (n == 1 ? -1f : 1f) * (1.6f + 0.6f * n);
        }

        /// <summary>One afterimage at <paramref name="f"/> (0..1) of the way, <paramref name="late"/> s from now: her as she stood drawn
        /// back, all gold rim, burning away.</summary>
        void CkGhost(UltShow u, RagdollPawn by, CkPath p, float f, float late, float life, float solid)
        {
            var mesh = GiantCopy(by, out Vector3 stood);
            if (mesh == null) return;
            Vector3 at = Vector3.Lerp(p.a, p.b, f);
            at.y = stood.y;
            bool shown = false;
            anims.Add(new Ongoing((age, dt) =>
            {
                if (age < late) return true;
                shown = true;
                var own = SwordOwn(by);
                try
                {
                    var fx = SwordVfx(by, "Queen", "Phantom", at, p.dir);
                    var phantom = fx != null ? fx.GetComponentInChildren<VfxPhantom>(true) : null;
                    if (phantom != null)
                    {
                        phantom.material = CkGhostGold(phantom.material);
                        phantom.Take(mesh, at, life / Mathf.Max(0.05f, phantom.life), solid);
                    }
                    else Destroy(mesh);
                }
                finally { SwordOwnEnd(own); }
                return false;
            }, () => { if (!shown && mesh != null) Destroy(mesh); }) { tick = UltTick.Show });
        }

        readonly Dictionary<Material, Material> ckGhosts = new Dictionary<Material, Material>();

        /// <summary>The afterimage's own material with a body of the rim's colour (the skills' is near black: at night only its rim
        /// would be seen). One for each it is given: a foe's is red on the other side's screens.</summary>
        Material CkGhostGold(Material from)
        {
            if (from == null) return null;
            if (ckGhosts.TryGetValue(from, out var made) && made != null) return made;
            made = new Material(from) { name = from.name + " (gold body)", hideFlags = HideFlags.HideAndDontSave };
            var rim = from.GetColor("_Color");
            float top = Mathf.Max(0.01f, rim.maxColorComponent);
            made.SetColor("_CoreColor", new Color(rim.r / top * 0.62f, rim.g / top * 0.58f, rim.b / top * 0.50f, 0.50f));
            made.SetFloat("_RimPower", 2.2f);
            ckGhosts[from] = made;
            return made;
        }

        /// <summary>She stands at the groove's end: her weight coming to rest, gold dust off her.</summary>
        void CkCome(UltShow u, CkFx f)
        {
            var by = u.by;
            Vector3 at = FloorUnder(by);
            var p = f.paths.Count > 0 ? f.paths[f.paths.Count - 1] : null;
            Vector3 dir = p != null ? p.dir : Vector3.zero;
            BreakDust(at, 9 + 4 * Mathf.Max(0, f.cut), 0.35f, 3.6f, dir * 0.8f, 0.75f);
            MoteBurst(at + Vector3.up * 0.9f, 16 + 6 * Mathf.Max(0, f.cut), BreakSpark(u), 0.45f, 0.5f, 1.4f, 0.9f, 0.05f);
            var b = BreakOf(u);
            BreakChips(b, at + dir * 0.4f, 3 + 2 * Mathf.Max(0, f.cut), dir * 2.5f, 2.6f);
        }

        // ---------------------------------------------------------------- the cuts in a body

        const float CkScarOut = 0.60f;

        /// <summary>One more cut in <paramref name="e"/>'s target (UltStrike, size 0).</summary>
        void CkCutFx(UltShow u, SkillFxEvent e)
        {
            if (!(u.state is CkFx f) || e.target == null) return;
            CkMark m = null;
            foreach (var q in f.marks) if (q.who == e.target && q.goneAt < 0f && q.openAt < 0f) m = q;
            if (m == null) f.marks.Add(m = new CkMark { who = e.target });
            m.way = Flat(e.dir).sqrMagnitude > 1e-4f ? Flat(e.dir).normalized : Vector3.forward;
            int want = Mathf.Clamp(e.count, 1, 3);
            while (m.cuts.Count < want) m.cuts.Add((CkMoonPart(), Clock + 0.03f * m.cuts.Count * (want - m.cuts.Count > 1 ? 1f : 0f), 27f));
            Vector3 at = ChestOf(e.target);
            int n = want - 1;
            SparkBurst(at, 16 + 8 * n, BreakSpark(u), m.way + Vector3.up * 0.2f, 40f, 5f, 13f, 0.4f, 0.04f);
            MoteBurst(at, 8 + 4 * n, BreakSpark(u, true), 0.35f, 0.5f, 1.6f, 0.7f, 0.05f);
            Flare(at, BreakQueen.key, 2f + n, 5f + n, 0.16f);
            QdSound(QdSnd.Hit, (0.45f + 0.16f * n) * UltAudience(u, at), 1.12f - 0.08f * n);
            BreakRim(u, Cell(FloorUnder(e.target)), 0.55f);
        }

        BreakPart CkMoonPart()
        {
            var part = BreakMake("scar", meshBreakMoon, matBreakMoon, BreakQueen);
            part.mr.localBounds = new Bounds(Vector3.zero, Vector3.one * 8f);
            part.block.SetFloat(BreakClockId, Random.value * 60f);
            return part;
        }

        /// <summary>The cuts on everyone's bodies, one under another and turned to this screen's eye, so that they are counted from any
        /// side; opened, each goes out as a thick crescent the way its bearer flies.</summary>
        void CkMarks(UltShow u, CkFx f)
        {
            var cam = ViewCamera;
            bool still = CkStill(u);
            for (int i = f.marks.Count - 1; i >= 0; i--)
            {
                var m = f.marks[i];
                bool lost = m.who == null || !m.who.gameObject.activeInHierarchy;
                var b = BreakOf(u);
                // (Fallen off with them, or knocked out: they come back without.)
                if (!lost && m.openAt < 0f && m.goneAt < 0f && b != null && m.who.Hips.position.y < b.y - 0.6f) m.goneAt = Clock;
                float going = m.goneAt >= 0f ? (Clock - m.goneAt) / 0.35f : 0f, open = m.openAt >= 0f ? (Clock - m.openAt) / 0.42f : -1f;
                if (lost || going >= 1f || open >= 1f)
                {
                    foreach (var c in m.cuts) c.part.Free();
                    f.marks.RemoveAt(i);
                    continue;
                }
                if (cam == null) continue;
                Vector3 chest = m.who.Hips.position + Vector3.up * 0.22f * Mathf.Max(1f, GiantScaleOf(m.who)), eye = Flat(cam.transform.position - chest);
                float far = eye.magnitude, g = Mathf.Max(1f, GiantScaleOf(m.who)), read = Mathf.Lerp(1f, 1.9f, Mathf.Clamp01((far - 8f) / 22f));
                Vector3 to = far > 0.05f ? eye / far : Vector3.forward;
                for (int c = 0; c < m.cuts.Count; c++)
                {
                    var (part, born, tilt) = m.cuts[c];
                    float age = Clock - born;
                    if (age < 0f) { part.Show(false); continue; }
                    float into = BreakEase(Mathf.Clamp01(age / 0.09f)), o = open >= 0f ? BreakEase(Mathf.Clamp01(open / 0.5f)) : 0f;
                    // One, two, three: from the shoulders down.
                    float up = (0.30f - 0.29f * c) * g;
                    var look = Quaternion.LookRotation(open >= 0f ? Vector3.Slerp(to, m.way, o * 0.35f) : to, Vector3.up);
                    part.tf.SetPositionAndRotation(chest + Vector3.up * up, look * Quaternion.Euler(0f, 0f, tilt * (open >= 0f ? 1f + (c - 1) * 0.9f * o : 1f)));
                    BreakPaint(part, 1f);
                    part.block.SetFloat(BreakFrontId, Mathf.Lerp(CkScarOut, 1.75f, o) * g);
                    part.block.SetFloat(BreakHalfId, Mathf.Lerp(0.25f, 0.98f, into) + 0.12f * o);
                    part.block.SetVector(BreakThickId, new Vector4(Mathf.Lerp(0.17f * read, 0.62f, o) * g, Mathf.Lerp(0.115f * read, 0.34f, o) * g, 0f, Mathf.Lerp(0.10f, 0.34f, o) * g));
                    float glow = 0.55f + 1.4f * Mathf.Exp(-age / 0.12f) + (still ? 0.5f * Smooth01((Clock - f.stillAt) / 0.35f) : 0.10f * Mathf.Sin(Clock * 7f));
                    part.block.SetFloat(BreakFlareId, (open >= 0f ? 1.6f * (1f - o) : glow) * Mathf.Lerp(0.55f, 1f, GameSettings.FlashScale));
                    part.block.SetFloat(BreakBurstId, open >= 0f ? Mathf.Clamp01((open - 0.35f) / 0.65f) : going);
                    part.block.SetFloat(BreakClockId, 7f * c + Clock * (open >= 0f ? 1f : 0.12f) % 600f);
                    part.Show(true);
                    part.Apply();
                }
            }
        }

        // ---------------------------------------------------------------- the sword home

        /// <summary>Someone thrown at the end (UltStrike, size 1): the cuts in them open, and gold dust follows them.</summary>
        void CkStrikeFx(UltShow u, SkillFxEvent e)
        {
            if (!(u.state is CkFx f) || e.target == null) return;
            var t = e.target;
            int n = Mathf.Clamp(e.count, 1, 3);
            Vector3 dir = Flat(e.dir).sqrMagnitude > 1e-4f ? Flat(e.dir).normalized : Vector3.forward, at = ChestOf(t), stood = FloorUnder(t);
            CkMark m = null;
            foreach (var q in f.marks) if (q.who == t && q.goneAt < 0f && q.openAt < 0f) m = q;
            if (m == null)
            {
                f.marks.Add(m = new CkMark { who = t });
                while (m.cuts.Count < n) m.cuts.Add((CkMoonPart(), Clock - 1f, 27f));
            }
            m.openAt = Clock;
            m.way = dir;
            var b = BreakOf(u);
            Flare(at, BreakQueen.key, 3.5f + n, 8f, 0.22f);
            SparkBurst(at, 22 + 10 * n, BreakSpark(u), dir + Vector3.up * 0.3f, 48f, 6f, 17f, 0.5f, 0.045f);
            BreakStrike(b, stood, 0.9f + 0.25f * n, 1f, 1f, 0.9f, 1.1f);
            BreakChips(b, stood, 4 + 3 * n, dir * 2.5f, 3.4f);
            BreakDust(stood, 10, 0.3f, 5f, dir, 0.8f);
            QdSound(QdSnd.Hit, (0.7f + 0.1f * n) * UltAudience(u, at), Random.Range(0.92f, 1.0f));
            UltScreenStrike(u, e);
            float gold = 0f, puffs = 0f;
            anims.Add(new Ongoing((age, dt) =>
            {
                if (t == null || age >= 1.2f) return false;
                Vector3 v = t.bodies[0] != null ? t.bodies[0].linearVelocity : Vector3.zero;
                if (age > 0.3f && v.magnitude < 2.5f) return false;
                float k = Mathf.Clamp01(v.magnitude / 9f) * (1f - age / 1.2f);
                Vector3 c = ChestOf(t);
                gold += dt * (46f + 18f * n) * k;
                while (gold >= 1f)
                {
                    gold -= 1f;
                    motes.Emit(c + Random.insideUnitSphere * 0.35f, v * 0.12f + Random.insideUnitSphere * 0.7f + Vector3.up * 0.3f, Random.Range(0.025f, 0.055f), Random.Range(0.5f, 1.1f),
                        Tint(SwordSide(u.by, Random.value < 0.4f ? BreakQueen.spark : BreakQueen.mote), Random.value * 0.25f));
                }
                puffs += dt * 26f * k;
                while (puffs >= 1f)
                {
                    puffs -= 1f;
                    smoke.Emit(c + Random.insideUnitSphere * 0.25f, -v * 0.05f + Vector3.up * 0.3f, Random.Range(0.3f, 0.6f), Random.Range(0.5f, 0.9f),
                        (Color32)Color.Lerp(SwordDust * 0.8f, SwordDust, Random.value), Random.Range(-60f, 60f));
                }
                return true;
            }) { tick = UltTick.Show });
        }

        /// <summary>The sword is home (DriveLand, count how many were thrown): the three cuts on the board open at once.</summary>
        void CkLandFx(UltShow u, SkillFxEvent e)
        {
            if (!(u.state is CkFx f)) return;
            f.mateAt = Clock;
            var by = u.by;
            var b = BreakOf(u);
            Vector3 mid = Vector3.zero;
            int count = 0;
            for (int i = 0; i < f.paths.Count; i++)
            {
                var p = f.paths[i];
                if (p.cutAt < 0f) continue;
                count++;
                mid += (p.a + p.b) * 0.5f;
                float lean = p.turn == 0 ? 30f : p.turn == 1 ? -30f : 8f;
                CkMoon(p, 0.30f, 1.75f + 0.35f * p.turn, 0.72f + 0.12f * p.turn, 0.13f, 0.52f, lean, 0.012f * i);
                Vector3 side = new Vector3(p.dir.z, 0f, -p.dir.x);
                BreakStrike(b, p.a, 1.55f, 1f, 1f, 0.9f, 1.2f, p.b);
                for (float d = 0.2f; d < p.longs; d += 0.42f)
                {
                    Vector3 at = p.a + p.dir * d;
                    sparks.Emit(at + Vector3.up * 0.1f, side * Random.Range(-4f, 4f) + Vector3.up * Random.Range(3f, 11f), Random.Range(0.03f, 0.055f), Random.Range(0.35f, 0.75f), Tint(BreakSpark(u), Random.value * 0.4f));
                    motes.Emit(at + Vector3.up * Random.Range(0.1f, 0.6f), side * Random.Range(-1.6f, 1.6f) + Vector3.up * Random.Range(0.8f, 3.6f), Random.Range(0.03f, 0.07f), Random.Range(0.9f, 1.8f),
                        Tint(BreakSpark(u, Random.value < 0.5f), Random.value * 0.25f));
                    BreakDust(at, 2, 0.35f, 4.2f, side * (Random.value < 0.5f ? 1f : -1f), 0.95f);
                    if (Random.value < 0.75f) BreakChips(b, at, 1, side * Random.Range(-3f, 3f), 5.2f);
                }
                Flare((p.a + p.b) * 0.5f + Vector3.up * 1.2f, BreakQueen.key, 5f, 12f, 0.34f);
            }
            Vector3 centre = count > 0 ? mid / count : Ground(e.at);
            // The night will part along the three, and the squares lift in the order she cut them.
            CkNightCuts(b, f);
            UltBlow(u, e.count > 0 ? ImpactSeq.Blow : ImpactSeq.Punch, centre + Vector3.up * 1.3f);
            float level = UltAudience(u, centre);
            CkSound(CkSnd.Home, 0.8f * level);
            QdSound(QdSnd.Impact, level, 1.04f);
            CkSound(CkSnd.Burst, 0.95f * level, 1f, 0.02f);
            if (e.count >= 2) QdSound(QdSnd.Sacrifice, 0.55f * level, 1.1f, 0.03f);
            var me = Viewer;
            float near = me == by ? 1f : me != null ? 0.8f * Mathf.Clamp01(1f - Vector3.Distance(me.Hips.position, centre) / 32f) : 0.6f;
            Shake(0.34f * near, 0.6f);
            anims.Add(new Ongoing((age, dt) =>
            {
                if (age < 0.40f && f.overAt < 0f) return true;
                CkOver(f);
                return false;
            }) { tick = UltTick.Show });
            if (me != by || by == null) return;
            camKickAt = RealClock;
            camKickFov = 11f;
            camRollKick = 3f * camRollSign;
            camRollSign = -camRollSign;
            PawnRushSkillBloom.UltPunch = Mathf.Max(PawnRushSkillBloom.UltPunch, 0.4f);
        }

        static void CkNightCuts(BreakBoard b, CkFx f)
        {
            if (b == null) return;
            int n = 0;
            foreach (var p in f.paths)
            {
                if (p.cutAt < 0f) continue;
                Vector3 from = p.a + Vector3.up * (p.turn == 1 ? 2.6f : 0.3f), to = p.b + Vector3.up * (p.turn == 1 ? 0.3f : 2.6f);
                if (n == 0) { b.cutA = from; b.cutB = to; b.cutSet = true; b.fanAt = p.a; b.fanWay = p.dir; }
                else if (n == 1) { b.cut2A = from; b.cut2B = to; b.cut2Set = true; }
                else { b.cut3A = from; b.cut3B = to; b.cut3Set = true; }
                n++;
            }
            var paths = f.paths.ToArray();
            if (n == 0) return;
            b.order = c =>
            {
                float best = 2f;
                foreach (var p in paths)
                {
                    if (p.cutAt < 0f) continue;
                    float along = Mathf.Clamp(Vector3.Dot(Flat(c - p.a), p.dir), 0f, p.longs), off = Flat(c - p.a - p.dir * along).magnitude;
                    best = Mathf.Min(best, 0.04f + 0.13f * p.turn + along / 36f + off / 17f);
                }
                return best;
            };
        }

        /// <summary>A crescent standing up out of a cut in the board, its two points on the cut's two ends: from
        /// <paramref name="low"/> m high at its middle to <paramref name="high"/> in <paramref name="run"/> s, gone after
        /// <paramref name="life"/>; <paramref name="lean"/> degrees over to one side.</summary>
        void CkMoon(CkPath p, float low, float high, float thick, float run, float life, float lean, float late)
        {
            var moon = CkMoonPart();
            moon.mr.localBounds = new Bounds(Vector3.zero, Vector3.one * 200f);
            Vector3 along = p.dir, front = Quaternion.AngleAxis(lean, along) * Vector3.up, over = Vector3.Cross(front, along), mid = (p.a + p.b) * 0.5f + Vector3.down * 0.05f;
            var turn = Quaternion.LookRotation(front, over);
            float longs = Mathf.Max(1.2f, p.longs + 0.7f), seed = Random.value * 60f;
            anims.Add(new Ongoing((age, dt) =>
            {
                float a = age - late + 0.02f;
                if (a < 0.02f) return true;
                if (a >= life) return false;
                float k = BreakEase(Mathf.Clamp01(a / run)), h = Mathf.Lerp(low, high, k) * (1f + 0.10f * Mathf.Clamp01((a - run) / life));
                float r = (longs * longs * 0.25f + h * h) / (2f * h), half = Mathf.Atan2(longs * 0.5f, r - h);
                moon.tf.SetPositionAndRotation(mid - front * (r - h), turn);
                BreakPaint(moon, 1f);
                moon.block.SetFloat(BreakFrontId, r);
                moon.block.SetFloat(BreakHalfId, half);
                moon.block.SetVector(BreakThickId, new Vector4(thick * Mathf.Lerp(0.5f, 1f, k), thick * 0.55f * Mathf.Lerp(0.6f, 1f, k), 0f, 0.12f));
                moon.block.SetFloat(BreakFlareId, (1.2f * (1f - k) + 0.25f) * GameSettings.FlashScale);
                moon.block.SetFloat(BreakBurstId, Mathf.Clamp01((a - run * 1.1f) / (life - run * 1.1f)));
                moon.block.SetFloat(BreakClockId, seed + age);
                moon.Show(true);
                moon.Apply();
                return true;
            }, moon.Free) { tick = UltTick.Show });
        }

        // ---------------------------------------------------------------- the silk

        /// <summary>The dark she wears: strips like black silk off her back, hemmed with gold. They hang while she stands and are
        /// drawn out along the whole of a cut as she goes, then come in after her.</summary>
        void CkSilk(UltShow u, CkFx f, RagdollPawn by, float dt)
        {
            var cam = ViewCamera;
            if (cam == null) return;
            Vector3 face = Flat(by.Facing).sqrMagnitude > 1e-4f ? Flat(by.Facing).normalized : Vector3.forward, side = new Vector3(face.z, 0f, -face.x), eye = cam.transform.position;
            Vector3 nape = by.Hips.position + Vector3.up * 0.20f - face * 0.24f;
            if (dt > 0f || f.back.Count == 0) f.back.Add(new Vector4(nape.x, nape.y, nape.z, Clock));
            while (f.back.Count > 2 && f.back[1].w < Clock - 0.55f) f.back.RemoveAt(0);
            float want = u.Playing && f.overAt < 0f ? 1f : 0f;
            f.silkOn = Mathf.MoveTowards(f.silkOn, want, dt / (want > 0f ? 0.45f : 0.35f));
            float stretch = Mathf.Exp(-Mathf.Max(0f, Clock - f.stretchAt - 0.12f) / 0.13f), alpha = f.silkOn * (CkStill(u) ? 0.75f : 1f);
            for (int r = 0; r < f.silk.Count; r++)
            {
                var m = f.silk[r];
                float aside = (r - 1.5f) / 1.5f, own = m.seed * 6.28f, longs = Mathf.Lerp(1.15f + 0.35f * m.seed, 7.5f, stretch);
                for (int i = 0; i < BreakRibbon.Points; i++)
                {
                    float s = 1f - i / (BreakRibbon.Points - 1f);
                    Vector3 p = CkBack(f.back, s * longs);
                    float idle = 1f - stretch, wave = Mathf.Sin(Clock * (2.1f + r * 0.35f) + s * 4.6f + own), lift = Mathf.Cos(Clock * 1.7f + s * 3.8f + own * 1.7f);
                    p += side * (aside * (0.16f + 0.42f * s) * (0.5f + 0.5f * idle) + wave * 0.15f * s) + Vector3.up * (lift * 0.10f * s);
                    p += (-face * (1.0f * s) + Vector3.down * (0.42f * s * s)) * idle;
                    m.p[i] = p;
                }
                m.Lay(this, Mathf.Lerp(0.23f, 0.17f, stretch), eye, alpha, 0f, Mathf.Lerp(0.7f, 1f, stretch), 0.25f, 0.6f);
            }
        }

        /// <summary>Where that was <paramref name="metres"/> back along its way.</summary>
        static Vector3 CkBack(List<Vector4> w, float metres)
        {
            for (int i = w.Count - 1; i > 0; i--)
            {
                float d = Vector3.Distance(w[i - 1], w[i]);
                if (d >= metres) return Vector3.Lerp(w[i], w[i - 1], metres / Mathf.Max(1e-4f, d));
                metres -= d;
            }
            return w.Count > 0 ? (Vector3)w[0] : Vector3.zero;
        }

        // ---------------------------------------------------------------- what is said

        string CkHint(UltShow u) => CkStageOf(u) switch
        {
            RagdollPawn.CmLow => "몸을 낮추는 중",
            RagdollPawn.CmAim => "겨누고 좌클릭: 베기",
            RagdollPawn.CmStill => "칼을 거두는 중",
            _ => null,
        };

        string CkLine(UltShow u)
        {
            int cut = 0;
            if (u.state is CkFx f) foreach (var m in f.marks) if (m.goneAt < 0f) cut++;
            return $"칼자국 난 적 {cut}";
        }

        string CkWarning(UltShow u, RagdollPawn me)
        {
            if (!(u.state is CkFx f) || me == null || f.mateAt >= 0f) return null;
            if (CkStageOf(u) == RagdollPawn.CmWarn && f.paths.Count > 0 && Params != null)
            {
                var p = f.paths[f.paths.Count - 1];
                Vector3 d = Flat(me.FeetPoint - p.a);
                float along = Vector3.Dot(d, p.dir), off = Mathf.Abs(Vector3.Dot(d, new Vector3(p.dir.z, 0f, -p.dir.x)));
                if (along > -0.8f && along < p.longs + 0.8f && off < Params.cmHalf + 0.3f) return "홈에서 비켜요!";
            }
            foreach (var m in f.marks) if (m.who == me && m.goneAt < 0f) return "칼자국이 곧 터져요!";
            return null;
        }

        // ---------------------------------------------------------------- her sounds

        // Out of her own skills' and her old ultimate's (Sword Fight only): the dark falling, the blade's swish for the groove, her
        // crossing and the cut for each blow, the last cut through the dark, and the crown's swords flying apart for the end.
        enum CkSnd { Cast, Groove, Dash, Cut, LastCut, Home, Burst }
        static readonly string[] CkSndFiles = { "QueenDarkCast", "SwingQueen", "QueenBlink", "QueenCut", "QueenDarkCut", "QueenStop", "QueenCrownBurst" };
        AudioClip[] ckSnd;

        void CkSndLoad()
        {
            if (ckSnd != null) return;
            ckSnd = new AudioClip[CkSndFiles.Length];
            for (int i = 0; i < ckSnd.Length; i++) ckSnd[i] = Resources.Load<AudioClip>("SwordFightSkillSfx/" + CkSndFiles[i]);
        }

        bool CkSndKeeps(AudioClip clip) => clip != null && ckSnd != null && System.Array.IndexOf(ckSnd, clip) >= 0;

        void CkSound(CkSnd which, float level, float pitch = 1f, float delay = 0f)
        {
            if (!SwordLook) return;
            CkSndLoad();
            var clip = ckSnd[(int)which];
            if (clip == null || level <= 0.001f) return;
            UltAudioBuild();
            UltPlay(clip, level, delay, pitch);
        }
    }
}
