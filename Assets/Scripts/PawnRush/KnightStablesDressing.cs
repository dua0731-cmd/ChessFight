using System;
using System.Collections.Generic;
using UnityEngine;

namespace ChessFight.PawnRush
{
    // The knight stables' models laid over the grey box in Play (seoungtest, 12-12, the user: "나이트 마구간 전부 유니티에
    // 넣어줘"). Every place comes from the zones' own rules: ArtSource/PawnRush/KnightStables/Rules/ks_unity_export.py runs
    // Z1 - Z3's rules scripts in Blender and writes each model as the rules shape it (fitted, turned, opened) to
    // Resources/KnightStables/Models/<zone>/<asset>/<asset>.fbx and every place as a matrix in the section's frame to
    // Resources/KnightStables/ks_dressing.json. KnightStablesBuilder.Build calls DressNow just before the content wakes, so
    // every device is still at its reference pose, the pose the rules measured.
    //
    // Nothing of the course changes: positions, colliders, timings stay the builder's. A model only draws.
    //  - Each of a model's meshes rides the grey-box piece it overlaps best (the bucking knight's neck rides its head, a
    //    bale its hay column, a lid its hatch): when that piece moves the mesh moves with it, when it is hidden or switched
    //    off the mesh hides.
    //  - A grey-box piece a model took the place of (12-12, the user: "모델링으로 교체 된 건 코드로 된 박스 제거 해") stops
    //    drawing: a quarter or more of it (16 of 4 x 4 x 4 points through it) inside the models' own boxes, turned
    //    with them; and a moving figure most of which a model replaced goes whole. Its mesh
    //    is taken away; its renderer, collider and every switch the devices use stay. Never covered: the warning colours
    //    (red, the shadows, arrows, rest / down marks) and the floors one walks on. When a device gives it another material (a warning: the
    //    upset knight's red ears, a bale held up red) the piece draws again and the meshes riding it hide until it is back.
    //  - Bales inside a still stack (another bale on each side and on top) are left out: nothing can see them.
    // Materials: a model folder holding the local 3D kit's set (<...>_BaseColor, _Normal, _MetallicSmoothness) is drawn with
    // one URP Lit material made from it; otherwise the FBX keeps what Unity imported (the Blender-built props' textures).
    public sealed partial class KnightStablesDressing : MonoBehaviour
    {
        public const string Folder = "KnightStables/", Placements = Folder + "ks_dressing", ModelFolder = Folder + "Models/";
        const string Bale = "Z1/Z1_A01_hay_bale";

        // Off: the grey box as the builder made it (a switch for comparing). CoverGreyBox off: the models over a grey box
        // that still draws.
        public static bool Enabled = true;
        public static bool CoverGreyBox = true;

        [Serializable] sealed class PlaceData { public string m; public float[] x; }
        [Serializable] sealed class FileData { public PlaceData[] places; }

        sealed class Host
        {
            public Renderer renderer;
            public MeshFilter filter;
            public Bounds box;
            public bool moving;
            public Material material;      // its material when dressed (another one: a warning is showing)
            public Mesh mesh;               // its mesh, kept while it is covered
            public bool covered, warning;
            public bool glow, glowShown;    // its warning shown on its models (KnightStablesDressing.Warn.cs)
            public float glowSince;
            public List<Renderer> views;    // the models riding it (gathered once)
            // R1232: read once a round of Follow, however many models ride it
            public int readAt;
            public bool shows;
            public Vector3 at;
            public Quaternion turn;
        }

        sealed class Rider
        {
            public Transform part;
            public Host host;
            public Vector3 pos;
            public Quaternion rot;
            public Renderer[] renderers;
            public bool shown = true;
            public bool put;                // it lies where its host last put it...
            public Vector3 putAt;           // ...with its host here
            public Quaternion putTurn;
        }

        int follows;

        readonly Dictionary<string, GameObject> prefabs = new Dictionary<string, GameObject>();
        readonly Dictionary<string, Material> materials = new Dictionary<string, Material>();
        readonly List<Rider> riders = new List<Rider>();
        // Moving figures a model rides as a whole (a saddled horse on a bucking knight): only these go whole when covered.
        readonly HashSet<Transform> replaced = new HashSet<Transform>();
        readonly List<Host> watched = new List<Host>();
        bool dressed;

        public int Models { get; private set; }
        public int Covered { get; private set; }
        public int Missing { get; private set; }

        public void DressNow()
        {
            if (dressed || !Enabled) return;
            dressed = true;
            var text = Resources.Load<TextAsset>(Placements);
            if (text == null) { Debug.LogWarning("[나이트 마구간 입히기] " + Placements + " 없음: 회색 상자 그대로"); return; }
            var data = JsonUtility.FromJson<FileData>(text.text);
            if (data?.places == null) return;

            var hosts = GreyBox();
            var placed = new List<(string key, Transform root)>();
            // the yard's barrels, crates, hay stacks and trough the placements never had (R1072 12-18, YardProps.cs)
            var places = new List<PlaceData>(data.places);
            places.AddRange(YardProps(hosts, data.places));
            foreach (var p in places)
            {
                if (Replaced(p.m)) continue;   // the exit arch and the merlons: clock tower stone (KnightStablesDressing.Walls.cs)
                if (Dropped(p)) { dropped++; continue; }   // the user's 12-16 fixes (KnightStablesDressing.Hay.cs)
                try
                {
                    var root = Place(p);
                    if (root != null) placed.Add((p.m, root));
                    if (root != null && Lunger(p, out int neck)) lungers[root] = neck;   // 12-16 2nd: it lunges (Hay.cs)
                }
                catch (Exception e) { Debug.LogException(e, this); }
            }
            int culled = CullHiddenBales(placed, hosts);
            var parts = new List<MeshFilter>();
            foreach (var (_, root) in placed)
                if (root != null)
                {
                    int first = riders.Count;
                    foreach (var f in root.GetComponentsInChildren<MeshFilter>(true))
                    {
                        var b = WorldBox(f);
                        if (b.size == Vector3.zero) continue;
                        parts.Add(f);
                        Ride(f, b, hosts);
                    }
                    KeepTogether(first);
                }
            if (CoverGreyBox) Cover(hosts, parts);
            int thrown = HayThrows(placed);        // the hay stair's thrown rows as bale models (R1072 12-16, KnightStablesDressing.Hay.cs)
            HideMarks();                           // and the landing's green rest mark
            RoofLanding(placed);                   // the forge roof's landing in stone, the stair's slab end gone (R1072 12-17)
            bool flume = FlumeDeck(placed);        // the ramp's blue slab gone under the flume model (R1072 12-17)
            int horses = RigHorses(placed);        // the horses with bones, their clips on the devices' clocks (R1072 12-17, Horses.cs)
            int lunging = AttachLungers();         // the stall horses lunge out in place of the long necks (12-16 2nd)
            HideNecks();
            FloorPictures(hosts);
            StrawLanding(hosts);                   // the hay landing a thick straw floor (12-16 2nd, KnightStablesDressing.Hay.cs)
            Walls(hosts);                          // the stone walls in the clock tower's stone (R1072 12-16, KnightStablesDressing.Walls.cs)
            KnightStablesPeople.Make(transform, Load(GroomPole), Library(GroomPole));   // zone 1's hands as rigged people (R1072 Z1, KnightStablesPeople.cs; the brooms' handles the groom's pole, 12-18)
            KnightStablesCloth.Make(transform);    // zone 1's banner cloths (R1072 Z1, KnightStablesCloth.cs)
            KnightStablesPeopleZ3.Make(transform); // zone 3's horse masters, rigged (R1072 Z3, KnightStablesPeopleZ3.cs)
            KnightStablesClothZ3.Make(transform);  // zone 3's banner and pennant cloths (R1072 Z3, KnightStablesClothZ3.cs)
            AttachLods(placed);                    // far views of the models with a LOD1 (R1072 Z1, KnightStablesDressing.Lod.cs)
            StoneTone(placed);                     // and the models' own stone in the walls' cream (R1072 12-17, Walls.cs; after the LOD1s, which wear their own copies)
            KnightStablesWayDecals.Make(transform); // the way as flowing gold decal chevrons (R1072 Z1, KnightStablesWayDecals.cs)
            SpreadGreyBoxes(hosts);                // grey boxes in one plane stand apart (R1072 12-16, KnightStablesDressing.ZFix.cs)
            ApplyZFix();                           // and the models' faces over each other (R1072 12-16, KnightStablesDressing.ZFix.cs)
            TackGroom();                           // the tack wall's groom at its foot with the long pole (R1072 12-17, Groom.cs; after the LODs and the face fixes, so he carries the harness where it hangs)
            foreach (var h in hosts)
                if (h.covered || h.moving) watched.Add(h);
            QuietEars();                           // the grey knights' ears: the saddled horses' own go red (12-17, Horses.cs)
            KnightStablesFx.Make(this);            // the warnings on the models and floors, the effects (R1072 12-17, KnightStablesFx.cs)
            KnightStablesLighting.AddTo(gameObject); // the stables' own light: sun share, ambient, grade, light volumes (R1072 12-17, Play only)
            if (flume) Flume = KnightStablesFlume.Make(transform);   // and the water running down it (R1072 12-17, KnightStablesFlume.cs)
            foreach (var (key, root) in placed)                       // the bucking stalls' strands as particles that pieces press down (R1072 12-17, KnightStablesStraw.cs)
                if (key == "Z3/Z3_A19_stall_straw" && root != null) { KnightStablesStraw.Make(transform, root); break; }
            var hayHeaps = new List<Transform>();                     // the stalls' hay heaps as loose straw, thrown up by a landing (R1072 12-18, KnightStablesHayHeap.cs)
            foreach (var (key, root) in placed)
                if (key == "Z1/Z1_A10_hay_heap" && root != null) hayHeaps.Add(root);
            KnightStablesHayHeap.Make(transform, hayHeaps);
            var tackWall = GetComponentInChildren<TackWall>(true);   // the hooked harness without the warm glow (R1072 12-18, "마구 금빛 연출 지워주고")
            if (tackWall != null) tackWall.PlainHook = true;
            KnightStablesHorseHide.Make(transform);                 // a horse the camera is inside is not drawn for it (R1072 12-18, KnightStablesHorseHide.cs)
            KnightStablesTrainerFlag.Make(transform);                 // the training knights' flags as war flags of cloth, hoisted and cracking open (R1072 12-18, KnightStablesTrainerFlag.cs)
            // R1072 12-17 (the user: "아직 계단이 제거가 안됐고"): the ditch's ramp is gone from the builder (its water ends
            // the run, KnightStablesBuilder.Course), but the ditch model draws its own boards over it (Z2_R05_ditch_ramp).
            foreach (var (key, root) in placed)
                if (key == "Z2/Z2_R05_ditch" && root != null)
                    foreach (var t in root.GetComponentsInChildren<Transform>(true))
                        if (t.name.StartsWith("Z2_R05_ditch_ramp", StringComparison.Ordinal)) t.gameObject.SetActive(false);
            Debug.Log("[나이트 마구간 입히기] 모델 " + Models + "개 · 안 보이는 건초 " + culled + "개 뺌 · 덮은 회색 상자 " + Covered + "개"
                      + (Missing > 0 ? " · 아직 없는 FBX " + Missing + "곳" : "")
                      + " · 뺀 모델 " + dropped + "곳 · 던지는 건초 모델 " + thrown + "개 · 돌진하는 말 " + lunging + "마리 · 뼈대 말 " + horses + "마리");
            if (keptOff.Count > 0) Debug.Log("[나이트 마구간 입히기] 움직이는 기물에 안 태운 바닥 · 큰 조각 " + keptOff.Count + "개: " + string.Join(", ", keptOff));
        }

        // ------------------------------------------------------------------ placing

        Transform Place(PlaceData p)
        {
            var prefab = Load(p.m);
            if (prefab == null) { Missing++; return null; }
            var x = p.x;
            var c0 = new Vector3(x[0], x[4], x[8]);
            var c1 = new Vector3(x[1], x[5], x[9]);
            var c2 = new Vector3(x[2], x[6], x[10]);
            var scale = new Vector3(c0.magnitude, c1.magnitude, c2.magnitude);
            if (Vector3.Dot(Vector3.Cross(c0, c1), c2) < 0f) scale.x = -scale.x;
            var root = new GameObject(prefab.name + " (model)").transform;
            root.SetParent(transform, false);
            root.localPosition = new Vector3(x[3], x[7], x[11]);
            root.localRotation = Quaternion.LookRotation(c2 / Mathf.Max(scale.z, 1e-6f), c1 / Mathf.Max(scale.y, 1e-6f));
            root.localScale = scale;
            var go = Instantiate(prefab, root, false);
            go.name = prefab.name;
            foreach (var col in go.GetComponentsInChildren<Collider>(true))   // the builder keeps the colliders
                if (Application.isPlaying) Destroy(col); else DestroyImmediate(col);
            var mat = Library(p.m);
            var own = Pictures(p.m);
            if (mat != null || own != null)
                foreach (var r in go.GetComponentsInChildren<Renderer>(true))
                {
                    var mats = r.sharedMaterials;
                    for (int i = 0; i < mats.Length; i++) mats[i] = Slot(own, mats[i]) ?? mat ?? mats[i];
                    r.sharedMaterials = mats;
                }
            Still(go);
            Models++;
            return root;
        }

        // R1072 (12-13): a rigged model (the trainer: the flag yard's drill instructor) stands still here - each skinned
        // mesh baked in its pose to a plain mesh beside it, so it rides and covers as every other model does.
        static void Still(GameObject go)
        {
            foreach (var smr in go.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (smr.sharedMesh == null) continue;
                var mesh = new Mesh { name = smr.sharedMesh.name + " (still)" };
                smr.BakeMesh(mesh, false);
                var t = new GameObject(smr.name + " (still)").transform;
                t.SetParent(smr.transform.parent, false);
                t.localPosition = smr.transform.localPosition;
                t.localRotation = smr.transform.localRotation;
                t.localScale = smr.transform.localScale;
                t.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
                t.gameObject.AddComponent<MeshRenderer>().sharedMaterials = smr.sharedMaterials;
                smr.enabled = false;
            }
        }

        GameObject Load(string key)
        {
            if (prefabs.TryGetValue(key, out var go)) return go;
            if (key.StartsWith("@", StringComparison.Ordinal))   // another place's model, its folder's first model
            {
                var found = Resources.LoadAll<GameObject>(Dir(key));
                return prefabs[key] = found.Length > 0 ? found[0] : null;
            }
            string asset = key.Substring(key.LastIndexOf('/') + 1);
            return prefabs[key] = Resources.Load<GameObject>(ModelFolder + key + "/" + asset);
        }

        // R1072 (12-13): a key starting with @ names a Resources folder of another place (the stables' trainer is the flag
        // yard's drill instructor, @FlagDrillYard/Models/Z1/Z1_A15_drill_instructor); any other key a folder in ModelFolder.
        static string Dir(string key) => key.StartsWith("@", StringComparison.Ordinal) ? key.Substring(1) : ModelFolder + key;

        // The kit's texture set in the model's folder, as one URP Lit material (cached per model).
        Material Library(string key)
        {
            if (materials.TryGetValue(key, out var m)) return m;
            Texture2D albedo = null, normal = null, ms = null, other = null;
            foreach (var t in Resources.LoadAll<Texture2D>(Dir(key)))
            {
                // R1072 12-18: <asset>_rigged_* is the rebuilt rigged skin's own set (RiggedLibrary), not the still model's
                if (t.name.Contains(RiggedSet)) continue;
                if (t.name.EndsWith("_BaseColor", StringComparison.Ordinal)) albedo = t;
                else if (t.name.EndsWith("_Normal", StringComparison.Ordinal)) normal = t;
                else if (t.name.EndsWith("_MetallicSmoothness", StringComparison.Ordinal)) ms = t;
                else other = t;
            }
            // A hand-built model (the hay heap, the hay rack: one plain colour picture, z1_simple_hay) has that picture as
            // its colour; left to the FBX's own imported material it came out dark with shiny yellow spots (12-12).
            if (albedo == null) albedo = other;
            var shader = albedo != null ? Shader.Find("Universal Render Pipeline/Lit") : null;
            if (shader == null) return materials[key] = null;
            m = new Material(shader) { name = "KS_" + key.Substring(key.LastIndexOf('/') + 1), enableInstancing = true };
            m.SetTexture("_BaseMap", albedo);
            m.SetColor("_BaseColor", Color.white);
            if (normal != null) { m.SetTexture("_BumpMap", normal); m.EnableKeyword("_NORMALMAP"); }
            if (ms != null) { m.SetTexture("_MetallicGlossMap", ms); m.EnableKeyword("_METALLICSPECGLOSSMAP"); m.SetFloat("_Smoothness", 1f); }
            else m.SetFloat("_Smoothness", .3f);
            return materials[key] = m;
        }

        // R1095 (12-13): a hand-built model with several pictures and no kit set (wood and iron, slate and boards: z1_simple_wood,
        // z1_r1095_slate, ...) has one material per picture, each slot taking the picture its material is named for - not
        // the one picture Library picks for every slot. Null: a kit set or a single picture (Library's material as before).
        readonly Dictionary<string, Dictionary<string, Material>> pictures = new Dictionary<string, Dictionary<string, Material>>();

        Dictionary<string, Material> Pictures(string key)
        {
            if (pictures.TryGetValue(key, out var d)) return d;
            var all = Resources.LoadAll<Texture2D>(Dir(key));
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (all.Length < 2 || shader == null) return pictures[key] = null;
            foreach (var t in all)
                if (t.name.EndsWith("_BaseColor", StringComparison.Ordinal)) return pictures[key] = null;
            d = new Dictionary<string, Material>();
            foreach (var t in all)
            {
                // R1072 (12-13): <picture>_Normal beside a picture is its normal map, not a material of its own.
                if (t.name.EndsWith("_Normal", StringComparison.Ordinal)) continue;
                bool iron = t.name.Contains("iron");
                var m = new Material(shader) { name = "KS_" + t.name, enableInstancing = true };
                m.SetTexture("_BaseMap", t);
                m.SetColor("_BaseColor", Color.white);
                m.SetFloat("_Metallic", iron ? .6f : 0f);
                m.SetFloat("_Smoothness", iron ? .45f : t.name.Contains("slate") ? .4f : t.name.Contains("sand") ? .08f
                                          : t.name.Contains("wet") ? .62f : .25f);
                foreach (var n in all)
                    if (n.name == t.name + "_Normal") { m.SetTexture("_BumpMap", n); m.EnableKeyword("_NORMALMAP"); }
                if (t.name.Contains("water")) m = Water(m);
                d[t.name] = m;
            }
            return pictures[key] = d;
        }

        // The picture whose name the slot's imported material carries (the longest that fits: z1_simple_wood_in before
        // z1_simple_wood).
        static Material Slot(Dictionary<string, Material> own, Material slot)
        {
            if (own == null || slot == null) return null;
            Material best = null;
            int length = 0;
            foreach (var kv in own)
                if (kv.Key.Length > length && slot.name.StartsWith(kv.Key, StringComparison.Ordinal)) { best = kv.Value; length = kv.Key.Length; }
            return best;
        }

        // ------------------------------------------------------------------ floor pictures

        // R1095 (12-13, the user: "바닥 재질 코덱스에 요청해서 받아와" · "받으면 알아서 적용 해"): a grey floor piece named here
        // draws its zone's Codex floor picture (Resources/KnightStables/Floors/<zone>/) instead of its flat colour. Only the
        // look changes: collider, size, the warnings and lines over it stay. Name: the piece's name, exact, or ending in a
        // space for every piece starting with it. Tile: metres one picture covers, laid in the world's x / z so strips and
        // neighbours run on without a seam; 0: the whole picture once over the piece's top (a pad).
        static readonly (string name, string picture, float tile, float smooth)[] Floors =
        {
            ("KS ditch floor", "Z2/Z2_F3_ditch_bed", 4f, .35f),
            ("KS yard south", "Z2/Z2_F4_yard_paving", 4f, .15f),
            ("KS yard north", "Z2/Z2_F4_yard_paving", 4f, .15f),
            ("KS yard north end", "Z2/Z2_F4_yard_paving", 4f, .15f),   // the court before the wing-end tower (12-13, the user: "남은 블록아웃 바닥도 재질 입혀")
        };

        const string FloorFolder = Folder + "Floors/";

        // R1072 12-17 (the user, two pictures of the top of the forge stair: "나이트 마구간 여기 블록 아웃으로 된 부분 교체 해"
        // · "아직 그대로야"): two grey-box pieces showed there under the models -
        //  - "KS roof landing", the 9.5 x 3 m deck at the stair's top, still the rest mark's mint green: it takes the stone
        //    of the tower walk's flags (PR_KS_Floor_Z3TowerWalk, world-tiled; the user: "색을 돌색으로 맞춰" - first planks,
        //    then stone), its landing rails being boarded already (Z2_R09_forge_stair_landing_rails);
        //  - "KS forge stair", the ramp's 3.5 m slab, whose low edge runs 1.2 m north of the stair model's end (z 44 ->
        //    45.16) and stood under the landing as a slate-grey block: where the stair model is laid it draws the whole stair
        //    (stone body from the ground, paving 1.5 cm over the ramp), so the slab stops drawing - its mesh goes, as a
        //    covered piece's does (Cover). Not its renderer: the stair model's parts ride the slab (Ride) and show only
        //    while their host's renderer is on (Follow), so switching it off took the whole stair away with it (the user,
        //    a picture of the stair's foot: "여기 위로 올라가는 바닥이 사라졌어").
        // Only the look: both pieces keep their colliders, CourseFloor and size.
        const string LandingStone = "PR_KS_Floor_Z3TowerWalk", StairModel = "Z2/Z2_R09_forge_stair";

        void RoofLanding(List<(string key, Transform root)> placed)
        {
            bool stair = false;
            foreach (var (key, root) in placed) stair |= key == StairModel && root != null;
            var stone = Resources.Load<Material>(LandingStone);
            foreach (var r in GetComponentsInChildren<MeshRenderer>(true))
            {
                if (r.name == "KS roof landing" && stone != null) r.sharedMaterial = stone;
                else if (r.name == "KS forge stair" && stair && r.TryGetComponent<MeshFilter>(out var f)) f.sharedMesh = null;
            }
        }

        // R1072 12-17 (the user, a picture of the light blue ramp from the loft: "파란색 미끄럼틀을 모델로 교체 해주고 여기는
        // 물을 흘려 보낼 거야 천수방정식과 입자 25만개를 해서 흘려 보내는 물 표현을 사실적으로 묘사해"): "KS loft ramp"
        // kept the way-down blue (M_ClockDown is in Keep, so no model covered it). Where the flume model is laid
        // (Z1_B09c_ramp_flume: boards along the slope, its sides and underside, the inlet slot with its header box and pipe,
        // the grate over its pit) the slab stops drawing - its mesh goes, its renderer stays on for the parts riding it,
        // as the forge stair's above - and the water runs down it (KnightStablesFlume, made last in DressNow so nothing
        // after it takes its renderers for grey-box pieces). The slab keeps its collider, CourseFloor and size.
        const string FlumeModel = "Z1/Z1_B09c_ramp_flume";
        public KnightStablesFlume Flume { get; private set; }

        bool FlumeDeck(List<(string key, Transform root)> placed)
        {
            bool deck = false;
            foreach (var (key, root) in placed) deck |= key == FlumeModel && root != null;
            if (!deck) return false;
            foreach (var r in GetComponentsInChildren<MeshRenderer>(true))
                if (r.name == "KS loft ramp" && r.TryGetComponent<MeshFilter>(out var f)) f.sharedMesh = null;
            return true;
        }

        void FloorPictures(List<Host> hosts)
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) return;
            var made = new Dictionary<(string, Material), Material>();
            foreach (var h in hosts)
            {
                if (h.covered || h.moving || h.filter == null || h.filter.sharedMesh == null) continue;
                string n = h.renderer.name;
                foreach (var f in Floors)
                {
                    if (!(f.name.EndsWith(" ", StringComparison.Ordinal) ? n.StartsWith(f.name, StringComparison.Ordinal) : n == f.name)) continue;
                    var tex = Resources.Load<Texture2D>(FloorFolder + f.picture);
                    if (tex == null) break;
                    if (!made.TryGetValue((f.picture, h.material), out var m))
                    {
                        // Named after the piece's own material, so every check reading the name (kept floors) reads it the same.
                        m = new Material(shader) { name = (h.material != null ? h.material.name : "M_StablesFloor") + " " + tex.name, enableInstancing = true };
                        m.SetTexture("_BaseMap", tex);
                        m.SetColor("_BaseColor", Color.white);
                        m.SetFloat("_Smoothness", f.smooth);
                        made[(f.picture, h.material)] = m;
                    }
                    h.filter.sharedMesh = FloorMesh(h.filter, f.tile);
                    h.mesh = h.filter.sharedMesh;
                    h.renderer.sharedMaterial = m;
                    h.material = m;
                    break;
                }
            }
        }

        // The piece's mesh with its UVs from where each corner lies: the world's x / z over the tile, or the piece's own
        // top 0..1 (tile 0).
        static Mesh FloorMesh(MeshFilter f, float tile)
        {
            var src = f.sharedMesh;
            var mesh = Instantiate(src);
            mesh.name = src.name + " floor";
            var v = src.vertices;
            var uv = new Vector2[v.Length];
            var b = src.bounds;
            var t = f.transform;
            for (int i = 0; i < v.Length; i++)
            {
                if (tile > 0f)
                {
                    var w = t.TransformPoint(v[i]);
                    uv[i] = new Vector2(w.x / tile, w.z / tile);
                }
                else
                    uv[i] = new Vector2((v[i].x - b.min.x) / Mathf.Max(b.size.x, 1e-6f), (v[i].z - b.min.z) / Mathf.Max(b.size.z, 1e-6f));
            }
            mesh.uv = uv;
            return mesh;
        }

        // ------------------------------------------------------------------ the grey box under the models

        // Pieces that are never covered: the warnings and marks the course is read by, and the floors one walks on.
        static readonly string[] Keep =
        {
            "M_ClockComb", "M_ClockRest", "M_ClockDown", "M_ClockDial", "M_ClockFloor", "M_StablesShadow", "M_StablesArrow",
            "M_StablesSandLine",   // R1072 (12-13): the ring's sand strips go under Z2_R14_ring_floor, one surface without seams
            // The floors walked on in the concept's pictures (12-13, R1095 Z1 · Z3: KnightStablesBuilder.FloorPic, PR_KS_Floor_*).
            "PR_KS_Floor",
        };

        static bool Kept(Material m)
        {
            if (m == null) return true;
            foreach (var k in Keep)
                if (m.name.StartsWith(k, StringComparison.Ordinal)) return true;
            return false;
        }

        // The banners (cloth, foot, crown, pole) are never covered: cloth is the Unity code's, no model takes its place
        // (12-13, R1095 Z3: the bridge's plank lining model reached the inner banners' lower edge and took them).
        static bool Banner(Host h) => h.renderer.name.StartsWith("KS banner", StringComparison.Ordinal);

        // The people (hands, groom, horse masters, trainer: M_StablesFigure) are never covered either: no model of them yet
        // (12-13, R1095 Z1: the barn timber and the hands' brooms reached the hands on the hay piles and the west stack).
        // (R1072, 12-13: the trainer has his model now - the flag yard's drill instructor - so his two pieces go under it.)
        static bool Person(Host h) => h.material != null && h.material.name.StartsWith("M_StablesFigure", StringComparison.Ordinal)
                                      && h.renderer.name != "KS trainer body" && h.renderer.name != "KS trainer head";

        // The loft's bale seams are shadow-coloured strips between the code's flat bale courses, not a warning: where a
        // model of real bales covers the face they go with the courses (12-13, R1095 Z1: they showed as black lines
        // between the 3D bales).
        static bool Seam(Host h) => h.renderer.name.StartsWith("KS bale seam", StringComparison.Ordinal);

        List<Host> GreyBox()
        {
            var list = new List<Host>();
            foreach (var r in GetComponentsInChildren<MeshRenderer>(true))
            {
                // A piece drawn by nobody from the start (a device's collider-only body, its look built from other pieces) is
                // no host: a model on it would never show.
                if (!r.enabled || !r.TryGetComponent<MeshFilter>(out var f) || f.sharedMesh == null || !ActiveUnderUs(r.transform)) continue;
                list.Add(new Host
                {
                    renderer = r, filter = f, box = WorldBox(f), material = r.sharedMaterial, mesh = f.sharedMesh,
                    moving = r.GetComponentInParent<IStablesPicture>(true) != null,
                });
            }
            return list;
        }

        // Switched on up to this content (the content itself is still asleep while it is dressed).
        bool ActiveUnderUs(Transform t)
        {
            for (; t != null && t != transform; t = t.parent)
                if (!t.gameObject.activeSelf) return false;
            return t == transform;
        }

        static Bounds WorldBox(MeshFilter f)
        {
            var mesh = f.sharedMesh;
            if (mesh == null) return new Bounds();
            var b = mesh.bounds;
            var m = f.transform.localToWorldMatrix;
            var box = new Bounds(m.MultiplyPoint3x4(b.center), Vector3.zero);
            for (int i = 0; i < 8; i++)
                box.Encapsulate(m.MultiplyPoint3x4(b.center + Vector3.Scale(b.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1))));
            return box;
        }

        static float Volume(Bounds b)
        {
            var s = b.size;
            return Mathf.Max(s.x, .02f) * Mathf.Max(s.y, .02f) * Mathf.Max(s.z, .02f);
        }

        static float Overlap(Bounds a, Bounds b)
        {
            float x = Mathf.Min(a.max.x, b.max.x) - Mathf.Max(a.min.x, b.min.x);
            float y = Mathf.Min(a.max.y, b.max.y) - Mathf.Max(a.min.y, b.min.y);
            float z = Mathf.Min(a.max.z, b.max.z) - Mathf.Max(a.min.z, b.min.z);
            if (x <= 0f || y <= 0f || z <= 0f) return 0f;
            return Mathf.Max(x, .02f) * Mathf.Max(y, .02f) * Mathf.Max(z, .02f);
        }

        // The mesh rides the piece it shares the most with, for both sizes (overlap squared over the two volumes).
        // One model moves as one: when most of its parts ride moving pieces, its other parts on still pieces (a horse's ears on the
        // straw below) ride the nearest moving piece another part of it rides.
        void KeepTogether(int first)
        {
            int moving = 0;
            for (int i = first; i < riders.Count; i++) if (riders[i].host.moving) moving++;
            if (moving * 2 <= riders.Count - first) return;   // mostly still (a stall a moving neck pokes into): left as it is
            for (int i = first; i < riders.Count; i++) if (riders[i].host.moving) replaced.Add(Figure(riders[i].host.renderer.transform));
            for (int i = first; i < riders.Count; i++)
            {
                if (riders[i].host.moving) continue;
                var at = riders[i].part.position;
                Host near = null;
                float best = float.MaxValue;
                for (int j = first; j < riders.Count; j++)
                {
                    if (!riders[j].host.moving) continue;
                    float d = (riders[j].host.box.center - at).sqrMagnitude;
                    if (d < best) { best = d; near = riders[j].host; }
                }
                if (near == null) return;
                var r = riders[i];
                var t = near.renderer.transform;
                r.host = near;
                r.pos = Quaternion.Inverse(t.rotation) * (r.part.position - t.position);
                r.rot = Quaternion.Inverse(t.rotation) * r.part.rotation;
            }
        }

        // R1072 (12-16, the user: riding a training knight, the floor came along with it): a floor part spread over the
        // ring (the six landing pads, one mesh) overlapped a knight's plinth more, for its size, than any still piece, and
        // rode it. A part rides a moving piece only when the part's middle lies in that piece's whole figure (1 m more on
        // every side): a horse's parts do, a floor's spread over both banks does not; one kept off rides nothing.
        readonly Dictionary<Transform, Bounds> figureBoxes = new Dictionary<Transform, Bounds>();
        readonly List<string> keptOff = new List<string>();

        bool InFigure(Host h, Vector3 at, List<Host> hosts)
        {
            var fig = Figure(h.renderer.transform);
            if (!figureBoxes.TryGetValue(fig, out var b))
            {
                bool any = false;
                foreach (var o in hosts)
                {
                    if (!o.moving || Figure(o.renderer.transform) != fig) continue;
                    if (any) b.Encapsulate(o.box); else { b = o.box; any = true; }
                }
                b.Expand(2f);
                figureBoxes[fig] = b;
            }
            return b.Contains(at);
        }

        void Ride(MeshFilter f, Bounds box, List<Host> hosts)
        {
            float vol = Volume(box), best = 0f;
            Host host = null;
            bool off = false;
            foreach (var h in hosts)
            {
                float o = Overlap(box, h.box);
                if (o <= 0f) continue;
                if (h.moving && !InFigure(h, box.center, hosts)) { off = true; continue; }
                float score = o * o / (vol * Volume(h.box));
                if (score > best) { best = score; host = h; }
            }
            // Kept off a moving piece, it rides nothing: it stays where it was laid, always drawn (riding the ring's line, the
            // pads were not drawn at all).
            if (off && (host == null || !host.moving)) { keptOff.Add(f.name); return; }
            if (host == null) return;
            var t = host.renderer.transform;
            riders.Add(new Rider
            {
                part = f.transform, host = host, renderers = f.GetComponents<Renderer>(),
                pos = Quaternion.Inverse(t.rotation) * (f.transform.position - t.position),
                rot = Quaternion.Inverse(t.rotation) * f.transform.rotation,
            });
        }

        // A piece goes under when 16 of 64 points through it (4 x 4 x 4, 1/8 in from its faces) lie inside a model's own box.
        void Cover(List<Host> hosts, List<MeshFilter> parts)
        {
            const float Cell = 2f;
            var grid = new Dictionary<Vector3Int, List<int>>();
            var toLocal = new Matrix4x4[parts.Count];
            var local = new Bounds[parts.Count];
            for (int i = 0; i < parts.Count; i++)
            {
                var b = WorldBox(parts[i]);
                var lo = Vector3Int.FloorToInt((b.min - Vector3.one * .1f) / Cell);
                var hi = Vector3Int.FloorToInt((b.max + Vector3.one * .1f) / Cell);
                for (int x = lo.x; x <= hi.x; x++)
                    for (int y = lo.y; y <= hi.y; y++)
                        for (int z = lo.z; z <= hi.z; z++)
                        {
                            var k = new Vector3Int(x, y, z);
                            if (!grid.TryGetValue(k, out var l)) grid[k] = l = new List<int>();
                            l.Add(i);
                        }
                toLocal[i] = parts[i].transform.worldToLocalMatrix;
                local[i] = parts[i].sharedMesh.bounds;
                var sc = parts[i].transform.lossyScale;   // 10 cm more on every side, in the model's own units
                local[i].Expand(new Vector3(.2f / Mathf.Max(Mathf.Abs(sc.x), 1e-4f), .2f / Mathf.Max(Mathf.Abs(sc.y), 1e-4f), .2f / Mathf.Max(Mathf.Abs(sc.z), 1e-4f)));
            }
            var surface = new Surface(parts);
            foreach (var h in hosts)
            {
                if (Kept(h.material) && !Seam(h) || Banner(h) || Person(h)) continue;
                var m = h.renderer.transform.localToWorldMatrix;
                var b = h.mesh.bounds;
                int inside = 0, missed = 0;
                int need = Frame(h) ? Most : Enough;
                for (int i = 0; i < 64 && missed <= 64 - need; i++)
                {
                    var t = new Vector3(i % 4, i / 4 % 4, i / 16) * .25f + Vector3.one * .125f;
                    var p = m.MultiplyPoint3x4(b.min + Vector3.Scale(b.size, t));
                    bool hit = false;
                    if (grid.TryGetValue(Vector3Int.FloorToInt(p / Cell), out var l))
                        foreach (int j in l)
                            if (local[j].Contains(toLocal[j].MultiplyPoint3x4(p))) { hit = true; break; }
                    if (hit && !surface.Near(p)) hit = false;
                    if (hit) inside++; else missed++;
                }
                if (inside < (Frame(h) ? Most : Enough))
                {
                    if (inside >= 8 && Near != null) Near.Add(h.renderer.name + " [" + h.material.name + "] " + inside + "/64");
                    continue;
                }
                Hide(h);
            }
            // A moving figure (a bucking knight) most of whose pieces a model took the place of goes whole: its saddle
            // pad, cantle, hooves and tail are the model's now too.
            var figures = new Dictionary<Transform, (int all, int covered)>();
            foreach (var h in hosts)
            {
                if (!h.moving) continue;
                var f = Figure(h.renderer.transform);
                if (!replaced.Contains(f)) continue;
                figures.TryGetValue(f, out var c);
                figures[f] = (c.all + 1, c.covered + (h.covered ? 1 : 0));
            }
            foreach (var h in hosts)
                if (h.moving && !h.covered && h.material != null && !h.material.name.StartsWith("M_ClockFloor", StringComparison.Ordinal)
                    && figures.TryGetValue(Figure(h.renderer.transform), out var c) && c.covered * 2 > c.all)
                    Hide(h);
        }

        // 16 of 64 points (12-12, the user: every code box a model replaced goes - the bridge's merlons, the stall walls and
        // posts the models stand round, half in them, too).
        const int Enough = 16;

        // Posts, beams and what one climbs or walks on (stables wood, the climb colour) go only when nearly all of them is in
        // a model (45 of 64): partly inside a hay wall, a loft post still holds the loft up below it (12-12, the user: the
        // structures under the loft were gone).
        const int Most = 45;

        static bool Frame(Host h) =>
            h.material.name.StartsWith("M_StablesWood", StringComparison.Ordinal) || h.material.name.StartsWith("M_ClockClimb", StringComparison.Ordinal)
            || h.renderer.TryGetComponent<Collider>(out var c) && c.enabled && !c.isTrigger;   // anything one stands on or bumps into (12-12: the ladder holes' rails)

        // The figure a moving piece belongs to: the transform just under the device (a bucking knight's body and its head
        // group, a level below, are one figure - 12-12, its head boxes were left on the wall).
        static Transform Figure(Transform t)
        {
            while (t.parent != null && t.parent.GetComponent<IStablesPicture>() == null) t = t.parent;
            return t;
        }

        void Hide(Host h)
        {
            h.covered = true;
            h.filter.sharedMesh = null;
            Covered++;
            Gone?.Add(h.renderer.name + " [" + h.material?.name + "]");
        }

        // Where the models' surfaces are, in 25 cm cells (12-12): a point inside a model's box counts as covered only when it
        // is also in a model - near its surface (within a cell or so), or with surface on all four sides and above and below
        // it. A box only says roughly where a model is: a loft post or a hatch lid in the air beside a hay wall lay in it.
        sealed class Surface
        {
            const float Size = .25f;
            readonly HashSet<Vector3Int> cells = new HashSet<Vector3Int>();
            static readonly Dictionary<Mesh, Vector3[]> samples = new Dictionary<Mesh, Vector3[]>();

            public Surface(List<MeshFilter> parts)
            {
                foreach (var f in parts)
                {
                    var m = f.transform.localToWorldMatrix;
                    var s = f.transform.lossyScale;
                    float scale = Mathf.Max(Mathf.Abs(s.x), Mathf.Abs(s.y), Mathf.Abs(s.z), 1e-4f);
                    foreach (var p in Samples(f.sharedMesh, Size * .7f / scale)) cells.Add(Cell(m.MultiplyPoint3x4(p)));
                }
            }

            // The mesh's corners, and points across its big triangles, no two closer than `step` (its own units).
            static Vector3[] Samples(Mesh mesh, float step)
            {
                if (samples.TryGetValue(mesh, out var done)) return done;
                var seen = new HashSet<Vector3Int>();
                var list = new List<Vector3>();
                void Add(Vector3 p)
                {
                    if (seen.Add(Vector3Int.FloorToInt(p / step))) list.Add(p);
                }
                if (mesh.isReadable)
                {
                    var v = mesh.vertices;
                    var t = mesh.triangles;
                    for (int i = 0; i + 2 < t.Length; i += 3)
                    {
                        Vector3 a = v[t[i]], b = v[t[i + 1]], c = v[t[i + 2]];
                        int n = Mathf.Min(64, Mathf.CeilToInt(Mathf.Max((b - a).magnitude, (c - a).magnitude, (c - b).magnitude) / step));
                        for (int u = 0; u <= n; u++)
                            for (int w = 0; w <= n - u; w++)
                                Add(a + (b - a) * ((float)u / Mathf.Max(n, 1)) + (c - a) * ((float)w / Mathf.Max(n, 1)));
                    }
                }
                return samples[mesh] = list.ToArray();
            }

            static Vector3Int Cell(Vector3 p) => Vector3Int.FloorToInt(p / Size);

            public bool Near(Vector3 p)
            {
                var c = Cell(p);
                for (int x = -1; x <= 1; x++)
                    for (int y = -1; y <= 1; y++)
                        for (int z = -1; z <= 1; z++)
                            if (cells.Contains(c + new Vector3Int(x, y, z))) return true;
                return Ray(c, Vector3Int.up) && Ray(c, Vector3Int.down) && Ray(c, Vector3Int.left) && Ray(c, Vector3Int.right)
                       && Ray(c, new Vector3Int(0, 0, 1)) && Ray(c, new Vector3Int(0, 0, -1));
            }

            bool Ray(Vector3Int c, Vector3Int d)
            {
                for (int i = 2; i <= 24; i++) if (cells.Contains(c + d * i)) return true;
                return false;
            }
        }

        // Bales whose four sides and top all touch other bales of a still stack: no one sees them.
        int CullHiddenBales(List<(string key, Transform root)> placed, List<Host> hosts)
        {
            var bales = new List<(Transform root, Bounds box)>();
            foreach (var (key, root) in placed)
            {
                if (key != Bale || root == null) continue;
                var f = root.GetComponentInChildren<MeshFilter>(true);
                if (f == null) continue;
                var box = WorldBox(f);
                bool still = true;
                foreach (var h in hosts)
                    if (h.moving && Overlap(box, h.box) > 0f) { still = false; break; }
                if (still) bales.Add((root, box));
            }
            var probes = new[] { Vector3.right, Vector3.left, Vector3.forward, Vector3.back, Vector3.up };
            var gone = new HashSet<Transform>();
            foreach (var (root, box) in bales)
            {
                bool hidden = true;
                foreach (var d in probes)
                {
                    var p = box.center + Vector3.Scale(d, box.extents + Vector3.one * .12f);
                    bool hit = false;
                    foreach (var (other, ob) in bales)
                        if (other != root && ob.Contains(p)) { hit = true; break; }
                    if (!hit) { hidden = false; break; }
                }
                if (hidden) gone.Add(root);
            }
            for (int i = 0; i < placed.Count; i++)
                if (placed[i].root != null && gone.Contains(placed[i].root)) placed[i] = (placed[i].key, null);
            foreach (var root in gone)
            {
                if (Application.isPlaying) Destroy(root.gameObject); else DestroyImmediate(root.gameObject);
                Models--;
            }
            return gone.Count;
        }

        // ------------------------------------------------------------------ keeping up with the devices

        // For the validation: pieces partly inside the models (16 to 44 of the 64 points), not covered. Null: not kept.
        public static List<string> Near;
        // For the validation: every piece covered. Null: not kept.
        public static List<string> Gone;

        void LateUpdate()
        {
            Follow();
            // R1072: the ditch's water drifts slowly (its ripples' normal map and colour move together; the moat
            // water's own waves drift by themselves).
            if (water != null && water.HasProperty("_BaseMap"))
                water.SetTextureOffset("_BaseMap", new Vector2(Time.time * .02f, Time.time * .007f));
        }

        // R1072 (12-13, the user: "물 체워"): the ditch's water a little see-through and glossy, its ripples moving
        // (LateUpdate). Its model is only a look: the ditch's floor and judgment stay the builder's.
        Material water;

        // R1072 2nd (12-13, the user: "물 좀더 높이고 사실적으로 다듬어"): the ditch takes the moat's water shader
        // (PR_MoatWater: colour by the water's thickness, refraction, foam where it is thin against the boards and
        // anything standing in it, Fresnel sky, a sun glint, two drifting wave normals), tinted to a murky, peaty
        // stable ditch. Its material is in Resources, so the shader ships in every build. Missing: the plain see-through
        // Lit water below.
        const string MoatWater = "PawnRushMiniGames/Early/R502/PR_Early_MoatWater";

        Material Water(Material m)
        {
            var moat = Resources.Load<Material>(MoatWater);
            if (moat != null && moat.shader != null && moat.shader.isSupported)
            {
                var w = new Material(moat) { name = "KS_ditch_water" };
                w.SetColor("_ShallowColor", new Color(.62f, .64f, .46f, 1f));   // what the bed keeps through a little water
                w.SetColor("_DeepColor", new Color(.21f, .24f, .14f, 1f));      // peaty brown-green
                w.SetFloat("_Clarity", .6f);                                   // murky: deep colour within a metre
                w.SetColor("_SkyColor", new Color(.72f, .80f, .85f, 1f));
                w.SetFloat("_Reflection", .52f);
                w.SetFloat("_FresnelPower", 5f);
                w.SetFloat("_WaveTile", 1.6f);
                w.SetFloat("_WaveStrength", .45f);
                w.SetFloat("_WaveSpeed", .05f);                               // still water, a slow drift
                w.SetFloat("_CausticStrength", .25f);
                w.SetFloat("_CausticSurface", .04f);
                w.SetColor("_FoamColor", new Color(.82f, .80f, .68f, 1f));      // dirty scum, not sea foam
                w.SetFloat("_FoamWidth", .22f);
                w.SetFloat("_FoamBreakup", .7f);
                w.SetFloat("_Refraction", .012f);
                w.SetFloat("_Glint", 4f);
                water = w;
                return w;
            }
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 0f);
            m.SetOverrideTag("RenderType", "Transparent");
            m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            m.SetColor("_BaseColor", new Color(1f, 1f, 1f, .82f));
            m.SetFloat("_Smoothness", .88f);
            water = m;
            return m;
        }

        // The models on the devices where the devices are now (LateUpdate in Play; the validation's pictures in Edit mode).
        public void Follow()
        {
            foreach (var h in watched)
            {
                if (!h.covered || h.renderer == null) continue;
                bool warning = h.renderer.sharedMaterial != h.material;
                // 12-17: the warning red paints the models riding it instead (KnightStablesDressing.Warn.cs)
                bool glow = warning && GlowsInstead(h);
                if (glow != h.glow) { h.glow = glow; h.glowSince = Time.realtimeSinceStartup; }
                if (glow || h.glowShown) Glow(h);
                if (glow) warning = false;
                if (warning == h.warning) continue;
                h.warning = warning;
                h.filter.sharedMesh = warning ? h.mesh : null;
            }
            follows++;
            foreach (var r in riders)
            {
                if (r.part == null) continue;
                var h = r.host;
                if (h.readAt != follows)
                {
                    h.readAt = follows;
                    h.shows = h.renderer != null && h.renderer.enabled && h.renderer.gameObject.activeInHierarchy && !h.warning;
                    if (h.shows && h.moving) h.renderer.transform.GetPositionAndRotation(out h.at, out h.turn);
                }
                bool show = h.shows;
                if (show != r.shown)
                {
                    r.shown = show;
                    foreach (var rr in r.renderers) rr.enabled = show;
                }
                if (show && h.moving)
                {
                    // a device at rest (R1232): its models lie there already, unless something else moved them since
                    if (r.put && r.putAt.Equals(h.at) && r.putTurn.Equals(h.turn) && !r.part.hasChanged) continue;
                    r.part.SetPositionAndRotation(h.at + h.turn * r.pos, h.turn * r.rot);
                    r.part.hasChanged = false;
                    r.put = true;
                    r.putAt = h.at;
                    r.putTurn = h.turn;
                }
            }
        }
    }
}
