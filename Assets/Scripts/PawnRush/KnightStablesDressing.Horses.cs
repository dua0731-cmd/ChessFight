using System;
using System.Collections.Generic;
using UnityEngine;

namespace ChessFight.PawnRush
{
    // R1072 12-17 (the user: "다음은 입구 말과 안장말이야 시간 타이밍은 바꿔도 좋으니 애니메이션에 최적화스러운 움직임을 넣어줘"):
    // the aisle's horses (Z1_A04) and the bridge's saddled horses (Z3_A01) are laid with bones. Each still model as placed stays
    // under its root, switched off (it was what the grey box was covered by and what the riders followed); its rigged twin
    // (<asset>_rigged, ks_r1072_horse_rig.py) takes its place with KnightStablesHorse:
    //   - a lunging horse goes with its root under the neck's mover (AttachLungers) and StallNeck plays its clips;
    //   - a saddled horse goes under its bucking knight's figure (the body BuckingKnights lifts about the front hooves) and
    //     BuckingKnights plays its clips; the grey knight's ears stop drawing for good - the horse's own ears go red;
    //   - the other aisle horses stand in their idle loops.
    // Times and knocks are the devices'. 12-17 5th (the user: "말 판정 맞춰주고" · "판정 제대로맞춰"): the lunging and the saddled
    // horses take colliders of their own (<asset>_hitbox.json, KnightStablesHorse.Solidify) in place of the grey neck's and
    // the grey knight's body; the horses that only stand have none (behind their half-doors, as before).
    public sealed partial class KnightStablesDressing
    {
        // Off: the still horse models (a switch for comparing).
        public static bool RiggedHorses = true;

        const string CalmHorse = "Z1/Z1_A04_calm_horse", SaddledHorse = "Z3/Z3_A01_saddled_horse";
        readonly HashSet<Transform> riggedRoots = new HashSet<Transform>();

        public int RiggedHorseCount => riggedRoots.Count;

        // R1072 12-18 (the user: "말 도델링 깨진 부분 깔끔하게 다듬어"): a rigged skin rebuilt clean from the raw high model has its
        // own UVs and texture set beside the still model's (<asset>_rigged_BaseColor / _Normal / _MetallicSmoothness); the still
        // model and its LOD keep theirs (Library skips the _rigged_ set). Null: no such set (the rigged skin shares the still's).
        const string RiggedSet = "_rigged_";

        Material RiggedLibrary(string key)
        {
            string cacheKey = key + RiggedSet;
            if (materials.TryGetValue(cacheKey, out var m)) return m;
            Texture2D albedo = null, normal = null, ms = null;
            foreach (var t in Resources.LoadAll<Texture2D>(Dir(key)))
            {
                if (!t.name.Contains(RiggedSet)) continue;
                if (t.name.EndsWith("_BaseColor", StringComparison.Ordinal)) albedo = t;
                else if (t.name.EndsWith("_Normal", StringComparison.Ordinal)) normal = t;
                else if (t.name.EndsWith("_MetallicSmoothness", StringComparison.Ordinal)) ms = t;
            }
            var shader = albedo != null ? Shader.Find("Universal Render Pipeline/Lit") : null;
            if (shader == null) return materials[cacheKey] = null;
            m = new Material(shader) { name = "KS_" + key.Substring(key.LastIndexOf('/') + 1) + "_rigged", enableInstancing = true };
            m.SetTexture("_BaseMap", albedo);
            m.SetColor("_BaseColor", Color.white);
            if (normal != null) { m.SetTexture("_BumpMap", normal); m.EnableKeyword("_NORMALMAP"); }
            if (ms != null) { m.SetTexture("_MetallicGlossMap", ms); m.EnableKeyword("_METALLICSPECGLOSSMAP"); m.SetFloat("_Smoothness", 1f); }
            else m.SetFloat("_Smoothness", .3f);
            return materials[cacheKey] = m;
        }

        int RigHorses(List<(string key, Transform root)> placed)
        {
            if (!RiggedHorses) return 0;
            var bucking = GetComponentInChildren<BuckingKnights>(true);
            foreach (var (key, root) in placed)
            {
                if (root == null || (key != CalmHorse && key != SaddledHorse)) continue;
                string asset = key.Substring(key.LastIndexOf('/') + 1);
                var prefab = Resources.Load<GameObject>(ModelFolder + key + "/" + asset + "_rigged");
                var still = root.Find(asset);
                if (prefab == null || still == null) continue;
                var go = Instantiate(prefab, root, false);
                go.name = asset + " (rigged)";
                foreach (var col in go.GetComponentsInChildren<Collider>(true))
                    if (Application.isPlaying) Destroy(col); else DestroyImmediate(col);
                var mat = RiggedLibrary(key) ?? Library(key);
                var own = Pictures(key);
                // the saddled horse's ears are their own material slot (z3_split_horse.py; ks_r1072_horse_rig.py keeps it)
                int earSlot = -1;
                foreach (var r in go.GetComponentsInChildren<Renderer>(true))
                {
                    if (earSlot < 0) earSlot = Array.FindIndex(r.sharedMaterials, m => m != null && m.name.IndexOf("ear", StringComparison.OrdinalIgnoreCase) >= 0);
                    var mats = r.sharedMaterials;
                    for (int i = 0; i < mats.Length; i++) mats[i] = Slot(own, mats[i]) ?? mat ?? mats[i];
                    r.sharedMaterials = mats;
                    if (still.GetComponentInChildren<Renderer>(true) is Renderer sr)
                    {
                        r.shadowCastingMode = sr.shadowCastingMode;
                        r.receiveShadows = sr.receiveShadows;
                    }
                }
                // its middle, from its own skin as bound (the still split horse's ears piece sits 2 m off, z3_r1072_lite.py)
                var skinned = go.GetComponentInChildren<SkinnedMeshRenderer>(true);
                var middle = skinned != null && skinned.sharedMesh != null ? skinned.transform.TransformPoint(skinned.sharedMesh.bounds.center) : root.position;
                riders.RemoveAll(r => r.part != null && r.part.IsChildOf(still));   // it is not drawn any more
                still.gameObject.SetActive(false);
                var horse = go.AddComponent<KnightStablesHorse>();
                var hitbox = Resources.Load<TextAsset>(ModelFolder + key + "/" + asset + "_hitbox");
                if (key == CalmHorse && lungers.ContainsKey(root))
                {
                    if (hitbox == null || horse.Solidify(hitbox.text, true) == 0) Debug.LogWarning("[나이트 마구간 입히기] 입구 말 " + root.name + ": 판정 없음 (" + asset + "_hitbox)");
                }
                if (key == SaddledHorse && bucking != null)
                {
                    int k = bucking.Nearest(middle);
                    if (k >= 0 && bucking.HasHorse(k)) Debug.LogWarning("[나이트 마구간 입히기] 안장말 " + root.name + ": 출정 나이트 " + k + "에 이미 말이 있음");
                    if (k >= 0 && !bucking.HasHorse(k))
                    {
                        if (hitbox == null || horse.Solidify(hitbox.text, false) == 0) Debug.LogWarning("[나이트 마구간 입히기] 안장말 " + root.name + ": 판정 없음 (" + asset + "_hitbox)");
                        root.SetParent(bucking.Figure(k), true);   // lifted with the knight's body
                        horse.Driven = true;
                        bucking.UseHorse(k, horse, earSlot);
                    }
                    else Debug.LogWarning("[나이트 마구간 입히기] 안장말 " + root.name + ": 가까운 출정 나이트 없음 - 서 있기만 함");
                }
                riggedRoots.Add(root);
            }
            return riggedRoots.Count;
        }

        // The grey bucking knights' ears (their warning colour once upset) stop drawing for good: the horse's own ears turn
        // red instead (BuckingKnights.UseHorse). Their renderers stay; BuckingKnights still swaps their material.
        void QuietEars()
        {
            if (!RiggedHorses || riggedRoots.Count == 0) return;
            watched.RemoveAll(h => h.renderer != null && h.renderer.name.Equals("KS bucking knight ears", StringComparison.Ordinal));
            var bucking = GetComponentInChildren<BuckingKnights>(true);
            if (bucking == null) return;
            for (int k = 0; k < bucking.Rows * 2; k++)
                if (bucking.HasHorse(k) && bucking.Ear(k) != null) bucking.Ear(k).forceRenderingOff = true;
        }
    }
}
