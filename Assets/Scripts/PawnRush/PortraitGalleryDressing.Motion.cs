using System;
using System.Collections.Generic;
using ChessFight.Gameplay;
using UnityEngine;

namespace ChessFight.PawnRush
{
    // The gallery's people with bones (pg-floor, 2026-12-13; the user: "기물에 리깅을 넣어서 자연스럽게 애니메이션을 넣어").
    // ArtSource/PawnRush/PortraitGalleryModels/pg_rig.py writes Resources/PortraitGallery/Models/People/pg_rig_<body>_rigged.fbx
    // (bodies: knight_worker, bishop_keeper, bishop_restorer, rook_storekeeper, rook_worker, servant), imported as Legacy
    // by PawnRushEditor/PortraitGalleryModelImport. Every body has the base clips idle, look, walk, carry_walk, lift, point,
    // point_hold (a zone adds its own with pg_rig.py --clips).
    //
    // A picture only, the same on every PC: a person shows what a function of the obstacle clock says (ObstacleClock.Now,
    // the time every PC shares), never a clip left running by itself - so a late joiner sees the same step of the same
    // walk. The person's place stays its host's (the device moves the host; the person only moves its limbs).
    //
    //   var p = dressing.Person(host, "knight_worker", new Vector3(0, 0, .4f), 90f);   // feet on host + (0,0,.4), facing
    //                                                                                  // host's -x (yaw about y from -z)
    // (The rig's front is its pivot's +z; Person turns the pivot half round like every pg_kit model, so with yaw 0 the
    // person faces the host's -z, as the still figures do. To face a world way, set p.transform.parent.rotation.)
    //   p.Drive = t => PortraitGalleryPerson.Loop("idle", t, 1.3);                     // the idle breath, 1.3 s along
    //   p.Drive = t => PortraitGalleryPerson.Walk(T.FrameX(lane, j, t) - T.FrameX0);    // the step matched to metres walked
    //   p.Drive = t => t % 10 < 2 ? PortraitGalleryPerson.Once("point", t % 10) : PortraitGalleryPerson.Loop("look", t);
    //
    // A change of clip fades over FadeSeconds. Off-screen people are not posed (Animation culling by renderers).
    public sealed partial class PortraitGalleryDressing
    {
        public const string PeopleZone = "People";

        // A rigged person under `host` (Content when null), feet at `localPos`, facing the host's -z turned `yaw` degrees
        // about y (the still models' way); `scale` times its own size. Null when its FBX is not in Resources yet (a warning in the log).
        public PortraitGalleryPerson Person(Transform host, string body, Vector3 localPos = default, float yaw = 0f, float scale = 1f)
        {
            if (host == null) host = transform;
            string file = "pg_rig_" + body + "_rigged";
            var fbx = Resources.Load<GameObject>(ModelFolder + PeopleZone + "/" + file);
            if (fbx == null) { Debug.LogWarning("[초상화 회랑 입히기] 리깅된 사람 없음: " + file, this); return null; }
            // pg_rig (fdy_rig.export): the figure's front is the pivot's +z; the half turn (as HangOn) puts it on the host's -z.
            var pivot = new GameObject(file + " (model)").transform;
            pivot.SetParent(host, false);
            pivot.localPosition = localPos;
            pivot.localRotation = Quaternion.Euler(0f, 180f + yaw, 0f);
            var s = host.lossyScale;
            pivot.localScale = new Vector3(scale / Safe(s.x), scale / Safe(s.y), scale / Safe(s.z));
            var go = Instantiate(fbx, pivot, false);
            go.name = fbx.name;
            foreach (var c in go.GetComponentsInChildren<Collider>(true)) Destroy(c);
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                Paint(r);
                // no shadow of their own (the G9 rule: models cast none; 37 skinned bodies cast 26만 triangles - main,
                // perf.txt 12-13 12:26), set here since some are made after PortraitGalleryLighting.GreyShadows ran
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            var p = go.AddComponent<PortraitGalleryPerson>();
            People.Add(p);
            return p;
        }

        // Every person made with Person, in the order they were made.
        public readonly List<PortraitGalleryPerson> People = new List<PortraitGalleryPerson>();

        // Off: the still people the zones' models were made with (a switch for comparing).
        public static bool RiggedPeople = true;

        // G2 (pg-floor's zone): the five keepers and the two servants move. A keeper looks about along the stair while his
        // eye hole is dark, points with his free hand while it warns and holds it while it is lit (PortraitGalleryTimes.Eye,
        // the clock every PC shares). The servant pushing the door back walks with it; the one setting a caught pawn down
        // stoops to put it down once he is shown. Each rides the still figure's place: the still keeper's mesh (which
        // pg-shell's Dressing.FxG12 sways on its pedestal, his lantern with it) or the grey servant (which the devices and
        // FxG12 show, hide and move); the still one stops drawing (forceRenderingOff: its bounds stay for FxG12).
        static readonly Action<PortraitGalleryDressing> MotionG2 = d =>
        {
            if (!RiggedPeople) return;
            int made = 0;
            var keepersModel = ModelOn(d.transform, "pg_keepers");
            for (int i = 1; keepersModel != null && i <= 8; i++)
            {
                var body = FindChild(keepersModel, "PG gallery keeper " + i);
                if (body == null || !body.TryGetComponent<Renderer>(out var still)) continue;
                var p = d.Person(body, "bishop_keeper");
                if (p == null) break;
                // his feet where the still one's are, facing the wall (+x: the rig's front is its pivot's +z), whatever axes
                // the FBX child came in with
                var b = still.bounds;
                var pivot = p.transform.parent;
                pivot.SetPositionAndRotation(new Vector3(b.center.x, b.min.y, b.center.z), d.transform.rotation * Quaternion.Euler(0f, 90f, 0f));
                still.forceRenderingOff = true;
                made++;
                int eye = NearestEye(d.transform.InverseTransformPoint(b.center).z);
                double offset = eye * 1.7;
                p.Drive = t =>
                {
                    if (PortraitGalleryTimes.Eye(eye, t) == 0) return PortraitGalleryPerson.Loop("look", t, offset);
                    float u = (float)PortraitGalleryTimes.Mod(t - PortraitGalleryTimes.EyeAt[eye], PortraitGalleryTimes.EyeCycle);
                    return u < PortraitGalleryTimes.EyeWarn ? PortraitGalleryPerson.Once("point", u)
                                                            : PortraitGalleryPerson.Loop("point_hold", u - PortraitGalleryTimes.EyeWarn);
                };
            }
            if (!Servants)
            {
                HideServants(d, "PG servant pushing the door back");
                HideServants(d, "PG servant setting a caught pawn down");
            }
            else
            {
                foreach (var host in d.FindAll("PG servant pushing the door back"))
                    if (Rig(d, host, "pg_servant") is PortraitGalleryPerson p)
                    {
                        p.Drive = t => PortraitGalleryPerson.Loop("carry_walk", t);
                        made++;
                    }
                foreach (var host in d.FindAll("PG servant setting a caught pawn down"))
                    if (Rig(d, host, "pg_servant") is PortraitGalleryPerson p)
                    {
                        p.Drive = t => PortraitGalleryPerson.Once("lift", t - p.ShownAt);
                        made++;
                    }
            }
            d.StartCoroutine(LampsToHands(d));
            Debug.Log("[초상화 회랑 입히기] 움직이는 사람 " + made + "명 (G2 회랑지기 · 하인)");
        };

        // v2: the keeper holds his lantern up to the warned portrait, so the lamp ball (and the light PortraitGalleryLighting
        // hangs in it) rides his right hand; done two frames on, after Dressing.FxG12 has put it on his sway.
        static System.Collections.IEnumerator LampsToHands(PortraitGalleryDressing d)
        {
            yield return null;
            yield return null;
            var lamps = d.FindAll("PG keeper's lamp");
            foreach (var p in d.People)
            {
                if (p == null || !p.name.StartsWith("pg_rig_bishop_keeper", StringComparison.Ordinal)) continue;
                var hand = FindChild(p.transform, "hand.R");
                if (hand == null) continue;
                Transform best = null;
                float near = .8f;
                foreach (var l in lamps)
                {
                    float dd = Vector3.Distance(l.position, hand.position);
                    if (dd < near) { near = dd; best = l; }
                }
                if (best != null) best.SetParent(hand, true);
            }
        }

        static int NearestEye(float z)
        {
            int best = 0;
            for (int i = 1; i < PortraitGalleryTimes.EyeZ.Length; i++)
                if (Mathf.Abs(PortraitGalleryTimes.EyeZ[i] - z) < Mathf.Abs(PortraitGalleryTimes.EyeZ[best] - z)) best = i;
            return best;
        }

        // R1083 12-16 (the user, with pictures of the servant at the door and at the louvers' crank: "이 기물은 안 쓸 거야" ·
        // "옆에 있는 기물도 지워주고"): the servant figure (the keeper's coat with the worker's dark horse head) is not shown
        // anywhere - the door servant, the five setting caught pawns down, the one at the crank. Only the picture: the grey
        // servants stay where the devices put them (RevolvingDoor, EyeHoles and Dressing.FxG12 still move and show them,
        // the door still turns back, a caught pawn is still set down), nothing of theirs draws. True: as before.
        public static bool Servants = false;

        // Every renderer under the grey servants named `name` (their hung model and the grey body and head) stops drawing;
        // forceRenderingOff stays through the devices' SetActive.
        static void HideServants(PortraitGalleryDressing d, string name)
        {
            foreach (var host in d.FindAll(name))
                foreach (var r in host.GetComponentsInChildren<Renderer>(true))
                {
                    r.forceRenderingOff = true;
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                }
        }

        // The rigged servant in the still model's stead on `host` (it is shown and hidden with the host).
        static PortraitGalleryPerson Rig(PortraitGalleryDressing d, Transform host, string still)
        {
            var p = d.Person(host, "servant");
            if (p == null) return null;
            var m = ModelOn(host, still);
            if (m != null) foreach (var r in m.GetComponentsInChildren<Renderer>(true)) r.forceRenderingOff = true;
            return p;
        }
    }

    // R1083 12-16 (the user: "액자 나르는 기물은 손위치 맞춰서" · "붓을 칠하는 동작 실제 손 위치"): a person's hands put on
    // what they hold - after the clip and every pose laid on it this frame (DefaultExecutionOrder 2000: after
    // PortraitGalleryG12Fx's 1000 and the plain LateUpdates), each arm's upper arm and forearm turned so its wrist reaches
    // a point (a two-bone solve: the elbow keeps the side the clip bent it to, or goes toward a hint), blended in by a
    // weight; the hand keeps its turn against the forearm. Pictures only.
    [DefaultExecutionOrder(2000)]
    public sealed class PortraitGalleryReach : MonoBehaviour
    {
        public sealed class Arm
        {
            public Transform upper, lower, hand;
            // what the hand holds (world) and how much (0 the clip's own arm .. 1 on it); null: the clip's
            public Func<(Vector3 at, float weight)> target;
            // a world point the elbow bends toward (null: the side the clip bent it)
            public Func<Vector3> elbowToward;
            // the wrist stops this far short of what the hand holds, back toward the shoulder (the palm and fingers)
            public float palm = .05f;
            // R1083 12-16: a world point the palm is turned to, about the hand's length (null: the clip's turn). The palm
            // is the side the person's up was on in the clip's pose the first time (the rigs' hands rest palm up)
            public Func<Vector3> palmToward;
            internal Vector3 palmLocal;
            internal bool palmKnown;
        }

        public readonly List<Arm> arms = new List<Arm>();
        Renderer[] skins;

        // The arm of `side` ("L" / "R") of the rigged person under `root`, reaching for `target`.
        public Arm Add(string side, Func<(Vector3, float)> target, Func<Vector3> elbowToward = null)
        {
            var a = new Arm { upper = Find("upper_arm." + side), lower = Find("forearm." + side), hand = Find("hand." + side),
                              target = target, elbowToward = elbowToward };
            if (a.upper != null && a.lower != null && a.hand != null) arms.Add(a);
            return a;
        }

        public static PortraitGalleryReach On(Component person)
        {
            var r = person.GetComponent<PortraitGalleryReach>();
            return r != null ? r : person.gameObject.AddComponent<PortraitGalleryReach>();
        }

        Transform Find(string bone)
        {
            foreach (var t in GetComponentsInChildren<Transform>(true))
                if (t.name == bone) return t;
            return null;
        }

        void LateUpdate()
        {
            // nothing to solve for a person no camera sees (the clip is not sampled then either: culled on its renderers)
            if (skins == null) skins = GetComponentsInChildren<SkinnedMeshRenderer>(true);
            bool seen = skins.Length == 0;
            foreach (var r in skins) if (r != null && r.isVisible) { seen = true; break; }
            if (!seen) return;
            SolveNow();
        }

        // Every arm onto what it holds now, seen or not (R1072 12-17: the stables' checks pose the tack wall's groom in
        // Edit mode for their pictures).
        public void SolveNow()
        {
            foreach (var a in arms)
            {
                if (a.target == null) continue;
                var (at, w) = a.target();
                if (w <= .001f) continue;
                if (a.palm > 0f)
                {
                    var back = a.upper.position - at;
                    if (back.sqrMagnitude > 1e-6f) at += back.normalized * a.palm;
                }
                if (a.palmToward != null && !a.palmKnown)
                {
                    // the palm: the side the person's up is on in the clip's pose, before the reach first turns the arm
                    a.palmLocal = Quaternion.Inverse(a.hand.rotation) * transform.up;
                    a.palmKnown = true;
                }
                Solve(a, at, Mathf.Clamp01(w));
                if (a.palmToward != null) TurnPalm(a, a.palmToward(), Mathf.Clamp01(w));
            }
        }

        // The hand turned about its own length (the forearm's line through the wrist) so the palm faces `toward`.
        void TurnPalm(Arm arm, Vector3 toward, float weight)
        {
            Transform hand = arm.hand;
            Vector3 along = hand.position - arm.lower.position;
            if (along.sqrMagnitude < 1e-8f) return;
            along.Normalize();
            Vector3 now = Vector3.ProjectOnPlane(hand.rotation * arm.palmLocal, along), want = Vector3.ProjectOnPlane(toward - hand.position, along);
            if (now.sqrMagnitude < 1e-8f || want.sqrMagnitude < 1e-8f) return;
            var turn = Quaternion.FromToRotation(now, want);
            hand.rotation = Quaternion.Slerp(Quaternion.identity, turn, weight) * hand.rotation;
        }

        // The two-bone solve (the law of cosines for the elbow, then the whole arm swung onto the line to the point).
        static void Solve(Arm arm, Vector3 target, float weight)
        {
            Transform A = arm.upper, B = arm.lower, C = arm.hand;
            Quaternion aLocal0 = A.localRotation, bLocal0 = B.localRotation;
            Vector3 a = A.position, b = B.position, c = C.position;
            float lab = (b - a).magnitude, lcb = (c - b).magnitude;
            if (lab < 1e-4f || lcb < 1e-4f) return;
            float lat = Mathf.Clamp((target - a).magnitude, .02f, (lab + lcb) * .999f);
            float acab0 = Angle(c - a, b - a), babc0 = Angle(a - b, c - b), acat0 = Angle(c - a, target - a);
            float acab1 = Mathf.Acos(Mathf.Clamp((lcb * lcb - lab * lab - lat * lat) / (-2f * lab * lat), -1f, 1f));
            float babc1 = Mathf.Acos(Mathf.Clamp((lat * lat - lab * lab - lcb * lcb) / (-2f * lab * lcb), -1f, 1f));
            Vector3 bend = arm.elbowToward != null ? arm.elbowToward() - a : b - a;
            Vector3 axis0 = Vector3.Cross(c - a, bend);
            if (axis0.sqrMagnitude < 1e-8f) axis0 = Vector3.Cross(c - a, A.up);
            axis0.Normalize();
            Vector3 axis1 = Vector3.Cross(c - a, target - a);
            if (axis1.sqrMagnitude < 1e-10f) axis1 = axis0;
            axis1.Normalize();
            Quaternion aG = A.rotation, bG = B.rotation;
            var r0 = Quaternion.AngleAxis((acab1 - acab0) * Mathf.Rad2Deg, Quaternion.Inverse(aG) * axis0);
            var r1 = Quaternion.AngleAxis((babc1 - babc0) * Mathf.Rad2Deg, Quaternion.Inverse(bG) * axis0);
            var r2 = Quaternion.AngleAxis(acat0 * Mathf.Rad2Deg, Quaternion.Inverse(aG) * axis1);
            Quaternion aLocal1 = aLocal0 * r0 * r2, bLocal1 = bLocal0 * r1;
            A.localRotation = Quaternion.Slerp(aLocal0, aLocal1, weight);
            B.localRotation = Quaternion.Slerp(bLocal0, bLocal1, weight);
        }

        static float Angle(Vector3 u, Vector3 v)
        {
            float m = u.magnitude * v.magnitude;
            return m < 1e-9f ? 0f : Mathf.Acos(Mathf.Clamp(Vector3.Dot(u, v) / m, -1f, 1f));
        }
    }

    public sealed class PortraitGalleryPerson : MonoBehaviour
    {
        // What the person shows: (clip, seconds into it) at obstacle time t. Null: idle, from a time of its own.
        public Func<double, (string clip, float time)> Drive;
        public static float FadeSeconds = .25f;

        // The walk clip is one second for two steps of about 0.35 m each (pg_rig.gallery_clips): metres -> clip time.
        public const float WalkMetres = .7f;

        // R1083 (12-18 Steam test): a looping clip's time is reduced in double before it becomes a float. Online the
        // obstacle clock is Steam's Unix seconds (about 1.8e9), whose float only steps every 128 s: every loop on it - the
        // keepers' look, the frame workers' idle, the store keeper's look (and the knight stables' groom, who uses this
        // too) - stood still online and jumped every two minutes. An hour is far past any clip: offline (the clock from 0)
        // nothing changes for the first hour; online a loop jumps once on the hour, on every PC alike.
        public const double LoopWrap = 3600.0;
        public static (string, float) Loop(string clip, double t, double offset = 0) => (clip, (float)((t + offset) % LoopWrap));
        public static (string, float) Once(string clip, double since) => (clip, (float)Math.Max(0, since));
        public static (string, float) Walk(float metres, string clip = "walk") => (clip, metres / WalkMetres);

        Animation anim;
        readonly Dictionary<string, AnimationState> states = new Dictionary<string, AnimationState>();
        AnimationState now, before;
        float fadeFrom = -1f, idleOffset, tempo = 1f;

        // The clips a person stands in, looping (v2 12-13): each person takes them at a pace of his own (0.92 - 1.08) from a
        // point of his own, so a row of people does not breathe and look about in step. Both come from where he stands,
        // the same on every PC. Steps (walk, carry_walk) keep the clock's pace: they match the metres walked.
        public static readonly HashSet<string> InPlace = new HashSet<string> { "idle", "look", "point_hold" };

        void Awake()
        {
            anim = GetComponentInChildren<Animation>(true);
            if (anim == null) { enabled = false; return; }
            anim.playAutomatically = false;
            anim.cullingType = AnimationCullingType.BasedOnRenderers;
            foreach (AnimationState st in anim)
            {
                int bar = st.name.LastIndexOf('|');
                states[bar >= 0 ? st.name.Substring(bar + 1) : st.name] = st;
                st.enabled = false;
                st.speed = 0f;   // the clock sets the time; the clip never runs by itself
                st.wrapMode = WrapMode.Loop;
            }
            // the people at rest do not breathe in step (a fixed spread from where they stand, the same on every PC)
            var p = transform.position;
            idleOffset = Mathf.Abs(p.x * 1.37f + p.z * .71f) % 4f;
            tempo = .92f + .16f * Mathf.Repeat(Mathf.Abs(p.x * 3.11f + p.y * 1.9f + p.z * 2.29f), 1f);
        }

        public bool Has(string clip) => states.ContainsKey(clip);

        void LateUpdate()
        {
            if (anim == null) return;
            double t = ObstacleClock.Now;
            var (clip, time) = Drive != null ? Drive(t) : ("idle", (float)(t % LoopWrap));   // R1083 (12-18 Steam test): as Loop
            if (clip != null && InPlace.Contains(clip)) time = time * tempo + idleOffset;
            if (!states.TryGetValue(clip ?? "", out var st))
            {
                Debug.LogWarning("[초상화 회랑 입히기] 클립 없음: " + name + " / " + clip, this);
                Drive = null;
                return;
            }
            if (st != now)
            {
                if (before != null && before != st) before.enabled = false;
                before = now;
                now = st;
                fadeFrom = before != null ? Time.time : -1f;
            }
            float k = fadeFrom < 0f ? 1f : Mathf.Clamp01((Time.time - fadeFrom) / FadeSeconds);
            now.enabled = true;
            now.weight = k;
            now.time = held.Contains(clip) ? Mathf.Min(time, st.length) : Mathf.Repeat(time, st.length);
            if (before != null)
            {
                if (k >= 1f) { before.enabled = false; before = null; fadeFrom = -1f; }
                else before.weight = 1f - k;   // held where it was left
            }
        }

        // Clips made with pg_rig's _once hold their last pose past their end instead of starting again: lift, point and
        // any a zone names here (its own once-clips).
        readonly HashSet<string> held = new HashSet<string> { "lift", "point" };
        public void Hold(string clip) => held.Add(clip);

        // When the person was last shown (obstacle time): for a figure a device shows and hides.
        public double ShownAt { get; private set; }

        void OnEnable()
        {
            ShownAt = ObstacleClock.Now;
            if (now != null) now.enabled = true;
        }
    }
}
