using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.Rendering;

namespace ChessFight.PawnRush
{
    // Zone 4, the Christmas market outside the snow slopes' top (R1120 step 6, 2026-12-21; the user "배치 확정" 12-21): a
    // picture with no colliders (ArtSource/PawnRush/RoyalIcePondModels/ip_z4_market.py, ip_z4_layout.py; stills/z4/RESULTS.md).
    // The festival ground (ip_z4_ground: snow from r 54.9 rising outward like a bowl's rim, flat by the entry's cut, the
    // north yard and the section's ends) hangs on the builder's frame and covers nothing. Every other part is one shared
    // mesh (ip_z4_<part>, at its origin, front -y) laid out many times from Models/Z4/ip_z4_layout.txt ("<part> x y z yaw
    // scale", builder frame), each with its far copy (Models/Z4/LOD/ip_z4_<part>_LOD1) in a LODGroup: 13 parts, 426 places.
    // (12-21, R1120 step 7, Z1: the firs were the map's heaviest thing on screen) Each group switches by the part's size
    // as the shared far halves do (RoyalIcePondDressing.Lod.cs: LodSwitch metres at LOD bias 1, CullBelow), and a part
    // with a third, very low body (ip_z4_fir_LOD2, about 300 triangles) goes to it beyond Z4Lod2At metres (100).
    // Lamps and fairy lights are empty bodies: their light comes later from code.
    public sealed partial class RoyalIcePondDressing
    {
        const string Z4 = "Z4";

        static readonly Hang[] Z4Static = { new Hang { zone = Z4, model = "ip_z4_ground" } };

        static readonly Action<RoyalIcePondDressing> Z4Market = d => d.LayMarket();

        // The very low body beyond this many metres at LOD bias 1 (PC quality, bias 1.6: about 160 m; 12-21, Z1: at 60 m
        // the far wood of ip_z4_06, 60 - 100 m away, read whiter and banded next to the full firs).
        public static float Z4Lod2At = 100f;

        // The market's pivots, in the layout's order.
        public readonly List<Transform> Market = new List<Transform>();

        void LayMarket()
        {
            var table = Resources.Load<TextAsset>(ModelFolder + Z4 + "/ip_z4_layout");
            if (table == null)
            {
                Debug.LogWarning("[왕실 얼음 연못 입히기] Z4 장터 배치표가 없습니다: " + ModelFolder + Z4 + "/ip_z4_layout");
                return;
            }
            var root = new GameObject("IP z4 market (model)").transform;
            root.SetParent(Frame, false);
            var s = root.parent.lossyScale;
            root.localScale = new Vector3(1f / Safe(s.x), 1f / Safe(s.y), 1f / Safe(s.z));
            var near = new Dictionary<string, GameObject>();
            var far = new Dictionary<string, GameObject>();
            var far2 = new Dictionary<string, GameObject>();
            long near0 = 0, far1 = 0, far2Tris = 0;
            int laid = 0, missing = 0;
            foreach (var raw in table.text.Split('\n'))
            {
                var line = raw.Trim();
                if (line.Length == 0 || line[0] == '#') continue;
                var f = line.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                if (f.Length < 6) continue;
                string part = f[0];
                var fbx = Z4Model(near, "ip_z4_" + part);
                if (fbx == null) { missing++; continue; }
                var lod = Z4Model(far, "LOD/ip_z4_" + part + "_LOD1");
                var lod2 = Z4Model(far2, "LOD/ip_z4_" + part + "_LOD2");
                var pivot = new GameObject("ip_z4_" + part + " (model)").transform;
                pivot.SetParent(root, false);
                pivot.localPosition = new Vector3(Num(f[1]), Num(f[2]), Num(f[3]));
                // ip_kit.export: a half turn about y lands Blender x, y, z on Unity x, z, y; the part's yaw (Blender, about
                // z from x towards y) is then a turn about Unity's y from x towards z.
                pivot.localRotation = Quaternion.Euler(0f, -Num(f[4]), 0f) * Quaternion.Euler(0f, 180f, 0f);
                pivot.localScale = Vector3.one * Num(f[5]);
                var a = Z4Place(fbx, pivot);
                if (lod != null)
                {
                    var b = Z4Place(lod, pivot);
                    var nearR = a.GetComponentsInChildren<Renderer>(true);
                    var farR = b.GetComponentsInChildren<Renderer>(true);
                    foreach (var r in farR) r.shadowCastingMode = ShadowCastingMode.Off;
                    Renderer[] far2R = null;
                    if (lod2 != null)
                    {
                        far2R = Z4Place(lod2, pivot).GetComponentsInChildren<Renderer>(true);
                        foreach (var r in far2R) r.shadowCastingMode = ShadowCastingMode.Off;
                    }
                    var group = pivot.gameObject.AddComponent<LODGroup>();
                    group.SetLODs(new[] { new LOD(.5f, nearR) });
                    group.RecalculateBounds();
                    // the screen height of a part of this size LodSwitch / Z4Lod2At metres away (Unity weighs the group's
                    // local size by its largest scale)
                    var sc = pivot.lossyScale;
                    float size = group.size * Mathf.Max(Mathf.Abs(sc.x), Mathf.Abs(sc.y), Mathf.Abs(sc.z));
                    float tan = 2f * Mathf.Tan(LodFov * .5f * Mathf.Deg2Rad);
                    float h1 = Mathf.Clamp(size / (LodSwitch * tan), CullBelow + .002f, .99f);
                    if (far2R != null)
                    {
                        float h2 = Mathf.Clamp(size / (Z4Lod2At * tan), CullBelow + .001f, h1 - .001f);
                        group.SetLODs(new[] { new LOD(h1, nearR), new LOD(h2, farR), new LOD(CullBelow, far2R) });
                        foreach (var r in far2R) far2Tris += Triangles(r);
                    }
                    else
                        group.SetLODs(new[] { new LOD(h1, nearR), new LOD(CullBelow, farR) });
                    foreach (var r in nearR) near0 += Triangles(r);
                    foreach (var r in farR) far1 += Triangles(r);
                }
                Market.Add(pivot);
                laid++;
            }
            Debug.Log("[왕실 얼음 연못 입히기] Z4 장터 " + laid + "개" + (missing > 0 ? " · 아직 없는 FBX로 빠진 자리 " + missing + "개" : "")
                      + " · 삼각형 가까이 " + near0.ToString("N0") + " / 먼 판 " + far1.ToString("N0") + " / 아주 먼 판 " + far2Tris.ToString("N0"));
        }

        static GameObject Z4Model(Dictionary<string, GameObject> cache, string name)
        {
            if (!cache.TryGetValue(name, out var go))
            {
                go = Resources.Load<GameObject>(ModelFolder + Z4 + "/" + name);
                cache[name] = go;
            }
            return go;
        }

        GameObject Z4Place(GameObject fbx, Transform pivot)
        {
            var model = Instantiate(fbx, pivot, false);
            model.name = fbx.name;
            foreach (var c in model.GetComponentsInChildren<Collider>(true)) Destroy(c);
            PaintModel(model);
            return model;
        }

        static float Num(string s) => float.Parse(s, NumberStyles.Float, CultureInfo.InvariantCulture);
    }
}
