using System.Collections.Generic;
using System.Globalization;
using ChessFight.Game;
using UnityEngine;

namespace ChessFight.PawnRush.Editor
{
    // GfxShots' keys for what a map's own look is made of, to take one thing from a map or give it to another and compare (JY
    // 2026-12-25, the rook rampart open on the screen: "이거 그래픽이 갑자기 왜 이렇게 좋아졌어?"):
    //   fill=1     the rampart's second light, without shadows and from where the runner comes (RookRampartLight), on any map;
    //              on the rampart itself its own at this strength (fill=0: without it)
    //   gloss=.13  every surface that is no metal at this smoothness
    //   bump=0     the normal maps at this strength (0: none)
    // The section wears copies of its materials for these pictures and gets its own back (Done): nothing of the project changes.
    internal static class GfxTrials
    {
        const float Metal = .3f;   // a surface over this keeps its gloss

        static readonly Dictionary<Renderer, Material[]> own = new Dictionary<Renderer, Material[]>();
        static readonly Dictionary<Material, Material> copies = new Dictionary<Material, Material>();
        static RookRampartLight rampart;
        static float rampartStrength;
        static Light lamp;

        /// <summary>One look's keys on this section; a key not given leaves the section as the game made it.</summary>
        public static void Set(GameObject section, Dictionary<string, string> look)
        {
            Fill(section, Number(look, "fill"));
            float? gloss = Number(look, "gloss"), bump = Number(look, "bump");
            if (gloss == null && bump == null)
            {
                Undress();
                return;
            }
            foreach (var r in section.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (!own.TryGetValue(r, out var was)) own[r] = was = r.sharedMaterials;
                var worn = new Material[was.Length];
                for (int i = 0; i < was.Length; i++) worn[i] = Copy(was[i], gloss, bump);
                r.sharedMaterials = worn;
            }
        }

        /// <summary>The section as it was, before it goes.</summary>
        public static void Done()
        {
            Undress();
            own.Clear();
            foreach (var copy in copies.Values)
                if (copy != null) Object.Destroy(copy);
            copies.Clear();
            if (rampart != null) rampart.strength = rampartStrength;
            rampart = null;
            if (lamp != null) Object.Destroy(lamp.gameObject);
            lamp = null;
        }

        static float? Number(Dictionary<string, string> look, string key) =>
            look.TryGetValue(key, out var text) && float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var v) ? v : (float?)null;

        static void Undress()
        {
            foreach (var pair in own)
                if (pair.Key != null) pair.Key.sharedMaterials = pair.Value;
        }

        static Material Copy(Material m, float? gloss, float? bump)
        {
            // Water, flames, decals and the like have no such numbers and stay as they are.
            if (m == null || !m.HasProperty("_Smoothness") || !m.HasProperty("_BaseMap")) return m;
            if (copies.TryGetValue(m, out var copy) && copy != null) copy.CopyPropertiesFromMaterial(m);
            else copies[m] = copy = new Material(m) { name = m.name + " (trial)" };
            const string glossMap = "_METALLICSPECGLOSSMAP";
            bool mapped = m.IsKeywordEnabled(glossMap);
            if (gloss is float g && (mapped || !m.HasProperty("_Metallic") || m.GetFloat("_Metallic") < Metal))
            {
                if (mapped)
                {
                    copy.DisableKeyword(glossMap);
                    copy.SetFloat("_Metallic", 0f);
                }
                copy.SetFloat("_Smoothness", g);
            }
            if (bump is float b && m.HasProperty("_BumpScale"))
            {
                copy.SetFloat("_BumpScale", b);
                if (b <= 0f) copy.DisableKeyword("_NORMALMAP");
            }
            return copy;
        }

        static void Fill(GameObject section, float? strength)
        {
            var light = section.GetComponentInChildren<RookRampartLight>(true);
            if (light != null)
            {
                if (rampart != light)
                {
                    rampart = light;
                    rampartStrength = light.strength;
                }
                light.strength = strength ?? rampartStrength;
                return;
            }
            float now = strength ?? 0f;
            if (now <= 0f)
            {
                if (lamp != null) lamp.enabled = false;
                return;
            }
            if (lamp == null)
            {
                // The rampart's own numbers (read off a light of its kind that never starts), in this section's frame: every
                // section runs along its z, as the rampart does.
                var numbers = new GameObject("Rampart fill's numbers").AddComponent<RookRampartLight>();
                numbers.enabled = false;
                lamp = new GameObject("Fill (GfxTrials)").AddComponent<Light>();
                lamp.transform.SetParent(section.transform, false);
                lamp.transform.localRotation = Quaternion.LookRotation(-numbers.from.normalized);
                lamp.type = LightType.Directional;
                lamp.shadows = LightShadows.None;
                lamp.color = numbers.fill.gamma;
                ZoneLight.Own(lamp);   // never taken for the round's sun
                Object.Destroy(numbers.gameObject);
            }
            lamp.intensity = now;
            lamp.enabled = true;
        }
    }
}
