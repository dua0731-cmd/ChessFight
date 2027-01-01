using System.Collections.Generic;
using UnityEngine;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// R1227 (the user 2026-12-28: "뒷발차기를 판정은 그대로 두고 애니메이션도 추가해줘"): the knight's body kicks like a horse. It gathers
    /// itself - rearing back, its front legs up, its hind legs drawn in - then throws its weight forward and shoots both hind
    /// legs out behind, holds them there a moment, folds them in and comes back up as it lands. Drawn only: the bodies, their
    /// colliders, the kick's fan, its moment and its push are what they were, and every PC draws it from the kick's own two
    /// moments (S3Kick): nothing more is sent. The skin is bent here, bone by bone, over the pose the bodies gave it this frame.
    /// </summary>
    public partial class PawnRushSkillFx
    {
        struct KickPose
        {
            public Vector3 face;
            /// <summary>Degrees, + forward and down: the whole body about its hips, its chest and head on top of that.</summary>
            public float pitch, chest, head;
            /// <summary>The front legs, degrees forward and up from where they hang.</summary>
            public float arms;
            /// <summary>The hind legs: metres drawn out (- in) and degrees swung back and up from the body's own down.</summary>
            public float legs, swing;
            /// <summary>Metres up.</summary>
            public float lift;
            /// <summary>R1253, the knight's dance (degrees; 0 as ever): the hind legs apart to the sides, each so far, and one of
            /// them forward, the other back; the front legs out to the sides, each so far, and one up, the other down.</summary>
            public float split, stride, wing, cross;
            /// <summary>How much the front legs, little stubs that stick out sideways, are turned to point where <see cref="arms"/>,
            /// <see cref="wing"/> and <see cref="cross"/> say (0 as ever .. 1), and metres drawn out that way.</summary>
            public float aim, reach;

            public static KickPose Lerp(in KickPose a, in KickPose b, float t) => new KickPose
            {
                face = b.face,
                pitch = Mathf.LerpUnclamped(a.pitch, b.pitch, t), chest = Mathf.LerpUnclamped(a.chest, b.chest, t), head = Mathf.LerpUnclamped(a.head, b.head, t),
                arms = Mathf.LerpUnclamped(a.arms, b.arms, t), legs = Mathf.LerpUnclamped(a.legs, b.legs, t), swing = Mathf.LerpUnclamped(a.swing, b.swing, t),
                lift = Mathf.LerpUnclamped(a.lift, b.lift, t),
                split = Mathf.LerpUnclamped(a.split, b.split, t), stride = Mathf.LerpUnclamped(a.stride, b.stride, t),
                wing = Mathf.LerpUnclamped(a.wing, b.wing, t), cross = Mathf.LerpUnclamped(a.cross, b.cross, t),
                aim = Mathf.LerpUnclamped(a.aim, b.aim, t), reach = Mathf.LerpUnclamped(a.reach, b.reach, t),
            };

            /// <summary>The same with its hind legs apart: to the sides, and one before the other.</summary>
            public KickPose Apart(float split, float stride = 0f)
            {
                var p = this;
                p.split = split;
                p.stride = stride;
                return p;
            }

            /// <summary>The same with its front legs held out so far (m) where <see cref="arms"/> says, so far out to the sides, one over
            /// the other.</summary>
            public KickPose Out(float reach, float wing = 0f, float cross = 0f)
            {
                var p = this;
                p.aim = 1f;
                p.reach = reach;
                p.wing = wing;
                p.cross = cross;
                return p;
            }
        }

        static KickPose KickKey(float pitch, float chest, float head, float arms, float legs, float swing, float lift = 0f) =>
            new KickPose { pitch = pitch, chest = chest, head = head, arms = arms, legs = legs, swing = swing, lift = lift };

        // Reared back; the kick, legs out; the same a little further on; folded in; stood up, a little too far; at rest.
        static readonly KickPose KickRear = KickKey(-20f, -5f, -12f, 70f, -0.03f, -10f), KickCoil = KickKey(-6f, 8f, 10f, 35f, -0.05f, -14f),
            KickOut = KickKey(56f, -12f, -34f, 62f, 0.34f, 30f, 0.1f), KickHeld = KickKey(60f, -12f, -38f, 70f, 0.3f, 34f, 0.12f),
            KickIn = KickKey(26f, 0f, -14f, 40f, 0.02f, 6f, 0.04f), KickUp = KickKey(-7f, -2f, 4f, 0f, 0f, 0f), KickRest = default;

        readonly Dictionary<RagdollPawn, KickPose> kickPoses = new Dictionary<RagdollPawn, KickPose>();

        static KickPose KickAlong(float t, KickPose from, params (float at, KickPose pose)[] keys)
        {
            float was = 0f;
            foreach (var (at, pose) in keys)
            {
                if (t < at) return KickPose.Lerp(from, pose, Mathf.SmoothStep(0f, 1f, (t - was) / Mathf.Max(0.001f, at - was)));
                from = pose;
                was = at;
            }
            return from;
        }

        /// <summary>The gathering, over the kick's own wind-up.</summary>
        void KickGather(RagdollPawn by, float windup)
        {
            if (by == null) return;
            kickPoses[by] = KickRest;
            kit.Run(windup + 0.12f, (fx, d) =>
            {
                if (by == null || by.State != PawnState.Active) return false;
                if (!kickPoses.ContainsKey(by)) return false;   // (the kick has it now)
                var pose = KickAlong(fx.age, KickRest, (windup * 0.6f, KickRear), (windup, KickCoil));
                if (fx.age > windup) pose = KickPose.Lerp(KickCoil, KickRest, (fx.age - windup) / 0.12f);   // (no kick came of it)
                kickPoses[by] = pose;
                WantKick(by, pose);
                return true;
            });
        }

        /// <summary>The kick itself, from wherever the gathering had brought it.</summary>
        void KickThrow(RagdollPawn by, bool hit)
        {
            if (by == null) return;
            if (!kickPoses.TryGetValue(by, out var from)) from = KickRest;
            kickPoses.Remove(by);
            float hold = hit ? 0.2f : 0.16f;
            kit.Run(hold + 0.42f, (fx, d) =>
            {
                if (by == null || by.State != PawnState.Active) return false;
                float t = fx.age;
                // Out in two frames: no easing into a kick.
                WantKick(by, t < 0.05f ? KickPose.Lerp(from, KickOut, Mathf.Sqrt(t / 0.05f))
                    : KickAlong(t - 0.05f, KickOut, (hold - 0.05f, KickHeld), (hold + 0.08f, KickIn), (hold + 0.25f, KickUp), (hold + 0.37f, KickRest)));
                return true;
            });
        }

        /// <summary>When each knight's somersault comes down (Clock).</summary>
        readonly Dictionary<RagdollPawn, float> flipDown = new Dictionary<RagdollPawn, float>();

        const float FlipCrouch = 0.05f, FlipAir = 0.5f, FlipHigh = 0.95f, FlipSettle = 0.16f;

        /// <summary>After a stomp (the user 2026-12-29: "밟기 후 기물이 한 바퀴 돌았으면 좋겠어 판정은 그대로 두고"): it springs off the
        /// flattened one and goes once round forward, tucked, down onto its hooves. Drawn only, as the kick: the bodies stay
        /// where the stomp put them.</summary>
        void StompFlip(RagdollPawn by)
        {
            if (by == null) return;
            flipDown[by] = Clock + FlipCrouch + FlipAir;
            kit.Run(FlipCrouch + FlipAir + FlipSettle, (fx, d) =>
            {
                if (by == null) return false;
                if (by.State != PawnState.Active) { flipDown.Remove(by); return false; }
                float t = fx.age, u = Mathf.Clamp01((t - FlipCrouch) / FlipAir);
                float tuck = Mathf.Sin(Mathf.PI * u);
                if (u > 0f && u < 1f)
                    WantKick(by, KickKey(360f * Mathf.Lerp(u, Mathf.SmoothStep(0f, 1f, u), 0.6f), 16f * tuck, 18f * tuck, 65f * tuck, -0.05f * tuck, 0f,
                        FlipHigh * 4f * u * (1f - u)));
                // Pressed down before it springs, and once more as it comes down.
                float press = u <= 0f ? t / FlipCrouch : u >= 1f ? Mathf.Sin(Mathf.PI * Mathf.Clamp01((t - FlipCrouch - FlipAir) / FlipSettle)) : 0f;
                if (press > 0f) WantStretch(by, new Vector3(1f + 0.08f * press, 1f - 0.16f * press, 1f + 0.08f * press));
                return true;
            });
        }

        /// <summary>Seconds until <paramref name="by"/>'s somersault is down (0: none).</summary>
        float FlipLeft(RagdollPawn by) => by != null && flipDown.TryGetValue(by, out float at) ? Mathf.Clamp(at - Clock, 0f, FlipCrouch + FlipAir) : 0f;

        /// <summary>This frame <paramref name="p"/> is drawn bent so, at the size, turn and stretch asked of it besides.</summary>
        void WantKick(RagdollPawn p, KickPose pose)
        {
            if (p == null || p.skin == null) return;
            if (!giants.TryGetValue(p, out var g)) giants[p] = g = new Giant { p = p };
            pose.face = FlatDir(p.Facing);
            g.kick = pose;
            g.kicking = true;
        }

        /// <summary>A skin's vertices and which of the pawn's eleven bodies each of its bones goes with.</summary>
        sealed class KickSkin
        {
            readonly Mesh mesh;
            readonly Vector3[] v, n, outV, outN;
            readonly BoneWeight[] w;
            readonly Matrix4x4[] bind, now, bent;
            readonly Transform[] bones;
            readonly int[] part;
            readonly float[] toChest;
            readonly Transform[] arm = new Transform[2];
            readonly bool ok;

            public bool For(SkinnedMeshRenderer skin) => skin.sharedMesh == mesh;

            public KickSkin(RagdollPawn p, SkinnedMeshRenderer skin)
            {
                mesh = skin.sharedMesh;
                var sync = p.GetComponent<RagdollVisualSync>();
                if (mesh == null || !mesh.isReadable || sync == null) return;
                v = mesh.vertices;
                n = mesh.normals;
                w = mesh.boneWeights;
                bind = mesh.bindposes;
                bones = skin.bones;
                if (w.Length != v.Length || n.Length != v.Length || bones.Length != bind.Length) return;
                outV = new Vector3[v.Length];
                outN = new Vector3[v.Length];
                now = new Matrix4x4[bones.Length];
                bent = new Matrix4x4[bones.Length];
                part = new int[bones.Length];
                toChest = new float[bones.Length];
                var driven = new Dictionary<Transform, RagdollVisualSync.Entry>();
                foreach (var e in sync.entries)
                    if (e.bone != null) driven[e.bone] = e;
                for (int i = 0; i < bones.Length; i++)
                {
                    var b = bones[i];
                    while (b != null && !driven.ContainsKey(b)) b = b.parent;
                    if (b == null) continue;   // (the hips')
                    var e = driven[b];
                    part[i] = e.driverA;
                    if (e.driverB == (int)BodyId.Chest) toChest[i] = e.blend;
                    if (e.driverA == (int)BodyId.ArmL && arm[0] == null) arm[0] = b;
                    if (e.driverA == (int)BodyId.ArmR && arm[1] == null) arm[1] = b;
                }
                ok = true;
            }

            static Matrix4x4 About(Vector3 at, Quaternion turn) => Matrix4x4.Translate(at) * Matrix4x4.Rotate(turn) * Matrix4x4.Translate(-at);

            /// <summary>Lays <paramref name="pose"/> over the skin as it is posed now, into <paramref name="into"/> (just baked: its
            /// vertices and normals only), in the space <paramref name="world"/> takes to the world.</summary>
            public void Bend(RagdollPawn p, KickPose pose, Mesh into, Matrix4x4 world)
            {
                if (!ok || into.vertexCount != v.Length) return;
                Vector3 side = Vector3.Cross(Vector3.up, pose.face), hips = p.Hips.position, down = -p.Hips.transform.up;
                Quaternion Pitch(float degrees) => Quaternion.AngleAxis(degrees, side);
                Matrix4x4 body = Matrix4x4.Translate(Vector3.up * pose.lift) * About(hips, Pitch(pose.pitch));
                Matrix4x4 chest = body * About(p.bodies[(int)BodyId.Chest].transform.position, Pitch(pose.chest));
                Matrix4x4 head = chest * About(p.bodies[(int)BodyId.Head].transform.position, Pitch(pose.head));
                Matrix4x4 Arm(int i)
                {
                    if (arm[i] == null) return chest;
                    var hung = arm[i].parent != null ? arm[i].parent : arm[i];   // (the stub's shoulder: its stretch helper)
                    if (pose.aim > 0.001f)
                    {
                        AimArm(i, pose, side, down, hung.position);
                        return chest * About(hung.position, Quaternion.Slerp(Pitch(-pose.arms), armTurn[i], pose.aim));
                    }
                    return chest * About(hung.position, Pitch(-pose.arms));
                }
                for (int i = 0; i < bones.Length; i++) now[i] = bones[i] != null ? bones[i].localToWorldMatrix * bind[i] : Matrix4x4.identity;
                Matrix4x4 armL = Arm(0), armR = Arm(1), local = world.inverse, bodyLocal = local * body;
                for (int i = 0; i < bones.Length; i++)
                {
                    Matrix4x4 d;
                    switch ((BodyId)part[i])
                    {
                        case BodyId.Chest: d = chest; break;
                        case BodyId.Head: d = head; break;
                        case BodyId.ArmL: case BodyId.HandL: d = armL; break;
                        case BodyId.ArmR: case BodyId.HandR: d = armR; break;
                        default:
                            d = body;
                            if (toChest[i] > 0f)
                                for (int k = 0; k < 16; k++) d[k] = Mathf.Lerp(body[k], chest[k], toChest[i]);
                            break;
                    }
                    bent[i] = local * d * now[i];
                }
                // The hind legs: from the foot's top, held in the body, to its sole, drawn out.
                float top = float.MaxValue, sole = float.MinValue;
                for (int i = 0; i < v.Length; i++)
                {
                    if (!Foot(w[i].boneIndex0)) continue;
                    outV[i] = Mix(now, w[i], v[i]);
                    float a = Vector3.Dot(outV[i] - hips, down);
                    top = Mathf.Min(top, a);
                    sole = Mathf.Max(sole, a);
                }
                Quaternion swingL = Quaternion.AngleAxis(-pose.split, pose.face) * Pitch(pose.swing - pose.stride),
                    swingR = Quaternion.AngleAxis(pose.split, pose.face) * Pitch(pose.swing + pose.stride);
                Vector3 legL = swingL * down * pose.legs, legR = swingR * down * pose.legs, hip = hips + down * top;
                for (int i = 0; i < v.Length; i++)
                {
                    if (Foot(w[i].boneIndex0))
                    {
                        bool left = part[w[i].boneIndex0] <= (int)BodyId.FootL;
                        Quaternion swing = left ? swingL : swingR;
                        Vector3 x = outV[i], leg = left ? legL : legR;
                        float t = Mathf.Clamp01((Vector3.Dot(x - hips, down) - top) / Mathf.Max(0.01f, (sole - top) * 0.55f));
                        Vector3 out2 = hip + swing * (x - hip) + leg;
                        outV[i] = bodyLocal.MultiplyPoint3x4(Vector3.Lerp(x, out2, t));
                        Vector3 m = MixWay(now, w[i], n[i]);
                        outN[i] = bodyLocal.MultiplyVector(Vector3.Slerp(m, swing * m, t)).normalized;
                        continue;
                    }
                    outV[i] = Mix(bent, w[i], v[i]);
                    outN[i] = MixWay(bent, w[i], n[i]);
                    if (pose.reach == 0f || pose.aim <= 0.001f) continue;
                    int arm4 = ArmOf(w[i].boneIndex0);
                    if (arm4 < 0) continue;
                    // (A front leg drawn out: from its shoulder on, its hoof as big as it is.)
                    float far = Vector3.Dot(Mix(now, w[i], v[i]) - armRoot[arm4], armWay[arm4]) / Mathf.Max(0.01f, armLong[arm4] * 0.7f);
                    outV[i] += (local * chest).MultiplyVector(armOut[arm4] * (pose.reach * Mathf.SmoothStep(0f, 1f, far)));
                }
                into.vertices = outV;
                into.normals = outN;
                into.RecalculateBounds();
            }

            bool Foot(int bone) => part[bone] >= (int)BodyId.ThighL;
            int ArmOf(int bone) => part[bone] == (int)BodyId.ArmL || part[bone] == (int)BodyId.HandL ? 0 : part[bone] == (int)BodyId.ArmR || part[bone] == (int)BodyId.HandR ? 1 : -1;

            // The front legs, each from its shoulder: which way it points now and how long it is; which way it is to point, and the turn there.
            readonly Vector3[] armRoot = new Vector3[2], armWay = new Vector3[2], armOut = new Vector3[2];
            readonly float[] armLong = new float[2];
            readonly Quaternion[] armTurn = new Quaternion[2];

            void AimArm(int i, KickPose pose, Vector3 side, Vector3 down, Vector3 root)
            {
                Vector3 hoof = Vector3.zero;
                int many = 0;
                int hand = i == 0 ? (int)BodyId.HandL : (int)BodyId.HandR;
                for (int k = 0; k < v.Length; k++)
                {
                    if (part[w[k].boneIndex0] != hand) continue;
                    hoof += Mix(now, w[k], v[k]);
                    many++;
                }
                Vector3 way = many > 0 ? hoof / many - root : down;
                float sign = i == 0 ? -1f : 1f, wing = pose.wing * Mathf.Deg2Rad;
                armRoot[i] = root;
                armLong[i] = Mathf.Max(0.05f, way.magnitude);
                armWay[i] = way.sqrMagnitude > 1e-6f ? way.normalized : down;
                armOut[i] = (Quaternion.AngleAxis(-(pose.arms - sign * pose.cross), side) * down * Mathf.Cos(wing) + side * (sign * Mathf.Sin(wing))).normalized;
                armTurn[i] = Quaternion.FromToRotation(armWay[i], armOut[i]);
            }

            static Vector3 Mix(Matrix4x4[] m, in BoneWeight w, Vector3 x)
            {
                Vector3 r = m[w.boneIndex0].MultiplyPoint3x4(x) * w.weight0;
                if (w.weight1 > 0f) r += m[w.boneIndex1].MultiplyPoint3x4(x) * w.weight1;
                if (w.weight2 > 0f) r += m[w.boneIndex2].MultiplyPoint3x4(x) * w.weight2;
                if (w.weight3 > 0f) r += m[w.boneIndex3].MultiplyPoint3x4(x) * w.weight3;
                return r;
            }

            static Vector3 MixWay(Matrix4x4[] m, in BoneWeight w, Vector3 x)
            {
                Vector3 r = m[w.boneIndex0].MultiplyVector(x) * w.weight0;
                if (w.weight1 > 0f) r += m[w.boneIndex1].MultiplyVector(x) * w.weight1;
                if (w.weight2 > 0f) r += m[w.boneIndex2].MultiplyVector(x) * w.weight2;
                if (w.weight3 > 0f) r += m[w.boneIndex3].MultiplyVector(x) * w.weight3;
                return r.normalized;
            }
        }
    }
}
