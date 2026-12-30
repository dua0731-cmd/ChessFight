using UnityEngine;

namespace ChessFight.PawnRush
{
    // R1232 (12-30, the user: "1번", what can rest without a picture changing; Docs/Network/BUILD_TEST_2026-12-29.md 2): whether a
    // picture that is worked out on the CPU every frame (a swaying cloth, a sheet of chocolate, pressed straw) may be on the
    // screen this frame. A round has every section in at once, and the stables' flags alone cost every section after them.
    //  - Asked before the frame is drawn: Renderer.isVisible tells of the last frame (any camera, its shadow too), so what is
    //    just coming into view is told by the viewer's view, Wider degrees wider all round than the screen. The picture is
    //    then already right in the first frame that shows it.
    //  - Only for pictures that are a function of the clock, or that keep what they have missed: nothing is caught up here.
    public static class SeenNow
    {
        const float Wider = 12f;

        /// <summary>Everything counts as seen: a batch run's checks draw by hand. A check sets it false to see what a player's PC does.</summary>
        public static bool? EverythingSet;
        static bool Everything => EverythingSet ?? Application.isBatchMode;

        static readonly Plane[] planes = new Plane[6];
        static int looked = -1;
        static Camera eye;

        // Once a frame, by the first who asks: the camera may still move after that (Wider covers it).
        static Camera Look()
        {
            if (looked == Time.frameCount) return eye;
            looked = Time.frameCount;
            eye = BanquetShowKit.Viewer();
            if (eye == null) return null;
            if (eye.orthographic) GeometryUtility.CalculateFrustumPlanes(eye, planes);
            else
            {
                float up = Mathf.Min(170f, eye.fieldOfView + 2f * Wider);
                float side = Mathf.Min(170f, Camera.VerticalToHorizontalFieldOfView(eye.fieldOfView, eye.aspect) + 2f * Wider);
                float aspect = Mathf.Tan(side * .5f * Mathf.Deg2Rad) / Mathf.Tan(up * .5f * Mathf.Deg2Rad);
                GeometryUtility.CalculateFrustumPlanes(Matrix4x4.Perspective(up, aspect, eye.nearClipPlane, eye.farClipPlane) * eye.worldToCameraMatrix, planes);
            }
            return eye;
        }

        /// <summary>Whether this frame may show <paramref name="r"/>; its bounds may be <paramref name="margin"/> m out of date.</summary>
        public static bool Is(Renderer r, float margin = 1f)
        {
            if (r == null || Everything || r.isVisible) return true;
            if (Look() == null) return true;
            var b = r.bounds;
            b.Expand(2f * margin);
            return GeometryUtility.TestPlanesAABB(planes, b);
        }

        /// <summary>Whether the viewer is within <paramref name="far"/> m of <paramref name="box"/> (in <paramref name="frame"/>'s coordinates).</summary>
        public static bool Near(Transform frame, Bounds box, float far)
        {
            if (Everything || Look() == null) return true;
            return box.SqrDistance(frame.InverseTransformPoint(eye.transform.position)) < far * far;
        }
    }
}
