using System;
using UnityEngine;
using UnityEngine.Rendering;
using B = ChessFight.PawnRush.RoyalJewelWorkshopBuilder;

namespace ChessFight.PawnRush
{
    // What the workshop's metal, marble and glass mirror (R1123, 2026-12-25; the user: "맵의 디테일 적인 부분 신경 써줘"). The game's
    // own probes (GameProbes) are laid where the camera is first, which is outside the door: the blue sky there turned all the
    // hall's gold green. Three probes of the hall's own, as the portrait gallery has: the yard, the lofts, the way out. Each
    // is drawn once, a face a frame, when the camera comes to the door, and the yard's once more inside (the light eases in
    // on the way). They count only while the game has realtime probes on (GameProbes turns them on with the better looks).
    public sealed partial class RoyalJewelWorkshopDressing
    {
        static readonly Action<RoyalJewelWorkshopDressing> HallProbes = d =>
        {
            if (JewelHallProbes.Enabled) d.gameObject.AddComponent<JewelHallProbes>().Set(d);
        };
    }

    public sealed class JewelHallProbes : MonoBehaviour
    {
        public static bool Enabled = true;
        public const int Resolution = 128;
        const float From = -30f, Gap = .5f;
        // Each one's stand and how far along the hall it reaches (the frame's, m).
        static readonly (Vector3 at, float z0, float z1)[] Places =
        {
            (new Vector3(1f, 8f, 22f), 0f, 48f), (new Vector3(-4f, 9f, 70f), 46f, 92f), (new Vector3(-6f, 9f, 114f), 90f, B.HallZ1),
        };

        RoyalJewelWorkshopDressing dressing;
        Transform frame;
        readonly ReflectionProbe[] probes = new ReflectionProbe[Places.Length];
        int drawn;
        float next;

        public int Drawn => drawn;

        public void Set(RoyalJewelWorkshopDressing d)
        {
            dressing = d;
            frame = d.transform.Find(B.FrameName) ?? d.transform;
            for (int i = 0; i < Places.Length; i++)
            {
                var (at, z0, z1) = Places[i];
                var go = new GameObject("JW hall probe " + (i + 1));
                go.transform.SetParent(frame, false);
                go.transform.localPosition = at;
                var p = probes[i] = go.AddComponent<ReflectionProbe>();
                p.mode = ReflectionProbeMode.Realtime;
                p.refreshMode = ReflectionProbeRefreshMode.ViaScripting;
                p.timeSlicingMode = ReflectionProbeTimeSlicingMode.IndividualFaces;
                p.resolution = Resolution;
                p.hdr = true;
                p.boxProjection = true;
                p.blendDistance = 2f;
                p.importance = 3;                          // over the game's own (2)
                p.nearClipPlane = .3f;
                p.farClipPlane = 220f;
                p.clearFlags = ReflectionProbeClearFlags.Skybox;
                // (a probe's box does not turn with it: the hall stands square to the world, either way round)
                Vector3 middle = new Vector3((B.HallX0 + B.HallX1) * .5f, (B.VatFloor + B.Ceiling) * .5f - 2.5f, (z0 + z1) * .5f);
                Vector3 size = frame.TransformVector(new Vector3(B.HallX1 - B.HallX0 + 2f, B.Ceiling - B.VatFloor + 7f, z1 - z0 + 4f));
                p.center = frame.TransformPoint(middle) - go.transform.position;
                p.size = new Vector3(Mathf.Abs(size.x), Mathf.Abs(size.y), Mathf.Abs(size.z));
                p.enabled = false;
            }
        }

        void LateUpdate()
        {
            if (Time.realtimeSinceStartup < next || !dressing.ZFixDone || !QualitySettings.realtimeReflectionProbes) return;
            var eye = Camera.main;
            if (eye == null) return;
            Vector3 at = frame.InverseTransformPoint(eye.transform.position);
            if (at.z < From || at.z > B.HallZ1 + 10f || Mathf.Abs(at.x) > B.HallX1 + 10f) return;
            if (drawn == probes.Length && at.z < 3f) return;
            next = Time.realtimeSinceStartup + Gap;
            var p = probes[drawn % probes.Length];
            p.enabled = true;
            p.RenderProbe();
            if (++drawn > probes.Length) enabled = false;
        }
    }
}
