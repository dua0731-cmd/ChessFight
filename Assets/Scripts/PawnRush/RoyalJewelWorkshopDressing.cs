using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEngine.Rendering;

namespace ChessFight.PawnRush
{
    // The royal jewel workshop's Blender models laid over the grey box in Play (R1123, 2026-12-22; the user: "시트랑 비교해가면서
    // 경량화, LOD 적용시키고 unity에 넣어줘"). The ice pond's way (RoyalIcePondDressing, R1120): RoyalJewelWorkshopBuilder adds this
    // to the built Content (Play only); every position, collider, pivot, timing and online byte stays the builder's.
    //
    // A Hang (.Parts.cs) names an FBX under Resources/RoyalJewelWorkshop/Models/<zone>/ (jw_export.py: Static in the builder's
    // frame, Movers in a moving grey object's own), the built object it hangs under (null: the builder's frame,
    // RoyalJewelWorkshopBuilder.FrameName) and the grey pieces it covers (a name, or a name's start then '*'). A covered piece
    // keeps its collider and only throws its shadow from now on (`covers`), or is not drawn at all (`off`: a box that would
    // shade what the model leaves open - walls with windows, solid heaps); the models themselves throw none but the few in
    // `casts` (the portrait gallery's biggest gain in frames).
    //
    // Materials: an FBX slot "JW | <slot>" (Unity imports it as "JW _ <slot>") is drawn with
    // Resources/RoyalJewelWorkshop/Materials/<asset> from Slots (.Slots.cs, written by jw_unity_materials.py); an unknown slot
    // keeps the FBX's own material, so a gap shows. Lights, effects and staging are not here: the user does them.
    [DefaultExecutionOrder(1000)]
    public sealed partial class RoyalJewelWorkshopDressing : MonoBehaviour
    {
        const string ModelFolder = "RoyalJewelWorkshop/Models/";
        const string MaterialFolder = "RoyalJewelWorkshop/Materials/";

        // Off: the grey box as the builder made it (a switch for comparing).
        public static bool Enabled = true;

        public sealed class Hang
        {
            public string zone, model;
            public string on;           // built object the model rides (null: the builder's frame)
            public int index = -1;      // which one of the objects named `on`: -1 every one
            public string under;        // where `covers` / `blank` are looked for (null: all of Content)
            public string[] covers = Array.Empty<string>();
            public string[] off = Array.Empty<string>();
            public string[] casts = Array.Empty<string>();   // the model's parts that throw a shadow (their names' starts)
        }

        readonly Dictionary<string, Material> materials = new Dictionary<string, Material>();

        // The grey pieces a model covered, in the order they were found.
        public readonly List<Renderer> Covered = new List<Renderer>();

        // The hung models' pivots ("<fbx> (model)"), in the order they were hung.
        public readonly List<Transform> Models = new List<Transform>();

        static IEnumerable<Hang> AllHangs()
        {
            foreach (var f in typeof(RoyalJewelWorkshopDressing).GetFields(BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public))
                if (f.FieldType == typeof(Hang[]) && f.GetValue(null) is Hang[] list)
                    foreach (var h in list) yield return h;
        }

        // The builder's frame: what a model with no `on` hangs on.
        Transform Frame => transform.Find(RoyalJewelWorkshopBuilder.FrameName) ?? transform;

        void Start()
        {
            if (!Enabled) return;
            int models = 0, covered = 0, missing = 0;
            foreach (var hang in AllHangs())
            {
                var fbx = string.IsNullOrEmpty(hang.model) ? null : Resources.Load<GameObject>(ModelFolder + hang.zone + "/" + hang.model);
                if (fbx == null && !string.IsNullOrEmpty(hang.model)) { missing++; continue; }
                var hosts = new List<Transform>();
                if (string.IsNullOrEmpty(hang.on)) hosts.Add(Frame);
                else Find(transform, hang.on, hosts);
                if (hang.index >= 0)
                    hosts = hang.index < hosts.Count ? new List<Transform> { hosts[hang.index] } : new List<Transform>();
                if (fbx != null)
                    foreach (var host in hosts)
                    {
                        var model = HangOn(host, fbx, hang.casts);
                        if (model == null) continue;
                        models++;
                        Models.Add(model.transform.parent);
                    }
                var scope = new List<Transform>();
                if (string.IsNullOrEmpty(hang.under)) scope.Add(transform);
                else Find(transform, hang.under, scope);
                foreach (var s in scope)
                {
                    foreach (var pattern in hang.covers) covered += Cover(s, pattern, true, Covered);
                    foreach (var pattern in hang.off) covered += Cover(s, pattern, false, Covered);
                }
            }
            Debug.Log("[왕실 세공실 입히기] 모델 " + models + "개 · 덮은 회색 상자 " + covered + "개"
                      + (missing > 0 ? " · 아직 없는 FBX " + missing + "개" : ""));
            foreach (var after in AfterDressActions())
            {
                try { after(this); }
                catch (Exception e) { Debug.LogException(e, this); }
            }
        }

        // What a part does once the models hang: a static Action<RoyalJewelWorkshopDressing> field in any partial file.
        static IEnumerable<Action<RoyalJewelWorkshopDressing>> AfterDressActions()
        {
            foreach (var f in typeof(RoyalJewelWorkshopDressing).GetFields(BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public))
                if (f.FieldType == typeof(Action<RoyalJewelWorkshopDressing>) && f.GetValue(null) is Action<RoyalJewelWorkshopDressing> a)
                    yield return a;
        }

        // Library materials on a model made after dressing.
        public void PaintModel(GameObject model)
        {
            foreach (var r in model.GetComponentsInChildren<Renderer>(true)) Paint(r);
        }

        // The objects named `name` under this content.
        public List<Transform> FindAll(string name)
        {
            var list = new List<Transform>();
            Find(transform, name, list);
            return list;
        }

        // The hung model on `host` ("<fbx> (model)"), or null.
        public static Transform ModelOn(Transform host, string fbx) => host.Find(fbx + " (model)");

        GameObject HangOn(Transform host, GameObject fbx, string[] casts)
        {
            // jw_export.py writes -Z forward, Y up: a half turn about y lands Blender x, y, z on Unity x, z, y.
            // A scaled host is undone so the model keeps metres.
            var pivot = new GameObject(fbx.name + " (model)").transform;
            pivot.SetParent(host, false);
            pivot.localRotation = Quaternion.Euler(0, 180, 0);
            var s = host.lossyScale;
            pivot.localScale = new Vector3(1f / Safe(s.x), 1f / Safe(s.y), 1f / Safe(s.z));
            var model = Instantiate(fbx, pivot, false);
            model.name = fbx.name;
            foreach (var c in model.GetComponentsInChildren<Collider>(true)) Destroy(c);   // the builder keeps the colliders
            foreach (var r in model.GetComponentsInChildren<Renderer>(true))
            {
                Paint(r);
                bool throws = false;
                foreach (var name in casts) throws |= r.name.StartsWith(name, StringComparison.Ordinal);
                r.shadowCastingMode = throws ? ShadowCastingMode.On : ShadowCastingMode.Off;
            }
            return model;
        }

        static float Safe(float v) => Mathf.Abs(v) < 1e-5f ? 1 : v;

        void Paint(Renderer r)
        {
            var mats = r.sharedMaterials;
            for (int i = 0; i < mats.Length; i++)
            {
                var lib = mats[i] != null ? Library(mats[i].name) : null;
                if (lib != null) mats[i] = lib;
            }
            r.sharedMaterials = mats;
        }

        Material Library(string fbxName)
        {
            // "JW _ stone", "JW | stone", "JW_stone" (an instance may add " (Instance)")
            string n = fbxName.Replace(" (Instance)", "").Trim();
            if (!n.StartsWith("JW", StringComparison.Ordinal)) return null;
            string key = n.Substring(2).TrimStart(' ', '_', '|').Trim().ToLowerInvariant();
            if (!Slots.TryGetValue(key, out var asset)) return null;
            if (!materials.TryGetValue(asset, out var m))
                materials[asset] = m = Resources.Load<Material>(MaterialFolder + asset);
            return m;
        }

        // Never into a hung model: its parts may carry the grey box's names.
        static void Find(Transform t, string name, List<Transform> into)
        {
            if (t.name == name) into.Add(t);
            if (IsModel(t)) return;
            for (int i = 0; i < t.childCount; i++) Find(t.GetChild(i), name, into);
        }

        // A matching piece stops drawing with everything under it (a group name covers the group); hung models
        // ("<model> (model)") are never touched. shadow: it still throws its shadow.
        static int Cover(Transform t, string pattern, bool shadow, List<Renderer> into)
        {
            if (IsModel(t)) return 0;
            bool prefix = pattern.EndsWith("*", StringComparison.Ordinal);
            string p = prefix ? pattern.Substring(0, pattern.Length - 1) : pattern;
            if (prefix ? t.name.StartsWith(p, StringComparison.Ordinal) : t.name == p) return HideAll(t, shadow, into);
            int n = 0;
            for (int i = 0; i < t.childCount; i++) n += Cover(t.GetChild(i), pattern, shadow, into);
            return n;
        }

        static bool IsModel(Transform t) => t.name.EndsWith(" (model)", StringComparison.Ordinal);

        static int HideAll(Transform t, bool shadow, List<Renderer> into)
        {
            if (IsModel(t)) return 0;
            int n = 0;
            if (t.TryGetComponent<MeshRenderer>(out var mr) && mr.enabled)
            {
                if (shadow) mr.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
                else mr.enabled = false;
                n++;
                into?.Add(mr);
            }
            for (int i = 0; i < t.childCount; i++) n += HideAll(t.GetChild(i), shadow, into);
            return n;
        }
    }
}
