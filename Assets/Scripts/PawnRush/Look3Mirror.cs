#if CF_URP
using System.Collections.Generic;
using ChessFight.Game;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.RendererUtils;
using UnityEngine.Rendering.Universal;

namespace ChessFight.PawnRush
{
    /// <summary>
    /// The polished floor's reflection (JY's look, 2026-12-27; Shaders/Look3/Look3Mirror). Sits on a hall picture and works while that
    /// picture is shown: before the see-through things are drawn it follows the reflections at half size and softens them, and the floor's
    /// second pass lays them on. Without it (a camera that has no depth or no picture of what is behind) the floor takes the room's round picture.
    /// </summary>
    public sealed class Look3Mirror : MonoBehaviour
    {
        static readonly int OnId = Shader.PropertyToID("_Look3MirrorOn");
        static readonly Plane[] planes = new Plane[6];
        readonly List<Renderer> floors = new List<Renderer>();
        Pass pass;

        /// <summary>Off: the floor mirrors only the room's round picture (weak computers).</summary>
        public static bool Follows = true;
        /// <summary>The reflections are followed in a picture this many times smaller than the frame (1: as large, four times the work).</summary>
        public static int Share = 2;

        static string[] levels;

        // The "Mobile" quality level or the 낮음 preset: the round picture only (YardAtmosphere's rule).
        static bool Weak()
        {
            if (levels == null) levels = QualitySettings.names;
            int q = QualitySettings.GetQualityLevel();
            return q >= 0 && q < levels.Length && levels[q].Contains("Mobile") || GameSettings.Preset == 0;
        }

        void OnEnable()
        {
            floors.Clear();
            foreach (var r in GetComponentsInChildren<Renderer>(true))
                if (r.sharedMaterial != null && r.sharedMaterial.shader != null && r.sharedMaterial.shader.name == "ChessFight/Look3 Mirror") floors.Add(r);
            pass = floors.Count > 0 ? new Pass(floors[0].sharedMaterial) : null;
            RenderPipelineManager.beginCameraRendering += Begin;
        }

        void OnDisable()
        {
            RenderPipelineManager.beginCameraRendering -= Begin;
            Shader.SetGlobalFloat(OnId, 0f);
            pass = null;
        }

        void Begin(ScriptableRenderContext context, Camera camera)
        {
            Shader.SetGlobalFloat(OnId, 0f);                                        // this camera's own pass turns it on
            if (pass == null || !Follows || Weak() || camera.cameraType == CameraType.Preview || camera.cameraType == CameraType.Reflection) return;
            var data = camera.GetUniversalAdditionalCameraData();
            if (data == null || data.renderType != CameraRenderType.Base || data.scriptableRenderer == null || !Seen(camera)) return;
            data.scriptableRenderer.EnqueuePass(pass);
        }

        bool Seen(Camera camera)
        {
            GeometryUtility.CalculateFrustumPlanes(camera, planes);
            foreach (var r in floors) if (r != null && r.enabled && GeometryUtility.TestPlanesAABB(planes, r.bounds)) return true;
            return false;
        }

        sealed class Pass : ScriptableRenderPass
        {
            static readonly ShaderTagId Tag = new ShaderTagId("Look3Follow");
            static readonly int PictureId = Shader.PropertyToID("_Look3MirrorPicture"), WhereId = Shader.PropertyToID("_Look3MirrorWhere"), FromId = Shader.PropertyToID("_Look3MirrorFrom"), SizeId = Shader.PropertyToID("_Look3MirrorSize");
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

            sealed class Follow { public RendererListHandle floors; public Vector4 size; }
            sealed class Soften { public Material material; public TextureHandle from; public int pass; }

            public override void RecordRenderGraph(RenderGraph graph, ContextContainer frame)
            {
                var resources = frame.Get<UniversalResourceData>();
                var camera = frame.Get<UniversalCameraData>();
                if (resources.isActiveTargetBackBuffer || !resources.cameraDepthTexture.IsValid() || !resources.cameraOpaqueTexture.IsValid()) return;
                int share = Mathf.Clamp(Share, 1, 4), w = Mathf.Max(1, camera.cameraTargetDescriptor.width / share), h = Mathf.Max(1, camera.cameraTargetDescriptor.height / share);
                TextureHandle Make(string name, GraphicsFormat format) => graph.CreateTexture(new TextureDesc(w, h) { name = name, format = format, clearBuffer = true, clearColor = Color.clear, filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, msaaSamples = MSAASamples.None });
                var a = Make("_Look3MirrorA", GraphicsFormat.R16G16B16A16_SFloat);
                var b = Make("_Look3MirrorB", GraphicsFormat.R16G16B16A16_SFloat);
                var where = Make("_Look3MirrorWhere", GraphicsFormat.R16G16_SFloat);

                var drawing = new DrawingSettings(Tag, new SortingSettings(camera.camera) { criteria = SortingCriteria.CommonOpaque });
                var filter = new FilteringSettings(RenderQueueRange.all);
                using (var builder = graph.AddRasterRenderPass<Follow>("Look3 mirror: follow", out var data))
                {
                    data.floors = graph.CreateRendererList(new RendererListParams(frame.Get<UniversalRenderingData>().cullResults, drawing, filter));
                    data.size = new Vector4(w, h, 1f / w, 1f / h);
                    builder.UseRendererList(data.floors);
                    builder.UseTexture(resources.cameraDepthTexture);
                    builder.UseTexture(resources.cameraOpaqueTexture);
                    builder.SetRenderAttachment(a, 0, AccessFlags.Write);
                    builder.SetRenderAttachment(where, 1, AccessFlags.Write);
                    builder.AllowGlobalStateModification(true);
                    builder.SetGlobalTextureAfterPass(where, WhereId);
                    builder.SetRenderFunc((Follow d, RasterGraphContext c) =>
                    {
                        c.cmd.SetGlobalVector(SizeId, d.size);
                        c.cmd.SetGlobalFloat(OnId, 1f);
                        c.cmd.DrawRendererList(d.floors);
                    });
                }
                Blur(graph, a, b, where, up, false);
                Blur(graph, b, a, where, across, false);
                Blur(graph, a, b, where, smooth, true);
            }

            void Blur(RenderGraph graph, TextureHandle from, TextureHandle to, TextureHandle where, int pass, bool last)
            {
                using (var builder = graph.AddRasterRenderPass<Soften>("Look3 mirror: soften", out var data))
                {
                    data.material = material; data.from = from; data.pass = pass;
                    builder.UseTexture(from);
                    builder.UseTexture(where);
                    builder.SetRenderAttachment(to, 0, AccessFlags.WriteAll);
                    builder.AllowGlobalStateModification(true);
                    if (last) builder.SetGlobalTextureAfterPass(to, PictureId);
                    builder.SetRenderFunc((Soften d, RasterGraphContext c) =>
                    {
                        c.cmd.SetGlobalTexture(FromId, d.from);
                        c.cmd.DrawProcedural(Matrix4x4.identity, d.material, d.pass, MeshTopology.Triangles, 3, 1);
                    });
                }
            }
        }
    }
}
#endif
