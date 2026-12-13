using System.Collections.Generic;
using ChessFight.Gameplay;
using UnityEngine;

namespace ChessFight.PawnRush
{
    // Zone 1's banner cloths (12-13, R1072 Z1; the user "깃발 코덱스에 요청해서 모델링", zone 2's Codex banner
    // Docs/.../KnightStablesAssets/Flags/Z_FLAG_1_wall_banner.png): r1095/b15_aisle_banners.py models the two at the stall
    // aisle's ends - Z1_B15_banner_cloth (the cloths, a fine panel each) and Z1_B15_banner_pole. Here:
    //   - the builder's banner pieces there ("KS banner", "… foot", "… crown", "… pole": the dressing's Banner() rule keeps
    //     every one uncovered) stop drawing;
    //   - the cloth sways: each vertex out along its own normal (away from the wall), more the lower it hangs, a slow swell and
    //     a quicker ripple running down, on the obstacle clock (the same on every PC). Nothing baked; a picture only.
    public static class KnightStablesCloth
    {
        public const string ClothModel = "Z1_B15_banner_cloth";
        // The builder's banners these models stand for (KnightStablesBuilder.Sheet ①, the section frame): their centres.
        static readonly Vector3[] Replaced =
        {
            new Vector3(KnightStablesBuilder.AisleEndX - .03f, 4.4f, (KnightStablesBuilder.AisleZ0 + KnightStablesBuilder.AisleZ1) * .5f),
            new Vector3(KnightStablesBuilder.BarX0 + KnightStablesBuilder.Wall + .03f, 4.4f, (KnightStablesBuilder.AisleZ0 + KnightStablesBuilder.AisleZ1) * .5f),
        };

        public static void Make(Transform content)
        {
            if (content == null) return;
            var model = Find(content, ClothModel + " (model)");
            if (model == null) return;   // no model yet: the builder's banners stay
            int off = 0;
            foreach (var r in content.GetComponentsInChildren<Renderer>(true))
            {
                if (!r.name.StartsWith("KS banner", System.StringComparison.Ordinal)) continue;
                var at = content.InverseTransformPoint(r.transform.position);
                foreach (var c in Replaced)
                    if ((at - c).sqrMagnitude < 1.7f * 1.7f) { r.forceRenderingOff = true; off++; break; }
            }
            foreach (var f in model.GetComponentsInChildren<MeshFilter>(true))
                if (f.GetComponent<KnightStablesSway>() == null) f.gameObject.AddComponent<KnightStablesSway>();
            Debug.Log("[나이트 마구간 입히기] 구역 1 깃발 천 모델 · 빌더 깃발 조각 " + off + "개 끔");
        }

        static Transform Find(Transform t, string name)
        {
            if (t.name == name) return t;
            for (int i = 0; i < t.childCount; i++)
            {
                var f = Find(t.GetChild(i), name);
                if (f != null) return f;
            }
            return null;
        }
    }

    // A hanging cloth's sway (Play only): every vertex moves along its rest normal by an amount that grows with how far below
    // the cloth's top it hangs (world height), its phase from where it hangs, so two cloths never move together.
    public sealed class KnightStablesSway : MonoBehaviour
    {
        public float Reach = .07f;      // metres out at the very bottom
        public float Period = 3.1f;     // the slow swell (s)

        Mesh mesh;
        Vector3[] rest, normals, now;
        float[] weight, phase;

        void Start()
        {
            var f = GetComponent<MeshFilter>();
            if (f == null || f.sharedMesh == null || !f.sharedMesh.isReadable) { enabled = false; return; }
            mesh = f.mesh;
            rest = mesh.vertices;
            normals = mesh.normals;
            if (normals == null || normals.Length != rest.Length) { mesh.RecalculateNormals(); normals = mesh.normals; }
            now = new Vector3[rest.Length];
            weight = new float[rest.Length];
            phase = new float[rest.Length];
            // each cloth's top: the highest vertex within 2.5 m sideways (the two banners are 43 m apart)
            var world = new Vector3[rest.Length];
            for (int i = 0; i < rest.Length; i++) world[i] = transform.TransformPoint(rest[i]);
            for (int i = 0; i < rest.Length; i++)
            {
                float top = world[i].y, bottom = world[i].y;
                for (int j = 0; j < rest.Length; j++)
                {
                    float dx = world[j].x - world[i].x, dz = world[j].z - world[i].z;
                    if (dx * dx + dz * dz > 6.25f) continue;
                    top = Mathf.Max(top, world[j].y);
                    bottom = Mathf.Min(bottom, world[j].y);
                }
                float k = Mathf.Clamp01((top - world[i].y) / Mathf.Max(top - bottom, .01f));
                weight[i] = Mathf.Pow(k, 1.5f);
                phase[i] = world[i].x * .37f + world[i].z * .23f + k * 1.6f;
            }
        }

        void LateUpdate()
        {
            if (mesh == null) return;
            float t = (float)(ObstacleClock.Now % 3600.0);
            float w = 2f * Mathf.PI / Period;
            for (int i = 0; i < rest.Length; i++)
            {
                float s = .55f + .35f * Mathf.Sin(t * w + phase[i]) + .1f * Mathf.Sin(t * w * 2.3f + phase[i] * 2.1f);
                now[i] = rest[i] + normals[i] * (Reach * weight[i] * s);
            }
            mesh.vertices = now;
            mesh.RecalculateBounds();
        }
    }
}
