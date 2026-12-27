// JY's look (2026-12-27): tells the still picture's materials where the rooms are that their reflections show.
// It is one small buffer that stays on the card (Look3RoomBoxes in Look3Light.hlsl). As arrays of the materials themselves the numbers kept the
// shaders out of Unity's batcher and went along with every draw, and on Direct3D 12 this Unity (6000.3.11f1) lets go of that kind of memory
// before the card has read it: the card stopped as soon as the whole hall was drawn.
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace ChessFight.PawnRush
{
    [ExecuteAlways, DisallowMultipleComponent]
    public sealed class Look3Rooms : MonoBehaviour
    {
        const int Most = 8;                                                    // LOOK3_ROOMS in Look3Light.hlsl
        public Vector3[] At = new Vector3[0], Low = new Vector3[0], High = new Vector3[0];
        public float[] Floor = new float[0];                                   // where things stand in each room (the box may go lower)

        static readonly int BoxesId = Shader.PropertyToID("Look3RoomBoxes"), HallId = Shader.PropertyToID("_Look3ToHall");
        static readonly List<Look3Rooms> shown = new List<Look3Rooms>();       // the hall shown last is the one that counts
        GraphicsBuffer boxes;

        void OnEnable() { shown.Add(this); Tell(); }

        void OnDisable()
        {
            shown.Remove(this);
            if (shown.Count > 0) shown[shown.Count - 1].Bind();
            boxes?.Release();
            boxes = null;
        }

        // Where the hall lies in the world, for what moves in it and takes its light from the picture (Look3Moving.shader).
        void LateUpdate() { if (shown.Count > 0 && shown[shown.Count - 1] == this) Shader.SetGlobalMatrix(HallId, transform.worldToLocalMatrix); }

        public void Tell()
        {
            Shader.SetGlobalMatrix(HallId, transform.worldToLocalMatrix);
            int n = Mathf.Min(Most, At.Length, Mathf.Min(Low.Length, High.Length));
            if (n == 0 || SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) return;
            var row = new Vector4[Most * 3 + 1];
            for (int k = 0; k < Most; k++)
            {
                int room = Mathf.Min(k, n - 1);
                row[k] = At[room];
                Vector4 low = Low[room];
                low.w = Floor.Length > 0 ? Floor[Mathf.Min(room, Floor.Length - 1)] : low.y;
                row[Most + k] = low;
                row[2 * Most + k] = High[room];
            }
            row[3 * Most] = new Vector4(n, 0, 0, 0);
            if (boxes == null) boxes = new GraphicsBuffer(GraphicsBuffer.Target.Constant, row.Length, 16) { name = "Look3 rooms" };
            boxes.SetData(row);
            Bind();
        }

        void Bind() { if (boxes != null) Shader.SetGlobalConstantBuffer(BoxesId, boxes, 0, boxes.count * boxes.stride); }
    }
}
