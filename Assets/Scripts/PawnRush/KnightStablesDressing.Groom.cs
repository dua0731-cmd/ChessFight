using System.Collections.Generic;
using ChessFight.Gameplay;
using UnityEngine;
using B = ChessFight.PawnRush.KnightStablesBuilder;
using T = ChessFight.PawnRush.KnightStablesTimes;

namespace ChessFight.PawnRush
{
    // R1072 (12-17, the user: "마구벽 바닥에 기물을 넣어서 애니메이션 적용 시킨 후 장대기로 마구를 걷는 애니메이션을 넣어줘"):
    // the tack wall's groom as a rigged chess piece at the wall's foot, working a long pole. Before, the pole's tip only
    // jumped from hook to hook with no one holding it (the groom stood on the tower top as the builder's still figure) and a
    // harness just vanished when it was lifted away.
    //
    //   Where: a table on the east wing's roof just east of the ridge catwalk's rail, 2 m short of the wall (off the
    //          runners' way: they come up the catwalk and climb the straps). The knight worker (the portrait gallery's rigged
    //          body, as zone 1's hands) stands on it facing the harness he works.
    //   When:  TackWall's own clock (KnightStablesTimes.Tack), one harness every 1.75 s in its fixed order:
    //            0.00 - 0.70  the pole's hook over the harness's top lip, shaking it (the jingle; the strap shows red)
    //            0.70 - 1.15  lifted off its wall hook: up and out, the harness hanging by its lip in the hook
    //            1.15 - 1.65  flicked off the pole onto the heap on the table, tumbling
    //            1.15 - 1.75  the pole goes to the next harness
    //          The harness comes back on its wall hook as before (4 s after the lift, the builder's timing).
    //   How:   the pole's hook is a pure function of the obstacle clock (the same on every PC); the body faces it, the
    //          fists close round the shaft where it passes the chest (PortraitGalleryReach, the two-bone arm solve).
    //
    // 2nd (12-17, the user, pictures of the box table and the empty fists: "탁자 모델링 해주고 실제 마구에 걸리게 다듬어주고
    // 팔 애니메이션을 다듬어 손잡이 붙잡게"): the table, the shaft and the hook head are Blender models (Z3_A23_groom_table,
    // Z3_A24_groom_long_pole, Z3_A25_groom_pole_hook: Rules/Z3/z3_r1072_groom_models.py). The hook head stays upright (a U
    // opening downward, turned only about up) and its crook sits on each harness's own top lip, read from its mesh (the
    // middle of its top edge), not on the builder's hook point: it comes in over the lip, drops onto it and lifts it from
    // above. The shaft runs from the hook's knuckle to just behind the back hand (its length follows the reach, so it never
    // goes through his body or the table); both hands are on it in front of his chest, within the arm's reach, each wrist
    // a fist's depth short of the shaft and turned so the shaft runs through the fist (front hand under, back hand over).
    //
    // A picture only: the straps' colliders, the timing and who is let go stay TackWall's. The grey box's pole, its model
    // (Z3_A18_groom_pole) and the still figure on the tower stop drawing.
    public sealed partial class KnightStablesDressing
    {
        public const string GroomTable = "Z3/Z3_A23_groom_table", GroomPole = "Z3/Z3_A24_groom_long_pole",
                            GroomHook = "Z3/Z3_A25_groom_pole_hook";

        // The models riding strap k's picture (the harness model and its far view) for the groom to carry, and where
        // its top lip is.
        int TackGroom()
        {
            if (!KnightStablesTackGroom.Enabled) return 0;
            var tack = GetComponentInChildren<TackWall>(true);
            if (tack == null) return 0;
            var frame = tack.transform;
            int n = T.TackCols * T.TackRows;
            var harness = new List<Transform>[n];
            var views = new List<Renderer>[n];
            var lips = new Vector3?[n];
            var verts = new List<Vector3>();
            for (int k = 0; k < n; k++)
            {
                harness[k] = new List<Transform>();
                views[k] = new List<Renderer>();
                var pic = tack.StrapPicture(k);
                if (pic == null) continue;
                foreach (var r in riders)
                {
                    if (r.part == null || r.host == null || r.host.renderer != pic) continue;
                    harness[k].Add(r.part);
                    if (r.renderers != null) views[k].AddRange(r.renderers);
                }
                lips[k] = Lip(frame, frame.InverseTransformPoint(pic.transform.position).x, harness[k], verts);
            }
            var models = new KnightStablesTackGroom.Models
            {
                table = Load(GroomTable), tableLook = Library(GroomTable),
                pole = Load(GroomPole), poleLook = Library(GroomPole),
                hook = Load(GroomHook), hookLook = Library(GroomHook),
            };
            return KnightStablesTackGroom.Make(transform, tack, harness, views, lips, models) != null ? 1 : 0;
        }

        // The middle of a harness's top lip (frame): its mesh's highest point within 7 cm of the strap's middle (the crook's
        // inside rests on it), halfway through the lip's depth there. Null: no mesh to read.
        static Vector3? Lip(Transform frame, float middleX, List<Transform> parts, List<Vector3> verts)
        {
            float top = float.NegativeInfinity;
            var band = new List<Vector3>();
            foreach (var p in parts)
            {
                var mf = p.GetComponent<MeshFilter>();
                if (mf == null || mf.sharedMesh == null || !mf.sharedMesh.isReadable) continue;
                verts.Clear();
                mf.sharedMesh.GetVertices(verts);
                var m = frame.worldToLocalMatrix * p.localToWorldMatrix;
                foreach (var v in verts)
                {
                    var f = m.MultiplyPoint3x4(v);
                    if (Mathf.Abs(f.x - middleX) > .07f) continue;
                    band.Add(f);
                    if (f.y > top) top = f.y;
                }
            }
            if (band.Count == 0) return null;
            float z0 = float.PositiveInfinity, z1 = float.NegativeInfinity;
            foreach (var f in band)
                if (f.y > top - .06f) { z0 = Mathf.Min(z0, f.z); z1 = Mathf.Max(z1, f.z); }
            return new Vector3(middleX, top - .005f, (z0 + z1) * .5f);
        }
    }

    [DefaultExecutionOrder(1500)]   // after the person's clip (0) and the dressing's Follow (0), before the arms' reach (2000)
    public sealed class KnightStablesTackGroom : MonoBehaviour
    {
        // Off: the old picture (the pole's tip jumping from hook to hook, the still figure on the tower).
        public static bool Enabled = true;

        public const float Hooked = T.TackHook, Lift = .45f, Toss = .5f;   // seconds (see the timeline above)
        public const float PoleRadius = .042f, ShaftModel = 6f;   // Z3_A24: its radius, its length as modelled
        public static readonly Vector3 Knuckle = new Vector3(0f, -.034f, .17f);   // Z3_A25: where the shaft goes in (hook root)
        public const float Butt = .3f;   // the shaft past the back hand
        // The table: its top a little over the ridge, its middle 1.9 m east of the catwalk's rail, 2.1 m short of the wall.
        public const float BoardY = B.RoofY + .2f, BoardX = B.CatX1 + 1.9f, BoardZ = B.TowerZ0 - 2.1f;
        // A fist: from the wrist to the middle of the closed fingers round the shaft.
        public const float Fist = .075f;

        public sealed class Models
        {
            public GameObject table, pole, hook;
            public Material tableLook, poleLook, hookLook;
        }

        TackWall tack;
        Transform frame, pivot, hook, shaft, shoulderL, shoulderR;
        PortraitGalleryPerson person;
        PortraitGalleryReach reach;
        Animation anim;
        Vector3 heap;                                   // frame: where a flicked harness lands
        readonly int[] turnK = new int[T.TackCols * T.TackRows];
        Vector3[] lips;                                  // frame: each harness's top lip, where the crook goes
        Transform[][] parts;
        Vector3[][] restPos;                             // frame
        Quaternion[][] restRot;                          // frame
        Renderer[][] views;
        int carrying = -1;
        Vector3 gripL, gripR, elbowL, elbowR, along;
        PortraitGalleryReach.Arm armL, armR;

        public static KnightStablesTackGroom Make(Transform content, TackWall tack, List<Transform>[] harness, List<Renderer>[] riders,
                                                  Vector3?[] lipPoints, Models models)
        {
            var frame = tack.transform;
            var host = new GameObject("KS groom (the tack wall's foot)").transform;
            host.SetParent(frame, false);
            host.localPosition = new Vector3(BoardX, BoardY, BoardZ);
            var toward = tack.HookWorld(T.TackCols * T.TackRows / 2);
            var person = KnightStablesPeople.Person(host, "knight_worker", toward);
            if (person == null) { Gone(host.gameObject); return null; }

            var g = host.gameObject.AddComponent<KnightStablesTackGroom>();
            g.tack = tack;
            g.frame = frame;
            g.person = person;
            g.pivot = person.transform.parent;
            g.anim = person.GetComponentInChildren<Animation>(true);
            foreach (var t in person.GetComponentsInChildren<Transform>(true))
            {
                if (t.name == "upper_arm.L") g.shoulderL = t;
                else if (t.name == "upper_arm.R") g.shoulderR = t;
            }
            for (int c = 0; c < T.TackCols; c++)
                for (int r = 0; r < T.TackRows; r++)
                    g.turnK[T.TackTurn(c, r)] = c * T.TackRows + r;

            // what he carries: each harness's parts where they hang now (the dressing runs before anything moves)
            int n = harness.Length;
            g.parts = new Transform[n][];
            g.restPos = new Vector3[n][];
            g.restRot = new Quaternion[n][];
            g.views = new Renderer[n][];
            g.lips = new Vector3[n];
            for (int k = 0; k < n; k++)
            {
                g.parts[k] = harness[k].ToArray();
                g.views[k] = riders[k].ToArray();
                g.restPos[k] = new Vector3[g.parts[k].Length];
                g.restRot[k] = new Quaternion[g.parts[k].Length];
                for (int i = 0; i < g.parts[k].Length; i++)
                {
                    g.restPos[k][i] = frame.InverseTransformPoint(g.parts[k][i].position);
                    g.restRot[k][i] = Quaternion.Inverse(frame.rotation) * g.parts[k][i].rotation;
                }
                // no mesh to read: just in front of the builder's hook point, in the strap's top
                g.lips[k] = lipPoints != null && k < lipPoints.Length && lipPoints[k].HasValue
                    ? lipPoints[k].Value
                    : frame.InverseTransformPoint(tack.HookWorld(k)) + new Vector3(0f, -.08f, -.16f);
            }

            g.HideOldPicture(content);
            g.Table(models);
            g.heap = new Vector3(BoardX + .55f, BoardY, BoardZ - .45f);
            g.Heap(harness);
            g.MakePole(models);

            g.reach = PortraitGalleryReach.On(person);
            var right = g.reach.Add("R", () => (g.gripR, 1f), () => g.elbowR);
            var left = g.reach.Add("L", () => (g.gripL, 1f), () => g.elbowL);
            right.palm = left.palm = Fist;
            g.armR = right;
            g.armL = left;
            // the shaft through each fist: the palm turned square to the shaft and the forearm (front hand up, back hand down)
            right.palmToward = () => g.Palm(right, true);
            left.palmToward = () => g.Palm(left, false);
            person.Hold("take");
            person.Drive = g.Pose;
            g.Apply(ObstacleClock.Now);
            return g;
        }

        static void Gone(Object o) { if (Application.isPlaying) Destroy(o); else DestroyImmediate(o); }

        // The still figure on the tower, the grey box's pole and its model: the groom and his pole are here now.
        void HideOldPicture(Transform content)
        {
            foreach (var t in content.GetComponentsInChildren<Transform>(true))
            {
                bool groom = t.name == "KS groom";
                bool model = t.name.StartsWith("Z3_A18_groom_pole", System.StringComparison.Ordinal);
                if (!groom && !model) continue;
                foreach (var r in t.GetComponentsInChildren<Renderer>(true)) r.forceRenderingOff = true;
            }
            if (tack.Pole != null)
                foreach (var r in tack.Pole.GetComponentsInChildren<Renderer>(true)) r.forceRenderingOff = true;
        }

        // ------------------------------------------------------------------ the table, the heap, the pole (pictures)

        static float RoofAt(float x) => B.RoofY - (x - B.CatX1) * (B.RoofY - B.EaveY) / (B.EastX1 - B.CatX1);

        // A Blender model (z3_r1072_groom_models.py) under `root`: its own frame is the game frame turned 180 degrees about
        // up (z3_r1095's R), its colliders gone, the folder's picture as its material.
        static GameObject Model(Transform root, GameObject prefab, Material look)
        {
            var go = Instantiate(prefab, root, false);
            go.name = prefab.name;
            go.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            foreach (var c in go.GetComponentsInChildren<Collider>(true)) Gone(c);
            if (look != null)
                foreach (var r in go.GetComponentsInChildren<Renderer>(true))
                {
                    var mats = r.sharedMaterials;
                    for (int i = 0; i < mats.Length; i++) mats[i] = look;
                    r.sharedMaterials = mats;
                }
            return go;
        }

        void Table(Models models)
        {
            var root = new GameObject("KS groom's table (picture)").transform;
            root.SetParent(frame, false);
            root.localPosition = new Vector3(BoardX, BoardY, BoardZ);
            if (models != null && models.table != null) { Model(root, models.table, models.tableLook); return; }
            // no model: the boxes of the first pass
            var wood = Arena.Lit("M_StablesWood", Arena.Hex("#9B6B3E"), 0f, .8f);
            const float w = 2f, d = 1.6f, plank = .3f;
            for (int i = 0; i * plank < d - .01f; i++)
                Box(root, "plank", new Vector3(0f, -.04f, -d * .5f + plank * (i + .5f)), new Vector3(w, .08f, plank - .025f), wood);
            foreach (float x in new[] { -w * .5f + .12f, w * .5f - .12f })
                foreach (float z in new[] { -d * .5f + .12f, d * .5f - .12f })
                {
                    float bottom = RoofAt(BoardX + x) - .15f - BoardY, top = -.08f;
                    Box(root, "post", new Vector3(x, (bottom + top) * .5f, z), new Vector3(.12f, top - bottom, .12f), wood);
                }
        }

        // Two harnesses already taken down, lying on the table's corner where the flicked ones land.
        void Heap(List<Transform>[] harness)
        {
            var root = new GameObject("KS groom's harness heap (picture)").transform;
            root.SetParent(frame, false);
            int made = 0;
            for (int k = 0; k < harness.Length && made < 2; k++)
            {
                if (harness[k].Count == 0) continue;
                var centre = Vector3.zero;
                foreach (var p in harness[k]) centre += frame.InverseTransformPoint(p.position);
                centre /= harness[k].Count;
                var lay = Quaternion.Euler(-84f, made == 0 ? 20f : -35f, 0f);
                var at = heap + new Vector3(made * .15f, .07f + made * .07f, made * -.1f);
                foreach (var p in harness[k])
                {
                    // the part's own mesh only (not its far view hanging under it)
                    var mf = p.GetComponent<MeshFilter>();
                    var mr = p.GetComponent<MeshRenderer>();
                    if (mf == null || mr == null || mf.sharedMesh == null) continue;
                    var copy = new GameObject(p.name + " (heap)");
                    copy.transform.SetParent(root, false);
                    var local = frame.InverseTransformPoint(p.position) - centre;
                    copy.transform.SetPositionAndRotation(frame.TransformPoint(at + lay * local),
                                                          frame.rotation * lay * (Quaternion.Inverse(frame.rotation) * p.rotation));
                    copy.transform.localScale = p.lossyScale;
                    copy.AddComponent<MeshFilter>().sharedMesh = mf.sharedMesh;
                    copy.AddComponent<MeshRenderer>().sharedMaterials = mr.sharedMaterials;
                }
                made++;
            }
        }

        // The pole: the hook head (root at the crook, +z toward the groom, turned only about up) and the shaft (root at the
        // hook's knuckle, +z along it toward the butt, stretched to its length each frame).
        void MakePole(Models models)
        {
            hook = new GameObject("KS groom's pole hook (picture)").transform;
            hook.SetParent(frame, false);
            shaft = new GameObject("KS groom's long pole (picture)").transform;
            shaft.SetParent(frame, false);
            if (models != null && models.hook != null && models.pole != null)
            {
                Model(hook, models.hook, models.hookLook);
                Model(shaft, models.pole, models.poleLook);
                return;
            }
            // no models: cylinders
            var wood = Arena.Lit("M_StablesGroomPole", Arena.Hex("#B8742F"), 0f, .7f);
            var bar = Cylinder(shaft, "shaft", new Vector3(0f, 0f, ShaftModel * .5f), new Vector3(PoleRadius * 2f, ShaftModel * .5f, PoleRadius * 2f), wood);
            bar.localRotation = Quaternion.Euler(90f, 0f, 0f);
            var top = Cylinder(hook, "hook", new Vector3(0f, .01f, .085f), new Vector3(.03f, .085f, .03f), YardKit.Iron);
            top.localRotation = Quaternion.Euler(90f, 0f, 0f);
            Cylinder(hook, "hook tine", new Vector3(0f, -.05f, -.05f), new Vector3(.03f, .06f, .03f), YardKit.Iron);
        }

        static Transform Box(Transform parent, string name, Vector3 local, Vector3 size, Material m) => Shape(PrimitiveType.Cube, parent, name, local, size, m);
        static Transform Cylinder(Transform parent, string name, Vector3 local, Vector3 size, Material m) => Shape(PrimitiveType.Cylinder, parent, name, local, size, m);

        static Transform Shape(PrimitiveType type, Transform parent, string name, Vector3 local, Vector3 size, Material m)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            var c = go.GetComponent<Collider>();
            if (c != null) Gone(c);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = local;
            go.transform.localScale = size;
            go.GetComponent<Renderer>().sharedMaterial = m;
            return go.transform;
        }

        // ------------------------------------------------------------------ the clock

        // The work at obstacle time t: n the turn (0 .. 14) whose harness the pole has, f seconds into it.
        static void Work(double t, out int n, out float f)
        {
            float w = (float)T.Mod(t, T.TackCycle);
            n = Mathf.Min((int)(w / T.TackStep), T.TackCols * T.TackRows - 1);
            f = w - n * T.TackStep;
        }

        Vector3 Out => frame.TransformDirection(Vector3.back);   // away from the wall
        Vector3 Up => frame.up;

        // Where the crook sits in harness k: under its top lip.
        Vector3 InHarness(int k) => frame.TransformPoint(lips[k]);
        Vector3 Lifted(int k) => InHarness(k) + Up * .45f + Out * .6f;
        Vector3 Approach(int k) => InHarness(k) + Up * .16f;   // over the lip, the tine clear of it

        static float Ease(float s) { s = Mathf.Clamp01(s); return s * s * (3f - 2f * s); }

        Vector3 Tip(double t)
        {
            Work(t, out int n, out float f);
            int k = turnK[n], next = turnK[(n + 1) % turnK.Length];
            if (f < Hooked)
            {
                // the jingle: the lip worked in the crook, fading as he gets his grip
                float a = 1f - f / Hooked;
                return InHarness(k) + Up * (.02f * a * Mathf.Abs(Mathf.Sin(f * Mathf.PI * 7f))) + frame.right * (.012f * a * Mathf.Sin(f * Mathf.PI * 2f * 5f));
            }
            if (f < Hooked + Lift)
            {
                float s = (f - Hooked) / Lift;
                float up = 1f - (1f - s) * (1f - s);   // up off the wall hook first, then out
                return InHarness(k) + Up * (.45f * up) + Out * (.6f * Ease(s));
            }
            float end = Hooked + Lift, travel = T.TackStep - end - .2f;
            if (f < end + travel)
            {
                float s = Ease((f - end) / travel);
                return Vector3.Lerp(Lifted(k), Approach(next), s) + Out * (.25f * Mathf.Sin(Mathf.PI * s));
            }
            // down onto the next lip
            return Vector3.Lerp(Approach(next), InHarness(next), Ease((f - end - travel) / .2f));
        }

        // The body: the arms are on the pole (the reach); the clip gives the stance - looking up at a high strap, the
        // weight sinking into the knees as the harness comes off.
        (string, float) Pose(double t)
        {
            Work(t, out int n, out float f);
            if (f >= Hooked && f < Hooked + Lift && person.Has("take")) return PortraitGalleryPerson.Once("take", f - Hooked);
            int k = f < Hooked + Lift ? turnK[n] : turnK[(n + 1) % turnK.Length];
            bool high = k % T.TackRows >= 2;
            return PortraitGalleryPerson.Loop(high && person.Has("hold_up") ? "hold_up" : "idle", t);
        }

        void LateUpdate() => Apply(ObstacleClock.Now);

        // Edit mode (the checks' pictures): the clip sampled at t, then the pole, the hands and the harness at t.
        public void PoseAt(double t)
        {
            if (anim != null)
            {
                var (clip, time) = Pose(t);
                foreach (AnimationState st in anim)
                {
                    int bar = st.name.LastIndexOf('|');
                    if ((bar >= 0 ? st.name.Substring(bar + 1) : st.name) != clip || st.clip == null) continue;
                    st.clip.SampleAnimation(anim.gameObject, clip == "take" ? Mathf.Min(time, st.clip.length) : Mathf.Repeat(time, st.clip.length));
                    break;
                }
            }
            Apply(t);
            if (reach != null) reach.SolveNow();
        }

        void Apply(double t)
        {
            if (tack == null || pivot == null) return;
            var tip = Tip(t);

            // facing the pole's hook
            var face = tip - pivot.position;
            face -= Up * Vector3.Dot(face, Up);
            if (face.sqrMagnitude > 1e-4f) pivot.rotation = Quaternion.LookRotation(face.normalized, Up);

            // the hook head upright at the tip, facing back along the shaft
            var right = pivot.right;
            var shoulders = shoulderL != null && shoulderR != null ? (shoulderL.position + shoulderR.position) * .5f : pivot.position + Up * 1.3f;
            var back = shoulders + pivot.forward * .3f + right * .06f - Up * .3f;   // the back hand: in front of his chest
            var flat = back - tip;
            flat -= Up * Vector3.Dot(flat, Up);
            hook.SetPositionAndRotation(tip, Quaternion.LookRotation(flat.sqrMagnitude > 1e-4f ? flat.normalized : -Out, Up));
            var knuckle = hook.TransformPoint(Knuckle);

            // the back hand within the left arm's reach, the front hand as far up the shaft as the right arm reaches
            back = Within(armL, back, .92f);
            var line = back - knuckle;
            float dist = Mathf.Max(line.magnitude, .3f);
            var dir = line.sqrMagnitude > 1e-6f ? line.normalized : -Out;
            along = dir;
            float s = .45f;
            if (armR != null && armR.upper != null)
                for (; s > .1f; s -= .03f)
                    if (Vector3.Distance(back - dir * s, armR.upper.position) <= .92f * Reach(armR)) break;
            gripL = back;
            gripR = back - dir * s;
            shaft.SetPositionAndRotation(knuckle, Quaternion.LookRotation(dir, Up));
            shaft.localScale = new Vector3(1f, 1f, (dist + Butt) / ShaftModel);
            elbowR = shoulders + right * .5f - Up * .4f + pivot.forward * .1f;
            elbowL = shoulders - right * .5f - Up * .45f;

            Carry(t);
        }

        // Where an arm's palm faces: square to the shaft and to its forearm, up for the front hand, down for the back one.
        Vector3 Palm(PortraitGalleryReach.Arm arm, bool up)
        {
            var fore = arm.hand.position - arm.lower.position;
            var n = Vector3.Cross(along, fore);
            if (n.sqrMagnitude < 1e-8f) n = Up;
            n.Normalize();
            if (up != (Vector3.Dot(n, Up) > 0f)) n = -n;
            return arm.hand.position + n * .1f;
        }

        // An arm's length: shoulder to elbow to wrist, and the fist.
        static float Reach(PortraitGalleryReach.Arm arm) =>
            arm == null || arm.upper == null || arm.lower == null || arm.hand == null ? .6f
            : Vector3.Distance(arm.upper.position, arm.lower.position) + Vector3.Distance(arm.lower.position, arm.hand.position) + Fist;

        // A point pulled toward an arm's shoulder until it is within `part` of its reach.
        static Vector3 Within(PortraitGalleryReach.Arm arm, Vector3 at, float part)
        {
            if (arm == null || arm.upper == null) return at;
            var from = arm.upper.position;
            float most = part * Reach(arm);
            var d = at - from;
            return d.magnitude <= most ? at : from + d.normalized * most;
        }

        // The harness the pole has: hanging by its lip in the crook while lifted, then flicked onto the heap.
        void Carry(double t)
        {
            Work(t, out int n, out float f);
            int k = turnK[n];
            bool now = f >= Hooked && f < Hooked + Lift + Toss && parts[k].Length > 0;
            int c = now ? k : -1;
            if (carrying >= 0 && carrying != c && tack.State(carrying, t) == 2)
                foreach (var r in views[carrying]) if (r != null) r.enabled = false;   // landed: gone till it is hung again
            carrying = c;
            if (!now || tack.State(k, t) != 2) return;

            var lip = InHarness(k);
            Vector3 at;
            Quaternion turn;
            if (f < Hooked + Lift)
            {
                float s = (f - Hooked) / Lift;
                at = Tip(t);
                turn = Quaternion.AngleAxis(-22f * s, frame.right);   // its foot lags toward the wall
            }
            else
            {
                float s = (f - Hooked - Lift) / Toss;
                var from = Lifted(k);
                var to = frame.TransformPoint(heap) + Up * .35f;
                at = Vector3.Lerp(from, to, s) + Up * (1.1f * 4f * s * (1f - s));
                turn = Quaternion.AngleAxis(-22f - 240f * s, frame.right) * Quaternion.AngleAxis(70f * s, Up);
            }
            for (int i = 0; i < parts[k].Length; i++)
            {
                var p = parts[k][i];
                if (p == null) continue;
                var rest = frame.TransformPoint(restPos[k][i]);
                p.SetPositionAndRotation(at + turn * (rest - lip), turn * (frame.rotation * restRot[k][i]));
            }
            foreach (var r in views[k]) if (r != null) r.enabled = true;
        }
    }
}
