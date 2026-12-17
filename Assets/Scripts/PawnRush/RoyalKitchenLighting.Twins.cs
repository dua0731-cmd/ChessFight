using System;
using System.Collections.Generic;
using ChessFight.Game;
using UnityEngine;

namespace ChessFight.PawnRush
{
    // R1097 kitchen light (12-17): the hung models' materials drawn with the kitchen's own light. Each URP Lit material on a
    // renderer under a " (model)" pivot gets one twin (a copy with the shader swapped: the same properties, textures,
    // keywords and queue, the same NAME - the FX finds the cleavers' steel by "Blade", the roasts' basting by "RK_Roast"),
    // shared by every renderer that used it, so batching stays as it was. Looked at again now and then (every .5 s for the
    // first 10 s, then every 3 s): the far LODs come a frame or two late, rollers copy their device's materials, and the
    // gallery's warning look puts back what it found when a warning ends. Its "(warning)" copies of a twin are already on
    // the kitchen shader (its _EMISSION glow works there too); copies of an original are left alone. Transparent and
    // cut-out materials, and anything not URP Lit, keep their own shader.
    public sealed partial class RoyalKitchenLighting
    {
        Shader kitchenLit, urpLit;
        readonly Dictionary<Material, Material> twinOf = new Dictionary<Material, Material>();
        readonly Dictionary<Material, Material> originalOf = new Dictionary<Material, Material>();
        readonly List<Renderer> models = new List<Renderer>();
        readonly HashSet<Renderer> known = new HashSet<Renderer>();
        readonly List<Renderer> found = new List<Renderer>();
        readonly List<Material> slots = new List<Material>();
        float nextSweep;
        int sweeps;

        /// <summary>Materials drawn with the kitchen's light, and the model renderers they are on.</summary>
        public int Twinned => twinOf.Count;
        public int ModelRenderers => models.Count;

        string Twins()
        {
            kitchenLit = Resources.Load<Shader>(ShaderPath);
            if (kitchenLit == null) kitchenLit = Shader.Find(ShaderName);
            urpLit = LitMaterials.Lit;
            if (kitchenLit == null || !kitchenLit.isSupported || urpLit == null)
            {
                kitchenLit = null;
                Debug.LogWarning("[왕궁 주방 조명] 주방 셰이더(" + ShaderName + ")를 못 써서 모델은 URP Lit 그대로 - 장소 조명/색 보정만 적용");
                return " · 모델 재질은 URP Lit 그대로(셰이더 없음)";
            }
            Sweep(true);
            return " · 모델 재질 " + twinOf.Count + "개 (렌더러 " + models.Count + "개)를 주방 셰이더로";
        }

        void Sweep(bool now)
        {
            if (kitchenLit == null || !isActiveAndEnabled) return;
            if (!now && Time.unscaledTime < nextSweep) return;
            nextSweep = Time.unscaledTime + (sweeps < 20 ? .5f : 3f);
            sweeps++;
            GetComponentsInChildren(true, found);
            foreach (var r in found)
                if (known.Add(r) && OnModel(r)) models.Add(r);
            for (int i = models.Count - 1; i >= 0; i--)
            {
                var r = models[i];
                if (r == null) { models.RemoveAt(i); continue; }
                r.GetSharedMaterials(slots);
                bool changed = false;
                for (int k = 0; k < slots.Count; k++)
                {
                    var twin = TwinFor(slots[k]);
                    if (twin == null || twin == slots[k]) continue;
                    slots[k] = twin;
                    changed = true;
                }
                if (changed) r.sharedMaterials = slots.ToArray();
            }
        }

        // A mesh or skinned renderer under a hung model's pivot ("<fbx> (model)", RoyalKitchenDressing.IsModel).
        bool OnModel(Renderer r)
        {
            if (!(r is MeshRenderer) && !(r is SkinnedMeshRenderer)) return false;
            for (var t = r.transform; t != null && t != transform; t = t.parent)
                if (t.name.EndsWith(" (model)", StringComparison.Ordinal)) return true;
            return false;
        }

        Material TwinFor(Material m)
        {
            if (m == null) return null;
            if (originalOf.ContainsKey(m)) return m;
            if (twinOf.TryGetValue(m, out var twin)) return twin;
            if (m.shader != urpLit || m.name.Contains("(warning)")) return null;
            if (m.HasProperty("_Surface") && m.GetFloat("_Surface") > .5f) return null;   // transparent
            if (m.IsKeywordEnabled("_ALPHATEST_ON")) return null;                         // cut out
            twin = new Material(m) { name = m.name, hideFlags = HideFlags.DontSave };
            twin.shader = kitchenLit;
            foreach (var keyword in m.shaderKeywords) twin.EnableKeyword(keyword);
            twin.renderQueue = m.renderQueue;
            twinOf[m] = twin;
            originalOf[twin] = m;
            return twin;
        }

        // The models' own materials back (switched off, or the kitchen going away).
        void Restore()
        {
            foreach (var r in models)
            {
                if (r == null) continue;
                r.GetSharedMaterials(slots);
                bool changed = false;
                for (int k = 0; k < slots.Count; k++)
                    if (slots[k] != null && originalOf.TryGetValue(slots[k], out var original))
                    {
                        slots[k] = original;
                        changed = true;
                    }
                if (changed) r.sharedMaterials = slots.ToArray();
            }
        }

        void DestroyTwins()
        {
            foreach (var twin in originalOf.Keys) if (twin != null) Destroy(twin);
            originalOf.Clear();
            twinOf.Clear();
        }
    }
}
