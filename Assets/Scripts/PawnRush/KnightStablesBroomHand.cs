using System.Collections.Generic;
using ChessFight.Gameplay;
using UnityEngine;
using T = ChessFight.PawnRush.KnightStablesTimes;

namespace ChessFight.PawnRush
{
    // R1072 (2026-12-18, the user with pictures of a broom hand: "기물이랑 빗자루 애니메이션을 자연스럽게 넣을 것 지금은
    // 빗자루만 부자연스럽게 감 또한 손 위치를 다시 맞출 것"). Before, the broom (Z1_B10_broom: its head and a long handle in one
    // rigid model) slid 1.5 m north under the hand on the west stack and jumped back, its handle's end sliding past him while
    // he leaned in place with his hands in the air.
    //
    // Now, one per hatch:
    //   - the broom's head is the model with its handle cut off (the triangles above the head's wooden back), riding the
    //     broom's root as HayHatches poses it (KnightStablesTimes.Broom: wound up, swept, pulled back, never a jump);
    //   - the handle is the tack wall groom's long pole (Z3_A24), from the socket in the head's back up to his hands and a
    //     little past them, aimed each frame - so it swings as the head runs under him;
    //   - he faces the head and follows it along the stack top by a third of its run (a lunge into each stroke, a step back
    //     between them), the clip ("push" round each stroke, "idle" between) giving the stance;
    //   - his back hand (left) closes on the handle in front of his chest, his front hand (right) further down it, as far as
    //     his arm reaches (PortraitGalleryReach, the two-bone solve, as the groom's).
    // A picture only: the sweep's judging stays HayHatches' (the clock's strokes); no collider.
    [DefaultExecutionOrder(1050)]   // after HayHatches and the dressing have posed the broom's root; before the reach (2000)
    public sealed class KnightStablesBroomHand : MonoBehaviour
    {
        // Off: the old picture (the rigid broom, the hand in place).
        public static bool Enabled = true;

        public const float Follow = .3f;          // how much of the head's run along the walkway he walks with it
        public const float Butt = .25f;           // the handle past his back hand
        public const float HandleRadius = .055f;  // the pole drawn this thick (Z3_A24 is 0.042)
        public const float Socket = .1f;          // the handle's foot in the head's back, over the root (Z1_B10_broom)
        public const float CutAbove = .125f;      // the model's triangles reaching above this (broom frame) are its handle
        const float PoleModel = 6f, PoleModelRadius = .042f;   // Z3_A24: as modelled
        const float Fist = .075f;

        int hatch;
        Transform broom, frame, pivot, shaft, shoulderL, shoulderR, head;
        Vector3 rest;                // world: his feet at the broom's rest
        Vector3 headPos;             // broom frame: the cut head model's root
        Quaternion headRot;
        PortraitGalleryPerson person;
        PortraitGalleryReach reach;
        PortraitGalleryReach.Arm armL, armR;
        Animation anim;
        Vector3 gripL, gripR, elbowL, elbowR, along;

        public int Hatch => hatch;
        public bool HeadCut { get; private set; }

        public static KnightStablesBroomHand Make(Transform content, int hatch, Transform broom, PortraitGalleryPerson person,
                                                  GameObject pole, Material poleLook)
        {
            if (!Enabled || broom == null || person == null) return null;
            var pivot = person.transform.parent;
            var g = pivot.gameObject.AddComponent<KnightStablesBroomHand>();
            g.hatch = hatch;
            g.broom = broom;
            g.frame = broom.parent;
            g.person = person;
            g.pivot = pivot;
            g.anim = person.GetComponentInChildren<Animation>(true);
            foreach (var t in person.GetComponentsInChildren<Transform>(true))
            {
                if (t.name == "upper_arm.L") g.shoulderL = t;
                else if (t.name == "upper_arm.R") g.shoulderR = t;
            }
            // his feet, the broom and its model where the builder laid them: the dressing runs before anything moves
            g.rest = pivot.position;
            g.CutHead(content);
            g.MakeHandle(pole, poleLook);

            g.reach = PortraitGalleryReach.On(person);
            var right = g.reach.Add("R", () => (g.gripR, 1f), () => g.elbowR);
            var left = g.reach.Add("L", () => (g.gripL, 1f), () => g.elbowL);
            right.palm = left.palm = Fist;
            g.armR = right;
            g.armL = left;
            right.palmToward = () => g.Palm(right, true);
            left.palmToward = () => g.Palm(left, false);
            g.Apply(ObstacleClock.Now);
            return g;
        }

        Vector3 Along => frame.TransformDirection(Vector3.forward);   // north along the walkway: the way it sweeps
        Vector3 Up => frame.up;

        // The broom model on this broom: its handle cut off (a copy of its mesh without the triangles above the head's back),
        // then posed from the broom's root by us; the grey box's handle stops drawing.
        void CutHead(Transform content)
        {
            foreach (var t in broom.GetComponentsInChildren<Transform>(true))
                if (t.name == "KS broom handle")
                    foreach (var r in t.GetComponentsInChildren<Renderer>(true)) r.forceRenderingOff = true;
            // the model nearest the broom's root (its placement is the root's reference pose)
            MeshFilter best = null;
            float bestD = .6f;
            foreach (var f in content.GetComponentsInChildren<MeshFilter>(true))
            {
                if (f.sharedMesh == null || !(f.name.Contains("B10_broom") || f.sharedMesh.name.Contains("B10_broom"))) continue;
                float d = Vector3.Distance(f.transform.position, broom.position);
                if (d < bestD) { bestD = d; best = f; }
            }
            if (best == null || !best.sharedMesh.isReadable)
            {
                Debug.LogWarning("[나이트 마구간 빗자루] " + (hatch + 1) + "번 빗자루 모델 " + (best == null ? "없음" : "메시를 못 읽음") + ": 자루 달린 그대로");
                return;
            }
            var src = best.sharedMesh;
            var cut = Instantiate(src);
            cut.name = src.name + " (head, R1072 12-18)";
            var verts = src.vertices;
            var drop = new bool[verts.Length];
            var foot = new Vector3(0f, Socket, 0f);
            for (int v = 0; v < verts.Length; v++)
            {
                var p = broom.InverseTransformPoint(best.transform.TransformPoint(verts[v]));
                drop[v] = p.y > CutAbove || (p - foot).sqrMagnitude < .095f * .095f;
            }
            for (int s = 0; s < src.subMeshCount; s++)
            {
                var tri = src.GetTriangles(s);
                var keep = new List<int>(tri.Length);
                for (int k = 0; k + 2 < tri.Length; k += 3)
                    if (!drop[tri[k]] && !drop[tri[k + 1]] && !drop[tri[k + 2]]) { keep.Add(tri[k]); keep.Add(tri[k + 1]); keep.Add(tri[k + 2]); }
                cut.SetTriangles(keep, s, false);
            }
            cut.RecalculateBounds();
            if (hatch == 0)
            {
                float lo = float.MaxValue, hi = float.MinValue;
                int dropped = 0;
                for (int v = 0; v < verts.Length; v++)
                {
                    float y = broom.InverseTransformPoint(best.transform.TransformPoint(verts[v])).y;
                    lo = Mathf.Min(lo, y); hi = Mathf.Max(hi, y);
                    if (drop[v]) dropped++;
                }
                Debug.Log("[나이트 마구간 빗자루] " + best.name + " / " + src.name + ": 꼭짓점 " + verts.Length + " (자루 " + dropped + "), y " + lo.ToString("0.00") + " ~ " + hi.ToString("0.00") +
                          ", 남은 삼각형 " + cut.triangles.Length / 3 + " / " + src.triangles.Length / 3 + ", 빗자루와 " + bestD.ToString("0.00") + " m");
            }
            best.sharedMesh = cut;
            head = best.transform;
            headPos = broom.InverseTransformPoint(head.position);
            headRot = Quaternion.Inverse(broom.rotation) * head.rotation;
            HeadCut = true;
        }

        void MakeHandle(GameObject pole, Material look)
        {
            shaft = new GameObject("KS broom handle (picture, R1072 12-18) " + (hatch + 1)).transform;
            shaft.SetParent(frame, false);
            float r = HandleRadius / PoleModelRadius;
            if (pole != null)
            {
                var go = Instantiate(pole, shaft, false);
                go.name = pole.name;
                go.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);   // as the groom's (z3_r1095's frame)
                go.transform.localScale = new Vector3(r, r, 1f);
                foreach (var c in go.GetComponentsInChildren<Collider>(true)) Gone(c);
                foreach (var rr in go.GetComponentsInChildren<Renderer>(true))
                {
                    rr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    if (look == null) continue;
                    var mats = rr.sharedMaterials;
                    for (int i = 0; i < mats.Length; i++) mats[i] = look;
                    rr.sharedMaterials = mats;
                }
                return;
            }
            var bar = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            bar.name = "shaft";
            Gone(bar.GetComponent<Collider>());
            bar.transform.SetParent(shaft, false);
            bar.transform.localPosition = new Vector3(0f, 0f, PoleModel * .5f);
            bar.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            bar.transform.localScale = new Vector3(HandleRadius * 2f, PoleModel * .5f, HandleRadius * 2f);
            bar.GetComponent<Renderer>().sharedMaterial = Arena.Lit("M_StablesBroomHandle", Arena.Hex("#9B6B3E"), 0f, .8f);
        }

        static void Gone(Object o) { if (o == null) return; if (Application.isPlaying) Destroy(o); else DestroyImmediate(o); }

        void LateUpdate() => Apply(ObstacleClock.Now);

        // Edit mode (the checks' pictures): his clip sampled at t, then the broom, the handle and his hands at t.
        public void PoseAt(double t)
        {
            if (anim != null && person != null && person.Drive != null)
            {
                var (clip, time) = person.Drive(t);
                foreach (AnimationState st in anim)
                {
                    int bar = st.name.LastIndexOf('|');
                    if ((bar >= 0 ? st.name.Substring(bar + 1) : st.name) != clip || st.clip == null) continue;
                    st.clip.SampleAnimation(anim.gameObject, clip == "push" ? Mathf.Min(time, st.clip.length) : Mathf.Repeat(time, st.clip.length));
                    break;
                }
            }
            Apply(t);
            if (reach != null) reach.SolveNow();
        }

        void Apply(double t)
        {
            if (broom == null || pivot == null) return;
            if (head != null) head.SetPositionAndRotation(broom.TransformPoint(headPos), broom.rotation * headRot);

            // his feet: with the head, a third of its run
            float run = T.Broom(hatch, t, out _);
            pivot.position = rest + Along * (Follow * run);
            var socket = broom.TransformPoint(new Vector3(0f, Socket, 0f));
            var face = socket - pivot.position;
            face -= Up * Vector3.Dot(face, Up);
            if (face.sqrMagnitude > 1e-4f) pivot.rotation = Quaternion.LookRotation(face.normalized, Up);

            // the back hand in front of his chest, the front hand down the handle as far as his right arm reaches
            var right = pivot.right;
            var shoulders = shoulderL != null && shoulderR != null ? (shoulderL.position + shoulderR.position) * .5f : pivot.position + Up * 1.05f;
            var back = shoulders + pivot.forward * .3f - right * .05f - Up * .28f;
            back = Within(armL, back, .92f);
            var line = socket - back;
            float dist = Mathf.Max(line.magnitude, .3f);
            var dir = line.sqrMagnitude > 1e-6f ? line.normalized : pivot.forward;   // down the handle, toward the head
            along = dir;
            float s = .5f;
            if (armR != null && armR.upper != null)
                for (; s > .1f; s -= .03f)
                    if (Vector3.Distance(back + dir * s, armR.upper.position) <= .92f * Reach(armR)) break;
            gripL = back;
            gripR = back + dir * s;
            elbowR = shoulders + right * .5f - Up * .4f + pivot.forward * .1f;
            elbowL = shoulders - right * .5f - Up * .45f;

            // the handle: from its foot in the head up through both fists and a little past
            if (shaft != null)
            {
                shaft.SetPositionAndRotation(socket, Quaternion.LookRotation(-dir, Up));
                shaft.localScale = new Vector3(1f, 1f, (dist + Butt) / PoleModel);
            }
        }

        // Where an arm's palm faces: square to the handle and to its forearm - up for the front hand (under it), down for
        // the back one (over it).
        Vector3 Palm(PortraitGalleryReach.Arm arm, bool up)
        {
            var fore = arm.hand.position - arm.lower.position;
            var n = Vector3.Cross(along, fore);
            if (n.sqrMagnitude < 1e-8f) n = Up;
            n.Normalize();
            if (up != (Vector3.Dot(n, Up) > 0f)) n = -n;
            return arm.hand.position + n * .1f;
        }

        static float Reach(PortraitGalleryReach.Arm arm) =>
            arm == null || arm.upper == null || arm.lower == null || arm.hand == null ? .55f
            : Vector3.Distance(arm.upper.position, arm.lower.position) + Vector3.Distance(arm.lower.position, arm.hand.position) + Fist;

        static Vector3 Within(PortraitGalleryReach.Arm arm, Vector3 at, float part)
        {
            if (arm == null || arm.upper == null) return at;
            var from = arm.upper.position;
            float most = part * Reach(arm);
            var d = at - from;
            return d.magnitude <= most ? at : from + d.normalized * most;
        }
    }
}
