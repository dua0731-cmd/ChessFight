using System;
using System.Collections.Generic;
using ChessFight.Game;
using UnityEngine;
using UnityEngine.Rendering;

namespace ChessFight.PawnRush
{
    // The rook rampart's models laid over the grey box in Play (R1153, 2026-12-24; the user picked concept A, "룩을 닮은 성", and
    // said "룩 성벽이랑 옷방 ... 괜찮으면 그거 그냥 그대로 쭉 진행해도 괜찮을 것 같은데", "괜찮아. 근데 색은 이것보다 살짝 더 흰색이나
    // 회색에 가까웠으면 좋겠어"; ArtSource/PawnRush/RookRampartModels/PLAN.md). RookRampartBuilder adds this to the built Content
    // (Play only). Every position, collider, pivot, timing and online byte stays the builder's: a covered grey piece only stops
    // drawing (its renderer off, its collider kept). The clock tower's way (RoyalClockTowerDressing, R1098).
    //
    // The models are nine generated pieces (the map pipeline: concept picture, 3D by AI, made light), joined by rule into the
    // long walls, towers and devices on the grey box's own numbers: ArtSource/PawnRush/RookRampartModels/join (export.py wrote
    // everything under Resources/RookRampart and Art/RookRampart). A Hang names an FBX under Resources/RookRampart/Models/, the
    // built object it hangs under (null: Content itself; else every object of that name, a trailing '*' any that starts so, and
    // the model moves with it) and the grey pieces it covers (a name, or a name's start then '*').
    //
    // Materials: an FBX slot "RR | board light" (Unity imports it as "RR _ board light") is drawn with
    // Resources/RookRampart/Materials/RR_BoardLight; an unknown slot keeps the FBX's own material, so a gap shows.
    //
    // Weight: every object of a model with a far copy (<folder>/LOD/<model>_LOD1, the same objects with about half of the
    // triangles) changes to it LodSwitch metres away times the LOD bias; what is small on the screen is not drawn at all.
    [DefaultExecutionOrder(1000)]
    public sealed class RookRampartDressing : MonoBehaviour
    {
        const string ModelFolder = "RookRampart/Models/", MaterialFolder = "RookRampart/Materials/RR_", Land = "land/", Way = "castle/way";

        // Off: the grey box as the builder made it (a switch for comparing). LodOn off: every model drawn whole.
        public static bool Enabled = true, LodOn = true;
        // A part changes to its far copy when it is this far, at LOD bias 1 (PC quality: bias 2, so about 40 m).
        public static float LodSwitch = 20f;
        // The part's height on the screen (a share of the screen's) under which it is not drawn, before the LOD bias.
        public static float CullBelow = .012f;
        const float LodFov = 60f;

        // The grey box's people (the ladders' and the towers' crews, the men in the treadwheels) are pegs with a ball for a head: they
        // stay out of sight until the user's own models of people come (the map skill: people only from the user's Tripo).
        public static readonly string[] People = { "RR ladder crew", "RR siege tower A crew", "RR siege tower B crew", "RR treadwheel worker" };

        public readonly struct Hang
        {
            public readonly string model, on;
            public readonly string[] covers;

            public Hang(string model, string on, params string[] covers)
            {
                this.model = model;
                this.on = on;
                this.covers = covers;
            }
        }

        // "RR siege tower A" and "B": the same pieces under two names.
        static IEnumerable<Hang> SiegeTower(string name)
        {
            // Its floors and inner ladders are in the model; the crew pushing inside stays the builder's.
            yield return new Hang("devices/siege_tower", name, name + " floor*", name + " ladder*", name + " hide*", name + " roof", name + " post");
            yield return new Hang("devices/siege_wheel", name + " wheel", name + " wheel");
            yield return new Hang("devices/siege_bridge", name + " bridge", name + " bridge plank");
        }

        static IEnumerable<Hang> Hangs()
        {
            // What stands still, in the section's frame.
            // (the outer gate has its own portcullis of iron: the builder's ten bars go)
            yield return new Hang("castle/outer", null, "RR outer wall*", "RR outer gate*", "RR round tower*", "RR portcullis bar");
            yield return new Hang("castle/middle", null, "RR middle wall*", "RR great tower*");
            yield return new Hang("castle/inner", null, "RR inner wall*", "RR inner gatehouse*", "RR gatehouse*", "RR keep*", "RR gantry*", "RR banner ledge",
                                  "RR knight landing mark");
            yield return new Hang("castle/flat", null, "RR board square");
            // The way behind the last door, only where a round leads on (LeadOn).
            yield return new Hang(Way, null);
            yield return new Hang(Way + "_floor", null);
            yield return new Hang("ground/ground", null, "RR glacis and lower ward", "RR lower ward by the middle wall", "RR ditch floor", "RR inner bailey",
                                  "RR siege mound*", "RR siege rut");
            // The land round the castle, without a collider: the river in its gorge, the meadows, the hills, the rocks of the castle's
            // side, and what is never seen from close by, the other bank's rocks and the bushes there (RookRampartLand).
            yield return new Hang(Land + "meadow", null, "RR cliff*");
            yield return new Hang(Land + "rocks", null);
            yield return new Hang(Land + "far_side", null);
            // The devices.
            for (int i = 1; i <= RookRampartTimes.Ladders.Length; i++)
                yield return new Hang(i % 2 == 1 ? "devices/ladder_a" : "devices/ladder_b", "RR siege ladder " + i,
                                      "RR siege ladder face", "RR siege ladder rail", "RR siege ladder rung");
            foreach (var t in new[] { "RR siege tower A", "RR siege tower B" })
                foreach (var h in SiegeTower(t)) yield return h;
            yield return new Hang("devices/trapdoor", "RR trapdoor lid", "RR trapdoor lid plank");
            yield return new Hang("devices/defender_rook", "RR rook defender*", "RR rook defender body", "RR rook defender crown", "RR rook defender merlon");
            yield return new Hang("devices/forked_pole", "RR forked pole", "RR forked pole shaft", "RR forked pole fork");
            for (int i = 1; i <= RookRampartBuilder.DrillFile.Length; i++)
                yield return new Hang("devices/drill_rook", "RR drill rook " + i + "*", "RR drill rook body", "RR drill rook crown", "RR drill rook merlon");
            yield return new Hang("devices/crane_rook", "RR rook crane", "RR rook crane crown", "RR rook crane merlon", "RR rook crane body");
            yield return new Hang("devices/trolley", "RR rook crane trolley", "RR rook crane trolley");
            yield return new Hang("devices/knight", "RR knight crane", "RR knight base", "RR knight body", "RR knight neck", "RR knight head", "RR knight ear",
                                  "RR knight mane");
            yield return new Hang("devices/trolley", "RR knight crane trolley", "RR knight crane trolley");
            yield return new Hang("devices/treadwheel", "RR treadwheel wheel", "RR treadwheel rim", "RR treadwheel spoke");
            foreach (var part in new[] { "lower", "upper" }) yield return new Hang("devices/banner_rod", "RR king's banner " + part + " rod", "RR king's banner " + part + " rod");
            yield return new Hang("devices/pennant_pole", "RR pennant pole", "RR pennant pole");
        }

        readonly Dictionary<string, Material> materials = new Dictionary<string, Material>();
        Material darkLid;

        /// <summary>The grey pieces a model covered, in the order they were found, and the parts with a far copy.</summary>
        public readonly List<Renderer> Covered = new List<Renderer>();
        public readonly List<LODGroup> Lods = new List<LODGroup>();
        public int Models { get; private set; }
        public string Missing { get; private set; } = "";
        /// <summary>One of everything as hung, near and far, in triangles.</summary>
        public long Near { get; private set; }
        public long Far { get; private set; }

        // The next section begins behind the last door: the ten metres to it (SectionCorridor's, whose bodies stay as they are) are the
        // rampart's own stones then. Asked while a round is laid, before the rampart wakes. False: no models, so the corridor needs its picture.
        public static bool LeadOn(PawnRushSection section)
        {
            if (!Enabled || section == null || !section.TryGetComponent<RookRampartSection>(out var rampart)
                || Resources.Load<GameObject>(ModelFolder + Way) == null) return false;
            return rampart.LeadsOn = true;
        }

        void Start()
        {
            if (!Enabled) return;
            var rampart = GetComponentInParent<RookRampartSection>(true);
            bool leadsOn = rampart != null && rampart.LeadsOn;
            var darkLids = DarkLids();
            var land = new List<Renderer>();
            foreach (var hang in Hangs())
            {
                if (!leadsOn && hang.model.StartsWith(Way, StringComparison.Ordinal)) continue;
                var fbx = Resources.Load<GameObject>(ModelFolder + hang.model);
                if (fbx == null)   // the grey pieces stay in sight
                {
                    if (!Missing.Contains(hang.model)) Missing += " " + hang.model;
                    continue;
                }
                var far = LodOn ? Resources.Load<GameObject>(FarOf(hang.model)) : null;
                var hosts = new List<Transform>();
                if (hang.on == null) hosts.Add(transform); else Find(transform, hang.on, hosts);
                foreach (var host in hosts)
                {
                    var model = HangOn(host, fbx, far);
                    if (hang.model.StartsWith(Land, StringComparison.Ordinal)) land.AddRange(model.GetComponentsInChildren<Renderer>(true));
                    if (hang.model == Way) Narrow(model);
                    foreach (var pattern in hang.covers) Cover(host, pattern, Covered);
                }
            }
            foreach (var lid in darkLids) Tint(lid);
            if (Models > 0)
            {
                Words();
                Chains();
                DrillLines();
                foreach (var person in People) Cover(transform, person, Covered);
            }
            Debug.Log("[룩 성벽길 입히기] 모델 " + Models + "개 · 덮은 회색 상자 " + Covered.Count + "개 · 삼각형 " + Near.ToString("N0") + " (멀리서 " + Far.ToString("N0")
                      + ")" + (Missing.Length > 0 ? " · 없는 FBX:" + Missing : ""));
            RookRampartLight.AddTo(gameObject);
            if (Models == 0) return;
            RookRampartWayDecals.AddTo(gameObject);
            RookRampartLand.AddTo(gameObject, land);
            Flags();
            if (RookRampartFx.Enabled)
            {
                Cover(transform, RookRampartFx.Covers, Covered);
                RookRampartFx.AddTo(gameObject);
            }
        }

        // The banner's and the pennants' cloth, once their picture is there (else the grey box's stay).
        void Flags()
        {
            var cloth = RookRampartFlags.Enabled ? Library("RR | banner") : null;
            if (cloth == null || cloth.mainTexture == null) return;
            RookRampartFlags.AddTo(gameObject, cloth);
            foreach (var pattern in RookRampartFlags.Covers) Cover(transform, pattern, Covered);
        }

        void OnDestroy()
        {
            if (darkLid != null) Destroy(darkLid);
            foreach (var o in own)
                if (o != null) Destroy(o);
        }

        // The outer wall of the next section ends inside the way's own walls (the parade court's from |x| 6.3 on, its rough end a little more),
        // and here and there it came through their faces: they stand a hand further in than the way's bodies.
        void Narrow(Transform way)
        {
            const float In = .05f;
            foreach (var view in way.GetComponentsInChildren<Transform>(true))
            {
                bool west = view.name.StartsWith("way W", StringComparison.Ordinal);
                if (!west && !view.name.StartsWith("way E", StringComparison.Ordinal)) continue;
                if (view.parent.name.StartsWith("way W", StringComparison.Ordinal) || view.parent.name.StartsWith("way E", StringComparison.Ordinal)) continue;   // a far copy goes with its near one
                view.position += transform.right * (west ? In : -In);
            }
        }

        static string FarOf(string model)
        {
            int slash = model.LastIndexOf('/');
            return ModelFolder + model.Substring(0, slash) + "/LOD" + model.Substring(slash) + "_LOD1";
        }

        // ------------------------------------------------------------------ hanging

        Transform HangOn(Transform host, GameObject fbx, GameObject far)
        {
            // The FBX is written -Z forward, Y up: a half turn about y lands Blender's x, y, z on Unity's x, z, y. A scaled host
            // (a wheel's cylinder, a trolley's box) is undone, so the model keeps its metres.
            var pivot = new GameObject(fbx.name + " (model)").transform;
            pivot.SetParent(host, false);
            pivot.localRotation = Quaternion.Euler(0f, 180f, 0f);
            var s = host.lossyScale;
            pivot.localScale = new Vector3(1f / Safe(s.x), 1f / Safe(s.y), 1f / Safe(s.z));
            var near = Copy(fbx, pivot);
            Models++;
            var views = new Dictionary<string, Renderer>();
            foreach (var r in near.GetComponentsInChildren<Renderer>(true))
            {
                views[r.name] = r;
                Near += Triangles(r);
            }
            if (far == null)
            {
                foreach (var r in views.Values)
                {
                    Far += Triangles(r);
                    // Flat ground and paving throw no shadow worth drawing. The dark planes behind the stones are what throws a wall's:
                    // the sun comes from behind most of them, so with both their sides.
                    bool dark = r.sharedMaterial != null && r.sharedMaterial.name.EndsWith("Dark", StringComparison.Ordinal) && !r.name.Contains("square");
                    if (host == transform) r.shadowCastingMode = dark ? ShadowCastingMode.TwoSided : ShadowCastingMode.Off;
                }
                return pivot;
            }
            var copy = Copy(far, pivot);
            foreach (var r in copy.GetComponentsInChildren<Renderer>(true))
            {
                if (!views.TryGetValue(r.name, out var view)) { r.enabled = false; continue; }
                r.transform.SetParent(view.transform, true);
                Far += Triangles(r);
                // The stones are shells without a back, and the sun stands behind most of them: with one side only it shone through
                // between them, as bright threads in the shadows.
                view.shadowCastingMode = r.shadowCastingMode = ShadowCastingMode.TwoSided;
                var group = view.gameObject.AddComponent<LODGroup>();
                group.SetLODs(new[] { new LOD(.5f, new[] { view }), new LOD(CullBelow, new[] { r }) });
                group.RecalculateBounds();
                // Unity weighs the group's local size by its largest scale (FBX parts come in at 0.01 or 100).
                var scale = view.transform.lossyScale;
                float size = group.size * Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.y), Mathf.Abs(scale.z));
                float height = size / (2f * LodSwitch * Mathf.Tan(LodFov * .5f * Mathf.Deg2Rad));
                group.SetLODs(new[] { new LOD(Mathf.Clamp(height, CullBelow + .001f, .99f), new[] { view }), new LOD(CullBelow, new[] { r }) });
                Lods.Add(group);
            }
            return pivot;
        }

        GameObject Copy(GameObject fbx, Transform under)
        {
            var model = Instantiate(fbx, under, false);
            model.name = fbx.name;
            foreach (var c in model.GetComponentsInChildren<Collider>(true)) Destroy(c);   // the builder keeps the colliders
            foreach (var r in model.GetComponentsInChildren<Renderer>(true)) Paint(r);
            return model;
        }

        static float Safe(float v) => Mathf.Abs(v) < 1e-5f ? 1f : v;

        void Paint(Renderer r)
        {
            var mats = r.sharedMaterials;
            for (int i = 0; i < mats.Length; i++)
            {
                var ours = mats[i] != null ? Library(mats[i].name) : null;
                if (ours != null) mats[i] = ours;
            }
            r.sharedMaterials = mats;
        }

        // "RR _ board light", "RR | board light" -> RR_BoardLight.
        Material Library(string slot)
        {
            slot = slot.Replace(" (Instance)", "").Trim();
            if (!slot.StartsWith("RR", StringComparison.Ordinal)) return null;
            if (materials.TryGetValue(slot, out var m)) return m;
            string name = "";
            foreach (var word in slot.Substring(2).Split(new[] { ' ', '_', '|' }, StringSplitOptions.RemoveEmptyEntries))
                name += char.ToUpperInvariant(word[0]) + word.Substring(1);
            var found = Resources.Load<Material>(MaterialFolder + name);
            // A far copy may have a material of its own (without a normal picture); without one it is drawn like the near copy.
            if (found == null && name.EndsWith("Far", StringComparison.Ordinal))
                found = Resources.Load<Material>(MaterialFolder + name.Substring(0, name.Length - 3));
            return materials[slot] = found;
        }

        static long Triangles(Renderer r)
        {
            var filter = r.GetComponent<MeshFilter>();
            var mesh = filter != null ? filter.sharedMesh : null;
            if (mesh == null) return 0;
            long n = 0;
            for (int i = 0; i < mesh.subMeshCount; i++) n += mesh.GetIndexCount(i) / 3;
            return n;
        }

        // ------------------------------------------------------------------ finding and covering

        static bool IsModel(Transform t) => t.name.EndsWith(" (model)", StringComparison.Ordinal);

        static bool Fits(string name, string pattern) =>
            pattern.EndsWith("*", StringComparison.Ordinal)
                ? name.Length >= pattern.Length - 1 && string.CompareOrdinal(name, 0, pattern, 0, pattern.Length - 1) == 0
                : name == pattern;

        // The outermost objects of that name, never inside a hung model.
        static void Find(Transform t, string pattern, List<Transform> into)
        {
            if (IsModel(t)) return;
            if (Fits(t.name, pattern)) { into.Add(t); return; }
            for (int i = 0; i < t.childCount; i++) Find(t.GetChild(i), pattern, into);
        }

        // A matching piece stops drawing with everything under it; hung models are never touched.
        static void Cover(Transform t, string pattern, List<Renderer> into)
        {
            if (IsModel(t)) return;
            if (Fits(t.name, pattern)) { Hide(t, into); return; }
            for (int i = 0; i < t.childCount; i++) Cover(t.GetChild(i), pattern, into);
        }

        static void Hide(Transform t, List<Renderer> into)
        {
            if (IsModel(t)) return;
            if (t.TryGetComponent<MeshRenderer>(out var r) && r.enabled) { r.enabled = false; into.Add(r); }
            for (int i = 0; i < t.childCount; i++) Hide(t.GetChild(i), into);
        }

        // ------------------------------------------------------------------ small things of its own

        // The trapdoors' chequer (light and dark lids) is the builder's; the dark ones are the same planks, darker.
        List<Transform> DarkLids()
        {
            var lids = new List<Transform>();
            Find(transform, "RR trapdoor lid", lids);
            lids.RemoveAll(lid => lid.childCount == 0 || !lid.GetChild(0).TryGetComponent<Renderer>(out var r) || r.sharedMaterial == null
                                  || !r.sharedMaterial.name.Contains("Dark"));
            return lids;
        }

        void Tint(Transform lid)
        {
            foreach (var r in lid.GetComponentsInChildren<Renderer>(true))
            {
                if (r.sharedMaterial == null || !r.sharedMaterial.name.StartsWith("RR_Planks", StringComparison.Ordinal)) continue;
                if (darkLid == null)
                {
                    darkLid = new Material(r.sharedMaterial) { name = "RR_Planks dark" };
                    darkLid.SetColor("_BaseColor", new Color(.46f, .37f, .33f));
                }
                r.sharedMaterial = darkLid;
            }
        }

        // The grey box's words in the air ("1. 공성 사다리: ...") go with the grey box, as the user had it on the finished maps
        // (the clock tower 12-20 "글 안내 지워", the portrait gallery "글이 안지워 졌잖아").
        void Words()
        {
            foreach (var words in GetComponentsInChildren<TextMesh>(true))
                if (words.TryGetComponent<MeshRenderer>(out var r) && r.enabled) { r.enabled = false; Covered.Add(r); }
        }

        // The cranes' loads hang on chains, not on the grey box's rods.
        void Chains()
        {
            var fbx = Resources.Load<GameObject>(ModelFolder + "devices/chain");
            var link = fbx != null ? fbx.GetComponentInChildren<MeshFilter>(true) : null;
            if (link == null || !link.TryGetComponent<Renderer>(out var look)) { Missing += " devices/chain"; return; }
            var rods = new List<Transform>();
            foreach (var rod in RookRampartChains.Rods) Find(transform, rod, rods);
            var iron = look.sharedMaterial != null ? Library(look.sharedMaterial.name) : null;
            var chains = RookRampartChains.AddTo(gameObject, link, iron != null ? iron : look.sharedMaterial, rods);
            if (chains == null) return;
            Models++;
            Near += chains.Triangles;
            Far += chains.Triangles;
            foreach (var rod in RookRampartChains.Rods) Cover(transform, rod, Covered);
        }

        // The drill rooks' lines are rows of painted stones let into the board: the floors' picture on the builder's strips, whose
        // looks (at rest, about to slide, sliding) DrillRook still changes. No glow: a strip that shines loses its stones and lies on
        // the board like a bar of plain red.
        void DrillLines()
        {
            var stone = Library("RR | floor");   // the board's own squares are one slab each: no rows in its picture
            if (stone == null || stone.mainTexture == null) return;
            var rest = Painted(stone, "rest", new Color(.43f, .54f, .86f));
            var glow = Painted(stone, "glow", new Color(.98f, .75f, .54f));
            var slide = Painted(stone, "slide", new Color(.88f, .43f, .39f));
            foreach (var rook in GetComponentsInChildren<DrillRook>(true)) rook.Repaint(LineMesh, rest, glow, slide);
        }

        Material Painted(Material stone, string name, Color colour)
        {
            var m = new Material(stone) { name = "RR drill line " + name };
            m.SetColor("_BaseColor", colour);
            own.Add(m);
            return m;
        }

        // The strip's upper side, a cube's size like the grey one: one row of the picture's stones laid along it again and again, every
        // other time the other way round, as wide as the strip and whole at both ends.
        Mesh LineMesh(Vector3 size)
        {
            bool east = size.x > size.z;
            float wide = east ? size.z : size.x, length = east ? size.x : size.z;
            float top = east ? .5f : .9f;   // where two cross, the one along z lies 4 mm higher
            int times = Mathf.Max(1, Mathf.RoundToInt(length * Row.height / (wide * Row.width)));
            var points = new Vector3[4 * times];
            var up = new Vector3[4 * times];
            var uv = new Vector2[4 * times];
            var triangles = new int[6 * times];
            for (int i = 0; i < points.Length; i++)
            {
                int k = i / 4;
                bool far = i % 4 > 1, over = i % 4 == 1 || i % 4 == 2;   // round a piece: x first or last, z first or last
                bool on = east ? far : over;                             // its far end along the strip
                float along = (k + (on ? 1 : 0)) / (float)times - .5f;
                points[i] = east ? new Vector3(along, top, over ? .5f : -.5f) : new Vector3(far ? .5f : -.5f, top, along);
                up[i] = Vector3.up;
                uv[i] = new Vector2(on == (k % 2 == 0) ? Row.xMax : Row.xMin, (east ? over : !far) ? Row.yMax : Row.yMin);
            }
            for (int k = 0; k < times; k++)
                for (int i = 0; i < 6; i++) triangles[6 * k + i] = 4 * k + (i < 3 ? i : i == 3 ? 0 : i - 2);
            var mesh = new Mesh { name = "RR drill line", vertices = points, uv = uv, triangles = triangles, normals = up };
            mesh.RecalculateTangents();
            own.Add(mesh);
            return mesh;
        }

        // One of the six rows of stones in the floors' picture (paving.py: PLACES of the blocks 7, 8, 11 and 21).
        static readonly Rect Row = Rect.MinMaxRect(8f / 2048f, 1414f / 2048f, 2032f / 2048f, 1719f / 2048f);
        readonly List<UnityEngine.Object> own = new List<UnityEngine.Object>();
    }
}
