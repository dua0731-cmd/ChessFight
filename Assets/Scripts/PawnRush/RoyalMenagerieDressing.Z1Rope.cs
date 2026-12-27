using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using T = ChessFight.PawnRush.RoyalMenagerieTimes;

namespace ChessFight.PawnRush
{
    // Zone 1's meat ropes, tied to the lumps (R1121 map production, 2026-12-21: the user, having played it, "호랑이 구간에
    // 줄이 고기랑 매달려 있지 않고 바닥에 줄이 따로 놀아 상호작용 시켜"). The rope used to be part of RM_Z1_Lines, lying still
    // in its groove while the lump slid over it; from 12-21 every line's rope was a thin smooth tube with a rope's picture on it.
    // 12-27, the user: "고기 달린 줄이 좀 더 자연스럽게 되게 해줬으면 좋겠어 좀 더 두껍고 고기 줄 같은 느낌으로". It is as thick as the
    // rope on the winch's drum now (13 cm, 7 before), of three strands that are really there (Fx/RM_MeatRope.shader), and it
    // hangs as a rope does: from over the drum's top it comes down in a bow, over the trestle's front rail, to its groove; it
    // lies there with a little snake in it while it is slack; pulled (the winch hauling the lump up, the tiger tearing at it) it
    // draws straight and comes off the ground, and as the pull comes or goes a wave runs up it from the lump. From the lump it
    // goes on along the groove and up to its coil on the post by the rail. Its lay runs with the lump, so the lump is towed by
    // it. While a tiger has the lump in its mouth the rope goes where that is.
    // A picture of the clock-driven lump only (the same on every PC): nothing to send online, no colliders, and nothing of when
    // or where the tigers run is any different.
    public sealed partial class RoyalMenagerieDressing
    {
        static readonly Action<RoyalMenagerieDressing> TigerZoneRopes = d =>
        {
            var shader = Resources.Load<Shader>("RoyalMenagerie/Fx/RM_MeatRope");
            var rope = d.Library("RM | rope");
            if (shader == null || rope == null) return;
            var look = new Material(shader) { name = "RM meat rope" };
            look.SetTexture("_BaseMap", rope.GetTexture("_BaseMap"));
            look.SetTextureScale("_BaseMap", rope.GetTextureScale("_BaseMap"));
            var tigers = d.GetComponentsInChildren<MeatLineTiger>(true);
            for (int k = 0; k < T.LineB.Length; k++)
            {
                var meats = d.FindAll("RM meat " + k);
                if (meats.Count == 0 || meats[0].parent == null) continue;
                var go = new GameObject("RM meat rope " + k + " (model)");
                go.transform.SetParent(meats[0].parent, false);
                go.AddComponent<MeatLineRope>().Configure(k, meats[0], tigers.FirstOrDefault(t => t.Index == k), look);
            }
        };

        // One line's rope (see above). Runs after the tiger has placed the meat it holds (TigerMotion, 1090; at 200 the rope
        // came a frame behind it, 12-22).
        [DefaultExecutionOrder(1095)]
        public sealed class MeatLineRope : MonoBehaviour
        {
            // The points along it (RM_MeatRope.shader has the same numbers): from the winch to the lump, across it, on to the post.
            const int Winch = 96, Ham = 3, Rail = 61, Points = Winch + Ham + Rail;
            const float Warp = .45f;                    // the points of a stretch lie closer at its ends
            const float Radius = .065f, Lift = .054f;   // half its thickness; its middle over the ground it lies on (a little sunk in)
            // Where it is tied, in the lump stand's frame (the model's: Blender x, y, z -> x, z, y): under the lashing on the
            // bone, under the ham's rope ring. The one toward the winch takes the winch's rope.
            static readonly Vector3 TieBone = new Vector3(.41f, -.07f, 0f), TieHam = new Vector3(0f, -.27f, 0f);
            // The winch (rm_t0_winch.py): its axle, the coil's middle round it, its trestle's front rail; the coil on the post.
            const float AxleR = T.WinchR - .45f, AxleUp = 1.3f, Coil = .404f, RailAt = .6f, RailTop = -.09f;
            const float PostR = T.RailR + .45f, PostUp = .47f, PostSide = .15f;
            // How a rope hangs between what it lies on: it bends upward no more than this (1/m; its weight over the pull on it).
            const float Slack = 1f, Taut = .075f, OnPost = 1.1f;
            const float Beat = .05f;                    // the pull on it is read at every twentieth of a second of the clock
            const float WaveV = 17f;                    // how fast a wave runs up it (m/s)
            const int Waves = 24;                       // the wave is worked out at so many places, WaveEvery metres apart
            const float WaveEvery = 1.25f;
            const int Idle = 4;                         // out of the camera's sight it is laid every fourth frame only

            static readonly int PointsId = Shader.PropertyToID("_Points"), CutId = Shader.PropertyToID("_Cut");
            static readonly Vector3[] near = Tube(620, 12), far = Tube(150, 6);

            int line;
            Transform meat, stand;
            MeatLineTiger tiger;
            Vector3 foot, away, right;                  // the line on the level: its lump at the rail, the way out, its right going down
            float[] land;                               // the ground's height along it, every Every metres from landFrom
            float landFrom;
            const float Every = .1f;
            readonly Vector4[] points = new Vector4[Points];
            readonly float[] o = new float[Winch], h = new float[Winch], v = new float[Winch], y = new float[Winch];
            readonly int[] hull = new int[Winch];
            readonly float[] pulls = new float[64];
            readonly long[] pullAt = new long[64];
            readonly float[] waves = new float[Waves];
            int laidAt = -1;
            Renderer[] views;
            MaterialPropertyBlock block;

            // How hard it is pulled now (0 lying slack - 1 drawn straight), and how far over the ground it comes at most (for the checks).
            public float Pulled { get; private set; }
            public float Highest { get; private set; }

            public void Configure(int k, Transform lump, MeatLineTiger beast, Material look)
            {
                line = k;
                meat = lump;
                tiger = beast;
                foot = T.LineSpot(k, 0f, 0f);
                Vector3 on = T.LineSpot(k, 10f, 0f) - foot, by = T.LineSpot(k, 0f, 1f) - foot;
                foot.y = on.y = by.y = 0f;
                away = on.normalized;
                right = by.normalized;
                landFrom = T.LineOut(k, PostR) - .5f;
                land = new float[Mathf.CeilToInt((T.LineOut(k, AxleR) + 1f - landFrom) / Every) + 2];
                for (int i = 0; i < land.Length; i++) land[i] = T.LineSpot(k, landFrom + i * Every, 0f).y;
                for (int i = 0; i < pullAt.Length; i++) pullAt[i] = long.MinValue;

                var bounds = new Bounds(Spot(landFrom, 0f, 0f), Vector3.zero);
                for (int i = 0; i < land.Length; i += 5) bounds.Encapsulate(Spot(landFrom + i * Every, 0f, land[i]));
                bounds.Expand(new Vector3(3f, 3.4f, 3f));
                block = new MaterialPropertyBlock();
                views = new[] { View("RM meat rope, close", near, 620, 12, bounds, look), View("RM meat rope, far", far, 150, 6, bounds, look) };
                Lay();
                var group = gameObject.AddComponent<LODGroup>();
                group.SetLODs(new[] { new LOD(.5f, new[] { views[0] }), new LOD(CullBelow, new[] { views[1] }) });
                group.RecalculateBounds();
                float height = group.size / (2f * 13f * Mathf.Tan(LodFov * .5f * Mathf.Deg2Rad));     // from its middle: 13 m times the LOD bias
                group.SetLODs(new[] { new LOD(Mathf.Clamp(height, .02f, .99f), new[] { views[0] }), new LOD(.001f, new[] { views[1] }) });
            }

            Renderer View(string called, Vector3[] rings, int count, int sides, Bounds bounds, Material look)
            {
                var go = new GameObject(called);
                go.transform.SetParent(transform, false);
                var tris = new int[(count - 1) * sides * 6];
                for (int i = 0, n = 0; i < count - 1; i++)
                    for (int j = 0; j < sides; j++)
                    {
                        int a = i * (sides + 1) + j, b = a + 1, c = a + sides + 1, e = c + 1;
                        tris[n++] = a; tris[n++] = b; tris[n++] = c;
                        tris[n++] = b; tris[n++] = e; tris[n++] = c;
                    }
                var mesh = new Mesh { name = called + " " + line };
                mesh.vertices = rings;
                mesh.triangles = tris;
                mesh.bounds = bounds;
                mesh.UploadMeshData(false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterial = look;
                return r;
            }

            // The rope's rings before they are laid (the shader's x, y, z): 12 round, four to a strand, its back and its creases
            // (they wind with the strands), or 6 round and plain for far off.
            static Vector3[] Tube(int count, int sides)
            {
                bool strands = sides >= 12;
                var rings = new Vector3[count * (sides + 1)];
                for (int i = 0; i < count; i++)
                    for (int j = 0; j <= sides; j++)
                    {
                        float d = (j % 4 / 4f - .5f) * 2f * Mathf.PI / 3f;
                        float r = strands ? .48f * Mathf.Cos(d) + Mathf.Sqrt(.56f * .56f - .48f * .48f * Mathf.Sin(d) * Mathf.Sin(d)) : -.95f;
                        rings[i * (sides + 1) + j] = new Vector3(i / (float)(count - 1), 2f * Mathf.PI * j / sides, r);
                    }
                return rings;
            }

            void LateUpdate()
            {
                if ((Time.frameCount + line) % Idle == 0 || Seen()) Lay();
            }

            static readonly Plane[] sight = new Plane[6];
            static int sightAt = -1;
            static bool sighted;

            bool Seen()
            {
                if (sightAt != Time.frameCount)
                {
                    sightAt = Time.frameCount;
                    var eye = Camera.main;
                    sighted = eye != null;
                    if (sighted) GeometryUtility.CalculateFrustumPlanes(eye, sight);
                }
                return !sighted || views == null || GeometryUtility.TestPlanesAABB(sight, views[0].bounds);
            }

            Vector3 Spot(float outward, float side, float height)
            {
                Vector3 p = foot + away * outward + right * side;
                p.y = height;
                return p;
            }

            float Land(float outward)
            {
                float at = Mathf.Clamp((outward - landFrom) / Every, 0f, land.Length - 1.001f);
                int i = (int)at;
                return Mathf.Lerp(land[i], land[i + 1], at - i);
            }

            // ---- the pull on it. The winch hauls while the lump goes up its line in nobody's mouth, the tiger while it drags it
            // down it; let down, the lump only just keeps it from lying quite slack.
            float PullAt(long beat)
            {
                int i = (int)(((beat % pulls.Length) + pulls.Length) % pulls.Length);
                if (pullAt[i] == beat) return pulls[i];
                double t = beat * (double)Beat;
                var now = T.TigerLump(line, T.TigerNow(line, t));
                var was = T.TigerLump(line, T.TigerNow(line, t - Beat));
                float up = (now.m - was.m) / Beat;
                float free = up > 0f ? Mathf.Clamp01(up / 3f) : .34f * Mathf.Clamp01(-up / 2f), held = Mathf.Clamp01((-up - .1f) / 1.1f);
                pullAt[i] = beat;
                return pulls[i] = Mathf.Lerp(free, held, now.held);
            }

            // ... over the last of it: `ago` s before now, evened out over `over` s.
            float Pull(double clock, float ago, float over)
            {
                const int Taps = 5;
                float sum = 0f;
                for (int n = 0; n < Taps; n++)
                {
                    double at = (clock - ago - over * n / Taps) / Beat;
                    long beat = (long)Math.Floor(at);
                    sum += Mathf.Lerp(PullAt(beat), PullAt(beat + 1), (float)(at - beat));
                }
                return sum / Taps;
            }

            static float Smooth(float s)
            {
                s = Mathf.Clamp01(s);
                return s * s * (3f - 2f * s);
            }

            static float Closer(float t) => t - Warp * Mathf.Sin(2f * Mathf.PI * t) / (2f * Mathf.PI);

            // ---- the rope as it is this frame
            void Lay()
            {
                if (meat == null || land == null) return;
                laidAt = Time.frameCount;
                if (stand == null) stand = meat.Find("RM meat stand " + line);
                var host = transform.parent;
                var tie = stand != null ? stand : meat;
                Vector3 bone = host.InverseTransformPoint(tie.TransformPoint(TieBone)), ham = host.InverseTransformPoint(tie.TransformPoint(TieHam));
                T.OnLine(line, bone, out float boneOut, out _);
                T.OnLine(line, ham, out float hamOut, out _);
                float first = Smooth((boneOut - hamOut + .15f) / .3f);            // (carried round, its bone may lie across or away)
                Vector3 up = Vector3.Lerp(ham, bone, first), down = Vector3.Lerp(bone, ham, first);

                double clock = tiger != null ? tiger.DrawnClock : 0.0;
                bool runs = tiger != null;
                Pulled = runs ? Smooth(Pull(clock, 0f, .22f) * 1.15f) : 0f;

                T.OnLine(line, up, out float upOut, out float upSide);
                T.OnLine(line, down, out float downOut, out float downSide);
                float axle = T.LineOut(line, AxleR), post = T.LineOut(line, PostR);
                Highest = 0f;

                // from the winch: over what is under it - the coil it comes off, the trestle's front rail, the ground
                float axleY = Land(axle) + AxleUp, start = axle + .23f, sway = Mathf.Lerp(2.6f, 6f, Pulled);
                float bend = Slack * Mathf.Pow(Taut / Slack, Pulled);
                for (int i = 0; i < Winch; i++)
                {
                    float at = o[i] = Mathf.Lerp(start, upOut, Closer(i / (float)(Winch - 1))), x = axle - at;
                    h[i] = Land(at) + Lift;
                    float round = Coil + .04f * Mathf.Clamp01((x + .2f) / .35f);
                    if (Mathf.Abs(x) < round * .97f) h[i] = Mathf.Max(h[i], axleY + Mathf.Sqrt(round * round - x * x));
                    if (Mathf.Abs(x - RailAt) < .09f) h[i] = Mathf.Max(h[i], axleY + RailTop);
                }
                h[Winch - 1] = Mathf.Max(up.y, Land(upOut) + Lift * .6f);
                Hang(bend, Winch);
                float tied = o[Winch - 1], along = 0f;
                sway = Mathf.Clamp(start - tied, .01f, sway);         // the lump swung aside takes the rope with it, not its end on the drum
                Vector3 before = Vector3.zero;
                bool waving = false;
                for (int i = 0; runs && i < Waves; i++)
                {
                    float ago = i * WaveEvery / WaveV;
                    waves[i] = Pull(clock, ago, .1f) - Pull(clock, ago + .1f, .22f);
                    waving |= Mathf.Abs(waves[i]) > .001f;
                }
                for (int i = Winch - 1; i >= 0; i--)
                {
                    float d = o[i] - tied, low = Land(o[i]) + Lift, lies = Mathf.Clamp01(1f - (y[i] - low) / .12f);
                    float height = y[i];
                    // the pull coming or going runs up it as a wave
                    if (waving && d > .05f && x0(o[i]) > 1.2f)
                    {
                        float place = Mathf.Min(d / WaveEvery, Waves - 1.001f);
                        float wave = Mathf.Lerp(waves[(int)place], waves[(int)place + 1], place - (int)place);
                        height = Mathf.Max(Mathf.Min(low, height), height + .2f * wave * Smooth(d / 1.2f) * Smooth((x0(o[i]) - 1.2f) / 2f) * Mathf.Exp(-d / 14f));
                    }
                    float side = upSide * Smooth(1f - d / sway) + Snake(d) * lies * (1f - Pulled) * Smooth(d / 1.5f);
                    Vector3 p = Spot(o[i], side, height);
                    if (i < Winch - 1) along += (p - before).magnitude;
                    before = p;
                    points[i] = new Vector4(p.x, p.y, p.z, along);
                    if (x0(o[i]) > 3.4f && d > 2f) Highest = Mathf.Max(Highest, height - low);
                }

                // across the lump, from the one tie to the other
                along = 0f;
                before = Point(Winch - 1);
                float floor = Land(downOut) + Lift * .6f;
                for (int i = 1; i <= Ham; i++)
                {
                    Vector3 p = Vector3.Lerp(before, down, i / (float)Ham);
                    if (i == Ham) p.y = Mathf.Max(down.y, floor); else p = Vector3.Lerp(up, down, i / (float)Ham);
                    points[Winch - 1 + i] = new Vector4(p.x, Mathf.Max(p.y, floor), p.z, -(up - down).magnitude * i / Ham);
                }
                along = points[Winch - 1 + Ham].w;
                before = Point(Winch - 1 + Ham);

                // on along the ground, and up to the coil on the post
                float end = post + PostSide * Mathf.Sign(downOut - post);
                for (int i = 0; i <= Rail; i++)
                {
                    float at = o[i] = Mathf.Lerp(downOut, end, Closer(i / (float)Rail));
                    h[i] = Land(at) + Lift;
                }
                h[0] = before.y;
                h[Rail] = Land(post) + PostUp;
                Hang(OnPost, Rail + 1);
                float aside = Mathf.Max(.01f, Mathf.Min(2.6f, Mathf.Abs(downOut - end)));    // (nor its end on the post)
                for (int i = 1; i <= Rail; i++)
                {
                    float d = Mathf.Abs(downOut - o[i]), low = Land(o[i]) + Lift;
                    float side = downSide * Smooth(1f - d / aside) + Snake(-d) * Mathf.Clamp01(1f - (y[i] - low) / .12f) * Smooth(d / 1.5f) * Smooth(Mathf.Abs(o[i] - end) / 1.2f);
                    Vector3 p = Spot(o[i], side, y[i]);
                    along -= (p - before).magnitude;
                    before = p;
                    points[Winch - 1 + Ham + i] = new Vector4(p.x, p.y, p.z, along);
                }

                float whole = (start - upOut) + Mathf.Max(.05f, Mathf.Abs(upOut - downOut)) + Mathf.Abs(downOut - end);
                float one = (start - upOut) / whole, two = 1f - Mathf.Abs(downOut - end) / whole;
                block.SetVectorArray(PointsId, points);
                block.SetVector(CutId, new Vector4(one, Mathf.Max(two, one + 1e-4f), 0f, 0f));
                foreach (var r in views) r.SetPropertyBlock(block);

                float x0(float at) => axle - at;
            }

            // Not dead straight where it lies slack: the same bends in the same places of the rope, wherever the lump is.
            float Snake(float d) => .050f * Mathf.Sin(d * 1.35f + line * 1.9f) * Mathf.Sin(d * .47f + line) + .018f * Mathf.Sin(d * 3.1f + line * .7f);

            // y: over h, bending up no more than `bend`, as low as that lets it be (its two ends where h has them).
            void Hang(float bend, int n)
            {
                for (int i = 0; i < n; i++)
                {
                    float s = Mathf.Abs(o[i] - o[0]);
                    v[i] = h[i] - bend * .5f * s * s;
                }
                int top = 0;
                for (int i = 0; i < n; i++)
                {
                    float s = Mathf.Abs(o[i] - o[0]);
                    while (top >= 2)
                    {
                        int a = hull[top - 2], b = hull[top - 1];
                        float sa = Mathf.Abs(o[a] - o[0]), sb = Mathf.Abs(o[b] - o[0]);
                        if ((v[b] - v[a]) * (s - sa) > (v[i] - v[a]) * (sb - sa)) break;
                        top--;
                    }
                    hull[top++] = i;
                }
                for (int e = 0; e < top - 1; e++)
                {
                    int a = hull[e], b = hull[e + 1];
                    float sa = Mathf.Abs(o[a] - o[0]), sb = Mathf.Abs(o[b] - o[0]);
                    for (int i = a; i <= b; i++)
                    {
                        float s = Mathf.Abs(o[i] - o[0]);
                        y[i] = Mathf.Lerp(v[a], v[b], (s - sa) / Mathf.Max(1e-5f, sb - sa)) + bend * .5f * s * s;
                    }
                }
            }

            Vector3 Point(int i) => new Vector3(points[i].x, points[i].y, points[i].z);

            // For the checks: how near its middle comes to a place in the section's frame, and how far under the ground it is anywhere.
            public float Near(Vector3 place)
            {
                if (laidAt != Time.frameCount) Lay();
                float best = float.MaxValue;
                for (int i = 0; i < Points - 1; i++)
                {
                    Vector3 a = Point(i), d = Point(i + 1) - a;
                    float t = Mathf.Clamp01(Vector3.Dot(place - a, d) / Mathf.Max(1e-8f, d.sqrMagnitude));
                    best = Mathf.Min(best, (a + d * t - place).magnitude);
                }
                return best;
            }

            public float Under()
            {
                float worst = 0f;
                for (int i = 0; i < Points; i++) worst = Mathf.Max(worst, T.OnGround(Point(i)).y - points[i].y);
                return worst;
            }

            public Vector3 DrumEnd => Point(0);
            public Vector3 PostEnd => Point(Points - 1);
            public Vector3 PointAt(int i) => Point(i);
            public const int Count = Points;
        }
    }
}
