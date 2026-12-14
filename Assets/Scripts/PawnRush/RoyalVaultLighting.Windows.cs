using System.Collections.Generic;
using ChessFight.Game;
using UnityEngine;
using UnityEngine.Rendering;
using R = ChessFight.Network.RoyalVaultRules;

namespace ChessFight.PawnRush
{
    // 12-04 (the user: "금고실 컨셉 시트 같이 위쪽 벽을 창문으로 해서 금 빛이 들어오게 하자"): the concept sheet's upper
    // wall is a row of tall arched windows with gold daylight pouring down through them. RvHall already has those windows
    // over every bay (rv_v9_hall_model.py window(): glass in a gold arched frame with bars, 19.4 .. 28 m up, on the side
    // walls and the end walls) but their glass is dark (the slot "piece_black" -> BH_Ebony, used by nothing else in
    // RvHall). Here, in Play, on RvHall only:
    //   glass     that slot becomes a warm glowing glass (Lit + HDR emission: it blooms over the grade's 1.05 threshold);
    //             the gold bars and frame stay in front of it, so each window reads as lit panes
    //   windows   found from the glass's own triangles (clustered in the section frame): centre, size, the way into the hall
    //   halo      a soft gold glow on the wall round each window (additive, no light cost)
    //   light     a small shadowless gold light just inside each window, washing its frame, the cornice and the lesenes
    //   beams     the sunbeams (FaceBeams) start at the windows the sun shines in through, one a window, as wide as it,
    //             and run down along the sun (gold, shaftColor); the old evenly spaced beams are the fallback
    // Pictures only: no collider, rule, clock or network change.
    public sealed partial class RoyalVaultLighting
    {
        struct VaultWindow
        {
            public Vector3 centre, inward;   // section frame
            public float width, height;
        }

        const string HallModel = "RvHall (model)";
        const string DarkGlass = "BH_Ebony";
        readonly List<VaultWindow> windowList = new List<VaultWindow>();
        int marched;
        // R998 (3) (the user: "빛이 너무 정적이고 ... 렌더 되게 해줘 그리고 프레임 드랍을 최대한 확보해줘"): what changes every
        // frame - each ray-marched shaft (its material, its box, its window in the section frame) and each window's halo
        readonly List<(Material mat, Renderer box, Vector3 at)> liveShafts = new List<(Material, Renderer, Vector3)>();
        readonly List<(MeshRenderer quad, Vector3 at)> halos = new List<(MeshRenderer, Vector3)>();
        MaterialPropertyBlock haloBlock;
        bool shaftsShown = true;
        static readonly int IntensityId = Shader.PropertyToID("_Intensity"), StepsId = Shader.PropertyToID("_Steps");

        // Clouds passing the sun (R998 (3)): how much sun a window at section z gets now, 1 - cloudDepth .. 1. One slow
        // field of Perlin noise sliding along the hall (cloudSpeed m/s), so the light swells and dims window after
        // window down the hall, as on the lobby's turning rose; the east and the west walls see different clouds.
        float Cloud(Vector3 at, float t)
        {
            float n = Mathf.PerlinNoise(at.z * .035f - t * cloudSpeed * .035f, (at.x > 0f ? 3.7f : 11.2f) + t * .011f);
            return Mathf.Lerp(1f - cloudDepth, 1f, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.25f, .75f, n)));
        }

        // Every frame (LateUpdate): the clouds on each shaft and halo; a shaft's march steps fall off with its distance
        // from the camera (a far beam is small on the screen: 28 near, 18 from 25 m, 10 from 55 m).
        void WindowsTick()
        {
            if (liveShafts.Count == 0 && halos.Count == 0) return;
            var eye = Camera.main;
            var eyeAt = eye != null ? eye.transform.position : Vector3.zero;
            // near the vault: inside it or within 40 m of it (its corridors look in); no game camera (a capture): on
            var near = Area;
            near.Expand(80f);
            bool inside = eye == null || near.Contains(frame.InverseTransformPoint(eyeAt));
            if (inside != shaftsShown)
            {
                shaftsShown = inside;   // out of the vault (another section, its corridor): no shaft is marched at all
                foreach (var s in liveShafts)
                    if (s.box != null) s.box.enabled = inside;
            }
            if (!inside) return;
            float t = Time.time;
            foreach (var (mat, box, at) in liveShafts)
            {
                if (mat == null || box == null) continue;
                mat.SetFloat(IntensityId, Cloud(at, t));
                float d2 = eye != null ? box.bounds.SqrDistance(eyeAt) : 0f;
                mat.SetFloat(StepsId, d2 < 25f * 25f ? marchSteps : d2 < 55f * 55f ? Mathf.Max(8, marchSteps * 2 / 3) : Mathf.Max(8, marchSteps / 3));
            }
            haloBlock ??= new MaterialPropertyBlock();
            foreach (var (quad, at) in halos)
            {
                if (quad == null) continue;
                quad.GetPropertyBlock(haloBlock);
                LitMaterials.SetColor(haloBlock, windowGlass * (windowHalo * (.35f + .65f * Cloud(at, t))));
                quad.SetPropertyBlock(haloBlock);
            }
        }

        // Gold dust motes drifting inside a shaft's box (its middle 60 %), twinkling slowly: one small particle system a
        // shaft, never more than 36 motes, no collision, no lights.
        void Motes(Transform box, float across, float length, int n)
        {
            var mat = moteMaterial ??= GlowMaterial(new Color(1f, .82f, .5f) * 1.1f);
            if (mat == null) return;
            var go = new GameObject("Shaft motes " + (n + 1));
            go.transform.SetParent(rig, false);
            go.transform.SetPositionAndRotation(box.position, box.rotation);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.maxParticles = 36;
            main.startLifetime = new ParticleSystem.MinMaxCurve(6f, 10f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(.02f, .1f);
            main.startSize = new ParticleSystem.MinMaxCurve(.03f, .07f);
            main.prewarm = true;
            var em = ps.emission;
            em.rateOverTime = 4.5f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(across * .35f, across * .35f, length * .8f);
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, .25f), new GradientAlphaKey(.4f, .5f), new GradientAlphaKey(1f, .75f), new GradientAlphaKey(0f, 1f) });
            col.color = new ParticleSystem.MinMaxGradient(g);
            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = .12f;
            noise.frequency = .25f;
            noise.quality = ParticleSystemNoiseQuality.Low;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            ps.Play();
        }

        Material moteMaterial;

        int LightWindows()
        {
            var renderers = new List<MeshRenderer>();
            foreach (var t in GetComponentsInChildren<Transform>(true))
                if (t.name == HallModel) renderers.AddRange(t.GetComponentsInChildren<MeshRenderer>(true));
            if (renderers.Count == 0) return 0;
            var glass = LitMaterials.NewLit(windowGlass * .3f, .2f);
            glass.name = "RV window glass (lit)";
            LitMaterials.SetEmission(glass, windowGlass * windowGlassIntensity);
            made.Add(glass);
            var boxes = new List<Bounds>();
            foreach (var r in renderers)
            {
                var mats = r.sharedMaterials;
                var filter = r.GetComponent<MeshFilter>();
                var mesh = filter != null ? filter.sharedMesh : null;
                Vector3[] at = null;
                bool changed = false;
                for (int i = 0; i < mats.Length; i++)
                {
                    if (mats[i] == null || mats[i].name.Replace(" (Instance)", "").Trim() != DarkGlass) continue;
                    mats[i] = glass;
                    changed = true;
                    if (mesh == null || !mesh.isReadable || i >= mesh.subMeshCount) continue;
                    at ??= SectionPoints(mesh, r.transform);
                    Gather(at, mesh.GetTriangles(i), boxes);
                }
                if (changed) r.sharedMaterials = mats;
            }
            Merge(boxes);
            windowList.Clear();
            foreach (var b in boxes)
            {
                var size = b.size;
                bool side = size.x < size.z;   // a side wall's glass is thin across x, an end wall's across z
                var w = new VaultWindow
                {
                    centre = b.center,
                    inward = side ? new Vector3(-Mathf.Sign(b.center.x), 0f, 0f) : new Vector3(0f, 0f, b.center.z < Area.center.z ? 1f : -1f),
                    width = side ? size.z : size.x,
                    height = size.y,
                };
                if (w.height < 2f || w.width < 1f) continue;   // not a window's pane
                windowList.Add(w);
            }
            if (windowList.Count == 0) return 0;
            var halo = GlowMaterial(windowGlass * windowHalo);
            if (halo != null) halo.SetFloat("_Cull", 0f);
            int n = 0;
            foreach (var w in windowList)
            {
                n++;
                if (halo != null)
                {
                    var q = Quad("Window halo " + n, frame.TransformPoint(w.centre + w.inward * .3f), 1f, halo);
                    q.transform.rotation = frame.rotation * Quaternion.LookRotation(-w.inward, Vector3.up);
                    q.transform.localScale = new Vector3(w.width * 2.1f, w.height * 1.45f, 1f);
                    halos.Add((q.GetComponent<MeshRenderer>(), w.centre));
                }
                if (windowLightIntensity > 0f)
                    PointLight("Window light " + n, w.centre + w.inward * 1.6f, windowLightColor, windowLightRange, windowLightIntensity);
            }
            return windowList.Count;
        }

        // The mesh's points in the section frame.
        Vector3[] SectionPoints(Mesh mesh, Transform t)
        {
            var v = mesh.vertices;
            for (int i = 0; i < v.Length; i++) v[i] = frame.InverseTransformPoint(t.TransformPoint(v[i]));
            return v;
        }

        // Each triangle into the box it touches (within 0.6 m; the nearest windows stand 3.8 m apart), else a new box.
        static void Gather(Vector3[] at, int[] tris, List<Bounds> boxes)
        {
            for (int i = 0; i + 2 < tris.Length; i += 3)
            {
                Vector3 a = at[tris[i]], b = at[tris[i + 1]], c = at[tris[i + 2]];
                var mid = (a + b + c) / 3f;
                int k = boxes.FindIndex(x => { x.Expand(1.2f); return x.Contains(mid); });
                var box = k >= 0 ? boxes[k] : new Bounds(a, Vector3.zero);
                box.Encapsulate(a);
                box.Encapsulate(b);
                box.Encapsulate(c);
                if (k >= 0) boxes[k] = box;
                else boxes.Add(box);
            }
        }

        // Boxes that grew into each other (one pane's triangles met in another order) become one.
        static void Merge(List<Bounds> boxes)
        {
            for (bool again = true; again;)
            {
                again = false;
                for (int i = 0; i < boxes.Count && !again; i++)
                    for (int j = i + 1; j < boxes.Count; j++)
                    {
                        var a = boxes[i];
                        a.Expand(.4f);
                        if (!a.Intersects(boxes[j])) continue;
                        var m = boxes[i];
                        m.Encapsulate(boxes[j]);
                        boxes[i] = m;
                        boxes.RemoveAt(j);
                        again = true;
                        break;
                    }
            }
        }

        // The sunbeams from the windows the sun comes in through (true: handled, even when the sun is too low for any).
        bool WindowShafts()
        {
            if (windowList.Count == 0) return false;
            var dir = Quaternion.Inverse(frame.rotation) * SunDirection();   // section frame
            if (dir.y > -.2f) return true;
            if (marchedShafts && MarchedShafts(dir)) return true;
            var tex = BeamTexture();
            made.Add(tex);
            var mat = LitMaterials.NewAdditiveParticles(tex, shaftColor * shaftStrength);
            if (mat == null) return true;
            mat.SetFloat("_Cull", 0f);
            made.Add(mat);
            foreach (var w in windowList)
            {
                if (Vector3.Dot(w.inward, dir) < .1f) continue;   // the sun is behind the hall on that side
                var top = w.centre + w.inward * .3f;
                var foot = top + dir * ((top.y - 1f) / -dir.y);
                if (w.inward.x != 0f && Mathf.Abs(dir.x) > .05f)
                {
                    // no further than a metre short of the far wall
                    float far = w.inward.x > 0f ? F(R.HallX1) - 1f : F(R.HallX0) + 1f;
                    if (w.inward.x > 0f ? foot.x > far : foot.x < far) foot = top + dir * ((far - top.x) / dir.x);
                }
                var mesh = BeamMesh((foot - top).magnitude, w.width * .9f, w.width * 1.8f);
                made.Add(mesh);
                var go = new GameObject("Window sunbeam");
                go.transform.SetParent(rig, false);
                go.transform.SetPositionAndRotation(frame.TransformPoint(top), frame.rotation);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterial = mat;
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
                beams.Add(go.transform);
                beamTops.Add(top);
                beamAxes.Add((foot - top).normalized);
            }
            return true;
        }

        // R998 (2) (the user: "빛이 바닥까지 깊게 들어왔으면 좋겠어 로비에 있는 빛 처럼"): the lobby's way - per window the sun
        // comes in through, a box round its beam from the window down to the pit's floor (CutY), its air ray-marched by
        // RoyalVault/VaultWindowShafts.shader (the arch and its bars, the sun's shadow map, dust) and the window's barred
        // image laid where the beam meets the floor, a platform or a pawn. False without the shader (the flat beams then).
        bool MarchedShafts(Vector3 dir)
        {
            var shader = Resources.Load<Shader>("RoyalVault/VaultWindowShafts");
            if (shader == null || !shader.isSupported) return false;
            var travel = frame.rotation * dir;   // world
            int n = 0;
            foreach (var w in windowList)
            {
                if (Vector3.Dot(w.inward, dir) < .1f) continue;
                // the beam's length: down to the pit's floor, or a little past the far wall for a side window
                float length = (w.centre.y + w.height * .5f - F(RoyalVaultDressing.CutY)) / -dir.y;
                if (w.inward.x != 0f && Mathf.Abs(dir.x) > .05f)
                {
                    float far = w.inward.x > 0f ? F(R.HallX1) + 1f : F(R.HallX0) - 1f;
                    length = Mathf.Min(length, (far - w.centre.x) / dir.x + w.height);
                }
                float across = Mathf.Sqrt(w.width * w.width + w.height * w.height) + 1.5f;
                var mat = new Material(shader) { name = "Vault window shaft " + (n + 1) };
                made.Add(mat);
                mat.SetColor("_SunColor", marchedColor);
                mat.SetFloat("_Density", marchedDensity);
                mat.SetFloat("_Surface", marchedSurface);
                mat.SetFloat("_Steps", marchSteps);
                mat.SetFloat("_DustSpeed", dustDrift);
                mat.SetVector("_WinCentre", frame.TransformPoint(w.centre));
                mat.SetVector("_WinRight", frame.rotation * Vector3.Cross(Vector3.up, w.inward));
                mat.SetVector("_WinUp", frame.rotation * Vector3.up);
                mat.SetVector("_WinNormal", frame.rotation * w.inward);
                mat.SetVector("_SunDir", travel);
                mat.SetVector("_WinShape", new Vector4(w.width * .5f, w.height, .0094f, .06f));
                var box = GameObject.CreatePrimitive(PrimitiveType.Cube);
                box.name = "Window shaft " + (n + 1);
                Destroy(box.GetComponent<Collider>());
                box.transform.SetParent(rig, false);
                box.transform.SetPositionAndRotation(frame.TransformPoint(w.centre) + travel * (length * .5f - 1f), Quaternion.LookRotation(travel, Vector3.up));
                box.transform.localScale = new Vector3(across, across, length + 2f);
                var r = box.GetComponent<MeshRenderer>();
                r.sharedMaterial = mat;
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
                liveShafts.Add((mat, r, w.centre));
                if (shaftMotes) Motes(box.transform, across, length, n);
                n++;
            }
            marched = n;
            return true;
        }
    }
}
