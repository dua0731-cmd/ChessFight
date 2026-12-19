using System;
using System.Collections;
using System.Collections.Generic;
using ChessFight.Game;
using ChessFight.Gameplay;
using UnityEngine;
using T = ChessFight.PawnRush.PortraitGalleryTimes;

namespace ChessFight.PawnRush
{
    // G1 · G2 pictures in motion (pg-shell 2026-12-13; the user: "이제 연출과 효과를 넣을 거야 ... 그런 표현을 자연스럽게 하고
    // 기물에 리깅을 넣어서 자연스럽게 애니메이션을 넣어", PLAN.md 2 '연출 · 효과 · 리깅'). Pictures only: every collider, time,
    // judgement and online byte stays the builder's and the devices'. What moves follows what every PC already shares - the
    // obstacle clock (PortraitGalleryTimes) and the door's synced angle - or what every PC sees of the characters, so all
    // PCs see the same:
    //  - the carried frames (G1): the model (frame and both workers) bobs and rolls with the workers' steps while it
    //    travels, and flinches - tipped away and settling back - when a character runs into it;
    //  - the revolving portrait door (G2): its wings shudder a little and raise floor dust while they turn (more, faster);
    //    the small bell swings on its bracket while it rings (the grey bell's warning, a second before the servant and
    //    while he pushes) and swings out after;
    //  - the gallery keepers (G2): each sways slowly on its pedestal (the lantern in its hand with it, and the lantern's
    //    light, which rides the lamp ball), leans to its eye portrait as its eyes come on and while they are lit, and when
    //    a character is caught in its beams it starts and rocks; red sparks mark where the caught one is set down.
    // The carried frames' workers are pg-floor's rigged knight_worker stepping with the frame (RigWorkers); the keepers'
    // and the servants' rigged motion is pg-floor's (Dressing.Motion.cs MotionG2), riding the pivots and places set here.
    public sealed partial class PortraitGalleryDressing
    {
        static readonly Action<PortraitGalleryDressing> FxG12 = d => d.gameObject.AddComponent<PortraitGalleryG12Fx>();
    }

    // After the devices' own LateUpdate (RevolvingDoor, EyeHoles pose the grey servants there): the servants' pictures are
    // set again here, the same on every PC.
    [DefaultExecutionOrder(1000)]
    public sealed class PortraitGalleryG12Fx : MonoBehaviour
    {
        // ------------------------------------------------------------------ the carried frames
        const float Stride = PortraitGalleryPerson.WalkMetres * .5f;   // m a worker's step (the rig's walk: two to 0.7 m)
        const float BobUp = .018f, StepRoll = .8f;
        // the rigged workers under the frame's weight (PLAN 2 '먼지 그래픽 · 동작 다듬기'): bent forward and at the knee while
        // they walk, the chest dipping on each footfall, the south one a little behind the north one's step, the frame riding
        // their hips' rise and fall; a bump taken by the whole body
        const float LoadLean = 6f, LoadChest = 3f, LoadKnee = 9f, LoadSink = .012f, FootfallDip = 1.6f, SouthLag = .12f;
        const float HipsToFrame = .8f, BodyTip = .9f, JoltKnee = 14f, JoltSink = .03f;
        const float JoltTip = 4.5f, JoltBack = .035f, JoltLife = 1.1f;

        sealed class Frame
        {
            public CarriedFrame mover;
            public Transform model;
            public Vector3 pos;
            public Quaternion rot;
            public bool touched;
            public float joltAt = -9f, joltSign = 1f;
            public readonly List<Worker> workers = new List<Worker>();
        }

        // A rigged worker: where he stands in the frame's model (kept on the floor and upright while the model bobs and tips),
        // the rig's own pace (metres per second of carry_walk, measured from the planted foot) and its hips' rise and fall.
        sealed class Worker
        {
            public PortraitGalleryPerson person;
            public Transform pivot;
            public Body body;
            public Vector3 local;          // the pivot in the model's frame, at rest
            public Quaternion facing;      // in the mover's frame
            public float floorY, pace = PortraitGalleryPerson.WalkMetres, cycle = 1f, lag, load;
            public float[] hips;           // hips height over one carry_walk cycle, about its mean (m)
            public float Clip(float metres) => metres / pace + lag;
            public float Hips(float clip)
            {
                if (hips == null) return 0f;
                float u = Mathf.Repeat(clip / cycle, 1f) * hips.Length;
                int a = (int)u % hips.Length, b = (a + 1) % hips.Length;
                return Mathf.Lerp(hips[a], hips[b], u - (int)u);
            }
        }

        // ------------------------------------------------------------------ the door
        const float ShudderDeg = .35f, DustPerQuarter = 8f;   // motes a second at 90 deg/s, before PortraitGalleryDust.Scale
        // R1083 12-19 (the user: "여기 문 도는 예고 vfx 를 다른 걸로 바꿔줘", then picked "날개가 거꾸로 움찔"): the door's warning
        // is the wings themselves, not a red ring on the floor and a red bell - with the bell's first strokes (a second before
        // the servant pushes) someone behind takes hold: the four wings are tugged twice the way he will turn them (he pushes
        // counterclockwise, negative yaw), each tug a quick pull and a springy settle back, the wings' feet sweeping a little
        // dust that way. Seconds after the first stroke each tug starts, its degrees, how fast it pulls and settles.
        static readonly float[] TugAt = { 0f, .45f }, TugDeg = { 2.2f, 3f };
        const float TugPull = .07f, TugLife = .9f, TugDamp = 7f, TugRing = 22f, TugDust = 3;
        const float BellSwing = 20f, BellRate = 12f, BellRise = .15f, BellOut = .9f;

        // ------------------------------------------------------------------ the keepers
        const float LeanDeg = 7f, LeanIn = .4f, LeanOut = .6f, SwayDeg = .7f, StartDeg = 4f, StartLife = 1.8f;

        sealed class Keeper
        {
            public Transform pivot;
            public Quaternion rot;
            public int eye;
            public float caughtAt = -9f;
        }

        PortraitGalleryDressing dressing;
        readonly List<Frame> frames = new List<Frame>();
        int workers;
        Transform rotor, rotorModel, bellPivot;
        Quaternion rotorModelRot, bellRot;
        float lastYaw, dustOwed, lastBellU = -1f;
        bool hasYaw;
        readonly List<Keeper> keepers = new List<Keeper>();
        EyeHoles eyes;
        Vector3 watchCentre, watchHalf;
        Dictionary<ICharacterDriver, Vector3> lastSeen = new Dictionary<ICharacterDriver, Vector3>(), nowSeen = new Dictionary<ICharacterDriver, Vector3>();
        ParticleSystem sparks;
    // the servants on every PC (online, the judge's own pictures of them are right only on the simulating PC)
    RevolvingDoor door;
    Transform doorServant;
    float servantFrom;
    bool servantPushing;
    GameObject[] setters = new GameObject[0];
    float[] setDownAt = new float[0];
        static Texture2D dot;

        // After every partial's dressing (this runs a frame after PortraitGalleryDressing.Start's after-actions).
        void Start()
        {
            dressing = GetComponent<PortraitGalleryDressing>();
            if (dressing == null) { enabled = false; return; }
            Frames();
            Door();
            Keepers();
            Servants();
            Warnings();
            StartCoroutine(Particles());
            Debug.Log("[초상화 회랑 연출 G1·G2] 액자 " + frames.Count + "개(리깅 일꾼 " + workers + "명) · 문 " + (rotorModel != null ? "있음" : "없음") +
                      " · 종 " + (bellPivot != null ? "있음" : "없음") + " · 회랑지기 " + keepers.Count + "명 · 예고: 종 " + bellWarn.Length +
                      " · 눈 초상화 " + EyeWarnCount() + " · 바닥 " + ((doorFloor != null ? 1 : 0) + eyeFloor.Length));
        }

        void Frames()
        {
            foreach (var mover in GetComponentsInChildren<CarriedFrame>(true))
            {
                var model = PortraitGalleryDressing.ModelOn(mover.transform, "pg_carried_frame");
                if (model == null) continue;
                var frame = new Frame { mover = mover, model = model, pos = model.localPosition, rot = model.localRotation };
                frames.Add(frame);
                if (PortraitGalleryDressing.RiggedPeople) RigWorkers(mover, model, frame);
            }
        }

        // The two knight workers at the frame's ends become pg-floor's rigged knight_worker (pg_rig.py), carrying with the
        // carry_walk clip stepped to the metres the frame has gone (PortraitGalleryTimes.FrameX: the clock every PC shares),
        // standing at ease while the frame waits in the east wall. They hang under the frame's model, so the steps' bob and
        // the flinch above carry them too; the still workers (and their far halves) stop drawing.
        void RigWorkers(CarriedFrame mover, Transform model, Frame frame)
        {
            foreach (var end in new[] { "PG carried frame worker north", "PG carried frame worker south" })
            {
                var still = Child(model, end);
                if (still == null || !still.TryGetComponent<Renderer>(out var r)) continue;
                var b = r.bounds;
                var p = dressing.Person(mover.transform, "knight_worker");
                if (p == null) return;
                var pivot = p.transform.parent;
                // facing the way the frame goes (the mover's +x; the rig's front is the pivot's +z, 270 faced them back down
                // the lane - seen in the copy's pg_03). R1083 12-16 (the user: "손위치 맞춰서", then "팔 모델이 늘어나
                // 보이고"): straight behind his end post, facing the way, the post in front of his chest with his snout
                // clear of it, so both hands hold it near where they rest (GripPost; beside it, turned in, the far arm
                // reached across his chest and its sleeve tore)
                float s = Mathf.Sign(mover.transform.InverseTransformPoint(b.center).z);
                var feet = mover.transform.TransformPoint(new Vector3(StandBack, 0f, s * (PostZ + StandOut)));
                pivot.SetPositionAndRotation(new Vector3(feet.x, b.min.y, feet.z), mover.transform.rotation * Quaternion.Euler(0f, 90f, 0f));
                pivot.SetParent(model, true);
                foreach (var each in still.GetComponentsInChildren<Renderer>(true)) each.forceRenderingOff = true;
                var w = new Worker
                {
                    person = p, pivot = pivot, body = Body.Of(pivot), local = pivot.localPosition,
                    facing = Quaternion.Inverse(mover.transform.rotation) * pivot.rotation, floorY = pivot.position.y,
                    lag = end.EndsWith("south") ? SouthLag : 0f,
                };
                Measure(w);
                frame.workers.Add(w);
                GripPost(p, mover.transform, model, pivot, s);
                var m = mover;
                p.Drive = t =>
                {
                    float x = m.X(t);
                    return x > T.FrameX0 + 1e-3f && x < T.FrameX1 - 1e-3f
                        ? ("carry_walk", w.Clip(x - T.FrameX0))
                        : PortraitGalleryPerson.Loop("idle", t, m.Lane * 1.1 + m.Index * .7 + w.lag * 3f);
                };
                workers++;
            }
        }

        // R1083 12-16 (the user: "액자 나르는 기물은 손위치 맞춰서 자연스럽게 걷고"): both hands on the frame's end post in
        // front of him, wherever the steps and the frame's bob put it - one on each side of it (the hand nearer the frame
        // on its inner face, a little lower, the other on its outer face); the elbows down and out. The grips are fixed on
        // the frame's model (they ride its bob and tip). `s` is the side of the lane the worker stands (+1 / -1 along the
        // mover's z). Grips: x along the way from the post's middle, y over the frame's foot, z out from the post's middle
        // (the wrists stop a palm short). The stand and grips were tried on the rig in Blender first (its arms by bone heat,
        // pg_rig.py) - a hand across the body, or the post against his snout, showed there.
        static readonly Vector3 GripNear = new Vector3(0f, .76f, -.075f), GripFar = new Vector3(0f, .84f, .075f);
        const float StandBack = -.55f, StandOut = 0f;
        static float PostZ => T.FrameW * .5f - T.FrameBar * .5f;

        static void GripPost(PortraitGalleryPerson p, Transform mover, Transform model, Transform pivot, float s)
        {
            Vector3 Grip(Vector3 g) => model.InverseTransformPoint(mover.TransformPoint(new Vector3(g.x, T.FrameLow + g.y, s * (PostZ + g.z))));
            Vector3 near = Grip(GripNear), far = Grip(GripFar);
            // facing +x with up +y his right is -z: at the +z end the frame is on his right
            string inner = s > 0f ? "R" : "L", outer = s > 0f ? "L" : "R";
            var reach = PortraitGalleryReach.On(p);
            Vector3 Elbow(float side) => pivot.position + pivot.up * .72f + pivot.forward * .05f + pivot.right * (side * .38f);
            // the palms turned to the post's middle (the hands rest palm up: up, they slid by it as a tray)
            Vector3 nearMid = Grip(new Vector3(GripNear.x, GripNear.y, 0f)), farMid = Grip(new Vector3(GripFar.x, GripFar.y, 0f));
            reach.Add(inner, () => (model.TransformPoint(near), 1f), () => Elbow(inner == "R" ? 1f : -1f)).palmToward = () => model.TransformPoint(nearMid);
            reach.Add(outer, () => (model.TransformPoint(far), 1f), () => Elbow(outer == "R" ? 1f : -1f)).palmToward = () => model.TransformPoint(farMid);
        }

        // The rig's own pace: carry_walk sampled through one cycle; while a foot is planted (near its lowest) it goes back
        // under the body as fast as the body must go forward for it not to slide. Its hips' rise and fall comes with it.
        static void Measure(Worker w)
        {
            var anim = w.person.GetComponentInChildren<Animation>(true);
            var b = w.body;
            if (anim == null || b.footL == null || b.footR == null || b.hips == null) return;
            AnimationState st = null;
            foreach (AnimationState each in anim)
                if (each.name == "carry_walk" || each.name.EndsWith("|carry_walk")) st = each;
            if (st == null || st.length <= 0f) return;
            const int N = 48;
            var feet = new Vector3[2, N];
            var hips = new float[N];
            float was = st.weight;
            bool on = st.enabled;
            st.enabled = true;
            st.weight = 1f;
            Vector3 fwd = w.pivot.forward;
            for (int i = 0; i < N; i++)
            {
                st.time = st.length * i / N;
                anim.Sample();
                feet[0, i] = b.footL.position;
                feet[1, i] = b.footR.position;
                hips[i] = b.hips.position.y;
            }
            st.enabled = on;
            st.weight = was;
            float back = 0f, planted = 0f, dt = st.length / N;
            for (int f = 0; f < 2; f++)
            {
                float low = float.MaxValue;
                for (int i = 0; i < N; i++) low = Mathf.Min(low, feet[f, i].y);
                for (int i = 0; i < N; i++)
                {
                    int j = (i + 1) % N;
                    if (feet[f, i].y > low + .012f || feet[f, j].y > low + .012f) continue;
                    back += -Vector3.Dot(feet[f, j] - feet[f, i], fwd);
                    planted += dt;
                }
            }
            w.cycle = st.length;
            if (planted > .1f && back / planted > .05f) w.pace = back / planted;   // metres the body goes per second of clip
            float mean = 0f;
            for (int i = 0; i < N; i++) mean += hips[i] / N;
            w.hips = new float[N];
            for (int i = 0; i < N; i++) w.hips[i] = hips[i] - mean;
            Debug.Log("[초상화 회랑 연출 G1·G2] 일꾼 걸음 " + w.pivot.name + ": 디딤발 " + w.pace.ToString("0.00") +
                      " m/s (클립 " + st.length.ToString("0.00") + " s) · 엉덩이 오르내림 " + (Range(w.hips) * 100f).ToString("0.0") + " cm");
        }

        static float Range(float[] v)
        {
            float lo = float.MaxValue, hi = float.MinValue;
            foreach (var x in v) { lo = Mathf.Min(lo, x); hi = Mathf.Max(hi, x); }
            return hi - lo;
        }

        void Door()
        {
            var hosts = dressing.FindAll("PG door rotor");
            if (hosts.Count > 0)
            {
                rotor = hosts[0];
                rotorModel = PortraitGalleryDressing.ModelOn(rotor, "pg_door_rotor");
                if (rotorModel != null) rotorModelRot = rotorModel.localRotation;
            }
            // the bell (and its pull chain) hangs from the bracket's arm: swing both about a point just over the bell's
            // crown, along the wall (the arm, the section's x, is the axis)
            var niche = PortraitGalleryDressing.ModelOn(transform, "pg_door_niche");
            var bell = niche != null ? Child(niche, "PG door bell model") : null;
            var chain = niche != null ? Child(niche, "PG door bell chain") : null;
            if (bell != null && bell.TryGetComponent<Renderer>(out var br))
            {
                var b = br.bounds;
                var pivot = new GameObject("PG door bell swing (fx)").transform;
                pivot.SetParent(niche, true);
                pivot.SetPositionAndRotation(new Vector3(b.center.x, b.max.y + .07f, b.center.z), transform.rotation);
                bell.SetParent(pivot, true);
                if (chain != null) chain.SetParent(pivot, true);
                bellPivot = pivot;
                bellRot = pivot.localRotation;
            }
        }

        void Keepers()
        {
            eyes = GetComponentInChildren<EyeHoles>(true);
            var model = PortraitGalleryDressing.ModelOn(transform, "pg_keepers");
            if (model == null) return;
            var lamps = dressing.FindAll("PG keeper's lamp");
            for (int i = 1; i <= 8; i++)
            {
                var body = Child(model, "PG gallery keeper " + i);
                if (body == null || !body.TryGetComponent<Renderer>(out var r)) continue;
                var b = r.bounds;
                // the pivot at the keeper's feet, the section's turn: it leans about the section's z (toward +x, its portrait)
                var pivot = new GameObject("PG gallery keeper " + i + " sway (fx)").transform;
                pivot.SetParent(model, true);
                pivot.SetPositionAndRotation(new Vector3(b.center.x, b.min.y, b.center.z), transform.rotation);
                body.SetParent(pivot, true);
                // its lantern's glow (the grey lamp ball, lit by PortraitGalleryLighting) rides it
                Transform lamp = null;
                float best = 2f;
                foreach (var l in lamps)
                {
                    float dz = Mathf.Abs(transform.InverseTransformPoint(l.position).z - transform.InverseTransformPoint(b.center).z);
                    if (dz < best) { best = dz; lamp = l; }
                }
                if (lamp != null) lamp.SetParent(pivot, true);
                keepers.Add(new Keeper { pivot = pivot, rot = pivot.localRotation, eye = NearestEye(transform.InverseTransformPoint(b.center).z) });
            }
            if (eyes != null && eyes.Count > 0)
            {
                // the stretch where caught characters are taken from and set down: every beam's zone and set-down place
                var box = new Bounds(eyes.ZoneCentre(0), eyes.ZoneSize(0));
                for (int i = 0; i < eyes.Count; i++)
                {
                    box.Encapsulate(new Bounds(eyes.ZoneCentre(i), eyes.ZoneSize(i)));
                    box.Encapsulate(eyes.BackTo(i));
                }
                box.Expand(3f);
                watchCentre = box.center;
                watchHalf = box.extents;
            }
        }

        // The grey servants the devices were given (read once; nothing of theirs is changed but the picture).
        void Servants()
        {
            const System.Reflection.BindingFlags F = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
            door = GetComponentInChildren<RevolvingDoor>(true);
            if (door != null) doorServant = typeof(RevolvingDoor).GetField("servant", F)?.GetValue(door) as Transform;
            if (eyes != null && typeof(EyeHoles).GetField("servants", F)?.GetValue(eyes) is GameObject[] list) setters = list;
            // pg-floor's rigged servant (MotionG2 walks him round with the door): his body here, on top of that walk
            var pushers = dressing.FindAll("PG servant pushing the door back");
            if (pushers.Count > 0 && pushers[0].GetComponentInChildren<PortraitGalleryPerson>(true) is PortraitGalleryPerson sp)
            {
                pusher = sp;
                pusherBody = Body.Of(sp.transform.parent);
                pusherAt = sp.transform.parent.localPosition;
            }
            setDownAt = new float[setters.Length];
            for (int i = 0; i < setDownAt.Length; i++) setDownAt[i] = -99f;
        }

        int NearestEye(float z)
        {
            int best = 0;
            for (int i = 1; i < T.EyeZ.Length; i++)
                if (Mathf.Abs(T.EyeZ[i] - z) < Mathf.Abs(T.EyeZ[best] - z)) best = i;
            return best;
        }

        static Transform Child(Transform t, string name)
        {
            if (t.name == name) return t;
            for (int i = 0; i < t.childCount; i++)
            {
                var f = Child(t.GetChild(i), name);
                if (f != null) return f;
            }
            return null;
        }

        // ------------------------------------------------------------------ every frame

        void LateUpdate()
        {
            double now = ObstacleClock.Now;
            float dt = Mathf.Max(Time.deltaTime, 1e-4f);
            PoseFrames(now);
            PoseDoor(now, dt);
            Caught();
            PoseKeepers(now);
            PoseServants(now);
            PosePusher(now);
            PoseWarnings(now);
        }

        // ------------------------------------------------------------------ the warnings (PortraitGalleryWarnLook)
        // The same moments the devices warn at (PortraitGalleryTimes: every PC's clock), the gallery's one warning look
        // instead of a flat pink: the bell (it rings from a second before the servant pushes, while he does) and a glowing
        // ring on the drum's floor where the wings sweep; each eye portrait (its crest and its back's rim, while its eyes
        // glow - 0.8 s before the beams) and a patch on the stair where its beams will cross. The beams and their lit
        // stretch are pg-floor's (Lighting.Beams); this patch hands over to them as they light.

        // R1083 12-19: the old door warning (the red floor ring, the red bell); off - the wings' tug took its place
        public static bool DoorGlow = false;
        Renderer[] bellWarn = new Renderer[0];
        PortraitGalleryWarnLook.WarnFloor doorFloor;
        Renderer[][] eyeWarn = new Renderer[0][];
        PortraitGalleryWarnLook.WarnFloor[] eyeFloor = new PortraitGalleryWarnLook.WarnFloor[0];

        int EyeWarnCount()
        {
            int n = 0;
            foreach (var e in eyeWarn) n += e != null ? e.Length : 0;
            return n;
        }

        void Warnings()
        {
            if (!PortraitGalleryWarnLook.Enabled) return;
            const System.Reflection.BindingFlags F = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
            // the bell: pg-floor's PortraitGalleryBellModel copied the grey bell's flat warning material onto the model; it
            // stops, the model gets its own materials back, and the look here takes over
            foreach (var mirror in GetComponentsInChildren<PortraitGalleryBellModel>(true))
            {
                var model = typeof(PortraitGalleryBellModel).GetField("model", F)?.GetValue(mirror) as Renderer[];
                var own = typeof(PortraitGalleryBellModel).GetField("own", F)?.GetValue(mirror) as Material[][];
                mirror.enabled = false;
                if (model == null) continue;
                for (int i = 0; i < model.Length; i++)
                    if (model[i] != null && own != null && i < own.Length && own[i] != null) model[i].sharedMaterials = own[i];
                var list = new List<Renderer>(bellWarn);
                foreach (var r in model) if (r != null) list.Add(r);
                bellWarn = list.ToArray();
            }
            if (rotor != null && DoorGlow)
                doorFloor = PortraitGalleryWarnLook.Floor(transform, rotor.position + Vector3.up * .02f, Vector2.one * (2f * T.DoorR + .3f),
                                                          rotor.forward, true, "PG door warning floor");
            // the eye portraits: their parts by number, each number to the eye whose zone is nearest along the way
            if (eyes == null) return;
            int count = T.EyeZ.Length;
            var parts = new List<Renderer>[count];
            for (int i = 0; i < count; i++) parts[i] = new List<Renderer>();
            var e = eyes.transform;
            for (int n = 1; n <= count; n++)
            {
                var found = new List<Renderer>();
                foreach (var name in new[] { "PG eye portrait " + n + " crest", "PG eye back " + n + " rim", "PG eye back " + n + " crest" })
                    foreach (var t in dressing.FindAll(name))
                        foreach (var r in t.GetComponentsInChildren<Renderer>(true))
                            if (!r.name.EndsWith("(warning rim)")) found.Add(r);
                if (found.Count == 0) continue;
                var b = found[0].bounds;
                foreach (var r in found) b.Encapsulate(r.bounds);
                float z = e.InverseTransformPoint(b.center).z;
                int best = 0;
                for (int i = 1; i < count; i++)
                    if (Mathf.Abs(eyes.ZoneCentre(i).z - z) < Mathf.Abs(eyes.ZoneCentre(best).z - z)) best = i;
                parts[best].AddRange(found);
            }
            eyeWarn = new Renderer[count][];
            eyeFloor = new PortraitGalleryWarnLook.WarnFloor[count];
            for (int i = 0; i < count; i++)
            {
                eyeWarn[i] = parts[i].ToArray();
                Vector3 c = eyes.ZoneCentre(i), size = eyes.ZoneSize(i);
                Vector3 foot = e.TransformPoint(new Vector3(c.x, c.y - size.y * .5f + .02f, c.z));
                eyeFloor[i] = PortraitGalleryWarnLook.Floor(transform, foot, new Vector2(size.x * .92f, size.z * .92f), e.forward, false,
                                                            "PG eye " + (i + 1) + " warning floor");
            }
        }

        void PoseWarnings(double now)
        {
            // the bell and the door: from the first stroke (a second before the push) the beat quickens to the push, holds
            // through it and lets go as the servant does
            float u = (float)T.Mod(now, T.ServantEvery), ring0 = T.ServantEvery - T.ServantTurn - T.ServantWarn;
            float k = 0f, urgency = 0f;
            if (u >= ring0)
            {
                float into = u - ring0;
                k = Mathf.Clamp01(into / .12f) * (1f - Mathf.Clamp01((u - (T.ServantEvery - .3f)) / .3f));
                urgency = Mathf.Clamp01(into / T.ServantWarn);
            }
            // R1083 12-19: the door's red floor ring and red bell are off - the wings' tug (Tug) warns instead; the bell
            // keeps its own metal and swings as it rings
            if (DoorGlow)
            {
                PortraitGalleryWarnLook.Set(bellWarn, k, urgency);
                PortraitGalleryWarnLook.Set(doorFloor, k * (u < ring0 + T.ServantWarn ? 1f : .6f), urgency);
            }
            // the eyes: only while they glow, quickening to the beams
            for (int i = 0; i < eyeWarn.Length; i++)
            {
                float e = (float)T.Mod(now - T.EyeAt[i], T.EyeCycle);
                float on = e < T.EyeWarn ? Mathf.Clamp01(e / .1f) : 0f;
                float near = Mathf.Clamp01(e / T.EyeWarn);
                PortraitGalleryWarnLook.Set(eyeWarn[i], on, near);
                if (i < eyeFloor.Length) PortraitGalleryWarnLook.Set(eyeFloor[i], on, near);
            }
        }

        void PoseFrames(double now)
        {
            float t = Time.time;
            for (int i = 0; i < frames.Count; i++)
            {
                var f = frames[i];
                if (f.mover == null || f.model == null) continue;
                float x = f.mover.X(now), metres = x - T.FrameX0;
                bool walking = x > T.FrameX0 + 1e-3f && x < T.FrameX1 - 1e-3f;
                float bob, roll;
                if (f.workers.Count > 0)
                {
                    // the frame rides its bearers' hips (each on his own step) and rolls with the lead one's steps
                    float h = 0f;
                    foreach (var w in f.workers) h += w.Hips(w.Clip(metres));
                    var lead = f.workers[0];
                    bob = walking ? HipsToFrame * h / f.workers.Count : 0f;
                    roll = walking ? StepRoll * Mathf.Sin(2f * Mathf.PI * lead.Clip(metres) / lead.cycle) : 0f;
                }
                else
                {
                    float phase = metres / Stride * Mathf.PI;
                    bob = walking ? BobUp * Mathf.Abs(Mathf.Sin(phase)) : 0f;
                    roll = walking ? StepRoll * Mathf.Sin(phase) : 0f;
                }

                // a character pressing on it: the moment it first touches, the frame and its bearers flinch away from it
                var host = f.mover.transform;
                var inside = GalleryKit.InBox(host.TransformPoint(new Vector3(0f, .95f, 0f)), new Vector3(.4f, .95f, 1.95f), host.rotation);
                bool touched = inside.Count > 0;
                if (touched && !f.touched && t - f.joltAt > .4f)
                {
                    f.joltAt = t;
                    f.joltSign = host.InverseTransformPoint(inside[0].FollowTarget.position).x >= 0f ? 1f : -1f;
                }
                f.touched = touched;
                float age = t - f.joltAt, jolt = age < JoltLife ? Mathf.Exp(-5f * age) * Mathf.Cos(16f * age) : 0f;
                float tip = JoltTip * jolt * f.joltSign;

                f.model.localPosition = f.pos + new Vector3(-JoltBack * jolt * f.joltSign, bob, 0f);
                f.model.localRotation = Quaternion.AngleAxis(tip, Vector3.forward) * Quaternion.AngleAxis(roll, Vector3.right) * f.rot;
                foreach (var w in f.workers) PoseWorker(f, w, walking, metres, jolt, tip);
            }
        }

        // A worker under the frame's weight: his feet stay on the floor and he stays upright while the frame bobs and tips
        // above them (the frame rides him, not he it); bent forward and at the knee while he walks, the chest dipping on each
        // footfall; a bump goes through his whole body - the knees give, the body goes with the frame's tip, the head stays.
        void PoseWorker(Frame f, Worker w, bool walking, float metres, float jolt, float tip)
        {
            if (w.pivot == null || w.body == null) return;
            var host = f.mover.transform;
            w.load = Mathf.MoveTowards(w.load, walking ? 1f : 0f, Time.deltaTime * 2.5f);
            float L = w.load, J = Mathf.Abs(jolt);
            float knee = LoadKnee * L + JoltKnee * J;
            Vector3 at = f.model.TransformPoint(w.local);
            at.y = w.floorY - w.body.Sink(knee);
            w.pivot.SetPositionAndRotation(at, host.rotation * w.facing);

            var b = w.body;
            b.Begin();
            Vector3 right = w.pivot.right, across = host.forward;
            float u = w.Clip(metres) / w.cycle;
            float fall = .5f + .5f * Mathf.Cos(4f * Mathf.PI * (u - .1f));   // two footfalls a cycle, the chest a beat after
            b.Turn(b.spine, right, LoadLean * L);
            b.Turn(b.chest, right, (LoadChest + FootfallDip * fall) * L);
            b.Turn(b.head, right, -(LoadLean + LoadChest) * .6f * L);
            b.Knees(right, knee);
            b.Turn(b.hips, across, tip * BodyTip * .4f);
            b.Turn(b.spine, across, tip * BodyTip * .6f);
            b.Turn(b.head, across, -tip * BodyTip * .5f);
            b.End();
        }

        // A rigged body's bones, turned on top of the clip each frame. A bone the clip did not write this frame (a clip without
        // it, or culled) goes back to the clip's pose first, so the turns never add up.
        sealed class Body
        {
            public Transform hips, spine, chest, head, thighL, thighR, shinL, shinR, footL, footR, armL, armR;
            float leg;
            Transform[] all;
            Quaternion[] basis, shown;
            bool begun;

            public static Body Of(Transform root)
            {
                var b = new Body
                {
                    hips = Child(root, "hips"), spine = Child(root, "spine"), chest = Child(root, "chest"), head = Child(root, "head"),
                    thighL = Child(root, "thigh.L"), thighR = Child(root, "thigh.R"), shinL = Child(root, "shin.L"),
                    shinR = Child(root, "shin.R"), footL = Child(root, "foot.L"), footR = Child(root, "foot.R"),
                    armL = Child(root, "upper_arm.L"), armR = Child(root, "upper_arm.R"),
                };
                var list = new List<Transform>();
                foreach (var t in new[] { b.hips, b.spine, b.chest, b.head, b.thighL, b.thighR, b.shinL, b.shinR, b.footL, b.footR, b.armL, b.armR })
                    if (t != null) list.Add(t);
                b.all = list.ToArray();
                b.basis = new Quaternion[b.all.Length];
                b.shown = new Quaternion[b.all.Length];
                for (int i = 0; i < b.all.Length; i++) b.shown[i] = new Quaternion(0f, 0f, 0f, 0f);
                if (b.thighL != null && b.shinL != null && b.footL != null)
                    b.leg = Vector3.Distance(b.thighL.position, b.shinL.position) + Vector3.Distance(b.shinL.position, b.footL.position);
                return b;
            }

            public void Begin()
            {
                for (int i = 0; i < all.Length; i++)
                {
                    var q = all[i].localRotation;
                    if (Quaternion.Dot(q, shown[i]) > .9999999f) all[i].localRotation = basis[i];
                    else basis[i] = q;
                }
                begun = true;
            }

            public void End()
            {
                for (int i = 0; i < all.Length; i++) shown[i] = all[i].localRotation;
                begun = false;
            }

            // a turn of `deg` about a world axis (the pivot's right bends forward, + for the trunk and back for a leg)
            public void Turn(Transform bone, Vector3 axis, float deg)
            {
                if (!begun || bone == null || Mathf.Abs(deg) < 1e-3f) return;
                bone.rotation = Quaternion.AngleAxis(deg, axis) * bone.rotation;
            }

            // the knees bent by `deg`: thigh forward, shin back twice as far, foot flat again
            public void Knees(Vector3 right, float deg)
            {
                Turn(thighL, right, -deg);
                Turn(thighR, right, -deg);
                Turn(shinL, right, 2f * deg);
                Turn(shinR, right, 2f * deg);
                Turn(footL, right, -deg);
                Turn(footR, right, -deg);
            }

            // how far the hips come down when the knees bend by `deg` (the feet kept on the floor)
            public float Sink(float deg) => leg * (1f - Mathf.Cos(deg * Mathf.Deg2Rad));
        }

        static float Smooth(float x)
        {
            x = Mathf.Clamp01(x);
            return x * x * (3f - 2f * x);
        }

        // The warning tug (degrees, about the door's up) at clock time `now`; as each tug starts, its dust at the four wings'
        // feet (once: the clock passing its start this frame). A picture only, on every PC's clock - the rotor and its
        // colliders keep the synced angle.
        float lastTugU = -1f;
        float Tug(double now, float yaw)
        {
            float u = (float)T.Mod(now, T.ServantEvery), ring0 = T.ServantEvery - T.ServantTurn - T.ServantWarn, deg = 0f;
            for (int i = 0; i < TugAt.Length; i++)
            {
                float start = ring0 + TugAt[i], a = u - start;
                if (lastTugU >= 0f && lastTugU < start && u >= start && u - lastTugU < 1f) TugDustAt(yaw);
                if (a < 0f || a > TugLife) continue;
                float pull = a < TugPull ? T.Ease(a / TugPull) : Mathf.Exp(-TugDamp * (a - TugPull)) * Mathf.Cos(TugRing * (a - TugPull));
                deg -= TugDeg[i] * pull;
            }
            lastTugU = u;
            return deg;
        }

        void TugDustAt(float yaw)
        {
            for (int w = 0; w < 4; w++)
            {
                float a = (yaw + 45f + 90f * w) * Mathf.Deg2Rad;
                Vector3 along = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)), pulled = -Vector3.Cross(Vector3.up, along);
                for (int n = 0; n < TugDust; n++)
                {
                    float r = UnityEngine.Random.Range(T.DoorR * .55f, T.DoorR - .1f);
                    PortraitGalleryDust.Mote(rotor.position + along * r + Vector3.up * .08f,
                                             pulled * UnityEngine.Random.Range(.3f, .6f) + Vector3.up * UnityEngine.Random.Range(.04f, .12f),
                                             UnityEngine.Random.Range(.25f, .45f), UnityEngine.Random.Range(1.1f, 1.6f));
                }
            }
        }

        void PoseDoor(double now, float dt)
        {
            if (rotor != null)
            {
                float yaw = rotor.eulerAngles.y, rate = hasYaw ? Mathf.DeltaAngle(lastYaw, yaw) / dt : 0f;
                lastYaw = yaw;
                hasYaw = true;
                float k = Mathf.Clamp01(Mathf.Abs(rate) / 90f);
                float tug = Tug(now, yaw);
                if (rotorModel != null)
                {
                    float s = k > .05f ? ShudderDeg * k * (.6f * Mathf.Sin(Time.time * 47f) + .4f * Mathf.Sin(Time.time * 83f)) : 0f;
                    // the tug turns the model about the door's own up (the rotor's), whatever the import's axes
                    rotorModel.localRotation = Quaternion.Euler(0f, tug, 0f) * rotorModelRot * Quaternion.Euler(0f, s, 0f);
                }
                if (k > .05f)
                {
                    dustOwed += DustPerQuarter * Mathf.Abs(rate) / 90f * dt;
                    while (dustOwed >= 1f)
                    {
                        dustOwed -= 1f;
                        // at a wing's foot: one of the four wings, somewhere along it
                        float a = (yaw + 45f + 90f * UnityEngine.Random.Range(0, 4)) * Mathf.Deg2Rad, r = UnityEngine.Random.Range(.6f, T.DoorR - .1f);
                        Vector3 along = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)), pushed = Vector3.Cross(Vector3.up, along) * Mathf.Sign(rate);
                        // the shared dust (PortraitGalleryDust): swept out ahead of the wing, low, rising a little
                        PortraitGalleryDust.Mote(rotor.position + along * r + Vector3.up * .1f,
                                                 pushed * UnityEngine.Random.Range(.35f, .8f) + along * UnityEngine.Random.Range(-.1f, .2f) + Vector3.up * UnityEngine.Random.Range(.03f, .12f),
                                                 UnityEngine.Random.Range(.3f, .55f), UnityEngine.Random.Range(1.3f, 2f));
                    }
                }
            }
            if (bellPivot != null)
            {
                // the clock's ring: it starts a second before the servant pushes, rings while he does, then swings out
                float u = (float)T.Mod(now, T.ServantEvery), ring0 = T.ServantEvery - T.ServantTurn - T.ServantWarn;
                float amp;
                if (u >= ring0) amp = Mathf.Clamp01((u - ring0) / BellRise);
                else amp = u < BellOut ? Mathf.Exp(-4f * u / BellOut) * (1f - u / BellOut) : 0f;
                float since = u >= ring0 ? u - ring0 : u + T.ServantEvery - ring0;
                bellPivot.localRotation = bellRot * Quaternion.AngleAxis(BellSwing * amp * Mathf.Sin(since * BellRate), Vector3.right);
                // its first stroke shakes a little old dust off the bracket: it drifts down past the bell
                if (lastBellU >= 0f && lastBellU < ring0 && u >= ring0 && u - lastBellU < 1f)
                    PortraitGalleryDust.Puff(bellPivot.position + Vector3.up * .02f, Vector3.down * .22f, 4, .18f);
                lastBellU = u;
            }
        }

        // Every PC sees the same characters: one taken from the beams is set down at its eye's place in one frame (a jump of
        // metres there). Watch for it here instead of the judge's event, which only the simulating PC hears.
        void Caught()
        {
            if (eyes == null || eyes.Count == 0) return;
            var e = eyes.transform;
            nowSeen.Clear();
            var inside = GalleryKit.InBox(e.TransformPoint(watchCentre), watchHalf, e.rotation);
            for (int i = 0; i < inside.Count; i++)
            {
                var driver = inside[i];
                Vector3 p = driver.FollowTarget.position;
                nowSeen[driver] = p;
                if (!lastSeen.TryGetValue(driver, out var was) || (p - was).sqrMagnitude < 2.5f * 2.5f) continue;
                for (int k = 0; k < eyes.Count; k++)
                    if ((p - e.TransformPoint(eyes.BackTo(k))).sqrMagnitude < 2f * 2f)
                    {
                        OnCaught(k, p);
                        break;
                    }
            }
            var swap = lastSeen;
            lastSeen = nowSeen;
            nowSeen = swap;
        }

        void OnCaught(int eye, Vector3 at)
        {
            float t = Time.time;
            foreach (var k in keepers)
                if (k.eye == eye) k.caughtAt = t;
            if (eye < setDownAt.Length) setDownAt[eye] = t;
            // set down hard: a ring of floor dust under it (the shared dust), then the red sparks
            PortraitGalleryDust.Floor(at + Vector3.down * .05f, .6f, 5, .4f);
            if (sparks == null) return;
            var p = new ParticleSystem.EmitParams();
            for (int i = 0; i < 22; i++)
            {
                Vector3 dir = UnityEngine.Random.onUnitSphere;
                dir.y = Mathf.Abs(dir.y) * .8f + .3f;
                p.position = at + Vector3.up * .5f;
                p.velocity = dir.normalized * UnityEngine.Random.Range(1.2f, 2.6f);
                p.startSize = UnityEngine.Random.Range(.07f, .14f);
                p.startLifetime = UnityEngine.Random.Range(.45f, .8f);
                sparks.Emit(p, 1);
            }
        }

        // The door's servant: he steps in when the clock says he pushes, standing where the door was when he began - that
        // angle every PC reads off the synced door itself. The setter: shown at its eye for the carry-down time after a
        // caught character is set down there, as every PC sees it.
        PortraitGalleryPerson pusher;
        Body pusherBody;
        Vector3 pusherAt;

        // The servant turning the door back (8 .. 10 s of the clock every PC shares): he digs in low and leans into the
        // wing (a third of a second), pushes with a shove on each step, and in the last half second lets go - straightening,
        // arms dropping, a breath out - before the clock takes him away.
        void PosePusher(double now)
        {
            if (pusher == null || pusherBody == null || !pusher.isActiveAndEnabled) return;
            float u = (float)T.Mod(now, T.ServantEvery) - (T.ServantEvery - T.ServantTurn);
            if (u < 0f || u > T.ServantTurn) return;
            var pivot = pusher.transform.parent;
            float brace = Smooth(u / .35f), letGo = Smooth((u - (T.ServantTurn - .5f)) / .45f);
            float into = brace * (1f - letGo), dig = brace * (1f - Smooth((u - .35f) / .5f));
            float shove = .5f + .5f * Mathf.Cos(4f * Mathf.PI * (u - .35f));
            float knee = 16f * dig + 7f * into;
            pivot.localPosition = pusherAt + Vector3.down * pusherBody.Sink(knee) / Mathf.Max(1e-4f, pivot.lossyScale.y) * pivot.localScale.y;
            var b = pusherBody;
            b.Begin();
            Vector3 right = pivot.right;
            b.Turn(b.hips, right, 5f * into);
            b.Turn(b.spine, right, (9f + 2.5f * shove) * into);
            b.Turn(b.chest, right, 5f * into - 4f * letGo * (1f - letGo) * 4f);
            b.Turn(b.head, right, -10f * into);
            b.Knees(right, knee);
            b.Turn(b.armL, right, 16f * letGo);
            b.Turn(b.armR, right, 16f * letGo);
            b.End();
        }

        void PoseServants(double now)
        {
            if (door != null && doorServant != null)
            {
                bool pushing = T.Servant(now) == 2;
                float shown = DoorYaw();
                if (pushing && !servantPushing) servantFrom = shown;
                servantPushing = pushing;
                if (doorServant.gameObject.activeSelf != pushing) doorServant.gameObject.SetActive(pushing);
                if (pushing)
                {
                    float yaw = Mathf.DeltaAngle(servantFrom, shown);
                    doorServant.localPosition = Quaternion.Euler(0f, yaw, 0f) * new Vector3(0f, 0f, 1.5f);
                    doorServant.localRotation = Quaternion.Euler(0f, yaw - 90f, 0f);
                }
            }
            float t = Time.time;
            for (int i = 0; i < setters.Length; i++)
            {
                if (setters[i] == null) continue;
                bool on = t - setDownAt[i] < T.CarryDown;
                if (setters[i].activeSelf != on) setters[i].SetActive(on);
            }
        }

        // The door's turn about its own up, as RevolvingDoor shows it (the rotor's yaw in the door's frame).
        float DoorYaw()
        {
            if (rotor == null) return 0f;
            var local = Quaternion.Inverse(door.transform.rotation) * rotor.rotation;
            return Mathf.Repeat(local.eulerAngles.y, 360f);
        }

        void PoseKeepers(double now)
        {
            float t = Time.time;
            for (int i = 0; i < keepers.Count; i++)
            {
                var k = keepers[i];
                if (k.pivot == null) continue;
                // leaning in: from LeanIn before its eyes glow, through the glow and the lit beams, back over LeanOut
                float u = (float)T.Mod(now - T.EyeAt[k.eye], T.EyeCycle), on = T.EyeWarn + T.EyeLit, lean;
                if (u < on) lean = 1f;
                else if (u < on + LeanOut) lean = 1f - T.Ease((u - on) / LeanOut);
                else if (u > T.EyeCycle - LeanIn) lean = T.Ease((u - (T.EyeCycle - LeanIn)) / LeanIn);
                else lean = 0f;
                float sway = SwayDeg * Mathf.Sin(t * 1.3f + i * 1.7f);
                float age = t - k.caughtAt, start = age < StartLife ? StartDeg * Mathf.Exp(-2f * age) * Mathf.Sin(age * 15f) : 0f;
                float turn = age < StartLife ? 8f * Mathf.Exp(-1.5f * age) * Mathf.Sin(Mathf.Min(age * 6f, Mathf.PI * .5f)) : 0f;
                k.pivot.localRotation = k.rot * Quaternion.AngleAxis(turn, Vector3.up) *
                                        Quaternion.AngleAxis(-(LeanDeg * lean + sway + start), Vector3.forward) *
                                        Quaternion.AngleAxis(.5f * SwayDeg * Mathf.Sin(t * .9f + i), Vector3.right);
            }
        }

        // ------------------------------------------------------------------ particles (made once, after the far cull's pass)

        IEnumerator Particles()
        {
            // PortraitGalleryDressing.Cull gives every renderer under the content a far cut two frames after the dressing:
            // these come after it, so they are not cut as small things
            yield return null;
            yield return null;
            yield return null;
            Textures();
            sparks = Make("PG caught sparks (fx)", dot, new Color(1f, .25f, .15f, 1f), true, 60);
            var fall = sparks.main;
            fall.gravityModifier = 1.1f;
            Fade(sparks, 1f, 0f);
        }

        ParticleSystem Make(string name, Texture2D texture, Color tint, bool additive, int max)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startSpeed = 0f;
            main.maxParticles = max;
            var emission = ps.emission;
            emission.rateOverTime = 0f;
            var shape = ps.shape;
            shape.enabled = false;
            var r = go.GetComponent<ParticleSystemRenderer>();
            var shader = Shader.Find(LitMaterials.ParticlesUnlitName);
            if (shader != null)
            {
                var m = new Material(shader) { mainTexture = texture, color = tint, name = name };
                LitMaterials.MakeTransparent(m, additive);
                r.sharedMaterial = m;
            }
            else Debug.LogWarning("[초상화 회랑 연출 G1·G2] 파티클 셰이더가 없습니다: " + LitMaterials.ParticlesUnlitName);
            r.renderMode = ParticleSystemRenderMode.Billboard;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            ps.Play();
            return ps;
        }

        static void Fade(ParticleSystem ps, float peak, float end)
        {
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(peak, .1f), new GradientAlphaKey(end, 1f) });
            col.color = g;
        }

        static void Textures()
        {
            if (dot != null) return;
            dot = Draw(64, (x, y) => Mathf.Pow(Mathf.Clamp01(1f - Mathf.Sqrt(x * x + y * y)), 1.6f));
        }

        static Texture2D Draw(int n, Func<float, float, float> mask)
        {
            var texture = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "Portrait gallery G1-G2 fx" };
            var pixels = new Color32[n * n];
            for (int j = 0; j < n; j++)
                for (int i = 0; i < n; i++)
                {
                    byte b = (byte)(Mathf.Clamp01(mask((i + .5f) / n * 2f - 1f, (j + .5f) / n * 2f - 1f)) * 255f);
                    pixels[j * n + i] = new Color32(255, 255, 255, b);
                }
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return texture;
        }
    }
}
