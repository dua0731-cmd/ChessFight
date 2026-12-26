using System;
using System.Collections.Generic;
using System.Globalization;
using ChessFight.Gameplay;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;
using T = ChessFight.PawnRush.RoyalMenagerieTimes;

namespace ChessFight.PawnRush.Editor
{
    // RoyalMenageriePlayCheck: the giraffes (P39; R1121, 12-25: made again, the user: "얼굴 부분에 콜라이더 판정이 없음 … 목
    // 90도로 꺾이는 게 별로임"). Each giraffe at five places of its cycle - biting, lowered, half way up, up, half way down: its
    // skin worked out by hand (bone x bind pose) against its solid parts where they are drawn: the walked line from the rump
    // to the nose off the skin; the drawn head's points outside its solid parts and the solid parts out past the drawn head;
    // rays at the head from all round, the physics' answer against the skin's. A run with RM_GIR_REALPAWN=1 sends real pawns
    // over them all the while (the way: the tier, the step, the back, the neck, the face, the sand).
    public static partial class RoyalMenageriePlayCheck
    {
        static readonly (float at, string name)[] GirPlaces = { (.62f, "bite"), (3.45f, "lowered"), (5.0f, "rising"), (7.3f, "up"), (10.2f, "coming down") };

        sealed class GirMeasure
        {
            public string where;
            public float over, under;            // the walked line's skin above / below the solid top (m, the most)
            public float faceOver, faceUnder;    // the same on the head
            public float headOut, headOut95, headPast;
            public int rays, raysOff;
            public float rayMost;
        }
        static readonly Dictionary<string, GirMeasure> girMeasured = new Dictionary<string, GirMeasure>();
        // The ears at rest, base and tip, in the model's own frame (rm_giraffe_model.py's rig.json).
        static readonly (Vector3 at, Vector3 tip)[] GirEars =
            { (new Vector3(-.508f, 9.175f, 2.576f), new Vector3(-1.202f, 9.574f, 1.940f)), (new Vector3(.517f, 9.361f, 2.464f), new Vector3(1.347f, 9.644f, 2.470f)) };
        static readonly HashSet<string> girShots = new HashSet<string>();
        static readonly List<string> girBad = new List<string>();

        // A run that films the giraffe or sends pawns over it goes on for as long as that takes (RM_GIR_WATCH: so many seconds).
        static double GirWatch => double.TryParse(Environment.GetEnvironmentVariable("RM_GIR_WATCH"), NumberStyles.Float, CultureInfo.InvariantCulture, out double s) ? s
            : Environment.GetEnvironmentVariable("RM_GIR_REALPAWN") == "1" ? 36.0 : string.IsNullOrEmpty(Environment.GetEnvironmentVariable("RM_GIR_FILM")) ? 0.0 : 26.0;

        static void GiraffeSample()
        {
            if (steps <= 1) GiraffeClear();
            if (placed == null || zoo == null) return;
            foreach (var gm in placed.GetComponentsInChildren<GiraffeMotion>())
            {
                if (!gm.Live) continue;
                foreach (var (at, name) in GirPlaces)
                {
                    string key = gm.Index + " " + name;
                    if (gm.Phase < at || gm.Phase > at + .12f || girMeasured.ContainsKey(key)) continue;
                    girMeasured[key] = GiraffeMeasure(gm, name);
                }
                foreach (var (at, name) in GirPlaces)
                {
                    string key = "shot " + gm.Index + " " + name;
                    if (gm.Phase < at || gm.Phase > at + .12f || !girShots.Add(key)) continue;
                    string file = "rm_play_gir" + gm.Index + "_" + name.Replace(' ', '_');
                    var cam = new GameObject("Giraffe camera").AddComponent<Camera>();
                    try
                    {
                        PlayShot(cam, file + "_side", T.GirPlace(gm.Index, new Vector3(gm.Index == 0 ? 10.5f : -10.5f, 7f, 2f)), T.GirPlace(gm.Index, new Vector3(0f, 5.9f, 2f)), 56f);
                        if (gm.Index == 0)
                        {
                            Vector3 h = zoo.InverseTransformPoint(gm.Head.position);
                            PlayShot(cam, file + "_face", h + T.GirTurn(0) * new Vector3(2.6f, .9f, 3.2f), h + T.GirTurn(0) * new Vector3(0f, 0f, .7f), 50f);
                        }
                    }
                    finally { Object.Destroy(cam.gameObject); }
                }
            }
            if (Environment.GetEnvironmentVariable("RM_GIR_REALPAWN") == "1") GiraffeWalkers();
        }

        // The skin's triangles hit by the line p + n s: the highest s within `reach`, or NaN.
        static float SkinOver(Vector3[] vs, int[] tris, Vector3 p, Vector3 n, float reach)
        {
            float best = float.NegativeInfinity;
            for (int t = 0; t < tris.Length; t += 3)
            {
                Vector3 a = vs[tris[t]];
                if ((a - p).sqrMagnitude > 2.2f) continue;
                Vector3 e1 = vs[tris[t + 1]] - a, e2 = vs[tris[t + 2]] - a, q = Vector3.Cross(n, e2);
                float det = Vector3.Dot(e1, q);
                if (Mathf.Abs(det) < 1e-9f) continue;
                Vector3 o = p - a;
                float u = Vector3.Dot(o, q) / det;
                if (u < 0f || u > 1f) continue;
                Vector3 r = Vector3.Cross(o, e1);
                float v = Vector3.Dot(n, r) / det;
                if (v < 0f || u + v > 1f) continue;
                float s = Vector3.Dot(e2, r) / det;
                if (Mathf.Abs(s) <= reach) best = Mathf.Max(best, s);
            }
            return float.IsNegativeInfinity(best) ? float.NaN : best;
        }

        static GirMeasure GiraffeMeasure(GiraffeMotion gm, string where)
        {
            var got = new GirMeasure { where = where };
            var skin = MenagerieRestFull(gm);
            if (skin == null) return got;
            var baked = new Mesh();
            skin.BakeMesh(baked);                    // its scale taken out below, as the elephants' check reads it
            Vector3 lossy = skin.transform.lossyScale;
            var frame = skin.transform.localToWorldMatrix * Matrix4x4.Scale(new Vector3(1f / lossy.x, 1f / lossy.y, 1f / lossy.z));
            var vs = baked.vertices;
            var tris = baked.triangles;
            Object.Destroy(baked);
            for (int v = 0; v < vs.Length; v++) vs[v] = frame.MultiplyPoint3x4(vs[v]);

            // which of them are the head's: carried back by the head's bone to where they lie at rest (its own frame: x right, y up,
            // z ahead), in front of the throat and the nape, above the lips' line (the jaw opens), not on an ear (they have no solid
            // part: thin, and they flick; what lies on a horn's solid part is no ear)
            var hornFaces = new List<List<Plane>>();
            foreach (var part in T.GirParts)
            {
                if (part.Name != "horn") continue;
                var planes = new List<Plane>();
                for (int t = 0; t < part.Tris.Length; t += 3) planes.Add(new Plane(part.Points[part.Tris[t]], part.Points[part.Tris[t + 1]], part.Points[part.Tris[t + 2]]));
                hornFaces.Add(planes);
            }
            bool OnHorn(Vector3 r)
            {
                foreach (var planes in hornFaces)
                {
                    float most = float.NegativeInfinity;
                    foreach (var plane in planes) most = Mathf.Max(most, plane.GetDistanceToPoint(r));
                    if (most < .04f) return true;
                }
                return false;
            }
            var onEar = new bool[vs.Length];
            var parts = new Dictionary<int, Transform>();
            foreach (var p in placed.GetComponentsInChildren<GiraffePart>()) if (p.Index == gm.Index) parts[p.Bone] = p.transform;
            var ofHead = new List<int>();
            for (int v = 0; v < vs.Length; v++)
            {
                Vector3 r = parts[T.GirHead].InverseTransformPoint(vs[v]) + T.GirRest[T.GirHead];
                foreach (var (at, tip) in GirEars) onEar[v] |= Vector3.Dot(r - at, (tip - at).normalized) > -.02f && (r - at).magnitude < (tip - at).magnitude + .2f;
                if (onEar[v] && OnHorn(r)) onEar[v] = false;
                if (onEar[v]) continue;
                if (r.y < 8f || r.y > 11f || r.z > 4.2f || Mathf.Abs(r.x) > 1.6f) continue;
                if (r.z < Mathf.LerpUnclamped(2.44f, 1.72f, (r.y - 8.3f) / 1.2f) + .12f) continue;
                if (r.y < Mathf.LerpUnclamped(8.44f, 8.36f, (r.z - 3.45f) / .5f) + (r.z < 3.45f ? .24f * (3.45f - r.z) : 0f) + .03f) continue;
                ofHead.Add(v);
            }

            // --- the walked line: along each straight piece, by the part it lies on, up the piece's own way
            var held = T.GirHeld;
            void Probe(int bone, Vector2 a, Vector2 b, float t, ref float over, ref float under, string on)
            {
                Vector3 own = new Vector3(0f, Mathf.Lerp(a.y, b.y, t), Mathf.Lerp(a.x, b.x, t)), up = new Vector3(0f, b.x - a.x, a.y - b.y).normalized;
                Vector3 p, n;
                if (bone < 0) { p = gm.Stand.TransformPoint(own); n = gm.Stand.TransformDirection(up); }
                else
                {
                    Quaternion back = Quaternion.Inverse(held.Turn[bone]);
                    p = parts[bone].TransformPoint(back * (own - held.At[bone]));
                    n = parts[bone].TransformDirection(back * up);
                }
                float s = SkinOver(vs, tris, p, n, .6f);
                if (float.IsNaN(s)) { girBad.Add(gm.Index + " " + where + ": no skin by the walked line " + on + " at " + F(own.z) + " m"); return; }
                over = Mathf.Max(over, s);
                under = Mathf.Max(under, -s);
            }
            var line = T.GirWalk;
            for (int k = 0; k + 1 < line.Length; k++)
                foreach (float t in new[] { .1f, .3f, .5f, .7f, .9f })
                    Probe(T.GirParts[k].Bone, line[k], line[k + 1], t, ref got.over, ref got.under, "(piece " + k + ")");
            var face = T.GirFace;
            for (int k = 1; k + 2 < face.Length; k++) Probe(T.GirHead, face[k], face[k + 1], .5f, ref got.faceOver, ref got.faceUnder, "(the face)");

            // --- the head: its drawn points against the solid parts (the neck's join it at the nape), as planes; the head's solid
            // faces against the drawn points
            var hulls = new List<(List<Plane> planes, List<Vector3> middles, bool head)>();
            foreach (var kv in parts)
            foreach (var filter in kv.Value.GetComponentsInChildren<MeshFilter>())
            {
                var child = filter.transform;
                var hv = filter.sharedMesh.vertices;
                var ht = filter.sharedMesh.triangles;
                var planes = new List<Plane>();
                var middles = new List<Vector3>();
                for (int t = 0; t < ht.Length; t += 3)
                {
                    Vector3 a = child.TransformPoint(hv[ht[t]]), b = child.TransformPoint(hv[ht[t + 1]]), c = child.TransformPoint(hv[ht[t + 2]]);
                    if (Vector3.Cross(b - a, c - a).sqrMagnitude < 1e-10f) continue;
                    planes.Add(new Plane(a, b, c));
                    middles.Add((a + b + c) / 3f);
                }
                hulls.Add((planes, middles, kv.Key == T.GirHead && !child.name.Contains("neck")));      // the step onto the skull is the walked line's (P39a)
            }
            float Outside(Vector3 p)
            {
                float best = float.PositiveInfinity;
                foreach (var (planes, _, _) in hulls)
                {
                    float most = float.NegativeInfinity;
                    foreach (var plane in planes) most = Mathf.Max(most, plane.GetDistanceToPoint(p));
                    best = Mathf.Min(best, most);
                }
                return best;
            }
            var outs = new List<float>();
            foreach (int v in ofHead) outs.Add(Mathf.Max(0f, Outside(vs[v])));
            outs.Sort();
            if (outs.Count > 0) { got.headOut = outs[outs.Count - 1]; got.headOut95 = outs[(int)(outs.Count * .95f)]; }
            for (int h = 0; h < hulls.Count; h++)
                foreach (var m in hulls[h].middles)
                {
                    if (!hulls[h].head) break;
                    bool within = false;             // a face inside another part is no surface
                    for (int o = 0; o < hulls.Count && !within; o++)
                    {
                        if (o == h) continue;
                        float most = float.NegativeInfinity;
                        foreach (var plane in hulls[o].planes) most = Mathf.Max(most, plane.GetDistanceToPoint(m));
                        within = most < .005f;
                    }
                    if (within) continue;
                    float near = SkinNear(m);
                    if (near > .1f && Within(m)) continue;            // the skull's back, in the drawn neck
                    got.headPast = Mathf.Max(got.headPast, near);
                }

            // How far a point is from the drawn skin: from its triangles, not only its points (they lie up to 0.4 m apart).
            float SkinNear(Vector3 p)
            {
                float best = float.PositiveInfinity;
                for (int t = 0; t < tris.Length; t += 3)
                {
                    Vector3 a = vs[tris[t]], b = vs[tris[t + 1]], c = vs[tris[t + 2]];
                    if ((a - p).sqrMagnitude > 1.5f) continue;
                    best = Mathf.Min(best, ToTriangle(p, a, b, c));
                }
                return Mathf.Sqrt(best);
            }
            static float ToTriangle(Vector3 p, Vector3 a, Vector3 b, Vector3 c)
            {
                Vector3 n = Vector3.Cross(b - a, c - a);
                float nn = n.sqrMagnitude;
                if (nn > 1e-12f && Vector3.Dot(Vector3.Cross(b - a, p - a), n) >= 0f && Vector3.Dot(Vector3.Cross(c - b, p - b), n) >= 0f && Vector3.Dot(Vector3.Cross(a - c, p - c), n) >= 0f)
                {
                    float d = Vector3.Dot(p - a, n);
                    return d * d / nn;
                }
                float To(Vector3 u, Vector3 v)
                {
                    Vector3 e = v - u;
                    return (u + e * Mathf.Clamp01(Vector3.Dot(p - u, e) / Mathf.Max(1e-12f, e.sqrMagnitude)) - p).sqrMagnitude;
                }
                return Mathf.Min(To(a, b), Mathf.Min(To(b, c), To(c, a)));
            }

            // Whether a point is inside the drawn skin (the skin crossed an odd number of times on the way out, most of three ways).
            bool Within(Vector3 p)
            {
                int inside = 0;
                foreach (var way in new[] { new Vector3(.31f, .9f, .3f), new Vector3(-.8f, .25f, .55f), new Vector3(.6f, .2f, -.77f) })
                {
                    int crossed = 0;
                    for (int t = 0; t < tris.Length; t += 3)
                    {
                        Vector3 p0 = vs[tris[t]], e1 = vs[tris[t + 1]] - p0, e2 = vs[tris[t + 2]] - p0, q = Vector3.Cross(way, e2);
                        float det = Vector3.Dot(e1, q);
                        if (Mathf.Abs(det) < 1e-9f) continue;
                        Vector3 o = p - p0;
                        float u = Vector3.Dot(o, q) / det;
                        if (u < 0f || u > 1f) continue;
                        Vector3 r = Vector3.Cross(o, e1);
                        float v = Vector3.Dot(way, r) / det;
                        if (v < 0f || u + v > 1f) continue;
                        if (Vector3.Dot(e2, r) / det > 0f) crossed++;
                    }
                    if (crossed % 2 == 1) inside++;
                }
                return inside >= 2;
            }

            // --- the physics' own answer: rays at the head's middle from all round, against the drawn skin along the same rays
            Physics.SyncTransforms();
            Vector3 mid = parts[T.GirHead].TransformPoint(Quaternion.Inverse(held.Turn[T.GirHead]) * (held.Of(T.GirHead, new Vector3(0f, 9.05f, 2.75f)) - held.At[T.GirHead]));
            for (int k = 0; k < 40; k++)
            {
                float y = 1f - 2f * (k + .5f) / 40f, r = Mathf.Sqrt(1f - y * y), a = k * 2.39996f;
                Vector3 dir = gm.Stand.rotation * new Vector3(r * Mathf.Cos(a), y, r * Mathf.Sin(a));
                if (Vector3.Dot(dir, parts[T.GirHead].TransformDirection(Vector3.back)) > .35f && y < .5f) continue;     // where the neck joins it
                bool begun = false;                  // it would set out from inside the neck
                foreach (var c in Physics.OverlapSphere(mid + dir * 2.5f, .05f, ~0, QueryTriggerInteraction.Ignore))
                    begun |= c.GetComponentInParent<GiraffePart>() is GiraffePart gp && gp.Index == gm.Index;
                if (begun || Within(mid + dir * 2.5f)) continue;
                float hit = float.PositiveInfinity;
                string on = "nothing";
                foreach (var c in Physics.RaycastAll(mid + dir * 2.5f, -dir, 2.5f, ~0, QueryTriggerInteraction.Ignore))
                    if (c.collider.GetComponentInParent<GiraffePart>() is GiraffePart gp && gp.Index == gm.Index && c.distance < hit) { hit = c.distance; on = c.collider.name; }
                float drawn = float.PositiveInfinity;
                bool head = false;                   // the first skin it meets (the ears let through) is the head's
                for (int t = 0; t < tris.Length; t += 3)
                {
                    Vector3 p0 = vs[tris[t]];
                    if ((p0 - mid).sqrMagnitude > 8f || onEar[tris[t]] || onEar[tris[t + 1]] || onEar[tris[t + 2]]) continue;
                    Vector3 e1 = vs[tris[t + 1]] - p0, e2 = vs[tris[t + 2]] - p0, q = Vector3.Cross(-dir, e2);
                    float det = Vector3.Dot(e1, q);
                    if (Mathf.Abs(det) < 1e-9f) continue;
                    Vector3 o = mid + dir * 2.5f - p0;
                    float u = Vector3.Dot(o, q) / det;
                    if (u < 0f || u > 1f) continue;
                    Vector3 rr = Vector3.Cross(o, e1);
                    float v = Vector3.Dot(-dir, rr) / det;
                    if (v < 0f || u + v > 1f) continue;
                    float s = Vector3.Dot(e2, rr) / det;
                    if (s <= 0f || s >= drawn) continue;
                    drawn = s;
                    head = ofHeadSet(tris[t]);
                }
                if (drawn >= 2.5f || !head) continue;            // (past the head's middle: it came in by an ear's root, whose skin is let through)
                got.rays++;
                // how far apart the two surfaces are where the ray comes in (along the ray a grazing one would count many times over)
                float off = hit < drawn ? Mathf.Min(drawn - hit, SkinNear(mid + dir * (2.5f - hit))) : Mathf.Min(hit - drawn, Mathf.Max(0f, Outside(mid + dir * (2.5f - drawn))));
                got.rayMost = Mathf.Max(got.rayMost, off);
                if (off <= .15f) continue;
                got.raysOff++;
                Vector3 atRest = parts[T.GirHead].InverseTransformPoint(mid + dir * (2.5f - drawn)) + T.GirRest[T.GirHead];
                Log("         ray " + k + ": the skin at " + F(drawn) + " m (at rest " + F(atRest.x) + ", " + F(atRest.y) + ", " + F(atRest.z) + "), " + on + " at " + (float.IsInfinity(hit) ? "-" : F(hit)) + " m");
            }
            bool ofHeadSet(int v) => ofHead.BinarySearch(v) >= 0;
            Log("      giraffe " + (gm.Index + 1) + " " + where + " (" + gm.Now + "): the walked line's skin up to " + F(got.over) + " m over the solid top, " + F(got.under) + " m under it; on the face "
                + F(got.faceOver) + " over, " + F(got.faceUnder) + " under; the drawn head out of its solid parts by " + F(got.headOut) + " m at most (95 % within " + F(got.headOut95)
                + "), a solid face at most " + F(got.headPast) + " m from the drawn skin; " + got.rays + " rays at the head, the physics off the skin by " + F(got.rayMost) + " m at most, " + got.raysOff + " by over 0.15");
            return got;
        }

        static SkinnedMeshRenderer MenagerieRestFull(Component of)
        {
            SkinnedMeshRenderer best = null;
            foreach (var s in of.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                if (s.sharedMesh != null && (best == null || s.sharedMesh.vertexCount > best.sharedMesh.vertexCount)) best = s;
            return best;
        }

        // ------------------------------------------------------------------ real pawns over them (RM_GIR_REALPAWN=1)

        // Six a cycle at each giraffe: three run on as the neck has come down (along the middle and a quarter of a metre to either
        // side of it, until the horns), two sprint on a second later, one runs on so late that the neck takes it up. They jump over
        // nothing and pass through one another (RM_GIR_CROWD=1: they jostle), and are taken away on the sand (the crabs' floor) or
        // once they have fallen. One that does not get over leaves its last seconds in the report.
        sealed class GirWalker
        {
            public string kind;
            public int giraffe;
            public GameObject go;
            public ICharacterDriver driver;
            public ILaunchable one;
            public double from, on = double.NaN, done = double.NaN;
            public float aside, furthest = -9f, headFor;
            public string end;
            public readonly List<string> trace = new List<string>();
            public double traced;
        }
        static readonly List<GirWalker> girWalkers = new List<GirWalker>();
        static readonly HashSet<string> girSent = new HashSet<string>();
        static readonly HashSet<string> girRealShots = new HashSet<string>();
        static readonly (string kind, float on, bool sprint, float aside)[] GirWaves =
        {
            ("in time", .15f, false, 0f), ("in time, left", .2f, false, -.25f), ("in time, right", .25f, false, .25f), ("sprint", 1.3f, true, 0f), ("sprint, right", 1.4f, true, .2f), ("late", 3.0f, false, 0f)
        };

        static void GiraffeWalkers()
        {
            double now = ObstacleClock.Now;
            for (int i = 0; i < T.NeckR.Length; i++)
            {
                float u = T.GirPhase(i, now, out long cycle);
                foreach (var (kind, on, sprint, aside) in GirWaves)
                {
                    // put down 3 m before the edge a second and a half before it is to get on
                    float ahead = (float)T.Mod(on - u, T.GirCycle);
                    if (ahead > 1.6f || ahead < 1.3f || !girSent.Add(i + kind + (cycle + (on < u ? 1 : 0)))) continue;
                    var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(RealPawnPath);
                    if (prefab == null) { girBad.Add("no real pawn at " + RealPawnPath); return; }
                    var w = new GirWalker { kind = kind, giraffe = i, from = now + .75 - (sprint ? -.15 : 0), aside = aside };
                    Vector3 start = T.GirPlace(i, new Vector3(w.aside, 0f, -T.GirStand - 3f));
                    start.y = T.L2;
                    w.go = Object.Instantiate(prefab, zoo.TransformPoint(start), zoo.rotation * T.GirTurn(i));
                    w.go.name = "R1121 real pawn over giraffe " + (i + 1) + " (" + kind + ")";
                    w.driver = w.go.GetComponentInChildren<ICharacterDriver>();
                    w.one = w.driver as ILaunchable ?? w.go.GetComponentInChildren<ILaunchable>();
                    if (w.driver is ITeamAssignable member) member.AssignTeam(i);
                    w.driver?.SetCommand(default);
                    if (Environment.GetEnvironmentVariable("RM_GIR_CROWD") != "1")
                        foreach (var other in girWalkers)
                            if (other.go != null)
                                foreach (var a in w.go.GetComponentsInChildren<Collider>(true))
                                    foreach (var b in other.go.GetComponentsInChildren<Collider>(true)) Physics.IgnoreCollision(a, b);
                    girWalkers.Add(w);
                }
            }
            foreach (var w in girWalkers)
            {
                if (w.go == null) continue;
                if (w.end != null) { if (now > w.done + .6) Object.Destroy(w.go); else w.driver?.SetCommand(default); continue; }
                Vector3 feet = zoo.InverseTransformPoint(w.one.LaunchFrom), own = Quaternion.Inverse(T.GirTurn(w.giraffe)) * (feet - T.GirAt(w.giraffe));
                if (double.IsNaN(w.on) && own.z > -T.GirStand) w.on = now;
                w.furthest = Mathf.Max(w.furthest, own.z);
                if (now - w.traced > .1 && own.z > -T.GirStand - .5f)
                {
                    w.traced = now;
                    var by = new SortedSet<string>();
                    foreach (var c in Physics.OverlapCapsule(feet2(w) + Vector3.up * .3f, feet2(w) + Vector3.up * .75f, .34f, ~0, QueryTriggerInteraction.Ignore))
                        if (!c.transform.IsChildOf(w.go.transform)) by.Add(c.name.Replace("RM giraffe's ", "").Replace("R1121 real pawn over giraffe ", "pawn "));
                    w.trace.Add(F(T.GirPhase(w.giraffe, now, out _)) + "s x" + F(own.x) + " z" + F(own.z) + " up" + F(own.y - T.GirTopUp(own.z)) + " [" + string.Join(",", by) + "]");
                }
                bool onHead = own.z > T.GirWalk[T.GirWalk.Length - 1].x && own.z < T.GirNose && own.y > 5f;
                if (onHead) w.headFor += Time.deltaTime;
                float sand = T.PenSpan(w.giraffe) - T.GirStand - T.GirDeck(w.giraffe);
                if (own.z > sand + .25f && own.y > T.L2 - T.PenFloor - .3f) { End(w, "over in " + F((float)(now - w.on)) + " s"); Object.Destroy(w.go); continue; }      // at once: a crab would take hold of it, and its own checks would miss that one
                else if (own.y < T.L2 - T.PenFloor - 1.5f) End(w, "fell at " + F(own.z) + " m, " + F(own.x) + " m aside");
                else if (now - w.from > 14.0) End(w, "still at " + F(own.z) + " m after 14 s");
                Vector3 want = Vector3.zero;
                if (now >= w.from) want = T.GirTurn(w.giraffe) * new Vector3(Mathf.Clamp((own.z < 3.6f ? w.aside : own.z < 5.6f ? 0f : own.x) - own.x, -.5f, .5f) * 1.2f, 0f, 1f).normalized;
                w.driver?.SetCommand(new CharacterCommand { Move = zoo.TransformDirection(want), Sprint = w.kind.StartsWith("sprint", StringComparison.Ordinal) });
                foreach (var (z, name) in new[] { (0f, "back"), (2.6f, "neck"), (4.7f, "nape"), (5.4f, "brow"), (5.9f, "nose") })
                {
                    if (w.kind != "in time" || own.z < z || own.z > z + .5f || own.y < 5f || !girRealShots.Add(w.giraffe + name)) continue;
                    var cam = new GameObject("Giraffe camera").AddComponent<Camera>();
                    float s = w.giraffe == 0 ? 1f : -1f;
                    try { PlayShot(cam, "rm_play_gir_real" + w.giraffe + "_" + name, feet + T.GirTurn(w.giraffe) * new Vector3(3.2f * s, 1.5f, .8f), feet + Vector3.up * .3f, 50f); }
                    finally { Object.Destroy(cam.gameObject); }
                }
                if (w.kind == "late" && onHead && w.headFor > .3f && girRealShots.Add(w.giraffe + "taken up"))
                {
                    var cam = new GameObject("Giraffe camera").AddComponent<Camera>();
                    try { PlayShot(cam, "rm_play_gir_real" + w.giraffe + "_taken_up", feet + T.GirTurn(w.giraffe) * new Vector3(w.giraffe == 0 ? 5f : -5f, 1.5f, 2f), feet, 55f); }
                    finally { Object.Destroy(cam.gameObject); }
                }
            }

            Vector3 feet2(GirWalker w) => w.one.LaunchFrom;

            void End(GirWalker w, string how)
            {
                w.end = how;
                w.done = now;
                Log("      a real pawn over giraffe " + (w.giraffe + 1) + " (" + w.kind + ", on at " + F(T.GirPhase(w.giraffe, double.IsNaN(w.on) ? now : w.on, out _)) + " s of its cycle): " + how + ", "
                    + F(w.headFor) + " s on its head");
                if (!how.StartsWith("over", StringComparison.Ordinal))
                {
                    int from = Mathf.Max(0, w.trace.Count - 26), last = Mathf.Max(0, w.trace.FindIndex(x => x.Contains("up-") && !x.Contains("up-0")) - 14);
                    if (last > 0) from = last;
                    Log("         " + string.Join(" | ", w.trace.GetRange(from, Mathf.Min(26, w.trace.Count - from))));
                }
            }
        }

        static void GiraffeClear()
        {
            girMeasured.Clear();
            girShots.Clear();
            girBad.Clear();
            foreach (var w in girWalkers) if (w.go != null) Object.Destroy(w.go);
            girWalkers.Clear();
            girSent.Clear();
            girRealShots.Clear();
        }

        // ------------------------------------------------------------------ the verdict

        static void GiraffeVerdict()
        {
            int motions = 0, live = 0, bones = 0;
            float swing = float.MaxValue, lod = 0f, sprig = 0f, chew = 0f;
            var now = new List<string>();
            if (zoo != null)
                foreach (var gm in zoo.GetComponentsInChildren<GiraffeMotion>(true))
                {
                    motions++;
                    if (gm.Live) live++;
                    bones = gm.Bones;
                    swing = Mathf.Min(swing, gm.Swing);
                    sprig = Mathf.Max(sprig, gm.SprigShown);
                    chew = Mathf.Max(chew, gm.ChewMost);
                    float off = LodGap(gm);
                    lod = float.IsNaN(off) ? float.PositiveInfinity : Mathf.Max(lod, off);
                    now.Add(gm.Now + " (most turned " + gm.SwingBone + " " + F(gm.Swing) + " deg)");
                }
            Check("P39 both giraffes drawn by their own sums (every bone of the model found), a sprig of leaves in the mouth while they chew",
                  motions == T.NeckR.Length && live == motions && bones == T.GirBones && swing > 60f && lod < .2f && sprig > 3f && chew > 8f,
                  motions + " giraffes, " + live + " posed, " + bones + " of " + T.GirBones + " bones, the sprig shown up to " + F(sprig) + " s of a cycle, the jaw opened up to "
                      + F(chew) + " deg chewing, LOD1 off the full mesh at most " + F(lod) + " m; " + string.Join("; ", now));
            float over = 0f, under = 0f, faceOver = 0f, faceUnder = 0f, headOut = 0f, headOut95 = 0f, past = 0f, ray = 0f, still = 0f;
            int rays = 0, raysOff = 0;
            foreach (var kv in girMeasured)
            {
                var g = kv.Value;
                if (g.where == "lowered" || g.where == "bite") still = Mathf.Max(still, Mathf.Max(g.over, g.under));
                over = Mathf.Max(over, g.over); under = Mathf.Max(under, g.under);
                faceOver = Mathf.Max(faceOver, g.faceOver); faceUnder = Mathf.Max(faceUnder, g.faceUnder);
                headOut = Mathf.Max(headOut, g.headOut); headOut95 = Mathf.Max(headOut95, g.headOut95); past = Mathf.Max(past, g.headPast);
                rays += g.rays; raysOff += g.raysOff; ray = Mathf.Max(ray, g.rayMost);
            }
            bool all = girMeasured.Count == 2 * GirPlaces.Length && girBad.Count == 0;
            Check("P39a the giraffes' walked line lies on their drawn skin, lowered within 0.15 m (the mane's braids), and rising and coming down within 0.25 m",
                  all && still < .15f && Mathf.Max(over, under) < .25f,
                  girMeasured.Count + " of " + 2 * GirPlaces.Length + " places measured; lowered at most " + F(still) + " m; all the cycle the skin at most " + F(over) + " m over the solid top, " + F(under) + " m under it"
                      + (girBad.Count > 0 ? "; " + string.Join("; ", girBad) : ""));
            Check("P39b their faces are solid: the head's drawn points within 0.15 m of its solid parts (95 % within 0.05), lowered, up and between, and the physics meets them there",
                  all && headOut < .15f && headOut95 < .05f && past < .15f && faceOver < .1f && faceUnder < .1f && rays > 150 && raysOff == 0,
                  "out of them at most " + F(headOut) + " m (95 % within " + F(headOut95) + "), a solid face at most " + F(past) + " m from the drawn skin (the skull, the face, the muzzle, the horns); the walked face's skin " + F(faceOver) + " m over, " + F(faceUnder)
                      + " m under it; " + rays + " rays from all round, the physics at most " + F(ray) + " m off the skin, " + raysOff + " by over 0.15");
            if (Environment.GetEnvironmentVariable("RM_GIR_REALPAWN") != "1") return;
            int sent = 0, across = 0, lateSent = 0;
            var falls = new List<string>();
            var late = new List<string>();
            foreach (var w in girWalkers)
            {
                if (w.end == null) continue;
                bool got = w.end.StartsWith("over", StringComparison.Ordinal);
                if (w.kind == "late") { lateSent++; late.Add("giraffe " + (w.giraffe + 1) + " " + w.end); continue; }
                sent++;
                if (got) across++; else falls.Add("giraffe " + (w.giraffe + 1) + " " + w.kind + " " + w.end);
            }
            Check("P39c real pawns that get on while the neck is down walk over the giraffes onto the sand (the back, the neck, between the horns, the face; no jump)",
                  sent >= 6 && across >= Mathf.CeilToInt(sent * .8f), across + " of " + sent + " over" + (falls.Count > 0 ? "; not: " + string.Join("; ", falls) : "") + ". Late ones (" + lateSent + "): " + string.Join("; ", late));
        }
    }
}
