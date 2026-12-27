using System;
using System.Collections.Generic;
using ChessFight.Game;
using UnityEngine;
#if CF_URP
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.RendererUtils;
using UnityEngine.Rendering.Universal;
#endif
using B = ChessFight.PawnRush.RoyalJewelWorkshopBuilder;

namespace ChessFight.PawnRush
{
    // The workshop's polished floor (R1123, 2026-12-27; the user: "세공실 바닥을 지금 main에 들어 있는 대계단 현관홀을 참고 해서
    // 업그레이드 시켜줘"). The entrance hall's floor (JY's look, Shaders/Look3) for the floors this map already has: pale slabs each
    // cut from another place of the block, hair joints, brass and jewel-coloured stone let in, and what stands on it mirrored.
    // The models' slot "floor" is drawn with Floor/JewelFloor.shader in place of JW_Floor; the shader reckons the slabs, the band
    // round each floor, the cut stones where slabs meet and the jewel stars from the tables below, in the builder's frame. A
    // picture only: no mesh, collider, rule, clock or network change. The stars lie where one stops for breath and are flat and
    // unlit, so they are not taken for the light plates (raised, ringed in gold) or for the way's gold chevrons.
    public sealed partial class RoyalJewelWorkshopDressing
    {
        static readonly Action<RoyalJewelWorkshopDressing> PolishedFloor = d =>
        {
            if (JewelFloor.Enabled) JewelFloor.Lay(d, d.materials, d.Models, d.Frame);
        };
    }

    public sealed class JewelFloor : MonoBehaviour
    {
        /// <summary>Off: the floor as it was, JW_Floor (a switch for comparing).</summary>
        public static bool Enabled = true;
        /// <summary>Off: the floor mirrors only the hall's round pictures (JewelHallProbes), as low graphics do.</summary>
        public static bool Follows = true;
        /// <summary>The reflections are followed in a picture this many times smaller than the frame.</summary>
        public static int Share = 2;

        const string ShaderPath = "RoyalJewelWorkshopFx/Floor/JewelFloor", Slot = "JW_Floor";
        const string Marble = "PawnRushGrandStairHall/Look3/Hall3_Marble", Waves = "PawnRushGrandStairHall/Look3/Hall3_Waves";   // the hall's own stone
        const float FarOff = 45f;                    // no reflection is followed for a camera this far outside the hall (m)

        // The band: in the yard inside the pits' marble copings (.52 m), on the lofts beside the gold line let in along their edge.
        const float YardIn = .60f, YardBand = .18f, LoftIn = .365f, LoftBand = .24f, Field = LoftIn + LoftBand;
        const float Storey = B.SawY - B.YardY;       // from one floor to the next above it

        struct Tile { public float x0, z0, x1, z1, y, inset, band, gx, gz, sx, sz; }

        static Tile Yard(float x0, float z0, float x1, float z1, float gx) =>
            new Tile { x0 = x0, z0 = z0, x1 = x1, z1 = z1, y = B.YardY, inset = YardIn, band = YardBand, gx = gx, gz = 0f, sx = 2f, sz = 2f };

        // The slabs of a loft: so many across the box fx0 - fz1 inside its band.
        static Tile Loft(float x0, float z0, float x1, float z1, float y, float fx0, float fz0, float fx1, float fz1, int nx, int nz) => new Tile
        {
            x0 = x0, z0 = z0, x1 = x1, z1 = z1, y = y, inset = LoftIn, band = LoftBand, gx = fx0 + Field, gz = fz0 + Field,
            sx = (fx1 - fx0 - 2f * Field) / nx, sz = (fz1 - fz0 - 2f * Field) / nz,
        };

        // The floors as jw_map.py lays them; where two meet their boxes overlap, so that the band goes round the whole. The yard's
        // slabs are 2 m, their corners on the gold diamonds the model has (at the start those stand a metre off the others).
        static readonly Tile[] Floors =
        {
            Yard(-3f, 0f, 6f, 10f, 1f), Yard(B.ApronX0, 0f, 6f, B.ApronZ1, 1f),
            Yard(B.HallX0, 0f, -26.7f, 11.5f, 0f), Yard(B.HallX0, 10f, -23f, 11.5f, 0f), Yard(-25f, 10f, -23f, B.YardZ1, 0f),
            Yard(B.HallX0, 30.6f, 17.5f, B.YardZ1, 0f), Yard(-25f, 29.5f, 17.5f, B.YardZ1, 0f),
            Loft(B.StripX0, B.SawZ0, B.HallX1, B.SawZ1, B.SawY, B.StripX0, B.SawZ0, B.HallX1, B.SawZ1, 4, 12),
            Loft(B.SawWingX0, B.SawWingZ0, B.HallX1, B.SawZ1, B.SawY, B.StripX0, B.SawZ0, B.HallX1, B.SawZ1, 4, 12),
            Loft(B.StripX0, B.GrindZ0, B.HallX1, B.Row1Z0, B.GrindY, B.StripX0, B.GrindZ0, B.HallX1, B.Row1Z0, 4, 2),
            Loft(B.StripX0, 97f, B.HallX1, B.GrindZ1, B.GrindY, B.StripX0, 97f, B.HallX1, B.GrindZ1, 4, 2),
            Loft(B.GrindWingX0, B.GrindWingZ0, 4f, B.GrindZ1, B.GrindY, B.GrindWingX0, B.GrindWingZ0, 4f, B.GrindZ1, 3, 3),
            Loft(B.StripX0, B.PolishZ0, B.HallX1, B.PolishZ1, B.PolishY, B.StripX0, B.PolishZ0, B.HallX1, B.PolishZ1, 4, 7),
            Loft(B.PolishWingX0, B.PolishWingZ0, B.HallX1, B.PolishZ1, B.PolishY, B.StripX0, B.PolishZ0, B.HallX1, B.PolishZ1, 4, 7),
            Loft(B.ShelfX0, B.ShelfZ0, B.HallX1, B.HallZ1, B.ShelfY, B.ShelfX0, B.ShelfZ0, B.HallX1, B.HallZ1, 8, 6),
        };

        // Where one stops for breath: the start and the far side of the sieves, in their ring; and, where a light plate lies further
        // along the same floor, the star alone (a ring would read as one more plate): the yard's corner, the lofts' turns.
        static readonly Vector4[] Stars =     // middle x, z, reach (below 0: no ring), height
        {
            new Vector4(1f, 6f, 2.2f, B.YardY), new Vector4(-29f, 4f, 1.75f, B.YardY), new Vector4(-28f, 32f, -1.05f, B.YardY),
            new Vector4(B.RowX, 63.495f, -1.5f, B.SawY), new Vector4(B.RowX, 99f, -1.1f, B.GrindY),
        };

        static readonly int FrameId = Shader.PropertyToID("_JFFrame"), RectId = Shader.PropertyToID("_JFRect"), RowId = Shader.PropertyToID("_JFRow"),
                            GridId = Shader.PropertyToID("_JFGrid"), StarId = Shader.PropertyToID("_JFStar"), SpanId = Shader.PropertyToID("_JFSpan"), StoreyId = Shader.PropertyToID("_JFStorey"),
                            OwnId = Shader.PropertyToID("_Own"), OnId = Shader.PropertyToID("_JFMirrorOn");

        Transform frame;
        Material look, before;
        readonly List<Renderer> floors = new List<Renderer>();

        public Material Look => look;
        public int Pieces => floors.Count;

        public static void Lay(RoyalJewelWorkshopDressing d, Dictionary<string, Material> library, List<Transform> models, Transform frame)
        {
#if CF_URP
            var shader = Resources.Load<Shader>(ShaderPath);
            var marble = Resources.Load<Texture2D>(Marble);
            var waves = Resources.Load<Texture2D>(Waves);
            if (shader == null || !shader.isSupported || marble == null || waves == null || !library.TryGetValue(Slot, out var old) || old == null)
            {
                Debug.LogWarning("[왕실 세공실 바닥] 셰이더나 대리석 그림이 없음: 바닥은 전 재질 그대로");
                return;
            }
            var floor = d.gameObject.AddComponent<JewelFloor>();
            floor.frame = frame;
            floor.before = old;
            floor.look = new Material(shader) { name = "JW polished marble", hideFlags = HideFlags.DontSave };
            floor.look.SetTexture("_Marble", marble);
            floor.look.SetTexture("_Waves", waves);
            library[Slot] = floor.look;                                  // the far halves, hung a frame later, take it from here
            var own = new MaterialPropertyBlock();
            own.SetFloat(OwnId, 1f);
            foreach (var pivot in models)
                foreach (var r in pivot.GetComponentsInChildren<Renderer>(true))
                {
                    var mats = r.sharedMaterials;
                    bool any = false;
                    for (int i = 0; i < mats.Length; i++)
                        if (mats[i] == old)
                        {
                            mats[i] = floor.look;
                            any = true;
                        }
                    if (!any) continue;
                    r.sharedMaterials = mats;
                    if (pivot.parent != frame) r.SetPropertyBlock(own);      // a moving piece carries its own stone along (its far half copies this)
                    floor.floors.Add(r);
                }
            Debug.Log("[왕실 세공실 바닥] 대리석 판석 바닥: 부품 " + floor.floors.Count + " · 바닥 " + Floors.Length + " · 별 " + Stars.Length);
            floor.Begin();
#endif
        }

        /// <summary>The new floor or the one before it, on every piece there is by now (the editor's pictures compare them).</summary>
        public void Show(bool polished)
        {
            Material to = polished ? look : before, from = polished ? before : look;
            foreach (var r in GetComponentsInChildren<Renderer>(true))
            {
                var mats = r.sharedMaterials;
                bool any = false;
                for (int i = 0; i < mats.Length; i++)
                    if (mats[i] == from) { mats[i] = to; any = true; }
                if (any) r.sharedMaterials = mats;
            }
        }

        void Tell()
        {
            var rect = new Vector4[16];
            var row = new Vector4[16];
            var grid = new Vector4[16];
            var star = new Vector4[12];
            var span = new Vector4[8];
            int n = 0, m = 0;
            for (int s = 0; s < span.Length; s++)                        // storey by storey: a pixel asks only its own storey's floors
            {
                span[s].x = n;
                foreach (var f in Floors)
                {
                    if (Mathf.RoundToInt(f.y / Storey) != s) continue;
                    rect[n] = new Vector4(f.x0, f.z0, f.x1, f.z1);
                    row[n] = new Vector4(f.y, f.inset, f.band, 0f);
                    grid[n++] = new Vector4(f.gx, f.gz, f.sx, f.sz);
                }
                span[s].y = n;
                span[s].z = m;
                foreach (var t in Stars) if (Mathf.RoundToInt(t.w / Storey) == s) star[m++] = t;
                span[s].w = m;
            }
            Shader.SetGlobalVectorArray(RectId, rect);
            Shader.SetGlobalVectorArray(RowId, row);
            Shader.SetGlobalVectorArray(GridId, grid);
            Shader.SetGlobalVectorArray(StarId, star);
            Shader.SetGlobalVectorArray(SpanId, span);
            Shader.SetGlobalFloat(StoreyId, 1f / Storey);
            Shader.SetGlobalMatrix(FrameId, Matrix4x4.TRS(frame.position, frame.rotation, Vector3.one).inverse);
        }

        void OnDestroy()
        {
            if (look != null) Destroy(look);
        }

#if CF_URP
        static readonly Plane[] planes = new Plane[6];
        static string[] levels;
        Pass pass;
        bool listening;

        // The "Mobile" quality level or the 낮음 preset: the round pictures only (Look3Mirror's rule).
        static bool Weak()
        {
            if (levels == null) levels = QualitySettings.names;
            int q = QualitySettings.GetQualityLevel();
            return q >= 0 && q < levels.Length && levels[q].Contains("Mobile") || GameSettings.Preset == 0;
        }

        void Begin()
        {
            Tell();
            pass = new Pass(look);
            Listen(true);
        }

        void OnEnable()
        {
            if (pass != null) { Tell(); Listen(true); }
        }

        void OnDisable()
        {
            Listen(false);
            Shader.SetGlobalFloat(OnId, 0f);
        }

        void Listen(bool on)
        {
            if (on == listening) return;
            listening = on;
            if (on) RenderPipelineManager.beginCameraRendering += Drawn;
            else RenderPipelineManager.beginCameraRendering -= Drawn;
        }

        void Drawn(ScriptableRenderContext context, Camera camera)
        {
            Shader.SetGlobalFloat(OnId, 0f);
            if (frame == null) return;
            Shader.SetGlobalMatrix(FrameId, Matrix4x4.TRS(frame.position, frame.rotation, Vector3.one).inverse);
            if (!Follows || Weak() || camera.cameraType == CameraType.Preview || camera.cameraType == CameraType.Reflection) return;
            var data = camera.GetUniversalAdditionalCameraData();
            if (data == null || data.renderType != CameraRenderType.Base || data.scriptableRenderer == null || !Seen(camera)) return;
            Shader.SetGlobalFloat(OnId, 1f);                             // the floor is drawn without what it mirrors; the pass lays it on
            data.scriptableRenderer.EnqueuePass(pass);
        }

        bool Seen(Camera camera)
        {
            Vector3 at = frame.InverseTransformPoint(camera.transform.position);
            if (at.x < B.HallX0 - FarOff || at.x > B.HallX1 + FarOff || at.z < -FarOff || at.z > B.HallZ1 + FarOff) return false;
            GeometryUtility.CalculateFrustumPlanes(camera, planes);
            foreach (var r in floors) if (r != null && r.enabled && GeometryUtility.TestPlanesAABB(planes, r.bounds)) return true;
            return false;
        }

        // After Look3Mirror's pass: follow at half size, soften up and down and across, lay it on the floor in full size.
        sealed class Pass : ScriptableRenderPass
        {
            static readonly ShaderTagId FollowTag = new ShaderTagId("JewelFollow"), LayTag = new ShaderTagId("JewelLay");
            static readonly int PictureId = Shader.PropertyToID("_JFPicture"), WhereId = Shader.PropertyToID("_JFWhere"), FromId = Shader.PropertyToID("_JFFrom"), SizeId = Shader.PropertyToID("_JFSize");
            readonly Material material;
            readonly int up, across, smooth;

            public Pass(Material floor)
            {
                material = floor;
                up = floor.FindPass("Up and down"); across = floor.FindPass("Across"); smooth = floor.FindPass("Smooth");
                renderPassEvent = RenderPassEvent.BeforeRenderingTransparents;
                ConfigureInput(ScriptableRenderPassInput.Depth | ScriptableRenderPassInput.Color);
                requiresIntermediateTexture = true;
            }

            sealed class Draw { public RendererListHandle floors; public Vector4 size; public TextureHandle picture, where; }
            sealed class Soften { public Material material; public TextureHandle from, where; public int pass; }

            public override void RecordRenderGraph(RenderGraph graph, ContextContainer frame)
            {
                var resources = frame.Get<UniversalResourceData>();
                var camera = frame.Get<UniversalCameraData>();
                var rendering = frame.Get<UniversalRenderingData>();
                int share = Mathf.Clamp(Share, 1, 4), w = Mathf.Max(1, camera.cameraTargetDescriptor.width / share), h = Mathf.Max(1, camera.cameraTargetDescriptor.height / share);
                var size = new Vector4(w, h, 1f / w, 1f / h);
                TextureHandle Make(string name, GraphicsFormat format) => graph.CreateTexture(new TextureDesc(w, h) { name = name, format = format, clearBuffer = true, clearColor = Color.clear, filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, msaaSamples = MSAASamples.None });
                var a = Make("_JFMirrorA", GraphicsFormat.R16G16B16A16_SFloat);
                var b = Make("_JFMirrorB", GraphicsFormat.R16G16B16A16_SFloat);
                var where = Make("_JFMirrorWhere", GraphicsFormat.R32G32_SFloat);
                RendererListHandle Floors(ShaderTagId tag) => graph.CreateRendererList(new RendererListParams(rendering.cullResults,
                    new DrawingSettings(tag, new SortingSettings(camera.camera) { criteria = SortingCriteria.CommonOpaque }) { perObjectData = rendering.perObjectData, enableInstancing = true },
                    new FilteringSettings(RenderQueueRange.all)));

                if (resources.cameraDepthTexture.IsValid() && resources.cameraOpaqueTexture.IsValid())
                {
                    using (var builder = graph.AddRasterRenderPass<Draw>("Jewel floor: follow", out var data))
                    {
                        data.floors = Floors(FollowTag);
                        data.size = size;
                        builder.UseRendererList(data.floors);
                        builder.UseTexture(resources.cameraDepthTexture);
                        builder.UseTexture(resources.cameraOpaqueTexture);
                        builder.SetRenderAttachment(a, 0, AccessFlags.Write);
                        builder.SetRenderAttachment(where, 1, AccessFlags.Write);
                        builder.AllowGlobalStateModification(true);
                        builder.SetRenderFunc((Draw d, RasterGraphContext c) =>
                        {
                            c.cmd.SetGlobalVector(SizeId, d.size);
                            c.cmd.DrawRendererList(d.floors);
                        });
                    }
                    Blur(graph, a, b, where, up);
                    Blur(graph, b, a, where, across);
                    Blur(graph, a, b, where, smooth);
                }
                // (without a followed picture b and where are empty, and the floor takes the round pictures)
                using (var builder = graph.AddRasterRenderPass<Draw>("Jewel floor: lay", out var data))
                {
                    data.floors = Floors(LayTag);
                    data.size = size; data.picture = b; data.where = where;
                    builder.UseRendererList(data.floors);
                    builder.UseTexture(b);
                    builder.UseTexture(where);
                    if (resources.ssaoTexture.IsValid()) builder.UseTexture(resources.ssaoTexture);
                    builder.SetRenderAttachment(resources.activeColorTexture, 0, AccessFlags.ReadWrite);
                    builder.SetRenderAttachmentDepth(resources.activeDepthTexture, AccessFlags.Read);
                    builder.AllowGlobalStateModification(true);
                    builder.SetRenderFunc((Draw d, RasterGraphContext c) =>
                    {
                        c.cmd.SetGlobalVector(SizeId, d.size);
                        c.cmd.SetGlobalTexture(PictureId, d.picture);
                        c.cmd.SetGlobalTexture(WhereId, d.where);
                        c.cmd.DrawRendererList(d.floors);
                    });
                }
            }

            void Blur(RenderGraph graph, TextureHandle from, TextureHandle to, TextureHandle where, int pass)
            {
                using (var builder = graph.AddRasterRenderPass<Soften>("Jewel floor: soften", out var data))
                {
                    data.material = material; data.from = from; data.where = where; data.pass = pass;
                    builder.UseTexture(from);
                    builder.UseTexture(where);
                    builder.SetRenderAttachment(to, 0, AccessFlags.WriteAll);
                    builder.AllowGlobalStateModification(true);
                    builder.SetRenderFunc((Soften d, RasterGraphContext c) =>
                    {
                        c.cmd.SetGlobalTexture(FromId, d.from);
                        c.cmd.SetGlobalTexture(WhereId, d.where);
                        c.cmd.DrawProcedural(Matrix4x4.identity, d.material, d.pass, MeshTopology.Triangles, 3, 1);
                    });
                }
            }
        }
#endif
    }
}
