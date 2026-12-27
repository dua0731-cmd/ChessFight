using System;
using System.Collections.Generic;
using ChessFight.Gameplay;
using UnityEngine;
using B = ChessFight.PawnRush.RoyalClockTowerBuilder;

namespace ChessFight.PawnRush
{
    public sealed partial class RoyalClockTowerDressing
    {
        static readonly Action<RoyalClockTowerDressing> RoofCrows = d =>
        {
            if (RoyalClockTowerCrows.Enabled) d.gameObject.AddComponent<RoyalClockTowerCrows>().Set(d);
        };
    }

    // The crows on the roofs (R1098 12-20; ArtSource/PawnRush/RoyalClockTowerModels/PLAN.md 17, the user: "지붕 위에 까마귀들이
    // 앉아 있다가 까마귀 소리가 들리면 까마귀 들이 날아가는 거지" -> "1로 해서 메모만 해" -> "옥상에 비둘기 같은 연출 메모 적어
    // 둔거 있어 시작해"). The memo's plan 1, the plain one: eight crows sit two or three to a place on the tower's high
    // ornaments (the bell roofs' crests, the spires' tips, the gate tower's corner finials and its roof's finial, the top of
    // the dial's rim - never near the noon hammers' levers, so nothing gives their answer away); now and then one of them
    // moves - turns its head, bobs, preens, half opens its wings. Once a round of the tower's crow clock one lifts its head
    // and calls; the others go one by one, 0.1 - 0.4 s apart, the caller last, a feather or two drifting down; the flock
    // wheels half round the tower and out over the valley to the north, and 20 - 30 s later they come back one or two at a
    // time to other places, wings spread to brake, and fold them with a snap.
    //
    // Pictures and sounds only: no collider, nothing judged, no online byte. Every moment is a function of the devices'
    // clock (ObstacleClock), so every PC sees and hears the same crows at the same moment.
    // Model: Resources/RoyalClockTower/Models/z3/z3_crow (ArtSource/.../RoyalClockTowerModels/ct_crow.py). Sounds:
    // RoyalClockTowerSfx/CtCrowCaw0 - 3, CtCrowTakeOff, CtCrowLand (ElevenLabs, bake.py).
    [DefaultExecutionOrder(1100)]
    public sealed class RoyalClockTowerCrows : MonoBehaviour
    {
        public static bool Enabled = true;

        const string Model = "RoyalClockTower/Models/z3/z3_crow", Sfx = "RoyalClockTowerSfx/";
        const string FeatherMaterial = "PortraitGallery/Fx/PG Dust";
        const int Crows = 8;
        // the crow clock: one call and flight a round
        const float Round = 90f, CallEarliest = 20f, CallSpread = 25f;
        const float GoFirst = .35f, GapMin = .1f, GapMax = .4f;          // after the call, one by one
        const float BackEarliest = 20f, BackSpread = 12f, ComeIn = 8f;   // after the call: the return starts, its flight in
        const float OutSpeed = 11f, FarAway = 115f;
        const float Lift = .35f, Brake = .7f;                            // the take-off's leap, the landing's braking
        const float IdleBin = 1.6f;                                      // a crow moves every this long (one of them)
        const float CullBelow = .008f;                                   // screen height under which a crow is not drawn
        const float LongestStep = .5f;
        static readonly Color FeatherColour = new Color(.06f, .07f, .1f, 1f);
        static readonly Color FeatherBlack = new Color(.035f, .038f, .05f, 1f);
        static readonly float[] Volume = { .677f, .608f, .584f, .613f };  // CtCrowCaw0 - 3 (bake.py vol)
        const float TakeOffVolume = 1f, LandVolume = .524f;
        const float CawNear = 6f, CawFar = 75f, FlockNear = 5f, FlockFar = 60f, LandNear = 3f, LandFar = 35f;
        static readonly Vector3 Centre = new Vector3(0f, 30f, 36f);     // the tower's middle, high

        // The perches (the builder's frame): feet on the ornament's top; yaw in degrees, 0 = north (+z).
        static readonly (Vector3 at, float yaw)[] Perches =
        {
            // (12-20, the user on a crow standing in the air over the crest: "바닥 위치맞춰") every height measured off the
            // models (a ray down in ct_z1_all_lite / ct_z3_all_lite): the crests' gold rail tops at 31.52, their finials at 32.69
            // the west bell roof's crest (its outer edge): a finial and the rail beside it, twice
            (new Vector3(-16.25f, 32.69f, 29.6f), -70f), (new Vector3(-16.25f, 31.52f, 27.7f), -120f),
            (new Vector3(-16.25f, 32.69f, 45.4f), -60f), (new Vector3(-16.25f, 31.52f, 47.6f), -100f),
            // the east bell roof's crest
            (new Vector3(16.25f, 32.69f, 29.6f), 110f), (new Vector3(16.25f, 31.52f, 27.7f), 70f),
            (new Vector3(16.25f, 32.69f, 45.4f), 120f), (new Vector3(16.25f, 31.52f, 47.6f), 80f),
            // the spires' tips
            (new Vector3(-16.55f, 40.86f, 37.5f), -90f), (new Vector3(16.55f, 40.86f, 37.5f), 90f),
            // the gate tower's corner finials and its roof's finial
            (new Vector3(-4.75f, B.GateCapTop + 1.32f, B.PorchZ1 + .2f), -135f), (new Vector3(4.35f, B.GateCapTop + 1.32f, B.PorchZ1 + .2f), 135f),
            (new Vector3(-4.75f, B.GateCapTop + 1.32f, B.GateZ1 - .2f), -45f), (new Vector3(4.35f, B.GateCapTop + 1.32f, B.GateZ1 - .2f), 45f),
            (new Vector3(-.2f, 25.45f, 59.5f), 10f),
            // the top of the dial's rim, either side of XII (the way out is between them)
            (new Vector3(-2.3f, 22.08f, 55.3f), -15f), (new Vector3(2.3f, 22.08f, 55.3f), 15f),
        };

        sealed class Crow
        {
            public Transform root, body, head, jaw, legs;
            public Transform[] wing = new Transform[2], hand = new Transform[2], folded = new Transform[2];
            public Quaternion headRest, jawRest, legsRest;
            public Quaternion[] wingRest = new Quaternion[2], handRest = new Quaternion[2];
            public Renderer[] views;
            public long pathRound = long.MinValue;
            public Path outPath, inPath;
            public bool shown = true, spread = true;   // so the first Spread(false) hides the spread wings
        }

        sealed class Path
        {
            readonly List<Vector3> pts = new List<Vector3>();
            readonly List<float> at = new List<float>();
            public float Length => at[at.Count - 1];

            public Path(IList<Vector3> ctrl)
            {
                for (int i = 0; i < ctrl.Count - 1; i++)
                {
                    Vector3 p0 = ctrl[Mathf.Max(i - 1, 0)], p1 = ctrl[i], p2 = ctrl[i + 1], p3 = ctrl[Mathf.Min(i + 2, ctrl.Count - 1)];
                    for (int k = 0; k < 16; k++)
                    {
                        float t = k / 16f, t2 = t * t, t3 = t2 * t;
                        pts.Add(.5f * (2f * p1 + (-p0 + p2) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 + (-p0 + 3f * p1 - 3f * p2 + p3) * t3));
                    }
                }
                pts.Add(ctrl[ctrl.Count - 1]);
                float sum = 0f;
                at.Add(0f);
                for (int i = 1; i < pts.Count; i++) { sum += Vector3.Distance(pts[i - 1], pts[i]); at.Add(sum); }
            }

            public Vector3 At(float d)
            {
                d = Mathf.Clamp(d, 0f, Length);
                int lo = 0, hi = at.Count - 1;
                while (hi - lo > 1) { int mid = (lo + hi) / 2; if (at[mid] <= d) lo = mid; else hi = mid; }
                float span = at[hi] - at[lo];
                return Vector3.Lerp(pts[lo], pts[hi], span > 1e-5f ? (d - at[lo]) / span : 0f);
            }
        }

        Transform frame;
        readonly Crow[] crows = new Crow[Crows];
        ParticleSystem feathers;
        readonly AudioSource[] voices = new AudioSource[6];
        int nextVoice;
        double before = double.NaN;
        static readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            clips.Clear();
            black = null;
            Enabled = true;
        }

        public void Set(RoyalClockTowerDressing dressing)
        {
            frame = dressing.transform;
            var fbx = Resources.Load<GameObject>(Model);
            if (fbx == null)
            {
                Debug.LogWarning("[왕실 시계탑 까마귀] 모델이 없습니다: Resources/" + Model);
                enabled = false;
                return;
            }
            var holder = new GameObject("CT crows").transform;
            holder.SetParent(frame, false);
            for (int i = 0; i < Crows; i++)
            {
                var c = new Crow { root = new GameObject("CT crow " + (i + 1)).transform };
                c.root.SetParent(holder, false);
                var model = Instantiate(fbx, c.root, false);
                model.name = "z3_crow";
                foreach (var col in model.GetComponentsInChildren<Collider>(true)) Destroy(col);
                dressing.PaintModel(model);
                Blacken(model);
                foreach (var t in model.GetComponentsInChildren<Transform>(true))
                    switch (t.name)
                    {
                        case "Z3 crow body": c.body = t; break;
                        case "Z3 crow head": c.head = t; break;
                        case "Z3 crow jaw": c.jaw = t; break;
                        case "Z3 crow legs": c.legs = t; break;
                        case "Z3 crow wing L": c.wing[0] = t; break;
                        case "Z3 crow wing R": c.wing[1] = t; break;
                        case "Z3 crow hand L": c.hand[0] = t; break;
                        case "Z3 crow hand R": c.hand[1] = t; break;
                        case "Z3 crow folded L": c.folded[0] = t; break;
                        case "Z3 crow folded R": c.folded[1] = t; break;
                    }
                if (c.body == null || c.head == null || c.jaw == null || c.legs == null || c.wing[0] == null || c.wing[1] == null ||
                    c.hand[0] == null || c.hand[1] == null || c.folded[0] == null || c.folded[1] == null)
                {
                    Debug.LogWarning("[왕실 시계탑 까마귀] 모델의 조각 이름이 맞지 않습니다: " + Model);
                    Destroy(holder.gameObject);
                    enabled = false;
                    return;
                }
                c.headRest = c.head.localRotation;
                c.jawRest = c.jaw.localRotation;
                c.legsRest = c.legs.localRotation;
                for (int s = 0; s < 2; s++) { c.wingRest[s] = c.wing[s].localRotation; c.handRest[s] = c.hand[s].localRotation; }
                c.views = model.GetComponentsInChildren<Renderer>(true);
                var lod = c.root.gameObject.AddComponent<LODGroup>();
                lod.SetLODs(new[] { new LOD(CullBelow, c.views) });
                lod.RecalculateBounds();
                crows[i] = c;
            }
            feathers = Feathers(holder);
            for (int i = 0; i < voices.Length; i++)
            {
                var go = new GameObject("CT crow sound " + (i + 1));
                go.transform.SetParent(holder, false);
                var a = go.AddComponent<AudioSource>();
                a.playOnAwake = false;
                a.spatialBlend = 1f;
                a.rolloffMode = AudioRolloffMode.Linear;
                a.dopplerLevel = 0f;
                SectionSoundGate.Gate(a);
                voices[i] = a;
            }
            Debug.Log("[왕실 시계탑 까마귀] " + Crows + "마리 · 앉을 자리 " + Perches.Length + "곳");
        }

        // The tower's ink reads blue-grey in the sun: the crows' feathers get a copy near black with a little sheen.
        static Material black;

        static void Blacken(GameObject model)
        {
            foreach (var r in model.GetComponentsInChildren<Renderer>(true))
            {
                var mats = r.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < mats.Length; i++)
                {
                    if (mats[i] == null || !mats[i].name.StartsWith("CT_Ink")) continue;
                    if (black == null)
                    {
                        black = new Material(mats[i]) { name = "CT crow feathers" };
                        if (black.HasProperty("_BaseColor")) black.SetColor("_BaseColor", FeatherBlack);
                        if (black.HasProperty("_Color")) black.SetColor("_Color", FeatherBlack);
                        if (black.HasProperty("_Smoothness")) black.SetFloat("_Smoothness", .42f);
                        if (black.HasProperty("_BaseMap")) black.SetTexture("_BaseMap", null);
                    }
                    mats[i] = black;
                    changed = true;
                }
                if (changed) r.sharedMaterials = mats;
            }
        }

        // ------------------------------------------------------------------ the crow clock

        static float H(long a, int b)
        {
            unchecked
            {
                ulong x = (ulong)a * 0x9E3779B97F4A7C15UL ^ (ulong)(b + 1) * 0xC2B2AE3D27D4EB4FUL;
                x ^= x >> 31; x *= 0xBF58476D1CE4E5B9UL; x ^= x >> 29; x *= 0x94D049BB133111EBUL; x ^= x >> 32;
                return (x & 0xFFFFFF) / (float)0x1000000;
            }
        }

        static float CallAt(long r) => CallEarliest + CallSpread * H(r, 1);
        static int Caller(long r) => (int)(H(r, 2) * Crows) % Crows;
        static int CallTake(long r) => (int)(H(r, 3) * 4) % 4;

        // Which perch each crow sits on through round r (from its landing in round r - 1 until it goes in round r).
        static int PerchOf(long r, int crow)
        {
            var order = new int[Perches.Length];
            for (int i = 0; i < order.Length; i++) order[i] = i;
            for (int i = order.Length - 1; i > 0; i--)
            {
                int j = (int)(H(r, 100 + i) * (i + 1)) % (i + 1);
                (order[i], order[j]) = (order[j], order[i]);
            }
            return order[crow];
        }

        // Seconds into round r each crow goes: the others by their distance from the caller, the caller last.
        static float GoesAt(long r, int crow)
        {
            int caller = Caller(r);
            var me = Perches[PerchOf(r, crow)].at;
            var call = Perches[PerchOf(r, caller)].at;
            float t = CallAt(r) + GoFirst;
            int ahead = 0;
            for (int k = 0; k < Crows; k++)
            {
                if (k == crow || k == caller) continue;
                float dk = Vector3.Distance(Perches[PerchOf(r, k)].at, call), dm = Vector3.Distance(me, call);
                if (dk < dm || (Mathf.Approximately(dk, dm) && k < crow)) ahead++;
            }
            if (crow == caller) ahead = Crows - 1;
            for (int k = 0; k < ahead; k++) t += Mathf.Lerp(GapMin, GapMax, H(r * 31 + k, 4));
            return t;
        }

        static float LandsAt(long r, int crow) => CallAt(r) + BackEarliest + BackSpread * H(r * 17 + crow, 5) + ComeIn;

        // For the pictures (RoyalClockTowerPlayShots): round r's moments and places, in the builder's frame.
        public static float CallTime(long r) => CallAt(r);
        public static float FirstGoes(long r) { float f = float.MaxValue; for (int i = 0; i < Crows; i++) f = Mathf.Min(f, GoesAt(r, i)); return f; }
        public static float LandTime(long r, int crow) => LandsAt(r, crow);
        public static int CallerOf(long r) => Caller(r);
        public static Vector3 PerchAt(long r, int crow) => Perches[PerchOf(r, crow)].at;
        // an eye `far` metres out from a perch (away from the tower's middle), `up` above it
        public static Vector3 EyeOn(Vector3 perch, float far, float up, float swing = 0f)
        {
            var o = perch - Centre; o.y = 0f; o.Normalize();
            o = Quaternion.Euler(0f, swing, 0f) * o;
            return perch + o * far + Vector3.up * up;
        }

        Path OutPath(long r, int crow)
        {
            var p0 = Perches[PerchOf(r, crow)].at;
            var outward = p0 - Centre; outward.y = 0f; outward.Normalize();
            float sweep = H(r, 6) < .5f ? 1f : -1f;
            float a0 = Mathf.Atan2(p0.z - Centre.z, p0.x - Centre.x);
            float radius = 27f + 3f * H(r * 7 + crow, 7);
            var ctrl = new List<Vector3> { p0, p0 + Vector3.up * 2.2f + outward * 1.6f };
            for (int k = 1; k <= 3; k++)
            {
                float a = a0 + sweep * Mathf.PI * (k / 3f);
                ctrl.Add(new Vector3(Centre.x + Mathf.Cos(a) * radius, 38f + crow * .7f + k * 1.5f, Centre.z + Mathf.Sin(a) * radius));
            }
            var last = ctrl[ctrl.Count - 1];
            ctrl.Add(new Vector3(last.x * .5f + (crow - 3.5f) * 4f, 50f, 36f + 90f));
            ctrl.Add(new Vector3((crow - 3.5f) * 9f, 58f, 36f + 175f));
            return new Path(ctrl);
        }

        Path InPath(long r, int crow)
        {
            var p1 = Perches[PerchOf(r + 1, crow)].at;
            var outward = p1 - Centre; outward.y = 0f; outward.Normalize();
            float side = H(r * 13 + crow, 8) < .5f ? -1f : 1f;
            var ctrl = new List<Vector3>
            {
                new Vector3(side * 70f + (crow - 3.5f) * 5f, 52f, 36f + 150f),
                new Vector3(p1.x + outward.x * 22f + side * 8f, p1.y + 12f, p1.z + outward.z * 22f + 10f),
                p1 + outward * 4f + Vector3.up * 3.5f,
                p1 + outward * 1.1f + Vector3.up * .7f,
                p1,
            };
            return new Path(ctrl);
        }

        // ------------------------------------------------------------------ each frame

        void Update()
        {
            if (frame == null) return;
            double now = ObstacleClock.Now;
            long r = (long)Math.Floor(now / Round);
            float u = (float)(now - r * (double)Round);
            for (int i = 0; i < Crows; i++) Pose(i, r, u, now);
            if (!double.IsNaN(before) && now > before && now - before < LongestStep) Moments(before, now);
            before = now;
        }

        void Pose(int i, long r, float u, double now)
        {
            var c = crows[i];
            float goes = GoesAt(r, i), lands = LandsAt(r, i);
            if (u < goes)
            {
                Perched(c, i, Perches[PerchOf(r, i)], r, u, now);
                return;
            }
            if (u >= lands)
            {
                Perched(c, i, Perches[PerchOf(r + 1, i)], r, u, now);
                return;
            }
            if (c.pathRound != r)
            {
                c.pathRound = r;
                c.outPath = OutPath(r, i);
                c.inPath = InPath(r, i);
            }
            float comesIn = lands - ComeIn;
            if (u < comesIn)
            {
                float t = u - goes;
                // a leap, then up to speed over 1.5 s
                float d = t < 1.5f ? OutSpeed * t * t / 3f : OutSpeed * (.75f + (t - 1.5f));
                if (d >= c.outPath.Length) { Show(c, false); return; }
                Fly(c, c.outPath, d, OutSpeed, t, t < Lift ? t / Lift : 1f, false, 0f);
            }
            else
            {
                float k = (u - comesIn) / ComeIn;
                float eased = 1f - (1f - k) * (1f - k);                  // slowing to the perch
                float d = c.inPath.Length * eased;
                float left = (lands - u);
                Fly(c, c.inPath, d, c.inPath.Length * 2f * (1f - k) / ComeIn, u - comesIn, 1f, left < Brake, left < Brake ? 1f - left / Brake : 0f);
            }
        }

        void Show(Crow c, bool on)
        {
            if (c.shown == on) return;
            c.shown = on;
            foreach (var v in c.views) if (v != null) v.enabled = on;
            if (on) Spread(c, c.spread, true);
        }

        void Spread(Crow c, bool spread, bool force = false)
        {
            if (c.spread == spread && !force) return;
            c.spread = spread;
            if (!c.shown) return;
            for (int s = 0; s < 2; s++)
            {
                foreach (var v in c.wing[s].GetComponentsInChildren<Renderer>(true)) v.enabled = spread;
                foreach (var v in c.folded[s].GetComponentsInChildren<Renderer>(true)) v.enabled = !spread;
            }
        }

        // An axis of the crow's own frame (x right, y up, z forward), in the frame of `part`'s parent.
        Vector3 Axis(Crow c, Transform part, Vector3 own) => part.parent.InverseTransformDirection(c.root.TransformDirection(own));

        void Turn(Crow c, Transform part, Quaternion rest, Vector3 own, float degrees) =>
            part.localRotation = Quaternion.AngleAxis(degrees, Axis(c, part, own)) * rest;

        void Perched(Crow c, int i, (Vector3 at, float yaw) perch, long r, float u, double now)
        {
            Show(c, true);
            c.root.localPosition = perch.at;
            c.root.localRotation = Quaternion.Euler(0f, perch.yaw, 0f);
            c.legs.localRotation = c.legsRest;
            // the idle moves: every IdleBin one crow moves - head turns (held), a bob, a preen, wings half open
            long bin = (long)Math.Floor(now / IdleBin);
            float into = (float)(now - bin * (double)IdleBin);
            float yaw = 0f, pitch = 0f, half = 0f;
            for (long b = bin; b > bin - 14; b--)
            {
                if ((int)(H(b, 20) * Crows) % Crows != i) continue;
                int act = (int)(H(b, 21) * 4) % 4;
                if (act == 0) { yaw = Mathf.Lerp(-55f, 55f, H(b, 22)); break; }   // a held head turn: the newest one counts
            }
            // the previous turn, eased into the newest over 0.25 s
            if ((int)(H(bin, 20) * Crows) % Crows == i)
            {
                int act = (int)(H(bin, 21) * 4) % 4;
                float k = Mathf.Clamp01(into / .25f);
                float w = Mathf.Sin(Mathf.PI * Mathf.Clamp01(into / 1.2f));
                if (act == 0)
                {
                    float was = 0f;
                    for (long b = bin - 1; b > bin - 14; b--)
                        if ((int)(H(b, 20) * Crows) % Crows == i && (int)(H(b, 21) * 4) % 4 == 0) { was = Mathf.Lerp(-55f, 55f, H(b, 22)); break; }
                    yaw = Mathf.Lerp(was, yaw, k * k * (3f - 2f * k));
                }
                else if (act == 1) pitch = 22f * Mathf.Sin(Mathf.PI * Mathf.Clamp01(into / .35f));        // a bob
                else if (act == 2) { pitch = 38f * w; yaw += 70f * w * (H(bin, 23) < .5f ? -1f : 1f); }  // a preen at the wing
                else half = w;                                                                              // wings half open
            }
            // the call: head up, beak open with each caw
            float call = CallAt(r);
            if (i == Caller(r))
            {
                float t = u - call;
                if (t > -.3f && t < 2.6f)
                {
                    float up = Mathf.Clamp01((t + .3f) / .3f) * Mathf.Clamp01((2.6f - t) / .3f);
                    pitch -= 32f * up;
                    float caw = t > 0f ? Mathf.Max(0f, Mathf.Sin(t * Mathf.PI * 2f / .55f)) : (t > -.08f ? .4f : 0f);
                    Turn(c, c.jaw, c.jawRest, Vector3.right, 26f * caw * up);
                }
                else c.jaw.localRotation = c.jawRest;
            }
            else c.jaw.localRotation = c.jawRest;
            c.head.localRotation = Quaternion.AngleAxis(pitch, Axis(c, c.head, Vector3.right)) *
                                   Quaternion.AngleAxis(yaw, Axis(c, c.head, Vector3.up)) * c.headRest;
            if (half > .01f)
            {
                Spread(c, true);
                for (int s = 0; s < 2; s++)
                {
                    float side = s == 0 ? -1f : 1f;
                    c.wing[s].localRotation = Quaternion.AngleAxis(side * Mathf.Lerp(95f, 35f, half), Axis(c, c.wing[s], Vector3.up)) *
                                              Quaternion.AngleAxis(side * 10f * half, Axis(c, c.wing[s], Vector3.forward)) * c.wingRest[s];
                    c.hand[s].localRotation = Quaternion.AngleAxis(side * Mathf.Lerp(140f, 40f, half), Axis(c, c.hand[s], Vector3.up)) * c.handRest[s];
                }
            }
            else Spread(c, false);
        }

        // On the wing at distance d along the path; t: seconds in this flight; open: how far the wings are out (the
        // take-off's leap); braking: the last metres to the perch (body up, wings forward, legs down).
        void Fly(Crow c, Path path, float d, float speed, float t, float open, bool braking, float brake)
        {
            var p = path.At(d);
            if ((p - Centre).sqrMagnitude > FarAway * FarAway) { Show(c, false); return; }
            Show(c, true);
            Spread(c, true);
            var ahead = path.At(d + 1.2f) - p;
            var back = p - path.At(d - 1.2f);
            if (ahead.sqrMagnitude < 1e-4f) ahead = back;
            if (ahead.sqrMagnitude < 1e-4f) ahead = Vector3.forward;
            var flat = new Vector3(ahead.x, 0f, ahead.z);
            float turn = Vector3.SignedAngle(new Vector3(back.x, 0f, back.z), flat, Vector3.up);
            float bank = Mathf.Clamp(-turn * 1.2f, -40f, 40f);
            float climb = Mathf.Clamp(-Mathf.Atan2(ahead.y, flat.magnitude) * Mathf.Rad2Deg, -30f, 30f);
            float rear = braking ? -40f * brake : 0f;
            c.root.localPosition = p;
            c.root.localRotation = Quaternion.LookRotation(flat.sqrMagnitude > 1e-4f ? flat : Vector3.forward, Vector3.up) *
                                   Quaternion.Euler(climb * .6f + rear, 0f, bank);
            // wingbeats: fast and deep climbing out and braking, slower with glides on the circle
            float glide = Mathf.Clamp01(Mathf.Sin(t * .9f + c.root.GetSiblingIndex()) * 1.6f - .3f);
            bool hard = t < 2.5f || braking;
            float rate = hard ? 4.2f : 3.1f, depth = hard ? 52f : Mathf.Lerp(42f, 6f, glide);
            float phase = t * rate * Mathf.PI * 2f + c.root.GetSiblingIndex();
            float beat = Mathf.Sin(phase);
            for (int s = 0; s < 2; s++)
            {
                float side = s == 0 ? -1f : 1f;
                float fold = (1f - open) * 90f;
                c.wing[s].localRotation = Quaternion.AngleAxis(side * fold, Axis(c, c.wing[s], Vector3.up)) *
                                          Quaternion.AngleAxis(side * (beat * depth + (braking ? 25f * brake : 8f)), Axis(c, c.wing[s], Vector3.forward)) *
                                          (braking ? Quaternion.AngleAxis(-side * 30f * brake, Axis(c, c.wing[s], Vector3.up)) : Quaternion.identity) * c.wingRest[s];
                // the hand sweeps back on the upstroke
                float upstroke = Mathf.Max(0f, Mathf.Cos(phase)) * (depth / 52f);
                c.hand[s].localRotation = Quaternion.AngleAxis(side * (30f * upstroke + fold * 1.4f), Axis(c, c.hand[s], Vector3.up)) *
                                          Quaternion.AngleAxis(side * 12f * beat * (depth / 52f), Axis(c, c.hand[s], Vector3.forward)) * c.handRest[s];
            }
            // legs tucked back in flight, swung down and forward to land
            float tuck = Mathf.Lerp(Mathf.Lerp(0f, 75f, Mathf.Clamp01(t / .6f)), -25f, brake);
            Turn(c, c.legs, c.legsRest, Vector3.right, tuck);
            c.head.localRotation = Quaternion.AngleAxis(-10f * brake + 8f, Axis(c, c.head, Vector3.right)) * c.headRest;
            c.jaw.localRotation = c.jawRest;
        }

        // ------------------------------------------------------------------ the moments (sounds, feathers)

        void Moments(double from, double to)
        {
            long r = (long)Math.Floor(to / Round);
            for (long rr = r - 1; rr <= r; rr++)
            {
                double start = rr * (double)Round;
                bool Crossed(float mark) => from < start + mark && start + mark <= to;
                int caller = Caller(rr);
                if (Crossed(CallAt(rr)))
                    Play("CtCrowCaw" + CallTake(rr), W(Perches[PerchOf(rr, caller)].at), Volume[CallTake(rr)], CawNear, CawFar);
                float first = float.MaxValue;
                int firstCrow = 0;
                for (int i = 0; i < Crows; i++)
                {
                    float g = GoesAt(rr, i);
                    if (g < first) { first = g; firstCrow = i; }
                    if (Crossed(g)) Feathers(W(Perches[PerchOf(rr, i)].at), rr * 41 + i);
                    if (Crossed(LandsAt(rr, i))) Play("CtCrowLand", W(Perches[PerchOf(rr + 1, i)].at), LandVolume, LandNear, LandFar);
                }
                if (Crossed(first)) Play("CtCrowTakeOff", W(Perches[PerchOf(rr, firstCrow)].at), TakeOffVolume, FlockNear, FlockFar);
            }
        }

        Vector3 W(Vector3 local) => frame.TransformPoint(local + Vector3.up * .3f);

        void Play(string name, Vector3 at, float volume, float near, float far)
        {
            if ((SectionSoundGate.EarOr(at) - at).sqrMagnitude > far * far) return;
            if (!clips.TryGetValue(name, out var clip))
            {
                clip = Resources.Load<AudioClip>(Sfx + name);
                clips[name] = clip;
                if (clip == null) Debug.LogWarning("[왕실 시계탑 까마귀] 소리 파일이 없어 재생하지 않습니다: Resources/" + Sfx + name);
            }
            if (clip == null) return;
            var a = voices[nextVoice];
            nextVoice = (nextVoice + 1) % voices.Length;
            a.transform.position = at;
            a.minDistance = near;
            a.maxDistance = far;
            a.pitch = UnityEngine.Random.Range(.96f, 1.04f);
            a.volume = 1f;
            a.PlayOneShot(clip, volume);
            SoundTap.Say(clip, at, volume);   // editor only: the map online check (R1194)
        }

        // A feather or two off a crow as it goes, drifting down, turning.
        ParticleSystem Feathers(Transform holder)
        {
            var mat = Resources.Load<Material>(FeatherMaterial);
            if (mat == null) return null;
            var go = new GameObject("CT crow feathers");
            go.transform.SetParent(holder, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = 6f;
            main.startSpeed = .4f;
            main.startSize3D = true;
            main.startSizeX = .05f;
            main.startSizeY = .16f;
            main.startSizeZ = .05f;
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = FeatherColour;
            main.gravityModifier = .025f;
            main.maxParticles = 32;
            var em = ps.emission;
            em.enabled = false;
            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = .25f;
            var rot = ps.rotationOverLifetime;
            rot.enabled = true;
            rot.z = new ParticleSystem.MinMaxCurve(-2.5f, 2.5f);
            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = .35f;
            noise.frequency = .4f;
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, .8f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            var rend = go.GetComponent<ParticleSystemRenderer>();
            rend.sharedMaterial = mat;
            rend.renderMode = ParticleSystemRenderMode.Billboard;
            ps.Play();
            return ps;
        }

        void Feathers(Vector3 at, long seed)
        {
            if (feathers == null) return;
            int n = H(seed, 30) < .45f ? 0 : (H(seed, 31) < .6f ? 1 : 2);   // a few of the crows shed one or two
            if (n == 0) return;
            var p = new ParticleSystem.EmitParams { position = at, applyShapeToPosition = true };
            feathers.Emit(p, n);
        }
    }
}
