using System;
using System.Collections;
using System.Collections.Generic;
using ChessFight.Game;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace ChessFight.Gameplay
{
    // R7 (PLAN.md R7, 11-18): the Royal Library's light - concept D "the giant's desk", a late afternoon: low golden sun
    // through the tall windows on the right, its shafts across the room, warm bounce light, warm haze, a soft bloom and a
    // warm grade. Made in code in Play (no scene YAML): it adds itself to every RoyalLibraryDressing (the course's root,
    // WarRoomComplete) a scene loads, and builds once the zone models are hung.
    //
    //   sun            the scene's directional light, turned to come in low (27 deg) from the right windows (+x) and a
    //                  little from ahead, warm gold; the shell (walls, ceilings, outer box) stops casting shadows so the
    //                  sun reaches the room as if through the windows - tables, pieces, giants and props still cast them
    //   fills          a warm bounce up from the floor and the desks, a soft fill from the left (directional, no shadow)
    //   ambient        trilight: warm cream above, amber at the sides, dark walnut below
    //   haze           linear fog in a warm dusty colour: the far walls step back
    //   window glow    each right-hand window's dark glass gets a warm sky glow in front of it (additive, arched)
    //   light shafts   from each of those windows, a soft additive beam along the sun down to the floor
    //   grade          ZoneGrade (Game): a little warmer, more contrast, warm highlights, soft gold bloom, light vignette
    //                  - over GameLook's soft grade, under its no-bloom switch
    //   probes         a box reflection probe for the chess room and one for the front gallery, drawn once
    // No depth of field (승규 11-18: not on the play view). The desk lamp stays off. Off: `on` (the scene as it was).
    //
    // R706 (seoungtest R689, 승규 11-18 "서재 맵에 들어가면 지금처럼 서재 그래픽이 나오게"): in a Pawn Rush round the course is
    // the late obstacle section (a RoyalLibraryMatch above it), so the scene-wide parts - the sun, the ambient light, the haze,
    // the two fills and the grade - are the library's only while the camera is in the course: weight 1 inside its outer
    // walls, 0 `blendMetres` out, eased over half a second, and at 0 the scene's own are put back exactly as they were
    // noted (the carriage yard's way, PawnRush YardAtmosphere). The windows' glow and shafts, the probes and the shell's
    // shadows are the course's own objects and stay. In the course's own scene the weight is 1 throughout, as before.
    //
    // R734 (the user, 11-21: every join between two rooms to change its light smoothly): the sun, the ambient light and
    // the haze go through the one mixer of every place's light (Game ZoneLight) - the ambient as the sky's own harmonics,
    // so it no longer jumps where the library's light comes in and goes, and two places fading at once share the light
    // instead of each putting the other's back - and the fade reaches 24 m out (was 8) with a two-second ease.
    public sealed class RoyalLibraryLighting : MonoBehaviour
    {
        [Tooltip("The library's own light (off: the scene's light as it was)")]
        public bool on = true;
        [Tooltip("In a round: metres outside the course's outer walls over which its light fades out")]
        [Min(.5f)] public float blendMetres = 24f;

        [Header("Sun")]
        [Tooltip("The sun's height over the horizon (deg): late afternoon, long shafts")]
        [Range(5f, 60f)] public float sunHeight = 34f;
        [Tooltip("Where the light goes (deg about y; -90 = towards -x, from the right-hand windows). Past -90 it also "
                 + "comes towards the runners, from the far right windows, as in concept D")]
        public float sunYaw = -112f;
        // JY's rollback (2026-12-02): the maps' one time of day is morning, and the halls are bright (late-afternoon gold, walnut
        // shade and brown haze until then: sun 1 .78 .5, ambient .62 .5 .38 / .5 .34 .22 / .22 .13 .08, haze .62 .45 .3).
        public Color sunColor = new Color(1f, .95f, .87f);
        [Range(0f, 4f)] public float sunIntensity = 1.8f;
        [Range(0f, 1f)] public float shadowStrength = .7f;

        [Header("Bounce and ambient")]
        public Color ambientSky = new Color(.78f, .79f, .82f);
        public Color ambientEquator = new Color(.7f, .67f, .64f);
        public Color ambientGround = new Color(.44f, .39f, .35f);
        [Range(0f, 1f)] public float bounce = .28f;
        public Color bounceColor = new Color(1f, .92f, .82f);
        [Range(0f, 1f)] public float leftFill = .2f;
        public Color leftFillColor = new Color(.92f, .95f, 1f);

        [Header("Haze")]
        public bool haze = true;
        public Color hazeColor = new Color(.82f, .84f, .88f);
        public float hazeStart = 70f, hazeEnd = 480f;

        [Header("Windows and shafts")]
        public bool windowGlow = true;
        public Color glowColor = new Color(1f, .97f, .9f);
        [Range(0f, 2f)] public float glowStrength = .9f;
        public bool shafts = true;
        public Color shaftColor = new Color(1f, .96f, .88f);
        [Range(0f, .5f)] public float shaftStrength = .04f;

        [Header("Grade (over the game's own)")]
        [Tooltip("The library's own colour grade over the game's. Off since JY's rollback (2026-12-02: warmer, more contrast "
                 + "and dark edges read heavy); on = as R7 made it")]
        public bool grading = false;
        public float exposure = .12f;
        [Range(-100f, 100f)] public float contrast = 10f, saturation = 6f, temperature = 9f;
        public Color filter = new Color(1f, .975f, .93f);
        public float bloomThreshold = .95f, bloomIntensity = .55f;
        [Range(0f, 1f)] public float bloomScatter = .62f;
        [Range(0f, 1f)] public float vignette = .16f;

        [Header("Reflections")]
        public bool probes = true;

        // The windows on the right-hand walls (the course's frame, Unity metres): R5 chess room (x 123, glass just
        // behind the walnut sash) and R4 front gallery (x 37.25). Centre z, sill y, springing y, half width, glow x.
        static readonly float[] ChessWindowZ = { 1.4f, 20f, 40f, 60f, 80f, 100f, 120f, 140f, 158.6f };
        static readonly float[] GalleryWindowZ = { -138.9f, -120f, -100f, -80f, -60f, -40f, -20.6f };
        const float Floor = -23f;

        // Pieces of the shell that would keep the sun out (models hung by the zones, and the blockout's outer box).
        static readonly string[] ShellWords = { "wall", "ceiling", "perimeter", "facade", "header", "ceiling beam", "cross beam" };

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            SceneManager.sceneLoaded -= Loaded;
            SceneManager.sceneLoaded += Loaded;
            Attach();
        }

        static void Loaded(Scene scene, LoadSceneMode mode) => Attach();

        static void Attach()
        {
            foreach (var d in FindObjectsByType<RoyalLibraryDressing>(FindObjectsSortMode.None))
                if (d.GetComponent<RoyalLibraryLighting>() == null)
                    d.gameObject.AddComponent<RoyalLibraryLighting>();
        }

        readonly List<UnityEngine.Object> made = new List<UnityEngine.Object>();
        // The course's outer walls in its own frame (x ±160, z -151 ~ 171, the hall's floor to its roof).
        static readonly Bounds CourseArea = new Bounds(new Vector3(0f, 16f, 10f), new Vector3(320f, 92f, 322f));
        bool zoned, built, applied;
        float weight, lastApplied = -1f;
        ZoneGrade grade;
        readonly List<(Light light, float strength)> fills = new List<(Light, float)>();
        // R734: the sun, ambient and haze in the mixer of every place's light (Game ZoneLight).
        ZoneLight zone;

        IEnumerator Start()
        {
            if (!on) yield break;
            yield return null;   // RoyalLibraryDressing hangs the models in its Start
            yield return null;
            zoned = GetComponentInParent<ChessFight.ProtectKing.RoyalLibraryMatch>() != null;
            var rig = new GameObject("Library light").transform;
            rig.SetParent(transform, false);
            int shell = ShellShadowsOff();
            Fill(rig, "Bounce fill", Quaternion.Euler(-70f, sunYaw + 180f, 0f), bounceColor, bounce);
            Fill(rig, "Left fill", Quaternion.Euler(20f, 90f, 0f), leftFillColor, leftFill);
            int windows = 0;
            if (windowGlow || shafts)
            {
                windows += Windows(rig, ChessWindowZ, 123.28f, 20f, 40f, 6f, "Chess room");
                windows += Windows(rig, GalleryWindowZ, 37.95f, 16.8f, 23.6f, 3.6f, "Gallery");
            }
            if (grading) grade = ZoneGrade.Add(rig.gameObject, "Royal Library grade", new ZoneGrade.Look
            {
                exposure = exposure, contrast = contrast, saturation = saturation, temperature = temperature, tint = 0f,
                filter = filter,
                shadows = new Vector4(1.02f, .98f, .95f, 0f), highlights = new Vector4(1.05f, 1f, .9f, 0f),
                bloomThreshold = bloomThreshold, bloomIntensity = bloomIntensity, bloomScatter = bloomScatter,
                bloomTint = new Color(1f, .87f, .66f), vignette = vignette, vignetteSmoothness = .45f,
            });
            if (grade != null) grade.Weight = 0f;
            if (probes)
            {
                Probe(rig, "Chess room probe", new Vector3(0f, 6f, 50f), new Vector3(0f, 17f, 80f), new Vector3(248f, 82f, 180f));
                Probe(rig, "Gallery probe", new Vector3(0f, 6f, -80f), new Vector3(0f, 3.5f, -80f), new Vector3(76f, 54f, 140f));
            }
            built = true;
            zone = ZoneLight.Add("Royal Library");
            foreach (var (light, _) in fills) ZoneLight.Own(light);
            Look();
            Debug.Log("[왕의 서재 조명] 해 · 하늘빛 · 안개" + (grading ? " · 색 보정" : "") + (probes ? " · 반사 프로브 2" : "") + ", 창 " + windows
                      + "개(" + (windowGlow ? "빛" : "") + (shafts ? " · 빛줄기" : "") + "), 그림자 끈 벽 · 천장 " + shell + "개"
                      + (zoned ? " — 판 구간: 카메라가 서재 안에 있을 때만" : ""));
        }

        Vector3 SunDirection() => Quaternion.Euler(sunHeight, sunYaw, 0f) * Vector3.forward;   // where the light goes

        // ------------------------------------------------------------------ the library's light over the scene's

        // In a round: how far in the camera is (1 inside the outer walls, 0 blendMetres out), eased in time
        // (ZoneLight.Ease, about two seconds) so a camera that jumps (a respawn, a spectator switch) or a pawn running in
        // does not flick the light. In the course's own scene: 1 throughout. The sun, ambient and haze are the mixer's
        // (it runs after this); the fills and the grade are the library's own.
        void LateUpdate()
        {
            if (!built || zone == null) return;
            Look();
            weight = zone.Ease(zoned ? ZoneLight.Inside(transform, CourseArea, blendMetres) : 1f);
            if (weight <= .0005f) { if (applied) Restore(); return; }
            applied = true;
            if (Mathf.Abs(weight - lastApplied) > .0005f) Apply(weight);
        }

        // The library's look as the mixer takes it (read every frame: the fields may be tuned while playing).
        void Look()
        {
            zone.TurnSun = true;
            zone.SunRotation = transform.rotation * Quaternion.Euler(sunHeight, sunYaw, 0f);
            zone.SunColor = sunColor;
            zone.SunIntensity = sunIntensity;
            zone.ShadowStrength = shadowStrength;
            zone.SoftShadows = true;
            zone.Sky = ambientSky;
            zone.Equator = ambientEquator;
            zone.Ground = ambientGround;
            zone.Fog = haze;
            zone.FogColor = hazeColor;
            zone.FogStart = hazeStart;
            zone.FogEnd = hazeEnd;
        }

        // w 1 = the library's fills and grade whole (the sun turned low through the right windows, the trilight and the
        // haze are the mixer's).
        void Apply(float w)
        {
            lastApplied = w;
            foreach (var (light, strength) in fills)
            {
                if (light == null) continue;
                light.intensity = strength * w;
                light.enabled = light.intensity > .002f;
            }
            if (grade != null) grade.Weight = w;
        }

        void Restore()
        {
            applied = false;
            lastApplied = -1f;
            foreach (var (light, _) in fills) if (light != null) light.enabled = false;
            if (grade != null) grade.Weight = 0f;
        }

        void OnDisable()
        {
            if (applied) Restore();
            weight = 0f;
            if (zone != null) zone.Weight = 0f;
        }

        int ShellShadowsOff()
        {
            int n = 0;
            foreach (var r in GetComponentsInChildren<Renderer>(true))
            {
                if (r.shadowCastingMode == ShadowCastingMode.Off || !IsShell(r.transform)) continue;
                r.shadowCastingMode = ShadowCastingMode.Off;
                n++;
            }
            return n;
        }

        bool IsShell(Transform t)
        {
            for (var p = t; p != null && p != transform; p = p.parent)
            {
                string n = p.name.ToLowerInvariant();
                if (n.Contains("bookcase") || n.Contains("table") || n.Contains("frame") || n.Contains("door")) return false;
                foreach (var w in ShellWords)
                    if (n.Contains(w)) return true;
                if (n.StartsWith("hq ", StringComparison.Ordinal)) return true;
            }
            return false;
        }

        // A shadowless directional fill, at `strength` times the library's weight (Apply); off until the light comes in.
        void Fill(Transform rig, string name, Quaternion way, Color colour, float strength)
        {
            if (strength <= 0f) return;
            var light = new GameObject(name).AddComponent<Light>();
            light.transform.SetParent(rig, false);
            light.transform.rotation = transform.rotation * way;
            light.type = LightType.Directional;
            light.shadows = LightShadows.None;
            light.color = colour;
            light.intensity = 0f;
            light.enabled = false;
            fills.Add((light, strength));
        }

        // ------------------------------------------------------------------ windows: glow and shafts

        int Windows(Transform rig, float[] zs, float glassX, float sill, float spring, float half, string room)
        {
            float crown = spring + half;
            var glowMat = windowGlow ? Additive(ArchTexture(half * 2f, crown - sill), glowColor * glowStrength) : null;
            var beamMat = shafts ? Additive(BeamTexture(), shaftColor * shaftStrength) : null;
            var parent = new GameObject(room + " windows").transform;
            parent.SetParent(rig, false);
            var dir = Quaternion.Inverse(transform.rotation) * SunDirection();   // the course's frame
            foreach (float z in zs)
            {
                if (glowMat != null)
                {
                    var q = Quad(parent, room + " window glow", new Vector3(glassX - .02f, (sill + crown) * .5f, z),
                                 new Vector2(half * 2f, crown - sill));
                    q.GetComponent<MeshRenderer>().sharedMaterial = glowMat;
                }
                if (beamMat != null)
                    Beam(parent, room + " light shaft", new Vector3(glassX - .3f, sill, z), half * 1.7f, crown - sill - 1.5f,
                         dir, beamMat);
            }
            return zs.Length;
        }

        Material Additive(Texture2D tex, Color tint)
        {
            var m = LitMaterials.NewAdditiveParticles(tex, tint);
            if (m == null) return null;
            m.SetFloat("_Cull", 0f);
            made.Add(m); made.Add(tex);
            return m;
        }

        // A quad facing -x (into the room from a right-hand wall), its centre at `centre`, size (along z, up y).
        GameObject Quad(Transform parent, string name, Vector3 centre, Vector2 size)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = centre;
            var mesh = new Mesh { name = name };
            float a = size.x * .5f, b = size.y * .5f;
            mesh.vertices = new[] { new Vector3(0, -b, a), new Vector3(0, -b, -a), new Vector3(0, b, -a), new Vector3(0, b, a) };
            mesh.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) };
            mesh.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            made.Add(mesh);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            return go;
        }

        // A soft beam from the window opening (bottom at `foot`, width along z, height up) along the sun to the floor:
        // the four long faces of the prism, u across a face, v from the window (0) to the floor (1).
        void Beam(Transform parent, string name, Vector3 foot, float width, float height, Vector3 dir, Material mat)
        {
            float len = (foot.y - Floor + height * .5f) / Mathf.Max(.05f, -dir.y);
            var c = new[]
            {
                foot + new Vector3(0, 0, -width * .5f), foot + new Vector3(0, 0, width * .5f),
                foot + new Vector3(0, height, width * .5f), foot + new Vector3(0, height, -width * .5f),
            };
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var tri = new List<int>();
            for (int i = 0; i < 4; i++)
            {
                Vector3 p0 = c[i], p1 = c[(i + 1) % 4];
                int k = v.Count;
                v.Add(p0); v.Add(p1); v.Add(p1 + dir * len); v.Add(p0 + dir * len);
                uv.Add(new Vector2(0, 0)); uv.Add(new Vector2(1, 0)); uv.Add(new Vector2(1, 1)); uv.Add(new Vector2(0, 1));
                tri.AddRange(new[] { k, k + 1, k + 2, k, k + 2, k + 3 });
            }
            var mesh = new Mesh { name = name };
            mesh.SetVertices(v); mesh.SetUVs(0, uv); mesh.SetTriangles(tri, 0);
            mesh.RecalculateNormals(); mesh.RecalculateBounds();
            made.Add(mesh);
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
        }

        // Round-headed window: bright warm sky, a little brighter at the top, nothing outside the arch.
        static Texture2D ArchTexture(float w, float h)
        {
            const int W = 64, H = 128;
            var t = new Texture2D(W, H, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "Window glow" };
            float r = w * .5f, spring = h - r;
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    float px = (x + .5f) / W * w - r, py = (y + .5f) / H * h;
                    float inside = py <= spring ? r - Mathf.Abs(px) : r - Vector2.Distance(new Vector2(px, py), new Vector2(0, spring));
                    float a = Mathf.Clamp01(inside / (r * .12f));
                    float lift = .75f + .25f * (py / h);
                    t.SetPixel(x, y, new Color(lift, lift, lift, a * lift));
                }
            t.Apply();
            return t;
        }

        // Shaft: bright near the window, fading along its length, soft across.
        static Texture2D BeamTexture()
        {
            const int W = 32, H = 128;
            var t = new Texture2D(W, H, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "Light shaft" };
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    float u = (x + .5f) / W, v = (y + .5f) / H;
                    float across = Mathf.Pow(Mathf.Sin(Mathf.PI * u), 1.6f);
                    float along = Mathf.SmoothStep(0f, 1f, v / .06f) * Mathf.Pow(1f - v, 1.4f);
                    float a = across * along;
                    t.SetPixel(x, y, new Color(a, a, a, a));
                }
            t.Apply();
            return t;
        }

        // ------------------------------------------------------------------ reflections

        void Probe(Transform rig, string name, Vector3 eye, Vector3 centre, Vector3 size)
        {
            var go = new GameObject(name);
            go.transform.SetParent(rig, false);
            go.transform.localPosition = eye;
            var probe = go.AddComponent<ReflectionProbe>();
            probe.mode = ReflectionProbeMode.Realtime;
            probe.refreshMode = ReflectionProbeRefreshMode.ViaScripting;
            probe.timeSlicingMode = ReflectionProbeTimeSlicingMode.IndividualFaces;
            probe.boxProjection = true;
            probe.hdr = true;
            probe.resolution = 128;
            probe.importance = 2;   // over GameLook's scene-wide probe
            probe.blendDistance = 4f;
            probe.farClipPlane = 500f;
            probe.size = size;
            probe.center = centre - eye;
            StartCoroutine(Render(probe));
        }

        static IEnumerator Render(ReflectionProbe probe)
        {
            yield return new WaitForSeconds(2.5f);   // the course's pieces and giants are built in the first frames
            if (probe != null) probe.RenderProbe();
        }

        void OnDestroy()
        {
            zone?.Remove();
            foreach (var o in made)
                if (o != null) Destroy(o);
        }
    }
}
