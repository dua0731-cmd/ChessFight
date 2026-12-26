using System;
using System.Collections.Generic;
using ChessFight.Gameplay;
using UnityEngine;
using UnityEngine.Rendering;
using B = ChessFight.PawnRush.RoyalJewelWorkshopBuilder;
using T = ChessFight.PawnRush.RoyalJewelWorkshopTimes;

namespace ChessFight.PawnRush
{
    // The grindstones' drive belts, running (R1123, 2026-12-25; the user, over pictures of a belt that ended at the shaft and a
    // pulley that stood still: "돌아가는 줄이 실제로 돌아가게"). A belt is a closed loop round the pulley on its stone's hub and the
    // one on the shaft overhead. The pulleys are models of their own now (JW_BeltPulley, jw_a04.belt_pulley): the lower turns
    // with its stone, the upper with the shaft, and the belt runs over both at their rims' own speed - no slip, so what
    // turns what can be seen. The shaft turns one way; the two stones that run with the pawn have their belt crossed,
    // as a crossed belt does turn its pulley the other way: each side of it takes half a twist and they pass flat by flat.
    //
    // A picture, a function of the obstacle clock (every PC sees the same); the stones' push on a pawn is GrindstoneTop's.
    // The loop is laid out here corner by corner, so its leather, seams and brass joints go round; near the camera only, and
    // every other frame (it runs 23 cm a second).
    public sealed partial class RoyalJewelWorkshopDressing
    {
        static readonly Action<RoyalJewelWorkshopDressing> DriveBelts = d =>
        {
            var pulley = Resources.Load<GameObject>(ModelFolder + "Movers/JW_BeltPulley");
            if (JewelBelts.Enabled && pulley != null)
                d.gameObject.AddComponent<JewelBelts>().Set(d.FindAll, host => d.HangOn(host, pulley, Array.Empty<string>()).transform.parent, d.Library);
        };
    }

    [DefaultExecutionOrder(1050)]
    public sealed class JewelBelts : MonoBehaviour
    {
        public static bool Enabled = true;

        // The belt's middle line round a pulley, its half width and half thickness; how far from the stone's middle it runs along the
        // axle (jw_map.py's); a joint every so often; how near the camera has to be for it to run.
        public const float Round = .328f, HalfW = .046f, HalfT = .011f, OnAxle = .85f, JointEvery = .52f, Near = 30f;
        const float RingEvery = .12f, Pass = .026f;
        const int RingCorners = 8, JointCorners = 20;

        public sealed class Belt
        {
            public int stone;
            public bool crossed;
            public float length, high;               // of the loop; from one pulley's middle to the other's
            public Transform at, lower, upper;       // at: the stone's middle on the belt's plane, x along the axle, z the pawn's way
            public Mesh mesh;
            public MeshRenderer view;
            public Vector3[] points, normals;
            public int rings, joints;
        }

        public readonly List<Belt> Belts = new List<Belt>();
        public int Laid { get; private set; }
        Camera eye;

        public void Set(Func<string, List<Transform>> find, Func<Transform, Transform> hang, Func<string, Material> material)
        {
            for (int k = 0; k < T.StoneN; k++)
                foreach (var stone in find("JW grindstone " + (k + 1)))
                {
                    Vector2 w = T.StoneWay(k);
                    var b = new Belt { stone = k, crossed = T.RunsWith(k), high = B.BeltY - stone.localPosition.y };
                    b.at = new GameObject("JW drive belt").transform;
                    b.at.SetParent(stone, false);
                    b.at.localRotation = Quaternion.LookRotation(new Vector3(w.x, 0f, w.y), Vector3.up);
                    b.at.localPosition = b.at.localRotation * new Vector3(OnAxle, 0f, 0f);
                    b.lower = Wheel(b, "JW belt wheel (stone)", 0f, hang);
                    b.upper = Wheel(b, "JW belt wheel (shaft)", b.high, hang);
                    b.length = Length(b);
                    Make(b, material(b.crossed ? "JW | green" : "JW | belt"), material("JW | brass"));
                    Lay(b, ObstacleClock.Now);
                    Belts.Add(b);
                }
            if (Belts.Count == 0) enabled = false;
        }

        static Transform Wheel(Belt b, string name, float up, Func<Transform, Transform> hang)
        {
            var wheel = new GameObject(name).transform;
            wheel.SetParent(b.at, false);
            wheel.localPosition = Vector3.up * up;
            hang(wheel);
            return wheel;
        }

        void OnDestroy()
        {
            foreach (var b in Belts) if (b.mesh != null) Destroy(b.mesh);
        }

        // ------------------------------------------------------------------ the loop

        // How far the crossed belt's sides lean, radians (an open one's hang straight).
        static float Lean(Belt b) => b.crossed ? Mathf.Asin(2f * Round / b.high) : 0f;
        static float Side(Belt b) => b.crossed ? Mathf.Sqrt(b.high * b.high - 4f * Round * Round) : b.high;
        static float Length(Belt b) => 2f * Side(b) + 2f * Round * (Mathf.PI + 2f * Lean(b));

        // The loop at s metres from where it leaves the lower pulley, the way a pulley turns whose top goes along the pawn's way:
        // up the near side, over the shaft's pulley, down the far side, under the stone's. x along the axle, z the pawn's way.
        // `outer`: the way the face off the lower pulley looks.
        public static void Path(Belt b, float s, out Vector3 at, out Vector3 along, out Vector3 outer)
        {
            s = (float)T.Mod(s, b.length);
            float lean = Lean(b), side = Side(b), wrap = Mathf.PI + 2f * lean, cos = Mathf.Cos(lean), sin = Mathf.Sin(lean);
            Vector3 top = Vector3.up * b.high;
            if (s < side)
            {
                along = new Vector3(0f, cos, sin);
                Straight(b, s / side, new Vector3(0f, sin, -cos), along, 1f, out Vector3 aside, out outer);
                at = new Vector3(0f, sin, -cos) * Round + along * s + aside;
                return;
            }
            s -= side;
            if (s < wrap * Round)
            {
                // open: from the near side over the top; crossed: from the far side over the top, the other way round
                float a = s / Round, from = b.crossed ? -lean : Mathf.PI, go = b.crossed ? 1f : -1f, u = from + go * a;
                var round = new Vector3(0f, Mathf.Sin(u), Mathf.Cos(u));
                at = top + round * Round;
                along = new Vector3(0f, Mathf.Cos(u), -Mathf.Sin(u)) * go;
                outer = round;
                return;
            }
            s -= wrap * Round;
            if (s < side)
            {
                Vector3 start = b.crossed ? new Vector3(0f, -sin, -cos) : new Vector3(0f, 0f, 1f);
                along = new Vector3(0f, -cos, sin);
                Straight(b, s / side, start, along, -1f, out Vector3 aside, out outer);
                at = top + start * Round + along * s + aside;
                return;
            }
            s -= side;
            {
                float u = lean - s / Round;
                var round = new Vector3(0f, Mathf.Sin(u), Mathf.Cos(u));
                at = round * Round;
                along = new Vector3(0f, -Mathf.Cos(u), Mathf.Sin(u));
                outer = round;
            }
        }

        // A side between the pulleys, k of the way: crossed, it turns half round about itself and keeps to its side of the axle's
        // plane where it meets the other, edge on.
        static void Straight(Belt b, float k, Vector3 outer0, Vector3 along, float hand, out Vector3 aside, out Vector3 outer)
        {
            aside = Vector3.zero;
            outer = outer0;
            if (!b.crossed) return;
            float turn = Mathf.PI * k * k * (3f - 2f * k);
            outer = outer0 * Mathf.Cos(turn) + Vector3.right * (hand * Mathf.Sin(turn));
            aside = Vector3.right * (hand * Pass * Mathf.Sin(Mathf.PI * k));
        }

        // Metres the belts have run at `time`, along Path's way (the shaft's way is the same for all: against the pawn's).
        public static float Run(Belt b, double time) =>
            (float)T.Mod(time * T.TopAlong(b.stone) * (Round / (T.StoneD * .5)), b.length);

        // The pulleys' turns about the axle, degrees: the lower one its stone's, the upper one the shaft's.
        public static float LowerTurn(Belt b, double time) => T.StoneTurn(b.stone, time);
        public static float UpperTurn(Belt b, double time) => b.crossed ? -T.StoneTurn(b.stone, time) : T.StoneTurn(b.stone, time);

        // ------------------------------------------------------------------ its mesh

        void Make(Belt b, Material leather, Material brass)
        {
            b.rings = Mathf.CeilToInt(b.length / RingEvery);
            b.joints = Mathf.RoundToInt(b.length / JointEvery);
            int n = (b.rings + 1) * RingCorners;
            b.points = new Vector3[n + b.joints * JointCorners];
            b.normals = new Vector3[b.points.Length];
            var uv = new Vector2[b.points.Length];
            var leatherTris = new List<int>();
            for (int i = 0; i <= b.rings; i++)
            {
                float v = b.length * i / b.rings;
                for (int c = 0; c < RingCorners; c++) uv[i * RingCorners + c] = new Vector2((c & 1) * (c < 4 ? HalfW * 2f : HalfT * 2f), v);
                if (i == b.rings) break;
                for (int f = 0; f < 4; f++)
                {
                    int p = i * RingCorners + f * 2, q = p + RingCorners;
                    leatherTris.AddRange(new[] { p, q, p + 1, p + 1, q, q + 1 });
                }
            }
            var brassTris = new List<int>();
            for (int j = 0; j < b.joints; j++)
                for (int f = 0; f < 5; f++)
                {
                    int p = n + j * JointCorners + f * 4;
                    for (int c = 0; c < 4; c++) uv[p + c] = new Vector2((c & 1) * .07f, (c >> 1) * .02f);
                    brassTris.AddRange(new[] { p, p + 2, p + 1, p + 1, p + 2, p + 3 });
                }
            b.mesh = new Mesh { name = "JW drive belt " + (b.stone + 1) };
            b.mesh.MarkDynamic();
            b.mesh.subMeshCount = 2;
            b.mesh.vertices = b.points;
            b.mesh.uv = uv;
            b.mesh.SetTriangles(leatherTris, 0, false);
            b.mesh.SetTriangles(brassTris, 1, false);
            b.mesh.bounds = new Bounds(Vector3.up * (b.high * .5f), new Vector3(.2f, b.high + 1f, 1f));
            var go = new GameObject("JW drive belt (loop)");
            go.transform.SetParent(b.at, false);
            go.AddComponent<MeshFilter>().sharedMesh = b.mesh;
            b.view = go.AddComponent<MeshRenderer>();
            b.view.sharedMaterials = new[] { leather, brass };
            b.view.shadowCastingMode = ShadowCastingMode.Off;
        }

        // The loop's corners at `time`: each ring of them has gone on by what the belt has run.
        void Lay(Belt b, double time)
        {
            float run = Run(b, time);
            for (int i = 0; i <= b.rings; i++)
            {
                Path(b, run + b.length * (i == b.rings ? 0 : i) / b.rings, out Vector3 at, out Vector3 along, out Vector3 outer);
                Vector3 across = Vector3.Cross(outer, along), w = across * HalfW, t = outer * HalfT;
                int o = i * RingCorners;
                // out, in, and the two edges: each a pair of corners wound to look its way
                Pair(b, o, at + t - w, at + t + w, outer);
                Pair(b, o + 2, at - t + w, at - t - w, -outer);
                Pair(b, o + 4, at + w + t, at + w - t, across);
                Pair(b, o + 6, at - w - t, at - w + t, -across);
            }
            int from = (b.rings + 1) * RingCorners;
            for (int j = 0; j < b.joints; j++)
            {
                Path(b, run + b.length * (j + .5f) / b.joints, out Vector3 at, out Vector3 along, out Vector3 outer);
                Vector3 across = Vector3.Cross(outer, along), w = across * (HalfW * .86f), l = along * .010f;
                Vector3 low = at + outer * (HalfT * .8f), high = at + outer * (HalfT + .007f);
                int o = from + j * JointCorners;
                Four(b, o, high - w - l, high + w - l, high - w + l, high + w + l, outer);
                Four(b, o + 4, low - w - l, low + w - l, high - w - l, high + w - l, -along);
                Four(b, o + 8, high - w + l, high + w + l, low - w + l, low + w + l, along);
                Four(b, o + 12, low - w - l, high - w - l, low - w + l, high - w + l, -across);
                Four(b, o + 16, high + w - l, low + w - l, high + w + l, low + w + l, across);
            }
            b.mesh.SetVertices(b.points);
            b.mesh.SetNormals(b.normals);
            Laid++;
        }

        static void Pair(Belt b, int o, Vector3 p, Vector3 q, Vector3 looks)
        {
            b.points[o] = p; b.points[o + 1] = q;
            b.normals[o] = b.normals[o + 1] = looks;
        }

        static void Four(Belt b, int o, Vector3 p, Vector3 q, Vector3 r, Vector3 s, Vector3 looks)
        {
            Pair(b, o, p, q, looks);
            Pair(b, o + 2, r, s, looks);
        }

        void LateUpdate()
        {
            if (eye == null || !eye.isActiveAndEnabled) eye = Camera.main;
            if (eye == null) return;
            double now = ObstacleClock.Now;
            Vector3 from = eye.transform.position;
            foreach (var b in Belts)
            {
                Vector3 off = b.at.InverseTransformPoint(from);
                off.y -= Mathf.Clamp(off.y, 0f, b.high);
                if (off.sqrMagnitude > Near * Near) continue;
                b.lower.localRotation = Quaternion.Euler(LowerTurn(b, now), 0f, 0f);
                b.upper.localRotation = Quaternion.Euler(UpperTurn(b, now), 0f, 0f);
                if (b.view.isVisible && (Time.frameCount + b.stone & 1) == 0) Lay(b, now);
            }
        }
    }
}
