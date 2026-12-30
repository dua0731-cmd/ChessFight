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
    /// R1252: the queen's greatsword combo as every PC draws it, from its moments (QueenBladeFx) and her state: this file has the
    /// sword and how she holds and swings it, PawnRushSkillFx.QueenBladeShow.cs what flies round it.
    /// Her arms are turned onto the grip after her skeleton is drawn (RagdollVisualSync.Posed, as the strong arms are) and never
    /// stretched: the sword goes where her mittens are. Her body is turned, bent and pressed down as a whole (WantPose,
    /// WantStretch), the sword with it. As the tower, or knocked out of her hands, it has a way of its own.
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

        // How she holds it: upright before her, as a piece stands on its square; over her head and far behind it, edge or flat; down on the
        // floor before her; resting, its point on the floor; under her, point down.
        static readonly QbPose QbUpright = new QbPose(0f, 0.52f, 0.30f, 0f, 88f, 0f, -3f);
        static readonly QbPose QbHigh = new QbPose(0.03f, 0.88f, 0.02f, 0f, 124f, 90f, -15f, 0f, -0.05f);
        static readonly QbPose QbDownEdge = new QbPose(0.03f, 0.29f, 0.36f, 0f, -6f, 90f, 34f, 0f, 0.13f);
        static readonly QbPose QbFlatHigh = new QbPose(0.10f, 0.86f, -0.02f, 0f, 140f, 0f, -19f, 0f, -0.08f);
        static readonly QbPose QbDownFlat = new QbPose(0f, 0.23f, 0.36f, 0f, -4.5f, 0f, 38f, 0f, 0.17f);
        static readonly QbPose QbRest = new QbPose(0.12f, 0.44f, 0.28f, 0f, -12.5f, 90f, 7f);
        static readonly QbPose QbUnder = new QbPose(0f, 0.74f, 0.30f, 0f, -80f, 0f, 24f, 0f, 0.10f);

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
            public float at, size;
            public Vector3 point, dir = Vector3.forward;
            /// <summary>How high her hips are when she stands; where the sword was when the moment under way began.</summary>
            public float hips = 0.5f;
            public Vector3 grip0;
            public Quaternion blade0 = Quaternion.identity;
            /// <summary>Knocked out of her hands: how it flies, turns, and that it has struck the floor.</summary>
            public Vector3 loose, looseAxis;
            public float looseSpin, looseSize;
            public int struck;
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
            a = new QbLook { by = by, sync = sync, left = ArmRig.Of(by, sync, true), right = ArmRig.Of(by, sync, false), live = true, at = Clock, from = QbUpright, now = QbUpright, dir = FlatDirOr(Flat(by.Facing)) };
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
        void QbTurnTo(QbLook a, SkillFxEvent e)
        {
            a.from = a.now;
            a.what = e.count;
            a.at = Clock;
            a.point = e.at;
            if (Flat(e.dir).sqrMagnitude > 1e-4f) a.dir = Flat(e.dir).normalized;
            a.size = e.size;
            a.grip0 = a.grip;
            a.blade0 = a.blade;
            a.stage.Turn();
        }

        void QbMoment(SkillFxEvent e)
        {
            var a = QbLookOf(e.by);
            if (a == null) return;
            if (e.count == M.FileWind || e.count == M.CapWind || e.count == M.DrumWind || e.count == M.LeapWind || e.count == M.MateRaise)
            {
                if (e.count == M.FileWind)
                {
                    a.now = QbUpright;
                    a.drawn = 0f;
                    a.missed = false;
                }
                a.overAt = -1f;
                a.hips = Mathf.Clamp(e.by.Hips.position.y - FloorUnder(e.by).y, 0.3f, 0.8f);
                QbTurnTo(a, e);
                QbWindShow(a, e.count == M.FileWind ? 1 : e.count == M.CapWind ? 2 : e.count == M.DrumWind ? 3 : e.count == M.LeapWind ? 4 : 5);
                return;
            }
            switch (e.count)
            {
                case M.FileSlam: QbTurnTo(a, e); QbFileShow(a); break;
                case M.FileHit: QbHitShow(a, e, 1, 1f); break;
                case M.CapGo: QbTurnTo(a, e); QbSound("QbSwing", a.by, 0.8f, 1.1f); break;
                case M.CapLand: QbTurnTo(a, e); QbCaptureShow(a); break;
                case M.CapHit: QbHitShow(a, e, 2, 1.2f); break;
                case M.DrumSlam: QbTurnTo(a, e); QbDrumShow(a); break;
                case M.Boing: QbBoingShow(a, e); break;
                case M.LeapUp: QbTurnTo(a, e); QbLeapShow(a); break;
                case M.LeapDown: QbTurnTo(a, e); QbSound("QbSwing", a.by, 1f, 0.8f); break;
                case M.LeapLand: QbTurnTo(a, e); QbLeapLandShow(a); break;
                case M.LeapHit: QbHitShow(a, e, 4, 1.2f); break;
                case M.MateFall: QbTurnTo(a, e); QbMateFallShow(a); break;
                case M.MateDown: QbTurnTo(a, e); QbMateDownShow(a, e); break;
                case M.MateHit: QbMateHitShow(a, e); break;
                case M.MateShock: QbMateShockShow(a, e); break;
                case M.Miss: a.missed = true; break;
                case M.Over:
                    if (a.overAt < 0f) a.overAt = Clock;
                    break;
            }
        }

        // ---------------------------------------------------------------- her poses

        static float QbAt(float t, float from, float to) => Mathf.Clamp01((t - from) / Mathf.Max(1e-4f, to - from));
        static float QbSmooth(float t, float from, float to) => Smooth01(QbAt(t, from, to));

        /// <summary>The breath of every step: slowly up with all its weight, held there trembling, and down in the last tenth of a second.</summary>
        QbPose QbLift(QbLook a, float t, in QbPose up, in QbPose down)
        {
            float all = Mathf.Max(0.3f, a.size), drop = all - T.Strike;
            if (t >= drop)
            {
                float k = QbAt(t, drop, all);
                return QbPose.Mix(up, down, k * k);
            }
            var p = QbPose.Mix(a.from, up, QbSmooth(t, 0f, drop * 0.7f));
            float held = QbAt(t, drop * 0.45f, drop * 0.75f);
            p.tilt += 1.4f * held * Mathf.Sin(t * 47f);
            p.pitch += (1.2f * Mathf.Sin(t * 41f) + 8f * QbSmooth(t, drop * 0.7f, drop)) * held;
            p.lean -= 5f * QbSmooth(t, drop * 0.7f, drop);
            return p;
        }

        /// <summary>After a blow: as it struck, shuddering, for as long as she must stand there; then up, its point on the floor.</summary>
        QbPose QbStruck(QbLook a, float t, QbPose p, float rest)
        {
            float jolt = Mathf.Exp(-t * 9f);
            p.low += 0.10f * jolt * Mathf.Cos(t * 40f);
            p.pitch += 3f * jolt * Mathf.Abs(Mathf.Sin(t * 44f));
            return QbPose.Mix(p, QbRest, QbSmooth(t, rest, rest + 0.45f));
        }

        /// <summary>The pose <paramref name="t"/> seconds into the moment under way.</summary>
        QbPose QbPoseFor(QbLook a, float t)
        {
            switch (a.what)
            {
                case M.FileWind: return QbLift(a, t, QbHigh, QbDownEdge);
                case M.FileSlam: return QbStruck(a, t, QbDownEdge, T.FileTime + T.Hold);
                case M.CapWind:
                {
                    // Straight as a piece, the sword upright before her; then down, for the spring.
                    float all = Mathf.Max(0.3f, a.size), k = QbSmooth(t, all * 0.45f, all * 0.95f);
                    var p = QbPose.Mix(a.from, QbUpright, QbSmooth(t, 0f, all * 0.45f));
                    p.low += 0.24f * k;
                    p.lean += 7f * k;
                    p.tilt += 1.2f * k * Mathf.Sin(t * 47f);
                    return p;
                }
                case M.CapGo:
                {
                    // Carried stiff, as a hand carries it.
                    float u = QbAt(t, 0f, Mathf.Max(0.1f, a.size));
                    var p = QbUpright;
                    p.low = -0.09f * Mathf.Sin(u * Mathf.PI);
                    p.lean = Keys(u, 0f, 13f, 0.55f, -9f, 1f, 0f);
                    return p;
                }
                case M.CapLand:
                {
                    var p = QbUpright;
                    p.low = 0.30f * Mathf.Exp(-t * 7f) * Mathf.Cos(t * 17f);
                    p.pitch += 3f * Mathf.Exp(-t * 6f) * Mathf.Sin(t * 40f);
                    return QbPose.Mix(p, QbRest, QbSmooth(t, T.Hold, T.Hold + 0.45f));
                }
                case M.DrumWind: return QbLift(a, t, QbFlatHigh, QbDownFlat);
                case M.DrumSlam: return QbStruck(a, t, QbDownFlat, 0.15f + T.Hold);
                case M.LeapWind:
                {
                    // Before her face, a moment; then down on her knees with it.
                    float all = Mathf.Max(0.3f, a.size), k = QbSmooth(t, all * 0.5f, all * 0.97f);
                    var up = QbUpright;
                    up.grip = new Vector3(0f, 0.60f, 0.27f);
                    var p = QbPose.Mix(a.from, up, QbSmooth(t, 0f, all * 0.4f));
                    p.low += 0.34f * k;
                    p.lean += 12f * k;
                    p.tilt += 1.6f * k * Mathf.Sin(t * 47f);
                    return p;
                }
                case M.LeapUp:
                {
                    // Up like a shot, stretched; at the top she turns it over.
                    var up = new QbPose(0f, 0.86f, 0.16f, 0f, 92f, 0f, -10f, 0f, -0.14f);
                    var p = QbPose.Mix(QbUpright, up, QbSmooth(t, 0f, 0.15f));
                    return QbPose.Mix(p, new QbPose(0f, 0.92f, 0.24f, 0f, -84f, 0f, 26f, 0f, 0.05f), QbSmooth(t, T.LeapUpTime * 0.8f, T.LeapUpTime + T.LeapHang * 0.75f));
                }
                case M.LeapDown: return new QbPose(0f, 0.92f, 0.24f, 0f, -86f, 0f, 14f, 0f, -0.12f);
                case M.LeapLand:
                {
                    var p = QbUnder;
                    p.low += 0.24f * Mathf.Exp(-t * 6f) * Mathf.Cos(t * 15f);
                    if (a.missed)
                    {
                        // It sticks. She pulls, and pulls.
                        float pull = QbSmooth(t, 0.35f, 0.5f) * (1f - QbSmooth(t, T.LeapMissed - 0.2f, T.LeapMissed));
                        p.lean = Mathf.Lerp(p.lean, -8f + 13f * Mathf.Sin(t * 13f), pull);
                        p.low += 0.05f * pull * Mathf.Sin(t * 13f + 1f);
                        return p;
                    }
                    return p;
                }
                case M.MateRaise:
                {
                    // Out of the floor with it, her arms after it, then her weight against its foot.
                    float s = Mathf.Max(0.3f, a.size) / 0.95f, u = t / s;
                    var pull = new QbPose(0f, Keys(u, 0f, 0.50f, 0.16f, 0.42f, 0.34f, 0.74f, 0.55f, 0.72f, 0.7f, 0.52f), Keys(u, 0f, 0.32f, 0.16f, 0.28f, 0.34f, 0.2f, 0.55f, 0.16f, 0.7f, 0.36f), 0f, 80f, 0f,
                                          Keys(u, 0f, 22f, 0.16f, 4f, 0.34f, -12f, 0.6f, -10f, 0.72f, 12f, 0.95f, 17f));
                    pull.low = Keys(u, 0f, 0.10f, 0.16f, 0.14f, 0.32f, -0.05f, 0.62f, 0f, 0.7f, 0.07f, 0.9f, 0.03f);
                    pull.tilt = 1.8f * Mathf.Sin(t * 47f) * QbAt(u, 0f, 0.1f) * (1f - QbAt(u, 0.6f, 0.7f));
                    return QbPose.Mix(a.from, pull, QbSmooth(t, 0f, 0.12f));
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

        /// <summary>Between two squares or over them: her feet are where her body has them, not on the floor below.</summary>
        static bool QbAloft(QbLook a) => a.what == M.CapGo || a.what == M.LeapUp || a.what == M.LeapDown;

        Vector3 QbFeetOf(QbLook a) => QbAloft(a) ? a.by.Hips.position - Vector3.up * a.hips : FloorUnder(a.by);

        /// <summary>After her skeleton is drawn: this frame's pose, her mittens onto the grip, the sword where they are.</summary>
        void QbHold(QbLook a)
        {
            var by = a.by;
            if (by == null || a.sword == null || a.right == null || a.left == null) return;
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
            Vector3 feet = QbFeetOf(a);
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
            // (Her body is turned about her feet on the floor, about her hips in the air: WantPose.)
            Vector3 pivot = QbAloft(a) ? by.Hips.position : feet;
            a.grip = pivot + a.body * Vector3.Scale(grip - pivot, a.squash);
            a.blade = a.body * blade;
            a.sword.Place(a.grip, a.blade, a.drawn);
        }

        static bool QbInHand(QbLook a) => a.what < M.MateRaise;

        /// <summary>Knocked over with it in her hands: it flies out of them, clatters down and lies there. That step was for nothing.</summary>
        const int QbLost = 60;

        void QbLose(QbLook a)
        {
            a.what = QbLost;
            a.at = Clock;
            a.stage.Turn();
            a.struck = 0;
            a.looseSize = a.drawn;
            Vector3 way = Flat(a.by.Hips.linearVelocity);
            a.loose = Vector3.ClampMagnitude(way, 3f) * 0.6f + Vector3.up * 3.4f;
            a.looseAxis = (Vector3.Cross(Vector3.up, FlatDirOr(way)) + Vector3.up * 0.35f).normalized;
            a.looseSpin = 560f;
            QbSound("QbClang", a.by, 0.7f, 1.2f);
        }

        void QbLooseStep(QbLook a, float t, float d)
        {
            a.drawn = Mathf.Lerp(a.looseSize, 1f, Kit.EaseOut(t / 0.3f)) * (1f - Kit.EaseIn(QbAt(t, 1.25f, 1.55f)));
            Vector3 mid = a.grip + a.Along * (0.7f * a.drawn);
            a.loose += Vector3.down * (15f * d);
            mid += a.loose * d;
            a.blade = Quaternion.AngleAxis(a.looseSpin * d, a.looseAxis) * a.blade;
            float floor = Kit.FloorUnder(mid + Vector3.up * 0.6f, 2f).y + 0.05f;
            if (mid.y < floor + 0.02f && a.loose.y < 0f)
            {
                mid.y = floor + 0.02f;
                a.struck++;
                a.loose = a.struck < 3 ? new Vector3(a.loose.x * 0.5f, -a.loose.y * 0.34f, a.loose.z * 0.5f) : Vector3.zero;
                a.looseSpin *= 0.35f;
                if (a.struck < 3)
                {
                    QbSoundAt("QbClang", mid, a.struck == 1 ? 1f : 0.45f, a.struck == 1 ? 0.95f : 1.25f);
                    SparkBurst(mid, 10 / a.struck, QueenGoldOf(a.by), Vector3.up, 65f, 2f, 6f, 0.4f, 0.05f);
                    RealThud(mid, 0.6f, 2, 0.25f, 4);
                }
            }
            if (a.struck > 0)
            {
                // Down flat.
                Vector3 along = FlatDirOr(Flat(a.Along));
                a.blade = Quaternion.Slerp(a.blade, QbSameFace(a.blade, Quaternion.LookRotation(along, Vector3.up)) == a.blade ? Quaternion.LookRotation(along, Vector3.up) : Quaternion.LookRotation(along, Vector3.down), 1f - Mathf.Exp(-14f * d));
            }
            a.grip = mid - a.Along * (0.7f * a.drawn);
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

        /// <summary>Lost, up as the tower, laid down: where the sword is <paramref name="t"/> seconds into the moment.</summary>
        void QbElsewhere(QbLook a, float t)
        {
            switch (a.what)
            {
                case QbLost: QbLooseStep(a, t, Dt); break;
                case M.MateRaise:
                {
                    float s = Mathf.Max(0.3f, a.size) / 0.95f, u = t / s;
                    Vector3 foot = a.stage.Foot(a.by.PlanPoint), dir = a.stage.Fall(a.by.PlanDir);
                    float size = Keys(u, 0.16f, 1f, 0.42f, 2.3f, 0.62f, T.MateScale * 1.07f, 0.72f, T.MateScale);
                    float lean = Keys(u, 0.14f, 180f, 0.42f, 40f, 0.60f, 0f);
                    if (u > 0.62f) lean = 2.4f * Mathf.Sin((t - 0.62f * s) * 17f) * Mathf.Exp(-(t - 0.62f * s) * 3f);
                    QbTowerAt(foot + Vector3.up * Keys(u, 0.14f, 1.2f, 0.36f, 2.0f, 0.62f, 0f), dir, lean, size, out var grip, out var turn);
                    if (u < 0.32f)
                    {
                        // Out of the floor: it sticks, shudders, and shoots up.
                        Vector3 g0 = a.grip0 + Vector3.up * (0.42f * Kit.EaseIn(QbAt(u, 0f, 0.16f)));
                        Quaternion t0 = Quaternion.AngleAxis(Mathf.Sin(t * 120f) * 2.2f, Vector3.Cross(Vector3.up, dir)) * a.blade0;
                        float k = QbSmooth(u, 0.14f, 0.32f);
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
            if (!up && a.overAt < 0f && a.what < M.MateDown)
            {
                QbLose(a);
                t = 0f;
            }
            if (a.overAt < 0f && (t > 6f || a.what == QbLost ? t > 1.6f : Clock - a.stage.seen > 0.8f || !up)) a.overAt = Clock;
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
            if (up && a.what != QbLost && Clock - a.stage.began > 0.02f)
            {
                WantPose(by, a.body, QbAloft(a));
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
