using System;
using System.Collections.Generic;
using ChessFight.Game;
using UnityEngine;
using B = ChessFight.PawnRush.RoyalJewelWorkshopBuilder;

namespace ChessFight.PawnRush
{
    // R1123 12-27: the follow camera beside the yard's raw-stone bins (the user, a picture of the claws' causeway with the camera
    // in at the piece's neck: "첫번 째 사진 구간에 카메라가 당겨지는 점"). The causeway is 2 m wide and bin 1 stands right along it: a view
    // turned a little to the left had its boom in the bin's side at once. To the pieces a bin is a block 2.5 m high; to the
    // eye it is a marble tray 1.3 m high with a glass front over it. So the blocks carry CameraSeeThrough (the camera does not
    // come in for them; what of the piece the tray hides shows as its silhouette), and here the camera is kept over the tray
    // and its drifts of dust (OrbitCamera.FloorAt, rising from the floor over the last Near metres before a bin) and out of
    // the big groups of raw points (camera-only shells, CameraSolids). Each PC's own camera only; nothing of the game's.
    public sealed class RoyalJewelWorkshopBinView : MonoBehaviour
    {
        public const float RimH = 1.3f, Over = .3f, Near = .8f, OverDust = .45f;   // RimH: jw_bins.py RIM
        const float Dust = 1.08f, Drift = .82f, Ripple = .18f;                     // jw_bins.py FLOOR, ground()

        // jw_bins.py BAYS (its y is z here) and each one's big group: x0, x1, z0, z1, where the group stands (shares of the
        // bay), the way its chips run (degrees), the group's height. Change them there and here together.
        static readonly (float x0, float x1, float z0, float z1, float u, float v, float way, float group)[] Bays =
        {
            (-22.5f, -17.9f, 10.5f, 29f, .52f, .72f, 250f, 1.75f), (-17.9f, -6.1f, 10.5f, 14f, .70f, .45f, 190f, 1.75f),
            (-17.9f, -6.1f, 21f, 29f, .34f, .56f, 340f, 2.73f), (-6.1f, 5.8f, 10.5f, 19.6f, .62f, .60f, 215f, 2.6f),
            (-6.1f, 5.8f, 19.6f, 29f, .40f, .52f, 330f, 2.4f), (6.2f, 18f, .4f, 10f, .62f, .52f, 200f, 2.73f),
            (18f, 31.8f, .4f, 10f, .52f, .58f, 205f, 2.6f), (6.2f, 18f, 10f, 19.6f, .44f, .56f, 320f, 2.4f),
            (18f, 31.8f, 10f, 19.6f, .58f, .48f, 165f, 2.73f), (6.2f, 18f, 19.6f, 29f, .58f, .46f, 150f, 2.6f),
            (18f, 31.8f, 19.6f, 33.6f, .50f, .56f, 230f, 2.4f),
        };
        static readonly Vector4 Stone = new Vector4(-18f, -6f, 13.4f, 21.6f);   // jw_bins.py STONE: no drift under the big grindstone

        readonly List<GameObject> shells = new List<GameObject>();
        readonly List<Mesh> meshes = new List<Mesh>();
        Func<Vector3, float> before, here;

        void OnEnable()
        {
            before = OrbitCamera.FloorAt;
            here = Floor;
            OrbitCamera.FloorAt = here;
        }

        void OnDisable()
        {
            if (OrbitCamera.FloorAt == here) OrbitCamera.FloorAt = before;
        }

        void Start()
        {
            foreach (var bay in Bays)
            {
                float x = Mathf.Lerp(bay.x0, bay.x1, bay.u), z = Mathf.Lerp(bay.z0, bay.z1, bay.v);
                var at = new GameObject("JW raw points (for the camera)").transform;
                at.SetParent(transform, false);
                at.localPosition = new Vector3(x, B.YardY, z);
                // from the yard's floor up: an eye low in the bin is lifted over the dust by Floor after it has come to rest
                float dust = DustAt(x, z);
                var mesh = Points(bay.group * .62f, dust, bay.group * .24f, dust + bay.group);
                meshes.Add(mesh);
                var shell = CameraSolids.Add(at, mesh);
                if (shell != null) shells.Add(shell);
            }
        }

        void OnDestroy()
        {
            foreach (var shell in shells) CameraSolids.Remove(shell);
            foreach (var mesh in meshes) Destroy(mesh);
        }

        // A closed eight-sided column `foot` wide up to `knee`, narrowing from there to `head` at `high`; it stands on its origin.
        static Mesh Points(float foot, float knee, float head, float high)
        {
            const int n = 8, rings = 3;
            var v = new Vector3[n * rings + 2];
            var t = new List<int>();
            for (int i = 0; i < n; i++)
            {
                float a = i * Mathf.PI * 2f / n;
                Vector3 way = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                v[i] = way * foot;
                v[n + i] = way * foot + Vector3.up * knee;
                v[n * 2 + i] = way * head + Vector3.up * high;
                int j = (i + 1) % n;
                for (int k = 0; k + 1 < rings; k++)
                    t.AddRange(new[] { n * k + i, n * (k + 1) + i, n * k + j, n * k + j, n * (k + 1) + i, n * (k + 1) + j });
                t.AddRange(new[] { n * rings, i, j, n * rings + 1, n * 2 + j, n * 2 + i });
            }
            v[n * rings + 1] = Vector3.up * high;
            var mesh = new Mesh { name = "JW raw points (for the camera)", vertices = v, triangles = t.ToArray() };
            mesh.RecalculateBounds();
            return mesh;
        }

        static float Off(float x0, float x1, float z0, float z1, float x, float z)
        {
            float a = Mathf.Max(x0 - x, 0f, x - x1), c = Mathf.Max(z0 - z, 0f, z - z1);
            return Mathf.Sqrt(a * a + c * c);
        }

        static float Smooth(float to, float v) => Mathf.SmoothStep(0f, 1f, v / to);

        // The dust's height in the bins over the yard's floor (jw_bins.py ground(), its ripples taken as high as they get).
        public static float DustAt(float x, float z)
        {
            var bay = Bays[0];
            float least = float.MaxValue;
            foreach (var b in Bays)
            {
                float off = Off(b.x0, b.x1, b.z0, b.z1, x, z);
                if (off < least) { least = off; bay = b; }
            }
            float dx = x - Mathf.Lerp(bay.x0, bay.x1, bay.u), dz = z - Mathf.Lerp(bay.z0, bay.z1, bay.v), a = bay.way * Mathf.Deg2Rad;
            float u = dx * Mathf.Cos(a) + dz * Mathf.Sin(a), w = -dx * Mathf.Sin(a) + dz * Mathf.Cos(a), along = u > 0f ? 4.6f : 2.6f;
            float h = Drift * Mathf.Exp(-(u / along) * (u / along) - (w / 2.5f) * (w / 2.5f)) + Ripple;
            float inside = Mathf.Min(Mathf.Min(x - bay.x0, bay.x1 - x), Mathf.Min(z - bay.z0, bay.z1 - z));
            return Dust + h * Smooth(1.7f, inside) * Smooth(1.4f, Off(Stone.x, Stone.y, Stone.z, Stone.w, x, z));
        }

        float Floor(Vector3 at)
        {
            float floor = before != null ? before(at) : float.NegativeInfinity;
            if (this == null || !isActiveAndEnabled) return floor;   // (somebody else's floor still asks through this one)
            Vector3 p = transform.InverseTransformPoint(at);
            if (p.y < B.YardY - .5f || p.y > B.YardY + Dust + Drift + Ripple + OverDust) return floor;
            float off = float.MaxValue;
            foreach (var bin in B.Heaps) off = Mathf.Min(off, Off(bin.x, bin.y, bin.z, bin.w, p.x, p.z));
            if (off >= Near) return floor;
            p.y = B.YardY + (off > 0f ? (RimH + Over) * Smooth(1f, 1f - off / Near) : Mathf.Max(RimH + Over, DustAt(p.x, p.z) + OverDust));
            return Mathf.Max(floor, transform.TransformPoint(p).y);
        }
    }
}
