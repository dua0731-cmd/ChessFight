using System.Collections.Generic;
using ChessFight.Game;
using UnityEngine;

namespace ChessFight.PawnRush
{
    // G9 ⑦ (pg-floor 2026-12-13): the light left over and the dust in the skylight's light. A picture only: no collider,
    // nothing the devices or the online bytes know.
    //   - the six frame doors (east and west of the workshop, z 15 - 35, 1.8 m deep, 2.3 m tall): a warm light just inside
    //     each, so the stone linings read and the frames come out of a lit store, not a black hole;
    //   - the north end wall: a soft fill on the hall's face under the balcony (the exit itself opens on the sky: a light
    //     behind it lit nothing, taken out after the copy's picture pg_g9_exit);
    //   - dust: a few motes a second under the skylight strip (x +-4, 3 - 15 m), in the camera's stretch of the hall,
    //     through the gallery's common dust (PortraitGalleryDust.Mote, pg-shell 12-13: one shared system, its Scale and
    //     look); no system of its own, no shadows, no lights (the 25 fps rule). The user 12-13: "먼지는 지금 과하게 나와
    //     약간만" - a few, slow, faint.
    // Every light has no shadow and no fixture, and all of it is out while the camera is outside the gallery.
    public sealed partial class PortraitGalleryLighting
    {
        [Header("Frame doors, north end, dust (G9 ⑦)")]
        public Color doorColor = new Color(1f, .78f, .55f);
        public float doorRange = 3.2f, doorIntensity = 1.1f;
        public Color exitColor = new Color(1f, .86f, .66f);
        public float northFillRange = 10f, northFillIntensity = .7f;
        public bool dust = true;
        public float dustPerSecond = 6f;   // asked of PortraitGalleryDust (its Scale keeps ~a third): ~15 in the air at once
        public float dustSize = .06f, dustLife = 7f;   // the common dust grows 2.1x over its life: ~.13 m at the end
        const float DustZ0 = 14f, DustZ1 = 154f, DustAlong = 24f;

        // Section frame. The frame doors: x just inside the wall, the lanes' middles (PortraitGalleryTimes.LaneZ0/Z1).
        static readonly Vector3[] DoorLights =
        {
            new Vector3(-11f, 1.7f, 17.4f), new Vector3(-11f, 1.7f, 25.2f), new Vector3(-11f, 1.7f, 33f),
            new Vector3(11f, 1.7f, 17.4f), new Vector3(11f, 1.7f, 25.2f), new Vector3(11f, 1.7f, 33f),
        };
        static readonly Vector3 NorthFill = new Vector3(0f, 7f, 156.5f);

        readonly List<(Light light, float intensity)> northLights = new List<(Light, float)>();
        float dustDue;

        string North()
        {
            foreach (var at in DoorLights) NorthLight("Frame door light", at, doorColor, doorRange, doorIntensity);
            NorthLight("North wall fill", NorthFill, exitColor, northFillRange, northFillIntensity);
            string note = " · 액자 문 빛 " + DoorLights.Length + "개 · 북쪽 끝 빛 1개";
            if (dust) note += " · 천창 먼지 초당 " + dustPerSecond + "알(공통 먼지)";
            return note;
        }

        void NorthLight(string name, Vector3 at, Color color, float range, float intensity)
        {
            var go = new GameObject(name + " " + (northLights.Count + 1));
            go.transform.SetParent(rig, false);
            go.transform.position = frame.TransformPoint(at);
            var l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.shadows = LightShadows.None;
            l.color = color;
            l.range = range;
            l.intensity = 0f;
            l.bounceIntensity = 0f;
            l.renderMode = LightRenderMode.ForcePixel;
            l.enabled = false;
            northLights.Add((l, intensity));
        }

        void NorthAndDust(float weight)
        {
            bool on = weight > .001f;
            foreach (var (l, intensity) in northLights)
            {
                if (l == null) continue;
                if (l.enabled != on) l.enabled = on;
                if (on) l.intensity = intensity * weight;
            }
            if (!dust || !on) { dustDue = 0f; return; }
            // a few motes in the camera's stretch of the hall (the section's z, clamped to the skylight's run), each
            // drifting slowly down and aside; a picture only (Random is fine: nothing reads it)
            var cam = Camera.main != null ? Camera.main : (Camera.allCamerasCount > 0 ? Camera.allCameras[0] : null);
            if (cam == null) return;
            float zc = Mathf.Clamp(frame.InverseTransformPoint(cam.transform.position).z + DustAlong * .25f,
                                   DustZ0 + DustAlong * .5f, DustZ1 - DustAlong * .5f);
            dustDue += dustPerSecond * weight * Time.deltaTime;
            for (; dustDue >= 1f; dustDue -= 1f)
            {
                var at = new Vector3(Random.Range(-4f, 4f), Random.Range(3f, 15f), zc + Random.Range(-.5f, .5f) * DustAlong);
                var vel = new Vector3(Random.Range(-.03f, .03f), Random.Range(-.04f, .005f), Random.Range(-.025f, .025f));
                PortraitGalleryDust.Mote(frame.TransformPoint(at), frame.TransformDirection(vel), dustSize, dustLife);
            }
        }

        void DestroyDust() { }   // nothing of its own left to free (the common dust owns its system)
    }
}
