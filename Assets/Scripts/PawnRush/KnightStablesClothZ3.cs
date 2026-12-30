using System.Collections.Generic;
using ChessFight.Gameplay;
using UnityEngine;

namespace ChessFight.PawnRush
{
    // Zone 3's banners and pennants (12-13, R1072 Z3; the user "깃발 코덱스에 요청해서 모델링", zone 2's Codex pictures
    // Docs/.../KnightStablesAssets/Flags/): ArtSource/PawnRush/KnightStables/Rules/Z3/z3_r1072_flags.py models them -
    // Z3_B20_banner_<lining|wall|gate|tower> (a cloth panel + a gold rod, placed on the builder's banner centres by
    // ks_dressing.json) and Z3_B22_pennant (a two-sided cloth on its own thin pole, on each gatehouse tower's spire). Here:
    //   - the builder's banner pieces where a banner model hangs ("KS banner", "… foot", "… crown", "… pole": the dressing's
    //     Banner() rule keeps every one uncovered) stop drawing, as zone 1's KnightStablesCloth does for its two;
    //   - a banner cloth sways (KnightStablesSway, zone 1's: along its normals, more the lower it hangs); a pennant flutters
    //     (KnightStablesFlutter: across its face, more the further from the pole, a wave running out to the tip). Both on
    //     the obstacle clock (the same on every PC); nothing baked, a picture only.
    public static class KnightStablesClothZ3
    {
        const string Banner = "Z3_B20_banner_", Pennant = "Z3_B22_pennant";

        public static void Make(Transform content)
        {
            if (content == null) return;
            var hangs = new List<Bounds>();
            int cloths = 0;
            foreach (var f in content.GetComponentsInChildren<MeshFilter>(true))
            {
                var root = Root(f.transform, content);
                if (root == null) continue;
                bool banner = root.name.StartsWith(Banner, System.StringComparison.Ordinal);
                bool pennant = root.name.StartsWith(Pennant, System.StringComparison.Ordinal);
                if (!banner && !pennant) continue;
                if (banner)
                {
                    var r = f.GetComponent<Renderer>();
                    if (r != null) hangs.Add(r.bounds);
                }
                if (!f.name.EndsWith("_cloth", System.StringComparison.Ordinal)) continue;
                if (banner && f.GetComponent<KnightStablesSway>() == null) f.gameObject.AddComponent<KnightStablesSway>();
                if (pennant && f.GetComponent<KnightStablesFlutter>() == null) f.gameObject.AddComponent<KnightStablesFlutter>();
                cloths++;
            }
            if (cloths == 0) return;   // no models yet: the builder's banners stay
            int off = 0;
            foreach (var r in content.GetComponentsInChildren<Renderer>(true))
            {
                if (!r.name.StartsWith("KS banner", System.StringComparison.Ordinal)) continue;
                var p = r.bounds.center;
                foreach (var b in hangs)
                {
                    var near = b;
                    near.Expand(.6f);
                    if (near.Contains(p)) { r.forceRenderingOff = true; off++; break; }
                }
            }
            Debug.Log("[나이트 마구간 입히기] 구역 3 깃발 천 " + cloths + "장 · 빌더 깃발 조각 " + off + "개 끔");
        }

        // The placed model a part belongs to: the dressing's "<model> (model)" root over it, or null.
        static Transform Root(Transform t, Transform content)
        {
            for (; t != null && t != content; t = t.parent)
                if (t.name.EndsWith(" (model)", System.StringComparison.Ordinal)) return t;
            return null;
        }
    }

    // A pennant's flutter (Play only): every vertex moves across the cloth (the mesh's local z, the same way for both faces
    // so they stay together) by an amount that grows with its distance from the pole (|local x|: the pole is the mesh's
    // x = 0, the cloth on one side of it), a wave running out to the tip; the phase from where it flies, so the two never
    // move together.
    public sealed class KnightStablesFlutter : MonoBehaviour
    {
        public float Reach = .09f;       // metres across at the tip
        public float Period = 1.3f;      // one wave (s)

        Mesh mesh;
        Renderer drawn;
        Vector3[] rest, now;
        float span, phase;

        void Start()
        {
            var f = GetComponent<MeshFilter>();
            if (f == null || f.sharedMesh == null || !f.sharedMesh.isReadable) { enabled = false; return; }
            mesh = f.mesh;
            drawn = GetComponent<Renderer>();
            rest = mesh.vertices;
            now = new Vector3[rest.Length];
            float lo = float.MaxValue, hi = float.MinValue;
            foreach (var v in rest) { lo = Mathf.Min(lo, v.x); hi = Mathf.Max(hi, v.x); }
            span = Mathf.Max(Mathf.Max(Mathf.Abs(lo), Mathf.Abs(hi)), .01f);
            var w = transform.position;
            phase = w.x * .41f + w.z * .29f;
        }

        void LateUpdate()
        {
            if (mesh == null || !SeenNow.Is(drawn)) return;   // a function of the clock: nothing to catch up on
            float t = (float)(ObstacleClock.Now % 3600.0);
            float k = 2f * Mathf.PI / Period;
            for (int i = 0; i < rest.Length; i++)
            {
                var v = rest[i];
                float u = Mathf.Clamp01(Mathf.Abs(v.x) / span);
                float s = Mathf.Sin(t * k - u * 4.2f + phase) + .3f * Mathf.Sin(t * k * 2.1f - u * 7f + phase);
                now[i] = new Vector3(v.x - Mathf.Sign(v.x) * .04f * u * u, v.y, v.z + Reach * u * u * s);
            }
            mesh.vertices = now;
            mesh.RecalculateBounds();
        }
    }
}
