using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

namespace ChessFight.PawnRush
{
    // The royal ice pond's Blender models laid over the grey box in Play (R1120, 2026-12-21; the user "확인, 다음 단계" after
    // the baked materials: the production skill's step 5, the common base and one trial piece). RoyalIcePondBuilder adds
    // this to the built Content once it is built (Play only); every position, collider, pivot, timing and online byte stays
    // the builder's: a covered grey piece only stops drawing (its renderer off, its collider kept). The clock tower's way
    // (RoyalClockTowerDressing, R1098), without its warnings and LOD for now: they come with the devices' models.
    //
    // Each part of the pond adds its models in its own partial file (.Entry.cs: the entry's walls and gate) as a static
    // Hang[] field; this file finds them all. A Hang names an FBX under Resources/RoyalIcePond/Models/<zone>/ (ip_kit.export),
    // the built object it hangs under (null: the builder's frame, RoyalIcePondBuilder.FrameName, whose coordinates are the
    // builder's and Blender's - ip_kit.export with pivot=None; else every object of that name, e.g. a cart or a saw - the
    // FBX was written in that object's frame, so it moves with it) and the grey pieces it covers (a name, or a name's start
    // then '*'; searched under `under`, or the whole of Content). `blank` pieces are emptied instead of switched off (their
    // mesh taken away): for renderers a device switches on and off itself.
    //
    // Materials: an FBX slot "IP | <slot>" (Unity imports it as "IP _ <slot>") is drawn with
    // Resources/RoyalIcePond/Materials/<asset> from Slots (RoyalIcePondDressing.Slots.cs, written by ip_unity_materials.py);
    // an unknown slot keeps the FBX's own material, so a gap shows. A part's after-dressing work: a static
    // Action<RoyalIcePondDressing> field.
    [DefaultExecutionOrder(1000)]
    public sealed partial class RoyalIcePondDressing : MonoBehaviour
    {
        const string ModelFolder = "RoyalIcePond/Models/";
        const string MaterialFolder = "RoyalIcePond/Materials/";

        // Off: the grey box as the builder made it (a switch for comparing).
        public static bool Enabled = true;

        public sealed class Hang
        {
            public string zone, model;
            public string on;           // built object the model rides (null: the builder's frame)
            public int index = -1;      // which one of the objects named `on`: -1 every one
            public string under;        // where `covers` / `blank` are looked for (null: all of Content)
            public string[] covers = Array.Empty<string>();
            public string[] blank = Array.Empty<string>();
        }

        readonly Dictionary<string, Material> materials = new Dictionary<string, Material>();

        // The grey pieces a model covered (switched off, not blanked), in the order they were found.
        public readonly List<Renderer> Covered = new List<Renderer>();

        // The hung models' pivots ("<fbx> (model)"), in the order they were hung.
        public readonly List<Transform> Models = new List<Transform>();

        static IEnumerable<Hang> AllHangs()
        {
            foreach (var f in typeof(RoyalIcePondDressing).GetFields(BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public))
                if (f.FieldType == typeof(Hang[]) && f.GetValue(null) is Hang[] list)
                    foreach (var h in list) yield return h;
        }

        // The builder's frame (the ice at section y -4.4): what a model with no `on` hangs on.
        Transform Frame => transform.Find(RoyalIcePondBuilder.FrameName) ?? transform;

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
                        var model = HangOn(host, fbx);
                        if (model == null) continue;
                        models++;
                        Models.Add(model.transform.parent);
                    }
                var scope = new List<Transform>();
                if (string.IsNullOrEmpty(hang.under)) scope.Add(transform);
                else Find(transform, hang.under, scope);
                foreach (var s in scope)
                {
                    foreach (var pattern in hang.covers) covered += Cover(s, pattern, false, Covered);
                    foreach (var pattern in hang.blank) covered += Cover(s, pattern, true, null);
                }
            }
            Debug.Log("[왕실 얼음 연못 입히기] 모델 " + models + "개 · 덮은 회색 상자 " + covered + "개"
                      + (missing > 0 ? " · 아직 없는 FBX " + missing + "개" : ""));
            foreach (var after in AfterDressActions())
            {
                try { after(this); }
                catch (Exception e) { Debug.LogException(e, this); }
            }
        }

        // What a part does once the models hang: a static Action<RoyalIcePondDressing> field in any partial file.
        static IEnumerable<Action<RoyalIcePondDressing>> AfterDressActions()
        {
            foreach (var f in typeof(RoyalIcePondDressing).GetFields(BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public))
                if (f.FieldType == typeof(Action<RoyalIcePondDressing>) && f.GetValue(null) is Action<RoyalIcePondDressing> a)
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

        GameObject HangOn(Transform host, GameObject fbx)
        {
            // ip_kit.export (pg_kit's) writes -Z forward, Y up: a half turn about y lands Blender x, y, z on Unity x, z, y.
            // A scaled host is undone so the model keeps metres.
            var pivot = new GameObject(fbx.name + " (model)").transform;
            pivot.SetParent(host, false);
            pivot.localRotation = Quaternion.Euler(0, 180, 0);
            var s = host.lossyScale;
            pivot.localScale = new Vector3(1f / Safe(s.x), 1f / Safe(s.y), 1f / Safe(s.z));
            var model = Instantiate(fbx, pivot, false);
            model.name = fbx.name;
            foreach (var c in model.GetComponentsInChildren<Collider>(true)) Destroy(c);   // the builder keeps the colliders
            foreach (var r in model.GetComponentsInChildren<Renderer>(true)) Paint(r);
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
            if (r.name.StartsWith(TowerLadder, StringComparison.Ordinal)) StripeLadder(r);
        }

        Material Library(string fbxName)
        {
            // "IP _ stone", "IP | stone", "IP_stone" (an instance may add " (Instance)")
            string n = fbxName.Replace(" (Instance)", "").Trim();
            if (!n.StartsWith("IP", StringComparison.Ordinal)) return null;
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
        // ("<model> (model)") are never touched. blank: the mesh is taken away instead (the renderer stays on).
        static int Cover(Transform t, string pattern, bool blank, List<Renderer> into)
        {
            if (IsModel(t)) return 0;
            bool prefix = pattern.EndsWith("*", StringComparison.Ordinal);
            string p = prefix ? pattern.Substring(0, pattern.Length - 1) : pattern;
            if (prefix ? t.name.StartsWith(p, StringComparison.Ordinal) : t.name == p) return HideAll(t, blank, into);
            int n = 0;
            for (int i = 0; i < t.childCount; i++) n += Cover(t.GetChild(i), pattern, blank, into);
            return n;
        }

        static bool IsModel(Transform t) => t.name.EndsWith(" (model)", StringComparison.Ordinal);

        static int HideAll(Transform t, bool blank, List<Renderer> into)
        {
            if (IsModel(t)) return 0;
            int n = 0;
            if (t.TryGetComponent<MeshRenderer>(out var mr))
            {
                if (blank && t.TryGetComponent<MeshFilter>(out var mf) && mf.sharedMesh != null) { mf.sharedMesh = null; n++; }
                else if (!blank && mr.enabled) { mr.enabled = false; n++; into?.Add(mr); }
            }
            for (int i = 0; i < t.childCount; i++) n += HideAll(t.GetChild(i), blank, into);
            return n;
        }
    }
}
