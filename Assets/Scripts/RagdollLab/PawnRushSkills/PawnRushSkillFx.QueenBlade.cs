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
    /// R1252: the queen's combo as every PC draws it, from its moments (QueenBladeFx) and her state: this file has her - how she stands and
    /// moves, and her sword; PawnRushSkillFx.QueenBladeShow.cs the board of light, what goes off, and the sounds.
    /// dy 12-30 20:21 on the draft before: "동작들이 하나하나 다 어색하고 안 맞잖아". So: she no longer swings limbs she does not have. Her back bends (the
    /// skeleton's spine, not the whole piece as a stick), her head and her arms go with it, and every pose is only a place a spring pulls
    /// her to: she passes from one into the next with the way she has on, and never jumps. Her arms are turned, never stretched; the
    /// sword is where her mittens are.
    /// </summary>
    public partial class PawnRushSkillFx
    {
        /// <summary>How she stands and holds it, one number each (degrees, shares).</summary>
        static class Qp
        {
            /// <summary>All of her about her feet: round to her right, ahead, to her right side; pressed down (share of her height).</summary>
            public const int Turn = 0, Lean = 1, Tilt = 2, Low = 3;
            /// <summary>Her back: bent ahead, to her right, wrung to her right. Her head on it: down, to her right.</summary>
            public const int Bend = 4, Side = 5, Twist = 6, Nod = 7, Look = 8;
            /// <summary>Her arms, from her chest: outward from ahead, up from level. How much they are posed at all.</summary>
            public const int RightOut = 9, RightUp = 10, LeftOut = 11, LeftUp = 12, Hands = 13;
            /// <summary>The sword, as the world sees it: round from her front to her right, up from level, about itself. Both hands on it.</summary>
            public const int Yaw = 14, Pitch = 15, Roll = 16, Two = 17;
            public const int Count = 18;
        }

        static float[] QbPose(float turn = 0f, float lean = 0f, float tilt = 0f, float low = 0f, float bend = 0f, float side = 0f, float twist = 0f, float nod = 0f, float look = 0f,
                              float ro = 55f, float ru = -50f, float lo = 55f, float lu = -50f, float hands = 1f, float yaw = 0f, float pitch = 88f, float roll = 0f, float two = 0f) =>
            new[] { turn, lean, tilt, low, bend, side, twist, nod, look, ro, ru, lo, lu, hands, yaw, pitch, roll, two };

        // Upright before her face, both hands on it, head bowed; then the chin up.
        static readonly float[] QbSalute = QbPose(bend: -5f, nod: 13f, low: 0.03f, ro: -14f, ru: 6f, lo: -14f, lu: 6f, pitch: 90f, two: 1f);
        static readonly float[] QbProud = QbPose(bend: -10f, nod: -7f, low: -0.03f, ro: -14f, ru: 14f, lo: -14f, lu: 14f, pitch: 90f, two: 1f);
        // Side on, the sword drawn back by her cheek and pointing down the file, the other hand laid along it: as one takes aim.
        static readonly float[] QbAimed = QbPose(turn: 26f, lean: 4f, low: 0.09f, bend: 5f, side: 4f, twist: 20f, nod: 2f, look: -44f, ro: 62f, ru: 24f, lo: -12f, lu: 12f, yaw: 0f, pitch: -1f, roll: 90f);
        static readonly float[] QbCoiled = QbPose(turn: 34f, lean: -5f, low: 0.17f, bend: 11f, side: 6f, twist: 27f, nod: 3f, look: -58f, ro: 80f, ru: 26f, lo: -14f, lu: 10f, yaw: 0f, pitch: -2f, roll: 90f);
        // One line from her crown to the point: all of her behind the sword, the free arm trailing.
        static readonly float[] QbLunge = QbPose(turn: -24f, lean: 40f, low: -0.05f, bend: -9f, twist: -20f, nod: -32f, look: 34f, ro: 44f, ru: 38f, lo: 138f, lu: 8f, yaw: 0f, pitch: 0f, roll: 90f);
        static readonly float[] QbBrake = QbPose(turn: -14f, lean: -6f, low: 0.13f, bend: 17f, twist: -12f, nod: 6f, look: 20f, ro: 30f, ru: 4f, lo: 95f, lu: -8f, yaw: 6f, pitch: 3f, roll: 90f);
        // It is done: upright, her back to them, the sword low at her side.
        static readonly float[] QbStand = QbPose(turn: 8f, lean: -1f, bend: -5f, twist: 4f, nod: 0f, look: -8f, ro: 46f, ru: -34f, lo: 62f, lu: -58f, yaw: 30f, pitch: -15f, roll: 0f);
        static readonly float[] QbLifted = QbPose(turn: 8f, lean: -2f, low: -0.02f, bend: -9f, twist: 4f, nod: -7f, look: -8f, ro: 44f, ru: -12f, lo: 62f, lu: -56f, yaw: 27f, pitch: -4f, roll: 0f);
        static readonly float[] QbTapped = QbPose(turn: 8f, low: 0.035f, bend: -3f, twist: 5f, nod: 3f, look: -8f, ro: 46f, ru: -40f, lo: 60f, lu: -60f, yaw: 30f, pitch: -21f, roll: 0f);
        // The heavy one's end: the sword up, and down: "now".
        static readonly float[] QbRaised = QbPose(bend: -13f, nod: -10f, low: -0.05f, ro: 14f, ru: 52f, lo: 50f, lu: -34f, yaw: 6f, pitch: 96f, roll: 0f);
        static readonly float[] QbOrdered = QbPose(turn: 10f, lean: 3f, low: 0.08f, bend: 9f, twist: 8f, nod: 4f, look: -12f, ro: 42f, ru: -36f, lo: 78f, lu: -34f, yaw: 32f, pitch: -20f, roll: 0f);
        // 캡처: the sword overhead in both hands, point down, all of her stretched up under it; down with it, bent over the pommel; then up again on it.
        static readonly float[] QbHeave = QbPose(bend: 6f, nod: 8f, low: 0.07f, ro: -13f, ru: -20f, lo: -13f, lu: -20f, pitch: -89f, two: 1f);
        static readonly float[] QbHigh = QbPose(lean: -4f, bend: -15f, nod: -20f, low: -0.10f, ro: -13f, ru: 66f, lo: -13f, lu: 66f, pitch: -89f, two: 1f);
        static readonly float[] QbDriven = QbPose(lean: 9f, bend: 27f, nod: 20f, low: 0.17f, ro: -13f, ru: -14f, lo: -13f, lu: -14f, pitch: -90f, two: 1f);
        static readonly float[] QbOnPommel = QbPose(lean: -1f, bend: -7f, nod: -8f, low: -0.03f, ro: -13f, ru: -4f, lo: -13f, lu: -4f, pitch: -90f, two: 1f);
        // 퀸 희생: down on one knee over the sword, all of her drawn together.
        static readonly float[] QbKneel = QbPose(lean: 7f, bend: 24f, nod: 22f, low: 0.24f, ro: -13f, ru: -24f, lo: -13f, lu: -24f, pitch: -88f, two: 1f);
        // 체크메이트: up over her head in both hands; and down with it, all her weight behind.
        static readonly float[] QbAloft = QbPose(lean: -3f, bend: -13f, nod: -16f, low: -0.06f, ro: -13f, ru: 60f, lo: -13f, lu: 60f, pitch: 90f, two: 1f);
        static readonly float[] QbCleave = QbPose(lean: 13f, bend: 22f, nod: 6f, low: 0.17f, ro: -13f, ru: -20f, lo: -13f, lu: -20f, pitch: 0f, two: 1f);
        // What goes off behind her pushes at her back.
        static readonly float[] QbBlown = QbPose(turn: 8f, lean: 7f, low: 0.05f, bend: 9f, twist: 4f, nod: 9f, look: -8f, ro: 40f, ru: -26f, lo: 44f, lu: -30f, yaw: 27f, pitch: -16f, roll: 0f);

        sealed class QbLook
        {
            public RagdollPawn by;
            public RagdollVisualSync sync;
            public ArmRig left, right;
            public Transform[] spine;
            public Transform head;
            public Action hook;
            public QbSword sword;
            public QbStage stage;
            /// <summary>The moment under way (QueenBladeFx), since when, its place, way and size; the heavy look; how far the file goes.</summary>
            public int what;
            public float at, size, far;
            public bool heavy;
            /// <summary>What the blow is clothed in (QueenBladeTuning.OpenLook).</summary>
            public int look;
            public Vector3 point, dir = Vector3.forward;
            /// <summary>Knocked out of her hands: how it flies, turns, and that it has struck the floor.</summary>
            public Vector3 loose, looseAxis;
            public float looseSpin, looseSize;
            public int struck;
            /// <summary>Her pose now, how fast each part of it moves, where it is pulled to.</summary>
            public readonly float[] now = (float[])QbSalute.Clone(), speed = new float[Qp.Count], want = (float[])QbSalute.Clone();
            public Quaternion body = Quaternion.identity;
            public Vector3 squash = Vector3.one;
            /// <summary>The sword as drawn (world): the middle of the grip, its turn, its size.</summary>
            public Vector3 grip;
            public Quaternion blade = Quaternion.identity;
            public float drawn, glow;
            /// <summary>So many times her size she is drawn (QueenChainTuning's second blow).</summary>
            public float big = 1f;
            /// <summary>Its third: how high over the floor the one from the left and the one from the right come in.</summary>
            public float meetLow, meetHigh;
            public bool kept;
            public bool live, missed;
            /// <summary>Not to be seen: up there, or inside what came down.</summary>
            public bool away;
            /// <summary>The sword stands in the floor, there.</summary>
            public bool stuck;
            public Vector3 stuckAt;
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
                t.localScale = new Vector3(size * 1.12f, size * 1.12f, size);   // (a little stouter than it is long: it must be seen from 7 m off)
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
            r.shadowCastingMode = ShadowCastingMode.On;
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
            DestroyQbLooks();
            DestroyQcShapes();
            if (matQcFlat != null) Destroy(matQcFlat);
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
            a = new QbLook { by = by, sync = sync, left = ArmRig.Of(by, sync, true), right = ArmRig.Of(by, sync, false), live = true, at = Clock, dir = FlatDirOr(Flat(by.Facing)) };
            // Her back: from the bone that carries her chest down to her hips; her head.
            foreach (var e in sync.entries)
            {
                if (e.bone == null) continue;
                if (e.driverA == (int)BodyId.Head) a.head = e.bone;
                if (e.driverA != (int)BodyId.Chest) continue;
                var back = new List<Transform>();
                for (var b = e.bone; b != null && b.parent != null && !b.name.EndsWith("Hips") && back.Count < 4; b = b.parent) back.Add(b);
                back.Reverse();   // (from her hips up: what is above goes with what is below)
                a.spine = back.ToArray();
            }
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

        /// <summary>A moment of hers that begins something new (those of the struck do not).</summary>
        void QbTurnTo(QbLook a, SkillFxEvent e)
        {
            a.what = e.count;
            a.at = Clock;
            a.point = e.at;
            if (Flat(e.dir).sqrMagnitude > 1e-4f) a.dir = Flat(e.dir).normalized;
            a.size = e.size;
            a.heavy = e.normal.y > 0.5f;
            a.look = Mathf.Clamp(Mathf.RoundToInt(e.normal.z), 0, T.OpenRun.Length - 1);
            if (e.normal.x > 0f) a.far = e.normal.x;
            a.stage.Turn();
        }

        void QbMoment(SkillFxEvent e)
        {
            var a = QbLookOf(e.by);
            if (a == null) return;
            if (M.OfChain(e.count))
            {
                QcMoment(a, e);
                return;
            }
            switch (e.count)
            {
                case M.OpenWind:
                    QbTurnTo(a, e);
                    a.overAt = -1f;
                    a.missed = false;
                    a.drawn = 0f;
                    a.far = T.OpenFar;
                    QbStart(a);
                    QbOpenWindShow(a);
                    break;
                case M.OpenGo: QbTurnTo(a, e); QbOpenGoShow(a); break;
                case M.OpenStop: QbTurnTo(a, e); QbOpenStopShow(a); break;
                case M.OpenBurst: QbTurnTo(a, e); QbOpenBurstShow(a); break;
                case M.OpenCut: QbCutShow(a, e); break;
                case M.OpenHit: QbHitShow(a, e); break;
                case M.TakeWind: QbTurnTo(a, e); a.missed = false; a.stuck = false; QbTakeWindShow(a); break;
                case M.TakeStab: QbTurnTo(a, e); QbTakeStabShow(a); break;
                case M.TakeRise: QbTurnTo(a, e); QbTakeRiseShow(a); break;
                case M.TakeHit: QbTakeHitShow(a, e); break;
                case M.CheckWind: QbTurnTo(a, e); a.missed = false; a.stuck = false; a.far = Mathf.Max(0f, e.normal.x); QbStarWindShow(a); break;
                case M.CheckGo: QbTurnTo(a, e); QbStarGoShow(a); break;
                case M.CheckStop: QbTurnTo(a, e); QbStarStopShow(a); break;
                case M.CheckBurst: QbTurnTo(a, e); QbStarBurstShow(a); break;
                case M.CheckCut: RealFlash(e.at, 0.7f); break;
                case M.CheckHit: QbHitShow(a, e); break;
                case M.FallWind: QbTurnTo(a, e); a.missed = false; a.stuck = false; QbFallWindShow(a); break;
                case M.FallUp: QbTurnTo(a, e); QbFallUpShow(a); break;
                case M.FallDown: QbTurnTo(a, e); QbFallDownShow(a); break;
                case M.FallHit: QbHitShow(a, e); break;
                case M.MateWind: QbTurnTo(a, e); a.missed = false; a.stuck = false; QbMateWindShow(a); break;
                case M.MateDrop: QbTurnTo(a, e); QbMateDropShow(a); break;
                case M.MateLand: QbTurnTo(a, e); QbMateLandShow(a); break;
                case M.MateSplit: QbTurnTo(a, e); QbMateSplitShow(a); break;
                case M.MateCut: QbMateCutShow(a, e); break;
                case M.MateDown: QbMateDownShow(a, e); break;
                case M.MateHit: QbHitShow(a, e); break;
                case M.Miss: a.missed = true; break;
                case M.Over:
                    if (a.overAt < 0f) a.overAt = Clock;
                    break;
            }
        }

        // ---------------------------------------------------------------- her poses

        static float QbAt(float t, float from, float to) => Mathf.Clamp01((t - from) / Mathf.Max(1e-4f, to - from));
        static float QbSmooth(float t, float from, float to) => Smooth01(QbAt(t, from, to));

        /// <summary>At the key: from how she stands there, arms hanging.</summary>
        static void QbStart(QbLook a)
        {
            var idle = QbPose(hands: 0f, ro: 60f, ru: -30f, lo: 60f, lu: -30f, pitch: 70f, two: 1f);
            for (int i = 0; i < Qp.Count; i++)
            {
                a.now[i] = idle[i];
                a.speed[i] = 0f;
            }
        }

        /// <summary>Where she is pulled to <paramref name="t"/> seconds into the moment under way, how hard (rad/s) and how much of the swing
        /// past it is taken away (1: none is left).</summary>
        void QbPull(QbLook a, float t, out float[] to, out float rate, out float calm)
        {
            if (M.OfChain(a.what))
            {
                QcPull(a, t, out to, out rate, out calm);
                return;
            }
            float all = Mathf.Max(0.05f, a.size);
            rate = 9f;
            calm = 0.9f;
            switch (a.what)
            {
                case M.OpenWind when a.heavy:
                    to = t < all * 0.42f ? QbSalute : QbProud;
                    rate = t < all * 0.42f ? 10f : 5f;
                    return;
                case M.OpenWind:
                    // (Slowly: a heavy sword, and whoever wants to stop her must have the time to see it.)
                    if (t < all * 0.36f) { to = QbSalute; rate = 7.5f; }
                    else if (t < all * 0.76f) { to = QbAimed; rate = 6.2f; }
                    else { to = QbCoiled; rate = 8.5f; }
                    return;
                case M.OpenGo:
                    to = a.heavy ? QbProud : QbLunge;
                    rate = a.heavy ? 8f : 70f;
                    return;
                case M.OpenStop when a.heavy:
                    if (t < all * 0.42f) { to = QbSalute; rate = 9f; }
                    else if (t < all * 0.72f) { to = QbRaised; rate = 13f; }
                    else { to = QbOrdered; rate = 34f; calm = 0.75f; }
                    return;
                case M.OpenStop:
                    if (t < 0.14f) { to = QbBrake; rate = 24f; calm = 0.7f; }
                    else if (t < all * 0.58f) { to = QbStand; rate = 9.5f; calm = 0.85f; }
                    else if (t < all * 0.80f) { to = QbLifted; rate = 13f; }
                    else { to = QbTapped; rate = 44f; calm = 0.8f; }
                    return;
                case M.OpenBurst:
                    if (t < 0.32f) { to = QbBlown; rate = 17f; calm = 0.55f; }
                    else { to = QbStand; rate = 7f; calm = 0.7f; }
                    return;
                case M.TakeWind:
                    // Down to it, then up with all its weight: slowly, and slower the higher.
                    if (t < all * 0.20f) { to = QbHeave; rate = 6.5f; }
                    else { to = QbHigh; rate = 3.4f; calm = 1f; }
                    return;
                case M.TakeStab:
                    to = QbDriven;
                    rate = t < 0.2f ? 62f : 16f;
                    calm = 0.8f;
                    return;
                case M.TakeRise:
                    if (t < 0.16f) { to = QbDriven; rate = 20f; }
                    else { to = QbOnPommel; rate = 7f; calm = 0.7f; }
                    return;
                case M.CheckWind:
                    // In the thick of them in a flash; then still, the sword before her face; she lets the others come out.
                    if (t < T.CheckMove) { to = QbLunge; rate = 60f; }
                    else if (t < all * 0.72f) { to = QbSalute; rate = 11f; }
                    else { to = QbProud; rate = 7f; }
                    return;
                case M.CheckGo:
                    to = QbProud;
                    rate = 14f;
                    return;
                case M.CheckStop:
                    // Up with it, and down: "now".
                    if (t < all * 0.38f) { to = QbProud; rate = 9f; }
                    else if (t < all * 0.80f) { to = QbRaised; rate = 11f; }
                    else { to = QbOrdered; rate = 36f; calm = 0.75f; }
                    return;
                case M.FallWind:
                    to = QbKneel;
                    rate = 6.5f;
                    return;
                case M.FallUp:
                    to = QbDriven;
                    rate = 30f;
                    return;
                case M.FallDown:
                    if (t < 0.85f) { to = QbDriven; rate = 14f; }
                    else { to = QbOnPommel; rate = 6f; calm = 0.75f; }
                    return;
                case M.MateWind:
                    if (t < all * 0.12f) { to = QbSalute; rate = 9f; }
                    else { to = QbAloft; rate = 5f; }
                    return;
                case M.MateDrop:
                    to = QbCleave;
                    rate = t < all * 0.45f ? 4f : 13f;
                    return;
                case M.MateLand:
                    to = QbCleave;
                    rate = 20f;
                    calm = 0.7f;
                    return;
                case M.MateSplit:
                    if (t < 0.55f) { to = QbCleave; rate = 14f; calm = 0.6f; }
                    else { to = QbStand; rate = 5.5f; calm = 0.8f; }
                    return;
                case M.CheckBurst:
                    if (t < 0.3f) { to = QbOrdered; rate = 20f; calm = 0.6f; }
                    else { to = QbStand; rate = 7f; calm = 0.75f; }
                    return;
                default:
                    to = QbStand;
                    return;
            }
        }

        /// <summary>Each frame: every part of her pulled to where it is wanted, by a spring that keeps the way it has on.</summary>
        void QbSpring(QbLook a, float t, float d)
        {
            QbPull(a, t, out var to, out float rate, out float calm);
            Array.Copy(to, a.want, Qp.Count);
            // She breathes; and trembles, just before it goes.
            float all = Mathf.Max(0.05f, a.size);
            a.want[Qp.Bend] += 1.3f * Mathf.Sin(Clock * 3.1f);
            a.want[Qp.Nod] += 0.9f * Mathf.Sin(Clock * 3.1f - 0.7f);
            if (a.what == M.OpenWind)
            {
                float k = QbAt(t, all * 0.72f, all);
                a.want[Qp.Tilt] += 1.1f * k * Mathf.Sin(t * 52f);
                a.want[Qp.Pitch] += 0.8f * k * Mathf.Sin(t * 61f);
            }
            if (a.what == M.TakeWind)
            {
                // It is heavy, and she trembles under it.
                float k = QbAt(t, all * 0.45f, all);
                a.want[Qp.Tilt] += 1.7f * k * Mathf.Sin(t * 47f);
                a.want[Qp.Side] += 1.2f * k * Mathf.Sin(t * 39f);
            }
            if (a.what == M.OpenGo && a.heavy)
            {
                // Carried by the giant: left behind as it goes, thrown forward as it stops.
                a.want[Qp.Lean] += Mathf.Lerp(-9f, 5f, t / all);
                a.want[Qp.Bend] += Mathf.Lerp(-5f, 6f, t / all);
            }
            int steps = Mathf.Clamp(Mathf.CeilToInt(d * 300f), 1, 40);
            float h = d / steps;
            for (int s = 0; s < steps; s++)
                for (int i = 0; i < Qp.Count; i++)
                {
                    // Her head and her free arm come a little after the rest of her: nothing alive moves all at once.
                    float w = rate * (i == Qp.Nod || i == Qp.Look ? 0.72f : i == Qp.LeftOut || i == Qp.LeftUp ? 0.62f : i == Qp.Bend || i == Qp.Twist ? 1.12f : 1f);
                    if (rate > 40f) w = rate;
                    a.speed[i] += (w * w * (a.want[i] - a.now[i]) - 2f * calm * w * a.speed[i]) * h;
                    a.now[i] += a.speed[i] * h;
                }
        }

        /// <summary>After her skeleton is drawn: her back bent, her head and arms with it, her arms turned, the sword where her mittens are.</summary>
        void QbHold(QbLook a)
        {
            var by = a.by;
            if (by == null || a.sword == null || a.right == null || a.left == null || a.what == QbLost) return;
            var p = a.now;
            float gone = a.overAt >= 0f ? Smooth01(QbAt(Clock - a.overAt, 0f, 0.3f)) : 0f, on = (1f - gone) * Mathf.Clamp01(p[Qp.Hands]);
            if (by.State != PawnState.Active) on = 0f;
            Quaternion mine = Quaternion.LookRotation(a.dir);
            Vector3 right = mine * Vector3.right, ahead = mine * Vector3.forward;
            Quaternion chest = Quaternion.identity;
            if (a.spine != null && a.spine.Length > 0 && on > 0.001f)
            {
                var top = a.spine[a.spine.Length - 1];
                Vector3 was = top.position;
                Quaternion wasTurn = top.rotation;
                float each = on / a.spine.Length;
                Quaternion part = Quaternion.AngleAxis(p[Qp.Twist] * each, Vector3.up) * Quaternion.AngleAxis(p[Qp.Bend] * each, right) * Quaternion.AngleAxis(-p[Qp.Side] * each, ahead);
                foreach (var b in a.spine) b.rotation = part * b.rotation;
                chest = top.rotation * Quaternion.Inverse(wasTurn);
                foreach (var arm in new[] { a.left, a.right })
                {
                    if (arm.helper != null) arm.helper.SetPositionAndRotation(top.position + chest * (arm.helper.position - was), chest * arm.helper.rotation);
                    arm.hand.SetPositionAndRotation(top.position + chest * (arm.hand.position - was), chest * arm.hand.rotation);
                }
                if (a.head != null) a.head.rotation = Quaternion.AngleAxis(p[Qp.Look] * on, chest * Vector3.up) * Quaternion.AngleAxis(p[Qp.Nod] * on, chest * right) * a.head.rotation;
            }
            a.left.Refresh();
            a.right.Refresh();
            Vector3 Reach(ArmRig arm, float out_, float up, float side)
            {
                Vector3 from = arm.helper != null ? arm.helper.position : arm.hand.position;
                return from + chest * mine * Quaternion.Euler(-up, side * out_, 0f) * Vector3.forward * 0.5f;
            }
            AimArm(a.right, by, false, Reach(a.right, p[Qp.RightOut], p[Qp.RightUp], 1f), on, 1f);
            AimArm(a.left, by, true, Reach(a.left, p[Qp.LeftOut], p[Qp.LeftUp], -1f), on, Mathf.Clamp01(p[Qp.Two]));
            float back = 1f - gone;
            a.body = mine * Quaternion.Euler(0f, p[Qp.Turn] * back, 0f) * Quaternion.Euler(p[Qp.Lean] * back, 0f, -p[Qp.Tilt] * back) * Quaternion.Inverse(mine);
            float low = p[Qp.Low] * back;
            a.squash = new Vector3(1f + low * 0.45f, 1f - low, 1f + low * 0.45f) * a.big;
            // (All of her is turned about her feet: WantPose.)
            Vector3 feet = QbFeetOf(a), hand = Vector3.Lerp(a.right.Mitt, (a.right.Mitt + a.left.Mitt) * 0.5f, Mathf.Clamp01(p[Qp.Two]));
            a.grip = feet + a.body * Vector3.Scale(hand - feet, a.squash);
            a.blade = mine * Quaternion.Euler(-p[Qp.Pitch], p[Qp.Yaw], p[Qp.Roll]);
            if (a.what == M.TakeWind || a.what == M.TakeStab || a.what == M.TakeRise)
            {
                // Out of her hands it goes up, and hangs over her, point down: seen from everywhere. Then it comes down, and there it stands,
                // whatever her hands do on it.
                float now = Clock - a.at, all = Mathf.Max(0.1f, a.size);
                bool wind = a.what == M.TakeWind;
                Vector3 over = feet + ahead * 0.40f + Vector3.up * (2.2f + (wind ? 0.05f * Mathf.Sin(Clock * 2.6f) + 0.24f * QbSmooth(now, all * 0.86f, all) : 0.24f));
                if (wind)
                {
                    a.stuck = false;
                    a.grip = Vector3.Lerp(a.grip, over, QbSmooth(now, all * 0.16f, all * 0.78f));
                    a.blade = Quaternion.AngleAxis(360f * QbSmooth(now, all * 0.16f, all * 0.92f), Vector3.up) * a.blade;
                }
                else
                {
                    a.stuckAt = feet + ahead * 0.40f + Vector3.up * ((T.Tip - 0.42f) * T.Sword);
                    a.stuck = a.what == M.TakeRise || now > 0.05f;
                    a.grip = Vector3.Lerp(a.stuck ? a.stuckAt : Vector3.Lerp(over, a.stuckAt, QbAt(now, 0f, 0.05f)), a.grip, gone);
                }
            }
            if (a.what == M.FallDown || a.what == M.Chain + 22)
            {
                // It stands in the floor before her.
                a.stuckAt = feet + ahead * (0.40f * a.big) + Vector3.up * ((T.Tip - 0.42f) * T.Sword * a.big);
                a.grip = Vector3.Lerp(a.stuckAt, a.grip, gone);
            }
            if (M.OfChain(a.what) && QcBladePitch(a, Clock - a.at, out float pitch)) a.blade = mine * Quaternion.Euler(-pitch, 0f, 0f);
            if (a.what == M.MateDrop || a.what == M.MateLand)
            {
                // It leans, slowly; then nothing holds it.
                float fall = a.what == M.MateLand ? 1f : Mathf.Pow(QbAt(Clock - a.at, 0f, a.size), 2.7f);
                a.blade = mine * Quaternion.Euler(-90f + 92.2f * fall, 0f, 0f);
            }
            if (a.away) a.squash = Vector3.one * 0.004f;
            a.sword.Place(a.grip + a.Along * QcHeldAt(a), a.blade, a.away ? 0f : a.drawn * a.big);
        }

        /// <summary>The point she is turned about: her feet, also when she is carried over the floor.</summary>
        Vector3 QbFeetOf(QbLook a) => FloorUnder(a.by);

        /// <summary>Knocked over: the sword flies out of her hands, clatters down and lies there. The board's light goes out; that was for
        /// nothing.</summary>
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
            QbSound("QbOut", a.by, 1f);
        }

        void QbLooseStep(QbLook a, float t, float d)
        {
            a.drawn = Mathf.Lerp(a.looseSize, T.Sword, Kit.EaseOut(t / 0.3f)) * (1f - Kit.EaseIn(QbAt(t, 1.25f, 1.55f)));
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
                Quaternion up = Quaternion.LookRotation(along, Vector3.up), down = Quaternion.LookRotation(along, Vector3.down);
                a.blade = Quaternion.Slerp(a.blade, Quaternion.Angle(a.blade, up) < Quaternion.Angle(a.blade, down) ? up : down, 1f - Mathf.Exp(-14f * d));
            }
            a.grip = mid - a.Along * (0.7f * a.drawn);
            a.sword.Place(a.grip, a.blade, a.drawn);
        }

        // ---------------------------------------------------------------- each frame

        bool QbStep(QbLook a, float d)
        {
            var by = a.by;
            float t = Clock - a.at;
            bool up = by.State == PawnState.Active;
            // Its end: told so, or never told (her state says she is not at it any more).
            if (by.QueenBladeStep > 0) a.stage.seen = Clock;
            if (!up && a.overAt < 0f && a.what != QbLost && !M.Dealt(a.what))
            {
                QbLose(a);
                t = 0f;
            }
            a.away = a.overAt < 0f && (a.what == M.FallUp && t > T.FallUp * 0.8f || a.what == M.FallDown && t < 0.60f);
            if (a.overAt < 0f && (t > 6f || (a.what == QbLost ? t > 1.6f : Clock - a.stage.seen > 0.8f))) a.overAt = Clock;
            float gone = a.overAt >= 0f ? Clock - a.overAt : 0f;
            if (a.overAt >= 0f && gone > 0.35f) return a.stage.Fade(d);
            if (a.what == QbLost) QbLooseStep(a, t, d);
            else
            {
                QbSpring(a, t, d);
                // Into her hands out of the light, and back into it at the end.
                bool chain = M.OfChain(a.what);
                a.big = chain && a.overAt < 0f && up ? QcBig(a, t) : 1f;
                if (a.what != M.Chain + 11) a.kept = false;
                else if (!a.kept && up && t > QueenChainTuning.DashTime * 0.8f)
                {
                    a.kept = true;
                    QcKeep(a);
                }
                a.drawn = T.Sword * (chain && a.overAt < 0f ? QcSword(a, t) : a.overAt >= 0f ? 1f - Kit.EaseIn(QbAt(gone, 0f, 0.22f)) : a.what == M.OpenWind ? Kit.EaseOutBack(QbAt(t, 0.15f, 0.50f)) : a.what == M.TakeWind ? 1f + 0.3f * QbSmooth(t, a.size * 0.16f, a.size * 0.8f) : 1f);
                if (up)
                {
                    WantPose(by, a.body, false);
                    if ((a.squash - Vector3.one).sqrMagnitude > 1e-5f) WantStretch(by, a.squash);
                }
            }
            if (a.overAt < 0f)
            {
                if (!M.OfChain(a.what)) QbShow(a, t, d);
            }
            else a.stage.Fade(d);
            a.glow = Mathf.MoveTowards(a.glow, a.overAt >= 0f ? 0f : a.stage.glow, 9f * d);
            a.sword.Glow(QueenGoldOf(by), a.glow);
            return true;
        }
    }
}
