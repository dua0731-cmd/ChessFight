using System;
using System.Collections.Generic;
using ChessFight.Game;
using ChessFight.Network;
using UnityEngine;
using UnityEngine.Rendering;
using Kit = ChessFight.RagdollLab.SkillInkKit;
using M = ChessFight.RagdollLab.QueenBladeFx;
using T = ChessFight.RagdollLab.QueenBladeTuning;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// R1241: the queen's greatsword combo as every PC draws it, from its moments (QueenBladeFx) and her state: this file has the
    /// sword and how she holds and swings it, PawnRushSkillFx.QueenBladeShow.cs what flies round it.
    /// Her arms are turned onto the grip after her skeleton is drawn (RagdollVisualSync.Posed, as the strong arms are) and never
    /// stretched: the sword goes where her mittens are. Her body is turned, bent and pressed down as a whole (WantPose,
    /// WantStretch), the sword with it. Between hands - thrown, standing in the floor, up as the tower - it has a way of its own.
    /// </summary>
    public partial class PawnRushSkillFx
    {
        /// <summary>How she stands and holds it at a moment, in her own frame (right, up, ahead; from her feet).</summary>
        struct QbPose
        {
            /// <summary>The middle of the grip.</summary>
            public Vector3 grip;
            /// <summary>The blade: round from ahead (to her right), up from level, about itself (0: its flat up).</summary>
            public float yaw, pitch, roll;
            /// <summary>Her body: round, bent ahead, to her right, how far she sinks (share of her height).</summary>
            public float turn, lean, tilt, low;
            /// <summary>Her arms are on it, and the left one as well.</summary>
            public float hands, two;

            public QbPose(float x, float y, float z, float yaw, float pitch, float roll = 0f, float lean = 0f, float turn = 0f, float low = 0f, float two = 1f, float hands = 1f, float tilt = 0f)
            {
                grip = new Vector3(x, y, z);
                this.yaw = yaw;
                this.pitch = pitch;
                this.roll = roll;
                this.turn = turn;
                this.lean = lean;
                this.tilt = tilt;
                this.low = low;
                this.hands = hands;
                this.two = two;
            }

            public static QbPose Mix(in QbPose a, in QbPose b, float k) => new QbPose
            {
                grip = Vector3.Lerp(a.grip, b.grip, k),
                yaw = Mathf.Lerp(a.yaw, b.yaw, k), pitch = Mathf.Lerp(a.pitch, b.pitch, k), roll = Mathf.Lerp(a.roll, b.roll, k),
                turn = Mathf.Lerp(a.turn, b.turn, k), lean = Mathf.LerpUnclamped(a.lean, b.lean, k), tilt = Mathf.Lerp(a.tilt, b.tilt, k), low = Mathf.Lerp(a.low, b.low, k),
                hands = Mathf.Lerp(a.hands, b.hands, k), two = Mathf.Lerp(a.two, b.two, k),
            };

            /// <summary>The same pose said within one round: the blade no steeper than upright, its yaw from <paramref name="first"/> on
            /// (where the next pose goes on turning from), her own turn at most half a round.</summary>
            public QbPose Plain(float first)
            {
                var p = this;
                p.pitch = Mathf.DeltaAngle(0f, p.pitch);
                if (Mathf.Abs(p.pitch) > 90f)
                {
                    p.pitch = Mathf.Sign(p.pitch) * 180f - p.pitch;
                    p.yaw += 180f;
                }
                p.turn = Mathf.DeltaAngle(0f, p.turn);
                p.yaw = first + Mathf.Repeat(p.yaw - first, 360f);
                p.roll = Mathf.Repeat(p.roll + 90f, 180f) - 90f;
                return p;
            }

            public Quaternion Blade => Quaternion.Euler(-pitch, yaw, roll);
            public Quaternion Body => Quaternion.Euler(0f, turn, 0f) * Quaternion.Euler(lean, 0f, -tilt);
        }

        // Where she holds it. Dragged behind her with one hand; ahead of her, across, as a plough; flat on the floor under them as a
        // shovel; over her right shoulder; level at arm's length with her weight hung against it.
        static readonly QbPose QbRaised = new QbPose(0.10f, 0.66f, 0.20f, 16f, 80f, 90f, -7f);
        static readonly QbPose QbDragged = new QbPose(0.27f, 0.37f, -0.03f, 164f, -11.4f, 0f, 8f, 0f, 0.03f, 0f);
        static readonly QbPose QbBull = new QbPose(0.28f, 0.34f, -0.04f, 124f, -10.6f, 0f, 24f, 0f, 0.08f, 0f);
        static readonly QbPose QbPlough_ = new QbPose(0.20f, 0.36f, 0.26f, -68f, -9.6f, -66f, 20f);
        static readonly QbPose QbShovel = new QbPose(0.08f, 0.27f, 0.25f, -4f, -7.2f, 0f, 17f, 0f, 0.12f);
        static readonly QbPose QbShouldered = new QbPose(0.24f, 0.56f, 0.06f, 14f, 148f, 0f, -3f, 0f, 0f, 0.3f);

        sealed class QbLook
        {
            public RagdollPawn by;
            public RagdollVisualSync sync;
            public ArmRig left, right;
            public Action hook;
            public QbSword sword;
            public QbStage stage;
            /// <summary>The moment under way (QueenBladeFx) and since when; its place, way, size and first yaw.</summary>
            public int what;
            public float at, size, yaw0;
            public Vector3 point, dir = Vector3.forward;
            /// <summary>The whirl's own time (s), after the host's.</summary>
            public float spin;
            public int spinFrame;
            /// <summary>Where the last pose left off, and this frame's.</summary>
            public QbPose from, now;
            public Quaternion body = Quaternion.identity;
            public Vector3 squash = Vector3.one;
            /// <summary>The sword as drawn (world): the middle of the grip, its turn, its size.</summary>
            public Vector3 grip;
            public Quaternion blade = Quaternion.identity;
            public float drawn, glow;
            public bool live, missed;
            public float overAt = -1f;

            public Vector3 Along => blade * Vector3.forward;
            public Vector3 Tip => grip + Along * (T.Tip * drawn);
        }

        readonly Dictionary<RagdollPawn, QbLook> qbLooks = new Dictionary<RagdollPawn, QbLook>();

        /// <summary>The sword: steel, gold, the grip, and the light round the blade.</summary>
        sealed class QbSword
        {
            readonly Transform t;
            readonly Kit.Prop[] parts;
            readonly MeshRenderer aura;
            readonly MaterialPropertyBlock block = new MaterialPropertyBlock();
            bool shown = true;

            public QbSword(PawnRushSkillFx o, RagdollPawn by)
            {
                t = new GameObject("Queen's greatsword").transform;
                t.SetParent(o.root, false);
                bool black = by.Team == ChessFight.Gameplay.Teams.Black;
                parts = new[]
                {
                    o.QbPart(QueenBladeMesh.Steel(), black ? new Color(0.34f, 0.38f, 0.48f) : new Color(0.86f, 0.89f, 0.94f), "Steel", o.QbSteelMaterial(), t),
                    o.QbPart(QueenBladeMesh.Gold(), new Color(1f, 0.70f, 0.24f), "Gold", o.QbGoldMaterial(), t),
                    o.QbPart(QueenBladeMesh.Grip(), black ? new Color(0.86f, 0.80f, 0.68f) : new Color(0.24f, 0.07f, 0.10f), "Grip", o.RealPolishMaterial(), t),
                };
                var go = new GameObject("Light", typeof(MeshFilter), typeof(MeshRenderer));
                go.transform.SetParent(t, false);
                go.GetComponent<MeshFilter>().sharedMesh = QueenBladeMesh.Aura();
                aura = go.GetComponent<MeshRenderer>();
                aura.sharedMaterial = o.QbAuraMaterial();
                aura.shadowCastingMode = ShadowCastingMode.Off;
                aura.receiveShadows = false;
                Show(false);
            }

            public void Place(Vector3 grip, Quaternion turn, float size)
            {
                bool on = size > 0.02f;
                Show(on);
                if (!on) return;
                t.SetPositionAndRotation(grip, turn);
                t.localScale = Vector3.one * size;
            }

            public void Glow(Color c, float k)
            {
                aura.enabled = shown && k > 0.01f;
                if (!aura.enabled) return;
                block.SetColor("_Color", Hdr(c, k));
                block.SetFloat("_Opacity", Mathf.Clamp01(0.4f * k));
                aura.SetPropertyBlock(block);
            }

            public void Show(bool on)
            {
                if (on == shown) return;
                shown = on;
                foreach (var p in parts) p.Show(on);
                if (!on) aura.enabled = false;
            }

            public void Destroy() { if (t != null) UnityEngine.Object.Destroy(t.gameObject); }
        }

        Kit.Prop QbPart(Mesh mesh, Color c, string name, Material m, Transform under)
        {
            var prop = new Kit.Prop(kit, mesh, RealPalette(c), name, under, m) { inkWidth = 0f };
            var r = prop.t.GetComponent<MeshRenderer>();
            r.shadowCastingMode = ShadowCastingMode.On;   // (the tower's shadow on them is the warning)
            r.receiveShadows = false;
            prop.Apply();
            return prop;
        }

        Material qbSteelMat, qbGoldMat, qbAuraMat;

        Material QbSteelMaterial() => qbSteelMat != null ? qbSteelMat : qbSteelMat = QbLit(0.66f, 0.35f, "Greatsword steel");
        Material QbGoldMaterial() => qbGoldMat != null ? qbGoldMat : qbGoldMat = QbLit(0.62f, 0.7f, "Greatsword gold");

        static Material QbLit(float smooth, float metal, string name)
        {
            var m = LitMaterials.NewLit(Color.white, smooth, metal);
            m.hideFlags = HideFlags.HideAndDontSave;
            m.name = name;
            return m;
        }

        Material QbAuraMaterial()
        {
            EnsureQbShow();
            return qbAuraMat != null ? qbAuraMat : qbAuraMat = Glow(texQbEdge, noise: 0.7f, noiseST: new Vector4(2.6f, 0.35f, -0.5f, -1.5f));
        }

        void DestroyQueenBlade()
        {
            foreach (var a in qbLooks.Values) QbLetGo(a);
            qbLooks.Clear();
            if (qbSteelMat != null) Destroy(qbSteelMat);
            if (qbGoldMat != null) Destroy(qbGoldMat);
            DestroyQbShow();
        }

        void QbLetGo(QbLook a)
        {
            if (a.sync != null && a.hook != null) a.sync.Posed -= a.hook;
            a.live = false;
            a.sword?.Destroy();
            a.sword = null;
            a.stage?.Destroy();
            a.stage = null;
        }

        // ---------------------------------------------------------------- the moments

        void QueenBladeMoment(SkillFxEvent e)
        {
            if (!effects || kit == null || e.by == null) return;
            stopBy = e.by;
            stopTarget = e.target;
            hush = e.Old;
            // (Guarded: an effect that throws must not stop the host's skill that raised the moment.)
            try { QbMoment(e); }
            catch (Exception ex) { FxFault("queen's greatsword", ex); }
            finally { hush = false; }
        }

        QbLook QbLookOf(RagdollPawn by)
        {
            if (qbLooks.TryGetValue(by, out var a) && a.live && a.sync != null) return a;
            var sync = by.GetComponentInChildren<RagdollVisualSync>();
            if (sync == null) return null;
            if (a != null) QbLetGo(a);
            a = new QbLook { by = by, sync = sync, left = ArmRig.Of(by, sync, true), right = ArmRig.Of(by, sync, false), live = true, at = Clock, from = QbRaised, now = QbRaised, dir = FlatDirOr(Flat(by.Facing)) };
            a.sword = new QbSword(this, by);
            a.stage = new QbStage(this, a);
            var me = a;
            a.hook = () => QbHold(me);
            sync.Posed += a.hook;
            qbLooks[by] = a;
            kit.Run(600f, (fx, d) =>
            {
                if (!me.live) return false;
                bool on = me.by != null && me.by.isActiveAndEnabled && QbStep(me, d);
                if (on) return true;
                QbLetGo(me);
                if (me.by != null && qbLooks.TryGetValue(me.by, out var held) && held == me) qbLooks.Remove(me.by);
                return false;
            });
            return a;
        }

        /// <summary>A moment of hers that begins a new pose (the hits do not).</summary>
        void QbTurnTo(QbLook a, SkillFxEvent e, float firstYaw = -180f)
        {
            a.from = a.now.Plain(firstYaw);
            a.what = e.count;
            a.at = Clock;
            a.point = e.at;
            if (Flat(e.dir).sqrMagnitude > 1e-4f) a.dir = Flat(e.dir).normalized;
            a.size = e.size;
            a.stage.Turn();
        }

        void QbMoment(SkillFxEvent e)
        {
            var a = QbLookOf(e.by);
            if (a == null) return;
            switch (e.count)
            {
                case M.FileWind:
                    a.now = QbRaised;
                    a.drawn = 0f;
                    a.missed = false;
                    a.overAt = -1f;
                    QbTurnTo(a, e);
                    QbCallShow(a);
                    break;
                case M.FileGo: QbTurnTo(a, e); QbFileGoShow(a); break;
                case M.FileHit: QbHitShow(a, e, 1f); break;
                case M.FileEnd: QbTurnTo(a, e, -260f); QbFileEndShow(a, e); break;
                case M.ScoopWind: QbTurnTo(a, e, -120f); break;
                case M.Scoop: QbTurnTo(a, e, -180f); QbScoopShow(a); break;
                case M.ScoopHit: QbHitShow(a, e, 1.15f); break;
                case M.SpinWind: QbTurnTo(a, e, 0f); QbSpinWindShow(a); break;
                case M.SpinGo:
                    QbTurnTo(a, e, 0f);
                    a.yaw0 = e.normal.x;
                    a.spin = 0f;
                    a.spinFrame = -1;
                    QbSpinGoShow(a);
                    break;
                case M.SpinHit: QbHitShow(a, e, 1f, true); break;
                case M.SpinWall: QbSpinWallShow(a, e); break;
                case M.SpinEnd: QbTurnTo(a, e, -60f); QbSpinEndShow(a); break;
                case M.ThrowWind: QbTurnTo(a, e, 0f); QbThrowWindShow(a); break;
                case M.Throw:
                    QbTurnTo(a, e, 0f);
                    a.yaw0 = e.normal.x;
                    QbThrowShow(a);
                    break;
                case M.Catch: QbHitShow(a, e, 1f); break;
                case M.Stuck: QbTurnTo(a, e); QbStuckShow(a, e); break;
                case M.Blow: QbHitShow(a, e, 0.8f); break;
                case M.Drop: QbDropShow(a); break;
                case M.MateRun: QbTurnTo(a, e); QbMateRunShow(a); break;
                case M.MateRaise: QbTurnTo(a, e); QbMateRaiseShow(a, e); break;
                case M.MateFall: QbTurnTo(a, e); QbMateFallShow(a); break;
                case M.MateDown: QbTurnTo(a, e); QbMateDownShow(a, e); break;
                case M.MateHit: QbMateHitShow(a, e); break;
                case M.MateShock: QbMateShockShow(a, e); break;
                case M.Miss: a.missed = true; break;
                case M.Over:
                    if (a.overAt < 0f) a.overAt = Clock;
                    QbOverShow(a);
                    break;
            }
        }

        // ---------------------------------------------------------------- her poses

        static float QbAt(float t, float from, float to) => Mathf.Clamp01((t - from) / Mathf.Max(1e-4f, to - from));
        static float QbSmooth(float t, float from, float to) => Smooth01(QbAt(t, from, to));

        /// <summary>The pose <paramref name="t"/> seconds into the moment under way.</summary>
        QbPose QbPoseFor(QbLook a, float t)
        {
            switch (a.what)
            {
                case M.FileWind:
                {
                    // Up it goes, the point comes down behind her, and she bends down like a bull while it scrapes round.
                    if (t < 0.15f) return QbRaised;
                    if (t < 0.34f) return QbPose.Mix(QbRaised, QbDragged, Kit.EaseIn(QbAt(t, 0.15f, 0.34f)));
                    float k = QbSmooth(t, 0.36f, T.FileWind);
                    var p = QbPose.Mix(QbDragged, QbBull, k);
                    p.yaw += Mathf.Sin(t * 74f) * 1.3f * k;
                    p.tilt = Mathf.Sin(t * 61f) * 1.6f * k;
                    return p;
                }
                case M.FileGo:
                {
                    var p = QbPose.Mix(a.from, QbPlough_, Kit.EaseOut(t / 0.17f));
                    p.pitch += 0.7f * Mathf.Sin(t * 71f);
                    p.tilt = 3f * Mathf.Sin(t * 21f);
                    p.low = 0.04f + 0.02f * Mathf.Sin(t * 42f);
                    return p;
                }
                case M.FileEnd:
                {
                    var p = QbPlough_;
                    p.lean = Keys(t, 0f, 20f, 0.09f, -12f, 0.3f, 9f, 0.5f, 4f);
                    p.yaw -= 5f * Mathf.Exp(-t * 9f);
                    p = QbPose.Mix(a.from, p, Kit.EaseOut(t / 0.08f));
                    // Nothing more to push: the point dragged round behind her again.
                    var rest = QbDragged;
                    rest.yaw -= 360f;
                    return QbPose.Mix(p, rest, QbSmooth(t, a.missed ? 0.25f : T.HeapLies - 0.1f, a.missed ? 0.6f : T.HeapLies + 0.4f));
                }
                case M.ScoopWind: return QbPose.Mix(a.from, QbShovel, Kit.EaseOut(t / (T.ScoopWind * 0.9f)));
                case M.Scoop:
                {
                    // Off the floor and over: ahead, up past her right side, down on her shoulder.
                    var p = QbShouldered;
                    p.grip = new Vector3(Keys(t, 0f, 0.08f, 0.09f, 0.11f, 0.16f, 0.19f, 0.26f, 0.25f, 0.4f, 0.24f),
                                         Keys(t, 0f, 0.27f, 0.09f, 0.40f, 0.16f, 0.72f, 0.26f, 0.76f, 0.4f, 0.56f),
                                         Keys(t, 0f, 0.25f, 0.09f, 0.29f, 0.16f, 0.20f, 0.26f, 0.02f, 0.4f, 0.06f));
                    p.yaw = Keys(t, 0f, -4f, 0.16f, 9f, 0.4f, 14f);
                    p.pitch = Keys(t, 0f, -7f, 0.05f, 6f, 0.17f, 98f, 0.25f, 154f, 0.4f, 148f);
                    p.lean = Keys(t, 0f, 17f, 0.13f, -17f, 0.27f, -13f, 0.45f, -3f);
                    p.low = Keys(t, 0f, 0.12f, 0.11f, -0.07f, 0.3f, 0f);
                    p.two = Keys(t, 0.2f, 1f, 0.4f, 0.3f);
                    p.hands = 1f;
                    p.tilt = t > 0.45f ? 1.5f * Mathf.Sin((t - 0.45f) * 5f) : 0f;
                    return p;
                }
                case M.SpinWind:
                {
                    // It slips off her shoulder, and its weight begins to take her round.
                    var p = new QbPose(0.08f, 0.45f, 0.25f, 85f, 2f, 0f, -5f, 90f, 0.05f);
                    float k = Kit.EaseIn(QbAt(t, 0f, T.SpinWind)) * 0.6f + 0.4f * QbAt(t, 0f, T.SpinWind);
                    return QbPose.Mix(a.from, p, k);
                }
                case M.SpinGo:
                {
                    float total = a.yaw0 + T.SpinAngle(a.spin) - T.Yaw(Flat(a.by.Facing)), lag = Mathf.Lerp(85f, 7f, Kit.EaseOut(a.spin / 0.4f));
                    float sway = Mathf.Sin(a.spin * 5.3f), end = QbSmooth(a.spin, T.SpinTime - 0.5f, T.SpinTime);
                    return new QbPose(0f, 0.46f, 0.28f, lag, -15f + 2.5f * sway - 4f * end, 6f * sway, -17f - 3f * end, total - lag, 0.05f, 1f, 1f, 4f * Mathf.Cos(a.spin * 4.1f));
                }
                case M.SpinEnd:
                {
                    // The point catches on the floor: she goes on round past it, reeling.
                    var rest = QbDragged;
                    rest.turn = Mathf.Ceil((a.from.turn + 50f) / 360f) * 360f;
                    var p = QbPose.Mix(a.from, rest, Kit.EaseOut(t / 0.55f));
                    p.tilt = 11f * Mathf.Sin(t * 10f) * Mathf.Exp(-t * 1.9f);
                    p.lean += 7f * Mathf.Cos(t * 10f) * Mathf.Exp(-t * 1.9f);
                    return p;
                }
                case M.ThrowWind:
                {
                    // One more whirl, all of it into the throw: at its end the blade is out to her right (90°).
                    float u = QbAt(t, 0f, T.ThrowWind), k = 0.12f * u + 0.88f * Mathf.Pow(u, 2.3f);
                    var p = QbPose.Mix(a.from, new QbPose(0.16f, 0.46f, 0.22f, 95f, 1f, 0f, -13f, 355f), k);
                    p.pitch = Mathf.Lerp(a.from.pitch, 6f, Kit.EaseOut(u / 0.35f));
                    p.two = Mathf.Lerp(a.from.two, 1f, u / 0.4f);
                    p.low = 0.09f * Mathf.Sin(Mathf.Clamp01(u / 0.8f) * Mathf.PI);
                    return p;
                }
                case M.Throw:
                {
                    // After it: her arms swing on across her, and there she stands.
                    float k = Kit.EaseOut(t / 0.2f);
                    return new QbPose(Mathf.Lerp(0.2f, -0.05f, k), Mathf.Lerp(0.46f, 0.40f, k), 0.34f, 0f, 0f, 0f, Keys(t, 0f, -10f, 0.12f, 26f, 0.35f, 20f, 0.7f, 0f), Keys(t, 0f, -6f, 0.15f, 34f, 0.6f, 0f), 0f, 1f,
                                      1f - QbSmooth(t, 0.3f, 0.6f));
                }
                case M.Stuck:
                    return QbPose.Mix(a.from, new QbPose(0f, 0.42f, 0.33f, 0f, 0f, 0f, 0f, 0f, 0f, 1f, 0f), QbSmooth(t, 0f, 0.3f));
                case M.MateRun:
                {
                    // Bare hands out for it.
                    var p = new QbPose(0f, 0.52f, 0.36f, 0f, 0f, 0f, 16f, 0f, 0.03f);
                    p.tilt = 5f * Mathf.Sin(t * 19f);
                    return QbPose.Mix(a.from, p, QbSmooth(t, 0f, 0.15f));
                }
                case M.MateRaise:
                {
                    var pull = new QbPose(0f, Keys(t, 0f, 0.40f, 0.16f, 0.36f, 0.32f, 0.74f, 0.55f, 0.72f, 0.7f, 0.52f), Keys(t, 0f, 0.33f, 0.16f, 0.26f, 0.32f, 0.2f, 0.55f, 0.16f, 0.7f, 0.36f), 0f, 80f, 0f,
                                          Keys(t, 0f, 12f, 0.14f, -18f, 0.34f, -12f, 0.6f, -9f, 0.72f, 12f, 0.95f, 17f));
                    pull.low = Keys(t, 0f, 0.05f, 0.14f, 0.12f, 0.3f, -0.05f, 0.62f, 0f, 0.7f, 0.07f, 0.9f, 0.03f);
                    return QbPose.Mix(a.from, pull, QbSmooth(t, 0f, 0.08f));
                }
                case M.MateFall:
                {
                    // Leaning on it with all she has, until it goes by itself.
                    var p = new QbPose(0f, 0.52f, 0.36f, 0f, 80f, 0f, Keys(t, 0f, 17f, 0.35f, 24f, 0.75f, 13f, 1.25f, 4f), 0f, Keys(t, 0f, 0.03f, 0.35f, 0.07f, 0.8f, 0f));
                    p.hands = 1f - QbSmooth(t, 0.75f, 1.1f);
                    p.tilt = 1.2f * Mathf.Sin(t * 47f) * (1f - QbAt(t, 0.3f, 0.6f));
                    return QbPose.Mix(a.from, p, QbSmooth(t, 0f, 0.1f));
                }
                case M.MateDown:
                {
                    // One hand up: that was that.
                    var p = new QbPose(0.10f, 0.80f, 0.12f, 0f, 90f, 0f, Keys(t, 0f, 4f, 0.08f, -9f, 0.35f, -5f));
                    p.two = 0f;
                    p.hands = QbSmooth(t, 0.12f, 0.3f);
                    p.low = 0.1f * Mathf.Exp(-t * 7f) * Mathf.Abs(Mathf.Cos(t * 17f));
                    return p;
                }
                default: return a.now;
            }
        }

        /// <summary>After her skeleton is drawn: this frame's pose, her mittens onto the grip, the sword where they are.</summary>
        void QbHold(QbLook a)
        {
            var by = a.by;
            if (by == null || a.sword == null || a.right == null || a.left == null) return;
            QbSpinClock(a);
            var p = a.now = QbPoseFor(a, Clock - a.at);
            float gone = a.overAt >= 0f ? QbAt(Clock - a.overAt, 0f, 0.25f) : 0f;
            p.hands *= 1f - gone;
            if (gone > 0f)
            {
                p.turn = Mathf.LerpAngle(p.turn, 0f, gone);
                p.lean *= 1f - gone;
                p.tilt *= 1f - gone;
                p.low *= 1f - gone;
            }
            if (by.State != PawnState.Active) p.hands = 0f;
            Vector3 feet = FloorUnder(by);
            Quaternion mine = Quaternion.LookRotation(FlatDirOr(Flat(by.Facing)));
            Vector3 grip = feet + mine * p.grip;
            Quaternion blade = mine * p.Blade;
            Vector3 along = blade * Vector3.forward;
            if (p.hands > 0.01f)
            {
                a.left.Refresh();
                a.right.Refresh();
                AimArm(a.right, by, false, grip + along * 0.07f, p.hands, 1f);
                AimArm(a.left, by, true, grip - along * 0.10f, p.hands * p.two, 1f);
                Vector3 r = a.right.Mitt - along * 0.07f, l = a.left.Mitt + along * 0.10f;
                grip = Vector3.Lerp(grip, Vector3.Lerp(r, (r + l) * 0.5f, p.two), p.hands);
            }
            a.body = mine * p.Body * Quaternion.Inverse(mine);
            a.squash = new Vector3(1f + p.low * 0.45f, 1f - p.low, 1f + p.low * 0.45f);
            if (!QbInHand(a)) return;
            a.grip = feet + a.body * Vector3.Scale(grip - feet, a.squash);
            a.blade = a.body * blade;
            a.sword.Place(a.grip, a.blade, a.drawn);
        }

        static bool QbInHand(QbLook a) => a.what < M.Throw;

        /// <summary>The whirl's time on this screen: running by itself, held to the host's (PlanTime comes in steps, and stops with a
        /// hit stop).</summary>
        void QbSpinClock(QbLook a)
        {
            if (a.what != M.SpinGo || a.spinFrame == Time.frameCount) return;
            a.spinFrame = Time.frameCount;
            if (!stopping) a.spin += Dt;
            if (a.by.QueenBladeStep != 3 || a.by.PlanPhaseNow != PlanPhase.Active) return;
            float off = a.by.PlanTime - a.spin;
            a.spin = Mathf.Abs(off) > 0.12f ? a.by.PlanTime : a.spin + off * (1f - Mathf.Exp(-9f * Dt));
        }

        // ---------------------------------------------------------------- the sword by itself

        /// <summary>The tower's turn at <paramref name="lean"/> degrees from upright towards <paramref name="dir"/> (180: point down), and
        /// where the middle of its grip is, its pommel's end on <paramref name="foot"/>.</summary>
        static void QbTowerAt(Vector3 foot, Vector3 dir, float lean, float size, out Vector3 grip, out Quaternion turn)
        {
            Vector3 right = Vector3.Cross(Vector3.up, dir);
            Vector3 along = Vector3.up * Mathf.Cos(lean * Mathf.Deg2Rad) + dir * Mathf.Sin(lean * Mathf.Deg2Rad);
            turn = Quaternion.LookRotation(along, Vector3.Cross(along, right));
            grip = foot - along * (T.Pommel * size);
        }

        /// <summary>Thrown, standing, up as the tower, laid down: where the sword is <paramref name="t"/> seconds into the moment.</summary>
        void QbElsewhere(QbLook a, float t)
        {
            switch (a.what)
            {
                case M.Throw:
                {
                    Vector3 floor = a.point + a.dir * (T.FlySpeed * Mathf.Min(t, T.FlyDist / T.FlySpeed));
                    floor.y = Mathf.MoveTowards(a.stage.flyFloor, Kit.FloorUnder(floor + Vector3.up * 0.4f, 0.6f).y, 9f * Dt);
                    a.stage.flyFloor = floor.y;
                    Vector3 along = T.Way(a.yaw0 + T.FlyAngle(t));
                    along = (along + Vector3.up * 0.05f * Mathf.Sin(t * 23f)).normalized;
                    a.blade = Quaternion.LookRotation(along, Vector3.up);
                    a.grip = floor + Vector3.up * T.FlyHigh - along * 0.55f;
                    a.drawn = 1f;
                    break;
                }
                case M.Stuck:
                case M.MateRun:
                {
                    RagdollPawn.QbStuckSword(a.point, a.stage.stuckDir, out var grip, out var turn);
                    // It quivers where it struck.
                    float since = Clock - a.stage.stuckAt, q = 10f * Mathf.Exp(-since * 4.2f) * Mathf.Sin(since * 44f);
                    Quaternion shiver = Quaternion.AngleAxis(q, Vector3.Cross(Vector3.up, a.stage.stuckDir));
                    a.grip = a.point + shiver * (grip - a.point);
                    a.blade = shiver * turn;
                    a.drawn = 1f;
                    break;
                }
                case M.MateRaise:
                {
                    Vector3 foot = a.stage.Foot(a.by.PlanPoint), dir = a.stage.Fall(a.by.PlanDir);
                    float size = Keys(t, 0.14f, 1f, 0.40f, 2.3f, 0.62f, T.MateScale * 1.07f, 0.74f, T.MateScale);
                    float lean = Keys(t, 0.14f, 180f, 0.42f, 40f, 0.60f, 0f);
                    if (t > 0.62f) lean = 2.4f * Mathf.Sin((t - 0.62f) * 17f) * Mathf.Exp(-(t - 0.62f) * 3f);
                    QbTowerAt(foot + Vector3.up * Keys(t, 0.14f, 1.2f, 0.36f, 2.0f, 0.62f, 0f), dir, lean, size, out var grip, out var turn);
                    if (t < 0.32f)
                    {
                        // Out of the floor: it sticks, shudders, and shoots up.
                        RagdollPawn.QbStuckSword(a.point, a.stage.stuckDir, out var g0, out var t0);
                        float up = 0.42f * Kit.EaseIn(QbAt(t, 0f, 0.16f)), shudder = Mathf.Sin(t * 120f) * 2.2f;
                        g0 += Vector3.up * up;
                        t0 = Quaternion.AngleAxis(shudder, Vector3.Cross(Vector3.up, a.stage.stuckDir)) * t0;
                        float k = QbSmooth(t, 0.14f, 0.32f);
                        grip = Vector3.Lerp(g0, grip, k);
                        turn = Quaternion.Slerp(QbSameFace(t0, turn), turn, k);
                    }
                    a.grip = grip;
                    a.blade = turn;
                    a.drawn = size;
                    break;
                }
                case M.MateFall:
                {
                    a.stage.Foot(a.point);
                    a.stage.Fall(a.dir);
                    float u = t / Mathf.Max(0.2f, a.size), lean = T.MateTilt(u) + 1.1f * Mathf.Sin(t * 27f) * (1f - QbAt(u, 0f, 0.4f));
                    QbTowerAt(a.point, a.dir, Mathf.Min(lean, 89f), T.MateScale, out a.grip, out a.blade);
                    a.drawn = T.MateScale;
                    break;
                }
                case M.MateDown:
                {
                    float lean = 90f - 2.6f * Mathf.Abs(Mathf.Sin(t * 21f)) * Mathf.Exp(-t * 9f), away = Kit.EaseIn(QbAt(t, 0.45f, 0.85f));
                    QbTowerAt(a.point + Vector3.up * 0.1f, a.dir, lean, T.MateScale, out a.grip, out a.blade);
                    a.drawn = T.MateScale * (1f - away);
                    a.grip += a.Along * (T.MateLong * 0.42f * away);   // (it goes into itself)
                    break;
                }
            }
            a.sword.Place(a.grip, a.blade, a.drawn);
        }

        /// <summary>The sword looks the same from both its faces: of the two turns that show it so, the one nearer to
        /// <paramref name="to"/>.</summary>
        static Quaternion QbSameFace(Quaternion turn, Quaternion to)
        {
            Quaternion other = turn * Quaternion.Euler(0f, 0f, 180f);
            return Quaternion.Angle(other, to) < Quaternion.Angle(turn, to) ? other : turn;
        }

        // ---------------------------------------------------------------- each frame

        bool QbStep(QbLook a, float d)
        {
            var by = a.by;
            float t = Clock - a.at;
            bool up = by.State == PawnState.Active;
            // Its end: told so, or never told (her state says she is not at it any more).
            if (by.QueenBladeStep > 0) a.stage.seen = Clock;
            if (a.overAt < 0f && (t > 6f || Clock - a.stage.seen > 0.8f || !up)) a.overAt = Clock;
            float gone = a.overAt >= 0f ? Clock - a.overAt : 0f;
            if (a.overAt >= 0f && gone > 0.35f) return a.stage.Fade(d);
            if (QbInHand(a))
            {
                // Into her hands out of the light, and back into it at the end.
                float want = a.overAt >= 0f ? 1f - Kit.EaseIn(QbAt(gone, 0f, 0.22f)) : a.what == M.FileWind ? Kit.EaseOutBack(QbAt(t, 0f, 0.2f)) : 1f;
                a.drawn = want;
            }
            else
            {
                QbElsewhere(a, t);
                if (a.overAt >= 0f && a.what != M.MateDown) a.sword.Place(a.grip, a.blade, a.drawn * (1f - Kit.EaseIn(QbAt(gone, 0f, 0.22f))));
            }
            if (up && Clock - a.stage.began > 0.02f)
            {
                WantPose(by, a.body, false);
                if ((a.squash - Vector3.one).sqrMagnitude > 1e-5f) WantStretch(by, a.squash);
            }
            if (a.overAt < 0f) QbShow(a, t, d);
            else a.stage.Fade(d);
            a.glow = Mathf.MoveTowards(a.glow, a.overAt >= 0f ? 0f : a.stage.glow, 6f * d);
            a.sword.Glow(QueenGoldOf(by), a.glow);
            return true;
        }
    }
}
