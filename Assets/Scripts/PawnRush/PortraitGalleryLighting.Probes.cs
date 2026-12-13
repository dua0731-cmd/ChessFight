using System.Collections.Generic;
using ChessFight.Game;
using UnityEngine;
using UnityEngine.Rendering;

namespace ChessFight.PawnRush
{
    // G9 ⑥ and ⑧ (pg-floor 2026-12-13).
    //   ⑥ the servants' stair: a few warm lights without shadows along it, "in the walls" - no fixture (the user: "빛만
    //     넣기"), from the door's foot to the bridge, each its own height over the treads.
    //   ⑧ three box-projected reflection probes over the hall (south with the foyer, middle, north), so the gold frames, the
    //     floor and the glass reflect the gallery and not the sky. Realtime probes are off in every quality level; they
    //     are switched on only while the camera is in the gallery and a probe has been drawn, and put back when it leaves
    //     (the user: "넣기", the royal vault's way, R1003). Each probe is drawn once, whole, in one frame: on the match's
    //     loading tour (ZoneLight.Instant) all at once; in play one every 0.4 s once the camera is in.
    public sealed partial class PortraitGalleryLighting
    {
        [Header("Servants' stair (G9 ⑥)")]
        public Color passageColor = new Color(1f, .8f, .6f);
        public float passageRange = 5f, passageIntensity = 1.2f;

        [Header("Reflection probes (G9 ⑧)")]
        public bool probes = true;
        public int probeResolution = 128;

        // Section frame: x the stair's middle, (z, height over the floor there).
        static readonly Vector3[] PassageLights =
        {
            new Vector3(12.5f, 2.6f, 46f), new Vector3(12.5f, 3.6f, 52f), new Vector3(12.5f, 5.6f, 58f),
            new Vector3(12.5f, 7.6f, 64f), new Vector3(12.5f, 8.6f, 70f), new Vector3(12.5f, 11.5f, 75f),
        };

        readonly List<Light> passage = new List<Light>();
        readonly List<ReflectionProbe> probeList = new List<ReflectionProbe>();
        int nextProbe;
        float probesAt;
        bool realtimeSet, realtimeWas;

        string Passage()
        {
            foreach (var at in PassageLights)
            {
                var go = new GameObject("Servants' stair light " + (passage.Count + 1));
                go.transform.SetParent(rig, false);
                go.transform.position = frame.TransformPoint(at);
                var l = go.AddComponent<Light>();
                l.type = LightType.Point;
                l.shadows = LightShadows.None;
                l.color = passageColor;
                l.range = passageRange;
                l.intensity = 0f;
                l.bounceIntensity = 0f;
                l.renderMode = LightRenderMode.ForcePixel;
                l.enabled = false;
                passage.Add(l);
            }
            return " · 하인 계단 빛 " + passage.Count + "개";
        }

        string Probes()
        {
            if (!probes) return "";
            Probe("Gallery south and foyer probe", new Vector3(0f, 8f, 27f), new Vector3(20f, 24f, 54f));
            Probe("Gallery middle probe", new Vector3(0f, 8f, 85f), new Vector3(20f, 24f, 62f));
            Probe("Gallery north probe", new Vector3(0f, 8f, 138f), new Vector3(20f, 24f, 44f));
            return " · 반사 프로브 " + probeList.Count + "개";
        }

        void Probe(string name, Vector3 centre, Vector3 size)
        {
            var go = new GameObject(name);
            go.transform.SetParent(rig, false);
            go.transform.SetPositionAndRotation(frame.TransformPoint(centre), Quaternion.identity);
            var probe = go.AddComponent<ReflectionProbe>();
            probe.mode = ReflectionProbeMode.Realtime;
            probe.refreshMode = ReflectionProbeRefreshMode.ViaScripting;
            probe.timeSlicingMode = ReflectionProbeTimeSlicingMode.NoTimeSlicing;
            probe.boxProjection = true;
            probe.hdr = true;
            probe.resolution = probeResolution;
            probe.importance = 2;
            probe.blendDistance = 2f;
            probe.farClipPlane = 200f;
            probe.size = size;
            probe.center = Vector3.zero;
            probeList.Add(probe);
        }

        void StairAndProbes(float weight)
        {
            bool on = weight > .001f;
            foreach (var l in passage)
            {
                if (l == null) continue;
                if (l.enabled != on) l.enabled = on;
                if (on) l.intensity = passageIntensity * weight;
            }
            if (probeList.Count == 0) return;
            if (weight >= .999f && ZoneLight.Instant)
                while (nextProbe < probeList.Count) DrawProbe(probeList[nextProbe++]);
            if (weight >= .999f && Time.time >= probesAt && nextProbe < probeList.Count)
            {
                DrawProbe(probeList[nextProbe++]);
                probesAt = Time.time + .4f;
            }
            RealtimeProbes(on && nextProbe > 0);
        }

        static void DrawProbe(ReflectionProbe probe)
        {
            if (probe == null) return;
            probe.timeSlicingMode = ReflectionProbeTimeSlicingMode.NoTimeSlicing;
            probe.RenderProbe();
        }

        void RealtimeProbes(bool on)
        {
            if (on && !realtimeSet)
            {
                realtimeWas = QualitySettings.realtimeReflectionProbes;
                QualitySettings.realtimeReflectionProbes = true;
                realtimeSet = true;
            }
            else if (!on && realtimeSet)
            {
                QualitySettings.realtimeReflectionProbes = realtimeWas;
                realtimeSet = false;
            }
        }
    }
}
