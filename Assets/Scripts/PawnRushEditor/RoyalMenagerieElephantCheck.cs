using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using ChessFight.Gameplay;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;
using B = ChessFight.PawnRush.RoyalMenagerieBuilder;
using T = ChessFight.PawnRush.RoyalMenagerieTimes;

namespace ChessFight.PawnRush.Editor
{
    // RoyalMenageriePlayCheck: the elephants' (and giraffes') samples and pictures, P38 and P38b.
    // Moved out of RoyalMenagerieValidation.cs unchanged (2026-12-23) so each animal can be worked on in its own file.
    public static partial class RoyalMenageriePlayCheck
    {
        // 12-22 (R1121, the elephants changed - the user "코끼리는 4마리로 줄이고 플레이어를 따라가는 추적을 넣은 뒤, 휘두르는게
        // 아니라 코로 잡고 코로 감싸면서 돌릴거야"): the south-west elephant walking after its stand-in, turning, and its catch
        // pictured at its moments (the coil, held before its eyes, the unwind, spun down); the north-east one's empty coil;
        // where the caught one is set down; the ears' gap between elephants; the giraffe's eating pictured at its moments.
        // frame by frame (P38): the fastest a bone may move (m/s) or turn (deg/s) between two poses by its clock, the body's
        // fastest walk, turn and change of speed (the device's own: 1.2 m/s, 50 deg/s, 1.7 m/s2 - room for the frames' spread)
        // (the unwind whips the trunk's tip round: 260 deg in 0.35 s, 1,139 deg/s at its fastest - a turn, not a pop)
        // a bone faster than the trunk's strike (4.5 m out in 0.45 s, 16 m/s at its fastest), or its speed changing more than
        // EleKickMost between two frames (a jump, not a swing), fails
        const float EleKickMost = 400f;
        const float EleBoneMost = 20f, EleSpinMost = 1440f, EleRootMost = 1.4f, EleRootTurnMost = 60f, EleRootAccelMost = 6f;
        static readonly (float at, string name)[] EleMoments =
            { (T.LockT + .35f, "coil"), (T.LockT + T.LiftT + .12f, "held_stare"), (T.LockT + T.LiftT + T.StareT + .17f, "unwind"), (T.LockT + T.LiftT + T.StareT + T.PullT + .3f, "spun_down") };
        // the empty loop whole before its eyes, the head tilted one way, then the other (12-22: shot from its side, slanted)
        static readonly (float at, string name)[] EleMissMoments = { (T.LockT + .85f, "empty_coil"), (T.LockT + 1.4f, "empty_tilt") };
        // 12-22 판정 맞춤 (R1121, the user "장치 판정 변경하고 남은 점 보완"): each giraffe once, held down between its bites
        // (1.6 - 2.4 s of its cycle): its skin baked (BakeMesh) into a collider of its own, rays straight down along its walk
        // line (the back and the lowered neck, every 0.1 m; the skin's highest across +-0.3 m, as rm_fit_giraffe_floor.py
        // reads it) against the judged floor's top there (its back's and neck's pieces); its mouth's tip against the trough
        // (the grey trough's footprint, the greens 9.3 - 9.8 m up); stand-in pawns on the walk line pictured from the side.
        static readonly float[] girSkinAbove = new float[2], girSkinBelow = new float[2], girMouthOut = new float[2], girMouthY = new float[2];
        static readonly int[] girRays = new int[2];
        static readonly bool[] girFloorDone = new bool[2];

        // The highest point of the given triangles straight over p (x, z), or -infinity.
        static float SkinTopOver(Vector3[] vs, int[] tris, List<int> which, Vector3 p)
        {
            float best = float.NegativeInfinity;
            foreach (int t in which)
            {
                Vector3 a = vs[tris[t]], b = vs[tris[t + 1]], c = vs[tris[t + 2]];
                float d = (b.z - c.z) * (a.x - c.x) + (c.x - b.x) * (a.z - c.z);
                if (Mathf.Abs(d) < 1e-9f) continue;
                float u = ((b.z - c.z) * (p.x - c.x) + (c.x - b.x) * (p.z - c.z)) / d;
                float w = ((c.z - a.z) * (p.x - c.x) + (a.x - c.x) * (p.z - c.z)) / d;
                if (u < 0f || w < 0f || u + w > 1f) continue;
                best = Mathf.Max(best, u * a.y + w * b.y + (1f - u - w) * c.y);
            }
            return best;
        }

        static void GiraffeFloorSample()
        {
            if (steps <= 1)
                for (int i = 0; i < 2; i++) { girFloorDone[i] = false; girRays[i] = 0; girSkinAbove[i] = girSkinBelow[i] = 0f; girMouthOut[i] = girMouthY[i] = float.NaN; }
            if (placed == null || zoo == null) return;
            foreach (var gm in placed.GetComponentsInChildren<GiraffeMotion>())
            {
                int i = gm.Index;
                if (i < 0 || i > 1 || girFloorDone[i] || !gm.Live || gm.Phase < 1.6f || gm.Phase > 2.4f) continue;
                girFloorDone[i] = true;
                SkinnedMeshRenderer skin = null;
                foreach (var r in gm.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                    if (!r.name.Contains("LOD1") && (skin == null || r.sharedMesh != null && skin.sharedMesh != null && r.sharedMesh.vertexCount > skin.sharedMesh.vertexCount)) skin = r;
                if (skin == null) continue;
                // the skin as it is drawn now (BakeMesh), in the zoo's frame; a MeshCollider made from it in Play was never hit,
                // so the skin's top over a point is found from its triangles (straight down)
                var baked = new Mesh();
                skin.BakeMesh(baked, true);
                var vs = baked.vertices;
                var tris = baked.triangles;
                Object.Destroy(baked);
                // BakeMesh's space (with or without the renderer's scale) differs between Unity versions: take the frame whose
                // box matches the drawn one
                var noScale = Matrix4x4.TRS(skin.transform.position, skin.transform.rotation, Vector3.one);
                var bakedAt = noScale;
                float bestOff = float.PositiveInfinity;
                foreach (var cand in new[] { noScale, skin.transform.localToWorldMatrix })
                {
                    var box = new Bounds(cand.MultiplyPoint3x4(vs[0]), Vector3.zero);
                    foreach (var v in vs) box.Encapsulate(cand.MultiplyPoint3x4(v));
                    float off = (box.size - skin.bounds.size).magnitude + (box.center - skin.bounds.center).magnitude;
                    if (off < bestOff) { bestOff = off; bakedAt = cand; }
                }
                for (int v = 0; v < vs.Length; v++) vs[v] = zoo.InverseTransformPoint(bakedAt.MultiplyPoint3x4(vs[v]));
                int topCount = 0;
                var topTris = new List<int>();     // the triangles high enough to be the back or the neck
                for (int t = 0; t < tris.Length; t += 3)
                    if (Mathf.Max(vs[tris[t]].y, vs[tris[t + 1]].y, vs[tris[t + 2]].y) > T.L2 - .2f) topTris.Add(t);
                topCount = topTris.Count;
                var line = T.GirNeckLine[i];
                float end = line[line.Length - 1].z;
                for (float a = -T.GirBack + .1f; a <= end - .05f; a += .1f)
                {
                    Vector3 top = T.GirTopAt(i, a);
                    Vector3 across = (a < 0f ? T.GirBodyTurn(i) : T.GirNeckFrame(i)) * Vector3.right;
                    float floorY = float.NegativeInfinity;
                    foreach (var h in Physics.RaycastAll(zoo.TransformPoint(top + Vector3.up * 3f), Vector3.down, 8f, ~0, QueryTriggerInteraction.Ignore))
                        if (h.collider.name == "RM giraffe's back" || h.collider.name == "RM giraffe's neck")
                            floorY = Mathf.Max(floorY, zoo.InverseTransformPoint(h.point).y);
                    float skinY = float.NegativeInfinity;
                    for (int k = -3; k <= 3; k++)
                        skinY = Mathf.Max(skinY, SkinTopOver(vs, tris, topTris, top + across * (k * .1f)));
                    if (float.IsNegativeInfinity(floorY) || float.IsNegativeInfinity(skinY)) continue;
                    girRays[i]++;
                    girSkinAbove[i] = Mathf.Max(girSkinAbove[i], skinY - floorY);
                    girSkinBelow[i] = Mathf.Max(girSkinBelow[i], floorY - skinY);
                }
                // the mouth: in the trough's footprint (the grey trough: 1.2 x 2.2 m, turned PenB0), at its greens
                Vector3 m = zoo.InverseTransformPoint(gm.MouthTip);
                Vector3 d = Quaternion.Inverse(Quaternion.Euler(0f, T.PenB0, 0f)) * (m - T.P(T.PenB0 - .9f, T.NeckR[i], m.y));
                girMouthOut[i] = Mathf.Max(0f, Mathf.Abs(d.x) - .6f) + Mathf.Max(0f, Mathf.Abs(d.z) - 1.1f);
                girMouthY[i] = m.y;
                // the pictures: stand-in pawns (0.8 m, their feet on the judged top) along the walk line, from the side; the mouth
                var marks = new List<GameObject>();
                try
                {
                    var white = new Material(Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color")) { color = new Color(.95f, .95f, 1f) };
                    if (white.HasProperty("_BaseColor")) white.SetColor("_BaseColor", new Color(.95f, .95f, 1f));
                    for (float a = -3.6f; a <= end - .2f; a += 1.2f)
                    {
                        Vector3 feet = zoo.TransformPoint(T.GirTopAt(i, a));
                        var body = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                        body.transform.position = feet + Vector3.up * .3f;
                        body.transform.localScale = new Vector3(.4f, .3f, .4f);
                        var headBall = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                        headBall.transform.position = feet + Vector3.up * .7f;
                        headBall.transform.localScale = Vector3.one * .3f;
                        foreach (var go in new[] { body, headBall })
                        {
                            Object.DestroyImmediate(go.GetComponent<Collider>());
                            go.GetComponent<Renderer>().sharedMaterial = white;
                            marks.Add(go);
                        }
                    }
                    Vector3 mid = T.GirTopAt(i, end * .5f - 1f);
                    Vector3 side = T.GirBodyTurn(i) * (i == 0 ? Vector3.left : Vector3.right);
                    var cam = new GameObject("Giraffe floor camera").AddComponent<Camera>();
                    try
                    {
                        PlayShot(cam, "rm_play_gir_floor_side_" + i, mid + side * 6f + Vector3.up * .6f, mid + Vector3.up * .2f, 55f);
                        Vector3 fwd = T.GirNeckFrame(i) * Vector3.forward;
                        PlayShot(cam, "rm_play_gir_mouth_" + i, m + fwd * 2.2f + side * 1.4f + Vector3.up * 1.1f, m, 50f);
                    }
                    finally { Object.Destroy(cam.gameObject); }
                }
                finally { foreach (var go in marks) Object.Destroy(go); }
                Log("      giraffe " + i + " held down (" + gm.Now + "): skin over the judged floor up to " + F(girSkinAbove[i]) + " m, under it up to " + F(girSkinBelow[i])
                    + " m (" + girRays[i] + " rays, every 0.1 m from the rump to the neck's end; the skin " + vs.Length + " points, " + topCount + " high triangles); its mouth's tip " + F(girMouthY[i]) + " m up, " + F(girMouthOut[i]) + " m outside the trough");
            }
        }

        static readonly (float at, string name, bool far)[] GirMoments =
            { (.6f, "bite", false), (4.6f, "pull", false), (6.3f, "chew", false), (6.4f, "chew_course", true), (9.2f, "stub", false) };
        static readonly HashSet<string> eleShots = new HashSet<string>();
        // 12-22 (the user: "코끼리는 계속 자연스럽게 움직이다가 타겟을 포작하면 자연스럽게 타겟쪽으로 가게 그리고 끝난 후도
        // 자연스럽게 … 프레임별로"): what each followed elephant did the frame before (each change pictured the frame after and,
        // where it can be seen coming, just before); seconds grazed and metres strolled at rest by all of them
        static readonly Dictionary<int, HuntingElephant.Does> eleWas = new Dictionary<int, HuntingElephant.Does>();
        static readonly Dictionary<int, Vector3> eleIdleAt = new Dictionary<int, Vector3>();
        static float eleGrazeT, eleStrollM, eleGrazeBeat, eleStrollBeat;
        static bool eleRestSet;
        static Walker caughtOne, dodger;
        static int dropsSeen;
        // 12-22 a real pawn (a run with RM_ELE_REALPAWN=1; the stand-ins are boxes): a RagdollPawn standing 5 m west of the
        // south-east elephant, caught, wound, lifted, spun and set down by it - is its body inside the coil, untwisted, and
        // on its feet or staggering after (pictures and its hips logged at the catch's moments and after the set-down)
        const string RealPawnPath = "Assets/Prefabs/RagdollPawn.prefab";
        static GameObject realPawn;
        static ICharacterDriver realDriver;
        static double realBackAt = double.NaN, realPlacedAt = double.NaN;
        static bool realHeld;
        static readonly HashSet<string> realShots = new HashSet<string>();
        // 12-22 (the coordinator: "고리 가장자리에 선 폰과 달리는 폰으로 정말 그런지 재 보세요"): RM_ELE_REALMODE picks what the
        // real pawn does as the south-east elephant reaches for it - "centre" stands (the ring's middle), "edge" steps sideways
        // for 0.5 s from the lock (near the ring's edge as it closes), "run" runs sideways from just before the lock on through
        // the close. At the close (the first frame it is Hold or Empty): its neck from the drawn coil's middle (across the
        // coil's axis, along it) and from the ring's middle, caught or not, the trunk's tip fastest through the reach, and
        // pictures from the side and from above.
        static string realMode = "centre";
        static ILaunchable realOne;
        static double realMoveFrom = double.NaN, realMoveTo = double.NaN, realTipWasAt = double.NaN;
        static Vector3 realMoveWay, realTipWas;
        static HuntingElephant.Does realDoingWas = HuntingElephant.Does.Idle;
        static Transform realTrunkTip;
        static float realTipMost;
        static int realCloses;

        static void RealPawnPlace(Transform frame)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(RealPawnPath);
            if (prefab == null) { Log("      no real pawn: nothing at " + RealPawnPath); return; }
            if (Environment.GetEnvironmentVariable("RM_ELE_REALMODE") == "cross") { CrossPlace(prefab, frame); return; }
            realPawn = Object.Instantiate(prefab, frame.TransformPoint(T.ElephantSpot(3) + V(-5f, 0f, 1.5f)), frame.rotation * Quaternion.Euler(0f, 90f, 0f));
            realPawn.name = "R1121 real pawn west of the south-east elephant";
            realPlacedAt = Time.timeAsDouble;
            realDriver = realPawn.GetComponentInChildren<ICharacterDriver>();
            realOne = realDriver as ILaunchable;
            if (realOne == null) realOne = realPawn.GetComponentInChildren<ILaunchable>();
            if (realDriver is ITeamAssignable member) member.AssignTeam(0);
            realDriver?.SetCommand(default);
            string mode = Environment.GetEnvironmentVariable("RM_ELE_REALMODE");
            realMode = mode == "edge" || mode == "run" ? mode : "centre";
            Log("      a real pawn (" + RealPawnPath + ") stands 5 m west of the south-east elephant" + (realDriver == null ? " - no ICharacterDriver on it" : "")
                + "; as it reaches: " + (realMode == "edge" ? "steps sideways 0.5 s from the lock" : realMode == "run" ? "runs sideways from just before the lock on" : "stands"));
        }

        // 12-23 (the user: "이 구간이 너무 쉬어서 더 많이 붙잡히게 하면 좋을 듯"): RM_ELE_REALMODE=cross - six real pawns from the
        // west gate to the east one, how many are caught, what they lose and how long they take. Two sprint straight on and two
        // run straight on (neither ever dodges), two sprint and get out of a red ring CrossReact s after it closes in on them
        // (0.6 s across the reach, back against their way). The two stand-ins are out of the way (their P12 lines fail in this
        // mode). RM_ELE_SEED: another start (their places across the gate, when each sets off, how soon they react).
        sealed class Crosser
        {
            public string kind;
            public GameObject go;
            public ICharacterDriver driver;
            public ILaunchable one;
            public double from, inAt = double.NaN, outAt = double.NaN, reactAt = double.NaN, dashTo = double.NaN;
            public float react;
            public int caught, locks;
            public Vector3 dash;
            public HuntingElephant by, seen;
        }
        static readonly List<Crosser> crossers = new List<Crosser>();
        static float crossTold;

        static void CrossPlace(GameObject prefab, Transform frame)
        {
            int seed = int.TryParse(Environment.GetEnvironmentVariable("RM_ELE_SEED"), out int n) ? n : 1;
            var r = new System.Random(seed);
            foreach (var w in new[] { caughtOne, dodger }) if (w != null) w.transform.localPosition += Vector3.down * 30f;
            var kinds = new List<string> { "sprint", "sprint", "run", "run", "good", "good" };
            for (int i = 0; i < 6; i++)
            {
                int k = r.Next(kinds.Count);
                var c = new Crosser { kind = kinds[k], from = ObstacleClock.Now + .5 + 1.5 * r.NextDouble(), react = .22f + .1f * (float)r.NextDouble() };
                kinds.RemoveAt(k);
                c.go = Object.Instantiate(prefab, frame.TransformPoint(new Vector3(T.BoardX0 - .6f, 0f, T.CZ + (i - 2.5f) * .95f)), frame.rotation * Quaternion.Euler(0f, 90f, 0f));
                c.go.name = "R1121 real pawn " + (i + 1) + " crossing the board (" + c.kind + ")";
                c.driver = c.go.GetComponentInChildren<ICharacterDriver>();
                c.one = c.driver as ILaunchable ?? c.go.GetComponentInChildren<ILaunchable>();
                if (c.driver is ITeamAssignable member) member.AssignTeam(i % 2);
                c.driver?.SetCommand(default);
                crossers.Add(c);
            }
            Log("      six real pawns cross the board gate to gate (seed " + seed + "): two sprint, two run, two sprint and dodge");
        }

        static void CrossStep()
        {
            if (crossers.Count == 0) return;
            double now = ObstacleClock.Now;
            var hunters = placed.GetComponentsInChildren<HuntingElephant>();
            for (int i = 0; i < crossers.Count; i++)
            {
                var c = crossers[i];
                if (c.driver == null || c.one == null) continue;
                Vector3 feet = zoo.InverseTransformPoint(c.one.LaunchFrom);
                if (double.IsNaN(c.inAt) && feet.x >= T.BoardX0) c.inAt = now;
                if (double.IsNaN(c.outAt) && feet.x >= T.BoardX1)
                {
                    c.outAt = now;
                    Log("      crossing pawn " + (i + 1) + " (" + c.kind + ") out in " + F((float)(now - c.inAt)) + " s, caught " + c.caught + " times, in a red ring " + c.locks + " times");
                }
                HuntingElephant holder = null, red = null;
                foreach (var he in hunters)
                {
                    if (he.Doing == HuntingElephant.Does.Hold && ReferenceEquals(he.Caught, c.one)) holder = he;
                    if (he.Doing == HuntingElephant.Does.Lock && new Vector2(feet.x - he.RingAt.x, feet.z - he.RingAt.z).magnitude <= T.GrabR) red = he;
                }
                if (holder != null && c.by == null)
                {
                    c.caught++;
                    Log("      crossing pawn " + (i + 1) + " (" + c.kind + ") caught by elephant " + (holder.Index + 1) + " at " + feet.ToString("0.0") + ", " + F((float)(now - c.inAt)) + " s in");
                }
                c.by = holder;
                if (red != null && red != c.seen)
                {
                    c.locks++;
                    if (c.kind == "good") c.reactAt = now + c.react;
                }
                c.seen = red;
                if (now >= c.reactAt)
                {
                    c.reactAt = double.NaN;
                    if (red != null)
                    {
                        Vector3 away = feet - red.At;
                        away.y = 0f;
                        away.Normalize();
                        Vector3 across = new Vector3(away.z, 0f, -away.x);
                        if (across.x > 0f) across = -across;
                        c.dash = (across * .8f + away * .6f).normalized;
                        c.dashTo = now + .6;
                    }
                }
                Vector3 want = Vector3.zero;
                if (now >= c.from && double.IsNaN(c.outAt)) want = now < c.dashTo ? c.dash : new Vector3(T.BoardX1 + 1f - feet.x, 0f, T.CZ - feet.z).normalized;
                // round an elephant's body in the way
                foreach (var he in hunters)
                {
                    Vector3 off = feet - he.At;
                    off.y = 0f;
                    if (want != Vector3.zero && off.magnitude < 4.5f) want += off.normalized * ((4.5f - off.magnitude) / 4.5f * 1.2f);
                }
                c.driver.SetCommand(new CharacterCommand { Move = want == Vector3.zero ? want : zoo.TransformDirection(want.normalized), Sprint = c.kind != "run" });
            }
            if (Time.time - crossTold < 3f) return;
            crossTold = Time.time;
            var where = new List<string>();
            int caughtN = 0;
            foreach (var c in crossers)
            {
                if (c.caught > 0) caughtN++;
                where.Add(c.kind + (double.IsNaN(c.outAt) ? " at x " + F(zoo.InverseTransformPoint(c.one.LaunchFrom).x) : " out") + " (caught " + c.caught + ", rings " + c.locks + ")");
            }
            Log("      crossing so far: " + caughtN + " of " + crossers.Count + " caught - " + string.Join("; ", where));
        }

        static void RealPawnGone()
        {
            foreach (var c in crossers) if (c.go != null) Object.Destroy(c.go);
            crossers.Clear();
            crossTold = 0f;
            if (realPawn != null) Object.Destroy(realPawn);
            realPawn = null;
            realDriver = null;
            realBackAt = realPlacedAt = double.NaN;
            realHeld = false;
            realShots.Clear();
            realOne = null;
            realMoveFrom = realMoveTo = realTipWasAt = double.NaN;
            realDoingWas = HuntingElephant.Does.Idle;
            realTrunkTip = null;
            realTipMost = 0f;
            realCloses = 0;
        }

        // The real pawn by the south-east elephant: standing 1 s after it is placed; at the catch's moments (the coil, held
        // up, the unwind, spun down) where its hips are against the coil (off its middle across the coil's axis, along it),
        // how far it leans, how high, and a picture from the coil's side; 0.6 s and 1.6 s after the hold ends (let go) the
        // same from its side.
        static void RealPawnSample(HuntingElephant he, ElephantMotion em, float h)
        {
            if (realDriver == null || realDriver.FollowTarget == null || he.Index != 3) return;
            Transform hipsT = realDriver.FollowTarget;
            Vector3 hips = zoo.InverseTransformPoint(hipsT.position);
            float lean = Vector3.Angle(hipsT.up, zoo.up);
            string state = "hips " + F(hips.y) + " m up, leaning " + F(lean) + " deg, facing " + F(Mathf.Atan2(hipsT.forward.x, hipsT.forward.z) * Mathf.Rad2Deg) + " deg";
            Vector3 q = zoo.InverseTransformPoint(he.transform.position), fwd = T.Ahead(he.Yaw), side = Vector3.Cross(Vector3.up, fwd);
            RealPawnClose(he, em);
            if (Time.timeAsDouble - realPlacedAt > 1.0 && realShots.Add("standing"))
            {
                var cam0 = new GameObject("Real pawn camera").AddComponent<Camera>();
                try { PlayShot(cam0, "rm_play_ele_4_real_standing", hips + V(0f, .6f, 0f) + Vector3.Cross(Vector3.up, T.Ahead(he.Yaw)) * 4f, hips + V(0f, .3f, 0f), 45f); }
                finally { Object.Destroy(cam0.gameObject); }
                Log("      the real pawn standing (1 s after it is placed): " + state);
            }
            if (he.Doing == HuntingElephant.Does.Lock && realShots.Add("lock" + he.Locks))
            {
                Vector3 to = he.RingAt - he.At;
                to.y = 0f;
                Log("      the south-east elephant locks on the real pawn " + F(to.magnitude) + " m from its middle, " + F(Mathf.DeltaAngle(he.Yaw, T.YawOf(to))) + " deg off its face");
            }
            if (h >= 0f && !em.Missed && (he.Doing == HuntingElephant.Does.Lock || he.Doing == HuntingElephant.Does.Hold))
            {
                if (he.Doing == HuntingElephant.Does.Hold) realHeld = true;
                foreach (var (at, name) in EleMoments)
                {
                    if (h < at || h > at + .25f || !realShots.Add(name)) continue;
                    Vector3 mid = zoo.InverseTransformPoint(he.transform.parent.TransformPoint(he.CoilCentre(he.Clock)));
                    Vector3 ax = zoo.InverseTransformDirection(em.CoilAxis).normalized, r = hips - mid;
                    float along = Vector3.Dot(r, ax);
                    var cam = new GameObject("Real pawn camera").AddComponent<Camera>();
                    try { PlayShot(cam, "rm_play_ele_4_real_" + name, mid + fwd * 4.5f + side * 4f + Vector3.up * 1.4f, Vector3.Lerp(mid, q + Vector3.up * 2.5f, .3f), 45f); }
                    finally { Object.Destroy(cam.gameObject); }
                    Log("      the real pawn at the catch's " + name + " (" + F(h) + " s): its hips " + F((r - along * ax).magnitude) + " m off the coil's middle across its axis, "
                        + F(along) + " m along it (the axis " + ax.ToString("0.00") + "); " + state + "; the trunk short of the coil by up to " + F(em.Miss) + " m");
                }
            }
            else if (realHeld && double.IsNaN(realBackAt)) realBackAt = Time.timeAsDouble;
            if (double.IsNaN(realBackAt)) return;
            foreach (float after in new[] { .6f, 1.6f })
            {
                string name = "real_set_down_" + (after < 1f ? "a" : "b");
                if (Time.timeAsDouble - realBackAt < after || !realShots.Add(name)) continue;
                var cam = new GameObject("Real pawn camera").AddComponent<Camera>();
                try { PlayShot(cam, "rm_play_ele_4_" + name, hips + side * 4.5f - fwd * 1.5f + Vector3.up * 1.2f, hips, 45f); }
                finally { Object.Destroy(cam.gameObject); }
                Log("      the real pawn " + F(after) + " s after the hold ended (" + he.Doing + "): " + state);
            }
        }
        // The real pawn's run (RM_ELE_REALMODE) and the coil's close on it (see realMode).
        static void RealPawnClose(HuntingElephant he, ElephantMotion em)
        {
            double clock = he.Clock;
            var doing = he.Doing;
            // off sideways (across the elephant's reach, toward the board's middle line): the edge from the lock, the run from
            // just before it
            if (realMode != "centre" && double.IsNaN(realMoveFrom) && realOne != null)
            {
                Vector3 to = he.RingAt - he.At;
                to.y = 0f;
                bool go = doing == HuntingElephant.Does.Lock || realMode == "run" && doing == HuntingElephant.Does.Track && to.magnitude < T.ReachMax + .3f;
                if (go && to.sqrMagnitude > 1e-4f)
                {
                    Vector3 across = Vector3.Cross(Vector3.up, to.normalized), feet = zoo.InverseTransformPoint(realOne.LaunchFrom);
                    if (across.z * (T.CZ - feet.z) < 0f) across = -across;
                    realMoveWay = across;
                    realMoveFrom = clock;
                    realMoveTo = clock + (realMode == "edge" ? .5 : 2.5);
                    Log("      the real pawn (" + realMode + ") off sideways at " + doing + ", " + F(to.magnitude) + " m from the elephant's middle");
                }
            }
            if (!double.IsNaN(realMoveFrom) && realDriver != null)
            {
                bool moving = clock < realMoveTo && doing != HuntingElephant.Does.Hold;
                realDriver.SetCommand(new CharacterCommand { Move = moving ? zoo.TransformDirection(realMoveWay) : Vector3.zero });
            }
            // the trunk's tip through the reach: its fastest between two close frames
            if (realTrunkTip == null && em.Model != null)
                foreach (var t in em.Model.GetComponentsInChildren<Transform>())
                    if (t.name == "trunk_tip") { realTrunkTip = t; break; }
            if (doing == HuntingElephant.Does.Lock && realTrunkTip != null)
            {
                if (realDoingWas != HuntingElephant.Does.Lock) { realTipMost = 0f; realTipWasAt = double.NaN; }
                if (!double.IsNaN(realTipWasAt) && clock - realTipWasAt > 1e-4 && clock - realTipWasAt <= .05)
                    realTipMost = Mathf.Max(realTipMost, (realTrunkTip.position - realTipWas).magnitude / (float)(clock - realTipWasAt));
                realTipWas = realTrunkTip.position;
                realTipWasAt = clock;
            }
            // the close: its neck against the drawn coil's middle, the ring's; pictures from the side and from above
            if (realDoingWas == HuntingElephant.Does.Lock && (doing == HuntingElephant.Does.Hold || doing == HuntingElephant.Does.Empty) && realOne != null)
            {
                realCloses++;
                Vector3 neck = zoo.InverseTransformPoint(CrabGrip.Neck(realOne, out _)), mid = zoo.InverseTransformPoint(em.CoilMiddle);
                Vector3 ax = zoo.InverseTransformDirection(em.CoilAxis).normalized, r = neck - mid;
                float along = Vector3.Dot(r, ax), across = (r - along * ax).magnitude;
                Vector3 ring = zoo.InverseTransformPoint(he.transform.parent.TransformPoint(he.RingAt));
                var hipsBody = realDriver != null && realDriver.FollowTarget != null ? realDriver.FollowTarget.GetComponent<Rigidbody>() : null;
                Vector3 v = hipsBody != null ? hipsBody.linearVelocity : Vector3.zero;
                v.y = 0f;
                Log("      the real pawn (" + realMode + ") as the coil closed (" + realCloses + "): its neck " + F(across) + " m from the drawn coil's middle across its axis, "
                    + F(along) + " m along it; " + F(new Vector2(neck.x - ring.x, neck.z - ring.z).magnitude) + " m from the ring's middle; "
                    + (doing == HuntingElephant.Does.Hold ? "caught" : "not caught (the coil closed on air)") + "; the trunk's tip at most " + F(realTipMost)
                    + " m/s through the reach; the pawn " + F(v.magnitude) + " m/s");
                if (realCloses <= 2)
                {
                    Vector3 toMid = mid - zoo.InverseTransformPoint(he.transform.position);
                    toMid.y = 0f;
                    Vector3 f = toMid.sqrMagnitude > 1e-4f ? toMid.normalized : Vector3.forward, s = Vector3.Cross(Vector3.up, f);
                    string name = "rm_play_ele_4_real_" + realMode + "_close" + (realCloses > 1 ? "2" : "");
                    var cam = new GameObject("Real pawn close camera").AddComponent<Camera>();
                    try
                    {
                        PlayShot(cam, name + "_side", mid + s * 2.6f + f * .4f + Vector3.up * .25f, mid - Vector3.up * .1f, 45f);
                        PlayShot(cam, name + "_top", mid + Vector3.up * 2.8f - f * .35f, mid, 45f);
                    }
                    finally { Object.Destroy(cam.gameObject); }
                }
            }
            realDoingWas = doing;
        }

        // 12-22 (P38b): every catch, the first frame it holds them: the caught one's neck (CrabGrip.Neck, as this PC draws
        // them) from the drawn coil's middle across its axis and along it, and from the device's (its judged gap)
        static readonly Dictionary<int, HuntingElephant.Does> eleCloseWas = new Dictionary<int, HuntingElephant.Does>();
        static int eleCloses;
        static float eleCloseAcross, eleCloseAlong, eleCloseDevice;
        static string eleCloseWhat = "";

        static void EleCloseSample(HuntingElephant he, ElephantMotion em)
        {
            int e = he.Index;
            if (eleCloseWas.TryGetValue(e, out var was) && was == HuntingElephant.Does.Lock && he.Doing == HuntingElephant.Does.Hold && he.Caught != null)
            {
                eleCloses++;
                Vector3 neck = CrabGrip.Neck(he.Caught, out _), r = neck - em.CoilMiddle, ax = em.CoilAxis.normalized;
                float along = Vector3.Dot(r, ax), across = (r - along * ax).magnitude;
                string who = he.Caught is Component c && c != null ? c.name : "?";
                Log("      elephant " + (e + 1) + " closed on " + who + ": its neck " + F(across) + " m from the drawn coil's middle across its axis, " + F(along)
                    + " m along it; the device's gap " + F(he.CloseGap) + " m across, " + F(he.CloseGapUp) + " m up; the coil's middle at most " + F(he.ReachMost) + " m/s in its reaches");
                if (across > eleCloseAcross) { eleCloseAcross = across; eleCloseWhat = "elephant " + (e + 1) + " on " + who; }
                eleCloseAlong = Mathf.Max(eleCloseAlong, Mathf.Abs(along));
                eleCloseDevice = Mathf.Max(eleCloseDevice, he.CloseGap);
            }
            eleCloseWas[e] = he.Doing;
        }

        static float dropClear = float.MaxValue, earGap = float.MaxValue, idleTrunk;

        // An elephant from its side, a little ahead and above (the walk's camera), with what it does and plays.
        static void EleShot(HuntingElephant he, ElephantMotion em, string name, Vector3 q, Vector3 fwd, Vector3 side)
        {
            var cam = new GameObject("Elephant change camera").AddComponent<Camera>();
            try { PlayShot(cam, "rm_play_ele_" + (he.Index + 1) + "_" + name, q + side * 10f + fwd * 3f + Vector3.up * 3.5f, q + fwd * 1.5f + Vector3.up * 1.8f, 45f); }
            finally { Object.Destroy(cam.gameObject); }
            Log("      elephant " + (he.Index + 1) + " " + name + ": " + he.Doing + (he.Doing == HuntingElephant.Does.Idle ? " (" + he.Resting + ")" : "") + ", " + F(he.Speed) + " m/s, turning " + F(he.TurnRate)
                + " deg/s, head up " + F(em.AlertWeight) + ", grazing " + F(em.GrazeWeight) + ", " + F((q - T.ElephantSpot(he.Index)).magnitude) + " m from its home; " + em.Now);
        }

        static void ElephantGiraffeSample()
        {
            CrossStep();
            var ems = placed.GetComponentsInChildren<ElephantMotion>();
            var ears = new List<(int e, Vector3 at)>();
            // a new set-down: how far from every elephant's middle (as they stand now)
            if (caughtOne != null && caughtOne.Drops.Count > dropsSeen)
            {
                dropsSeen = caughtOne.Drops.Count;
                Vector3 down = caughtOne.Drops[dropsSeen - 1].feetAt;
                foreach (var he in placed.GetComponentsInChildren<HuntingElephant>())
                {
                    Vector3 m = zoo.InverseTransformPoint(he.transform.position);
                    dropClear = Mathf.Min(dropClear, new Vector2(down.x - m.x, down.z - m.z).magnitude);
                }
                Log("      the caught stand-in set down at " + down.ToString("0.0") + ", " + F(dropClear) + " m from the nearest elephant's middle");
            }
            foreach (var em in ems)
            {
                if (em.Device == null || em.Model == null) continue;
                var he = em.Device;
                int e = he.Index;
                float h = em.ActionAge, idleLength = 0f;
                RealPawnSample(he, em, h);
                EleCloseSample(he, em);
                Vector3 idlePrev = Vector3.zero;
                bool idleFirst = true;
                foreach (var t in em.Model.GetComponentsInChildren<Transform>())
                {
                    if (t.name.StartsWith("ear_", StringComparison.Ordinal)) ears.Add((e, t.position));
                    if (h < 0f && t.name.StartsWith("trunk_", StringComparison.Ordinal))
                    {
                        if (!idleFirst) idleLength += (t.position - idlePrev).magnitude;
                        idlePrev = t.position;
                        idleFirst = false;
                    }
                }
                // the trunk before any reach at its own length (2.358 m, the zoo at scale 1): no stretch left on
                idleTrunk = Mathf.Max(idleTrunk, idleLength);
                Vector3 q = zoo.InverseTransformPoint(he.transform.position), fwd = T.Ahead(he.Yaw), side = Vector3.Cross(Vector3.up, fwd);
                // the north-west one (nobody comes near it) grazes from the start: the rest plans moved on to its next
                // graze beat (a 15 s check sees two or three beats of the four's shuffled order; the check's only). A run
                // may ask for another start (RM_ELE_FIRST graze | stroll | look | stand, RM_ELE_SKIP n of those beats
                // passed over first): every elephant's rest then differs as the walkers come
                if (e == 0 && !eleRestSet)
                {
                    eleRestSet = true;
                    string first = System.Environment.GetEnvironmentVariable("RM_ELE_FIRST");
                    var want = first == "stroll" ? T.ElephantRest.Stroll : first == "look" ? T.ElephantRest.Look : first == "stand" ? T.ElephantRest.Stand : T.ElephantRest.Graze;
                    int skip = int.TryParse(System.Environment.GetEnvironmentVariable("RM_ELE_SKIP"), out int sk) ? Mathf.Max(0, sk) : 0;
                    // (12-22: with under 4.5 s of its beat left as the check begins, the next one - it saw 0.65 s of grazing of
                    // the 4 it asks for on the online clock)
                    long b0 = (long)Math.Floor((he.Clock + 4.5) / T.IdleBeat);
                    for (int n = 0; n < 256; n++)
                        if (T.RestPlan(0, b0 + n, out _, out _) == want && skip-- == 0) { HuntingElephant.CheckRestBeats = n; break; }
                    Log("      the rest plans moved on " + HuntingElephant.CheckRestBeats + " beats (the north-west elephant " + want + " first)");
                }
                // at rest: seconds grazed, metres strolled; once each a graze, a stroll and a look round pictured
                if (he.Doing == HuntingElephant.Does.Idle)
                {
                    if (em.GrazeWeight > .9f) eleGrazeT += Time.deltaTime;
                    if (he.Resting == T.ElephantRest.Graze) eleGrazeBeat += Time.deltaTime;
                    if (he.Resting == T.ElephantRest.Stroll) eleStrollBeat += Time.deltaTime;
                    if (eleIdleAt.TryGetValue(e, out var was)) eleStrollM += new Vector2(q.x - was.x, q.z - was.z).magnitude;
                    eleIdleAt[e] = q;
                    string rest = em.GrazeWeight > .95f ? "rest_graze"
                        : he.Resting == T.ElephantRest.Stroll && he.Speed > .3f ? "rest_stroll"
                        : he.Resting == T.ElephantRest.Look && Mathf.Abs(he.TurnRate) > 12f ? "rest_look" : null;
                    if (rest != null && eleShots.Add(rest)) EleShot(he, em, rest, q, fwd, side);
                }
                else eleIdleAt.Remove(e);
                if (e != 1 && e != 2) continue;
                // each change of what it does, the frame after; and the frame before where it can be seen coming (someone just
                // outside its sight, just outside its reach, the coil's close, the let-go, home in sight)
                var whom = e == 1 ? caughtOne : dodger;
                float h0 = em.ActionAge;
                string before = null;
                if ((he.Doing == HuntingElephant.Does.Idle || he.Doing == HuntingElephant.Does.Back) && whom != null)
                {
                    Vector3 w = zoo.InverseTransformPoint(whom.transform.position);
                    float d = new Vector2(w.x - q.x, w.z - q.z).magnitude;
                    if (d > T.SightR && d < T.SightR + .7f) before = "before_track";
                }
                if (he.Doing == HuntingElephant.Does.Track && new Vector2(he.RingAt.x - he.At.x, he.RingAt.z - he.At.z).magnitude < T.ReachMax + .4f) before = "before_lock";
                if (he.Doing == HuntingElephant.Does.Lock && h0 > T.LockT - .08f) before = "before_close";
                if ((he.Doing == HuntingElephant.Does.Hold && h0 > T.LockT + T.HoldT - .1f) || (he.Doing == HuntingElephant.Does.Empty && h0 > T.LockT + T.EmptyT - .1f)) before = "before_back";
                if (he.Doing == HuntingElephant.Does.Back && new Vector2(he.At.x - T.ElephantSpot(e).x, he.At.z - T.ElephantSpot(e).z).magnitude < T.BackNear + .25f) before = "before_idle";
                if (he.Doing == HuntingElephant.Does.Track && em.AlertWeight > .97f) before = before ?? "track_alert";
                if (before != null && eleShots.Add(e + before)) EleShot(he, em, before, q, fwd, side);
                if (eleWas.TryGetValue(e, out var wasDoing) && wasDoing != he.Doing && eleShots.Add(e + "to" + he.Doing + wasDoing))
                    EleShot(he, em, "to_" + he.Doing + "_from_" + wasDoing, q, fwd, side);
                eleWas[e] = he.Doing;
                // walking after someone (the south-west one) and turning where it stands (the north-east one)
                string pose = null;
                if (e == 1 && he.Doing == HuntingElephant.Does.Track && he.Speed > .9f) pose = "follow_walk";
                if (e == 2 && he.Doing == HuntingElephant.Does.Track && Mathf.Abs(he.TurnRate) > 20f && he.Speed < .3f) pose = "turn";
                if (pose != null && eleShots.Add(e + pose))
                {
                    var cam = new GameObject("Elephant walk camera").AddComponent<Camera>();
                    try { PlayShot(cam, "rm_play_ele_" + (e + 1) + "_" + pose, q + side * 10f + fwd * 3f + Vector3.up * 3.5f, q + fwd * 1.5f + Vector3.up * 1.8f, 45f); }
                    finally { Object.Destroy(cam.gameObject); }
                    Log("      elephant " + (e + 1) + " " + pose + ": " + F(he.Speed) + " m/s, turning " + F(he.TurnRate) + " deg/s, " + F((q - T.ElephantSpot(e)).magnitude) + " m from its home; " + em.Now);
                }
                if (h < 0f) continue;
                string kind = em.Missed ? "miss" : "catch";
                foreach (var (at, name) in em.Missed ? EleMissMoments : EleMoments)
                {
                    if (h < at || h > at + .25f || !eleShots.Add(e + kind + name)) continue;
                    Vector3 ring = zoo.InverseTransformPoint(he.transform.parent.TransformPoint(he.RingAt)), mid = Vector3.Lerp(q, ring, .55f);
                    var cam = new GameObject("Elephant catch camera").AddComponent<Camera>();
                    // from in front and to the side, a little above, on the coil (the held one); the empty loop from its side,
                    // slanted a little forward (the loop stands upright across its side, its face and head in the picture)
                    Vector3 coil = zoo.InverseTransformPoint(he.transform.parent.TransformPoint(he.CoilCentre(he.Clock)));
                    Vector3 eye = coil + fwd * 5.5f + side * 4.5f + Vector3.up * 1.8f;
                    Vector3 aim = Vector3.Lerp(coil, q + Vector3.up * 2.5f, .3f);
                    if (em.Missed && em.TrunkRoot != null)
                    {
                        coil = zoo.InverseTransformPoint(em.TrunkRoot.position) + fwd * .8f - Vector3.up * .45f;
                        eye = coil + side * 6f + fwd * 1f + Vector3.up * .5f;
                        aim = coil - fwd * .9f + Vector3.up * .3f;
                    }
                    try { PlayShot(cam, "rm_play_ele_" + (e + 1) + "_" + kind + "_" + name, eye, aim, 45f); }
                    finally { Object.Destroy(cam.gameObject); }
                    if (em.Missed)
                    {
                        // the empty loop from straight across its plane, farther off (the whole head), and where its bones lie
                        // round its middle (distance from the middle, the angle round it)
                        Vector3 loopMid = zoo.InverseTransformPoint(em.CoilMiddle), ax = zoo.InverseTransformDirection(em.CoilAxis).normalized;
                        var cam2 = new GameObject("Elephant loop camera").AddComponent<Camera>();
                        try { PlayShot(cam2, "rm_play_ele_" + (e + 1) + "_" + kind + "_" + name + "_across", loopMid + ax * 7f * Mathf.Sign(Vector3.Dot(ax, side)) + Vector3.up * .3f, loopMid, 35f); }
                        finally { Object.Destroy(cam2.gameObject); }
                        var round = new List<string>();
                        Vector3 r0 = Vector3.zero;
                        foreach (var t in em.Model.GetComponentsInChildren<Transform>())
                        {
                            if (!t.name.StartsWith("trunk_", StringComparison.Ordinal)) continue;
                            Vector3 r = zoo.InverseTransformPoint(t.position) - loopMid;
                            r -= Vector3.Dot(r, ax) * ax;
                            if (r0 == Vector3.zero) r0 = r;
                            round.Add(t.name.Replace("trunk_", "") + " " + F(r.magnitude) + " m " + F(Vector3.SignedAngle(r0, r, ax)) + " deg");
                        }
                        Log("      elephant " + (e + 1) + " the empty loop round its middle: " + string.Join(", ", round));
                    }
                    string held = "";
                    var who = e == 1 ? caughtOne : dodger;
                    if (!em.Missed && who != null && who.Carries.Count > 0)
                    {
                        var c = who.Carries[who.Carries.Count - 1];
                        held = "; the caught one's hips " + F(c.hips.y) + " m up, facing " + F(Mathf.Atan2(c.facing.x, c.facing.z) * Mathf.Rad2Deg) + " deg" + (who.held ? "" : " (let go)");
                    }
                    Log("      elephant " + (e + 1) + " " + F(h) + " s into its reach (" + kind + ", " + name + "): the ring " + F((ring - q).magnitude)
                        + " m out, wound up to " + F(em.Missed ? em.EmptyCoil : em.Coil) + " deg, stretched x" + F(em.Stretched) + held + "; " + em.Now);
                }
            }
            for (int i = 0; i < ears.Count; i++)
                for (int j = i + 1; j < ears.Count; j++)
                    if (ears[i].e != ears[j].e) earGap = Mathf.Min(earGap, (ears[i].at - ears[j].at).magnitude);
            foreach (var gm in placed.GetComponentsInChildren<GiraffeMotion>())
            {
                if (gm.Index != 0 || gm.Head == null || !gm.Live) continue;
                foreach (var (at, name, far) in GirMoments)
                {
                    if (gm.Phase < at || gm.Phase > at + .2f || !eleShots.Add("giraffe" + name)) continue;
                    // the face from in front and to its left (the sprig's side), along its muzzle (head to jaw)
                    Vector3 hp = zoo.InverseTransformPoint(gm.Jaw != null ? gm.Jaw.position : gm.Head.position);
                    Vector3 fwd = hp - zoo.InverseTransformPoint(gm.Head.position);
                    fwd.y = 0f;
                    fwd = fwd.sqrMagnitude > 1e-4f ? fwd.normalized : Vector3.forward;
                    Vector3 left = Vector3.Cross(fwd, Vector3.up);
                    Vector3 eye = far ? hp + left * 26f + fwd * 18f + Vector3.up * 3f : hp + left * 5f + fwd * 2.5f + Vector3.up * 1f;
                    var cam = new GameObject("Giraffe camera").AddComponent<Camera>();
                    try { PlayShot(cam, "rm_play_gir_" + name, eye, hp + fwd * .4f, far ? 30f : 45f); }
                    finally { Object.Destroy(cam.gameObject); }
                    Log("      giraffe 0 at " + F(gm.Phase) + " s of its cycle (" + name + "): the sprig " + (gm.Sprig != null && gm.Sprig.gameObject.activeSelf ? "shown" : "hidden"));
                }
            }
        }

        static void ElephantVerdict()
        {
            // the elephants' and the giraffes' clips (12-22, .Elephants.cs / .Giraffes.cs), sampled on the device clocks: the
            // elephants' feet by the metres walked and the degrees turned, their trunks fitted round the one caught or the
            // air from the reach to the let-go; LOD1 skinned by hand on the posed bones
            int eleMotions = 0, eleLive = 0, eleClips = 0, eleActions = 0, eleFits = 0, eleWall = 0;
            float eleSwing = float.MaxValue, eleCoil = 0f, eleEmpty = 0f, eleMiss = 0f, eleStretch = 1f, eleLod = 0f, eleWalk = 0f, eleTurn = 0f, eleSlide = 0f, eleSlideSum = 0f, eleSlideTime = 0f, eleTurnSum = 0f, eleTurnTime = 0f, eleWalkSum = 0f, eleWalkTime = 0f, eleJump = 0f,
                  eleCurveSum = 0f, eleCurveTime = 0f, eleMixSum = 0f, eleMixTime = 0f, eleCurve = 0f,
                  eleSpin = 0f, eleRootV = 0f, eleRootW = 0f, eleRootA = 0f, eleGraze = 0f, eleAlert = 0f, eleEmptyFull = 0f, eleKick = 0f, eleBow = 0f;
            string eleJumpWhat = "", eleSpinWhat = "", eleRootWhat = "", eleKickWhat = "", eleMissWhere = "";
            var eleNow = new List<string>();
            if (zoo != null)
                foreach (var em in zoo.GetComponentsInChildren<ElephantMotion>(true))
                {
                    eleMotions++;
                    if (em.Live) eleLive++;
                    if (em.Wall) eleWall++;
                    eleSwing = Mathf.Min(eleSwing, em.Swing);
                    eleClips = em.Clips;
                    eleActions += em.Actions;
                    eleFits += em.Fits;
                    eleCoil = Mathf.Max(eleCoil, em.Coil);
                    eleEmpty = Mathf.Max(eleEmpty, em.EmptyCoil);
                    eleEmptyFull = Mathf.Max(eleEmptyFull, em.EmptyFullMost);
                    if (em.Miss > eleMiss) eleMissWhere = em.MissWhere;
                    eleBow = Mathf.Max(eleBow, em.Bowed);
                    eleMiss = Mathf.Max(eleMiss, em.Miss);
                    eleStretch = Mathf.Max(eleStretch, em.Stretched);
                    eleWalk = Mathf.Max(eleWalk, em.WalkShareMost);
                    eleTurn = Mathf.Max(eleTurn, em.TurnShareMost);
                    eleSlide = Mathf.Max(eleSlide, em.FootSlide);
                    eleSlideSum += em.FootSlideMean * em.SlideTime;
                    eleSlideTime += em.SlideTime;
                    eleTurnSum += em.TurnSlideMean * em.TurnSlideTime;
                    eleTurnTime += em.TurnSlideTime;
                    eleWalkSum += em.WalkSlideMean * em.WalkSlideTime;
                    eleWalkTime += em.WalkSlideTime;
                    eleCurveSum += em.CurveSlideMean * em.CurveSlideTime;
                    eleCurveTime += em.CurveSlideTime;
                    eleMixSum += em.MixSlideMean * em.MixSlideTime;
                    eleMixTime += em.MixSlideTime;
                    eleCurve = Mathf.Max(eleCurve, em.CurveShareMost);
                    if (em.BoneJump > eleJump) { eleJump = em.BoneJump; eleJumpWhat = (em.Wall ? "the wall one: " : "") + em.BoneJumpWhat; }
                    if (em.BoneSpin > eleSpin) { eleSpin = em.BoneSpin; eleSpinWhat = (em.Wall ? "the wall one: " : "") + em.BoneSpinWhat; }
                    if (em.BoneKick > eleKick) { eleKick = em.BoneKick; eleKickWhat = (em.Wall ? "the wall one: " : "") + em.BoneKickWhat; }
                    if (em.RootSpeed > eleRootV || em.RootTurn > eleRootW || em.RootAccel > eleRootA) eleRootWhat = em.RootWhat;
                    eleRootV = Mathf.Max(eleRootV, em.RootSpeed);
                    eleRootW = Mathf.Max(eleRootW, em.RootTurn);
                    eleRootA = Mathf.Max(eleRootA, em.RootAccel);
                    eleGraze = Mathf.Max(eleGraze, em.GrazeMost);
                    eleAlert = Mathf.Max(eleAlert, em.AlertMost);
                    if (!em.Wall) Log("      elephant feet: the fastest slide " + em.SlideWorst + "; mean walk " + F(em.WalkSlideMean) + " (" + F(em.WalkSlideTime) + " s), curve " + F(em.CurveSlideMean) + " (" + F(em.CurveSlideTime)
                                      + " s), spot " + F(em.TurnSlideMean) + " (" + F(em.TurnSlideTime) + " s), blends " + F(em.MixSlideMean) + " (" + F(em.MixSlideTime) + " s)"
                                      + (em.MixWorst.Length > 0 ? "; the fastest in the blends " + em.MixWorst : ""));
                    float lodOff = LodGap(em);
                    eleLod = float.IsNaN(lodOff) ? float.PositiveInfinity : Mathf.Max(eleLod, lodOff);
                    if (em.Actions > 0 || em.Wall) eleNow.Add((em.Wall ? "wall " : "") + em.Now + " (" + em.Actions + " reaches, most turned " + em.SwingBone + " " + F(em.Swing) + " deg)");
                }
            float eleSlideMean = eleSlideTime > 0f ? eleSlideSum / eleSlideTime : 0f;
            float eleWalkSlide = eleWalkTime > 0f ? eleWalkSum / eleWalkTime : 0f, eleSpotSlide = eleTurnTime > 0f ? eleTurnSum / eleTurnTime : 0f;
            float eleCurveSlide = eleCurveTime > 0f ? eleCurveSum / eleCurveTime : 0f, eleMixSlide = eleMixTime > 0f ? eleMixSum / eleMixTime : 0f;
            Log("      elephant bones: the fastest " + eleJumpWhat + "; the fastest turning " + eleSpinWhat + "; the body at its most " + eleRootWhat);
            Log("      elephant bones: the sharpest change of speed " + F(eleKick) + " m/s2: " + eleKickWhat);
            Log("      elephant trunk: short of the coil by up to " + F(eleMiss) + " m" + eleMissWhere + "; its neck after a far reach by up to " + F(eleBow) + " deg");
            Check("P38 every elephant stands, grazes, walks, turns and catches from its clips (8: idle, graze, walk, turn, walking turn left / right, grab, miss) on its own clock (the wall one stands): at rest it grazes and strolls, after someone its head comes up; frame by frame on its clock no bone faster than "
                  + F(EleBoneMost) + " m/s, changing speed by more than " + F(EleKickMost) + " m/s2 between two frames or turning faster than " + F(EleSpinMost) + " deg/s, its body under " + F(EleRootMost) + " m/s, " + F(EleRootTurnMost) + " deg/s and " + F(EleRootAccelMost) + " m/s2 of speed change; its feet by the metres walked and the degrees turned, a planted foot's sole hardly sliding (under 0.3 m/s on average) walking straight, walking round its curve, turning on the spot and in the blends between them, and in all; its trunk wound round the one caught (90 to 260 deg) or round the air when it catches no one",
                  eleMotions == T.Elephants + 1 && eleLive == eleMotions && eleWall == 1 && eleClips == 8 && eleSwing > 3f && eleActions > 0 && eleFits > 0
                      && eleGrazeBeat > 4f && eleGraze > .9f && eleGrazeT > 1f && (eleStrollBeat < 4f || eleStrollM > .5f) && eleAlert > .9f && eleEmptyFull > .4f
                      && eleJump < EleBoneMost && eleKick < EleKickMost && eleSpin < EleSpinMost && eleRootV < EleRootMost && eleRootW < EleRootTurnMost && eleRootA < EleRootAccelMost
                      && eleCoil > 200f && eleEmpty > 250f && eleLod < .15f && eleMiss < .05f && eleStretch < 1.21f && eleWalk > .5f && eleTurn > .2f && eleCurve > .5f && (eleWalkTime < .1f || eleWalkSlide < .3f) && eleSpotSlide < .3f && eleTurnTime > .5f
                      && (eleCurveTime < .1f || eleCurveSlide < .3f) && eleMixSlide < .3f && eleSlideMean < .3f && eleSlideTime > 2f
                      && earGap > 2.5f && idleTrunk < 2.38f,
                  eleMotions + " elephants, " + eleLive + " posed, " + eleClips + " clips, " + eleActions + " reaches, the trunk fitted " + eleFits + " frames, wound up to " + F(eleCoil)
                      + " deg round someone and " + F(eleEmpty) + " round the air (more than once round for " + F(eleEmptyFull) + " s), stretched up to x" + eleStretch.ToString("0.00", CultureInfo.InvariantCulture) + ", short of the coil by up to " + F(eleMiss)
                      + " m; the walk weighed up to " + F(eleWalk) + ", the turn " + F(eleTurn) + ", the walking turn " + F(eleCurve) + "; a planted sole slid " + F(eleWalkSlide) + " m/s on average walking straight (over " + F(eleWalkTime)
                      + " s), " + F(eleCurveSlide) + " walking round its curve (over " + F(eleCurveTime) + " s), " + F(eleSpotSlide) + " turning on the spot (over " + F(eleTurnTime) + " s), "
                      + F(eleMixSlide) + " in the blends (over " + F(eleMixTime) + " s), " + F(eleSlideMean) + " in all (over " + F(eleSlideTime) + " s, fastest "
                      + F(eleSlide) + "); grazed " + F(eleGrazeT) + " s of " + F(eleGrazeBeat) + " s of grazing beats at rest (weighed up to " + F(eleGraze) + "), strolled " + F(eleStrollM) + " m in " + F(eleStrollBeat) + " s of strolling beats at rest, the head up after someone up to " + F(eleAlert)
                      + "; the fastest bone " + F(eleJump) + " m/s, its speed changing by up to " + F(eleKick) + " m/s2, turning " + F(eleSpin) + " deg/s; the body up to " + F(eleRootV) + " m/s, " + F(eleRootW) + " deg/s, " + F(eleRootA) + " m/s2; the ears of two elephants at least " + F(earGap) + " m apart; the trunk before a reach at most " + F(idleTrunk) + " m along its bones (its own 2.358); the least bone turn "
                      + F(eleMotions > 0 ? eleSwing : 0f) + " deg, LOD1 off the full mesh at most " + F(eleLod) + " m; " + string.Join("; ", eleNow));
            // 12-22 (the coordinator, after the user on the crab): the coil closes round the caught one's neck, not anywhere in
            // the ring - drawn and judged; its middle followed them no faster than T.ReachV
            float eleReachMost = 0f;
            if (zoo != null) foreach (var he in zoo.GetComponentsInChildren<HuntingElephant>(true)) eleReachMost = Mathf.Max(eleReachMost, he.ReachMost);
            Check("P38b every elephant's catch closes its coil round the caught one's neck (as this PC draws them): the first frame it holds them their neck within "
                  + F(T.GrabNeck) + " m (+0.03) of the drawn coil's middle across its axis and " + F(T.GrabNeckUp) + " m (+0.03) along it, judged within " + F(T.GrabNeck)
                  + "; the coil's middle after them no faster than " + F(T.ReachV) + " m/s",
                  eleCloses > 0 && eleCloseAcross <= T.GrabNeck + .03f && eleCloseAlong <= T.GrabNeckUp + .03f && eleCloseDevice <= T.GrabNeck + 1e-4f && eleReachMost <= T.ReachV + .01f,
                  eleCloses + " catches; their necks at most " + F(eleCloseAcross) + " m across (" + eleCloseWhat + ") and " + F(eleCloseAlong) + " m along the drawn coil's middle, "
                      + F(eleCloseDevice) + " m judged; the coil's middle at most " + F(eleReachMost) + " m/s");
        }
    }
}
