using System;
using System.Collections.Generic;
using UnityEngine;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// The practice yard's Blender models (R893, user 11-28: "연습장 씬 기물 거인 체스 코스에 있는 기물로 해서 바꿔주고
    /// 체스 판도 모델링 해줘. 피아노 곡 선정 및 분신 클릭도 모델링 해줘"): the giant chess course's pieces
    /// (RoyalLibrary/Models/Chess/RlChess*, authored at a 10 m square) and the yard's own board and pads
    /// (PracticeYard/Models/Yard*, ArtSource/PracticeYard/yard_props_model.py, at the yard's size). Faces carry the
    /// Royal Library slot names ("RL _ walnut" …) and are drawn in Resources/RoyalLibrary/Materials, as
    /// GiantChessCourse.Model does; a model's colliders are dropped (the yard's props are drawn only).
    /// A missing model gives null and the caller keeps its plain shapes.
    /// </summary>
    public static class YardModels
    {
        public const string Pieces = "RoyalLibrary/Models/Chess/";
        public const string Props = "PracticeYard/Models/";

        static readonly Dictionary<string, string> LibrarySlots = new Dictionary<string, string>
        {
            { "stone", "RL_CreamStone" }, { "walnut", "RL_Walnut" }, { "varnished", "RL_VarnishedWalnut" }, { "brass", "RL_Brass" },
            { "marble", "RL_Marble" }, { "parchment", "RL_Parchment" }, { "ivory", "RL_Ivory" }, { "ebony", "RL_Ebony" },
            { "wax", "RL_RedWax" },
        };
        static readonly Dictionary<string, Material> library = new Dictionary<string, Material>();

        /// <summary>A Royal Library material by its slot ("walnut"), or null.</summary>
        public static Material Library(string slot)
        {
            if (!LibrarySlots.TryGetValue(slot, out var asset)) return null;
            if (!library.TryGetValue(asset, out var m) || m == null) library[asset] = m = Resources.Load<Material>("RoyalLibrary/Materials/" + asset);
            return m;
        }

        /// <summary>"RL _ ivory" (Unity's import of "RL | ivory") -> "ivory".</summary>
        public static string SlotKey(Material m)
        {
            if (!m) return "";
            string n = m.name.Replace(" (Instance)", "").Trim();
            return n.StartsWith("RL", StringComparison.Ordinal) ? n.Substring(2).TrimStart(' ', '_', '|').Trim().ToLowerInvariant() : "";
        }

        /// <summary>
        /// The model `path` (under Resources) under `parent`, at a world point, turned by yaw (degrees about up) and
        /// scaled. paint(renderer name, slot) may pick a material (null: the library's). The FBX needs a half turn
        /// about up to land Blender x, y, z on Unity x, z, y (GiantChessCourse.Model's pivot).
        /// </summary>
        public static Transform Make(string path, Transform parent, Vector3 at, float yaw, float scale, Func<string, string, Material> paint = null)
        {
            var fbx = Resources.Load<GameObject>(path);
            if (!fbx) return null;
            int slash = path.LastIndexOf('/');
            var pivot = new GameObject(path.Substring(slash + 1)).transform;
            pivot.SetParent(parent, false);
            pivot.SetPositionAndRotation(at, Quaternion.Euler(0f, 180f + yaw, 0f));
            pivot.localScale = Vector3.one * scale;
            var model = UnityEngine.Object.Instantiate(fbx, pivot, false);
            model.name = fbx.name;
            foreach (var c in model.GetComponentsInChildren<Collider>(true)) UnityEngine.Object.Destroy(c);
            foreach (var r in model.GetComponentsInChildren<Renderer>(true))
            {
                var slots = r.sharedMaterials;
                for (int i = 0; i < slots.Length; i++)
                {
                    string key = SlotKey(slots[i]);
                    var m = (paint != null ? paint(r.name, key) : null) ?? Library(key);
                    if (m) slots[i] = m;
                }
                r.sharedMaterials = slots;
            }
            return pivot;
        }

        /// <summary>The first renderer under `root` whose name starts with `name` ("Face" finds "Face.001"), or null.</summary>
        public static Renderer Part(Transform root, string name)
        {
            if (root == null) return null;
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
                if (r.name.StartsWith(name, StringComparison.Ordinal)) return r;
            return null;
        }
    }
}
