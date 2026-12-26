using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using ChessFight.Gameplay;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;
using T = ChessFight.PawnRush.RoyalMenagerieTimes;

namespace ChessFight.PawnRush.Editor
{
    // RoyalMenageriePlayCheck: the pouch kangaroos (R1121, 2026-12-25).
    public static partial class RoyalMenageriePlayCheck
    {
        // The film (as the elephants'): RM_ROO_FILM=<pictures a second> takes the watch from the first moment kangaroo
        // RM_ROO_WHO (0 - 2) lands home: one whole cycle with its pouch empty, one with a real pawn put in it; small pictures
        // on sheets read left to right, row by row (rm_roo_film_<view>_NN.jpg; which is which: roo_film.txt). Its views: from
        // the east tier where a player comes up to it, from the seat in its pouch, from the north-east tier where it lands,
        // and the whole hop from the side. No frame moves the scene on more than 1/60 s while it is on.
        static float RooFps => float.TryParse(Environment.GetEnvironmentVariable("RM_ROO_FILM"), NumberStyles.Float, CultureInfo.InvariantCulture, out float v) ? v : 0f;
        const int RooFilmW = 320, RooFilmH = 240, RooFilmCols = 8, RooFilmRows = 5;
        static readonly string[] RooViews = { "approach", "seat", "landing", "side" };
        static readonly List<byte[]>[] rooFilm = { new List<byte[]>(), new List<byte[]>(), new List<byte[]>(), new List<byte[]>() };
        static readonly List<string> rooFilmNotes = new List<string>();
        static double rooFilmNext = double.NaN, rooFilmFrom = double.NaN;
        static float rooFilmMaxDelta = -1f;
        static Camera rooFilmCam;
        static RenderTexture rooFilmTo;
        static Texture2D rooFilmOne;
        static GameObject rooFilmPawn;

        static int RooWho => int.TryParse(Environment.GetEnvironmentVariable("RM_ROO_WHO"), out int w) ? Mathf.Clamp(w, 0, 2) : 0;

        static PouchKangaroo RooOf(int i) => placed == null ? null : Array.Find(placed.GetComponentsInChildren<PouchKangaroo>(), x => x.Index == i);

        static void RooClear()
        {
            RooFilmDone();
            if (rooFilmPawn != null) Object.Destroy(rooFilmPawn);
            rooFilmPawn = null;
            rooFilmNext = rooFilmFrom = double.NaN;
            foreach (var r in rooRunners) if (r.go != null) Object.Destroy(r.go);
            rooRunners.Clear();
            rooRides.Clear();
            rooSkins.Clear();
            rooFitEmpty = rooFitRidden = null;
            rooFitLandWorst = rooFitWaitWorst = rooFitLag = 0f;
            rooFitOver.Clear();
            rooDollA = rooDollB = null;
            rooFrom = double.NaN;
            rooTries = rooIn = rooSet = rooBoth = rooUnder = rooUnderOut = 0;
            rooRode.Clear();
            rooInto = rooIntoSack = rooOff = rooFitWorst = 0f;
            for (int i = 0; i < 3; i++) rooWindow[i] = -1;
        }

        // ---------------------------------------------------------------- 12-25: who rides, and where the judged pouch is

        // Two dolls at kangaroo 1's pouch, dropped in as it opens: the first rides (it can be carried), the second comes down
        // on it half a second later, each time. A film of kangaroo 1 has them away.
        sealed class PouchDoll : MonoBehaviour, ICharacterDriver, IHitReceiver, ILaunchable, IMachineCarry
        {
            public PouchKangaroo roo;
            public float over, from;
            public int Asked;
            public float Jolt;                  // the biggest change of the speed it is carried at between two steps (m/s)
            public readonly List<double> Hits = new List<double>();
            public readonly List<Vector3> Drops = new List<Vector3>();
            Vector3 was;
            double askedAt = double.NegativeInfinity, droppedAt = double.NegativeInfinity;
            public void SetCommand(in CharacterCommand command) { }
            public Transform FollowTarget => transform;
            public void Teleport(Vector3 position, Quaternion rotation) { }
            public void ApplyHit(Vector3 push, float knockdownSeconds, float staminaDamage, bool dropFromWallOrRide) => Hits.Add(ObstacleClock.Now);
            public Vector3 LaunchFrom => transform.position + Vector3.down * .256f;
            public void Launch(Vector3 velocity) { }
            public Vector3 CarryMove => Vector3.zero;
            public bool CarrySprint(float dt) => false;
            public bool CarryShove => false;

            public bool Carry(Vector3 hips, Vector3 velocity, Vector3 facing, float lean)
            {
                if (ObstacleClock.Now - askedAt < .1) Jolt = Mathf.Max(Jolt, (velocity - was).magnitude);
                was = velocity;
                askedAt = ObstacleClock.Now;
                Asked++;
                transform.position = hips;
                return true;
            }

            public void Drop(Vector3 velocity)
            {
                droppedAt = ObstacleClock.Now;
                Drops.Add(transform.parent.InverseTransformPoint(LaunchFrom));
            }

            void FixedUpdate()
            {
                double now = ObstacleClock.Now;
                if (now - askedAt < .1 || now - droppedAt < 1.0) return;
                float u = T.RooPhase(roo.Index, now);
                roo.PouchAt(now, out Vector3 at, out Quaternion turn);
                bool there = u >= T.RooOpen + from && u < T.RooShut;
                transform.position = transform.parent.TransformPoint(there ? at + turn * new Vector3(0f, over + .03f, 0f) + Vector3.up * .256f : T.RooHome(roo.Index) + Vector3.down * 20f);
            }
        }

        static PouchDoll rooDollA, rooDollB;
        static double rooFrom = double.NaN;

        static PouchDoll RooDoll(string name, PouchKangaroo roo, float over, float from)
        {
            var go = new GameObject("R1121 " + name);
            go.transform.SetParent(roo.transform.parent, false);
            go.transform.localPosition = T.RooHome(roo.Index) + Vector3.down * 20f;
            go.AddComponent<BoxCollider>().size = new Vector3(.4f, .5f, .4f);
            var d = go.AddComponent<PouchDoll>();
            d.roo = roo;
            d.over = over;
            d.from = from;
            return d;
        }

        static bool RooFilmed(int i) => RooFps > 0f && RooWho == i;

        static void RooDolls()
        {
            rooFrom = ObstacleClock.Now;
            rooDollA = rooDollB = null;
            if (RooFilmed(0)) return;
            rooDollA = RooDoll("doll in kangaroo 1's pouch", RooOf(0), 0f, .35f);
            rooDollB = RooDoll("doll dropping in on it", RooOf(0), .8f, .9f);
        }

        // Real pawns at the other two, one try each time the pouch opens: at kangaroo 2 one runs up and jumps in, or jumps and
        // dives in, or stops at the lip and jumps there, by turns; at kangaroo 3 two of them, the second half a second behind.
        sealed class RooRunner
        {
            public PouchKangaroo roo;
            public string kind;
            public GameObject go;
            public ICharacterDriver driver;
            public ILaunchable one;
            public Rigidbody[] parts;
            public double lands, start, sent = double.NaN, jumped = double.NaN, inAt = double.NaN, letGo = double.NaN;
            public bool dived, rode, set;
            public float off, shake, into, intoSack, wasOff;
            public string intoWhat = "", intoSackWhat = "", said = "", way = "";
            public double wayAt = double.NegativeInfinity;
        }

        static readonly List<RooRunner> rooRunners = new List<RooRunner>();
        static readonly List<string> rooRides = new List<string>();
        static int rooTries, rooIn, rooSet, rooBoth, rooUnder, rooUnderOut;
        static readonly HashSet<double> rooRode = new HashSet<double>();      // the landings somebody rode after
        static float rooInto, rooIntoSack, rooOff;
        static readonly int[] rooWindow = { -1, -1, -1 };

        static void RooRuns()
        {
            float ready = T.RooCycle - .8f;
            for (int i = 1; i < 3; i++)
            {
                if (RooFilmed(i)) continue;
                var roo = RooOf(i);
                double now = roo.Clock;
                float u = T.RooPhase(i, now);
                int window = (int)Math.Round((now - u - rooFrom) / T.RooCycle) + 1;
                if (u > ready && window != rooWindow[i])
                {
                    rooWindow[i] = window;
                    double lands = now - u + T.RooCycle;
                    if (i == 1) RooRun(roo, new[] { "near", "dive", "under", "gone", "walk" }[window % 5], 0f, lands, .15);
                    else
                    {
                        RooRun(roo, "first", -.35f, lands, .15);
                        RooRun(roo, "second", .45f, lands, .65);
                    }
                }
            }
            for (int n = rooRunners.Count - 1; n >= 0; n--)
                if (RooRunStep(rooRunners[n])) { RooRunEnd(rooRunners[n]); rooRunners.RemoveAt(n); }
        }

        static Vector3 RooFront(int i) => Quaternion.Euler(0f, KangarooTable.Stances[i][1].Yaw, 0f) * Vector3.forward;

        static void RooRun(PouchKangaroo roo, string kind, float side, double lands, double after)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(RealPawnPath);
            if (prefab == null) return;
            var q = Quaternion.Euler(0f, KangarooTable.Stances[roo.Index][1].Yaw, 0f);
            Vector3 at = T.RooHome(roo.Index) + q * new Vector3(side, .05f, kind == "under" ? .85f : 3.9f);
            var r = new RooRunner { roo = roo, kind = kind, lands = lands, start = lands + after };
            r.go = Object.Instantiate(prefab, zoo.TransformPoint(at), zoo.rotation * q * Quaternion.Euler(0f, 180f, 0f));
            r.go.name = "R1121 real pawn at kangaroo " + (roo.Index + 1) + " (" + kind + ")";
            r.driver = r.go.GetComponentInChildren<ICharacterDriver>();
            r.one = r.driver as ILaunchable ?? r.go.GetComponentInChildren<ILaunchable>();
            if (r.driver is ITeamAssignable member) member.AssignTeam(kind == "second" ? 1 : 0);
            r.driver?.SetCommand(default);
            r.parts = r.go.GetComponentsInChildren<Rigidbody>();
            rooRunners.Add(r);
        }

        // One frame of a runner: true when it is over.
        static bool RooRunStep(RooRunner r)
        {
            if (r.driver == null || r.one == null) return true;
            var roo = r.roo;
            double now = roo.Clock;
            if (now < r.start) { r.driver.SetCommand(default); return false; }
            roo.PouchAt(now, out Vector3 seat, out _);
            Vector3 feet = zoo.InverseTransformPoint(r.one.LaunchFrom), way = seat - feet;
            float up = feet.y - seat.y;
            way.y = 0f;
            bool mine = ReferenceEquals(roo.Rider, r.one);
            if (mine && double.IsNaN(r.inAt))
            {
                r.inAt = now;
                r.said += "in at " + F(T.RooPhase(roo.Index, now));
            }
            if (mine && roo.Hung)
            {
                if (!r.rode) r.said += ", carried from " + F(T.RooPhase(roo.Index, now));
                float d = roo.Off;
                r.off = Mathf.Max(r.off, d);
                if (r.rode) r.shake = Mathf.Max(r.shake, Mathf.Abs(d - r.wasOff));
                r.wasOff = d;
                r.rode = true;
                RooSkin(r);
            }
            else if (r.rode && double.IsNaN(r.letGo))
            {
                r.letGo = now;
                r.said += ", let go at " + F(T.RooPhase(roo.Index, now)) + " at " + feet.ToString("0.00") + " (" + F((feet - T.RooDrop(roo.Index)).magnitude) + " m from where it is meant to)";
            }
            // "under": standing on the ground just where its pouch comes down. Not in it, and out of its way a second later.
            if (r.kind == "under")
            {
                r.driver.SetCommand(default);
                if (now - r.start < 1.6) return false;
                r.set = !mine && !r.rode && way.magnitude > 1f && Mathf.Abs(feet.y - T.L1) < .25f;
                r.said += (mine || !double.IsNaN(r.inAt) ? ", taken for a rider" : "shoved out") + ", " + F(way.magnitude) + " m from the seat 1.6 s later";
                return true;
            }
            if (double.IsNaN(r.inAt) && now - r.start > T.RooShut + .4) return true;       // did not get in
            // "gone": taken away in the middle of the hop, as a skill or a checkpoint would; it is to be left alone there.
            if (r.kind == "gone" && r.rode && double.IsNaN(r.sent) && T.RooPhase(roo.Index, now) > 4f)
            {
                r.sent = now;
                r.driver.Teleport(zoo.TransformPoint(T.RooHome(roo.Index) + RooFront(roo.Index) * 3.9f), zoo.rotation);
                r.driver.SetCommand(default);
                return false;
            }
            if (!double.IsNaN(r.sent))
            {
                r.driver.SetCommand(default);
                if (now - r.sent < .8) return false;
                float moved = (feet - T.RooHome(roo.Index) - RooFront(roo.Index) * 3.9f).magnitude;
                r.set = !mine && moved < .4f;
                r.said += ", taken away in the air: " + (mine ? "still held" : "let go") + ", " + F(moved) + " m from where it was put .8 s later";
                return true;
            }
            var c = new CharacterCommand();
            // (its way there, for one who does not get in: into the cycle, m from the seat, m over it)
            if (double.IsNaN(r.inAt) && now - r.start < T.RooShut && now - r.wayAt > .12)
            {
                r.wayAt = now;
                r.way += " " + F(T.RooPhase(roo.Index, now)) + "/" + F(way.magnitude) + "/" + F(up) + (double.IsNaN(r.jumped) ? "" : "j");
            }
            if (double.IsNaN(r.inAt) && now - r.start < T.RooShut)
            {
                float lip = way.magnitude - KangarooPouchShape.RimAt(0f).z - KangarooPouchShape.RimR, leapAt = r.kind == "dive" ? 1.5f : r.kind == "near" ? .35f : 1.4f;
                Vector3 go = zoo.TransformDirection(way.normalized);
                if (double.IsNaN(r.jumped))
                {
                    c.Move = go;
                    if (lip < leapAt) { c.Jump = true; r.jumped = now; }
                }
                else if (r.kind == "dive" && !r.dived && now - r.jumped > .18) { c.Move = go; c.Shove = c.ShoveHeld = true; r.dived = true; }
                else if (way.magnitude > .6f && up < .05f && now - r.jumped > 1.0) r.jumped = double.NaN;      // fell short: once more, from where it stands
                else if (way.magnitude > .25f && up > -.3f) c.Move = go * Mathf.Clamp01(way.magnitude);
            }
            r.driver.SetCommand(c);
            if (!double.IsNaN(r.letGo) && now - r.letGo > 1.2)
            {
                float tall = r.driver.FollowTarget != null ? r.driver.FollowTarget.up.y : 1f;
                r.set = Mathf.Abs(feet.y - T.L2) < .25f && tall > .8f;
                r.said += ", 1.2 s later at " + feet.ToString("0.00") + (r.set ? " on its feet" : " not standing (up " + F(tall) + ")");
                return true;
            }
            return now - r.start > T.RooCycle + .9;
        }

        static void RooRunEnd(RooRunner r)
        {
            if (r.kind == "under")
            {
                rooUnder++;
                if (r.set) rooUnderOut++;
            }
            else if (r.kind != "second") rooTries++;         // (two together: one ride)
            if (r.rode)
            {
                rooIn++;
                if (!rooRode.Add(r.roo.Index + r.lands)) rooBoth++;
                if (r.set) rooSet++;
                rooInto = Mathf.Max(rooInto, r.into);
                rooIntoSack = Mathf.Max(rooIntoSack, r.intoSack);
                rooOff = Mathf.Max(rooOff, r.off);
            }
            rooRides.Add("kangaroo " + (r.roo.Index + 1) + " " + r.kind + ": " + (r.rode ? r.said : (r.said == "" ? "never in it" : r.said) + "; its way:" + r.way)
                + (r.rode ? "; at most " + F(r.off) + " m off its course (" + F(r.shake) + " m between two frames), into the body " + F(r.into) + " m (" + r.intoWhat + "), into the sack " + F(r.intoSack) + " m (" + r.intoSackWhat + ")" : ""));
            if (r.go != null) Object.Destroy(r.go);
        }

        static readonly Dictionary<PouchKangaroo, SkinnedMeshRenderer> rooSkins = new Dictionary<PouchKangaroo, SkinnedMeshRenderer>();
        static readonly Dictionary<Mesh, bool[]> rooSacks = new Dictionary<Mesh, bool[]>();
        static Mesh rooBake;
        static readonly List<Vector3> rooV = new List<Vector3>(), rooN = new List<Vector3>();

        static SkinnedMeshRenderer RooSkinOf(PouchKangaroo roo)
        {
            if (rooSkins.TryGetValue(roo, out var skin) && skin != null) return skin;
            skin = null;
            foreach (var s in roo.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                if (s.sharedMesh != null && (skin == null || s.sharedMesh.vertexCount > skin.sharedMesh.vertexCount)) skin = s;
            return rooSkins[roo] = skin;
        }

        // Which of the skin's points are the pouch's.
        static bool[] RooSack(SkinnedMeshRenderer skin)
        {
            var mesh = skin.sharedMesh;
            if (rooSacks.TryGetValue(mesh, out var sack)) return sack;
            var w = mesh.boneWeights;
            var bones = skin.bones;
            sack = new bool[w.Length];
            float P(int b, float k) => b < bones.Length && bones[b] != null && bones[b].name.StartsWith("pouch", StringComparison.Ordinal) ? k : 0f;
            for (int n = 0; n < w.Length; n++)
                sack[n] = P(w[n].boneIndex0, w[n].weight0) + P(w[n].boneIndex1, w[n].weight1) + P(w[n].boneIndex2, w[n].weight2) + P(w[n].boneIndex3, w[n].weight3) > .5f;
            return rooSacks[mesh] = sack;
        }

        static Matrix4x4 RooBake(SkinnedMeshRenderer skin)
        {
            if (rooBake == null) rooBake = new Mesh { hideFlags = HideFlags.DontSave };
            skin.BakeMesh(rooBake, true);
            rooBake.GetVertices(rooV);
            rooBake.GetNormals(rooN);
            return skin.transform.localToWorldMatrix;
        }

        // How deep the drawn kangaroo's skin is in the rider's own parts: every point of it inside one of their colliders,
        // from the collider's surface on the way out from its middle.
        static void RooSkin(RooRunner r)
        {
            var skin = RooSkinOf(r.roo);
            if (skin == null) return;
            var sack = RooSack(skin);
            var world = RooBake(skin);
            var near = new List<(Vector3 at, bool sack)>();
            Vector3 middle = r.driver.FollowTarget != null ? r.driver.FollowTarget.position : r.one.LaunchFrom;
            for (int n = 0; n < rooV.Count; n++)
            {
                Vector3 p = world.MultiplyPoint3x4(rooV[n]);
                if ((p - middle).sqrMagnitude < 1.4f) near.Add((p, sack[n]));
            }
            string at = " at " + F(T.RooPhase(r.roo.Index, r.roo.Clock));
            foreach (var part in r.parts)
            {
                if (part == null) continue;
                // (as drawn: the body is drawn between two physics steps, its colliders are at the last one - 0.2 m apart in a hop)
                Quaternion ahead = part.rotation * Quaternion.Inverse(part.transform.rotation);
                Vector3 from = part.transform.position, to = part.position;
                foreach (var c in part.GetComponents<Collider>())
                {
                    if (c == null || !c.enabled || c.isTrigger || c is MeshCollider m && !m.convex) continue;
                    var box = c.bounds;
                    foreach (var v in near)
                    {
                        Vector3 p = to + ahead * (v.at - from);
                        if (!box.Contains(p) || (c.ClosestPoint(p) - p).sqrMagnitude > 1e-8f) continue;
                        Vector3 way = p - box.center;
                        way = way.sqrMagnitude > 1e-8f ? way.normalized : Vector3.up;
                        if (!c.Raycast(new Ray(box.center + way * 3f, -way), out var hit, 3f)) continue;
                        float deep = (hit.point - p).magnitude;
                        if (!v.sack && deep > r.into) { r.into = deep; r.intoWhat = part.name + at; }
                        if (v.sack && deep > r.intoSack) { r.intoSack = deep; r.intoSackWhat = part.name + at; }
                    }
                }
            }
        }

        // The judged pouch against the drawn one: rays from the middle of the pouch out to its lining, and from outside in to
        // its wall (where no body is behind it). + : the judged surface is nearer the ray's start than the drawn.
        // (every .1 s of its wait; the moments its mouth opens, as it lands, and shuts, as it sets off, by themselves: the judged one is held open, the lip of the clip is .128 m short of that at .05 s)
        static string rooFitEmpty, rooFitRidden;
        static float rooFitWorst, rooFitLandWorst, rooFitWaitWorst, rooFitLag, rooFitStep;
        static string rooFitWhere;
        static readonly SortedDictionary<int, string> rooFitOver = new SortedDictionary<int, string>();

        static string RooFit(PouchKangaroo roo)
        {
            var skin = RooSkinOf(roo);
            if (skin == null || roo.Pouch == null) return null;
            var sack = RooSack(skin);
            var inverse = RooBake(skin).inverse;
            var tris = skin.sharedMesh.triangles;
            var body = roo.Pouch.GetComponent<Rigidbody>();
            Vector3 World(Vector3 p) => body.position + body.rotation * p;

            // Each ray is sent in the pouch's own frame, at the judged one where its body is (at the last physics step) and at the drawn
            // one where it is at the moment it is drawn. How far apart the two frames are - up to one step's way - is told by itself.
            double when = roo.Clock;
            var motion = skin.GetComponentInParent<KangarooMotion>();
            if (motion != null) when -= Mathf.DeltaAngle(0f, (T.RooPhase(roo.Index, when) - motion.Phase) * 360f / T.RooCycle) * T.RooCycle / 360f;
            roo.PouchAt(when, out Vector3 seat, out Quaternion tilt);
            Vector3 drawnAt = roo.transform.parent.TransformPoint(seat);
            Quaternion drawnTurn = roo.transform.parent.rotation * tilt;
            rooFitStep = Time.fixedDeltaTime;
            rooFitLag = Mathf.Max(rooFitLag, (drawnAt - body.position).magnitude);
            var off = new List<(float d, string what)>();
            float worst = 0f;
            string aim = "";
            rooFitWhere = "";
            int missed = 0;

            float Drawn(Vector3 from, Vector3 way)
            {
                Vector3 o = inverse.MultiplyPoint3x4(from), v = inverse.MultiplyVector(way);
                float best = float.MaxValue;
                for (int n = 0; n < tris.Length; n += 3)
                {
                    if (!sack[tris[n]] || !sack[tris[n + 1]] || !sack[tris[n + 2]]) continue;
                    Vector3 a = rooV[tris[n]], e1 = rooV[tris[n + 1]] - a, e2 = rooV[tris[n + 2]] - a, h = Vector3.Cross(v, e2);
                    float det = Vector3.Dot(e1, h);
                    if (Mathf.Abs(det) < 1e-9f) continue;
                    Vector3 s = o - a, q = Vector3.Cross(s, e1);
                    float uu = Vector3.Dot(s, h) / det, vv = Vector3.Dot(v, q) / det, t = Vector3.Dot(e2, q) / det;
                    if (uu >= 0f && vv >= 0f && uu + vv <= 1f && t > 1e-4f && t < best) best = t;
                }
                return best;
            }

            float Judged(Vector3 from, Vector3 way)
            {
                float best = float.MaxValue;
                foreach (var c in roo.Pouch.Parts)
                    if (c != null && c.Raycast(new Ray(from, way), out var hit, 4f)) best = Mathf.Min(best, hit.distance);
                return best;
            }

            // (`drawn` given: what the judged one is held against there instead. `thick`: the nearest over that much height - one ray
            // that skims the round top of the rim meets it far in, for two centimetres of bob)
            float Ray(Vector3 from, Vector3 to, string what, float drawn = -1f, float thick = 0f)
            {
                Vector3 a = World(from), way = (World(to) - a).normalized;
                Vector3 b = drawnAt + drawnTurn * from, along = drawnTurn * (to - from).normalized;
                float d = drawn >= 0f ? drawn : Drawn(b, along), j = Judged(a, way);
                for (int n = 1; thick > 0f && n <= 2; n++)
                {
                    Vector3 low = Vector3.down * (thick * n * .5f);
                    d = Mathf.Min(d, Drawn(b + drawnTurn * low, along));
                    j = Mathf.Min(j, Judged(a + body.rotation * low, way));
                }
                if (d > 3f && j > 3f) return d;
                if (d > 3f || j > 3f) { missed++; return d; }
                off.Add((d - j, what));
                if (Mathf.Abs(d - j) > Mathf.Abs(worst)) { worst = d - j; rooFitWhere = (worst > 0f ? "+" : "") + F(worst) + " " + what + " " + aim; }
                return d;
            }

            var middle = new Vector3(0f, .3f, KangarooPouchShape.Middle);
            for (int k = 0; k < 24; k++)
            {
                float phi = k * 15f * Mathf.Deg2Rad, rim = KangarooPouchShape.RimAt(phi).y + roo.SagAt(roo.Clock) * (1f - PouchKangaroo.HipsShare);
                Vector3 way = new Vector3(Mathf.Sin(phi), 0f, Mathf.Cos(phi));
                aim = Mathf.DeltaAngle(0f, k * 15f).ToString("0") + " deg";
                foreach (float deg in new[] { -80f, -65f, -50f, -35f, -20f, -5f })
                    Ray(middle, middle + way * Mathf.Cos(deg * Mathf.Deg2Rad) + Vector3.up * Mathf.Sin(deg * Mathf.Deg2Rad), deg < -45f ? "floor" : "wall inside");
                if (Mathf.Abs(Mathf.DeltaAngle(0f, k * 15f)) > 70f) continue;
                // (outside it is judged straight down from the drawn rim, not in under it)
                float edge = Ray(way * 1.6f + Vector3.up * rim, Vector3.up * rim, "rim outside", -1f, .06f);
                Ray(way * 1.6f + Vector3.up * .15f, Vector3.up * .15f, "below the rim", edge);
                Ray(way * 1.6f, Vector3.zero, "below the rim", edge);
            }
            if (off.Count == 0) return "no ray met both";
            var said = new List<string>();
            foreach (string what in new[] { "floor", "wall inside", "rim outside", "below the rim" })
            {
                float sum = 0f, most = 0f, least = 0f;
                int n = 0;
                foreach (var o in off)
                    if (o.what == what) { n++; sum += Mathf.Abs(o.d); most = Mathf.Max(most, o.d); least = Mathf.Min(least, o.d); }
                if (n == 0) continue;
                said.Add(what + " " + F(sum / n) + " m on average (" + F(least) + " .. +" + F(most) + ")");
                rooFitWorst = Mathf.Max(rooFitWorst, Mathf.Max(most, -least));
            }
            return string.Join(", ", said) + "; " + off.Count + " rays, " + missed + " met only one of them; sag " + F(roo.SagAt(roo.Clock)) + " m";
        }

        static void RooSample()
        {
            RooFilms();
            if (placed == null || zoo == null || double.IsNaN(rooFrom)) return;
            RooRuns();
            for (int i = 0; i < 3; i++)
            {
                var roo = RooOf(i);
                float u = T.RooPhase(i, roo.Clock);
                bool empty = roo.Rider == null && roo.SagAt(roo.Clock) == 0f;
                int slot = i * 100 + Mathf.FloorToInt(u * 10f);
                if (u > T.RooOpen && u < T.RooShut && empty && !rooFitOver.ContainsKey(slot))
                {
                    float kept = rooFitWorst;
                    rooFitWorst = 0f;
                    RooFit(roo);
                    if (u > .2f && u < T.RooShut - .08f) rooFitWaitWorst = Mathf.Max(rooFitWaitWorst, rooFitWorst);
                    else rooFitLandWorst = Mathf.Max(rooFitLandWorst, rooFitWorst);
                    rooFitWorst = kept;
                    rooFitOver[slot] = "kangaroo " + (i + 1) + " at " + F(u) + ": " + rooFitWhere;
                }
                if (rooFitEmpty == null && u > 1.05f && u < 2f && empty) rooFitEmpty = RooFit(roo);
                if (rooFitRidden == null && u > 1.6f && u < 2.2f && roo.Rider != null && roo.SagAt(roo.Clock) > .09f) rooFitRidden = RooFit(roo);
            }
        }

        static void RooJudge()
        {
            double now = ObstacleClock.Now;
            if (rooDollA != null)
            {
                var roo = RooOf(0);
                int leaps = 0, pours = 0;
                float end = T.RooPourAt(0) + T.RooRoll;
                for (double t = rooFrom; t < now; t += .01)
                {
                    float a = T.RooPhase(0, t), b = T.RooPhase(0, t + .01);
                    if (a < T.RooShut && b >= T.RooShut) leaps++;
                    if (a < end && b >= end) pours++;
                }
                float wide = 0f;
                foreach (var d in rooDollA.Drops) wide = Mathf.Max(wide, (d - T.RooDrop(0)).magnitude);
                Check("P14 kangaroo 1 carries whoever is in its pouch over the ha-ha each time and sets them on their feet on the north-east tier",
                      leaps >= 2 && rooDollA.Drops.Count >= leaps - 1 && rooDollA.Drops.Count >= pours - 1 && roo.Lost == 0 && wide < .3f && rooDollA.Hits.Count == 0,
                      leaps + " leaps, " + roo.Carried + " carried, " + roo.Poured + " set down, " + roo.Lost + " lost; at most " + F(wide) + " m from where they are meant to stand; asked to be somewhere in " + rooDollA.Asked
                          + " steps, its speed changed by at most " + F(rooDollA.Jolt) + " m/s from one to the next");
                float gap = float.MaxValue;
                for (int n = 1; n < rooDollB.Hits.Count; n++) gap = Mathf.Min(gap, (float)(rooDollB.Hits[n] - rooDollB.Hits[n - 1]));
                Check("P15 a full pouch bounces the second one off (dropped, pushed back toward the east tier), at most once a second",
                      rooDollB.Hits.Count >= leaps && roo.Bounced >= rooDollB.Hits.Count && gap >= .95f, rooDollB.Hits.Count + " hits, " + roo.Bounced + " bounces, " + F(gap) + " s apart at least");
            }
            else Log("      (P14, P15: kangaroo 1 is filmed in this run, its dolls are away)");
            foreach (string ride in rooRides) Log("      " + ride);
            var last = RooOf(2);
            if (rooTries > 0)
            {
                Check("P14b real pawns get into the drawn pouch, are carried and stand on the north-east tier afterwards", rooIn == rooTries && rooSet == rooTries,
                      rooTries + " tries, " + rooIn + " carried, " + rooSet + " on their feet");
                if (rooUnder > 0) Check("P15c whoever stands where a kangaroo comes down is shoved out ahead of it, not taken for its rider", rooUnderOut == rooUnder, rooUnderOut + " of " + rooUnder);
                Check("P14c a carried pawn stays with the pouch and out of the drawn kangaroo", rooOff < .45f && rooInto < .12f && rooIntoSack < .12f,
                      "at most " + F(rooOff) + " m off the course, " + F(rooInto) + " m into the body, " + F(rooIntoSack) + " m into the sack");
                if (!RooFilmed(2)) Check("P15b of two real pawns together one rides, the other is bounced or stays outside", last.Carried >= 1 && last.Lost == 0 && rooBoth == 0, rooBoth + " times both; " + "kangaroo 3: " + last.Carried + " carried, " + last.Bounced + " bounced, " + last.Lost + " lost");
            }
            foreach (string fit in rooFitOver.Values) Log("        the judged pouch, " + fit);
            Check("P14d the judged pouch lies on the drawn one, empty and sagged", rooFitEmpty != null && rooFitRidden != null && rooFitOver.Count >= 40 && rooFitWorst < .09f && rooFitWaitWorst < .12f && rooFitLandWorst < .185f && rooFitLag < 10f * rooFitStep + .02f,
                  "at most " + F(rooFitWaitWorst) + " m off over the wait, its stamping too (" + rooFitOver.Count + " times), " + F(rooFitLandWorst) + " m while its mouth opens (.15 s) and shuts (.06 s); its body at most " + F(rooFitLag) + " m behind the drawn one, a physics step's way (" + F(rooFitStep) + " s) as it lands or stamps; sitting still, empty: " + (rooFitEmpty ?? "not seen") + "; ridden: " + (rooFitRidden ?? "not seen"));
        }

        static GameObject RooPawnIn(PouchKangaroo roo, string name)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(RealPawnPath);
            if (prefab == null) return null;
            var go = Object.Instantiate(prefab, roo.transform.TransformPoint(new Vector3(0f, .75f, .85f)), roo.transform.rotation);
            go.name = name;
            var driver = go.GetComponentInChildren<ICharacterDriver>();
            if (driver is ITeamAssignable member) member.AssignTeam(0);
            driver?.SetCommand(default);
            return go;
        }

        static void RooFilms()
        {
            if (RooFps <= 0f || placed == null || zoo == null) return;
            var roo = RooOf(RooWho);
            if (roo == null) return;
            double now = roo.Clock, u = T.RooPhase(roo.Index, now);
            if (double.IsNaN(rooFilmFrom))
            {
                if (rooFilmMaxDelta < 0f)
                {
                    rooFilmMaxDelta = Time.maximumDeltaTime;
                    Time.maximumDeltaTime = 1f / 60f;
                }
                if (u > .2) return;
                rooFilmFrom = rooFilmNext = now - u;
                foreach (var old in Directory.GetFiles(RoyalMenagerieValidation.Folder, "rm_roo_film_*.jpg")) File.Delete(old);
                rooFilmTo = new RenderTexture(RooFilmW, RooFilmH, 24, RenderTextureFormat.ARGB32);
                rooFilmTo.Create();
                rooFilmOne = new Texture2D(RooFilmW, RooFilmH, TextureFormat.RGB24, false);
                rooFilmCam = new GameObject("Kangaroo film camera").AddComponent<Camera>();
                rooFilmCam.enabled = false;
            }
            if (rooFilmTo == null) return;
            if (now - rooFilmFrom > 2.0 * T.RooCycle + .05) { RooFilmDone(); return; }
            if (rooFilmPawn == null && now - rooFilmFrom > .8) rooFilmPawn = RooPawnIn(roo, "R1121 film pawn");
            if (now < rooFilmNext) return;
            rooFilmNext = Math.Max(rooFilmNext, now - 1.0 / RooFps) + 1.0 / RooFps;
            int i = roo.Index;
            Transform r = roo.transform;
            Vector3 home = T.RooHome(i), land = T.RooLand(i), middle = (home + land) * .5f;
            for (int v = 0; v < RooViews.Length; v++)
            {
                Vector3 eye, look;
                float fov = 50f;
                if (v == 0) { eye = T.P(T.RooB + 13f, T.RooR[i] - 2.2f, T.L1 + 2.2f); look = home + V(0f, 1.6f, 0f); fov = 48f; }
                else if (v == 1)
                {
                    eye = zoo.InverseTransformPoint(r.TransformPoint(new Vector3(0f, 1.35f, .95f)));
                    look = zoo.InverseTransformPoint(r.TransformPoint(new Vector3(0f, .75f, 3f)));
                    fov = 80f;
                }
                else if (v == 2) { eye = T.P(T.RooLandB - 11f, T.RooR[i] - 3f, T.L2 + 2.2f); look = land + V(0f, 1.6f, 0f); fov = 52f; }
                else { eye = T.P(56f, T.RooR[i] - 15f, 10f); look = middle + V(0f, 2.6f, 0f); fov = 56f; }
                rooFilmCam.transform.position = zoo.TransformPoint(eye);
                rooFilmCam.transform.rotation = Quaternion.LookRotation(zoo.TransformPoint(look) - rooFilmCam.transform.position, Vector3.up);
                rooFilmCam.fieldOfView = fov;
                rooFilmCam.nearClipPlane = .05f;
                rooFilmCam.aspect = (float)RooFilmW / RooFilmH;
                var before = RenderTexture.active;
                var request = new RenderPipeline.StandardRequest { destination = rooFilmTo };
                if (GraphicsSettings.currentRenderPipeline != null && RenderPipeline.SupportsRenderRequest(rooFilmCam, request)) RenderPipeline.SubmitRenderRequest(rooFilmCam, request);
                else { rooFilmCam.targetTexture = rooFilmTo; rooFilmCam.Render(); rooFilmCam.targetTexture = null; }
                RenderTexture.active = rooFilmTo;
                rooFilmOne.ReadPixels(new Rect(0f, 0f, RooFilmW, RooFilmH), 0, 0);
                RenderTexture.active = before;
                rooFilm[v].Add(rooFilmOne.EncodeToJPG(86));
            }
            var hips = rooFilmPawn == null ? null : rooFilmPawn.GetComponentInChildren<ICharacterDriver>()?.FollowTarget;
            rooFilmNotes.Add("phase " + F(u) + (now - rooFilmFrom < T.RooCycle ? " (ridden)" : " (empty)") + ", at " + zoo.InverseTransformPoint(r.position).ToString("0.00") + " yaw " + F(r.localEulerAngles.y)
                + (hips == null ? "" : ", the pawn's hips in its frame " + r.InverseTransformPoint(hips.position).ToString("0.00")));
        }

        static void RooFilmDone()
        {
            if (rooFilmTo == null) return;
            int per = RooFilmCols * RooFilmRows;
            for (int v = 0; v < RooViews.Length; v++)
                for (int sheet = 0; sheet * per < rooFilm[v].Count; sheet++)
                {
                    var page = new Texture2D(RooFilmW * RooFilmCols, RooFilmH * RooFilmRows, TextureFormat.RGB24, false);
                    for (int i = 0; i < per && sheet * per + i < rooFilm[v].Count; i++)
                    {
                        rooFilmOne.LoadImage(rooFilm[v][sheet * per + i]);
                        page.SetPixels32(i % RooFilmCols * RooFilmW, (RooFilmRows - 1 - i / RooFilmCols) * RooFilmH, RooFilmW, RooFilmH, rooFilmOne.GetPixels32());
                    }
                    page.Apply();
                    File.WriteAllBytes(Path.Combine(RoyalMenagerieValidation.Folder, "rm_roo_film_" + RooViews[v] + "_" + sheet.ToString("00") + ".jpg"), page.EncodeToJPG(88));
                    Object.DestroyImmediate(page);
                }
            var all = new List<string>();
            for (int i = 0; i < rooFilmNotes.Count; i++) all.Add("sheet " + i / per + " row " + (i / RooFilmCols % RooFilmRows + 1) + " col " + (i % RooFilmCols + 1) + ": " + rooFilmNotes[i]);
            File.WriteAllLines(Path.Combine(RoyalMenagerieValidation.Folder, "roo_film.txt"), all);
            Log("      kangaroo " + RooWho + "'s film: rm_roo_film_*.jpg, " + rooFilmNotes.Count + " pictures a view, " + F(1f / RooFps) + " s apart (roo_film.txt)");
            foreach (var view in rooFilm) view.Clear();
            rooFilmNotes.Clear();
            Object.DestroyImmediate(rooFilmCam.gameObject);
            Object.DestroyImmediate(rooFilmOne);
            rooFilmTo.Release();
            Object.DestroyImmediate(rooFilmTo);
            rooFilmTo = null;
            Time.maximumDeltaTime = rooFilmMaxDelta;
        }
    }
}
