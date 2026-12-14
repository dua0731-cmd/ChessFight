using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// R1052: what the match warm-ups behind a loading screen share (SwordFightPrewarm, PawnRushPrewarm). A Direct3D 12
    /// player makes a shader's pipeline the first time it draws it in a state and with a mesh's vertex layout, so each
    /// material is drawn once on meshes of the kinds it is drawn on in play: the pairs (each pair once), stand-in
    /// particles of the effects' own render modes, the faint spot light with a cookie. What is made here lives a frame or
    /// a few and is destroyed by the warm-up that made it; nothing is left for a player to see.
    /// </summary>
    internal sealed class WarmupDraws
    {
        readonly List<(Material mat, Mesh mesh)> draws = new List<(Material, Mesh)>();
        readonly HashSet<long> pairs = new HashSet<long>();

        /// <summary>The pairs so far.</summary>
        public int Count => draws.Count;

        /// <summary>A material to draw on a mesh (a pair given twice is drawn once).</summary>
        public void Add(Material mat, Mesh mesh)
        {
            if (mat == null || mesh == null) return;
            long pair = ((long)mat.GetInstanceID() << 32) ^ (uint)mesh.GetInstanceID();
            if (pairs.Add(pair)) draws.Add((mat, mesh));
        }

        /// <summary>How many materials the pairs hold between them.</summary>
        public int Materials()
        {
            var seen = new HashSet<Material>();
            foreach (var (mat, _) in draws)
                if (mat != null) seen.Add(mat);
            return seen.Count;
        }

        public void Clear()
        {
            draws.Clear();
            pairs.Clear();
        }

        /// <summary>Every pair once this frame, about 1.5 m across at most, <paramref name="ahead"/> metres in front of the
        /// camera: an opaque one casting and taking shadows as the effects' solid objects do, a see-through one neither.</summary>
        public void Draw(Camera cam, float ahead, Action<string, Exception> fail)
        {
            if (cam == null) return;
            var view = cam.transform;
            Vector3 at = view.position + view.forward * ahead;
            var rotation = view.rotation;
            int layer = LayerSeenBy(cam);
            foreach (var (mat, mesh) in draws)
            {
                if (mat == null || mesh == null) continue;
                try
                {
                    var bounds = mesh.bounds;
                    float scale = Mathf.Min(1f, 1.5f / Mathf.Max(bounds.extents.magnitude, .01f));
                    var matrix = Matrix4x4.TRS(at - rotation * (bounds.center * scale), rotation, Vector3.one * scale);
                    bool solid = mat.renderQueue < (int)RenderQueue.GeometryLast;
                    var settings = new RenderParams(mat)
                    {
                        camera = cam,
                        layer = layer,
                        shadowCastingMode = solid ? ShadowCastingMode.On : ShadowCastingMode.Off,
                        receiveShadows = solid,
                    };
                    for (int i = 0; i < mesh.subMeshCount; i++) Graphics.RenderMesh(settings, mesh, i, matrix);
                }
                catch (Exception e) { fail?.Invoke("그리기 " + mat.name, e); }
            }
        }

        /// <summary>The effects' own layer (Default) if the camera draws it, else the first it does.</summary>
        public static int LayerSeenBy(Camera cam)
        {
            int mask = cam.cullingMask;
            if ((mask & 1) != 0) return 0;
            for (int i = 1; i < 32; i++)
                if ((mask & (1 << i)) != 0) return i;
            return 0;
        }

        /// <summary><paramref name="holder"/> <paramref name="ahead"/> metres in front of the camera, turned as it is (put
        /// there again each frame: a loading tour may move the camera between frames).</summary>
        public static void Follow(Transform holder, Camera cam, float ahead)
        {
            if (holder == null || cam == null) return;
            var view = cam.transform;
            holder.SetPositionAndRotation(view.position + view.forward * ahead, view.rotation);
        }

        /// <summary>One particle of each look under <paramref name="holder"/>, moving with it: a particle system of that
        /// material and render mode (a billboard, or stretched along its way) with the default vertex streams, as the
        /// effects' own emitters have - their pipelines made without touching those emitters. Returns how many.</summary>
        public static int Particles(Transform holder, List<(Material mat, bool stretch)> looks)
        {
            if (holder == null || looks == null) return 0;
            int made = 0;
            foreach (var (mat, stretch) in looks)
            {
                if (mat == null) continue;
                var go = new GameObject("Warm-up particle");
                go.transform.SetParent(holder, false);
                go.transform.localPosition = new Vector3((made % 4 - 1.5f) * 0.5f, -0.4f, 0f);
                var ps = go.AddComponent<ParticleSystem>();
                ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                var main = ps.main;
                main.playOnAwake = false;
                main.loop = false;
                main.duration = 1f;
                main.simulationSpace = ParticleSystemSimulationSpace.Local;
                main.startSpeed = 0f;
                main.maxParticles = 4;
                var emission = ps.emission;
                emission.enabled = false;
                var shape = ps.shape;
                shape.enabled = false;
                var renderer = go.GetComponent<ParticleSystemRenderer>();
                renderer.sharedMaterial = mat;
                renderer.renderMode = stretch ? ParticleSystemRenderMode.Stretch : ParticleSystemRenderMode.Billboard;
                renderer.velocityScale = stretch ? 0.035f : 0f;
                renderer.lengthScale = stretch ? 1.6f : 1f;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                ps.Play();
                ps.Emit(new ParticleSystem.EmitParams
                {
                    position = Vector3.zero,
                    velocity = stretch ? Vector3.right * 2f : Vector3.zero,
                    startSize = 0.4f,
                    startLifetime = 10f,
                    startColor = Color.white,
                    applyShapeToPosition = false,
                }, 1);
                made++;
            }
            return made;
        }

        /// <summary>A faint, wide spot light with <paramref name="cookie"/> from the camera along its view, no shadows: while it
        /// is seen, URP turns its light cookies on for the frame (_LIGHT_COOKIES), as an ultimate's stage lights do, so every
        /// lit shader drawn is made in that variant too. Its maker destroys its object.</summary>
        public static Light CookieLight(Camera cam, Texture cookie)
        {
            if (cam == null || cookie == null) return null;
            var go = new GameObject("Warm-up cookie light");
            go.transform.SetPositionAndRotation(cam.transform.position, cam.transform.rotation);
            var light = go.AddComponent<Light>();
            light.type = LightType.Spot;
            light.range = 40f;
            light.spotAngle = 150f;
            light.innerSpotAngle = 120f;
            light.intensity = 0.05f;
            light.color = Color.white;
            light.shadows = LightShadows.None;
            light.renderMode = LightRenderMode.ForcePixel;
            light.cookie = cookie;
            return light;
        }

        /// <summary>A plain white 16 x 16 cookie (the variant is the same whatever the cookie), for its maker to destroy.</summary>
        public static Texture2D PlainCookie()
        {
            var plain = new Texture2D(16, 16, TextureFormat.RGBA32, false)
            {
                name = "Warm-up cookie", wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave,
            };
            var px = new Color32[16 * 16];
            for (int i = 0; i < px.Length; i++) px[i] = new Color32(255, 255, 255, 255);
            plain.SetPixels32(px);
            plain.Apply(false, false);
            return plain;
        }

        /// <summary>Destroys each of <paramref name="made"/> (stand-in materials, meshes, textures) and empties it.</summary>
        public static void DestroyAll(List<Object> made)
        {
            if (made == null) return;
            foreach (var o in made)
                if (o != null) Object.Destroy(o);
            made.Clear();
        }
    }
}
