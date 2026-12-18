using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using B = ChessFight.PawnRush.KnightStablesBuilder;

namespace ChessFight.PawnRush
{
    // R1072 12-17 · the bucking stalls' straw (section 6, 날뛰는 출정 나이트) as particles. The user, a picture of the straw
    // floor: "6번 날뛰는 출정 나이트 건초 바닥이 지금 오브젝트인데 이걸 입자로 변환해서 기물이 앉으면 약간 들어가는 디테일
    // 넣어".
    //
    // The floor model (Z3_A19_stall_straw, z3_r1072_straw.py) is a straw bed with about five thousand strands baked into
    // it. Here its strands are taken out (the bed stays) and about a hundred thousand loose strands are laid over the bed
    // as GPU particles: one buffer, a fixed index mesh, KS_StrawBed.shader builds each strand from the buffer. Their
    // roots follow the bed's own surface (read off its mesh into a height grid), some lie a little up in the litter, a
    // few stick up, those at the ends spill down onto the stone steps.
    //
    // Where a piece stands or sits (any rigid body or character controller whose bottom is near the straw: a pawn's
    // feet, its hips when it sits) a press map is stamped: the strands inside are laid down onto the floor and shoved
    // aside, the rim heaves a little, and the dent springs back over a few seconds after the piece leaves. So a piece
    // sinks a few centimetres into the straw.
    //
    // A picture only: no collider changes (the floor's judgment stays "KS bucking stalls straw"'s box), nothing on the
    // network - each machine presses its own straw from the bodies it sees. Off where structured buffers are not
    // supported, or the shader is missing: then the model keeps its own strands.
    public sealed class KnightStablesStraw : MonoBehaviour
    {
        public static bool On = true;

        const string ShaderPath = "KnightStables/Straw/KS_StrawBed";
        const string StrandPicture = "KnightStables/Models/Z3/Z3_A19_stall_straw/z3_straw_strand";
        const int Stride = 48;
        const float Cell = .05f;            // the height grid's and the press map's cell (m)
        const float Density = 480f;         // strands per square metre of bed
        const float Recover = 2.2f;         // seconds a dent takes to come back to 1/e
        const float NearFoot = .22f;        // a body whose bottom is this close over the floor presses it
        const float FarAway = 70f;          // metres from the eye past which the strands are not drawn
        const int MostHits = 256;

        GraphicsBuffer strands;
        Material material;
        Mesh mesh, bareMesh;
        MeshRenderer view;
        Texture2D pressMap;
        float[] press;
        ushort[] halves;
        int nx, nz;
        float x0, z0, floorY;
        Vector3 centre, half;
        RectInt active;                     // the cells that may be non-zero
        bool dirty;
        readonly Collider[] hits = new Collider[MostHits];

        public int Count { get; private set; }

        // `stallStraw`: the placed Z3_A19 model. Returns null (and leaves the model as it was) when it cannot run.
        public static KnightStablesStraw Make(Transform content, Transform stallStraw)
        {
            if (!On || stallStraw == null) return null;
            if (!SystemInfo.supportsComputeShaders || SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
            {
                Debug.Log("[나이트 마구간 건초] 구조 버퍼를 못 쓰는 기기: 모델 건초 그대로");
                return null;
            }
            var shader = Resources.Load<Shader>(ShaderPath);
            if (shader == null || !shader.isSupported)
            {
                Debug.LogWarning("[나이트 마구간 건초] Resources/" + ShaderPath + " 셰이더가 없거나 안 됨: 모델 건초 그대로");
                return null;
            }
            // the model's renderer with both slots, the bed's and the strands'
            MeshFilter filter = null;
            int bed = -1, strand = -1;
            foreach (var r in stallStraw.GetComponentsInChildren<MeshRenderer>(true))
            {
                var mats = r.sharedMaterials;
                int b = -1, s = -1;
                for (int i = 0; i < mats.Length; i++)
                {
                    if (mats[i] == null) continue;
                    if (mats[i].name.Contains("straw_bed")) b = i;
                    else if (mats[i].name.Contains("straw_strand")) s = i;
                }
                var f = r.GetComponent<MeshFilter>();
                if (b < 0 || s < 0 || f == null || f.sharedMesh == null || !f.sharedMesh.isReadable) continue;
                if (b >= f.sharedMesh.subMeshCount || s >= f.sharedMesh.subMeshCount) continue;
                filter = f; bed = b; strand = s;
                break;
            }
            if (filter == null)
            {
                Debug.LogWarning("[나이트 마구간 건초] Z3_A19_stall_straw에서 건초 바닥 · 짚 가닥 슬롯을 못 찾음: 모델 건초 그대로");
                return null;
            }

            var go = new GameObject("KS bucking stalls straw particles");
            go.transform.SetParent(content, false);
            var straw = go.AddComponent<KnightStablesStraw>();
            var started = System.Diagnostics.Stopwatch.StartNew();
            straw.Init(filter, bed, shader, B.TowerY + B.KnFloorH, 10721217, Density);
            // the model's own strands out, its bed kept (a copy: the imported mesh is shared)
            var bare = Instantiate(filter.sharedMesh);
            bare.name = filter.sharedMesh.name + " (bed only)";
            bare.SetTriangles(System.Array.Empty<int>(), strand, false);
            filter.sharedMesh = bare;
            straw.bareMesh = bare;
            Debug.Log("[나이트 마구간 건초] 짚 입자 " + straw.Count + "가닥 · 눌림 맵 " + straw.nx + "×" + straw.nz + " ("
                      + started.ElapsedMilliseconds + " ms)");
            return straw;
        }

        // R1072 12-18 · the same loose strands over another straw surface whose whole mesh is the bed (the stalls' hay heaps
        // under the loft hatches, KnightStablesHayHeap.cs): `topY` the judgment's top in the content's space, where a pressed
        // strand is laid. Null when it cannot run (the surface keeps its own picture).
        public static KnightStablesStraw MakeOn(Transform content, MeshFilter filter, float topY, int seed, float density, string name)
        {
            if (!On || filter == null || filter.sharedMesh == null || !filter.sharedMesh.isReadable) return null;
            if (!SystemInfo.supportsComputeShaders || SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) return null;
            var shader = Resources.Load<Shader>(ShaderPath);
            if (shader == null || !shader.isSupported) return null;
            var go = new GameObject(name);
            go.transform.SetParent(content, false);
            var straw = go.AddComponent<KnightStablesStraw>();
            straw.Init(filter, 0, shader, topY, seed, density);
            return straw;
        }

        int seed = 10721217;
        float density = Density;

        void Init(MeshFilter filter, int bedSlot, Shader shader, float topY, int seed, float density)
        {
            floorY = topY;
            this.seed = seed;
            this.density = density;
            // the bed's top as a height grid, in this object's (the content's) space
            var toHere = transform.worldToLocalMatrix * filter.transform.localToWorldMatrix;
            var src = filter.sharedMesh;
            var verts = src.vertices;
            for (int i = 0; i < verts.Length; i++) verts[i] = toHere.MultiplyPoint3x4(verts[i]);
            var tris = src.GetTriangles(bedSlot);
            float minX = float.MaxValue, maxX = float.MinValue, minZ = float.MaxValue, maxZ = float.MinValue;
            foreach (int i in tris)
            {
                var v = verts[i];
                minX = Mathf.Min(minX, v.x); maxX = Mathf.Max(maxX, v.x);
                minZ = Mathf.Min(minZ, v.z); maxZ = Mathf.Max(maxZ, v.z);
            }
            x0 = minX - Cell; z0 = minZ - Cell;
            nx = Mathf.CeilToInt((maxX - x0) / Cell) + 2;
            nz = Mathf.CeilToInt((maxZ - z0) / Cell) + 2;
            var height = new float[nx * nz];
            for (int i = 0; i < height.Length; i++) height[i] = float.NegativeInfinity;
            for (int t = 0; t + 2 < tris.Length; t += 3) Rasterise(verts[tris[t]], verts[tris[t + 1]], verts[tris[t + 2]], height);

            var data = Lay(height);
            Count = data.Length / 12;
            strands = new GraphicsBuffer(GraphicsBuffer.Target.Structured, Count, Stride);
            strands.SetData(data);

            press = new float[nx * nz];
            halves = new ushort[nx * nz];
            pressMap = new Texture2D(nx, nz, TextureFormat.RHalf, false, true)
            {
                name = "KS straw press", filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp
            };
            pressMap.SetPixelData(halves, 0);
            pressMap.Apply(false);
            active = new RectInt(0, 0, 0, 0);

            material = new Material(shader) { name = "KS bucking stalls straw particles" };
            var picture = Resources.Load<Texture2D>(StrandPicture);
            if (picture != null) material.SetTexture("_StrandMap", picture);
            material.SetBuffer("_Strands", strands);
            material.SetTexture("_PressMap", pressMap);
            material.SetVector("_PressRect", new Vector4(x0, z0, 1f / (nx * Cell), 1f / (nz * Cell)));
            material.SetVector("_PressTexel", new Vector4(1f / nx, 1f / nz, Cell, 0f));
            material.SetFloat("_FloorY", floorY);
            material.SetFloat("_Splay", .012f);
            material.SetFloat("_Rim", .03f);

            var size = new Vector3(nx * Cell, 1.2f, nz * Cell);
            centre = new Vector3(x0 + size.x * .5f, floorY, z0 + size.z * .5f);
            half = new Vector3(size.x * .5f, .6f, size.z * .5f);
            mesh = IndexMesh(Count, new Bounds(centre, size + Vector3.one * .5f));
            gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            view = gameObject.AddComponent<MeshRenderer>();
            view.sharedMaterial = material;
            view.shadowCastingMode = ShadowCastingMode.On;
            view.receiveShadows = true;
            view.lightProbeUsage = LightProbeUsage.Off;
            view.reflectionProbeUsage = ReflectionProbeUsage.Off;
            view.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
            view.allowOcclusionWhenDynamic = false;
        }

        // the top faces of one bed triangle into the grid (the highest wins)
        void Rasterise(Vector3 a, Vector3 b, Vector3 c, float[] height)
        {
            var n = Vector3.Cross(b - a, c - a);
            if (n.sqrMagnitude < 1e-12f || Mathf.Abs(n.y) / n.magnitude < .3f) return;   // its walls
            int i0 = Mathf.Max(0, Mathf.FloorToInt((Mathf.Min(a.x, Mathf.Min(b.x, c.x)) - x0) / Cell));
            int i1 = Mathf.Min(nx - 1, Mathf.CeilToInt((Mathf.Max(a.x, Mathf.Max(b.x, c.x)) - x0) / Cell));
            int j0 = Mathf.Max(0, Mathf.FloorToInt((Mathf.Min(a.z, Mathf.Min(b.z, c.z)) - z0) / Cell));
            int j1 = Mathf.Min(nz - 1, Mathf.CeilToInt((Mathf.Max(a.z, Mathf.Max(b.z, c.z)) - z0) / Cell));
            float d = (b.z - c.z) * (a.x - c.x) + (c.x - b.x) * (a.z - c.z);
            if (Mathf.Abs(d) < 1e-9f) return;
            for (int i = i0; i <= i1; i++)
                for (int j = j0; j <= j1; j++)
                {
                    float px = x0 + (i + .5f) * Cell, pz = z0 + (j + .5f) * Cell;
                    float u = ((b.z - c.z) * (px - c.x) + (c.x - b.x) * (pz - c.z)) / d;
                    float v = ((c.z - a.z) * (px - c.x) + (a.x - c.x) * (pz - c.z)) / d;
                    float w = 1f - u - v;
                    if (u < -1e-4f || v < -1e-4f || w < -1e-4f) continue;
                    float y = u * a.y + v * b.y + w * c.y;
                    int k = j * nx + i;
                    if (y > height[k]) height[k] = y;
                }
        }

        float Height(float[] height, float x, float z)
        {
            int i = Mathf.FloorToInt((x - x0) / Cell), j = Mathf.FloorToInt((z - z0) / Cell);
            if (i < 0 || j < 0 || i >= nx || j >= nz) return float.NegativeInfinity;
            return height[j * nx + i];
        }

        // The strands over the bed (12 floats each, KS_StrawCommon.hlsl KS_Strand), the same every run.
        float[] Lay(float[] height)
        {
            var cells = new List<int>();
            for (int k = 0; k < height.Length; k++)
                if (!float.IsNegativeInfinity(height[k])) cells.Add(k);
            int count = Mathf.Max(1, Mathf.RoundToInt(cells.Count * Cell * Cell * density));
            var data = new float[count * 12];
            if (cells.Count == 0) return data;
            var rnd = new System.Random(seed);
            float R() => (float)rnd.NextDouble();
            float Rr(float lo, float hi) => lo + (hi - lo) * R();
            for (int s = 0; s < count; s++)
            {
                int k = cells[rnd.Next(cells.Count)];
                float x = x0 + (k % nx + R()) * Cell, z = z0 + (k / nx + R()) * Cell;
                float bedY = Height(height, x, z);
                if (float.IsNegativeInfinity(bedY)) bedY = height[k];
                bool poke = R() < .1f;
                float layer = poke ? -.015f : R() * R() * .045f;           // most lie low in the litter, a few up in it
                float length = Rr(.1f, .3f), yaw = Rr(0f, Mathf.PI * 2f);
                float dx = Mathf.Cos(yaw), dz = Mathf.Sin(yaw);
                // along the bed's own slope (the ends spill down onto the steps), then its own lift
                float endY = Height(height, x + dx * length, z + dz * length);
                if (float.IsNegativeInfinity(endY)) endY = bedY - .12f;
                float slope = Mathf.Clamp(Mathf.Atan2(endY - bedY, length), -.9f, .5f);
                float tilt = slope + (poke ? Rr(.35f, .8f) : Rr(-.04f, .12f));
                float ct = Mathf.Cos(tilt);
                int band = rnd.Next(8);
                int o = s * 12;
                data[o] = x; data[o + 1] = bedY + .004f + layer; data[o + 2] = z; data[o + 3] = length;
                data[o + 4] = dx * ct; data[o + 5] = Mathf.Sin(tilt); data[o + 6] = dz * ct; data[o + 7] = Rr(.01f, .022f);
                data[o + 8] = poke ? 0f : Rr(0f, .03f); data[o + 9] = Rr(-.6f, .6f);
                data[o + 10] = (band + .1f + .6f * R()) / 8f;
                data[o + 11] = poke ? .92f : .6f + .4f * Mathf.Clamp01(layer / .045f);   // deeper in the litter, darker
            }
            return data;
        }

        // `count` strands with no positions of their own: 6 vertices, 4 triangles each
        static Mesh IndexMesh(int count, Bounds bounds)
        {
            int verts = count * 6;
            var m = new Mesh { name = "KS straw particles", indexFormat = IndexFormat.UInt32 };
            m.SetVertexBufferParams(verts, new VertexAttributeDescriptor(VertexAttribute.Position, VertexAttributeFormat.Float16, 4));
            var idx = new int[count * 12];
            for (int s = 0, k = 0; s < count; s++)
            {
                int a = s * 6;
                for (int seg = 0; seg < 2; seg++)
                {
                    int p = a + seg * 2;
                    idx[k++] = p; idx[k++] = p + 1; idx[k++] = p + 2;
                    idx[k++] = p + 2; idx[k++] = p + 1; idx[k++] = p + 3;
                }
            }
            const MeshUpdateFlags quiet = MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices;
            m.SetIndexBufferParams(idx.Length, IndexFormat.UInt32);
            m.SetIndexBufferData(idx, 0, 0, idx.Length, quiet);
            m.subMeshCount = 1;
            m.SetSubMesh(0, new SubMeshDescriptor(0, idx.Length) { firstVertex = 0, vertexCount = verts, bounds = bounds }, quiet);
            m.bounds = bounds;
            return m;
        }

        // ------------------------------------------------------------------ pressing it

        void Update()
        {
            if (view == null) return;
            var eye = Camera.main;
            if (eye != null)
            {
                var world = new Bounds(transform.TransformPoint(centre), half * 2f);
                bool near = world.SqrDistance(eye.transform.position) < FarAway * FarAway;
                if (view.enabled != near) view.enabled = near;
                if (!near) return;
            }
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            Spring(dt);
            Feet();
            if (!dirty) return;
            for (int j = active.yMin; j < active.yMax; j++)
                for (int i = active.xMin; i < active.xMax; i++)
                {
                    int k = j * nx + i;
                    halves[k] = Mathf.FloatToHalf(press[k]);
                }
            pressMap.SetPixelData(halves, 0);
            pressMap.Apply(false);
            dirty = false;
        }

        // the dents come back up
        void Spring(float dt)
        {
            if (active.width <= 0 || active.height <= 0) return;
            float keep = Mathf.Exp(-dt / Recover);
            bool any = false;
            for (int j = active.yMin; j < active.yMax; j++)
                for (int i = active.xMin; i < active.xMax; i++)
                {
                    int k = j * nx + i;
                    float p = press[k] * keep;
                    if (Mathf.Abs(p) < .004f) p = 0f; else any = true;
                    press[k] = p;
                }
            dirty = true;
            if (!any)
            {
                // one last upload of the zeros, then nothing to do until the next stamp
                for (int j = active.yMin; j < active.yMax; j++)
                    for (int i = active.xMin; i < active.xMax; i++) halves[j * nx + i] = 0;
                pressMap.SetPixelData(halves, 0);
                pressMap.Apply(false);
                active = new RectInt(0, 0, 0, 0);
                dirty = false;
            }
        }

        // whoever is on the straw: a rigid body or a character controller with its bottom near the floor
        void Feet()
        {
            var t = transform;
            int n = Physics.OverlapBoxNonAlloc(t.TransformPoint(centre), half, hits, t.rotation, ~0, QueryTriggerInteraction.Ignore);
            for (int h = 0; h < n; h++)
            {
                var c = hits[h];
                if (c == null || (c.attachedRigidbody == null && !(c is CharacterController))) continue;
                var b = c.bounds;
                if (b.extents.x > .9f || b.extents.z > .9f) continue;         // a horse's whole body, a block: not a foot
                var low = t.InverseTransformPoint(b.center - new Vector3(0f, b.extents.y, 0f));
                float over = low.y - floorY;
                if (over > NearFoot) continue;
                var at = t.InverseTransformPoint(b.center);
                float r = Mathf.Clamp(Mathf.Max(b.extents.x, b.extents.z) * 1.1f, .08f, .35f);
                Stamp(at.x, at.z, r, Mathf.Clamp01((NearFoot - over) / .16f));
            }
        }

        // a dent of radius r: flat-bottomed, a heaved rim out to 1.7 r
        void Stamp(float x, float z, float r, float depth)
        {
            if (depth <= 0f) return;
            float reach = r * 1.7f;
            int i0 = Mathf.Max(0, Mathf.FloorToInt((x - reach - x0) / Cell)), i1 = Mathf.Min(nx, Mathf.CeilToInt((x + reach - x0) / Cell) + 1);
            int j0 = Mathf.Max(0, Mathf.FloorToInt((z - reach - z0) / Cell)), j1 = Mathf.Min(nz, Mathf.CeilToInt((z + reach - z0) / Cell) + 1);
            if (i0 >= i1 || j0 >= j1) return;
            for (int j = j0; j < j1; j++)
                for (int i = i0; i < i1; i++)
                {
                    // texel i's centre: the shader samples it at uv (i + .5) / nx
                    float px = x0 + (i + .5f) * Cell - x, pz = z0 + (j + .5f) * Cell - z;
                    float d = Mathf.Sqrt(px * px + pz * pz) / r;
                    int k = j * nx + i;
                    if (d < 1f)
                    {
                        float v = depth * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.55f, 1f, d)));
                        if (v > press[k]) press[k] = v;
                    }
                    else if (d < 1.7f && press[k] <= 0f)
                    {
                        float v = -.35f * depth * Mathf.Sin(Mathf.PI * (d - 1f) / .7f);
                        if (v < press[k]) press[k] = v;
                    }
                }
            var rect = new RectInt(i0, j0, i1 - i0, j1 - j0);
            if (active.width <= 0 || active.height <= 0) active = rect;
            else
            {
                int ax0 = Mathf.Min(active.xMin, rect.xMin), ay0 = Mathf.Min(active.yMin, rect.yMin);
                int ax1 = Mathf.Max(active.xMax, rect.xMax), ay1 = Mathf.Max(active.yMax, rect.yMax);
                active = new RectInt(ax0, ay0, ax1 - ax0, ay1 - ay0);
            }
            dirty = true;
        }

        void OnDestroy()
        {
            strands?.Release();
            strands = null;
            Gone(material);
            Gone(mesh);
            Gone(pressMap);
            Gone(bareMesh);
        }

        static void Gone(Object o)
        {
            if (o == null) return;
            if (Application.isPlaying) Destroy(o); else DestroyImmediate(o);
        }
    }
}
