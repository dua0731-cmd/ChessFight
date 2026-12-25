using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

namespace ChessFight.PawnRush
{
    // The flag drill yard's models laid over the grey box in Play (seoungtest, 12-12, the user: "여태 작업한거 유니티에 적용
    // 시켜"), made from GrandBanquetHallDressing. FlagDrillYardBuilder adds this to the built Content once it is built (Play
    // only); every position, collider, pivot and timing stays the builder's: a covered grey-box piece only stops drawing (its
    // renderer off, its collider kept).
    //
    // The models: ArtSource/PawnRush/FlagDrillYard/Models/<zone>/<name>/ (TRELLIS.2 people and props, Blender stone and wood,
    // Rig/fdy_rig.py for the rigged people), copied to Resources/FlagDrillYard/Models/<zone>/<name>/. Each zone adds its own
    // partial file - .Z1.cs (barracks gate, parade, mast forest), .Z2.cs (net tower, west gallery, bridge), .Z3.cs (band
    // gallery, reviewing stand, terrace, exit) - with a static Hang[] field (models riding built objects, as the banquet hall
    // does) and/or a static Action<FlagDrillYardDressing> field (models placed by rule from the builder's constants with
    // Place). This file finds them all.
    //
    // Materials: a model folder holding <name>_BaseColor (+ _Normal, _MetallicSmoothness) - the local 3D kit's set - is drawn
    // with one URP Lit material made from them; otherwise the FBX keeps the materials Unity imported for it.
    // Motion: a rigged FBX (<name>_rigged, imported as Legacy by Editor/FlagDrillYardModelImport) plays its named clip looped,
    // each copy from its own point in the loop unless the zone gives one.
    public sealed partial class FlagDrillYardDressing : MonoBehaviour
    {
        public const string ModelFolder = "FlagDrillYard/Models/";

        // Off: the grey box as the builder made it (a switch for comparing).
        public static bool Enabled = true;

        public sealed class Hang
        {
            public string zone, model;          // Resources/FlagDrillYard/Models/<zone>/<model>/<file>
            public string file;                 // the FBX in that folder (null: <model>, or <model>_rigged when clip is set)
            public string on;                   // built object the model rides (null: Content)
            public int index = -1;              // which one of the objects named `on`: -1 every one
            public string under;                // where `covers` / `blank` are looked for (null: all of Content)
            public string[] covers = Array.Empty<string>();
            public string[] blank = Array.Empty<string>();
            public Vector3 offset;              // in the host's frame, metres
            public float yaw;                   // degrees about y, after the FBX turn
            public Vector3 scale = Vector3.one; // per axis, after the FBX turn (x across, y up, z along the host's forward)
            public string clip;                 // looped clip of a rigged model (null: still)
            public float clipTime = -1f;        // where in the clip to start, seconds (-1: a random point)
        }

        readonly Dictionary<string, Material> materials = new Dictionary<string, Material>();
        readonly Dictionary<string, GameObject> loaded = new Dictionary<string, GameObject>();
        int models, covered, missing;

        static IEnumerable<T> Fields<T>() where T : class
        {
            foreach (var f in typeof(FlagDrillYardDressing).GetFields(BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public))
                if (f.FieldType == typeof(T) && f.GetValue(null) is T v) yield return v;
        }

        void Start()
        {
            if (!Enabled || dressed) return;
            DressNow();
        }

        bool dressed;

        // Lays every zone's models now (Start does it in Play; FlagDrillYardValidation's dressed pictures call it in Edit mode).
        public void DressNow()
        {
            if (dressed) return;
            dressed = true;
            foreach (var list in Fields<Hang[]>())
                foreach (var hang in list)
                {
                    try { Apply(hang); }
                    catch (Exception e) { Debug.LogException(e, this); }
                }
            foreach (var place in Fields<Action<FlagDrillYardDressing>>())
            {
                try { place(this); }
                catch (Exception e) { Debug.LogException(e, this); }
            }
            int walls = Walls(out int stones);
            Debug.Log("[깃발 연무뜰 입히기] 모델 " + models + "개 · 덮은 회색 상자 " + covered + "개 · 돌벽 " + walls + "개 · 갓돌과 모서리 돌 " + stones + "개"
                      + (missing > 0 ? " · 아직 없는 FBX " + missing + "개" : ""));
        }

        // 12-12, the user: "벽도 넣어" - the grey box's slate walls (the boxes that cannot be held, still drawn) wear the
        // sheet's ashlar (Z1's wall_from_sheet.py cut from ref2: fdy_z1_wall, one tile 8.351 x 2.0 m), laid in world space
        // by ChessFight/WorldTiled so a box of any size takes it at its true scale. Only the material changes: the collider,
        // the NoClimb and every size stay the builder's. Masts and rails (cylinders, slopes) keep their slate.
        public const string WallMaterial = "FlagDrillYard/FDY_Wall";

        int Walls(out int stones)
        {
            stones = 0;
            var stone = Resources.Load<Material>(WallMaterial);
            if (stone == null) return 0;
            // 12-17: the tops wear the panel's big slabs (FlagDrillYardStones), on an instance: the asset stays as it is
            var topAlbedo = Resources.Load<Texture2D>(WallTopAlbedo);
            var topNormal = Resources.Load<Texture2D>(WallTopNormal);
            if (topAlbedo != null && topNormal != null)
            {
                stone = new Material(stone) { name = "FDY_Wall (slab tops)" };
                stone.SetFloat("_UseTop", 1f);
                stone.SetTexture("_TopMap", topAlbedo);
                stone.SetTexture("_TopNormalMap", topNormal);
                stone.SetVector("_TopTileSize", new Vector4(6.4f, 6.4f, 0f, 0f));
            }
            var dressed = new List<MeshRenderer>();
            int n = 0;
            foreach (var r in GetComponentsInChildren<MeshRenderer>(true))
            {
                if (!r.enabled || IsInModel(r.transform)) continue;
                var m = r.sharedMaterial;
                if (m == null || !m.name.StartsWith("M_ClockNoClimb", StringComparison.Ordinal)) continue;
                if (!r.TryGetComponent<MeshFilter>(out var f) || f.sharedMesh == null || !f.sharedMesh.name.StartsWith("Cube", StringComparison.Ordinal)) continue;
                if (r.bounds.size.y < .6f) continue;   // a kerb or a thin edge keeps the slate
                r.sharedMaterial = stone;
                dressed.Add(r);
                n++;
            }
            stones = Stones(dressed);
            return n;
        }

        static bool IsInModel(Transform t)
        {
            for (; t != null; t = t.parent) if (IsModel(t)) return true;
            return false;
        }

        void Apply(Hang hang)
        {
            var hosts = new List<Transform>();
            if (string.IsNullOrEmpty(hang.on)) hosts.Add(transform);
            else Find(transform, hang.on, hosts);
            if (hang.index >= 0)
                hosts = hang.index < hosts.Count ? new List<Transform> { hosts[hang.index] } : new List<Transform>();
            if (!string.IsNullOrEmpty(hang.model))
                foreach (var host in hosts)
                    Place(hang.zone, hang.model, host, hang.offset, hang.yaw, hang.scale, hang.clip, hang.clipTime, hang.file);
            var scope = new List<Transform>();
            if (string.IsNullOrEmpty(hang.under)) scope.Add(transform);
            else Find(transform, hang.under, scope);
            foreach (var s in scope)
            {
                foreach (var pattern in hang.covers) covered += Cover(s, pattern, false);
                foreach (var pattern in hang.blank) covered += Cover(s, pattern, true);
            }
        }

        // One model under `parent` (Content when null) at `localPos`, turned `yaw` degrees about y and sized per axis.
        // Returns the model, or null when its FBX is not in Resources yet.
        public GameObject Place(string zone, string model, Transform parent, Vector3 localPos, float yaw, Vector3 scale,
                                string clip = null, float clipTime = -1f, string file = null)
        {
            if (parent == null) parent = transform;
            if (string.IsNullOrEmpty(file)) file = string.IsNullOrEmpty(clip) ? model : model + "_rigged";
            var fbx = Load(zone, model, file);
            if (fbx == null) { missing++; return null; }
            // Blender writes -Z forward, Y up: a half turn about y lands a still kit model's front on the host's +z (the
            // banquet hall's and the observatory's pivot). A rigged person (Rig/fdy_rig.py's <name>_rigged) comes in
            // facing its own +Z instead (measured, R1080 12-13), so yaw 0 puts its front on the host's -z: give it 180 more
            // to face +z. A scaled host is undone so the model keeps metres.
            var pivot = new GameObject(fbx.name + " (model)").transform;
            pivot.SetParent(parent, false);
            pivot.localPosition = localPos;
            pivot.localRotation = Quaternion.Euler(0f, 180f + yaw, 0f);
            var s = parent.lossyScale;
            pivot.localScale = new Vector3(scale.x / Safe(s.x), scale.y / Safe(s.y), scale.z / Safe(s.z));
            var go = Instantiate(fbx, pivot, false);
            go.name = fbx.name;
            foreach (var c in go.GetComponentsInChildren<Collider>(true))   // the builder keeps the colliders
                if (Application.isPlaying) Destroy(c); else DestroyImmediate(c);
            var mat = Library(zone, model);
            if (mat != null)
                foreach (var r in go.GetComponentsInChildren<Renderer>(true))
                {
                    var mats = r.sharedMaterials;
                    for (int i = 0; i < mats.Length; i++) mats[i] = mat;
                    r.sharedMaterials = mats;
                }
            if (!string.IsNullOrEmpty(clip)) Play(go, clip, clipTime);
            models++;
            return go;
        }

        GameObject Load(string zone, string model, string file)
        {
            string path = ModelFolder + zone + "/" + model + "/" + file;
            if (!loaded.TryGetValue(path, out var go)) loaded[path] = go = Resources.Load<GameObject>(path);
            return go;
        }

        // Clip names come in from Blender as "rig|rig|<clip>" (or "<armature>|<clip>"): the part after the last '|'.
        public static void Play(GameObject go, string clip, float time)
        {
            var anim = go.GetComponentInChildren<Animation>(true);
            if (anim == null) { Debug.LogWarning("[깃발 연무뜰 입히기] 애니메이션 없음: " + go.name + " (" + clip + ")", go); return; }
            AnimationState found = null;
            foreach (AnimationState st in anim)
            {
                string n = st.name;
                int bar = n.LastIndexOf('|');
                if (n == clip || (bar >= 0 && n.Substring(bar + 1) == clip)) { found = st; break; }
            }
            if (found == null) { Debug.LogWarning("[깃발 연무뜰 입히기] 클립 없음: " + go.name + " / " + clip, go); return; }
            found.wrapMode = WrapMode.Loop;
            anim.Play(found.name);
            found.time = time >= 0f ? time : UnityEngine.Random.value * found.length;
            if (!Application.isPlaying) anim.Sample();   // Edit-mode pictures: the pose at that point of the clip
        }

        // R1080 12-17: models that wear another model's texture set (one shared material). The mast's foot and cap share
        // the shaft's 2048 atlas (Models/Z1/_build/mast_sheet.py writes it beside the shaft).
        static readonly Dictionary<string, string> SharedTextures = new Dictionary<string, string>
        {
            { "Z1_A08_mast_foot", "Z1_mast_shaft" }, { "Z1_A09_mast_finial", "Z1_mast_shaft" },
        };

        // The local 3D kit's texture set beside the FBX, made into one URP Lit material (cached per model).
        Material Library(string zone, string model)
        {
            string key = zone + "/" + model;
            if (materials.TryGetValue(key, out var m)) return m;
            if (SharedTextures.TryGetValue(model, out var owner)) return materials[key] = Library(zone, owner);
            return materials[key] = Skin(ModelFolder + key + "/" + model, "FDY_" + model);
        }

        // A kit model's texture set as a material: `model` its Resources path without the ending. Null: it has none beside it.
        // (Also the court at the yard's end, SectionCourtKit: R1178.)
        public static Material Skin(string model, string name)
        {
            var albedo = Resources.Load<Texture2D>(model + "_BaseColor") ?? Resources.Load<Texture2D>(model + "_trellis_BaseColor");
            if (albedo == null) return null;
            var normal = Resources.Load<Texture2D>(model + "_Normal") ?? Resources.Load<Texture2D>(model + "_trellis_Normal");
            var ms = Resources.Load<Texture2D>(model + "_MetallicSmoothness") ?? Resources.Load<Texture2D>(model + "_trellis_MetallicSmoothness");
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) return null;
            var m = new Material(shader) { name = name };
            m.SetTexture("_BaseMap", albedo);
            m.SetColor("_BaseColor", Color.white);
            if (normal != null) { m.SetTexture("_BumpMap", normal); m.EnableKeyword("_NORMALMAP"); }
            if (ms != null) { m.SetTexture("_MetallicGlossMap", ms); m.EnableKeyword("_METALLICSPECGLOSSMAP"); m.SetFloat("_Smoothness", 1f); }
            else m.SetFloat("_Smoothness", .3f);
            return m;
        }

        // The objects named `name` under this content.
        public List<Transform> FindAll(string name)
        {
            var list = new List<Transform>();
            Find(transform, name, list);
            return list;
        }

        // Stop drawing the grey-box pieces matching `pattern` (a name, or a name's start then '*') under `scope` (Content when null).
        public int CoverPieces(string pattern, Transform scope = null, bool blank = false)
        {
            int n = Cover(scope != null ? scope : transform, pattern, blank);
            covered += n;
            return n;
        }

        static float Safe(float v) => Mathf.Abs(v) < 1e-5f ? 1 : v;

        static void Find(Transform t, string name, List<Transform> into)
        {
            if (t.name == name) into.Add(t);
            for (int i = 0; i < t.childCount; i++) Find(t.GetChild(i), name, into);
        }

        // A matching piece stops drawing with everything under it (a group name covers the group); placed models
        // ("<model> (model)") are never touched. blank: the mesh is taken away instead (the renderer stays on).
        static int Cover(Transform t, string pattern, bool blank)
        {
            if (IsModel(t)) return 0;
            bool prefix = pattern.EndsWith("*", StringComparison.Ordinal);
            string p = prefix ? pattern.Substring(0, pattern.Length - 1) : pattern;
            if (prefix ? t.name.StartsWith(p, StringComparison.Ordinal) : t.name == p) return HideAll(t, blank);
            int n = 0;
            for (int i = 0; i < t.childCount; i++) n += Cover(t.GetChild(i), pattern, blank);
            return n;
        }

        static bool IsModel(Transform t) => t.name.EndsWith(" (model)", StringComparison.Ordinal);

        static int HideAll(Transform t, bool blank)
        {
            if (IsModel(t)) return 0;
            int n = 0;
            if (t.TryGetComponent<MeshRenderer>(out var mr))
            {
                if (blank && t.TryGetComponent<MeshFilter>(out var mf) && mf.sharedMesh != null) { mf.sharedMesh = null; n++; }
                else if (!blank && mr.enabled) { mr.enabled = false; n++; }
            }
            for (int i = 0; i < t.childCount; i++) n += HideAll(t.GetChild(i), blank);
            return n;
        }
    }
}
