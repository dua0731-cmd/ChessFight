using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

namespace ChessFight.PawnRush
{
    // The royal vault's Blender models laid over the grey-box in Play (V0, seoungtest R963,
    // ArtSource/PawnRush/RoyalVaultModels/PLAN.md), made from GrandBanquetHallDressing. RoyalVaultBuilder adds this to the
    // built Content once it is built (Play only); every position, collider, pivot and timing stays the builder's: a covered
    // grey-box piece only stops drawing (its renderer off, its collider kept). Pictures only - nothing here is networked
    // or touches a rule, so every PC dresses its own copy the same way.
    //
    // Each zone adds its models in its own partial file - .Coins.cs (V1), .Guards.cs (V2), .Bridge.cs (V3), .Climb.cs
    // (V4), .Roof.cs (V5), .Terrace.cs (V6), .Mint.cs (V7), .Finale.cs (V8), .Hall.cs (V9), .Lighting.cs (V10) - as a
    // static Hang[] field; this file finds them all (V0's own test is .Common.cs). A Hang names an FBX under
    // Resources/RoyalVault/Models/<zone>/ (rv_kit.export), the built object it hangs under (null = Content, the section's
    // frame; else every object of that name, e.g. "RV coin piston W5" - the FBX was written in that object's frame, so it
    // moves with it) and the grey-box pieces it covers (a name, or a name's start then '*'; searched under `under`, or the
    // whole of Content). `blank` pieces are emptied instead of switched off (their mesh taken away): for renderers a
    // device switches on and off itself. Cue ... and Label ... objects are never covered (PLAN 1-1): Cover skips them.
    //
    // Materials: an FBX slot "RV | <slot>" (Unity imports it as "RV _ <slot>") is drawn with
    // Resources/RoyalVault/Materials/RV_<Name> (rv_textures.py / rv_unity_materials.py), or with another course's material
    // where the table gives a Resources path (the guards' ivory and ebony are the banquet hall's); an unknown slot keeps the
    // FBX's own material, so a gap shows.
    public sealed partial class RoyalVaultDressing : MonoBehaviour
    {
        const string ModelFolder = "RoyalVault/Models/";
        const string MaterialFolder = "RoyalVault/Materials/";

        // Off: the grey-box as the builder made it (a switch for comparing).
        public static bool Enabled = true;

        public sealed class Hang
        {
            public string zone, model;
            public string on;           // built object the model rides (null: Content)
            public int index = -1;      // which one of the objects named `on`: -1 every one
            public string under;        // where `covers` / `blank` are looked for (null: all of Content)
            public string[] covers = Array.Empty<string>();
            public string[] blank = Array.Empty<string>();
        }

        // rv_kit.SLOTS: slot -> library material (a name in RoyalVault/Materials, or a Resources path with a '/').
        static readonly Dictionary<string, string> Slots = new Dictionary<string, string>
        {
            { "vault_green", "RV_VaultGreen" }, { "gold", "RV_Gold" }, { "gold_filigree", "RV_GoldFiligree" }, { "gold_worn", "RV_GoldWorn" },
            { "gold_coin", "RV_CoinFace" }, { "marble", "RV_MarbleWhite" }, { "marble_cream", "RV_MarbleCream" },
            { "marble_green", "RV_MarbleGreen" }, { "wall_navy", "RV_WallNavy" }, { "velvet_purple", "RV_VelvetPurple" },
            { "carpet_red", "RV_CarpetRed" }, { "walnut", "RV_Walnut" }, { "ruby", "RV_Ruby" }, { "emerald", "RV_Emerald" },
            { "diamond", "RV_Diamond" },
            // the guard treasure arches (.GuardArch.cs): their stone, chests, the two gems the vault had not, the coin heap
            { "arch_stone", "RV_ArchStone" }, { "arch_stone_inside", "RV_ArchStoneInside" }, { "chest_red", "RV_ChestRed" },
            { "chest_inside", "RV_ChestInside" }, { "sapphire", "RV_Sapphire" }, { "amethyst", "RV_Amethyst" },
            { "coin_floor", "RV_CoinFloor" },
            // the hoard under the trap board (.BoardHoard.cs): its gold bars, a deeper gold than RV_Gold
            { "gold_bar", "RV_GoldBar" },
            { "piece_white", "BanquetHall/Materials/BH_Ivory" }, { "piece_black", "BanquetHall/Materials/BH_Ebony" },
        };

        readonly Dictionary<string, Material> materials = new Dictionary<string, Material>();

        static IEnumerable<Hang> AllHangs()
        {
            foreach (var f in typeof(RoyalVaultDressing).GetFields(BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public))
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
                if (fbx != null)
                    foreach (var host in hosts)
                        if (HangOn(host, fbx) != null) models++;
                var scope = new List<Transform>();
                if (string.IsNullOrEmpty(hang.under)) scope.Add(transform);
                else Find(transform, hang.under, scope);
                foreach (var s in scope)
                {
                    foreach (var pattern in hang.covers) covered += Cover(s, pattern, false);
                    foreach (var pattern in hang.blank) covered += Cover(s, pattern, true);
                }
            }
            Debug.Log("[금고실 입히기] 모델 " + models + "개 · 덮은 회색 상자 " + covered + "개"
                      + (missing > 0 ? " · 아직 없는 FBX " + missing + "개" : ""));
            foreach (var after in AfterDressActions())
            {
                try { after(this); }
                catch (Exception e) { Debug.LogException(e, this); }
            }
        }

        // What a zone does once the models hang: a static Action<RoyalVaultDressing> field in any partial file.
        static IEnumerable<Action<RoyalVaultDressing>> AfterDressActions()
        {
            foreach (var f in typeof(RoyalVaultDressing).GetFields(BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public))
                if (f.FieldType == typeof(Action<RoyalVaultDressing>) && f.GetValue(null) is Action<RoyalVaultDressing> a)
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
            // rv_kit.export writes -Z forward, Y up: a half turn about y lands Blender x, y, z on Unity x, z, y (the
            // observatory's and the banquet hall's pivot). A scaled host is undone so the model keeps metres.
            var pivot = new GameObject(fbx.name + " (model)").transform;
            pivot.SetParent(host, false);
            pivot.localRotation = Quaternion.Euler(0, 180, 0);
            var s = host.lossyScale;
            pivot.localScale = new Vector3(1 / Safe(s.x), 1 / Safe(s.y), 1 / Safe(s.z));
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
            // "RV _ gold", "RV | gold", "RV_gold" (an instance may add " (Instance)")
            string n = fbxName.Replace(" (Instance)", "").Trim();
            if (!n.StartsWith("RV", StringComparison.Ordinal)) return null;
            string key = n.Substring(2).TrimStart(' ', '_', '|').Trim().ToLowerInvariant();
            // Blender's duplicate suffix ("gold.003": an FBX imported beside others and written again) names the same slot.
            int dot = key.LastIndexOf('.');
            if (dot > 0 && dot < key.Length - 1 && int.TryParse(key.Substring(dot + 1), out _)) key = key.Substring(0, dot);
            if (!Slots.TryGetValue(key, out var asset)) return null;
            if (!materials.TryGetValue(asset, out var m))
                materials[asset] = m = Resources.Load<Material>(asset.IndexOf('/') >= 0 ? asset : MaterialFolder + asset);
            return m;
        }

        static void Find(Transform t, string name, List<Transform> into)
        {
            if (t.name == name) into.Add(t);
            for (int i = 0; i < t.childCount; i++) Find(t.GetChild(i), name, into);
        }

        // A matching piece stops drawing with everything under it (a group name covers the group); hung models
        // ("<model> (model)") and gameplay cues and signs ("Cue ...", "Label ...") are never touched. blank: the mesh is
        // taken away instead (the renderer stays on).
        static int Cover(Transform t, string pattern, bool blank)
        {
            if (IsModel(t) || IsSignal(t)) return 0;
            bool prefix = pattern.EndsWith("*", StringComparison.Ordinal);
            string p = prefix ? pattern.Substring(0, pattern.Length - 1) : pattern;
            if (prefix ? t.name.StartsWith(p, StringComparison.Ordinal) : t.name == p) return HideAll(t, blank);
            int n = 0;
            for (int i = 0; i < t.childCount; i++) n += Cover(t.GetChild(i), pattern, blank);
            return n;
        }

        static bool IsModel(Transform t) => t.name.EndsWith(" (model)", StringComparison.Ordinal);

        static bool IsSignal(Transform t) =>
            t.name.StartsWith("Cue ", StringComparison.Ordinal) || t.name.StartsWith("Label ", StringComparison.Ordinal);

        static int HideAll(Transform t, bool blank)
        {
            if (IsModel(t) || IsSignal(t)) return 0;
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
