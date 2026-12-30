using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using UnityEngine;
using UnityEngine.Rendering;

namespace ChessFight.PawnRush
{
    // The royal alchemy lab's Blender models laid over the grey box in Play (R1122, 2026-12-29; the user: "유니티에 넣어줘"). The
    // jewel workshop's way (RoyalJewelWorkshopDressing, R1123): RoyalAlchemyLabBuilder adds this to the built Content (Play
    // only); positions, timings and online bytes stay the builder's, and so do the colliders but where a partial file says so.
    //
    // A Hang names an FBX under Resources/RoyalAlchemyLab/Models/<zone>/ (al_export.py), the built object it hangs under (null:
    // the builder's frame, RoyalAlchemyLabBuilder.FrameName) and the grey pieces it covers (a name, or a name's start then
    // '*'): a covered piece keeps its collider and only throws its shadow from now on (`covers`), or is not drawn at all
    // (`off`). The models throw none themselves. What moves is hung by its zone's partial file (an Action, once all hang).
    // A Hang without a model hangs what its zone's places.txt lists: one FBX in many places (circles, pots, the hall's ring, the niches).
    //
    // Materials: an FBX slot carries its material's own name (Resources/RoyalAlchemyLab/Materials/AL_*, al_unity_materials.py);
    // an unknown one keeps the FBX's own, so a gap shows. Lights and effects are not here.
    [DefaultExecutionOrder(1000)]
    public sealed partial class RoyalAlchemyLabDressing : MonoBehaviour
    {
        const string ModelFolder = "RoyalAlchemyLab/Models/";
        const string MaterialFolder = "RoyalAlchemyLab/Materials/";

        // Off: the grey box as the builder made it (a switch for comparing).
        public static bool Enabled = true;

        public sealed class Hang
        {
            public string zone, model;                       // model null: the zone's places.txt
            public string on;                                // built object the model rides (null: the builder's frame)
            public string swap;                              // "from>to,from>to": other materials than its own
            public string[] covers = Array.Empty<string>();
            public string[] off = Array.Empty<string>();
        }

        // Course 2's plain interior let in too little of the sky for this dark stone, a pawn's way was near black: brighter, greyer and
        // a little warm. Under the open top (12-29) the sun comes in, softened.
        const string MapKey = "2-7_RoyalAlchemyLab";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void PlainLight()
        {
            if (!Enabled || GfxMapLights.Has(MapKey)) return;
            var look = GfxMapLights.Course2Default.Look.Copy("Royal alchemy lab");
            look.Indoor = 1.8f;
            look.Bounce = .75f;
            look.BounceTint = new Color(1f, .97f, .93f);
            look.SunInside = .55f;                                                  // open at the top since 12-29
            look.ShaftIntensity = 0f;
            GfxMapLights.Maps.Add(new GfxMapLights.Map { Key = MapKey, Concept = "an open ring under the sky, its three quarters lit silver, gold and green from the floor", Look = look, Rig = new GfxMapLights.Rig { Lid = false, ClearGlass = false, LampIntensity = 0f, GoalIntensity = 0f } });
        }

        readonly Dictionary<string, Material> materials = new Dictionary<string, Material>();

        // The grey pieces a model covered, and the hung models' pivots ("<fbx> (model)"), in the order they were hung.
        public readonly List<Renderer> Covered = new List<Renderer>();
        public readonly List<Transform> Models = new List<Transform>();

        // The builder's frame: what a model with no `on` hangs on.
        public Transform Frame => transform.Find(RoyalAlchemyLabBuilder.FrameName) ?? transform;

        void Start()
        {
            if (!Enabled) return;
            int missing = 0;
            foreach (var hang in Fields<Hang[]>())
                foreach (var h in hang)
                {
                    var hosts = new List<Transform>();
                    if (string.IsNullOrEmpty(h.on)) hosts.Add(Frame); else Find(transform, h.on, hosts);
                    bool hung = h.model == null && HangPlaces(h.zone);
                    if (h.model != null) foreach (var host in hosts) hung |= HangOn(host, h.zone, h.model, h.swap) != null;
                    if (!hung) { missing++; continue; }      // no model: the grey box stays
                    foreach (var pattern in h.covers) Cover(transform, pattern, true);
                    foreach (var pattern in h.off) Cover(transform, pattern, false);
                }
            foreach (var after in Fields<Action<RoyalAlchemyLabDressing>>())
            {
                try { after(this); }
                catch (Exception e) { Debug.LogException(e, this); }
            }
            Debug.Log("[왕실 연금술실 입히기] 모델 " + Models.Count + "개 · 덮은 회색 상자 " + Covered.Count + "개" + (missing > 0 ? " · 걸지 못한 모델 " + missing + "개" : ""));
            if (LodOn) StartCoroutine(AttachLodsNextFrame());
        }

        // Every static field of type T in any partial file: the zones' Hang lists, and what they do once the models hang.
        static IEnumerable<T> Fields<T>() where T : class
        {
            foreach (var f in typeof(RoyalAlchemyLabDressing).GetFields(BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public))
                if (f.FieldType == typeof(T) && f.GetValue(null) is T value) yield return value;
        }

        // What places.txt stood somewhere, by its name there ("Rim3"): a transform in the frame with the model under it.
        public readonly Dictionary<string, Transform> Placed = new Dictionary<string, Transform>();

        // "name model x y z yaw sx sy sz material" a line (al_export.py); the size may be a mirror's; material "from>to" or -.
        bool HangPlaces(string zone)
        {
            var list = Resources.Load<TextAsset>(ModelFolder + zone + "/places");
            if (list == null) return false;
            bool all = true;
            foreach (var line in list.text.Split('\n'))
            {
                var w = line.Trim().Split(' ');
                if (w.Length < 10) continue;
                float N(int i) => float.Parse(w[i], NumberStyles.Float, CultureInfo.InvariantCulture);
                var host = new GameObject("AL at " + w[0]).transform;
                host.SetParent(Frame, false);
                host.localPosition = new Vector3(N(2), N(3), N(4));
                host.localRotation = Quaternion.Euler(0f, N(5), 0f);
                host.localScale = new Vector3(N(6), N(7), N(8));
                all &= HangOn(host, zone, w[1], w[9] == "-" ? null : w[9]) != null;
                Placed[w[0]] = host;
            }
            return all;
        }

        // The model on `host` in the host's own axes, or null when there is no such FBX. swap "from>to,from>to": materials of its instead
        // of others. A host of places.txt's keeps its size.
        public Transform HangOn(Transform host, string zone, string model, string swap = null)
        {
            var fbx = Resources.Load<GameObject>(ModelFolder + zone + "/" + model);
            if (fbx == null) return null;
            // al_export.py writes -Z forward, Y up: a half turn about y lands Blender x, y, z on Unity x, z, y.
            // A scaled host is undone so the model keeps metres.
            var pivot = new GameObject(model + " (model)").transform;
            pivot.SetParent(host, false);
            pivot.localRotation = Quaternion.Euler(0f, 180f, 0f);
            if (!host.name.StartsWith("AL at ", StringComparison.Ordinal))
            {
                var s = host.lossyScale;
                pivot.localScale = new Vector3(1f / Safe(s.x), 1f / Safe(s.y), 1f / Safe(s.z));
            }
            var view = Instantiate(fbx, pivot, false);
            view.name = model;
            foreach (var c in view.GetComponentsInChildren<Collider>(true)) Destroy(c);   // the builder keeps the colliders
            foreach (var r in view.GetComponentsInChildren<Renderer>(true)) Paint(r, swap);
            Models.Add(pivot);
            hung.Add((pivot, zone, model, swap));
            return pivot;
        }

        readonly List<(Transform pivot, string zone, string model, string swap)> hung = new List<(Transform, string, string, string)>();

        static float Safe(float v) => Mathf.Abs(v) < 1e-5f ? 1f : v;

        // The lab's material of that name (null: none). What its light breathes is this section's own copy (RoyalAlchemyLabDressing.Still.cs).
        public Material Named(string key)
        {
            if (materials.TryGetValue(key, out var m)) return m;
            m = Resources.Load<Material>(MaterialFolder + key);
            if (m != null && Array.IndexOf(Breathing, key) >= 0) m = new Material(m) { name = key };
            return materials[key] = m;
        }

        void OnDestroy()
        {
            foreach (var key in Breathing)
                if (materials.TryGetValue(key, out var m) && m != null) Destroy(m);
        }

        void Paint(Renderer r, string swap)
        {
            var swaps = swap == null ? Array.Empty<string[]>() : Array.ConvertAll(swap.Split(','), w => w.Split('>'));
            r.shadowCastingMode = ShadowCastingMode.Off;
            var mats = r.sharedMaterials;
            for (int i = 0; i < mats.Length; i++)
            {
                string key = mats[i] != null ? mats[i].name.Replace(" (Instance)", "").Trim() : "";
                if (!key.StartsWith("AL_", StringComparison.Ordinal)) continue;
                foreach (var w in swaps) if (w[0] == key) { key = w[1]; break; }
                var m = Named(key);
                if (m != null) mats[i] = m;
            }
            r.sharedMaterials = mats;
        }

        // The objects named `name` under `t`; never into a hung model.
        static void Find(Transform t, string name, List<Transform> into)
        {
            if (IsModel(t)) return;
            if (t.name == name) into.Add(t);
            for (int i = 0; i < t.childCount; i++) Find(t.GetChild(i), name, into);
        }

        // A matching piece stops drawing with everything under it (a group's name covers the group). shadow: it still throws its shadow.
        void Cover(Transform t, string pattern, bool shadow)
        {
            if (IsModel(t)) return;
            bool start = pattern.EndsWith("*", StringComparison.Ordinal);
            if (start ? t.name.StartsWith(pattern.Substring(0, pattern.Length - 1), StringComparison.Ordinal) : t.name == pattern) { Hide(t, shadow); return; }
            for (int i = 0; i < t.childCount; i++) Cover(t.GetChild(i), pattern, shadow);
        }

        static bool IsModel(Transform t) => t.name.EndsWith(" (model)", StringComparison.Ordinal);

        void Hide(Transform t, bool shadow)
        {
            if (IsModel(t)) return;
            if (t.TryGetComponent<MeshRenderer>(out var mr) && mr.enabled)
            {
                if (shadow) mr.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
                else mr.enabled = false;
                Covered.Add(mr);
            }
            for (int i = 0; i < t.childCount; i++) Hide(t.GetChild(i), shadow);
        }
    }
}
