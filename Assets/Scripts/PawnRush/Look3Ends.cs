#if CF_URP
using System.Collections.Generic;
using ChessFight.Game;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace ChessFight.PawnRush
{
    /// <summary>
    /// Where a hall with its own baked light (JY's look, 2026-12-27) meets the game's rooms. Two things would show at its doorways:
    /// the hall seen from the next room lay under that room's grade, and the next room seen from the hall was washed out by the hall's
    /// light. The first is taken back in the hall's own shaders (_Look3Grade), the second by a box on each doorway (Look3Neighbour.shader).
    /// Only pictures: nothing here is asked by the game.
    /// </summary>
    public sealed class Look3Ends : MonoBehaviour
    {
        /// <summary>The hall's place (its light's share is asked for by this) and the two doorways along it.</summary>
        public Transform Hall;
        public Vector2 Doors;
        /// <summary>The first doorway's half width and height, and how far the hall's own wall round it reaches beyond it.</summary>
        public Vector3 Porch = new Vector3(10f, 9.75f, 3.2f);
        /// <summary>How many times brighter than its own the hall's light makes the room before it and the one behind it, less one.</summary>
        public Vector2 Over = new Vector2(1.4f, 1.6f);
        /// <summary>The grade of the rooms round it: exposure, contrast, saturation.</summary>
        public Vector3 Own = new Vector3(.30f, 27f, 25f);

        static readonly int GradeId = Shader.PropertyToID("_Look3Grade"), HallId = Shader.PropertyToID("_Look3Hall"), EndsId = Shader.PropertyToID("_Look3Ends"), DoorsId = Shader.PropertyToID("_Look3Doors"),
                            OwnId = Shader.PropertyToID("_Look3Own"), FacesId = Shader.PropertyToID("_Faces"), TestId = Shader.PropertyToID("_Test");
        const float Change = 1.5f, Half = 45f, Low = -30f, High = 60f, Deep = 90f;
        readonly MeshRenderer[] boxes = new MeshRenderer[2];
        readonly Material[] materials = new Material[2];
        // the grade that lay over each camera's last frame, for its next one: it goes over from place to place slowly
        readonly Dictionary<Camera, Vector4> graded = new Dictionary<Camera, Vector4>();
        Mesh[] meshes;

        public void Set(Transform hall, Vector2 doors, Material material)
        {
            Hall = hall; Doors = doors;
            meshes = new[] { Box(doors.x - Deep, doors.x), Box(doors.y, doors.y + Deep) };
            for (int k = 0; k < 2; k++)
            {
                var go = new GameObject(k == 0 ? "Room before" : "Room behind");
                go.transform.SetParent(transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = meshes[k];
                var r = boxes[k] = go.AddComponent<MeshRenderer>();
                r.sharedMaterial = materials[k] = new Material(material) { name = material.name + (k == 0 ? " (before)" : " (behind)") };
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
                r.lightProbeUsage = LightProbeUsage.Off;
                r.reflectionProbeUsage = ReflectionProbeUsage.Off;
                r.enabled = false;
            }
        }

        static Mesh Box(float from, float to)
        {
            var v = new Vector3[8];
            for (int k = 0; k < 8; k++) v[k] = new Vector3((k & 1) == 0 ? -Half : Half, (k & 2) == 0 ? Low : High, (k & 4) == 0 ? from : to);
            var mesh = new Mesh { name = "Look3 room beyond a doorway", hideFlags = HideFlags.DontSave };
            mesh.vertices = v;
            mesh.triangles = new[] { 0, 2, 1, 1, 2, 3, 4, 5, 6, 5, 7, 6, 0, 1, 4, 1, 5, 4, 2, 6, 3, 3, 6, 7, 0, 4, 2, 2, 4, 6, 1, 3, 5, 3, 7, 5 };
            mesh.RecalculateBounds();
            mesh.UploadMeshData(true);
            return mesh;
        }

        void OnEnable()
        {
            RenderPipelineManager.beginCameraRendering += Begin;
            RenderPipelineManager.endCameraRendering += End;
        }

        void OnDisable()
        {
            RenderPipelineManager.beginCameraRendering -= Begin;
            RenderPipelineManager.endCameraRendering -= End;
            graded.Clear();
            Shader.SetGlobalVector(GradeId, Vector4.zero);
            Shader.SetGlobalVector(HallId, Vector4.zero);
            Shader.SetGlobalVector(EndsId, Vector4.zero);
        }

        void OnDestroy()
        {
            foreach (var m in materials) if (m != null) Destroy(m);
            if (meshes != null) foreach (var m in meshes) if (m != null) Destroy(m);
        }

        void Begin(ScriptableRenderContext context, Camera camera)
        {
            if (Hall == null || boxes[0] == null) return;
            float share = GameCourses.WeightOf(Hall);
            if (!graded.TryGetValue(camera, out var grade) || grade.w < .5f) grade = new Vector4(1f, 1f, 1f, 0f);
            // the hall's own grade (GrandStairHallLight): what the hall's shaders change the camera's for, where that is another
            var mine = Multipliers(0f, GrandStairHallLight.Contrast, GrandStairHallLight.Saturation);
            mine.w = Mathf.Abs(grade.x - mine.x) > .002f || Mathf.Abs(grade.y - mine.y) > .001f || Mathf.Abs(grade.z - mine.z) > .001f ? 1f : 0f;
            Shader.SetGlobalVector(GradeId, grade);
            Shader.SetGlobalVector(HallId, mine);
            Shader.SetGlobalVector(DoorsId, new Vector4(Doors.x, Doors.y, Porch.x, Porch.y));
            float gain = GrandStairHallLight.Gain;                                     // the hall's light is this many times what the two rooms were measured in
            Shader.SetGlobalVector(EndsId, new Vector4(share, (1f + Over.x) * gain - 1f, (1f + Over.y) * gain - 1f, Change));
            var own = Multipliers(Own.x, Own.y, Own.z);
            own.w = Porch.z;
            Shader.SetGlobalVector(OwnId, own);
            float at = transform.InverseTransformPoint(camera.transform.position).z;
            for (int k = 0; k < 2; k++)
            {
                boxes[k].enabled = share > .002f;
                bool inside = k == 0 ? at > Doors.x + 1f : at < Doors.y - 1f;          // the camera stands before the doorway: its front is enough
                materials[k].SetFloat(FacesId, inside ? 2f : 1f);
                materials[k].SetFloat(TestId, (float)(inside ? CompareFunction.LessEqual : CompareFunction.Always));
            }
        }

        void End(ScriptableRenderContext context, Camera camera)
        {
            if (camera.cameraType != CameraType.Game || !camera.TryGetComponent(out UniversalAdditionalCameraData data) || data.renderType != CameraRenderType.Base) return;
            var adjust = data.renderPostProcessing && VolumeManager.instance.isInitialized ? VolumeManager.instance.stack.GetComponent<ColorAdjustments>() : null;
            graded[camera] = adjust != null && adjust.active ? Multipliers(adjust.postExposure.value, adjust.contrast.value, adjust.saturation.value) : Vector4.zero;
        }

        static Vector4 Multipliers(float exposure, float contrast, float saturation) =>
            new Vector4(Mathf.Pow(2f, exposure), 1f + contrast * .01f, Mathf.Max(.05f, 1f + saturation * .01f), Mathf.Abs(exposure) > .002f || Mathf.Abs(contrast) > .1f || Mathf.Abs(saturation) > .1f ? 1f : 0f);
    }
}
#endif
