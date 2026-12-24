using System;
using UnityEngine;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// Poses the skinned Mixamo skeleton from the physics bodies after interpolation.
    /// Entries are ordered parent-first; intermediate spine bones blend between two bodies.
    /// While the pawn wears a chess piece's model (RagdollPawn.Piece), PoseAsPiece poses it instead.
    /// </summary>
    [DefaultExecutionOrder(100)]
    public class RagdollVisualSync : MonoBehaviour
    {
        [Serializable]
        public struct Entry
        {
            public Transform bone;
            public int driverA;
            public int driverB;
            public float blend;
            public bool setPosition;
            public Vector3 positionOffset;
            public Quaternion rotationOffset;
        }

        public RagdollPawn pawn;
        public Entry[] entries = Array.Empty<Entry>();

        // Cartoon arms. On a wall the hands are placed on holds up to five arm-lengths away
        // (RagdollPawn.ApplyClimbPose), so the arm stubs are drawn out to meet them. Each arm bone
        // hangs off a helper that copies its arm body's pose and is scaled along the body's X axis,
        // which is the axis the stub lies on; scale 1 is exactly the old rigid arm.
        Transform[] stretch;
        float[] restLength;

        // A chess piece is drawn from the same bodies as the pawn, but as a stiffer wooden thing with its
        // parts where its model has them (PoseAsPiece):
        // - its chest turns half as far from its hips as the chest body does, its head half as far again
        //   from the chest: the bodies' full 30 + 40 degrees folded the tall pieces in two in a dive;
        // - each arm turns about the piece's own shoulder (the rook's far out, the king's low and deep in),
        //   and the mitten keeps to the arm: centred off the hand ball, it swung off the stub;
        // - each foot turns half as far, about its own middle, and never goes up into the base or in under
        //   the other foot, which is where the pawn's foot bodies take wide or small-footed pieces' feet.
        const float PieceWaistBend = 0.5f;
        const float PieceHeadBend = 0.5f;
        const float PieceFootTurn = 0.5f;
        const float PieceFootLift = 0.02f;
        // R145 (승규 님 10-15, a screen recording of the rook: "뛸 때 팔이 너무 왔다갔다 거려 좀 줄여줘 … 팔 연결 부분 쪽이
        // 찢어져서 비어보이는 현상 수정해줘", "이거 끌고 다닐 때 빈 공간이 발생해", for every piece): the arm bodies swing
        // far as it runs, and a stub turned that far about its shoulder left the body (a gap there) and hid behind its mitten,
        // so the mitten seemed to float off on its own. Unless the arms reach for something (grabbing, climbing), each arm is
        // drawn turned only PieceArmSwing of the way from its rest pose on the chest, at most PieceArmMost degrees, and its
        // mitten sits at the stub's end. Dragging something, the stub is drawn out to the mitten (up to PieceArmDraw) instead
        // of the mitten leaving its end.
        const float PieceArmSwing = 0.35f;
        const float PieceArmMost = 30f;
        const float PieceArmDraw = 1.5f;
        static readonly string[] PieceMarks = { "LeftShoulder", "LeftWrist", "RightShoulder", "RightWrist", "LeftFoot", "RightFoot" };
        bool pieceLook;
        Vector3[] restAt;          // per arm and foot entry: its body at rest, in this transform's space
        Vector3[] restInParent;    // per arm and hand entry: the arm body at rest in the chest's space;
                                   // per foot entry: the foot body at rest in the hips' space
        Vector3 restHeadInChest;
        Vector3[] pieceShift;      // per arm, hand and foot entry, rest space: the piece's own joint - the pawn's
        float[] pieceReach;        // per arm entry: the pawn arm's rest length / the piece stub's
        Quaternion[] handInArm;    // per hand entry: the hand body's rest rotation in its arm's
        Quaternion[] armRest;      // per arm entry: the arm body's rest rotation in the chest body's
        Vector3[] handRest;        // per hand entry: the hand body at rest in its arm body's space
        readonly Quaternion[] armDrawn = new Quaternion[2];   // this frame's drawn arm, left and right
        readonly Quaternion[] unroll = { Quaternion.identity, Quaternion.identity };   // takes this frame's roll out of each arm (Unroll)
        readonly Quaternion[] aside = { Quaternion.identity, Quaternion.identity };    // turns this frame's arm out of the body (OutOfBody)
        readonly Vector3[] shoulder = new Vector3[2];
        float loose;                                          // how limp the pawn's arms are drawn: 1 lying, 0 up
        float rightShare;                                     // how free the drawn sword arm is (RightArmFree, eased off)

        void Awake() => Setup();

        void Setup()
        {
            if (stretch != null) return;
            stretch = new Transform[entries.Length];
            restLength = new float[entries.Length];
            restAt = new Vector3[entries.Length];
            restInParent = new Vector3[entries.Length];
            pieceShift = new Vector3[entries.Length];
            pieceReach = new float[entries.Length];
            handInArm = new Quaternion[entries.Length];
            armRest = new Quaternion[entries.Length];
            handRest = new Vector3[entries.Length];
            Transform hips = pawn.bodies[(int)BodyId.Hips].transform, chest = pawn.bodies[(int)BodyId.Chest].transform;
            restHeadInChest = chest.InverseTransformPoint(pawn.bodies[(int)BodyId.Head].position);
            for (int i = 0; i < entries.Length; i++)
            {
                Entry e = entries[i];
                if (IsHand(e))
                {
                    Transform armBody = pawn.bodies[e.driverA - 1].transform;
                    handInArm[i] = Quaternion.Inverse(armBody.rotation) * pawn.bodies[e.driverA].rotation;
                    handRest[i] = armBody.InverseTransformPoint(pawn.bodies[e.driverA].position);
                    restInParent[i] = chest.InverseTransformPoint(armBody.position);
                }
                if (IsFoot(e))
                {
                    restAt[i] = transform.InverseTransformPoint(pawn.bodies[e.driverA].position);
                    restInParent[i] = hips.InverseTransformPoint(pawn.bodies[e.driverA].position);
                }
                bool arm = e.driverA == (int)BodyId.ArmL || e.driverA == (int)BodyId.ArmR;
                if (!arm || !e.setPosition || e.bone == null) continue;
                Transform body = pawn.bodies[e.driverA].transform;
                Transform hand = pawn.bodies[e.driverA + 1].transform;
                restAt[i] = transform.InverseTransformPoint(body.position);
                restInParent[i] = chest.InverseTransformPoint(body.position);
                armRest[i] = Quaternion.Inverse(chest.rotation) * body.rotation;
                restLength[i] = Vector3.Distance(body.position, hand.position);
                if (restLength[i] < 1e-4f) continue;
                // The hand bone is a child of the arm bone in the Mixamo rig. It is posed in world space
                // every frame anyway, but under a stretched parent the ball would stretch too.
                foreach (Entry other in entries)
                    if (other.bone != null && other.bone != e.bone && other.bone.IsChildOf(e.bone))
                        other.bone.SetParent(transform, true);
                // R669 (승규 님 11-15: "손은 있는데 팔이 없어"): the bone keeps its own world scale under the helper. The
                // JY-piece-rig skeletons sit under an Armature scaled 100 (their meshes are in 1/100 units), so a bone
                // moved over with its local scale of 1 skinned the whole arm stub to a point and only the mittens showed.
                Vector3 boneScale = e.bone.lossyScale;
                var helper = new GameObject(e.bone.name + " Stretch").transform;
                helper.SetParent(transform, false);
                helper.SetPositionAndRotation(body.position, body.rotation);
                e.bone.SetParent(helper, false);
                e.bone.localPosition = e.positionOffset;
                e.bone.localRotation = e.rotationOffset;
                Vector3 helperScale = helper.lossyScale;
                e.bone.localScale = new Vector3(boneScale.x / helperScale.x, boneScale.y / helperScale.y, boneScale.z / helperScale.z);
                stretch[i] = helper;
            }
        }

        /// <summary>
        /// R1171: what takes the roll out of an arm that has turned by <paramref name="turn"/> from its rest pose, in the arm
        /// body's own space. The arm joints are free, so in a fall an arm rolls about the line it lies on, half a turn and
        /// more. Sleeve, cuff and mitten are round about that line: a roll never shows on them, but the skin of a body that
        /// runs over into its arms is wrung by it at the shoulder. So arm and hand are drawn pointing where their bodies
        /// point, without the roll.
        /// </summary>
        static Quaternion Unroll(Quaternion turn)
        {
            float size = Mathf.Sqrt(turn.x * turn.x + turn.w * turn.w);
            return size < 1e-4f ? Quaternion.identity : new Quaternion(-turn.x / size, 0f, 0f, turn.w / size);
        }

        // How far a limp arm turns from its line, which is straight out from the shoulder, before its mitten would sink into
        // the pawn: into the round head above it or the wide skirt below it, and past the chest in front and behind.
        const float LooseUpDown = 55f, LooseFrontBack = 115f, LooseEase = .15f;

        /// <summary>
        /// R1171: the turn that lays a limp arm on the body, for one that points along <paramref name="way"/> (the chest's space;
        /// <paramref name="outward"/>: -1 left, 1 right). A pawn's own parts pass through one another and the arm joints are
        /// free, so for a good part of every fall an arm hung inside the body: it was gone, or its cut end or its mitten came
        /// out somewhere else, and a skin that runs over into its arms was sucked in after it. The deeper the arm goes, the
        /// longer it stays lying where it went in; about to come out on the other side it swings round there on the outside,
        /// so it never jumps.
        /// </summary>
        static Quaternion OutOfBody(Vector3 way, float outward, float share)
        {
            float across = Mathf.Sqrt(way.y * way.y + way.z * way.z);
            if (share <= 0f || across < 1e-4f) return Quaternion.identity;
            float angle = Mathf.Atan2(across, way.x * outward) * Mathf.Rad2Deg;
            float front = Mathf.Abs(way.z) / across;
            float most = Mathf.Lerp(LooseUpDown, LooseFrontBack, front * front * front);
            if (angle <= most) return Quaternion.identity;
            float deep = (angle - most) / (180f - most);
            float drawn = most * (1f - deep * deep * deep * deep);
            return Quaternion.AngleAxis((drawn - angle) * share, Vector3.Cross(new Vector3(outward, 0f, 0f), way));
        }

        static int SideOf(Entry e) => e.driverA == (int)BodyId.ArmL || e.driverA == (int)BodyId.HandL ? 0 : 1;

        static bool IsHand(Entry e) => e.setPosition && e.bone != null && (e.driverA == (int)BodyId.HandL || e.driverA == (int)BodyId.HandR);
        static bool IsFoot(Entry e) => e.setPosition && e.bone != null && (e.driverA == (int)BodyId.FootL || e.driverA == (int)BodyId.FootR);

        /// <summary>
        /// Wear a piece's model: <paramref name="look"/> is its prefab root (Resources/PieceModels), whose
        /// children mark, in the pawn's rest space, where each arm stub leaves the body (LeftShoulder,
        /// RightShoulder), where its mitten begins (LeftWrist, RightWrist) and the middle of each foot
        /// (LeftFoot, RightFoot). Without all six the pawn's own pose stays.
        /// </summary>
        public void SetPieceLook(Transform look, float scale = 1f)
        {
            // R668: the model is drawn scaled about the ground under the pawn (RagdollPawn.PieceScale.cs); its marks with it.
            Vector3 Mark(string name) => look.Find(name).localPosition * scale;
            Setup();
            ClearPieceLook();
            if (look == null) return;
            foreach (string mark in PieceMarks)
                if (look.Find(mark) == null) return;
            pieceLook = true;
            for (int i = 0; i < entries.Length; i++)
            {
                Entry e = entries[i];
                if (IsFoot(e))
                {
                    pieceShift[i] = Mark((e.driverA == (int)BodyId.FootL ? "Left" : "Right") + "Foot") - restAt[i];
                    continue;
                }
                if (stretch[i] == null) continue;
                string side = e.driverA == (int)BodyId.ArmL ? "Left" : "Right";
                Vector3 shoulder = Mark(side + "Shoulder"), wrist = Mark(side + "Wrist");
                pieceShift[i] = shoulder - restAt[i];
                pieceReach[i] = restLength[i] / Mathf.Max(0.02f, Mathf.Abs(wrist.x - shoulder.x));
                for (int j = 0; j < entries.Length; j++)
                    if (IsHand(entries[j]) && entries[j].driverA == e.driverA + 1) pieceShift[j] = pieceShift[i];
                // Under its stretch helper, which now sits on the piece's shoulder.
                e.bone.localPosition = e.positionOffset - pieceShift[i];
            }
        }

        /// <summary>Back to the pawn's own pose.</summary>
        public void ClearPieceLook()
        {
            if (!pieceLook) return;
            pieceLook = false;
            for (int i = 0; i < entries.Length; i++)
            {
                pieceShift[i] = Vector3.zero;
                if (stretch[i] != null) entries[i].bone.localPosition = entries[i].positionOffset;
            }
        }

        /// <summary>After the skeleton is drawn this frame: what is held in a drawn hand is placed now, not a frame behind it.</summary>
        public event Action Posed;

        void LateUpdate()
        {
            // A per-screen hit stop (R111, online): the picture holds still while the bodies go on.
            if (pawn.VisualHeld) return;
            if (pieceLook)
            {
                PoseAsPiece();
                Posed?.Invoke();
                return;
            }
            PoseAsPawn();
            Posed?.Invoke();
        }

        void PoseAsPawn()
        {
            var bodies = pawn.bodies;
            Quaternion chest = bodies[(int)BodyId.Chest].transform.rotation;
            // Reaching arms (a dive), one that somebody may be pulling at, and one that holds a sword or strikes a pose
            // stay where their bodies are.
            float limp = pawn.Diving || pawn.BeingHeld ? 0f : 1f - pawn.StateFactor;
            loose = Mathf.MoveTowards(loose, limp, Time.deltaTime / LooseEase);
            for (int i = 0; i < entries.Length; i++)
            {
                Entry e = entries[i];
                Transform a = bodies[e.driverA].transform;
                if (stretch != null && stretch[i] != null)
                {
                    float k = 1f;
                    if (pawn.ArmsStretched)
                        k = Mathf.Max(1f, Vector3.Distance(a.position, bodies[e.driverA + 1].transform.position) / restLength[i]);
                    int side = SideOf(e);
                    float outward = Mathf.Sign(restInParent[i].x);
                    Vector3 way = Quaternion.Inverse(chest) * (a.rotation * new Vector3(outward, 0f, 0f));
                    unroll[side] = Unroll(Quaternion.Inverse(chest * armRest[i]) * a.rotation);
                    float free = side == 0 ? pawn.LeftArmShare : pawn.RightArmFree ? 1f : 0f;
                    aside[side] = chest * OutOfBody(way, outward, loose * (1f - free)) * Quaternion.Inverse(chest);
                    shoulder[side] = a.position;
                    stretch[i].SetPositionAndRotation(a.position, aside[side] * a.rotation * unroll[side]);
                    stretch[i].localScale = new Vector3(k, 1f, 1f);
                    continue;
                }
                if (IsHand(e))
                {
                    // Its arm comes before it in the entries; the hand's body lies along the same line at rest.
                    int side = SideOf(e);
                    Vector3 fromShoulder = a.TransformPoint(unroll[side] * e.positionOffset) - shoulder[side];
                    e.bone.SetPositionAndRotation(shoulder[side] + aside[side] * fromShoulder,
                        aside[side] * a.rotation * unroll[side] * e.rotationOffset);
                    continue;
                }
                Quaternion rotation = e.driverB >= 0
                    ? Quaternion.Slerp(a.rotation, bodies[e.driverB].transform.rotation, e.blend)
                    : a.rotation;
                if (e.setPosition) e.bone.SetPositionAndRotation(a.TransformPoint(e.positionOffset), rotation * e.rotationOffset);
                else e.bone.rotation = rotation * e.rotationOffset;
            }
        }

        /// <summary>The worn piece, from the same bodies (see the fields above).</summary>
        void PoseAsPiece()
        {
            var bodies = pawn.bodies;
            Transform hips = bodies[(int)BodyId.Hips].transform, chestBody = bodies[(int)BodyId.Chest].transform;
            Quaternion hipsTurn = hips.rotation;
            Quaternion chest = Quaternion.Slerp(hipsTurn, chestBody.rotation, PieceWaistBend);
            Vector3 waist = chestBody.position;
            // Reaching for something the arms go where their bodies are; otherwise they are calmed (R145).
            bool reaching = pawn.ArmsStretched || pawn.Grabbing;
            // The sword arm is drawn free at once (the sword is in its hand) and calmed again over a moment.
            rightShare = pawn.RightArmFree ? 1f : Mathf.MoveTowards(rightShare, 0f, Time.deltaTime / 0.12f);
            for (int i = 0; i < entries.Length; i++)
            {
                Entry e = entries[i];
                Transform a = bodies[e.driverA].transform;
                switch ((BodyId)e.driverA)
                {
                    case BodyId.Hips when e.driverB == (int)BodyId.Chest:
                        // Spine, Spine1: part of the way to the drawn chest.
                        e.bone.rotation = Quaternion.Slerp(hipsTurn, chest, e.blend) * e.rotationOffset;
                        break;
                    case BodyId.Chest:
                        e.bone.SetPositionAndRotation(waist + chest * e.positionOffset, chest * e.rotationOffset);
                        break;
                    case BodyId.Head:
                    {
                        Quaternion head = chest * Quaternion.Slerp(Quaternion.identity,
                            Quaternion.Inverse(chestBody.rotation) * a.rotation, PieceHeadBend);
                        e.bone.SetPositionAndRotation(waist + chest * restHeadInChest + head * e.positionOffset, head * e.rotationOffset);
                        break;
                    }
                    case BodyId.ArmL:
                    case BodyId.ArmR:
                        if (stretch[i] == null) goto default;
                        {
                            float k = 1f;
                            float reach = Vector3.Distance(a.position, bodies[e.driverA + 1].position) / restLength[i];
                            if (pawn.ArmsStretched) k = Mathf.Max(1f, reach);
                            else if (pawn.Grabbing) k = Mathf.Clamp(reach, 1f, PieceArmDraw);
                            Quaternion inChest = Quaternion.Inverse(chestBody.rotation) * a.rotation;
                            // 10-25 (승규 님: "이 모션이랑 팔 각도를 자연스럽게"): a sword arm goes all the way with its cut.
                            // 10-26: and a skill's free arm with its pose (LeftArmShare); each eases back to calm, so the
                            // arm does not pop down when a skill lets it go.
                            float share = e.driverA == (int)BodyId.ArmR ? rightShare : pawn.LeftArmShare;
                            if (!reaching && share < 1f)
                            {
                                Quaternion swing = Quaternion.Slerp(Quaternion.identity, Quaternion.Inverse(armRest[i]) * inChest, PieceArmSwing);
                                Quaternion calm = armRest[i] * Quaternion.RotateTowards(Quaternion.identity, swing, PieceArmMost);
                                inChest = share > 0f ? Quaternion.Slerp(calm, inChest, share) : calm;
                            }
                            Quaternion arm = chest * inChest * Unroll(Quaternion.Inverse(armRest[i]) * inChest);
                            armDrawn[e.driverA == (int)BodyId.ArmL ? 0 : 1] = arm;
                            // About the piece's shoulder; drawn out so the stub still meets the mitten at the hand.
                            stretch[i].SetPositionAndRotation(waist + chest * (restInParent[i] + pieceShift[i]), arm);
                            stretch[i].localScale = new Vector3(1f + (k - 1f) * pieceReach[i], 1f, 1f);
                        }
                        break;
                    case BodyId.HandL:
                    case BodyId.HandR:
                        if (!IsHand(e)) goto default;
                        {
                            // Held to the arm, as far along it as the hand ball is (out on a hold while climbing).
                            Transform armBody = bodies[e.driverA - 1].transform;
                            Quaternion arm = armDrawn[e.driverA == (int)BodyId.HandL ? 0 : 1];
                            Vector3 along = Quaternion.Inverse(armBody.rotation) * (a.position - armBody.position);
                            // R145: at the stub's end unless the arm reaches (then the stub is drawn out to it, up to
                            // PieceArmDraw while dragging).
                            if (!reaching) along = handRest[i];
                            else if (!pawn.ArmsStretched && along.magnitude > handRest[i].magnitude * PieceArmDraw)
                                along = along.normalized * handRest[i].magnitude * PieceArmDraw;
                            e.bone.SetPositionAndRotation(
                                waist + chest * (restInParent[i] + pieceShift[i]) + arm * (along + handInArm[i] * e.positionOffset - pieceShift[i]),
                                arm * handInArm[i] * e.rotationOffset);
                        }
                        break;
                    case BodyId.FootL:
                    case BodyId.FootR:
                        if (!IsFoot(e)) goto default;
                        {
                            Vector3 moved = Quaternion.Inverse(hipsTurn) * (a.position - hips.position) - restInParent[i];
                            moved.y = Mathf.Min(moved.y, PieceFootLift);
                            moved.x = restInParent[i].x < 0f ? Mathf.Min(moved.x, 0f) : Mathf.Max(moved.x, 0f);
                            Quaternion foot = hipsTurn * Quaternion.Slerp(Quaternion.identity, Quaternion.Inverse(hipsTurn) * a.rotation, PieceFootTurn);
                            e.bone.SetPositionAndRotation(
                                hips.position + hipsTurn * (restInParent[i] + moved + pieceShift[i]) + foot * (e.positionOffset - pieceShift[i]),
                                foot * e.rotationOffset);
                        }
                        break;
                    default:
                    {
                        Quaternion rotation = e.driverB >= 0
                            ? Quaternion.Slerp(a.rotation, bodies[e.driverB].transform.rotation, e.blend)
                            : a.rotation;
                        if (e.setPosition) e.bone.SetPositionAndRotation(a.TransformPoint(e.positionOffset), rotation * e.rotationOffset);
                        else e.bone.rotation = rotation * e.rotationOffset;
                        break;
                    }
                }
            }
        }
    }
}
