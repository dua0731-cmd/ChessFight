using System.Collections;
using System.Collections.Generic;
using ChessFight.Game;
using UnityEngine;
using UnityEngine.Rendering;

namespace ChessFight.PawnRush
{
    // G9 (pg-floor, 2026-12-13; the user chose the plan: "그렇게 해"): the royal portrait gallery's light and screen finish,
    // the vault's and the observatory's way (RoyalVaultLighting): made in code in Play, added by PortraitGalleryDressing
    // once the models hang (.Lighting.cs). The section is in GfxSections.OwnLight, so course 2's plain interior and its
    // automatic lamps no longer dress it; this is all its light. Never in the models: the light, the flames, glowing glass.
    //   sun        the scene's own sun (JY-gfx KeepSun: one time of day), through the G8 vault's clear glass - the vault's
    //              ribs draw their lattice on the floor
    //   ambient    less of the scene's sky inside, warmed by what it bounced off (cream stone, the floor, the red cloth)
    //   haze       a faint warm linear haze: the 150 m hall's north end steps back a little
    //   grade      ZoneGrade: a little contrast and warmth, the gilt frames' highlights bloom softly, a light vignette
    // Still to come (the plan's 3 - 8): the keepers' lanterns, the portrait eyes' glow and beams, the lamps in the servants'
    // ways, the reflection probes. Lighting only: the eye holes' judging (PortraitGalleryTimes) is the movers'.
    // The scene-wide parts are the gallery's only while the camera is in it (ZoneLight, 24 m blend, R734).
    //   shadows    (12-13, the user: "조명 하니까 프레임이 확 줄었어 이 pc로 프레임 25이상은 나와야 해") the hung models
    //              (3.7 M triangles, every one casting) stop casting the sun's shadow; the grey pieces they cover cast it in
    //              their stead, drawn into the shadow map only, a little smaller (no shadow on the model's own faces). The
    //              skylight vault and its beams (the lattice on the floor) and the people (a box's shadow would show) keep
    //              their own. PortraitGalleryPerf measured the shadows at 6 - 13 ms a frame on this PC's Iris Xe.
    public sealed partial class PortraitGalleryLighting : MonoBehaviour
    {
        public static bool Enabled = true;

        [Header("Sun (the scene's own)")]
        [Range(0f, 1f)] public float sunScale = 1f;
        public bool softShadows = true;

        [Header("Ambient and haze")]
        [Tooltip("How much of the scene's sky light gets in (JY-gfx Indoor; course 2's plain interior: .85)")]
        [Range(0f, 2f)] public float indoor = 1.25f;   // 12-13 first pictures: .8 left the shaded cloth near black
        [Tooltip("How much of it bounced off the room first (0 the sky's own colour, 1 all the room's)")]
        [Range(0f, 1f)] public float bounce = .5f;
        public Color bounceTint = new Color(1f, .9f, .8f);           // cream stone, a little of the red cloth
        public bool haze = true;
        public Color hazeColor = new Color(.84f, .78f, .7f);          // #D6C7B3
        public float hazeStart = 45f, hazeEnd = 480f;

        [Header("Shadows")]
        [Tooltip("The models' shadows from their grey pieces (cheap); off: every model casts its own")]
        public bool greyShadows = true;
        [Range(.8f, 1f)] public float greyShrink = .94f;

        [Header("Grade (over the game's own)")]
        public float exposure = 0f;
        [Range(-100f, 100f)] public float contrast = 12f, saturation = 12f, temperature = 6f;
        public float bloomThreshold = 1f, bloomIntensity = .55f;
        [Range(0f, 1f)] public float bloomScatter = .65f, vignette = .16f;

        const float BlendMetres = 24f;
        // The gallery in the section frame: the foyer (z -1.5) to the exit (z 160), wall to wall, floor to the vault's top.
        static readonly Bounds Area = new Bounds(new Vector3(0f, 13f, 79f), new Vector3(32f, 30f, 166f));

        Transform frame, rig;
        ZoneGrade grade;
        ZoneLight zone;
        bool built, applied;

        public static void AddTo(GameObject content)
        {
            if (Enabled && content.GetComponent<PortraitGalleryLighting>() == null) content.AddComponent<PortraitGalleryLighting>();
        }

        IEnumerator Start()
        {
            // Two frames: the dressing's other after-dress steps (and the LODs of .Lod.cs, made then or a frame later)
            // are all there, so the shadow swap below covers every model and its lower levels too.
            yield return null;
            yield return null;
            var section = GetComponentInParent<PawnRushSection>();
            frame = section != null ? section.transform : transform;
            rig = new GameObject("Gallery light").transform;
            rig.SetParent(transform, false);
            string shadowNote = greyShadows ? GreyShadows() : "";
            string lanternNote = Lanterns() + Eyes() + Beams() + Passage() + Probes() + North();
            grade = ZoneGrade.Add(rig.gameObject, "Portrait gallery grade", new ZoneGrade.Look
            {
                exposure = exposure, contrast = contrast, saturation = saturation, temperature = temperature, tint = 0f, filter = Color.white,
                shadows = new Vector4(1f, 1f, 1f, 0f), highlights = new Vector4(1f, 1f, 1f, 0f),
                bloomThreshold = bloomThreshold, bloomIntensity = bloomIntensity, bloomScatter = bloomScatter, bloomTint = Color.white,
                vignette = vignette, vignetteSmoothness = .45f,
            });
            grade.Weight = 0f;
            zone = ZoneLight.Add("Royal portrait gallery");
            Look();
            built = true;
            Debug.Log("[초상화 회랑 조명] 천창 햇빛 · 따뜻한 주변광 · 엷은 안개 · 색 보정 · 블룸" + lanternNote + shadowNote + " — 카메라가 회랑 안일 때만");
        }

        // The models whose own shadow stays: the vault's lattice and the beams, and the people.
        static readonly string[] OwnShadow =
        {
            "pg_g8_vault", "pg_g8_beams", "pg_keepers", "pg_servant", "pg_g3_restorer", "pg_g5_crew", "pg_g6_crank_servant",
            // (not the rigged people "pg_rig_": 37 skinned bodies cast 26만 triangles - the G9 rule, models cast none; a
            // grey stand-in would not move with them, so they cast nothing - main 12-13, perf.txt 12:26)
        };

        // What GreyShadows changed, so PortraitGalleryPerf can time the old way against it (Shadows(false)).
        public readonly List<Renderer> ModelShadowsOff = new List<Renderer>();
        public readonly List<Renderer> ShadowStandIns = new List<Renderer>();

        public void Shadows(bool grey)
        {
            foreach (var r in ModelShadowsOff) if (r != null) r.shadowCastingMode = grey ? ShadowCastingMode.Off : ShadowCastingMode.On;
            foreach (var r in ShadowStandIns) if (r != null) r.enabled = grey;
        }

        string GreyShadows()
        {
            int off = 0, kept = 0, proxies = 0;
            long offTris = 0;
            foreach (var r in GetComponentsInChildren<Renderer>(true))
            {
                if (r.shadowCastingMode == ShadowCastingMode.Off) continue;
                var model = ModelOf(r.transform);
                if (model == null) continue;
                if (System.Array.Exists(OwnShadow, n => model.name.StartsWith(n, System.StringComparison.Ordinal))) { kept++; continue; }
                r.shadowCastingMode = ShadowCastingMode.Off;
                ModelShadowsOff.Add(r);
                off++;
                offTris += Triangles(r);
            }
            var dressing = GetComponent<PortraitGalleryDressing>();
            if (dressing != null)
                foreach (var r in dressing.Covered)
                {
                    if (r == null || !Proxy(r)) continue;
                    var mf = r.GetComponent<MeshFilter>();
                    if (mf == null || mf.sharedMesh == null) continue;
                    var go = new GameObject(r.name + " (shadow)");
                    go.transform.SetParent(r.transform, false);
                    go.transform.localScale = Vector3.one * greyShrink;
                    go.AddComponent<MeshFilter>().sharedMesh = mf.sharedMesh;
                    var shadow = go.AddComponent<MeshRenderer>();
                    shadow.sharedMaterials = r.sharedMaterials;
                    shadow.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
                    shadow.receiveShadows = false;
                    ShadowStandIns.Add(shadow);
                    proxies++;
                }
            return " · 그림자: 모델 " + off + "개(" + (offTris / 10000) + "만 삼각형) 대신 회색 상자 " + proxies + "개, 제 그림자 지키는 것 " + kept + "개";
        }

        static Transform ModelOf(Transform t)
        {
            for (var p = t; p != null; p = p.parent)
                if (p.name.EndsWith(" (model)", System.StringComparison.Ordinal)) return p;
            return null;
        }

        // A grey piece that may stand in: not a floor or a flat thing on it, not a picture (thinner than 6 cm), not the
        // skylight or a roof over the hall (the vault's own lattice lets the sun in), not a light.
        bool Proxy(Renderer r)
        {
            string n = r.name.ToLowerInvariant();
            if (n.Contains("floor") || n.Contains("carpet") || n.Contains("skylight") || n.Contains("glass")
                || n.Contains("light") || n.Contains("lamp") || n.Contains("glow") || n.Contains("eye") || n.Contains("arrow")) return false;
            var b = r.bounds;
            var size = b.size;
            if (Mathf.Min(size.x, Mathf.Min(size.y, size.z)) < .06f) return false;
            var lo = frame.InverseTransformPoint(b.min);
            var hi = frame.InverseTransformPoint(b.max);
            float yLo = Mathf.Min(lo.y, hi.y), yHi = Mathf.Max(lo.y, hi.y), xLo = Mathf.Min(lo.x, hi.x), xHi = Mathf.Max(lo.x, hi.x);
            if (yHi < .15f) return false;
            if (yLo >= 22.9f && xHi > -10f && xLo < 10f) return false;
            return true;
        }

        static long Triangles(Renderer r)
        {
            var mesh = r.TryGetComponent<MeshFilter>(out var f) ? f.sharedMesh : r is SkinnedMeshRenderer s ? s.sharedMesh : null;
            if (mesh == null) return 0;
            long n = 0;
            for (int i = 0; i < mesh.subMeshCount; i++) n += mesh.GetIndexCount(i) / 3;
            return n;
        }

        void Look()
        {
            zone.KeepSun = true;      // JY-gfx: the scene's own sun, its way, colour and strength
            zone.TurnSun = false;
            zone.SunScale = sunScale;
            zone.SoftShadows = softShadows;
            zone.AmbientScale = indoor;
            zone.Roof = 1f;   // R1221
            zone.AmbientNeutral = bounce;
            zone.AmbientTint = bounceTint;
            zone.Fog = haze;
            zone.FogColor = hazeColor;
            zone.FogStart = hazeStart;
            zone.FogEnd = hazeEnd;
        }

        void LateUpdate()
        {
            if (!built || zone == null) return;
            Look();
            float w = zone.Ease(ZoneLight.Inside(frame, Area, BlendMetres));
            if (w <= .0005f) { if (applied) { applied = false; grade.Weight = 0f; } }
            else { applied = true; grade.Weight = w; }
            Flicker(w);
            EyeGlow(w);
            BeamShafts(w);
            StairAndProbes(w);
            NorthAndDust(w);
        }

        void OnDisable()
        {
            if (grade != null) grade.Weight = 0f;
            if (zone != null) zone.Weight = 0f;
            Flicker(0f);
            EyeGlow(0f);
            BeamShafts(0f);
            StairAndProbes(0f);
            NorthAndDust(0f);
            applied = false;
        }

        void OnDestroy()
        {
            DestroyBeams();
            DestroyDust();
            zone?.Remove();
        }
    }
}
