using System;
using System.Collections.Generic;
using ChessFight.Gameplay;
using UnityEngine;

namespace ChessFight.PawnRush
{
    // The wall elephant's five climbing ropes, hanging as ropes (R1121, 2026-12-28, the user with a picture of them straight as
    // sticks: "로프 줄같이 타면 움직이게 해줘 지금 너무 딱딱 해"). The model (RM_Z2_Net, rm_z2_saddle.py) is one still mesh; it is
    // bound here, as the saddle is (.WallSaddle.cs), to a chain of joints down each rope: a rope holds on to its pole, goes
    // to the hands of whoever climbs it and hangs loose under them, swinging with its knot, and comes to rest again after.
    //   - What is climbed stays the builder's flat face (its collider, the climb's rules, the bots' way, the network).
    //   - The hands are read where this PC draws them (IMiniGamePawn.HandPosition; a puppet's too), so every PC bends the
    //     ropes to the hands it shows. A picture: nothing is sent.
    //   - The rope sways under its climber: the held face says it moves (IMovingSurface) by a slow pendulum along the wall,
    //     SwayMost m to a side low down and still from SwayTop up, where one climbs onto the saddle. Only the PC that
    //     simulates a pawn asks; the others see it in the snapshots. Nobody on a rope: it says it stands still.
    //   - The same way it brings whoever took the face between two ropes, or beside the outer one, onto the nearest rope
    //     (Draw), slower than A and D go along it; and a hand on it is enough to hang, and takes the rope itself (IHangOnGrip).
    public sealed partial class RoyalMenagerieDressing
    {
        // The ropes bound (null: no such model or no held face).
        public WallRopes Ropes { get; private set; }

        void HangWallRopes(Transform frame)
        {
            var pivots = FindAll("RM_Z2_Net (model)");
            if (pivots.Count == 0) return;
            foreach (var c in frame.GetComponentsInChildren<Collider>(true))
            {
                if (c.name != "RM wall elephant's saddle net (held)") continue;
                var ropes = c.gameObject.AddComponent<WallRopes>();
                if (ropes.Bind(frame, pivots[0], c)) Ropes = ropes;
                else DestroyImmediate(ropes);
                return;
            }
        }

        [DefaultExecutionOrder(1100)]
        public sealed class WallRopes : MonoBehaviour, IMovingSurface, IHangOnGrip
        {
            // ---- the ropes (m, s; the section's frame)
            const float Top = 4.02f, Foot = .06f, Floor = .03f;     // the first joint under the round turn on the pole; the tuft's end; no joint lower
            const int Joints = 15;                          // down each rope, 0.28 m apart
            const float Heavy = 14f, Loss = 1.3f;           // a little more than gravity (a pawn is 1 m tall); how fast a swing dies (1/s)
            const float Knot = .5f;                         // the knot's height: that joint weighs KnotMass others
            const float KnotMass = 2.5f, Stiff = .12f;      // a rope this thick does not kink
            const float Thick = .17f, KnotThick = .31f;     // two ropes, and two knots, come no nearer than this
            const float Off = .34f, In = .02f;              // how far it may swing out from the elephant, and into it
            const float Air = .07f;                         // the elephant's breath in it: a centimetre or two at the foot
            const float Whip = 4.5f, Loose = 1.25f;         // m/s at most: a rope somebody has, and one nobody has (hands flung off it cracked it like a whip, its end 1.1 m out)
            const float Step = 1f / 110f;
            const int MostSteps = 10, Rounds = 9;
            // ---- the hands
            const float Reach = .3f, FromFace = .24f, OffFloor = .45f, HeldUp = .28f;      // a palm this near a rope and the face, the hips off the floor (or the palm this far over them)
            const float Take = 13f, Lead = .4f, Planted = .55f;             // how fast the rope comes to a hand; a moving hand's share of it; m/s
            const float Lean = .5f, HandsTo = 3.9f;                        // by the pole it leans no more than this to a hand (m a m down), and over HandsTo not at all
            const float Tug = .9f, Swing = .8f;                             // a body coming onto it: the loose end thrown along and out (m/s)
            // ---- the sway under the climber
            public const float SwayMost = .14f, SwayTop = 3.7f;
            const float SwayFull = 1.9f, SwayRate = 3.6f, SwayLoss = .35f, SwayRest = 1.6f, SwayKick = .42f;
            const float EdgeStop = .16f, EdgeEase = .16f;   // not over the held face's side edges
            const float Draw = 5f, DrawMost = .4f;          // to the nearest rope: 1/s of the way, m/s at most (A and D: 0.9)

            Transform frame;
            Collider face;
            float hangX, faceS, faceN;
            float[] ropeZ = Array.Empty<float>();
            Vector3[] rest, at, was, speed;
            Transform[] bones;
            readonly List<SkinnedMeshRenderer> skins = new List<SkinnedMeshRenderer>();
            float seg, clock;

            sealed class Climber
            {
                public Component body;
                public ICharacterDriver driver;
                public IMiniGamePawn hands;
                public readonly int[] rope = { -1, -1 };
                public readonly Vector3[] palm = new Vector3[2];
                public readonly float[] grip = new float[2];
                public readonly float[] pace = new float[2];
                public int on = -1;
                public Vector3 hips;
                public float rise;
                public bool here, drawn;
            }
            readonly List<Climber> climbers = new List<Climber>();
            readonly Collider[] near = new Collider[192];
            struct Hold { public int rope; public Vector3 at; public float grip; public Vector3 goal; }
            readonly List<Hold> holds = new List<Hold>();

            float[] sway, swaySpeed, most;
            int[] riders;
            bool[] moving;

            public int Count => ropeZ.Length;
            public int Riders { get; private set; }
            public IReadOnlyList<SkinnedMeshRenderer> Skins => skins;
            public float RopeZ(int rope) => ropeZ[rope];
            public Vector3 Joint(int rope, int j) => at[rope * Joints + j];
            public int JointCount => Joints;
            public float Sway(int rope) => sway[rope];
            // For the checks: the farthest a joint is from where it hangs still, and the fastest one (m, m/s)
            public float FarthestNow { get; private set; }
            public float FastestNow { get; private set; }
            public static bool RunUnseen;                   // the checks: also when no camera shows them

            public bool Bind(Transform f, Transform pivot, Collider held)
            {
                frame = f;
                face = held;
                var parts = new List<MeshRenderer>();
                foreach (var r in pivot.GetComponentsInChildren<MeshRenderer>(true))
                {
                    var mf = r.GetComponent<MeshFilter>();
                    if (mf != null && mf.sharedMesh != null && mf.sharedMesh.isReadable) parts.Add(r);
                }
                if (parts.Count == 0) return false;
                // where the ropes hang: read from the model between the knots and the pole
                var zs = new List<float>();
                float x = 0f;
                int n = 0;
                foreach (var r in parts)
                {
                    Matrix4x4 to = frame.worldToLocalMatrix * r.transform.localToWorldMatrix;
                    foreach (var v in r.GetComponent<MeshFilter>().sharedMesh.vertices)
                    {
                        Vector3 p = to.MultiplyPoint3x4(v);
                        if (p.y < .9f || p.y > 3.2f) continue;
                        zs.Add(p.z);
                        x += p.x;
                        n++;
                    }
                }
                if (n < 100) return false;
                hangX = x / n;
                zs.Sort();
                var middles = new List<float>();
                int from = 0;
                for (int i = 1; i <= zs.Count; i++)
                    if (i == zs.Count || zs[i] - zs[i - 1] > .12f)
                    {
                        middles.Add(.5f * (zs[from] + zs[i - 1]));
                        from = i;
                    }
                ropeZ = middles.ToArray();
                var box = held.bounds;                       // (the section stands square: its frame's corners from the box's)
                Vector3 a = frame.InverseTransformPoint(box.min), b = frame.InverseTransformPoint(box.max);
                faceS = Mathf.Min(a.z, b.z);
                faceN = Mathf.Max(a.z, b.z);
                if (ropeZ.Length < 2) return false;

                int all = ropeZ.Length * Joints;
                rest = new Vector3[all]; at = new Vector3[all]; was = new Vector3[all]; speed = new Vector3[all];
                sway = new float[ropeZ.Length]; swaySpeed = new float[ropeZ.Length];
                riders = new int[ropeZ.Length]; moving = new bool[ropeZ.Length]; most = new float[ropeZ.Length];
                seg = (Top - Foot) / (Joints - 1);
                var root = new GameObject("RM wall ropes' joints").transform;
                root.SetParent(frame, false);
                bones = new Transform[all];
                for (int r = 0; r < ropeZ.Length; r++)
                    for (int j = 0; j < Joints; j++)
                    {
                        int k = r * Joints + j;
                        rest[k] = at[k] = was[k] = new Vector3(hangX, Top - seg * j, ropeZ[r]);
                        bones[k] = new GameObject("rope " + r + " joint " + j).transform;
                        bones[k].SetParent(root, false);
                        bones[k].localPosition = rest[k];
                    }
                foreach (var r in parts) Skin(r);
                return true;
            }

            // The far half (.Lod.cs) of a part of theirs, bending with the same joints; any other renderer as it is.
            public Renderer Far(Renderer view, Renderer half)
            {
                var filter = half.GetComponent<MeshFilter>();
                if (!(view is SkinnedMeshRenderer whole) || !skins.Contains(whole) || !(half is MeshRenderer still)
                    || filter == null || filter.sharedMesh == null || !filter.sharedMesh.isReadable) return half;
                return Skin(still);
            }

            SkinnedMeshRenderer Skin(MeshRenderer still)
            {
                var own = still.transform;
                var filter = still.GetComponent<MeshFilter>();
                var mesh = Instantiate(filter.sharedMesh);
                mesh.name = filter.sharedMesh.name;
                var points = mesh.vertices;
                var weights = new BoneWeight[points.Length];
                Matrix4x4 to = frame.worldToLocalMatrix * own.localToWorldMatrix;
                for (int i = 0; i < points.Length; i++)
                {
                    Vector3 p = to.MultiplyPoint3x4(points[i]);
                    int r = Nearest(p.z);
                    float along = Mathf.Clamp((Top - p.y) / seg, 0f, Joints - 1);
                    int j = Mathf.Min((int)along, Joints - 2);
                    float t = along - j;
                    // the pole, its turns and all above the first joint: that joint, which never moves
                    weights[i] = new BoneWeight { boneIndex0 = r * Joints + j, weight0 = 1f - t, boneIndex1 = r * Joints + j + 1, weight1 = t };
                }
                var bind = new Matrix4x4[bones.Length];
                // (as they hang still: by the time the far half comes, they move)
                for (int k = 0; k < bones.Length; k++) bind[k] = (frame.localToWorldMatrix * Matrix4x4.Translate(rest[k])).inverse * own.localToWorldMatrix;
                mesh.boneWeights = weights;
                mesh.bindposes = bind;

                var go = still.gameObject;
                var materials = still.sharedMaterials;
                var shadows = still.shadowCastingMode;
                bool receives = still.receiveShadows;
                uint layers = still.renderingLayerMask;
                DestroyImmediate(still);
                DestroyImmediate(filter);
                var skin = go.AddComponent<SkinnedMeshRenderer>();      // the far half pairs with it by its name (.Lod.cs)
                skin.sharedMesh = mesh;
                skin.bones = bones;
                skin.rootBone = own;
                skin.quality = SkinQuality.Bone2;
                var box = mesh.bounds;
                var scale = own.lossyScale;
                box.Expand(2f * (Off + .1f) / Mathf.Max(1e-4f, Mathf.Abs(scale.x)));
                skin.localBounds = box;
                skin.sharedMaterials = materials;
                skin.shadowCastingMode = shadows;
                skin.receiveShadows = receives;
                skin.renderingLayerMask = layers;
                skins.Add(skin);
                return skin;
            }

            int Nearest(float z)
            {
                int best = 0;
                for (int r = 1; r < ropeZ.Length; r++) if (Mathf.Abs(z - ropeZ[r]) < Mathf.Abs(z - ropeZ[best])) best = r;
                return best;
            }

            // ------------------------------------------------------------ who is on them

            void Look()
            {
                foreach (var c in climbers) c.here = false;
                Vector3 centre = frame.TransformPoint(new Vector3(hangX - .3f, 2.4f, .5f * (faceS + faceN)));
                Vector3 half = new Vector3(.45f, 2.2f, .5f * (faceN - faceS) + .15f);
                int n = Physics.OverlapBoxNonAlloc(centre, half, near, frame.rotation, ~0, QueryTriggerInteraction.Ignore);
                for (int i = 0; i < n; i++)
                {
                    var col = near[i];
                    near[i] = null;
                    if (col == null || col == face || col.attachedRigidbody == null) continue;
                    var driver = col.GetComponentInParent<ICharacterDriver>();
                    var body = driver as Component;
                    if (body == null || driver.FollowTarget == null || !(driver is IMiniGamePawn hands)) continue;
                    var one = climbers.Find(c => c.body == body);
                    if (one == null)
                    {
                        if (!Holding(driver, hands)) continue;
                        climbers.Add(one = new Climber { body = body, driver = driver, hands = hands, hips = frame.InverseTransformPoint(driver.FollowTarget.position) });
                    }
                    one.here = true;
                }
                for (int i = climbers.Count - 1; i >= 0; i--)
                {
                    var c = climbers[i];
                    if (c.here && c.body != null && c.driver.FollowTarget != null && Holding(c.driver, c.hands)) continue;
                    climbers.RemoveAt(i);
                }
                Riders = climbers.Count;
            }

            // Off the floor with a palm by the face; or its feet still on it, hanging there: a palm held up by the face.
            bool Holding(ICharacterDriver driver, IMiniGamePawn hands)
            {
                Vector3 hips = frame.InverseTransformPoint(driver.FollowTarget.position);
                if (hips.y > Top + .3f || hips.x > hangX + .1f || hands.Down) return false;
                float least = hips.y < OffFloor ? hips.y + HeldUp : .2f;
                for (int s = 0; s < 2; s++)
                {
                    Vector3 p = frame.InverseTransformPoint(hands.HandPosition(s));
                    if (Mathf.Abs(p.x - hangX) < FromFace && p.y > least && p.y < Top + .35f && p.z > faceS - .1f && p.z < faceN + .1f) return true;
                }
                return false;
            }

            // ------------------------------------------------------------ the sway under a climber (before the pawns' step or after
            // it: the same answer for the whole step)

            int idle;

            void FixedUpdate()
            {
                if (frame == null) return;
                if (++idle >= (climbers.Count > 0 ? 2 : 6)) { idle = 0; Look(); }
                float dt = Time.fixedDeltaTime;
                for (int r = 0; r < riders.Length; r++) { riders[r] = 0; moving[r] = false; }
                foreach (var c in climbers)
                {
                    if (c.body == null || c.driver.FollowTarget == null) continue;      // gone since the last look (it left the match)
                    Vector3 hips = frame.InverseTransformPoint(c.driver.FollowTarget.position);
                    c.rise = Mathf.Lerp(c.rise, Mathf.Abs(hips.y - c.hips.y) / dt, Mathf.Min(1f, dt * 6f));
                    c.hips = hips;
                    int r = c.on >= 0 && Mathf.Abs(hips.z - ropeZ[c.on]) < Reach + .06f ? c.on : Nearest(hips.z);
                    if (r != c.on)
                    {
                        // onto it: its weight takes it to its own side first
                        c.on = r;
                        float side = hips.z - ropeZ[r];
                        float way = Mathf.Abs(side) > .03f ? Mathf.Sign(side) : r % 2 == 0 ? 1f : -1f;
                        swaySpeed[r] = Mathf.Clamp(swaySpeed[r] + way * SwayKick, -SwayMost * SwayRate, SwayMost * SwayRate);
                        Throw(r, hips.y, way);
                    }
                    riders[r]++;
                    if (c.rise > .25f) moving[r] = true;
                }
                for (int r = 0; r < sway.Length; r++)
                {
                    if (riders[r] == 0 && Mathf.Abs(sway[r]) < 1e-4f && Mathf.Abs(swaySpeed[r]) < 1e-4f) { sway[r] = swaySpeed[r] = 0f; continue; }
                    // hand over hand keeps it going, up to SwayMost
                    float size = Mathf.Sqrt(sway[r] * sway[r] + swaySpeed[r] * swaySpeed[r] / (SwayRate * SwayRate));
                    if (moving[r] && size < SwayMost) swaySpeed[r] += (swaySpeed[r] >= 0f ? 1f : -1f) * (SwayMost - size) * SwayRate * 1.4f * dt;
                    swaySpeed[r] += (-SwayRate * SwayRate * sway[r] - (riders[r] > 0 ? SwayLoss : SwayRest) * swaySpeed[r]) * dt;
                    sway[r] += swaySpeed[r] * dt;
                }
            }

            // How much of the sway a height has: all low down, none from SwayTop up.
            static float Share(float y)
            {
                float t = Mathf.Clamp01((SwayTop - y) / (SwayTop - SwayFull));
                return t * t * (3f - 2f * t);
            }

            public Vector3 PointVelocity(Vector3 worldPoint)
            {
                if (frame == null || Riders == 0) return Vector3.zero;
                Vector3 p = frame.InverseTransformPoint(worldPoint);
                if (p.y >= SwayTop) return Vector3.zero;
                int r = Nearest(p.z);
                float share = Share(p.y), v = riders[r] > 0 ? swaySpeed[r] * share : 0f;
                // by a side edge less of it, and none over the edge
                float north = Mathf.Clamp01((faceN - p.z - EdgeStop) / EdgeEase), south = Mathf.Clamp01((p.z - faceS - EdgeStop) / EdgeEase);
                v *= v > 0f ? north * (.4f + .6f * south) : south * (.4f + .6f * north);
                v += Mathf.Clamp((ropeZ[r] + sway[r] * share - p.z) * Draw, -DrawMost, DrawMost);
                return frame.TransformDirection(new Vector3(0f, 0f, v));
            }

            public Quaternion DeltaRotation => Quaternion.identity;

            public Vector3 OntoRope(Vector3 world)
            {
                if (frame == null) return world;
                Vector3 p = frame.InverseTransformPoint(world);
                int r = Nearest(p.z);
                p.z = ropeZ[r] + sway[r] * Share(p.y);
                return frame.TransformPoint(p);
            }

            // ------------------------------------------------------------ the ropes as drawn

            // The loose end under a body coming onto rope r at height y.
            void Throw(int r, float y, float way)
            {
                for (int j = 1; j < Joints; j++)
                {
                    int k = r * Joints + j;
                    float under = Mathf.Clamp01((y + .3f - at[k].y) / 1.5f);
                    speed[k] += new Vector3(-Swing * under, 0f, way * Tug * under);
                }
            }

            void LateUpdate()
            {
                if (frame == null) return;
                float dt = Mathf.Min(Time.deltaTime, Step * MostSteps);
                if (dt <= 0f) return;
                bool seen = RunUnseen || climbers.Count > 0;
                foreach (var s in skins) if (s != null && s.isVisible) seen = true;
                if (!seen) return;
                clock += dt;
                Hands(Time.deltaTime);
                int n = Mathf.Max(1, Mathf.CeilToInt(dt / Step - .001f));
                for (int i = 0; i < n; i++) Move(dt / n);
                Pose();
            }

            void Hands(float dt)
            {
                holds.Clear();
                foreach (var c in climbers)
                {
                    if (c.body == null) continue;
                    for (int s = 0; s < 2; s++)
                    {
                        Vector3 p = frame.InverseTransformPoint(c.hands.HandPosition(s));
                        float v = c.drawn ? (p - c.palm[s]).magnitude / Mathf.Max(dt, 1e-4f) : 0f;
                        c.palm[s] = p;
                        c.pace[s] = Mathf.Lerp(c.pace[s], v, Mathf.Min(1f, dt * 30f));
                        bool by = Mathf.Abs(p.x - hangX) < FromFace && p.y < HandsTo && p.y > Foot;
                        int r = c.rope[s];
                        if (r < 0 || Mathf.Abs(p.z - ropeZ[r]) > Reach + .05f) r = Nearest(p.z);
                        if (!by || Mathf.Abs(p.z - ropeZ[r]) > Reach + .05f) r = -1;
                        if (r != c.rope[s]) c.grip[s] = 0f;
                        c.rope[s] = r;
                        // a hand on its way to a new hold leads the rope less than one that has it
                        float want = r < 0 ? 0f : c.pace[s] > Planted ? Lead : 1f;
                        c.grip[s] = Mathf.MoveTowards(c.grip[s], want, dt * 9f);
                    }
                    c.drawn = true;
                    if (c.rope[0] >= 0 && c.rope[0] == c.rope[1])
                    {
                        // both on one rope: it runs up between them, nearer the one that has it
                        float g = c.grip[0] + c.grip[1];
                        if (g > .01f) holds.Add(new Hold { rope = c.rope[0], at = (c.palm[0] * c.grip[0] + c.palm[1] * c.grip[1]) / g, grip = Mathf.Min(1f, g) });
                    }
                    else
                        for (int s = 0; s < 2; s++)
                            if (c.rope[s] >= 0 && c.grip[s] > .01f) holds.Add(new Hold { rope = c.rope[s], at = c.palm[s], grip = c.grip[s] });
                }
            }

            // The joint over height y on rope r, and how far on to the next.
            int At(int r, float y, out float t)
            {
                int k0 = r * Joints;
                for (int j = 0; j < Joints - 1; j++)
                {
                    float a = at[k0 + j].y, b = at[k0 + j + 1].y;
                    if (y > a || y < b) continue;
                    t = a - b > 1e-4f ? (a - y) / (a - b) : 0f;
                    return k0 + j;
                }
                t = y > at[k0].y ? 0f : 1f;
                return y > at[k0].y ? k0 : k0 + Joints - 2;
            }

            void Move(float h)
            {
                float keep = Mathf.Exp(-Loss * h);
                for (int r = 0; r < ropeZ.Length; r++)
                    for (int j = 1; j < Joints; j++)
                    {
                        int k = r * Joints + j;
                        float low = j / (float)(Joints - 1);
                        Vector3 pull = new Vector3(-Air * low * (.6f + .4f * Mathf.Sin(clock * 1.27f + r * 2.1f)), -Heavy,
                                                   Air * low * Mathf.Sin(clock * 1.05f + r * 1.7f));
                        speed[k] = (speed[k] + pull * h) * keep;
                        was[k] = at[k];
                        at[k] += speed[k] * h;
                    }
                // where each hand has the rope come to in this step
                for (int i = 0; i < holds.Count; i++)
                {
                    var hold = holds[i];
                    int k = At(hold.rope, hold.at.y, out float t);
                    Vector3 now = Vector3.Lerp(at[k], at[k + 1], t);
                    float x = Mathf.Clamp(hold.at.x, hangX - .1f, hangX + In), most = Lean * Mathf.Max(0f, Top - hold.at.y);
                    float z = Mathf.Clamp(hold.at.z, ropeZ[hold.rope] - most, ropeZ[hold.rope] + most);
                    hold.goal = Vector3.Lerp(now, new Vector3(x, now.y, z), 1f - Mathf.Exp(-Take * hold.grip * h));
                    holds[i] = hold;
                }
                int knot = Mathf.RoundToInt((Top - Knot) / seg);
                for (int round = 0; round < Rounds; round++)
                {
                    for (int r = 0; r < ropeZ.Length; r++)
                    {
                        int k0 = r * Joints;
                        for (int j = 0; j < Joints - 1; j++)
                        {
                            int a = k0 + j, b = a + 1;
                            float wa = j == 0 ? 0f : j == knot ? 1f / KnotMass : 1f, wb = j + 1 == knot ? 1f / KnotMass : 1f;
                            Vector3 d = at[b] - at[a];
                            float l = d.magnitude;
                            if (l < 1e-5f) continue;
                            d *= (l - seg) / (l * (wa + wb));
                            at[a] += d * wa;
                            at[b] -= d * wb;
                        }
                        for (int j = 1; j < Joints - 1; j++)
                        {
                            int k = k0 + j;
                            Vector3 bend = (.5f * (at[k - 1] + at[k + 1]) - at[k]) * Stiff;
                            at[k] += bend;
                            if (j > 1) at[k - 1] -= .5f * bend;
                            at[k + 1] -= .5f * bend;
                        }
                    }
                    foreach (var hold in holds)
                    {
                        int k = At(hold.rope, hold.goal.y, out float t);
                        Vector3 off = hold.goal - Vector3.Lerp(at[k], at[k + 1], t);
                        off.y = 0f;
                        float wa = k % Joints == 0 ? 0f : 1f - t, wb = Mathf.Max(t, .25f);
                        float all = (1f - t) * wa + t * wb;
                        if (all < .05f) continue;
                        at[k] += off * (wa / all);
                        at[k + 1] += off * (wb / all);
                    }
                    // no nearer to its neighbours than it is thick, not into the elephant nor far off it, not under the floor
                    for (int r = 0; r < ropeZ.Length; r++)
                        for (int j = 1; j < Joints; j++)
                        {
                            int k = r * Joints + j;
                            if (r > 0)
                            {
                                float gap = at[k].z - at[k - Joints].z, thick = j >= knot - 1 ? KnotThick : Thick, more = .5f * (thick - gap);
                                if (more > 0f && Mathf.Abs(at[k].x - at[k - Joints].x) < thick) { at[k].z += more; at[k - Joints].z -= more; }
                            }
                            at[k].x = Mathf.Clamp(at[k].x, hangX - Off, hangX + In);
                            // no further from the pole than there is rope: its own weight drew it 3 cm longer, and the tuft,
                            // down on the floor by that much, stood kinked 13 cm to the side
                            Vector3 all = at[k] - rest[r * Joints];
                            float most = seg * j, now = all.magnitude;
                            if (now > most) at[k] = rest[r * Joints] + all * (most / now);
                            if (at[k].y < Floor) at[k].y = Floor;
                        }
                }
                for (int r = 0; r < most.Length; r++) most[r] = Loose;
                foreach (var hold in holds) most[hold.rope] = Whip;
                float fast = 0f, far = 0f;
                for (int k = 0; k < at.Length; k++)
                {
                    if (k % Joints == 0) { at[k] = rest[k]; speed[k] = Vector3.zero; continue; }
                    speed[k] = Vector3.ClampMagnitude((at[k] - was[k]) / h, most[k / Joints]);
                    fast = Mathf.Max(fast, speed[k].magnitude);
                    far = Mathf.Max(far, (at[k] - rest[k]).magnitude);
                }
                FastestNow = fast;
                FarthestNow = far;
            }

            void Pose()
            {
                for (int k = 0; k < at.Length; k++)
                {
                    int j = k % Joints;
                    Vector3 up = j == 0 ? Vector3.up : at[k - 1] - at[Mathf.Min(k + 1, k - j + Joints - 1)];
                    bones[k].localPosition = at[k];
                    bones[k].localRotation = up.sqrMagnitude > 1e-6f ? Quaternion.FromToRotation(Vector3.up, up) : Quaternion.identity;
                }
            }
        }
    }
}
