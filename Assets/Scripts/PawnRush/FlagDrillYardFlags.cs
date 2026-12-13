using System;
using System.Collections.Generic;
using ChessFight.Gameplay;
using UnityEngine;

namespace ChessFight.PawnRush
{
    // R1080 12-13 (the user: "네, 진행해" - the flags still flat boxes): every flag of the flag drill yard waves, from one
    // cheap shared cloth. The builder's flag boxes stay where they are, with their renderers, materials and the code that
    // moves them (Halyards raises the hoisted flags and turns them red on the heave, DrillInstructor raises the white or the
    // red signal flag on the clock): only their mesh becomes a subdivided double-sided quad, hung by its hoist edge (the side
    // toward its pole, or the top for a banner on a wall), and the quad's thin axis is set to the flag's own length so one
    // wave, in fractions of the length, fits a pennant and the king's standard alike.
    //  - The wave is computed on the CPU into a handful of shared meshes (one per way a flag hangs and per phase, four
    //    phases), a few hundred vertices a frame for the whole map: no physics, no cost per pawn.
    //  - The wind is in one place (FlagDrillYardWind): its strength sets the waves' size and speed, its direction leans every
    //    flying flag about its hoist toward downwind, up to LeanMax (the flags keep the side the builder flies them to).
    //  - The crests (the king's standard's, the colours') ride on their cloth's wave just in front of it.
    //  - Laid by the dressing (FlagDrillYardDressing.FlagCloths) and posed in Play (LateUpdate, the shared clock) and in the
    //    validation's pictures (IDrillYardPicture).
    public static class FlagDrillYardWind
    {
        public static Vector3 Direction = new Vector3(1f, 0f, .35f);   // where the wind blows to (world, only its level part)
        public static float Strength = .6f;                            // 0 calm .. 1 a stiff breeze
        public const float LeanMax = 25f;                              // degrees a flying flag turns toward downwind, at most
        public static float Frequency => .6f + 1.0f * Strength;        // waves a second running along a flying flag
        public static float Amplitude => .03f + .05f * Strength;       // of the flag's length
    }

    public sealed partial class FlagDrillYardDressing
    {
        static readonly Action<FlagDrillYardDressing> FlagCloths = d =>
        {
            var flags = d.GetComponent<FlagDrillYardFlags>() ?? d.gameObject.AddComponent<FlagDrillYardFlags>();
            flags.Collect();
        };
    }

    public sealed class FlagDrillYardFlags : MonoBehaviour, IDrillYardPicture
    {
        // The builder's flags: name, the pole it flies from (a sibling; null: the pivot it hangs on), a banner on a wall.
        static readonly (string name, string pole, bool hangs)[] Kinds =
        {
            ("FDY flag cloth", null, false), ("FDY white flag", null, false), ("FDY red flag", null, false),
            ("FDY pennant", "FDY pennant pole", false), ("FDY the colours", "FDY colours' pole", false),
            ("FDY king's standard", "FDY king's flagpole", false), ("FDY gate banner", null, true), ("FDY gallery banner", null, true),
        };
        static readonly (string name, string host)[] Crests =
        {
            ("FDY king's standard crest", "FDY king's standard"), ("FDY the colours' crest", "FDY the colours"),
        };
        const int Cols = 12, Rows = 6, Phases = 4;

        // One way of hanging (axes of the unit cube, the side the fly goes to, banner or not) at one phase: a shared mesh.
        sealed class Shape
        {
            public int t, f, h, phase;
            public float s, u0 = 0f, u1 = 1f, v0 = -.5f, v1 = .5f, offset;
            public bool hangs;
            public Mesh mesh;
            public Vector3[] verts;
        }

        sealed class Cloth
        {
            public Transform tr;
            public Shape shape;
            public Vector3 basePos, scale;
            public Quaternion baseRot;
            public bool lean;
        }

        sealed class Crest
        {
            public Transform tr;
            public Cloth host;
        }

        readonly Dictionary<string, Shape> shapes = new Dictionary<string, Shape>();
        readonly List<Cloth> cloths = new List<Cloth>();
        readonly List<Crest> crests = new List<Crest>();
        bool collected;

        public int Count => cloths.Count;

        // Finds the builder's flags under this object and gives them the cloth (once).
        public void Collect()
        {
            if (collected) return;
            collected = true;
            var byName = new Dictionary<string, List<Transform>>();
            foreach (var t in GetComponentsInChildren<Transform>(true))
            {
                if (!byName.TryGetValue(t.name, out var list)) byName[t.name] = list = new List<Transform>();
                list.Add(t);
            }
            var hosts = new Dictionary<Transform, Cloth>();
            foreach (var (name, pole, hangs) in Kinds)
            {
                if (!byName.TryGetValue(name, out var found)) continue;
                foreach (var tr in found)
                {
                    var c = Make(tr, pole, hangs);
                    if (c == null) continue;
                    cloths.Add(c);
                    hosts[tr] = c;
                }
            }
            foreach (var (name, host) in Crests)
            {
                if (!byName.TryGetValue(name, out var found)) continue;
                foreach (var tr in found)
                {
                    Cloth h = null;
                    if (tr.parent != null)
                        foreach (Transform sib in tr.parent)
                            if (sib.name == host && hosts.TryGetValue(sib, out h)) break;
                    if (h == null) continue;
                    var cr = MakeCrest(tr, h);
                    if (cr != null) crests.Add(cr);
                }
            }
            PosePicture(ObstacleClock.Now);
        }

        static bool Unit(Transform tr) =>
            tr.TryGetComponent<MeshFilter>(out var mf) && mf.sharedMesh != null && mf.sharedMesh.name.StartsWith("Cube", StringComparison.Ordinal);

        Cloth Make(Transform tr, string poleName, bool hangs)
        {
            if (!Unit(tr) || tr.parent == null) return null;
            Vector3 sc = tr.localScale;
            int t = sc.x <= sc.y && sc.x <= sc.z ? 0 : sc.z <= sc.y ? 2 : 1;
            int f, h;
            float s;
            if (hangs)
            {
                f = 1;
                s = -1f;                                          // the hoist on top, the cloth hanging down
                h = t == 0 ? 2 : 0;
            }
            else
            {
                f = t == 0 ? 2 : 0;                               // flies level, across its thin side
                h = 1;
                Vector3 pole = tr.parent.position;
                if (poleName != null)
                    foreach (Transform sib in tr.parent)
                        if (sib.name == poleName) { pole = sib.position; break; }
                float side = tr.InverseTransformPoint(pole)[f];
                s = side > 0f ? -1f : 1f;                         // the hoist toward the pole
            }
            int phase = Phase(tr.position);
            var shape = Get(t, f, h, s, hangs, phase);
            float length = sc[f];
            sc[t] = length;                                       // the wave is in fractions of the length
            tr.localScale = sc;
            tr.GetComponent<MeshFilter>().sharedMesh = shape.mesh;
            return new Cloth { tr = tr, shape = shape, basePos = tr.localPosition, baseRot = tr.localRotation, scale = sc, lean = !hangs };
        }

        Crest MakeCrest(Transform tr, Cloth host)
        {
            if (!Unit(tr) || tr.parent != host.tr.parent) return null;
            var hs = host.shape;
            // the crest's rect in the host's unit cube (the host's thin axis is already its length: undo that for the offset)
            Vector3 at = Quaternion.Inverse(host.baseRot) * (tr.localPosition - host.basePos);
            Vector3 half = Vector3.Scale(Quaternion.Inverse(host.baseRot) * tr.localRotation * tr.localScale, Vector3.one) * .5f;
            half = new Vector3(Mathf.Abs(half.x), Mathf.Abs(half.y), Mathf.Abs(half.z));
            float L = host.scale[hs.f];
            float cu = hs.s * at[hs.f] / L + .5f, du = half[hs.f] / L;
            float cv = at[hs.h] / host.scale[hs.h], dv = half[hs.h] / host.scale[hs.h];
            var shape = new Shape
            {
                t = hs.t, f = hs.f, h = hs.h, s = hs.s, hangs = hs.hangs, phase = hs.phase,
                u0 = cu - du, u1 = cu + du, v0 = cv - dv, v1 = cv + dv,
                offset = (at[hs.t] + Mathf.Sign(at[hs.t]) * half[hs.t]) / L,
            };
            string key = "crest " + hs.t + hs.f + hs.s + hs.phase + " " + shape.u0.ToString("F3") + shape.u1.ToString("F3")
                         + shape.v0.ToString("F3") + shape.v1.ToString("F3") + shape.offset.ToString("F3");
            if (shapes.TryGetValue(key, out var same)) shape = same;
            else Build(shapes[key] = shape);
            tr.GetComponent<MeshFilter>().sharedMesh = shape.mesh;
            return new Crest { tr = tr, host = host };
        }

        static int Phase(Vector3 p) => Mathf.Abs(Mathf.FloorToInt(p.x * 1.7f + p.z * 2.3f + p.y * .9f)) % Phases;

        Shape Get(int t, int f, int h, float s, bool hangs, int phase)
        {
            string key = t + "" + f + h + (s > 0 ? "+" : "-") + (hangs ? "b" : "f") + phase;
            if (shapes.TryGetValue(key, out var shape)) return shape;
            shape = new Shape { t = t, f = f, h = h, s = s, hangs = hangs, phase = phase };
            Build(shape);
            return shapes[key] = shape;
        }

        // A grid of (Cols + 1) x (Rows + 1) points, twice: the front and the back (its own vertices, the other winding).
        static void Build(Shape shape)
        {
            int n = (Cols + 1) * (Rows + 1);
            shape.verts = new Vector3[2 * n];
            var tris = new int[2 * Cols * Rows * 6];
            int k = 0;
            for (int i = 0; i < Cols; i++)
                for (int j = 0; j < Rows; j++)
                {
                    int a = i * (Rows + 1) + j, b = a + Rows + 1, c = b + 1, d = a + 1;
                    tris[k++] = a; tris[k++] = b; tris[k++] = c; tris[k++] = a; tris[k++] = c; tris[k++] = d;
                    tris[k++] = n + a; tris[k++] = n + c; tris[k++] = n + b; tris[k++] = n + a; tris[k++] = n + d; tris[k++] = n + c;
                }
            var uv = new Vector2[2 * n];
            for (int i = 0; i <= Cols; i++)
                for (int j = 0; j <= Rows; j++)
                    uv[i * (Rows + 1) + j] = uv[n + i * (Rows + 1) + j] = new Vector2((float)i / Cols, (float)j / Rows);
            shape.mesh = new Mesh { name = "FDY flag cloth (wave)", hideFlags = HideFlags.DontSave };
            shape.mesh.MarkDynamic();
            Wave(shape, 0.0);
            shape.mesh.uv = uv;
            shape.mesh.triangles = tris;
            shape.mesh.RecalculateNormals();
            shape.mesh.RecalculateBounds();
        }

        // The cloth's offset across its thin axis at (u from the hoist 0 .. 1 the fly, v across -0.5 .. 0.5), in lengths.
        static float Offset(bool hangs, float u, float v, int phase, double time)
        {
            float A = FlagDrillYardWind.Amplitude, F = FlagDrillYardWind.Frequency, w = 2f * Mathf.PI;
            float tt = (float)(time % 3600.0);
            // a banner on a wall ripples out from it only: the builder hangs both (the gate's, the gallery's) on the face
            // toward their own +thin axis, so the wall is on the - side and the cloth never dips into it
            if (hangs)
                return .25f * A * (.3f + .7f * u) * (.5f + .5f * Mathf.Sin(w * (.8f * u - .4f * F * tt) + 1.7f * phase + 2.2f * v));
            return A * Mathf.Pow(Mathf.Max(u, 0f), 1.15f) * (Mathf.Sin(w * (1.35f * u - F * tt) + 1.7f * phase + .9f * v)
                                                       + .25f * Mathf.Sin(w * (2.9f * u - 1.7f * F * tt) + .6f * phase));
        }

        static void Wave(Shape shape, double time)
        {
            int n = (Cols + 1) * (Rows + 1);
            for (int i = 0; i <= Cols; i++)
            {
                float u = Mathf.Lerp(shape.u0, shape.u1, (float)i / Cols);
                for (int j = 0; j <= Rows; j++)
                {
                    float v = Mathf.Lerp(shape.v0, shape.v1, (float)j / Rows);
                    var p = Vector3.zero;
                    p[shape.f] = shape.s * (u - .5f);
                    p[shape.h] = v;
                    p[shape.t] = shape.offset + Offset(shape.hangs, u, v, shape.phase, time);
                    shape.verts[i * (Rows + 1) + j] = shape.verts[n + i * (Rows + 1) + j] = p;
                }
            }
            shape.mesh.vertices = shape.verts;
        }

        void LateUpdate()
        {
            if (Application.isPlaying) PosePicture(ObstacleClock.Now);
        }

        public void PosePicture(double time)
        {
            foreach (var shape in shapes.Values)
            {
                if (shape.mesh == null) continue;
                Wave(shape, time);
                shape.mesh.RecalculateNormals();
                shape.mesh.RecalculateBounds();
            }
            Vector3 wind = FlagDrillYardWind.Direction;
            wind.y = 0f;
            foreach (var c in cloths)
            {
                if (c.tr == null || !c.lean || !c.tr.gameObject.activeInHierarchy) continue;
                var parent = c.tr.parent;
                Quaternion rot = parent.rotation * c.baseRot;
                Vector3 centre = parent.TransformPoint(c.basePos);
                var hoistLocal = Vector3.zero;
                hoistLocal[c.shape.f] = -.5f * c.shape.s * c.scale[c.shape.f];
                Vector3 hoist = parent.TransformPoint(c.basePos + c.baseRot * hoistLocal);
                var flyAxis = Vector3.zero;
                flyAxis[c.shape.f] = c.shape.s;
                Vector3 fly = rot * flyAxis;
                fly.y = 0f;
                float lean = 0f;
                if (fly.sqrMagnitude > 1e-6f && wind.sqrMagnitude > 1e-6f)
                    lean = Mathf.Clamp(Vector3.SignedAngle(fly, wind, Vector3.up) * FlagDrillYardWind.Strength,
                                       -FlagDrillYardWind.LeanMax, FlagDrillYardWind.LeanMax);
                var q = Quaternion.AngleAxis(lean, Vector3.up);
                c.tr.SetPositionAndRotation(hoist + q * (centre - hoist), q * rot);
            }
            foreach (var cr in crests)
            {
                if (cr.tr == null || cr.host.tr == null) continue;
                cr.tr.SetPositionAndRotation(cr.host.tr.position, cr.host.tr.rotation);
                cr.tr.localScale = cr.host.tr.localScale;
            }
        }

        void OnDestroy()
        {
            foreach (var shape in shapes.Values)
                if (shape.mesh != null)
                {
                    if (Application.isPlaying) Destroy(shape.mesh);
                    else DestroyImmediate(shape.mesh);
                }
        }
    }
}
