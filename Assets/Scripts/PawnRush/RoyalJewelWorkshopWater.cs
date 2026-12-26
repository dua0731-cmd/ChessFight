using System;
using System.Collections.Generic;
using ChessFight.Gameplay;
using UnityEngine;
using UnityEngine.Rendering;
using B = ChessFight.PawnRush.RoyalJewelWorkshopBuilder;
using Object = UnityEngine.Object;
using T = ChessFight.PawnRush.RoyalJewelWorkshopTimes;

namespace ChessFight.PawnRush
{
    public sealed partial class RoyalJewelWorkshopDressing
    {
        static readonly Action<RoyalJewelWorkshopDressing> AfterWater = d => RoyalJewelWorkshopWater.Make(d);
    }

    // The royal jewel workshop's water, solved (R1123, 2026-12-22; the user: "물 천수방정식과 입자 계산을 쓸 수 있는 지 확인 하고",
    // "너가 할 수 있는 최대 그래픽을 해봐"). It was the models' flat blue slot. Three basins, each its own shallow water solver
    // (JW_WaterSWE.compute, the royal ice pond's scheme) and its own drawn sheet (JW_Water.shader): the two grindstone troughs
    // on a 10 cm grid with DropCount thrown drops and BubbleCount bubbles each (JW_WaterParticles.shader), and the polishing
    // vat under everything on a 1/3 m grid. The grindstones drag, draw up and drive the water the way they run; drops that
    // fall back ring in it; the polishing arms drip into the vat; whoever wades or falls in makes waves.
    // A picture only: no collider, no force on anyone, nothing on the network; each PC solves its own, and only the basins
    // near the camera and in its sight. A machine without compute shaders keeps the models' flat water.
    [DisallowMultipleComponent]
    public sealed class RoyalJewelWorkshopWater : MonoBehaviour
    {
        public static bool On = true;
        public static bool RunUnseen;                   // the checks: every basin, seen or not
        public const int DropCount = 32768, BubbleCount = 24576, ParticleStride = 48;
        public const float TroughCell = .1f, VatCell = 1f / 3f, TroughNear = 42f, VatNear = 150f;
        public const float DropRate = 1.9f;             // a dead drop's births a second
        const string Folder = "RoyalJewelWorkshopFx/Water/", WaterSlot = "JW_Water", MoatWater = "PawnRushMiniGames/Early/R502/PR_Early_MoatWater";
        const float MaxSpeed = 2f, Courant = .4f, LongestFrame = 1f / 20f;
        const int MostSubsteps = 6, Obstacles = 48, StoneMost = 5;

        public readonly List<Basin> Basins = new List<Basin>();
        Transform frame;
        RoyalJewelWorkshopDressing dressing;
        Material hidden, painted;
        int hides = 8;
        PolishArm[] arms = Array.Empty<PolishArm>();

        public static RoyalJewelWorkshopWater Make(RoyalJewelWorkshopDressing d)
        {
            if (!On) return null;
            if (!SystemInfo.supportsComputeShaders || SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) return null;
            var compute = Resources.Load<ComputeShader>(Folder + "JW_WaterSWE");
            var surface = Resources.Load<Shader>(Folder + "JW_Water");
            var spots = Resources.Load<Shader>(Folder + "JW_WaterParticles");
            var nothing = Resources.Load<Shader>(Folder + "JW_Hidden");
            if (compute == null || surface == null || spots == null || nothing == null || !surface.isSupported || !spots.isSupported)
            {
                Debug.LogWarning("[왕실 세공실 물] Resources/" + Folder + " 셰이더가 없거나 안 됨: 모델의 물 그대로");
                return null;
            }
            foreach (var kernel in new[] { "Clear", "Paint", "Step", "Foam", "Particles", "Stats" })
                if (!compute.HasKernel(kernel) || !compute.IsSupported(compute.FindKernel(kernel)))
                {
                    Debug.LogWarning("[왕실 세공실 물] 계산 셰이더의 " + kernel + "이(가) 컴파일되지 않음: 모델의 물 그대로");
                    return null;
                }
            var w = d.gameObject.AddComponent<RoyalJewelWorkshopWater>();
            d.gameObject.AddComponent<IcePondSpeeds>();      // (on a client: how fast the remote pawns go, 12-26)
            w.dressing = d;
            w.frame = d.transform.Find(B.FrameName) ?? d.transform;
            w.hidden = new Material(nothing) { name = "JW water (hidden)" };
            w.painted = Resources.Load<Material>("RoyalJewelWorkshop/Materials/" + WaterSlot);
            w.arms = d.GetComponentsInChildren<PolishArm>(true);
            const float wall = B.TroughWall;
            float bed = B.GrindY - T.TroughD, level = w.LevelOf("grinding trough", B.GrindY - .4f);
            var bump = Resources.Load<Material>(MoatWater);
            w.Basins.Add(new Basin(w, "trough 1", new Rect(B.StripX0 + wall, B.Row1Z0 + wall, B.HallX1 - B.StripX0 - wall, B.Row1Z1 - B.Row1Z0 - 2f * wall),
                                   level, level - bed, TroughCell, 0, compute, surface, spots, bump));
            w.Basins.Add(new Basin(w, "trough 2", new Rect(B.Row2X0 + wall, B.GrindWingZ0 + wall, B.Row2X1 - B.Row2X0 - 2f * wall, B.GrindZ1 - B.GrindWingZ0 - 2f * wall),
                                   level, level - bed, TroughCell, T.RowSplit, compute, surface, spots, bump));
            float vat = w.LevelOf("vat", B.VatY);
            w.Basins.Add(new Basin(w, "vat", new Rect(B.HallX0, B.YardZ1, B.HallX1 - B.HallX0, B.HallZ1 - B.YardZ1), vat, vat - B.VatFloor, VatCell, -1, compute, surface, spots, bump));
            foreach (var b in w.Basins) b.Warm(b.Stones > 0 ? 4f : 1.5f);
            w.Hide();
            string text = "";
            foreach (var b in w.Basins) text += " · " + b.Describe();
            Debug.Log("[왕실 세공실 물] 천수방정식" + text);
            return w;
        }

        // The model's own water level: the top of the painted slot in the parts whose name starts so (the frame's y).
        float LevelOf(string part, float otherwise)
        {
            foreach (var r in dressing.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (!r.name.StartsWith(part, StringComparison.Ordinal)) continue;
                var mats = r.sharedMaterials;
                var mesh = r.GetComponent<MeshFilter>().sharedMesh;
                for (int i = 0; i < mats.Length && i < mesh.subMeshCount; i++)
                {
                    if (mats[i] != painted || painted == null) continue;
                    var box = mesh.GetSubMesh(i).bounds;
                    float top = float.MinValue;
                    for (int c = 0; c < 8; c++)
                    {
                        var p = box.center + Vector3.Scale(box.extents, new Vector3((c & 1) * 2 - 1, (c & 2) - 1, (c & 4) / 2 - 1));
                        top = Mathf.Max(top, frame.InverseTransformPoint(r.transform.TransformPoint(p)).y);
                    }
                    if (Mathf.Abs(top - otherwise) < .3f) return top;
                }
            }
            return otherwise;
        }

        // The painted water stops being drawn: also in the far halves and the lifted copies, which come some frames later.
        public int HiddenSlots { get; private set; }
        void Hide()
        {
            if (painted == null) return;
            foreach (var r in dressing.GetComponentsInChildren<MeshRenderer>(true))
            {
                var mats = r.sharedMaterials;
                bool any = false;
                for (int i = 0; i < mats.Length; i++) if (mats[i] == painted) { mats[i] = hidden; any = true; HiddenSlots++; }
                if (any) r.sharedMaterials = mats;
            }
        }

        void Update()
        {
            if (hides > 0 && Time.frameCount % 5 == 0) { Hide(); if (dressing.ZFixDone) hides--; }
            if (Time.deltaTime <= 0f) return;
            float step = Mathf.Min(Time.deltaTime, LongestFrame);
            var eye = Camera.main;
            foreach (var b in Basins)
                if (b.Seen(eye) || RunUnseen) b.Run(step, true);
        }

        void OnDestroy()
        {
            foreach (var b in Basins) b.Dispose();
            Basins.Clear();
            Destroy(hidden);
        }

        // ------------------------------------------------------------------ one basin

        public struct Numbers { public float volume, speed, foam, highest, fastest; public int drops, bubbles; }

        public sealed class Basin
        {
            public int FellIn { get; private set; }          // pawns that fell in, and their speeds together (the online check)
            public float FellSpeeds { get; private set; }
            public readonly string Name;
            public readonly int Stones, Nx, Nz;
            public int WetCells { get; private set; }
            readonly RoyalJewelWorkshopWater home;
            readonly Transform frame, at;
            readonly Rect rect;
            readonly float level, depth, cell, dtMax, near;
            readonly int first;
            readonly ComputeShader cs;
            readonly int kClear, kPaint, kStep, kFoam, kParticles, kStats;
            RenderTexture qa, qb, fa, fb, push, gen;
            Texture2D mask;
            ComputeBuffer hits, particles, stats;
            readonly Material water, dots;
            readonly Mesh sheetMesh, dotsMesh;
            readonly MeshRenderer sheet, spray;
            readonly int count;
            readonly Vector4[] obA = new Vector4[Obstacles], obB = new Vector4[Obstacles], obC = new Vector4[Obstacles], obD = new Vector4[Obstacles];
            int obs;
            uint tick;
            float simTime;
            readonly Collider[] found = new Collider[256];
            readonly Dictionary<int, (Bounds box, Vector3 v)> waders = new Dictionary<int, (Bounds, Vector3)>();
            readonly Dictionary<int, float> since = new Dictionary<int, float>();
            readonly List<int> gone = new List<int>();
            readonly List<(Vector2 at, float when, float size)> drips = new List<(Vector2, float, float)>();
            float nextDrip;
            double armWas = double.NaN;

            public Basin(RoyalJewelWorkshopWater owner, string name, Rect area, float stillY, float deep, float cellSize, int firstStone,
                         ComputeShader compute, Shader surface, Shader spots, Material bump)
            {
                home = owner;
                Name = name;
                frame = owner.frame;
                Nx = Mathf.RoundToInt(area.width / cellSize);
                Nz = Mathf.RoundToInt(area.height / cellSize);
                cell = area.width / Nx;
                Nz = Mathf.RoundToInt(area.height / cell);
                rect = new Rect(area.x, area.y, Nx * cell, Nz * cell);
                level = stillY;
                depth = deep;
                first = firstStone;
                Stones = firstStone >= 0 ? T.RowSplit : 0;
                near = Stones > 0 ? TroughNear : VatNear;
                dtMax = Courant * cell / (Mathf.Sqrt(9.81f * depth) + MaxSpeed);
                count = Stones > 0 ? DropCount + BubbleCount : 0;
                cs = Instantiate(compute);      // its own numbers
                kClear = cs.FindKernel("Clear");
                kPaint = cs.FindKernel("Paint");
                kStep = cs.FindKernel("Step");
                kFoam = cs.FindKernel("Foam");
                kParticles = cs.FindKernel("Particles");
                kStats = cs.FindKernel("Stats");
                qa = Grid(RenderTextureFormat.ARGBFloat);
                qb = Grid(RenderTextureFormat.ARGBFloat);
                fa = Grid(RenderTextureFormat.RGHalf);
                fb = Grid(RenderTextureFormat.RGHalf);
                push = Grid(RenderTextureFormat.ARGBHalf);
                gen = Grid(RenderTextureFormat.ARGBHalf);
                mask = Mask();
                hits = new ComputeBuffer(Nx * Nz, 4);
                particles = new ComputeBuffer(Mathf.Max(count, 1), ParticleStride);
                particles.SetData(new float[Mathf.Max(count, 1) * ParticleStride / 4]);
                stats = new ComputeBuffer(2, 16);

                cs.SetInt("_Nx", Nx);
                cs.SetInt("_Nz", Nz);
                cs.SetFloat("_Dx", cell);
                cs.SetFloat("_Depth", depth);
                cs.SetFloat("_Damp", Stones > 0 ? .3f : .1f);
                Refill(.02f);
                cs.SetFloat("_Still", Stones > 0 ? 0f : 1f);
                cs.SetInt("_ParticleCount", count);
                cs.SetInt("_DropCount", DropCount);
                cs.SetFloat("_DropRate", DropRate);
                cs.SetInt("_StoneCount", Stones);
                var stones = new Vector4[StoneMost];
                for (int k = 0; k < Stones; k++)
                {
                    Vector2 p = T.StoneAt(first + k) - rect.min, way = T.StoneWay(first + k) * Mathf.Sign(T.TopAlong(first + k));
                    stones[k] = new Vector4(p.x, p.y, way.x, way.y);
                }
                cs.SetVectorArray("_Stone", stones);
                cs.SetVector("_StoneSpec", new Vector4(T.StoneD * .5f, StoneUp, T.StoneW * .5f, T.StoneV));
                foreach (int k in new[] { kClear, kPaint, kStep, kFoam, kParticles, kStats }) cs.SetTexture(k, "_Mask", mask);
                foreach (int k in new[] { kClear, kPaint, kParticles }) cs.SetBuffer(k, "_Hits", hits);
                cs.SetBuffer(kParticles, "_Particles", particles);
                cs.SetBuffer(kStats, "_Particles", particles);
                foreach (int k in new[] { kStep, kFoam, kParticles }) cs.SetTexture(k, "_Push", push);
                cs.SetTexture(kPaint, "_PushOut", push);
                cs.SetTexture(kPaint, "_Gen", gen);
                cs.SetTexture(kFoam, "_GenIn", gen);
                foreach (int k in new[] { kFoam, kParticles, kStats }) cs.SetTexture(k, "_State", qa);
                foreach (var (q, f) in new[] { (qa, fa), (qb, fb) })
                {
                    cs.SetTexture(kClear, "_Qrw", q);
                    cs.SetTexture(kClear, "_FoamOut", f);
                    cs.Dispatch(kClear, Gx, Gz, 1);
                }

                water = new Material(surface) { name = "JW water (" + name + ")" };
                if (bump != null) water.SetTexture("_WaveMap", bump.GetTexture("_WaveMap"));
                water.SetVector("_Basin", new Vector4(rect.width, rect.height, cell, depth));
                water.SetVector("_At", new Vector4(rect.x, level, rect.y, 0f));
                water.SetVector("_HallMin", new Vector4(B.HallX0, B.VatFloor, 0f, 0f));
                water.SetVector("_HallMax", new Vector4(B.HallX1, B.Ceiling, B.HallZ1, 0f));
                water.SetVector("_Open", new Vector4(B.SkyX0, B.SkyX1, B.SkyZ0, B.SkyZ1));
                if (Stones == 0)
                {
                    water.SetFloat("_RippleTile", 3.1f);
                    water.SetFloat("_RippleStrength", .4f);
                    water.SetFloat("_Tile", .8f);
                    water.SetFloat("_SlurryAmount", .3f);
                }
                water.SetTexture("_State", qa);
                water.SetTexture("_FoamTex", fa);

                at = new GameObject("JW water (solved, " + name + ")").transform;
                at.SetParent(frame, false);
                at.localPosition = new Vector3(rect.x, level, rect.y);
                sheetMesh = SheetMesh();
                sheet = Child("JW water sheet", sheetMesh, water);
                if (count > 0)
                {
                    dots = new Material(spots) { name = "JW thrown water (" + name + ")" };
                    dots.SetFloat("_DropCount", DropCount);
                    dots.SetBuffer("_Particles", particles);
                    dotsMesh = DotsMesh();
                    spray = Child("JW thrown water", dotsMesh, dots);
                }
            }

            float StoneUp => B.GrindY + T.StoneOver - T.StoneD * .5f - level;    // a stone's middle over the still level
            int Gx => (Nx + 7) / 8;
            int Gz => (Nz + 7) / 8;

            RenderTexture Grid(RenderTextureFormat format)
            {
                var t = new RenderTexture(Nx, Nz, 0, format, RenderTextureReadWrite.Linear)
                {
                    name = "JW water " + Name, enableRandomWrite = true, filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp, useMipMap = false,
                };
                t.Create();
                return t;
            }

            // Water everywhere but in what stands in it: each grindstone where it cuts the surface, and the still colliders
            // that cross the level (the ladders; in the vat whatever stands down into it). They are all square to the frame.
            Texture2D Mask()
            {
                var px = new byte[Nx * Nz];
                for (int i = 0; i < px.Length; i++) px[i] = 255;
                void Out(float x0, float x1, float z0, float z1)
                {
                    for (int j = Mathf.Max(0, Mathf.CeilToInt((z0 - rect.y) / cell - .5f)); j < Nz && rect.y + (j + .5f) * cell < z1; j++)
                        for (int i = Mathf.Max(0, Mathf.CeilToInt((x0 - rect.x) / cell - .5f)); i < Nx && rect.x + (i + .5f) * cell < x1; i++) px[j * Nx + i] = 0;
                }
                float chord = Chord - .04f;
                for (int k = 0; k < Stones; k++)
                {
                    Vector2 p = T.StoneAt(first + k), w = T.StoneWay(first + k);
                    float hx = Mathf.Abs(w.x) > .5f ? chord : T.StoneW * .5f, hz = Mathf.Abs(w.x) > .5f ? T.StoneW * .5f : chord;
                    Out(p.x - hx, p.x + hx, p.y - hz, p.y + hz);
                }
                Physics.SyncTransforms();
                var mid = new Vector3(rect.center.x, level, rect.center.y);
                foreach (var c in Physics.OverlapBox(frame.TransformPoint(mid), new Vector3(rect.width * .5f - .05f, .02f, rect.height * .5f - .05f), frame.rotation, ~0, QueryTriggerInteraction.Ignore))
                {
                    if (c.name.StartsWith("JW grindstone", StringComparison.Ordinal) || c.attachedRigidbody != null || c.GetComponentInParent<ICharacterDriver>() != null) continue;
                    var b = c.bounds;
                    Vector3 lo = frame.InverseTransformPoint(b.min), hi = frame.InverseTransformPoint(b.max);
                    if (Mathf.Abs(hi.x - lo.x) > rect.width * .9f && Mathf.Abs(hi.z - lo.z) > rect.height * .9f) continue;   // the bed
                    Out(Mathf.Min(lo.x, hi.x), Mathf.Max(lo.x, hi.x), Mathf.Min(lo.z, hi.z), Mathf.Max(lo.z, hi.z));
                }
                foreach (byte p in px) if (p > 0) WetCells++;
                var tex = new Texture2D(Nx, Nz, TextureFormat.R8, false, true) { name = "JW water mask", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
                tex.SetPixelData(px, 0);
                tex.Apply(false, true);
                return tex;
            }

            float Chord => Mathf.Sqrt(Mathf.Max(0f, T.StoneD * T.StoneD * .25f - StoneUp * StoneUp));   // half a stone's length at the surface

            MeshRenderer Child(string label, Mesh mesh, Material material)
            {
                var go = new GameObject(label);
                go.transform.SetParent(at, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterial = material;
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.lightProbeUsage = LightProbeUsage.Off;
                r.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
                r.allowOcclusionWhenDynamic = false;
                return r;
            }

            Mesh SheetMesh()
            {
                var v = new Vector3[(Nx + 1) * (Nz + 1)];
                for (int j = 0; j <= Nz; j++) for (int i = 0; i <= Nx; i++) v[j * (Nx + 1) + i] = new Vector3(i * cell, 0f, j * cell);
                var t = new int[Nx * Nz * 6];
                int k = 0;
                for (int j = 0; j < Nz; j++)
                    for (int i = 0; i < Nx; i++)
                    {
                        int a = j * (Nx + 1) + i, b = a + Nx + 1, c = a + 1, d = b + 1;   // b along z, c along x
                        t[k++] = a; t[k++] = b; t[k++] = c;
                        t[k++] = c; t[k++] = b; t[k++] = d;
                    }
                var m = new Mesh { name = "JW water sheet", indexFormat = IndexFormat.UInt32, vertices = v };
                m.SetTriangles(t, 0, false);
                m.bounds = new Bounds(new Vector3(rect.width * .5f, 0f, rect.height * .5f), new Vector3(rect.width, 2f, rect.height));
                return m;
            }

            // `count` quads with no places of their own: the shader reads particle (vertex / 4)
            Mesh DotsMesh()
            {
                var m = new Mesh { name = "JW thrown water", indexFormat = IndexFormat.UInt32 };
                m.SetVertexBufferParams(count * 4, new VertexAttributeDescriptor(VertexAttribute.Position, VertexAttributeFormat.Float16, 4));
                var idx = new int[count * 6];
                for (int p = 0, k = 0; p < count; p++)
                {
                    int a = p * 4;
                    idx[k++] = a; idx[k++] = a + 2; idx[k++] = a + 1;
                    idx[k++] = a + 1; idx[k++] = a + 2; idx[k++] = a + 3;
                }
                const MeshUpdateFlags quiet = MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices;
                m.SetIndexBufferParams(idx.Length, IndexFormat.UInt32);
                m.SetIndexBufferData(idx, 0, 0, idx.Length, quiet);
                var bounds = new Bounds(new Vector3(rect.width * .5f, .5f, rect.height * .5f), new Vector3(rect.width + 2f, 4f, rect.height + 2f));
                m.subMeshCount = 1;
                m.SetSubMesh(0, new SubMeshDescriptor(0, idx.Length) { firstVertex = 0, vertexCount = count * 4, bounds = bounds }, quiet);
                m.bounds = bounds;
                return m;
            }

            public bool Seen(Camera eye)
            {
                if (!sheet.isVisible && (spray == null || !spray.isVisible)) return false;
                if (eye == null) return true;
                var e = frame.InverseTransformPoint(eye.transform.position);
                float x = Mathf.Max(rect.xMin - e.x, 0f, e.x - rect.xMax), z = Mathf.Max(rect.yMin - e.z, 0f, e.z - rect.yMax), y = e.y - level;
                bool close = x * x + y * y + z * z < near * near;
                if (spray != null && spray.enabled != close) spray.enabled = close;
                return close;
            }

            // -------------------------------------------------------------- what stirs it

            void Add(Vector2 mid, Vector2 along, float halfAlong, float halfAcross, float head, float drag, Vector2 v, float foam, float slurry, float soft)
            {
                if (obs >= Obstacles) return;
                obA[obs] = new Vector4(mid.x, mid.y, halfAlong, halfAcross);
                obB[obs] = new Vector4(along.x, along.y, head, drag);
                obC[obs] = new Vector4(v.x, v.y, foam, slurry);
                obD[obs] = new Vector4(soft, 0f, 0f, 0f);
                obs++;
            }

            void Stir(float dt)
            {
                obs = 0;
                float t = simTime;
                for (int k = 0; k < Stones; k++)
                {
                    Vector2 mid = T.StoneAt(first + k) - rect.min, way = T.StoneWay(first + k) * Mathf.Sign(T.TopAlong(first + k)), across = new Vector2(-way.y, way.x);
                    // its flanks drag the water along with them (the stone's speed, from nothing at the bed to this at the surface)
                    float along = T.StoneV * -StoneUp / (T.StoneD * .5f);
                    foreach (float s in new[] { -1f, 1f })
                        Add(mid + across * (s * (T.StoneW * .5f + .12f)), way, Chord * .95f, .14f, 0f, .75f, way * (along * .85f), .05f, .07f, .1f);
                    // its rim: drawn up where it comes out, driven down and out where it goes in - in uneven beats
                    float beat = Mathf.Sin(t * (7.1f + .37f * k) + k * 1.9f) * .6f + Mathf.Sin(t * (11.3f - .53f * k) + k * 4.1f) * .4f;
                    float other = Mathf.Sin(t * (6.3f + .41f * k) + k * 2.7f) * .6f + Mathf.Sin(t * (12.7f - .29f * k) + k) * .4f;
                    Add(mid - way * (Chord + .08f), way, .2f, T.StoneW * .5f + .12f, -.055f - .04f * beat, .35f, way * .5f, .28f + .14f * beat, .12f, .16f);
                    Add(mid + way * (Chord + .06f), way, .2f, T.StoneW * .5f + .16f, .07f + .055f * other, .5f, way * .9f, .6f + .3f * other, .16f, .16f);
                }
                Drips(t);
                Waders(dt);
            }

            // The vat: polish off the arms' pads at each end of their swing, and a drop off the works now and then.
            void Drips(float t)
            {
                if (Stones == 0)
                {
                    double now = ObstacleClock.Now;
                    if (!double.IsNaN(armWas) && now > armWas && now - armWas < 1.0)
                        foreach (var arm in home.arms)
                        {
                            if (arm == null || arm.Way == null) continue;
                            // an end of its swing: a quarter and three quarters round (RoyalJewelWorkshopTimes.ArmSide)
                            double End(double when) => Math.Floor(2.0 * (when / T.ArmT + T.ArmPhase[arm.Index]) - .5);
                            if (End(now) == End(armWas)) continue;
                            Vector3 on = arm.Way.Point(arm.S, out Vector3 dir);
                            var side = new Vector2(dir.z, -dir.x).normalized * (((long)End(now) & 1) == 0 ? 2.2f : -2.2f);
                            var spot = new Vector2(on.x, on.z) + side - rect.min;
                            for (int i = 0; i < 3; i++) drips.Add((spot + UnityEngine.Random.insideUnitCircle * .8f, t + 1.4f + .18f * i, .5f));
                        }
                    armWas = now;
                    if (t > nextDrip)
                    {
                        nextDrip = t + UnityEngine.Random.Range(.25f, .8f);
                        drips.Add((new Vector2(UnityEngine.Random.Range(1f, rect.width - 1f), UnityEngine.Random.Range(1f, rect.height - 1f)), t, .45f));
                    }
                }
                for (int i = drips.Count - 1; i >= 0; i--)
                {
                    float age = t - drips[i].when;
                    if (age > .22f || age < -5f) { drips.RemoveAt(i); continue; }
                    if (age >= 0f) Add(drips[i].at, Vector2.right, drips[i].size, drips[i].size, .16f * Mathf.Sin(age / .22f * Mathf.PI), 0f, Vector2.zero, 1.2f, 0f, drips[i].size);
                }
            }

            // Whoever is in it: the water they push aside and take along, a crater and white water as they fall in.
            void Waders(float dt)
            {
                waders.Clear();
                var mid = new Vector3(rect.center.x, level - depth * .5f + .2f, rect.center.y);
                int n = Physics.OverlapBoxNonAlloc(frame.TransformPoint(mid), new Vector3(rect.width * .5f, depth * .5f + .2f, rect.height * .5f), found, frame.rotation, ~0, QueryTriggerInteraction.Ignore);
                for (int i = 0; i < n; i++)
                {
                    var c = found[i];
                    var body = c.attachedRigidbody;
                    var driver = body != null || c is CharacterController ? c.GetComponentInParent<ICharacterDriver>() : null;
                    if (driver == null || driver.FollowTarget == null) continue;
                    int id = driver.FollowTarget.GetInstanceID();
                    // (a client's pawns are drawn, not simulated - no velocity to read, and they fell in without a crater: measured)
                    var v = body == null ? ((CharacterController)c).velocity : body.isKinematic ? IcePondSpeeds.Of(driver) : body.linearVelocity;
                    if (waders.TryGetValue(id, out var had)) { had.box.Encapsulate(c.bounds); waders[id] = (had.box, Vector3.Lerp(had.v, v, .3f)); }
                    else waders[id] = (c.bounds, v);
                }
                float surface = frame.TransformPoint(new Vector3(0f, level, 0f)).y;
                foreach (var kv in waders)
                {
                    var b = kv.Value.box;
                    float under = surface - b.min.y;
                    if (under <= 0f) continue;
                    if (!since.TryGetValue(kv.Key, out float fell)) { since[kv.Key] = fell = Time.time; FellIn++; FellSpeeds += Mathf.Max(0f, -kv.Value.v.y); }
                    float age = Time.time - fell;
                    var at2 = frame.InverseTransformPoint(b.center);
                    var v = frame.InverseTransformDirection(kv.Value.v);
                    float r = Mathf.Clamp(Mathf.Max(b.extents.x, b.extents.z), Mathf.Max(.18f, cell), .5f), hit = Mathf.Clamp01(-v.y / 6f) + .3f;
                    var flat = new Vector2(v.x, v.z);
                    float crater = age < .22f ? hit * .5f * (1f - age / .22f) : 0f;
                    Add(new Vector2(at2.x, at2.z) - rect.min, Vector2.right, r, r, Mathf.Min(under, .5f) * .22f + crater, .6f, flat * .7f, age < .5f ? 1.7f * hit : .4f * Mathf.Clamp01(flat.magnitude - .3f), 0f, Mathf.Max(.15f, cell));
                }
                gone.Clear();
                foreach (int id in since.Keys) if (!waders.ContainsKey(id)) gone.Add(id);
                foreach (int id in gone) since.Remove(id);
            }

            // -------------------------------------------------------------- running it

            public void Run(float seconds, bool withParticles)
            {
                Stir(seconds);
                cs.SetInt("_ObstacleCount", obs);
                cs.SetVectorArray("_ObA", obA);
                cs.SetVectorArray("_ObB", obB);
                cs.SetVectorArray("_ObC", obC);
                cs.SetVectorArray("_ObD", obD);
                cs.Dispatch(kPaint, Gx, Gz, 1);
                int n = Mathf.Clamp(Mathf.CeilToInt(seconds / dtMax), 1, MostSubsteps);
                float dt = Mathf.Min(seconds / n, dtMax);
                cs.SetFloat("_Dt", dt);
                for (int i = 0; i < n; i++)
                {
                    cs.SetFloat("_Mix", 0f);
                    cs.SetTexture(kStep, "_Qin", qa);
                    cs.SetTexture(kStep, "_Qrw", qb);
                    cs.Dispatch(kStep, Gx, Gz, 1);
                    cs.SetFloat("_Mix", .5f);
                    cs.SetTexture(kStep, "_Qin", qb);
                    cs.SetTexture(kStep, "_Qrw", qa);
                    cs.Dispatch(kStep, Gx, Gz, 1);
                }
                float done = dt * n;
                simTime += done;
                if (simTime > 3600f) { simTime -= 3600f; nextDrip = 0f; drips.Clear(); }
                cs.SetFloat("_SimTime", simTime);
                cs.SetFloat("_FrameDt", done);
                cs.SetTexture(kFoam, "_FoamIn", fa);
                cs.SetTexture(kFoam, "_FoamOut", fb);
                cs.Dispatch(kFoam, Gx, Gz, 1);
                (fa, fb) = (fb, fa);
                water.SetTexture("_FoamTex", fa);
                if (count == 0 || !withParticles) return;
                cs.SetInt("_Frame", (int)tick++);
                cs.SetTexture(kParticles, "_FoamTex", fa);
                cs.Dispatch(kParticles, (count + 255) / 256, 1, 1);
            }

            // Some seconds of it now, as the section loads: the troughs' currents are going.
            public void Warm(float seconds)
            {
                for (float t = 0f; t < seconds; t += LongestFrame) Run(LongestFrame, t > seconds - 1.5f);
            }

            public void Refill(float perSecond) => cs.SetFloat("_Refill", perSecond);

            public Numbers Measure()
            {
                cs.SetTexture(kStats, "_FoamTex", fa);
                cs.SetBuffer(kStats, "_StatsOut", stats);
                cs.Dispatch(kStats, 1, 1, 1);
                var v = new Vector4[2];
                stats.GetData(v);
                float wet = Mathf.Max(1f, v[0].y);
                return new Numbers { volume = v[0].x, speed = v[0].z / wet, foam = v[0].w / wet, highest = v[1].x, fastest = v[1].y, drops = Mathf.RoundToInt(v[1].z), bubbles = Mathf.RoundToInt(v[1].w) };
            }

            // What a 60 fps frame of it costs this GPU: `runs` of them, waited for (ms each).
            public float Cost(int runs = 60)
            {
                var sync = new Vector4[2];
                stats.GetData(sync);
                var clock = System.Diagnostics.Stopwatch.StartNew();
                for (int i = 0; i < runs; i++) Run(1f / 60f, true);
                cs.Dispatch(kStats, 1, 1, 1);
                stats.GetData(sync);
                return (float)clock.Elapsed.TotalMilliseconds / runs;
            }

            public string Describe() => Name + " " + Nx + "×" + Nz + "칸(" + (cell * 100f).ToString("0") + " cm, 수면 " + level.ToString("0.00") + ", 물 " + WetCells + "칸)" + (count > 0 ? " · 입자 " + count : "");

            public void Dispose()
            {
                hits.Release();
                particles.Release();
                stats.Release();
                foreach (var t in new[] { qa, qb, fa, fb, push, gen }) { t.Release(); Destroy(t); }
                foreach (var o in new Object[] { mask, water, dots, sheetMesh, dotsMesh, cs }) if (o != null) Destroy(o);
            }
        }
    }
}
