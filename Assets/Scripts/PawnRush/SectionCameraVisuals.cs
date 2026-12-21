using System.Collections;
using System.Collections.Generic;
using ChessFight.Game;
using UnityEngine;
using UnityEngine.Rendering;

namespace ChessFight.PawnRush
{
    // R1127 ⑤ (12-21, the user after playing the follow camera's round window: "첨부 이미지처럼 되는 곳이 있고 안되는 곳이
    // 있어 … 컷오프가 되는 기준을 명확히 해야 해"). A section's drawn models, listed for the round window (CameraVisuals):
    // on a dressed map the grey boxes keep the builder's colliders and stop drawing, and a model is laid over each; where a
    // sight line meets such a box, the window asks which models stand there and takes those out of its picture. Every
    // section gets one in Play (PawnRushSection). It lists twice: once the first models are down (FirstAt s), and once
    // the dressing has surely settled (LastAt s - the longest CameraShells waits); the second time only what is new. A few
    // hundred a frame.
    //
    // Listed: the meshes drawn (MeshRenderer, SkinnedMeshRenderer: enabled, not shadows only), opaque. Not listed: a
    // renderer with an enabled collider of its own (a grey box still drawn: the line meets it itself), and effects, fire,
    // water, glass and light (by name, from the model up to the section) - what the window would never need to take out.
    // A model that moves (rigged, animated, a body, a part the camera passes through) has its box read again each frame
    // it is asked about.
    public sealed class SectionCameraVisuals : MonoBehaviour
    {
        const float FirstAt = 2f, LastAt = 12f;
        const int PerFrame = 400;
        static readonly HashSet<string> Skip = new HashSet<string>
        {
            "fx", "vfx", "fire", "fires", "ember", "embers", "flame", "flames", "smoke", "steam", "spark", "sparks", "water",
            "glass", "light", "lights", "glow", "particle", "particles", "strand", "strands", "decal", "decals",
        };
        static readonly char[] Split = { ' ', '_', '-', '/', '(', ')', '.', '\'' };

        readonly HashSet<Renderer> listed = new HashSet<Renderer>();
        // per pass: whether a transform (and those above it, up to the section) is skipped by name (1) or moves (2)
        readonly Dictionary<Transform, int> flags = new Dictionary<Transform, int>();

        public int Listed => listed.Count;

        IEnumerator Start()
        {
            if (!Application.isPlaying) yield break;
            float since = Time.unscaledTime;
            foreach (float at in new[] { FirstAt, LastAt })
            {
                while (Time.unscaledTime - since < at) yield return null;
                flags.Clear();
                var all = GetComponentsInChildren<Renderer>(false);
                for (int i = 0; i < all.Length; i++)
                {
                    if (i > 0 && i % PerFrame == 0) yield return null;
                    var r = all[i];
                    if (r == null || listed.Contains(r) || !Take(r)) continue;
                    int f = Flags(r.transform);
                    if ((f & 1) != 0) continue;
                    listed.Add(r);
                    CameraVisuals.Add(r, r is SkinnedMeshRenderer || (f & 2) != 0, this);
                }
            }
            flags.Clear();
        }

        void OnDestroy() => CameraVisuals.Remove(this);

        static bool Take(Renderer r)
        {
            if (!(r is MeshRenderer || r is SkinnedMeshRenderer) || !r.enabled || r.forceRenderingOff
                || r.shadowCastingMode == ShadowCastingMode.ShadowsOnly) return false;
            if (r.TryGetComponent(out Collider own) && own.enabled && !own.isTrigger) return false;
            foreach (var m in r.sharedMaterials)
                if (m != null && m.renderQueue >= 2900) return false;
            return true;
        }

        int Flags(Transform t)
        {
            if (t == null || t == transform) return 0;
            if (flags.TryGetValue(t, out int f)) return f;
            f = Flags(t.parent);
            if (Named(t.name)) f |= 1;
            if (t.TryGetComponent(out Animator _) || t.TryGetComponent(out Animation _) || t.TryGetComponent(out Rigidbody _)
                || t.TryGetComponent(out CameraSeeThrough _)) f |= 2;
            flags[t] = f;
            return f;
        }

        static bool Named(string name)
        {
            foreach (var word in name.ToLowerInvariant().Split(Split, System.StringSplitOptions.RemoveEmptyEntries))
                if (Skip.Contains(word)) return true;
            return false;
        }
    }
}
