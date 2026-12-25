using System.Collections.Generic;
using ChessFight.Game;
using ChessFight.Gameplay;
using UnityEngine;
using B = ChessFight.PawnRush.RookRampartBuilder;
using T = ChessFight.PawnRush.RookRampartTimes;

namespace ChessFight.PawnRush
{
    // The rook rampart's cloth (R1153, 2026-12-24; the map skill: a cloth is never modelled stiff - the user 11-07 "천도 마찬가지로
    // 흐느적 거리는게 없잖아" - its picture comes from Codex and its waving from code, as the drill yard's flags): the king's banner on
    // the inner gatehouse, climbed in two lengths; the three pennants on that roof, which stream a second before every gust; and a
    // pennant on each of its two blue roofs, as in the concept the user picked. Royal blue is the concept's one accent colour.
    //  - Pictures only: what is held is the builder's flat plate, untouched. The banner's cloth lies on the builder's chain of
    //    strips (KingsBanner bends it, the hinge billows it), at most Off + Fold + Wave in front of the plate. (The plate gets one
    //    thing here: while a gust holds it up, the follow camera looks past it.)
    //  - All of it is a function of the devices' clock: every PC sees the same cloth, and the pennants' warning is the builder's
    //    (RampartPennants: windy or not), only that they rise and sink instead of jumping.
    //  - One picture for all (RR_Banner): its upper half is the banner's upper length, its lower half the lower one, the pennants
    //    take their blue from between its border and its crown.
    [DefaultExecutionOrder(1100)]   // after the builder's movers have turned the strips
    public sealed class RookRampartFlags : MonoBehaviour
    {
        public static bool Enabled = true;   // off: the grey box's cloth and flags stay
        const string Lower = "RR king's banner lower", Upper = "RR king's banner upper", PennantName = "RR pennant", PennantCloth = "RR pennant cloth";
        const float DrawDistance = 150f;     // the cloth stands still farther away

        // The banner: its pole's radius with the cloth on it, how far the cloth lies in front of the plate, its folds at rest, the
        // wave that runs down it in the wind (metres).
        const float Rod = .105f, RodY = .05f, Off = .035f, Fold = .06f, Wave = .035f;
        const int Across = 16, Over = 5, Down = 20;

        // A cloth as a net of points, drawn from both sides: columns to the right of whoever faces it, rows down.
        sealed class Cloth
        {
            public readonly int cols, rows;
            public readonly Vector3[] net;
            readonly Vector3[] points, normals;
            readonly Mesh mesh;
            readonly Renderer view;

            public bool Seen => view != null && view.isVisible;

            public Cloth(string name, Transform under, Vector3 at, int cols, int rows, Material material, System.Func<float, float, Vector2> picture)
            {
                this.cols = cols;
                this.rows = rows;
                int w = cols + 1, n = w * (rows + 1);
                net = new Vector3[n];
                points = new Vector3[2 * n];
                normals = new Vector3[2 * n];
                var uv = new Vector2[2 * n];
                for (int r = 0; r <= rows; r++)
                    for (int c = 0; c <= cols; c++) uv[r * w + c] = uv[n + r * w + c] = picture((float)c / cols, (float)r / rows);
                var tris = new int[12 * cols * rows];
                int k = 0;
                for (int r = 0; r < rows; r++)
                    for (int c = 0; c < cols; c++)
                    {
                        int a = r * w + c, b = a + 1, d = a + w, e = d + 1;
                        tris[k++] = a; tris[k++] = b; tris[k++] = e; tris[k++] = a; tris[k++] = e; tris[k++] = d;
                        tris[k++] = n + a; tris[k++] = n + e; tris[k++] = n + b; tris[k++] = n + a; tris[k++] = n + d; tris[k++] = n + e;
                    }
                mesh = new Mesh { name = name, hideFlags = HideFlags.DontSave };
                mesh.MarkDynamic();
                mesh.vertices = points;
                mesh.uv = uv;
                mesh.triangles = tris;
                var go = new GameObject(name);
                go.transform.SetParent(under, false);
                go.transform.localPosition = at;
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                view = go.AddComponent<MeshRenderer>();
                view.sharedMaterial = material;
            }

            public void Show()
            {
                int w = cols + 1, n = net.Length;
                for (int r = 0; r <= rows; r++)
                    for (int c = 0; c <= cols; c++)
                    {
                        int i = r * w + c;
                        var right = net[r * w + Mathf.Min(c + 1, cols)] - net[r * w + Mathf.Max(c - 1, 0)];
                        var down = net[Mathf.Min(r + 1, rows) * w + c] - net[Mathf.Max(r - 1, 0) * w + c];
                        var normal = Vector3.Cross(right, down).normalized;
                        points[i] = points[n + i] = net[i];
                        normals[i] = normal;
                        normals[n + i] = -normal;
                    }
                mesh.vertices = points;
                mesh.normals = normals;
                mesh.RecalculateBounds();
            }

            public void Drop()
            {
                if (mesh != null) Destroy(mesh);
            }
        }

        sealed class Length
        {
            public Transform hinge;
            public Transform[] strips;
            public float strip;          // one strip's length
            public Vector2[] joints;     // where the strips meet, in the hinge's frame (x, y)
            public Cloth cloth;
            public CameraSeeThrough plate;   // what is held: the follow camera looks past it while the gust holds it up
        }

        sealed class Pennant
        {
            public Cloth cloth;
            public float long_, half, phase, least;   // least: the wind it always has
        }

        readonly List<Length> lengths = new List<Length>();
        readonly List<Pennant> pennants = new List<Pennant>();

        /// <summary>The grey pieces the cloth stands for: a name's start then '*', or a name.</summary>
        public static readonly string[] Covers = { Lower + " strip*", Upper + " strip*", PennantCloth };

        public int Count => lengths.Count + pennants.Count;

        public static RookRampartFlags AddTo(GameObject content, Material material)
        {
            var flags = content.GetComponent<RookRampartFlags>();
            if (flags != null || material == null) return flags;
            flags = content.AddComponent<RookRampartFlags>();
            flags.Hang(material);
            return flags;
        }

        void Hang(Material material)
        {
            Banner(Upper, material, 1f, .5f);
            Banner(Lower, material, .5f, 0f);
            var poles = new List<Transform>();
            Find(transform, PennantName, poles);
            foreach (var pole in poles) Fly(pole.parent, pole.localPosition, 2f, .4f, 0f, material);
            // the two blue roofs' own (outfit.statics puts their poles up): a breeze up there never quite dies, they warn of nothing
            foreach (float side in new[] { -1f, 1f }) Fly(transform, new Vector3(side * RoofX, RoofPoleTop - .55f, RoofZ), 2.6f, .5f, .6f, material);
            Pose(ObstacleClock.Now, true);
        }

        const float RoofX = 9.75f, RoofZ = 105f, RoofPoleTop = 44.2f;   // ArtSource/PawnRush/RookRampartModels/join/outfit.py ROOF

        void Banner(string name, Material material, float top, float bottom)
        {
            var found = new List<Transform>();
            Find(transform, name, found);
            foreach (var hinge in found)
            {
                var strips = new List<Transform>();
                for (var t = hinge.Find(name + " strip 1"); t != null; t = t.Find(name + " strip " + (strips.Count + 1))) strips.Add(t);
                if (strips.Count < 2) continue;
                float strip = -strips[1].localPosition.y;
                var length = new Length { hinge = hinge, strips = strips.ToArray(), strip = strip, joints = new Vector2[strips.Count + 1] };
                float share = (float)Over / (Over + Down);   // what lies over the pole shows the picture's top edge
                length.cloth = new Cloth(name + " (cloth)", hinge, Vector3.zero, Across, Over + Down, material,
                                         (u, v) => new Vector2(u, Mathf.Lerp(top - .002f, bottom + .002f, Mathf.InverseLerp(share, 1f, v))));
                var plate = hinge.Find(name + " cloth");
                if (plate != null)
                {
                    length.plate = plate.gameObject.AddComponent<CameraSeeThrough>();
                    length.plate.enabled = false;
                }
                lengths.Add(length);
            }
        }

        void Fly(Transform under, Vector3 at, float long_, float half, float least, Material material)
        {
            // a plain blue spot of the banner's picture, between its border and its crown
            var cloth = new Cloth(PennantName + " (cloth)", under, at, 14, 6, material, (u, v) => new Vector2(Mathf.Lerp(.065f, .155f, u), Mathf.Lerp(.95f, .6f, v)));
            pennants.Add(new Pennant { cloth = cloth, long_ = long_, half = half, least = least, phase = pennants.Count * 1.7f });
        }

        static void Find(Transform t, string name, List<Transform> into)
        {
            if (t.name == name) { into.Add(t); return; }
            for (int i = 0; i < t.childCount; i++) Find(t.GetChild(i), name, into);
        }

        // Lifted by a gust a length swings between the camera and whoever waits beside it on the ledge, as everyone does there: the view
        // leapt in to it and out again at every gust. So the camera looks past it then, as past a charging carriage. Hanging, it is a wall.
        const float Lifted = 2f;   // degrees

        void LateUpdate()
        {
            bool lifted = T.BannerAngle(ObstacleClock.Now) > Lifted;
            foreach (var length in lengths)
                if (length.plate != null && length.plate.enabled != lifted) length.plate.enabled = lifted;
            var eye = Camera.main;
            bool near = eye == null || (eye.transform.position - transform.TransformPoint(new Vector3(B.GateHX0, B.GateY, RoofZ))).sqrMagnitude < DrawDistance * DrawDistance;
            Pose(ObstacleClock.Now, !near);
        }

        // still: only what has not been laid yet (far away nobody sees it move).
        bool laid;

        void Pose(double time, bool still)
        {
            if (still && laid) return;
            laid = true;
            float t = (float)T.Mod(time, 1000.0), wind = Wind(time);
            foreach (var length in lengths) Drape(length, t, wind);
            foreach (var pennant in pennants) Stream(pennant, t, Mathf.Max(wind, pennant.least));
        }

        // 0 calm .. 1 blowing: up within a third of a second when the builder's pennants begin to stream (a second before the
        // banner billows), down in the second after the gust.
        static float Wind(double time)
        {
            float u = (float)T.Mod(time, T.GustCycle), end = T.GustWarn + T.GustOut + T.GustHold + T.GustBack;
            return u < end ? T.Ease(u / .35f) : 1f - T.Ease((u - end) / 1f);
        }

        // ------------------------------------------------------------------ the king's banner

        void Drape(Length length, float t, float wind)
        {
            var cloth = length.cloth;
            var hinge = length.hinge;
            int n = length.strips.Length;
            for (int i = 0; i < n; i++) length.joints[i] = hinge.InverseTransformPoint(length.strips[i].position);
            length.joints[n] = hinge.InverseTransformPoint(length.strips[n - 1].TransformPoint(new Vector3(0f, -length.strip, 0f)));
            float width = B.BannerW, all = n * length.strip;
            int w = cloth.cols + 1;
            for (int r = 0; r <= cloth.rows; r++)
            {
                // the middle line: over the pole from behind, then down the strips
                Vector2 at, out_;
                float down = 0f, off = 0f;
                if (r <= Over)
                {
                    float a = r == 0 ? 0f : 180f * (r - 1f) / (Over - 1f) * Mathf.Deg2Rad;
                    out_ = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                    at = new Vector2(0f, RodY) + out_ * Rod - (r == 0 ? new Vector2(0f, .16f) : Vector2.zero);
                }
                else
                {
                    float k = (r - Over) / (float)Down;
                    down = k * all;
                    Along(length.joints, k * n, out at, out var way);
                    out_ = new Vector2(way.y, -way.x);   // away from the wall
                    off = Mathf.Lerp(Rod, Off, T.Ease(down / .7f));
                }
                float rest = Fold * T.Ease(down / 1.8f), run = Wave * wind * T.Ease(down / 1.2f);
                for (int c = 0; c <= cloth.cols; c++)
                {
                    float u = (float)c / cloth.cols;
                    float fold = .62f * Mathf.Sin(2f * Mathf.PI * (2.15f * u + .07f) + .35f * Mathf.Sin(t * .9f)) + .38f * Mathf.Sin(2f * Mathf.PI * (3.9f * u + .31f) - t * .7f);
                    float wave = Mathf.Sin(2f * Mathf.PI * (1.1f * u + .45f * down) - t * 7.5f);
                    float edge = r > Over && (c == 0 || c == cloth.cols) ? .015f : 0f;   // the hems turn in a little
                    var p = at + out_ * (off + rest * fold + run * wave - edge);
                    cloth.net[r * w + c] = new Vector3(p.x, p.y, width * (.5f - u));
                }
            }
            cloth.Show();
        }

        // A smooth line through the strips' joints, at q strips from the top, and which way it goes there.
        static void Along(Vector2[] joints, float q, out Vector2 at, out Vector2 way)
        {
            int last = joints.Length - 1, i = Mathf.Clamp((int)q, 0, last - 1);
            float f = q - i;
            Vector2 p1 = joints[i], p2 = joints[i + 1], p0 = i > 0 ? joints[i - 1] : 2f * p1 - p2, p3 = i + 2 <= last ? joints[i + 2] : 2f * p2 - p1;
            Vector2 a = 2f * p1, b = p2 - p0, c = 2f * p0 - 5f * p1 + 4f * p2 - p3, d = -p0 + 3f * p1 - 3f * p2 + p3;
            at = .5f * (a + b * f + c * (f * f) + d * (f * f * f));
            way = (b + c * (2f * f) + d * (3f * f * f)).normalized;
        }

        // ------------------------------------------------------------------ the pennants

        // Limp, the cloth sinks down along the pole in folds; in the wind it streams west (-x), a wave running to its split end.
        static void Stream(Pennant p, float t, float wind)
        {
            var cloth = p.cloth;
            int w = cloth.cols + 1;
            float slack = 1f - wind, fall = (62f * slack + 5f * wind + 3f * slack * Mathf.Sin(t * 1.1f + p.phase)) * Mathf.Deg2Rad;
            float cos = Mathf.Cos(fall), sin = Mathf.Sin(fall);
            for (int c = 0; c <= cloth.cols; c++)
            {
                float s = (float)c / cloth.cols, half = p.half * Mathf.Lerp(1f, .66f, s);
                float wave = .085f * p.long_ * s * Mathf.Sin(2f * Mathf.PI * 1.25f * s - t * 12f + p.phase) * wind;
                for (int r = 0; r <= cloth.rows; r++)
                {
                    float h = 1f - 2f * r / cloth.rows;   // 1 the upper edge, -1 the lower
                    float far = p.long_ * s * (1f - .2f * (1f - Mathf.Abs(h)) * s * s * s);
                    float y = half * h * (1f - .45f * slack * s) - far * sin;
                    float z = wave + slack * .09f * s * Mathf.Sin(5f * h + 3f * s + p.phase + .4f * Mathf.Sin(t * .8f + p.phase));
                    cloth.net[r * w + c] = new Vector3(-.05f - far * cos, y, z);
                }
            }
            cloth.Show();
        }

        void OnDestroy()
        {
            foreach (var length in lengths) length.cloth.Drop();
            foreach (var pennant in pennants) pennant.cloth.Drop();
        }
    }
}
