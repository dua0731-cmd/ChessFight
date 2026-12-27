using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

namespace ChessFight.PawnRush
{
    // The royal menagerie's Blender models laid over the graybox in Play (R1121, 2026-12-21; the user: "확정, 시험 한 점" -
    // one test piece first, the tigers' meat winch; ArtSource/PawnRush/RoyalMenagerieModels/PLAN.md). RoyalMenagerieBuilder
    // adds this to the built Content (Play only); every position, collider, pivot, timing and online byte stays the
    // builder's: a covered graybox piece only stops drawing (its renderer off, its collider kept). The clock tower's way
    // (RoyalClockTowerDressing, R1098), without its warning watch (no menagerie device paints a covered piece yet).
    //
    // Each part adds its models in its own partial file (.T0.cs: the test piece) as a static Hang[] field; this file finds
    // them all. A Hang names an FBX under Resources/RoyalMenagerie/Models/<zone>/ (rm_kit.export), the built object it
    // hangs under (null: Content itself, whose coordinates are the builder's and Blender's; else every object of that name -
    // the FBX was written in that object's frame, so it moves with it) and the graybox pieces it covers (a name, or a
    // name's start then '*'; searched under `under`, or the whole of Content).
    //
    // Materials: an FBX slot "RM | <slot>" (Unity imports it as "RM _ <slot>") is drawn with
    // Resources/RoyalMenagerie/Materials/<asset> from Slots (RoyalMenagerieDressing.Slots.cs, written by
    // rm_unity_materials.py); an unknown slot keeps the FBX's own material, so a gap shows. A part's after-dressing work: a
    // static Action<RoyalMenagerieDressing> field.
    [DefaultExecutionOrder(1000)]
    public sealed partial class RoyalMenagerieDressing : MonoBehaviour
    {
        const string ModelFolder = "RoyalMenagerie/Models/";
        const string MaterialFolder = "RoyalMenagerie/Materials/";

        // Off: the graybox as the builder made it (a switch for comparing).
        public static bool Enabled = true;

        public sealed class Hang
        {
            public string zone, model;
            public string on;           // built object the model rides (null: Content, the section's frame)
            public string under;        // where `covers` are looked for (null: all of Content)
            public string[] covers = Array.Empty<string>();
        }

        readonly Dictionary<string, Material> materials = new Dictionary<string, Material>();

        // The grey pieces a model covered (switched off), in the order they were found.
        public readonly List<Renderer> Covered = new List<Renderer>();

        public int Models { get; set; }

        static IEnumerable<Hang> AllHangs()
        {
            foreach (var f in typeof(RoyalMenagerieDressing).GetFields(BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public))
                if (f.FieldType == typeof(Hang[]) && f.GetValue(null) is Hang[] list)
                    foreach (var h in list) yield return h;
        }

        static IEnumerable<Action<RoyalMenagerieDressing>> AfterDressActions()
        {
            foreach (var f in typeof(RoyalMenagerieDressing).GetFields(BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public))
                if (f.FieldType == typeof(Action<RoyalMenagerieDressing>) && f.GetValue(null) is Action<RoyalMenagerieDressing> a)
                    yield return a;
        }

        void Start()
        {
            if (!Enabled) return;
            int missing = 0;
            foreach (var hang in AllHangs())
            {
                var fbx = string.IsNullOrEmpty(hang.model) ? null : Load(hang.zone, hang.model);
                if (fbx == null && !string.IsNullOrEmpty(hang.model)) { missing++; continue; }
                var hosts = new List<Transform>();
                if (string.IsNullOrEmpty(hang.on)) hosts.Add(transform);
                else Find(transform, hang.on, hosts);
                if (fbx != null)
                    foreach (var host in hosts)
                        if (HangOn(host, fbx) != null) Models++;
                var scope = new List<Transform>();
                if (string.IsNullOrEmpty(hang.under)) scope.Add(transform);
                else Find(transform, hang.under, scope);
                foreach (var s in scope)
                    foreach (var pattern in hang.covers) Cover(s, pattern, Covered);
            }
            foreach (var after in AfterDressActions())
            {
                try { after(this); }
                catch (Exception e) { Debug.LogException(e, this); }
            }
            Debug.Log("[왕실 동물원 입히기] 모델 " + Models + "개 · 덮은 회색 상자 " + Covered.Count + "개"
                      + (missing > 0 ? " · 아직 없는 FBX " + missing + "개" : ""));
        }

        public static GameObject Load(string zone, string model) => Resources.Load<GameObject>(ModelFolder + zone + "/" + model);

        // The objects named `name` under this content.
        public List<Transform> FindAll(string name)
        {
            var list = new List<Transform>();
            Find(transform, name, list);
            return list;
        }

        // A model on `host`: rm_kit.export (pg_kit's) writes -Z forward, Y up, so a half turn about y lands Blender x, y, z on
        // the host's x, z, y. A scaled host is undone so the model keeps metres. The pivot is "<fbx> (model)".
        public GameObject HangOn(Transform host, GameObject fbx)
        {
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

        // A still stand for a model whose host turns (the winch frame beside its turning wheel): a new empty child of
        // `parent` at a given pose, outside every graybox piece.
        public Transform Stand(Transform parent, string name, Vector3 localPosition, Quaternion localRotation)
        {
            var stand = new GameObject(name).transform;
            stand.SetParent(parent, false);
            stand.localPosition = localPosition;
            stand.localRotation = localRotation;
            return stand;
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
            // "RM _ wood", "RM | wood", "RM_wood" (an instance may add " (Instance)")
            string n = fbxName.Replace(" (Instance)", "").Trim();
            if (!n.StartsWith("RM", StringComparison.Ordinal)) return null;
            string key = n.Substring(2).TrimStart(' ', '_', '|').Trim().ToLowerInvariant();
            if (!Slots.TryGetValue(key, out var asset)) return null;
            if (!materials.TryGetValue(asset, out var m))
                materials[asset] = m = Resources.Load<Material>(MaterialFolder + asset);
            return m;
        }

        // Never into a hung model: its parts may carry the graybox's names.
        static void Find(Transform t, string name, List<Transform> into)
        {
            if (t.name == name) into.Add(t);
            if (IsModel(t)) return;
            for (int i = 0; i < t.childCount; i++) Find(t.GetChild(i), name, into);
        }

        // A matching piece stops drawing with everything under it (a group name covers the group); hung models are never
        // touched.
        public static int Cover(Transform t, string pattern, List<Renderer> into)
        {
            if (IsModel(t)) return 0;
            bool prefix = pattern.EndsWith("*", StringComparison.Ordinal);
            string p = prefix ? pattern.Substring(0, pattern.Length - 1) : pattern;
            if (prefix ? t.name.StartsWith(p, StringComparison.Ordinal) : t.name == p) return HideAll(t, into);
            int n = 0;
            for (int i = 0; i < t.childCount; i++) n += Cover(t.GetChild(i), pattern, into);
            return n;
        }

        static bool IsModel(Transform t) => t.name.EndsWith(" (model)", StringComparison.Ordinal);

        static int HideAll(Transform t, List<Renderer> into)
        {
            if (IsModel(t)) return 0;
            int n = 0;
            if (t.TryGetComponent<MeshRenderer>(out var mr) && mr.enabled) { mr.enabled = false; n++; into?.Add(mr); }
            for (int i = 0; i < t.childCount; i++) n += HideAll(t.GetChild(i), into);
            return n;
        }
    }
}
