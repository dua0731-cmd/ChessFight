using System.Collections;
using System.Collections.Generic;
using ChessFight.Game;
using UnityEngine;
using UnityEngine.Rendering;
using R = ChessFight.Network.RoyalVaultRules;

namespace ChessFight.PawnRush
{
    // V10 L1 - L6 (seoungtest, Docs/PawnRush/PAWN_RUSH_ROYAL_VAULT_FX.md; the user 12-01: "이제 금고실에 있는 모든 vfx 및
    // 연출을 진행한다 ... 그래픽 좋게 해주고"): the royal vault's light and screen finish, the observatory's way
    // (RoyalObservatoryLighting): made in code in Play, added by RoyalVaultDressing once the models hang (.Lighting.cs).
    // The design review (FX doc section 4) chose a bright daytime treasury (CLAUDE_HANDOFF_JY_GFX section 8: indoors bright
    // like a real room in the morning, no yellow in grade, fog or shadows - only the light sources are warm):
    //   sun        the scene's directional light, from the east-south-east at 42 deg through the hall's upper windows; the
    //              hall's shell (walls, roof, the V9 hall models) stops casting shadows so it reaches the course
    //   ambient    a dim cool grey from above, gold from below (12-02: the air above darker, the gold floor's light on
    //              every face turned down; was light cool greys)
    //   haze       a dark neutral linear fog: the pit and the far wall step back into the dim (12-02, was light grey)
    //   grade      ZoneGrade: a little exposure and contrast, neutral colour, bloom over 1.05 (only light sources bloom,
    //              not sunlit gold), a light vignette
    //   shafts     soft sunbeams from the east windows, each a quad turned about its own axis to face the camera (never seen
    //              edge-on), and a few hundred dust motes drifting in the hall
    //   lanterns   the forecourt's five gold lanterns lit (rv_forecourt_lamps.txt): a warm point light and a flame glow each,
    //              flickering
    //   chandeliers four of the banquet hall's crystal chandeliers (bh_chandelier_65, its own materials) hung from the
    //              ceiling high over the way, each with a warm shadowless light
    //   pit glow   gold lights just over the pit's coin floor (concept 03; 12-02 seven, RoyalVaultGoldFloor)
    //   probes     five box reflection probes, one a stretch of the way, drawn once under this light: the gold reads as
    //              gold, not copper
    // The scene-wide parts (sun, ambient, haze, grade, the fills) are the vault's only while the camera is in it (ZoneLight,
    // 24 m blend); the lamps, shafts, dust, chandeliers and probes are the course's own objects and stay.
    //   windows    (12-04, .Windows.cs) the hall's upper arched windows lit: warm glowing glass, a soft halo, a little gold
    //              light inside each, and the sunbeams start at the windows the sun shines through, gold
    public sealed partial class RoyalVaultLighting : MonoBehaviour
    {
        public static bool Enabled = true;

        [Header("Sun (the scene's directional light)")]
        [Tooltip("Where the sunlight comes from: heading (deg in the section frame, 0 = +z the way on, 90 = east) and elevation")]
        public float sunFrom = 112f;
        [Range(20f, 80f)] public float sunElevation = 42f;
        public Color sunColor = new Color(1f, .949f, .871f);   // #FFF2DE
        [Range(0f, 3f)] public float sunIntensity = 1.8f;
        [Range(0f, 1f)] public float shadowStrength = .85f;

        // 12-02 (the user: "윗 공기는 약간의 어두움 아래는 골드 향이 쫙 깔려서"): the air above dimmer - the sky ambient a dark
        // cool grey, the haze a dark neutral (it no longer pales the far hall) - and the ground ambient gold, so every face
        // turned down (the platforms' and stacks' undersides) catches the gold floor's light (RoyalVaultGoldFloor).
        // Was sky #AEB9CC, equator #A9ACB2, ground #8C8780, haze #C5CAD3.
        [Header("Ambient and haze")]
        public Color ambientSky = new Color(.302f, .302f, .345f);       // #4D4D58
        public Color ambientEquator = new Color(.471f, .431f, .384f);   // #786E62
        public Color ambientGround = new Color(.82f, .588f, .29f);      // #D1964A
        public bool haze = true;
        public Color hazeColor = new Color(.235f, .224f, .216f);        // #3C3937
        public float hazeStart = 60f, hazeEnd = 450f;

        [Header("Grade (over the game's own)")]
        public float exposure = 0f;   // 12-02, was .1
        [Range(-100f, 100f)] public float contrast = 18f, saturation = 12f;
        public float bloomThreshold = 1.05f, bloomIntensity = .6f;
        [Range(0f, 1f)] public float bloomScatter = .65f, vignette = .22f;   // 12-02, was .12: the top corners dimmer

        [Header("Sunbeams and dust")]
        public bool shafts = true;
        [Range(0f, .3f)] public float shaftStrength = .07f;   // 12-02, was .06 -> .045; 12-04 (gold, from the windows) .07
        public Color shaftColor = new Color(1f, .8f, .5f);     // 12-04 gold (was a white 1, .97, .92)
        public bool dust = true;

        // 12-04 (the user: "금고실 컨셉 시트 같이 위쪽 벽을 창문으로 해서 금 빛이 들어오게 하자"): .Windows.cs
        [Header("Upper windows")]
        public bool litWindows = true;
        public Color windowGlass = new Color(1f, .7f, .32f);     // the glass's own light (HDR: times windowGlassIntensity)
        [Range(0f, 6f)] public float windowGlassIntensity = 1.7f;
        [Range(0f, 1f)] public float windowHalo = .3f;
        public Color windowLightColor = new Color(1f, .76f, .42f);
        public float windowLightRange = 7f, windowLightIntensity = 0f;   // R998 (3) frames: 1.3 -> 0, no window lights (were 32)
        // R998 (2) ("빛이 바닥까지 깊게 ... 로비에 있는 빛 처럼"): the sunbeams ray-marched the lobby's way, window to floor
        [Tooltip("Ray-marched shafts from the sunlit windows down to the floor (RoyalVault/VaultWindowShafts.shader); off: the flat beams")]
        public bool marchedShafts = true;
        public Color marchedColor = new Color(1.6f, 1.15f, .6f);   // HDR gold
        public float marchedDensity = .032f, marchedSurface = .6f;   // copy capture: .025 a little faint in the air
        // R998 (3) ("빛이 너무 정적이고 ... 프레임 드랍을 최대한 확보"): alive and lighter - clouds passing the sun, quicker
        // dust, motes in the beams; fewer march steps near (was 40), fewer still with distance (.Windows.cs WindowsTick)
        [Range(8, 64)] public int marchSteps = 28;
        public float dustDrift = 2.2f, cloudSpeed = 1.6f;
        [Range(0f, 1f)] public float cloudDepth = .55f;
        public bool shaftMotes = true;

        [Header("Lamps")]
        public Color lanternColor = new Color(1f, .761f, .478f);       // #FFC27A
        public float lanternRange = 4f, lanternIntensity = 2f;
        public Color chandelierColor = new Color(1f, .851f, .651f);    // #FFD9A6
        public float chandelierRange = 18f, chandelierIntensity = 2.5f;
        public Color pitGlowColor = new Color(1f, .7f, .34f);   // 12-02: gold off the coin floor (was 1, .78, .5)
        public float pitGlowIntensity = 3f, pitGlowRange = 18f;   // 12-02, was 1.2 and 22 m, three lights; 12-02 (2) 2.4 -> 3.5; R990 (3) "약간만 낮춰" 3

        [Header("Reflections")]
        public bool probes = true;

        const float BlendMetres = 24f;
        static float F(double v) => (float)v;
        // The vault in the section frame: the hall and its exit, from the cut floor to the roof.
        static readonly Bounds Area = new Bounds(new Vector3(0f, 10.5f, 103.7f), new Vector3(27.2f, 39f, 207.4f));
        // ("RV roof" by its exact name: "RV roof walk", "RV roof drawer n" and the cabinets are gameplay and keep their shadows)
        static readonly string[] ShellNames = { "RV roof", "RV mint roof", "RV runout roof", "RV runout header", "RV mint lintel", "RV entrance lintel" };
        static readonly string[] ShellStarts = { "RV wall ", "RV mint wall ", "RV board wall ", "RV runout wall ", "RvHall" };

        readonly List<Object> made = new List<Object>();
        readonly List<ReflectionProbe> probeList = new List<ReflectionProbe>();
        readonly List<Light> lamps = new List<Light>();
        readonly List<float> lampBase = new List<float>();
        readonly List<Transform> flames = new List<Transform>();
        readonly List<Transform> beams = new List<Transform>();
        readonly List<Vector3> beamAxes = new List<Vector3>(), beamTops = new List<Vector3>();
        Transform frame, rig;
        ZoneGrade grade;
        ZoneLight zone;
        bool built, applied, realtimeWas, realtimeSet;
        float probesAt = float.MaxValue;
        int nextProbe;
        static Texture2D glow;

        public static void AddTo(GameObject content)
        {
            if (Enabled && content.GetComponent<RoyalVaultLighting>() == null) content.AddComponent<RoyalVaultLighting>();
        }

        IEnumerator Start()
        {
            yield return null;   // the dressing's other after-dress steps (cut floor, hall pieces, LODs) finish this frame
            var section = GetComponentInParent<PawnRushSection>();
            frame = section != null ? section.transform : transform;
            rig = new GameObject("Vault light").transform;
            rig.SetParent(transform, false);
            int shell = ShellShadowsOff();
            grade = ZoneGrade.Add(rig.gameObject, "Royal Vault grade", new ZoneGrade.Look
            {
                exposure = exposure, contrast = contrast, saturation = saturation, temperature = 0f, tint = 0f, filter = Color.white,
                shadows = new Vector4(1f, 1f, 1f, 0f), highlights = new Vector4(1f, 1f, 1f, 0f),
                bloomThreshold = bloomThreshold, bloomIntensity = bloomIntensity, bloomScatter = bloomScatter, bloomTint = Color.white,
                vignette = vignette, vignetteSmoothness = .45f,
            });
            grade.Weight = 0f;
            int windows = litWindows ? LightWindows() : 0;
            if (shafts && !WindowShafts()) Shafts();
            if (dust) Dust();
            int lanterns = Lanterns();
            int chandeliers = Chandeliers();
            PitGlow();
            if (probes) Probes();
            probesAt = Time.time + 2.5f;
            zone = ZoneLight.Add("Royal Vault");
            Look();
            built = true;
            Debug.Log("[금고실 조명] 햇빛 · 위는 어둡고 아래는 금빛인 주변광 · 어두운 안개 · 색 보정 · 블룸" + (shafts ? (marched > 0 ? " · 바닥까지 닿는 창 햇살 " + marched : " · 창빛 줄기 " + beams.Count) : "")
                      + (dust ? " · 먼지" : "") + " · 금빛 창 " + windows + " · 앞뜰 등 " + lanterns + " · 샹들리에 " + chandeliers + (probes ? " · 반사 프로브 " + probeList.Count : "")
                      + ", 그림자 끈 껍데기 " + shell + "개 — 카메라가 금고실 안일 때만");
        }

        // The scene's sun (ZoneLight.KeepSun, from JY-gfx: "맵을 진행할수록 해 위치가 변하는 기믹은 없어"); without one, the fields' own way.
        Vector3 SunDirection()
        {
            var sun = ZoneLight.Sun;
            if (sun != null) return sun.transform.forward;
            float h = sunFrom * Mathf.Deg2Rad, e = sunElevation * Mathf.Deg2Rad;
            var from = new Vector3(Mathf.Sin(h) * Mathf.Cos(e), Mathf.Sin(e), Mathf.Cos(h) * Mathf.Cos(e));
            return frame.rotation * -from;
        }

        void Look()
        {
            zone.KeepSun = true;   // the scene's own sun, its way, colour and strength (the fields below are for a scene with none)
            zone.TurnSun = false;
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

        void LateUpdate()
        {
            if (!built || zone == null) return;
            Look();
            float w = zone.Ease(ZoneLight.Inside(frame, Area, BlendMetres));
            // R1003 (12-04, the user: "코스 이어지는 구간 자연스럽게 후처리 부분 이어지게" - the way in, from the corridor):
            // the realtime reflections were switched on 24 m out while none of the probes had been drawn, so the forecourt's
            // gold, seen from the corridor and the mini-game before it, reflected black until the camera was all the way
            // in, then turned gold probe by probe. Now they come on only once a probe is drawn, and the probes are drawn
            // behind the match's loading screen: on RoundPrewarm's tour (ZoneLight.Instant) the vault's light stands whole
            // at its spots, and every probe is drawn there at once, each in one frame.
            if (w >= .999f && ZoneLight.Instant)
                while (nextProbe < probeList.Count) DrawProbe(probeList[nextProbe++]);
            if (w <= .0005f) { if (applied) { applied = false; grade.Weight = 0f; RealtimeProbes(false); } }
            else { applied = true; grade.Weight = w; RealtimeProbes(nextProbe > 0); }
            // in play (no tour: offline, a respawn into a round built in play) one probe drawn every 0.4 s once the camera is
            // in (all five at once would hitch a running game)
            if (w >= .999f && Time.time >= probesAt && nextProbe < probeList.Count)
            {
                DrawProbe(probeList[nextProbe++]);
                RealtimeProbes(true);
                probesAt = Time.time + .4f;
            }
            Flicker();
            FaceBeams();
            WindowsTick();
        }

        // R1003: a probe drawn whole in one frame (time-sliced over 14 frames its first picture would show black until done),
        // under the light of this frame.
        static void DrawProbe(ReflectionProbe probe)
        {
            if (probe == null) return;
            probe.timeSlicingMode = ReflectionProbeTimeSlicingMode.NoTimeSlicing;
            probe.RenderProbe();
        }

        void RealtimeProbes(bool on)
        {
            if (!probes) return;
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

        void OnDisable()
        {
            RealtimeProbes(false);
            if (grade != null) grade.Weight = 0f;
            if (zone != null) zone.Weight = 0f;
            applied = false;
        }

        void OnDestroy()
        {
            zone?.Remove();
            foreach (var o in made)
                if (o != null) Destroy(o);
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
                foreach (var s in ShellNames)
                    if (p.name == s) return true;
                foreach (var s in ShellStarts)
                    if (p.name.StartsWith(s, System.StringComparison.Ordinal)) return true;
            }
            return false;
        }

        // ------------------------------------------------------------------ lamps

        Light PointLight(string name, Vector3 local, Color colour, float range, float intensity)
        {
            var go = new GameObject(name);
            go.transform.SetParent(rig, false);
            go.transform.position = frame.TransformPoint(local);
            var l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.shadows = LightShadows.None;
            l.color = colour;
            l.range = range;
            l.intensity = intensity;
            l.bounceIntensity = 0f;
            l.renderMode = LightRenderMode.ForcePixel;
            return l;
        }

        // The five gold lanterns on the forecourt's balustrade: a flickering light and a flame glow in each glass.
        int Lanterns()
        {
            var text = Resources.Load<TextAsset>("RoyalVault/Models/Coins/rv_forecourt_lamps");
            if (text == null) return 0;
            int n = 0;
            var flameMat = GlowMaterial(new Color(1f, .62f, .25f) * 5f);
            foreach (var line in text.text.Split('\n'))
            {
                var p = line.Trim().Split(' ');
                if (p.Length < 3) continue;
                if (!float.TryParse(p[0], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float x)
                    || !float.TryParse(p[1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float y)
                    || !float.TryParse(p[2], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float z)) continue;
                var at = new Vector3(x, y, z);
                lamps.Add(PointLight("Lantern light " + (n + 1), at, lanternColor, lanternRange, lanternIntensity));
                lampBase.Add(lanternIntensity);
                if (flameMat != null) flames.Add(Quad("Lantern flame " + (n + 1), frame.TransformPoint(at), .22f, flameMat).transform);
                n++;
            }
            return n;
        }

        // Each light and flame its own slow flicker (+-8 %), from the clock: no allocation.
        void Flicker()
        {
            float t = Time.time;
            for (int i = 0; i < lamps.Count; i++)
            {
                if (lamps[i] == null) continue;
                float f = 1f + .05f * Mathf.Sin(t * 9.1f + i * 2.3f) + .03f * Mathf.Sin(t * 23.7f + i * 5.1f);
                lamps[i].intensity = lampBase[i] * f;
            }
            var eye = Camera.main;
            for (int i = 0; i < flames.Count; i++)
            {
                if (flames[i] == null) continue;
                float s = .22f * (1f + .08f * Mathf.Sin(t * 11.3f + i * 1.7f));
                flames[i].localScale = new Vector3(s, s * 1.4f, s);
                if (eye != null) flames[i].rotation = Quaternion.LookRotation(flames[i].position - eye.transform.position, Vector3.up);
            }
        }

        // Four of the banquet hall's crystal chandeliers from the ceiling, high over the way (their pivot the top of the
        // hanging rod, 6.6 m over their lowest drop), each with a warm light in its middle.
        int Chandeliers()
        {
            var fbx = Resources.Load<GameObject>("BanquetHall/Models/Chandeliers/bh_chandelier_65");
            if (fbx == null) return 0;
            var mats = new Dictionary<string, Material>
            {
                { "crystal", Resources.Load<Material>("BanquetHall/Materials/BH_Crystal") }, { "gold", Resources.Load<Material>("BanquetHall/Materials/BH_Gold") },
                { "piece_black", Resources.Load<Material>("BanquetHall/Materials/BH_Ebony") }, { "wax", Resources.Load<Material>("BanquetHall/Materials/BH_Wax") },
            };
            float top = F(R.ShellTop);
            int n = 0;
            foreach (float z in new[] { 30f, 62f, 118f, 145f })
            {
                var pivot = new GameObject("Vault chandelier " + (n + 1)).transform;
                pivot.SetParent(rig, false);
                pivot.SetPositionAndRotation(frame.TransformPoint(new Vector3(0f, top - .1f, z)), frame.rotation * Quaternion.Euler(0f, 180f, 0f));
                var model = Instantiate(fbx, pivot, false);
                model.name = fbx.name;
                foreach (var c in model.GetComponentsInChildren<Collider>(true)) Destroy(c);
                foreach (var r in model.GetComponentsInChildren<Renderer>(true))
                {
                    r.shadowCastingMode = ShadowCastingMode.Off;
                    var shared = r.sharedMaterials;
                    for (int i = 0; i < shared.Length; i++)
                    {
                        if (shared[i] == null) continue;
                        string key = shared[i].name.Replace(" (Instance)", "").Trim();
                        if (!key.StartsWith("BH", System.StringComparison.Ordinal)) continue;
                        key = key.Substring(2).TrimStart(' ', '_', '|').Trim().ToLowerInvariant();
                        int dot = key.IndexOf('.');
                        if (dot > 0) key = key.Substring(0, dot);
                        if (mats.TryGetValue(key, out var m) && m != null) shared[i] = m;
                    }
                    r.sharedMaterials = shared;
                }
                PointLight("Chandelier light " + (n + 1), new Vector3(0f, top - 4.6f, z), chandelierColor, chandelierRange, chandelierIntensity);
                n++;
            }
            return n;
        }

        // A soft warm light from below over the pit (concept 03: the treasure glows up from the dark). 12-02: the gold floor
        // (RoyalVaultGoldFloor) lights the hall from below - seven gold lights just over the coins, every 31 m along the
        // way, the last under the trap board (Forward+: no per-object light limit), was three.
        void PitGlow()
        {
            for (float z = 12f; z < 200f; z += 31f)
                PointLight("Pit glow", new Vector3(0f, F(RoyalVaultDressing.CutY) + 1.5f, z), pitGlowColor, pitGlowRange, pitGlowIntensity);
        }

        // ------------------------------------------------------------------ sunbeams and dust

        // From the east wall's upper windows down along the sun, one every 18 m; each a single soft quad that turns about
        // its own axis to face the camera (FaceBeams), so it is never seen edge-on.
        void Shafts()
        {
            var tex = BeamTexture();
            made.Add(tex);
            var mat = LitMaterials.NewAdditiveParticles(tex, shaftColor * shaftStrength);
            if (mat == null) return;
            mat.SetFloat("_Cull", 0f);
            made.Add(mat);
            var dir = Quaternion.Inverse(frame.rotation) * SunDirection();   // section frame
            if (dir.y > -.2f) return;   // a sun too low to come in through the upper windows: no beams
            bool fromEast = dir.x <= 0f;
            float wall = fromEast ? F(R.HallX1) - .5f : F(R.HallX0) + .5f, windowY = 24f, far = fromEast ? F(R.HallX0) + 1f : F(R.HallX1) - 1f;
            for (float z = 14f; z < F(R.NorthWallZ0) - 4f; z += 18f)
            {
                var top = new Vector3(wall, windowY, z);
                float along = (windowY - 1f) / Mathf.Max(.2f, -dir.y);
                var foot = top + dir * along;
                if (Mathf.Abs(dir.x) > .05f && (fromEast ? foot.x < far : foot.x > far)) foot = top + dir * ((far - top.x) / dir.x);
                var mesh = BeamMesh((foot - top).magnitude, 3.2f, 6f);
                made.Add(mesh);
                var go = new GameObject("Sunbeam");
                go.transform.SetParent(rig, false);
                go.transform.SetPositionAndRotation(frame.TransformPoint(top), frame.rotation);
                beamTops.Add(top);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterial = mat;
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
                beams.Add(go.transform);
                beamAxes.Add((foot - top).normalized);
            }
        }

        // A flat strip hanging down local -y from the origin (the window), `length` long, widening toward its foot;
        // FaceBeams turns it about its axis.
        static Mesh BeamMesh(float length, float wTop, float wFoot)
        {
            var v = new[] { new Vector3(-wTop * .5f, 0f, 0f), new Vector3(wTop * .5f, 0f, 0f), new Vector3(wFoot * .5f, -length, 0f), new Vector3(-wFoot * .5f, -length, 0f) };
            var mesh = new Mesh { name = "Sunbeam" };
            mesh.vertices = v;
            mesh.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) };
            mesh.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            mesh.RecalculateNormals();
            mesh.bounds = new Bounds(new Vector3(0f, -length * .5f, 0f), new Vector3(wFoot + 2f, length + 2f, wFoot + 2f));
            return mesh;
        }

        void FaceBeams()
        {
            var eye = Camera.main;
            if (eye == null) return;
            for (int i = 0; i < beams.Count; i++)
            {
                var b = beams[i];
                if (b == null) continue;
                b.position = frame.TransformPoint(beamTops[i]);
                var down = frame.rotation * beamAxes[i];   // world axis of the beam (its local -y)
                var toEye = eye.transform.position - b.position;
                var face = Vector3.ProjectOnPlane(toEye, down);
                if (face.sqrMagnitude < 1e-4f) continue;
                b.rotation = Quaternion.LookRotation(face.normalized, -down);
            }
        }

        static Texture2D BeamTexture()
        {
            const int W = 32, H = 128;
            var t = new Texture2D(W, H, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "Vault sunbeam" };
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    float u = (x + .5f) / W, s = (y + .5f) / H;
                    float across = Mathf.Pow(Mathf.Sin(Mathf.PI * u), 2.2f);
                    float along = Mathf.SmoothStep(0f, 1f, s / .1f) * Mathf.Pow(1f - s, 1.3f);
                    float a = across * along;
                    t.SetPixel(x, y, new Color(a, a, a, a));
                }
            t.Apply();
            return t;
        }

        // A few hundred warm motes drifting slowly through the hall (one particle system, box-shaped, looping).
        void Dust()
        {
            var mat = GlowMaterial(new Color(1f, .953f, .855f) * .9f);
            if (mat == null) return;
            var go = new GameObject("Vault dust");
            go.transform.SetParent(rig, false);
            go.transform.SetPositionAndRotation(frame.TransformPoint(new Vector3(0f, 10f, 95f)), frame.rotation);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 300;
            main.startLifetime = new ParticleSystem.MinMaxCurve(8f, 12f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(.02f, .12f);
            main.startSize = new ParticleSystem.MinMaxCurve(.02f, .04f);
            main.startColor = new Color(1f, 1f, 1f, .5f);
            main.prewarm = true;
            var em = ps.emission;
            em.rateOverTime = 28f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(24f, 16f, 170f);
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, .2f), new GradientAlphaKey(1f, .8f), new GradientAlphaKey(0f, 1f) });
            col.color = new ParticleSystem.MinMaxGradient(g);
            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = .15f;
            noise.frequency = .2f;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            ps.Play();
        }

        // ------------------------------------------------------------------ reflections

        // One box probe a stretch of the way (section frame: centre, size), 128 px (the coin hall 256), drawn once.
        void Probes()
        {
            Probe("Forecourt and coin field probe", new Vector3(0f, 6f, 30f), new Vector3(27f, 26f, 62f), 256);
            Probe("Bridge and drawer face probe", new Vector3(0f, 8f, 88f), new Vector3(27f, 26f, 40f), 128);
            Probe("Roof and terrace probe", new Vector3(0f, 12f, 122f), new Vector3(27f, 26f, 34f), 128);
            Probe("Mint probe", new Vector3(0f, 12f, 158f), new Vector3(20f, 22f, 30f), 128);
            Probe("Door and board probe", new Vector3(0f, 12f, 192f), new Vector3(16f, 18f, 32f), 128);
        }

        void Probe(string name, Vector3 centre, Vector3 size, int resolution)
        {
            var go = new GameObject(name);
            go.transform.SetParent(rig, false);
            go.transform.SetPositionAndRotation(frame.TransformPoint(centre), Quaternion.identity);
            var probe = go.AddComponent<ReflectionProbe>();
            probe.mode = ReflectionProbeMode.Realtime;
            probe.refreshMode = ReflectionProbeRefreshMode.ViaScripting;
            probe.timeSlicingMode = ReflectionProbeTimeSlicingMode.IndividualFaces;
            probe.boxProjection = true;
            probe.hdr = true;
            probe.resolution = resolution;
            probe.importance = 2;
            probe.blendDistance = 2f;
            probe.farClipPlane = 260f;
            probe.size = size;
            probe.center = Vector3.zero;
            probeList.Add(probe);
        }

        // ------------------------------------------------------------------ shared bits

        Material GlowMaterial(Color tint)
        {
            if (glow == null) glow = SoftDot();
            var m = LitMaterials.NewAdditiveParticles(glow, tint);
            if (m != null) made.Add(m);
            return m;
        }

        GameObject Quad(string name, Vector3 at, float size, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            go.name = name;
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(rig, false);
            go.transform.position = at;
            go.transform.localScale = Vector3.one * size;
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            return go;
        }

        public static Texture2D SoftDot()
        {
            const int S = 64;
            var t = new Texture2D(S, S, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "Vault soft dot" };
            for (int y = 0; y < S; y++)
                for (int x = 0; x < S; x++)
                {
                    float dx = (x + .5f) / S * 2f - 1f, dy = (y + .5f) / S * 2f - 1f;
                    float a = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy));
                    a = a * a * (3f - 2f * a);
                    t.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            t.Apply();
            return t;
        }
    }
}
