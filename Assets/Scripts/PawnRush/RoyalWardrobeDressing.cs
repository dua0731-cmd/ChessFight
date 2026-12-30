using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.Rendering;
using R = ChessFight.Network.RoyalWardrobeRules;

namespace ChessFight.PawnRush
{
    // The royal wardrobe's models laid over the grey box in Play (R1154; the user approved the room's concept art on 2026-12-25, "옷방은
    // 지금 컨셉 아트 마음에 들어 … 바로 제작 진행해줘", and its pieces, made with the free local 3D kit; ArtSource/PawnRush/RoyalWardrobe/
    // PLAN.md). RoyalWardrobeBuilder adds this to the built Content (Play only). Every position, collider, pivot, timing and online
    // byte stays the builder's: a covered grey piece only stops drawing (its renderer off, its collider kept). The rook rampart's way
    // (RookRampartDressing, R1153).
    //
    // The models are generated pieces (the map pipeline: concept picture, 3D by AI, made light), joined by rule into the walls'
    // wardrobes, the ceiling, the closets, the chests and the machines on the grey box's own numbers: ArtSource/PawnRush/
    // RoyalWardrobe/join (unity.py wrote everything under Resources/RoyalWardrobe and Art/RoyalWardrobe but the book "meets", meets.py). Where each stands is its
    // table too, Resources/RoyalWardrobe/dressing.txt, read off the same grey box:
    //     model <name> <x> <y> <z> <yaw> <flip 0/1> <shadow 0/1> <path>    a model on a built object (its path under Content, "#n"
    //                                                                      behind it: the n-th of that path; "-": Content), in
    //                                                                      that object's frame; it moves and stretches with it
    //     grey <model or *> <name>                                         a grey piece the model covers; a '#' at its end
    //                                                                      stands for any number
    //     move <x> <y> <z> <path>                                          a cue's ball set that far aside, onto the post or cup
    //                                                                      the models have for it (nobody touches it)
    // One mesh is drawn in many places (a wardrobe bay, a garment set, a ladder): the FBX files under Models/ hold every model once,
    // as an object of its name, and the same under LOD/ for its far copy.
    //
    // What moves by itself is not in the table: the king's robe on the ironing board, whose folds rise and flatten under the irons
    // (RoyalWardrobeRobe), and the scent, single drops of water (RoyalWardrobeDrops): the map's maker's two wishes. The cue balls keep
    // what they say but shine in a red and a green of this room's own (RW_LampGreen, RW_LampRed); the glass shade of a closet's signal
    // lamp takes the colour of the ball inside it, and the squeeze bulb of a scent bottle, which
    // the concept art has behind the nozzle, is squeezed as the grey one in the maid's other hand is.
    //
    // Materials: an FBX slot "RW | cloth" (Unity imports it as "RW _ cloth") is drawn with Resources/RoyalWardrobe/Materials/
    // RW_Cloth; an unknown slot keeps the FBX's own material, so a gap shows.
    //
    // Weight: a model with a far copy changes to it LodSwitch metres away times the LOD bias (big ones later); what is small on the screen is
    // not drawn at all.
    [DefaultExecutionOrder(1000)]
    public sealed class RoyalWardrobeDressing : MonoBehaviour
    {
        const string Folder = "RoyalWardrobe/", MaterialFolder = Folder + "Materials/RW_";
        static readonly string[] Books = { "hall", "clothes", "course", "meets" };
        // The model of a signal lamp's glass shade: it hangs on the cue ball it stands round.
        const string ShadeModel = "signal_shade";
        // The model of a scent bottle's squeeze bulb: beside the grey bulb it follows, not on it, so that it is squeezed about its own middle.
        const string BulbModel = "bulb";

        // Off: the grey box as the builder made it (a switch for comparing). LodOn off: every model drawn whole.
        public static bool Enabled = true, LodOn = true;
        // A model changes to its far copy when it is this far, at LOD bias 1 (PC quality: bias 2, so about 40 m); one much bigger than
        // LodBig, which is still seen well from there (a maid of 16 m, a chest), later: LodSizes metres more for every metre over it.
        public static float LodSwitch = 20f, LodBig = 4f, LodSizes = 5f;
        // The model's height on the screen (a share of the screen's) under which it is not drawn, before the LOD bias.
        public static float CullBelow = .012f;
        const float LodFov = 60f;

        // One model as the FBX files hold it: its mesh, its materials, and how Unity's import turned and scaled it.
        sealed class Look
        {
            public Mesh mesh;
            public Material[] materials;
            public Quaternion turn;
            public Vector3 scale;
            public long triangles;
        }

        // A signal lamp: the grey box's ball that shows the cue, and the glass round it.
        sealed class Shade
        {
            public Renderer ball, glass;
            public Material unlit, now;
        }

        readonly List<Shade> shades = new List<Shade>();
        // The balls of the grey box's cues: in this dark room its red and green, made for daylight, both burn out to white.
        readonly List<Renderer> balls = new List<Renderer>();
        Material greyGo, greyStop, go, stop;
        readonly List<(Transform grey, Transform ours)> bulbs = new List<(Transform, Transform)>();
        readonly Dictionary<string, Material> materials = new Dictionary<string, Material>();
        readonly Dictionary<string, Look> near = new Dictionary<string, Look>(), far = new Dictionary<string, Look>();
        readonly Dictionary<string, Transform> hosts = new Dictionary<string, Transform>();

        /// <summary>The grey pieces the models covered, and the models with a far copy.</summary>
        public readonly List<Renderer> Covered = new List<Renderer>();
        public readonly List<LODGroup> Lods = new List<LODGroup>();
        public int Models { get; private set; }
        /// <summary>The king's robe on the ironing board (null: its file is missing).</summary>
        public RoyalWardrobeRobe Robe { get; private set; }
        public string Missing { get; private set; } = "";
        /// <summary>Everything as it stands, near and far, in triangles.</summary>
        public long Near { get; private set; }
        public long Far { get; private set; }

        void Start()
        {
            if (!Enabled) return;
            var table = Resources.Load<TextAsset>(Folder + "dressing");
            if (table == null) return;
            foreach (var book in Books)
            {
                Read(Folder + "Models/" + book, near);
                if (LodOn) Read(Folder + "Models/LOD/" + book + "_LOD1", far);
            }
            var there = new HashSet<string> { "*" };
            var lacking = new HashSet<string>();
            var grey = new HashSet<string>();
            foreach (var raw in table.text.Split('\n'))
            {
                var line = raw.Trim();
                if (line.StartsWith("model ", StringComparison.Ordinal))
                {
                    var w = line.Split(new[] { ' ' }, 9);
                    if (w.Length < 9 || !near.ContainsKey(w[1])) { lacking.Add(w.Length > 1 ? w[1] : line); continue; }
                    var host = Host(w[8]);
                    if (host == null) { lacking.Add(w[1] + " on " + w[8]); continue; }
                    Stand(w[1], host, new Vector3(Number(w[2]), Number(w[3]), Number(w[4])), Number(w[5]), w[6] == "1", w[7] == "1");
                    there.Add(w[1]);
                }
                else if (line.StartsWith("grey ", StringComparison.Ordinal))
                {
                    var w = line.Split(new[] { ' ' }, 3);
                    if (w.Length == 3 && there.Contains(w[1])) grey.Add(w[2]);
                }
                else if (line.StartsWith("move ", StringComparison.Ordinal))
                {
                    var w = line.Split(new[] { ' ' }, 5);
                    var ball = w.Length == 5 ? Host(w[4]) : null;
                    if (ball != null) ball.localPosition += new Vector3(Number(w[1]), Number(w[2]), Number(w[3]));
                    else lacking.Add(line);
                }
            }
            if (Models == 0) return;
            Cover(transform, grey);
            foreach (var cue in GetComponentsInChildren<VaultCue>(true))
                if (!cue.IsText && cue.TryGetComponent<MeshRenderer>(out var ball)) balls.Add(ball);
            (greyGo, greyStop, go, stop) = (RoyalVaultLook.CueGreen, RoyalVaultLook.CueRed, Library("RW lamp green"), Library("RW lamp red"));
            if (go == null || stop == null) { lacking.Add("lamp glass"); balls.Clear(); }
            Material velvet = Library("RW claret"), hem = Library("RW robe"), water = Library("RW drop");
            Robe = velvet != null && hem != null ? RoyalWardrobeRobe.Lay(transform, velvet, hem) : null;
            if (Robe == null) lacking.Add("robe");
            foreach (var bottle in GetComponentsInChildren<WardrobeSpray>(true))
                if (water != null) RoyalWardrobeDrops.Hang(bottle, water);
                else lacking.Add("drops");
            foreach (var tray in GetComponentsInChildren<WardrobeScent>(true))
                for (int i = 0; i < R.BottleCount && water != null; i++)
                    if (RoyalWardrobeDrops.Hang(tray, i, water) == null) lacking.Add("tray drops");
            Missing = string.Join(", ", lacking);
            Debug.Log("[왕실 옷방 입히기] 모델 " + Models + "개 · 덮은 회색 상자 " + Covered.Count + "개 · 삼각형 " + Near.ToString("N0") + " (멀리서 " + Far.ToString("N0")
                      + ")" + (Missing.Length > 0 ? " · 없는 것: " + Missing : ""));
        }

        // A signal lamp's glass shows the cue as its ball does; dark while the ball is not drawn (off, or between two blinks). A bulb is
        // squeezed as the grey one is.
        void LateUpdate()
        {
            foreach (var ball in balls)
            {
                if (ball == null || !ball.enabled) continue;
                var said = ball.sharedMaterial;     // VaultCue paints it only when the cue changes
                if (said == greyGo) ball.sharedMaterial = go;
                else if (said == greyStop) ball.sharedMaterial = stop;
            }
            foreach (var s in shades)
            {
                if (s.ball == null || s.glass == null) continue;
                var want = s.ball.enabled ? s.ball.sharedMaterial : s.unlit;
                if (s.now == want) continue;
                s.glass.sharedMaterial = s.now = want;
            }
            foreach (var (grey, ours) in bulbs)
                if (grey != null && ours != null) ours.localScale = grey.localScale;
        }

        static float Number(string s) => float.Parse(s, NumberStyles.Float, CultureInfo.InvariantCulture);

        // ------------------------------------------------------------------ the models

        void Read(string path, Dictionary<string, Look> into)
        {
            var fbx = Resources.Load<GameObject>(path);
            if (fbx == null) return;
            foreach (var filter in fbx.GetComponentsInChildren<MeshFilter>(true))
            {
                if (filter.sharedMesh == null || !filter.TryGetComponent<MeshRenderer>(out var r)) continue;
                var look = new Look { mesh = filter.sharedMesh, materials = Painted(r.sharedMaterials), turn = Quaternion.identity, scale = Vector3.one };
                for (var t = filter.transform; t != null; t = t.parent)
                {
                    look.turn = t.localRotation * look.turn;
                    look.scale = Vector3.Scale(t.localScale, look.scale);
                }
                for (int i = 0; i < look.mesh.subMeshCount; i++) look.triangles += look.mesh.GetIndexCount(i) / 3;
                into[filter.name] = look;
            }
        }

        Material[] Painted(Material[] mats)
        {
            for (int i = 0; i < mats.Length; i++)
            {
                var ours = mats[i] != null ? Library(mats[i].name) : null;
                if (ours != null) mats[i] = ours;
            }
            return mats;
        }

        // "RW _ marble cream", "RW | marble cream" -> RW_MarbleCream.
        Material Library(string slot)
        {
            slot = slot.Replace(" (Instance)", "").Trim();
            if (!slot.StartsWith("RW", StringComparison.Ordinal)) return null;
            if (materials.TryGetValue(slot, out var m)) return m;
            string name = "";
            foreach (var word in slot.Substring(2).Split(new[] { ' ', '_', '|' }, StringSplitOptions.RemoveEmptyEntries))
                name += char.ToUpperInvariant(word[0]) + word.Substring(1);
            return materials[slot] = Resources.Load<Material>(MaterialFolder + name);
        }

        // ------------------------------------------------------------------ standing them

        // "RW ring 2", "RW hall/RW hall maids/RW hall maid#3", "-".
        Transform Host(string path)
        {
            if (path == "-") return transform;
            if (hosts.TryGetValue(path, out var known)) return known;
            var at = transform;
            int n = 0, sharp = path.LastIndexOf('#');
            var names = (sharp < 0 ? path : path.Substring(0, sharp)).Split('/');
            if (sharp >= 0) n = int.Parse(path.Substring(sharp + 1), CultureInfo.InvariantCulture);
            for (int i = 0; i < names.Length && at != null; i++) at = Child(at, names[i], i == names.Length - 1 ? n : 0);
            return hosts[path] = at;
        }

        static Transform Child(Transform parent, string name, int n)
        {
            for (int i = 0; i < parent.childCount; i++)
            {
                var c = parent.GetChild(i);
                if (c.name == name && n-- == 0) return c;
            }
            return null;
        }

        // The FBX is written -Z forward, Y up: a half turn about y lands Blender's x, y, z on Unity's x, z, y (RookRampartDressing). A
        // flipped model is its own mirror image, left for right.
        void Stand(string model, Transform host, Vector3 at, float yaw, bool flip, bool shadow)
        {
            var look = near[model];
            if (model == BulbModel)
            {
                var middle = new GameObject("bulb about its middle (model)").transform;
                middle.SetParent(host.parent, false);
                middle.localPosition = host.localPosition + host.localRotation * at;
                middle.localRotation = host.localRotation;
                bulbs.Add((host, middle));
                host = middle;
                at = Vector3.zero;
            }
            var view = Draw(model + " (model)", host, look, shadow);
            var t = view.transform;
            t.localPosition = at;
            t.localRotation = Quaternion.Euler(0f, yaw + 180f, 0f) * look.turn;
            t.localScale = flip ? new Vector3(-look.scale.x, look.scale.y, look.scale.z) : look.scale;
            Models++;
            Near += look.triangles;
            // Not under the ball any more, or the cue would hide the glass together with it (VaultCue paints what hangs under it).
            if (model == ShadeModel && host.TryGetComponent<Renderer>(out var ball))
            {
                t.SetParent(host.parent, true);
                shades.Add(new Shade { ball = ball, glass = view, unlit = view.sharedMaterial });
            }
            if (!far.TryGetValue(model, out var less)) { Far += look.triangles; return; }
            Far += less.triangles;
            var small = Draw("far (model)", t, less, shadow);
            var group = view.gameObject.AddComponent<LODGroup>();
            group.SetLODs(new[] { new LOD(.5f, new Renderer[] { view }), new LOD(CullBelow, new Renderer[] { small }) });
            group.RecalculateBounds();
            // Unity weighs the group's local size by its largest scale (FBX objects come in at 100).
            var s = t.lossyScale;
            float size = group.size * Mathf.Max(Mathf.Abs(s.x), Mathf.Abs(s.y), Mathf.Abs(s.z));
            float height = size / (2f * Mathf.Max(LodSwitch, LodSizes * (size - LodBig)) * Mathf.Tan(LodFov * .5f * Mathf.Deg2Rad));
            group.SetLODs(new[] { new LOD(Mathf.Clamp(height, CullBelow + .001f, .99f), new Renderer[] { view }), new LOD(CullBelow, new Renderer[] { small }) });
            Lods.Add(group);
        }

        static MeshRenderer Draw(string name, Transform under, Look look, bool shadow)
        {
            var go = new GameObject(name);
            go.transform.SetParent(under, false);
            go.AddComponent<MeshFilter>().sharedMesh = look.mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterials = look.materials;
            r.shadowCastingMode = shadow ? ShadowCastingMode.On : ShadowCastingMode.Off;
            return r;
        }

        // ------------------------------------------------------------------ the grey pieces

        static bool IsModel(Transform t) => t.name.EndsWith(" (model)", StringComparison.Ordinal);

        void Cover(Transform t, HashSet<string> names)
        {
            if (IsModel(t)) return;
            // The grey box's words in the air go with it, as the user had it on the finished maps (the clock tower 12-20 "글 안내 지워").
            if (t.TryGetComponent<MeshRenderer>(out var r) && r.enabled && (names.Contains(Numberless(t.name)) || t.TryGetComponent<TextMesh>(out _)))
            {
                r.enabled = false;
                Covered.Add(r);
            }
            for (int i = 0; i < t.childCount; i++) Cover(t.GetChild(i), names);
        }

        // "RW ring band 12" -> "RW ring band #".
        static string Numberless(string name)
        {
            int end = name.Length;
            while (end > 0 && char.IsDigit(name[end - 1])) end--;
            return end == name.Length ? name : name.Substring(0, end) + "#";
        }
    }
}
