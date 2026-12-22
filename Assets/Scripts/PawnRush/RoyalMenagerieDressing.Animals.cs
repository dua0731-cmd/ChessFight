using System;
using System.Collections.Generic;
using UnityEngine;
using T = ChessFight.PawnRush.RoyalMenagerieTimes;

namespace ChessFight.PawnRush
{
    // The rigged animals over the grey ones (R1121 12-21, the user: "동물도 유니티에 넣어"; ArtSource/PawnRush/
    // RoyalMenagerieModels/PLAN.md 11-12, rm_unity_animals.py). Each grey animal keeps its mover, colliders, clock and online
    // bytes; only its pictures stop drawing and the rigged model (Resources/RoyalMenagerie/Animals/RM_A_<Animal>) rides on
    // it in its rest pose. No clips yet (the next step): only what the grey animal already shows moving is copied onto the
    // bones each frame after the movers (AnimalPose) - the elephants' trunks and the giraffes' necks reach where the grey
    // ones point (a few CCD rounds), the tigers' and kangaroos' tails swing as the grey ones, the crocodiles' jaws open
    // (the grey box opens the upper jaw, the model the lower one), the orangutans' arms reach toward their grey palms (the
    // palms stay grey: they are the floor pawns ride; the user will change that level, 12-21). Sizes and places as the
    // rigging sessions left them: where the model and the grey box differ (PLAN.md 11), the grey box still judges.
    public sealed partial class RoyalMenagerieDressing
    {
        public static bool AnimalsOn = true;
        public static bool OrangutanArmsReach;   // the orangutans' arms reaching for the grey palms over their clips (off)

        const string AnimalFolder = "RoyalMenagerie/Animals/RM_A_";

        // The rigged animals hung, and the grey animal pictures they switched off.
        public readonly List<AnimalPose> Animals = new List<AnimalPose>();
        public readonly List<Renderer> AnimalGrey = new List<Renderer>();

        // A light LOD (12-21, the user: "동물 LOD는 약간만 걸어"; rm_animal_lod.py): a 60 % mesh on the same bones below this
        // share of the screen's height (a 4 m tiger about 45 m off at the game's field of view), never culled.
        public const float AnimalLodHeight = .08f;
        const string AnimalLodFolder = "RoyalMenagerie/Animals/LOD/RM_A_";

        // The giraffes' neck bones spaced to each one's judged neck (animals/giraffe/NOTES.md: one model for both).
        static readonly float[] GiraffeNeckScale = { .911f, 1.091f };

        static readonly Action<RoyalMenagerieDressing> RiggedAnimals = d => { if (AnimalsOn) d.HangAnimals(); };

        void HangAnimals()
        {
            var frame = transform.Find(RoyalMenagerieBuilder.FrameName);
            if (frame == null) return;
            foreach (var t in frame.GetComponentsInChildren<Transform>(true))
            {
                string n = t.name;
                if (n.StartsWith("RM tiger ", StringComparison.Ordinal) && t.GetComponent<MeatLineTiger>() != null)
                {
                    // its gallop from its clips on its own clock (.Tigers.cs), the grey rump's tail swing only out of its runs
                    // (TigerMotion does it: AnimalPose would set the tail back to the take it came in posed by)
                    var pose = Animal(t, "Tiger", new Vector3(0f, -T.TigH * .5f, 0f), Vector3.forward);
                    if (pose != null && pose.Model != null)
                        pose.gameObject.AddComponent<TigerMotion>().Configure(t.GetComponent<MeatLineTiger>(), pose.Model, t.Find("RM tiger's tail"), TigerClips);
                    HideUnder(t);
                }
                else if (t.GetComponent<HuntingElephant>() != null)
                {
                    // its stance and hunt from its clips on its own clock, the trunk wound round the ring's catch from the reach
                    // to the toss (.Elephants.cs; it no longer reaches along the grey trunk)
                    var pose = Animal(t, "Elephant", Vector3.zero, Vector3.forward);
                    if (pose != null && pose.Model != null)
                        pose.gameObject.AddComponent<ElephantMotion>().Configure(t.GetComponent<HuntingElephant>(), pose.Model, ElephantClips);
                    HideUnder(t);
                }
                else if (t.GetComponent<PouchKangaroo>() != null)
                {
                    // its hop from its clip on its own clock (.Kangaroos.cs; the clip has the tail, so the grey tail's swing is
                    // not copied any more), the model 0.35 m ahead of the grey root, where the grey feet are
                    var roo = t.GetComponent<PouchKangaroo>();
                    var pose = Animal(t, "Kangaroo", new Vector3(0f, 0f, KangarooAhead / Safe(t.lossyScale.z)), Vector3.forward);
                    if (pose != null && pose.Model != null) pose.gameObject.AddComponent<KangarooMotion>().Configure(roo, pose.Model, KangarooClips);
                    HideUnder(t);
                }
                else if (t.GetComponent<BeachCrab>() != null)
                {
                    var pose = Animal(t, "Crab", Vector3.zero, Vector3.right);   // its claws to +x (the giraffes)
                    // its walk and gestures, sampled on the shared clock (.Crabs.cs)
                    if (pose != null && pose.Model != null) pose.gameObject.AddComponent<CrabMotion>().Configure(t.GetComponent<BeachCrab>(), pose.Model, CrabClips);
                    HideUnder(t);
                }
                else if (t.GetComponent<BridgeCrocodile>() != null)
                {
                    // its swim and hunt from its clips (.Crocodiles.cs; the clips open its jaw, so the grey jaw is not copied)
                    var pose = Animal(t, "Crocodile", Vector3.zero, Vector3.forward);
                    if (pose != null && pose.Model != null)
                        pose.gameObject.AddComponent<CrocodileMotion>().Configure(t.GetComponent<BridgeCrocodile>(), pose.Model, CrocodileClips);
                    HideUnder(t);
                }
                else if (n.StartsWith("RM orangutan ", StringComparison.Ordinal) && t.parent != null && t.parent.GetComponent<OrangutanHands>() != null
                         && t.GetComponent<OrangutanHand>() == null && !n.Contains("arm"))
                {
                    var pose = Animal(t, "Orangutan", Vector3.zero, Vector3.forward);
                    int o = int.Parse(n.Substring("RM orangutan ".Length).Split(' ')[0]);
                    if (pose != null)
                    {
                        var palms = new List<Transform>();
                        var grey = new OrangutanHand[2];
                        for (int h = 0; h < 2; h++)
                        {
                            var hand = t.parent.Find("RM orangutan " + o + "'s hand " + h);
                            if (hand == null) continue;
                            palms.Add(hand);
                            grey[h] = hand.GetComponent<OrangutanHand>();
                        }
                        // its hands from its clips on the grey hands' clocks (.Orangutans.cs). The arms no longer reach for the
                        // grey palms (5.1 / 11.1 m ahead, beyond the model's 2.7 m): the clips' hands work within reach
                        // (orangutan/NOTES.md 'Unity 클립'); OrangutanArmsReach puts the old reach back over the clips.
                        if (OrangutanArmsReach) pose.Arms(palms);
                        if (pose.Model != null) pose.gameObject.AddComponent<OrangutanMotion>().Configure(o, grey[0], grey[1], pose.Model, OrangutanClips);
                    }
                    HideUnder(t);
                    for (int h = 0; h < 2; h++)
                        foreach (var arm in new[] { "'s upper arm ", "'s forearm " })
                        {
                            var limb = t.parent.Find("RM orangutan " + o + arm + h);
                            if (limb != null) HideUnder(limb);
                        }
                }
            }
            // The giraffes: pictures in the frame (the back is a floor), the neck a pivot of its own at the withers.
            var pen = frame.Find("RM ④ giraffes in the pen");
            if (pen != null)
            {
                for (int i = 0; i < T.NeckR.Length; i++)
                {
                    var neck = pen.Find("RM giraffe " + i + "'s neck");
                    var pose = Giraffe(pen, i, neck);
                    if (neck != null) HideUnder(neck);
                }
                foreach (var r in pen.GetComponentsInChildren<MeshRenderer>(false))
                    if (r.name.StartsWith("RM giraffe's ", StringComparison.Ordinal) && r.name != "RM giraffe's trough" && r.name != "RM giraffe's hay")
                        Hide(r);
            }
            // The wall elephant eating at the hay rack (its pictures in the frame; the saddle and its net stay).
            // Placed from its grey body and head as drawn (bounds read before they are switched off): feet under the body's
            // legs (.72 m), facing from the body to the head.
            MeshRenderer body = null, head = null;
            var wallGrey = new List<MeshRenderer>();
            foreach (var r in frame.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (!r.name.StartsWith("RM wall elephant's ", StringComparison.Ordinal) || r.name.Contains("saddle")) continue;
                if (r.name == "RM wall elephant's body") body = r;
                else if (r.name == "RM wall elephant's head") head = r;
                wallGrey.Add(r);
            }
            if (body != null)
            {
                Bounds bb = body.bounds;
                Vector3 feet = bb.center;
                feet.y = bb.min.y - .72f;
                Vector3 face = head != null ? frame.InverseTransformDirection(head.bounds.center - bb.center) : Vector3.forward;
                var wallPose = Animal(frame, "Elephant", frame.InverseTransformPoint(feet), face, "RM_A_Elephant (wall)");
                if (wallPose != null && wallPose.Model != null) wallPose.gameObject.AddComponent<ElephantMotion>().Configure(null, wallPose.Model, ElephantClips);
                Debug.Log("[왕실 동물원 입히기] 벽 코끼리: 회색 몸 " + bb.center.ToString("F1") + " → 모델 " + (wallPose != null ? wallPose.transform.position.ToString("F1") : "없음"));
            }
            foreach (var r in wallGrey) Hide(r);
            Debug.Log("[왕실 동물원 입히기] 동물 " + Animals.Count + "마리 · 끈 회색 그림 " + AnimalGrey.Count + "개");
        }

        void HideUnder(Transform t)
        {
            foreach (var r in t.GetComponentsInChildren<MeshRenderer>(false)) Hide(r);
        }

        void Hide(Renderer r)
        {
            if (!r.enabled) return;
            r.enabled = false;
            AnimalGrey.Add(r);
        }

        AnimalPose Giraffe(Transform pen, int i, Transform neck)
        {
            // Standing on the pen's floor below (its hooves on PenFloor), its withers' top on the grey withers, facing along
            // its back (12-22 판정 맞춤: the judged back and neck are read off this placing - GirBackLine / GirNeckLine).
            Vector3 rump = T.Rump(i), foot = T.NeckFoot(i), flat = foot - rump;
            flat.y = 0f;
            var pose = Animal(pen, "Giraffe", foot, flat.normalized, "RM_A_Giraffe " + i);
            if (pose == null) return null;
            float k = GiraffeNeckScale[Mathf.Min(i, GiraffeNeckScale.Length - 1)];
            pose.SpaceChain(k, "neck_02", "neck_03", "neck_04", "neck_05", "neck_06", "neck_07", "neck_08", "head");
            // the withers on the grey withers: move the pivot so neck_01 lands where it sits under the withers' top
            // (GirNeckRoot: 0.27 m down, 0.22 m ahead; it was put on the top itself before, the model 0.27 m in the air)
            var withers = pose.Bone("neck_01");
            if (withers != null) pose.transform.position += pen.TransformPoint(foot + T.GirBodyTurn(i) * T.GirNeckRoot) - withers.position;
            // its neck cycle from its clip where the grey neck is in it (.Giraffes.cs; no longer reaching along the grey neck)
            var device = neck != null ? neck.GetComponent<GiraffeNeck>() : null;
            if (device != null && pose.Model != null) pose.gameObject.AddComponent<GiraffeMotion>().Configure(device, pose.Model, GiraffeClips);
            return pose;
        }

        // A rigged animal on `host` at `local`, turned so it faces `facing` (host frame), its origin on the ground.
        AnimalPose Animal(Transform host, string animal, Vector3 local, Vector3 facing, string name = null)
        {
            var fbx = Resources.Load<GameObject>(AnimalFolder + animal);
            if (fbx == null) return null;
            var pivot = new GameObject(name ?? "RM_A_" + animal + " (animal)").transform;
            pivot.SetParent(host, false);
            pivot.localPosition = local;
            var s = host.lossyScale;
            pivot.localScale = new Vector3(1f / Safe(s.x), 1f / Safe(s.y), 1f / Safe(s.z));
            var model = Instantiate(fbx, pivot, false);
            model.name = fbx.name;
            foreach (var c in model.GetComponentsInChildren<Collider>(true)) Destroy(c);
            foreach (var a in model.GetComponentsInChildren<Animator>(true)) a.enabled = false;
            foreach (var r in model.GetComponentsInChildren<Renderer>(true)) PaintAnimal(r, animal);
            var pose = pivot.gameObject.AddComponent<AnimalPose>();
            pose.Begin(model.transform);
            AnimalLod(model, pose, animal);
            // Facing: the model's own forward (right side minus left side, crossed with up), turned onto `facing`.
            Vector3 fwd = pose.Forward(), want = facing;
            fwd.y = 0f;
            want.y = 0f;
            if (fwd.sqrMagnitude > 1e-6f && want.sqrMagnitude > 1e-6f)
                pivot.localRotation = Quaternion.Euler(0f, Vector3.SignedAngle(fwd, want, Vector3.up), 0f);
            pose.Rest();
            Animals.Add(pose);
            return pose;
        }

        // The 60 % mesh bound to the full model's bones by name, the two in a LODGroup on the model.
        void AnimalLod(GameObject model, AnimalPose pose, string animal)
        {
            var fbx = Resources.Load<GameObject>(AnimalLodFolder + animal + "_LOD1");
            if (fbx == null) return;
            var fullSkin = model.GetComponentInChildren<SkinnedMeshRenderer>(true);
            // the full model's bones at rest, from its own bind poses: an FBX with takes comes in standing in its first
            // take's first frame (12-22: the kangaroo crouched, the orangutan sat), not at rest as the half does
            var fullRest = MenagerieRest.World(fullSkin);
            var copy = Instantiate(fbx, model.transform.parent, false);
            var halves = new List<Renderer>();
            foreach (var skin in copy.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                var src = skin.bones;
                var bones = new Transform[src.Length];
                bool all = true;
                for (int i = 0; i < src.Length; i++)
                {
                    bones[i] = src[i] != null ? pose.Bone(src[i].name) : null;
                    all &= bones[i] != null;
                }
                if (!all || skin.sharedMesh == null) continue;
                // The rigging sessions wrote some FBX at another scale setting (tiger, crocodile: all; crab: units), so the
                // half's bones are not the full model's bones in their own frames: carry its bind poses over through the
                // two rests (both copies stand at rest here, in the same place) - full bone <- world <- half bone <- bind.
                string key = animal + "/" + skin.sharedMesh.name;
                if (!halfMeshes.TryGetValue(key, out var mesh))
                {
                    mesh = Instantiate(skin.sharedMesh);
                    mesh.name = skin.sharedMesh.name;
                    var bind = skin.sharedMesh.bindposes;
                    for (int i = 0; i < bind.Length && i < src.Length; i++)
                        bind[i] = (fullRest.TryGetValue(bones[i], out var atRest) ? atRest.inverse : bones[i].worldToLocalMatrix)
                                  * src[i].localToWorldMatrix * bind[i];
                    mesh.bindposes = bind;
                    halfMeshes[key] = mesh;
                }
                skin.transform.SetParent(model.transform, true);
                skin.sharedMesh = mesh;
                skin.bones = bones;
                // its culling box: the full mesh's, on the full mesh's root bone (the half's own box is in its old bone's frame)
                if (fullSkin != null)
                {
                    skin.rootBone = fullSkin.rootBone;
                    skin.localBounds = fullSkin.localBounds;
                }
                else if (skin.rootBone != null) skin.rootBone = pose.Bone(skin.rootBone.name);
                PaintAnimal(skin, animal);
                halves.Add(skin);
            }
            Destroy(copy);
            if (halves.Count == 0) return;
            var full = new List<Renderer>();
            foreach (var r in model.GetComponentsInChildren<SkinnedMeshRenderer>(true)) if (!halves.Contains(r)) full.Add(r);
            var group = model.AddComponent<LODGroup>();
            group.SetLODs(new[] { new LOD(AnimalLodHeight, full.ToArray()), new LOD(0f, halves.ToArray()) });
            group.RecalculateBounds();
        }

        readonly Dictionary<string, Mesh> halfMeshes = new Dictionary<string, Mesh>();

        void PaintAnimal(Renderer r, string animal)
        {
            var mats = r.sharedMaterials;
            for (int i = 0; i < mats.Length; i++)
            {
                string asset = "RM_A_" + animal;
                if (animal == "Crab" && mats[i] != null)
                {
                    string m = mats[i].name.ToLowerInvariant();
                    asset = m.Contains("cream") ? "RM_A_CrabCream" : m.Contains("pupil") ? "RM_A_CrabPupil" : m.Contains("eye") ? "RM_A_CrabEye"
                          : m.Contains("mouth") ? "RM_A_CrabMouth" : "RM_A_CrabShell";
                }
                if (!materials.TryGetValue(asset, out var lib)) materials[asset] = lib = Resources.Load<Material>(MaterialFolder + asset);
                if (lib != null) mats[i] = lib;
            }
            r.sharedMaterials = mats;
            if (r is SkinnedMeshRenderer skin) skin.updateWhenOffscreen = false;
        }
    }

    // One rigged animal's bones, posed after the movers each frame from what its grey animal shows (see above).
    [DefaultExecutionOrder(1100)]
    public sealed class AnimalPose : MonoBehaviour
    {
        Transform model;
        readonly Dictionary<string, Transform> bones = new Dictionary<string, Transform>();
        readonly Dictionary<Transform, Quaternion> rest = new Dictionary<Transform, Quaternion>();

        // tail: grey rump, the axis it swings about (its frame), the bones it spreads over
        Transform tailGrey;
        Vector3 tailAxis;
        Transform[] tail = Array.Empty<Transform>();
        // trunk / neck: a chain reaching along a grey direction
        Transform reachGrey, reachStretch;
        Transform[] chain = Array.Empty<Transform>();
        Transform chainEnd;
        float chainLength;
        bool neck;
        // jaw
        Transform jawGrey, jaw;
        // arms
        readonly List<(Transform palm, Transform upper, Transform lower, Transform hand)> arms = new List<(Transform, Transform, Transform, Transform)>();

        public Transform Model => model;

        public void Begin(Transform m)
        {
            model = m;
            foreach (var t in m.GetComponentsInChildren<Transform>(true)) if (!bones.ContainsKey(t.name)) bones[t.name] = t;
        }

        public Transform Bone(string name) => bones.TryGetValue(name, out var b) ? b : null;

        // The model's forward in the pivot's frame: from its left side to its right side, crossed with up.
        public Vector3 Forward()
        {
            foreach (var (l, r) in new[] { ("upperarm_l", "upperarm_r"), ("claw_merus_l", "claw_merus_r"), ("thigh_l", "thigh_r") })
            {
                Transform a = Bone(l), b = Bone(r);
                if (a == null || b == null) continue;
                Vector3 right = transform.InverseTransformPoint(b.position) - transform.InverseTransformPoint(a.position);
                return Vector3.Cross(right, Vector3.up);
            }
            return Vector3.forward;
        }

        // The rest pose kept for the bones this one moves (called once the pose is set up).
        public void Rest()
        {
            rest.Clear();
            foreach (var b in tail) Keep(b);
            foreach (var b in chain) Keep(b);
            if (jaw != null) Keep(jaw);
            foreach (var a in arms) { Keep(a.upper); Keep(a.lower); }
        }

        void Keep(Transform b) { if (b != null && !rest.ContainsKey(b)) rest[b] = b.localRotation; }

        public void Tail(Transform grey, Vector3 axis, params string[] names)
        {
            tailGrey = grey;
            tailAxis = axis;
            var list = new List<Transform>();
            foreach (var n in names) { var b = Bone(n); if (b != null) list.Add(b); }
            tail = list.ToArray();
            Rest();
        }

        public void Trunk(Transform greyPivot, Transform greyStretch)
        {
            reachGrey = greyPivot;
            reachStretch = greyStretch;
            Chain("trunk_tip", "trunk_01", "trunk_02", "trunk_03", "trunk_04", "trunk_05", "trunk_06", "trunk_07", "trunk_08", "trunk_09", "trunk_10");
        }

        public void Neck(Transform greyPivot)
        {
            reachGrey = greyPivot;
            neck = true;
            Chain("head", "neck_01", "neck_02", "neck_03", "neck_04", "neck_05", "neck_06", "neck_07", "neck_08");
        }

        void Chain(string end, params string[] names)
        {
            var list = new List<Transform>();
            foreach (var n in names) { var b = Bone(n); if (b != null) list.Add(b); }
            chain = list.ToArray();
            chainEnd = Bone(end);
            chainLength = chain.Length > 0 && chainEnd != null ? (chainEnd.position - chain[0].position).magnitude : 0f;
            Rest();
        }

        // The neck bones' spacing times k (each one's localPosition, the parent's length): the giraffes' two necks.
        public void SpaceChain(float k, params string[] names)
        {
            foreach (var n in names) { var b = Bone(n); if (b != null) b.localPosition *= k; }
        }

        public void Jaw(Transform grey)
        {
            jawGrey = grey;
            jaw = Bone("jaw");
            Rest();
        }

        public void Arms(List<Transform> palms)
        {
            foreach (var side in new[] { "l", "r" })
            {
                Transform up = Bone("upperarm_" + side), low = Bone("lowerarm_" + side), hand = Bone("hand_" + side);
                if (up == null || low == null || hand == null) continue;
                Transform best = null;
                float near = float.MaxValue;
                foreach (var p in palms)
                {
                    bool taken = arms.Exists(a => a.palm == p);
                    float d = (p.position - up.position).sqrMagnitude;
                    if (!taken && d < near) { near = d; best = p; }
                }
                if (best != null) arms.Add((best, up, low, hand));
            }
            Rest();
        }

        void LateUpdate()
        {
            foreach (var kv in rest) kv.Key.localRotation = kv.Value;
            var host = transform.parent;
            if (tailGrey != null && tail.Length > 0)
            {
                // the grey tail's turn about its axis, spread along the bones
                Quaternion q = tailGrey.localRotation;
                q.ToAngleAxis(out float angle, out Vector3 axis);
                if (angle > 180f) angle -= 360f;
                float about = Vector3.Dot(axis, tailAxis) * angle;
                Vector3 world = tailGrey.parent.TransformDirection(tailAxis);
                foreach (var b in tail) b.rotation = Quaternion.AngleAxis(about / tail.Length, world) * b.rotation;
            }
            if (reachGrey != null && chain.Length > 0 && chainEnd != null)
            {
                float stretch = 1f;
                if (reachStretch != null) stretch = Mathf.Clamp(reachStretch.localScale.z / 3.1f, .7f, 1.25f);
                Vector3 target = chain[0].position + reachGrey.forward * chainLength * (neck ? 1f : stretch);
                Reach(chain, chainEnd, target, 10, neck ? 3f : 5f);
            }
            if (jawGrey != null && jaw != null)
            {
                jawGrey.localRotation.ToAngleAxis(out float angle, out Vector3 axis);
                if (angle > 180f) angle -= 360f;
                float open = Mathf.Abs(angle);
                jaw.rotation = Quaternion.AngleAxis(open, transform.right) * jaw.rotation;
            }
            foreach (var a in arms)
                if (a.palm != null) Reach(new[] { a.upper, a.lower }, a.hand, a.palm.position, 8, 25f);
        }

        // Cyclic coordinate descent, each bone at most `step` degrees a round.
        static void Reach(Transform[] links, Transform end, Vector3 target, int rounds, float step)
        {
            for (int r = 0; r < rounds; r++)
                for (int i = links.Length - 1; i >= 0; i--)
                {
                    var b = links[i];
                    Vector3 toEnd = end.position - b.position, toTarget = target - b.position;
                    if (toEnd.sqrMagnitude < 1e-6f || toTarget.sqrMagnitude < 1e-6f) continue;
                    Quaternion.FromToRotation(toEnd, toTarget).ToAngleAxis(out float angle, out Vector3 axis);
                    if (angle > 180f) angle -= 360f;
                    if (Mathf.Abs(angle) < .05f || float.IsNaN(axis.x)) continue;
                    b.rotation = Quaternion.AngleAxis(Mathf.Clamp(angle, -step, step), axis) * b.rotation;
                }
        }
    }
}
