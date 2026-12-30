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
        Renderer drawn;
        Vector3[] rest, normals, now;
        float[] weight, phase;
        // R1232: what of a vertex's sway never changes (38 cloths took 1.1 ms a frame): how far it goes at a full swell, and
        // its two waves' phases, put together with the clock's by sin(a + b) = sin a cos b + cos a sin b
        Vector3[] out55, outSin, outCos, outSin2, outCos2;

        void Start()
        {
            var f = GetComponent<MeshFilter>();
            if (f == null || f.sharedMesh == null || !f.sharedMesh.isReadable) { enabled = false; return; }
            mesh = f.mesh;
            drawn = GetComponent<Renderer>();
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
            int n = rest.Length;
            out55 = new Vector3[n]; outSin = new Vector3[n]; outCos = new Vector3[n]; outSin2 = new Vector3[n]; outCos2 = new Vector3[n];
            Bounds box = default;
            for (int i = 0; i < n; i++)
            {
                var full = normals[i] * (Reach * weight[i]);
                out55[i] = rest[i] + full * .55f;
                outSin[i] = full * (.35f * Mathf.Cos(phase[i])); outCos[i] = full * (.35f * Mathf.Sin(phase[i]));
                outSin2[i] = full * (.1f * Mathf.Cos(phase[i] * 2.1f)); outCos2[i] = full * (.1f * Mathf.Sin(phase[i] * 2.1f));
                if (i == 0) box = new Bounds(rest[i], Vector3.zero);
                box.Encapsulate(rest[i] + full * .1f); box.Encapsulate(rest[i] + full);   // all it ever sweeps
            }
            mesh.MarkDynamic();
            mesh.bounds = box;
        }

        void LateUpdate()
        {
            if (mesh == null || !SeenNow.Is(drawn)) return;   // a function of the clock: nothing to catch up on
            float t = (float)(ObstacleClock.Now % 3600.0);
            float w = 2f * Mathf.PI / Period;
            float s = Mathf.Sin(t * w), c = Mathf.Cos(t * w), s2 = Mathf.Sin(t * w * 2.3f), c2 = Mathf.Cos(t * w * 2.3f);
            for (int i = 0; i < now.Length; i++)
            {
                ref Vector3 p = ref now[i];
                ref readonly Vector3 m = ref out55[i], a = ref outSin[i], b = ref outCos[i], d = ref outSin2[i], e = ref outCos2[i];
                p.x = m.x + a.x * s + b.x * c + d.x * s2 + e.x * c2;
                p.y = m.y + a.y * s + b.y * c + d.y * s2 + e.y * c2;
                p.z = m.z + a.z * s + b.z * c + d.z * s2 + e.z * c2;
            }
            mesh.SetVertices(now, 0, now.Length, UnityEngine.Rendering.MeshUpdateFlags.DontRecalculateBounds);
        }
    }
}
