using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

namespace ChessFight.PawnRush
{
    // The royal clock tower's Blender models laid over the graybox in Play (R1098, 2026-12-14; the user: "모델이 바뀌지 않는
    // 선에 경량화 진행해주고 LOD 적용 시켜", then "끝나면 보고하고 유니티에 조립해 느려지지 않게" - the lightened models with their far
    // LOD; ArtSource/PawnRush/RoyalClockTowerModels/PLAN.md 6). RoyalClockTowerBuilder adds this to the built Content once it
    // is built (Play only); every position, collider, pivot, timing and online byte stays the builder's: a covered graybox
    // piece only stops drawing (its renderer off, its collider kept). The kitchen's way (RoyalKitchenDressing, R1097).
    //
    // Each zone adds its models in its own partial file - .Z1.cs (ct-shell: the tower's walls, roofs, top, the clock yard),
    // .Z2.cs (ct-lower: the pendulum pit, stair, machine room, oil store), .Z3.cs (ct-upper: the bell loft, hammers, dial,
    // bridge) - as a static Hang[] field; this file finds them all. A Hang names an FBX under
    // Resources/RoyalClockTower/Models/<zone>/ (ct_kit.export), the built object it hangs under (null: Content itself, whose
    // coordinates are the builder's and Blender's - ct_kit.export with pivot=None; else every object of that name, e.g. a
    // pendulum or a hammer - the FBX was written in that object's frame, so it moves with it) and the graybox pieces it
    // covers (a name, or a name's start then '*'; searched under `under`, or the whole of Content). `blank` pieces are
    // emptied instead of switched off (their mesh taken away): for renderers a device switches on and off itself.
    //
    // Materials: an FBX slot "CT | <slot>" (Unity imports it as "CT _ <slot>") is drawn with
    // Resources/RoyalClockTower/Materials/<asset> from Slots (RoyalClockTowerDressing.Slots.cs, written by
    // ct_unity_materials.py); an unknown slot keeps the FBX's own material, so a gap shows. A zone's after-dressing work: a
    // static Action<RoyalClockTowerDressing> field. A covered picture a device repaints (a warning) or hides: Follow, below.
    // Runs after the movers' LateUpdate (their warnings are set first).
    [DefaultExecutionOrder(1000)]
    public sealed partial class RoyalClockTowerDressing : MonoBehaviour
    {
        const string ModelFolder = "RoyalClockTower/Models/";
        const string MaterialFolder = "RoyalClockTower/Materials/";

        // Off: the graybox as the builder made it (a switch for comparing).
        public static bool Enabled = true;

        public sealed class Hang
        {
            public string zone, model;
            public string on;           // built object the model rides (null: Content, the section's frame)
            public int index = -1;      // which one of the objects named `on`: -1 every one
            public string under;        // where `covers` / `blank` are looked for (null: all of Content)
            public string[] covers = Array.Empty<string>();
            public string[] blank = Array.Empty<string>();
            // covered pieces a device paints with its warning (Look.Comb): watched each frame, and while one is painted the
            // model shows the gallery's warning look (see Warn below); looked for where `covers` are
            public string[] warn = Array.Empty<string>();
        }

        readonly Dictionary<string, Material> materials = new Dictionary<string, Material>();

        // The grey pieces a model covered (switched off, not blanked), in the order they were found (for a lighting step
        // that lets them cast the shadows in the models' stead, as the gallery's does).
        public readonly List<Renderer> Covered = new List<Renderer>();

        static IEnumerable<Hang> AllHangs()
        {
            foreach (var f in typeof(RoyalClockTowerDressing).GetFields(BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public))
                if (f.FieldType == typeof(Hang[]) && f.GetValue(null) is Hang[] list)
                    foreach (var h in list) yield return h;
        }

        void Start()
        {
            if (!Enabled) return;
            int models = 0, covered = 0, missing = 0;
            foreach (var hang in AllHangs())
            {
                var fbx = string.IsNullOrEmpty(hang.model) ? null : Resources.Load<GameObject>(ModelFolder + hang.zone + "/" + hang.model);
                if (fbx == null && !string.IsNullOrEmpty(hang.model)) { missing++; continue; }
                var hosts = new List<Transform>();
                if (string.IsNullOrEmpty(hang.on)) hosts.Add(transform);
                else Find(transform, hang.on, hosts);
                if (hang.index >= 0)
                    hosts = hang.index < hosts.Count ? new List<Transform> { hosts[hang.index] } : new List<Transform>();
                var pivots = new List<Transform>();
                if (fbx != null)
                    foreach (var host in hosts)
                    {
                        var model = HangOn(host, fbx);
                        if (model == null) continue;
                        models++;
                        pivots.Add(model.transform.parent);
                    }
                var scope = new List<Transform>();
                if (string.IsNullOrEmpty(hang.under)) scope.Add(transform);
                else Find(transform, hang.under, scope);
                foreach (var s in scope)
                {
                    foreach (var pattern in hang.covers) covered += Cover(s, pattern, false, Covered);
                    foreach (var pattern in hang.blank) covered += Cover(s, pattern, true, null);
                    if (hang.warn.Length > 0) WatchWarnings(s, hang.warn, pivots);
                }
            }
            Debug.Log("[왕실 시계탑 입히기] 모델 " + models + "개 · 덮은 회색 상자 " + covered + "개 · 경고를 따르는 모델 묶음 " + warns.Count + "개"
                      + (missing > 0 ? " · 아직 없는 FBX " + missing + "개" : ""));
            foreach (var after in AfterDressActions())
            {
                try { after(this); }
                catch (Exception e) { Debug.LogException(e, this); }
            }
        }

        // What a zone does once the models hang: a static Action<RoyalClockTowerDressing> field in any partial file.
        static IEnumerable<Action<RoyalClockTowerDressing>> AfterDressActions()
        {
            foreach (var f in typeof(RoyalClockTowerDressing).GetFields(BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public))
                if (f.FieldType == typeof(Action<RoyalClockTowerDressing>) && f.GetValue(null) is Action<RoyalClockTowerDressing> a)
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
            // ct_kit.export (pg_kit's) writes -Z forward, Y up: a half turn about y lands Blender x, y, z on Unity x, z, y.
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
        }

        Material Library(string fbxName)
        {
            // "CT _ stone", "CT | stone", "CT_stone" (an instance may add " (Instance)")
            string n = fbxName.Replace(" (Instance)", "").Trim();
            if (!n.StartsWith("CT", StringComparison.Ordinal)) return null;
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

        // ------------------------------------------------------------------ warnings and pictures a device hides

        // The devices (RoyalClockTowerMovers, RoyalClockTowerHammers) warn by painting a graybox renderer with Look's red.
        // A covered renderer keeps getting painted (its sharedMaterial changes while it is switched off), so a watch reads
        // it after the devices (DefaultExecutionOrder above): while any watched renderer is painted with the warning red
        // (RoyalClockTowerLook.Comb), its models show the portrait gallery's warning look (PortraitGalleryWarnLook: their own
        // grain warmed red-orange, a glowing rim, a pulse - the kitchen's too). Only Comb counts, not any change from the
        // first material (ct-lower, 12-14: the winding drums paint the crank handle Mover / Rest / Comb, so a resting
        // handle read as warned). With `visible`, the models are shown only while the source is enabled. Device code,
        // warning times and judging are untouched; only what the models show.
        const float WarnUrgency = .5f;

        sealed class Warn
        {
            public Renderer[] sources;
            public Material[] rest;
            public Transform[] models;
            public bool visible, shown = true, warned;
            public List<Renderer> views;   // the models' renderers, far halves included (gathered once, before any rim)
        }

        readonly List<Warn> warns = new List<Warn>();

        // Hang.warn: the warning pieces under `scope`, watched for the hang's models on a host in or around that scope
        // (e.g. the knife's handle for the cleaver on that knife); with none there, for every model of the hang.
        void WatchWarnings(Transform scope, string[] patterns, List<Transform> pivots)
        {
            var sources = new List<Renderer>();
            foreach (var pattern in patterns) Gather(scope, pattern, sources);
            if (sources.Count == 0 || pivots.Count == 0) return;
            var models = new List<Transform>();
            foreach (var p in pivots)
            {
                var host = p.parent;
                if (host == null) continue;
                foreach (var r in sources)
                    if (r.transform.IsChildOf(host) || host.IsChildOf(scope) && scope != transform) { models.Add(p); break; }
            }
            if (models.Count == 0) models.AddRange(pivots);
            AddWarn(sources, models, false);
        }

        static void Gather(Transform t, string pattern, List<Renderer> into)
        {
            if (IsModel(t)) return;
            bool prefix = pattern.EndsWith("*", StringComparison.Ordinal);
            string p = prefix ? pattern.Substring(0, pattern.Length - 1) : pattern;
            if (prefix ? t.name.StartsWith(p, StringComparison.Ordinal) : t.name == p)
            {
                foreach (var r in t.GetComponentsInChildren<Renderer>(true))
                    if (!InModel(r.transform)) into.Add(r);
                return;
            }
            for (int i = 0; i < t.childCount; i++) Gather(t.GetChild(i), pattern, into);
        }

        void AddWarn(List<Renderer> sources, List<Transform> models, bool visible)
        {
            var rest = new Material[sources.Count];
            for (int i = 0; i < rest.Length; i++) rest[i] = sources[i].sharedMaterial;
            warns.Add(new Warn { sources = sources.ToArray(), rest = rest, models = models.ToArray(), visible = visible });
        }

        // From an after-dressing action: `model` (a hung model's pivot, "<fbx> (model)") follows `source` - its warning,
        // and with `visible` its showing. Returns false when either is missing.
        public bool FollowPicture(Transform model, Renderer source, bool visible)
        {
            if (model == null || source == null) return false;
            AddWarn(new List<Renderer> { source }, new List<Transform> { model }, visible);
            return true;
        }

        void LateUpdate()
        {
            for (int i = 0; i < warns.Count; i++)
            {
                var w = warns[i];
                if (w.visible && w.sources[0] != null && w.shown != w.sources[0].enabled)
                {
                    w.shown = w.sources[0].enabled;
                    foreach (var m in w.models) if (m != null) m.gameObject.SetActive(w.shown);
                }
                bool warned = false;
                for (int k = 0; k < w.sources.Length && !warned; k++)
                {
                    var s = w.sources[k];
                    if (s == null) continue;
                    var now = s.sharedMaterial;
                    warned = now != null && now == RoyalClockTowerLook.Comb;
                }
                if (!warned && !w.warned) continue;
                if (w.views == null)
                {
                    w.views = new List<Renderer>();
                    foreach (var m in w.models)
                        if (m != null) w.views.AddRange(m.GetComponentsInChildren<Renderer>(true));
                }
                PortraitGalleryWarnLook.Set(w.views, warned ? 1f : 0f, warned ? WarnUrgency : 0f);
                w.warned = warned;
            }
        }
    }
}
