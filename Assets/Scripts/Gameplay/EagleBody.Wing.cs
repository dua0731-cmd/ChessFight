using System.Collections.Generic;
using UnityEngine;

namespace ChessFight.Gameplay
{
    /// <summary>
    /// The eagle's wings (R1151; dy 12-24: "근데 날개는 깃털 하나하나 해야 하는 거 아니야? 그래야 자연스러운 거 아니야?", "좀 자른 티가
    /// 났더라고"). The wing was modelled whole and parted along its own lines: the arm with its small feathers is one sheet on
    /// the arm's three bones, and nine long feathers come out from under that sheet's edge, each a whole one whose quill
    /// lies far in under it (F1 the tip's .. F9 by the body, each with a second bone, ..t, for its outer half). A feather
    /// turns about the edge it comes out from, so no cut shows however far the wing opens or shuts.
    ///   the arm     turns at the shoulder and bends a little at the elbow and the wrist; as the wing shuts it is drawn in
    ///               along its own length instead (a board with its feathers on it does not fold like a ruler)
    ///   a feather   lies as the sheet's edge does where it comes out, turned like a rib of a fan as the wing shuts or
    ///               spreads, rolled to lie on its neighbours like a shingle, bent by the air, the tips the most and last
    /// All of these bones hang on the body and each is put in its own place here, as long as it is just then.
    /// ArtSource/Tutorial/EagleR1151/FromArt/kin.py does the same sum for the model's pictures: change both.
    /// </summary>
    public partial class EagleBody
    {
        const int ArmBones = 3, Feathers = 9;

        // The arm: how much shorter it is shut, and with the hand drawn right back in a beat (shares of its length); how much
        // of the elbow's and the hand's turn the sheet follows, and the elbow's part of that.
        const float ShutShort = 0.40f, BeatShort = 0.16f, ArmBend = 0.30f, ElbowPart = 0.25f;
        // How far out from the body's middle the sheet goes over from the upper arm to the forearm and on to the hand (m, at rest).
        const float ForearmFrom = 0.914f, ForearmTo = 1.274f, HandFrom = 1.328f, HandTo = 1.929f;

        // The feathers, the tip's first: how far from its joint each comes out from under the sheet's edge (m); and with the
        // wing shut, how it lies (degrees: 0 straight out along the wing, 90 straight back), how far its end is lifted over the
        // next one's (degrees) and how far it is slid in under the sheet (m).
        static readonly float[] Edge = { 0.0828f, 0.1268f, 0.1268f, 0.1268f, 0.1268f, 0.1268f, 0.1268f, 0.0828f, 0.0828f };
        static readonly float[] ShutAt = { -1.5f, -1.3f, -0.5f, 1.5f, 5f, 10f, 17f, 25f, 33f };
        static readonly float[] ShutLift = { -3f, -2f, -1f, 0f, 1f, 2f, 3f, 4f, 5f };
        static readonly float[] ShutSlide = { 0.0534f, 0.0721f, 0.0908f, 0.1095f, 0.1268f, 0.1268f, 0.1135f, 0.0801f, 0.0467f };
        // Shut, they lie this far under the sheet (m) and are this long.
        const float ShutDrop = 0.016f, ShutLength = 0.86f;
        // What a number of `spread` opens the tip's feather and the one by the body (degrees); how far they close toward the
        // hand as it is drawn back in a beat (a share of how they lie).
        const float SpreadTip = 1.035f, SpreadBody = 0.09f, BeatClose = 0.22f;
        // The air bends a feather this far under a full stroke (degrees, by the body and at the tip), this late (s), and
        // this much of it already at its root.
        const float BendBody = 5f, BendTip = 25f, LateBody = 0.035f, LateTip = 0.15f, BendRoot = 0.10f;
        // The lie of the sheet is read this far to each side of where a feather comes out (m), evened out with its
        // neighbours' by this share of each; a feather is rolled this much of the way onto its neighbours, at most so far (degrees).
        const float LieReach = 0.08f, LieEven = 0.30f, Shingle = 0.5f, ShingleMost = 28f;

        // A bone of a wing: its place at rest and the way it goes from there (the root's space), and which of its own axes
        // lies that way - along that one it is drawn in.
        struct Rib
        {
            public Transform Bone;
            public Quaternion Rest;
            public Vector3 At, Along, Size;
            public int Axis;
        }

        readonly Rib[] arm = new Rib[2 * ArmBones], quill = new Rib[2 * Feathers], vane = new Rib[2 * Feathers];   // the left wing first
        readonly float[] lies = new float[2 * Feathers], bend = new float[2 * Feathers];
        bool feathered;

        // One wing worked out: its arm's joints and turns; for each feather where it comes out, how the sheet lies there
        // (along the arm, its upper side), how the feather is turned and where the middle of what shows of it is.
        readonly Vector3[] armAt = new Vector3[ArmBones], comesOut = new Vector3[Feathers], along = new Vector3[Feathers], over = new Vector3[Feathers],
                           lie = new Vector3[Feathers], middle = new Vector3[Feathers];
        readonly Quaternion[] armTurn = new Quaternion[ArmBones], feather = new Quaternion[Feathers];

        // (with the model at the origin at rest)
        void BindWings(Dictionary<string, Transform> named)
        {
            feathered = true;
            for (int w = 0; w < 2; w++)
            {
                string side = w == 0 ? "_L" : "_R";
                Vector3 o = w == 0 ? left : -left;
                for (int i = 0; i < ArmBones; i++) arm[w * ArmBones + i] = AtRest(joints[(int)(w == 0 ? B.HumerusL : B.HumerusR) + i].Bone, o);
                for (int i = 0; i < Feathers; i++)
                {
                    int k = w * Feathers + i;
                    if (!named.TryGetValue("F" + (i + 1) + side, out var near) || !named.TryGetValue("F" + (i + 1) + "t" + side, out var far)) { feathered = false; break; }
                    Vector3 d = (far.position - near.position).normalized;
                    quill[k] = AtRest(near, d);
                    vane[k] = AtRest(far, d);
                    lies[k] = Mathf.Atan2(-Vector3.Dot(d, fwd), Vector3.Dot(d, o)) * Mathf.Rad2Deg;
                }
            }
        }

        Rib AtRest(Transform bone, Vector3 way)
        {
            Vector3 own = Quaternion.Inverse(bone.rotation) * way;
            int axis = Mathf.Abs(own.y) > 0.7f ? 1 : Mathf.Abs(own.x) > 0.7f ? 0 : 2;
            return new Rib { Bone = bone, Rest = bone.rotation, At = root.InverseTransformPoint(bone.position), Along = way, Size = bone.localScale, Axis = axis };
        }

        void Put(in Rib rib, Quaternion turn, Vector3 at, float length)
        {
            Vector3 size = rib.Size;
            size[rib.Axis] *= length;
            rib.Bone.localScale = size;
            rib.Bone.SetPositionAndRotation(root.TransformPoint(at), now * turn * rib.Rest);
        }

        // Turned with a wing whose outward way is `outward`: up from level, back toward the tail, the leading edge down.
        Quaternion Arm(Vector3 outward, float raise, float sweep, float twist) =>
            Toward(outward, up, raise) * Toward(outward, -fwd, sweep) * Toward(fwd, -up, twist);

        static Vector3 Drawn(Vector3 v, Vector3 way, float length) => v + way * (Vector3.Dot(v, way) * (length - 1f));

        void Wing(bool l, in Bird b, float load, float dt)
        {
            int arms = l ? 0 : ArmBones, first = l ? 0 : Feathers;
            Vector3 o = l ? left : -left;
            float shut = Mathf.Clamp01(b.fold + (l ? b.foldL : b.foldR)), t = Mathf.SmoothStep(0f, 1f, shut);

            // The arm.
            float elbow = b.elbow + (l ? b.elbowL : b.elbowR), hand = b.handSweep + (l ? b.handSweepL : b.handSweepR);
            float drawn = Mathf.Clamp01((Mathf.Abs(elbow) + Mathf.Max(hand, 0f)) / 92f) * (1f - shut);
            float back = (elbow + hand) * ArmBend * (1f - shut) + 2f * shut, length = 1f - ShutShort * t - BeatShort * drawn;
            armTurn[0] = Arm(o, l ? b.raiseL : b.raiseR, b.sweep + (l ? b.sweepL : b.sweepR), b.twist + (l ? b.twistL : b.twistR));
            armTurn[1] = armTurn[0] * Arm(o, b.elbowRaise, back * ElbowPart, 0f);
            armTurn[2] = armTurn[1] * Arm(o, l ? b.handRaiseL : b.handRaiseR, back * (1f - ElbowPart), b.handTwist);
            armAt[0] = arm[arms].At;
            for (int i = 1; i < ArmBones; i++) armAt[i] = armAt[i - 1] + armTurn[i - 1] * Drawn(arm[arms + i].At - arm[arms + i - 1].At, o, length);
            for (int i = 0; i < ArmBones; i++) Put(arm[arms + i], armTurn[i], armAt[i], length);
            if (!feathered) return;

            // The feathers: how the sheet lies where each comes out of it (`handed`: which way round out, back and up stand
            // on this side), and the feather on it.
            float handed = Vector3.Dot(Vector3.Cross(o, -fwd), up);
            for (int i = 0; i < Feathers; i++)
            {
                Vector3 at = quill[first + i].At + quill[first + i].Along * Edge[i];
                Vector3 outward = Sheet(at + o * LieReach, arms, o, length) - Sheet(at - o * LieReach, arms, o, length);
                Vector3 backward = Sheet(at - fwd * LieReach, arms, o, length) - Sheet(at + fwd * LieReach, arms, o, length);
                comesOut[i] = Sheet(at, arms, o, length);
                along[i] = outward.normalized;
                over[i] = (Vector3.Cross(outward, backward) * handed).normalized;
            }
            for (int i = 0; i < Feathers; i++)
            {
                int k = first + i;
                float inner = i / (Feathers - 1f);      // 0 the tip's .. 1 by the body
                bend[k] += (-load * Mathf.Lerp(BendTip, BendBody, inner) - bend[k]) * (1f - Mathf.Exp(-dt / Mathf.Lerp(LateTip, LateBody, inner)));
                Vector3 u = lie[i] = Even(over, i).normalized, a = Even(along, i), d = quill[k].Along;
                a = (a - u * Vector3.Dot(a, u)).normalized;
                float aside = (ShutAt[i] - lies[k]) * t - b.spread * Mathf.Lerp(SpreadTip, SpreadBody, inner) - drawn * BeatClose * lies[k];
                feather[i] = Quaternion.LookRotation(Vector3.Cross(u, a) * -handed, u) * modelToLook
                             * Toward(o, -fwd, aside) * Toward(d, up, (i > 0 ? BendRoot * bend[k] : 0f) + ShutLift[i] * t);
                float half = Vector3.Distance(vane[k].At, quill[k].At);
                middle[i] = comesOut[i] + feather[i] * (d * half + Toward(d, up, bend[k]) * d * (half * 0.238f));
            }
            for (int i = 0; i < Feathers; i++)
            {
                int k = first + i;
                Vector3 d = quill[k].Along, across = feather[i] * (Vector3.Cross(up, d) * handed), upper = feather[i] * up;
                Vector3 next = middle[Mathf.Min(i + 1, Feathers - 1)] - middle[Mathf.Max(i - 1, 0)];
                float roll = Mathf.Clamp(Mathf.Atan2(Vector3.Dot(next, upper), Vector3.Dot(next, across)) * Mathf.Rad2Deg, -ShingleMost, ShingleMost);
                Quaternion q = Toward(across, upper, roll * Shingle * (1f - t)) * feather[i];
                float far = 1f - (1f - ShutLength) * t;
                Vector3 at = comesOut[i] - lie[i] * (ShutDrop * t) - q * d * (Edge[i] * far + ShutSlide[i] * t);
                Put(quill[k], q, at, far);
                Put(vane[k], q * Toward(d, up, bend[k]), at + q * d * (Vector3.Distance(vane[k].At, quill[k].At) * far), far);
            }
        }

        // Where the arm's sheet carries a point of the wing at rest (the root's space).
        Vector3 Sheet(Vector3 p, int arms, Vector3 o, float length)
        {
            float x = Vector3.Dot(p, o), fore = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(ForearmFrom, ForearmTo, x)), hand = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(HandFrom, HandTo, x));
            Vector3 On(int i) => armAt[i] + armTurn[i] * Drawn(p - arm[arms + i].At, o, length);
            return On(0) * (1f - fore) + On(1) * (fore - hand) + On(2) * hand;
        }

        static Vector3 Even(Vector3[] v, int i) =>
            v[Mathf.Max(i - 1, 0)] * LieEven + v[i] * (1f - 2f * LieEven) + v[Mathf.Min(i + 1, Feathers - 1)] * LieEven;

        // ------------------------------------------------------------------ the wing tips (R875: the wind off them)

        Vector3 tipL, tipR;
        Transform tipBoneL, tipBoneR;

        // Kept in the outermost feather's own space (the hand's on a model without the feathers' bones, as far out from there as
        // the wing reaches).
        void FindTips()
        {
            if (feathered)
            {
                Vector3 End(int k) => root.TransformPoint(vane[k].At + (vane[k].At - quill[k].At) * 1.34f);
                tipBoneL = vane[0].Bone;
                tipBoneR = vane[Feathers].Bone;
                tipL = tipBoneL.InverseTransformPoint(End(0));
                tipR = tipBoneR.InverseTransformPoint(End(Feathers));
                return;
            }
            tipBoneL = arm[ArmBones - 1].Bone;
            tipBoneR = arm[2 * ArmBones - 1].Bone;
            tipL = tipBoneL.InverseTransformPoint(tipBoneL.position + left * 0.9f);
            tipR = tipBoneR.InverseTransformPoint(tipBoneR.position - left * 0.9f);
        }

        /// <summary>The tip of a wing (the longest feather's end) in the world, as posed.</summary>
        public Vector3 WingTip(bool leftWing) => !Whole ? root.position : leftWing ? tipBoneL.TransformPoint(tipL) : tipBoneR.TransformPoint(tipR);
    }
}
