using System.Collections.Generic;
using UnityEngine;

namespace ChessFight.Gameplay
{
    /// <summary>
    /// The royal eagle (Assets/Art/Tutorial/Models/TU_Eagle.fbx) posed from code: the one skeleton, wing beat, folded wing,
    /// face and gestures of the practice yard's eagles (RagdollLab EagleRig), the course eagles (PawnRush CourseEagleRig) and
    /// the tutorial's opening (TutorialIntro) - each had a copy of its own until R1151. No animation clips: every bone is
    /// turned about the model's own axes from its rest pose (wings spread level, legs straight down), a child's turn on top
    /// of its parent's.
    ///
    /// R1151 (dy 12-23: "자연스럽게 날아다니는 독수리", 12-24: "독수리 원화도 도착했어. 이걸로 멀티뷰부터 제대로 생성하고"): the bird of
    /// the original art, made in one piece from drawings of it on all sides and parted only where it has to move
    /// (ArtSource/Tutorial/EagleR1151/FromArt). What moves:
    ///   the wing      EagleBody.Wing.cs: the arm's three bones and nine long feathers under its edge, so the wing opens and
    ///                 shuts like a fan; the air bends the feathers up on the stroke down and lets them trail on the way up
    ///   the neck      the head sits on a ball in its collar: nodded against the body's lean, then turned about its own
    ///                 upright, so that it looks round level however the body stands
    ///   the legs      each slides up into its feathered trouser as it is drawn up; the toes curl, each along its own line
    ///   the tail      its two sides drawn in as it stands and out as it brakes
    ///   the face      EagleBody.Face.cs; the gestures (its emotes) EagleBody.Gestures.cs
    /// FromArt/pose2.py poses the model the same way for its pictures: change both.
    /// </summary>
    public partial class EagleBody
    {
        /// <summary>The body's middle above the floor standing on bent legs.</summary>
        public const float StandHeight = 0.99f;
        /// <summary>How it stands: the body leant back this far (degrees nose down, so up), the head level again on it.</summary>
        public const float StandPitch = -36f, StandNeck = 36f;
        // Standing, its feet end this far ahead of the body's middle; their joints are this high over the ground (m).
        const float FeetAhead = 0.14f, SoleUnder = 0.244f;
        /// <summary>The power stroke's share of a wing beat.</summary>
        public const float DownShare = 0.56f;
        // On the back between the wings behind the head's feathers, and the middle of the head at rest, in the model's own
        // axes (forward z, up y).
        static readonly Vector3 SeatLocal = new Vector3(0f, 0.36f, -0.28f), HeadLocal = new Vector3(0f, 0.5f, 0.6f);

        // The bones it cannot do without (Needed of them), then what the R1151 model has besides.
        enum B
        {
            Neck1, Neck2, Head, Tail, HumerusL, ForearmL, HandL, ThighL, ShankL, FootL, HumerusR, ForearmR, HandR, ThighR, ShankR, FootR,
            Chest, Medal, TailL, TailR, ToesL, ClawsL, HeelL, SpurL, OuterL, OuterClawL, InnerL, InnerClawL, ToesR, ClawsR, HeelR, SpurR, OuterR, OuterClawR, InnerR, InnerClawR,
            Jaw, Crest, EyeL, EyeR, LidL, LidR, UnderL, UnderR, BrowL, BrowR, BrowInL, BrowInR, BrowOutL, BrowOutR, MouthL, MouthR, Count
        }
        const int Needed = (int)B.Chest;
        static readonly string[] BoneNames =
        {
            "Neck1", "Neck2", "Head", "Tail", "Humerus_L", "Forearm_L", "Hand_L", "Thigh_L", "Shank_L", "Foot_L",
            "Humerus_R", "Forearm_R", "Hand_R", "Thigh_R", "Shank_R", "Foot_R",
            "Chest", "Medal", "TailS_L", "TailS_R", "Toe1_L", "Claw1_L", "Toe2_L", "Claw2_L", "Toe3_L", "Claw3_L", "Toe4_L", "Claw4_L",
            "Toe1_R", "Claw1_R", "Toe2_R", "Claw2_R", "Toe3_R", "Claw3_R", "Toe4_R", "Claw4_R",
            "Jaw", "CrestMid", "Eye_L", "Eye_R", "LidUp_L", "LidUp_R", "LidLo_L", "LidLo_R",
            "Brow_L", "Brow_R", "BrowIn_L", "BrowIn_R", "BrowOut_L", "BrowOut_R", "Mouth_L", "Mouth_R",
        };

        // The tail was modelled open (0): each side lies this far in when it is shut, and every step of tailSpread draws it out
        // by so much, a little past that at most (degrees).
        const float TailShut = -42f, TailStep = 9f, TailMost = 8f;
        // The head comes up a little as it is bent down past how it stands or is tilted, or its bib would dig into the collar (m a
        // degree of each, and at most).
        const float HeadRise = 0.0055f, HeadRiseTilt = 0.0050f, HeadRiseMost = 0.10f;

        // A leg at rest, seen from the side: how long its two bones are and how far forward of straight down each points
        // (degrees); aside: how far further out than the hip the foot is (m, along the model's left).
        struct Reach { public float Thigh, Shank, ThighAt, ShankAt, Aside; }

        struct Joint
        {
            public Transform Bone;
            public Quaternion Rest;       // its turn with the model at rest at the origin
            public Vector3 At;            // its place under its parent at rest
        }

        readonly Transform root;
        readonly Joint[] joints = new Joint[(int)B.Count];
        const int Toes = 4;                                                            // of a foot: ahead, behind, to the outer side, to the inner
        readonly Vector3[] toeAhead = new Vector3[2 * Toes];                            // which way each points, left foot first
        Vector3 fwd = Vector3.forward, up = Vector3.up, left = Vector3.left;            // the model's own axes in the root's space
        Quaternion modelToLook = Quaternion.identity, now = Quaternion.identity, heading = Quaternion.identity;
        Reach legL, legR;
        float medal, medalSpeed;
        Vector3 headAt;                                                                // the middle of the head in its bone's space

        /// <summary>Every bone it cannot do without was found (an FBX imported without its skeleton poses nothing).</summary>
        public bool Whole { get; }

        /// <summary>The model has the face's bones (R1151).</summary>
        public bool HasFace => joints[(int)B.EyeL].Bone != null;

        /// <summary>Binds the skeleton under `model`. The model is put at the origin unturned for a moment to read its
        /// axes (the FBX comes in with Blender's own axes under it; only the signs are read, so another import still
        /// flies head first, back up).</summary>
        public EagleBody(Transform model)
        {
            root = model;
            var named = new Dictionary<string, Transform>();
            foreach (var t in model.GetComponentsInChildren<Transform>(true))
                if (!named.ContainsKey(t.name)) named.Add(t.name, t);
            bool whole = true;
            for (int i = 0; i < BoneNames.Length; i++)
                if (!named.TryGetValue(BoneNames[i], out joints[i].Bone) && i < Needed) whole = false;
            Whole = whole;
            if (!whole) return;
            // It flies far from where the mesh was bound: its bounds follow the bones.
            foreach (var skin in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                skin.updateWhenOffscreen = true;
                FindPads(skin);
            }
            model.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            Vector3 toHead = P(B.Head) - P(B.Tail), toLeft = P(B.HumerusL) - P(B.HumerusR);
            fwd = Mathf.Abs(toHead.z) >= Mathf.Abs(toHead.y) ? new Vector3(0f, 0f, Mathf.Sign(toHead.z)) : new Vector3(0f, Mathf.Sign(toHead.y), 0f);
            left = new Vector3(Mathf.Sign(toLeft.x), 0f, 0f);
            Vector3 toBack = (P(B.HumerusL) + P(B.HumerusR)) * 0.5f - (P(B.ThighL) + P(B.ThighR)) * 0.5f;
            up = fwd.z != 0f ? new Vector3(0f, Mathf.Sign(toBack.y), 0f) : new Vector3(0f, 0f, Mathf.Sign(toBack.z));
            modelToLook = Quaternion.Inverse(Quaternion.LookRotation(fwd, up));
            legL = Measure(B.ThighL);
            legR = Measure(B.ThighR);
            for (int i = 0; i < joints.Length; i++) Rest(ref joints[i]);
            for (int k = 0; k < 2 * Toes; k++)
            {
                Transform toe = joints[(int)B.ToesL + 2 * k].Bone, claw = joints[(int)B.ClawsL + 2 * k].Bone;
                Vector3 along = toe != null && claw != null ? claw.position - toe.position : fwd;
                toeAhead[k] = (along - up * Vector3.Dot(along, up)).normalized;
            }
            headAt = joints[(int)B.Head].Bone.InverseTransformPoint(root.TransformPoint(Quaternion.Inverse(modelToLook) * HeadLocal));
            BindWings(named);
            FindTips();
        }

        Vector3 P(B b) => joints[(int)b].Bone.position;

        static void Rest(ref Joint j)
        {
            if (j.Bone == null) return;
            j.Rest = j.Bone.rotation;
            j.At = j.Bone.localPosition;
        }

        Reach Measure(B thigh)
        {
            Vector3 a = P(thigh + 1) - P(thigh), b = P(thigh + 2) - P(thigh + 1);
            float af = Vector3.Dot(a, fwd), ad = Vector3.Dot(a, -up), bf = Vector3.Dot(b, fwd), bd = Vector3.Dot(b, -up);
            return new Reach
            {
                Thigh = Mathf.Sqrt(af * af + ad * ad), Shank = Mathf.Sqrt(bf * bf + bd * bd),
                ThighAt = Mathf.Atan2(af, ad) * Mathf.Rad2Deg, ShankAt = Mathf.Atan2(bf, bd) * Mathf.Rad2Deg,
                Aside = Vector3.Dot(a + b, left),
            };
        }

        // ------------------------------------------------------------------ the pose

        /// <summary>Everything that turns, in degrees.
        ///   Wing: the upper arm at the shoulder - raise (up from level), sweep (back toward the tail), twist (leading edge
        ///   down); the forearm at the elbow - elbow (back; a folding wing brings it forward, so negative) and elbowRaise;
        ///   the hand at the wrist - handRaise, handSweep (back), handTwist. The ones with L or R are for that wing (added to
        ///   the shared ones where there are both). fold: how far shut (0..1, the feathers' fan); spread: the feathers opened
        ///   a little more (+) or closed; load: the air on them (-1 a full stroke down .. 1 the way up).
        ///   Leg: thigh, shank and foot, each forward from the one above; toes: curled (+) or open. stand: how much it stands
        ///   (0..1): the feet stay flat on the ground whatever the body does above them, bending the legs; ground: the place
        ///   on it under the body's middle (world); stepL, stepR: that foot lifted off it (m).
        ///   Neck: neckYaw turns it, neckPitch bends it and nods the head; headPitch (nose down), headYaw and headRoll are the
        ///   head's own. (curl: the S of the first model's long neck; the ones since R1105 do not show it.)
        ///   Tail: tailPitch (tip down), tailRoll, tailYaw, tailSpread (each side out), tailCup (its sides down).
        ///   The face's own on top of its mood: jaw (open), crest (up), lid (down), eyeYaw and eyePitch (right and down).
        ///   breath: the chest's. lying: on its breast (0..1), the medal under it instead of hanging.</summary>
        public struct Bird
        {
            public float raiseL, raiseR, sweep, twist, elbow, elbowRaise, handRaiseL, handRaiseR, handSweep, handTwist;
            // R874, added to the shared ones for one wing only (a turn's inner wing drawn in), and the tail's swing aside.
            public float sweepL, sweepR, twistL, twistR, elbowL, elbowR, handSweepL, handSweepR, foldL, foldR, tailYaw;
            public float fold, spread, load;
            public float thighL, thighR, shankL, shankR, footL, footR, toes;
            public float stand, stepL, stepR;
            public Vector3 ground;
            public float neckPitch, neckYaw, curl, headPitch, headYaw, headRoll, tailPitch, tailRoll, tailSpread, tailCup;
            public float jaw, crest, lid, eyeYaw, eyePitch, breath, lying;

            public void Legs(float thigh, float shank, float foot) { thighL = thighR = thigh; shankL = shankR = shank; footL = footR = foot; }
        }

        // Leg shapes (thigh, shank, foot; all 0: straight down under a level body): drawn back under the tail in flight, thrown
        // forward with the toes open to land, standing, folded under it. In the air the feathered trouser moves little (the thigh from
        // -40 to -10: further forward it would pull at the feathers under the tail); it is the bare leg that goes forward or back.
        public static readonly Vector3 Tucked = new Vector3(-36f, -52f, -8f), Reaching = new Vector3(-12f, 24f, -18f),
                                       Standing = new Vector3(-35f, -2f, 0f), Squatting = new Vector3(34f, -94f, 44f);

        public static void Legs(ref Bird b, Vector3 a, Vector3 c, float x)
        {
            var l = Vector3.LerpUnclamped(a, c, x);
            b.Legs(l.x, l.y, l.z);
        }

        /// <summary>The glide it holds between beats: wings a little above level, hands higher, the air holding the feathers up.</summary>
        public static void Glide(ref Bird b, float air)
        {
            b.raiseL = b.raiseR = 10f + 1.5f * air;
            b.handRaiseL = b.handRaiseR = 9f;
            b.sweep = 1f; b.elbow = -1f; b.handSweep = 2f; b.twist = 2f;
            b.load = -0.22f;
            b.tailSpread = 3.4f; b.tailCup = 2f;
        }

        // The folded arm: the wing lies back along the flank, its feathers shut over one another and slid in under it
        // (EagleBody.Wing), the tail shut between the two.
        const float FoldRaise = -74f, FoldSweep = 84f;

        /// <summary>The wings from the shape they hold to folded against the body (x 0..1): first drawn back level with the
        /// feathers shut like a fan, then laid down on the flanks.</summary>
        public static void Fold(ref Bird b, float x)
        {
            float drawn = Mathf.SmoothStep(0f, 1f, x / 0.85f), laid = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.35f, 1f, x));
            b.raiseL = Mathf.Lerp(b.raiseL, FoldRaise, laid);
            b.raiseR = Mathf.Lerp(b.raiseR, FoldRaise, laid);
            Draw(ref b, drawn, FoldSweep, 0f, 0f);
            b.fold = Mathf.Max(b.fold, x);
        }

        /// <summary>The wings drawn in for a stoop (x 0..1): swept back half shut and held level.</summary>
        public static void Tuck(ref Bird b, float x)
        {
            b.raiseL = Mathf.Lerp(b.raiseL, -6f, x);
            b.raiseR = Mathf.Lerp(b.raiseR, -6f, x);
            Draw(ref b, x, 66f, -18f, 50f);
            b.fold = Mathf.Max(b.fold, 0.7f * x);
        }

        static void Draw(ref Bird b, float x, float sweep, float elbow, float handSweep)
        {
            b.sweep = Mathf.Lerp(b.sweep, sweep, x);
            b.elbow = Mathf.Lerp(b.elbow, elbow, x);
            b.elbowRaise = Mathf.Lerp(b.elbowRaise, 0f, x);
            b.handRaiseL = Mathf.Lerp(b.handRaiseL, 0f, x);
            b.handRaiseR = Mathf.Lerp(b.handRaiseR, 0f, x);
            b.handSweep = Mathf.Lerp(b.handSweep, handSweep, x);
            b.twist = Mathf.Lerp(b.twist, 0f, x);
            b.handTwist = Mathf.Lerp(b.handTwist, 0f, x);
            b.spread = Mathf.Lerp(b.spread, 0f, x);
            b.load = Mathf.Lerp(b.load, 0f, x);
            b.tailSpread = Mathf.Lerp(b.tailSpread, 0f, x);
            b.tailCup = Mathf.Lerp(b.tailCup, 0f, x);
        }

        /// <summary>One wing out of the folded pose (x 0..1), held raised by `raise` and as open as `open` (0 the elbow only .. 1
        /// spread): a wave, a stretch.</summary>
        public static void Unfold(ref Bird b, bool leftWing, float x, float raise, float open)
        {
            float sweep = (Mathf.Lerp(70f, 4f, open) - FoldSweep) * x, elbow = Mathf.Lerp(-20f, -6f, open) * x, hand = Mathf.Lerp(30f, 6f, open) * x;
            if (leftWing) { b.raiseL = Mathf.Lerp(b.raiseL, raise, x); b.sweepL += sweep; b.elbowL += elbow; b.handSweepL += hand; b.foldL -= x * open; }
            else { b.raiseR = Mathf.Lerp(b.raiseR, raise, x); b.sweepR += sweep; b.elbowR += elbow; b.handSweepR += hand; b.foldR -= x * open; }
        }

        /// <summary>One wing beat at phase (in beats) blended in by weight over the shape the wings hold otherwise: a slower
        /// power stroke with the arm stretched, the leading edge down and the hand bent up by the air, a quicker recovery
        /// with the elbow and wrist folded; the hand runs a little behind the arm. rise: the body lifted by it (m); kick: its
        /// nod (degrees, nose up on the power stroke).</summary>
        public static void Beat(ref Bird b, float phase, float weight, float mid, float reach, out float rise, out float kick)
        {
            float p = Mathf.Repeat(phase, 1f), angle, speed = Speed(p);
            if (p < DownShare) angle = Mathf.Cos(p / DownShare * Mathf.PI);
            else angle = -Mathf.Cos((p - DownShare) / (1f - DownShare) * Mathf.PI);
            float hand = Speed(Mathf.Repeat(p - 0.055f, 1f));
            float upStroke = Mathf.Max(0f, speed), downStroke = Mathf.Max(0f, -speed), handUp = Mathf.Max(0f, hand), handDown = Mathf.Max(0f, -hand);
            b.raiseL = b.raiseR = Mathf.Lerp(b.raiseL, mid + reach * angle, weight);
            b.sweep = Mathf.Lerp(b.sweep, 16f * upStroke - 5f * downStroke, weight);
            b.twist = Mathf.Lerp(b.twist, 9f * downStroke - 14f * upStroke, weight);
            b.elbow = Mathf.Lerp(b.elbow, -34f * upStroke - 2f * downStroke, weight);
            b.elbowRaise = Mathf.Lerp(b.elbowRaise, 5f * downStroke - 9f * upStroke, weight);
            b.handRaiseL = b.handRaiseR = Mathf.Lerp(b.handRaiseL, 15f * handDown - 26f * handUp, weight);
            b.handSweep = Mathf.Lerp(b.handSweep, 58f * handUp, weight);
            b.handTwist = Mathf.Lerp(b.handTwist, 9f * handDown - 16f * handUp, weight);
            b.spread = Mathf.Lerp(b.spread, 4f * handDown - 8f * handUp, weight);
            b.load = Mathf.Lerp(b.load, speed, weight);
            b.tailSpread = Mathf.Lerp(b.tailSpread, 1.2f, weight);
            rise = -0.085f * Mathf.Cos((p - 0.3f) * Mathf.PI * 2f) * weight;
            kick = -2.4f * speed * weight;
        }

        // How fast the wing goes in a beat: -1 at the middle of the stroke down .. 1 at the middle of the way up.
        static float Speed(float p) => p < DownShare ? -Mathf.Sin(p / DownShare * Mathf.PI) : Mathf.Sin((p - DownShare) / (1f - DownShare) * Mathf.PI);

        /// <summary>The body at `pos` with its nose along the level heading `yawDegrees`, pitched (degrees, &gt; 0 nose down)
        /// and rolled (&gt; 0 left wing down) about its own axes, then the bones from `b`.</summary>
        public void Apply(Vector3 pos, float yawDegrees, float pitch, float roll, in Bird b) =>
            Apply(pos, Quaternion.Euler(0f, yawDegrees, 0f) * Quaternion.Euler(pitch, 0f, roll), b);

        /// <summary>The same with the body turned to `look` (forward = nose, up = back).</summary>
        public void Apply(Vector3 pos, Quaternion look, in Bird b)
        {
            if (!Whole) return;
            float dt = Mathf.Min(Time.deltaTime, 0.1f);
            root.SetPositionAndRotation(pos, look * modelToLook);
            now = root.rotation;
            // (degrees nose down, left wing down: what hangs from it and the air under its wings go by them)
            float pitch = -Mathf.Asin(Mathf.Clamp((look * Vector3.forward).y, -1f, 1f)) * Mathf.Rad2Deg;
            float roll = Mathf.Asin(Mathf.Clamp((look * Vector3.right).y, -1f, 1f)) * Mathf.Rad2Deg;
            Vector3 nose = look * Vector3.forward;
            if (b.stand > 0f && nose.x * nose.x + nose.z * nose.z > 1e-4f) heading = Quaternion.LookRotation(new Vector3(nose.x, 0f, nose.z), Vector3.up);
            FaceStep(dt, b);

            // The air on the feathers: the beat's, and more under the lower wing of a banked body.
            Wing(true, b, b.load - roll / 300f, dt);
            Wing(false, b, b.load + roll / 300f, dt);
            Leg(B.ThighL, B.ToesL, b.thighL, b.shankL, b.footL, legL, b.stepL, b);
            Leg(B.ThighR, B.ToesR, b.thighR, b.shankR, b.footR, legR, b.stepR, b);

            Quaternion chest = Toward(fwd, up, b.breath);
            Set(B.Chest, chest);
            // The medal hangs from the collar: on the breast, off it as the nose goes down, swinging on.
            medalSpeed += ((Mathf.Clamp(pitch, 0f, 70f) * (1f - b.lying) - medal) * 50f - medalSpeed * 2.6f) * dt;
            medal += medalSpeed * dt;
            if (medal < 0f) { medal = 0f; medalSpeed *= -0.3f; }
            Set(B.Medal, chest * Toward(-up, fwd, medal));

            // The neck: its bones all turn about the middle of the ball the head sits on - nodded against the body's lean, turned
            // about the head's own upright, then what the head does by itself.
            Quaternion q = Nod(b.neckPitch);
            Set(B.Neck1, q);
            q *= Yaw(b.neckYaw + b.headYaw + face[(int)F.HeadYaw]);
            Set(B.Neck2, q);
            float nod = b.headPitch + face[(int)F.HeadPitch], tilt = b.headRoll + face[(int)F.HeadRoll];
            q *= Nod(nod) * Quaternion.AngleAxis(tilt, fwd);
            Set(B.Head, q);
            Raise(B.Head, q, 1000f * Mathf.Min(HeadRise * Mathf.Max(0f, b.neckPitch + nod - StandNeck) + HeadRiseTilt * Mathf.Abs(tilt), HeadRiseMost));
            PoseFace(q, b);

            q = Yaw(b.tailYaw) * Nod(-b.tailPitch) * Quaternion.AngleAxis(b.tailRoll, fwd);
            Set(B.Tail, q);
            // (drawn out as it brakes with its tip down, and a little as it banks)
            float open = Mathf.Min(TailShut + TailStep * (b.tailSpread + 0.11f * Mathf.Max(0f, b.tailPitch) * (1f - b.fold) + Mathf.Abs(roll) / 19f), TailMost), cup = 2.4f * b.tailCup;
            Set(B.TailL, q * Toward(-fwd, left, open) * Toward(up, left, cup));
            Set(B.TailR, q * Toward(-fwd, left, -open) * Toward(up, left, -cup));
        }

        // Turns `from` toward `to` (they stand square to each other) by so many degrees.
        static Quaternion Toward(Vector3 from, Vector3 to, float degrees) => Quaternion.AngleAxis(degrees, Vector3.Cross(from, to));
        Quaternion Yaw(float degrees) => Quaternion.AngleAxis(degrees, up);
        Quaternion Nod(float degrees) => Quaternion.AngleAxis(degrees, Vector3.Cross(up, fwd));

        void Set(B which, Quaternion turned) => Set(joints[(int)which], turned);
        void Set(in Joint j, Quaternion turned) { if (j.Bone != null) j.Bone.rotation = now * turned * j.Rest; }

        void Leg(B thigh, B toes, float t, float s, float f, in Reach leg, float step, in Bird b)
        {
            float aside = 0f, curl = b.toes;
            if (b.stand > 0f) Stand(thigh, leg, step, b, ref t, ref s, ref aside);
            Quaternion q = Toward(-up, left, aside) * Nod(-t);
            Set(thigh, q);
            q *= Nod(-s);
            Set(thigh + 1, q);
            q *= Nod(-f);
            // (flat on the ground; one that is lifted hangs its toes a little)
            if (b.stand > 0f) q = Quaternion.Slerp(q, Quaternion.Inverse(now) * heading * modelToLook * Nod(140f * step), b.stand);
            Set(thigh + 2, q);
            for (int i = 0; i < Toes; i++)
            {
                Vector3 ahead = toeAhead[(toes == B.ToesL ? 0 : Toes) + i];
                Quaternion toe = q * Toward(ahead, -up, curl * 0.55f);
                Set(toes + 2 * i, toe);
                Set(toes + 2 * i + 1, toe * Toward(ahead, -up, curl));
            }
        }

        // A leg bent and swung aside so that its foot is where it stands: the thigh's and the shank's angles as Leg takes them.
        void Stand(B thigh, in Reach leg, float step, in Bird b, ref float t, ref float s, ref float aside)
        {
            float outward = Vector3.Dot(P(thigh) - root.position, now * left) + leg.Aside;
            Vector3 foot = b.ground + heading * new Vector3(-outward, SoleUnder + step, FeetAhead);
            Vector3 to = Quaternion.Inverse(now) * (foot - P(thigh));
            float ahead = Vector3.Dot(to, fwd), below = Vector3.Dot(to, -up), beside = Vector3.Dot(to, left) - leg.Aside;
            float down = Mathf.Sqrt(below * below + beside * beside), l1 = leg.Thigh, l2 = leg.Shank;
            float far = Mathf.Clamp(Mathf.Sqrt(ahead * ahead + down * down), Mathf.Abs(l1 - l2) + 0.01f, l1 + l2 - 0.002f);
            float line = Mathf.Atan2(ahead, down) * Mathf.Rad2Deg;
            float knee = Mathf.Acos(Mathf.Clamp((l1 * l1 + far * far - l2 * l2) / (2f * l1 * far), -1f, 1f)) * Mathf.Rad2Deg;
            float ankle = Mathf.Acos(Mathf.Clamp((l2 * l2 + far * far - l1 * l1) / (2f * l2 * far), -1f, 1f)) * Mathf.Rad2Deg;
            float t1 = line + knee - leg.ThighAt;
            t = Mathf.Lerp(t, t1, b.stand);
            s = Mathf.Lerp(s, line - ankle - leg.ShankAt - t1, b.stand);
            aside = Mathf.Atan2(beside, Mathf.Max(0.05f, below)) * Mathf.Rad2Deg * b.stand;
        }

        // ------------------------------------------------------------------ places on it

        /// <summary>The body's turn in the world with the model's axes taken out (forward = nose, up = back).</summary>
        public Quaternion Body => root.rotation * Quaternion.Inverse(modelToLook);

        /// <summary>Where a rider's hips go: on the back between the wings, sunk a little into the feathers (`drop` m more).</summary>
        public Vector3 Seat(float drop)
        {
            Quaternion body = Body;
            return root.TransformPoint(Quaternion.Inverse(modelToLook) * SeatLocal) + body * Vector3.up * (0.1f + drop);
        }

        /// <summary>The middle between the two feet (the talons), in the world.</summary>
        public Vector3 Feet => Whole ? (P(B.FootL) + P(B.FootR)) * 0.5f : root.position;

        /// <summary>One foot (the talons of one leg), in the world.</summary>
        public Vector3 Foot(bool leftFoot) => Whole ? P(leftFoot ? B.FootL : B.FootR) : root.position;

        /// <summary>The middle of its head (for the camera, a cry's sound, what looks at it).</summary>
        public Vector3 Head => Whole ? joints[(int)B.Head].Bone.TransformPoint(headAt) : root.position;
    }
}
