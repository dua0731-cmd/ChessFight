using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using ChessFight.Gameplay;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;
using T = ChessFight.PawnRush.RoyalMenagerieTimes;

namespace ChessFight.PawnRush.Editor
{
    // The orangutans' part of the menagerie's Play check (⑥, R1121, 12-22; the user: "평소에 가만히 있는게 아니라 제자리에서 다리 손
    // 몸 웃기게 움직이면서 ... 타겟 구역까지 가면 오랑우탄이 가까이 가면서 올려주고 다시 되돌아가 갈때도 웃기게 되돌아가게", "손가락
    // 움직임도 다 계산해서 자연스럽게 해"). Three real pawns walk the chess table's steps: into a wrong square and a right one,
    // carried up, down and along. Measured every drawn frame: every bone's speed, turn and jolt (the change of its speed), how
    // far fists, fingers and feet are under the floor, how far planted feet slide, the hand's hollow against the floor it
    // carries, the pawns against that floor, and where they are set down.
    //   RM_ORANG=<s>     that many seconds instead of the check's own, in steady steps (RM_ORANG_FPS a second, 60)
    //   RM_ORANG_ALONE=1 nobody comes: the acts at home
    //   RM_ORANG_FILM=<n> n pictures a second of each orangutan, on sheets (rm_orang<o>_<sheet>.jpg; which is which: orang_film.txt)
    //   RM_ORANG_WHO=<o>, RM_ORANG_FROM=<s>, RM_ORANG_TO=<s>  only that one (0 .. 3), only from .. to on the check's clock
    //   RM_ORANG_VIEW=1  the film from above; 2: close by the hand that carries (its next square while none does)
    //   RM_ORANG_DUMP=1  every drawn frame's bones and pawns into orang_dump.bin (ArtSource .. animals/orangutan/check/orang_dump.py reads it)
    public static partial class RoyalMenageriePlayCheck
    {
        static float OrangSwitch(string name) =>
            float.TryParse(Environment.GetEnvironmentVariable(name), NumberStyles.Float, CultureInfo.InvariantCulture, out float v) ? v : 0f;
        static double WatchFor => Math.Max(Watch, OrangSwitch("RM_ORANG"));

        // ------------------------------------------------------------------ the pawns

        sealed class OrangPawn
        {
            public string Name;
            public GameObject Go;
            public ICharacterDriver Driver;
            public ILaunchable One;
            public readonly List<(int o, bool right)> Goals = new List<(int, bool)>();
            public int Goal;
            public OrangutanHand On;             // carried by it now
            public double SetDownAt = double.NaN, StoodFrom = double.NaN;
            public bool Going = true;
            public float Lean;
        }

        sealed class OrangTrip
        {
            public string Pawn;
            public int Orang, Square;
            public T.OrangWay Way;
            public Vector3 Want, Got;
            public float Near = 99f;       // the closest another pawn came to it, middle to middle, from the hand to 1 s after (12-23)
            public string NearWhat = "-";
            public float Off, Over, Under, Lean, After, Wait;   // worst while carried: from the floor's middle, its feet over it and under it, its lean; its lean 1 s after
        }

        static readonly List<OrangPawn> orangPawns = new List<OrangPawn>();
        static readonly List<OrangTrip> orangTrips = new List<OrangTrip>();
        static OrangTrip[] orangOpen = new OrangTrip[8];
        static OrangutanHands orangHands;
        static float orangCapture = -1f;

        static void OrangClear()
        {
            OrangutanMotion.Posed = null;
            foreach (var p in orangPawns) if (p.Go != null) Object.Destroy(p.Go);
            orangPawns.Clear();
            orangTrips.Clear();
            orangViews.Clear();
            orangSeen.Clear();
            orangFaded.Clear();
            orangGauges.Clear();
            orangHands = null;
            orangPoints = null;
            orangDump?.Dispose();
            orangDump = null;
            if (orangCapture >= 0f) Time.captureDeltaTime = orangCapture;
            orangCapture = -1f;
            foreach (var f in orangFilms) f.Drop();
            orangFilms.Clear();
        }

        static void OrangPlace(Transform frame)
        {
            orangHands = placed.GetComponentInChildren<OrangutanHands>();
            if (OrangSwitch("RM_ORANG") > 0f)
            {
                float fps = OrangSwitch("RM_ORANG_FPS");
                orangCapture = Time.captureDeltaTime;
                Time.captureDeltaTime = 1f / (fps > 0f ? fps : 60f);
                Log("      the orangutans for " + F(OrangSwitch("RM_ORANG")) + " s in frames of 1/" + F(1f / Time.captureDeltaTime) + " s");
            }
            OrangutanMotion.Posed = OrangMeasure;
            if (OrangSwitch("RM_ORANG_DUMP") > 0f) orangDump = new BinaryWriter(File.Create(Path.Combine(RoyalMenagerieValidation.Folder, "orang_dump.bin")));
            if (OrangSwitch("RM_ORANG_FILM") > 0f)
            {
                File.WriteAllText(Path.Combine(RoyalMenagerieValidation.Folder, "orang_film.txt"), "");
                bool one = !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("RM_ORANG_WHO"));
                for (int o = 0; o < T.Orangs; o++) if (!one || o == (int)OrangSwitch("RM_ORANG_WHO")) orangFilms.Add(new OrangFilm { Orang = o });
                OrangLight();
            }
            if (OrangSwitch("RM_ORANG_ALONE") > 0f) return;
            var a = OrangPawnAt(frame, "A", 0, false);
            a.Goals.Add((0, true));
            var b = OrangPawnAt(frame, "B", 1, false);
            b.Goals.Add((0, true));
            var c = OrangPawnAt(frame, "C", 2, true);
            c.Goals.Add((3, true));
            foreach (var p in new[] { a, b }) for (int o = 1; o < T.Orangs; o++) p.Goals.Add((o, true));
        }

        // The film's sun (the check's own pictures make the same one, later).
        static void OrangLight()
        {
            if (RenderSettings.sun != null) return;
            RenderSettings.skybox = AssetDatabase.GetBuiltinExtraResource<Material>("Default-Skybox.mat");
            RenderSettings.ambientMode = AmbientMode.Skybox;
            RenderSettings.ambientIntensity = 1f;
            var sun = new GameObject("Play check sun").AddComponent<Light>();
            sun.type = LightType.Directional; sun.intensity = 1.25f; sun.shadows = LightShadows.Soft;
            sun.transform.rotation = Quaternion.Euler(50f, 20f, 0f);
            RenderSettings.sun = sun;
            DynamicGI.UpdateEnvironment();
        }

        static Vector3 OrangSquare(int o, bool right) => T.PalmHome(o, right ? orangHands.RightOf(o) : 1 - orangHands.RightOf(o));

        static OrangPawn OrangPawnAt(Transform frame, string name, int o, bool right)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(CrocRealPath);
            var p = new OrangPawn { Name = name };
            p.Goals.Add((o, right));
            Vector3 at = OrangSquare(o, right);
            p.Go = Object.Instantiate(prefab, frame.TransformPoint(at), frame.rotation * T.OrangTurn(o) * Quaternion.Euler(0f, 180f, 0f));
            p.Go.name = "R1121 real pawn " + name + " on the chess table";
            p.Driver = p.Go.GetComponentInChildren<ICharacterDriver>();
            p.One = p.Go.GetComponentInChildren<ILaunchable>();
            if (p.Driver is ITeamAssignable member) member.AssignTeam(0);
            p.Driver?.SetCommand(default);
            orangPawns.Add(p);
            return p;
        }

        static float OrangLean(OrangPawn p) => p.Driver?.FollowTarget != null ? Vector3.Angle(p.Driver.FollowTarget.up, Vector3.up) : 0f;

        // Each on its way: to the next square it wants, standing there until a hand has it; then to the next.
        static void OrangDrive()
        {
            double now = ObstacleClock.Now;
            foreach (var p in orangPawns)
            {
                if (p.Go == null || p.Driver == null || p.One == null) continue;
                Vector3 feet = zoo.InverseTransformPoint(p.One.LaunchFrom);
                p.Lean = OrangLean(p);
                if (p.On == null)
                {
                    for (int k = 0; k < orangHands.Count; k++)
                    {
                        var h = orangHands[k];
                        float u = h.Into(now);
                        if (u < .3f || h.Judged) continue;
                        Vector3 q = h.transform.InverseTransformPoint(p.One.LaunchFrom);
                        if (Mathf.Abs(q.x) > 1f || Mathf.Abs(q.z) > 1f || q.y < -.5f || q.y > 1.4f) continue;
                        p.On = h;
                        var trip = new OrangTrip { Pawn = p.Name, Orang = h.Orang, Square = h.Hand, Way = h.Way, Want = T.SetDownAt(h.Orang, h.Way, h.Hand),
                                                   Wait = double.IsNaN(p.StoodFrom) ? -1f : (float)(h.StartedAt - p.StoodFrom), After = -1f };
                        orangTrips.Add(trip);
                        orangOpen[k] = trip;
                        break;
                    }
                }
                if (p.On != null)
                {
                    var trip = orangTrips.FindLast(x => x.Pawn == p.Name);
                    float u = p.On.Into(now);
                    foreach (var other in orangPawns)
                    {
                        if (other == p || other.One == null) continue;
                        float gap = (zoo.InverseTransformPoint(other.One.LaunchFrom) - feet).magnitude;
                        if (gap < trip.Near) { trip.Near = gap; trip.NearWhat = other.Name + " at " + F(u) + " s"; }
                    }
                    if (u >= 0f && !p.On.Judged)
                    {
                        if (u < T.HandOut(p.On.Way))
                        {
                            Vector3 q = p.On.transform.InverseTransformPoint(p.One.LaunchFrom);
                            trip.Off = Mathf.Max(trip.Off, Mathf.Max(Mathf.Abs(q.x), Mathf.Abs(q.z)));
                            trip.Over = Mathf.Max(trip.Over, q.y);
                            trip.Under = Mathf.Max(trip.Under, -q.y);
                            trip.Lean = Mathf.Max(trip.Lean, p.Lean);
                        }
                        p.Driver.SetCommand(default);
                        continue;
                    }
                    if (double.IsNaN(p.SetDownAt)) p.SetDownAt = now;
                    if (now - p.SetDownAt < 1.0) { p.Driver.SetCommand(default); continue; }
                    trip.Got = feet;
                    trip.After = p.Lean;
                    // where it wanted to go it has been, or somewhere else: from here on to the next (a step it is already past: skipped)
                    p.On = null;
                    p.SetDownAt = p.StoodFrom = double.NaN;
                    if (p.Goal < p.Goals.Count) p.Goal++;
                }
                if (p.Goal >= p.Goals.Count || OrangTaken(p, feet)) { p.Driver.SetCommand(default); continue; }
                Vector3 to = OrangSquare(p.Goals[p.Goal].o, p.Goals[p.Goal].right) - feet;
                to.y = 0f;
                float far = to.magnitude;
                p.Going = far > (p.Going ? .12f : .45f);
                if (!p.Going && double.IsNaN(p.StoodFrom)) p.StoodFrom = now;
                p.Driver.SetCommand(p.Going ? new CharacterCommand { Move = zoo.TransformDirection(to / Mathf.Max(far, .01f)) * Mathf.Clamp(far / .8f, .35f, 1f) } : default);
            }
        }

        // Another pawn is nearer the square it wants, or the hand has it from there: it waits its turn. (12-23: when the first had stood long,
        // the second walked into it in the hand, 0.58 m off, and tipped it 48 deg - what a hand does to one pawn is what is measured here.)
        static bool OrangTaken(OrangPawn p, Vector3 feet)
        {
            Vector3 to = OrangSquare(p.Goals[p.Goal].o, p.Goals[p.Goal].right);
            foreach (var other in orangPawns)
            {
                if (other == p || other.One == null || other.Goal >= other.Goals.Count || !other.Goals[other.Goal].Equals(p.Goals[p.Goal])) continue;
                if (other.On != null || (zoo.InverseTransformPoint(other.One.LaunchFrom) - to).sqrMagnitude < (feet - to).sqrMagnitude) return true;
            }
            return false;
        }

        // ------------------------------------------------------------------ the measures (every drawn frame)

        static readonly string[] OrangKinds = { "fingers", "hands", "arms", "feet", "legs", "head", "body" };

        static int OrangKind(string bone)
        {
            if (bone.StartsWith("thumb") || bone.StartsWith("index") || bone.StartsWith("middle") || bone.StartsWith("ring") || bone.StartsWith("pinky")) return 0;
            if (bone.StartsWith("hand")) return 1;
            if (bone.StartsWith("upperarm") || bone.StartsWith("lowerarm") || bone.StartsWith("clavicle")) return 2;
            if (bone.StartsWith("foot") || bone.StartsWith("ball") || bone.StartsWith("toe")) return 3;
            if (bone.StartsWith("thigh") || bone.StartsWith("calf")) return 4;
            return bone.StartsWith("head") || bone.StartsWith("neck") || bone.StartsWith("jaw") ? 5 : 6;
        }

        sealed class Worst
        {
            public float V;
            public string Where = "-";
            public void Take(float v, Func<string> where) { if (v > V) { V = v; Where = where(); } }
        }

        // One orangutan's: its bones' last frame, its skin as points on bones (hands and feet), and the worst of each.
        sealed class OrangGauge
        {
            public OrangutanMotion Motion;
            public SkinnedMeshRenderer Skin;
            public Mesh Baked;
            public Transform[] Bones;
            public int[] Kind;
            public Vector3[] Was, Vel;
            public Quaternion[] TurnWas;
            public Vector3[] SpinWas;
            public double T0 = double.NaN;
            public float Dt0;
            public bool Warm;
            public int Frames, LegWritten;
            public readonly Worst[] Speed = New(7), Turn = New(7), Jolt = New(7), Spin = New(7);
            public readonly SortedDictionary<string, float> Slide = new SortedDictionary<string, float>(StringComparer.Ordinal);
            public readonly SortedDictionary<string, float> Down = new SortedDictionary<string, float>(StringComparer.Ordinal);
            public readonly Worst HandUnder = new Worst(), FootUnder = new Worst(), SkinUnder = new Worst();
            public int Bakes;
            // the skin: every point's bones and weights, its place in each bone
            public Skinned HandR, HandL, FootR, FootL;
            public readonly Dictionary<string, (float lo, float hi)> Bowl = new Dictionary<string, (float, float)>();
            static Worst[] New(int n) { var w = new Worst[n]; for (int i = 0; i < n; i++) w[i] = new Worst(); return w; }
        }

        sealed class Skinned
        {
            public Transform[] Bone;       // 4 a point
            public Vector3[] In;           // its place in that bone (weighted already)
            public float[] W;
            public Vector3[] At, Before;   // the frame's, metres
            public int N;

            public void Pose()
            {
                (At, Before) = (Before, At);
                for (int k = 0; k < N; k++)
                {
                    Vector3 p = Vector3.zero;
                    for (int j = 4 * k; j < 4 * k + 4; j++)
                        if (W[j] > 0f) p += W[j] * zoo.InverseTransformPoint(Bone[j].TransformPoint(In[j]));
                    At[k] = p;
                }
            }
        }

        static readonly List<OrangGauge> orangGauges = new List<OrangGauge>();

        // The mesh is not readable: its points come from a second model as it comes out of the file (BakeMesh; it stands in one of
        // its takes), each put back through its own bones to where it is in the mesh, once.
        static Vector3[] orangPoints;
        static bool orangScaled;                                 // BakeMesh's points are in the renderer's space with its scale
        static readonly List<Vector3> orangBaked = new List<Vector3>();

        static Vector3[] OrangPoints(SkinnedMeshRenderer like)
        {
            if (orangPoints != null) return orangPoints;
            var go = Object.Instantiate(Resources.Load<GameObject>("RoyalMenagerie/Animals/RM_A_Orangutan"));
            SkinnedMeshRenderer skin = null;
            foreach (var s in go.GetComponentsInChildren<SkinnedMeshRenderer>(true)) if (s.sharedMesh == like.sharedMesh) skin = s;
            var baked = new Mesh();
            skin.BakeMesh(baked, true);
            var at = baked.vertices;
            var bind = skin.sharedMesh.bindposes;
            var bones = skin.bones;
            var moved = new Matrix4x4[bind.Length];
            for (int b = 0; b < bind.Length; b++) moved[b] = bones[b].localToWorldMatrix * bind[b];
            var per = skin.sharedMesh.GetBonesPerVertex();
            var all = skin.sharedMesh.GetAllBoneWeights();
            var from = new Matrix4x4[at.Length];
            for (int v = 0, next = 0; v < at.Length; v++)
            {
                var m = Matrix4x4.zero;
                for (int j = 0; j < per[v]; j++, next++)
                    for (int e = 0; e < 16; e++) m[e] += all[next].weight * moved[all[next].boneIndex][e];
                from[v] = m.inverse;
            }
            var box = skin.sharedMesh.bounds;
            float best = float.PositiveInfinity;
            for (int k = 0; k < 2; k++)
            {
                var space = k == 0 ? Matrix4x4.TRS(skin.transform.position, skin.transform.rotation, Vector3.one) : skin.transform.localToWorldMatrix;
                var points = new Vector3[at.Length];
                for (int v = 0; v < at.Length; v++) points[v] = from[v].MultiplyPoint3x4(space.MultiplyPoint3x4(at[v]));
                var got = new Bounds(points[0], Vector3.zero);
                foreach (var v in points) got.Encapsulate(v);
                float off = ((got.center - box.center).magnitude + (got.size - box.size).magnitude) / box.size.magnitude;
                if (off >= best) continue;
                best = off;
                orangScaled = k == 1;
                orangPoints = points;
            }
            Object.DestroyImmediate(go);
            Object.DestroyImmediate(baked);
            Log("      the orangutans' skin from a second one: " + at.Length + " points, put back through its bones their box is " + F(100f * best) + " % off the mesh's own");
            return orangPoints;
        }

        // The whole skin as it is drawn now, in the frame.
        static List<Vector3> OrangBake(OrangGauge g)
        {
            if (g.Baked == null) g.Baked = new Mesh();
            g.Skin.BakeMesh(g.Baked, true);
            g.Baked.GetVertices(orangBaked);
            var tr = g.Skin.transform;
            var to = zoo.worldToLocalMatrix * (orangScaled ? tr.localToWorldMatrix : Matrix4x4.TRS(tr.position, tr.rotation, Vector3.one));
            for (int k = 0; k < orangBaked.Count; k++) orangBaked[k] = to.MultiplyPoint3x4(orangBaked[k]);
            return orangBaked;
        }

        static Skinned OrangSkin(SkinnedMeshRenderer skin, Func<string, bool> of, Func<Vector3, bool> keep, int every)
        {
            var mesh = skin.sharedMesh;
            var verts = OrangPoints(skin);
            var bones = skin.bones;
            var bind = mesh.bindposes;
            var per = mesh.GetBonesPerVertex();
            var all = mesh.GetAllBoneWeights();
            var bone = new List<Transform>();
            var at = new List<Vector3>();
            var w = new List<float>();
            int next = 0, taken = 0;
            for (int v = 0; v < verts.Length && v < per.Length; v++)
            {
                int n = per[v], first = next;
                next += n;
                if (n == 0 || !of(bones[all[first].boneIndex].name) || keep != null && !keep(verts[v]) || taken++ % every != 0) continue;
                for (int j = 0; j < 4; j++)
                {
                    var bw = j < n ? all[first + j] : default;
                    bone.Add(bones[bw.boneIndex]);
                    at.Add(bind[bw.boneIndex].MultiplyPoint3x4(verts[v]));
                    w.Add(j < n ? bw.weight : 0f);
                }
            }
            int count = bone.Count / 4;
            return new Skinned { Bone = bone.ToArray(), In = at.ToArray(), W = w.ToArray(), N = count, At = new Vector3[count], Before = new Vector3[count] };
        }

        static OrangGauge OrangGaugeOf(OrangutanMotion m)
        {
            var g = orangGauges.Find(x => x.Motion == m);
            if (g != null) return g;
            g = new OrangGauge { Motion = m };
            SkinnedMeshRenderer skin = null;
            foreach (var s in m.Model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                if (s.sharedMesh != null && (skin == null || s.sharedMesh.vertexCount > skin.sharedMesh.vertexCount)) skin = s;
            g.Skin = skin;
            g.Bones = skin.bones;
            int n = g.Bones.Length;
            g.Kind = new int[n];
            for (int i = 0; i < n; i++) g.Kind[i] = OrangKind(g.Bones[i].name);
            g.Was = new Vector3[n]; g.Vel = new Vector3[n]; g.TurnWas = new Quaternion[n]; g.SpinWas = new Vector3[n];
            bool Side(string b, string s, int from, int to) => b.EndsWith("_" + s, StringComparison.Ordinal) && OrangKind(b) >= from && OrangKind(b) <= to;
            g.HandR = OrangSkin(skin, b => Side(b, "r", 0, 1), null, 2);
            g.HandL = OrangSkin(skin, b => Side(b, "l", 0, 1), null, 4);
            g.FootR = OrangSkin(skin, b => Side(b, "r", 3, 3), null, 3);
            g.FootL = OrangSkin(skin, b => Side(b, "l", 3, 3), null, 3);
            orangGauges.Add(g);
            Log("      orangutan " + (m.Ape.Orang + 1) + ": " + m.Clips + " clips, " + n + " bones, skin " + skin.sharedMesh.vertexCount + " points (hands " + g.HandR.N + " + " + g.HandL.N + ", feet "
                + g.FootR.N + " + " + g.FootL.N + " looked at), its box on " + (skin.rootBone != null ? skin.rootBone.name : "itself") + ", its pivot turned " + F(m.Model.parent.localEulerAngles.y) + " deg");
            return g;
        }

        // How deep a point is in the floor by orangutan o's lane (a riser's face counts sideways; the observatory's round base too).
        static float OrangDeep(int o, Vector3 p)
        {
            float b = T.Bearing(p), r = T.Radius(p);
            int k = T.Orangs;
            for (int i = 0; i < T.Orangs; i++) if (b >= T.StepB1[i]) { k = i; break; }
            float deep = (k < T.Orangs ? T.StepY[k] : T.L2) - p.y;
            if (k > o && deep > 0f) deep = Mathf.Min(deep, (T.StepB1[k - 1] - b) * Mathf.Deg2Rad * r);
            float into = T.ObsBaseR - new Vector2(p.x - T.Observatory.x, p.z - T.Observatory.z).magnitude;
            return into > 0f ? Mathf.Max(deep, Mathf.Min(T.L3 - p.y, into)) : deep;
        }

        static void OrangMeasure(OrangutanMotion m, double t)
        {
            var g = OrangGaugeOf(m);
            var ape = m.Ape;
            float dt = (float)(t - g.T0);
            bool ok = !double.IsNaN(g.T0) && dt > .003f && dt < .06f;
            if (!double.IsNaN(g.T0) && dt <= .003f) return;
            g.T0 = t;
            int o = ape.Orang;
            string Now() => m.Now + ", clock " + F(t - placedClock) + ", orangutan " + (o + 1);
            for (int i = 0; i < g.Bones.Length; i++)
            {
                Vector3 p = zoo.InverseTransformPoint(g.Bones[i].position);
                Quaternion q = g.Bones[i].rotation;
                if (ok)
                {
                    int k = g.Kind[i];
                    Vector3 v = (p - g.Was[i]) / dt;
                    (q * Quaternion.Inverse(g.TurnWas[i])).ToAngleAxis(out float a, out Vector3 ax);
                    if (a > 180f) a -= 360f;
                    if (float.IsNaN(ax.x) || float.IsInfinity(ax.x)) { a = 0f; ax = Vector3.up; }
                    Vector3 s = ax * (a / dt);
                    string name = g.Bones[i].name;
                    g.Speed[k].Take(v.magnitude, () => name + " " + Now());
                    g.Turn[k].Take(s.magnitude, () => name + " " + Now());
                    if (g.Warm)
                    {
                        float mid = (dt + g.Dt0) * .5f;
                        g.Jolt[k].Take((v - g.Vel[i]).magnitude / mid, () => name + " " + Now());
                        g.Spin[k].Take((s - g.SpinWas[i]).magnitude / mid, () => name + " " + Now());
                    }
                    g.Vel[i] = v;
                    g.SpinWas[i] = s;
                }
                g.Was[i] = p;
                g.TurnWas[i] = q;
            }
            g.Warm = ok;
            g.Dt0 = dt;
            if (ok) g.Frames++;
            OrangDump(g, t);
            // all of its skin, each in its turn
            if (Time.frameCount % (2 * T.Orangs) == 2 * o)
            {
                var all = OrangBake(g);
                g.Bakes++;
                float worst = 0f;
                int which = -1;
                for (int k = 0; k < all.Count; k += 2)
                {
                    if (all[k].y > T.StepY[0] + .1f) continue;
                    float deep = OrangDeep(o, all[k]);
                    if (deep > worst) { worst = deep; which = k; }
                }
                if (which >= 0)
                {
                    Vector3 at = all[which];
                    int near = 0;
                    for (int i = 1; i < g.Was.Length; i++) if ((g.Was[i] - at).sqrMagnitude < (g.Was[near] - at).sqrMagnitude) near = i;
                    g.SkinUnder.Take(worst, () => "by its " + g.Bones[near].name + ", " + Now());
                }
            }
            string move = ape[0].Move.ToString();
            foreach (var (skin, foot) in new[] { (g.HandR, false), (g.HandL, false), (g.FootR, true), (g.FootL, true) })
            {
                skin.Pose();
                float most = float.MinValue;
                Vector3 slid = Vector3.zero;
                int down = 0;
                for (int k = 0; k < skin.N; k++)
                {
                    float deep = OrangDeep(o, skin.At[k]);
                    if (deep > most) most = deep;
                    if (foot && ok && deep > -.03f && OrangDeep(o, skin.Before[k]) > -.03f)
                    {
                        Vector3 d = skin.At[k] - skin.Before[k];
                        slid += new Vector3(d.x, 0f, d.z);
                        down++;
                    }
                }
                (foot ? g.FootUnder : g.HandUnder).Take(most, () => (skin == g.HandR || skin == g.FootR ? "right " : "left ") + Now());
                if (!foot) continue;
                g.Down.TryGetValue(move, out float had);
                g.Down[move] = had + (down > 2 ? dt : 0f);
                g.Slide.TryGetValue(move, out float was);
                g.Slide[move] = was + (down > 2 ? (slid / down).magnitude : 0f);
            }
            // the hand's hollow against the floor it carries: + its skin under the floor (they stand on air), - through it
            if (ape.Doing != OrangutanBody.Does.Carry) return;
            var hand = ape.Hand(ape.Serving);
            float u = (float)(t - hand.StartedAt);
            if (u < .5f || u > T.HandOut(hand.Way) - .05f) return;
            Vector3 c = T.HandAt(hand.Way, hand.Hand, u, out float turn);
            foreach (var (spot, x, z, rad) in new[] { ("mid", 0f, 0f, .42f), ("ahead", 0f, .45f, .2f), ("behind", 0f, -.45f, .2f), ("right", .45f, 0f, .2f), ("left", -.45f, 0f, .2f) })
            {
                Vector3 at = T.ByOrang(o, c.x, c.z, c.y) + T.OrangTurn(o) * Quaternion.Euler(0f, turn, 0f) * new Vector3(x, 0f, z);
                var ys = new List<float>();
                for (int k = 0; k < g.HandR.N; k++)
                {
                    Vector3 p = g.HandR.At[k];
                    if ((p.x - at.x) * (p.x - at.x) + (p.z - at.z) * (p.z - at.z) < rad * rad) ys.Add(p.y);
                }
                if (ys.Count < 4) continue;
                ys.Sort();
                float gap = at.y - ys[Mathf.Min(ys.Count - 1, (int)(ys.Count * .85f))];
                string key = hand.Way + " " + spot;
                g.Bowl[key] = g.Bowl.TryGetValue(key, out var b) ? (Mathf.Min(b.lo, gap), Mathf.Max(b.hi, gap)) : (gap, gap);
            }
        }

        // ------------------------------------------------------------------ the dump: a head (the bones' names), then a record a frame
        //   0: orangutan, clock, move, seconds into it, what its body does, its hand's seconds (-1: none), each bone's place and turn
        //   1: clock, pawns: each its number, then its colliders as capsules (two ends and a radius)
        //   2: orangutan, a new leg of its (OrangutanBody.Leg): number, move, how it goes over, since, seen, from, pace, at

        static BinaryWriter orangDump;

        static void OrangWrite(Vector3 v) { orangDump.Write(v.x); orangDump.Write(v.y); orangDump.Write(v.z); }

        static void OrangDump(OrangGauge g, double t)
        {
            if (orangDump == null) return;
            if (orangDump.BaseStream.Length == 0)
            {
                orangDump.Write(g.Bones.Length);
                foreach (var b in g.Bones) orangDump.Write(b.name);
            }
            var ape = g.Motion.Ape;
            for (int k = ape.Legs - 1; k >= 0; k--)
            {
                var leg = ape[k];
                if (leg.Number <= g.LegWritten) continue;
                g.LegWritten = leg.Number;
                orangDump.Write((byte)2);
                orangDump.Write((byte)ape.Orang);
                orangDump.Write(leg.Number);
                orangDump.Write((byte)leg.Move);
                orangDump.Write((byte)leg.Over);
                orangDump.Write(leg.Since - placedClock);
                orangDump.Write(leg.Seen - placedClock);
                orangDump.Write(leg.From);
                orangDump.Write(leg.Pace);
                orangDump.Write((byte)leg.At);
            }
            orangDump.Write((byte)0);
            orangDump.Write((byte)ape.Orang);
            orangDump.Write(t - placedClock);
            orangDump.Write((byte)ape[0].Move);
            orangDump.Write((float)(t - ape[0].Since));
            orangDump.Write((byte)ape.Doing);
            orangDump.Write(ape.Doing == OrangutanBody.Does.Carry ? (float)(t - ape.Hand(ape.Serving).StartedAt) : -1f);
            Quaternion back = Quaternion.Inverse(zoo.rotation);
            for (int i = 0; i < g.Bones.Length; i++)
            {
                OrangWrite(g.Was[i]);
                Quaternion q = back * g.TurnWas[i];
                orangDump.Write(q.x); orangDump.Write(q.y); orangDump.Write(q.z); orangDump.Write(q.w);
            }
            if (ape.Orang != 0) return;
            orangDump.Write((byte)1);
            orangDump.Write(t - placedClock);
            orangDump.Write((byte)orangPawns.Count);
            foreach (var p in orangPawns)
            {
                var all = p.Go.GetComponentsInChildren<Collider>();
                orangDump.Write((byte)all.Length);
                foreach (var c in all)
                {
                    Vector3 mid = c.bounds.center, along = Vector3.zero;
                    float r = Mathf.Min(c.bounds.extents.x, Mathf.Min(c.bounds.extents.y, c.bounds.extents.z));
                    if (c is CapsuleCollider cap)
                    {
                        Vector3 s = cap.transform.lossyScale, ax = cap.direction == 0 ? Vector3.right : cap.direction == 1 ? Vector3.up : Vector3.forward;
                        r = cap.radius * Mathf.Max(Mathf.Abs(s.x), Mathf.Abs(s.z));
                        mid = cap.transform.TransformPoint(cap.center);
                        along = cap.transform.rotation * ax * Mathf.Max(0f, cap.height * .5f * Mathf.Abs(s.y) - r);
                    }
                    else if (c is SphereCollider ball) { mid = ball.transform.TransformPoint(ball.center); r = ball.radius * Mathf.Abs(ball.transform.lossyScale.x); }
                    OrangWrite(zoo.InverseTransformPoint(mid - along));
                    OrangWrite(zoo.InverseTransformPoint(mid + along));
                    orangDump.Write(r);
                }
            }
        }

        // ------------------------------------------------------------------ the film

        sealed class OrangFilm
        {
            public const int W = 400, H = 340, Cols = 8, Rows = 5;
            public int Orang, Cell, Sheet;
            public double Next = double.NegativeInfinity;
            public Texture2D Page;
            public Camera Cam;
            public RenderTexture To;
            readonly StringBuilder notes = new StringBuilder();

            public void Take(double t, string note)
            {
                if (Page == null) Page = new Texture2D(W * Cols, H * Rows, TextureFormat.RGB24, false);
                if (To == null) { To = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32); To.Create(); }
                if (Cam == null) { Cam = new GameObject("Orangutan film camera").AddComponent<Camera>(); Cam.enabled = false; }
                int view = (int)OrangSwitch("RM_ORANG_VIEW");
                bool above = view == 1;
                Vector3 eye = above ? T.ByOrang(Orang, 6.5f, 6f, 5.5f) : T.ByOrang(Orang, -4.2f, 10.5f, 4.3f), look = T.ByOrang(Orang, 0f, 1.3f, 1.9f);
                if (view == 2)
                {
                    var ape = orangHands.Body(Orang);
                    Vector3 c = new Vector3(0f, .1f, T.OrangNear);
                    if (ape.Doing == OrangutanBody.Does.Carry)
                    {
                        var hand = ape.Hand(ape.Serving);
                        c = T.HandAt(hand.Way, hand.Hand, Mathf.Clamp((float)(t - hand.StartedAt), 0f, T.HandOut(hand.Way)), out _);
                    }
                    look = T.ByOrang(Orang, c.x, c.z, c.y + .35f);
                    eye = T.ByOrang(Orang, c.x - 3.2f, c.z + 3.4f, c.y + 1.5f);
                }
                Cam.transform.position = zoo.TransformPoint(eye);
                Cam.transform.rotation = Quaternion.LookRotation(zoo.TransformPoint(look) - Cam.transform.position, Vector3.up);
                Cam.fieldOfView = above ? 50f : 42f;
                Cam.aspect = (float)W / H;
                var before = RenderTexture.active;
                var request = new RenderPipeline.StandardRequest { destination = To };
                if (GraphicsSettings.currentRenderPipeline != null && RenderPipeline.SupportsRenderRequest(Cam, request)) RenderPipeline.SubmitRenderRequest(Cam, request);
                else { Cam.targetTexture = To; Cam.Render(); Cam.targetTexture = null; }
                RenderTexture.active = To;
                Page.ReadPixels(new Rect(0f, 0f, W, H), Cell % Cols * W, (Rows - 1 - Cell / Cols) * H);
                RenderTexture.active = before;
                notes.AppendLine("orang" + Orang + " sheet " + Sheet + " row " + (Cell / Cols + 1) + " col " + (Cell % Cols + 1) + ": " + F(t - placedClock) + " s, " + note);
                if (++Cell == Cols * Rows) Turn();
            }

            void Turn()
            {
                if (Page == null || Cell == 0) return;
                Page.Apply();
                File.WriteAllBytes(Path.Combine(RoyalMenagerieValidation.Folder, "rm_orang" + Orang + "_" + Sheet.ToString("00") + ".jpg"), Page.EncodeToJPG(88));
                File.AppendAllText(Path.Combine(RoyalMenagerieValidation.Folder, "orang_film.txt"), notes.ToString());
                notes.Clear();
                Object.DestroyImmediate(Page);
                Page = null;
                Cell = 0;
                Sheet++;
            }

            public void Drop()
            {
                Turn();
                if (Cam != null) Object.DestroyImmediate(Cam.gameObject);
                if (To != null) { To.Release(); Object.DestroyImmediate(To); }
            }
        }

        static readonly List<OrangFilm> orangFilms = new List<OrangFilm>();

        static void OrangSample()
        {
            OrangDrive();
            OrangView();
            float fps = OrangSwitch("RM_ORANG_FILM");
            if (fps <= 0f) return;
            double now = ObstacleClock.Now;
            foreach (var film in orangFilms)
            {
                float from = OrangSwitch("RM_ORANG_FROM"), till = OrangSwitch("RM_ORANG_TO");
                if (now < film.Next || now - placedClock < from || till > 0f && now - placedClock > till) continue;
                film.Next = double.IsInfinity(film.Next) ? now + 1.0 / fps : film.Next + 1.0 / fps;
                var m = orangGauges.Find(x => x.Motion.Ape.Orang == film.Orang)?.Motion;
                film.Take(now, m != null ? m.Ape.Doing + " " + m.Now : "-");
            }
        }

        // ------------------------------------------------------------------ the rider's camera

        // 12-26 (the user: "오랑우탄을 타면 카메라가 in 되는 현상도 고쳐줘"): while a hand carries a pawn, how far back its follow camera
        // may go (OrbitCamera's own casts, the map test's 6 m) looking every 30 degrees round, 20 degrees up, level, 15 and 30 down -
        // against how far it could with the orangutans not there. By what came first in its way: how often, and the least left.
        sealed class OrangInWay { public int Views; public float Least = 99f, Free; public string Where; public int[] ByYaw = new int[12]; }
        static readonly Dictionary<string, OrangInWay> orangViews = new Dictionary<string, OrangInWay>();
        static readonly RaycastHit[] orangHits = new RaycastHit[32];
        const float OrangReach = 6f, OrangRound = .2f;

        static void OrangView()
        {
            double now = ObstacleClock.Now;
            Transform apes = orangHands.transform;
            foreach (var p in orangPawns)
            {
                if (p.On == null || p.Driver?.FollowTarget == null) continue;
                float u = p.On.Into(now);
                if (u < 0f || u > T.HandOut(p.On.Way)) continue;
                Vector3 body = p.Driver.FollowTarget.position, head = body + Vector3.up * .6f;
                float way = T.YawDown(T.LaneB[p.On.Orang]) + zoo.eulerAngles.y;
                if (u >= 1.5f && u < 1.8f) OrangRiderShots(p, way);
                for (int y = 0; y < 12; y++)
                    foreach (float down in new[] { -20f, 0f, 15f, 30f })
                    {
                        Quaternion look = Quaternion.Euler(down, way + y * 30f, 0f);
                        Vector3 eye = ChessFight.Game.OrbitCamera.Pivot(body, head, look * Vector3.right * .45f, OrangRound, p.Go.transform, orangHits), back = look * Vector3.back;
                        float with = ChessFight.Game.OrbitCamera.Free(eye, back, OrangReach, OrangRound, p.Go.transform, orangHits);
                        float without = ChessFight.Game.CameraSolids.Free(eye, OrangRound, back, OrangReach), first = 99f;
                        string what = null;
                        int n = Physics.SphereCastNonAlloc(eye, OrangRound, back, orangHits, OrangReach, ~0, QueryTriggerInteraction.Ignore);
                        for (int i = 0; i < n; i++)
                        {
                            var h = orangHits[i];
                            if (h.distance <= 0f || h.collider.transform.IsChildOf(p.Go.transform)) continue;
                            if (h.collider.transform.IsChildOf(apes))
                            {
                                if (h.distance < first && !ChessFight.Game.CameraSeeThrough.Skips(h.collider)) { first = h.distance; what = h.collider.name; }
                            }
                            else if (!orangPawns.Exists(o => h.collider.transform.IsChildOf(o.Go.transform))) without = Mathf.Min(without, h.distance);
                        }
                        Put("all views", 0f, without, false);
                        if (what != null && without - with > .3f && first < without) Put(what, with, without, true);
                        void Put(string name, float left, float free, bool where)
                        {
                            if (!orangViews.TryGetValue(name, out var v)) orangViews[name] = v = new OrangInWay();
                            v.Views++;
                            if (!where) return;
                            v.ByYaw[y]++;
                            if (left >= v.Least) return;
                            v.Least = left;
                            v.Free = free;
                            v.Where = "pawn " + p.Name + " by " + (p.On.Orang + 1) + " " + p.On.Way + " " + F(u) + " s, " + y * 30 + " deg round, " + F(down) + " down";
                        }
                    }
            }
        }

        // What the rider sees 1.5 s into the first carry up and the first down, on to the next step and the three ways round from it.
        static readonly HashSet<T.OrangWay> orangSeen = new HashSet<T.OrangWay>();

        static void OrangRiderShots(OrangPawn p, float way)
        {
            if (!orangSeen.Add(p.On.Way)) return;
            var cam = new GameObject("Orangutan rider's camera").AddComponent<Camera>();
            try
            {
                Vector3 body = p.Driver.FollowTarget.position, head = body + Vector3.up * .6f;
                for (int y = 0; y < 360; y += 90)
                {
                    Quaternion look = Quaternion.Euler(15f, way + y, 0f);
                    Vector3 eye = ChessFight.Game.OrbitCamera.Pivot(body, head, look * Vector3.right * .45f, OrangRound, p.Go.transform, orangHits), back = look * Vector3.back;
                    eye += back * Mathf.Max(.3f, ChessFight.Game.OrbitCamera.Free(eye, back, OrangReach, OrangRound, p.Go.transform, orangHits));
                    OrangutanSeeThrough.LookNow(eye, body + Vector3.up * .3f);
                    if (y == 270) orangFaded.Add(OrangutanSeeThrough.FadedNow);
                    PlayShot(cam, "rm_play_orang_rider_" + p.On.Way.ToString().ToLowerInvariant() + "_" + y, zoo.InverseTransformPoint(eye), zoo.InverseTransformPoint(eye - back), 60f);
                }
            }
            finally
            {
                OrangutanSeeThrough.LookNow(Vector3.zero, Vector3.zero, false);
                Object.Destroy(cam.gameObject);
            }
        }

        static readonly List<int> orangFaded = new List<int>();     // see-through ones, looking away from the one that carries

        static void OrangViewJudge()
        {
            int all = orangViews.TryGetValue("all views", out var a) ? a.Views : 0, pulled = 0;
            foreach (var kv in orangViews)
            {
                if (kv.Value == a) continue;
                pulled += kv.Value.Views;
                Log("      the rider's camera stopped by " + kv.Key + ": " + kv.Value.Views + " of " + all + " views, at the least " + F(kv.Value.Least) + " m of " + F(kv.Value.Free) + " (" + kv.Value.Where
                    + "); by the way it looks (0 = on to the next step, every 30 deg clockwise): " + string.Join(" ", kv.Value.ByYaw));
            }
            Check("P18b nothing of the orangutans pulls the camera in on the pawn they carry", all > 1000 && pulled == 0, pulled + " of " + all + " views pulled in");
            Check("P18c looking away from the orangutan that carries, it is drawn see-through between the camera and the pawn, and solid again after",
                  orangFaded.Count > 0 && orangFaded.TrueForAll(n => n > 0) && OrangutanSeeThrough.FadedNow == 0, string.Join(" · ", orangFaded) + " see-through in " + orangFaded.Count + " rides; now " + OrangutanSeeThrough.FadedNow);
        }

        // ------------------------------------------------------------------ the verdict

        // What a move may slide its feet on purpose (a moonwalk; spun on them), metres.
        static float OrangSlideAllowed(string move) => move == "BackMoon" ? 9f : move == "BackTurn" || move == "Hula" || move == "Disco" || move == "Drum" ? 1.2f : .5f;

        static void OrangJudge()
        {
            foreach (var f in orangFilms) f.Drop();
            orangFilms.Clear();
            bool alone = orangPawns.Count == 0;
            var bodies = new List<OrangutanBody>();
            for (int o = 0; o < T.Orangs; o++) bodies.Add(orangHands.Body(o));
            if (!alone)
            {
                var ways = new HashSet<T.OrangWay>();
                int bad = 0;
                var what = new List<string>();
                foreach (var trip in orangTrips)
                {
                    if (trip.After < 0f) continue;
                    Vector3 off = trip.Got - trip.Want;
                    bool fine = Mathf.Abs(off.y) < .15f && new Vector2(off.x, off.z).magnitude < 1.3f && trip.Off < .8f && trip.Over < .35f && trip.Under < .2f;
                    if (fine) ways.Add(trip.Way); else bad++;
                    what.Add("pawn " + trip.Pawn + " by " + (trip.Orang + 1) + "'s square " + trip.Square + " " + trip.Way + (trip.Wait >= 0f ? " (stood " + F(trip.Wait) + " s)" : "")
                             + ": up to " + F(trip.Off) + " m off the floor's middle, feet " + F(trip.Over) + " over / " + F(trip.Under) + " under it, leaning " + F(trip.Lean) + " deg; 1 s after "
                             + F(new Vector2(off.x, off.z).magnitude) + " m from the spot, " + F(off.y) + " m up, leaning " + F(trip.After) + " deg; the nearest pawn " + F(trip.Near) + " m (" + trip.NearWhat + ")" + (fine ? "" : "  <-"));
                }
                foreach (var w in what) Log("      " + w);
                Check("P18 a right square takes a real pawn a step up, a wrong one a step down, the first one's along the plate, on their feet in the hand all the way",
                      bad == 0 && ways.Count == 3, ways.Count + " ways of 3, " + (orangTrips.Count - bad) + " of " + orangTrips.Count + " rides as they should be");
                OrangViewJudge();
                int shown = 0, left = 0;
                for (int o = 0; o < T.Orangs; o++)
                {
                    int right = orangHands.RightOf(o);
                    var wrong = orangHands[2 * o + 1 - right];
                    bool did = orangHands[2 * o].Delivered + orangHands[2 * o + 1].Delivered > 0;
                    if (did) shown++;
                    if (did == orangHands.Shown(o) && did == wrong.Withdrawn && did != wrong.Frame.gameObject.activeSelf && !orangHands[2 * o + right].Withdrawn) left++;
                }
                Check("P20 an orangutan that has set someone down keeps only its right square", shown >= 3 && left == T.Orangs, shown + " have, " + left + " of 4 squares as they should be");
                int still = 0, moved = 0;
                double over = ObstacleClock.Now;
                for (int k = 0; k < orangHands.Count; k++)
                {
                    var h = orangHands[k];
                    if (!orangTrips.TrueForAll(x => 2 * x.Orang + x.Square != k)) continue;
                    // (12-23: a trip is written down .3 s into it; one that began just before the end is its pawn's if one stands there)
                    if (h.Trips == 1 && h.Into(over) >= 0f && h.Into(over) <= .35f && orangPawns.Exists(p =>
                        {
                            if (p.One == null) return false;
                            Vector3 q = zoo.InverseTransformPoint(p.One.LaunchFrom) - T.PalmHome(h.Orang, h.Hand);
                            return Mathf.Abs(q.x) < 1f && Mathf.Abs(q.z) < 1f && Mathf.Abs(q.y) < 1.4f;
                        })) { Log("      hand " + (h.Orang + 1) + "/" + h.Hand + " began " + F(h.Into(over)) + " s before the end, a pawn in its square"); continue; }
                    still++;
                    if (h.Trips > 0) { moved++; Log("      hand " + (h.Orang + 1) + "/" + h.Hand + " went out for nobody: " + h.Trips + " trips, " + F(h.Into(over)) + " s into one at the end  <-"); }
                }
                Check("P21 a hand nobody stands over stays in", still > 0 && moved == 0, still + " squares nobody stood in, " + moved + " hands out for nobody");
            }
            foreach (var body in bodies)
                Log("      orangutan " + (body.Orang + 1) + ": " + body.Trips + " trips, " + body.Misses + " empty hands, " + body.Returns + " ways home, " + body.LeftOff
                    + " acts left half way; the longest wait in a square " + F(body.Longest) + " s");
            OrangNumbers();
        }

        // What no part of it goes over, in a move or from one to the next: m/s, and how hard that changes (m/s2; both by OrangKinds). A bit
        // more than its moves by themselves and what they are left off in was worked out to (animals/orangutan/check/orang_over.py).
        static readonly float[] OrangFastest = { 30f, 16f, 14f, 15.5f, 13.5f, 10.5f, 7f }, OrangHardest = { 900f, 450f, 520f, 450f, 520f, 260f, 220f };

        static void OrangNumbers()
        {
            var over = new List<string>();
            Log("      the orangutans, every drawn frame (" + orangGauges.ConvertAll(g => g.Frames.ToString()).Aggregate2(" + ") + "):");
            for (int k = 0; k < OrangKinds.Length; k++)
            {
                Worst Most(Func<OrangGauge, Worst> of) { Worst w = null; foreach (var g in orangGauges) if (w == null || of(g).V > w.V) w = of(g); return w ?? new Worst(); }
                int kind = k;
                Worst v = Most(g => g.Speed[kind]), s = Most(g => g.Turn[kind]), j = Most(g => g.Jolt[kind]), p = Most(g => g.Spin[kind]);
                Log("        " + OrangKinds[k] + ": fastest " + F(v.V) + " m/s (" + v.Where + "), turning " + F(s.V) + " deg/s (" + s.Where + "); hardest change " + F(j.V) + " m/s2 (" + j.Where + "), "
                    + F(p.V) + " deg/s2 (" + p.Where + ")");
                if (v.V > OrangFastest[k]) over.Add(OrangKinds[k] + " " + F(v.V) + " m/s (" + v.Where + ")");
                if (j.V > OrangHardest[k]) over.Add(OrangKinds[k] + " " + F(j.V) + " m/s2 (" + j.Where + ")");
            }
            float low = 0f, high = 0f;
            float hand = 0f, foot = 0f;
            foreach (var g in orangGauges)
            {
                hand = Mathf.Max(hand, g.HandUnder.V);
                foot = Mathf.Max(foot, g.FootUnder.V);
                Log("        orangutan " + (g.Motion.Ape.Orang + 1) + ": hands under the floor at most " + F(g.HandUnder.V) + " m (" + g.HandUnder.Where + "), feet " + F(g.FootUnder.V) + " m (" + g.FootUnder.Where
                    + "), any skin " + F(g.SkinUnder.V) + " m (" + g.SkinUnder.Where + "; looked at " + g.Bakes + " times)");
                var line = new List<string>();
                foreach (var kv in g.Slide) line.Add(kv.Key + " " + F(kv.Value) + " m in " + F(g.Down[kv.Key]) + " s down");
                Log("          its feet slid while down: " + string.Join(", ", line));
                line.Clear();
                foreach (var kv in g.Bowl)
                {
                    line.Add(kv.Key + " " + F(kv.Value.lo) + " .. " + F(kv.Value.hi));
                    if (!kv.Key.EndsWith(" mid", StringComparison.Ordinal)) continue;
                    low = Mathf.Min(low, kv.Value.lo);
                    high = Mathf.Max(high, kv.Value.hi);
                }
                if (line.Count > 0) Log("          the carried floor over the hand's hollow: " + string.Join(", ", line));
            }
            Check("P35b the orangutans' hands and feet stay out of the floor and of the step beside them, in every move and from one to the next",
                  orangGauges.Count == T.Orangs && hand < .2f && foot < .12f, "hands at most " + F(hand) + " m in, feet " + F(foot) + " m");
            Check("P35c no part of an orangutan jumps, in a move or from one to the next", orangGauges.Count == T.Orangs && over.Count == 0,
                  over.Count == 0 ? "as the numbers above" : string.Join("; ", over));
            if (orangPawns.Count > 0)
                Check("P35d whoever is carried stands on the open hand's skin", low > -.1f && high < .12f, "the floor they stand on is " + F(low) + " .. " + F(high) + " m over the hand's hollow, all the way");
        }

        static string Aggregate2(this List<string> all, string between) => string.Join(between, all);
    }
}
