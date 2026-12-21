using System.Collections.Generic;
using ChessFight.Gameplay;
using UnityEngine;
using UnityEngine.Rendering;
using T = ChessFight.PawnRush.RoyalMenagerieTimes;

namespace ChessFight.PawnRush
{
    // Real grass blades on the tigers' hill (R1121, 2026-12-21; the user: "뭔가 텍스쳐 같은 느낌이 강해 이걸 표현할 기술
    // 자체적으로 만들 수 있어" -> "시험 한 조각 만들기" -> "언덕 전체로 넓히기"). Over the whole hill (bearings HillB0 ..
    // HillB1, the bank's foot to the tier's wall); the tufts are not sown where the blades grow.
    //   - One 1 m patch of blades as three meshes (near: 180 blades of 5 triangles; middle: the first 70 of them, 3 triangles;
    //     far: the first 28, 1 triangle), drawn GPU-instanced for every camera (RenderPipelineManager.beginCameraRendering)
    //     at every 1 m cell of the hill, the mesh by the cell's distance (Near / Mid / Far), cells off screen skipped. Each
    //     cell turned a quarter at random.
    //   - No popping where a cell changes mesh (12-21, the user: "너무 LOD가 그때그때 바껴서 빨리 바뀌어 밀도랑 무게를 낮추고
    //     바뀌는 현상을 적게 해"): the three meshes are the same blades, the smaller ones only the first of them, and the
    //     shader thins the blades smoothly with the distance (each blade has a rank; a blade shrinks away as the share kept
    //     falls below its rank, the kept ones widen to cover), so the blades a smaller mesh leaves out are already gone a
    //     metre before the cell changes to it.
    //   - The shader (Art/RoyalMenagerie/Shaders/RM_HillBlades.shader) stands each blade on the ground and keeps it off the
    //     grooves by a mask texture made here from the builder's own numbers (T.Ground, the lines' bearings), colours it
    //     from the hill's lawn under it, bends it in the wind and lays it down where a tiger or a pawn stands (the pushers:
    //     each tiger now and where it was the last two half-metres, fading, so the grass gets up behind it).
    // A picture only: no colliders, nothing sent; the tigers already move on the shared clock, the wind is each PC's own.
    public sealed partial class RoyalMenagerieDressing
    {
        public static bool BladesOn = true;
        // where the validation's blade pictures look: the first test piece's middle, on the bank and the top, two meat lines
        public static readonly Vector3 BladeShotCentre = T.P(247f, 42f);
        public HillBlades Blades;

        // false when this machine cannot draw them (no instancing, no material): the tufts grow instead
        bool SowBlades(Transform frame)
        {
            var material = Resources.Load<Material>(MaterialFolder + "RM_HillBlades");
            if (material == null || !SystemInfo.supportsInstancing) return false;
            var go = new GameObject("RM hill blades (model)");
            go.transform.SetParent(frame, false);
            Blades = go.AddComponent<HillBlades>();
            Blades.Configure(frame, material, GetComponentsInChildren<MeatLineTiger>(true));
            return true;
        }

        public sealed class HillBlades : MonoBehaviour
        {
            // the whole hill, lighter again after the user's look (12-21): 180 / 70 / 28 blades to 8 / 18 / 34 m (were 240 / 100 /
            // 40 to 10 / 22 / 40), the shader's shrink 28 .. 34 m (RM_HillBlades.mat). Every blade kept to ThinFrom; the share
            // kept falls to the middle mesh's a metre before Near, to the far mesh's a metre before Mid.
            public const float Near = 8f, Mid = 18f, Far = 34f, ThinFrom = 3f, MaskTexel = .12f, PatchSize = 1f;
            public static readonly int[] BladesPerPatch = { 180, 70, 28 };
            static readonly int[] Segments = { 3, 2, 1 };
            public static int ForceLod = -1;    // the validation: every cell with the near mesh (same thinning), to see what changing meshes changes
            const int MaxPushers = 32, Batch = 511;
            static readonly Vector2 WindDir = new Vector2(.9f, .44f).normalized;

            static readonly int MaskId = Shader.PropertyToID("_RMHillMask"), RectId = Shader.PropertyToID("_RMHillMaskRect"),
                                OriginId = Shader.PropertyToID("_RMHillOrigin"), WindId = Shader.PropertyToID("_RMWindDir"),
                                PushersId = Shader.PropertyToID("_RMPushers"), PusherCountId = Shader.PropertyToID("_RMPusherCount"),
                                ThinId = Shader.PropertyToID("_RMBladeThin"), KeepId = Shader.PropertyToID("_RMBladeKeep");

            Transform frame;
            Material material;
            readonly Mesh[] lods = new Mesh[3];
            Texture2D mask;
            Vector4 rect;
            float boxX0, boxX1, boxZ0, boxZ1;
            Bounds localBounds;
            readonly List<Vector3> cells = new List<Vector3>();       // frame-local, on the ground
            readonly List<Quaternion> turns = new List<Quaternion>();
            readonly Matrix4x4[][] buffers = { new Matrix4x4[Batch], new Matrix4x4[Batch], new Matrix4x4[Batch] };
            readonly List<Matrix4x4>[] drawn = { new List<Matrix4x4>(), new List<Matrix4x4>(), new List<Matrix4x4>() };
            readonly Plane[] planes = new Plane[6];

            sealed class Walker { public Transform t; public float radius; public Vector3 last; public readonly List<Vector4> trail = new List<Vector4>(); }
            readonly List<Walker> tigers = new List<Walker>();
            readonly List<Walker> pawns = new List<Walker>();
            readonly Vector4[] pushers = new Vector4[MaxPushers];
            float nextPawnLook;

            public int Cells => cells.Count;
            public int Pushers { get; private set; }
            public int[] LastDrawn { get; } = new int[3];
            public int LastTriangles { get; private set; }
            public bool MaskReady => mask != null;

            public void Configure(Transform sectionFrame, Material shared, MeatLineTiger[] all)
            {
                frame = sectionFrame;
                material = new Material(shared) { name = "RM hill blades", enableInstancing = true };
                for (int k = 0; k < 3; k++) lods[k] = Patch(BladesPerPatch[k], Segments[k]);
                foreach (var t in all) tigers.Add(new Walker { t = t.transform, radius = 1.25f, last = t.transform.position });
                BuildMask();
                var rnd = new System.Random(77);
                Vector3 lo = Vector3.positiveInfinity, hi = Vector3.negativeInfinity;
                // a cell wherever its middle or a corner may grow grass (the mask cuts the edges finely)
                for (float x = boxX0 + PatchSize * .5f; x < boxX1; x += PatchSize)
                    for (float z = boxZ0 + PatchSize * .5f; z < boxZ1; z += PatchSize)
                    {
                        bool grows = false;
                        for (int c = 0; c < 5 && !grows; c++)
                        {
                            var q = new Vector3(x + (c == 0 ? 0f : (c & 1) == 0 ? -.6f : .6f), 0f, z + (c == 0 ? 0f : c < 3 ? -.6f : .6f));
                            grows = Allowed(T.Radius(q), Hill(T.Bearing(q))) > 0f;
                        }
                        if (!grows) continue;
                        var p = new Vector3(x, 0f, z);
                        float r = T.Radius(p), b = Hill(T.Bearing(p));
                        p.y = T.Ground(Mathf.Clamp(r, 0f, T.TierR1), Mathf.Clamp(b, HillB0, HillB1));
                        cells.Add(p);
                        turns.Add(Quaternion.Euler(0f, 90f * rnd.Next(4), 0f));
                        lo = Vector3.Min(lo, p); hi = Vector3.Max(hi, p);
                    }
                if (cells.Count > 0) localBounds = new Bounds((lo + hi) * .5f, hi - lo + new Vector3(PatchSize + 2f, 2f, PatchSize + 2f));
            }

            static float Hill(float b) => b < 0f ? b + 360f : b;

            void OnEnable() => RenderPipelineManager.beginCameraRendering += Draw;
            void OnDisable() => RenderPipelineManager.beginCameraRendering -= Draw;

            void OnDestroy()
            {
                if (mask != null) Destroy(mask);
                foreach (var m in lods) if (m != null) Destroy(m);
                if (material != null) Destroy(material);
            }

            // ------------------------------------------------------------------ the patch

            // the first `blades` of the near mesh's blades (one seed, the same draws for every blade), rank = place among them
            static Mesh Patch(int blades, int segments)
            {
                var rnd = new System.Random(1121);
                float R() => (float)rnd.NextDouble();
                var verts = new List<Vector3>();
                var uv0 = new List<Vector2>();
                var uv1 = new List<Vector4>();
                var uv2 = new List<Vector2>();
                var tris = new List<int>();
                for (int i = 0; i < blades; i++)
                {
                    var root = new Vector3((R() - .5f) * PatchSize, 0f, (R() - .5f) * PatchSize);
                    var shape = new Vector4(R() * Mathf.PI * 2f, .5f + .7f * Mathf.Pow(R(), .7f), Mathf.Lerp(.026f, .042f, R()), Mathf.Lerp(.15f, .6f, R()));
                    var s = new Vector2(R(), (i + .5f) / BladesPerPatch[0]);
                    int first = verts.Count;
                    for (int k = 0; k < segments; k++)
                    {
                        float t = k / (float)segments;
                        foreach (float across in new[] { -1f, 1f })
                        {
                            verts.Add(root); uv0.Add(new Vector2(across, t)); uv1.Add(shape); uv2.Add(s);
                        }
                    }
                    verts.Add(root); uv0.Add(new Vector2(0f, 1f)); uv1.Add(shape); uv2.Add(s);
                    for (int k = 0; k < segments - 1; k++)
                    {
                        int a = first + k * 2;
                        tris.Add(a); tris.Add(a + 2); tris.Add(a + 1);
                        tris.Add(a + 1); tris.Add(a + 2); tris.Add(a + 3);
                    }
                    int last = first + (segments - 1) * 2;
                    tris.Add(last); tris.Add(verts.Count - 1); tris.Add(last + 1);
                }
                var mesh = new Mesh { name = "RM hill blades " + blades };
                mesh.SetVertices(verts);
                mesh.SetUVs(0, uv0);
                mesh.SetUVs(1, uv1);
                mesh.SetUVs(2, uv2);
                mesh.SetTriangles(tris, 0);
                mesh.bounds = new Bounds(Vector3.zero, new Vector3(PatchSize + 1.5f, 1.5f, PatchSize + 1.5f));
                mesh.UploadMeshData(true);
                return mesh;
            }

            public static int Triangles(int lod) => BladesPerPatch[lod] * (2 * (Segments[lod] - 1) + 1);

            // ------------------------------------------------------------------ the mask

            // Over the hill's box in the frame: where grass may grow (r: the test piece, off the grooves, the winches and the
            // hill's edges) and the ground's height there (g).
            void BuildMask()
            {
                float x0 = float.MaxValue, x1 = float.MinValue, z0 = float.MaxValue, z1 = float.MinValue;
                for (float b = HillB0; b <= HillB1; b += 1f)
                    foreach (float r in new[] { T.BankFoot - 1f, T.TierR1 + 1f })
                    {
                        var p = T.P(b, r);
                        x0 = Mathf.Min(x0, p.x); x1 = Mathf.Max(x1, p.x); z0 = Mathf.Min(z0, p.z); z1 = Mathf.Max(z1, p.z);
                    }
                int w = Mathf.Clamp(Mathf.CeilToInt((x1 - x0) / MaskTexel), 8, 1024), h = Mathf.Clamp(Mathf.CeilToInt((z1 - z0) / MaskTexel), 8, 1024);
                var px = new Color[w * h];
                for (int j = 0; j < h; j++)
                    for (int i = 0; i < w; i++)
                    {
                        float x = x0 + (i + .5f) / w * (x1 - x0), z = z0 + (j + .5f) / h * (z1 - z0);
                        var p = new Vector3(x, 0f, z);
                        float r = T.Radius(p), b = Hill(T.Bearing(p));
                        float ground = b >= HillB0 - 2f && b <= HillB1 + 2f ? T.Ground(Mathf.Clamp(r, 0f, T.TierR1), Mathf.Clamp(b, HillB0, HillB1)) : 0f;
                        px[j * w + i] = new Color(Allowed(r, b), ground, 0f, 1f);
                    }
                mask = new Texture2D(w, h, TextureFormat.RGBAHalf, false, true) { name = "RM hill mask", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
                mask.SetPixels(px);
                mask.Apply(false, true);
                rect = new Vector4(x0, z0, 1f / (x1 - x0), 1f / (z1 - z0));
                boxX0 = x0; boxX1 = x1; boxZ0 = z0; boxZ1 = z1;
            }

            static float Allowed(float r, float b)
            {
                if (b < HillB0 || b > HillB1 || r < T.BankFoot || r > T.TierR1) return 0f;
                // the bank's foot (12-21, the user: "바닥이랑 언덕 라인 경계 구분에 맞게 풀 넘어오지 말게 해"): the lawn first shows
                // above the floor where it has risen a centimetre or so (its first half metre lies flush with the floor, under
                // it), so the grass starts by the ground's height, not the foot's radius: none under 1.2 cm, full from 7 cm
                // (about 0.4 .. 1 m up the bank), and the short blades there stand nearly straight (the shader), never over
                // the floor. The ends and the outer edge likewise half a metre clear of the walls' edges.
                float a = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.012f, .07f, T.Ground(Mathf.Min(r, T.TierR1), b)))
                        * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(T.TierR1 - .5f, T.TierR1 - .2f, r)));
                float rad = Mathf.Deg2Rad * r;
                a *= Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.2f, .5f, (b - HillB0) * rad));
                a *= Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.2f, .5f, (HillB1 - b) * rad));
                for (int k = 0; k < T.LineB.Length && a > 0f; k++)
                {
                    if (r > T.WinchR + 1.6f) continue;
                    float across = Mathf.Abs(Mathf.DeltaAngle(b, T.LineBearing(k, Mathf.Min(r, T.TigTop)))) * rad;
                    a *= Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.26f, .42f, across));
                    if (r > T.WinchR - 1.6f) a *= Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(1.3f, 1.6f, across));
                }
                return a;
            }

            // ------------------------------------------------------------------ the pushers

            void LateUpdate()
            {
                if (frame == null) return;
                float now = Time.time;
                if (now >= nextPawnLook)
                {
                    nextPawnLook = now + 1f;
                    pawns.Clear();
                    foreach (var actor in FindObjectsByType<PlaytestCharacter>(FindObjectsSortMode.None))
                        if (actor != null) pawns.Add(new Walker { t = actor.transform, radius = .5f, last = actor.transform.position });
                }
                int n = 0;
                foreach (var w in tigers) n = Push(w, now, n, true);
                foreach (var w in pawns) n = Push(w, now, n, false);
                Pushers = n;
                for (int k = n; k < MaxPushers; k++) pushers[k] = Vector4.zero;
            }

            int Push(Walker w, float now, int n, bool trail)
            {
                if (w.t == null || n >= MaxPushers) return n;
                Vector3 p = w.t.position, local = frame.InverseTransformPoint(p);
                float r = T.Radius(local), b = Hill(T.Bearing(local));
                if (b < HillB0 - 3f || b > HillB1 + 3f || r < T.BankFoot - 2f || r > T.TierR1 + 1f) return n;
                // how far above the ground: a pawn in the air lays nothing down
                float above = local.y - T.Ground(Mathf.Clamp(r, 0f, T.TierR1), Mathf.Clamp(b, HillB0, HillB1));
                float strength = trail ? 1f : 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.4f, 1.2f, above));
                if (trail)
                {
                    var flat = new Vector3(p.x - w.last.x, 0f, p.z - w.last.z);
                    if (flat.magnitude > 3f) { w.trail.Clear(); w.last = p; }
                    else if (flat.magnitude > .5f) { w.trail.Insert(0, new Vector4(w.last.x, w.last.z, w.radius, now)); w.last = p; }
                    if (w.trail.Count > 2) w.trail.RemoveAt(2);
                }
                if (strength > .01f) pushers[n++] = new Vector4(p.x, p.z, w.radius, strength);
                foreach (var old in w.trail)
                {
                    if (n >= MaxPushers) break;
                    float fade = Mathf.Exp(-(now - old.w) / 1.1f) * .8f;
                    if (fade > .03f) pushers[n++] = new Vector4(old.x, old.y, old.z * .9f, fade);
                }
                return n;
            }

            // ------------------------------------------------------------------ the drawing

            void Draw(ScriptableRenderContext context, Camera cam)
            {
                if (frame == null || material == null || mask == null || cells.Count == 0) return;
                if (cam.cameraType != CameraType.Game && cam.cameraType != CameraType.SceneView) return;
                if ((cam.cullingMask & (1 << gameObject.layer)) == 0) return;
                Shader.SetGlobalTexture(MaskId, mask);
                Shader.SetGlobalVector(RectId, rect);
                Shader.SetGlobalVector(OriginId, frame.position);
                Shader.SetGlobalVector(WindId, new Vector4(WindDir.x, WindDir.y, 0f, 0f));
                Shader.SetGlobalVectorArray(PushersId, pushers);
                Shader.SetGlobalFloat(PusherCountId, Pushers);
                Shader.SetGlobalVector(ThinId, new Vector4(ThinFrom, Near - 1f, Mid - 1f, 0f));
                Shader.SetGlobalVector(KeepId, new Vector4(BladesPerPatch[1] / (float)BladesPerPatch[0], BladesPerPatch[2] / (float)BladesPerPatch[0], 0f, 0f));

                GeometryUtility.CalculateFrustumPlanes(cam, planes);
                Vector3 eye = cam.transform.position;
                foreach (var list in drawn) list.Clear();
                for (int i = 0; i < cells.Count; i++)
                {
                    Vector3 at = frame.TransformPoint(cells[i]);
                    float d = Vector3.Distance(eye, at);
                    if (d > Far) continue;
                    if (!GeometryUtility.TestPlanesAABB(planes, new Bounds(at + Vector3.up * .3f, new Vector3(PatchSize + 1.2f, 1.4f, PatchSize + 1.2f)))) continue;
                    int lod = ForceLod >= 0 ? ForceLod : d < Near ? 0 : d < Mid ? 1 : 2;
                    drawn[lod].Add(Matrix4x4.TRS(at, frame.rotation * turns[i], Vector3.one));
                }
                var rp = new RenderParams(material)
                {
                    camera = cam,
                    layer = gameObject.layer,
                    shadowCastingMode = ShadowCastingMode.Off,
                    receiveShadows = true,
                    worldBounds = new Bounds(frame.TransformPoint(localBounds.center), Vector3.one * (Mathf.Max(localBounds.size.x, localBounds.size.z) + 4f)),
                };
                int triangles = 0;
                for (int lod = 0; lod < 3; lod++)
                {
                    var list = drawn[lod];
                    LastDrawn[lod] = list.Count;
                    triangles += list.Count * Triangles(lod);
                    for (int start = 0; start < list.Count; start += Batch)
                    {
                        int count = Mathf.Min(Batch, list.Count - start);
                        list.CopyTo(start, buffers[lod], 0, count);
                        Graphics.RenderMeshInstanced(rp, lods[lod], 0, buffers[lod], count);
                    }
                }
                LastTriangles = triangles;
            }
        }
    }
}
