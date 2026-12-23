using UnityEngine;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// The royal eagle's skeleton (Assets/Art/Tutorial/Models/TU_Eagle.fbx: v1's bones() in ArtSource/Tutorial/tu_eagle_v1.py,
    /// kept by name and rest pose in the carved R1105 eagle, ArtSource/Tutorial/EagleRemodel/tu_eagle_v2.py stage_rig())
    /// posed from code, for the practice yard's eagles (R870, YardEagle): the same bones, axes and wing-beat shape as the
    /// tutorial's opening (TutorialIntro, which keeps its own copy of these numbers untouched - the user has seen that
    /// opening and it stays as it is; only the folded wing changed in both with the R1105 model, see Fold). No animation
    /// clips: each bone is turned about the model's own axes from its rest pose (wings spread, legs straight down), a
    /// child's turn on top of its parent's.
    ///
    /// Also the rider: a pawn sat astride the back (PoseRider), as in the opening - thighs round the body, shins down its
    /// sides, hands on the neck feathers - teleported there every frame (the pawn's own keys are off meanwhile).
    /// </summary>
    public sealed class EagleRig
    {
        /// <summary>The body's middle above the floor standing on bent legs (TutorialIntro.StandHeight).</summary>
        public const float StandHeight = 0.84f;
        /// <summary>The power stroke's share of a wing beat.</summary>
        public const float DownShare = 0.56f;
        // On the back between the wings, in the model's own axes (forward z, up y): TutorialIntro.SeatLocal.
        static readonly Vector3 SeatLocal = new Vector3(0f, 0.5f, -0.05f);

        enum B { Neck1, Neck2, Head, Tail, HumerusL, ForearmL, HandL, ThighL, ShankL, FootL, HumerusR, ForearmR, HandR, ThighR, ShankR, FootR, Count }
        static readonly string[] BoneNames = { "Neck1", "Neck2", "Head", "Tail", "Humerus_L", "Forearm_L", "Hand_L", "Thigh_L", "Shank_L", "Foot_L",
                                               "Humerus_R", "Forearm_R", "Hand_R", "Thigh_R", "Shank_R", "Foot_R" };

        readonly Transform root;
        readonly Transform[] bone = new Transform[(int)B.Count];
        readonly Quaternion[] rest = new Quaternion[(int)B.Count];
        Vector3 fwd = Vector3.forward, up = Vector3.up, left = Vector3.left;   // the model's own axes in the root's space
        Quaternion modelToLook = Quaternion.identity;

        /// <summary>Every bone was found (an FBX imported without its skeleton poses nothing).</summary>
        public bool Whole { get; }

        /// <summary>Binds the skeleton under `model`. The model is put at the origin unturned for a moment to read its
        /// axes (the FBX comes in with Blender's own axes under it; only the signs are read, so another import still
        /// flies head first, back up).</summary>
        public EagleRig(Transform model)
        {
            root = model;
            var all = model.GetComponentsInChildren<Transform>(true);
            bool whole = true;
            for (int i = 0; i < BoneNames.Length; i++)
            {
                foreach (var t in all)
                    if (t.name == BoneNames[i]) { bone[i] = t; break; }
                whole &= bone[i] != null;
            }
            Whole = whole;
            if (!whole) return;
            foreach (var skin in model.GetComponentsInChildren<SkinnedMeshRenderer>(true)) skin.updateWhenOffscreen = true;
            model.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            Vector3 P(B b) => bone[(int)b].position;
            Vector3 toHead = P(B.Head) - P(B.Tail), toLeft = P(B.HumerusL) - P(B.HumerusR);
            fwd = Mathf.Abs(toHead.z) >= Mathf.Abs(toHead.y) ? new Vector3(0f, 0f, Mathf.Sign(toHead.z)) : new Vector3(0f, Mathf.Sign(toHead.y), 0f);
            left = new Vector3(Mathf.Sign(toLeft.x), 0f, 0f);
            Vector3 toBack = (P(B.HumerusL) + P(B.HumerusR)) * 0.5f - (P(B.ThighL) + P(B.ThighR)) * 0.5f;
            up = fwd.z != 0f ? new Vector3(0f, Mathf.Sign(toBack.y), 0f) : new Vector3(0f, 0f, Mathf.Sign(toBack.z));
            modelToLook = Quaternion.Inverse(Quaternion.LookRotation(fwd, up));
            for (int i = 0; i < rest.Length; i++) rest[i] = bone[i].rotation;
            // The wing tips (R875), kept in each hand bone's own space: at rest the wings are spread, so a tip is out
            // along the wing from the hand, as far as the model's mesh reaches.
            float half = 0f;
            foreach (var skin in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (skin.sharedMesh == null) continue;
                Bounds box = skin.sharedMesh.bounds;
                for (int i = 0; i < 8; i++)
                {
                    Vector3 corner = box.center + Vector3.Scale(box.extents, new Vector3((i & 1) == 0 ? -1f : 1f, (i & 2) == 0 ? -1f : 1f, (i & 4) == 0 ? -1f : 1f));
                    half = Mathf.Max(half, Mathf.Abs(Vector3.Dot(skin.transform.TransformPoint(corner), left)));
                }
            }
            float reach = half - Mathf.Abs(Vector3.Dot(P(B.HandL), left));
            if (reach < 0.2f || reach > 2.5f) reach = 0.9f;
            tipL = bone[(int)B.HandL].InverseTransformPoint(P(B.HandL) + left * (reach * 0.94f));
            tipR = bone[(int)B.HandR].InverseTransformPoint(P(B.HandR) - left * (reach * 0.94f));
        }

        Vector3 tipL, tipR;

        /// <summary>The tip of a wing (the longest feather's end) in the world, as posed.</summary>
        public Vector3 WingTip(bool leftWing) =>
            !Whole ? root.position : leftWing ? bone[(int)B.HandL].TransformPoint(tipL) : bone[(int)B.HandR].TransformPoint(tipR);

        // ------------------------------------------------------------------ the pose

        /// <summary>Everything that turns, in degrees (TutorialIntro.Bird).
        ///   Wing: the upper arm at the shoulder - raise (up from level), sweep (back toward the tail), twist (leading edge
        ///   down); the forearm at the elbow - elbow (back; a folding wing brings it forward, so negative) and elbowRaise;
        ///   the hand at the wrist - handRaise, handSweep (back), handTwist.
        ///   Leg: thigh, shank and foot, each forward from the one above.
        ///   Neck: neckYaw turns it round at its root, neckPitch bends it and nods the head; curl drew v1's long neck back
        ///   and its head down into the S a perched bird holds (the R1105 model, its neck inside the hood, does not show
        ///   it - see Apply); headPitch (nose down), headYaw and headRoll are the head's own.</summary>
        public struct Bird
        {
            public float raiseL, raiseR, sweep, twist, elbow, elbowRaise, handRaiseL, handRaiseR, handSweep, handTwist;
            // R874, added to the shared ones for one wing only (a turn's inner wing drawn in), and the tail's swing aside.
            public float sweepL, sweepR, twistL, twistR, elbowL, elbowR, handSweepL, handSweepR, tailYaw;
            public float thighL, thighR, shankL, shankR, footL, footR;
            public float neckPitch, neckYaw, curl, headPitch, headYaw, headRoll, tailPitch, tailRoll;

            public void Legs(float thigh, float shank, float foot) { thighL = thighR = thigh; shankL = shankR = shank; footL = footR = foot; }
        }

        // Leg shapes (thigh, shank, foot): tucked against the belly in flight, thrown forward with the toes open to land,
        // standing, folded under it (TutorialIntro's numbers).
        public static readonly Vector3 Tucked = new Vector3(62f, -118f, 50f), Reaching = new Vector3(58f, -22f, -30f),
                                       Standing = new Vector3(34f, -56f, 22f), Squatting = new Vector3(62f, -112f, 50f);

        public static void Legs(ref Bird b, Vector3 a, Vector3 c, float x)
        {
            var l = Vector3.LerpUnclamped(a, c, x);
            b.Legs(l.x, l.y, l.z);
        }

        /// <summary>The glide it holds between beats: wings a little above level, hands higher, elbow and wrist just bent.</summary>
        public static void Glide(ref Bird b, float air)
        {
            b.raiseL = b.raiseR = 9f + 1.5f * air;
            b.handRaiseL = b.handRaiseR = 7f;
            b.sweep = 5f; b.elbow = -8f; b.handSweep = 9f; b.twist = 2f;
        }

        /// <summary>The wings from the shape they hold to folded against the body (x 0..1). R1105: the carved eagle's wing
        /// is one plate a metre deep, so it folds by sweeping straight back along the flank, turned leading edge up so the
        /// feathers hang over the side and the hand crosses over the tail (v1's Z-fold, raise -22 sweep 58 elbow -112 hand
        /// -6 / 128, swung that plate's feathers out sideways); half folded it is a stoop's swept wing. TutorialIntro.Fold and
        /// ArtSource/Tutorial/EagleRemodel/tu_eagle_v2.py FOLD hold the same numbers.</summary>
        public static void Fold(ref Bird b, float x)
        {
            b.raiseL = b.raiseR = Mathf.Lerp(b.raiseL, -18f, x);
            b.sweep = Mathf.Lerp(b.sweep, 90f, x);
            b.elbow = Mathf.Lerp(b.elbow, -20f, x);
            b.elbowRaise = Mathf.Lerp(b.elbowRaise, 0f, x);
            b.handRaiseL = b.handRaiseR = Mathf.Lerp(b.handRaiseL, -10f, x);
            b.handSweep = Mathf.Lerp(b.handSweep, 40f, x);
            b.twist = Mathf.Lerp(b.twist, -60f, x);
            b.handTwist = Mathf.Lerp(b.handTwist, 0f, x);
        }

        /// <summary>One wing beat at phase (in beats) blended in by weight over the shape the wings hold otherwise
        /// (TutorialIntro.Beat): a slower power stroke with the arm stretched, the leading edge down and the hand bent up by
        /// the air, a quicker recovery with the elbow and wrist folded. rise: the body lifted by it (m); kick: its nod
        /// (degrees, nose up on the power stroke).</summary>
        public static void Beat(ref Bird b, float phase, float weight, float mid, float reach, out float rise, out float kick)
        {
            float p = Mathf.Repeat(phase, 1f), angle, speed;
            if (p < DownShare) { float x = p / DownShare; angle = Mathf.Cos(x * Mathf.PI); speed = -Mathf.Sin(x * Mathf.PI); }
            else { float x = (p - DownShare) / (1f - DownShare); angle = -Mathf.Cos(x * Mathf.PI); speed = Mathf.Sin(x * Mathf.PI); }
            float upStroke = Mathf.Max(0f, speed), downStroke = Mathf.Max(0f, -speed);
            b.raiseL = b.raiseR = Mathf.Lerp(b.raiseL, mid + reach * angle, weight);
            b.sweep = Mathf.Lerp(b.sweep, 15f * upStroke - 6f * downStroke, weight);
            b.twist = Mathf.Lerp(b.twist, 9f * downStroke - 15f * upStroke, weight);
            b.elbow = Mathf.Lerp(b.elbow, -30f * upStroke, weight);
            b.elbowRaise = Mathf.Lerp(b.elbowRaise, 5f * downStroke - 7f * upStroke, weight);
            b.handRaiseL = b.handRaiseR = Mathf.Lerp(b.handRaiseL, 17f * downStroke - 22f * upStroke, weight);
            b.handSweep = Mathf.Lerp(b.handSweep, 52f * upStroke, weight);
            b.handTwist = Mathf.Lerp(b.handTwist, 8f * downStroke - 12f * upStroke, weight);
            rise = -0.085f * Mathf.Cos((p - 0.3f) * Mathf.PI * 2f) * weight;
            kick = -2.4f * speed * weight;
        }

        /// <summary>The body at `pos` with its nose along the level heading `yawDegrees`, pitched (degrees, &gt; 0 nose down)
        /// and rolled (&gt; 0 left wing down) about its own axes, then the bones from `b`.</summary>
        public void Apply(Vector3 pos, float yawDegrees, float pitch, float roll, in Bird b)
        {
            if (!Whole) return;
            Quaternion look = Quaternion.Euler(0f, yawDegrees, 0f) * Quaternion.Euler(pitch, 0f, roll);
            root.SetPositionAndRotation(pos, look * modelToLook);

            Vector3 nod = Vector3.Cross(up, fwd), tilt = Vector3.Cross(fwd, -up);
            Quaternion body = root.rotation;
            var r = rest;
            var bones = bone;
            void Set(B which, Quaternion turned) => bones[(int)which].rotation = body * turned * r[(int)which];
            Quaternion Wing(Vector3 out_, float raise, float sweep, float twist) =>
                Quaternion.AngleAxis(raise, Vector3.Cross(out_, up)) * Quaternion.AngleAxis(sweep, Vector3.Cross(out_, -fwd)) * Quaternion.AngleAxis(twist, tilt);
            Quaternion Nod(float degrees) => Quaternion.AngleAxis(degrees, nod);
            Quaternion Yaw(float degrees) => Quaternion.AngleAxis(degrees, up);

            Quaternion q = Wing(left, b.raiseL, b.sweep + b.sweepL, b.twist + b.twistL);
            Set(B.HumerusL, q);
            q *= Wing(left, b.elbowRaise, b.elbow + b.elbowL, 0f);
            Set(B.ForearmL, q);
            Set(B.HandL, q * Wing(left, b.handRaiseL, b.handSweep + b.handSweepL, b.handTwist));
            q = Wing(-left, b.raiseR, b.sweep + b.sweepR, b.twist + b.twistR);
            Set(B.HumerusR, q);
            q *= Wing(-left, b.elbowRaise, b.elbow + b.elbowR, 0f);
            Set(B.ForearmR, q);
            Set(B.HandR, q * Wing(-left, b.handRaiseR, b.handSweep + b.handSweepR, b.handTwist));

            q = Nod(-b.thighL); Set(B.ThighL, q);
            q *= Nod(-b.shankL); Set(B.ShankL, q);
            Set(B.FootL, q * Nod(-b.footL));
            q = Nod(-b.thighR); Set(B.ThighR, q);
            q *= Nod(-b.shankR); Set(B.ShankR, q);
            Set(B.FootR, q * Nod(-b.footR));

            // The neck (R1105, for the v2 model whose neck lies inside its carved hood): Neck1, the neck's root at the
            // gold collar, only turns it round - hood, collar and all, so a look aside never twists the throat; Neck2
            // bends it by its share of the pitch; the head nods and turns on it. The whole neckYaw and neckPitch, as v1.
            // The curl is not shown: drawn back on Neck2 and given back on the head, it folded the hood's rim into a
            // kink under the chin (the user saw the head bent too far in the practice yard).
            // tu_eagle_v2.py neck_turns() poses the model the same way to check it.
            q = Yaw(b.neckYaw);
            Set(B.Neck1, q);
            q *= Nod(b.neckPitch * 0.65f);
            Set(B.Neck2, q);
            Set(B.Head, q * Yaw(b.headYaw) * Nod(b.neckPitch * 0.35f + b.headPitch) * Quaternion.AngleAxis(b.headRoll, fwd));
            Set(B.Tail, Yaw(b.tailYaw) * Nod(-b.tailPitch) * Quaternion.AngleAxis(b.tailRoll, fwd));
        }

        /// <summary>The body's turn in the world with the model's axes taken out (forward = nose, up = back).</summary>
        public Quaternion Body => root.rotation * Quaternion.Inverse(modelToLook);

        /// <summary>Where a rider's hips go: on the back between the wings, sunk a little into the feathers (`drop` m more).</summary>
        public Vector3 Seat(float drop)
        {
            Quaternion body = Body;
            return root.TransformPoint(Quaternion.Inverse(modelToLook) * SeatLocal) + body * Vector3.up * (0.1f + drop);
        }

        /// <summary>The middle between the two feet (the talons), in the world.</summary>
        public Vector3 Feet => Whole ? (bone[(int)B.FootL].position + bone[(int)B.FootR].position) * 0.5f : root.position;

        /// <summary>The head bone's place (for the camera, a cry's sound).</summary>
        public Vector3 Head => Whole ? bone[(int)B.Head].position : root.position;

        // ------------------------------------------------------------------ the rider

        readonly YardRiderPose rider = new YardRiderPose();

        /// <summary>
        /// Sits `pawn` astride the back (TutorialIntro.Seat and PoseRider): the pawn is teleported onto the seat facing
        /// the heading, then each body part is turned from its bind pose down the pawn's own chain (hips, chest, head,
        /// arms, legs) about its joint - thighs spread round the body with the knees forward, shins down its sides, leaning
        /// into the wind with both hands out on the neck feathers. lean: forward (degrees); arms: the upper arms' swing
        /// (-72 ahead on the neck, -165 up in the air); flail 0..1; look: the head's turn; drop: m into the seat.
        /// </summary>
        public void Ride(RagdollPawn pawn, float lean, float arms, float flail, float look, float drop, Vector3 offset = default)
        {
            if (pawn == null || !Whole) return;
            rider.Sit(pawn, Body, Seat(drop) + offset, lean, arms, flail, look);
        }
    }

    // The same joint pivots drive both the eagle rider and the ground and water riders.
    sealed class YardRiderPose
    {
        readonly Vector3[] bindAt = new Vector3[RagdollPawn.Count], pivot = new Vector3[RagdollPawn.Count], nowAt = new Vector3[RagdollPawn.Count];
        readonly Quaternion[] bindTurn = new Quaternion[RagdollPawn.Count], turned = new Quaternion[RagdollPawn.Count];

        public void Sit(RagdollPawn pawn, Quaternion body, Vector3 seat, float lean, float arms, float flail, float look)
        {
            Vector3 heading = body * Vector3.forward;
            heading.y = 0f;
            heading = heading.sqrMagnitude > 1e-4f ? heading.normalized : Vector3.forward;
            pawn.Teleport(seat, heading);
            // The pawn leans and banks with the eagle under it, most of the way.
            Quaternion tilt = Quaternion.Slerp(Quaternion.identity, body * Quaternion.Inverse(Quaternion.LookRotation(heading, Vector3.up)), 0.8f);

            var bodies = pawn.bodies;
            var joints = pawn.joints;
            Vector3 right = Vector3.Cross(Vector3.up, heading);
            for (int i = 0; i < RagdollPawn.Count; i++)
            {
                if (bodies[i] == null) return;
                var t = bodies[i].transform;
                bindAt[i] = t.position;
                bindTurn[i] = t.rotation;
                pivot[i] = i > 0 && joints[i] != null ? t.TransformPoint(joints[i].anchor) : bindAt[i];
            }
            float time = Time.time;
            Quaternion Forward(float degrees) => Quaternion.AngleAxis(degrees, right);
            for (int i = 0; i < RagdollPawn.Count; i++)
            {
                float out_ = Mathf.Sign(Vector3.Dot(pivot[i] - bindAt[0], right));       // +1: the right side's limb
                float swing = flail * 28f * Mathf.Sin(time * 17f + i * 1.7f);
                Quaternion local;
                switch (i)
                {
                    case 0: local = Forward(lean * 0.4f); break;                                                    // hips
                    case 1: local = Forward(lean * 0.6f + 8f); break;                                                // chest
                    case 2: local = Quaternion.AngleAxis(look, Vector3.up) * Forward(-lean - 6f); break;            // head: level
                    case 3: case 5: local = Quaternion.AngleAxis(-out_ * 10f, Vector3.up) * Forward(arms + swing); break;   // upper arms
                    case 4: case 6: local = Forward(-16f + swing * 0.5f); break;                                     // hands
                    case 7: case 9: local = Quaternion.AngleAxis(out_ * 55f, heading) * Forward(-38f + swing * 0.3f); break;   // thighs astride
                    default: local = Quaternion.AngleAxis(-out_ * 35f, heading) * Forward(48f); break;              // shins down the sides
                }
                int parent = RagdollPawn.ParentOf[i];
                turned[i] = parent < 0 ? tilt * local : turned[parent] * local;
                Vector3 joint = parent < 0 ? seat : nowAt[parent] + turned[parent] * (pivot[i] - bindAt[parent]);
                nowAt[i] = joint + turned[i] * (bindAt[i] - pivot[i]);
                Quaternion turn = turned[i] * bindTurn[i];
                bodies[i].transform.SetPositionAndRotation(nowAt[i], turn);
                bodies[i].position = nowAt[i];
                bodies[i].rotation = turn;
            }
        }
    }
}
